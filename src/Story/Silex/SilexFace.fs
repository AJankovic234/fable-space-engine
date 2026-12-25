namespace SpaceEngine

// =====================================================================================
//  SilexFace.fs  -  Claires Gesicht
//
//  Die Form ist aus Messwerten gebaut: Schädelkontur, dazu Nase, Lider, Jochbein und
//  Lippen als weiche Erhebungen. Die Farben stammen vom Charakterbild (SilexPortrait).
//  Maße in Millimetern, Ursprung zwischen den Ohren auf Höhe der Augen, vorn ist -Z.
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

    /// Gesicht, Haaransatz und Kopfhaube, `center` ist die Kopfmitte in Metern. Die Haut
    /// leuchtet leicht mit: Im Helm brennt Licht, sonst bliebe sie im Weltraum schwarz.
    let build (m: Cast) (center: Vec3) =
        let skin = F.skin center (0.2, 10.) (fun turn y -> center + point turn y * 0.001)
        let hex (c: char) = if c <= '9' then int c - 48 else int c - 87
        let index (c: char) =
            if c >= 'a' then int c - 71 elif c >= 'A' then int c - 65
            elif c = '+' then 62 elif c = '-' then 63 else int c + 4
        let colors =
            Array.init 64 (fun i ->
                let part k =
                    let o = i * 6 + k * 2
                    System.Math.Pow(float (hex SilexPortrait.palette.[o] * 16 + hex SilexPortrait.palette.[o + 1]) / 255.0, 2.2)
                { R = part 0; G = part 1; B = part 2; Emissive = Materials.encode Materials.Chitin 0.26 })
        let first = m.Count
        for j in 0 .. rows - 1 do
            let row = SilexPortrait.rows.[j]
            for i in 0 .. columns - 1 do
                let turn, y = turnAt i, heightAt j
                m.Corner(skin.At turn y, F.normal skin turn y, colors.[index row.[i]]) |> ignore
        m.Grid(first, columns, rows)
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
