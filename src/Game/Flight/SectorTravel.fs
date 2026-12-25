module SpaceEngine.SectorTravel

open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.MissionFlow
open SpaceEngine.DockSession
open SpaceEngine.StationActions

let internal advanceSector (scene: Scene) =
    if canAdvance scene then
        departShop scene
        Sound.jumpGate scene.Sound
        scene.Phase <- States.intermission
        scene.PhaseTimer <- IntermissionTime
        let stage = Mission.stage (scene.Wave + 1)
        scene.Hud.StageName <- stage.Name
        scene.Hud.Objective <- stage.Objective
        Hud.notify scene.Hud "ROUTE FREIGEGEBEN" "Nächster Sektor in 8 Sekunden · Fracht und Ausrüstung bleiben an Bord." 4.0

/// Ein Sprung versetzt das Schiff zum Anflug, heilt aber weder Hülle noch Schild.
let private arrive (scene: Scene) distance =
    let ship = scene.World.Player
    let hull, shield, delay = ship.Hull, ship.Shield, ship.ShieldDelay
    let point = (currentSector scene).Outpost.Position + Vec3(0.0,0.0,distance)
    Ship.reset ship point Quat.identity
    ship.Hull <- hull
    ship.Shield <- shield
    ship.ShieldDelay <- delay
    scene.Input.StickX <- 0.0
    scene.Input.StickY <- 0.0
    snapPlayerCamera scene point Quat.identity
    clearDockingArea scene
    applySectorAtmosphere scene

let internal beginSchool scene =
    CrewFlight.standDown scene
    SectorOps.reset sectorOps
    clearScreen scene
    scene.School.Step <- FlightSchool.Accelerate
    arrive scene 310.0
    // The targets lie against open sky beside the dock, away from its bright approach ring.
    let ship = scene.World.Player
    let heading = Quat.lookRotation (Vec3(0.25,0.07,-1.0)) Vec3.up
    ship.Rotation <- heading
    ship.PrevRotation <- heading
    Camera.snap scene.Camera ship.Position heading
    scene.Hud.BannerTime <- 0.0
    scene.SaveDirty <- true
    Hud.showSchool scene.School.Step

let internal launchTrainingDrone (scene: Scene) =
    let player = scene.World.Player
    let port = (currentSector scene).Outpost.Position
    let lateral = if scene.School.Step = FlightSchool.MovingTarget then 4.0 else 0.0
    let ahead distance = player.Position + Quat.rotateVec3 player.Rotation (Vec3(lateral,0.0,-distance))
    let position =
        [|78.0; 52.0; 105.0; 34.0|] |> Array.map ahead
        |> Array.tryFind (fun p -> Vec3.distance p port > 65.0 && isFreeSpace scene.World.Asteroids p.X p.Y p.Z 10.0)
        |> Option.defaultValue (port + Vec3(0.0,2.0,165.0))
    let drone,brain = scene.World.Enemies.[0],scene.Brains.[0]
    EnemyProfiles.configure drone EnemyRole.Drone 0
    Ship.reset drone position (Quat.lookRotation (player.Position-position) Vec3.up)
    brain.Role <- EnemyRole.Drone
    AI.reset brain drone position
    brain.State <- AiState.Patrol
    FlightSchool.guideTarget scene.School.Step scene.World.Time drone
    scene.Patrol <- [|EnemyRole.Drone|]
    scene.Spawned <- 1
    scene.EnemiesAlive <- 1
    scene.Phase <- States.fighting
    scene.Hud.Target <- 0

let internal advanceSchool (scene: Scene) =
    let ship = scene.World.Player
    let next = FlightSchool.helmStep scene.School.Step ship.Controls.Throttle ship.Controls.Brake (Vec3.length ship.Velocity)
    if next <> scene.School.Step then
        scene.School.Step <- next
        if next = FlightSchool.FirstTarget then launchTrainingDrone scene
        scene.SaveDirty <- true
        Hud.showSchool next
        if next = FlightSchool.Dock then Sound.tradeConfirm scene.Sound
        else Sound.uiConfirm scene.Sound

