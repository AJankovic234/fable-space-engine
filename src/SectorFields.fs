namespace SpaceEngine

open System

// =====================================================================================
//  SectorFields.fs  -  Eigene Asteroidenlandschaft je Sektor (Handelsflug)
//
//  Früher lag in jedem Sektor derselbe flache Ring um den Ursprung, Erz zufällig
//  verteilt bis an die Station. Jetzt hat jeder Sektor eine eigene Form (Gürtel,
//  Schlackestrom, Treibnester, freigeräumter Raum, Felswall, Eisnester, Trümmerstrom,
//  Nebelbrocken) und eigene Gesteinsfarben. Erz sitzt fast nur noch in benannten
//  Nestern weit draußen (≥ 450 m von der Station) und unter einer Kruste, die man
//  erst aufbrechen muss: Rohstoffe kosten Flugzeit und Feuer.
// =====================================================================================

type FieldShape =
    | Belt
    | SlagStream
    | Pockets
    | Swept
    | Rampart
    | IceNests
    | DebrisStream
    | Boulders

type OreNest =
    { Name: string
      Center: Vec3
      Spread: float
      Count: int
      OreChance: float }

type FieldPlan =
    { Shape: FieldShape
      /// Kurzbeschreibung für die Ankunftsmeldung.
      Label: string
      /// Gesteinsfarbe (wird mit einer zufälligen Helligkeit multipliziert) und Helligkeitsbereich.
      Tint: Vec3
      ShadeMin: float
      ShadeMax: float
      Nests: OreNest[]
      /// Weitere Einsatzorte abseits von Station und Toren (für die Sektorlage).
      Hotspots: Vec3[]
      /// Eigene Ortsnamen der Einsatzorte; fehlt einer, gilt der Name der Feldform.
      HotspotNames: string[] }

/// Ein Wanderfeld treibt als geschlossener Pulk auf einer festen Bahn durch den Sektor.
/// Die Bahn ist ein Strömungsschlauch: jeder Fels darin wird mit Bahntempo mitgenommen und
/// sanft zur Mitte gezogen. Es gibt keine Liste der Felsen: Bruchstücke treiben mit, und ein
/// geladener Spielstand setzt die Drift aus den gespeicherten Positionen fort.
type DriftOrbit =
    { Name: string
      Center: Vec3
      /// Halbachsen der Bahnellipse (senkrecht zueinander).
      A: Vec3
      B: Vec3
      /// Radius des Schlauchs und Bahntempo in m/s.
      Tube: float
      Speed: float }

[<RequireQualifiedAccess>]
module DriftStream =
    // Gütsel: steil geneigte Schleife um das Depot. Sie hält rund 800 m Abstand zu Toren,
    // Nestern, Bauwerken, Wracks und Findlingen und gut 500 m zu allen Verkehrsbahnen.
    let private herd =
        { Name = "Wanderfeld »Die Herde«"
          Center = Vec3(394.0, -260.0, -663.0)
          A = Vec3(-1356.0, 1502.0, 692.0)
          B = Vec3(471.0, 1094.0, -1453.0)
          Tube = 230.0
          Speed = 16.0 }

    let orbit (sector: int) = if sector = 0 then Some herd else None

    let point (o: DriftOrbit) (angle: float) = o.Center + o.A * cos angle + o.B * sin angle
    let tangent (o: DriftOrbit) (angle: float) = Vec3.normalize (o.B * cos angle - o.A * sin angle)

    /// Bahnwinkel des Bahnpunkts, zu dem `p` gehört.
    let angleOf (o: DriftOrbit) (p: Vec3) =
        let d = p - o.Center
        atan2 (Vec3.dot d o.B / Vec3.dot o.B o.B) (Vec3.dot d o.A / Vec3.dot o.A o.A)

    /// Abstand zur Bahnmitte; alles innerhalb von `reach` gehört zum Strom.
    let private reach (o: DriftOrbit) = o.Tube * 1.3

    /// Vor jedem Physikschritt: Felsen im Schlauch auf Bahntempo bringen. Der Physikschritt
    /// bremst jede Drift ab, deshalb wird das Tempo laufend nachgeführt.
    let steer (o: DriftOrbit) (field: AsteroidField) (dt: float) =
        let d = field.Data
        let blend = 1.0 - exp (-6.0 * dt)
        for i in 0 .. field.Count - 1 do
            let k = i * AsteroidField.Stride
            let p = Vec3(float d.[k], float d.[k + 1], float d.[k + 2])
            let angle = angleOf o p
            let off = p - point o angle
            let distance = Vec3.length off
            if distance < reach o then
                // Wer an den Rand gerät, wird zur Mitte gezogen, damit die Kurve den Pulk nicht streut.
                let pull = max 0.0 (distance - o.Tube * 0.7) * 0.08
                let target = tangent o angle * o.Speed - (if distance > 1e-3 then off * (pull / distance) else Vec3.zero)
                d.[k + 3] <- float32 (float d.[k + 3] + (target.X - float d.[k + 3]) * blend)
                d.[k + 4] <- float32 (float d.[k + 4] + (target.Y - float d.[k + 4]) * blend)
                d.[k + 5] <- float32 (float d.[k + 5] + (target.Z - float d.[k + 5]) * blend)

    /// Schwerpunkt des Pulks für Peilung und Leitfeuer; keiner, wenn er zerschossen ist.
    let centroid (o: DriftOrbit) (field: AsteroidField) =
        let d = field.Data
        let mutable sum = Vec3.zero
        let mutable count = 0
        for i in 0 .. field.Count - 1 do
            let k = i * AsteroidField.Stride
            let p = Vec3(float d.[k], float d.[k + 1], float d.[k + 2])
            if Vec3.length (p - point o (angleOf o p)) < reach o then
                sum <- sum + p
                count <- count + 1
        if count >= 3 then Some (sum * (1.0 / float count)) else None

