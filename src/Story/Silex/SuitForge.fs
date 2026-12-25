namespace SpaceEngine

// =====================================================================================
//  SuitForge.fs  -  Werkzeuge für Figuren in Rüstung
//
//  Schiffe bestehen aus ebenen Tafeln, ein Mensch nicht. Hier entstehen runde Häute mit
//  weichen Normalen. Darauf liegen gefaste Platten, Gurte, Schläuche und Schablonenschrift.
//  Alles in Metern, vorn ist -Z, rechts +X. Ecken werden geteilt: So bleibt ein ganzer
//  Rumpf mit Nieten und Nähten unter der 16-Bit-Grenze.
// =====================================================================================

open System
open Fable.Core

/// Haut über zwei Parametern. `Out` dreht das Kreuzprodukt der Ableitungen nach außen.
type Skin =
    { At: float -> float -> Vec3
      Out: float }

/// Aufbau einer Panzerplatte. Maße in Metern.
type Finish =
    { Face: MeshColor
      Rim: MeshColor
      Wall: MeshColor
      Rise: float       // Oberkante über der Haut
      Sink: float       // so tief reicht die Flanke
      Bevel: float
      Crown: float      // zusätzliche Wölbung zur Mitte
      Round: float }    // gebrochene Ecken

/// Sammelt Ecken und Dreiecke. Die Umlaufrichtung folgt den Normalen der Ecken.
type Cast() =
    let data = ResizeArray<float>()
    let faces = ResizeArray<int>()

    member _.Count = data.Count / 10
    member _.FaceCount = faces.Count
    member _.Data = data
    member _.Faces = faces

    member _.Corner(p: Vec3, n: Vec3, c: MeshColor) =
        data.Add p.X
        data.Add p.Y
        data.Add p.Z
        data.Add n.X
        data.Add n.Y
        data.Add n.Z
        data.Add c.R
        data.Add c.G
        data.Add c.B
        data.Add c.Emissive
        data.Count / 10 - 1

    member _.Face(a: int, b: int, c: int) =
        let i, j, k = a * 10, b * 10, c * 10
        let ux, uy, uz = data.[j] - data.[i], data.[j + 1] - data.[i + 1], data.[j + 2] - data.[i + 2]
        let wx, wy, wz = data.[k] - data.[i], data.[k + 1] - data.[i + 1], data.[k + 2] - data.[i + 2]
        let nx, ny, nz = uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx
        if nx * nx + ny * ny + nz * nz > 1e-20 then
            let side =
                nx * (data.[i + 3] + data.[j + 3] + data.[k + 3])
                + ny * (data.[i + 4] + data.[j + 4] + data.[k + 4])
                + nz * (data.[i + 5] + data.[j + 5] + data.[k + 5])
            faces.Add a
            if side >= 0.0 then
                faces.Add b
                faces.Add c
            else
                faces.Add c
                faces.Add b

    /// Vierecke zwischen Reihen gleicher Länge, die hintereinander angelegt wurden.
    member this.Grid(first: int, columns: int, rows: int) =
        for r in 0 .. rows - 2 do
            for c in 0 .. columns - 2 do
                let a = first + r * columns + c
                this.Face(a, a + 1, a + columns + 1)
                this.Face(a, a + columns + 1, a + columns)

    /// Normalen ab einer Ecke neu aus den Dreiecken mitteln (weiche Schattierung).
    member _.Smooth(firstCorner: int, firstFace: int) =
        let count = data.Count / 10 - firstCorner
        let sum = Array.zeroCreate<float> (count * 3)
        let mutable f = firstFace
        while f < faces.Count do
            let i, j, k = faces.[f] * 10, faces.[f + 1] * 10, faces.[f + 2] * 10
            let ux, uy, uz = data.[j] - data.[i], data.[j + 1] - data.[i + 1], data.[j + 2] - data.[i + 2]
            let wx, wy, wz = data.[k] - data.[i], data.[k + 1] - data.[i + 1], data.[k + 2] - data.[i + 2]
            let nx, ny, nz = uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx
            for corner in 0 .. 2 do
                let o = (faces.[f + corner] - firstCorner) * 3
                if o >= 0 then
                    sum.[o] <- sum.[o] + nx
                    sum.[o + 1] <- sum.[o + 1] + ny
                    sum.[o + 2] <- sum.[o + 2] + nz
            f <- f + 3
        for n in 0 .. count - 1 do
            let o = n * 3
            let l = sqrt (sum.[o] * sum.[o] + sum.[o + 1] * sum.[o + 1] + sum.[o + 2] * sum.[o + 2])
            if l > 1e-14 then
                let d = (firstCorner + n) * 10
                data.[d + 3] <- sum.[o] / l
                data.[d + 4] <- sum.[o + 1] / l
                data.[d + 5] <- sum.[o + 2] / l

