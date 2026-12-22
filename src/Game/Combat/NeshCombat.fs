namespace SpaceEngine

open System
open Fable.Core

/// Giftdornen, Wurfnetze und Netzfallen der Nesh-Arakath in der Welt. Die Regeln und Werte
/// stehen in `NeshSystems`. Alles wirkt für beide Seiten, also auch im Gefechtslabor.
[<RequireQualifiedAccess>]
module NeshCombat =
    /// Mitte des Netzes zwischen den Vorderbeinen, in der Welt.
    let silk (ship: Ship) = ship.Position + Quat.rotateVec3 ship.Rotation ShipHardpoints.neshSilk

    /// Ein Dorn hat ein Schiff getroffen und bleibt stecken. Beim achten birst das Gift.
    /// `damage` ist der Schaden des Dorns, danach bemisst sich das Gift.
    let stick (world: World) (shooter: Team) (target: Ship) (point: Vec3) (velocity: Vec3) damage =
        if target.Alive then
            let inverse = Quat.conjugate target.Rotation
            let seat = Quat.rotateVec3 inverse (point - target.Position)
            let course = Quat.rotateVec3 inverse (Vec3.normalize (velocity - target.Velocity))
            if NeshSystems.sting target.Web seat course then
                let p, v = target.Position, target.Velocity
                Effects.ring world p.X p.Y p.Z v.X v.Y v.Z 0.0 0.0 0.0 0.42 (target.Radius * 1.9) 1.05 1.45 2.4
                Effects.sparks world point.X point.Y point.Z 14 1.1 1.5 2.4
                world.Events.Add(VenomBurst(shooter, p))
                if obj.ReferenceEquals(target, world.Player) then
                    world.Events.Add(PlayerHitFrom(Vec3.normalize (p - point - velocity)))
                let before = target.Hull + target.Shield
                Damage.hitShipAt world target (damage * NeshSystems.burst) true ShipBreakup.Cause.Thorn velocity Vec3.zero
                match world.LaserTrial with
                | Some trial ->
                    trial.Fired shooter 1
                    trial.Hit shooter (max 0.0 (before - (target.Hull + target.Shield)))
                | None -> ()

    let private wrap (world: World) (target: Ship) group =
        if NeshSystems.ensnare target.Web target.Radius group then
            target.Velocity <- target.Velocity * NeshSystems.boundSpeed
            let p, v = target.Position, target.Velocity
            Effects.ring world p.X p.Y p.Z v.X v.Y v.Z 0.0 0.0 0.0 0.36 (target.Radius * 2.1) 0.72 0.98 1.5
            true
        else false

    /// Fängt das erste Schiff und näht alle dazu, die nahe bei ihm fliegen.
    let private capture (world: World) (ship: Ship) (state: NeshSystems.State) (first: Ship) =
        state.Knots <- state.Knots + 1
        let center = first.Position
        let near i =
            match Foes.at world ship i with
            | Some other when not (obj.ReferenceEquals(other, first)) && NeshSystems.catchable other.Web
                              && Vec3.distance center other.Position <= NeshSystems.stitch -> Some other
            | _ -> None
        let mutable mates = 0
        for i in 0 .. Foes.count world ship - 1 do
            if (near i).IsSome then mates <- mates + 1
        // Jede Spinne zählt ihre Nähte selbst, der Zeitanteil trennt zwei Spinnen derselben Seite.
        let group = if mates = 0 then 0 else state.Knots * 100003 + int (world.Time * 120.0) % 100003 + 1
        for i in 0 .. Foes.count world ship - 1 do
            match near i with
            | Some other -> wrap world other group |> ignore
            | None -> ()
        wrap world first group |> ignore
        world.Events.Add(Netted(ship.Team, center, mates + 1))

    /// Liegt ein Schiff im flachen Netz? `depth` ist die Dicke, in der es noch greift.
    let private within (net: NeshSystems.Net) (target: Ship) size depth =
        let relative = target.Position - net.Position
        let along = Vec3.dot relative net.Course
        let half = 0.5 * target.Radius
        abs along <= depth + half && Vec3.lengthSq (relative - net.Course * along) <= (size + half) * (size + half)

    let private caught (world: World) (ship: Ship) (net: NeshSystems.Net) size depth =
        let mutable found = None
        let mutable nearest = infinity
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other when NeshSystems.catchable other.Web && within net other size depth ->
                let distance = Vec3.distanceSq net.Position other.Position
                if distance < nearest then
                    nearest <- distance
                    found <- Some other
            | _ -> ()
        found

    /// Das Netz treibt auf die Beute zu, die der Bahn am nächsten steht. Das erfasste Ziel geht vor.
    let private steer (world: World) (ship: Ship) (state: NeshSystems.State) (net: NeshSystems.Net) dt =
        let speed = Vec3.length net.Velocity
        let mutable best = NeshSystems.netCone
        let mutable wanted = Vec3.zero
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other when NeshSystems.catchable other.Web ->
                let relative = other.Position - net.Position
                let distance = Vec3.length relative
                if distance > 1.0 && distance < NeshSystems.netRange then
                    let ahead = Vec3.normalize (relative + other.Velocity * (distance / max 1.0 speed))
                    let along = Vec3.dot ahead (net.Velocity * (1.0 / max 1.0 speed))
                    if along > NeshSystems.netCone then
                        let value = along + (if i = state.Favored then 1.0 else 0.0)
                        if value > best then
                            best <- value
                            wanted <- ahead * speed
            | _ -> ()
        if Vec3.lengthSq wanted > 0.0 then
            net.Velocity <- net.Velocity + (wanted - net.Velocity) * min 1.0 (dt * NeshSystems.netTurn)
        net.Course <- Vec3.normalize net.Velocity

    /// Bleibt an Fels und Station hängen: 1 für hängen, 2 für eine Kreuzerwand, sonst 0.
    let private obstacle (world: World) (ship: Ship) (a: Vec3) (b: Vec3) =
        let field = world.Asteroids
        let mutable stuck =
            StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z <= 1.0
        let mutable i = 0
        while not stuck && i < field.Count do
            let o = i * AsteroidField.Stride
            stuck <-
                Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                    (float field.Data.[o]) (float field.Data.[o + 1]) (float field.Data.[o + 2]) (float field.Data.[o + 6]) >= 0.0
            i <- i + 1
        if stuck then 1
        else
            match world.Customs with
            | Some capital ->
                let struct (t, _) = CapitalCombat.trace capital (ship.Team = Team.Player) a b
                if t <= 1.0 then 2 else 0
            | None -> 0

    let private settle (net: NeshSystems.Net) =
        net.Stage <- NeshSystems.Trap
        net.Clock <- 0.0
        net.Velocity <- Vec3.zero

    let private advance (world: World) (ship: Ship) (state: NeshSystems.State) (net: NeshSystems.Net) dt =
        net.PrevPosition <- net.Position
        net.Clock <- net.Clock + dt
        if net.Stage = NeshSystems.Flying then
            steer world ship state net dt
            let a = net.Position
            let b = Vec3.mulAdd a net.Velocity dt
            net.Flown <- net.Flown + NeshSystems.netSpeed * dt
            match obstacle world ship a b with
            | 1 -> settle net
            | 2 -> net.Stage <- NeshSystems.Folded
            | _ ->
                net.Position <- b
                match caught world ship net (NeshSystems.spread net.Clock) 1.5 with
                | Some first ->
                    capture world ship state first
                    net.Stage <- NeshSystems.Folded
                | None -> if net.Flown >= NeshSystems.netRange then net.Stage <- NeshSystems.Folded
        elif net.Clock >= NeshSystems.trapLife then net.Stage <- NeshSystems.Folded
        elif net.Clock >= NeshSystems.trapArm then
            match caught world ship net NeshSystems.trapSize 8.0 with
            | Some first ->
                capture world ship state first
                net.Stage <- NeshSystems.Folded
            | None -> ()

    let private release (world: World) (ship: Ship) (state: NeshSystems.State) =
        match state.Nets |> Array.tryFind (fun net -> net.Stage = NeshSystems.Folded) with
        | Some net when state.Stock > 0 && state.Pause <= 0.0 ->
            state.Stock <- state.Stock - 1
            state.Pause <- NeshSystems.throwPause
            let forward = Quat.forward ship.Rotation
            net.Clock <- 0.0
            net.Flown <- 0.0
            if state.Lay then
                // Aus den Spinnwarzen: quer zur Flugbahn, dort kommen die Verfolger vorbei.
                let course = if Vec3.lengthSq ship.Velocity > 100.0 then Vec3.normalize ship.Velocity else forward
                net.Stage <- NeshSystems.Trap
                net.Course <- course
                net.Velocity <- Vec3.zero
                net.Position <- ship.Position - course * NeshSystems.trapGap
            else
                net.Stage <- NeshSystems.Flying
                net.Course <- forward
                net.Velocity <- forward * NeshSystems.netSpeed + ship.Velocity
                net.Position <- silk ship
            net.PrevPosition <- net.Position
            world.Events.Add(NetThrown(ship.Team, net.Position, state.Lay))
        | _ -> ()

    /// Ein Physikschritt der Spinne: Netze spinnen, werfen, lenken und fangen.
    let update (world: World) (ship: Ship) dt =
        match ship.Nesh with
        | Some state ->
            if not ship.Alive then NeshSystems.withdraw state
            else
                NeshSystems.grow state dt
                for net in state.Nets do
                    if net.Stage <> NeshSystems.Folded then advance world ship state net dt
                if state.Throw then release world ship state
                state.Throw <- false
                state.Lay <- false
        | None -> ()