[<RequireQualifiedAccess>]
module SectorFields =
    let private v x y z = Vec3(x, y, z)

    /// Mindestabstand von Erznestern und Einsatzorten zur Station.
    [<Literal>]
    let NestStationClearance = 450.0

    /// Ausserhalb der Nester ist Erz selten.
    [<Literal>]
    let StrayOreChance = 0.02

    /// Felsfreier Raum um Station und Tore (Anflug und Sprungankunft).
    let stationClearance = 170.0
    let gateClearance = 190.0

    /// Der Riesenbrocken im Außenring von Gütsel (Mittelpunkt und Radius).
    let dickeBerta = Vec3(-4040.0, -476.0, 2080.0)
    [<Literal>]
    let BertaRadius = 200.0

    let private nest name center spread count ore =
        { Name = name; Center = center; Spread = spread; Count = count; OreChance = ore }

    let private plan shape label tint lo hi nests hotspots =
        { Shape = shape; Label = label; Tint = tint; ShadeMin = lo; ShadeMax = hi; Nests = nests; Hotspots = hotspots
          HotspotNames = [||] }

    let private named names (p: FieldPlan) = { p with HotspotNames = names }

    let private plans =
        Universe.sectors |> Array.map (fun sector ->
            match sector.Id with
            | "outer-belt" ->
                // Gütsel ist auf Kilometer ausgebaut: der Gürtel liegt schräg im Raum, und in
                // jeder Richtung vom Depot aus liegt ein Ort (oben, unten, voraus, achtern, beide Seiten).
                plan Belt "Erzgürtel · schräg durch den Sektor, Erz an der Kestrel-Ader, am Haldenkamm und oben im Firstenstock · zwei bis drei Kilometer vom Depot" (v 1.0 0.93 0.84) 0.36 0.62
                    [| nest "Kestrel-Ader" (v -2040.0 724.0 380.0) 95.0 38 0.5
                       nest "Haldenkamm" (v 1960.0 -876.0 1380.0) 90.0 34 0.5
                       nest "Firstenstock" (v 560.0 2424.0 -1020.0) 85.0 30 0.5
                       // Das reichste Nest liegt am weitesten draußen, an der Flanke des Riesenbrockens.
                       nest "Bertas Schürze" (v -4190.0 -146.0 2280.0) 70.0 22 0.7 |]
                    [| v -640.0 1924.0 580.0; v 2860.0 -126.0 80.0; v -40.0 -2276.0 -920.0
                       v -240.0 324.0 2380.0; v 460.0 -276.0 -3520.0
                       // Außenring, fünf bis sechs Kilometer vom Depot.
                       v -3700.0 -380.0 1960.0; v 1460.0 -1476.0 -5720.0; v 4060.0 3624.0 1280.0
                       v 4460.0 -2576.0 -2720.0; v -740.0 -3176.0 3280.0 |]
                |> named [| "Bohrturm Alte Hoffnung"; "Bohrturm Neues Glück"; "Sohle Dreizehn"
                            "Mastenreihe Letzte Schicht"; "Gerippe Kumpel Anton"
                            "Brocken Dicke Berta"; "Schiffsfriedhof Stille Schicht"; "Kometenkern Grubenlampe"
                            "Förderturm Zeche Null"; "Totfeld Stummer Hund" |]
            | "slag-refinery" ->
                plan SlagStream "Schlackestrom · Erz an der Schlackenzunge und der Kühlhalde, Schlackezüge kippen frische Glut ab" (v 1.0 0.70 0.56) 0.26 0.46
                    [| nest "Schlackenzunge" (v -800.0 -40.0 260.0) 75.0 36 0.45
                       nest "Kühlhalde" (v 420.0 -20.0 -180.0) 60.0 26 0.4 |]
                    [| v -520.0 0.0 -900.0; v 150.0 -30.0 80.0 |]
                |> named [| "Abstichfeld"; "Schlackebohrer Glück auf" |]
            | "frontier-drift" ->
                plan Pockets "Freihafen · Erz im Stimmennest und im Schürfergrab, dazwischen freier Raum für Schmuggler" (v 0.98 0.88 0.76) 0.34 0.58
                    [| nest "Stimmennest" (v -560.0 20.0 -480.0) 70.0 32 0.5
                       nest "Schürfergrab" (v 120.0 -60.0 120.0) 65.0 30 0.5 |]
                    [| v -300.0 40.0 -140.0; v 620.0 10.0 -200.0; v -700.0 -30.0 160.0; v 760.0 -40.0 -720.0; v 750.0 -40.0 150.0 |]
                |> named [| "Notbojenring"; "Bohrdeck Eselsbrücke"; "Schmugglerwinkel"; "Echoloch"; "Kipperkai" |]
            | "kepler-yard" ->
                plan Swept "Werftraum · größte Werft im Gürtel, Schleppverbände ziehen Rumpfteile zu den Hellingen" (v 0.92 0.93 0.96) 0.38 0.6
                    [||]
                    [| v -650.0 30.0 -650.0; v 0.0 -40.0 60.0 |]
                |> named [| "Kielblock 0412"; "Rumpf Jahrnull" |]
            | "aether-relay" ->
                plan Swept "Horchraum · freie Peilung vom Antennenwald bis zum Pulsar, im Bermudadreieck verschwinden Kennungen" (v 0.9 0.92 1.0) 0.4 0.62
                    [||]
                    [| v 100.0 -30.0 -100.0; v -750.0 40.0 -500.0 |]
                |> named [| "Antennenwald"; "Bermudadreieck" |]
            | "morgenlicht-bastion" ->
                plan Rampart "Felswall · offene Mitte unter den Kanonen des Herrn Vance, Erz nur in der Wallader" (v 0.86 0.87 0.94) 0.3 0.5
                    [| nest "Wallader" (v -760.0 0.0 -560.0) 70.0 32 0.5 |]
                    [| v -150.0 -60.0 0.0; v 500.0 -30.0 -1000.0 |]
                |> named [| "Plattform Herrgottsfrühe"; "Plattform Herrschaftszeiten" |]
            | "kaltstrom" ->
                plan IceNests "Eisnester · das reichste Erz, weit verstreut und tiefgekühlt, Eisernter pendeln zur Destille" (v 0.82 0.92 1.0) 0.58 0.86
                    [| nest "Reifnest" (v -520.0 0.0 -420.0) 80.0 40 0.6
                       nest "Glasbruch" (v -150.0 -40.0 120.0) 75.0 38 0.6
                       nest "Raureif-Grat" (v 620.0 -60.0 -1000.0) 75.0 36 0.55 |]
                    [| v 420.0 30.0 120.0 |]
                |> named [| "Kometenschweif" |]
            | "wracksaum" ->
                plan DebrisStream "Trümmerstrom · wenig Erz im Konvoierz, viel Deckung, Bergungsschlepper zerlegen die Lange Leine" (v 1.0 0.78 0.6) 0.28 0.48
                    [| nest "Konvoierz" (v -620.0 -30.0 -850.0) 60.0 24 0.4 |]
                    [| v -300.0 -20.0 80.0; v 300.0 40.0 -600.0 |]
                |> named [| "Bug der Langen Leine"; "Bergungsbohrer Export" |]
            | _ ->
                plan Boulders "Nebelbrocken · wenige Riesen, Erz im Zollschatten, auf keiner AETHER-Karte verzeichnet" (v 0.86 0.82 0.96) 0.3 0.48
                    [| nest "Zollschatten" (v 350.0 -80.0 -950.0) 70.0 28 0.5 |]
                    [| v -600.0 -20.0 -700.0; v 150.0 -40.0 150.0 |]
                |> named [| "Sparrenburger Reihe"; "Teuto-Reihe" |])

    let planFor (index: int) = plans.[max 0 (min (plans.Length - 1) index)]

    /// Einsatzorte für die Sektorlage: Erznester zuerst, dann die übrigen Orte.
    let hotspots (index: int) =
        let p = planFor index
        Array.append (p.Nests |> Array.map (fun n -> n.Center)) p.Hotspots

    // ---------------------------------------------------------------------------------
    //  Erzeugung

    let private smallRadius (rng: Rng) = 2.0 + 11.0 * Math.Pow(rng.NextFloat(), 2.0)

    let private mixedRadius (rng: Rng) =
        if rng.NextFloat() < 0.03 then rng.Range(45.0, 80.0) else 2.0 + 26.0 * Math.Pow(rng.NextFloat(), 2.5)

    let private clear (sector: SectorDef) (p: Vec3) radius =
        Vec3.distance p sector.Outpost.Position > stationClearance + radius
        && sector.Gates |> Array.forall (fun g -> Vec3.distance p g.Position > gateClearance + radius)

    /// Legt einen Fels an; `oreChance` entscheidet über Erz, `rich` über Reicherz.
    let private rock (field: AsteroidField) (rng: Rng) (sector: SectorDef) (p: FieldPlan) (position: Vec3) radius oreChance =
        if field.Count < field.Capacity && clear sector position radius then
            let axis = rng.UnitVector()
            let shade = rng.Range(p.ShadeMin, p.ShadeMax)
            let variant = int (rng.NextFloat() * float AsteroidField.Variants) % AsteroidField.Variants
            let added =
                AsteroidField.add field position.X position.Y position.Z 0.0 0.0 0.0 radius axis.X axis.Y axis.Z
                    (rng.Range(0.05, 0.5) * 6.0 / (4.0 + radius)) (rng.Range(0.0, 2.0 * Math.PI))
                    (shade * p.Tint.X) (shade * p.Tint.Y) (shade * p.Tint.Z) variant
            if added && rng.NextFloat() < oreChance then
                let i = field.Count - 1
                field.Ore.[i] <- if rng.NextFloat() < sector.OreRichness then 2uy else 1uy
                let o = i * AsteroidField.Stride
                field.Data.[o + 15] <- float32 (radius * Combat.AsteroidHpPerRadius + Combat.oreCrust radius)

    /// Gaußähnliche Streuung um einen Punkt, flach gedrückt wie ein Feld im Raum.
    let private around (rng: Rng) (center: Vec3) spread =
        let r = spread * (rng.NextFloat() + rng.NextFloat() + rng.NextFloat()) / 1.5
        let d = rng.UnitVector()
        center + Vec3(d.X * r, d.Y * r * 0.55, d.Z * r)

    let private ring (field: AsteroidField) (rng: Rng) (sector: SectorDef) (p: FieldPlan) (center: Vec3) inner outer thickness count =
        for _ in 1 .. count do
            let angle = rng.Range(0.0, 2.0 * Math.PI)
            let distance = rng.Range(inner, outer)
            let height = (rng.NextFloat() + rng.NextFloat() - 1.0) * thickness
            rock field rng sector p (center + Vec3(cos angle * distance, height, sin angle * distance)) (mixedRadius rng) StrayOreChance

    let private stream (field: AsteroidField) (rng: Rng) (sector: SectorDef) (p: FieldPlan) (a: Vec3) (b: Vec3) (width: float) count (radius: Rng -> float) =
        for _ in 1 .. count do
            let t = rng.NextFloat()
            let wobble = sin (t * 9.0) * width * 0.6
            let side = Vec3.normalize (Vec3.cross (b - a) Vec3.up)
            let point = Vec3.lerp a b t + side * wobble
            rock field rng sector p (around rng point width) (radius rng) StrayOreChance

    let private nests (field: AsteroidField) (rng: Rng) (sector: SectorDef) (p: FieldPlan) =
        for n in p.Nests do
            for _ in 1 .. n.Count do
                rock field rng sector p (around rng n.Center n.Spread) (2.5 + 15.0 * Math.Pow(rng.NextFloat(), 1.8)) n.OreChance

    /// Erzeugt die Landschaft des Sektors neu (nur beim Betreten oder Neustart).
    let generate (field: AsteroidField) (rng: Rng) (index: int) =
        let sector = Universe.sectorByIndex index
        let p = planFor index
        field.Count <- 0
        let ring = ring field rng sector p
        let stream = stream field rng sector p
        match p.Shape with
        | Belt ->
            // Drei Startbrocken zwischen Ankunft und Kestrel erklären das Aufbrechen.
            for i in 0 .. 2 do
                rock field rng sector p (v ((float i - 1.0) * 34.0) (float (i % 2) * 18.0 - 6.0) (-130.0 - float i * 45.0)) (9.0 + float i * 1.5) 1.0
            // Die Gürtelebene geht durch Depot, Kestrel-Ader und Haldenkamm und steht damit
            // rund zwanzig Grad schräg. Schollen aus einem Riesen und seinem Geröll liegen
            // als Landmarken auf dem Ring, dazwischen loses Gestein.
            let port = sector.Outpost.Position
            let a = Vec3.normalize (p.Nests.[0].Center - port)
            let normal = Vec3.normalize (Vec3.cross a (p.Nests.[1].Center - port))
            let b = Vec3.cross normal a
            let onBelt angle distance height = port + a * (cos angle * distance) + b * (sin angle * distance) + normal * height
            for k in 0 .. 15 do
                let angle = (float k + rng.Range(-0.3, 0.3)) * Math.PI / 8.0
                let center = onBelt angle (rng.Range(2250.0, 3150.0)) (rng.Range(-160.0, 160.0))
                rock field rng sector p center (rng.Range(48.0, 80.0)) 0.0
                for _ in 1 .. 15 do rock field rng sector p (around rng center 210.0) (mixedRadius rng) StrayOreChance
            for _ in 1 .. 40 do
                let point = onBelt (rng.Range(0.0, 2.0 * Math.PI)) (rng.Range(2000.0, 3400.0)) (rng.Range(-220.0, 220.0))
                rock field rng sector p point (mixedRadius rng) StrayOreChance
            // Findlinge abseits der Gürtelebene geben auf halbem Weg nach oben und unten Maß.
            for offset in [ v 900.0 -1300.0 500.0; v -1400.0 -1100.0 -900.0; v 1500.0 1500.0 900.0
                            v -700.0 1400.0 -1800.0; v 1000.0 400.0 2300.0 ] do
                let center = port + offset
                rock field rng sector p center (rng.Range(55.0, 80.0)) 0.0
                for _ in 1 .. 4 do rock field rng sector p (around rng center 150.0) (smallRadius rng) StrayOreChance
            // ---- Außenring: weit hinter Toren und Nestern liegt in jeder Richtung noch etwas.
            // Dicke Berta: ein Brocken von 400 m Durchmesser, den kein Bordlaser bricht, mit Geröllschleppe.
            let berta = dickeBerta
            if field.Count < field.Capacity && clear sector berta BertaRadius then
                rock field rng sector p berta BertaRadius 0.0
                field.Data.[(field.Count - 1) * AsteroidField.Stride + 15] <- 1.0e9f
            for _ in 1 .. 60 do
                let d = rng.UnitVector()
                let reach = BertaRadius + 60.0 + 620.0 * Math.Pow(rng.NextFloat(), 1.6)
                rock field rng sector p (berta + Vec3(d.X * reach, d.Y * reach * 0.6, d.Z * reach)) (mixedRadius rng) 0.0
            // Schiffsfriedhof: Trümmergestein zieht sich durch die Wrackteile.
            let yard = p.Hotspots.[6]
            stream (yard + v -520.0 90.0 -260.0) (yard + v 560.0 -120.0 300.0) 110.0 40 mixedRadius
            // Totfeld Stummer Hund: taubes Gestein, dicht genug zum Verstecken, kein Erz.
            let dead = p.Hotspots.[9]
            for _ in 1 .. 8 do rock field rng sector p (around rng dead 520.0) (rng.Range(50.0, 80.0)) 0.0
            let first = field.Count
            for _ in 1 .. 77 do rock field rng sector p (around rng dead 560.0) (mixedRadius rng) 0.0
            // Taubes, totes Gestein: dunkles Eisen und Geröllhaufen, kalt und fast schwarz.
            for i in first - 8 .. field.Count - 1 do
                if i >= 0 && Vec3.distance (Vec3(float field.Data.[i * AsteroidField.Stride], float field.Data.[i * AsteroidField.Stride + 1], float field.Data.[i * AsteroidField.Stride + 2])) dead < 1500.0 then
                    let k = i * AsteroidField.Stride
                    let iron = rng.NextFloat() < 0.7
                    // Variante 4: positive Achse = Eisen, negative = Geröllhaufen (AsteroidMeshes.variant).
                    let axis = if iron then abs field.Data.[k + 7] else -(abs field.Data.[k + 7])
                    field.Data.[k + 7] <- axis
                    field.Variant.[i] <- 4uy
                    let shade = if iron then rng.Range(0.12, 0.18) else rng.Range(0.1, 0.15)
                    field.Data.[k + 12] <- float32 (shade * (if iron then 0.86 else 0.72))
                    field.Data.[k + 13] <- float32 (shade * (if iron then 0.88 else 0.8))
                    field.Data.[k + 14] <- float32 (shade * 1.0)
            // Der Gürtel setzt sich draußen fort: nur große Brocken, die man aus der Mitte noch sieht.
            for _ in 1 .. 80 do
                let point = onBelt (rng.Range(0.0, 2.0 * Math.PI)) (rng.Range(4800.0, 6200.0)) (rng.Range(-350.0, 350.0))
                rock field rng sector p point (rng.Range(35.0, 80.0)) 0.0
            // Die Herde startet als dichter Pulk auf ihrer Bahn (DriftStream) und trägt etwas Erz.
            match DriftStream.orbit index with
            | Some o ->
                // Die Bahn kreuzt die Gürtelebene: ruhendes Gestein im Schlauch würde mitgerissen und räumt deshalb die Bahn.
                for i in field.Count - 1 .. -1 .. 0 do
                    let k = i * AsteroidField.Stride
                    let at = Vec3(float field.Data.[k], float field.Data.[k + 1], float field.Data.[k + 2])
                    if Vec3.length (at - DriftStream.point o (DriftStream.angleOf o at)) < o.Tube * 1.3 + float field.Data.[k + 6] + 60.0 then
                        AsteroidField.remove field i
                for _ in 1 .. 34 do
                    let d = rng.UnitVector()
                    let at = DriftStream.point o (0.9 + rng.Range(-0.16, 0.16)) + d * (o.Tube * 0.75 * rng.NextFloat())
                    let before = field.Count
                    let size = if rng.NextFloat() < 0.12 then rng.Range(42.0, 68.0) else 6.0 + 26.0 * Math.Pow(rng.NextFloat(), 1.7)
                    rock field rng sector p at size 0.05
                    if field.Count > before then
                        // Die Herde besteht aus Eis: Schollen und Nadeln, hell und bläulich, im Gürtel sofort zu erkennen.
                        let k = before * AsteroidField.Stride
                        if field.Data.[k + 7] < 0.0f then
                            for j in 7 .. 9 do field.Data.[k + j] <- -field.Data.[k + j]
                        field.Variant.[before] <- (if rng.NextFloat() < 0.5 then 6uy else 7uy)
                        let frost = rng.Range(0.78, 1.0)
                        field.Data.[k + 12] <- float32 (frost * 0.86)
                        field.Data.[k + 13] <- float32 (frost * 0.96)
                        field.Data.[k + 14] <- float32 (frost * 1.06)
            | None -> ()
        | SlagStream ->
            stream (v -340.0 10.0 -330.0) (v -860.0 -50.0 330.0) 90.0 200 mixedRadius
        | Pockets ->
            for center in Array.skip 2 p.Hotspots do
                for _ in 1 .. 12 do rock field rng sector p (around rng center 60.0) (smallRadius rng) StrayOreChance
        | Swept -> ()
        | Rampart ->
            ring (v 0.0 0.0 -250.0) 1410.0 1590.0 60.0 230
        | IceNests ->
            let core = p.Hotspots.[0]
            let tail = -sector.Atmosphere.SunDir
            stream (core + tail * 55.) (core + tail * 440.) 45.0 68 smallRadius
        | DebrisStream ->
            stream (v -850.0 0.0 -150.0) (v 250.0 -60.0 250.0) 65.0 86 smallRadius
        | Boulders ->
            for _ in 1 .. 16 do
                let point = v (rng.Range(-900.0, 900.0)) (rng.Range(-120.0, 170.0)) (rng.Range(-1100.0, 400.0))
                rock field rng sector p point (rng.Range(38.0, 85.0)) 0.0
        nests field rng sector p
