namespace SpaceEngine

open System
open System.Collections.Generic

/// Farbpalette der Korsarenflotte »Nox«: dunkles Graphit-Anthrazit, karmesinrote
/// Kriegsstreifen, weißer Totenschädel, bernsteinfarbene Panzerkanzeln und glutrote Düsen.
module internal NoxLivery =
    let seam = MeshColor.rgb 0.008 0.009 0.011
    let charcoal = MeshColor.rgb 0.024 0.026 0.030
    let armor = MeshColor.rgb 0.056 0.060 0.066
    let ash = MeshColor.rgb 0.118 0.122 0.130
    let steel = MeshColor.metal 0.24 0.245 0.255
    let gunmetal = MeshColor.metal 0.16 0.17 0.19
    let rustSteel = MeshColor.metal 0.22 0.175 0.145
    let brass = MeshColor.metal 0.36 0.25 0.11
    let rubber = MeshColor.rubber 0.020 0.022 0.026
    let crimson = MeshColor.rgb 0.36 0.036 0.030
    let darkRed = MeshColor.rgb 0.21 0.022 0.020
    let bone = MeshColor.rgb 0.52 0.50 0.46
    let canopy = MeshColor.glass 0.08 0.042 0.014 0.16
    let amber = MeshColor.glow 1.0 0.48 0.12 0.90
    let ember = MeshColor.glow 1.0 0.26 0.06 1.0
    let emberWall = MeshColor.glow 0.55 0.11 0.03 0.58
    let hotCore = MeshColor.glow 1.0 0.78 0.36 1.0
    let redEye = MeshColor.glow 1.0 0.10 0.05 0.95

/// Merkt sich Vertexbereiche gekrümmter/runder Bauteile (Düsen, Rohre, Kanzeln, Schüsseln).
type internal SmoothTracker() =
    let ranges = ResizeArray<int * int>()
    member _.Ranges = ranges
    member _.Add(b: MeshBuilder, draw: unit -> unit) =
        let first = b.VertexCount
        draw ()
        if b.VertexCount > first then ranges.Add((first, b.VertexCount - first))

