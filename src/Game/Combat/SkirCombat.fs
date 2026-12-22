namespace SpaceEngine

open System
open Fable.Core

/// Stachel und Sehne des Skir-Uzath in der Welt. Die Regeln und Werte stehen in `SkirSystems`.
/// Alles wirkt für beide Seiten, also auch im Gefechtslabor.
[<RequireQualifiedAccess>]
module SkirCombat =
    /// Köcher am Schwanzende, in der Welt.
    let muzzle (ship: Ship) = ship.Position + Quat.rotateVec3 ship.Rotation ShipHardpoints.skirSting

    let private power (ship: Ship) = ship.LaserDamage * (if ship.Overdrive > 0.0 then 1.3 else 1.0)

    let private observe (world: World) (ship: Ship) =
        match world.LaserTrial with
        | Some trial -> trial.Fired ship.Team 1
        | None -> ()

    /// Der Stachel verlässt den Köcher in Schussrichtung.
    let private launch (world: World) (ship: Ship) slot (state: SkirSystems.State) =
        let origin = muzzle ship
        let forward = Quat.forward ship.Rotation
        let course =
            if ship.Convergence > 1.0 then Vec3.normalize (Vec3.mulAdd ship.Position forward ship.Convergence - origin) else forward
        SkirSystems.reset state
        state.Stage <- SkirSystems.Flying
        state.Position <- origin
        state.PrevPosition <- origin
        state.Course <- course
        state.Velocity <- course * CombatCore.boltSpeed CombatCore.standardLaser ship.BoltSpeedScale + ship.Velocity
        ship.LastLaserAt <- world.Time
        ship.LastLaserGuns <- 0
        observe world ship
        world.Events.Add(LaserFired(ship.Team, ship.Position, slot))

    let private recall (state: SkirSystems.State) =
        state.Stage <- SkirSystems.Reeling
        state.Clock <- 0.0
        state.Prey <- -1
        state.Strain <- 0.0
        state.Venom <- 0.0

    let private snap (world: World) (ship: Ship) (state: SkirSystems.State) =
        world.Events.Add(Snapped(ship.Team, state.Position))
        recall state

    /// Der Stachel sitzt. Die Sehne ist genau so lang wie der Abstand in diesem Augenblick.
    let private hook (world: World) (ship: Ship) (state: SkirSystems.State) catch prey point anchor =
        state.Stage <- SkirSystems.Hooked
        state.Clock <- 0.0
        state.Tick <- 0.0
        state.Hidden <- 0.0
        state.Venom <- 0.0
        state.Strain <- 0.0
        state.Catch <- catch
        state.Prey <- prey
        state.Anchor <- anchor
        state.Position <- point
        state.Velocity <- Vec3.zero
        state.Length <- Vec3.distance point (muzzle ship)
        world.Events.Add(Stung(ship.Team, point, (catch = SkirSystems.Ship)))

    let private wound (target: Ship) (point: Vec3) (world: World) shielded amount =
        let n = Vec3.normalize (point - target.Position)
        let v = target.Velocity
        if shielded then Effects.shieldHit world point.X point.Y point.Z n.X n.Y n.Z v.X v.Y v.Z target.Radius 0.5
        else Effects.hullHit world point.X point.Y point.Z n.X n.Y n.Z v.X v.Y v.Z target.Radius amount

    /// Flug: lenkt leicht zur Beute und prüft Schiffe, Felsen, Kreuzer und Stationen auf der Bahn.
    let private fly (world: World) (ship: Ship) (state: SkirSystems.State) dt =
        let mutable nearest = SkirSystems.scentCone
        let mutable wanted = Vec3.zero
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other ->
                let relative = other.Position + Quat.rotateVec3 other.Rotation other.ObbCenter - state.Position
                let distance = Vec3.length relative
                if distance > 1.0 && distance < SkirSystems.reach then
                    let speed = Vec3.length state.Velocity
                    let ahead = relative + other.Velocity * (distance / max 1.0 speed)
                    let along = Vec3.dot (Vec3.normalize ahead) (Vec3.normalize state.Velocity)
                    if along > nearest then
                        nearest <- along
                        wanted <- Vec3.normalize ahead * speed
            | None -> ()
        if Vec3.lengthSq wanted > 0.0 then
            state.Velocity <- state.Velocity + (wanted - state.Velocity) * min 1.0 (dt * SkirSystems.scentTurn)
        state.Course <- Vec3.normalize state.Velocity
        let a = state.Position
        let b = Vec3.mulAdd a state.Velocity dt
        let mutable first = 2.0
        let mutable catch = -1
        let mutable prey = -1
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other ->
                let t = Collision.segmentObb other a.X a.Y a.Z b.X b.Y b.Z SkirSystems.barbRadius
                if t >= 0.0 && t < first then
                    first <- t
                    catch <- SkirSystems.Ship
                    prey <- i
            | None -> ()
        let field = world.Asteroids
        for i in 0 .. field.Count - 1 do
            let o = i * AsteroidField.Stride
            let t =
                Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                    (float field.Data.[o]) (float field.Data.[o + 1]) (float field.Data.[o + 2]) (float field.Data.[o + 6])
            if t >= 0.0 && t < first then
                first <- t
                catch <- SkirSystems.Rock
                prey <- i
        match world.Customs with
        | Some capital ->
            let struct (t, part) = CapitalCombat.trace capital (ship.Team = Team.Player) a b
            if t < first then
                first <- t
                catch <- SkirSystems.Hulk
                prey <- part
        | None -> ()
        let wall = StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z
        state.Clock <- state.Clock + dt
        if wall <= 1.0 && wall <= first then
            // An Stationswänden prallt er ab.
            Effects.sparks world a.X a.Y a.Z 5 1.6 0.6 0.4
            recall state
        elif first <= 1.0 then
            let point = Vec3.lerp a b first
            let amount = power ship * SkirSystems.stabDamage
            match catch with
            | SkirSystems.Ship ->
                let target = (Foes.at world ship prey).Value
                hook world ship state catch prey point (Quat.rotateVec3 (Quat.conjugate target.Rotation) (point - target.Position))
                wound target point world (target.Shield > 0.0) amount
                if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                elif ship.Team = Team.Wingman then world.WingmanHits <- world.WingmanHits + 1
                Foes.strike world ship target amount ShipBreakup.Cause.Barb
            | SkirSystems.Rock ->
                let o = prey * AsteroidField.Stride
                let center = Vec3(float field.Data.[o], float field.Data.[o + 1], float field.Data.[o + 2])
                state.Rock <- center
                hook world ship state catch prey point (point - center)
                Effects.sparks world point.X point.Y point.Z 6 1.2 0.8 0.4
            | _ ->
                hook world ship state catch prey point point
                if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                CapitalCombat.hit world world.Customs.Value prey amount point
        else
            state.Position <- b
            let recalled = not ship.Controls.Fire && state.Clock > 0.10
            if recalled || Vec3.distance b (muzzle ship) > SkirSystems.reach then recall state

    /// Sucht den Felsen wieder, an dem der Stachel sitzt. Zerplatzte Felsen verschwinden aus dem Feld.
    let private findRock (world: World) (state: SkirSystems.State) =
        let field = world.Asteroids
        let near i =
            let o = i * AsteroidField.Stride
            Vec3.distanceSq state.Rock (Vec3(float field.Data.[o], float field.Data.[o + 1], float field.Data.[o + 2])) < 9.0
        if state.Prey < field.Count && near state.Prey then true
        else
            let mutable found = -1
            for i in 0 .. field.Count - 1 do
                if found < 0 && near i then found <- i
            state.Prey <- found
            found >= 0

    /// Freie Bahn der Sehne. Der Fels, an dem sie hängt, zählt nicht.
    let private unblocked (world: World) (state: SkirSystems.State) (a: Vec3) (b: Vec3) =
        let field = world.Asteroids
        let own = if state.Catch = SkirSystems.Rock then state.Prey else -1
        let mutable free =
            StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z > 1.0
        let mutable i = 0
        while free && i < field.Count do
            if i <> own then
                let o = i * AsteroidField.Stride
                free <-
                    Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                        (float field.Data.[o]) (float field.Data.[o + 1]) (float field.Data.[o + 2]) (float field.Data.[o + 6]) < 0.0
            i <- i + 1
        free

    /// Sitzt der Stachel, zieht die Sehne, saugt und pumpt Gift. Loslassen reißt ihn heraus.
    let private hold (world: World) (ship: Ship) (state: SkirSystems.State) dt =
        let target = if state.Catch = SkirSystems.Ship then Foes.at world ship state.Prey else None
        let field = world.Asteroids
        let attached =
            match state.Catch with
            | SkirSystems.Ship -> target.IsSome
            | SkirSystems.Rock -> findRock world state
            | _ -> world.Customs.IsSome
        if not attached then recall state
        else
            let origin = muzzle ship
            let mutable drift = Vec3.zero
            let mutable floor = SkirSystems.shortest
            match state.Catch, target with
            | SkirSystems.Ship, Some prey ->
                state.Position <- prey.Position + Quat.rotateVec3 prey.Rotation state.Anchor
                drift <- prey.Velocity
                floor <- SkirSystems.shortest + prey.Radius
            | SkirSystems.Rock, _ ->
                let o = state.Prey * AsteroidField.Stride
                state.Rock <- Vec3(float field.Data.[o], float field.Data.[o + 1], float field.Data.[o + 2])
                drift <- Vec3(float field.Data.[o + 3], float field.Data.[o + 4], float field.Data.[o + 5])
                // Schwingt der Jäger um den Felsen, schleift der Stachel auf seiner Seite mit.
                let radius = float field.Data.[o + 6]
                let toShip = Vec3.normalize (origin - state.Rock)
                let seat = Vec3.normalize state.Anchor
                let seat = if Vec3.dot seat toShip < 0.45 then Vec3.normalize (seat + toShip * min 1.0 (dt * 7.0)) else seat
                state.Anchor <- seat * radius
                state.Position <- state.Rock + state.Anchor
            | _ -> state.Position <- state.Anchor
            state.Velocity <- drift
            let line = state.Position - origin
            let distance = Vec3.length line
            let toward = if distance > 1e-6 then line * (1.0 / distance) else Quat.forward ship.Rotation
            state.Course <- toward
            state.Clock <- state.Clock + dt

            // Die Sehne zieht den Jäger, eine leichte Beute gibt etwas nach.
            state.Length <- SkirSystems.adjust ship.Controls.Boost ship.Controls.Brake floor state.Length dt
            let opening = Vec3.dot (drift - ship.Velocity) toward
            let pull = SkirSystems.pull state.Length distance opening
            state.Strain <- pull / SkirSystems.pullLimit
            ship.Velocity <- ship.Velocity + toward * (pull * dt)
            let excess = Vec3.dot (ship.Velocity - drift) toward - SkirSystems.approach distance floor
            if excess > 0.0 then ship.Velocity <- ship.Velocity - toward * min excess (SkirSystems.arrest * dt)
            match target with
            | Some prey ->
                prey.Velocity <- prey.Velocity - toward * (pull * SkirSystems.tow ship.Radius prey.Radius * dt)
            | None -> ()

            state.Tick <- state.Tick + dt
            if state.Tick >= SkirSystems.interval then
                state.Tick <- state.Tick - SkirSystems.interval
                state.Hidden <- if unblocked world state origin (state.Position - toward * 1.5) then 0.0 else state.Hidden + SkirSystems.interval
                let amount = power ship * SkirSystems.interval * SkirSystems.closeness distance
                match state.Catch, target with
                | SkirSystems.Ship, Some prey ->
                    let shield = prey.Shield
                    let rich = shield > 0.0
                    observe world ship
                    Foes.strike world ship prey (amount * (if rich then SkirSystems.drainShield else SkirSystems.drainHull)) ShipBreakup.Cause.Barb
                    ship.Shield <- min ship.MaxShield (max ship.Shield (ship.Shield + SkirSystems.feed * (shield - max 0.0 prey.Shield)))
                    state.Rich <- rich
                    state.Flow <- 1.0
                    if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                    world.Events.Add(Drained(ship.Team, rich))
                | SkirSystems.Hulk, _ ->
                    observe world ship
                    CapitalCombat.hit world world.Customs.Value state.Prey (amount * SkirSystems.drainHull) state.Position
                    state.Rich <- false
                    state.Flow <- 1.0
                    if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                    world.Events.Add(Drained(ship.Team, false))
                | _ -> ()
            if state.Stage = SkirSystems.Hooked && state.Catch <> SkirSystems.Rock then
                state.Venom <- min 1.0 (state.Venom + dt / SkirSystems.venomTime)

            let fallen = target |> Option.exists (fun prey -> not prey.Alive)
            if fallen then recall state
            elif distance > SkirSystems.snapLength || state.Hidden > SkirSystems.chafe then snap world ship state
            elif not ship.Controls.Fire || (state.Catch <> SkirSystems.Rock && state.Clock >= SkirSystems.holdTime) then
                let point = state.Position
                let amount = power ship * SkirSystems.rip state.Venom
                world.Events.Add(Ripped(ship.Team, point, state.Venom))
                match state.Catch, target with
                | SkirSystems.Ship, Some prey ->
                    wound prey point world false amount
                    Effects.ring world point.X point.Y point.Z prey.Velocity.X prey.Velocity.Y prey.Velocity.Z
                        toward.X toward.Y toward.Z 0.34 (prey.Radius * (0.9 + 0.9 * state.Venom)) 2.6 0.36 0.16
                    observe world ship
                    if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                    Foes.strikeWith world ship prey amount true ShipBreakup.Cause.Barb
                | SkirSystems.Hulk, _ -> CapitalCombat.hit world world.Customs.Value state.Prey amount point
                | _ -> Effects.sparks world point.X point.Y point.Z 6 1.2 0.8 0.4
                recall state

    let private reel (world: World) (ship: Ship) (state: SkirSystems.State) dt =
        let home = muzzle ship - state.Position
        let distance = Vec3.length home
        state.Clock <- state.Clock + dt
        let step = (SkirSystems.reelSpeed + 260.0 * state.Clock) * dt
        if distance <= step + 1.0 then
            SkirSystems.reset state
            let power = FlightSystems.rate ship.Systems CombatCore.Priority.Weapons
            ship.FireCooldown <- CombatCore.shotInterval ship.FireInterval power (ship.Overdrive > 0.0)
            world.Events.Add(Sheathed ship.Team)
        else
            state.Course <- home * (-1.0 / distance)
            state.Velocity <- home * (step / (dt * distance)) + ship.Velocity
            state.Position <- state.Position + home * (step / distance) + ship.Velocity * dt

    /// Ein Physikschritt. `slot` ist der Platz des Schiffs für das Schussereignis.
    let update (world: World) (ship: Ship) slot dt =
        match ship.Skir with
        | Some state ->
            state.PrevPosition <- state.Position
            state.Flow <- max 0.0 (state.Flow - dt * 3.2)
            if not ship.Alive then SkirSystems.reset state
            else
                match state.Stage with
                | SkirSystems.Flying -> fly world ship state dt
                | SkirSystems.Hooked -> hold world ship state dt
                | SkirSystems.Reeling -> reel world ship state dt
                | _ ->
                    state.Position <- muzzle ship
                    state.PrevPosition <- state.Position
                    if ship.Controls.Fire && Ship.stings ship && ship.FireCooldown <= 0.0 && not ship.Systems.Hot then
                        launch world ship slot state
        | None -> ()
