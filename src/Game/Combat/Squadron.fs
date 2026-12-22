namespace SpaceEngine

/// Gefechtszustand eines Einsatzes. Der Simulator hat eine eigene Welt.
module Squadron =
    type State =
        { Weapons: DuelWeapons.State
          Cues: CombatCues.State
          mutable Wing: Wingman.State option
          mutable Leader: int
          mutable Called: bool
          mutable Cover: int
          mutable Guard: AiBrain option
          mutable Wounded: int
          mutable Until: float }

    let create count =
        { Weapons = DuelWeapons.create count; Cues = CombatCues.create count; Wing = None; Leader = -1
          Called = false; Cover = -1; Guard = None; Wounded = -1; Until = 0.0 }

    let private releaseGuard state =
        // Auch beim Missionswechsel ohne Zugriff auf das Pilotenfeld freigeben.
        match state.Guard with
        | Some brain ->
            brain.EscortPost <- None
            brain.ThinkTimer <- 0.0
        | None -> ()
        state.Guard <- None
        state.Cover <- -1

    let private endCover state =
        releaseGuard state
        state.Wounded <- -1
        state.Until <- 0.0

    let reset state (world: World) =
        state.Wing <- None
        world.Wingman <- None
        state.Leader <- -1
        state.Called <- false
        endCover state
        CombatCues.reset state.Cues
        let w = state.Weapons
        PointDefense.reset w.Defense
        w.Intercepts <- 0
        w.Flares <- DuelWeapons.FlareCapacity
        w.FlareReadyAt <- 0.0
        w.Defend <- false
        w.Fire <- false
        w.Lock <- 0.0
        w.Target <- -1
        w.Refill <- 0.0
        w.NoticeUntil <- 0.0
        w.Cues.Clear()
        for l in w.Launchers do
            l.Lock <- 0.0
            l.ReadyAt <- 0.0
            l.DecoyReadyAt <- 0.0
            l.Shot.Body.Alive <- false

    let attach state (world: World) =
        state.Wing <- world.Wingman |> Option.map (fun mate -> Wingman.create mate "FALKE 2")

    let command state (world: World) order selected =
        if world.Wingman.IsNone then
            world.Wingman <- Some (Wingman.createEscort world.Player)
            attach state world
        match state.Wing with
        | Some wing when wing.Ship.Alive ->
            Wingman.command world wing order selected
            wing.Reply
        | _ -> "Falke 2 ist ausgefallen."

    let capture state (world: World) (input: InputState) allowWing selected =
        let ship = world.Player
        let pressed action = Input.wasPressed input action
        let sys = ship.Systems
        FlightSystems.powerKeys sys input
        for direction in input.ShieldOrders do
            FlightSystems.redirect sys ship.Shield ship.MaxShield direction
        if pressed GameAction.Decoy then state.Weapons.Defend <- true
        if allowWing && pressed GameAction.WingCover then command state world Wingman.Order.Cover selected
        elif allowWing && pressed GameAction.WingAttack then command state world Wingman.Order.Attack selected
        elif allowWing && pressed GameAction.WingIntercept then command state world Wingman.Order.Intercept selected
        elif allowWing && pressed GameAction.WingRecall then command state world Wingman.Order.FormUp selected
        else ""

    let arrowOverride (input: InputState) =
        input.HeldCodes.Contains "KeyK" || input.HeldCodes.Contains "KeyG" ||
        input.ShieldArrows.Count > 0 || input.ShieldOrders.Count > 0

    let throttle (input: InputState) =
        if arrowOverride input then
            (if input.HeldCodes.Contains "KeyR" then 1.0 else 0.0) - (if input.HeldCodes.Contains "KeyF" then 1.0 else 0.0)
        else Input.throttleChange input

    let fly (input: InputState) hull (ship: Ship) dt =
        if input.HeldCodes.Contains "KeyK" && not ship.Controls.Brake && not ship.Controls.Boost then
            let held key = if input.HeldCodes.Contains key && not (input.ShieldArrows.Contains key) then 1.0 else 0.0
            DuelFlight.step ship hull true true (held "ArrowRight" - held "ArrowLeft") (held "ArrowUp" - held "ArrowDown") dt
        else Flight.step ship dt

    /// Der Schutzauftrag gehört dem Verwundeten. Ein Wechsel der Eskorte
    /// verbraucht die verbleibende Zeit und löst keinen weiteren Funkspruch aus.
    let private coverRetreat state (world: World) (brains: AiBrain[]) =
        let hurt = world.Enemies.[state.Wounded]
        let rangeSq = 550.0 * 550.0
        let distance slot =
            let mate, brain = world.Enemies.[slot], brains.[slot]
            if mate.Alive && mate.Hull > mate.MaxHull * 0.6 && brain.Maneuver <> AiManeuver.Withdrawal &&
               brain.Maneuver <> AiManeuver.Regroup &&
               (brain.Role = EnemyRole.Scout || brain.Role = EnemyRole.Blocker) then
                Vec3.distanceSq hurt.Position mate.Position
            else rangeSq
        if state.Cover >= 0 && distance state.Cover >= rangeSq then releaseGuard state
        if state.Cover < 0 then
            let mutable best = rangeSq
            for slot in 0 .. world.Enemies.Length-1 do
                let d = distance slot
                if d < best then
                    best <- d
                    state.Cover <- slot
            if state.Cover >= 0 then
                let brain = brains.[state.Cover]
                state.Guard <- Some brain
                brain.ThinkTimer <- 0.0
        match state.Guard with
        | Some brain ->
            let offset = (world.Player.Position - hurt.Position) * 0.38
            let post = if Vec3.lengthSq offset > 160.0 * 160.0 then Vec3.normalize offset * 160.0 else offset
            brain.EscortPost <- Some (hurt.Position + post)
        | None -> ()

    /// Keine zusätzlichen Gegner erzeugen. Ein Notruf zieht nur eine bestehende
    /// Reserve vor. Fracht und Kapitulation sind auf freie Piratenüberfälle begrenzt.
    let decide state (world: World) (brains: AiBrain[]) pickups pirates hasReserve =
        let enemies = world.Enemies
        let mutable message = ""
        let mutable call = false
        let mutable started = false
        if state.Leader = -1 then
            let mutable best = 0.0
            for i in 0 .. enemies.Length-1 do
                let e = enemies.[i]
                if e.Alive && e.MaxHull > best then
                    best <- e.MaxHull
                    state.Leader <- i
        if state.Wounded >= 0 && (world.Time >= state.Until || not enemies.[state.Wounded].Alive ||
                                  not brains.[state.Wounded].Jettisoned) then endCover state
        for i in 0 .. enemies.Length-1 do
            let e,b = enemies.[i],brains.[i]
            if e.Alive && b.Role <> EnemyRole.Drone && b.Role <> EnemyRole.Commander && e.Shield <= 0.0 && e.Hull <= e.MaxHull * 0.42 then
                if not b.Jettisoned then
                    b.Jettisoned <- true
                    AI.breakContact b e world.Player 5.5
                    if state.Leader >= 0 && enemies.[state.Leader].Alive then
                        if hasReserve && not state.Called then
                            state.Called <- true
                            call <- true
                            message <- "Notruf abgefangen · Verstärkung im Anflug"
                        if state.Wounded < 0 then
                            state.Wounded <- i
                            state.Until <- world.Time + 4.0
                            started <- true
                    if pirates then
                        Salvage.spawn pickups e.Position Salvage.TitaniumScrapKind 1
                        message <- "Pirat wirft Fracht ab · Titanschrott frei"
                let yields = e.Hull <= e.MaxHull * 0.2 || (b.Morale.Broken && not hasReserve)
                if pirates && yields && not (enemies |> Array.exists (fun other ->
                    other.Alive && not (obj.ReferenceEquals(e,other)) && Vec3.distanceSq e.Position other.Position < 400.0 * 400.0)) then
                    // Freiwillig ausgeschieden, kein Abschuss, keine Prämie.
                    e.Alive <- false
                    if state.Wounded = i then endCover state
                    message <- "Pirat ergibt sich · Waffen abgeschaltet"
        if state.Leader >= 0 && not enemies.[state.Leader].Alive then
            state.Leader <- -2
            endCover state
            for i in 0 .. enemies.Length-1 do
                let b = brains.[i]
                if enemies.[i].Alive && b.Role = EnemyRole.Scout && not (AI.avoidingFire b) then
                    AI.breakContact b enemies.[i] world.Player 2.8
                    if message = "" then message <- "Führung ausgefallen · Späher lösen Formation"
        elif state.Wounded >= 0 then
            coverRetreat state world brains
            if started && state.Cover >= 0 && message = "" then message <- "Eskorte deckt den Rückzug"
        struct (call,message)
