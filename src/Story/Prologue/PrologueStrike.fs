namespace SpaceEngine

open System

/// AETHER nimmt Banshee die Flügel: Zwei und Drei fallen nacheinander und immer vor den Augen des Spielers.
/// Erst hetzen Jäger eine der beiden. Schießt der Spieler sie ab, kommt die Maschine vorerst davon.
/// Nach „Feuer frei“ schaltet die Hauptbatterie der Tilgung auf. Wer dann noch lebt, wird ein letztes Mal gejagt.
module internal PrologueStrike =
    /// Was der Ablauf vom Gefecht braucht.
    type Tools =
        { /// Bringt so viele Jäger ins Heck der betroffenen Maschine.
          Pursue: int -> unit
          /// Entlässt überlebende Verfolger in den Angriffsverband.
          Release: unit -> unit
          /// Zerstört die Maschine: Schiff, Fluggeschwindigkeit, schwerer Strahl.
          Destroy: AllyShip -> Vec3 -> bool -> unit
          Blast: Vec3 -> float -> float -> unit
          ClearLine: Vec3 -> Vec3 -> int -> bool }

    /// So lange hält eine gehetzte Maschine durch.
    let private huntTime = 14.0
    /// Verfolger schließen aus dem Rücken des Spielers auf, erst dann feuern sie.
    let private closeIn = 2.6
    let private range = 2750.0

    let remaining (s: PrologueState) = max 0.0 (huntTime - (s.BattleTime - s.Strike.Since))

    /// Während der Jagd laufen nur Storyzeilen, die vor deren Ausgang zu Ende gesprochen sind.
    let leavesRoom (s: PrologueState) duration =
        match s.Strike.Mode with
        | StrikeMode.Calm -> true
        | StrikeMode.Hunted -> duration < remaining s - 0.3
        | _ -> false

    let shortName (s: PrologueState) = if s.Strike.Prey = PrologueWing.firstWraith then "ZWEI" else "DREI"

    let private note (s: PrologueState) good title text =
        let st = s.Strike
        st.Note <- title
        st.NoteText <- text
        st.NoteGood <- good
        st.NoteUntil <- s.BattleTime + 4.2

    let private turret (e: PrologueEnemy) =
        match e.BeamMount with
        | Some (point, _) -> e.Position + Quat.rotateVec3 e.Rotation point
        | None -> e.Position

    /// Nur die Tilgung selbst. Ein zerstörter Strahlturm nimmt ihr den Schuss.
    let private gun (s: PrologueState) tools (ship: AllyShip) =
        let mutable found = -1
        for i = 0 to s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if found < 0 && e.Alive && e.Kind = AetherKind.KindSmilodon && e.Systems.[int CapitalPart.Beam].Integrity > 0.0
               && Vec3.distanceSq e.Position ship.Position < range * range
               && tools.ClearLine (turret e) ship.Position i then found <- i
        found

    let private finish (s: PrologueState) rest =
        let st = s.Strike
        st.Mode <- StrikeMode.Calm
        st.Stage <- st.Stage + 1
        st.NextAt <- s.BattleTime + rest

    /// Wer ist wann an der Reihe? Vor dem Abschreibungsbefehl bleibt die Staffel verschont.
    let private plan (s: PrologueState) tools =
        let st = s.Strike
        let two, three = s.Allies.[PrologueWing.firstWraith], s.Allies.[PrologueWing.firstWraith + 1]
        let now = s.BattleTime
        let alarm prey battery =
            st.Prey <- prey
            st.Battery <- battery
            st.Mode <- StrikeMode.Alarm
        if s.Marked && now >= st.NextAt && s.RaidTarget < 0 && (two.Alive || three.Alive) then
            match st.Stage with
            | 0 ->
                // Der Zweikampf bekommt einen Vorsprung. Dauert er, fällt der Hilferuf mitten hinein.
                let decided = s.Duel = 2 && s.DuelNote < 2.0
                if decided || now >= s.DuelAt + 28.0 then alarm (PrologueWing.firstWraith + (if two.Alive then 0 else 1)) -1
            | 1 when now >= s.FireFreeAt + 8.0 ->
                let prey = if three.Alive then PrologueWing.firstWraith + 1 else PrologueWing.firstWraith
                let battery = if three.Alive then gun s tools three else -1
                if battery >= 0 || now >= s.FireFreeAt + 20.0 then alarm prey battery
            | 2 -> alarm (PrologueWing.firstWraith + (if two.Alive then 0 else 1)) -1
            | _ -> ()

    let private hunt (s: PrologueState) tools =
        let st = s.Strike
        let two = st.Prey = PrologueWing.firstWraith
        let again = s.SquadSaid.ContainsKey(if two then "squad_two_hunted" else "squad_three_hunted")
        st.Mode <- StrikeMode.Hunted
        tools.Pursue (if again then 3 else 2)
        PrologueWing.speak s (if not two then "squad_three_hunted" elif again then "squad_two_again" else "squad_two_hunted")
        note s false (shortName s + " WIRD GEJAGT") "Verfolger abschießen, bevor die Maschine fällt."
        if st.Stage = 0 then
            PrologueWing.intercept s "AUDIT-09"
                (if s.Duel = 1 then "Vollzug Eins, lassen Sie ihn zusehen. Erst die Flügel." else "Nehmt ihm die Flügel. Erst den linken.")

    let private aim (s: PrologueState) =
        s.Strike.Mode <- StrikeMode.Locked
        PrologueWing.speak s "squad_three_beam"
        note s false "TILGUNG ZIELT AUF DREI" "Die Hauptbatterie lädt."
        PrologueWing.intercept s "TILGUNG" "Hauptbatterie auf den zweiten Begleiter. Vorgang schließen."

    /// Der Schlag sitzt. Das Netz meldet den Verlust, dann reagiert, wer noch da ist.
    let private fall (s: PrologueState) tools beam =
        let st = s.Strike
        let ship = s.Allies.[st.Prey]
        let two = st.Prey = PrologueWing.firstWraith
        tools.Destroy ship s.WingPairs.[st.Prey - 6].Velocity beam
        PrologueWing.loss s ship.Callsign
        note s false (ship.Callsign + " VERLOREN") "Signal abgerissen."
        st.Lines.Add(if two then "prolog_shadow_loss2" else "prolog_shadow_loss3")
        let other = s.Allies.[PrologueWing.firstWraith + (if two then 1 else 0)]
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        if other.Alive then st.Lines.Add(if two then "squad_three_grief" else "squad_two_grief")
        elif claire.Alive && claire.Hull >= 0.2 * claire.MaxHull then st.Lines.Add "squad_claire_alone"
        if two then
            PrologueWing.intercept s "TARIFF-04" "Abschuss bestätigt. Da saß jemand drin."
            PrologueWing.intercept s "AUDIT-09" "Da saß ein offener Posten drin."
        tools.Release ()
        finish s 15.0

    /// Die letzten Worte brechen auf der Aufnahme mitten im Wort in Rauschen ab. Genau dort kommt die Explosion.
    let private cutOff (s: PrologueState) =
        match s.SquadCall with
        | Some call -> call.Remaining <= 0.66
        | None -> true

    let private fly (s: PrologueState) (ship: AllyShip) (pilot: FtaFighter) (wanted: Vec3) agility dt =
        pilot.Velocity <- Vec3.lerp pilot.Velocity wanted (1.0 - exp (-agility * dt))
        ship.Position <- Vec3.mulAdd ship.Position pilot.Velocity dt

    /// Fliegt der Spieler woanders hin, wandert das Geschehen in sein Bild nach.
    let private follow (s: PrologueState) rate dt =
        let st = s.Strike
        if rate > 0.0 then
            let turned = Vec3.lerp st.Axis s.SquadHeading (1.0 - exp (-rate * dt))
            st.Axis <- if Vec3.lengthSq turned > 0.01 then Vec3.normalize turned else s.SquadHeading

    /// Haken schlagen im Blickfeld des Spielers, um eine feste Richtung im Raum.
    let private flee (s: PrologueState) (ship: AllyShip) (pilot: FtaFighter) dt =
        let st = s.Strike
        let lead = s.Wraith
        let side = if st.Prey = PrologueWing.firstWraith then -1.0 else 1.0
        let ahead = Vec3.dot st.Axis s.SquadHeading
        // Solange der Spieler zielt, bleibt die Richtung stehen. Auf die Aufschaltung schießt er nicht.
        follow s (if st.Mode = StrikeMode.Locked then 2.6 elif ahead > 0.91 then 0.0 elif ahead > 0.5 then 0.8 else 2.2) dt
        let t = s.BattleTime - st.Since
        let ramp = min 1.0 (t / 1.8)
        let right = PrologueWing.squadRight s st.Axis
        let up = Vec3.cross right st.Axis
        let post =
            if st.Mode = StrikeMode.Locked then
                // Drei zieht den Strahl von der Führung weg.
                st.Axis * (92.0 + 12.0 * t) + right * (side * (46.0 + 5.0 * t)) + up * (5.0 + 5.0 * t)
            else
                st.Axis * (84.0 + 54.0 * ramp)
                + right * (side * (47.0 * (1.0 - ramp) + 58.0 * ramp * cos (0.95 * t)))
                + up * (ramp * (16.0 + 26.0 * sin (1.45 * t)))
        fly s ship pilot (lead.Velocity + PrologueWing.limit 230.0 ((lead.Position + post - ship.Position) * 2.6)) 4.5 dt
        let drift = pilot.Velocity - lead.Velocity
        let bank = max -1.3 (min 1.3 (Vec3.dot drift right / 48.0))
        ship.Rotation <-
            Quat.slerp ship.Rotation (Quat.lookRotation (st.Axis * 95.0 + drift) (Vec3.normalize (up + right * bank))) (1.0 - exp (-6.0 * dt))

    /// Ohne Triebwerk: Sie fällt unter die Führung zurück und rollt immer schneller.
    let private burn (s: PrologueState) tools (ship: AllyShip) (pilot: FtaFighter) dt =
        let st = s.Strike
        let t = s.BattleTime - st.Since
        let side = if st.Prey = PrologueWing.firstWraith then -1.0 else 1.0
        follow s 2.0 dt
        let right = PrologueWing.squadRight s st.Axis
        let down = Vec3.cross st.Axis right
        // Sie sackt ab und bleibt zurück, aber im Bild.
        let post = s.Wraith.Position + st.Axis * max 98.0 (134.0 - 8.0 * t) + right * (side * (20.0 + 5.0 * t)) + down * (1.1 * t * t - 20.0)
        fly s ship pilot (s.Wraith.Velocity + PrologueWing.limit 60.0 ((post - ship.Position) * 1.4)) 2.6 dt
        st.Spin <- st.Spin + (0.9 + 1.5 * t) * dt
        let nose = st.Axis * 60.0 + (pilot.Velocity - s.Wraith.Velocity)
        let roll = Quat.fromAxisAngle Vec3.unitZ (side * st.Spin)
        ship.Rotation <- Quat.slerp ship.Rotation (Quat.multiply (Quat.lookRotation nose s.SquadUp) roll) (1.0 - exp (-7.0 * dt))
        // Kleine Nachzünder am Rumpf.
        if floor (t / 0.8) > floor ((t - dt) / 0.8) then
            tools.Blast (ship.Position + Quat.rotateVec3 ship.Rotation (Vec3(3.2 * sin (t * 5.0), 0.8, 2.5))) 0.55 15.0
            s.AudioCues.Add(HullHit(ship.Position, false))

    /// Die Hauptbatterie der Tilgung folgt ihrem Ziel. Der Zielstrahl steht, bis sie feuert.
    let private track (s: PrologueState) (ship: AllyShip) =
        let st = s.Strike
        let e = s.Enemies.[st.Battery]
        match e.MainBattery, s.SquadCall with
        | Some beam, Some call ->
            beam.Emitter <- turret e
            beam.Impact <- ship.Position
            beam.Axis <- Vec3.normalize (beam.Impact - beam.Emitter)
            beam.Firing <- false
            beam.Charge <- beam.Profile.ChargeTime * max 0.05 (min 0.98 (1.0 - call.Remaining / call.Cue.Duration))
        | _ -> ()

    let private flare (s: PrologueState) (ship: AllyShip) =
        let st = s.Strike
        match s.Enemies.[st.Battery].MainBattery with
        | Some beam ->
            beam.Impact <- ship.Position
            beam.Charge <- beam.Profile.ChargeTime
            beam.Firing <- true
            st.FlareUntil <- s.BattleTime + 0.9
        | None -> ()

    /// Der Strahl steht noch einen Moment, wo die Maschine war. Danach gehört die Batterie wieder der Feuerleitung.
    let private cool (s: PrologueState) =
        let st = s.Strike
        if st.Battery >= 0 && st.Mode <> StrikeMode.Alarm && st.Mode <> StrikeMode.Locked && s.BattleTime >= st.FlareUntil then
            match s.Enemies.[st.Battery].MainBattery with
            | Some beam ->
                Beam.reset beam
                beam.Lockout <- beam.Profile.LockoutTime
            | None -> ()
            st.Battery <- -1

    /// Der Bruch der Merian beendet jede laufende Jagd.
    let abort (s: PrologueState) (tools: Tools) =
        let st = s.Strike
        st.Lines.Clear()
        if st.Mode = StrikeMode.Burning then
            tools.Destroy s.Allies.[st.Prey] s.WingPairs.[st.Prey - 6].Velocity false
        st.Mode <- StrikeMode.Calm
        st.Stage <- 3
        st.FlareUntil <- s.BattleTime
        cool s
        tools.Release ()

    /// Wer den Bruch noch erlebt, fällt im letzten Feuer. Für Funk ist dann keine Zeit mehr.
    let last (s: PrologueState) (tools: Tools) slot =
        let ship = s.Allies.[PrologueWing.firstWraith + slot]
        if ship.Alive then
            tools.Destroy ship s.WingPairs.[PrologueWing.firstWraith - 6 + slot].Velocity true
            PrologueWing.loss s ship.Callsign

    let update (s: PrologueState) (tools: Tools) dt =
        let st = s.Strike
        if st.Mode = StrikeMode.Calm && st.Lines.Count = 0 && not s.EscalationStarted then plan s tools
        if st.Mode = StrikeMode.Alarm && s.ActiveRadio.IsNone && s.SquadCall.IsNone then
            st.Since <- s.BattleTime
            st.Axis <- s.SquadHeading
            st.Spin <- 0.0
            if st.Battery >= 0 then aim s else hunt s tools
        if st.Mode >= StrikeMode.Hunted then
            let ship = s.Allies.[st.Prey]
            let pilot = s.WingPairs.[st.Prey - 6]
            match st.Mode with
            | StrikeMode.Hunted ->
                flee s ship pilot dt
                if PrologueWing.nearestStalker s ship.Position < 0 then
                    st.Rescues <- st.Rescues + 1
                    st.Lines.Add(if st.Prey = PrologueWing.firstWraith then "squad_two_saved" else "squad_three_saved")
                    note s true (shortName s + " IST FREI") "Die Verfolger sind weg. Die Maschine schließt wieder auf."
                    finish s 16.0
                elif s.BattleTime >= st.Since + huntTime && s.SquadCall.IsNone then
                    // Der letzte Feuerstoß sitzt im Triebwerk.
                    st.Mode <- StrikeMode.Burning
                    st.Since <- s.BattleTime
                    ship.Hull <- ship.MaxHull * 0.06
                    ship.HitFlash <- 1.0
                    let wound = ship.Position - Quat.forward ship.Rotation * 5.0
                    tools.Blast wound 0.9 30.0
                    s.AudioCues.Add(EnemyExplode(ship.Position, false))
                    PrologueWing.speak s (if st.Prey = PrologueWing.firstWraith then "squad_two_falls" else "squad_three_falls")
            | StrikeMode.Locked ->
                flee s ship pilot dt
                let e = s.Enemies.[st.Battery]
                if not e.Alive || e.Systems.[int CapitalPart.Beam].Integrity <= 0.0 then
                    // Der Spieler hat den Strahlturm rechtzeitig zerstört.
                    st.Rescues <- st.Rescues + 1
                    PrologueWing.report s ship.Callsign "Ihr Strahlturm ist aus. Danke, Führung."
                    note s true "DREI IST FREI" "Der Strahlturm der Tilgung ist zerstört."
                    finish s 16.0
                else
                    track s ship
                    if cutOff s then
                        flare s ship
                        fall s tools true
            | _ ->
                burn s tools ship pilot dt
                if cutOff s then fall s tools false
        cool s

    /// Ein Verfolger klebt im Heck seiner Beute und liegt damit offen vor dem Spieler.
    let chase (s: PrologueState) (e: PrologueEnemy) fireBolt dt =
        let st = s.Strike
        let lead = s.Wraith
        let prey = s.Allies.[st.Prey]
        let speed = s.WingPairs.[st.Prey - 6].Velocity
        let side = if e.Slot % 2 = 0 then -1.0 else 1.0
        let right = PrologueWing.squadRight s st.Axis
        let up = Vec3.cross right st.Axis
        let hunting = st.Mode = StrikeMode.Hunted
        e.Objective <- prey.Callsign
        let post =
            if hunting then prey.Position - st.Axis * (60.0 + 8.0 * float e.Slot) + right * (side * 16.0) + up * (if e.Slot = 2 then 21.0 else 4.0)
            else prey.Position + st.Axis * 420.0 + right * (side * 190.0) + up * 150.0
        let mutable push = Vec3.zero
        // Beim Überholen bleibt Platz zur Maschine des Spielers.
        let apart = e.Position - lead.Position
        let gap = Vec3.length apart
        if gap < 46.0 then push <- (if gap > 0.1 then apart / gap else up) * (5.0 * (46.0 - gap))
        let wanted = lead.Velocity + PrologueWing.limit 250.0 ((post - e.Position) * 2.3) + push
        e.Velocity <- Vec3.lerp e.Velocity wanted (1.0 - exp (-4.2 * dt))
        e.Position <- Vec3.mulAdd e.Position e.Velocity dt
        let delta = prey.Position - e.Position
        let away = Vec3.length delta
        let nose = if hunting && away < 260.0 then delta else st.Axis * 90.0 + (e.Velocity - lead.Velocity)
        if Vec3.lengthSq nose > 1.0 then
            let bank = max -1.0 (min 1.0 (Vec3.dot (e.Velocity - lead.Velocity) right / 60.0))
            e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation nose (Vec3.normalize (up + right * bank))) (1.0 - exp (-8.0 * dt))
        if hunting && e.FireCooldown <= 0.0 && s.BattleTime > st.Since + closeIn && away < 240.0 then
            e.FireCooldown <- 0.7
            // Erst knapp vorbei, gegen Ende sitzen die Garben.
            let miss = 11.0 * remaining s / huntTime
            let wobble = right * (miss * sin (s.BattleTime * 71.0 + float e.Slot)) + up * (miss * cos (s.BattleTime * 53.0))
            let target = prey.Position + speed * (away / 640.0) + wobble
            fireBolt s 2 (e.Position + Quat.forward e.Rotation * 7.0) (target - e.Position) 640.0 6.0 0.8
            s.AudioCues.Add(EnemyLaser e.Position)
