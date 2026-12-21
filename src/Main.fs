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
      /// Lieferketten: Nachkommastellen der Lager, Umschlagtakt, Not und Streik (SupplyChains).
      mutable Economy: EconomyState
      mutable Sortie: CapitalFlightState
      mutable School: FlightSchoolState
      mutable Fleet: HangarFleet
      mutable SovereignWarningArmed: bool
      mutable Prologue: PrologueState option
      /// Aufwach-Szene auf Kestrel zwischen Prolog und Schiffswahl.
      mutable Wake: WakeState option
      /// Der Prolog läuft als Beginn eines neuen Flugs (sonst endet er im Menü).
      mutable PrologueNewGame: bool
      /// Gefechtsbilanz des Prologs bis zum Start des neuen Flugs.
      mutable PendingOrigin: string option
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
      mutable Marauders: Marauders.Log
      mutable Lookout: int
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
      Squadron: Squadron.State
      Pickups: ResizeArray<MineralPickup>
      Sound: SoundEngine
      Input: InputState
      Camera: Camera
      World: World
      Brains: AiBrain[]
      mutable Defense: FleetDefense.State
      // --- Batches (je ein Draw-Call) ---
      HullBatches: Lazy<InstanceBatch>[]
      SimulatorWraith: Lazy<InstanceBatch>
      Emblem: ShipEmblem
      Outfit: OutfitVisuals
      DeckCargoBatches: InstanceBatch[]
      EnemyBatches: InstanceBatch[]
      EnemySurfaces: MeshData[]
      CrystalBatch: InstanceBatch
      StationBatches: Lazy<InstanceBatch>[]
      CivilStations: (CivilStations.Site * Lazy<CivilStations.View>)[][]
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
      MissileTrailBatch: InstanceBatch
      AsteroidBatches: Lazy<InstanceBatch[]>[]
      WreckBatches: Lazy<(WreckSite * InstanceBatch)[]>[]
      AsteroidFrustum: FrustumPlanes
      DebrisBatch: InstanceBatch
      HullFragments: InstanceBatch
      Sky: SkyBackdrop
      DustBatch: InstanceBatch
      ExhaustBatch: InstanceBatch
      EngineHaloBatch: InstanceBatch
      ShieldBatch: InstanceBatch
      LaserBatch: InstanceBatch
      Hardware: WeaponVisuals.Hardware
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
                if index = NordermuendLayout.sector then
                    batch.Material <- -3.0
                    batch.Shininess <- 82.0
                    batch.Specular <- 0.58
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
    let hullBatches = PlayerMeshes.models |> Array.map (hullBatch 70.0 0.6)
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
          PrologueNewGame = false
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
          SimulatorWraith = hullBatch 56.0 0.42 StealthWingMeshes.wraith
          Emblem = ShipEmblem.create renderer
          Outfit = OutfitVisuals.create renderer
          DeckCargoBatches = Array.init (DeckCargo.sealedIndex + 1) (fun i ->
              let geometry = if i = DeckCargo.sealedIndex then ProceduralMeshes.sealedFreight () else ProceduralMeshes.deckPackage TradeSystem.commodities.[i].Id
              Renderer.createBatch renderer (Renderer.createMesh renderer geometry) DeckCargo.haulerMounts.Length Opaque)
          EnemyBatches = enemyBatches
          EnemySurfaces = enemySurfaces
          CrystalBatch = Renderer.createBatch renderer crystalMesh Salvage.Capacity Opaque
          StationBatches = stationBatches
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

type private KeplerVisuals =
    { LaunchHull: InstanceBatch
      HellingZug: InstanceBatch
      Morgenstern: InstanceBatch
      Unit00: InstanceBatch
      EichkursHoop: InstanceBatch
      MagnetRing: InstanceBatch
      NullArch: InstanceBatch
      GateHelios: InstanceBatch
      GateDrift: InstanceBatch
      GateMorgen: InstanceBatch
      DrehstuhlRotor: InstanceBatch
      TugEscort: InstanceBatch
      BuildRib: InstanceBatch
      WaagschaleBeam: InstanceBatch
      DruckprobeShutter: InstanceBatch
      TargetDisc: InstanceBatch }

let mutable private keplerVisuals : KeplerVisuals option = None

let private getKeplerVisuals (renderer: Renderer) =
    match keplerVisuals with
    | Some v -> v
    | None ->
        let make mesh cap = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap Opaque
        let v =
            { LaunchHull = make (KeplerSites.launchHullMesh ()) 1
              HellingZug = make (KeplerSites.hellingZugMesh ()) 1
              Morgenstern = make (KeplerSites.morgensternMesh ()) 1
              Unit00 = make (KeplerSites.unit00Mesh ()) 1
              EichkursHoop = make (KeplerSites.hoopMesh 70. 4.2 (MeshColor.rgb 0.16 0.90 0.56) (MeshColor.rgb 0.92 0.98 1.0)) 1
              MagnetRing = make (KeplerSites.hoopMesh 26. 2.6 (MeshColor.rgb 0.12 0.86 1.0) (MeshColor.metal 0.70 0.50 0.19)) 3
              NullArch = make (KeplerSites.nullArchMesh ()) 7
              GateHelios = make (KeplerSites.gateFrameMesh (MeshColor.metal 0.54 0.22 0.10) (MeshColor.rgb 1.0 0.52 0.14)) 1
              GateDrift = make (KeplerSites.gateFrameMesh (MeshColor.rgb 0.10 0.42 0.42) (MeshColor.rgb 0.12 0.94 0.96)) 1
              GateMorgen = make (KeplerSites.gateFrameMesh (MeshColor.rgb 0.80 0.79 0.74) (MeshColor.rgb 0.95 0.82 0.48)) 1
              DrehstuhlRotor = make (KeplerSites.drehstuhlRotorMesh ()) 1
              TugEscort = make (KeplerSites.tugEscortMesh ()) 4
              BuildRib = make (KeplerSites.buildRibMesh ()) 6
              WaagschaleBeam = make (KeplerSites.waagschaleBeamMesh ()) 1
              DruckprobeShutter = make (KeplerSites.druckprobeShutterMesh ()) 2
              TargetDisc = make (KeplerSites.targetDiscMesh ()) 5 }
        keplerVisuals <- Some v
        v

type private NordermuendVisuals =
    { FloodDoor: InstanceBatch
      GantryCrane: InstanceBatch
      Container: InstanceBatch
      BarrierGate: InstanceBatch
      SurgeWave: InstanceBatch
      LockLeaf: InstanceBatch
      PilotLead: InstanceBatch
      ConvoyBarge: InstanceBatch
      DunklesLot: InstanceBatch
      ClockHand: InstanceBatch }

let mutable private nordermuendVisuals : NordermuendVisuals option = None

let private getNordermuendVisuals (renderer: Renderer) =
    match nordermuendVisuals with
    | Some v -> v
    | None ->
        let make (mesh: MeshData) cap blend =
            let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap blend
            if blend = Opaque then
                b.Material <- -3.0
                b.Shininess <- 86.0
                b.Specular <- 0.62
            b
        let v =
            { FloodDoor = make (NordermuendSites.floodDoorMesh ()) 2 Opaque
              GantryCrane = make (NordermuendSites.gantryCraneMesh ()) 6 Opaque
              Container = make (NordermuendSites.containerMesh ()) 6 Opaque
              BarrierGate = make (NordermuendSites.barrierGateMesh ()) 6 Opaque
              SurgeWave = make (NordermuendSites.surgeWaveMesh ()) 1 Additive
              LockLeaf = make (NordermuendSites.lockLeafMesh ()) 4 Opaque
              PilotLead = make (NordermuendSites.pilotLeadMesh ()) 1 Opaque
              ConvoyBarge = make (NordermuendSites.convoyBargeMesh ()) 2 Opaque
              DunklesLot = make (NordermuendSites.dunklesLotMesh ()) 1 Opaque
              ClockHand = make (NordermuendSites.clockHandMesh ()) 4 Opaque }
        nordermuendVisuals <- Some v
        v

