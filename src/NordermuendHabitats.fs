namespace SpaceEngine

open System

/// Repräsentative, aus einem Guss konstruierte Orbital-Architektur von Nordermünd (Sektor 9).
/// Qualitätsstandard nach Gütsel (Sonnengärten & Seepark): leuchtende dielektrische
/// Werkstein-/Klinker-/Patina-Fassaden, echte Metallkiele nur an Tragwerk & Beschlägen,
/// versorgte Unterbauten unter jedem Komplex, druckdichte Glasbrücken, Solarflügel und
/// menschlich skalierte 3,6–4,0 m Loggia-Geschosse — keine freihängenden Einzelteile.
[<RequireQualifiedAccess>]
module NordermuendHabitats =
    open AetherLivery

    let private v x y z = Vec3(x, y, z)
    let private tau = 2.0 * Math.PI
    let private sides = [| -1.0; 1.0 |]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private frame = CivilStations.frame
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private rib = ProceduralMeshes.hullSection
    let private shell = AetherTrafficMeshes.shell
    let private shield = AetherTrafficMeshes.fleetShield

    // Leuchtende dielektrische PBR-Palette (kd = 1 -> lebendig im Sonnen- & Himmelslicht).
    // MeshColor.metal nur noch für Kiele, Träger, Solarflügel und feine Zierrippen!
    let internal chalk = MeshColor.rgb 0.72 0.71 0.66
    let internal shellStone = MeshColor.rgb 0.58 0.57 0.53
    let internal platinum = shellStone
    let internal ivoryStone = chalk
    let internal klinker = MeshColor.rgb 0.42 0.145 0.095
    let internal klinkerDark = MeshColor.rgb 0.26 0.092 0.064
    let internal patina = MeshColor.rgb 0.14 0.44 0.36
    let internal crimson = MeshColor.rgb 0.52 0.045 0.055
    let internal paleGold = MeshColor.rgb 0.78 0.60 0.25
    let internal goldMetal = MeshColor.metal 0.82 0.62 0.24
    let internal beatenGold = MeshColor.rgb 0.58 0.39 0.12
    let internal keelSteel = MeshColor.metal 0.22 0.26 0.29
    let internal solarBlue = MeshColor.metal 0.046 0.118 0.292
    let internal granite = MeshColor.rgb 0.30 0.32 0.35
    let internal seamDark = MeshColor.rgb 0.048 0.064 0.078
    let internal slateDark = MeshColor.rgb 0.11 0.13 0.15

    // Gütsel-Fenster- & Glaswerkstoffe
    let internal panes = MeshColor.glass 0.026 0.095 0.139 0.09
    let internal lit = MeshColor.glass 1.0 0.64 0.24 0.86
    let internal pearl = MeshColor.glass 0.82 0.92 0.96 0.76
    let internal waterGlass = MeshColor.glass 0.03 0.13 0.20 0.24
    let internal crystalGlass = MeshColor.glass 0.14 0.44 0.58 0.18
    let internal warmGlass = MeshColor.glass 0.90 0.70 0.34 0.32
    let internal darkPane = panes
    let internal sodium = MeshColor.glow 1.0 0.58 0.18 0.90
    let internal ivoryGlow = MeshColor.glow 1.0 0.92 0.72 0.90
    let internal amberWarm = MeshColor.glow 1.0 0.70 0.26 0.86
    let internal softGold = MeshColor.glow 0.94 0.80 0.48 0.76
    let internal dimBronze = MeshColor.glow 0.58 0.38 0.14 0.46
    let internal iceGlow = MeshColor.glow 0.66 0.88 1.0 0.90
    let internal cyan = MeshColor.glow 0.12 0.92 0.96 0.94

    let internal windowPalette =
        [| panes; panes; lit; panes; pearl; panes; dimBronze; panes; lit; panes; panes; softGold |]

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name = name; Role = role; Position = position; Rotation = Quat.identity
          Radius = radius; Parts = parts; Lamps = lamps }

    let private orthoAlong (outward: Vec3) =
        let n = Vec3.normalize outward
        let refUp = if abs n.Y > 0.9 then Vec3.unitZ else Vec3.up
        let along = Vec3.normalize (Vec3.cross refUp n)
        along, Vec3.normalize (Vec3.cross n along), n

    // =========================================================================
    //  Gemeinsamer Orbital-Konstruktionsbaukasten (Gütsel-Standard)
    // =========================================================================

    /// Konischer orbitaler Versorgungskiel (wie Habitats.services): Stahlrumpf,
    /// 8 radiale Versorgungstanks mit Patina-Manschetten, Strebwerk & Andockstutzen.
    let internal orbitalKeel (b: MeshBuilder) cx cz yTop depth radius =
        let bot = yTop - depth
        CivilStations.tower b cx cz
            [| bot, radius * 0.46
               bot + depth * 0.28, radius * 0.64
               bot + depth * 0.62, radius * 0.82
               yTop, radius |] keelSteel
        CivilStations.cylinder b cx cz (yTop - 1.2) (yTop + 0.2) (radius * 1.01) patina
        for i in 0 .. 7 do
            let a = tau * (float i + 0.5) / 8.0
            let p d h = v (cx + d * radius * sin a) (bot + h * depth) (cz + d * radius * cos a)
            tube b (p 0.78 0.94) (p 0.60 0.04) (max 1.2 (radius * 0.11)) 10 shellStone
            tube b (p 0.70 0.56) (p 0.68 0.44) (max 1.3 (radius * 0.12)) 10 patina
            beam b (p 0.90 0.98) (p 0.40 0.02) (max 0.55 (radius * 0.022)) keelSteel
        IndustryMeshes.socket b (v cx bot cz) (-Vec3.up) (max 3.2 (radius * 0.30)) paleGold panes

    /// Gestufter orbitaler Langkiel unter Kais, Speicherblöcken & Terminals:
    /// verjüngter Stahlrumpf, Rippen, externe Rohrleitungen, Tanks & Seitenschleusen.
    let internal hullKeel (b: MeshBuilder) cx cz yTop depth hx hz =
        let bot = yTop - depth
        let section y fx fz =
            [| v (cx - hx * fx) y (cz - hz * fz)
               v (cx + hx * fx) y (cz - hz * fz)
               v (cx + hx * fx) y (cz + hz * fz)
               v (cx - hx * fx) y (cz + hz * fz) |]
        b.Loft ([| section bot 0.64 0.58; section (bot + depth * 0.48) 0.86 0.84; section yTop 1.0 1.0 |], true, true, keelSteel)
        b.Box (v cx (yTop - 1.2) cz, v (hx * 1.01) 1.4 (hz * 1.01), shellStone)
        b.Box (v cx (bot + 1.4) cz, v (hx * 0.66) 1.6 (hz * 0.60), beatenGold)
        // Längslaufende Kiel-Rippen & Versorgungstanks
        let nTanks = max 2 (min 5 (int (hx / 48.0)))
        for s in sides do
            let sx = s * hx * 0.74
            let sz = s * hz * 0.72
            IndustryMeshes.pipeRun b [| v (cx - hx * 0.78) (bot + depth * 0.42) (cz + sz); v (cx + hx * 0.78) (bot + depth * 0.42) (cz + sz) |] (max 0.9 (depth * 0.055)) patina
            for k in 0 .. nTanks - 1 do
                let tx = cx - hx * 0.60 + float k * (hx * 1.20 / float (max 1 (nTanks - 1)))
                let ty = bot + depth * 0.52
                let r = max 1.8 (min (depth * 0.24) (hz * 0.14))
                tube b (v tx (ty - depth * 0.28) (cz + s * hz * 0.64)) (v tx (ty + depth * 0.34) (cz + s * hz * 0.64)) r 10 shellStone
                tube b (v tx ty (cz + s * hz * 0.64)) (v tx (ty + 2.2) (cz + s * hz * 0.64)) (r * 1.08) 10 paleGold
            ignore sx
        IndustryMeshes.socket b (v cx bot cz) (-Vec3.up) (max 4.0 (min (hx * 0.18) (hz * 0.28))) paleGold panes

    /// Druckdichte verglaste Verbindungsbrücke im exakten Habitats.bridge-Stil.
    let internal pressurizedBridge (b: MeshBuilder) (a: Vec3) (c: Vec3) r =
        let span = c - a
        let len = Vec3.length span
        if len > 0.5 then
            let dir = span * (1.0 / len)
            tube b a c r 12 panes
            let n = max 2 (int (len / 12.0))
            for i in 0 .. n do
                let p = Vec3.lerp a c (float i / float n)
                tube b (p - dir * 0.45) (p + dir * 0.45) (r + 0.36) 12 (if i % 3 = 0 then patina elif i % 3 = 1 then paleGold else shellStone)
            let refUp = if abs dir.Y > 0.9 then Vec3.unitX else Vec3.up
            let side = Vec3.normalize (Vec3.cross dir refUp)
            let upDir = Vec3.cross side dir
            for k in sides do
                beam b (a + upDir * (k * r * 0.88)) (c + upDir * (k * r * 0.88)) (max 0.38 (r * 0.26)) keelSteel
                beam b (a + side * (k * r * 0.96)) (c + side * (k * r * 0.96)) (max 0.20 (r * 0.08)) lit

    /// Sauberer Gütsel-Solar- & Kühlflügel mit Ausleger, Wurzelmuffe und blauem Raster.
    let internal solarWing (b: MeshBuilder) (origin: Vec3) (dirOut: Vec3) span depth =
        let fwd = Vec3.normalize dirOut
        let refUp = if abs fwd.Y > 0.9 then Vec3.unitX else Vec3.up
        let side = Vec3.normalize (Vec3.cross fwd refUp)
        let rootEnd = origin + fwd * (span * 0.22)
        let tip = origin + fwd * span
        beam b origin tip (max 0.48 (depth * 0.045)) keelSteel
        tube b (origin + fwd * (span * 0.06)) rootEnd (max 0.95 (depth * 0.10)) 10 chalk
        let panels = 3
        let pStart = span * 0.24
        let pLen = (span - pStart) / float panels
        for i in 0 .. panels - 1 do
            let d0 = pStart + float i * pLen
            let d1 = d0 + pLen * 0.92
            let dm = (d0 + d1) * 0.5
            for s in sides do
                let w = depth * 0.46
                let center = origin + fwd * dm + side * (s * (w + 0.55))
                let half = v (max 0.4 (pLen * 0.45)) 0.22 w
                if abs fwd.X >= abs fwd.Z then
                    b.Box (center, half, solarBlue)
                else
                    b.Box (center, v w 0.22 (max 0.4 (pLen * 0.45)), solarBlue)
                for j in 0 .. 3 do
                    let dd = d0 + float j * ((d1 - d0) / 3.0)
                    beam b (origin + fwd * dd + side * (s * 0.35)) (origin + fwd * dd + side * (s * (w * 2.0 + 0.55))) (max 0.16 (depth * 0.018)) keelSteel
                beam b (origin + fwd * d0 + side * (s * (w * 2.0 + 0.55))) (origin + fwd * d1 + side * (s * (w * 2.0 + 0.55))) (max 0.18 (depth * 0.02)) chalk

    /// Mehrstöckige Fassade mit dunklem Band, abwechselnden Fenstern, Sprossen & Gurtgesims.
    let internal facadeWindows (b: MeshBuilder) (center: Vec3) (outward: Vec3) span floorH floors count seed (mullionCol: MeshColor) (withCornice: bool) =
        let along, upDir, n = orthoAlong outward
        let at x y d = center + along * x + upDir * y + n * d
        let quad x y w h d color =
            b.PolygonOutward ([| at (x - w) (y - h) d; at (x + w) (y - h) d
                                 at (x + w) (y + h) d; at (x - w) (y + h) d |], center, color)
        let step = span / float count
        let winH = floorH * 0.24
        let bandH = floorH * 0.30
        for i in 0 .. floors - 1 do
            let y = float i * floorH
            quad 0. y (span * 0.5) bandH 0.24 seamDark
            if withCornice then
                quad 0. (y - bandH - 0.36) (span * 0.52) 0.34 0.78 chalk
            for j in 0 .. count - 1 do
                let key = abs ((seed * 31 + 13 * j + 17 * i + 5 * i * j + j * j * 3) % 41)
                let x = step * (float j + 0.5) - span * 0.5
                let w = step * (if key % 5 = 0 then 0.24 else 0.33)
                let h = if key % 7 = 0 then winH * 0.70 else winH
                quad x (y + h - winH) w h 0.42 windowPalette.[key % windowPalette.Length]
                if j > 0 && j < count then
                    let mx = step * float j - span * 0.5
                    quad mx y (max 0.16 (step * 0.055)) bandH 0.54 mullionCol

    /// Menschlich skalierte Loggia-Etagen nach Habitats.apartments/terraces:
    /// zurückgesetzte Fenster, vorkragende Deckenplatten, Glasbrüstung & Pilaster.
    let internal steppedLoggia (b: MeshBuilder) (center: Vec3) (outward: Vec3) span y0 floors floorH seed (accentCol: MeshColor) =
        let along, upDir, n = orthoAlong outward
        let at x y d = center + along * x + upDir * y + n * d
        let inside = center - n * 2.5
        let quad x y w h d color =
            b.PolygonOutward ([| at (x - w) (y - h) d; at (x + w) (y - h) d
                                 at (x + w) (y + h) d; at (x - w) (y + h) d |], inside, color)
        let count = max 3 (int (span / 6.2))
        let step = span / float count
        for i in 0 .. floors - 1 do
            let y = y0 + float i * floorH
            quad 0. (y + floorH * 0.5) (span * 0.5) (floorH * 0.46) 0.16 seamDark
            quad 0. (y + 0.35) (span * 0.52) 0.36 1.05 chalk
            if i % 2 = 0 then
                quad 0. (y + 0.95) (span * 0.50) 0.42 1.25 panes
                beam b (at (-span * 0.5) (y + 1.38) 1.28) (at (span * 0.5) (y + 1.38) 1.28) 0.16 paleGold
            for j in 0 .. count - 1 do
                let key = abs ((seed * 23 + i * 17 + j * 11) % 37)
                let x = step * (float j + 0.5) - span * 0.5
                quad x (y + floorH * 0.56) (step * 0.34) (floorH * 0.30) 0.36 windowPalette.[key % windowPalette.Length]
                if j % 3 = 0 then
                    beam b (at (x - step * 0.46) y 0.85) (at (x - step * 0.46) (y + floorH) 0.85) 0.34 accentCol

    /// Segmentierter Rundbogen mit Keilstein, Flankenpilastern, Kapitellen und echter
    /// halbkreisförmiger Leuchtrückwand (normalenkorrekt nach +outward, bündig vor der Wand).
    let internal archOpening (b: MeshBuilder) (center: Vec3) (outward: Vec3) halfW pierH archR _depth segs (stoneCol: MeshColor) (trimCol: MeshColor) (backCol: MeshColor) =
        let along, upDir, n = orthoAlong outward
        let at x y d = center + along * x + upDir * y + n * d
        let inside = center - n * 2.0
        let backW = max 1.0 (halfW - 0.65)
        let innerR = max 0.8 (archR * 0.94)
        b.PolygonOutward ([| at -backW 0. 0.26; at backW 0. 0.26
                             at backW pierH 0.26; at -backW pierH 0.26 |], inside, backCol)
        let apex = at 0. pierH 0.26
        for i in 0 .. segs - 1 do
            let a0 = Math.PI * float i / float segs
            let a1 = Math.PI * float (i + 1) / float segs
            let q0 = at (cos a0 * backW) (pierH + sin a0 * innerR) 0.26
            let q1 = at (cos a1 * backW) (pierH + sin a1 * innerR) 0.26
            b.TriangleOutward (apex, q0, q1, inside, backCol)
        for s in sides do
            let px = s * halfW
            let pw = max 0.9 (halfW * 0.18)
            beam b (at px 0. 0.88) (at px pierH 0.88) pw stoneCol
            beam b (at px (pierH - 0.8) 1.18) (at px (pierH + 0.9) 1.18) (pw * 1.25) trimCol
            beam b (at px 0. 1.18) (at px 1.4 1.18) (pw * 1.28) trimCol
        for i in 0 .. segs - 1 do
            let a0 = Math.PI * float i / float segs
            let a1 = Math.PI * float (i + 1) / float segs
            let p a = at (cos a * halfW) (pierH + sin a * archR) 1.05
            let col = if i = segs / 2 || i = segs / 2 - 1 then trimCol else stoneCol
            beam b (p a0) (p a1) (max 0.75 (halfW * 0.16)) col
        beam b (at (-halfW * 1.15) (pierH + archR + 1.0) 1.32) (at (halfW * 1.15) (pierH + archR + 1.0) 1.32) (max 0.6 (halfW * 0.10)) trimCol

    /// Fassade exakt bündig entlang einer schrägen Wandkante zwischen p0 und p1 (auf Höhe y0).
    let internal slantedWindows (b: MeshBuilder) (p0: Vec3) (p1: Vec3) y0 floorH floors count seed (mullionCol: MeshColor) (withCornice: bool) =
        let edge = p1 - p0
        let len = Math.Sqrt(edge.X * edge.X + edge.Z * edge.Z)
        if len > 2.0 then
            let dir = v (edge.X / len) 0. (edge.Z / len)
            let rawN = v (-dir.Z) 0. dir.X
            let mid = (p0 + p1) * 0.5
            let outward = if rawN.X * mid.X >= 0. then rawN else -rawN
            let c = v mid.X y0 mid.Z + outward * 0.35
            facadeWindows b c outward (len * 0.90) floorH floors count seed mullionCol withCornice

    /// Doppelt geschwungene hanseatische Barock-Kupferkuppel mit Goldrippen, Laterne und Spitze.
    let internal baroqueDome (b: MeshBuilder) cx cz y0 height radius segs (domeCol: MeshColor) (trimCol: MeshColor) (lanternGlow: MeshColor) =
        let profile =
            [| 0.00, 1.00
               0.14, 1.05
               0.29, 0.94
               0.45, 0.74
               0.61, 0.49
               0.77, 0.28
               0.90, 0.19
               1.00, 0.14 |]
        let rings =
            profile |> Array.map (fun (t, f) ->
                let r = max 0.4 (radius * f)
                let y = y0 + height * t
                ProceduralMeshes.ring (segs, cx, cz, y, r, r)
                |> Array.map (fun p -> v p.X p.Z p.Y))
        b.Loft (rings, true, true, domeCol)
        for i in 0 .. segs - 1 do
            let j = (i + 1) % segs
            beam b rings.[0].[i] rings.[0].[j] (max 0.35 (radius * 0.045)) goldMetal
            beam b rings.[1].[i] rings.[1].[j] (max 0.25 (radius * 0.028)) beatenGold
            if i % 2 = 0 then
                for k in 0 .. rings.Length - 2 do
                    beam b rings.[k].[i] rings.[k + 1].[i] (max 0.24 (radius * 0.026)) goldMetal
        let ly = y0 + height
        let lr = max 1.2 (radius * 0.26)
        let lh = max 3.5 (height * 0.24)
        CivilStations.cylinder b cx cz ly (ly + lh * 0.18) (lr * 1.15) trimCol
        CivilStations.cylinder b cx cz (ly + lh * 0.18) (ly + lh * 0.85) (lr * 0.72) lanternGlow
        for k in 0 .. 7 do
            let a = float k * (tau / 8.0)
            let p r y = v (cx + cos a * r) y (cz + sin a * r)
            beam b (p (lr * 0.96) (ly + lh * 0.12)) (p (lr * 0.92) (ly + lh * 0.90)) (max 0.22 (lr * 0.12)) goldMetal
        CivilStations.cylinder b cx cz (ly + lh * 0.85) (ly + lh) (lr * 1.18) trimCol
        CivilStations.tower b cx cz [| ly + lh, lr * 1.05; ly + lh * 1.72, lr * 0.16; ly + lh * 2.15, 0.25 |] domeCol
        b.Box (v cx (ly + lh * 2.22) cz, v (max 0.8 (lr * 0.32)) (max 0.9 (lr * 0.36)) (max 0.8 (lr * 0.32)), goldMetal)

    /// Neugotischer hanseatischer Treppengiebel mit richtungsunabhängigem Oculus und Auslegerbalken.
    let internal steppedGable (b: MeshBuilder) (baseCenter: Vec3) (outward: Vec3) halfW height steps (wallCol: MeshColor) (capCol: MeshColor) (withHoist: bool) =
        let along, upDir, n = orthoAlong outward
        let at x y d = baseCenter + along * x + upDir * y + n * d
        let stepH = height / float steps
        for i in 0 .. steps - 1 do
            let t = float i / float steps
            let w = halfW * (1.0 - t * 0.84)
            let y0 = float i * stepH
            let y1 = y0 + stepH
            let corners d = [| at -w y0 d; at w y0 d; at w y1 d; at -w y1 d |]
            b.Hexahedron (Array.append (corners -1.8) (corners 1.4), wallCol)
            beam b (at -w (y1 + 0.5) 0.2) (at w (y1 + 0.5) 0.2) 0.72 capCol
        let inside = baseCenter - n * 2.0
        let ocR = max 1.4 (halfW * 0.13)
        let ringPts r d =
            Array.init 8 (fun k ->
                let a = float k * tau / 8.0 + tau / 16.0
                at (cos a * r) (height * 0.48 + sin a * r) d)
        b.PolygonOutward (ringPts ocR 1.55, inside, capCol)
        b.PolygonOutward (ringPts (ocR * 0.68) 1.72, inside, ivoryGlow)
        if withHoist then
            let root = at 0. (height * 0.78) 1.2
            let tip = at 0. (height * 0.78) 7.6
            beam b root tip 0.68 goldMetal
            beam b (at 0. (height * 0.62) 1.2) (at 0. (height * 0.78) 5.4) 0.42 keelSteel

    /// Gerippter ISO-Container mit Eckbeschlägen, Seitenwellblech und Kontorband.
    let internal corrugatedBox (b: MeshBuilder) (center: Vec3) hx hy hz (bodyCol: MeshColor) (ribCol: MeshColor) (bandCol: MeshColor) =
        b.Box (center, v hx hy hz, bodyCol)
        b.Box (center, v (hx + 0.18) (hy * 0.20) (hz + 0.18), bandCol)
        let nRibs = max 3 (int (hx / 2.6))
        for i in -nRibs .. nRibs do
            let x = float i * (hx * 0.88 / float nRibs)
            b.Box (center + v x 0. 0., v 0.35 (hy * 0.94) (hz + 0.28), ribCol)
        for sx in sides do
            for sy in sides do
                for sz in sides do
                    b.Box (center + v (sx * hx * 0.96) (sy * hy * 0.90) (sz * hz * 0.94), v 0.75 0.75 0.75, ribCol)

    /// 3D-Stahlfachwerkträger mit Diagonal-Streben zwischen zwei Punkten.
    let internal latticeTruss (b: MeshBuilder) (start: Vec3) (finish: Vec3) halfW halfH bays gauge (chordCol: MeshColor) (braceCol: MeshColor) =
        let span = finish - start
        let len = Vec3.length span
        if len > 0.1 && bays > 0 then
            let fwd = span * (1.0 / len)
            let refUp = if abs fwd.Y > 0.9 then Vec3.unitX else Vec3.up
            let right = Vec3.normalize (Vec3.cross fwd refUp)
            let upVec = Vec3.cross right fwd
            let pt sx sy i =
                Vec3.lerp start finish (float i / float bays) + right * (sx * halfW) + upVec * (sy * halfH)
            for sx in sides do
                for sy in sides do
                    beam b (pt sx sy 0) (pt sx sy bays) gauge chordCol
            for i in 0 .. bays do
                for sx in sides do
                    beam b (pt sx -1. i) (pt sx 1. i) (gauge * 0.72) braceCol
                for sy in sides do
                    beam b (pt -1. sy i) (pt 1. sy i) (gauge * 0.72) braceCol
                if i < bays then
                    let s = if i % 2 = 0 then 1.0 else -1.0
                    for sx in sides do
                        beam b (pt sx s i) (pt sx -s (i + 1)) (gauge * 0.56) braceCol
                    for sy in sides do
                        beam b (pt s sy i) (pt -s sy (i + 1)) (gauge * 0.52) braceCol

    /// Getrennte geodätische Kristall-Glaskuppel (Habitats.canopy-Muster).
    let internal canopyDome r yScale glass (ribCol: MeshColor) (trimCol: MeshColor) = mesh (fun b ->
        let segs = 24
        let rings = 8
        let point i j =
            let a = tau * float i / float segs
            let t = Math.PI * 0.5 * float j / float rings
            v (r * cos t * cos a) (r * yScale * sin t + 0.35) (r * cos t * sin a)
        for i in 0 .. segs - 1 do
            for j in 0 .. rings - 1 do
                let p, q, t, u = point i j, point (i + 1) j, point i (j + 1), point (i + 1) (j + 1)
                if glass then
                    b.TriangleOutward (p, q, t, Vec3.zero, crystalGlass)
                    if j < rings - 1 then b.TriangleOutward (q, u, t, Vec3.zero, crystalGlass)
                else
                    if j = 0 || j = 2 || j = 5 then
                        beam b p q (r * (if j = 0 then 0.022 else 0.008)) (if j = 0 then trimCol else ribCol)
                    if i % 2 = 0 then
                        beam b p t (r * (if i % 6 = 0 then 0.011 else 0.007)) (if i % 6 = 0 then trimCol else ribCol)
        if not glass then
            let y = r * yScale + 0.35
            CivilStations.cylinder b 0. 0. (y - 0.5) (y + 1.1) (r * 0.11) trimCol
            CivilStations.cylinder b 0. 0. (y + 1.1) (y + 1.6) (r * 0.08) ivoryGlow)

    /// 24-segmentiger vergoldeter Uhren-Zierrahmen mit Alabaster-Zifferblatt und 12 Stundenbalken.
    let internal circularClockBezel (b: MeshBuilder) (center: Vec3) (outward: Vec3) radius (bezelCol: MeshColor) (dialCol: MeshColor) (tickCol: MeshColor) =
        let along, upDir, n = orthoAlong outward
        let segs = 24
        let pt a r d = center + along * (cos a * r) + upDir * (sin a * r) + n * d
        let dialPts = Array.init segs (fun i -> pt (float i * tau / float segs) (radius * 0.90) 0.45)
        b.PolygonOutward (dialPts, center - n, dialCol)
        for i in 0 .. segs - 1 do
            let a0 = float i * tau / float segs
            let a1 = float (i + 1) * tau / float segs
            beam b (pt a0 radius 0.95) (pt a1 radius 0.95) (max 0.6 (radius * 0.075)) bezelCol
            beam b (pt a0 (radius * 0.88) 0.65) (pt a1 (radius * 0.88) 0.65) (max 0.35 (radius * 0.032)) beatenGold
            if i % 2 = 0 then
                let tickH = if i % 6 = 0 then radius * 0.18 else radius * 0.10
                let tickW = if i % 6 = 0 then max 0.55 (radius * 0.042) else max 0.35 (radius * 0.025)
                beam b (pt a0 (radius * 0.84) 0.92) (pt a0 (radius * 0.84 - tickH) 0.92) tickW tickCol
        tube b (center + n * 0.4) (center + n * 1.9) (max 0.8 (radius * 0.07)) 12 bezelCol

    // -------------------------------------------------------------------------
    // 1. Hauptkai »Kronwerk« · Arkaden (aus einem Guss: orbitaler Unterbaukiel,
    //    8 Arkadenjoche mit 5-geschossigen Loggien, verglaste Himmelsbrücken
    //    zwischen den 3 Kuppeltürmen & gestütztes Hafenbahn-Viadukt!)
    // -------------------------------------------------------------------------
    let private kronwerkBay = mesh (fun b ->
        // Massiver Granit-/Klinkersockel & Promenade (durchgehender Kiel liegt in kronwerkSpine!)
        b.Box (v 0. -32. 0., v 46. 14. 50., granite)
        b.Box (v 0. -18. 0., v 46.2 2.6 54., shellStone)
        b.Box (v 0. -14.8 0., v 46.4 1.2 55.5, paleGold)
        // Klinker-Arkadenblock & 3 segmentierte Gewölbebögen vorn (+Z)
        b.Box (v 0. 12. -18., v 45.5 26. 32., klinker)
        b.Box (v 0. 39.5 -12., v 46.2 3.4 39., chalk)
        b.Box (v 0. 43.8 -12., v 46.4 1.6 40.5, paleGold)
        for j in -1 .. 1 do
            let bx = float j * 27.5
            archOpening b (v bx -14. 14.5) Vec3.unitZ 9.2 18. 8.5 6.0 8 chalk paleGold warmGlass
            b.Box (v bx -14.0 52.0, v 2.2 2.0 2.2, sodium)
        // Menschlich skalierte 5-geschossige Loggia-Fassade über den Bögen
        steppedLoggia b (v 0. 14. 14.5) Vec3.unitZ 82. 0. 5 4.2 11 paleGold
        // Patiniertes Mansarddach mit Gauben
        let roofBase = [| v -45. 45. -48.; v 45. 45. -48.; v 45. 45. 24.; v -45. 45. 24. |]
        let roofTop = [| v -42. 58. -38.; v 42. 58. -38.; v 42. 58. 12.; v -42. 58. 12. |]
        b.Loft ([| roofBase; roofTop |], true, true, patina)
        for j in -1 .. 1 do
            let dx = float j * 26.
            b.Box (v dx 51. 18., v 5.2 4.8 4.4, chalk)
            b.Box (v dx 51. 22.8, v 3.4 2.8 0.6, lit)
            b.Box (v dx 56.5 18., v 5.8 1.0 5.0, paleGold)
        // Verankerter Festmacher-Ausleger & Kragstütze für die Hafenbahn-Schiene
        latticeTruss b (v 0. -10. 48.) (v 0. 12. 82.) 1.9 1.9 4 0.55 keelSteel paleGold
        beam b (v 0. -28. 44.) (v 0. -12. 50.) 1.4 keelSteel
        b.Box (v 0. 12. 84., v 3.0 2.0 2.2, cyan)
        beam b (v -45. -11.5 52.5) (v 45. -11.5 52.5) 0.52 goldMetal)

    let private kronwerkTower = mesh (fun b ->
        b.Box (v 0. 68. 0., v 26. 30. 30., chalk)
        b.Box (v 0. 39. 0., v 28. 2.8 32., beatenGold)
        b.Box (v 0. 99. 0., v 28.5 3.0 32.5, paleGold)
        steppedLoggia b (v 0. 42. 30.2) Vec3.unitZ 44. 0. 6 8.2 21 paleGold
        facadeWindows b (v 0. 52. -30.2) (-Vec3.unitZ) 44. 9.0 4 6 33 paleGold true
        for s in sides do
            facadeWindows b (v (s * 26.2) 52. 0.) (Vec3.unitX * s) 48. 9.0 4 6 (41 + int s) paleGold true
        for sx in sides do
            for sz in sides do
                beam b (v (sx * 26.2) 39. (sz * 30.2)) (v (sx * 26.2) 99. (sz * 30.2)) 1.85 shellStone
        shield b (v 0. 58. 31.8) (Vec3.unitX * 11.) (Vec3.unitY * 13.) Vec3.unitZ
        baroqueDome b 0. 0. 101. 42. 22. 16 patina paleGold ivoryGlow)

    let private kronwerkSpine = mesh (fun b ->
        // Durchgehende Rückfront, Stirnbastionen, Solarflügel & verglaste Himmelsbrücken
        b.Box (v 0. 16. -50., v 406. 34. 16., klinkerDark)
        b.Box (v 0. 51. -50., v 408. 2.6 18., paleGold)
        b.Box (v 0. -12. -50., v 408. 2.4 18., shellStone)
        facadeWindows b (v 0. -4. -66.4) (-Vec3.unitZ) 760. 10.5 4 42 17 paleGold false
        // Druckdichte verglaste Skybridges verbinden die 3 Barock-Kuppeltürme oben
        pressurizedBridge b (v -332. 66. -28.) (v -24. 66. -12.) 3.6
        pressurizedBridge b (v 24. 66. -12.) (v 332. 66. -28.) 3.6
        // Verankerter Hafenbahn-Viaduktträger entlang der Promenade (+Z)
        for rz in [ 41.; 46. ] do
            beam b (v -365. -13.2 rz) (v 365. -13.2 rz) 0.58 keelSteel
        for i in -12 .. 12 do
            let px = float i * 28.
            b.Box (v px -13.6 43.5, v 0.9 0.4 3.4, slateDark)
            b.Box (v px -8.5 51.5, v 0.7 4.2 0.7, paleGold)
            b.Box (v px -4.0 51.5, v 1.4 0.8 1.2, sodium)
            if i % 2 = 0 then
                beam b (v px -24. 36.) (v px -13.6 43.5) 1.0 keelSteel
        // Durchgehende geschwungene Unterbaukiel-Schale ohne Sägezahn-Lücken
        let archZ x = -28. * (1.0 - (x / 400.) ** 2.0)
        let keelXs = [| -402.; -300.; -200.; -100.; 0.; 100.; 200.; 300.; 402. |]
        let keelRings =
            keelXs |> Array.map (fun x ->
                let az = archZ x
                [| v x -44. (az - 50.)
                   v x -44. (az + 48.)
                   v x -86. (az + 26.)
                   v x -86. (az - 26.) |])
        b.Loft (keelRings, true, true, keelSteel)
        for i in 0 .. keelXs.Length - 2 do
            let x0, x1 = keelXs.[i], keelXs.[i + 1]
            let z0, z1 = archZ x0, archZ x1
            for sz in sides do
                beam b (v x0 -45. (z0 + sz * 49.)) (v x1 -45. (z1 + sz * 49.)) 1.5 shellStone
                IndustryMeshes.pipeRun b [| v x0 -68. (z0 + sz * 36.); v x1 -68. (z1 + sz * 36.) |] 1.25 patina
            beam b (v x0 -87. z0) (v x1 -87. z1) 1.65 beatenGold
        for sx in [ -240.; 0.; 240. ] do
            IndustryMeshes.socket b (v sx -86. (archZ sx)) (-Vec3.up) 6.2 paleGold panes
        // Skulptierte achteckige Admiralitäts-Eckbastionen mit Mansarddach & Hoheitsbanner
        for s in sides do
            let bx = s * 406.
            let bz = -14.
            CivilStations.tower b bx bz [| -44., 46.; -24., 45. |] granite
            CivilStations.tower b bx bz [| -24., 44.; 48., 42. |] chalk
            CivilStations.tower b bx bz [| 48., 45.; 52., 45. |] paleGold
            CivilStations.tower b bx bz [| 52., 44.; 72., 24.; 78., 8. |] patina
            b.Box (v bx 81. bz, v 2.8 4.2 2.8, goldMetal)
            let outN = Vec3.unitX * s
            archOpening b (v (bx + s * 41.5) -18. bz) outN 10. 16. 9. 4.0 6 chalk paleGold warmGlass
            facadeWindows b (v (bx + s * 42.2) 8. bz) outN 36. 7.5 4 5 (55 + int s) paleGold true
            b.Box (v (bx + s * 43.2) 22. bz, v 0.9 18. 9.0, crimson)
            shield b (v (bx + s * 44.2) 24. bz) (Vec3.unitZ * (-s * 9.)) (Vec3.unitY * 11.) outN
            solarWing b (v (bx + s * 26.) -24. (bz - 10.)) outN 42. 22.)

    let private kronwerkTram = mesh (fun b ->
        for k in -1 .. 1 do
            let x = float k * 24.
            b.Box (v x 1.2 0., v 10.8 4.4 3.2, chalk)
            b.Box (v x 5.8 0., v 10.2 0.65 3.0, slateDark)
            b.Box (v x -2.4 0., v 11.0 0.95 3.4, crimson)
            b.Box (v x 1.6 3.35, v 9.0 1.45 0.35, lit)
            b.Box (v x 1.6 -3.35, v 9.0 1.45 0.35, lit)
            b.Box (v x -1.4 0., v 10.9 0.45 3.45, goldMetal)
        for s in sides do
            b.Box (v (s * 35.2) 1.0 0., v 1.2 2.2 2.4, amberWarm))

    let private kronwerkBayCopies =
        Array.init 8 (fun i ->
            let x = -322. + float i * 92.
            let archZ = -28. * (1.0 - (x / 400.) ** 2.0)
            frame (v x 0. archZ) 0.)

    let private kronwerkTowerCopies =
        [| frame (v -356. 0. -30.) 0.
           frame (v 0. 0. -12.) 0.
           frame (v 356. 0. -30.) 0. |]

    let kronwerkArkaden =
        site "Hauptkai »Kronwerk« · Arkaden" "Uferfront · Kuppeln, Hafenbahn & Festmacher"
            NordermuendLayout.kronwerkArkaden 490.
            [| part kronwerkBay kronwerkBayCopies [| box 0. -12. -18. 45. 54. 46. |]
               part kronwerkTower kronwerkTowerCopies [| box 0. 84. 0. 26. 38. 28. |]
               part kronwerkSpine once [| box 0. 16. -50. 418. 36. 18. |]
               { part kronwerkTram [| frame (v 0. -9.5 43.5) 0. |] [||] with Motion = CivilStations.Shuttle (v 295. 0. 0., 0.085) } |]
            [| v -356. 158. -30.; v 0. 158. -12.; v 356. 158. -30.
               v -184. -4. 52.; v 184. -4. 52. |]

    // -------------------------------------------------------------------------
    // 2. Kaispitze »Resonanzhalle« (Elbphilharmonie-Krone auf orbitalem Klinkerschiff)
    // -------------------------------------------------------------------------
    let private kaispitzeHalfW z =
        if z >= 34. then 84. - (z - 34.) * 0.14
        else 48. + (z + 72.) * (36. / 106.)

    let private kaispitzeWaveY u z =
        178. + 24. * sin (u * Math.PI * 1.45) + 14. * cos (u * Math.PI * 2.5) + 14. * (u * u) + 8. * sin (z / 34.0)

    let private kaispitzePlinth = mesh (fun b ->
        let hull z w lo hi = rib 0. z w lo hi
        // Verjüngter orbitaler Versorgungskiel unter dem Klinkersockel (y = -124..-82)
        hullKeel b 0. 8. -82. 42. 74. 96.
        // Keilförmiger Klinkersockel mit geschärftem Schiffsbug (-Z)
        shell b [| hull -128. 22. -82. 18.
                   hull -72. 72. -82. 18.
                   hull 34. 94. -82. 18.
                   hull 118. 82. -82. 18. |] klinkerDark klinker klinker slateDark
        for s in sides do
            let pTip = v (s * 22.) 0. -128.
            let pProw = v (s * 72.) 0. -72.
            let pMid = v (s * 94.) 0. 34.
            let pStern = v (s * 82.) 0. 118.
            slantedWindows b pTip pProw -68. 7.2 10 8 (7 + int s) paleGold true
            slantedWindows b pProw pMid -68. 7.2 10 15 (13 + int s) paleGold true
            slantedWindows b pMid pStern -68. 7.2 10 13 (27 + int s) paleGold true
            let eMid = pMid - pProw
            let lMid = Math.Sqrt(eMid.X * eMid.X + eMid.Z * eMid.Z)
            let dMid = v (eMid.X / lMid) 0. (eMid.Z / lMid)
            let rawMidN = v (-dMid.Z) 0. dMid.X
            let nMid = if rawMidN.X * s >= 0. then rawMidN else -rawMidN
            for t in [ 0.25; 0.52; 0.78 ] do
                let ap = Vec3.lerp pProw pMid t
                archOpening b (v ap.X -80. ap.Z + nMid * 0.4) nMid 10. 12. 9. 4.0 6 klinkerDark paleGold darkPane
            shield b (Vec3.lerp pMid pStern 0.45 + v 0. -26. 0. + nMid * 1.4) (dMid * 14.) (Vec3.unitY * 18.) nMid
        facadeWindows b (v 0. -68. 118.6) Vec3.unitZ 128. 7.2 10 18 41 paleGold true
        // Auskragende goldene Plaza-Plattform (Unterseite des offenen Durchflugs)
        shell b [| hull -130. 24. 16. 24.
                   hull -74. 78. 16. 24.
                   hull 34. 102. 16. 24.
                   hull 122. 90. 16. 24. |] paleGold chalk slateDark seamDark
        // Perimeter-Glasbalustrade mit Goldhandlauf entlang der Plaza (Mitte bleibt frei!)
        for s in sides do
            let pts = [| v (s * 24.) 28. -128.; v (s * 76.) 28. -73.; v (s * 100.) 28. 34.; v (s * 88.) 28. 120. |]
            for i in 0 .. pts.Length - 2 do
                let a, c = pts.[i], pts.[i + 1]
                beam b a c 0.65 goldMetal
                beam b (a - v 0. 2. 0.) (c - v 0. 2. 0.) 1.4 crystalGlass
        // Flacher Heck-Atriumkragen zur Fassung der Plaza (lässt x ∈ [-52, 52], y ∈ [26, 90] offen)
        for s in sides do
            b.Box (v (s * 68.) 35. 104., v 16. 11. 12., chalk)
            b.Box (v (s * 68.) 47. 104., v 17.5 1.2 13.5, paleGold)
        // Vier skulptierte, nach oben auffächernde Ecksäulen — Mitte bleibt frei durchfliegbar!
        for x, z in [ -64., -42.; 64., -42.; -72., 78.; 72., 78. ] do
            let sx = if x < 0. then -1. else 1.
            let sz = if z < 0. then -1. else 1.
            CivilStations.tower b x z [| 22., 10.5; 27., 9.2; 33., 7.2 |] granite
            CivilStations.cylinder b x z 26. 28.5 9.8 beatenGold
            CivilStations.tower b x z [| 33., 7.0; 78., 6.6; 88., 9.6; 95., 12.6 |] chalk
            CivilStations.cylinder b x z 91. 95.5 13.0 paleGold
            for k in 0 .. 7 do
                let a = float k * tau / 8.0
                let ca, sa = cos a, sin a
                beam b (v (x + ca * 6.8) 32. (z + sa * 6.8)) (v (x + ca * 6.4) 79. (z + sa * 6.4)) 0.72 goldMetal
            // Geschwungene Fächergewölbe-Rippen in die Kronen-Decke
            beam b (v (x - sx * 4.) 74. z) (v (x - sx * 18.) 92. z) 1.5 chalk
            beam b (v (x - sx * 4.) 74. (z - sz * 2.)) (v (x - sx * 15.) 92. (z - sz * 15.)) 1.25 goldMetal
            beam b (v x 74. (z - sz * 4.)) (v x 92. (z - sz * 18.)) 1.5 chalk
        // Skulptiertes vergoldetes Konzertsaal-Ovoid im Inneren der Glaskrone
        let ovoidProfile =
            [| 102., 18., 22.
               114., 38., 42.
               132., 48., 52.
               150., 44., 48.
               166., 32., 36.
               178., 16., 18. |]
        let ovoidRings =
            ovoidProfile |> Array.map (fun (y, rx, rz) ->
                ProceduralMeshes.ring (20, 0., 32., y, rx, rz)
                |> Array.map (fun p -> v p.X p.Z p.Y))
        b.Loft (ovoidRings, true, true, beatenGold)
        for k in 1 .. ovoidRings.Length - 2 do
            let ring = ovoidRings.[k]
            for i in 0 .. 19 do
                let j = (i + 1) % 20
                beam b ring.[i] ring.[j] 1.25 (if k % 2 = 0 then ivoryGlow else paleGold)
                if k < ovoidRings.Length - 2 && i % 2 = 0 then
                    beam b ring.[i] ovoidRings.[k + 1].[i] 0.95 goldMetal
        // Keilförmig verjüngte Platin-/Gold-Tragrippen der Elbphilharmonie-Wellenkrone
        let ptCrown u z = v (u * kaispitzeHalfW z) (kaispitzeWaveY u z) z
        let baseCrown u z = v (u * kaispitzeHalfW z) 92. z
        for ix in 0 .. 12 do
            let u = -1. + float ix * (2. / 12.0)
            for ir in 0 .. 7 do
                let z0 = -72. + float ir * 21.
                let z1 = z0 + 21.
                beam b (ptCrown u z0) (ptCrown u z1) 1.20 (if ix % 2 = 0 then goldMetal else keelSteel)
            if ix % 2 = 0 then
                for z in [ -72.; -24.; 28.; 96. ] do
                    beam b (baseCrown u z) (ptCrown u z) 1.0 keelSteel
        for ir in 0 .. 8 do
            let z = -72. + float ir * 21.
            for ix in 0 .. 11 do
                let u0 = -1. + float ix * (2. / 12.0)
                let u1 = u0 + (2. / 12.0)
                beam b (ptCrown u0 z) (ptCrown u1 z) 1.0 keelSteel
        for s in sides do
            for ir in 0 .. 15 do
                let z = -72. + float ir * (168. / 15.0)
                beam b (baseCrown s z) (ptCrown s z) 0.68 goldMetal
            for ir in 0 .. 7 do
                let z0 = -72. + float ir * 21.
                let z1 = z0 + 21.
                beam b (baseCrown s z0 + v 0. 0.5 0.) (baseCrown s z1 + v 0. 0.5 0.) 2.2 paleGold
        for z in [ -72.; 96. ] do
            for ix in 0 .. 15 do
                let u = -1. + float ix * (2. / 15.0)
                beam b (baseCrown u z) (ptCrown u z) 0.68 goldMetal
            beam b (baseCrown -1. z + v 0. 0.5 0.) (baseCrown 1. z + v 0. 0.5 0.) 2.2 paleGold)

    let private kaispitzeGlass = mesh (fun b ->
        let ptCrown u z = v (u * kaispitzeHalfW z) (kaispitzeWaveY u z) z
        let baseCrown u z = v (u * kaispitzeHalfW z) 92. z
        let cols = 24
        let rows = 12
        for ix in 0 .. cols - 1 do
            let u0 = -1. + float ix * (2. / float cols)
            let u1 = -1. + float (ix + 1) * (2. / float cols)
            for ir in 0 .. rows - 1 do
                let z0 = -72. + float ir * (168. / float rows)
                let z1 = -72. + float (ir + 1) * (168. / float rows)
                let p00 = ptCrown u0 z0
                let p10 = ptCrown u1 z0
                let p11 = ptCrown u1 z1
                let p01 = ptCrown u0 z1
                b.TriangleOutward (p00, p10, p11, v 0. 120. 12., crystalGlass)
                b.TriangleOutward (p00, p11, p01, v 0. 120. 12., crystalGlass)
        for s in sides do
            for ir in 0 .. rows - 1 do
                let z0 = -72. + float ir * (168. / float rows)
                let z1 = -72. + float (ir + 1) * (168. / float rows)
                b.PolygonOutward ([| baseCrown s z0; baseCrown s z1; ptCrown s z1; ptCrown s z0 |],
                                  v 0. 130. 12., crystalGlass)
        for z in [ -72.; 96. ] do
            for ix in 0 .. cols - 1 do
                let u0 = -1. + float ix * (2. / float cols)
                let u1 = -1. + float (ix + 1) * (2. / float cols)
                b.PolygonOutward ([| baseCrown u0 z; baseCrown u1 z; ptCrown u1 z; ptCrown u0 z |],
                                  v 0. 130. 12., crystalGlass))

    let private kaispitzePlazaRings = mesh (fun b ->
        for r in [ 22.; 40.; 56. ] do
            for i in 0 .. 23 do
                let a0 = float i * tau / 24.0
                let a1 = float (i + 1) * tau / 24.0
                beam b (v (cos a0 * r) 24.6 (sin a0 * r + 14.)) (v (cos a1 * r) 24.6 (sin a1 * r + 14.)) 0.65 paleGold
        for s in sides do
            for z in [ -56.; -12.; 34.; 78. ] do
                beam b (v (s * 66.) 24. z) (v (s * 66.) 31. z) 0.55 keelSteel
                b.Box (v (s * 66.) 31.8 z, v 1.1 1.1 1.1, ivoryGlow))

    let kaispitze =
        site "Kaispitze »Resonanzhalle«" "Offene Galerie · Echo-Brechung & Stauwasser-Akkord"
            NordermuendLayout.kaispitze 268.
            [| part kaispitzePlinth once
                   [| yield box 0. -32. 0. 84. 50. 112.
                      yield box 0. 136. 32. 44. 44. 44.
                      for x, z in [ -64., -42.; 64., -42.; -72., 78.; 72., 78. ] do
                          yield box x 58. z 7. 37. 7. |]
               { part kaispitzeGlass once [||] with Glazed = true }
               part kaispitzePlazaRings once [||] |]
            [| v -84. 200. -72.; v 84. 200. -72.; v -84. 206. 96.; v 84. 206. 96.; v 0. 22. -128. |]

    // -------------------------------------------------------------------------
    // 3. Binnenbecken & Alster-Arkaden (Seepark-Kronjuwel: tiefer orbitaler
    //    Schalenrumpf unter dem gesamten 1 km-Becken + 4 druckdichte Glasbrücken
    //    verbinden ALLE 4 Garteninseln mit Ring & Fontäne!)
    // -------------------------------------------------------------------------
    let private binnenKeel = mesh (fun b ->
        // Tiefer orbitaler Schalenrumpf als eigenes Mesh-Teil (hält Verts sauber unter 35k!)
        orbitalKeel b 0. 0. -24. 86. 118.
        for i in 0 .. 11 do
            let a = float i * tau / 12.0
            let pOuter = v (cos a * 448.) -24. (sin a * 448.)
            let pMid = v (cos a * 265.) -64. (sin a * 265.)
            let pHub = v (cos a * 96.) -96. (sin a * 96.)
            latticeTruss b pOuter pMid 6.5 5.2 4 1.15 keelSteel shellStone
            latticeTruss b pMid pHub 6.5 5.2 4 1.15 keelSteel patina
        for k in 0 .. 3 do
            let a = float k * (Math.PI * 0.5) + Math.PI * 0.25
            let dir = v (cos a) 0. (sin a)
            beam b (dir * 265. + v 0. -64. 0.) (dir * 265. + v 0. -10. 0.) 6.5 keelSteel)

    let private binnenRing = mesh (fun b ->
        let segs = 36
        let rOut = 492.
        let rIn = 406.
        let hedgeGreen = MeshColor.rgb 0.14 0.34 0.16
        for i in 0 .. segs - 1 do
            let a0 = float i * tau / float segs
            let a1 = float (i + 1) * tau / float segs
            let p a r y = v (cos a * r) y (sin a * r)
            b.Hexahedron ([| p a0 rIn -22.; p a1 rIn -22.; p a1 rOut -22.; p a0 rOut -22.
                             p a0 rIn 4.; p a1 rIn 4.; p a1 rOut 4.; p a0 rOut 4. |], chalk)
            b.Hexahedron ([| p a0 rIn 4.; p a1 rIn 4.; p a1 (rIn + 14.) 4.; p a0 (rIn + 14.) 4.
                             p a0 rIn 9.; p a1 rIn 9.; p a1 (rIn + 14.) 9.; p a0 (rIn + 14.) 9. |], paleGold)
            // Eingelegte dunkle Granit-Promenadenbänder & goldene Radialfugen gegen blanke Flächen
            b.Hexahedron ([| p a0 414. 4.0; p a1 414. 4.0; p a1 426. 4.0; p a0 426. 4.0
                             p a0 414. 4.8; p a1 414. 4.8; p a1 426. 4.8; p a0 426. 4.8 |], granite)
            b.Hexahedron ([| p a0 478. 4.0; p a1 478. 4.0; p a1 490. 4.0; p a0 490. 4.0
                             p a0 478. 4.8; p a1 478. 4.8; p a1 490. 4.8; p a0 490. 4.8 |], granite)
            beam b (p a0 421. 4.9) (p a0 489. 4.9) 0.55 paleGold
            beam b (p a0 (rIn + 2.) 12.2) (p a1 (rIn + 2.) 12.2) 0.72 shellStone
            if i % 3 = 0 then
                beam b (p a0 (rIn + 2.) 9.) (p a0 (rIn + 2.) 19.) 0.65 goldMetal
                b.Box (p a0 (rIn + 2.) 20., v 1.4 1.6 1.4, ivoryGlow)
            // 24 geschnittene Hecken-Pflanzbeete entlang der inneren Uferpromenade
            let am = (a0 + a1) * 0.5
            let deg = (am * 180.0 / Math.PI) % 360.0
            let nearBridge =
                [ 45.; 135.; 225.; 315. ] |> List.exists (fun ba -> abs (deg - ba) < 14.0)
            if not nearBridge then
                let da = (a1 - a0) * 0.34
                let q0, q1 = am - da, am + da
                b.Hexahedron ([| p q0 418. 4.5; p q1 418. 4.5; p q1 424. 4.5; p q0 424. 4.5
                                 p q0 418. 6.4; p q1 418. 6.4; p q1 424. 6.4; p q0 424. 6.4 |], granite)
                b.Hexahedron ([| p q0 418.8 6.4; p q1 418.8 6.4; p q1 423.2 6.4; p q0 423.2 6.4
                                 p q0 418.8 9.8; p q1 418.8 9.8; p q1 423.2 9.8; p q0 423.2 9.8 |], hedgeGreen)
                beam b (p q0 418. 6.6) (p q1 418. 6.6) 0.38 goldMetal
        // 4 radiale druckdichte Glasbrücken verbinden ALLE 4 Garteninseln mit Ring & Zentrum!
        for k in 0 .. 3 do
            let a = float k * (Math.PI * 0.5) + Math.PI * 0.25
            let dir = v (cos a) 0. (sin a)
            pressurizedBridge b (dir * 52. + v 0. 0. 0.) (dir * 222. + v 0. 0. 0.) 5.2
            pressurizedBridge b (dir * 308. + v 0. 0. 0.) (dir * 408. + v 0. 0. 0.) 5.2
        // Spiegelbecken-Grund & spiegelglatte Wasserfläche
        let poolBase =
            [| for i in 0 .. segs - 1 ->
                   let a = float i * tau / float segs
                   v (cos a * (rIn + 6.)) -24. (sin a * (rIn + 6.)) |]
        b.PolygonOutward (poolBase, v 0. -80. 0., slateDark)
        let waterSurface =
            [| for i in 0 .. segs - 1 ->
                   let a = float i * tau / float segs
                   v (cos a * (rIn + 4.)) -8. (sin a * (rIn + 4.)) |]
        b.PolygonOutward (waterSurface, v 0. -40. 0., waterGlass)
        // Monumentale Alster-Fontäne im Zentrum mit 8 parabolischen Wasser-/Lichtbögen
        CivilStations.tower b 0. 0. [| -24., 62.; -6., 56.; 2., 50.; 10., 40.; 16., 28. |] chalk
        CivilStations.cylinder b 0. 0. 15. 18. 30. paleGold
        CivilStations.tower b 0. 0. [| 18., 22.; 48., 11.; 74., 8. |] shellStone
        for i in 0 .. 7 do
            let a = float i * (tau / 8.0)
            let p r y = v (cos a * r) y (sin a * r)
            beam b (p 36. 12.) (p 16. 44.) 1.4 goldMetal
            b.Box (p 39. 14., v 1.8 1.8 1.8, iceGlow)
            let arcSegs = 6
            for j in 0 .. arcSegs - 1 do
                let t0 = float j / float arcSegs
                let t1 = float (j + 1) / float arcSegs
                let r0 = 10. + t0 * 36.
                let r1 = 10. + t1 * 36.
                let y0 = 74. + 18. * t0 - 88. * (t0 * t0)
                let y1 = 74. + 18. * t1 - 88. * (t1 * t1)
                beam b (p r0 y0) (p r1 y1) 0.72 iceGlow
        CivilStations.cylinder b 0. 0. 72. 86. 12. iceGlow
        b.Box (v 0. 90. 0., v 4.5 5.5 4.5, goldMetal))

    let private alsterPalace = mesh (fun b ->
        // Klassisches Alster-Arkaden-Palais mit Seepark-Loggien, Andockstutzen & Solarflügel
        b.Box (v 0. 28. 0., v 26. 26. 72., chalk)
        b.Box (v 0. 55. 0., v 29. 3.2 75., paleGold)
        b.Box (v 0. 2. 0., v 28. 3.2 74., shellStone)
        for j in -2 .. 2 do
            let z = float j * 25.
            archOpening b (v -26.4 4. z) (-Vec3.unitX) 8.4 10. 7.0 4.0 6 chalk paleGold warmGlass
        steppedLoggia b (v -26.5 24. 0.) (-Vec3.unitX) 132. 0. 6 4.8 51 patina
        steppedLoggia b (v 26.5 6. 0.) Vec3.unitX 132. 0. 8 5.6 63 paleGold
        // Patiniertes Mansarddach mit First-Kugeln
        let roof0 = [| v -27. 57. -73.; v 27. 57. -73.; v 27. 57. 73.; v -27. 57. 73. |]
        let roof1 = [| v -18. 72. -62.; v 18. 72. -62.; v 18. 72. 62.; v -18. 72. 62. |]
        b.Loft ([| roof0; roof1 |], true, true, patina)
        for z in [ -60.; 0.; 60. ] do
            b.Box (v 0. 74. z, v 2.8 3.2 2.8, goldMetal)
        // Äußerer Andockstutzen & kompakter Solarflügel (bleibt innerhalb Radius 535!)
        IndustryMeshes.socket b (v 27. -6. 0.) Vec3.unitX 5.8 paleGold panes
        shield b (v 27.8 34. 0.) (Vec3.unitZ * 12.) (Vec3.unitY * 14.) Vec3.unitX
        solarWing b (v 26. 18. 52.) Vec3.unitX 34. 16.)

    let private alsterPalaceCopies =
        Array.init 12 (fun i ->
            let a = float i * tau / 12.0
            frame (v (cos a * 450.) 0. (sin a * 450.)) (-a))

    let private islandPlinth = mesh (fun b ->
        // Verankerter Insel-Unterbau mit Versorgungskiel bis in die Tragrippen (y = -66)
        orbitalKeel b 0. 0. -10. 48. 42.
        CivilStations.tower b 0. 0. [| -10., 46.; -2., 44.; 4., 42.5 |] chalk
        CivilStations.cylinder b 0. 0. 2.5 4.2 43.2 paleGold
        for i in 0 .. 11 do
            let a = float i * (tau / 12.0)
            b.Box (v (cos a * 43.5) 5.5 (sin a * 43.5), v 1.4 2.2 1.4, shellStone))

    let private islandCopies =
        Array.init 4 (fun k ->
            let a = float k * (Math.PI * 0.5) + Math.PI * 0.25
            frame (v (cos a * 265.) 0. (sin a * 265.)) a)

    let private parkCopies =
        Array.init 4 (fun k ->
            let a = float k * (Math.PI * 0.5) + Math.PI * 0.25
            frame (v (cos a * 265.) 4.0 (sin a * 265.)) (a + 0.5 * float k))

    let binnenbecken =
        site "Binnenbecken & Alster-Arkaden" "Oberstrom · Spiegel-Stille & Hafen-Etikette"
            NordermuendLayout.binnenbecken 535.
            [| part binnenRing once
                   [| box 0. -16. 0. 380. 8. 380.
                      box 0. 36. 0. 48. 44. 48. |]
               part binnenKeel once [||]
               part alsterPalace alsterPalaceCopies
                   [| box 0. 28. 0. 30. 28. 74. |]
               part islandPlinth islandCopies [||]
               part (HabitatParks.build 39.) parkCopies [||]
               part (canopyDome 41. 0.92 false keelSteel goldMetal) parkCopies [||]
               { part (canopyDome 41. 0.92 true keelSteel goldMetal) parkCopies [||] with Glazed = true } |]
            [| yield v 0. 94. 0.
               for i in 0 .. 11 do
                   let a = float i * tau / 12.0
                   yield v (cos a * 450.) 76. (sin a * 450.) |]

    // -------------------------------------------------------------------------
    // 4. Kontorhaus »Kontor Eins« (Chilehaus-Schiffsbug auf tiefem Kiel +
    //    durchgehende Zeremonial-Viadukt-Trasse trägt ALLE 3 Salut-Ringe!)
    // -------------------------------------------------------------------------
    let private kontorMonolith = mesh (fun b ->
        // Tiefer orbitaler Fundamentkiel & seitliche Solarflügel
        hullKeel b 0. 16. -95. 52. 76. 118.
        for s in sides do
            solarWing b (v (s * 76.) -116. 20.) (Vec3.unitX * s) 64. 28.
        for level in 0 .. 6 do
            let h = 30.
            let y0 = -95. + float level * h
            let w = 90. - float level * 9.5
            let len = 148. - float level * 12.5
            let hull z hw lo hi = rib 0. z hw lo hi
            shell b [| hull (-len) (w * 0.12) y0 (y0 + h)
                       hull (-len * 0.50) (w * 0.68) y0 (y0 + h)
                       hull (len * 0.25) w y0 (y0 + h)
                       hull len (w * 0.84) y0 (y0 + h) |] klinkerDark klinker klinker slateDark
            // Verjüngtes Schiffsbug-Kranzgesims exakt bündig zum 4-Punkt-Umriss (keine überstehenden Ecken!)
            shell b [| hull (-len - 1.8) (w * 0.13 + 1.2) (y0 + h - 1.8) (y0 + h + 0.5)
                       hull (-len * 0.50) (w * 0.68 + 1.8) (y0 + h - 1.8) (y0 + h + 0.5)
                       hull (len * 0.25) (w + 1.8) (y0 + h - 1.8) (y0 + h + 0.5)
                       hull (len + 1.6) (w * 0.84 + 1.6) (y0 + h - 1.8) (y0 + h + 0.5) |] paleGold chalk paleGold beatenGold
            if level >= 1 then
                for s in sides do
                    let pTip = v (s * w * 0.12) 0. (-len)
                    let pProw = v (s * w * 0.68) 0. (-len * 0.50)
                    let pMid = v (s * w) 0. (len * 0.25)
                    let pStern = v (s * w * 0.84) 0. len
                    slantedWindows b pTip pProw (y0 + 5.5) 7.8 3 (max 5 (int (len * 0.07))) (level * 7 + int s) paleGold false
                    slantedWindows b pProw pMid (y0 + 5.5) 7.8 3 (max 7 (int (len * 0.10))) (level * 11 + int s) paleGold false
                    slantedWindows b pMid pStern (y0 + 5.5) 7.8 3 (max 5 (int (len * 0.08))) (level * 19 + int s) paleGold false
                    for pa, pb, ts in [ pTip, pProw, [ 0.25; 0.5; 0.75; 1.0 ]
                                        pProw, pMid, [ 0.2; 0.4; 0.6; 0.8; 1.0 ]
                                        pMid, pStern, [ 0.25; 0.5; 0.75; 1.0 ] ] do
                        let e = pb - pa
                        let le = Math.Sqrt(e.X * e.X + e.Z * e.Z)
                        let rn = v (-e.Z / le) 0. (e.X / le)
                        let outN = if rn.X * s >= 0. then rn else -rn
                        for t in ts do
                            let fp = Vec3.lerp pa pb t
                            beam b (v fp.X y0 fp.Z + outN * 0.9) (v fp.X (y0 + h) fp.Z + outN * 0.9) 1.55 klinker
                            beam b (v fp.X y0 fp.Z + outN * 2.0) (v fp.X (y0 + h) fp.Z + outN * 2.0) 0.68 goldMetal
            else
                for s in sides do
                    let pTip = v (s * w * 0.12) 0. (-len)
                    let pProw = v (s * w * 0.68) 0. (-len * 0.50)
                    let pMid = v (s * w) 0. (len * 0.25)
                    for pa, pb, ts in [ pTip, pProw, [ 0.30; 0.65 ]
                                        pProw, pMid, [ 0.2; 0.4; 0.6; 0.8 ] ] do
                        let e = pb - pa
                        let le = Math.Sqrt(e.X * e.X + e.Z * e.Z)
                        let rn = v (-e.Z / le) 0. (e.X / le)
                        let outN = if rn.X * s >= 0. then rn else -rn
                        for t in ts do
                            let ap = Vec3.lerp pa pb t
                            archOpening b (v ap.X (y0 + 1.0) ap.Z + outN * 0.4) outN 10. 12. 8.5 4.0 6 klinkerDark paleGold warmGlass
        // Scharfe Gold-Schiffsspitze am Bug (-Z)
        beam b (v 0. -95. -148.) (v 0. 115. -74.) 3.8 paleGold
        shield b (v 0. 16. -118.) (Vec3.unitX * 16.) (Vec3.unitY * 20.) (-Vec3.unitZ)
        // Verkleidete Zeremonial-Viadukt-Trasse in AETHER-Dunkel/Elfenbein trägt ALLE 3 Salut-Ringe!
        let r0 = NordermuendLayout.kontorRings.[0] - NordermuendLayout.kontorEins
        let r1 = NordermuendLayout.kontorRings.[1] - NordermuendLayout.kontorEins
        let r2 = NordermuendLayout.kontorRings.[2] - NordermuendLayout.kontorEins
        let spineStart = v 0. -88. 102.
        let p2 = r2 + v 0. -48. 0.
        let p1 = r1 + v 0. -48. 0.
        let p0 = r0 + v 0. -48. 0.
        let deckSpans = [| spineStart, p2; p2, p1; p1, p0 |]
        for a, c in deckSpans do
            let dir = Vec3.normalize (c - a)
            let right = Vec3.normalize (Vec3.cross dir Vec3.up)
            // Solides dunkles AETHER-Viaduktdeck + Elfenbein-Untergurt + goldene Leitschienen
            beam b a c 6.5 slateDark
            beam b (a - v 0. 5.5 0.) (c - v 0. 5.5 0.) 4.2 chalk
            for s in sides do
                beam b (a + right * (s * 7.5) + v 0. 1.2 0.) (c + right * (s * 7.5) + v 0. 1.2 0.) 0.95 goldMetal
            for k in 1 .. 4 do
                let lp = Vec3.lerp a c (float k / 5.0)
                b.Box (lp + v 0. 6.8 0., v 1.4 0.7 1.4, ivoryGlow)
        for rp, pb in [ r0, p0; r1, p1; r2, p2 ] do
            // Skulptierte Zwillings-Bogenwiegen halten jeden Salut-Ring fest — Durchflug bleibt 100 % frei!
            b.Box (pb - v 0. 2. 0., v 12. 4.5 12., chalk)
            for s in sides do
                let foot = pb + v (s * 7.5) 2. (-s * 6.0)
                let knee = rp + v (s * 24.) -18. (-s * 20.)
                let grip = rp + v (s * 22.) -25. (-s * 18.)
                beam b foot knee 3.0 chalk
                beam b knee grip 2.4 keelSteel
                beam b (foot + v 0. 1.5 0.) (grip + v 0. 1.5 0.) 0.75 goldMetal
        // Violetter Tresor-Aufbau & feste Achse für die rotierende Astrolabium-Krone
        b.Box (v 0. 132. 12., v 18. 18. 58., slateDark)
        b.Box (v 0. 136. 12., v 19.5 3.6 60., violet)
        CivilStations.tower b 0. 12. [| 150., 16.; 188., 4.2; 208., 1.2 |] beatenGold)

    let private saluteRing = mesh (fun b ->
        let segs = 24
        let r = 34.
        let p a rr = v (cos a * rr * 0.76) (sin a * rr) (cos a * rr * 0.64)
        for k in 0 .. segs - 1 do
            let a0 = float k * tau / float segs
            let a1 = float (k + 1) * tau / float segs
            beam b (p a0 r) (p a1 r) 2.2 chalk
            beam b (p a0 (r - 2.6)) (p a1 (r - 2.6)) 1.05 slateDark
            beam b (p a0 (r + 3.8)) (p a1 (r + 3.8)) 1.0 paleGold
            if k % 3 = 0 then
                beam b (p a0 (r - 3.0)) (p a0 (r + 5.6)) 1.25 beatenGold
                beam b (p a0 (r + 1.8) + v 0. 0. -3.2) (p a0 (r + 1.8) + v 0. 0. 3.2) 1.1 shellStone
                b.Box (p a0 (r - 3.2), v 2.2 2.2 2.2, if k % 6 = 0 then ivoryGlow else violet))

    let private kontorRingCopies =
        NordermuendLayout.kontorRings
        |> Array.map (fun rw -> frame (rw - NordermuendLayout.kontorEins) 0.)

    let private vaultCrown = mesh (fun b ->
        let segs = 24
        for r, yOff, col in [ 24., 0., goldMetal; 18., 8., violet; 28., -6., chalk ] do
            for k in 0 .. segs - 1 do
                let a0 = float k * tau / float segs
                let a1 = float (k + 1) * tau / float segs
                beam b (v (cos a0 * r) yOff (sin a0 * r)) (v (cos a1 * r) yOff (sin a1 * r)) 1.1 col
        // Radiale Speichen verankern die Krone direkt an der zentralen Turmachse (r = 0)
        for k in 0 .. 5 do
            let a = float k * tau / 6.0
            beam b (v (cos a * 18.) 8. (sin a * 18.)) (v (cos a * 28.) -6. (sin a * 28.)) 0.95 goldMetal
            beam b (v 0. 0. 0.) (v (cos a * 24.) 0. (sin a * 24.)) 0.85 keelSteel
        CivilStations.cylinder b 0. 0. -10. 10. 9.0 paleGold)

    let kontorEins =
        site "Kontorhaus »Kontor Eins«" "Drei-Stempel-Passage · Akkreditierung & Platin-Grundbuch"
            NordermuendLayout.kontorEins 580.
            [| part kontorMonolith once [| box 0. 10. 12. 72. 112. 126. |]
               part saluteRing kontorRingCopies [||]
               { part vaultCrown [| frame (v 0. 166. 12.) 0. |] [||] with Motion = CivilStations.Spin 0.22 } |]
            [| v 0. 210. 12.; v -360. 28. 340.; v -210. 53. 215.; v -70. 78. 95. |]

    // -------------------------------------------------------------------------
    // 5. Seilerbahn (EIN durchgehendes orbitales Trossenkanal-Deck mit Kiel,
    //    2 Eingangsportalen & 14 Treppengiebel-Speichern!)
    // -------------------------------------------------------------------------
    let private seilerWarehouse = mesh (fun b ->
        b.Box (v 0. 0. 0., v 25. 56. 36., klinker)
        b.Box (v 0. -57. 0., v 26.5 3.5 37.5, granite)
        b.Box (v 0. 57. 0., v 27. 2.5 38., paleGold)
        let r0 = [| v -26. 58. -37.; v 26. 58. -37.; v 26. 58. 37.; v -26. 58. 37. |]
        let r1 = [| v -26. 74. -4.; v 26. 74. -4.; v 26. 74. 4.; v -26. 74. 4. |]
        b.Loft ([| r0; r1 |], true, true, patina)
        facadeWindows b (v 25.4 -40. 0.) Vec3.unitX 60. 9.5 9 10 19 paleGold true
        facadeWindows b (v -25.4 -40. 0.) (-Vec3.unitX) 60. 9.5 9 10 29 paleGold false
        steppedGable b (v 25.2 56. 0.) Vec3.unitX 30. 22. 5 klinker paleGold true
        b.Box (v 26.0 -38. 0., v 1.4 10. 8.0, slateDark)
        b.Box (v 26.6 -38. 0., v 0.6 8.5 6.5, sodium))

    let private seilerCopies =
        [| for s in sides do
               for i in -3 .. 3 do
                   let yaw = if s < 0. then 0. else Math.PI
                   yield frame (v (s * 82.) 0. (float i * 86.)) yaw |]

    let private seilerBridges = mesh (fun b ->
        // EIN durchgehendes orbitales Trägerdeck mit tiefem Kiel trägt BEIDE Speicherreihen!
        b.Box (v 0. -58. 0., v 108. 4.5 296., granite)
        hullKeel b 0. 0. -62. 36. 106. 286.
        // Monumentale Eingangsportale an beiden Kanalenden (z = ±292, Mitte frei!)
        for sz in sides do
            let z = sz * 292.
            for sx in sides do
                b.Box (v (sx * 56.) 0. z, v 10. 60. 8., klinkerDark)
            latticeTruss b (v -56. 52. z) (v 56. 52. z) 6.5 5.2 6 1.2 keelSteel paleGold
            shield b (v 0. 52. (z + sz * 7.5)) (Vec3.unitX * 14.) (Vec3.unitY * 10.) (Vec3.unitZ * sz)
            solarWing b (v 108. -46. (sz * 160.)) Vec3.unitX 48. 22.
            solarWing b (v -108. -46. (sz * 160.)) (-Vec3.unitX) 48. 22.
        for z in [ -240.; -120.; 0.; 120.; 240. ] do
            latticeTruss b (v -56. 38. z) (v 56. 38. z) 3.8 3.6 8 0.72 keelSteel paleGold
            beam b (v -56. -26. z) (v 56. -26. z) 1.3 beatenGold
            b.Box (v 0. 34. z, v 3.2 2.0 3.2, sodium)
        for s in sides do
            b.Box (v (s * 48.) -34. 0., v 5.5 6. 294., chalk)
            let segs = 14
            for k in 0 .. segs - 1 do
                let z0 = -280. + float k * (560. / float segs)
                let z1 = z0 + 560. / float segs
                let sag z = 26. - 12. * (1.0 - (z / 280.) ** 2.0)
                beam b (v (s * 26.) (sag z0) z0) (v (s * 26.) (sag z1) z1) 1.2 goldMetal
            // Feste Windenhäuser verankern alle Trossen an den Kaikanten
            for z in [ -240.; -80.; 80.; 240. ] do
                CivilStations.cylinder b (s * 50.) z -34. -18. 4.8 slateDark
                beam b (v (s * 50.) -18. z) (v (s * 26.) (26. - 12. * (1.0 - (z / 280.) ** 2.0)) z) 0.9 keelSteel)

    let seilerbahn =
        site "Seilerbahn" "Trossenkanal · Schutz vor Zollscans & Schleppseil"
            NordermuendLayout.seilerbahn 370.
            [| part seilerWarehouse seilerCopies
                   [| box 0. 0. 0. 27. 70. 38. |]
               part seilerBridges once [||] |]
            [| v 0. 42. -240.; v 0. 42. 0.; v 0. 42. 240. |]

    let all : CivilStations.Site[] =
        [| kronwerkArkaden; kaispitze; binnenbecken; kontorEins; seilerbahn |]
