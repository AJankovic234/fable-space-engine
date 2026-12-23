namespace SpaceEngine

open System

/// Farbpalette der Geheimflotte »Die Unbekannten«: fast schwarze Absorberhaut in drei
/// Stufen, tiefes Kobalt für einzelne Felder, brüniertes Metall und Rauchglas. Licht tritt
/// nur aus schmalen Fugen: heller Kern, Cyan, Eisblau, Türkis und ein tiefer Auslauf.
module internal StealthLivery =
    let seam = MeshColor.rgb 0.004 0.005 0.008
    let obsidian = MeshColor.rgb 0.011 0.013 0.018
    let carbon = MeshColor.rgb 0.020 0.024 0.031
    let slate = MeshColor.rgb 0.034 0.040 0.050
    let armor = MeshColor.rgb 0.058 0.067 0.082
    let paleSlate = MeshColor.rgb 0.112 0.126 0.150
    let cobalt = MeshColor.rgb 0.013 0.031 0.068
    let cobaltTrim = MeshColor.rgb 0.026 0.070 0.140
    let gunmetal = MeshColor.metal 0.082 0.092 0.112
    let titanium = MeshColor.metal 0.17 0.19 0.225
    let silverTrim = MeshColor.metal 0.27 0.30 0.35
    let rubber = MeshColor.rubber 0.012 0.015 0.020
    let canopy = MeshColor.glass 0.030 0.105 0.150 0.0
    let cyanCore = MeshColor.glow 0.70 0.98 1.0 1.0
    let cyan = MeshColor.glow 0.14 0.84 1.0 0.94
    let iceBlue = MeshColor.glow 0.36 0.74 1.0 0.78
    let tealGlow = MeshColor.glow 0.06 0.94 0.78 0.88
    let cyanDim = MeshColor.glow 0.05 0.30 0.46 0.56
    /// Auslauf einer Lichtfuge: kaum noch heller als die Haut.
    let ember = MeshColor.glow 0.010 0.075 0.125 0.52
    let amberPip = MeshColor.glow 1.0 0.62 0.16 0.85

