namespace SpaceEngine

open System

/// Die Schiffe des Spielers: zivile Arbeitsmaschinen mit aufgesetzter Beplankung, dunklem
/// Bauch und verwitterten Signalfarben. Jede Rumpffacette ist eine eigene Platte; der Grundkörper
/// bleibt als dunkle Fuge sichtbar, damit die Form auch ohne Textur im Streiflicht Tiefe hat.
/// Nichts hier ist neu: Platten sind ausgeblichen, ersetzt oder blank, das Heck ist verrußt, und
/// jeder Rumpf trägt die Registermarke der Kurier-SIN mit ihrem roten Löschvermerk.
[<RequireQualifiedAccess>]
module PlayerMeshes =
    let private section = ProceduralMeshes.hullSection
    let private oval n x y z rx ry = ProceduralMeshes.ring (n, x, y, z, rx, ry)
    let private beam = ProceduralMeshes.beam
    let private panel = ProceduralMeshes.armorPanel

    let private seam = MeshColor.rgb 0.030 0.036 0.042
    // Materialklassen: Fender und Dichtungen Gummi, Träger, Läufe und Düsen blankes Metall,
    // Kanzeln Glas mit Kabinenlicht. Lackierte Platten bleiben Lack. Im Gürtel ist nichts
    // neu: Stahl ist stumpf, Warnfarbe ausgeblichen, die Kanzeln sind geschwärztes Rauchglas.
    let private rubber = MeshColor.rubber 0.020 0.024 0.028
    let private iron = MeshColor.metal 0.085 0.095 0.10
    let private steel = MeshColor.metal 0.20 0.22 0.23
    let private alloy = MeshColor.metal 0.34 0.36 0.37
    /// Angelaufener Düsenstahl.
    let private scorch = MeshColor.metal 0.24 0.14 0.08
    let private hazard = MeshColor.rgb 0.68 0.45 0.05
    let private glass = MeshColor.glass 0.045 0.042 0.040 0.10
    let private portRed = MeshColor.glow 1.0 0.10 0.04 0.95
    let private starGreen = MeshColor.glow 0.08 0.95 0.40 0.90
    let private white = MeshColor.glow 0.86 0.90 0.95 0.90
    /// Natriumdampf: Arbeitslicht der Docks.
    let private amber = MeshColor.glow 1.0 0.50 0.11 0.80
    let private gunLamp = MeshColor.glow 0.47 0.92 1.0 0.8
    let private jet = MeshColor.glow 0.80 0.92 1.0 1.0
    let private jetWall = MeshColor.glow 0.06 0.13 0.26 0.30
    let private ember = MeshColor.glow 1.0 0.36 0.10 0.50

    /// Rostschutzgrund auf Ersatzblechen, blanker Stahl, wo der Lack ab ist.
    let private primer = MeshColor.rgb 0.29 0.105 0.065
    let private bare = MeshColor.metal 0.25 0.26 0.26
    let private rustRun = MeshColor.rgb 0.20 0.080 0.038
    let private soot = MeshColor.rgb 0.042 0.038 0.034
    /// Blank gestoßene Kanten der Platten an den Serienschiffen.
    let private chipped = MeshColor.metal 0.17 0.175 0.18
    /// Schablonenweiß der Registermarken und das Rot der Löschvermerke.
    let private stencil = PlayerKit.stencil
    let private strike = PlayerKit.strike

    let private hashOf (seed: int) (s: int) (f: int) =
        ((s * 73856093) ^^^ (f * 19349663) ^^^ (seed * 83492791)) &&& 0x7fffffff

    /// Anteil 0..1 aus einem Hash; `digit` wählt eine unabhängige Dezimalgruppe.
    let private share (h: int) (digit: int) = float ((h / digit) % 1000) / 1000.0

    let private blend (a: MeshColor) (c: MeshColor) (t: float) =
        MeshColor.rgb (a.R + (c.R - a.R) * t) (a.G + (c.G - a.G) * t) (a.B + (c.B - a.B) * t)

    /// Gebrauchter Lack: Jede Platte ist anders ausgeblichen und verdreckt. Etwa jede zwölfte
    /// ist ein Ersatzblech im Rostschutzgrund, jede zwanzigste blank geschliffen.
    let private worn (seed: int) (s: int) (f: int) (c: MeshColor) =
        let h = hashOf seed s f
        let dirt = 0.24 * share h 1000
        match (h / 7) % 60 with
        | 0 | 1 | 2 | 3 | 4 -> blend primer soot dirt
        | 5 | 6 | 7 -> bare
        | _ ->
            let fade = 0.80 + 0.26 * share h 1
            blend (MeshColor.rgb (min 1.0 (c.R * fade)) (min 1.0 (c.G * fade)) (min 1.0 (c.B * fade))) soot dirt

    /// Ruß nimmt zum Heck hin zu, wo die Glocken den eigenen Rumpf anblasen. Metall, Glas,
    /// Gummi und Lampen behalten ihren Ton.
    let private sooted (z: float) (c: MeshColor) =
        if c.Emissive <> 0.0 then c
        else
            let t = max 0.0 (min 1.0 ((z - 0.30) / 1.5))
            blend c soot (0.55 * t * t)

    /// Kontaktschatten und Lampenschein der vier Serienschiffe (HullLight). Fugen, Läufer und die
    /// Registermarke behalten ihren Ton.
    let private lit (hull: PlayerHull) (mesh: MeshData) =
        HullLight.bake [| seam; soot; rustRun; stencil; strike |] hull.Engines mesh

    let private pair x y z = [| Vec3(-x, y, z); Vec3(x, y, z) |]

    /// Halbe Breite, Unter- und Oberkante eines Spantenrumpfs an der Stelle z.
    let private profileAt (stations: (float * float * float * float)[]) z =
        let key i = let k, _, _, _ = stations.[i] in k
        let mutable i = 0
        while i < stations.Length - 2 && z > key (i + 1) do
            i <- i + 1
        let z0, w0, b0, t0 = stations.[i]
        let z1, w1, b1, t1 = stations.[i + 1]
        let t = max 0.0 (min 1.0 ((z - z0) / (z1 - z0)))
        w0 + (w1 - w0) * t, b0 + (b1 - b0) * t, t0 + (t1 - t0) * t

    /// Fügt zusätzliche Plattenstöße (Z-Schnitte) in einen Spantenrumpf ein.
    let private refine (stations: (float * float * float * float)[]) (cuts: float list) =
        Array.append (stations |> Array.map (fun (z, _, _, _) -> z)) (Array.ofList cuts)
        |> Array.distinct
        |> Array.sort
        |> Array.map (fun z ->
            let w, bottom, top = profileAt stations z
            z, w, bottom, top)

    /// Aufgesetzte Platte auf einem Viereck: ringsum eine Fuge, dunkle Fase.
    let private quadPanel (b: MeshBuilder) (pts: Vec3[]) (inside: Vec3) gap lift edge color =
        let center = (pts.[0] + pts.[1] + pts.[2] + pts.[3]) / 4.0
        let mutable shortest = 1e9
        for i in 0 .. 3 do
            shortest <- min shortest (Vec3.length (pts.[(i + 1) % 4] - pts.[i]))
        let raw = Vec3.cross (pts.[1] - pts.[0]) (pts.[3] - pts.[0])
        if shortest > gap * 2.6 && Vec3.lengthSq raw > 1e-10 then
            let unit = Vec3.normalize raw
            let n = if Vec3.dot unit (center - inside) < 0.0 then -unit else unit
            let corner k i =
                let p = pts.[i]
                p + Vec3.normalize (pts.[(i + 1) % 4] - p) * (gap * k) + Vec3.normalize (pts.[(i + 3) % 4] - p) * (gap * k)
            let foot = Array.init 4 (corner 0.4)
            let top = Array.init 4 (fun i -> corner 1.0 i + n * lift)
            let core = center - n * lift
            b.PolygonOutward(top, core, color)
            for i in 0 .. 3 do
                let j = (i + 1) % 4
                b.PolygonOutward([| foot.[i]; foot.[j]; top.[j]; top.[i] |], core, edge)

    /// Rost- oder Ölläufer unter einer Plattenfuge: schmaler Keil von der oberen Kante der
    /// Facette abwärts. Etwa zwei von fünf Flankenplatten tragen einen.
    let private runStain (b: MeshBuilder) (a0: Vec3) (a1: Vec3) (c0: Vec3) (c1: Vec3) (inside: Vec3) lift (h: int) =
        if h % 100 < 40 then
            let topA, lowA, topC, lowC = if a0.Y >= a1.Y then a0, a1, c0, c1 else a1, a0, c1, c0
            let run = topC - topA
            let fall = Vec3.length (lowA - topA)
            if Vec3.length run > 0.24 && fall > 0.10 then
                let along = Vec3.normalize run
                let t = 0.18 + 0.64 * share h 100
                let top = Vec3.lerp topA topC t
                let low = Vec3.lerp lowA lowC t
                let raw = Vec3.normalize (Vec3.cross run (lowA - topA))
                let centre = (topA + topC + lowA + lowC) / 4.0
                let n = if Vec3.dot raw (centre - inside) < 0.0 then -raw else raw
                let width = 0.022 + 0.030 * share h 7
                let drop = 0.50 + 0.42 * share h 13
                let head = Vec3.lerp top low 0.10 + n * (lift + 0.004)
                let tail = Vec3.lerp top low drop + n * (lift + 0.004)
                // Die Mündungen liegen dicht an den Gondelflanken; ihre Schusslinie bleibt frei.
                let muzzle = ShipHardpoints.playerGunRight
                let inLineOfFire (p: Vec3) =
                    p.Z < muzzle.Z + 0.1 && Vec3.length (Vec3(abs p.X - muzzle.X, p.Y - muzzle.Y, 0.0)) < 0.13
                if not (inLineOfFire head || inLineOfFire tail || inLineOfFire ((head + tail) * 0.5)) then
                    b.PolygonOutward([| head - along * width; head + along * width
                                        tail + along * (width * 0.25); tail - along * (width * 0.25) |],
                                     inside, (if h % 3 = 0 then soot else rustRun))

    let private sinMark = PlayerKit.sinMark

    /// Beplankter Spantenrumpf um die Längsachse bei `x`. `paint` wählt je Segment und
    /// Facette die Farbe (0 Deck, 1/7 obere Fasen, 2/6 Flanken, 3/5 untere Fasen, 4 Kiel);
    /// None lässt die Fuge stehen.
    let private plating (b: MeshBuilder) x (stations: (float * float * float * float)[]) gap lift (paint: int -> int -> MeshColor option) =
        let rings = stations |> Array.map (fun (z, w, bottom, top) -> section x z w bottom top)
        b.Loft(rings, true, true, seam)
        for s in 0 .. rings.Length - 2 do
            let a = rings.[s]
            let c = rings.[s + 1]
            let inside = (Array.reduce (+) a + Array.reduce (+) c) / 16.0
            let zMid = (a.[0].Z + c.[0].Z) * 0.5
            for f in 0 .. 7 do
                match paint s f with
                | Some color ->
                    let g = (f + 1) % 8
                    quadPanel b [| a.[f]; a.[g]; c.[g]; c.[f] |] inside gap lift seam (sooted zMid color)
                    if color.Emissive = 0.0 && (f = 1 || f = 2 || f = 6 || f = 7) then
                        runStain b a.[f] a.[g] c.[f] c.[g] inside lift (hashOf (int (x * 100.0) + 311) (s + int (zMid * 37.0)) f)
                | None -> ()

    /// Wie `plating`, aber mit gewölbten Schultern (PlayerNormals.roundedSection): dieselben
    /// acht Zonen und Farben, die Schulterplatten tragen Profilnormalen, Deckplatten bleiben eben.
    /// `edge` färbt die Fasen. Mit `snug` werden schmale Platten mit schmalerer Fuge gesetzt statt
    /// weggelassen, und die Läufer entfallen: Bei den Serienschiffen zeichnet sie der Shader.
    let private roundPlatingWith (shape: float -> float -> float -> float -> float -> HullProfile) (edge: MeshColor) (snug: bool)
                                 (b: MeshBuilder) x (stations: (float * float * float * float)[]) gap lift (paint: int -> int -> MeshColor option) =
        let profiles = stations |> Array.map (fun (z, w, bottom, top) -> shape x z w bottom top)
        b.Loft(profiles |> Array.map (fun profile -> profile.Points), true, true, seam)
        for s in 0 .. profiles.Length - 2 do
            let pa, pc = profiles.[s], profiles.[s + 1]
            let inside = (Array.reduce (+) pa.Points + Array.reduce (+) pc.Points) / float (pa.Points.Length + pc.Points.Length)
            let zMid = (pa.Points.[0].Z + pc.Points.[0].Z) * 0.5
            for f in 0 .. 7 do
                match paint s f with
                | Some color ->
                    let zone = pa.Zones.[f]
                    let a = zone |> Array.map (fun i -> pa.Points.[i])
                    let c = zone |> Array.map (fun i -> pc.Points.[i])
                    let normalsOf (profile: HullProfile) =
                        zone |> Array.mapi (fun j i -> PlayerNormals.surfaceNormal profile.Normals.[i] (c.[j] - a.[j]))
                    let gap =
                        if not snug then gap
                        else
                            let span (row: Vec3[]) = Vec3.length (row.[row.Length - 1] - row.[0])
                            let last = a.Length - 1
                            min gap (0.30 * min (min (span a) (span c)) (min (Vec3.length (c.[0] - a.[0])) (Vec3.length (c.[last] - a.[last]))))
                    if gap > 0.0025 then
                        PlayerNormals.panel b a (normalsOf pa) c (normalsOf pc) inside gap lift edge (sooted zMid color) (f = 0)
                    if not snug && color.Emissive = 0.0 && (f = 1 || f = 2 || f = 6 || f = 7) then
                        // Auf der Wölbung läuft der Rost vom steilsten Streifen neben der Flanke.
                        let k = a.Length - 1
                        let j0, j1 = if f = 1 then k - 1, k elif f = 7 then 0, 1 else 0, k
                        runStain b a.[j0] a.[j1] c.[j0] c.[j1] inside (lift + 0.004)
                            (hashOf (int (x * 100.0) + 311) (s + int (zMid * 37.0)) f)
                | None -> ()

    let private roundPlating b x stations gap lift paint = roundPlatingWith PlayerNormals.roundedSection seam false b x stations gap lift paint

    /// Wie `roundPlating`, aber mit breiter Schulter (PlayerNormals.wideSection) für die langen
    /// Kufen: weicher Lichtverlauf von der Flanke bis an das ebene Deck.
    let private widePlating b x stations gap lift paint = roundPlatingWith PlayerNormals.wideSection chipped true b x stations gap lift paint

    /// Beplankung der vier Serienschiffe: blank gestoßene Plattenkanten, auch schmale Platten.
    let private skin b x stations gap lift paint = roundPlatingWith PlayerNormals.roundedSection chipped true b x stations gap lift paint

    /// Punkte eines gerundeten Spants (PlayerNormals.roundedSection) für Lofts runder Teile.
    let private rounded x z w bottom top = (PlayerNormals.roundedSection x z w bottom top).Points

    /// Runde Strebe statt des kantigen `beam`: zehn Segmente, als rundes Teil geglättet.
    let private tube (b: MeshBuilder) (parts: RoundParts) (start: Vec3) (finish: Vec3) radius color =
        let axis = Vec3.normalize (finish - start)
        let reference = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
        let u = Vec3.normalize (Vec3.cross axis reference)
        let v = Vec3.cross axis u
        let hoop (c: Vec3) =
            Array.init 10 (fun i ->
                let a = 2.0 * Math.PI * (float i + 0.5) / 10.0
                c + u * (cos a * radius) + v * (sin a * radius))
        parts.Add(b, fun () -> b.Loft([| hoop start; hoop finish |], true, true, color))

    /// Runde Trommel quer zur Flugrichtung (Winde, Gelenk): zwanzig Segmente, geglättet.
    let private roundDrumX (b: MeshBuilder) (parts: RoundParts) (c: Vec3) radius half color =
        let hoop x =
            Array.init 20 (fun i ->
                let a = 2.0 * Math.PI * float i / 20.0
                Vec3(x, c.Y + cos a * radius, c.Z + sin a * radius))
        parts.Add(b, fun () -> b.Loft([| hoop (c.X - half); hoop (c.X + half) |], true, true, color))

    /// Stehende Trommel (Drehkranz) mit gefaster Oberkante: 24 Segmente, geglättet.
    let private roundDrumY (b: MeshBuilder) (parts: RoundParts) (c: Vec3) radius y0 y1 color =
        let hoop y r =
            Array.init 24 (fun i ->
                let a = 2.0 * Math.PI * float i / 24.0
                Vec3(c.X + cos a * r, y, c.Z + sin a * r))
        parts.Add(b, fun () -> b.Loft([| hoop y0 radius; hoop y1 radius; hoop (y1 + 0.02) (radius * 0.8) |], true, true, color))

    /// Kanzelrahmen des Bausatzes: je ein Bogen über die genannten Spanten einer Kanzel,
    /// von Flanke zu Flanke über das Dach (wie am Sperber).
    let private canopyArches (b: MeshBuilder) (parts: RoundParts) (kit: KitSize)
                             (canopy: (float * float * float * float)[]) (stations: int list) color =
        for station in stations do
            let z, w, bottom, top = canopy.[station]
            let profile = PlayerNormals.roundedSection 0.0 z w bottom top
            let total = profile.Points.Length
            let first = profile.Zones.[6].[0]
            let last = profile.Zones.[2].[profile.Zones.[2].Length - 1]
            let arch = Array.init ((last - first + total) % total + 1) (fun k -> (first + k) % total)
            PlayerKit.canopyFrame b parts kit (arch |> Array.map (fun i -> profile.Points.[i]))
                (arch |> Array.map (fun i -> profile.Normals.[i])) 0.0 color

    /// Glaskanzel aus einem Stück über den Spanten `stations`: Bögen an den Spanten `arches`,
    /// dazu Schweller und Schulterholme auf beiden Seiten von Spant `from` bis `until`.
    let private dome (b: MeshBuilder) (parts: RoundParts) (kit: KitSize) shape (stations: (float * float * float * float)[])
                     (arches: int list) (from: int) (until: int) (glazing: MeshColor) (frame: MeshColor) =
        let profiles: HullProfile[] = stations |> Array.map (fun (z, w, bottom, top) -> shape 0.0 z w bottom top)
        parts.Add(b, fun () -> b.Loft(profiles |> Array.map (fun p -> p.Points), true, true, glazing))
        let zones = profiles.[0].Zones
        let total = profiles.[0].Points.Length
        let first, last = zones.[6].[0], zones.[2].[zones.[2].Length - 1]
        let crown = Array.init ((last - first + total) % total + 1) (fun k -> (first + k) % total)
        for i in arches do
            PlayerKit.canopyFrame b parts kit (crown |> Array.map (fun k -> profiles.[i].Points.[k]))
                (crown |> Array.map (fun k -> profiles.[i].Normals.[k])) 0.0 frame
        let holm k =
            PlayerKit.canopyFrame b parts kit (Array.init (until - from + 1) (fun i -> profiles.[from + i].Points.[k]))
                (Array.init (until - from + 1) (fun i -> profiles.[from + i].Normals.[k])) 0.0 frame
        holm first
        holm last
        holm zones.[1].[0]
        holm zones.[7].[zones.[7].Length - 1]

    /// Farbband auf den Flanken eines Spantenrumpfs um die Achse `x`, zwischen den Höhen
    /// `low` und `high`, entlang der Z-Werte `cuts`.
    let private belt (b: MeshBuilder) x side (stations: (float * float * float * float)[]) (cuts: float list) low high color =
        for z0, z1 in List.pairwise cuts do
            let at z y =
                let w, _, _ = profileAt stations z
                Vec3(x + side * (w + 0.0125), y, z)
            b.PolygonOutward([| at z0 low; at z1 low; at z1 high; at z0 high |], Vec3(x, low, (z0 + z1) * 0.5), color)

    /// Schräge Warnstreifen auf einem Viereck: p0-p1 ist die eine Längskante, p3-p2 die andere.
    let private stripes (b: MeshBuilder) (p0: Vec3) (p1: Vec3) (p2: Vec3) (p3: Vec3) (inside: Vec3) lift count color =
        let raw = Vec3.normalize (Vec3.cross (p1 - p0) (p3 - p0))
        let n = if Vec3.dot raw (p0 - inside) < 0.0 then -raw else raw
        let at u v = Vec3.lerp (Vec3.lerp p0 p1 u) (Vec3.lerp p3 p2 u) v + n * lift
        let pitch = 1.0 / (float count + 0.5)
        for i in 0 .. count - 1 do
            let u = pitch * float i
            b.PolygonOutward([| at u 0.0; at (u + pitch * 0.5) 0.0; at (u + pitch) 1.0; at (u + pitch * 0.5) 1.0 |], inside, color)

    /// Kennzahl auf einer schrägen Haut: `left` und `right` nennen die Leserichtung, `above` einen
    /// Punkt oberhalb. Die Ziffern stehen mittig auf der Strecke.
    let private numberOn (b: MeshBuilder) (digits: int[]) (left: Vec3) (right: Vec3) (above: Vec3) height lift color =
        let along = Vec3.normalize (right - left)
        let up = above - left
        let up = Vec3.normalize (up - along * Vec3.dot up along)
        let width = height * (0.78 * float (digits.Length - 1) + 0.60)
        SeriesParts.number b digits (Vec3.lerp left right 0.5 - along * (width * 0.5)) along up height lift color

    /// Runder Maschinenblock entlang Z mit abgesetzten Spannringen.
    let private engineBlock (b: MeshBuilder) (engine: Vec3) (profile: (float * float)[]) color (collars: float list) collarColor =
        let hoop z r = oval 14 engine.X engine.Y z r r
        b.Loft(profile |> Array.map (fun (z, r) -> hoop z r), true, true, color)
        for z in collars do
            let r = profile |> Array.map snd |> Array.max
            b.Loft([| hoop z (r * 0.99); hoop (z + 0.012) (r * 1.045); hoop (z + 0.058) (r * 1.045); hoop (z + 0.07) (r * 0.99) |],
                   false, false, collarColor)

    /// Trommel quer zur Flugrichtung (Winde, Gelenk).
    let private drumX (b: MeshBuilder) (c: Vec3) radius half color =
        let hoop x r =
            Array.init 10 (fun i ->
                let a = 2.0 * Math.PI * float i / 10.0
                Vec3(x, c.Y + cos a * r, c.Z + sin a * r))
        b.Loft([| hoop (c.X - half) radius; hoop (c.X + half) radius |], true, true, color)

    /// Stehende Trommel (Drehkranz, Poller).
    let private drumY (b: MeshBuilder) (c: Vec3) radius y0 y1 color =
        let hoop y r =
            Array.init 12 (fun i ->
                let a = 2.0 * Math.PI * float i / 12.0
                Vec3(c.X + cos a * r, y, c.Z + sin a * r))
        b.Loft([| hoop y0 radius; hoop y1 radius; hoop (y1 + 0.02) (radius * 0.8) |], true, true, color)

    /// Warnbalken aus `n` gelb-schwarzen Blöcken zwischen zwei Punkten.
    let private hazardBar (b: MeshBuilder) (start: Vec3) (finish: Vec3) (half: Vec3) n =
        for i in 0 .. n - 1 do
            let p = Vec3.lerp start finish ((float i + 0.5) / float n)
            b.Box(p, half, (if i % 2 = 0 then hazard else rubber))

    let private sides =
        [| -1.0, ShipHardpoints.playerEngineLeft, ShipHardpoints.playerGunLeft
           1.0, ShipHardpoints.playerEngineRight, ShipHardpoints.playerGunRight |]

    let private upper f = f = 0 || f = 1 || f = 7
    let private flank f = f = 2 || f = 6
    let private lower f = f = 3 || f = 5

    // ---------------------------------------------------------------------------------
    //  Bergungskutter: Druckrumpf mit hohem Steuerhaus, zwei Auslegergondeln. Backbord
    //  der offene Frachtkorb, steuerbord Winde und gefalteter Bergekran.
    // ---------------------------------------------------------------------------------

    let cutterHull =
        { Engines = ShipHardpoints.playerDrives
          PortLight = Vec3(-1.81, -0.03, 1.50)
          StarboardLight = Vec3(1.81, -0.03, 1.50)
          Beacon = Vec3(0.24, 0.93, -0.80)
          Retros = pair 2.05 0.0 -0.92
          Shield = pair 0.62 0.315 1.47
          Armour = pair 0.72 0.37 0.62
          Relay = Vec3(0.0, 0.25, 1.50)
          // Unter den vorderen Querträgern an Längsträger und Pylon: unter dem Lasermodul und
          // außerhalb der Reichweite der Turmläufe; der Korridor läuft frei unter dem Bug vorbei.
          TorpedoMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.06, -0.33, -0.94)) (Vec3(0.0, 0.0, -1.0)) (Vec3(0.0, -1.0, 0.0))
                     (PlayerKit.torpedoSpace PlayerKit.classI) |]
          // Heckflanke der Außengondeln hinter den Fendern, außerhalb der Düsen. Lage und
          // Flächennormale folgen der Heckverjüngung (0,10 m auf 0,34 m), die Platte liegt
          // parallel 2,5 cm über der Flanke. Der Ausstoß geht nach achtern-außen-oben.
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 2.017, -0.07, 1.287)) (Vec3(side * 0.50, 0.45, 0.75)) (Vec3(side, 0.0, 0.294))
                     (PlayerKit.flareSpace PlayerKit.classI) |] }

    let private cutterKeel =
        [| -2.50, 0.24, -0.10, 0.08
           -2.25, 0.46, -0.22, 0.20
           -1.75, 0.60, -0.30, 0.28
           -0.45, 0.66, -0.32, 0.33
           0.12, 0.62, -0.32, 0.33
           0.46, 0.31, -0.28, 0.30
           1.22, 0.30, -0.26, 0.25
           1.78, 0.30, -0.18, 0.25 |]

    /// Kutter im Bausatz Klasse I wie der Sperber: gewölbte Schultern, runde Düsen, Lafetten und
    /// Bremsdüsen, versenkter Lafettensattel; Korb, Winde und Kran aus runden Rohren und Trommeln.
    /// Gibt das Mesh mit den Vertexbereichen der Werferplatten zurück (für die Freiraumtests).
    let cutterMounted () : MeshData * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classI
        let torpedoPlates = Array.create cutterHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create cutterHull.FlareMounts.Length (0, 0)
        // Schmutziges Werftweiß, verwitterte Signalfarbe, Maschinengrau.
        let cream = MeshColor.rgb 0.56 0.54 0.46
        let orange = MeshColor.rgb 0.66 0.225 0.030
        let slate = MeshColor.rgb 0.145 0.180 0.200
        let yellow = MeshColor.rgb 0.68 0.44 0.045
        let chalk = MeshColor.rgb 0.60 0.60 0.56
        // Blaugrün bedampfte Scheiben.
        let pane = MeshColor.glass 0.075 0.17 0.18 0.10
        let belly = MeshColor.rgb 0.055 0.065 0.075
        // Lack der ausgeschlachteten Maschine, von der die Steuerbordhaube stammt.
        let donor = MeshColor.rgb 0.085 0.200 0.155

        // Segmente: 0 Bug, 1-2 Vorschiff, 3-4 Mittschiff, 5 Schulter, 6-8 Maschinensteg.
        skin b 0.0 (refine cutterKeel [ -1.10; 0.85 ]) kit.Seam kit.Lift (fun s f ->
            if f = 4 then None
            elif lower f then Some belly
            elif s = 0 || (s = 4 && f = 0) then Some orange
            elif s >= 6 then Some (worn 1 s f slate)
            elif flank f && s = 3 then Some slate
            else Some (worn 1 s f cream))
        // Gummifender am Stoßbug, zwei eingelassene Scheinwerfer, Warnstreifen auf der Nase.
        b.Box(Vec3(0.0, -0.090, -2.505), Vec3(0.235, 0.026, 0.034), rubber)
        for x in [| -0.125; 0.125 |] do
            SeriesParts.spotlight b parts (Vec3(x, 0.0, -2.548)) (-Vec3.unitZ) 0.064 0.075 iron white
        stripes b (Vec3(-0.190, 0.108, -2.445)) (Vec3(0.190, 0.108, -2.445)) (Vec3(0.310, 0.188, -2.275)) (Vec3(-0.310, 0.188, -2.275))
            (Vec3(0.0, -0.2, -2.3)) 0.013 5 seam
        // Frachtklasse auf dem orangen Feld hinter dem Steuerhaus.
        SeriesParts.number b [| 1; 6 |] (Vec3(-0.175, 0.341, -0.055)) Vec3.unitX (-Vec3.unitZ) 0.25 0.003 chalk
        // Heckspiegel zwischen den Düsen: Schleppöse und Rücklicht.
        b.Box(Vec3(0.0, 0.10, 1.79), Vec3(0.20, 0.035, 0.012), rubber)
        b.Box(Vec3(0.0, 0.10, 1.803), Vec3(0.13, 0.016, 0.008), white)
        tube b parts (Vec3(-0.07, -0.06, 1.78)) (Vec3(0.0, -0.06, 1.90)) 0.024 steel
        tube b parts (Vec3(0.07, -0.06, 1.78)) (Vec3(0.0, -0.06, 1.90)) 0.024 steel

        // Steuerhaus: umlaufende Frontscheibe, Seitenfenster, Heckscheibe für die
        // Verfolgerkamera. Der Pilot sitzt bei Z = -1.30.
        let cabin =
            [| -1.98, 0.37, 0.15, 0.30
               -1.52, 0.46, 0.15, 0.645
               -1.12, 0.465, 0.15, 0.665
               -0.72, 0.46, 0.15, 0.655
               -0.40, 0.38, 0.15, 0.39 |]
        dome b parts kit PlayerNormals.roundedSection cabin [ 1; 2; 3 ] 0 4 pane slate
        // Dach mit Überstand; seine Vorderkante beschattet die Frontscheibe.
        skin b 0.0 [| -1.60, 0.37, 0.615, 0.662
                      -1.50, 0.44, 0.600, 0.690
                      -0.76, 0.44, 0.600, 0.690
                      -0.66, 0.37, 0.600, 0.655 |] 0.014 0.008 (fun s f ->
            if f = 4 || lower f then None elif s = 1 then Some cream else Some orange)
        // Rohrbügel um das Steuerhaus: Er steht frei vor der Scheibe.
        for side in [| -1.; 1. |] do
            let post x y z = Vec3(side*x,y,z)
            SeriesParts.pipe b parts [| post 0.47 0.24 -1.99; post 0.515 0.70 -1.545; post 0.515 0.73 -0.80; post 0.44 0.32 -0.47 |] 0.026 yellow
            beam b (post 0.50 0.70 -1.20) (post 0.40 0.66 -1.20) 0.018 iron
            // Arbeitsscheinwerfer auf der Dachkante.
            for x in [| 0.115; 0.325 |] do
                SeriesParts.spotlight b parts (post x 0.742 -1.575) (Vec3(0.0, -0.10, -1.0)) 0.056 0.10 iron white
        tube b parts (Vec3(-0.44, 0.735, -1.50)) (Vec3(0.44, 0.735, -1.50)) 0.018 iron
        tube b parts (Vec3(-0.515,0.73,-0.80)) (Vec3(0.515,0.73,-0.80)) 0.024 yellow
        // Nachgerüstete Peitschenantennen für den RT-9-Pfad und ein außen verlegter Kabelstrang.
        beam b (Vec3(0.30, 0.70, -0.92)) (Vec3(0.38, 0.97, -0.70)) 0.010 iron
        beam b (Vec3(-0.34, 0.70, -1.05)) (Vec3(-0.40, 0.95, -0.86)) 0.010 iron
        beam b (Vec3(0.36, 0.58, -0.50)) (Vec3(0.44, 0.39, -0.05)) 0.020 rubber
        // Dachträger, Arbeitsscheinwerfer, Funkmast und Radarbalken.
        b.Box(Vec3(0.0, 0.706, -1.33), Vec3(0.27, 0.020, 0.035), iron)
        for x in [| -0.19; -0.065; 0.065; 0.19 |] do
            b.Box(Vec3(x, 0.730, -1.33), Vec3(0.04, 0.008, 0.024), amber)
        beam b (Vec3(0.24, 0.68, -0.86)) cutterHull.Beacon 0.013 steel
        b.Box(cutterHull.Beacon, Vec3(0.022, 0.022, 0.022), white)
        beam b (Vec3(-0.20, 0.69, -0.95)) (Vec3(-0.20, 0.80, -0.95)) 0.014 steel
        b.Box(Vec3(-0.20, 0.81, -0.95), Vec3(0.15, 0.018, 0.035), chalk)
        // Klimagerät auf dem Dach.
        b.Box(Vec3(0.02, 0.712, -1.03), Vec3(0.13, 0.026, 0.12), slate)
        SeriesParts.grille b (Vec3(0.02, 0.740, -1.03)) Vec3.unitX Vec3.unitZ Vec3.unitY 0.095 0.085 5 iron steel rubber

        // Versenkter Lafettensattel: Der Turmflansch ruht bei Y = 0,37 in einer flachen Mulde.
        // Ein flacher Unterbau schließt den Rücken zwischen Kiel und Wartungshauben bis knapp
        // unter das Deck der Hauben; der Wulst liegt darauf auf und steht achtern nicht frei.
        let plinth =
            [| 0.02, 0.40, 0.05, 0.30
               0.10, 0.55, 0.05, 0.34
               1.18, 0.55, 0.05, 0.34
               1.24, 0.48, 0.05, 0.34
               1.30, 0.36, 0.05, 0.27 |]
        skin b 0.0 plinth kit.Seam kit.Lift (fun s f ->
            if f = 4 || lower f then None
            else Some (worn 19 s f slate))
        PlayerKit.saddle b parts kit (Vec3(0.0, 0.37, 0.65)) slate iron hazard
        SeriesParts.iris b (Vec3(0.0, 0.37, 0.65)) slate orange

        for side, engine, gun in sides do
            let p x y z = Vec3(side * x, y, z)
            let mountIndex = if side < 0.0 then 0 else 1
            // Zwei runde Querträger halten die Arbeitsgondeln; dazwischen bleibt Durchblick.
            for z in [| -0.67; 0.68 |] do
                tube b parts (p 0.44 0.01 (z - 0.12)) (p 1.63 -0.015 (z + 0.11)) 0.088 steel
                tube b parts (p 0.56 0.11 (z - 0.12)) (p 1.54 0.085 (z + 0.08)) 0.036 cream
                tube b parts (p 0.60 -0.12 (z - 0.05)) (p 1.40 -0.13 (z + 0.10)) 0.024 iron

            // Farbband und außen verlegte Leitungen an der Rumpfflanke.
            belt b 0.0 side cutterKeel [ -2.25; -1.75; -1.10 ] -0.015 0.055 orange
            SeriesParts.pipe b parts [| p 0.655 0.10 -1.02; p 0.690 0.10 -0.95; p 0.695 0.10 -0.12; p 0.70 0.04 0.03; p 0.88 0.03 0.12 |] 0.019 steel
            SeriesParts.pipe b parts [| p 0.655 -0.05 -1.02; p 0.690 -0.05 -0.95; p 0.695 -0.05 -0.12; p 0.72 -0.06 0.03; p 0.88 -0.07 0.12 |] 0.014 bare

            // Triebwerk: gewölbte Wartungshaube, dahinter der runde Maschinenblock und die Düse.
            let cowl =
                [| 0.02, 0.20, -0.18, 0.22
                   0.30, 0.33, -0.30, 0.358
                   1.02, 0.33, -0.30, 0.358
                   1.22, 0.27, -0.24, 0.31 |]
            // Die Steuerbordhaube ist ein Spenderteil und wurde nie umlackiert.
            let coat = if side > 0.0 then donor else cream
            skin b engine.X (refine cowl [ 0.66 ]) kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s = 0 then Some (worn 2 s f slate)
                else Some (worn 2 s (f + int side) coat))
            for z, half in [ 0.40, 0.085; 0.915, 0.075 ] do
                SeriesParts.grille b (p 0.962 0.035 z) Vec3.unitZ Vec3.unitY (Vec3(side, 0.0, 0.0)) half 0.085 5 iron steel ember
            parts.Add(b, fun () ->
                engineBlock b engine [| 1.10, 0.24; 1.20, 0.29; 1.68, 0.29; 1.72, 0.24 |] iron [ 1.30; 1.58 ] alloy)
            let _, radius = cutterHull.Engines.[mountIndex]
            SeriesParts.drive b parts engine radius steel

            // Verschlossene Werferplatten: Torpedo am Pylon unter dem vorderen Querträger (innen
            // neben dem Lasermodul), Täuschkörper bündig auf der verjüngten Heckflanke der Gondel.
            let torpedo = cutterHull.TorpedoMounts.[mountIndex]
            torpedoPlates.[mountIndex] <- PlayerKit.torpedoPlate b kit torpedo
            // Ein Längsträger trägt die Platte mittig über ihre ganze Länge; er bleibt unter dem
            // Boden des Lasermoduls (Y = -0,28). Darüber läuft ein gepfeilter Pylon vom Bug der
            // Platte bis in den vorderen Querträger, innen neben dem Lasermodul (ab x = 1,03).
            let spine z w top = rounded torpedo.Position.X z w -0.318 top
            parts.Add(b, fun () ->
                b.Loft([| spine -1.23 0.030 -0.300; spine -1.19 0.055 -0.292; spine -0.69 0.055 -0.292; spine -0.65 0.030 -0.300 |],
                       true, true, slate))
            // Innen bleibt der Pylon am Lasermodul vorbei frei, außen greift er in den
            // Längsträger. Die Unterkante taucht 5 mm in die Rückseite der Platte ein.
            let pylon z w top = rounded (side * 1.000) z w (torpedo.Position.Y + PlayerKit.plateThickness - 0.005) top
            parts.Add(b, fun () ->
                b.Loft([| pylon -1.22 0.010 -0.285; pylon -1.18 0.018 -0.270; pylon -0.72 0.018 -0.04; pylon -0.60 0.010 -0.04 |],
                       true, true, slate))
            flarePlates.[mountIndex] <- PlayerKit.flareCassette b kit cutterHull.FlareMounts.[mountIndex] 0.052

            // Außengondel mit Rammnase, Fendern und Bremsdüse.
            let podX = 1.64 * side
            let pod =
                [| -1.27, 0.20, -0.18, 0.04
                   -0.84, 0.38, -0.30, 0.13
                   1.12, 0.40, -0.30, 0.13
                   1.46, 0.30, -0.22, 0.10 |]
            skin b podX (refine pod [ -0.20; 0.46 ]) kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s = 0 || s = 4 then Some orange
                elif flank f || f = 0 then Some (worn 3 s f slate)
                else Some (worn 3 s f cream))
            stripes b (p 1.51 0.063 -1.20) (p 1.77 0.063 -1.20) (p 1.89 0.128 -0.88) (p 1.39 0.128 -0.88) (p 1.64 -0.3 -1.0) 0.013 5 seam
            tube b parts (p 2.05 -0.085 -0.80) (p 2.05 -0.085 1.08) 0.028 rubber
            for z in [| -0.52; 0.13; 0.78 |] do
                b.Box(p 2.065 -0.085 z, Vec3(0.03, 0.04, 0.07), rubber)
            PlayerKit.retro b parts kit (p 2.05 0.0 -0.92) steel
            // Runde Laserlafette an der Innenflanke der Gondel; die Spannringe tragen die Signalfarbe.
            PlayerKit.gun b parts kit gun slate steel orange

            // Heckspiegel der Gondel: Positionslicht außen, Arbeitslicht innen.
            b.Box(p 1.64 -0.045 1.467, Vec3(0.24, 0.07, 0.012), rubber)
            b.Box(p 1.81 -0.03 1.485, Vec3(0.055, 0.03, 0.008), (if side < 0.0 then portRed else starGreen))
            b.Box(p 1.58 -0.03 1.485, Vec3(0.10, 0.014, 0.008), white)

        // Backbord: offener Korb für bis zu drei sichtbare Frachtstücke. Das Heckgatter
        // bleibt niedrig, damit die Ladung aus der Verfolgerkamera erkennbar ist.
        parts.Add(b, fun () ->
            b.Loft([| rounded -1.64 -0.88 0.34 0.06 0.18; rounded -1.64 1.18 0.35 0.06 0.18 |], true, true, iron))
        for bay in DeckCargo.bays do
            b.Box(Vec3(bay.X, 0.183, bay.Z), Vec3(0.26, 0.004, 0.21), steel)
        for x in [| -2.00; -1.28 |] do
            for z in [| -0.86; 0.465; 1.16 |] do
                tube b parts (Vec3(x, 0.12, z)) (Vec3(x, 0.43, z)) 0.040 steel
            tube b parts (Vec3(x, 0.40, -0.86)) (Vec3(x, 0.40, 1.16)) 0.036 yellow
            tube b parts (Vec3(x, 0.28, -0.86)) (Vec3(x, 0.28, 1.16)) 0.017 steel
        b.Box(Vec3(-1.64, 0.27, -0.86), Vec3(0.36, 0.10, 0.04), orange)
        // Die Stirnwand des Korbs trägt die Kennung, unter der der Kutter registriert war.
        sinMark b (Vec3(-1.96, 0.20, -0.9)) (Vec3(-1.32, 0.20, -0.9)) (Vec3(-1.32, 0.345, -0.9)) (Vec3(-1.96, 0.345, -0.9))
            (Vec3(-1.64, 0.27, -0.86)) 0.004
        hazardBar b (Vec3(-1.99, 0.235, 1.16)) (Vec3(-1.29, 0.235, 1.16)) (Vec3(0.0585, 0.065, 0.04)) 6

        // Steuerbord trägt der Drehkranz den Ausleger. Sein Magnetkopf ruht über der Gondelnase.
        parts.Add(b, fun () ->
            b.Loft([| rounded 1.64 -0.90 0.33 0.06 0.17; rounded 1.64 1.18 0.34 0.06 0.17 |], true, true, steel))
        hazardBar b (Vec3(1.33, 0.175, 1.14)) (Vec3(1.95, 0.175, 1.14)) (Vec3(0.052, 0.006, 0.035)) 6
        // Dieselbe Marke liegt auf dem Krandeck, wo sie die Verfolgerkamera von oben sieht.
        sinMark b (Vec3(1.40, 0.171, 0.20)) (Vec3(1.40, 0.171, -0.62)) (Vec3(1.88, 0.171, -0.62)) (Vec3(1.88, 0.171, 0.20))
            (Vec3(1.64, 0.0, -0.2)) 0.004
        // Winde: runde Trommel mit Seillagen und zwei Bordscheiben.
        roundDrumX b parts (Vec3(1.64, 0.28, 0.98)) 0.105 0.17 seam
        for x in [| 1.51; 1.56; 1.61; 1.66; 1.71; 1.76 |] do
            roundDrumX b parts (Vec3(x,0.28,0.98)) 0.111 0.015 alloy
        for x in [| 1.45; 1.83 |] do
            roundDrumX b parts (Vec3(x, 0.28, 0.98)) 0.135 0.018 alloy
            beam b (Vec3(x, 0.17, 0.86)) (Vec3(x, 0.28, 0.98)) 0.025 steel
        roundDrumY b parts (Vec3(1.64, 0.0, 0.50)) 0.22 0.17 0.24 iron
        let foot, elbow, tip = Vec3(0.0, 0.25, 0.52), Vec3(0.0, 0.85, 0.37), Vec3(0.0, 0.56, -0.94)
        for x in [| 1.50; 1.78 |] do
            let at (q: Vec3) = Vec3(x, q.Y, q.Z)
            tube b parts (at foot) (at elbow) 0.064 orange
            // Open lattice on both sides of the boom, with a separate hoist cable through the sheaves.
            let top t = at (Vec3.lerp elbow tip t)
            let low t = top t - Vec3.unitY*(0.20-0.085*t)
            tube b parts (top 0.0) (top 1.0) 0.043 orange
            tube b parts (low 0.0) (low 1.0) 0.036 orange
            for bay in 0..2 do
                let t = float bay/3.0
                beam b (low t) (top (t+1.0/6.0)) 0.025 slate
                beam b (top (t+1.0/6.0)) (low (t+1.0/3.0)) 0.025 slate
            beam b (at tip) (Vec3(x,0.40,-0.97)) 0.021 steel
        for point in [|elbow;tip|] do
            roundDrumX b parts (Vec3(1.64,point.Y,point.Z)) 0.084 0.19 iron
        beam b (Vec3(1.64,0.37,0.98)) (Vec3(1.64,0.92,0.37)) 0.018 alloy
        beam b (Vec3(1.64,0.92,0.37)) (Vec3(1.64,0.63,-0.94)) 0.018 alloy
        // Wide magnetic pickup shoe, with two exposed pole faces underneath.
        parts.Add(b, fun () ->
            b.Loft([|rounded 1.64 -1.24 0.23 0.21 0.33; rounded 1.64 -1.16 0.30 0.19 0.43
                     rounded 1.64 -0.85 0.30 0.19 0.43; rounded 1.64 -0.80 0.22 0.22 0.34|],true,true,slate))
        for x in [|1.44;1.84|] do
            b.Box(Vec3(x,0.186,-1.01),Vec3(0.072,0.035,0.19),iron)
            b.Box(Vec3(x,0.30,-1.247),Vec3(0.052,0.024,0.012),amber)
        tube b parts (Vec3(1.64,0.20,0.08)) (Vec3(1.64,0.50,0.16)) 0.064 steel
        tube b parts (Vec3(1.64,0.50,0.16)) (Vec3(1.64,0.71,0.22)) 0.030 alloy
        (b.Build() |> PlayerNormals.finish parts), { Torpedo = torpedoPlates; Flare = flarePlates }

    let cutter () : MeshData = fst (cutterMounted ()) |> lit cutterHull

    // ---------------------------------------------------------------------------------
    //  Lastkahn: hohes Schlepperhaus, sechs Frachtkassetten zwischen schweren Kufen,
    //  Rahmenspanten über dem Laderost und ein breites Maschinenhaus achtern.
    // ---------------------------------------------------------------------------------

    let haulerHull =
        { Engines = ShipHardpoints.playerDrives
          PortLight = Vec3(-1.72, 0.0, 1.66)
          StarboardLight = Vec3(1.72, 0.0, 1.66)
          Beacon = Vec3(-0.26, 0.93, -1.34)
          Retros = pair 1.99 0.02 -1.98
          Shield = pair 1.28 0.455 1.16
          Armour = pair 1.72 0.215 -1.40
          Relay = Vec3(0.0, 0.29, 1.42)
          // Bündig unter den schweren Außenkufen, außerhalb von Lasermodul und Laderost; der
          // Korridor läuft unter dem Rammschuh nach vorn.
          TorpedoMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.72, -0.338, -0.95)) (Vec3(0.0, 0.0, -1.0)) (Vec3(0.0, -1.0, 0.0))
                     (PlayerKit.torpedoSpace PlayerKit.classI) |]
          // Außen über den Düsen auf dem zylindrischen Teil der gepanzerten Wärmetauscher, in
          // einem Feld ohne Kühlrippen vor der hintersten Rippe; der Sockel sitzt in der Wölbung.
          // Leicht außerhalb der Zylinderachse, damit der Bauraum jenseits der Reichweite der
          // Turmläufe (etwa 1,81 m um den Drehpunkt) bleibt.
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.82, 0.41, 1.36)) (Vec3(side * 0.50, 0.45, 0.75)) (Vec3(0.0, 1.0, 0.0))
                     (PlayerKit.flareSpace PlayerKit.classI) |] }

    let private haulerKeel =
        [| -2.45, 0.40, -0.24, 0.16
           -2.20, 0.52, -0.32, 0.30
           -1.08, 0.52, -0.32, 0.30
           -0.90, 0.44, -0.30, 0.26
           0.60, 0.44, -0.30, 0.26
           0.80, 0.26, -0.28, 0.29
           1.72, 0.26, -0.20, 0.29 |]

    /// Lastkahn im Bausatz Klasse I wie der Sperber; Kufen, Kassetten und Wärmetauscher sind gerundet.
    /// Gibt das Mesh mit den Vertexbereichen der Werferplatten zurück (für die Freiraumtests).
    let haulerMounted () : MeshData * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classI
        let torpedoPlates = Array.create haulerHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create haulerHull.FlareMounts.Length (0, 0)
        // Schichtbund-Grün unter Jahren von Schlackestaub; die Kassetten in Rostrot, Senf und Beton.
        let green = MeshColor.rgb 0.085 0.200 0.155
        let petrol = MeshColor.rgb 0.045 0.110 0.115
        let ochre = MeshColor.rgb 0.68 0.43 0.045
        let sand = MeshColor.rgb 0.54 0.48 0.35
        let rust = MeshColor.rgb 0.46 0.130 0.050
        let pale = MeshColor.rgb 0.38 0.42 0.44
        // Bronzefarben bedampfte Scheiben.
        let pane = MeshColor.glass 0.25 0.155 0.070 0.10
        let belly = MeshColor.rgb 0.042 0.052 0.055
        let slateDeck = MeshColor.rgb 0.090 0.105 0.110
        let slowBurn = MeshColor.glow 0.42 0.12 0.03 0.32

        skin b 0.0 (refine haulerKeel [ -1.65; -0.15 ]) kit.Seam kit.Lift (fun s f ->
            if f = 4 then None
            elif lower f then Some belly
            elif s = 0 then Some (worn 4 s f petrol)
            elif s >= 3 && s <= 5 then Some (worn 4 s f petrol)
            else Some (worn 4 s f green))
        // Stumpfer Bug wie bei einer Zugmaschine: Kühlergrill, Rammbügel, zwei runde Scheinwerfer.
        SeriesParts.grille b (Vec3(0.0, 0.0, -2.462)) Vec3.unitX Vec3.unitY (-Vec3.unitZ) 0.205 0.105 6 steel iron rubber
        b.Box(Vec3(0.0, -0.195, -2.475), Vec3(0.44, 0.045, 0.040), rubber)
        hazardBar b (Vec3(-0.40, -0.195, -2.520)) (Vec3(0.40, -0.195, -2.520)) (Vec3(0.050, 0.030, 0.006)) 8
        for x in [| -0.315; 0.315 |] do
            SeriesParts.spotlight b parts (Vec3(x, 0.0, -2.548)) (-Vec3.unitZ) 0.072 0.10 iron white
        for x in [| -0.12; 0.12 |] do
            SeriesParts.pipe b parts [| Vec3(x, -0.19, -2.505); Vec3(x, 0.10, -2.530); Vec3(x, 0.175, -2.46); Vec3(x, 0.20, -2.34) |] 0.020 steel
        tube b parts (Vec3(-0.20, 0.045, -2.527)) (Vec3(0.20, 0.045, -2.527)) 0.018 steel

        // Schlepperhaus: schräge Frontscheibe, Fensterband, Heckscheibe zur Ladung.
        let cab =
            [| -2.23, 0.41, 0.20, 0.42
               -1.96, 0.47, 0.20, 0.68
               -1.60, 0.475, 0.20, 0.69
               -1.25, 0.47, 0.20, 0.68
               -1.07, 0.42, 0.20, 0.50 |]
        dome b parts kit PlayerNormals.roundedSection cab [ 1; 2; 3 ] 0 4 pane petrol
        // Dach mit Sonnenblende, Lichtleiste und der Frachtklasse.
        skin b 0.0 [| -2.06, 0.39, 0.650, 0.690
                      -1.95, 0.45, 0.620, 0.722
                      -1.24, 0.45, 0.620, 0.722
                      -1.15, 0.39, 0.620, 0.680 |] 0.014 0.008 (fun s f ->
            if f = 4 || lower f then None elif s = 1 && f = 0 then Some sand elif s = 0 then Some ochre else Some green)
        SeriesParts.number b [| 3; 2 |] (Vec3(-0.125, 0.731, -1.30)) Vec3.unitX (-Vec3.unitZ) 0.27 0.003 seam
        b.Box(Vec3(0.0, 0.744, -1.84), Vec3(0.30, 0.020, 0.035), iron)
        for x in [| -0.21; -0.07; 0.07; 0.21 |] do
            b.Box(Vec3(x, 0.768, -1.84), Vec3(0.045, 0.008, 0.024), amber)
        // Trittstufen, Haltestangen und zwei Auspuffrohre hinter dem Haus.
        for side in [ -1.0; 1.0 ] do
            let p x y z = Vec3(side * x, y, z)
            tube b parts (p 0.40 0.20 -1.115) (p 0.40 0.66 -1.115) 0.036 alloy
            tube b parts (p 0.40 0.64 -1.115) (p 0.40 0.79 -1.10) 0.026 scorch
            tube b parts (p 0.515 0.24 -1.92) (p 0.515 0.58 -1.88) 0.012 alloy
        beam b (Vec3(-0.26, 0.70, -1.38)) haulerHull.Beacon 0.013 steel
        b.Box(haulerHull.Beacon, Vec3(0.022, 0.022, 0.022), white)
        // Versenkter Lafettensattel: Der Turmflansch ruht bei Y = 0,37 in einer flachen Mulde.
        PlayerKit.saddle b parts kit (Vec3(0.0, 0.37, 0.65)) petrol iron hazard
        SeriesParts.iris b (Vec3(0.0, 0.37, 0.65)) petrol ochre

        // Laderost: Querträger unter den Kassetten, Rahmenspanten zwischen den Buchten.
        for z in [| -1.84; -1.005; -0.175; 0.655 |] do
            b.Box(Vec3(0.0, -0.255, z), Vec3(1.62, 0.055, 0.07), iron)
        // Portal cranes straddle the gaps between container rows. The two trolleys
        // are parked on opposite sides so the centre of each loading bay stays open.
        for z, trolleyX in [| -1.005,-0.84; -0.175,0.84 |] do
            for side in [-1.;1.] do
                let p x y dz = Vec3(side*x,y,z+dz)
                b.Box(p 1.65 0.26 0.0,Vec3(0.12,0.12,0.115),petrol)
                tube b parts (p 1.65 0.21 0.0) (p 1.52 0.72 0.0) 0.070 steel
                tube b parts (p 1.52 0.72 0.0) (p 1.31 0.84 0.0) 0.065 steel
                tube b parts (p 1.59 0.57 0.0) (p 1.18 0.80 0.0) 0.030 alloy
            b.Box(Vec3(0.0,0.81,z),Vec3(1.37,0.06,0.052),iron)
            hazardBar b (Vec3(-1.37,0.867,z)) (Vec3(1.37,0.867,z)) (Vec3(0.1245,0.022,0.067)) 11
            b.Box(Vec3(trolleyX,0.812,z),Vec3(0.17,0.095,0.081),petrol)
            if trolleyX > 0.0 then
                // Das Sichtfenster am Portal zeigt die rote Sperre der Flottenkassette.
                b.Box(Vec3(trolleyX,0.854,z-0.097),Vec3(0.155,0.051,0.026),rubber)
                b.Box(Vec3(trolleyX,0.855,z-0.129),Vec3(0.113,0.019,0.008),portRed)
            roundDrumX b parts (Vec3(trolleyX,0.681,z)) 0.083 0.13 iron
            for x in [-0.098;0.098] do
                beam b (Vec3(trolleyX+x,0.68,z)) (Vec3(trolleyX+x,0.555,z)) 0.014 alloy
            b.Box(Vec3(trolleyX,0.54,z),Vec3(0.13,0.022,0.034),hazard)
        // Maschinenschott hinter der letzten Bucht.
        b.Box(Vec3(0.0, 0.03, 0.71), Vec3(1.50, 0.335, 0.05), petrol)

        // Eine der Kassetten trägt noch das Karmin der AETHER-Flotte: beschlagnahmt oder gestohlen.
        let seized = MeshColor.rgb 0.46 0.022 0.045
        let paints = [| rust; ochre; pale; seized; sand; rust |]
        // Registermarke auf dem Rückgrat zwischen den Kassettenreihen.
        sinMark b (Vec3(-0.21, 0.276, -0.84)) (Vec3(-0.21, 0.276, -0.06)) (Vec3(0.21, 0.276, -0.06)) (Vec3(0.21, 0.276, -0.84))
            (Vec3(0.0, 0.0, -0.45)) 0.004
        for side, engine, gun in sides do
            let p x y z = Vec3(side * x, y, z)
            let mountIndex = if side < 0.0 then 0 else 1
            // Schwere Außenkufe mit Rammschuh, Fendern und Bremsdüse; breite gewölbte Schultern
            // laufen weich in das schmale ebene Deck aus.
            let rail =
                [| -2.47, 0.11, -0.20, -0.02
                   -2.16, 0.22, -0.32, 0.20
                   1.15, 0.22, -0.32, 0.20
                   1.62, 0.16, -0.23, 0.10 |]
            widePlating b (side * 1.72) (refine rail [ -0.98; -0.15; 0.68 ]) kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s = 0 then Some ochre
                else Some (worn 6 s f green))
            belt b (side * 1.72) side rail [ -2.10; -0.98; 1.10 ] 0.035 0.065 ochre
            tube b parts (p 1.95 -0.07 -2.0) (p 1.95 -0.07 0.9) 0.028 rubber
            for z in [| -1.55; -0.55; 0.45 |] do
                b.Box(p 1.965 -0.07 z, Vec3(0.03, 0.045, 0.08), rubber)
            PlayerKit.retro b parts kit (p 1.99 0.02 -1.98) steel
            b.Box(p 1.72 -0.02 1.628, Vec3(0.13, 0.06, 0.012), rubber)
            b.Box(p 1.72 0.0 1.645, Vec3(0.07, 0.03, 0.008), (if side < 0.0 then portRed else starGreen))

            // Frachtkassetten: gesickte Flanken, dunkle Stirnrahmen, Hubösen, Etikett. Die
            // Kästen sind über gewölbte Kanten gezogen; der Deckel bleibt eben für die Ladung.
            for bay in 0 .. 2 do
                let z = -1.42 + 0.83 * float bay
                let x = side * 1.00
                let paint = paints.[(bay * 2 + (if side < 0.0 then 0 else 1) + bay / 2) % paints.Length]
                let frame dz width low high = rounded x (z + dz) width low high
                b.Box(Vec3(x, -0.085, z), Vec3(0.17, 0.14, 0.37), iron)
                parts.Add(b, fun () ->
                    b.Loft([| frame -0.38 0.35 0.055 0.42; frame -0.32 0.39 0.045 0.465
                              frame 0.32 0.39 0.045 0.465; frame 0.38 0.35 0.055 0.42 |], true, true, paint))
                for dz in [| -0.335; 0.335 |] do
                    parts.Add(b, fun () ->
                        b.Loft([| frame (dz - 0.03) 0.40 0.036 0.474; frame (dz + 0.03) 0.40 0.036 0.474 |], true, true, iron))
                for dx in [| -0.20; -0.07; 0.07; 0.20 |] do
                    b.Box(Vec3(x + dx, 0.468, z), Vec3(0.028, 0.012, 0.26), paint)
                for dz in [| -0.20; -0.10; 0.0; 0.10; 0.20 |] do
                    b.Box(p 1.396 0.255 (z + dz), Vec3(0.012, 0.085, 0.022), paint)
                b.Box(p 1.404 0.30 (z + 0.15), Vec3(0.008, 0.04, 0.07), sand)
                // Eckbeschläge wie an einem Seecontainer.
                for dx in [| -0.355; 0.355 |] do
                    for dz in [| -0.335; 0.335 |] do
                        b.Box(Vec3(x + dx, 0.452, z + dz), Vec3(0.050, 0.030, 0.046), steel)
                // Der Flottenverschluss greift über die karminrote Kassette. Auch beladen
                // bleiben die gekreuzten Riegel und die rote Plombe an der Flanke sichtbar.
                if bay = 1 && side > 0.0 then
                    for dz in [ -0.23; 0.23 ] do
                        b.Box(p 1.0 0.483 (z+dz), Vec3(0.32,0.010,0.043), bare)
                        beam b (p 1.31 0.482 (z+dz)) (p 1.408 0.355 (z+dz)) 0.045 bare
                        beam b (p 1.408 0.355 (z+dz)) (p 1.415 0.115 (z-dz)) 0.038 steel
                    b.Box(p 1.427 0.235 z, Vec3(0.028,0.076,0.083), iron)
                    b.Box(p 1.462 0.235 z, Vec3(0.012,0.051,0.051), strike)
            // Runde Laserlafette unter der vorderen Kassette; eine schmale Wiege trägt den
            // Mantel bis an den Kassettenboden, die Spannringe tragen das Ocker der Kufennase.
            PlayerKit.gun b parts kit gun petrol steel ochre
            let cradle z w = rounded gun.X z w -0.076 0.045
            parts.Add(b, fun () ->
                b.Loft([| cradle -0.90 0.014; cradle -0.82 0.040; cradle -0.38 0.040; cradle -0.30 0.014 |], true, true, petrol))

            // Maschinenhaus: Schulter mit Radiator, runder Maschinenblock, große Düse.
            let shoulder =
                [| 0.68, 0.30, -0.26, 0.30
                   0.86, 0.40, -0.32, 0.44
                   1.46, 0.40, -0.32, 0.44
                   1.66, 0.32, -0.24, 0.30 |]
            skin b (side * 1.28) shoulder kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s = 1 && f = 0 then Some slateDeck
                else Some (worn 7 s (f + int side) green))
            // Kühler im Dach des Maschinenhauses: Zwischen den Lamellen glimmt es.
            SeriesParts.grille b (p 1.28 0.449 1.16) Vec3.unitX Vec3.unitZ Vec3.unitY 0.215 0.235 9 ochre steel slowBurn
            for i in 0 .. 4 do
                b.Box(p 1.692 0.06 (0.92 + 0.12 * float i), Vec3(0.012, 0.15, 0.03), iron)
            b.Box(p 1.686 0.06 1.16, Vec3(0.006, 0.11, 0.27), ember)
            b.Box(p 1.28 0.025 1.650, Vec3(0.29, 0.125, 0.05), rust)
            b.Box(p 1.28 0.03 1.705, Vec3(0.24, 0.075, 0.012), rubber)
            for x in [| 1.17; 1.39 |] do
                b.Box(p x 0.03 1.724, Vec3(0.076, 0.033, 0.008), amber)
            // Armoured heat exchanger outside each drive, with fins visible from astern. Between
            // the forward fins and the last one a bare field carries the decoy cassette.
            let cooler = p 1.78 0.16 1.21
            let hoop dz r = oval 16 cooler.X cooler.Y (cooler.Z+dz) r r
            parts.Add(b, fun () ->
                b.Loft([|hoop -0.48 0.15;hoop -0.35 0.22;hoop 0.32 0.22;hoop 0.46 0.15|],true,true,petrol))
            for dz in [-0.28;-0.17;-0.06;0.30] do
                parts.Add(b, fun () -> b.Loft([|hoop dz 0.24;hoop (dz+0.037) 0.24|],true,true,steel))
            parts.Add(b, fun () -> b.Loft([|hoop 0.36 0.19;hoop 0.45 0.165|],false,true,ochre))
            b.Box(p 1.78 0.16 1.68,Vec3(0.068,0.032,0.014),ember)
            parts.Add(b, fun () ->
                engineBlock b engine [| 0.74, 0.30; 0.92, 0.37; 1.64, 0.37; 1.72, 0.29 |] iron [ 1.02; 1.50 ] alloy)
            let _, radius = haulerHull.Engines.[mountIndex]
            SeriesParts.drive b parts engine radius steel

            // Verschlossene Werferplatten: Torpedo bündig unter der Kufe, Täuschkörper auf dem
            // Wärmetauscher. Der Sockel reicht an allen Kanten unter die Zylinderwölbung (bis
            // Y = 0,317; die Wölbung liegt unter der Platte überall über 0,32 m), sodass keine
            // Ecke über der runden Kontur schwebt.
            torpedoPlates.[mountIndex] <- PlayerKit.torpedoPlate b kit haulerHull.TorpedoMounts.[mountIndex]
            flarePlates.[mountIndex] <- PlayerKit.flareCassette b kit haulerHull.FlareMounts.[mountIndex] 0.075
        (b.Build() |> PlayerNormals.finish parts), { Torpedo = torpedoPlates; Flare = flarePlates }

    let hauler () : MeshData = fst (haulerMounted ()) |> lit haulerHull

    // ---------------------------------------------------------------------------------
    //  Sperber: Nadelbug, lange Kanzel, geknickte Pfeilflügel mit Randschienen und zwei
    //  ausgestellte Flossen. Geschützgrau über fast schwarzem Deck, rote Schwingen und Flossenköpfe.
    //  Musterbau des Bausatzes (PlayerKit, Klasse I): gewölbte Schultern an Rumpf, Kanzel und
    //  Gondeln, runde Düsen, Lafetten und Bremsdüsen, versenkter Lafettensattel und
    //  verschlossene Werferplatten unter dem Flügelknick und auf den hinteren Außenflügeln.
    // ---------------------------------------------------------------------------------

    let sparrowHull =
        { Engines = ShipHardpoints.playerDrives
          PortLight = Vec3(-2.04, 0.05, 0.80)
          StarboardLight = Vec3(2.04, 0.05, 0.80)
          Beacon = Vec3(0.0, 0.36, -0.20)
          Retros = pair 1.05 0.03 -0.60
          Shield = pair 0.64 0.258 1.40
          Armour = pair 0.64 0.258 -0.02
          Relay = Vec3(0.0, 0.29, 1.47)
          // Unter dem Flügelknick, außerhalb der Laserlafette und ihres Ausbaumoduls: Der Korridor
          // nach vorn läuft unter der Flügelvorderkante frei.
          TorpedoMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.70, -0.10, 0.95)) (Vec3(0.0, 0.0, -1.0)) (Vec3(0.0, -1.0, 0.0))
                     (PlayerKit.torpedoSpace PlayerKit.classI) |]
          // Hintere Außenflügel, hinter dem Frachtplatz: außerhalb der Reichweite der
          // Turmläufe (der Mündungsring reicht einschließlich Laufradius etwa 1,81 m um den Drehpunkt), frei von der Flosse
          // und von oben wie von achtern zu sehen. Die Platte folgt der Flügelwölbung nach außen;
          // der Ausstoß geht nach achtern-außen-oben über die Randschiene hinweg.
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.86, 0.085, 1.40)) (Vec3(side * 0.50, 0.45, 0.75)) (Vec3(side * -0.18, 1.0, 0.20))
                     (PlayerKit.flareSpace PlayerKit.classI) |] }

    let private sparrowKeel =
        [| -2.50, 0.035, -0.045, 0.015
           -2.05, 0.15, -0.11, 0.09
           -1.55, 0.24, -0.16, 0.17
           -0.60, 0.33, -0.20, 0.27
           0.10, 0.36, -0.22, 0.30
           1.17, 0.32, -0.20, 0.29
           1.76, 0.30, -0.14, 0.29 |]

    /// Sperber mit den Vertexbereichen seiner Montageplatten (für die Freiraumtests).
    let sparrowMounted () : MeshData * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classI
        let torpedoPlates = Array.create sparrowHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create sparrowHull.FlareMounts.Length (0, 0)
        // Geschützgrau über fast schwarzem Deck, Schwinge und Flossenköpfe in Signalrot.
        let silver = MeshColor.rgb 0.225 0.240 0.258
        let slate = MeshColor.rgb 0.052 0.062 0.078
        let red = MeshColor.rgb 0.60 0.050 0.030
        let crimson = MeshColor.rgb 0.40 0.034 0.030
        let belly = MeshColor.rgb 0.060 0.068 0.080
        let chalk = MeshColor.rgb 0.56 0.56 0.53
        // Goldbedampfte Kanzel; dahinter schimmert etwas Kabinenlicht.
        let visor = MeshColor.glass 0.40 0.21 0.05 0.10
        let rounded x z w bottom top = (PlayerNormals.roundedSection x z w bottom top).Points

        skin b 0.0 (refine sparrowKeel [ -1.10; 0.62 ]) kit.Seam kit.Lift (fun s f ->
            if f = 4 then None
            elif lower f then Some belly
            elif f = 0 && s >= 2 then Some (worn 8 s f slate)
            else Some (worn 8 s f silver))
        // Roter Nadelbug, rund ausgeformt, mit Staurohr.
        parts.Add(b, fun () ->
            b.Loft([| rounded 0.0 -2.50 0.026 -0.043 0.014; rounded 0.0 -2.40 0.070 -0.070 0.044
                      rounded 0.0 -2.24 0.118 -0.094 0.076; rounded 0.0 -2.14 0.141 -0.107 0.092 |], true, true, red))
        tube b parts (Vec3(0.0, -0.016, -2.42)) (Vec3(0.0, -0.016, -2.555)) 0.009 steel
        // Tropfenkanzel aus einem Stück; der Pilot sitzt bei Z = -1.30.
        let canopy =
            [| -1.84, 0.075, 0.09, 0.128
               -1.62, 0.158, 0.11, 0.285
               -1.32, 0.222, 0.14, 0.425
               -0.96, 0.250, 0.16, 0.500
               -0.60, 0.236, 0.19, 0.462
               -0.28, 0.190, 0.21, 0.360 |]
        dome b parts kit PlayerNormals.wideSection canopy [ 2; 4 ] 0 4 visor slate
        // Rückenwulst hinter der Kanzel läuft bis an den Lafettensattel aus.
        let spine z w bottom top = (PlayerNormals.wideSection 0.0 z w bottom top).Points
        parts.Add(b, fun () ->
            b.Loft([| spine -0.60 0.243 0.19 0.470; spine -0.44 0.232 0.20 0.445; spine -0.22 0.205 0.20 0.392
                      spine 0.04 0.175 0.20 0.328 |], true, true, silver))
        for z, w, y in [ -0.40, 0.10, 0.4365; -0.31, 0.095, 0.4145; -0.22, 0.090, 0.3925 ] do
            b.Box(Vec3(0.0, y, z), Vec3(w, 0.008, 0.024), rubber)
        b.Box(sparrowHull.Beacon + Vec3(0.0, 0.035, 0.06), Vec3(0.018, 0.018, 0.030), white)
        // Versenkter Lafettensattel: Der Turmflansch ruht bei Y = 0,37 in einer flachen Mulde.
        PlayerKit.saddle b parts kit (Vec3(0.0, 0.37, 0.65)) silver slate hazard
        SeriesParts.iris b (Vec3(0.0, 0.37, 0.65)) silver red
        // Flaches Heck zwischen den Düsen mit rotem Schlusslicht, davor die Frachtklasse.
        parts.Add(b, fun () ->
            b.Loft([| rounded 0.0 1.70 0.272 -0.115 0.268; rounded 0.0 1.84 0.235 -0.060 0.205
                      rounded 0.0 1.97 0.185 0.010 0.130 |], true, true, slate))
        b.Box(Vec3(0.0, 0.070, 1.972), Vec3(0.140, 0.030, 0.008), rubber)
        b.Box(Vec3(0.0, 0.070, 1.981), Vec3(0.120, 0.012, 0.006), portRed)
        SeriesParts.number b [| 0; 8 |] (Vec3(-0.110, 0.30, 1.655)) Vec3.unitX (-Vec3.unitZ) 0.16 0.003 chalk

        for side, engine, gun in sides do
            let p x y z = Vec3(side * x, y, z)
            let mountIndex = if side < 0.0 then 0 else 1
            // Fünf Profile definieren Knick, Wölbung und eine tordierte Flügelspitze.
            let wingSection x y front rear thickness =
                let chord = rear - front
                [| p x y front; p x (y + thickness) (front + chord * 0.26)
                   p x (y + thickness * 0.55) (front + chord * 0.73); p x y rear
                   p x (y - thickness * 0.78) (front + chord * 0.43) |]
            let sections =
                [| wingSection 0.29 -0.006 -1.36 1.43 0.15
                   wingSection 0.99 -0.018 -0.66 1.46 0.11
                   wingSection 1.60 -0.028 0.43 1.53 0.078
                   wingSection 1.80 -0.011 0.62 1.58 0.059
                   wingSection 2.06 0.044 0.95 1.71 0.030 |]
            for span in 0 .. sections.Length - 2 do
                let inner = sections.[span]
                let outer = sections.[span + 1]
                let inside = (Array.reduce (+) inner + Array.reduce (+) outer) / 10.0
                for face in 0 .. inner.Length - 1 do
                    let next = (face + 1) % inner.Length
                    let quad = [| inner.[face]; inner.[next]; outer.[next]; outer.[face] |]
                    match face with
                    | 0 ->
                        // Vorderkante: blankes Blech innen, rote Nase außen.
                        b.PolygonOutward(quad, inside, seam)
                        quadPanel b quad inside 0.014 0.006 chipped (if span >= 2 then red else slate)
                    | 1 | 2 ->
                        // Graues Feld mit eingesetzter roter Schwinge und dunklen Rudern.
                        b.PolygonOutward(quad, inside, seam)
                        let paint = if face = 1 then worn 9 span (face + int side) silver elif span >= 2 then crimson else slate
                        quadPanel b quad inside 0.018 0.008 chipped paint
                        if face = 1 then
                            let stripes = [| 0.30,0.74; 0.23,0.62; 0.14,0.45; 0.11,0.32; 0.09,0.15 |]
                            let a,c = stripes.[span]
                            let d,e = stripes.[span+1]
                            let feather (r: Vec3[]) t = Vec3.lerp r.[1] r.[2] t + Vec3.unitY*0.014
                            b.PolygonOutward([| feather inner a; feather outer d; feather outer e; feather inner c |],
                                             inside,red)
                            // Weiße Begleitlinie hinter der Schwinge.
                            b.PolygonOutward([| feather inner (c+0.025); feather outer (e+0.025)
                                                feather outer (e+0.055); feather inner (c+0.055) |], inside, chalk)
                            if span = 1 then
                                // Registermarke hinter der roten Schwinge.
                                let at ts tc = Vec3.lerp (Vec3.lerp inner.[1] inner.[2] tc) (Vec3.lerp outer.[1] outer.[2] tc) ts
                                sinMark b (at 0.14 0.93) (at 0.90 0.93) (at 0.90 0.72) (at 0.14 0.72) inside 0.013
                    | _ -> b.PolygonOutward(quad, inside, belly)
                if span = sections.Length - 2 then b.PolygonOutward(outer, inside, crimson)
            // Runde Randschiene mit Positionslicht vorn und Hecklicht.
            let rail z r = oval 10 (side * 2.04) 0.05 z r r
            parts.Add(b, fun () ->
                b.Loft([| rail 0.86 0.024; rail 0.90 0.034; rail 1.50 0.034; rail 1.56 0.026 |], true, true, slate))
            b.Loft([| oval 6 (side * 2.04) 0.05 0.80 0.012 0.012; oval 6 (side * 2.04) 0.05 0.87 0.05 0.05 |], true, true,
                   (if side < 0.0 then portRed else starGreen))
            b.Box(p 2.04 0.05 1.57, Vec3(0.022, 0.022, 0.012), white)
            // Rote Wangen vom Bug bis zur Tragflächenwurzel, darüber ein Schlitz für die Grenzschicht.
            panel b
                [| p 0.105 0.04 -2.10; p 0.28 0.085 -1.63; p 0.60 0.095 -0.88
                   p 0.40 0.165 -0.92; p 0.245 0.18 -1.40 |] Vec3.unitY 0.014 crimson chipped
            // Abgesetzter Vorflügel am Kanzelfuß. Zwischen seiner Spitze und dem Hauptflügel bleibt Luft.
            let canard = [| p 0.18 0.055 -1.94; p 0.91 0.010 -1.41
                            p 0.96 0.006 -1.12; p 0.27 0.067 -1.29 |]
            b.Slab(canard,[| 0.055; 0.019; 0.017; 0.057 |],Vec3.unitY,slate)
            panel b [| p 0.23 0.112 -1.86; p 0.90 0.033 -1.39; p 0.93 0.030 -1.18; p 0.32 0.120 -1.32 |]
                Vec3.unitY 0.010 silver chipped
            tube b parts (p 0.19 0.057 -1.95) (p 0.915 0.011 -1.415) 0.011 steel
            // Runde Laserlafette unter dem Flügel, Mündung vor der Nasenkante; eine schmale
            // Wiege trägt den Mantel bis in die Flügelunterseite.
            PlayerKit.gun b parts kit gun slate steel crimson
            let cradle z w = rounded gun.X z w -0.076 0.0
            parts.Add(b, fun () ->
                b.Loft([| cradle -0.24 0.014; cradle -0.14 0.040; cradle 0.32 0.040; cradle 0.46 0.014 |], true, true, slate))

            // Triebwerksgondel mit gewölbten Schultern: gepanzerter Einlauf, Wartungsklappe,
            // stählerne Heckplatten vor der runden Düse.
            let duct =
                [| -0.46, 0.27, -0.22, 0.24
                   0.30, 0.31, -0.27, 0.25
                   1.50, 0.31, -0.27, 0.25
                   1.72, 0.28, -0.23, 0.22 |]
            skin b engine.X (refine duct [ -0.08; 0.95 ]) kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s >= 4 then Some red
                elif f = 0 && s <= 2 then Some slate
                elif flank f && s = 0 then Some crimson
                else Some (worn 10 s (f + int side) silver))
            // Offener Einlauf mit gepfeilter Lippe; oben ragt sie weiter vor als unten.
            let lip =
                rounded engine.X -0.80 0.232 -0.180 0.205
                |> Array.map (fun q -> Vec3(q.X, q.Y, q.Z - 0.42 * (q.Y - 0.01)))
            parts.Add(b, fun () ->
                b.Loft([| lip; rounded engine.X -0.60 0.258 -0.208 0.230; rounded engine.X -0.45 0.277 -0.227 0.247 |], false, true, crimson))
            SeriesParts.intake b parts lip 0.26 steel
            for k in [ 0.0; 0.045; 0.090 ] do
                b.Box(p 0.62 0.2625 (-0.36 + k), Vec3(0.13, 0.004, 0.012), rubber)
            PlayerKit.hatch b parts kit (p 0.76 0.26 0.68) Vec3.unitY Vec3.unitZ 0.065 0.20 (worn 10 7 (int side) silver) slate
            PlayerKit.retro b parts kit (p 1.05 0.03 -0.60) steel
            let _, radius = sparrowHull.Engines.[mountIndex]
            SeriesParts.drive b parts engine radius steel

            // Verschlossene Werferplatten: Torpedo unter dem Flügelknick an einem schlanken
            // Pylon, Täuschkörper auf dem hinteren Außenflügel; der Sockel reicht in den Flügel.
            let torpedo = sparrowHull.TorpedoMounts.[mountIndex]
            torpedoPlates.[mountIndex] <- PlayerKit.torpedoPlate b kit torpedo
            let pylon z w = rounded torpedo.Position.X z w -0.088 -0.030
            parts.Add(b, fun () ->
                b.Loft([| pylon 0.70 0.012; pylon 0.77 0.036; pylon 1.13 0.036; pylon 1.20 0.012 |], true, true, slate))
            flarePlates.[mountIndex] <- PlayerKit.flareCassette b kit sparrowHull.FlareMounts.[mountIndex] 0.022

            // Ausgestellte Doppelflossen: Schieferfuß, helles Feld, roter Kopf mit Hecklicht.
            let finRootFront, finRootRear = p 0.97 0.056 0.20, p 0.99 0.06 1.42
            let finTopFront, finTopRear = p 1.31 0.78 1.18, p 1.49 0.85 1.74
            let finBand low high color =
                let at t a c = Vec3.lerp a c t
                b.Slab([| at low finRootFront finTopFront; at low finRootRear finTopRear
                          at high finRootRear finTopRear; at high finRootFront finTopFront |],
                       [| 0.034 - 0.017 * low; 0.034 - 0.017 * low
                          0.034 - 0.017 * high; 0.034 - 0.017 * high |], Vec3.unitX, color)
            finBand 0.0 0.20 slate
            finBand 0.20 0.60 silver
            finBand 0.60 0.635 chalk
            finBand 0.635 1.0 red
            tube b parts (Vec3.lerp finRootFront finTopFront 0.02) (Vec3.lerp finRootFront finTopFront 0.985) 0.019 steel
            let skinAt along height =
                let front = Vec3.lerp finRootFront finTopFront height
                let rear = Vec3.lerp finRootRear finTopRear height
                Vec3.lerp front rear along + p (0.0365 - 0.017 * height) 0.0 0.0
            // Ruderspalt und Kennzahl auf der Außenseite; innen nur der Spalt.
            for face in [ 0.0; 1.0 ] do
                let shift = p (face * -(0.075 - 0.034 * 0.3)) 0.0 0.0
                let q along height = skinAt along height + shift
                b.PolygonOutward([| q 0.745 0.05; q 0.765 0.05; q 0.765 0.97; q 0.745 0.97 |],
                                 Vec3.lerp finRootFront finTopRear 0.5, rubber)
            let fore, aft = skinAt 0.10 0.27, skinAt 0.72 0.27
            if side > 0.0 then numberOn b [| 0; 8 |] aft fore (skinAt 0.4 0.6) 0.165 0.003 chalk
            else numberOn b [| 0; 8 |] fore aft (skinAt 0.4 0.6) 0.165 0.003 chalk
            b.Box(p 1.49 0.845 1.748, Vec3(0.014, 0.022, 0.012), white)
        (b.Build() |> PlayerNormals.finish parts), { Torpedo = torpedoPlates; Flare = flarePlates }

    let sparrow () : MeshData = fst (sparrowMounted ()) |> lit sparrowHull

    // ---------------------------------------------------------------------------------
    //  Kepler-Bomber: dicker Buckelrumpf, breite Tragfläche mit zwei offenen Torpedowiegen,
    //  schwere Gondeln und hohe Außenflossen. Werftfarben dunkles Petrol, graue Keramik und stumpfes Warngelb.
    // ---------------------------------------------------------------------------------

    let bomberHull =
        { Engines = ShipHardpoints.playerDrives
          PortLight = Vec3(-2.52, 0.10, 1.05)
          StarboardLight = Vec3(2.52, 0.10, 1.05)
          Beacon = Vec3(0.0, 0.56, 1.02)
          Retros = pair 1.45 0.09 -0.88
          Shield = [||]
          Armour = [||]
          Relay = Vec3.zero
          // Die Torpedoplätze sind die beiden Außenschienen: Längs- und Querlage kommen
          // unverändert aus ShipHardpoints.bomberRails, die Platte sitzt in der Wiege 0,265 m
          // unter der Schienenachse: Platte und Klauen bleiben unter dem geladenen Torpedo
          // (Halbmesser bis 0,223 m). Der Bauraum liegt im Torpedo, der Korridor läuft über dem
          // vorderen Wiegensattel nach vorn.
          TorpedoMounts =
            ShipHardpoints.bomberRails |> Array.map (fun rail ->
                PlayerKit.mount (rail - Vec3.unitY * 0.265) (Vec3(0.0, 0.0, -1.0)) Vec3.unitY
                    (PlayerKit.torpedoSpace PlayerKit.classI))
          // Achtern auf dem Deck der Motorschultern hinter der Werftnummer; das Deck fällt nach
          // hinten ab, die Kassette liegt parallel dazu. Ausstoß nach achtern-außen-oben.
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 0.68, 0.683, 1.15)) (Vec3(side * 0.50, 0.45, 0.75)) (Vec3(0.0, 0.992, 0.126))
                     (PlayerKit.flareSpace PlayerKit.classI) |] }

    let private bomberKeel =
        [| -2.88, 0.18, -0.12, 0.10
           -2.30, 0.46, -0.30, 0.28
           -0.80, 0.62, -0.44, 0.44
           0.85, 0.58, -0.40, 0.44
           1.55, 0.34, -0.24, 0.30 |]

    /// Kepler-Bomber im Bausatz Klasse I wie die Serienschiffe: gewölbte Schultern an Rumpf,
    /// Kanzel, Gondeln und Motorschultern, runde Düsen, Lafetten und Bremsdüsen. Gibt das Mesh
    /// mit den Vertexbereichen der Werferplatten zurück (für die Freiraumtests).
    let bomberMounted () : MeshData * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classI
        let torpedoPlates = Array.create bomberHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create bomberHull.FlareMounts.Length (0, 0)
        let teal = MeshColor.rgb 0.05 0.15 0.16
        let ceramic = MeshColor.rgb 0.43 0.42 0.37
        let yellow = MeshColor.rgb 0.62 0.39 0.05
        let frame = MeshColor.rgb 0.045 0.06 0.07
        let belly = MeshColor.rgb 0.04 0.05 0.055

        roundPlating b 0.0 (refine bomberKeel [ -1.55; 0.0 ]) kit.Seam kit.Lift (fun s f ->
            if f = 4 then None
            elif lower f then Some belly
            elif s <= 1 then Some (worn 11 s f ceramic)
            elif flank f && s = 2 then Some yellow
            else Some (worn 11 s f teal))
        parts.Add(b, fun () ->
            b.Loft([| rounded 0.0 -2.90 0.17 -0.115 0.095; rounded 0.0 -2.74 0.26 -0.165 0.145 |], true, true, frame))
        // Gerahmte Bomberkanzel; der Pilot sitzt bei Z = -1.30. Zwei Bögen des Bausatzes fassen das Glas.
        let canopy =
            [| -2.36, 0.29, 0.19, 0.32
               -1.78, 0.43, 0.26, 0.69
               -1.03, 0.45, 0.30, 0.75
               -0.45, 0.28, 0.32, 0.44 |]
        roundPlating b 0.0 canopy 0.020 0.008 (fun s f ->
            if lower f || f = 4 then None
            elif s = 1 && f = 0 then Some teal
            elif s = 2 then Some (worn 12 s f teal)
            else Some glass)
        canopyArches b parts kit canopy [ 1; 2 ] frame
        // Unter der vorgezogenen Kanzel sitzt die verglaste Bauchkapsel des Beobachters.
        roundPlating b 0.0 [| -2.69,0.16,-0.24,-0.06; -2.29,0.32,-0.59,-0.11
                              -1.78,0.33,-0.62,-0.22; -1.41,0.23,-0.43,-0.26 |] 0.018 0.010 (fun s f ->
            if s = 0 && (lower f || f = 4) then Some glass
            elif s = 1 && flank f then Some glass
            elif f = 4 then Some steel
            else Some ceramic)
        // Der heiße Wärmetauscher liegt zwischen den Gondeln im Blick der Verfolgerkamera.
        b.Box(Vec3(0.0, 0.43, 0.25), Vec3(0.30, 0.035, 0.64), frame)
        b.Box(Vec3(0.0, 0.468, 0.25), Vec3(0.22, 0.006, 0.56), ember)
        for i in 0 .. 5 do
            b.Box(Vec3(0.0, 0.48, 0.75 - float i * 0.20), Vec3(0.26, 0.032, 0.038), alloy)
        // Eine Hälfte des Hitzeschilds fehlt. Am freien Rand stehen noch die leeren Scharniere.
        panel b [| Vec3(-0.32,0.51,-0.29); Vec3(-0.04,0.54,-0.19); Vec3(-0.04,0.54,0.79)
                   Vec3(-0.30,0.51,0.69) |] Vec3.unitY 0.026 scorch iron
        for z in [ -0.20; 0.66 ] do
            roundDrumX b parts (Vec3(0.24,0.52,z)) 0.043 0.082 bare
        beam b (Vec3(0.0, 0.44, 0.98)) bomberHull.Beacon 0.014 steel
        b.Box(bomberHull.Beacon, Vec3(0.022, 0.022, 0.022), white)

        for rail in ShipHardpoints.bomberRails do
            let side = if rail.X < 0.0 then -1.0 else 1.0
            let idx = if side < 0.0 then 0 else 1
            let p x y z = Vec3(side * x, y, z)
            // Stirnpanzer an den Kanzelwangen; dahinter bleiben die seitlichen Fenster sichtbar.
            let cheek x z w lo hi = rounded (side*x) z w lo hi
            parts.Add(b, fun () ->
                b.Loft([| cheek 0.24 -2.52 0.12 -0.20 0.13; cheek 0.43 -2.15 0.20 -0.22 0.25
                          cheek 0.52 -1.55 0.22 -0.24 0.34; cheek 0.51 -1.14 0.14 -0.21 0.24 |],true,true,ceramic))
            beam b (p 0.57 0.18 -2.13) (p 0.71 0.22 -1.56) 0.034 yellow
            // Gepfeilte Haupttragfläche; um die Glocken bleibt Durchblick.
            b.Slab([| p 0.38 0.10 -1.90; p 2.39 0.04 0.05; p 2.54 0.05 1.23; p 0.41 0.10 0.57 |],
                   Array.create 4 0.11, Vec3.unitY, frame)
            panel b [| p 0.50 0.21 -1.66; p 1.16 0.19 -1.02; p 1.16 0.19 0.72; p 0.50 0.21 0.52 |]
                Vec3.unitY 0.035 teal frame
            panel b [| p 1.22 0.188 -0.96; p 1.84 0.168 -0.36; p 1.84 0.168 0.93; p 1.22 0.188 0.74 |]
                Vec3.unitY 0.030 steel frame
            panel b [| p 1.90 0.166 -0.30; p 2.30 0.154 0.10; p 2.30 0.154 0.80; p 1.90 0.166 0.68 |]
                Vec3.unitY 0.035 teal frame
            panel b [| p 1.90 0.166 0.74; p 2.30 0.154 0.86; p 2.42 0.154 1.14; p 1.90 0.166 0.98 |]
                Vec3.unitY 0.030 ceramic frame
            // Breiter, nach unten gekröpfter Randträger neben der abnehmbaren Außenlast. Die gelbe
            // Bugkappe läuft in drei Spanten als gewölbte Spitze aus statt als gerader Kegel.
            let sponson = [| -0.94,0.12,-0.26,0.03; -0.84,0.172,-0.315,0.108; -0.72,0.212,-0.358,0.168
                             -0.58,0.23,-0.38,0.20
                             0.10,0.28,-0.43,0.27; 0.72,0.27,-0.38,0.24; 1.37,0.19,-0.25,0.12 |]
            roundPlating b (side*2.14) sponson kit.Seam kit.Lift (fun s f ->
                if s <= 2 then Some yellow
                elif lower f || f = 4 then Some steel
                elif s = 4 && f = 0 then Some ceramic
                else Some teal)
            // Warngelbe Flügelspitze mit Positionslicht.
            b.Box(p 2.50 0.07 0.72, Vec3(0.035, 0.08, 0.50), yellow)
            b.Box(p 2.535 0.10 1.05, Vec3(0.012, 0.035, 0.07), (if side < 0.0 then portRed else starGreen))
            // Hohe Außenflosse
            b.Slab([| p 1.97 0.16 0.42; p 2.18 0.77 0.98; p 2.23 0.88 1.52; p 2.03 0.12 1.25 |],
                   [| 0.09; 0.045; 0.035; 0.085 |], Vec3.unitX, teal)
            beam b (p 2.18 0.77 0.98) (p 2.23 0.88 1.52) 0.034 yellow
            b.Box(p 2.235 0.86 1.555, Vec3(0.014, 0.03, 0.012), white)
            // Die feste Abschusswiege bleibt sichtbar, wenn ihr Torpedo weg ist. Die Holme stehen
            // neben dem Torpedo, die Sättel vor und hinter ihm; dazwischen liegt die verschlossene
            // Montageplatte des Bausatzes auf einem runden Rücken.
            for x in [| 1.36; 1.70 |] do
                beam b (p x 0.31 -0.72) (p x 0.31 0.98) 0.043 alloy
                for z in [| -0.55; 0.12; 0.80 |] do
                    b.Box(p x 0.235 z, Vec3(0.035, 0.05, 0.05), frame)
            // Die Sättel liegen unter dem Korridor; der Rücken endet unter der abgesenkten Platte.
            for z in [| -0.55; 0.72 |] do
                b.Box(p 1.53 0.215 z, Vec3(0.20, 0.035, 0.06), yellow)
            torpedoPlates.[idx] <- PlayerKit.torpedoPlate b kit bomberHull.TorpedoMounts.[idx]
            let spine z w = rounded rail.X z w 0.17 0.262
            parts.Add(b, fun () ->
                b.Loft([| spine -0.32 0.020; spine -0.26 0.050; spine 0.46 0.050; spine 0.52 0.020 |], true, true, frame))
            hazardBar b (p 1.26 0.222 -0.80) (p 1.80 0.205 -0.30) (Vec3(0.05, 0.004, 0.05)) 5

            let engine = if side < 0.0 then ShipHardpoints.playerEngineLeft else ShipHardpoints.playerEngineRight
            let pod =
                [| -0.96, 0.21, -0.13, 0.20
                   -0.38, 0.39, -0.31, 0.40
                   1.22, 0.39, -0.33, 0.43
                   1.65, 0.31, -0.29, 0.30 |]
            roundPlating b engine.X (refine pod [ 0.30; 0.80 ]) kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s = 0 then Some frame
                elif s = 3 then Some teal
                elif s = 4 then Some steel
                else Some (worn 13 s (f + int side) ceramic))
            // Hohe Motorschultern flankieren den offenen Wärmetauscher.
            // Die zurückversetzten Lüftungsschlitze sind aus der Verfolgerkamera sichtbar.
            let dorsal =
                [| -0.45,0.12,0.31,0.44; -0.04,0.23,0.35,0.68
                   0.76,0.23,0.35,0.71; 1.47,0.20,0.25,0.62 |]
            roundPlating b (side*0.68) dorsal kit.Seam kit.Lift (fun s f ->
                if f = 0 then Some (if s = 1 then teal else ceramic)
                elif flank f then Some frame
                else Some teal)
            // Kepler fertigt weiter nach alter Schablone: „07“ auf den Hauben des Werftloses.
            let stamp u v =
                let z = 0.03 + (if side > 0.0 then u else 1.0-u)*0.64
                p (0.55 + v*0.26) (0.700 + (z+0.04)*0.0375) z
            let stroke a c d e =
                b.PolygonOutward([| a; c; d; e |], p 0.68 0.45 0.34, stencil)
            stroke (stamp 0.0 0.0) (stamp 0.40 0.0) (stamp 0.40 0.18) (stamp 0.0 0.18)
            stroke (stamp 0.0 0.82) (stamp 0.40 0.82) (stamp 0.40 1.0) (stamp 0.0 1.0)
            stroke (stamp 0.0 0.18) (stamp 0.10 0.18) (stamp 0.10 0.82) (stamp 0.0 0.82)
            stroke (stamp 0.30 0.18) (stamp 0.40 0.18) (stamp 0.40 0.82) (stamp 0.30 0.82)
            stroke (stamp 0.53 0.82) (stamp 0.98 0.82) (stamp 0.98 1.0) (stamp 0.53 1.0)
            stroke (stamp 0.58 0.0) (stamp 0.71 0.0) (stamp 0.98 0.82) (stamp 0.84 0.82)
            b.Box(p 0.68 0.43 1.475,Vec3(0.142,0.11,0.012),rubber)
            for y in [| 0.37; 0.43; 0.49 |] do
                b.Box(p 0.68 y 1.491,Vec3(0.113,0.010,0.015),scorch)
            beam b (p 0.46 0.57 0.35) (p 0.35 0.45 0.35) 0.040 steel
            beam b (p 0.46 0.56 0.62) (p 0.35 0.45 0.62) 0.040 steel
            // Achtern auf dem Deck die verschlossene Täuschkörperkassette.
            flarePlates.[idx] <- PlayerKit.flareCassette b kit bomberHull.FlareMounts.[idx] 0.02
            PlayerKit.retro b parts kit (p 1.45 0.09 -0.88) steel
            // Gespannter Maschinenring am Gondelende, dahinter die runde Düse des Bausatzes.
            parts.Add(b, fun () ->
                engineBlock b engine [| 1.50, 0.26; 1.60, 0.30; 1.68, 0.30; 1.72, 0.26 |] iron [ 1.60 ] alloy)
            let _, radius = bomberHull.Engines.[idx]
            PlayerKit.nozzle b parts engine radius alloy scorch
            // Runde Laserlafette unter dem Flügel; die Wiege trägt den Mantel bis in die Flügelunterseite.
            let gun = if side < 0.0 then ShipHardpoints.playerGunLeft else ShipHardpoints.playerGunRight
            PlayerKit.gun b parts kit gun teal steel yellow
            let cradle z w = rounded gun.X z w -0.076 0.10
            parts.Add(b, fun () ->
                b.Loft([| cradle -0.24 0.014; cradle -0.14 0.040; cradle 0.32 0.040; cradle 0.46 0.014 |], true, true, teal))
        (b.Build() |> PlayerNormals.finish parts), { Torpedo = torpedoPlates; Flare = flarePlates }

    let bomber () : MeshData = fst (bomberMounted ())

    /// Dasselbe Modell sitzt auf den Außenschienen und fliegt nach dem Auslösen weiter.
    let torpedo () : MeshData =
        let b = MeshBuilder()
        let parts = RoundParts()
        let ochre = MeshColor.rgb 0.62 0.36 0.05
        let ceramic = MeshColor.rgb 0.40 0.39 0.35
        let arming = MeshColor.glow 1.0 0.30 0.08 0.75
        // Sechzehn Segmente und glatte Normalen für Hülle und Ringe; die Flossen bleiben scharf.
        let shell z r = oval 16 0.0 0.0 z r r
        let round draw = parts.Add(b, draw)
        round (fun () ->
            b.Loft([| shell -1.34 0.045; shell -1.04 0.15; shell -0.73 0.215; shell 0.67 0.215; shell 0.99 0.16 |],
                   true, true, ceramic))
        round (fun () -> b.Loft([| shell -1.34 0.05; shell -1.19 0.105 |], true, false, iron))
        round (fun () -> b.Loft([| shell -0.73 0.223; shell -0.53 0.223 |], true, true, ochre))
        round (fun () -> b.Loft([| shell -0.49 0.221; shell -0.45 0.221 |], true, true, arming))
        round (fun () -> b.Loft([| shell 0.20 0.221; shell 0.26 0.221 |], true, true, iron))
        for i in 0 .. 3 do
            let a = Math.PI * (0.25 + 0.5 * float i)
            let radial = Vec3(cos a, sin a, 0.0)
            let p r z = radial * r + Vec3.unitZ * z
            b.Slab([| p 0.14 0.27; p 0.33 0.73; p 0.33 0.99; p 0.14 0.88 |],
                   Array.create 4 0.026, Vec3(-sin a, cos a, 0.0), steel)
        let exit = Vec3(0.0, 0.0, 1.08)
        let hoop z r = oval 16 exit.X exit.Y z r r
        round (fun () -> b.Loft([| hoop 0.90 0.16; hoop 1.08 0.153 |], true, false, steel))
        b.PolygonOutward(hoop 1.0 0.12, Vec3(0.0, 0.0, 0.5), MeshColor.rgb 0.07 0.11 0.13)
        b.Build() |> PlayerNormals.finish parts

    // ---------------------------------------------------------------------------------
    //  Eisvogel: Frachtkurier mit kurzer Mittelgondel zwischen zwei langen Kufen. Jede
    //  Kufe trägt drei Frachtplätze und läuft vorn in einen flachen Schnabel aus, unter
    //  dem der Arbeitslaser sitzt. Nachtblau oben, angelaufenes Kupfer am Bauch, grauer Schnabel.
    // ---------------------------------------------------------------------------------

    let kingfisherHull =
        { Engines = ShipHardpoints.playerDrives
          PortLight = Vec3(-1.47, 0.06, 1.93)
          StarboardLight = Vec3(1.47, 0.06, 1.93)
          Beacon = Vec3(0.18, 0.78, -0.34)
          Retros = pair 1.875 0.10 -0.79
          Shield = pair 1.36 0.43 1.20
          Armour = pair 1.36 0.412 -1.60
          Relay = Vec3(0.0, 0.285, 1.40)
          // Bündig unter dem Frachtrumpf der Kufen, hinter der Laserlafette: Die Kufe selbst
          // deckt den Bauraum gegen die Turmläufe; der Korridor läuft unter dem Schnabel nach vorn.
          TorpedoMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.36, -0.318, -0.20)) (Vec3(0.0, 0.0, -1.0)) (Vec3(0.0, -1.0, 0.0))
                     (PlayerKit.torpedoSpace PlayerKit.classI) |]
          // Obere Heckflanke der Kufen unter dem Fuß der Leitflossen; Ausstoß nach achtern-außen-oben.
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.835, 0.06, 1.20)) (Vec3(side * 0.50, 0.45, 0.75)) (Vec3(side, 0.0, 0.0))
                     (PlayerKit.flareSpace PlayerKit.classI) |] }

    let private kingfisherPod =
        [| -1.30, 0.12, -0.07, 0.22
           -0.94, 0.32, -0.16, 0.30
           0.12, 0.36, -0.20, 0.33
           0.46, 0.30, -0.18, 0.30
           1.22, 0.28, -0.14, 0.27
           1.60, 0.24, -0.04, 0.27 |]

    /// Kufe: flacher Schnabel bis Z = -0.95, dahinter der tiefe Frachtrumpf.
    let private kingfisherSkid =
        [| -2.48, 0.06, 0.10, 0.16
           -2.10, 0.26, 0.05, 0.32
           -1.80, 0.40, 0.03, 0.40
           -0.95, 0.44, 0.03, 0.40
           -0.78, 0.45, -0.30, 0.40
           0.88, 0.45, -0.30, 0.40
           1.38, 0.44, -0.22, 0.42
           1.76, 0.34, -0.14, 0.34
           1.90, 0.22, -0.08, 0.20 |]

    /// Eisvogel im Bausatz Klasse I wie der Sperber; Mittelgondel, Kufen und Hauben mit gewölbten Schultern.
    /// Gibt das Mesh mit den Vertexbereichen der Werferplatten zurück (für die Freiraumtests).
    let kingfisherMounted () : MeshData * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classI
        let torpedoPlates = Array.create kingfisherHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create kingfisherHull.FlareMounts.Length (0, 0)
        // Nachtblau statt Azur, das Kupfer angelaufen, der helle Schnabel grau vom Staub.
        let azure = MeshColor.rgb 0.028 0.110 0.280
        let teal = MeshColor.rgb 0.025 0.230 0.280
        let ice = MeshColor.rgb 0.58 0.62 0.63
        let copper = MeshColor.rgb 0.64 0.235 0.045
        let deck = MeshColor.rgb 0.080 0.105 0.130
        // Eisblau bedampfte Kanzel.
        let pane = MeshColor.glass 0.070 0.18 0.24 0.10
        let belly = MeshColor.rgb 0.04 0.055 0.075

        let pod = refine kingfisherPod [ -0.40 ]
        let podZ s = let z, _, _, _ = pod.[s] in z
        skin b 0.0 pod kit.Seam kit.Lift (fun s f ->
            if f = 4 then None
            elif lower f then Some (if podZ s < 0.46 then copper else belly)
            elif podZ s < -0.94 then Some ice
            elif f = 0 && podZ s >= 0.12 then Some deck
            else Some (worn 14 s f azure))
        b.Box(Vec3(0.0, 0.02, -1.315), Vec3(0.085, 0.022, 0.008), white)
        b.Box(Vec3(0.0, 0.10, 1.608), Vec3(0.15, 0.04, 0.010), rubber)
        b.Box(Vec3(0.0, 0.10, 1.622), Vec3(0.10, 0.018, 0.008), amber)

        // Kurze Kanzel: die Schnäbel bleiben aus dem Cockpit links und rechts sichtbar.
        let cabin =
            [| -1.25, 0.10, 0.16, 0.225
               -1.02, 0.225, 0.17, 0.415
               -0.70, 0.305, 0.19, 0.590
               -0.34, 0.330, 0.21, 0.655
               -0.06, 0.300, 0.22, 0.570
               0.11, 0.235, 0.22, 0.380 |]
        dome b parts kit PlayerNormals.wideSection cabin [ 2; 4 ] 0 5 pane ice
        beam b (Vec3(0.18, 0.55, -0.42)) kingfisherHull.Beacon 0.013 steel
        b.Box(kingfisherHull.Beacon, Vec3(0.022, 0.022, 0.022), white)
        beam b (Vec3(-0.18, 0.55, -0.50)) (Vec3(-0.18, 0.66, -0.50)) 0.014 steel
        b.Box(Vec3(-0.18, 0.67, -0.50), Vec3(0.035, 0.016, 0.12), copper)
        // Versenkter Lafettensattel: Der Turmflansch ruht bei Y = 0,37 in einer flachen Mulde.
        // Die Mittelgondel ist dort nur 0,6 m breit; ein flacher Unterbau mit gerundeten Ecken
        // trägt den Wulst vorn, seitlich und achtern, seine Schürze endet in der Schulter.
        let plinth =
            [| -0.01, 0.25, 0.12, 0.30
               0.06, 0.45, 0.12, 0.35
               0.20, 0.62, 0.12, 0.35
               0.65, 0.65, 0.12, 0.35
               1.10, 0.62, 0.12, 0.35
               1.24, 0.45, 0.12, 0.35
               1.31, 0.25, 0.12, 0.30 |]
        skin b 0.0 plinth kit.Seam kit.Lift (fun s f ->
            if f = 4 || lower f then None
            else Some (worn 18 s f teal))
        PlayerKit.saddle b parts kit (Vec3(0.0, 0.37, 0.65)) teal deck hazard
        SeriesParts.iris b (Vec3(0.0, 0.37, 0.65)) teal copper

        let skid = refine kingfisherSkid [ -1.35; -0.63; 0.09 ]
        let skidZ s = let z, _, _, _ = skid.[s] in z
        for side, engine, gun in sides do
            let p x y z = Vec3(side * x, y, z)
            let mountIndex = if side < 0.0 then 0 else 1
            // Breite gewölbte Schultern laufen weich in das ebene Frachtdeck aus.
            widePlating b (side * 1.36) skid kit.Seam kit.Lift (fun s f ->
                let z = skidZ s
                if f = 4 then None
                elif lower f then Some (if z < -0.95 then belly else worn 16 s f copper)
                elif z < -2.10 then Some copper
                elif z >= 1.76 then Some ice
                elif z < -1.35 || z >= 0.88 then Some (worn 16 s f (if flank f then ice else azure))
                elif f = 0 then Some deck
                else Some (worn 16 s (f + int side) azure))
            b.Box(p 1.36 0.105 -2.492, Vec3(0.04, 0.02, 0.008), white)
            // Weiße Linie zwischen blauem Rücken und kupfernem Bauch, Frachtklasse auf dem Heck.
            belt b (side * 1.36) side kingfisherSkid [ -0.78; 0.88 ] 0.205 0.228 ice
            SeriesParts.number b [| 2; 4 |] (p 1.36 0.428 1.335 - Vec3(0.165, 0.0, 0.0)) Vec3.unitX
                (Vec3.normalize (Vec3(0.0, -0.04, -1.0))) 0.24 0.009 ice
            // Zwei verplombte Kurierfächer in den Schnäbeln. Die Stahlbänder umgreifen
            // die Kufe vor dem Frachtdeck; der Sicherungsdraht liegt außen am Verschluss.
            let strap z =
                let w, low, high = profileAt kingfisherSkid z
                (PlayerNormals.wideSection (side*1.36) z (w+0.023) (low-0.010) (high+0.030)).Points
            parts.Add(b, fun () -> b.Loft([| strap -2.01; strap -1.86 |], false, false, iron))
            let latch = p 1.48 0.420 -1.875
            b.Box(latch, Vec3(0.091,0.034,0.108), copper)
            beam b (p 1.49 0.449 -1.925) (p 1.60 0.411 -1.80) 0.015 bare
            b.Box(p 1.60 0.408 -1.79, Vec3(0.045,0.025,0.048), strike)
            // Dunkle Kennplatte mit der Registermarke auf der Außenflanke, darunter Fender und Bremsdüse.
            panel b [| p 1.812 0.03 -0.60; p 1.812 0.19 -0.50; p 1.812 0.19 0.80; p 1.812 0.03 0.80 |]
                (p 1.0 0.0 0.0) 0.024 deck seam
            sinMark b (p 1.838 0.05 0.72) (p 1.838 0.05 -0.44) (p 1.838 0.172 -0.44) (p 1.838 0.172 0.72)
                (p 1.0 0.1 0.15) 0.003
            tube b parts (p 1.83 -0.10 -0.75) (p 1.83 -0.10 0.85) 0.028 rubber
            PlayerKit.retro b parts kit (p 1.875 0.10 -0.79) steel

            // Frachtdeck: zwei Führungsschienen, Stirnwand, Klammern zwischen den Plätzen.
            for dx in [| -0.18; 0.18 |] do
                b.Box(p (1.36 + dx) 0.408 -0.27, Vec3(0.031, 0.014, 1.04), steel)
            b.Box(p 1.36 0.435 -1.40, Vec3(0.34, 0.065, 0.028), azure)
            // Die Klammern stehen auf der Schulterwölbung; ihr Fuß reicht bis auf die Haut.
            for z in [| -1.35; -0.63; 0.09; 0.81 |] do
                b.Box(p 1.70 0.415 z, Vec3(0.04, 0.05, 0.045), copper)
                b.Box(p 1.02 0.415 z, Vec3(0.04, 0.05, 0.045), steel)
            hazardBar b (p 1.08 0.418 0.86) (p 1.64 0.418 0.86) (Vec3(0.047, 0.008, 0.03)) 6
            // Runde Laserlafette unter dem Schnabel; die Wiege reicht bis in den Schnabelboden.
            PlayerKit.gun b parts kit gun azure steel copper
            let cradle z w = rounded gun.X z w -0.076 0.05
            parts.Add(b, fun () ->
                b.Loft([| cradle -0.94 0.014; cradle -0.88 0.040; cradle -0.70 0.040; cradle -0.64 0.014 |], true, true, azure))

            // Heckspiegel der Kufe: Positionslicht außen, Arbeitslicht innen.
            b.Box(p 1.36 0.06 1.906, Vec3(0.18, 0.055, 0.010), rubber)
            b.Box(p 1.47 0.06 1.920, Vec3(0.055, 0.03, 0.008), (if side < 0.0 then portRed else starGreen))
            b.Box(p 1.27 0.06 1.920, Vec3(0.08, 0.014, 0.008), white)

            // Two swept tail vanes give the catamaran a forked wake. The roots
            // sit outboard of the freight rails and shield sockets.
            let fin = [|p 1.67 0.28 0.94; p 1.91 0.83 1.40
                        p 1.98 0.89 1.82; p 1.59 0.19 1.71|]
            b.Slab(fin,[|0.066;0.032;0.026;0.076|],Vec3.unitX,azure)
            let stripe a c t = Vec3.lerp a c t + p 0.049 0.0 0.0
            let slash = [|stripe fin.[0] fin.[1] 0.60; stripe fin.[0] fin.[1] 0.76
                          stripe fin.[3] fin.[2] 0.90; stripe fin.[3] fin.[2] 0.68|]
            panel b slash (p 1.0 0.0 0.0) 0.010 ice azure
            tube b parts (p 1.68 0.36 1.02) (p 1.86 0.71 1.39) 0.041 copper
            b.Box(p 1.62 0.22 1.73,Vec3(0.10,0.052,0.10),deck)
            b.Box(p 1.63 0.22 1.837,Vec3(0.057,0.021,0.014),gunLamp)

            // Brückenkasten und vorderer Stützholm zwischen Gondel und Kufe. Neben der Kanzel
            // bleibt der Durchblick offen; Gondel und Kufen sind von hinten getrennt lesbar.
            let spar x front rear y =
                [| p x y front; p x (y + 0.09) (front + 0.05); p x (y + 0.09) (rear - 0.05)
                   p x y rear; p x (y - 0.07) (rear - 0.05); p x (y - 0.07) (front + 0.07) |]
            b.Loft([| spar 0.27 0.26 0.84 0.16; spar 0.93 0.26 0.84 0.12 |], true, true, teal)
            // Paarweise nachgerüstete SIN-Sender: auf beiden Prüfdeckeln dieselbe gelöschte Kennung.
            // Die Deckel liegen außen neben dem Sattelunterbau, ganz außerhalb des Wulsts (r 0,64).
            b.Box(p 0.78 0.238 0.57, Vec3(0.115,0.030,0.18), rubber)
            b.Box(p 0.78 0.272 0.57, Vec3(0.095,0.016,0.16), deck)
            sinMark b (p 0.69 0.289 0.44) (p 0.69 0.289 0.70) (p 0.87 0.289 0.70) (p 0.87 0.289 0.44)
                (p 0.78 0.23 0.57) 0.003
            beam b (p 0.30 0.02 -0.50) (p 0.93 0.06 -0.62) 0.06 steel
            beam b (p 0.32 0.10 -0.20) (p 0.93 0.14 -0.56) 0.024 alloy

            // Triebwerk: gewölbte Haube an der Kufenflanke, runder Maschinenblock, Düse.
            let cowl =
                [| 0.80, 0.18, -0.16, 0.20
                   1.02, 0.29, -0.27, 0.31
                   1.50, 0.29, -0.27, 0.31
                   1.66, 0.25, -0.22, 0.27 |]
            skin b engine.X (refine cowl [ 1.26 ]) kit.Seam kit.Lift (fun s f ->
                if f = 4 then None
                elif lower f then Some belly
                elif s = 0 then Some copper
                elif f = 0 then Some ice
                else Some (worn 17 s (f + int side) azure))
            parts.Add(b, fun () ->
                engineBlock b engine [| 1.50, 0.24; 1.60, 0.285; 1.68, 0.285; 1.72, 0.24 |] iron [ 1.60 ] alloy)
            let _, radius = kingfisherHull.Engines.[mountIndex]
            SeriesParts.drive b parts engine radius steel

            // Verschlossene Werferplatten: Torpedo bündig unter der Kufe, Täuschkörper auf der
            // oberen Heckflanke; der Sockel reicht in die Kufe.
            torpedoPlates.[mountIndex] <- PlayerKit.torpedoPlate b kit kingfisherHull.TorpedoMounts.[mountIndex]
            flarePlates.[mountIndex] <- PlayerKit.flareCassette b kit kingfisherHull.FlareMounts.[mountIndex] 0.052
        (b.Build() |> PlayerNormals.finish parts), { Torpedo = torpedoPlates; Flare = flarePlates }

    let kingfisher () : MeshData = fst (kingfisherMounted ()) |> lit kingfisherHull

    // Der lange Doppelkiel und die beiden Ringantriebe bestimmen die Silhouette.
    // Die drei kleineren Düsen im Heck teilen sich den Schub mit den Außengondeln.
    let stormHull =
        { Engines = ShipHardpoints.daaDrives
          PortLight = Vec3(-6.14,0.63,5.28)
          StarboardLight = Vec3(6.14,0.63,5.28)
          Beacon = Vec3(0.0,2.25,0.64)
          Retros = pair 1.53 -0.22 -9.93
          Shield = pair 1.92 1.17 0.66
          Armour = pair 1.38 1.0 -3.46
          Relay = Vec3(0.0,1.41,3.84)
          // Bausatz Klasse II. Torpedos liegen auf den Schulterfasen über der Pfeilkante und
          // starten nach vorn; die Täuschkörper sitzen oben außen auf der ersten Gondelschale
          // hinter dem Einlass, außerhalb der Triebwerke und weit unter den hinteren Lafetten.
          TorpedoMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 3.75, 0.36, -0.30)) (Vec3(0.0, 0.0, -1.0)) Vec3.unitY
                     (PlayerKit.torpedoSpace PlayerKit.classII) |]
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 5.645, 1.632, 6.34)) (Vec3(side * 0.50, 0.45, 0.75))
                     (Vec3(side * 0.766, 0.643, 0.147)) (PlayerKit.flareSpace PlayerKit.classII) |] }

    /// Radiale Schnittnormale eines Punkts auf einem Ring um die Achse durch `centre` (längs Z).
    let private radialNormal (centre: Vec3) (q: Vec3) = Vec3.normalize (Vec3(q.X-centre.X, q.Y-centre.Y, 0.0))

    /// Gewölbte Platte auf einer Facette zwischen zwei Ringen: Die Ecken tragen die radiale
    /// Normale, gekippt um die Verjüngung zwischen den Ringen (wie die gerundeten Spanten).
    let private ringPanel (b: MeshBuilder) (centre: Vec3) (a: Vec3[]) (c: Vec3[]) j k gap lift edge color =
        let za, zc = [| a.[j]; a.[k] |], [| c.[j]; c.[k] |]
        let normals (row: Vec3[]) = Array.init 2 (fun m -> PlayerNormals.surfaceNormal (radialNormal centre row.[m]) (zc.[m]-za.[m]))
        let inside = Vec3(centre.X, centre.Y, (a.[j].Z+c.[j].Z)*0.5)
        PlayerNormals.panel b za (normals za) zc (normals zc) inside gap lift edge color false

    let private softCos = cos (PlayerNormals.hardEdgeDegrees * Math.PI / 180.0)

    /// Flächennormale der Facette (i, j) zwischen den Spanten `a` und `c`, von `inside` weg;
    /// None bei entarteter Facette.
    let private facetNormal (a: Vec3[]) (c: Vec3[]) i j (inside: Vec3) =
        let raw = Vec3.cross (c.[j] - a.[i]) (c.[i] - a.[j])
        if Vec3.lengthSq raw < 1e-18 then None
        else
            let n = Vec3.normalize raw
            let centre = (a.[i] + a.[j] + c.[j] + c.[i]) / 4.0
            Some (if Vec3.dot n (centre - inside) < 0.0 then -n else n)

    /// Gewölbte Platte auf einer Facette (f, g) eines Spantenrumpfs aus beliebigen Polygonen
    /// (Doppelkiel, Kragen, Ausleger). Jede Ecke trägt die Mittelnormale mit der Nachbarfacette
    /// (Punkte `before`–f bzw. g–`after`), solange beide weniger als hardEdgeDegrees
    /// einschließen; steilere Kanten bleiben hart. Mit `flat` bleibt die Platte eben (Deck).
    let private bentPanel (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) before f g after (inside: Vec3) gap lift edge color flat =
        match facetNormal a c f g inside with
        | Some own ->
            let corner neighbour =
                match neighbour with
                | Some (n: Vec3) when Vec3.dot n own > softCos -> Vec3.normalize (n + own)
                | _ -> own
            let nf = corner (facetNormal a c before f inside)
            let ng = corner (facetNormal a c g after inside)
            PlayerNormals.panel b [| a.[f]; a.[g] |] [| nf; ng |] [| c.[f]; c.[g] |] [| nf; ng |] inside gap lift edge color flat
        | None -> quadPanel b [| a.[f]; a.[g]; c.[g]; c.[f] |] inside gap lift edge color

    /// Quader im Achsenkreuz (quer, hoch, Normale) um `centre` mit den Halbmaßen `half`.
    let private orientedBox (b: MeshBuilder) (centre: Vec3) (u: Vec3) (v: Vec3) (n: Vec3) (half: Vec3) color =
        let corner su sv sn = centre + u * (half.X * su) + v * (half.Y * sv) + n * (half.Z * sn)
        b.Hexahedron(
            [| corner -1.0 -1.0 -1.0; corner 1.0 -1.0 -1.0; corner 1.0 -1.0 1.0; corner -1.0 -1.0 1.0
               corner -1.0 1.0 -1.0; corner 1.0 1.0 -1.0; corner 1.0 1.0 1.0; corner -1.0 1.0 1.0 |],
            color)

    // Umlaufende Leuchtringe mit zurückgesetzter Turbine (PlayerKit.ringNozzle). Die Einlässe
    // zeigen leicht nach oben, der Schub verlässt das Heck parallel zur Längsachse.
    let private stormDrive (b: MeshBuilder) (parts: RoundParts) (engine: Vec3) r ivory =
        let petrol = AttendanceMeshes.petrol
        let intake = Vec3(engine.X,engine.Y,ShipHardpoints.daaIntakeZ)
        let axis = Vec3(0.0,0.28,-0.96)
        let n = 32
        let station z = engine.Z + (z - 8.86)
        let cross z radius = oval n engine.X engine.Y (station z) radius radius
        let mouth =
            cross 0.0 1.56 |> Array.map (fun v ->
                let y = v.Y-engine.Y
                Vec3(v.X,intake.Y+0.96*y,intake.Z+0.28*y))
        let nozzle = oval n engine.X engine.Y engine.Z r r
        let throat = cross 1.82 1.68
        // Die Schalen verjüngen sich zur offenen, verrippten Schubkammer.
        parts.Add(b, fun () ->
            b.Loft([|mouth;throat;cross 3.47 1.63;cross 5.94 1.23;cross 7.59 1.22;
                     cross 8.18 1.49;nozzle|],false,false,iron))
        // Der Einlass behält seine 32 festen Punkte, der Austritt kommt mit 24 aus.
        PlayerKit.ringNozzle b parts intake axis 1.56
        let rimPoints = 24
        PlayerKit.ringNozzleWith rimPoints b parts engine Vec3.unitZ r
        // Ringband in der Austrittsebene: Wo die 32er-Außenhaut über den 24er-Düsenrand
        // hinausragt, schließt je Randsehne ein Fächer bis zu den Hautpunkten darüber die Spalte.
        let fullTurn = 2.0*Math.PI
        let angleOf (q: Vec3) =
            let a = atan2 (q.Y-engine.Y) (q.X-engine.X)
            if a < 0.0 then a+fullTurn else a
        let rim k =
            let a = fullTurn*float k/float rimPoints
            Vec3(engine.X+cos a*r,engine.Y+sin a*r,engine.Z)
        for k in 0..rimPoints-1 do
            let a0 = fullTurn*float k/float rimPoints
            let a1 = fullTurn*float (k+1)/float rimPoints
            let over =
                nozzle
                |> Array.filter (fun q -> let a = angleOf q in a > a0+1e-6 && a < a1-1e-6)
                |> Array.sortBy angleOf
            if over.Length > 0 then
                b.PolygonOutward(Array.concat [ [|rim k|]; over; [|rim (k+1)|] ],engine-Vec3.unitZ,alloy)
        let side = sign engine.X |> float
        let point z radius angle =
            engine + Vec3(side*radius*cos angle,radius*sin angle,station z-engine.Z)
        let skin z =
            if z<1.82 then 1.68
            elif z<3.47 then 1.68-(z-1.82)*0.03
            else 1.63-0.162*(z-3.47)
        // Jede Gondel trägt drei durchlaufende Schalen mit zurückgeschnittenen
        // Hinterkanten. Die offenen Bereiche dazwischen zeigen das dunkle Triebwerk.
        let shroud start width segments paint =
            let rib i =
                let t = float i / float segments
                let a = (start+width*t)*Math.PI
                let edge = 1.0-abs(2.0*t-1.0)
                let front = 1.16+0.28*sin a
                let aft = 4.65+1.24*edge
                let at z lift = point z (skin z+lift) a
                let stripe = 3.57 + 0.67*t
                [| at front -0.07; at (front+0.26) 0.055; at 1.91 0.064; at 3.47 0.072
                   at stripe 0.076; at (stripe+0.13) 0.080; at (stripe+0.22) 0.082; at (stripe+0.39) 0.086
                   at aft 0.108; at (aft+0.13) -0.023 |]
            let ribs = Array.init (segments+1) rib
            // Die Schalen sind runde Teile: Der Nachlauf glättet sie quer, die Stufen an
            // Einlauf und Hinterkante bleiben hart.
            parts.Add(b, fun () ->
                for i in 0..segments-1 do
                    let a,c = ribs.[i],ribs.[i+1]
                    for f in 0..a.Length-2 do
                        let inside = Vec3(engine.X,engine.Y,a.[f].Z)
                        let color =
                            match f with
                            | 4 -> if i=2 then primer else petrol
                            | 6 -> if i=3 || i=4 then scorch else petrol
                            | 8 -> steel
                            | _ -> paint
                        b.PolygonOutward([|a.[f];c.[f];c.[f+1];a.[f+1]|],inside,color))
            for i in [0;segments] do
                let edge = ribs.[i]
                for j in 1..edge.Length-3 do beam b edge.[j] edge.[j+1] 0.034 seam
        shroud 0.073 0.343 10 ivory
        shroud 0.584 0.68 18 ivory
        shroud 1.29 0.62 16 petrol
        // Flankenschiene mit Lichtleiter, auf dem Rücken die Lamellen über dem Ansaugkanal.
        for a in [-0.12;0.12] do
            for z0,z1 in [1.71,3.47;3.47,5.51] do
                beam b (point z0 (skin z0+0.03) a) (point z1 (skin z1+0.03) a) 0.052 petrol
        for z0,z1 in [1.84,2.60;2.77,3.22;3.83,5.28] do
            beam b (point z0 (skin z0+0.023) 0.0) (point z1 (skin z1+0.023) 0.0) 0.022 gunLamp
        for i in [0;1;2;7;8;9] do
            let z = 2.08 + 0.33*float i
            let center = Vec3(engine.X,engine.Y+skin z,station z)
            b.Box(center,Vec3(0.37,0.041,0.114),rubber)
            b.Box(center+Vec3(0.0,0.06,0.078),Vec3(0.32,0.024,0.037),if i=3 then scorch else steel)
        let band z radius = oval 16 engine.X engine.Y (station z) radius radius
        for z,rad in [1.21,1.56;5.95,1.26;6.21,1.26;7.24,1.26;7.50,1.26;8.24,1.50] do
            parts.Add(b, fun () -> b.Loft([|band z rad;band (z+0.061) rad|],false,false,scorch))
        for j in 0..15 do
            let a = Math.PI * float j / 8.0
            let pt z rad offset = point z rad (a+offset)
            beam b (pt 6.11 1.25 0.0) (pt 7.42 1.25 0.0) 0.07 steel
            if j%2=0 then beam b (pt 6.33 1.237 0.17) (pt 7.14 1.237 0.17) 0.023 jetWall
            // Plattenkranz der Schubkammer: gewölbte Platten mit radialen Normalen.
            ringPanel b engine [|pt 7.67 1.29 -0.16; pt 7.67 1.29 0.16|] [|pt 8.29 1.54 -0.164; pt 8.29 1.54 0.164|] 0 1
                0.018 0.051 iron (if j%4=0 then ivory else petrol)

    /// Sturmfalke im Bausatz Klasse II: Kanzelrahmen, Lafettenmäntel, Bremsdüsen, Wartungs- und
    /// Einstiegsluken und Düsen wie an den Serienschiffen, dreifach groß. Gibt den gefüllten
    /// Builder, die runden Teile und die Vertexbereiche der Werferplatten zurück.
    let private stormParts () : MeshBuilder * RoundParts * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classII
        let torpedoPlates = Array.create stormHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create stormHull.FlareMounts.Length (0, 0)
        let petrol, cream = AttendanceMeshes.petrol, AttendanceMeshes.cream
        let ivory = MeshColor.rgb 0.695 0.69 0.665
        let deep = MeshColor.rgb 0.014 0.043 0.057
        let bronze = MeshColor.metal 0.43 0.245 0.095
        let blue = MeshColor.glow 0.025 0.38 1.0 0.80
        let ice = MeshColor.glow 0.38 0.90 1.0 0.96
        let canopy = MeshColor.glass 0.006 0.023 0.072 0.14
        let box x y z hx hy hz color = b.Box(Vec3(x,y,z),Vec3(hx,hy,hz),color)
        // Längslage der Einstiegsluken: vor der Pfeilkante (z = -5,71) und vor der Außenmündung.
        let stormDoorZ = -6.30

        // Der Kiel bleibt zwischen den cremefarbenen Schalen als dunkle Fuge sichtbar.
        let keel =
            [| -14.31,0.115,-0.25,-0.04; -10.69,0.63,-0.71,0.30; -8.67,1.10,-0.93,0.52
               -5.73,1.59,-1.23,0.87; -3.10,1.88,-1.52,0.98; -0.57,2.14,-1.68,1.02
               1.18,2.05,-1.60,1.03; 2.98,1.83,-1.46,1.05; 5.18,1.68,-1.09,1.08
               5.82,0.75,-0.94,0.79; 6.45,0.62,-0.76,0.70; 7.10,0.51,-0.50,0.49 |]
        plating b 0.0 keel 0.028 0.018 (fun s f ->
            if f=0 then Some deep elif lower f then Some (worn 41 s f petrol)
            elif flank f then Some iron else Some seam)
        let nose = Vec3(0.0,0.072,-12.16)
        beam b nose (Vec3(0.0,0.62,-7.78)) 0.044 steel
        beam b (nose+Vec3.unitY*0.05) (Vec3(0.0,0.66,-7.78)) 0.020 blue
        // Langes dunkelblaues Glasband, tiefer als der äußere Panzerkragen.
        // Der obere Leitstand liegt direkt hinter der nach vorn abfallenden Kanzel.
        let bridge =
            [| -9.27,0.13,0.34,0.60; -7.47,0.46,0.40,1.06; -5.57,0.73,0.60,1.66
               -3.43,0.91,0.83,2.02; -1.68,0.89,0.85,2.12; -0.72,0.79,0.92,1.96
               0.24,0.69,0.92,2.07; 0.74,0.58,0.99,2.10; 1.73,0.44,1.02,1.31 |]
        roundPlating b 0.0 bridge 0.021 0.016 (fun s f ->
            if f=4 || lower f then None
            elif s=7 then Some petrol
            elif s=6 then Some ivory
            elif s=4 then Some deep
            elif f=1 || f=7 then Some (MeshColor.glass 0.022 0.136 0.36 0.26)
            else Some canopy)
        // Drei Bögen des Kanzelrahmens fassen das lange Glasband.
        canopyArches b parts kit bridge [ 1; 2; 3 ] iron
        b.Box(stormHull.Beacon,Vec3(0.058,0.053,0.052),white)
        box 0.0 2.163 0.64 0.10 0.056 0.115 deep

        // Lafette, Relais und Signet versenkt im gepanzerten Rücken.
        let mount = ShipHardpoints.daaTurret
        box 0.0 1.158 2.80 0.707 0.129 1.042 deep
        let drumY b c radius y0 y1 color = parts.Add(b, fun () -> drumY b c radius y0 y1 color)
        drumY b mount 0.739 1.17 1.33 steel
        drumY b mount 0.655 1.33 1.40 bronze
        drumY b mount 0.591 1.40 1.439 petrol
        drumY b mount 0.355 1.44 1.444 iron
        drumY b mount 0.271 1.445 1.446 deep
        box 0.0 1.21 3.84 0.534 0.20 0.493 deep
        box 0.0 1.138 5.18 0.56 0.102 0.585 petrol
        for z in [4.08;3.86;3.64] do
            box 0.0 1.41 z 0.33 0.013 0.031 steel
        // Fest mit den Schalen verbundene Fundamente. Flansch und drehbarer
        // Doppelkopf sind eigene Instanzen an denselben vier Anbaupunkten.
        for pivot in ShipHardpoints.daaTurrets do
            let deck = pivot.Y - 0.48
            drumY b pivot 0.687 (deck-0.60) (deck-0.18) deep
            drumY b pivot 0.641 (deck-0.17) (deck-0.10) bronze
            drumY b pivot 0.615 (deck-0.10) (deck-0.02) petrol
        // Die drei Heckdüsen sind die runden Düsen des Bausatzes am runden Maschinenblock.
        for i in 2..4 do
            let engine,r = stormHull.Engines.[i]
            let z = engine.Z
            parts.Add(b, fun () ->
                engineBlock b engine [|z-r*2.15,r*1.1;z-r*1.11,r;z-r*1.02,r*0.80|] iron [z-r*1.32] bronze)
            // Sechzehn Segmente und acht Schaufeln halten den großen Rumpf im 16-Bit-Mesh.
            PlayerKit.nozzleWith 16 8 b parts engine r steel scorch

        let batteries =
            [| -1.0, ShipHardpoints.daaMainLeft, ShipHardpoints.daaGunLeft, ShipHardpoints.daaEngineLeft
               1.0, ShipHardpoints.daaMainRight, ShipHardpoints.daaGunRight, ShipHardpoints.daaEngineRight |]
        for side, main, outer, drive in batteries do
            let retroIndex = if side < 0.0 then 0 else 1
            let p x y z = Vec3(side*x,y,z)
            let block x y z hx hy hz paint = box (side*x) y z hx hy hz paint
            let seed = 120 + int side
            // Die Schalen des Doppelkiels laufen in zwei nadelspitzen Schneiden aus.
            let cheek z inner outer top bottom =
                let at u v = p (inner+(outer-inner)*u) (bottom+(top-bottom)*v) z
                [| at 0.0 0.78; at 0.119 1.0; at 0.775 0.94; at 1.0 0.70
                   at 0.98 0.43; at 0.74 0.07; at 0.30 0.0; at 0.0 0.20 |]
            let ribs =
                [| cheek -14.80 0.033 0.082 -0.105 -0.203; cheek -12.81 0.093 0.54 0.127 -0.44
                   cheek -10.69 0.159 1.10 0.391 -0.70; cheek -8.67 0.320 1.69 0.665 -0.96
                   cheek -7.11 0.640 2.13 0.92 -1.18; cheek -5.63 0.810 2.53 1.021 -1.31
                   cheek -3.24 0.986 3.13 1.002 -1.42; cheek -2.14 1.045 3.40 1.10 -1.52
                   cheek -0.39 1.06 2.62 1.258 -1.54; cheek 1.32 0.77 2.24 1.19 -1.25
                   cheek 2.83 0.56 1.91 1.11 -1.10; cheek 4.77 0.56 1.74 1.08 -0.89
                   cheek 5.43 0.50 1.51 1.09 -0.66; cheek 6.97 0.38 0.68 0.55 -0.22 |]
            b.Loft(ribs,true,true,deep)
            for s in 0..ribs.Length-2 do
                let a,c = ribs.[s],ribs.[s+1]
                let inside = (a.[1]+a.[5]+c.[1]+c.[5])*0.25
                for f in 0..6 do
                    let paint =
                        match f with
                        | 0 -> if s<5 then steel else deep
                        | 1 -> if s=6 || s=10 then petrol elif s=5 || s=9 then cream else ivory
                        | 2 -> if s=6 || s=10 then bronze elif s<7 then cream else petrol
                        | 3 -> rubber
                        | 4 -> if s%3=0 then deep else petrol
                        | _ -> if s=5 then steel else deep
                    let g = f+1
                    // Schulter, Gürtel und Kimm gewölbt; die obere Fläche bleibt ebenes Deck.
                    bentPanel b a c ((f+7)%8) f g ((g+1)%8) inside 0.031 0.022 seam paint (f=1)
                    if f=4 && s>2 then runStain b a.[f] a.[g] c.[f] c.[g] inside 0.022 (hashOf seed s f)
                if s>=3 && s<=8 then
                    // Unterbrochene Positionslichter in der schwarzen Gürtelfuge; an der
                    // Einstiegsluke setzen sie aus.
                    let at t = Vec3.lerp (Vec3.lerp a.[3] a.[4] 0.46) (Vec3.lerp c.[3] c.[4] 0.46) t + p 0.048 0.0 0.0
                    for j in (if s=4 then [0] else [0..3]) do
                        let u = 0.08+float j*0.225
                        beam b (at u) (at (u+0.125)) 0.027 (if j=2 then amber else ice)
            let outward (n: Vec3) (hint: Vec3) = if Vec3.dot n hint < 0.0 then -n else n
            // Wartungsklappe des Bausatzes auf der Schulterfläche vor dem Leitstand.
            let a, c = ribs.[7], ribs.[8]
            let serviceCentre = (a.[1]+a.[2]+c.[1]+c.[2])*0.25
            let serviceNormal = outward (Vec3.normalize (Vec3.cross (c.[2]-a.[1]) (c.[1]-a.[2]))) Vec3.unitY
            let serviceAlong = Vec3.unitZ - serviceNormal*serviceNormal.Z
            PlayerKit.hatch b parts kit (serviceCentre+serviceNormal*0.025) serviceNormal serviceAlong 0.20 0.45 cream iron
            // Genormte Einstiegsluke als Größenanker: mannshohe helle Tür mit gelbem Rahmen vor
            // dem Beginn der Pfeilkante. Die Tür ist höher als der schwarze Gürtel; ein flacher
            // Schleusenkasten trägt sie über Gürtel und Schulter bis knapp unter die Deckkante.
            // Drei Trittstufen folgen darunter auf der Kimm.
            let a, c = ribs.[4], ribs.[5]
            let t = (stormDoorZ-a.[0].Z)/(c.[0].Z-a.[0].Z)
            let at k = Vec3.lerp a.[k] c.[k] t
            let tangent k = Vec3.normalize (c.[k]-a.[k])
            let doorUp = at 3 - at 4
            let doorNormal = outward (Vec3.normalize (Vec3.cross (tangent 3) doorUp)) (p 1.0 0.0 0.0)
            let up = Vec3.normalize (doorUp - doorNormal*Vec3.dot doorUp doorNormal)
            let across = Vec3.cross up doorNormal
            let door = (at 3+at 4)*0.5 + up*0.08 + doorNormal*0.025
            let lockDepth = 0.50
            orientedBox b (door - doorNormal*(lockDepth*0.5+0.002)) across up doorNormal
                (Vec3(PlayerKit.boardingHalfWidth*kit.Scale, PlayerKit.boardingHalfHeight*kit.Scale, lockDepth*0.5)) petrol
            let stepDown = at 5 - at 4
            let stepNormal = outward (Vec3.normalize (Vec3.cross (tangent 4) stepDown)) (p 1.0 -1.0 0.0)
            PlayerKit.boardingHatch b parts kit door doorNormal doorUp
                (at 4+Vec3.normalize stepDown*0.45+stepNormal*0.022) stepNormal stepDown cream hazard
            for j in 0..5 do
                let z0,w0,lo0,hi0 = bridge.[j]
                let z1,w1,lo1,hi1 = bridge.[j+1]
                let rail z w lo hi = p (w+0.015) (lo*0.21+hi*0.79) z
                let a,c = rail z0 w0 lo0 hi0,rail z1 w1 lo1 hi1
                beam b a c 0.047 deep
                beam b (a+p 0.035 0.034 0.0) (c+p 0.035 0.034 0.0) 0.019 (if j=4 then bronze else blue)
            // Der Kanzelrahmen des Bausatzes läuft als runde Leiste an der Glaskante entlang.
            let edge k =
                let z,w,_,hi = bridge.[k]
                p (0.735*w) hi z
            let edges = Array.init 5 edge
            let edgeNormals =
                Array.init 5 (fun k ->
                    PlayerNormals.surfaceNormal Vec3.unitY (edges.[min 4 (k+1)] - edges.[max 0 (k-1)]))
            PlayerKit.canopyFrame b parts kit edges edgeNormals 0.016 iron
            for j in [1;2] do
                let glint k = edge k + p -0.024 0.07 0.0
                beam b (glint j) (glint (j+1)) 0.014 blue
            // Der Panzerkragen steht über den Seitenfenstern und fällt zum Bug ab.
            let collar z x y =
                [|p x y z; p (x+0.13) (y+0.095) z; p (x+0.34) (y-0.18) z
                  p (x+0.37) (y-0.51) z; p (x-0.05) (y-0.54) z|]
            let shells =
                [|collar -7.53 0.452 0.863;collar -5.51 0.79 1.30
                  collar -3.01 0.949 1.64;collar -1.42 0.89 1.69;collar 0.55 0.68 1.74
                  collar 1.70 0.468 1.309|]
            b.Loft(shells,true,true,deep)
            for a,c in Array.pairwise shells do
                for f in [0;1] do
                    bentPanel b a c ((f+4)%5) f (f+1) (f+2) ((a.[4]+c.[4])*0.5)
                        0.013 0.018 iron (if f=0 then cream else petrol) false

            // Gehäuse der Batterien unter den Schalen, Mündungen vor den Verstärkern.
            // Die Bohrung bleibt am Hardpoint, dahinter der runde Mantel des Bausatzes.
            for gun in [main;outer] do
                PlayerKit.gunBore b parts kit gun 0.22 0.23 iron alloy bronze ice
                beam b (gun+Vec3(0.0,0.11,0.49)) (gun+p -0.14 0.47 1.50) 0.13 petrol
            let retro = stormHull.Retros.[retroIndex]
            PlayerKit.retroBore b parts kit retro 0.17 0.31 steel
            beam b (retro+Vec3.unitZ*0.25) (retro+p -0.07 0.16 0.77) 0.145 deep

            // Durchlaufende Pfeilkante über die Schulter bis kurz vor den Einlass.
            let blade = [|p 2.46 0.19 -5.71; p 4.84 0.19 1.75; p 2.66 0.19 0.39; p 2.23 0.19 -3.79|]
            b.Slab(blade,[|0.11;0.054;0.19;0.14|],Vec3.unitY,petrol)
            beam b (p 2.47 0.268 -5.64) (p 4.84 0.22 1.75) 0.056 cream
            beam b (p 3.84 0.209 -1.39) (p 4.81 0.215 1.57) 0.026 ice
            // Verschlossene Torpedoplatte auf der Schulterfase über der Pfeilkante; ein runder
            // Rücken trägt sie über der schrägen Kante.
            let torpedo = stormHull.TorpedoMounts.[retroIndex]
            torpedoPlates.[retroIndex] <- PlayerKit.torpedoPlate b kit torpedo
            let saddle z w = rounded torpedo.Position.X z w 0.22 0.345
            parts.Add(b, fun () ->
                b.Loft([| saddle -1.08 0.04; saddle -0.96 0.17; saddle 0.36 0.17; saddle 0.48 0.04 |], true, true, deep))
            // Gepfeilte Ausleger zwischen dem Heck und den Triebwerken.
            let arch x front back y baseY =
                [|p x (y-0.31) front; p x y (front+0.58); p x (y+0.18) (back-0.71)
                  p x (y-0.04) back; p x baseY (back-0.35); p x (baseY-0.15) (front+0.49)|]
            let wings =
                [| arch 1.49 0.11 6.01 0.91 -0.75; arch 2.39 1.35 6.56 1.01 -0.53
                   arch 3.17 3.60 7.26 1.29 -0.27; arch 4.10 3.93 7.86 1.40 0.01 |]
            b.Loft(wings,true,true,seam)
            for s in 0..2 do
                let a,c = wings.[s],wings.[s+1]
                for f in [0;1;2;3;5] do
                    let g = (f+1)%6
                    let paint = if f=0 then cream elif f=1 && s<>1 then ivory elif f=3 then steel else petrol
                    bentPanel b a c ((f+5)%6) f g ((g+1)%6) (p 2.45 0.2 3.48) 0.038 0.046 deep paint false
            beam b (p 1.87 0.10 0.99) (p 3.18 0.32 3.86) 0.077 bronze
            beam b (p 1.69 0.23 5.76) (p 3.38 0.48 7.39) 0.106 steel
            beam b (p 1.85 0.16 1.19) (p 3.17 0.36 3.98) 0.034 blue
            for i in 0..4 do
                let t = float i * 0.18
                beam b (p (2.02+t) 0.24 (1.30+2.2*t)) (p (2.02+t) 0.56 (1.68+2.2*t)) 0.047 deep

            // D/AA-Kennung auf beiden Schultern. Nur Fugen, Deckel und Befestigungen rosten.
            let sign = p 1.86 1.086 -2.94
            block 1.86 0.982 -2.94 0.394 0.085 0.774 deep
            b.Box(sign,Vec3(0.38,0.032,0.758),cream)
            AttendanceMeshes.registry b (sign+p 0.321 0.037 (side*0.64)) (Vec3.unitZ*(-side*0.41)) (p -0.45 0.0 0.0) Vec3.unitY
            for j in 0..19 do
                let h = hashOf seed j 71
                let x = 1.51 + 0.69 * share h 1000
                let z,d = if j<10 then -3.69,1.0 else -2.19,-1.0
                b.TriangleOutward(p (x-0.028) 1.12 z,p (x+0.033) 1.12 z,p x 1.12 (z+d*(0.022+0.175*share h 1)),
                                  sign, if j%3=0 then primer else rustRun)
            // Deckplatten für die vier Frachtkisten hinter den Schildfassungen.
            block 1.32 1.085 4.26 0.39 0.065 0.778 petrol
            for x in [1.01;1.63] do
                block x 1.168 4.26 0.03 0.029 0.80 bronze
                for z in [3.58;4.26;4.94] do block x 1.20 z 0.028 0.017 0.058 amber
            if side<0.0 then
                sinMark b (p 1.56 1.15 3.66) (p 1.09 1.15 3.66) (p 1.09 1.15 4.04) (p 1.56 1.15 4.04)
                    (p 1.32 1.07 3.86) 0.005
            block 1.92 1.089 0.66 0.255 0.062 0.384 petrol
            for z in [0.46;0.66;0.86] do block 1.92 1.158 z 0.212 0.012 0.045 iron
            stormDrive b parts drive (snd stormHull.Engines.[0]) ivory
            // Täuschkörperkassette oben außen auf der ersten Gondelschale.
            flarePlates.[retroIndex] <- PlayerKit.flareCassette b kit stormHull.FlareMounts.[retroIndex] 0.05
            b.Box((if side<0.0 then stormHull.PortLight else stormHull.StarboardLight),Vec3(0.045,0.067,0.08),
                  (if side<0.0 then portRed else starGreen))
        b, parts, { Torpedo = torpedoPlates; Flare = flarePlates }

    /// Sturmfalke als Mesh mit den Vertexbereichen der Werferplatten (für die Freiraumtests).
    let stormMounted () : MeshData * LauncherPlates =
        let b, parts, plates = stormParts ()
        (b.Build() |> PlayerNormals.finish parts), plates

    let stormFalcon () : MeshData = fst (stormMounted ())

    // Die Sozialraupe besteht aus fünf gerundeten Druckmodulen. Dunkle Faltenbälge
    // und blau beleuchtete Leitungen bleiben in den Zwischenräumen sichtbar.
    let raupeHull =
        { Engines = ShipHardpoints.raupeDrives
          PortLight = Vec3(-6.64,0.12,-0.43)
          StarboardLight = Vec3(6.64,0.12,-0.43)
          Beacon = Vec3(0.0,2.77,-8.60)
          Retros = pair 1.91 -0.75 -9.93
          Shield = pair 4.95 1.91 0.53
          Armour = pair 4.95 1.91 -1.60
          Relay = Vec3(0.0,2.62,-3.24)
          // Bausatz Klasse II. Torpedos an den vorderen Flanken des Führerstands auf einer
          // Seitenkiste über der Bremsdüse, Start nach vorn; Täuschkörper oben außen auf dem
          // letzten Modul, unter dem Schwenkbereich der Dachlafette.
          TorpedoMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 2.40, 0.10, -9.25)) (Vec3(0.0, 0.0, -1.0)) (Vec3(side, 0.0, 0.0))
                     (PlayerKit.torpedoSpace PlayerKit.classII) |]
          FlareMounts =
            [| for side in [ -1.0; 1.0 ] ->
                 PlayerKit.mount (Vec3(side * 1.396, 2.086, 9.65)) (Vec3(side * 0.50, 0.45, 0.75))
                     (Vec3(side * 0.556, 0.831, 0.0)) (PlayerKit.flareSpace PlayerKit.classII) |] }

    let private raupeIvory = MeshColor.rgb 0.704 0.669 0.555
    let private raupeGraphite = MeshColor.rgb 0.032 0.051 0.055
    let private raupeTeal = MeshColor.rgb 0.094 0.277 0.264
    let private raupeCopper = MeshColor.metal 0.45 0.245 0.115
    let private raupeIce = MeshColor.glow 0.13 0.65 1.0 0.91

    // Eingezogene Landestützen mit Gelenkbolzen, Kolben und geteilten Fußplatten.
    let private landingStrut (b: MeshBuilder) (parts: RoundParts) side z =
        let p x y dz = Vec3(side*x,y,z+dz)
        let hip = p 1.96 -1.55 0.0
        let knee = p 2.45 -2.91 0.34
        let ankle = p 2.67 -3.69 -0.03
        let drumX b c radius half color = parts.Add(b, fun () -> drumX b c radius half color)
        drumX b hip 0.68 0.42 raupeGraphite
        drumX b (p 2.36 -1.55 0.0) 0.56 0.114 AttendanceMeshes.cream
        drumX b (p 2.48 -1.55 0.0) 0.35 0.052 raupeCopper
        beam b hip knee 0.29 seam
        beam b (p 2.19 -1.83 0.04) (p 2.47 -2.61 0.24) 0.322 raupeIvory
        beam b (p 2.52 -2.05 0.06) (p 2.67 -2.48 0.19) 0.096 raupeTeal
        for offset in [-0.28;0.28] do
            beam b (knee + Vec3.unitZ*offset) (ankle + Vec3.unitZ*offset) 0.094 alloy
        drumX b knee 0.334 0.31 steel
        drumX b (p 2.78 -2.91 0.34) 0.178 0.044 raupeCopper
        b.Box(ankle,Vec3(0.32,0.15,0.42),AttendanceMeshes.petrol)
        for offset in [-0.34;0.34] do
            let toe = p 2.87 -3.95 (offset-0.03)
            beam b ankle toe 0.129 steel
            b.Box(toe,Vec3(0.36,0.113,0.215),rubber)
            b.Box(toe+Vec3.unitY*0.112,Vec3(0.31,0.04,0.196),iron)

    let private cargoSegment (b: MeshBuilder) (parts: RoundParts) (kit: KitSize) i z =
        let petrol, cream = AttendanceMeshes.petrol, AttendanceMeshes.cream
        let n = 16
        let ring dz r = oval n 0.0 0.0 (z+dz) r r
        let axis = Vec3(0.0,0.0,z)
        let plates = [|ring -1.66 2.26; ring -1.29 2.49; ring 1.29 2.49; ring 1.66 2.26|]
        parts.Add(b, fun () -> b.Loft(plates,false,(i=4),seam))
        // Umlaufender petrolfarbener Gürtel, helle Decks und dunkler Kiel.
        for j in 0..n-1 do
            let k = (j+1)%n
            let h = hashOf 691 i j
            let main =
                if j=8 || j=15 then petrol
                elif j=9 || j=14 then raupeTeal
                elif j>=10 then iron
                elif i=1 && (j=2 || j=5) then raupeTeal
                elif h%7=0 then cream
                else raupeIvory
            for s in 0..2 do
                let a,c = plates.[s],plates.[s+1]
                let paint = if s=1 then main elif j>=8 then iron elif s=0 then cream else alloy
                ringPanel b axis a c j k 0.026 0.049 raupeGraphite paint
            // Leuchtfenster im Faltenbalg und kleine Klemmverschlüsse am Ring.
            let a = Math.PI*2.0*(float j+0.5)/float n
            let at r dz = axis + Vec3(cos a*r,sin a*r,dz)
            beam b (at 2.111 -1.935) (at 2.111 -1.815) 0.078 (if j%2=0 then raupeIce else alloy)
            if j < 8 then
                beam b (at 2.492 1.09) (at 2.492 1.25) 0.054 (if h%3=0 then scorch else steel)
        parts.Add(b, fun () ->
            b.Loft([|ring -2.12 2.22;ring -2.05 2.05;ring -1.71 2.05;ring -1.64 2.22|],false,false,rubber))
        for dz in [-2.075;-1.685] do
            parts.Add(b, fun () ->
                b.Loft([|ring (dz-0.07) 2.12;ring (dz-0.038) 2.31;ring (dz+0.045) 2.31;ring (dz+0.07) 2.12|],false,false,raupeGraphite))
        parts.Add(b, fun () -> b.Loft([|ring -1.32 2.54;ring -1.24 2.54|],false,false,raupeCopper))
        for side in [-1.0;1.0] do
            let p x y dz = Vec3(side*x,y,z+dz)
            landingStrut b parts side z
            // Bullaugen über dem dunkelgrünen Scheuerstreifen; am vorderen Modul endet die Reihe
            // vor der Einstiegsluke.
            if i=0 then b.Box(p 2.493 0.242 0.37,Vec3(0.07,0.20,0.57),steel)
            else b.Box(p 2.493 0.242 0.0,Vec3(0.07,0.20,0.94),steel)
            for k in (if i=0 then [0..2] else [-2..2]) do
                let dz = float k*0.36
                let pane x h w color =
                    b.PolygonOutward([|p x (0.25-h) (dz-w);p x (0.25+h) (dz-w)
                                       p x (0.25+h) (dz+w);p x (0.25-h) (dz+w)|],axis,color)
                pane 2.567 0.144 0.155 rubber
                pane 2.571 0.087 0.112 (if (i+k)%3=0 then amber else gunLamp)
            // Wartungsklappe des Bausatzes auf den äußeren Modulen; darunter läuft Rost aus.
            if i=0 || i=3 then
                let v = p 2.02 1.38 0.0
                let normal = Vec3(side*0.831,0.556,0.0)
                let tangent = Vec3(-side*0.556,0.831,0.0)
                PlayerKit.hatch b parts kit (v+normal*0.055) normal Vec3.unitZ 0.40 0.66 (if i=3 then cream else raupeTeal) iron
                let corner = v+normal*0.090-tangent*0.30
                for j in 0..6 do
                    let q = corner + Vec3.unitZ*(0.12*float j-0.41)
                    b.TriangleOutward(q,q+Vec3.unitZ*0.038,q+tangent*(0.035*float (j%4+1)),axis,rustRun)
            // Genormte Einstiegsluke als Größenanker am vorderen Modul: mannshohe helle Tür mit
            // gelbem Rahmen auf der beleuchteten Flanke knapp über der Mittellinie, zum Führerstand
            // hin vor dem Gondeleinlauf. Ein flacher Schleusenkasten trägt sie über die Wölbung,
            // drei Trittstufen folgen auf der Facette darunter vor den Landestützen.
            if i=0 then
                let facet degrees =
                    let a = degrees*Math.PI/180.0
                    Vec3(side*cos a, sin a, 0.0), Vec3(-side*sin a, cos a, 0.0)
                let doorNormal, doorUp = facet 6.0
                let stepNormal, stepUp = facet -33.75
                let skin = 2.49*cos (Math.PI/16.0) + 0.049
                let door = axis + doorNormal*(2.49+0.061) - Vec3.unitZ*0.88
                let lockDepth = 0.32
                orientedBox b (door - doorNormal*(lockDepth*0.5+0.002)) Vec3.unitZ doorUp doorNormal
                    (Vec3(PlayerKit.boardingHalfWidth*kit.Scale, PlayerKit.boardingHalfHeight*kit.Scale, lockDepth*0.5)) petrol
                let steps = axis + stepNormal*skin + stepUp*0.38 - Vec3.unitZ*1.05
                PlayerKit.boardingHatch b parts kit door doorNormal doorUp steps stepNormal (-stepUp) cream hazard


    let private transporterCab (b: MeshBuilder) (parts: RoundParts) (kit: KitSize) (torpedoPlates: (int * int)[]) =
        let petrol, cream = AttendanceMeshes.petrol, AttendanceMeshes.cream
        let chins =
            [| -12.02,-0.46,0.67,0.47; -11.64,-0.27,1.32,0.99; -10.62,-0.06,1.98,1.68
               -9.48,0.0,2.26,2.10; -8.46,0.0,2.33,2.26; -8.00,0.0,2.18,2.13 |]
        let frames = chins |> Array.map (fun (z,y,w,h) -> oval 16 0.0 y z w h)
        // Schnittnormale der Ellipse eines Spants; längs gekippt um die Verjüngung zum Nachbarn.
        let ellipseNormal s (q: Vec3) =
            let _,y,w,h = chins.[s]
            Vec3.normalize (Vec3(q.X/(w*w), (q.Y-y)/(h*h), 0.0))
        let skinNormal s (q: Vec3) (along: Vec3) = PlayerNormals.surfaceNormal (ellipseNormal s q) along
        parts.Add(b, fun () -> b.Loft(frames,true,true,seam))
        // Die Frontscheiben ziehen sich von der Schnauze bis über beide Schultern. Der runde
        // Kanzelrahmen des Bausatzes folgt der Wölbung der dunkelblauen Glaskanzel.
        let glass tint = MeshColor.glass (0.008+tint) (0.038+1.5*tint) (0.095+2.5*tint) 0.13
        for s in 0..frames.Length-2 do
            let a,c = frames.[s],frames.[s+1]
            for j in 0..15 do
                let k = (j+1)%16
                let window = (s<2 && j<8) || (s=2 && j>=1 && j<=6)
                let paint =
                    if window then glass (if j%3=1 then 0.025 elif s=0 then 0.0 else 0.013)
                    elif j=8 || j=15 || s=4 then petrol
                    elif j>=10 && j<14 then iron
                    elif j=9 || j=14 then cream
                    else raupeIvory
                let mid = Vec3(0.0,-0.27,(a.[0].Z+c.[0].Z)*0.5)
                let za, zc = [| a.[j]; a.[k] |], [| c.[j]; c.[k] |]
                let normals (row: Vec3[]) s' = Array.init 2 (fun m -> skinNormal s' row.[m] (zc.[m]-za.[m]))
                PlayerNormals.panel b za (normals za s) zc (normals zc (s+1)) mid 0.016 0.04 raupeGraphite paint false
                if window then
                    let strut m =
                        let along = c.[m]-a.[m]
                        PlayerKit.canopyFrame b parts kit [| a.[m]; c.[m] |] [| skinNormal s a.[m] along; skinNormal (s+1) c.[m] along |] 0.04 cream
                    if j%2=0 || (s=2 && j=1) then strut j
                    if s>0 then
                        PlayerKit.canopyFrame b parts kit [| c.[j]; c.[k] |]
                            [| ellipseNormal (s+1) c.[j]; ellipseNormal (s+1) c.[k] |] 0.04 raupeIvory
                    if j=7 || (s=2 && j=6) then strut k
        b.Box(Vec3(0.0,-0.488,-12.018),Vec3(0.48,0.28,0.078),iron)
        for k in -2..2 do
            b.Box(Vec3(float k*0.17,-0.49,-12.10),Vec3(0.049,0.19,0.015),rubber)
        for side in [-1.0;1.0] do
            let p x y z = Vec3(side*x,y,z)
            // Kurze Fühler und zwei warme Suchscheinwerfer.
            let stem,tip = p 0.90 1.85 -9.12,p 1.37 3.02 -9.60
            beam b stem tip 0.029 iron
            beam b (stem-Vec3.unitY*0.24) (Vec3.lerp stem tip 0.31) 0.10 raupeCopper
            b.Box(tip,Vec3(0.041,0.069,0.049),alloy)
            let lamp z r = oval 12 (side*1.58) -0.41 z r r
            parts.Add(b, fun () ->
                b.Loft([|lamp -10.29 0.51;lamp -11.04 0.44;lamp -11.48 0.315|],true,false,raupeTeal)
                b.Loft([|lamp -11.48 0.336;lamp -11.65 0.315;lamp -11.67 0.251|],false,true,raupeCopper))
            b.Loft([|lamp -11.68 0.228;lamp -11.742 0.156|],false,true,MeshColor.glow 1.0 0.82 0.46 1.0)
            // Bohrung am Hardpoint, dahinter der runde Lafettenmantel des Bausatzes.
            let gun = if side<0.0 then ShipHardpoints.raupeGunLeft else ShipHardpoints.raupeGunRight
            PlayerKit.gunBore b parts kit gun 0.22 0.25 iron alloy raupeCopper raupeIce
            let index = if side<0.0 then 0 else 1
            let nozzle = raupeHull.Retros.[index]
            PlayerKit.retroBore b parts kit nozzle 0.17 0.30 steel
            beam b (nozzle+Vec3.unitZ*0.22) (p 1.80 -0.72 -8.52) 0.241 petrol
            // Gerundete Seitenkiste an der Führerstandsflanke trägt die verschlossene Torpedoplatte.
            let chest z w bottom top = rounded (side*1.95) z w bottom top
            parts.Add(b, fun () ->
                b.Loft([|chest -10.25 0.16 -0.15 0.35; chest -10.08 0.43 -0.35 0.55
                         chest -8.42 0.43 -0.35 0.55; chest -8.25 0.20 -0.20 0.45|],true,true,petrol))
            torpedoPlates.[index] <- PlayerKit.torpedoPlate b kit raupeHull.TorpedoMounts.[index]
        parts.Add(b, fun () -> drumY b raupeHull.Beacon 0.23 2.11 2.29 petrol)
        beam b (Vec3(0.0,2.25,-8.60)) raupeHull.Beacon 0.055 steel
        b.Box(raupeHull.Beacon,Vec3(0.052,0.057,0.052),white)

    let private transporterPod (b: MeshBuilder) (parts: RoundParts) (exit: Vec3) radius =
        let side = float (sign exit.X)
        let petrol, cream = AttendanceMeshes.petrol, AttendanceMeshes.cream
        let p x y z = Vec3(side*x,y,z)
        let cross z r = oval 16 exit.X exit.Y z r r
        let inlet = Vec3(exit.X,exit.Y,-3.69)
        let core =
            [|cross inlet.Z 1.32;cross -3.27 1.42;cross -2.63 1.63;cross 0.97 1.63
              cross 1.34 1.49;cross 1.65 1.41;cross 2.04 1.41;cross exit.Z radius|]
        parts.Add(b, fun () -> b.Loft(core,false,false,raupeGraphite))
        // Sechzehn Punkte wie der Sechzehneck-Rumpf der Gondel.
        PlayerKit.ringNozzleWith 16 b parts inlet (Vec3(0.0,0.0,-1.0)) 1.32
        PlayerKit.ringNozzleWith 16 b parts exit Vec3.unitZ radius
        // Geschlossene Überstiege verbinden Antrieb und Frachtrumpf.
        for z in [-2.27;0.69] do
            b.Box(p 2.91 0.02 z,Vec3(0.91,0.77,0.67),iron)
            for i in 0..2 do
                b.Box(p (2.50+float i*0.48) 0.105 z,Vec3(0.217,0.79,0.625),(if i=1 then cream else petrol))
            beam b (p 2.35 0.93 z) (p 3.67 0.93 z) 0.058 raupeCopper
        for s in [1;2;3;5] do
            let a,c = core.[s],core.[s+1]
            for j in 0..15 do
                let k = (j+1)%16
                let paint =
                    if s=5 then (if j%3=0 then raupeCopper else petrol)
                    elif j=8 || j=15 then petrol
                    elif j>8 then iron
                    elif s=2 then raupeIvory
                    else cream
                ringPanel b exit a c j k 0.026 0.048 raupeGraphite paint
        for z,r,col in [-3.34,1.43,raupeCopper; -2.32,1.696,steel; 1.47,1.50,alloy; 2.23,1.427,raupeCopper] do
            parts.Add(b, fun () ->
                b.Loft([|cross (z-0.09) (r-0.08);cross (z-0.06) r;cross (z+0.06) r;cross (z+0.09) (r-0.08)|],false,false,col))
        for z in [-1.60;0.53] do
            b.Box(p 4.95 1.74 z,Vec3(0.47,0.125,0.58),iron)
            b.Box(p 4.95 1.88 z,Vec3(0.43,0.03,0.53),raupeTeal)
        let lamp = if side<0.0 then raupeHull.PortLight else raupeHull.StarboardLight
        b.Box(lamp,Vec3(0.05,0.064,0.065),(if side<0.0 then portRed else starGreen))
        for dz in [-0.62;0.62] do
            b.Box(lamp + Vec3.unitZ*dz,Vec3(0.039,0.039,0.38),gunLamp)


    /// Sozialraupe im Bausatz Klasse II: Kanzelrahmen, Lafettenmäntel, Bremsdüsen, Wartungs- und
    /// Einstiegsluken wie an den Serienschiffen, dreifach groß; gerundete Module und Gondeln.
    /// Gibt den gefüllten Builder, die runden Teile und die Vertexbereiche der Werferplatten zurück.
    let private raupeParts () : MeshBuilder * RoundParts * LauncherPlates =
        let b = MeshBuilder()
        let parts = RoundParts()
        let kit = PlayerKit.classII
        let torpedoPlates = Array.create raupeHull.TorpedoMounts.Length (0, 0)
        let flarePlates = Array.create raupeHull.FlareMounts.Length (0, 0)
        let petrol, cream = AttendanceMeshes.petrol, AttendanceMeshes.cream
        transporterCab b parts kit torpedoPlates
        ShipHardpoints.raupeSections |> Array.iteri (cargoSegment b parts kit)
        for i in 0..1 do
            let exit,r = raupeHull.Engines.[i]
            transporterPod b parts exit r
        let tail,radius = raupeHull.Engines.[2]
        let tailRing z r = oval 24 0.0 0.0 z r r
        parts.Add(b, fun () ->
            b.Loft([|tailRing 10.74 2.26;tailRing 11.15 2.12;tailRing 11.39 1.77;tailRing tail.Z radius|],false,false,iron)
            b.Loft([|tailRing 10.94 2.28;tailRing 11.17 2.23;tailRing 11.31 1.98|],false,false,petrol))
        for z in [11.53;11.81;12.09] do
            parts.Add(b, fun () ->
                b.Loft([|tailRing (z-0.084) 1.78;tailRing z 1.94;tailRing (z+0.07) 1.94|],false,false,raupeCopper))
        // Vierundzwanzig Punkte wie der Heckkonus; so bleibt die Raupe im 16-Bit-Mesh.
        PlayerKit.ringNozzleWith 24 b parts tail Vec3.unitZ radius
        // Verschlossene Täuschkörperkassetten oben außen auf dem letzten Modul.
        for i in 0..1 do
            flarePlates.[i] <- PlayerKit.flareCassette b kit raupeHull.FlareMounts.[i] 0.05
        // Schlauchbrücken an der vorderen Trennstelle. Das Deck bleibt für
        // versiegelte Fracht frei, der Mittelsteg trägt das eigene Emblem.
        for side in [-1.0;1.0] do
            let p x y z = Vec3(side*x,y,z)
            for x,y in [1.71,1.81;2.21,1.16] do
                let hose = [|p x y -5.32;p (x+0.31) (y+0.31) -5.05;p (x+0.39) (y+0.39) -4.69
                             p (x+0.27) (y+0.27) -4.03;p (x+0.39) (y+0.39) -3.64;p (x+0.31) (y+0.31) -3.09;p x y -2.91|]
                for a,c in Array.pairwise hose do beam b a c 0.10 raupeIce
                for j in [0;5] do beam b hose.[j] hose.[j+1] 0.173 steel
            b.Box(p 1.43 2.211 -2.16,Vec3(0.38,0.259,1.16),petrol)
            for x in [1.078;1.78] do b.Box(p x 2.477 -2.16,Vec3(0.032,0.028,1.17),raupeCopper)
            // Großes D/AA-Kürzel auf den Schrägflächen am Heck.
            let up = Vec3(-side*0.556,0.831,0.0)
            let normal = Vec3(side*0.831,0.556,0.0)
            let along = Vec3.unitZ*(-side)
            let center = p 2.02 1.38 9.12 + normal*0.048
            let corner u v = center+along*u+up*v
            panel b [|corner -1.02 -0.44;corner 1.02 -0.44;corner 1.02 0.44;corner -1.02 0.44|] normal 0.047 cream steel
            AttendanceMeshes.registry b (corner -0.87 -0.28+normal*0.051) (along*0.551) (up*0.56) normal
            if side<0.0 then
                sinMark b (p 1.64 2.47 -3.21) (p 1.18 2.47 -3.21) (p 1.18 2.47 -2.84) (p 1.64 2.47 -2.84)
                    (p 1.43 2.30 -3.05) 0.004
        b.Box(Vec3(0.0,2.526,-2.16),Vec3(0.628,0.146,0.62),petrol)
        b.Box(Vec3(0.0,2.467,-3.24),Vec3(0.43,0.153,0.325),steel)
        for mount in Array.append ShipHardpoints.raupeTurrets [|ShipHardpoints.raupeTurret|] do
            parts.Add(b, fun () ->
                drumY b mount 0.772 2.23 2.554 iron
                drumY b mount 0.703 2.56 2.60 raupeCopper
                drumY b mount 0.667 2.61 2.68 petrol)
        b, parts, { Torpedo = torpedoPlates; Flare = flarePlates }

    /// Sozialraupe als Mesh mit den Vertexbereichen der Werferplatten (für die Freiraumtests).
    let raupeMounted () : MeshData * LauncherPlates =
        let b, parts, plates = raupeParts ()
        (b.Build() |> PlayerNormals.finish parts), plates

    let sozialraupe () : MeshData = fst (raupeMounted ())

    /// Vertexzahl der beiden großen DAA-Rümpfe vor dem Bauen: Der Test meldet sie auch dann,
    /// wenn ein Rumpf über die 16-Bit-Grenze wächst und `Build` ihn ablehnt.
    let daaVertexCounts () =
        [| for parts in [ stormParts; raupeParts ] -> let b, _, _ = parts () in b.VertexCount |]


    /// Rümpfe in der Reihenfolge von ShipCatalog.hulls.
    /// Die Serienschiffe ohne eingebackenes Licht, für die Blender-Werkzeuge: Dort fallen Schatten und
    /// Lampenschein beim Rendern, und jede Farbe wird zu einem eigenen Material.
    let cutterBare () : MeshData = fst (cutterMounted ())
    let haulerBare () : MeshData = fst (haulerMounted ())
    let sparrowBare () : MeshData = fst (sparrowMounted ())
    let kingfisherBare () : MeshData = fst (kingfisherMounted ())
    let seriesBare = [| cutterBare; haulerBare; sparrowBare; kingfisherBare |]

    /// So viele Rümpfe am Anfang von `models` sind die Serienschiffe mit eigenem Blech im Shader.
    let seriesCount = 4
    let models = [| cutter; hauler; sparrow; kingfisher; stormFalcon; sozialraupe; KharMesh.model; ZhirMesh.model; MhorMesh.model; SkirMesh.model; NeshMesh.model; VrakMesh.model |]
    let hulls = [| cutterHull; haulerHull; sparrowHull; kingfisherHull; stormHull; raupeHull; KharMesh.hull; ZhirMesh.hull; MhorMesh.hull; SkirMesh.hull; NeshMesh.hull; VrakMesh.hull |]

