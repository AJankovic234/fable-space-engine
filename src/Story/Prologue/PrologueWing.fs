namespace SpaceEngine

open System

/// Banshees Staffel, die beiden Bereitschaftsrotten und der schmalbandige Datenfunk der Wraith.
module internal PrologueWing =
    let firstWraith = 10

    let shadowPost (w: WraithCraft) slot =
        let side = if slot = 0 then -1.0 else 1.0
        w.Position + Quat.rotateVec3 w.Rotation (Vec3(side * 22.0, 2.5 * side, 15.0 + 5.0 * side))

    let launch () : AllyShip[] =
        [| "DOHLE"; "FINK"; "LUX"; "FROST"; "WRAITH 02"; "WRAITH 03" |]
        |> Array.mapi (fun i name ->
            let side = if i % 2 = 0 then -1.0 else 1.0
            let row = float (i / 2)
            let shadow = i >= 4
            let hull = if shadow then 86.0 else 95.0
            { Kind = (if shadow then AllyKind.AllyWraith else AllyKind.AllyBeryllium); Callsign = name
              Position = Vec3(side * (130.0 + row * 245.0), 112.0 - row * 147.0, -180.0 - row * 230.0)
              Rotation = Quat.identity; Hull = hull; MaxHull = hull
              FireCooldown = 0.6 + 0.18 * float i; OrbitPhase = float i; HitFlash = 0.0; Alive = true })

    // Keine Sprachausgabe unterbrechen. Veraltete Befehle verfallen im Puffer.
    let private send (s: PrologueState) hostile sender text =
        if not s.EscalationStarted && s.Messages.Count < 6 then
            s.Messages.Add { Sender = sender; Text = text; Hostile = hostile; Expires = s.BattleTime + 13.0 }

    let report s = send s false
    let privateLine s = report s "SILEX · PRIVAT"
    let intercept s = send s true

    /// Rufe im Gefecht. Sie antworten auf das, was der Spieler tut, und gehören keinem festen Ablauf an.
    // Laufzeit der MP3 plus 300–500 ms wie bei den Drehbuchzeilen, von prologue.test.mjs geprüft.
    let squadLines : RadioCueDef[] =
        let line speaker channel faction pan clean id duration text =
            { Id = "squad_" + id; Speaker = speaker; Channel = channel; Faction = faction; Pan = pan; Clean = clean
              Text = text; Duration = duration }
        let two = line "WRAITH 02" "STAFFEL · VERSCHLÜSSELT" 5 -0.46 true
        let three = line "WRAITH 03" "STAFFEL · VERSCHLÜSSELT" 5 0.46 true
        let claire = line "SILEX (Claire)" "DIREKT AN BANSHEE · FTA" 1 0.20 false
        [| two "two_attack" 1.33 "Zwei geht links rein."
           two "two_target" 1.94 "Zwei sieht dein Ziel. Bin dran."
           two "two_kill" 4.05 "Der ist weg. Zwei zurück an deinem Flügel."
           two "two_praise" 2.13 "Guter Schuss, Führung."
           two "two_cover" 2.48 "Dein Schild ist unten. Zwei ist bei dir."
           two "two_hit" 2.31 "Zwei hat was abbekommen. Fliegt noch."
           two "two_bomber" 2.59 "Bomber erfasst. Wir nehmen ihn in die Zange."
           two "two_silex" 3.99 "Silex hält sich links. Zwei macht ihr Platz."
           two "two_hunted" 3.65 "Hier Zwei! Die hängen mir im Heck, ich krieg sie nicht los!"
           two "two_again" 2.73 "Da sind neue in meinem Heck! Diesmal sind es drei!"
           two "two_saved" 3.96 "Die sind weg. Danke, Führung. Das war knapp."
           two "two_falls" 4.40 "Triebwerk ist weg. Führung, dreh nicht um. Flieg einfach wei–"
           two "two_grief" 3.35 "Drei ist weg. Ich seh nur noch Trümmer."
           three "three_attack" 1.29 "Drei kommt von rechts."
           three "three_target" 1.65 "Drei schneidet ihm den Weg ab."
           three "three_kill" 2.12 "Erledigt! Drei schließt wieder auf."
           three "three_praise" 2.65 "Sauber, Führung! Der Nächste."
           three "three_cover" 2.67 "Dreh ab, Führung! Drei hält sie auf."
           three "three_hit" 2.35 "Drei getroffen. Ich bleib dran."
           three "three_bomber" 1.93 "Drei ist am Bomber. Los!"
           three "three_hunted" 3.28 "Drei hier! Ich werd die nicht los! Schieß sie mir vom Heck!"
           three "three_saved" 2.80 "Weg sind sie! Führung, ich schuld dir was."
           three "three_falls" 3.82 "Volltreffer! Ich halt sie noch gerade. Los, weg hier, Füh–"
           three "three_beam" 3.94 "Die Tilgung zielt auf mich! Führung, weg von mir! Weg von m–"
           three "three_grief" 2.50 "Zwei, melde dich! … Zwei!"
           claire "claire_wing" 3.54 "Banshee, deine zwei Leute fliegen verdammt eng! Ich häng mich links dran."
           claire "claire_bomber" 1.71 "Allez, alle auf den Bomber!"
           claire "claire_lost" 3.91 "Nein … einer von euch ist weg. Ich rück auf, Banshee."
           claire "claire_alone" 4.71 "Jetzt sind nur noch wir zwei übrig, Banshee. Ich bleib bei dir."
           claire "claire_second" 2.03 "Bleib dran, ich nehm den Zweiten!"
           claire "claire_tail" 1.66 "Ich nehm dir den vom Heck!"
           claire "claire_shooter" 2.08 "Allez, den Schützen nehm ich!"
           claire "claire_right" 2.09 "Rechts offen. Ich deck dich!"
           claire "claire_left" 1.98 "Links offen. Ich deck dich!"
           claire "claire_rear" 1.98 "Schild weg! Ich nehm dein Heck!"
           claire "claire_front" 2.23 "Vorne offen. Ich geh dazwischen!"
           claire "claire_saved" 2.47 "Den hab ich dir abgefangen, Banshee!" |]

    /// Wer gerade zu hören ist. Das Drehbuch geht vor.
    let onAir (s: PrologueState) = if s.ActiveRadio.IsSome then s.ActiveRadio else s.SquadCall

    let private quiet (s: PrologueState) = s.ActiveRadio.IsNone && s.RadioQueue.Count = 0 && s.SquadCall.IsNone

    /// Während eines Schlags gegen Zwei oder Drei gehört der Funk ihnen. Kleine Rufe schweigen, das Drehbuch wartet.
    let gripped (s: PrologueState) = s.Strike.Mode <> StrikeMode.Calm || s.Strike.Lines.Count > 0

    /// SCHLEIER-0 fliegt diese Maschine.
    let veiled (s: PrologueState) idx = idx >= firstWraith && s.Allies.[idx].Alive && s.Strike.Veils.[idx - firstWraith].Age >= 0.0

    /// Diese Maschine flieht, brennt oder springt gerade und fliegt nicht mehr in der Formation.
    let stricken (s: PrologueState) idx = veiled s idx || (s.Strike.Mode >= StrikeMode.Hunted && s.Strike.Prey = idx)

    /// Spricht sofort. Der Aufrufer stellt sicher, dass das Netz frei ist.
    let speak (s: PrologueState) id =
        let cue = squadLines |> Array.find (fun l -> l.Id = id)
        s.SquadCall <- Some { Cue = cue; Remaining = cue.Duration }
        s.SquadSaid.[id] <- s.BattleTime
        s.SquadCallAt <- s.BattleTime + cue.Duration + 3.5
        s.AudioCues.Add(RadioCue cue)

    /// Ein Ruf spricht nur in eine Funklücke. Ist das Netz belegt, steht er als Text im Datenfunk.
    let call (s: PrologueState) id =
        let now = s.BattleTime
        let rested = match s.SquadSaid.TryGetValue id with | true, at -> now > at + 38.0 | _ -> true
        if s.EscalationStarted || gripped s || now < s.SquadCallAt || not rested then false
        else
            let cue = squadLines |> Array.find (fun l -> l.Id = id)
            let voiced = quiet s
            if not voiced && s.Messages.Count > 0 then false
            else
                if voiced then speak s id
                else
                    report s cue.Speaker cue.Text
                    s.SquadSaid.[id] <- now
                    s.SquadCallAt <- now + 7.0
                true

    /// Zwei und Drei wechseln sich ab. Wer gefallen ist, wird übergangen.
    let private answer (s: PrologueState) (lines: string[]) =
        let mutable said = false
        for n = 0 to lines.Length - 1 do
            let id = lines.[(s.SquadTurn + n) % lines.Length]
            if not said && s.Allies.[if id.StartsWith "squad_two" then firstWraith else firstWraith + 1].Alive then
                said <- call s id
        if said then s.SquadTurn <- s.SquadTurn + 1

    let receive (s: PrologueState) =
        if s.Messages.Count > 0 && s.BattleTime >= s.MessageUntil then
            if s.MessageUntil > 0.0 then s.Messages.RemoveAt 0
            while s.Messages.Count > 0 && s.Messages.[0].Expires < s.BattleTime do
                s.Messages.RemoveAt 0
            s.MessageUntil <- 0.0
            if s.Messages.Count > 0 then
                s.MessageUntil <- s.BattleTime + 3.8
                s.AudioCues.Add(DataSignal s.Messages.[0].Hostile)

    let inbound (e: PrologueEnemy) = e.Alive && e.Role = AetherRole.Bomber && not e.BombAway

    let nearestBomber (s: PrologueState) (position: Vec3) skip =
        let mutable nearest = infinity
        let mutable best = -1
        for i = 0 to s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if i <> skip && inbound e then
                let d = Vec3.distanceSq e.Position position
                if d < nearest then
                    nearest <- d
                    best <- i
        best

    let nearestStalker (s: PrologueState) (position: Vec3) =
        let mutable nearest = infinity
        let mutable best = -1
        for i = 0 to s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && e.Role = AetherRole.Stalker then
                let d = Vec3.distanceSq e.Position position
                if d < nearest then
                    nearest <- d
                    best <- i
        best

    let private fighter (e: PrologueEnemy) =
        e.Role = AetherRole.Wing || e.Role = AetherRole.Hunter || e.Role = AetherRole.Escort

    /// So lange bleibt ein Jäger das gemeinsame Ziel, wenn der Spieler ihn nicht mehr beschießt.
    let private focusTime = 9.0

    // Der Zweikampf mit VOLLZUG-01 und Claires Verfolger gehören dem Spieler allein.
    let private focus (s: PrologueState) idx marked =
        let e = s.Enemies.[idx]
        if fighter e && e.Alive && idx <> s.PursuerIdx && s.RaidTarget < 0
           && Vec3.distanceSq e.Position s.Wraith.Position < 1000.0 * 1000.0 then
            // Beim Schwenk über mehrere Gegner springt die Rotte nicht mit jedem Schuss um.
            let settled = s.SquadTarget >= 0 && s.BattleTime < s.SquadUntil - focusTime + 1.2
            if idx <> s.SquadTarget && (marked || not settled) then
                s.SquadTarget <- idx
                answer s [| "squad_two_attack"; "squad_three_attack"; "squad_two_target"; "squad_three_target" |]
            if idx = s.SquadTarget then s.SquadUntil <- s.BattleTime + focusTime

    // Ein automatisch gewählter Kontakt ist noch kein Angriffsbefehl.
    // Auf Bomber gehen zuerst Zwei und Drei mit. Für Gefallene rückt ein Jäger der Merian nach.
    let engage (s: PrologueState) idx marked =
        if idx >= 0 && idx < s.Enemies.Count && not s.EscalationStarted then
            if inbound s.Enemies.[idx] then
                if s.RaidTarget < 0 then
                    let mutable joined = 0
                    for i in [| 4; 5; 0; 1; 2; 3 |] do
                        let a = s.Allies.[6 + i]
                        if a.Alive && a.Hull > 0.2 * a.MaxHull && joined < 2 && not (stricken s (6 + i)) then
                            s.WingPairs.[i].Joined <- true
                            let shadow = a.Kind = AllyKind.AllyWraith
                            let lead = if i = 4 then "squad_two_bomber" else "squad_three_bomber"
                            if not (shadow && joined = 0 && call s lead) then
                                report s a.Callsign
                                    (if joined > 0 then "Rechte Seite steht. Wir nehmen die Bomber im Kreuzfeuer."
                                     elif shadow then "Bin an deinem Flügel, Führung. Ich geh links rein."
                                     else "Bin bei dir, Banshee. Ich geh links rein.")
                            joined <- joined + 1
                    if joined = 0 then report s "MERIAN" "Keine Jäger mehr frei. Du bist auf dich gestellt."
                s.SquadTarget <- -1
                s.RaidTarget <- idx
            else focus s idx marked

    /// Der gemeinsam bekämpfte Jäger ist zerstört. Zwei oder Drei quittieren es.
    let fallen (s: PrologueState) (e: PrologueEnemy) player =
        if s.SquadTarget >= 0 && obj.ReferenceEquals(e, s.Enemies.[s.SquadTarget]) then
            s.SquadTarget <- -1
            answer s (if player then [| "squad_two_praise"; "squad_three_praise" |] else [| "squad_two_kill"; "squad_three_kill" |])

    /// Eine der beiden Wraith meldet ihren ersten schweren Treffer.
    let wounded (s: PrologueState) (ally: AllyShip) =
        let id = if obj.ReferenceEquals(ally, s.Allies.[firstWraith]) then "squad_two_hit" else "squad_three_hit"
        if not (s.SquadSaid.ContainsKey id) then call s id |> ignore

    let loss (s: PrologueState) name =
        // Die Anzeige kommt sofort, auch wenn gerade jemand spricht.
        let msg = { Sender = name; Text = "Signal verloren."; Hostile = false; Expires = s.BattleTime + 8.0 }
        if s.Messages.Count > 0 && s.Messages.[0].Text = msg.Text then s.Messages.Insert(1, msg)
        else
            s.Messages.Insert(0, msg)
            s.MessageUntil <- s.BattleTime + 2.5
        s.AudioCues.Add(DataSignal true)

    /// Schild unter 40 %: Drei löst sich vom gemeinsamen Ziel und hält dem Spieler den Rücken frei.
    let private exposed (s: PrologueState) = s.Wraith.Shield < 0.4 * s.Wraith.MaxShield

    let private assign (s: PrologueState) (ally: AllyShip) (pilot: FtaFighter) partner =
        if pilot.Joined then
            let other = if partner then nearestBomber s ally.Position s.RaidTarget else -1
            pilot.Target <- if other >= 0 then other else s.RaidTarget
        elif ally.Kind = AllyKind.AllyWraith && s.Strike.Mode = StrikeMode.Hunted then
            // Der andere Flügelmann schießt auf die Verfolger, abschütteln muss sie der Spieler.
            pilot.Target <- nearestStalker s ally.Position
        elif ally.Kind = AllyKind.AllyWraith && s.SquadTarget >= 0
             && not (exposed s && obj.ReferenceEquals(ally, s.Allies.[firstWraith + 1])) then
            pilot.Target <- s.SquadTarget
        else
            // Ein Paar bleibt zur Nahsicherung. Es überlässt den Verfolger der Wraith.
            let mutable best = if ally.Kind = AllyKind.AllyWraith then 550.0 * 550.0 else 780.0 * 780.0
            pilot.Target <- -1
            for j = 0 to s.Enemies.Count - 1 do
                let e = s.Enemies.[j]
                if e.Alive && fighter e then
                    let d = Vec3.distanceSq ally.Position e.Position
                    let priority = if ally.Kind = AllyKind.AllyWraith then "WRAITH" else "MERIAN"
                    let cost = if e.Objective = priority then d * 0.65 else d
                    if cost < best then
                        best <- cost
                        pilot.Target <- j

    let limit most (d: Vec3) =
        let len = Vec3.length d
        if len > most then d * (most / len) else d

    /// Steuerbord der Formation. Sie legt sich mit dem Spieler auf die Seite, sonst rutschen
    /// die Maschinen in Querlage oben und unten aus dem Bild.
    let squadRight (s: PrologueState) axis =
        let right = Vec3.cross axis s.SquadUp
        Vec3.normalize (if Vec3.lengthSq right > 0.01 then right else Quat.right s.Wraith.Rotation)

    /// Platz in der Staffel: vorn links und rechts, im Blick der Verfolgerkamera und neben der Schusslinie.
    let private formation (s: PrologueState) side =
        let axis = s.SquadHeading
        let right = squadRight s axis
        s.Wraith.Position + axis * 84.0 + right * (side * 47.0) + Vec3.cross right axis * (5.0 - side * 2.0)

    /// Wer vor das Visier des Spielers gerät, wird zur Seite gedrückt.
    let private clearSight (w: WraithCraft) (position: Vec3) =
        let sight = Quat.forward w.Rotation
        let offset = position - w.Position
        let depth = Vec3.dot offset sight
        if depth < 0.0 || depth > 480.0 then Vec3.zero
        else
            let lateral = offset - sight * depth
            let room = 27.0 + depth * 0.07
            let distance = Vec3.length lateral
            if distance >= room then Vec3.zero
            else (if distance > 1.0 then lateral * (1.0 / distance) else Quat.right w.Rotation) * (170.0 * (1.0 - distance / room))

    /// Wechselrede der vier Maschinen, sobald das Drehbuch eine Lücke lässt.
    let private converse (s: PrologueState) =
        let claire = s.Allies.[4]
        let two, three = s.Allies.[firstWraith], s.Allies.[firstWraith + 1]
        let once id = if quiet s && not (s.SquadSaid.ContainsKey id) then call s id |> ignore
        if claire.Alive && claire.Hull >= 0.5 * claire.MaxHull then
            if two.Alive <> three.Alive then once "squad_claire_lost"
            elif two.Alive && s.TriggeredRadio.Contains "prolog_07_beryllium_wing" then once "squad_claire_wing"
            if s.RaidTarget >= 0 then once "squad_claire_bomber"
            if two.Alive && s.SquadSaid.ContainsKey "squad_claire_wing" then once "squad_two_silex"
        if exposed s && Seq.exists (fun (e: PrologueEnemy) -> e.Alive && e.Objective = "WRAITH") s.Enemies then
            answer s [| "squad_three_cover"; "squad_two_cover" |]

    let update (s: PrologueState) dt fireBolt clearLine =
        let lead = s.Wraith
        s.SquadHeading <- Vec3.normalize (Vec3.lerp s.SquadHeading (Quat.forward lead.Rotation) (1.0 - exp (-4.5 * dt)))
        let up = Quat.up lead.Rotation
        let settled = Vec3.lerp s.SquadUp up (1.0 - exp (-1.8 * dt))
        s.SquadUp <- if Vec3.lengthSq settled > 0.01 then Vec3.normalize settled else up
        if s.SquadTarget >= 0 then
            let e = s.Enemies.[s.SquadTarget]
            if not e.Alive || s.BattleTime > s.SquadUntil || Vec3.distanceSq e.Position lead.Position > 1100.0 * 1100.0 then
                s.SquadTarget <- -1
        converse s
        if s.RaidTarget >= 0 && not (inbound s.Enemies.[s.RaidTarget]) then
            s.RaidTarget <- nearestBomber s s.Wraith.Position -1
            if s.RaidTarget < 0 then
                let mutable replied = false
                for i = 0 to s.WingPairs.Length - 1 do
                    let a = s.Allies.[6 + i]
                    let p = s.WingPairs.[i]
                    if p.Joined && a.Alive && not replied then
                        let released = s.Bolts |> Seq.exists (fun b -> b.Bomb)
                        report s a.Callsign
                            (if released then "Bomben sind raus! Zurück zur Merian!"
                             elif a.Kind = AllyKind.AllyWraith then "Himmel frei, Führung. Wir schließen wieder auf."
                             else "Himmel frei, Banshee. Wir gehen zurück zur Merian.")
                        replied <- true
                    p.Joined <- false
        let mutable slot = 0
        for i = 0 to s.WingPairs.Length - 1 do
            let a = s.Allies.[6 + i]
            let p = s.WingPairs.[i]
            if a.Alive && not (stricken s (6 + i)) then
                let side = if (if p.Joined then slot else i) % 2 = 0 then -1.0 else 1.0
                assign s a p (slot = 1)
                if p.Joined then slot <- slot + 1
                let phase = s.BattleTime * 0.22 + float i * 1.57
                let mutable post =
                    s.Allies.[0].Position + Vec3(side * (230.0 + 92.0 * sin phase), (if i < 2 then 125.0 else -125.0), -185.0 + 210.0 * cos phase)
                let shadow = a.Kind = AllyKind.AllyWraith
                if shadow then
                    post <- formation s side
                    if p.Target >= 0 then
                        let e = s.Enemies.[p.Target]
                        if p.Target = s.SquadTarget then
                            // Zange: Beide gehen neben der Schusslinie des Spielers an die Flanken seines Ziels.
                            let axis = Vec3.normalize (e.Position - lead.Position)
                            let flank = squadRight s axis
                            let reach = min 420.0 (max 76.0 (Vec3.distance lead.Position e.Position - 210.0))
                            // Zwei fliegt links höher, unten links stehen die Instrumente.
                            post <- lead.Position + axis * reach + flank * (side * (46.0 + 0.11 * reach)) + s.SquadUp * (12.0 - side * 9.0)
                        else
                            // Kurzer Ausfall gegen einen Angreifer, ohne den Spieler zu verlassen.
                            post <- post + limit 115.0 ((e.Position - post) * 0.34)
                let mutable face = Vec3.zero
                if p.Target >= 0 then
                    let e = s.Enemies.[p.Target]
                    let delta = e.Position - a.Position
                    let dist = Vec3.length delta
                    if p.Joined then
                        let w = s.Wraith
                        let axis = Vec3.normalize (e.Position - w.Position)
                        let flank = Vec3.normalize (Vec3.cross axis Vec3.unitY) * side
                        // Vom Flügel auf die Flanke des Bombers ausscheren, Visier frei halten.
                        post <- w.Position + axis * min 420.0 (max 0.0 (Vec3.distance w.Position e.Position - 230.0))
                                + flank * 106.0 + Vec3.unitY * (side * 42.0)
                    let vel = e.Velocity
                    let flight = Ballistics.interceptTime delta.X delta.Y delta.Z vel.X vel.Y vel.Z 460.0
                    if flight > 0.0 && flight < 1.7 && dist > 10.0 then
                        let aim = e.Position + vel * flight
                        face <- Vec3.normalize (aim - a.Position)
                        if a.FireCooldown <= 0.0 && Vec3.dot face (Quat.forward a.Rotation) > 0.93
                           && clearLine s a.Position aim -1 p.Target then
                            fireBolt s (if shadow then 3 else 1) a.Position face 460.0 (if p.Joined then 11.0 else 5.0) 1.75
                            a.FireCooldown <- if p.Joined then 0.39 elif shadow && p.Target = s.SquadTarget then 0.6 elif shadow then 0.84 else 1.1
                            s.AudioCues.Add(AllyLaser a.Position)
                let delta = post - a.Position
                let desired =
                    // Die Staffel fliegt die Fahrt des Spielers mit und gleicht nur den Rest aus.
                    if shadow then lead.Velocity + limit 190.0 (delta * 2.6) + clearSight lead a.Position
                    else limit (if p.Joined then 236.0 else 130.0) (delta * 1.5)
                p.Velocity <- Vec3.lerp p.Velocity desired (1.0 - exp ((if shadow then -4.5 else -3.0) * dt))
                a.Position <- Vec3.mulAdd a.Position p.Velocity dt
                let mutable up = if shadow then s.SquadUp else Vec3.unitY
                if shadow then
                    // In der Formation zeigt die Nase in Flugrichtung, beim Versetzen legt sich die Maschine auf die Seite.
                    let right = Quat.right a.Rotation
                    up <- Vec3.normalize (up + right * max -0.9 (min 0.9 (Vec3.dot (p.Velocity - lead.Velocity) right / 85.0)))
                    if Vec3.lengthSq face < 0.01 then face <- s.SquadHeading * 60.0 + (p.Velocity - lead.Velocity)
                elif Vec3.lengthSq face < 0.01 then face <- p.Velocity
                if Vec3.lengthSq face > 0.01 then
                    a.Rotation <- Quat.slerp a.Rotation (Quat.lookRotation face up) (1.0 - exp (-5.0 * dt))
