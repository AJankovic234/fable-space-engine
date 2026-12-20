module SpaceEngine.Main

// =====================================================================================
//  Main.fs  -  Spielschleife, Missionsabschnitte und Aufrüstung
//
//  Ablauf eines Frames (requestAnimationFrame, variable Bildrate):
//    1. Eingabe-Flanken auswerten (Start, Pause, Kamera)
//    2. Simulation in festen 120-Hz-Schritten ueber einen Akkumulator:
//         Spieler-Eingabe -> AI.update -> Physics.step
//    3. Ereignisse der Simulation auswerten (Punkte, Treffer-Feedback, Spielende)
//    4. Wave-System fortschreiben
//    5. Kamera nachfuehren, Szene interpoliert zeichnen, HUD zeichnen
//
//  Playing <-> Paused; abgeschlossener Sektor -> Refitting -> Playing.
//  Sechs gesicherte Sektoren -> Victory; Schiff zerstört -> GameOver.
//  Pro Sektor treffen feste gemischte Verbände in Verstärkungsgruppen ein.
// =====================================================================================

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom

// -------------------------------------------------------------------------------------
//  Zustaende
// -------------------------------------------------------------------------------------

type GameState =
    /// Titelbildschirm mit Kestrels Anflugbild.
    | Menu
    | Playing
    /// Simulation angehalten, Bild bleibt stehen.
    | Paused
    | Refitting
    | Victory
    /// Spieler zerstoert; die Welt laeuft weiter, bis neu gestartet wird.
    | GameOver
    /// Spielbarer Prolog „NULL-SIGNATUR“ (isoliert von Spielstand und Hauptwelt).
    | PlayingPrologue

type WavePhase =
    /// Pause zwischen zwei Wellen.
    | Intermission
    /// Gegner der aktuellen Welle sind unterwegs.
    | Fighting
    | Salvaging

/// Einmal angelegte Instanzen der feldlosen DU-Faelle: Fable wuerde sonst bei jeder
/// Zuweisung ein neues Objekt erzeugen.
module private States =
    let menu = Menu
    let playing = Playing
    let paused = Paused
    let refitting = Refitting
    let victory = Victory
    let gameOver = GameOver
    let prologue = PlayingPrologue
    let intermission = Intermission
    let fighting = Fighting
    let salvaging = Salvaging

// -------------------------------------------------------------------------------------
//  Konstanten
// -------------------------------------------------------------------------------------

[<Literal>]
let private PhysicsStep = 0.008333333333333333 // 1/120 s

/// Obergrenze an Physikschritten pro Frame (verhindert die "Todesspirale",
/// wenn ein Frame laenger dauert als die Simulation aufholen kann).
[<Literal>]
let private MaxStepsPerFrame = 8

[<Literal>]
let private InitialAsteroids = 420

/// Plätze für den größten Missionsverband einschließlich Reserve.
[<Literal>]
let private MaxEnemies = 16

[<Literal>]
let private DustCount = 420

/// Kantenlaenge des Wuerfels um die Kamera, in dem der Raumstaub lebt.
[<Literal>]
let private DustCell = 160.0

/// Pro Staubkorn: [x, y, z, Groesse]
[<Literal>]
let private DustStride = 4

/// Sekunden zwischen zwei Wellen.
[<Literal>]
let private IntermissionTime = 8.0

/// Sekunden zwischen der Zerstoerung des Spielers und dem Game-Over-Bildschirm.
[<Literal>]
let private DeathDelay = 2.6

/// Schluessel des Bestwerts im localStorage des Browsers.
[<Literal>]
let private BestKey = "fable-space-engine.best"

// -------------------------------------------------------------------------------------
//  Szene
// -------------------------------------------------------------------------------------

type private BlockadeModels =
    { Cruiser: InstanceBatch
      Shutter: InstanceBatch
      Breach: InstanceBatch
      Battery: InstanceBatch
      Bomber: InstanceBatch
      Torpedoes: InstanceBatch }

type private Scene =
    { Renderer: Renderer
      Hud: Hud
      Shop: ShopUi
      Skills: SkillUi
      ResearchUi: ResearchUi
      Research: ResearchState
      Yard: BlockadeUi
      mutable Blockade: BlockadeState
      mutable Sortie: CapitalFlightState
      mutable School: FlightSchoolState
      mutable Fleet: HangarFleet
      mutable SovereignWarningArmed: bool
      mutable Prologue: PrologueState option
      Training: Duel.State option
      PrologueBatches: Lazy<Prologue.Batches>
      CustomsBatches: Lazy<BlockadeModels>
      Contact: DockContact
      Saves: SaveUi
      mutable SaveReturnState: GameState
      mutable SaveDirty: bool
      mutable FlightChanged: bool
      mutable SaveTimer: float
      mutable SaveRetryDelay: float
      mutable ResumeJson: string option
      mutable CourseTarget: string option
      mutable CourseVia: string option
      mutable WreckSalvage: Map<string, WreckStock>
      mutable PortPackets: int
      mutable OuterFlight: OuterRoutes.FlightLog
      /// Schwerpunkt des Wanderfelds im laufenden Bild (Leitfeuer und HUD-Peilung).
      mutable DriftCentre: Vec3 option
      mutable Poi: SectorPoi.Log
      mutable OuterCallHeard: bool
      mutable Watch: Attendance.Log
      mutable PortLinkTime: float
      Wallet: Wallet
      Cargo: CargoHold
      Markets: StationMarket[]
      Turret: AutoTurret
      mutable DaaTurrets: AutoTurret[]
      Missiles: MissileRack
      Pickups: ResizeArray<MineralPickup>
      Sound: SoundEngine
      Input: InputState
      Camera: Camera
      World: World
      Brains: AiBrain[]
      mutable Defense: FleetDefense.State
      // --- Batches (je ein Draw-Call) ---
      HullBatches: Lazy<InstanceBatch>[]
      Emblem: ShipEmblem
      Outfit: OutfitVisuals
      DeckCargoBatches: InstanceBatch[]
      EnemyBatches: InstanceBatch[]
      CrystalBatch: InstanceBatch
      StationBatches: Lazy<InstanceBatch>[]
      RelicBatches: Lazy<InstanceBatch>[]
      OuterModels: Lazy<OuterSiteMeshes.Models>
      PoiModels: Lazy<PoiMeshes.Models>
      mutable ArchiveScan: ArchiveScan option
      FreighterBatch: InstanceBatch
      LifeboatBatch: Lazy<InstanceBatch>
      TrolleyBatch: Lazy<InstanceBatch>
      BuoyFrames: InstanceBatch
      BuoyLenses: InstanceBatch
      GateFrameBatch: InstanceBatch
      GateRingBatch: InstanceBatch
      TurretBaseBatch: InstanceBatch
      TurretBatch: InstanceBatch
      MissileBatch: InstanceBatch
      AsteroidBatches: Lazy<InstanceBatch[]>[]
      WreckBatches: Lazy<(WreckSite * InstanceBatch)[]>[]
      AsteroidFrustum: FrustumPlanes
      DebrisBatch: InstanceBatch
      Sky: SkyBackdrop
      DustBatch: InstanceBatch
      ExhaustBatch: InstanceBatch
      EngineHaloBatch: InstanceBatch
      ShieldBatch: InstanceBatch
      LaserBatch: InstanceBatch
      BeamBatch: InstanceBatch
      GlowBatch: InstanceBatch
      Dust: JS.Float32Array
      EnemyScale: Vec3
      // --- Spielzustand ---
      mutable State: GameState
      /// Sekunden seit dem letzten Zustandswechsel.
      mutable StateTime: float
      mutable Phase: WavePhase
      mutable PhaseTimer: float
      mutable Wave: int
      mutable Score: int
      mutable Kills: int
      mutable Best: int
      mutable DeathTimer: float
      mutable EnemiesAlive: int
      mutable Spawned: int
      mutable SpawnTimer: float
      mutable Trading: bool
      mutable Sector: int
      mutable TradeProfit: float
      mutable Trips: int
      mutable Patrol: EnemyRole[]
      Upgrades: int[]
      /// Kamerawackeln nach Treffern und nahen Explosionen (klingt ab).
      mutable Shake: float
      /// Boost-Vorrat 0..1. Leer gesperrt, bis er sich teilweise erholt hat.
      mutable BoostReserve: float
      /// Sekunden seit dem letzten Boost (Erholung setzt verzoegert ein).
      mutable BoostRest: float
      mutable BoostLocked: bool
      /// Heckblick war im letzten Frame aktiv (Kamera springt beim Wechsel).
      mutable LookBack: bool
      /// FPS-/Draw-Call-Zeile oben links (F3).
      mutable ShowStats: bool
      /// Schub folgt dem Tempo des erfassten Ziels (L), bis der Pilot selbst regelt.
      mutable MatchSpeed: bool
      /// Der Regler im Hauptmenue wurde bewegt: Sein Wert gilt statt des gespeicherten.
      mutable SensitivityOverride: bool
      /// Tastenuebersicht ueber dem Flugbild (F1).
      mutable ShowHelp: bool
      // --- Audio-Zustandsflanken ---
      mutable PrevBoostLocked: bool
      mutable PrevOverdrive: float
      mutable PrevShieldUp: bool
      mutable PrevShieldDelay: float
      mutable UpgradeNotified: bool
      mutable JumpNotifiedSector: int
      mutable JumpTransitUntil: float
      mutable GateContactUntil: float
      mutable CountermeasureCooldown: float
      mutable NaniteTimer: float
      mutable ReflectorCooldown: float
      mutable PrevBoostDown: bool
      mutable RadioTimer: float
      mutable RadioPending: RadioLine list
      mutable RadioPendingDelay: float
      mutable RadioRecent: string list
      // --- Zeit ---
      mutable Time: float
      mutable LastTimestamp: float
      mutable Accumulator: float
      mutable FrameCounter: int
      mutable StatTimer: float
      Landmarks: LandmarkMeshes.Models
      Traffic: Traffic.Fleet
      /// Funken und gluehende Splitter (ParticleKind.Streak).
      VfxStreakBatch: InstanceBatch
      /// Stossringe und Schildtreffer (ParticleKind.Ring).
      VfxRingBatch: InstanceBatch
      Graphics: GraphicsSettings.Settings
      /// GPU-Partikel: Triebwerksspuren, Gefechtsfunken, Glut, Rauch, Guertelstaub.
      GpuParticles: GpuParticleSystem
      Trails: EngineTrails.Emitters
      /// Abklingende Lichter der Zerstoerungsstufen (CombatLights).
      CombatLights: CombatLightPool }
    member scene.Pilot = scene.World.Pilot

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

let private saveBest (value: int) =
    try
        window.localStorage.setItem (BestKey, string value)
    with _ ->
        ()

let private stationOrientation =
    Quat.fromAxisAngle Vec3.unitY -0.39 * Quat.fromAxisAngle Vec3.unitX 0.16

[<Literal>]
let private ApproachPairs = 5

let private createScene () : Scene =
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
    World.reset world InitialAsteroids

    // Batches
    let hullBatches =
        PlayerMeshes.models
        |> Array.mapi (fun index geometry -> lazy (
            let capacity = if index = 2 then 2 else 1 // Spieler und Wingman können beide Sperber fliegen.
            let batch = Renderer.createBatch renderer (Renderer.createMesh renderer (geometry ())) capacity Opaque
            batch.Shininess <- 70.0
            batch.Specular <- 0.6
            batch))
    let enemyBatches =
        Array.init (int EnemyRole.Blocker + 1) (fun index ->
            let mesh =
                match enum<EnemyRole> index with
                | EnemyRole.Drone -> EnemyMeshes.drone ()
                | EnemyRole.Scout -> EnemyMeshes.scout ()
                | EnemyRole.Gunship -> EnemyMeshes.gunship ()
                | EnemyRole.Bomber -> EnemyMeshes.bomber ()
                | EnemyRole.Commander -> EnemyMeshes.corvette ()
                | EnemyRole.Blocker -> EnemyMeshes.blocker ()
                | _ -> invalidArg "index" "Unbekannte Gegnerrolle"
            let batch = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) MaxEnemies Opaque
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
    let exhaustBatch = Renderer.createBatch renderer exhaustMesh (11 + 2 * extraDrives + MaxEnemies * 10 + CapitalMeshes.drives.Length + Traffic.driveCapacity) Additive
    // Hoefe stehen gross im Bild: feinere Scheibe als die wenige Pixel grossen Partikel.
    let haloMesh = Renderer.createMesh renderer (ProceduralMeshes.glowSprite 28 6)
    let engineHaloBatch =
        Renderer.createBatch renderer haloMesh (18 + 2 * extraDrives + ShipHardpoints.daaTurrets.Length + MaxEnemies * 10 + CapitalMeshes.drives.Length + CapitalMeshes.beacons.Length + SovereignMeshes.beacons.Length + Traffic.lampCapacity) Additive
    let shieldBatch = Renderer.createBatch renderer shieldMesh (1 + MaxEnemies) Additive
    // Kampfeffekte: je Bolt Saum und Kern; der Glow-Batch traegt Partikel, je Bolt
    // Lichthof und Muendungsstern (2 Scheiben) sowie die Lichthoefe der Mineralien.
    let energyMesh = Renderer.createMesh renderer (ProceduralMeshes.energyBolt ())
    // Bis zu drei Pakete mit Kern je Bolt (CombatVfx.LookPackets), auch für die 220 Prolog-Bolzen.
    let laserBatch = Renderer.createBatch renderer energyMesh (world.Lasers.Capacity * 6) Additive
    let beamBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.beamColumn ())) ((MaxEnemies + 1) * 3) Additive
    let glowBatch = Renderer.createBatch renderer particleMesh (world.Particles.Capacity + world.Lasers.Capacity * 3 + Salvage.Capacity + (MaxEnemies + 1) * 4) Additive
    let streakBatch = Renderer.createBatch renderer energyMesh world.Particles.Capacity Additive
    let ringBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.shockRing ())) 128 Additive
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
          Research = Research.create ()
          Yard = BlockadeUi.create ()
          Blockade = Blockade.create ()
          Sortie = CapitalFlight.create ()
          School = FlightSchool.create ()
          Fleet = ShipCatalog.create ()
          SovereignWarningArmed = false
          Prologue = None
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
          DriftCentre = None
          Poi = SectorPoi.empty
          OuterCallHeard = false
          Watch = Attendance.create 1
          Wallet = Economy.create ()
          Cargo = TradeSystem.createCargo 16
          Markets = TradeSystem.createUniverseMarkets ()
          Turret = Turret.create ()
          DaaTurrets = Array.empty
          Missiles = Missiles.create ()
          Pickups = Salvage.create ()
          Sound = sound
          Input = Input.attach glCanvas
          Camera = camera
          World = world
          Brains = Array.init MaxEnemies AI.createBrain
          Defense = FleetDefense.create None
          HullBatches = hullBatches
          Emblem = ShipEmblem.create renderer
          Outfit = OutfitVisuals.create renderer
          DeckCargoBatches = Array.init (DeckCargo.sealedIndex + 1) (fun i ->
              let geometry = if i = DeckCargo.sealedIndex then ProceduralMeshes.sealedFreight () else ProceduralMeshes.deckPackage TradeSystem.commodities.[i].Id
              Renderer.createBatch renderer (Renderer.createMesh renderer geometry) DeckCargo.haulerMounts.Length Opaque)
          EnemyBatches = enemyBatches
          CrystalBatch = Renderer.createBatch renderer crystalMesh Salvage.Capacity Opaque
          StationBatches = stationBatches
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
          MissileBatch = Renderer.createBatch renderer (Renderer.createMesh renderer (PlayerMeshes.torpedo ())) Missiles.PoolSize Opaque
          AsteroidBatches = asteroidBatches
          WreckBatches = Universe.sectors |> Array.mapi (fun index _ -> WreckFields.batches renderer index)
          AsteroidFrustum = Frustum.create ()
          DebrisBatch = debrisBatch
          Sky = sky
          DustBatch = dustBatch
          ExhaustBatch = exhaustBatch
          EngineHaloBatch = engineHaloBatch
          ShieldBatch = shieldBatch
          LaserBatch = laserBatch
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

// -------------------------------------------------------------------------------------
//  Spielablauf
// -------------------------------------------------------------------------------------

let private clearArchiveScan (scene: Scene) =
    scene.ArchiveScan <- None
    Hud.hideRecovery ()
    Sound.receiver scene.Sound -1.0

let private setState (scene: Scene) (state: GameState) =
    scene.State <- state
    if state <> Playing && state <> Paused then scene.Camera.OpticsActive <- false
    Hud.showSchool (if state = Playing then scene.School.Step else FlightSchool.Off)
    scene.StateTime <- 0.0
    if state = Paused || state = Menu || state = GameOver || state = PlayingPrologue then Sound.clearRadio scene.Sound
    if state <> Playing then clearArchiveScan scene
    if state <> PlayingPrologue then
        Prologue.hideUi ()
        // Der Prolog dimmt Himmel und Himmelskörper für seine Filmszenen; das Spiel sieht sie voll.
        scene.Sky.Gain <- 1.0
        scene.Sky.BodyGain <- 1.0
    let menu = document.getElementById "flight-menu"
    if state = Menu then menu.removeAttribute "hidden" else menu.setAttribute ("hidden", "")

let private sectorIndex (scene: Scene) = if scene.Trading then scene.Sector else max 0 (scene.Wave - 1)
let private currentSector (scene: Scene) = Universe.sectorByIndex (sectorIndex scene)

let private archivePosition (scene: Scene) sector =
    if scene.Trading then OuterRoutes.sites.[sector].Archive
    else RelicArchive.position (currentSector scene).Outpost.Position sector

let private storage =
    { Read = fun key -> window.localStorage.getItem key
      Write = fun key json -> window.localStorage.setItem(key, json) }

let private readSlot slot = SaveStore.read storage slot GameSave.isValid

let private canSave (scene: Scene) =
    scene.Training.IsNone && scene.State <> Menu && scene.State <> GameOver && scene.State <> PlayingPrologue && scene.World.Player.Alive

let private saveNotice (scene: Scene) failed text =
    scene.Hud.SaveFailed <- failed
    scene.Hud.SaveText <- text
    scene.Saves.Status.textContent <- text
    if scene.State = Menu then (document.getElementById "menu-notice").textContent <- if failed then text else ""

let private refreshSaveSlots (scene: Scene) =
    let entries = SaveStore.slots |> Array.map (fun slot -> slot, readSlot slot)
    let latest =
        entries
        |> Array.choose (fun (_, entry) ->
            entry.Json |> Option.bind (fun json ->
                match GameSave.decode json with
                | Ok data -> Some(data, json)
                | Error _ -> None))
        |> Array.sortByDescending (fun (data, _) -> data.SavedAt)
        |> Array.tryHead
    scene.ResumeJson <- latest |> Option.map snd
    scene.Hud.HasSave <- latest.IsSome
    let brief = document.getElementById "menu-brief"
    (document.getElementById "menu-launch").hidden <- latest.IsNone
    (document.getElementById "menu-new-key").hidden <- latest.IsSome
    let record = document.getElementById "menu-record"
    match latest with
    | Some(data, _) ->
        brief.setAttribute ("hidden","")
        record.textContent <- SaveUi.summary data
    | None ->
        brief.removeAttribute "hidden"
        record.textContent <- "Vier Startschiffe und eine DAA-Schnellfregatte mit Code"
    match entries |> Array.tryFind (fun (_, entry) -> entry.Error <> "") with
    | Some(_, entry) -> saveNotice scene true entry.Error
    | None -> ()
    if scene.Saves.Visible then SaveUi.render scene.Saves entries (canSave scene)

let private sectorOps = SectorOps.create ()

/// Sehenswürdigkeiten und Schürfer im Sektor (SectorSights); beim ersten Zeichnen angelegt.
let mutable private sightModels : SectorSights.Models option = None

let private snapshot (scene: Scene) =
    let run =
        { Trading = scene.Trading; SectorId = (currentSector scene).Id; Wave = scene.Wave
          CourseTarget = scene.CourseTarget; CourseVia = scene.CourseVia
          WreckSalvage = if scene.WreckSalvage.IsEmpty then None else Some (scene.WreckSalvage |> Map.toArray |> Array.map snd)
          SalvagedMissiles = if scene.Missiles.Reserve > 0 then Some scene.Missiles.Reserve else None
          WreckVoices = if WreckVoices.saved () <> 0 then Some (WreckVoices.saved ()) else None
          PortPackets = if scene.PortPackets = 0 then None else Some scene.PortPackets
          OuterFlight = if scene.Trading then Some scene.OuterFlight else None
          Defense = if scene.Trading then Some scene.Defense.Timers else None
          Poi = if scene.Trading then Some scene.Poi else None
          Operation = if scene.Trading then SectorOps.snapshot sectorOps scene.Sector else None
          Watch = if scene.Trading then Some scene.Watch else None
          Phase = (match scene.Phase with Intermission -> 0 | Fighting -> 1 | Salvaging -> 2)
          PhaseTimer = scene.PhaseTimer; Spawned = scene.Spawned; SpawnTimer = scene.SpawnTimer
          Patrol = Array.map int scene.Patrol; Score = scene.Score; Kills = scene.Kills
          Profit = scene.TradeProfit; Trips = scene.Trips; Docked = (scene.State = Refitting)
          Completed = (scene.State = Victory); Combo = scene.Hud.Combo; ComboTimer = scene.Hud.ComboTimer
          HeardContacts = Some (DockContact.heard scene.Contact)
          School = if scene.Trading then Some scene.School else None
          Blockade = if scene.Trading then Some scene.Blockade else None
          Sortie = if scene.Trading then Some scene.Sortie else None
          Fleet = Some scene.Fleet
          Recovery = None }
    let settings =
        { Camera = (if scene.Camera.Mode = Cockpit then 1 else 0); Muted = scene.Sound.Muted
          InvertPitch = scene.Input.InvertPitch; Sensitivity = scene.Input.MouseSensitivity }
    { GameSave.capture run settings (SaveUi.now()) scene.World scene.Brains scene.Wallet scene.Cargo scene.Markets scene.Upgrades scene.Turret scene.Pickups with
        Research = Some scene.Research
        DaaTurrets = if scene.DaaTurrets.Length > 0 then Some (Array.map GameSave.captureTurret scene.DaaTurrets) else None }

let private saveFlight (scene: Scene) slot =
    if canSave scene then
        let data = snapshot scene
        let json = GameSave.encode data
        let result = SaveStore.write storage slot json GameSave.isValid
        if result.Ok then
            scene.ResumeJson <- Some json
            scene.Hud.HasSave <- true
        if slot = "auto" then
            scene.SaveDirty <- false
            scene.FlightChanged <- not result.Ok
            scene.SaveTimer <- 0.0
            scene.SaveRetryDelay <- if result.Ok then 0.0 else 20.0
        if result.Ok then
            saveNotice scene false (if slot = "auto" then "Automatisch gesichert · F8" else SaveUi.label slot + " gesichert.")
            if slot <> "auto" then Sound.tradeConfirm scene.Sound
        else
            saveNotice scene true result.Error
            if scene.Saves.Visible then Sound.uiError scene.Sound

let private applySectorAtmosphere (scene: Scene) =
    let sector = sectorIndex scene
    scene.World.Customs <- if scene.Trading && sector = 1 && not scene.Blockade.Lifted then Some scene.Sortie else None
    if scene.World.SectorIndex <> sector then
        scene.Pilot.PulseTime <- 0.0
        clearArchiveScan scene
    scene.World.SectorIndex <- sector
    if not (PilotSkills.contains scene.Pilot.Visited sector) then
        scene.Hud.RewardText <- "+1 STACK-PUNKT · SEKTOR ENTDECKT"
        scene.Hud.RewardTime <- 4.0
    PilotSkills.visit scene.Pilot sector
    let atmo = (currentSector scene).Atmosphere
    Lights.setSun scene.Renderer.Lights atmo.SunDir.X atmo.SunDir.Y atmo.SunDir.Z atmo.SunColor.X atmo.SunColor.Y atmo.SunColor.Z
    Lights.setAmbient scene.Renderer.Lights atmo.Ambient.X atmo.Ambient.Y atmo.Ambient.Z
    SkyLight.apply scene.Renderer.Lights sector
    scene.Renderer.ClearColor.[0] <- float32 atmo.ClearColor.X
    scene.Renderer.ClearColor.[1] <- float32 atmo.ClearColor.Y
    scene.Renderer.ClearColor.[2] <- float32 atmo.ClearColor.Z
let private canAdvance (scene: Scene) = not scene.Trading && scene.Phase = Salvaging && scene.Wave > 0 && scene.Wave < Mission.stages.Length

let private encounterRoles (scene: Scene) = if scene.Trading then scene.Patrol else (Mission.stage scene.Wave).Enemies

let private pirateEncounter (scene: Scene) =
    scene.Trading && scene.Sortie.Role = 0 && not (FlightSchool.onRange scene.School.Step)

let private dockBlocked (scene: Scene) =
    scene.School.Step = FlightSchool.Off && scene.Phase = Fighting &&
    (not scene.Trading || scene.World.Enemies |> Array.exists (fun enemy -> enemy.Alive && Vec3.distance enemy.Position (currentSector scene).Outpost.Position < 230.0))

let private clearShippingLanes (scene: Scene) =
    let field = scene.World.Asteroids
    for i in field.Count-1 .. -1 .. 0 do
        let o = i*AsteroidField.Stride
        let point = Vec3(float field.Data.[o],float field.Data.[o+1],float field.Data.[o+2])
        if Traffic.inShippingLane scene.Sector point (float field.Data.[o+6]) then
            AsteroidField.remove field i

let private seedTradeBelt (scene: Scene) =
    // Jeder Sektor hat seine eigene Landschaft; Erz liegt in Nestern weit weg von der Station.
    SectorFields.generate scene.World.Asteroids scene.World.Rng scene.Sector
    clearShippingLanes scene

let private clearDockingArea (scene: Scene) =
    let sector = sectorIndex scene
    let cruiserPresent = scene.Trading && sector = Blockade.helios && not scene.Blockade.Lifted
    AsteroidField.clearDockingArea sector cruiserPresent scene.World.Asteroids

/// Liegt der Punkt mit `margin` Abstand ausserhalb aller Asteroiden?
let private isFreeSpace (field: AsteroidField) (x: float) (y: float) (z: float) (margin: float) : bool =
    let d = field.Data
    let mutable free = true

    for i in 0 .. field.Count - 1 do
        let o = i * AsteroidField.Stride
        let dx = float d.[o] - x
        let dy = float d.[o + 1] - y
        let dz = float d.[o + 2] - z
        let reach = float d.[o + 6] + margin

        if dx * dx + dy * dy + dz * dz < reach * reach then
            free <- false

    free

/// Verstärkungen kommen mit Abstand und vorwiegend aus dem vorderen Halbraum.
/// Sein Patrouillengebiet ist die aktuelle Position des Spielers - er fliegt
/// also heran und entdeckt ihn dabei.
let private spawnEnemy (scene: Scene) (index: int) =
    let world = scene.World
    let rng = world.Rng
    let player = world.Player
    let mutable position = player.Position
    let mutable attempts = 0
    let mutable placed = false

    while not placed && attempts < 12 do
        let angle = float index * 2.39996 + rng.Range(-0.25, 0.25)
        let local = Vec3(sin angle * 0.9, rng.Range(-0.22, 0.22), -0.7 - abs (cos angle) * 0.5)
        let direction = Quat.rotateVec3 player.Rotation (Vec3.normalize local)
        position <-
            match if scene.OuterFlight.Engaged then OuterRoutes.threat scene.Sector world.Time |> Option.map fst
                  else SectorOps.anchor sectorOps scene.Sector with
            // Einsätze der Sektorlage: die Gegner sind schon am Einsatzort.
            | Some point ->
                let d = rng.UnitVector()
                point + Vec3(d.X, d.Y * 0.35, d.Z) * rng.Range(110.0, 220.0)
            | None -> player.Position + direction * rng.Range(320.0, 440.0)
        placed <- isFreeSpace world.Asteroids position.X position.Y position.Z 30.0
        attempts <- attempts + 1

    let enemy = world.Enemies.[index]
    let role = (encounterRoles scene).[index]
    EnemyProfiles.configureForFaction enemy role (if scene.Trading then (currentSector scene).DangerLevel - 1 else scene.Wave - 1) (not (pirateEncounter scene))
    scene.Brains.[index].Role <- role
    Ship.reset enemy position (Quat.lookRotation (player.Position - position) Vec3.unitY)
    AI.reset scene.Brains.[index] enemy player.Position

