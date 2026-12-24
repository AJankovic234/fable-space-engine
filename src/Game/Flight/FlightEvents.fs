module SpaceEngine.FlightEvents

open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.MissionFlow
open SpaceEngine.DockSession
open SpaceEngine.SectorTravel

/// Wertet die Ereignisse der Simulation aus: Punkte, Treffer-Feedback, Sound, Spielende.
let internal processEvents (scene: Scene) =
    let events = scene.World.Events
    let player = scene.World.Player
    let mutable closestPass = None

    let playing =
        match scene.State with
        | Playing -> true
        | _ -> false

    /// Holt die Raubwanze die Kapsel heraus, treibt das Schiff leer weiter, statt zu explodieren.
    let hollow victim slot =
        match victim with
        | Team.Enemy -> slot >= 0 && slot < scene.World.Enemies.Length && scene.World.Enemies.[slot].Juice.Hollow
        | Team.Wingman -> scene.World.Wingman |> Option.exists (fun ship -> ship.Juice.Hollow)
        | _ -> player.Juice.Hollow
    let tell message seconds =
        scene.Hud.RewardText <- message
        scene.Hud.RewardTime <- seconds

    for i in 0 .. events.Count - 1 do
        CombatLights.observe scene.CombatLights scene.World events.[i]
        match events.[i] with
        | AsteroidDestroyed(radius, team, position) ->
            if playing then
                Sound.explosionAt scene.Sound (System.Math.Min(1.2, radius * 0.06)) position

                if team = Team.Player then
                    scene.Score <- scene.Score + (10 + int radius) * scene.Hud.Combo
        | OreCrustHit(_, remaining) ->
            if playing then
                scene.Hud.RewardText <- "ERZKRUSTE " + string (int (ceil (remaining * 100.0))) + " % · WEITERFEUERN"
                scene.Hud.RewardTime <- 0.6
        | MineralReleased(position, kind, count) ->
            if playing then
                Salvage.spawn scene.Pickups position kind count
                Sound.mineralCrack scene.Sound position
                scene.Hud.RewardText <- "MINERALIEN FREIGELEGT · HINFLIEGEN & EINSAMMELN"
                scene.Hud.RewardTime <- 3.0
        | StackRescue ->
            scene.SaveDirty <- true
            Hud.notify scene.Hud "NOTFALL-SYNC" "Hülle auf 30 %, Schild voll. Rettung für diesen Sektor verbraucht." 5.0
            Sound.shieldDown scene.Sound
        | ShipDestroyed(Team.Enemy, position, 0) when playing && FlightSchool.onRange scene.School.Step ->
            let bounty = FlightSchool.targetDown scene.School
            if bounty > 0 then Economy.earn scene.Wallet bounty false
            scene.Hud.RewardText <- if bounty > 0 then "ZIEL BESTÄTIGT · +100 CR ÜBUNGSPRÄMIE" else "ZIEL BESTÄTIGT"
            scene.Hud.RewardTime <- 2.0
            Hud.confirmKill scene.Hud
            if not (hollow Team.Enemy 0) then Sound.explosionAt scene.Sound 1.2 position
            if scene.School.Step = FlightSchool.MovingTarget then launchTrainingDrone scene
            else clearScreen scene
            Hud.showSchool scene.School.Step
            scene.SaveDirty <- true
        | ShipDestroyed(victim, position, slot) when scene.Training.IsSome || scene.Rescue.IsSome ->
            if not (hollow victim slot) then Sound.explosionAt scene.Sound 1.5 position
            if victim = Team.Enemy then Hud.confirmKill scene.Hud
        | ShipDestroyed(victim, position, slot) ->
            // Ein nachrückendes Schiff kann denselben Platz wiederverwenden.
            match player.Systems.Focus with
            | Some (current, _) when victim = Team.Enemy && current = slot -> player.Systems.Focus <- None
            | _ -> ()
            let distance = Vec3.distance position player.Position
            let hollow = hollow victim slot

            if playing && not hollow then
                if victim = Team.Enemy && slot >= 0 && scene.Brains.[slot].Role = EnemyRole.Commander then
                    scene.SovereignWarningArmed <- false
                    Sound.clearRadio scene.Sound
                    Sound.capitalExplosionAt scene.Sound position
                else Sound.explosionAt scene.Sound 1.5 position

            if victim = Team.Enemy then
                if playing then
                    if scene.Sortie.Role <> 0 && slot >= 0 && slot < 2 then
                        scene.Sortie.Defeated <- scene.Sortie.Defeated ||| (1 <<< slot)
                        scene.SaveDirty <- true
                    scene.Kills <- scene.Kills + 1
                    if scene.Trading && scene.Phase = Fighting && scene.Sortie.Role = 0 then
                        match scene.Squadron.Wing, Crew.active scene.Crew with
                        | Some wing, Some memberState when wing.Ship.Alive ->
                            Crew.victory scene.Crew
                            Crew.equip scene.Crew.Wing memberState wing.Ship
                            scene.SaveDirty <- true
                        | _ -> ()
                    Economy.earn scene.Wallet 100 false
                    let mutable salvageHint = ""
                    if slot >= 0 then
                        let role = scene.Brains.[slot].Role
                        let dropped = Salvage.spawnWreck scene.Pickups position (int role)
                        if dropped > 0 then
                            salvageHint <-
                                match role with
                                | EnemyRole.Gunship | EnemyRole.Bomber | EnemyRole.Commander -> " · PLASMAKERN & WRACKGUT FREI"
                                | EnemyRole.Blocker -> " · NAV-DATEN & WRACKGUT FREI"
                                | _ -> " · WRACKGUT FREI"
                        if PilotSkills.level scene.Pilot 0 >= 2 then
                            match role with
                            | EnemyRole.Gunship | EnemyRole.Bomber ->
                                Salvage.spawn scene.Pickups position Salvage.NavDataKind 1
                                salvageHint <- " · NAV-DATEN & WRACKGUT FREI"
                            | _ -> ()
                        if Research.has scene.Research Research.TractorField then
                            Salvage.spawn scene.Pickups position Salvage.TitaniumScrapKind 1
                    scene.Hud.RewardText <- "+100 CR" + (if hollow then " · KAPSEL GEHOLT" else "") + (if salvageHint <> "" then salvageHint elif hollow then "" else " · ABSCHUSS")
                    scene.Hud.RewardTime <- 2.5

                    if scene.Hud.ComboTimer > 0.0 then
                        scene.Hud.Combo <- System.Math.Min(4, scene.Hud.Combo + 1)
                    else
                        scene.Hud.Combo <- 1

                    scene.Hud.ComboTimer <- 8.0
                    scene.Score <- scene.Score + 100 * System.Math.Max(1, scene.Wave) * scene.Hud.Combo

                    // Schild-Boost bei jedem Abschuss; ab 3x Kombo aktiviert sich der Waffen-Overdrive
                    player.Shield <- System.Math.Min(player.MaxShield, player.Shield + (if PilotSkills.level scene.Pilot 2 >= 2 then 31.0 else 16.0))
                    player.ShieldFlash <- System.Math.Max(player.ShieldFlash, 0.45)

                    let overdriveCombo = if Research.has scene.Research Research.AetherOvercharge then 2 else 3
                    if scene.Hud.Combo >= overdriveCombo then
                        player.Overdrive <- if Research.has scene.Research Research.AetherOvercharge then 11.25 else 7.5

                    Hud.confirmKill scene.Hud

                // Nahe Explosionen ruetteln an der Kamera, grosse Schiffe staerker und weiter
                let radius = if slot >= 0 && slot < scene.World.Enemies.Length then scene.World.Enemies.[slot].Radius else 4.0
                if not hollow then scene.Shake <- scene.Shake + CombatVfx.shake radius distance
            elif victim = Team.Wingman && playing && scene.Rescue.IsSome then
                // Die Rettung setzt beide Schiffe am letzten Kontrollpunkt
                // zurück. Hier keinen mehrtägigen Crew-Ausfall eintragen.
                ()
            elif victim = Team.Wingman && playing then
                if scene.Trading && scene.Crew.Wing >= 0 then
                    let call = Crew.pilots.[scene.Crew.Wing].Call
                    Crew.eject scene.Crew
                    CrewFlight.standDown scene
                    scene.SaveDirty <- true
                    Hud.notify scene.Hud (call + " · KAPSEL GEBORGEN") "Nach zwei Sprüngen wieder einsatzbereit." 4.0
                else Hud.notify scene.Hud "FALKE 2 AUSGEFALLEN" "Bis zum nächsten Abschnitt fliegst du allein." 3.0
            elif playing then
                scene.DeathTimer <- DeathDelay
                scene.Shake <- scene.Shake + 1.5
        | ShipHit(victim, damage, shieldAbsorbed, hullDamage, broken, critical) ->
            let shieldOnly = shieldAbsorbed && hullDamage <= 1e-6
            if playing then
                Sound.hit scene.Sound shieldOnly (victim = Team.Player)
                if victim = Team.Enemy && player.Alive then
                    if Research.has scene.Research Research.ShieldSiphon then
                        player.Shield <- System.Math.Min(player.MaxShield, player.Shield + Research.siphonPoints scene.Research scene.Fleet)
                if victim = Team.Player && player.Alive then
                    // Die Kampagne prüft die Schildflanke zusätzlich bei Systemausfällen.
                    if broken && scene.Training.IsSome then Sound.shieldBreak scene.Sound
                    if critical then
                        Sound.lowHullWarn scene.Sound
                        Sound.hullCritical scene.Sound

            if victim = Team.Player then
                let shieldDamage = if shieldAbsorbed then damage - hullDamage else 0.0
                // Dauerstrahlen und Doppelsalven dürfen den Sichtstoß nicht aufaddieren.
                let kick = Hud.playerImpact scene.Hud player shieldDamage hullDamage broken
                scene.Shake <- max scene.Shake kick
            elif victim = Team.Enemy then
                Hud.confirmHit scene.Hud shieldOnly
                if broken then scene.Hud.Impacts.TargetBreak <- CombatFeedback.BreakTime
        | LaserNearMiss offset ->
            match closestPass with
            | Some nearest when Vec3.lengthSq nearest <= Vec3.lengthSq offset -> ()
            | _ -> closestPass <- Some offset
        | PlayerHitFrom direction ->
            if playing then Hud.damageFrom scene.Hud direction
        | EnemyShieldLost _ -> () // Vom Jägertraining schon im Physikschritt verarbeitet.
        | LaserFired(team, position, slot) ->
            if playing then
                if team = Team.Wingman then Sound.wingLaserAt scene.Sound position
                elif slot >= 0 && scene.Brains.[slot].Role = EnemyRole.Commander then Sound.macroCannonAt scene.Sound position
                else
                    let drooling = slot >= 0 && Ship.drools scene.World.Enemies.[slot]
                    let role = if slot < 0 then -1 elif drooling then 0 else int scene.Brains.[slot].Role
                    let kit = if drooling then ShipCatalog.shotSound ShipCatalog.Vrak 0 elif scene.Sortie.Role = CapitalFlight.Bomber then 0 else ShipCatalog.shotSound scene.Fleet.Active scene.Fleet.Kit
                    Sound.laserAt scene.Sound (team = Team.Player) position (player.Overdrive > 0.0) scene.Upgrades.[0] kit role
                    // Schwere Waffen stoßen die Kamera beim eigenen Schuss leicht an.
                    if team = Team.Player then
                        scene.Shake <- max scene.Shake (CombatVfx.recoil (int player.ShotEffect))
                        if player.LastLaserGuns >= Ship.LanceGuns then
                            Sound.laserAt scene.Sound true position (player.Overdrive > 0.0) scene.Upgrades.[0] CombatVfx.LanceEffect -1
                            scene.Shake <- max scene.Shake (CombatVfx.recoil CombatVfx.LanceEffect)
        | BladeCaught(team, _) ->
            if playing && team = Team.Player then Sound.bladeCatch scene.Sound
        | Darted(team, _) ->
            if playing && team = Team.Player then
                Sound.dart scene.Sound
                scene.Shake <- max scene.Shake 0.22
        | LanceLit(team, _) ->
            if playing && team = Team.Player then
                Sound.lanceLit scene.Sound
                scene.Shake <- max scene.Shake 0.3
        | LanceTick(team, _) ->
            if playing && team = Team.Player then
                Sound.lanceHum scene.Sound
                scene.Shake <- max scene.Shake 0.07
        | Hatched(team, _) ->
            if playing && team = Team.Player then Sound.hatch scene.Sound
        | Bitten(team, _) ->
            if playing && team = Team.Player then Sound.bite scene.Sound
        | Stung(team, _, _) ->
            if playing && team = Team.Player then
                Sound.stung scene.Sound
                scene.Shake <- max scene.Shake 0.34
        | Drained(team, rich) ->
            if playing && team = Team.Player then Sound.sip scene.Sound rich
        | Ripped(team, _, venom) ->
            if playing && team = Team.Player then
                Sound.rip scene.Sound
                scene.Shake <- max scene.Shake (0.2 + 0.4 * venom)
        | Snapped(team, _) ->
            if playing && team = Team.Player then
                Sound.snap scene.Sound
                scene.Shake <- max scene.Shake 0.25
        | NetThrown(_, position, trap) ->
            if playing then Sound.netThrown scene.Sound position trap
        | Netted(team, position, count) ->
            if playing then
                Sound.netted scene.Sound position
                if team = Team.Player then
                    if count > 1 then
                        scene.Hud.RewardText <- sprintf "%d SCHIFFE VERNÄHT" count
                        scene.Hud.RewardTime <- 1.6
                elif team = Team.Enemy && NeshSystems.held player.Web then
                    scene.Hud.RewardText <- "IM NETZ · ROLLEN MIT Q / E"
                    scene.Hud.RewardTime <- 2.0
                    scene.Shake <- max scene.Shake 0.3
        | Unwebbed(victim, _, torn) ->
            if playing && victim = Team.Player && torn then Sound.webTorn scene.Sound
        | VenomBurst(team, position) ->
            if playing then
                Sound.venomBurst scene.Sound position
                if team = Team.Player then scene.Shake <- max scene.Shake 0.16
        | Pounced(team, position) ->
            if playing then
                Sound.pounce scene.Sound position
                if team = Team.Player then scene.Shake <- max scene.Shake 0.26
        | Pierced(team, position, soft) ->
            if playing then
                Sound.pierced scene.Sound position soft
                if team = Team.Player then
                    scene.Shake <- max scene.Shake (if soft then 0.30 else 0.45)
                    if not soft then
                        scene.Hud.RewardText <- "NOCH NICHT MÜRBE · WEITER EINSPEICHELN"
                        scene.Hud.RewardTime <- 1.8
                elif team = Team.Enemy && player.Alive && player.Juice.Stalked > 0.0 then
                    scene.Shake <- max scene.Shake (if soft then 0.55 else 0.40)
        | PodTaken(team, position) ->
            if playing then
                Sound.podTaken scene.Sound position
                if team = Team.Player then
                    scene.Shake <- max scene.Shake 0.18
                    if scene.Training.IsSome then
                        scene.Hud.RewardText <- "KAPSEL GEHOLT"
                        scene.Hud.RewardTime <- 1.8
                elif team = Team.Enemy then
                    // Zuerst der Pilot, dessen Schiff gerade eben leer wurde.
                    let mine = player.Juice.Hollow && Vec3.distanceSq position player.Position < 16.0
                    if mine then scene.Shake <- max scene.Shake 0.6
                    tell (if mine then "DEINE KAPSEL IST DRAUSSEN" else "FALKE 2 · KAPSEL GEHOLT · SCHIESS SIE AB") 2.8
        | ShakenOff(team, position) ->
            if playing then
                Sound.shakenOff scene.Sound position
                if team = Team.Player then tell "ABGESCHÜTTELT" 1.6
        | PodSeated(team, position) ->
            if playing then
                Sound.podSeated scene.Sound position
                if team = Team.Player then
                    scene.SaveDirty <- true
                    player.Vrak |> Option.iter (fun hunter ->
                        scene.Hud.RewardText <- sprintf "KAPSEL %d/%d · BREMSE + J SCHLEUDERT DAS SCHIFF" (VrakSystems.worn hunter) VrakSystems.Seats
                        scene.Hud.RewardTime <- 2.4)
        | PodFreed(team, position) ->
            if playing then
                Sound.podFreed scene.Sound position
                if team = Team.Player then
                    scene.SaveDirty <- true
                    scene.Hud.RewardText <- "HARZ GEBROCHEN · KAPSEL VERLOREN"
                    scene.Hud.RewardTime <- 1.8
                elif team = Team.Enemy then tell "KAPSEL TREIBT FREI · FLIEG HERAN" 2.4
        | PodRescued(team, position) ->
            if playing then
                Sound.podRescued scene.Sound position
                if team <> Team.Enemy then
                    if scene.Training.IsNone then
                        Economy.earn scene.Wallet 150 false
                        scene.SaveDirty <- true
                    scene.Hud.RewardText <- if scene.Training.IsNone then "KAPSEL GERETTET · +150 CR" else "KAPSEL GERETTET"
                    scene.Hud.RewardTime <- 2.4
        | HuskFlung(team, position) ->
            if playing then
                Sound.huskFlung scene.Sound position
                if team = Team.Player then scene.Shake <- max scene.Shake 0.16
        | HuskBroken(_, position) ->
            if playing then Sound.huskBroken scene.Sound position
        | Sheathed team ->
            if playing && team = Team.Player then Sound.sheath scene.Sound
        | TurretFired position ->
            if playing then Sound.turretFireAt scene.Sound position
        | ChenFired position ->
            if playing then Sound.chenDefense scene.Sound position
        | Intercepted(position,heavy) ->
            if playing then Sound.explosionAt scene.Sound (if heavy then 0.72 else 0.36) position
            CombatLights.explosion scene.CombatLights scene.World.Time position (if heavy then 16.0 else 9.0)
        | CapitalGunFired position ->
            if playing then Sound.macroCannonAt scene.Sound position
        | CapitalHit(position, part, destroyed) ->
            if playing then Sound.capitalHit scene.Sound position (part < 0) destroyed
        | CollisionImpact(position, intensity, isPlayer) ->
            if playing then Sound.collisionImpact scene.Sound position intensity isPlayer
        | BlastWave(position, size, tier) ->
            // Hauptexplosion nach dem Aufbrechen: der zweite, schwerere Schlag. Korvette und
            // Kreuzer bringen ihre Stufen schon im Ton der Grossexplosion mit.
            if playing then
                if tier = CombatVfx.TierHeavy then Sound.explosionAt scene.Sound 1.8 position
                scene.Shake <- scene.Shake + 1.25 * CombatVfx.shake size (Vec3.distance position player.Position)

    // Erst nach allen Treffern entscheiden, auch bei mehreren Waffen pro Schritt.
    match closestPass with
    | Some offset when playing && player.Alive && CombatFeedback.nearMiss scene.Hud.Impacts offset ->
        Sound.laserPass scene.Sound (CombatFeedback.passPan (Camera.viewRotation scene.Camera) offset)
    | _ -> ()
    events.Clear()

