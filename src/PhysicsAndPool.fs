namespace SpaceEngine

// =====================================================================================
//  PhysicsAndPool.fs  -  Spielwelt: Flugmodell, Object Pools, Kollision, Schaden
//
//  Object Pooling
//    Laser, Partikel und Asteroiden liegen als Structure-of-Arrays in Float32Arrays
//    fester Groesse. Aktive Elemente stehen dicht gepackt in [0, Count); "Loeschen"
//    kopiert das letzte Element auf den freien Platz (swap-remove). Waehrend des
//    Spiels wird fuer sie nichts allokiert und nichts freigegeben.
//
//  Kollision
//    * Laser  <-> Asteroid : Strecke gegen Kugel (swept - schnelle Bolts tunneln nicht)
//    * Laser  <-> Schiff   : Strecke gegen Huellkugel, dann gegen die OBB des Schiffs
//    * Schiff <-> Asteroid : Kugel gegen OBB
//    * Schiff <-> Schiff   : OBB gegen OBB (Separating Axis Theorem, 15 Achsen)
//    Alle Tests sind reine Skalar-Mathematik auf vorab angelegten Scratch-Arrays.
//
//  Allokationen
//    Die Massenschleifen (Laser, Partikel, Asteroiden, Kollision) allokieren nichts.
//    Pro Schiff und Physikschritt entstehen wenige kurzlebige Vec3/Quat-Objekte
//    (Flugmodell). GameEvents sind kleine DU-Objekte und entstehen nur bei
//    Ereignissen (Treffer, Zerstoerung), nicht pro Frame.
// =====================================================================================

open System
open Fable.Core

/// Zugehoerigkeit von Schiffen und Lasern (Enum = blanke Zahl, passt in ein Uint8Array).
type Team =
    | Player = 0
    | Enemy = 1
    | Wingman = 2

/// Ereignisse der Simulation fuer die Spiellogik (Punkte, HUD, Wellen, Sound).
/// Main leert die Liste nach jedem Frame.
type GameEvent =
    | LaserFired of team: Team * position: Vec3 * slot: int
    | AsteroidDestroyed of radius: float * byTeam: Team * position: Vec3
    /// Zustand am Einschlag, auch wenn ein zweiter Bolzen im selben Schritt trifft.
    | ShipHit of victim: Team * damage: float * shieldAbsorbed: bool * hullDamage: float * shieldBroken: bool * hullCritical: bool
    | ShipDestroyed of victim: Team * position: Vec3 * slot: int
    | MineralReleased of position: Vec3 * kind: int * count: int
    /// Spielertreffer auf eine Erzkruste, die noch hält; `remaining` = Restanteil 0..1.
    | OreCrustHit of position: Vec3 * remaining: float
    | StackRescue
    | TurretFired of position: Vec3
    | CapitalGunFired of position: Vec3
    | CapitalHit of position: Vec3 * part: int * destroyed: bool
    | CollisionImpact of position: Vec3 * intensity: float * isPlayer: bool
    /// Der Spieler wurde getroffen; Einheitsvektor (Welt) vom Spieler zur Schadensquelle.
    | PlayerHitFrom of direction: Vec3
    /// Hauptexplosion eines schweren Schiffs nach dem Aufbrechen (CombatVfx-Stufe `tier`).
    | BlastWave of position: Vec3 * size: float * tier: int
    /// Der letzte Schildpunkt fiel durch einen Laser dieser Partei.
    | EnemyShieldLost of slot: int * shooter: Team
    /// Weltvektor vom Spieler zum feindlichen Bolzen beim engsten Vorbeiflug.
    | LaserNearMiss of offset: Vec3
    | ChenFired of position: Vec3
    | Intercepted of position: Vec3 * torpedo: bool

/// Steuerbefehle eines Schiffs. Der Spieler fuellt sie aus der Eingabe,
/// die KI aus ihrer Zustandsmaschine - das Flugmodell kennt den Unterschied nicht.
type ShipControls =
    { /// -1..1, positiv = Nase hoch.
      mutable Pitch: float
      /// -1..1, positiv = Nase nach links.
      mutable Yaw: float
      /// -1..1, positiv = Rolle nach links.
      mutable Roll: float
      /// Schubhebel 0..1.
      mutable Throttle: float
      mutable Boost: bool
      mutable Brake: bool
      mutable Fire: bool }

type Ship =
    { Systems: FlightSystems.State
      mutable Position: Vec3
      mutable Rotation: Quat
      /// Zustand vor dem letzten Physikschritt (fuer die Render-Interpolation).
      mutable PrevPosition: Vec3
      mutable PrevRotation: Quat
      mutable Velocity: Vec3
      /// Winkelgeschwindigkeit im lokalen System (rad/s).
      mutable PitchRate: float
      mutable YawRate: float
      mutable RollRate: float
      /// Geglaetteter Boost 0..1.
      mutable Boost: float
      Controls: ShipControls
      Team: Team
      /// KI mit Spielerprofil (Flugassistenz und Waffenhitze) im Gefechtslabor.
      mutable PilotProfile: bool
      // --- Flugeigenschaften ---
      mutable CruiseSpeed: float
      mutable BoostSpeed: float
      mutable MaxPitchRate: float
      mutable MaxYawRate: float
      mutable MaxRollRate: float
      // --- Flugprofil, wirkt nur im assistierten Flug des Spielers ---
      /// Wie schnell die Drehraten dem Steuerbefehl folgen bzw. ausdrehen (1/s).
      mutable TurnResponse: float
      mutable TurnRelease: float
      /// Daempfung der Geschwindigkeit ohne und mit Bremse (1/s).
      mutable DriftDamping: float
      mutable BrakeDamping: float
      /// Rollfaktor des Rumpfs. Getrennt von MaxRollRate, damit configureHull ihn
      /// restlos zuruecknimmt (der Bomber setzt keine eigene Rollrate).
      mutable RollAgility: float
      // --- Kollision ---
      /// Radius der Huellkugel um Position (Broad Phase).
      mutable Radius: float
      /// Mittelpunkt und halbe Kantenlaengen der OBB im Schiffssystem.
      mutable ObbCenter: Vec3
      mutable ObbHalf: Vec3
      // --- Bewaffnung ---
      mutable GunLeft: Vec3
      mutable GunRight: Vec3
      mutable Beam: BeamState option
      mutable IsDaaFrigate: bool
      mutable IsRaupe: bool
      mutable FireInterval: float
      /// Schaden pro Bolt (veraenderlich: das Wave-System skaliert die Gegner).
      mutable LaserDamage: float
      mutable ShotEffect: ShipBreakup.Cause
      mutable PiercingShots: bool
      mutable ScatterShots: bool
      mutable BoltSpeedScale: float
      mutable BrakeAssist: float
      mutable FireCooldown: float
      /// Letzte tatsächlich abgefeuerte Salve, unabhängig von der Anzahl der Rohre.
      mutable LastLaserAt: float
      /// Bits 0/1 für die Bugrohre, 2/3 für das zweite Paar der DAA.
      mutable LastLaserGuns: int
      WeaponFx: WeaponFx.State
      // --- Zustand ---
      mutable MaxHull: float
      mutable MaxShield: float
      mutable Hull: float
      mutable Shield: float
      /// Zeit bis die Schildregeneration wieder einsetzt.
      mutable ShieldDelay: float
      mutable ShieldRechargeDelay: float
      /// Schildpunkte pro Sekunde bei intaktem Generator und normaler Leistung.
      mutable ShieldRate: float
      /// 1 direkt nach einem Treffer, klingt ab (Treffer-Aufblitzen beim Rendern).
      mutable HitFlash: float
      /// > 0 direkt nach einem Schildtreffer (steuert die 3D-Energieschild-Blase).
      mutable ShieldFlash: float
      /// Letzte Einschlagseite im lokalen Koordinatensystem des Schiffs.
      mutable ShieldContact: Vec3
      /// > 0 waehrend aktivem Waffen-Overdrive (schnellere Feuerrate + mehr Schaden).
      mutable Overdrive: float
      /// Timer fuer Partikelspuren (Rauch bei kritischer Huelle, Funken beim Boost).
      mutable TrailTimer: float
      mutable Alive: bool
      /// Entfernung, in der sich beide Rohre kreuzen (0 = parallel). Die KI setzt sie auf ihr
      /// Ziel: breite Rohrpaare schiessen sonst links und rechts am anvisierten Punkt vorbei.
      mutable Convergence: float }

/// Kampf- und Effektparameter.
module Combat =
    let LaserSpeed = CombatCore.standardLaser.Speed

    /// Lebensdauer eines Bolts in Sekunden (Reichweite = Speed * Life).
    let LaserLife = CombatCore.standardLaser.Life

    [<Literal>]
    let ShieldRegenDelay = 3.5

    /// Schildpunkte pro Sekunde.
    [<Literal>]
    let ShieldRegenRate = 14.0

    /// Lebenspunkte eines Asteroiden pro Einheit Radius.
    [<Literal>]
    let AsteroidHpPerRadius = 2.6

    /// Zusätzliche Trefferpunkte der Erzkruste (Erzbrocken der Sektorlandschaften). Der
    /// Laser braucht je nach Größe etwa 1,5 bis 3 s Dauerfeuer, bis die Kristalle freiliegen.
    let oreCrust (radius: float) = 110.0 + radius * 7.0

    /// Ab diesem Radius zerbricht ein Asteroid in Bruchstuecke statt zu verschwinden.
    [<Literal>]
    let SplitRadius = 7.0

[<RequireQualifiedAccess>]
module Ship =

    let cutterCruise = 60.0
    let cutterBoost = 75.0
    let cutterPitch = 1.12
    let cutterYaw = 1.08
    let cutterRoll = 1.65
    let cutterResponse = 7.0
    let cutterRelease = 11.5
    let cutterDrift = 2.5
    let cutterBrake = 6.25

    let private create
        (team: Team)
        (cruise: float)
        (boost: float)
        (pitchRate: float)
        (yawRate: float)
        (rollRate: float)
        (radius: float)
        (obbCenter: Vec3)
        (obbHalf: Vec3)
        (gunLeft: Vec3)
        (gunRight: Vec3)
        (fireInterval: float)
        (laserDamage: float)
        (hull: float)
        (shield: float)
        : Ship =
        { Systems = FlightSystems.create ()
          Position = Vec3.zero
          Rotation = Quat.identity
          PrevPosition = Vec3.zero
          PrevRotation = Quat.identity
          Velocity = Vec3.zero
          PitchRate = 0.0
          YawRate = 0.0
          RollRate = 0.0
          Boost = 0.0
          Controls =
            { Pitch = 0.0
              Yaw = 0.0
              Roll = 0.0
              Throttle = if team = Team.Player then 0.0 else 0.6
              Boost = false
              Brake = false
              Fire = false }
          Team = team
          PilotProfile = false
          CruiseSpeed = cruise
          BoostSpeed = boost
          MaxPitchRate = pitchRate
          MaxYawRate = yawRate
          MaxRollRate = rollRate
          TurnResponse = cutterResponse
          TurnRelease = cutterRelease
          DriftDamping = cutterDrift
          BrakeDamping = cutterBrake
          RollAgility = 1.0
          Radius = radius
          ObbCenter = obbCenter
          ObbHalf = obbHalf
          GunLeft = gunLeft
          GunRight = gunRight
          Beam = None
          IsDaaFrigate = false
          IsRaupe = false
          FireInterval = fireInterval
          LaserDamage = laserDamage
          ShotEffect = ShipBreakup.Cause.Laser
          PiercingShots = false
          ScatterShots = false
          BoltSpeedScale = 1.0
          BrakeAssist = 1.0
          FireCooldown = 0.0
          LastLaserAt = -1.0
          LastLaserGuns = 0
          WeaponFx = WeaponFx.create ()
          MaxHull = hull
          MaxShield = shield
          Hull = hull
          Shield = shield
          ShieldDelay = 0.0
          ShieldRechargeDelay = Combat.ShieldRegenDelay
          ShieldRate = Combat.ShieldRegenRate
          HitFlash = 0.0
          ShieldFlash = 0.0
          ShieldContact = Vec3.zero
          Overdrive = 0.0
          TrailTimer = 0.0
          Alive = false
          Convergence = 0.0 }

    let createPlayer () : Ship =
        create
            Team.Player
            cutterCruise
            cutterBoost
            cutterPitch
            cutterYaw
            cutterRoll
            ShipHardpoints.playerRadius
            ShipHardpoints.playerObbCenter
            ShipHardpoints.playerObbHalf
            ShipHardpoints.playerGunLeft
            ShipHardpoints.playerGunRight
            CombatCore.standardLaser.Interval
            CombatCore.standardLaser.Damage
            100.0
            100.0

    let configureHull (ship: Ship) daa raupe =
        let select standard frigate hauler = if daa then frigate elif raupe then hauler else standard
        ship.IsDaaFrigate <- daa
        ship.IsRaupe <- raupe
        ship.TurnResponse <- cutterResponse
        ship.TurnRelease <- cutterRelease
        ship.DriftDamping <- cutterDrift
        ship.BrakeDamping <- cutterBrake
        ship.RollAgility <- 1.0
        ship.GunLeft <- select ShipHardpoints.playerGunLeft ShipHardpoints.daaMainLeft ShipHardpoints.raupeGunLeft
        ship.GunRight <- select ShipHardpoints.playerGunRight ShipHardpoints.daaMainRight ShipHardpoints.raupeGunRight
        ship.Radius <- select ShipHardpoints.playerRadius ShipHardpoints.daaRadius ShipHardpoints.raupeRadius
        ship.ObbCenter <- select ShipHardpoints.playerObbCenter ShipHardpoints.daaObbCenter ShipHardpoints.raupeObbCenter
        ship.ObbHalf <- select ShipHardpoints.playerObbHalf ShipHardpoints.daaObbHalf ShipHardpoints.raupeObbHalf

    /// Torfreiraum langer Schiffe nach dem Querschnitt bemessen.
    let gateRadius (ship: Ship) =
        if ship.IsDaaFrigate || ship.IsRaupe then
            let x = ship.ObbHalf.X
            let y = ship.ObbHalf.Y + abs ship.ObbCenter.Y
            sqrt (x * x + y * y)
        else ship.Radius

    /// Gegner: etwas langsamer und traeger als der Spieler, damit man ihn ausmanoevrieren kann.
    let createInterceptor () : Ship =
        create
            Team.Enemy
            62.0
            58.0
            1.3
            0.8
            2.3
            ShipHardpoints.interceptorRadius
            ShipHardpoints.interceptorObbCenter
            ShipHardpoints.interceptorObbHalf
            ShipHardpoints.interceptorGunLeft
            ShipHardpoints.interceptorGunRight
            0.26
            8.0
            45.0
            25.0

    /// Setzt ein Schiff mit voller Energie an eine neue Position (Start, Respawn).
    let reset (ship: Ship) (position: Vec3) (rotation: Quat) =
        FlightSystems.reset ship.Systems
        ship.PilotProfile <- false
        ship.Beam |> Option.iter Beam.reset
        ship.Position <- position
        ship.Rotation <- rotation
        ship.PrevPosition <- position
        ship.PrevRotation <- rotation
        ship.Velocity <- if ship.Team = Team.Player then Vec3.zero else Quat.forward rotation * (ship.CruiseSpeed * 0.4)
        ship.PitchRate <- 0.0
        ship.YawRate <- 0.0
        ship.RollRate <- 0.0
        ship.Boost <- 0.0
        ship.Controls.Pitch <- 0.0
        ship.Controls.Yaw <- 0.0
        ship.Controls.Roll <- 0.0
        ship.Controls.Throttle <- if ship.Team = Team.Player then 0.0 else 0.6
        ship.Controls.Boost <- false
        ship.Controls.Brake <- false
        ship.Controls.Fire <- false
        ship.FireCooldown <- 0.0
        ship.LastLaserAt <- -1.0
        ship.LastLaserGuns <- 0
        WeaponFx.reset ship.WeaponFx
        ship.Hull <- ship.MaxHull
        ship.Shield <- ship.MaxShield
        ship.ShieldDelay <- 0.0
        ship.HitFlash <- 0.0
        ship.ShieldFlash <- 0.0
        ship.ShieldContact <- Vec3.zero
        ship.Overdrive <- 0.0
        ship.TrailTimer <- 0.0
        ship.Convergence <- 0.0
        ship.Alive <- true