/// Schließt einen laufenden Einsatz der Sektorlage ab: Prämie, Dank und Meldung.
/// false, wenn kein Einsatz lief (dann war es die Einflugpatrouille).
let private finishSectorOp (scene: Scene) =
    match SectorOps.complete sectorOps scene.Sector with
    | Some op ->
        if op.Reward > 0 then Economy.earn scene.Wallet op.Reward false
        if op.Kind <> OpKind.Flotsam then
            let ship = scene.World.Player
            let drop = ship.Position + Quat.rotateVec3 ship.Rotation (Vec3(0.0, 0.0, -28.0))
            for kind, count in op.Loot do Salvage.spawn scene.Pickups drop kind count
        let title, thanks =
            match op.Kind with
            | OpKind.Lifeboat -> "KAPSEL STABILISIERT", "Notsauerstoff gekoppelt. Die Sanitätsfähre hat die Position."
            | OpKind.Distress -> "BESATZUNG GERETTET", "Die Crew schießt dir Reicherz herüber."
            | OpKind.Bounty -> "KOPFGELD KASSIERT", "Nav-Daten aus dem Bordrechner des Anführers."
            | OpKind.Flotsam -> "TREIBGUT GESICHERT", "Container einsammeln, bevor sie abtreiben."
        Hud.notify scene.Hud title ((if op.Reward > 0 then "+" + string op.Reward + " CR · " else "") + thanks) 5.0
        Sound.sectorClear scene.Sound
        scene.SaveDirty <- true
        true
    | None -> false

/// Sektorlage im ruhigen Handelsflug: Lagebild beim Betreten, neue Einsätze, Auslösung vor Ort.
let private updateSectorOps (scene: Scene) dt =
    let sector = currentSector scene
    let ship = scene.World.Player
    match SectorOps.tick sectorOps scene.Sector sector.DangerLevel ship.Position dt with
    | OpSignal.Quiet -> ()
    | OpSignal.Arrived label -> Hud.notify scene.Hud ("LAGEBILD · " + sector.Name) label 4.5
    | OpSignal.Offered op ->
        scene.SaveDirty <- true
        Hud.notify scene.Hud op.Title (op.Detail + " · " + string (int (Vec3.distance op.Position ship.Position)) + " m") 6.0
        Sound.scannerPing scene.Sound
    | OpSignal.Engaged op ->
        if op.Kind = OpKind.Flotsam then
            for kind, count in op.Loot do Salvage.spawn scene.Pickups op.Position kind count
        if op.Roster.Length = 0 then finishSectorOp scene |> ignore
        else
            scene.SaveDirty <- true
            scene.Patrol <- op.Roster
            scene.Spawned <- min 2 op.Roster.Length
            for i in 0 .. scene.Spawned - 1 do spawnEnemy scene i
            scene.EnemiesAlive <- scene.Spawned
            scene.SpawnTimer <- 8.0
            scene.Phase <- States.fighting
            let hint =
                match op.Kind with
                | OpKind.Lifeboat -> op.Detail
                | OpKind.Distress -> "Die Besatzung liegt unter Beschuss · 100 CR je Abschuss · X bremst."
                | OpKind.Bounty -> "Der Anführer hat dich erfasst · Prämie, wenn sein Verband fällt."
                | OpKind.Flotsam -> "Plünderer im Anflug · Container einsammeln und verteidigen."
            if sectorOps.Inbound then
                Hud.notify scene.Hud "ABFANGROTTE · PIRATEN" "Die Rotte verlässt ihre Position und kommt auf dich zu. Hafenanflug oder Gefecht." 5.0
            else Hud.notify scene.Hud op.Title hint 4.5
            Sound.pirateAmbush scene.Sound

/// Lokale Einsätze und Außenhinterhalte teilen sich denselben Gefechtszustand.
let private updateTradeEncounters (scene: Scene) dt =
    let sector, pos = scene.Sector, scene.World.Player.Position
    if OuterRoutes.triggers sector scene.World.Time pos scene.OuterFlight then
        SectorOps.reset sectorOps
        scene.OuterFlight <- { scene.OuterFlight with Sprung = scene.OuterFlight.Sprung ||| (1 <<< sector); Engaged = true }
        scene.Patrol <- OuterRoutes.defenders sector
        scene.Spawned <- scene.Patrol.Length
        for i in 0 .. scene.Spawned - 1 do spawnEnemy scene i
        scene.EnemiesAlive <- scene.Spawned
        scene.Phase <- States.fighting
        scene.SpawnTimer <- 0.
        scene.SaveDirty <- true
        let title =
            match sector with
            | 5 -> "REGISTERPATROUILLE · Kennung erfasst"
            | 7 -> "HINTERHALT · Triebwerke im Konvoi"
            | _ -> "HINTERHALT · Falsches Zollfeuer"
        Hud.notify scene.Hud title "Die Rotte sichert den Fundort. Über einen Kilometer Abstand gewinnen oder den Kontakt ausfechten." 5.
        Sound.pirateAmbush scene.Sound
    elif Vec3.distance pos (currentSector scene).Outpost.Position < Universe.reach sector then updateSectorOps scene dt

/// Neue Abschnitte haben feste gemischte Verbände und zeitversetzte Verstärkung.
let private startWave (scene: Scene) =
    scene.SaveDirty <- true
    scene.Wave <- scene.Wave + 1
    clearDockingArea scene
    applySectorAtmosphere scene
    let stage = Mission.stage scene.Wave
    scene.Spawned <- min 3 stage.Enemies.Length
    scene.SpawnTimer <- 5.0
    for i in 0 .. scene.Spawned - 1 do
        spawnEnemy scene i
    scene.EnemiesAlive <- scene.Spawned
    scene.Phase <- States.fighting
    scene.Hud.Objective <- stage.Objective
    scene.Hud.StageName <- stage.Name
    if stage.Enemies.[0] = EnemyRole.Commander then
        scene.SovereignWarningArmed <- true
        Sound.capitalHornAt scene.Sound scene.World.Enemies.[0].Position
        Sound.capitalComm scene.Sound 2
    else Sound.waveStart scene.Sound
    Hud.notify scene.Hud ("SEKTOR " + string scene.Wave + " / 6") stage.Hint 5.0

let private finishGame (scene: Scene) (won: bool) =
    Shop.hide scene.Shop
    let isBest = scene.Score > scene.Best
    if isBest then
        scene.Best <- scene.Score
        saveBest scene.Best
        Hud.setBest scene.Hud scene.Best
    scene.Hud.ResultVictory <- won
    Hud.setResult scene.Hud scene.Score scene.Wave scene.Kills scene.Best isBest
    if scene.Trading then
        scene.Hud.ResultDetailText <- string scene.Trips + " Reisen · " + string (int scene.TradeProfit) + " CR Handelsergebnis · " + string scene.Kills + " Abschüsse"
    if won then Sound.waveCleared scene.Sound else Sound.gameOver scene.Sound
    setState scene (if won then States.victory else States.gameOver)

/// Der Sektor ist erst ohne lebende UND ohne ausstehende Gegner abgeschlossen.
let private completeWave (scene: Scene) =
    scene.SaveDirty <- true
    let bonus = 250 * scene.Wave
    scene.Score <- scene.Score + bonus
    scene.World.Lasers.Count <- 0
    scene.Hud.BannerTime <- 0.0
    scene.Hud.Combo <- 1
    scene.Hud.ComboTimer <- 0.0
    scene.Accumulator <- 0.0
    if scene.Wave = Mission.stages.Length then
        scene.Score <- scene.Score + 2000
        finishGame scene true
    else
        Sound.waveCleared scene.Sound
        scene.World.Player.Hull <- min scene.World.Player.MaxHull (scene.World.Player.Hull + 25.0)
        scene.World.Player.Shield <- scene.World.Player.MaxShield
        scene.Phase <- States.salvaging
        scene.Hud.Objective <- "Erz bergen, Station anfliegen und Fracht verkaufen."
        Hud.notify scene.Hud "SEKTOR GESICHERT" "Freie Bergung · Stationsmarker folgen · Im Andockradius [B] drücken. +25 Hülle." 5.0

let private tradeTerms (scene: Scene) =
    { SignalLevel = PilotSkills.level scene.Pilot 0; FixerLevel = PilotSkills.level scene.Pilot 1 }

let private canTrain (scene: Scene) =
    scene.Trading && scene.Sector = 0 && scene.Phase = Salvaging && scene.Sortie.Role = 0

let private fitBattery (scene: Scene) =
    scene.DaaTurrets <- ShipCatalog.turretMounts scene.Fleet.Active |> Array.map (fun _ -> Turret.create ())

let private resetTurrets (scene: Scene) =
    Turret.reset scene.Turret
    fitBattery scene

let private clearScreen (scene: Scene) =
    scene.OuterFlight <- { scene.OuterFlight with Engaged = false }
    for enemy in scene.World.Enemies do enemy.Alive <- false
    scene.World.Lasers.Count <- 0
    scene.Patrol <- Array.empty
    scene.Spawned <- 0
    scene.EnemiesAlive <- 0
    scene.Phase <- States.salvaging
    scene.Hud.Target <- -1
    resetTurrets scene

let private endSchool (scene: Scene) =
    if FlightSchool.onRange scene.School.Step then
        clearScreen scene
        scene.Hud.ManualLock <- false
    scene.School.Step <- FlightSchool.Off
    scene.SaveDirty <- true
    Hud.showSchool FlightSchool.Off

let private refreshShop (scene: Scene) =
    let training = document.getElementById "school-replay"
    if canTrain scene then training.removeAttribute "hidden" else training.setAttribute ("hidden","")
    (document.getElementById "open-star-map").hidden <- not scene.Trading
    SkillUi.refresh scene.Skills scene.Pilot
    ResearchUi.refresh scene.ResearchUi scene.Research (currentSector scene).Id scene.Pilot.Relics scene.Wallet scene.Cargo scene.Trading
    DockContact.refreshArchive scene.Contact scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
    let terms = tradeTerms scene
    Shop.refresh scene.Shop terms scene.Wallet scene.Upgrades scene.Cargo scene.Markets.[sectorIndex scene] (currentSector scene).Outpost (canAdvance scene) scene.Fleet
    Shop.refreshRepair scene.Shop terms scene.Wallet scene.Cargo scene.World.Player (currentSector scene).Outpost
    let trained = PilotSkills.level scene.Pilot 2 >= 1
    ShipyardUi.refreshEquipment scene.Fleet scene.Upgrades trained
    ShipyardUi.refresh scene.Shop.Shipyard scene.Fleet scene.Cargo scene.Wallet.Credits (currentSector scene).Outpost.HasUpgrades scene.Trading scene.Upgrades.[0] trained
    FreightUi.refresh scene.Shop.FreightDesk scene.Cargo (sectorIndex scene) scene.Trading terms scene.Blockade.EscortPort scene.Wallet.Credits
    (document.getElementById "route-hint").hidden <- scene.Trading && scene.Cargo.Freight.IsSome
    let origin = sectorIndex scene
    let nextPort = StarMap.nextPort origin scene.CourseTarget scene.CourseVia
    Shop.refreshRoutes scene.Shop terms scene.Wallet scene.Cargo scene.Markets origin scene.Trading scene.TradeProfit scene.Blockade nextPort
    BlockadeUi.refresh scene.Yard scene.Blockade scene.Trading origin scene.Wallet scene.Cargo scene.Markets

let private openStarMap (scene: Scene) =
    if scene.Trading && scene.World.Player.Alive && not scene.Saves.Visible && not (StarMap.visible ())
       && (scene.State = Playing || scene.State = Paused || scene.State = Refitting) then
        let docked = scene.State = Refitting
        if docked then DockContact.leave scene.Contact
        Sound.clearRadio scene.Sound
        scene.Input.UiMode <- true
        Input.reset scene.Input
        document.exitPointerLock()
        let setCourse target via =
            scene.CourseTarget <- target
            scene.CourseVia <- via
            scene.SaveDirty <- true
        let close () =
            scene.Input.UiMode <- docked
            Input.reset scene.Input
            scene.Input.FocusLost <- false
            if docked then
                refreshShop scene
                DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
        let watch = Attendance.watch scene.Watch.Seed scene.World.Time
        let pin id =
            scene.Poi <- { scene.Poi with Pinned = id }
            scene.SaveDirty <- true
        StarMap.show scene.Sector scene.Cargo scene.Markets (tradeTerms scene) scene.Blockade watch scene.CourseTarget scene.CourseVia setCourse scene.Poi pin close

let private applyPlayerStats (scene: Scene) =
    let ship = scene.World.Player
    Mission.applyLoadout ship scene.Upgrades scene.Pilot scene.Fleet
    let r = scene.Research
    ship.LaserDamage <- ship.LaserDamage * Research.laserMultiplier r
    ship.FireInterval <- ship.FireInterval * Research.fireIntervalMultiplier r
    ship.MaxShield <- ShipCatalog.shieldCapacity scene.Upgrades.[1] + Research.bonusShield r
    ship.MaxHull <- ShipCatalog.hullStrength scene.Upgrades.[2] + Research.bonusHull r
    let rTurn = Research.handlingMultiplier r
    ship.MaxPitchRate <- ship.MaxPitchRate * rTurn
    ship.MaxYawRate <- ship.MaxYawRate * rTurn
    ship.MaxRollRate <- ship.MaxRollRate * rTurn
    ship.CruiseSpeed <- ship.CruiseSpeed + Research.bonusCruise r

let private syncMissileRack (scene: Scene) =
    Missiles.configure scene.Missiles
        (scene.Fleet.Kit = ShipCatalog.MissilePod)
        (Economy.hasAddon scene.Wallet Economy.AddonMissileLoader)
    Missiles.applyResearch scene.Missiles
        (Research.has scene.Research Research.CapacitorCooling)
        (Research.has scene.Research Research.SwarmMissiles)

let private showDock (scene: Scene) arrived =
    let packets, fee = PortWork.deliver scene.PortPackets scene.Sector
    if scene.Trading && arrived && fee > 0 then
        scene.PortPackets <- packets
        Economy.earn scene.Wallet fee false
        scene.TradeProfit <- scene.TradeProfit + float fee
        scene.SaveDirty <- true
    syncMissileRack scene
    Missiles.reload scene.Missiles
    let graduated = scene.School.Step = FlightSchool.Dock
    if scene.School.Step <> FlightSchool.Off then endSchool scene
    let sector = currentSector scene
    scene.Input.UiMode <- true
    Shop.show scene.Shop sector.Outpost
    DockContact.dock scene.Contact sector.Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
    refreshShop scene
    let next = Universe.sectorByIndex scene.Wave
    let route = document.getElementById "route-hint"
    route.textContent <-
        if scene.Trading then
            if scene.Trips = 0 then "Helios kauft Kryo-Erz. Für einen Transport ohne Wareneinkauf wählst du unten an der Frachtbörse einen Auftrag."
            else "Vergleiche unter Routen & Kurse die Nachbarstationen. Der Warenwert berücksichtigt deren freie Lager; Geleitschutz geht extra vom Guthaben ab."
        elif canAdvance scene then
            "Nächster Halt: " + next.Outpost.Name + " · Kryo-Erz-Ankauf dort aktuell " + string (TradeSystem.pilotSellPrice (tradeTerms scene) scene.Markets.[scene.Wave] scene.Cargo CommodityId.CryoOre) + " CR. Fracht mitnehmen oder hier verkaufen."
        else "Blaue Kristalle laden 1 t, goldene 2 t Kryo-Erz. Erst beim Verkauf erhältst du Credits."
    scene.World.Player.Velocity <- Vec3.zero
    scene.World.Player.Controls.Throttle <- 0.0
    scene.Input.StickX <- 0.0
    scene.Input.StickY <- 0.0
    scene.Input.MouseFire <- false
    scene.Accumulator <- 0.0
    setState scene States.refitting
    if graduated then scene.Shop.Notice.textContent <- "Flugschule abgeschlossen. Kestrels Handelsmarkt und Frachtbörse stehen dir offen."
    if scene.Trading && arrived && fee > 0 then
        scene.Shop.Notice.textContent <- sprintf "%s quittiert · %d CR Kurierlohn." PortWork.sites.[scene.Sector].Packet fee
    if arrived then
        Sound.clearRadio scene.Sound
        match sector.Outpost.Kind with
        | OrbitalYard ->
            Sound.shipyardEnter scene.Sound
            Sound.capitalComm scene.Sound 1
        | FleetDock -> Sound.shipyardEnter scene.Sound
        | _ -> Sound.dockOpen scene.Sound

let private learnSkill (scene: Scene) branch rank =
    if PilotSkills.learn scene.Pilot branch rank then
        if branch = 1 && rank = 2 then scene.Cargo.Capacity <- scene.Cargo.Capacity + 8
        Mission.applyLoadout scene.World.Player scene.Upgrades scene.Pilot scene.Fleet
        scene.SaveDirty <- true
        Sound.uiConfirm scene.Sound
        refreshShop scene
        scene.Shop.Notice.textContent <- "Fähigkeit gelernt. Der Vorteil ist jetzt aktiv."

/// Notrufe der Wracks: Aufzeichnung in Reichweite, Meldung beim ersten Empfang und beim Sichern.
let private updateWreckVoices (scene: Scene) dt =
    let ship = scene.World.Player
    if scene.Trading && ship.Alive && scene.Sortie.Role = 0 then
        match WreckVoices.update (WreckFields.forSector scene.Sector) ship.Position dt with
        | Some (WreckVoices.Heard site) ->
            let call = WreckVoices.calls.[site.Stock.Id]
            Hud.notify scene.Hud ("NOTRUF · " + call.Ship) ("„" + call.Line + "“") 7.0
        | Some (WreckVoices.Secured site) ->
            let call = WreckVoices.calls.[site.Stock.Id]
            scene.SaveDirty <- true
            Hud.notify scene.Hud "STIMME GESICHERT" (call.Speaker + " steht jetzt im Archiv.") 4.0
        | None -> ()

let private tryRecoverWreck (scene: Scene) dt =
    let ship = scene.World.Player
    updateWreckVoices scene dt
    if not (scene.Trading && ship.Alive && scene.Sortie.Role = 0 && Input.wasPressed scene.Input GameAction.ScanRelic) then false
    else
        match WreckFields.nearest (WreckFields.forSector scene.Sector) ship.Position with
        | None -> false
        | Some site ->
            let stock = WreckFields.remaining scene.WreckSalvage site
            // Wer birgt, solange das Wrack noch sendet, kappt den Sender und nimmt dessen Block mit.
            let cut = WreckFields.hasLoot stock && WreckVoices.cutIfSending stock.Id
            let stock = if cut then { stock with Titanium = stock.Titanium + WreckVoices.CutBonus } else stock
            if cut then
                scene.WreckSalvage <- Map.add stock.Id stock scene.WreckSalvage
                scene.SaveDirty <- true
                Hud.notify scene.Hud "NOTRUF GEKAPPT" (sprintf "Senderblock als Schrott: +%d t Titan am Wrack." WreckVoices.CutBonus) 3.0
            let remaining, titanium, missiles =
                WreckFields.recover scene.Cargo (Missiles.ReserveCapacity - scene.Missiles.Reserve) stock
            if titanium > 0 || missiles > 0 then
                scene.WreckSalvage <- Map.add stock.Id remaining scene.WreckSalvage
                scene.Missiles.Reserve <- scene.Missiles.Reserve + missiles
                scene.Hud.MissileReserve <- scene.Missiles.Reserve
                scene.SaveDirty <- true
                let found =
                    [ if titanium > 0 then yield sprintf "+%d t Titanschrott" titanium
                      if missiles > 0 then yield sprintf "+%d Abfangraketen" missiles ]
                let detail = String.concat " · " found
                Hud.notify scene.Hud "BERGUNG ABGESCHLOSSEN" detail 3.4
                Sound.cargoPickup scene.Sound
            elif WreckFields.hasLoot stock then
                let detail =
                    if stock.Titanium > 0 && stock.Missiles > 0 then "Frachtraum und Raketenreserve voll."
                    elif stock.Titanium > 0 then "Frachtraum voll."
                    else "Raketenreserve voll."
                Hud.notify scene.Hud "BERGUNG" detail 2.5
            else Hud.notify scene.Hud "BERGUNG" "Dieses Wrack ist bereits leer." 2.5
            true

let private poiContact (scene: Scene) (site: SectorPoi.Site) contact =
    let record log =
        scene.Poi <- log
        scene.SaveDirty <- true
        clearArchiveScan scene
    match contact with
    | SectorPoi.OutOfRange -> false
    | SectorPoi.FirstReading log ->
        record log
        Sound.scannerPing scene.Sound
        Hud.notify scene.Hud site.Name "Westpeilung gespeichert. Zum türkisfarbenen Ostempfänger fliegen und mit G messen." 5.
        true
    | SectorPoi.Completed log ->
        record log
        Economy.earn scene.Wallet site.Fee false
        Sound.tradeConfirm scene.Sound
        Hud.notify scene.Hud site.Name (sprintf "+%d CR · %s" site.Fee site.Report) 6.
        true
    | SectorPoi.Advice hint ->
        clearArchiveScan scene
        Hud.notify scene.Hud site.Name hint 4.
        true

let private tryScanPoi (scene: Scene) =
    let ship = scene.World.Player
    scene.Trading && ship.Alive && scene.Sortie.Role = 0 && Input.wasPressed scene.Input GameAction.ScanRelic &&
    (SectorPoi.bySector.[scene.Sector] |> Array.exists (fun site ->
        SectorPoi.scan scene.Poi site ship.Position (Vec3.length ship.Velocity) scene.Cargo |> poiContact scene site))

let private updatePoiCrossing (scene: Scene) =
    let ship = scene.World.Player
    if scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
        for site in SectorPoi.bySector.[scene.Sector] do
            match SectorPoi.flight scene.Poi site ship.PrevPosition ship.Position ship.Radius with
            | SectorPoi.OutOfRange -> ()
            | contact -> poiContact scene site contact |> ignore

let private updateArchiveScan (scene: Scene) dt =
    let sector = sectorIndex scene
    let kind = (currentSector scene).Outpost.Kind
    let ship = scene.World.Player
    if not ship.Alive then
        if scene.ArchiveScan.IsSome then clearArchiveScan scene
    elif Input.wasPressed scene.Input GameAction.ScanRelic then
        let source = archivePosition scene sector
        let radius = RelicArchive.range scene.Pilot
        let echo = Recovery.scan scene.Pilot sector ship.Position source
        scene.ArchiveScan <- Some { Echo = echo; Elapsed = 0.0 }
        Sound.receiver scene.Sound -1.0
        Sound.scannerPing scene.Sound
        if echo <> NoEcho then scene.SaveDirty <- true
        let exploring = scene.Trading && scene.Sortie.Role = 0
        let log, fee =
            if exploring then OuterRoutes.survey sector ship.Position scene.OuterFlight
            else scene.OuterFlight, 0
        if fee > 0 then
            scene.OuterFlight <- log
            Economy.earn scene.Wallet fee false
            scene.SaveDirty <- true
            Sound.printerTick scene.Sound
            let s = OuterRoutes.sites.[sector]
            let credit = if (match echo with NewRecording _ -> true | _ -> false) then " · +1 Stack-Punkt" else ""
            let report =
                if sector = 7 then
                    let crate = ship.Position + Quat.forward ship.Rotation * 22.
                    Salvage.spawn scene.Pickups crate Salvage.PlasmaCoresKind 2
                    Salvage.spawn scene.Pickups crate Salvage.NavDataKind 1
                    "Frachtregister gesichert. Zwei Plasmakerne und ein Nav-Datensatz sind zur Bergung freigegeben."
                elif fee > s.Fee then OuterRoutes.chartReport
                else s.Report
            Hud.showRecovery s.Name (sprintf "Außenfund kartiert · +%d CR%s" fee credit) report 1.
        else
          match echo with
          | NoEcho when exploring ->
            let s = OuterRoutes.sites.[sector]
            scene.OuterFlight <- { scene.OuterFlight with Tracking = true }
            scene.SaveDirty <- true
            let _,hint = OuterRoutes.bearing sector ship.Position scene.OuterFlight
            let status = if scene.OuterFlight.Engaged then "Gefechtskontakt · Abstand gewinnen oder Rotte vertreiben"
                         elif OuterRoutes.has log.Finds sector then "Position im Fundarchiv"
                         else "Peilung im Cockpit · G für Nahaufnahme"
            Hud.showRecovery ("Außenband · " + s.Guide) status hint 0.25
          | NoEcho ->
            Hud.showRecovery "Kein Archivecho" (sprintf "Scanradius %d m" (int radius)) "Versuche es an einer anderen Stelle im Stationsanflug." 0.0
          | KnownRecording distance | NewRecording distance ->
            let status =
                match echo with
                | NewRecording _ ->
                    scene.SaveDirty <- true
                    Sound.printerTick scene.Sound
                    "+1 Stack-Punkt · Bericht am Dock"
                | _ -> "Bereits im Fundarchiv"
            let detail =
                if exploring && not (OuterRoutes.has log.Finds sector) then
                    scene.OuterFlight <- { scene.OuterFlight with Tracking = true }
                    OuterRoutes.sites.[sector].Approach
                else snd RelicArchive.entries.[sector]
            Hud.showRecovery (fst RelicArchive.entries.[sector]) (sprintf "Echo auf %d m · %s" (int (round distance)) status)
                detail (1.0 - distance / radius)
    else
        match scene.ArchiveScan with
        | Some scan ->
            scan.Elapsed <- scan.Elapsed + dt
            if scan.Elapsed >= Recovery.readoutDuration then clearArchiveScan scene
            elif kind = FrontierBazaar && scan.Echo <> NoEcho then Sound.receiver scene.Sound 1.0
        | None -> ()

let private openShop (scene: Scene) =
    let sector = currentSector scene
    match Universe.evaluateDocking sector.Outpost scene.World.Player.Position (dockBlocked scene) with
    | ReadyToDock _ when scene.World.Player.Alive ->
        scene.SaveDirty <- true
        showDock scene true
    | BlockedByCombat _ ->
        Sound.dockJam scene.Sound
        Hud.notify scene.Hud "DOCK GESPERRT" (if scene.Trading then "Piraten bedrohen die Station. Locke sie weg oder schalte sie aus." else "Sichere zuerst diesen Sektor. Abschüsse bringen je 100 CR.") 2.5
    | _ ->
        Sound.uiError scene.Sound
        Hud.notify scene.Hud "STATION ANFLIEGEN" (sector.Outpost.Name + " · Zum Andocken näher als " + string (int sector.Outpost.DockRadius) + " m heranfliegen.") 2.5

