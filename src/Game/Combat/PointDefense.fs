namespace SpaceEngine

/// Eigenständige Nahabwehr. Die kleinen Lafetten haben weder ein Schiff als
/// Ziel noch Zugriff auf den Pool der Hauptwaffe oder den ihrer Flugkörper.
[<RequireQualifiedAccess>]
module PointDefense =
    let sockets (ship: Ship) =
        if ship.IsDaaFrigate then ShipHardpoints.daaDefense
        elif ship.IsRaupe then ShipHardpoints.raupeDefense
        elif ship.Mhor.IsSome then ShipHardpoints.mhorDefense
        else Array.empty

    let private speed = CombatCore.boltSpeed CombatCore.standardLaser (ShipCatalog.boltSpeedMultiplier ShipCatalog.ChenChen)
    let private interval = ShipCatalog.fireInterval ShipCatalog.ChenChen
    [<Literal>]
    let Reach = 135.0
    [<Literal>]
    let Barrel = 0.51

    type Round =
        { Target: HomingMissile
          LaunchId: int
          Velocity: Vec3
          mutable Position: Vec3
          mutable Age: float }

    type Gun =
        { mutable Aim: Quat
          mutable LastShot: float
          mutable Target: HomingMissile option
          Rounds: ResizeArray<Round> }

    let create () =
        Array.init 2 (fun _ ->
            { Aim = Quat.identity; LastShot = -1.0; Target = None; Rounds = ResizeArray(3) })

    let reset (guns: Gun[]) =
        for g in guns do
            g.Target <- None
            g.LastShot <- -1.0
            g.Aim <- Quat.identity
            g.Rounds.Clear()

    let private clear (world: World) (a: Vec3) (b: Vec3) =
        Turret.clearShot world a b &&
        StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex)
            world.Time a.X a.Y a.Z b.X b.Y b.Z > 1.0

    // Der zerlegte Flugkörper glüht kurz auf. Die Splitter behalten einen
    // Teil seines Impulses, ohne den Zufall der Simulation zu verbrauchen.
    let private breakup (world: World) (p: Vec3) (velocity: Vec3) heavy =
        let k = if heavy then 1.0 else 0.65
        let drift = velocity * 0.11
        let emit kind (v: Vec3) life size =
            ParticlePool.spawn world.Particles kind p.X p.Y p.Z v.X v.Y v.Z life (size*k) 2.4 1.2 0.39
        emit ParticleKind.Glow drift 0.17 4.2
        for i in 0 .. 13 do
            let a = float i * 2.39996
            let y = (float i - 6.5)/7.0
            let r = sqrt (1.0 - y*y)
            let axis = Vec3(r*cos a,y,r*sin a)
            emit ParticleKind.Streak (drift + axis*(k*(20.0 + float (i%4)*6.0))) (0.18 + 0.04*float (i%5)) 0.16

    /// Die Munition fliegt nach dem Abschuss ballistisch. Der Test erfolgt
    /// relativ zur zuletzt geflogenen Strecke der Rakete, auch bei 120 Hz.
    let private advance world gun dt =
        let mutable kills = 0
        for i = gun.Rounds.Count-1 downto 0 do
            let r = gun.Rounds.[i]
            let m = r.Target
            let finish = r.Position + r.Velocity*dt
            if not m.Alive || r.LaunchId <> m.LaunchId || r.Age >= 0.23 then
                gun.Rounds.RemoveAt i
            else
                let a = r.Position - m.PrevPosition
                let b = finish - m.Position
                let heavy = m.Profile.Effect = ShipBreakup.Cause.Torpedo
                let radius = if heavy then 1.25 else 0.84
                let t = Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z 0.0 0.0 0.0 radius
                let endPoint = if t >= 0.0 then Vec3.lerp r.Position finish t else finish
                if not (clear world r.Position endPoint) then gun.Rounds.RemoveAt i
                elif t >= 0.0 then
                    gun.Rounds.RemoveAt i
                    m.DefenseHits <- m.DefenseHits + 1
                    if m.DefenseHits >= (if heavy then 4 else 2) then
                        m.Alive <- false
                        kills <- kills + 1
                        breakup world endPoint m.Velocity heavy
                        world.Events.Add(Intercepted(endPoint,heavy))
                    // Rein optisch. Die Treffer ändern keinen Welt-Zufall.
                    Effects.ring world endPoint.X endPoint.Y endPoint.Z 0.0 0.0 0.0 0.0 0.0 0.0
                        (if m.Alive then 0.09 else 0.28) (if m.Alive then 1.2 else 6.5) 1.7 0.86 0.27
                else
                    r.Position <- finish
                    r.Age <- r.Age+dt
        kills

    /// Der Aufrufer reicht ausschließlich feindliche, noch auf diesen Piloten
    /// aufgeschaltete Suchköpfe ein. Jede Seite schützt ihren eigenen Halbraum.
    let update (world: World) (ship: Ship) (guns: Gun[]) (incoming: HomingMissile[]) dt =
        let mounts = sockets ship
        let mutable kills = 0
        if not ship.Alive || mounts.Length = 0 then
            if guns.[0].LastShot >= 0.0 || guns.[1].LastShot >= 0.0 then reset guns
        else
            let inverse = Quat.conjugate ship.Rotation
            for i in 0 .. mounts.Length-1 do
                let g = guns.[i]
                kills <- kills + advance world g dt
                let origin = ship.Position + Quat.rotateVec3 ship.Rotation mounts.[i]
                let sign = if i = 0 then -1.0 else 1.0
                let mutable best = infinity
                let mutable aim = Vec3(sign*0.32,0.1,-1.0)
                g.Target <- None
                for m in incoming do
                    if m.Alive && m.Decoy.IsNone && m.Age >= m.Profile.LaunchDelay then
                        let d = m.Position - origin
                        let v = m.Velocity - ship.Velocity
                        if Vec3.lengthSq d <= Reach*Reach && Vec3.dot d v < 0.0 then
                            let t = Ballistics.interceptTime d.X d.Y d.Z v.X v.Y v.Z speed
                            // Die Rakete integriert mit der mittleren Geschwindigkeit.
                            // Die Differenz zur Endgeschwindigkeit liefert ½·a·dt.
                            // Kurven und Anlauf des Motors nur kurz fortschreiben.
                            let dv = m.Velocity - (m.Position - m.PrevPosition) / dt
                            let lead = d + v*t + dv*(t * min 0.1 t / dt)
                            let local = Quat.rotateVec3 inverse (Vec3.normalize lead)
                            let axis = if i = 0 then FlightSystems.Part.Port else FlightSystems.Part.Starboard
                            let eta = Vec3.lengthSq d / max 1.0 (-Vec3.dot d v)
                            if t > 0.0 && eta < best && local.X*sign >= -0.035 && local.Y >= -0.075
                               && not (FlightSystems.down ship.Systems axis) && clear world origin (origin+lead) then
                                best <- eta
                                aim <- local
                                g.Target <- Some m
                let desired = Quat.lookRotation aim Vec3.up
                // Begrenzte Winkelgeschwindigkeit statt einer Dämpfung, die
                // beim Rollen ständig hinter der Vorhalteposition zurückbleibt.
                let angle = 2.0 * acos (min 1.0 (abs (Quat.dot g.Aim desired)))
                let turn = dt * (if g.Target.IsSome then 11.0 else 3.0)
                g.Aim <- if angle <= turn then desired else Quat.slerp g.Aim desired (turn/angle)
                match g.Target with
                | Some m when world.Time - g.LastShot >= interval-1e-8 &&
                              Vec3.dot (Quat.forward g.Aim) aim > 0.9998 ->
                    let forward = Quat.forward (ship.Rotation * g.Aim)
                    let muzzle = origin+forward*Barrel
                    g.LastShot <- world.Time
                    g.Rounds.Add { Target=m; LaunchId=m.LaunchId; Position=muzzle; Age=0.0
                                   Velocity=ship.Velocity + forward*speed }
                    world.Events.Add(ChenFired muzzle)
                | _ -> ()
        kills
