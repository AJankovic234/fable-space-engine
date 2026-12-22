namespace SpaceEngine

/// Ein Ausreißer bricht für eine Schicht ein Muster, das der Spieler schon kennt (WELT_REGELN R4).
type OutlierKind =
    /// Größer: Im Nest ist jeder Erzbrocken Bernstein.
    | MotherLode of nest: int
    /// Seltener: Das Totfeld schweigt, ohne Blitze und ohne Funkstille.
    | CalmField
    /// Unerklärt: eine violette Boje, die in keinem Verzeichnis steht.
    | ForeignSignal of position: Vec3

type OutlierEvent =
    | OutlierBegins of OutlierKind
    /// Erster Einflug ins schweigende Totfeld: lose Plasmakerne.
    | CalmVisited
    /// Die fremde Boje ist erreicht und verlischt.
    | ForeignFound of Vec3

/// Ausreißer in Gütsel. Gewürfelt wird bei jedem Schichtwechsel, aber mit der Schicht als Saat:
/// Neuladen würfelt nicht neu. Ein Ausreißer gilt bis zum nächsten Schichtwechsel.
[<RequireQualifiedAccess>]
module Outliers =

    [<Literal>]
    let Sector = 0

    /// Anteil der Schichten mit Ausreißer.
    [<Literal>]
    let Chance = 0.25

    [<Literal>]
    let FoundRange = 70.0

    [<Literal>]
    let ForeignReward = 150

    [<Literal>]
    let CalmCores = 3

    /// Merker: Schicht + 1, in der die fremde Boje gefunden wurde.
    [<Literal>]
    let ForeignMark = "fremdes-signal"

    let private hash (n: float) = let x = sin (n * 127.1) * 43758.5453 in x - floor x

    let private landmarks =
        lazy (SectorSights.forSector Sector |> Array.filter (fun s -> s.Radius >= 90.0 && not (s.Name.StartsWith "Tonnenstrich")))

    let private shortName (name: string) =
        match name.IndexOf " · " with
        | -1 -> name
        | i -> name.Substring(0, i)

    /// Ort der fremden Boje in Schicht `cycle`: zwischen den Orten, nie im Totfeld oder in einem Nest.
    let foreignPosition (cycle: int) =
        let port = (Universe.sectorByIndex Sector).Outpost.Position
        let candidate k =
            let n = float cycle * 3.7 + float k * 11.3
            let azimuth = hash (n + 0.1) * 2.0 * System.Math.PI
            let elevation = (hash (n + 0.2) - 0.5) * 0.8
            let distance = 1600.0 + 2200.0 * hash (n + 0.3)
            port + Vec3(cos azimuth * cos elevation, sin elevation, sin azimuth * cos elevation) * distance
        let free (p: Vec3) =
            landmarks.Value |> Array.forall (fun s -> Vec3.distance p s.Position > s.Radius + 250.0)
            && Vec3.distance p DeadField.centre > 1200.0
            && (SectorFields.planFor Sector).Nests |> Array.forall (fun n -> Vec3.distance p n.Center > 450.0)
        seq { 0 .. 11 } |> Seq.map candidate |> Seq.tryFind free |> Option.defaultWith (fun () -> candidate 0)

    /// Ausreißer der Schicht `cycle`, falls die Schicht einen hat.
    let roll (sector: int) (cycle: int) =
        if sector <> Sector || hash (float cycle * 0.731 + 5.3) >= Chance then None
        else
            match int (hash (float cycle * 1.37 + 2.9) * 3.0) with
            | 0 ->
                let nests = (SectorFields.planFor sector).Nests
                Some (MotherLode (int (hash (float cycle * 2.11 + 0.7) * float nests.Length) % nests.Length))
            | 1 -> Some CalmField
            | _ -> Some (ForeignSignal (foreignPosition cycle))

    /// Nächstgelegene Landmarke: so ungefähr beschreibt der Funk einen Ort, ohne ihn zu markieren.
    let near (p: Vec3) =
        landmarks.Value |> Array.minBy (fun s -> Vec3.distance p s.Position)

    /// Funkspruch zum Beginn eines Ausreißers.
    let beginCall (kind: OutlierKind) =
        match kind with
        | MotherLode nest ->
            let name = (SectorFields.planFor Sector).Nests.[nest].Name
            "SCHÜRFER HALDENKAMM",
            sprintf "Im Nest %s ist alles Bernstein. Alles. Fragt mich nicht, warum, so was haben wir noch nie angebohrt. Bis zum Schichtwechsel ist es deins." name
        | CalmField ->
            "VERMESSER LOT UND LAGE",
            "Der Stumme Hund schweigt. Kein Wetterleuchten, kein Rauschen. Wer da rein will, hat bis zum Schichtwechsel Ruhe."
        | ForeignSignal p ->
            let mark = near p
            let side = if p.Y > mark.Position.Y then "oberhalb" else "unterhalb"
            "DISPO KESTREL",
            sprintf "Wir peilen ein Signal, das in keinem Verzeichnis steht. Violett, Doppelblitz, irgendwo %s, in der Gegend von %s. Wir schicken keinen hin." side (shortName mark.Name)

    // --- Zustand ----------------------------------------------------------------------

    let mutable private lastCycle : int option = None
    let mutable private active : OutlierKind option = None
    let mutable private calmVisited = false

    /// Laufender Ausreißer, falls einer gilt.
    let current () = active

    let private clear () =
        active <- None
        calmVisited <- false
        DeadField.Calm <- false
        ShiftClock.Foreign <- None

    let reset () =
        lastCycle <- None
        clear ()

    /// Ein Frame; ändert bei Schichtwechsel mit Mutterader das Feld.
    let update (sector: int) (field: AsteroidField) (player: Vec3) (time: float) =
        if sector <> Sector then
            reset ()
            []
        else
            let events = ResizeArray<OutlierEvent>()
            let cycle = ShiftClock.cycleIndex time
            match lastCycle with
            | None -> lastCycle <- Some cycle
            | Some last when last <> cycle ->
                lastCycle <- Some cycle
                clear ()
                match roll sector cycle with
                | Some (MotherLode nest as kind) ->
                    if NestRules.enrich sector field nest > 0 then
                        active <- Some kind
                        events.Add(OutlierBegins kind)
                | Some CalmField ->
                    active <- Some CalmField
                    DeadField.Calm <- true
                    events.Add(OutlierBegins CalmField)
                | Some (ForeignSignal p as kind) when Discovery.mark ForeignMark <> cycle + 1 ->
                    active <- Some kind
                    ShiftClock.Foreign <- Some p
                    events.Add(OutlierBegins kind)
                | _ -> ()
            | Some _ -> ()
            if DeadField.Calm && not calmVisited && Vec3.distance player DeadField.centre < DeadField.SilenceRadius then
                calmVisited <- true
                events.Add CalmVisited
            match ShiftClock.Foreign with
            | Some p when Vec3.distance player p < FoundRange ->
                ShiftClock.Foreign <- None
                Discovery.setMark ForeignMark (cycle + 1)
                events.Add(ForeignFound p)
            | _ -> ()
            List.ofSeq events
