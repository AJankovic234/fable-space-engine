namespace SpaceEngine

// =====================================================================================
//  SilexFace.fs  -  Claires Gesicht
//
//  Die Form ist aus Messwerten gebaut: Schädelkontur, dazu Nase, Lider, Jochbein und
//  Lippen als weiche Erhebungen. Die Farben stammen vom Charakterbild (SilexPortrait).
//  Maße in Millimetern, Ursprung zwischen den Ohren auf Höhe der Augen, vorn ist -Z.
//  Augen und Mund sind eigene Netze: Zum Blinzeln und Sprechen wechselt nur die Miene.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexFace =
    module F = SuitForge

    /// Höhe über der Augenlinie, halbe Breite, Tiefe vorn, Rücksprung zur Seite.
    let private outline =
        F.profile
            [| [| -124.; 14.; 66.; 22. |]; [| -118.; 28.; 80.; 40. |]; [| -112.; 37.; 88.; 55. |]; [| -103.; 45.; 93.; 68. |]
               [| -90.; 52.5; 91.; 78. |]; [| -75.; 58.; 92.; 84. |]; [| -60.; 62.; 92.5; 88. |]; [| -45.; 65.5; 93.; 90. |]
               [| -30.; 68.5; 92.5; 92. |]; [| -15.; 70.5; 91.5; 94. |]; [| 0.; 71.5; 90.; 95. |]; [| 15.; 72.; 92.5; 96. |]
               [| 35.; 72.5; 92.5; 97. |]; [| 50.; 72.; 88.5; 96. |]; [| 65.; 70.; 81.; 95. |]; [| 80.; 66.; 69.; 92. |] |]

    let private bell x = exp (-x * x)
    let private bridge =
        F.profile [| [| -57.; 0. |]; [| -53.5; 3.0 |]; [| -50.; 12.5 |]; [| -46.; 20.5 |]; [| -42.; 22.5 |]; [| -36.; 20. |]
                     [| -28.; 15.5 |]; [| -18.; 10.0 |]; [| -8.; 5.0 |]; [| 0.; 1.8 |]; [| 9.; 0. |] |]
    let private slim =
        F.profile [| [| -52.; 10.5 |]; [| -45.; 10.0 |]; [| -36.; 8.2 |]; [| -22.; 6.8 |]; [| 0.; 7.5 |]; [| 10.; 9.0 |] |]

    /// Weichteile über der Schädelform, nach vorn positiv.
    let private relief x y =
        let a = abs x
        let at cx cy sx sy = bell ((a - cx) / sx) * bell ((y - cy) / sy)
        (bridge y).[1] * bell (x / (slim y).[1])
        + 7.0 * at 12.0 -45.5 5.2 5.0                       // Nasenflügel
        - 2.5 * at 6.5 -51.5 3.2 2.0                        // Nasenlöcher
        - 9.0 * at 30.0 2.0 15.0 9.5 - 4.5 * at 15.5 1.5 6.0 7.0
        + 6.0 * at 31.0 -0.5 11.5 7.5                       // Augapfel unter den Lidern
        - 1.6 * at 31.0 9.5 13.0 2.4                        // Lidfalte
        + 4.2 * at 30.0 18.0 19.0 6.0 + 2.0 * bell (x / 14.) * bell ((y - 16.) / 9.)
        + 6.5 * at 46.0 -22.0 15.0 13.0                     // Jochbein
        - 2.2 * at 44.0 -52.0 14.0 14.0
        + 5.0 * bell (x / 23.) * bell ((y + 72.) / 17.)
        + 3.4 * bell (x / 15.) * bell ((y + 67.5) / 3.6) - 0.9 * bell (x / 2.6) * bell ((y + 63.) / 4.)
        + 4.2 * bell (x / 14.) * bell ((y + 79.5) / 4.4)
        - 3.6 * bell (x / 23.) * bell ((y + 73.2) / 1.7)
        - 2.6 * bell (x / 16.) * bell ((y + 91.) / 4.6)
        + 4.0 * bell (x / 15.) * bell ((y + 104.) / 8.5)

    let width y = (outline y).[1]

    /// Punkt der Haut. `turn` läuft von ihrer linken (-) zur rechten Seite (+).
    let point turn y =
        let r = outline y
        let x = r.[1] * sin turn
        let depth = r.[2] - r.[3] * System.Math.Pow(1.0 - cos turn, 1.12)
        Vec3(x, y, -(depth + relief x y))

    // Farbraster: eine Ecke je Farbprobe, zur Mitte hin dichter.
    let columns = 112
    let rows = 120
    let turnAt (i: int) =
        let s = 2.0 * float i / float (columns - 1) - 1.0
        1.2 * (0.78 * s + 0.22 * s * s * s)
    let heightAt (j: int) = -108.0 + 178.0 * float j / float (rows - 1)

    /// Zeilen, an denen Augen und Mund aus dem Gesicht geschnitten sind, und die Fuge zwischen den Lippen.
    let private brow, cheek, nostril, lips = 83, 65, 36, 23

    let private skinAt center = F.skin center (0.2, 10.) (fun turn y -> center + point turn y * 0.001)
    /// Ort und Normale jeder Ecke um die Kopfmitte. Alle Mienen teilen sie sich.
    let private lattice =
        lazy (
            let skin = skinAt Vec3.zero
            Array.init (rows * columns) (fun k ->
                let turn, y = turnAt (k % columns), heightAt (k / columns)
                skin.At turn y, F.normal skin turn y))

    /// Farben der Haut. Sie leuchtet leicht mit: Im Helm brennt Licht, sonst bliebe sie im Weltraum schwarz.
    let private colors =
        let hex (c: char) = if c <= '9' then int c - 48 else int c - 87
        let index (c: char) =
            if c >= 'a' then int c - 71 elif c >= 'A' then int c - 65
            elif c = '+' then 62 elif c = '-' then 63 else int c + 4
        let tones =
            Array.init 64 (fun i ->
                let part k =
                    let o = i * 6 + k * 2
                    System.Math.Pow(float (hex SilexPortrait.palette.[o] * 16 + hex SilexPortrait.palette.[o + 1]) / 255.0, 2.2)
                { R = part 0; G = part 1; B = part 2; Emissive = Materials.encode Materials.Chitin 0.26 })
        fun i j -> tones.[index SilexPortrait.rows.[j].[i]]

    /// Hautstreifen von Zeile `low` bis `high`. `source` nennt die Zeile, aus der die Farbe kommt,
    /// `shift` verschiebt die Ecke in Metern.
    let private strip (m: Cast) center low high (source: int -> int -> float) (shift: int -> int -> Vec3) =
        let first = m.Count
        for j in low .. high do
            for i in 0 .. columns - 1 do
                let place, normal = lattice.Value.[j * columns + i]
                let row = max 0. (min (float (rows - 1)) (source i j))
                let below = min (rows - 2) (int row)
                let t = row - float below
                let a, b = colors i below, colors i (below + 1)
                let color = { a with R = a.R + (b.R - a.R) * t; G = a.G + (b.G - a.G) * t; B = a.B + (b.B - a.B) * t }
                m.Corner(center + place + shift i j, normal, color) |> ignore
        m.Grid(first, columns, high - low + 1)
    let private own _ j = float j
    let private calm _ _ = Vec3.zero

    /// Augenpartie. `closing` senkt die Lider: 0 offen, 1 zu. Dazu wandert die Wimpernlinie im
    /// Farbraster nach unten, die Lidhaut darüber wird mitgezogen.
    let eyes (m: Cast) (center: Vec3) closing =
        let middle = 0.5 * float (columns - 1)
        let lashes = F.profile [| [| 15.; 74.9 |]; [| 19.; 75.9 |]; [| 24.; 75.6 |]; [| 30.; 74.8 |]; [| 35.; 73.6 |]; [| 39.; 72.7 |] |]
        let lower = F.profile [| [| 15.; 71.2 |]; [| 20.; 70.2 |]; [| 27.; 69.7 |]; [| 34.; 70.2 |]; [| 39.; 71.4 |] |]
        let source i j =
            let d = abs (float i - middle)
            let r = float j
            let top = (lashes d).[1]
            let line = top + ((lower d).[1] - top) * closing
            let crease = 79.0 + 3.0 * F.smooth 20. 34. d
            let from =
                if r < line - 1.3 || r > crease then r
                elif r < line + 1.6 then top + r - line
                else top + 1.6 + (r - line - 1.6) * (crease - top - 1.6) / (crease - line - 1.6)
            r + (from - r) * F.smooth 12.5 15.5 d * (1.0 - F.smooth 38. 42. d)
        strip m center cheek brow source calm

    /// Mund und Kinn, zwischen den Lippen klafft es in der Mitte `gap` Millimeter weit.
    let mouth (m: Cast) (center: Vec3) gap =
        let middle = 0.5 * float (columns - 1)
        let wide i = let d = (float i - middle) / 25.0 in sqrt (max 0.0 (1.0 - d * d))
        // Die Oberlippe hebt sich kaum, der Unterkiefer schwenkt nach unten und etwas zurück.
        let up i j = 0.16 * gap * wide i * (1.0 - F.smooth (float lips) 32. (float j))
        let down i j =
            let place, _ = lattice.Value.[j * columns + i]
            let jaw = 0.80 * exp (-(place.X / 0.036) ** 2.0)
            let t = F.smooth (float lips) 13. (float j)
            0.84 * gap * (wide i + (jaw - wide i) * t)
        let raised i j = Vec3(0., 0.001 * up i j, 0.)
        let sunk i j = let d = 0.001 * down i j in Vec3(0., -d, 0.16 * d)
        strip m center lips nostril own raised
        strip m center 0 lips own sunk
        if gap > 0.0 then
            // Dahinter liegen die obere Zahnreihe und das Dunkel.
            let dark = { R = 0.020; G = 0.007; B = 0.006; Emissive = Materials.encode Materials.Chitin 0.10 }
            let flesh = { dark with R = 0.105; G = 0.034; B = 0.028 }
            let teeth = { dark with R = 0.37; G = 0.335; B = 0.29 }
            let first = m.Count
            let left, right = int middle - 25, int middle + 26
            let place i = fst lattice.Value.[lips * columns + i] + center
            let rows =
                [| for back, share, lift, color in [| 0.0, 0.0, 0.0, flesh; 0.0035, 0.0, 0.0, flesh; 0.0036, 0.0, 0.0, teeth
                                                      0.0040, 0.0, 0.0030, teeth; 0.0052, 0.0, 0.0031, dark; 0.0060, 1.0, 0.0, dark
                                                      0.0030, 1.0, 0.0, flesh; 0.0, 1.0, 0.0, flesh |] ->
                       fun i ->
                           let top, bottom = place i + raised i lips, place i + sunk i lips
                           let y = max bottom.Y (top.Y + (bottom.Y - top.Y) * share - lift)
                           Vec3(top.X * (1.0 - 1.5 * back), y, top.Z + (bottom.Z - top.Z) * share + back), color |]
            for row in rows do
                for i in left .. right do
                    let p, color = row i
                    m.Corner(p, Vec3(0., 0., -1.), color) |> ignore
            m.Grid(first, right - left + 1, rows.Length)

    /// Übriges Gesicht, Haaransatz und Kopfhaube. `center` ist die Kopfmitte in Metern.
    let build (m: Cast) (center: Vec3) =
        let skin = skinAt center
        strip m center nostril cheek own calm
        strip m center brow (rows - 1) own calm
        // Haube rund ums Gesicht
        let hood = MeshColor.rubber 0.016 0.015 0.016
        for s in [| -1.0; 1.0 |] do F.sheet m skin (s * 1.19, s * 1.55, 6) (-108., 80., 24) (fun _ _ -> hood)
        F.sheet m skin (-1.25, 1.25, 30) (69.5, 80., 2) (fun _ _ -> hood)
        // Lose Strähnen, links mehr
        let hair = MeshColor.rgb 0.017 0.012 0.010
        let lock (thick: float) (points: (float * float * float)[]) =
            let line = points |> Array.map (fun (turn, y, lift) -> skin.At turn y + F.normal skin turn y * (lift * 0.001)) |> F.path 0.005
            let last = float (line.Length - 1)
            F.sweep m 5 line (fun i -> thick * 0.001 * (0.35 + 0.65 * sin (System.Math.PI * min 0.93 (0.25 + 0.75 * float i / last)))) (fun i -> F.tone hair (if i % 3 = 0 then 1.7 else 1.0))
        for k in 0 .. 5 do
            let d = float k
            lock (1.9 - 0.18 * d) [| -0.16 - 0.05 * d, 70., 2.; -0.44 - 0.055 * d, 52. - d, 4.; -0.70 - 0.045 * d, 24. - 2. * d, 3.5; -0.88 - 0.025 * d, -8. - 3. * d, 2.5; -0.86 - 0.02 * d, -34. + 4. * d, 1.5 |]
        for k in 0 .. 2 do
            let d = float k
            lock (1.5 - 0.25 * d) [| 0.40 + 0.09 * d, 69., 2.; 0.62 + 0.08 * d, 52., 3.; 0.79 + 0.07 * d, 34. - 3. * d, 2.; 0.88 + 0.06 * d, 14. - 5. * d, 1. |]
