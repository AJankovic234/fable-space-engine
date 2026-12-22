namespace SpaceEngine

open System
open Fable.Core

// -------------------------------------------------------------------------------------
//  Welt
// -------------------------------------------------------------------------------------

/// Kurzlebige Point Lights fuer Explosionen. Pro Licht:
/// [x, y, z, Reichweite, r, g, b, Intensitaet]
module Flashes =
    // 6 Blitz-Plaetze: Muendungs- und Trefferblitze teilen sie sich mit den Stufen einer
    // Grossexplosion. Welche Lichter tatsaechlich aktiv sind, waehlt Lights.select nach Wichtigkeit.
    [<Literal>]
    let Slots = 6

    [<Literal>]
    let Stride = 8

type Counterattack =
    { Responder: int
      Against: Team
      Until: float }

/// Optionale Vergleichsregeln und Messpunkte, ohne zusätzliche Spielereignisse.
type LaserTrial =
    { EnemiesFirst: bool
      Fired: Team -> int -> unit
      Hit: Team -> float -> unit }

type World =
    { Player: Ship
      mutable LaserTrial: LaserTrial option
      /// In Übungen bleiben Treffer, Impulse und Effekte erhalten.
      mutable DamageEnabled: bool
      mutable Wingman: Ship option
      mutable Counterattack: Counterattack option
      /// Einzelne Lasertreffer des Flügelmanns auf feindliche Schiffe.
      mutable WingmanHits: int
      mutable PlayerLaserHits: int
      mutable Customs: CapitalFlightState option
      CruiserBeam: BeamState
      mutable Pilot: PilotProgress
      mutable SectorIndex: int
      /// Feste Anzahl Plaetze; unbenutzte haben Alive = false.
      Enemies: Ship[]
      Lasers: LaserPool
      Particles: ParticlePool
      Breakups: ResizeArray<ShipBreakup.Burst>
      Asteroids: AsteroidField
      Flashes: JS.Float32Array
      /// Ereignisse seit dem letzten Leeren (die Liste behaelt ihre Kapazitaet).
      Events: ResizeArray<GameEvent>
      Rng: Rng
      mutable Time: float }

[<RequireQualifiedAccess>]
module World =

    let create (maxEnemies: int) : World =
        { Player = Ship.createPlayer ()
          LaserTrial = None
          DamageEnabled = true
          Wingman = None
          Counterattack = None
          WingmanHits = 0
          PlayerLaserHits = 0
          Customs = None
          CruiserBeam = Beam.create Beam.aether
          Pilot = PilotSkills.create ()
          SectorIndex = 0
          Enemies = Array.init maxEnemies (fun _ -> Ship.createInterceptor ())
          Lasers = LaserPool.create 512
          // Schlimmster Fall der Kampfeffekte: 16 Gegner und der Zollkreuzer sterben
          // gleichzeitig (Summe der CombatVfx.budget rund 4700). Nur aktive Partikel
          // kosten Rechenzeit; die Reserve haelt Funken und Spuren ungedrosselt.
          Particles = ParticlePool.create 6144
          Breakups = ResizeArray()
          Asteroids = AsteroidField.create 1024
          Flashes = JS.Constructors.Float32Array.Create(Flashes.Slots * Flashes.Stride)
          Events = ResizeArray<GameEvent>(64)
          Rng = Rng(20261117)
          Time = 0.0 }

    /// Setzt die Welt fuer ein neues Spiel zurueck: Pools leeren (nur die Zaehler -
    /// der Speicher bleibt), Gegner entfernen, neues Asteroidenfeld erzeugen.
    /// Der Zufallsgenerator laeuft weiter, jedes Spiel bekommt also ein anderes Feld.
    let reset (world: World) (asteroidCount: int) =
        world.LaserTrial <- None
        world.DamageEnabled <- true
        world.Wingman <- None
        world.Counterattack <- None
        world.WingmanHits <- 0
        world.PlayerLaserHits <- 0
        world.Customs <- None
        Beam.reset world.CruiserBeam
        world.Lasers.Count <- 0
        world.Particles.Count <- 0
        world.Breakups.Clear()
        world.Events.Clear()

        for i in 0 .. world.Flashes.length - 1 do
            world.Flashes.[i] <- 0.0f

        for i in 0 .. world.Enemies.Length - 1 do
            world.Enemies.[i].Alive <- false
            world.Enemies.[i].PilotProfile <- false

        AsteroidField.generate world.Asteroids world.Rng asteroidCount
        Ship.reset world.Player Vec3.zero Quat.identity
