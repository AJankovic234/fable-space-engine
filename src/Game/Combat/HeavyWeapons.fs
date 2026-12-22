namespace SpaceEngine

open System
open Fable.Core

// -------------------------------------------------------------------------------------
//  Simulation
// -------------------------------------------------------------------------------------

[<RequireQualifiedAccess>]
module CapitalCombat =
    /// -1 = armour, 0/1 = exposed gun, 2 = friendly bomber.
    let trace state friendly (start: Vec3) (finish: Vec3) =
        let mutable nearest, part = 2.0, -1
        let check t id =
            if t >= 0.0 && t < nearest then
                nearest <- t
                part <- id
        let sphere (p: Vec3) radius id =
            check (Collision.segmentSphere start.X start.Y start.Z finish.X finish.Y finish.Z p.X p.Y p.Z radius) id
        if friendly then
            let a, b = start - CapitalFlight.position, finish - CapitalFlight.position
            if Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z 0.0 0.0 0.0 CapitalFlight.reach >= 0.0 then
                for center,half in CapitalFlight.plates do
                    let s,e = a-center,b-center
                    check (Collision.segmentBox s.X s.Y s.Z e.X e.Y e.Z half.X half.Y half.Z) -1
                for i in 0..1 do
                    if state.Guns.[i] > 0.0 then sphere (CapitalFlight.position + CapitalFlight.gunOffsets.[i]) CapitalFlight.gunRadius i
        elif state.Role = CapitalFlight.Escort then sphere (CapitalFlight.allyPosition state) 5.8 2
        struct (nearest,part)

    let hit world state part amount (point: Vec3) =
        // Panzerung: Funkenfaecher vom Rumpf weg, im Massstab des Kreuzers
        let n = Vec3.normalize (point - CapitalFlight.position)
        Effects.hullHit world point.X point.Y point.Z n.X n.Y n.Z 0.0 0.0 0.0 14.0 amount
        let mutable destroyed = false
        if part = 2 then state.WingHull <- max 0.0 (state.WingHull - amount)
        elif part >= 0 then
            let prev = state.Guns.[part]
            state.Guns.[part] <- max 0.0 (prev - amount)
            if prev > 0.0 && state.Guns.[part] = 0.0 then
                destroyed <- true
                Effects.shipExplosion world point.X point.Y point.Z 0.0 0.0 0.0 CapitalFlight.gunRadius
        world.Events.Add(CapitalHit(point, part, destroyed))

    let defend (world: World) state dt =
        state.Volley <- max 0.0 (state.Volley - dt)
        if state.Volley <= 0.0 && Array.exists (fun hp -> hp > 0.0) state.Guns then
            let i = if state.Guns.[state.NextGun] > 0.0 then state.NextGun else 1-state.NextGun
            let gun = CapitalFlight.position + CapitalFlight.gunOffsets.[i]
            let target = if state.Role = CapitalFlight.Escort then CapitalFlight.allyPosition state else world.Player.Position
            if Vec3.distance gun target < 470.0 then
                let direction = Vec3.normalize (target - gun)
                let q = Quat.lookRotation direction Vec3.unitY
                let p = gun + direction * CapitalFlight.muzzleReach
                let v = direction * 385.0
                if LaserPool.spawn world.Lasers p.X p.Y p.Z v.X v.Y v.Z q.X q.Y q.Z q.W 4.0 Team.Enemy then
                    LaserPool.tag world.Lasers CombatVfx.OwnerBattery
                    world.Lasers.ShotEffect.[world.Lasers.Count - 1] <- byte ShipBreakup.Cause.Battery
                    Effects.muzzleFlash world p.X p.Y p.Z 12.0 false
                    world.Events.Add(CapitalGunFired p)
                state.NextGun <- 1-i
                state.Volley <- if state.Guns.[1-i] > 0.0 then 2.6 else 4.2

    let separate (ship: Ship) =
        let offset = ship.Position - CapitalFlight.position
        let reach = CapitalFlight.reach + ship.Radius
        if Vec3.lengthSq offset < reach * reach then
            for center,half in CapitalFlight.plates do
                let local = ship.Position - CapitalFlight.position - center
                let x,y,z = half.X + ship.Radius - abs local.X, half.Y + ship.Radius - abs local.Y, half.Z + ship.Radius - abs local.Z
                if min x (min y z) > 0.0 then
                    let side v = if v < 0.0 then -1.0 else 1.0
                    let depth,normal =
                        if x <= y && x <= z then x, Vec3(side local.X,0.0,0.0)
                        elif y <= z then y, Vec3(0.0,side local.Y,0.0)
                        else z, Vec3(0.0,0.0,side local.Z)
                    ship.Position <- ship.Position + normal * depth
                    ship.Velocity <- ship.Velocity - normal * min 0.0 (Vec3.dot ship.Velocity normal)