/// Zaehlt die lebenden Gegner und schreibt das Wave-System fort.
let internal updateWaves (scene: Scene) (dt: float) =
    let enemies = scene.World.Enemies
    let mutable alive = 0

    for i in 0 .. enemies.Length - 1 do
        if enemies.[i].Alive then
            alive <- alive + 1
            // Jaeger, die den Spieler verloren haben, patrouillieren um seine aktuelle
            // Position statt um den alten Treffpunkt - so findet jede Welle ihr Ende.
            if scene.State = Playing then scene.Brains.[i].Home <- scene.World.Player.Position

    scene.EnemiesAlive <- alive

    match scene.State with
    | Playing ->
        if scene.World.Player.Alive then
            if scene.SovereignWarningArmed && enemies.[0].Alive && scene.Brains.[0].WeaponCharge > 0.0 &&
               Sound.tryMacroWarning scene.Sound then scene.SovereignWarningArmed <- false
            for i in 0 .. enemies.Length - 1 do
                if enemies.[i].Alive && (scene.Brains.[i].Role = EnemyRole.Commander || scene.Brains.[i].Role = EnemyRole.Bomber) &&
                   scene.Brains.[i].WeaponCharge > 0.35 && scene.Brains.[i].WeaponCharge < 0.75 then
                    Sound.macroCharge scene.Sound
            match scene.Phase with
            | _ when scene.Interception.IsSome &&
                     Vec3.distance scene.World.Player.Position TradeRoutes.interceptionPoint >= TradeRoutes.breakoutDistance ->
                resumeTravel scene
            | Fighting when scene.Interception.IsSome ->
                scene.PhaseTimer <- max 0. (scene.PhaseTimer - dt)
                if alive = 0 then
                    CrewFlight.clearEncounter scene
                    scene.SaveDirty <- true
                    scene.Phase <- States.salvaging
                    scene.PhaseTimer <- 0.
                    Hud.notify scene.Hud "SPRUNG FREI" "Beute einsammeln oder mit B weiterfliegen." 4.
                    Sound.sectorClear scene.Sound
            | Salvaging when scene.Interception.IsSome -> ()
            | Intermission ->
                scene.PhaseTimer <- scene.PhaseTimer - dt

                if scene.PhaseTimer <= 0.0 then
                    if scene.Trading then
                        scene.SaveDirty <- true
                        scene.Spawned <- min 2 scene.Patrol.Length
                        for i in 0 .. scene.Spawned-1 do spawnEnemy scene i
                        scene.EnemiesAlive <- scene.Spawned
                        scene.SpawnTimer <- 8.0
                        scene.Phase <- States.fighting
                        if Array.contains EnemyRole.Blocker scene.Patrol then
                            Hud.notify scene.Hud "SPERRJÄGER IM ANFLUG" "Bei gelbem Aufglühen den Kurs ändern. Fächersalven treffen auf kurze Distanz." 4.5
                        else
                            Hud.notify scene.Hud "PIRATEN AUF ABFANGKURS" "Zur Station durchbrechen oder kämpfen · 100 CR je Abschuss · X bremst." 4.0
                        Sound.pirateAmbush scene.Sound
                    else startWave scene
            | Fighting when alive > 0 && Marauders.escaped scene.Sector scene.Marauders scene.World.Player.Position ->
                clearScreen scene
                scene.SaveDirty <- true
                Hud.notify scene.Hud "MARAUDER ABGEHÄNGT" "Die Gruppe gibt die Verfolgung auf." 3.
            | Fighting when pirateEncounter scene && scene.School.Step = FlightSchool.Off &&
                            ((scene.OuterFlight.Engaged && not (OuterRoutes.nearSite scene.Sector scene.World.Player.Position)) ||
                             (not scene.OuterFlight.Engaged && alive > 0 &&
                              Vec3.distance scene.World.Player.Position (currentSector scene).Outpost.Position > 1450. &&
                              (enemies |> Array.forall (fun e -> not e.Alive || Vec3.distance e.Position scene.World.Player.Position > 720.)))) ->
                SectorOps.reset sectorOps
                clearScreen scene
                scene.SaveDirty <- true
                Hud.notify scene.Hud "KONTAKT ABGERISSEN" "Die Rotte kehrt auf ihre Position zurück." 3.
            | Fighting ->
                // Im Bossabschnitt bleibt ein Teil der Eskorte in Reserve, bis die Korvette ruft.
                let count = Encounters.rosterLimit (encounterRoles scene) scene.Brains enemies
                if Encounters.takeEscortCall scene.Brains enemies then
                    scene.SpawnTimer <- min scene.SpawnTimer Encounters.EscortDelay
                    let title, hint = Encounters.phaseNotice scene.Brains.[0].BossPhase
                    Hud.notify scene.Hud title hint 4.5
                    Sound.capitalHornAt scene.Sound enemies.[0].Position
                if scene.Spawned < count then
                    scene.SpawnTimer <- scene.SpawnTimer - dt
                    if scene.SpawnTimer <= 0.0 then
                        let next = min count (scene.Spawned + 2)
                        for i in scene.Spawned .. next - 1 do
                            spawnEnemy scene i
                        scene.EnemiesAlive <- alive + next - scene.Spawned
                        scene.Spawned <- next
                        scene.SpawnTimer <- if scene.Trading then 8.0 else 5.0
                elif alive = 0 then
                    if scene.Trading then
                        CrewFlight.clearEncounter scene
                        scene.SaveDirty <- true
                        scene.Phase <- States.salvaging
                        if scene.Sortie.Role <> 0 then
                            scene.Hud.RewardText <- if scene.Sortie.Role = CapitalFlight.Escort then "Kepler Zwei · »Danke. Wir haben freie Sicht.«" else "Abfangjäger ausgeschaltet"
                            scene.Hud.RewardTime <- 3.0
                        elif Marauders.engaged scene.Marauders then
                            let hideout = scene.Marauders.Active
                            clearScreen scene
                            Hud.notify scene.Hud "VERSTECK GERÄUMT" "Marauder ausgeschaltet. Die Wracks lassen sich jetzt bergen." 4.
                            Sound.sectorClear scene.Sound
                            Situations.hideoutCleared scene.Economy scene.Sector hideout |> announceEconomy scene
                        elif scene.OuterFlight.Engaged then
                            scene.OuterFlight <- { scene.OuterFlight with Engaged = false }
                            Hud.notify scene.Hud "AUSSENBAND FREI" "Der Fundort antwortet wieder. Mit G untersuchen." 4.
                        elif not (finishSectorOp scene) then
                            Hud.notify scene.Hud "HANDELSWEG FREI" "Patrouille ausgeschaltet · Station anfliegen, handeln oder Erz bergen." 4.0
                            Sound.sectorClear scene.Sound
                    else completeWave scene
            | Salvaging ->
                if scene.Trading && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
                    updateTradeEncounters scene dt
                    let ship = scene.World.Player
                    if scene.Phase = Salvaging && PortWork.status scene.PortPackets scene.Sector = 0
                       && Vec3.distance ship.Position (PortWork.terminal scene.Sector) <= PortWork.range
                       && Vec3.length ship.Velocity <= PortWork.maxSpeed then
                        scene.PortLinkTime <- scene.PortLinkTime + dt
                        if scene.PortLinkTime >= PortWork.linkSeconds then
                            scene.PortPackets <- PortWork.collect scene.PortPackets scene.Sector
                            let site = PortWork.sites.[scene.Sector]
                            Hud.notify scene.Hud (site.Packet + " an Bord") (sprintf "Am Dock von %s abgeben · %d CR" (currentSector scene).Outpost.Name site.Fee) 5.0
                            Sound.scannerPing scene.Sound
                            scene.SaveDirty <- true
                    else scene.PortLinkTime <- 0.0
        else
            // Die Explosion des eigenen Schiffs noch zeigen, dann Game Over
            scene.DeathTimer <- scene.DeathTimer - dt

            if scene.DeathTimer <= 0.0 then
                endGame scene
    | _ -> ()

    let hud = scene.Hud
    hud.Credits <- scene.Wallet.Credits
    hud.CargoUsed <- TradeSystem.usedVolume scene.Cargo
    hud.CargoCapacity <- scene.Cargo.Capacity
    let optional = scene.Wallet.TurretOwned && scene.Sortie.Role <> CapitalFlight.Bomber
    hud.TurretCount <- if optional then 1 else 0
    hud.TurretsTracking <- if optional && scene.Turret.Target >= 0 then 1 else 0
    if scene.Sortie.Role <> CapitalFlight.Bomber then
        hud.TurretCount <- hud.TurretCount + scene.DaaTurrets.Length
        for head in scene.DaaTurrets do
            if head.Target >= 0 then hud.TurretsTracking <- hud.TurretsTracking + 1
    hud.Salvaging <- scene.Phase = Salvaging
    hud.Trading <- scene.Trading
    hud.Intercepted <- scene.Interception.IsSome
    // Wer hinter einem Brocken lauert, hat weder Marker noch Radarpunkt. Erst der Ausbruch verrät ihn.
    if scene.Training.IsNone then
        hud.MaskedContacts <- if hud.Intercepted then scene.Brains |> Array.map (fun brain -> CombatDoctrine.unseen brain.Order) else Array.empty
    hud.MissileReserve <- scene.Missiles.Reserve
    hud.FreightGate <-
        if scene.Trading && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
            scene.Cargo.Freight |> Option.bind (Freight.nextGate scene.Sector)
        else None
    hud.CourseGate <-
        if scene.Trading && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
            StarMap.nextPort scene.Sector scene.CourseTarget scene.CourseVia |> Option.map (fun port -> Universe.sectors.[port].Id)
        else None
    hud.Trips <- scene.Trips
    hud.TradeProfit <- int scene.TradeProfit
    let total = max 1 (encounterRoles scene).Length
    if scene.Phase = Fighting then
        hud.PendingEnemies <- max 0 (total - scene.Spawned)
        hud.StageProgress <- float (total - scene.EnemiesAlive - hud.PendingEnemies) / float total
        hud.Countdown <- 0
    elif scene.Phase = Intermission then
        hud.PendingEnemies <- 0
        hud.StageProgress <- 0.0
        hud.Countdown <- max 0 (int (ceil scene.PhaseTimer))
    else
        hud.StageProgress <- 1.0
        hud.PendingEnemies <- 0
        hud.Countdown <- 0

    match scene.Interception with
    | Some leg ->
        let destination = Universe.tryFindSector leg.DestinationId |> Option.get
        let remaining = max 0. (TradeRoutes.breakoutDistance - Vec3.distance scene.World.Player.Position TradeRoutes.interceptionPoint)
        hud.StageName <- "Freier Raum → " + destination.Name
        hud.StageProgress <- 1. - remaining / TradeRoutes.breakoutDistance
        hud.Objective <-
            if scene.Phase = Salvaging then "Route frei · Beute bergen oder [B] weiterfliegen"
            elif scene.PhaseTimer <= 0. then "Antrieb bereit · [B] Sprung fortsetzen"
            else sprintf "Durchbrechen · noch %d m   /   [B] Sprung in %d s" (int (ceil remaining)) (int (ceil scene.PhaseTimer))
    | None when scene.Trading ->
        hud.StageName <- (currentSector scene).Name
        hud.StageProgress <- if scene.Sortie.Role <> 0 then float scene.Sortie.Hits / 2.0 else max 0.0 (min 1.0 (scene.TradeProfit / 1000.0))
        hud.Objective <-
            if scene.Sortie.Role <> 0 && scene.Blockade.Lifted then "Frachter Sechs hat Freigabe. B bringt dich nach Helios zurück."
            elif scene.Sortie.Role = CapitalFlight.Bomber then "Kreuzer im Visier halten · J Torpedo bei Zielton · B Rückzug"
            elif scene.Sortie.Role = CapitalFlight.Escort then "Kepler Zwei decken · Abfangjäger ausschalten · B Rückzug"
            elif scene.OuterFlight.Engaged then "Rotte am Fundort · Abwehr oder Rückzug auf 1,2 km Abstand"
            elif Marauders.engaged scene.Marauders then
                let site = (Marauders.sites scene.Sector).[scene.Marauders.Active]
                sprintf "Marauder · %d m vom Versteck · bei 1 km brechen sie ab" (int (Vec3.distance scene.World.Player.Position site.Center))
            elif scene.Phase = Fighting then "Piraten: Durchbrechen oder bekämpfen. Nur nahe Feinde sperren das Dock."
            elif PortWork.status scene.PortPackets scene.Sector = 1 then "Hafenpost an Bord · am örtlichen Dock mit B quittieren."
            elif scene.Cargo.Freight.IsSome then Freight.flightHint scene.Sector scene.Cargo.Freight.Value
            else
                match Blockade.manifestLeg scene.Blockade scene.Sector with
                | Some leg -> leg.Hint
                | None when hud.CourseGate.IsSome ->
                    "Kurs · " + ((currentSector scene).Gates |> Array.find (fun gate -> Some gate.TargetSectorId = hud.CourseGate)).Label
                | None when scene.Sector = Blockade.helios && not scene.Blockade.Lifted && scene.Blockade.Permit = 0 ->
                    "AETHER hält den Filterfrachter fest. Orlov wartet am Dock."
                | None when scene.Sector = HerrfortSites.sector && HerrfortFlight.offerApproach scene.OuterFlight.Tracking ->
                    HerrfortFlight.approach
                | None when scene.Sector = EissenSites.sector && EissenFlight.offerApproach scene.OuterFlight.Tracking ->
                    EissenFlight.approach
                | None when scene.Sector = RimSites.dortmond && DortmondFlight.offerApproach scene.OuterFlight.Tracking ->
                    DortmondFlight.approach
                | None when scene.Sector = RimSites.bielefehlt && BielefehltFlight.offerApproach scene.OuterFlight.Tracking ->
                    BielefehltFlight.approach
                | None when scene.Sector = RimSites.bielefehlt && BielefehltFlight.offerCustomsApproach scene.OuterFlight.Tracking ->
                    BielefehltFlight.approachCustoms
                | None when scene.TradeProfit >= 1000.0 -> "Handelsziel erreicht! Neue Routen, größere Fracht oder bessere Ausrüstung?"
                | None when scene.Sector = EchoLayout.sector && not scene.OuterFlight.Tracking && not (Discovery.examined "ew-ring") ->
                    "Hafenband · Zwölf rote Bojen rufen nacheinander. Nach dem letzten Ruf bleiben zwölf Sekunden frei."
                | None when scene.Sector = ThetaLayout.sector && not scene.OuterFlight.Tracking && not (Discovery.examined "th-wald") ->
                    "Theta · Wenn alle neun Schüsseln leuchten, öffnet sich das Horchfenster für zwölf Sekunden."
                | None when scene.Trips = 0 && TradeSystem.usedVolume scene.Cargo = 0 && PortWork.status scene.PortPackets scene.Sector = 0 -> "Seilwinde Vier zahlt 180 CR für die Schichtrollen. Weitere Frachtaufträge gibt es am Dock."
                | None when scene.OuterFlight.Tracking -> "Außenband aktiv · der Peilung folgen und die Quelle mit G untersuchen."
                | None -> "Handelsroute wählen oder mit G das Außenband nach unkartierten Signalen abhören."
    | None -> ()
