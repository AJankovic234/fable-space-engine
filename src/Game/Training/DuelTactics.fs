namespace SpaceEngine

/// Flugstil der Späher im freien Simulator. Die reguläre KI behält Zielwahl,
/// Feuerfreigabe und Reaktionszeit. Alle Manöver fliegen über ShipControls.
module DuelTactics =
    let name style =
        match style with
        | 1 -> "Jäger"
        | 2 -> "Draufgänger"
        | 3 -> "Stratege"
        | 4 -> "Veteran"
        | 5 -> "Raketenexperte"
        | 6 -> "Adaptives Ass"
        | _ -> "Klassisch"

    let description style =
        match style with
        | 1 -> "Schneidet dir den Weg ab und bleibt dicht an deinem Heck."
        | 2 -> "Greift frontal an und zieht im Vorbeiflug eine Fassrolle."
        | 3 -> "Stößt von oben herab oder lockt dich vor die Geschütze seines Partners."
        | 4 -> "Fliegt Scheren und bremst vor dir ab, wenn du zu schnell aufholst."
        | 5 -> "Hält dich auf Raketenreichweite und setzt sich im Nahkampf ab."
        | 6 -> "Lernt deine Anflüge, Kurven und Ausweichrichtungen. Bei Distanzfeuer schließt er seitlich auf."
        | _ -> "Fliegt über die Flanke an und zieht nach dem Angriff wieder ab."

    type Maneuver = Free | BarrelRoll | Climb | Lure | Overshoot | Scissors | Extend | Recover | Cut | Feint

    type Pilot =
        { Style: int
          mutable Move: Maneuver
          mutable Started: float
          mutable Until: float
          mutable Ready: float
          mutable Direction: Vec3
          mutable Pursuit: float
          mutable Opened: bool
          mutable Target: Team }

    type State = { Style: int; Pilots: Pilot[] }

    let create (style: int) count =
        let selected = if style >= 0 && style <= 6 then style else 0
        let partner =
            match selected with
            | 0 -> 0
            | 1 | 3 -> 5
            | 2 -> 4
            | _ -> 1
        { Style = selected
          Pilots = Array.init count (fun i ->
              { Style = if i = 0 then selected else partner
                Move = Free; Started = 0.0; Until = 0.0; Ready = 0.0
                Direction = Vec3.zero; Pursuit = 0.0; Target = Team.Player; Opened = false }) }

    let styleAt state index = state.Pilots.[index].Style

    let private beginMove pilot now move duration direction =
        pilot.Move <- move
        pilot.Started <- now
        pilot.Until <- now + duration
        pilot.Direction <- direction
        // Nach jedem Manöver bleibt ein Zeitfenster für den Gegenangriff.
        pilot.Ready <- pilot.Until + (if move = Recover then 12.0 else 3.0)

    let private decide (state: State) (world: World) slot (brain: AiBrain) (target: Ship) available =
        let pilot = state.Pilots.[slot]
        let dt = AI.ThinkInterval
        let ship = world.Enemies.[slot]
        let plan = brain.Tactics
        let now = world.Time
        let partner = 1 - slot
        let paired = world.Enemies.Length = 2 && world.Enemies.[partner].Alive
        let reassigned = pilot.Target <> target.Team
        if reassigned || world.Counterattack.IsSome || not target.Alive || brain.Pair.Move <> TeamTactics.Free then
            pilot.Target <- target.Team
            pilot.Move <- Free
            pilot.Pursuit <- 0.0
            PilotTactics.forget plan
            None
        elif not available then
            if pilot.Move <> Recover || brain.Maneuver <> AiManeuver.Withdrawal ||
               ship.Shield >= ship.MaxShield * 0.3 || now >= pilot.Until then
                pilot.Move <- Free
            pilot.Pursuit <- 0.0
            if pilot.Style = 6 then PilotTactics.watch plan world ship target dt brain.Skill
            else PilotTactics.forget plan
            None
        else
            let delta = target.Position - ship.Position
            let distance = max 0.01 (Vec3.length delta)
            let line = delta / distance
            let heading = Quat.forward ship.Rotation
            let nose = Quat.forward target.Rotation
            let ahead = Vec3.dot heading line
            let facing = -Vec3.dot nose line
            let closing = Vec3.dot (ship.Velocity - target.Velocity) line
            let pursued = ahead < -0.45 && facing > 0.75 && distance < 260.0
            pilot.Pursuit <- if pursued then pilot.Pursuit + dt else 0.0
            if now >= pilot.Until || (pilot.Move = Recover && ship.Shield >= ship.MaxShield * 0.3) then
                pilot.Move <- Free
            let style =
                match pilot.Style with
                | 1 | 2 -> PilotTactics.Style.Offensive
                | 6 -> PilotTactics.Style.Adaptive
                | _ -> PilotTactics.Style.Defensive
            if pilot.Style = 6 && brain.State = AiState.Evade then
                PilotTactics.watch plan world ship target dt brain.Skill
                if pilot.Move = Cut then pilot.Move <- Free
            elif pilot.Move = Cut || (pilot.Move = Free && now >= pilot.Ready) then
                PilotTactics.observe plan style world ship target brain.Side dt brain.Skill
                if plan.Move = PilotTactics.Cut && pilot.Move <> Cut then
                    beginMove pilot now Cut (plan.Until - now) plan.Direction
                elif pilot.Move = Cut && plan.Move <> PilotTactics.Cut then
                    pilot.Move <- Free
            elif pilot.Style = 6 then PilotTactics.watch plan world ship target dt brain.Skill
            else PilotTactics.forget plan
            // Einmalig beim Einflug in Waffenreichweite. Ein Veteran zeigt kurz
            // die Breitseite und schneidet dann auf der anderen Seite zurück.
            let feint = pilot.Style = 4 || pilot.Style = 6
            if not pilot.Opened && feint && distance < 640.0 && distance > 520.0 && ahead > 0.55 then
                pilot.Opened <- true
                if brain.Skill >= 0.45 && facing > 0.8 &&
                   now >= pilot.Ready && Turret.clearShot world ship.Position target.Position then
                    let axis = if pilot.Style = 4 then Quat.right ship.Rotation else Quat.up ship.Rotation
                    beginMove pilot now Feint 1.65 (axis * brain.Side)
            // Ein Ass kann beim ersten Gegenanflug noch aus der Schusslinie rollen.
            // Während der Rolle schweigen die Bordlaser. Danach gilt die übliche Manöverpause.
            elif not pilot.Opened && distance <= 280.0 then
                pilot.Opened <- true
            elif not pilot.Opened && not feint && brain.Skill >= AI.AceSkill &&
                 distance < 450.0 && distance < brain.AlertRange * FlightSystems.range ship.Systems &&
                 closing > 30.0 && facing > AI.SightCone && now >= pilot.Ready &&
                 Turret.clearShot world ship.Position target.Position then
                pilot.Opened <- true
                beginMove pilot now BarrelRoll 0.6 Vec3.zero
            if now >= pilot.Ready then
                let underPressure = pilot.Pursuit >= AI.reactionTime brain
                if pilot.Style >= 3 && ship.Shield <= 0.0 && ship.Hull < ship.MaxHull * 0.7 then
                    beginMove pilot now Recover (ship.ShieldRechargeDelay + 1.5) (-line)
                elif pilot.Style = 2 && ahead > 0.45 && distance < 100.0 && closing > 30.0 then
                    beginMove pilot now BarrelRoll 4.1 Vec3.zero
                elif pilot.Style = 3 && underPressure && paired then
                    let mate = world.Enemies.[partner]
                    let crossing = Vec3.mulAdd mate.Position (Quat.forward mate.Rotation) 145.0
                    beginMove pilot now Lure 3.5 crossing
                elif pilot.Style = 3 && distance < 360.0 && ahead > 0.5 && facing > 0.4 then
                    beginMove pilot now Climb 4.8 (line * 0.35 + Quat.up ship.Rotation)
                elif pilot.Style = 4 && underPressure && distance < 135.0 then
                    if closing > 8.0 && distance > closing * 1.15 then beginMove pilot now Overshoot 2.6 Vec3.zero
                    else beginMove pilot now Scissors 3.6 Vec3.zero
                // Vor dem Mindestabstand muss die Nase bereits vom Ziel wegzeigen.
                // Dafür rund zwei Radiant Drehung einplanen, auch bei Gegenkurs.
                elif pilot.Style = 5 && closing > -5.0 &&
                     distance < 180.0 + max 0.0 closing * 2.0 / max 0.1 ship.MaxPitchRate then
                    beginMove pilot now Extend 3.8 (-line + Quat.up ship.Rotation * 0.4)

            let steer direction throttle boost = Some (AI.Course(direction, max PilotFlight.minThrottle throttle, boost, false))
            let elapsed = now - pilot.Started
            match pilot.Move with
            | Feint ->
                if elapsed < 0.7 then steer (line + pilot.Direction * 0.85) 0.75 false
                else steer (line - pilot.Direction * 1.45) 1.0 true
            | BarrelRoll -> Some (AI.Attitude(0.9, 0.0, 1.0, 1.0, true))
            | Climb ->
                if elapsed < 2.1 then steer pilot.Direction 1.0 true
                elif ahead < 0.94 then steer line 0.65 false
                else None
            | Lure -> steer (pilot.Direction - ship.Position) 1.0 true
            | Overshoot ->
                // Erst aus der Flugbahn des Verfolgers ziehen, dann bremsen.
                if elapsed < 0.85 then Some (AI.Attitude(1.0, 0.0, 0.0, 1.0, false))
                else Some (AI.Course(line, 0.65, false, elapsed < 1.85))
            | Scissors ->
                let yaw = brain.Side * (if elapsed < 0.9 || elapsed >= 2.7 then 1.0 else -1.0)
                Some (AI.Attitude(0.0, yaw, -yaw * 0.4, 0.75, false))
            | Extend when ahead > 0.0 -> steer pilot.Direction PilotFlight.minThrottle false
            | Extend -> steer pilot.Direction 1.0 true
            | Recover -> Some (AI.Withdraw (pilot.Until - now))
            | Cut | Free when plan.Move <> PilotTactics.Free && brain.State <> AiState.Evade ->
                match PilotTactics.order plan style ship target with
                | Some (PilotTactics.Turn direction) -> steer direction 1.0 true
                | Some (PilotTactics.Pace(throttle, boost)) -> Some (AI.Speed(throttle, boost))
                | None -> None
            | Cut -> None
            | Free when brain.State <> AiState.Evade ->
                match pilot.Style with
                | 3 when distance > 420.0 && distance < 660.0 && ahead > 0.5 ->
                    steer (line + Vec3.unitY * 0.55) 0.9 false
                | 1 when brain.State = AiState.Chase ->
                    let flank = if facing > 0.65 then 85.0 * brain.Side else 0.0
                    steer (delta + target.Velocity - nose * 95.0 + Quat.right target.Rotation * flank) 1.0 (distance > 160.0)
                | 1 when brain.Maneuver = AiManeuver.Tail ->
                    let throttle = PilotFlight.pursuitThrottle style ship target delta distance
                    Some (AI.Speed(throttle, distance > 300.0))
                | 2 when brain.State = AiState.Chase && facing > 0.55 && ahead > 0.55 ->
                    steer (delta + target.Velocity * 0.45) 1.0 true
                | 5 when distance >= 180.0 ->
                    let speed = max 0.0 (min 1.0 ((Vec3.dot target.Velocity line + (distance - 212.0) * 0.6) / ship.CruiseSpeed))
                    if brain.State = AiState.Chase then steer line speed (distance > 440.0)
                    else Some (AI.Speed(speed, false))
                | _ -> None
            | Free -> None

    let update (state: State) world brains rack dt =
        let style = if state.Style = 0 then None else Some (decide state world)
        AI.train world brains rack style dt
