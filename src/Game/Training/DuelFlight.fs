namespace SpaceEngine

/// Gemeinsamer Kurvenflug für Jägertraining und Prolog.
module DuelFlight =

    [<Literal>]
    let Optimum = 0.33

    [<Literal>]
    let WraithHull = -1

    /// Die Wraith übernimmt die Grundausrüstung des Sperbers. Ihre Kennung
    /// gehört nur den Simulatoren und ist kein Index im Schiffskatalog.
    let catalogHull hull = if hull = WraithHull then 2 else hull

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
        | ShipCatalog.Khar -> 7.0
        | ShipCatalog.Zhir -> 4.5
        | ShipCatalog.Mhor -> 8.0
        | ShipCatalog.Skir -> 5.0
        | ShipCatalog.Nesh -> 5.5
        | ShipCatalog.Vrak -> 6.0
        | _ -> 6.0

    let configureLoadout (ship: Ship) hull kit pilot =
        let fleet = ShipCatalog.create ()
        fleet.Active <- catalogHull hull
        fleet.Kit <- kit
        Mission.applyLoadout ship [| 0; 0; 0 |] pilot fleet
        if hull = WraithHull then
            ship.CruiseSpeed <- WraithCruise
            ship.BoostSpeed <- WraithBoost - WraithCruise
            ship.MaxHull <- 140.0
            ship.MaxShield <- WraithShield.capacity
            ship.ShieldRate <- Combat.ShieldRegenRate
            // Waffenpylone und Außenmaße von StealthWingMeshes.wraith, inkl. Leitwerken.
            ship.GunLeft <- ShipHardpoints.wraithGunLeft
            ship.GunRight <- ShipHardpoints.wraithGunRight
            ship.ObbCenter <- Vec3(0.0, 0.91, 0.0)
            ship.ObbHalf <- Vec3(6.90, 1.84, 8.0)
            ship.Radius <- Vec3.length (ship.ObbCenter + ship.ObbHalf)
        ship.Hull <- ship.MaxHull
        ship.Shield <- ship.MaxShield

    let configure ship hull = configureLoadout ship hull 0 (PilotSkills.create ())

    // Weicher Übergang von der engen Kurve zum schnellen Anflug. Bei vollem
    // Nachbrenner entfällt der zusätzliche Drehschub auch im optimalen Bereich.
    let turnFactor hull throttle boost =
        let offset = (throttle - Optimum) / 0.28
        let agility = if hull = -1 then 1.25 elif hull = ShipCatalog.Khar then 1.1 elif hull = ShipCatalog.Zhir then 1.2 elif hull = ShipCatalog.Mhor then 0.9 elif hull = ShipCatalog.Skir then 1.15 elif hull = ShipCatalog.Nesh then 1.05 elif hull = ShipCatalog.Vrak then 1.05 else 1.0
        agility * (0.78 + 0.52 * (1.0 - boost) * exp (-offset * offset))

    let private strafeSpeed hull =
        match hull with
        | -1 -> 48.0
        | 2 -> 28.0
        // Der Vektorantrieb schiebt den Khar-Vulkath fast so schnell zur Seite wie die Wraith.
        | ShipCatalog.Khar -> 42.0
        | ShipCatalog.Zhir -> 46.0
        | ShipCatalog.Mhor -> 22.0
        | ShipCatalog.Skir -> 38.0
        | ShipCatalog.Nesh -> 40.0
        | ShipCatalog.Vrak -> 40.0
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
            // Mit gedrückter Seitentaste springt der Zhir-Ikath dorthin, sonst in Steuerrichtung.
            if ship.IsZhir then ship.Dart.Aside <- if experimental then Vec3(strafeX, strafeY, 0.0) else Vec3.zero
            Flight.beginStep ship (ship.MaxPitchRate * turn) (ship.MaxYawRate * turn) dt

            let coast = experimental && drift && not c.Brake && not c.Boost
            let drag = if c.Brake then ship.BrakeDamping * ship.BrakeAssist else Ship.drift ship
            let speed =
                if hull = -1 then wraithSpeed c.Throttle ship.Boost
                else c.Throttle * ship.CruiseSpeed + ship.BoostSpeed * ship.Boost
            let struct (x, y) = if experimental && not c.Brake then struct (strafeX, strafeY) else struct (0.0, 0.0)
            let thrust = FlightSystems.thrust ship.Systems * NeshSystems.thrust ship.Web * VrakSystems.thrust ship.Juice
            let jets = FlightSystems.turn ship.Systems
            ship.Velocity <- maneuver hull ship.Rotation ship.Velocity (speed * thrust) ((ship.CruiseSpeed + ship.BoostSpeed) * thrust) drag coast (x*jets) (y*jets) dt
            ship.Position <- Vec3.mulAdd ship.Position ship.Velocity dt