[<RequireQualifiedAccess>]
module BeamCombat =
    /// Gleiche Deckung wie bei Bolzen, aber ohne Schaden am Hindernis.
    let clear (world: World) (a: Vec3) (b: Vec3) =
        let field = world.Asteroids
        let d = field.Data
        let mutable i = 0
        let mutable visible = StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z > 1.0
        while visible && i < field.Count do
            let k = i * AsteroidField.Stride
            visible <- Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                           (float d.[k]) (float d.[k+1]) (float d.[k+2]) (float d.[k+6]) < 0.0
            i <- i + 1
        visible

    let private track (world: World) beam (mount: Vec3) dt =
        let target = world.Player
        let offset = target.Position - mount
        let distance = Vec3.length offset
        let p = beam.Profile
        let mutable strength = 0.0
        if target.Alive && Beam.inCone beam offset distance then
            let a, b = beam.Emitter, target.Position
            let t = Collision.segmentObb target a.X a.Y a.Z b.X b.Y b.Z 0.0
            let impact = Vec3.lerp a b (if t >= 0.0 then t else 1.0)
            if clear world a impact then
                beam.Impact <- impact
                strength <- Beam.power p distance
        let exposure = Beam.advance beam strength dt
        if exposure > 0.0 then
            world.Events.Add(PlayerHitFrom(Vec3.normalize (beam.Emitter - target.Position)))
            Damage.hitShipFrom world target (Beam.damage p target.Shield exposure) false ShipBreakup.Cause.Beam offset

    let ship (world: World) (source: Ship) beam dt =
        if not source.Alive || not beam.Trigger then
            Beam.advance beam 0.0 dt |> ignore
        else
            // Der Kegel steht beim ersten Aufglühen fest. Nachdrehen des Schiffs
            // verschiebt ihn erst beim nächsten Ladevorgang.
            if beam.Charge <= 0.0 then beam.Axis <- Quat.forward source.Rotation
            beam.Emitter <- source.Position + Quat.rotateVec3 source.Rotation source.GunRight
            track world beam source.Position dt

    /// Die erste intakte Batterie richtet sich vor dem Aufglühen aus. Danach kann
    /// der Pilot ihren Kegel verlassen, auch wenn der Laserturm weiter nachführt.
    let cruiser (world: World) (state: CapitalFlightState) dt =
        let beam = world.CruiserBeam
        let index = if state.Guns.[0] > 0.0 then 0 else 1
        let gun = CapitalFlight.position + CapitalFlight.gunOffsets.[index]
        let offset = world.Player.Position - gun
        if state.Guns.[index] <= 0.0 || offset.Z <= 0.0 then
            Beam.advance beam 0.0 dt |> ignore
        else
            if beam.Charge > 0.0 && Vec3.distance gun beam.Emitter > CapitalFlight.muzzleReach + 0.1 then
                Beam.interrupt beam
            if beam.Charge <= 0.0 then
                beam.Axis <- Vec3.normalize offset
                beam.Emitter <- gun + beam.Axis * CapitalFlight.muzzleReach
            track world beam gun dt

    let reflect (world: World) =
        let mutable count = 0
        let cancel beam =
            if beam.Firing then
                Beam.interrupt beam
                count <- count + 1
        for ship in world.Enemies do
            if ship.Alive then ship.Beam |> Option.iter cancel
        cancel world.CruiserBeam
        count

/// Die Gegner eines Schiffs, gleich auf welcher Seite es steht, und Schaden ohne Bolzen.
[<RequireQualifiedAccess>]
module Foes =
    /// Plätze der Gegner: für die eigene Seite die Gegnerliste, für die Gegenseite Spieler und Flügelmann.
    let count (world: World) (ship: Ship) = if ship.Team = Team.Enemy then 2 else world.Enemies.Length

    /// Der lebende Gegner auf Platz `i`.
    let at (world: World) (ship: Ship) i : Ship option =
        let other =
            if i < 0 || i >= count world ship then None
            elif ship.Team <> Team.Enemy then Some world.Enemies.[i]
            elif i = 0 then Some world.Player
            else world.Wingman
        match other with
        | Some target when target.Alive -> other
        | _ -> None

    /// Schaden von `ship` an einem Schiff, mit Richtung für Anzeige und Wrack.
    let strikeWith (world: World) (ship: Ship) (target: Ship) amount pierces cause =
        let offset = target.Position - ship.Position
        if obj.ReferenceEquals(target, world.Player) then world.Events.Add(PlayerHitFrom(Vec3.normalize (-offset)))
        match world.LaserTrial with
        | Some trial -> trial.Hit ship.Team amount
        | None -> ()
        Damage.hitShipFrom world target amount pierces cause offset

    let strike world ship target amount cause = strikeWith world ship target amount false cause
