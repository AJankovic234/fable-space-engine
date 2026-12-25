namespace SpaceEngine

// =====================================================================================
//  SilexHead.fs  -  Kopf und Helm
//
//  Der Helm ist über zwei Winkel gebaut, deren Pole an den Ohren liegen: So laufen die
//  Blechfugen wie auf dem Charakterbild von den Ohrmuscheln über die Schale. Das klare
//  Visier ist ein eigenes Netz, dahinter sitzt ein echtes Gesicht.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexHead =
    module F = SuitForge
    module S = SilexSuit

    let private deg = System.Math.PI / 180.0
    /// Mitte des Kopfs zwischen den Ohren, im Beckenmaß.
    let private center = Vec3(0., 0.655, 0.)
    /// Drehpunkt auf der Halswirbelsäule.
    let private pivot = Vec3(0., 0.50, 0.)

    let private bell x = exp (-x * x)

    /// Helmschale: `rise` läuft in der Mittelebene von vorn (0) über den Scheitel (90°) nach hinten,
    /// `side` zur rechten (+) oder linken Seite. `grow` weitet die Schale.
    let private shell grow =
        F.skin center (0.8, 0.2) (fun rise side ->
            let level = System.Math.Pow(max 0.0 (cos side), 0.86)
            let c, s = cos rise, sin rise
            let chin = 0.15 * bell ((rise / deg + 46.) / 25.) * bell (side / deg / 40.)
            let k = level * (1.0 + chin)
            center + Vec3((0.1085 + grow) * sin side,
                          (if s > 0.0 then 0.137 + grow else 0.129 + grow) * k * s,
                          -(if c > 0.0 then 0.136 + grow else 0.133 + grow) * k * c))
    let private hull = shell 0.0
    let private d points = points |> Array.map (fun (a, b) -> a * deg, b * deg)
    let private both points =
        Array.append points (points |> Array.rev |> Array.map (fun (a, b) -> a, -b))

    /// Rand der Gesichtsöffnung, rechte Hälfte von der Stirn zum Kinn.
    let private opening = both [| 13.0, 11.; 18.0, 17.; 18.5, 40.; 16.0, 55.; 6.0, 61.5; -9.0, 61.0; -22.0, 52.; -35.0, 34.; -41.5, 20.; -40.5, 11. |]

    let private insideOpening rise side =
        let mutable hit = false
        let n = opening.Length
        for i in 0 .. n - 1 do
            let (a0, b0), (a1, b1) = opening.[i], opening.[(i + 1) % n]
            if (b0 > side) <> (b1 > side) && rise < (a1 - a0) * (side - b0) / (b1 - b0) + a0 then hit <- not hit
        hit

    let helmet () : MeshData =
        let m = Cast()
        // Dunkle Grundschale, vorn offen
        let first = m.Count
        let columns, rows = 90, 44
        for j in 0 .. rows do
            let side = (-86.0 + 172.0 * float j / float rows) * deg
            for i in 0 .. columns do
                let rise = 4.0 * float i * deg
                m.Corner(hull.At rise side, F.normal hull rise side, S.gum) |> ignore
        for j in 0 .. rows - 1 do
            for i in 0 .. columns - 1 do
                let rise = 4.0 * (float i + 0.5)
                let rise = if rise > 180.0 then rise - 360.0 else rise
                let side = -86.0 + 172.0 * (float j + 0.5) / float rows
                if not (insideOpening rise (side * 0.96)) && not (insideOpening (rise * 0.9 + 0.5) side) then
                    let a = first + j * (columns + 1) + i
                    m.Face(a, a + 1, a + columns + 2)
                    m.Face(a, a + columns + 2, a + columns + 1)
        // Innenfutter
        F.sheet m (F.inner (shell -0.006)) (0.0, 360.0 * deg, 48) (-86.0 * deg, 86.0 * deg, 24) (fun _ _ -> F.tone S.gum 1.3)

        let armour = { S.armour with Rise = 0.012; Sink = 0.010; Bevel = 0.0026; Round = 0.006 }
        let plate color outline = F.plate m hull { armour with Face = color } (d outline)
        let pair color outline =
            plate color outline
            plate color (outline |> Array.map (fun (a, b) -> a, -b))
        let iron, pale, dark = S.iron, S.ironPale, S.ironDark
        // Vorderbleche, Mittelsteg, Scheitel, Seiten, Hinterkopf, Nacken: Fugen drei Millimeter breit
        pair iron [| 19.0, 15.3; 19.6, 41.; 17.0, 55.; 23.0, 62.5; 42.0, 62.5; 59.7, 45.6; 59.7, 15.8; 47.0, 18.3; 26.5, 14.3 |]
        F.plate m hull { armour with Rise = 0.019; Face = F.tone iron 1.05 }
            (d (both [| 14.0, 10.5; 18.4, 14.1; 26., 13.1; 47., 17.1; 60.2, 14.6 |]))
        F.plate m hull { armour with Rise = 0.0205; Sink = -0.017; Face = dark; Rim = pale; Bevel = 0.0012; Round = 0.003 }
            (d (both [| 16.5, 9.; 25.5, 7.5 |]))
        F.groove m hull 0.0196 pale (d [| 60.0, 9.; 44., 10.5; 37., 7.5; 37., -7.5; 44., -10.5; 60.0, -9. |])
        F.plate m hull { armour with Rise = 0.0202; Sink = -0.017; Face = dark; Rim = pale; Bevel = 0.0010; Round = 0.002 }
            (d [| 29.0, 3.; 29.0, 9.5; 33.0, 9.8; 33.0, 3. |])
        plate iron (both [| 61.4, 14.; 61.2, 39.5; 105.4, 39.5 |])
        pair (F.tone iron 0.94) [| 60.9, 46.6; 43.4, 63.5; 47., 70.; 72., 71.; 105.4, 62.; 105.4, 40.7; 61.2, 40.7 |]
        plate (F.tone iron 0.96) (both [| 106.6, 39.5; 157.8, 34.5 |])
        pair iron [| 106.6, 40.7; 106.6, 62.; 128., 70.5; 151., 68.; 157.8, 53.; 157.8, 35.7 |]
        plate iron (both [| 159., 34.5; 199., 31.5; 212., 21. |])
        pair (F.tone iron 0.92) [| 159., 35.7; 159., 53.; 152.4, 68.8; 176., 72.5; 206., 62.; 212.4, 35.; 200.5, 32.7 |]
        pair (F.tone iron 0.96) [| 213.6, 35.; 207.4, 62.; 216., 71.5; 262., 73.; 287., 68.; 286., 50.; 258., 41.; 236., 33. |]

        // Pfosten neben der Öffnung, Kieferplatte, Kinnbügel
        pair (F.tone iron 1.08) [| 16., 57.; 22., 62.5; 24., 70.; 6., 73.; -14., 73.; -10., 63.; 6., 63.5 |]
        let jaw = { armour with Rise = 0.016; Face = F.tone iron 1.10 }
        let pairWith finish outline =
            F.plate m hull finish (d outline)
            F.plate m hull finish (d (outline |> Array.map (fun (a, b) -> a, -b)))
        pairWith jaw [| -11., 63.; -16., 73.; -42., 75.; -62., 66.; -62., 50.; -46., 41.; -36., 37.5; -23., 53.5 |]
        pairWith { armour with Rise = 0.0145; Face = iron } [| -38.0, 34.5; -47., 38.5; -62., 47.; -76., 41.; -76., 20.; -64., 12.; -43., 12.; -43.0, 20. |]
        for s in [| 1.0; -1.0 |] do
            let at a b = a * deg, s * b * deg
            let bolt a b lift r = let u, v = at a b in F.bolt m hull u v lift r S.steel
            bolt 19.0 65.5 0.012 0.0050
            bolt -8.5 67.0 0.012 0.0034
            bolt -56.0 24.0 0.0145 0.0060
            bolt -51.0 34.0 0.0145 0.0036
            bolt -40.0 43.0 0.016 0.0040
            F.groove m hull 0.0166 pale [| at -24. 56.; at -36. 66.; at -52. 66. |]
            F.plate m hull { jaw with Rise = 0.0172; Sink = -0.014; Face = dark; Rim = pale; Bevel = 0.0010; Round = 0.003 }
                [| at -33. 57.; at -30. 62.; at -39. 68.; at -44. 65. |]
            F.line m hull 0.0124 0.0014 pale [| at 27. 44.; at 38. 36. |]
            F.line m hull 0.0124 0.0012 pale [| at 45. 30.; at 52. 24. |]

            // Ohrmuschel: Ringe um einen Lautsprecher
            let axis = Vec3(s, 0., 0.)
            F.turned m 40 (center + Vec3(s * 0.0885, -0.004, 0.004)) axis
                [| 0.0490, 0.000, S.flank; 0.0490, 0.0255, S.bare; 0.0462, 0.0285, iron; 0.0385, 0.0300, S.flank
                   0.0385, 0.0265, S.gum; 0.0350, 0.0265, S.flank; 0.0350, 0.0325, S.bare; 0.0330, 0.0345, F.tone iron 1.1
                   0.0225, 0.0360, S.flank; 0.0225, 0.0320, S.gum; 0.0190, 0.0320, S.flank; 0.0190, 0.0365, S.bare
                   0.0178, 0.0377, dark; 0.0095, 0.0377, S.bare; 0.0085, 0.0400, S.steel; 0.0, 0.0400, S.steel |]
            for k in 0 .. 5 do
                let a = float k * 60.0 * deg + 0.4
                let p = center + Vec3(s * 0.1177, -0.004 + 0.0424 * sin a, 0.004 + 0.0424 * cos a)
                F.turned m 8 p axis [| 0.0026, 0., S.flank; 0.0026, 0.0014, S.steel; 0., 0.0014, S.steel |]
            // Kleine Arbeitsleuchte über dem Ohr
            let lamp = center + Vec3(s * 0.1130, 0.050, -0.044)
            F.block m lamp Vec3.unitX Vec3.unitY Vec3.unitZ (Vec3(0.0062, 0.0080, 0.0210)) 0.0025 dark pale
            F.turned m 14 (lamp + Vec3(0., 0., -0.0205)) -Vec3.unitZ
                [| 0.0058, 0., S.bare; 0.0058, 0.0026, S.bare; 0.0043, 0.0030, MeshColor.glow 0.80 0.90 1.0 1.0; 0.0, 0.0026, S.steel |]

        // Stirnschrift, mitten auf dem rechten Vorderblech
        let brow = { At = (fun side rise -> hull.At rise side); Out = -hull.Out }
        F.stencil m brow 0.0128 (34.5 * deg) (29.5 * deg) -1.0 0.0 0.0165 S.chalk "SILEX"

        // Atemventil am Kinn
        let front = Vec3(0., -0.1115, -0.1265) + center
        let up = Vec3.normalize (Vec3(0., 0.90, -0.44))
        let out = Vec3.normalize (Vec3(0., -0.44, -0.90))
        let block dx dy dz hx hy hz bevel face rim =
            F.block m (front + Vec3.unitX * dx + up * dy + out * dz) Vec3.unitX up out (Vec3(hx, hy, hz)) bevel face rim
        block 0. -0.001 -0.004 0.0250 0.0205 0.0140 0.007 (F.tone iron 1.12) S.bare
        block 0. 0.008 0.0085 0.0155 0.0085 0.0055 0.003 iron S.bare
        block 0. -0.0095 0.0075 0.0180 0.0075 0.0055 0.003 dark S.ironPale
        for k in -1 .. 1 do block (0.0085 * float k) -0.0095 0.0132 0.0026 0.0055 0.0010 0.0005 S.gum S.steel
        for s in [| 1.0; -1.0 |] do block (s * 0.0345) -0.002 -0.0060 0.0070 0.0155 0.0105 0.003 dark pale

        // Dichtung rund um das Visier
        let seal = Array.append opening [| opening.[0] |] |> d
        let seal =
            [| for i in 0 .. seal.Length - 2 do
                   for k in 0 .. 5 ->
                       let t = float k / 6.0
                       let (a0, b0), (a1, b1) = seal.[i], seal.[i + 1]
                       let u, v = a0 + (a1 - a0) * t, b0 + (b1 - b0) * t
                       hull.At u v + F.normal hull u v * 0.0062
               yield hull.At (fst seal.[0]) (snd seal.[0]) + F.normal hull (fst seal.[0]) (snd seal.[0]) * 0.0062 |]
        F.sweep m 8 seal (fun _ -> 0.0052) (fun _ -> F.tone S.gum 1.2)

        SilexFace.build m center
        F.build pivot m

    let private expression (shape: Cast -> Vec3 -> float -> unit) amount =
        let m = Cast()
        shape m center amount
        F.build pivot m
    /// Augen von offen bis geschlossen.
    let lids () = [| 0.; 0.35; 0.7; 1. |] |> Array.map (expression SilexFace.eyes)
    /// Mund von geschlossen bis weit offen.
    let mouths () = [| 0.; 1.1; 2.3; 3.6; 5.0; 6.6; 8.4 |] |> Array.map (expression SilexFace.mouth)

    let visor () : MeshData =
        let m = Cast()
        F.pane m hull 0.0075 0.004 (MeshColor.glass 0.10 0.17 0.20 0.0) 0.004 (d opening)
        F.build pivot m