// -------------------------------------------------------------------------------------
//  Gemeinsames Flugmodell mit staerkerer Stabilisierung fuer den Spieler
// -------------------------------------------------------------------------------------

module Flight =
    let assistedPilot (ship: Ship) = ship.Team = Team.Player || ship.PilotProfile

    /// Daempfung (1/s): bestimmt, wie lange das Schiff nach einer Kursaenderung
    /// noch in die alte Richtung driftet (~1/Drag Sekunden).
    [<Literal>]
    let Drag = 1.1

    [<Literal>]
    let BrakeDrag = 3.0

    /// Wie schnell die Drehraten dem Steuerbefehl folgen (1/s) - die Drehtraegheit.
    [<Literal>]
    let AngularResponse = 6.0

    [<Literal>]
    let BoostResponse = 4.0

    /// Gehaltener Schubregler von Leerlauf bis Vollschub in rund 1,8 s.
    let adjustThrottle current direction dt = max 0.0 (min 1.0 (current + direction * 0.55 * dt))

    let inline responseBlend response dt = 1.0 - exp (-response * dt)

    let boostLevel current active dt =
        let target = if active then 1.0 else 0.0
        current + (target - current) * responseBlend BoostResponse dt

    let inline turnRate activeBlend releaseBlend rate command limit =
        rate + (command * limit - rate) * (if command = 0.0 then releaseBlend else activeBlend)

    let assistedVelocity (velocity: Vec3) forward targetSpeed drag dt =
        let decay = exp (-drag * dt)
        Vec3.mulAdd (velocity * decay) forward (targetSpeed * (1.0 - decay))

    /// Zustand sichern, Boost und lokale Drehung vor der Translation integrieren.
    let beginStep (ship: Ship) pitchLimit yawLimit (dt: float) =
        let c = ship.Controls
        let assisted = assistedPilot ship
        ship.PrevPosition <- ship.Position
        ship.PrevRotation <- ship.Rotation

        if assisted && c.Brake then
            // Die Bremse parkt den Schubhebel dauerhaft und entfernt gespeicherten Boost.
            c.Throttle <- 0.0
            ship.Boost <- 0.0

        ship.Boost <- boostLevel ship.Boost (c.Boost && not c.Brake) dt

        // Drehung: Die Drehraten laufen dem Steuerbefehl traege nach und werden
        // dann im LOKALEN System per Quaternion integriert (kein Gimbal Lock).
        let activeBlend = responseBlend (if assisted then ship.TurnResponse else AngularResponse) dt
        let releaseBlend = if assisted then responseBlend ship.TurnRelease dt else activeBlend
        let rollLimit = if assisted then ship.MaxRollRate * ship.RollAgility else ship.MaxRollRate
        let turn = FlightSystems.turn ship.Systems
        ship.PitchRate <- turnRate activeBlend releaseBlend ship.PitchRate c.Pitch (pitchLimit * turn)
        ship.YawRate <- turnRate activeBlend releaseBlend ship.YawRate c.Yaw (yawLimit * turn)
        ship.RollRate <- turnRate activeBlend releaseBlend ship.RollRate c.Roll (rollLimit * turn)
        ship.Rotation <- Quat.integrateLocal ship.Rotation ship.PitchRate ship.YawRate ship.RollRate dt

    /// Ein fester Physikschritt.
    let step (ship: Ship) (dt: float) =
        beginStep ship ship.MaxPitchRate ship.MaxYawRate dt
        let c = ship.Controls
        let assisted = assistedPilot ship

        // Translation: Schub entlang der Nase, isotrope Daempfung. Der Schub ist so
        // gewaehlt, dass die Endgeschwindigkeit genau targetSpeed betraegt; weil die
        // Daempfung den alten Geschwindigkeitsvektor nur allmaehlich abbaut, driftet
        // das Schiff in Kurven sichtbar nach.
        let targetSpeed =
            if c.Brake then
                0.0
            else
                (c.Throttle * ship.CruiseSpeed + ship.Boost * ship.BoostSpeed) * FlightSystems.thrust ship.Systems

        let drag =
            if assisted then
                if c.Brake then ship.BrakeDamping * ship.BrakeAssist
                else ship.DriftDamping
            else (if c.Brake then BrakeDrag else Drag)
        let forward = Quat.forward ship.Rotation
        if assisted then
            ship.Velocity <- assistedVelocity ship.Velocity forward targetSpeed drag dt
        else
            let decay = exp (-drag * dt)
            let accelerated = Vec3.mulAdd ship.Velocity forward (targetSpeed * drag * dt)
            ship.Velocity <- accelerated * decay
        ship.Position <- Vec3.mulAdd ship.Position ship.Velocity dt

// -------------------------------------------------------------------------------------
//  Object Pools
// -------------------------------------------------------------------------------------

/// Laser-Bolts. Pro Bolt: [x, y, z, vx, vy, vz, qx, qy, qz, qw, Restlebensdauer, Schaden]
type LaserPool =
    { Data: JS.Float32Array
      Team: JS.Uint8Array
      Piercing: JS.Uint8Array
      /// Waffenwirkung zum Schusszeitpunkt, unabhängig von späteren Kit-Wechseln.
      ShotEffect: JS.Uint8Array
      /// Quelle des Bolts (CombatVfx.Owner*), nur fuer die Darstellung. Wird nicht
      /// gespeichert: geladene Bolts zeigen die Standardfarbe ihres Teams.
      Owner: JS.Uint8Array
      Capacity: int
      mutable Count: int }

[<RequireQualifiedAccess>]
module LaserPool =

    [<Literal>]
    let Stride = 12

    let create (capacity: int) : LaserPool =
        { Data = JS.Constructors.Float32Array.Create(capacity * Stride)
          Team = JS.Constructors.Uint8Array.Create capacity
          Piercing = JS.Constructors.Uint8Array.Create capacity
          ShotEffect = JS.Constructors.Uint8Array.Create capacity
          Owner = JS.Constructors.Uint8Array.Create capacity
          Capacity = capacity
          Count = 0 }

    /// Belegt den naechsten freien Platz. Liefert false, wenn der Pool voll ist
    /// (der Schuss entfaellt dann einfach - es wird nie nachallokiert).
    let spawn
        (pool: LaserPool)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (qx: float)
        (qy: float)
        (qz: float)
        (qw: float)
        (damage: float)
        (team: Team)
        : bool =
        if pool.Count >= pool.Capacity then
            false
        else
            let o = pool.Count * Stride
            let d = pool.Data
            d.[o] <- float32 x
            d.[o + 1] <- float32 y
            d.[o + 2] <- float32 z
            d.[o + 3] <- float32 vx
            d.[o + 4] <- float32 vy
            d.[o + 5] <- float32 vz
            d.[o + 6] <- float32 qx
            d.[o + 7] <- float32 qy
            d.[o + 8] <- float32 qz
            d.[o + 9] <- float32 qw
            d.[o + 10] <- float32 Combat.LaserLife
            d.[o + 11] <- float32 damage
            pool.Team.[pool.Count] <- byte team
            pool.Piercing.[pool.Count] <- 0uy
            pool.ShotEffect.[pool.Count] <- byte (if team = Team.Enemy then ShipBreakup.Cause.Hostile else ShipBreakup.Cause.Laser)
            pool.Owner.[pool.Count] <- 0uy
            pool.Count <- pool.Count + 1
            true

    /// Merkt die Quelle des zuletzt erzeugten Bolts (direkt nach einem erfolgreichen spawn).
    let tag (pool: LaserPool) (owner: int) =
        if pool.Count > 0 then pool.Owner.[pool.Count - 1] <- byte owner

    /// Gibt den Platz frei: das letzte aktive Element rueckt nach.
    let kill (pool: LaserPool) (index: int) =
        let last = pool.Count - 1

        if index <> last then
            let d = pool.Data
            let src = last * Stride
            let dst = index * Stride

            for k in 0 .. Stride - 1 do
                d.[dst + k] <- d.[src + k]

            pool.Team.[index] <- pool.Team.[last]
            pool.Piercing.[index] <- pool.Piercing.[last]
            pool.ShotEffect.[index] <- pool.ShotEffect.[last]
            pool.Owner.[index] <- pool.Owner.[last]

        pool.Count <- last

/// Art eines Partikels (bestimmt Mesh und Batch beim Rendern).
module ParticleKind =
    /// Additiver Leuchtpunkt (Funken, Feuerball), zur Kamera ausgerichtet.
    [<Literal>]
    let Glow = 0

    /// Beleuchtetes, taumelndes Truemmerstueck.
    [<Literal>]
    let Debris = 1

    /// Additiver Leuchtstrich entlang der Flugrichtung (Funken, gluehende Splitter).
    [<Literal>]
    let Streak = 2

    /// Sich ausdehnender Leuchtring (Stosswelle, Schildtreffer). Die Achse ist die
    /// Ringnormale; ohne Achse schaut der Ring zur Kamera. Groesse = Endradius.
    [<Literal>]
    let Ring = 3

    /// Nachgluehende Wolke: waechst langsam und verglimmt spaet.
    [<Literal>]
    let Smoke = 4

    /// Unsichtbarer Zuender einer Folgeexplosion (Groesse = Explosionsgroesse,
    /// r = Stufe, g = Zerstoerungsklasse, b = Waffenwirkung). Zuendet am Lebensende.
    [<Literal>]
    let Fuse = 5

    /// Ruhendes Spursegment. Die Achse enthält Richtung und Länge.
    [<Literal>]
    let MissileTrail = 6

/// Partikel. Pro Partikel:
/// [x, y, z, vx, vy, vz, Restleben, Gesamtleben, Groesse, r, g, b, Achse x, Achse y, Achse z]
type ParticlePool =
    { Data: JS.Float32Array
      Kind: JS.Uint8Array
      Capacity: int
      mutable Count: int }

[<RequireQualifiedAccess>]
module ParticlePool =

    [<Literal>]
    let Stride = 15

    /// Abbremsung pro Sekunde (Funken und Truemmer kommen langsam zur Ruhe).
    [<Literal>]
    let private Drag = 1.3

    let create (capacity: int) : ParticlePool =
        { Data = JS.Constructors.Float32Array.Create(capacity * Stride)
          Kind = JS.Constructors.Uint8Array.Create capacity
          Capacity = capacity
          Count = 0 }

    /// Ist der Pool voll, wird der Partikel verworfen.
    let spawnAxis
        (pool: ParticlePool)
        (kind: int)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (life: float)
        (size: float)
        (r: float)
        (g: float)
        (b: float)
        (ax: float)
        (ay: float)
        (az: float)
        =
        if pool.Count < pool.Capacity then
            let o = pool.Count * Stride
            let d = pool.Data
            d.[o] <- float32 x
            d.[o + 1] <- float32 y
            d.[o + 2] <- float32 z
            d.[o + 3] <- float32 vx
            d.[o + 4] <- float32 vy
            d.[o + 5] <- float32 vz
            d.[o + 6] <- float32 life
            d.[o + 7] <- float32 life
            d.[o + 8] <- float32 size
            d.[o + 9] <- float32 r
            d.[o + 10] <- float32 g
            d.[o + 11] <- float32 b
            d.[o + 12] <- float32 ax
            d.[o + 13] <- float32 ay
            d.[o + 14] <- float32 az
            pool.Kind.[pool.Count] <- byte kind
            pool.Count <- pool.Count + 1

    let spawn pool kind x y z vx vy vz life size r g b =
        spawnAxis pool kind x y z vx vy vz life size r g b 0.0 0.0 0.0

    /// Bewegt alle Partikel und entfernt abgelaufene (swap-remove).
    let update (pool: ParticlePool) (dt: float) =
        let d = pool.Data
        let damping = exp (-Drag * dt)
        let mutable i = 0

        while i < pool.Count do
            let o = i * Stride
            let life = float d.[o + 6] - dt

            if life <= 0.0 then
                let last = pool.Count - 1

                if i <> last then
                    let src = last * Stride

                    for k in 0 .. Stride - 1 do
                        d.[o + k] <- d.[src + k]

                    pool.Kind.[i] <- pool.Kind.[last]

                pool.Count <- last
            // i bleibt stehen: auf dem Platz liegt jetzt ein anderer Partikel
            else
                d.[o + 6] <- float32 life
                let vx = float d.[o + 3] * damping
                let vy = float d.[o + 4] * damping
                let vz = float d.[o + 5] * damping
                d.[o + 3] <- float32 vx
                d.[o + 4] <- float32 vy
                d.[o + 5] <- float32 vz
                d.[o] <- float32 (float d.[o] + vx * dt)
                d.[o + 1] <- float32 (float d.[o + 1] + vy * dt)
                d.[o + 2] <- float32 (float d.[o + 2] + vz * dt)
                i <- i + 1

/// Asteroiden. Pro Asteroid:
/// [x, y, z, vx, vy, vz, Radius, Achse x, Achse y, Achse z, Drehrate, Phase, r, g, b, Lebenspunkte]
type AsteroidField =
    { Data: JS.Float32Array
      /// Mesh-Variante (0..Variants-1).
      Variant: JS.Uint8Array
      /// Ungeborgenes Erz: 0 = leer, 1 = tuerkis, 2 = bernsteinfarben.
      Ore: JS.Uint8Array
      Capacity: int
      mutable Count: int }

