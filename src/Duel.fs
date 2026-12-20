namespace SpaceEngine

open System

/// Eine Trainingsrunde besitzt ihre eigene Welt inklusive Zufallsgenerator.
/// Gleicher Anflug und gleicher Pilot für beide Flugprofile, unabhängig vom Spielstand.
module Duel =
    type Phase = Briefing | Countdown | Flying | Paused | Debrief

    [<Literal>]
    let TeamDuration = 180.0

    type State =
        { World: World
          Brains: AiBrain[]
          Hull: int
          Skill: int
          Experimental: bool
          Wing: Wingman.State option
          Weapons: DuelWeapons.State
          Exercise: DuelExercises.State option
          mutable Target: int
          mutable NoAttackerUntil: float
          mutable Phase: Phase
          mutable CountdownLeft: float
          mutable BoostReserve: float
          mutable BoostLocked: bool
          mutable BoostRest: float
          mutable Drift: bool
          mutable MatchSpeed: bool
          mutable Shots: int
          mutable Hits: int
          mutable FinishDelay: float
          mutable FinishTime: float }

    let shipName hull =
        match hull with
        | -1 -> "Wraith"
        | 2 -> "Sperber"
        | _ -> "Kutter"

    let pilotName skill =
        match skill with
        | 0 -> "Rekrut"
        | 2 -> "Ass"
        | _ -> "Pilot"

    let profileName experimental = if experimental then "Kurvenflug" else "Serie"

    let activePilot s =
        match s.Wing with
        | Some wing when not s.World.Player.Alive && wing.Ship.Alive -> wing.Ship
        | _ -> s.World.Player

    let remaining s = s.World.Enemies |> Array.sumBy (fun ship -> if ship.Alive then 1 else 0)

    /// Überlebende haben Vorrang. Gleichstand entscheidet die Summe der Hüllenanteile.
    let result s =
        let score (ship: Ship) = if ship.Alive then 1000 + int (round (100.0 * ship.Hull / ship.MaxHull)) else 0
        let ours = score s.World.Player + (s.Wing |> Option.map (fun w -> score w.Ship) |> Option.defaultValue 0)
        compare ours (s.World.Enemies |> Array.sumBy score)

    let private opponent origin skill index (enemy: Ship) =
        let brain =
            { AI.createBrain index with
                Role = EnemyRole.Scout
                Skill = match skill with 0 -> 0.08 | 2 -> 0.97 | _ -> 0.5 }
        EnemyProfiles.configure enemy brain.Role 0
        enemy.MaxHull <- 100.0
        enemy.MaxShield <- 50.0
        enemy.CruiseSpeed <- 60.0
        enemy.LaserDamage <- 10.0
        enemy.FireInterval <- 0.22
        enemy.ShieldRechargeDelay <- 6.0
        let spawn = origin + (if index = 0 then Vec3(36.0, 8.0, -480.0) else Vec3(-98.0, -16.0, -520.0))
        Ship.reset enemy spawn (Quat.lookRotation (origin - spawn) Vec3.unitY)
        enemy.Velocity <- Quat.forward enemy.Rotation * 42.0
        AI.reset brain enemy origin
        brain

    let createMatch hull skill experimental paired =
        let world = World.create (if paired then 2 else 1)
        let player = world.Player
        // Abseits der Stationskollision. Ausrichtung und Anflugtempo bleiben reproduzierbar.
        let origin = Vec3(0.0, 8000.0, 0.0)
        DuelFlight.configure player hull
        Ship.reset player origin Quat.identity
        // Im Einzelkampf hat das Schild zwischen zwei Anflügen länger Zeit als im Schwarm.
        player.ShieldRechargeDelay <- 6.0
        player.Controls.Throttle <- 36.0 / player.CruiseSpeed
        player.Velocity <- Vec3(0.0, 0.0, -36.0)
        let brains = world.Enemies |> Array.mapi (opponent origin skill)
        let wing =
            if not paired then None
            else
                let mate = { Ship.createPlayer () with Team = Team.Wingman }
                DuelFlight.configure mate 2
                mate.MaxHull <- 100.0
                mate.MaxShield <- 50.0
                mate.LaserDamage <- 8.0
                mate.FireInterval <- 0.24
                mate.ShieldRechargeDelay <- 6.0
                mate.BoostSpeed <- 255.0 - mate.CruiseSpeed
                Ship.reset mate (origin + Vec3(-38.0,7.0,32.0)) Quat.identity
                mate.Velocity <- player.Velocity
                world.Wingman <- Some mate
                Some (Wingman.create mate "FALKE 2")
        { World = world; Brains = brains; Hull = hull; Skill = skill; Experimental = experimental
          Wing = wing; Weapons = DuelWeapons.create world.Enemies.Length
          Exercise = None; Target = 0; NoAttackerUntil = 0.0
          Phase = Briefing; CountdownLeft = 3.0; BoostReserve = 1.0; BoostLocked = false; BoostRest = 0.0
          Drift = false; MatchSpeed = false; Shots = 0; Hits = 0; FinishDelay = 0.0; FinishTime = 0.0 }

    let create hull skill experimental = createMatch hull skill experimental false

    let createExercise hull lesson =
        let s = createMatch hull 0 true (lesson = DuelExercises.Lesson.Wing || lesson = DuelExercises.Lesson.Counter)
        let exercise = DuelExercises.create s.World s.Brains lesson
        { s with Exercise = Some exercise; Target = if remaining s = 0 then -1 else 0 }

    let missilesEnabled s =
        match s.Exercise with
        | Some ex -> ex.Lesson = DuelExercises.Lesson.Rockets
        | None -> true

    let private select s index =
        if s.Target <> index then
            s.Target <- index
            s.MatchSpeed <- false

    let private nearest s =
        let p = (activePilot s).Position
        let mutable best, distance = -1, infinity
        for i in 0 .. s.World.Enemies.Length-1 do
            let e = s.World.Enemies.[i]
            let d = Vec3.distanceSq e.Position p
            if e.Alive && d < distance then
                best <- i
                distance <- d
        best

    /// Nur Angreifer des eigenen Schiffs. Bei gleicher Gefahr zählt die Entfernung.
    let attacker s =
        let world = s.World
        let mutable best, rank, nearestSq = -1, -1, infinity
        for i in 0 .. world.Enemies.Length-1 do
            let e, brain = world.Enemies.[i], s.Brains.[i]
            if e.Alive && brain.State <> AiState.Evade && brain.State <> AiState.Patrol &&
               obj.ReferenceEquals(AI.opponent world i, world.Player) then
                let danger =
                    if s.Weapons.Launchers.[i].Lock > 0.0 then 5
                    elif brain.FiringBurst || e.Controls.Fire then 4
                    elif brain.Maneuver = AiManeuver.Tail then 3
                    elif world.Counterattack |> Option.exists (fun run -> run.Responder = i) then 2
                    elif brain.State = AiState.Attack then 1
                    else 0
                let dist = Vec3.distanceSq e.Position world.Player.Position
                if danger > rank || (danger = rank && dist < nearestSq) then
                    best <- i
                    rank <- danger
                    nearestSq <- dist
        best

    let start s =
        if s.Phase = Briefing then s.Phase <- Countdown

    let pause s =
        if s.Phase = Countdown || s.Phase = Flying then
            s.Weapons.Fire <- false
            s.Weapons.Defend <- false
            s.Phase <- Paused

    let resume s =
        if s.Phase = Paused then s.Phase <- if s.CountdownLeft > 0.0 then Countdown else Flying

    let private throttleAxis s input =
        if s.Experimental then DuelFlight.throttleAxis input else Input.throttleChange input

    let capture s input =
        if (s.Phase = Flying || (s.Phase = Countdown && s.Exercise.IsNone)) && s.World.Player.Alive then
            match s.Wing with
            | Some wing ->
                let pressed = Input.wasPressed input
                if pressed GameAction.OpenShop && (s.Exercise.IsNone || s.World.Counterattack.IsSome) then // B
                    let index = attacker s
                    if index < 0 then s.NoAttackerUntil <- s.World.Time + 1.5
                    else
                        s.NoAttackerUntil <- 0.0
                        select s index
                        s.Exercise |> Option.iter DuelExercises.acquiredAttacker
                elif pressed GameAction.TargetNearest then select s (nearest s)
                elif pressed GameAction.CycleTarget then
                    let other = (s.Target + 1) % s.World.Enemies.Length
                    if s.World.Enemies.[other].Alive then select s other
                let issue order = Wingman.command s.World wing order s.Target
                if pressed GameAction.ToggleHelp then issue Wingman.Order.Cover
                elif pressed GameAction.StartCombat then issue Wingman.Order.Attack
                elif pressed GameAction.ToggleStats then issue Wingman.Order.Intercept
                elif pressed GameAction.ToggleShadows then issue Wingman.Order.FormUp
            | _ -> ()
            if s.Phase = Flying && missilesEnabled s then DuelWeapons.capture s.Weapons input
            let c = s.World.Player.Controls
            let wheel = Input.takeWheelThrottle input
            let full = not s.Experimental && Input.wasPressed input GameAction.ThrottleFull
            let zero = not s.Experimental && Input.wasPressed input GameAction.ThrottleZero
            let turn = Input.wasPressed input GameAction.BuyTurret
            let brake = Input.isDown input GameAction.Brake
            if wheel <> 0.0 || throttleAxis s input <> 0.0 || full || zero || turn || brake || Input.isDown input GameAction.Boost then
                s.MatchSpeed <- false
            elif s.Target >= 0 && Input.wasPressed input GameAction.MatchSpeed then
                s.MatchSpeed <- not s.MatchSpeed
            if brake || zero then c.Throttle <- 0.0
            elif full then c.Throttle <- 1.0
            elif turn then c.Throttle <- DuelFlight.Optimum
            elif wheel <> 0.0 then c.Throttle <- max 0.0 (min 1.0 (c.Throttle + wheel))

    let private controls s input gain dt =
        let ship = s.World.Player
        let c = ship.Controls
        let struct (pitch, yaw, roll) = Input.flightAxes input gain dt
        c.Pitch <- pitch
        c.Yaw <- yaw
        c.Roll <- roll
        c.Brake <- Input.isDown input GameAction.Brake
        c.Fire <- Input.fire input
        c.Throttle <-
            if s.MatchSpeed && s.Target >= 0 then min 1.0 (Vec3.length s.World.Enemies.[s.Target].Velocity / ship.CruiseSpeed)
            else Flight.adjustThrottle c.Throttle (throttleAxis s input) dt
        c.Boost <- Input.isDown input GameAction.Boost && not c.Brake && not s.BoostLocked
        if c.Boost then
            s.BoostRest <- 0.0
            s.BoostReserve <- max 0.0 (s.BoostReserve - dt / DuelFlight.burnSeconds s.Hull)
            if s.BoostReserve <= 0.0 then
                s.BoostLocked <- true
                c.Boost <- false
                ship.Boost <- 0.0
        else
            s.BoostRest <- s.BoostRest + dt
            if s.BoostRest > 0.8 then s.BoostReserve <- min 1.0 (s.BoostReserve + dt / 6.0)
            if s.BoostReserve >= 0.3 then s.BoostLocked <- false
        s.Drift <- s.Experimental && Input.isDown input GameAction.GhostPulse && not c.Brake && not c.Boost
        let enemy = s.World.Enemies.[max 0 s.Target]
        let depth = Vec3.dot (enemy.Position - ship.Position) (Quat.forward ship.Rotation)
        // Die weit auseinander liegenden Rohre treffen sich auf Zieltiefe, ohne seitliche Lenkung.
        ship.Convergence <- if depth > 10.0 then depth else 0.0
        DuelFlight.strafeAxes input

    let step s input gain dt =
        let world = s.World
        world.Events.Clear()
        s.Weapons.Cues.Clear()
        match s.Phase with
        | Countdown ->
            s.CountdownLeft <- max 0.0 (s.CountdownLeft - dt)
            if s.CountdownLeft < 1e-8 then
                s.CountdownLeft <- 0.0
                s.Phase <- Flying
        | Flying ->
            let struct (x,y) = if world.Player.Alive then controls s input gain dt else struct (0.0,0.0)
            match s.Wing with
            | Some wing -> Wingman.update world wing s.Target dt
            | None -> ()
            match s.Exercise with
            | Some exercise -> DuelExercises.flyTargets exercise world s.Brains
            | None -> AI.update world s.Brains dt
            Physics.stepWithPilot world dt (fun p t -> DuelFlight.step p s.Hull s.Experimental s.Drift x y t)
            if missilesEnabled s then DuelWeapons.update s.Weapons world s.Brains s.Target dt
            if world.Counterattack.IsSome then AI.finishCover world s.Brains
            for event in world.Events do
                match event with
                | LaserFired(Team.Player, _, _) -> s.Shots <- s.Shots + 1
                | EnemyShieldLost(slot, shooter) -> AI.requestCover world s.Brains slot shooter 5.0
                | _ -> ()
            s.Hits <- world.PlayerLaserHits
            if not world.Player.Alive then
                s.MatchSpeed <- false
                s.Drift <- false
            let finished =
                match s.Exercise with
                | Some exercise ->
                    DuelExercises.update exercise world s.Wing s.Weapons s.Target s.MatchSpeed s.Drift (x <> 0.0 || y <> 0.0) dt
                    DuelExercises.completed exercise
                | None ->
                    if s.Target < 0 || not world.Enemies.[s.Target].Alive then select s (nearest s)
                    not (activePilot s).Alive || s.Target < 0 || (s.Wing.IsSome && world.Time >= TeamDuration-1e-8)
            if finished then
                s.Phase <- Debrief
                s.FinishTime <- world.Time
                s.FinishDelay <- if s.Exercise.IsSome then 0.0 else 1.1
        | Debrief when s.FinishDelay > 0.0 ->
            // Nur den Treffer ausspielen. Nach dem Ergebnis gibt es keinen Gegentreffer mehr.
            world.Time <- world.Time + dt
            Effects.updateFuses world dt
            ParticlePool.update world.Particles dt
            Effects.updateFlashes world dt
            s.FinishDelay <- max 0.0 (s.FinishDelay - dt)
        | _ -> ()
