namespace SpaceEngine

/// Lokale Hilfe im Handelsflug. Positionen stammen aus demselben Fahrplan
/// wie die sichtbaren Schiffe, auch außerhalb der Kamera und im Physiktest.
[<RequireQualifiedAccess>]
module FleetDefense =
    type Timers =
        { mutable CoverReady: float
          mutable ReserveReady: float
          mutable VeilReady: float }

    type State =
        { Timers: Timers
          mutable ScanAt: float
          mutable FlashUntil: float
          mutable Origin: Vec3
          mutable Impact: Vec3 }

    let create saved =
        { Timers = defaultArg saved { CoverReady = 0.0; ReserveReady = 0.0; VeilReady = 0.0 }
          ScanAt = 0.0; FlashUntil = 0.0; Origin = Vec3.zero; Impact = Vec3.zero }

    let private flights predicate =
        Traffic.manifests |> Array.map (Array.filter (fun flight -> predicate Traffic.models.[int flight.Class]))

    let private guards = flights Traffic.isFta
    let private observers = flights Traffic.isStealth

    /// Nur echte Trefferbahnen. Relativbewegung, Restflugzeit und verdeckte
    /// Schusslinien berücksichtigen, damit ein Vorbeischuss keine Hilfe kostet.
    let private incoming (world: World) =
        let player, pool = world.Player, world.Lasers
        let d = pool.Data
        let mutable best = -1
        let mutable soonest = 0.32
        for i in 0 .. pool.Count - 1 do
            if pool.Team.[i] = byte Team.Enemy then
                let o = i * LaserPool.Stride
                let t = min soonest (float d.[o+10])
                let x, y, z = float d.[o], float d.[o+1], float d.[o+2]
                let vx, vy, vz = float d.[o+3], float d.[o+4], float d.[o+5]
                let travel = Collision.segmentObb player x y z
                                (x + (vx - player.Velocity.X) * t)
                                (y + (vy - player.Velocity.Y) * t)
                                (z + (vz - player.Velocity.Z) * t) 0.0
                if travel >= 0.0 then
                    let start = Vec3(x, y, z)
                    let hit = t * travel
                    if BeamCombat.clear world start (Vec3(x + vx*hit, y + vy*hit, z + vz*hit)) then
                        best <- i
                        soonest <- hit
        best

    /// Die nächste FTA-Besatzung mit freier Schussbahn deckt den Piloten.
    /// Bei Schildbruch opfert sie auch die eigene Abwehrreserve und fällt
    /// danach länger aus. Kein Beschuss des Gegners und keine Abschussprämie.
    let private cover (world: World) state =
        let clocks = state.Timers
        let emergency = world.Time < clocks.CoverReady
        let ready = not emergency || (world.Player.Shield <= 0.0 && world.Time >= clocks.ReserveReady)
        let patrol = guards.[world.SectorIndex]
        if ready && patrol.Length > 0 && world.Lasers.Count > 0 then
            let bolt = incoming world
            if bolt >= 0 then
                let o = bolt * LaserPool.Stride
                let d = world.Lasers.Data
                let target = Vec3(float d.[o], float d.[o+1], float d.[o+2])
                let mutable nearest = 780.0 * 780.0
                let mutable guard = -1
                for i in 0 .. patrol.Length - 1 do
                    let origin,_ = Traffic.shipPose patrol.[i] world.Time
                    let distance = Vec3.distanceSq origin target
                    if distance < nearest && BeamCombat.clear world origin target then
                        nearest <- distance
                        guard <- i
                        state.Origin <- origin
                if guard >= 0 then
                    LaserPool.kill world.Lasers bolt
                    state.Impact <- target
                    state.FlashUntil <- world.Time + 0.16
                    clocks.CoverReady <- world.Time + (if emergency then 6.0 else 2.4)
                    if emergency then clocks.ReserveReady <- world.Time + 16.0

    /// Kein Funk, keine eigene Salve. Bei akutem Hüllenbruch stört ein naher
    /// Beobachter genau einen anvisierten Anflug, bevor die Salve das Rohr verlässt.
    let private veil (world: World) (brains: AiBrain[]) state =
        let player = world.Player
        let patrol = observers.[world.SectorIndex]
        if patrol.Length > 0 && player.Shield <= 0.0 && player.Hull <= player.MaxHull * 0.3
           && world.Time >= state.Timers.VeilReady && world.Time >= state.FlashUntil then
            let mutable threat = -1
            let mutable danger = 0.0
            for i in 0 .. world.Enemies.Length - 1 do
                let ship, brain = world.Enemies.[i], brains.[i]
                if ship.Alive && brain.State = AiState.Attack && brain.WeaponCharge >= 0.55 then
                    let toPlayer = player.Position - ship.Position
                    let score = ship.LaserDamage * brain.WeaponCharge
                    if score > danger && Vec3.length toPlayer <= (EnemyProfiles.profile brain.Role).AttackRange
                       && Vec3.dot (Quat.forward ship.Rotation) (Vec3.normalize toPlayer) > 0.9
                       && BeamCombat.clear world ship.Position player.Position then
                        threat <- i
                        danger <- score
            if threat >= 0 && patrol |> Array.exists (fun flight ->
                Vec3.distanceSq (fst (Traffic.shipPose flight world.Time)) player.Position < 1150.0 * 1150.0) then
                AI.breakContact brains.[threat] world.Enemies.[threat] player 3.2
                state.Timers.VeilReady <- world.Time + 45.0

    let update (world: World) brains state =
        if world.Player.Alive && world.Time >= state.ScanAt then
            state.ScanAt <- world.Time + AI.ThinkInterval
            cover world state
            veil world brains state