[<RequireQualifiedAccess>]
module AsteroidField =

    [<Literal>]
    let Stride = 16

    /// Anzahl unterschiedlicher Asteroiden-Meshes.
    [<Literal>]
    let Variants = 8

    let create (capacity: int) : AsteroidField =
        { Data = JS.Constructors.Float32Array.Create(capacity * Stride)
          Variant = JS.Constructors.Uint8Array.Create capacity
          Ore = JS.Constructors.Uint8Array.Create capacity
          Capacity = capacity
          Count = 0 }

    /// Fuegt einen Asteroiden hinzu; liefert false, wenn das Feld voll ist.
    let add
        (field: AsteroidField)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (radius: float)
        (ax: float)
        (ay: float)
        (az: float)
        (spin: float)
        (phase: float)
        (r: float)
        (g: float)
        (b: float)
        (variant: int)
        : bool =
        if field.Count >= field.Capacity then
            false
        else
            let o = field.Count * Stride
            let d = field.Data
            d.[o] <- float32 x
            d.[o + 1] <- float32 y
            d.[o + 2] <- float32 z
            d.[o + 3] <- float32 vx
            d.[o + 4] <- float32 vy
            d.[o + 5] <- float32 vz
            d.[o + 6] <- float32 radius
            d.[o + 7] <- float32 ax
            d.[o + 8] <- float32 ay
            d.[o + 9] <- float32 az
            d.[o + 10] <- float32 spin
            d.[o + 11] <- float32 phase
            d.[o + 12] <- float32 r
            d.[o + 13] <- float32 g
            d.[o + 14] <- float32 b
            d.[o + 15] <- float32 (radius * Combat.AsteroidHpPerRadius)
            field.Variant.[field.Count] <- byte variant
            // Bruchstuecke und andere nachtraegliche Steine erzeugen kein neues Erz.
            field.Ore.[field.Count] <- 0uy
            field.Count <- field.Count + 1
            true

    let remove (field: AsteroidField) (index: int) =
        let last = field.Count - 1

        if index <> last then
            let d = field.Data
            let src = last * Stride
            let dst = index * Stride

            for k in 0 .. Stride - 1 do
                d.[dst + k] <- d.[src + k]

            field.Variant.[index] <- field.Variant.[last]
            field.Ore.[index] <- field.Ore.[last]

        field.Count <- last

    /// Hält Anflugkorridor, Sprungtore und Relikt des angegebenen Sektors frei.
    let clearDockingArea sectorIndex cruiserPresent (field: AsteroidField) =
        let sector = Universe.sectorByIndex sectorIndex
        let outpost = sector.Outpost
        let archive = RelicArchive.position outpost.Position sectorIndex
        let works = outpost.Position + StationMeshes.worksCenter
        let worksRadius = StationMeshes.worksRadius outpost.Kind
        let serviceSite = PortWork.center sectorIndex
        let facilities = Habitats.inSector sectorIndex
        let wrecks = WreckFields.forSector sectorIndex
        let mutable i = 0
        while i < field.Count do
            let o = i * Stride
            let radius = float field.Data.[o+6]
            let point = Vec3(float field.Data.[o], float field.Data.[o+1], float field.Data.[o+2])
            let inArrivalLane = abs (point.X-outpost.Position.X) < 40.0 + radius && abs (point.Y-outpost.Position.Y) < 40.0 + radius && point.Z > outpost.Position.Z && point.Z < outpost.Position.Z+720.0
            let inCustomsLane =
                if not cruiserPresent then false
                else
                    let d = point - CapitalFlight.position
                    let e = CapitalFlight.extent
                    abs d.X < e.X + 16.0 + radius && abs d.Y < e.Y + 14.0 + radius && d.Z > -e.Z - 8.0 - radius && d.Z < 475.0 + radius
            let nearGate =
                sector.Gates |> Array.exists (fun gate -> Vec3.distance point gate.Position < gate.TriggerRadius + radius + 24.0)
            let inStation = Vec3.distance point works < worksRadius + radius + 6.0 || Vec3.distance point outpost.Position < outpost.DockRadius + radius + 25.0
            let nearWreck = wrecks |> Array.exists (fun wreck -> Vec3.distance point wreck.Position < WreckFields.SalvageRange + radius + 18.0)
            let nearFacility =
                facilities |> Array.exists (fun s -> Vec3.distance point s.Position < s.Radius + radius + 35.)
            if inArrivalLane || inCustomsLane || nearGate || inStation || nearFacility || nearWreck || Vec3.distance point archive < radius + 60.0 || Vec3.distance point serviceSite < radius + 100.0 then
                remove field i
            else i <- i + 1

    /// Erzeugt das Startfeld: ein dichtes, durchfliegbares Feld vor dem Startpunkt
    /// und einen flachen Guertel um den Ursprung. Nur beim Setup/Neustart aufrufen.
    let private generateBelt (field: AsteroidField) (rng: Rng) count oreChance =
        field.Count <- 0

        for i in 0 .. count - 1 do
            let nearField = i < 90

            // Groesse: viele kleine Brocken, wenige Riesen (Riesen nur im Guertel)
            let radius =
                if i < 3 then
                    9.0 + float i * 1.5
                elif nearField then
                    2.0 + 13.0 * Math.Pow(rng.NextFloat(), 2.0)
                elif rng.NextFloat() < 0.04 then
                    rng.Range(50.0, 90.0)
                else
                    2.0 + 30.0 * Math.Pow(rng.NextFloat(), 2.5)

            let mutable position =
                // Drei gut erreichbare Vorkommen erklaeren Bergbau direkt im Startgebiet.
                if i < 3 then
                    Vec3((float i - 1.0) * 34.0, float (i % 2) * 18.0 - 6.0, -130.0 - float i * 45.0)
                elif nearField then
                    Vec3(0.0, 0.0, -240.0) + rng.UnitVector() * rng.Range(50.0, 300.0)
                else
                    let angle = rng.Range(0.0, 2.0 * Math.PI)
                    let distance = 60.0 + 890.0 * sqrt (rng.NextFloat())
                    let height = (rng.NextFloat() + rng.NextFloat() - 1.0) * 130.0
                    Vec3(cos angle * distance, height, sin angle * distance)

            // Startbereich des Spielers freihalten
            let clearance = 45.0 + radius

            if Vec3.length position < clearance then
                position <- Vec3.normalize (position + Vec3(0.01, 0.0, 0.0)) * (clearance + 10.0)

            let axis = rng.UnitVector()
            let shade = rng.Range(0.36, 0.62)
            let bluish = rng.NextFloat() < 0.3

            let added =
                add
                    field
                    position.X
                    position.Y
                    position.Z
                    0.0
                    0.0
                    0.0
                    radius
                    axis.X
                    axis.Y
                    axis.Z
                    // Grosse Brocken drehen sich langsamer
                    (rng.Range(0.05, 0.5) * 6.0 / (4.0 + radius))
                    (rng.Range(0.0, 2.0 * Math.PI))
                    (if bluish then shade * 0.88 else shade)
                    (if bluish then shade * 0.94 else shade * 0.93)
                    (if bluish then shade else shade * 0.84)
                    (i % Variants)

            if added && (i < 3 || rng.NextFloat() < oreChance) then
                field.Ore.[field.Count - 1] <- if i % 3 = 1 then 2uy else 1uy

    let generate field rng count = generateBelt field rng count 0.25

    let generateForSector (field: AsteroidField) rng count (sector: SectorDef) =
        let density = min field.Capacity (int (round (float count * sector.AsteroidDensity)))
        generateBelt field rng density sector.OreRichness

    /// Bewegt driftende Asteroiden (Bruchstuecke); die Drift klingt langsam ab.
    let update (field: AsteroidField) (dt: float) =
        let d = field.Data
        let damping = exp (-0.35 * dt)

        for i in 0 .. field.Count - 1 do
            let o = i * Stride
            let vx = float d.[o + 3]
            let vy = float d.[o + 4]
            let vz = float d.[o + 5]

            if vx <> 0.0 || vy <> 0.0 || vz <> 0.0 then
                d.[o] <- float32 (float d.[o] + vx * dt)
                d.[o + 1] <- float32 (float d.[o + 1] + vy * dt)
                d.[o + 2] <- float32 (float d.[o + 2] + vz * dt)
                d.[o + 3] <- float32 (vx * damping)
                d.[o + 4] <- float32 (vy * damping)
                d.[o + 5] <- float32 (vz * damping)

    /// Sucht den Asteroiden, der einem Schiff auf seinem Kurs am gefaehrlichsten wird
    /// (fuer die Ausweichlogik der KI). (px..pz) = Position, (fx..fz) = normalisierte
    /// Flugrichtung. Liefert die Dringlichkeit 0..1 und schreibt die normalisierte
    /// Ausweichrichtung (quer zum Kurs, weg vom Hindernis) nach out[0..2].
    let findThreat
        (field: AsteroidField)
        (px: float)
        (py: float)
        (pz: float)
        (fx: float)
        (fy: float)
        (fz: float)
        (lookAhead: float)
        (margin: float)
        (out: JS.Float32Array)
        : float =
        let d = field.Data
        let mutable best = 0.0
        let mutable bx = 0.0
        let mutable by = 0.0
        let mutable bz = 0.0

        for i in 0 .. field.Count - 1 do
            let o = i * Stride
            let dx = float d.[o] - px
            let dy = float d.[o + 1] - py
            let dz = float d.[o + 2] - pz
            let safe = float d.[o + 6] + margin
            // Abstand entlang des Kurses bis zum naechsten Punkt am Asteroiden
            let along = dx * fx + dy * fy + dz * fz

            if along > -safe && along < lookAhead + safe then
                // Seitlicher Versatz des Asteroidenmittelpunkts zur Kurslinie
                let lx = dx - fx * along
                let ly = dy - fy * along
                let lz = dz - fz * along
                let lateralSq = lx * lx + ly * ly + lz * lz

                if lateralSq < safe * safe then
                    // Je naeher und je zentraler, desto dringlicher
                    let closeness = 1.0 - Math.Max(0.0, along - safe) / lookAhead
                    let centered = 1.0 - sqrt lateralSq / safe
                    let urgency = closeness * (0.35 + 0.65 * centered)

                    if urgency > best then
                        best <- urgency
                        let lateral = sqrt lateralSq

                        if lateral > 1e-3 then
                            bx <- -lx / lateral
                            by <- -ly / lateral
                            bz <- -lz / lateral
                        else
                            // Genau auf Kollisionskurs: irgendeine Querrichtung waehlen
                            let cx = fy * 0.0 - fz * 1.0
                            let cy = fz * 0.0 - fx * 0.0
                            let cz = fx * 1.0 - fy * 0.0
                            let cl = sqrt (cx * cx + cy * cy + cz * cz)

                            if cl > 1e-3 then
                                bx <- cx / cl
                                by <- cy / cl
                                bz <- cz / cl
                            else
                                bx <- 1.0
                                by <- 0.0
                                bz <- 0.0

        out.[0] <- float32 bx
        out.[1] <- float32 by
        out.[2] <- float32 bz
        best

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

// -------------------------------------------------------------------------------------
//  Zielvorhalt
// -------------------------------------------------------------------------------------

module Ballistics =

    let interceptTime px py pz vx vy vz speed =
        CombatCore.interceptTime px py pz vx vy vz speed

// -------------------------------------------------------------------------------------
//  Kollisionstests (reine Skalar-Mathematik)
// -------------------------------------------------------------------------------------

module Collision =
    let shipImpactDamage speed = max 0.0 (speed - 5.0) * 0.8

    // Scratch-Speicher: einmal angelegt, von den Tests wiederverwendet.
    let private local = JS.Constructors.Float32Array.Create 6
    let private axesA = JS.Constructors.Float32Array.Create 9
    let private axesB = JS.Constructors.Float32Array.Create 9
    let private rot = JS.Constructors.Float32Array.Create 9
    let private absRot = JS.Constructors.Float32Array.Create 9

    let segmentSphere x0 y0 z0 x1 y1 z1 cx cy cz radius =
        CombatCore.segmentSphere x0 y0 z0 x1 y1 z1 cx cy cz radius

    /// Strecke gegen achsenparallele Box um den Ursprung (Slab-Test).
    /// Liefert t in [0, 1] des Eintritts oder -1.
    let segmentBox
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        (hx: float)
        (hy: float)
        (hz: float)
        : float =
        let mutable tMin = 0.0
        let mutable tMax = 1.0
        let mutable hit = true

        // X-Slab
        let dx = x1 - x0

        if abs dx < 1e-9 then
            if abs x0 > hx then
                hit <- false
        else
            let inv = 1.0 / dx
            let ta = (-hx - x0) * inv
            let tb = (hx - x0) * inv
            tMin <- Math.Max(tMin, Math.Min(ta, tb))
            tMax <- Math.Min(tMax, Math.Max(ta, tb))

        // Y-Slab
        let dy = y1 - y0

        if abs dy < 1e-9 then
            if abs y0 > hy then
                hit <- false
        else
            let inv = 1.0 / dy
            let ta = (-hy - y0) * inv
            let tb = (hy - y0) * inv
            tMin <- Math.Max(tMin, Math.Min(ta, tb))
            tMax <- Math.Min(tMax, Math.Max(ta, tb))

        // Z-Slab
        let dz = z1 - z0

        if abs dz < 1e-9 then
            if abs z0 > hz then
                hit <- false
        else
            let inv = 1.0 / dz
            let ta = (-hz - z0) * inv
            let tb = (hz - z0) * inv
            tMin <- Math.Max(tMin, Math.Min(ta, tb))
            tMax <- Math.Min(tMax, Math.Max(ta, tb))

        if hit && tMin <= tMax then tMin else -1.0

    /// Rechnet einen Weltpunkt in das OBB-System eines Schiffs um (Ursprung =
    /// Boxmittelpunkt, Achsen = Schiffsachsen) und schreibt ihn nach out[offset..].
    let private toObbSpace (ship: Ship) (x: float) (y: float) (z: float) (out: JS.Float32Array) (offset: int) =
        let vx = x - ship.Position.X
        let vy = y - ship.Position.Y
        let vz = z - ship.Position.Z
        // Inverse Rotation = Rotation mit der konjugierten Quaternion
        let qx = -ship.Rotation.X
        let qy = -ship.Rotation.Y
        let qz = -ship.Rotation.Z
        let qw = ship.Rotation.W
        let tx = 2.0 * (qy * vz - qz * vy)
        let ty = 2.0 * (qz * vx - qx * vz)
        let tz = 2.0 * (qx * vy - qy * vx)
        out.[offset] <- float32 (vx + qw * tx + (qy * tz - qz * ty) - ship.ObbCenter.X)
        out.[offset + 1] <- float32 (vy + qw * ty + (qz * tx - qx * tz) - ship.ObbCenter.Y)
        out.[offset + 2] <- float32 (vz + qw * tz + (qx * ty - qy * tx) - ship.ObbCenter.Z)

    /// Strecke gegen die OBB eines Schiffs (um `padding` vergroessert).
    /// Liefert t in [0, 1] oder -1.
    let segmentObb
        (ship: Ship)
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        (padding: float)
        : float =
        toObbSpace ship x0 y0 z0 local 0
        toObbSpace ship x1 y1 z1 local 3

        segmentBox
            (float local.[0])
            (float local.[1])
            (float local.[2])
            (float local.[3])
            (float local.[4])
            (float local.[5])
            (ship.ObbHalf.X + padding)
            (ship.ObbHalf.Y + padding)
            (ship.ObbHalf.Z + padding)

    /// Kugel gegen die OBB eines Schiffs. Liefert die Eindringtiefe (> 0 bei
    /// Ueberlappung, sonst -1) und schreibt die Stossnormale in Weltkoordinaten
    /// (von der Kugel zum Schiff) nach out[0..2].
    let sphereObb (ship: Ship) (cx: float) (cy: float) (cz: float) (radius: float) (out: JS.Float32Array) : float =
        toObbSpace ship cx cy cz local 0
        let lx = float local.[0]
        let ly = float local.[1]
        let lz = float local.[2]
        let hx = ship.ObbHalf.X
        let hy = ship.ObbHalf.Y
        let hz = ship.ObbHalf.Z
        // Naechster Punkt der Box zum Kugelmittelpunkt
        let qx = Math.Max(-hx, Math.Min(hx, lx))
        let qy = Math.Max(-hy, Math.Min(hy, ly))
        let qz = Math.Max(-hz, Math.Min(hz, lz))
        let dx = qx - lx
        let dy = qy - ly
        let dz = qz - lz
        let distSq = dx * dx + dy * dy + dz * dz

        if distSq >= radius * radius then
            -1.0
        else
            let dist = sqrt distSq
            let mutable nx = 0.0
            let mutable ny = 1.0
            let mutable nz = 0.0

            if dist > 1e-6 then
                nx <- dx / dist
                ny <- dy / dist
                nz <- dz / dist
            else
                // Kugelmittelpunkt liegt in der Box: vom Mittelpunkt weg zur Boxmitte
                let len = sqrt (lx * lx + ly * ly + lz * lz)

                if len > 1e-6 then
                    nx <- -lx / len
                    ny <- -ly / len
                    nz <- -lz / len

            // Normale zurueck in Weltkoordinaten drehen
            let rx = ship.Rotation.X
            let ry = ship.Rotation.Y
            let rz = ship.Rotation.Z
            let rw = ship.Rotation.W
            let tx = 2.0 * (ry * nz - rz * ny)
            let ty = 2.0 * (rz * nx - rx * nz)
            let tz = 2.0 * (rx * ny - ry * nx)
            out.[0] <- float32 (nx + rw * tx + (ry * tz - rz * ty))
            out.[1] <- float32 (ny + rw * ty + (rz * tx - rx * tz))
            out.[2] <- float32 (nz + rw * tz + (rx * ty - ry * tx))
            radius - dist

    /// Schreibt die drei Achsen einer Orientierung zeilenweise nach out[0..8].
    let private writeAxes (q: Quat) (out: JS.Float32Array) =
        let x = q.X
        let y = q.Y
        let z = q.Z
        let w = q.W
        out.[0] <- float32 (1.0 - 2.0 * (y * y + z * z))
        out.[1] <- float32 (2.0 * (x * y + w * z))
        out.[2] <- float32 (2.0 * (x * z - w * y))
        out.[3] <- float32 (2.0 * (x * y - w * z))
        out.[4] <- float32 (1.0 - 2.0 * (x * x + z * z))
        out.[5] <- float32 (2.0 * (y * z + w * x))
        out.[6] <- float32 (2.0 * (x * z + w * y))
        out.[7] <- float32 (2.0 * (y * z - w * x))
        out.[8] <- float32 (1.0 - 2.0 * (x * x + y * y))

    /// OBB gegen OBB nach dem Separating Axis Theorem: Zwei konvexe Koerper
    /// ueberlappen genau dann, wenn auf KEINER der 15 Kandidatenachsen (3 + 3
    /// Flaechennormalen, 9 Kantenkreuzprodukte) eine Luecke zwischen ihren
    /// Projektionen liegt.
    let obbObb (a: Ship) (b: Ship) : bool =
        writeAxes a.Rotation axesA
        writeAxes b.Rotation axesB
        let ea0 = a.ObbHalf.X
        let ea1 = a.ObbHalf.Y
        let ea2 = a.ObbHalf.Z
        let eb0 = b.ObbHalf.X
        let eb1 = b.ObbHalf.Y
        let eb2 = b.ObbHalf.Z

        // Boxmittelpunkte in Weltkoordinaten: Position + R * ObbCenter
        let acx =
            a.Position.X
            + float axesA.[0] * a.ObbCenter.X
            + float axesA.[3] * a.ObbCenter.Y
            + float axesA.[6] * a.ObbCenter.Z

        let acy =
            a.Position.Y
            + float axesA.[1] * a.ObbCenter.X
            + float axesA.[4] * a.ObbCenter.Y
            + float axesA.[7] * a.ObbCenter.Z

        let acz =
            a.Position.Z
            + float axesA.[2] * a.ObbCenter.X
            + float axesA.[5] * a.ObbCenter.Y
            + float axesA.[8] * a.ObbCenter.Z

        let bcx =
            b.Position.X
            + float axesB.[0] * b.ObbCenter.X
            + float axesB.[3] * b.ObbCenter.Y
            + float axesB.[6] * b.ObbCenter.Z

        let bcy =
            b.Position.Y
            + float axesB.[1] * b.ObbCenter.X
            + float axesB.[4] * b.ObbCenter.Y
            + float axesB.[7] * b.ObbCenter.Z

        let bcz =
            b.Position.Z
            + float axesB.[2] * b.ObbCenter.X
            + float axesB.[5] * b.ObbCenter.Y
            + float axesB.[8] * b.ObbCenter.Z

        // rot[i*3+j] = Achse i von A . Achse j von B  (B ausgedrueckt im System von A)
        for i in 0..2 do
            for j in 0..2 do
                let r =
                    float axesA.[i * 3] * float axesB.[j * 3]
                    + float axesA.[i * 3 + 1] * float axesB.[j * 3 + 1]
                    + float axesA.[i * 3 + 2] * float axesB.[j * 3 + 2]

                rot.[i * 3 + j] <- float32 r
                // Epsilon faengt nahezu parallele Kanten ab (Kreuzprodukt ~ 0)
                absRot.[i * 3 + j] <- float32 (abs r + 1e-5)

        // Verbindungsvektor der Mittelpunkte im System von A
        let dx = bcx - acx
        let dy = bcy - acy
        let dz = bcz - acz
        let t0 = dx * float axesA.[0] + dy * float axesA.[1] + dz * float axesA.[2]
        let t1 = dx * float axesA.[3] + dy * float axesA.[4] + dz * float axesA.[5]
        let t2 = dx * float axesA.[6] + dy * float axesA.[7] + dz * float axesA.[8]

        let r00 = float rot.[0]
        let r01 = float rot.[1]
        let r02 = float rot.[2]
        let r10 = float rot.[3]
        let r11 = float rot.[4]
        let r12 = float rot.[5]
        let r20 = float rot.[6]
        let r21 = float rot.[7]
        let r22 = float rot.[8]
        let a00 = float absRot.[0]
        let a01 = float absRot.[1]
        let a02 = float absRot.[2]
        let a10 = float absRot.[3]
        let a11 = float absRot.[4]
        let a12 = float absRot.[5]
        let a20 = float absRot.[6]
        let a21 = float absRot.[7]
        let a22 = float absRot.[8]

        // Achsen von A
        if abs t0 > ea0 + eb0 * a00 + eb1 * a01 + eb2 * a02 then false
        elif abs t1 > ea1 + eb0 * a10 + eb1 * a11 + eb2 * a12 then false
        elif abs t2 > ea2 + eb0 * a20 + eb1 * a21 + eb2 * a22 then false
        // Achsen von B
        elif abs (t0 * r00 + t1 * r10 + t2 * r20) > ea0 * a00 + ea1 * a10 + ea2 * a20 + eb0 then false
        elif abs (t0 * r01 + t1 * r11 + t2 * r21) > ea0 * a01 + ea1 * a11 + ea2 * a21 + eb1 then false
        elif abs (t0 * r02 + t1 * r12 + t2 * r22) > ea0 * a02 + ea1 * a12 + ea2 * a22 + eb2 then false
        // Kreuzprodukte A0 x B0, A0 x B1, A0 x B2
        elif abs (t2 * r10 - t1 * r20) > ea1 * a20 + ea2 * a10 + eb1 * a02 + eb2 * a01 then false
        elif abs (t2 * r11 - t1 * r21) > ea1 * a21 + ea2 * a11 + eb0 * a02 + eb2 * a00 then false
        elif abs (t2 * r12 - t1 * r22) > ea1 * a22 + ea2 * a12 + eb0 * a01 + eb1 * a00 then false
        // A1 x B0, A1 x B1, A1 x B2
        elif abs (t0 * r20 - t2 * r00) > ea0 * a20 + ea2 * a00 + eb1 * a12 + eb2 * a11 then false
        elif abs (t0 * r21 - t2 * r01) > ea0 * a21 + ea2 * a01 + eb0 * a12 + eb2 * a10 then false
        elif abs (t0 * r22 - t2 * r02) > ea0 * a22 + ea2 * a02 + eb0 * a11 + eb1 * a10 then false
        // A2 x B0, A2 x B1, A2 x B2
        elif abs (t1 * r00 - t0 * r10) > ea0 * a10 + ea1 * a00 + eb1 * a22 + eb2 * a21 then false
        elif abs (t1 * r01 - t0 * r11) > ea0 * a11 + ea1 * a01 + eb0 * a22 + eb2 * a20 then false
        elif abs (t1 * r02 - t0 * r12) > ea0 * a12 + ea1 * a02 + eb0 * a21 + eb1 * a20 then false
        else true

