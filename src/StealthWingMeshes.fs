namespace SpaceEngine

open System

/// Farbpalette der Geheimflotte »Die Unbekannten«: tiefes Obsidian & Tarn-Schiefergrau,
/// Mitternachts-Kobalt-Bänder, gebürstetes Titan/Silber, Rauchglas und mehrschichtige
/// Lichthierarchie (Cyan-Kern, elektrisches Cyan, Eisblau, Spektral-Türkis, Amber-Wartungspips).
module internal StealthLivery =
    let seam = MeshColor.rgb 0.007 0.009 0.013
    let obsidian = MeshColor.rgb 0.017 0.021 0.029
    let carbon = MeshColor.rgb 0.030 0.036 0.046
    let slate = MeshColor.rgb 0.056 0.064 0.078
    let armor = MeshColor.rgb 0.104 0.116 0.136
    let paleSlate = MeshColor.rgb 0.158 0.172 0.194
    let cobalt = MeshColor.rgb 0.026 0.050 0.098
    let cobaltTrim = MeshColor.rgb 0.048 0.088 0.155
    let gunmetal = MeshColor.metal 0.14 0.16 0.20
    let titanium = MeshColor.metal 0.27 0.30 0.35
    let silverTrim = MeshColor.metal 0.38 0.42 0.48
    let rubber = MeshColor.rubber 0.016 0.020 0.026
    let canopy = MeshColor.glass 0.014 0.026 0.048 0.12
    let cyanCore = MeshColor.glow 0.70 0.98 1.0 1.0
    let cyan = MeshColor.glow 0.14 0.84 1.0 0.94
    let iceBlue = MeshColor.glow 0.36 0.74 1.0 0.78
    let tealGlow = MeshColor.glow 0.06 0.94 0.78 0.88
    let cyanDim = MeshColor.glow 0.08 0.38 0.58 0.56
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
                    zonePanel b a c face 0.03 0.16 0.06 0.94 depth paleSlate seam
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
                            elif tone < 7 then armor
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
                                  (if face=1 then 0.81 else 0.38) (d*1.12) gunmetal seam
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
                    beam b (Vec3.lerp la lc 0.06) (Vec3.lerp la lc 0.94) (min 0.24 (d * 0.42)) titanium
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
        b.Box(p 0.0 0.68 -0.12, Vec3(0.52 * scale, 0.14 * scale, 0.14 * scale), cyanCore)
        b.Box(p 0.0 0.86 -0.22, Vec3(0.24 * scale, 0.12 * scale, 0.18 * scale), tealGlow)
        for s in sides do
            octBeam smooth b (p (s * 0.34) 0.52 -0.55) (p (s * 0.34) 0.52 -2.65) (0.14 * scale) (0.08 * scale) silverTrim
            octBeam smooth b (p (s * 0.34) 0.52 -0.55) (p (s * 0.34) 0.52 -1.25) (0.20 * scale) (0.18 * scale) gunmetal
            b.Box(p (s * 0.34) 0.52 -2.68, Vec3(0.06 * scale, 0.06 * scale, 0.06 * scale), cyanCore)

    /// Kompakter 4-Düsen-Kaltgas-Steuerblock mit Eisblau-Statuspunkt.
    let internal rcsQuad (b: MeshBuilder) (p: Vec3) side scale =
        b.Box(p, Vec3(0.14 * scale, 0.14 * scale, 0.34 * scale), gunmetal)
        for dz in [ -0.16; 0.16 ] do
            b.Box(p + Vec3(side * 0.13 * scale, 0.03 * scale, dz * scale), Vec3(0.03 * scale, 0.045 * scale, 0.045 * scale), seam)
            b.Box(p + Vec3(0.0, 0.13 * scale, dz * scale), Vec3(0.045 * scale, 0.03 * scale, 0.045 * scale), seam)
        b.Box(p + Vec3(side * 0.14 * scale, 0.08 * scale, 0.0), Vec3(0.025 * scale, 0.025 * scale, 0.07 * scale), iceBlue)

    /// Tief liegendes Kühl- und Plasma-Abluftgitter mit Gummirahmen, Türkis-/Cyan-Schimmer & Titan-Lamellen.
    let internal stealthVentGrille (b: MeshBuilder) x y z halfW halfL =
        let depth = max 0.18 (halfW*0.68)
        let casing dz width top = ProceduralMeshes.hullSection x (z+dz) width (y-depth) (y+top)
        let edge = halfL+halfW*0.34
        AetherTrafficMeshes.shell b [|casing -edge halfW (-depth*0.48); casing -halfL (halfW*1.14) 0.
                                      casing halfL (halfW*1.14) 0.; casing edge halfW (-depth*0.48)|]
                                  seam gunmetal carbon obsidian
        b.Box(Vec3(x, y, z), Vec3(halfW + 0.14, 0.10, halfL + 0.14), rubber)
        b.Box(Vec3(x, y + 0.02, z), Vec3(halfW, 0.10, halfL), seam)
        b.Box(Vec3(x, y + 0.09, z), Vec3(halfW * 0.52, 0.05, halfL * 0.88), cyanDim)
        b.Box(Vec3(x, y + 0.11, z), Vec3(halfW * 0.18, 0.05, halfL * 0.80), tealGlow)
        let n = max 3 (min 9 (int (halfL * 1.15)))
        for i in 0 .. n - 1 do
            let dz = halfL * ((2.0 * float i + 1.0) / float n - 1.0)
            b.Box(Vec3(x, y + 0.16, z + dz), Vec3(halfW * 0.92, 0.09, max 0.04 (0.42 * halfL / float n)), titanium)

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
                    elif k = 2 then (if i % 2 = 0 then armor else obsidian)
                    elif k = 3 then seam
                    else botCol
                b.PolygonOutward([| a.[k]; a.[kn]; c.[kn]; c.[k] |], inside, col)
            let leadThick = max 0.018 ((wingThick stations.[i] + wingThick stations.[i + 1]) * 0.085)
            beam b (Vec3.lerp a.[0] c.[0] 0.04) (Vec3.lerp a.[0] c.[0] 0.96) leadThick silverTrim
            // Hinterkanten-Klappenfuge & Scharnier-Aktuatoren.
            let tA = Vec3.lerp a.[2] a.[3] 0.25
            let tC = Vec3.lerp c.[2] c.[3] 0.25
            beam b (Vec3.lerp tA tC 0.08) (Vec3.lerp tA tC 0.92) (leadThick * 0.45) seam
            beam b (Vec3.lerp a.[3] c.[3] 0.12) (Vec3.lerp a.[3] c.[3] 0.88) (leadThick * 0.48) gunmetal
            // Gepfeilte Klappen mit einem Paar verdeckter Stellglieder.
            let flap t u = Vec3.lerp (Vec3.lerp a.[2] a.[3] u) (Vec3.lerp c.[2] c.[3] u) t
            let cover = [|flap 0.08 0.36;flap 0.92 0.36;flap 0.78 0.85;flap 0.16 0.85|]
            ProceduralMeshes.armorPanel b cover Vec3.unitY leadThick (if i%2=0 then carbon else slate) seam
            for t in [0.23;0.70] do
                let pt u = flap t u + Vec3.unitY*leadThick
                beam b (pt 0.19) (pt 0.62) (leadThick*1.25) gunmetal
                beam b (pt 0.47) (pt 0.76) (leadThick*0.62) titanium
            if i>0 then
                let start,stop = Vec3.lerp a.[0] c.[0] 0.16,Vec3.lerp a.[0] c.[0] 0.60
                beam b start stop (leadThick*1.45) obsidian
                beam b (start-Vec3.unitZ*leadThick) (stop-Vec3.unitZ*leadThick) (leadThick*0.69) cyanDim
        b.PolygonOutward(secs.[0], center secs.[1], obsidian)
        b.PolygonOutward(Array.last secs, center secs.[secs.Length - 2], silverTrim)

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

    /// Schräg angestellte Tarn-Heckflosse mit Kobalt-Inlay, Silber-Vorderkante & Eisblau-/Cyan-Spitze.
    let internal stealthFin (b: MeshBuilder) (root: Vec3) (side: float) (lean: float) (height: float) (rootChord: float) (tipSweep: float) (tipChord: float) (thick: float) glowTip =
        let p h z = root + Vec3(side * lean * h, h, z)
        let t = max 0.025 thick
        let pts = [| p 0.0 0.0; p height tipSweep; p height (tipSweep + tipChord); p 0.0 rootChord |]
        b.Slab(pts, [| t; t * 0.28; t * 0.28; t |], Vec3.unitX, obsidian)
        for s in sides do
            let normal = Vec3.unitX*s
            let skin level u =
                let chord = rootChord + level*(tipChord-rootChord)
                p (level*height) (level*tipSweep + u*chord) + normal*(t*(1.-0.72*level))
            let tile a c left right col =
                let points = [|skin a left;skin c left;skin c right;skin a right|]
                ProceduralMeshes.armorPanel b points normal (t*0.16) col seam
            tile 0.08 0.38 0.09 0.91 carbon
            tile 0.41 0.61 0.09 0.91 slate
            tile 0.64 0.90 0.09 0.91 cobalt
            let strip u = skin 0.7 u + normal*(t*0.18)
            beam b (strip 0.18) (strip 0.69) (t*0.088) (if glowTip then cyanDim else gunmetal)
        beam b (p 0.0 0.0) (p height tipSweep) (t * 0.36) silverTrim
        if glowTip then
            beam b (p height (tipSweep + tipChord * 0.12)) (p height (tipSweep + tipChord * 0.88)) (t * 0.28) cyan
            b.Box(p height (tipSweep + tipChord * 0.06), Vec3(t * 0.24, t * 0.24, t * 0.24), iceBlue)

    /// Versenkte Tarnfeld-/Kühllamellen-Bucht auf einer Seitenfläche (`normalX = ±1`).
    let internal louverBay (b: MeshBuilder) (center: Vec3) (normalX: float) (halfH: float) (halfL: float) (depth: float) (slats: int) (bright: bool) =
        let nx = Vec3.unitX * normalX
        let frame = [| center + Vec3(0.0, -halfH, -halfL); center + Vec3(0.0, -halfH, halfL)
                       center + Vec3(0.0, halfH, halfL); center + Vec3(0.0, halfH, -halfL) |]
        ProceduralMeshes.armorPanel b frame nx (depth * 0.34) gunmetal seam
        let glowCol = if bright then cyanCore else cyan
        let inset = [| center + Vec3(0.0, -halfH * 0.82, -halfL * 0.90) + nx * (depth * 0.38)
                       center + Vec3(0.0, -halfH * 0.82, halfL * 0.90) + nx * (depth * 0.38)
                       center + Vec3(0.0, halfH * 0.82, halfL * 0.90) + nx * (depth * 0.38)
                       center + Vec3(0.0, halfH * 0.82, -halfL * 0.90) + nx * (depth * 0.38) |]
        b.PolygonOutward(inset, center - nx, glowCol)
        // Ober- und Unterkanten in tiefem Kobalt für satten Kontrast.
        for sy in sides do
            b.Box(center + Vec3(0.0, sy * halfH * 0.92, 0.0) + nx * (depth * 0.50),
                  Vec3(max 0.05 (depth * 0.22), max 0.05 (halfH * 0.14), halfL * 0.96), cobaltTrim)
        let n = max 2 slats
        for i in 0 .. n - 1 do
            let frac = (float i + 0.5) / float n
            let dz = -halfL * 0.84 + frac * (halfL * 1.68)
            let p = center + Vec3(0.0, 0.0, dz) + nx * (depth * 0.58)
            b.Box(p, Vec3(max 0.06 (depth * 0.30), halfH * 0.86, max 0.05 (halfL * 0.42 / float n)), (if i % 3 = 0 then titanium else obsidian))
        b.Box(center + nx * (depth * 0.62), Vec3(max 0.04 (depth * 0.22), max 0.04 (halfH * 0.13), halfL * 0.92), silverTrim)

    /// Tief eingezogene 14-eckige Low-IR-Tarndüse mit gezackten Schubblättern & Cyan-Plasmakern.
    let internal stealthDrive (smooth: SmoothTracker) (b: MeshBuilder) (exit: Vec3) r =
        let ring dz w = ProceduralMeshes.ring(14, exit.X, exit.Y, exit.Z + dz * r, w * r, w * r)
        let back, collar, neck, lip = ring -1.85 1.06, ring -1.10 1.13, ring -0.52 1.05, ring 0.0 0.96
        let bore, mid, throat, core = ring 0.0 0.78, ring -0.30 0.62, ring -0.60 0.46, ring -0.57 0.27
        let petalA, petalB = ring -0.78 1.07, ring -0.02 0.98
        let finA, finB = ring -1.55 1.09, ring -0.45 1.02
        smooth.Add(b, fun () ->
            b.Loft([| back; collar; neck; lip |], true, false, gunmetal)
            b.Loft([| ring -1.18 1.14; ring -0.96 1.12 |], false, false, rubber)
            b.Loft([| ring -0.84 1.08; ring -0.70 1.07 |], false, false, cobaltTrim))
        for i in 0 .. 13 do
            let j = (i + 1) % 14
            b.PolygonOutward([| lip.[i]; lip.[j]; bore.[j]; bore.[i] |], exit - Vec3.unitZ, seam)
            // Innenflächen zeigen zur Düsenachse, die Lamellen nach außen.
            let outside = lip.[i] - Vec3.unitZ*r
            b.PolygonOutward([|bore.[i];bore.[j];mid.[j];mid.[i]|],outside,if i%2=0 then obsidian else cobalt)
            b.PolygonOutward([|mid.[i];mid.[j];throat.[j];throat.[i]|],outside,cyanDim)
            if i % 2 = 0 then
                let normal = Vec3.normalize (lip.[i] + lip.[j] - exit * 2.0)
                ProceduralMeshes.armorPanel b [| petalA.[i]; petalA.[j]; petalB.[j]; petalB.[i] |] normal
                                              (0.085 * r) (if i % 4 = 0 then silverTrim else gunmetal) seam
                let a, c = finA.[i], finB.[i]
                let rad = Vec3.normalize (Vec3(a.X - exit.X, a.Y - exit.Y, 0.0))
                beam b (a + rad * (0.07 * r)) (c + rad * (0.05 * r)) (0.05 * r) titanium
        b.PolygonOutward(throat, exit - Vec3.unitZ * r, cyan)
        b.PolygonOutward(core, exit - Vec3.unitZ * r, cyanCore)

    /// Kompakte Positionsleuchte im Stealth-Gehäuse mit Eisblau-/Cyan-Doppelstrip.
    let internal stealthLamp (b: MeshBuilder) (p: Vec3) size =
        let s = min 0.34 size
        b.Box(p, Vec3(s * 0.9, s * 0.55, s * 2.1), gunmetal)
        b.Box(p + Vec3.unitX * (s * 0.62 * float (sign p.X)), Vec3(s * 0.36, s * 0.44, s * 1.48), cyan)
        b.Box(p + Vec3(s * 0.50 * float (sign p.X), s * 0.42, 0.0), Vec3(s * 0.24, s * 0.16, s * 0.95), iceBlue)

    /// Mehrfach gerahmte Rauchglaskanzel mit Silber-/Titan-Spanten & Gummidichtung.
    let internal stealthCanopy (smooth: SmoothTracker) (b: MeshBuilder) (hood: Vec3[][]) frame =
        smooth.Add(b, fun () -> AetherTrafficMeshes.shell b hood canopy canopy canopy seam)
        for a, c in Array.pairwise hood do
            for i in [| 0; 1; 7 |] do beam b a.[i] c.[i] (frame * 0.72) silverTrim
            for i in [| 2; 6 |] do beam b a.[i] c.[i] (frame * 0.65) rubber
        for k in 1 .. hood.Length - 2 do
            let arch = hood.[k]
            for i in [| 7; 0; 1 |] do beam b arch.[i] arch.[(i + 1) % 8] (frame * 0.80) titanium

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
                      ring z3 (radius * 0.98); ring cowlEnd (radius * 0.78) |], true, true, slate)
            b.Loft([| ring (zFront + len * 0.24) (radius * 1.05); ring (zFront + len * 0.34) (radius * 1.05) |], false, false, silverTrim)
            b.Loft([| ring (zFront + len * 0.42) (radius * 1.03); ring (zFront + len * 0.54) (radius * 1.03) |], false, false, cobalt)
            b.Loft([| ring (zFront + len * 0.62) (radius * 1.04); ring (zFront + len * 0.70) (radius * 1.04) |], false, false, gunmetal))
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
                                          normal (radius*0.082) (if i%2=0 then obsidian else cobalt) seam
        b.Box(Vec3(x, y + radius * 0.99, zFront + len * 0.52), Vec3(radius * 0.30, radius * 0.17, len * 0.34), armor)
        b.Box(Vec3(x, y + radius * 1.15, zFront + len * 0.50), Vec3(radius * 0.12, radius * 0.07, len * 0.24), cobaltTrim)

    /// Feine nach vorn zeigende Sensor-/ECM-Sonde.
    let internal sensorMast (smooth: SmoothTracker) (b: MeshBuilder) (a: Vec3) (c: Vec3) r0 r1 =
        octBeam smooth b a c r0 r1 silverTrim

    let private finish (smooth: SmoothTracker) (b: MeshBuilder) (drives: (Vec3 * float)[]) (lamps: Vec3[]) lampSize =
        for p, r in drives do stealthDrive smooth b p r
        for p in lamps do stealthLamp b p lampSize
        smoothMesh smooth (b.Build())

    let wraithDrives = pair 1.35 0.05 8.00 |> Array.map (fun p -> p, 0.72)
    let wraithLights = pair 6.72 0.18 4.45

    /// Schwerer Tarnjäger »Wraith« (16 m) — breitschultriger Doppel-Triebwerks-Stealth-Jäger.
    let wraith () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        stealthHull b 0.0
            [| -8.00, 0.14, -0.22, 0.06
               -5.80, 0.95, -0.58, 0.46
               -2.60, 1.85, -0.82, 0.92
               1.40, 2.55, -0.92, 1.06
               5.20, 2.40, -0.84, 0.92
               7.28, 2.05, -0.68, 0.72 |]
            slate obsidian carbon seam
        cockpitGlow b 0.0 0.72 -3.35 0.85
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -5.60 0.56 0.24 0.78
               rib 0.0 -3.50 0.88 0.40 1.44
               rib 0.0 -1.20 0.96 0.48 1.56
               rib 0.0 1.10 0.76 0.62 1.24 |] 0.055
        stealthHull b 0.0
            [| 0.80, 0.76, 0.82, 1.22
               3.60, 0.82, 0.74, 1.10
               6.60, 0.46, 0.58, 0.86 |]
            armor cobalt obsidian seam
        stealthVentGrille b 0.0 1.18 3.60 0.42 1.35
        b.Box(Vec3(0.0, 0.86, 6.95), Vec3(0.14, 0.10, 0.20), amberPip)
        for s in sides do
            stealthHull b (s * 1.62)
                [| -2.40, 0.68, -0.44, 0.72
                   0.80, 0.92, -0.56, 0.92
                   4.90, 0.88, -0.52, 0.86
                   6.95, 0.66, -0.42, 0.68 |]
                armor slate gunmetal seam
            b.Box(Vec3(s * 1.62, 0.14, -2.46), Vec3(0.48, 0.42, 0.08), seam)
            for h in [-0.12;0.14;0.4] do
                b.Box(Vec3(s*1.62,h,-2.56),Vec3(0.39,0.046,0.035),if h=0.14 then cyanDim else gunmetal)
            for z in [0.25;0.73;1.21;1.69] do
                beam b (Vec3(s*1.42,0.977,z)) (Vec3(s*1.98,0.79,z+0.28)) 0.072 gunmetal
            // Einlass-Splitterblech.
            b.Box(Vec3(s * 1.22, 0.14, -2.44), Vec3(0.06, 0.42, 0.30), silverTrim)
            let wing =
                [| 1.80, -2.80, 5.40, -0.05, 0.34
                   3.80, -0.80, 4.90, -0.10, 0.24
                   6.20, 2.20, 5.60, 0.08, 0.14
                   6.85, 3.80, 5.85, 0.26, 0.09 |]
            curvedWing b s wing slate obsidian armor
            wingPlate b s wing 0 0.20 0.72 0.12 0.84 0.065 armor
            wingPlate b s wing 0 0.46 0.64 0.14 0.86 0.075 cobalt
            wingPlate b s wing 1 0.18 0.74 0.10 0.86 0.045 paleSlate
            // Flügelwurzel- & Spitzen-Lichtleisten.
            b.Box(Vec3(s * 2.55, 0.28, -0.20), Vec3(0.07, 0.05, 1.05), iceBlue)
            b.Box(Vec3(s * 5.95, 0.24, 3.65), Vec3(0.08, 0.05, 0.85), cyan)
            rcsQuad b (Vec3(s * 1.42, -0.12, -4.15)) s 0.95
            stealthFin b (Vec3(s * 1.85, 0.56, 2.20)) s 0.46 2.15 3.60 2.05 1.85 0.12 true
            b.Box(Vec3(s * 6.68, 0.20, 4.45), Vec3(0.18, 0.12, 0.58), gunmetal)
            // Unterflügel-Waffenpylone mit Cyan-Raketen-/Plasmaspitze.
            octBeam smooth b (Vec3(s * 3.15, -0.34, 0.20)) (Vec3(s * 3.15, -0.34, 3.40)) 0.14 0.09 gunmetal
            b.Box(Vec3(s * 3.15, -0.34, 0.12), Vec3(0.08, 0.08, 0.12), cyanCore)
        beam b (Vec3(0.0, -0.68, -5.0)) (Vec3(0.0, -0.78, 5.6)) 0.10 silverTrim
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
            slate obsidian carbon seam
        cockpitGlow b 0.0 0.60 -2.40 0.72
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -4.25 0.48 0.22 0.66
               rib 0.0 -2.40 0.76 0.36 1.24
               rib 0.0 -0.20 0.80 0.42 1.28
               rib 0.0 1.85 0.56 0.52 0.94 |] 0.045
        // Ventraler Schwarm-Tarnfeld-Emitter.
        stealthEmitterPod smooth b (Vec3(0.0, -0.66, 0.40)) (-Vec3.unitY) 0.42
        stealthVentGrille b 0.0 0.86 3.05 0.36 0.95
        for s in sides do
            stealthHull b (s * 1.18)
                [| -2.60, 0.42, 0.05, 0.64
                   0.40, 0.58, 0.02, 0.84
                   3.80, 0.48, 0.02, 0.66 |]
                armor cobalt gunmetal seam
            b.Box(Vec3(s * 1.18, 0.36, -2.64), Vec3(0.28, 0.18, 0.07), seam)
            b.Box(Vec3(s * 1.18, 0.36, -2.72), Vec3(0.24, 0.045, 0.03), cyanDim)
            stealthEmitterPod smooth b (Vec3(s*1.31,0.83,0.4)) Vec3.unitY 0.235
            let wing =
                [| 1.45, -3.10, 4.10, -0.02, 0.34
                   3.10, -1.70, 3.60, -0.06, 0.25
                   4.90, 0.10, 4.55, 0.02, 0.17
                   6.15, 2.00, 4.90, 0.22, 0.10
                   6.60, 3.20, 4.25, 0.42, 0.07 |]
            curvedWing b s wing slate obsidian armor
            wingPlate b s wing 0 0.22 0.74 0.14 0.86 0.055 armor
            wingPlate b s wing 0 0.44 0.64 0.12 0.88 0.068 cobalt
            wingPlate b s wing 1 0.18 0.72 0.10 0.88 0.045 paleSlate
            b.Box(Vec3(s * 2.25, 0.24, -0.15), Vec3(0.08, 0.05, 1.05), cyan)
            b.Box(Vec3(s * 5.60, 0.22, 2.40), Vec3(0.07, 0.045, 0.78), iceBlue)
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
            slate obsidian carbon seam
        for s in sides do
            sensorMast smooth b (Vec3(s * 0.16, -0.04, -5.60)) (Vec3(s * 0.08, -0.04, -7.00)) 0.05 0.018
            b.Box(Vec3(s * 0.09, -0.04, -6.96), Vec3(0.04, 0.04, 0.06), tealGlow)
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
                armor cobalt gunmetal seam
            b.Box(Vec3(s * 0.96, 0.05, 0.14), Vec3(0.28, 0.24, 0.06), seam)
            b.Box(Vec3(s * 0.96, 0.05, 0.07), Vec3(0.22, 0.044, 0.03), iceBlue)
            // Gestaffelte Empfangsfelder beiderseits der Kanzel.
            for i in 0..3 do
                let z = 0.72+float i*0.41
                beam b (Vec3(s*0.82,0.53,z)) (Vec3(s*1.28,0.45,z+0.2)) 0.06 (if i=1 then cobaltTrim else gunmetal)
            let wing =
                [| 1.05, 0.40, 5.40, -0.02, 0.22
                   2.65, 2.20, 4.90, -0.04, 0.14
                   4.20, 3.85, 5.55, 0.06, 0.08 |]
            curvedWing b s wing slate obsidian armor
            wingPlate b s wing 0 0.20 0.76 0.14 0.86 0.038 armor
            wingPlate b s wing 0 0.44 0.62 0.14 0.86 0.048 cobalt
            b.Box(Vec3(s * 3.45, 0.12, 3.90), Vec3(0.06, 0.04, 0.55), iceBlue)
            rcsQuad b (Vec3(s * 0.92, -0.06, -1.65)) s 0.62
            stealthFin b (Vec3(s * 0.78, 0.42, 2.75)) s 0.48 1.95 2.40 1.55 1.35 0.08 true
            b.Box(Vec3(s * 4.10, 0.06, 4.10), Vec3(0.12, 0.08, 0.42), gunmetal)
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
            b.Loft([| sphereRing -1.16 0.82; sphereRing -0.92 1.08 |], true, false, silverTrim)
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
                                          (if i%3=0 then cobaltTrim else carbon) seam
        for sx in sides do
            for sy in sides do
                b.Box(Vec3(sx * 0.50, sy * 0.50, -1.21), Vec3(0.16, 0.08, 0.08), titanium)
        // Dorsale Klingen-Antennen & ventraler Sensorknoten.
        b.Box(Vec3(0.0, 1.44, 0.20), Vec3(0.32, 0.16, 0.48), armor)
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
                octBeam smooth b (elbow + p 0.12 0.12 -0.04) (wrist + p 0.10 0.10 0.04) 0.05 0.05 cyan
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
            b.Box(Vec3(s * 1.92, 0.0, -0.18), Vec3(0.16, 0.14, 0.32), armor)
            b.Box(Vec3(s * 1.72, 0.14, -0.14), Vec3(0.06, 0.05, 0.18), iceBlue)
        finish smooth b nexusDrives nexusLights 0.14
