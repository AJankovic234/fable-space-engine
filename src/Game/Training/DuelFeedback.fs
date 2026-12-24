namespace SpaceEngine

/// Cues follow the fixed simulation clock. None of the cosmetic effects draws
/// from the AI's random stream or changes the pilot's orientation.
module DuelFeedback =
    type Pass = { Pan: float; Sweep: float; Speed: float; Gain: float }
    type State =
        { mutable Pilot: Team
          mutable Velocity: Vec3
          mutable Lag: Vec3
          mutable Kick: Vec3
          mutable Pass: Pass option
          mutable NextPass: float
          mutable CombatUntil: float
          mutable Radio: string
          mutable RadioUntil: float
          mutable NextFx: float }

    let create (world: World) =
        { Pilot = Team.Player; Velocity = world.Player.Velocity; Lag = Vec3.zero; Kick = Vec3.zero
          Pass = None; NextPass = 0.0; CombatUntil = 0.0; Radio = ""; RadioUntil = 0.0; NextFx = 0.0 }

    let private flyby state (pilot: Ship) (other: Ship) time =
        let delta = other.Position - pilot.Position
        let v = other.Velocity - pilot.Velocity
        let speedSq = Vec3.lengthSq v
        if speedSq > 55.0*55.0 && time >= state.NextPass then
            let eta = -Vec3.dot delta v / speedSq
            if eta > 0.0 && eta <= 0.21 then
                let miss = delta + v * eta
                let range = Vec3.length miss
                if range < 52.0 then
                    let speed = sqrt speedSq
                    let right = Quat.right pilot.Rotation
                    let gain = (1.0 - range/64.0) * min 1.0 (speed/135.0)
                    state.Pass <- Some { Pan = Vec3.dot right miss / max 10.0 range
                                         Sweep = Vec3.dot right v / speed; Speed = speed; Gain = gain }
                    state.NextPass <- time + 1.8

    let private exhaust (world: World) (ship: Ship) =
        if ship.Alive then
            let r = ship.Radius
            let emit kind (local: Vec3) velocity life size red green blue =
                let p = ship.Position + Quat.rotateVec3 ship.Rotation (local*r)
                let v = ship.Velocity * 0.72 + Quat.rotateVec3 ship.Rotation velocity
                ParticlePool.spawn world.Particles kind p.X p.Y p.Z v.X v.Y v.Z life size red green blue
            let yaw = ship.YawRate / max 0.01 ship.MaxYawRate
            let pitch = ship.PitchRate / max 0.01 ship.MaxPitchRate
            if abs yaw > 0.58 || abs pitch > 0.58 then
                let direction = Vec3.normalize (Vec3(yaw, -pitch, 0.0))
                for sign in [-1.0; 1.0] do
                    let side = direction * sign
                    emit ParticleKind.Streak (side*0.36 + Vec3(0.,0.,-0.44*sign)) (side*22.0) 0.10 (r*0.028) 0.42 1.25 1.75
            if ship.Hull < 0.4 * ship.MaxHull then
                let flicker = sin (world.Time*47.0 + r)
                let nozzle = Vec3(0.27, 0.06, 0.48)
                emit ParticleKind.Smoke nozzle (Vec3(flicker,1.0,6.0)) 0.78 (0.36*r) 0.31 0.18 0.12
                emit ParticleKind.Glow nozzle (Vec3(0.,0.,8.0)) 0.16 ((0.24+0.09*flicker)*r) 1.65 0.5 0.09
                if flicker > 0.25 then
                    emit ParticleKind.Streak nozzle (Vec3(13.0*flicker,7.0,21.0)) 0.34 0.11 1.6 0.85 0.25

    let update state (world: World) (pilot: Ship) (hidden: bool[]) (weapons: DuelWeapons.State) dt =
        let time = world.Time
        state.Pass <- None
        if state.Pilot <> pilot.Team then
            state.Pilot <- pilot.Team
            state.Velocity <- pilot.Velocity
            state.Lag <- Vec3.zero
            state.Kick <- Vec3.zero
        let acceleration = (pilot.Velocity - state.Velocity) / max 0.001 dt
        state.Velocity <- pilot.Velocity
        let offset = acceleration * (-1.0 / max 185.0 (Vec3.length acceleration))
        state.Lag <- Vec3.lerp state.Lag offset (1.0 - exp (-8.0*dt))
        state.Kick <- state.Kick * exp (-9.0*dt)
        let mutable close = false
        let mutable tail = false
        for i = 0 to world.Enemies.Length-1 do
            let e = world.Enemies.[i]
            if e.Alive && not hidden.[i] then
                let delta = e.Position - pilot.Position
                let d = Vec3.length delta
                if d < 330.0 then close <- true
                if d < 195.0 && Vec3.dot delta (Quat.forward pilot.Rotation) < -0.65*d &&
                   Vec3.dot delta (Quat.forward e.Rotation) < -0.85*d then tail <- true
                flyby state pilot e time
            let launcher = weapons.Launchers.[i]
            if launcher.Lock > 0.0 || launcher.Shot.Body.Alive then close <- true
        let mutable report = if tail then "An deinem Heck! Ich kann dich decken." else ""
        for event in world.Events do
            match event with
            | PlayerHitFrom direction when pilot.Team = Team.Player -> state.Kick <- direction * -1.0
            | ShipHit (Team.Wingman,_,_,hull,_,_) when hull > 1e-6 -> report <- "Hüllentreffer! Hol ihn mir vom Heck!"
            | EnemyShieldLost (slot,_) when not hidden.[slot] -> report <- sprintf "%s %d ohne Schild. Jetzt!" (DuelHunter.label world.Enemies.[slot]) (slot+1)
            | ShipHit _ | LaserFired _ -> close <- true
            | _ -> ()
        if close then state.CombatUntil <- time + 5.0
        match world.Wingman with
        | Some mate when mate.Alive && world.Player.Alive && report <> "" && time >= state.RadioUntil ->
            state.Radio <- report
            state.RadioUntil <- time + 6.0
        | _ -> ()
        if time >= state.NextFx then
            state.NextFx <- time + 0.04
            exhaust world world.Player
            for e in world.Enemies do exhaust world e
            world.Wingman |> Option.iter (exhaust world)

    let cameraOffset state (camera: Camera) =
        if camera.Mode <> Chase || camera.OpticsActive then Vec3.zero
        else state.Lag * 0.88 + state.Kick * 0.45

    /// A growing cap on the shield ellipsoid follows the ship through a turn.
    let shieldWave (ship: Ship) (scale: Vec3) emit =
        let f = ship.ShieldFlash
        let n = ship.ShieldContact
        if ship.Alive && f > 0.02 && Vec3.lengthSq n > 0.5 then
            let pole = Vec3.normalize (Vec3(n.X/scale.X, n.Y/scale.Y, n.Z/scale.Z))
            let u = Vec3.normalize (Vec3.cross pole (if abs pole.Y < 0.9 then Vec3.unitY else Vec3.unitX))
            let v = Vec3.cross pole u
            let angle = 0.12 + (1.0-f)*1.46
            let center = pole * cos angle
            let radius = sin angle
            for i = 0 to 27 do
                let a = float i * System.Math.PI / 14.0
                let p = center + (u * cos a + v * sin a) * radius
                emit (ship.ObbCenter + Vec3(p.X*scale.X, p.Y*scale.Y, p.Z*scale.Z)) (0.32*f*radius)