// -------------------------------------------------------------------------------------
//  Effekte: Partikel-Explosionen und Lichtblitze (alles aus den Pools)
// -------------------------------------------------------------------------------------

module Effects =

    let private direction = JS.Constructors.Float32Array.Create 3

    /// Gleichverteilte Zufallsrichtung nach direction[0..2] (ohne Vec3-Objekt).
    let private randomDirection (rng: Rng) =
        let z = rng.Range(-1.0, 1.0)
        let angle = rng.Range(0.0, 2.0 * Math.PI)
        let r = sqrt (1.0 - z * z)
        direction.[0] <- float32 (r * cos angle)
        direction.[1] <- float32 (r * sin angle)
        direction.[2] <- float32 z

    /// Wirft `count` Partikel aus einem Punkt (mit `spread` als Streuradius) in
    /// zufaellige Richtungen; (vx, vy, vz) ist die mitgegebene Grundgeschwindigkeit.
    let burst
        (world: World)
        (kind: int)
        (count: int)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (spread: float)
        (speedMin: float)
        (speedMax: float)
        (lifeMin: float)
        (lifeMax: float)
        (sizeMin: float)
        (sizeMax: float)
        (r: float)
        (g: float)
        (b: float)
        =
        let rng = world.Rng

        for _ in 1..count do
            randomDirection rng
            let dx = float direction.[0]
            let dy = float direction.[1]
            let dz = float direction.[2]
            let speed = rng.Range(speedMin, speedMax)
            let offset = spread * rng.NextFloat()

            ParticlePool.spawn
                world.Particles
                kind
                (x + dx * offset)
                (y + dy * offset)
                (z + dz * offset)
                (vx + dx * speed)
                (vy + dy * speed)
                (vz + dz * speed)
                (rng.Range(lifeMin, lifeMax))
                (rng.Range(sizeMin, sizeMax))
                r
                g
                b

    /// Setzt einen Lichtblitz in den schwaechsten der festen Licht-Plaetze.
    let flash
        (world: World)
        (x: float)
        (y: float)
        (z: float)
        (range: float)
        (r: float)
        (g: float)
        (b: float)
        (intensity: float)
        =
        let f = world.Flashes
        let mutable slot = 0
        let mutable weakest = Double.MaxValue

        for i in 0 .. Flashes.Slots - 1 do
            let current = float f.[i * Flashes.Stride + 7]

            if current < weakest then
                weakest <- current
                slot <- i

        if intensity > weakest then
            let o = slot * Flashes.Stride
            f.[o] <- float32 x
            f.[o + 1] <- float32 y
            f.[o + 2] <- float32 z
            f.[o + 3] <- float32 range
            f.[o + 4] <- float32 r
            f.[o + 5] <- float32 g
            f.[o + 6] <- float32 b
            f.[o + 7] <- float32 intensity

    /// Lichtblitze klingen exponentiell ab.
    let updateFlashes (world: World) (dt: float) =
        let f = world.Flashes
        let decay = exp (-5.0 * dt)

        for i in 0 .. Flashes.Slots - 1 do
            let o = i * Flashes.Stride + 7
            let v = float f.[o] * decay
            f.[o] <- float32 (if v < 0.02 then 0.0 else v)

    /// Wie burst, aber als Kegel um die Richtung (nx, ny, nz): spread 0 ist ein Strahl,
    /// 1 etwa ein Halbraum, groessere Werte naehern sich der Kugel.
    let cone
        (world: World)
        (kind: int)
        (count: int)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (nx: float)
        (ny: float)
        (nz: float)
        (spread: float)
        (speedMin: float)
        (speedMax: float)
        (lifeMin: float)
        (lifeMax: float)
        (sizeMin: float)
        (sizeMax: float)
        (r: float)
        (g: float)
        (b: float)
        =
        let rng = world.Rng

        for _ in 1..count do
            randomDirection rng
            let mutable dx = nx + float direction.[0] * spread
            let mutable dy = ny + float direction.[1] * spread
            let mutable dz = nz + float direction.[2] * spread
            let length = sqrt (dx * dx + dy * dy + dz * dz)

            if length > 1e-4 then
                dx <- dx / length
                dy <- dy / length
                dz <- dz / length
            else
                dx <- nx
                dy <- ny
                dz <- nz

            let speed = rng.Range(speedMin, speedMax)

            ParticlePool.spawn
                world.Particles
                kind
                x
                y
                z
                (vx + dx * speed)
                (vy + dy * speed)
                (vz + dz * speed)
                (rng.Range(lifeMin, lifeMax))
                (rng.Range(sizeMin, sizeMax))
                r
                g
                b

    /// Drosselfaktor fuer kosmetische Partikel (siehe CombatVfx.throttle).
    let private thrift (world: World) =
        CombatVfx.throttle world.Particles.Count world.Particles.Capacity

    /// Kleiner Funkenregen an einem Einschlagpunkt.
    let sparks (world: World) (x: float) (y: float) (z: float) (count: int) (r: float) (g: float) (b: float) =
        let n = CombatVfx.scaled count (thrift world)
        burst world ParticleKind.Streak n x y z 0.0 0.0 0.0 0.2 10.0 38.0 0.15 0.45 0.10 0.22 r g b
        ParticleRecipes.sparks world.Time x y z count r g b

    /// Stossring. Normale (0, 0, 0) richtet ihn zur Kamera aus.
    let ring (world: World) x y z vx vy vz nx ny nz (life: float) (size: float) (r: float) (g: float) (b: float) =
        ParticlePool.spawnAxis world.Particles ParticleKind.Ring x y z vx vy vz life size r g b nx ny nz

    /// Stossring in einer zufaelligen Ebene.
    let private tiltedRing (world: World) x y z vx vy vz life size r g b =
        randomDirection world.Rng
        ring world x y z vx vy vz (float direction.[0]) (float direction.[1]) (float direction.[2]) life size r g b

    /// Stossring in einer schraegen Ebene, die aus dem Ort folgt statt aus dem Zufall der
    /// Welt: die Zufallsfolge der Simulation bleibt, wie sie ohne den Ring waere.
    let private slantedRing (world: World) x y z vx vy vz life size r g b =
        let turn = x * 0.731 + y * 1.337 + z * 0.519
        let nz = sin (x * 1.113 - y * 0.417 + z * 0.893)
        let flat = sqrt (Math.Max(0.0, 1.0 - nz * nz))
        ring world x y z vx vy vz (flat * cos turn) (flat * sin turn) nz life size r g b

    /// Huellentreffer: Funkenfaecher von der Oberflaeche weg, gluehende Splitter, Einschlagblitz.
    /// (nx, ny, nz) ist die Oberflaechennormale, (vx, vy, vz) die Geschwindigkeit des Ziels.
    let hullHit (world: World) x y z nx ny nz vx vy vz (radius: float) (damage: float) =
        let scale = CombatVfx.hitScale radius
        let count = CombatVfx.scaled (CombatVfx.hitSparks radius damage) (thrift world)
        let thick = sqrt scale
        cone world ParticleKind.Streak count x y z vx vy vz nx ny nz 0.9 18.0 (48.0 + 10.0 * scale) 0.15 0.5 (0.10 * thick) (0.20 * thick) 1.6 0.9 0.35
        // Gluehende Splitter: langsamer, groesser, kuehlen lange nach
        cone world ParticleKind.Streak (1 + count / 4) x y z vx vy vz nx ny nz 0.7 6.0 22.0 0.5 1.1 (0.16 * thick) (0.28 * thick) 1.5 0.5 0.12
        ParticlePool.spawn world.Particles ParticleKind.Debris x y z (vx + nx * 9.0) (vy + ny * 9.0) (vz + nz * 9.0) 1.4 (0.14 * scale) 0.30 0.30 0.34
        ParticlePool.spawn world.Particles ParticleKind.Glow x y z vx vy vz 0.11 (1.3 * scale) 1.7 1.1 0.55
        flash world x y z (10.0 + 4.0 * scale) 1.0 0.7 0.4 1.6
        ParticleRecipes.hullHit world.Time x y z nx ny nz vx vy vz radius damage

    /// Schildtreffer: die Blase leuchtet an der Trefferstelle auf - zwei Ringe laufen
    /// ueber die Schildflaeche, dazu ein kurzer Kern und wenige blaue Funken.
    let shieldHit (world: World) x y z nx ny nz vx vy vz (radius: float) (strength: float) =
        let scale = CombatVfx.hitScale radius
        let px = x + nx * 0.25
        let py = y + ny * 0.25
        let pz = z + nz * 0.25
        ring world px py pz vx vy vz nx ny nz 0.26 (1.5 * scale) (0.45*strength) (1.05*strength) (1.9*strength)
        ring world px py pz vx vy vz nx ny nz 0.42 (2.9 * scale) (0.16*strength) (0.50*strength) (1.05*strength)
        ParticlePool.spawn world.Particles ParticleKind.Glow px py pz vx vy vz 0.13 (1.5 * scale) 0.55 1.1 1.9
        cone world ParticleKind.Streak (CombatVfx.scaled 5 (thrift world)) px py pz vx vy vz nx ny nz 1.6 10.0 30.0 0.12 0.32 0.09 0.16 0.4 0.85 1.6
        flash world x y z (10.0 + 4.0 * scale) 0.3 0.7 1.0 1.6
        ParticleRecipes.shieldHit world.Time x y z nx ny nz vx vy vz radius

    /// Lichtblitz an einer Rohrmuendung. Den farbigen Muendungsstern zeichnet Main
    /// aus dem jungen Bolt (Farbe der Quelle).
    let muzzleFlash (world: World) x y z (size: float) (player: bool) =
        if player then flash world x y z (8.0 + size * 5.0) 0.45 1.0 0.85 1.1
        else flash world x y z (8.0 + size * 5.0) 1.0 0.42 0.2 0.9

    /// Feuerball-Baustein mit Radius `s`: Feuer, heisser Kern, kurzer Lichtpuls.
    let private fireball (world: World) x y z vx vy vz (s: float) (fire: int) (core: int) =
        // Grosse Feuerbaelle stehen laenger; viele ueberlagerte Scheiben werden gedimmt,
        // damit Struktur bleibt statt einer weissen Flaeche.
        let slow = 0.8 + Math.Min(1.6, s * 0.04)
        let dim = if fire > 30 then 0.7 else 1.0
        burst world ParticleKind.Glow fire x y z vx vy vz (s * 0.5) (1.0 + s * 0.3) (4.0 + s * 1.4) (0.4 * slow) (1.0 * slow) (s * 0.45) s dim (0.5 * dim) (0.14 * dim)
        burst world ParticleKind.Glow core x y z vx vy vz (s * 0.2) 0.5 (2.0 + s * 0.4) (0.22 * slow) (0.45 * slow) (s * 0.8) (s * 1.4) 1.6 1.4 1.0
        ParticlePool.spawn world.Particles ParticleKind.Glow x y z vx vy vz (0.16 * slow) (s * 3.0) 1.2 1.05 0.8

    /// Funken (schnell, kurz) und gluehende Splitter (langsam, lang) einer Explosion.
    let private shrapnel (world: World) x y z vx vy vz (s: float) (sparkCount: int) (shards: int) =
        let thick = 1.0 + Math.Min(2.0, s * 0.05)
        burst world ParticleKind.Streak sparkCount x y z vx vy vz (s * 0.3) 25.0 (70.0 + s * 3.0) 0.4 (1.0 + thick * 0.3) (0.10 * thick) (0.24 * thick) 1.5 1.0 0.45
        burst world ParticleKind.Streak shards x y z vx vy vz (s * 0.4) 8.0 (30.0 + s * 1.5) 0.8 (1.4 + thick * 0.5) (0.16 * thick) (0.32 * thick) 1.5 0.55 0.12

    /// Kleine Wrackteile und grosse, traege Rumpfbrocken.
    let private wreckage (world: World) x y z vx vy vz (s: float) (debris: int) (chunks: int) =
        let grow = 1.0 + Math.Min(3.0, s * 0.08)
        burst world ParticleKind.Debris debris x y z vx vy vz (s * 0.4) 8.0 (36.0 + s) 1.5 3.5 (0.2 * grow) (0.6 * grow) 0.32 0.32 0.36
        burst world ParticleKind.Debris chunks x y z vx vy vz (s * 0.5) 2.0 (8.0 + s * 0.5) 3.5 6.0 (s * 0.12) (s * 0.28) 0.24 0.25 0.29

    /// Nachgluehende Wolken.
    let private afterglow (world: World) x y z vx vy vz (s: float) (count: int) =
        let slow = 0.8 + Math.Min(1.2, s * 0.03)
        burst world ParticleKind.Smoke count x y z vx vy vz (s * 0.6) 1.0 (3.0 + s * 0.5) (1.6 * slow) (3.2 * slow) (s * 0.5) s 0.36 0.13 0.05

    /// Kleine Schiffe: ein schneller Feuerball mit Funken und Truemmern.
    let private blastLight (world: World) x y z vx vy vz (s: float) =
        let r = CombatVfx.recipe CombatVfx.TierLight
        fireball world x y z vx vy vz (s * 1.25) r.Fire r.Core
        shrapnel world x y z vx vy vz s r.Sparks r.Shards
        wreckage world x y z vx vy vz s r.Debris r.Chunks
        ring world x y z vx vy vz 0.0 0.0 0.0 0.24 (s * 4.5) 0.09 0.045 0.016
        // Zweite, langsamere Druckwelle in einer eigenen Ebene: gibt der Explosion Tiefe
        slantedRing world x y z vx vy vz 0.48 (s * 6.0) 0.065 0.029 0.013
        flash world x y z (s * r.FlashRange) 1.0 0.62 0.25 r.FlashIntensity
        ParticleRecipes.blast world.Time CombatVfx.TierLight x y z vx vy vz s 1.0

    /// Folgeexplosion (CombatVfx.SecondaryParticles Partikel).
    let private secondary (world: World) x y z vx vy vz (s: float) =
        fireball world x y z vx vy vz s 9 3
        shrapnel world x y z vx vy vz s 12 5
        flash world x y z (12.0 + s * 14.0) 1.0 0.66 0.3 3.5
        ParticleRecipes.secondary world.Time x y z vx vy vz s

    /// Hauptexplosion schwerer Schiffe und Kernbruch der Grossschiffe
    /// (CombatVfx.finaleParticles Partikel).
    let private finale (world: World) (tier: int) x y z vx vy vz (s: float) =
        ParticleRecipes.finale world.Time tier x y z vx vy vz s

        if tier >= CombatVfx.TierCruiser then
            fireball world x y z vx vy vz (s * 0.8) 90 20
            shrapnel world x y z vx vy vz s 140 50
            wreckage world x y z vx vy vz s 40 0
            afterglow world x y z vx vy vz s 40
            tiltedRing world x y z vx vy vz 1.7 (s * 8.0) 1.0 0.62 0.3
            tiltedRing world x y z vx vy vz 2.2 (s * 5.5) 0.5 0.25 0.12
            ring world x y z vx vy vz 0.0 0.0 0.0 0.45 (s * 3.5) 0.8 0.74 0.6
            flash world x y z (s * 14.0) 1.0 0.8 0.55 12.0
        elif tier = CombatVfx.TierCapital then
            fireball world x y z vx vy vz (s * 1.15) 44 10
            shrapnel world x y z vx vy vz s 90 30
            wreckage world x y z vx vy vz s 20 0
            afterglow world x y z vx vy vz s 22
            tiltedRing world x y z vx vy vz 1.1 (s * 7.0) 1.0 0.62 0.3
            tiltedRing world x y z vx vy vz 1.5 (s * 4.5) 0.5 0.25 0.12
            ring world x y z vx vy vz 0.0 0.0 0.0 0.35 (s * 3.5) 0.8 0.74 0.6
            flash world x y z (s * 22.0) 1.0 0.8 0.55 11.0
        else
            fireball world x y z vx vy vz (s * 1.15) 26 7
            shrapnel world x y z vx vy vz s 44 14
            wreckage world x y z vx vy vz s 10 0
            afterglow world x y z vx vy vz s 10
            tiltedRing world x y z vx vy vz 0.7 (s * 6.5) 0.32 0.17 0.08
            ring world x y z vx vy vz 0.0 0.0 0.0 0.3 (s * 5.0) 0.18 0.1 0.05
            flash world x y z (s * 26.0) 1.0 0.68 0.32 9.0

    /// Mehrstufige Zerstoerung. Die erste Stufe verdeckt das verschwindende Modell
    /// (Feuerbaelle entlang der Rumpfachse von `aft` bis `fore`, Radius `girth`),
    /// Zuender loesen danach Folgeexplosionen und die Hauptexplosion (Groesse `size`) aus.
    let private breakup (world: World) (tier: int) x y z vx vy vz ax ay az (aft: float) (fore: float) (girth: float) (size: float) =
        let r = CombatVfx.recipe tier
        let rng = world.Rng
        let points = CombatVfx.blastPoints tier
        // Grossschiffe verschwinden auf ganzer Laenge: groessere Baelle schliessen die Luecken
        let swell = if tier >= CombatVfx.TierCapital then 1.4 else 1.0

        for k in 0 .. points - 1 do
            let t = aft + (fore - aft) * (float k + 0.5) / float points
            let px = x + ax * t
            let py = y + ay * t
            let pz = z + az * t
            fireball world px py pz vx vy vz (girth * swell) (r.Fire / points) (Math.Max(1, r.Core / points))
            shrapnel world px py pz vx vy vz girth (r.Sparks / points) (r.Shards / points)
            wreckage world px py pz vx vy vz girth (r.Debris / points) (r.Chunks / points)
            afterglow world px py pz vx vy vz girth (r.Smoke / points)
            ParticleRecipes.blast world.Time tier px py pz vx vy vz girth (1.0 / float points)

        // Erst beim Kernbruch wird die Druckfront hell. Davor bleibt der Rumpf sichtbar.
        ring world x y z vx vy vz 0.0 0.0 0.0 0.3 (girth * 5.0) 0.10 0.058 0.022
        slantedRing world x y z vx vy vz 0.62 (girth * 6.5) 0.085 0.039 0.016
        flash world x y z (size * r.FlashRange) 1.0 0.62 0.25 r.FlashIntensity

        for i in 0 .. r.Secondaries - 1 do
            let t = rng.Range(aft, fore)
            randomDirection rng
            let offset = girth * 0.7 * rng.NextFloat()
            let dx = float direction.[0]
            let dy = float direction.[1]
            let dz = float direction.[2]

            ParticlePool.spawn
                world.Particles
                ParticleKind.Fuse
                (x + ax * t + dx * offset)
                (y + ay * t + dy * offset)
                (z + az * t + dz * offset)
                (vx + dx * 3.0)
                (vy + dy * 3.0)
                (vz + dz * 3.0)
                (CombatVfx.secondaryTime tier i)
                (girth * swell * rng.Range(0.55, 0.9))
                0.0
                (float tier)
                0.0

        if r.Finale > 0.0 then
            ParticlePool.spawn world.Particles ParticleKind.Fuse x y z vx vy vz r.Finale size 1.0 (float tier) 0.0

    /// Gleiche Rezepte und Zufallsfolge für alle Waffen. Auch spätere Zündungen
    /// behalten den Farbverlauf, ohne andere, bereits aktive Explosionen zu färben.
    let weaponHeat (world: World) cause emit =
        let tint = ShipBreakup.heatTint cause
        let pool = world.Particles
        let first = pool.Count
        GpuParticles.withHeatTint tint emit
        if tint.X > 0.0 then
            for i = first to pool.Count - 1 do
                let o = i * ParticlePool.Stride
                match int pool.Kind.[i] with
                | ParticleKind.Fuse -> pool.Data.[o + 11] <- float32 (int cause)
                | ParticleKind.Debris -> ()
                | _ -> GpuParticles.tintHeat tint pool.Data (o + 9)

    /// Zuendet abgelaufene Zuender. Muss vor ParticlePool.update laufen (das entfernt sie).
    let updateFuses (world: World) (dt: float) =
        let pool = world.Particles
        let d = pool.Data
        // Neue Partikel haengen hinten an; nur den Bestand von vorher pruefen.
        let count = pool.Count

        for i in 0 .. count - 1 do
            if int pool.Kind.[i] = ParticleKind.Fuse then
                let o = i * ParticlePool.Stride

                if float d.[o + 6] <= dt then
                    let x = float d.[o]
                    let y = float d.[o + 1]
                    let z = float d.[o + 2]
                    let vx = float d.[o + 3]
                    let vy = float d.[o + 4]
                    let vz = float d.[o + 5]
                    let size = float d.[o + 8]

                    weaponHeat world (enum<ShipBreakup.Cause> (int d.[o + 11])) (fun () ->
                        if d.[o + 9] > 0.5f then
                            let tier = int d.[o + 10]
                            finale world tier x y z vx vy vz size
                            world.Events.Add(BlastWave(Vec3(x, y, z), size, tier))
                        else
                            secondary world x y z vx vy vz size)

    /// Explosion ohne Rumpfbezug (Geschuetz, Torpedotreffer): bis Groesse 6,5 ein
    /// schneller Feuerball, darueber mit Folgeexplosionen und Stossring.
    let shipExplosion (world: World) (x: float) (y: float) (z: float) (vx: float) (vy: float) (vz: float) (size: float) =
        if CombatVfx.tier size = CombatVfx.TierLight then blastLight world x y z vx vy vz size
        else breakup world CombatVfx.TierHeavy x y z vx vy vz 0.0 0.0 1.0 0.0 0.0 (size * 0.8) size

    /// Zerstoerung eines Schiffs, gestaffelt nach Huellradius. Der Spieler bekommt
    /// unabhaengig von der Groesse die schwere Variante.
    let shipDestruction (world: World) (ship: Ship) =
        let p = ship.Position
        let v = ship.Velocity * 0.5
        let player = ship.Team = Team.Player
        let size = if player then ship.Radius * 0.8 else ship.Radius
        let tier = if player then CombatVfx.TierHeavy else CombatVfx.tier ship.Radius

        if tier = CombatVfx.TierLight then
            blastLight world p.X p.Y p.Z v.X v.Y v.Z size
        else
            // Rumpfachse: +Z zeigt zum Heck. Der Guertel folgt der Rumpfbreite.
            let axis = Quat.rotateVec3 ship.Rotation Vec3.unitZ
            let c = p + Quat.rotateVec3 ship.Rotation ship.ObbCenter
            let half = ship.ObbHalf.Z * 0.8
            let girth = if tier = CombatVfx.TierHeavy then size * 0.8 else Math.Max(ship.ObbHalf.X, ship.ObbHalf.Y * 2.0)
            breakup world tier c.X c.Y c.Z v.X v.Y v.Z axis.X axis.Y axis.Z (-half) half girth size

    let weaponDestruction (world: World) (ship: Ship) cause direction =
        weaponHeat world cause (fun () -> shipDestruction world ship)
        let hull =
            match CombatVfx.tier ship.Radius with
            | CombatVfx.TierLight when ship.Team = Team.Enemy && ship.Radius < 4.0 -> ShipBreakup.Hull.Drone
            | CombatVfx.TierLight -> ShipBreakup.Hull.Fighter
            | CombatVfx.TierHeavy -> ShipBreakup.Hull.Heavy
            | _ -> ShipBreakup.Hull.Capital
        ShipBreakup.start world.Breakups world.Time ship.Position ship.Velocity ship.Rotation ship.Radius hull cause direction
        |> ignore

    /// Grossexplosion des Zollkreuzers: Rumpf von `aft` bis `fore` entlang `axis`.
    let cruiserBreakup (world: World) (center: Vec3) (axis: Vec3) (aft: float) (fore: float) (girth: float) =
        breakup world CombatVfx.TierCruiser center.X center.Y center.Z 0.0 0.0 0.0 axis.X axis.Y axis.Z aft fore girth (girth * 1.5)

    /// Kleine Vorexplosion auf der Huelle eines schwer angeschlagenen Schiffs.
    let hullPop (world: World) x y z vx vy vz (s: float) =
        fireball world x y z vx vy vz s 4 1
        burst world ParticleKind.Streak 6 x y z vx vy vz 0.2 12.0 40.0 0.2 0.6 0.10 0.2 1.5 0.9 0.4
        flash world x y z (8.0 + s * 10.0) 1.0 0.6 0.3 1.8
        ParticleRecipes.hullPop world.Time x y z vx vy vz s

    /// Zerplatzen eines Asteroiden: Staubwolke, Gesteinssplitter, schwacher Blitz.
    let rockBurst
        (world: World)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (radius: float)
        (r: float)
        (g: float)
        (b: float)
        =
        let scale = Math.Min(radius, 30.0)
        let dust = 8 + int (scale * 1.2)
        let chips = 6 + int (scale * 1.5)

        burst
            world
            ParticleKind.Glow
            dust
            x
            y
            z
            vx
            vy
            vz
            (radius * 0.7)
            1.0
            (6.0 + scale * 0.6)
            0.6
            1.5
            (radius * 0.25)
            (radius * 0.6)
            (r * 0.4)
            (g * 0.36)
            (b * 0.32)

        burst world ParticleKind.Glow 14 x y z vx vy vz (radius * 0.3) 15.0 50.0 0.3 0.8 0.10 0.26 1.3 0.8 0.35

        burst
            world
            ParticleKind.Debris
            chips
            x
            y
            z
            vx
            vy
            vz
            (radius * 0.6)
            5.0
            (16.0 + scale)
            1.5
            3.5
            (0.15 + radius * 0.04)
            (0.35 + radius * 0.10)
            r
            g
            b

        flash world x y z (20.0 + radius * 4.0) 1.0 0.7 0.4 (1.5 + scale * 0.12)
        ParticleRecipes.rockBurst world.Time x y z vx vy vz radius r g b

