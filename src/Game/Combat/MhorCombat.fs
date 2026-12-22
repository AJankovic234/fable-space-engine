namespace SpaceEngine

open System
open Fable.Core

/// Schlund, Augentürme und Brut der Fregatte Mhor-Ghalath in der Welt. Die Regeln und Werte
/// stehen in `MhorSystems`. Alles wirkt für beide Seiten, also auch im Gefechtslabor.
[<RequireQualifiedAccess>]
module MhorCombat =
    let private foes world ship = Foes.count world ship
    let private foe world ship i = Foes.at world ship i
    let private strike world ship target amount cause = Foes.strike world ship target amount cause

    let private lance (world: World) (ship: Ship) (state: MhorSystems.State) dt =
        let beam = state.Lance
        beam.Trigger <- ship.Controls.Fire && Ship.lances ship && not ship.Systems.Hot
        if not beam.Trigger then
            Beam.advance beam 0.0 dt |> ignore
            state.Lit <- false
        else
            let muzzle = ship.Position + Quat.rotateVec3 ship.Rotation ShipHardpoints.mhorMaw
            let forward = Quat.forward ship.Rotation
            // Zielhilfe: Der Strahl biegt zum Gegner, der der Nase am nächsten steht.
            let mutable axis = forward
            let mutable best = MhorSystems.lanceCone
            for i in 0 .. foes world ship - 1 do
                match foe world ship i with
                | Some other ->
                    let offset = other.Position - muzzle
                    let distance = Vec3.length offset
                    if distance > 1.0 && distance < MhorSystems.lanceRange then
                        let along = Vec3.dot offset forward / distance
                        if along > best then
                            best <- along
                            axis <- offset * (1.0 / distance)
                | None -> ()
            beam.Axis <-
                if beam.Charge <= 0.0 then axis
                else Vec3.normalize (Vec3.lerp beam.Axis axis (min 1.0 (dt * MhorSystems.lanceSwing)))
            beam.Emitter <- muzzle
            // Felsen und Stationen halten den Strahl auf.
            let far = muzzle + beam.Axis * MhorSystems.lanceRange
            let mutable reach = MhorSystems.lanceRange
            let mutable rock = -1
            let data = world.Asteroids.Data
            for i in 0 .. world.Asteroids.Count - 1 do
                let o = i * AsteroidField.Stride
                let t =
                    Collision.segmentSphere muzzle.X muzzle.Y muzzle.Z far.X far.Y far.Z
                        (float data.[o]) (float data.[o+1]) (float data.[o+2]) (float data.[o+6])
                if t >= 0.0 && t * MhorSystems.lanceRange < reach then
                    reach <- t * MhorSystems.lanceRange
                    rock <- i
            let wall =
                StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time
                    muzzle.X muzzle.Y muzzle.Z far.X far.Y far.Z
            if wall <= 1.0 && wall * MhorSystems.lanceRange < reach then
                reach <- wall * MhorSystems.lanceRange
                rock <- -1
            // Auch die Panzerung eines Kreuzers hält ihn auf, seine Geschütze nehmen Schaden.
            let mutable part = -2
            match world.Customs with
            | Some state ->
                let struct (t, hit) = CapitalCombat.trace state (ship.Team = Team.Player) muzzle far
                if t <= 1.0 && t * MhorSystems.lanceRange < reach then
                    reach <- t * MhorSystems.lanceRange
                    rock <- -1
                    part <- hit
            | None -> ()
            let finish = muzzle + beam.Axis * reach
            beam.Impact <- finish
            let exposure = Beam.advance beam 1.0 dt
            if beam.Firing then
                if not state.Lit then world.Events.Add(LanceLit(ship.Team, muzzle))
                ship.LastLaserAt <- world.Time
            state.Lit <- beam.Firing
            if exposure > 0.0 then
                let power = if ship.Overdrive > 0.0 then exposure * 1.3 else exposure
                let mutable hit = false
                match world.LaserTrial with
                | Some trial -> trial.Fired ship.Team 1
                | None -> ()
                for i in 0 .. foes world ship - 1 do
                    match foe world ship i with
                    | Some other ->
                        if Collision.segmentObb other muzzle.X muzzle.Y muzzle.Z finish.X finish.Y finish.Z MhorSystems.lanceRadius >= 0.0 then
                            hit <- true
                            strike world ship other (Beam.damage beam.Profile other.Shield power) ShipBreakup.Cause.Beam
                    | None -> ()
                if part <> -2 then
                    hit <- true
                    CapitalCombat.hit world world.Customs.Value part (ship.LaserDamage * MhorSystems.lanceHull * power) finish
                if hit && ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                // Zuletzt, denn ein zerplatzender Fels ordnet das Feld um.
                if rock >= 0 then
                    Damage.asteroid world rock (ship.LaserDamage * MhorSystems.lanceRock * power) ship.Team
                world.Events.Add(LanceTick(ship.Team, hit))

    let private eyes (world: World) (ship: Ship) owner (state: MhorSystems.State) dt =
        let inverse = Quat.conjugate ship.Rotation
        for index in 0 .. state.Eyes.Length - 1 do
            let eye = state.Eyes.[index]
            eye.Flash <- max 0.0 (eye.Flash - dt * 6.0)
            eye.Cooldown <- max 0.0 (eye.Cooldown - dt)
            let origin = ship.Position + Quat.rotateVec3 ship.Rotation ShipHardpoints.mhorEyes.[index]
            let mutable nearest = MhorSystems.eyeRange * MhorSystems.eyeRange
            let mutable aim = Vec3.zero
            let mutable found = false
            for i in 0 .. foes world ship - 1 do
                match foe world ship i with
                | Some other ->
                    let distance = Vec3.distanceSq origin other.Position
                    if distance < nearest then
                        let relative = other.Position - origin
                        let velocity = other.Velocity - ship.Velocity
                        let time = Ballistics.interceptTime relative.X relative.Y relative.Z velocity.X velocity.Y velocity.Z Combat.LaserSpeed
                        let point = other.Position + velocity * max 0.0 time
                        let local = Quat.rotateVec3 inverse (Vec3.normalize (point - origin))
                        if local.Y > MhorSystems.eyeFloor && BeamCombat.clear world origin point then
                            nearest <- distance
                            aim <- point
                            found <- true
                | None -> ()
            let blend = min 1.0 (dt * MhorSystems.eyeSwing)
            if not found then eye.Aim <- Quat.slerp eye.Aim ship.Rotation blend
            else
                let desired = Vec3.normalize (aim - origin)
                eye.Aim <- Quat.slerp eye.Aim (Quat.lookRotation desired (Quat.up ship.Rotation)) blend
                let forward = Quat.forward eye.Aim
                if eye.Cooldown <= 0.0 && Vec3.dot forward desired > 0.996 then
                    // Ist das Auge fast am Ziel, ruckt es im Schuss genau auf den Vorhalt.
                    let q = Quat.lookRotation desired (Quat.up ship.Rotation)
                    let muzzle = origin + desired * 0.75
                    let v = desired * Combat.LaserSpeed + ship.Velocity
                    eye.Aim <- q
                    let damage = ship.LaserDamage * MhorSystems.eyeDamage * (if ship.Overdrive > 0.0 then 1.3 else 1.0)
                    if LaserPool.spawn world.Lasers muzzle.X muzzle.Y muzzle.Z v.X v.Y v.Z q.X q.Y q.Z q.W damage ship.Team then
                        LaserPool.tag world.Lasers owner
                        world.Lasers.ShotEffect.[world.Lasers.Count - 1] <- byte ShipBreakup.Cause.Particle
                        match world.LaserTrial with
                        | Some trial -> trial.Fired ship.Team 1
                        | None -> ()
                        eye.Cooldown <- MhorSystems.eyeInterval
                        eye.Flash <- 1.0
                        world.Events.Add(TurretFired muzzle)

    /// Beute nach Nähe; die Brut verteilt sich, das erfasste Ziel der Mutter geht vor.
    let private prey (world: World) (ship: Ship) (state: MhorSystems.State) (from: Vec3) range =
        let mutable best = -1
        let mutable score = infinity
        for i in 0 .. foes world ship - 1 do
            match foe world ship i with
            | Some other ->
                let distance = Vec3.distance from other.Position
                if Vec3.distance ship.Position other.Position <= range then
                    let mutable crowd = 0
                    for drone in state.Brood do
                        if drone.Stage = MhorSystems.Hunting && drone.Prey = i then crowd <- crowd + 1
                    let value = distance + 90.0 * float crowd - (if i = state.Favored then 250.0 else 0.0)
                    if value < score then
                        score <- value
                        best <- i
            | None -> ()
        best

    let private brood (world: World) (ship: Ship) (state: MhorSystems.State) dt =
        state.Hatch <- max 0.0 (state.Hatch - dt)
        for index in 0 .. state.Brood.Length - 1 do
            let drone = state.Brood.[index]
            let socket = ShipHardpoints.mhorPouches.[index]
            let pouch = ship.Position + Quat.rotateVec3 ship.Rotation socket
            drone.PrevPosition <- drone.Position
            match drone.Stage with
            | MhorSystems.Nested ->
                drone.Clock <- max 0.0 (drone.Clock - dt)
                drone.Position <- pouch
                drone.PrevPosition <- pouch
                if drone.Clock <= 0.0 && state.Hatch <= 0.0 then
                    let target = prey world ship state pouch MhorSystems.hatchRange
                    if target >= 0 then
                        drone.Stage <- MhorSystems.Hunting
                        drone.Prey <- target
                        drone.Bitten <- 0
                        drone.Clock <- 0.0
                        drone.Veer <- 0.3
                        // Aus dem Beutel heraus: erst nach außen und unten, dann auf die Beute.
                        let out = Vec3((if socket.X < 0.0 then -1.0 else 1.0), -0.8, -0.3)
                        drone.Velocity <- ship.Velocity + Quat.rotateVec3 ship.Rotation (Vec3.normalize out) * 55.0
                        state.Hatch <- MhorSystems.hatchPause
                        world.Events.Add(Hatched(ship.Team, pouch))
            | MhorSystems.Hunting ->
                drone.Clock <- drone.Clock + dt
                drone.Veer <- max 0.0 (drone.Veer - dt)
                let mutable target = foe world ship drone.Prey
                if target.IsNone then
                    drone.Prey <- prey world ship state drone.Position MhorSystems.leash
                    target <- foe world ship drone.Prey
                let spent =
                    drone.Bitten >= MhorSystems.Bites || drone.Clock > MhorSystems.huntTime ||
                    Vec3.distance drone.Position ship.Position > MhorSystems.leash
                match target with
                | Some other when not spent ->
                    let offset = other.Position - drone.Position
                    let distance = Vec3.length offset
                    if drone.Veer <= 0.0 then
                        let heading = if distance > 1e-6 then offset * (1.0 / distance) else Vec3.unitZ
                        let wanted = heading * MhorSystems.droneSpeed + other.Velocity
                        drone.Velocity <- drone.Velocity + (wanted - drone.Velocity) * min 1.0 (dt * MhorSystems.droneTurn)
                    drone.Position <- drone.Position + drone.Velocity * dt
                    if drone.Veer <= 0.0 && distance < other.Radius + MhorSystems.biteReach then
                        drone.Bitten <- drone.Bitten + 1
                        drone.Veer <- MhorSystems.veerTime
                        // Abdrehen: zurück von der Beute und je nach Platz seitlich versetzt.
                        let away = Vec3.normalize (drone.Position - other.Position)
                        let turn = float index * 2.39996 + drone.Clock * 1.7
                        let side = Vec3(cos turn, sin turn, sin (turn * 0.7))
                        drone.Velocity <- other.Velocity + Vec3.normalize (away + side * 0.9) * (MhorSystems.droneSpeed * 0.7)
                        match world.LaserTrial with
                        | Some trial -> trial.Fired ship.Team 1
                        | None -> ()
                        world.Events.Add(Bitten(ship.Team, drone.Position))
                        Effects.ring world drone.Position.X drone.Position.Y drone.Position.Z
                            other.Velocity.X other.Velocity.Y other.Velocity.Z 0.0 0.0 0.0 0.18 3.2 2.2 0.9 0.18
                        strike world ship other (ship.LaserDamage * MhorSystems.biteDamage) ShipBreakup.Cause.Impact
                | _ ->
                    drone.Stage <- MhorSystems.Returning
                    drone.Prey <- -1
            | _ ->
                let offset = pouch - drone.Position
                let distance = Vec3.length offset
                if distance < 4.0 then
                    drone.Stage <- MhorSystems.Nested
                    drone.Clock <- MhorSystems.rest
                    drone.Position <- pouch
                    drone.PrevPosition <- pouch
                else
                    let wanted = offset * (MhorSystems.droneSpeed / distance) + ship.Velocity
                    drone.Velocity <- drone.Velocity + (wanted - drone.Velocity) * min 1.0 (dt * MhorSystems.droneTurn * 1.8)
                    drone.Position <- drone.Position + drone.Velocity * dt

    /// Ein Physikschritt. `owner` kennzeichnet die Bolzen der Augen.
    let update (world: World) (ship: Ship) owner dt =
        match ship.Mhor with
        | Some state ->
            if ship.Alive then
                lance world ship state dt
                eyes world ship owner state dt
                brood world ship state dt
            elif state.Lance.Firing || state.Lance.Charge > 0.0 then
                Beam.reset state.Lance
                for drone in state.Brood do drone.Stage <- MhorSystems.Nested
            else
                for drone in state.Brood do drone.Stage <- MhorSystems.Nested
        | None -> ()
