namespace SpaceEngine

open Fable.Core

/// Reproduzierbare Laserduelle. Beide Seiten geben nur Steuerbefehle vor.
module CombatLab =
    let dt = 1.0 / 120.0
    let duration = 90.0

    /// Laborwaffe ohne Laserbolzen. Der Rumpf feuert stattdessen eine Strahlkanone.
    [<Literal>]
    let BeamKit = 20

    /// Missile: 0 ohne, 1 Abfangrakete, 2 Abfangrakete Mk II, 3 Späherrakete, 4 schwerer Torpedo, 5 Sporentorpedo.
    /// Fehlende Felder älterer Aufrufer gelten als ausgeschaltet.
    type Side = { Hull: int; Kit: int; Skill: int; Count: int; Style: int; Missile: int; Flares: bool }
    type Config = { Blue: Side; Red: Side; Seed: int; Belt: bool }

    /// Schüsse, Treffer und Schaden zählen die Bordwaffen. Bei der Strahlkanone
    /// ist ein Schuss ein Aufglühen und ein Treffer ein Aufglühen mit Schaden. Schildbrüche und
    /// Systemausfälle zählen beim Gegner, Abgelenkt zählt gegnerische Raketen.
    type Stats =
        { mutable Shots: int; mutable Hits: int; mutable Damage: float
          mutable Missiles: int; mutable MissileHits: int; mutable MissileDamage: float
          mutable Flares: int; mutable Diverted: int; mutable Intercepts: int
          mutable ShieldBreaks: int; mutable Disabled: int }

    let missileProfile = function
        | 1 -> Some MissileProfiles.interceptor
        | 2 -> Some MissileProfiles.enhanced
        | 3 -> Some MissileProfiles.scout
        | 4 -> Some MissileProfiles.torpedo
        | 5 -> Some MissileProfiles.spore
        | _ -> None

    /// Jeder Pilot hat einen festen Platz im Raketenpool seiner Staffel.
    /// Damit fliegt höchstens eine eigene Rakete zur Zeit.
    type Launcher =
        { mutable Lock: float
          mutable Target: int
          mutable Ammo: int
          mutable Reload: float
          mutable ReadyAt: float
          mutable Mount: int
          mutable Flares: int
          mutable FlareReload: float
          mutable FlareReadyAt: float }

    type Pilot =
        { Ship: Ship
          Slot: int
          Skill: int
          Style: PilotTactics.Style
          Tactics: PilotTactics.State
          Pair: TeamTactics.State
          Phase: float
          Watch: CombatThreat.Watch
          Launcher: Launcher
          Defense: PointDefense.Gun[]
          Beam: BeamState option
          mutable Connected: bool
          mutable BeamTarget: int
          mutable ShelterUntil: float
          mutable AvoidUntil: float
          mutable Ready: float
          mutable Escape: Vec3
          mutable BreakUntil: float
          mutable Passes: int
          mutable ExposedFor: float
          mutable ExtendUntil: float
          mutable Extends: int
          /// Quergeschwindigkeit des Strahlziels in m/s.
          mutable Crossing: float }

    type State =
        { Config: Config
          World: World
          BlueStats: Stats
          RedStats: Stats
          Blue: Pilot[]
          Red: Pilot[]
          BlueRack: MissileRack
          RedRack: MissileRack
          /// Letzter Schritt mit Schuss, Treffer und Hüllenschaden, für den Grund eines Zeitlimits.
          mutable LastShot: int
          mutable LastHit: int
          mutable LastHull: int
          mutable Tick: int
          mutable Outcome: int }

    // Spiegelbildliches Feld um die Mitte zwischen beiden Startlinien. Der
    // Seitentausch spiegelt x und z, daher hat jeder Felsen ein Gegenstück.
    // Die Anfluglinien bleiben frei, große Brocken liegen eine Kurve entfernt.
    let private rocks =
        [| -150.0, -24.0, -70.0, 44.0; 165.0, 38.0, 115.0, 52.0; -70.0, 118.0, 30.0, 34.0
           55.0, -122.0, -150.0, 48.0; -225.0, 64.0, 215.0, 40.0; 240.0, -58.0, -35.0, 58.0
           95.0, 142.0, 255.0, 30.0; -180.0, -105.0, 335.0, 36.0 |]

    let private seedBelt (field: AsteroidField) =
        for i in 0 .. rocks.Length - 1 do
            let x, y, z, radius = rocks.[i]
            for sign in [| 1.0; -1.0 |] do
                let index = field.Count
                let phase = float (2 * i + (if sign > 0.0 then 0 else 1)) * 2.39996
                let axis = Vec3.normalize (Vec3(cos phase, 0.6, sin phase))
                let tint = 0.78 + 0.18 * cos (phase * 3.0)
                if AsteroidField.add field (sign * x) (8000.0 + y) (sign * z) 0.0 0.0 0.0 radius
                       axis.X axis.Y axis.Z (0.035 + 0.02 * sin phase) phase
                       (tint * 0.94) tint (tint * 1.08) (index % AsteroidField.Variants) then
                    // Unzerstörbar. Ein zerplatzender Fels würde das Feld umsortieren.
                    field.Data.[index * AsteroidField.Stride + 15] <- 1e9f

    let private createLauncher () =
        { Lock = 0.0; Target = -1; Ammo = Missiles.MaxAmmo; Reload = 0.0; ReadyAt = 0.0; Mount = 0
          Flares = DuelWeapons.FlareCapacity; FlareReload = 0.0; FlareReadyAt = 0.0 }

    let private createRack (side: Side) =
        let rack = Missiles.create ()
        missileProfile side.Missile |> Option.iter (Missiles.setProfile rack)
        rack

    let private prepare (side: Side) (ship: Ship) pilot slot position heading phase =
        Mission.resetPlayer ship
        DuelFlight.configureLoadout ship side.Hull (if side.Kit = BeamKit then 0 else side.Kit) pilot
        Ship.reset ship position (Quat.lookRotation heading Vec3.up)
        ship.PilotProfile <- true
        ship.Systems.Enabled <- true
        ship.Juice.Skin <- VrakSystems.yardSkin side.Hull
        ship.Controls.Throttle <- 0.75
        ship.Velocity <- Quat.forward ship.Rotation * (ship.CruiseSpeed * ship.Controls.Throttle)
        let style = if side.Style >= 1 && side.Style <= 3 then enum<PilotTactics.Style> side.Style else PilotTactics.Style.Classic
        { Ship = ship; Slot = slot; Skill = side.Skill; Phase = phase; BreakUntil = 0.0; Passes = 0; ExposedFor = 0.0; ExtendUntil = 0.0; Extends = 0
          Style = style; Tactics = PilotTactics.create (); Pair = TeamTactics.create ()
          Watch = CombatThreat.create (); Launcher = createLauncher (); Defense = PointDefense.create (); ShelterUntil = -20.0
          // Sturmfalke und Khar-Vulkath bündeln vier Rohre statt zwei. Die Mhor-Ghalath
          // hat ihren eigenen Strahl im Schlund und bekommt keinen zweiten.
          Beam = (if side.Kit = BeamKit && ship.Mhor.IsNone then
                      Some (Beam.create (Beam.fighter (ship.LaserDamage * (if ship.IsDaaFrigate || ship.IsKhar then 2.0 else 1.0))))
                  else None)
          Connected = false; BeamTarget = -1; Crossing = 0.0
          AvoidUntil = 0.0; Ready = 0.0; Escape = Vec3.zero }

    let private createStats () =
        { Shots = 0; Hits = 0; Damage = 0.0; Missiles = 0; MissileHits = 0; MissileDamage = 0.0
          Flares = 0; Diverted = 0; Intercepts = 0; ShieldBreaks = 0; Disabled = 0 }

    let create (config: Config) =
        let world = World.create config.Red.Count
        if config.Belt then seedBelt world.Asteroids
        let blue = createStats ()
        let red = createStats ()
        let stats team = if team = Team.Enemy then red else blue
        world.LaserTrial <- Some {
            EnemiesFirst = config.Seed &&& 1 = 1
            Fired = fun team count ->
                let s = stats team
                s.Shots <- s.Shots + count
            Hit = fun team damage ->
                let s = stats team
                s.Hits <- s.Hits + 1
                s.Damage <- s.Damage + damage }

        // 2n und 2n+1 tauschen die Ausgangslagen. Immer vier Lose ziehen,
        // damit auch 1 gegen 2 seinen gespiegelten Rückkampf bekommt.
        let rng = Rng(((config.Seed >>> 1) * -1640531535) ^^^ 0x41C64E6D)
        let draws =
            Array.init 4 (fun _ ->
                rng.Range(-0.75, 0.75), rng.Range(-0.38, 0.38), rng.Range(0.0, 2.0 * System.Math.PI))
        let distance = rng.Range(185.0, 265.0)
        let deploy side team index ship =
            // Auch die Weltposition tauschen. So rechnet der Rückflug mit exakt
            // denselben Achsen, selbst nach mehreren aufeinanderfolgenden Rollen.
            let lane = team ^^^ (config.Seed &&& 1)
            let sign = if lane = 0 then 1.0 else -1.0
            let x, y, phase = draws.[2 * lane + index]
            let offset = if side.Count = 1 then 0.0 elif index = 0 then -32.0 else 32.0
            let position = Vec3(sign * offset, 8000.0, sign * distance)
            let heading = Vec3.normalize (Vec3(sign * x, y, -sign))
            prepare side ship world.Pilot index position heading phase
        let allies =
            Array.init config.Blue.Count (fun i ->
                let ship = if i = 0 then world.Player else { Ship.createPlayer () with Team = Team.Wingman }
                if i = 1 then world.Wingman <- Some ship
                deploy config.Blue 0 i ship)
        let enemies = world.Enemies |> Array.mapi (deploy config.Red 1)
        { Config = config; World = world; BlueStats = blue; RedStats = red
          Blue = allies; Red = enemies; BlueRack = createRack config.Blue; RedRack = createRack config.Red
          LastShot = 0; LastHit = 0; LastHull = 0; Tick = 0; Outcome = 0 }

    // Laborwaffen haben einen längeren Anflug als die Späherkanone.
    let private turnIn = 330.0
    let private passDuration = CombatThreat.breakDuration
    /// Pause zwischen zwei Vorbeiflügen, damit das Schiff erst wieder eindreht.
    let private reattack = 1.0
    /// Nach dem ersten Vorbeiflug nur noch bei engem Gegenkurs ohne Boost abdrehen.
    let private repeatPass = 50.0
    let private repeatDuration = 0.8
    let private repeatClosing = 25.0

    let private threat = JS.Constructors.Float32Array.Create 3

    // Wie im Asteroidenfeld des Trainings. Abdrehen vor einem Felsen auf dem
    // aktuellen Kurs, bei hoher Dringlichkeit auch bremsen und Feuer einstellen.
    let private avoidRocks (world: World) (ship: Ship) =
        let speed = Vec3.length ship.Velocity
        let heading = if speed > 5.0 then ship.Velocity / speed else Quat.forward ship.Rotation
        let p = ship.Position
        let danger = AsteroidField.findThreat world.Asteroids p.X p.Y p.Z heading.X heading.Y heading.Z
                        (38.0 + speed * 1.55) (ship.Radius + 7.0) threat
        if danger > 0.17 then
            let away = Vec3(float threat.[0], float threat.[1], float threat.[2])
            let c = ship.Controls
            AI.steerTowards ship (Vec3.normalize (away + heading * 0.42)) 1.25
            c.Boost <- false
            c.Throttle <- min c.Throttle 0.56
            if danger > 0.5 then c.Fire <- false
            if danger > 0.7 && speed > 27.0 then c.Brake <- true

    // Mit schwachem Schild hinter einen großen Felsen, bis die Ladung zurück ist.
    let private takeCover (world: World) (pilot: Pilot) (target: Ship) now =
        let ship = pilot.Ship
        if ship.Shield < 0.2 * ship.MaxShield && now > pilot.ShelterUntil + 8.0 then
            pilot.ShelterUntil <- now + 9.0
        if now < pilot.ShelterUntil && ship.Shield < 0.45 * ship.MaxShield then
            match CombatCover.shelter world ship target.Position 270.0 with
            | Some point ->
                let offset = point - ship.Position
                let c = ship.Controls
                c.Fire <- false
                c.Boost <- false
                c.Brake <- Vec3.lengthSq offset < 22.0 * 22.0
                c.Throttle <- if c.Brake then 0.0 else 0.85
                AI.steerTowards ship (Vec3.normalize offset) 1.4
            | None -> ()

    /// Der Skir-Uzath schießt nur, wenn der Stachel ankommen kann. Sitzt er, hält der Pilot fest,
    /// schwingt hinter die Beute und reißt ihn heraus, sobald das Gift wirkt.
    let private cling (world: World) (pilot: Pilot) now =
        let ship = pilot.Ship
        let c = ship.Controls
        match ship.Skir with
        | Some state when Ship.stings ship ->
            match state.Stage with
            | SkirSystems.Flying -> c.Fire <- true
            | SkirSystems.Hooked ->
                match Foes.at world ship state.Prey with
                | Some prey when state.Catch = SkirSystems.Ship ->
                    let rip = ship.LaserDamage * SkirSystems.rip state.Venom
                    // Wer selbst Schild braucht, saugt weiter. Anfänger warten, bis der Stachel von selbst reißt.
                    let hungry = prey.Shield > 0.0 && ship.Shield < 0.6 * ship.MaxShield
                    let finish = prey.Shield <= 0.0 && prey.Hull < 0.9 * rip
                    let full = pilot.Skill > 0 && state.Venom >= 1.0 && not hungry
                    c.Fire <- not (finish || full)
                    pilot.BreakUntil <- min pilot.BreakUntil now
                    pilot.ExtendUntil <- min pilot.ExtendUntil now
                    // Der tote Winkel liegt hinter der Beute, etwas zur eigenen Seite versetzt.
                    let q = prey.Rotation
                    let lane = if pilot.Phase < System.Math.PI then 1.0 else -1.0
                    let berth = prey.Position + Quat.rotateVec3 q (Vec3(lane * 14.0, 9.0, 58.0)) + prey.Velocity * 0.35
                    let offset = berth - ship.Position
                    let distance = Vec3.length offset
                    c.Brake <- false
                    c.Throttle <- 1.0
                    c.Boost <- distance > 110.0
                    if distance > 1.0 then AI.steerTowards ship (offset * (1.0 / distance)) 1.5
                | _ -> c.Fire <- false
            | _ -> ()
        | _ -> ()

    /// Die Nesh-Arakath wirft, sobald der Gegner in guter Weite vor ihr liegt, und legt einem
    /// Verfolger das Netz in den Weg. Ein Netz behält sie dabei für den Angriff.
    let private weave (pilot: Pilot) (target: Ship) now =
        let ship = pilot.Ship
        // Hängt die Beute im Netz, bleibt der Pilot dran, statt weit vorbeizuziehen.
        if ship.Nesh.IsSome && NeshSystems.held target.Web then
            pilot.BreakUntil <- min pilot.BreakUntil now
            pilot.ExtendUntil <- min pilot.ExtendUntil now
        match ship.Nesh with
        | Some state when state.Stock > 0 && state.Pause <= 0.0 && NeshSystems.catchable target.Web &&
                          not (state.Nets |> Array.exists (fun net -> net.Stage = NeshSystems.Flying)) ->
            let delta = target.Position - ship.Position
            let distance = max 1.0 (Vec3.length delta)
            let forward = Quat.forward ship.Rotation
            let lead = Vec3.normalize (delta + (target.Velocity - ship.Velocity) * (distance / NeshSystems.netSpeed))
            let reach = NeshSystems.netRange * (0.55 + 0.10 * float pilot.Skill)
            if distance > 35.0 && distance < reach && Vec3.dot forward lead > cos (0.24 - 0.04 * float pilot.Skill) then
                state.Throw <- true
            elif pilot.Skill > 0 && state.Stock > 1 && distance < 240.0 && Vec3.dot forward delta < -0.7 * distance &&
                 Vec3.dot (Quat.forward target.Rotation) delta < -0.94 * distance then
                state.Throw <- true
                state.Lay <- true
        | _ -> ()

    /// Die Vrak-Ghulath weicht ihre Beute ein und springt erst, wenn der Rüssel durchkommt oder ein
    /// Stich dafür reicht. Treibt ein leeres Schiff in Reichweite, schleudert sie es auf den nächsten.
    let private hunt (world: World) (pilot: Pilot) (target: Ship) now =
        let ship = pilot.Ship
        match ship.Vrak with
        | Some state when not (VrakSystems.busy state) ->
            let ready = VrakCombat.ripeness ship target
            let distance = Vec3.distance target.Position ship.Position
            // Halb aufgeweichte Beute lässt sie nicht mehr ziehen.
            if ready > 0.7 then
                pilot.BreakUntil <- min pilot.BreakUntil now
                pilot.ExtendUntil <- min pilot.ExtendUntil now
            if state.Rest <= 0.0 && distance < VrakSystems.leapRange * (0.75 + 0.10 * float pilot.Skill) &&
               (ready >= 1.0 || (pilot.Skill > 0 && ready > 0.82)) then
                state.Pounce <- VrakCombat.quarry world ship state.Favored = state.Favored
            elif state.Pause <= 0.0 && distance > 60.0 && distance < 0.6 * VrakSystems.flingRange then
                let aimed = Vec3.dot (Quat.forward ship.Rotation) (target.Position - ship.Position) > 0.985 * distance
                if aimed && (VrakSystems.throwable state ship.Position).IsSome then state.Fling <- true
        | _ -> ()

    /// Im Netz und unter dem Rüssel befreit sich ein geübter Pilot mit einer Rolle.
    let private struggle (pilot: Pilot) =
        if pilot.Skill > 0 && (NeshSystems.held pilot.Ship.Web || VrakSystems.numb pilot.Ship.Juice) then
            pilot.Ship.Controls.Roll <- if pilot.Phase < System.Math.PI then 1.0 else -1.0

    let private engage (world: World) (pilot: Pilot) (target: Ship) (incoming: MissileRack) interval together duel =
        let now = world.Time
        let ship = pilot.Ship
        let c = ship.Controls
        c.Brake <- false
        let delta = target.Position - ship.Position
        let distance = Vec3.length delta
        let forward = Quat.forward ship.Rotation
        let facing = Vec3.dot forward (Vec3.normalize delta)
        let skill = float pilot.Skill
        let side = if pilot.Phase < System.Math.PI then 1.0 else -1.0
        let proficiency = PilotSkill.proficiency pilot.Skill
        // Die Mhor-Ghalath hält stand: kein Ausweichen, kein Vorbeiflug, kein Absetzen.
        let capital = ship.Mhor.IsSome
        let avoid duration direction =
            pilot.Escape <- Vec3.normalize direction
            pilot.AvoidUntil <- now + duration
            pilot.Ready <- pilot.AvoidUntil + CombatThreat.jinkWindow proficiency
            pilot.Watch.Exposure <- 0.0
        if now >= pilot.AvoidUntil then
            match CombatThreat.assess pilot.Watch world ship pilot.Slot (Some incoming) proficiency interval with
            | _ when capital -> ()
            | CombatThreat.Withdraw axis ->
                avoid (ship.ShieldRechargeDelay + 1.0) (axis * side - Vec3.normalize delta)
            // Ein laufender Vorbeiflug schafft schon Abstand. Bei stabilen
            // Schilden halten wir den eigenen Anflug, solange die Nase am Ziel ist.
            | CombatThreat.Dodge axis when now >= pilot.Ready && now >= pilot.BreakUntil &&
                                          (facing < 0.96 || ship.Shield <= 0.25 * ship.MaxShield) ->
                avoid (CombatThreat.jinkTime proficiency) (axis * side + forward * 0.3)
            | _ -> ()
        if CombatThreat.respondToHit pilot.Watch ship now proficiency &&
           not capital && not together && now >= pilot.Ready && now >= pilot.AvoidUntil && now >= pilot.BreakUntil then
            avoid passDuration (CombatThreat.breakDirection ship side)
        let passDistance =
            match pilot.Style with
            | PilotTactics.Style.Offensive -> 125.0
            | PilotTactics.Style.Defensive -> 245.0
            | _ -> 200.0
        // Wie genau die Nase des Gegners auf dieses Schiff zeigt.
        let threat = Vec3.dot (Quat.forward target.Rotation) (delta * (-1.0 / max 0.01 distance))
        let closing = Vec3.dot (ship.Velocity - target.Velocity) (delta * (1.0 / max 0.01 distance))
        // Der erste Anflug endet im weiten Vorbeiflug mit Boost. Danach dreht
        // ein Pilot nur noch auf engem Gegenkurs ab und hält sonst die Fahrt.
        let first = pilot.Passes = 0
        if not capital && now >= pilot.AvoidUntil && facing > 0.6 && threat > 0.3 &&
           (if first then distance < passDistance
            else now >= pilot.BreakUntil + reattack && distance < repeatPass && closing > repeatClosing) then
            pilot.BreakUntil <- now + (if first then passDuration else repeatDuration)
            pilot.Passes <- pilot.Passes + 1
        let behind = PilotFlight.behind threat facing
        if pilot.ExtendUntil > now && distance > PilotFlight.extendDistance pilot.Phase pilot.Extends then
            pilot.ExtendUntil <- 0.0
        if not capital && now >= pilot.AvoidUntil && now >= pilot.BreakUntil && pilot.ExtendUntil <= now &&
           PilotFlight.shouldExtend duel (pilot.Passes > 0) pilot.ExposedFor threat facing distance then
            pilot.ExtendUntil <- now + PilotFlight.extendTime
            pilot.Extends <- pilot.Extends + 1
            pilot.ExposedFor <- 0.0
        if now < pilot.AvoidUntil || now < pilot.BreakUntil then TeamTactics.clear pilot.Pair
        if pilot.Pair.Move <> TeamTactics.Free then
            PilotTactics.forget pilot.Tactics
        elif now < pilot.AvoidUntil || now < pilot.BreakUntil then
            if pilot.Style = PilotTactics.Style.Adaptive then
                PilotTactics.watch pilot.Tactics world ship target interval proficiency
            else PilotTactics.forget pilot.Tactics
        if now < pilot.AvoidUntil then
            c.Fire <- false
            c.Throttle <- 1.0
            c.Boost <- pilot.Skill = 2 || CombatThreat.lowShield ship || (ship.IsZhir && ZhirSystems.ready ship.Dart)
            AI.steerTowards ship pilot.Escape 1.5
        elif now < pilot.ExtendUntil then
            let away = PilotFlight.extendCourse ship delta distance threat now pilot.Phase
            c.Fire <- false
            c.Throttle <- 1.0
            // Im Zweikampf mit Boost. Im Team bliebe der Partner sonst allein.
            c.Boost <- duel
            AI.steerTowards ship away 1.2
        elif now < pilot.BreakUntil then
            // Am Gegner vorbeiziehen, dann aus der Distanz erneut anfliegen.
            c.Fire <- false
            c.Throttle <- 1.0
            c.Boost <- pilot.Passes = 1
            // Wer selbst bei voller Gierrate im Vorbeiflug keine 90° schafft,
            // muss beim frühen defensiven Abdrehen stärker einlenken.
            let hardTurn =
                pilot.Style = PilotTactics.Style.Defensive &&
                ship.MaxYawRate * passDuration < System.Math.PI * 0.5
            c.Yaw <- if hardTurn then 1.0 else 0.5
            c.Pitch <- side * 0.9 * c.Yaw
            c.Roll <- 0.0
        else
            let center = delta + Quat.rotateVec3 target.Rotation target.ObbCenter
            let v = target.Velocity - ship.Velocity
            // Der Strahl trifft ohne Flugzeit. Eine kleine Zeit hält die Feuerfreigabe gültig.
            let flight =
                if pilot.Beam.IsSome then 1e-3
                else
                    CombatCore.leadTime (Ship.gunProfile ship) ship.BoltSpeedScale
                        center.X center.Y center.Z v.X v.Y v.Z
            // Die Klinge wendet kurz hinter dem Ziel und schneidet es auf dem Rückweg noch einmal.
            ship.BladeReach <- if flight > 0.0 then min ZhirSystems.reach (flight + 0.12) else ZhirSystems.reach
            let linear = Vec3.mulAdd center v (max 0.0 flight)
            let tracking = PilotFlight.track world ship target flight proficiency
            let lead = if tracking then PilotTactics.driftingLead target linear flight proficiency else linear
            let error = (0.012 - 0.005 * skill) / FlightSystems.range ship.Systems
            let yaw = error * sin (now * 4.1 + pilot.Phase)
            let pitch = error * 0.55 * sin (now * 5.3 + pilot.Phase)
            let aim = Vec3.normalize (Vec3.normalize lead + Quat.rotateVec3 ship.Rotation (Vec3(yaw, pitch, 0.0)))
            ship.Convergence <- Vec3.length lead
            let reach = CombatCore.boltSpeed CombatCore.standardLaser target.BoltSpeedScale * CombatCore.standardLaser.Life
            pilot.ExposedFor <- PilotFlight.exposure pilot.ExposedFor interval threat facing distance reach
            // Ein laufender Strahl braucht die Nase am Ziel. Die akute Abwehr oben gilt weiter.
            let beaming = pilot.Beam |> Option.exists (fun beam -> beam.Charge > 0.0)
            match (if beaming || capital then None else PilotFlight.jink duel facing pilot.ExposedFor skill ship delta distance now pilot.Phase aim) with
            | Some course ->
                AI.steerTowards ship course 1.4
                c.Throttle <- 1.0
                c.Boost <- false
            | None ->
                let course = if tracking then PilotTactics.trackingCourse aim v distance proficiency else aim
                AI.steerTowards ship course (if behind then PilotFlight.pursuitGain else 0.9 + 0.18 * skill)
                // Hinter dem Gegner setzt der Pilot mit Boost nach, wenn dieser weit davonzieht.
                c.Boost <- (distance > 520.0 && facing > 0.8) || (behind && distance > 300.0)
                c.Throttle <-
                    if behind then PilotFlight.pursuitThrottle pilot.Style ship target delta distance
                    elif facing < 0.5 then PilotFlight.minThrottle
                    // Nach dem ersten Vorbeiflug auf Gegenkurs eine Wende
                    // lang Zeit zum Zielen lassen. Beide teilen sich die Strecke.
                    elif not first && threat >= 0.0 then
                        min 0.95 (max PilotFlight.minThrottle (turnIn / (2.0 * passDuration) / ship.CruiseSpeed))
                    else 0.95
                // Nah am Ziel nimmt die Fregatte Fahrt heraus, damit sie drauf bleibt.
                if capital && distance < 240.0 then c.Throttle <- min c.Throttle 0.3
            c.Fire <- flight > 0.0 && Vec3.dot forward aim > (if behind then PilotFlight.pursuitCone else AI.FireConeCos)
            // Der Schlund biegt selbst zum Ziel. Wie bei der Strahlkanone zählt sein Kegel,
            // und wer schon lädt, hält bis knapp daneben fest.
            match ship.Mhor with
            | Some mother when Ship.lances ship ->
                c.Fire <-
                    distance <= MhorSystems.lanceRange + max 0.0 closing * 0.55 &&
                    (facing >= MhorSystems.lanceCone || (mother.Lance.Charge > 0.0 && facing > 0.97))
            | _ -> ()
            // Der Stachel lenkt selbst nach, aber nur in Reichweite. Danach muss er erst wieder heim.
            if Ship.stings ship then
                c.Fire <-
                    flight > 0.0 && facing > 0.6 && Vec3.length lead < 0.92 * SkirSystems.reach &&
                    Vec3.dot forward (Vec3.normalize lead) > cos (0.13 - 0.02 * skill)
            match TeamTactics.course pilot.Pair ship target turnIn with
            | Some direction ->
                c.Fire <- false
                c.Throttle <- if pilot.Pair.Move = TeamTactics.Wait then 0.45 else 1.0
                c.Boost <- pilot.Pair.Move = TeamTactics.Support
                AI.steerTowards ship (Vec3.normalize direction) 1.4
            | None when pilot.Style <> PilotTactics.Style.Classic && pilot.Pair.Move = TeamTactics.Free ->
                PilotTactics.observe pilot.Tactics pilot.Style world ship target side interval proficiency
                match PilotTactics.apply pilot.Tactics pilot.Style ship target with
                // Ein freies Schussfenster mit stabilem Schild nutzen. Die
                // akute Abwehr oben und die Kollisionsprüfung behalten Vorrang.
                | Some direction when not c.Fire || CombatThreat.lowShield ship ->
                    c.Fire <- false
                    c.Throttle <- 1.0
                    c.Boost <- true
                    AI.steerTowards ship (Vec3.normalize direction) 1.4
                | _ -> c.Throttle <- max PilotFlight.minThrottle c.Throttle
            | None -> ()

        if world.Asteroids.Count > 0 then
            if not (Turret.clearShot world ship.Position target.Position) then c.Fire <- false
            if now >= pilot.AvoidUntil then takeCover world pilot target now
            avoidRocks world ship
        AI.avoidShips world ship
        cling world pilot now
        weave pilot target now
        hunt world pilot target now
        struggle pilot
        CombatThreat.distributePower ship (now < pilot.AvoidUntil || now < pilot.BreakUntil)
        // Die Feuerfreigabe löst den Strahl aus, wenn das Ziel in Kegel und Reichweite liegt.
        match pilot.Beam with
        | Some beam ->
            // Vorladen, sobald das Ziel in Kegel und Reichweite liegt und kein Ausweichen,
            // Vorbeiflug, Absetzen oder Warten auf den Partner läuft. Ein laufender Strahl bleibt am Ziel.
            let free = now >= pilot.AvoidUntil && now >= pilot.BreakUntil && now >= pilot.ExtendUntil &&
                       pilot.Pair.Move <> TeamTactics.Wait
            // Im Anflug so früh laden, dass der Strahl beim Eintritt in die Reichweite bereit ist.
            let reach = beam.Profile.Range + max 0.0 closing * beam.Profile.ChargeTime
            beam.Trigger <-
                (c.Fire || beam.Charge > 0.0 || free) && distance <= reach && facing >= beam.Profile.ConeCos
            c.Fire <- false
        | None -> ()

    let private count (side: Pilot[]) = side |> Array.sumBy (fun pilot -> if pilot.Ship.Alive then 1 else 0)
    let private alive n side = count side = n

    let private selectTarget world (pilot: Pilot) (opponents: Pilot[]) =
        let mutable best = infinity
        let mutable index = -1
        for i in 0 .. opponents.Length - 1 do
            let target = opponents.[i].Ship
            if target.Alive then
                let cost = if opponents.Length = 1 then 0.0 else TeamTactics.targetCost world pilot.Ship target
                if cost < best then
                    index <- i
                    best <- cost
        index

    /// Brut, Netze und Rüssel gehen zuerst auf das Ziel ihres Piloten.
    let private favour (pilot: Pilot) index =
        pilot.Ship.Mhor |> Option.iter (fun mother -> mother.Favored <- index)
        pilot.Ship.Nesh |> Option.iter (fun state -> state.Favored <- index)
        pilot.Ship.Vrak |> Option.iter (fun state -> state.Favored <- index)

    let private fly (world: World) (side: Pilot[]) (opponents: Pilot[]) (incoming: MissileRack) tick =
        // Alle Piloten einer Seite haben dasselbe Flugkönnen und denselben Takt.
        let stride = 12 - 4 * side.[0].Skill
        if tick % stride = 0 then
            let interval = float stride * dt
            // Nur noch zwei Schiffe im Gefecht.
            let duel = alive 1 side && alive 1 opponents
            let solo pilot =
                TeamTactics.clear pilot.Pair
                if pilot.Ship.Alive then
                    let index = selectTarget world pilot opponents
                    if index >= 0 then
                        favour pilot index
                        engage world pilot opponents.[index].Ship incoming interval false duel
            if side.Length = 2 && side.[0].Ship.Alive && side.[1].Ship.Alive then
                let a,b = side.[0],side.[1]
                let i,j = selectTarget world a opponents, selectTarget world b opponents
                if i >= 0 && j >= 0 then
                    let pressured p =
                        p.AvoidUntil > world.Time || (p.Ship.Shield <= 0.0 && p.Ship.Hull <= p.Ship.MaxHull * 0.42)
                    let aidA, aidB = pressured a, pressured b
                    let together = Vec3.distanceSq a.Ship.Position b.Ship.Position < 550.0 * 550.0
                    let mutable first = opponents.[i].Ship
                    let mutable second = opponents.[j].Ship
                    if together && not aidA && not aidB && world.Time >= a.BreakUntil && world.Time >= b.BreakUntil &&
                       TeamTactics.visible world a.Ship first && TeamTactics.visible world b.Ship second then
                        let skill = PilotSkill.proficiency a.Skill
                        TeamTactics.approach world.Time turnIn 0 skill a.Pair a.Ship first 1 skill b.Pair b.Ship second
                    else
                        TeamTactics.clear a.Pair
                        TeamTactics.clear b.Pair
                        if together && aidB && not aidA && world.Time >= a.BreakUntil &&
                           TeamTactics.visible world a.Ship second then
                            first <- second
                            TeamTactics.support a.Pair 1 first
                        elif together && aidA && not aidB && world.Time >= b.BreakUntil &&
                             TeamTactics.visible world b.Ship first then
                            second <- first
                            TeamTactics.support b.Pair 0 second
                    favour a i
                    favour b j
                    engage world a first incoming interval together false
                    engage world b second incoming interval together false
            else
                for pilot in side do solo pilot


    // Das Flugprofil gilt für beide Plätze einer Staffel, auch beim Seitenwechsel.
    let private wraithStep ship dt = DuelFlight.step ship DuelFlight.WraithHull true false 0.0 0.0 dt
    let private flight (side: Side) = if side.Hull = DuelFlight.WraithHull then wraithStep else Flight.step

    // Raketen: Zielaufschaltung im Kegel des Profils, ein Flugkörper je Pilot.
    // Ein Rekrut braucht länger für die Aufschaltung. Den Wurfzeitpunkt der Fackel
    // teilt das Labor mit Training und Kampagne (CombatThreat.flareTime).
    let private lockScale = [| 1.3; 1.0; 0.75 |]
    let private minRange = 60.0
    let private relaunch = 2.0
    let private level skill = max 0 (min 2 skill)

    let private reload (l: Launcher) =
        if l.Ammo < Missiles.MaxAmmo then
            l.Reload <- l.Reload + dt
            if l.Reload >= Missiles.ReloadInterval - 1e-9 then
                l.Reload <- l.Reload - Missiles.ReloadInterval
                l.Ammo <- l.Ammo + 1
        else l.Reload <- 0.0
        if l.Flares < DuelWeapons.FlareCapacity then
            l.FlareReload <- l.FlareReload + dt
            if l.FlareReload >= DuelWeapons.FlareReload - 1e-8 then
                l.Flares <- l.Flares + 1
                l.FlareReload <- max 0.0 (l.FlareReload - DuelWeapons.FlareReload)
        else l.FlareReload <- 0.0

    /// Das am genauesten vor der Nase liegende Ziel in Reichweite und freier Sicht.
    let private seek (world: World) (ship: Ship) (profile: MissileProfile) (targets: Pilot[]) =
        let forward = Quat.forward ship.Rotation
        let range = profile.Range * FlightSystems.range ship.Systems
        let mutable best = profile.LockCos
        let mutable index = -1
        for i in 0 .. targets.Length - 1 do
            let target = targets.[i].Ship
            if target.Alive then
                let offset = target.Position - ship.Position
                let distance = Vec3.length offset
                if distance >= minRange && distance <= range then
                    let cosine = Vec3.dot offset forward / distance
                    if cosine >= best && Turret.clearShot world ship.Position target.Position then
                        best <- cosine
                        index <- i
        index

    let private launch (s: State) (side: Side) (rack: MissileRack) (pilots: Pilot[]) (targets: Pilot[]) (stats: Stats) =
        match missileProfile side.Missile with
        | None -> ()
        | Some profile ->
            let world = s.World
            let mounts = MissileVisuals.mounts side.Hull
            for p in pilots do
                let l, ship = p.Launcher, p.Ship
                let body = rack.Missiles.[p.Slot]
                // Die Nesh-Arakath hat statt der Raketen ihre Netze, die Vrak-Ghulath ihren Rüssel.
                let index = if ship.Alive && ship.Nesh.IsNone && ship.Vrak.IsNone then seek world ship profile targets else -1
                if index <> l.Target then
                    l.Target <- index
                    l.Lock <- 0.0
                if index >= 0 then
                    l.Lock <- min 1.0 (l.Lock + dt / (profile.LockSeconds * lockScale.[level p.Skill]))
                    if l.Lock >= 1.0 - 1e-9 && l.Ammo > 0 && world.Time >= l.ReadyAt && not body.Alive then
                        let forward = Quat.forward ship.Rotation
                        let origin =
                            if mounts.Length = 0 then Vec3.mulAdd ship.Position forward (ship.Radius + 0.5)
                            else
                                let mount = mounts.[l.Mount % mounts.Length]
                                l.Mount <- l.Mount + 1
                                ship.Position + Quat.rotateVec3 ship.Rotation mount
                        Missiles.release body profile ship origin forward index
                        l.Ammo <- l.Ammo - 1
                        l.Lock <- 0.0
                        l.ReadyAt <- world.Time + max profile.Cooldown relaunch
                        stats.Missiles <- stats.Missiles + 1
                else l.Lock <- 0.0

    /// Ein Täuschkörper lenkt alle Raketen ab, die gerade auf dieses Schiff zufliegen.
    let private defend (s: State) (side: Side) (pilots: Pilot[]) (incoming: MissileRack) (stats: Stats) =
        if side.Flares then
            let world = s.World
            for p in pilots do
                let l, ship = p.Launcher, p.Ship
                if ship.Alive && l.Flares > 0 && world.Time >= l.FlareReadyAt then
                    let proficiency = PilotSkill.proficiency p.Skill
                    let window = CombatThreat.flareTime proficiency
                    let mutable threatened = false
                    for m in incoming.Missiles do
                        if m.Alive && CombatThreat.noticed m proficiency &&
                           CombatThreat.missileEta world ship p.Slot m <= window then
                            threatened <- true
                    if threatened then
                        let decoy, drift = Missiles.flare ship (if p.Phase < System.Math.PI then -1.0 else 1.0)
                        for m in incoming.Missiles do
                            if m.Alive && m.Decoy.IsNone && m.Target = p.Slot then
                                Missiles.seduce m decoy drift
                        l.Flares <- l.Flares - 1
                        l.FlareReadyAt <- world.Time + DuelWeapons.FlareCycle
                        stats.Flares <- stats.Flares + 1

    // Wie Missiles.update, aber gegen die Schiffe der anderen Staffel. Felsen
    // und Täuschkörper fangen den Flugkörper ab, eigene Schiffe nicht.
    let private flyMissiles (s: State) (rack: MissileRack) (targets: Pilot[]) (stats: Stats) (defender: Stats) =
        let world = s.World
        for m in rack.Missiles do
            let target =
                if m.Target >= 0 && m.Target < targets.Length && targets.[m.Target].Ship.Alive then
                    Some targets.[m.Target].Ship
                else None
            // Eine ausgebrannte Fackel ohne Ziel im Suchkegel zählt als Ablenkung.
            if Missiles.expire world m target = 2 then
                let p = m.Position
                Effects.sparks world p.X p.Y p.Z 22 1.0 0.58 0.18
                defender.Diverted <- defender.Diverted + 1
            if m.Alive then
                let mutable struck = -1
                let mutable decoyed = false
                let sweep (a: Vec3) (b: Vec3) t0 t1 =
                    let mutable nearest = 2.0
                    struck <- -1
                    decoyed <- false
                    for i in 0 .. targets.Length - 1 do
                        let e = targets.[i].Ship
                        if e.Alive then
                            let t = Missiles.sweepSphere e.PrevPosition e.Position (e.Radius + m.Profile.FuseRadius) a b t0 t1
                            if t >= 0.0 && t < nearest then
                                nearest <- t
                                struck <- i
                    match m.Decoy with
                    | Some pos ->
                        let t = Missiles.sweepSphere pos (Vec3.mulAdd pos m.DecoyVelocity dt) 3.0 a b t0 t1
                        if t >= 0.0 && t < nearest then
                            nearest <- t
                            struck <- -1
                            decoyed <- true
                    | None -> ()
                    let rock = Missiles.firstRock world.Asteroids a b
                    if rock < nearest then
                        nearest <- rock
                        struck <- -1
                        decoyed <- false
                    if nearest <= 1.0 then nearest else -1.0
                let start, velocity =
                    match m.Decoy, target with
                    | Some pos, _ -> Some pos, m.DecoyVelocity
                    | _, Some e -> Some e.PrevPosition, e.Velocity
                    | _ -> None, Vec3.zero
                let hit = Missiles.advance m dt start velocity sweep
                if m.Alive then m.Decoy <- m.Decoy |> Option.map (fun pos -> Vec3.mulAdd pos velocity dt)
                MissileVisuals.record world m
                if hit then
                    let p = m.Position
                    Effects.sparks world p.X p.Y p.Z 22 1.0 0.58 0.18
                    if struck >= 0 then
                        let ship = targets.[struck].Ship
                        let before = ship.Hull + ship.Shield
                        Damage.hitShipAt world ship m.Profile.Damage false m.Profile.Effect m.Velocity (m.Position - ship.Position)
                        stats.MissileHits <- stats.MissileHits + 1
                        stats.MissileDamage <- stats.MissileDamage + max 0.0 (before - (ship.Hull + ship.Shield))
                    elif decoyed then defender.Diverted <- defender.Diverted + 1

    // Wie BeamCombat.ship, aber gegen die nächste Gegnerin im Kegel und mit einem
    // Kegel, der der Nase folgt. Felsen unterbrechen den Strahl wie einen Bolzen.
    let private fireBeams (s: State) (pilots: Pilot[]) (targets: Pilot[]) (stats: Stats) =
        let world = s.World
        for p in pilots do
            match p.Beam with
            | None -> ()
            | Some beam ->
                let ship = p.Ship
                let hit index exposure =
                    let target = targets.[index].Ship
                    if exposure > 0.0 && target.Alive then
                        let before = target.Hull + target.Shield
                        Damage.hitShipFrom world target (Beam.damage beam.Profile target.Shield exposure) false
                            ShipBreakup.Cause.Beam (target.Position - ship.Position)
                        stats.Damage <- stats.Damage + max 0.0 (before - (target.Hull + target.Shield))
                        if not p.Connected then
                            p.Connected <- true
                            stats.Hits <- stats.Hits + 1
                // Reißt der Strahl vor dem nächsten 5-Hz-Takt ab, zählt die bereits
                // gehaltene Zeit noch. Beam.advance würde sie sonst verwerfen.
                let flush () =
                    if beam.Firing && beam.Exposure > 0.0 && p.BeamTarget >= 0 then hit p.BeamTarget beam.Exposure
                if not ship.Alive || not beam.Trigger then
                    if ship.Alive then flush ()
                    Beam.advance beam 0.0 dt |> ignore
                else
                    beam.Axis <- Quat.forward ship.Rotation
                    beam.Emitter <- ship.Position + Quat.rotateVec3 ship.Rotation ship.GunRight
                    let a = beam.Emitter
                    let mutable best = -1
                    let mutable nearest = infinity
                    for i in 0 .. targets.Length - 1 do
                        let target = targets.[i].Ship
                        let offset = target.Position - ship.Position
                        let distance = Vec3.length offset
                        if target.Alive && distance < nearest && Beam.inCone beam offset distance then
                            let b = target.Position
                            let t = Collision.segmentObb target a.X a.Y a.Z b.X b.Y b.Z 0.0
                            let impact = Vec3.lerp a b (if t >= 0.0 then t else 1.0)
                            if BeamCombat.clear world a impact then
                                best <- i
                                nearest <- distance
                                beam.Impact <- impact
                    // Wie schnell das Ziel quer zum Strahl zieht. Ein querendes Ziel verteilt die Energie.
                    if best >= 0 then
                        let target = targets.[best].Ship
                        let offset = target.Position - ship.Position
                        p.Crossing <- Vec3.length (Vec3.cross offset (target.Velocity - ship.Velocity)) / Vec3.length offset
                    let idle = beam.Charge <= 0.0
                    // Vorladen beim Eindrehen. Erst der geladene Strahl braucht ein Ziel im Kegel.
                    // Ein geladener Strahl brennt bis zum nächsten Entschluss des Piloten weiter, auch
                    // ohne Ziel im Kegel. Das kostet Hitze, erspart im Anflug aber die Sperre.
                    let strength =
                        if best >= 0 then Beam.power beam.Profile nearest * Beam.dwell beam.Profile p.Crossing
                        else 1e-9
                    // Bei Zielverlust oder Zielwechsel die gehaltene Zeit dem bisherigen Ziel gutschreiben.
                    if best <> p.BeamTarget then
                        flush ()
                        beam.Exposure <- 0.0
                        beam.TickTime <- 0.0
                    if best >= 0 then p.BeamTarget <- best
                    let exposure = Beam.advance beam strength dt
                    if idle && beam.Charge > 0.0 then
                        stats.Shots <- stats.Shots + 1
                        p.Connected <- false
                    if best >= 0 then hit best exposure

    let private faults (pilots: Pilot[]) =
        pilots |> Array.map (fun p ->
            let mutable mask = 0
            for i in 0 .. p.Ship.Systems.Faults.Length - 1 do
                if p.Ship.Systems.Faults.[i] > 0.0 then mask <- mask ||| (1 <<< i)
            mask)

    let private countFailures (pilots: Pilot[]) (before: int[]) (attacker: Stats) =
        let after = faults pilots
        for i in 0 .. pilots.Length - 1 do
            let mutable fresh = after.[i] &&& ~~~before.[i]
            while fresh <> 0 do
                if pilots.[i].Ship.Alive then attacker.Disabled <- attacker.Disabled + 1
                fresh <- fresh &&& (fresh - 1)

    let private weapons (s: State) =
        // Dieselbe Reihenfolge wie bei den Bordwaffen, damit der Seitentausch gleich rechnet.
        let blue = s.Config.Blue, s.Blue, s.BlueRack, s.BlueStats, s.Red, s.RedRack, s.RedStats
        let red = s.Config.Red, s.Red, s.RedRack, s.RedStats, s.Blue, s.BlueRack, s.BlueStats
        let order = if s.Config.Seed &&& 1 = 1 then [| red; blue |] else [| blue; red |]
        for _, pilots, _, stats, targets, _, _ in order do fireBeams s pilots targets stats
        for side, pilots, _, stats, _, incoming, _ in order do defend s side pilots incoming stats
        for _, pilots, _, stats, _, incoming, _ in order do
            for p in pilots do
                if p.Ship.IsDaaFrigate || p.Ship.IsRaupe || p.Ship.Mhor.IsSome then
                    let threats = incoming.Missiles |> Array.filter (fun m -> m.Alive && m.Target = p.Slot)
                    stats.Intercepts <- stats.Intercepts + PointDefense.update s.World p.Ship p.Defense threats dt
        for side, pilots, rack, stats, targets, _, _ in order do launch s side rack pilots targets stats
        for _, _, rack, stats, targets, _, defender in order do flyMissiles s rack targets stats defender
        for p in Array.append s.Blue s.Red do reload p.Launcher

    let step (s: State) =
        if s.Outcome = 0 then
            s.World.Events.Clear()
            fly s.World s.Blue s.Red s.RedRack s.Tick
            fly s.World s.Red s.Blue s.BlueRack s.Tick
            let blueFaults, redFaults = faults s.Blue, faults s.Red
            let shots = s.BlueStats.Shots + s.RedStats.Shots + s.BlueStats.Missiles + s.RedStats.Missiles
            let hits = s.BlueStats.Hits + s.RedStats.Hits + s.BlueStats.MissileHits + s.RedStats.MissileHits
            let blue = flight s.Config.Blue
            Physics.stepWithFlights s.World dt blue blue (flight s.Config.Red)
            weapons s
            countFailures s.Blue blueFaults s.RedStats
            countFailures s.Red redFaults s.BlueStats
            s.Tick <- s.Tick + 1
            for event in s.World.Events do
                match event with
                | ShipHit(victim, _, _, hull, broken, _) ->
                    let attacker = if victim = Team.Enemy then s.BlueStats else s.RedStats
                    if broken then attacker.ShieldBreaks <- attacker.ShieldBreaks + 1
                    if hull > 0.0 then s.LastHull <- s.Tick
                | _ -> ()
            if s.BlueStats.Shots + s.RedStats.Shots + s.BlueStats.Missiles + s.RedStats.Missiles > shots then
                s.LastShot <- s.Tick
            if s.BlueStats.Hits + s.RedStats.Hits + s.BlueStats.MissileHits + s.RedStats.MissileHits > hits then
                s.LastHit <- s.Tick
            s.Outcome <-
                match count s.Blue > 0, count s.Red > 0 with
                | true, false -> 1
                | false, true -> 2
                | false, false -> 3
                | _ when s.Tick >= int (duration / dt) -> 3
                | _ -> 0