// -------------------------------------------------------------------------------------
//  Schaden
// -------------------------------------------------------------------------------------

module Damage =

    [<Literal>]
    let CriticalHull = 0.30

    /// Schaden an einem Schiff: erst der Schild, der Rest geht auf die Huelle.
    let hitShipAt (world: World) (target: Ship) (amount: float) (pierces: bool) cause direction contact =
        if target.Alive && amount > 0.0 then
            let sector =
                if world.DamageEnabled && target.Systems.Directed && Vec3.lengthSq contact > 1e-8 then
                    WraithShield.sector target.Rotation contact
                else -1
            let struct (absorbed, overflow) =
                if cause = ShipBreakup.Cause.Chen then
                    CombatCore.kineticHit target.Systems.Fields target.Shield target.MaxShield sector amount
                else CombatCore.resolveHit target.Systems.Fields target.Shield target.MaxShield sector pierces amount
            let shieldWasUp = target.Shield > 0.0
            let hullWasSafe = target.Hull >= target.MaxHull * CriticalHull
            if world.DamageEnabled then
                target.Shield <- target.Shield - absorbed
                target.Hull <- target.Hull - overflow
                if overflow > 0.0 && target.Hull > 0.0 then
                    let sys = target.Systems
                    let local = Quat.rotateVec3 (Quat.conjugate target.Rotation) contact
                    match FlightSystems.damage sys local overflow with
                    | Some part when target.Team = Team.Enemy &&
                                     not (sys.Breach |> Option.exists (fun hit -> hit.Part = FlightSystems.Part.Engine)) ->
                        let incoming = target.Velocity - direction
                        let bearing =
                            if Vec3.lengthSq direction > 1e-8 && Vec3.lengthSq incoming > 1e-8 then incoming
                            else contact
                        sys.Breach <- Some { Part = part; Local = local; Bearing = Vec3.normalize bearing; Time = world.Time }
                    | _ -> ()
            target.ShieldDelay <- target.ShieldRechargeDelay
            target.HitFlash <- 1.0

            if absorbed > 0.0 then
                target.ShieldFlash <- 1.0
                target.ShieldContact <-
                    if Vec3.lengthSq direction < 1e-8 then Vec3.zero
                    else Quat.rotateVec3 (Quat.conjugate target.Rotation) (Vec3.normalize (target.Velocity - direction))

            let survived = target.Hull > 0.0
            let broken = survived && shieldWasUp && target.Shield <= 0.0
            let critical = survived && hullWasSafe && target.Hull < target.MaxHull * CriticalHull
            // Bei Übungszielen nur den simulierten Kontakt bestätigen.
            let hullDamage = if world.DamageEnabled then overflow else 0.0
            world.Events.Add(ShipHit(target.Team, absorbed + overflow, absorbed > 0.0, hullDamage, broken, critical))

            let player = target.Team = Team.Player
            let sleeve = if player then PilotSkills.level world.Pilot 2 else 0
            if sleeve >= 2 && shieldWasUp && target.Shield <= 0.0 && world.Pilot.BypassCooldown <= 0.0 && target.Hull > 0.0 then
                target.Overdrive <- max target.Overdrive 4.0
                world.Pilot.BypassCooldown <- 25.0
            if target.Hull <= 0.0 && sleeve = 3 && not (PilotSkills.contains world.Pilot.Rescues world.SectorIndex) then
                world.Pilot.Rescues <- world.Pilot.Rescues ||| (1 <<< world.SectorIndex)
                target.Hull <- target.MaxHull * 0.30
                target.Shield <- target.MaxShield
                target.Overdrive <- max target.Overdrive 3.0
                world.Events.Add StackRescue
            elif target.Hull <= 0.0 then
                target.Hull <- 0.0
                target.Alive <- false
                target.ShieldFlash <- 0.0
                // Ein totes Schiff bewegt sich nicht mehr: Interpolation einfrieren
                target.PrevPosition <- target.Position
                target.PrevRotation <- target.Rotation
                let p = target.Position
                Effects.weaponDestruction world target cause direction
                let slot =
                    if player then -1
                    elif target.Team = Team.Wingman then -2
                    else world.Enemies |> Array.tryFindIndex (fun ship -> obj.ReferenceEquals(ship, target)) |> Option.defaultValue -1
                world.Events.Add(ShipDestroyed(target.Team, p, slot))
                // Das Wrack steht still (sonst zoege der Raumstaub weiter Streifen)
                target.Velocity <- Vec3.zero

            // Am Einschlag auswerten. Zwischen Salve und Treffer kann das Ziel wechseln.
            if world.DamageEnabled && target.Alive && cause = ShipBreakup.Cause.Cryo then
                target.Velocity <- target.Velocity * 0.72
                target.ShieldDelay <- max target.ShieldDelay Combat.ShieldRegenDelay

    let hitShipFrom world (target: Ship) amount pierces cause direction =
        let contact = if Vec3.lengthSq direction < 1e-8 then Vec3.zero else target.Velocity - direction
        hitShipAt world target amount pierces cause direction contact

    let hitShip world target amount pierces =
        hitShipFrom world target amount pierces ShipBreakup.Cause.Impact Vec3.zero

    let ship world target amount = hitShip world target amount false

    /// Schaden an Asteroid `index`. Bei 0 Lebenspunkten zerplatzt er; grosse
    /// Brocken zerfallen dabei in 2-3 Bruchstuecke, die aus dem Pool kommen.
    /// Achtung: Zerstoerung ordnet das Feld um (swap-remove) und haengt hinten an.
    let asteroid (world: World) (index: int) (amount: float) (byTeam: Team) =
        let field = world.Asteroids
        let d = field.Data
        let o = index * AsteroidField.Stride
        let hp = float d.[o + 15] - amount

        if hp > 0.0 then
            d.[o + 15] <- float32 hp
        else
            let rng = world.Rng
            let x = float d.[o]
            let y = float d.[o + 1]
            let z = float d.[o + 2]
            let vx = float d.[o + 3]
            let vy = float d.[o + 4]
            let vz = float d.[o + 5]
            let radius = float d.[o + 6]
            let r = float d.[o + 12]
            let g = float d.[o + 13]
            let b = float d.[o + 14]
            // Erst entfernen - das schafft sicher Platz fuer die Bruchstuecke
            AsteroidField.remove field index
            Effects.rockBurst world x y z vx vy vz radius r g b

            if radius >= Combat.SplitRadius then
                let pieces = if rng.NextFloat() < 0.5 then 2 else 3

                for _ in 1..pieces do
                    // Zufallsrichtung skalar erzeugen (kein Vec3 im Spielbetrieb)
                    let dz = rng.Range(-1.0, 1.0)
                    let angle = rng.Range(0.0, 2.0 * Math.PI)
                    let dr = sqrt (1.0 - dz * dz)
                    let dx = dr * cos angle
                    let dy = dr * sin angle
                    let pieceRadius = radius * rng.Range(0.45, 0.62)
                    let speed = rng.Range(5.0, 14.0)
                    // Neue Drehachse: senkrecht zur Flugrichtung des Bruchstuecks
                    let ax = dy
                    let ay = -dx
                    let az = 0.0
                    let al = Math.Max(1e-3, sqrt (ax * ax + ay * ay))

                    AsteroidField.add
                        field
                        (x + dx * radius * 0.4)
                        (y + dy * radius * 0.4)
                        (z + dz * radius * 0.4)
                        (vx + dx * speed)
                        (vy + dy * speed)
                        (vz + dz * speed)
                        pieceRadius
                        (ax / al)
                        (ay / al)
                        az
                        (rng.Range(0.3, 1.4))
                        (rng.Range(0.0, 2.0 * Math.PI))
                        r
                        g
                        b
                        (int (rng.NextFloat() * float AsteroidField.Variants) % AsteroidField.Variants)
                    |> ignore

            world.Events.Add(AsteroidDestroyed(radius, byTeam, Vec3(x, y, z)))

