namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core

module DuelUi =
    type Command = Choose | Launch | Continue | Restart | Next | Exit

    let private get id = document.getElementById id
    let private text id value =
        let el = get id
        if el.textContent <> value then el.textContent <- value

    let selection () =
        let selected name =
            let input = document.querySelector ("input[name=duel-" + name + "]:checked") :?> HTMLInputElement
            int input.value
        if selected "mode" = 1 then Duel.createExercise (selected "hull") (enum (selected "lesson"))
        else Duel.createMatch (selected "hull") (selected "skill") (selected "profile" = 1) (selected "wing" = 1)

    let advance lesson =
        let check name value =
            let selector = sprintf "input[name=duel-%s][value='%d']" name value
            (document.querySelector selector :?> HTMLInputElement).``checked`` <- true
        if lesson = DuelExercises.Lesson.Rockets then
            check "mode" 0
            check "wing" 1
            check "skill" 0
            check "profile" 1
        else check "lesson" (int lesson + 1)

    let attach dispatch =
        let on id action = (get id).addEventListener ("click", fun _ -> dispatch action)
        on "menu-duel" Choose
        on "duel-back" Exit
        on "duel-menu" Exit
        on "duel-start" Launch
        on "duel-restart" Restart
        on "duel-next" Next
        on "duel-resume" Continue
        on "duel-edit" Choose
        (get "duel-briefing").addEventListener ("change", fun _ -> dispatch Choose)
        (get "duel").addEventListener ("keydown", fun event ->
            let key = unbox<KeyboardEvent> event
            if key.code = "Escape" then
                event.stopPropagation()
                dispatch (if (get "duel-briefing").hidden then Choose else Exit)
            elif key.code = "Enter" && document.activeElement.tagName = "INPUT" then
                event.preventDefault()
                event.stopPropagation()
                dispatch Launch
            elif document.activeElement.tagName = "BUTTON" && (key.code = "Space" || key.code = "Enter") then
                event.stopPropagation())

    let private flightKeys experimental =
        if experimental then
            "Taste 1 setzt 33 % Schub für enge Kurven. Die Pfeiltasten steuern die Manöverdüsen. Halte V für freien Drift."
        else
            "Die Flugassistenz hält den Kurs zur Schiffsnase. ↑ / ↓ regeln den Schub, ← / → setzen Null- oder Vollschub."

    let private orders = "[F1] Deckung   [F2] Mein Ziel   [F3] Abfangen   [F4] Formation"

    let private roundLabel (s: Duel.State) =
        (match s.Exercise with
         | Some ex -> sprintf "Übung %02d  /  %s  ·  %s" (1 + int ex.Lesson) (DuelExercises.name ex.Lesson) (Duel.shipName s.Hull)
         | None ->
             sprintf "%s%s  /  %s  ·  %s" (if s.Wing.IsSome then "2 GEGEN 2  ·  " else "")
                 (Duel.shipName s.Hull) (Duel.profileName s.Experimental) (Duel.pilotName s.Skill))
        |> fun label -> label.ToUpperInvariant()

    let seconds (time: float) = sprintf "%02d:%02d" (int time / 60) (int time % 60)

    let show (s: Duel.State) =
        let p = s.World.Player
        let setup = s.Phase = Duel.Briefing
        let paused = s.Phase = Duel.Paused
        let result = s.Phase = Duel.Debrief && s.FinishDelay <= 0.0
        (get "duel").hidden <- false
        (get "duel-briefing").hidden <- not setup
        (get "duel-panel").hidden <- not (paused || result)
        (get "duel-countdown").hidden <- s.Phase <> Duel.Countdown
        if setup then
            for id in ["duel-team"; "duel-difficulty"; "duel-flight"] do (get id).hidden <- s.Exercise.IsSome
            (get "duel-lessons").hidden <- s.Exercise.IsNone
            match s.Exercise with
            | Some ex ->
                text "duel-intro" "Das HUD führt dich Schritt für Schritt durch den Kurvenflug. Du übst ohne Schaden und ohne Zeitlimit."
                text "duel-start-label" "Übung starten"
                text "duel-tip"
                    (match ex.Lesson with
                     | DuelExercises.Lesson.Maneuvers -> "Lerne, wie du aufholst, eng wendest und ausweichst. Drehe im Drift die Nase, während du geradeaus weiterfliegst."
                     | DuelExercises.Lesson.Gunnery -> "Gleiche dein Tempo an und lande drei Treffer auf einem Späher im Slalom. Er schießt nicht zurück."
                     | DuelExercises.Lesson.Wing -> "Wechsle das Ziel und führe Falke 2 im Einsatz. Übe Angriff, Abfangen, Deckung und Rückruf an zwei Spähern."
                     | DuelExercises.Lesson.Counter -> "Ein Späher zieht sich zurück, sein Partner sitzt dir im Heck. Erfasse den Angreifer und wende mit Rückendeckung."
                     | _ -> "Schalte den Späher auf, triff ihn mit einer Lenkrakete und lenke seine Antwort mit einem Täuschkörper ab.")
            | None ->
                text "duel-intro"
                    (if s.Wing.IsSome then "Schaltet mit Falke 2 beide Späher aus. Nach 3 Minuten zählen überlebende Jäger, dann die Resthülle."
                     else "Ein Gegner im Gegenanflug. Setz dich an sein Heck und bring ihn ins Visier.")
                text "duel-start-label" (if s.Wing.IsSome then "Als Team starten" else "Duell starten")
                text "duel-tip"
                    ((if s.Wing.IsSome then "T wechselt das Ziel. B erfasst deinen Angreifer. F1 bis F4 steuern Falke 2."
                      else flightKeys s.Experimental) + " J startet die Rakete, G wirft Täuschkörper aus.")
            text "duel-name" (Duel.shipName s.Hull)
            text "duel-cruise" (sprintf "%.0f m/s" p.CruiseSpeed)
            text "duel-boost" (sprintf "%.0f m/s" (p.CruiseSpeed + p.BoostSpeed))
            text "duel-burn" ((sprintf "%.1f s" (DuelFlight.burnSeconds s.Hull)).Replace(".",","))
        elif paused || result then
            let title =
                if paused then "Trainingspause"
                elif s.Exercise.IsSome then "Übung geschafft"
                elif s.Wing.IsSome then
                    match Duel.result s with
                    | 0 -> "Unentschieden"
                    | n when n > 0 -> "Teamsieg"
                    | _ -> "Niederlage"
                elif p.Alive then "Duell gewonnen"
                elif not s.World.Enemies.[0].Alive then "Unentschieden"
                else "Duell verloren"
            text "duel-round" (roundLabel s)
            text "duel-result" title
            let next = result && s.Exercise.IsSome
            (get "duel-next").hidden <- not next
            match s.Exercise with
            | Some ex ->
                text "duel-score" (sprintf "%d von %d Aufgaben  ·  Flugzeit %s" ex.Index ex.Goals.Length (seconds s.World.Time))
                if next then
                    let label, tip =
                        match ex.Lesson with
                        | DuelExercises.Lesson.Maneuvers -> "Weiter zum Zielanflug", "Jetzt übst du, im richtigen Abstand zu bleiben und einen beweglichen Späher zu treffen."
                        | DuelExercises.Lesson.Gunnery -> "Weiter zum Wingman", "Drei Treffer im Ziel. Als Nächstes übernimmst du das Kommando über Falke 2."
                        | DuelExercises.Lesson.Wing -> "Weiter zum Konter", "Falke 2 ist zurückgerufen. Jetzt übst du, wie ihr gemeinsam auf einen Angreifer in deinem Heck reagiert."
                        | DuelExercises.Lesson.Counter -> "Weiter zu Raketen", "Du hast den Verfolger im Visier. Jetzt übst du, eine Rakete zu starten und eine anfliegende Rakete abzulenken."
                        | _ -> "2 gegen 2 starten", "Du hast die Rakete abgewehrt. Im freien Dogfight auf Stufe Rekrut schießen beide Späher zurück. Ihr habt drei Minuten."
                    text "duel-next" label
                    text "duel-help" tip
            | None ->
                let lasers = sprintf "%s  ·  %d Salven  ·  %d Treffer  ·  Hülle %.0f %%"
                                (seconds (if result then s.FinishTime else s.World.Time)) s.Shots s.Hits (100.0 * max 0.0 p.Hull / p.MaxHull)
                let score = sprintf "%s\nRaketen  %d von %d getroffen  ·  %d abgewehrt" lasers s.Weapons.Hits s.Weapons.Fired s.Weapons.Deflected
                text "duel-score"
                    (match s.Wing with
                     | None -> score
                     | Some wing ->
                         sprintf "%s\n%s  ·  %d Treffer  ·  Hülle %.0f %%\nGegner ausgeschaltet  %d / 2"
                             score wing.Callsign s.World.WingmanHits (100.0*wing.Ship.Hull/wing.Ship.MaxHull) (2-Duel.remaining s))
                text "duel-help" "Neustart wiederholt denselben Anflug. Über Auswahl wechselst du Schiff, Gegner oder Flugprofil."
            if paused then
                let task = s.Exercise |> Option.map (fun ex -> fst (DuelExercises.instruction ex) + "\n") |> Option.defaultValue ""
                let bKey = if s.Exercise.IsNone || s.World.Counterattack.IsSome then " · B Angreifer" else ""
                let missiles = if Duel.missilesEnabled s then "J Rakete nach Zielton · G Täuschkörper bei Rot\n" else ""
                text "duel-help" (task +
                    missiles +
                    (if s.Wing.IsSome then orders + "\nT Ziel wechseln · N Nächstes Ziel" + bKey + "\n" else "") + flightKeys s.Experimental +
                    "\nMaus oder WASD steuern · Q/E rollen · O Optik · C Kamera\nR/F oder Mausrad Schub · Shift Boost · X Bremsen\nL Zieltempo · Linksklick oder Leertaste feuern\nU Mausmodus · Komma/Punkt Empfindlichkeit")
            (get "duel-resume").hidden <- result
            (get "duel-restart").classList.toggle ("duel-go", result && not next) |> ignore
            (get (if paused then "duel-resume" elif next then "duel-next" else "duel-restart")).focus()
        elif s.Phase = Duel.Countdown then
            text "duel-countdown" (string (int (ceil s.CountdownLeft)))

    let prepareHud (s: Duel.State) (input: InputState) (hud: Hud) =
        hud.MatchSpeed <- s.MatchSpeed
        hud.BoostReserve <- s.BoostReserve
        hud.BoostLocked <- s.BoostLocked
        hud.TurnThrottle <- if s.Experimental then DuelFlight.Optimum else 0.0
        hud.Target <- s.Target
        hud.ManualLock <- s.Target >= 0
        match s.Exercise with
        | Some ex ->
            let task, hint = DuelExercises.instruction ex
            hud.StatsText <- "ÜBUNG  /  [K] AUSWAHL"
            hud.StageName <- sprintf "%s  ·  %d/%d" (roundLabel s) (min ex.Goals.Length (1 + ex.Index)) ex.Goals.Length
            hud.StageProgress <- (float ex.Index + ex.Progress) / float ex.Goals.Length
            hud.Objective <- if s.Phase = Duel.Countdown then "Bereit zum Start. Warte auf das Ende des Countdowns." else task
            if ex.Lesson = DuelExercises.Lesson.Rockets && s.Phase = Duel.Flying then
                let w = s.Weapons
                if DuelWeapons.outgoing w then hud.Objective <- "Rakete unterwegs · Warte auf den Einschlag."
                elif ex.Index = 1 && w.Lock < 1.0 then hud.Objective <- "Späher wieder ins Visier nehmen und auf den Zielton warten."
                elif ex.Index = 2 && w.Launchers.[0].Shot.Diverted then hud.Objective <- "Der Suchkopf folgt deinem Täuschkörper."
            hud.DuelStatus <-
                match s.Wing with
                | _ when s.Phase = Duel.Countdown -> "Ins Bild klicken für Maussteuerung oder mit WASD fliegen."
                | _ when ex.Lesson = DuelExercises.Lesson.Counter && ex.Index > 0 && s.Target <> 1 ->
                    "Mit [B] erfasst du Späher 2 erneut."
                | Some wing when wing.ReplyLeft > 0.0 && ex.Index > 0 -> wing.Callsign + "  /  " + wing.Reply
                | _ when ex.Lesson = DuelExercises.Lesson.Gunnery && Vec3.distance s.World.Enemies.[0].Position s.World.Player.Position > 550.0 ->
                    "[X] Bremsen und zum Späher drehen. Er kehrt zu dir zurück."
                | _ when not (DuelExercises.completed ex) && ex.Goals.[ex.Index] = DuelExercises.Drift && Vec3.lengthSq s.World.Player.Velocity <= 25.0 ->
                    "Erst [V] und [X] loslassen und mit [1] Fahrt aufnehmen."
                | _ -> hint
        | None ->
            hud.StatsText <-
                if s.Wing.IsSome then "DOGFIGHT  /  " + seconds (max 0.0 (ceil (Duel.TeamDuration - s.World.Time)))
                else "JÄGERTRAINING  /  " + seconds s.World.Time
            hud.StageName <- roundLabel s
            let target = s.World.Enemies.[max 0 s.Target]
            hud.Objective <-
                if Vec3.distance target.Position s.World.Player.Position > 1100.0 then "Zu weit entfernt · Wende zum Späher oder bremse mit X"
                elif s.Drift then "DRIFT · Flugrichtung bleibt erhalten"
                elif not input.PointerLocked then "Ins Bild klicken für Maussteuerung · Leertaste feuert"
                elif s.Experimental then "[1] 33 % Schub · Pfeiltasten Manöverdüsen · [V] Drift"
                else "Ziele auf die Vorhaltemarke · [L] Zieltempo"
            hud.DuelStatus <- "[P] Pause  ·  [K] Auswahl  ·  [L] Zieltempo  ·  [Shift] Boost"
            match s.Wing with
            | None -> ()
            | Some wing ->
                let mate = wing.Ship
                hud.DuelStatus <- orders
                if not s.World.Player.Alive && mate.Alive then
                    hud.Objective <- "Dein Jäger ist ausgefallen · Du folgst " + wing.Callsign
                    hud.DuelStatus <- "[P] Pause  ·  [K] Auswahl"
                    if wing.Target >= 0 && s.World.Enemies.[wing.Target].Alive then hud.Target <- wing.Target
                    hud.BoostReserve <- mate.Boost
                    hud.BoostLocked <- false
                    hud.TurnThrottle <- 0.0
                elif not mate.Alive then
                    hud.Objective <- wing.Callsign + " ausgefallen · Du fliegst allein."
                    hud.DuelStatus <- "[B] Angreifer  ·  [T] Ziel wechseln  ·  [P] Pause  ·  [K] Auswahl"
                elif s.World.Counterattack.IsSome then
                    let run = s.World.Counterattack.Value
                    let who = if run.Against = Team.Player then "dich" else wing.Callsign
                    hud.Objective <- sprintf "Gegenangriff · Späher %d greift %s an!" (1+run.Responder) who
                    hud.DuelStatus <-
                        if wing.ReplyLeft > 0.0 && wing.Order <> Wingman.Order.FormUp then wing.Callsign + "  /  " + wing.Reply
                        elif run.Against = Team.Player then "[B] Angreifer erfassen  ·  [F2] Falke 2 aufs Ziel ansetzen"
                        else "[T] Ziel wechseln  ·  [F4] Falke 2 zurückrufen"
                elif s.NoAttackerUntil > s.World.Time then hud.Objective <- "Kein Angreifer auf deinem Kurs · Ziel bleibt markiert."
                elif wing.ReplyLeft > 0.0 then hud.Objective <- wing.Callsign + "  /  " + wing.Reply
                elif s.Drift then hud.Objective <- "DRIFT · Flugrichtung bleibt erhalten"
                else hud.Objective <- "[B] Angreifer  ·  [T] Ziel wechseln  ·  [N] Nächstes Ziel  ·  [K] Auswahl"
            hud.StageProgress <-
                if hud.Target < 0 then 0.0
                else
                    let e = s.World.Enemies.[hud.Target]
                    (max 0.0 e.Hull + e.Shield) / (e.MaxHull + e.MaxShield)

    let private bearing (pilot: Ship) position =
        let local = Quat.rotateVec3 (Quat.conjugate pilot.Rotation) (position - pilot.Position)
        if abs local.Z > max (abs local.X) (abs local.Y) then
            if local.Z > 0.0 then "ACHTERN" else "VORAUS"
        elif abs local.Y > abs local.X then
            if local.Y > 0.0 then "OBEN" else "UNTEN"
        elif local.X > 0.0 then "RECHTS" else "LINKS"

    let drawWeapons (s: Duel.State) (hud: Hud) =
        if Duel.missilesEnabled s && s.World.Player.Alive && s.Phase = Duel.Flying then
            let ctx, w, p = hud.Ctx, s.Weapons, s.World.Player
            let cyan, green, amber, red = "#7bddff", "#87f0b0", "#ffcb79", "#ff796b"
            let fill color = ctx.fillStyle <- U3.Case1 color
            let box x y width height color =
                fill color
                ctx.fillRect (x,y,width,height)
                hud.Reserved.Add(HudLayout.rect x y width height)
            let text color x y width value =
                fill color
                ctx.fillText (value,x,y,width)
            ctx.save ()
            ctx.textAlign <- "left"
            ctx.textBaseline <- "middle"
            ctx.font <- "600 12px ui-monospace, Consolas, monospace"
            let width = min 344.0 (hud.Width-32.0)
            let half = width * 0.5
            box 16.0 122.0 width 54.0 "rgba(3,12,23,0.84)"
            let stock x color title have capacity refill =
                text color x 136.0 (half-20.0) (sprintf "%s  %d/%d" title have capacity)
                let dx = (half-20.0) / float capacity
                for i in 0 .. capacity-1 do
                    fill "#293c50"
                    ctx.fillRect (x+float i*dx,147.0,dx-3.0,3.0)
                    fill color
                    let part = if i < have then 1.0 elif i = have then refill else 0.0
                    ctx.fillRect (x+float i*dx,147.0,(dx-3.0)*part,3.0)
            stock 27.0 cyan "[J] RAKETEN" w.Rack.Ammo w.Rack.Capacity (w.Rack.ReloadTimer/w.Rack.ReloadInterval)
            stock (27.0+half) amber "[G] TÄUSCHKÖRPER" w.Flares DuelWeapons.FlareCapacity (w.Refill/DuelWeapons.FlareReload)
            let color, status =
                if w.NoticeUntil > s.World.Time then amber, w.Notice
                elif not s.World.DamageEnabled && w.Hits > 0 then cyan, "ABWEHRÜBUNG"
                elif w.Rack.Ammo = 0 then amber, "MAGAZIN LÄDT NACH"
                elif w.Lock >= 1.0 then green, "ZIEL AUFGESCHALTET  ·  [J] FEUERN"
                elif w.Lock > 0.0 then cyan, sprintf "AUFSCHALTUNG  %d %%" (int (w.Lock * 100.0))
                elif s.Target >= 0 && Vec3.distance p.Position s.World.Enemies.[s.Target].Position > Missiles.Range then
                    "#9ab2c5", "AUSSER REICHWEITE  ·  MAX. 440 m"
                elif DuelWeapons.outgoing w then cyan, "RAKETE UNTERWEGS"
                else "#9ab2c5", "ZIEL INS VISIER NEHMEN"
            text color 27.0 163.0 (width-22.0) status

            // Zwei Bögen lassen die Entfernungszahl und den Zielpfeil frei.
            if hud.TargetHalf > 0.0 && w.Lock > 0.0 && hud.Target = w.Target then
                ctx.lineWidth <- 2.5
                let arc center amount color =
                    ctx.strokeStyle <- U3.Case1 color
                    ctx.beginPath ()
                    ctx.arc (hud.TargetX,hud.TargetY,hud.TargetHalf+8.0,center-1.08,center-1.08+2.16*amount)
                    ctx.stroke ()
                for center in [0.0; System.Math.PI] do
                    arc center 1.0 "rgba(8,28,40,0.85)"
                    arc center w.Lock (if w.Lock >= 1.0 then green else cyan)

            // Nur die dringendste Warnung anzeigen. G lenkt alle aktiven Suchköpfe ab.
            let mutable best, label, progress = -infinity, "", 0.0
            let mutable urgent = false
            for i in 0 .. w.Launchers.Length-1 do
                let l = w.Launchers.[i]
                if DuelWeapons.incoming l.Shot then
                    let m = l.Shot.Body
                    let delta = m.Position - p.Position
                    let closing = Vec3.dot (p.Velocity - m.Velocity) (Vec3.normalize delta)
                    let eta = Vec3.length delta / max 1.0 closing
                    let priority = 2.0 + 1.0/(0.1+eta)
                    if priority > best then
                        best <- priority
                        let time = if eta <= m.Life then (sprintf " · %.1f s" eta).Replace(".",",") else ""
                        label <- "RAKETE " + bearing p m.Position + time + "  ·  [G] ABWEHR"
                        progress <- 1.0 - min 1.0 (eta/2.5)
                        urgent <- true
                elif l.Lock > 0.0 && l.Tracking = Team.Player && l.Lock > best then
                    best <- l.Lock
                    progress <- l.Lock
                    label <- sprintf "SPÄHER %d ERFASST DICH  ·  %s" (i+1) (bearing p s.World.Enemies.[i].Position)
            if label <> "" then
                let cx = hud.Width * 0.5
                let y = if hud.Height >= 640.0 then hud.Height * 0.5 - 136.0 else 181.0
                let bw = min 320.0 (hud.Width-32.0)
                let x = cx-bw*0.5
                let tint = if urgent then red else amber
                box x y bw 32.0 (if urgent then "rgba(64,9,12,0.92)" else "rgba(46,27,5,0.92)")
                ctx.textAlign <- "center"
                ctx.font <- "bold 14px ui-monospace, Consolas, monospace"
                text tint cx (y+15.0) (bw-16.0) label
                ctx.fillRect (x,y+29.0,bw*progress,3.0)
            ctx.restore ()

    let drawWing (s: Duel.State) (hud: Hud) viewProj alpha =
        match s.Wing with
        | Some wing when s.World.Player.Alive && wing.Ship.Alive ->
            let ship, ctx = wing.Ship, hud.Ctx
            let pos = Vec3.lerp ship.PrevPosition ship.Position alpha
            let viewer = s.World.Player.Position
            Hud.drawFriend hud viewProj viewer pos wing.Callsign (ship.Hull / ship.MaxHull) 110 true false
            if hud.Width >= 760.0 then Hud.radarFriend hud pos 4.2 1.3
            let width = min 220.0 (hud.Width-348.0)
            if width >= 145.0 then
                let x,y = hud.Width-width-16.0,hud.Height-116.0
                let fill color = ctx.fillStyle <- U3.Case1 color
                hud.Reserved.Add(HudLayout.rect x y width 100.0)
                ctx.save ()
                ctx.textAlign <- "left"
                ctx.textBaseline <- "middle"
                ctx.font <- "600 12px ui-monospace, Consolas, monospace"
                fill "rgba(3,14,24,0.9)"
                ctx.fillRect (x,y,width,100.0)
                fill HudContacts.FriendTint
                ctx.fillRect (x,y,3.0,100.0)
                ctx.fillText (wing.Callsign,x+12.0,y+16.0)
                ctx.textAlign <- "right"
                ctx.fillText (HudContacts.distanceText (Vec3.distance viewer pos),x+width-10.0,y+16.0)
                ctx.textAlign <- "left"
                fill "#e8f4ff"
                let task =
                    match wing.Order with
                    | Wingman.Order.Attack -> "ANGRIFF"
                    | Wingman.Order.Intercept -> "ABFANGEN"
                    | Wingman.Order.FormUp -> "FORMATION"
                    | _ -> "DECKUNG"
                let detail = if wing.Target < 0 then task else task + "  ›  SPÄHER " + string (wing.Target+1)
                ctx.fillText (detail,x+12.0,y+38.0,width-22.0)
                let bar label row color fraction =
                    fill "#b8cfdb"
                    ctx.fillText (label,x+12.0,y+row)
                    fill "#233948"
                    ctx.fillRect (x+72.0,y+row-3.0,width-84.0,6.0)
                    fill color
                    ctx.fillRect (x+72.0,y+row-3.0,(width-84.0)*fraction,6.0)
                bar "SCHILD" 62.0 "#73b5ff" (ship.Shield/ship.MaxShield)
                bar "HÜLLE" 82.0 "#82eda0" (ship.Hull/ship.MaxHull)
                ctx.restore ()
        | _ -> ()
