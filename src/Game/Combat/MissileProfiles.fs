namespace SpaceEngine

/// Länge, Breite und Lichtfarbe können unabhängig von der Flugphysik variieren.
type MissileAppearance =
    { Scale: Vec3
      Tint: Vec3
      Exhaust: Vec3
      FlameLength: float
      TrailSeconds: float
      TrailWidth: float }

/// Ein Typ beschreibt ein Geschoss. Magazin, Nachlader und Salven sind Eigenschaften
/// des Werfers. Ein abgefeuertes Geschoss behält sein Profil bis zum Flugende.
type MissileProfile =
    { Id: string
      Name: string
      Range: float
      LockSeconds: float
      LockCos: float
      Cooldown: float
      LaunchSpeed: float
      Inherit: float
      LaunchDelay: float
      Acceleration: float
      Speed: float
      /// Maximale Richtungsänderung in Radiant pro Sekunde.
      TurnRate: float
      Lifetime: float
      Damage: float
      Effect: ShipBreakup.Cause
      FuseRadius: float
      Appearance: MissileAppearance }

[<RequireQualifiedAccess>]
module MissileProfiles =
    let interceptor =
        { Id = "interceptor"; Name = "Abfangrakete"
          Range = 440.0; LockSeconds = 1.0; LockCos = 0.978; Cooldown = 0.45
          LaunchSpeed = 88.0; Inherit = 0.35; LaunchDelay = 0.065
          Acceleration = 470.0; Speed = 185.0; TurnRate = 3.8; Lifetime = 4.5
          Damage = 38.0; FuseRadius = 1.8; Effect = ShipBreakup.Cause.Warhead
          Appearance =
            { Scale = Vec3.one; Tint = Vec3(0.82,1.05,1.18); Exhaust = Vec3(0.12,0.68,1.0)
              FlameLength = 2.45; TrailSeconds = 0.56; TrailWidth = 0.34 } }

    let enhanced =
        { interceptor with
            Id = "interceptor-mk2"; Name = "Abfangrakete Mk II"; Damage = 52.0
            Effect = ShipBreakup.Cause.Enhanced
            Appearance =
                { interceptor.Appearance with
                    Scale = Vec3(1.1,1.1,1.08); Exhaust = Vec3(0.33,0.43,1.0)
                    FlameLength = 2.9; TrailWidth = 0.4 } }

    let torpedo =
        { interceptor with
            Id = "heavy-torpedo"; Name = "Schwerer Torpedo"; Effect = ShipBreakup.Cause.Torpedo
            Range = 520.0; LockSeconds = 2.0; Cooldown = 18.0; LaunchSpeed = 68.0
            Speed = 145.0; Acceleration = 220.0; TurnRate = 1.05; Damage = 108.0
            Lifetime = 6.0; FuseRadius = 2.2
            Appearance =
                { interceptor.Appearance with
                    Scale = Vec3(1.7,1.7,1.55); Tint = Vec3(1.0,0.82,0.63)
                    Exhaust = Vec3(1.55,0.51,0.10); FlameLength = 4.2; TrailWidth = 0.58 } }

    /// Bio-Torpedo des Khar-Vulkath: schwerer und träger als die Abfangrakete, dafür mit breitem Zünder.
    let spore =
        { interceptor with
            Id = "spore"; Name = "Sporentorpedo"; Effect = ShipBreakup.Cause.Spore
            Range = 480.0; LockSeconds = 1.3; Cooldown = 0.6; LaunchSpeed = 70.0
            Speed = 165.0; Acceleration = 280.0; TurnRate = 3.0; Damage = 56.0
            Lifetime = 5.2; FuseRadius = 2.6
            Appearance =
                { Scale = Vec3(1.3,1.3,1.08); Tint = Vec3(0.46,0.32,0.62)
                  Exhaust = Vec3(0.86,0.25,1.30); FlameLength = 2.7
                  TrailSeconds = 0.74; TrailWidth = 0.52 } }

    let scout =
        { interceptor with
            Id = "scout"; Name = "Späherrakete"; Damage = 28.0
            Effect = ShipBreakup.Cause.Scout
            LockSeconds = 1.55; LockCos = 0.88; Cooldown = 16.0
            LaunchSpeed = 85.0
            Appearance =
                { interceptor.Appearance with
                    Scale = Vec3(0.95,0.95,0.9); Tint = Vec3(1.35,0.72,0.48)
                    Exhaust = Vec3(1.0,0.22,0.045); FlameLength = 2.2; TrailSeconds = 0.60 } }
