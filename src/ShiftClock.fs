namespace SpaceEngine

/// Phase des Schichttakts.
type ShiftPhase =
    | Green = 0
    | Yellow = 1
    | Red = 2

/// Der Schichttakt von Gütsel: eine Sektoruhr, nach der die Bauwerke arbeiten (WELT_REGELN R16).
/// Grün wird gearbeitet, Gelb heißt räumen, bei Rot atmet der Schacht aus und die Mannschaften
/// sind in Deckung. Die Schichtampeln an den Signalmasten zeigen den Takt; Logik und Licht lesen
/// dieselbe Zeit.
[<RequireQualifiedAccess>]
module ShiftClock =

    [<Literal>]
    let Cycle = 240.0

    [<Literal>]
    let GreenEnd = 150.0

    [<Literal>]
    let YellowEnd = 180.0

    /// So lange bläst der Schacht nach Beginn von Rot.
    [<Literal>]
    let VentTime = 6.0

    /// Sekunde innerhalb des laufenden Takts.
    let local (time: float) = ((time % Cycle) + Cycle) % Cycle

    /// Nummer des laufenden Takts (für »einmal je Schicht«).
    let cycleIndex (time: float) = int (floor (time / Cycle))

    let phase (time: float) =
        let t = local time
        if t < GreenEnd then ShiftPhase.Green
        elif t < YellowEnd then ShiftPhase.Yellow
        else ShiftPhase.Red

    /// Sekunden bis zum nächsten Phasenwechsel.
    let remaining (time: float) =
        let t = local time
        if t < GreenEnd then GreenEnd - t
        elif t < YellowEnd then YellowEnd - t
        else Cycle - t

    /// Bläst der Schacht gerade aus?
    let venting (time: float) =
        let t = local time
        t >= YellowEnd && t < YellowEnd + VentTime

    let phaseName (p: ShiftPhase) =
        match p with
        | ShiftPhase.Green -> "GRÜN"
        | ShiftPhase.Yellow -> "GELB"
        | _ -> "ROT"

    /// Baustufe des Erzleichters »Kumpel Anton« (0 bis 3); die Bauregeln setzen sie, die Lichter lesen sie.
    let mutable BuildStage = 0

    // Geschaltete Leuchtfeuer tragen eine negative Periode; ihr Betrag ist der Lampencode.
    [<Literal>]
    let LampRed = 1

    [<Literal>]
    let LampYellow = 2

    [<Literal>]
    let LampGreen = 3

    [<Literal>]
    let LampShaft = 4

    /// Baulichter: Code 10 + Stufe.
    [<Literal>]
    let LampBuild = 10

    /// Ergiebigkeit der Erznester (0 bis 1, je Nest); die Nestregeln setzen sie, der Erzhaufen am
    /// Schürflager glüht danach.
    let mutable NestYield : float[] = Array.create 4 1.0

    /// Nest mit der reichen Ader dieser Schicht (-1: keines); am Schürflager blinkt dann Bernstein.
    let mutable RichNest = -1

    /// Ausreißer »Fremdes Signal«: Ort der Boje, solange sie sendet.
    let mutable Foreign : Vec3 option = None

    /// Helligkeit der fremden Boje: violetter Doppelblitz, ein Muster, das sonst nirgends vorkommt.
    let foreignFlash (time: float) =
        let t = ((time % 2.4) + 2.4) % 2.4
        if t < 0.12 || (t > 0.32 && t < 0.44) then 1.0 else 0.3

    /// Erzhaufen am Schürflager: Code 20 + Nest.
    [<Literal>]
    let LampNest = 20

    /// Bernsteinblinker der reichen Ader: Code 30 + Nest.
    [<Literal>]
    let LampRich = 30

    /// Helligkeit eines geschalteten Leuchtfeuers.
    let lamp (code: int) (time: float) =
        let on p = if phase time = p then 1.0 else 0.05
        match code with
        | LampRed -> on ShiftPhase.Red
        | LampYellow -> on ShiftPhase.Yellow
        | LampGreen -> on ShiftPhase.Green
        | LampShaft ->
            // Gelb: der Schachtkopf glimmt im Sekundentakt auf; beim Ausatmen steht die Glutsäule.
            if venting time then 1.0
            elif phase time = ShiftPhase.Yellow then 0.25 + 0.75 * abs (sin (time * System.Math.PI))
            else 0.0
        | c when c > LampBuild && c <= LampBuild + 3 ->
            if BuildStage >= c - LampBuild then
                // Stufe zwei sind Schweißpunkte: unruhiges, grelles Flackern.
                if c = LampBuild + 2 then 0.35 + 0.65 * abs (sin (time * 23.0 + float c)) else 0.85
            else 0.0
        | c when c >= LampNest && c < LampNest + 10 ->
            let i = c - LampNest
            0.12 + 0.88 * (if i < NestYield.Length then max 0.0 (min 1.0 NestYield.[i]) else 1.0)
        | c when c >= LampRich && c < LampRich + 10 ->
            if RichNest = c - LampRich then 0.12 + 0.88 * System.Math.Pow(max 0.0 (cos (time * 5.2)), 6.0) else 0.0
        | _ -> 0.0