let private snapshot (scene: Scene) =
    let run =
        { Trading = scene.Trading; SectorId = (currentSector scene).Id; Wave = scene.Wave
          CourseTarget = scene.CourseTarget; CourseVia = scene.CourseVia
          WreckSalvage = if scene.WreckSalvage.IsEmpty then None else Some (scene.WreckSalvage |> Map.toArray |> Array.map snd)
          SalvagedMissiles = if scene.Missiles.Reserve > 0 then Some scene.Missiles.Reserve else None
          WreckVoices = if WreckVoices.saved () <> 0 then Some (WreckVoices.saved ()) else None
          PortPackets = if scene.PortPackets = 0 then None else Some scene.PortPackets
          OuterFlight = if scene.Trading then Some scene.OuterFlight else None
          Marauders = if scene.Trading then Some scene.Marauders else None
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
          Economy = if scene.Trading then Some scene.Economy else None
          Sortie = if scene.Trading then Some scene.Sortie else None
          Fleet = Some scene.Fleet
          Origin = if scene.Trading then KestrelWake.current () else None
          Discovery = if scene.Trading && (Discovery.saved ()).Length > 0 then Some (Discovery.saved ()) else None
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
    scene.Trading && scene.Sortie.Role = 0 && not (FlightSchool.onRange scene.School.Step) &&
    not (Marauders.engaged scene.Marauders)

let private tacticalFlight (scene: Scene) =
    scene.School.Step = FlightSchool.Off && scene.Sortie.Role = 0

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

let private spawnEnemyAt (scene: Scene) index position =
    let world = scene.World
    let enemy, brain = world.Enemies.[index], scene.Brains.[index]
    let role = (encounterRoles scene).[index]
    let level = if scene.Trading then (currentSector scene).DangerLevel - 1 else scene.Wave - 1
    EnemyProfiles.configureForFaction enemy role level (not scene.Trading || scene.Sortie.Role <> 0)
    brain.Role <- role
    Ship.reset enemy position (Quat.lookRotation (world.Player.Position - position) Vec3.unitY)
    AI.reset brain enemy world.Player.Position
    PilotPersonality.campaign brain.Personality role world.SectorIndex index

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

    spawnEnemyAt scene index position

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
        // Gütsel: Ein neuer Einsatz ist erst ein unklares Signal; Titel und Entfernung bringt die Peilung.
        if Discovery.signalNamed op then
            Hud.notify scene.Hud op.Title (op.Detail + " · " + string (int (Vec3.distance op.Position ship.Position)) + " m") 6.0
        else
            Hud.notify scene.Hud "UNKLARES SIGNAL" (Discovery.signalSense op + " · Nase darauf halten zum Peilen") 6.0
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

/// Die stillen Kontakte starten von ihren Liegeplätzen. Ist inzwischen ein Brocken
/// dorthin gedriftet, weichen sie senkrecht aus. Kein Verbrauch des Welt-Zufalls.
let private springAmbush (scene: Scene) index (site: Marauders.Hideout) =
    let world = scene.World
    let positions =
        site.Berths |> Array.choose (fun berth ->
            let rec clear step =
                let dy = float ((step + 1) / 2) * (if step % 2 = 0 then -42. else 42.)
                let p = berth + Vec3.up * dy
                if Vec3.distanceSq p world.Player.Position > 90. * 90. &&
                   isFreeSpace world.Asteroids p.X p.Y p.Z 24. then Some p
                elif step < 12 then clear (step + 1)
                else None
            clear 0)
    if positions.Length = site.Roster.Length then
        scene.Marauders <- Marauders.engage scene.Marauders index
        scene.Lookout <- -1
        scene.Patrol <- site.Roster
        scene.Spawned <- positions.Length
        Array.iteri (spawnEnemyAt scene) positions
        scene.EnemiesAlive <- scene.Spawned
        scene.SpawnTimer <- 0.
        scene.Phase <- States.fighting
        scene.SaveDirty <- true
        Hud.notify scene.Hud "MARAUDER · FRAKTIONSLOS"
            (sprintf "%d bewaffnete Umbauten bei %s. Weit abdrehen oder die Gruppe stellen." scene.Spawned site.Name) 5.
        Sound.waveStart scene.Sound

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
    else
        let previous = scene.Lookout
        let index = Marauders.lookout sector scene.Marauders previous pos
        scene.Lookout <- index
        if index >= 0 then
            let site = (Marauders.sites sector).[index]
            if Marauders.triggers site scene.World.Player then springAmbush scene index site
            elif previous <> index then
                if Situations.isTarget scene.Economy sector index then
                    Hud.notify scene.Hud "RESTWÄRME · ZIEL DER LAGE"
                        (site.Name + " · Hier liegen die Räuber aus dem Hafenfunk. Wer sie stellt, erhält die Dankprämie.") 4.5
                else
                    Hud.notify scene.Hud "RESTWÄRME · KEINE KENNUNG"
                        (site.Name + " · Mehrere kalte Antriebe. Ein Arbeitslicht blinkt. Weiträumig umfliegen.") 4.5
                Sound.scannerPing scene.Sound
        if scene.Phase = Salvaging && Vec3.distance pos (currentSector scene).Outpost.Position < Universe.reach sector then
            updateSectorOps scene dt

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
    Squadron.reset scene.Squadron scene.World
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

let private heliosBlockaded (scene: Scene) = scene.Blockade.Started && not scene.Blockade.Lifted

/// Torfrachter gesperrter Linien warten am Tor (WIRTSCHAFT_2601AE.md, Stufe 4). arrived: Der Spieler ist
/// eben in den Sektor gekommen, Wartende stehen schon dort.
let private holdGateFreighters (scene: Scene) arrived =
    Traffic.hold scene.Traffic.Holds scene.Sector scene.World.Time (Situations.gateHolds scene.Economy scene.Sector) arrived

/// Streiks und Dankprämien kommen als Meldung, Lagen als Hafenfunk. Der Hafenfunk reiht sich
/// in die Funkwarteschlange ein und verdrängt keine andere Meldung.
let private announceEconomy (scene: Scene) (events: SituationEvent list) =
    for event in events do
        match event with
        | Labour (StrikeBegan m) ->
            Hud.notify scene.Hud "STREIK" (Universe.sectors.[m].Outpost.Name + " · Der Schichtbund legt die Arbeit nieder, bis Rationen, Medizin und Luft wieder reichen.") 6.0
        | Labour (StrikeEnded m) ->
            Hud.notify scene.Hud "STREIK BEENDET" (Universe.sectors.[m].Outpost.Name + " · Die Schicht fährt wieder an.") 5.0
        | Thanked (market, credits, reason) ->
            Economy.earn scene.Wallet credits true
            scene.TradeProfit <- scene.TradeProfit + float credits
            Hud.notify scene.Hud (sprintf "DANKPRÄMIE · +%d CR" credits) (Universe.sectors.[market].Outpost.Name + " · " + reason) 5.0
            Sound.tradeProfit scene.Sound
        | _ -> ()
        match event with
        | Labour _ -> ()
        | _ -> scene.SaveDirty <- true
        match Situations.radio event with
        | Some (callsign, text, aether) ->
            let line =
                { Faction = (if aether then RadioFaction.Aether else RadioFaction.Civilian)
                  Callsign = callsign; Text = text; AudioKey = ""; Pan = 0.0; CleanFilter = aether }
            scene.RadioPending <- scene.RadioPending @ [ line ]
        | None -> ()
    if events |> List.exists (function Began _ | Ended _ -> true | _ -> false) then holdGateFreighters scene false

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
    Squadron.reset scene.Squadron scene.World
    scene.OuterFlight <- { scene.OuterFlight with Engaged = false }
    scene.Marauders <- Marauders.finish scene.Marauders
    scene.Lookout <- -1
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
    // Marktwissen: Am Dock hält der Spieler die Kurse fest, auch nach jedem eigenen Handel.
    if scene.Trading && scene.State = Refitting then MarketKnowledge.note scene.Economy scene.Markets (sectorIndex scene)
    let training = document.getElementById "school-replay"
    if canTrain scene then training.removeAttribute "hidden" else training.setAttribute ("hidden","")
    (document.getElementById "open-star-map").hidden <- not scene.Trading
    SkillUi.refresh scene.Skills scene.Pilot true
    ResearchUi.refresh scene.ResearchUi scene.Research (currentSector scene).Id scene.Pilot.Relics scene.Wallet scene.Cargo scene.Trading
    DockContact.refreshArchive scene.Contact scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
    let terms = tradeTerms scene
    Shop.refresh scene.Shop terms scene.Wallet scene.Upgrades scene.Cargo scene.Markets.[sectorIndex scene] (currentSector scene).Outpost (canAdvance scene) scene.Fleet
    Shop.refreshEconomy scene.Shop scene.Trading (Situations.report scene.Economy (heliosBlockaded scene) scene.Markets (sectorIndex scene))
    Shop.refreshRepair scene.Shop terms scene.Wallet scene.Cargo scene.World.Player (currentSector scene).Outpost
    let trained = PilotSkills.level scene.Pilot 2 >= 1
    ShipyardUi.refreshEquipment scene.Fleet scene.Upgrades trained scene.Research
    ShipyardUi.refresh scene.Shop.Shipyard scene.Fleet scene.Cargo scene.Wallet.Credits (currentSector scene).Outpost.HasUpgrades scene.Trading scene.Upgrades trained scene.Research
    FreightUi.refresh scene.Shop.FreightDesk scene.Cargo (sectorIndex scene) scene.Trading terms scene.Blockade.EscortPort scene.Wallet.Credits
        (if scene.Trading then Freight.lineOffers scene.Economy scene.Markets (sectorIndex scene) else [||])
    (document.getElementById "route-hint").hidden <- scene.Trading && scene.Cargo.Freight.IsSome
    let origin = sectorIndex scene
    let nextPort = StarMap.nextPort origin scene.CourseTarget scene.CourseVia
    Shop.refreshRoutes scene.Shop terms scene.Wallet scene.Cargo scene.Markets origin scene.Trading scene.TradeProfit scene.Blockade nextPort scene.Economy
    BlockadeUi.refresh scene.Yard scene.Blockade scene.Trading origin scene.Wallet scene.Cargo scene.Markets

let private openStarMap (scene: Scene) skills =
    if (scene.Trading || (skills && scene.State = Refitting)) && scene.World.Player.Alive && not scene.Saves.Visible && not (StarMap.visible ())
       && (scene.State = Playing || scene.State = Paused || scene.State = Refitting) then
        let docked = scene.State = Refitting
        let dockPort = if docked then Some (currentSector scene).Outpost.Id else None
        SkillUi.refresh scene.Skills scene.Pilot docked
        DockContact.openArchive scene.Contact dockPort scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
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
                DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
                refreshShop scene
            else DockContact.leave scene.Contact
        let watch = Attendance.watch scene.Watch.Seed scene.World.Time
        let pin id =
            scene.Poi <- { scene.Poi with Pinned = id }
            scene.SaveDirty <- true
        StarMap.show skills scene.Trading ShipCatalog.hulls.[scene.Fleet.Active] scene.Sector scene.Cargo
            (if scene.Trading then MarketKnowledge.view scene.Economy scene.Markets (sectorIndex scene) else scene.Markets) (fun () -> tradeTerms scene) scene.Blockade (Situations.chart scene.Economy) watch scene.CourseTarget scene.CourseVia setCourse scene.Poi pin close

let private applyPlayerStats (scene: Scene) =
    Research.applyLoadout scene.Research scene.World.Player scene.Upgrades scene.Pilot scene.Fleet

let private syncMissileRack (scene: Scene) =
    scene.Missiles.Mounts <- MissileVisuals.mounts scene.Fleet.Active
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
    if scene.Trading then MarketKnowledge.note scene.Economy scene.Markets (sectorIndex scene)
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
        applyPlayerStats scene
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

/// Lebenszyklus der Orte (Discovery): bemerken, peilen, benennen, vermessen.
let private movingContact (scene: Scene) sector =
    if sector = 1 then Some (HeatRules.leadCrucible scene.Time)
    elif sector = EchoLayout.sector then Some (EchoCycle.courier scene.Time)
    elif sector = ThetaLayout.sector then Some (ThetaCycle.probe scene.Time)
    elif sector = KeplerLayout.sector then Some (KeplerRules.unit00GuidePos scene.Time)
    elif sector = NordermuendLayout.sector then Some (let p, _, _ = NordermuendCycle.convoyPose scene.Time in p)
    else scene.DriftCentre

let private updateDiscovery (scene: Scene) dt scan =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let echoActive = active && scene.Sector = EchoLayout.sector
    let keplerActive = active && scene.Sector = KeplerLayout.sector
    let nordermuendActive = active && scene.Sector = NordermuendLayout.sector
    let thetaActive = active && scene.Sector = ThetaLayout.sector
    if not thetaActive && scene.Hud.Theta.IsSome then
        scene.Hud.Theta <- None
        ThetaRules.reset ()
    if not echoActive then
        if scene.Hud.EchoActive then EchoRules.reset ()
        scene.Hud.EchoActive <- false
    if not keplerActive then
        scene.Hud.KeplerActive <- false
        scene.Hud.KeplerTelescope <- ""
        scene.Hud.KeplerFrost <- 0.0
        scene.Hud.KeplerGlint <- 0.0
    if not nordermuendActive then
        scene.Hud.NordermuendActive <- false
        scene.Hud.NordermuendWaveFlash <- false
        scene.Hud.NordermuendNote <- ""
        scene.Hud.NordermuendContractTitle <- ""
    if active then
        let offer = if sectorOps.Active || sectorOps.Sector <> scene.Sector then None else sectorOps.Current
        if Discovery.updateSignal offer ship.Position (Quat.forward ship.Rotation) dt then
            match offer with
            | Some op ->
                scene.SaveDirty <- true
                Sound.scannerPing scene.Sound
                Hud.notify scene.Hud op.Title (op.Detail + " · " + string (int (Vec3.distance op.Position ship.Position)) + " m") 5.0
            | None -> ()
        let forward = Quat.forward ship.Rotation
        let mutable receipt = ""
        let giveData amount extra message =
            if message <> "" || amount > 0 then
                scene.SaveDirty <- true
                let loaded = TradeSystem.loadSalvage scene.Cargo CommodityId.NavData amount
                let credit = (amount-loaded)*35
                scene.Wallet.Credits <- scene.Wallet.Credits + extra + credit
                receipt <-
                    if amount = 0 then message
                    else
                        let prefix = if message = "" then "" else message + " · "
                        if credit = 0 then sprintf "%s%d Nav-Daten geladen" prefix loaded
                        else sprintf "%s%d NAV geladen · Rest für %d CR verkauft" prefix loaded credit
                Sound.scannerPing scene.Sound
        let events, consumed =
            if echoActive then
                let effect = EchoRules.update ship.Position ship.Velocity scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan
                scene.Hud.EchoActive <- true
                scene.Hud.EchoNote <- effect.Note
                scene.Hud.EchoWarning <- effect.Warning
                scene.Hud.EchoTime <- scene.Time
                ship.Shield <- max 0. (min ship.MaxShield (ship.Shield + effect.Shield * dt))
                ship.Hull <- min ship.MaxHull (ship.Hull + effect.Hull * dt)
                ship.Position <- ship.Position + Vec3.unitZ * (effect.CarryZ * dt)
                if effect.Outlier then
                    Hud.showRadio scene.Hud "BOJENWART NACHHALL" "Der Verstärker ist durch. Ein Umlauf ohne Spitzen. Die Patrouille sendet ihre Flugpläne jetzt dreifach." 0 0. 9.
                giveData effect.NavData effect.Extra effect.Message
                Discovery.updateEcho ship.Position forward scene.Time dt effect.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "stimmen-schuerfer" <> Sending), effect.Consumed
            elif thetaActive then
                let effect = ThetaRules.update ship.Position ship.Velocity scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan
                scene.Hud.Theta <- Some effect
                scene.Hud.ThetaTime <- scene.Time
                if effect.Shield <> 0. then
                    ship.Shield <- max 0. (min ship.MaxShield (ship.Shield + effect.Shield * dt))
                if effect.Hull > 0. then ship.Hull <- min ship.MaxHull (ship.Hull + effect.Hull * dt)
                ship.Velocity <- ship.Velocity + effect.Pull * dt
                giveData effect.NavData effect.Extra effect.Message
                Discovery.updateTheta ship.Position forward scene.Time dt effect.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "baender-horchpod" <> Sending), effect.Consumed
            elif keplerActive then
                let hasPhase = Research.has scene.Research Research.PhaseRailgun
                let hasMirror = Research.has scene.Research Research.TradeMatrix
                // Live-Treffer eigener Laser-/Railgun-Bolzen an Frost-Siegeln, Platten, Prismen & UNIT-00
                let lasers = scene.World.Lasers
                let mutable li = lasers.Count - 1
                while li >= 0 do
                    if lasers.Team.[li] = byte Team.Player then
                        let o = li * LaserPool.Stride
                        let hitPos = Vec3(float lasers.Data.[o], float lasers.Data.[o + 1], float lasers.Data.[o + 2])
                        let smsg, scr, sti, snav, _ = KeplerRules.registerShot hitPos hasPhase scene.Time
                        if smsg <> "" then
                            lasers.Data.[o + 10] <- 0.0f
                            scene.SaveDirty <- true
                            scene.Wallet.Credits <- scene.Wallet.Credits + scr
                            if sti > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap sti |> ignore
                            if snav > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData snav |> ignore
                            Sound.scannerPing scene.Sound
                            receipt <- smsg
                    li <- li - 1
                let tiHave = TradeSystem.quantityOf scene.Cargo CommodityId.TitaniumScrap
                let coreHave = TradeSystem.quantityOf scene.Cargo CommodityId.PlasmaCores
                let kfx = KeplerRules.update ship.Position ship.Velocity scene.Time dt hasMirror hasPhase tiHave coreHave scan
                scene.Hud.KeplerActive <- true
                scene.Hud.KeplerScan <- KeplerRules.ScanStress
                scene.Hud.KeplerNote <- kfx.Note
                scene.Hud.KeplerWarning <- kfx.Warning
                scene.Hud.KeplerFrost <- kfx.Frost
                scene.Hud.KeplerGlint <- kfx.Glint
                scene.Hud.KeplerPass <- KeplerRules.hasFlag KeplerRules.BitPassActive
                scene.Hud.KeplerTime <- scene.Time
                scene.Hud.KeplerIced <- KeplerRules.LaserIced && not hasPhase
                scene.Hud.KeplerTelescope <- kfx.TelescopeHint
                // Echte Vereisung im Eis-Drydock: bremst die eigene Feuerrate auf 1 Schuss/s (außer Phasen-Railgun).
                if KeplerRules.LaserIced && not hasPhase && ship.FireCooldown > 0.0 && ship.FireCooldown < 1.0 then
                    ship.FireCooldown <- 1.0
                if kfx.WarningFlash then
                    ship.ShieldFlash <- 1.0
                    scene.Hud.DamageFlash <- max scene.Hud.DamageFlash 0.55
                if kfx.Shield <> 0.0 then
                    ship.Shield <- max 0.0 (min ship.MaxShield (ship.Shield + kfx.Shield))
                if kfx.ShieldOvercharge > 0.0 then
                    ship.Shield <- min (ship.MaxShield * 1.25) (max ship.Shield (ship.MaxShield + kfx.ShieldOvercharge))
                if kfx.OverdriveBonus > 0.0 then
                    ship.Overdrive <- max ship.Overdrive kfx.OverdriveBonus
                if kfx.HullRepair > 0.0 then
                    ship.Hull <- min ship.MaxHull (ship.Hull + kfx.HullRepair * dt)
                if Vec3.lengthSq kfx.Impulse > 1e-4 then
                    ship.Velocity <- ship.Velocity + kfx.Impulse * dt
                if kfx.GlideBoost then
                    ship.Velocity <- ship.Velocity * (1.0 + 0.08 * dt)
                if kfx.ConsumeTitanium > 0 then
                    let idxTi = int CommodityId.TitaniumScrap
                    scene.Cargo.Quantities.[idxTi] <- max 0 (scene.Cargo.Quantities.[idxTi] - kfx.ConsumeTitanium)
                if kfx.ConsumeCores > 0 then
                    let idxCore = int CommodityId.PlasmaCores
                    scene.Cargo.Quantities.[idxCore] <- max 0 (scene.Cargo.Quantities.[idxCore] - kfx.ConsumeCores)
                if kfx.Credits > 0 || kfx.Titanium > 0 || kfx.Cores > 0 || kfx.FuelCells > 0 || kfx.NavData > 0 then
                    scene.SaveDirty <- true
                    scene.Wallet.Credits <- scene.Wallet.Credits + kfx.Credits
                    if kfx.Titanium > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap kfx.Titanium |> ignore
                    if kfx.Cores > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.PlasmaCores kfx.Cores |> ignore
                    if kfx.FuelCells > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.FuelCells kfx.FuelCells |> ignore
                    if kfx.NavData > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData kfx.NavData |> ignore
                    Sound.cargoPickup scene.Sound
                if kfx.RadioText <> "" then
                    Hud.showRadio scene.Hud kfx.RadioCall kfx.RadioText 0 0.0 (max 7.0 (float kfx.RadioText.Length / 16.0))
                if kfx.Message <> "" then
                    receipt <- kfx.Message
                Discovery.updateKepler ship.Position forward scene.Time dt kfx.Survey (KeplerRules.unit00GuidePos scene.Time), kfx.Consumed
            elif nordermuendActive then
                let nfx = NordermuendRules.update ship.Position ship.Velocity scene.Time dt ship.Controls.Fire ship.Controls.Boost scan (PilotSkills.level scene.Pilot 0 >= 1)
                scene.Hud.NordermuendActive <- true
                scene.Hud.NordermuendTime <- scene.Time
                scene.Hud.NordermuendNote <- nfx.Note
                scene.Hud.NordermuendWarning <- nfx.Warning
                scene.Hud.NordermuendStatus <- nfx.StatusText
                scene.Hud.NordermuendStatusColor <- NordermuendRules.statusColor ()
                scene.Hud.NordermuendHandlot <- nfx.HandlotActive
                scene.Hud.NordermuendDrift <- nfx.HandlotVec
                scene.Hud.NordermuendWaveFlash <- nfx.WaveFlash
                match NordermuendRules.ActiveContract with
                | Some c ->
                    scene.Hud.NordermuendContractTitle <- c.Title
                    scene.Hud.NordermuendContractDetail <- c.Detail
                    scene.Hud.NordermuendContractLeft <- c.Deadline - scene.Time
                | None ->
                    scene.Hud.NordermuendContractTitle <- ""
                    scene.Hud.NordermuendContractDetail <- ""
                    scene.Hud.NordermuendContractLeft <- 0.0
                if Vec3.lengthSq nfx.Drift > 1e-4 then
                    ship.Position <- ship.Position + nfx.Drift * dt
                if Vec3.lengthSq nfx.Impulse > 1e-4 then
                    ship.Velocity <- ship.Velocity + nfx.Impulse * dt
                if nfx.ShieldDelta <> 0.0 then
                    ship.Shield <- max 0.0 (min ship.MaxShield (ship.Shield + nfx.ShieldDelta))
                if nfx.BoostFill then
                    ship.Boost <- min 1.0 (ship.Boost + 0.55 * dt)
                if nfx.HornCue then Sound.capitalHornAt scene.Sound ship.Position
                if nfx.BellCue then Sound.scannerPing scene.Sound
                if nfx.WaveFlash then
                    ship.ShieldFlash <- 0.9
                    scene.Hud.DamageFlash <- max scene.Hud.DamageFlash 0.35
                if nfx.Credits > 0 || nfx.Ore > 0 || nfx.Titanium > 0 || nfx.Cores > 0 || nfx.FuelCells > 0
                   || nfx.Consumer > 0 || nfx.Electronics > 0 || nfx.NavData > 0 then
                    scene.SaveDirty <- true
                    scene.Wallet.Credits <- scene.Wallet.Credits + nfx.Credits
                    if nfx.Ore > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.CryoOre nfx.Ore |> ignore
                    if nfx.Titanium > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap nfx.Titanium |> ignore
                    if nfx.Cores > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.PlasmaCores nfx.Cores |> ignore
                    if nfx.FuelCells > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.FuelCells nfx.FuelCells |> ignore
                    if nfx.Consumer > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.ConsumerGoods nfx.Consumer |> ignore
                    if nfx.Electronics > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.Electronics nfx.Electronics |> ignore
                    if nfx.NavData > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData nfx.NavData |> ignore
                    Sound.cargoPickup scene.Sound
                if nfx.RadioText <> "" then
                    Hud.showRadio scene.Hud nfx.RadioCall nfx.RadioText 0 0.0 (max 7.0 (float nfx.RadioText.Length / 16.0))
                if nfx.Message <> "" then
                    receipt <- nfx.Message
                Discovery.updateNordermuend ship.Position forward scene.Time dt nfx.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "nordermuend-kormoran" <> Sending), nfx.Consumed
            else
                Discovery.updateFlight scene.Sector ship.Position forward (movingContact scene scene.Sector) dt
                    (Vec3.length ship.Velocity) HeatRules.Heat scene.Time scan
        let homeCall =
            if echoActive then "FUNKERIN MERLE"
            elif thetaActive then "BANDKAMMER THETA"
            elif keplerActive then "HAFENLEITUNG KEPLER-07"
            elif nordermuendActive then "HAUPTKAI KRONWERK"
            elif scene.Sector = 1 then "HÜTTENLEITSTAND" else "DISPO KESTREL"
        let radio (callsign: string) (text: string) =
            Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
        for e in events do
            scene.SaveDirty <- true
            match e with
            | PlaceNoticed _ -> ()
            | PlaceNamed place ->
                Sound.scannerPing scene.Sound
                Hud.notify scene.Hud "PEILUNG" (Discovery.name place + " · noch nicht vermessen") 3.0
            | PlaceExamined (place, wasLead) ->
                if EchoRules.matchBills place.Key then
                    scene.Wallet.Credits <- scene.Wallet.Credits + 80
                    receipt <- "Abgleich Drift-9 und Pfandlager Helios · 80 CR zusätzlich"
                let examined, total = Discovery.progress scene.Sector
                let survey = sprintf "%s %d/%d vermessen" (currentSector scene).Name examined total
                let pay = place.Fee + (if wasLead then Discovery.LeadBonus else 0)
                if pay > 0 then
                    scene.Wallet.Credits <- scene.Wallet.Credits + pay
                    Sound.cargoPickup scene.Sound
                    let what = if wasLead then "Prämie mit Spuraufschlag" else "Vermessungsprämie"
                    Hud.notify scene.Hud "ORT VERMESSEN" (sprintf "%s · +%d CR %s · %s" (Discovery.name place) pay what survey) 4.0
                elif not echoActive && not thetaActive then
                    // Auf Drift-9 hat die Flugaufgabe gerade ihre eigene Quittung gezeigt.
                    Hud.notify scene.Hud "ORT ERFASST" (Discovery.name place + " · " + survey) 3.5
                // Erreichen löst immer einen Funkspruch aus; mit neuer Spur kommt er bei LeadSet.
                let followed = events |> List.exists (function LeadSet (_, Some after) -> after.Key = place.Key | _ -> false)
                if not followed then radio homeCall place.Report
            | LeadSet (lead, after) ->
                let callsign, text = Discovery.leadCall lead after (Discovery.roll ())
                radio callsign text
        if receipt <> "" then
            let survey = events |> List.tryPick (function
                | PlaceExamined (p,lead) -> Some (p.Fee + (if lead then Discovery.LeadBonus else 0))
                | _ -> None)
            let title =
                match survey with
                | Some n -> sprintf "VERMESSEN · +%d CR" n
                | None when thetaActive -> "RELAIS THETA"
                | None -> "HAFENBAND"
            Hud.notify scene.Hud title receipt 5.
        consumed
    else
        OfenSurvey.reset ()
        false

/// Giganten des Totfelds (alle paar Sekunden neu gesucht) und die schon behandelten Blitze.
let mutable private deadGiants : (Vec3 * float)[] = Array.empty
let mutable private deadScan = -1.0
let private deadHandled = System.Collections.Generic.HashSet<float>()
let mutable private deadBriefed = false

/// Totfeld »Stummer Hund« (DeadField): Funkstille, Entladungen mit Vorwarnung, Ladungsknoten.
let private updateDeadField (scene: Scene) =
    let ship = scene.World.Player
    let inField = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.Sector = DeadField.Sector
    let near = inField && Vec3.distance ship.Position DeadField.centre < DeadField.NodeRange + 600.0
    scene.Hud.Silence <- (inField && DeadField.silent scene.Sector ship.Position) ||
                         (scene.Hud.Theta |> Option.exists (fun fx -> fx.Blackout))
    if inField && scene.Hud.Silence && not deadBriefed then
        deadBriefed <- true
        Hud.notify scene.Hud "FUNKSTILLE · STUMMER HUND"
            "Gravidar 150 m, keine Fernkontakte. Glühen zwei Brocken auf, springt gleich ein Blitz dazwischen." 6.0
    if not near then deadScan <- -1.0
    else
        let time = scene.Time
        if deadScan < 0.0 || time - deadScan > 2.0 || time < deadScan then
            deadGiants <- DeadField.giants scene.World.Asteroids
            deadScan <- time
        if deadHandled.Count > 64 then deadHandled.Clear()
        for strike in DeadField.active deadGiants time do
            if deadHandled.Add strike.Seed then
                if strike.Node && Vec3.distance ship.Position (DeadField.midpoint strike) <= DeadField.NodeRange then
                    Salvage.spawn scene.Pickups (DeadField.midpoint strike) Salvage.PlasmaCoresKind 1
            // Ein Treffer je Blitz: Der Seed wird dafür negativ vermerkt.
            if DeadField.hits strike ship.Position && deadHandled.Add (-strike.Seed - 1.0) then
                Damage.ship scene.World ship DeadField.StrikeDamage
                Hud.notify scene.Hud "ENTLADUNG" "Blitz zwischen den Brocken · aus der Linie fliegen" 2.0

/// Zuletzt gemeldeter Zustand an Herde und Komet; gemeldet wird nur beim Einflug.
let mutable private inHerd = false
let mutable private tailZone = NoTail
let mutable private dustTime = 0.0

/// Herde und Komet (PlaceRules): Mitdriften und Kältehof im Pulk, Schildladung im
/// Gasschweif, Abrieb und Eiskristalle im Staubschweif.
let private updateHerdAndComet (scene: Scene) dt =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0
    // Herde: Der Strom trägt das Schiff mit, die Kälte kühlt die Laser.
    let herd =
        match (if active then DriftStream.orbit scene.Sector else None), scene.DriftCentre with
        | Some orbit, Some centre when HerdRules.inside orbit centre ship.Position ->
            ship.Position <- ship.Position + HerdRules.carry orbit centre ship.Position * dt
            ship.FireCooldown <- max 0.0 (ship.FireCooldown - dt * HerdRules.ColdCooling)
            true
        | _ -> false
    if herd && not inHerd then
        let timetable =
            match scene.DriftCentre |> Option.bind (fun c -> DriftStream.orbit scene.Sector |> Option.map (fun o -> DriftStream.angleOf o c)) with
            | Some angle ->
                match HerdCycle.next scene.Sector angle with
                | Some (station, seconds) ->
                    let place = match station.Kind with Apex -> "Scheitel (sie kalbt)" | NestPassage _ -> station.Name + " (Eisschleppe)"
                    sprintf " Nächste Station: %s in %d min." place (max 1 (int (round (seconds / 60.0))))
                | None -> ""
            | None -> ""
        Hud.notify scene.Hud "IM PULK · DIE HERDE" ("Der Strom trägt dich mit. Im Eis kühlen die Laser schneller." + timetable) 5.0
    inHerd <- herd
    // Komet: blauer Gasschweif lädt, bernsteinfarbener Staubschweif schleift und bringt Kristalle.
    let zone = if active then CometRules.zone scene.Sector ship.Position else NoTail
    match zone with
    | GasTail ->
        ship.Shield <- min ship.MaxShield (ship.Shield + CometRules.ShieldCharge * dt)
    | DustTail ->
        ship.Shield <- max 0.0 (ship.Shield - CometRules.DustAbrasion * dt)
        dustTime <- dustTime + dt
        if dustTime >= CometRules.CrystalEvery then
            dustTime <- 0.0
            Salvage.spawn scene.Pickups (ship.Position + Quat.forward ship.Rotation * 45.0) Salvage.RichCryoOreKind 1
    | NoTail -> ()
    if zone <> tailZone then
        match zone with
        | GasTail -> Hud.notify scene.Hud "GASSCHWEIF · GRUBENLAMPE" "Ionen laden den Schild, auch in der Schildpause." 4.0
        | DustTail -> Hud.notify scene.Hud "STAUBSCHWEIF · GRUBENLAMPE" "Staub schleift am Schild. Dafür verklumpt er zu Eiskristallen." 4.0
        | NoTail -> ()
    tailZone <- zone

/// Bauwerke (StructureRules): Bohrmannschaften, Notspind, Signalleine, Schachtatem, Eisnebel und
/// Förderkörbe, Abliefern an der Helling, Bertas Sog. Der Schichttakt (ShiftClock) gibt den Rhythmus.
let private updateStructures (scene: Scene) dt =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let titanIndex = int CommodityId.TitaniumScrap
    let titanium = scene.Cargo.Quantities.[titanIndex]
    let effects, events =
        if active then StructureRules.update scene.Sector ship.Position ship.Velocity scene.Time dt titanium
        else StructureRules.none, []
    ship.Position <- ship.Position + effects.Carry * dt
    if effects.Drag > 0.0 then ship.Velocity <- ship.Velocity * max 0.0 (1.0 - effects.Drag * dt)
    if effects.Repair > 0.0 then ship.Hull <- min ship.MaxHull (ship.Hull + effects.Repair * dt)
    for e in events do
        match e with
        | ZoneEntered zone ->
            let title, text = StructureRules.notice zone scene.Time
            Hud.notify scene.Hud title text 5.0
        | LockerOpened p ->
            Salvage.spawn scene.Pickups p Salvage.FuelCellsKind StructureRules.LockerCells
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "NOTSPIND" "Zwei Brennstoffzellen · neu bestückt wird zur nächsten Schicht" 3.5
        | ShaftVented p ->
            Salvage.spawn scene.Pickups p Salvage.RichCryoOreKind StructureRules.VentOre
            Hud.notify scene.Hud "SCHACHTATEM · SOHLE DREIZEHN" "Der Schacht bläst aus · Erz treibt über dem Kopf" 4.0
        | ShaftHit ->
            Damage.ship scene.World ship StructureRules.VentDamage
            Hud.notify scene.Hud "GLUTSÄULE" "Mitten im Schachtatem · bei Gelb den Kreis räumen" 2.5
        | CagesSalvaged p ->
            Salvage.spawn scene.Pickups p Salvage.TitaniumScrapKind StructureRules.CageTitanium
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 1
            scene.SaveDirty <- true
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "FÖRDERKÖRBE GEHOBEN" "Alter Schrott und ein Fahrtenbuch aus der Gründerzeit" 4.0
        | Delivered (tonnes, stage, stageUp) ->
            scene.Cargo.Quantities.[titanIndex] <- max 0 (scene.Cargo.Quantities.[titanIndex] - tonnes)
            if scene.Cargo.Quantities.[titanIndex] = 0 then scene.Cargo.AvgCost.[titanIndex] <- 0.0
            let finished = stageUp && stage = StructureRules.Stages.Length
            let pay = tonnes * StructureRules.DeliverPrice + (if finished then StructureRules.CompletionBonus else 0)
            scene.Wallet.Credits <- scene.Wallet.Credits + pay
            scene.SaveDirty <- true
            let total = Discovery.mark StructureRules.BuildMark
            if stageUp then
                Sound.cargoPickup scene.Sound
                let text =
                    match stage with
                    | 1 -> "Das Gerüst steht wieder. Sieht man die Lampen? Die brennen für dich."
                    | 2 -> "Die Schweißer sind dran. Noch ein paar Tonnen, dann schwimmt der Kumpel."
                    | _ -> sprintf "Fertig. Kumpel Anton liegt wieder auf Kiel. Hier flicken wir dich ab jetzt umsonst. +%d CR Abschluss." StructureRules.CompletionBonus
                Hud.notify scene.Hud (sprintf "BAUSTUFE %d/%d · KUMPEL ANTON" stage StructureRules.Stages.Length) (sprintf "%d t geliefert · +%d CR" total pay) 4.0
                Hud.showRadio scene.Hud "BAUKOLONNE ANTON" text 0 0.0 (max 7.0 (float text.Length / 16.0))
            else
                let next = StructureRules.Stages |> Array.tryFind (fun t -> t > total)
                let rest = match next with Some t -> sprintf " · noch %d t bis zur nächsten Stufe" (t - total) | None -> ""
                Hud.notify scene.Hud "ABGELIEFERT" (sprintf "+%d t Titanschrott · +%d CR%s" tonnes pay rest) 1.5

