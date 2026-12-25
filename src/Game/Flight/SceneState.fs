module SpaceEngine.SceneState

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom

// -------------------------------------------------------------------------------------
//  Zustaende
// -------------------------------------------------------------------------------------

type internal GameState =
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

type internal WavePhase =
    /// Pause zwischen zwei Wellen.
    | Intermission
    /// Gegner der aktuellen Welle sind unterwegs.
    | Fighting
    | Salvaging

/// Einmal angelegte Instanzen der feldlosen DU-Faelle: Fable wuerde sonst bei jeder
/// Zuweisung ein neues Objekt erzeugen.
module internal States =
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
let internal PhysicsStep = 0.008333333333333333 // 1/120 s

/// Obergrenze an Physikschritten pro Frame (verhindert die "Todesspirale",
/// wenn ein Frame laenger dauert als die Simulation aufholen kann).
[<Literal>]
let internal MaxStepsPerFrame = 8

[<Literal>]
let internal InitialAsteroids = 420

/// Plätze für den größten Missionsverband einschließlich Reserve.
[<Literal>]
let internal MaxEnemies = 16

[<Literal>]
let internal DustCount = 420

/// Kantenlaenge des Wuerfels um die Kamera, in dem der Raumstaub lebt.
[<Literal>]
let internal DustCell = 160.0

/// Pro Staubkorn: [x, y, z, Groesse]
[<Literal>]
let internal DustStride = 4

/// Sekunden zwischen zwei Wellen.
[<Literal>]
let internal IntermissionTime = 8.0

/// Sekunden zwischen der Zerstoerung des Spielers und dem Game-Over-Bildschirm.
[<Literal>]
let internal DeathDelay = 2.6

/// Schluessel des Bestwerts im localStorage des Browsers.
[<Literal>]
let internal BestKey = "fable-space-engine.best"

// -------------------------------------------------------------------------------------
//  Szene
// -------------------------------------------------------------------------------------

type internal BlockadeModels =
    { Cruiser: InstanceBatch
      Shutter: InstanceBatch
      Breach: InstanceBatch
      Battery: InstanceBatch
      Bomber: InstanceBatch
      Torpedoes: InstanceBatch }

type internal Scene =
    { Renderer: Renderer
      Hud: Hud
      Shop: ShopUi
      Skills: SkillUi
      ResearchUi: ResearchUi
      CrewUi: CrewUi.State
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
      mutable Rescue: SilexRescue.State option
      RescueTransport: Lazy<InstanceBatch>
      RescueClinic: Lazy<InstanceBatch>
      RescueDebris: Lazy<InstanceBatch>
      RescueCabin: Lazy<InstanceBatch>
      RescueCollar: Lazy<InstanceBatch>
      Ocelot: Lazy<InstanceBatch>
      OcelotStand: Lazy<InstanceBatch>
      /// Claire im Raumanzug, dazu Schleuse und Kanzel im offenen Zustand für ihren Raumgang.
      RescueSuit: Lazy<SilexFigure.Body>
      RescueAirlock: Lazy<InstanceBatch>
      RescueHatch: Lazy<InstanceBatch>
      OcelotOpen: Lazy<InstanceBatch>
      OcelotHood: Lazy<InstanceBatch>
      RescueReader: Lazy<RescueConsole.Batches>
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
      mutable Crew: Crew.State
      mutable Dialogue: DockDialogue.State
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
      ThetaCopies: Lazy<InstanceBatch>[]
      SimulatorWraith: Lazy<InstanceBatch>
      Emblem: ShipEmblem
      Outfit: OutfitVisuals
      DeckCargoBatches: InstanceBatch[]
      EnemyBatches: InstanceBatch[]
      EnemySurfaces: MeshData[]
      CrystalBatch: InstanceBatch
      StationBatches: Lazy<InstanceBatch>[]
      TrainingHangar: Lazy<InstanceBatch[]>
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
      mutable Interception: RouteInterception option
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