let private launchSortie (scene: Scene) role =
    SectorOps.reset sectorOps
    let ship = scene.World.Player
    let flight = scene.Sortie
    CapitalFlight.beginSortie flight role ship.Hull ship.Shield
    Beam.reset scene.World.CruiserBeam
    departShop scene
    clearScreen scene
    if role = CapitalFlight.Bomber then Mission.configureBomber ship
    let point = CapitalFlight.position + Vec3(24.0,16.0,365.0)
    let heading = Quat.lookRotation (CapitalFlight.position - point) Vec3.up
    Ship.reset ship point heading
    if role = CapitalFlight.Escort then
        ship.Hull <- flight.ParkedHull
        ship.Shield <- flight.ParkedShield
    Input.reset scene.Input
    snapPlayerCamera scene point heading
    clearDockingArea scene
    scene.Patrol <- [| EnemyRole.Drone; EnemyRole.Scout |]
    scene.Spawned <- scene.Patrol.Length
    for i in 0..scene.Spawned-1 do
        if flight.Defeated &&& (1 <<< i) = 0 then
            let enemy, brain = scene.World.Enemies.[i], scene.Brains.[i]
            let p = CapitalFlight.position + (if i = 0 then Vec3(-61.0,39.0,202.0) else Vec3(89.0,2.0,148.0))
            let role = scene.Patrol.[i]
            EnemyProfiles.configureForFaction enemy role ((currentSector scene).DangerLevel-1) true
            Ship.reset enemy p (Quat.lookRotation (point-p) Vec3.up)
            AI.reset brain enemy point
            brain.Role <- role
            scene.EnemiesAlive <- scene.EnemiesAlive + 1
    scene.Phase <- if scene.EnemiesAlive = 0 then States.salvaging else States.fighting
    scene.SaveDirty <- true
    scene.Hud.BannerTime <- 0.0
    if role = CapitalFlight.Escort then
        scene.Hud.RewardText <- "Kepler Zwei · »Halt uns die beiden Jäger vom Hals.«"
        scene.Hud.RewardTime <- 3.5

let internal recoverSortie (scene: Scene) message =
    let ship, flight = scene.World.Player, scene.Sortie
    let hull, shield =
        if flight.Role = CapitalFlight.Bomber then flight.ParkedHull, flight.ParkedShield
        else max 1.0 ship.Hull, ship.Shield
    CapitalFlight.standDown flight
    Beam.reset scene.World.CruiserBeam
    clearScreen scene
    applyPlayerStats scene
    ship.Hull <- hull
    ship.Shield <- shield
    arrive scene 72.0
    scene.DeathTimer <- 0.0
    showDock scene true
    scene.Shop.Notice.textContent <- message
    scene.SaveDirty <- true

let internal yardAction (scene: Scene) action =
    if scene.State = Refitting && scene.Trading then
        match action with
        | FlyBomber | FlyEscort ->
            if Blockade.canSortie scene.Blockade scene.Sector && scene.Sortie.Role = 0 then
                launchSortie scene (if action = FlyBomber then CapitalFlight.Bomber else CapitalFlight.Escort)
        | _ ->
            if Blockade.apply scene.Blockade scene.Sector scene.Wallet scene.Cargo scene.Markets action then
                scene.SaveDirty <- true
                match action with
                | Commission _ -> Sound.shipyardCrane scene.Sound
                | _ -> Sound.tradeConfirm scene.Sound
                refreshShop scene

