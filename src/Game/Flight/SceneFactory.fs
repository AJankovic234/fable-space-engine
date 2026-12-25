module SpaceEngine.SceneFactory

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState

let private createDust () : JS.Float32Array =
    let rng = Rng(4711)
    let data = JS.Constructors.Float32Array.Create(DustCount * DustStride)

    for i in 0 .. DustCount - 1 do
        let o = i * DustStride
        data.[o] <- float32 (rng.Range(0.0, DustCell))
        data.[o + 1] <- float32 (rng.Range(0.0, DustCell))
        data.[o + 2] <- float32 (rng.Range(0.0, DustCell))
        data.[o + 3] <- float32 (rng.Range(0.05, 0.13))

    data

/// Liest den gespeicherten Bestwert (0, wenn keiner vorhanden oder der Speicher gesperrt ist).
let private loadBest () : int =
    try
        match System.Int32.TryParse(window.localStorage.getItem BestKey) with
        | true, value -> value
        | _ -> 0
    with _ ->
        0

let internal saveBest (value: int) =
    try
        window.localStorage.setItem (BestKey, string value)
    with _ ->
        ()

let internal stationOrientation =
    Quat.fromAxisAngle Vec3.unitY -0.39 * Quat.fromAxisAngle Vec3.unitX 0.16

[<Literal>]
let internal ApproachPairs = 5

