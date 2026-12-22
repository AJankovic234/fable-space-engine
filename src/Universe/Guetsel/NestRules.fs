namespace SpaceEngine

open System

type NestEvent =
    /// Einflug ins Nest: Nummer und Ergiebigkeit (0 bis 1).
    | NestEntered of nest: int * yieldShare: float
    /// Neue Schicht: Erz, das die Schürfer je Nest nachgelegt haben (Nester des Sektors in Reihenfolge).
    | NestsRenewed of added: int[]
    /// Neue Schicht: In diesem Nest liegt eine reiche Ader frei.
    | RichVein of nest: int * position: Vec3

/// Regeln der Erznester (WELT_REGELN §2 Arbeitsort, R11, R16). Ein Nest wird beim Abbau leer,
/// und das sieht man am Schürflager: Der Erzhaufen glüht nach der Ergiebigkeit. Zu jeder neuen
/// Schicht legen die Schürfer Erz nach, aber nur dort, wo gerade keiner schießt. Und in jeder
/// Schicht liegt in einem Nest eine reiche Ader frei; Funk und Bernsteinblinker zeigen, wo.
[<RequireQualifiedAccess>]
module NestRules =

    [<Literal>]
    let Sector = 0

    /// Reichweite eines Nests als Vielfaches seiner Streuung (wie bei den Schürfern).
    [<Literal>]
    let Reach = 2.2

    /// Nachgelegt wird nur, wenn das Schiff weiter als so weit vom Nest weg ist.
    [<Literal>]
    let WorkDistance = 1200.0

    /// Je Schicht kommt die Hälfte des fehlenden Erzes zurück, höchstens so viel.
    [<Literal>]
    let RenewMax = 6

    /// Die reiche Ader sitzt in einem Fels ab diesem Radius.
    [<Literal>]
    let RichRadius = 7.0

    [<Literal>]
    let ScanEvery = 1.0

    let nests (sector: int) = (SectorFields.planFor sector).Nests

    /// Erzbrocken, die ein volles Nest trägt.
    let target (nest: OreNest) = max 1 (int (round (float nest.Count * nest.OreChance)))

    let private position (field: AsteroidField) i =
        let o = i * AsteroidField.Stride
        Vec3(float field.Data.[o], float field.Data.[o + 1], float field.Data.[o + 2])

    let private radius (field: AsteroidField) i = float field.Data.[i * AsteroidField.Stride + 6]

    let inside (nest: OreNest) (p: Vec3) = Vec3.distance p nest.Center < nest.Spread * Reach

    /// Nest, in dem der Punkt liegt.
    let nestAt (sector: int) (p: Vec3) =
        if sector <> Sector && sector <> EchoLayout.sector then None
        else nests sector |> Array.tryFindIndex (fun n -> inside n p)

    /// Felsen eines Nests (Indizes ins Feld).
    let rocks (field: AsteroidField) (nest: OreNest) =
        [| for i in 0 .. field.Count - 1 do
               if inside nest (position field i) then yield i |]

    /// Erzbrocken je Nest.
    let census (sector: int) (field: AsteroidField) =
        nests sector |> Array.map (fun n -> rocks field n |> Array.filter (fun i -> field.Ore.[i] > 0uy) |> Array.length)

    /// Ergiebigkeit: Anteil des Erzes, das ein volles Nest trägt.
    let yieldOf (nest: OreNest) (ore: int) = min 1.0 (float ore / float (target nest))

    /// Ein Fels bekommt Erz und die zugehörige Kruste.
    let seedOre (field: AsteroidField) i (kind: byte) =
        field.Ore.[i] <- kind
        let r = radius field i
        let o = i * AsteroidField.Stride
        let hp = r * Combat.AsteroidHpPerRadius + Combat.oreCrust r
        if float field.Data.[o + 15] < hp then field.Data.[o + 15] <- float32 hp

    /// Ausreißer »Mutterader«: Alles Erz im Nest wird Bernstein. Liefert die Zahl der Brocken.
    let enrich (sector: int) (field: AsteroidField) (index: int) =
        let nest = (nests sector).[index]
        let ore = rocks field nest |> Array.filter (fun i -> field.Ore.[i] > 0uy)
        for i in ore do seedOre field i 2uy
        ore.Length

    let private hash (n: float) = let x = sin (n * 127.1) * 43758.5453 in x - floor x

    /// Legt im Nest `count` Erzbrocken nach: zuerst in leere Felsen, dann in frisch gesprengte.
    /// Liefert die Zahl der nachgelegten Brocken.
    let renew (sector: int) (field: AsteroidField) (rng: Rng) (index: int) (count: int) =
        let nest = (nests sector).[index]
        let empty = rocks field nest |> Array.filter (fun i -> field.Ore.[i] = 0uy && radius field i >= 2.5 && radius field i <= 20.0)
        let mutable added = 0
        for i in empty |> Array.truncate count do
            seedOre field i (if rng.NextFloat() < 0.2 then 2uy else 1uy)
            added <- added + 1
        let mutable tries = 0
        while added < count && tries < count * 3 do
            tries <- tries + 1
            let i = SectorFields.nestRock field rng sector index 0.0
            if i >= 0 then
                seedOre field i (if rng.NextFloat() < 0.2 then 2uy else 1uy)
                added <- added + 1
        added

    /// Reiche Ader der Schicht `cycle`: Nest und Fels sind durch die Schicht bestimmt. Liefert das
    /// Nest und den Ort des Felsens, falls einer groß genug ist.
    let richVein (sector: int) (field: AsteroidField) (cycle: int) =
        let list = nests sector
        if list.Length = 0 then None
        else
            let index = int (hash (float cycle + 0.5) * float list.Length) % list.Length
            let candidates = rocks field list.[index] |> Array.filter (fun i -> radius field i >= RichRadius)
            if candidates.Length = 0 then None
            else
                let i = candidates.[int (hash (float cycle * 1.7 + 3.1) * float candidates.Length) % candidates.Length]
                seedOre field i 2uy
                Some (index, position field i)

    /// Funkspruch zur reichen Ader.
    let veinCall (nest: OreNest) (cycle: int) =
        let lines =
            [| "SCHÜRFER KESTREL-ADER", sprintf "Neue Schicht. Am %s haben wir Bernstein angebohrt, aber die Kruste ist zäh. Wer zuerst kommt, hat's. Am Schürflager blinkt's." nest.Name
               "SCHÜRFER HALDENKAMM", sprintf "Schichtwechsel. Im %s glänzt eine reiche Ader. Unsere Bohrer sind zu stumpf, nimm du sie. Folg dem Bernsteinblinker." nest.Name
               "DISPO KESTREL", sprintf "Durchsage an alle Schürfer: Reiche Ader im Nest %s freigelegt. Das Schürflager blinkt bernstein." nest.Name |]
        lines.[int (hash (float cycle * 2.3) * float lines.Length) % lines.Length]

    // --- Zustand ----------------------------------------------------------------------

    let mutable private lastSector = -1
    let mutable private lastCycle : int option = None
    let mutable private current : int option = None
    let mutable private scan = 0.0
    let mutable private richAt : Vec3 option = None

    /// Liegt an diesem Ort noch ein Fels mit Erz?
    let private oreAt (field: AsteroidField) (p: Vec3) =
        let mutable found = false
        let mutable i = 0
        while not found && i < field.Count do
            if field.Ore.[i] > 0uy && Vec3.distance (position field i) p < 1.0 then found <- true
            i <- i + 1
        found

    let reset () =
        richAt <- None
        lastCycle <- None
        current <- None
        scan <- 0.0
        ShiftClock.RichNest <- -1
        ShiftClock.NestYield <- Array.create 4 1.0

    /// Ergiebigkeit aller Nester neu messen (für die Lichter am Schürflager).
    let measure (sector: int) (field: AsteroidField) =
        let list = nests sector
        let ore = census sector field
        ShiftClock.NestYield <- Array.init (max 4 list.Length) (fun i -> if i < list.Length then yieldOf list.[i] ore.[i] else 1.0)
        ore

    /// Ein Frame im Sektor `sector`; ändert bei Schichtwechsel das Feld (Erz nachlegen, reiche Ader).
    let update (sector: int) (field: AsteroidField) (rng: Rng) (player: Vec3) (time: float) (dt: float) =
        if sector <> lastSector then
            reset ()
            lastSector <- sector
        if sector <> Sector && sector <> EchoLayout.sector then
            current <- None
            lastCycle <- None
            richAt <- None
            ShiftClock.RichNest <- -1
            []
        else
            let events = ResizeArray<NestEvent>()
            let list = nests sector
            let cycle = if sector = EchoLayout.sector then EchoCycle.cycle time else ShiftClock.cycleIndex time
            match lastCycle with
            | None -> lastCycle <- Some cycle
            | Some last when last <> cycle ->
                lastCycle <- Some cycle
                let ore = census sector field
                let added =
                    list |> Array.mapi (fun i n ->
                        let missing = target n - ore.[i]
                        if missing > 0 && Vec3.distance player n.Center > WorkDistance then
                            renew sector field rng i (min RenewMax ((missing + 1) / 2))
                        else 0)
                if Array.sum added > 0 then events.Add(NestsRenewed added)
                match richVein sector field cycle with
                | Some (i, p) ->
                    ShiftClock.RichNest <- i
                    richAt <- Some p
                    events.Add(RichVein(i, p))
                | None ->
                    ShiftClock.RichNest <- -1
                    richAt <- None
                scan <- 0.0
            | Some _ -> ()
            scan <- scan - dt
            let ore =
                if scan <= 0.0 then
                    scan <- ScanEvery
                    // Ist die reiche Ader gehoben, geht der Blinker aus.
                    match richAt with
                    | Some p when not (oreAt field p) ->
                        richAt <- None
                        ShiftClock.RichNest <- -1
                    | _ -> ()
                    Some (measure sector field)
                else None
            let now = nestAt sector player
            if now <> current then
                match now with
                | Some i ->
                    let counts = match ore with Some o -> o | None -> census sector field
                    events.Add(NestEntered(i, yieldOf list.[i] counts.[i]))
                | None -> ()
                current <- now
            List.ofSeq events
