/// Befehle und Flugverhalten eines Flügelmanns. Die Mission stellt Rumpf,
/// Rufzeichen und Pilot bereit. Flug und Waffen laufen über die normale Physik.
[<RequireQualifiedAccess>]
module SpaceEngine.Wingman

open SpaceEngine

type Order = Cover = 0 | Attack = 1 | Intercept = 2 | FormUp = 3

type State =
    { Ship: Ship
      Callsign: string
      mutable Order: Order
      mutable Target: int
      mutable Reply: string
      mutable ReplyLeft: float
      mutable Pursuit: float
      mutable BreakTime: float }

let createEscort (leader: Ship) =
    let mate = { Ship.createPlayer () with Team = Team.Wingman }
    let fleet = ShipCatalog.create ()
    fleet.Active <- 2
    Mission.applyLoadout mate [|0;0;0|] (PilotSkills.create ()) fleet
    mate.MaxHull <- 100.0
    mate.MaxShield <- 50.0
    mate.ShieldRate <- Combat.ShieldRegenRate
    mate.LaserDamage <- 8.0
    mate.FireInterval <- 0.24
    mate.ShieldRechargeDelay <- 6.0
    Ship.reset mate (leader.Position + Quat.rotateVec3 leader.Rotation (Vec3(-38.0,7.0,32.0))) leader.Rotation
    mate.Velocity <- leader.Velocity
    mate.Systems.Enabled <- true
    mate

let create (ship: Ship) callsign =
    { Ship = ship; Callsign = callsign; Order = Order.FormUp; Target = -1
      Reply = "In Formation. Warte auf deinen Befehl."; ReplyLeft = 4.0; Pursuit = 0.0; BreakTime = 0.0 }

let private reply wing message =
    wing.Reply <- message
    wing.ReplyLeft <- 3.0

let private alive (world: World) index =
    index >= 0 && index < world.Enemies.Length && world.Enemies.[index].Alive

/// Abfangen hält den zweiten Gegner vom eigenen Angriff fern. Im Deckungsflug
/// hat dagegen der aktuelle Angreifer des Piloten Vorrang, besonders im Heck.
let private choose (world: World) (wing: State) selected =
    let p = world.Player
    let cover = wing.Order = Order.Cover && p.Alive
    let mutable best = -1
    let mutable score = infinity
    for i in 0 .. world.Enemies.Length-1 do
        let e = world.Enemies.[i]
        if e.Alive then
            let distance = Vec3.distance e.Position (if cover then p.Position else wing.Ship.Position)
            let priority =
                if not cover then
                    if i = selected && p.Alive then 10000.0 else 0.0
                elif world.Counterattack |> Option.exists (fun run -> run.Responder = i && run.Against = Team.Player) then -1000.0
                elif not (obj.ReferenceEquals(AI.opponent world i, p)) then 2000.0
                elif Vec3.dot (Quat.forward p.Rotation) (e.Position - p.Position) < 0.0 then -250.0
                else 0.0
            let cost = distance + priority - (if i = wing.Target then 60.0 else 0.0)
            if cost < score then
                best <- i
                score <- cost
    best

let command (world: World) wing order selected =
    if wing.Ship.Alive && world.Player.Alive then
        if order = Order.Attack && not (alive world selected) then reply wing "Kein gültiges Ziel."
        else
            wing.Order <- order
            wing.Pursuit <- 0.0
            wing.BreakTime <- 0.0
            wing.Target <-
                if order = Order.FormUp then -1
                elif order = Order.Attack then selected
                else choose world wing selected
            reply wing
                (match order with
                 | Order.Cover -> "Ich decke dein Heck."
                 | Order.Attack -> "Verstanden. Ich greife dein Ziel an."
                 | Order.Intercept -> "Übernehme den Abfangflug."
                 | _ -> "Breche ab. Zurück in Formation.")

