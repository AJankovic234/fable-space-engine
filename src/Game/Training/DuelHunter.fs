namespace SpaceEngine

/// Die feindliche Vrak-Ghulath im freien Jägertraining. Anmarsch, Ausweichen und Rückzug kommen von
/// der KI der Späher. Auf den letzten 330 m fliegt sie selbst: ran, laden, speien, vorbeiziehen, und
/// springen, sobald die Hülle mürbe ist. Was Speichel, Rüssel und Kapseln bewirken, regelt `VrakCombat` für beide Seiten gleich.
[<RequireQualifiedAccess>]
module DuelHunter =
    /// So viele Kapseln kleben schon auf ihr, wenn das Gefecht beginnt: allein drei, sonst je zwei.
    let carried count = if count = 1 then 3 else 2

    /// Das Harz dieser Kapseln ist alt und spröde. Es fängt weniger Schaden ab als frisches.
    let resin = 25.0

    // Je ein Wert für Rekrut, Pilot und Ass.
    /// So lange lädt sie sichtbar, so lange speit sie, so lange schweigt sie danach.
    let private charge = [| 0.55; 0.45; 0.35 |]
    let private burst = [| 1.0; 1.6; 2.4 |]
    let private rest = [| 1.4; 0.8; 0.4 |]
    /// So lange belauert sie mürbe Beute, bevor sie springt.
    let private lurk = [| 0.5; 0.25; 0.1 |]
    /// Ein ungeübter Pilot zieht langsamer als im Gefechtslabor. Das ist Zeit zum Abschütteln.
    let private patience = [| 1.7; 1.35; 1.0 |]

    /// Ab hier fliegt sie selbst an, weiter draußen führt die KI der Späher.
    let private attackRange = 420.0
    /// Bis zu diesem Anteil ihrer Hülle lässt sie sich von Treffern nicht aus dem Anflug bringen.
    let private grit = 0.2
    /// Halb mürber Beute setzt sie bis hierher selbst nach.
    let private chaseRange = 900.0
    /// Näher als `passRange` zieht sie vorbei und holt bis auf `runUp` neu aus, höchstens so lange. Mit ihrem Tempo
    /// bekäme sie die Nase sonst erst im nächsten Vorbeiflug wieder herum.
    let private passRange = 70.0
    let private runUp = 200.0
    let private runTime = 2.2
    let private haste = 1.0
    let private calm = 150.0
    let private nearRange = 60.0
    let private closeUp = 220.0
    let private holdRange = 55.0

    /// Geübte springen aus größerer Entfernung.
    let private leapReach rank = VrakSystems.leapRange * (0.75 + 0.10 * float rank)

    type Pilot =
        { /// Sekunden seit Beginn der laufenden Salve, -1 ohne Salve.
          mutable Salvo: float
          mutable AwayUntil: float
          /// Seit wann mürbe Beute in Sprungweite vor ihr liegt.
          mutable Poised: float
          mutable Seated: bool }

    let create count = Array.init count (fun _ -> { Salvo = -1.0; AwayUntil = 0.0; Poised = 0.0; Seated = false })

    let isHunter (ship: Ship) = ship.Vrak.IsSome

    /// Name eines Gegners im Funk und in den Anzeigen des Trainings.
    let label (ship: Ship) = if isHunter ship then "Wanze" else "Späher"

    /// Setzt ihr die Gefangenen auf den Rücken. Nach `Ship.reset` aufrufen.
    let load (ship: Ship) count =
        ship.Vrak |> Option.iter (fun state ->
            VrakSystems.restore state (Array.init count (fun seat -> { Seat = seat; Strength = resin; Full = resin })))

    /// Kapseln, die frei treiben oder es gleich tun, weil ihre Trägerin gerade abgeschossen wurde.
    let adrift (world: World) =
        [| for ship in world.Enemies do
            match ship.Vrak with
            | Some state ->
                for pod in state.Pod do
                    if pod.Stage = VrakSystems.Adrift ||
                       (not ship.Alive && (pod.Stage = VrakSystems.Worn || pod.Stage = VrakSystems.Fetched)) then pod
            | None -> () |]

    /// Fliegt eine treibende Kapsel an, die nächste zuerst. Für Falke 2, wenn du selbst darin sitzt.
    let fetch (world: World) (ship: Ship) =
        let pods = adrift world
        if ship.Alive && pods.Length > 0 then
            let pod = pods |> Array.minBy (fun pod -> Vec3.distanceSq pod.Position ship.Position)
            let offset = pod.Position + pod.Velocity * 0.6 - ship.Position
            let distance = max 1.0 (Vec3.length offset)
            let c = ship.Controls
            c.Fire <- false
            // Erst eindrehen, dann hin. Mit Fahrt würde er die Kapsel nur umkreisen.
            let aligned = Vec3.dot offset (Quat.forward ship.Rotation) > 0.94 * distance
            c.Brake <- not aligned && distance < 320.0
            c.Boost <- aligned && distance > 420.0
            c.Throttle <- if aligned then min 1.0 (0.25 + distance / 400.0) elif distance < 320.0 then 0.0 else 0.4
            AI.steerTowards ship (offset * (1.0 / distance)) 2.0
            AI.avoidShips world ship

    let private hunt (world: World) slot (brain: AiBrain) (pilot: Pilot) (ship: Ship) (state: VrakSystems.State) dt =
        let prey = AI.opponent world slot
        let rank = int (PilotFlight.rank brain.Skill)
        let c = ship.Controls
        state.Favored <- if prey.Team = Team.Player then 0 else 1
        // Unter einem fremden Rüssel oder im Netz rollt sich ein geübter Pilot frei.
        if rank > 0 && (VrakSystems.numb ship.Juice || NeshSystems.held ship.Web) then c.Roll <- brain.Side
        if VrakSystems.busy state then
            pilot.Poised <- 0.0
            c.Fire <- false
            if state.Stage = VrakSystems.Pulling && not pilot.Seated then
                pilot.Seated <- true
                state.Span <- state.Span * patience.[rank]
        else
            pilot.Seated <- false
            let delta = prey.Position - ship.Position
            let distance = max 1.0 (Vec3.length delta)
            let line = delta * (1.0 / distance)
            let forward = Quat.forward ship.Rotation
            let ahead = Vec3.dot forward line
            let ready = if prey.Alive then VrakCombat.ripeness ship prey else 0.0
            // Anfänger warten, bis der Rüssel sicher durchkommt. Geübte nehmen schon den Stich mit.
            let ripe = ready >= 1.0 || (rank > 0 && ready > 0.82)
            // Sie will den Piloten lebend: Mürbe Beute springt sie an, statt sie abzuschießen. Hat der
            // Rüssel gerade Pause, speit sie weiter, aber nicht auf die letzten Reste der Hülle.
            let spare = (ripe && state.Rest <= 1.0) || prey.Shield + prey.Hull - prey.Juice.Acid < 4.0 * ship.LaserDamage
            // Halb aufgeweichte Beute lässt sie nicht mehr ziehen.
            let closing = ready > 0.7
            // Solange ihr Panzer hält, steckt sie Treffer ein und bleibt dran. Danach weicht sie aus wie ein Späher.
            let bold = closing || ship.Shield + ship.Hull > grit * ship.MaxHull
            let engaged =
                prey.Alive && brain.State <> AiState.Patrol &&
                (brain.State <> AiState.Evade || (bold && brain.Maneuver <> AiManeuver.Withdrawal))
            let committed = closing || (bold && ahead > 0.3)
            // Bei Gegenkurs endet der Anflug früh genug, um nicht in die Beute zu rasen.
            let approach = Vec3.dot (ship.Velocity - prey.Velocity) line
            let elbow = max passRange (haste * approach)
            // Gleich springt sie. Bis dahin hält sie drauf.
            let poised = ripe && state.Rest <= 0.0 && distance < leapReach rank && ahead > VrakSystems.leapCone
            let steady = engaged && (brain.Jink <= 0.0 || committed) && (not brain.AvoidingShip || committed)
            let now = world.Time
            // Hinter der Beute gibt es keinen Grund, abzulassen.
            let behind = Vec3.dot (Quat.forward prey.Rotation) line > 0.0 && ahead > 0.7
            let spent = pilot.Salvo > charge.[rank] + burst.[rank]
            let passing =
                if closing && state.Rest <= 1.0 then (distance < nearRange && ahead < 0.6) || (ahead >= 0.6 && not poised && distance < haste * approach)
                else not behind && distance < (if spent then max (2.0 * passRange) elbow else elbow)
            if distance > (if closing then closeUp else runUp) || (closing && ahead > 0.7 && state.Rest <= 1.0 && not passing) then pilot.AwayUntil <- 0.0
            elif passing && now >= pilot.AwayUntil then
                pilot.AwayUntil <- now + runTime
                brain.Side <- -brain.Side
            if not steady || distance > (if closing then chaseRange else attackRange) then
                pilot.Salvo <- -1.0
                if engaged then c.Fire <- false
            else
                let relative = prey.Velocity - ship.Velocity
                // Speichel fliegt langsamer als ein Laserbolzen und braucht mehr Vorhalt.
                let time = Ballistics.interceptTime delta.X delta.Y delta.Z relative.X relative.Y relative.Z (Combat.LaserSpeed * VrakSystems.spitSpeed)
                let lead = if time > 0.0 then Vec3.mulAdd delta relative time else delta
                let sway = distance * (EnemyProfiles.profile brain.Role).AimError * (1.3 - 0.6 * brain.Skill)
                let w = now * 0.85 + brain.Phase
                let aim = lead + Vec3(sin w, cos (w * 1.3), sin (w * 0.7 + 1.0)) * sway
                let reach = Vec3.length aim
                if now < pilot.AwayUntil then
                    pilot.Salvo <- -1.0
                    c.Fire <- false
                    c.Brake <- false
                    // Vollen Schub gibt es erst, wenn die Nase an der Beute vorbeizeigt. Sonst rammt sie den Piloten, den sie haben will.
                    let past = ahead < 0.75
                    c.Throttle <- if past then 1.0 else 0.3
                    c.Boost <- past
                    // Erst vorbei, dorthin, wo der Abstand wächst, dann geradeaus davon.
                    let aside = Quat.right prey.Rotation * brain.Side + Quat.up prey.Rotation * 0.5
                    let meeting = max 0.0 (min 2.0 (-(Vec3.dot delta relative) / max 1.0 (Vec3.lengthSq relative)))
                    let miss = delta + relative * meeting
                    let clear = if Vec3.lengthSq miss > 4.0 then -(Vec3.normalize miss) else Vec3.normalize aside
                    let course = if ahead > 0.2 && distance < runUp then forward * 0.3 + clear else aside * 0.25 - line
                    AI.steerTowards ship (Vec3.normalize course) 1.4
                else
                    brain.AimPoint <- ship.Position + aim
                    ship.Convergence <- reach
                    AI.steerTowards ship (aim * (1.0 / reach)) 2.2
                    c.Brake <- false
                    // Sie lauert: fast ohne Fahrt eindrehen, laden und speien, statt vorbeizuschießen.
                    // Dicht im Heck fällt sie etwas zurück, statt aufzulaufen.
                    c.Throttle <-
                        if behind && not poised && distance < holdRange then 0.8 * Vec3.length prey.Velocity / ship.CruiseSpeed
                        elif behind && not closing then PilotFlight.pursuitThrottle PilotTactics.Style.Offensive ship prey delta distance
                        elif approach < calm && ((closing && ahead > 0.7) || (ahead > 0.8 && distance > 240.0)) then 1.0
                        elif closing then 0.2
                        else 0.3
                    c.Boost <- approach < calm && ahead > 0.9 && distance > (if closing then 0.8 * VrakSystems.leapRange else 240.0)
                    // Laden darf sie schon beim Eindrehen. Los geht es erst, wenn die Nase sitzt.
                    let held = pilot.Salvo + dt >= charge.[rank] && pilot.Salvo < charge.[rank] && Vec3.dot forward aim < 0.985 * reach
                    if pilot.Salvo < 0.0 then
                        if ahead > 0.2 && Turret.clearShot world ship.Position prey.Position then pilot.Salvo <- 0.0
                    elif not held then pilot.Salvo <- pilot.Salvo + dt
                    let spitting = not spare && pilot.Salvo >= charge.[rank] && pilot.Salvo < charge.[rank] + burst.[rank]
                    brain.WeaponCharge <- if not spare && pilot.Salvo >= 0.0 && pilot.Salvo < charge.[rank] then pilot.Salvo / charge.[rank] else 0.0
                    brain.FiringBurst <- spitting
                    // Ein Klumpen haftet auch knapp neben der Hülle.
                    let spread = min 0.12 ((0.5 * prey.Radius + VrakSystems.spitRadius) / reach)
                    c.Fire <- spitting && time > 0.0 && reach < 0.95 * VrakSystems.reach &&
                              Vec3.dot forward aim > (1.0 - 0.5 * spread * spread) * reach
                    if pilot.Salvo > charge.[rank] + burst.[rank] + rest.[rank] then pilot.Salvo <- -1.0
            pilot.Poised <- if engaged && poised then pilot.Poised + dt else 0.0
            if pilot.Poised >= lurk.[rank] then
                state.Pounce <- VrakCombat.quarry world ship state.Favored = state.Favored
            elif engaged && state.Pause <= 0.0 && distance > 60.0 && distance < 0.6 * VrakSystems.flingRange &&
                 ahead > 0.985 && (VrakSystems.throwable state ship.Position).IsSome then
                state.Fling <- true

    /// Nach der KI der Späher aufrufen, vor dem Physikschritt.
    let update (pilots: Pilot[]) (world: World) (brains: AiBrain[]) dt =
        for slot in 0 .. pilots.Length - 1 do
            let ship = world.Enemies.[slot]
            match ship.Vrak with
            | Some state when ship.Alive -> hunt world slot brains.[slot] pilots.[slot] ship state dt
            | _ -> ()