let internal createScene () : Scene =
    let glCanvas = unbox<HTMLCanvasElement> (document.getElementById "gl-canvas")
    let hudCanvas = unbox<HTMLCanvasElement> (document.getElementById "hud-canvas")
    let renderer = Renderer.create glCanvas
    let camera = Camera.create ()
    let sky = SkyBackdrop.create renderer
    camera.CockpitOffset <- ShipHardpoints.playerCockpit

    // Sonne: Richtung ZUR Sonne; dieselbe Richtung bekommt die sichtbare Sonnenscheibe
    let sunDirection = Vec3.normalize (Vec3(0.78, 0.42, 0.28))
    Lights.setSun renderer.Lights sunDirection.X sunDirection.Y sunDirection.Z 1.0 0.95 0.86
    Lights.setAmbient renderer.Lights 0.085 0.10 0.14

    // Meshes
    let crystalMesh = Renderer.createMesh renderer (ProceduralMeshes.mineralCrystal ())
    let stationBatches =
        Universe.sectors |> Array.mapi (fun index sector ->
            lazy (
                let outpost = sector.Outpost
                let mesh = Renderer.createMesh renderer (StationMeshes.harbour index)
                let batch = Renderer.createBatch renderer mesh 1 Opaque
                if index = NordermuendLayout.sector then
                    batch.Material <- -3.0
                    batch.Shininess <- 82.0
                    batch.Specular <- 0.58
                elif index = MuensterwallLayout.sector then
                    batch.Material <- -3.0
                    batch.Shininess <- 44.0
                    batch.Specular <- 0.28
                else
                    batch.Shininess <- 42.0
                    batch.Specular <- 0.31
                InstanceBatch.push batch outpost.Position Quat.identity Vec3.one 1.0 1.0 1.0 0.0
                batch))
    let freighterMesh = Renderer.createMesh renderer (ProceduralMeshes.freightHauler ())
    let relicBatch kind = lazy (
        let mesh = Renderer.createMesh renderer (ProceduralMeshes.archiveRelic kind true)
        let batch = Renderer.createBatch renderer mesh 1 Opaque
        batch.Shininess <- 34.0
        batch.Specular <- 0.29
        batch)
    let relicBatches =
        Universe.sectors |> Array.map (fun sector -> relicBatch sector.Outpost.Kind)
    let buoyBody, buoyLens = ProceduralMeshes.approachBuoy ()
    let buoyBatch data = Renderer.createBatch renderer (Renderer.createMesh renderer data) (2*ApproachPairs) Opaque
    let gateFrameBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.jumpGateFrame ())) 4 Opaque
    gateFrameBatch.Shininess <- 56.0
    gateFrameBatch.Specular <- 0.45
    let gateRingBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.jumpGateRing ())) 4 Opaque
    gateRingBatch.Shininess <- 84.0
    gateRingBatch.Specular <- 0.65
    let freighters = Renderer.createBatch renderer freighterMesh 2 Opaque
    freighters.Shininess <- 35.0
    freighters.Specular <- 0.28
    let turretMesh = Renderer.createMesh renderer (ProceduralMeshes.autoTurret ())
    let turretBaseMesh = Renderer.createMesh renderer (ProceduralMeshes.autoTurretBase ())
    let boltMesh = Renderer.createMesh renderer (ProceduralMeshes.laserBolt ())
    let exhaustMesh = Renderer.createMesh renderer (ProceduralMeshes.exhaustPlume ())
    let shieldMesh = Renderer.createMesh renderer (ProceduralMeshes.shieldBubble ())
    let particleMesh = Renderer.createMesh renderer (ProceduralMeshes.glowSprite 12 3)

    let debrisMesh = Renderer.createMesh renderer (ProceduralMeshes.asteroid 37 2)

    let world = World.create MaxEnemies
    let squadron = Squadron.create MaxEnemies
    World.reset world InitialAsteroids

    // Batches
    // Im Gefechtslabor können alle vier Piloten dasselbe Modell fliegen.
    let hullBatch shininess specular geometry =
        lazy (
            let batch = Renderer.createBatch renderer (Renderer.createMesh renderer (geometry ())) 4 Opaque
            batch.Shininess <- shininess
            batch.Specular <- specular
            batch)
    // Kutter, Lastkahn, Sperber und Eisvogel tragen Werftblech, alle anderen Rümpfe den allgemeinen Lack.
    let hullBatches =
        PlayerMeshes.models |> Array.mapi (fun index geometry ->
            let batch = hullBatch 70.0 0.6 geometry
            if index >= PlayerMeshes.seriesCount then batch
            else lazy (batch.Value.Material <- -4.0; batch.Value))
    let enemySurfaces =
        Array.init (int EnemyRole.Clamp + 1) (fun index ->
            match enum<EnemyRole> index with
            | EnemyRole.Drone -> EnemyMeshes.drone ()
            | EnemyRole.Scout -> EnemyMeshes.scout ()
            | EnemyRole.Gunship -> EnemyMeshes.gunship ()
            | EnemyRole.Bomber -> EnemyMeshes.bomber ()
            | EnemyRole.Commander -> EnemyMeshes.corvette ()
            | EnemyRole.Blocker -> EnemyMeshes.blocker ()
            | EnemyRole.Splinter -> MarauderMeshes.splinter ()
            | EnemyRole.Mule -> MarauderMeshes.mule ()
            | EnemyRole.Clamp -> MarauderMeshes.clamp ()
            | _ -> invalidArg "index" "Unbekannte Gegnerrolle")
    let enemyBatches =
        enemySurfaces |> Array.map (fun mesh ->
            // Dazu die leeren Schiffe, die eine Raubwanze zurücklässt.
            let batch = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) (MaxEnemies + 2 * VrakSystems.Husks) Opaque
            batch.Shininess <- 60.0
            batch.Specular <- 0.55
            batch)

    let asteroidBatches =
        Universe.sectors |> Array.map (AsteroidMeshes.batches renderer world.Asteroids.Capacity)

    // Truemmer teilen sich das einfachere Asteroiden-Mesh (320 Dreiecke).
    let debrisBatch = Renderer.createBatch renderer debrisMesh world.Particles.Capacity Opaque
    debrisBatch.Shininess <- 20.0
    debrisBatch.Specular <- 0.15
    debrisBatch.Material <- 1.0

    let dustBatch = Renderer.createBatch renderer boltMesh DustCount Additive
    // Zwei Flammen je Zusatztriebwerk, dazu Licht und Nachglühen sowie zwei weitere Mündungen.
    let extraDrives = ShipHardpoints.daaDrives.Length - ShipHardpoints.playerDrives.Length
    let missileSlots = Missiles.PoolSize + 2 // Spieler und beide Späher
    let exhaustBatch = Renderer.createBatch renderer exhaustMesh (11 + 2 * extraDrives + MaxEnemies * 10 + CapitalMeshes.drives.Length + Traffic.driveCapacity + 2 * missileSlots) Additive
    // Hoefe stehen gross im Bild: feinere Scheibe als die wenige Pixel grossen Partikel.
    let haloMesh = Renderer.createMesh renderer (ProceduralMeshes.glowSprite 28 6)
    let engineHaloBatch =
        Renderer.createBatch renderer haloMesh (18 + 2 * extraDrives + ShipHardpoints.daaTurrets.Length + MaxEnemies * 10 + CapitalMeshes.drives.Length + CapitalMeshes.beacons.Length + SovereignMeshes.beacons.Length + Traffic.lampCapacity + missileSlots) Additive
    let shieldBatch = Renderer.createBatch renderer shieldMesh (1 + MaxEnemies) Additive
    // Kampfeffekte: je Bolt Saum und Kern; der Glow-Batch traegt Partikel, je Bolt
    // Lichthof und Muendungsstern (2 Scheiben) sowie die Lichthoefe der Mineralien.
    let energyMesh = Renderer.createMesh renderer (ProceduralMeshes.energyBolt ())
    // Bis zu drei Pakete mit Kern je Bolt (CombatVfx.LookPackets), auch für die 220 Prolog-Bolzen.
    let laserBatch = Renderer.createBatch renderer energyMesh (world.Lasers.Capacity * 6) Additive
    let beamBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.beamColumn ())) ((MaxEnemies + 1) * 3) Additive
    let glowBatch = Renderer.createBatch renderer particleMesh (world.Particles.Capacity + world.Lasers.Capacity * 3 + Salvage.Capacity + (MaxEnemies + 1) * 4) Additive
    let streakBatch = Renderer.createBatch renderer energyMesh world.Particles.Capacity Additive
    let ringBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.shockRing ())) 192 Additive
    // GPU-Partikel; die Kampf-Emitter in Effects schreiben ueber attach hinein.
    let gpuParticles = GpuParticles.create renderer GpuParticles.DefaultBudget
    GpuParticles.attach gpuParticles

    Camera.snap camera world.Player.Position world.Player.Rotation

    let hud = Hud.create hudCanvas
    let sound = Sound.create ()
    let best = loadBest ()
    Hud.setBest hud best
    let scale = ShipHardpoints.interceptorScale

    let scene =
        { Renderer = renderer
          Hud = hud
          Shop = Shop.create ()
          Skills = SkillUi.create ()
          ResearchUi = ResearchUi.create ()
          CrewUi = CrewUi.create ()
          Research = Research.create ()
          Yard = BlockadeUi.create ()
          Blockade = Blockade.create ()
          Economy = SupplyChains.create Universe.sectors.Length
          Sortie = CapitalFlight.create ()
          School = FlightSchool.create ()
          Fleet = ShipCatalog.create ()
          SovereignWarningArmed = false
          Prologue = None
          Wake = None
          Rescue = None
          RescueTransport = hullBatch 46.0 0.42 RescueModels.transport
          RescueCabin = hullBatch 43.0 0.38 RescueModels.cabin
          RescueCollar = hullBatch 28.0 0.26 RescueModels.collar
          RescueClinic = hullBatch 46.0 0.40 RescueModels.clinic
          RescueDebris = hullBatch 60.0 0.44 RescueModels.debris
          Ocelot = hullBatch 58.0 0.53 AetherWingMeshes.ocelot
          OcelotStand = lazy (
              let batch = (hullBatch 34.0 0.31 Hangar04.ocelotStand).Value
              let position = DuelArena.hangarPosition + Quat.rotateVec3 DuelArena.hangarRotation Hangar04.berth02
              InstanceBatch.push batch position (DuelArena.hangarRotation * Hangar04.facing02) Vec3.one 1. 1. 1. 0.
              batch)
          RescueSuit = lazy (SilexFigure.create renderer)
          RescueAirlock = hullBatch 43.0 0.38 RescueModels.ventedCabin
          RescueHatch = hullBatch 43.0 0.38 RescueModels.hatchLeaf
          OcelotOpen = hullBatch 58.0 0.53 AetherWingMeshes.ocelotOpen
          OcelotHood = hullBatch 58.0 0.53 AetherWingMeshes.ocelotHood
          RescueReader = lazy (RescueConsole.create renderer)
          PendingOrigin = None
          Training = None
          PrologueBatches = lazy (Prologue.createBatches renderer)
          CustomsBatches = lazy (
            let batch model count = Renderer.createBatch renderer (Renderer.createMesh renderer (model ())) count Opaque
            // The dark armour catches a hard highlight in the Helios sun.
            let armoured model count =
                let b = batch model count
                b.Shininess <- 48.0
                b.Specular <- 0.42
                b
            { Cruiser = armoured CapitalMeshes.cruiser 1
              Shutter = armoured (fun () -> CapitalMeshes.shutter false) 1
              Breach = armoured (fun () -> CapitalMeshes.shutter true) 1
              Battery = armoured CapitalMeshes.battery 2
              Bomber = batch PlayerMeshes.bomber 1
              Torpedoes = batch PlayerMeshes.torpedo 2 })
          Contact = DockContact.create sound
          Saves = SaveUi.create ()
          SaveReturnState = States.menu
          SaveDirty = false
          FlightChanged = false
          SaveTimer = 0.0
          SaveRetryDelay = 0.0
          ResumeJson = None
          CourseTarget = None
          CourseVia = None
          WreckSalvage = Map.empty
          PortPackets = 0; PortLinkTime = 0.0
          OuterFlight = OuterRoutes.empty
          Marauders = Marauders.empty
          Lookout = -1
          DriftCentre = None
          Poi = SectorPoi.empty
          Crew = Crew.create ()
          Dialogue = DockDialogue.start
          OuterCallHeard = false
          Watch = Attendance.create 1
          Wallet = Economy.create ()
          Cargo = TradeSystem.createCargo 16
          Markets = TradeSystem.createUniverseMarkets ()
          Turret = Turret.create ()
          DaaTurrets = Array.empty
          Missiles = squadron.Weapons.Rack
          Squadron = squadron
          Pickups = Salvage.create ()
          Sound = sound
          Input = Input.attach glCanvas
          Camera = camera
          World = world
          Brains = Array.init MaxEnemies AI.createBrain
          Defense = FleetDefense.create None
          HullBatches = hullBatches
          ThetaCopies = hullBatches |> Array.map (fun b -> lazy (Renderer.createBatch renderer b.Value.Mesh 1 Additive))
          SimulatorWraith = lazy (StealthSkin.batch renderer StealthWingMeshes.wraithDrives 9.3 4 (StealthWingMeshes.wraith ()))
          Emblem = ShipEmblem.create renderer
          Outfit = OutfitVisuals.create renderer
          DeckCargoBatches = Array.init (DeckCargo.sealedIndex + 1) (fun i ->
              let geometry = if i = DeckCargo.sealedIndex then ProceduralMeshes.sealedFreight () else ProceduralMeshes.deckPackage TradeSystem.commodities.[i].Id
              Renderer.createBatch renderer (Renderer.createMesh renderer geometry) DeckCargo.haulerMounts.Length Opaque)
          EnemyBatches = enemyBatches
          EnemySurfaces = enemySurfaces
          CrystalBatch = Renderer.createBatch renderer crystalMesh Salvage.Capacity Opaque
          StationBatches = stationBatches
          TrainingHangar = lazy (
              let part mesh scale material shine specular =
                  let batch = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) 1 Opaque
                  batch.Material <- material
                  batch.Shininess <- shine
                  batch.Specular <- specular
                  InstanceBatch.push batch DuelArena.hangarPosition DuelArena.hangarRotation (Vec3.one*scale) 1.0 1.0 1.0 0.0
                  batch
              [| part (Hangar04.build ()) 1.0 -2.25 36.0 0.28
                 part (Hangar04Rock.build ()) Hangar04Rock.scale 4.0 11.0 0.09 |])
          CivilStations = CivilStations.create renderer Habitats.scenery
          RelicBatches = relicBatches
          OuterModels = lazy (OuterSiteMeshes.create renderer)
          PoiModels = lazy (PoiMeshes.create renderer)
          ArchiveScan = None
          FreighterBatch = freighters
          LifeboatBatch = lazy (Renderer.createBatch renderer (Renderer.createMesh renderer (CivilTrafficMeshes.lifeboat ())) 1 Opaque)
          TrolleyBatch = lazy (Renderer.createBatch renderer (Renderer.createMesh renderer (PortWork.slingLoad ())) 1 Opaque)
          BuoyFrames = buoyBatch buoyBody
          BuoyLenses = buoyBatch buoyLens
          GateFrameBatch = gateFrameBatch
          GateRingBatch = gateRingBatch
          TurretBaseBatch = Renderer.createBatch renderer turretBaseMesh (1 + ShipHardpoints.daaTurrets.Length) Opaque
          TurretBatch = Renderer.createBatch renderer turretMesh (1 + ShipHardpoints.daaTurrets.Length) Opaque
          MissileBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (MissileVisuals.model ())) missileSlots Opaque
          MissileTrailBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (MissileVisuals.ribbon ())) (missileSlots * 80) Additive
          AsteroidBatches = asteroidBatches
          WreckBatches = Universe.sectors |> Array.mapi (fun index _ -> WreckFields.batches renderer index)
          AsteroidFrustum = Frustum.create ()
          DebrisBatch = debrisBatch
          HullFragments = ShipBreakup.createBatch renderer
          Sky = sky
          DustBatch = dustBatch
          ExhaustBatch = exhaustBatch
          EngineHaloBatch = engineHaloBatch
          ShieldBatch = shieldBatch
          LaserBatch = laserBatch
          Hardware = WeaponVisuals.hardware renderer
          BeamBatch = beamBatch
          GlowBatch = glowBatch
          Dust = createDust ()
          EnemyScale = Vec3(scale, scale, scale)
          State = States.menu
          StateTime = 0.0
          Phase = States.intermission
          PhaseTimer = 0.0
          Wave = 0
          Score = 0
          Kills = 0
          Best = best
          DeathTimer = 0.0
          EnemiesAlive = 0
          Spawned = 0
          SpawnTimer = 0.0
          Trading = true
          Sector = 0
          TradeProfit = 0.0
          Trips = 0
          Patrol = Array.empty
          Interception = None
          Upgrades = Array.zeroCreate 3
          Shake = 0.0
          BoostReserve = 1.0
          BoostRest = 0.0
          BoostLocked = false
          LookBack = false
          ShowStats = false
          MatchSpeed = false
          SensitivityOverride = false
          ShowHelp = false
          PrevBoostLocked = false
          PrevOverdrive = 0.0
          PrevShieldUp = true
          PrevShieldDelay = 0.0
          UpgradeNotified = false
          JumpNotifiedSector = -1
          JumpTransitUntil = 0.0
          GateContactUntil = 0.0
          CountermeasureCooldown = 0.0
          NaniteTimer = 0.0
          ReflectorCooldown = 0.0
          PrevBoostDown = false
          RadioTimer = 14.0
          RadioPending = []
          RadioPendingDelay = 0.0
          RadioRecent = []
          Time = 0.0
          LastTimestamp = -1.0
          Accumulator = 0.0
          FrameCounter = 0
          StatTimer = 0.0
          Landmarks = LandmarkMeshes.create renderer
          Traffic = Traffic.create renderer
          VfxStreakBatch = streakBatch
          VfxRingBatch = ringBatch
          Graphics = GraphicsSettings.Settings(renderer)
          GpuParticles = gpuParticles
          Trails = EngineTrails.create MaxEnemies Traffic.capacity
          CombatLights = CombatLights.create () }
    let initAtmo = (Universe.sectorByIndex 0).Atmosphere
    Lights.setSun renderer.Lights initAtmo.SunDir.X initAtmo.SunDir.Y initAtmo.SunDir.Z initAtmo.SunColor.X initAtmo.SunColor.Y initAtmo.SunColor.Z
    Lights.setAmbient renderer.Lights initAtmo.Ambient.X initAtmo.Ambient.Y initAtmo.Ambient.Z
    SkyLight.apply renderer.Lights 0
    renderer.ClearColor.[0] <- float32 initAtmo.ClearColor.X
    renderer.ClearColor.[1] <- float32 initAtmo.ClearColor.Y
    renderer.ClearColor.[2] <- float32 initAtmo.ClearColor.Z
    scene