/// Erznester (NestRules): Ergiebigkeit am Schürflager, Nachschub zur neuen Schicht, reiche Ader.
let private updateNests (scene: Scene) dt =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let sector = if active then scene.Sector else -1
    let list = NestRules.nests (max 0 scene.Sector)
    for e in NestRules.update sector scene.World.Asteroids scene.World.Rng ship.Position scene.Time dt do
        match e with
        | NestEntered (i, share) ->
            let rich = if ShiftClock.RichNest = i then " Hier liegt die reiche Ader." else ""
            let hint =
                if sector = EchoLayout.sector then "Nach dem zwölften Ruf und der Pause kommt Nachschub, wenn du mehr als 1,2 km weg bist."
                else "Zur neuen Schicht legen die Schürfer Erz nach, solange hier keiner schießt."
            Hud.notify scene.Hud (sprintf "%s · ERGIEBIG %d %%" (list.[i].Name.ToUpperInvariant()) (int (round (share * 100.0))))
                (hint + rich) 5.0
        | NestsRenewed added ->
            scene.SaveDirty <- true
            let names = added |> Array.mapi (fun i n -> if n > 0 then Some list.[i].Name else None) |> Array.choose id
            Hud.notify scene.Hud (if sector = EchoLayout.sector then "NEUER UMLAUF" else "SCHICHTWECHSEL") ("Neues Erz in " + String.concat ", " names) 4.0
        | RichVein (i, _) ->
            scene.SaveDirty <- true
            let callsign, text =
                if sector = EchoLayout.sector then "SCHÜRFKUTTER ESELSOHR", list.[i].Name + " hat eine frische Ader. Haltet euch ans Bernsteinlicht."
                else NestRules.veinCall list.[i] (ShiftClock.cycleIndex scene.Time)
            Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))

/// Ausreißer (Outliers): Mutterader, schweigendes Totfeld, fremdes Signal; je Schicht gewürfelt.
/// Umlauf der Herde (HerdCycle): Eisschleppe an den Nestern, Kalben am Scheitel.
let private updateHerdCycle (scene: Scene) =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let radio (callsign: string) (text: string) =
        Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
    for e in HerdCycle.update (if active then scene.Sector else -1) scene.World.Asteroids scene.World.Rng scene.DriftCentre do
        match e with
        | HerdPassedNest (nest, added) when added > 0 ->
            scene.SaveDirty <- true
            let name = (NestRules.nests scene.Sector).[nest].Name
            radio "SCHLEPPER GRAUE LIESE" (sprintf "Die Herde zieht am Nest %s vorbei. Da bleibt immer Eis hängen, und im Eis steckt Erz. %d frische Brocken, schätz ich." name added)
        | HerdPassedNest _ -> ()
        | HerdCalved _ ->
            scene.SaveDirty <- true
            radio "VERMESSER LOT UND LAGE" "Die Herde kalbt am Scheitel. Eine dicke Scholle ist abgebrochen und treibt nach außen weg, Bernstein im Eis. Liegt da jetzt still, neben dem Strom."

let private updateOutliers (scene: Scene) =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let radio (callsign: string) (text: string) =
        Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
    for e in Outliers.update (if active then scene.Sector else -1) scene.World.Asteroids ship.Position scene.Time do
        match e with
        | OutlierBegins kind ->
            scene.SaveDirty <- true
            let callsign, text = Outliers.beginCall kind
            radio callsign text
        | CalmVisited ->
            Salvage.spawn scene.Pickups (ship.Position + Quat.forward ship.Rotation * 60.0) Salvage.PlasmaCoresKind Outliers.CalmCores
            Hud.notify scene.Hud "STILLER HUND" "Das Feld schweigt · lose Plasmakerne treiben zwischen den Brocken" 4.0
        | ForeignFound p ->
            scene.SaveDirty <- true
            scene.Wallet.Credits <- scene.Wallet.Credits + Outliers.ForeignReward
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 2
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "FREMDES SIGNAL" (sprintf "Keine Kennung, kein Hersteller · +%d CR für die Peilung" Outliers.ForeignReward) 4.5
            radio "DISPO KESTREL" "Die Boje ist weg, sagst du? Einfach erloschen? Dann schreiben wir's unter »ungeklärt« ins Logbuch. Die Daten nehmen wir trotzdem."

/// Ofenhausen (HeatRules / SlagCycle): Rumpfhitzelast, Abstich-Welle, Ruß-Blindheit,
/// Tiegel-Konvoi »Glutfluss«, Filterbank »Dritte Lunge«, Guss-Pfanne und Druckablass-Dilemma.
let private updateOfenhausen (scene: Scene) dt scan =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let titanIndex = int CommodityId.TitaniumScrap
    let medIndex = int CommodityId.MedSupplies
    let hasNullTakt = Research.has scene.Research Research.CapacitorCooling
    let hasDemodulator = PilotSkills.level scene.Pilot 0 >= 1
    let pumpDone = SectorPoi.doneAt scene.Poi SectorPoi.sites.[2]
    let effects, events =
        if active then
            HeatRules.update scene.Sector ship.Position ship.Velocity scene.Time dt
                scene.Cargo.Quantities.[titanIndex] scene.Cargo.Quantities.[medIndex]
                hasNullTakt hasDemodulator pumpDone scan
        else HeatRules.none, []
    scene.Hud.Heat <- if active && scene.Sector = HeatRules.Sector then HeatRules.Heat else 0.0
    scene.Hud.Smoke <- if active then effects.Smoke else 0.0
    scene.Hud.HeatNote <- if active then effects.HeatNote else ""
    if active && scene.Sector = HeatRules.Sector then
        ship.Position <- ship.Position + effects.Carry * dt
        if effects.LaserCoolBonus > 0.0 then
            ship.FireCooldown <- max 0.0 (ship.FireCooldown - dt * effects.LaserCoolBonus)
        elif effects.LaserHeatPenalty > 0.0 && ship.FireCooldown > 0.0 then
            ship.FireCooldown <- ship.FireCooldown + dt * effects.LaserHeatPenalty
        if effects.ShieldDrain > 0.0 then
            if ship.Shield > 0.0 then
                ship.Shield <- max 0.0 (ship.Shield - effects.ShieldDrain * dt)
            elif effects.HullDrain > 0.0 then
                // Hitzeschaden lässt mindestens 1 HP stehen: kein unfairer Soforttod abseits des Kampfs.
                ship.Hull <- max 1.0 (ship.Hull - effects.HullDrain * dt)
    let radio (callsign: string) (text: string) =
        Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
    let mutable consumed = false
    for e in events do
        match e with
        | OfenOutlierBegins kind ->
            scene.SaveDirty <- true
            match kind with
            | ColdTap ->
                radio "HÜTTENLEITSTAND" "Der Abstich fällt diese Schicht aus. Ofen kalt, Geysire still. Wer nach unten in die Brennkammer will, hat bis zum nächsten Ofengang Ruhe."
            | Overburn ->
                radio "SCHMELZER KALLE BRUNS" "Achtung, weiße Charge! Der Abstich brennt doppelt so weit. Wenn der Kram in der Zunge erstarrt, hol dir die Kerne, bevor's wieder kocht."
            | GhostShift _ ->
                radio "WERKSBARKASSE HENKELMANN" "Unten im Ruß klopft wieder ein Ventil, das auf keinem Plan steht. Blauweißes Licht. Die AETHER-Leute fragen nicht danach, also tu ich's auch nicht."
        | OfenZoneChanged (title, detail) ->
            Hud.notify scene.Hud title detail 4.5
        | GeyserHit ->
            Damage.ship scene.World ship HeatRules.GeyserDamage
            Hud.notify scene.Hud "ÜBERDRUCK-GEYSIR" "Heißer Ausbruch aus der Brennkammer · aus der Säule ziehen" 2.5
        | DrillVentHit ->
            Damage.ship scene.World ship 20.0
            Hud.notify scene.Hud "ABSTICH AM BOHRER" "Die Rinne flutet · in der Beschickung zurückkehren" 3.0
        | DrillPanReady p ->
            Salvage.spawn scene.Pickups (p + Vec3(0.0, 28.0, 0.0)) Salvage.PlasmaCoresKind 1
            Salvage.spawn scene.Pickups (p + Vec3(22.0, 18.0, 0.0)) Salvage.TitaniumScrapKind 1
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "GUSS-PFANNE FREI" "Ein Plasmakern und Titanschrott aus der Rinne" 4.0
        | ZungeCooled (p, double) ->
            Salvage.spawn scene.Pickups (p + Vec3(0.0, 48.0, 0.0)) Salvage.RichCryoOreKind (if double then 4 else 2)
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud (if double then "GOLDENE CHARGE ERSTARRT" else "KRUSTE GERISSEN") "Frisches Reicherz liegt über der Schlackenzunge" 4.0
        | CrucibleBonus p ->
            Salvage.spawn scene.Pickups (p + Quat.forward ship.Rotation * 35.0) Salvage.RichCryoOreKind 1
            Hud.notify scene.Hud "TIEGELKRUSTE" "Ein Stück Reicherz vom erkalteten Tiegelrand gelöst" 3.0
        | GhostValveFound p ->
            Discovery.setMark SlagCycle.GhostMark HeatRules.GhostDoneCycle
            scene.SaveDirty <- true
            scene.Wallet.Credits <- scene.Wallet.Credits + HeatRules.GhostReward
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 1
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "SCHWARZSCHICHT-BYPASS" (sprintf "Ungebuchte Leitung erfasst · +%d CR" HeatRules.GhostReward) 4.5
            radio "SCHMELZER KALLE BRUNS" "Lass das Ventil zu, Partner. Das ist unsere Notluft für Schacht neun. Hier, ein paar Daten als Dank für's Wegsehen."
        | SchachtEchoFound p ->
            Discovery.setMark HeatRules.SchachtEchoMark 1
            consumed <- true
            scene.SaveDirty <- true
            scene.Wallet.Credits <- scene.Wallet.Credits + HeatRules.EchoReward
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 1
            Sound.scannerPing scene.Sound
            Hud.notify scene.Hud "RT-9-ECHO · SCHACHT 9" (sprintf "Stumme Schichtmarke im Ruß empfangen · +%d CR" HeatRules.EchoReward) 5.0
            radio "HÜTTENLEITSTAND" "Wie hast du das durch den Ruß gehört? Die Kennungen stehen seit Schacht neun nicht mehr in den Registern."
        | ValveReady _ ->
            Hud.notify scene.Hud "ÜBERDRUCK-VENTIL OFFEN" "Abstichfeld: [G] schnell abblasen (Plasmakern + Ruß) oder 6 s still halten (saubere Luft + Med-Modul)" 6.0
        | ValveBlasted (p, double) ->
            consumed <- true
            Salvage.spawn scene.Pickups (p + Vec3(0.0, 26.0, 0.0)) Salvage.PlasmaCoresKind (if double then 2 else 1)
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "VENTIL GESPRENGT" "Schnelle Plasmakerne · dichte Rußwolke für 20 s" 4.0
            radio "KUPFERBLOCK" "Hört mal auf, den Dreck nach oben zu jagen! Wir kriegen kaum noch Luft durch die Filter!"
        | ValveDiverted _ ->
            let loaded = TradeSystem.loadSalvage scene.Cargo CommodityId.MedSupplies 1
            let bonus = if loaded > 0 then HeatRules.ValveBonusCredits else HeatRules.ValveBonusCredits + 45
            scene.Wallet.Credits <- scene.Wallet.Credits + bonus
            scene.SaveDirty <- true
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "DRUCK UMGELEITET" (sprintf "Luft sauber gehalten · +%d CR%s" bonus (if loaded > 0 then " und 1 Med-Modul" else "")) 4.5
            radio "KUPFERBLOCK" "Danke dir. Diesmal hat oben im Block kein einziges Ventil gepfiffen. Ein Med-Paket lassen wir dir auf dem Rücklauf stehen."
        | FilterDelivered (kind, stage, stageUp) ->
            Discovery.setMark HeatRules.FilterMark HeatRules.FilterUnits
            let idx = if kind < 0 then medIndex else titanIndex
            scene.Cargo.Quantities.[idx] <- max 0 (scene.Cargo.Quantities.[idx] - 1)
            if scene.Cargo.Quantities.[idx] = 0 then scene.Cargo.AvgCost.[idx] <- 0.0
            let finished = stageUp && stage = HeatRules.FilterStages.Length
            let unitPay = if kind < 0 then HeatRules.FilterMedPrice else HeatRules.FilterTitaniumPrice
            let pay = unitPay + (if finished then HeatRules.FilterCompletionBonus else 0)
            scene.Wallet.Credits <- scene.Wallet.Credits + pay
            scene.SaveDirty <- true
            let total = Discovery.mark HeatRules.FilterMark
            if stageUp then
                Sound.cargoPickup scene.Sound
                let line =
                    match stage with
                    | 1 -> "Der erste Lüfter dreht sich wieder. Siehst du, wie der Dunst über der Hütte dünner wird?"
                    | 2 -> "Zweite Bank läuft. Der Kupferblock sagt, sie riechen zum ersten Mal seit Wochen Metall statt Rauch."
                    | _ -> sprintf "Alle drei Stufen online. Die AETHER-Tafel blinkt nicht mehr rot. +%d CR Abschluss." HeatRules.FilterCompletionBonus
                Hud.notify scene.Hud (sprintf "FILTERSTUFE %d/%d · DRITTE LUNGE" stage HeatRules.FilterStages.Length) (sprintf "%d Einheiten · +%d CR" total pay) 4.5
                radio "BAUKOLONNE DRITTE LUNGE" line
            else
                let next = HeatRules.FilterStages |> Array.tryFind (fun t -> t > total)
                let rest = match next with Some t -> sprintf " · noch %d bis zur nächsten Stufe" (t - total) | None -> ""
                let what = if kind < 0 then "Med-Modul" else "Titanschrott"
                Hud.notify scene.Hud "EINGESPEIST" (sprintf "+1 %s · +%d CR%s" what pay rest) 1.5
        | OverheatWarn ->
            Hud.notify scene.Hud "RUMPFTEMPERATUR KRITISCH" "Ins Oberdeck, hinter die Kühlsegel oder in den Tiegelschatten ziehen" 3.5
    consumed

let private tryRecoverWreck (scene: Scene) dt scan =
    let ship = scene.World.Player
    updateWreckVoices scene dt
    let siteUsed = updateDiscovery scene dt scan
    updateDeadField scene
    updateHerdAndComet scene dt
    updateStructures scene dt
    updateNests scene dt
    updateOutliers scene
    updateHerdCycle scene
    if updateOfenhausen scene dt (scan && not siteUsed) || siteUsed then true
    elif not (scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scan) then false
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

let private tryScanPoi (scene: Scene) scan =
    let ship = scene.World.Player
    scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scan &&
    (SectorPoi.bySector.[scene.Sector] |> Array.exists (fun site ->
        SectorPoi.scan scene.Poi site ship.Position (Vec3.length ship.Velocity) scene.Cargo |> poiContact scene site))

let private updatePoiCrossing (scene: Scene) =
    let ship = scene.World.Player
    if scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
        for site in SectorPoi.bySector.[scene.Sector] do
            match SectorPoi.flight scene.Poi site ship.PrevPosition ship.Position ship.Radius with
            | SectorPoi.OutOfRange -> ()
            | contact -> poiContact scene site contact |> ignore

let private updateArchiveScan (scene: Scene) dt scan =
    let sector = sectorIndex scene
    let kind = (currentSector scene).Outpost.Kind
    let ship = scene.World.Player
    if not ship.Alive then
        if scene.ArchiveScan.IsSome then clearArchiveScan scene
    elif scan then
        let source = archivePosition scene sector
        let bonus = Research.bonusScanRange scene.Research
        let radius = RelicArchive.range scene.Pilot + bonus
        let echo = Recovery.scan scene.Pilot sector bonus ship.Position source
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
        Hud.notify scene.Hud "DOCK GESPERRT" (if scene.Trading then "Feinde bedrohen die Station. Locke sie weg oder schalte sie aus." else "Sichere zuerst diesen Sektor. Abschüsse bringen je 100 CR.") 2.5
    | _ ->
        Sound.uiError scene.Sound
        Hud.notify scene.Hud "STATION ANFLIEGEN" (sector.Outpost.Name + " · Zum Andocken näher als " + string (int sector.Outpost.DockRadius) + " m heranfliegen.") 2.5

