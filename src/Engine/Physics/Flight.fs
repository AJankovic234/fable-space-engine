namespace SpaceEngine

open System
open Fable.Core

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

        let boosting = c.Boost && not c.Brake
        ship.Boost <- boostLevel ship.Boost boosting dt
        // Der Zhir-Ikath springt beim Zünden erst zur Seite, dann schiebt der Nachbrenner.
        if ship.IsZhir then
            ship.Velocity <- ship.Velocity + ZhirSystems.dart ship.Dart boosting c.Pitch c.Yaw c.Throttle ship.Rotation dt

        // Drehung: Die Drehraten laufen dem Steuerbefehl traege nach und werden
        // dann im LOKALEN System per Quaternion integriert (kein Gimbal Lock).
        let activeBlend = responseBlend (if assisted then ship.TurnResponse else AngularResponse) dt
        let releaseBlend = if assisted then responseBlend ship.TurnRelease dt else activeBlend
        let rollLimit = if assisted then ship.MaxRollRate * ship.RollAgility else ship.MaxRollRate
        let turn = FlightSystems.turn ship.Systems
        // Ein Netz hemmt Nicken und Gieren. Das Rollen bleibt frei, damit reißt der Pilot es auf.
        let bound = turn * NeshSystems.turn ship.Web * VrakSystems.turn ship.Juice
        ship.PitchRate <- turnRate activeBlend releaseBlend ship.PitchRate c.Pitch (pitchLimit * bound)
        ship.YawRate <- turnRate activeBlend releaseBlend ship.YawRate c.Yaw (yawLimit * bound)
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
                (c.Throttle * ship.CruiseSpeed + ship.Boost * ship.BoostSpeed) * FlightSystems.thrust ship.Systems * NeshSystems.thrust ship.Web * VrakSystems.thrust ship.Juice

        let drag =
            if assisted then
                if c.Brake then ship.BrakeDamping * ship.BrakeAssist
                else Ship.drift ship
            else (if c.Brake then BrakeDrag else Drag)
        let forward = Quat.forward ship.Rotation
        if assisted then
            ship.Velocity <- assistedVelocity ship.Velocity forward targetSpeed drag dt
        else
            let decay = exp (-drag * dt)
            let accelerated = Vec3.mulAdd ship.Velocity forward (targetSpeed * drag * dt)
            ship.Velocity <- accelerated * decay
        ship.Position <- Vec3.mulAdd ship.Position ship.Velocity dt