/// Lebenszeichen am eigenen Schiff ohne eigene Partikel: Positionslichter, Blitzer,
/// nachglühende Düsen und Bremsdüsen. Nutzt die vorhandenen additiven Batches.
[<RequireQualifiedAccess>]
module ShipLife =
    let mutable private heat = 0.0
    let mutable private last = 0.0

    /// Düsenwärme 0..1: folgt dem Schub rasch nach oben und klingt über Sekunden ab.
    let warm (current: float) (drive: float) (dt: float) =
        if drive > current then current + (drive - current) * (1.0 - exp (-5.0 * dt))
        else max drive (current - 0.4 * dt)

    /// Doppelblitz alle 1,8 s.
    let strobe (time: float) =
        let phase = time - 1.8 * floor (time / 1.8)
        phase < 0.07 || (phase > 0.22 && phase < 0.29)

    let push
        (halo: InstanceBatch) (exhaust: InstanceBatch) (facing: Quat) (time: float) (hull: PlayerHull)
        (position: Vec3) (rotation: Quat) (drive: float) (braking: float) =
        let glow (local: Vec3) size r g b =
            let p = position + Quat.rotateVec3 rotation local
            InstanceBatch.pushTRS halo p.X p.Y p.Z facing.X facing.Y facing.Z facing.W size size size r g b 1.0
        let breathe = 0.85 + 0.15 * sin (time * 2.3)
        glow hull.PortLight 0.34 (0.75 * breathe) (0.06 * breathe) (0.03 * breathe)
        glow hull.StarboardLight 0.34 (0.04 * breathe) (0.62 * breathe) (0.24 * breathe)
        if strobe time then glow hull.Beacon 0.55 0.85 0.9 1.0

        // Nachglühen: die Glocken bleiben nach dem Schub noch einige Sekunden warm.
        let dt = max 0.0 (min 0.1 (time - last))
        last <- time
        heat <- warm heat (min 1.0 drive) dt
        let afterglow = max 0.0 (heat - min 1.0 drive)
        if afterglow > 0.02 then
            // Die Bio-Antriebe glühen violett und jadegrün nach, Metallglocken orange.
            let r, g, b =
                if obj.ReferenceEquals(hull, KharMesh.hull) then 0.92, 0.20, 1.10
                elif obj.ReferenceEquals(hull, ZhirMesh.hull) then 0.14, 1.05, 0.62
                elif obj.ReferenceEquals(hull, MhorMesh.hull) then 1.20, 0.46, 0.08
                elif obj.ReferenceEquals(hull, SkirMesh.hull) then 1.22, 0.22, 0.12
                elif obj.ReferenceEquals(hull, NeshMesh.hull) then 0.72, 0.92, 1.24
                elif obj.ReferenceEquals(hull, VrakMesh.hull) then 1.00, 1.12, 0.12
                else 1.25, 0.40, 0.05
            for engine, radius in hull.Engines do
                glow (engine + Vec3(0.0, 0.0, 0.04)) (radius * 1.82) (r * afterglow) (g * afterglow) (b * afterglow)

        // Bremsdüsen feuern nach vorn, solange die Bremse Fahrt abbaut.
        if braking > 0.02 then
            let reverse = rotation * Quat.fromAxisAngle Vec3.unitY Math.PI
            let length = (0.35 + 0.75 * braking) * (0.9 + 0.1 * sin (time * 83.0))
            for nozzle in hull.Retros do
                let c = position + Quat.rotateVec3 rotation (Vec3(nozzle.X, nozzle.Y, nozzle.Z - length * 0.5))
                InstanceBatch.pushTRS exhaust c.X c.Y c.Z reverse.X reverse.Y reverse.Z reverse.W 0.13 0.13 length (0.55 * braking) (0.75 * braking) (1.0 * braking) 1.0
                glow (nozzle - Vec3(0.0, 0.0, 0.03)) 0.30 (0.35 * braking) (0.55 * braking) (0.8 * braking)
