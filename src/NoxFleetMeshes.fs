namespace SpaceEngine

open System

/// Großkampfschiffe, Korvetten und Kaperträger des Korsaren-Kartells »Nox«.
/// Maße in Metern, Bug -Z, oben +Y.
[<RequireQualifiedAccess>]
module NoxFleetMeshes =
    open NoxLivery
    let private v x y z = Vec3(x, y, z)
    let private sides = [| -1.; 1. |]
    let private pair x y z = sides |> Array.map (fun s -> v (s * x) y z)
    let private engines x y z r = pair x y z |> Array.map (fun p -> p, r)
    let private rib = ProceduralMeshes.hullSection
    let private beam = ProceduralMeshes.beam
    let private shell = AetherTrafficMeshes.shell
    let private skull = NoxWingMeshes.noxSkull
    let private chamferHull = NoxWingMeshes.chamferHull
    let private chamferSection = NoxWingMeshes.chamferSection
    let private octBeam = NoxWingMeshes.octBeam
    let private sensorDome = NoxWingMeshes.sensorDome
    let private cockpitInterior = NoxWingMeshes.cockpitInterior
    let private rcsCluster = NoxWingMeshes.rcsCluster

    /// Versenktes achteckiges Notausstiegsluk mit Gunmetal-Rahmen, Stahlriegel & Amber-Leuchte.
    let private escapeHatch (b: MeshBuilder) (p: Vec3) (normal: Vec3) (across: Vec3) (up: Vec3) size =
        let n = Vec3.normalize normal
        let pt x y = p + across * (x * size) + up * (y * size)
        let ring s =
            [| pt (-0.42 * s) s; pt (0.42 * s) s; pt s (0.42 * s); pt s (-0.42 * s)
               pt (0.42 * s) (-s); pt (-0.42 * s) (-s); pt (-s) (-0.42 * s); pt (-s) (0.42 * s) |]
        ProceduralMeshes.armorPanel b (ring 1.0) n (size * 0.14) gunmetal seam
        ProceduralMeshes.armorPanel b (ring 0.72) n (size * 0.22) crimson seam
        beam b (pt -0.45 0.0 + n * (size * 0.28)) (pt 0.45 0.0 + n * (size * 0.28)) (size * 0.09) steel
        b.Box(pt 0.0 0.90 + n * (size * 0.20), Vec3(size * 0.16, size * 0.12, size * 0.12), amber)

    /// Kompaktes Nahbereichs-Verteidigungsgeschütz (CIWS) mit glatter Kuppel & Doppel-Mikroläufen.
    let private pointDefense (smooth: SmoothTracker) (b: MeshBuilder) x y z k =
        let k = k * ShipHardpoints.fleetTurretScale
        let mk h r = Array.init 10 (fun i -> let t = 2.0 * Math.PI * float i / 10.0 in v (x + cos t * r * k) (y + h * k) (z + sin t * r * k))
        smooth.Add(b, fun () ->
            b.Loft([| mk 0.0 1.45; mk 0.35 1.32 |], true, false, gunmetal)
            b.Loft([| mk 0.35 1.15; mk 1.05 0.92; mk 1.35 0.45 |], false, true, armor))
        for dx in [ -0.34; 0.34 ] do
            octBeam smooth b (v (x + dx * k) (y + 0.85 * k) (z - 0.55 * k)) (v (x + dx * k) (y + 0.85 * k) (z - 2.65 * k)) (0.14 * k) (0.095 * k) steel
        b.Box(v x (y + 1.25 * k) (z - 0.45 * k), v (0.28 * k) (0.20 * k) (0.24 * k), redEye)

    /// Paralleles Rohr- & Leitungsbündel mit Messing-Schellenringen.
    let private conduitBundle (smooth: SmoothTracker) (b: MeshBuilder) (a: Vec3) (c: Vec3) r =
        let d = c - a
        let len = Vec3.length d
        if len > 1e-4 then
            let axis = d * (1.0 / len)
            let refV = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
            let side = Vec3.normalize (Vec3.cross axis refV)
            octBeam smooth b (a - side * (r * 1.15)) (c - side * (r * 1.15)) r r rustSteel
            octBeam smooth b (a + side * (r * 1.15)) (c + side * (r * 1.15)) (r * 0.85) (r * 0.85) gunmetal
            let n = max 2 (int (len / (r * 14.0)))
            for i in 1 .. n - 1 do
                let p = Vec3.lerp a c (float i / float n)
                octBeam smooth b (p - axis * (r * 0.45)) (p + axis * (r * 0.45)) (r * 2.15) (r * 2.15) brass

    let private windows (b: MeshBuilder) (a: (Vec3 * Vec3)[][]) (c: (Vec3 * Vec3)[][]) face =
        let p0, p1 = fst a.[face].[0], fst a.[face].[1]
        let q0 = fst c.[face].[0]
        let span = q0.Z - p0.Z
        let height = min (abs (p0.Y - p1.Y)) (abs (q0.Y - (fst c.[face].[1]).Y))
        let count = int (span / 3.0)
        if count >= 4 && height > 1.8 then
            let side = if face = 2 then 1.0 else -1.0
            let at t dy =
                let pa = Vec3.lerp p0 q0 t
                let pb = Vec3.lerp p1 (fst c.[face].[1]) t
                (pa + pb) * 0.5 + v (0.085 * side) dy 0.0
            let rows = min 3 (1 + int ((height - 1.8) / 3.0))
            for row in 0 .. rows - 1 do
                let y = (float row - 0.5 * float (rows - 1)) * 2.55
                for j in 0 .. count - 1 do
                    if (j + row * 2) % 6 < 4 then
                        let l, r = (float j + 0.24) / float count, (float j + 0.76) / float count
                        let color = if (j * 5 + row) % 7 = 0 then amber elif (j + row) % 4 = 0 then steel else seam
                        b.PolygonOutward([| at l (y - 0.27); at r (y - 0.27); at r (y + 0.27); at l (y + 0.27) |],
                                         at l y - Vec3.unitX * side, color)

    /// Tief liegendes Kühl- und Abluftgitter mit Gummirahmen, Stahllamellen und Glutkern.
    let private grille (b: MeshBuilder) x y z w length =
        // Die waagerechte Kassette greift auch auf einem abfallenden Heck
        // in die Panzerung ein. Die Lamellen sitzen über dem Glutkern.
        let frame dz width h = rib x (z+dz) width (y - min 2.3 (w+0.38)) (y+h)
        shell b [| frame (-length-0.64) w -0.46; frame -length (w+0.44) 0.
                   frame length (w+0.44) 0.; frame (length+0.64) w -0.46 |] charcoal gunmetal armor seam
        b.Box(v x y z, v (w + 0.22) 0.14 (length + 0.22), rubber)
        b.Box(v x (y + 0.03) z, v w 0.14 length, seam)
        b.Box(v x (y + 0.16) z, v (w * 0.36) 0.05 (length * 0.88), emberWall)
        let n = max 3 (int (length * 1.15))
        for i in 0 .. n - 1 do
            let dz = length * ((2.0 * float i + 1.0) / float n - 1.0)
            b.Box(v x (y + 0.23) (z + dz), v (w * 0.90) 0.15 (0.48 * length / float n), steel)

    /// Gepanzerter Kiel mit glatten Schultern, Wartungsgasse, Querträgern und Kühlleitungen.
    let private keel (b: MeshBuilder) x y z w depth length =
        let p dx dy dz = v (x + dx * w) (y + dy * depth) (z + dz * length)
        let sec dz width low = z + dz * length, w * width, y + depth * low, y + depth * 0.68
        chamferHull b [| sec -0.50 0.30 -0.05; sec -0.32 0.92 -0.92; sec 0.20 1.0 -1.0
                         sec 0.40 0.86 -0.84; sec 0.50 0.40 -0.14 |] x charcoal armor gunmetal seam
        for s in sides do
            let edge dz offset low = z + dz * length, 0.22 * w, y - low * depth, y
            chamferHull b [| edge -0.33 0.48 0.62; edge -0.19 0.64 1.16; edge 0.24 0.64 1.16
                             edge 0.33 0.46 0.70 |] (x + s * 0.56 * w) charcoal armor armor ash
            beam b (p (s * 0.39) -1.04 -0.18) (p (s * 0.39) -1.04 0.22) (w * 0.035) crimson
            beam b (p (s * 0.22) -1.01 -0.26) (p (s * 0.22) -1.01 0.26) (w * 0.025) rustSteel
            beam b (p (s * 0.48) -0.62 -0.32) (p (s * 0.64) -1.16 -0.18) (w * 0.036) steel
        for i in -3 .. 3 do
            let dz = float i * 0.055
            beam b (p -0.30 -0.98 dz) (p 0.30 -0.98 dz) (min (w * 0.060) (length * 0.015)) steel

    /// Aufgesetzte, fein gefaste Panzerplatte auf einem gerundeten Spantsegment (flach oder gebogen).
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
        // Jedes Blech folgt dem Bogen der Schulter. Eine einzelne Sehne würde
        // besonders bei großen Spanten unter der Rumpfoberfläche verschwinden.
        for i in 0 .. nSeg - 1 do
            let l = max u0 (float i / float nSeg)
            let r = min u1 (float (i+1) / float nSeg)
            if l < r then
                let pa0, na0 = sample za l
                let pa1, na1 = sample za r
                let pc0, nc0 = sample zc l
                let pc1, nc1 = sample zc r
                let at t = Vec3.lerp pa0 pc0 t, Vec3.lerp pa1 pc1 t
                let q0, q3 = at t0
                let q1, q2 = at t1
                let outN = Vec3.normalize (na0 + na1 + nc0 + nc1)
                ProceduralMeshes.armorPanel b [| q0; q1; q2; q3 |] outN depth color edge

    /// Gerundete Korsarenpanzerung mit glatten Schultern, unterteilten Platten, Abnutzung & Karmesinbändern.
    let private body b band x (profile: (float * float * float * float)[]) =
        chamferHull b profile x charcoal seam seam seam
        let secs = profile |> Array.map (fun (z, w, lo, hi) -> chamferSection x z w lo hi)
        for i in 1 .. secs.Length - 1 do
            let a, c = secs.[i - 1], secs.[i]
            let span = (fst c.[0].[0]).Z - (fst a.[0].[0]).Z
            let d = min 0.44 (span * 0.034)
            let sub = if span > 26.0 then 3 elif span > 13.0 then 2 else 1
            for face in [ 0; 1; 7 ] do
                let depth = if face = 0 then d else d * 0.52
                if i = band then
                    zonePanel b a c face 0.02 0.14 0.04 0.96 depth ash seam
                    zonePanel b a c face 0.16 0.84 0.04 0.96 depth crimson seam
                    zonePanel b a c face 0.86 0.98 0.04 0.96 depth ash seam
                else
                    for j in 0 .. sub - 1 do
                        let t0 = (float j + 0.02) / float sub
                        let t1 = (float j + 0.98) / float sub
                        let wear = (i * 7 + face * 5 + j * 3) % 11
                        let col =
                            if face = 0 then (if wear < 3 then armor else charcoal)
                            elif wear = 0 then ash
                            elif wear < 5 then armor
                            else charcoal
                        zonePanel b a c face t0 t1 0.04 0.96 depth col seam
                        if face = 0 && wear = 2 && span > 9.0 then
                            zonePanel b a c face (t0 + (t1 - t0) * 0.18) (t0 + (t1 - t0) * 0.62) 0.24 0.68 (d * 1.25) rustSteel seam
            if span > 18.0 && i <> band then
                for face in [ 2; 6 ] do
                    let u = if face = 2 then 0.20 else 0.80
                    let pa = Vec3.lerp (fst a.[face].[0]) (fst a.[face].[1]) u + Vec3.unitX * ((if face = 2 then 1.0 else -1.0) * d * 1.15)
                    let pc = Vec3.lerp (fst c.[face].[0]) (fst c.[face].[1]) u + Vec3.unitX * ((if face = 2 then 1.0 else -1.0) * d * 1.15)
                    beam b (Vec3.lerp pa pc 0.08) (Vec3.lerp pa pc 0.92) (min 0.26 (d * 0.50)) gunmetal
            for face in [ 2; 6 ] do
                windows b a c face
                if span > 6.5 then
                    let u = if face = 2 then 0.78 else 0.06
                    zonePanel b a c face 0.06 0.94 u (u + 0.16) d (if i = band then crimson else armor) seam
            if span > 9.0 then
                zonePanel b a c 4 0.04 0.96 0.12 0.88 d charcoal seam

    let private barrel (smooth: SmoothTracker) (b: MeshBuilder) x y z length r glowTip =
        let tube t size = ProceduralMeshes.ring(12, x, y, z - length * t, r * size, r * size)
        smooth.Add(b, fun () ->
            b.Loft([| tube 0.0 1.28; tube 0.36 1.14; tube 0.44 0.72; tube 0.95 0.64 |], true, false, gunmetal)
            b.Loft([| tube 0.54 0.86; tube 0.64 0.86 |], false, false, brass)
            b.Loft([| tube 0.78 0.82; tube 0.96 0.92; tube 1.0 0.82 |], true, true, charcoal))
        // Feine Mündungsbremse-Rillen.
        b.PolygonOutward(tube 1.005 0.52, v x y z, if glowTip then hotCore else seam)

    /// Schwerer Zwillingsturm mit 12-eckiger Barbette, Nietring, Messing-Rücklauf & Entfernungsmesser.
    let private noxTurret (smooth: SmoothTracker) (b: MeshBuilder) x y z k =
        let k = k * ShipHardpoints.fleetTurretScale
        let p dx h dz = v (x + dx * k) (y + h * k) (z + dz * k)
        let level h r = Array.init 12 (fun i -> let t = 2.0 * Math.PI * float i / 12.0 in p (cos t * r) h (sin t * r))
        smooth.Add(b, fun () ->
            b.Loft([| level -0.6 3.78; level 0.62 3.45; level 1.05 2.75 |], true, true, gunmetal)
            b.Loft([| level 0.52 3.52; level 0.68 3.48 |], false, false, brass))
        chamferHull b [| z - 3.0 * k, 2.5 * k, y + 0.8 * k, y + 2.5 * k
                         z - 0.6 * k, 3.4 * k, y + 0.7 * k, y + 3.5 * k
                         z + 2.8 * k, 3.0 * k, y + 0.9 * k, y + 3.1 * k
                         z + 3.9 * k, 2.2 * k, y + 1.1 * k, y + 2.5 * k |] x armor charcoal ash seam
        let race = level 0.76 3.27
        for i in [0; 1; 5; 6; 7; 11] do
            b.Box(race.[i],v (0.17*k) (0.16*k) (0.17*k),steel)
        b.Box(p 0.0 1.9 3.85, v (1.55 * k) (0.78 * k) (0.95 * k), gunmetal)
        for ly in [ 1.65; 2.15 ] do b.Box(p 0.0 ly 4.8, v (1.25 * k) (0.10 * k) (0.12 * k), seam)
        for s in sides do
            let at dx dz = p (s * dx) (3.54 - (dz + 0.6) * 0.42 / 3.4) dz
            b.PolygonOutward([| at 0.32 -0.45; at 1.35 -0.45; at 0.92 2.2; at 0.32 1.2 |], p 0.0 1.8 0.0, crimson)
            // Optischer Entfernungsmesser-Ausleger.
            octBeam smooth b (p (s * 2.95) 2.25 0.15) (p (s * 3.85) 2.25 0.15) (0.38 * k) (0.32 * k) charcoal
            b.Box(p (s * 3.85) 2.25 -0.18, v (0.20 * k) (0.16 * k) (0.08 * k), amber)
            beam b (p (s * 3.35) 1.75 -0.6) (p (s * 3.08) 1.75 0.85) (0.11 * k) amber
            beam b (p (s*1.95) 3.45 -0.45) (p (s*1.95) 3.12 2.3) (0.14*k) steel
        for dx in [ -1.10; 1.10 ] do
            barrel smooth b (x + dx * k) (y + 1.72 * k) (z - 2.6 * k) (7.8 * k) (0.56 * k) false

    // Die zweite Lafette steht über dem vorderen Turm. Die Panzerbacken
    // führen bis zum Hauptdeck und tragen die außenliegenden Rücklaufrohre.
    let private raisedTurret smooth (b: MeshBuilder) y z k =
        let baseAt dz w h = rib 0. (z+dz*k) (w*k) (y-k) (y+h*k)
        shell b [| baseAt -5. 3.7 0.4; baseAt -3.2 4.5 2.4
                   baseAt 3.2 4.5 2.4; baseAt 5.2 4. 1. |] ash armor charcoal seam
        for s in sides do
            let p dx h dz = v (s*dx*k) (y+h*k) (z+dz*k)
            beam b (p 4.54 0.8 -3.) (p 4.54 0.8 3.) (0.18*k) brass
            for dz in [-2.7; 0.; 2.7] do
                beam b (p 4.63 0.1 dz) (p 4.63 1.48 dz) (0.27*k) crimson
        noxTurret smooth b 0. (y+2.4*k) z k

    /// Doppelstufige, nach vorn geneigte Korsaren-Kommandobrücke mit Balkonen, Kühlrippen, Radar & Doppelmast.
    let private bridge (smooth: SmoothTracker) (b: MeshBuilder) x y z k =
        let p dx h dz = v (x + dx * k) (y + h * k) (z + dz * k)
        let deck h w l dz =
            [| -0.66, -1.0; 0.66, -1.0; 1.0, -0.42; 0.82, 0.65; 0.46, 1.0; -0.46, 1.0; -0.82, 0.65; -1.0, -0.42 |]
            |> Array.map (fun (a, c) -> p (a * w) h (dz + c * l))
        b.Loft([| deck -0.8 5.8 7.6 0.9; deck 2.4 4.7 5.6 1.1 |], true, true, charcoal)
        b.Loft([| deck 2.0 4.9 5.8 1.0; deck 2.8 5.4 5.8 0.6 |], true, true, gunmetal)
        b.Loft([| deck 2.8 4.8 5.6 0.8; deck 4.1 7.0 5.1 0.0 |], true, true, armor)
        let sill, crown = deck 4.1 6.2 4.6 0.0, deck 5.45 6.75 4.95 0.0
        smooth.Add(b, fun () -> b.Loft([| sill; crown |], false, false, canopy))
        b.Loft([| deck 4.55 6.46 4.76 0.0; deck 4.92 6.58 4.82 0.0 |], false, false, amber)
        for i in 0 .. sill.Length - 1 do
            let j = (i + 1) % sill.Length
            for t in [ 0.0; 0.5 ] do
                beam b (Vec3.lerp sill.[i] sill.[j] t) (Vec3.lerp crown.[i] crown.[j] t) (0.12 * k) steel
        b.Loft([| deck 5.45 7.6 5.7 -0.22; deck 6.12 5.9 4.5 0.0 |], true, true, armor)
        b.Loft([| deck 6.12 3.4 3.2 0.6; deck 7.15 2.2 2.3 0.9 |], true, true, crimson)
        // Radar-Querträger & Sensorkuppel.
        octBeam smooth b (p -3.8 8.3 1.8) (p 3.8 8.3 1.8) (0.16 * k) (0.16 * k) steel
        b.Box(p 0. 8.3 1.8,v (1.12*k) (0.35*k) (0.38*k),gunmetal)
        sensorDome smooth b (p 0.0 7.15 1.1) Vec3.unitY (0.85 * k)
        for s in sides do
            // Brückennock-Balkon mit Geländerstützen & Seiten-Kühlrippen.
            b.Box(p (s * 6.9) 3.9 0.2, v (1.25 * k) (0.22 * k) (1.85 * k), gunmetal)
            beam b (p (s * 8.0) 4.55 -1.45) (p (s * 8.0) 4.55 1.85) (0.08 * k) ash
            for dz in [ -1.3; 0.2; 1.7 ] do
                beam b (p (s * 8.0) 3.9 dz) (p (s * 8.0) 4.55 dz) (0.07 * k) steel
            b.Box(p (s * 4.8) 3.6 3.0, v (0.9 * k) (1.2 * k) (1.8 * k), rubber)
            for h in [2.85; 3.4; 3.95; 4.5] do
                b.Box(p (s*5.71) h 3.18,v (0.15*k) (0.12*k) (1.32*k),steel)
            // Frontal sichtbare Ortungsfelder unter der Fensterreihe.
            b.Box(p (s*2.35) 1.26 -5.48,v (1.03*k) (0.58*k) (0.61*k),gunmetal)
            for dx in [1.73; 2.35; 2.97] do
                b.Box(p (s*dx) 1.36 -6.1,v (0.16*k) (0.29*k) (0.09*k),seam)
            octBeam smooth b (p (s * 1.8) 6.6 1.2) (p (s * 2.5) 10.4 2.2) (0.34 * k) (0.18 * k) gunmetal
            octBeam smooth b (p (s * 2.5) 10.4 2.2) (p (s * 2.5) 12.2 2.2) (0.12 * k) (0.06 * k) ash
            beam b (p (s * 1.6) 9.8 2.0) (p (s * 3.4) 9.8 2.0) (0.08 * k) steel
            b.Box(p (s * 2.5) 12.3 2.2, v (0.26 * k) (0.26 * k) (0.26 * k), redEye)

    /// Schwer gepanzerte 8-kantige Enterkralle mit 6 Stahlzähnen, Doppel-Hydraulik, Gummibalg & Plasmakern.
    let private claw (smooth: SmoothTracker) (b: MeshBuilder) side x0 y0 z0 x1 y1 z1 k =
        let p dx dy dz = v (side * dx) dy dz
        let shoulder = p x0 y0 z0
        let elbow = p (x0 + 2.4 * k) (y0 - 0.5 * k) (z0 * 0.48 + z1 * 0.52)
        let wrist = p (x1 + 1.1 * k) (y1 - 0.2 * k) (z0 * 0.14 + z1 * 0.86)
        let tip = p x1 y1 z1
        octBeam smooth b shoulder elbow (1.30 * k) (1.12 * k) armor
        octBeam smooth b elbow wrist (1.08 * k) (0.82 * k) charcoal
        octBeam smooth b wrist tip (0.68 * k) (0.50 * k) gunmetal
        // Abgeschrägte äußere Panzer-Wangenplatten.
        let cheekOff = v (side * 1.18 * k) 0.0 0.0
        beam b (Vec3.lerp shoulder elbow 0.18 + cheekOff) (Vec3.lerp shoulder elbow 0.86 + cheekOff) (0.28 * k) ash
        beam b (Vec3.lerp elbow wrist 0.15 + v (side * 0.96 * k) 0.0 0.0) (Vec3.lerp elbow wrist 0.85 + v (side * 0.72 * k) 0.0 0.0) (0.22 * k) armor
        // Doppelte glatte Hydraulikzylinder (Gunmetal + Messingkolben).
        let cyl (a: Vec3) (c: Vec3) r col =
            let mid = Vec3.lerp a c 0.55
            octBeam smooth b a mid r r gunmetal
            octBeam smooth b mid c (r * 0.62) (r * 0.62) col
        cyl (shoulder + v (side * 0.72 * k) (1.02 * k) 0.0) (elbow + v (side * 0.85 * k) (0.86 * k) 0.0) (0.29 * k) brass
        cyl (elbow + v (side * 0.62 * k) (-0.90 * k) 0.0) (wrist + v (side * 0.56 * k) (-0.68 * k) 0.0) (0.25 * k) steel
        // Gelenkmanschetten & roter Knöchelschutz als glatte Trommeln.
        octBeam smooth b (shoulder - v 0.0 (1.25 * k) 0.0) (shoulder + v 0.0 (1.25 * k) 0.0) (1.42 * k) (1.42 * k) rubber
        octBeam smooth b (elbow - v 0.0 (1.25 * k) 0.0) (elbow + v 0.0 (1.25 * k) 0.0) (1.48 * k) (1.48 * k) crimson
        octBeam smooth b (wrist - v 0.0 (0.90 * k) 0.0) (wrist + v 0.0 (0.90 * k) 0.0) (0.98 * k) (0.98 * k) ash
        for joint,h,r in [shoulder,1.25,1.02; elbow,1.25,1.14; wrist,0.9,0.76] do
            let cap y radius =
                ProceduralMeshes.ring(10,0.,0.,0.,radius*k,radius*k)
                |> Array.map (fun q -> joint + v q.X (y*k) q.Y)
            b.Loft([|cap h r; cap (h+0.23) (r*0.78)|],false,true,gunmetal)
            b.PolygonOutward(cap (h+0.25) (r*0.54),joint,seam)
            b.PolygonOutward(cap (h+0.27) (r*0.33),joint,brass)
        // Innere Seiltrommel bei großen Krallen (Mantis).
        if k > 1.8 then
            octBeam smooth b (shoulder + v (-side * 0.9 * k) (-0.3 * k) (-1.1 * k)) (shoulder + v (-side * 0.9 * k) (-0.3 * k) (0.8 * k)) (0.72 * k) (0.72 * k) brass
        // Die schräg nach hinten greifenden Zähne sitzen auf der Innenseite
        // des Unterarms. Die kürzere Zange der Bremse hat einen engeren Abstand.
        let inward = Vec3.normalize (Vec3.cross Vec3.unitY (wrist-elbow)) * side
        let at t d = Vec3.lerp elbow wrist t + inward*(d*k)
        beam b (at 0.1 0.94) (at 0.9 0.82) (0.29*k) gunmetal
        for i in 0..5 do
            let t = 0.14 + float i*0.14
            let tooth = [|at (t-0.058) 0.87; at (t-0.075) 1.92; at (t-0.046) 1.9; at (t+0.058) 0.87|]
            b.Slab(tooth,[|0.25*k;0.065*k;0.07*k;0.25*k|],Vec3.unitY,steel)
        // Hitzeabschirmung, Fokussierring und glühende Öffnung des Brenners.
        let nozzle dz w = ProceduralMeshes.ring(10,tip.X,tip.Y,tip.Z+dz*k,w*k,w*k)
        b.Loft([|nozzle 0.62 0.61;nozzle -0.25 0.71;nozzle -0.54 0.55|],true,true,gunmetal)
        b.Loft([|nozzle -0.54 0.54;nozzle -0.63 0.48|],false,true,brass)
        b.PolygonOutward(nozzle -0.64 0.39,tip,ember)
        b.PolygonOutward(nozzle -0.65 0.24,tip,hotCore)

    /// Hängender Raketenwerfer mit glattem 12-Kant-Rumpf, Messingbeschlägen, Kriegskopf & Kreuzleitwerk.
    let private wingMissile (smooth: SmoothTracker) (b: MeshBuilder) x y z scale =
        let ring dz r = ProceduralMeshes.ring(12, x, y, z + dz * scale, r * scale, r * scale)
        b.Box(v x (y + 0.58 * scale) z, v (0.20 * scale) (0.56 * scale) (1.55 * scale), gunmetal)
        for dz in [ -0.95; 0.95 ] do
            b.Box(v x (y + 0.28 * scale) (z + dz * scale), v (0.36 * scale) (0.14 * scale) (0.24 * scale), brass)
        smooth.Add(b, fun () ->
            b.Loft([| ring -3.2 0.08; ring -2.3 0.36; ring 2.2 0.36; ring 2.7 0.26 |], true, true, bone)
            b.Loft([| ring -2.32 0.38; ring -1.52 0.38 |], false, false, crimson)
            b.Loft([| ring 2.22 0.37; ring 2.66 0.28 |], false, false, rubber))
        for s in sides do
            let tail dx dz = v (x + dx * scale) y (z + dz * scale)
            b.Slab([| tail (s * 0.24) 1.2; tail (s * 0.80) 2.2; tail (s * 0.80) 2.7; tail (s * 0.24) 2.4 |],
                   [| 0.08 * scale; 0.04 * scale; 0.04 * scale; 0.08 * scale |], Vec3.unitY, crimson)
            b.Slab([| v x (y + s * 0.24 * scale) (z + 1.3 * scale)
                      v x (y + s * 0.72 * scale) (z + 2.2 * scale)
                      v x (y + s * 0.72 * scale) (z + 2.7 * scale)
                      v x (y + s * 0.24 * scale) (z + 2.4 * scale) |],
                   [| 0.07 * scale; 0.04 * scale; 0.04 * scale; 0.07 * scale |], Vec3.unitX, ash)

    let private framedVisor (smooth: SmoothTracker) (b: MeshBuilder) ribs frame =
        smooth.Add(b, fun () -> shell b ribs canopy canopy armor seam)
        for a, c in Array.pairwise ribs do
            for i in [| 0; 1; 2; 7 |] do beam b a.[i] c.[i] (frame * 0.82) gunmetal
        for k in 1 .. ribs.Length - 2 do
            let r = ribs.[k]
            for i in [| 7; 0; 1 |] do beam b r.[i] r.[(i + 1) % 8] (frame * 0.88) steel

    let private finish (smooth: SmoothTracker) (b: MeshBuilder) (drives: (Vec3 * float)[]) (lights: Vec3[]) lampSize =
        for p, r in drives do NoxWingMeshes.noxDrive smooth b p r
        for p in lights do NoxWingMeshes.noxLamp b p lampSize
        NoxWingMeshes.smoothMesh smooth (b.Build())

    /// Kaper-Kanonenboot »Skarabäus« (34 m) — schwer gepanzertes Kanonenboot mit 9-fach Raketenwerfer.
    let skarabaeusDrives = Array.concat [ engines 4.2 0.2 16.5 1.85; [| v 0.0 0.0 16.5, 2.2 |] ]
    let skarabaeusLights = pair 9.6 0.0 9.5
    let skarabaeus () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        body b 2 0.0 [| -13.0, 2.2, -1.6, 0.4; -9.6, 5.4, -3.2, 2.4; -4.0, 7.6, -4.0, 3.8
                        4.5, 8.2, -4.2, 4.0; 11.2, 6.8, -3.5, 3.2; 14.5, 5.0, -2.6, 2.4 |]
        keel b 0.0 -3.8 1.5 3.6 1.8 22.0
        cockpitInterior b 0.0 2.55 -7.5 1.95
        let visor = rib 0.0
        framedVisor smooth b [| visor -10.8 2.4 1.6 2.5; visor -7.2 4.2 2.4 4.1; visor -3.6 3.6 3.0 4.2 |] 0.16
        escapeHatch b (v 0.0 4.02 -1.2) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 0.92
        for s in sides do
            barrel smooth b (s * 3.6) -1.5 -10.5 7.0 0.62 false
            b.Box(v (s * 3.6) -1.5 -9.5, v 1.0 1.0 1.5, armor)
            b.Box(v (s * 9.3) 0.0 9.5, v 0.9 0.45 0.9, charcoal)
            grille b (s * 4.0) 3.9 10.6 1.3 2.4
            rcsCluster b (v (s * 7.8) 0.2 -3.2) s 1.9
        body b 0 8.2 [| -4.0, 2.2, -2.3, 2.1; 10.5, 2.2, -2.3, 2.1 |]
        b.Box(v 8.3 0.0 -4.15, v 1.95 1.90 0.16, rubber)
        for row in [ -1.05; 0.0; 1.05 ] do
            for col in [ -1.10; 0.0; 1.10 ] do
                let cell z r = ProceduralMeshes.ring(10, 8.3+col, row, z, r, r)
                b.Loft([|cell -4.28 0.50;cell -4.53 0.48|],false,true,steel)
                b.PolygonOutward(cell -4.54 0.41,v 8.3 row -4.,seam)
                smooth.Add(b, fun () -> b.Loft([|cell -4.5 0.32;cell -4.9 0.12|],false,true,crimson))
        for z in [-2.; 1.4; 4.8; 8.2] do
            b.Box(v 8.45 2.45 z,v 1.45 0.28 1.48,armor)
            b.Box(v 10.48 0. z,v 0.26 0.89 1.5,gunmetal)
            for h in [-0.46;0.;0.46] do
                b.Box(v 10.75 h z,v 0.06 0.13 1.14,seam)
            b.Box(v 8.45 2.74 (z-1.08),v 1.24 0.06 0.15,crimson)
        conduitBundle smooth b (v 6.4 2.1 -2.8) (v 6.4 2.1 9.5) 0.20
        body b 1 -8.2 [| -3.5, 1.9, -2.0, 1.8; 10.5, 2.0, -2.1, 1.9 |]
        barrel smooth b -8.2 -0.2 -3.5 5.2 0.42 true
        b.Box(v -8.2 1.95 2.0, v 1.2 0.35 3.6, armor)
        sensorDome smooth b (v -8.2 2.25 4.2) Vec3.unitY 0.58
        noxTurret smooth b 0.0 3.9 2.5 0.85
        skull b (v 0. 3.71 9.) (Vec3.unitX*2.2) (v 0. 0.263 -2.2) Vec3.unitY
        finish smooth b skarabaeusDrives skarabaeusLights 0.35

    /// Enterkorvette »Bremse« (42 m) — Sturm- & Enterkorvette mit 6-Zahn-Haltezangen & Plasmabrenner.
    let bremseDrives = Array.concat [ engines 3.8 0.3 19.5 2.05; engines 8.2 0.1 17.5 1.35 ]
    let bremseLights = pair 10.6 0.0 8.5
    let bremse () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        body b 2 0.0 [| -14.8, 3.2, -2.2, 1.2; -10.5, 6.2, -3.6, 2.8; -3.0, 8.0, -4.4, 4.0
                        6.5, 8.4, -4.5, 4.2; 13.5, 7.2, -3.8, 3.4; 17.2, 5.4, -3.0, 2.6 |]
        keel b 0.0 -4.2 1.5 3.8 2.0 26.0
        cockpitInterior b 0.0 2.05 -9.5 1.85
        let visor = rib 0.0
        framedVisor smooth b [| visor -13.6 2.2 0.4 1.6; visor -9.2 4.0 2.0 3.6; visor -5.0 3.5 2.8 4.0 |] 0.18
        b.Box(v 0.0 -1.2 -15.0, v 2.3 1.15 0.85, armor)
        b.Box(v 0.0 -1.2 -15.88, v 1.45 0.55 0.22, amber)
        b.Box(v 0.0 -1.2 -16.05, v 0.90 0.28 0.12, hotCore)
        for sx in [ -1.8; -0.6; 0.6; 1.8 ] do
            beam b (v sx -2.2 -15.4) (v sx -0.2 -15.4) 0.13 steel
        escapeHatch b (v 0.0 4.22 -1.6) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 1.05
        for s in sides do
            claw smooth b s 5.0 -1.4 -13.8 2.8 -1.8 -21.82 1.05
            body b 1 (s * 8.2) [| -2.0, 2.2, -2.2, 2.2; 14.5, 2.3, -2.3, 2.3 |]
            barrel smooth b (s * 8.2) -0.4 -2.0 5.5 0.44 false
            conduitBundle smooth b (v (s * 6.2) 2.25 -0.8) (v (s * 6.2) 2.25 13.5) 0.20
            b.Box(v (s * 8.2) 2.25 4.2, v 1.1 0.35 2.8, ash)
            for z in [2.4; 4.2; 6.] do
                b.Box(v (s*8.2) 2.6 z,v 1.19 0.15 0.32,rubber)
                b.Box(v (s*8.2) 2.78 z,v 0.84 0.06 0.11,brass)
            grille b (s * 4.5) 4.25 12.8 1.5 2.6
            rcsCluster b (v (s * 8.2) 0.2 -5.8) s 2.0
            b.Box(v (s * 10.3) 0.0 8.5, v 0.7 0.45 1.0, charcoal)
        noxTurret smooth b 0.0 4.1 2.2 0.95
        skull b (v 0. 4.03 10.2) (Vec3.unitX*2.5) (v 0. 0.286 -2.5) Vec3.unitY
        finish smooth b bremseDrives bremseLights 0.36

    /// Kaperzerstörer »Heuschrecke« (126 m) — schneller Raubzerstörer mit Raketenbatterien, CIWS & Enterbrücken.
    let heuschreckeDrives = Array.concat [ engines 5.2 -0.8 62.0 4.6; engines 19.5 0.5 55.0 5.4 ]
    let heuschreckeLights = pair 26.2 0.5 41.0
    let heuschrecke () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        body b 2 0.0 [| -64.0, 4.2, -3.5, 1.5; -52.0, 8.8, -6.2, 4.5; -32.0, 11.4, -7.8, 6.4
                        -6.0, 13.4, -8.8, 7.6; 26.0, 13.6, -8.8, 7.6; 46.0, 11.8, -7.4, 6.4
                        56.0, 9.8, -6.2, 5.2 |]
        keel b 0.0 -8.2 -2.0 5.8 4.4 98.0
        b.Box(v 0.0 -1.2 -64.0, v 2.6 1.4 0.3, rubber)
        b.Box(v 0.0 -1.2 -64.25, v 1.4 0.35 0.1, amber)
        sensorDome smooth b (v 0.0 -4.8 -54.0) (-Vec3.unitY) 1.35
        escapeHatch b (v 0.0 7.65 4.0) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 1.65
        for s in sides do
            let p x y z = v (s * x) y z
            skull b (p 9.88 -0.5 -44.) (v -0.416 0. (-s*3.2)) (Vec3.unitY*2.8) (Vec3.unitX*s)
            // Gepanzerte Enterbrücke mit geripptem Gummibalg & Hydraulik.
            b.Box(p 11.8 -0.6 -22.0, v 1.9 3.3 8.8, armor)
            b.Box(p 13.7 -0.6 -22.0, v 0.28 2.35 7.1, rubber)
            b.Box(p 13.82 -0.6 -22.0, v 0.20 2.0 6.5, crimson)
            for t in sides do
                let z = -22.+t*3.1
                b.Box(p 14.06 -0.6 z,v 0.21 1.78 2.92,gunmetal)
                b.Box(p 14.29 -0.42 z,v 0.09 0.54 2.37,seam)
                b.Box(p 14.39 -0.42 z,v 0.05 0.23 1.95,amber)
                for h in [-2.84;1.64] do
                    beam b (p 14.08 h (-22.+t*0.4)) (p 14.08 h (-22.+t*7.9)) 0.24 steel
                    b.Box(p 14.1 h (-22.+t*5.2),v 0.49 0.43 1.13,darkRed)
            for dz in [-7.3;0.;7.3] do
                b.Box(p 14.2 -0.6 (-22.+dz),v 0.39 2.92 0.31,armor)
                for h in [-2.8;1.6] do b.Box(p 14.57 h (-22.+dz),v 0.12 0.29 0.35,brass)
            body b 1 (s * 14.5) [| 2.0, 2.7, -4.5, 4.3; 22.0, 2.9, -4.5, 4.3 |]
            for z in [ 6.0; 12.0; 18.0 ] do
                b.Box(p 17.3 0.4 z, v 0.45 2.3 1.9, crimson)
                for y in [ -1.0; 1.0 ] do
                    octBeam smooth b (p 17.45 y z) (p 17.92 y z) 0.44 0.36 gunmetal
                    b.Box(p 17.95 y z, v 0.08 0.26 0.26, bone)
            conduitBundle smooth b (p 13.6 4.6 1.5) (p 13.6 4.6 24.0) 0.36
            pointDefense smooth b (s * 11.2) 7.2 8.0 1.05
            body b 2 (s * 19.5) [| 16.0, 4.2, -5.2, 5.5; 26.0, 6.0, -6.5, 6.8
                                   48.0, 6.0, -6.5, 6.8; 53.0, 5.2, -5.8, 5.8 |]
            grille b (s * 19.5) 7.26 36.0 3.2 7.5
            grille b (s * 6.5) 7.75 40.0 2.6 6.2
            b.Slab([| p 24.0 0.5 28.0; p 26.2 0.5 39.0; p 26.2 0.5 47.0; p 24.0 0.5 48.0 |],
                   [| 1.0; 0.4; 0.4; 1.0 |], Vec3.unitY, armor)
            b.Slab([| p 19.0 6.2 32.0; p 23.0 13.8 44.0; p 23.0 13.8 50.0; p 19.0 6.2 49.0 |],
                   [| 0.8; 0.35; 0.35; 0.8 |], Vec3.unitX, charcoal)
            beam b (p 19.0 6.2 32.0) (p 23.0 13.8 44.0) 0.38 steel
        noxTurret smooth b 0.0 6.6 -38.0 1.65
        raisedTurret smooth b 7.7 -14.0 1.85
        bridge smooth b 0.0 7.6 24.0 1.60
        finish smooth b heuschreckeDrives heuschreckeLights 0.36

    // Offene Schnellstart-Bucht für leichte Jäger (Backbord x < 0).
    // Lichte Breite 14.4 m (> Wespe + 2 m), lichte Höhe 8.4 m (> Wespe + 2 m), Tiefe 15 m (> Wespe + 2 m).
    let private launchBay (smooth: SmoothTracker) (b: MeshBuilder) number z =
        let p x y dz = v x y (z + dz)
        b.Box(p -13.5 0.0 0.0, v 0.6 5.2 10.0, seam)
        b.Box(p -21.5 -4.7 0.0, v 8.0 0.5 8.5, armor)
        b.Box(p -21.5 4.7 0.0, v 8.0 0.5 8.5, charcoal)
        // Geteiltes Schott am Ende der Bucht. Der helle Spalt und die Pfeile
        // auf dem Boden bleiben beim Blick entlang der Startbahn sichtbar.
        for t in sides do
            b.Box(p -14.13 0.0 (t * 3.48), v 0.12 3.96 3.39, armor)
            b.Box(p -14.28 0.0 (t * 0.38), v 0.06 3.58 0.11, brass)
            for dx in [-19.; -23.; -27.] do
                beam b (p (dx + 1.) -4.1 (t * 2.5)) (p dx -4.1 (t * 0.55)) 0.105 ash
            // Schräg abgesetzte Dachpanzerung mit Führungsschienen.
            let roof x dz = p x 5.18 (t * dz)
            ProceduralMeshes.armorPanel b
                [| roof -14. 0.23; roof -28.8 0.23; roof -28.8 3.9
                   roof -26. 6.6; roof -14. 6.6 |] Vec3.unitY 0.41 armor seam
            beam b (p -15. 5.47 (t*7.58)) (p -28.4 5.47 (t*7.58)) 0.34 steel
            b.Box(p -27.8 5.35 (t*7.58),v 1.45 0.5 0.69,crimson)
            for dx in [-16.5; -21.; -25.] do
                b.Box(p dx 5.26 (t*7.58),v 0.4 0.62 0.75,gunmetal)
        // Eine bis vier Kerben kennzeichnen die Startplätze vom Bug zum Heck.
        for i in 1..number do
            let dz = (float i - float (number+1)*0.5)*1.75
            let stripe x d = p x 5.62 (dz + d)
            b.PolygonOutward([|stripe -24. -0.75; stripe -24. 0.12; stripe -18. 0.75; stripe -18. -0.12|],
                             p -21. 5. dz,bone)
        for t in sides do
            // Jedes Fachwerk läuft vom Kiel zur Unterkante seiner Buchtwand.
            let support x y = p x y (t * 7.8)
            let a,c = support -4.5 -9., support -29. -4.85
            octBeam smooth b a c 0.58 0.42 gunmetal
            for dx in [-17.; -22.; -26.] do
                let foot = Vec3.lerp a c ((dx-a.X)/(c.X-a.X))
                beam b foot (support dx -4.9) 0.28 brass
                beam b foot (support (dx-3.) -4.9) 0.19 steel
            b.Box(p -21.5 0.0 (t * 7.8), v 8.0 4.5 0.6, armor)
            b.Box(p -29.4 0.0 (t * 7.8), v 0.32 4.2 0.38, crimson)
            b.Box(p -21.5 -4.16 (t * 3.4), v 7.2 0.08 0.22, bone)
            b.Box(p -29.15 0.0 (t * 7.12), v 0.16 4.1 0.14, rubber)
            for dx in [ -17.0; -21.5; -26.0 ] do
                b.Box(p dx 0.0 (t * 7.14), v 0.26 4.0 0.14, steel)
                b.Box(p dx 4.14 (t * 2.8), v 0.9 0.10 0.28, hotCore)
            beam b (p -29.2 4.7 (t * 6.0)) (p -32.2 6.6 (t * 5.8)) 0.22 steel
            beam b (p -29.2 -4.7 (t * 6.0)) (p -32.2 -6.6 (t * 5.8)) 0.22 brass
            b.Box(p -29.8 0.0 (t*7.78),v 0.22 3.9 0.53,gunmetal)
            for y in [-3.1; 0.; 3.1] do
                b.Box(p -30.04 y (t*7.78),v 0.10 0.49 0.27,ember)
            beam b (p -33.9 7.63 (t*6.05)) (p -29.3 4.97 (t*6.60)) 0.25 crimson
            beam b (p -33.9 -7.63 (t*6.05)) (p -29.3 -4.97 (t*6.60)) 0.25 crimson
        b.Box(p -29.3 4.1 0.0, v 0.26 0.26 6.8, amber)
        b.Box(p -21.5 -4.15 0.0, v 7.2 0.08 0.38, amber)
        b.Slab([| p -29.2 4.7 -6.8; p -34.0 7.6 -6.2; p -34.0 7.6 6.2; p -29.2 4.7 6.8 |],
               [| 0.38; 0.24; 0.24; 0.38 |], Vec3.unitY, armor)
        b.Slab([| p -29.2 -4.7 -6.8; p -34.0 -7.6 -6.2; p -34.0 -7.6 6.2; p -29.2 -4.7 6.8 |],
               [| 0.38; 0.24; 0.24; 0.38 |], Vec3.unitY, charcoal)

    // Zwei 1:1 Reservejäger auf dem oberen Reparaturdeck (Wespe & Moskito).
    // Deckkanten & Zurrbeschläge bleiben strikt <= y 7.95, damit y > 7.96 nur die Jäger enthält.
    let private reserveDeck (b: MeshBuilder) =
        let place (fighter: MeshData) x z =
            let data = fighter.Vertices
            let mutable belly = 0.
            for i in 1 .. 10 .. data.length-1 do belly <- min belly (float data.[i])
            let origin = v x (7.97 - belly) z
            let vec i = v (float data.[i]) (float data.[i + 1]) (float data.[i + 2])
            for j in 0 .. fighter.Indices.length - 1 do
                let i = int fighter.Indices.[j] * 10
                b.Vertex(origin + vec i, vec (i + 3),
                         { R = float data.[i + 6]; G = float data.[i + 7]; B = float data.[i + 8]; Emissive = float data.[i + 9] })
        b.Box(v -3.0 7.75 -24.0, v 5.2 0.20 6.5, seam)
        for s in sides do
            b.Box(v (-3.0 + s * 5.05) 7.86 -24.0, v 0.14 0.08 6.2, brass)
        place (NoxWingMeshes.wespe ()) -3.0 -24.0
        b.Box(v 2.0 7.75 18.0, v 4.0 0.20 5.0, seam)
        for s in sides do
            b.Box(v (2.0 + s * 3.85) 7.86 18.0, v 0.14 0.08 4.7, brass)
        place (NoxWingMeshes.moskito ()) 2.0 18.0

    // Seitenträger der Kommandoinsel. Der vordere Ausleger nimmt Geschütz
    // und Nahabwehr auf, der hintere läuft in die Triebwerksgondel aus.
    let private islandSupport (b: MeshBuilder) =
        let section = rib 19.5
        shell b [| section -43. 2.6 2.8 5.4; section -37. 5.5 0.6 7.4
                   section -20. 6.6 -1.5 7.4; section 3. 6.6 -1.5 7.4
                   section 16. 6.6 -1.5 6.7; section 52. 6.6 -1.5 6.7
                   section 62. 5.8 0.6 7.4; section 68. 4.2 2.8 7.4
                   section 72. 2.5 3.8 5.1 |] charcoal gunmetal seam armor
        for z in [ -36.; -24.; -12.; 0.; 12.; 24.; 36.; 48.; 60. ] do
            let outer = if z < -30. || z > 55. then 24.7 else 25.9
            beam b (v 11.6 -3.7 z) (v outer 2.7 z) 0.79 gunmetal
            beam b (v 11.6 5.2 z) (v outer 4.8 z) 0.71 armor
            b.Box(v outer 3.4 z,v 0.65 1.91 0.76,crimson)
            b.Box(v (outer+0.66) 3.5 z,v 0.09 0.56 0.32,amber)
        for z in [-24.; 1.; 56.] do grille b 19.5 7.42 z 3.5 3.8
        for z in [-31.; -19.; -7.; 5.; 17.; 29.; 41.; 53.] do
            beam b (v 14.2 6.72 z) (v 14.2 6.72 (z+10.)) 0.38 brass
            b.Box(v 14.2 6.52 z,v 0.82 0.91 0.85,steel)
        // Abweiser mit Backbord-Positionslicht hinter der letzten Bucht.
        beam b (v -12. -2. 58.) (v -33.5 0.5 52.) 0.78 gunmetal
        beam b (v -28.5 2.8 46.) (v -33.5 0.5 52.) 0.56 crimson
        beam b (v -15. 3.5 52.) (v -33.5 0.5 52.) 0.38 steel

    /// Schwarmträger »Libelle« (172 m) — Kleiner Kaper-Träger mit 4 Backbord-Startbuchten & Reparaturdeck.
    let libelleDrives = Array.concat [ engines 7.5 -0.5 86.0 6.8; engines 18.5 1.0 78.0 4.8 ]
    let libelleLights = [| v -33.5 0.5 52.0; v 33.5 0.5 52.0 |]
    let libelle () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        body b 2 0.0 [| -86.0, 5.5, -4.0, 2.2; -72.0, 12.0, -6.5, 6.0; -56.0, 14.2, -7.8, 7.2
                        56.0, 14.5, -7.8, 7.2; 74.0, 13.0, -6.8, 6.2; 81.0, 10.2, -5.8, 4.8 |]
        keel b 0.0 -7.6 0.0 7.5 4.8 140.0
        b.Box(v 0.0 7.35 -2.0, v 11.2 0.22 70.0, charcoal)
        for i in -4 .. 4 do
            b.Box(v 0.0 7.60 (float i * 14.0), v 0.30 0.05 3.6, bone)
        // Achteckiger Landekreis im freien Deckbereich & Leitpfeile (strikt <= y 7.95).
        let ring = ProceduralMeshes.ring(8, 0.0, -52.0, 7.62, 6.2, 6.2) |> Array.map (fun q -> v q.X q.Z q.Y)
        for i in 0 .. 7 do beam b ring.[i] ring.[(i + 1) % 8] 0.22 bone
        for s in sides do
            b.Box(v (s * 9.8) 7.60 -2.0, v 0.22 0.05 66.0, crimson)
            for i in -3 .. 3 do
                b.Box(v (s * 8.6) 7.64 (float i * 18.0), v 0.28 0.08 0.85, amber)
            for i in 0 .. 2 do
                beam b (v 0.0 7.62 (42.0 + float i * 6.5)) (v (s * 5.2) 7.62 (46.0 + float i * 6.5)) 0.20 ash
            b.Box(v (s * 4.2) 0.5 -84.0, v 1.4 2.2 2.0, armor)
            b.Box(v (s * 4.2) 0.5 -85.85, v 0.9 1.6 0.2, rubber)
        // Vier Backbord-Startbuchten mit freien Tragfachwerk-Stützen darunter.
        for i in 0..3 do launchBay smooth b (i+1) (-46.+float i*28.)
        b.Box(v -33.5 0.5 52.0, v 0.5 0.5 1.2, armor)
        // Steuerbord-Kommandoinsel, Gitter-Wartungskran, CIWS, Stabilisatorflügel & Wappen.
        islandSupport b
        body b 1 19.5 [| 16.0, 4.2, 6.5, 13.0; 24.0, 5.8, 6.5, 15.5; 44.0, 5.8, 6.5, 15.5; 52.0, 4.0, 6.5, 12.5 |]
        bridge smooth b 19.5 15.5 32.0 1.65
        pointDefense smooth b 19.5 7.4 -36.0 1.15
        pointDefense smooth b 19.5 7.4 64.0 1.15
        escapeHatch b (v 14.2 10.5 22.0) (-Vec3.unitX) Vec3.unitZ Vec3.unitY 1.35
        octBeam smooth b (v 12.4 7.5 -2.6) (v 12.4 14.8 -2.6) 0.34 0.30 steel
        octBeam smooth b (v 12.4 7.5 -1.4) (v 12.4 14.8 -1.4) 0.34 0.30 steel
        beam b (v 12.4 14.8 -2.0) (v 6.8 14.8 -2.0) 0.32 armor
        beam b (v 12.4 11.2 -2.0) (v 8.6 14.8 -2.0) 0.22 brass
        b.Box(v 6.8 13.9 -2.0, v 0.65 0.55 0.65, hotCore)
        NoxWingMeshes.noxWing b 1.0 (14.5, 12.0, 62.0) (33.5, 42.0, 58.0) 1.35 None
        b.Box(v 25.34 10.9 32.,v 0.36 3.28 4.35,armor)
        skull b (v 25.71 10.9 32.) (-Vec3.unitZ * 4.1) (Vec3.unitY * 3.6) Vec3.unitX
        noxTurret smooth b 19.5 7.2 -12.0 1.55
        reserveDeck b
        finish smooth b libelleDrives libelleLights 0.36

    /// Raubkreuzer »Mantis« (210 m) — Korsaren-Flaggschiff mit 6-Zahn-Krallen, CIWS & Ionen-Breitseiten.
    let mantisDrives = Array.concat [ engines 12.0 0.5 102.0 8.5; engines 32.0 1.5 92.0 10.2 ]
    let mantisLights = pair 72.0 -1.5 64.0
    let mantis () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        body b 2 0.0 [| -84.0, 4.8, -4.5, 1.8; -64.0, 12.5, -8.0, 6.8; -34.0, 18.0, -11.5, 9.8
                        6.0, 22.5, -13.5, 11.8; 48.0, 23.0, -13.2, 11.5; 78.0, 19.5, -11.2, 9.5
                        95.0, 15.5, -9.2, 7.8 |]
        keel b 0.0 -12.5 8.0 10.5 6.8 148.0
        cockpitInterior b 0.0 4.8 -56.0 3.6
        let visor = rib 0.0
        framedVisor smooth b [| visor -76.0 4.6 1.5 3.6; visor -60.0 7.8 3.2 7.2; visor -44.0 6.8 5.2 8.2 |] 0.32
        b.Box(v 0.0 -5.2 -72.0, v 3.0 1.6 4.5, charcoal)
        b.Box(v 0.0 -5.2 -76.6, v 1.8 0.7 0.2, redEye)
        sensorDome smooth b (v 0.0 -6.9 -72.5) (-Vec3.unitY) 1.55
        sensorDome smooth b (v 0.0 8.85 88.0) Vec3.unitY 1.85
        for s in sides do
            let p x y z = v (s * x) y z
            octBeam smooth b (p 3.2 0.5 -84.0) (p 3.6 0.2 -89.2) 0.28 0.08 steel
            claw smooth b s 9.0 -1.8 -72.0 5.2 -3.2 -106.47 2.35
            NoxWingMeshes.noxWing b s (16.5, -24.0, 74.0) (72.0, 42.0, 69.0) 2.2 (Some (47.,31.,8.4))
            pointDefense smooth b (s * 42.0) 1.9 48.0 1.45
            escapeHatch b (p 16.0 11.4 18.0) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 1.85
            b.Box(p 20.5 1.8 12.0, v 4.6 5.4 14.0, armor)
            b.Box(p 20.5 1.8 -2.15, v 3.4 3.6 0.3, rubber)
            for ly in [ -1.4; 0.2; 1.8; 3.4 ] do
                b.Box(p 20.5 ly -2.35, v 3.2 0.24 0.25, steel)
            for mx, mz in [ 27.0, 10.0; 37.0, 20.0; 47.0, 30.0; 57.0, 40.0 ] do
                wingMissile smooth b (s * mx) -3.4 mz 2.85
            b.Box(p 64.5 -1.6 46.5, v 5.2 2.2 4.8, charcoal)
            let mount = rib (s*64.5)
            shell b [|mount 39. 4. -2.8 1.95;mount 44. 5.3 -3.2 3.6
                      mount 52. 5.1 -3. 3.6;mount 58. 3. -1.5 1.7|] armor gunmetal darkRed seam
            grille b (s*64.5) 3.6 48. 2.9 3.2
            for bi in -1 .. 1 do
                let bx = s * (64.5 + float bi * 2.2)
                barrel smooth b bx -1.6 (44.0 + float bi * 2.5) 26.0 0.88 true
            body b 1 (s * 32.0) [| 28.0, 6.2, -7.2, 8.2; 46.0, 8.8, -9.8, 10.6
                                   78.0, 8.8, -9.8, 10.6; 88.0, 7.6, -8.8, 9.4 |]
            grille b (s * 32.0) 11.05 62.0 4.5 9.8
            grille b (s * 12.0) 10.45 78.0 4.2 8.2
            conduitBundle smooth b (p 22.8 7.8 32.0) (p 22.8 7.8 78.0) 0.52
            b.Slab([| p 20.0 10.0 56.0; p 31.0 21.0 74.0; p 31.0 21.0 86.0; p 20.0 10.0 84.0 |],
                   [| 1.2; 0.5; 0.5; 1.2 |], Vec3.unitX, armor)
            beam b (p 20.0 10.0 56.0) (p 31.0 21.0 74.0) 0.62 steel
        noxTurret smooth b 0.0 9.6 -32.0 2.35
        raisedTurret smooth b 11.8 -1.0 2.65
        bridge smooth b 0.0 11.8 28.0 2.25
        b.Slab([| v 0.0 11.8 42.0; v 0.0 46.0 64.0; v 0.0 46.0 76.0; v 0.0 8.6 84.0 |],
               [| 1.8; 0.65; 0.65; 1.8 |], Vec3.unitX, charcoal)
        octBeam smooth b (v 0.0 11.8 42.0) (v 0.0 46.0 64.0) 1.05 0.62 steel
        for s in sides do
            for h, z0, z1 in [ 21.0, 49.0, 79.0; 29.0, 54.0, 77.5; 37.0, 59.0, 76.0 ] do
                ProceduralMeshes.armorPanel b [| v (s * 1.15) h z0; v (s * 0.95) (h + 4.4) (z0 + 2.8)
                                                 v (s * 0.95) (h + 4.4) (z1 - 0.5); v (s * 1.15) h z1 |]
                                              (Vec3.unitX * s) 0.42 crimson seam
        b.Box(v 0.0 46.4 70.0, v 0.5 0.5 0.8, redEye)
        finish smooth b mantisDrives mantisLights 0.36