let private buyEquipment (scene: Scene) (item: int) =
    if (currentSector scene).Outpost.HasUpgrades && Economy.buyFor (tradeTerms scene) scene.Wallet scene.World.Player scene.Upgrades item then
        applyPlayerStats scene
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
    let good = action % 100
    let result =
        if action = MarketAction.sellAll then TradeSystem.sellAllFor terms market scene.Cargo
        elif action = MarketAction.expand then
            if (currentSector scene).Outpost.HasUpgrades then TradeSystem.upgradeHullCargo terms ShipCatalog.hulls.[scene.Fleet.Active].Hold scene.Cargo scene.Wallet.Credits
            else { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Diese Station bietet keinen Ausbau an." }
        elif action < 0 || action >= 400 || good >= TradeSystem.commodities.Length then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Unbekannte Handelsaktion." }
        else
            let id = enum<CommodityId> good
            match action / 100 with
            | 0 -> TradeSystem.buyGood market scene.Cargo scene.Wallet.Credits id 1
            | 1 -> TradeSystem.sellGoodFor terms market scene.Cargo id 1
            | 2 -> TradeSystem.buyGood market scene.Cargo scene.Wallet.Credits id 5
            | _ -> TradeSystem.sellGoodFor terms market scene.Cargo id 5
    let mutable thanks = ""
    if result.Ok then
        scene.SaveDirty <- true
        if scene.Trading then
            // Netto-Lieferungen zählen für Hilfsziele; holt ein Verkauf den Hafen aus Knapp oder Not, gibt es die Dankprämie.
            let events =
                [ for g in 0 .. TradeSystem.commodities.Length - 1 do
                      let sold = before.Quantities.[g] - scene.Cargo.Quantities.[g]
                      if sold <> 0 then
                          yield! Situations.delivered scene.Economy (heliosBlockaded scene) scene.Markets (sectorIndex scene) (enum<CommodityId> g) sold ]
            announceEconomy scene events
            for event in events do
                match event with
                | Thanked (_, credits, reason) -> thanks <- thanks + sprintf " Dankprämie +%d CR: %s." credits reason
                | _ -> ()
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
    scene.Shop.Notice.textContent <- result.Message + thanks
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
            let ship = scene.World.Player
            let hullLoss, shieldLoss = ship.MaxHull - ship.Hull, ship.MaxShield - ship.Shield
            applyPlayerStats scene
            syncMissileRack scene
            match request with
            | UnlockTech id when id = Research.ResonanceCoils ->
                ship.Shield <- ship.MaxShield - max 0.0 shieldLoss
            | UnlockTech id when id = Research.CompositeArmour ->
                ship.Hull <- ship.MaxHull - hullLoss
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
        // Linienfracht nur, solange die Börse sie anbietet und das Lager die Menge stellen kann.
        let current =
            match action with
            | AcceptLine (line, good, destination, tonnes) ->
                Freight.lineOffers scene.Economy scene.Markets scene.Sector
                |> Array.exists (fun o -> o.Line = line && o.Good = good && o.Destination = destination && o.Stock >= Freight.units good tonnes)
            | _ -> true
        let before = scene.Cargo.Freight
        match (if current then Freight.apply scene.Cargo scene.Sector action else None) with
        | None -> Sound.uiError scene.Sound
        | Some payment ->
            scene.SaveDirty <- true
            let job = match action with AcceptLine _ -> scene.Cargo.Freight | _ -> before
            let events =
                match job with
                | Some job -> Freight.settle scene.Economy (heliosBlockaded scene) scene.Markets job action
                | None -> []
            announceEconomy scene events
            let thanks =
                events |> List.choose (function Thanked (_, credits, reason) -> Some (sprintf " Dankprämie +%d CR: %s." credits reason) | _ -> None)
                |> String.concat ""
            let line = job |> Option.bind (fun j -> j.Load)
            scene.Shop.Notice.textContent <-
                match action, line with
                | AcceptLine (name, good, destination, tonnes), _ ->
                    sprintf "Linienfracht verladen: %d %s für die %s nach %s. Die Lieferroute ist unter Routen & Kurse markiert."
                        (Freight.units good tonnes) TradeSystem.commodities.[int good].Name name (Freight.portName destination)
                | AcceptLoad _, _ -> "Fracht verladen. Die Lieferroute ist unter Routen & Kurse markiert."
                | ReturnLoad, Some _ -> "Die Station hat die Linienfracht zurück ins Lager genommen."
                | ReturnLoad, None -> "Die Station hat die versiegelte Ladung zurückgenommen."
                | DeliverLoad, _ ->
                    Economy.earn scene.Wallet payment false
                    scene.TradeProfit <- scene.TradeProfit + float payment
                    match line with
                    | Some load ->
                        sprintf "Linienfracht übergeben. %d CR Honorar gutgeschrieben, %d %s gehen ins Lager.%s" payment
                            (Freight.units load.Good before.Value.Tonnes) TradeSystem.commodities.[int load.Good].Name thanks
                    | None -> sprintf "Lieferung quittiert. %d CR Honorar gutgeschrieben." payment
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

let private recoverSortie (scene: Scene) message =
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

let private completeTravel (scene: Scene) terms (plan: TravelPlan) exitGate =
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
    holdGateFreighters scene true
    if scene.CourseTarget = Some (currentSector scene).Id then scene.CourseTarget <- None
    if not (StarMap.validStop scene.Sector scene.CourseTarget scene.CourseVia) then scene.CourseVia <- None
    scene.Trips <- scene.Trips + 1
    clearScreen scene
    scene.Patrol <- plan.Patrol
    scene.World.Particles.Count <- 0
    scene.World.Breakups.Clear()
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
    scene.Marauders <- Marauders.empty
    scene.Lookout <- -1
    scene.Poi <- SectorPoi.empty
    scene.OuterCallHeard <- false
    scene.Watch <- Attendance.create (System.Random().Next(1,1000001))
    scene.PortLinkTime <- 0.0
    SectorOps.reset sectorOps
    WreckVoices.restore 0
    Discovery.restore [||]
    ThetaRules.reset ()
    scene.Hud.Theta <- None
    EchoRules.reset ()
    scene.Hud.EchoActive <- false
    KeplerRules.reset ()
    KeplerRules.syncCycleState ()
    scene.Hud.KeplerActive <- false
    NordermuendRules.reset ()
    scene.Hud.NordermuendActive <- false
    StructureRules.reset ()
    NestRules.reset ()
    Outliers.reset ()
    HerdCycle.reset ()
    HeatRules.reset ()
    HeatRules.FilterUnits <- Discovery.mark HeatRules.FilterMark
    HeatRules.EchoFound <- Discovery.mark HeatRules.SchachtEchoMark > 0
    HeatRules.GhostDoneCycle <- Discovery.mark SlagCycle.GhostMark
    SlagCycle.FilterStage <- HeatRules.filterStageFor HeatRules.FilterUnits
    KestrelWake.restore (if trading then scene.PendingOrigin else None)
    scene.PendingOrigin <- None
    scene.Missiles.Reserve <- 0
    Missiles.reload scene.Missiles
    scene.TradeProfit <- 0.0
    scene.Trips <- 0
    scene.Patrol <- Array.empty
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
    if trading then beginSchool scene
    else Hud.notify scene.Hud "OPERATION MORGENLICHT" "Kampfmission · Erster Gegneranflug in 12 Sekunden · X stoppt dein Schiff." 6.0
    setState scene States.playing

/// Spielende: Bestwert aktualisieren und Ergebnis fuer den Bildschirm hinterlegen.
let private endGame (scene: Scene) =
    finishGame scene false

// Diese Einstellungen gehoeren zum Geraet, nicht zum Spielstand.
[<Literal>]
let private ZoomKey = "space2601.camera-zoom"

[<Emit("(() => { try { const v = parseFloat(localStorage.getItem($0)); return Number.isFinite(v) ? v : $1; } catch { return $1; } })()")>]
let private loadSetting (key: string) (fallback: float) : float = jsNative

[<Emit("(() => { try { localStorage.setItem($0, String($1)); } catch { } })()")>]
let private saveSetting (key: string) (value: float) : unit = jsNative

// Nur die Zeit vor dem Physikschritt skalieren. So behalten Flugmodell, KI,
// Geschosse und Nachladezeiten denselben Takt von 120 Schritten je Spielsekunde.
let mutable private gameSpeed = 0.8

let private simulationDelta inFlight dt =
    if inFlight then dt * gameSpeed else dt

let private bindGameSpeed () =
    let key = "space2601.game-speed"
    let controls =
        [| for id in [| "menu-speed"; "duel-speed" |] do
               yield document.getElementById id :?> HTMLInputElement, document.getElementById (id + "-value") |]
    let setSpeed percent =
        let percent = round (max 60.0 (min 100.0 percent) / 5.0) * 5.0
        gameSpeed <- percent / 100.0
        for slider, output in controls do
            slider.value <- string percent
            output.textContent <- string percent + " %"
    setSpeed (loadSetting key (gameSpeed * 100.0))
    for slider, _ in controls do
        slider.addEventListener ("input", fun _ ->
            setSpeed (float slider.value)
            saveSetting key (gameSpeed * 100.0))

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
    let change = if tacticalFlight scene then Squadron.throttle input else Input.throttleChange input
    c.Throttle <- Flight.adjustThrottle c.Throttle change dt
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
    let mutable closestPass = None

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
            // Ein nachrückendes Schiff kann denselben Platz wiederverwenden.
            match player.Systems.Focus with
            | Some (current, _) when victim = Team.Enemy && current = slot -> player.Systems.Focus <- None
            | _ -> ()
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
            elif victim = Team.Wingman && playing then
                Hud.notify scene.Hud "FALKE 2 AUSGEFALLEN" "Bis zum nächsten Abschnitt fliegst du allein." 3.0
            elif playing then
                scene.DeathTimer <- DeathDelay
                scene.Shake <- scene.Shake + 1.5
        | ShipHit(victim, damage, shieldAbsorbed, hullDamage, broken, critical) ->
            let shieldOnly = shieldAbsorbed && hullDamage <= 1e-6
            if playing then
                Sound.hit scene.Sound shieldOnly (victim = Team.Player)
                if victim = Team.Enemy && player.Alive then
                    if Research.has scene.Research Research.ShieldSiphon then
                        player.Shield <- System.Math.Min(player.MaxShield, player.Shield + 3.0)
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
                    let role = if slot >= 0 then int scene.Brains.[slot].Role else -1
                    let kit = if scene.Sortie.Role = CapitalFlight.Bomber then 0 else scene.Fleet.Kit
                    Sound.laserAt scene.Sound (team = Team.Player) position (player.Overdrive > 0.0) scene.Upgrades.[0] kit role
                    // Schwere Waffen stoßen die Kamera beim eigenen Schuss leicht an.
                    if team = Team.Player then scene.Shake <- max scene.Shake (CombatVfx.recoil (int player.ShotEffect))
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
                        Squadron.reset scene.Squadron scene.World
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
                | None when scene.TradeProfit >= 1000.0 -> "Handelsziel erreicht! Neue Routen, größere Fracht oder bessere Ausrüstung?"
                | None when scene.Sector = EchoLayout.sector && not scene.OuterFlight.Tracking && not (Discovery.examined "ew-ring") ->
                    "Hafenband · Zwölf rote Bojen rufen nacheinander. Nach dem letzten Ruf bleiben zwölf Sekunden frei."
                | None when scene.Sector = ThetaLayout.sector && not scene.OuterFlight.Tracking && not (Discovery.examined "th-wald") ->
                    "Theta · Wenn alle neun Schüsseln leuchten, öffnet sich das Horchfenster für zwölf Sekunden."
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
        Squadron.reset scene.Squadron scene.World
        GameSave.restore data scene.World scene.Brains scene.Wallet scene.Cargo scene.Markets scene.Upgrades scene.Turret scene.Pickups
        Squadron.attach scene.Squadron scene.World
        AI.resync scene.World scene.Brains
        let run = data.Run
        scene.Defense <- FleetDefense.create run.Defense
        Missiles.reload scene.Missiles
        scene.Missiles.Reserve <- defaultArg run.SalvagedMissiles 0
        WreckVoices.restore (defaultArg run.WreckVoices 0)
        Discovery.restore (defaultArg run.Discovery [||])
        ThetaRules.reset ()
        scene.Hud.Theta <- None
        EchoRules.reset ()
        scene.Hud.EchoActive <- false
        KeplerRules.reset ()
        KeplerRules.syncCycleState ()
        scene.Hud.KeplerActive <- false
        StructureRules.reset ()
        NestRules.reset ()
        Outliers.reset ()
        HerdCycle.reset ()
        HeatRules.reset ()
        HeatRules.FilterUnits <- Discovery.mark HeatRules.FilterMark
        HeatRules.EchoFound <- Discovery.mark HeatRules.SchachtEchoMark > 0
        HeatRules.GhostDoneCycle <- Discovery.mark SlagCycle.GhostMark
        SlagCycle.FilterStage <- HeatRules.filterStageFor HeatRules.FilterUnits
        KestrelWake.restore run.Origin
        scene.PortPackets <- defaultArg run.PortPackets 0
        scene.OuterFlight <- defaultArg run.OuterFlight OuterRoutes.empty
        scene.Marauders <- defaultArg run.Marauders Marauders.empty
        scene.Lookout <- -1
        scene.Poi <- defaultArg run.Poi SectorPoi.empty
        Discovery.restoreEcho scene.Poi scene.OuterFlight.Finds (WreckVoices.state "stimmen-schuerfer" <> Sending)
        Discovery.restoreTheta scene.Poi scene.OuterFlight.Finds (WreckVoices.state "baender-horchpod" <> Sending)
        Discovery.restoreNordermuend scene.Poi scene.OuterFlight.Finds (WreckVoices.state "nordermuend-kormoran" <> Sending)
        // Ältere Spielstände: Ein schon gepeilter oder erledigter Ort des Ortsverzeichnisses ist bekannt.
        for site in SectorPoi.sites do
            if SectorPoi.doneAt scene.Poi site || scene.Poi.Pinned = Some site.Id then
                Discovery.forIndex site.Id |> Option.iter Discovery.know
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
        syncMissileRack scene
        scene.Shop.Shipyard.Request <- None
        scene.Shop.FreightDesk.Request <- None
        scene.Blockade <- defaultArg run.Blockade (Blockade.create ())
        scene.Economy <-
            match run.Economy with
            | Some state -> Situations.upgrade state
            | None -> Situations.create scene.Markets.Length (System.Random().Next(1, 2147483646))
        scene.Sortie <- defaultArg run.Sortie (CapitalFlight.create ())
        scene.Yard.Request <- None
        if run.Trading then Blockade.beginRun scene.Blockade scene.Markets |> ignore
        DockContact.restore scene.Contact (defaultArg run.HeardContacts 0)
        scene.Trading <- run.Trading
        scene.Sector <- scene.World.SectorIndex
        holdGateFreighters scene true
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
        Hud.resetImpacts scene.Hud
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

let private chooseStartShipAt (scene: Scene) trading fromWake =
    (document.getElementById "start-save-note").hidden <- scene.State <> Menu || scene.ResumeJson.IsNone || scene.Saves.Visible
    StartHangar.show trading fromWake (fun fleet ->
        closeSaves scene
        startGame scene trading fleet)

let private chooseStartShip (scene: Scene) trading =
    scene.PendingOrigin <- None
    chooseStartShipAt scene trading false

/// `newGame`: Der Prolog eröffnet einen neuen Flug und führt über Kestrel in die Schiffswahl.
/// Sonst (erneutes Ansehen bei laufendem Flug) endet er im Menü und lässt den Spielstand unberührt.
let private startPrologue (scene: Scene) newGame =
    Hud.resetImpacts scene.Hud
    closeSaves scene
    scene.PrologueNewGame <- newGame
    scene.Wake <- None
    KestrelWake.hide ()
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

/// Nach dem Titel: Die Kapsel wird an Dock zwei geöffnet.
let private beginWake (scene: Scene) (p: PrologueState) =
    let tally = if p.BattleTime > 0.0 then Prologue.flightLog p else ""
    let wake = KestrelWake.create tally
    scene.Wake <- Some wake
    KestrelWake.show ()
    KestrelWake.sync wake

let private finishPrologue (scene: Scene) =
    let fromWake = scene.PrologueNewGame && scene.Wake.IsSome
    scene.PendingOrigin <- scene.Wake |> Option.map (fun w -> w.Tally)
    scene.Prologue <- None
    scene.Wake <- None
    KestrelWake.hide ()
    Prologue.hideUi ()
    Input.reset scene.Input
    scene.Input.UiMode <- true
    Camera.framePlayer scene.Camera scene.World.Player
    scene.Camera.Jolt <- Quat.identity
    applySectorAtmosphere scene
    setState scene States.menu
    if fromWake then chooseStartShipAt scene true true
    elif scene.PrologueNewGame then chooseStartShip scene true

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
    | "newgame" ->
        if not confirmed && (scene.ResumeJson.IsSome || canSave scene) then
            openSaves scene
            ask action "" "Neues Spiel mit dem Prolog beginnen? Der automatische Spielstand wird ersetzt, sobald du auf Kestrel ein Schiff wählst. Deine manuellen Speicherplätze bleiben erhalten."
        else startPrologue scene true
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
let private pushLasers (scene: Scene) (backstep: float) mounts =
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
    WeaponVisuals.each InstanceBatch.clear scene.Hardware
    let particles = scene.World.Particles
    let fx: WeaponVisuals.Frame =
        { Streaks = scene.VfxStreakBatch; Rings = scene.VfxRingBatch; Glow = glow
          Eye = scene.Camera.Position; View = cameraRotation; Lights = scene.Renderer.Lights
          Now = scene.World.Time - backstep
          Detail = CombatVfx.trailsAllowed particles.Count particles.Capacity }
    let shipMuzzles = Option.isSome mounts
    match mounts with
    | Some (position, rotation, alpha) ->
        let visible = scene.Camera.Mode = Chase && scene.Sortie.Role <> CapitalFlight.Bomber
        let large = scene.Fleet.Active = ShipCatalog.Daa || scene.Fleet.Active = ShipCatalog.Raupe
        WeaponVisuals.mounts fx scene.World.Player position rotation scene.Outfit visible large (visible && scene.Upgrades.[0] > 0)
        let weapons = match scene.Training with Some duel -> duel.Weapons | None -> scene.Squadron.Weapons
        if large then WeaponVisuals.defense fx scene.Hardware scene.World.Player position rotation visible weapons.Defense
        if scene.Camera.Mode = Cockpit then WeaponVisuals.canopy scene.Renderer scene.World.Player fx.Now
        for i in 0 .. scene.World.Enemies.Length-1 do
            let target = scene.World.Enemies.[i]
            if target.WeaponFx.Contacts.Count > 0 then
                let mesh = scene.EnemySurfaces.[int scene.Brains.[i].Role]
                WeaponVisuals.contacts fx target alpha mesh scene.EnemyScale.X
    | None -> ()

    for i in 0 .. pool.Count - 1 do
        let o = i * LaserPool.Stride
        let owner = int pool.Owner.[i]
        let slot = owner - CombatVfx.OwnerEnemySlot
        let role = if slot >= 0 && slot < scene.Brains.Length then int scene.Brains.[slot].Role else 0
        let team = int pool.Team.[i]
        let effect = int pool.ShotEffect.[i]
        let style = CombatVfx.styleOf owner (team <> int Team.Enemy) overdrive focus role effect
        let enemyRole = enum<EnemyRole> role
        let look =
            match enemyRole with
            | EnemyRole.Splinter -> CombatVfx.LookTracer
            | EnemyRole.Mule -> CombatVfx.LookFlicker
            | EnemyRole.Clamp -> CombatVfx.LookSlug
            | _ -> CombatVfx.lookOf owner (team = int Team.Wingman) (team = int Team.Enemy) pirates effect
        let mounted = owner = CombatVfx.OwnerPlayer || EnemyProfiles.isMarauder enemyRole || look = CombatVfx.LookDiamond
        let vx = float d.[o + 3]
        let vy = float d.[o + 4]
        let vz = float d.[o + 5]
        let speed = System.Math.Max(1.0, sqrt (vx * vx + vy * vy + vz * vz))
        let age = Combat.LaserLife - float d.[o + 10]
        // Flugzeit zum Zeichenzeitpunkt: Die Darstellung liegt `backstep` hinter der Simulation.
        let flown = System.Math.Max(0.0, age - backstep)
        let x = float d.[o] - vx * backstep
        let y = float d.[o + 1] - vy * backstep
        let z = float d.[o + 2] - vz * backstep
        // Spreizung, Vorhalt und Eigengeschwindigkeit ändern die tatsächliche
        // Schussachse. Auch der Schweif folgt exakt der geflogenen Strecke.
        let qx, qy, qz, qw =
            if mounted then
                let w = speed - vz
                let n = sqrt (vx*vx + vy*vy + w*w)
                if n > 1e-6 then vy/n, -vx/n, 0.0, w/n else 0.0, 1.0, 0.0, 0.0
            else float d.[o+6], float d.[o+7], float d.[o+8], float d.[o+9]
        let thickness = style.Thickness
        // Die Spitze trifft am physikalischen Ort. Auch die 60-m-Railspur wächst
        // erst hinter ihr, statt schon beim Feuern durch nahe Ziele zu ragen.
        let length = if mounted then CombatVfx.trailLength look style.Length (speed * flown) else style.Length
        let shift = if mounted then -0.5 * length / speed else 0.0
        // Der Pool tauscht beim Treffer Slots. Abschusszeit und Schütze bleiben stabil.
        let seed = (scene.World.Time - age) * 7.31 + float owner * 0.618

        // Form und Verhalten nach Fraktion und Waffe (CombatVfx.Look*); `lit` skaliert Lichthof und Muendungsstern.
        let lit =
            if look = CombatVfx.LookDiamond then
                let tracer = int (round ((scene.World.Time-age)/0.075)) % 3 = 0
                WeaponVisuals.diamond fx scene.Hardware (Vec3(x,y,z)) (Vec3(vx,vy,vz)) (speed*flown) 1.0 tracer
                0.0
            else
                BoltVisuals.push scene.LaserBatch look seed fx.Now (x + vx * shift) (y + vy * shift) (z + vz * shift)
                    qx qy qz qw length thickness style.R style.G style.B style.CoreR style.CoreG style.CoreB
        if look = CombatVfx.LookOrb || look = CombatVfx.LookPulse || look = CombatVfx.LookNeedle then
            WeaponVisuals.projectile fx look seed (Vec3(x,y,z)) (Vec3(vx,vy,vz)) length flown
            if look = CombatVfx.LookOrb && fx.Detail then
                let center = Vec3(x + vx*shift,y + vy*shift,z + vz*shift)
                WeaponVisuals.refraction scene.Renderer scene.Camera center (fx.Now*23.0+seed)

        // Lichthof am Kopf des Bolts
        let head = shift + length * (if look = CombatVfx.LookOrb then 0.08 else 0.32) / speed
        let halo = style.Halo
        // Zwei Plasmakugeln nebeneinander sollen auch im Bloom getrennte Kerne behalten.
        let hk = (if look = CombatVfx.LookOrb then 0.26 elif look = CombatVfx.LookPellets then 0.48 else 0.75) * lit
        if lit > 0.0 then
            InstanceBatch.pushTRS glow (x + vx * head) (y + vy * head) (z + vz * head) cx cy cz cw halo halo halo (style.R * hk) (style.G * hk) (style.B * hk) 1.0

        // Im Labor und bei freien Geschützen fehlt das mitbewegte Rohr aus pushShips.
        if not (mounted && shipMuzzles) && lit > 0.0 && flown < style.Flash then
            let k = CombatVfx.muzzleLight style flown
            let mx = x - vx * flown
            let my = y - vy * flown
            let mz = z - vz * flown
            let s = style.Muzzle * (0.55 + 0.45 * k)
            InstanceBatch.pushTRS glow mx my mz cx cy cz cw s s s (style.R * k) (style.G * k) (style.B * k) 1.0
            InstanceBatch.pushTRS glow mx my mz cx cy cz cw (s * 0.45) (s * 0.45) (s * 0.45) (style.CoreR * k) (style.CoreG * k) (style.CoreB * k) 1.0
    fx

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
    // Docksburg: dynamische Richtstrahlen, Scanner-Fächer, Stapellauf-Kielwasser,
    // Frost-Siegel, Rissprüfung-Anzeige, Brückenkopf-Ringe, Klarspüler-Dampf & UNIT-00.
    if scene.Trading && scene.Sector = KeplerLayout.sector then
        let t = world.Time
        let glow (p: Vec3) size r g b =
            InstanceBatch.push scene.GlowBatch p scene.Camera.Rotation (Vec3.one * size) r g b 1.0
        let ray (a: Vec3) (b: Vec3) thick r g bb =
            let d = b - a
            let len = Vec3.length d
            if len > 0.5 then
                InstanceBatch.push batch a (Quat.lookRotation d Vec3.up) (Vec3(thick, thick, len)) r g bb 1.0
        // 1. UNIT-00 (Auge + Wegweiserstrahl bei Begleitung)
        let uPos = KeplerRules.unit00GuidePos t
        glow uPos 18. 0.40 0.96 1.0
        match KeplerRules.unit00Target playerPosition with
        | Some tgt ->
            let dir = Vec3.normalize (tgt - uPos)
            ray uPos (uPos + dir * 240.0) 0.55 0.22 0.92 1.0
        | None -> ()
        // 2. Schub-Boje »Morgenstern« + Leitlinie zu Margas Wiege
        if not (KeplerRules.hasFlag KeplerRules.BitMorgenstern) then
            glow KeplerRules.MorgensternPos 18. 1.0 0.78 0.28
            let cradle = KeplerLayout.marga + Vec3(0., 0., -80.)
            glow cradle 22. 0.12 0.92 0.96
            if Vec3.distance KeplerRules.MorgensternPos cradle < 850.0 then
                ray KeplerRules.MorgensternPos cradle 0.45 0.14 0.88 0.95
        // 3. Laser-Richtbank »Lot & Schnur« (echte, pro Prisma gedrehte Strahlen!)
        for a, b in KeplerRules.lotBeamSegments () do
            ray a b 0.95 0.26 0.96 1.0
            glow b 12. 0.55 0.95 1.0
        // 4. Zählhof-Scanner (3-strahliger roter Such-Fächer je Scannerkopf)
        if not (KeplerCycle.isBlackout t) && not (KeplerRules.hasFlag KeplerRules.BitZaehlhof) then
            for c in KeplerCycle.zaehlhofScanners t do
                glow c 32. 1.0 0.14 0.10
                for dx in [ -42.; 0.; 42. ] do
                    ray c (c + Vec3(dx, -95., 0.)) 1.15 1.0 0.10 0.08
        // 5. Schrott-Karussell (glimmende Kerne der 3 wandernden Magnetringe)
        for r in KeplerCycle.karussellRings t do
            glow r 18. 0.20 0.92 1.0
        // 6. Großer Stapellauf (mehrsträngiges Kielwasser hinter dem 260-m-Rumpf)
        match KeplerCycle.launchHullPos t with
        | Some (hp, isManual, _) ->
            let cr, cg, cb = if isManual then 1.0, 0.86, 0.38 else 0.20, 0.88, 1.0
            glow (hp + Vec3(0., 0., 135.)) 42. cr cg cb
            for ox in [ -14.; 0.; 14. ] do
                ray (hp + Vec3(ox, 0., 130.)) (hp + Vec3(ox, 0., 620.)) (if ox = 0. then 2.6 else 1.2) cr cg cb
        | None -> ()
        // 7. Eis-Drydock »Nullpunkt«: nur intakte Frost-Siegel leuchten cyan
        if not (KeplerRules.hasFlag KeplerRules.BitEisDrydock) then
            for i in 0..2 do
                if (KeplerRules.FrostSeals &&& (1 <<< i)) = 0 then
                    glow (KeplerLayout.eisDrydock + KeplerRules.frostSealOffsets.[i]) 22. 0.15 0.92 1.0
        // 8. Klangkörper »Rissprüfung 06«: Platte 3 glimmt amber/frostig, gelöst = türkises Kreuz
        let p3 = KeplerLayout.risspruefung + Vec3((float KeplerRules.crackedPlateIndex - 1.5) * 116., 0., 8.)
        if KeplerRules.hasFlag KeplerRules.BitRisspruefung then
            ray (p3 + Vec3(-22., -22., 0.)) (p3 + Vec3(22., 22., 0.)) 1.3 0.12 0.94 0.96
            ray (p3 + Vec3(-22., 22., 0.)) (p3 + Vec3(22., -22., 0.)) 1.3 0.12 0.94 0.96
        else
            glow p3 (16. + 8. * abs (sin (t * 8.0))) 1.0 0.56 0.18
        // 9. Projekt »Brückenkopf«: jeder der 3 Spant-Ringe wechselt bernstein → türkis
        for i in 0..2 do
            let doneRing = KeplerRules.hasFlag KeplerRules.BitBrueckenkopf || (KeplerRules.HoloRings &&& (1 <<< i)) <> 0
            if doneRing then glow KeplerLayout.brueckenkopfRings.[i] 26. 0.12 0.94 1.0
            else glow KeplerLayout.brueckenkopfRings.[i] 22. 1.0 0.58 0.14
        // 10. Waschanlage »Klarspüler«: rotierende Bürstenbögen & wirbelnder Dampfnebel im Tunnel
        for dz in [ -52.; -24.; 0.; 24.; 52. ] do
            let a = t * 2.8 + dz * 0.07
            glow (KeplerLayout.klarspueler + Vec3(cos a * 26., sin a * 22., dz)) 32. 0.28 0.90 1.0
            glow (KeplerLayout.klarspueler + Vec3(-cos a * 18., -sin a * 18., dz)) 22. 0.78 0.96 1.0
        // 11. Schablone-07-Tafeln (dezent elfenbein-türkis)
        for i in 0..2 do
            if (KeplerRules.SchabloneSeen &&& (1 <<< i)) = 0 then
                glow KeplerLayout.schablone07.[i] 14. 0.85 0.92 1.0
        // 12. Ausreißer »Die Freigabe« am Frost-Krater
        if KeplerCycle.ReleaseBeacon && not (KeplerRules.hasFlag KeplerRules.BitFreigabe) then
            glow (KeplerLayout.frostKrater + Vec3(0., 165., 0.)) 44. 0.45 0.90 1.0
        // 13. Teststand 09: tosender Triebwerks-Schubstrahl mit 5 Mach-Rauten + Vorglühen
        let tsState = KeplerCycle.teststandState t
        if tsState = 1 then
            let p = 0.6 + 0.4 * abs (sin (t * 11.0))
            glow (KeplerLayout.teststand09 + Vec3(48., 0., 0.)) (42. * p) 1.0 0.42 0.10
        elif tsState = 2 then
            let jetStart = KeplerLayout.teststand09 + Vec3(45., 0., 0.)
            let jetEnd = KeplerLayout.teststand09 + Vec3(535., 0., 0.)
            ray jetStart jetEnd 14.0 1.0 0.56 0.14
            ray jetStart (KeplerLayout.teststand09 + Vec3(360., 0., 0.)) 6.5 1.0 0.92 0.68
            for k in 0..4 do
                let dx = 75. + float k * 82. + ((t * 240.0) % 82.0)
                let sz = max 18. (58. - float k * 8.)
                glow (KeplerLayout.teststand09 + Vec3(dx, 0., 0.)) sz 1.0 (0.68 - float k * 0.08) 0.22
        // 14. Schweißfenster / Schweiß-Gewitter: zuckende blauweiße Lichtbögen an 0412 & Jahrnull
        let weldOn = KeplerCycle.phase t = KeplerPhase.Schweissfenster || KeplerCycle.isWeldStorm t
        if weldOn then
            let storm = if KeplerCycle.isWeldStorm t then 1.55 else 1.0
            for idx, anchor in [ 0, KeplerLayout.k0412; 1, KeplerLayout.jahrnull ] do
                let pulse = max 0.0 (sin (t * 23.0 + float idx * 2.1) * sin (t * 17.3 + float idx))
                if pulse > 0.22 then
                    let pA = anchor + Vec3(sin (t * 3.1 + float idx) * 42., cos (t * 2.7) * 26., cos (t * 1.9) * 58.)
                    let pB = pA + Vec3(18., -14., 22.)
                    glow pA (36. * pulse * storm) 0.72 0.92 1.0
                    ray pA pB (1.1 * storm) 0.82 0.96 1.0
        // 15. Stille Helling »Wächter 01«: 6 grüne Katapult-Lauflichter entlang der Startröhre
        for k in 0..5 do
            let u = ((t * 2.4 + float k / 6.0) % 1.0)
            let p = KeplerLayout.stilleHelling + Vec3(0., 2., -125. + u * 250.)
            glow p (16. + 10. * sin (u * System.Math.PI)) 0.18 1.0 0.56
        // 16. Himmels-Treppe »Kabel 0«: steigender cyaner Express-Winden-Puls + Eis-Halo bei Kabine 3
        let liftU = (t * 0.16) % 1.0
        let liftY = KeplerLayout.kabel0Deep.Y + liftU * (KeplerLayout.kabel0Head.Y - KeplerLayout.kabel0Deep.Y)
        glow (Vec3(KeplerLayout.kabel0Head.X, liftY, KeplerLayout.kabel0Head.Z)) 34. 0.14 0.94 1.0
        glow KeplerLayout.kabel0Deep 48. 0.36 0.82 1.0
        // 17. Eis-Drydock »Nullpunkt«: schimmernde Kristall-Reflexe um die 00-AE-Kapsel
        for k in 0..2 do
            let a = t * 0.55 + float k * (2.0 * System.Math.PI / 3.0)
            glow (KeplerLayout.eisDrydock + Vec3(cos a * 68., sin (a * 1.3) * 34., sin a * 68.)) 16. 0.55 0.90 1.0
        // 18. Richt-Linse »Heimweh«: diegetischer gold-cyaner Teleskop-Sichtstrahl auf unbekannten Glanz!
        match KeplerRules.telescopeTargetPos playerPosition with
        | Some tgt ->
            let lens = KeplerLayout.heimweh
            let dir = Vec3.normalize (tgt - lens)
            ray lens (lens + dir * 1450.0) 0.75 0.65 0.96 0.82
            glow lens 32. 0.50 0.94 1.0
        | None -> ()
        // 19. Signal-Kran »Ruhrmark«: 2.200 m schwenkender Leuchtturm-Suchstrahl über dem Süd-Anflug!
        let craneHead = KeplerLayout.ruhrmark + Vec3(0., 126., 0.)
        let sweepDir = KeplerCycle.ruhrmarkSweep t
        ray craneHead (craneHead + sweepDir * 2200.0) 2.2 0.88 0.96 1.0
        glow craneHead 34. 0.94 0.98 1.0
        // 20. Schwerkraft-Pendel »Waagschale 07«: End-Baken schalten im Waagerecht-Fenster auf Grün!
        let wLocked = KeplerRules.hasFlag KeplerRules.BitWaagschale
        let wBal = KeplerCycle.waagschaleBalanced wLocked t
        let wAng = KeplerCycle.waagschaleAngle wLocked t
        let wr, wg, wb = if wBal then 0.18, 1.0, 0.56 else 1.0, 0.58, 0.12
        for sx in [ -168.; 168. ] do
            let pt = KeplerLayout.waagschale07 + Vec3(sx * cos wAng, 52. + sx * sin wAng, 0.)
            glow pt 26. wr wg wb
        // 21. Hüllen-Kammer »Druckprobe 11«: pulsierender 125 %-Overcharge-Kern (rot bei geschlossenem Schott!)
        let dState = KeplerCycle.druckprobeState (KeplerRules.hasWunder KeplerRules.WunderDruckprobe) t
        let dr, dg, db =
            match dState with
            | 0 -> 0.16, 0.92, 1.0
            | 1 -> 1.0, 0.62, 0.12
            | _ -> 1.0, 0.14, 0.10
        glow KeplerLayout.druckprobe11 (34. + 10. * abs (sin (t * 4.5))) dr dg db
        // 22. Schießstand »Blindgänger 04«: 5 Zielscheiben-Marker (bernstein = offen, grün = getroffen!)
        let discs = KeplerCycle.blindgaengerTargets t
        for i in 0..4 do
            let isHit = (KeplerRules.RangeHits &&& (1 <<< i)) <> 0
            if isHit then glow discs.[i] 16. 0.22 1.0 0.56
            else glow discs.[i] 22. 1.0 0.56 0.12
    // Nordermünd: Salut-Ringe, Gezeiten-Leitfeuer, Lotsenverband-Kielwasser, Dunkles Lot & Warnwellen
    if scene.Trading && scene.Sector = NordermuendLayout.sector then
        let t = world.Time
        let glow (p: Vec3) size r g b =
            InstanceBatch.push scene.GlowBatch p scene.Camera.Rotation (Vec3.one * size) r g b 1.0
        for i in 0 .. 2 do
            let doneRing = NordermuendRules.hasFlag NordermuendRules.BitKontorAcc || (NordermuendRules.KontorRings &&& (1 <<< i)) <> 0
            let r, g, b = if doneRing then 1.0, 0.84, 0.40 else 0.72, 0.34, 1.0
            glow NordermuendLayout.kontorRings.[i] 24. r g b
        // Binnenbecken-Fontäne
        let fountain = 0.75 + 0.25 * sin (t * 3.1)
        glow (NordermuendLayout.binnenbecken + Vec3(0., 34., 0.)) (38. * fountain) 0.96 0.88 0.62
        // Kaispitze Wellenkrone
        let kGlow = if NordermuendCycle.phase t = TidePhase.Stauwasser then 1.3 else 0.78
        glow (NordermuendLayout.kaispitze + Vec3(0., 96., 0.)) 42. (1.0 * kGlow) (0.86 * kGlow) (0.56 * kGlow)
        // Nordmark Glockenring
        let bellGlow = if NordermuendCycle.phase t = TidePhase.Stauwasser then 1.4 else 0.55
        glow (NordermuendLayout.nordmark + Vec3(0., 185., 0.)) 32. (1.0 * bellGlow) (0.76 * bellGlow) (0.34 * bellGlow)
        // Altona Schaltbojen + West-Leuchtturm
        for i in 0 .. 2 do
            let lit = NordermuendRules.hasFlag NordermuendRules.BitAltonaLit || (NordermuendRules.AltonaBuoys &&& (1 <<< i)) <> 0
            let r, g, b = if lit then 1.0, 0.82, 0.38 else 1.0, 0.52, 0.14
            glow (NordermuendLayout.altonaBuoy i) 16. r g b
        if NordermuendRules.hasFlag NordermuendRules.BitAltonaLit then
            glow (NordermuendLayout.altona + Vec3(0., 128., 0.)) 48. 1.15 0.92 0.52
        // Ruhefeld Bronzeschale
        if NordermuendRules.hasFlag NordermuendRules.BitRuhefeldLit then
            glow (NordermuendLayout.ruhefeld + Vec3(0., 26., 0.)) 30. 0.95 0.95 1.0
        // Lotsenverband Kielwasser (grüne Leitperlen)
        let cp, _, cf = NordermuendCycle.convoyPose t
        glow (cp + Vec3(0., 22., 0.)) 16. 0.18 1.0 0.52
        for k in 1 .. 6 do
            let wakePos = cp - cf * (50. + float k * 34.)
            glow wakePos (8. - float k * 0.7) 0.14 0.82 0.56
        // Dunkles Lot (violetter Doppelblitz)
        if NordermuendCycle.dunklesLotActive t then
            let lp = NordermuendCycle.dunklesLotPos t
            let pulse = 0.45 + 0.55 * abs (sin (t * 4.5))
            glow (lp + Vec3(0., 26., 0.)) (38. * pulse) 0.76 0.32 1.25
        // Sperrwerk Wellenwarnung
        let isWarn, isHit, wavePos = NordermuendCycle.surgeWave t
        if isWarn || isHit then
            let k = if isHit then 1.4 else 0.7 + 0.3 * sin (t * 14.0)
            glow (wavePos + Vec3(0., 80., 0.)) 62. (1.0 * k) (0.28 * k) (0.14 * k)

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
    InstanceBatch.clear scene.MissileTrailBatch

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
        elif kind = ParticleKind.MissileTrail then
            let span = Vec3(float d.[o+12],float d.[o+13],float d.[o+14])
            MissileVisuals.pushTrail scene.MissileTrailBatch scene.Camera.Position (Vec3(x,y,z)) span size t
                (float d.[o+9]) (float d.[o+10]) (float d.[o+11])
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

    ShipBreakup.push scene.World.Breakups (scene.World.Time - backstep) cameraRotation
        scene.HullFragments scene.VfxStreakBatch scene.GlowBatch scene.VfxRingBatch scene.Renderer.Lights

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

let private simulatorBatch (scene: Scene) hull =
    if hull = DuelFlight.WraithHull then scene.SimulatorWraith.Value
    else scene.HullBatches.[hull].Value

let private playerBatch (scene: Scene) =
    match scene.Training with
    | Some duel -> simulatorBatch scene duel.Hull
    | None -> scene.HullBatches.[scene.Fleet.Active].Value

let private playerShieldScale (scene: Scene) wraith =
    let player = scene.World.Player
    match scene.Fleet.Active with
    | 1 -> Vec3(3.25, 1.35, 3.65)
    | 2 when wraith -> player.ObbHalf * 1.16
    | 2 -> Vec3(2.45, 0.92, 2.75)
    | 3 -> Vec3(2.95, 1.05, 3.10)
    | ShipCatalog.Daa when player.IsDaaFrigate -> Vec3(8.9, 4.55, 16.4)
    | ShipCatalog.Raupe when player.IsRaupe -> Vec3(8.25, 5.85, 16.7)
    | _ -> Vec3(2.85, 1.05, 2.95)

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

    // Ein Blitz je tatsächlich feuerndem Rohr, auch bei Streuschüssen. Er folgt
    // der interpolierten Hülle und bleibt unabhängig von Fluggeschwindigkeit und Ladetakt.
    let shotFlash (ship: Ship) position rotation (style: CombatVfx.BoltStyle) =
        let k = CombatVfx.muzzleLight style (world.Time - ship.LastLaserAt - (1.0 - alpha) * PhysicsStep)
        if k > 0.0 && ship.LastLaserGuns <> 0 then
            let size = style.Muzzle * (0.32 + 0.38 * k)
            let gun bit point =
                if ship.LastLaserGuns &&& bit <> 0 then
                    pushEngineHalo scene position rotation point size (style.R*k) (style.G*k) (style.B*k)
                    let hot = k * k * 1.4
                    pushEngineHalo scene position rotation point (size * 0.42) (style.CoreR*hot) (style.CoreG*hot) (style.CoreB*hot)
            gun 1 ship.GunLeft
            gun 2 ship.GunRight
            if ship.IsDaaFrigate then
                gun 4 ShipHardpoints.daaGunLeft
                gun 8 ShipHardpoints.daaGunRight
            let center = position + Quat.rotateVec3 rotation ((ship.GunLeft + ship.GunRight) * 0.5)
            Lights.addPoint lights center.X center.Y center.Z (10.0 + style.Muzzle * 4.0) style.R style.G style.B (k * 1.1)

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
                let shieldScale = playerShieldScale scene wraith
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

    // Vor dem Angriff sind nur die abgestellten Rümpfe und ein einzelnes Arbeitslicht
    // sichtbar. Kein Feindkontakt im Radar, keine Abgasfahne und kein Ziel für Geschütze.
    if scene.Lookout >= 0 && scene.Phase = Salvaging && scene.Trading && tacticalFlight scene then
        let site = (Marauders.sites scene.Sector).[scene.Lookout]
        for i in 0 .. site.Roster.Length - 1 do
            let role, berth = site.Roster.[i], site.Berths.[i]
            let q = Quat.lookRotation ((currentSector scene).Outpost.Position - berth) Vec3.up
            InstanceBatch.push scene.EnemyBatches.[int role] berth q scene.EnemyScale 0.62 0.56 0.48 0.
            if i = 0 && scene.Time % 2.6 < 0.42 then
                let lamp = berth + Quat.rotateVec3 q ((EnemyProfiles.hull role).Beacon * scene.EnemyScale.X)
                pushBeacon lamp 0.45 1.5 0.77 0.19

    for i in 0 .. world.Enemies.Length - 1 do
        let enemy = world.Enemies.[i]

        if enemy.Alive then
            let position = Vec3.lerp enemy.PrevPosition enemy.Position alpha
            let rotation = Quat.slerp enemy.PrevRotation enemy.Rotation alpha
            let flash = enemy.HitFlash
            let brain = scene.Brains.[i]
            let profile = EnemyProfiles.profile brain.Role
            let hull = EnemyProfiles.hull brain.Role
            let size = scene.EnemyScale.X
            let at (point: Vec3) = position + Quat.rotateVec3 rotation (point * size)
            let training = FlightSchool.onRange scene.School.Step
            // Die Modelle tragen ihre Farben selbst; nur die Übungsdrohne bleibt ein Hologramm.
            // Piraten im Handelsflug fliegen dieselben Rümpfe verwittert und uneinheitlich getönt.
            let pirate = pirateEncounter scene
            let marauder = EnemyProfiles.isMarauder brain.Role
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
            let shot = CombatVfx.boltStyles.[CombatVfx.StyleEnemy + int brain.Role]
            if marauder then shotFlash enemy position rotation shot
            if not marauder && enemy.FireCooldown > enemy.FireInterval - 0.05 then
                pushBeacon gunLeft (muzzle * 1.3) 2.4 0.8 0.25
                pushBeacon gunRight (muzzle * 1.3) 2.4 0.8 0.25
                CombatLights.muzzle lights gunLeft gunRight muzzle (int brain.Role)
            elif brain.WeaponCharge > 0.0 then
                // Werte über 1 brennen den Kern zur festen Scheibe aus: auch auf Distanz ein greller Punkt.
                let charge = brain.WeaponCharge
                let pulse = 0.8 + 0.2 * sin (scene.Time * (14.0 + 34.0 * charge))
                let s = muzzle * (0.3 + 0.9 * charge) * pulse
                let r, g, b =
                    if marauder then shot.R * charge, shot.G * charge, shot.B * charge
                    else 2.4 * charge, 1.05 * charge, 0.22 * charge
                pushBeacon gunLeft s r g b
                pushBeacon gunRight s r g b
                for battery in hull.Batteries do
                    pushBeacon (at battery) s r g b
                if charge > 0.2 && (if marauder then brain.Role = EnemyRole.Clamp else brain.Role >= EnemyRole.Gunship) then
                    let bow = position + Quat.rotateVec3 rotation ((enemy.GunLeft + enemy.GunRight) * 0.5)
                    if marauder then Lights.addPoint lights bow.X bow.Y bow.Z (muzzle * 14.0) shot.R shot.G shot.B (1.5 * charge)
                    else Lights.addPoint lights bow.X bow.Y bow.Z (muzzle * 14.0) 1.0 0.7 0.3 (2.2 * charge)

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
            if marauder then
                // Alte Arbeitsleuchten mit unterschiedlich langen Schaltzyklen je Rumpf.
                if (scene.Time + float i * 0.56) % (1.3 + profile.ChargeTime) < 0.32 then
                    for strobe in hull.Strobes do
                        pushBeacon (at strobe) (0.36 * size) 1.55 0.85 0.28
            elif pirate then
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

    // Docksburg: dynamische WebGL-Punktlichter für Triebwerkstest, Stapellauf,
    // Schweißbögen, Waschanlage, Richtstrahl, Zählhof-Scanner & Dock 00.
    if scene.Trading && scene.Sector = KeplerLayout.sector then
        let t = scene.World.Time
        let pt (p: Vec3) rad r g b inten = Lights.addPoint lights p.X p.Y p.Z rad r g b inten
        match KeplerCycle.teststandState t with
        | 1 -> pt (KeplerLayout.teststand09 + Vec3(50., 0., 0.)) 220. 1.0 0.44 0.12 (1.2 + 0.6 * abs (sin (t * 10.)))
        | 2 -> pt (KeplerLayout.teststand09 + Vec3(140., 0., 0.)) 420. 1.0 0.62 0.22 2.8
        | _ -> ()
        match KeplerCycle.launchHullPos t with
        | Some (hp, isManual, _) ->
            let r, g, b = if isManual then 1.0, 0.82, 0.35 else 0.32, 0.88, 1.0
            pt (hp + Vec3(0., 0., 135.)) 340. r g b 2.4
        | None -> ()
        if KeplerCycle.phase t = KeplerPhase.Schweissfenster || KeplerCycle.isWeldStorm t then
            let f0 = max 0.0 (sin (t * 23.0) * sin (t * 17.3))
            if f0 > 0.2 then pt KeplerLayout.k0412 260. 0.72 0.92 1.0 (2.2 * f0)
            let f1 = max 0.0 (sin (t * 23.0 + 2.1) * sin (t * 17.3 + 1.0))
            if f1 > 0.2 then pt KeplerLayout.jahrnull 260. 0.72 0.92 1.0 (2.2 * f1)
        pt KeplerLayout.klarspueler 175. 0.16 0.88 1.0 1.4
        if not (KeplerCycle.isBlackout t) && not (KeplerRules.hasFlag KeplerRules.BitZaehlhof) then
            for c in KeplerCycle.zaehlhofScanners t do pt c 195. 1.0 0.14 0.10 1.7
        if KeplerCycle.Dock00Lit || KeplerCycle.glintIntensity t > 0.2 then
            pt KeplerLayout.dock00 155. 1.0 0.74 0.32 (if KeplerCycle.Dock00Lit then 1.6 else 0.9)
        // Punktlichter für Signal-Kran Ruhrmark, Druckprobe 11 & Waagschale 07
        pt (KeplerLayout.ruhrmark + Vec3(0., 126., 0.)) 320. 0.88 0.96 1.0 1.8
        let dp = KeplerCycle.druckprobeState (KeplerRules.hasWunder KeplerRules.WunderDruckprobe) t
        if dp = 0 then pt KeplerLayout.druckprobe11 260. 0.16 0.92 1.0 2.0
        elif dp = 2 then pt KeplerLayout.druckprobe11 220. 1.0 0.14 0.10 1.6
        if KeplerCycle.waagschaleBalanced (KeplerRules.hasFlag KeplerRules.BitWaagschale) t then
            pt (KeplerLayout.waagschale07 + Vec3(0., 52., 0.)) 240. 0.20 1.0 0.56 1.7
    // Nordermünd: luxuriöse HDR-Punktlichter (Platin/Gold, Glas-Kaispitze, Binnenbecken, Sperrwerk, Dunkles Lot)
    if scene.Trading && scene.Sector = NordermuendLayout.sector then
        let t = scene.World.Time
        let pt (p: Vec3) rad r g b inten = Lights.addPoint lights p.X p.Y p.Z rad r g b inten
        pt (NordermuendLayout.kaispitze + Vec3(0., 88., 0.)) 420. 1.0 0.88 0.62 2.4
        pt (NordermuendLayout.binnenbecken + Vec3(0., 45., 0.)) 480. 1.0 0.86 0.58 2.2
        pt (NordermuendLayout.nordmark + Vec3(0., 165., 0.)) 360. 1.0 0.74 0.34 2.0
        pt (NordermuendLayout.kontorEins + Vec3(-120., 40., 140.)) 340. 0.92 0.76 0.52 1.7
        pt (NordermuendLayout.reiherstieg + Vec3(NordermuendLayout.craneX (NordermuendCycle.craneBay t), 42., 70.)) 280. 1.0 0.60 0.14 2.1
        if NordermuendRules.hasFlag NordermuendRules.BitAltonaLit then
            pt (NordermuendLayout.altona + Vec3(0., 130., 0.)) 380. 1.0 0.84 0.44 2.6
        if NordermuendRules.hasFlag NordermuendRules.BitRuhefeldLit then
            pt (NordermuendLayout.ruhefeld + Vec3(0., 28., 0.)) 240. 0.94 0.94 1.0 1.8
        let isWarn, isHit, wavePos = NordermuendCycle.surgeWave t
        if isHit then pt wavePos 520. 0.42 0.78 1.0 2.8
        elif isWarn then pt wavePos 360. 1.0 0.24 0.12 (1.5 + 0.6 * abs (sin (t * 10.0)))
        if NordermuendCycle.dunklesLotActive t then
            pt (NordermuendCycle.dunklesLotPos t + Vec3(0., 24., 0.)) 240. 0.72 0.28 1.2 2.4

/// Spieler und Späher teilen Modell und Beleuchtung. Ausstoß, Zündung und
/// Marschflug folgen der Simulationszeit, auch bei einer Pause mitten im Start.
let private pushMissile (scene: Scene) alpha (m: HomingMissile) target =
    if m.Alive then
        let profile = m.Profile
        let look = profile.Appearance
        let pos = Vec3.lerp m.PrevPosition m.Position alpha
        let q = Quat.slerp m.PrevRotation m.Rotation alpha
        let tint, c = look.Tint, look.Exhaust
        InstanceBatch.push scene.MissileBatch pos q look.Scale tint.X tint.Y tint.Z 0.22
        match m.Decoy with
        | Some point -> InstanceBatch.push scene.GlowBatch point scene.Camera.Rotation (Vec3.one * 2.4) 1.6 1.1 0.38 1.0
        | None -> ()
        let burn = m.Age - (1.0-alpha)*PhysicsStep - profile.LaunchDelay
        if burn > 0.0 then
            let jet = MissileVisuals.steering m
            let power = Vec3.length jet
            if power > 0.0 then
                let axis = jet / power
                let vent = pos + Quat.forward q * (0.53*look.Scale.Z) + axis*(0.15*look.Scale.X)
                InstanceBatch.push scene.VfxStreakBatch (vent+jet*0.41) (Quat.lookRotation jet (Quat.forward q))
                    (Vec3(0.13,0.13,0.82*power)) 0.54 1.54 2.2 1.0
                InstanceBatch.push scene.GlowBatch vent scene.Camera.Rotation (Vec3.one*0.39) (0.4*power) power (1.9*power) 1.0
            let close = if m.Decoy.IsSome then 0.0 else MissileVisuals.approach pos target
            if close > 0.0 then
                let tip = pos + Quat.forward q * (1.12*look.Scale.Z)
                let k = close*close*(0.84 + 0.16*sin (burn*48.0))
                InstanceBatch.push scene.GlowBatch tip scene.Camera.Rotation (Vec3.one*(0.38+0.91*k)) (2.1*k) (0.58*k) (0.12*k) 1.0
            let nozzle = Vec3(0.0,0.0,MissileVisuals.Nozzle * look.Scale.Z)
            let ignition = exp (-burn*17.0)
            let thrust = min 1.0 (burn*40.0) * (1.0 + 0.60*ignition + 0.055*sin (burn*86.0))
            let length = look.FlameLength * thrust
            pushFlame scene pos q nozzle length (0.50*look.Scale.X) c.X c.Y c.Z
            pushFlame scene pos q nozzle (length*0.52) (0.21*look.Scale.X) 1.5 1.45 1.25
            let halo = (0.85 + min 2.4 (Vec3.distance scene.Camera.Position pos * 0.009)) * thrust
            pushEngineHalo scene pos q nozzle halo (c.X+0.2) (c.Y+0.2) (c.Z+0.2)
            let light = pos + Quat.rotateVec3 q (nozzle + Vec3.unitZ * 0.55)
            Lights.addPoint scene.Renderer.Lights light.X light.Y light.Z (6.0+ignition*12.0) c.X c.Y c.Z (thrust*1.6)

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
    InstanceBatch.clear view.MissileBatch
    for m in weapons.Rack.Missiles do
        if m.Alive then pushMissile view alpha m (Array.tryItem m.Target view.World.Enemies)
    for l in weapons.Launchers do
        let target =
            if l.Shot.Diverted then None
            elif l.Shot.Victim = Team.Player then Some view.World.Player
            else view.World.Wingman
        pushMissile view alpha l.Shot.Body target
        if l.Shot.Body.Alive && l.Shot.Diverted then
            InstanceBatch.push view.GlowBatch l.Shot.Decoy view.Camera.Rotation (Vec3(2.4,2.4,2.4)) 1.6 1.1 0.38 1.0

let private pushEquipmentAndMinerals (scene: Scene) (position: Vec3) (rotation: Quat) alpha =
    InstanceBatch.clear scene.CrystalBatch
    InstanceBatch.clear scene.TurretBaseBatch
    InstanceBatch.clear scene.TurretBatch
    pushDuelMissiles scene scene.Squadron.Weapons alpha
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
        let scale = Turret.headScale scene.World.Player
        let head = mount - Quat.forward turret.Rotation * (turret.Flash * 0.09 * scale)
        InstanceBatch.push scene.TurretBaseBatch mount rotation (Vec3(scale,1.0,scale)) 1.0 1.0 1.0 0.0
        InstanceBatch.push scene.TurretBatch head turret.Rotation (Vec3.one*scale) 1.0 1.0 1.0 0.0
        if turret.Flash > 0.0 then
            let gun = if turret.LastBarrel = 0 then ShipHardpoints.turretGunLeft else ShipHardpoints.turretGunRight
            let flash = turret.Flash
            pushEngineHalo scene head turret.Rotation (gun*scale) (scale*(0.28 + flash * 0.25)) (0.15 * flash) (1.5 * flash) (1.8 * flash)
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
            let travel = Vec3.distance f.Launch p
            let forward = Quat.forward q
            let burn = min 1.0 (max 0.0 ((travel-3.0)/6.0))
            if burn > 0.0 then
                pushFlame scene p q motor (4.2*burn) 0.31 1.45 0.51 0.10
                pushEngineHalo scene p q motor (1.9*burn) 1.05 0.39 0.065
                let nozzle = p-forward*1.08
                for i in 0 .. 9 do
                    let a = 4.6*float i
                    let b = min (travel-3.0) (a+4.6)
                    if b > a then
                        MissileVisuals.pushTrail scene.MissileTrailBatch scene.Camera.Position
                            (nozzle-forward*((a+b)*0.5)) (forward*(b-a)) 0.58 (1.0-a/46.0) 1.4 0.36 0.065
            let approach = max 0.0 (1.0 - Vec3.distance p CapitalFlight.position/110.0)
            if approach > 0.0 then
                InstanceBatch.push scene.GlowBatch (p+forward*1.2) scene.Camera.Rotation
                    (Vec3.one*(1.0+2.7*approach)) (2.1*approach) (0.53*approach) 0.08 1.0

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
    let wingBatch = scene.Squadron.Wing |> Option.bind (fun wing -> pushWingman scene wing alpha)
    pushParticles scene backstep
    pushLasers scene backstep (Some (position,hull,alpha)) |> ignore
    pushBeams scene position alpha
    pushEquipmentAndMinerals scene position hull alpha
    pushJumpGates scene position
    pushDust scene
    pushFreighters scene
    pushApproachBuoys scene
    pushCustomsShips scene position hull
    pushCustomsGlow scene

    // Zeichnen: erst deckend, dann additiv
    renderer.VeilDensity <- if scene.Trading then OuterRoutes.veilDensity scene.Sector camera.Position scene.World.Time else 0.
    let struct (hazeNear, hazeFar) =
        if scene.Trading && scene.Sector = 1 then HeatRules.sectorHaze SlagCycle.FilterStage position.Y
        elif scene.Trading && scene.Sector = EchoLayout.sector then
            let k = max 0. (min 1. ((850. - Vec3.distance position EchoLayout.hole) / 550.))
            let mist = k * (if EchoCycle.pulse scene.Time then 1. else 0.72)
            let struct (near,far) = Universe.haze scene.Sector
            struct (near - 1020.*mist, far - 7920.*mist)
        else Universe.haze (if scene.Trading then scene.Sector else -1)
    renderer.HazeNear <- hazeNear
    renderer.HazeFar <- hazeFar
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    Frustum.update scene.AsteroidFrustum renderer.ViewProj
    let facilities =
        scene.CivilStations.[sectorIndex scene]
        |> Array.choose (fun (site,batches) ->
            let p = site.Position
            let range = hazeFar+site.Radius
            if Vec3.distanceSq camera.Position p < range*range &&
               Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z site.Radius then
                let view = batches.Value
                match Discovery.forSight (sectorIndex scene) site.Name with
                | Some ({ Source = Workshop i } as place) ->
                    let doneHere = Discovery.stage place = DiscoveryStage.Examined
                    let size = max 10. (min 44. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (OfenSurvey.lamp OfenSites.all.[i] doneHere scene.Time)
                | Some place when place.Sector = EchoLayout.sector ->
                    let size = max 7. (min 54. (Vec3.distance camera.Position p * 0.010))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (EchoRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | Some place when place.Sector = ThetaLayout.sector ->
                    let size = max 8. (min 60. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (ThetaRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | Some place when place.Sector = KeplerLayout.sector ->
                    let size = max 8. (min 56. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (KeplerRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | Some place when place.Sector = NordermuendLayout.sector ->
                    let size = max 8. (min 58. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (NordermuendRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | _ -> CivilStations.prepare view scene.World.Time camera.Rotation
                Some view
            else None)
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
    wingBatch |> Option.iter (Renderer.drawShadow renderer)
    for batch in scene.Outfit.Visible do Renderer.drawShadow renderer batch
    WeaponVisuals.each (Renderer.drawShadow renderer) scene.Hardware
    for batch in scene.DeckCargoBatches do Renderer.drawShadow renderer batch
    for batch in scene.EnemyBatches do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.StationBatches.[sectorIndex scene].Value
    for view in facilities do
        if Vec3.distance position view.Site.Position < view.Site.Radius + shadowSpan*1.75 then
            for batch in view.Hulls do
                if batch.Blend = Opaque then Renderer.drawShadow renderer batch
    for site,batch in wrecks do
        if Vec3.distanceSq position site.Position < 420.0*420.0 then
            Renderer.drawShadow renderer batch
    drawCustomsShadow scene
    Renderer.drawShadow renderer scene.FreighterBatch
    for batch in scene.Traffic.Hulls do Renderer.drawShadow renderer batch
    for batch in scene.Traffic.Gear do Renderer.drawShadow renderer batch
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
    Renderer.draw renderer scene.HullFragments
    Renderer.draw renderer scene.HullBatches.[scene.Fleet.Active].Value
    wingBatch |> Option.iter (Renderer.draw renderer)
    for batch in scene.Outfit.Visible do Renderer.draw renderer batch
    WeaponVisuals.each (Renderer.draw renderer) scene.Hardware
    for batch in scene.DeckCargoBatches do Renderer.draw renderer batch
    for batch in scene.EnemyBatches do Renderer.draw renderer batch
    let sector = sectorIndex scene
    Renderer.draw renderer scene.StationBatches.[sector].Value
    for view in facilities do
        for batch in view.Hulls do
            if batch.Blend = Opaque then Renderer.draw renderer batch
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
        // Docksburg: echte prozedurale 3D-Modelle für Stapellauf, Helling-Zug, Morgenstern,
        // UNIT-00, Eichkurs-Ring, Karussell-Spulen, 00-AE-Bögen & Tor-Charakterrahmen.
        if sector = KeplerLayout.sector then
            let kv = getKeplerVisuals renderer
            let t = scene.World.Time
            let pushOne b (pos: Vec3) (rot: Quat) =
                InstanceBatch.clear b
                InstanceBatch.push b pos rot Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer b
            // 1. Stapellauf-Rumpf (260 m)
            match KeplerCycle.launchHullPos t with
            | Some (hp, _, _) when visible hp 260. -> pushOne kv.LaunchHull hp Quat.identity
            | _ -> ()
            // 2. Helling-Zug »Langer Kerl« (380 m Rumpfsektion mit offenem Mittelspalt)
            let hPos, hRot = KeplerCycle.hellingZugPose t
            if visible hPos 280. then pushOne kv.HellingZug hPos hRot
            // 3. Schub-Boje »Morgenstern« (lose schiebbar oder dauerhaft an Margas Bug!)
            if visible KeplerRules.MorgensternPos 60. then
                let mRot =
                    if KeplerRules.hasFlag KeplerRules.BitMorgenstern then Quat.identity
                    else Quat.fromAxisAngle Vec3.up (t * 0.45)
                pushOne kv.Morgenstern KeplerRules.MorgensternPos mRot
            // 4. UNIT-00 (schaut bei Begleitung auf das nächste unentdeckte Ziel!)
            let uPos = KeplerRules.unit00GuidePos t
            if visible uPos 45. then
                let uRot =
                    match KeplerRules.unit00Target position with
                    | Some tgt -> Quat.lookRotation (tgt - uPos) Vec3.up
                    | None -> Quat.fromAxisAngle Vec3.up (t * 0.35)
                pushOne kv.Unit00 uPos uRot
            // 5. Schlepper-Eichkurs: echter 140-m-Durchflugring
            let hoopOpt =
                if KeplerRules.EichkursActive && KeplerRules.EichkursRing < KeplerLayout.eichkursRings.Length then
                    Some KeplerLayout.eichkursRings.[KeplerRules.EichkursRing]
                elif KeplerCycle.phase t = KeplerPhase.Schweissfenster then
                    Some KeplerLayout.eichkursRings.[0]
                else None
            match hoopOpt with
            | Some hp when visible hp 110. -> pushOne kv.EichkursHoop hp (Quat.fromAxisAngle Vec3.unitZ (t * 0.4))
            | _ -> ()
            // 6. Schrott-Karussell: 3 rotierende Magnet-Fangringe
            InstanceBatch.clear kv.MagnetRing
            let mRings = KeplerCycle.karussellRings t
            for i in 0..mRings.Length - 1 do
                if visible mRings.[i] 60. then
                    InstanceBatch.push kv.MagnetRing mRings.[i] (Quat.fromAxisAngle Vec3.up (t * 1.1 + float i)) Vec3.one 1. 1. 1. 0.
            if kv.MagnetRing.Count > 0 then Renderer.draw renderer kv.MagnetRing
            // 7. 6 weitere monumentale 00-AE-Bögen entlang der Null-Achse (ohne Kollisionsblockade!)
            InstanceBatch.clear kv.NullArch
            for i in 0..KeplerLayout.nullAchseArches.Length - 1 do
                let ap = KeplerLayout.nullAchseArches.[i]
                if i <> 3 && visible ap 260. then
                    InstanceBatch.push kv.NullArch ap Quat.identity Vec3.one 1. 1. 1. 0.
            if kv.NullArch.Count > 0 then Renderer.draw renderer kv.NullArch
            // 8. Drei Charakter-Rahmen für die Option-B-Tore
            let secDef = currentSector scene
            if secDef.Gates.Length >= 3 then
                let drawGateArch b (g: JumpGate) =
                    let rot = Universe.gateRotation secDef g
                    if visible g.Position 220. then pushOne b (g.Position - Quat.rotateVec3 rot (Vec3(0., 0., -38.))) rot
                drawGateArch kv.GateHelios secDef.Gates.[0]
                drawGateArch kv.GateDrift secDef.Gates.[1]
                drawGateArch kv.GateMorgen secDef.Gates.[2]
            // 9. Drehstuhl 02: aktiv rotierender Innen-Rotor (verlangsamt sich ruhig nach Verriegelung!)
            if visible KeplerLayout.drehstuhl 185. then
                let spinRate = if KeplerRules.hasFlag KeplerRules.BitDrehstuhl then 0.18 else 1.35
                pushOne kv.DrehstuhlRotor KeplerLayout.drehstuhl (Quat.fromAxisAngle Vec3.unitZ (t * spinRate))
            // 10. Begleitschlepper an Stapellauf-Rumpf & Helling-Zug (sichtbare Schlepper-Arbeit!)
            InstanceBatch.clear kv.TugEscort
            match KeplerCycle.launchHullPos t with
            | Some (hp, _, _) when visible hp 300. ->
                for sx in [ -56.; 56. ] do
                    InstanceBatch.push kv.TugEscort (hp + Vec3(sx, 12., -65.)) Quat.identity Vec3.one 1. 1. 1. 0.
            | _ -> ()
            if visible hPos 300. then
                let side = Quat.rotateVec3 hRot (Vec3(58., 0., -155.))
                InstanceBatch.push kv.TugEscort (hPos + side) hRot Vec3.one 1. 1. 1. 0.
                InstanceBatch.push kv.TugEscort (hPos - side) hRot Vec3.one 1. 1. 1. 0.
            if kv.TugEscort.Count > 0 then Renderer.draw renderer kv.TugEscort
            // 11. R11-Ausbaurippen an Kiellegung 0412 (2 Rippen je fertiger Baustufe 1..3!)
            let stage0412 = KeplerCycle.BuildStage
            if stage0412 > 0 && visible KeplerLayout.k0412 220. then
                InstanceBatch.clear kv.BuildRib
                let ribCount = min 6 (stage0412 * 2)
                for i in 0 .. ribCount - 1 do
                    let dz = (float i - 2.5) * 34.0
                    InstanceBatch.push kv.BuildRib (KeplerLayout.k0412 + Vec3(0., 0., dz)) (Quat.fromAxisAngle Vec3.up 0.9) Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer kv.BuildRib
            // 12. Schwerkraft-Pendel »Waagschale 07«: 340 m live schwingender Messingbalken!
            if visible KeplerLayout.waagschale07 260. then
                let wAng = KeplerCycle.waagschaleAngle (KeplerRules.hasFlag KeplerRules.BitWaagschale) t
                pushOne kv.WaagschaleBeam (KeplerLayout.waagschale07 + Vec3(0., 52., 0.)) (Quat.fromAxisAngle Vec3.unitZ wAng)
            // 13. Hüllen-Kammer »Druckprobe 11«: zwei bewegte Sektions-Schotten (gleiten auf & zu!)
            if visible KeplerLayout.druckprobe11 240. then
                let dState = KeplerCycle.druckprobeState (KeplerRules.hasWunder KeplerRules.WunderDruckprobe) t
                let openShift = if dState = 0 then 64.0 elif dState = 1 then 34.0 + 4.0 * sin (t * 28.0) else 0.0
                InstanceBatch.clear kv.DruckprobeShutter
                InstanceBatch.push kv.DruckprobeShutter (KeplerLayout.druckprobe11 + Vec3(openShift, 0., -152.)) Quat.identity Vec3.one 1. 1. 1. 0.
                InstanceBatch.push kv.DruckprobeShutter (KeplerLayout.druckprobe11 + Vec3(-openShift, 0., 152.)) Quat.identity Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer kv.DruckprobeShutter
            // 14. Schießstand »Blindgänger 04«: 5 kreisende gepanzerte Schießscheiben!
            if visible KeplerLayout.blindgaenger04 400. then
                InstanceBatch.clear kv.TargetDisc
                let discs = KeplerCycle.blindgaengerTargets t
                for i in 0..4 do
                    let isHit = (KeplerRules.RangeHits &&& (1 <<< i)) <> 0
                    let rot = if isHit then Quat.fromAxisAngle Vec3.unitX (System.Math.PI * 0.5) else Quat.fromAxisAngle Vec3.up (t * 0.8 + float i)
                    InstanceBatch.push kv.TargetDisc discs.[i] rot Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer kv.TargetDisc
        if sector = NordermuendLayout.sector then
            let nv = getNordermuendVisuals renderer
            let t = scene.World.Time
            let visible p r =
                Vec3.distanceSq camera.Position p < (hazeFar + r) * (hazeFar + r)
                && Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z r
            // 1. Fluttore Speicherblock IV (schieben bei Ebbe/Stauwasser/Nippzeit auseinander)
            if visible NordermuendLayout.speicherIV 280. then
                let openShift = 42.0 * NordermuendCycle.floodDoorFactor t
                InstanceBatch.clear nv.FloodDoor
                InstanceBatch.push nv.FloodDoor (NordermuendLayout.speicherIV + Vec3(-42. - openShift, -18., 165.)) Quat.identity Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.FloodDoor (NordermuendLayout.speicherIV + Vec3(42. + openShift, -18., 165.)) Quat.identity Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer nv.FloodDoor
            // 2. Portalkräne + angehängte Container am Containerterminal Reiherstieg
            if visible NordermuendLayout.reiherstieg 420. then
                InstanceBatch.clear nv.GantryCrane
                InstanceBatch.clear nv.Container
                for i in 0 .. 5 do
                    let cx = NordermuendLayout.craneX i + NordermuendCycle.craneOffset i t
                    let basePos = NordermuendLayout.reiherstieg + Vec3(cx, 12., 0.)
                    InstanceBatch.push nv.GantryCrane basePos Quat.identity Vec3.one 1. 1. 1. 0.
                    let hoistY = NordermuendCycle.craneHoist i t
                    InstanceBatch.push nv.Container (basePos + Vec3(0., hoistY, 82.)) Quat.identity Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer nv.GantryCrane
                Renderer.draw renderer nv.Container
            // 3. Sperrwerk »Sturmflut«: 6 rotierende Sektortore + Wellenfront
            if visible NordermuendLayout.sperrwerk 760. then
                let ang = NordermuendCycle.barrierAngle t
                let gateRot = Quat.fromAxisAngle Vec3.unitX ang
                InstanceBatch.clear nv.BarrierGate
                for i in 0 .. 5 do
                    InstanceBatch.push nv.BarrierGate (NordermuendLayout.sperrwerkPier i + Vec3(0., -16., 0.)) gateRot Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer nv.BarrierGate
                let isWarn, isHit, wavePos = NordermuendCycle.surgeWave t
                if isWarn || isHit then
                    InstanceBatch.clear nv.SurgeWave
                    let alpha = if isHit then 0.92 else 0.35 + 0.25 * abs (sin (t * 8.0))
                    InstanceBatch.push nv.SurgeWave wavePos Quat.identity Vec3.one alpha alpha alpha alpha
                    Renderer.draw renderer nv.SurgeWave
            // 4. Kammerschleuse »Osttor«: 4 Flügeltore
            if visible NordermuendLayout.schleuse 240. then
                let southOpen = if NordermuendRules.LockStage = 0 then 0.72 else 0.0
                let northOpen = if NordermuendRules.LockStage >= 2 then 0.72 else 0.0
                InstanceBatch.clear nv.LockLeaf
                InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(-20., 0., 84.)) (Quat.fromAxisAngle Vec3.up (-southOpen)) Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(20., 0., 84.)) (Quat.fromAxisAngle Vec3.up southOpen) Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(-20., 0., -84.)) (Quat.fromAxisAngle Vec3.up northOpen) Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(20., 0., -84.)) (Quat.fromAxisAngle Vec3.up (-northOpen)) Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer nv.LockLeaf
            // 5. Lotsenverband »Norderstrom«: Lotsenboot + 2 Schuten
            let cp, crot, cfwd = NordermuendCycle.convoyPose t
            if visible cp 340. then
                InstanceBatch.clear nv.PilotLead
                InstanceBatch.clear nv.ConvoyBarge
                InstanceBatch.push nv.PilotLead cp crot Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.ConvoyBarge (cp - cfwd * 96.) crot Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.ConvoyBarge (cp - cfwd * 224.) crot Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer nv.PilotLead
                Renderer.draw renderer nv.ConvoyBarge
            // 6. Dunkles Lot (nur im Ausreißer-Ebbe-Fenster)
            if NordermuendCycle.dunklesLotActive t then
                let lp = NordermuendCycle.dunklesLotPos t
                if visible lp 80. then
                    InstanceBatch.clear nv.DunklesLot
                    InstanceBatch.push nv.DunklesLot lp (Quat.fromAxisAngle Vec3.up (t * 0.35)) Vec3.one 1. 1. 1. 0.
                    Renderer.draw renderer nv.DunklesLot
            // 7. Uhrzeiger auf Turm »Nordmark« (4 Zifferblätter, synchron zum Gezeitentakt)
            if visible NordermuendLayout.nordmark 280. then
                let clockAng = -(NordermuendCycle.localTime t / NordermuendCycle.Period) * 2.0 * System.Math.PI
                InstanceBatch.clear nv.ClockHand
                InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(0., 82., 46.8)) (Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(0., 82., -46.8)) (Quat.fromAxisAngle Vec3.up System.Math.PI * Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(46.8, 82., 0.)) (Quat.fromAxisAngle Vec3.up (System.Math.PI * 0.5) * Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
                InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(-46.8, 82., 0.)) (Quat.fromAxisAngle Vec3.up (-System.Math.PI * 0.5) * Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
                Renderer.draw renderer nv.ClockHand
    let origin = archivePosition scene sector
    if Frustum.intersectsSphere scene.AsteroidFrustum origin.X origin.Y origin.Z 9.0 then
        let batch = scene.RelicBatches.[sector].Value
        InstanceBatch.clear batch
        InstanceBatch.push batch origin (Recovery.rotation (currentSector scene).Outpost.Kind) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer batch
    Renderer.draw renderer scene.FreighterBatch
    for batch in scene.Traffic.Hulls do Renderer.draw renderer batch
    for batch in scene.Traffic.Gear do Renderer.draw renderer batch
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
    for view in facilities do
        for batch in view.Hulls do
            if batch.Blend = Alpha then Renderer.draw renderer batch
    Renderer.draw renderer scene.DustBatch
    Renderer.draw renderer scene.Landmarks.Horizon
    for view in facilities do Renderer.draw renderer view.Signals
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
    Renderer.draw renderer scene.MissileTrailBatch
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
        if tacticalFlight scene && scene.World.Player.Alive then
            let weapons = scene.Squadron.Weapons
            let sys = scene.World.Player.Systems
            if scene.Phase = Fighting || sys.Heat > 0.01 || sys.Power <> CombatCore.Priority.Balanced || sys.Directed then
                DuelUi.drawSystems scene.World hud weapons false
            if scene.Phase = Fighting then
                DuelUi.drawThreat scene.World weapons hud "1"
                DuelUi.drawCompanion scene.World scene.Squadron.Wing hud renderer.ViewProj alpha
        if scene.World.Player.Alive then DuelUi.drawLock scene.Squadron.Weapons hud
        if (scene.Sortie.Role = 0 || scene.Blockade.Lifted) && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
            // Funkstille im Totfeld: keine Fernkontakte, auch nicht die Station.
            if not hud.Silence then Hud.drawStation hud renderer.ViewProj (Renderer.aspect renderer) (currentSector scene).Outpost position (dockBlocked scene)
            if scene.Trading && scene.School.Step = FlightSchool.Off && not hud.Silence then
                Hud.drawJumpGates hud renderer.ViewProj (currentSector scene) position
                Hud.drawTraffic hud renderer.ViewProj scene.Traffic position
                Hud.drawWrecks hud renderer.ViewProj sector scene.WreckSalvage position
                Hud.drawSectorOps hud renderer.ViewProj (Renderer.aspect renderer) sector (if sectorOps.Active then None else sectorOps.Current) scene.PortPackets scene.PortLinkTime scene.World.Asteroids position scene.OuterFlight scene.World.Time scene.Poi
                Hud.drawSights hud renderer.ViewProj sector position
                let driftPos = movingContact scene sector
                Hud.drawDrift hud renderer.ViewProj sector (if scene.Trading then DriftStream.orbit sector else None) driftPos position
                Hud.drawSpur hud renderer.ViewProj (Renderer.aspect renderer) sector driftPos position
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
            // Funkstille im Totfeld: keine Fernkontakte, auch nicht die Station.
            if not hud.Silence then Hud.drawStation hud renderer.ViewProj (Renderer.aspect renderer) (currentSector scene).Outpost position (dockBlocked scene)
            if scene.Trading && scene.School.Step = FlightSchool.Off && not hud.Silence then
                Hud.drawJumpGates hud renderer.ViewProj (currentSector scene) position
                Hud.drawTraffic hud renderer.ViewProj scene.Traffic position
                Hud.drawWrecks hud renderer.ViewProj sector scene.WreckSalvage position
                Hud.drawSectorOps hud renderer.ViewProj (Renderer.aspect renderer) sector (if sectorOps.Active then None else sectorOps.Current) scene.PortPackets scene.PortLinkTime scene.World.Asteroids position scene.OuterFlight scene.World.Time scene.Poi
                Hud.drawSights hud renderer.ViewProj sector position
                let driftPos = movingContact scene sector
                Hud.drawDrift hud renderer.ViewProj sector (if scene.Trading then DriftStream.orbit sector else None) driftPos position
                Hud.drawSpur hud renderer.ViewProj (Renderer.aspect renderer) sector driftPos position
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
            scene.HullFragments
            scene.VfxStreakBatch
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

let mutable private labOpen = false
let mutable private labSession: (Scene * CombatLab.State) option = None

let private loadLab (menu: Scene) (state: CombatLab.State option) =
    if not labOpen then Sound.unlock menu.Sound
    labOpen <- true
    (document.getElementById "flight-menu").hidden <- true
    Input.reset menu.Input
    menu.Input.UiMode <- true
    menu.Input.SaveDialogOpen <- true
    GpuParticles.clear menu.GpuParticles
    Hud.clear menu.Hud
    Sound.setMusicCombat menu.Sound false
    Sound.setSceneMode menu.Sound 0
    labSession <-
        state |> Option.map (fun s ->
            let fleet = ShipCatalog.create ()
            fleet.Active <- DuelFlight.catalogHull s.Config.Blue.Hull
            fleet.Kit <- s.Config.Blue.Kit
            let camera, hud =
                match labSession with
                | Some (previous, old) when obj.ReferenceEquals(old.Config, s.Config) -> previous.Camera, previous.Hud
                | _ -> Camera.create (), Hud.create menu.Hud.Canvas
            let view =
                { menu with World = s.World; Brains = Array.init s.Red.Length AI.createBrain
                            Camera = camera; Hud = hud; Fleet = fleet
                            State = Playing; Trading = false; School = FlightSchool.create (); Sortie = CapitalFlight.create ()
                            CombatLights = CombatLights.create (); Time = s.World.Time; LastTimestamp = -1.0 }
            resizeHud view.Hud
            view, s)

let private exitLab (menu: Scene) =
    labOpen <- false
    labSession <- None
    Input.reset menu.Input
    menu.Input.UiMode <- true
    menu.Input.SaveDialogOpen <- false
    menu.LastTimestamp <- -1.0
    GpuParticles.clear menu.GpuParticles
    resizeHud menu.Hud
    Hud.clear menu.Hud
    setState menu Menu

let private frameLab (view: Scene) (s: CombatLab.State) timestamp =
    let renderer, camera = view.Renderer, view.Camera
    let elapsed = if view.LastTimestamp < 0.0 then 0.0 else max 0.0 (min 0.1 ((timestamp - view.LastTimestamp) / 1000.0))
    view.LastTimestamp <- timestamp
    // Keine Missionsereignisse, Belohnungen oder Statistik des Spielstands auslösen.
    let observe () =
        for event in s.World.Events do
            CombatLights.observe view.CombatLights s.World event
            match event with
            | LaserFired(team, position, _) ->
                let side = if team = Team.Enemy then s.Config.Red else s.Config.Blue
                Sound.laserAt view.Sound (team <> Team.Enemy) position false 0 side.Kit 0
            | ChenFired p -> Sound.chenDefense view.Sound p
            | Intercepted(p,_) -> Sound.explosionAt view.Sound 0.45 p
            | ShipDestroyed(_, position, _) -> Sound.explosionAt view.Sound 1.5 position
            | _ -> ()
    let controls = CombatLabView.advance elapsed observe
    view.Time <- s.World.Time
    if Renderer.resize renderer then resizeHud view.Hud
    let center = CombatLabView.positionCamera s camera controls (Renderer.aspect renderer) elapsed
    Sound.setListener view.Sound camera.Position camera.Rotation
    Sound.setSceneMode view.Sound (if controls.Running then 1 else 2)
    Sound.setMusicCombat view.Sound controls.Running
    Lights.clearPoints renderer.Lights
    GpuParticles.setClock view.GpuParticles view.Time
    pushFlashLights view
    CombatLights.push view.CombatLights renderer.Lights view.Time
    CombatLights.bolts renderer.Lights view.World view.Brains false false 0.0
    pushParticles view 0.0
    OutfitVisuals.clear view.Outfit
    let fx = pushLasers view 0.0 None
    // Nach den Partikeln, sonst löscht pushParticles das Leuchten der Täuschkörper.
    InstanceBatch.clear view.MissileBatch
    let missiles (rack: MissileRack) (targets: CombatLab.Pilot[]) =
        for m in rack.Missiles do
            if m.Alive then pushMissile view 1.0 m (Array.tryItem m.Target targets |> Option.map (fun p -> p.Ship))
    missiles s.BlueRack s.Red
    missiles s.RedRack s.Blue
    InstanceBatch.clear view.BeamBatch
    for pilot in Array.append s.Blue s.Red do
        match pilot.Beam with
        | Some beam when pilot.Ship.Alive && beam.Charge > 0.0 ->
            let hit = if beam.Firing then beam.Impact else beam.Emitter
            BeamVisuals.push view.BeamBatch view.GlowBatch renderer.Lights camera.Rotation view.Time beam beam.Emitter hit 0.6
        | _ -> ()
    let rocks =
        if s.World.Asteroids.Count = 0 then Array.empty
        else
            Frustum.update view.AsteroidFrustum renderer.ViewProj
            let batches = view.AsteroidBatches.[0].Value
            pushAsteroids view batches 0.0
            batches
    InstanceBatch.clear view.ShieldBatch
    InstanceBatch.clear view.ExhaustBatch
    InstanceBatch.clear view.EngineHaloBatch
    let blue, red = simulatorBatch view s.Config.Blue.Hull, simulatorBatch view s.Config.Red.Hull
    let batches = if obj.ReferenceEquals(blue, red) then [| blue |] else [| blue; red |]
    for batch in batches do InstanceBatch.clear batch
    let ships (side: CombatLab.Pilot[]) hull batch r g b =
        let engines =
            if hull = DuelFlight.WraithHull then StealthWingMeshes.wraithDrives
            else PlayerMeshes.hulls.[hull].Engines
        for pilot in side do
            let ship = pilot.Ship
            if ship.Alive then
                let p, q, flash = ship.Position, ship.Rotation, ship.HitFlash
                WeaponVisuals.defense fx view.Hardware ship p q true pilot.Defense
                if pilot.Beam.IsNone then
                    WeaponVisuals.mounts fx ship p q view.Outfit true (ship.IsDaaFrigate || ship.IsRaupe) false
                InstanceBatch.push batch p q Vec3.one (r+flash) (g+flash) (b+flash) (flash*0.35)
                for nozzle, radius in engines do
                    pushEngineHalo view p q nozzle (2.4*radius) r g b
                    pushFlame view p q nozzle (0.5+1.6*ship.Controls.Throttle+3.4*ship.Boost) radius r g b
                if ship.ShieldFlash > 0.01 then
                    let f = ship.ShieldFlash
                    InstanceBatch.push view.ShieldBatch (p+Quat.rotateVec3 q ship.ObbCenter) q (ship.ObbHalf*1.2) (r*f) (g*f) (b*f) 1.0
    ships s.Blue s.Config.Blue.Hull blue 0.46 1.2 1.7
    ships s.Red s.Config.Red.Hull red 1.7 0.68 0.43
    renderer.VeilDensity <- 0.0
    let struct (near, far) = Universe.haze -1
    renderer.HazeNear <- near
    renderer.HazeFar <- far
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    Renderer.beginShadows renderer center Layout.ShadowRadius
    for batch in batches do Renderer.drawShadow renderer batch
    for batch in view.Outfit.Visible do Renderer.drawShadow renderer batch
    WeaponVisuals.each (Renderer.drawShadow renderer) view.Hardware
    for batch in rocks do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer view.MissileBatch
    Renderer.endShadows renderer
    SkyBackdrop.draw renderer view.Sky camera 0
    for batch in rocks do Renderer.draw renderer batch
    for batch in batches do Renderer.draw renderer batch
    for batch in view.Outfit.Visible do Renderer.draw renderer batch
    WeaponVisuals.each (Renderer.draw renderer) view.Hardware
    Renderer.draw renderer view.MissileBatch
    Renderer.draw renderer view.DebrisBatch
    Renderer.draw renderer view.HullFragments
    Renderer.draw renderer view.ShieldBatch
    Renderer.draw renderer view.LaserBatch
    Renderer.draw renderer view.VfxRingBatch
    Renderer.draw renderer view.VfxStreakBatch
    Renderer.draw renderer view.MissileTrailBatch
    if view.BeamBatch.Count > 0 then Renderer.draw renderer view.BeamBatch
    Renderer.draw renderer view.GlowBatch
    Renderer.draw renderer view.ExhaustBatch
    Renderer.draw renderer view.EngineHaloBatch
    GpuParticles.draw renderer view.GpuParticles camera.View camera.Fov 0.0 0.0 0.0
    Renderer.setEffects renderer 0.0 0.0
    Renderer.endFrame renderer
    CombatLabView.drawMarkers view.Hud renderer.ViewProj s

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
    fleet.Active <- DuelFlight.catalogHull s.Hull
    // Klang und Mündungsfeuer richten sich nach der gewählten Bordwaffe.
    fleet.Kit <- s.Kit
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

let private pushDuelShields (view: Scene) alpha =
    let draw (ship: Ship) scale =
        if ship.ShieldFlash > 0.02 then
            let q = Quat.slerp ship.PrevRotation ship.Rotation alpha
            let p = Vec3.lerp ship.PrevPosition ship.Position alpha
            let size = Vec3.one * (0.12 * ship.Radius)
            DuelFeedback.shieldWave ship scale (fun local intensity ->
                InstanceBatch.push view.GlowBatch (p + Quat.rotateVec3 q local) view.Camera.Rotation size
                    (0.35*intensity) (1.8*intensity) (3.4*intensity) 1.0)
    let s = view.Training.Value
    let p = s.World.Player
    if view.Camera.Mode = Chase then
        draw p (playerShieldScale view (s.Hull = -1))
    for ship in s.World.Enemies do draw ship (ship.ObbHalf * 1.2)
    match s.Wing with
    | Some wing when p.Alive || view.Camera.Mode = Chase -> draw wing.Ship (wing.Ship.ObbHalf * 1.2)
    | _ -> ()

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
    let rocks =
        if s.World.Asteroids.Count = 0 then Array.empty
        else
            Frustum.update view.AsteroidFrustum renderer.ViewProj
            let batches = view.AsteroidBatches.[0].Value
            pushAsteroids view batches backstep
            batches
    Lights.clearPoints renderer.Lights
    GpuParticles.setClock view.GpuParticles s.World.Time
    EngineTrails.frame view.Trails view.GpuParticles
    if not preview && s.Arena.Belt then
        EngineTrails.beltDust view.Trails view.GpuParticles s.World.Asteroids camera.Position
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
    pushLasers view backstep (Some (position,rotation,alpha)) |> ignore
    pushDuelMissiles view s.Weapons alpha
    if not preview then pushDuelShields view alpha
    if not preview then pushDust view
    renderer.VeilDensity <- 0.0
    let struct (near, far) = Universe.haze -1
    renderer.HazeNear <- near
    renderer.HazeFar <- far
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    let hull = playerBatch view
    Renderer.beginShadows renderer position Layout.ShadowRadius
    Renderer.drawShadow renderer hull
    for batch in view.Outfit.Visible do Renderer.drawShadow renderer batch
    WeaponVisuals.each (Renderer.drawShadow renderer) view.Hardware
    for batch in rocks do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer view.MissileBatch
    wingBatch |> Option.iter (Renderer.drawShadow renderer)
    for batch in view.EnemyBatches do Renderer.drawShadow renderer batch
    Renderer.endShadows renderer
    SkyBackdrop.draw renderer view.Sky camera 0
    for batch in rocks do Renderer.draw renderer batch
    Renderer.draw renderer hull
    wingBatch |> Option.iter (Renderer.draw renderer)
    for batch in view.Outfit.Visible do Renderer.draw renderer batch
    WeaponVisuals.each (Renderer.draw renderer) view.Hardware
    if not preview then
        for batch in view.EnemyBatches do Renderer.draw renderer batch
        Renderer.draw renderer view.DebrisBatch
        Renderer.draw renderer view.HullFragments
        Renderer.draw renderer view.DustBatch
        Renderer.draw renderer view.ShieldBatch
        Renderer.draw renderer view.LaserBatch
        Renderer.draw renderer view.MissileBatch
        Renderer.draw renderer view.VfxRingBatch
        Renderer.draw renderer view.VfxStreakBatch
        Renderer.draw renderer view.MissileTrailBatch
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
        if s.Exercise.IsNone then DuelUi.drawSystems s.World hud s.Weapons true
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
    let simDt = simulationDelta (s.Phase = Duel.Flying) dt
    view.Time <- view.Time + simDt
    view.Accumulator <- min (PhysicsStep * float MaxStepsPerFrame) (view.Accumulator + simDt)
    while view.Accumulator >= PhysicsStep do
        Duel.step s input (Camera.steeringGain camera) PhysicsStep
        processEvents view
        match s.Feedback.Pass with
        | Some pass ->
            Sound.flyby view.Sound pass.Pan pass.Sweep pass.Speed pass.Gain
            s.Feedback.Pass <- None
        | None -> ()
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
        if CombatCues.takeTail s.Cues then Sound.tailWarning view.Sound
        Hud.update view.Hud PhysicsStep
        view.Accumulator <- view.Accumulator - PhysicsStep
    let alpha = view.Accumulator / PhysicsStep
    let player = Duel.activePilot s
    if not (obj.ReferenceEquals(player,before)) then
        Hud.resetImpacts view.Hud
        camera.Mode <- Chase
        Camera.snap camera player.Position player.Rotation
    let rotation = Quat.slerp player.PrevRotation player.Rotation alpha
    let position = Vec3.lerp player.PrevPosition player.Position alpha
    let back = Input.isDown input GameAction.LookBack
    Input.relaxLook input dt
    let speed = Vec3.dot player.Velocity (Quat.forward rotation) / player.CruiseSpeed
    let turn = player.YawRate / player.MaxYawRate
    Camera.followPilot camera position rotation speed turn player.Boost back input.LookX input.LookY (back <> view.LookBack) dt
    camera.Position <- camera.Position + DuelFeedback.cameraOffset s.Feedback camera
    if s.Arena.Belt then keepCameraOutOfRock view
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
        | _ -> flyDuel view dt
        let live = s.Phase = Duel.Flying
        Sound.setSceneMode view.Sound (if live then 1 elif s.Phase = Duel.Paused then 2 else 0)
        Sound.setListener view.Sound view.Camera.Position view.Camera.Rotation
        Sound.setMusicCombat view.Sound (live && (s.Exercise.IsSome || s.World.Time < s.Feedback.CombatUntil))
        Sound.setFlightContext view.Sound view.Fleet.Active 0 0 (view.Camera.Mode = Cockpit) 0 0.0 false
        let pilot = Duel.activePilot s
        Sound.updateEngine view.Sound live pilot.Controls.Throttle pilot.Boost
        view.Graphics.Frame(live, dt * 1000.0)
        renderDuel view (view.Accumulator / PhysicsStep)
    Input.endFrame input


let private initializeFlight () : Scene option =
    try
        let scene = createScene ()
        DuelUi.attach (duelCommand scene)
        CombatLabView.mount (loadLab scene) (fun () -> exitLab scene)
        bindGameSpeed ()
        refreshSaveSlots scene
        scene.Camera.Zoom <- System.Math.Max(0.6, System.Math.Min(2.2, loadSetting ZoomKey 1.0))
        let menu = document.getElementById "flight-menu"
        setState scene States.menu
        scene.Input.UiMode <- true
        menu.addEventListener ("keydown", fun e ->
            let key = unbox<KeyboardEvent> e
            if document.activeElement.tagName = "BUTTON" && (key.key = "Enter" || key.code = "Space") then e.stopPropagation())
        (document.getElementById "menu-launch").addEventListener ("click", fun _ -> scene.Input.Clicked <- true)
        (document.getElementById "menu-new-game").addEventListener ("click", fun _ -> handleSaveAction scene "newgame" "" false)
        (document.getElementById "menu-prologue").addEventListener ("click", fun _ -> startPrologue scene scene.ResumeJson.IsNone)
        // Ein Klick irgendwo in die Szene (auch auf „Weiter“) springt zum nächsten Satz.
        (document.getElementById "kestrel-wake").addEventListener ("click", fun _ ->
            scene.Wake |> Option.iter KestrelWake.advance)
        (document.getElementById "wake-skip").addEventListener ("click", fun (e: Event) ->
            e.stopPropagation ()
            scene.Wake |> Option.iter KestrelWake.skip)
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
        (document.getElementById "open-star-map").addEventListener ("click", fun _ -> openStarMap scene false)
        (document.getElementById "tab-skills").addEventListener ("click", fun _ -> openStarMap scene true)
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
    | Some menu when labOpen ->
        labSession |> Option.iter (fun (view, s) -> frameLab view s timestamp)
        Input.endFrame menu.Input
        window.requestAnimationFrame loop.Callback |> ignore
    | Some menu when duelSession.IsSome ->
        frameDuel menu duelSession.Value timestamp
        window.requestAnimationFrame loop.Callback |> ignore
    | Some scene ->
        let input = scene.Input
        let world = scene.World
        let ship = world.Player
        // G erst beim Loslassen auswerten. Ein Schildbefehl darf weder einen
        // Archivscan noch eine Bergung am nächsten Wrack auslösen.
        let scan =
            if tacticalFlight scene then input.ShieldOrders.Contains -1 && not ship.Systems.Directed
            else Input.wasPressed input GameAction.ScanRelic
        // dt deckeln, damit ein Tab-Wechsel keinen Zeitsprung erzeugt
        let elapsed =
            if scene.LastTimestamp < 0.0 then
                0.0
            else
                System.Math.Max(0.0, (timestamp - scene.LastTimestamp) / 1000.0)
        let dt = System.Math.Min(0.1, elapsed)

        scene.LastTimestamp <- timestamp
        if Input.wasPressed input GameAction.OpenStarMap then openStarMap scene false
        let mapVisible = StarMap.visible ()
        if not mapVisible then scene.StateTime <- scene.StateTime + dt

        // ---- 1. Eingabe-Flanken: gehoeren zum Frame, nicht zum Physikschritt ----
        let confirm = Input.wasPressed input GameAction.Confirm || input.Clicked

        let saveUiHandled = mapVisible || processSaveUi scene
        // Der Piloten-Stack liegt im pausierten Bordcomputer. Lernen bleibt an das Dock gebunden.
        match scene.Skills.Request with
        | Some (branch, rank) ->
            scene.Skills.Request <- None
            if scene.State = Refitting && not scene.Saves.Visible then learnSkill scene branch rank
        | None -> ()
        match scene.State with
        | _ when saveUiHandled -> ()
        | Menu ->
            if Input.wasPressed input GameAction.StartCombat then handleSaveAction scene "newcombat" "" false
            elif confirm then
                match scene.ResumeJson with
                | Some json -> loadFlight scene json
                | None -> startPrologue scene true
        | PlayingPrologue ->
            match scene.Wake, scene.Prologue with
            | Some wake, _ ->
                if Input.wasPressed input GameAction.LeaveSchool then KestrelWake.skip wake
                elif confirm || Input.wasPressed input GameAction.Fire then KestrelWake.advance wake
            | None, Some p ->
                if Input.wasPressed input GameAction.LeaveSchool then
                    Prologue.skip p
                elif p.Phase = Opening && (confirm || Input.wasPressed input GameAction.Fire) then
                    Prologue.skipOpening p
            | None, None -> finishPrologue scene
        | Playing ->
            if ship.Alive then
                let tactical = tacticalFlight scene
                if tactical then
                    let reply = Squadron.capture scene.Squadron world input (not scene.Trading && scene.Phase = Fighting) scene.Hud.Target
                    if reply <> "" then
                        Hud.notify scene.Hud "FALKE 2" reply 2.2
                        scene.SaveDirty <- true
                let wheel = Input.takeWheelThrottle input
                if wheel <> 0.0 then
                    ship.Controls.Throttle <- System.Math.Max(0.0, System.Math.Min(1.0, ship.Controls.Throttle + wheel))
                let arrows = not (tactical && Squadron.arrowOverride input)
                let full = arrows && Input.wasPressed input GameAction.ThrottleFull
                let zero = arrows && Input.wasPressed input GameAction.ThrottleZero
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
                    let change = if tactical then Squadron.throttle input else Input.throttleChange input
                    let manual = wheel <> 0.0 || full || zero || change <> 0.0 || Input.isDown input GameAction.Brake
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
            match scene.ResearchUi.Request with
            | Some req ->
                scene.ResearchUi.Request <- None
                handleResearch scene req
            | None -> ()
            let purchase =
                if Input.wasPressed input GameAction.Decoy then 0
                elif Input.wasPressed input GameAction.TurnThrottle then 1
                elif Input.wasPressed input GameAction.PowerDrive then 2
                elif Input.wasPressed input GameAction.PowerWeapons then 3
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

        if not saveUiHandled && scene.State = Playing && scene.Phase = Fighting && tacticalFlight scene &&
           Input.wasPressed input GameAction.CycleSubsystem then
            if SubsystemTarget.cycle world scene.Hud.Target then
                scene.Hud.ManualLock <- true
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
                    || (currentSector scene).Id = "nordermuend"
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
            // Bei reduziertem Tempo kann ein Bild ohne Physikschritt vergehen.
            // Den einzelnen Tastendruck vor Input.endFrame genau einmal verarbeiten.
            if scene.State = Playing && not (FlightSchool.onRange scene.School.Step) then
                syncMissileRack scene
                // Gestartet wird im nächsten Physikschritt, nach derselben Aufschaltung wie im Jägertraining.
                if scene.Sortie.Role <> CapitalFlight.Bomber && scene.School.Step = FlightSchool.Off && Input.wasPressed input GameAction.LaunchTorpedo then
                    scene.Squadron.Weapons.Fire <- true

            scene.Accumulator <- scene.Accumulator + simulationDelta (scene.State = Playing) dt
            let mutable steps = 0

            while scene.Accumulator >= PhysicsStep && steps < MaxStepsPerFrame do
                scene.Time <- scene.Time + PhysicsStep
                match scene.State with
                | Playing ->
                    if ship.Alive then
                        applyPlayerInput scene input ship PhysicsStep
                        // Am Dock und in der Pause steht die Uhr der Lieferketten.
                        if scene.Trading then
                            Situations.advance scene.Economy (heliosBlockaded scene) scene.Markets PhysicsStep |> announceEconomy scene
                | _ -> ()

                if FlightSchool.onRange scene.School.Step then
                    FlightSchool.guideTarget scene.School.Step world.Time world.Enemies.[0]
                elif Marauders.engaged scene.Marauders then
                    AI.ambushArmed world scene.Brains scene.Missiles PhysicsStep
                elif pirateEncounter scene && scene.Phase = Fighting then
                    AI.raidArmed world scene.Brains scene.Cargo scene.Missiles PhysicsStep
                    if scene.State = Playing then FleetDefense.update world scene.Brains scene.Defense
                else AI.updateArmed world scene.Brains scene.Missiles PhysicsStep
                let combatActive = scene.State = Playing && not (FlightSchool.onRange scene.School.Step)
                let tactical = combatActive && tacticalFlight scene
                ship.Systems.Enabled <- tactical
                if tactical && scene.Phase = Fighting then
                    for e in world.Enemies do
                        if e.Alive then e.Systems.Enabled <- true
                    let pirates = pirateEncounter scene && not sectorOps.Active && not scene.OuterFlight.Engaged
                    let reserves = scene.Spawned < (encounterRoles scene).Length && (scene.Trading || scene.Wave < Mission.stages.Length)
                    let struct (call, message) = Squadron.decide scene.Squadron world scene.Brains scene.Pickups pirates reserves
                    if call then scene.SpawnTimer <- min scene.SpawnTimer 1.5
                    if message <> "" then
                        Hud.notify scene.Hud (if call then "VERSTÄRKUNG IM ANFLUG" else "GEFECHTSFUNK") message 2.8
                        scene.SaveDirty <- true
                    match scene.Squadron.Wing with
                    | Some wing -> Wingman.update world wing scene.Hud.Target PhysicsStep
                    | _ -> ()
                if combatActive then
                    Turret.update world scene.Turret (scene.Wallet.TurretOwned && scene.Sortie.Role <> CapitalFlight.Bomber) PhysicsStep
                    if scene.DaaTurrets.Length > 0 then Turret.updateBattery world scene.DaaTurrets PhysicsStep
                    scene.Hud.ScannerAddon <- Economy.hasAddon scene.Wallet Economy.AddonSalvageScanner
                    scene.Hud.ScanBonus <- Research.bonusScanRange scene.Research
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
                SubsystemTarget.update world (if tactical && scene.Phase = Fighting then scene.Hud.Target else -1) 0.0
                if tactical then Physics.stepWithPilot world PhysicsStep (Squadron.fly input scene.Fleet.Active)
                else Physics.step world PhysicsStep
                // Erst jetzt liegen Start- und Endpunkt der Ziele für diesen Schritt vor.
                if combatActive then
                    let weapons = scene.Squadron.Weapons
                    weapons.Cues.Clear()
                    let reserveBefore = scene.Missiles.Reserve
                    if scene.Sortie.Role <> CapitalFlight.Bomber && scene.School.Step = FlightSchool.Off then
                        DuelWeapons.aimRack weapons scene.Missiles world scene.Hud.Target PhysicsStep
                    else
                        weapons.Lock <- 0.0
                        weapons.Fire <- false
                    if scene.Missiles.Reserve <> reserveBefore then scene.SaveDirty <- true
                    let impacts = DuelWeapons.advance weapons world scene.Brains (tactical && scene.Phase = Fighting) PhysicsStep
                    for cue in weapons.Cues do
                        match cue with
                        | DuelWeapons.Locked -> Sound.targetLock scene.Sound
                        | DuelWeapons.Fired ->
                            Sound.torpedoLaunch scene.Sound
                            scene.Hud.RewardText <- scene.Missiles.Profile.Name.ToUpperInvariant() + " GESTARTET"
                            scene.Hud.RewardTime <- 1.4
                        | DuelWeapons.Denied ->
                            // Die Meldung steht in der Bildmitte, nicht zusätzlich in der Systemleiste.
                            Sound.uiError scene.Sound
                            scene.Hud.RewardText <- weapons.Notice
                            scene.Hud.RewardTime <- 1.8
                            weapons.NoticeUntil <- 0.0
                        | DuelWeapons.Warning -> Sound.missileAlert scene.Sound
                        | DuelWeapons.Ejected -> Sound.flareLaunch scene.Sound
                        | DuelWeapons.Impact point ->
                            Sound.explosionAt scene.Sound 0.9 point
                            CombatLights.explosion scene.CombatLights world.Time point 24.0
                    for impact in impacts do
                        if impact.HitEnemy then
                            Sound.torpedoImpact scene.Sound
                            Hud.confirmHit scene.Hud false
                        else
                            Sound.explosionAt scene.Sound 0.9 impact.Position
                        CombatLights.explosion scene.CombatLights world.Time impact.Position 24.0
                    scene.Hud.MissileAmmo <- scene.Missiles.Ammo
                    scene.Hud.MissileCapacity <- scene.Missiles.Capacity
                    scene.Hud.MissileRange <- scene.Missiles.Profile.Range * FlightSystems.range ship.Systems
                    scene.Hud.MissileReload <- scene.Missiles.ReloadTimer / max 1.0 scene.Missiles.ReloadInterval
                    scene.Hud.MissileLock <- if weapons.Target = scene.Hud.Target then weapons.Lock else 0.0
                    // Gegnerzustände ohne Text: Mündungsglühen, Nachbrenner, Düsen, Schildschimmer, Heckwarnung.
                    CombatCues.update scene.Squadron.Cues world scene.Brains Array.empty
                    if CombatCues.takeTail scene.Squadron.Cues then Sound.tailWarning scene.Sound
                updatePoiCrossing scene
                updateGateCrossing scene
                if scene.State = Playing && scene.Sortie.Role <> CapitalFlight.Bomber then
                    let baseRadius = if PilotSkills.level scene.Pilot 0 >= 1 then 85.0 else Salvage.MagnetRadius
                    let radius =
                        baseRadius + ShipCatalog.magnetBonus scene.Fleet.Kit +
                        (if Economy.hasAddon scene.Wallet Economy.AddonSalvageScanner then 40.0 else 0.0) +
                        Research.bonusMagnet scene.Research
                    let collected = Salvage.collectCargo scene.Pickups ship scene.Cargo radius PhysicsStep
                    if scene.Trading && scene.Sector = NordermuendLayout.sector then
                        let orePicked = collected.[int CommodityId.CryoOre] + collected.[int CommodityId.TitaniumScrap]
                        if orePicked > 0 then NordermuendRules.noteOreHarvested ship.Position scene.Time orePicked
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
            elif scene.State = Playing && not (tryRecoverWreck scene simulatedTime scan) && not (tryScanPoi scene scan) then
                updateArchiveScan scene simulatedTime scan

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
                            || cur.Id = "nordermuend"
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
        if (scene.State = Refitting || mapVisible) && not scene.Saves.Visible then
            let before = DockContact.heard scene.Contact
            DockContact.update scene.Contact
            if before <> DockContact.heard scene.Contact then scene.SaveDirty <- true
        if canSave scene then
            scene.SaveTimer <- scene.SaveTimer + elapsed
            if scene.SaveRetryDelay <= 0.0 && (scene.SaveDirty || (scene.SaveTimer >= 20.0 && scene.FlightChanged)) then
                saveFlight scene "auto"

        // Separater Simulationspfad für den spielbaren Prolog „NULL-SIGNATUR“
        if scene.State = PlayingPrologue && not saveUiHandled then
            match scene.Wake, scene.Prologue with
            | Some wake, _ ->
                // Das Prologbild bleibt schwarz stehen; die Szene liegt als Overlay darüber.
                scene.Input.UiMode <- true
                KestrelWake.step wake dt
                KestrelWake.playCues wake scene.Sound
                KestrelWake.sync wake
                if KestrelWake.isDone wake then finishPrologue scene
            | None, Some p ->
                Prologue.captureInput p input
                scene.Accumulator <- scene.Accumulator + simulationDelta (p.Phase = Battle) dt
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
                    if scene.PrologueNewGame then beginWake scene p
                    else finishPrologue scene
            | None, None -> finishPrologue scene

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
