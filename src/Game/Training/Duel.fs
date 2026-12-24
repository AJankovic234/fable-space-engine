namespace SpaceEngine

open System

/// Eine Trainingsrunde besitzt ihre eigene Welt inklusive Zufallsgenerator.
/// Gleicher Anflug und gleicher Pilot für beide Flugprofile, unabhängig vom Spielstand.
module Duel =
    type Phase = Briefing | Countdown | Flying | Paused | Debrief

    [<Literal>]
    let TeamDuration = 180.0

    /// Wählbare Bordwaffen im freien Training, wie im Gefechtslabor ohne Strahlkanone.
    let kits = [| 0; 2; 4; 5; 6; 10; 11; ShipCatalog.ChenChen |]

    let missileNames = [| "Abfangrakete"; "Abfangrakete Mk II"; "Späherrakete" |]

    /// Zahlen für das Debrief am Rundenende.
    type Report =
        { /// Sekunden, in denen ein Späher die Nase auf dich hielt oder dich erfasste.
          mutable Exposed: float
          mutable SystemsHit: int
          /// Bitmaske der getroffenen Gegnersysteme, Bit = FlightSystems.Part.
          mutable HitParts: int
          mutable SystemsLost: int
          mutable LostParts: int
          /// Menschen, die eine feindliche Vrak-Ghulath auf dem Rücken hatte, und davon gerettete.
          mutable Captives: int
          mutable Rescued: int
          /// Störungen am Ende des letzten Schritts, damit jeder Ausfall genau einmal zählt.
          mutable EnemyFaults: int
          mutable PlayerFaults: int }

    type State =
        { World: World
          Brains: AiBrain[]
          Hull: int
          Kit: int
          Missile: int
          Skill: int
          Experimental: bool
          Wing: Wingman.State option
          Weapons: DuelWeapons.State
          Cues: CombatCues.State
          Tactics: DuelTactics.State
          /// Leer gegen Späher, sonst je Gegner der Jagdinstinkt einer Vrak-Ghulath.
          Hunters: DuelHunter.Pilot[]
          Arena: DuelArena.State
          Feedback: DuelFeedback.State
          Exercise: DuelExercises.State option
          Report: Report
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
          /// Wann der Kampf entschieden war, -1 vorher. Danach dürfen noch Kapseln geborgen werden.
          mutable Decided: float
          mutable FinishDelay: float
          mutable FinishTime: float }

    let private hullNames = [| "Kutter"; "Lastkahn"; "Sperber"; "Eisvogel"; "Sturmfalke"; "Sozialraupe"; "Khar-Vulkath"; "Zhir-Ikath"; "Mhor-Ghalath"; "Skir-Uzath"; "Nesh-Arakath"; "Vrak-Ghulath" |]

    let shipName hull = if hull >= 0 && hull < hullNames.Length then hullNames.[hull] else "Wraith"

    let kitName kit = if kit = 0 then "Bordkanone" else ShipCatalog.kits.[kit].Name.Replace(" (Forschung)", "")

    /// Ohne Kit tragen die Alien-Schiffe ihre gewachsenen Waffen.
    let gunFor hull kit =
        if kit <> 0 then kitName kit
        elif hull = ShipCatalog.Khar then "Partikelwerfer"
        elif hull = ShipCatalog.Zhir then "Sichelwerfer"
        elif hull = ShipCatalog.Mhor then "Schlund"
        elif hull = ShipCatalog.Skir then "Sehnenstachel"
        elif hull = ShipCatalog.Nesh then "Giftdornen"
        elif hull = ShipCatalog.Vrak then "Speichel"
        else kitName kit

    let missileName missile = missileNames.[max 0 (min 2 missile)]

    /// Die schweren Schiffe der Schen tragen statt der Abfangrakete eigene Sporentorpedos.
    let spores hull = hull = ShipCatalog.Khar || hull = ShipCatalog.Mhor

    let missileFor hull missile =
        if hull = ShipCatalog.Nesh then (if missile = 1 then "Wurfnetz Mk II" else "Wurfnetz")
        elif hull = ShipCatalog.Vrak then (if missile = 1 then "Rüssel Mk II" else "Rüssel")
        elif spores hull && missile = 0 then MissileProfiles.spore.Name else missileName missile

    /// 0 Abfangrakete oder Sporentorpedo, 1 Mk II mit größerem Magazin wie im Hauptspiel, 2 Späherrakete.
    let private arm (rack: MissileRack) hull missile =
        match missile with
        | 1 -> Missiles.configure rack true false
        | 2 -> Missiles.setProfile rack MissileProfiles.scout
        | _ when spores hull -> Missiles.loadSpores rack
        | _ -> ()
        rack.Ammo <- rack.Capacity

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

    /// Jagt hier eine Vrak-Ghulath?
    let hunted s = s.Hunters.Length > 0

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
                Style = PilotTactics.Style.Classic
                Skill = PilotSkill.proficiency skill }
        EnemyProfiles.configure enemy brain.Role 0
        enemy.MaxHull <- 100.0
        enemy.MaxShield <- 50.0
        enemy.CruiseSpeed <- 60.0
        enemy.LaserDamage <- 10.0
        enemy.FireInterval <- 0.22
        enemy.ShieldRechargeDelay <- 6.0
        // Rund neun Sekunden bis zur Laserreichweite bei Startschub. Die
        // Anflugachsen liegen neben dem Visier und auf verschiedenen Höhen.
        let offset =
            match index with
            | 0 -> Vec3(330.0, -180.0, -1500.0)
            | 1 -> Vec3(-370.0, 185.0, -1610.0)
            | 2 -> Vec3(720.0, 90.0, -1380.0)
            | _ -> Vec3(-760.0, -110.0, -1450.0)
        let spawn = origin + offset
        Ship.reset enemy spawn (Quat.lookRotation (origin - spawn) Vec3.unitY)
        enemy.Velocity <- Quat.forward enemy.Rotation * 42.0
        AI.reset brain enemy origin
        brain.AlertRange <- 400.0 + 225.0 * brain.Skill
        brain

    /// Macht aus dem Späher eine Vrak-Ghulath mit den Werten aus der Werft und Gefangenen auf dem Rücken.
    let private infest count (brain: AiBrain) (enemy: Ship) =
        let position, rotation = enemy.Position, enemy.Rotation
        Mission.resetPlayer enemy
        DuelFlight.configureLoadout enemy ShipCatalog.Vrak 0 (PilotSkills.create ())
        Ship.reset enemy position rotation
        enemy.ShieldRechargeDelay <- 6.0 * ShipCatalog.hullDelay ShipCatalog.Vrak 0 / Combat.ShieldRegenDelay
        // Sie fliegt wie ein Schiff aus der Werft und kann sich selbst aus Netz und Rüssel rollen.
        enemy.PilotProfile <- true
        enemy.Juice.Skin <- VrakSystems.yardSkin ShipCatalog.Vrak
        enemy.Velocity <- Quat.forward enemy.Rotation * 42.0
        DuelHunter.load enemy (DuelHunter.carried count)
        AI.reset brain enemy DuelArena.origin

    let private createSized hunters scouts hull kit missile skill experimental paired style belt =
        let world = World.create scouts
        let player = world.Player
        // Abseits der Stationskollision. Ausrichtung und Anflugtempo bleiben reproduzierbar.
        let origin = DuelArena.origin
        DuelFlight.configureLoadout player hull kit (PilotSkills.create ())
        Ship.reset player origin Quat.identity
        // Im Einzelkampf hat das Schild zwischen zwei Anflügen länger Zeit als im Schwarm.
        player.ShieldRechargeDelay <- 6.0 * ShipCatalog.hullDelay (DuelFlight.catalogHull hull) 0 / Combat.ShieldRegenDelay
        player.Controls.Throttle <- 36.0 / player.CruiseSpeed
        player.Velocity <- Vec3(0.0, 0.0, -36.0)
        let brains = world.Enemies |> Array.mapi (opponent origin skill)
        let wing =
            if not paired then None
            else
                let mate = Wingman.createEscort player
                mate.BoostSpeed <- 255.0 - mate.CruiseSpeed
                world.Wingman <- Some mate
                Some (Wingman.create mate "FALKE 2")
        let weapons = DuelWeapons.create world.Enemies.Length
        player.Systems.Enabled <- true
        for enemy in world.Enemies do enemy.Systems.Enabled <- true
        weapons.Rack.Mounts <- MissileVisuals.mounts hull
        arm weapons.Rack hull missile
        player.Nesh |> Option.iter (fun state ->
            NeshSystems.provision state (missile = 1) false
            NeshSystems.reset state)
        player.Vrak |> Option.iter (fun state -> VrakSystems.provision state (missile = 1) false)
        if hunters > 0 then
            for slot in 0 .. hunters - 1 do infest hunters brains.[slot] world.Enemies.[slot]
            // Holt sie eine Kapsel, bleibt das leere Schiff zurück.
            player.Juice.Skin <- VrakSystems.yardSkin hull
            wing |> Option.iter (fun mate -> mate.Ship.Juice.Skin <- VrakSystems.yardSkin 2)
        { World = world; Brains = brains; Hull = hull; Kit = kit; Missile = missile; Skill = skill; Experimental = experimental
          Wing = wing; Weapons = weapons; Cues = CombatCues.create world.Enemies.Length
          Tactics = DuelTactics.create style world.Enemies.Length
          Hunters = DuelHunter.create hunters
          Arena = DuelArena.create world belt
          Feedback = DuelFeedback.create world
          Exercise = None; Target = 0; NoAttackerUntil = 0.0
          Report = { Exposed = 0.0; SystemsHit = 0; HitParts = 0; SystemsLost = 0; LostParts = 0; EnemyFaults = 0; PlayerFaults = 0
                     Captives = hunters * DuelHunter.carried hunters; Rescued = 0 }
          Phase = Briefing; CountdownLeft = 3.0; BoostReserve = 1.0; BoostLocked = false; BoostRest = 0.0
          Drift = false; MatchSpeed = false; Shots = 0; Hits = 0; Decided = -1.0; FinishDelay = 0.0; FinishTime = 0.0 }

    /// Ein Kampf gegen die Fregatte Mhor-Ghalath wäre zu zweit schnell vorbei: Sie bekommt vier Späher.
    /// Die Nesh-Arakath bekommt zwei, damit ihr Netz etwas zusammenzunähen hat, die Vrak-Ghulath
    /// ebenso: Das leere Schiff des ersten schleudert sie auf den zweiten.
    let createLoadout hull kit missile skill experimental paired style belt =
        let scouts = if hull = ShipCatalog.Mhor then 4 elif paired || hull = ShipCatalog.Nesh || hull = ShipCatalog.Vrak then 2 else 1
        createSized 0 scouts hull kit missile skill experimental paired style belt

    /// Gegen eine Vrak-Ghulath, mit der Fregatte gegen zwei. Zu zweit kommt ein Späher mit ihr: Zwei
    /// Wanzen holen erst Falke 2 heraus und fallen dann gemeinsam über dich her. Sie jagt auf ihre
    /// eigene Art, Kampfstil und Pilotentyp der Späher gelten für sie nicht.
    let createHunt hull kit missile skill experimental paired belt =
        let hunters = if hull = ShipCatalog.Mhor then 2 else 1
        createSized hunters (if paired then 2 else hunters) hull kit missile skill experimental paired 0 belt

    let createScenario hull skill experimental paired style belt =
        createLoadout hull 0 0 skill experimental paired style belt

    let createMatch hull skill experimental paired = createScenario hull skill experimental paired 0 false

    /// Im freien Training gilt die Auswahl für beide Späher.
    let setPersonality (s: State) (selection: int) =
        if s.Exercise.IsNone && s.Phase = Briefing && not (hunted s) then
            let kind = if selection >= 1 && selection <= 4 then enum<PilotPersonality.Kind> selection else PilotPersonality.Kind.Standard
            for brain in s.Brains do PilotPersonality.set brain.Personality kind

    let create hull skill experimental = createMatch hull skill experimental false

    let createExercise hull lesson =
        // Augen und Brut der Fregatte schössen die Übungsziele von selbst ab. Geübt wird im Sperber.
        // Die Raketenübung braucht eine Aufschaltung, die Wurfnetz und Rüssel nicht haben.
        let hull = if hull = ShipCatalog.Mhor || ((hull = ShipCatalog.Nesh || hull = ShipCatalog.Vrak) && lesson = DuelExercises.Lesson.Rockets) then 2 else hull
        let s = createMatch hull 0 true (lesson = DuelExercises.Lesson.Wing || lesson = DuelExercises.Lesson.Counter)
        let exercise = DuelExercises.create s.World s.Brains lesson
        s.World.Player.Systems.Enabled <- false
        { s with Exercise = Some exercise; Target = if remaining s = 0 then -1 else 0 }

    let missilesEnabled s =
        match s.Exercise with
        | Some ex -> ex.Lesson = DuelExercises.Lesson.Rockets
        | None -> true

    let private select s index =
        if s.Target <> index then
            s.World.Player.Systems.Focus <- None
            s.Target <- index
            s.MatchSpeed <- false

    let private nearest s =
        let p = (activePilot s).Position
        let mutable best, distance = -1, infinity
        for i in 0 .. s.World.Enemies.Length-1 do
            let e = s.World.Enemies.[i]
            let d = Vec3.distanceSq e.Position p
            if e.Alive && not s.Arena.Hidden.[i] && d < distance then
                best <- i
                distance <- d
        best

    /// Nur Angreifer des eigenen Schiffs. Bei gleicher Gefahr zählt die Entfernung.
    let attacker s =
        let world = s.World
        let mutable best, rank, nearestSq = -1, -1, infinity
        for i in 0 .. world.Enemies.Length-1 do
            let e, brain = world.Enemies.[i], s.Brains.[i]
            if e.Alive && not s.Arena.Hidden.[i] && brain.State <> AiState.Evade && brain.State <> AiState.Patrol &&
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

    /// Sekunden, die du deiner Kapsel noch hinterhersiehst, wenn sie an ihrem Rücken klebt.
    [<Literal>]
    let CarriedOff = 2.8

    /// Ob ein Pilot, der mit dem Sprung zu rollen beginnt, sie von diesem Schiff noch abschütteln kann.
    /// Gerechnet mit der Zugdauer eines Asses und einer halben Sekunde bis zur vollen Rollrate.
    let canShake (ship: Ship) =
        ship.MaxRollRate * ship.RollAgility * (VrakSystems.pullTime ship.Radius - 0.1) >= VrakSystems.shakeRoll

    /// Alle Gegner sind weg, und es treiben noch Menschen, die jemand holen kann.
    let rescuing s =
        s.Phase = Flying && hunted s && remaining s = 0 && (activePilot s).Alive && (DuelHunter.adrift s.World).Length > 0

    /// Deine Kapsel ist am Rüssel, die Runde ist verloren.
    let private carriedOff s =
        hunted s && not (activePilot s).Alive && s.World.Player.Juice.Hollow && s.World.Time < s.Decided + CarriedOff

    /// Beendet die Bergung vorzeitig. Wer noch treibt, bleibt zurück.
    let leave s =
        if rescuing s then
            s.Phase <- Debrief
            s.FinishTime <- s.Decided
            s.FinishDelay <- 0.0

    let private throttleAxis s input =
        if s.Experimental then DuelFlight.throttleAxis input else Input.throttleChange input

    let capture s input =
        if (s.Phase = Flying || (s.Phase = Countdown && s.Exercise.IsNone)) && s.World.Player.Alive then
            if s.Exercise.IsNone then FlightSystems.powerKeys s.World.Player.Systems input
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
                elif pressed GameAction.TargetNearest then
                    let index = nearest s
                    if index >= 0 then select s index
                elif pressed GameAction.CycleTarget then
                    let count = s.World.Enemies.Length
                    let next =
                        seq { for k in 1 .. count - 1 -> (s.Target + k) % count }
                        |> Seq.tryFind (fun i -> s.World.Enemies.[i].Alive && not s.Arena.Hidden.[i])
                    next |> Option.iter (select s)
                let issue order = Wingman.command s.World wing order s.Target
                if pressed GameAction.ToggleHelp then issue Wingman.Order.Cover
                elif pressed GameAction.StartCombat then issue Wingman.Order.Attack
                elif pressed GameAction.ToggleStats then issue Wingman.Order.Intercept
                elif pressed GameAction.ToggleShadows then issue Wingman.Order.FormUp
            | _ -> ()
            if s.Exercise.IsNone && s.Target >= 0 && not s.Arena.Hidden.[s.Target] &&
               Input.wasPressed input GameAction.CycleSubsystem then
                SubsystemTarget.cycle s.World s.Target |> ignore
            if s.Phase = Flying && missilesEnabled s then DuelWeapons.capture s.Weapons input
            let c = s.World.Player.Controls
            let wheel = Input.takeWheelThrottle input
            let full = not s.Experimental && Input.wasPressed input GameAction.ThrottleFull
            let zero = not s.Experimental && Input.wasPressed input GameAction.ThrottleZero
            let turn = Input.wasPressed input GameAction.TurnThrottle
            let brake = Input.isDown input GameAction.Brake
            if wheel <> 0.0 || throttleAxis s input <> 0.0 || full || zero || turn || brake || Input.isDown input GameAction.Boost then
                s.MatchSpeed <- false
            elif s.Target >= 0 && not s.Arena.Hidden.[s.Target] && Input.wasPressed input GameAction.MatchSpeed then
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
        let visible = s.Target >= 0 && not s.Arena.Hidden.[s.Target]
        SubsystemTarget.update s.World (if visible then s.Target else -1)
            (if visible && depth > 10.0 then depth else 0.0)
        DuelFlight.strafeAxes input

    let private faultMask (ship: Ship) =
        let mutable mask = 0
        for i in 0 .. ship.Systems.Faults.Length - 1 do
            if ship.Systems.Faults.[i] > 0.0 then mask <- mask ||| (1 <<< i)
        mask

    // Acht Bit je Späher, die Teile reichen bis Bit 6.
    let private enemyMask s =
        let mutable mask = 0
        for i in 0 .. s.World.Enemies.Length - 1 do
            mask <- mask ||| (faultMask s.World.Enemies.[i] <<< (8 * i))
        mask

    let private bits value =
        let mutable n, rest = 0, value
        while rest <> 0 do
            n <- n + 1
            rest <- rest &&& (rest - 1)
        n

    /// Frische Störungen zählen einmal, ein laufender Ausfall nicht bei jedem Folgetreffer.
    let private recordFaults s =
        let r = s.Report
        let enemies, player = enemyMask s, faultMask s.World.Player
        let fresh = enemies &&& ~~~r.EnemyFaults
        r.SystemsHit <- r.SystemsHit + bits fresh
        for i in 0 .. s.World.Enemies.Length - 1 do
            r.HitParts <- r.HitParts ||| ((fresh >>> (8 * i)) &&& 0xff)
        let lost = if s.World.Player.Alive then player &&& ~~~r.PlayerFaults else 0
        r.SystemsLost <- r.SystemsLost + bits lost
        r.LostParts <- r.LostParts ||| lost
        r.EnemyFaults <- enemies
        r.PlayerFaults <- player

    /// Im Visier wie beim Spieler gemessen (AI.SightRange, 7 Grad) oder während einer Raketenerfassung.
    let inSights s =
        let world = s.World
        let p = world.Player
        let mutable seen = false
        if p.Alive then
            for i in 0 .. world.Enemies.Length - 1 do
                let e = world.Enemies.[i]
                let l = s.Weapons.Launchers.[i]
                if e.Alive && not s.Arena.Hidden.[i] then
                    let delta = p.Position - e.Position
                    let d = Vec3.length delta
                    if (d <= AI.SightRange && Vec3.dot delta (Quat.forward e.Rotation) > AI.SightCone * d) ||
                       (l.Lock > 0.0 && l.Tracking = Team.Player) then seen <- true
        seen

    let partNames mask =
        FlightSystems.names |> Array.indexed |> Array.choose (fun (i, name) -> if mask &&& (1 <<< i) <> 0 then Some name else None)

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
            | Some wing ->
                Wingman.update world wing s.Target dt
                // Sitzt du selbst in einer der Kapseln, holt dich Falke 2.
                if not world.Player.Alive && rescuing s then DuelHunter.fetch world wing.Ship
            | None -> ()
            match s.Exercise with
            | Some exercise -> DuelExercises.flyTargets exercise world s.Brains
            | None ->
                DuelTactics.update s.Tactics world s.Brains (Some s.Weapons.Rack) dt
                DuelHunter.update s.Hunters world s.Brains dt
                DuelArena.navigate s.Arena world s.Wing s.Brains
            // Die Brut der Fregatte geht zuerst auf das erfasste Ziel.
            world.Player.Mhor |> Option.iter (fun mother -> mother.Favored <- s.Target)
            world.Player.Nesh |> Option.iter (fun weaver -> weaver.Favored <- s.Target)
            world.Player.Vrak |> Option.iter (fun hunter -> hunter.Favored <- s.Target)
            Physics.stepWithPilot world dt (fun p t -> DuelFlight.step p s.Hull s.Experimental s.Drift x y t)
            // Der Blick bleibt am leeren Schiff, das ohne dich weitertreibt.
            if carriedOff s then
                let wreck = world.Player
                wreck.PrevPosition <- wreck.Position
                wreck.PrevRotation <- wreck.Rotation
                wreck.Position <- wreck.Position + wreck.Velocity * (0.6 * dt)
            if missilesEnabled s then DuelWeapons.update s.Weapons world s.Brains s.Target dt
            recordFaults s
            if inSights s then s.Report.Exposed <- s.Report.Exposed + dt
            CombatCues.update s.Cues world s.Brains s.Arena.Hidden
            if world.Counterattack.IsSome then AI.finishCover world s.Brains
            for event in world.Events do
                match event with
                | LaserFired(Team.Player, _, _) -> s.Shots <- s.Shots + 1
                // Strahltakte und Augenschüsse zählen wie Salven, sonst gäbe es mehr Treffer als Schüsse.
                | LanceTick(Team.Player, _) -> s.Shots <- s.Shots + 1
                | TurretFired _ when world.Player.Mhor.IsSome -> s.Shots <- s.Shots + 1
                // Das Bersten des Gifts zählt als eigener Schuss, ein Fang als Treffer des Werfers.
                | VenomBurst(Team.Player, _) -> s.Shots <- s.Shots + 1
                | Netted(Team.Player, _, _) -> s.Weapons.Hits <- s.Weapons.Hits + 1
                // Stich, Fang und geschleudertes Schiff zählen je als ein Schuss, der Rüssel außerdem als Treffer.
                | Pierced(Team.Player, _, soft) ->
                    s.Weapons.Hits <- s.Weapons.Hits + 1
                    if not soft then s.Shots <- s.Shots + 1
                | PodTaken(Team.Player, _) | HuskFlung(Team.Player, _) -> s.Shots <- s.Shots + 1
                | PodTaken(Team.Enemy, _) -> s.Report.Captives <- s.Report.Captives + 1
                | PodRescued(team, _) when team <> Team.Enemy && hunted s -> s.Report.Rescued <- s.Report.Rescued + 1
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
                    DuelArena.sense s.Arena world (activePilot s)
                    DuelFeedback.update s.Feedback world (activePilot s) s.Arena.Hidden s.Weapons dt
                    if s.Target < 0 || not world.Enemies.[s.Target].Alive then
                        // Keep a covered survivor as the designated contact until it reappears.
                        let visible = nearest s
                        select s (if visible >= 0 then visible else world.Enemies |> Array.tryFindIndex (fun e -> e.Alive) |> Option.defaultValue -1)
                    if s.Target >= 0 && s.Arena.Hidden.[s.Target] then s.MatchSpeed <- false
                    let over = not (activePilot s).Alive || s.Target < 0 || (s.Wing.IsSome && world.Time >= TeamDuration-1e-8)
                    if over && s.Decided < 0.0 then s.Decided <- world.Time
                    over && not (rescuing s) && not (carriedOff s)
            if finished then
                s.Phase <- Debrief
                s.FinishTime <- if s.Decided >= 0.0 then s.Decided else world.Time
                // Nach einer Bergung oder dem Blick hinterher ist nichts mehr auszuspielen.
                s.FinishDelay <- if s.Exercise.IsSome || world.Time > s.FinishTime then 0.0 else 1.1
        | Debrief when s.FinishDelay > 0.0 ->
            // Nur den Treffer ausspielen. Nach dem Ergebnis gibt es keinen Gegentreffer mehr.
            world.Time <- world.Time + dt
            Effects.updateFuses world dt
            ParticlePool.update world.Particles dt
            Effects.updateFlashes world dt
            s.FinishDelay <- max 0.0 (s.FinishDelay - dt)
        | _ -> ()
