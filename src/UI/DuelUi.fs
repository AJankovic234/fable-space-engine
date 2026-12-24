namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core

module DuelUi =
    type Command = Choose | Launch | Continue | Restart | Next | Exit

    let private get id = document.getElementById id
    let private dropdown id = get id :?> HTMLSelectElement
    let private text id value =
        let el = get id
        if el.textContent <> value then el.textContent <- value

    let selection () =
        let selected name =
            let input = document.querySelector ("input[name=duel-" + name + "]:checked") :?> HTMLInputElement
            int input.value
        let choice id = int (dropdown id).value
        if selected "mode" = 1 then Duel.createExercise (choice "duel-hull") (enum (selected "lesson"))
        else
            let s =
                let hull, kit, missile = choice "duel-hull", choice "duel-kit", choice "duel-missile"
                let skill, experimental, paired = selected "skill", selected "profile" = 1, selected "wing" = 1
                let belt = choice "duel-arena" = 1
                if choice "duel-foe" = 1 then Duel.createHunt hull kit missile skill experimental paired belt
                else Duel.createLoadout hull kit missile skill experimental paired (choice "duel-style") belt
            Duel.setPersonality s (int (dropdown "duel-personality").value)
            s

    let advance lesson =
        let check name value =
            let selector = sprintf "input[name=duel-%s][value='%d']" name value
            (document.querySelector selector :?> HTMLInputElement).``checked`` <- true
        if lesson = DuelExercises.Lesson.Rockets then
            check "mode" 0
            check "wing" 1
            check "skill" 0
            check "profile" 1
            (dropdown "duel-foe").value <- "0"
            (dropdown "duel-style").value <- "0"
            (dropdown "duel-personality").value <- "0"
            (dropdown "duel-arena").value <- "0"
        else check "lesson" (int lesson + 1)

    let attach dispatch =
        let options id last name =
            let select = dropdown id
            for i = 0 to last do
                let option = document.createElement "option"
                option.setAttribute ("value",string i)
                option.textContent <- name i
                select.appendChild option |> ignore
        // Drei Listen teilen sich eine Zeile. Lange Namen stehen gekürzt in der Liste und voll im Tooltip.
        let short (name: string) = name.Replace("Schnellfeuer-", "").Replace("Abfangrakete Mk II", "Abfang Mk II")
        let entries id (values: int[]) (name: int -> string) =
            let select = dropdown id
            for value in values do
                let option = document.createElement "option"
                option.setAttribute ("value",string value)
                option.setAttribute ("title",name value)
                option.textContent <- short (name value)
                select.appendChild option |> ignore
        // Die Wraith steht vorn, sie ist die Vorgabe des Simulators.
        entries "duel-hull" [| -1; 0; 1; 2; 3; 4; 5; ShipCatalog.Khar; ShipCatalog.Zhir; ShipCatalog.Skir; ShipCatalog.Nesh; ShipCatalog.Vrak; ShipCatalog.Mhor |] Duel.shipName
        entries "duel-kit" Duel.kits Duel.kitName
        entries "duel-missile" [| 0; 1; 2 |] Duel.missileName
        options "duel-style" 6 DuelTactics.name
        options "duel-personality" 4 (fun i -> PilotPersonality.name (enum i))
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
            if document.activeElement.tagName = "SELECT" then event.stopPropagation()
            elif key.code = "Escape" then
                event.stopPropagation()
                dispatch (if (get "duel-briefing").hidden then Choose else Exit)
            elif document.activeElement.id = "duel-speed" && (key.code = "Enter" || key.code = "KeyP") then
                event.preventDefault()
                event.stopPropagation()
                dispatch Continue
            elif key.code = "Enter" && document.activeElement.tagName = "INPUT" then
                event.preventDefault()
                event.stopPropagation()
                dispatch Launch
            elif document.activeElement.tagName = "BUTTON" && (key.code = "Space" || key.code = "Enter") then
                event.stopPropagation())

    let private flightKeys experimental =
        if experimental then
            "Taste 2 setzt 33 % Schub für enge Kurven. Die Pfeiltasten steuern die Manöverdüsen. Halte V für freien Drift."
        else
            "Die Flugassistenz hält den Kurs zur Schiffsnase. ↑ / ↓ regeln den Schub, ← / → setzen Null- oder Vollschub."

    let private orders = "[F1] Deckung   [F2] Mein Ziel   [F3] Abfangen   [F4] Formation"

    let private roundLabel (s: Duel.State) =
        (match s.Exercise with
         | Some ex -> sprintf "Übung %02d  /  %s  ·  %s" (1 + int ex.Lesson) (DuelExercises.name ex.Lesson) (Duel.shipName s.Hull)
         | None ->
             sprintf "%s%s  /  %s  ·  %s" (if s.Wing.IsSome then "2 GEGEN 2  ·  " else "")
                 (Duel.shipName s.Hull + (if s.Kit = 0 then "" else "  ·  " + Duel.kitName s.Kit))
                 (Duel.profileName s.Experimental) (Duel.pilotName s.Skill))
        |> fun label -> label.ToUpperInvariant()

    let seconds (time: float) = sprintf "%02d:%02d" (int time / 60) (int time % 60)

    let private decimal (value: float) = (sprintf "%.1f" value).Replace(".",",")

    /// Debrief: eigene Raketen, Abwehr, Zeit im gegnerischen Visier und Systemtreffer.
    let debrief (s: Duel.State) (time: float) =
        let w, r = s.Weapons, s.Report
        let decoyed = if w.Decoyed > 0 then sprintf "  ·  %s %d Täuschkörper" (if Duel.hunted s then "Gegner warf" else "Späher warfen") w.Decoyed else ""
        let share = if time > 0.0 then sprintf " (%.0f %%)" (100.0 * r.Exposed / time) else ""
        let parts mask = String.concat ", " (Duel.partNames mask)
        let hit = if r.SystemsHit = 0 then "keine Treffer" else sprintf "%d getroffen (%s)" r.SystemsHit (parts r.HitParts)
        let lost = if r.SystemsLost = 0 then "" else sprintf "\nEigene Ausfälle  %d (%s)" r.SystemsLost (parts r.LostParts)
        let intercepted = if w.Intercepts > 0 then sprintf "  ·  %d abgeschossen" w.Intercepts else ""
        let rack, struck =
            if s.World.Player.Nesh.IsSome then "Netze", "gefangen"
            elif s.World.Player.Vrak.IsSome then "Sprünge", "gelandet"
            else "Raketen", "getroffen"
        // Wessen Kapsel am Rüssel hing, der lebt noch. Wo er jetzt ist, steht hier.
        let capsules =
            if not (Duel.hunted s) then ""
            else
                let own =
                    if not s.World.Player.Juice.Hollow then ""
                    elif Duel.remaining s = 0 && (DuelHunter.adrift s.World).Length = 0 then "\nFalke 2 hat deine Kapsel geborgen."
                    elif Duel.remaining s = 0 then "\nDeine Kapsel treibt noch da draußen."
                    else "\nDeine Kapsel klebt auf ihrem Rücken."
                sprintf "\nKapseln  %d von %d gerettet%s" r.Rescued r.Captives own
        sprintf "%s  %d von %d %s%s\nAbwehr  %d abgelenkt%s  ·  im Visier %s s%s\nSysteme  %s%s"
            rack w.Hits w.Fired struck decoyed w.Deflected intercepted (decimal r.Exposed) share hit lost
        + capsules

    let show (s: Duel.State) =
        let p = s.World.Player
        let setup = s.Phase = Duel.Briefing
        let paused = s.Phase = Duel.Paused
        let result = s.Phase = Duel.Debrief && s.FinishDelay <= 0.0
        (get "duel").hidden <- false
        (get "duel-briefing").hidden <- not setup
        (get "duel-panel").hidden <- not (paused || result)
        (get "duel-speed-control").hidden <- not paused
        (get "duel-countdown").hidden <- s.Phase <> Duel.Countdown
        if setup then
            for id in ["duel-team"; "duel-difficulty"; "duel-flight"; "duel-scenario"] do (get id).hidden <- s.Exercise.IsSome
            // Übungen sind auf die Serienbewaffnung abgestimmt.
            let armament = document.querySelectorAll "#duel-loadout .duel-armament"
            for i in 0 .. armament.length - 1 do (armament.[i] :?> HTMLElement).hidden <- s.Exercise.IsSome
            (get "duel-lessons").hidden <- s.Exercise.IsNone
            // Der erste Eintrag ist jeweils die Serienausrüstung des gewählten Schiffs.
            for id, own in [| "duel-kit", Duel.gunFor s.Hull 0; "duel-missile", Duel.missileFor s.Hull 0 |] do
                let serial = (dropdown id).options.[0] :?> HTMLElement
                if serial.textContent <> own then
                    serial.textContent <- own
                    serial.setAttribute ("title",own)
            match s.Exercise with
            | Some ex ->
                text "duel-intro"
                    ("Das HUD führt dich Schritt für Schritt durch den Kurvenflug. Du übst ohne Schaden und ohne Zeitlimit." +
                     (if int (dropdown "duel-hull").value = ShipCatalog.Mhor then " Mit der Fregatte wird nicht geübt: Hier fliegst du den Sperber." else ""))
                text "duel-start-label" "Übung starten"
                text "duel-tip"
                    (match ex.Lesson with
                     | DuelExercises.Lesson.Maneuvers -> "Lerne, wie du aufholst, eng wendest und ausweichst. Drehe im Drift die Nase, während du geradeaus weiterfliegst."
                     | DuelExercises.Lesson.Gunnery -> "Gleiche dein Tempo an und lande drei Treffer auf einem Späher im Slalom. Er schießt nicht zurück."
                     | DuelExercises.Lesson.Wing -> "Wechsle das Ziel und führe Falke 2 im Einsatz. Übe Angriff, Abfangen, Deckung und Rückruf an zwei Spähern."
                     | DuelExercises.Lesson.Counter -> "Ein Späher zieht sich zurück, sein Partner sitzt dir im Heck. Erfasse den Angreifer und wende mit Rückendeckung."
                     | _ -> "Schalte den Späher auf, triff ihn mit einer Lenkrakete und lenke seine Antwort mit einem Täuschkörper ab.")
            | None ->
                let style = s.Tactics.Style
                let hunt = Duel.hunted s
                // Kampfstil und Pilotentyp gehören den Spähern.
                for id in ["duel-style"; "duel-personality"] do (dropdown id).disabled <- hunt
                let partner =
                    if s.Wing.IsSome && style <> 0 then " Späher 2 fliegt als " + DuelTactics.name (DuelTactics.styleAt s.Tactics 1) + "."
                    else ""
                let personality = s.Brains.[0].Personality.Kind
                let tip =
                    match personality with
                    | PilotPersonality.Kind.Standard -> ""
                    | PilotPersonality.Kind.Loyal when s.Wing.IsNone -> " Wähle 2 gegen 2, damit der Späher seinen Partner schützen kann."
                    | _ -> " " + PilotPersonality.description personality
                text "duel-tactics"
                    (if hunt then
                        "Sie speit deine Hülle mürbe, springt dir auf den Rücken und zieht deine Kapsel heraus. " +
                        (if Duel.canShake p then "Rolle mit Q oder E, sobald sie springt."
                         else "Dein Schiff rollt zu träge, um sie abzuschütteln. Lass sie nicht auf 150 m heran.")
                     else DuelTactics.description style + partner + tip)
                let frigate = s.World.Player.Mhor.IsSome
                let weaver = s.World.Player.Nesh.IsSome
                let hunter = s.World.Player.Vrak.IsSome
                text "duel-intro"
                    (if hunt then
                        (if s.Hunters.Length = 1 then
                            (if s.World.Enemies.Length = 1 then "Eine Vrak-Ghulath auf 1,5 km" else "Ein Späher und eine Vrak-Ghulath auf 1,5 km") +
                            ", auf ihrem Rücken drei Kapseln mit lebenden Piloten. Schieß sie ab und hol die Leute."
                         else "Zwei Vrak-Ghulath auf 1,5 km, auf jeder zwei Kapseln mit lebenden Piloten. Schieß sie ab und hol die Leute.") +
                        (if s.Wing.IsSome then " Falke 2 fliegt mit. Nach 3 Minuten zählt, wer noch lebt." else "")
                     elif frigate then
                        "Vier Späher auf 1,5 km gegen eine Fregatte. Feuer halten lädt den Schlund, Augen und Brut jagen von selbst." +
                        (if s.Wing.IsSome then " Falke 2 fliegt mit. Nach 3 Minuten zählt, wer noch lebt." else "")
                     elif weaver then
                        "Zwei Späher auf 1,5 km. Ein Netz näht beide zusammen, wenn sie nah beieinander fliegen." +
                        (if s.Wing.IsSome then " Falke 2 fliegt mit. Nach 3 Minuten zählt, wer noch lebt." else "")
                     elif hunter then
                        "Zwei Späher auf 1,5 km. Weiche einen ein, bis er mürbe ist, dann spring. Seine Kapsel klebst du dir auf den Rücken, sein leeres Schiff schleuderst du auf den zweiten." +
                        (if s.Wing.IsSome then " Falke 2 fliegt mit. Nach 3 Minuten zählt, wer noch lebt." else "")
                     elif s.Wing.IsSome then "Zwei Späher auf 1,5 km. Teile die Ziele mit Falke 2 auf. Nach 3 Minuten zählen überlebende Jäger, dann die Resthülle."
                     else "Ein Späher auf 1,5 km. Nutze den Anflug, um seitlich an sein Heck zu kommen.")
                text "duel-start-label" (if s.Wing.IsSome then "Als Team starten" elif not hunt && (frigate || weaver || hunter) then "Gefecht starten" else "Duell starten")
                text "duel-tip"
                    ((if s.Arena.Belt then "Felsen stoppen Laser und Raketen. Verdeckte Ziele verschwinden vom Radar und verlieren die Aufschaltung."
                      elif s.Wing.IsSome then "T wechselt das Ziel. B erfasst deinen Angreifer. F1 bis F4 steuern Falke 2."
                      else flightKeys s.Experimental) + (if weaver then " J wirft das Netz, 1 Täuschkörper." elif hunter then " J springt, Bremse und J schleudert ein leeres Schiff, 1 Täuschkörper." else " J startet die Rakete, 1 wirft Täuschkörper aus."))
            text "duel-name" (Duel.shipName s.Hull)
            text "duel-cruise" (sprintf "%.0f m/s" p.CruiseSpeed)
            text "duel-boost" (sprintf "%.0f m/s" (p.CruiseSpeed + p.BoostSpeed))
            text "duel-burn" ((sprintf "%.1f s" (DuelFlight.burnSeconds s.Hull)).Replace(".",","))
            let rack = s.Weapons.Rack
            (get "duel-rack").previousElementSibling.textContent <- if p.Nesh.IsSome then "Netze" elif p.Vrak.IsSome then "Rüssel" else "Raketen"
            text "duel-rack"
                (match p.Nesh, p.Vrak with
                 | Some weaver, _ -> sprintf "%d, je %.0f s" weaver.Capacity weaver.SpinTime
                 | _, Some hunter -> sprintf "%.0f m, Pause %.0f s" VrakSystems.leapRange (VrakSystems.missed * hunter.Recovery)
                 | _ -> sprintf "%d × %.0f" rack.Capacity rack.Damage)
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
                elif Duel.remaining s = 0 then "Unentschieden"
                else "Duell verloren"
            let scenario =
                if s.Exercise.IsSome then ""
                else
                    let kind = s.Brains.[0].Personality.Kind
                    let pilot = if kind = PilotPersonality.Kind.Standard then "" else "  ·  " + PilotPersonality.name kind
                    (if s.Arena.Belt then "  ·  Asteroidenfeld" else "  ·  Freier Weltraum") + "  ·  " + (if Duel.hunted s then "Wanze" else DuelTactics.name s.Tactics.Style) + pilot
            text "duel-round" (roundLabel s + scenario)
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
                let score = lasers + "\n" + debrief s (if result then s.FinishTime else s.World.Time)
                text "duel-score"
                    (match s.Wing with
                     | None -> score
                     | Some wing ->
                         sprintf "%s\n%s  ·  %d Treffer  ·  Hülle %.0f %%\nGegner ausgeschaltet  %d / %d"
                             score wing.Callsign s.World.WingmanHits (100.0*wing.Ship.Hull/wing.Ship.MaxHull) (s.World.Enemies.Length - Duel.remaining s) s.World.Enemies.Length)
                text "duel-help" "Neustart wiederholt denselben Anflug. Über Auswahl wechselst du Schiff, Bewaffnung, Gegner oder Flugprofil."
            if paused then
                let task = s.Exercise |> Option.map (fun ex -> fst (DuelExercises.instruction ex) + "\n") |> Option.defaultValue ""
                let bKey = if s.Exercise.IsNone || s.World.Counterattack.IsSome then " · B Angreifer" else ""
                let missiles = if s.World.Player.Nesh.IsSome then "J Wurfnetz, mit Bremse als Falle · 1 Täuschkörper bei JETZT\n"
                               elif s.World.Player.Vrak.IsSome then "J Rüssel, mit Bremse ein leeres Schiff schleudern · 1 Täuschkörper bei JETZT\n"
                               elif Duel.missilesEnabled s then "J Rakete nach Zielton · 1 Täuschkörper bei JETZT\n" else ""
                text "duel-help" (task +
                    missiles + (if s.Exercise.IsNone then "Z / Y Zielsystem wechseln · Raute zeigt Vorhalt\n" else "") +
                    (if s.Wing.IsSome then orders + "\nT Ziel wechseln · N Nächstes Ziel" + bKey + "\n" else "") + flightKeys s.Experimental +
                    "\nMaus oder WASD steuern · Q/E rollen · O Optik · C Kamera\nR/F oder Mausrad Schub · Shift Boost · X Bremsen\nL Zieltempo · Linksklick oder Leertaste feuern\nU Mausmodus · Komma/Punkt Empfindlichkeit")
            (get "duel-resume").hidden <- result
            (get "duel-restart").classList.toggle ("duel-go", result && not next) |> ignore
            (get (if paused then "duel-resume" elif next then "duel-next" else "duel-restart")).focus()
        elif s.Phase = Duel.Countdown then
            text "duel-countdown" (string (int (ceil s.CountdownLeft)))

    let prepareHud (s: Duel.State) (input: InputState) (hud: Hud) =
        hud.MaskedContacts <- s.Arena.Hidden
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
                    "Erst [V] und [X] loslassen und mit [2] Fahrt aufnehmen."
                | _ -> hint
        | None ->
            hud.StatsText <-
                if s.Wing.IsSome then "DOGFIGHT  /  " + seconds (max 0.0 (ceil (Duel.TeamDuration - s.World.Time)))
                else "JÄGERTRAINING  /  " + seconds s.World.Time
            hud.StageName <- roundLabel s
            let target = s.World.Enemies.[max 0 s.Target]
            let delta = target.Position - s.World.Player.Position
            let approaching = Vec3.dot delta (s.World.Player.Velocity - target.Velocity) > 0.0
            let distant = Vec3.lengthSq delta > 1100.0*1100.0
            hud.Objective <-
                if distant && approaching then "Gegenanflug · Wähle deine Anflugseite und stell den Schub ein."
                elif distant then sprintf "Zu weit entfernt · Wende %s oder bremse mit X" (if DuelHunter.isHunter target then "zur Wanze" else "zum Späher")
                elif s.Drift then "DRIFT · Flugrichtung bleibt erhalten"
                elif not input.PointerLocked then "Ins Bild klicken für Maussteuerung · Leertaste feuert"
                elif s.Experimental then "[2] 33 % Schub · Pfeiltasten Manöverdüsen · [V] Drift"
                else "Ziele auf die Vorhaltemarke · [L] Zieltempo"
            hud.DuelStatus <- "[P] Pause  ·  [K] Auswahl  ·  [L] Zieltempo  ·  [Shift] Boost"
            match s.Wing with
            | None -> ()
            | Some wing ->
                let mate = wing.Ship
                hud.DuelStatus <- orders
                if not s.World.Player.Alive && mate.Alive then
                    hud.Objective <-
                        if s.World.Player.Juice.Hollow then "Du sitzt in deiner Kapsel fest · Du folgst " + wing.Callsign
                        else "Dein Jäger ist ausgefallen · Du folgst " + wing.Callsign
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
                    hud.Objective <- sprintf "Gegenangriff · %s %d greift %s an!" (DuelHunter.label s.World.Enemies.[run.Responder]) (1+run.Responder) who
                    hud.DuelStatus <-
                        if wing.ReplyLeft > 0.0 && wing.Order <> Wingman.Order.FormUp then wing.Callsign + "  /  " + wing.Reply
                        elif run.Against = Team.Player then "[B] Angreifer erfassen  ·  [F2] Falke 2 aufs Ziel ansetzen"
                        else "[T] Ziel wechseln  ·  [F4] Falke 2 zurückrufen"
                elif s.NoAttackerUntil > s.World.Time then hud.Objective <- "Kein Angreifer auf deinem Kurs · Ziel bleibt markiert."
                elif wing.ReplyLeft > 0.0 then hud.Objective <- wing.Callsign + "  /  " + wing.Reply
                elif s.Feedback.RadioUntil - s.World.Time > 3.2 then hud.Objective <- wing.Callsign + "  /  " + s.Feedback.Radio
                elif s.Drift then hud.Objective <- "DRIFT · Flugrichtung bleibt erhalten"
                else hud.Objective <- "[B] Angreifer  ·  [T] Ziel wechseln  ·  [N] Nächstes Ziel  ·  [K] Auswahl"
            hud.StageProgress <-
                if hud.Target < 0 || s.Arena.Hidden.[hud.Target] then 0.0
                else
                    let e = s.World.Enemies.[hud.Target]
                    (max 0.0 e.Hull + e.Shield) / (e.MaxHull + e.MaxShield)
            if hud.Target >= 0 && s.Arena.Hidden.[hud.Target] then
                hud.Objective <- "Sichtkontakt verloren · Flieg um den Felsen."
            elif hud.Target >= 0 && s.Tactics.Style <> 0 then
                let style = DuelTactics.name (DuelTactics.styleAt s.Tactics hud.Target)
                hud.StageName <- sprintf "%s  /  %s  ·  %s" (Duel.shipName s.Hull) (Duel.pilotName s.Skill) style
            if Duel.rescuing s then
                let r = s.Report
                hud.StatsText <- sprintf "BERGUNG  /  %d VON %d GERETTET" r.Rescued r.Captives
                hud.StageProgress <- float r.Rescued / float (max 1 r.Captives)
                hud.Objective <-
                    if s.World.Player.Alive then "Kapseln treiben frei · Flieg auf 35 m heran, dann sind sie an Bord."
                    else "Falke 2 holt die Kapseln. In einer davon sitzt du."
                hud.DuelStatus <- "[Enter] Bergung beenden  ·  [P] Pause  ·  [K] Auswahl"
            elif s.Decided >= 0.0 && s.World.Player.Juice.Hollow && not (Duel.activePilot s).Alive then
                hud.Objective <- "Sie hat deine Kapsel. Dein Schiff treibt leer weiter."
                hud.DuelStatus <- "[P] Pause  ·  [K] Auswahl"
            elif s.Phase = Duel.Debrief && Duel.hunted s && Duel.remaining s = 0 then
                hud.Objective <- if (DuelHunter.adrift s.World).Length = 0 then "Alle Kapseln sind an Bord." else "Bergung beendet."

    let private bearing (pilot: Ship) position =
        let local = Quat.rotateVec3 (Quat.conjugate pilot.Rotation) (position - pilot.Position)
        if abs local.Z > max (abs local.X) (abs local.Y) then
            if local.Z > 0.0 then "ACHTERN" else "VORAUS"
        elif abs local.Y > abs local.X then
            if local.Y > 0.0 then "OBEN" else "UNTEN"
        elif local.X > 0.0 then "RECHTS" else "LINKS"

    let drawThreat (world: World) (w: DuelWeapons.State) (hud: Hud) key =
        let p, ctx = world.Player, hud.Ctx
        let mutable best, label, progress = -infinity, "", 0.0
        let mutable urgent, window = false, false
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
                    // Die Fackel bindet den Suchkopf nur bis zum Ausbrennen: früher geworfen schaltet er wieder auf.
                    window <- eta <= Missiles.DecoyBurn
                    let advice = if window then "JETZT" else (sprintf "AB %.1f s" Missiles.DecoyBurn).Replace(".",",")
                    let threat = if m.Profile.Effect = ShipBreakup.Cause.Torpedo then "TORPEDO " else "RAKETE "
                    label <- threat + bearing p m.Position + time + ("  ·  [" + key + "] " + advice)
                    progress <- 1.0 - min 1.0 (eta/2.5)
                    urgent <- true
            elif l.Lock > 0.0 && l.Tracking = Team.Player && l.Lock > best then
                best <- l.Lock
                progress <- l.Lock
                let attacker = if l.Shot.Profile.Effect = ShipBreakup.Cause.Torpedo then "BOMBER" else "SPÄHER"
                label <- sprintf "%s %d ERFASST DICH  ·  %s" attacker (i+1) (bearing p world.Enemies.[i].Position)
        if label <> "" then
            let cx = hud.Width * 0.5
            let y = if hud.Height >= 640.0 then hud.Height * 0.5 - 136.0 else 181.0
            let bw = min 320.0 (hud.Width-32.0)
            let x = cx-bw*0.5
            let tint = if urgent then "#ff796b" else "#ffcb79"
            ctx.save ()
            ctx.textBaseline <- "middle"
            hud.Reserved.Add(HudLayout.rect x y bw 32.0)
            ctx.fillStyle <- U3.Case1 (if urgent then "rgba(64,9,12,0.92)" else "rgba(46,27,5,0.92)")
            ctx.fillRect (x,y,bw,32.0)
            ctx.textAlign <- "center"
            ctx.font <- "bold 14px ui-monospace, Consolas, monospace"
            ctx.fillStyle <- U3.Case1 tint
            ctx.fillText (label,cx,y+15.0,bw-16.0)
            if urgent then
                // Marke für den Beginn des Wurffensters; im Fenster leuchtet der Balken hell.
                let mark = x + bw * (1.0 - Missiles.DecoyBurn / 2.5)
                if window then ctx.fillStyle <- U3.Case1 "#ffe6a8"
                ctx.fillRect (x,y+29.0,bw*progress,3.0)
                ctx.fillStyle <- U3.Case1 "#ffe6a8"
                ctx.fillRect (mark-1.0,y+25.0,2.0,7.0)
            else ctx.fillRect (x,y+29.0,bw*progress,3.0)
            ctx.restore ()

    /// Zwei Bögen um die Zielmarke zeigen die Raketenaufschaltung. Sie lassen die
    /// Entfernungszahl und den Zielpfeil frei. Gilt für Training und Kampagne.
    let drawLock (w: DuelWeapons.State) (hud: Hud) =
        if hud.TargetHalf > 0.0 && w.Lock > 0.0 && hud.Target = w.Target then
            let ctx = hud.Ctx
            ctx.save ()
            ctx.lineWidth <- 2.5
            let arc center amount color =
                ctx.strokeStyle <- U3.Case1 color
                ctx.beginPath ()
                ctx.arc (hud.TargetX,hud.TargetY,hud.TargetHalf+8.0,center-1.08,center-1.08+2.16*amount)
                ctx.stroke ()
            for center in [0.0; System.Math.PI] do
                arc center 1.0 "rgba(8,28,40,0.85)"
                arc center w.Lock (if w.Lock >= 1.0 then "#87f0b0" else "#7bddff")
            ctx.restore ()

    let drawWeapons (s: Duel.State) (hud: Hud) =
        if Duel.missilesEnabled s && s.World.Player.Alive && s.Phase = Duel.Flying then
            let ctx, w, p = hud.Ctx, s.Weapons, s.World.Player
            let cyan, green, amber = "#7bddff", "#87f0b0", "#ffcb79"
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
            match p.Nesh, p.Vrak with
            | Some weaver, _ ->
                stock 27.0 cyan "[J] WURFNETZ" weaver.Stock weaver.Capacity (weaver.Spin / weaver.SpinTime)
            | _, Some hunter -> stock 27.0 cyan "[J] RÜSSEL" (if hunter.Rest <= 0.0 then 1 else 0) 1 (VrakSystems.readiness hunter)
            | _ -> stock 27.0 cyan ("[J] " + w.Rack.Profile.Name.ToUpperInvariant()) w.Rack.Ammo w.Rack.Capacity (w.Rack.ReloadTimer/w.Rack.ReloadInterval)
            stock (27.0+half) amber "[1] TÄUSCHKÖRPER" w.Flares DuelWeapons.FlareCapacity (w.Refill/DuelWeapons.FlareReload)
            let color, status =
                if w.NoticeUntil > s.World.Time then amber, w.Notice
                elif s.Target < 0 then "#9ab2c5", "KEIN GEGNER MEHR"
                elif p.Nesh.IsSome then
                    if p.Nesh.Value.Stock = 0 then amber, "NETZE WACHSEN NACH"
                    elif p.Controls.Brake then green, "[J] FALLE LEGEN"
                    else "#9ab2c5", "[J] WERFEN  ·  BREMSE + [J] FALLE"
                elif p.Vrak.IsSome then
                    let hunter = p.Vrak.Value
                    if hunter.Stage = VrakSystems.Pulling then green, "ZIEHT DIE KAPSEL HERAUS"
                    elif hunter.Stage = VrakSystems.Leaping then green, "SPRUNG"
                    elif p.Controls.Brake && hud.HuskNear then green, "[J] LEERES SCHIFF SCHLEUDERN"
                    elif hunter.Rest > 0.0 then amber, "RÜSSEL ERHOLT SICH"
                    elif hud.Ripe && Vec3.distance p.Position s.World.Enemies.[s.Target].Position <= VrakSystems.leapRange then green, "ZIEL MÜRBE  ·  [J] KAPSEL HOLEN"
                    elif hud.Ripe then cyan, "ZIEL MÜRBE  ·  NÄHER HERAN"
                    else "#9ab2c5", "EINSPEICHELN  ·  [J] STICHT AUCH HARTE BEUTE"
                elif s.Target >= 0 && s.Arena.Hidden.[s.Target] then amber, "ZIEL IN DECKUNG"
                elif not s.World.DamageEnabled && w.Hits > 0 then cyan, "ABWEHRÜBUNG"
                elif w.Rack.Ammo = 0 then amber, "MAGAZIN LÄDT NACH"
                elif w.Lock >= 1.0 then green, "ZIEL AUFGESCHALTET  ·  [J] FEUERN"
                elif w.Lock > 0.0 then cyan, sprintf "AUFSCHALTUNG  %d %%" (int (w.Lock * 100.0))
                elif s.Target >= 0 && Vec3.distance p.Position s.World.Enemies.[s.Target].Position > w.Rack.Profile.Range * FlightSystems.range p.Systems then
                    "#9ab2c5", sprintf "AUSSER REICHWEITE  ·  MAX. %.0f m" (w.Rack.Profile.Range * FlightSystems.range p.Systems)
                elif DuelWeapons.outgoing w then cyan, "RAKETE UNTERWEGS"
                else "#9ab2c5", "ZIEL INS VISIER NEHMEN"
            text color 27.0 163.0 (width-22.0) status

            ctx.restore ()
            drawLock w hud
            drawThreat s.World w hud "1"

    /// Marken für frei treibende Kapseln, auch schon während des Kampfs.
    let drawCapsules (s: Duel.State) (hud: Hud) viewProj alpha =
        if Duel.hunted s && s.Phase = Duel.Flying then
            let pods = DuelHunter.adrift s.World |> Array.filter (fun pod -> pod.Stage = VrakSystems.Adrift)
            if pods.Length > 0 then
                let viewer = (Duel.activePilot s).Position
                let nearest = pods |> Array.minBy (fun pod -> Vec3.distanceSq pod.Position viewer)
                for pod in pods do
                    Hud.drawCapsule hud viewProj viewer (Vec3.lerp pod.PrevPosition pod.Position alpha)
                        (VrakSystems.driftTime - pod.Clock) (obj.ReferenceEquals(pod, nearest))
                    if hud.Width >= 760.0 then Hud.radarCapsule hud pod.Position

    /// Warnung über dem Visier: Wie mürbe du bist, ob sie springt und wie weit du sie abgerollt hast.
    let drawSucker (s: Duel.State) (hud: Hud) =
        let p = s.World.Player
        if Duel.hunted s && p.Alive && s.Phase = Duel.Flying then
            let juice = p.Juice
            let mutable ready = 0.0
            for enemy in s.World.Enemies do
                if enemy.Alive then ready <- max ready (VrakCombat.ripeness enemy p)
            let label, progress, urgent =
                if VrakSystems.numb juice then "RÜSSEL SITZT  ·  ROLLEN MIT [Q] ODER [E]", juice.Shaken / VrakSystems.shakeRoll, true
                elif juice.Stalked > 0.0 then "SIE SPRINGT  ·  ROLLEN MIT [Q] ODER [E]", 0.0, true
                elif ready >= 1.0 then "HÜLLE MÜRBE  ·  ÜBER 150 m ABSTAND", 1.0, false
                elif juice.Soft > 0.0 && ready > 0.5 then "HÜLLE WEICHT AUF", ready, false
                else "", 0.0, false
            if label <> "" then
                let ctx = hud.Ctx
                let width = min 360.0 (hud.Width - 32.0)
                let x = hud.Width * 0.5 - width * 0.5
                let y = if hud.Height >= 640.0 then hud.Height * 0.5 - 136.0 else 181.0
                hud.Reserved.Add(HudLayout.rect x y width 32.0)
                ctx.save ()
                ctx.fillStyle <- U3.Case1 (if urgent then "rgba(64,9,12,0.92)" else "rgba(38,40,8,0.92)")
                ctx.fillRect (x, y, width, 32.0)
                ctx.fillStyle <- U3.Case1 (if urgent then "#ff796b" else "#d8e56a")
                ctx.textAlign <- "center"
                ctx.textBaseline <- "middle"
                ctx.font <- "bold 14px ui-monospace, Consolas, monospace"
                ctx.fillText (label, hud.Width * 0.5, y + 15.0, width - 16.0)
                if urgent then ctx.fillStyle <- U3.Case1 "#ffe6a8"
                ctx.fillRect (x, y + 29.0, width * min 1.0 progress, 3.0)
                ctx.restore ()

    let drawCompanion (world: World) (companion: Wingman.State option) (hud: Hud) viewProj alpha =
        match companion with
        | Some wing when world.Player.Alive && wing.Ship.Alive ->
            let ship, ctx = wing.Ship, hud.Ctx
            let pos = Vec3.lerp ship.PrevPosition ship.Position alpha
            let viewer = world.Player.Position
            Hud.drawFriend hud viewProj viewer pos wing.Callsign (ship.Hull / ship.MaxHull) 110 true false
            if hud.Width >= 760.0 then Hud.radarFriend hud pos 4.2 1.3
            let duel = hud.DuelStatus <> ""
            let width = if duel || hud.Height >= 520.0 then min 220.0 (hud.Width-348.0) else 0.0
            if width >= 145.0 then
                let x,y = hud.Width-width-16.0,(if duel then hud.Height-116.0 else 164.0)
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
                let detail = if wing.Target < 0 then task else task + "  ›  ZIEL " + string (wing.Target+1)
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

    let drawWing (s: Duel.State) hud viewProj alpha =
        drawCompanion s.World s.Wing hud viewProj alpha

    let private priorities = [| "NORMAL"; "ANTRIEB"; "WAFFEN"; "SCHILDE" |]

    /// Zusammen mit der Munitionsanzeige lesbar, ohne das Visier zu verdecken.
    let drawSystems (world: World) (hud: Hud) (weapons: DuelWeapons.State) duel =
        let ship = world.Player
        let sys, ctx = ship.Systems, hud.Ctx
        if ship.Alive && sys.Enabled then
            let fault = FlightSystems.status sys
            let enemy =
                if sys.Focus.IsNone && hud.Target >= 0 && hud.Target < world.Enemies.Length && world.Enemies.[hud.Target].Alive then
                    FlightSystems.status world.Enemies.[hud.Target].Systems
                else ""
            let info =
                if fault <> "" then "STÖRUNG  " + fault
                elif not duel && weapons.NoticeUntil > world.Time then weapons.Notice
                elif enemy <> "" then "ZIEL  " + enemy
                elif sys.Directed then
                    let points i = int (round (ship.MaxShield * sys.Fields.[i] / WraithShield.capacity))
                    sprintf "SCHILD   ↑ %d   → %d   ↓ %d   ← %d" (points 0) (points 1) (points 2) (points 3)
                else ""
            let wide = hud.Width >= 1160.0
            let width = min 302.0 (hud.Width-32.0)
            let x = if wide then max 586.0 ((hud.Width-width)*0.5) else 16.0
            let y = if wide then 42.0 elif duel then 181.0 else 126.0
            let h = if info = "" then 32.0 else 52.0
            let tint = if sys.Hot then "#ff796b" elif sys.Heat >= 0.7 then "#ffcb79" else "#7bddff"
            let fill color = ctx.fillStyle <- U3.Case1 color
            ctx.save ()
            ctx.textAlign <- "left"
            ctx.textBaseline <- "middle"
            ctx.font <- "600 12px ui-monospace, Consolas, monospace"
            hud.Reserved.Add(HudLayout.rect x y width h)
            fill "rgba(3,12,23,0.89)"
            ctx.fillRect (x,y,width,h)
            let heat = if sys.Hot then "KÜHLT" else sprintf "HITZE %.0f %%" (sys.Heat*100.0)
            let flares = if duel then "" else sprintf "   [1] ABWEHR %d" weapons.Flares
            fill tint
            ctx.fillText (priorities.[int sys.Power] + "   " + heat + flares,x+10.0,y+13.0,width-20.0)
            fill "#293c50"
            ctx.fillRect (x+10.0,y+24.0,width-20.0,3.0)
            fill tint
            ctx.fillRect (x+10.0,y+24.0,(width-20.0)*sys.Heat,3.0)
            if info <> "" then
                fill (if fault <> "" then "#ff9577" else "#ffe0a6")
                ctx.fillText (info,x+10.0,y+40.0,width-20.0)
            ctx.restore ()
