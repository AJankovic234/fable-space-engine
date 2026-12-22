namespace SpaceEngine

open System

/// Die fremde Technik der Nesh-Arakath: Dornen aus acht Beinen, die im Ziel stecken bleiben und
/// beim achten bersten, dazu Wurfnetze und Netzfallen. Reine Regeln und Zustand ohne Welt, Eingabe
/// oder Darstellung. Zeiten in Spielsekunden. Die Wirkung in der Welt steht in `NeshCombat`.
[<RequireQualifiedAccess>]
module NeshSystems =

    // ---------------------------------------------------------------------------------
    //  Giftdornen
    // ---------------------------------------------------------------------------------

    /// So viele Beine schießen reihum, so viele Dornen braucht das Gift.
    [<Literal>]
    let Legs = 8

    /// Tempo im Verhältnis zum Laserbolzen und Reichweite in Metern.
    let thornSpeed = 0.88
    let reach = 365.0

    /// So weit neben der Hülle greift der Widerhaken noch.
    let thornRadius = 0.55

    /// Abstand zweier Dornen, reihum aus allen Beinen.
    let thornInterval = 0.09

    /// Ohne Entfernungsmesser treffen sich die Bahnen der weit gestellten Beine hier.
    let crossing = 220.0

    /// So lange stecken die Dornen, wenn kein weiterer dazukommt.
    let thornHold = 6.0

    /// Das Gift des achten Dorns in Schüssen des Rumpfs. Ein Viertel geht durch den Schild.
    let burst = 5.0

    /// Ein Knie glüht nach dem Schuss auf und lässt so lange den nächsten Dorn wachsen.
    let regrow = 0.8

    // ---------------------------------------------------------------------------------
    //  Wurfnetz
    // ---------------------------------------------------------------------------------

    /// Netze im Hinterleib, Zeit für ein neues und Pause zwischen zwei Würfen.
    let nets = 3
    let spinTime = 9.0
    let throwPause = 0.8

    /// Leitwerk und Nachlader geben je ein Netz mehr und lassen sie schneller wachsen.
    let extraNets = 1
    let podSpin = 6.0
    let loaderSpin = 0.65

    /// Tempo zusätzlich zur eigenen Fahrt und Reichweite in Metern.
    let netSpeed = 210.0
    let netRange = 380.0

    /// Es öffnet sich im Flug.
    let netSmall = 4.0
    let netWide = 24.0
    let netOpening = 0.7
    let spread age = netSmall + (netWide - netSmall) * min 1.0 (max 0.0 age / netOpening)

    /// Es treibt leicht auf Beute in diesem Kegel um seine Bahn zu (1/s).
    let netCone = cos (20.0 * Math.PI / 180.0)
    let netTurn = 1.6

    /// So lange hält es kleine Schiffe. Große reißen es schneller auf.
    let netHold = 3.5
    let hold radius = max 1.2 (netHold * min 1.0 (8.0 / max 0.1 radius))

    /// Danach haftet eine Weile kein neues.
    let slick = 2.0

    /// Im Netz bleiben so viel Drehung und Schub, beim Fang so viel Fahrt.
    let boundTurn = 0.5
    let boundThrust = 0.55
    let boundSpeed = 0.7

    /// Rollen reißt es auf: so viele Radiant, gleich in welche Richtung.
    let tearRoll = 3.6

    /// Beute in diesem Abstand voneinander näht dasselbe Netz zusammen. Jeder Treffer auf einen
    /// Genähten trifft die anderen mit diesem Anteil. Die Weite trägt die Stärke gegen Gruppen:
    /// Enger als 80 m fliegen Piraten selten (KAMPFBALANCE.md).
    let stitch = 220.0
    let shared = 0.5

    // ---------------------------------------------------------------------------------
    //  Netzfalle
    // ---------------------------------------------------------------------------------

    let trapLife = 20.0
    let trapSize = 26.0
    /// Sie spannt sich so weit hinter dem Heck auf und ist erst nach dieser Zeit klebrig.
    let trapGap = 9.0
    let trapArm = 0.35

    // ---------------------------------------------------------------------------------
    //  Zustand der Beute
    // ---------------------------------------------------------------------------------

    /// Was die Spinne an einem Schiff hinterlassen hat. Jedes Schiff hat diesen Zustand.
    type Web =
        { /// Restzeit im Netz und Dauer seit dem Fang.
          mutable Held: float
          mutable Span: float
          /// Schon gerollte Radiant.
          mutable Torn: float
          /// Gemeinsame Nummer aller zusammengenähten Schiffe, 0 ohne Naht.
          mutable Group: int
          /// So lange haftet kein neues Netz.
          mutable Slick: float
          mutable Thorns: int
          mutable ThornAge: float
          /// Sitz und Richtung der Dornen im System der Beute, für die Darstellung.
          Seats: Vec3[]
          Courses: Vec3[]
          /// 1 beim Bersten des Gifts, klingt ab.
          mutable Burst: float }

    let createWeb () =
        { Held = 0.0; Span = 0.0; Torn = 0.0; Group = 0; Slick = 0.0
          Thorns = 0; ThornAge = 0.0; Burst = 0.0
          Seats = Array.create Legs Vec3.zero
          Courses = Array.create Legs -Vec3.unitZ }

    let clearWeb web =
        web.Held <- 0.0
        web.Span <- 0.0
        web.Torn <- 0.0
        web.Group <- 0
        web.Slick <- 0.0
        web.Thorns <- 0
        web.ThornAge <- 0.0
        web.Burst <- 0.0

    let held web = web.Held > 0.0

    /// Ob ein neues Netz an diesem Schiff haften würde.
    let catchable web = web.Held <= 0.0 && web.Slick <= 0.0

    /// Festigkeit des Netzes. In der letzten halben Sekunde gibt es nach.
    let grip web = max 0.0 (min 1.0 (web.Held / 0.5))

    /// Faktoren auf Drehrate und Schub. Das Rollen bleibt frei.
    let turn web = if web.Held <= 0.0 then 1.0 else 1.0 - (1.0 - boundTurn) * grip web
    let thrust web = if web.Held <= 0.0 then 1.0 else 1.0 - (1.0 - boundThrust) * grip web

    let release web =
        web.Held <- 0.0
        web.Group <- 0
        web.Slick <- slick

    /// Fängt ein Schiff. False, wenn gerade nichts an ihm haftet.
    let ensnare web radius group =
        if not (catchable web) then false
        else
            web.Held <- hold radius
            web.Span <- web.Held
            web.Torn <- 0.0
            web.Group <- group
            true

    /// Ein Physikschritt der Beute. `roll` ist die Rollrate des Piloten, 0 ohne Pilotenflug.
    /// Liefert True, wenn das Netz in diesem Schritt abfällt.
    let tick web roll dt =
        web.Burst <- max 0.0 (web.Burst - dt * 2.4)
        if web.Thorns > 0 then
            web.ThornAge <- web.ThornAge + dt
            if web.ThornAge > thornHold then web.Thorns <- 0
        if web.Held > 0.0 then
            web.Held <- web.Held - dt
            web.Torn <- web.Torn + abs roll * dt
            if web.Held <= 0.0 || web.Torn >= tearRoll then
                release web
                true
            else false
        else
            web.Slick <- max 0.0 (web.Slick - dt)
            false

    /// Ein Dorn sitzt. Liefert True, wenn er der achte ist und das Gift birst.
    let sting web seat course =
        web.Seats.[web.Thorns] <- seat
        web.Courses.[web.Thorns] <- course
        web.Thorns <- web.Thorns + 1
        web.ThornAge <- 0.0
        if web.Thorns >= Legs then
            web.Thorns <- 0
            web.Burst <- 1.0
            true
        else false

    // ---------------------------------------------------------------------------------
    //  Zustand der Spinne
    // ---------------------------------------------------------------------------------

    [<Literal>]
    let Folded = 0
    [<Literal>]
    let Flying = 1
    [<Literal>]
    let Trap = 2

    /// So viele Netze und Fallen kann eine Spinne zugleich draußen haben.
    [<Literal>]
    let Spread = 6

    type Net =
        { mutable Stage: int
          mutable Clock: float
          mutable Position: Vec3
          mutable PrevPosition: Vec3
          mutable Velocity: Vec3
          /// Flugrichtung bzw. Achse der Falle.
          mutable Course: Vec3
          mutable Flown: float }

    type State =
        { /// Bein, das als Nächstes schießt.
          mutable Leg: int
          /// 1 direkt nach dem Schuss des Beins, klingt ab, während der Dorn nachwächst.
          Spent: float[]
          Nets: Net[]
          mutable Stock: int
          mutable Capacity: int
          mutable SpinTime: float
          /// Fortschritt des nächsten Netzes in Sekunden.
          mutable Spin: float
          mutable Pause: float
          /// Befehle dieses Schritts: werfen oder als Falle legen.
          mutable Throw: bool
          mutable Lay: bool
          /// Erfasstes Ziel, auf das das Netz zuerst zutreibt, oder -1.
          mutable Favored: int
          /// Zähler für die Nummern der Nähte.
          mutable Knots: int }

    let create () =
        { Leg = 0
          Spent = Array.zeroCreate Legs
          Nets =
            Array.init Spread (fun _ ->
                { Stage = Folded; Clock = 0.0; Position = Vec3.zero; PrevPosition = Vec3.zero
                  Velocity = Vec3.zero; Course = -Vec3.unitZ; Flown = 0.0 })
          Stock = nets; Capacity = nets; SpinTime = spinTime; Spin = 0.0; Pause = 0.0
          Throw = false; Lay = false; Favored = -1; Knots = 0 }

    /// Zieht alle Netze ein. Der Vorrat bleibt.
    let withdraw state =
        for net in state.Nets do net.Stage <- Folded
        for i in 0 .. Legs - 1 do state.Spent.[i] <- 0.0
        state.Leg <- 0
        state.Throw <- false
        state.Lay <- false
        state.Pause <- 0.0

    let reset state =
        withdraw state
        state.Stock <- state.Capacity
        state.Spin <- 0.0
        state.Favored <- -1

    /// Vorrat und Spinnzeit nach Leitwerk und Lader.
    let provision state pod loader =
        state.Capacity <- nets + (if pod then extraNets else 0) + (if loader then extraNets else 0)
        state.SpinTime <- (if pod then podSpin else spinTime) * (if loader then loaderSpin else 1.0)
        state.Stock <- min state.Stock state.Capacity

    /// Spinnt Netze nach und lässt die Dornen wachsen.
    let grow state dt =
        for i in 0 .. Legs - 1 do
            state.Spent.[i] <- max 0.0 (state.Spent.[i] - dt / regrow)
        state.Pause <- max 0.0 (state.Pause - dt)
        if state.Stock >= state.Capacity then state.Spin <- 0.0
        else
            state.Spin <- state.Spin + dt
            if state.Spin >= state.SpinTime then
                state.Spin <- state.Spin - state.SpinTime
                state.Stock <- state.Stock + 1

    /// Restzeit bis zum nächsten Netz.
    let waiting state = if state.Stock >= state.Capacity then 0.0 else state.SpinTime - state.Spin

    /// Das nächste schussbereite Bein. Die Beine wechseln die Seiten, bei einem ausgefallenen
    /// Werfer schießt nur noch die andere. Liefert -1, wenn beide ausgefallen sind.
    let nextLeg state port starboard =
        if not port && not starboard then -1
        else
            let mutable leg = state.Leg
            while (leg % 2 = 0 && not port) || (leg % 2 = 1 && not starboard) do leg <- (leg + 1) % Legs
            leg
