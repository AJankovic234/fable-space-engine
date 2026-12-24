namespace SpaceEngine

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
    /// Eine Klinge des Zhir-Ikath ist wieder im Kiefer.
    | BladeCaught of team: Team * position: Vec3
    /// Der Zhir-Ikath hat einen Haken geschlagen.
    | Darted of team: Team * position: Vec3
    /// Der Schlund der Mhor-Ghalath beginnt zu brennen.
    | LanceLit of team: Team * position: Vec3
    /// Ein Wirkungstakt des brennenden Schlunds; zählt in der Auswertung wie eine Salve.
    | LanceTick of team: Team * hit: bool
    /// Ein Junges ist geschlüpft bzw. hat zugebissen.
    | Hatched of team: Team * position: Vec3
    | Bitten of team: Team * position: Vec3
    /// Der Stachel des Skir-Uzath sitzt. `alive` heißt: in einem Schiff, nicht in Fels oder Panzer.
    | Stung of team: Team * position: Vec3 * alive: bool
    /// Ein Takt des Zehrens am Schild (`rich`) oder an der Hülle.
    | Drained of team: Team * rich: bool
    /// Der Stachel reißt heraus; `venom` ist der Giftstand von 0 bis 1.
    | Ripped of team: Team * position: Vec3 * venom: float
    /// Die Sehne ist abgerissen oder durchgescheuert.
    | Snapped of team: Team * position: Vec3
    /// Der Stachel steckt wieder im Köcher.
    | Sheathed of team: Team
    /// Die Nesh-Arakath hat ein Netz geworfen oder als Falle gelegt.
    | NetThrown of team: Team * position: Vec3 * trap: bool
    /// Ein Netz hat `count` Schiffe gefangen und vernäht.
    | Netted of team: Team * position: Vec3 * count: int
    /// Ein Schiff ist aus dem Netz. `torn` heißt: Es hat sich freigerollt.
    | Unwebbed of victim: Team * position: Vec3 * torn: bool
    /// Der achte Dorn sitzt, das Gift birst.
    | VenomBurst of team: Team * position: Vec3
    /// Die Vrak-Ghulath springt eine Beute an.
    | Pounced of team: Team * position: Vec3
    /// Ihr Rüssel sitzt. `soft` heißt: Die Beute war mürbe, jetzt zieht er die Kapsel heraus.
    | Pierced of team: Team * position: Vec3 * soft: bool
    /// Die Kapsel mit dem Piloten ist heraus, sein Schiff bleibt leer zurück.
    | PodTaken of team: Team * position: Vec3
    /// Eine Beute hat sie abgeschüttelt.
    | ShakenOff of victim: Team * position: Vec3
    /// Eine Kapsel klebt auf dem Rücken, oder ihr Harz ist gebrochen und sie treibt frei.
    | PodSeated of team: Team * position: Vec3
    | PodFreed of team: Team * position: Vec3
    /// Jemand aus `team` hat eine frei treibende Kapsel aufgenommen.
    | PodRescued of team: Team * position: Vec3
    /// Ein leeres Schiff hängt am Faden und wird geschleudert, oder es ist zerschellt.
    | HuskFlung of team: Team * position: Vec3
    | HuskBroken of team: Team * position: Vec3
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
      mutable IsKhar: bool
      /// Salven der Partikelwerfer seit dem letzten Schlag der Plasma-Lanzen (Khar-Vulkath).
      mutable LanceSalvos: int
      /// Womit der Chitinpanzer des Khar-Vulkath zuletzt getroffen wurde.
      Hide: KharSystems.Hide
      mutable IsZhir: bool
      /// Sprungdrüsen des Zhir-Ikath.
      Dart: ZhirSystems.Dart
      /// Flugzeit, nach der eine geworfene Klinge von selbst umkehrt. Laborpiloten legen sie auf ihr Ziel.
      mutable BladeReach: float
      /// Schlund, Augentürme und Brut der Fregatte Mhor-Ghalath. Nur sie hat einen Zustand.
      mutable Mhor: MhorSystems.State option
      /// Stachel und Sehne des Zehrers Skir-Uzath. Nur er hat einen Zustand.
      mutable Skir: SkirSystems.State option
      /// Dornen und Netze der Netzwerferin Nesh-Arakath. Nur sie hat einen Zustand.
      mutable Nesh: NeshSystems.State option
      /// Netz und Dornen, die gerade an diesem Schiff hängen.
      Web: NeshSystems.Web
      /// Rüssel, Kapseln und leere Schiffe der Raubwanze Vrak-Ghulath. Nur sie hat einen Zustand.
      mutable Vrak: VrakSystems.State option
      /// Speichel und Rüssel, die gerade an diesem Schiff hängen.
      Juice: VrakSystems.Juice
      mutable FireInterval: float
      /// Schaden pro Bolt (veraenderlich: das Wave-System skaliert die Gegner).
      mutable LaserDamage: float
      /// Bolzenschaden mit Kit, aber ohne Ausbau, Forschung und Können.
      mutable BaseLaser: float
      /// Alle Prozente auf die Bordwaffen zusammen (1 = Serie). Auch die Geschütztürme feuern damit.
      mutable WeaponPower: float
      /// Anteil des üblichen Salvenabstands nach der Kühlungsforschung (1 = Serie), auch für die Türme.
      mutable Cooling: float
      /// Schutzsumme aus Grundhülle und Grundschild. Danach bemessen sich die Schutzmodule.
      mutable Frame: float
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
          IsKhar = false
          LanceSalvos = 0
          Hide = KharSystems.createHide ()
          IsZhir = false
          Dart = ZhirSystems.createDart ()
          BladeReach = ZhirSystems.reach
          Mhor = None
          Skir = None
          Nesh = None
          Web = NeshSystems.createWeb ()
          Vrak = None
          Juice = VrakSystems.createJuice ()
          FireInterval = fireInterval
          LaserDamage = laserDamage
          BaseLaser = laserDamage
          WeaponPower = 1.0
          Cooling = 1.0
          Frame = hull + shield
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

    /// Ab diesem Wert in `LastLaserGuns` haben auch die Plasma-Lanzen gefeuert.
    [<Literal>]
    let LanceGuns = 16

    let configureHull (ship: Ship) daa raupe khar zhir =
        let select standard frigate hauler xeno light =
            if daa then frigate elif raupe then hauler elif khar then xeno elif zhir then light else standard
        ship.IsDaaFrigate <- daa
        ship.IsRaupe <- raupe
        ship.IsKhar <- khar
        ship.IsZhir <- zhir
        ship.BladeReach <- ZhirSystems.reach
        ship.Mhor <- None
        ship.Skir <- None
        ship.Nesh <- None
        ship.Vrak <- None
        ship.TurnResponse <- cutterResponse
        ship.TurnRelease <- cutterRelease
        ship.DriftDamping <- cutterDrift
        ship.BrakeDamping <- cutterBrake
        ship.RollAgility <- 1.0
        ship.GunLeft <- select ShipHardpoints.playerGunLeft ShipHardpoints.daaMainLeft ShipHardpoints.raupeGunLeft ShipHardpoints.kharGunLeft ShipHardpoints.zhirGunLeft
        ship.GunRight <- select ShipHardpoints.playerGunRight ShipHardpoints.daaMainRight ShipHardpoints.raupeGunRight ShipHardpoints.kharGunRight ShipHardpoints.zhirGunRight
        ship.Radius <- select ShipHardpoints.playerRadius ShipHardpoints.daaRadius ShipHardpoints.raupeRadius ShipHardpoints.kharRadius ShipHardpoints.zhirRadius
        ship.ObbCenter <- select ShipHardpoints.playerObbCenter ShipHardpoints.daaObbCenter ShipHardpoints.raupeObbCenter ShipHardpoints.kharObbCenter ShipHardpoints.zhirObbCenter
        ship.ObbHalf <- select ShipHardpoints.playerObbHalf ShipHardpoints.daaObbHalf ShipHardpoints.raupeObbHalf ShipHardpoints.kharObbHalf ShipHardpoints.zhirObbHalf

    /// Nach `configureHull` aufrufen: die Fregatte Mhor-Ghalath mit Schlund, Augen und Brut.
    let configureMother (ship: Ship) =
        ship.Mhor <- Some (MhorSystems.create ship.LaserDamage)
        ship.GunLeft <- ShipHardpoints.mhorGunLeft
        ship.GunRight <- ShipHardpoints.mhorGunRight
        ship.Radius <- ShipHardpoints.mhorRadius
        ship.ObbCenter <- ShipHardpoints.mhorObbCenter
        ship.ObbHalf <- ShipHardpoints.mhorObbHalf

    /// Nach `configureHull` aufrufen: der Zehrer Skir-Uzath mit Stachel und Sehne.
    let configureStinger (ship: Ship) =
        ship.Skir <- Some (SkirSystems.create ())
        ship.GunLeft <- ShipHardpoints.skirGunLeft
        ship.GunRight <- ShipHardpoints.skirGunRight
        ship.Radius <- ShipHardpoints.skirRadius
        ship.ObbCenter <- ShipHardpoints.skirObbCenter
        ship.ObbHalf <- ShipHardpoints.skirObbHalf

    /// Nach `configureHull` aufrufen: die Netzwerferin Nesh-Arakath mit Dornen und Netzen.
    let configureWeaver (ship: Ship) =
        ship.Nesh <- Some (NeshSystems.create ())
        ship.GunLeft <- ShipHardpoints.neshGunLeft
        ship.GunRight <- ShipHardpoints.neshGunRight
        ship.Radius <- ShipHardpoints.neshRadius
        ship.ObbCenter <- ShipHardpoints.neshObbCenter
        ship.ObbHalf <- ShipHardpoints.neshObbHalf

    /// Nach `configureHull` aufrufen: die Raubwanze Vrak-Ghulath mit Speichel, Rüssel und Kapseln.
    let configureSucker (ship: Ship) =
        ship.Vrak <- Some (VrakSystems.create ())
        ship.GunLeft <- ShipHardpoints.vrakGunLeft
        ship.GunRight <- ShipHardpoints.vrakGunRight
        ship.Radius <- ShipHardpoints.vrakRadius
        ship.ObbCenter <- ShipHardpoints.vrakObbCenter
        ship.ObbHalf <- ShipHardpoints.vrakObbHalf

    /// Ohne Waffenkit spuckt die Vrak-Ghulath Speichel, statt Bolzen zu feuern.
    let drools (ship: Ship) = ship.Vrak.IsSome && ship.ShotEffect = ShipBreakup.Cause.Spit

    /// Im Sprung und am Rücken der Beute schweigen die Bordwaffen, wer am Rüssel hängt, feuert auch nicht.
    let muzzled (ship: Ship) =
        VrakSystems.numb ship.Juice ||
        (match ship.Vrak with
         | Some state -> VrakSystems.busy state
         | None -> false)

    /// Ohne Waffenkit schießt die Nesh-Arakath Dornen aus den Knien, statt Bolzen zu feuern.
    let bristles (ship: Ship) = ship.Nesh.IsSome && ship.ShotEffect = ShipBreakup.Cause.Thorn

    /// Ohne Waffenkit schießt der Skir-Uzath seinen Stachel, statt Bolzen zu feuern.
    let stings (ship: Ship) = ship.Skir.IsSome && ship.ShotEffect = ShipBreakup.Cause.Barb

    /// Driftdämpfung im Assistenzflug. An der Sehne lässt sie nach, damit der Rumpf schwingt.
    let drift (ship: Ship) =
        match ship.Skir with
        | Some state -> SkirSystems.loosen state ship.DriftDamping
        | None -> ship.DriftDamping

    /// Ohne Waffenkit brennt die Fregatte einen Strahl aus dem Schlund, statt Bolzen zu feuern.
    let lances (ship: Ship) = ship.Mhor.IsSome && ship.ShotEffect = ShipBreakup.Cause.Beam

    /// Ohne Waffenkit wirft der Zhir-Ikath Klingen, statt Bolzen zu feuern.
    let throwsBlades (ship: Ship) = ship.IsZhir && ship.ShotEffect = ShipBreakup.Cause.Sickle

    /// Geschossprofil für Vorhalt und Reichweite. Eine Klinge trifft im Hinflug nur bis zu ihrer Wende.
    let gunProfile (ship: Ship) =
        // Ein Strahl braucht keinen Vorhalt, seine Reichweite ist die des Schlunds.
        if lances ship then { CombatCore.standardLaser with Speed = 1e5; Life = MhorSystems.lanceRange / 1e5 }
        elif throwsBlades ship then { CombatCore.standardLaser with Life = ZhirSystems.reach }
        elif stings ship then { CombatCore.standardLaser with Life = SkirSystems.reach / (CombatCore.standardLaser.Speed * SkirSystems.barbSpeed) }
        elif bristles ship then { CombatCore.standardLaser with Life = NeshSystems.reach / (CombatCore.standardLaser.Speed * NeshSystems.thornSpeed) }
        elif drools ship then { CombatCore.standardLaser with Life = VrakSystems.reach / (CombatCore.standardLaser.Speed * VrakSystems.spitSpeed) }
        else CombatCore.standardLaser

    /// Torfreiraum großer Schiffe nach dem Querschnitt bemessen.
    let gateRadius (ship: Ship) =
        if ship.IsDaaFrigate || ship.IsRaupe || ship.IsKhar || ship.Mhor.IsSome then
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
        ship.LanceSalvos <- 0
        KharSystems.reset ship.Hide
        ZhirSystems.resetDart ship.Dart
        ship.Mhor |> Option.iter (fun state -> MhorSystems.reset state ship.LaserDamage)
        ship.Skir |> Option.iter SkirSystems.reset
        ship.Nesh |> Option.iter NeshSystems.reset
        NeshSystems.clearWeb ship.Web
        ship.Vrak |> Option.iter VrakSystems.reset
        VrakSystems.clearJuice ship.Juice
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
