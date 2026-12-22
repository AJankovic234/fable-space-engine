namespace SpaceEngine

// =====================================================================================
//  XenoKit.fs  -  Werkzeug für die gewachsenen Rümpfe der Schen
//
//  Alle Formen sind Flächen über zwei Parametern: Schuppen, Sehnen, Hörner, Drehteile.
//  Gebaut wird die Steuerbordseite, `Pen.Side` spiegelt sie nach Backbord. Die Farben
//  des Panzers bringt jedes Schiff als `Coat` mit.
// =====================================================================================

open System

module XenoKit =
    let v x y z = Vec3(x, y, z)
    let sides = [| -1.0; 1.0 |]
    let tau = Math.PI * 2.0
    let rad degrees = degrees * Math.PI / 180.0
    let mix (a: float) (c: float) (t: float) = a + (c - a) * t
    let clamp01 (t: float) = max 0.0 (min 1.0 t)
    let smooth (a: float) (c: float) (x: float) =
        let t = clamp01 ((x - a) / (c - a))
        t * t * (3.0 - 2.0 * t)
    /// Glockenkurve um `c` mit der Breite `w`.
    let bump (c: float) (w: float) (x: float) =
        let d = (x - c) / w
        exp (-(d * d))

    let hash (x: float) (y: float) (z: float) =
        let s = sin (x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453
        s - floor s

    /// Weiches Rauschen 0..1. Beide Schiffsseiten lesen denselben Wert.
    let noise (p: Vec3) =
        let x, y, z = abs p.X, p.Y, p.Z
        let i, j, k = floor x, floor y, floor z
        let f, g, h = x - i, y - j, z - k
        let ease t = t * t * (3.0 - 2.0 * t)
        let f, g, h = ease f, ease g, ease h
        let row j k = mix (hash i j k) (hash (i + 1.0) j k) f
        mix (mix (row j k) (row (j + 1.0) k) g) (mix (row j (k + 1.0)) (row (j + 1.0) (k + 1.0)) g) h

    let dark = MeshColor.rubber 0.016 0.012 0.014
    let sinew shade = MeshColor.rubber (0.150 * shade) (0.058 * shade) (0.044 * shade)
    let gunmetal = MeshColor.metal 0.150 0.122 0.100
    let burnished = MeshColor.metal 0.270 0.205 0.150
    let iron = MeshColor.metal 0.058 0.050 0.048

    // ---------------------------------------------------------------------------------
    //  Werkzeug
    // ---------------------------------------------------------------------------------

    /// Hautfarben einer Art: Panzer, abgewetzter Saum (beide mit Helligkeit und Ort) und Zeichen.
    type Coat = { Shell: float -> Vec3 -> MeshColor; Hem: float -> Vec3 -> MeshColor; Glyph: MeshColor }

    /// `grown` liefert den Grundton des Panzers an einem Ort, `worn` ist die blank gewetzte Kante.
    let coat (grown: Vec3 -> Vec3) (worn: Vec3) glyph =
        { Shell = fun shade p ->
            let c = grown p * (shade * (0.84 + 0.32 * noise (p * 5.7)))
            MeshColor.chitin c.X c.Y c.Z
          Hem = fun shade p ->
            let c = Vec3.lerp (grown p) worn (0.30 + 0.42 * noise (p * 4.1)) * shade
            MeshColor.chitin c.X c.Y c.Z
          Glyph = glyph }

    type Pen = { B: MeshBuilder; Parts: RoundParts; Side: float; Coat: Coat }

    let round (pen: Pen) draw = pen.Parts.Add(pen.B, draw)

    /// Dreieck mit Farbe je Ecke; `outside` legt die Vorderseite fest.
    let tri (pen: Pen) (p: Vec3) (q: Vec3) (r: Vec3) cp cq cr (outside: Vec3) =
        let m (a: Vec3) = Vec3(a.X * pen.Side, a.Y, a.Z)
        let p, q, r, d = m p, m q, m r, m outside
        if Vec3.dot (Vec3.cross (q - p) (r - p)) d >= 0.0 then pen.B.TriangleColors(p, q, r, cp, cq, cr)
        else pen.B.TriangleColors(p, r, q, cp, cr, cq)

    let quad pen p0 p1 p2 p3 color outside =
        tri pen p0 p1 p2 color color color outside
        tri pen p0 p2 p3 color color color outside

    /// Fläche über einem Punktgitter; `outside i j m` nennt je Viereck die Außenrichtung.
    let sheet pen (grid: Vec3[][]) (tones: MeshColor[][]) (outside: int -> int -> Vec3 -> Vec3) =
        for i in 0 .. grid.Length - 2 do
            let a, c = grid.[i], grid.[i + 1]
            let ta, tc = tones.[i], tones.[i + 1]
            for j in 0 .. a.Length - 2 do
                let dir = outside i j ((a.[j] + a.[j + 1] + c.[j] + c.[j + 1]) * 0.25)
                tri pen a.[j] a.[j + 1] c.[j + 1] ta.[j] ta.[j + 1] tc.[j + 1] dir
                tri pen a.[j] c.[j + 1] c.[j] ta.[j] tc.[j + 1] tc.[j] dir

    /// Weiche Kurve durch sortierte Stützstellen, Steigung aus den Nachbarn.
    let curve (keys: (float * float)[]) (x: float) =
        let last = keys.Length - 1
        let x = max (fst keys.[0]) (min (fst keys.[last]) x)
        let mutable i = 0
        while i < last - 1 && x > fst keys.[i + 1] do i <- i + 1
        let x0, y0 = keys.[i]
        let x1, y1 = keys.[i + 1]
        let slope a c = (snd keys.[c] - snd keys.[a]) / (fst keys.[c] - fst keys.[a])
        let m0 = if i = 0 then slope 0 1 else slope (i - 1) (i + 1)
        let m1 = if i + 1 = last then slope i (i + 1) else slope i (i + 2)
        let h = x1 - x0
        let t = (x - x0) / h
        let t2 = t * t
        let t3 = t2 * t
        y0 * (2.0 * t3 - 3.0 * t2 + 1.0) + m0 * h * (t3 - 2.0 * t2 + t) + y1 * (3.0 * t2 - 2.0 * t3) + m1 * h * (t3 - t2)

    /// Catmull-Rom durch gleichmäßig verteilte Punkte, t läuft von 0 bis 1.
    let spline (pts: Vec3[]) (t: float) =
        let last = pts.Length - 1
        let x = clamp01 t * float last
        let i = min (last - 1) (int (floor x))
        let f = x - float i
        let p1, p2 = pts.[i], pts.[i + 1]
        let p0 = if i = 0 then p1 * 2.0 - p2 else pts.[i - 1]
        let p3 = if i + 2 > last then p2 * 2.0 - p1 else pts.[i + 2]
        (p1 * 2.0 + (p2 - p0) * f + (p0 * 2.0 - p1 * 5.0 + p2 * 4.0 - p3) * (f * f)
         + (p1 * 3.0 - p0 - p2 * 3.0 + p3) * (f * f * f)) * 0.5

    /// Schlauch entlang einer Mittellinie, gebaut werden die Umfangsspalten `first..last` von n.
    /// `size` nennt die Halbachsen quer und hoch, `tone t k p` die Farbe an der Stelle t (0..1).
    let strand pen n first last steps (centre: float -> Vec3) (reference: Vec3) (size: float -> float * float)
                       (tone: float -> int -> Vec3 -> MeshColor) capStart capEnd =
        let at = Array.init (steps + 1) (fun i -> centre (float i / float steps))
        let grid =
            Array.init (steps + 1) (fun i ->
                let axis = Vec3.normalize (at.[min steps (i + 1)] - at.[max 0 (i - 1)])
                let side = Vec3.normalize (Vec3.cross axis reference)
                let up = Vec3.cross side axis
                let rx, ry = size (float i / float steps)
                Array.init (last - first + 1) (fun k ->
                    let a = tau * (float ((first + k + n) % n) + 0.5) / float n
                    at.[i] + side * (cos a * rx) + up * (sin a * ry)))
        let tones = grid |> Array.mapi (fun i ring -> ring |> Array.mapi (fun k p -> tone (float i / float steps) ((first + k + n) % n) p))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m -> m - (at.[i] + at.[i + 1]) * 0.5)
            let cap i (dir: Vec3) =
                for k in 1 .. n - 2 do
                    tri pen grid.[i].[0] grid.[i].[k] grid.[i].[k + 1] tones.[i].[0] tones.[i].[k] tones.[i].[k + 1] dir
            if capStart then cap 0 (at.[0] - at.[1])
            if capEnd then cap steps (at.[steps] - at.[steps - 1]))

    let limb pen n steps centre reference size tone capStart capEnd =
        strand pen n 0 n steps centre reference size tone capStart capEnd

    let flat color = fun (_: float) (_: int) (_: Vec3) -> color

    /// Gerader Rundstab.
    let rod pen n (a: Vec3) (c: Vec3) radius color =
        let axis = Vec3.normalize (c - a)
        limb pen n 1 (Vec3.lerp a c) (if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY) (fun _ -> radius, radius) (flat color) true true

    /// Drehteil um die Längsachse durch `c`: Profil aus (Abstand in Z, Halbmesser) und Farbe je Stufe.
    let turned pen n (c: Vec3) (profile: (float * float)[]) (tone: int -> MeshColor) inward =
        let ring (dz, r) =
            Array.init (n + 1) (fun k ->
                let a = tau * float (k % n) / float n
                v (c.X + cos a * r) (c.Y + sin a * r) (c.Z + dz))
        round pen (fun () ->
            for i in 0 .. profile.Length - 2 do
                let grid = [| ring profile.[i]; ring profile.[i + 1] |]
                let color = tone i
                sheet pen grid (grid |> Array.map (Array.map (fun _ -> color))) (fun _ _ m ->
                    let radial = v (m.X - c.X) (m.Y - c.Y) 0.0
                    let step = snd profile.[i + 1] - snd profile.[i]
                    let along = fst profile.[i + 1] - fst profile.[i]
                    // Stufen quer zur Achse zeigen dorthin, wo der Halbmesser abnimmt.
                    let face = Vec3.normalize radial * abs along + Vec3.unitZ * (-step * float (sign (along + 1e-9)))
                    if inward then -face else face))

    let disc pen n (c: Vec3) r color (dir: Vec3) =
        let at k = v (c.X + cos (tau * float k / float n) * r) (c.Y + sin (tau * float k / float n) * r) c.Z
        for k in 0 .. n - 1 do tri pen c (at k) (at (k + 1)) color color color dir

    /// Glühendes Inneres einer Düse: `profile` läuft vom Rand nach innen, die Farbe geht
    /// stufenlos vom satten Rand (`deep`) in den weißen Kern über.
    let bell pen n (c: Vec3) (profile: (float * float)[]) (deep: Vec3) (hot: Vec3) =
        let last = profile.Length - 1
        let tones =
            Array.init (last + 1) (fun i ->
                let t = float i / float last
                let color = Vec3.lerp (deep * 0.35) hot (t * t * 0.55 + 0.45 * t)
                Array.create (n + 1) (MeshColor.glow color.X color.Y color.Z 1.0))
        let grid = profile |> Array.map (fun (dz, r) -> Array.init (n + 1) (fun k -> (let a = tau * float (k % n) / float n in v (c.X + cos a * r) (c.Y + sin a * r) (c.Z + dz))))
        round pen (fun () -> sheet pen grid tones (fun _ _ m -> v (c.X - m.X) (c.Y - m.Y) (0.3 * snd profile.[0])))
        let heart = v c.X c.Y (c.Z + fst profile.[last])
        for k in 0 .. n - 1 do
            tri pen heart grid.[last].[k] grid.[last].[k + 1] (MeshColor.glow 1.0 0.97 0.95 1.0) tones.[last].[k] tones.[last].[k + 1] Vec3.unitZ

    /// Quader zwischen zwei Rechtecken in beliebiger Lage.
    let block pen (centre: Vec3) (u: Vec3) (w: Vec3) (d: Vec3) color =
        let at a c e = centre + u * a + w * c + d * e
        for s in sides do
            quad pen (at s -1.0 -1.0) (at s 1.0 -1.0) (at s 1.0 1.0) (at s -1.0 1.0) color (u * s)
            quad pen (at -1.0 s -1.0) (at 1.0 s -1.0) (at 1.0 s 1.0) (at -1.0 s 1.0) color (w * s)
            quad pen (at -1.0 -1.0 s) (at 1.0 -1.0 s) (at 1.0 1.0 s) (at -1.0 1.0 s) color (d * s)

    /// Gitterstufen 0..1 mit einem schmalen Saum an beiden Enden.
    let stops n =
        Array.init (n + 1) (fun i ->
            if i = 0 then 0.0
            elif i = n then 1.0
            else mix 0.065 0.935 (float (i - 1) / float (n - 2)))

    /// Panzerfläche über frei gewählten Gitterstufen. `at u w` liefert Punkt und Normale der
    /// Unterlage, `height u w` den Abstand der Oberfläche davon, `tone i j p` die Farbe je
    /// Gitterecke. Der Saum ist heruntergezogen, die Kante reicht um `depth` nach innen.
    let carapace pen (us: float[]) (ws: float[]) (at: float -> float -> Vec3 * Vec3) (height: float -> float -> float) depth (tone: int -> int -> Vec3 -> MeshColor) =
        let nu, nw = us.Length - 1, ws.Length - 1
        let edge i j = i = 0 || i = nu || j = 0 || j = nw
        let bed = us |> Array.map (fun u -> ws |> Array.map (fun w -> at u w))
        let grid =
            bed |> Array.mapi (fun i row ->
                row |> Array.mapi (fun j (p, n) ->
                    p + n * (height us.[i] ws.[j] - (if edge i j then depth * 0.30 else 0.0))))
        let tones = grid |> Array.mapi (fun i row -> row |> Array.mapi (tone i))
        let normal i j = snd bed.[i].[j]
        let loop =
            [| for j in 0 .. nw do yield 0, j
               for i in 1 .. nu do yield i, nw
               for j in nw - 1 .. -1 .. 0 do yield nu, j
               for i in nu - 1 .. -1 .. 1 do yield i, 0 |]
        let middle = grid.[nu / 2].[nw / 2]
        round pen (fun () ->
            sheet pen grid tones (fun i j _ -> normal i j + normal (i + 1) (j + 1))
            for k in 0 .. loop.Length - 1 do
                let i0, j0 = loop.[k]
                let i1, j1 = loop.[(k + 1) % loop.Length]
                let a, c = grid.[i0].[j0], grid.[i1].[j1]
                let n = Vec3.normalize (normal i0 j0 + normal i1 j1)
                let away = (a + c) * 0.5 - middle
                let dir = away - n * Vec3.dot away n
                let fa, fc = a - normal i0 j0 * depth, c - normal i1 j1 * depth
                tri pen a c fc tones.[i0].[j0] tones.[i1].[j1] dark dir
                tri pen a fc fa tones.[i0].[j0] dark dark dir)

    /// Panzerschuppe mit hellem Saum: u läuft längs 0..1, w quer -1..1.
    let scute pen nu nw at height depth (shade: float -> float -> float) =
        let us = stops nu
        let ws = stops nw |> Array.map (fun x -> 2.0 * x - 1.0)
        carapace pen us ws at height depth (fun i j p ->
            let paint = if i = 0 || i = nu || j = 0 || j = nw then pen.Coat.Hem else pen.Coat.Shell
            paint (shade us.[i] ws.[j]) p)

    /// Dorn oder Horn: läuft entlang der Punkte spitz aus, `flat` staucht ihn.
    let horn pen (pts: Vec3[]) radius slim reference shade =
        limb pen (if radius < 0.08 then 6 else 7) (if radius < 0.08 then 5 else 7) (spline pts) reference
            (fun t ->
                let r = radius * (0.02 + 0.98 * Math.Pow(1.0 - t, 0.72)) * (1.0 + 0.10 * bump 0.0 0.10 t)
                r, r * slim)
            (fun t k p ->
                let ridge = if k = 1 || k = 2 then 1.25 else 0.92
                if t > 0.82 then pen.Coat.Hem (0.95 * ridge) p else pen.Coat.Shell ((0.62 + 0.55 * t) * ridge) p)
            true false

    /// Leuchtzeichen: Striche auf einer Fläche `at x y`, die Punkt und Normale liefert.
    let write pen (at: float -> float -> Vec3 * Vec3) width (strokes: (float * float)[][]) =
        for line in strokes do
            for k in 1 .. line.Length - 1 do
                let p, n = at (fst line.[k - 1]) (snd line.[k - 1])
                let q, m = at (fst line.[k]) (snd line.[k])
                let across = Vec3.normalize (Vec3.cross (q - p) n) * width
                let p, q = p + n * 0.007, q + m * 0.007
                quad pen (p - across) (p + across) (q + across) (q - across) pen.Coat.Glyph n

    let arc cx cy r a0 a1 =
        Array.init 7 (fun i ->
            let a = rad (mix a0 a1 (float i / 6.0))
            cx + cos a * r, cy + sin a * r)

    /// Zwei Zeichen der Schen, Einheitsmaß etwa 1 x 1.
    let seal =
        [| arc -0.30 0.0 0.52 120.0 240.0; arc 0.30 0.0 0.52 -60.0 60.0
           arc 0.0 0.20 0.22 200.0 340.0; [| -0.16, 0.22; -0.05, 0.30 |]; [| 0.16, 0.22; 0.05, 0.30 |]
           [| 0.0, -0.10; 0.0, -0.32; 0.14, -0.40 |] |]
    let rune =
        [| arc -0.18 0.12 0.26 20.0 300.0; [| 0.10, 0.42; 0.10, -0.40 |]; arc 0.28 -0.10 0.20 -170.0 90.0
           [| -0.30, -0.36; -0.05, -0.26 |] |]