let private buyEquipment (scene: Scene) (item: int) =
    if (currentSector scene).Outpost.HasUpgrades && Economy.buyFor (tradeTerms scene) scene.Wallet scene.World.Player scene.Upgrades item then
        Mission.applyLoadout scene.World.Player scene.Upgrades scene.Pilot scene.Fleet
        scene.SaveDirty <- true
        scene.Shop.Notice.textContent <- if item = 0 then "Auto-Turret installiert. Er erfasst selbstständig Gegner in 280 m Reichweite." else "Verbesserung eingebaut. Hülle repariert und Schild geladen."
        Sound.tradeConfirm scene.Sound
        if item = 0 then Sound.autoTurretOnline scene.Sound
    else
        Sound.uiError scene.Sound
        scene.Shop.Notice.textContent <- "Nicht genug Credits oder bereits vollständig ausgebaut."
    refreshShop scene

let private repairHull (scene: Scene) (action: int) =
    let outpost = (currentSector scene).Outpost
    let ok, message =
        if not outpost.HasRepair then false, "Diese Station bietet keine Hüllenreparatur an."
        elif action = 1 then
            if Economy.repairWithCredits (tradeTerms scene) scene.Wallet scene.World.Player then
                true, "Hülle vollständig instand gesetzt und Schild geladen."
            else false, "Reparatur nicht möglich oder nicht genug Credits."
        elif action = 2 then
            if Economy.repairWithScrap scene.Cargo scene.World.Player then
                true, "1 t Titanschrott verbaut: +35 Hülle wiederhergestellt und Schild geladen."
            else false, "Kein Schaden oder kein Titanschrott im Frachtraum."
        else false, ""
    if ok then
        scene.SaveDirty <- true
        Sound.refit scene.Sound
    else Sound.uiError scene.Sound
    if message <> "" then scene.Shop.Notice.textContent <- message
    refreshShop scene

