namespace SpaceEngine

/// Die Strahlkanone teilt sich mit den Lasern das Ziel, aber nicht die Salvenzeit.
type BeamProfile =
    { ShieldDps: float
      HullDps: float
      FullRange: float
      Range: float
      ConeCos: float
      ChargeTime: float
      HeatPerSec: float
      CoolingPerSec: float
      LockoutTime: float
      /// Quergeschwindigkeit des Ziels in m/s, bei der der Strahl nur noch halb wirkt.
      /// Ein querendes Ziel verteilt die Energie. 0 schaltet die Regel ab.
      Dwell: float }

/// Flüchtiger Waffenzustand wie bei den Laserbolzen. Nach dem Laden erneut vorwarnen.
type BeamState =
    { Profile: BeamProfile
      mutable Trigger: bool
      mutable Charge: float
      mutable Heat: float
      mutable Lockout: float
      mutable Firing: bool
      mutable Axis: Vec3
      mutable Emitter: Vec3
      mutable Impact: Vec3
      mutable TickTime: float
      mutable Exposure: float }

[<RequireQualifiedAccess>]
module Beam =
    let aether =
        { ShieldDps = 26.0; HullDps = 12.0
          FullRange = 200.0; Range = 320.0; ConeCos = cos (6.0 * System.Math.PI / 180.0)
          ChargeTime = 0.8; HeatPerSec = 22.0; CoolingPerSec = 30.0; LockoutTime = 2.5; Dwell = 0.0 }

    /// Starr im Bug eines Jägers, der Kegel folgt der Nase. Die Stärke richtet
    /// sich nach der Laserleistung des Rumpfs: hoch gegen Schilde, gering gegen die Hülle.
    /// Ein Ziel, das mit 15 m/s quer zum Strahl zieht, bekommt nur noch die halbe Leistung ab.
    let fighter laser =
        { ShieldDps = laser * 9.0; HullDps = laser * 3.5
          FullRange = 200.0; Range = 400.0; ConeCos = cos (7.0 * System.Math.PI / 180.0)
          ChargeTime = 0.4; HeatPerSec = 25.0; CoolingPerSec = 30.0; LockoutTime = 0.6
          Dwell = 15.0 }

    let create profile =
        { Profile = profile; Trigger = false; Charge = 0.0; Heat = 0.0; Lockout = 0.0
          Firing = false; Axis = Vec3.zero; Emitter = Vec3.zero; Impact = Vec3.zero; TickTime = 0.0; Exposure = 0.0 }

    let private stop beam =
        beam.Firing <- false
        beam.Charge <- 0.0
        beam.TickTime <- 0.0
        beam.Exposure <- 0.0

    let reset beam =
        stop beam
        beam.Trigger <- false
        beam.Heat <- 0.0
        beam.Lockout <- 0.0

    let interrupt beam =
        stop beam
        beam.Lockout <- beam.Profile.LockoutTime

    let power profile distance =
        if distance > profile.Range then 0.0
        elif distance <= profile.FullRange then 1.0
        else 1.0 - 0.7 * (distance - profile.FullRange) / (profile.Range - profile.FullRange)

    /// Anteil der Leistung, der bei dieser Quergeschwindigkeit des Ziels auf einer Stelle bleibt.
    let dwell profile crossing =
        if profile.Dwell <= 0.0 then 1.0
        else
            let ratio = crossing / profile.Dwell
            1.0 / (1.0 + ratio * ratio)

    let inCone beam offset distance =
        beam.Lockout <= 0.0 && distance > 0.001 && distance <= beam.Profile.Range
        && Vec3.dot beam.Axis offset >= distance * beam.Profile.ConeCos

    /// Schildbruch mitten im Tick: nur die verbleibende Zeit trifft die Hülle.
    let damage profile shield exposure =
        let absorbed = min shield (profile.ShieldDps * exposure)
        absorbed + profile.HullDps * max 0.0 (exposure - absorbed / profile.ShieldDps)

    /// 120 Hz für Sichtlinie und Hitze, 5 Hz für Treffer, Sound und Kamerastoß.
    /// Rückgabe in effektiven Sekunden bei voller Leistung.
    let advance beam strength dt =
        let p = beam.Profile
        if strength <= 0.0 || beam.Lockout > 0.0 || beam.Charge < p.ChargeTime then
            beam.Heat <- max 0.0 (beam.Heat - dt * p.CoolingPerSec)
            if strength <= 0.0 || beam.Lockout > 0.0 then
                // Wer aus dem Kegel kommt, gewinnt auch bei einem abgebrochenen
                // Ladevorgang eine Feuerpause.
                if beam.Charge > 0.0 then beam.Lockout <- p.LockoutTime
                stop beam
                beam.Lockout <- if beam.Lockout <= dt + 1e-9 then 0.0 else beam.Lockout - dt
            else
                let charge = beam.Charge + dt
                beam.Charge <- if charge >= p.ChargeTime - 1e-9 then p.ChargeTime else charge
            0.0
        else
            let duration = min dt ((100.0 - beam.Heat) / p.HeatPerSec)
            beam.Firing <- true
            beam.Heat <- min 100.0 (beam.Heat + duration * p.HeatPerSec)
            beam.TickTime <- beam.TickTime + duration
            beam.Exposure <- beam.Exposure + strength * duration
            if beam.Heat >= 100.0 then
                let exposure = beam.Exposure
                interrupt beam
                exposure
            elif beam.TickTime >= 0.2 - 1e-9 then
                let exposure = beam.Exposure
                beam.TickTime <- 0.0
                beam.Exposure <- 0.0
                exposure
            else 0.0

[<RequireQualifiedAccess>]
module BeamVisuals =
    let push batch glowBatch lights cameraRotation time (beam: BeamState) (origin: Vec3) (hit: Vec3) scale =
        let style = CombatVfx.beamStyle
        let glow point size r g b =
            InstanceBatch.push glowBatch point cameraRotation (Vec3.one * size) r g b 1.0
        let charge = beam.Charge / beam.Profile.ChargeTime
        let pulse = 0.94 + 0.06 * sin (time * 43.0)
        let flare = style.Muzzle * scale * pulse * (0.25 + 0.75 * charge)
        glow origin flare (style.R * charge) (style.G * charge) (style.B * charge)
        glow origin (flare * 0.32) (2.1 * charge) charge (1.3 * charge)
        Lights.addPoint lights origin.X origin.Y origin.Z (10.0 * scale) 1.0 0.04 0.12 (2.4 * charge)
        if beam.Firing then
            let axis = hit - origin
            let rotation = Quat.lookRotation axis Vec3.up
            let length = Vec3.length axis
            let layer width r g b =
                let d = width * style.Thickness * pulse
                InstanceBatch.push batch origin rotation (Vec3(d,d,length)) r g b 1.0
            layer 2.4 0.20 0.004 0.025
            layer 1.0 style.R style.G style.B
            layer 0.42 style.CoreR style.CoreG style.CoreB
            glow hit (style.Halo * pulse) 2.2 0.14 0.35
            glow hit (style.Halo * 0.38) 2.0 1.6 1.3
            Lights.addPoint lights hit.X hit.Y hit.Z 5.0 1.0 0.12 0.18 (2.0 * pulse)
