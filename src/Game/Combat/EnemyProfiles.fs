namespace SpaceEngine

/// Rollen bleiben stabile Zahlen fuer Missionen, HUD und gespeicherte Statistiken.
type EnemyRole =
    | Drone = 0
    | Scout = 1
    | Gunship = 2
    | Bomber = 3
    | Commander = 4
    | Blocker = 5
    | Splinter = 6
    | Mule = 7
    | Clamp = 8

type EnemyProfile =
    { Name: string
      Color: string
      /// Rollenfarbe von Positionslicht und Triebwerkshöfen; das Modell trägt seine Farben selbst.
      Tint: Vec3
      CruiseSpeed: float
      BoostSpeed: float
      PitchRate: float
      YawRate: float
      RollRate: float
      Hull: float
      Shield: float
      FireInterval: float
      LaserDamage: float
      AetherBeam: BeamProfile option
      AttackRange: float
      PreferredRange: float
      BreakDistance: float
      AimError: float
      /// Vorwarnung, Feuerfenster und anschliessende Ruhe in Sekunden.
      ChargeTime: float
      BurstTime: float
      RestTime: float
      FlankOffset: float }

[<RequireQualifiedAccess>]
module EnemyProfiles =
    let private drone =
        { Name = "Drohne"
          Color = "#ffb75a"
          Tint = Vec3(1.2, 0.72, 0.3)
          CruiseSpeed = 26.0
          BoostSpeed = 0.0
          PitchRate = 0.65
          YawRate = 0.45
          RollRate = 0.8
          Hull = 28.0
          Shield = 0.0
          FireInterval = 0.7
          LaserDamage = 4.0
          AetherBeam = None
          AttackRange = 205.0
          PreferredRange = 115.0
          BreakDistance = 35.0
          AimError = 0.010
          ChargeTime = 0.65
          BurstTime = 0.35
          RestTime = 2.4
          FlankOffset = 0.0 }

    let private scout =
        { drone with
            Name = "Späher"
            Color = "#60e3ed"
            Tint = Vec3(0.35, 1.15, 1.3)
            CruiseSpeed = 42.0
            BoostSpeed = 14.0
            PitchRate = 1.05
            YawRate = 0.7
            RollRate = 1.6
            // Werte bleiben: gespeicherte Gegner duerfen nie ueber dem Profil liegen (GameSave.valid).
            Hull = 38.0
            Shield = 12.0
            FireInterval = 0.4
            LaserDamage = 5.0
            AttackRange = 245.0
            PreferredRange = 145.0
            BreakDistance = 50.0
            AimError = 0.008
            ChargeTime = 0.4
            BurstTime = 0.7
            RestTime = 2.1
            FlankOffset = 150.0 }

    let private gunship =
        { drone with
            Name = "Kanonenboot"
            AetherBeam = Some Beam.aether
            Color = "#ff798e"
            Tint = Vec3(1.3, 0.35, 0.5)
            CruiseSpeed = 23.0
            PitchRate = 0.56
            YawRate = 0.4
            RollRate = 0.65
            Hull = 110.0
            Shield = 40.0
            FireInterval = 0.28
            LaserDamage = 6.0
            AttackRange = 345.0
            PreferredRange = 245.0
            BreakDistance = 65.0
            AimError = 0.006
            ChargeTime = 1.05
            BurstTime = 0.85
            RestTime = 2.8 }

    let private bomber =
        { gunship with
            Name = "Bomber"
            Color = "#d895ff"
            Tint = Vec3(0.95, 0.42, 1.35)
            CruiseSpeed = 19.0
            // Nachbrenner nur im Anlauf
            BoostSpeed = 16.0
            PitchRate = 0.45
            YawRate = 0.32
            RollRate = 0.5
            Hull = 150.0
            Shield = 40.0
            // Dichte, schwere Salve auf einen eingefrorenen Punkt: trifft nur, wer den Kurs haelt.
            FireInterval = 0.2
            LaserDamage = 10.0
            AttackRange = 390.0
            PreferredRange = 285.0
            BreakDistance = 80.0
            AimError = 0.022
            ChargeTime = 1.6
            BurstTime = 0.6
            RestTime = 3.8 }

    let private commander =
        { gunship with
            Name = "Kommandoschiff"
            Color = "#ffe17c"
            Tint = Vec3(1.4, 1.0, 0.35)
            CruiseSpeed = 17.0
            PitchRate = 0.4
            YawRate = 0.3
            RollRate = 0.45
            // Die Korvette bietet von vorn 1,4-mal so viel Trefferfläche wie das alte Kommandoschiff.
            // Ihr Schild lädt bei jedem Phasenwechsel neu (AI.think), damit alle drei Phasen stattfinden.
            Hull = 400.0
            Shield = 160.0
            FireInterval = 0.24
            LaserDamage = 7.0
            AttackRange = 365.0
            PreferredRange = 260.0
            BreakDistance = 85.0
            AimError = 0.006
            ChargeTime = 1.3
            BurstTime = 1.0
            RestTime = 3.2 }

    let private blocker =
        { scout with
            Name = "Sperrjäger"
            Color = "#d6ed83"
            Tint = Vec3(1.03, 1.18, 0.32)
            CruiseSpeed = 32.0
            BoostSpeed = 12.0
            PitchRate = 0.90
            YawRate = 0.73
            RollRate = 1.2
            Hull = 74.0
            Shield = 25.0
            FireInterval = 0.6
            LaserDamage = 6.0
            AttackRange = 165.0
            PreferredRange = 98.0
            BreakDistance = 32.0
            AimError = 0.009
            ChargeTime = 1.1
            BurstTime = 0.37
            RestTime = 2.8
            FlankOffset = 0.0 }

    // Zivile Antriebe, aufgeschraubte Waffen, lange ungenaue Feuerstöße. Nur der Schlepper hat noch einen Schild.
    let private splinter =
        { scout with
            Name = "Marauder · Splitter"
            Color = "#ff9464"
            Tint = Vec3(1.42, 0.47, 0.16)
            Hull = 31.0
            Shield = 0.0
            CruiseSpeed = 46.0
            BoostSpeed = 12.0
            AttackRange = 224.0
            PreferredRange = 112.0
            BreakDistance = 48.0
            FireInterval = 0.25
            LaserDamage = 3.5
            ChargeTime = 0.52
            BurstTime = 1.0
            RestTime = 2.5
            AimError = 0.012 }

    let private mule =
        { drone with
            Name = "Marauder · Maultier"
            Color = "#f4cd76"
            Tint = Vec3(1.20, 0.90, 0.45)
            Hull = 64.0
            CruiseSpeed = 31.0
            BoostSpeed = 5.0
            AttackRange = 262.0
            PreferredRange = 156.0
            BreakDistance = 54.0
            FireInterval = 0.48
            LaserDamage = 5.0
            ChargeTime = 0.85
            BurstTime = 1.25
            RestTime = 2.75
            AimError = 0.013 }

    let private clamp =
        { gunship with
            Name = "Marauder · Klammer"
            Color = "#ef94ad"
            Tint = Vec3(1.29, 0.47, 0.62)
            AetherBeam = None
            Hull = 87.0
            Shield = 16.0
            CruiseSpeed = 22.0
            AttackRange = 305.0
            PreferredRange = 205.0
            FireInterval = 0.42
            LaserDamage = 8.0
            ChargeTime = 1.28
            BurstTime = 1.15
            RestTime = 3.25
            AimError = 0.009 }

    /// Schaden eines Batteriebolzens der Korvette relativ zu ihren Buggeschuetzen.
    [<Literal>]
    let BatteryDamage = 1.0

    /// Halbe Breite des Batteriefaechers um den eingefrorenen Zielpunkt (m).
    [<Literal>]
    let BatterySpread = 1.4

    /// Dauer des Schildstosses beim Phasenwechsel der Korvette (s).
    [<Literal>]
    let PhaseShield = 3.0

    /// Wunschabstand und Anteil der Feuerpause der Korvette in ihrer letzten Phase.
    [<Literal>]
    let EnragedRange = 170.0

    [<Literal>]
    let EnragedRest = 0.45

    /// Schaden der AETHER-Laser relativ zum Profil. Seit die Schiffe erst laden, wenn ihre Nase
    /// rechtzeitig ins Ziel kommt, fallen weit mehr Salven. Der Faktor hält die Missionen so schwer wie zuvor.
    [<Literal>]
    let AetherPower = 0.8

    /// Mindestabstand, den ein Bomber nach dem Abdrehen fuer den naechsten Anlauf sucht.
    [<Literal>]
    let BomberRunUp = 200.0

    /// Unterhalb dieses Abstands greift ein Spaeher auch frontal an (der Spieler hat ihn im Blick).
    [<Literal>]
    let FlankCommit = 130.0

    /// So lange sucht ein Spaeher je Anflug die Flanke, bevor er frontal angreift (s).
    [<Literal>]
    let FlankPatience = 4.5

    /// So weit setzt sich ein Spaeher ab, bevor er zum naechsten Anflug eindreht.
    [<Literal>]
    let ScoutBreakAway = 140.0

    /// Spaeher greifen an, sobald sie so weit seitlich der Spielernase stehen (cos des Winkels).
    [<Literal>]
    let FlankBearing = 0.45

    let profile (role: EnemyRole) : EnemyProfile =
        match role with
        | EnemyRole.Scout -> scout
        | EnemyRole.Gunship -> gunship
        | EnemyRole.Bomber -> bomber
        | EnemyRole.Commander -> commander
        | EnemyRole.Blocker -> blocker
        | EnemyRole.Splinter -> splinter
        | EnemyRole.Mule -> mule
        | EnemyRole.Clamp -> clamp
        | _ -> drone

    let isMarauder role =
        role = EnemyRole.Splinter || role = EnemyRole.Mule || role = EnemyRole.Clamp

    let hull role =
        match role with
        | EnemyRole.Splinter -> MarauderMeshes.splinterHull
        | EnemyRole.Mule -> MarauderMeshes.muleHull
        | EnemyRole.Clamp -> MarauderMeshes.clampHull
        | _ -> EnemyMeshes.hull (int role)

    /// Trefferhilfe: der flache Spaeher bietet von vorn nur 4,8 m² (altes Modell 10,8 m²) und war
    /// damit kaum zu treffen. Die Kollisionsbox reicht deshalb etwas ueber den Rumpf hinaus.
    let hitPadding (role: EnemyRole) : Vec3 =
        if role = EnemyRole.Scout then Vec3(0.3, 0.45, 0.0) else Vec3.zero

    // Kampflogik und Spielstand verwenden weiterhin die Rollen. Am Rumpf hängen
    // die tatsächlichen Abmessungen, Mündungen, Triebwerke und Lichter der Nox-Jäger.
    type Corsair = { Class: Traffic.ShipClass; Name: string; Hull: EnemyHull }

    let private corsair kind name center half gun muzzle =
        let model = Traffic.models.[int kind]
        { Class = kind; Name = name
          Hull = EnemyMeshes.frame center half gun [||] muzzle model.Drives model.Lamps.[0] model.Lamps }

    let private moskito = corsair Traffic.ShipClass.Moskito "Moskito" (Vec3(0.,0.60,-0.20)) (Vec3(3.66,1.10,4.51)) (Vec3(0.52,-0.22,-4.21)) 0.8
    let private wespe = corsair Traffic.ShipClass.Wespe "Wespe" (Vec3(0.,0.78,-0.20)) (Vec3(4.68,1.61,6.01)) (Vec3(0.92,-0.22,-5.86)) 1.2
    let private hornisse = corsair Traffic.ShipClass.Hornisse "Hornisse" (Vec3(0.,0.84,-0.30)) (Vec3(6.09,1.77,6.51)) (Vec3(2.15,-0.34,-5.11)) 1.5
    let private zikade = corsair Traffic.ShipClass.Zikade "Zikade" (Vec3(0.,0.83,-0.10)) (Vec3(4.38,1.67,5.51)) (Vec3(0.82,-0.26,-5.26)) 1.0

    let pirateShip = function
        | EnemyRole.Scout -> moskito
        | EnemyRole.Gunship -> wespe
        | EnemyRole.Bomber -> hornisse
        | EnemyRole.Blocker -> zikade
        | _ -> invalidArg "role" "Keine Nox-Jägerrolle"

    /// Vor Ship.reset aufrufen. Wiederverwendung eines Slots skaliert nie kumulativ.
    let configureEncounter (ship: Ship) (role: EnemyRole) (level: int) aether intercepted =
        let p = profile role
        ship.Beam <- if aether then Option.map Beam.create p.AetherBeam else None
        let progression = float (max 0 (min 12 (level - 1)))
        let healthScale = 1.0 + progression * 0.04
        ship.CruiseSpeed <- p.CruiseSpeed
        ship.BoostSpeed <- p.BoostSpeed
        ship.MaxPitchRate <- p.PitchRate
        ship.MaxYawRate <- p.YawRate
        ship.MaxRollRate <- p.RollRate
        ship.MaxHull <- p.Hull * healthScale
        ship.MaxShield <- p.Shield * healthScale
        ship.FireInterval <- p.FireInterval
        ship.LaserDamage <- p.LaserDamage * (1.0 + progression * 0.015) * (if aether && not (isMarauder role) then AetherPower else 1.0)
        // Kollisionsform und Rohre stammen aus dem Rollenmodell (EnemyMeshes, in Metern),
        // damit Mesh, OBB und Waffen deckungsgleich bleiben.
        let hull = if intercepted then (pirateShip role).Hull else hull role
        let scale = ShipHardpoints.interceptorScale
        let half = hull.ObbHalf + hitPadding role
        ship.Radius <- (Vec3.length hull.ObbCenter + Vec3.length half) * scale
        ship.ObbCenter <- hull.ObbCenter * scale
        ship.ObbHalf <- half * scale
        ship.GunLeft <- hull.GunLeft * scale
        ship.GunRight <- hull.GunRight * scale
        // Für die Raubwanze: welches Schiff leer zurückbleibt und ob ein Mensch darin sitzt.
        ship.Juice.Skin <- if intercepted then VrakSystems.NoxSkin + int (pirateShip role).Class else int role
        ship.Juice.Crewed <- intercepted || role <> EnemyRole.Drone

    let configureForFaction ship role level aether = configureEncounter ship role level aether false

    /// Übungsziele und Piraten haben nur die konventionelle Bewaffnung des Rumpfs.
    let configure ship role level = configureForFaction ship role level false