let private follow (leader: Ship) (ship: Ship) =
    let post = leader.Position + Quat.rotateVec3 leader.Rotation (Vec3(-38.0, 7.0, 32.0))
    let delta = post - ship.Position
    let approach = Vec3.length delta
    let velocity = leader.Velocity + delta * min 1.35 (280.0 / max 1.0 approach)
    let speed = Vec3.length velocity
    let aim = if speed > 1.5 then Vec3.normalize velocity else Quat.forward leader.Rotation
    AI.steerTowards ship aim 1.1
    let heading = max 0.0 (Vec3.dot aim (Quat.forward ship.Rotation))
    ship.Controls.Throttle <- min 1.0 (speed / ship.CruiseSpeed) * heading
    ship.Controls.Boost <- speed > ship.CruiseSpeed + 18.0 && heading > 0.9 && approach > 45.0

let private engage (world: World) (wing: State) (enemy: Ship) dt =
    let ship = wing.Ship
    let offset = enemy.Position - ship.Position
    let distance = Vec3.length offset
    let relative = enemy.Velocity - ship.Velocity
    let speed = CombatCore.boltSpeed CombatCore.standardLaser ship.BoltSpeedScale
    let t = Ballistics.interceptTime offset.X offset.Y offset.Z relative.X relative.Y relative.Z speed
    let skill = PilotSkill.proficiency 1
    let tracking = PilotFlight.track world ship enemy t skill
    let linear = offset + relative * max 0.0 t
    let aim = Vec3.normalize (if tracking then PilotTactics.driftingLead enemy linear t skill else linear)
    let alignment = Vec3.dot aim (Quat.forward ship.Rotation)
    let c = ship.Controls
    wing.Pursuit <- if alignment > 0.985 || distance > 310.0 then 0.0 else wing.Pursuit + dt
    if wing.BreakTime <= 0.0 && (distance < 55.0 || wing.Pursuit > 4.0) then
        // Aus einer endlosen Kurbelei lösen, Abstand für einen neuen Anflug schaffen.
        wing.BreakTime <- 1.15
        wing.Pursuit <- 0.0
    if wing.BreakTime > 0.0 then
        wing.BreakTime <- max 0.0 (wing.BreakTime - dt)
        c.Pitch <- 0.35
        c.Yaw <- 0.0
        c.Roll <- 0.0
        c.Throttle <- 0.95
        c.Boost <- wing.BreakTime > 0.55
    else
        // Im Nahkampf ändert sich der Vorhaltewinkel deutlich schneller.
        let course = if tracking then PilotTactics.trackingCourse aim relative distance skill else aim
        let behind = PilotFlight.behind (-Vec3.dot (Quat.forward enemy.Rotation) offset) alignment
        AI.steerTowards ship course (if behind then PilotFlight.pursuitGain elif distance < 260.0 then 3.0 else 1.55)
        c.Throttle <-
            if behind then PilotFlight.pursuitThrottle PilotTactics.Style.Classic ship enemy offset distance
            elif alignment >= 0.55 && distance > 260.0 then 1.0
            else PilotFlight.minThrottle
        c.Boost <- distance > 510.0 && alignment > 0.95
        ship.Convergence <- distance
        c.Fire <- t > 0.0 && t < Combat.LaserLife && alignment > 0.998 && world.Time % 2.4 < 0.95

let update (world: World) wing selected dt =
    let ship = wing.Ship
    let leader = world.Player
    if ship.Alive then
        wing.ReplyLeft <- max 0.0 (wing.ReplyLeft-dt)
        ship.Controls.Fire <- false
        ship.Controls.Boost <- false
        ship.Controls.Brake <- false
        if not leader.Alive && wing.Order <> Order.Intercept then
            wing.Order <- Order.Intercept
            reply wing "Ich übernehme den Kampf."
        if wing.Order = Order.Attack && not (alive world wing.Target) then
            wing.Order <- Order.Cover
            reply wing "Ziel ausgeschaltet. Ich decke dich."
        if wing.Order = Order.Cover || (wing.Order = Order.Intercept && not (alive world wing.Target)) then
            wing.Target <- choose world wing selected
        if wing.Order = Order.Cover && alive world wing.Target &&
           (Vec3.distance leader.Position ship.Position > 340.0 ||
            Vec3.distance leader.Position world.Enemies.[wing.Target].Position > 390.0) then
            wing.Target <- -1
        if alive world wing.Target then engage world wing world.Enemies.[wing.Target] dt
        elif leader.Alive then follow leader ship
        AI.avoidShips world ship