// -------------------------------------------------------------------------------------
//  Simulation
// -------------------------------------------------------------------------------------

[<RequireQualifiedAccess>]
module CapitalCombat =
    /// -1 = armour, 0/1 = exposed gun, 2 = friendly bomber.
    let trace state friendly (start: Vec3) (finish: Vec3) =
        let mutable nearest, part = 2.0, -1
        let check t id =
            if t >= 0.0 && t < nearest then
                nearest <- t
                part <- id
        let sphere (p: Vec3) radius id =
            check (Collision.segmentSphere start.X start.Y start.Z finish.X finish.Y finish.Z p.X p.Y p.Z radius) id
        if friendly then
            let a, b = start - CapitalFlight.position, finish - CapitalFlight.position
            if Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z 0.0 0.0 0.0 CapitalFlight.reach >= 0.0 then
                for center,half in CapitalFlight.plates do
                    let s,e = a-center,b-center
                    check (Collision.segmentBox s.X s.Y s.Z e.X e.Y e.Z half.X half.Y half.Z) -1
                for i in 0..1 do
                    if state.Guns.[i] > 0.0 then sphere (CapitalFlight.position + CapitalFlight.gunOffsets.[i]) CapitalFlight.gunRadius i
        elif state.Role = CapitalFlight.Escort then sphere (CapitalFlight.allyPosition state) 5.8 2
        struct (nearest,part)

    let hit world state part amount (point: Vec3) =
        // Panzerung: Funkenfaecher vom Rumpf weg, im Massstab des Kreuzers
        let n = Vec3.normalize (point - CapitalFlight.position)
        Effects.hullHit world point.X point.Y point.Z n.X n.Y n.Z 0.0 0.0 0.0 14.0 amount
        let mutable destroyed = false
        if part = 2 then state.WingHull <- max 0.0 (state.WingHull - amount)
        elif part >= 0 then
            let prev = state.Guns.[part]
            state.Guns.[part] <- max 0.0 (prev - amount)
            if prev > 0.0 && state.Guns.[part] = 0.0 then
                destroyed <- true
                Effects.shipExplosion world point.X point.Y point.Z 0.0 0.0 0.0 CapitalFlight.gunRadius
        world.Events.Add(CapitalHit(point, part, destroyed))

    let defend (world: World) state dt =
        state.Volley <- max 0.0 (state.Volley - dt)
        if state.Volley <= 0.0 && Array.exists (fun hp -> hp > 0.0) state.Guns then
            let i = if state.Guns.[state.NextGun] > 0.0 then state.NextGun else 1-state.NextGun
            let gun = CapitalFlight.position + CapitalFlight.gunOffsets.[i]
            let target = if state.Role = CapitalFlight.Escort then CapitalFlight.allyPosition state else world.Player.Position
            if Vec3.distance gun target < 470.0 then
                let direction = Vec3.normalize (target - gun)
                let q = Quat.lookRotation direction Vec3.unitY
                let p = gun + direction * CapitalFlight.muzzleReach
                let v = direction * 385.0
                if LaserPool.spawn world.Lasers p.X p.Y p.Z v.X v.Y v.Z q.X q.Y q.Z q.W 4.0 Team.Enemy then
                    LaserPool.tag world.Lasers CombatVfx.OwnerBattery
                    world.Lasers.ShotEffect.[world.Lasers.Count - 1] <- byte ShipBreakup.Cause.Battery
                    Effects.muzzleFlash world p.X p.Y p.Z 12.0 false
                    world.Events.Add(CapitalGunFired p)
                state.NextGun <- 1-i
                state.Volley <- if state.Guns.[1-i] > 0.0 then 2.6 else 4.2

    let separate (ship: Ship) =
        let offset = ship.Position - CapitalFlight.position
        let reach = CapitalFlight.reach + ship.Radius
        if Vec3.lengthSq offset < reach * reach then
            for center,half in CapitalFlight.plates do
                let local = ship.Position - CapitalFlight.position - center
                let x,y,z = half.X + ship.Radius - abs local.X, half.Y + ship.Radius - abs local.Y, half.Z + ship.Radius - abs local.Z
                if min x (min y z) > 0.0 then
                    let side v = if v < 0.0 then -1.0 else 1.0
                    let depth,normal =
                        if x <= y && x <= z then x, Vec3(side local.X,0.0,0.0)
                        elif y <= z then y, Vec3(0.0,side local.Y,0.0)
                        else z, Vec3(0.0,0.0,side local.Z)
                    ship.Position <- ship.Position + normal * depth
                    ship.Velocity <- ship.Velocity - normal * min 0.0 (Vec3.dot ship.Velocity normal)

[<RequireQualifiedAccess>]
module BeamCombat =
    /// Gleiche Deckung wie bei Bolzen, aber ohne Schaden am Hindernis.
    let clear (world: World) (a: Vec3) (b: Vec3) =
        let field = world.Asteroids
        let d = field.Data
        let mutable i = 0
        let mutable visible = StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z > 1.0
        while visible && i < field.Count do
            let k = i * AsteroidField.Stride
            visible <- Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                           (float d.[k]) (float d.[k+1]) (float d.[k+2]) (float d.[k+6]) < 0.0
            i <- i + 1
        visible

    let private track (world: World) beam (mount: Vec3) dt =
        let target = world.Player
        let offset = target.Position - mount
        let distance = Vec3.length offset
        let p = beam.Profile
        let mutable strength = 0.0
        if target.Alive && Beam.inCone beam offset distance then
            let a, b = beam.Emitter, target.Position
            let t = Collision.segmentObb target a.X a.Y a.Z b.X b.Y b.Z 0.0
            let impact = Vec3.lerp a b (if t >= 0.0 then t else 1.0)
            if clear world a impact then
                beam.Impact <- impact
                strength <- Beam.power p distance
        let exposure = Beam.advance beam strength dt
        if exposure > 0.0 then
            world.Events.Add(PlayerHitFrom(Vec3.normalize (beam.Emitter - target.Position)))
            Damage.hitShipFrom world target (Beam.damage p target.Shield exposure) false ShipBreakup.Cause.Beam offset

    let ship (world: World) (source: Ship) beam dt =
        if not source.Alive || not beam.Trigger then
            Beam.advance beam 0.0 dt |> ignore
        else
            // Der Kegel steht beim ersten Aufglühen fest. Nachdrehen des Schiffs
            // verschiebt ihn erst beim nächsten Ladevorgang.
            if beam.Charge <= 0.0 then beam.Axis <- Quat.forward source.Rotation
            beam.Emitter <- source.Position + Quat.rotateVec3 source.Rotation source.GunRight
            track world beam source.Position dt

    /// Die erste intakte Batterie richtet sich vor dem Aufglühen aus. Danach kann
    /// der Pilot ihren Kegel verlassen, auch wenn der Laserturm weiter nachführt.
    let cruiser (world: World) (state: CapitalFlightState) dt =
        let beam = world.CruiserBeam
        let index = if state.Guns.[0] > 0.0 then 0 else 1
        let gun = CapitalFlight.position + CapitalFlight.gunOffsets.[index]
        let offset = world.Player.Position - gun
        if state.Guns.[index] <= 0.0 || offset.Z <= 0.0 then
            Beam.advance beam 0.0 dt |> ignore
        else
            if beam.Charge > 0.0 && Vec3.distance gun beam.Emitter > CapitalFlight.muzzleReach + 0.1 then
                Beam.interrupt beam
            if beam.Charge <= 0.0 then
                beam.Axis <- Vec3.normalize offset
                beam.Emitter <- gun + beam.Axis * CapitalFlight.muzzleReach
            track world beam gun dt

    let reflect (world: World) =
        let mutable count = 0
        let cancel beam =
            if beam.Firing then
                Beam.interrupt beam
                count <- count + 1
        for ship in world.Enemies do
            if ship.Alive then ship.Beam |> Option.iter cancel
        cancel world.CruiserBeam
        count

