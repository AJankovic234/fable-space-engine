namespace SpaceEngine

/// Beobachtung pro Pilot und Ziel. Nur sichtbare Flugbewegungen zählen.
module PilotTactics =
    type Style = Classic = 0 | Offensive = 1 | Defensive = 2 | Adaptive = 3
    type Move = Free | Pursue | OpenRange | Cut | Cross | Intercept | CloseGap

    /// Für den kurzen Vorhalt die beobachtete Fahrt beibehalten und die
    /// Drift zur aktuellen Nase wie in Flight.assistedVelocity auslaufen lassen.
    /// Wir kennen weder den nächsten Steuerbefehl noch die künftige Drehung.
    let driftingLead (target: Ship) (linear: Vec3) flight skill =
        let drag = target.DriftDamping
        if flight <= 0.0 || skill < PilotSkill.Regular || drag <= 0.0 || not (Flight.assistedPilot target) then linear
        else
            let t = min 0.65 flight
            // Integral der Geschwindigkeitsänderung bei konstanter Dämpfung.
            let shift = t - (1.0 - exp (-drag * t)) / drag
            let predicted = Quat.forward target.Rotation * Vec3.length target.Velocity
            let weight = if skill >= PilotSkill.Ace then 1.0 else 0.8
            Vec3.mulAdd linear (predicted - target.Velocity) (shift * weight)

    /// Das Ruder braucht einen kleinen Vorsprung vor dem wandernden Visier.
    /// Für die Feuerfreigabe bleibt ausschließlich der Geschossvorhalt gültig.
    let trackingCourse aim relative distance skill =
        if skill < PilotSkill.Regular then aim
        else
            let response = if skill >= PilotSkill.Ace then 0.18 else 0.12
            Vec3.normalize (Vec3.mulAdd aim relative (response / max 80.0 distance))

    type State =
        { mutable Target: Ship option
          Patterns: PilotPatterns.State
          mutable Move: Move
          mutable Until: float
          mutable Ready: float
          mutable Direction: Vec3
          mutable Course: Vec3
          mutable Straight: float
          mutable Turn: int
          mutable Angle: float
          mutable LastTurn: int
          mutable LastAt: float }

    let create () =
        { Target = None; Patterns = PilotPatterns.create (); Move = Free; Until = 0.0; Ready = 0.0; Direction = Vec3.zero
          Course = Vec3.zero; Straight = 0.0; Turn = 0; Angle = 0.0; LastTurn = 0; LastAt = 0.0 }

    let private release s =
        s.Move <- Free
        s.Straight <- 0.0
        s.Turn <- 0
        s.Angle <- 0.0
        s.LastTurn <- 0

    /// Bei Sichtverlust verfällt die Beobachtung, die Manöverpause läuft weiter.
    let forget s =
        release s
        s.Target <- None
        PilotPatterns.forget s.Patterns

    let reset s =
        forget s
        s.Ready <- 0.0

    let private start s now move duration direction =
        s.Move <- move
        s.Direction <- direction
        s.Until <- now + duration
        s.Ready <- s.Until + 3.0
        s.Straight <- 0.0

    /// Zwei getrennte Kurven um je mindestens 25 Grad. Ein Dauerkreis zählt einmal.
    let private observeTurn s (target: Ship) now dt memory =
        let pitch = abs target.PitchRate > abs target.YawRate
        let rate = if pitch then target.PitchRate else target.YawRate
        let turn = if abs rate < 0.22 then 0 else sign rate * (if pitch then 2 else 1)
        if s.Turn <> turn then
            s.Turn <- turn
            s.Angle <- 0.0
        if turn <> 0 && s.Move = Cut && turn <> s.LastTurn then s.Move <- Free
        if turn <> 0 && s.Angle < 0.44 then
            s.Angle <- s.Angle + abs rate * dt
            if s.Angle >= 0.44 then
                if s.LastTurn = turn && now - s.LastAt < memory && now >= s.Ready then
                    let axis = if pitch then Quat.up target.Rotation else -Quat.right target.Rotation
                    start s now Cut 1.45 (axis * float (sign rate))
                s.LastTurn <- turn
                s.LastAt <- now
        turn

    let countering s = s.Move = Cross || s.Move = Intercept || s.Move = CloseGap

    let private contact s style (world: World) (ship: Ship) (target: Ship) distance =
        if style = Style.Classic || not target.Alive || distance < 0.01 ||
           distance > 450.0 * FlightSystems.range ship.Systems ||
           not (BeamCombat.clear world ship.Position target.Position) then
            forget s
            false
        else
            match s.Target with
            | Some old when obj.ReferenceEquals(old,target) -> ()
            | _ ->
                forget s
                s.Target <- Some target
            true

    /// Ein eigenes Ausweichmanöver gibt der Beobachtung keinen Steuerbefehl.
    /// Solange der Gegner sichtbar ist, bleiben seine bisherigen Anflüge bekannt.
    let watch s (world: World) (ship: Ship) (target: Ship) dt skill =
        let delta = target.Position - ship.Position
        let distance = Vec3.length delta
        release s
        if contact s Style.Adaptive world ship target distance then
            PilotPatterns.observe s.Patterns target (delta / distance) distance world.Time dt (PilotSkill.timing skill)
            |> ignore

    let private across (ship: Ship) line side =
        let right = Quat.right ship.Rotation
        let lateral = right - line * Vec3.dot right line
        (if Vec3.lengthSq lateral < 0.01 then Quat.up ship.Rotation else Vec3.normalize lateral) * side

    let observe s style (world: World) (ship: Ship) (target: Ship) side dt skill =
        let delta = target.Position - ship.Position
        let distance = Vec3.length delta
        let now = world.Time
        if contact s style world ship target distance then
            if now >= s.Until then s.Move <- Free
            let line = delta / distance
            let velocity = target.Velocity
            let radial = Vec3.dot velocity line
            let timing = PilotSkill.timing skill
            let pattern =
                if style = Style.Adaptive then PilotPatterns.observe s.Patterns target line distance now dt timing
                else PilotPatterns.Quiet
            match s.Move, pattern with
            | Cross, PilotPatterns.Rush | Intercept, PilotPatterns.Strafe | CloseGap, PilotPatterns.Ranged -> ()
            | _ when countering s -> s.Move <- Free
            | _ -> ()
            let turn = if style = Style.Adaptive then observeTurn s target now dt timing.TurnMemory else 0
            let straight = turn = 0 && abs target.YawRate < 0.22 && abs target.PitchRate < 0.22
            if not straight || abs radial < 22.0 then s.Straight <- 0.0
            else
                let course = Vec3.normalize velocity
                if s.Straight = 0.0 || Vec3.dot course s.Course < 0.97 then
                    s.Course <- course
                    s.Straight <- 0.0
                s.Straight <- s.Straight + dt
            if s.Move = Pursue && (not straight || radial < 12.0 || distance < 85.0) then
                s.Move <- Free
            if now >= s.Ready then
                if pattern = PilotPatterns.Rush && distance > 100.0 then
                    // Den vorhandenen Querimpuls mitnehmen, statt erst abzubremsen.
                    let drift = ship.Velocity - line * Vec3.dot ship.Velocity line
                    let axis = if Vec3.lengthSq drift > 1.0 then Vec3.normalize drift else across ship line side
                    start s now Cross 1.35 (axis + line * 0.3)
                elif pattern = PilotPatterns.Strafe then
                    start s now Intercept 1.45 s.Patterns.Axis
                elif pattern = PilotPatterns.Ranged then
                    start s now CloseGap 2.4 (across ship line side)
                elif style <> Style.Defensive && radial > 22.0 && distance > 125.0 && s.Straight >= timing.Pursuit &&
                     not (style = Style.Adaptive && s.Patterns.LastShot > s.Patterns.FirstShot) then
                    start s now Pursue 2.2 line
                // Einen günstigen eigenen Feuerwinkel bei stabilem Schild ausnutzen.
                elif style <> Style.Offensive && radial < -50.0 && distance < 245.0 &&
                     (not ship.Controls.Fire || ship.Shield <= ship.MaxShield * 0.5) &&
                     s.Straight >= timing.Break && Vec3.dot ship.Velocity line > radial + 12.0 then
                    start s now OpenRange 1.6 (across ship line side - line * 0.45)

    type Order = Turn of Vec3 | Pace of float * bool

    /// Erst einen Vorschlag bilden. Die Entscheidung über Schub und
    /// Feuerfreigabe fällt erst nach der Prüfung höherrangiger Befehle.
    let order s style (ship: Ship) (target: Ship) =
        let delta = target.Position - ship.Position
        let distance = max 0.01 (Vec3.length delta)
        let line = delta / distance
        let ahead = Vec3.dot line (Quat.forward ship.Rotation)
        let pace hold =
            let speed = Vec3.dot target.Velocity line + (distance - hold) * 0.65
            Some (Pace(min 1.0 (max 0.0 (speed / ship.CruiseSpeed)), speed > ship.CruiseSpeed && distance > hold + 60.0))
        match s.Move with
        | Cross | OpenRange -> Some (Turn s.Direction)
        | Intercept -> Some (Turn (delta + s.Direction * 65.0))
        | CloseGap -> Some (Turn (delta + s.Direction * min 95.0 (distance * 0.35)))
        | Cut -> Some (Turn (delta + target.Velocity + s.Direction * 60.0))
        | Pursue when ahead > 0.5 -> pace 78.0
        | Free when s.Target.IsSome && ahead > 0.75 && distance < 280.0 ->
            if style = Style.Offensive then pace 85.0
            elif style = Style.Defensive then pace 205.0
            else None
        | _ -> None

    let apply s style (ship: Ship) target =
        match order s style ship target with
        | Some (Turn course) -> Some course
        | Some (Pace(throttle, boost)) ->
            ship.Controls.Throttle <- throttle
            ship.Controls.Boost <- boost
            None
        | None -> None