let private trade (scene: Scene) (action: int) =
    let market = scene.Markets.[sectorIndex scene]
    let terms = tradeTerms scene
    let before = TradeSystem.copyCargo scene.Cargo
    let result =
        if action < 6 then TradeSystem.buyGood market scene.Cargo scene.Wallet.Credits (enum<CommodityId> action) 1
        elif action < 12 then TradeSystem.sellGoodFor terms market scene.Cargo (enum<CommodityId> (action-6)) 1
        elif action = 12 then TradeSystem.sellAllFor terms market scene.Cargo
        elif action = 13 then
            if (currentSector scene).Outpost.HasUpgrades then TradeSystem.upgradeHullCargo terms ShipCatalog.hulls.[scene.Fleet.Active].Hold scene.Cargo scene.Wallet.Credits
            else { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Diese Station bietet keinen Ausbau an." }
        elif action < 20 then TradeSystem.buyGood market scene.Cargo scene.Wallet.Credits (enum<CommodityId> (action-14)) 5
        elif action < 26 then TradeSystem.sellGoodFor terms market scene.Cargo (enum<CommodityId> (action-20)) 5
        else { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Unbekannte Handelsaktion." }
    if result.Ok then
        scene.SaveDirty <- true
        if result.CreditsDelta > 0 then
            Economy.earn scene.Wallet result.CreditsDelta true
            let profit = TradeSystem.saleProfit result.CreditsDelta before scene.Cargo
            let researchPct = Research.marginBonusPercent scene.Research
            let researchBonus = if profit > 0.0 && researchPct > 0 then int (profit * float researchPct / 100.0) else 0
            if researchBonus > 0 then Economy.earn scene.Wallet researchBonus true
            scene.TradeProfit <- scene.TradeProfit + profit + float researchBonus
            if profit > 0.0 then Sound.tradeProfit scene.Sound
        else scene.Wallet.Credits <- scene.Wallet.Credits + result.CreditsDelta
        Sound.tradeConfirm scene.Sound
    else Sound.uiError scene.Sound
    scene.Shop.Notice.textContent <- result.Message
    refreshShop scene

let private handleResearch (scene: Scene) request =
    if scene.Trading && scene.State = Refitting then
        let sectorId = (currentSector scene).Id
        let outcome =
            match request with
            | InstallLab -> Research.installLab scene.Research sectorId scene.Wallet scene.Cargo
            | UnlockTech id -> Research.unlock scene.Research sectorId scene.Pilot.Relics scene.Wallet scene.Cargo scene.Fleet id
        match outcome with
        | Ok msg ->
            applyPlayerStats scene
            syncMissileRack scene
            match request with
            | UnlockTech id when id = Research.ResonanceCoils ->
                scene.World.Player.Shield <- min scene.World.Player.MaxShield (scene.World.Player.Shield + 20.0)
            | UnlockTech id when id = Research.CompositeArmour ->
                scene.World.Player.Hull <- min scene.World.Player.MaxHull (scene.World.Player.Hull + 30.0)
            | UnlockTech id when id = Research.SwarmMissiles ->
                Missiles.reload scene.Missiles
            | _ -> ()
            scene.SaveDirty <- true
            scene.Shop.Notice.textContent <- msg
            Sound.refit scene.Sound
        | Error msg ->
            scene.Shop.Notice.textContent <- msg
            Sound.uiError scene.Sound
        refreshShop scene

let private buyAddon (scene: Scene) (id: int) =
    if (currentSector scene).Outpost.HasUpgrades && Economy.buyAddonFor (tradeTerms scene) scene.Wallet id then
        syncMissileRack scene
        if id = Economy.AddonMissileLoader then Missiles.reload scene.Missiles
        scene.SaveDirty <- true
        scene.Shop.Notice.textContent <- Economy.addons.[id].Name + " installiert: " + Economy.addons.[id].Effect
        Sound.tradeConfirm scene.Sound
    else
        Sound.uiError scene.Sound
        scene.Shop.Notice.textContent <- "Addon bereits installiert, nicht genug Credits oder kein Ausrüstungshafen."
    refreshShop scene

let private snapPlayerCamera (scene: Scene) position rotation =
    Camera.framePlayer scene.Camera scene.World.Player
    Camera.snap scene.Camera position rotation

let private refitShip (scene: Scene) order =
    let available = match order with Hull _ -> true | Kit _ -> scene.Trading
    if available && scene.State = Refitting then
        match ShipCatalog.equip scene.Fleet scene.Cargo scene.Wallet.Credits (currentSector scene).Outpost.HasUpgrades order with
        | Error message ->
            scene.Shop.Notice.textContent <- message
            Sound.uiError scene.Sound
        | Ok cost ->
            scene.Wallet.Credits <- scene.Wallet.Credits - cost
            applyPlayerStats scene
            match order with
            | Hull _ ->
                resetTurrets scene
                snapPlayerCamera scene scene.World.Player.Position scene.World.Player.Rotation
            | Kit _ -> ()
            syncMissileRack scene
            if scene.Fleet.Kit = ShipCatalog.MissilePod then Missiles.reload scene.Missiles
            let hull = ShipCatalog.hulls.[scene.Fleet.Active]
            let kit = ShipCatalog.kits.[scene.Fleet.Kit]
            scene.Shop.Notice.textContent <- sprintf "%s flugbereit · %s · %d t Frachtraum." hull.Name kit.Name scene.Cargo.Capacity
            scene.SaveDirty <- true
            Sound.refit scene.Sound
        refreshShop scene

let private handleFreight (scene: Scene) action =
    if scene.Trading && scene.State = Refitting then
        match Freight.apply scene.Cargo scene.Sector action with
        | None -> Sound.uiError scene.Sound
        | Some payment ->
            scene.SaveDirty <- true
            scene.Shop.Notice.textContent <-
                match action with
                | AcceptLoad _ -> "Fracht verladen. Die Lieferroute ist unter Routen & Kurse markiert."
                | ReturnLoad -> "Die Station hat die versiegelte Ladung zurückgenommen."
                | DeliverLoad ->
                    Economy.earn scene.Wallet payment false
                    scene.TradeProfit <- scene.TradeProfit + float payment
                    sprintf "Lieferung quittiert. %d CR Honorar gutgeschrieben." payment
            Sound.tradeConfirm scene.Sound
            refreshShop scene

let private departShop (scene: Scene) =
    DockContact.leave scene.Contact
    Sound.clearRadio scene.Sound
    Sound.undock scene.Sound
    scene.SaveDirty <- true
    scene.Input.UiMode <- false
    Shop.hide scene.Shop
    scene.Input.StickX <- 0.0
    scene.Input.StickY <- 0.0
    scene.Hud.Target <- -1
    scene.Hud.ManualLock <- false
    Hud.notify scene.Hud "ABGEDOCKT" "Schub mit ↑ erhöhen · Weiter bergen oder zum Stationsmarkt zurückkehren." 3.0
    setState scene States.playing

let private advanceSector (scene: Scene) =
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

let private beginSchool scene =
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

let private launchTrainingDrone (scene: Scene) =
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

let private advanceSchool (scene: Scene) =
    let ship = scene.World.Player
    let next = FlightSchool.helmStep scene.School.Step ship.Controls.Throttle ship.Controls.Brake (Vec3.length ship.Velocity)
    if next <> scene.School.Step then
        scene.School.Step <- next
        if next = FlightSchool.FirstTarget then launchTrainingDrone scene
        scene.SaveDirty <- true
        Hud.showSchool next
        if next = FlightSchool.Dock then Sound.tradeConfirm scene.Sound
        else Sound.uiConfirm scene.Sound

let private configureBomber (ship: Ship) =
    Ship.configureHull ship false false
    ship.BoostSpeed <- Ship.cutterBoost
    ship.BrakeAssist <- 1.0
    ship.ShieldRechargeDelay <- Combat.ShieldRegenDelay
    ship.CruiseSpeed <- 46.0
    ship.MaxYawRate <- 0.87
    ship.MaxPitchRate <- 0.94
    ship.LaserDamage <- 11.0
    ship.MaxHull <- 100.0
    ship.MaxShield <- 100.0

let private launchSortie (scene: Scene) role =
    SectorOps.reset sectorOps
    let ship = scene.World.Player
    let flight = scene.Sortie
    CapitalFlight.beginSortie flight role ship.Hull ship.Shield
    Beam.reset scene.World.CruiserBeam
    departShop scene
    clearScreen scene
    if role = CapitalFlight.Bomber then configureBomber ship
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

let private recoverSortie (scene: Scene) message =
    let ship, flight = scene.World.Player, scene.Sortie
    let hull, shield =
        if flight.Role = CapitalFlight.Bomber then flight.ParkedHull, flight.ParkedShield
        else max 1.0 ship.Hull, ship.Shield
    CapitalFlight.standDown flight
    Beam.reset scene.World.CruiserBeam
    clearScreen scene
    ship.MaxHull <- ShipCatalog.hullStrength scene.Upgrades.[2]
    ship.MaxShield <- ShipCatalog.shieldCapacity scene.Upgrades.[1]
    Mission.applyLoadout ship scene.Upgrades scene.Pilot scene.Fleet
    ship.Hull <- hull
    ship.Shield <- shield
    arrive scene 72.0
    scene.DeathTimer <- 0.0
    showDock scene true
    scene.Shop.Notice.textContent <- message
    scene.SaveDirty <- true

let private yardAction (scene: Scene) action =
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

let private updateSortie (scene: Scene) dt =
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
            CombatLights.explosion scene.CombatLights world.Time (Vec3(p.X, p.Y, p.Z + 14.0 * CapitalFlight.hullScale)) (10.0 * CapitalFlight.hullScale)
            let distance = Vec3.distance ship.Position p
            scene.SaveDirty <- true
            if f.Hits = 2 && Blockade.lift scene.Blockade scene.Markets then
                Sound.capitalExplosionAt scene.Sound p
                // Grossexplosion ueber die ganze Rumpflaenge (Bug +X), in Stufen ueber rund 4 s
                let hs = CapitalFlight.hullScale
                Effects.cruiserBreakup world p Vec3.unitX (-78.0 * hs) (94.0 * hs) (17.0 * hs)
                CombatLights.blast scene.CombatLights world.Time (p + Vec3.unitX * (8.0 * hs)) Vec3.unitX (86.0 * hs) (25.5 * hs) CombatVfx.TierCruiser
                world.Customs <- None
                Beam.reset world.CruiserBeam
                clearScreen scene
                f.Landing <- 0.0
                Hud.notify scene.Hud "HELIOS · DURCHFLUG FREI" "»Frachter Sechs an Hafenmeister. Wir kommen rein.«  B bringt dich zum Dock." 6.0
            else Sound.torpedoImpact scene.Sound

let private completeTravel (scene: Scene) terms (plan: TravelPlan) exitGate =
    scene.OuterFlight <- OuterRoutes.depart scene.OuterFlight
    scene.OuterCallHeard <- false
    SectorOps.reset sectorOps
    scene.PortLinkTime <- 0.0
    Blockade.onTravel scene.Blockade scene.Markets scene.Sector plan.Destination |> ignore
    let heliosBlockaded = scene.Blockade.Started && not scene.Blockade.Lifted
    TradeSystem.driftMarkets scene.Markets heliosBlockaded
    Missiles.reload scene.Missiles
    let effectiveFee = int (System.Math.Round(float plan.Fee * Research.escortFeeScale scene.Research))
    scene.Wallet.Credits <- scene.Wallet.Credits - effectiveFee
    scene.TradeProfit <- scene.TradeProfit - float effectiveFee
    scene.Sector <- plan.Destination
    if scene.CourseTarget = Some (currentSector scene).Id then scene.CourseTarget <- None
    if not (StarMap.validStop scene.Sector scene.CourseTarget scene.CourseVia) then scene.CourseVia <- None
    scene.Trips <- scene.Trips + 1
    if scene.Trips % 2 = 0 then
        let rng = scene.World.Rng
        let targetSector = int (rng.NextFloat() * float scene.Markets.Length) % scene.Markets.Length
        let goodIndex = int (rng.NextFloat() * float TradeSystem.commodities.Length) % TradeSystem.commodities.Length
        let shortage = rng.NextFloat() < 0.55
        match TradeSystem.triggerMarketEvent scene.Markets heliosBlockaded targetSector goodIndex shortage with
        | Some (title, detail) -> Hud.notify scene.Hud title detail 5.5
        | None -> ()
    clearScreen scene
    scene.Patrol <- plan.Patrol
    scene.World.Particles.Count <- 0
    GpuParticles.clear scene.GpuParticles
    scene.World.Events.Clear()
    scene.Pickups.Clear()
    seedTradeBelt scene
    match exitGate with
    | None ->
        departShop scene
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
    if scene.Sector = Blockade.kepler then Sound.capitalComm scene.Sound 0
    elif scene.World.Customs.IsSome then
        Sound.capitalHornAt scene.Sound CapitalFlight.position
    scene.Phase <- if plan.Patrol.Length = 0 then States.salvaging else States.intermission
    scene.PhaseTimer <- TradeRoutes.patrolDelay terms
    let message =
        if plan.Patrol.Length > 0 then sprintf "Piraten in %d Sekunden. Zur Station durchbrechen oder kämpfen." (int scene.PhaseTimer)
        elif exitGate.IsSome then "Sprung abgeschlossen · Station anfliegen · [X] stoppt · [B] andocken"
        else "Gesicherte Überfahrt · Station anfliegen · [X] stoppt · [B] andocken"
    Hud.notify scene.Hud (currentSector scene).Name message 5.0

let private travel (scene: Scene) action =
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
let private startGame (scene: Scene) (trading: bool) fleet =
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
    scene.Poi <- SectorPoi.empty
    scene.OuterCallHeard <- false
    scene.Watch <- Attendance.create (System.Random().Next(1,1000001))
    scene.PortLinkTime <- 0.0
    SectorOps.reset sectorOps
    WreckVoices.restore 0
    scene.Missiles.Reserve <- 0
    Missiles.reload scene.Missiles
    scene.TradeProfit <- 0.0
    scene.Trips <- 0
    scene.Patrol <- Array.empty
    scene.Wallet.Credits <- ShipCatalog.startingCredits trading hull
    TradeSystem.resetCargo scene.Cargo hull.Hold
    for i in 0 .. scene.Markets.Length - 1 do
        scene.Markets.[i] <- TradeSystem.createMarket Universe.sectors.[i]
    if trading then Blockade.beginRun scene.Blockade scene.Markets |> ignore
    resetTurrets scene
    scene.Pickups.Clear()
    Shop.hide scene.Shop
    Array.fill scene.Upgrades 0 scene.Upgrades.Length 0
    scene.Input.UiMode <- false
    World.reset world (if trading then 0 else InitialAsteroids)
    scene.Defense <- FleetDefense.create None
    if trading then seedTradeBelt scene
    GpuParticles.clear scene.GpuParticles
    Mission.applyLoadout world.Player scene.Upgrades world.Pilot scene.Fleet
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
    scene.Hud.DamageFlash <- 0.0
    scene.Hud.Target <- -1
    scene.Hud.ManualLock <- false
    scene.Hud.Combo <- 1
    scene.Hud.ComboTimer <- 0.0
    scene.Hud.ResultVictory <- false
    scene.Hud.RewardTime <- 0.0
    scene.Hud.StageName <- (Mission.stage 1).Name
    scene.Hud.Objective <- (Mission.stage 1).Objective
    if trading then beginSchool scene
    else Hud.notify scene.Hud "OPERATION MORGENLICHT" "Kampfmission · Erster Gegneranflug in 12 Sekunden · X stoppt dein Schiff." 6.0
    setState scene States.playing

/// Spielende: Bestwert aktualisieren und Ergebnis fuer den Bildschirm hinterlegen.
let private endGame (scene: Scene) =
    finishGame scene false

// Anzeige-Einstellungen gehoeren zum Geraet, nicht zum Spielstand.
[<Literal>]
let private ZoomKey = "space2601.camera-zoom"

[<Emit("(() => { try { const v = parseFloat(localStorage.getItem($0)); return Number.isFinite(v) ? v : $1; } catch { return $1; } })()")>]
let private loadSetting (key: string) (fallback: float) : float = jsNative

[<Emit("(() => { try { localStorage.setItem($0, String($1)); } catch { } })()")>]
let private saveSetting (key: string) (value: float) : unit = jsNative

/// Ein voller Boost-Vorrat reicht fuer so viele Sekunden Dauerboost.
[<Literal>]
let private BoostDuration = 8.0

/// Sekunden, bis sich ein leerer Vorrat vollstaendig erholt hat.
[<Literal>]
let private BoostRecovery = 6.0

/// Uebertraegt die Eingabe in die Steuerbefehle des Spielerschiffs.
let private applyPlayerInput (scene: Scene) (input: InputState) (ship: Ship) (dt: float) =
    let c = ship.Controls
    let struct (pitch, yaw, roll) = Input.flightAxes input (Camera.steeringGain scene.Camera) dt
    c.Pitch <- pitch
    c.Yaw <- yaw
    c.Roll <- roll
    c.Throttle <- Flight.adjustThrottle c.Throttle (Input.throttleChange input) dt
    c.Brake <- Input.isDown input GameAction.Brake

    // Boost zehrt vom Vorrat. Ein leergeflogener Vorrat sperrt, bis 30 % zurueck sind,
    // damit der Antrieb an der Grenze nicht im Takt der Erholung stottert.
    if scene.BoostLocked && scene.BoostReserve >= 0.3 then
        scene.BoostLocked <- false

    let boosting = Input.isDown input GameAction.Boost && not c.Brake && not scene.BoostLocked

    if boosting then
        scene.BoostRest <- 0.0
        scene.BoostReserve <- scene.BoostReserve - dt / BoostDuration

        if scene.BoostReserve <= 0.0 then
            scene.BoostReserve <- 0.0
            scene.BoostLocked <- true
    else
        scene.BoostRest <- scene.BoostRest + dt

        if scene.BoostRest > 0.8 then
            scene.BoostReserve <- System.Math.Min(1.0, scene.BoostReserve + dt / BoostRecovery)

    c.Boost <- boosting
    c.Fire <- Input.fire input

/// Wertet die Ereignisse der Simulation aus: Punkte, Treffer-Feedback, Sound, Spielende.
let private processEvents (scene: Scene) =
    let events = scene.World.Events
    let player = scene.World.Player

    let playing =
        match scene.State with
        | Playing -> true
        | _ -> false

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
            Sound.explosionAt scene.Sound 1.2 position
            if scene.School.Step = FlightSchool.MovingTarget then launchTrainingDrone scene
            else clearScreen scene
            Hud.showSchool scene.School.Step
            scene.SaveDirty <- true
        | ShipDestroyed(victim, position, _) when scene.Training.IsSome ->
            Sound.explosionAt scene.Sound 1.5 position
            if victim = Team.Enemy then Hud.confirmKill scene.Hud
        | ShipDestroyed(victim, position, slot) ->
            let distance = Vec3.distance position player.Position

            if playing then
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
                    scene.Hud.RewardText <- "+100 CR" + (if salvageHint <> "" then salvageHint else " · ABSCHUSS")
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
                scene.Shake <- scene.Shake + CombatVfx.shake radius distance
            elif playing then
                scene.DeathTimer <- DeathDelay
                scene.Shake <- scene.Shake + 1.5
        | ShipHit(victim, damage, shieldAbsorbed) ->
            if playing then
                Sound.hit scene.Sound shieldAbsorbed (victim = Team.Player)
                if victim = Team.Enemy && player.Alive then
                    if Research.has scene.Research Research.ShieldSiphon then
                        player.Shield <- System.Math.Min(player.MaxShield, player.Shield + 3.0)
                    if scene.Fleet.Kit = ShipCatalog.CryoDisruptor && scene.Hud.Target >= 0 && scene.World.Enemies.[scene.Hud.Target].Alive then
                        let targetEnemy = scene.World.Enemies.[scene.Hud.Target]
                        targetEnemy.Velocity <- targetEnemy.Velocity * 0.72
                        targetEnemy.ShieldDelay <- System.Math.Max(targetEnemy.ShieldDelay, 3.5)
                if victim = Team.Player && not shieldAbsorbed && player.Alive && player.Hull <= 0.25 * player.MaxHull then
                    Sound.lowHullWarn scene.Sound
                    Sound.hullCritical scene.Sound

            if victim = Team.Player then
                Hud.damage scene.Hud damage
                // Jeder Treffer ist spuerbar, Schildtreffer etwas weicher als Huellentreffer.
                scene.Shake <- scene.Shake + (if shieldAbsorbed then 0.25 + damage * 0.03 else 0.4 + damage * 0.045)
            elif victim = Team.Enemy then Hud.confirmHit scene.Hud shieldAbsorbed
        | PlayerHitFrom direction ->
            if playing then Hud.damageFrom scene.Hud direction
        | EnemyShieldLost _ -> () // Vom Jägertraining schon im Physikschritt verarbeitet.
        | LaserFired(team, position, slot) ->
            if playing then
                if slot >= 0 && scene.Brains.[slot].Role = EnemyRole.Commander then Sound.macroCannonAt scene.Sound position
                else
                    let role = if slot >= 0 then int scene.Brains.[slot].Role else -1
                    Sound.laserAt scene.Sound (team <> Team.Enemy) position (player.Overdrive > 0.0) scene.Upgrades.[0] scene.Fleet.Kit role
        | TurretFired position ->
            if playing then Sound.turretFireAt scene.Sound position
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

    events.Clear()

/// Zaehlt die lebenden Gegner und schreibt das Wave-System fort.
let private updateWaves (scene: Scene) (dt: float) =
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
            | Fighting when scene.Trading && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off &&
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
                        scene.SaveDirty <- true
                        scene.Phase <- States.salvaging
                        if scene.Sortie.Role <> 0 then
                            scene.Hud.RewardText <- if scene.Sortie.Role = CapitalFlight.Escort then "Kepler Zwei · »Danke. Wir haben freie Sicht.«" else "Abfangjäger ausgeschaltet"
                            scene.Hud.RewardTime <- 3.0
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

    if scene.Trading then
        hud.StageName <- (currentSector scene).Name
        hud.StageProgress <- if scene.Sortie.Role <> 0 then float scene.Sortie.Hits / 2.0 else max 0.0 (min 1.0 (scene.TradeProfit / 1000.0))
        hud.Objective <-
            if scene.Sortie.Role <> 0 && scene.Blockade.Lifted then "Frachter Sechs hat Freigabe. B bringt dich nach Helios zurück."
            elif scene.Sortie.Role = CapitalFlight.Bomber then "Kreuzer im Visier halten · J Torpedo bei Zielton · B Rückzug"
            elif scene.Sortie.Role = CapitalFlight.Escort then "Kepler Zwei decken · Abfangjäger ausschalten · B Rückzug"
            elif scene.OuterFlight.Engaged then "Rotte am Fundort · Abwehr oder Rückzug auf 1,2 km Abstand"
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
                | None when scene.TradeProfit >= 1000.0 -> "Handelsziel erreicht! Neue Routen, größere Fracht oder bessere Ausrüstung?"
                | None when scene.Trips = 0 && TradeSystem.usedVolume scene.Cargo = 0 && PortWork.status scene.PortPackets scene.Sector = 0 -> "Seilwinde Vier zahlt 180 CR für die Schichtrollen. Weitere Frachtaufträge gibt es am Dock."
                | None when scene.OuterFlight.Tracking -> "Außenband aktiv · der Peilung folgen und die Quelle mit G untersuchen."
                | None -> "Handelsroute wählen oder mit G das Außenband nach unkartierten Signalen abhören."

let private closeSaves (scene: Scene) =
    let wasOpen = scene.Saves.Visible
    SaveUi.hide scene.Saves
    scene.Saves.Imported <- ""
    scene.Input.SaveDialogOpen <- false
    Input.reset scene.Input
    if wasOpen then
        setState scene scene.SaveReturnState
        Sound.uiClick scene.Sound
        if scene.State = Refitting then
            scene.Shop.Root.removeAttribute "hidden"
            DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
            (document.getElementById "depart" :?> HTMLButtonElement).focus()
    scene.Input.UiMode <- scene.State = Refitting || scene.State = Menu
    if wasOpen && scene.State = Menu then (document.getElementById "menu-saves").focus()

let private openSaves (scene: Scene) =
    if not scene.Saves.Visible then
        scene.SaveReturnState <- scene.State
        if scene.State = Playing then setState scene States.paused
        if scene.State = Refitting then
            DockContact.leave scene.Contact
            Sound.clearRadio scene.Sound
            Shop.hide scene.Shop
        scene.Input.SaveDialogOpen <- true
        scene.Input.UiMode <- true
        Input.reset scene.Input
        SaveUi.show scene.Saves
        Sound.uiClick scene.Sound
        scene.Saves.Status.textContent <- scene.Hud.SaveText
        refreshSaveSlots scene

let private loadFlight (scene: Scene) json =
    match GameSave.decode json with
    | Error error -> saveNotice scene true error
    | Ok data ->
        scene.SovereignWarningArmed <- false
        closeSaves scene
        scene.Skills.Request <- None
        scene.ResearchUi.Request <- None
        Research.reset scene.Research
        SectorOps.reset sectorOps
        Shop.hide scene.Shop
        scene.Input.UiMode <- false
        document.exitPointerLock()
        GameSave.restore data scene.World scene.Brains scene.Wallet scene.Cargo scene.Markets scene.Upgrades scene.Turret scene.Pickups
        AI.resync scene.World scene.Brains
        let run = data.Run
        scene.Defense <- FleetDefense.create run.Defense
        Missiles.reload scene.Missiles
        scene.Missiles.Reserve <- defaultArg run.SalvagedMissiles 0
        WreckVoices.restore (defaultArg run.WreckVoices 0)
        scene.PortPackets <- defaultArg run.PortPackets 0
        scene.OuterFlight <- defaultArg run.OuterFlight OuterRoutes.empty
        scene.Poi <- defaultArg run.Poi SectorPoi.empty
        scene.OuterCallHeard <- false
        scene.Watch <- defaultArg run.Watch (Attendance.create (1 + int (data.RandomState % 1000000.)))
        scene.PortLinkTime <- 0.0
        scene.WreckSalvage <-
            defaultArg run.WreckSalvage Array.empty |> Array.map (fun remaining -> remaining.Id,remaining) |> Map.ofArray
        scene.School <- defaultArg run.School (FlightSchool.create ())
        scene.Fleet <- defaultArg run.Fleet (ShipCatalog.create ())
        fitBattery scene
        GameSave.restoreBattery scene.DaaTurrets data
        match data.Research with
        | Some rs ->
            scene.Research.LabInstalled <- rs.LabInstalled
            scene.Research.Unlocked <- rs.Unlocked
        | None -> Research.reset scene.Research
        applyPlayerStats scene
        syncMissileRack scene
        scene.Shop.Shipyard.Request <- None
        scene.Shop.FreightDesk.Request <- None
        scene.Blockade <- defaultArg run.Blockade (Blockade.create ())
        scene.Sortie <- defaultArg run.Sortie (CapitalFlight.create ())
        if scene.Sortie.Role = CapitalFlight.Bomber then configureBomber scene.World.Player
        scene.Yard.Request <- None
        if run.Trading then Blockade.beginRun scene.Blockade scene.Markets |> ignore
        DockContact.restore scene.Contact (defaultArg run.HeardContacts 0)
        scene.Trading <- run.Trading
        scene.Sector <- scene.World.SectorIndex
        run.Operation |> Option.iter (SectorOps.restore sectorOps scene.Sector)
        if scene.Trading && (SectorFields.planFor scene.Sector).Shape = Swept then scene.World.Asteroids.Count <- 0
        if scene.Trading && (Seizure.sites.[scene.Sector].IsSome || run.Watch.IsNone) then clearShippingLanes scene
        scene.CourseTarget <- run.CourseTarget
        scene.CourseVia <- if StarMap.validStop scene.Sector run.CourseTarget run.CourseVia then run.CourseVia else None
        scene.Wave <- run.Wave
        clearDockingArea scene
        scene.Phase <- match run.Phase with 0 -> States.intermission | 1 -> States.fighting | _ -> States.salvaging
        scene.PhaseTimer <- run.PhaseTimer
        scene.Spawned <- run.Spawned
        scene.SpawnTimer <- run.SpawnTimer
        scene.Patrol <- run.Patrol |> Array.map enum<EnemyRole>
        scene.Score <- run.Score
        scene.Kills <- run.Kills
        scene.Trips <- run.Trips
        scene.TradeProfit <- run.Profit
        scene.DeathTimer <- 0.0
        scene.Accumulator <- 0.0
        scene.Shake <- 0.0
        scene.PrevBoostLocked <- false
        scene.PrevOverdrive <- scene.World.Player.Overdrive
        scene.PrevShieldUp <- scene.World.Player.Shield > 0.0
        scene.PrevShieldDelay <- scene.World.Player.ShieldDelay
        scene.UpgradeNotified <- scene.Wallet.TurretOwned || scene.Wallet.Credits >= 350
        scene.JumpNotifiedSector <- -1
        scene.JumpTransitUntil <- 0.0
        scene.GateContactUntil <- 0.0
        scene.Time <- data.WorldTime
        scene.Hud.Target <- -1
        scene.Hud.ManualLock <- false
        scene.Hud.BannerTime <- 0.0
        scene.Hud.RewardTime <- 0.0
        scene.Hud.HitMarker <- 0.0
        scene.Hud.DamageFlash <- 0.0
        scene.Hud.Combo <- run.Combo
        scene.Hud.ComboTimer <- run.ComboTimer
        scene.Hud.ResultVictory <- run.Completed
        scene.Camera.Mode <- if data.Settings.Camera = 1 then Cockpit else CameraMode.Chase
        scene.Input.InvertPitch <- data.Settings.InvertPitch
        if scene.SensitivityOverride then
            scene.SensitivityOverride <- false
            scene.SaveDirty <- true
        else
            scene.Input.MouseSensitivity <- data.Settings.Sensitivity
        if scene.Sound.Muted <> data.Settings.Muted then Sound.toggleMute scene.Sound
        Sound.unlock scene.Sound
        scene.Hud.Muted <- scene.Sound.Muted
        scene.Camera.OpticsActive <- false
        snapPlayerCamera scene scene.World.Player.Position scene.World.Player.Rotation
        applySectorAtmosphere scene
        setState scene States.paused
        let stage = Mission.stage (if scene.Phase = Intermission then run.Wave + 1 else run.Wave)
        scene.Hud.StageName <- stage.Name
        scene.Hud.Objective <- if scene.Phase = Salvaging then "Erz bergen, Station anfliegen und Fracht verkaufen." else stage.Objective
        updateWaves scene 0.0
        if run.Completed then
            Hud.setResult scene.Hud run.Score run.Wave run.Kills scene.Best false
            setState scene States.victory
        elif run.Docked then showDock scene false
        scene.SaveRetryDelay <- 0.0
        scene.SaveDirty <- true

let private chooseStartShip (scene: Scene) trading =
    (document.getElementById "start-save-note").hidden <- scene.State <> Menu || scene.ResumeJson.IsNone || scene.Saves.Visible
    StartHangar.show trading (fun fleet ->
        closeSaves scene
        startGame scene trading fleet)

let private startPrologue (scene: Scene) =
    closeSaves scene
    Sound.unlock scene.Sound
    Input.reset scene.Input
    scene.Input.UiMode <- true
    scene.Accumulator <- 0.0
    scene.Camera.Mode <- CameraMode.Chase
    scene.Camera.OpticsActive <- false
    let p = Prologue.create ()
    scene.Prologue <- Some p
    setState scene States.prologue
    Prologue.updateCamera p scene.Camera 0.016
    Prologue.syncUi p scene.Input

let private finishPrologue (scene: Scene) =
    scene.Prologue <- None
    Prologue.hideUi ()
    Input.reset scene.Input
    scene.Input.UiMode <- true
    Camera.framePlayer scene.Camera scene.World.Player
    scene.Camera.Jolt <- Quat.identity
    applySectorAtmosphere scene
    setState scene States.menu
    chooseStartShip scene true

let private handleSaveAction (scene: Scene) action slot confirmed =
    let ui = scene.Saves
    let ask action slot message = SaveUi.ask ui action slot message
    match action with
    | "open" -> openSaves scene
    | "close" -> closeSaves scene
    | "newtrade" | "newcombat" ->
        if not confirmed && (scene.ResumeJson.IsSome || canSave scene) then
            openSaves scene
            ask action "" "Neuen Flug starten? Der automatische Spielstand wird ersetzt. Deine manuellen Speicherplätze bleiben erhalten."
        else chooseStartShip scene (action = "newtrade")
    | "save" when canSave scene && Array.contains slot SaveStore.slots ->
        let existing = readSlot slot
        if slot <> "auto" && not confirmed && (existing.Json.IsSome || existing.Error <> "") then
            ask action slot (SaveUi.label slot + " mit dem aktuellen Flug überschreiben?")
        else
            saveFlight scene slot
            refreshSaveSlots scene
    | "load" | "export" ->
        let entry = readSlot slot
        match entry.Json with
        | None -> saveNotice scene true (if entry.Error = "" then "Dieser Speicherplatz ist leer." else entry.Error)
        | Some json when action = "export" ->
            SaveUi.download json ("fable-space-" + slot + ".json")
        | Some _ when not confirmed && canSave scene ->
            ask action slot "Diesen Spielstand laden und den aktuellen Flug ersetzen?"
        | Some json -> loadFlight scene json
    | "exportcurrent" when canSave scene ->
        let json = snapshot scene |> GameSave.encode
        match GameSave.decode json with
        | Ok _ -> SaveUi.download json "fable-space-flug.json"
        | Error error -> saveNotice scene true error
    | "import" when slot = "slot1" || slot = "slot2" || slot = "slot3" ->
        match GameSave.decode ui.Imported with
        | Error error ->
            ui.Imported <- ""
            saveNotice scene true error
        | Ok _ ->
            let existing = readSlot slot
            if not confirmed && (existing.Json.IsSome || existing.Error <> "") then
                ask action slot (SaveUi.label slot + " mit der importierten Datei überschreiben?")
            else
                let result = SaveStore.write storage slot ui.Imported GameSave.isValid
                ui.Imported <- ""
                if result.Ok then
                    refreshSaveSlots scene
                    saveNotice scene false ("Datei in " + SaveUi.label slot + " importiert.")
                else saveNotice scene true result.Error
    | _ -> ()

let private processSaveUi (scene: Scene) =
    let ui = scene.Saves
    let action = ui.Action
    let slot = ui.Slot
    ui.Action <- ""
    if not ui.Visible && (action = "open" || Input.wasPressed scene.Input GameAction.OpenSaves) then
        openSaves scene
        true
    elif ui.Visible then
        match ui.Pending, action with
        | Some(pending, target), "confirm" ->
            SaveUi.cancel ui
            handleSaveAction scene pending target true
        | Some _, "cancel" ->
            ui.Imported <- ""
            SaveUi.cancel ui
        | _, "close" -> closeSaves scene
        | None, action when action <> "" -> handleSaveAction scene action slot false
        | _ -> ()
        true
    else false

// -------------------------------------------------------------------------------------
//  Darstellung
// -------------------------------------------------------------------------------------

/// Prüft die Hüllkugel an derselben interpolierten Position, die das Mesh erhält.
let private pushAsteroids (scene: Scene) (batches: InstanceBatch[]) (backstep: float) =
    let field = scene.World.Asteroids
    let a = field.Data
    let time = scene.World.Time - backstep
    let distance = scene.Graphics.Preset.SmallObjectDistance
    let eye = scene.Camera.Position

    for batch in batches do InstanceBatch.clear batch

    for i in 0 .. field.Count - 1 do
        let o = i * AsteroidField.Stride
        let radius = float a.[o + 6]
        let x = float a.[o] - float a.[o + 3] * backstep
        let y = float a.[o + 1] - float a.[o + 4] * backstep
        let z = float a.[o + 2] - float a.[o + 5] * backstep
        let inRange =
            if distance = infinity then true
            else
                let dx, dy, dz = x - eye.X, y - eye.Y, z - eye.Z
                // Große Brocken bleiben auch auf niedrigen Stufen weit sichtbar, sonst verschwinden ferne Felder.
                let limit = distance * max 1.0 (radius / 10.0) + radius
                dx * dx + dy * dy + dz * dz <= limit * limit
        // Der Riesenbrocken hat sein eigenes Modell (SectorSights) und wird hier nicht gezeichnet.
        if radius < 150.0 && inRange && Frustum.intersectsSphere scene.AsteroidFrustum x y z radius then
            let half = (float a.[o + 11] + time * float a.[o + 10]) * 0.5
            let s = sin half
            InstanceBatch.pushTRS
                batches.[AsteroidMeshes.variant (int field.Variant.[i]) (float a.[o + 7])]
                x y z
                (float a.[o + 7] * s)
                (float a.[o + 8] * s)
                (float a.[o + 9] * s)
                (cos half)
                radius radius radius
                (float a.[o + 12])
                (float a.[o + 13])
                (float a.[o + 14])
                0.0

/// Alle Laser-Bolts in einem Draw-Call: farbiger Saum plus heller Kern je Bolt
/// (Aussehen je Quelle aus CombatVfx). Jeder Bolt bekommt zusaetzlich einen Lichthof
/// im Glow-Batch - von hinten gesehen waere er sonst nur ein Punkt - und in den
/// ersten Millisekunden einen Muendungsstern am Rohr.
/// Muss NACH pushParticles laufen (das leert den Glow-Batch).
let private pushLasers (scene: Scene) (backstep: float) =
    let pool = scene.World.Lasers
    let d = pool.Data
    let cameraRotation = scene.Camera.Rotation
    let cx = cameraRotation.X
    let cy = cameraRotation.Y
    let cz = cameraRotation.Z
    let cw = cameraRotation.W
    let overdrive = scene.World.Player.Overdrive > 0.0
    let focus = scene.Fleet.Kit = 2 && scene.Sortie.Role <> CapitalFlight.Bomber
    let glow = scene.GlowBatch
    let pirates = pirateEncounter scene
    InstanceBatch.clear scene.LaserBatch

    for i in 0 .. pool.Count - 1 do
        let o = i * LaserPool.Stride
        let owner = int pool.Owner.[i]
        let slot = owner - CombatVfx.OwnerEnemySlot
        let role = if slot >= 0 && slot < scene.Brains.Length then int scene.Brains.[slot].Role else 0
        let team = int pool.Team.[i]
        let style = CombatVfx.boltStyles.[CombatVfx.boltStyleId owner (team <> int Team.Enemy) overdrive focus role]
        let look = CombatVfx.boltLook (team = int Team.Wingman) (team = int Team.Enemy) pirates
        let vx = float d.[o + 3]
        let vy = float d.[o + 4]
        let vz = float d.[o + 5]
        let x = float d.[o] - vx * backstep
        let y = float d.[o + 1] - vy * backstep
        let z = float d.[o + 2] - vz * backstep
        let qx = float d.[o + 6]
        let qy = float d.[o + 7]
        let qz = float d.[o + 8]
        let qw = float d.[o + 9]
        let thickness = style.Thickness
        let length = style.Length

        // Form und Verhalten nach Fraktion (CombatVfx.Look*); `lit` skaliert Lichthof und Muendungsstern.
        let lit =
            BoltVisuals.push scene.LaserBatch look (float i * 0.618) scene.Time x y z qx qy qz qw length thickness
                style.R style.G style.B style.CoreR style.CoreG style.CoreB

        // Lichthof am Kopf des Bolts
        let head = length * 0.32 / System.Math.Max(1.0, sqrt (vx * vx + vy * vy + vz * vz))
        let halo = style.Halo
        let hk = 0.75 * lit
        if lit > 0.0 then
            InstanceBatch.pushTRS glow (x + vx * head) (y + vy * head) (z + vz * head) cx cy cz cw halo halo halo (style.R * hk) (style.G * hk) (style.B * hk) 1.0

        // Muendungsstern: steht kurz am Abschussort, waehrend der Bolt davonzieht
        let age = Combat.LaserLife - float d.[o + 10] + backstep

        if lit > 0.0 && age < CombatVfx.MuzzleTime then
            let k = 1.0 - System.Math.Max(0.0, age) / CombatVfx.MuzzleTime
            let back = age + length * 0.5 / Combat.LaserSpeed
            let mx = x - vx * back
            let my = y - vy * back
            let mz = z - vz * back
            let s = style.Muzzle * (0.55 + 0.45 * k)
            InstanceBatch.pushTRS glow mx my mz cx cy cz cw s s s (style.R * k) (style.G * k) (style.B * k) 1.0
            InstanceBatch.pushTRS glow mx my mz cx cy cz cw (s * 0.45) (s * 0.45) (s * 0.45) (style.CoreR * k) (style.CoreG * k) (style.CoreB * k) 1.0

/// Vom rechten Bugrohr bis zur getroffenen Oberfläche. Ein gemeinsamer Draw-Call
/// für Kern und beide Säume, auch wenn mehrere Schiffe gleichzeitig feuern.
let private pushBeams (scene: Scene) (playerPosition: Vec3) alpha =
    let batch = scene.BeamBatch
    let world = scene.World
    let draw (beam: BeamState) origin scale =
        let hit = beam.Impact + (playerPosition - world.Player.Position)
        BeamVisuals.push batch scene.GlowBatch scene.Renderer.Lights scene.Camera.Rotation scene.Time beam origin hit scale
    InstanceBatch.clear batch
    if world.Player.Alive then
        for ship in world.Enemies do
            match ship.Beam with
            | Some beam when ship.Alive && beam.Charge > 0.0 ->
                let position = Vec3.lerp ship.PrevPosition ship.Position alpha
                let rotation = Quat.slerp ship.PrevRotation ship.Rotation alpha
                draw beam (position + Quat.rotateVec3 rotation ship.GunRight) 1.0
            | _ -> ()
        if world.Customs.IsSome && world.CruiserBeam.Charge > 0.0 then
            draw world.CruiserBeam world.CruiserBeam.Emitter 2.5
        let defense = scene.Defense
        if pirateEncounter scene && world.Time < defense.FlashUntil then
            let axis = defense.Impact - defense.Origin
            let fade = (defense.FlashUntil - world.Time) / 0.16
            InstanceBatch.push batch defense.Origin (Quat.lookRotation axis Vec3.up)
                (Vec3(0.26, 0.26, Vec3.length axis)) (2.4 * fade) (1.3 * fade) (0.25 * fade) 1.0
            InstanceBatch.push scene.GlowBatch defense.Impact scene.Camera.Rotation
                (Vec3.one * 3.0) (2.2 * fade) (1.25 * fade) (0.3 * fade) 1.0

/// Partikel: Leuchtpunkte und Glutwolken als Billboards (Rotation = Kamerarotation)
/// in den additiven Batch, Funken als Leuchtstriche entlang ihrer Flugrichtung,
/// Stossringe in ihrer Ebene, Truemmer als taumelnde, beleuchtete Brocken.
let private pushParticles (scene: Scene) (backstep: float) =
    let pool = scene.World.Particles
    let d = pool.Data
    let cameraRotation = scene.Camera.Rotation
    let cx = cameraRotation.X
    let cy = cameraRotation.Y
    let cz = cameraRotation.Z
    let cw = cameraRotation.W
    InstanceBatch.clear scene.GlowBatch
    InstanceBatch.clear scene.DebrisBatch
    InstanceBatch.clear scene.VfxStreakBatch
    InstanceBatch.clear scene.VfxRingBatch

    for i in 0 .. pool.Count - 1 do
        let o = i * ParticlePool.Stride
        let vx = float d.[o + 3]
        let vy = float d.[o + 4]
        let vz = float d.[o + 5]
        let x = float d.[o] - vx * backstep
        let y = float d.[o + 1] - vy * backstep
        let z = float d.[o + 2] - vz * backstep
        let life = float d.[o + 6]
        // t laeuft von 1 (frisch) nach 0 (erloschen)
        let t = life / float d.[o + 7]
        let size = float d.[o + 8]
        let kind = int pool.Kind.[i]

        if kind = ParticleKind.Glow then
            // Waechst leicht und verglimmt quadratisch
            let s = size * (1.3 - 0.6 * t)
            let fade = t * t

            InstanceBatch.pushTRS
                scene.GlowBatch
                x
                y
                z
                cx
                cy
                cz
                cw
                s
                s
                s
                (float d.[o + 9] * fade)
                (float d.[o + 10] * fade)
                (float d.[o + 11] * fade)
                1.0
        elif kind = ParticleKind.Streak then
            // Strich entlang der Flugrichtung; die Laenge folgt dem Tempo (Bewegungsunschaerfe)
            let speed = sqrt (vx * vx + vy * vy + vz * vz)
            let inv = 1.0 / System.Math.Max(1e-3, speed)
            let dx = vx * inv
            let dy = vy * inv
            let dz = vz * inv
            // Kuerzeste Drehung von -Z auf die Flugrichtung
            let w = 1.0 - dz
            let norm = sqrt (dx * dx + dy * dy + w * w)
            let qx, qy, qw = if norm > 1e-5 then dy / norm, -dx / norm, w / norm else 0.0, 1.0, 0.0
            let thick = size
            let length = System.Math.Min(size * 45.0, System.Math.Max(size * 8.0, speed * 0.06))

            InstanceBatch.pushTRS
                scene.VfxStreakBatch
                x
                y
                z
                qx
                qy
                0.0
                qw
                thick
                thick
                length
                (float d.[o + 9] * t)
                (float d.[o + 10] * t)
                (float d.[o + 11] * t)
                1.0
        elif kind = ParticleKind.Ring then
            // Schnell auf, dann auslaufend (ease-out); Normale aus der Achse, sonst zur Kamera
            let e = 1.0 - t * t * t
            let s = size * (0.12 + 0.88 * e)
            let fade = t * sqrt t
            let nx = float d.[o + 12]
            let ny = float d.[o + 13]
            let nz = float d.[o + 14]
            let w = 1.0 + nz
            let norm = sqrt (nx * nx + ny * ny + w * w)
            let free = nx * nx + ny * ny + nz * nz < 0.25
            let qx = if free then cx elif norm > 1e-5 then -ny / norm else 1.0
            let qy = if free then cy elif norm > 1e-5 then nx / norm else 0.0
            let qz = if free then cz else 0.0
            let qw = if free then cw elif norm > 1e-5 then w / norm else 0.0

            InstanceBatch.pushTRS
                scene.VfxRingBatch
                x
                y
                z
                qx
                qy
                qz
                qw
                s
                s
                s
                (float d.[o + 9] * fade)
                (float d.[o + 10] * fade)
                (float d.[o + 11] * fade)
                1.0
        elif kind = ParticleKind.Smoke then
            // Glutwolke: blendet weich ein, waechst und verglimmt spaet
            let s = size * (0.7 + 1.6 * (1.0 - t))
            let fade = t * System.Math.Min(1.0, (1.0 - t) * 6.0)

            InstanceBatch.pushTRS
                scene.GlowBatch
                x
                y
                z
                cx
                cy
                cz
                cw
                s
                s
                s
                (float d.[o + 9] * fade)
                (float d.[o + 10] * fade)
                (float d.[o + 11] * fade)
                1.0
        elif kind = ParticleKind.Debris then
            // Taumeln um eine feste, aus der Geschwindigkeit abgeleitete Achse
            let len = System.Math.Max(1e-3, sqrt (vx * vx + vy * vy + vz * vz))
            let half = life * 2.2
            let sh = sin half / len
            // Kurz vor dem Erloeschen schrumpfen statt abrupt zu verschwinden
            let s = size * System.Math.Min(1.0, t * 5.0)

            InstanceBatch.pushTRS
                scene.DebrisBatch
                x
                y
                z
                (vy * sh)
                (vz * sh)
                (vx * sh)
                (cos half)
                s
                (s * 0.7)
                (s * 1.2)
                (float d.[o + 9])
                (float d.[o + 10])
                (float d.[o + 11])
                0.0

/// Raumstaub: Die Koerner liegen in einem Wuerfel, der sich periodisch wiederholt
/// und immer um die Kamera zentriert ist. Bei Fahrt werden sie entlang der
/// Flugrichtung zu Strichen gestreckt - der wichtigste Geschwindigkeitseindruck.
let private pushDust (scene: Scene) =
    let d = scene.Dust
    let camera = scene.Camera.Position
    let velocity = scene.World.Player.Velocity
    let speed = Vec3.length velocity
    let half = DustCell * 0.5
    let mutable qx = 0.0
    let mutable qy = 0.0
    let mutable qz = 0.0
    let mutable qw = 1.0

    if speed > 1.0 then
        let q = Quat.lookRotation velocity Vec3.unitY
        qx <- q.X
        qy <- q.Y
        qz <- q.Z
        qw <- q.W

    // Gedeckelt: ungebremst wuerden die Koerner im Boost zu bildschirmlangen Strichen.
    let stretch = System.Math.Min(5.5, speed * (0.035 + scene.World.Player.Boost * 0.085))
    let boostGlow = scene.World.Player.Boost * 0.35
    let sun = (currentSector scene).Atmosphere.SunColor
    let sunPeak = max sun.X (max sun.Y sun.Z)
    let dustTint =
        if sunPeak > 0.01 then Vec3.lerp (Vec3(0.62, 0.74, 1.0)) (sun / sunPeak) 0.38
        else Vec3(0.62, 0.74, 1.0)
    InstanceBatch.clear scene.DustBatch

    for i in 0 .. DustCount - 1 do
        let o = i * DustStride
        // Position relativ zur Kamera, periodisch in [-half, half)
        let mutable dx = float d.[o] - camera.X
        let mutable dy = float d.[o + 1] - camera.Y
        let mutable dz = float d.[o + 2] - camera.Z
        dx <- dx - floor (dx / DustCell) * DustCell - half
        dy <- dy - floor (dy / DustCell) * DustCell - half
        dz <- dz - floor (dz / DustCell) * DustCell - half
        // Zum Rand hin ausblenden, damit das Umspringen unsichtbar bleibt
        let distanceSq = dx * dx + dy * dy + dz * dz
        let fade = 1.0 - distanceSq / (half * half)

        if fade > 0.0 then
            let size = float d.[o + 3]
            // Koerner direkt vor der Linse blenden aus, statt quer durchs Bild zu ziehen.
            let near = System.Math.Min(1.0, distanceSq / 144.0)
            let brightness = (0.55 + boostGlow) * fade * near

            InstanceBatch.pushTRS
                scene.DustBatch
                (camera.X + dx)
                (camera.Y + dy)
                (camera.Z + dz)
                qx
                qy
                qz
                qw
                size
                size
                (size + stretch)
                (dustTint.X * brightness)
                (dustTint.Y * brightness)
                (dustTint.Z * brightness)
                1.0

/// Eine Abgasflamme: beginnt an der Duese (lokale Koordinaten) und reicht
/// `length` nach hinten.
let private pushFlame
    (scene: Scene)
    (position: Vec3)
    (rotation: Quat)
    (nozzle: Vec3)
    (length: float)
    (width: float)
    (r: float)
    (g: float)
    (b: float)
    =
    let center = position + Quat.rotateVec3 rotation (Vec3(nozzle.X, nozzle.Y, nozzle.Z + length * 0.5))

    InstanceBatch.pushTRS
        scene.ExhaustBatch
        center.X
        center.Y
        center.Z
        rotation.X
        rotation.Y
        rotation.Z
        rotation.W
        width
        width
        length
        r
        g
        b
        1.0

/// Kameraparalleler Lichthof am Duesenaustritt; der Tiefentest verdeckt ihn
/// automatisch, wenn man das Schiff von vorn sieht.
let private pushEngineHalo (scene: Scene) (position: Vec3) (rotation: Quat) (nozzle: Vec3) (size: float) (r: float) (g: float) (b: float) =
    let p = position + Quat.rotateVec3 rotation (Vec3(nozzle.X, nozzle.Y, nozzle.Z + 0.10))
    let q = scene.Camera.Rotation
    InstanceBatch.pushTRS scene.EngineHaloBatch p.X p.Y p.Z q.X q.Y q.Z q.W size size size r g b 1.0

/// Schreibt Spielerschiff, Gegner, Energieschilde, Abgasflammen und Triebwerkslichter.
let private playerBatch (scene: Scene) =
    match scene.Training with
    | Some duel when duel.Hull = -1 -> scene.PrologueBatches.Value.Wraith
    | _ -> scene.HullBatches.[scene.Fleet.Active].Value

let private pushShips (scene: Scene) (playerPosition: Vec3) (playerRotation: Quat) (alpha: float) =
    let world = scene.World
    let lights = scene.Renderer.Lights
    let player = world.Player
    // Leichtes Flackern aller Flammen
    let flicker = 0.92 + 0.08 * sin (scene.Time * 71.0)
    let hullBatch = playerBatch scene
    let wraith = match scene.Training with Some duel -> duel.Hull = -1 | None -> false
    InstanceBatch.clear hullBatch
    OutfitVisuals.clear scene.Outfit
    for batch in scene.DeckCargoBatches do InstanceBatch.clear batch
    for batch in scene.EnemyBatches do InstanceBatch.clear batch
    InstanceBatch.clear scene.ExhaustBatch
    InstanceBatch.clear scene.EngineHaloBatch
    InstanceBatch.clear scene.ShieldBatch

    if player.Alive then
        let flash = player.HitFlash
        let hull = if scene.Sortie.Role = CapitalFlight.Bomber then PlayerMeshes.bomberHull else PlayerMeshes.hulls.[scene.Fleet.Active]

        // In der Cockpit-Perspektive wird das eigene Aussenmodell ausgeblendet,
        // damit die Kamera nicht in die Rumpfnase schneidet.
        if scene.Camera.Mode = Chase then
            if scene.Sortie.Role <> CapitalFlight.Bomber then
                let tint = 1.0 + flash * 0.5
                InstanceBatch.push hullBatch playerPosition playerRotation Vec3.one tint tint tint (flash * 0.25)
                if not wraith then OutfitVisuals.push scene.Outfit scene.Fleet scene.Upgrades playerPosition playerRotation flash
                if scene.Trading && scene.Fleet.Active = 0 then
                    DeckCargo.iter scene.Cargo (fun bay commodity ->
                        let p = playerPosition + Quat.rotateVec3 playerRotation bay
                        InstanceBatch.push scene.DeckCargoBatches.[commodity] p playerRotation Vec3.one tint tint tint (flash*0.25))
                elif scene.Cargo.Freight.IsSome then
                    let job = scene.Cargo.Freight.Value
                    let mounts =
                        match scene.Fleet.Active with
                        | 1 -> DeckCargo.haulerMounts
                        | 3 -> DeckCargo.courierMounts
                        | ShipCatalog.Daa -> DeckCargo.daaMounts
                        | ShipCatalog.Raupe -> DeckCargo.raupeMounts
                        | _ -> DeckCargo.escortMounts
                    let count = min mounts.Length (job.Tonnes / 4)
                    for i in 0 .. count - 1 do
                        let p = playerPosition + Quat.rotateVec3 playerRotation mounts.[i]
                        InstanceBatch.push scene.DeckCargoBatches.[DeckCargo.sealedIndex] p playerRotation Vec3.one tint tint tint (flash*0.25)

            if player.ShieldFlash > 0.01 then
                let sf = player.ShieldFlash
                let center = playerPosition + Quat.rotateVec3 playerRotation player.ObbCenter
                let shieldScale =
                    match scene.Fleet.Active with
                    | 1 -> Vec3(3.25, 1.35, 3.65)
                    | 2 when wraith -> player.ObbHalf * 1.16
                    | 2 -> Vec3(2.45, 0.92, 2.75)
                    | 3 -> Vec3(2.95, 1.05, 3.10)
                    | ShipCatalog.Daa when player.IsDaaFrigate -> Vec3(8.9, 4.55, 16.4)
                    | ShipCatalog.Raupe when player.IsRaupe -> Vec3(8.25, 5.85, 16.7)
                    | _ -> Vec3(2.85, 1.05, 2.95)
                InstanceBatch.push
                    scene.ShieldBatch
                    center
                    playerRotation
                    shieldScale
                    (0.18 * sf)
                    (0.72 * sf)
                    (1.45 * sf)
                    1.0
                Lights.addPoint lights center.X center.Y center.Z 15.0 0.24 0.76 1.0 (1.8 * sf)

        // Muendungsfeuer direkt nach einem Schuss (farblich abgestimmt auf Overdrive & Impulsfokus)
        let interval = if player.Overdrive > 0.0 then player.FireInterval * 0.62 else player.FireInterval
        let focus = scene.Fleet.Kit = 2 && scene.Sortie.Role <> CapitalFlight.Bomber

        if player.FireCooldown > interval - 0.045 then
            let mr, mg, mb =
                if player.Overdrive > 0.0 then 0.85, 1.65, 1.85
                elif focus then 0.92, 0.52, 1.75
                else 0.35, 1.4, 0.95
            let muzzleSize = if player.Overdrive > 0.0 then 1.15 else 0.95
            pushEngineHalo scene playerPosition playerRotation player.GunLeft muzzleSize mr mg mb
            pushEngineHalo scene playerPosition playerRotation player.GunRight muzzleSize mr mg mb
            if player.IsDaaFrigate then
                pushEngineHalo scene playerPosition playerRotation ShipHardpoints.daaGunLeft muzzleSize mr mg mb
                pushEngineHalo scene playerPosition playerRotation ShipHardpoints.daaGunRight muzzleSize mr mg mb
            let muzzle = playerPosition + Quat.rotateVec3 playerRotation (Vec3(0.0, player.GunLeft.Y, player.GunLeft.Z - 0.65))
            Lights.addPoint lights muzzle.X muzzle.Y muzzle.Z 24.0 (mr * 0.65) (mg * 0.65) (mb * 0.65) 1.25

        let thrust = if player.Controls.Brake then 0.0 else player.Controls.Throttle
        let courier = scene.Fleet.Kit = 1 && scene.Sortie.Role <> CapitalFlight.Bomber
        let length = (0.35 + (if courier then 2.15 else 1.5) * thrust + 3.4 * player.Boost) * flicker
        let glow = 0.35 + 0.65 * thrust + 0.9 * player.Boost
        let haloSize = 0.72 + player.Boost * 0.38
        let haloR, haloG, haloB = if courier then 0.68 * glow, 0.32 * glow, 0.08 * glow else 0.06 * glow, 0.26 * glow, 0.6 * glow
        // Pro Triebwerk ein breiter Mantel und ein schmaler heisser Kern
        let outerR, outerG, outerB = if courier then 1.0 * glow, 0.48 * glow, 0.1 * glow else 0.10 * glow, 0.36 * glow, 0.95 * glow
        let engines = if wraith then StealthWingMeshes.wraithDrives else hull.Engines
        for nozzle, radius in engines do
            let size = radius / 0.34
            let plume = length * sqrt size
            pushEngineHalo scene playerPosition playerRotation nozzle (haloSize * size) haloR haloG haloB
            pushFlame scene playerPosition playerRotation nozzle plume radius outerR outerG outerB
            pushFlame scene playerPosition playerRotation nozzle (plume * 0.6) (radius * 0.5) (0.75 * glow) (0.9 * glow) glow

        // Triebwerkslicht: beleuchtet Heck und nahe Asteroiden
        let engine = playerPosition + Quat.rotateVec3 playerRotation (Vec3(0.0, 0.1, (fst engines.[0]).Z + 0.6))
        let lightR, lightG, lightB = if courier then 1.0, 0.56, 0.18 else 0.35, 0.65, 1.0
        Lights.addPoint lights engine.X engine.Y engine.Z 16.0 lightR lightG lightB (0.3 + 0.9 * thrust + 2.4 * player.Boost)

        // Positionslichter, nachglühende Düsen und Bremsdüsen des sichtbaren Rumpfs.
        if scene.Camera.Mode = Chase && not wraith then
            let braking = if player.Controls.Brake then min 1.0 (Vec3.length player.Velocity / 25.0) else 0.0
            ShipLife.push scene.EngineHaloBatch scene.ExhaustBatch scene.Camera.Rotation scene.Time hull playerPosition playerRotation (thrust + player.Boost) braking
            EngineTrails.player scene.Trails scene.GpuParticles player hull playerPosition playerRotation courier

    let eye = scene.Camera.Position
    let facing = scene.Camera.Rotation
    // Lichtpunkt, der mit der Entfernung mitwächst (Kern bleibt auch auf 300+ m einige Pixel
    // groß) und zur Kamera vorgezogen wird, damit die eigene Hülle ihn nicht anschneidet.
    let pushBeacon (point: Vec3) (size: float) (r: float) (g: float) (b: float) =
        let toEye = eye - point
        let distance = Vec3.length toEye
        let s = max size (min distance 1400.0 * 0.0095)
        let p = if distance > 1e-3 then point + toEye * (min (s * 0.7) (distance * 0.5) / distance) else point
        InstanceBatch.pushTRS scene.EngineHaloBatch p.X p.Y p.Z facing.X facing.Y facing.Z facing.W s s s r g b 1.0

    for i in 0 .. world.Enemies.Length - 1 do
        let enemy = world.Enemies.[i]

        if enemy.Alive then
            let position = Vec3.lerp enemy.PrevPosition enemy.Position alpha
            let rotation = Quat.slerp enemy.PrevRotation enemy.Rotation alpha
            let flash = enemy.HitFlash
            let brain = scene.Brains.[i]
            let profile = EnemyProfiles.profile brain.Role
            let hull = EnemyMeshes.hull (int brain.Role)
            let size = scene.EnemyScale.X
            let at (point: Vec3) = position + Quat.rotateVec3 rotation (point * size)
            let training = FlightSchool.onRange scene.School.Step
            // Die Modelle tragen ihre Farben selbst; nur die Übungsdrohne bleibt ein Hologramm.
            // Piraten im Handelsflug fliegen dieselben Rümpfe verwittert und uneinheitlich getönt.
            let pirate = pirateEncounter scene
            let tint = if training then Vec3(0.48,1.48,1.20) elif pirate then Encounters.pirateTint i else Vec3.one
            let light = if training then Vec3(0.3,1.3,1.0) elif pirate then Encounters.pirateLight i profile.Tint else profile.Tint

            InstanceBatch.push
                scene.EnemyBatches.[int brain.Role]
                position
                rotation
                scene.EnemyScale
                (tint.X + flash * 1.5)
                (tint.Y + flash * 1.5)
                (tint.Z + flash * 1.5)
                (flash * 0.6)

            if enemy.ShieldFlash > 0.01 then
                let sf = enemy.ShieldFlash
                let center = position + Quat.rotateVec3 rotation enemy.ObbCenter
                InstanceBatch.push
                    scene.ShieldBatch
                    center
                    rotation
                    (enemy.ObbHalf * 1.2)
                    (0.35 * sf)
                    (0.78 * sf)
                    (1.5 * sf)
                    1.0

            // Mündungsfeuer. Beim Aufladen glühen alle Rohre an; schwere Rollen werfen
            // zusätzlich Licht auf ihren Bug, damit die kommende Salve früh lesbar ist.
            let muzzle = hull.MuzzleSize * size
            let gunLeft = position + Quat.rotateVec3 rotation enemy.GunLeft
            let gunRight = position + Quat.rotateVec3 rotation enemy.GunRight
            if enemy.FireCooldown > enemy.FireInterval - 0.05 then
                pushBeacon gunLeft (muzzle * 1.3) 2.4 0.8 0.25
                pushBeacon gunRight (muzzle * 1.3) 2.4 0.8 0.25
                CombatLights.muzzle lights gunLeft gunRight muzzle (int brain.Role)
            elif brain.WeaponCharge > 0.0 then
                // Werte über 1 brennen den Kern zur festen Scheibe aus: auch auf Distanz ein greller Punkt.
                let charge = brain.WeaponCharge
                let pulse = 0.8 + 0.2 * sin (scene.Time * (14.0 + 34.0 * charge))
                let s = muzzle * (0.3 + 0.9 * charge) * pulse
                let r, g, b = 2.4 * charge, 1.05 * charge, 0.22 * charge
                pushBeacon gunLeft s r g b
                pushBeacon gunRight s r g b
                for battery in hull.Batteries do
                    pushBeacon (at battery) s r g b
                if charge > 0.2 && int brain.Role >= int EnemyRole.Gunship then
                    let bow = position + Quat.rotateVec3 rotation ((enemy.GunLeft + enemy.GunRight) * 0.5)
                    Lights.addPoint lights bow.X bow.Y bow.Z (muzzle * 14.0) 1.0 0.7 0.3 (2.2 * charge)

            // Mehrere Triebwerke je Rolle; ab mittlerer Entfernung wachsen die Höfe mit,
            // damit das Heck als Lichtpunkt lesbar bleibt.
            let thrust = if enemy.Controls.Brake then 0.0 else enemy.Controls.Throttle
            let heat = 0.45 + 0.55 * thrust + 0.8 * enemy.Boost
            let reach = (0.6 + 1.5 * thrust + 2.6 * enemy.Boost) * flicker
            let far = min (Vec3.distance position eye) 1400.0 * 0.0055
            let mutable stern = Vec3.zero
            for nozzle, radius in hull.Engines do
                let n = nozzle * size
                let r = radius * size
                pushEngineHalo scene position rotation n (max (r * 2.6) far) (light.X * heat) (light.Y * heat * 0.55) (light.Z * heat * 0.45)
                pushFlame scene position rotation n (r * 5.5 * reach) (r * 2.1) (0.95 * heat) (0.32 * heat) (0.07 * heat)
                pushFlame scene position rotation n (r * 3.2 * reach) r heat (0.82 * heat) (0.52 * heat)
                stern <- stern + n
            EngineTrails.enemy scene.Trails scene.GpuParticles i enemy hull position rotation size eye
            let engine = position + Quat.rotateVec3 rotation (stern / float hull.Engines.Length)
            // Lights waehlt die wichtigsten Lichter selbst aus (LightSelection)
            Lights.addPoint lights engine.X engine.Y engine.Z (hull.Radius * size * 3.0) 1.0 0.45 0.15 (0.4 + 1.2 * thrust)

            // Positionslicht in Rollenfarbe (ruhiges Pulsieren), karminrote Doppelblitzer.
            let pulse = if pirate then Encounters.pirateFlicker scene.Time i else 0.85 + 0.15 * sin (scene.Time * 2.6 + float i * 1.7)
            pushBeacon (at hull.Beacon) ((0.35 + 0.15 * hull.MuzzleSize) * size) (light.X * pulse * 1.6) (light.Y * pulse * 1.6) (light.Z * pulse * 1.6)
            let blink = (scene.Time * 0.8 + float i * 0.37) % 1.0
            if pirate then
                if Encounters.pirateStrobe scene.Time i then
                    for strobe in hull.Strobes do
                        pushBeacon (at strobe) (0.4 * size) (light.X * 1.2) (light.Y * 1.2) (light.Z * 1.2)
            elif blink < 0.07 || (blink > 0.14 && blink < 0.2) then
                for strobe in hull.Strobes do
                    pushBeacon (at strobe) (0.4 * size) 1.7 0.14 0.07

/// Uebernimmt die Explosionsblitze der Welt als Point Lights.
let private pushFlashLights (scene: Scene) =
    let f = scene.World.Flashes
    let lights = scene.Renderer.Lights

    for i in 0 .. Flashes.Slots - 1 do
        let o = i * Flashes.Stride
        let intensity = float f.[o + 7]

        if intensity > 0.0 then
            Lights.addPoint
                lights
                (float f.[o])
                (float f.[o + 1])
                (float f.[o + 2])
                (float f.[o + 3])
                (float f.[o + 4])
                (float f.[o + 5])
                (float f.[o + 6])
                intensity

let private pushEquipmentAndMinerals (scene: Scene) (position: Vec3) (rotation: Quat) =
    InstanceBatch.clear scene.CrystalBatch
    InstanceBatch.clear scene.TurretBaseBatch
    InstanceBatch.clear scene.TurretBatch
    InstanceBatch.clear scene.MissileBatch
    for m in scene.Missiles.Missiles do
        if m.Alive then
            InstanceBatch.push scene.MissileBatch m.Position m.Rotation (Vec3(0.55, 0.55, 0.55)) 1.15 0.95 0.85 0.2
            let motor = Vec3(0.0, 0.0, 0.62)
            pushFlame scene m.Position m.Rotation motor 2.8 0.22 1.5 0.52 0.12
            pushEngineHalo scene m.Position m.Rotation motor 1.35 1.15 0.42 0.08
    let crystal (point: Vec3) (size: float) (kind: int) (angle: float) =
        let tint =
            match kind with
            | 2 -> Vec3(1.7, 0.95, 0.15)
            | 3 -> Vec3(1.5, 0.55, 1.7)
            | 4 -> Vec3(0.85, 0.94, 1.06)
            | 5 -> Vec3(1.85, 0.62, 0.12)
            | 6 -> Vec3(1.55, 0.84, 0.24)
            | _ -> Vec3(0.14, 1.2, 1.4)
        InstanceBatch.push scene.CrystalBatch point (Quat.fromAxisAngle Vec3.unitY angle) (Vec3(size,size,size)) tint.X tint.Y tint.Z 0.35
    // Nur bereits freigelegte Mineralien darstellen. Der Erzvorrat eines noch
    // ungetroffenen Asteroiden beeinflusst weder Geometrie noch Farbe oder Licht.
    for pickup in scene.Pickups do
        let size =
            match pickup.Kind with
            | 2 -> 1.3
            | 4 -> 1.1
            | 5 -> 1.35
            | 6 -> 1.05
            | _ -> 1.0
        crystal pickup.Position size pickup.Kind (scene.Time * 1.2 + pickup.Life)
        if Vec3.distanceSq position pickup.Position < 40000.0 then
            let p = pickup.Position
            let glow =
                match pickup.Kind with
                | 2 -> Vec3(0.27, 0.17, 0.04)
                | 3 -> Vec3(0.22, 0.08, 0.28)
                | 4 -> Vec3(0.14, 0.17, 0.22)
                | 5 -> Vec3(0.34, 0.12, 0.03)
                | 6 -> Vec3(0.24, 0.14, 0.04)
                | _ -> Vec3(0.04, 0.22, 0.22)
            InstanceBatch.push scene.GlowBatch p scene.Camera.Rotation (Vec3(4.0,4.0,4.0)) glow.X glow.Y glow.Z 1.0
    let pushTurret socket (turret: AutoTurret) =
        let mount = position + Quat.rotateVec3 rotation socket
        let head = mount - Quat.forward turret.Rotation * (turret.Flash * 0.09)
        InstanceBatch.push scene.TurretBaseBatch mount rotation Vec3.one 1.0 1.0 1.0 0.0
        InstanceBatch.push scene.TurretBatch head turret.Rotation Vec3.one 1.0 1.0 1.0 0.0
        if turret.Flash > 0.0 then
            let gun = if turret.LastBarrel = 0 then ShipHardpoints.turretGunLeft else ShipHardpoints.turretGunRight
            let flash = turret.Flash
            pushEngineHalo scene head turret.Rotation gun (0.28 + flash * 0.25) (0.15 * flash) (1.5 * flash) (1.8 * flash)
    let player = scene.World.Player
    if player.Alive && scene.Sortie.Role <> CapitalFlight.Bomber then
        if scene.Wallet.TurretOwned then pushTurret (Turret.mountFor player) scene.Turret
        if scene.DaaTurrets.Length > 0 && scene.Camera.Mode = Chase then
            Array.iter2 pushTurret (ShipCatalog.turretMounts scene.Fleet.Active) scene.DaaTurrets

    LandmarkMeshes.pushLights scene.Landmarks (sectorIndex scene) scene.Time scene.Renderer.Lights scene.EngineHaloBatch scene.Camera.Rotation
    match sightModels with
    | Some sights when scene.Trading ->
        SectorSights.pushLights sights (sectorIndex scene) scene.Time scene.Renderer.Lights scene.Camera.Rotation scene.World.Player.Position
        match DriftStream.orbit (sectorIndex scene), scene.DriftCentre with
        | Some orbit, Some centre -> SectorSights.pushDrift sights orbit centre scene.Time scene.Camera.Rotation scene.World.Player.Position
        | _ -> ()
        let sending (site: WreckSite) =
            WreckFields.hasLoot (WreckFields.remaining scene.WreckSalvage site) && WreckVoices.state site.Stock.Id = Sending
        SectorSights.pushWrecks sights (WreckFields.forSector (sectorIndex scene)) sending scene.Time scene.Renderer.Lights scene.Camera.Rotation scene.World.Player.Position
    | _ -> ()

/// Physische 3D-Sprungtore, rotierende Beschleunigerringe und Portal-Leuchtfeuer.
let private updateGateCrossing (scene: Scene) =
    let ship = scene.World.Player
    if scene.State = Playing && ship.Alive && scene.Trading && scene.School.Step = FlightSchool.Off && scene.Sortie.Role = 0 then
        let sector = currentSector scene
        let event =
            sector.Gates |> Array.tryPick (fun gate ->
            JumpFlight.trace sector gate scene.Time (Ship.gateRadius ship) ship.PrevPosition ship.Position
                |> Option.map (fun hit -> gate, hit))
        match event with
        | Some (_, struct (FrameContact, fraction)) ->
            let point = Vec3.lerp ship.PrevPosition ship.Position fraction
            let direction = Vec3.normalize (ship.Position - ship.PrevPosition)
            ship.Position <- point - direction * 0.025
            ship.Velocity <- Vec3.zero
            if scene.Time >= scene.GateContactUntil then
                scene.GateContactUntil <- scene.Time + 0.8
                scene.Shake <- max scene.Shake 0.7
                Effects.sparks scene.World point.X point.Y point.Z 14 1.35 0.62 0.22
                Sound.collisionImpact scene.Sound point 0.55 true
                Hud.notify scene.Hud "RAHMENKONTAKT" "Abstand nehmen und die Toröffnung anfliegen." 2.2
        | Some (gate, struct (ApertureCrossed, _)) ->
            let terms = tradeTerms scene
            let destination = Universe.sectors |> Array.findIndex (fun s -> s.Id = gate.TargetSectorId)
            let reciprocal = Universe.sectors.[destination].Gates |> Array.tryFind (fun candidate -> candidate.TargetSectorId = sector.Id)
            match reciprocal, TradeRoutes.tryPlanWithEscort terms scene.Blockade.EscortPort scene.Sector destination false scene.Wallet.Credits with
            | Some exitGate, Some plan ->
                processEvents scene
                if ship.Alive && scene.State = Playing then completeTravel scene terms plan (Some exitGate)
            | _ -> ()
        | None -> ()

/// Fernfeuer: jenseits von `from` Metern wächst ein Lichtpunkt mit der Entfernung mit,
/// damit Tore und Depot quer durch einen kilometerweiten Sektor sichtbar bleiben.
let private farBeacon (scene: Scene) (point: Vec3) (from: float) (r: float) (g: float) (b: float) =
    let distance = Vec3.distance point scene.Camera.Position
    if distance > from then
        let fade = min 1.0 ((distance - from) / from)
        let size = min distance 9000.0 * 0.011
        InstanceBatch.push scene.GlowBatch point scene.Camera.Rotation (Vec3.one * size) (r * fade) (g * fade) (b * fade) 1.0

let private pushJumpGates (scene: Scene) (playerPosition: Vec3) =
    InstanceBatch.clear scene.GateFrameBatch
    InstanceBatch.clear scene.GateRingBatch
    let sector = currentSector scene
    for gate in sector.Gates do
        let gp = gate.Position
        let prox = Universe.gateProximity gate playerPosition
        let frameRot = Universe.gateRotation sector gate
        let ringRot = Universe.gateRingRotation sector gate scene.Time
        let ringTint = Vec3.lerp (Vec3(0.42, 0.90, 1.18)) (Vec3(1.18, 0.86, 0.44)) prox
        InstanceBatch.push scene.GateFrameBatch gp frameRot Vec3.one 1.0 1.0 1.0 0.0
        InstanceBatch.push scene.GateRingBatch gp ringRot Vec3.one ringTint.X ringTint.Y ringTint.Z (0.1 + 0.12 * prox)
        let wave = (scene.Time * 0.72 % 1.0) * 1.36 - 0.18
        let up = Quat.up frameRot
        for emitter in ProceduralMeshes.jumpGateEmitters do
            let offset = Quat.rotateVec3 ringRot emitter
            let rise = 0.5 + 0.5 * Vec3.dot (Vec3.normalize offset) up
            let strength = max 0.0 (1.0 - abs (rise - wave) * 5.5)
            let point = gp + offset
            let glow = 1.0 + strength * (1.8 + prox)
            let tint = ringTint * (0.33 + strength * 0.95)
            InstanceBatch.push scene.GlowBatch point scene.Camera.Rotation (Vec3.one * glow) tint.X tint.Y tint.Z 1.0
        Lights.addPoint scene.Renderer.Lights gp.X gp.Y gp.Z 78.0 0.28 0.78 1.0 (1.0 + 0.65 * prox)
        farBeacon scene gp 600.0 (0.30 * (0.7 + 0.3 * sin (scene.Time * 1.7 + gp.X))) 0.75 1.0
    // Das Depot trägt auf Kilometer-Distanz ein warmes Ansteuerungsfeuer mit Doppelblitz.
    let flash = System.Math.Pow(max 0.0 (sin (scene.Time * 2.1)), 12.0) + System.Math.Pow(max 0.0 (sin (scene.Time * 2.1 - 0.55)), 12.0)
    let glow = 0.4 + 0.6 * min 1.0 flash
    farBeacon scene sector.Outpost.Position 900.0 (1.0 * glow) (0.78 * glow) (0.45 * glow)
    // Ein grünes Leitfeuer wandert mit dem Wanderfeld, damit man seine Bahn aus der Ferne verfolgen kann.
    scene.DriftCentre <-
        if scene.Trading then DriftStream.orbit scene.Sector |> Option.bind (fun orbit -> DriftStream.centroid orbit scene.World.Asteroids)
        else None
    // Einsätze senden ein Fernsignal in ihrer Farbe: Notruf rot, Kopfgeld orange, Treibgut gelb, Rettungskapsel weiß.
    match sectorOps.Current with
    | Some op when scene.Trading && sectorOps.Sector = scene.Sector && not sectorOps.Inbound ->
        let strobe rate = System.Math.Pow(max 0.0 (sin (scene.Time * rate)), 10.0)
        let struct (r, g, b, k) =
            match op.Kind with
            | OpKind.Distress -> struct (1.0, 0.12, 0.08, 0.25 + 0.75 * max (strobe 4.2) (strobe 4.2 * 0.0 + System.Math.Pow(max 0.0 (sin (scene.Time * 4.2 - 0.7)), 10.0)))
            | OpKind.Bounty -> struct (1.0, 0.45, 0.08, 0.5 + 0.5 * strobe 2.0)
            | OpKind.Flotsam -> struct (1.0, 0.8, 0.35, 0.5 + 0.25 * sin (scene.Time * 1.3))
            | OpKind.Lifeboat -> struct (0.95, 0.97, 1.0, 0.15 + 0.85 * strobe 6.0)
        farBeacon scene (op.Position + Vec3(0.0, 40.0, 0.0)) 350.0 (r * k) (g * k) (b * k)
    | _ -> ()
    match scene.DriftCentre with
    | Some centre ->
        let beat = 0.55 + 0.45 * sin (scene.Time * 3.1)
        farBeacon scene centre 450.0 (0.45 * beat) (1.0 * beat) (0.55 * beat)
    | None -> ()

/// Ships in transit and the freighters stationed at the port.
let private pushFreighters (scene: Scene) =
    let sector = if scene.Trading then scene.Sector else -1
    Traffic.push scene.Traffic sector scene.Watch.Seed scene.World.Time scene.World.Player.Position scene.Camera.Position (pushFlame scene) (pushEngineHalo scene)
    EngineTrails.traffic scene.Trails scene.GpuParticles scene.Traffic sector scene.Camera.Position
    let batch = scene.FreighterBatch
    InstanceBatch.clear batch
    let port = (currentSector scene).Outpost.Position
    if scene.Trading && Vec3.distanceSq port scene.Camera.Position < 1000.0 * 1000.0 then
        let berth = port + Quat.rotateVec3 stationOrientation (Vec3(30.5,-12.0,14.7))
        let berthedHeading = stationOrientation * Quat.fromAxisAngle Vec3.unitY 0.60
        let helios = scene.Sector = Blockade.helios
        let holding = port + Vec3(-71.0,21.0,174.0)
        let t = scene.Sortie.Landing / CapitalFlight.landingTime
        let eased = t*t*(3.0-2.0*t)
        let freightSix = if helios then CapitalFlight.freightSix port berth scene.Sortie.Landing else berth
        let aligned = if helios then Quat.slerp (Quat.lookRotation (berth-holding) Vec3.up) berthedHeading eased else berthedHeading
        InstanceBatch.push batch freightSix aligned (Vec3(0.70,0.70,0.70)) 0.78 0.89 1.0 0.0
        // An elevated holding orbit clears the centreline of the player's approach.
        let phase = 2.35 + float scene.Sector * 0.81 + scene.World.Time * 0.042
        let offset = Vec3(76.0 * cos phase, 34.0, 41.0 * sin phase - 9.0)
        let yaw = atan2 (76.0 * sin phase) (-41.0 * cos phase)
        let ownTransport = scene.Blockade.TransportPort = scene.Sector
        let tr, tg, tb = if ownTransport then 0.56, 0.96, 1.06 else 1.0, 1.0, 1.0
        if helios && not scene.Blockade.Lifted then
            InstanceBatch.push batch (holding+Vec3(64.0,5.0,48.0)) Quat.identity Vec3.one tr tg tb 0.0
        else InstanceBatch.push batch (port + offset) (Quat.fromAxisAngle Vec3.unitY yaw) Vec3.one tr tg tb 0.0
        // Optionale eigene Eskorte (Wing Commander: Armada-Faktor): patrouilliert sichtbar ueber dem Einsatzhafen.
        if scene.Blockade.EscortPort = scene.Sector then
            let scoutBatch = scene.EnemyBatches.[int EnemyRole.Scout]
            if scoutBatch.Count < scoutBatch.Capacity then
                let ep = scene.World.Time * 0.24 + 1.1
                let escortPos = port + Vec3(96.0 * cos ep, 22.0 + 4.0 * sin (ep * 2.0), 96.0 * sin ep)
                let escortDir = Vec3(-sin ep, 0.08 * cos (ep * 2.0), cos ep)
                let escortRot = Quat.lookRotation escortDir Vec3.unitY * Quat.fromAxisAngle Vec3.unitZ 0.24
                InstanceBatch.push scoutBatch escortPos escortRot (scene.EnemyScale * 0.95) 0.34 1.18 0.96 0.08
                let escortEngine = fst (EnemyMeshes.hull (int EnemyRole.Scout)).Engines.[0]
                if scene.ExhaustBatch.Count < scene.ExhaustBatch.Capacity then
                    pushFlame scene escortPos escortRot (escortEngine * 0.95) 2.2 0.36 0.16 0.92 0.82
                if scene.EngineHaloBatch.Count < scene.EngineHaloBatch.Capacity then
                    pushEngineHalo scene escortPos escortRot (escortEngine * 0.95) 0.95 0.14 0.85 0.78

/// Drive plumes, the stern light and the slow red strobes of the customs cruiser.
/// Runs before beginFrame so the drive light reaches the hull.
let private pushCustomsGlow (scene: Scene) =
    if scene.World.Customs.IsSome then
        let p, k = CapitalFlight.position, CapitalFlight.hullScale
        let flicker = 0.93 + 0.07 * sin (scene.Time * 53.0)
        // Plumes extend along their local +Z; this turn points them aft (-X).
        let aft = Quat.fromAxisAngle Vec3.unitY (-0.5 * System.Math.PI)
        for nozzle, radius in CapitalMeshes.drives do
            let exit = p + nozzle * k
            pushFlame scene exit aft Vec3.zero (radius * k * 7.0 * flicker) (radius * k * 2.0) 0.35 0.60 1.2
            pushEngineHalo scene exit aft Vec3.zero (radius * k * 2.4) 0.35 0.55 1.0
        let q = scene.Camera.Rotation
        for i in 0 .. CapitalMeshes.beacons.Length - 1 do
            let on = if (scene.Time * 0.7 + float i * 0.137) % 1.0 < 0.09 then 1.0 else 0.12
            let size = 1.6 * k * (0.6 + 0.4 * on)
            let b = p + CapitalMeshes.beacons.[i] * k
            InstanceBatch.pushTRS scene.EngineHaloBatch b.X b.Y b.Z q.X q.Y q.Z q.W size size size (1.6 * on) (0.12 * on) (0.06 * on) 1.0
        let stern = p + Vec3(-95.0 * k, 0.0, 0.0)
        Lights.addPoint scene.Renderer.Lights stern.X stern.Y stern.Z (140.0 * k) 0.35 0.55 1.0 2.2

let private pushCustomsShips (scene: Scene) (playerPosition: Vec3) (playerRotation: Quat) =
    match scene.World.Customs with
    | None -> ()
    | Some f ->
        let models = scene.CustomsBatches.Value
        let p = CapitalFlight.position
        let scale = Vec3(CapitalFlight.hullScale, CapitalFlight.hullScale, CapitalFlight.hullScale)
        let shutter = if f.Hits > 0 then models.Breach else models.Shutter
        InstanceBatch.clear models.Cruiser
        InstanceBatch.push models.Cruiser p Quat.identity scale 1.0 1.0 1.0 0.0
        InstanceBatch.clear shutter
        InstanceBatch.push shutter p Quat.identity scale 1.0 1.0 1.0 0.0
        // The batteries train on whoever they would fire at, within their side's arc.
        let target = if f.Role = CapitalFlight.Escort then CapitalFlight.allyPosition f else playerPosition
        InstanceBatch.clear models.Battery
        for i in 0..1 do
            if f.Guns.[i] > 0.0 then
                let gun = p + CapitalFlight.gunOffsets.[i]
                let yaw =
                    if Vec3.distance gun target < 900.0 then max (-1.75) (min 1.75 (atan2 (target.X - gun.X) (target.Z - gun.Z)))
                    else 0.0
                InstanceBatch.push models.Battery gun (Quat.fromAxisAngle Vec3.unitY yaw) scale 1.0 1.0 1.0 0.0

    let f = scene.Sortie
    if f.Role <> 0 then
        let models = scene.CustomsBatches.Value
        InstanceBatch.clear models.Bomber
        InstanceBatch.clear models.Torpedoes
        let own = f.Role = CapitalFlight.Bomber
        if (own && scene.World.Player.Alive && scene.Camera.Mode = Chase) || (not own && not scene.Blockade.Lifted) then
            let p = if own then playerPosition else CapitalFlight.allyPosition f
            let q = if own then playerRotation else Quat.lookRotation (CapitalFlight.position-p) Vec3.up
            let flash = if own then scene.World.Player.HitFlash else 0.0
            let tint = 1.0 + flash*0.5
            InstanceBatch.push models.Bomber p q Vec3.one tint tint tint (flash*0.25)
            for i in 0 .. f.Ammo-1 do
                let rack = p + Quat.rotateVec3 q ShipHardpoints.bomberRails.[i]
                InstanceBatch.push models.Torpedoes rack q Vec3.one tint tint tint (flash*0.25)
            if not own then
                pushFlame scene p q ShipHardpoints.playerEngineLeft 1.65 0.30 0.17 0.58 1.0
                pushFlame scene p q ShipHardpoints.playerEngineRight 1.65 0.30 0.17 0.58 1.0
        if f.Flight > 0.0 && not scene.Blockade.Lifted then
            let q = Quat.lookRotation (CapitalFlight.position-f.Launch) Vec3.up
            let p = CapitalFlight.torpedoPosition f
            InstanceBatch.push models.Torpedoes p q Vec3.one 1.0 1.0 1.0 0.0
            let motor = Vec3(0.0,0.0,1.08)
            pushFlame scene p q motor 4.2 0.31 1.45 0.51 0.10
            pushEngineHalo scene p q motor 1.9 1.05 0.39 0.065

let private drawCustomsShadow (scene: Scene) =
    if scene.World.Customs.IsSome || scene.Sortie.Role <> 0 then
        let models = scene.CustomsBatches.Value
        match scene.World.Customs with
        | Some f ->
            let shutter = if f.Hits > 0 then models.Breach else models.Shutter
            Renderer.drawShadow scene.Renderer models.Cruiser
            Renderer.drawShadow scene.Renderer shutter
            Renderer.drawShadow scene.Renderer models.Battery
        | None -> ()
        if scene.Sortie.Role <> 0 then
            Renderer.drawShadow scene.Renderer models.Bomber
            Renderer.drawShadow scene.Renderer models.Torpedoes

let private drawCustomsShips (scene: Scene) =
    if scene.World.Customs.IsSome || scene.Sortie.Role <> 0 then
        let models = scene.CustomsBatches.Value
        match scene.World.Customs with
        | Some f ->
            let shutter = if f.Hits > 0 then models.Breach else models.Shutter
            Renderer.draw scene.Renderer models.Cruiser
            Renderer.draw scene.Renderer shutter
            Renderer.draw scene.Renderer models.Battery
        | None -> ()
        if scene.Sortie.Role <> 0 then
            Renderer.draw scene.Renderer models.Bomber
            Renderer.draw scene.Renderer models.Torpedoes

/// The clear arrival corridor runs along world +Z. Light travels from the outer
/// pair toward the dock. Closed ports show a steady amber signal instead.
let private pushApproachBuoys (scene: Scene) =
    InstanceBatch.clear scene.BuoyFrames
    InstanceBatch.clear scene.BuoyLenses
    let port = (currentSector scene).Outpost
    if Vec3.distanceSq scene.Camera.Position port.Position < 800.0 * 800.0 then
        let closed = dockBlocked scene
        let inner = port.DockRadius * 0.66
        let outer = port.ApproachRadius * 0.91
        for pair in 0 .. ApproachPairs-1 do
            let t = float pair / float (ApproachPairs-1)
            let depth = inner + t*(outer-inner)
            let width = 10.0 + 12.0*t
            let signal = 0.5 + 0.5*cos (scene.World.Time*2.55 + float pair*1.27)
            let intensity = 0.59 + 1.65*signal*signal*signal
            let r,g,b = if closed then 1.92,0.56,0.045 else 0.11*intensity,1.04*intensity,0.86*intensity
            for side in 0..1 do
                let x = if side = 0 then -width else width
                let p = port.Position + Vec3(x,-5.6,depth)
                InstanceBatch.push scene.BuoyFrames p Quat.identity Vec3.one 1.0 1.0 1.0 0.0
                InstanceBatch.push scene.BuoyLenses p Quat.identity Vec3.one r g b 1.0

/// Schiebt die Verfolgerkamera aus groesseren Asteroiden heraus. Camera.update
/// berechnet die Position jeden Frame neu, die Korrektur haeuft sich also nicht auf.
let private keepCameraOutOfRock (scene: Scene) =
    let field = scene.World.Asteroids
    let a = field.Data
    let mutable p = scene.Camera.Position
    let mutable moved = false

    for i in 0 .. field.Count - 1 do
        let o = i * AsteroidField.Stride
        let radius = float a.[o + 6]

        if radius > 3.0 then
            // Das Mesh fuellt seine Huellkugel nicht ganz aus.
            let keepOut = radius * 0.92 + 0.6
            let dx = p.X - float a.[o]
            let dy = p.Y - float a.[o + 1]
            let dz = p.Z - float a.[o + 2]
            let distanceSq = dx * dx + dy * dy + dz * dz

            if distanceSq < keepOut * keepOut && distanceSq > 1e-6 then
                let push = keepOut / sqrt distanceSq
                p <- Vec3(float a.[o] + dx * push, float a.[o + 1] + dy * push, float a.[o + 2] + dz * push)
                moved <- true

    let port = (currentSector scene).Outpost.Position
    let portGap = p - port
    let portDistSq = Vec3.lengthSq portGap
    let portKeepOut = 34.0
    if portDistSq < portKeepOut * portKeepOut && portDistSq > 1e-6 then
        p <- port + portGap * (portKeepOut / sqrt portDistSq)
        moved <- true

    if moved then
        scene.Camera.Position <- p

let private renderWorld (scene: Scene) (position: Vec3) (rotation: Quat) (alpha: float) =
    let renderer = scene.Renderer
    let camera = scene.Camera
    let hud = scene.Hud
    hud.BoostReserve <- scene.BoostReserve
    hud.BoostLocked <- scene.BoostLocked
    hud.HoldStick <- scene.Input.HoldStick
    hud.MatchSpeed <- scene.MatchSpeed

    // Rein optische Querneigung: Das Aussenmodell legt sich in Gierkurven, waehrend
    // Flugphysik, Kamera und Zielhilfe bei der echten Lage bleiben.
    let player = scene.World.Player
    let bank = if camera.Mode = Chase then player.YawRate / System.Math.Max(0.01, player.MaxYawRate) * 0.2 else 0.0
    let hull = if bank <> 0.0 then rotation * Quat.fromAxisAngle Vec3.unitZ bank else rotation
    // Die Welt steht einen Bruchteil eines Physikschritts "vor" dem Darstellungs-
    // zeitpunkt; bewegte Pool-Objekte werden um diese Zeit zurueckgerechnet.
    let backstep = (1.0 - alpha) * PhysicsStep

    if Renderer.resize renderer then
        // Schrift und Zielmarken behalten beim Skalieren der 3D-Szene ihre Schärfe.
        let ratio = min 2.0 (max 1.0 window.devicePixelRatio)
        let width = max 1 (int (hud.Canvas.clientWidth * ratio))
        let height = max 1 (int (hud.Canvas.clientHeight * ratio))
        if hud.Canvas.width <> float width || hud.Canvas.height <> float height || hud.Ratio <> ratio then
            Hud.resize hud width height ratio

    Camera.updateMatrices camera (Renderer.aspect renderer)
    hud.ViewRotation <- Camera.viewRotation camera

    // Lichter: Alle Quellen melden Kandidaten; beginFrame waehlt die wichtigsten aus.
    Lights.clearPoints renderer.Lights
    pushFlashLights scene
    CombatLights.push scene.CombatLights renderer.Lights scene.World.Time
    CombatLights.bolts renderer.Lights scene.World scene.Brains (player.Overdrive > 0.0) (scene.Fleet.Kit = 2 && scene.Sortie.Role <> CapitalFlight.Bomber) backstep

    // GPU-Partikel laufen auf der gezeichneten Weltzeit (steht in der Pause).
    GpuParticles.setClock scene.GpuParticles (scene.World.Time - backstep)
    EngineTrails.frame scene.Trails scene.GpuParticles
    EngineTrails.beltDust scene.Trails scene.GpuParticles scene.World.Asteroids camera.Position

    // Instanzen schreiben
    pushShips scene position hull alpha
    pushParticles scene backstep
    pushLasers scene backstep
    pushBeams scene position alpha
    pushEquipmentAndMinerals scene position hull
    pushJumpGates scene position
    pushDust scene
    pushFreighters scene
    pushApproachBuoys scene
    pushCustomsShips scene position hull
    pushCustomsGlow scene

    // Zeichnen: erst deckend, dann additiv
    renderer.VeilDensity <- if scene.Trading then OuterRoutes.veilDensity scene.Sector camera.Position scene.World.Time else 0.
    let struct (hazeNear, hazeFar) = Universe.haze (if scene.Trading then scene.Sector else -1)
    renderer.HazeNear <- hazeNear
    renderer.HazeFar <- hazeFar
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    Frustum.update scene.AsteroidFrustum renderer.ViewProj
    let rocks =
        if scene.World.Asteroids.Count = 0 then Array.empty
        else scene.AsteroidBatches.[min (scene.AsteroidBatches.Length - 1) (sectorIndex scene)].Value
    pushAsteroids scene rocks backstep
    let wrecks = scene.WreckBatches.[sectorIndex scene].Value

    // Sonnenschatten: alle deckenden Koerper in Spielernaehe in die Tiefenkarte.
    // Im freien Flug eng um das Schiff (scharf); nahe der Station, eines Sprungtors oder des Zollkreuzers weitet sich der Bereich.
    let curSector = currentSector scene
    let stationDistance = Vec3.distance position curSector.Outpost.Position
    let nearStation = 1.0 - System.Math.Max(0.0, System.Math.Min(1.0, (stationDistance - 260.0) / 240.0))
    let nearGate =
        curSector.Gates
        |> Array.fold (fun best gate ->
            let gd = Vec3.distance position gate.Position
            max best (1.0 - System.Math.Max(0.0, System.Math.Min(1.0, (gd - 220.0) / 220.0)))) 0.0
    let nearCruiser =
        if scene.World.Customs.IsSome then
            let cd = Vec3.distance position CapitalFlight.position
            1.0 - System.Math.Max(0.0, System.Math.Min(1.0, (cd - 320.0) / 280.0))
        else 0.0
    let shadowSpan = Layout.ShadowRadius + max (150.0 * nearStation * nearStation) (max (190.0 * nearCruiser * nearCruiser) (140.0 * nearGate * nearGate))
    Renderer.beginShadows renderer position shadowSpan
    for batch in rocks do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.HullBatches.[scene.Fleet.Active].Value
    for batch in scene.Outfit.Visible do Renderer.drawShadow renderer batch
    for batch in scene.DeckCargoBatches do Renderer.drawShadow renderer batch
    for batch in scene.EnemyBatches do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.StationBatches.[sectorIndex scene].Value
    for site,batch in wrecks do
        if Vec3.distanceSq position site.Position < 420.0*420.0 then
            Renderer.drawShadow renderer batch
    drawCustomsShadow scene
    Renderer.drawShadow renderer scene.FreighterBatch
    for batch in scene.Traffic.Hulls do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.Traffic.Bridge
    Renderer.drawShadow renderer scene.Traffic.Optic
    Renderer.drawShadow renderer scene.GateFrameBatch
    Renderer.drawShadow renderer scene.GateRingBatch
    Renderer.drawShadow renderer scene.TurretBaseBatch
    Renderer.drawShadow renderer scene.TurretBatch
    Renderer.drawShadow renderer scene.MissileBatch
    Renderer.endShadows renderer

    SkyBackdrop.draw renderer scene.Sky camera (sectorIndex scene)

    for batch in rocks do Renderer.draw renderer batch
    for site,batch in wrecks do
        let p = site.Position
        if Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z WreckFields.debrisRadius then
            Renderer.draw renderer batch

    Renderer.draw renderer scene.DebrisBatch
    Renderer.draw renderer scene.HullBatches.[scene.Fleet.Active].Value
    for batch in scene.Outfit.Visible do Renderer.draw renderer batch
    for batch in scene.DeckCargoBatches do Renderer.draw renderer batch
    for batch in scene.EnemyBatches do Renderer.draw renderer batch
    let sector = sectorIndex scene
    Renderer.draw renderer scene.StationBatches.[sector].Value
    if PortWork.hasHoist sector && Vec3.distanceSq position (PortWork.center sector) < 1200.0*1200.0 then
        let batch = scene.TrolleyBatch.Value
        InstanceBatch.clear batch
        InstanceBatch.push batch (PortWork.trolley sector scene.World.Time) Quat.identity Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer batch
    match sectorOps.Current with
    | Some op when scene.Trading && scene.Sortie.Role = 0 && op.Sector = sector && op.Kind = Lifeboat && not sectorOps.Active ->
        let batch = scene.LifeboatBatch.Value
        InstanceBatch.clear batch
        let rotation = Quat.fromAxisAngle Vec3.unitZ (scene.World.Time * 0.19)
        InstanceBatch.push batch op.Position rotation Vec3.one 1.0 1.0 1.0 0.0
        Renderer.draw renderer batch
        if scene.World.Time % 2.0 < 0.24 then
            pushEngineHalo scene op.Position rotation (Vec3(0.,3.4,0.)) 8.0 1.0 1.0 0.95
    | _ -> ()
    drawCustomsShips scene
    LandmarkMeshes.drawOpaque renderer scene.Landmarks sector scene.AsteroidFrustum scene.Time
    if scene.Trading then
        let sights =
            match sightModels with
            | Some models -> models
            | None ->
                let models = SectorSights.create renderer
                sightModels <- Some models
                models
        SectorSights.drawOpaque renderer sights sector scene.World.Asteroids scene.AsteroidFrustum scene.Time
        let site = OuterRoutes.sites.[sector]
        let guide, heading = OuterRoutes.guidePose sector scene.World.Time
        let visible (p: Vec3) radius = Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z radius
        if visible site.Origin 320. then
            let pulse =
                match scene.ArchiveScan with
                | Some scan when Vec3.distance position site.Origin < 460. -> max 0. (1. - scan.Elapsed / 1.4)
                | _ -> 0.
            OuterSiteMeshes.draw renderer scene.OuterModels.Value sector site.Origin scene.World.Time pulse
        if visible guide 60. then OuterSiteMeshes.drawGuide renderer scene.OuterModels.Value sector guide heading scene.World.Time
        for poi in SectorPoi.bySector.[sector] do
            if visible poi.Position 180. then
                PoiMeshes.draw renderer scene.PoiModels.Value (SectorPoi.kindIndex poi.Kind) sector poi.Position scene.World.Time (SectorPoi.doneAt scene.Poi poi)
    let origin = archivePosition scene sector
    if Frustum.intersectsSphere scene.AsteroidFrustum origin.X origin.Y origin.Z 9.0 then
        let batch = scene.RelicBatches.[sector].Value
        InstanceBatch.clear batch
        InstanceBatch.push batch origin (Recovery.rotation (currentSector scene).Outpost.Kind) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer batch
    Renderer.draw renderer scene.FreighterBatch
    for batch in scene.Traffic.Hulls do Renderer.draw renderer batch
    Renderer.draw renderer scene.Traffic.Bridge
    Renderer.draw renderer scene.Traffic.Optic
    Renderer.draw renderer scene.BuoyFrames
    Renderer.draw renderer scene.BuoyLenses
    Renderer.draw renderer scene.GateFrameBatch
    Renderer.draw renderer scene.GateRingBatch
    Renderer.draw renderer scene.CrystalBatch
    Renderer.draw renderer scene.TurretBaseBatch
    Renderer.draw renderer scene.TurretBatch
    Renderer.draw renderer scene.MissileBatch
    Renderer.draw renderer scene.DustBatch
    Renderer.draw renderer scene.Landmarks.Horizon
    match sightModels with
    | Some sights when scene.Trading -> SectorSights.drawAdditive renderer sights
    | _ -> ()
    if player.Alive && camera.Mode = Chase then
        ShipEmblem.draw renderer scene.Emblem position hull scene.Fleet scene.Cargo.Freight.IsSome (scene.Sortie.Role = CapitalFlight.Bomber) scene.Wallet.TurretOwned
    Renderer.draw renderer scene.ShieldBatch
    Renderer.draw renderer scene.ExhaustBatch
    Renderer.draw renderer scene.EngineHaloBatch
    Renderer.draw renderer scene.Traffic.Scan
    Renderer.draw renderer scene.LaserBatch
    if scene.BeamBatch.Count > 0 then Renderer.draw renderer scene.BeamBatch
    Renderer.draw renderer scene.VfxRingBatch
    Renderer.draw renderer scene.VfxStreakBatch
    Renderer.draw renderer scene.GlowBatch
    let v = scene.World.Player.Velocity
    GpuParticles.draw renderer scene.GpuParticles camera.View camera.Fov v.X v.Y v.Z
    Renderer.setEffects renderer scene.World.Player.Boost scene.World.Player.HitFlash
    Renderer.endFrame renderer

    // HUD je nach Game-State
    Hud.clear hud
    let scanElapsed = match scene.ArchiveScan with Some scan -> scan.Elapsed | None -> -1.0

    match scene.State with
    | Menu -> ()
    | Playing ->
        if scene.JumpTransitUntil > scene.Time then
            let progress = 1.0 - (scene.JumpTransitUntil - scene.Time) / JumpFlight.transitDuration
            Hud.drawJumpTransit hud renderer.ViewProj position (Quat.forward rotation) progress
        Hud.drawFlight
            hud
            renderer.ViewProj
            (Renderer.aspect renderer)
            camera.Mode
            camera.OpticsActive
            scene.World
            scene.Brains
            sector
            scene.Pickups
            scanElapsed
            scene.Input
            alpha
            position
            rotation
            scene.Wave
            scene.Score
            scene.EnemiesAlive
            (scene.Sortie.Role <> 0)
            scene.School.Step
        if (scene.Sortie.Role = 0 || scene.Blockade.Lifted) && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
            Hud.drawStation hud renderer.ViewProj (Renderer.aspect renderer) (currentSector scene).Outpost position (dockBlocked scene)
            if scene.Trading && scene.School.Step = FlightSchool.Off then
                Hud.drawJumpGates hud renderer.ViewProj (currentSector scene) position
                Hud.drawTraffic hud renderer.ViewProj scene.Traffic position
                Hud.drawWrecks hud renderer.ViewProj sector scene.WreckSalvage position
                Hud.drawSectorOps hud renderer.ViewProj (Renderer.aspect renderer) sector (if sectorOps.Active then None else sectorOps.Current) scene.PortPackets scene.PortLinkTime scene.World.Asteroids position scene.OuterFlight scene.World.Time scene.Poi
                Hud.drawSights hud renderer.ViewProj sector position
                Hud.drawDrift hud renderer.ViewProj (if scene.Trading then DriftStream.orbit sector else None) scene.DriftCentre position
        if scene.Trading && scene.Sector = Blockade.helios then
            let port = (currentSector scene).Outpost.Position
            let berth = port + Quat.rotateVec3 stationOrientation (Vec3(30.5,-12.0,14.7))
            Hud.drawCustoms hud renderer.ViewProj scene.Blockade scene.Sortie position (CapitalFlight.freightSix port berth scene.Sortie.Landing)
        Hud.drawWorldMarkers hud
    | Paused ->
        Hud.drawFlight
            hud
            renderer.ViewProj
            (Renderer.aspect renderer)
            camera.Mode
            camera.OpticsActive
            scene.World
            scene.Brains
            sector
            scene.Pickups
            scanElapsed
            scene.Input
            alpha
            position
            rotation
            scene.Wave
            scene.Score
            scene.EnemiesAlive
            (scene.Sortie.Role <> 0)
            scene.School.Step

        if (scene.Sortie.Role = 0 || scene.Blockade.Lifted) && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
            Hud.drawStation hud renderer.ViewProj (Renderer.aspect renderer) (currentSector scene).Outpost position (dockBlocked scene)
            if scene.Trading && scene.School.Step = FlightSchool.Off then
                Hud.drawJumpGates hud renderer.ViewProj (currentSector scene) position
                Hud.drawTraffic hud renderer.ViewProj scene.Traffic position
                Hud.drawWrecks hud renderer.ViewProj sector scene.WreckSalvage position
                Hud.drawSectorOps hud renderer.ViewProj (Renderer.aspect renderer) sector (if sectorOps.Active then None else sectorOps.Current) scene.PortPackets scene.PortLinkTime scene.World.Asteroids position scene.OuterFlight scene.World.Time scene.Poi
                Hud.drawSights hud renderer.ViewProj sector position
                Hud.drawDrift hud renderer.ViewProj (if scene.Trading then DriftStream.orbit sector else None) scene.DriftCentre position
        if scene.Trading && scene.Sector = Blockade.helios then
            let port = (currentSector scene).Outpost.Position
            let berth = port + Quat.rotateVec3 stationOrientation (Vec3(30.5,-12.0,14.7))
            Hud.drawCustoms hud renderer.ViewProj scene.Blockade scene.Sortie position (CapitalFlight.freightSix port berth scene.Sortie.Landing)
        Hud.drawWorldMarkers hud
        Hud.drawPaused hud (Input.mouseSensitivityPercent scene.Input)
    | Refitting -> () // Die bebilderte, klickbare Werft liegt als HTML über der Szene.
    | Victory
    | GameOver -> Hud.drawGameOver hud
    | PlayingPrologue -> ()

    if scene.ShowHelp && (scene.State = Playing || scene.State = Paused) then
        Hud.drawHelp hud

let private render (scene: Scene) (position: Vec3) (rotation: Quat) (alpha: float) =
    match scene.State, scene.Prologue with
    | PlayingPrologue, Some p ->
        Prologue.render
            scene.Renderer
            scene.Camera
            scene.Sky
            scene.Hud
            scene.Input
            scene.PrologueBatches.Value
            scene.AsteroidBatches.[0].Value
            scene.ExhaustBatch
            scene.EngineHaloBatch
            scene.LaserBatch
            scene.BeamBatch
            scene.VfxRingBatch
            scene.GlowBatch
            scene.DustBatch
            scene.GpuParticles
            p
    | _ -> renderWorld scene position rotation alpha

// -------------------------------------------------------------------------------------
//  Schleife
// -------------------------------------------------------------------------------------

// Das Training teilt die GPU-Ressourcen, aber weder Welt noch Rundenzustand mit der Kampagne.
// Die Menüszene bleibt unverändert. Damit laufen auch Autosave und Missionsdirektor nicht mit.
let mutable private duelSession: Scene option = None

let private resizeHud (hud: Hud) =
    let ratio = min 2.0 (max 1.0 window.devicePixelRatio)
    Hud.resize hud (max 1 (int (hud.Canvas.clientWidth * ratio))) (max 1 (int (hud.Canvas.clientHeight * ratio))) ratio

let private duelScreen (view: Scene) =
    let s = view.Training.Value
    let ui = s.Phase = Duel.Briefing || s.Phase = Duel.Paused || s.Phase = Duel.Debrief
    let input = view.Input
    if ui <> input.UiMode then
        Input.reset input
        input.UiMode <- ui
        if ui then document.exitPointerLock()
        else
            (document.activeElement :?> HTMLElement).blur()
            input.FocusLost <- false
    DuelUi.show s

let private newDuel (menu: Scene) start =
    let s = DuelUi.selection ()
    let fleet = ShipCatalog.create ()
    fleet.Active <- if s.Hull = -1 then 2 else s.Hull
    let view =
        { menu with Training = Some s; World = s.World; Brains = s.Brains; Missiles = s.Weapons.Rack
                    Hud = Hud.create menu.Hud.Canvas; Camera = Camera.create (); Fleet = fleet
                    State = Playing; School = FlightSchool.create (); Sortie = CapitalFlight.create ()
                    Trading = false; Wave = 1; Cargo = TradeSystem.createCargo 0
                    Research = Research.create (); Upgrades = Array.zeroCreate 3; Pickups = Salvage.create ()
                    Trails = EngineTrails.create s.World.Enemies.Length 0; CombatLights = CombatLights.create ()
                    Shake = 0.0; LookBack = false; Time = 0.0; LastTimestamp = -1.0; Accumulator = 0.0 }
    view.Camera.Zoom <- menu.Camera.Zoom
    if s.Hull = -1 then
        view.Camera.ChaseOffset <- Vec3(0.0,5.4,21.0)
        view.Camera.CockpitOffset <- Vec3(0.0,1.05,-3.35)
    else Camera.framePlayer view.Camera s.World.Player
    resizeHud view.Hud
    GpuParticles.clear view.GpuParticles
    Input.reset menu.Input
    menu.Input.LookX <- 0.0
    menu.Input.LookY <- 0.0
    duelSession <- Some view
    (document.getElementById "flight-menu").hidden <- true
    if start then Duel.start s
    Camera.snap view.Camera s.World.Player.Position s.World.Player.Rotation
    duelScreen view

let private duelCommand (menu: Scene) command =
    match command, duelSession with
    | DuelUi.Choose, _ when menu.State = Menu ->
        Sound.unlock menu.Sound
        newDuel menu false
    | DuelUi.Exit, Some _ ->
        duelSession <- None
        (document.getElementById "duel").hidden <- true
        document.exitPointerLock()
        Input.reset menu.Input
        menu.Input.UiMode <- true
        menu.Input.LookX <- 0.0
        menu.Input.LookY <- 0.0
        menu.LastTimestamp <- -1.0
        GpuParticles.clear menu.GpuParticles
        resizeHud menu.Hud
        Hud.clear menu.Hud
        Sound.setMusicCombat menu.Sound false
        Sound.updateEngine menu.Sound false 0.0 0.0
        setState menu Menu
        (document.getElementById "menu-duel").focus()
    | DuelUi.Restart, Some _ -> newDuel menu true
    | DuelUi.Next, Some view ->
        let s = view.Training.Value
        match s.Exercise with
        | Some ex when s.Phase = Duel.Debrief ->
            DuelUi.advance ex.Lesson
            newDuel menu true
        | _ -> ()
    | DuelUi.Launch, Some view ->
        let s = view.Training.Value
        Duel.start s
        Camera.snap view.Camera s.World.Player.Position s.World.Player.Rotation
        view.LastTimestamp <- -1.0
        view.Accumulator <- 0.0
        GpuParticles.clear view.GpuParticles
        duelScreen view
    | DuelUi.Continue, Some view ->
        Duel.resume view.Training.Value
        view.LastTimestamp <- -1.0
        duelScreen view
    | _ -> ()

let private pushWingman (view: Scene) (wing: Wingman.State) alpha =
    let batch = view.HullBatches.[2].Value
    let shared = obj.ReferenceEquals(batch, playerBatch view)
    if not shared then InstanceBatch.clear batch
    let mate = wing.Ship
    if mate.Alive && (view.World.Player.Alive || view.Camera.Mode = Chase) then
        let p = Vec3.lerp mate.PrevPosition mate.Position alpha
        let q = Quat.slerp mate.PrevRotation mate.Rotation alpha
        let flash = mate.HitFlash
        InstanceBatch.push batch p q Vec3.one (0.6+flash) (1.3+flash) (1.08+flash) (flash*0.35)
        for nozzle, radius in PlayerMeshes.hulls.[2].Engines do
            pushEngineHalo view p q nozzle (2.4*radius) 0.1 1.15 0.65
            pushFlame view p q nozzle (0.5+1.6*mate.Controls.Throttle+3.4*mate.Boost) radius 0.1 1.3 0.8
        if mate.ShieldFlash > 0.01 then
            let f = mate.ShieldFlash
            InstanceBatch.push view.ShieldBatch (p+Quat.rotateVec3 q mate.ObbCenter) q (mate.ObbHalf*1.2) (0.2*f) (1.4*f) (0.9*f) 1.0
    if shared then None else Some batch

let private pushDuelMissiles (view: Scene) (weapons: DuelWeapons.State) alpha =
    let batch = view.MissileBatch
    InstanceBatch.clear batch
    let push (m: HomingMissile) hostile =
        if m.Alive then
            let pos = Vec3.lerp m.PrevPosition m.Position alpha
            let scale = Vec3(0.55,0.55,0.55)
            if hostile then InstanceBatch.push batch pos m.Rotation scale 1.4 0.53 0.18 0.4
            else InstanceBatch.push batch pos m.Rotation scale 0.72 1.12 1.38 0.35
    for m in weapons.Rack.Missiles do push m false
    for l in weapons.Launchers do
        push l.Shot.Body true
        if l.Shot.Body.Alive && l.Shot.Diverted then
            InstanceBatch.push view.GlowBatch l.Shot.Decoy view.Camera.Rotation (Vec3(5.5,5.5,5.5)) 1.6 1.1 0.38 1.0

let private renderDuel (view: Scene) alpha =
    let s = view.Training.Value
    let renderer, camera, hud = view.Renderer, view.Camera, view.Hud
    let player = Duel.activePilot s
    let preview = s.Phase = Duel.Briefing
    if Renderer.resize renderer then resizeHud hud
    let position = Vec3.lerp player.PrevPosition player.Position alpha
    let rotation =
        if preview then
            let azimuth = 2.5 + 0.32 * sin (view.Time * 0.35)
            let compact = hud.Width <= 820.0
            let offset = if compact then Vec3(0.0,-0.28,1.0) else Vec3(-0.19 * Renderer.aspect renderer,0.0,1.0)
            let distance = (if compact then 6.8 else 3.0) * max 2.5 player.Radius
            camera.Fov <- 0.82
            camera.Position <- position + offset * distance
            camera.Rotation <- Quat.identity
            Quat.fromAxisAngle Vec3.unitX 0.38 * Quat.fromAxisAngle Vec3.unitY azimuth
        else
            Quat.slerp player.PrevRotation player.Rotation alpha
    let backstep = (1.0 - alpha) * PhysicsStep
    Camera.updateMatrices camera (Renderer.aspect renderer)
    Lights.clearPoints renderer.Lights
    GpuParticles.setClock view.GpuParticles s.World.Time
    EngineTrails.frame view.Trails view.GpuParticles
    if preview then
        let r = player.Radius
        Lights.addPoint renderer.Lights position.X (position.Y + r) (position.Z + r) (r * 4.0) 0.65 0.87 1.0 2.4
        Lights.addPoint renderer.Lights (position.X - r) (position.Y + r) (position.Z - r) (r * 4.0) 1.0 0.6 0.28 2.0
    else
        pushFlashLights view
        CombatLights.push view.CombatLights renderer.Lights s.World.Time
        CombatLights.bolts renderer.Lights s.World s.Brains false false backstep
    pushShips view position rotation alpha
    let wingBatch = if preview then None else s.Wing |> Option.bind (fun wing -> pushWingman view wing alpha)
    if preview then
        for batch in view.EnemyBatches do InstanceBatch.clear batch
    pushParticles view backstep
    pushLasers view backstep
    pushDuelMissiles view s.Weapons alpha
    if not preview then pushDust view
    renderer.VeilDensity <- 0.0
    let struct (near, far) = Universe.haze -1
    renderer.HazeNear <- near
    renderer.HazeFar <- far
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    let hull = playerBatch view
    Renderer.beginShadows renderer position Layout.ShadowRadius
    Renderer.drawShadow renderer hull
    wingBatch |> Option.iter (Renderer.drawShadow renderer)
    for batch in view.EnemyBatches do Renderer.drawShadow renderer batch
    Renderer.endShadows renderer
    SkyBackdrop.draw renderer view.Sky camera 0
    Renderer.draw renderer hull
    wingBatch |> Option.iter (Renderer.draw renderer)
    for batch in view.Outfit.Visible do Renderer.draw renderer batch
    if not preview then
        for batch in view.EnemyBatches do Renderer.draw renderer batch
        Renderer.draw renderer view.DebrisBatch
        Renderer.draw renderer view.DustBatch
        Renderer.draw renderer view.ShieldBatch
        Renderer.draw renderer view.LaserBatch
        Renderer.draw renderer view.MissileBatch
        Renderer.draw renderer view.VfxRingBatch
        Renderer.draw renderer view.VfxStreakBatch
        Renderer.draw renderer view.GlowBatch
    Renderer.draw renderer view.ExhaustBatch
    Renderer.draw renderer view.EngineHaloBatch
    if not preview then
        let v = player.Velocity
        GpuParticles.draw renderer view.GpuParticles camera.View camera.Fov v.X v.Y v.Z
    Renderer.setEffects renderer player.Boost player.HitFlash
    Renderer.endFrame renderer
    Hud.clear hud
    if not preview then
        hud.ViewRotation <- Camera.viewRotation camera
        hud.Muted <- view.Sound.Muted
        DuelUi.prepareHud s view.Input hud
        Hud.drawFlight hud renderer.ViewProj (Renderer.aspect renderer) camera.Mode camera.OpticsActive
            s.World s.Brains 0 view.Pickups -1.0 view.Input alpha position rotation 1 0
            (Duel.remaining s) true FlightSchool.Off
        DuelUi.drawWing s hud renderer.ViewProj alpha
        DuelUi.drawWeapons s hud
        Hud.drawWorldMarkers hud


let private flyDuel (view: Scene) dt =
    let s, input, camera = view.Training.Value, view.Input, view.Camera
    let before = Duel.activePilot s
    let pressed = Input.wasPressed input
    if s.Phase <> Duel.Debrief then
        if pressed GameAction.ToggleCamera then Camera.toggleMode camera
        if pressed GameAction.ToggleOptics then camera.OpticsActive <- not camera.OpticsActive
        if pressed GameAction.ToggleMouseMode then Input.toggleMouseMode input
        if pressed GameAction.InvertPitch then input.InvertPitch <- not input.InvertPitch
        if pressed GameAction.ToggleMute then Sound.toggleMute view.Sound
        if pressed GameAction.MouseSlower || pressed GameAction.MouseFaster then
            Input.adjustMouseSensitivity input (pressed GameAction.MouseFaster)
            Hud.notify view.Hud "MAUS" (string (Input.mouseSensitivityPercent input) + " %") 1.0
        if pressed GameAction.ZoomIn then camera.Zoom <- max 0.6 (camera.Zoom - 0.2)
        if pressed GameAction.ZoomOut then camera.Zoom <- min 2.2 (camera.Zoom + 0.2)
        Duel.capture s input
    view.Accumulator <- min (PhysicsStep * float MaxStepsPerFrame) (view.Accumulator + dt)
    while view.Accumulator >= PhysicsStep do
        Duel.step s input (Camera.steeringGain camera) PhysicsStep
        processEvents view
        for cue in s.Weapons.Cues do
            match cue with
            | DuelWeapons.Locked -> Sound.targetLock view.Sound
            | DuelWeapons.Fired -> Sound.torpedoLaunch view.Sound
            | DuelWeapons.Warning -> Sound.missileAlert view.Sound
            | DuelWeapons.Ejected -> Sound.flareLaunch view.Sound
            | DuelWeapons.Denied -> Sound.uiError view.Sound
            | DuelWeapons.Impact point ->
                Sound.explosionAt view.Sound 0.9 point
                CombatLights.explosion view.CombatLights s.World.Time point 24.0
        Hud.update view.Hud PhysicsStep
        view.Accumulator <- view.Accumulator - PhysicsStep
    let alpha = view.Accumulator / PhysicsStep
    let player = Duel.activePilot s
    if not (obj.ReferenceEquals(player,before)) then
        camera.Mode <- Chase
        Camera.snap camera player.Position player.Rotation
    let rotation = Quat.slerp player.PrevRotation player.Rotation alpha
    let position = Vec3.lerp player.PrevPosition player.Position alpha
    let back = Input.isDown input GameAction.LookBack
    Input.relaxLook input dt
    let speed = Vec3.dot player.Velocity (Quat.forward rotation) / player.CruiseSpeed
    let turn = player.YawRate / player.MaxYawRate
    Camera.followPilot camera position rotation speed turn player.Boost back input.LookX input.LookY (back <> view.LookBack) dt
    view.LookBack <- back
    camera.Jolt <- if view.Shake > 0.01 then Camera.shakeRotation view.Shake s.World.Time else Quat.identity
    view.Shake <- view.Shake * exp (-7.0 * dt)
    duelScreen view

let private frameDuel (menu: Scene) (view: Scene) timestamp =
    let s, input = view.Training.Value, view.Input
    let dt = if view.LastTimestamp < 0.0 then 0.0 else max 0.0 (min 0.1 ((timestamp - view.LastTimestamp) / 1000.0))
    view.LastTimestamp <- timestamp
    let pressed = Input.wasPressed input
    let pause = pressed GameAction.Pause || (s.Wing.IsNone && pressed GameAction.ToggleHelp)
    if s.Phase <> Duel.Briefing && pressed GameAction.LeaveSchool then duelCommand menu DuelUi.Choose
    else
        match s.Phase with
        | Duel.Briefing ->
            view.Time <- view.Time + dt
            if pressed GameAction.Confirm then duelCommand menu DuelUi.Launch
        | Duel.Paused ->
            if pause || pressed GameAction.Confirm then duelCommand menu DuelUi.Continue
        | Duel.Debrief when s.FinishDelay <= 0.0 ->
            if pressed GameAction.Confirm then duelCommand menu (if s.Exercise.IsSome then DuelUi.Next else DuelUi.Restart)
        | Duel.Flying | Duel.Countdown when pause || input.FocusLost ->
            Duel.pause s
            duelScreen view
        | _ ->
            view.Time <- view.Time + dt
            flyDuel view dt
        let live = s.Phase = Duel.Flying
        Sound.setSceneMode view.Sound (if live then 1 elif s.Phase = Duel.Paused then 2 else 0)
        Sound.setListener view.Sound view.Camera.Position view.Camera.Rotation
        Sound.setMusicCombat view.Sound live
        let pilot = Duel.activePilot s
        Sound.updateEngine view.Sound live pilot.Controls.Throttle pilot.Boost
        view.Graphics.Frame(live, dt * 1000.0)
        renderDuel view (view.Accumulator / PhysicsStep)
    Input.endFrame input


let private initializeFlight () : Scene option =
    try
        let scene = createScene ()
        DuelUi.attach (duelCommand scene)
        refreshSaveSlots scene
        scene.Camera.Zoom <- System.Math.Max(0.6, System.Math.Min(2.2, loadSetting ZoomKey 1.0))
        let menu = document.getElementById "flight-menu"
        setState scene States.menu
        scene.Input.UiMode <- true
        menu.addEventListener ("keydown", fun e ->
            let key = unbox<KeyboardEvent> e
            if document.activeElement.tagName = "BUTTON" && (key.key = "Enter" || key.code = "Space") then e.stopPropagation())
        (document.getElementById "menu-launch").addEventListener ("click", fun _ -> scene.Input.Clicked <- true)
        (document.getElementById "menu-new-game").addEventListener ("click", fun _ -> startPrologue scene)
        (document.getElementById "menu-prologue").addEventListener ("click", fun _ -> startPrologue scene)
        (document.getElementById "prologue-skip").addEventListener ("click", fun _ ->
            match scene.Prologue with
            | Some p -> Prologue.skip p
            | None -> ())
        (document.getElementById "prologue-skip-opening").addEventListener ("click", fun _ ->
            match scene.Prologue with
            | Some p -> Prologue.skipOpening p
            | None -> ())
        (document.getElementById "prologue-trigger-jump").addEventListener ("click", fun _ ->
            match scene.Prologue with
            | Some p -> Prologue.triggerEmergencyTest p
            | None -> ())
        (document.getElementById "school-skip").addEventListener ("click", fun _ -> scene.Input.Pressed.[int GameAction.LeaveSchool] <- 1uy)
        (document.getElementById "school-replay").addEventListener ("click", fun _ ->
            if scene.State = Refitting && canTrain scene then
                departShop scene
                Input.reset scene.Input
                beginSchool scene)
        (document.getElementById "menu-combat").addEventListener ("click", fun _ -> scene.Input.Pressed.[int GameAction.StartCombat] <- 1uy)
        (document.getElementById "open-star-map").addEventListener ("click", fun _ -> openStarMap scene)
        (document.getElementById "menu-saves").addEventListener ("click", fun _ -> scene.Saves.Action <- "open")
        // Mausempfindlichkeit schon im Hauptmenue: startet mit dem Wert des juengsten
        // Spielstands; ein bewegter Regler gilt danach auch beim Fortsetzen.
        let slider = document.getElementById "menu-sensitivity"
        let sliderValue = document.getElementById "menu-sensitivity-value"
        scene.ResumeJson |> Option.iter (fun json ->
            match GameSave.decode json with
            | Ok data -> scene.Input.MouseSensitivity <- data.Settings.Sensitivity
            | Error _ -> ())
        let showSensitivity () =
            let percent = Input.mouseSensitivityPercent scene.Input
            slider?value <- string percent
            sliderValue.textContent <- string percent + " %"
        showSensitivity ()
        slider.addEventListener ("input", fun _ ->
            Input.setMouseSensitivityPercent scene.Input (int (float (string slider?value)))
            scene.SensitivityOverride <- true
            showSensitivity ())
        let audioPrefixes = [| "audio-"; "save-audio-" |]
        let audioChannels = [| "master"; "sfx"; "radio"; "ambience" |]
        let syncAudioUi () =
            let vols = Sound.getVolumes scene.Sound
            for prefix in audioPrefixes do
                let voice = document.getElementById (prefix + "voice") :?> HTMLInputElement
                voice.``checked`` <- Sound.autoRadioVoice scene.Sound
                for i in 0 .. audioChannels.Length - 1 do
                    let pct = int (round (vols.[i] * 100.0))
                    let el = document.getElementById (prefix + audioChannels.[i])
                    let outEl = document.getElementById (prefix + audioChannels.[i] + "-value")
                    if not (isNull el) then el?value <- string pct
                    if not (isNull outEl) then outEl.textContent <- string pct + " %"
        syncAudioUi ()
        for prefix in audioPrefixes do
            let voice = document.getElementById (prefix + "voice") :?> HTMLInputElement
            voice.addEventListener ("change", fun _ ->
                Sound.setAutoRadioVoice scene.Sound voice.``checked``
                syncAudioUi ())
            for i in 0 .. audioChannels.Length - 1 do
                let el = document.getElementById (prefix + audioChannels.[i])
                if not (isNull el) then
                    el.addEventListener ("input", fun _ ->
                        let vols = Sound.getVolumes scene.Sound
                        vols.[i] <- System.Math.Max(0.0, System.Math.Min(1.0, float (string el?value) / 100.0))
                        Sound.setVolumes scene.Sound vols.[0] vols.[1] vols.[2] vols.[3]
                        syncAudioUi ())
            let testBtn = document.getElementById (prefix + "test")
            if not (isNull testBtn) then
                testBtn.addEventListener ("click", fun _ ->
                    Sound.unlock scene.Sound
                    Sound.tradeConfirm scene.Sound)
        menu.addEventListener ("keydown", fun e ->
            let key = unbox<KeyboardEvent> e
            if key.code = "Enter" || key.code = "Space" then e.stopPropagation())
        let flush () =
            if scene.SaveRetryDelay <= 0.0 && (scene.FlightChanged || scene.SaveDirty) then saveFlight scene "auto"
        window.addEventListener("pagehide", fun _ -> flush ())
        document.addEventListener("visibilitychange", fun _ ->
            if document?visibilityState = "hidden" then
                DockContact.leave scene.Contact
                flush ()
            elif scene.State = Refitting && not scene.Saves.Visible && not (StarMap.visible ()) then
                DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None))
        Some scene
    with ex ->
        // Klartext statt schwarzem Bildschirm, falls WebGL2 fehlt oder ein Shader bricht.
        let box = document.getElementById "error"
        box.textContent <- ex.Message
        box.removeAttribute "hidden"
        console.error ex
        None

let private scene =
    if Bench.requested () then
        try Bench.start (unbox<HTMLCanvasElement> (document.getElementById "gl-canvas"))
        with ex ->
            let box = document.getElementById "error"
            box.textContent <- ex.Message
            box.removeAttribute "hidden"
            console.error ex
        None
    else initializeFlight ()

#if DEBUG
// Nur im Watch-Modus (npm run dev): Szene fuer Tests in der Browser-Konsole.
window?spaceEngine <- scene
#endif

/// Haelt den requestAnimationFrame-Callback als einmal erzeugtes Funktionsobjekt.
/// Wuerde `frame` direkt uebergeben, erzeugte Fable in jedem Frame eine neue Closure.
type private Loop =
    { mutable Callback: float -> unit }

let private loop: Loop = { Callback = ignore }

/// Aktualisiert die Statistikzeile des HUD viermal pro Sekunde.
let private updateStats (scene: Scene) (dt: float) =
    scene.FrameCounter <- scene.FrameCounter + 1
    scene.StatTimer <- scene.StatTimer + dt

    if not scene.ShowStats then
        scene.FrameCounter <- 0
        scene.StatTimer <- 0.0
    elif scene.StatTimer >= 0.25 then
        let renderer = scene.Renderer
        let fps = int (float scene.FrameCounter / scene.StatTimer + 0.5)
        scene.FrameCounter <- 0
        scene.StatTimer <- 0.0

        Hud.setStats
            scene.Hud
            (string fps
             + " FPS   "
             + string renderer.DrawCalls
             + " Draw-Calls   "
             + string renderer.InstancesDrawn
             + " Instanzen   "
             + GraphicsQuality.label scene.Graphics.Tier
             + " " + string (int (round (renderer.RenderScale * 100.0))) + " %   "
             + (if renderer.Post.Msaa then "MSAA " + string renderer.Post.MsaaSamples + "x" else "MSAA aus")
             + (if renderer.ShadowsOn then "   Schatten an" else "   Schatten aus"))

let private frame (timestamp: float) =
    match scene with
    | Some menu when duelSession.IsSome ->
        frameDuel menu duelSession.Value timestamp
        window.requestAnimationFrame loop.Callback |> ignore
    | Some scene ->
        let input = scene.Input
        let world = scene.World
        let ship = world.Player
        // dt deckeln, damit ein Tab-Wechsel keinen Zeitsprung erzeugt
        let elapsed =
            if scene.LastTimestamp < 0.0 then
                0.0
            else
                System.Math.Max(0.0, (timestamp - scene.LastTimestamp) / 1000.0)
        let dt = System.Math.Min(0.1, elapsed)

        scene.LastTimestamp <- timestamp
        if Input.wasPressed input GameAction.OpenStarMap then openStarMap scene
        let mapVisible = StarMap.visible ()
        if not mapVisible then scene.StateTime <- scene.StateTime + dt

        // ---- 1. Eingabe-Flanken: gehoeren zum Frame, nicht zum Physikschritt ----
        let confirm = Input.wasPressed input GameAction.Confirm || input.Clicked

        let saveUiHandled = mapVisible || processSaveUi scene
        match scene.State with
        | _ when saveUiHandled -> ()
        | Menu ->
            if Input.wasPressed input GameAction.StartCombat then handleSaveAction scene "newcombat" "" false
            elif confirm then
                match scene.ResumeJson with
                | Some json -> loadFlight scene json
                | None -> startPrologue scene
        | PlayingPrologue ->
            match scene.Prologue with
            | Some p ->
                if Input.wasPressed input GameAction.LeaveSchool then
                    Prologue.skip p
                elif p.Phase = Opening && (confirm || Input.wasPressed input GameAction.Fire) then
                    Prologue.skipOpening p
            | None -> finishPrologue scene
        | Playing ->
            if ship.Alive then
                let wheel = Input.takeWheelThrottle input
                if wheel <> 0.0 then
                    ship.Controls.Throttle <- System.Math.Max(0.0, System.Math.Min(1.0, ship.Controls.Throttle + wheel))
                let full = Input.wasPressed input GameAction.ThrottleFull
                let zero = Input.wasPressed input GameAction.ThrottleZero
                if full then ship.Controls.Throttle <- 1.0
                if zero then ship.Controls.Throttle <- 0.0

                // Tempo angleichen: Der Schub folgt dem erfassten Ziel, bis der Pilot
                // selbst regelt oder das Ziel verschwindet.
                let target = scene.Hud.Target
                let hasTarget = target >= 0 && target < world.Enemies.Length && world.Enemies.[target].Alive
                if Input.wasPressed input GameAction.MatchSpeed then
                    if scene.MatchSpeed then
                        scene.MatchSpeed <- false
                        Sound.uiClick scene.Sound
                        Hud.notify scene.Hud "TEMPO FREI" "Der Schub bleibt auf dem letzten Wert stehen." 2.0
                    elif hasTarget then
                        scene.MatchSpeed <- true
                        Sound.uiClick scene.Sound
                        Hud.notify scene.Hud "TEMPO ANGEGLICHEN" "Der Schub folgt dem erfassten Ziel. Jede eigene Schubeingabe löst die Kopplung." 3.0
                    else
                        Sound.uiError scene.Sound
                        Hud.notify scene.Hud "KEIN ZIEL" "Tempo angleichen braucht ein erfasstes Ziel." 2.0
                elif scene.MatchSpeed then
                    let manual = wheel <> 0.0 || full || zero || Input.throttleChange input <> 0.0 || Input.isDown input GameAction.Brake
                    if manual || not hasTarget then
                        scene.MatchSpeed <- false
                    else
                        ship.Controls.Throttle <- System.Math.Min(1.0, Vec3.length world.Enemies.[target].Velocity / ship.CruiseSpeed)
            else
                scene.MatchSpeed <- false

            // Esc gibt die Maus frei, Alt+Tab nimmt den Fokus: beides haelt den Flug an.
            if Input.wasPressed input GameAction.Pause || input.FocusLost then
                scene.SaveDirty <- true
                Sound.uiClick scene.Sound
                setState scene States.paused
            elif scene.School.Step <> FlightSchool.Off && Input.wasPressed input GameAction.LeaveSchool then
                endSchool scene
                Hud.notify scene.Hud "KESTREL · FREIER FLUG" "Am Handelsdock kannst du die Flugschule erneut starten." 3.0
            elif Input.wasPressed input GameAction.OpenShop && ship.Alive then
                if scene.Sortie.Role <> 0 then
                    recoverSortie scene (if scene.Blockade.Lifted then "Orlov hat die erste Lieferung quittiert. Der Verkehr nach Helios läuft wieder." else "Zurück in Helios. Der Bomber wird neu bestückt. Bereits getroffene Ziele bleiben beschädigt.")
                else openShop scene
            elif ship.Alive && Input.wasPressed input GameAction.GhostPulse && PilotSkills.pulse scene.Pilot then
                scene.SaveDirty <- true
                Sound.ecmJam scene.Sound
                Hud.notify scene.Hud "GEISTER-PROTOKOLL" "Drohnenfeuer für 3 s gestört · Feindliche Schildregeneration für 8 s blockiert." 3.0
        | Paused ->
            Input.takeWheelThrottle input |> ignore
            if Input.wasPressed input GameAction.Pause || Input.wasPressed input GameAction.Confirm || input.Clicked then
                Sound.uiClick scene.Sound
                setState scene States.playing
        | Refitting ->
            if scene.Shop.TabChanged then
                scene.Shop.TabChanged <- false
                Sound.uiClick scene.Sound
            match scene.Shop.FreightDesk.Request with
            | Some action ->
                scene.Shop.FreightDesk.Request <- None
                handleFreight scene action
            | None -> ()
            match scene.Shop.Shipyard.Request with
            | Some order ->
                scene.Shop.Shipyard.Request <- None
                refitShip scene order
            | None -> ()
            match scene.Skills.Request with
            | Some (branch, rank) ->
                scene.Skills.Request <- None
                learnSkill scene branch rank
            | None -> ()
            match scene.ResearchUi.Request with
            | Some req ->
                scene.ResearchUi.Request <- None
                handleResearch scene req
            | None -> ()
            let purchase =
                if Input.wasPressed input GameAction.BuyTurret then 0
                elif Input.wasPressed input GameAction.UpgradeWeapon then 1
                elif Input.wasPressed input GameAction.UpgradeShield then 2
                elif Input.wasPressed input GameAction.UpgradeHull then 3
                else scene.Shop.Purchase
            scene.Shop.Purchase <- -1
            if purchase >= 0 then buyEquipment scene purchase
            let addonPurchase = scene.Shop.AddonPurchase
            scene.Shop.AddonPurchase <- -1
            if addonPurchase >= 0 then buyAddon scene addonPurchase
            let tradeAction = scene.Shop.TradeAction
            scene.Shop.TradeAction <- -1
            if tradeAction >= 0 then trade scene tradeAction
            let repairAction = scene.Shop.RepairAction
            scene.Shop.RepairAction <- -1
            if repairAction > 0 then repairHull scene repairAction
            let travelAction = scene.Shop.TravelAction
            scene.Shop.TravelAction <- -1
            if scene.Yard.Request.IsSome then
                let request = scene.Yard.Request.Value
                scene.Yard.Request <- None
                yardAction scene request
            elif travelAction >= 0 then travel scene travelAction
            elif scene.Shop.Advance then
                scene.Shop.Advance <- false
                advanceSector scene
            elif scene.Shop.Depart || Input.wasPressed input GameAction.Confirm || Input.wasPressed input GameAction.OpenShop then
                scene.Shop.Depart <- false
                departShop scene
        | Victory ->
            if confirm && scene.StateTime > 1.0 then openSaves scene
        | GameOver ->
            // Kurze Sperre, damit ein noch gedrueckter Feuerknopf nicht sofort neu startet
            if confirm && scene.StateTime > 1.0 then
                match (readSlot "auto").Json |> Option.orElse scene.ResumeJson with
                | Some json -> loadFlight scene json
                | None -> chooseStartShip scene scene.Trading

        let wraithFlight =
            match scene.State, scene.Prologue with
            | PlayingPrologue, Some p -> p.Phase = Battle
            | _ -> false
        if not saveUiHandled && ((scene.State = Playing && ship.Alive) || wraithFlight) && Input.wasPressed input GameAction.ToggleOptics then
            scene.Camera.OpticsActive <- not scene.Camera.OpticsActive
            Sound.uiClick scene.Sound

        if not saveUiHandled && Input.wasPressed input GameAction.ToggleCamera then
            Camera.toggleMode scene.Camera
            Sound.uiClick scene.Sound
            scene.SaveDirty <- canSave scene

        if not saveUiHandled && (scene.State = Playing || scene.State = Paused || wraithFlight) then
            if Input.wasPressed input GameAction.ToggleMouseMode then
                Input.toggleMouseMode input
                Sound.uiClick scene.Sound
                if scene.State = Playing then
                    if input.HoldStick then
                        Hud.notify scene.Hud "MAUS · HALTEN" "Der Stick bleibt stehen. Maus zur Mitte zurückführen oder X zum Zentrieren." 3.0
                    else
                        Hud.notify scene.Hud "MAUS · WISCHEN" "Der Stick federt nach jeder Bewegung zur Mitte zurück." 3.0
            if not wraithFlight && Input.wasPressed input GameAction.ToggleStats then
                scene.ShowStats <- not scene.ShowStats
                if not scene.ShowStats then Hud.setStats scene.Hud ""
            if not wraithFlight && Input.wasPressed input GameAction.ToggleHelp then
                scene.ShowHelp <- not scene.ShowHelp
            if Input.wasPressed input GameAction.ToggleShadows then
                let on = scene.Graphics.ToggleShadows()
                if scene.State = Playing then
                    Hud.notify scene.Hud (if on then "SCHATTEN AN" else "SCHATTEN AUS") "F4 schaltet die Sonnenschatten um." 2.0
            // Kameraabstand der Verfolgerperspektive in Stufen
            if Input.wasPressed input GameAction.ZoomIn then
                scene.Camera.Zoom <- System.Math.Max(0.6, scene.Camera.Zoom - 0.2)
                saveSetting ZoomKey scene.Camera.Zoom
            if Input.wasPressed input GameAction.ZoomOut then
                scene.Camera.Zoom <- System.Math.Min(2.2, scene.Camera.Zoom + 0.2)
                saveSetting ZoomKey scene.Camera.Zoom
            let slower = Input.wasPressed input GameAction.MouseSlower
            let faster = Input.wasPressed input GameAction.MouseFaster
            if slower <> faster then
                Input.adjustMouseSensitivity input faster
                Sound.uiClick scene.Sound
                scene.SaveDirty <- canSave scene || scene.State = Paused
                if scene.State = Playing then
                    Hud.notify scene.Hud "MAUS · EMPFINDLICHKEIT" (string (Input.mouseSensitivityPercent input) + " % (Komma / Punkt)") 1.6

        if not saveUiHandled && Input.wasPressed input GameAction.InvertPitch then
            input.InvertPitch <- not input.InvertPitch
            scene.SaveDirty <- canSave scene

        if not saveUiHandled && Input.wasPressed input GameAction.ToggleMute then
            Sound.toggleMute scene.Sound
            DockContact.onMuteChanged scene.Contact
            scene.Hud.Muted <- scene.Sound.Muted
            scene.SaveDirty <- canSave scene

        if not saveUiHandled && scene.State <> PlayingPrologue && Input.wasPressed input GameAction.CycleTarget then
            if Hud.cycleTarget scene.Hud world.Enemies then
                Sound.targetLock scene.Sound

        if not saveUiHandled && scene.State = Playing && Input.wasPressed input GameAction.TargetNearest then
            if Hud.targetNearest scene.Hud world.Enemies ship.Position then
                Sound.targetLock scene.Sound

        // Kontinuierlicher Triebwerksklang, Sektor-Ambience & 3D-Hoerer im aktiven Flug
        let engineActive =
            match scene.State with
            | Playing -> ship.Alive
            | _ -> false

        let curSector = currentSector scene
        let mutable gateProx = 0.0
        if engineActive && scene.Trading && scene.School.Step = FlightSchool.Off then
            for gate in curSector.Gates do
                gateProx <- max gateProx (Universe.gateProximity gate ship.Position)
            if gateProx <= 0.3 then scene.JumpNotifiedSector <- -1
            if gateProx > 0.45 && scene.Sortie.Role = 0 && scene.JumpNotifiedSector <> sectorIndex scene then
                scene.JumpNotifiedSector <- sectorIndex scene
                Sound.jumpReady scene.Sound

        if engineActive then
            if not scene.PrevBoostLocked && scene.BoostLocked then Sound.boostEmpty scene.Sound
            elif scene.PrevBoostLocked && not scene.BoostLocked then Sound.boostReady scene.Sound
            scene.PrevBoostLocked <- scene.BoostLocked
            if scene.PrevOverdrive <= 0.0 && ship.Overdrive > 0.0 then Sound.overdriveOn scene.Sound
            scene.PrevOverdrive <- ship.Overdrive
            let shieldUp = ship.Shield > 0.0
            if scene.PrevShieldUp && not shieldUp then Sound.shieldBreak scene.Sound
            if scene.PrevShieldDelay > 0.0 && ship.ShieldDelay <= 0.0 && ship.Shield < ship.MaxShield then
                Sound.shieldRecharge scene.Sound
            scene.PrevShieldUp <- shieldUp
            scene.PrevShieldDelay <- ship.ShieldDelay
            if scene.Trading && not scene.UpgradeNotified && not scene.Wallet.TurretOwned && scene.Wallet.Credits >= 350 && scene.School.Step = FlightSchool.Off then
                scene.UpgradeNotified <- true
                Sound.upgradeReady scene.Sound
        else
            scene.PrevBoostLocked <- scene.BoostLocked
            scene.PrevOverdrive <- ship.Overdrive
            scene.PrevShieldUp <- ship.Shield > 0.0
            scene.PrevShieldDelay <- ship.ShieldDelay

        let outpostKind =
            match curSector.Outpost.Kind with
            | MiningDepot -> 0 | Refinery -> 1 | OrbitalYard -> 2
            | ResearchRelay -> 3 | FrontierBazaar -> 4 | FleetDock -> 5
        Sound.setListener scene.Sound scene.Camera.Position scene.Camera.Rotation
        Sound.setFlightContext scene.Sound scene.Fleet.Active scene.Fleet.Kit (sectorIndex scene) (scene.Camera.Mode = Cockpit) outpostKind gateProx (scene.World.Customs.IsSome)
        let sceneMode =
            match scene.State with
            | Playing when mapVisible -> 2
            | Playing -> 1
            | Paused -> 2
            | Refitting -> 3
            | Menu | Victory | GameOver | PlayingPrologue -> 0
        Sound.setSceneMode scene.Sound sceneMode
        let musicInCombat =
            match scene.State, scene.Prologue with
            | PlayingPrologue, _ -> false
            | Playing, _ ->
                scene.School.Step = FlightSchool.Off
                && ((scene.Phase = Fighting && (scene.World.Enemies |> Array.exists (fun e -> e.Alive)))
                    || (scene.Sortie.Role <> 0 && not scene.Blockade.Lifted))
            | _ -> false
        Sound.setMusicCombat scene.Sound musicInCombat
        let aetherTrafficNear =
            scene.Traffic.Contacts
            |> Array.exists (function
                | Some c ->
                    let m = Traffic.models.[int c.Class]
                    m.Aether && Vec3.distanceSq ship.Position c.Position <= 780.0 * 780.0
                | None -> false)
        let musicAetherPresent =
            match scene.State, scene.Prologue with
            | PlayingPrologue, _ -> false
            | Playing, _ ->
                scene.School.Step = FlightSchool.Off
                && ((currentSector scene).Id = "morgenlicht-bastion"
                    || scene.World.Customs.IsSome
                    || aetherTrafficNear)
            | _ -> false
        Sound.setMusicAether scene.Sound musicAetherPresent
        let thrust = if ship.Controls.Brake then 0.0 else ship.Controls.Throttle
        Sound.updateEngine scene.Sound (engineActive && not mapVisible) thrust ship.Boost

        // ---- 2. Simulation mit festem Zeitschritt (steht in der Pause) ----
        let simulate =
            match scene.State with
            | _ when scene.Saves.Visible || mapVisible -> false
            | Menu | Paused | Refitting | Victory | PlayingPrologue -> false
            | _ -> true

        if simulate then
            scene.Accumulator <- scene.Accumulator + dt
            let mutable steps = 0

            while scene.Accumulator >= PhysicsStep && steps < MaxStepsPerFrame do
                scene.Time <- scene.Time + PhysicsStep
                match scene.State with
                | Playing ->
                    if ship.Alive then
                        applyPlayerInput scene input ship PhysicsStep
                | _ -> ()

                if FlightSchool.onRange scene.School.Step then
                    FlightSchool.guideTarget scene.School.Step world.Time world.Enemies.[0]
                elif pirateEncounter scene && scene.Phase = Fighting then
                    AI.raid world scene.Brains scene.Cargo PhysicsStep
                    if scene.State = Playing then FleetDefense.update world scene.Brains scene.Defense
                else AI.update world scene.Brains PhysicsStep
                if scene.State = Playing && not (FlightSchool.onRange scene.School.Step) then
                    Turret.update world scene.Turret (scene.Wallet.TurretOwned && scene.Sortie.Role <> CapitalFlight.Bomber) PhysicsStep
                    if scene.DaaTurrets.Length > 0 then Turret.updateBattery world scene.DaaTurrets PhysicsStep
                    if scene.Sortie.Role <> CapitalFlight.Bomber && scene.School.Step = FlightSchool.Off && Input.wasPressed input GameAction.LaunchTorpedo then
                        let reserveBefore = scene.Missiles.Reserve
                        match Missiles.tryLaunch world scene.Missiles scene.Hud.Target with
                        | Ok _ ->
                            if scene.Missiles.Reserve <> reserveBefore then scene.SaveDirty <- true
                            Sound.torpedoLaunch scene.Sound
                            scene.Hud.RewardText <- "ABFANGRAKETE GESTARTET"
                            scene.Hud.RewardTime <- 1.4
                        | Error msg when msg <> "" ->
                            Sound.uiError scene.Sound
                            scene.Hud.RewardText <- msg
                            scene.Hud.RewardTime <- 1.8
                        | Error _ -> ()
                    let impacts = Missiles.update world scene.Missiles PhysicsStep
                    for impact in impacts do
                        if impact.HitEnemy then
                            Sound.torpedoImpact scene.Sound
                            Hud.confirmHit scene.Hud false
                        else
                            Sound.explosionAt scene.Sound 0.9 impact.Position
                        CombatLights.explosion scene.CombatLights world.Time impact.Position 24.0
                    syncMissileRack scene
                    scene.Hud.MissileAmmo <- scene.Missiles.Ammo
                    scene.Hud.MissileCapacity <- scene.Missiles.Capacity
                    scene.Hud.MissileReload <- scene.Missiles.ReloadTimer / max 1.0 scene.Missiles.ReloadInterval
                    scene.Hud.ScannerAddon <- Economy.hasAddon scene.Wallet Economy.AddonSalvageScanner
                    scene.CountermeasureCooldown <- max 0.0 (scene.CountermeasureCooldown - PhysicsStep)
                    if Economy.hasAddon scene.Wallet Economy.AddonCountermeasures && scene.CountermeasureCooldown <= 0.0 && ship.Alive && ship.Shield <= 0.0 && scene.PrevShieldUp then
                        ship.Shield <- min ship.MaxShield 30.0
                        ship.ShieldFlash <- 1.0
                        scene.CountermeasureCooldown <- 22.0
                        Hud.notify scene.Hud "TÄUSCHKÖRPER AKTIV" "+30 Notfallschild · Zielerfassung gestört" 2.4
                        Sound.refit scene.Sound
                    if ship.ShieldDelay > 0.0 then scene.NaniteTimer <- 6.0
                    else scene.NaniteTimer <- max 0.0 (scene.NaniteTimer - PhysicsStep)
                    if Economy.hasAddon scene.Wallet Economy.AddonHullNanites && scene.NaniteTimer <= 0.0 && ship.Alive && ship.Hull < ship.MaxHull then
                        ship.Hull <- min ship.MaxHull (ship.Hull + 2.5 * PhysicsStep)
                    scene.ReflectorCooldown <- max 0.0 (scene.ReflectorCooldown - PhysicsStep)
                    if Research.has scene.Research Research.PhaseReflector && ship.Alive && ship.Controls.Boost && not scene.PrevBoostDown && scene.ReflectorCooldown <= 0.0 then
                        let cleared = Physics.clearEnemyBolts world ship.Position 45.0
                        let beams = BeamCombat.reflect world
                        if cleared + beams > 0 then
                            scene.ReflectorCooldown <- 12.0
                            ship.ShieldFlash <- 0.9
                            let message =
                                if beams = 0 then sprintf "%d feindliche Bolzen abgelenkt" cleared
                                elif beams = 1 then "Strahl unterbrochen"
                                else sprintf "%d Strahlen unterbrochen" beams
                            Hud.notify scene.Hud "PHASEN-REFLEKTOR" message 1.8
                            Sound.refit scene.Sound
                    scene.PrevBoostDown <- ship.Controls.Boost
                // Das Wanderfeld folgt seiner Bahn, auch während eines Gefechts.
                if scene.Trading then
                    match DriftStream.orbit scene.Sector with
                    | Some orbit -> DriftStream.steer orbit world.Asteroids PhysicsStep
                    | None -> ()
                Physics.step world PhysicsStep
                updatePoiCrossing scene
                updateGateCrossing scene
                if scene.State = Playing && scene.Sortie.Role <> CapitalFlight.Bomber then
                    let baseRadius = if PilotSkills.level scene.Pilot 0 >= 1 then 85.0 else Salvage.MagnetRadius
                    let radius =
                        baseRadius + ShipCatalog.magnetBonus scene.Fleet.Kit +
                        (if Economy.hasAddon scene.Wallet Economy.AddonSalvageScanner then 40.0 else 0.0) +
                        Research.bonusMagnet scene.Research
                    let collected = Salvage.collectCargo scene.Pickups ship scene.Cargo radius PhysicsStep
                    let goods =
                        [ for i in 0 .. collected.Length - 1 do
                            if collected.[i] > 0 then
                                yield "+" + string collected.[i] + " " + TradeSystem.commodities.[i].Name.ToUpperInvariant() ]
                    if not (List.isEmpty goods) then
                        scene.Hud.RewardText <- String.concat " · " goods
                        scene.Hud.RewardTime <- 2.5
                        Sound.cargoPickup scene.Sound
                scene.Accumulator <- scene.Accumulator - PhysicsStep
                steps <- steps + 1

            if scene.Accumulator >= PhysicsStep then
                scene.Accumulator <- scene.Accumulator % PhysicsStep

            // ---- 3. + 4. Ereignisse und Wave-System ----
            let simulatedTime = float steps * PhysicsStep
            processEvents scene
            updateWaves scene simulatedTime
            if scene.State = Playing then updateSortie scene simulatedTime
            if scene.State = Playing && scene.School.Step <> FlightSchool.Off then
                if ship.Alive then advanceSchool scene
            elif scene.State = Playing && not (tryRecoverWreck scene simulatedTime) && not (tryScanPoi scene) then updateArchiveScan scene simulatedTime

            if scene.State = Playing && ship.Alive && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
                let outpost = (currentSector scene).Outpost
                match Universe.evaluateDocking outpost ship.Position (dockBlocked scene) with
                | Approaching _ -> Sound.stationComm scene.Sound outpost.Id 0
                | ReadyToDock _ -> Sound.stationComm scene.Sound outpost.Id 1
                | BlockedByCombat _ -> Sound.stationComm scene.Sound outpost.Id 2
                | TooFar _ -> Sound.resetStationComm scene.Sound outpost.Id
            if scene.State = Playing && ship.Alive && scene.School.Step = FlightSchool.Off then
                if scene.Trading && not scene.Hud.InCombat && scene.Hud.RadioTime <= 0.0 && List.isEmpty scene.RadioPending then
                    match Seizure.sites.[scene.Sector] with
                    | Some site ->
                        match Seizure.transmission site scene.World.Time simulatedTime ship.Position with
                        | Some (callsign,text,faction) ->
                            Hud.showRadio scene.Hud callsign text faction 0.0 5.0
                            scene.RadioTimer <- max scene.RadioTimer 5.5
                        | None -> ()
                    | None -> ()
                    if scene.Sortie.Role = 0 && scene.Hud.RadioTime <= 0.0 && not scene.OuterCallHeard then
                        let site = OuterRoutes.sites.[scene.Sector]
                        let nearRelay = Vec3.distanceSq ship.Position site.Relay < 470. * 470.
                        if nearRelay || OuterRoutes.nearSite scene.Sector ship.Position then
                            Hud.showRadio scene.Hud site.Guide OuterRoutes.workRadio.[scene.Sector] 0 0. 6.5
                            scene.OuterCallHeard <- true
                            scene.RadioTimer <- max scene.RadioTimer 7.
                    if scene.Sortie.Role = 0 && scene.Hud.RadioTime <= 0.0 then
                        let watch = Attendance.watch scene.Watch.Seed scene.World.Time
                        match Attendance.cue scene.Watch watch scene.Sector ship.Position with
                        | Some cue ->
                            let pan = if cue.Reply then -0.28 else 0.18
                            let audio = Sound.playFactionRadio scene.Sound cue.Clip pan (not cue.Reply)
                            if audio >= 0. then
                                let duration = max (float cue.Text.Length * 0.05 + 2.0) (audio + 0.45)
                                Hud.showRadio scene.Hud cue.Callsign cue.Text 1 pan duration
                                scene.RadioTimer <- max scene.RadioTimer (duration + 0.6)
                                scene.Watch <- {scene.Watch with Heard=cue.Id}
                                scene.SaveDirty <- true
                        | None -> ()
                let playRadioLine (line: RadioLine) =
                    let audioDur = Sound.playFactionRadio scene.Sound line.AudioKey line.Pan line.CleanFilter
                    if audioDur < 0.0 then None
                    else
                        let displayDur = max 3.8 (if audioDur > 0.0 then audioDur + 0.55 else float line.Text.Length * 0.055 + 1.5)
                        Hud.showRadio scene.Hud line.Callsign line.Text (RadioChatter.factionTag line.Faction) line.Pan displayDur
                        Some displayDur
                match scene.RadioPending with
                | nextLine :: rest ->
                    scene.RadioPendingDelay <- scene.RadioPendingDelay - simulatedTime
                    if scene.RadioPendingDelay <= 0.0 then
                        match playRadioLine nextLine with
                        | Some dur ->
                            scene.RadioPending <- rest
                            scene.RadioPendingDelay <- if List.isEmpty rest then 0.0 else dur + 0.45
                        | None -> scene.RadioPendingDelay <- 0.75
                | [] ->
                    scene.RadioTimer <- scene.RadioTimer - simulatedTime
                    if scene.RadioTimer <= 0.0 then
                        let cur = currentSector scene
                        let aetherNear =
                            scene.World.Customs.IsSome
                            || cur.Id = "morgenlicht-bastion"
                            || cur.Id = "kepler-yard"
                            || cur.Id = "slag-refinery"
                            || scene.World.Enemies.Length > 0
                        let ctx: RadioContext =
                            { SectorId = cur.Id
                              Act = StoryRadio.act scene.World.Pilot
                              AetherNear = aetherNear
                              CombatActive = scene.Hud.InCombat }
                        match RadioChatter.pick ctx (Array.ofList scene.RadioRecent) (System.Random().NextDouble()) with
                        | Some ex when ex.Lines.Length > 0 ->
                            scene.RadioRecent <- (ex.Id :: scene.RadioRecent) |> List.truncate 6
                            scene.RadioPending <- Array.toList ex.Lines
                            scene.RadioPendingDelay <- 0.0
                            scene.RadioTimer <- 24.0 + System.Random().NextDouble() * 18.0
                        | _ -> scene.RadioTimer <- 16.0
            Hud.update scene.Hud simulatedTime
            if canSave scene then scene.FlightChanged <- true

        scene.SaveRetryDelay <- max 0.0 (scene.SaveRetryDelay - elapsed)
        if scene.State = Refitting && not scene.Saves.Visible && not mapVisible then
            let before = DockContact.heard scene.Contact
            DockContact.update scene.Contact
            if before <> DockContact.heard scene.Contact then scene.SaveDirty <- true
        if canSave scene then
            scene.SaveTimer <- scene.SaveTimer + elapsed
            if scene.SaveRetryDelay <= 0.0 && (scene.SaveDirty || (scene.SaveTimer >= 20.0 && scene.FlightChanged)) then
                saveFlight scene "auto"

        // Separater Simulationspfad für den spielbaren Prolog „NULL-SIGNATUR“
        if scene.State = PlayingPrologue && not saveUiHandled then
            match scene.Prologue with
            | Some p ->
                Prologue.captureInput p input
                scene.Accumulator <- scene.Accumulator + dt
                let mutable pSteps = 0
                while scene.Accumulator >= PhysicsStep && pSteps < MaxStepsPerFrame do
                    Prologue.stepControlled p input scene.Camera PhysicsStep
                    scene.Accumulator <- scene.Accumulator - PhysicsStep
                    pSteps <- pSteps + 1
                if scene.Accumulator >= PhysicsStep then
                    scene.Accumulator <- scene.Accumulator % PhysicsStep
                Prologue.playAudioCues p scene.Sound
                scene.Input.UiMode <- p.Phase <> Battle
                if scene.Input.UiMode && input.PointerLocked then document.exitPointerLock()
                Input.relaxLook input dt
                Prologue.updateCameraWithLook p scene.Camera dt (Input.isDown input GameAction.LookBack) input.LookX input.LookY
                Prologue.syncUi p scene.Input
                if Prologue.isDone p then
                    finishPrologue scene
            | None -> finishPrologue scene

        // Menüs bleiben animiert; Kampfzeit und Aufrüstungswahl bleiben eingefroren.
        if not simulate then
            scene.Hud.Time <- scene.Hud.Time + dt

        // ---- 5. Darstellung zwischen letztem und aktuellem Physikzustand interpolieren ----
        let alpha = scene.Accumulator / PhysicsStep
        let position = Vec3.lerp ship.PrevPosition ship.Position alpha
        let rotation = Quat.slerp ship.PrevRotation ship.Rotation alpha

        if simulate then
            // Heckblick (H halten): Die Kamera dreht sich um die Hochachse des Schiffs.
            let lookBack = scene.State = Playing && ship.Alive && Input.isDown input GameAction.LookBack
            let behind = if lookBack then rotation * Quat.fromAxisAngle Vec3.unitY System.Math.PI else rotation
            Input.relaxLook input dt
            let speed = if ship.Alive then Vec3.dot ship.Velocity (Quat.forward rotation) / max 0.01 ship.CruiseSpeed else 0.0
            let turn = if ship.Alive then ship.YawRate / max 0.01 ship.MaxYawRate else 0.0
            Camera.followPilot scene.Camera position rotation speed turn ship.Boost lookBack input.LookX input.LookY (lookBack <> scene.LookBack) dt
            scene.LookBack <- lookBack
            if scene.Camera.Mode = Chase then keepCameraOutOfRock scene

            // Kamerawackeln als kleine Drehung: klingt exponentiell ab und haeuft sich
            // nicht auf, weil es nur in die Darstellung (View) eingeht.
            if scene.Shake > 0.01 then
                scene.Camera.Jolt <- Camera.shakeRotation scene.Shake scene.Time
                scene.Shake <- scene.Shake * exp (-7.0 * dt)
            else
                scene.Shake <- 0.0
                scene.Camera.Jolt <- Quat.identity

        scene.Graphics.Frame((scene.State = Playing), elapsed * 1000.0)
        // Qualitaetsstufe -> Partikel- und Lichtbudget (reine Zuweisungen).
        GpuParticles.setBudget scene.GpuParticles scene.Graphics.Preset.Particles
        Lights.setBudget scene.Renderer.Lights scene.Graphics.Preset.PointLights

        updateStats scene elapsed
        if scene.State <> Menu then
            render scene position rotation alpha
        Input.endFrame input
        window.requestAnimationFrame loop.Callback |> ignore
    | None -> ()

if Option.isSome scene then
    loop.Callback <- frame
    window.requestAnimationFrame loop.Callback |> ignore