module Physics =

    let private normal = JS.Constructors.Float32Array.Create 3

    /// Alle Kanonen teilen sich eine Salve, einen Cooldown und ein Soundereignis.
    let private fire (world: World) (ship: Ship) slot =
        let q = ship.Rotation
        let forward = Quat.forward q
        let left = ship.Position + Quat.rotateVec3 q ship.GunLeft
        let right = ship.Position + Quat.rotateVec3 q ship.GunRight
        let dmg = if ship.Overdrive > 0.0 then ship.LaserDamage * 1.3 else ship.LaserDamage

        let owner =
            match ship.Team with
            | Team.Player -> CombatVfx.OwnerPlayer
            | Team.Wingman -> CombatVfx.OwnerBattery
            | _ -> CombatVfx.OwnerEnemySlot + Math.Max(0, slot)
        let boltSpeed = CombatCore.boltSpeed CombatCore.standardLaser ship.BoltSpeedScale
        let effect =
            match ship.Team with
            | _ when ship.ShotEffect = ShipBreakup.Cause.Chen -> ShipBreakup.Cause.Chen
            | _ when ship.ShotEffect = ShipBreakup.Cause.Cryo -> ShipBreakup.Cause.Cryo
            | Team.Wingman -> ShipBreakup.Cause.Allied
            | Team.Enemy -> ShipBreakup.Cause.Hostile
            | _ when ship.Overdrive > 0.0 && ship.ShotEffect = ShipBreakup.Cause.Laser -> ShipBreakup.Cause.Overdrive
            | _ -> ship.ShotEffect
        let mutable firedGuns = 0
        let spawnBolt gun (origin: Vec3) (dir: Vec3) =
            let ok =
                LaserPool.spawn world.Lasers origin.X origin.Y origin.Z
                    (dir.X * boltSpeed + ship.Velocity.X)
                    (dir.Y * boltSpeed + ship.Velocity.Y)
                    (dir.Z * boltSpeed + ship.Velocity.Z)
                    q.X q.Y q.Z q.W dmg ship.Team
            if ok then
                firedGuns <- firedGuns ||| gun
                LaserPool.tag world.Lasers owner
                world.Lasers.ShotEffect.[world.Lasers.Count - 1] <- byte effect
                if ship.PiercingShots then world.Lasers.Piercing.[world.Lasers.Count - 1] <- 1uy

        let converging = ship.Convergence > 1.0
        let focus = if converging then Vec3.mulAdd ship.Position forward ship.Convergence else Vec3.zero
        let firePair first left right =
            let port = not (FlightSystems.down ship.Systems FlightSystems.Part.Port)
            let starboard = not (FlightSystems.down ship.Systems FlightSystems.Part.Starboard)
            if port then spawnBolt first left (if converging then Vec3.normalize (focus - left) else forward)
            if starboard then spawnBolt (first <<< 1) right (if converging then Vec3.normalize (focus - right) else forward)
            if ship.ScatterShots then
                // Das zweite Paar kreuzt die Achse im Nahkampf. Dahinter öffnet
                // sich der Fächer unabhängig von der Zielentfernung wieder.
                let cross = Vec3.mulAdd ship.Position forward 125.0
                if port then spawnBolt first left (Vec3.normalize (cross - left))
                if starboard then spawnBolt (first <<< 1) right (Vec3.normalize (cross - right))

        let before = world.Lasers.Count
        firePair 1 left right
        if ship.IsDaaFrigate then
            firePair 4
                (ship.Position + Quat.rotateVec3 q ShipHardpoints.daaGunLeft)
                (ship.Position + Quat.rotateVec3 q ShipHardpoints.daaGunRight)
        if world.Lasers.Count > before then
            ship.LastLaserAt <- world.Time
            ship.LastLaserGuns <- firedGuns
            if ship.Team = Team.Player || world.LaserTrial.IsSome then WeaponFx.fire ship.WeaponFx world.Time firedGuns
            match world.LaserTrial with
            | Some observer -> observer.Fired ship.Team (world.Lasers.Count - before)
            | None -> ()
            let m = (left + right) * 0.5 + forward * 0.8
            if ship.Team = Team.Player then
                let c = CombatVfx.styleOf owner true (ship.Overdrive > 0.0) false 0 (int effect)
                Effects.flash world m.X m.Y m.Z (8.0 + ship.Radius * 5.0) c.R c.G c.B 0.68
            else
                Effects.muzzleFlash world m.X m.Y m.Z ship.Radius false
            world.Events.Add(LaserFired(ship.Team, ship.Position, slot))


    /// Flugmodell, Bewaffnung und Schildregeneration eines Schiffs.
    let private stepShip (world: World) (ship: Ship) slot (dt: float) (fly: Ship -> float -> unit) =
        WeaponFx.expire ship.WeaponFx world.Time
        if ship.Alive then
            fly ship dt
            let hull = StationCollision.forSector world.SectorIndex
            match StationCollision.moveAt hull world.Time ship.Radius ship.PrevPosition ship.Position ship.Velocity with
            | ValueSome (struct (previous, position, velocity)) ->
                ship.PrevPosition <- previous
                ship.Position <- position
                ship.Velocity <- velocity
            | ValueNone -> ()

            if ship.Overdrive > 0.0 then
                ship.Overdrive <- Math.Max(0.0, ship.Overdrive - dt)

            ship.FireCooldown <- ship.FireCooldown - dt

            let systems = ship.Systems
            if systems.Enabled then FlightSystems.tick systems dt
            // Bei 120 Hz sind 75 ms exakt neun Schritte. Rundungsreste dürfen
            // die mechanische Salve nicht um einen ganzen Schritt verzögern.
            let ready = ship.FireCooldown <= 0.0 || (ship.ShotEffect = ShipBreakup.Cause.Chen && ship.FireCooldown < 1e-9)
            if ship.Controls.Fire && ready && not systems.Hot then
                fire world ship slot
                let power = FlightSystems.rate systems CombatCore.Priority.Weapons
                ship.FireCooldown <- CombatCore.shotInterval ship.FireInterval power (ship.Overdrive > 0.0)
                if systems.Enabled && Flight.assistedPilot ship then FlightSystems.fired systems ship.FireInterval
            elif ship.FireCooldown < 0.0 then
                ship.FireCooldown <- 0.0

            let regen =
                if ship.Team = Team.Enemy && world.Pilot.PulseTime > 0.0 then 0.0
                else ship.ShieldRate * FlightSystems.regen systems
            ship.Shield <- CombatCore.recharge systems.Fields systems.Directed ship.Shield ship.MaxShield ship.ShieldDelay regen dt
            ship.ShieldDelay <- max 0.0 (ship.ShieldDelay - dt)

            // Partikelspuren bei kritischer Huelle (Funken/Feuer) oder aktivem Boost
            ship.TrailTimer <- ship.TrailTimer - dt

            if ship.TrailTimer <= 0.0 then
                ship.TrailTimer <- 0.045
                let hullRatio = ship.Hull / ship.MaxHull

                let v = ship.Velocity
                let trails = CombatVfx.trailsAllowed world.Particles.Count world.Particles.Capacity

                if hullRatio < 0.42 || FlightSystems.down ship.Systems FlightSystems.Part.Engine then
                    let p = ship.Position + Quat.rotateVec3 ship.Rotation (Vec3(0.0, 0.1, 1.4))
                    Effects.burst world ParticleKind.Glow 2 p.X p.Y p.Z (v.X * 0.35) (v.Y * 0.35) (v.Z * 0.35) 0.5 3.0 11.0 0.25 0.55 0.18 0.42 1.2 0.45 0.12

                    // Schwere Schiffe kuendigen ihr Ende an: Vorexplosionen auf der Huelle
                    if hullRatio < 0.25 && ship.Radius >= 6.5 && world.Rng.NextFloat() < 0.07 then
                        let h = ship.ObbHalf
                        let local = Vec3(world.Rng.Range(-h.X, h.X), h.Y * 0.6, world.Rng.Range(-h.Z, h.Z))
                        let p = ship.Position + Quat.rotateVec3 ship.Rotation (ship.ObbCenter + local)
                        Effects.hullPop world p.X p.Y p.Z v.X v.Y v.Z (ship.Radius * 0.16)

                if not trails then
                    ()
                elif ship.Team = Team.Player then
                    if ship.Boost > 0.45 then
                        // Boostspur: zwei helle Baender hinter den Duesen
                        let left, right =
                            if ship.IsDaaFrigate then ShipHardpoints.daaEngineLeft, ShipHardpoints.daaEngineRight
                            elif ship.IsRaupe then ShipHardpoints.raupeEngineLeft, ShipHardpoints.raupeEngineRight
                            else ShipHardpoints.playerEngineLeft, ShipHardpoints.playerEngineRight
                        let pL = ship.Position + Quat.rotateVec3 ship.Rotation left
                        let pR = ship.Position + Quat.rotateVec3 ship.Rotation right
                        Effects.burst world ParticleKind.Glow 2 pL.X pL.Y pL.Z (v.X * 0.2) (v.Y * 0.2) (v.Z * 0.2) 0.12 1.0 5.0 0.28 0.55 0.22 0.40 0.22 0.80 1.40
                        Effects.burst world ParticleKind.Glow 2 pR.X pR.Y pR.Z (v.X * 0.2) (v.Y * 0.2) (v.Z * 0.2) 0.12 1.0 5.0 0.28 0.55 0.22 0.40 0.22 0.80 1.40
                elif ship.Boost > 0.3 || Vec3.lengthSq v > 34.0 * 34.0 then
                    // Schnelle Gegner ziehen eine kurze Glutspur vom Heck
                    let p = ship.Position + Quat.rotateVec3 ship.Rotation (ship.ObbCenter + Vec3(0.0, 0.0, ship.ObbHalf.Z))
                    let s = 0.16 + ship.Radius * 0.035
                    Effects.burst world ParticleKind.Glow 1 p.X p.Y p.Z (v.X * 0.2) (v.Y * 0.2) (v.Z * 0.2) (s * 0.5) 1.0 4.0 0.30 0.55 s (s * 1.7) 1.25 0.50 0.16

        if ship.HitFlash > 0.0 then
            ship.HitFlash <- Math.Max(0.0, ship.HitFlash - dt * 6.0)

        if ship.ShieldFlash > 0.0 then
            ship.ShieldFlash <- Math.Max(0.0, ship.ShieldFlash - dt * 3.2)

    /// Prueft einen Bolt (Strecke p0-p1) gegen ein Schiff: erst die Huellkugel,
    /// dann die OBB. Liefert t in [0, 1] oder -1.
    let private laserVsShip
        (ship: Ship)
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        : float =
        if not ship.Alive then
            -1.0
        elif
            Collision.segmentSphere x0 y0 z0 x1 y1 z1 ship.Position.X ship.Position.Y ship.Position.Z ship.Radius < 0.0
        then
            -1.0
        else
            Collision.segmentObb ship x0 y0 z0 x1 y1 z1 0.15

    /// Nur der Schritt, in dem der Abstand vom Spieler wieder zunimmt, meldet
    /// den Vorbeiflug. Die halboffene Strecke (0, 1] teilt sich ihre Endpunkte
    /// mit dem naechsten Schritt, auch nach Rundung im Float32-Pool.
    let private laserPass (world: World) x0 y0 z0 x1 y1 z1 =
        let player = world.Player
        let p = player.Position
        let rx = x0 - player.PrevPosition.X
        let ry = y0 - player.PrevPosition.Y
        let rz = z0 - player.PrevPosition.Z
        let dx = x1 - p.X - rx
        let dy = y1 - p.Y - ry
        let dz = z1 - p.Z - rz
        let lengthSq = dx * dx + dy * dy + dz * dz
        let approach = -(rx * dx + ry * dy + rz * dz)
        if approach > 0.0 && approach <= lengthSq then
            let t = approach / lengthSq
            let ox = rx + dx * t
            let oy = ry + dy * t
            let oz = rz + dz * t
            let x = p.X + ox
            let y = p.Y + oy
            let z = p.Z + oz
            // Bei schraegem Anflug kann der Bolt nach dem engsten Pass am
            // Ursprung noch eine Ecke treffen. Die ganze Bahn pruefen.
            if Collision.sphereObb player x y z 2.0 normal > 0.0 then
                let span = (player.Radius + 1.0) / sqrt lengthSq
                let hit =
                    Collision.segmentObb player
                        (x - dx * span) (y - dy * span) (z - dz * span)
                        (x + dx * span) (y + dy * span) (z + dz * span) 0.15
                if hit < 0.0 then
                    world.Events.Add(LaserNearMiss(Vec3(ox, oy, oz)))

    /// Bewegt alle Bolts und wertet Treffer aus (Asteroiden, gegnerische Schiffe).
    let private updateLasers (world: World) (dt: float) =
        let pool = world.Lasers
        let station = StationCollision.forSector world.SectorIndex
        let d = pool.Data
        let field = world.Asteroids
        let a = field.Data
        let enemies = world.Enemies
        let mutable i = 0

        while i < pool.Count do
            let o = i * LaserPool.Stride
            let x0 = float d.[o]
            let y0 = float d.[o + 1]
            let z0 = float d.[o + 2]
            let x1 = x0 + float d.[o + 3] * dt
            let y1 = y0 + float d.[o + 4] * dt
            let z1 = z0 + float d.[o + 5] * dt
            let team = int pool.Team.[i]
            let damage = float d.[o + 11]

            // Fruehesten Treffer entlang der Strecke suchen
            let mutable hitT = 2.0
            let mutable hitAsteroid = -1
            let mutable hitShip = None
            let mutable hitEnemy = -1

            for k in 0 .. field.Count - 1 do
                let ao = k * AsteroidField.Stride

                let t =
                    Collision.segmentSphere
                        x0
                        y0
                        z0
                        x1
                        y1
                        z1
                        (float a.[ao])
                        (float a.[ao + 1])
                        (float a.[ao + 2])
                        (float a.[ao + 6])

                if t >= 0.0 && t < hitT then
                    hitT <- t
                    hitAsteroid <- k

            if team = int Team.Player || team = int Team.Wingman then
                for k in 0 .. enemies.Length - 1 do
                    let t = laserVsShip enemies.[k] x0 y0 z0 x1 y1 z1

                    if t >= 0.0 && t < hitT then
                        hitT <- t
                        hitAsteroid <- -1
                        hitShip <- Some enemies.[k]
                        hitEnemy <- k
            else
                let t = laserVsShip world.Player x0 y0 z0 x1 y1 z1

                if t >= 0.0 && t < hitT then
                    hitT <- t
                    hitAsteroid <- -1
                    hitShip <- Some world.Player

                match world.Wingman with
                | Some wing ->
                    let t = laserVsShip wing x0 y0 z0 x1 y1 z1
                    if t >= 0.0 && t < hitT then
                        hitT <- t
                        hitAsteroid <- -1
                        hitShip <- Some wing
                | None -> ()

            let mutable capitalPart = -2
            match world.Customs with
            | Some state ->
                let struct (t, part) = CapitalCombat.trace state (team = int Team.Player) (Vec3(x0,y0,z0)) (Vec3(x1,y1,z1))
                if t < hitT then
                    hitT <- t
                    capitalPart <- part
            | None -> ()

            let stationT = StationCollision.laserHitAt station world.Time x0 y0 z0 x1 y1 z1
            // Endpunkt vor dem Tausch des Poolplatzes sichern, auch bei Deckung.
            let owned = int pool.Owner.[i] = CombatVfx.OwnerPlayer && team = int Team.Player
            let cause = enum<ShipBreakup.Cause> (int pool.ShotEffect.[i])
            if owned && cause = ShipBreakup.Cause.Rail then
                let t = min stationT hitT
                let life = float d.[o+10]
                if t <= 1.0 || life <= dt then
                    let f = max 0.0 (min 1.0 t)
                    let tip = Vec3(x0+(x1-x0)*f, y0+(y1-y0)*f, z0+(z1-z0)*f)
                    let velocity = Vec3(float d.[o+3],float d.[o+4],float d.[o+5])
                    WeaponFx.stopRail world.Player.WeaponFx world.Time tip velocity (Combat.LaserLife - life + dt*f)
            if stationT <= 1.0 && stationT <= hitT then
                LaserPool.kill pool i
            elif hitT <= 1.0 then
                let hx = x0 + (x1 - x0) * hitT
                let hy = y0 + (y1 - y0) * hitT
                let hz = z0 + (z1 - z0) * hitT

                if capitalPart <> -2 then
                    CapitalCombat.hit world world.Customs.Value capitalPart damage (Vec3(hx,hy,hz))
                elif hitAsteroid >= 0 then
                    Effects.sparks world hx hy hz 5 1.2 0.8 0.4
                    let ore = int field.Ore.[hitAsteroid]
                    let ao = hitAsteroid * AsteroidField.Stride
                    let radius = float a.[ao + 6]
                    // Erz liegt unter einer Kruste (Combat.oreCrust): Erst wenn ein Treffer die
                    // Trefferpunkte unter den Grundwert des Felsens drückt, bricht die Ader auf.
                    let crust = float a.[ao + 15] - damage - radius * Combat.AsteroidHpPerRadius
                    if team = int Team.Player && ore > 0 && crust > 0.0 then
                        Effects.sparks world hx hy hz 6 1.0 0.55 0.15
                        world.Events.Add(OreCrustHit(Vec3(hx, hy, hz), min 1.0 (crust / Combat.oreCrust radius)))
                    elif team = int Team.Player && ore > 0 then
                        // Vor Schaden/Swap entfernen: auch zwei gleichzeitige Bolts bergen
                        // dieses Vorkommen nur einmal. Gegnerfeuer verbraucht das Erz nicht.
                        field.Ore.[hitAsteroid] <- 0uy
                        let center = Vec3(float a.[ao], float a.[ao + 1], float a.[ao + 2])
                        let hit = Vec3(hx, hy, hz)
                        let fromCenter = hit - center
                        let toPlayer = world.Player.Position - hit
                        let direction =
                            if Vec3.lengthSq toPlayer > 1e-6 then Vec3.normalize toPlayer
                            elif Vec3.lengthSq fromCenter > 1e-6 then Vec3.normalize fromCenter
                            else Vec3.unitY
                        // Vom echten Einschlag Richtung Spieler bis ausserhalb der
                        // erweiterten Oberflaeche: Kristalle bleiben auch am Rand erreichbar.
                        let reach = radius + 6.0
                        let projection = Vec3.dot fromCenter direction
                        let offset =
                            -projection + sqrt (max 0.0 (projection * projection + reach * reach - Vec3.lengthSq fromCenter))
                        let position = Vec3.mulAdd hit direction (max 0.0 offset)
                        let count = max 1 (min 4 (int (radius / 6.0) + 1))
                        world.Events.Add(MineralReleased(position, ore, count))
                    Damage.asteroid world hitAsteroid damage (enum<Team> team)
                else
                    let target = hitShip.Value

                    // Schildtreffer: Ringe auf der Blase; Huellentreffer: Funken und Splitter.
                    // Beides von der Oberflaeche weg und im Massstab des Ziels.
                    let tp = target.Position
                    let tv = target.Velocity
                    let mutable nx = hx - tp.X
                    let mutable ny = hy - tp.Y
                    let mutable nz = hz - tp.Z
                    let nl = sqrt (nx * nx + ny * ny + nz * nz)

                    if nl > 1e-4 then
                        nx <- nx / nl
                        ny <- ny / nl
                        nz <- nz / nl
                    else
                        ny <- 1.0

                    if target.Shield > 0.0 then
                        // Eigene Salven erhalten zusätzlich den farbigen Kontakt
                        // am Schild. Die kurzen Standardwellen bleiben dahinter.
                        let strength =
                            if not owned || not world.DamageEnabled then 1.0
                            elif cause = ShipBreakup.Cause.Scatter then 0.19
                            else 0.38
                        Effects.shieldHit world hx hy hz nx ny nz tv.X tv.Y tv.Z target.Radius strength
                    elif cause = ShipBreakup.Cause.Chen || (owned && CombatVfx.weapon (int cause) >= 0) then
                        // Dieselbe Wärmefarbe wie beim späteren Zerbrechen, ohne
                        // zusätzliche Partikel oder Änderungen der Zufallsfolge.
                        Effects.weaponHeat world cause (fun () ->
                            Effects.hullHit world hx hy hz nx ny nz tv.X tv.Y tv.Z target.Radius damage)
                    else
                        Effects.hullHit world hx hy hz nx ny nz tv.X tv.Y tv.Z target.Radius damage
                    if target.Team = Team.Player then
                        // Gegen die Relativbewegung des Bolts zurueck liegt der Schuetze.
                        let pv = world.Player.Velocity
                        let sx = pv.X - float d.[o + 3]
                        let sy = pv.Y - float d.[o + 4]
                        let sz = pv.Z - float d.[o + 5]
                        let length = sqrt (sx * sx + sy * sy + sz * sz)
                        if length > 1e-6 then
                            world.Events.Add(PlayerHitFrom(Vec3(sx / length, sy / length, sz / length)))
                    if team = int Team.Wingman && target.Team = Team.Enemy && damage > 0.0 then
                        world.WingmanHits <- world.WingmanHits + 1
                    elif int pool.Owner.[i] = CombatVfx.OwnerPlayer && target.Team = Team.Enemy && damage > 0.0 then
                        world.PlayerLaserHits <- world.PlayerLaserHits + 1
                    let shielded = target.Shield > 0.0
                    let hullBefore, shieldBefore = target.Hull, target.Shield
                    let before = hullBefore + shieldBefore
                    Damage.hitShipAt world target damage (pool.Piercing.[i] <> 0uy) cause
                        (Vec3(float d.[o + 3], float d.[o + 4], float d.[o + 5])) (Vec3(nx,ny,nz))
                    if owned && target.Alive && damage > 0.0 then
                        let local = Quat.rotateVec3 (Quat.conjugate target.Rotation) (Vec3(hx,hy,hz) - tp)
                        WeaponFx.contact target.WeaponFx world.Time local cause
                            (target.Shield < shieldBefore) (target.Hull < hullBefore) (shielded && target.Shield <= 0.0)
                    match world.LaserTrial with
                    | Some observer -> observer.Hit (enum team) (max 0.0 (before - (target.Hull + target.Shield)))
                    | None -> ()
                    if hitEnemy >= 0 && shielded && target.Shield <= 0.0 && target.Alive && world.Wingman.IsSome then
                        world.Events.Add(EnemyShieldLost(hitEnemy, enum team))

                LaserPool.kill pool i
            // i bleibt stehen: auf dem Platz liegt jetzt ein anderer Bolt
            else
                let life = float d.[o + 10] - dt

                if life <= 0.0 then
                    LaserPool.kill pool i
                else
                    d.[o] <- float32 x1
                    d.[o + 1] <- float32 y1
                    d.[o + 2] <- float32 z1
                    d.[o + 10] <- float32 life
                    if team = int Team.Enemy && damage > 0.0 && world.Player.Alive
                       && world.DamageEnabled && world.LaserTrial.IsNone then
                        laserPass world x0 y0 z0 (float d.[o]) (float d.[o + 1]) (float d.[o + 2])
                    i <- i + 1

    /// Schiff gegen alle Asteroiden: Kugel gegen OBB, Herausschieben, Abprallen,
    /// Schaden nach Aufprallgeschwindigkeit. Laeuft rueckwaerts, weil ein
    /// zerplatzender Asteroid das Feld umordnet.
    let private collideShipAsteroids (world: World) (ship: Ship) =
        if ship.Alive then
            let field = world.Asteroids
            let a = field.Data
            let mutable k = field.Count - 1

            while k >= 0 do
                let o = k * AsteroidField.Stride
                let radius = float a.[o + 6]
                let dx = float a.[o] - ship.Position.X
                let dy = float a.[o + 1] - ship.Position.Y
                let dz = float a.[o + 2] - ship.Position.Z
                let reach = radius + ship.Radius

                // Broad Phase: Huellkugeln
                if dx * dx + dy * dy + dz * dz < reach * reach then
                    let depth = Collision.sphereObb ship (float a.[o]) (float a.[o + 1]) (float a.[o + 2]) radius normal

                    if depth > 0.0 then
                        let nx = float normal.[0]
                        let ny = float normal.[1]
                        let nz = float normal.[2]
                        // Relativgeschwindigkeit entlang der Stossnormale (< 0 = Annaeherung)
                        let rvx = ship.Velocity.X - float a.[o + 3]
                        let rvy = ship.Velocity.Y - float a.[o + 4]
                        let rvz = ship.Velocity.Z - float a.[o + 5]
                        let vn = rvx * nx + rvy * ny + rvz * nz

                        ship.Position <-
                            Vec3(
                                ship.Position.X + nx * depth,
                                ship.Position.Y + ny * depth,
                                ship.Position.Z + nz * depth
                            )

                        if vn < 0.0 then
                            // Abprallen mit Energieverlust
                            ship.Velocity <-
                                Vec3(
                                    (ship.Velocity.X - nx * vn * 1.4) * 0.85,
                                    (ship.Velocity.Y - ny * vn * 1.4) * 0.85,
                                    (ship.Velocity.Z - nz * vn * 1.4) * 0.85
                                )

                            let impact = -vn

                            if impact > 6.0 then
                                world.Events.Add(CollisionImpact(ship.Position, impact, ship.Team = Team.Player))
                                if ship.Team = Team.Player then
                                    world.Events.Add(PlayerHitFrom(Vec3.normalize (Vec3(-nx, -ny, -nz))))
                                // Die Stoßdämpfer der Sozialraupe schützen nur das eigene Schiff.
                                let damage = (impact - 6.0) * 0.9
                                Damage.ship world ship (if ship.IsRaupe then damage * 0.6 else damage)
                                // Wer schnell genug rammt, zertruemmert kleine Brocken
                                Damage.asteroid world k (impact * 0.5) ship.Team

                k <- k - 1

    /// Zwei Schiffe: Huellkugeln, dann OBB gegen OBB; bei Kontakt auseinander-
    /// schieben, Geschwindigkeit entlang der Verbindungslinie tauschen, Rammschaden.
    let private collideShips (world: World) (a: Ship) (b: Ship) =
        if a.Alive && b.Alive then
            let dx = b.Position.X - a.Position.X
            let dy = b.Position.Y - a.Position.Y
            let dz = b.Position.Z - a.Position.Z
            let reach = a.Radius + b.Radius
            let distSq = dx * dx + dy * dy + dz * dz

            if distSq < reach * reach && Collision.obbObb a b then
                let dist = Math.Max(1e-3, sqrt distSq)
                let nx = dx / dist
                let ny = dy / dist
                let nz = dz / dist
                // Annaeherungsgeschwindigkeit entlang der Verbindungslinie
                let vn =
                    (b.Velocity.X - a.Velocity.X) * nx
                    + (b.Velocity.Y - a.Velocity.Y) * ny
                    + (b.Velocity.Z - a.Velocity.Z) * nz

                // Leicht auseinanderschieben, damit sie sich nicht verhaken
                let push = (reach - dist) * 0.08
                a.Position <- Vec3(a.Position.X - nx * push, a.Position.Y - ny * push, a.Position.Z - nz * push)
                b.Position <- Vec3(b.Position.X + nx * push, b.Position.Y + ny * push, b.Position.Z + nz * push)

                if vn < 0.0 then
                    // Gleiche Massen: jeder bekommt den halben (leicht ueberhoehten) Impuls
                    let j = vn * 0.9
                    a.Velocity <- Vec3(a.Velocity.X + nx * j, a.Velocity.Y + ny * j, a.Velocity.Z + nz * j)
                    b.Velocity <- Vec3(b.Velocity.X - nx * j, b.Velocity.Y - ny * j, b.Velocity.Z - nz * j)
                    let impact = -vn

                    if impact > 5.0 then
                        let mx = (a.Position.X + b.Position.X) * 0.5
                        let my = (a.Position.Y + b.Position.Y) * 0.5
                        let mz = (a.Position.Z + b.Position.Z) * 0.5
                        Effects.sparks world mx my mz 14 1.5 0.9 0.4
                        world.Events.Add(CollisionImpact(Vec3(mx, my, mz), impact, a.Team = Team.Player || b.Team = Team.Player))
                        if a.Team = Team.Player then world.Events.Add(PlayerHitFrom(Vec3(nx, ny, nz)))
                        elif b.Team = Team.Player then world.Events.Add(PlayerHitFrom(Vec3(-nx, -ny, -nz)))
                        let damage = Collision.shipImpactDamage impact
                        Damage.ship world a damage
                        Damage.ship world b damage

    /// Ein fester Simulationsschritt. Die Steuerbefehle aller Schiffe muessen
    /// vorher gesetzt sein (Spieler: Eingabe, Gegner: AI.update).
    let stepWithFlights (world: World) (dt: float) flyPlayer flyWing flyEnemies =
        world.Time <- world.Time + dt
        ShipBreakup.expire world.Breakups world.Time
        PilotSkills.tick world.Pilot dt
        let enemies = world.Enemies

        // Gleichzeitig eintreffende Bolzen wirken in Pool-Reihenfolge auf die
        // lokalen Systeme. Das Gefechtslabor tauscht beim Rückkampf auch diese.
        let enemiesFirst = match world.LaserTrial with Some trial -> trial.EnemiesFirst | None -> false
        if enemiesFirst then
            for i in 0 .. enemies.Length - 1 do
                stepShip world enemies.[i] i dt flyEnemies

        stepShip world world.Player -1 dt flyPlayer
        match world.Wingman with
        | Some wing -> stepShip world wing -2 dt flyWing
        | None -> ()

        if not enemiesFirst then
            for i in 0 .. enemies.Length - 1 do
                stepShip world enemies.[i] i dt flyEnemies

        updateLasers world dt
        for enemy in enemies do
            match enemy.Beam with
            | Some beam -> BeamCombat.ship world enemy beam dt
            | None -> ()
        AsteroidField.update world.Asteroids dt

        collideShipAsteroids world world.Player
        match world.Customs with
        | Some state ->
            CapitalCombat.separate world.Player
            if state.Role <> 0 then
                CapitalCombat.defend world state dt
                BeamCombat.cruiser world state dt
            else Beam.reset world.CruiserBeam
        | None -> ()

        for i in 0 .. enemies.Length - 1 do
            collideShipAsteroids world enemies.[i]

        match world.Wingman with
        | Some wing ->
            collideShipAsteroids world wing
            collideShips world world.Player wing
            for enemy in enemies do collideShips world wing enemy
        | None -> ()

        for i in 0 .. enemies.Length - 1 do
            collideShips world world.Player enemies.[i]

            for j in i + 1 .. enemies.Length - 1 do
                collideShips world enemies.[i] enemies.[j]

        Effects.updateFuses world dt
        ParticlePool.update world.Particles dt
        Effects.updateFlashes world dt

    let stepWithPilot world dt fly = stepWithFlights world dt fly Flight.step Flight.step

    let step (world: World) (dt: float) =
        stepWithPilot world dt Flight.step

    /// Phasen-Reflektor: vernichtet anfliegende feindliche Laserbolzen im Umkreis `radius`.
    let clearEnemyBolts (world: World) (center: Vec3) (radius: float) =
        let pool = world.Lasers
        let d = pool.Data
        let rSq = radius * radius
        let mutable cleared = 0
        let mutable i = 0
        while i < pool.Count do
            if pool.Team.[i] = byte Team.Enemy then
                let o = i * LaserPool.Stride
                let dx = float d.[o] - center.X
                let dy = float d.[o + 1] - center.Y
                let dz = float d.[o + 2] - center.Z
                if dx * dx + dy * dy + dz * dz <= rSq then
                    LaserPool.kill pool i
                    cleared <- cleared + 1
                else
                    i <- i + 1
            else
                i <- i + 1
        cleared