[<RequireQualifiedAccess>]
module SuitForge =
    let private step = 0.013

    let tone (c: MeshColor) k = { c with R = c.R * k; G = c.G * k; B = c.B * k }

    let private mix (a: float, b: float) (c: float, d: float) t = a + (c - a) * t, b + (d - b) * t

    let smooth a b x =
        let t = max 0.0 (min 1.0 ((x - a) / (b - a)))
        t * t * (3.0 - 2.0 * t)

    // ---------------------------------------------------------------------------------
    //  Häute
    // ---------------------------------------------------------------------------------

    /// Weiche Kurven durch Stützzeilen (x, a, b, c ...), x steigend. Außerhalb konstant.
    let profile (rows: float[][]) : float -> float[] =
        let last = rows.Length - 1
        let slope k i =
            let secant j = (rows.[j + 1].[k] - rows.[j].[k]) / (rows.[j + 1].[0] - rows.[j].[0])
            if i = 0 then secant 0
            elif i = last then secant (last - 1)
            else
                let l, r = rows.[i].[0] - rows.[i - 1].[0], rows.[i + 1].[0] - rows.[i].[0]
                (secant (i - 1) * r + secant i * l) / (l + r)
        let slopes = Array.init rows.Length (fun i -> Array.init rows.[0].Length (fun k -> if k = 0 then 0.0 else slope k i))
        let at x =
            if x <= rows.[0].[0] then rows.[0]
            elif x >= rows.[last].[0] then rows.[last]
            else
                let mutable i = 0
                while x > rows.[i + 1].[0] do i <- i + 1
                let i = i
                let a, b = rows.[i], rows.[i + 1]
                let w = b.[0] - a.[0]
                let t = (x - a.[0]) / w
                let s = 1.0 - t
                let h00, h10 = (1.0 + 2.0 * t) * s * s, t * s * s * w
                let h01, h11 = t * t * (3.0 - 2.0 * t), t * t * (t - 1.0) * w
                Array.init a.Length (fun k -> h00 * a.[k] + h10 * slopes.[i].[k] + h01 * b.[k] + h11 * slopes.[i + 1].[k])
        // Rund um einen Schlauch fragen Punkt und Normale immer wieder dieselben drei Höhen ab.
        let known, values = Array.create 3 nan, Array.create 3 rows.[0]
        let next = ref 0
        fun x ->
            if x = known.[0] then values.[0]
            elif x = known.[1] then values.[1]
            elif x = known.[2] then values.[2]
            else
                let value = at x
                known.[next.Value] <- x
                values.[next.Value] <- value
                next.Value <- (if next.Value = 2 then 0 else next.Value + 1)
                value

    let private h = 2e-4

    let normal (s: Skin) u v =
        let a = s.At (u + h) v - s.At (u - h) v
        let b = s.At u (v + h) - s.At u (v - h)
        Vec3.normalize (Vec3.cross a b * s.Out)

    /// Haut aus einer Funktion. `inside` liegt innen, (u, v) ist eine Probestelle.
    let skin (inside: Vec3) (u: float, v: float) (at: float -> float -> Vec3) =
        let s = { At = at; Out = 1.0 }
        if Vec3.dot (normal s u v) (at u v - inside) >= 0.0 then s else { s with Out = -1.0 }

    /// Dieselbe Fläche von innen gesehen.
    let inner (s: Skin) = { s with Out = -s.Out }

    /// Schlauch entlang Y. Zeilen: y, halbe Breite, Tiefe vorn, Tiefe hinten, Versatz x, Versatz z.
    /// Winkel 0 zeigt nach vorn, π/2 nach +X. `fold` legt Falten darüber (Meter).
    let limb (rows: float[][]) (fold: float -> float -> float) =
        let at = profile rows
        let middle = 0.5 * (rows.[0].[0] + rows.[rows.Length - 1].[0])
        let point angle y =
            let r = at y
            let d = fold angle y
            let s, c = sin angle, cos angle
            Vec3(r.[4] + (r.[1] + d) * s, y, r.[5] - ((if c > 0.0 then r.[2] else r.[3]) + d) * c)
        let r = at middle
        skin (Vec3(r.[4], middle, r.[5])) (0.4, middle) point

    let flat _ _ = 0.0

    /// Stofffalten: schräg laufende Grate, `bend` sagt je Höhe, wie stark der Stoff staucht.
    let creases seed (bend: float -> float) angle y =
        let k = bend y
        if k <= 0.0 then 0.0
        else
            let wave = y * 112.0 + 1.7 * sin (angle + seed) + 0.8 * sin (2.0 * angle + 1.3 * seed)
            let other = y * 71.0 - 1.3 * sin (angle + 2.1 * seed) + 2.0 * seed
            let ridge x = 1.0 - 2.0 * abs (sin (0.5 * x))
            k * (0.0036 * ridge wave + 0.0024 * ridge other)

    // ---------------------------------------------------------------------------------
    //  Flächen und Platten
    // ---------------------------------------------------------------------------------

    /// Glatte Fläche über einem Gitter. `paint` bekommt die Parameter der Ecke.
    let sheet (m: Cast) (s: Skin) (u0, u1, nu) (v0, v1, nv) (paint: float -> float -> MeshColor) =
        let first = m.Count
        for j in 0 .. nv do
            let v = v0 + (v1 - v0) * float j / float nv
            for i in 0 .. nu do
                let u = u0 + (u1 - u0) * float i / float nu
                m.Corner(s.At u v, normal s u v, paint u v) |> ignore
        m.Grid(first, nu + 1, nv + 1)

    /// Geschlossener Ärmel, Vorderseite mittig im Gitter.
    let sleeve m s y0 y1 around along paint =
        sheet m s (-Math.PI, Math.PI, around) (y0, y1, along) paint

    /// Umriss an den Ecken brechen und so fein teilen, dass er der Wölbung folgt.
    let private refine (s: Skin) round (outline: (float * float)[]) =
        let at (u, v) = s.At u v
        let n = outline.Length
        let corners =
            if round <= 0.0 then outline
            else
                outline |> Array.mapi (fun i p ->
                    let cut q = mix p q (min 0.35 (round / max 1e-4 (Vec3.distance (at p) (at q))))
                    [| cut outline.[(i + n - 1) % n]; cut outline.[(i + 1) % n] |])
                |> Array.concat
        corners |> Array.mapi (fun i p ->
            let q = corners.[(i + 1) % corners.Length]
            let k = max 1 (int (ceil (Vec3.distance (at p) (at q) / step)))
            Array.init k (fun j -> mix p q (float j / float k)))
        |> Array.concat

    /// Gewölbte Fläche von einem Rand zur Mitte, in Ringen der Haut folgend.
    let private cover (m: Cast) (s: Skin) (rim: (float * float)[]) (edge: Vec3[]) rise crown color =
        let count = rim.Length
        let cu = (rim |> Array.sumBy fst) / float count
        let cv = (rim |> Array.sumBy snd) / float count
        let center = s.At cu cv
        let reach = (edge |> Array.sumBy (fun q -> Vec3.distance q center)) / float count
        let steps = max 1 (int (round (reach / step)))
        let first, face = m.Count, m.FaceCount
        for i in 0 .. count - 1 do
            m.Corner(edge.[i], normal s (fst rim.[i]) (snd rim.[i]), color) |> ignore
        for j in 1 .. steps - 1 do
            let t = float j / float steps
            let height = rise + crown * (1.0 - (1.0 - t) * (1.0 - t))
            for q in rim do
                let u, v = mix q (cu, cv) t
                let n = normal s u v
                m.Corner(s.At u v + n * height, n, color) |> ignore
        let n = normal s cu cv
        let top = m.Corner(center + n * (rise + crown), n, color)
        for j in 0 .. steps - 1 do
            for i in 0 .. count - 1 do
                let a, b = first + j * count + i, first + j * count + (i + 1) % count
                if j = steps - 1 then m.Face(a, b, top)
                else
                    m.Face(a, b, b + count)
                    m.Face(a, b + count, a + count)
        m.Smooth(first, face)

    /// Panzerplatte auf einer Haut: Flanke, blanke Fase und gewölbte Fläche.
    let plate (m: Cast) (s: Skin) (f: Finish) (outline: (float * float)[]) =
        let rim = refine s f.Round outline
        let count = rim.Length
        let cu = (rim |> Array.sumBy fst) / float count
        let cv = (rim |> Array.sumBy snd) / float count
        let p = rim |> Array.map (fun (u, v) -> s.At u v)
        let up = rim |> Array.map (fun (u, v) -> normal s u v)
        let center = s.At cu cv
        let ahead i = Vec3.normalize (p.[(i + 1) % count] - p.[i])
        let mutable turn = 0.0
        for i in 0 .. count - 1 do
            turn <- turn + Vec3.dot (Vec3.cross up.[i] (ahead i)) (center - p.[i])
        let turn = if turn < 0.0 then -1.0 else 1.0
        let inward =
            Array.init count (fun i ->
                let a = Vec3.cross up.[i] (ahead ((i + count - 1) % count)) * turn
                let b = Vec3.cross up.[i] (ahead i) * turn
                let d = Vec3.normalize (a + b)
                d * (1.0 / max 0.6 (Vec3.dot d a)))
        let ring (place: int -> Vec3) (face: int -> Vec3) color =
            let first = m.Count
            for i in 0 .. count do
                let k = i % count
                m.Corner(place k, face k, color) |> ignore
            first
        let side k = -(Vec3.normalize inward.[k])
        let shoulder k = p.[k] + up.[k] * (f.Rise - f.Bevel)
        let lip k = p.[k] + inward.[k] * f.Bevel + up.[k] * f.Rise
        let first = ring (fun k -> p.[k] - up.[k] * f.Sink) side f.Wall
        ring shoulder side f.Wall |> ignore
        m.Grid(first, count + 1, 2)
        let slope k = Vec3.normalize (up.[k] + side k)
        let first = ring shoulder slope f.Rim
        ring lip slope f.Rim |> ignore
        m.Grid(first, count + 1, 2)
        cover m s rim (Array.init count lip) f.Rise f.Crown f.Face

    /// Scheibe oder Folie: nur die gewölbte Fläche, ohne Rand.
    let pane (m: Cast) (s: Skin) lift crown color round (outline: (float * float)[]) =
        let rim = refine s round outline
        cover m s rim (rim |> Array.map (fun (u, v) -> s.At u v + normal s u v * lift)) lift crown color

    /// Gerade Kante als schmaler, heller Grat.
    let ridge (m: Cast) (a: Vec3) (b: Vec3) (n: Vec3) width color =
        let across = Vec3.normalize (Vec3.cross (b - a) n) * (0.5 * width)
        let lift = n * 0.0004
        let first = m.Count
        for p in [| a; b |] do
            m.Corner(p + across + lift, n, color) |> ignore
            m.Corner(p - across + lift, n, color) |> ignore
        m.Grid(first, 2, 2)

    /// Gekantetes Blech aus Punktreihen (Zeile, Spalte): eben zwischen den Spalten, blank an
    /// jedem Knick. `thick` ist die sichtbare Blechstärke am Rand.
    let folded (m: Cast) (inside: Vec3) thick (face: MeshColor) (rim: MeshColor) (wall: MeshColor) (rows: Vec3[][]) =
        let rowsCount, columns = rows.Length, rows.[0].Length
        let cell r c =
            let a, b, d, e = rows.[r].[c], rows.[r].[c + 1], rows.[r + 1].[c], rows.[r + 1].[c + 1]
            let n = Vec3.normalize (Vec3.cross (e - a) (d - b))
            if Vec3.dot n ((a + b + d + e) * 0.25 - inside) >= 0.0 then n else -n
        let normals = Array.init (rowsCount - 1) (fun r -> Array.init (columns - 1) (cell r))
        /// Mittel der Felder rund um einen Gitterpunkt.
        let corner r c =
            let mutable sum = Vec3.zero
            for i in max 0 (r - 1) .. min (rowsCount - 2) r do
                for j in max 0 (c - 1) .. min (columns - 2) c do
                    sum <- sum + normals.[i].[j]
            Vec3.normalize sum
        for c in 0 .. columns - 2 do
            for r in 0 .. rowsCount - 2 do
                let first = m.Count
                let n = normals.[r].[c]
                m.Corner(rows.[r].[c], n, face) |> ignore
                m.Corner(rows.[r].[c + 1], n, face) |> ignore
                m.Corner(rows.[r + 1].[c], n, face) |> ignore
                m.Corner(rows.[r + 1].[c + 1], n, face) |> ignore
                m.Grid(first, 2, 2)
        let bend a b = Vec3.dot a b < 0.985
        for r in 0 .. rowsCount - 1 do
            for c in 0 .. columns - 2 do
                if r > 0 && r < rowsCount - 1 && bend normals.[r - 1].[c] normals.[r].[c] then
                    ridge m rows.[r].[c] rows.[r].[c + 1] (Vec3.normalize (normals.[r - 1].[c] + normals.[r].[c])) 0.0026 rim
        for c in 1 .. columns - 2 do
            for r in 0 .. rowsCount - 2 do
                if bend normals.[r].[c - 1] normals.[r].[c] then
                    ridge m rows.[r].[c] rows.[r + 1].[c] (Vec3.normalize (normals.[r].[c - 1] + normals.[r].[c])) 0.0026 rim
        // Rand: blanke Kante und Flanke nach innen.
        let loop =
            [| for c in 0 .. columns - 1 -> 0, c
               for r in 1 .. rowsCount - 1 -> r, columns - 1
               for c in columns - 2 .. -1 .. 0 -> rowsCount - 1, c
               for r in rowsCount - 2 .. -1 .. 1 -> r, 0 |]
        let middle = (loop |> Array.fold (fun sum (r, c) -> sum + rows.[r].[c]) Vec3.zero) / float loop.Length
        for i in 0 .. loop.Length - 1 do
            let (r0, c0), (r1, c1) = loop.[i], loop.[(i + 1) % loop.Length]
            let a, b = rows.[r0].[c0], rows.[r1].[c1]
            let na, nb = corner r0 c0, corner r1 c1
            let n = Vec3.normalize (na + nb)
            let side = Vec3.normalize (Vec3.cross (b - a) n)
            let side = if Vec3.dot side ((a + b) * 0.5 - middle) >= 0.0 then side else -side
            let cut = 0.0022
            let first = m.Count
            let slope = Vec3.normalize (side + n)
            m.Corner(a, slope, rim) |> ignore
            m.Corner(b, slope, rim) |> ignore
            m.Corner(a + side * cut - na * cut, slope, rim) |> ignore
            m.Corner(b + side * cut - nb * cut, slope, rim) |> ignore
            m.Grid(first, 2, 2)
            let first = m.Count
            m.Corner(a + side * cut - na * cut, side, wall) |> ignore
            m.Corner(b + side * cut - nb * cut, side, wall) |> ignore
            m.Corner(a + side * cut - na * thick, side, wall) |> ignore
            m.Corner(b + side * cut - nb * thick, side, wall) |> ignore
            m.Grid(first, 2, 2)

    // ---------------------------------------------------------------------------------
    //  Beschläge
    // ---------------------------------------------------------------------------------

    /// Quader mit gebrochenen Kanten in einem eigenen Achsenkreuz.
    let block (m: Cast) (p: Vec3) (x: Vec3) (y: Vec3) (z: Vec3) (half: Vec3) bevel (face: MeshColor) (rim: MeshColor) =
        let axes = [| x; y; z |]
        let size = [| half.X; half.Y; half.Z |]
        let bevel = min bevel (0.45 * min half.X (min half.Y half.Z))
        /// Ecke auf der Seite `axis`, um die Fase eingerückt.
        let corner axis (s: float[]) =
            let mutable q = p
            for k in 0 .. 2 do
                q <- q + axes.[k] * (s.[k] * (if k = axis then size.[k] else size.[k] - bevel))
            q
        let signs = [| -1.0; 1.0 |]
        let quad (points: Vec3[]) n color =
            let first = m.Count
            for q in points do m.Corner(q, n, color) |> ignore
            m.Grid(first, 2, points.Length / 2)
        for a in 0 .. 2 do
            let b, c = (a + 1) % 3, (a + 2) % 3
            for sa in signs do
                let at sb sc =
                    let s = [| 0.0; 0.0; 0.0 |]
                    s.[a] <- sa
                    s.[b] <- sb
                    s.[c] <- sc
                    s
                quad [| corner a (at -1. -1.); corner a (at 1. -1.); corner a (at -1. 1.); corner a (at 1. 1.) |] (axes.[a] * sa) face
                for sb in signs do
                    let n = Vec3.normalize (axes.[a] * sa + axes.[b] * sb)
                    quad [| corner a (at sb -1.); corner b (at sb -1.); corner a (at sb 1.); corner b (at sb 1.) |] n rim
                    for sc in signs do
                        if a = 0 then
                            let n = Vec3.normalize (axes.[a] * sa + axes.[b] * sb + axes.[c] * sc)
                            let s = at sb sc
                            let first = m.Count
                            for k in 0 .. 2 do m.Corner(corner k s, n, rim) |> ignore
                            m.Face(first, first + 1, first + 2)

    /// Achsenkreuz auf einer Haut: Fußpunkt, quer (+u), hoch (+v), Normale. `turn` dreht um die Normale.
    let frame (s: Skin) u v turn =
        let n = normal s u v
        let up = s.At u (v + h) - s.At u (v - h)
        let up = Vec3.normalize (up - n * Vec3.dot up n)
        let side = Vec3.cross up n
        s.At u v, side * cos turn + up * sin turn, up * cos turn - side * sin turn, n

    /// Beschlag auf der Haut: Quader, dessen Unterseite `lift` über ihr liegt.
    let fitting m s u v turn lift (half: Vec3) bevel face rim =
        let p, x, y, n = frame s u v turn
        block m (p + n * (lift + half.Z)) x y n half bevel face rim

    /// Schraube mit Fase und dunklem Schlitz.
    let bolt (m: Cast) (s: Skin) u v lift radius (color: MeshColor) =
        let p, x, y, n = frame s u v 0.6
        let sides = 10
        let ring r height (face: float -> Vec3) c =
            let first = m.Count
            for i in 0 .. sides do
                let a = 2.0 * Math.PI * float i / float sides
                let d = x * cos a + y * sin a
                m.Corner(p + d * r + n * (lift + height), face a, c) |> ignore
            first
        let out a = x * cos a + y * sin a
        let dark = MeshColor.rgb 0.012 0.012 0.012
        // Ein dunkler Ring setzt den Kopf vom Blech ab.
        let first = ring (radius * 1.42) 0.0005 (fun _ -> n) dark
        ring (radius * 0.9) 0.0006 (fun _ -> n) dark |> ignore
        m.Grid(first, sides + 1, 2)
        let first = ring radius 0.0 out color
        ring radius (radius * 0.32) out color |> ignore
        m.Grid(first, sides + 1, 2)
        let first = ring radius (radius * 0.32) (fun a -> Vec3.normalize (n + out a)) color
        ring (radius * 0.74) (radius * 0.55) (fun a -> Vec3.normalize (n + out a)) color |> ignore
        m.Grid(first, sides + 1, 2)
        let first = ring (radius * 0.74) (radius * 0.55) (fun _ -> n) (tone color 0.8)
        let top = m.Corner(p + n * (lift + radius * 0.55), n, tone color 0.8)
        for i in 0 .. sides - 1 do m.Face(first + i, first + i + 1, top)
        let first = m.Count
        for a, b in [| -1., -1.; 1., -1.; -1., 1.; 1., 1. |] do
            m.Corner(p + x * (a * radius * 0.56) + y * (b * radius * 0.13) + n * (lift + radius * 0.62), n, dark) |> ignore
        m.Grid(first, 2, 2)

    /// Drehteil um eine Achse. Schritte: Radius, Höhe, Farbe des Bands bis zum nächsten Schritt.
    let turned (m: Cast) sides (p: Vec3) (axis: Vec3) (steps: (float * float * MeshColor)[]) =
        let x = Vec3.normalize (Vec3.cross axis (if abs axis.Y < 0.8 then Vec3.unitY else Vec3.unitX))
        let y = Vec3.cross axis x
        for i in 0 .. steps.Length - 2 do
            let (r0, h0, color), (r1, h1, _) = steps.[i], steps.[i + 1]
            let first = m.Count
            for r, high in [| r0, h0; r1, h1 |] do
                for k in 0 .. sides do
                    let a = 2.0 * Math.PI * float k / float sides
                    let d = x * cos a + y * sin a
                    m.Corner(p + d * r + axis * high, Vec3.normalize (d * (h1 - h0) + axis * (r0 - r1)), color) |> ignore
            m.Grid(first, sides + 1, 2)

    /// Weicher Pfad durch Punkte in gleichmäßigen Schritten (Catmull-Rom).
    let path spacing (points: Vec3[]) =
        let last = points.Length - 1
        let at i t =
            let p1, p2 = points.[i], points.[i + 1]
            let p0 = if i = 0 then p1 * 2.0 - p2 else points.[i - 1]
            let p3 = if i + 1 = last then p2 * 2.0 - p1 else points.[i + 2]
            (p1 * 2.0 + (p2 - p0) * t + (p0 * 2.0 - p1 * 5.0 + p2 * 4.0 - p3) * (t * t)
             + (p1 * 3.0 - p0 - p2 * 3.0 + p3) * (t * t * t)) * 0.5
        let dense = [| for i in 0 .. last - 1 do for k in 0 .. 11 -> at i (float k / 12.0)
                       yield points.[last] |]
        let mutable total = 0.0
        for i in 1 .. dense.Length - 1 do total <- total + Vec3.distance dense.[i - 1] dense.[i]
        let count = max 2 (int (round (total / spacing)))
        let mutable i = 0
        let mutable run = 0.0
        let points = ResizeArray<Vec3>()
        for k in 0 .. count do
            let goal = total * float k / float count
            while i < dense.Length - 2 && run + Vec3.distance dense.[i] dense.[i + 1] < goal do
                run <- run + Vec3.distance dense.[i] dense.[i + 1]
                i <- i + 1
            points.Add(Vec3.lerp dense.[i] dense.[i + 1] (min 1.0 ((goal - run) / max 1e-9 (Vec3.distance dense.[i] dense.[i + 1]))))
        points.ToArray()

    /// Runder Strang entlang eines Pfads. Radius und Farbe je Stützpunkt.
    let sweep (m: Cast) sides (points: Vec3[]) (radius: int -> float) (paint: int -> MeshColor) =
        let last = points.Length - 1
        let first, face = m.Count, m.FaceCount
        let along i = Vec3.normalize (points.[min last (i + 1)] - points.[max 0 (i - 1)])
        let start = along 0
        let mutable side = Vec3.normalize (Vec3.cross start (if abs start.Y < 0.8 then Vec3.unitY else Vec3.unitX))
        for i in 0 .. last do
            let t = along i
            side <- Vec3.normalize (side - t * Vec3.dot side t)
            let other = Vec3.cross t side
            for k in 0 .. sides - 1 do
                let a = 2.0 * Math.PI * float k / float sides
                let d = side * cos a + other * sin a
                m.Corner(points.[i] + d * radius i, d, paint i) |> ignore
        for i in 0 .. last - 1 do
            for k in 0 .. sides - 1 do
                let a, b = first + i * sides + k, first + i * sides + (k + 1) % sides
                m.Face(a, b, b + sides)
                m.Face(a, b + sides, a + sides)
        let cap i dir =
            let tip = m.Corner(points.[i], dir, paint i)
            for k in 0 .. sides - 1 do m.Face(first + i * sides + k, first + i * sides + (k + 1) % sides, tip)
        m.Smooth(first, face)
        cap 0 (-(along 0))
        cap last (along last)

    /// Faltenschlauch: helle Rippen, dunkle Täler.
    let hose (m: Cast) radius (color: MeshColor) (points: Vec3[]) =
        let line = path 0.0019 points
        let crest i = i % 3 <> 0
        sweep m 11 line (fun i -> if crest i then radius else radius * 0.79) (fun i -> tone color (if crest i then 1.0 else 0.24))

    /// Gurtband über freie Punkte mit ihren Normalen.
    let ribbon (m: Cast) width thick (color: MeshColor) (points: Vec3[]) (up: Vec3[]) =
        let last = points.Length - 1
        let first = m.Count
        let half = 0.5 * width
        for i in 0 .. last do
            let t = Vec3.normalize (points.[min last (i + 1)] - points.[max 0 (i - 1)])
            let side = Vec3.normalize (Vec3.cross t up.[i])
            let corner x y (lean: float) k =
                m.Corner(points.[i] + side * x + up.[i] * y, Vec3.normalize (up.[i] + side * lean), tone color k) |> ignore
            corner -half -0.003 -4.0 0.5
            corner -half (0.62 * thick) -1.2 0.72
            corner (-half + 0.0022) thick -0.25 1.12
            corner (-half + 0.0062) (thick * 0.93) 0.0 0.80
            corner (half - 0.0062) (thick * 0.93) 0.0 0.80
            corner (half - 0.0022) thick 0.25 1.12
            corner half (0.62 * thick) 1.2 0.72
            corner half -0.003 4.0 0.5
        m.Grid(first, 8, points.Length)

    /// Gurtband auf einer Haut, Pfad in (u, v).
    let strap m (s: Skin) width thick color (route: (float * float)[]) =
        let line =
            [| for i in 0 .. route.Length - 2 do
                   let a, b = route.[i], route.[i + 1]
                   let k = max 1 (int (ceil (Vec3.distance (s.At (fst a) (snd a)) (s.At (fst b) (snd b)) / 0.011)))
                   for j in 0 .. k - 1 -> mix a b (float j / float k)
               yield route.[route.Length - 1] |]
        ribbon m width thick color (line |> Array.map (fun (u, v) -> s.At u v)) (line |> Array.map (fun (u, v) -> normal s u v))

    /// Ring aus Blech rund um einen Schlauch, von v0 bis v1.
    let hoop (m: Cast) (s: Skin) v0 v1 (f: Finish) =
        let around = 36
        let turn i = 2.0 * Math.PI * float i / float around
        let row v height (lean: float) color =
            let first = m.Count
            for i in 0 .. around do
                let u = turn i
                let n = normal s u v
                let axis = if v1 > v0 then Vec3.unitY else -Vec3.unitY
                m.Corner(s.At u v + n * height, Vec3.normalize (n + axis * lean), color) |> ignore
            first
        let pair (a: unit -> int) (b: unit -> int) =
            let first = a ()
            b () |> ignore
            m.Grid(first, around + 1, 2)
        let b = if v1 > v0 then f.Bevel else -f.Bevel
        pair (fun () -> row v0 -f.Sink -9.0 f.Wall) (fun () -> row v0 (f.Rise - f.Bevel) -9.0 f.Wall)
        pair (fun () -> row v0 (f.Rise - f.Bevel) -1.0 f.Rim) (fun () -> row (v0 + b) f.Rise -1.0 f.Rim)
        pair (fun () -> row (v0 + b) f.Rise 0.0 f.Face) (fun () -> row (v1 - b) f.Rise 0.0 f.Face)
        pair (fun () -> row (v1 - b) f.Rise 1.0 f.Rim) (fun () -> row v1 (f.Rise - f.Bevel) 1.0 f.Rim)
        pair (fun () -> row v1 (f.Rise - f.Bevel) 9.0 f.Wall) (fun () -> row v1 -f.Sink 9.0 f.Wall)

    // ---------------------------------------------------------------------------------
    //  Farbe auf der Fläche
    // ---------------------------------------------------------------------------------

    /// Aufgemalte Fläche dicht über der Platte (Schablone, Abzeichen).
    let mark (m: Cast) (s: Skin) lift color (outline: (float * float)[]) =
        let rim = refine s 0.0 outline
        let count = rim.Length
        let cu, cv = (rim |> Array.sumBy fst) / float count, (rim |> Array.sumBy snd) / float count
        let put (u, v) =
            let n = normal s u v
            m.Corner(s.At u v + n * lift, n, color)
        let first = m.Count
        for q in rim do put q |> ignore
        let top = put (cu, cv)
        for i in 0 .. count - 1 do m.Face(first + i, first + (i + 1) % count, top)

    /// Linie auf der Fläche: Fuge, Kratzer oder Naht.
    let line (m: Cast) (s: Skin) lift width color (route: (float * float)[]) =
        let points =
            [| for i in 0 .. route.Length - 2 do
                   let a, b = route.[i], route.[i + 1]
                   let k = max 1 (int (ceil (Vec3.distance (s.At (fst a) (snd a)) (s.At (fst b) (snd b)) / 0.01)))
                   for j in 0 .. k - 1 -> mix a b (float j / float k)
               yield route.[route.Length - 1] |]
        let last = points.Length - 1
        let at i = s.At (fst points.[i]) (snd points.[i])
        let first = m.Count
        for i in 0 .. last do
            let n = normal s (fst points.[i]) (snd points.[i])
            let across = Vec3.normalize (Vec3.cross (at (min last (i + 1)) - at (max 0 (i - 1))) n) * (0.5 * width)
            m.Corner(at i + across + n * lift, n, color) |> ignore
            m.Corner(at i - across + n * lift, n, color) |> ignore
        m.Grid(first, 2, points.Length)

    /// Blechfuge: dunkler Spalt mit einer blanken Kante daneben.
    let groove m s lift (light: MeshColor) route =
        line m s lift 0.0030 (MeshColor.rgb 0.006 0.006 0.006) route
        let shifted = route |> Array.map (fun (u, v) -> u, v)
        line m s (lift - 0.0002) 0.0052 light shifted

    /// Buchstaben als Striche im Kasten 0..1, mit Stegen wie bei einer Sprühschablone.
    let private strokes letter =
        let w = 0.19
        let bar x0 y0 x1 y1 = [| x0, y0; x1, y0; x1, y1; x0, y1 |]
        match letter with
        | 'S' -> [| bar 0. (1. - w) 1. 1.; bar 0. (0.5 - 0.5 * w) 1. (0.5 + 0.5 * w); bar 0. 0. 1. w
                    bar 0. (0.5 + 0.5 * w) (1.25 * w) (1. - w); bar (1. - 1.25 * w) w 1. (0.5 - 0.5 * w) |]
        | 'I' -> [| bar 0. 0. 1. 1. |]
        | 'L' -> [| bar 0. (w + 0.06) (1.25 * w) 1.; bar 0. 0. 0.95 w |]
        | 'E' -> [| bar 0. 0. (1.25 * w) 1.; bar (1.25 * w + 0.07) (1. - w) 1. 1.
                    bar (1.25 * w + 0.07) (0.5 - 0.5 * w) 0.86 (0.5 + 0.5 * w); bar (1.25 * w + 0.07) 0. 1. w |]
        | 'X' -> [| [| 0., 0.; 0.27, 0.; 1., 1.; 0.73, 1. |]
                    [| 0., 1.; 0.27, 1.; 0.47, 0.70; 0.335, 0.52 |]
                    [| 1., 0.; 0.73, 0.; 0.53, 0.30; 0.665, 0.48 |] |]
        | _ -> [||]

    /// Schrift auf einer Haut. (u, v) ist die Mitte, `right` die Leserichtung in u (+1 oder -1).
    let stencil m (s: Skin) lift u v right turn height color (text: string) =
        let p, x, y, n = frame s u v 0.0
        let du = Vec3.length (s.At (u + h) v - s.At (u - h) v) / (2.0 * h)
        let dv = Vec3.length (s.At u (v + h) - s.At u (v - h)) / (2.0 * h)
        let gap = 0.22 * height
        let wide letter = (if letter = 'I' then 0.24 else 0.74) * height
        let total = (text |> Seq.sumBy wide) + float (text.Length - 1) * gap
        let mutable start = -0.5 * total
        for letter in text do
            let left, wide = start, wide letter
            start <- start + wide + gap
            for stroke in strokes letter do
                stroke
                |> Array.map (fun (a, b) ->
                    let along, high = left + a * wide, (b - 0.5) * height
                    let along, high = along * cos turn - high * sin turn, along * sin turn + high * cos turn
                    u + right * along / du, v + high / dv)
                |> mark m s lift color

    // ---------------------------------------------------------------------------------
    //  Guss
    // ---------------------------------------------------------------------------------

    /// Offener Himmel je Ecke (0 verdeckt, 1 frei): Tiefenbilder rund um das Teil, wie bei
    /// XenoLight, aber über geteilte Ecken und um die Mitte des Teils gelegt.
    [<Emit("new Float32Array($0)")>]
    let private packed (values: ResizeArray<float>) : JS.Float32Array = jsNative
    [<Emit("new Uint16Array($0)")>]
    let private packedFaces (values: ResizeArray<int>) : JS.Uint16Array = jsNative

    // Läuft beim Start der Rettung über 130.000 Ecken, darum gepackte Felder und keine Aufrufe in den Schleifen.
    let private openness (data: JS.Float32Array) (faces: JS.Uint16Array) =
        let count = data.length / 10
        let floats (n: int) = JS.Constructors.Float32Array.Create n
        let px, py, pz = floats count, floats count, floats count
        let mutable lx, ly, lz = 1e9, 1e9, 1e9
        let mutable hx, hy, hz = -1e9, -1e9, -1e9
        for n in 0 .. count - 1 do
            let x, y, z = float data.[n * 10], float data.[n * 10 + 1], float data.[n * 10 + 2]
            if x < lx then lx <- x
            if y < ly then ly <- y
            if z < lz then lz <- z
            if x > hx then hx <- x
            if y > hy then hy <- y
            if z > hz then hz <- z
        let mx, my, mz = 0.5 * (lx + hx), 0.5 * (ly + hy), 0.5 * (lz + hz)
        let mutable reach = 0.0
        for n in 0 .. count - 1 do
            let x, y, z = float data.[n * 10] - mx, float data.[n * 10 + 1] - my, float data.[n * 10 + 2] - mz
            px.[n] <- float32 x
            py.[n] <- float32 y
            pz.[n] <- float32 z
            let far = x * x + y * y + z * z
            if far > reach then reach <- far
        let directions, size = 18, 150
        let span = 2.06 * sqrt reach
        let texel = span / float size
        let near, far = 0.035, 0.16
        let depth = floats (size * size)
        let u, w, z = floats count, floats count, floats count
        let free, total = floats count, floats count
        let grain, middle = float size / span, 0.5 * float size
        for i in 0 .. directions - 1 do
            let dy = 1.0 - (float i + 0.5) * 2.0 / float directions
            let level = sqrt (1.0 - dy * dy)
            let dx, dz = cos (float i * 2.39996323) * level, sin (float i * 2.39996323) * level
            let flatten = sqrt (dx * dx + dz * dz)
            let ax, az = dz / flatten, -dx / flatten
            let bx, by, bz = -az * dy, az * dx - ax * dz, ax * dy
            depth.fill -1e9f |> ignore
            for n in 0 .. count - 1 do
                let x, y, d = float px.[n], float py.[n], float pz.[n]
                u.[n] <- float32 (middle + (ax * x + az * d) * grain)
                w.[n] <- float32 (middle + (bx * x + by * y + bz * d) * grain)
                z.[n] <- float32 (dx * x + dy * y + dz * d)
            let mutable f = 0
            while f < faces.length do
                let i0, i1, i2 = int faces.[f], int faces.[f + 1], int faces.[f + 2]
                let x, y, d = float u.[i0], float w.[i0], float z.[i0]
                let x1, y1 = float u.[i1] - x, float w.[i1] - y
                let x2, y2 = float u.[i2] - x, float w.[i2] - y
                let area = x1 * y2 - y1 * x2
                // Nur zugewandte Flächen (hier mit negativem Vorzeichen): Die Teile sind geschlossen,
                // vorn liegt nie eine Rückseite.
                if area < -1e-4 then
                    let x0, y0 = x - 0.5, y - 0.5
                    let left = ceil (x0 + (if x1 < x2 then (if x1 < 0.0 then x1 else 0.0) elif x2 < 0.0 then x2 else 0.0))
                    let right = x0 + (if x1 > x2 then (if x1 > 0.0 then x1 else 0.0) elif x2 > 0.0 then x2 else 0.0)
                    let bottom = ceil (y0 + (if y1 < y2 then (if y1 < 0.0 then y1 else 0.0) elif y2 < 0.0 then y2 else 0.0))
                    let top = y0 + (if y1 > y2 then (if y1 > 0.0 then y1 else 0.0) elif y2 > 0.0 then y2 else 0.0)
                    if left <= right && bottom <= top then
                        let d1, d2 = float z.[i1] - d, float z.[i2] - d
                        let scale = 1.0 / area
                        // Schrittweiten der beiden Anteile s und t je Pixel nach rechts
                        let ds, dt = y2 * scale, -y1 * scale
                        let slope = ds * d1 + dt * d2
                        let mutable row = bottom
                        while row <= top do
                            let oy = row - y0
                            let mutable column = left
                            let mutable s = ((left - x0) * y2 - oy * x2) * scale
                            let mutable t = (oy * x1 - (left - x0) * y1) * scale
                            let mutable here = d + s * d1 + t * d2
                            let mutable k = int row * size + int left
                            while column <= right do
                                if s >= 0.0 && t >= 0.0 && s + t <= 1.0 && here > float depth.[k] then depth.[k] <- float32 here
                                s <- s + ds
                                t <- t + dt
                                here <- here + slope
                                k <- k + 1
                                column <- column + 1.0
                            row <- row + 1.0
                f <- f + 3
            for n in 0 .. count - 1 do
                let nx, ny, nz = float data.[n * 10 + 3], float data.[n * 10 + 4], float data.[n * 10 + 5]
                let facing = nx * dx + ny * dy + nz * dz
                if facing > 0.05 then
                    let lift = 1.5 * texel
                    let column = int (float u.[n] + (nx * ax + nz * az) * 1.5)
                    let row = int (float w.[n] + (nx * bx + ny * by + nz * bz) * 1.5)
                    let gap = float depth.[row * size + column] - float z.[n] - facing * lift - 0.0015
                    let clear =
                        if gap <= 0.0 then 1.0
                        elif gap < near then 0.0
                        elif gap < far then 0.75 * (gap - near) / (far - near)
                        else 0.75
                    total.[n] <- total.[n] + float32 facing
                    free.[n] <- free.[n] + float32 (facing * clear)
        for n in 0 .. count - 1 do
            free.[n] <- (if total.[n] > 0.0f then free.[n] / total.[n] else 1.0f)
        free

    /// Fertiges Teil, `pivot` wird zum Ursprung. Verdeckte Stellen werden dunkel.
    let build (pivot: Vec3) (m: Cast) : MeshData =
        if m.Count > 65535 then failwith $"Teil hat {m.Count} Ecken, 65535 sind möglich."
        let vertices, indices = packed m.Data, packedFaces m.Faces
        let free = openness vertices indices
        for n in 0 .. m.Count - 1 do
            let o = n * 10
            vertices.[o] <- vertices.[o] - float32 pivot.X
            vertices.[o + 1] <- vertices.[o + 1] - float32 pivot.Y
            vertices.[o + 2] <- vertices.[o + 2] - float32 pivot.Z
            // Haut bringt ihre Schatten aus dem Bild mit, Lampen brauchen keine.
            let emissive = float vertices.[o + 9]
            if emissive <= 0.5 && Materials.surface emissive <> Materials.Chitin then
                let shade = 0.2f + 0.8f * free.[n]
                for k in 6 .. 8 do vertices.[o + k] <- vertices.[o + k] * shade
        { Vertices = vertices; Indices = indices }

    /// Linkes Gegenstück eines rechten Teils.
    let mirror (mesh: MeshData) : MeshData =
        let vertices = JS.Constructors.Float32Array.Create mesh.Vertices.length
        for i in 0 .. mesh.Vertices.length - 1 do
            vertices.[i] <- (if i % 10 = 0 || i % 10 = 3 then -mesh.Vertices.[i] else mesh.Vertices.[i])
        let indices = JS.Constructors.Uint16Array.Create mesh.Indices.length
        for i in 0 .. mesh.Indices.length / 3 - 1 do
            indices.[i * 3] <- mesh.Indices.[i * 3]
            indices.[i * 3 + 1] <- mesh.Indices.[i * 3 + 2]
            indices.[i * 3 + 2] <- mesh.Indices.[i * 3 + 1]
        { Vertices = vertices; Indices = indices }
