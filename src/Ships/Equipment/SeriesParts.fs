namespace SpaceEngine

// =====================================================================================
//  SeriesParts.fs  -  Anbauteile der vier Serienschiffe
//
//  Kutter, Lastkahn, Sperber und Eisvogel teilen sich diese Teile: Triebwerk mit Klappen und
//  Zentralkörper, Scheinwerfer, Leitungen, Lüftungsgitter, Tanks, Irisdeckel auf dem
//  Lafettensattel und die Kennzahl ihrer Frachtklasse. Runde Teile glättet der Nachlauf.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module SeriesParts =
    let private iron = MeshColor.metal 0.085 0.095 0.10
    let private steel = MeshColor.metal 0.23 0.25 0.26
    let private bright = MeshColor.metal 0.44 0.46 0.47
    let private pit = MeshColor.rubber 0.010 0.012 0.015
    /// Anlassfarben der Schubklappen vom kühlen Ansatz bis zur Lippe.
    let private temper =
        [| -0.70, MeshColor.metal 0.30 0.31 0.32
           -0.44, MeshColor.metal 0.40 0.31 0.19
           -0.20, MeshColor.metal 0.27 0.15 0.19
           0.0, MeshColor.metal 0.14 0.20 0.36 |]
    let private throat = MeshColor.metal 0.13 0.10 0.09
    let private ember = MeshColor.glow 0.62 0.13 0.03 0.55
    let private flame = MeshColor.glow 0.34 0.64 1.0 0.96
    let private core = MeshColor.glow 0.84 0.94 1.0 1.0

    let private axes (axis: Vec3) =
        let reference = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
        let u = Vec3.normalize (Vec3.cross axis reference)
        u, Vec3.cross axis u

    let private hoop n (c: Vec3) (u: Vec3) (v: Vec3) r =
        Array.init n (fun i ->
            let a = 2.0 * Math.PI * (float i + 0.5) / float n
            c + u * (cos a * r) + v * (sin a * r))

    /// Quader in einem beliebigen Achsenkreuz.
    let block (b: MeshBuilder) (c: Vec3) (u: Vec3) (v: Vec3) (w: Vec3) (half: Vec3) color =
        let corner su sv sw = c + u * (half.X * su) + v * (half.Y * sv) + w * (half.Z * sw)
        b.Hexahedron(
            [| corner -1.0 -1.0 -1.0; corner 1.0 -1.0 -1.0; corner 1.0 -1.0 1.0; corner -1.0 -1.0 1.0
               corner -1.0 1.0 -1.0; corner 1.0 1.0 -1.0; corner 1.0 1.0 1.0; corner -1.0 1.0 1.0 |], color)

    /// Viereck mit Farbverlauf von der Kante p0-p1 zur Kante p3-p2, Vorderseite nach `toward`.
    let private shaded (b: MeshBuilder) (p0: Vec3) (p1: Vec3) (p2: Vec3) (p3: Vec3) ca cc (toward: Vec3) =
        let n = Vec3.cross (p1 - p0) (p3 - p0) + Vec3.cross (p2 - p1) (p3 - p2)
        if Vec3.dot n toward >= 0.0 then
            b.TriangleColors(p0, p1, p2, ca, ca, cc)
            b.TriangleColors(p0, p2, p3, ca, cc, cc)
        else
            b.TriangleColors(p0, p2, p1, ca, cc, ca)
            b.TriangleColors(p0, p3, p2, ca, cc, cc)

    /// Drehkörper um die Längsachse durch `c`. Das Profil nennt je Ring Z, Radius und Farbe,
    /// `facing` die Blickrichtung der Fläche zu ihrer radialen Richtung.
    let private turned (b: MeshBuilder) n (c: Vec3) (profile: (float * float * MeshColor)[]) (facing: Vec3 -> Vec3) =
        let at z r i =
            let a = 2.0 * Math.PI * float (i % n) / float n
            Vec3(c.X + cos a * r, c.Y + sin a * r, z)
        for k in 0 .. profile.Length - 2 do
            let z0, r0, c0 = profile.[k]
            let z1, r1, c1 = profile.[k + 1]
            for i in 0 .. n - 1 do
                let a = 2.0 * Math.PI * (float i + 0.5) / float n
                shaded b (at z0 r0 i) (at z0 r0 (i + 1)) (at z1 r1 (i + 1)) (at z1 r1 i) c0 c1 (facing (Vec3(cos a, sin a, 0.0)))

    // ---------------------------------------------------------------------------------
    //  Triebwerk
    // ---------------------------------------------------------------------------------

    /// Schubklappen im Kranz.
    let petals = 12

    /// Triebwerk mit Öffnung nach +Z: Kragen in der Farbe `collar`, zwölf angelassene
    /// Schubklappen, glühender Hals, Leitschaufeln und ein Zentralkörper vor dem hellen Kern.
    /// Austritt und Radius kommen aus PlayerHull.Engines, die Lippe liegt in der Austrittsebene.
    let drive (b: MeshBuilder) (parts: RoundParts) (exit: Vec3) radius (collar: MeshColor) =
        let r = radius
        let z d = exit.Z + d * r
        let n = petals * 3
        let ring d k color = z d, k * r, color
        let outside (q: Vec3) = q
        let inside (q: Vec3) = -q
        let aft (_: Vec3) = Vec3.unitZ
        parts.Add(b, fun () ->
            turned b n exit [| ring -1.06 0.80 iron; ring -1.00 0.985 iron |] outside
            turned b n exit [| ring -1.00 0.985 collar; ring -0.76 0.985 collar |] outside
            turned b n exit [| ring -0.76 0.985 iron; ring -0.72 0.88 iron |] (fun q -> q + Vec3.unitZ))
        // Dunkler Mantel hinter den Klappen: Er schließt die Schlitze zwischen ihnen.
        turned b n exit [| ring -0.74 0.875 pit; ring -0.01 0.925 pit |] outside
        let flare d = 0.905 + 0.095 * Math.Pow((d + 0.70) / 0.70, 0.75)
        for k in 0 .. petals - 1 do
            let at d radial s =
                let a = 2.0 * Math.PI * (float k + 0.05 + 0.90 * float s / 3.0) / float petals
                Vec3(exit.X + cos a * radial * r, exit.Y + sin a * radial * r, z d)
            parts.Add(b, fun () ->
                for s in 0 .. 2 do
                    let radial = at 0.0 1.0 s + at 0.0 1.0 (s + 1) - Vec3(exit.X, exit.Y, z 0.0) * 2.0
                    for t in 0 .. temper.Length - 2 do
                        let d0, c0 = temper.[t]
                        let d1, c1 = temper.[t + 1]
                        shaded b (at d0 (flare d0) s) (at d0 (flare d0) (s + 1)) (at d1 (flare d1) (s + 1)) (at d1 (flare d1) s) c0 c1 radial
                    let _, lip = temper.[temper.Length - 1]
                    shaded b (at 0.0 1.0 s) (at 0.0 1.0 (s + 1)) (at 0.0 0.93 (s + 1)) (at 0.0 0.93 s) lip lip Vec3.unitZ)
        parts.Add(b, fun () ->
            turned b n exit [| ring 0.0 0.93 iron; ring -0.12 0.90 iron; ring -0.40 0.82 throat; ring -0.58 0.75 throat |] inside)
        parts.Add(b, fun () -> turned b n exit [| ring -0.58 0.75 ember; ring -0.86 0.63 flame |] inside)
        turned b n exit [| ring -0.86 0.63 flame; ring -0.86 0.44 core; ring -0.86 0.18 core |] aft
        parts.Add(b, fun () ->
            turned b 18 exit [| ring -0.86 0.25 iron; ring -0.62 0.235 iron; ring -0.38 0.15 throat; ring -0.22 0.02 throat |] outside)
        for i in 0 .. 7 do
            let a = 2.0 * Math.PI * (float i + 0.25) / 8.0
            let radial = Vec3(cos a, sin a, 0.0)
            block b (Vec3(exit.X, exit.Y, z -0.74) + radial * (0.45 * r)) radial (Vec3(-sin a, cos a, 0.0)) Vec3.unitZ
                (Vec3(0.23 * r, 0.014 * r, 0.075 * r)) iron
        // Stellzylinder zwischen Kragen und Klappen.
        for i in 0 .. petals / 2 - 1 do
            let a = 2.0 * Math.PI * float (2 * i) / float petals
            let at d k = Vec3(exit.X + cos a * k * r, exit.Y + sin a * k * r, z d)
            let u, v = Vec3(cos a, sin a, 0.0), Vec3(-sin a, cos a, 0.0)
            block b (at -0.80 1.01) u v Vec3.unitZ (Vec3(0.035 * r, 0.050 * r, 0.10 * r)) iron
            block b (at -0.52 0.965) u v Vec3.unitZ (Vec3(0.022 * r, 0.018 * r, 0.20 * r)) bright

    /// Runder Lufteinlass nach -Z in einem Spant beliebiger Form: Lippe, dunkler Kanal und
    /// Verdichterrad. `mouth` ist der äußere Ring, `depth` die Tiefe bis zum Rad.
    let intake (b: MeshBuilder) (parts: RoundParts) (mouth: Vec3[]) depth (lip: MeshColor) =
        let centre = Array.reduce (+) mouth / float mouth.Length
        let shrink k dz = mouth |> Array.map (fun p -> centre + (p - centre) * k + Vec3.unitZ * dz)
        let tunnel (a: Vec3[]) (c: Vec3[]) color =
            for i in 0 .. a.Length - 1 do
                let j = (i + 1) % a.Length
                let mid = (a.[i] + c.[j]) * 0.5
                shaded b a.[i] a.[j] c.[j] c.[i] color color (Vec3(centre.X - mid.X, centre.Y - mid.Y, -0.02))
        parts.Add(b, fun () ->
            tunnel mouth (shrink 0.93 -0.022) lip
            tunnel (shrink 0.93 -0.022) (shrink 0.84 0.012) lip)
        parts.Add(b, fun () -> tunnel (shrink 0.84 0.012) (shrink 0.76 depth) pit)
        let back = shrink 0.76 depth
        b.PolygonOutward(back, centre + Vec3.unitZ * (depth + 1.0), pit)
        let hub = centre + Vec3.unitZ * (depth - 0.012)
        let reach = back |> Array.map (fun p -> Vec3.length (p - centre - Vec3.unitZ * depth)) |> Array.min
        for i in 0 .. 8 do
            let a = 2.0 * Math.PI * float i / 9.0
            let u, v = Vec3(cos a, sin a, 0.0), Vec3(-sin a, cos a, 0.0)
            b.PolygonOutward([| hub + u * (reach * 0.20) - v * (reach * 0.05); hub + u * (reach * 0.97) + v * (reach * 0.02)
                                hub + u * (reach * 0.95) + v * (reach * 0.30) + Vec3.unitZ * 0.010
                                hub + u * (reach * 0.20) + v * (reach * 0.10) |], hub + Vec3.unitZ, steel)
        parts.Add(b, fun () ->
            turned b 12 hub [| hub.Z + 0.01, reach * 0.24, iron; hub.Z - 0.03, reach * 0.20, iron; hub.Z - 0.06, 0.004, iron |]
                (fun q -> q - Vec3.unitZ))

    // ---------------------------------------------------------------------------------
    //  Lampen, Leitungen, Gitter
    // ---------------------------------------------------------------------------------

    /// Scheinwerfer: rundes Gehäuse, blanker Reflektorring und eingelassene Linse in `front`.
    let spotlight (b: MeshBuilder) (parts: RoundParts) (front: Vec3) (direction: Vec3) radius depth (housing: MeshColor) (lens: MeshColor) =
        let d = Vec3.normalize direction
        let u, v = axes d
        let ring back k = hoop 16 (front - d * (back * depth)) u v (radius * k)
        parts.Add(b, fun () -> b.Loft([| ring 1.0 0.45; ring 0.62 0.94; ring 0.12 1.0; ring 0.0 0.96 |], true, false, housing))
        let facing (a: Vec3[]) (c: Vec3[]) color =
            for i in 0 .. a.Length - 1 do
                let j = (i + 1) % a.Length
                shaded b a.[i] a.[j] c.[j] c.[i] color color d
        parts.Add(b, fun () -> facing (ring 0.0 0.96) (ring 0.0 0.80) bright)
        facing (ring 0.0 0.80) (ring 0.22 0.70) bright
        b.PolygonOutward(ring 0.22 0.70, front - d * (2.0 * depth), lens)

    /// Leitung entlang eines Streckenzugs, an den Knicken auf Gehrung.
    let pipe (b: MeshBuilder) (parts: RoundParts) (path: Vec3[]) radius color =
        let last = path.Length - 1
        let heading i = Vec3.normalize (path.[i + 1] - path.[i])
        let u0, _ = axes (heading 0)
        let mutable u = u0
        let rings =
            Array.init path.Length (fun i ->
                let before = heading (max 0 (i - 1))
                let after = heading (min (last - 1) i)
                let along = Vec3.normalize (before + after)
                u <- Vec3.normalize (u - along * Vec3.dot u along)
                hoop 8 path.[i] u (Vec3.cross along u) radius)
        parts.Add(b, fun () -> b.Loft(rings, true, true, color))

    /// Liegender Druckbehälter mit gewölbten Böden und zwei Spannbändern.
    let tank (b: MeshBuilder) (parts: RoundParts) (start: Vec3) (finish: Vec3) radius color strap =
        let along = Vec3.normalize (finish - start)
        let u, v = axes along
        let span = Vec3.length (finish - start)
        let ring t k = hoop 16 (start + along * t) u v (radius * k)
        parts.Add(b, fun () ->
            b.Loft([| ring 0.0 0.35; ring (radius * 0.18) 0.74; ring (radius * 0.55) 0.97; ring (radius * 0.85) 1.0
                      ring (span - radius * 0.85) 1.0; ring (span - radius * 0.55) 0.97; ring (span - radius * 0.18) 0.74; ring span 0.35 |],
                   true, true, color))
        for t in [ 0.28; 0.72 ] do
            parts.Add(b, fun () ->
                b.Loft([| ring (span * t - 0.018) 1.0; ring (span * t - 0.014) 1.07; ring (span * t + 0.014) 1.07; ring (span * t + 0.018) 1.0 |],
                       false, false, strap))

    /// Lüftungsgitter in der Ebene (u, v) um `centre`: Rahmen, `count` schräge Lamellen entlang v,
    /// dahinter `back` (dunkel oder glühend). `normal` zeigt aus dem Blech.
    let grille (b: MeshBuilder) (centre: Vec3) (u: Vec3) (v: Vec3) (normal: Vec3) halfU halfV count (frame: MeshColor) (slat: MeshColor) (back: MeshColor) =
        let at x y lift = centre + u * x + v * y + normal * lift
        b.PolygonOutward([| at -halfU -halfV 0.003; at halfU -halfV 0.003; at halfU halfV 0.003; at -halfU halfV 0.003 |], centre - normal, back)
        let edge = 0.012
        for s in [ -1.0; 1.0 ] do
            block b (at 0.0 (s * halfV) 0.006) u v normal (Vec3(halfU + edge, edge, 0.012)) frame
            block b (at (s * halfU) 0.0 0.006) u v normal (Vec3(edge, halfV, 0.012)) frame
        let pitch = 2.0 * halfV / float count
        for i in 0 .. count - 1 do
            let y = -halfV + pitch * float i
            b.PolygonOutward([| at -halfU y 0.004; at halfU y 0.004; at halfU (y + pitch * 0.62) 0.015; at -halfU (y + pitch * 0.62) 0.015 |],
                             centre - normal, slat)

    // ---------------------------------------------------------------------------------
    //  Irisdeckel und Kennzahl
    // ---------------------------------------------------------------------------------

    /// Geschlossener Irisdeckel auf dem Lafettensattel (Sitz bei `flange`): acht verdrehte
    /// Lamellen, Schraubenkranz und Nabe. Alles bleibt unter 1,6 cm über dem Sitz, der
    /// Geschützturm setzt darauf auf.
    let iris (b: MeshBuilder) (flange: Vec3) (blade: MeshColor) (mark: MeshColor) =
        let below = flange - Vec3.unitY
        let at r a y = Vec3(flange.X + cos a * r, flange.Y + y, flange.Z + sin a * r)
        let blades, steps = 8, 4
        for i in 0 .. blades - 1 do
            let angle r side =
                let t = (r - 0.12) / 0.27
                2.0 * Math.PI * (float i + side) / float blades + 1.05 * (1.0 - t) * (1.0 - t)
            for s in 0 .. steps - 1 do
                let r0, r1 = 0.12 + 0.27 * float s / float steps, 0.12 + 0.27 * float (s + 1) / float steps
                // Jede Lamelle steigt quer an und liegt so auf der nächsten.
                let a0, a1, c0, c1 = angle r0 0.03, angle r0 0.96, angle r1 0.03, angle r1 0.96
                b.PolygonOutward([| at r0 a0 0.004; at r0 a1 0.013; at r1 c1 0.013; at r1 c0 0.004 |], below, blade)
        let disc r y n color = b.PolygonOutward(Array.init n (fun i -> at r (2.0 * Math.PI * float i / float n) y), below, color)
        disc 0.125 0.0145 16 iron
        disc 0.085 0.0155 12 blade
        for i in 0 .. 15 do
            let a = 2.0 * Math.PI * (float i + 0.5) / 16.0
            let c = at 0.436 a 0.008
            b.PolygonOutward(Array.init 6 (fun k ->
                let q = 2.0 * Math.PI * float k / 6.0
                c + Vec3(cos q * 0.013, 0.0, sin q * 0.013)), below, bright)
        for i in 0 .. 3 do
            let a = Math.PI * 0.5 * (float i + 0.5)
            for k in 0 .. 2 do
                let from = a - 0.21 + 0.15 * float k
                b.PolygonOutward([| at 0.402 from 0.006; at 0.402 (from + 0.09) 0.006; at 0.424 (from + 0.09) 0.006; at 0.424 from 0.006 |], below, mark)

    /// Balken einer Ziffer als Bits: oben, rechts oben, rechts unten, unten, links unten, links oben, Mitte.
    let private strokes = [| 0x3F; 0x06; 0x5B; 0x4F; 0x66; 0x6D; 0x7D; 0x07; 0x7F; 0x6F |]

    /// Schablonierte Kennzahl (die Frachtklasse in Tonnen). `origin` ist die linke untere Ecke,
    /// `right` und `up` spannen die Fläche auf.
    let number (b: MeshBuilder) (digits: int[]) (origin: Vec3) (right: Vec3) (up: Vec3) height lift color =
        let n = Vec3.normalize (Vec3.cross right up)
        let w, t, gap = 0.60 * height, 0.19 * height, 0.018 * height
        digits |> Array.iteri (fun i digit ->
            let x0 = float i * 0.78 * height
            let bar x y dx dy =
                let at px py = origin + right * (x0 + px) + up * py + n * lift
                b.PolygonOutward([| at x y; at (x + dx) y; at (x + dx) (y + dy); at x (y + dy) |], origin - n, color)
            let half = height * 0.5
            let on bit = strokes.[digit] &&& (1 <<< bit) <> 0
            // Ohne Querbalken laufen die Senkrechten bis an den Rand der Ziffer durch.
            let foot = if on 3 then t + gap else 0.0
            let head = if on 0 then height - t - gap else height
            let split = if on 6 then t * 0.5 + gap else gap * 0.5
            if on 0 then bar 0.0 (height - t) w t
            if on 6 then bar 0.0 (half - t * 0.5) w t
            if on 3 then bar 0.0 0.0 w t
            if on 5 then bar 0.0 (half + split) t (head - half - split)
            if on 1 then bar (w - t) (half + split) t (head - half - split)
            if on 4 then bar 0.0 foot t (half - split - foot)
            if on 2 then bar (w - t) foot t (half - split - foot))
