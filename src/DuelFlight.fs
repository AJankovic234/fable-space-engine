namespace SpaceEngine

/// Gemeinsamer Kurvenflug für Jägertraining und Prolog.
module DuelFlight =

    [<Literal>]
    let Optimum = 0.33

    [<Literal>]
    let WraithCruise = 120.0
    [<Literal>]
    let WraithBoost = 245.0

    // Die Pfeiltasten sind im Hauptspiel zusätzlich mit Schub belegt.
    let private held (input: InputState) key = if input.HeldCodes.Contains key then 1.0 else 0.0
    let throttleAxis input = held input "KeyR" - held input "KeyF"
    let strafeAxes input =
        struct (held input "ArrowRight" - held input "ArrowLeft", held input "ArrowUp" - held input "ArrowDown")

    /// Sekunden für eine volle Nachbrennerreserve. Die Wraith verbraucht wie im Prolog 28 %/s.
    let burnSeconds hull =
        match hull with
        | -1 -> 1.0 / 0.28
        | 2 -> 4.0
        | _ -> 6.0

    let configure (ship: Ship) (hull: int) =
        // Die Wraith fliegt im Vergleichsprofil wie der serienmäßige Sperber.
        let fleet = ShipCatalog.create ()
        fleet.Active <- if hull = -1 then 2 else hull
        Mission.applyLoadout ship [| 0; 0; 0 |] (PilotSkills.create ()) fleet
        ship.MaxHull <- ShipCatalog.hullStrength 0
        ship.MaxShield <- ShipCatalog.shieldCapacity 0
        if hull = -1 then
            ship.CruiseSpeed <- WraithCruise
            ship.BoostSpeed <- WraithBoost - WraithCruise
            ship.MaxHull <- 140.0
            ship.MaxShield <- 120.0
            // Waffenpylone und Außenmaße von StealthWingMeshes.wraith, inkl. Leitwerken.
            ship.GunLeft <- Vec3(-3.15, -0.34, 0.12)
            ship.GunRight <- Vec3(3.15, -0.34, 0.12)
            ship.ObbCenter <- Vec3(0.0, 0.91, 0.0)
            ship.ObbHalf <- Vec3(6.90, 1.84, 8.0)
            ship.Radius <- Vec3.length (ship.ObbCenter + ship.ObbHalf)
        ship.Hull <- ship.MaxHull
        ship.Shield <- ship.MaxShield

    // Weicher Übergang von der engen Kurve zum schnellen Anflug. Bei vollem
    // Nachbrenner entfällt der zusätzliche Drehschub auch im optimalen Bereich.
    let turnFactor hull throttle boost =
        let offset = (throttle - Optimum) / 0.28
        let agility = if hull = -1 then 1.25 else 1.0
        agility * (0.78 + 0.52 * (1.0 - boost) * exp (-offset * offset))

    let private strafeSpeed hull =
        match hull with
        | -1 -> 48.0
        | 2 -> 28.0
        | _ -> 16.0

    let wraithSpeed throttle boost =
        let cruise = throttle * WraithCruise
        cruise + (WraithBoost - cruise) * boost

    // Im freien Drift bleibt der Weltvektor auch bei einer Kehrtwende erhalten.
    // Diagonale Eingaben teilen sich die Düsenleistung.
    let maneuver hull rotation velocity speed limit drag coast strafeX strafeY dt =
        let assisted =
            if coast then velocity
            else Flight.assistedVelocity velocity (Quat.forward rotation) speed drag dt
        if strafeX = 0.0 && strafeY = 0.0 then assisted
        else
            let local = Vec3(strafeX, strafeY, 0.0)
            let scale = strafeSpeed hull / max 1.0 (Vec3.length local)
            let impulse = if coast then drag * dt else Flight.responseBlend drag dt
            let result = Vec3.mulAdd assisted (Quat.rotateVec3 rotation local) (scale * impulse)
            if Vec3.lengthSq result > limit * limit then Vec3.normalize result * limit else result

    let step (ship: Ship) hull experimental drift strafeX strafeY dt =
        if not experimental && hull <> -1 then
            Flight.step ship dt
        else
            let c = ship.Controls
            let turn = if experimental then turnFactor hull c.Throttle ship.Boost else 1.0
            Flight.beginStep ship (ship.MaxPitchRate * turn) (ship.MaxYawRate * turn) dt

            let coast = experimental && drift && not c.Brake && not c.Boost
            let drag = if c.Brake then ship.BrakeDamping * ship.BrakeAssist else ship.DriftDamping
            let speed =
                if hull = -1 then wraithSpeed c.Throttle ship.Boost
                else c.Throttle * ship.CruiseSpeed + ship.BoostSpeed * ship.Boost
            let struct (x, y) = if experimental && not c.Brake then struct (strafeX, strafeY) else struct (0.0, 0.0)
            ship.Velocity <- maneuver hull ship.Rotation ship.Velocity speed (ship.CruiseSpeed + ship.BoostSpeed) drag coast x y dt
            ship.Position <- Vec3.mulAdd ship.Position ship.Velocity dt
