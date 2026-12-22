namespace SpaceEngine

open System

/// Station auf der Bahn der Herde.
type HerdStationKind =
    /// Die Herde streift ein Erznest und schleppt Eis mit Erz hinein.
    | NestPassage of nest: int
    /// Höchster Punkt der Bahn: Hier kalbt die Herde.
    | Apex

type HerdStation = { Name: string; Angle: float; Kind: HerdStationKind }

type HerdEvent =
    /// Eisschleppe: so viele Erzbrocken kamen ins Nest.
    | HerdPassedNest of nest: int * added: int
    /// Am Scheitel ist eine Scholle abgebrochen; Ort der großen Scholle.
    | HerdCalved of Vec3

/// Der Umlauf der Herde als Takt (WELT_REGELN R16): Ihre Bahn hat Stationen, und wer den
/// Fahrplan kennt, ist zur rechten Zeit dort (R5). Etwa 13 Minuten dauert ein Umlauf.
[<RequireQualifiedAccess>]
module HerdCycle =

    [<Literal>]
    let Sector = 0

    /// Nester, an denen die Bahn näher als so weit vorbeiführt, bekommen eine Eisschleppe.
    [<Literal>]
    let PassageRange = 1300.0

    /// Höchstens so viel Erz schleppt die Herde in ein Nest.
    [<Literal>]
    let PassageOre = 8

    [<Literal>]
    let CalfSize = 22.0

    let private tau = 2.0 * Math.PI

    let private wrap (a: float) = ((a % tau) + tau) % tau

    let private scan (o: DriftOrbit) (score: Vec3 -> float) =
        let mutable best = 0.0
        let mutable bestScore = Double.MaxValue
        let mutable a = 0.0
        while a < tau do
            let s = score (DriftStream.point o a)
            if s < bestScore then
                best <- a
                bestScore <- s
            a <- a + 0.002
        best, bestScore

    /// Stationen auf der Bahn, nach Bahnwinkel geordnet.
    let stations (sector: int) =
        match (if sector = Sector then DriftStream.orbit sector else None) with
        | None -> [||]
        | Some o ->
            let nests = (SectorFields.planFor sector).Nests
            let passages =
                nests |> Array.mapi (fun i n ->
                    let angle, distance = scan o (fun p -> Vec3.distance p n.Center)
                    if distance < PassageRange then Some { Name = n.Name; Angle = angle; Kind = NestPassage i } else None)
                |> Array.choose id
            let apex, _ = scan o (fun p -> -p.Y)
            Array.append passages [| { Name = "Scheitel"; Angle = apex; Kind = Apex } |]
            |> Array.sortBy (fun s -> s.Angle)

    let private cached = lazy (stations Sector)

    /// Hat die Herde zwischen den Winkeln `a0` und `a1` (vorwärts) die Station überquert?
    let crossed (a0: float) (a1: float) (station: float) =
        let step = wrap (a1 - a0)
        let toStation = wrap (station - a0)
        step > 0.0 && step < 0.5 && toStation > 0.0 && toStation <= step

    /// Flugzeit der Herde vom Winkel `a0` vorwärts bis `a1`, in Sekunden.
    let travel (o: DriftOrbit) (a0: float) (a1: float) =
        let span = wrap (a1 - a0)
        let steps = max 1 (int (span / 0.01))
        let h = span / float steps
        let mutable length = 0.0
        for k in 0 .. steps - 1 do
            length <- length + Vec3.distance (DriftStream.point o (a0 + h * float k)) (DriftStream.point o (a0 + h * float (k + 1)))
        length / o.Speed

    /// Dauer eines ganzen Umlaufs in Sekunden.
    let period (o: DriftOrbit) = travel o 0.0 (tau - 1e-9)

    /// Nächste Station ab Winkel `angle` und die Sekunden bis dorthin.
    let next (sector: int) (angle: float) =
        match (if sector = Sector then DriftStream.orbit sector else None) with
        | None -> None
        | Some o ->
            let list = cached.Value
            if list.Length = 0 then None
            else
                let s = list |> Array.minBy (fun s -> let d = wrap (s.Angle - angle) in if d < 1e-6 then tau else d)
                Some (s, travel o angle s.Angle)

    /// Kalben: eine große Scholle mit Reicherz und zwei kleine, außerhalb des Stroms, vom Bahnzentrum weg.
    let calve (sector: int) (field: AsteroidField) (rng: Rng) (o: DriftOrbit) (centre: Vec3) =
        let outward = Vec3.normalize (centre - o.Center)
        let at = centre + outward * (o.Tube * 1.3 + 140.0)
        let big = SectorFields.iceRock field rng sector at CalfSize 0.0
        if big >= 0 then NestRules.seedOre field big 2uy
        for k in 0 .. 1 do
            let d = rng.UnitVector()
            let small = SectorFields.iceRock field rng sector (at + d * (CalfSize + 30.0 + 15.0 * float k)) 8.0 0.0
            if small >= 0 then NestRules.seedOre field small 1uy
        at

    /// Eisschleppe: Die Herde füllt das Nest auf, auch wenn der Spieler dort ist.
    let pass (sector: int) (field: AsteroidField) (rng: Rng) (nest: int) =
        let n = (NestRules.nests sector).[nest]
        let ore = (NestRules.census sector field).[nest]
        let missing = NestRules.target n - ore
        if missing > 0 then NestRules.renew sector field rng nest (min PassageOre missing) else 0

    // --- Zustand ----------------------------------------------------------------------

    let mutable private last : float option = None

    let reset () = last <- None

    /// Ein Frame: `centre` ist der Schwerpunkt der Herde (keiner, wenn sie zerschossen ist).
    let update (sector: int) (field: AsteroidField) (rng: Rng) (centre: Vec3 option) =
        match (if sector = Sector then DriftStream.orbit sector else None), centre with
        | Some o, Some c ->
            let angle = DriftStream.angleOf o c
            let events =
                match last with
                | Some a0 ->
                    [ for s in cached.Value do
                          if crossed a0 angle s.Angle then
                              match s.Kind with
                              | NestPassage nest -> yield HerdPassedNest(nest, pass sector field rng nest)
                              | Apex -> yield HerdCalved(calve sector field rng o c) ]
                | None -> []
            last <- Some angle
            events
        | _ ->
            last <- None
            []
