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
      FuseRadius: float
      Appearance: MissileAppearance }

[<RequireQualifiedAccess>]
module MissileProfiles =
    let interceptor =
        { Id = "interceptor"; Name = "Abfangrakete"
          Range = 440.0; LockSeconds = 1.0; LockCos = 0.978; Cooldown = 0.45
          LaunchSpeed = 88.0; Inherit = 0.35; LaunchDelay = 0.065
          Acceleration = 470.0; Speed = 185.0; TurnRate = 3.8; Lifetime = 4.5
          Damage = 38.0; FuseRadius = 1.8
          Appearance =
            { Scale = Vec3.one; Tint = Vec3(0.82,1.05,1.18); Exhaust = Vec3(0.12,0.68,1.0)
              FlameLength = 2.45; TrailSeconds = 0.47; TrailWidth = 0.34 } }

    let enhanced =
        { interceptor with
            Id = "interceptor-mk2"; Name = "Abfangrakete Mk II"; Damage = 52.0
            Appearance =
                { interceptor.Appearance with
                    Scale = Vec3(1.1,1.1,1.08); Exhaust = Vec3(0.33,0.43,1.0)
                    FlameLength = 2.9; TrailWidth = 0.4 } }

    let scout =
        { interceptor with
            Id = "scout"; Name = "Späherrakete"; Damage = 28.0
            LockSeconds = 1.55; LockCos = 0.88; Cooldown = 16.0
            LaunchSpeed = 85.0
            Appearance =
                { interceptor.Appearance with
                    Scale = Vec3(0.95,0.95,0.9); Tint = Vec3(1.35,0.72,0.48)
                    Exhaust = Vec3(1.0,0.22,0.045); FlameLength = 2.2; TrailSeconds = 0.52 } }
