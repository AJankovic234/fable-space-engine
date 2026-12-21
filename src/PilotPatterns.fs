namespace SpaceEngine

/// Sichtbare Gewohnheiten eines einzelnen Gegners. Kein Zugriff auf Eingaben.
module PilotPatterns =
    type Pattern = Quiet | Rush | Strafe | Ranged

    type State =
        { mutable Run: Pattern
          mutable Axis: Vec3
          mutable Duration: float
          mutable Pause: float
          mutable Previous: Pattern
          mutable PreviousAxis: Vec3
          mutable ConfirmedAt: float
          mutable Repeated: bool
          mutable FirstShot: float
          mutable LastShot: float }

    let create () =
        { Run = Quiet; Axis = Vec3.zero; Duration = 0.0; Pause = 0.0
          Previous = Quiet; PreviousAxis = Vec3.zero; ConfirmedAt = 0.0
          Repeated = false; FirstShot = -1.0; LastShot = -1.0 }

    let forget s =
        s.Run <- Quiet
        s.Previous <- Quiet
        s.Duration <- 0.0
        s.Pause <- 0.0
        s.Repeated <- false
        s.FirstShot <- -1.0
        s.LastShot <- -1.0

    // Ein anhaltender Anflug oder Drift zählt einmal. Kurzes Zittern um die
    // Geschwindigkeitsgrenze trennt zwei Bewegungen noch nicht voneinander.
    let private movement s run axis now dt (timing: PilotSkill.Timing) =
        if run = Quiet then
            s.Pause <- s.Pause + dt
            if s.Pause >= 0.30 || s.Duration < timing.Break then
                s.Run <- Quiet
                s.Repeated <- false
        else
            s.Pause <- 0.0
            if s.Run <> run || (run = Strafe && Vec3.dot s.Axis axis < 0.85) then
                // Ein Richtungswechsel ohne Pause unterbricht das Muster.
                // Auch ein einzelner Gegenimpuls darf keine zweite Serie vortäuschen.
                if s.Run <> Quiet then s.Previous <- Quiet
                s.Run <- run
                s.Axis <- axis
                s.Duration <- 0.0
                s.Repeated <- false
            if s.Duration < timing.Break then
                s.Duration <- s.Duration + dt
                if s.Duration >= timing.Break then
                    s.Repeated <-
                        run = s.Previous && now - s.ConfirmedAt < timing.TurnMemory &&
                        (run <> Strafe || Vec3.dot s.PreviousAxis axis >= 0.85)
                    s.Previous <- run
                    s.PreviousAxis <- axis
                    s.ConfirmedAt <- now
        run <> Quiet && s.Repeated && now - s.ConfirmedAt < 2.0

    let private fire s (target: Ship) inRange now dt (timing: PilotSkill.Timing) =
        if not inRange || now - s.LastShot > 1.5 then
            s.FirstShot <- -1.0
            s.LastShot <- -1.0
        let shot = target.LastLaserAt
        if inRange && shot >= 0.0 && shot > s.LastShot && now - shot <= dt + 1e-6 then
            if s.FirstShot < 0.0 then s.FirstShot <- shot
            s.LastShot <- shot
        s.FirstShot >= 0.0 && s.LastShot - s.FirstShot >= timing.Pursuit - 1e-6

    let observe s (target: Ship) line distance now dt timing =
        let v = target.Velocity
        let radial = Vec3.dot v line
        let facing = -Vec3.dot (Quat.forward target.Rotation) line
        let lateral = v - line * radial
        let speedSq = Vec3.lengthSq lateral
        let straight = abs target.YawRate < 0.22 && abs target.PitchRate < 0.22
        let run =
            if straight && facing > 0.88 && radial < -50.0 && speedSq < 0.25 * radial * radial then Rush
            elif straight && speedSq > 25.0 * 25.0 && speedSq > 2.0 * radial * radial then Strafe
            else Quiet
        let axis = if run = Strafe then Vec3.normalize lateral else Vec3.zero
        let repeat = movement s run axis now dt timing
        let distant = fire s target (distance >= 260.0 && facing > 0.9 && radial > -25.0) now dt timing
        if repeat then run elif distant then Ranged else Quiet
