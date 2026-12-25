namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal PrologueBattleHud =
    open PrologueSimulation

    /// Kurzname je Verbündetem am Marker, in der Reihenfolge von AllyKind.
    let private allyTags = [| "FTA MERIAN"; "FTA BOLLWERK"; "FTA KRANICH"; "BORA"; "SILEX (CLAIRE)"; "HAGEL" |]

    /// Farbe des Bordsystems der Wraith, hier für SCHLEIER-0 von Zwei und Drei.
    [<Literal>]
    let private VeilTint = "#7fe9ff"

    let private claireRole (s: PrologueState) =
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        if claire.Hull < 0.2 * claire.MaxHull then "OHNE SCHUB"
        elif claire.Hull < 0.5 * claire.MaxHull then "RÜCKZUG"
        elif s.PursuerIdx >= 0 then "VERFOLGT"
        elif s.RaidTarget >= 0 then "ANGRIFFSFLÜGEL"
        elif s.ClaireIntent = PilotPersonality.Kind.Loyal then "DECKT DICH"
        elif s.ClaireIntent = PilotPersonality.Kind.Aggressive then "ANGRIFF"
        elif s.ClaireCovered then "DEIN HECK"
        else "FLÜGEL"

    let private shadowRole (s: PrologueState) slot =
        let pilot = s.WingPairs.[4 + slot]
        if PrologueWing.veiled s (PrologueWing.firstWraith + slot) then "NOTPROTOKOLL"
        elif PrologueWing.stricken s (PrologueWing.firstWraith + slot) then
            (match s.Strike.Mode with
             | StrikeMode.Hunted -> "VERFOLGT"
             | StrikeMode.Locked -> "IM VISIER"
             | _ -> "BRENNT")
        elif pilot.Joined then "BOMBER"
        elif s.SquadTarget >= 0 && pilot.Target = s.SquadTarget then "DEIN ZIEL"
        elif s.Strike.Mode = StrikeMode.Hunted then "HILFT"
        elif pilot.Target >= 0 then "DECKT DICH"
        else "FLÜGEL"

    // Auf kleinen Bildschirmen steht dort der Funk. Dann bleibt es bei Claires Zeile unter dem Gravidar.
    let private squadPanelFits (hud: Hud) = hud.Width >= 1100.0 && hud.Height >= 640.0

    /// Staffeltafel über dem Reaktor: wer fliegt mit, was tut er gerade, wie steht es um ihn.
    let private drawSquadPanel (s: PrologueState) (hud: Hud) =
        if squadPanelFits hud then
            let ctx = hud.Ctx
            let width = Hud.gaugeBarWidth hud.Width + 118.0
            let x, y, height = 12.0, hud.Height - 395.0, 88.0
            hud.Reserved.Add(HudLayout.rect x y width height)
            let fill color = ctx.fillStyle <- U3.Case1 color
            ctx.save ()
            fill "rgba(3,12,23,0.87)"
            ctx.fillRect (x, y, width, height)
            ctx.strokeStyle <- U3.Case1 "#204154"
            ctx.lineWidth <- 1.0
            ctx.strokeRect (x + 0.5, y + 0.5, width - 1.0, height - 1.0)
            ctx.textBaseline <- "middle"
            ctx.font <- "600 12px ui-monospace, Consolas, monospace"
            let row n name role gone (ally: AllyShip) =
                let line = y + 17.0 + 27.0 * float n
                let hull = clamp 0.0 1.0 (ally.Hull / ally.MaxHull)
                ctx.textAlign <- "left"
                fill (if ally.Alive then HudContacts.FriendTint else "#6d7f8c")
                ctx.fillText (name, x + 12.0, line)
                if ally.Alive then
                    let alarm = role = "VERFOLGT" || role = "IM VISIER" || role = "BRENNT"
                    fill (if alarm then "#ff7963" elif role = "NOTPROTOKOLL" then VeilTint elif role = "DEIN ZIEL" || role = "BOMBER" then HudContacts.TargetTint else "#b9d3de")
                    ctx.fillText (role, x + 74.0, line, width - 154.0)
                    ctx.textAlign <- "right"
                    fill "#8fb0be"
                    ctx.fillText (HudContacts.distanceText (Vec3.distance ally.Position s.Wraith.Position), x + width - 12.0, line)
                    fill "#233e51"
                    ctx.fillRect (x + 12.0, line + 9.0, width - 24.0, 2.0)
                    fill (if ally.HitFlash > 0.35 then "#fff2c9" elif hull < 0.35 then "#ff7963" else HudContacts.FriendTint)
                    ctx.fillRect (x + 12.0, line + 9.0, (width - 24.0) * hull, 2.0)
                else ctx.fillText (gone, x + 74.0, line)
            row 0 "ZWEI" (shadowRole s 0) (if s.Strike.Veils.[0].Jumped then "GESPRUNGEN" else "SIGNAL VERLOREN") s.Allies.[PrologueWing.firstWraith]
            row 1 "DREI" (shadowRole s 1) "SIGNAL VERLOREN" s.Allies.[PrologueWing.firstWraith + 1]
            row 2 "SILEX" (claireRole s) "SIGNAL VERLOREN" s.Allies.[int AllyKind.AllyBeryllium]
            ctx.restore ()

    /// Gleiche Raumprojektion wie im regulären Flug. Die Halbdistanz
    /// entspricht der Reichweite der Lanze. Die Spitze zeigt die Höhe an.
    /// Verbündete sind grüne Deltas, Gegner rot, das gewählte Ziel gold.
    let private drawWingRadar (s: PrologueState) (hud: Hud) =
        let w = s.Wraith
        let range = ArcLance.range * 2.0
        Hud.drawRadarBase hud range 0.0 0.0
        let contact = Hud.radarContact hud range w.Position (Quat.conjugate w.Rotation)
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        // Der Verband steht auch jenseits der Reichweite auf dem Rand, damit die Richtung bleibt.
        for ally in s.Allies do
            if ally.Alive && not (obj.ReferenceEquals(ally, claire)) then
                contact ally.Position HudContacts.FriendTint HudContacts.Delta (if ally.Kind = AllyKind.AllyOsmium || ally.Kind = AllyKind.AllyWraith then 4.4 else 3.2) 0.0
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && i <> s.TargetIdx && Vec3.distanceSq e.Position w.Position <= range * range then
                // Claires Verfolger trägt einen Ring um den Punkt.
                if armored e then contact e.Position HudContacts.HostileTint HudContacts.Square 3.2 0.0
                elif i = s.PursuerIdx || e.Role = AetherRole.Stalker then contact e.Position HudContacts.HostileTint HudContacts.Circle 4.4 2.0
                else
                    if i = s.CoverTarget then contact e.Position HudContacts.FriendTint HudContacts.Circle 4.8 0.0
                    contact e.Position HudContacts.HostileTint HudContacts.Circle 2.3 2.3
        if claire.Alive then contact claire.Position HudContacts.FriendTint HudContacts.Delta 4.4 1.3
        if s.TargetIdx >= 0 && s.TargetIdx < s.Enemies.Count && s.Enemies.[s.TargetIdx].Alive then
            contact s.Enemies.[s.TargetIdx].Position HudContacts.TargetTint HudContacts.Circle 5.2 1.6
        Hud.drawRadarCenter hud range
        // Neben dem Gravidar ist erst ab dieser Breite Platz bis zur Waffenanzeige.
        if hud.Width >= 816.0 then Hud.drawRadarReadout hud else hud.RadarReadout <- false
        if claire.Alive && not (squadPanelFits hud) then
            let role = claireRole s
            hud.Ctx.fillStyle <- U3.Case1 HudContacts.FriendTint
            hud.Ctx.textAlign <- "center"
            hud.Ctx.textBaseline <- "top"
            hud.Ctx.fillText ("SILEX · " + role + " · " + HudContacts.distanceText (Vec3.distance claire.Position w.Position), hud.Width * 0.5, hud.Height - 31.0, 174.0)

    let private battleObjective (s: PrologueState) (hud: Hud) =
        let flagship = s.Allies.[int AllyKind.AllyOsmium]
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        let hp = clamp 0.0 1.0 (flagship.Hull / flagship.MaxHull)
        let bomber = PrologueWing.nearestBomber s s.Wraith.Position -1
        let title =
            let wing = if s.ClaireRescued then "SILEX IN SICHERHEIT" elif claire.Alive then sprintf "SILEX %.0f %%" (100.0 * claire.Hull / claire.MaxHull) else "SILEX · SIGNALVERLUST"
            let tug =
                if s.TugEscaped then "KRANICH DURCH"
                elif s.Beats &&& BeatTugDown <> 0 then "KRANICH HAVARIERT"
                else sprintf "KRANICH %.0f %%" (100.0 * s.Allies.[2].Hull / s.Allies.[2].MaxHull)
            let mutable signals = 1
            for i = PrologueWing.firstWraith to s.Allies.Length - 1 do
                if s.Allies.[i].Alive then signals <- signals + 1
            sprintf "MERIAN %.0f %%   /   %s   /   %s   /   WRAITH %d/3" (100.0 * hp) wing tug signals
        let hint =
            if s.Returning then "Rückkurs zum Verband"
            elif s.Strike.Mode = StrikeMode.Hunted then
                let locked = s.TargetIdx >= 0 && s.TargetIdx < s.Enemies.Count && s.Enemies.[s.TargetIdx].Role = AetherRole.Stalker
                sprintf "%s wird gejagt · %s · noch %.0f s" (PrologueStrike.shortName s)
                    (if locked then "Verfolger abschießen" else "[T] Verfolger erfassen") (ceil (PrologueStrike.remaining s))
            elif s.Strike.Mode = StrikeMode.Locked then "Die Tilgung zielt auf " + PrologueStrike.shortName s
            elif s.Strike.Mode = StrikeMode.Burning then PrologueStrike.shortName s + " brennt"
            elif s.Strike.Mode = StrikeMode.Veiled then PrologueStrike.shortName s + " · Notfallprotokoll läuft"
            elif s.Duel = 1 && s.AceMode = 3 then "VOLLZUG-01 sitzt im Heck · hart ausbrechen!"
            elif s.Duel = 1 && s.AceGuard > -2.0 then
                (if s.AceStage >= 2 then "VOLLZUG-01 brennt · Notschild · letzter Gang" else "VOLLZUG-01 getroffen · Notschild · er setzt neu an")
            elif bomber >= 0 then
                let victim = if s.Wave = 2 && not s.TugEscaped && s.Beats &&& BeatTugDown = 0 then "Kranich" else "Merian"
                if s.RaidTarget < 0 then "Bomber auf die " + victim + " · [T] Ziel für die Rotte markieren"
                else
                    let mutable count = 0
                    for i = 0 to s.WingPairs.Length - 1 do
                        if s.WingPairs.[i].Joined && s.Allies.[6 + i].Alive then count <- count + 1
                    sprintf "Bomber vor dem Abwurf stoppen · %d Jäger an deinem Flügel" count
            elif s.Duel = 1 && s.AceMode = 4 then "VOLLZUG-01 weicht aus · dranbleiben"
            elif s.Duel = 1 then "Duell · VOLLZUG-01 abschießen"
            elif s.Duel = 2 && s.DuelNote > 0.0 then "Duell gewonnen · Schild und Nachbrenner wieder voll"
            elif s.OfferPursuer then "Silex decken · [T] Verfolger erfassen"
            elif s.PursuerIdx >= 0 then "Silex decken · Verfolger ausschalten"
            elif s.MarkTimer > 0.0 then "AETHER hat die Wraith als Sonderziel markiert"
            elif s.ReliefTimer > 0.0 then "Merian entlastet · Schweres Schiff ausgeschaltet"
            elif s.ClaireCovered && not s.Wave2Spawned then "Silex · Heck frei · zusätzliche Deckung aktiv"
            elif s.BattleTime < s.ClaireCallUntil && claire.Alive && claire.Hull >= 0.5 * claire.MaxHull then
                "SILEX  »" + s.ClaireCall + "«"
            elif s.Wave = 1 && s.Kills = 0 && s.SquadTarget < 0 then "[T] markiert ein Ziel · Zwei und Drei greifen es mit an"
            else "Schütze die Merian vor AETHER."
        let struct (time, direction) = incomingFire s
        let status =
            if time < infinity then
                let tenths = int (ceil (time*10.0))
                let alert = if s.MultiLock then "MEHRFACH-AUFSCHALTUNG · " else ""
                sprintf "%sBESCHUSS · %s · %d,%d s" alert direction (tenths / 10) (tenths % 10)
            elif s.MultiLock then "WARNUNG · MEHRFACH-AUFSCHALTUNG"
            elif s.BattleTime < s.JumpUntil then sprintf "AETHER · Einsprung %02d   /   %d feindliche Kontakte" s.JumpCount (s.Enemies |> Seq.sumBy (fun e -> if e.Alive then 1 else 0))
            elif s.Wraith.Drift then "DRIFT · Flugrichtung bleibt erhalten · [V] loslassen zum Einlenken"
            else sprintf "Welle %d · %d Abschüsse · [T/N] Ziel · [2] 33 %% Schub · [V] Drift" s.Wave s.Kills
        Hud.drawObjective hud title hint status hp (s.MultiLock || time < infinity)


    /// Ansage zum Zweikampf in der Bildmitte und Warnung, solange VOLLZUG-01 im Heck sitzt.
    let private duelBanner (s: PrologueState) (hud: Hud) =
        let ctx = hud.Ctx
        let centre = hud.Width * 0.5
        if s.DuelNote > 0.0 && (s.Duel = 1 || s.Duel = 2) then
            let title, sub, tint =
                if s.Duel = 1 then "DUELL · AETHER VOLLZUG-01", "AUDIT-09 schickt den Vollstrecker. Abschießen, bevor er im Heck sitzt.", "#ff7a68"
                else "VOLLZUG-01 ABGESCHRIEBEN", "Duell gewonnen · Schild und Nachbrenner wieder voll", "#8cf0a0"
            let y = hud.Height * 0.25
            ctx.save ()
            ctx.globalAlpha <- clamp 0.0 1.0 (s.DuelNote / 0.6)
            ctx.textAlign <- "center"
            ctx.textBaseline <- "middle"
            ctx.fillStyle <- U3.Case1 "rgba(3, 12, 23, 0.72)"
            ctx.fillRect (centre - 300.0, y - 24.0, 600.0, 66.0)
            ctx.fillStyle <- U3.Case1 tint
            ctx.fillRect (centre - 300.0, y - 24.0, 600.0, 2.0)
            ctx.font <- "600 24px ui-monospace, Consolas, monospace"
            ctx.fillText (title, centre, y, 580.0)
            ctx.font <- "13px ui-monospace, Consolas, monospace"
            ctx.fillStyle <- U3.Case1 "#d6e4ea"
            ctx.fillText (sub, centre, y + 26.0, 580.0)
            ctx.restore ()
            hud.Reserved.Add(HudLayout.rect (centre - 300.0) (y - 24.0) 600.0 66.0)
        elif s.Duel = 1 && s.AceMode = 3 && s.AceIdx >= 0 && s.AceIdx < s.Enemies.Count then
            let range = Vec3.distance s.Wraith.Position s.Enemies.[s.AceIdx].Position
            let y = hud.Height * 0.5 + 104.0
            ctx.save ()
            ctx.globalAlpha <- 0.7 + 0.3 * sin (s.TotalTime * 11.0)
            ctx.textAlign <- "center"
            ctx.textBaseline <- "middle"
            ctx.font <- "600 15px ui-monospace, Consolas, monospace"
            ctx.fillStyle <- U3.Case1 "#ff6b5c"
            ctx.fillText (sprintf "▼ VOLLZUG-01 IM HECK · %.0f m ▼" range, centre, y)
            ctx.restore ()
            hud.Reserved.Add(HudLayout.rect (centre - 150.0) (y - 11.0) 300.0 22.0)

    /// Meldung zu Zwei und Drei. Die Ansage zum Zweikampf geht vor.
    let private strikeBanner (s: PrologueState) (hud: Hud) =
        let left = s.Strike.NoteUntil - s.BattleTime
        if left > 0.0 && s.DuelNote <= 0.0 && not s.EscalationStarted then
            let ctx = hud.Ctx
            let centre = hud.Width * 0.5
            let y = hud.Height * 0.25
            ctx.save ()
            ctx.globalAlpha <- clamp 0.0 1.0 (left / 0.6)
            ctx.textAlign <- "center"
            ctx.textBaseline <- "middle"
            ctx.fillStyle <- U3.Case1 "rgba(3, 12, 23, 0.72)"
            ctx.fillRect (centre - 260.0, y - 24.0, 520.0, 66.0)
            ctx.fillStyle <- U3.Case1 (match s.Strike.NoteKind with StrikeNote.Rescue -> "#8cf0a0" | StrikeNote.Veil -> VeilTint | _ -> "#ff7a68")
            ctx.fillRect (centre - 260.0, y - 24.0, 520.0, 2.0)
            ctx.font <- "600 22px ui-monospace, Consolas, monospace"
            ctx.fillText (s.Strike.Note, centre, y, 500.0)
            ctx.font <- "13px ui-monospace, Consolas, monospace"
            ctx.fillStyle <- U3.Case1 "#d6e4ea"
            ctx.fillText (s.Strike.NoteText, centre, y + 26.0, 500.0)
            ctx.restore ()
            hud.Reserved.Add(HudLayout.rect (centre - 260.0) (y - 24.0) 520.0 66.0)

    let private batteryCharge (e: PrologueEnemy) =
        match e.MainBattery, e.BeamMount with
        | Some beam, _ | _, Some (_,beam) -> beam.Charge / beam.Profile.ChargeTime
        | _ -> 0.0

    let drawBattleHud (s: PrologueState) (hud: Hud) (camera: Camera) (input: InputState) (renderer: Renderer) (batches: PrologueModels.Batches) =
        let viewProj = renderer.ViewProj
        let ctx = hud.Ctx
        let w = s.Wraith
        let width, height = hud.Width, hud.Height
        let origin = laserOrigin w
        let forward = Quat.forward w.Rotation
        let project (p: Vec3) = Hud.project hud viewProj p.X p.Y p.Z
        let target = s.TargetIdx
        let active = target >= 0 && target < s.Enemies.Count && s.Enemies.[target].Alive
        let attacker = pickAttacker s
        let depth = if active then Vec3.dot (s.Enemies.[target].Position - origin) forward else 0.0
        let struct (x, y, visible) = Hud.projectSight hud viewProj origin forward depth
        let sight = HudLayout.around x y (if camera.Mode = Cockpit then 68.0 else 38.0)
        ctx.save ()
        Hud.drawFlightFrame hud camera.Mode w.Alive (w.Hull / w.MaxHull) w.Boost w.DamageFlash
        Hud.drawDriftMarker hud viewProj w.Position w.Velocity
        if visible then hud.Reserved.Add sight
        // Der Randwinkel und der persönliche Marker gehören nur Claire.
        for i = 0 to s.Allies.Length - 1 do
            let ally = s.Allies.[i]
            if ally.Alive then
                let claire = i = 4
                let flagship = i = 0
                let joined = i >= 6 && s.WingPairs.[i - 6].Joined
                let shadow = ally.Kind = AllyKind.AllyWraith
                let stricken = PrologueWing.stricken s i
                let label =
                    if i < 6 then allyTags.[i]
                    elif shadow then
                        let name = if i = PrologueWing.firstWraith then "ZWEI" else "DREI"
                        if stricken then name + " · " + shadowRole s (i - PrologueWing.firstWraith) else name
                    elif joined then ally.Callsign + " · FLÜGEL"
                    else ally.Callsign
                if PrologueWing.veiled s i then
                    // Auf der springenden Maschine liegt kein Zeichen, ihr Schild weicht daneben aus.
                    project ally.Position
                    if Hud.onScreen hud then
                        let clear = clamp 26.0 90.0 (height * 8.0 / Vec3.distance camera.Position ally.Position)
                        hud.Reserved.Add(HudLayout.around hud.ScreenX hud.ScreenY clear)
                Hud.drawFriend hud viewProj w.Position ally.Position label (ally.Hull / ally.MaxHull)
                    (if stricken then 95 elif claire then 90 elif shadow then 80 elif flagship then 70 elif joined then 60 else 35) (claire || flagship || stricken) false

        // Lage vor den Markern: Zahl der Gegner und die kleinsten Entfernungen.
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive then Hud.noteHostile hud (Vec3.distance w.Position e.Position)
        let marker (e: PrologueEnemy) selected pursuing =
            project e.Position
            let distance = Vec3.distance w.Position e.Position
            let duel = e.Role = AetherRole.Ace
            let attacking = pursuing || duel || enemyObjective s e = "WRAITH"
            if selected || Hud.onScreen hud || attacking || distance < 250.0 || Hud.isNearest hud distance then
                Hud.drawEnemyMarker hud (width / height) e.Radius distance selected (e.HitFlash > 0.35)
                    (batteryCharge e > 0.0) attacking false "" (if pursuing then "VERFOLGER" elif duel then "VOLLZUG-01" elif PrologueWing.inbound e then "BOMBER" else "")
                    (Hud.rangeShown hud x y selected attacking distance)
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && i <> target then marker e false (i = s.PursuerIdx || e.Role = AetherRole.Stalker)
        if active then
            let e = s.Enemies.[target]
            marker e true (target = s.PursuerIdx || e.Role = AetherRole.Stalker)
            let inView, tx, ty = Hud.onScreen hud, hud.ScreenX, hud.ScreenY
            let lead =
                if armored e then ValueNone
                elif not w.Arc.Selected then laserLead origin e
                elif Vec3.distance w.Position e.Position <= ArcLance.range then ValueSome e.Position
                else ValueNone
            match lead with
            | ValueSome point when visible ->
                project point
                if Hud.onScreen hud then Hud.drawLead hud x y inView tx ty
            | _ -> ()

        // Nur die Anzeige folgt dem Hauptspiel. Die Lanze und Niob behalten ihre Zielregeln.
        Hud.drawReticle hud input camera.Mode camera.OpticsActive x y visible false s.HitMarkerTimer false (s.KillFlashTimer * 0.6 / 1.1)
        if visible && s.Support.LockTime > 0.0 then
            let start = -Math.PI * 0.5
            ctx.strokeStyle <- U3.Case1 "#ffcc7c"
            ctx.lineWidth <- 2.5
            ctx.beginPath ()
            ctx.arc (x,y,27.0,start,start + Math.PI * 2.0 * s.Support.LockTime / lockDuration s.Enemies.[s.Support.LockTarget])
            ctx.stroke ()
        let mutable aimedSystem = ValueNone
        if not w.Arc.Selected then
            let mark (part: CapitalSystem) lead =
                project lead
                if Hud.onScreen hud then
                    let px, py = hud.ScreenX, hud.ScreenY
                    let tint =
                        if part.Integrity <= 0.0 then "#78909f"
                        elif part.Part = CapitalPart.Shield then "#77cfff"
                        else "#ffb366"
                    ctx.strokeStyle <- U3.Case1 tint
                    ctx.lineWidth <- 1.5
                    ctx.strokeRect (px-5.0, py-5.0, 10.0, 10.0)
                    if part.Integrity > 0.0 then
                        ctx.fillStyle <- U3.Case1 tint
                        ctx.fillRect (px-5.0,py+7.0,10.0 * part.Integrity / part.MaxIntegrity,2.0)
                    else
                        ctx.beginPath ()
                        ctx.moveTo (px-5.0,py+5.0)
                        ctx.lineTo (px+5.0,py-5.0)
                        ctx.stroke ()
            let struct (idx, point, strength, system) = laserAssist s mark
            aimedSystem <- system
            if idx >= 0 then
                project point
                if Hud.onScreen hud then
                    ctx.fillStyle <- U3.Case1 "#7fffff"
                    ctx.beginPath ()
                    ctx.arc (hud.ScreenX, hud.ScreenY, 1.5 + 2.0 * strength, 0.0, 2.0 * Math.PI)
                    ctx.fill ()

        Hud.drawGauges hud input 0.0 DuelFlight.Optimum
            { Shield = w.Shield / w.MaxShield; Hull = w.Hull / w.MaxHull
              Speed = Vec3.length w.Velocity; Throttle = w.Throttle; Brake = Input.isDown input GameAction.Brake
              Boost = w.BoostReserve; BoostLocked = w.BoostLocked; MatchSpeed = active && s.MatchTarget = target
              Alive = w.Alive; Overdrive = false }
        WraithPower.draw hud w.Shields w.ShieldSector w.ShieldFlash w.Power (Input.isDown input GameAction.ScanRelic)
        battleObjective s hud
        duelBanner s hud
        strikeBanner s hud
        drawSquadPanel s hud
        if width >= 760.0 then drawWingRadar s hud
        hud.Reserved.Add(HudLayout.rect 0.0 0.0 width 32.0)
        hud.Reserved.Add(HudLayout.rect (width - 248.0) (height - 174.0) 236.0 164.0)
        let hasMessage = s.Messages.Count > 0 && s.BattleTime < s.MessageUntil
        if hasMessage then hud.Reserved.Add(HudLayout.rect 16.0 124.0 (min 560.0 (width - 268.0)) 68.0)
        if (PrologueWing.onAir s).IsSome then
            // Der Funk steht auf kleinen Bildschirmen unter dem Auftrag, sonst über dem Radar.
            if width < 1100.0 || height <= 570.0 then
                hud.Reserved.Add(HudLayout.rect 16.0 (if hasMessage then 196.0 else 124.0) (min 560.0 (width - 268.0)) 88.0)
            else
                hud.Reserved.Add(HudLayout.rect (width * 0.5 - 270.0) (height - 214.0) 540.0 88.0)
        if active then
            let e = s.Enemies.[target]
            let delta = e.Position - w.Position
            let distance = Vec3.length delta
            let closing = Vec3.dot (w.Velocity - e.Velocity) delta / max 0.001 distance
            let charge = batteryCharge e
            let objective = enemyObjective s e
            let state =
                if ValueOption.isSome aimedSystem then
                    let part = ValueOption.get aimedSystem
                    sprintf "%s %.0f %%" part.Label (100.0 * part.Integrity / part.MaxIntegrity)
                elif charge > 0.0 then "STRAHLKANONE LÄDT"
                elif e.IsCapital then
                    let count = e.Systems |> Array.sumBy (fun part -> if part.Integrity <= 0.0 then 1 else 0)
                    sprintf "SYSTEME AUS %d/%d" count e.Systems.Length
                elif armored e then "NUR TORPEDOS"
                elif target = s.PursuerIdx then "VERFOLGT SILEX"
                elif e.Role = AetherRole.Stalker then "JAGT " + PrologueStrike.shortName s
                elif e.Role = AetherRole.Ace then
                    (match s.AceMode with
                     | 3 -> "IM HECK DER WRAITH"
                     | 4 -> "WEICHT AUS"
                     | 1 -> "DREHT AB"
                     | 2 -> "SETZT SICH INS HECK"
                     | _ -> "ANLAUF")
                elif objective = "WRAITH" then "JAGT DIE WRAITH"
                elif e.Role = AetherRole.Bomber then
                    if e.BombAway then "ABGEWORFEN · RÜCKFLUG"
                    else
                        let victim = if e.Objective = "KRANICH" then s.Allies.[2] else s.Allies.[0]
                        let eta = max 0.0 (Vec3.distance victim.Position e.Position - 525.0) / e.Speed
                        sprintf "ABWURF IN %.1f s" eta
                elif e.Role = AetherRole.Line then "FEUERLINIE"
                elif e.Role = AetherRole.Escort then "GELEITSCHUTZ"
                elif e.Role = AetherRole.Wing || e.Role = AetherRole.Hunter then
                    let fi = flightIndex s e.Flight
                    if s.BattleTime >= e.BreakAt && s.BattleTime < e.BreakAt + 1.7 then "WEICHT AUS"
                    elif fi >= 0 && s.Flights.[fi].Held then "RESERVE"
                    elif fi >= 0 && s.Flights.[fi].Leg = 1 then "DREHT AB"
                    elif fi >= 0 && s.Flights.[fi].Leg = 2 then "SAMMELT SICH"
                    else "ANFLUG"
                else "ANGRIFF"
            let box = HudLayout.monitorBox width height sight hud.Reserved
            hud.Reserved.Add box
            let urgent = charge > 0.0 || target = s.PursuerIdx || e.Role = AetherRole.Stalker || (e.Role = AetherRole.Ace && s.AceMode = 3)
            if box.H > 104.0 then
                let source =
                    if attacker < 0 then ""
                    else
                        let offset = s.Enemies.[attacker].Position - w.Position
                        TargetMonitor.bearing w.Rotation offset + " " + HudContacts.distanceText (Vec3.length offset)
                HudContacts.drawTargetHeader ctx box e.Name distance closing
                let kind = int e.Kind
                TargetMonitor.draw ctx renderer batches.Monitor batches.Enemies.[kind] kind width height box
                    w.Rotation e.Rotation delta (clamp 0.0 1.0 (e.Hull/e.MaxHull)) e.HitFlash objective source
                HudContacts.drawTargetState ctx box state urgent charge
            else
                let detail = if objective = "—" || state.Contains objective then state else state + " → " + objective
                HudContacts.drawTargetPanel ctx box e.Name distance closing 0.0 0.0 e.Hull e.MaxHull detail urgent charge
        Hud.drawWorldMarkers hud
        ctx.restore ()