let internal updateSortie (scene: Scene) dt =
    let f,world = scene.Sortie,scene.World
    let ship = world.Player
    if scene.Trading && scene.Sector = 1 && (scene.Blockade.Lifted || scene.Blockade.Permit = 2) &&
       Vec3.distance ship.Position (currentSector scene).Outpost.Position < 235.0 then
        f.Landing <- min CapitalFlight.landingTime (f.Landing + dt)
    if f.Role <> 0 && (not ship.Alive || f.WingHull <= 0.0) then
        recoverSortie scene "Der Flugdienst hat den Einsatz abgebrochen. Die Werft stellt den Bomber wieder bereit."
    elif f.Role <> 0 && not scene.Blockade.Lifted then
        let previousLock, ammo, hits = f.Lock,f.Ammo,f.Hits
        let fire = Input.wasPressed scene.Input GameAction.LaunchTorpedo
        CapitalFlight.advance f ship.Position (Quat.forward ship.Rotation) (scene.EnemiesAlive = 0) fire dt
        if previousLock < CapitalFlight.lockTime && f.Lock >= CapitalFlight.lockTime then Sound.targetLock scene.Sound
        if f.Ammo < ammo then
            let attitude = if f.Role = CapitalFlight.Escort then Quat.lookRotation (CapitalFlight.position-f.Launch) Vec3.up else ship.Rotation
            f.Launch <- f.Launch + Quat.rotateVec3 attitude ShipHardpoints.bomberRails.[f.Ammo]
            Sound.torpedoLaunch scene.Sound
            scene.SaveDirty <- true
        if f.Hits > hits then
            let p = CapitalFlight.position
            Effects.shipExplosion world p.X p.Y (p.Z + 14.0 * CapitalFlight.hullScale) 0.0 0.0 0.0 (10.0 * CapitalFlight.hullScale)
            let normal = Vec3.normalize (f.Launch-p)
            Effects.ring world p.X p.Y (p.Z + 14.0 * CapitalFlight.hullScale) 0.0 0.0 0.0
                normal.X normal.Y normal.Z 1.28 (35.0*CapitalFlight.hullScale) 1.6 0.68 0.18
            CombatLights.explosion scene.CombatLights world.Time (Vec3(p.X, p.Y, p.Z + 14.0 * CapitalFlight.hullScale)) (10.0 * CapitalFlight.hullScale)
            let distance = Vec3.distance ship.Position p
            scene.SaveDirty <- true
            if f.Hits = 2 && Blockade.lift scene.Blockade scene.Markets then
                Sound.capitalExplosionAt scene.Sound p
                // Grossexplosion ueber die ganze Rumpflaenge (Bug +X), in Stufen ueber rund 4 s
                let hs = CapitalFlight.hullScale
                Effects.cruiserBreakup world p Vec3.unitX (-78.0 * hs) (94.0 * hs) (17.0 * hs)
                ShipBreakup.start world.Breakups world.Time p Vec3.zero (Quat.lookRotation Vec3.unitX Vec3.up)
                    (38.0 * hs) ShipBreakup.Hull.Capital ShipBreakup.Cause.Torpedo (p - f.Launch)
                |> ignore
                CombatLights.blast scene.CombatLights world.Time (p + Vec3.unitX * (8.0 * hs)) Vec3.unitX (86.0 * hs) (25.5 * hs) CombatVfx.TierCruiser
                world.Customs <- None
                Beam.reset world.CruiserBeam
                clearScreen scene
                f.Landing <- 0.0
                Hud.notify scene.Hud "HELIOS · DURCHFLUG FREI" "»Frachter Sechs an Hafenmeister. Wir kommen rein.«  B bringt dich zum Dock." 6.0
            else Sound.torpedoImpact scene.Sound

let private clearJump (scene: Scene) =
    clearScreen scene
    scene.World.Particles.Count <- 0
    scene.World.Breakups.Clear()
    GpuParticles.clear scene.GpuParticles
    scene.World.Events.Clear()
    scene.Pickups.Clear()
    scene.SaveDirty <- true