/// Leichte Tarnjäger, autonome Drohne und gemeinsamer Stealth-Mikrodetail-Baukasten.
/// Maße in Metern, Bug -Z, oben +Y, rechts +X.
[<RequireQualifiedAccess>]
module StealthWingMeshes =
    open StealthLivery
    let internal sides = [| -1.; 1. |]
    let internal pair x y z = sides |> Array.map (fun s -> Vec3(s * x, y, z))
    let private beam = ProceduralMeshes.beam
    let private octBeam = NoxWingMeshes.octBeam
    let private smoothMesh = NoxWingMeshes.smoothMesh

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

    /// Viereck mit einer Farbe je Ecke, Vorderseite nach `toward`.
    let private tinted (b: MeshBuilder) (p: Vec3[]) (c: MeshColor[]) (toward: Vec3) =
        let n = Vec3.cross (p.[2] - p.[0]) (p.[3] - p.[1])
        if Vec3.dot n toward >= 0.0 then
            b.TriangleColors(p.[0], p.[1], p.[2], c.[0], c.[1], c.[2])
            b.TriangleColors(p.[0], p.[2], p.[3], c.[0], c.[2], c.[3])
        else
            b.TriangleColors(p.[0], p.[2], p.[1], c.[0], c.[2], c.[1])
            b.TriangleColors(p.[0], p.[3], p.[2], c.[0], c.[3], c.[2])

    /// Lichtfuge in der Haut: dunkles Bett mit spitzen Enden, darin ein schmaler Streifen,
    /// der von der Mitte zu beiden Spitzen hin verglimmt.
    let internal lightSeam (b: MeshBuilder) (a: Vec3) (c: Vec3) (normal: Vec3) width color =
        let n = Vec3.normalize normal
        let along = Vec3.normalize (c - a)
        let side = Vec3.normalize (Vec3.cross along n)
        let at (p: Vec3) s lift = p + side * s + n * lift
        let tip = along * (5.0 * width)
        let bed, low, high = 2.1 * width, 0.22 * width, 0.42 * width
        b.PolygonOutward([| at (a - tip) 0.0 low; at a bed low; at c bed low; at (c + tip) 0.0 low; at c -bed low; at a -bed low |], a - n, seam)
        let mid = Vec3.lerp a c 0.5
        let half (e: Vec3) (point: Vec3) =
            tinted b [| at mid -width high; at mid width high; at e (0.8 * width) high; at e (-0.8 * width) high |] [| color; color; ember; ember |] n
            b.TriangleColors(at e (-0.8 * width) high, at e (0.8 * width) high, at point 0.0 high, ember, ember, ember)
            b.TriangleColors(at e (0.8 * width) high, at e (-0.8 * width) high, at point 0.0 high, ember, ember, ember)
        half a (a - tip * 0.7)
        half c (c + tip * 0.7)

    /// Facettierte Haut über Spanten gleicher Punktzahl, je Längsstreifen eine Farbe.
    let private facets (b: MeshBuilder) (ribs: Vec3[][]) (colors: MeshColor[]) =
        for a, c in Array.pairwise ribs do
            let axis = (Array.reduce (+) a + Array.reduce (+) c) / float (a.Length + c.Length)
            for i in 0 .. a.Length - 2 do
                let quad = [| a.[i]; a.[i + 1]; c.[i + 1]; c.[i] |]
                let middle = (quad.[0] + quad.[1] + quad.[2] + quad.[3]) * 0.25
                let n = Vec3.cross (quad.[2] - quad.[0]) (quad.[3] - quad.[1])
                let toward = if Vec3.dot n (middle - Vec3(0.0, axis.Y, middle.Z)) >= 0.0 then n else -n
                tinted b quad (Array.create 4 colors.[i]) toward

    let private surfNormal (section: Vec3) (along: Vec3) =
        let tangent = Vec3(-section.Y, section.X, 0.0)
        let n = Vec3.cross tangent along
        if Vec3.lengthSq n < 1e-18 then
            if Vec3.lengthSq section > 1e-18 then Vec3.normalize section else Vec3.unitY
        else
            let n = Vec3.normalize n
            if Vec3.dot n section < 0.0 then -n else n

    /// 14-punktiger Stealth-Spant mit gewölbtem Rücken, scharfer Radar-Knickkante (Chine)
    /// und verjüngtem Kiel. Zonen: 0=Deck-Mitte, 1=Rücken-Stb, 2=Chine-Schräg-Stb,
    /// 3=Bauch-Stb, 4=Kiel, 5=Bauch-Bb, 6=Chine-Schräg-Bb, 7=Rücken-Bb.
    let internal stealthSection x z w lo hi chineY chineRatio =
        let cy = lo + (hi - lo) * chineY
        let chineX = w * chineRatio
        let deckW = w * 0.42
        let shoulderW = w * 0.78
        let shoulderY = cy + (hi - cy) * 0.56
        let bellyW = w * 0.64
        let bellyY = lo + (cy - lo) * 0.34
        let keelW = w * 0.24
        let pt dx dy = Vec3(x + dx, dy, z)
        let nUp = Vec3.unitY
        let nDn = -Vec3.unitY
        let mkN dx dy =
            let n = Vec3(dx, dy, 0.0)
            if Vec3.lengthSq n > 1e-12 then Vec3.normalize n else Vec3.unitX
        let backN s = mkN (s * (hi - shoulderY)) (shoulderW - deckW)
        let chineUpN s = mkN (s * (shoulderY - cy)) (chineX - shoulderW)
        let chineDnN s = mkN (s * (cy - bellyY)) (bellyW - chineX)
        let bellyN s = mkN (s * (bellyY - lo)) (keelW - bellyW)
        let avgN a b = Vec3.normalize (a + b)
        let deckR = pt deckW hi
        let deckL = pt -deckW hi
        let shR = pt shoulderW shoulderY
        let shL = pt -shoulderW shoulderY
        let chR = pt chineX cy
        let chL = pt -chineX cy
        let beR = pt bellyW bellyY
        let beL = pt -bellyW bellyY
        let keR = pt keelW lo
        let keL = pt -keelW lo
        let nrBack = avgN nUp (backN 1.0)
        let nlBack = avgN nUp (backN -1.0)
        let nrSh = avgN (backN 1.0) (chineUpN 1.0)
        let nlSh = avgN (backN -1.0) (chineUpN -1.0)
        [| [| deckL, nUp; deckR, nUp |]                                   // 0 Deck
           [| deckR, nrBack; shR, nrSh |]                                 // 1 obere Schulter Stb
           [| shR, chineUpN 1.0; chR, chineUpN 1.0 |]                     // 2 Chine-Flanke oben Stb
           [| chR, chineDnN 1.0; beR, chineDnN 1.0 |]                     // 3 Chine-Flanke unten Stb
           [| beR, bellyN 1.0; keR, bellyN 1.0; keL, nDn; beL, bellyN -1.0 |] // 4 Kiel/Bauch
           [| beL, chineDnN -1.0; chL, chineDnN -1.0 |]                   // 5 Chine-Flanke unten Bb
           [| chL, chineUpN -1.0; shL, chineUpN -1.0 |]                   // 6 Chine-Flanke oben Bb
           [| shL, nlSh; deckL, nlBack |] |]                              // 7 obere Schulter Bb

    /// Organisch-facettierter Tarnrumpf mit weichem Rücken und scharfer seitlicher Chine-Lichtkante.
    let internal stealthHullWith (b: MeshBuilder) x (profile: (float * float * float * float)[]) chineY chineRatio deck shoulder flank bottom =
        let secs = profile |> Array.map (fun (z, w, lo, hi) -> stealthSection x z w lo hi chineY chineRatio)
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
        for i in 0 .. secs.Length - 2 do
            let a, c = secs.[i], secs.[i + 1]
            let inside = (center (ringPts a) + center (ringPts c)) * 0.5
            for f in 0 .. 7 do
                let col = zoneColors.[f]
                let za, zc = a.[f], c.[f]
                let smoothZone = (f = 1 || f = 7)
                for j in 0 .. za.Length - 2 do
                    let pa0, na0 = za.[j]
                    let pa1, na1 = za.[j + 1]
                    let pc0, nc0 = zc.[j]
                    let pc1, nc1 = zc.[j + 1]
                    if smoothZone then
                        let along0 = pc0 - pa0
                        let along1 = pc1 - pa1
                        let n0 = surfNormal na0 along0
                        let n1 = surfNormal na1 along1
                        let n2 = surfNormal nc0 along0
                        let n3 = surfNormal nc1 along1
                        smoothQuad b (pa0, n0) (pa1, n1) (pc1, n3) (pc0, n2) col
                    else
                        let raw = Vec3.cross (pa1 - pa0) (pc0 - pa0)
                        let outDir = (pa0 + pa1 + pc0 + pc1) * 0.25 - inside
                        let n =
                            if Vec3.lengthSq raw > 1e-18 then
                                let nn = Vec3.normalize raw
                                if Vec3.dot nn outDir >= 0.0 then nn else -nn
                            else na0
                        smoothQuad b (pa0, n) (pa1, n) (pc1, n) (pc0, n) col
        let firstPts = ringPts secs.[0]
        let secondPts = ringPts secs.[1]
        b.PolygonOutward(firstPts, center secondPts, flank)
        let lastPts = ringPts secs.[secs.Length - 1]
        let prevPts = ringPts secs.[secs.Length - 2]
        b.PolygonOutward(lastPts, center prevPts, obsidian)

    let internal stealthHull b x profile deck shoulder flank bottom =
        stealthHullWith b x profile 0.42 1.0 deck shoulder flank bottom

    /// Aufgesetzte, fein gefaste Panzerplatte auf einem Stealth-Spantsegment.
    let private zonePanel (b: MeshBuilder) (a: (Vec3 * Vec3)[][]) (c: (Vec3 * Vec3)[][]) face t0 t1 u0 u1 depth color edge =
        let za, zc = a.[face], c.[face]
        let nSeg = za.Length - 1
        let sample (row: (Vec3 * Vec3)[]) u =
            let scaled = u * float nSeg
            let idx = min (nSeg - 1) (max 0 (int scaled))
            let f = scaled - float idx
            let p0, n0 = row.[idx]
            let p1, n1 = row.[idx + 1]
            Vec3.lerp p0 p1 f, Vec3.normalize (Vec3.lerp n0 n1 f)
        let pa0, na0 = sample za u0
        let pa1, na1 = sample za u1
        let pc0, nc0 = sample zc u0
        let pc1, nc1 = sample zc u1
        let q0 = Vec3.lerp pa0 pc0 t0
        let q1 = Vec3.lerp pa0 pc0 t1
        let q2 = Vec3.lerp pa1 pc1 t1
        let q3 = Vec3.lerp pa1 pc1 t0
        let outN = Vec3.normalize (na0 + na1 + nc0 + nc1)
        ProceduralMeshes.armorPanel b [| q0; q1; q2; q3 |] outN depth color edge

    /// Unterteilte Tarnpanzerung mit Obsidian-/Kobalt-Bändern, Titan-Strukturleisten
    /// und optionalen eisblauen Rumpffensterreihen entlang hoher Flanken.
    let internal hullArmorGrid (b: MeshBuilder) x (profile: (float * float * float * float)[]) chineY chineRatio bandIdx withWindows =
        let secs = profile |> Array.map (fun (z, w, lo, hi) -> stealthSection x z w lo hi chineY chineRatio)
        for i in 1 .. secs.Length - 1 do
            let a, c = secs.[i - 1], secs.[i]
            let span = (fst c.[0].[0]).Z - (fst a.[0].[0]).Z
            let d = min 0.42 (max 0.06 (span * 0.022))
            let sub = if span > 36.0 then 3 elif span > 15.0 then 2 else 1
            // Oberdeck & obere Schultern: fein unterteilte Tarnplatten mit Kobalt-Band.
            for face in [ 0; 1; 7 ] do
                let depth = if face = 0 then d else d * 0.60
                if i = bandIdx then
                    zonePanel b a c face 0.03 0.16 0.06 0.94 depth armor seam
                    zonePanel b a c face 0.18 0.82 0.06 0.94 depth cobalt seam
                    zonePanel b a c face 0.84 0.97 0.06 0.94 depth cobaltTrim seam
                else
                    for j in 0 .. sub - 1 do
                        let t0 = (float j + 0.03) / float sub
                        let t1 = (float j + 0.97) / float sub
                        let tone = (i * 7 + face * 5 + j * 11) % 10
                        let col =
                            if tone = 0 then cobalt
                            elif tone < 4 then obsidian
                            elif tone < 8 then carbon
                            else slate
                        zonePanel b a c face t0 t1 0.05 0.95 depth col seam
            // Versetzte Facetten auf den Schultern. Die schmale Lichtspur
            // bricht an den Spanten ab und folgt der jeweiligen Rumpfneigung.
            if span > 8. then
                for face in [1;7] do
                    let edge (row: (Vec3*Vec3)[]) u =
                        let f = if face=1 then u else 1.-u
                        Vec3.lerp (fst row.[0]) (fst row.[1]) f
                    let normal = Vec3.normalize (snd a.[face].[0]+snd a.[face].[1]+snd c.[face].[0]+snd c.[face].[1])
                    let at t u = Vec3.lerp (edge a.[face] u) (edge c.[face] u) t + normal*(d*0.61)
                    let tint = if i=bandIdx then cobaltTrim elif i%2=0 then carbon else slate
                    let plate = [|at 0.06 0.26; at 0.28 0.08; at 0.86 0.08; at 0.94 0.30; at 0.71 0.43; at 0.13 0.43|]
                    ProceduralMeshes.armorPanel b plate normal (0.62*d) tint seam
                    let strip start stop u width lift paint =
                        let pt t f = at t f + normal*(d*lift)
                        b.PolygonOutward([|pt start u;pt stop u;pt (stop-0.045) (u+width);pt (start-0.045) (u+width)|],
                                         at start u,paint)
                    strip 0.23 0.79 0.20 0.12 0.66 seam
                    strip 0.25 (if i=bandIdx then 0.69 else 0.51) 0.226 0.055 0.71 (if i%3=0 then cyan else cyanDim)
                    for j in 0..2 do
                        let t = 0.59+float j*0.086
                        zonePanel b a c face t (t+0.048) (if face=1 then 0.62 else 0.19)
                                  (if face=1 then 0.81 else 0.38) (d*1.12) (if i = bandIdx then carbon else obsidian) seam
                for face in [3;5] do
                    zonePanel b a c face 0.04 0.65 0.11 0.89 (d*0.85) carbon seam
                    zonePanel b a c face 0.68 0.95 0.11 0.89 (d*0.85) obsidian seam
            // Flankenleisten und eisblaue Fensterschlitze.
            if span > 10.0 then
                for face in [ 2; 6 ] do
                    let side = if face = 2 then 1.0 else -1.0
                    let pa0, na0 = a.[face].[0]
                    let pa1, _ = a.[face].[1]
                    let pc0, nc0 = c.[face].[0]
                    let pc1, _ = c.[face].[1]
                    let outN = Vec3.normalize (na0 + nc0)
                    let u = if face=2 then 0.78 else 0.22
                    let la = Vec3.lerp pa0 pa1 u + outN * (d * 0.26)
                    let lc = Vec3.lerp pc0 pc1 u + outN * (d * 0.26)
                    beam b (Vec3.lerp la lc 0.06) (Vec3.lerp la lc 0.94) (min 0.16 (d * 0.28)) gunmetal
                    if withWindows && i <> bandIdx then
                        let count = min 9 (max 2 (int (span / 6.5)))
                        let hSpan = min (Vec3.length (pa1 - pa0)) (Vec3.length (pc1 - pc0))
                        if hSpan > 2.2 then
                            for k in 0 .. count - 1 do
                                if (k * 3 + i) % 5 < 3 then
                                    let t0 = (float k + 0.22) / float count
                                    let t1 = (float k + 0.72) / float count
                                    let col = if (k + i) % 4 = 0 then iceBlue elif (k + i) % 7 = 0 then cyan else seam
                                    let u0, u1 = 0.40, 0.50
                                    let w0 = Vec3.lerp (Vec3.lerp pa0 pa1 u0) (Vec3.lerp pc0 pc1 u0) t0 + outN * (d * 0.55)
                                    let w1 = Vec3.lerp (Vec3.lerp pa0 pa1 u0) (Vec3.lerp pc0 pc1 u0) t1 + outN * (d * 0.55)
                                    let w2 = Vec3.lerp (Vec3.lerp pa0 pa1 u1) (Vec3.lerp pc0 pc1 u1) t1 + outN * (d * 0.55)
                                    let w3 = Vec3.lerp (Vec3.lerp pa0 pa1 u1) (Vec3.lerp pc0 pc1 u1) t0 + outN * (d * 0.55)
                                    let inside = (w0 + w1 + w2 + w3) * 0.25 - Vec3.unitX * side
                                    b.PolygonOutward([| w0; w1; w2; w3 |], inside, col)

    /// Zehneckiger Tarnfeld-Generator mit versetztem Irisring und Türkislinse.
    let internal stealthEmitterPod (smooth: SmoothTracker) (b: MeshBuilder) (origin: Vec3) (normal: Vec3) radius =
        let n = Vec3.normalize normal
        let refV = if abs n.Y > 0.9 then Vec3.unitX else Vec3.unitY
        let right = Vec3.normalize (Vec3.cross n refV)
        let up = Vec3.cross n right
        let ring h r =
            Array.init 10 (fun i ->
                let t = 2.0 * Math.PI * float i / 10.0
                origin + n * h + right * (cos t * r) + up * (sin t * r))
        smooth.Add(b, fun () ->
            b.Loft([| ring (-radius*0.54) (radius*1.24); ring 0.0 (radius * 1.18); ring (radius * 0.24) (radius * 1.06) |], true, false, gunmetal)
            b.Loft([| ring (radius * 0.24) (radius * 1.04); ring (radius * 0.36) (radius * 0.96) |], false, false, rubber)
            b.Loft([| ring (radius * 0.36) (radius * 0.94); ring (radius * 0.56) (radius * 0.78) |], false, true, silverTrim))
        b.PolygonOutward(ring (radius * 0.58) (radius * 0.62), origin - n, seam)
        b.PolygonOutward(ring (radius * 0.61) (radius * 0.48), origin - n, tealGlow)
        b.PolygonOutward(ring (radius * 0.64) (radius * 0.24), origin - n, cyanCore)
        let outer,inner = ring (radius*0.6) (radius*0.94),ring (radius*0.625) (radius*0.55)
        for i in 0..9 do
            let j = (i+1)%10
            let blade = [|outer.[i];Vec3.lerp outer.[i] outer.[j] 0.85
                          Vec3.lerp inner.[j] inner.[(j+1)%10] 0.75;inner.[j]|]
            ProceduralMeshes.armorPanel b blade n (radius*0.065) (if i%2=0 then cobalt else gunmetal) seam

    /// Flacher, stromlinienförmiger Stealth-Energiewaffenturm mit Zwillings-Titan-Schienen.
    let internal plasmaBlister (smooth: SmoothTracker) (b: MeshBuilder) x y z scale =
        let p dx dy dz = Vec3(x + dx * scale, y + dy * scale, z + dz * scale)
        let ring h r =
            Array.init 10 (fun i ->
                let t = 2.0 * Math.PI * float i / 10.0
                p (cos t * r) h (sin t * r))
        smooth.Add(b, fun () ->
            b.Loft([| ring -0.10 1.45; ring 0.28 1.32; ring 0.72 0.98; ring 0.96 0.45 |], true, true, obsidian))
        b.Box(p 0.0 0.56 0.38, Vec3(0.74 * scale, 0.26 * scale, 0.85 * scale), armor)
        lightSeam b (p -0.40 0.80 -0.30) (p 0.40 0.80 -0.30) (Vec3(0.0, 0.8, -0.6)) (0.045 * scale) cyan
        for s in sides do
            octBeam smooth b (p (s * 0.34) 0.52 -0.55) (p (s * 0.34) 0.52 -2.65) (0.11 * scale) (0.07 * scale) titanium
            octBeam smooth b (p (s * 0.34) 0.52 -0.55) (p (s * 0.34) 0.52 -1.25) (0.20 * scale) (0.18 * scale) gunmetal
            b.Box(p (s * 0.34) 0.52 -2.68, Vec3(0.06 * scale, 0.06 * scale, 0.06 * scale), cyanCore)

    /// Kompakter 4-Düsen-Kaltgas-Steuerblock mit Eisblau-Statuspunkt.
    let internal rcsQuad (b: MeshBuilder) (p: Vec3) side scale =
        b.Box(p, Vec3(0.14 * scale, 0.14 * scale, 0.34 * scale), gunmetal)
        for dz in [ -0.16; 0.16 ] do
            b.Box(p + Vec3(side * 0.13 * scale, 0.03 * scale, dz * scale), Vec3(0.03 * scale, 0.045 * scale, 0.045 * scale), seam)
            b.Box(p + Vec3(0.0, 0.13 * scale, dz * scale), Vec3(0.045 * scale, 0.03 * scale, 0.045 * scale), seam)
        b.Box(p + Vec3(side * 0.14 * scale, 0.08 * scale, 0.0), Vec3(0.012 * scale, 0.012 * scale, 0.05 * scale), iceBlue)

    /// Lamellenrücken über dem Tarnfeldgenerator: gepfeilte, ansteigende Schuppen, zwischen
    /// denen das Feld nach achtern glimmt.
    let internal stealthVentGrille (b: MeshBuilder) x y z halfW halfL =
        let p dx dy dz = Vec3(x + dx * halfW, y + dy * halfW, z + dz)
        let sweep = 0.62 * halfW
        let outline k lift =
            [| p 0.0 lift (-halfL - sweep * k); p k (lift - 0.10) -halfL; p k (lift - 0.10) (halfL * 0.96)
               p (0.45 * k) lift (halfL + sweep * 0.7 * k); p (-0.45 * k) lift (halfL + sweep * 0.7 * k)
               p -k (lift - 0.10) (halfL * 0.96); p -k (lift - 0.10) -halfL |]
        b.Loft([| outline 1.34 -0.55; outline 1.24 0.06; outline 1.08 0.11 |], false, false, gunmetal)
        b.PolygonOutward(outline 1.08 0.11, Vec3(x, y - 1.0, z), seam)
        let count = max 4 (min 9 (int (2.0 * halfL / (halfW * 0.72))))
        let pitch = (2.0 * halfL - sweep * 0.5) / float count
        for i in 0 .. count - 1 do
            let z0 = -halfL - sweep * 0.42 + pitch * float i
            // Zum Heck hin wird das Glimmen schwächer.
            let hot = if i < count / 3 + 1 then cyan elif i < 2 * count / 3 + 1 then iceBlue else cyanDim
            for s in sides do
                let edge t dz lift = p (s * t) (lift - 0.10 * t) (z0 + sweep * t + dz)
                let low, high = 0.14, 0.40
                let front, back = pitch * 0.02, pitch * 0.80
                let below = Vec3(x, y - 1.0, z)
                b.PolygonOutward([| edge 0.0 front low; edge 0.98 front low; edge 0.98 back high; edge 0.0 back high |], below, (if i % 3 = 1 then slate else carbon))
                // Die Stufe selbst leuchtet: hell am Grund, dunkel unter der Kante.
                tinted b [| edge 0.0 (back - 0.10 * pitch) low; edge 0.94 (back - 0.10 * pitch) low; edge 0.94 back (high - 0.05); edge 0.0 back (high - 0.05) |]
                       [| hot; cyanDim; ember; cyanDim |] Vec3.unitZ
                tinted b [| edge 0.0 (back - 0.10 * pitch) low; edge 0.94 (back - 0.10 * pitch) low; edge 0.94 (pitch * 1.02) low; edge 0.0 (pitch * 1.02) low |]
                       [| hot; cyanDim; ember; cyanDim |] Vec3.unitY
                b.PolygonOutward([| edge 0.98 front low; edge 0.98 back high; edge 0.98 back low |], p 0.0 0.2 z0, gunmetal)

    /// Sechseckige Tarn-Wartungsluke mit Kobalt-Inlay, Silberriegel & warmem Amber-Anflugpip.
    let internal stealthAirlock (b: MeshBuilder) (p: Vec3) (normal: Vec3) (across: Vec3) (up: Vec3) size =
        let n = Vec3.normalize normal
        let pt x y = p + across * (x * size) + up * (y * size)
        let hex s =
            [| pt (-0.52 * s) (0.86 * s); pt (0.52 * s) (0.86 * s); pt s 0.0
               pt (0.52 * s) (-0.86 * s); pt (-0.52 * s) (-0.86 * s); pt -s 0.0 |]
        ProceduralMeshes.armorPanel b (hex 1.0) n (size * 0.12) gunmetal seam
        ProceduralMeshes.armorPanel b (hex 0.72) n (size * 0.20) cobalt seam
        beam b (pt -0.44 0.0 + n * (size * 0.26)) (pt 0.44 0.0 + n * (size * 0.26)) (size * 0.08) silverTrim
        b.Box(pt 0.0 0.78 + n * (size * 0.20), Vec3(size * 0.14, size * 0.10, size * 0.10), amberPip)

    /// Gepanzertes Zwillings-Plasmaleitungsbündel mit Silber-Schellenringen & Cyan-Energieader.
    let internal conduitSpine (smooth: SmoothTracker) (b: MeshBuilder) (a: Vec3) (c: Vec3) r =
        let d = c - a
        let len = Vec3.length d
        if len > 1e-4 then
            let axis = d * (1.0 / len)
            let refV = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
            let side = Vec3.normalize (Vec3.cross axis refV)
            octBeam smooth b (a - side * (r * 1.15)) (c - side * (r * 1.15)) r r gunmetal
            octBeam smooth b (a + side * (r * 1.15)) (c + side * (r * 1.15)) (r * 0.85) (r * 0.85) obsidian
            octBeam smooth b a c (r * 0.34) (r * 0.34) cyanDim
            let n = max 2 (min 8 (int (len / (r * 16.0))))
            for i in 1 .. n - 1 do
                let p = Vec3.lerp a c (float i / float n)
                octBeam smooth b (p - axis * (r * 0.45)) (p + axis * (r * 0.45)) (r * 2.05) (r * 2.05) silverTrim

    /// Gepfeilte ECM-Klingenfinnen & feine Sensormasten mit Spektral-Türkis-Spitzen.
    let internal ecmBladeCluster (smooth: SmoothTracker) (b: MeshBuilder) (root: Vec3) scale =
        let p dx dy dz = root + Vec3(dx * scale, dy * scale, dz * scale)
        b.Slab([| p 0.0 0.0 -1.2; p 0.0 2.4 0.8; p 0.0 2.4 2.0; p 0.0 0.0 1.8 |],
               [| 0.16 * scale; 0.05 * scale; 0.05 * scale; 0.16 * scale |], Vec3.unitX, carbon)
        beam b (p 0.0 0.0 -1.2) (p 0.0 2.4 0.8) (0.08 * scale) silverTrim
        b.Box(p 0.0 2.48 1.4, Vec3(0.08 * scale, 0.09 * scale, 0.24 * scale), tealGlow)
        octBeam smooth b (p 0.0 0.0 0.6) (p 0.0 4.2 2.4) (0.10 * scale) (0.03 * scale) silverTrim
        b.Box(p 0.0 4.26 2.42, Vec3(0.08 * scale, 0.08 * scale, 0.08 * scale), tealGlow)

    // Vorderkante, Profilscheitel, Klappenansatz und Hinterkante liegen für
    // Flügelhaut, Tarnplatten und eingelassene Lichtbänder im gleichen Raster.
    let private wingProfile = [|0.,0.; 0.36,0.88; 0.72,0.68; 1.,0.14|]

    let private wingPoint side (ax,zl,zt,yo,th) (u,lift) =
        Vec3(side*ax,yo + max 0.015 th*lift,zl+(zt-zl)*u)

    let private wingThick (_, _, _, _, t) = t

    /// Mehrstufig geschwungener Tarnflügel mit Titan-Silber-Vorderkante und abwechselnden Tarnplatten.
    let internal curvedWing (b: MeshBuilder) (side: float) (stations: (float * float * float * float * float)[]) topCol botCol edgeCol =
        let section (ax, zl, zt, yo, th) =
            let x = side * ax
            let chord = zt - zl
            let zMid = zl + chord * 0.36
            let zAft = zl + chord * 0.72
            let h = max 0.015 th
            [| for station in wingProfile do yield wingPoint side (ax,zl,zt,yo,th) station
               yield Vec3(x, yo - h * 0.14, zt)
               yield Vec3(x, yo - h * 0.56, zAft)
               yield Vec3(x, yo - h * 0.72, zMid) |]
        let secs = stations |> Array.map section
        let center (r: Vec3[]) =
            let mutable s = Vec3.zero
            for p in r do s <- s + p
            s * (1.0 / float r.Length)
        for i in 0 .. secs.Length - 2 do
            let a, c = secs.[i], secs.[i + 1]
            let inside = (center a + center c) * 0.5
            for k in 0 .. 6 do
                let kn = (k + 1) % 7
                let col =
                    if k = 0 then edgeCol
                    elif k = 1 then topCol
                    elif k = 2 then carbon
                    elif k = 3 then seam
                    else botCol
                b.PolygonOutward([| a.[k]; a.[kn]; c.[kn]; c.[k] |], inside, col)
            let leadThick = max 0.018 ((wingThick stations.[i] + wingThick stations.[i + 1]) * 0.085)
            // Aufgeklebtes Absorberband: hellere Kante, die den Umriss zeichnet.
            for lower in [ 1; 6 ] do
                let strip u t = Vec3.lerp (Vec3.lerp a.[0] c.[0] t) (Vec3.lerp a.[lower] c.[lower] t) u
                let raise = Vec3.unitY * (if lower = 1 then leadThick * 0.22 else -leadThick * 0.22)
                b.PolygonOutward([| strip 0.0 0.0; strip 0.0 1.0; strip 0.12 1.0 + raise; strip 0.12 0.0 + raise |], inside, paleSlate)
            // Hinterkanten-Klappenfuge & Scharnier-Aktuatoren.
            let tA = Vec3.lerp a.[2] a.[3] 0.25
            let tC = Vec3.lerp c.[2] c.[3] 0.25
            beam b (Vec3.lerp tA tC 0.08) (Vec3.lerp tA tC 0.92) (leadThick * 0.45) seam
            // Gepfeilte Klappen mit einem Paar verdeckter Stellglieder.
            let flap t u = Vec3.lerp (Vec3.lerp a.[2] a.[3] u) (Vec3.lerp c.[2] c.[3] u) t
            let cover = [|flap 0.08 0.36;flap 0.92 0.36;flap 0.78 0.85;flap 0.16 0.85|]
            ProceduralMeshes.armorPanel b cover Vec3.unitY leadThick (if i%2=0 then obsidian else carbon) seam
            let broad = Vec3.length (c.[2] - a.[2]) > 0.55 * Vec3.length (a.[3] - a.[0])
            for t in (if broad then [0.23;0.70] else [0.50]) do
                let pt u = flap t u + Vec3.unitY*leadThick
                beam b (pt 0.19) (pt 0.62) (leadThick*0.9) gunmetal
        b.PolygonOutward(secs.[0], center secs.[1], obsidian)
        b.PolygonOutward(Array.last secs, center secs.[secs.Length - 2], titanium)

    /// Flügel-Oberflächenplatte zwischen zwei normierten Profilpunkten.
    let internal wingPlate (b: MeshBuilder) (side: float) (stations: (float * float * float * float * float)[]) seg u0 u1 v0 v1 depth color =
        for (uA,hA),(uB,hB) in Array.pairwise wingProfile do
            let left,right = max u0 uA,min u1 uB
            if left < right then
                let at u t =
                    let sample i = wingPoint side stations.[i] (u,hA+(hB-hA)*(u-uA)/(uB-uA))
                    Vec3.lerp (sample seg) (sample (seg+1)) t
                let panel = [|at left v0; at left v1; at right v1; at right v0|]
                let normal = Vec3.normalize (Vec3.cross (panel.[1]-panel.[0]) (panel.[3]-panel.[0]))
                let outward = if normal.Y<0. then -normal else normal
                ProceduralMeshes.armorPanel b panel outward depth color seam

    /// Lichtfuge auf der Flügeloberseite, gleichlaufend zur Vorderkante bei der Profiltiefe `u`.
    let internal wingLine (b: MeshBuilder) (side: float) (stations: (float * float * float * float * float)[]) seg u v0 v1 width color =
        let k = if u < 0.36 then 0 elif u < 0.72 then 1 else 2
        let (uA, hA), (uB, hB) = wingProfile.[k], wingProfile.[k + 1]
        let on q t =
            let sample i = wingPoint side stations.[i] (q, hA + (hB - hA) * (q - uA) / (uB - uA))
            Vec3.lerp (sample seg) (sample (seg + 1)) t
        let n = Vec3.cross (on uB 0.5 - on uA 0.5) (on u 1.0 - on u 0.0)
        lightSeam b (on u v0) (on u v1) (if n.Y < 0.0 then -n else n) width color

    /// Schräg angestellte Tarn-Heckflosse mit Kobalt-Inlay, Silber-Vorderkante & Eisblau-/Cyan-Spitze.
    let internal stealthFin (b: MeshBuilder) (root: Vec3) (side: float) (lean: float) (height: float) (rootChord: float) (tipSweep: float) (tipChord: float) (thick: float) glowTip =
        let t = max 0.025 thick
        // Keilprofil: scharfe Kanten, dickste Stelle bei zwei Fünfteln der Tiefe.
        let skin level u lift =
            let h = level * height
            let chord = rootChord + level * (tipChord - rootChord)
            let k = if u < 0.40 then u / 0.40 else (1.0 - u) / 0.60
            root + Vec3(side * lean * h + lift * t * (1.0 - 0.72 * level) * (0.10 + 0.90 * k), h, level * tipSweep + u * chord)
        let sign = if height < 0.0 then -1.0 else 1.0
        for s in sides do
            let inside = skin 0.5 0.5 -s
            let field l0 l1 u0 u1 lift color =
                let on l u = skin l u s + Vec3.unitX * (s * lift * t)
                b.PolygonOutward([| on l0 u0; on l1 u0; on l1 u1; on l0 u1 |], inside, color)
            for l0, l1, color in [ 0.0, 0.62, carbon; 0.62, 1.0, obsidian ] do
                field l0 l1 0.0 0.40 0.0 color
                field l0 l1 0.40 1.0 0.0 color
            field 0.0 1.0 0.0 0.07 0.05 paleSlate
            // Ruder mit eigenem Feld und Scharnierlinie.
            field 0.10 0.58 0.70 0.96 0.05 slate
            field 0.08 0.60 0.672 0.70 0.05 seam
            field 0.66 0.94 0.12 0.40 0.05 cobalt
            field 0.66 0.94 0.40 0.64 0.05 cobalt
            let n = Vec3.unitX * s
            lightSeam b (skin 0.12 0.62 s + n * (0.05 * t)) (skin (if glowTip then 0.90 else 0.55) 0.62 s + n * (0.05 * t)) n (0.085 * t) (if glowTip then cyan else cyanDim)
        b.PolygonOutward([| skin 1.0 0.0 1.0; skin 1.0 0.40 1.0; skin 1.0 1.0 1.0; skin 1.0 1.0 -1.0; skin 1.0 0.40 -1.0; skin 1.0 0.0 -1.0 |],
                         skin 0.5 0.5 0.0, titanium)
        // Zwei Zähne in der Hinterkante.
        for l0, l1 in [ 0.16, 0.42; 0.50, 0.76 ] do
            let tip = skin ((l0 + l1) * 0.5) 1.0 0.0 + Vec3.unitZ * (0.07 * rootChord)
            for s in sides do
                b.PolygonOutward([| skin l0 1.0 s; skin l1 1.0 s; tip |], skin 0.5 0.5 0.0 - Vec3.unitX * s, armor)
        if glowTip then
            let crest u = skin 1.0 u 0.0 + Vec3.unitY * (sign * 0.02 * t)
            lightSeam b (crest 0.18) (crest 0.82) (Vec3.unitY * sign) (0.09 * t) cyan

    /// Versenkte Tarnfeld-/Kühllamellen-Bucht auf einer Seitenfläche (`normalX = ±1`).
    let internal louverBay (b: MeshBuilder) (center: Vec3) (normalX: float) (halfH: float) (halfL: float) (depth: float) (slats: int) (bright: bool) =
        let nx = Vec3.unitX * normalX
        let frame = [| center + Vec3(0.0, -halfH, -halfL); center + Vec3(0.0, -halfH, halfL)
                       center + Vec3(0.0, halfH, halfL); center + Vec3(0.0, halfH, -halfL) |]
        ProceduralMeshes.armorPanel b frame nx (depth * 0.34) gunmetal seam
        let glowCol = if bright then cyan else iceBlue
        let on y z lift = center + Vec3(0.0, y * halfH, z * halfL) + nx * (depth * lift)
        // Das Licht steht unten im Schacht und verliert sich nach oben.
        tinted b [| on -0.82 -0.90 0.38; on -0.82 0.90 0.38; on -0.10 0.90 0.38; on -0.10 -0.90 0.38 |] [| glowCol; glowCol; cyanDim; cyanDim |] nx
        tinted b [| on -0.10 -0.90 0.38; on -0.10 0.90 0.38; on 0.82 0.90 0.38; on 0.82 -0.90 0.38 |] [| cyanDim; cyanDim; ember; ember |] nx
        for sy in sides do
            b.Box(center + Vec3(0.0, sy * halfH * 0.92, 0.0) + nx * (depth * 0.50),
                  Vec3(max 0.05 (depth * 0.22), max 0.05 (halfH * 0.14), halfL * 0.96), gunmetal)
        // Schräge Lamellen, von der Seite fast geschlossen.
        let n = max 3 (slats * 2)
        for i in 0 .. n - 1 do
            let z0 = -0.90 + 1.80 * float i / float n
            let w = 1.80 / float n
            b.PolygonOutward([| on -0.84 z0 0.42; on -0.84 (z0 + w * 0.74) 0.72; on 0.84 (z0 + w * 1.10) 0.72; on 0.84 (z0 + w * 0.36) 0.42 |], on 0.0 (z0 + w * 0.55) 0.57 - nx * halfL, (if i % 4 = 0 then armor else carbon))
        b.Box(center + nx * (depth * 0.66), Vec3(max 0.04 (depth * 0.16), max 0.04 (halfH * 0.05), halfL * 0.92), gunmetal)

    /// Tarntriebwerk: kantiger Mantel, acht Schubklappen mit Sägezahnkante und ein Kern, von
    /// dem hinter Leitschaufeln nur zwei Lichtringe zu sehen sind. Austritt bei `exit`.
    let internal stealthDrive (smooth: SmoothTracker) (b: MeshBuilder) (exit: Vec3) r =
        let n = 16
        let at d k i =
            let a = 2.0 * Math.PI * (float i + 0.5) / float n
            Vec3(exit.X + cos a * k * r, exit.Y + sin a * k * r, exit.Z + d * r)
        let turned (d0, k0, c0) (d1, k1, c1) (facing: Vec3 -> Vec3) =
            for i in 0 .. n - 1 do
                let a = 2.0 * Math.PI * (float i + 1.0) / float n
                tinted b [| at d0 k0 i; at d0 k0 (i + 1); at d1 k1 (i + 1); at d1 k1 i |] [| c0; c0; c1; c1 |] (facing (Vec3(cos a, sin a, 0.0)))
        let outside (q: Vec3) = q
        let inside (q: Vec3) = -q
        let aft (_: Vec3) = Vec3.unitZ
        smooth.Add(b, fun () ->
            turned (-1.85, 1.02, carbon) (-1.12, 1.09, carbon) outside
            turned (-1.12, 1.09, gunmetal) (-1.02, 1.09, gunmetal) outside)
        turned (-1.02, 1.09, seam) (-1.02, 0.99, seam) aft
        turned (-1.02, 0.99, seam) (-0.20, 0.94, seam) outside
        // Klappen: außen Absorberhaut, zur Spitze hin angelassenes Metall.
        let cool, warm, lip = MeshColor.rgb 0.020 0.023 0.030, MeshColor.metal 0.055 0.055 0.075, MeshColor.metal 0.07 0.11 0.17
        for k in 0 .. n / 2 - 1 do
            let i = 2 * k
            let along t =
                // Klappen folgen der Rundung, nicht der Sehne.
                let p = Vec3.lerp (at 0.0 1.0 i) (at 0.0 1.0 (i + 2)) t
                let u = Vec3.normalize (Vec3(p.X - exit.X, p.Y - exit.Y, 0.0))
                fun d radius -> Vec3(exit.X + u.X * radius * r, exit.Y + u.Y * radius * r, exit.Z + d * r)
            let a0, a1, mid = along 0.04, along 0.96, along 0.5
            let out = mid 0.0 1.0 - Vec3(exit.X, exit.Y, exit.Z)
            for edge in [| a0; a1 |] do
                tinted b [| edge -0.98 1.055; mid -0.98 1.065; mid -0.27 1.030; edge -0.27 1.020 |] [| cool; cool; warm; warm |] out
                b.TriangleColors(edge -0.27 1.020, mid -0.27 1.030, mid 0.0 0.955, warm, warm, lip)
                b.TriangleColors(mid -0.27 1.030, edge -0.27 1.020, mid 0.0 0.955, warm, warm, lip)
                tinted b [| edge -0.27 1.020; mid 0.0 0.955; mid 0.0 0.905; edge -0.27 0.955 |] [| lip; lip; lip; lip |] Vec3.unitZ
                tinted b [| edge -0.27 0.955; mid -0.27 0.960; mid -0.98 0.90; edge -0.98 0.90 |] [| warm; warm; cool; cool |] -out
                b.TriangleColors(edge -0.27 0.955, mid -0.27 0.960, mid 0.0 0.905, warm, warm, lip)
                b.TriangleColors(mid -0.27 0.960, edge -0.27 0.955, mid 0.0 0.905, warm, warm, lip)
            // Stellglied auf jeder zweiten Klappe.
            if k % 2 = 0 then beam b (mid -1.00 1.10) (mid -0.60 1.07) (0.035 * r) titanium
        // Hals: Das Licht der Ringe läuft an der Wand aus.
        smooth.Add(b, fun () ->
            turned (-0.36, 0.88, MeshColor.metal 0.030 0.034 0.044) (-0.72, 0.80, MeshColor.metal 0.030 0.050 0.070) inside
            turned (-0.72, 0.80, ember) (-1.05, 0.70, cyan) inside)
        let floor = -1.05
        turned (floor, 0.70, cyan) (floor, 0.55, cyanCore) aft
        turned (floor, 0.55, seam) (floor + 0.10, 0.50, gunmetal) aft
        turned (floor + 0.10, 0.50, gunmetal) (floor + 0.10, 0.40, seam) aft
        turned (floor, 0.40, cyanDim) (floor, 0.28, cyan) aft
        smooth.Add(b, fun () ->
            turned (floor, 0.28, gunmetal) (floor + 0.34, 0.20, gunmetal) outside
            turned (floor + 0.34, 0.20, gunmetal) (floor + 0.62, 0.02, titanium) outside)
        for i in 0 .. 9 do
            let a = 2.0 * Math.PI * (float i + 0.25) / 10.0
            let radial, across = Vec3(cos a, sin a, 0.0), Vec3(-sin a, cos a, 0.0)
            let q k w d = Vec3(exit.X, exit.Y, exit.Z + d * r) + radial * (k * r) + across * (w * r)
            // Verwundene Leitschaufel vor den Ringen.
            b.PolygonOutward([| q 0.24 -0.020 (floor + 0.22); q 0.24 0.045 (floor + 0.05); q 0.77 0.085 (floor + 0.05); q 0.77 -0.030 (floor + 0.26) |], q 0.5 0.0 (floor - 1.0), carbon)

    /// Positionsleuchte: flacher Tropfen mit schmaler Lichtkante nach außen.
    let internal stealthLamp (b: MeshBuilder) (p: Vec3) size =
        let s = min 0.34 size
        let out = float (sign p.X)
        let at x y z = p + Vec3(out * x * s, y * s, z * s)
        let ring z w h = [| at -w 0.0 z; at 0.0 h z; at w 0.0 z; at 0.0 -h z |]
        b.Loft([| ring -2.6 0.12 0.08; ring -0.9 0.62 0.36; ring 1.1 0.52 0.30; ring 2.4 0.10 0.07 |], true, true, gunmetal)
        lightSeam b (at 0.40 0.24 -0.9) (at 0.38 0.22 1.0) (Vec3(out * 0.6, 0.8, 0.0)) (0.16 * s) cyanCore
        lightSeam b (at 0.40 -0.24 -0.9) (at 0.38 -0.22 1.0) (Vec3(out * 0.6, -0.8, 0.0)) (0.16 * s) cyan

    /// Kanzel aus einem Guss. Die Stützspanten (`hullSection`) werden zu einem runden,
    /// vorn flach anlaufenden Tropfen verschliffen; ein Bügel trennt die Frontscheibe ab.
    /// Bei Großschiffen (`frame` ab 0,1) ist die Haube gepanzert, nur ein gegliedertes
    /// Band an der Stirn trägt Scheiben.
    let internal stealthCanopy (smooth: SmoothTracker) (b: MeshBuilder) (hood: Vec3[][]) frame =
        let large = frame >= 0.1
        let measure (r: Vec3[]) = [| r.[0].Z; (r.[0].X + r.[1].X) * 0.5; r.[2].X - (r.[0].X + r.[1].X) * 0.5; r.[4].Y; r.[0].Y |]
        let keys = hood |> Array.map measure
        let first, final = keys.[0], Array.last keys
        let tall (k: float[]) = k.[4] - k.[3]
        let nose = [| first.[0] - 1.25 * tall first; first.[1]; first.[2] * 0.42; first.[3]; first.[3] + 0.22 * tall first |]
        let stern = [| final.[0] + 0.9 * tall final; final.[1]; final.[2] * 0.55; final.[3]; final.[3] + 0.25 * tall final |]
        let keys = Array.concat [ [| nose |]; keys; [| stern |] ]
        let slope i c =
            let i0, i1 = max 0 (i - 1), min (keys.Length - 1) (i + 1)
            (keys.[i1].[c] - keys.[i0].[c]) / (keys.[i1].[0] - keys.[i0].[0])
        let at i t =
            let a, k = keys.[i], keys.[i + 1]
            let h = k.[0] - a.[0]
            Array.init 5 (fun c ->
                if c = 0 then a.[0] + h * t
                else
                    let t2, t3 = t * t, t * t * t
                    a.[c] * (2.0 * t3 - 3.0 * t2 + 1.0) + k.[c] * (3.0 * t2 - 2.0 * t3)
                    + h * (slope i c * (t3 - 2.0 * t2 + t) + slope (i + 1) c * (t3 - t2)))
        let steps, points = 4, 14
        let section swell (k: float[]) =
            Array.init (points + 1) (fun j ->
                let a = Math.PI * float j / float points
                let bend q = float (sign q) * Math.Pow(abs q, 0.86)
                Vec3(k.[1] - bend (cos a) * (k.[2] + swell), k.[3] + bend (sin a) * (k.[4] - k.[3] + swell), k.[0]))
        let rows = [| for i in 0 .. keys.Length - 2 do
                        for s in 0 .. steps - 1 do yield at i (float s / float steps)
                      yield Array.last keys |]
        smooth.Add(b, fun () ->
            for a, k in Array.pairwise rows do
                let ra, rk = section 0.0 a, section 0.0 k
                let inside = Vec3(a.[1], a.[3] - 0.5 * a.[2], (a.[0] + k.[0]) * 0.5)
                let depth = ((a.[0] + k.[0]) * 0.5 - first.[0]) / (final.[0] - first.[0])
                for j in 0 .. points - 1 do
                    let pane = not large || (depth > -0.10 && depth < 0.34 && j > 1 && j < points - 2)
                    b.PolygonOutward([| ra.[j]; ra.[j + 1]; rk.[j + 1]; rk.[j] |], inside, (if pane then canopy elif depth > 0.8 then carbon else slate)))
        // Bügel und Dichtungen liegen als flache Bänder auf dem Glas.
        let bow i t =
            let k = at i t
            let shift dz = Array.mapi (fun c q -> if c = 0 then q + dz else q) k
            let wide = 0.75 * frame
            let front, back = section (0.30 * frame) (shift -wide), section (0.30 * frame) (shift wide)
            let inside = Vec3(k.[1], k.[3], k.[0])
            smooth.Add(b, fun () ->
                for j in 0 .. points - 1 do
                    b.PolygonOutward([| front.[j]; front.[j + 1]; back.[j + 1]; back.[j] |], inside, titanium))
        bow 1 0.72
        let rail j0 j1 lift color =
            smooth.Add(b, fun () ->
                for a, k in Array.pairwise rows.[1 .. rows.Length - 2] do
                    let ra, rk = section lift a, section lift k
                    b.PolygonOutward([| ra.[j0]; ra.[j1]; rk.[j1]; rk.[j0] |], Vec3(a.[1], a.[3], a.[0]), color))
        rail 0 1 (0.35 * frame) rubber
        rail (points - 1) points (0.35 * frame) rubber
        if large then
            // Holme zwischen den Scheiben und ein Lichtband unter dem Fensterband.
            let post = rows |> Array.filter (fun k -> let d = (k.[0] - first.[0]) / (final.[0] - first.[0]) in d > -0.12 && d < 0.40)
            for j in [ 2; 4; 6; 8; 10; 12 ] do
                for a, k in Array.pairwise post do
                    beam b (section (0.2 * frame) a).[j] (section (0.2 * frame) k).[j] (0.22 * frame) gunmetal

    let internal cockpitGlow (b: MeshBuilder) x y z scale =
        b.Box(Vec3(x, y, z + 0.28 * scale), Vec3(0.22 * scale, 0.28 * scale, 0.14 * scale), rubber)
        b.Box(Vec3(x, y - 0.15 * scale, z - 0.40 * scale), Vec3(0.32 * scale, 0.05 * scale, 0.16 * scale), seam)
        b.Box(Vec3(x, y - 0.08 * scale, z - 0.46 * scale), Vec3(0.26 * scale, 0.04 * scale, 0.04 * scale), cyanCore)
        for s in sides do
            b.Box(Vec3(x + s * 0.20 * scale, y - 0.11 * scale, z - 0.30 * scale), Vec3(0.05 * scale, 0.03 * scale, 0.14 * scale), iceBlue)

    /// Facettierte zylindrische Außen-Triebwerksgondel mit Kobalt-Band, Titan-Spannringen & Cyan-Einlass.
    let internal cylNacelle (smooth: SmoothTracker) (b: MeshBuilder) (x: float) (y: float) (zFront: float) (zRear: float) (radius: float) =
        let ring z r = ProceduralMeshes.ring(12, x, y, z, r, r)
        let len = zRear - zFront
        let z1 = zFront + len * 0.14
        let z2 = zFront + len * 0.30
        let z3 = zFront + len * 0.78
        let cowlEnd = zRear - 0.92*radius
        smooth.Add(b, fun () ->
            b.Loft([| ring zFront (radius * 0.56); ring z1 (radius * 0.90); ring z2 (radius * 1.0)
                      ring z3 (radius * 0.98); ring cowlEnd (radius * 0.78) |], true, true, carbon)
            b.Loft([| ring (zFront + len * 0.24) (radius * 1.05); ring (zFront + len * 0.27) (radius * 1.05) |], false, false, armor)
            b.Loft([| ring (zFront + len * 0.42) (radius * 1.03); ring (zFront + len * 0.54) (radius * 1.03) |], false, false, cobalt)
            b.Loft([| ring (zFront + len * 0.62) (radius * 1.04); ring (zFront + len * 0.70) (radius * 1.04) |], false, false, slate))
        let behind = Vec3(x,y,zRear)
        let intake d w = ring (zFront-radius*d) (radius*w)
        b.Loft([|intake 0. 0.56;intake 0.085 0.51|],false,true,gunmetal)
        b.PolygonOutward(intake 0.09 0.45,behind,seam)
        b.PolygonOutward(intake 0.11 0.34,behind,cyanDim)
        b.PolygonOutward(intake 0.12 0.26,behind,obsidian)
        b.PolygonOutward(intake 0.13 0.12,behind,iceBlue)
        let mouth,edge = intake 0.14 0.23,intake 0.11 0.49
        for i in 0..2..10 do beam b mouth.[i] edge.[i] (0.027*radius) titanium
        let a,c = ring z2 radius,ring z3 (radius*0.98)
        for i in [0;1;4;5;7;10] do
            let j = i+1
            let normal = Vec3.normalize (Vec3.cross (a.[j]-a.[i]) (c.[i]-a.[i]))
            let at t u = Vec3.lerp (Vec3.lerp a.[i] a.[j] u) (Vec3.lerp c.[i] c.[j] u) t
            ProceduralMeshes.armorPanel b [|at 0.11 0.08;at 0.22 0.92;at 0.88 0.92;at 0.98 0.08|]
                                          normal (radius*0.050) (if i%4=0 then slate elif i%2=0 then obsidian else carbon) seam
        b.Box(Vec3(x, y + radius * 0.99, zFront + len * 0.52), Vec3(radius * 0.30, radius * 0.12, len * 0.34), slate)
        lightSeam b (Vec3(x, y + radius * 1.12, zFront + len * 0.34)) (Vec3(x, y + radius * 1.12, zFront + len * 0.72)) Vec3.unitY (0.022 * radius) cyan

    /// Feine nach vorn zeigende Sensor-/ECM-Sonde.
    let internal sensorMast (smooth: SmoothTracker) (b: MeshBuilder) (a: Vec3) (c: Vec3) r0 r1 =
        octBeam smooth b a c r0 r1 silverTrim

    let private finish (smooth: SmoothTracker) (b: MeshBuilder) (drives: (Vec3 * float)[]) (lamps: Vec3[]) lampSize =
        for p, r in drives do stealthDrive smooth b p r
        for p in lamps do stealthLamp b p lampSize
        smoothMesh smooth (b.Build())

    let wraithDrives = pair 1.35 0.05 8.00 |> Array.map (fun p -> p, 0.72)
    let wraithLights = pair 6.72 0.18 4.45

    // Halbspant der Wraith von der Rückenmitte über Rückgrat, Triebwerksbuckel und Kante
    // bis zur Kielmitte, je Zeile (x, y). Rumpf und Flügelwurzel gehen ohne Absatz ineinander über.
    let private wraithRibs =
        [| -8.00, [| 0.,-0.06; 0.02,-0.06; 0.035,-0.07; 0.045,-0.075; 0.055,-0.08; 0.065,-0.085; 0.08,-0.10; 0.05,-0.12; 0.04,-0.13; 0.025,-0.14; 0.01,-0.15; 0.,-0.15 |]
           -6.95, [| 0.,0.17; 0.10,0.16; 0.20,0.11; 0.28,0.06; 0.36,0.01; 0.44,-0.04; 0.57,-0.10; 0.44,-0.17; 0.34,-0.24; 0.22,-0.30; 0.10,-0.34; 0.,-0.35 |]
           -5.60, [| 0.,0.42; 0.20,0.41; 0.42,0.31; 0.58,0.22; 0.74,0.12; 0.92,0.02; 1.17,-0.09; 0.92,-0.22; 0.72,-0.38; 0.46,-0.50; 0.20,-0.56; 0.,-0.57 |]
           -4.00, [| 0.,0.66; 0.30,0.64; 0.62,0.50; 0.84,0.38; 1.06,0.25; 1.32,0.10; 1.74,-0.07; 1.40,-0.20; 1.05,-0.44; 0.66,-0.62; 0.28,-0.70; 0.,-0.71 |]
           -2.40, [| 0.,0.86; 0.40,0.83; 0.76,0.65; 1.04,0.57; 1.42,0.46; 1.80,0.24; 2.36,-0.04; 2.10,-0.15; 1.55,-0.36; 0.86,-0.72; 0.34,-0.82; 0.,-0.83 |]
           -0.40, [| 0.,1.00; 0.46,0.96; 0.78,0.74; 1.08,0.80; 1.58,0.74; 2.08,0.33; 2.64,0.01; 2.34,-0.15; 1.90,-0.48; 0.90,-0.78; 0.36,-0.87; 0.,-0.88 |]
           2.00, [| 0.,1.06; 0.46,1.02; 0.74,0.76; 1.06,0.96; 1.64,0.92; 2.16,0.42; 2.66,0.03; 2.32,-0.15; 1.95,-0.64; 0.90,-0.80; 0.36,-0.88; 0.,-0.90 |]
           4.60, [| 0.,0.94; 0.42,0.90; 0.68,0.66; 1.00,0.93; 1.68,0.91; 2.15,0.44; 2.54,0.04; 2.25,-0.14; 1.86,-0.63; 0.86,-0.74; 0.34,-0.80; 0.,-0.81 |]
           6.30, [| 0.,0.66; 0.32,0.62; 0.56,0.44; 0.95,0.82; 1.72,0.82; 2.12,0.36; 2.32,0.05; 2.10,-0.12; 1.80,-0.60; 0.88,-0.62; 0.36,-0.52; 0.,-0.52 |]
           7.10, [| 0.,0.38; 0.22,0.35; 0.46,0.24; 0.98,0.72; 1.70,0.72; 2.04,0.34; 2.12,0.05; 2.00,-0.15; 1.72,-0.57; 0.95,-0.60; 0.40,-0.30; 0.,-0.28 |] |]

    // Die Hinterkante zeichnet ein W: Keine Kante steht quer zur Flugrichtung.
    let private wraithWing =
        [| 2.10, -2.75, 5.20, -0.03, 0.30
           2.95, -1.55, 6.05, -0.05, 0.26
           4.00, -0.05, 4.95, -0.06, 0.21
           5.10, 1.45, 5.75, -0.02, 0.16
           5.95, 2.70, 4.95, 0.05, 0.12
           6.50, 3.65, 5.45, 0.14, 0.08
           6.86, 4.55, 5.85, 0.26, 0.04 |]

    /// Schwerer Tarnjäger »Wraith« (16 m). Von der Klingennase läuft eine durchgehende Kante
    /// in den Doppeldelta-Flügel, die Triebwerke liegen unter zwei Buckeln. Achse, Düsen,
    /// Waffenpylone und Außenmaße hängen an ShipHardpoints und DuelFlight.
    let wraith () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let half s = wraithRibs |> Array.map (fun (z, row) -> row |> Array.map (fun (x, y) -> Vec3(s * x, y, z)))
        for s in sides do
            let ribs = half s
            // Rückgrat, Tal, Buckel innen, Scheitel, Buckel außen, Kante; darunter fünf Kielstreifen.
            let skin = [| obsidian; obsidian; carbon; slate; carbon; slate; carbon; obsidian; obsidian; carbon; carbon |]
            smooth.Add(b, fun () ->
                facets b ribs.[0 .. 1] (Array.create 11 obsidian)
                facets b ribs.[1 ..] skin)
            let rear = Array.last ribs
            for t, u in [ 0, 11; 1, 10; 3, 9; 4, 8; 5, 7 ] |> List.pairwise |> List.map (fun ((a, c), (d, e)) -> (a, d), (c, e)) do
                let (t0, t1), (u0, u1) = t, u
                b.PolygonOutward([| rear.[t0]; rear.[t1]; rear.[u1]; rear.[u0] |], rear.[t0] - Vec3.unitZ, seam)
            b.PolygonOutward([| rear.[1]; rear.[2]; rear.[3] |], rear.[2] - Vec3.unitZ, seam)
            b.PolygonOutward([| rear.[5]; rear.[6]; rear.[7] |], rear.[6] - Vec3.unitZ, seam)

            // Lichtfuge entlang der Kante, von der Nase bis an den Flügel.
            let on i t u =
                let a, c = ribs.[i], ribs.[i + 1]
                Vec3.lerp (Vec3.lerp a.[5] a.[6] u) (Vec3.lerp c.[5] c.[6] u) t
            let up i =
                let n = Vec3.cross (on i 1.0 0.5 - on i 0.0 0.5) (on i 0.5 1.0 - on i 0.5 0.0)
                if n.Y < 0.0 then -n else n
            lightSeam b (on 2 0.10 0.52) (on 2 0.97 0.52) (up 2) 0.022 iceBlue
            lightSeam b (on 3 0.10 0.52) (on 3 0.92 0.52) (up 3) 0.026 cyan

            // Lufteinlass unter der Kante: schräg geschnitten, damit er nach vorn nicht spiegelt.
            let duct z0 rake shrink =
                let mid = Vec3(s * 1.52, -0.44, 0.0)
                [| 2.16, -0.13, 0.0; 1.98, -0.64, 0.85; 1.02, -0.82, 1.0; 0.92, -0.42, 0.35 |]
                |> Array.map (fun (x, y, k) ->
                    let p = mid + (Vec3(s * x, y, 0.0) - mid) * shrink
                    Vec3(p.X, p.Y, z0 + rake * k))
            let mouth, trunk, sink = duct -2.45 0.95 1.0, duct -0.8 0.4 1.03, duct 3.2 0.0 0.88
            b.Loft([| mouth; trunk; sink |], false, false, carbon)
            let lip, throat = duct -2.45 0.95 0.88, duct -1.15 0.5 0.74
            for i in 0 .. 3 do
                let j = (i + 1) % 4
                b.PolygonOutward([| mouth.[i]; mouth.[j]; lip.[j]; lip.[i] |], Vec3(s * 1.52, -0.44, 0.0), paleSlate)
                let wall = [| lip.[i]; lip.[j]; throat.[j]; throat.[i] |]
                let centre = (lip.[i] + lip.[j]) * 0.5
                b.PolygonOutward(wall, centre + (centre - Vec3(s * 1.52, -0.44, centre.Z)), seam)
            b.PolygonOutward(throat, Vec3(s * 1.52, -0.44, 2.0), seam)
            for k in [ 0.25; 0.5; 0.75 ] do
                let top, low = Vec3.lerp throat.[0] throat.[3] k, Vec3.lerp throat.[1] throat.[2] k
                beam b (top - Vec3.unitZ * 0.05) (low - Vec3.unitZ * 0.05) 0.022 gunmetal
            lightSeam b (Vec3.lerp throat.[0] throat.[3] 0.12 - Vec3.unitZ * 0.12) (Vec3.lerp throat.[0] throat.[3] 0.88 - Vec3.unitZ * 0.12) -Vec3.unitZ 0.020 cyanDim

            curvedWing b s wraithWing carbon obsidian slate
            wingPlate b s wraithWing 1 0.24 0.66 0.10 0.92 0.018 slate
            wingPlate b s wraithWing 2 0.24 0.66 0.06 0.94 0.018 cobalt
            wingPlate b s wraithWing 3 0.24 0.66 0.06 0.94 0.016 slate
            wingLine b s wraithWing 1 0.13 0.10 0.94 0.024 cyan
            wingLine b s wraithWing 2 0.13 0.04 0.96 0.024 cyan
            wingLine b s wraithWing 3 0.13 0.04 0.96 0.022 cyan
            wingLine b s wraithWing 4 0.15 0.06 0.92 0.018 iceBlue
            stealthFin b (Vec3(s * 1.86, 0.62, 2.70)) s 0.44 2.09 3.15 2.45 1.20 0.13 true
            // Wurzelverkleidung der Flosse.
            b.Loft([| for z, w, h in [ 2.30, 0.03, 0.02; 3.10, 0.15, 0.16; 4.90, 0.16, 0.18; 6.10, 0.04, 0.03 ] ->
                        [| Vec3(s * (1.86 - w * 1.3), 0.66, z); Vec3(s * 1.86, 0.70 + h, z); Vec3(s * (1.90 + w * 1.6), 0.52, z) |] |], true, true, carbon)

            // Waffenpylon: verkleideter Doppellaser, Mündung an ShipHardpoints.wraithGun….
            let pod = NoxWingMeshes.octBeam smooth b
            pod (Vec3(s * 3.15, -0.34, 0.62)) (Vec3(s * 3.15, -0.34, 1.10)) 0.085 0.17 gunmetal
            pod (Vec3(s * 3.15, -0.34, 1.10)) (Vec3(s * 3.15, -0.33, 2.90)) 0.17 0.16 carbon
            pod (Vec3(s * 3.15, -0.33, 2.90)) (Vec3(s * 3.15, -0.30, 3.90)) 0.16 0.03 obsidian
            pod (Vec3(s * 3.15, -0.34, 0.14)) (Vec3(s * 3.15, -0.34, 0.66)) 0.052 0.060 titanium
            pod (Vec3(s * 3.15, -0.34, 0.10)) (Vec3(s * 3.15, -0.34, 0.145)) 0.036 0.036 cyanCore
            b.Slab([| Vec3(s * 3.15, -0.24, 1.00); Vec3(s * 3.15, -0.02, 0.60); Vec3(s * 3.15, -0.02, 3.30); Vec3(s * 3.15, -0.24, 2.90) |],
                   [| 0.05; 0.07; 0.07; 0.05 |], Vec3.unitX, carbon)
            for z in [ 1.35; 1.75; 2.15 ] do
                lightSeam b (Vec3(s * 3.315, -0.30, z)) (Vec3(s * 3.315, -0.30, z + 0.20)) (Vec3.unitX * s) 0.012 cyanDim
            rcsQuad b (Vec3(s * 1.30, -0.06, -4.95)) s 0.55

        // Rückgrat hinter der Kanzel, darauf der Lamellenrücken des Tarnfelds.
        stealthVentGrille b 0.0 1.015 3.05 0.34 1.45
        stealthCanopy smooth b
            [| ProceduralMeshes.hullSection 0.0 -4.85 0.36 0.30 0.72
               ProceduralMeshes.hullSection 0.0 -3.70 0.58 0.40 1.16
               ProceduralMeshes.hullSection 0.0 -2.30 0.68 0.55 1.42
               ProceduralMeshes.hullSection 0.0 -0.70 0.60 0.68 1.42
               ProceduralMeshes.hullSection 0.0 0.90 0.38 0.80 1.22 |] 0.045
        // Heckdorn zwischen den Düsen mit gedämpftem Anfluglicht.
        b.Loft([| for z, w, hi, lo in [ 6.90, 0.44, 0.40, -0.30; 7.50, 0.30, 0.24, -0.16; 7.98, 0.05, 0.06, 0.0 ] ->
                    [| Vec3(-w * 0.5, hi, z); Vec3(w * 0.5, hi, z); Vec3(w, (hi + lo) * 0.5, z); Vec3(w * 0.5, lo, z); Vec3(-w * 0.5, lo, z); Vec3(-w, (hi + lo) * 0.5, z) |] |],
               true, true, carbon)
        b.Box(Vec3(0.0, 0.335, 7.22), Vec3(0.022, 0.014, 0.055), amberPip)
        finish smooth b wraithDrives wraithLights 0.18

    let eclipseDrives = pair 0.92 0.04 6.00 |> Array.map (fun p -> p, 0.54)
    let eclipseLights = pair 6.45 0.34 3.45

    /// Leichter Tarnjäger »Eclipse« (12 m) — reiner Sichel-Nurflügler mit Schwarm-Tarnemitter.
    let eclipse () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        stealthHull b 0.0
            [| -6.00, 0.14, -0.18, 0.05
               -4.10, 0.96, -0.46, 0.46
               -1.60, 1.72, -0.64, 0.82
               1.60, 2.10, -0.68, 0.88
               4.20, 1.86, -0.58, 0.72
               5.45, 1.50, -0.46, 0.56 |]
            carbon obsidian obsidian seam
        cockpitGlow b 0.0 0.60 -2.40 0.72
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -4.25 0.48 0.22 0.66
               rib 0.0 -2.40 0.76 0.36 1.24
               rib 0.0 -0.20 0.80 0.42 1.28
               rib 0.0 1.85 0.56 0.52 0.94 |] 0.045
        // Ventraler Schwarm-Tarnfeld-Emitter.
        stealthEmitterPod smooth b (Vec3(0.0, -0.66, 0.40)) (-Vec3.unitY) 0.42
        stealthVentGrille b 0.0 0.845 2.85 0.32 1.10
        for s in sides do
            stealthHull b (s * 1.18)
                [| -2.60, 0.42, 0.05, 0.64
                   0.40, 0.58, 0.02, 0.84
                   3.80, 0.48, 0.02, 0.66 |]
                slate cobalt carbon seam
            b.Box(Vec3(s * 1.18, 0.36, -2.64), Vec3(0.28, 0.18, 0.07), seam)
            b.Box(Vec3(s * 1.18, 0.36, -2.72), Vec3(0.24, 0.045, 0.03), cyanDim)
            stealthEmitterPod smooth b (Vec3(s*1.31,0.83,0.4)) Vec3.unitY 0.235
            let wing =
                [| 1.45, -3.10, 4.40, -0.02, 0.34
                   2.55, -2.30, 5.05, -0.05, 0.28
                   3.80, -1.10, 3.85, -0.03, 0.21
                   5.10, 0.45, 4.75, 0.05, 0.15
                   6.10, 1.95, 3.95, 0.20, 0.09
                   6.60, 3.05, 4.65, 0.42, 0.04 |]
            curvedWing b s wing carbon obsidian slate
            wingPlate b s wing 1 0.24 0.66 0.10 0.90 0.018 slate
            wingPlate b s wing 3 0.24 0.66 0.06 0.94 0.018 cobalt
            wingLine b s wing 1 0.13 0.10 0.94 0.022 cyan
            wingLine b s wing 2 0.13 0.05 0.96 0.022 cyan
            wingLine b s wing 3 0.13 0.05 0.95 0.020 cyan
            wingLine b s wing 4 0.15 0.06 0.92 0.016 iceBlue
            rcsQuad b (Vec3(s * 1.25, -0.10, -2.85)) s 0.72
        finish smooth b eclipseDrives eclipseLights 0.16

    let ghostDrives = pair 0.62 0.02 7.00 |> Array.map (fun p -> p, 0.44)
    let ghostLights = pair 4.12 0.06 4.10

    /// Spähjäger »Ghost« (14 m) — extrem schlanker Nadel-Aufklärungsjäger mit V-Leitwerk.
    let ghost () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        stealthHull b 0.0
            [| -5.90, 0.18, -0.18, 0.06
               -3.20, 0.62, -0.36, 0.28
               -0.60, 1.12, -0.52, 0.56
               2.40, 1.46, -0.58, 0.64
               5.20, 1.32, -0.50, 0.56
               6.56, 1.10, -0.42, 0.46 |]
            carbon obsidian obsidian seam
        for s in sides do
            sensorMast smooth b (Vec3(s * 0.16, -0.04, -5.60)) (Vec3(s * 0.08, -0.04, -7.00)) 0.05 0.018
            b.Box(Vec3(s * 0.09, -0.04, -6.97), Vec3(0.018, 0.018, 0.03), tealGlow)
        // Kardanische ventrale Aufklärungsoptik.
        stealthEmitterPod smooth b (Vec3(0.0, -0.48, -2.50)) (-Vec3.unitZ) 0.24
        cockpitGlow b 0.0 0.48 -0.85 0.58
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -2.65 0.34 0.18 0.52
               rib 0.0 -0.95 0.54 0.30 1.00
               rib 0.0 0.90 0.52 0.36 1.02
               rib 0.0 2.55 0.36 0.42 0.72 |] 0.04
        ecmBladeCluster smooth b (Vec3(0.0, 0.62, 3.80)) 0.32
        for s in sides do
            stealthHull b (s * 0.96)
                [| 0.20, 0.38, -0.34, 0.44
                   3.20, 0.54, -0.42, 0.54
                   6.10, 0.44, -0.36, 0.46 |]
                slate cobalt carbon seam
            b.Box(Vec3(s * 0.96, 0.05, 0.14), Vec3(0.28, 0.24, 0.06), seam)
            b.Box(Vec3(s * 0.96, 0.05, 0.07), Vec3(0.22, 0.044, 0.03), iceBlue)
            // Gestaffelte Empfangsfelder beiderseits der Kanzel.
            for i in 0..3 do
                let z = 0.72+float i*0.41
                beam b (Vec3(s*0.82,0.53,z)) (Vec3(s*1.28,0.45,z+0.2)) 0.06 (if i=1 then cobaltTrim else gunmetal)
            let wing =
                [| 1.05, 0.20, 5.05, -0.02, 0.22
                   1.95, 1.35, 5.75, -0.04, 0.17
                   2.95, 2.55, 4.90, -0.02, 0.12
                   3.80, 3.45, 5.40, 0.04, 0.08
                   4.20, 4.00, 5.70, 0.12, 0.04 |]
            curvedWing b s wing carbon obsidian slate
            wingPlate b s wing 1 0.24 0.66 0.10 0.90 0.016 cobalt
            wingLine b s wing 1 0.14 0.05 0.95 0.018 cyan
            wingLine b s wing 2 0.14 0.05 0.95 0.018 cyan
            wingLine b s wing 3 0.15 0.05 0.92 0.014 iceBlue
            rcsQuad b (Vec3(s * 0.92, -0.06, -1.65)) s 0.62
            stealthFin b (Vec3(s * 0.78, 0.42, 2.75)) s 0.48 1.95 2.40 1.55 1.35 0.08 true
        finish smooth b ghostDrives ghostLights 0.14

    let nexusDrives = [| Vec3(0.0, 0.0, 2.46), 0.52 |]
    let nexusLights = pair 1.96 0.0 -0.18

    /// Autonome Tarndrohne »Nexus« (5 m) — Kugeldrohne mit Iris-Zentralauge und 4 Hydraulik-Klauen.
    let nexus () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let sphereRing z r = ProceduralMeshes.ring(14, 0.0, 0.0, z, r, r)
        smooth.Add(b, fun () ->
            b.Loft([| sphereRing -1.05 0.72
                      sphereRing -0.78 1.18
                      sphereRing -0.25 1.42
                      sphereRing 0.40 1.40
                      sphereRing 1.05 1.16
                      sphereRing 1.75 0.80
                      sphereRing 1.97 0.56 |], true, true, slate))
        smooth.Add(b, fun () ->
            b.Loft([| sphereRing -1.16 0.82; sphereRing -0.92 1.08 |], true, false, slate)
            b.Loft([| sphereRing -0.14 1.49; sphereRing 0.14 1.49 |], false, false, gunmetal)
            b.Loft([| sphereRing 0.22 1.46; sphereRing 0.48 1.44 |], false, false, cobalt)
            b.Loft([| sphereRing 0.76 1.32; sphereRing 0.96 1.24 |], false, false, armor))
        // Mehrschichtiges Cyan-/Türkis-Zentralauge mit 4 Iris-Blendenlamellen.
        // Sieben überlappende Blenden um den optischen Kern.
        let rim,iris = sphereRing -1.18 0.82,sphereRing -1.32 0.42
        b.Loft([|rim;iris|],false,true,obsidian)
        for i in 0..2..12 do
            let j = (i+2)%14
            let facet = [|rim.[i];rim.[i+1];rim.[j];iris.[(j+1)%14];iris.[i+1]|]
            ProceduralMeshes.armorPanel b facet (-Vec3.unitZ) 0.046 (if i%4=0 then cobalt else gunmetal) seam
            beam b rim.[i] iris.[i+1] 0.021 titanium
        b.PolygonOutward(sphereRing -1.34 0.39, Vec3.unitZ, tealGlow)
        b.Loft([|sphereRing -1.34 0.33;sphereRing -1.42 0.24|],false,true,canopy)
        b.PolygonOutward(sphereRing -1.43 0.17, Vec3.unitZ, cyanCore)
        let fore,band = sphereRing -0.75 1.21,sphereRing -0.18 1.48
        for i in 0..13 do
            let j = (i+1)%14
            let n = Vec3.normalize (Vec3.cross (fore.[j]-fore.[i]) (band.[i]-fore.[i]))
            ProceduralMeshes.armorPanel b [|fore.[i];fore.[j];band.[j];band.[i]|] n 0.048
                                          (if i%7=0 then cobalt elif i%2=0 then slate else carbon) seam
        for sx in sides do
            for sy in sides do
                b.Box(Vec3(sx * 0.50, sy * 0.50, -1.21), Vec3(0.16, 0.08, 0.08), titanium)
        // Dorsale Klingen-Antennen & ventraler Sensorknoten.
        b.Loft([| for z, w, h in [ -0.70, 0.10, 1.30; -0.30, 0.30, 1.56; 0.45, 0.30, 1.56; 1.00, 0.08, 1.30 ] ->
                    [| Vec3(-w * 0.55, h, z); Vec3(w * 0.55, h, z); Vec3(w, 1.20, z); Vec3(-w, 1.20, z) |] |], true, true, slate)
        ecmBladeCluster smooth b (Vec3(0.0, 1.54, 0.28)) 0.28
        stealthEmitterPod smooth b (Vec3(0.0, -1.36, 0.35)) (-Vec3.unitY) 0.26
        // Vier gekrümmte, hydraulisch artikulierte Tarn-Greifklauen mit Sabotage-Spitzen.
        for sx in sides do
            for sy in sides do
                let p x y z = Vec3(sx * x, sy * y, z)
                let shoulder = p 1.06 0.84 0.15
                let elbow = p 1.56 1.18 -0.92
                let wrist = p 1.34 1.02 -1.92
                let tip = p 0.86 0.64 -2.50
                octBeam smooth b shoulder elbow 0.26 0.22 armor
                octBeam smooth b elbow wrist 0.21 0.15 slate
                octBeam smooth b wrist tip 0.14 0.055 silverTrim
                // Hydraulik-Mikrokolben & Energiekanal entlang der Klauen.
                octBeam smooth b (shoulder + p -0.14 -0.16 -0.10) (elbow + p -0.14 -0.16 0.05) 0.075 0.055 titanium
                octBeam smooth b (elbow + p 0.12 0.12 -0.10) (wrist + p 0.10 0.10 0.10) 0.022 0.022 cyan
                octBeam smooth b (shoulder + Vec3(0.0, 0.0, -0.10)) (shoulder + Vec3(0.0, 0.0, 0.10)) 0.30 0.30 rubber
                octBeam smooth b (elbow + Vec3(0.0, 0.0, -0.09)) (elbow + Vec3(0.0, 0.0, 0.09)) 0.26 0.26 cobaltTrim
                octBeam smooth b (wrist + Vec3(0.0, 0.0, -0.06)) (wrist + Vec3(0.0, 0.0, 0.06)) 0.19 0.19 titanium
                let axis = Vec3.normalize (p 1. 0.76 0.)
                for joint,r in [elbow,0.26;wrist,0.19] do
                    let at t = joint + axis*(t*r)
                    octBeam smooth b (at 0.72) (at 1.08) (0.65*r) (0.52*r) gunmetal
                    octBeam smooth b (at 1.08) (at 1.13) (0.34*r) (0.34*r) iceBlue
                let claw t = Vec3.lerp wrist tip t
                octBeam smooth b (claw 0.33) (claw 0.56) 0.145 0.118 cobalt
                octBeam smooth b (claw 0.8) tip 0.085 0.063 tealGlow
                b.Box(tip, Vec3(0.04, 0.04, 0.055), cyanCore)
        for s in sides do
            octBeam smooth b (Vec3(s * 1.36, 0.0, -0.10)) (Vec3(s * 1.92, 0.0, -0.18)) 0.18 0.14 gunmetal
            b.Loft([| for z, w in [ -0.62, 0.05; -0.36, 0.14; 0.02, 0.14; 0.34, 0.04 ] -> [| Vec3(s * 1.92 - w, 0.0, z); Vec3(s * 1.92, w, z); Vec3(s * 1.92 + w, 0.0, z); Vec3(s * 1.92, -w, z) |] |], true, true, slate)
            lightSeam b (Vec3(s * 1.90, 0.14, -0.36)) (Vec3(s * 1.90, 0.14, 0.00)) Vec3.unitY 0.018 iceBlue
        finish smooth b nexusDrives nexusLights 0.14
