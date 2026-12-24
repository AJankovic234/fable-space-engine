namespace SpaceEngine

/// Wie eine Fraktion als Verband kämpft. Rolle, Können und Persönlichkeit gehören dem
/// einzelnen Piloten, die Doktrin regelt das Zusammenspiel. Waffen und Flugwerte bleiben gleich.
///
///   AETHER    Linie. Eine Front, eine Salve, ein Kommando. Fällt das Führungsschiff, stockt der Verband.
///   Nox       Rudel. Wen du jagst, der lockt dich weg, und die anderen fallen dir ins Heck.
///   Marauder  Falle. Alle warten auf die erste gemeinsame Salve, schießen wild und ducken sich hinter Brocken oder die Klammer.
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
          /// Deckung für die Feuerpause und Zeitpunkt der nächsten Suche.
          mutable Post: Vec3 option
          mutable Search: float }

    let create () =
        { Duty = Duty.Free; Until = 0.0; Ready = 0.0; Marked = -1.0; Leader = -1; Rank = 0; Sprung = false; BeamHeld = false; Post = None; Search = 0.0 }

    let reset s =
        s.Duty <- Duty.Free
        s.Until <- 0.0
        s.Ready <- 0.0
        s.Marked <- -1.0
        s.Leader <- -1
        s.Rank <- 0
        s.Sprung <- false
        s.BeamHeld <- false
        s.Post <- None
        s.Search <- 0.0

    /// So lange wartet die Linie nach dem Verlust ihres Führungsschiffs auf einen neuen Befehl (s).
    let commandGap = 2.6

    /// Abstand zwischen zwei Plätzen der Linie (m).
    let lineSpacing = 44.0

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

    /// Nur schwere Schiffe führen. Späher und Drohnen geben keine Befehle.
    let commands role = role = EnemyRole.Gunship || role = EnemyRole.Bomber || role = EnemyRole.Commander

    /// Platz in der Feuerlinie: auf der Seite des Führungsschiffs, quer zur Blickrichtung aufgereiht.
    let linePost (leader: Vec3) (target: Vec3) range rank =
        let axis = Vec3.normalize (leader - target)
        let across = Vec3.normalize (Vec3.cross axis (if abs axis.Y > 0.95 then Vec3.unitX else Vec3.unitY))
        let side = if rank % 2 = 0 then 1.0 else -1.0
        target + axis * range + across * (float (rank / 2 + 1) * side * lineSpacing)

    /// Weg aus dem Visier und zugleich weg vom Spieler: Wer folgt, dreht den anderen das Heck zu.
    let baitCourse (ship: Ship) (target: Ship) side now phase =
        let line = Vec3.normalize (ship.Position - target.Position)
        let nose = Quat.forward target.Rotation
        let off = line - nose * Vec3.dot line nose
        let lateral = if Vec3.lengthSq off > 1e-3 then Vec3.normalize off else Quat.right target.Rotation * side
        lateral * 0.9 + line * 0.6 + Quat.up target.Rotation * (0.25 * sin (now * 1.3 + phase))

    /// In weitem Bogen am Visier vorbei, dann auf einen Punkt hinter dem Spieler.
    let stalkCourse (ship: Ship) (target: Ship) side bearing =
        let nose, right = Quat.forward target.Rotation, Quat.right target.Rotation
        let offset = target.Position - ship.Position + target.Velocity * 0.8
        // Die Seite nehmen, auf der das Schiff schon steht. Quer durchs Visier fliegt keiner.
        let lateral = Vec3.dot (ship.Position - target.Position) right
        let side = if abs lateral > 25.0 then sign lateral |> float else side
        if bearing > 0.0 then offset + right * (side * 185.0) - nose * 50.0
        else offset + right * (side * 60.0) - nose * 130.0
