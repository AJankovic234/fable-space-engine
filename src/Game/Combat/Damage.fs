namespace SpaceEngine

open System
open Fable.Core

// -------------------------------------------------------------------------------------
//  Schaden
// -------------------------------------------------------------------------------------

module Damage =

    [<Literal>]
    let CriticalHull = 0.30

    /// Schaden an einem Schiff: erst der Schild, der Rest geht auf die Huelle.
    let private wound (world: World) (target: Ship) (amount: float) (pierces: bool) cause direction contact =
        if target.Alive && amount > 0.0 then
            let sector =
                if world.DamageEnabled && target.Systems.Directed && Vec3.lengthSq contact > 1e-8 then
                    WraithShield.sector target.Rotation contact
                else -1
            let struct (absorbed, overflow) =
                if cause = ShipBreakup.Cause.Chen then
                    CombatCore.kineticHit target.Systems.Fields target.Shield target.MaxShield sector amount
                else CombatCore.resolveHit target.Systems.Fields target.Shield target.MaxShield sector pierces amount
            let overflow =
                if target.IsKhar && overflow > 0.0 then overflow * KharSystems.admit target.Hide world.Time cause
                else overflow
            // Das Harz um die Kapseln auf dem Rücken der Raubwanze fängt ab, was durch den Schild kommt.
            let overflow =
                match target.Vrak with
                | Some state when overflow > 0.0 && world.DamageEnabled -> VrakSystems.absorb state overflow
                | _ -> overflow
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
                // Holt die Raubwanze die Kapsel heraus, bleibt das Schiff ganz und treibt leer weiter.
                if not target.Juice.Hollow then Effects.weaponDestruction world target cause direction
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

    /// Schaden an einem Schiff. Hat ein Netz es mit anderen vernäht, spüren auch die einen Teil.
    let hitShipAt (world: World) (target: Ship) (amount: float) (pierces: bool) cause direction contact =
        let group = if target.Alive && amount > 0.0 && cause <> ShipBreakup.Cause.Silk then target.Web.Group else 0
        wound world target amount pierces cause direction contact
        if group <> 0 then
            let echo (mate: Ship) =
                if mate.Alive && mate.Web.Group = group && not (obj.ReferenceEquals(mate, target)) then
                    let before = mate.Hull + mate.Shield
                    wound world mate (amount * NeshSystems.shared) false ShipBreakup.Cause.Silk Vec3.zero Vec3.zero
                    match world.LaserTrial with
                    | Some trial ->
                        let side = if mate.Team = Team.Enemy then Team.Player else Team.Enemy
                        trial.Fired side 1
                        trial.Hit side (max 0.0 (before - (mate.Hull + mate.Shield)))
                    | None -> ()
            if target.Team = Team.Enemy then
                for mate in world.Enemies do echo mate
            else
                echo world.Player
                world.Wingman |> Option.iter echo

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
