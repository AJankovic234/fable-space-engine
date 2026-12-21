namespace SpaceEngine

/// Sicht- und hörbare Hinweise auf die wichtigsten Gegnerzustände. Sie ergänzen die
/// Textzeile im Zielfeld, damit sich ein Gefecht auch ohne Blick auf das HUD lesen lässt.
/// Gleiche Zustände sehen in Kampagne und Jägertraining gleich aus.
///
/// | Zustand                      | Hinweis                                    |
/// |------------------------------|--------------------------------------------|
/// | Lädt auf, Feuersalve         | Mündungsglühen an beiden Kanonen           |
/// | Rückzug                      | lange, helle Nachbrennerspur               |
/// | Bricht aus, schafft Abstand  | flackernde Triebwerksstöße                 |
/// | Weicht aus                   | Steuerdüsenstöße quer zur Ausweichrichtung |
/// | Schild lädt nach             | blauer Schimmer auf dem Schildkörper       |
/// | Im Heck des Spielers         | Warnton beim Ansetzen                      |
///
/// Die Effekte nutzen keinen Weltzufall. Simulation und Seitentausch bleiben unverändert.
module CombatCues =
    /// Abstand zwischen zwei Effektstößen je Schiff.
    [<Literal>]
    let Interval = 0.04

    /// Frühestens nach dieser Zeit warnt ein neuer Verfolger erneut.
    [<Literal>]
    let TailCooldown = 6.0

    type State =
        { NextFx: float[]
          Tailing: bool[]
          mutable TailCueAt: float
          /// Ein Gegner hat sich seit dem letzten Abruf an dein Heck gesetzt.
          mutable Tailed: bool }

    let create count =
        { NextFx = Array.zeroCreate count; Tailing = Array.zeroCreate count
          TailCueAt = -infinity; Tailed = false }

    let reset s =
        Array.fill s.NextFx 0 s.NextFx.Length 0.0
        Array.fill s.Tailing 0 s.Tailing.Length false
        s.TailCueAt <- -infinity
        s.Tailed <- false

    /// Gibt den Warnton genau einmal frei.
    let takeTail s =
        let tailed = s.Tailed
        s.Tailed <- false
        tailed

    // Reproduzierbares Flackern aus Zeit und Schiffsnummer statt aus world.Rng.
    let private wave (time: float) (index: int) (rate: float) = sin (time * rate + float index * 2.17)

    let private emit (world: World) (ship: Ship) kind (local: Vec3) (velocity: Vec3) life size r g b =
        let p = ship.Position + Quat.rotateVec3 ship.Rotation local
        let v = ship.Velocity + Quat.rotateVec3 ship.Rotation velocity
        ParticlePool.spawn world.Particles kind p.X p.Y p.Z v.X v.Y v.Z life size r g b

    let private nozzle (ship: Ship) = ship.ObbCenter + Vec3(0.0, 0.0, ship.ObbHalf.Z * 0.95)

    /// Glühen an den Kanonen. Beim Aufladen wächst es mit der Ladung, eine Salve ist am hellsten.
    let muzzle (world: World) (ship: Ship) (charge: float) burst =
        let strength = if burst then 1.0 else 0.35 + 0.65 * charge
        let size = ship.Radius * (0.10 + 0.10 * strength)
        for gun in [| ship.GunLeft; ship.GunRight |] do
            let front = gun + Vec3(0.0, 0.0, -0.6)
            emit world ship ParticleKind.Glow front Vec3.zero 0.08 size (1.9 * strength) (0.55 * strength) (0.18 * strength)

    /// Rückzug: Nachbrenner auf Dauerlast, eine lange helle Spur hinter dem Heck.
    let withdrawal (world: World) (ship: Ship) =
        let back = nozzle ship
        emit world ship ParticleKind.Streak back (Vec3(0.0, 0.0, 70.0)) 0.45 (ship.Radius * 0.16) 1.1 1.35 1.8
        emit world ship ParticleKind.Smoke back (Vec3(0.0, 0.0, 18.0)) 0.9 (ship.Radius * 0.32) 0.20 0.22 0.26

    /// Ausbrechen: kurze, unregelmäßige Triebwerksstöße.
    let breakaway (world: World) (ship: Ship) index =
        let pulse = wave world.Time index 31.0
        if pulse > -0.2 then
            let strength = 0.6 + 0.4 * pulse
            emit world ship ParticleKind.Glow (nozzle ship) (Vec3(0.0, 0.0, 10.0)) 0.10 (ship.Radius * 0.30 * strength)
                (1.6 * strength) (0.95 * strength) (0.45 * strength)

    /// Ausweichen: Steuerdüsen feuern quer zur Drehung.
    let jink (world: World) (ship: Ship) index =
        let yaw = ship.YawRate / max 0.01 ship.MaxYawRate
        let pitch = ship.PitchRate / max 0.01 ship.MaxPitchRate
        let raw = Vec3(yaw, -pitch, 0.0)
        let side = if Vec3.lengthSq raw > 0.01 then Vec3.normalize raw else Vec3((if wave world.Time index 5.0 >= 0.0 then 1.0 else -1.0), 0.0, 0.0)
        let reach = ship.ObbHalf.X
        emit world ship ParticleKind.Streak (side * (-reach)) (side * (-26.0)) 0.12 (ship.Radius * 0.05) 0.85 1.3 1.75

    /// Schild lädt nach: wandernde Lichtpunkte auf dem Schildkörper. Mit Vorrang auf den Schilden heller.
    let shimmer (world: World) (ship: Ship) index boosted =
        let half = ship.ObbHalf * 1.15
        let level = if boosted then 1.0 else 0.7
        // Drei Punkte auf versetzten Bahnen, damit der Schimmer auch auf Distanz auffällt.
        for k in 0 .. 2 do
            let a = world.Time * 3.1 + float index * 1.3 + float k * 2.09
            let b = world.Time * 1.7 + float index * 0.7 + float k * 1.4
            let dir = Vec3(cos a * cos b, sin b, sin a * cos b)
            let point = ship.ObbCenter + Vec3(dir.X * half.X, dir.Y * half.Y, dir.Z * half.Z)
            emit world ship ParticleKind.Glow point Vec3.zero 0.22 (ship.Radius * 0.12) (0.3 * level) (1.1 * level) (2.2 * level)

    let private recharging (ship: Ship) = ship.ShieldDelay <= 0.0 && ship.Shield < ship.MaxShield - 1e-6

    /// Nach dem Physikschritt aufrufen. hidden markiert Gegner in Deckung, deren Effekte entfallen.
    let update s (world: World) (brains: AiBrain[]) (hidden: bool[]) =
        let time = world.Time
        for i in 0 .. min world.Enemies.Length brains.Length - 1 do
            let ship, brain = world.Enemies.[i], brains.[i]
            let visible = ship.Alive && not (i < hidden.Length && hidden.[i])
            let tailing =
                ship.Alive && world.Player.Alive && brain.Maneuver = AiManeuver.Tail &&
                obj.ReferenceEquals(AI.opponent world i, world.Player)
            if i < s.Tailing.Length then
                if tailing && not s.Tailing.[i] && time - s.TailCueAt >= TailCooldown then
                    s.Tailed <- true
                    s.TailCueAt <- time
                s.Tailing.[i] <- tailing
            if visible && i < s.NextFx.Length && time >= s.NextFx.[i] then
                s.NextFx.[i] <- time + Interval
                let m = brain.Maneuver
                if brain.FiringBurst || brain.WeaponCharge > 0.0 then muzzle world ship brain.WeaponCharge brain.FiringBurst
                if m = AiManeuver.Withdrawal then withdrawal world ship
                elif m = AiManeuver.Breakaway || m = AiManeuver.Extend then breakaway world ship i
                elif m = AiManeuver.Jink then jink world ship i
                if recharging ship then
                    shimmer world ship i (ship.Systems.Power = CombatCore.Priority.Shields)