// Erst bei der Ankunft zählen Reise, Marktwechsel und Besuch des Wingmans.
let private finishTravel (scene: Scene) (plan: TravelPlan) exitGate =
    scene.Interception <- None
    scene.OuterFlight <- OuterRoutes.depart scene.OuterFlight
    scene.Marauders <- Marauders.empty
    scene.OuterCallHeard <- false
    SectorOps.reset sectorOps
    scene.PortLinkTime <- 0.0
    Blockade.onTravel scene.Blockade scene.Markets scene.Sector plan.Destination |> ignore
    Situations.turnover scene.Economy (heliosBlockaded scene) scene.Markets |> announceEconomy scene
    Missiles.reload scene.Missiles
    let effectiveFee = int (System.Math.Round(float plan.Fee * Research.escortFeeScale scene.Research))
    scene.Wallet.Credits <- scene.Wallet.Credits - effectiveFee
    scene.TradeProfit <- scene.TradeProfit - float effectiveFee
    scene.Sector <- plan.Destination
    Adventures.reset ()
    EissenRules.reset ()
    DortmondRules.reset ()
    BielefehltRules.reset ()
    holdGateFreighters scene true
    if scene.CourseTarget = Some (currentSector scene).Id then scene.CourseTarget <- None
    if not (StarMap.validStop scene.Sector scene.CourseTarget scene.CourseVia) then scene.CourseVia <- None
    scene.Trips <- scene.Trips + 1
    let firstVisit =
        Crew.active scene.Crew
        |> Option.exists (fun p -> not p.Visited && Crew.pilots.[scene.Crew.Wing].Destination = scene.Sector)
    Crew.jump scene.Crew scene.Sector
    clearJump scene
    seedTradeBelt scene
    match exitGate with
    | None ->
        if scene.State = Refitting then departShop scene
        Sound.jumpGate scene.Sound
        arrive scene 650.0
    | Some gate ->
        Sound.jumpGate scene.Sound
        let ship = scene.World.Player
        let cruiserPresent = scene.Sector = Blockade.helios && not scene.Blockade.Lifted
        let point, direction = JumpFlight.arrival (currentSector scene) gate ship.Radius cruiserPresent
        let rotation = Quat.lookRotation direction Vec3.up
        ship.Position <- point
        ship.PrevPosition <- point
        ship.Rotation <- rotation
        ship.PrevRotation <- rotation
        ship.Velocity <- direction * Vec3.length ship.Velocity
        ship.PitchRate <- 0.0
        ship.YawRate <- 0.0
        ship.RollRate <- 0.0
        scene.Input.StickX <- 0.0
        scene.Input.StickY <- 0.0
        scene.Hud.ManualLock <- false
        scene.MatchSpeed <- false
        scene.JumpNotifiedSector <- scene.Sector
        scene.JumpTransitUntil <- scene.Time + JumpFlight.transitDuration
        scene.SaveDirty <- true
        Camera.snap scene.Camera point rotation
        clearDockingArea scene
        applySectorAtmosphere scene
    CrewFlight.launch scene
    if scene.Sector = Blockade.kepler then Sound.capitalComm scene.Sound 0
    elif scene.World.Customs.IsSome then
        Sound.capitalHornAt scene.Sound CapitalFlight.position
    scene.PhaseTimer <- 0.
    let message =
        if not plan.Escorted then "Sprung abgeschlossen · Station anfliegen · [X] stoppt · [B] andocken"
        else "Gesicherte Überfahrt · Station anfliegen · [X] stoppt · [B] andocken"
    let arrival =
        if firstVisit then (currentSector scene).Name + "  ·  " + Crew.pilots.[scene.Crew.Wing].Call + " möchte zu Hause reden"
        else (currentSector scene).Name
    Hud.notify scene.Hud arrival message 5.0

let internal completeTravel (scene: Scene) terms (plan: TravelPlan) exitGate =
    if scene.Interception.IsNone then
        if plan.Escorted then finishTravel scene plan exitGate
        else
            let destination = Universe.sectors.[plan.Destination]
            scene.Interception <- Some { DestinationId = destination.Id; FromGate = exitGate.IsSome }
            SectorOps.reset sectorOps
            clearJump scene
            Missiles.clear scene.Missiles
            scene.World.Customs <- None
            scene.PortLinkTime <- 0.
            let ship = scene.World.Player
            let point = TradeRoutes.interceptionPoint
            ship.Position <- point
            ship.PrevPosition <- point
            ship.Velocity <- Vec3.zero
            ship.Rotation <- Quat.identity
            ship.PrevRotation <- ship.Rotation
            ship.PitchRate <- 0.
            ship.YawRate <- 0.
            ship.RollRate <- 0.
            scene.MatchSpeed <- false
            scene.Hud.ManualLock <- false
            snapPlayerCamera scene point ship.Rotation
            if scene.State = Refitting then departShop scene else CrewFlight.launch scene
            Sound.jumpGate scene.Sound
            scene.Patrol <- TradeRoutes.piratePatrol (System.Random().NextDouble())
            scene.Spawned <- scene.Patrol.Length
            // Die Nox lauern in einem Trümmerfeld. finishTravel erzeugt danach die Landschaft des Ziels neu.
            SectorFields.debris scene.World.Asteroids scene.Sector point ship.Rotation (System.Random().Next(1, 1000000))
            for i in 0 .. scene.Spawned - 1 do spawnEnemy scene i
            scene.EnemiesAlive <- scene.Spawned
            scene.Phase <- States.fighting
            scene.PhaseTimer <- TradeRoutes.jumpLock terms
            Sound.pirateAmbush scene.Sound
            Hud.notify scene.Hud "NOX-PIRATEN · SPRUNG UNTERBROCHEN" "»Antrieb aus. Fracht raus. Dann darfst du weiter.«" 4.

