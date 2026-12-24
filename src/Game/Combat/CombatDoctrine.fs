namespace SpaceEngine

/// Wie eine Fraktion als Verband kämpft. Rolle, Können und Persönlichkeit gehören dem
/// einzelnen Piloten, die Doktrin regelt das Zusammenspiel. Waffen und Flugwerte bleiben gleich.
///
///   AETHER    Linie. Eine Front, eine Salve, ein Kommando. Fällt das Führungsschiff, stockt der Verband.
///             Raum: eine Wand in mehreren Höhen, die sich nur träge mitdreht. Keiner schießt durch das eigene
///             Schiff vor ihm. Wer schnell an ihre Kante fliegt, hat nur noch das vorderste gegen sich.
///   Nox       Rudel. Wen du jagst, der lockt dich weg, und die anderen fallen dir ins Heck.
///             Raum: jeder aus einer anderen Richtung, auch von oben und unten, gern im Schatten eines Brockens.
///   Marauder  Falle. Alle warten auf die erste gemeinsame Salve, schießen wild und ducken sich hinter Brocken oder die Klammer.
///             Raum: Die Klammer bleibt vorn sichtbar, die anderen tauchen unter dem Spieler durch.
module CombatDoctrine =
    type Kind = Aether | Nox of prize: float | Ambush

    type Duty =
        | Free = 0
        /// AETHER: fester Platz in der Feuerlinie neben dem Führungsschiff.
        | Line = 1
        /// AETHER: Das Führungsschiff ist gefallen, es fehlt der Feuerbefehl.
        | Leaderless = 2
        /// Nox: im Visier des Spielers, zieht ihn von den anderen weg.
        | Bait = 3
        /// Nox: noch vor der Nase des Spielers, sucht erst dessen Heck.
        | Stalk = 4
        /// Marauder: Die Falle ist noch offen, keiner schießt vor den anderen.
        | Hold = 5
        /// Nox: schleicht im Schatten von Brocken heran.
        | Sneak = 6

    type State =
        { mutable Duty: Duty
          mutable Until: float
          mutable Ready: float
          /// Seit wann der Spieler dieses Schiff im Visier hat, negativ: gar nicht.
          mutable Marked: float
          /// Slot des Führungsschiffs, -1 ohne.
          mutable Leader: int
          /// AETHER: Platz in der Linie, 0, 1, 2 ... abwechselnd links und rechts.
          /// Marauder: Reihenfolge bei der Eröffnung, -1 nach dem ersten Schuss.
          mutable Rank: int
          mutable Sprung: bool
          /// AETHER: Ein anderes Schiff führt gerade den Strahl.
          mutable BeamHeld: bool
          /// AETHER: Blickrichtung der Wand, geführt vom Führungsschiff. Null ohne.
          mutable Front: Vec3
          /// Deckung für die Feuerpause und Zeitpunkt der nächsten Suche.
          mutable Post: Vec3 option
          mutable Search: float
          /// Nox: eigene Anflugrichtung als Winkel um die Längsachse des Spielers (rad), negativ ohne.
          mutable Quarter: float
          /// Nox: nächster Brocken auf dem verdeckten Anflug, Ende der Wartezeit dort und des Anflugs.
          mutable Cover: Vec3 option
          mutable Wait: float
          mutable SneakEnd: float
          mutable SneakReady: float
          /// Ein Brocken verdeckt dem Spieler die Sicht auf dieses Schiff.
          mutable Hidden: bool
          /// Marauder: "unten" aus Sicht des Spielers zu Beginn dieses Anlaufs. Wer sich dreht, hat sie vor sich.
          mutable Below: Vec3 }

    let create () =
        { Duty = Duty.Free; Until = 0.0; Ready = 0.0; Marked = -1.0; Leader = -1; Rank = 0; Sprung = false; BeamHeld = false; Front = Vec3.zero; Post = None; Search = 0.0
          Quarter = -1.0; Cover = None; Wait = 0.0; SneakEnd = 0.0; SneakReady = 0.0; Hidden = false; Below = Vec3.zero }

    let reset s =
        s.Duty <- Duty.Free
        s.Until <- 0.0
        s.Ready <- 0.0
        s.Marked <- -1.0
        s.Leader <- -1
        s.Rank <- 0
        s.Sprung <- false
        s.BeamHeld <- false
        s.Front <- Vec3.zero
        s.Post <- None
        s.Search <- 0.0
        s.Quarter <- -1.0
        s.Cover <- None
        s.Wait <- 0.0
        s.SneakEnd <- 0.0
        s.SneakReady <- 0.0
        s.Hidden <- false
        s.Below <- Vec3.zero

    /// Schleicht oder lauert hinter einem Brocken, für den Spieler nicht zu orten.
    let unseen s = s.Duty = Duty.Sneak && s.Hidden

    /// So lange wartet die Linie nach dem Verlust ihres Führungsschiffs auf einen neuen Befehl (s).
    let commandGap = 2.6

    /// Abstand zwischen zwei Plätzen der Wand (m), ihre Drehung zum Spieler (rad/s) und der größte
    /// Abstand, in dem Schiffe mit kurzer Reichweite vor ihr stehen (m).
    let lineSpacing = 44.0
    let wallTurn = 0.12
    let wallScreen = 110.0

    /// Erst wer so lange im Visier bleibt, spielt den Köder. Danach zieht er den Spieler höchstens
    /// so lange weg und greift dann wieder normal an.
    let markTime = 0.6
    let baitTime = 3.4
    let baitPause = 4.5

    /// Länger lauert kein Pirat vor der Nase des Spielers (s).
    let stalkPatience = 6.0

    /// Spätestens dann schnappt die Falle zu, auch wenn noch einer fehlt (s).
    let trapPatience = 5.0

    /// Wer auf der Lauer liegt, hat schon halb geladen. Die Schiffe eröffnen kurz nacheinander (s):
    /// Wer dem ersten Schuss ausweicht, fliegt in den nächsten.
    let trapPreload = 0.5
    let trapStagger = 0.45

    /// Zivile Lafetten schwenken grob: Marauder feuern schon bei knapp drei Grad Abweichung (rad).
    let sprayCone = 0.05

    /// Marauder ducken sich auch hinter kleinere Brocken als andere Piloten (Radius in m).
    /// Liegt keiner da, fahren sie so weit hinter ihre gepanzerte Klammer.
    let smallCover = 14.0
    let behindTug = 30.0

    /// Ein verdeckter Anflug dauert höchstens so lange (s). Hinter jedem Brocken wartet der Pirat,
    /// bis der Spieler wegsieht, längstens `sneakHold`. Danach greift er eine Weile offen an.
    let sneakTime = 8.0
    let sneakHold = 1.8
    let sneakPause = 9.0
    /// Am Überfallpunkt liegen die Nox schon im Versteck. Sie brechen gemeinsam aus, sobald der Spieler am
    /// ersten vorbei ist, frühestens nach dem Funkspruch und spätestens nach `lairHold` (s).
    let lairQuiet = 1.6
    let lairHold = 3.8
    /// Näher schleicht im laufenden Gefecht keiner mehr. Wer dran ist, soll schießen.
    let sneakRange = 250.0
    /// So viel länger als der direkte Kurs darf der verdeckte Weg sein.
    let sneakDetour = 1.45

    /// Marauder fliegen unter dem Spieler an: erst steil, nahe der Schussweite flacher, damit der Bug
    /// rechtzeitig herumkommt. `room` ist der Abstand bis zur Schussweite (m). Tief genug sind sie ab
    /// dem zweiten Wert, einem Anteil der Entfernung. Das träge Maultier taucht flacher.
    let dive agile room =
        if agile then struct (max 0.25 (min 0.8 (room / 130.0)), 0.55) else struct (0.25, 0.3)

    /// Nur schwere Schiffe führen. Späher und Drohnen geben keine Befehle.
    let commands role = role = EnemyRole.Gunship || role = EnemyRole.Bomber || role = EnemyRole.Commander

    // Plätze der Wand um das Führungsschiff, quer und hoch in Abständen von lineSpacing. Benachbarte
    // Ränge stehen sich gegenüber, so bleibt die Wand auch nach Verlusten ausgewogen.
    let private wall = [| 1.0, 0.7; -1.0, -0.7; 1.0, -0.7; -1.0, 0.7; 0.0, 1.5; 0.0, -1.5; 2.0, 0.0; -2.0, 0.0 |]

    /// Versatz eines Platzes in der Wand. `axis` ist ihre Blickrichtung.
    let wallOffset (axis: Vec3) rank =
        let across = Vec3.normalize (Vec3.cross axis (if abs axis.Y > 0.95 then Vec3.unitX else Vec3.unitY))
        let x, y = wall.[rank % wall.Length]
        let spread = lineSpacing * (1.0 + 0.7 * float (rank / wall.Length))
        across * (x * spread) + Vec3.cross across axis * (y * spread)

    /// Platz in der Wand: neben, über oder unter dem Führungsschiff. Wer nur auf `range` trifft, steht weiter vorn.
    let wallPost (leader: Vec3) (front: Vec3) (target: Vec3) range rank =
        let screen = max 0.0 (min wallScreen (Vec3.distance leader target - range))
        leader + front * screen + wallOffset front rank

    /// Dreht die Wand höchstens um `step` (rad) zum Spieler. Ein schnelles Schiff kommt so an ihre Kante.
    let turnFront (front: Vec3) (wanted: Vec3) step =
        if Vec3.lengthSq front = 0.0 then wanted
        else
            let agree = Vec3.dot front wanted
            let across = wanted - front * agree
            let width = Vec3.length across
            if agree > cos step then wanted
            elif width < 1e-4 then Vec3.normalize (front + Quat.rotateVec3 (Quat.lookRotation front Vec3.unitY) Vec3.unitX * step)
            else Vec3.normalize (front + across * (tan step / width))

    /// Drohnen und Kanonenboote halten die Wand, Späher und Bomber fliegen frei.
    let inWall role = role = EnemyRole.Drone || role = EnemyRole.Gunship

    /// Das schwerste Schiff führt und behält das Kommando, bis es fällt. Nur die Korvette löst es ab.
    /// Sonst zöge die Wand mitten im Gefecht zu jeder schweren Verstärkung um.
    let flagship (world: World) (roleOf: int -> EnemyRole) (leaderOf: int -> int) =
        let mutable lead, best = -1, 0.0
        for i in 0 .. world.Enemies.Length - 1 do
            let role = roleOf i
            if world.Enemies.[i].Alive && commands role then
                let claim =
                    world.Enemies.[i].MaxHull
                    + (if role = EnemyRole.Commander then 200000.0 elif leaderOf i = i then 100000.0 else 0.0)
                if claim > best then
                    best <- claim
                    lead <- i
        lead

    /// Startplatz einer AETHER-Verstärkung in der Wand, solange das Führungsschiff noch auf Abstand steht.
    let muster (world: World) (roleOf: int -> EnemyRole) (leaderOf: int -> int) (role: EnemyRole) : Vec3 option =
        let flagship = flagship world roleOf leaderOf
        let mutable rank = 0
        for i in 0 .. world.Enemies.Length - 1 do
            if world.Enemies.[i].Alive && inWall (roleOf i) then rank <- rank + 1
        if not (inWall role) || flagship < 0 then None
        else
            let lead = world.Enemies.[flagship].Position
            let line = world.Player.Position - lead
            if Vec3.length line < 280.0 then None
            else Some (lead + wallOffset (Vec3.normalize line) (if inWall (roleOf flagship) then rank - 1 else rank))

    /// Richtungen für ein Rudel, gleichmäßig um den Spieler verteilt und immer auch über und unter ihm.
    let quarters count =
        match count with
        | 1 -> [| 1.05 |]
        | 2 -> [| 1.05; 4.19 |]
        | 3 -> [| 1.57; 3.93; 5.5 |]
        | 4 -> [| 0.96; 2.18; 4.1; 5.32 |]
        | _ -> Array.init count (fun i -> 1.57 + 6.2832 * float i / float count)

    /// Querrichtung zu einem Winkel um die Längsachse des Spielers: 0 rechts, ein Viertel oben.
    let lateral (target: Ship) angle =
        Quat.right target.Rotation * cos angle + Quat.up target.Rotation * sin angle

    /// Startplatz eines Nox am Überfallpunkt. Die schweren Schiffe stellen sich dem Spieler offen in den Weg,
    /// ohne sie der erste Jäger. Die anderen Jäger liegen über, unter und neben seiner Bahn im Schatten
    /// der Trümmer: Er fliegt in den Kessel. Ein schweres Schiff käme dort nicht rechtzeitig heraus.
    let lair (world: World) (target: Ship) (roles: EnemyRole[]) index =
        if commands roles.[index] || (index = 0 && not (Array.exists commands roles)) then None
        else
            let count = roles.Length
            let wanted = lateral target (quarters count).[index % count] + Quat.forward target.Rotation * 0.6
            CombatCover.lair world target.Position (Vec3.normalize wanted) (Quat.forward target.Rotation) 125.0 240.0 12.0

    /// Winkel, unter dem ein Schiff gerade neben dem Spieler steht.
    let angleOf (ship: Ship) (target: Ship) =
        let offset = ship.Position - target.Position
        atan2 (Vec3.dot offset (Quat.up target.Rotation)) (Vec3.dot offset (Quat.right target.Rotation))

    /// Weg aus dem Visier und zugleich weg vom Spieler: Wer folgt, dreht den anderen das Heck zu.
    let baitCourse (ship: Ship) (target: Ship) side now phase =
        let line = Vec3.normalize (ship.Position - target.Position)
        let nose = Quat.forward target.Rotation
        let off = line - nose * Vec3.dot line nose
        let lateral = if Vec3.lengthSq off > 1e-3 then Vec3.normalize off else Quat.right target.Rotation * side
        lateral * 0.9 + line * 0.6 + Quat.up target.Rotation * (0.25 * sin (now * 1.3 + phase))

    /// In weitem Bogen am Visier vorbei, dann auf einen Punkt hinter dem Spieler.
    let stalkCourse (ship: Ship) (target: Ship) quarter bearing =
        let nose = Quat.forward target.Rotation
        let offset = target.Position - ship.Position + target.Velocity * 0.8
        let wanted = lateral target quarter
        // Quer durchs Visier fliegt keiner: Wer auf der falschen Seite steht, zieht außen herum.
        let across = ship.Position - target.Position
        let across = across - nose * Vec3.dot across nose
        let width = Vec3.length across
        let course =
            if width < 25.0 then wanted
            else
                let now = across / width
                let agree = Vec3.dot now wanted
                if agree > -0.3 then Vec3.normalize (now * 0.6 + wanted)
                else
                    let round = Vec3.cross nose now
                    Vec3.normalize (now * 0.5 + (if Vec3.dot round wanted < 0.0 then -round else round))
        if bearing > 0.0 then offset + course * 185.0 - nose * 50.0
        else offset + course * 60.0 - nose * 130.0
