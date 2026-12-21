namespace SpaceEngine

open System

/// Phase des Ofengangs in Ofenhausen (Raffinerie Helios-IV).
type SlagPhase =
    | Feeding = 0
    | HighBurn = 1
    | Tap = 2
    | Cool = 3

/// Ausreißer eines Ofengangs (WELT_REGELN R4): deterministisch aus der Zyklusnummer.
type SlagOutlier =
    /// Seltener: Der Abstich fällt aus, die gesamte Glutsohle bleibt kalt und ruhig.
    | ColdTap
    /// Größer: Grellweißer Überbrand, doppelte Hitzereichweite, doppelte Ausbeute danach.
    | Overburn
    /// Unerklärt: Ungebuchtes Bypass-Ventil tief im Ruß mit blauweißem Kaltlicht.
    | GhostShift of position: Vec3

/// Der Ofengang von Ofenhausen (WELT_REGELN R16): Statt einer globalen Ampel wie in Gütsel
/// wandert eine glühende Schlackefront räumlich von Hephaistos über die Malochergasse zur
/// Schlackenzunge. Grafik, Lichter und Hitze lesen dieselbe Zeitfunktion.
[<RequireQualifiedAccess>]
module SlagCycle =

    [<Literal>]
    let Sector = 1

    /// Gesamtdauer eines Ofengangs in Sekunden (~3 min 20 s).
    [<Literal>]
    let Cycle = 200.0

    [<Literal>]
    let FeedEnd = 90.0

    [<Literal>]
    let HighBurnEnd = 130.0

    [<Literal>]
    let TapEnd = 160.0

    /// Anteil der Zyklen mit Ausreißer.
    [<Literal>]
    let OutlierChance = 0.25

    /// Baustufe der Filterbank »Dritte Lunge« (0..3); von den Regeln gesetzt, von Nebel & Lichtern gelesen.
    let mutable FilterStage = 0

    /// Ob das Pumpwerk »Dicke Luft« schon läuft (schaltet die türkise Kühlfahne sichtbar an).
    let mutable PumpRunning = false

    /// Aktiver Ausreißer (von `HeatRules.update` gesetzt, von Lichtern & Logik gelesen).
    let mutable ActiveOutlier : SlagOutlier option = None

    /// Ort des ungebuchten Bypass-Ventils im Ausreißer »Schwarzschicht«, solange unentdeckt.
    let mutable GhostBeacon : Vec3 option = None

    /// Aktuelle Rußwolke nach einem gesprengten Druckablass-Ventil (Ort, Restzeit in s).
    let mutable BlastCloud : (Vec3 * float) option = None

    /// Merker für gefundene Schwarzschicht (Zyklus + 1).
    [<Literal>]
    let GhostMark = "schwarzschicht"

    // Geschaltete Lampencodes ab 100 (damit Gütsels ShiftClock-Codes 1..39 unberührt bleiben).
    [<Literal>]
    let LampFurnace = 101

    /// Masten in der Malochergasse: Code 110 + Mastindex (0..5).
    [<Literal>]
    let LampWaveBase = 110

    /// Baulichter der Filterbank »Dritte Lunge«: Code 121..123.
    [<Literal>]
    let LampFilterBase = 120

    /// AETHER-Warntafel an der Filterbank: rot bis Stufe 2, ab Stufe 3 ruhig.
    [<Literal>]
    let LampFilterClean = 124

    /// Erntereife-Blinker der Schlackenzunge im Abkühl-Fenster.
    [<Literal>]
    let LampZunge = 130

    /// Türkises Kühlfahnen-Licht am Pumpwerk »Dicke Luft«.
    [<Literal>]
    let LampPump = 131

    /// Wegpunkte der wandernden Abstich-Welle: Hephaistos-Auslass → Malochergasse → Schlackenzunge.
    let waveStart = Vec3(-160.0, -940.0, 140.0)
    let waveMid = Vec3(-513.0, -20.0, 68.0)
    let waveEnd = OfenLayout.schlackenZunge

    let private hash (n: float) =
        let x = sin (n * 127.1) * 43758.5453
        x - floor x

    let local (time: float) = ((time % Cycle) + Cycle) % Cycle

    let cycleIndex (time: float) = int (floor (time / Cycle))

    let phase (time: float) =
        let t = local time
        if t < FeedEnd then SlagPhase.Feeding
        elif t < HighBurnEnd then SlagPhase.HighBurn
        elif t < TapEnd then SlagPhase.Tap
        else SlagPhase.Cool

    let remaining (time: float) =
        let t = local time
        if t < FeedEnd then FeedEnd - t
        elif t < HighBurnEnd then HighBurnEnd - t
        elif t < TapEnd then TapEnd - t
        else Cycle - t

    let phaseName (p: SlagPhase) =
        match p with
        | SlagPhase.Feeding -> "BESCHICKUNG"
        | SlagPhase.HighBurn -> "HOCHBRAND"
        | SlagPhase.Tap -> "ABSTICH"
        | _ -> "ABKÜHLUNG"

    /// Deterministische Position des Schwarzschicht-Ventils im Ruß (außerhalb des Hafens).
    let ghostPosition (cycle: int) =
        let angle = hash (float cycle * 1.91 + 4.3) * 2.0 * Math.PI
        let r = 240.0 + 360.0 * hash (float cycle * 2.73 + 1.1)
        let y = (hash (float cycle * 3.17 + 0.4) - 0.5) * 460.0
        OfenLayout.brennkammer + Vec3(cos angle * r, y, sin angle * r)

    /// Ausreißer des Ofengangs `cycle` (Neuladen würfelt nicht neu).
    let rollOutlier (cycle: int) =
        if hash (float cycle * 0.819 + 7.1) >= OutlierChance then None
        else
            match int (hash (float cycle * 1.53 + 3.4) * 3.0) with
            | 0 -> Some ColdTap
            | 1 -> Some Overburn
            | _ -> Some (GhostShift (ghostPosition cycle))

    let isColdTap (time: float) =
        match ActiveOutlier with
        | Some ColdTap -> true
        | _ -> false

    let isOverburn (time: float) =
        match ActiveOutlier with
        | Some Overburn -> true
        | _ -> false

    /// Fortschritt der räumlichen Welle (0..1) während `Tap` (oder Warnwelle während `HighBurn`).
    let waveProgress (time: float) =
        let t = local time
        if t >= HighBurnEnd && t < TapEnd then Some ((t - HighBurnEnd) / (TapEnd - HighBurnEnd))
        else None

    let warnProgress (time: float) =
        let t = local time
        if t >= FeedEnd && t < HighBurnEnd then Some ((t - FeedEnd) / (HighBurnEnd - FeedEnd))
        else None

    /// Punkt entlang der zweistufigen Schlackebahn für u ∈ [0, 1].
    let waveSample (u: float) =
        let u = max 0.0 (min 1.0 u)
        if u < 0.6 then Vec3.lerp waveStart waveMid (u / 0.6)
        else Vec3.lerp waveMid waveEnd ((u - 0.6) / 0.4)

    /// Aktuelle Position der glühenden Abstich-Front (leer außerhalb von `Tap` oder bei `ColdTap`).
    let wavePoint (time: float) =
        if isColdTap time then None
        else waveProgress time |> Option.map waveSample

    /// Intensität der Ofenhitze (0..1) für die Vakuumschmelze von Hephaistos.
    let furnaceLevel (time: float) =
        if isColdTap time then 0.08
        else
            match phase time with
            | SlagPhase.Feeding -> 0.35 + 0.1 * sin (time * 0.8)
            | SlagPhase.HighBurn ->
                let t = (local time - FeedEnd) / (HighBurnEnd - FeedEnd)
                0.55 + 0.4 * t
            | SlagPhase.Tap -> 1.0
            | _ ->
                let t = (local time - TapEnd) / (Cycle - TapEnd)
                0.85 * (1.0 - t * 0.6)

    /// Blinkmuster der unbekannten Schwarzschicht-Boje (blauweißer Doppelklopftakt).
    let ghostPulse (time: float) =
        let t = ((time % 1.8) + 1.8) % 1.8
        if t < 0.08 || (t > 0.22 && t < 0.30) || (t > 0.82 && t < 0.90) then 1.0 else 0.18

    /// Helligkeit eines geschalteten Leuchtfeuers mit Code ≥ 100.
    let lamp (code: int) (time: float) =
        match code with
        | LampFurnace -> furnaceLevel time
        | c when c >= LampWaveBase && c < LampWaveBase + 6 ->
            if isColdTap time then 0.08
            else
                let idx = float (c - LampWaveBase) / 5.0
                match waveProgress time with
                | Some u ->
                    let d = abs (u - idx)
                    if d < 0.22 then 1.0 else 0.16
                | None ->
                    match warnProgress time with
                    | Some u ->
                        let d = abs (u - idx)
                        if d < 0.20 then 0.35 + 0.65 * abs (sin (time * 8.0)) else 0.10
                    | None -> 0.10
        | c when c > LampFilterBase && c <= LampFilterBase + 3 ->
            if FilterStage >= c - LampFilterBase then
                if c = LampFilterBase + 2 then 0.4 + 0.6 * abs (sin (time * 19.0 + float c)) else 0.92
            else 0.06
        | LampFilterClean ->
            if FilterStage >= 3 then 0.12 else 0.4 + 0.6 * abs (sin (time * 3.1))
        | LampZunge ->
            if phase time = SlagPhase.Cool then 0.2 + 0.8 * Math.Pow(max 0.0 (cos (time * 5.0)), 6.0)
            elif phase time = SlagPhase.Tap && not (isColdTap time) then 0.04
            else 0.18
        | LampPump ->
            if PumpRunning then 0.72 + 0.28 * sin (time * 2.2) else 0.08
        | _ -> 0.0

    let reset () =
        FilterStage <- 0
        PumpRunning <- false
        ActiveOutlier <- None
        GhostBeacon <- None
        BlastCloud <- None