let internal resumeTravel (scene: Scene) =
    match scene.Interception with
    | None -> ()
    | Some leg ->
        let destination = Universe.sectors |> Array.findIndex (fun sector -> sector.Id = leg.DestinationId)
        let gate =
            if leg.FromGate then
                Universe.sectors.[destination].Gates |> Array.tryFind (fun g -> g.TargetSectorId = (currentSector scene).Id)
            else None
        finishTravel scene { Destination = destination; Fee = 0; Escorted = false } gate

let internal travel (scene: Scene) action =
    if scene.Trading && scene.State = Refitting then
        let target, escorted = action / 2, action % 2 = 1
        let terms = tradeTerms scene
        match TradeRoutes.tryPlanWithEscort terms scene.Blockade.EscortPort scene.Sector target escorted scene.Wallet.Credits with
        | None ->
            Sound.uiError scene.Sound
            scene.Shop.Notice.textContent <- "Route nicht erreichbar oder Guthaben für Geleitschutz zu klein."
            refreshShop scene
        | Some plan -> completeTravel scene terms plan None

/// Beginnt ein neues Spiel (aus dem Menue oder nach Game Over).
let internal startGame (scene: Scene) (trading: bool) fleet directRescue =
    scene.Rescue <- None
    scene.School <- FlightSchool.create ()
    scene.Fleet <- fleet
    let hull = ShipCatalog.hulls.[fleet.Active]
    Sound.clearRadio scene.Sound
    scene.SovereignWarningArmed <- false
    scene.Blockade <- Blockade.create ()
    scene.Sortie <- CapitalFlight.create ()
    scene.Yard.Request <- None
    scene.World.Pilot <- PilotSkills.create ()
    clearArchiveScan scene
    scene.Skills.Request <- None
    scene.ResearchUi.Request <- None
    Research.reset scene.Research
    DockContact.restore scene.Contact 0
    scene.SaveDirty <- true
    scene.SaveRetryDelay <- 0.0
    Input.reset scene.Input
    let world = scene.World
    Sound.unlock scene.Sound
    Mission.resetPlayer world.Player
    Economy.reset scene.Wallet
    scene.Trading <- trading
    scene.Sector <- 0
    scene.CourseTarget <- None
    scene.CourseVia <- None
    scene.WreckSalvage <- Map.empty
    scene.PortPackets <- 0
    scene.OuterFlight <- OuterRoutes.empty
    scene.Marauders <- Marauders.empty
    scene.Lookout <- -1
    scene.Poi <- SectorPoi.empty
    scene.Crew <- Crew.create ()
    scene.Dialogue <- DockDialogue.start
    scene.OuterCallHeard <- false
    scene.Watch <- Attendance.create (System.Random().Next(1,1000001))
    scene.PortLinkTime <- 0.0
    SectorOps.reset sectorOps
    WreckVoices.restore 0
    Discovery.restore [||]
    Adventures.reset ()
    EissenRules.reset ()
    DortmondRules.reset ()
    BielefehltRules.reset ()
    ThetaRules.reset ()
    scene.Hud.Theta <- None
    EchoRules.reset ()
    scene.Hud.EchoActive <- false
    KeplerRules.reset ()
    KeplerRules.syncCycleState ()
    scene.Hud.KeplerActive <- false
    NordermuendRules.reset ()
    scene.Hud.NordermuendActive <- false
    MuensterwallRules.reset ()
    scene.Hud.MuensterwallActive <- false
    StructureRules.reset ()
    NestRules.reset ()
    Outliers.reset ()
    HerdCycle.reset ()
    HeatRules.reset ()
    HeatRules.FilterUnits <- Discovery.mark HeatRules.FilterMark
    HeatRules.EchoFound <- Discovery.mark HeatRules.SchachtEchoMark > 0
    HeatRules.GhostDoneCycle <- Discovery.mark SlagCycle.GhostMark
    SlagCycle.FilterStage <- HeatRules.filterStageFor HeatRules.FilterUnits
    let fromWake = trading && scene.PendingOrigin.IsSome
    KestrelWake.restore (if trading then scene.PendingOrigin else None)
    scene.PendingOrigin <- None
    scene.Missiles.Reserve <- 0
    Missiles.reload scene.Missiles
    scene.TradeProfit <- 0.0
    scene.Trips <- 0
    scene.Patrol <- Array.empty
    scene.Interception <- None
    scene.Wallet.Credits <- ShipCatalog.startingCredits trading hull
    TradeSystem.resetCargo scene.Cargo hull.Hold
    for i in 0 .. scene.Markets.Length - 1 do
        scene.Markets.[i] <- TradeSystem.createMarket Universe.sectors.[i]
    // Lagen ziehen aus einem eigenen Zufallsstand, nicht aus world.Rng.
    scene.Economy <- Situations.create scene.Markets.Length (System.Random().Next(1, 2147483646))
    if trading then Blockade.beginRun scene.Blockade scene.Markets |> ignore
    resetTurrets scene
    scene.Pickups.Clear()
    Shop.hide scene.Shop
    Array.fill scene.Upgrades 0 scene.Upgrades.Length 0
    scene.Input.UiMode <- false
    World.reset world (if trading then 0 else InitialAsteroids)
    Squadron.reset scene.Squadron world
    scene.Defense <- FleetDefense.create None
    if trading then seedTradeBelt scene
    holdGateFreighters scene true
    GpuParticles.clear scene.GpuParticles
    applyPlayerStats scene
    snapPlayerCamera scene world.Player.Position world.Player.Rotation
    scene.Score <- 0
    scene.Kills <- 0
    scene.Wave <- 0
    clearDockingArea scene
    applySectorAtmosphere scene
    scene.Phase <- if trading then States.salvaging else States.intermission
    scene.PhaseTimer <- 12.0
    scene.Spawned <- 0
    scene.SpawnTimer <- 0.0
    scene.EnemiesAlive <- 0
    scene.DeathTimer <- 0.0
    scene.Shake <- 0.0
    scene.Accumulator <- 0.0
    scene.PrevBoostLocked <- false
    scene.PrevOverdrive <- 0.0
    scene.PrevShieldUp <- true
    scene.PrevShieldDelay <- 0.0
    scene.UpgradeNotified <- false
    scene.JumpNotifiedSector <- -1
    scene.JumpTransitUntil <- 0.0
    scene.GateContactUntil <- 0.0
    Hud.resetImpacts scene.Hud
    scene.Hud.Target <- -1
    scene.Hud.ManualLock <- false
    scene.Hud.Combo <- 1
    scene.Hud.ComboTimer <- 0.0
    scene.Hud.ResultVictory <- false
    scene.Hud.RewardTime <- 0.0
    scene.Hud.StageName <- (Mission.stage 1).Name
    scene.Hud.Objective <- (Mission.stage 1).Objective
    if directRescue || fromWake then RescueFlight.start scene false
    else
        if trading then beginSchool scene
        else Hud.notify scene.Hud "OPERATION MORGENLICHT" "Kampfmission · Erster Gegneranflug in 12 Sekunden · X stoppt dein Schiff." 6.0
        setState scene States.playing

/// Spielende: Bestwert aktualisieren und Ergebnis fuer den Bildschirm hinterlegen.
let internal endGame (scene: Scene) =
    finishGame scene false
