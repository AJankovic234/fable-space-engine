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
            if ally.Alive && ally.Kind <> AllyKind.AllyBeryllium then
                contact ally.Position HudContacts.FriendTint HudContacts.Delta (if ally.Kind = AllyKind.AllyOsmium then 4.4 else 3.2) 0.0
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && i <> s.TargetIdx && Vec3.distanceSq e.Position w.Position <= range * range then
                // Claires Verfolger trägt einen Ring um den Punkt.
                if armored e then contact e.Position HudContacts.HostileTint HudContacts.Square 3.2 0.0
                elif i = s.PursuerIdx then contact e.Position HudContacts.HostileTint HudContacts.Circle 4.4 2.0
                else
                    if i = s.CoverTarget then contact e.Position HudContacts.FriendTint HudContacts.Circle 4.8 0.0
                    contact e.Position HudContacts.HostileTint HudContacts.Circle 2.3 2.3
        if claire.Alive then contact claire.Position HudContacts.FriendTint HudContacts.Delta 4.4 1.3
        if s.TargetIdx >= 0 && s.TargetIdx < s.Enemies.Count && s.Enemies.[s.TargetIdx].Alive then
            contact s.Enemies.[s.TargetIdx].Position HudContacts.TargetTint HudContacts.Circle 5.2 1.6
        Hud.drawRadarCenter hud range
        // Neben dem Gravidar ist erst ab dieser Breite Platz bis zur Waffenanzeige.
        if hud.Width >= 816.0 then Hud.drawRadarReadout hud else hud.RadarReadout <- false
        if claire.Alive then
            let role =
                if claire.Hull < 0.2 * claire.MaxHull then "OHNE SCHUB"
                elif claire.Hull < 0.5 * claire.MaxHull then "RÜCKZUG"
                elif s.PursuerIdx >= 0 then "VERFOLGT"
                elif s.ClaireIntent = PilotPersonality.Kind.Loyal then "DECKT DICH"
                elif s.ClaireIntent = PilotPersonality.Kind.Aggressive then "ANGRIFF"
                else "FLÜGEL"
            hud.Ctx.fillStyle <- U3.Case1 HudContacts.FriendTint
            hud.Ctx.textAlign <- "center"
            hud.Ctx.textBaseline <- "top"
            hud.Ctx.fillText ("SILEX · " + role + " · " + HudContacts.distanceText (Vec3.distance claire.Position w.Position), hud.Width * 0.5, hud.Height - 31.0, 174.0)

    let private battleObjective (s: PrologueState) (hud: Hud) =
        let flagship = s.Allies.[int AllyKind.AllyOsmium]
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        let hp = clamp 0.0 1.0 (flagship.Hull / flagship.MaxHull)
        let title = sprintf "NULL-SIGNATUR  /  FTA MERIAN  %.0f %%" (100.0 * hp)
        let hint =
            if s.Returning then "Rückkurs zum Verband"
            elif s.Duel = 1 && s.AceMode = 3 then "VOLLZUG-01 sitzt im Heck · hart ausbrechen!"
            elif s.Duel = 1 && s.AceGuard > -2.0 then
                (if s.AceStage >= 2 then "VOLLZUG-01 brennt · Notschild · letzter Gang" else "VOLLZUG-01 getroffen · Notschild · er setzt neu an")
            elif s.Duel = 1 && s.AceMode = 4 then "VOLLZUG-01 weicht aus · dranbleiben"
            elif s.Duel = 1 then "Duell · VOLLZUG-01 abschießen"
            elif s.Duel = 2 && s.DuelNote > 0.0 then "Duell gewonnen · Schild und Nachbrenner wieder voll"
            elif s.OfferPursuer then "Silex decken · [T] Verfolger erfassen"
            elif s.PursuerIdx >= 0 then "Silex decken · Verfolger ausschalten"
            elif s.MarkTimer > 0.0 then "AETHER hat die Wraith als Sonderziel markiert"
            elif s.ReliefTimer > 0.0 then "Merian entlastet · Schweres Schiff ausgeschaltet"
            elif s.ClaireCovered && s.BattleTime < 74.0 then "Silex · Heck frei"
            elif s.BattleTime < s.ClaireCallUntil && claire.Alive && claire.Hull >= 0.5 * claire.MaxHull then
                "SILEX  »" + s.ClaireCall + "«"
            else "Schütze die Merian vor AETHER."
        let struct (time, direction) = incomingFire s
        let status =
            if time < infinity then
                let tenths = int (ceil (time*10.0))
                let alert = if s.MultiLock then "MEHRFACH-AUFSCHALTUNG · " else ""
                sprintf "%sBESCHUSS · %s · %d,%d s" alert direction (tenths / 10) (tenths % 10)
            elif s.MultiLock then "WARNUNG · MEHRFACH-AUFSCHALTUNG"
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
        // Alle sechs Verbündeten tragen Name und Entfernung. Claire und das Flaggschiff
        // behalten außerhalb des Bilds einen grünen Randwinkel.
        for ally in s.Allies do
            if ally.Alive then
                let claire = ally.Kind = AllyKind.AllyBeryllium
                let flagship = ally.Kind = AllyKind.AllyOsmium
                Hud.drawFriend hud viewProj w.Position ally.Position allyTags.[int ally.Kind] (ally.Hull / ally.MaxHull)
                    (if claire then 90 elif flagship then 70 else 40) (claire || flagship) false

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
                    (batteryCharge e > 0.0) attacking false "" (if pursuing then "VERFOLGER" elif duel then "VOLLZUG-01" else "")
                    (Hud.rangeShown hud x y selected attacking distance)
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && i <> target then marker e false (i = s.PursuerIdx)
        if active then
            let e = s.Enemies.[target]
            marker e true (target = s.PursuerIdx)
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
        if width >= 760.0 then drawWingRadar s hud
        hud.Reserved.Add(HudLayout.rect 0.0 0.0 width 32.0)
        hud.Reserved.Add(HudLayout.rect (width - 248.0) (height - 174.0) 236.0 164.0)
        if s.ActiveRadio.IsSome then
            // Der Funk steht auf kleinen Bildschirmen unter dem Auftrag, sonst über dem Radar.
            if width < 1100.0 || height <= 570.0 then
                hud.Reserved.Add(HudLayout.rect 16.0 124.0 (min 560.0 (width - 268.0)) 88.0)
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
                elif e.Role = AetherRole.Ace then
                    (match s.AceMode with
                     | 3 -> "IM HECK DER WRAITH"
                     | 4 -> "WEICHT AUS"
                     | 1 -> "DREHT AB"
                     | 2 -> "SETZT SICH INS HECK"
                     | _ -> "ANLAUF")
                elif objective = "WRAITH" then "JAGT DIE WRAITH"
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
            let urgent = charge > 0.0 || target = s.PursuerIdx || (e.Role = AetherRole.Ace && s.AceMode = 3)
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