/// Leichte Jäger und Drohnen des Korsaren-Kartells »Nox«. Maße in Metern, Bug -Z, oben +Y.
[<RequireQualifiedAccess>]
module NoxWingMeshes =
    open NoxLivery
    let private sides = [| -1.; 1. |]
    let private pair x y z = sides |> Array.map (fun s -> Vec3(s * x, y, z))
    let private rib = ProceduralMeshes.hullSection
    let private hull = AetherTrafficMeshes.shell
    let private beam = ProceduralMeshes.beam

    let private cosHard = cos (48.0 * Math.PI / 180.0)
    let private minShare = 0.05

    /// Glättet Flächennormalen innerhalb vorgemerkter runder Bereiche (Position & Farbe unverändert).
    let internal smoothMesh (tracker: SmoothTracker) (mesh: MeshData) : MeshData =
        let v = mesh.Vertices
        for first, count in tracker.Ranges do
            let triangles = count / 3
            if triangles > 0 then
                let pos i = Vec3(float v.[i * 10], float v.[i * 10 + 1], float v.[i * 10 + 2])
                let faceNormal = Array.create triangles Vec3.zero
                let weight = Array.create triangles 0.0
                for t in 0 .. triangles - 1 do
                    let i = first + 3 * t
                    let p0 = pos i
                    let raw = Vec3.cross (pos (i + 1) - p0) (pos (i + 2) - p0)
                    let area = Vec3.length raw * 0.5
                    weight.[t] <- area
                    faceNormal.[t] <- if area > 1e-14 then Vec3.normalize raw else Vec3.zero
                let groups = Dictionary<string, ResizeArray<int>>()
                for k in 0 .. triangles * 3 - 1 do
                    let i = first + k
                    let key = string v.[i * 10] + "|" + string v.[i * 10 + 1] + "|" + string v.[i * 10 + 2]
                    match groups.TryGetValue key with
                    | true, list -> list.Add k
                    | _ ->
                        let list = ResizeArray<int>()
                        list.Add k
                        groups.[key] <- list
                let accepted = ResizeArray<int>()
                for group in groups.Values do
                    for k in group do
                        let own = faceNormal.[k / 3]
                        if Vec3.lengthSq own > 0.5 then
                            accepted.Clear()
                            let mutable largest = 0.0
                            for other in group do
                                let t = other / 3
                                if Vec3.dot faceNormal.[t] own >= cosHard then
                                    accepted.Add t
                                    largest <- max largest weight.[t]
                            let mutable sum = Vec3.zero
                            for t in accepted do
                                if weight.[t] >= minShare * largest then sum <- sum + faceNormal.[t] * weight.[t]
                            let n = if Vec3.lengthSq sum > 1e-24 then Vec3.normalize sum else own
                            let i = (first + k) * 10
                            v.[i + 3] <- float32 n.X
                            v.[i + 4] <- float32 n.Y
                            v.[i + 5] <- float32 n.Z
        mesh

    let private smoothTri (b: MeshBuilder) (p0: Vec3, n0: Vec3) (p1: Vec3, n1: Vec3) (p2: Vec3, n2: Vec3) color =
        let g = Vec3.cross (p1 - p0) (p2 - p0)
        if Vec3.lengthSq g > 1e-14 then
            if Vec3.dot g (n0 + n1 + n2) >= 0.0 then
                b.Vertex(p0, n0, color)
                b.Vertex(p1, n1, color)
                b.Vertex(p2, n2, color)
            else
                b.Vertex(p0, n0, color)
                b.Vertex(p2, n2, color)
                b.Vertex(p1, n1, color)

    let private smoothQuad (b: MeshBuilder) a0 a1 c1 c0 color =
        smoothTri b a0 a1 c1 color
        smoothTri b a0 c1 c0 color

    let private surfNormal (section: Vec3) (along: Vec3) =
        let tangent = Vec3(-section.Y, section.X, 0.0)
        let n = Vec3.cross tangent along
        if Vec3.lengthSq n < 1e-18 then section
        else
            let n = Vec3.normalize n
            if Vec3.dot n section < 0.0 then -n else n

    /// 14-punktiges Spantenprofil mit elliptisch gewölbten Schultern (3 oben, 2 unten) für feine Lichtkanten.
    let internal chamferSection x z width bottom top =
        let bevel = (top - bottom) * 0.25
        let a = width * 0.27
        let inner = width * 0.73
        let corner (cx: float) cy sx sy t =
            let ang = t * Math.PI * 0.5
            let p = Vec3(cx + sx * a * sin ang, cy + sy * bevel * cos ang, z)
            let raw = Vec3(sx * bevel * sin ang, sy * a * cos ang, 0.0)
            let n = if Vec3.lengthSq raw > 1e-18 then Vec3.normalize raw else Vec3(sx * sin ang, sy * cos ang, 0.0)
            p, n
        let arc cx cy sx sy steps t0 t1 =
            Array.init (steps + 1) (fun i -> corner cx cy sx sy (t0 + (t1 - t0) * float i / float steps))
        let ulx, urx = x - inner, x + inner
        let uy, ly = top - bevel, bottom + bevel
        let zones =
            [| [| corner ulx uy -1.0 1.0 0.0; corner urx uy 1.0 1.0 0.0 |]          // 0 Deck
               arc urx uy 1.0 1.0 3 0.0 1.0                                        // 1 obere Schulter Stb
               [| corner urx uy 1.0 1.0 1.0; corner urx ly 1.0 -1.0 1.0 |]         // 2 Flanke Stb
               arc urx ly 1.0 -1.0 2 1.0 0.0                                       // 3 untere Kimm Stb
               [| corner urx ly 1.0 -1.0 0.0; corner ulx ly -1.0 -1.0 0.0 |]       // 4 Kiel
               arc ulx ly -1.0 -1.0 2 0.0 1.0                                      // 5 untere Kimm Bb
               [| corner ulx ly -1.0 -1.0 1.0; corner ulx uy -1.0 1.0 1.0 |]       // 6 Flanke Bb
               arc ulx uy -1.0 1.0 3 1.0 0.0 |]                                    // 7 obere Schulter Bb
        zones

    /// Glatter Rumpf mit abgerundeten Schultern und analytischen Normalen (Deck flach, Kanten seidenweich).
    let internal chamferHull (b: MeshBuilder) (profile: (float * float * float * float)[]) x deck shoulder flank bottom =
        let sections = profile |> Array.map (fun (z, w, lo, hi) -> chamferSection x z w lo hi)
        let zoneColors = [| deck; shoulder; flank; bottom; bottom; bottom; flank; shoulder |]
        let ringPts (sec: (Vec3 * Vec3)[][]) =
            let pts = ResizeArray<Vec3>()
            for z in 0 .. 7 do
                for j in 0 .. sec.[z].Length - 2 do pts.Add(fst sec.[z].[j])
            pts.ToArray()
        let center (pts: Vec3[]) =
            let mutable s = Vec3.zero
            for p in pts do s <- s + p
            s * (1.0 / float pts.Length)
        for i in 0 .. sections.Length - 2 do
            let a, c = sections.[i], sections.[i + 1]
            for f in 0 .. 7 do
                let col = zoneColors.[f]
                let za, zc = a.[f], c.[f]
                let flat = (f = 0 || f = 2 || f = 4 || f = 6)
                for j in 0 .. za.Length - 2 do
                    let pa0, na0 = za.[j]
                    let pa1, na1 = za.[j + 1]
                    let pc0, nc0 = zc.[j]
                    let pc1, nc1 = zc.[j + 1]
                    if flat then
                        let raw = Vec3.cross (pa1 - pa0) (pc0 - pa0)
                        let inside = (center (ringPts a) + center (ringPts c)) * 0.5
                        let outDir = (pa0 + pa1 + pc0 + pc1) * 0.25 - inside
                        let n =
                            if Vec3.lengthSq raw > 1e-18 then
                                let nn = Vec3.normalize raw
                                if Vec3.dot nn outDir >= 0.0 then nn else -nn
                            else na0
                        smoothQuad b (pa0, n) (pa1, n) (pc1, n) (pc0, n) col
                    else
                        let n0 = surfNormal na0 (pc0 - pa0)
                        let n1 = surfNormal na1 (pc1 - pa1)
                        let n2 = surfNormal nc0 (pc0 - pa0)
                        let n3 = surfNormal nc1 (pc1 - pa1)
                        smoothQuad b (pa0, n0) (pa1, n1) (pc1, n3) (pc0, n2) col
        let firstPts = ringPts sections.[0]
        let secondPts = ringPts sections.[1]
        b.PolygonOutward(firstPts, center secondPts, flank)
        let lastPts = ringPts sections.[sections.Length - 1]
        let prevPts = ringPts sections.[sections.Length - 2]
        b.PolygonOutward(lastPts, center prevPts, flank)

    /// 8-kantige, konisch verjüngte und glatt schattierte Strebe/Gliedmaße.
    let internal octBeam (smooth: SmoothTracker) (b: MeshBuilder) (a: Vec3) (c: Vec3) r0 r1 color =
        let d = c - a
        let len = Vec3.length d
        if len > 1e-6 then
            let axis = d * (1.0 / len)
            let refV = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
            let right = Vec3.normalize (Vec3.cross axis refV)
            let up = Vec3.cross axis right
            let ring (p: Vec3) r =
                Array.init 8 (fun i ->
                    let t = 2.0 * Math.PI * float i / 8.0
                    p + right * (cos t * r) + up * (sin t * r))
            smooth.Add(b, fun () -> b.Loft([| ring a r0; ring c r1 |], true, true, color))

    /// 12-eckige gepanzerte Sensorkuppel mit Messing-Kragring und glühender Optik.
    let internal sensorDome (smooth: SmoothTracker) (b: MeshBuilder) (origin: Vec3) (normal: Vec3) radius =
        let n = Vec3.normalize normal
        let refV = if abs n.Y > 0.9 then Vec3.unitX else Vec3.unitY
        let right = Vec3.normalize (Vec3.cross n refV)
        let up = Vec3.cross n right
        let ring h r =
            Array.init 12 (fun i ->
                let t = 2.0 * Math.PI * float i / 12.0
                origin + n * h + right * (cos t * r) + up * (sin t * r))
        smooth.Add(b, fun () ->
            b.Loft([| ring 0.0 (radius * 1.12); ring (radius * 0.24) (radius * 1.02) |], true, false, brass)
            b.Loft([| ring (radius * 0.22) (radius * 0.92); ring (radius * 0.56) (radius * 0.72)
                      ring (radius * 0.78) (radius * 0.38) |], false, true, gunmetal))
        b.PolygonOutward(ring (radius * 0.80) (radius * 0.26), origin - n, redEye)

    /// Piloten-Innenleben hinter Panzerglas: dunkle Kopfstütze & glühender HUD-Konsolenstreifen.
    let internal cockpitInterior (b: MeshBuilder) x y z scale =
        b.Box(Vec3(x, y, z + 0.30 * scale), Vec3(0.24 * scale, 0.30 * scale, 0.14 * scale), rubber)
        b.Box(Vec3(x, y - 0.16 * scale, z - 0.42 * scale), Vec3(0.32 * scale, 0.06 * scale, 0.18 * scale), seam)
        b.Box(Vec3(x, y - 0.09 * scale, z - 0.48 * scale), Vec3(0.24 * scale, 0.04 * scale, 0.04 * scale), amber)

    /// Kompakter 4-Düsen-RCS-Steuerblock (Gunmetal + versenkte Bohrungen).
    let internal rcsCluster (b: MeshBuilder) (p: Vec3) side scale =
        b.Box(p, Vec3(0.16 * scale, 0.14 * scale, 0.32 * scale), gunmetal)
        for dz in [ -0.14; 0.14 ] do
            b.Box(p + Vec3(side * 0.15 * scale, 0.04 * scale, dz * scale), Vec3(0.03 * scale, 0.045 * scale, 0.045 * scale), seam)
            b.Box(p + Vec3(0.0, 0.13 * scale, dz * scale), Vec3(0.045 * scale, 0.03 * scale, 0.045 * scale), seam)

    let hornisseDrives = pair 1.25 0.05 6.20 |> Array.map (fun p -> p, 0.62)
    let hornisseLights = pair 5.95 0.0 4.10
    let wespeDrives = pair 1.45 0.06 5.80 |> Array.map (fun p -> p, 0.72)
    let wespeLights = pair 4.55 0.0 3.20
    let zikadeDrives = pair 1.35 0.04 5.40 |> Array.map (fun p -> p, 0.56)
    let zikadeLights = pair 4.25 0.0 2.65
    let moskitoDrives = pair 0.68 0.02 4.30 |> Array.map (fun p -> p, 0.42)
    let moskitoLights = pair 3.55 0.0 2.25
    let termiteDrives = pair 0.72 0.08 2.30 |> Array.map (fun p -> p, 0.34)
    let termiteLights = pair 1.18 0.10 0.35
    let mueckeDrives = [| Vec3(0.0, 0.0, 1.80), 0.36 |]
    let mueckeLights = pair 1.42 0.0 0.25

    /// Totenschädel über gekreuzten Knochen mit ausgestellten Knochenenden und Kieferkerben.
    let internal noxSkull (b: MeshBuilder) (origin: Vec3) (across: Vec3) (up: Vec3) (normal: Vec3) =
        let pt x y = origin + across * x + up * y
        let rim = [| pt -0.88 0.84; pt 0.88 0.84; pt 1.03 0.10; pt 0.70 -0.88; pt -0.70 -0.88; pt -1.03 0.10 |]
        ProceduralMeshes.armorPanel b rim normal 0.040 darkRed seam
        let plate = [| pt -0.78 0.74; pt 0.78 0.74; pt 0.91 0.10; pt 0.60 -0.78; pt -0.60 -0.78; pt -0.91 0.10 |]
        ProceduralMeshes.armorPanel b plate normal 0.068 charcoal seam
        let inlay (pts: (float * float)[]) h color =
            let poly = pts |> Array.map (fun (x, y) -> pt x y + normal * h)
            b.PolygonOutward(poly, origin - normal, color)
        for sy in sides do
            let a, c = (-0.70, sy * -0.48), (0.70, sy * 0.48)
            inlay [| -0.76, sy * -0.42; -0.62, sy * -0.58; 0.76, sy * 0.42; 0.62, sy * 0.58 |] 0.082 bone
            for ex, ey in [ a; c ] do
                inlay [| ex - 0.12, ey - 0.12; ex + 0.12, ey - 0.12; ex + 0.12, ey + 0.12; ex - 0.12, ey + 0.12 |] 0.086 bone
        inlay [| -0.46, 0.14; -0.37, 0.54; -0.14, 0.69; 0.14, 0.69; 0.37, 0.54; 0.46, 0.14
                 0.32, -0.18; -0.32, -0.18 |] 0.098 bone
        inlay [| -0.26, -0.16; 0.26, -0.16; 0.20, -0.48; -0.20, -0.48 |] 0.098 bone
        for s in sides do
            inlay [| s * 0.08, 0.06; s * 0.32, 0.06; s * 0.28, 0.30; s * 0.10, 0.28 |] 0.112 seam
        inlay [| -0.05, -0.02; 0.05, -0.02; 0.0, -0.14 |] 0.112 seam
        for tx in [ -0.11; 0.0; 0.11 ] do
            inlay [| tx - 0.022, -0.28; tx + 0.022, -0.28; tx + 0.022, -0.46; tx - 0.022, -0.46 |] 0.112 seam

    /// Schwere Korsarendüse mit glatter 14-Kant-Glocke, Gummidichtung, Schubblättern und heißem Kern.
    let internal noxDrive (smooth: SmoothTracker) (b: MeshBuilder) (exit: Vec3) r =
        let ring dz w = ProceduralMeshes.ring(14, exit.X, exit.Y, exit.Z + dz * r, w * r, w * r)
        let back, collar, neck, lip = ring -1.98 1.04, ring -1.18 1.14, ring -0.62 1.08, ring 0.0 1.0
        let bore, mid, throat, core = ring 0.0 0.78, ring -0.28 0.63, ring -0.58 0.46, ring -0.59 0.26
        let finA, finB = ring -1.62 1.09, ring -0.32 1.00
        let petalA, petalB = ring -0.78 1.09, ring -0.04 1.01
        smooth.Add(b, fun () ->
            b.Loft([| back; collar; neck; lip |], true, false, gunmetal)
            b.Loft([| ring -1.52 1.15; ring -1.24 1.16 |], false, false, crimson)
            b.Loft([| ring -1.04 1.13; ring -0.88 1.11 |], false, false, rubber)
            b.Loft([| bore; mid; throat |], false, false, emberWall))
        for i in 0 .. 13 do
            let j = (i + 1) % 14
            b.PolygonOutward([| lip.[i]; lip.[j]; bore.[j]; bore.[i] |], exit - Vec3.unitZ, seam)
            if i % 2 = 0 then
                let normal = Vec3.normalize (lip.[i] + lip.[j] - exit * 2.0)
                ProceduralMeshes.armorPanel b [| petalA.[i]; petalA.[j]; petalB.[j]; petalB.[i] |] normal
                                              (0.092 * r) (if i % 4 = 0 then steel else gunmetal) seam
        for i in 0 .. 2 .. 12 do
            let a, c = finA.[i], finB.[i]
            let radial = Vec3.normalize (Vec3(a.X - exit.X, a.Y - exit.Y, 0.0))
            beam b (a + radial * (0.09 * r)) (c + radial * (0.06 * r)) (0.068 * r) rustSteel
        b.PolygonOutward(throat, exit - Vec3.unitZ * r, ember)
        b.PolygonOutward(core, exit - Vec3.unitZ * r, hotCore)

    let internal noxLamp (b: MeshBuilder) (p: Vec3) size =
        let s = min 0.36 size
        b.Box(p, Vec3(s, s * 0.9, s * 2.2), steel)
        b.Box(p + Vec3.unitX * (s * float (sign p.X)), Vec3(s * 0.45, s * 0.75, s * 1.65), redEye)

    let private finish (smooth: SmoothTracker) (b: MeshBuilder) (drives: (Vec3 * float)[]) (lamps: Vec3[]) lampSize =
        for p, r in drives do noxDrive smooth b p r
        for p in lamps do noxLamp b p lampSize
        smoothMesh smooth (b.Build())

    let private cockpit (smooth: SmoothTracker) (b: MeshBuilder) (hood: Vec3[][]) frame =
        smooth.Add(b, fun () -> hull b hood canopy canopy canopy seam)
        for a, c in Array.pairwise hood do
            for i in [| 0; 1; 2; 7 |] do beam b a.[i] c.[i] (frame * 0.78) gunmetal
        for k in 1 .. hood.Length - 2 do
            let arch = hood.[k]
            for i in [| 7; 0; 1 |] do beam b arch.[i] arch.[(i + 1) % 8] (frame * 0.92) steel

    /// Gepanzerter Korsarenflügel mit Wurzelstrake, Lüftungslamellen, Klappenfugen & Messing-Pylonen.
    let internal noxWing (b: MeshBuilder) side (x0, f0, r0) (x1, f1, r1) thick badge =
        let at t u =
            let lerp a c = a + t * (c - a)
            let f = lerp f0 f1
            Vec3(side * lerp x0 x1, 0.0, f + u * (lerp r0 r1 - f))
        let h t = thick * (1.0 - 0.65 * t)
        let top t u = at t u + Vec3.unitY * (h t)
        let bot t u = at t u - Vec3.unitY * (h t)
        b.Slab([| at 0. 0.; at 1. 0.; at 1. 1.; at 0. 1. |], [| thick; h 1.; h 1.; thick |], Vec3.unitY, seam)
        // Wurzel-Strake / Übergangsverkleidung zum Rumpf.
        b.Slab([| at -0.02 -0.08; at 0.16 0.04; at 0.16 0.96; at -0.02 0.98 |],
               [| thick * 1.18; thick * 0.72; thick * 0.72; thick * 1.18 |], Vec3.unitY, charcoal)
        let plate a c u v color =
            ProceduralMeshes.armorPanel b [| top a u; top c u; top c v; top a v |] Vec3.unitY (0.24 * thick) color seam
        plate 0.0 1.0 0.0 0.12 steel
        plate 0.0 0.25 0.13 0.80 charcoal
        plate 0.26 0.47 0.13 0.80 armor
        plate 0.48 0.52 0.13 0.98 ash
        plate 0.53 0.72 0.13 0.98 crimson
        plate 0.73 0.98 0.13 0.80 charcoal
        plate 0.02 0.24 0.82 0.91 ash
        plate 0.02 0.24 0.92 1.0 gunmetal
        plate 0.26 0.47 0.82 1.0 steel
        plate 0.74 0.97 0.82 1.0 gunmetal
        // Aufgesetzter Strukturholm, feine Klappenfuge & versenkte Kühllamellen.
        let mark t u = top t u + Vec3.unitY * (0.28 * thick)
        beam b (mark 0.04 0.81) (mark 0.95 0.81) (thick * 0.075) seam
        for t in [0.31; 0.67; 0.89] do
            beam b (mark t 0.74) (mark t 0.91) (thick*0.19) gunmetal
            beam b (mark (t-0.032) 0.81) (mark (t+0.032) 0.81) (thick*0.125) steel
        // Ausgebesserte Vorderkante und kurze Strichmarken am Randbogen.
        for t in [0.34; 0.61; 0.84] do
            beam b (mark t 0.02) (mark t 0.105) (thick*0.086) charcoal
        for i in 0..2 do
            let t = 0.79+0.049*float i
            b.PolygonOutward([|mark t 0.48; mark (t+0.026) 0.48; mark (t+0.055) 0.69; mark (t+0.029) 0.69|],
                             at t 0.58, if i=2 then crimson else bone)
        b.PolygonOutward([| mark 0.14 0.30; mark 0.42 0.22; mark 0.42 0.64; mark 0.26 0.55 |], at 0.28 0.44, charcoal)
        b.PolygonOutward([| mark 0.78 0.26; mark 0.92 0.26; mark 0.92 0.35; mark 0.78 0.35 |], at 0.85 0.30, ash)
        for u in [ 0.50; 0.57; 0.64; 0.71 ] do
            b.PolygonOutward([| mark 0.09 u; mark 0.21 u; mark 0.21 (u + 0.032); mark 0.09 (u + 0.032) |], at 0.15 u, seam)
        // Unterseite mit Kriegsstreifen & doppelten Messing-Waffenpylonen.
        ProceduralMeshes.armorPanel b [| bot 0.53 0.06; bot 0.72 0.06; bot 0.72 0.98; bot 0.53 0.98 |]
                                      (-Vec3.unitY) (thick * 0.20) crimson seam
        ProceduralMeshes.armorPanel b [| bot 0.04 0.08; bot 0.47 0.08; bot 0.47 0.86; bot 0.04 0.86 |]
                                      (-Vec3.unitY) (thick * 0.20) charcoal seam
        beam b (bot 0.16 0.22) (bot 0.16 0.74) (thick * 0.16) brass
        beam b (bot 0.34 0.28) (bot 0.34 0.68) (thick * 0.13) gunmetal
        beam b (at 0.22 1.0) (at 0.92 1.0) (thick * 0.30) steel
        beam b (at 0.78 0.0) (at 0.96 0.0) (thick * 0.20) crimson
        // Das Wappen schmiegt sich an die abfallende Außenhaut der Steuerbordfläche.
        match badge with
        | Some (x,z,size) when side>0. ->
            let t = (x-x0)/(x1-x0)
            let slope = 0.65*thick/(x1-x0)
            let center = Vec3(x,h t + thick*0.29,z)
            noxSkull b center (Vec3(1.,-slope,0.)*size) (-Vec3.unitZ*size) (Vec3.normalize (Vec3(slope,1.,0.)))
        | _ -> ()

    let private tailFin (b: MeshBuilder) (root: Vec3) lean scale =
        let p h z = root + Vec3(lean * h, h, z) * scale
        let w = 0.13 * scale
        b.Slab([| p 0. 0.; p 2.1 2.4; p 2.1 3.3; p 0. 2.7 |], [| w; w * 0.35; w * 0.35; w |], Vec3.unitX, charcoal)
        for s in sides do
            let at h z = p h z + Vec3.unitX * (s * w * (1.0 - 0.65 * h / 2.1))
            ProceduralMeshes.armorPanel b [| at 1.05 1.20; at 1.62 1.85; at 1.62 3.16; at 1.05 2.94 |]
                                          (Vec3.unitX * s) (w * 0.18) crimson seam
            ProceduralMeshes.armorPanel b [| at 0.25 0.36; at 0.82 1.02; at 0.82 2.76; at 0.25 2.58 |]
                                          (Vec3.unitX * s) (w * 0.15) armor seam
        beam b (p 0. 0.) (p 2.1 2.4) (w * 0.42) steel
        beam b (p 2.1 2.4) (p 2.1 3.3) (w * 0.34) redEye

    let private intakeScoop (b: MeshBuilder) side x y z w h length =
        let p dx dy dz = Vec3(side * (x + dx), y + dy, z + dz)
        chamferHull b [| z, w, y - h, y + h; z + length * 0.55, w * 1.12, y - h * 1.12, y + h * 1.10
                         z + length, w * 0.92, y - h, y + h * 0.92 |] (side * x) charcoal armor seam gunmetal
        b.Box(p 0.0 0.0 -0.04, Vec3(w * 0.82, h * 0.82, 0.05), steel)
        b.Box(p 0.0 0.0 -0.09, Vec3(w * 0.71, h * 0.70, 0.02), seam)
        for k in -2 .. 2 do
            b.Box(p 0.0 (float k * h * 0.26) -0.12, Vec3(w * 0.66, h * 0.06, 0.05), gunmetal)
        b.Box(p 0.0 (h*0.78) -0.11,Vec3(w*0.51,h*0.064,0.038),emberWall)

    let private gunBarrel (smooth: SmoothTracker) (b: MeshBuilder) x y z length r muzzleGlow =
        let ring dz w = ProceduralMeshes.ring(12, x, y, z - dz * length, w * r, w * r)
        smooth.Add(b, fun () ->
            b.Loft([| ring 0.0 1.28; ring 0.20 1.16; ring 0.28 0.72; ring 0.78 0.64 |], true, false, gunmetal)
            b.Loft([| ring 0.42 0.85; ring 0.52 0.85 |], false, false, brass)
            b.Loft([| ring 0.78 0.86; ring 0.96 0.86; ring 1.0 0.74 |], true, true, charcoal))
        b.PolygonOutward(ring 1.005 0.48, Vec3(x, y, z), if muzzleGlow then hotCore else seam)

    /// Leichter Jäger »Hornisse« (13 m) — schlanker Abfangjäger mit gerundetem Rumpf, Plasmakanonen & Cockpit-Interieur.
    let hornisse () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let body = rib 0.0
        chamferHull b [| -6.80, 0.10, -0.16, 0.05; -4.20, 0.58, -0.40, 0.30
                         -1.10, 1.02, -0.62, 0.54; 2.20, 1.18, -0.64, 0.56
                         5.10, 0.88, -0.44, 0.42 |] 0.0 charcoal armor seam steel
        cockpitInterior b 0.0 0.40 -2.10 0.85
        cockpit smooth b [| body -4.90 0.14 0.10 0.26; body -2.85 0.54 0.26 0.96
                            body -1.10 0.56 0.42 1.06; body 0.75 0.34 0.48 0.58 |] 0.032
        chamferHull b [| -3.60, 0.22, -0.58, -0.25; 0.50, 0.48, -0.86, -0.42
                         3.80, 0.36, -0.68, -0.35 |] 0.0 seam charcoal crimson armor
        chamferHull b [| 0.70, 0.32, 0.50, 0.78; 3.20, 0.26, 0.46, 0.70; 4.90, 0.18, 0.40, 0.52 |] 0.0 armor charcoal seam gunmetal
        for z in [ 1.3; 1.9; 2.5; 3.1; 3.7 ] do b.Box(Vec3(0.0, 0.75, z), Vec3(0.18, 0.04, 0.09), steel)
        sensorDome smooth b (Vec3(0.0, -0.78, -1.65)) (-Vec3.unitY) 0.18
        for s in sides do
            let p x y z = Vec3(s * x, y, z)
            noxWing b s (0.62, -2.50, 4.95) (5.92, 2.55, 4.65) 0.18 (Some (2.96,2.55,0.78))
            gunBarrel smooth b (s * 2.15) -0.34 -2.20 2.90 0.16 true
            b.Box(p 2.15 -0.22 -1.25, Vec3(0.26, 0.22, 0.92), armor)
            b.Box(p 2.15 -0.34 -2.45, Vec3(0.20, 0.12, 0.28), amber)
            octBeam smooth b (p 1.85 -0.10 -0.85) (p 1.85 -0.26 -1.95) 0.055 0.045 brass
            intakeScoop b s 1.25 0.08 -1.55 0.52 0.46 2.8
            chamferHull b [| -1.40, 0.48, -0.42, 0.62; 1.80, 0.68, -0.56, 0.72
                             5.20, 0.64, -0.54, 0.68 |] (s * 1.25) armor charcoal seam gunmetal
            b.Box(p 1.25 0.73 2.4, Vec3(0.32, 0.04, 1.3), crimson)
            for z in [0.;0.31;0.62;0.93] do
                beam b (p 1.12 0.71 z) (p 1.62 0.70 (z+0.19)) 0.061 gunmetal
            octBeam smooth b (p 0.88 0.72 0.8) (p 0.88 0.72 4.2) 0.042 0.042 rustSteel
            rcsCluster b (p 1.82 0.08 1.65) s 0.75
            tailFin b (p 1.38 0.62 1.95) (s * 0.45) 0.92
        finish smooth b hornisseDrives hornisseLights 0.088

    /// Leichter Jäger »Wespe« (12 m) — kompakter Angriffsjäger mit gerundeten Schultern & Ionenwaffen.
    let wespe () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let body = rib 0.0
        chamferHull b [| -6.20, 0.14, -0.18, 0.08; -3.80, 0.68, -0.44, 0.34
                         -0.60, 1.08, -0.66, 0.58; 2.60, 1.15, -0.66, 0.56
                         4.80, 0.85, -0.48, 0.42 |] 0.0 charcoal armor seam steel
        cockpitInterior b 0.0 0.44 -1.80 0.88
        cockpit smooth b [| body -4.40 0.18 0.14 0.30; body -2.40 0.58 0.30 1.02
                            body -0.75 0.58 0.44 1.10; body 1.05 0.36 0.48 0.60 |] 0.034
        chamferHull b [| 0.95, 0.36, 0.48, 0.74; 3.55, 0.28, 0.44, 0.66 |] 0.0 crimson charcoal seam steel
        for s in sides do
            let p x y z = Vec3(s * x, y, z)
            noxWing b s (0.72, -1.60, 4.40) (4.52, 1.50, 3.80) 0.20 (Some (2.77,1.97,0.61))
            gunBarrel smooth b (s * 0.92) -0.22 -3.10 2.75 0.16 true
            b.Box(p 0.92 -0.18 -1.80, Vec3(0.24, 0.20, 1.10), charcoal)
            b.Box(p 0.92 -0.18 -2.85, Vec3(0.18, 0.14, 0.22), brass)
            intakeScoop b s 1.45 0.12 -1.30 0.60 0.52 2.4
            chamferHull b [| -1.20, 0.56, -0.48, 0.72; 1.60, 0.76, -0.62, 0.80
                             4.70, 0.74, -0.60, 0.78 |] (s * 1.45) armor crimson seam gunmetal
            octBeam smooth b (p 1.08 0.82 0.2) (p 1.08 0.82 3.8) 0.048 0.048 rustSteel
            b.Box(p 1.55 0.79 0.55, Vec3(0.34,0.06,0.76),rubber)
            for z in [0.02;0.36;0.70;1.04] do
                b.Box(p 1.55 0.86 z,Vec3(0.30,0.055,0.087),crimson)
            rcsCluster b (p 2.10 0.12 1.85) s 0.72
            tailFin b (p 1.50 0.70 1.65) (s * 0.38) 0.78
        finish smooth b wespeDrives wespeLights 0.084

    /// Schwarmjäger »Zikade« (11 m) — Späh- & ECM-Jäger mit Sensorkuppel & glatter 16-eckiger Parabolschüssel.
    let zikade () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let body = rib 0.0
        chamferHull b [| -5.60, 0.12, -0.16, 0.06; -3.40, 0.62, -0.40, 0.32
                         -0.40, 1.04, -0.62, 0.56; 2.50, 1.08, -0.60, 0.52
                         4.50, 0.80, -0.44, 0.38 |] 0.0 charcoal armor seam steel
        cockpitInterior b 0.0 0.44 -1.55 0.84
        cockpit smooth b [| body -4.00 0.18 0.14 0.30; body -2.10 0.64 0.30 1.06
                            body -0.40 0.64 0.44 1.12; body 1.25 0.38 0.48 0.62 |] 0.032
        b.Box(Vec3(0.0, -0.58, -2.10), Vec3(0.36, 0.22, 0.85), charcoal)
        sensorDome smooth b (Vec3(0.0, -0.58, -2.85)) (-Vec3.unitZ) 0.22
        sensorDome smooth b (Vec3(0.0, 0.56, 2.25)) Vec3.unitY 0.24
        for s in sides do
            let p x y z = Vec3(s * x, y, z)
            noxWing b s (0.70, -1.40, 3.85) (4.22, 1.10, 3.25) 0.17 (Some (2.63,1.68,0.58))
            gunBarrel smooth b (s * 0.82) -0.26 -2.85 2.40 0.13 false
            chamferHull b [| -0.90, 0.48, -0.42, 0.60; 1.60, 0.62, -0.52, 0.68
                             4.40, 0.58, -0.48, 0.64 |] (s * 1.35) armor charcoal seam gunmetal
            rcsCluster b (p 1.88 0.08 1.55) s 0.68
            tailFin b (p 1.42 0.60 1.50) (s * 0.35) 0.72
        b.Box(Vec3(2.07,0.19,1.16),Vec3(0.15,0.12,0.24),gunmetal)
        octBeam smooth b (Vec3(2.15, 0.24, 1.2)) (Vec3(2.35, 1.65, 2.4)) 0.038 0.022 steel
        for t in [0.44;0.61;0.78] do
            let center = Vec3.lerp (Vec3(2.15,0.24,1.2)) (Vec3(2.35,1.65,2.4)) t
            let arm = Vec3.unitX*(0.6-0.38*t)
            beam b (center-arm) (center+arm) 0.033 brass
        b.Box(Vec3(2.35, 1.65, 2.4), Vec3(0.05, 0.05, 0.05), redEye)
        octBeam smooth b (Vec3(4.10, 0.0, 1.20)) (Vec3(4.10, 0.0, -0.45)) 0.032 0.018 brass
        let dishCenter = Vec3(-2.15, 1.48, 0.55)
        let dishBack = dishCenter + Vec3(0.0, -0.18, 0.52)
        octBeam smooth b (Vec3(-1.55, 0.42, 0.75)) dishCenter 0.15 0.11 gunmetal
        octBeam smooth b (Vec3(-1.55, 0.42, 1.05)) dishBack 0.08 0.06 armor
        let dishRing dz rad =
            ProceduralMeshes.ring(16, 0.0, 0.0, dz, rad, rad * 0.85)
            |> Array.map (fun q -> dishCenter + Vec3(q.X, q.Y * 0.78 - q.Z * 0.62, q.Y * 0.62 + q.Z * 0.78))
        let lip, mid, hub = dishRing -0.35 1.12, dishRing -0.05 0.62, dishRing 0.12 0.18
        smooth.Add(b, fun () -> b.Loft([| lip; mid; hub |], false, true, charcoal))
        let feed = dishCenter + Vec3(0.0, 0.56, -0.80)
        for i in 0 .. 15 do
            let j = (i + 1) % 16
            let col = if i % 4 = 0 then ash else armor
            b.PolygonOutward([| lip.[i]; lip.[j]; mid.[j]; mid.[i] |], dishBack, col)
            beam b lip.[i] lip.[j] 0.038 steel
            if i % 4 = 0 then
                beam b lip.[i] feed 0.028 crimson
                beam b lip.[i] dishBack 0.022 steel
        b.Box(feed, Vec3(0.10, 0.10, 0.13), redEye)
        finish smooth b zikadeDrives zikadeLights 0.080

    /// Leichter Jäger »Moskito« (9 m) — ultraleichter, wendiger Schwarmjäger mit Canards.
    let moskito () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let body = rib 0.0
        chamferHull b [| -4.70, 0.08, -0.10, 0.04; -2.80, 0.42, -0.30, 0.24
                         -0.20, 0.74, -0.44, 0.42; 2.20, 0.84, -0.44, 0.40
                         3.60, 0.68, -0.36, 0.34 |] 0.0 charcoal crimson seam steel
        cockpitInterior b 0.0 0.30 -1.25 0.66
        cockpit smooth b [| body -3.35 0.10 0.08 0.22; body -1.70 0.38 0.22 0.78
                            body -0.30 0.40 0.34 0.82; body 1.00 0.26 0.36 0.46 |] 0.028
        chamferHull b [| 0.85, 0.24, 0.36, 0.56; 3.00, 0.18, 0.32, 0.48 |] 0.0 armor charcoal seam gunmetal
        for z in [ 1.3; 1.9; 2.5 ] do b.Box(Vec3(0.0, 0.54, z), Vec3(0.11, 0.03, 0.07), steel)
        for s in sides do
            let p x y z = Vec3(s * x, y, z)
            b.Slab([| p 0.36 0.02 -2.65; p 1.18 0.06 -1.70; p 1.18 0.06 -1.25; p 0.40 0.02 -1.65 |],
                   [| 0.062; 0.024; 0.024; 0.062 |], Vec3.unitY, armor)
            beam b (p 0.36 0.02 -2.65) (p 1.18 0.06 -1.70) 0.024 steel
            beam b (p 1.14 0.088 -1.72) (p 1.14 0.088 -1.29) 0.042 crimson
            noxWing b s (0.48, -1.05, 3.20) (3.52, 1.15, 2.75) 0.13 (Some (1.85,1.35,0.48))
            gunBarrel smooth b (s * 0.52) -0.22 -2.35 1.85 0.095 false
            chamferHull b [| 0.10, 0.34, -0.28, 0.44; 2.10, 0.46, -0.38, 0.50
                             3.65, 0.44, -0.36, 0.48 |] (s * 0.68) armor charcoal seam gunmetal
            b.Box(p 0.68 0.06 0.06, Vec3(0.22, 0.26, 0.05), seam)
            tailFin b (p 0.75 0.44 1.35) (s * 0.35) 0.58
        finish smooth b moskitoDrives moskitoLights 0.072

    /// Enterdrohne »Termite« (5 m) — spinnenartige Enterdrohne mit 8-kantigen Gliedmaßen & Magnethaftfüßen.
    let termite () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        chamferHull b [| -1.35, 0.55, -0.42, 0.48; -0.85, 0.86, -0.64, 0.76
                         0.75, 0.92, -0.68, 0.78; 1.78, 0.78, -0.52, 0.58 |] 0.0 charcoal armor seam gunmetal
        ProceduralMeshes.armorPanel b [| Vec3(-0.58, 0.79, -0.75); Vec3(0.58, 0.79, -0.75)
                                         Vec3(0.66, 0.81, 0.70); Vec3(-0.66, 0.81, 0.70) |] Vec3.unitY 0.09 crimson seam
        for z in [ -0.45; 0.35 ] do b.Box(Vec3(0.0, 0.92, z), Vec3(0.54, 0.04, 0.08), steel)
        sensorDome smooth b (Vec3(0.0, 0.78, 0.95)) Vec3.unitY 0.20
        b.Box(Vec3(0.0, 0.18, -1.36), Vec3(0.46, 0.18, 0.08), rubber)
        // Geteilte Suchoptik mit vorstehender Schutzblende.
        b.Box(Vec3(0.,0.38,-1.41),Vec3(0.49,0.038,0.142),gunmetal)
        for i in -2..2 do
            b.Box(Vec3(float i*0.153,0.18,-1.445),Vec3(0.061,0.08,0.024),if i=0 then hotCore else redEye)
        for s in sides do
            let p x y z = Vec3(s * x, y, z)
            let shoulder, elbow, tip = p 0.58 -0.18 -1.15, p 0.78 -0.30 -1.95, p 0.44 -0.38 -2.56
            octBeam smooth b shoulder elbow 0.125 0.095 armor
            octBeam smooth b (p 0.42 -0.36 -1.15) (p 0.68 -0.36 -1.85) 0.042 0.036 brass
            octBeam smooth b elbow tip 0.092 0.064 gunmetal
            octBeam smooth b (elbow + Vec3(-0.08 * s, 0.0, -0.02)) (elbow + Vec3(0.08 * s, 0.0, -0.02)) 0.13 0.13 crimson
            octBeam smooth b (elbow+p 0.075 0. -0.02) (elbow+p 0.115 0. -0.02) 0.086 0.063 steel
            let lead = p 0.72 -0.11 -1.85
            beam b (p 0.57 0. -1.12) lead 0.032 brass
            beam b lead (Vec3.lerp elbow tip 0.76) 0.026 rustSteel
            // Doppelte Schneidzangen & Plasmakern.
            octBeam smooth b tip (tip + p -0.14 0.08 0.12) 0.045 0.018 steel
            octBeam smooth b tip (tip + p -0.14 -0.08 0.12) 0.045 0.018 steel
            b.Box(tip, Vec3(0.075, 0.075, 0.12), hotCore)
            for legZ, dirZ in [| -0.30, -0.65; 0.75, 0.70 |] do
                let hip, knee, foot = p 0.85 -0.25 legZ, p 1.65 0.15 (legZ + dirZ * 0.45), p 1.88 -1.08 (legZ + dirZ)
                octBeam smooth b hip knee 0.115 0.090 charcoal
                octBeam smooth b knee foot 0.090 0.068 steel
                octBeam smooth b (p 0.78 -0.45 legZ) (Vec3.lerp hip knee 0.65 - Vec3.unitY * 0.16) 0.036 0.028 brass
                // Gummigelenk, rote Knie-Trommel & mehrteiliger Magnethaftfuß.
                octBeam smooth b (hip - Vec3.unitZ * 0.08) (hip + Vec3.unitZ * 0.08) 0.12 0.12 rubber
                octBeam smooth b (knee - Vec3.unitZ * 0.09) (knee + Vec3.unitZ * 0.09) 0.13 0.13 crimson
                let ram t = Vec3.lerp knee foot t + p -0.103 0. (dirZ*0.095)
                octBeam smooth b (ram 0.) (ram 0.62) 0.056 0.052 gunmetal
                octBeam smooth b (ram 0.62) (ram 1.) 0.034 0.034 brass
                octBeam smooth b (foot+Vec3.unitY*0.05) (foot+Vec3.unitY*0.16) 0.167 0.107 rubber
                b.Box(foot, Vec3(0.18, 0.06, 0.18), gunmetal)
                for px in sides do
                    b.Box(foot + Vec3(px * 0.11, -0.07, 0.0), Vec3(0.065, 0.035, 0.14), amber)
            chamferHull b [| 0.55, 0.30, -0.22, 0.38; 1.82, 0.38, -0.28, 0.42 |] (s * 0.72) armor charcoal seam gunmetal
            b.Box(p 0.94 0.1 0.35,Vec3(0.22,0.14,0.22),gunmetal)
            for z in [-0.67;-0.48;-0.29;-0.10] do
                beam b (p 0.68 0.72 z) (p 0.91 0.35 z) 0.043 steel
        noxSkull b (Vec3(0.0, 0.94, -0.05)) (Vec3.unitX * 0.44) (-Vec3.unitZ * 0.44) Vec3.unitY
        finish smooth b termiteDrives termiteLights 0.065

    /// Sabotagedrohne »Mücke« (4 m) — kompakte EMP- & Stördrohne mit 12-eckiger Iris & 8-kantigen Stacheln.
    let muecke () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        chamferHull b [| -1.15, 0.24, -0.24, 0.24; -0.50, 0.52, -0.46, 0.48
                         0.70, 0.56, -0.48, 0.50; 1.42, 0.42, -0.38, 0.38 |] 0.0 charcoal crimson seam gunmetal
        let lens dz w = ProceduralMeshes.ring(12, 0.0, 0.04, -1.15 + dz, w, w)
        smooth.Add(b, fun () ->
            b.Loft([| lens 0.08 0.28; lens -0.04 0.25 |], true, false, steel)
            b.Loft([| lens -0.04 0.23; lens -0.06 0.20 |], false, false, brass)
            b.Loft([| lens -0.06 0.19; lens -0.09 0.15 |], false, true, rubber))
        b.PolygonOutward(lens -0.105 0.11, Vec3.zero, redEye)
        b.PolygonOutward(lens -0.108 0.06, Vec3.zero, hotCore)
        // Geschirmte Spulenpaare an den Wurzeln der vier Störantennen.
        let winding (basePoint: Vec3) =
            let coil z r = ProceduralMeshes.ring(8,basePoint.X,basePoint.Y,basePoint.Z+z,r,r)
            b.Loft([|coil -0.69 0.056;coil -0.57 0.112;coil 0.08 0.135;coil 0.22 0.08|],true,true,charcoal)
            for i in 0..4 do
                let z = -0.54 + float i*0.113
                b.Loft([|coil z 0.137;coil (z+0.057) 0.137|],false,false,if i=2 then emberWall else brass)
        b.Box(Vec3(0.,0.49,0.07),Vec3(0.24,0.046,0.33),gunmetal)
        for z in [-0.14;0.02;0.18] do b.Box(Vec3(0.,0.55,z),Vec3(0.213,0.026,0.041),rubber)
        for s in sides do
            let p x y z = Vec3(s * x, y, z)
            for sy in sides do
                let root = p 0.38 (sy * 0.28) 0.15
                let tip = p 1.38 (sy * 0.92) 0.55
                b.Slab([| root - Vec3.unitZ * 0.35; tip - Vec3.unitZ * 0.18
                          tip + Vec3.unitZ * 0.42; root + Vec3.unitZ * 0.52 |],
                       [| 0.052; 0.028; 0.028; 0.052 |], Vec3.normalize (Vec3(-sy, s, 0.0)), armor)
                winding tip
                beam b (root-Vec3.unitZ*0.35) (tip-Vec3.unitZ*0.18) 0.043 crimson
                beam b (p 1.31 0. 0.25) (tip-Vec3.unitZ*0.15) 0.039 gunmetal
                // 8-kantiger EMP-Stachel mit Messing-Kühlring & heißer Spitze.
                octBeam smooth b tip (tip + Vec3(0.0, 0.0, -2.72)) 0.042 0.024 gunmetal
                octBeam smooth b (tip + Vec3(0.0, 0.0, -1.25)) (tip + Vec3(0.0, 0.0, -1.42)) 0.052 0.052 brass
                octBeam smooth b (tip + Vec3(0.0, 0.0, -2.10)) (tip + Vec3(0.0, 0.0, -2.22)) 0.046 0.046 brass
                b.Box(tip + Vec3(0.0, 0.0, -2.74), Vec3(0.042, 0.042, 0.055), hotCore)
            octBeam smooth b (p 0.48 0.0 0.25) (p 1.42 0.0 0.25) 0.095 0.075 charcoal
            sensorDome smooth b (p 0.32 0.48 0.65) (Vec3.normalize (Vec3(s * 0.4, 1.0, 0.0))) 0.12
        octBeam smooth b (Vec3(0.0, 0.50, 0.35)) (Vec3(0.0, 1.38, 0.85)) 0.042 0.022 steel
        b.Box(Vec3(0.0, 1.38, 0.85), Vec3(0.055, 0.055, 0.055), redEye)
        finish smooth b mueckeDrives mueckeLights 0.055
