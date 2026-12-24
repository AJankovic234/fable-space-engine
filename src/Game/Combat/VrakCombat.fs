namespace SpaceEngine

open System

/// Speichel, Sprung, Kapselraub und leere Schiffe der Vrak-Ghulath in der Welt. Die Regeln und
/// Werte stehen in `VrakSystems`. Alles wirkt für beide Seiten, also auch im Gefechtslabor.
[<RequireQualifiedAccess>]
module VrakCombat =
    let private power (ship: Ship) = ship.LaserDamage * (if ship.Overdrive > 0.0 then 1.3 else 1.0)

    let private observe (world: World) (ship: Ship) =
        match world.LaserTrial with
        | Some trial -> trial.Fired ship.Team 1
        | None -> ()

    /// Gallegelbe Spritzer an einem Einschlag.
    let private spatter (world: World) (p: Vec3) (v: Vec3) count speed =
        Effects.burst world ParticleKind.Glow count p.X p.Y p.Z v.X v.Y v.Z 0.4 (0.25 * speed) speed 0.25 0.65 0.16 0.42 0.95 1.10 0.10

    /// Ein Klumpen hat getroffen und bleibt kleben.
    let splash (world: World) (target: Ship) (point: Vec3) damage =
        if target.Alive then
            VrakSystems.soak target.Juice (Quat.rotateVec3 (Quat.conjugate target.Rotation) (point - target.Position)) damage
            spatter world point target.Velocity 7 14.0

    /// Die Säure frisst weiter, tötet aber nicht.
    let corrode (world: World) (ship: Ship) dt =
        let due = VrakSystems.tick ship.Juice dt
        if due > 0.0 && ship.Alive then
            let amount = min due (ship.Shield + ship.Hull - ship.MaxHull * VrakSystems.husked)
            if amount > 0.0 then
                let before = ship.Hull + ship.Shield
                Damage.hitShip world ship amount false
                match world.LaserTrial with
                | Some trial ->
                    let side = if ship.Team = Team.Enemy then Team.Player else Team.Enemy
                    trial.Fired side 1
                    trial.Hit side (max 0.0 (before - (ship.Hull + ship.Shield)))
                | None -> ()

    /// Ob der Rüssel dieser Raubwanze bei dem Schiff durchkommt.
    let ripe (ship: Ship) (prey: Ship) =
        VrakSystems.ripe prey.Juice prey.Hull prey.MaxHull prey.Shield (power ship)

    let ripeness (ship: Ship) (prey: Ship) =
        VrakSystems.ripeness prey.Juice prey.Hull prey.MaxHull prey.Shield prey.MaxShield (power ship)

    /// Freier Weg für das ganze Schiff. Mit Sprungtempo gegen einen Felsen wäre tödlich.
    let private open' (world: World) (ship: Ship) (goal: Vec3) =
        let a, b = ship.Position, goal
        let field = world.Asteroids
        let mutable free =
            StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z > 1.0
        let mutable i = 0
        while free && i < field.Count do
            let o = i * AsteroidField.Stride
            free <-
                Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                    (float field.Data.[o]) (float field.Data.[o + 1]) (float field.Data.[o + 2]) (float field.Data.[o + 6] + ship.Radius) < 0.0
            i <- i + 1
        free

    /// Antwort von `quarry`, wenn Beute da wäre, aber ein Fels oder eine Station im Weg liegt.
    [<Literal>]
    let Blocked = -2

    /// Beute, die der Sprung annimmt: nah und vor der Nase. Das erfasste Ziel geht vor, dann mürbe Beute.
    /// Ohne Beute kommt -1, bei versperrtem Weg `Blocked`.
    let quarry (world: World) (ship: Ship) favored =
        let forward = Quat.forward ship.Rotation
        let mutable best = -1
        let mutable value = -infinity
        let mutable blocked = false
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other ->
                let delta = other.Position - ship.Position
                let distance = Vec3.length delta
                if distance < VrakSystems.leapRange + other.Radius && Vec3.dot delta forward > VrakSystems.leapCone * distance then
                    let worth = (if i = favored then 4.0 else 0.0) + (if ripe ship other then 2.0 else 0.0) - distance / VrakSystems.leapRange
                    if worth > value then
                        if open' world ship other.Position then
                            value <- worth
                            best <- i
                        else blocked <- true
            | None -> ()
        if best < 0 && blocked then Blocked else best

    /// Hier sitzt sie: bäuchlings auf dem Rücken der Beute, den Rüssel über dem Cockpit.
    let private saddle (ship: Ship) (prey: Ship) =
        prey.ObbCenter + Vec3(0.0, prey.ObbHalf.Y * 0.75 + 1.35, max 0.4 (ship.ObbHalf.Z - 0.35 * prey.ObbHalf.Z))

    /// Dort bricht der Rüssel das Cockpit auf, im System der Beute.
    let wound (prey: Ship) =
        prey.ObbCenter + Vec3(0.0, prey.ObbHalf.Y * 0.75 - 0.45, -0.10 - 0.35 * prey.ObbHalf.Z)

    let private pounce (world: World) (ship: Ship) (state: VrakSystems.State) =
        let index = quarry world ship state.Favored
        if index >= 0 && state.Rest <= 0.0 then
            state.Stage <- VrakSystems.Leaping
            state.Clock <- 0.0
            state.Prey <- index
            world.Events.Add(Pounced(ship.Team, ship.Position))

    /// Der Sprung: Das ganze Schiff schießt auf die Beute zu und dreht sich zu ihr hin.
    let private leap (world: World) (ship: Ship) (state: VrakSystems.State) (prey: Ship) dt =
        let seat = prey.Position + Quat.rotateVec3 prey.Rotation (saddle ship prey)
        let gap = seat - ship.Position
        let distance = Vec3.length gap
        let step = VrakSystems.leapSpeed * dt
        prey.Juice.Stalked <- 0.1
        if distance <= step + 2.5 then
            state.Clock <- 0.0
            state.Offset <- Quat.rotateVec3 (Quat.conjugate prey.Rotation) (ship.Position - prey.Position)
            // Der Rüssel trifft. Harte Beute bekommt nur den Stich.
            let point = prey.Position + Quat.rotateVec3 prey.Rotation (prey.ObbCenter + Vec3(0.0, prey.ObbHalf.Y, 0.0))
            let soft = ripe ship prey || VrakSystems.fatal prey.Juice prey.Hull prey.Shield (power ship)
            world.Events.Add(Pierced(ship.Team, point, soft))
            if not soft then
                VrakSystems.soak prey.Juice (Quat.rotateVec3 (Quat.conjugate prey.Rotation) (point - prey.Position)) (power ship)
                prey.Juice.Soft <- min 1.0 (prey.Juice.Soft + VrakSystems.stabSoak)
                observe world ship
                if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                Foes.strikeWith world ship prey (power ship * VrakSystems.stab) true ShipBreakup.Cause.Rostrum
                spatter world point prey.Velocity 12 20.0
            if not prey.Alive then VrakSystems.release state VrakSystems.caught
            elif soft || ripe ship prey then
                state.Stage <- VrakSystems.Pulling
                state.Span <- VrakSystems.pullTime prey.Radius
                prey.Juice.Shaken <- 0.0
                prey.Velocity <- prey.Velocity * 0.7
            else
                // Sie prallt ab und springt über das Ziel hinweg.
                let up = Quat.up prey.Rotation
                ship.Velocity <- prey.Velocity + up * 34.0 + Quat.forward ship.Rotation * 26.0
                VrakSystems.release state VrakSystems.missed
        elif state.Clock >= VrakSystems.leapTime then
            ship.Velocity <- ship.Velocity * 0.5
            VrakSystems.release state VrakSystems.missed
        else
            let course = gap * (1.0 / distance)
            ship.Velocity <- prey.Velocity + course * VrakSystems.leapSpeed
            // Die Flugphysik hat das Schiff schon mit der alten Geschwindigkeit bewegt.
            ship.Position <- ship.PrevPosition + ship.Velocity * dt
            ship.Rotation <- Quat.slerp ship.Rotation (Quat.lookRotation course (Quat.up ship.Rotation)) (min 1.0 (dt * 7.0))

    /// Die Kapsel ist heraus: Sie kommt auf den Rücken, das Schiff bleibt leer zurück.
    let private strip (ship: Ship) (state: VrakSystems.State) (prey: Ship) (drift: Vec3) =
        let side = if state.Taken % 2 = 0 then 1.0 else -1.0
        let local = wound prey
        let up = Quat.up prey.Rotation
        VrakSystems.capture state prey.MaxHull (prey.Position + Quat.rotateVec3 prey.Rotation local + up * 0.8) prey.Rotation
            (drift + up * 7.0) (Vec3(0.9, 0.3 * side, 1.4 * side)) |> ignore
        // Antrieb und Lebenserhaltung sind aus, es trudelt nur noch.
        VrakSystems.abandon state prey.Juice.Skin (2.0 * max prey.ObbHalf.X prey.ObbHalf.Z) prey.Radius local
            prey.Position prey.Rotation (drift * 0.6) (Vec3(0.14, 0.09 * side, 0.32 * side)) |> ignore
        state.Stores <- min VrakSystems.largestPlunder (state.Stores + VrakSystems.plunder prey.Radius)

    /// Sie sitzt auf dem Rücken der Beute und zieht an der Kapsel. Der Gegner fliegt noch, aber nicht
    /// mehr lange.
    let private pull (world: World) (ship: Ship) (state: VrakSystems.State) (prey: Ship) dt =
        let juice = prey.Juice
        juice.Stalked <- 0.1
        juice.Numb <- 0.1
        juice.Shaken <- juice.Shaken + (if Flight.assistedPilot prey then abs prey.RollRate * dt else 0.0)
        let settle = min 1.0 (state.Clock / 0.22)
        let settle = settle * settle * (3.0 - 2.0 * settle)
        let offset = Vec3.lerp state.Offset (saddle ship prey) settle
        ship.Position <- prey.Position + Quat.rotateVec3 prey.Rotation offset
        ship.Velocity <- prey.Velocity
        ship.Rotation <- Quat.slerp ship.Rotation prey.Rotation (min 1.0 (dt * 9.0))
        if juice.Shaken >= VrakSystems.shakeRoll then
            juice.Stalked <- 0.0
            juice.Numb <- 0.0
            ship.Velocity <- prey.Velocity + Quat.up prey.Rotation * 40.0
            world.Events.Add(ShakenOff(prey.Team, prey.Position))
            VrakSystems.release state VrakSystems.missed
        elif state.Clock >= state.Span then
            let drift = prey.Velocity
            let crewed = juice.Crewed
            // Nur ein Schiff mit Besatzung bleibt leer zurück. Eine Drohne platzt wie sonst auch.
            juice.Hollow <- crewed
            juice.Stalked <- 0.0
            juice.Numb <- 0.0
            observe world ship
            if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
            Foes.strikeWith world ship prey (prey.Hull + prey.Shield + 1.0) true ShipBreakup.Cause.Rostrum
            if not prey.Alive && crewed then
                strip ship state prey drift
                world.Events.Add(PodTaken(ship.Team, prey.Position))
            juice.Hollow <- juice.Hollow && not prey.Alive
            ship.Velocity <- drift + Quat.up ship.Rotation * 14.0 + Quat.forward ship.Rotation * 30.0
            VrakSystems.release state VrakSystems.caught

    /// Über ihrem Rücken lässt der Faden das leere Schiff los.
    let private crest = Vec3(0.0, 5.0, -2.0)

    /// Schießt einen Faden in das nächste leere Schiff und reißt es heran.
    let private fling (world: World) (ship: Ship) (state: VrakSystems.State) =
        match VrakSystems.throwable state ship.Position with
        | Some husk when state.Pause <= 0.0 ->
            husk.Stage <- VrakSystems.Fetched
            husk.Clock <- 0.0
            husk.Hooked <- husk.Position - ship.Position
            husk.Whip <- VrakSystems.whipTime (Vec3.length husk.Hooked)
            husk.Spin <- Vec3(3.4, 1.0, 2.0)
            state.Pause <- VrakSystems.flingPause + husk.Whip
            observe world ship
            world.Events.Add(HuskFlung(ship.Team, ship.Position))
        | _ -> ()

    let private shatter (world: World) (team: Team) (husk: VrakSystems.Husk) (p: Vec3) (v: Vec3) =
        husk.Stage <- VrakSystems.Gone
        Effects.burst world ParticleKind.Debris 14 p.X p.Y p.Z v.X v.Y v.Z 0.8 4.0 19.0 0.8 1.9 0.18 0.55 0.20 0.18 0.16
        Effects.sparks world p.X p.Y p.Z 10 1.3 0.9 0.35
        world.Events.Add(HuskBroken(team, p))

    /// Ein geschleudertes Schiff lenkt leicht zur Beute und zerschellt am ersten Hindernis.
    let private hurl (world: World) (ship: Ship) (state: VrakSystems.State) (husk: VrakSystems.Husk) dt =
        let speed = max 1.0 (Vec3.length husk.Velocity)
        let mutable best = VrakSystems.flingCone
        let mutable wanted = Vec3.zero
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other ->
                let relative = other.Position + Quat.rotateVec3 other.Rotation other.ObbCenter - husk.Position
                let distance = Vec3.length relative
                if distance > 1.0 && distance < VrakSystems.flingRange then
                    let ahead = Vec3.normalize (relative + other.Velocity * (distance / speed))
                    let along = Vec3.dot ahead (husk.Velocity * (1.0 / speed))
                    let value = along + (if i = state.Favored then 1.0 else 0.0)
                    if along > VrakSystems.flingCone && value > best then
                        best <- value
                        wanted <- ahead * speed
            | None -> ()
        if Vec3.lengthSq wanted > 0.0 then
            husk.Velocity <- husk.Velocity + (wanted - husk.Velocity) * min 1.0 (dt * VrakSystems.flingTurn)
        let a = husk.Position
        let b = Vec3.mulAdd a husk.Velocity dt
        let mutable first = 2.0
        let mutable prey = -1
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other ->
                let t = Collision.segmentObb other a.X a.Y a.Z b.X b.Y b.Z VrakSystems.flingWidth
                if t >= 0.0 && t < first then
                    first <- t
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
                prey <- -1
        let mutable part = -2
        match world.Customs with
        | Some capital ->
            let struct (t, hit) = CapitalCombat.trace capital (ship.Team = Team.Player) a b
            if t < first then
                first <- t
                prey <- -1
                part <- hit
        | None -> ()
        let wall = StationCollision.laserHitAt (StationCollision.forSector world.SectorIndex) world.Time a.X a.Y a.Z b.X b.Y b.Z
        husk.Flown <- husk.Flown + VrakSystems.flingSpeed * dt
        if wall <= 1.0 && wall <= first then shatter world ship.Team husk a Vec3.zero
        elif first <= 1.0 then
            let point = Vec3.lerp a b first
            let amount = power ship * VrakSystems.flingDamage
            match Foes.at world ship prey with
            | Some target ->
                Effects.ring world point.X point.Y point.Z target.Velocity.X target.Velocity.Y target.Velocity.Z 0.0 0.0 0.0 0.36 (target.Radius * 1.3) 1.1 0.9 0.3
                shatter world ship.Team husk point (target.Velocity * 0.5)
                target.Velocity <- target.Velocity + husk.Velocity * 0.10
                if ship.Team = Team.Player then world.PlayerLaserHits <- world.PlayerLaserHits + 1
                Foes.strike world ship target amount ShipBreakup.Cause.Husk
            | None ->
                if part <> -2 then CapitalCombat.hit world world.Customs.Value part amount point
                shatter world ship.Team husk point Vec3.zero
        elif husk.Flown >= VrakSystems.flingRange then
            husk.Stage <- VrakSystems.Adrift
            husk.Clock <- 0.0
            husk.Velocity <- husk.Velocity * 0.25
        else husk.Position <- b

    /// Das Harz ist gebrochen: Die Kapsel treibt frei davon, der Mensch darin lebt.
    let private free (world: World) (ship: Ship) (pod: VrakSystems.Pod) =
        let p = pod.Position
        let up = Quat.up ship.Rotation
        let side = float (sign ShipHardpoints.vrakBack.[pod.Seat].X)
        VrakSystems.unseat pod VrakSystems.Adrift
        pod.Rotation <- ship.Rotation
        pod.Velocity <- ship.Velocity * 0.6 + up * 9.0 + Quat.right ship.Rotation * (4.0 * side)
        pod.Spin <- Vec3(0.5, 0.2 * side, 0.8 * side)
        Effects.sparks world p.X p.Y p.Z 5 1.1 0.8 0.3
        spatter world p (ship.Velocity * 0.6) 8 9.0
        world.Events.Add(PodFreed(ship.Team, p))

    /// Fliegt ein Gegner der Raubwanze dicht an einer freien Kapsel vorbei, ist der Mensch gerettet.
    let private rescue (world: World) (ship: Ship) (pod: VrakSystems.Pod) =
        for i in 0 .. Foes.count world ship - 1 do
            match Foes.at world ship i with
            | Some other when pod.Stage = VrakSystems.Adrift && Vec3.distance other.Position pod.Position < VrakSystems.rescueRange + other.Radius ->
                pod.Stage <- VrakSystems.Gone
                world.Events.Add(PodRescued(other.Team, pod.Position))
            | _ -> ()

    /// Kapseln und leere Schiffe einen Schritt weiter, am Rücken, am Faden und draußen.
    let private carry (world: World) (ship: Ship) (state: VrakSystems.State) dt =
        for pod in state.Pod do
            pod.PrevPosition <- pod.Position
            if pod.Stage <> VrakSystems.Gone then
                pod.Clock <- pod.Clock + dt
                if pod.Stage = VrakSystems.Worn then
                    pod.Position <- ship.Position + Quat.rotateVec3 ship.Rotation ShipHardpoints.vrakBack.[pod.Seat]
                else
                    pod.Rotation <- Quat.integrateLocal pod.Rotation pod.Spin.X pod.Spin.Y pod.Spin.Z dt
                    pod.Position <- Vec3.mulAdd pod.Position pod.Velocity dt
                    if pod.Stage = VrakSystems.Adrift then
                        let speed = Vec3.length pod.Velocity
                        if speed > VrakSystems.driftSpeed then
                            pod.Velocity <- pod.Velocity * max (VrakSystems.driftSpeed / speed) (1.0 - VrakSystems.podBrake * dt)
                match pod.Stage with
                | VrakSystems.Adrift when pod.Clock >= VrakSystems.driftTime -> pod.Stage <- VrakSystems.Gone
                | VrakSystems.Adrift when pod.Clock >= VrakSystems.rescueDelay -> rescue world ship pod
                | VrakSystems.Stowed when pod.Clock >= VrakSystems.stowTime -> pod.Stage <- VrakSystems.Gone
                | VrakSystems.Fetched when pod.Clock >= VrakSystems.fetchTime ->
                    pod.Stage <- VrakSystems.Worn
                    world.Events.Add(PodSeated(ship.Team, ship.Position))
                | _ -> ()
        if state.Broken <> 0 then
            for seat in 0 .. VrakSystems.Seats - 1 do
                if state.Broken &&& (1 <<< seat) <> 0 then VrakSystems.seated state seat |> Option.iter (free world ship)
            state.Broken <- 0
        for husk in state.Husk do
            husk.PrevPosition <- husk.Position
            if husk.Stage <> VrakSystems.Gone then
                husk.Clock <- husk.Clock + dt
                husk.Rotation <- Quat.integrateLocal husk.Rotation husk.Spin.X husk.Spin.Y husk.Spin.Z dt
                match husk.Stage with
                | VrakSystems.Fetched when husk.Clock < husk.Whip ->
                    let k = husk.Clock / husk.Whip
                    husk.Position <- ship.Position + Vec3.lerp husk.Hooked (Quat.rotateVec3 ship.Rotation crest) (k * k)
                | VrakSystems.Fetched ->
                    husk.Stage <- VrakSystems.Flung
                    husk.Position <- ship.Position + Quat.rotateVec3 ship.Rotation crest
                    husk.Velocity <- Quat.forward ship.Rotation * VrakSystems.flingSpeed + ship.Velocity
                    husk.Clock <- 0.0
                    husk.Flown <- 0.0
                | VrakSystems.Flung -> hurl world ship state husk dt
                | _ ->
                    husk.Position <- Vec3.mulAdd husk.Position husk.Velocity dt
                    if husk.Clock >= VrakSystems.driftTime then husk.Stage <- VrakSystems.Gone

    /// Ein Physikschritt der Raubwanze.
    let update (world: World) (ship: Ship) dt =
        match ship.Vrak with
        | Some state ->
            if not ship.Alive then
                VrakSystems.release state 0.0
                state.Stores <- 0.0
                state.Broken <- 0
                // Wer auf ihrem Rücken klebte, kommt frei.
                for pod in state.Pod do
                    if pod.Stage = VrakSystems.Worn || pod.Stage = VrakSystems.Fetched then free world ship pod
                for husk in state.Husk do
                    if husk.Stage = VrakSystems.Fetched then husk.Stage <- VrakSystems.Adrift
            else
                state.Rest <- max 0.0 (state.Rest - dt)
                state.Pause <- max 0.0 (state.Pause - dt)
                state.Grace <- max 0.0 (state.Grace - dt)
                state.Clock <- state.Clock + dt
                if state.Stage = VrakSystems.Ready then
                    if state.Fling then fling world ship state
                    elif state.Pounce then pounce world ship state
                if state.Stage <> VrakSystems.Ready then
                    match Foes.at world ship state.Prey with
                    | Some prey when state.Stage = VrakSystems.Leaping -> leap world ship state prey dt
                    | Some prey -> pull world ship state prey dt
                    // Die Beute ist vorher gestorben. Tote geben nichts her.
                    | None -> VrakSystems.release state VrakSystems.caught
                if state.Stores > 0.0 && ship.Hull < ship.MaxHull then
                    ship.Hull <- min ship.MaxHull (ship.Hull + ship.MaxHull * VrakSystems.mend state dt)
                elif state.Stores > 0.0 then state.Stores <- max 0.0 (state.Stores - VrakSystems.mending * 0.25 * dt)
            carry world ship state dt
            state.Pounce <- false
            state.Fling <- false
        | None -> ()

    /// Im Sprung, am Rücken der Beute und kurz danach stößt die Raubwanze mit keinem Schiff zusammen.
    let clinging (a: Ship) (b: Ship) =
        let slips (ship: Ship) =
            match ship.Vrak with
            | Some state -> VrakSystems.busy state || state.Grace > 0.0
            | None -> false
        slips a || slips b
