namespace SpaceEngine

// =====================================================================================
//  SilexSuit.fs  -  Claires Anzug, gebaut nach ihrem Charakterbild
//
//  Abgenutzter, olivgrauer Panzer über dunklem Stoff: zweiteilige Brustplatte mit ihrem
//  Rufnamen, Spange mit Atemschläuchen, Bauchplatten, Gurtzeug, Holster, Knie- und
//  Schienbeinschutz. Rumpfteile stehen im Beckenmaß (Ursprung zwischen den Hüften),
//  Gliedmaßen hängen vom Gelenk entlang -Y. Linke Teile sind gespiegelte rechte, nur
//  Schrift, Kerben und Holster gibt es einmal.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexSuit =
    module F = SuitForge

    let internal iron = MeshColor.rgb 0.122 0.117 0.101
    let internal ironPale = MeshColor.rgb 0.162 0.158 0.142
    let internal ironDark = MeshColor.rgb 0.055 0.055 0.053
    let internal olive = MeshColor.rgb 0.072 0.072 0.043
    let internal bare = MeshColor.metal 0.43 0.415 0.375
    let internal flank = MeshColor.rgb 0.028 0.028 0.027
    let internal steel = MeshColor.metal 0.235 0.24 0.245
    let internal cloth = MeshColor.rubber 0.036 0.037 0.044
    let internal oliveCloth = MeshColor.rubber 0.074 0.078 0.046
    let internal webbing = MeshColor.rubber 0.094 0.072 0.044
    let internal leather = MeshColor.rubber 0.082 0.050 0.030
    let internal gum = MeshColor.rubber 0.012 0.012 0.014
    let internal chalk = MeshColor.rgb 0.64 0.63 0.57

    let internal armour =
        { Face = iron; Rim = bare; Wall = flank
          Rise = 0.010; Sink = 0.008; Bevel = 0.0028; Crown = 0.0; Round = 0.007 }
    /// Aufgenähter Stoff statt Blech: flach, ohne blanke Kante.
    let private patch color =
        { armour with Face = color; Rim = F.tone color 1.25; Wall = F.tone color 0.5; Rise = 0.0035; Sink = 0.003; Bevel = 0.0015 }

    let private deg = System.Math.PI / 180.0
    let private both action = for s in [| 1.0; -1.0 |] do action s
    let private side s outline = outline |> Array.map (fun (u, v) -> s * u, v)
    let private fabric seed bend angle y = F.tone cloth (1.0 + 78.0 * F.creases seed bend angle y)
    let private smoothRows rows = F.limb rows F.flat

    /// Steckschnalle: zwei Backen und der Steg dazwischen.
    let private buckle m s u v turn lift (w: float) (h: float) =
        let p, x, y, n = F.frame s u v turn
        for k in [| -1.0; 1.0 |] do
            F.block m (p + x * (k * w * 0.68) + n * (lift + 0.0045)) x y n (Vec3(w * 0.30, h, 0.0045)) 0.0018 steel bare
        F.block m (p + n * (lift + 0.0035)) x y n (Vec3(w * 0.46, h * 0.66, 0.0040)) 0.0014 (F.tone steel 0.55) steel

    /// Tasche mit Klappe und Knopf.
    let private pouch m s u v turn (half: Vec3) color =
        F.fitting m s u v turn 0.002 half 0.006 color (F.tone color 1.35)
        let p, x, y, n = F.frame s u v turn
        F.block m (p + y * (half.Y * 0.46) + n * (half.Z + 0.0045)) x y n (Vec3(half.X * 1.05, half.Y * 0.58, half.Z * 1.06)) 0.005 (F.tone color 0.86) (F.tone color 1.45)
        F.block m (p + y * (half.Y * -0.02) + n * (half.Z * 2.0 + 0.006)) x y n (Vec3(0.0055, 0.0065, 0.0022)) 0.001 steel bare

    // ---------------------------------------------------------------------------------
    //  Brust, Kragen, Rückengerät
    // ---------------------------------------------------------------------------------

    let private waistBend y = 0.9 * F.smooth 0.30 0.16 y
    let private torso =
        F.limb
            [| [| 0.045; 0.126; 0.095; 0.101; 0.; 0. |]
               [| 0.12; 0.122; 0.092; 0.096; 0.; 0. |]
               [| 0.20; 0.131; 0.098; 0.102; 0.; 0. |]
               [| 0.28; 0.144; 0.106; 0.110; 0.; 0. |]
               [| 0.36; 0.152; 0.104; 0.114; 0.; 0. |]
               [| 0.42; 0.150; 0.088; 0.108; 0.; 0. |]
               [| 0.455; 0.118; 0.072; 0.092; 0.; 0. |]
               [| 0.482; 0.080; 0.064; 0.074; 0.; 0. |]
               [| 0.490; 0.050; 0.046; 0.048; 0.; 0. |] |]

    /// Brustpanzer über (Winkel, Höhe). Jede Hälfte wölbt sich für sich, an der Querkante
    /// knickt die Fläche zur Taille zurück.
    let private breast (depth: float[][]) =
        let depth = F.profile depth
        F.skin (Vec3(0., 0.32, 0.)) (0.4, 0.35) (fun angle y ->
            let a = abs angle
            let g x = exp (-x * x)
            let bulge = 1.0 + 0.11 * g ((a - 0.44) / 0.31) * F.smooth 0.445 0.36 y - 0.035 * g (a / 0.13)
            Vec3((0.158 + 0.004 * bulge) * sin angle, y, -(depth y).[1] * cos angle * bulge))
    let private upperBreast =
        breast [| [| 0.29; 0.146 |]; [| 0.318; 0.143 |]; [| 0.36; 0.134 |]; [| 0.40; 0.117 |]; [| 0.44; 0.095 |]; [| 0.47; 0.082 |] |]
    let private lowerBreast =
        breast [| [| 0.235; 0.104 |]; [| 0.265; 0.121 |]; [| 0.295; 0.137 |]; [| 0.318; 0.1435 |]; [| 0.34; 0.148 |] |]

    let private rib =
        smoothRows [| [| 0.16; 0.143; 0.114; 0.112; 0.; 0. |]; [| 0.21; 0.149; 0.119; 0.116; 0.; 0. |]
                      [| 0.26; 0.156; 0.124; 0.120; 0.; 0. |]; [| 0.29; 0.160; 0.126; 0.122; 0.; 0. |] |]
    let private throat =
        smoothRows [| [| 0.385; 0.150; 0.112; 0.11; 0.; 0. |]; [| 0.43; 0.118; 0.104; 0.10; 0.; 0. |]; [| 0.485; 0.094; 0.090; 0.09; 0.; 0. |] |]
    let private collar =
        smoothRows [| [| 0.445; 0.098; 0.092; 0.098; 0.; 0. |]; [| 0.50; 0.102; 0.095; 0.101; 0.; 0. |]; [| 0.54; 0.108; 0.099; 0.106; 0.; 0. |] |]

    /// Gerät auf dem Rücken: zwei Flaschen unter Schalen, seitlich die Kaltgasdüsen.
    let private pack m =
        let x, y, z = Vec3.unitX, Vec3.unitY, Vec3.unitZ
        let block px py pz hx hy hz bevel face rim = F.block m (Vec3(px, py, pz)) x y z (Vec3(hx, hy, hz)) bevel face rim
        block 0. 0.312 0.132 0.122 0.136 0.027 0.012 ironDark (F.tone iron 1.1)
        both (fun s ->
            // Flasche mit gewölbten Böden
            let top, bottom = 0.452, 0.178
            let line = F.path 0.008 [| Vec3(s * 0.057, bottom, 0.172); Vec3(s * 0.057, top, 0.172) |]
            F.sweep m 20 line (fun i ->
                let d = min (line.[i].Y - bottom) (top - line.[i].Y)
                let t = min 1.0 (d / 0.034)
                0.006 + 0.034 * sqrt (max 0.0 (1.0 - (1.0 - t) * (1.0 - t)))) (fun _ -> F.tone steel 0.72)
            let shell = F.skin (Vec3(s * 0.057, 0.3, 0.172)) (0., 0.3) (fun a v -> Vec3(s * (0.057 + 0.043 * sin a), v, 0.172 + 0.043 * cos a))
            F.plate m shell { armour with Rise = 0.007; Sink = 0.004 }
                [| -0.75, 0.262; -0.55, 0.238; 0.7, 0.238; 1.35, 0.262; 1.35, 0.372; 0.9, 0.400; -0.55, 0.400; -0.75, 0.378 |]
            F.groove m shell 0.0078 ironPale [| -0.55, 0.300; 0.5, 0.300; 0.8, 0.318; 1.32, 0.318 |]
            for v in [| 0.252; 0.386 |] do F.bolt m shell 0.55 v 0.007 0.0042 steel
            for v in [| 0.214; 0.424 |] do
                F.strap m shell 0.015 0.003 webbing [| for i in 0 .. 12 -> -1.5 + 3.6 * float i / 12.0, v |]
            block (s * 0.120) 0.315 0.158 0.009 0.118 0.012 0.003 ironPale bare
            // Düsenköpfe an den vier Ecken
            for v, dir in [| 0.196, -1.0; 0.436, 1.0 |] do
                block (s * 0.128) v 0.163 0.021 0.019 0.022 0.005 iron bare
                for d in [| Vec3(s, 0., 0.); Vec3(0., 0., 1.); Vec3(0., dir, 0.) |] do
                    let p = Vec3(s * 0.128, v, 0.163) + Vec3(d.X * 0.021, d.Y * 0.019, d.Z * 0.022)
                    F.sweep m 10 [| p; p + d * 0.004; p + d * 0.013 |] (fun i -> [| 0.0055; 0.0060; 0.0092 |].[i]) (fun i -> F.tone steel (if i = 2 then 0.35 else 0.9))
            // Anschluss der Atemschläuche
            let port = Vec3(s * 0.116, 0.205, 0.118)
            F.sweep m 14 [| port + Vec3(0., 0., 0.02); port; port - Vec3(-s * 0.006, 0., 0.016) |] (fun _ -> 0.0175) (fun _ -> steel))
        block 0. 0.325 0.196 0.0165 0.112 0.016 0.005 iron bare
        for v in [| 0.235; 0.325; 0.415 |] do
            block 0. v 0.2135 0.0125 0.016 0.003 0.0015 ironDark ironPale
        block 0. 0.451 0.176 0.030 0.008 0.014 0.003 ironPale bare
        // Kontrollleuchte im Kopfstück
        block 0. 0.451 0.1905 0.012 0.0028 0.0012 0.0006 (MeshColor.glow 0.55 1.0 0.80 1.0) (MeshColor.glow 0.55 1.0 0.80 1.0)

    let chest () : MeshData =
        let m = Cast()
        F.sleeve m (torso (F.creases 0.7 waistBend)) 0.045 0.490 52 56 (fabric 0.7 waistBend)
        // Hals: enge Gummiringe
        let neck = F.path 0.0042 [| Vec3(0., 0.468, 0.); Vec3(0., 0.565, -0.006) |]
        F.sweep m 30 neck (fun i -> if i % 2 = 0 then 0.0575 else 0.0535) (fun i -> F.tone gum (if i % 2 = 0 then 2.2 else 0.7))

        // Brustplatte: dunkler Grund, darauf je Hälfte drei Felder
        F.plate m upperBreast { armour with Face = gum; Rim = gum; Wall = gum; Rise = 0.003; Sink = 0.02 }
            [| -0.12, 0.27; 0.12, 0.27; 0.12, 0.425; -0.12, 0.425 |]
        both (fun s ->
            let cut = side s
            F.plate m upperBreast { armour with Sink = 0.016 }
                (cut [| 0.062, 0.3175; 0.47, 0.3175; 0.87, 0.353; 1.30, 0.375; 1.30, 0.400; 1.02, 0.423; 0.68, 0.4385; 0.30, 0.430; 0.15, 0.402; 0.062, 0.384 |])
            F.plate m lowerBreast { armour with Sink = 0.016; Face = F.tone iron 0.94 }
                (cut [| 0.062, 0.3135; 0.462, 0.3135; 0.422, 0.286; 0.422, 0.2455; 0.23, 0.2535; 0.062, 0.272 |])
            F.plate m lowerBreast { armour with Face = MeshColor.rgb 0.020 0.021 0.023; Rim = ironPale; Rise = 0.0085; Sink = 0.02 }
                (cut [| 0.505, 0.3135; 0.88, 0.347; 1.33, 0.369; 1.44, 0.330; 1.34, 0.285; 0.92, 0.2555; 0.455, 0.2435; 0.455, 0.286 |])
            // Kohlefaser: schräge Bahnen auf dem äußeren Feld
            for i in 0 .. 15 do
                let v = 0.252 + 0.0066 * float i
                let right = min 1.36 (1.02 + 0.055 * float i)
                let left = 0.49 + 0.016 * float (max 0 (i - 8)) * 2.2
                let high u = v + 0.030 * (u - 0.49)
                if i < 10 || right - left > 0.2 then
                    F.line m lowerBreast 0.0091 0.0026 (MeshColor.rgb 0.062 0.064 0.068)
                        (cut [| left, high left; right, high right |])
            F.groove m upperBreast 0.0106 ironPale (cut [| 1.03, 0.421; 0.86, 0.383; 1.02, 0.361 |])
            F.bolt m upperBreast (s * 1.10) 0.396 0.010 0.0040 steel
            F.bolt m upperBreast (s * 0.62) 0.4265 0.010 0.0034 steel
            // Kratzer im Lack
            for u, v, a, b in [| 0.30, 0.332, 0.17, 0.018; 0.44, 0.331, -0.13, 0.021; 0.84, 0.385, 0.05, 0.017 |] do
                F.line m upperBreast 0.0108 0.0011 ironPale [| s * u, v; s * (u + a), v + b |])

        // Halsstück und Steg zwischen den Hälften
        F.plate m throat { armour with Rise = 0.014; Sink = 0.02; Face = F.tone iron 1.06 }
            [| -0.60, 0.480; 0.60, 0.480; 0.70, 0.455; 0.30, 0.407; -0.30, 0.407; -0.70, 0.455 |]
        F.groove m throat 0.0146 ironPale [| -0.24, 0.409; -0.18, 0.428; 0.18, 0.428; 0.24, 0.409 |]
        both (fun s -> F.bolt m throat (s * 0.50) 0.466 0.014 0.0036 steel)
        F.fitting m upperBreast 0. 0.389 0. 0.003 (Vec3(0.0105, 0.0125, 0.0055)) 0.002 (F.tone iron 1.1) bare
        F.fitting m upperBreast 0. 0.352 0. 0.002 (Vec3(0.0052, 0.020, 0.0032)) 0.001 ironDark ironPale

        // Rufname rechts, Schwinge links
        F.stencil m upperBreast 0.0108 0.450 0.3745 -1.0 0.04 0.0195 chalk "SILEX"
        let badge = F.mark m upperBreast
        badge 0.0107 (MeshColor.rgb 0.040 0.040 0.038)
            [| -0.36, 0.408; -0.50, 0.4155; -0.64, 0.406; -0.655, 0.378; -0.55, 0.352; -0.505, 0.346; -0.46, 0.352; -0.35, 0.380 |]
        for low, k in [| 0.371, 1.0; 0.3605, 0.78 |] do
            for s in [| 1.0; -1.0 |] do
                let u d = -0.505 + s * d * k
                badge 0.0112 (F.tone chalk 0.52)
                    [| u 0.0, low; u 0.118, low + 0.021; u 0.118, low + 0.0285; u 0.0, low + 0.0078 |]
        badge 0.0112 (F.tone chalk 0.52) [| -0.485, 0.398; -0.505, 0.4045; -0.525, 0.398; -0.505, 0.3915 |]

        // Spange unter der Brust, seitlich mit Gurten geschlossen
        both (fun s ->
            let cut = side s
            F.plate m rib { armour with Face = ironPale; Rise = 0.011; Sink = 0.016 }
                (cut [| 0.17, 0.243; 0.36, 0.2425; 0.62, 0.233; 0.95, 0.246; 1.36, 0.268; 1.44, 0.230; 1.32, 0.198; 0.82, 0.180; 0.46, 0.203; 0.17, 0.212 |])
            F.groove m rib 0.0116 ironPale (cut [| 0.84, 0.182; 0.80, 0.206; 0.90, 0.243 |])
            F.bolt m rib (s * 1.02) 0.222 0.011 0.0044 steel
            F.bolt m rib (s * 1.26) 0.246 0.011 0.0036 steel
            for v in [| 0.262; 0.214 |] do
                F.strap m rib 0.030 0.0055 webbing (cut [| 1.42, v; 2.6, v |])
                F.fitting m rib (s * 1.52) v 0. 0.004 (Vec3(0.011, 0.0185, 0.0045)) 0.002 steel bare
                F.fitting m rib (s * 1.76) v 0. 0.004 (Vec3(0.005, 0.0185, 0.0035)) 0.0015 (F.tone steel 0.7) bare
            // Atemschlauch vom Brustanschluss zum Rücken
            let port = Vec3(s * 0.068, 0.208, -0.108)
            let out = Vec3.normalize (Vec3(s * 0.42, -0.30, -0.86))
            F.sweep m 16 [| port; port + out * 0.026; port + out * 0.030; port + out * 0.040 |] (fun i -> [| 0.0205; 0.0205; 0.0172; 0.0166 |].[i]) (fun i -> if i < 2 then ironPale else steel)
            let from = port + out * 0.038
            F.hose m 0.0128 (MeshColor.rgb 0.105 0.104 0.098)
                [| from; from + out * 0.022; Vec3(s * 0.122, 0.142, -0.166); Vec3(s * 0.158, 0.104, -0.112)
                   Vec3(s * 0.176, 0.106, -0.022); Vec3(s * 0.160, 0.150, 0.062); Vec3(s * 0.118, 0.203, 0.106) |])
        F.plate m rib { armour with Face = ironPale; Rise = 0.019; Sink = 0.004 }
            [| -0.21, 0.271; 0.21, 0.271; 0.29, 0.246; 0.19, 0.217; -0.19, 0.217; -0.29, 0.246 |]
        both (fun s -> F.groove m rib 0.0196 bare [| s * 0.075, 0.262; s * 0.115, 0.232 |])

        // Schulterblätter neben dem Rückengerät
        both (fun s ->
            F.plate m (torso F.flat) { armour with Rise = 0.012; Sink = 0.01 }
                (side s [| 1.78, 0.425; 2.40, 0.432; 2.40, 0.330; 2.1, 0.300; 1.72, 0.318; 1.66, 0.372 |]))
        pack m

        // Kragenring, vorn offen
        F.sheet m (F.inner collar) (0.55, 2.0 * System.Math.PI - 0.55, 40) (0.45, 0.535, 3) (fun _ _ -> gum)
        both (fun s ->
            let ring outline f = F.plate m collar { armour with Rise = 0.013; Sink = 0.002; Face = f } (side s outline)
            ring [| 0.60, 0.470; 0.55, 0.516; 0.70, 0.534; 1.22, 0.537; 1.26, 0.462; 0.80, 0.456 |] (F.tone iron 1.05)
            ring [| 1.31, 0.456; 1.28, 0.537; 2.20, 0.537; 2.26, 0.456 |] iron
            F.bolt m collar (s * 1.02) 0.512 0.013 0.0046 steel
            F.groove m collar 0.0136 ironPale (side s [| 0.86, 0.462; 0.80, 0.500; 0.86, 0.534 |]))
        F.plate m collar { armour with Rise = 0.013; Sink = 0.002 }
            [| 2.31, 0.456; 2.25, 0.537; 4.03, 0.537; 3.97, 0.456 |]

        // Schultergurte: doppelt gelegt, vorn die Stahlschnalle
        both (fun s ->
            let x = s * 0.099
            let line = F.path 0.009 [| Vec3(s * 0.091, 0.417, -0.121); Vec3(s * 0.094, 0.443, -0.106); Vec3(x, 0.470, -0.076)
                                       Vec3(x, 0.484, -0.022); Vec3(x, 0.477, 0.036); Vec3(x, 0.452, 0.088); Vec3(x, 0.425, 0.118) |]
            let up =
                line |> Array.mapi (fun i p ->
                    let t = Vec3.normalize (line.[min (line.Length - 1) (i + 1)] - line.[max 0 (i - 1)])
                    let out = Vec3(s * 0.12, p.Y - 0.36, p.Z)
                    Vec3.normalize (out - t * Vec3.dot out t))
            F.ribbon m 0.046 0.010 webbing line up
            for i, long, high in [| 9, 3, 0.017; 15, 2, 0.016; 21, 3, 0.017 |] do
                F.ribbon m 0.049 high (F.tone webbing 1.12) line.[i - long .. i + long] up.[i - long .. i + long]
            for i, w, l, h in [| 1, 0.024, 0.0135, 0.0075; 4, 0.026, 0.0105, 0.0095 |] do
                let t = Vec3.normalize (line.[i + 1] - line.[i])
                F.block m (line.[i] + up.[i] * (0.010 + h * 0.5)) (Vec3.normalize (Vec3.cross t up.[i])) t up.[i] (Vec3(w, l, h)) 0.0025 steel bare
                F.block m (line.[i] + up.[i] * (0.011 + h * 1.5)) (Vec3.normalize (Vec3.cross t up.[i])) t up.[i] (Vec3(w * 0.6, l * 0.55, 0.0015)) 0.0008 (F.tone steel 0.5) steel
            // Gurt unter dem Arm hindurch
            F.strap m (torso (fun _ _ -> 0.004)) 0.026 0.006 (F.tone webbing 0.85)
                (side s [| 1.02, 0.440; 1.24, 0.405; 1.46, 0.350; 1.62, 0.290 |]))
        F.build (Vec3(0., 0.10, 0.)) m

    // ---------------------------------------------------------------------------------
    //  Becken und Bauch
    // ---------------------------------------------------------------------------------

    let private hipBend y = 0.8 * F.smooth -0.02 -0.08 y * F.smooth -0.165 -0.12 y + 0.5 * F.smooth 0.05 0.12 y
    let private hips =
        F.limb
            [| [| -0.182; 0.016; 0.014; 0.016; 0.; 0.004 |]
               [| -0.168; 0.052; 0.046; 0.052; 0.; 0.004 |]
               [| -0.14; 0.098; 0.076; 0.090; 0.; 0.002 |]
               [| -0.09; 0.140; 0.098; 0.120; 0.; 0. |]
               [| -0.03; 0.150; 0.104; 0.124; 0.; 0. |]
               [| 0.03; 0.138; 0.100; 0.110; 0.; 0. |]
               [| 0.08; 0.124; 0.092; 0.098; 0.; 0. |]
               [| 0.14; 0.117; 0.087; 0.091; 0.; 0. |]
               [| 0.20; 0.116; 0.086; 0.090; 0.; 0. |] |]
    let private belly =
        smoothRows [| [| 0.01; 0.141; 0.106; 0.108; 0.; 0. |]; [| 0.08; 0.131; 0.101; 0.104; 0.; 0. |]
                      [| 0.14; 0.128; 0.098; 0.102; 0.; 0. |]; [| 0.24; 0.140; 0.106; 0.108; 0.; 0. |] |]
    let private waist =
        smoothRows [| [| -0.06; 0.157; 0.110; 0.130; 0.; 0. |]; [| 0.0; 0.150; 0.109; 0.122; 0.; 0. |]; [| 0.05; 0.141; 0.106; 0.114; 0.; 0. |] |]

    let pelvis () : MeshData =
        let m = Cast()
        F.sleeve m (hips (F.creases 2.3 hipBend)) -0.182 0.20 48 46 (fabric 2.3 hipBend)
        let field = { armour with Face = olive; Rise = 0.009; Sink = 0.01; Crown = 0.003 }
        F.plate m belly { field with Face = ironDark; Rise = 0.011 }
            [| -0.36, 0.228; 0.36, 0.228; 0.30, 0.201; 0.17, 0.181; -0.17, 0.181; -0.30, 0.201 |]
        both (fun s ->
            let cut = side s
            F.plate m belly field (cut [| 0.032, 0.175; 0.19, 0.175; 0.345, 0.205; 0.49, 0.207; 0.55, 0.178; 0.42, 0.141; 0.25, 0.129; 0.032, 0.129 |])
            F.plate m belly field (cut [| 0.032, 0.123; 0.255, 0.123; 0.42, 0.133; 0.50, 0.123; 0.51, 0.098; 0.39, 0.058; 0.32, 0.034; 0.032, 0.034 |])
            F.plate m belly { field with Face = ironDark; Crown = 0.0; Rise = 0.007 }
                (cut [| 0.61, 0.165; 0.66, 0.196; 0.90, 0.190; 0.92, 0.120; 0.70, 0.060; 0.56, 0.060; 0.60, 0.105 |])
            F.bolt m belly (s * 0.485) 0.191 0.0095 0.0032 steel
            // Tragriemen zwischen Spange und Koppel
            F.strap m belly 0.021 0.012 webbing (cut [| 0.72, 0.215; 0.66, 0.14; 0.60, 0.02 |])
            buckle m belly (s * 0.655) 0.098 0. 0.011 0.013 0.009
            // Beingurte: außen zur Hüfte, innen in den Schritt
            F.strap m (hips F.flat) 0.028 0.0065 webbing (cut [| 0.44, -0.015; 0.72, -0.055; 1.16, -0.105 |])
            F.strap m (hips F.flat) 0.024 0.0055 (F.tone webbing 0.9) (cut [| 0.70, -0.050; 0.50, -0.090; 0.34, -0.135 |])
            buckle m (hips F.flat) (s * 0.70) -0.052 (s * 0.95) 0.007 0.013 0.014)
        // Koppel mit Schlaufen und Taschen
        F.strap m waist 0.046 0.0075 webbing [| for i in 0 .. 48 -> 2.0 * System.Math.PI * float i / 48.0, 0.002 |]
        for u in [| 0.36; 0.62; -0.36; -0.70; 1.95; -1.95 |] do
            F.fitting m waist u 0.002 0. 0.004 (Vec3(0.0062, 0.0265, 0.0042)) 0.0016 (F.tone webbing 1.15) (F.tone webbing 1.5)
        let p, x, y, n = F.frame waist 0. 0.002 0.
        both (fun s ->
            // Backen der Schnalle mit ausgesparter Mitte
            let at dx dy = p + x * (s * dx) + y * dy + n * 0.0125
            F.block m (at 0.0235 0.) x y n (Vec3(0.0105, 0.0275, 0.0052)) 0.0025 steel bare
            for k in [| -1.0; 1.0 |] do
                F.block m (at 0.0115 (k * 0.0190)) x y n (Vec3(0.0060, 0.0075, 0.0050)) 0.0020 steel bare)
        F.block m (p + n * 0.0115) x y n (Vec3(0.0135, 0.0125, 0.0040)) 0.0018 (F.tone steel 0.75) bare
        pouch m waist 0.95 -0.010 0. (Vec3(0.030, 0.038, 0.0175)) leather
        pouch m waist 1.42 -0.006 0. (Vec3(0.027, 0.034, 0.0165)) (F.tone webbing 0.72)
        pouch m waist -1.05 -0.008 0. (Vec3(0.0165, 0.040, 0.0160)) (F.tone webbing 0.95)
        pouch m waist -1.48 -0.008 0. (Vec3(0.0250, 0.032, 0.0160)) (F.tone webbing 0.72)
        pouch m waist 2.55 -0.004 0. (Vec3(0.034, 0.029, 0.0170)) (F.tone webbing 0.8)
        pouch m waist -2.55 -0.004 0. (Vec3(0.034, 0.029, 0.0170)) (F.tone webbing 0.8)
        F.build Vec3.zero m

    // ---------------------------------------------------------------------------------
    //  Arme
    // ---------------------------------------------------------------------------------

    // Am Gelenk selbst liegen beide Ärmel glatt ineinander, sonst reißt die Naht beim Beugen auf.
    let private elbowBend y = (0.25 + 1.0 * F.smooth -0.14 -0.21 y + 0.7 * F.smooth -0.07 -0.02 y) * F.smooth -0.268 -0.238 y
    let private upper =
        F.limb
            [| [| -0.316; 0.014; 0.014; 0.014; 0.; 0. |]
               [| -0.304; 0.034; 0.034; 0.034; 0.; 0. |]
               [| -0.275; 0.0440; 0.0440; 0.0450; 0.; 0. |]
               [| -0.21; 0.0455; 0.046; 0.047; 0.; 0. |]
               [| -0.13; 0.049; 0.051; 0.050; 0.; 0. |]
               [| -0.05; 0.054; 0.057; 0.056; 0.; 0. |]
               [| 0.0; 0.056; 0.060; 0.060; 0.; 0. |]
               [| 0.045; 0.040; 0.044; 0.044; 0.; 0. |]
               [| 0.062; 0.012; 0.012; 0.012; 0.; 0. |] |]

    /// Schulterkappe um das Gelenk: Winkel 0 zeigt nach außen, positiv nach vorn.
    let private cap =
        F.skin (Vec3(0.008, 0., 0.)) (0., 0.2) (fun a e ->
            let soft x = (if x < 0.0 then -1.0 else 1.0) * System.Math.Pow(abs x, 0.80)
            let level = System.Math.Pow(max 0.0 (cos e), 0.78)
            Vec3(-0.004 + 0.086 * level * soft (cos a), 0.002 + 0.085 * soft (sin e), -0.085 * level * soft (sin a)))

    let private upperArm marks =
        let m = Cast()
        F.sleeve m (upper (F.creases 1.1 elbowBend)) -0.316 0.062 34 52 (fabric 1.1 elbowBend)
        let d outline = outline |> Array.map (fun (a, e) -> a * deg, e * deg)
        F.sheet m (F.inner cap) (-108.0 * deg, 108.0 * deg, 20) (-48.0 * deg, 84.0 * deg, 10) (fun _ _ -> gum)
        F.plate m cap { armour with Rise = 0.009; Sink = 0.0; Bevel = 0.0034 }
            (d [| 112., 40.; 100., 66.; 40., 82.; -40., 82.; -100., 64.; -112., 34.; -100., -10.; -66., -46.; -32., -58.; -21., -42.; 21., -42.; 30., -58.; 62., -48.; 94., -12. |])
        F.plate m cap { armour with Face = ironDark; Rise = 0.005; Sink = 0.0 }
            (d [| -26., -38.; 26., -38.; 19., -66.; -19., -66. |])
        F.plate m cap { armour with Rise = 0.0125; Sink = 0.0; Bevel = 0.0030; Face = F.tone iron 1.05 }
            (d [| 62., 52.; 40., 66.; -46., 66.; -66., 50.; -70., 12.; -56., -14.; -34., -22.; 24., -22.; 44., -10.; 66., 14. |])
        // Vordere Lasche mit Schraube
        F.plate m cap { armour with Face = ironPale; Rise = 0.0165; Sink = 0.0 }
            (d [| 100., 16.; 72., 21.; 50., -4.; 57., -34.; 74., -44.; 98., -18. |])
        F.bolt m cap (76. * deg) (-11. * deg) 0.0165 0.0056 steel
        F.bolt m cap (86. * deg) (40. * deg) 0.009 0.0036 steel
        F.bolt m cap (-88. * deg) (14. * deg) 0.009 0.0048 steel
        F.groove m cap 0.0131 ironPale (d [| 60., 44.; 30., 44.; 20., 36.; -28., 36.; -38., 44.; -66., 44. |])
        F.groove m cap 0.0096 ironPale (d [| -108., 6.; -84., 2.; -74., -24.; -80., -34. |])
        if marks then
            // Kerben: vier Striche und einer quer
            let stroke a0 e0 a1 e1 = F.line m cap 0.0133 0.0021 chalk (d [| a0, e0; a1, e1 |])
            for x, y, n in [| 46., 22., 5; 42., 0., 5; 12., 20., 3 |] do
                for i in 0 .. min 3 (n - 1) do
                    let a = x - 5.2 * float i
                    stroke (a + 1.4) (y + 8.) (a - 1.0 - 0.5 * float (i % 2)) (y - 8.)
                if n = 5 then stroke (x + 4.5) (y - 5.5) (x - 20.) (y + 5.)
            for a0, e0, a1, e1 in [| 2., 40., -12., 26.; -2., 42., -9., 24.; -30., 20., -42., 4. |] do
                F.line m cap 0.0132 0.0012 ironPale (d [| a0, e0; a1, e1 |])

        // Platte am Oberarm auf zwei Gurten
        let arm = upper (fun _ _ -> 0.004)
        for v, w in [| -0.137, 0.030; -0.185, 0.026 |] do
            F.strap m arm w 0.005 webbing [| for i in 0 .. 24 -> 2.0 * System.Math.PI * float i / 24.0, v |]
            F.fitting m arm 0.42 v 0. 0.004 (Vec3(0.006, 0.5 * w + 0.003, 0.0035)) 0.0014 (F.tone webbing 1.2) (F.tone webbing 1.6)
        F.plate m arm { armour with Rise = 0.013; Sink = 0.004 }
            [| 0.88, -0.118; 1.25, -0.103; 2.05, -0.103; 2.32, -0.125; 2.32, -0.190; 2.0, -0.214; 1.50, -0.222; 1.20, -0.206; 0.78, -0.196; 0.72, -0.150 |]
        F.bolt m arm 0.98 -0.137 0.013 0.0036 steel
        F.bolt m arm 0.92 -0.184 0.013 0.0036 steel
        F.fitting m arm 1.66 -0.146 0. 0.0125 (Vec3(0.0185, 0.0215, 0.0062)) 0.0028 olive (F.tone olive 2.0)
        F.fitting m arm 1.66 -0.146 0. 0.0250 (Vec3(0.0125, 0.0150, 0.0008)) 0.0004 (F.tone olive 0.72) (F.tone olive 1.6)
        F.groove m arm 0.0136 ironPale [| 2.30, -0.176; 1.55, -0.182; 1.36, -0.212 |]
        F.build Vec3.zero m

    let private foreBend y = (0.9 * F.smooth -0.105 -0.04 y + 0.2) * F.smooth -0.006 -0.036 y
    let private lower =
        F.limb
            [| [| -0.268; 0.026; 0.028; 0.028; 0.; 0. |]
               [| -0.245; 0.0275; 0.031; 0.031; 0.; 0. |]
               [| -0.18; 0.034; 0.037; 0.037; 0.; 0. |]
               [| -0.10; 0.043; 0.044; 0.044; 0.; 0. |]
               [| -0.04; 0.0465; 0.046; 0.047; 0.; 0. |]
               [| 0.0; 0.0445; 0.0445; 0.0455; 0.; 0. |]
               [| 0.030; 0.034; 0.034; 0.034; 0.; 0. |]
               [| 0.042; 0.012; 0.012; 0.012; 0.; 0. |] |]

    let private foreArm () =
        let m = Cast()
        F.sleeve m (lower (F.creases 3.1 foreBend)) -0.268 0.042 32 44 (fabric 3.1 foreBend)
        // Kantige Schiene über der Außenseite: (z, x) je Spalte, nach unten schmaler
        let section = [| -0.047, 0.010; -0.043, 0.040; -0.021, 0.0585; 0.019, 0.0585; 0.042, 0.040; 0.047, 0.010 |]
        let rows =
            [| -0.030, 1.00, [| -0.012; 0.0; 0.012; 0.012; -0.002; -0.016 |]
               -0.078, 1.05, [| 0.; 0.; 0.; 0.; 0.; 0. |]
               -0.150, 0.92, [| 0.; 0.; 0.; 0.; 0.; 0. |]
               -0.232, 0.76, [| 0.012; 0.004; -0.004; -0.004; 0.004; 0.012 |] |]
            |> Array.map (fun (y, k, shift) -> section |> Array.mapi (fun i (z, x) -> Vec3(x * k, y + shift.[i], z * k)))
        F.folded m (Vec3(0., -0.13, 0.)) 0.007 iron bare flank rows
        // Versenktes Feld in der Außenfläche
        let face = F.skin (Vec3(0., -0.13, 0.)) (0., -0.13) (fun z y ->
            let k = if y > -0.078 then 1.05 + (y + 0.078) * 1.04 elif y > -0.150 then 1.05 + (y + 0.078) * 1.80 else 0.92 + (y + 0.150) * 1.95
            Vec3(0.0585 * k, y, z * k))
        F.plate m face { armour with Face = MeshColor.rgb 0.026 0.027 0.029; Rim = ironPale; Rise = 0.0016; Sink = 0.0; Bevel = 0.0012; Round = 0.004 }
            [| -0.013, -0.098; 0.011, -0.098; 0.011, -0.168; -0.004, -0.180; -0.013, -0.172 |]
        for i in 0 .. 4 do
            let y = -0.108 - 0.011 * float i
            F.line m face 0.0022 0.0022 (MeshColor.rgb 0.10 0.10 0.096) [| 0.007, y; (if i % 2 = 0 then -0.009 else -0.004), y |]
        F.plate m face { armour with Face = ironPale; Rise = 0.005; Sink = 0.0; Bevel = 0.002 }
            [| -0.017, -0.030; 0.015, -0.030; 0.015, -0.072; 0.004, -0.086; -0.011, -0.086; -0.017, -0.074 |]
        for z, y in [| 0.0, -0.045; 0.0, -0.205 |] do F.bolt m face z y (if y > -0.1 then 0.005 else 0.0004) 0.0036 steel
        // Schellen halten die Schiene am Arm
        let arm = lower (fun _ _ -> 0.002)
        F.hoop m arm -0.052 -0.090 { armour with Face = ironDark; Rise = 0.006 }
        F.plate m arm { armour with Rise = 0.009; Sink = 0.0 } [| -0.75, -0.046; 0.55, -0.046; 0.55, -0.086; 0.30, -0.098; -0.55, -0.098; -0.75, -0.084 |]
        F.bolt m arm -0.15 -0.070 0.009 0.0036 steel
        F.strap m arm 0.024 0.005 webbing [| for i in 0 .. 24 -> 2.0 * System.Math.PI * float i / 24.0, -0.165 |]
        F.hoop m arm -0.216 -0.252 { armour with Face = ironPale; Rise = 0.0065; Sink = 0.006 }
        F.groove m arm 0.0071 bare [| for i in 0 .. 24 -> 2.0 * System.Math.PI * float i / 24.0, -0.234 |]
        F.build Vec3.zero m

    let private gripping = MeshColor.rubber 0.026 0.026 0.029

    /// Handteller mit Rückenplatte und Knöcheln, ohne Finger.
    let private back m =
        let palm =
            F.limb
                [| [| -0.094; 0.008; 0.030; 0.030; -0.002; 0.0 |]
                   [| -0.086; 0.0125; 0.0375; 0.0365; -0.001; 0.0 |]
                   [| -0.060; 0.0155; 0.0405; 0.0385; 0.0; 0.0 |]
                   [| -0.030; 0.0175; 0.0365; 0.0345; 0.; 0. |]
                   [| -0.006; 0.0205; 0.0275; 0.0275; 0.; 0. |]
                   [| 0.012; 0.0235; 0.0265; 0.0265; 0.; 0. |] |] F.flat
        F.sleeve m palm -0.094 0.012 28 18 (fun _ y -> F.tone gripping (if y > -0.012 then 0.8 else 1.0))
        F.plate m palm { armour with Face = ironPale; Rise = 0.0075; Sink = 0.002; Bevel = 0.0022; Round = 0.004 }
            [| 1.05, -0.020; 2.05, -0.020; 2.30, -0.040; 2.20, -0.066; 0.92, -0.066; 0.82, -0.040 |]
        F.groove m palm 0.0081 bare [| 1.02, -0.054; 2.12, -0.054 |]
        for i in 0 .. 3 do
            let z = -0.0295 + 0.0195 * float i
            F.block m (Vec3(0.0145, -0.0795, z)) Vec3.unitZ Vec3.unitY Vec3.unitX (Vec3(0.0082, 0.0088, 0.0046)) 0.0026 iron bare
        F.hoop m palm 0.010 -0.010 { armour with Face = gum; Rim = F.tone gum 2.5; Rise = 0.004; Sink = 0.004; Bevel = 0.0016 }

    /// Rechte Hand und ihre Fingerglieder einzeln, für die Nahaufnahme in der Kanzel.
    /// Ein Glied misst 30 mm entlang -Y bei 12 mm Halbmesser, der Rücken liegt auf +X.
    let hand () =
        let m = Cast()
        back m
        // Daumenballen, an der ganzen Figur übernimmt ihn das erste Daumenglied.
        let ball = F.path 0.005 [| Vec3(0., -0.006, -0.012); Vec3(-0.003, -0.032, -0.027); Vec3(-0.001, -0.056, -0.042) |]
        let last = float (ball.Length - 1)
        F.sweep m 18 ball (fun i -> let t = float i / last in 0.0125 + 0.0035 * sin (System.Math.PI * t) - 0.0025 * t) (fun _ -> gripping)
        F.build Vec3.zero m
    let phalanx () =
        let m = Cast()
        let round y r = [| y; r; r; r; 0.; 0. |]
        let body =
            F.limb [| round -0.0385 0.0030; round -0.0370 0.0070; round -0.0340 0.0097; round -0.0290 0.0113
                      round -0.0160 0.0117; round -0.0030 0.0121; round 0.0030 0.0113; round 0.0075 0.0080; round 0.0095 0.0030 |] F.flat
        F.sleeve m body -0.0385 0.0095 18 26 (fun _ y -> F.tone gripping (if abs (y + 0.002) < 0.0016 then 0.55 else 1.05))
        F.build Vec3.zero m
    let phalanxGuard () =
        let m = Cast()
        F.block m (Vec3(0.0110, -0.0165, 0.)) Vec3.unitZ Vec3.unitY Vec3.unitX (Vec3(0.0080, 0.0098, 0.0030)) 0.0016 ironPale bare
        F.block m (Vec3(0.0138, -0.0205, 0.)) Vec3.unitZ Vec3.unitY Vec3.unitX (Vec3(0.0046, 0.0012, 0.0006)) 0.0003 ironDark ironDark
        F.build Vec3.zero m

    /// Handschuh: Handgelenk im Ursprung, Finger entlang -Y, Handfläche nach innen (-X),
    /// Daumen vorn. `curl` beugt die Finger (0 gestreckt, 1 Faust).
    let private glove (curl: float) =
        let m = Cast()
        back m
        let inwards = Vec3(-1., 0., 0.)
        let finger (root: Vec3) (dir: Vec3) (palmward: Vec3) (lengths: float[]) radius (bends: float[]) =
            let axis = Vec3.normalize (Vec3.cross dir palmward)
            let mutable p, d = root, dir
            let joints = ResizeArray [ root - dir * 0.012; root ]
            let mounts = ResizeArray()
            for i in 0 .. lengths.Length - 1 do
                let q = Quat.fromAxisAngle axis bends.[i]
                d <- Quat.rotateVec3 q d
                mounts.Add(p, d)
                // Zwei Stützpunkte je Glied halten es gerade.
                joints.Add(p + d * (lengths.[i] * 0.55))
                p <- p + d * lengths.[i]
                joints.Add p
            let line = F.path 0.0042 (joints.ToArray())
            let count = float (line.Length - 1)
            F.sweep m 12 line (fun i ->
                let t = float i / count
                let swell = 0.0009 * cos (t * 3.0 * 2.0 * System.Math.PI)
                let round = sqrt (max 0.0 (1.0 - (max 0.0 (t - 0.90) / 0.105) ** 2.0))
                (radius * (1.06 - 0.20 * t) + swell) * max 0.12 round) (fun i -> F.tone gripping (if i % 5 = 0 then 0.72 else 1.05))
            // Rückenschalen auf den beiden ersten Gliedern
            for i in 0 .. 1 do
                let p, d = mounts.[i]
                let back = -(Vec3.normalize (Vec3.cross axis d))
                let back = if Vec3.dot back palmward > 0.0 then -back else back
                let long = lengths.[i] * (if i = 0 then 0.36 else 0.30)
                F.block m (p + d * (lengths.[i] * 0.52) + back * (radius * 0.92)) axis d back (Vec3(radius * 0.66, long, 0.0030)) 0.0016 (if i = 0 then ironPale else ironDark) bare
        let bend a = [| a * 1.15; a * 1.35; a * 0.85 |]
        for i, z, long in [| 0, -0.0300, 1.00; 1, -0.0102, 1.08; 2, 0.0098, 1.02; 3, 0.0285, 0.84 |] do
            let spread = Vec3.normalize (Vec3(0., -1., (z * 1.6) * (1.0 - curl)))
            finger (Vec3(0.0005, -0.086, z)) spread inwards [| 0.036 * long; 0.024 * long; 0.021 * long |] (0.0107 - 0.0006 * float (i / 3)) (bend (0.12 + curl * 1.12 + 0.05 * float i))
        finger (Vec3(-0.008, -0.030, -0.030)) (Vec3.normalize (Vec3(-0.34, -0.70, -0.62))) (Vec3.normalize (Vec3(-0.30, -0.45, 0.85))) [| 0.030; 0.028; 0.022 |] 0.0118 [| 0.10 + 0.25 * curl; 0.15 + 0.55 * curl; 0.12 + 0.5 * curl |]
        F.build Vec3.zero m

    // ---------------------------------------------------------------------------------
    //  Beine
    // ---------------------------------------------------------------------------------

    let private thighBend y = 0.35 + 0.8 * F.smooth -0.32 -0.40 y + 0.9 * F.smooth -0.12 -0.03 y
    let private thighSkin =
        F.limb
            [| [| -0.482; 0.014; 0.014; 0.014; 0.; 0. |]
               [| -0.468; 0.042; 0.042; 0.042; 0.; 0. |]
               [| -0.435; 0.058; 0.058; 0.060; 0.; 0. |]
               [| -0.38; 0.061; 0.063; 0.062; 0.; 0. |]
               [| -0.28; 0.070; 0.073; 0.069; 0.; 0. |]
               [| -0.16; 0.078; 0.083; 0.080; 0.; 0. |]
               [| -0.05; 0.080; 0.088; 0.092; 0.; 0. |]
               [| 0.02; 0.074; 0.080; 0.090; 0.; 0. |]
               [| 0.062; 0.046; 0.050; 0.056; 0.; 0. |]
               [| 0.078; 0.014; 0.014; 0.014; 0.; 0. |] |]

    let private thigh holster =
        let m = Cast()
        F.sleeve m (thighSkin (F.creases 0.4 thighBend)) -0.482 0.078 42 78 (fabric 0.4 thighBend)
        let leg = thighSkin (fun _ _ -> 0.0035)
        F.plate m leg (patch oliveCloth)
            [| 0.62, -0.075; 0.95, -0.040; 2.05, -0.040; 2.42, -0.10; 2.42, -0.27; 2.05, -0.355; 1.25, -0.385; 0.58, -0.368; 0.24, -0.318; 0.30, -0.285; 0.60, -0.245; 0.60, -0.160 |]
        F.line m leg 0.0042 0.0016 (F.tone oliveCloth 0.35) [| 0.72, -0.090; 0.72, -0.240; 0.50, -0.300; 0.80, -0.360 |]
        // Verstärkung über dem Knie
        F.plate m leg { patch gum with Rise = 0.006; Face = F.tone cloth 0.8; Rim = F.tone cloth 1.5 }
            [| -0.95, -0.425; -0.80, -0.372; -0.38, -0.345; 0.38, -0.345; 0.80, -0.372; 0.95, -0.425 |]
        let around v tilt = [| for i in 0 .. 30 -> 2.0 * System.Math.PI * float i / 30.0, v + tilt * sin (2.0 * System.Math.PI * float i / 30.0) |]
        F.strap m leg 0.033 0.007 webbing (around -0.170 0.010)
        F.strap m leg 0.026 0.007 (F.tone webbing 0.92) (around -0.222 0.004)
        buckle m leg -0.10 -0.170 0. 0.007 0.013 0.020
        F.fitting m leg -0.55 -0.174 0. 0.006 (Vec3(0.006, 0.0195, 0.0035)) 0.0014 (F.tone webbing 1.2) (F.tone webbing 1.6)
        buckle m leg 0.12 -0.222 0. 0.007 0.010 0.015
        // Innenlage des Beingurts
        F.strap m leg 0.026 0.006 (F.tone webbing 0.85) [| 1.0, -0.030; 0.35, -0.062; -0.35, -0.098; -1.0, -0.118; -1.6, -0.112 |]
        if holster then
            let p, x, y, n = F.frame leg 1.62 -0.176 0.
            let at dx dy dz = p + x * dx + y * dy + n * dz
            let box dx dy dz hx hy hz bevel face rim = F.block m (at dx dy dz) x y n (Vec3(hx, hy, hz)) bevel face rim
            box 0. 0.0 0.0105 0.040 0.076 0.0055 0.004 (F.tone leather 0.7) (F.tone leather 1.2)
            box 0.003 -0.014 0.0275 0.030 0.066 0.0145 0.007 leather (F.tone leather 1.6)
            box 0.003 -0.052 0.0290 0.026 0.024 0.0160 0.006 (F.tone leather 0.8) (F.tone leather 1.5)
            box 0.003 0.028 0.0440 0.031 0.0085 0.0030 0.002 (F.tone webbing 0.9) (F.tone webbing 1.5)
            box 0.003 0.028 0.0475 0.007 0.0060 0.0016 0.001 steel bare
            // Griff der Pistole schaut oben heraus
            let lean = Vec3.normalize (y * 0.86 + x * 0.50)
            let cross = Vec3.normalize (Vec3.cross lean n)
            F.block m (at 0.013 0.074 0.027) cross lean n (Vec3(0.0135, 0.029, 0.0092)) 0.004 (MeshColor.rgb 0.022 0.022 0.023) steel
            box -0.012 0.055 0.027 0.020 0.010 0.0085 0.002 (F.tone steel 0.45) steel
            // Magazintasche davor
            F.fitting m leg 0.98 -0.178 0. 0.006 (Vec3(0.021, 0.058, 0.0105)) 0.004 (F.tone leather 0.92) (F.tone leather 1.5)
            F.fitting m leg 0.98 -0.146 0. 0.017 (Vec3(0.022, 0.026, 0.0050)) 0.003 (F.tone leather 0.76) (F.tone leather 1.5)
        else
            F.fitting m leg 1.60 -0.172 0. 0.006 (Vec3(0.026, 0.068, 0.0150)) 0.005 (F.tone webbing 0.80) (F.tone webbing 1.4)
            F.fitting m leg 1.60 -0.128 0. 0.024 (Vec3(0.027, 0.028, 0.0070)) 0.003 (F.tone webbing 0.62) (F.tone webbing 1.4)
            F.fitting m leg 1.60 -0.142 0. 0.038 (Vec3(0.0065, 0.0065, 0.0018)) 0.001 steel bare
        F.build Vec3.zero m

    /// Kniekappe, sitzt zwischen Ober- und Unterschenkel und dreht halb mit.
    let private knee () =
        let m = Cast()
        let rows =
            [| 0.052, [| -0.030, -0.052; -0.021, -0.066; 0.021, -0.066; 0.030, -0.052 |]
               0.020, [| -0.056, -0.034; -0.026, -0.086; 0.026, -0.086; 0.056, -0.034 |]
               -0.022, [| -0.055, -0.030; -0.028, -0.088; 0.028, -0.088; 0.055, -0.030 |]
               -0.060, [| -0.034, -0.046; -0.020, -0.066; 0.020, -0.066; 0.034, -0.046 |] |]
            |> Array.map (fun (y, row) -> row |> Array.map (fun (x, z) -> Vec3(x, y, z)))
        F.folded m Vec3.zero 0.010 (F.tone iron 1.08) bare flank rows
        let front = F.skin Vec3.zero (0., 0.) (fun x y -> Vec3(x, y, (if y > 0.020 then -0.086 + (y - 0.020) * 0.625 elif y > -0.022 then -0.086 - (0.020 - y) * 0.048 else -0.088 + (-0.022 - y) * 0.58)))
        F.plate m front { armour with Face = ironDark; Rim = ironPale; Rise = 0.0025; Sink = 0.; Bevel = 0.0012; Round = 0.002 }
            [| -0.013, 0.046; 0.013, 0.046; 0.010, 0.033; -0.010, 0.033 |]
        F.plate m front { armour with Face = ironDark; Rim = ironPale; Rise = 0.0025; Sink = 0.; Bevel = 0.0012; Round = 0.002 }
            [| -0.012, -0.040; 0.012, -0.040; 0.014, -0.054; -0.014, -0.054 |]
        // Riemen um die Kniekehle
        let back = smoothRows [| [| -0.05; 0.060; 0.058; 0.064; 0.; 0. |]; [| 0.05; 0.063; 0.060; 0.066; 0.; 0. |] |]
        for v in [| 0.024; -0.024 |] do
            F.strap m back 0.020 0.005 (F.tone webbing 0.7) [| for i in 0 .. 16 -> 0.95 + (2.0 * System.Math.PI - 1.9) * float i / 16.0, v |]
        F.build Vec3.zero m

    let private calfBend y = 0.7 * F.smooth -0.10 -0.03 y + 0.6 * F.smooth -0.33 -0.37 y + 0.15
    let private calf =
        F.limb
            [| [| -0.425; 0.030; 0.032; 0.034; 0.; 0. |]
               [| -0.39; 0.038; 0.041; 0.042; 0.; 0. |]
               [| -0.30; 0.042; 0.044; 0.048; 0.; 0. |]
               [| -0.20; 0.050; 0.048; 0.062; 0.; 0. |]
               [| -0.12; 0.056; 0.052; 0.069; 0.; 0. |]
               [| -0.05; 0.055; 0.053; 0.062; 0.; 0. |]
               [| 0.0; 0.056; 0.056; 0.058; 0.; 0. |]
               [| 0.034; 0.040; 0.040; 0.040; 0.; 0. |]
               [| 0.048; 0.014; 0.014; 0.014; 0.; 0. |] |]

    let private shin () =
        let m = Cast()
        F.sleeve m (calf (F.creases 5.2 calfBend)) -0.425 0.048 38 58 (fabric 5.2 calfBend)
        // Schiene mit ebener Stirn, oben eingekerbt, unten spitz
        let section = [| -0.064, 0.026; -0.060, -0.022; -0.023, -0.068; 0.023, -0.068; 0.060, -0.022; 0.064, 0.026 |]
        let rows =
            [| -0.066, 1.00, [| 0.010; 0.018; -0.006; -0.006; 0.018; 0.010 |]
               -0.125, 1.04, [| 0.; 0.; 0.; 0.; 0.; 0. |]
               -0.215, 0.95, [| 0.; 0.; 0.; 0.; 0.; 0. |]
               -0.315, 0.81, [| 0.; 0.; 0.; 0.; 0.; 0. |]
               -0.352, 0.80, [| 0.020; 0.008; -0.008; -0.008; 0.008; 0.020 |] |]
            |> Array.map (fun (y, k, shift) -> section |> Array.mapi (fun i (x, z) -> Vec3(x * k, y + shift.[i], z * k)))
        F.folded m (Vec3(0., -0.2, 0.)) 0.009 iron bare flank rows
        let scale y = if y > -0.125 then 1.04 + (y + 0.125) * -0.678 elif y > -0.215 then 1.04 + (y + 0.125) * 1.0 elif y > -0.315 then 0.95 + (y + 0.215) * 1.4 else 0.81
        let front = F.skin (Vec3(0., -0.2, 0.)) (0., -0.2) (fun x y -> Vec3(x * scale y, y, -0.068 * scale y))
        let inset = { armour with Face = ironDark; Rim = ironPale; Rise = 0.0025; Sink = 0.; Bevel = 0.0012; Round = 0.002 }
        F.plate m front inset [| -0.012, -0.085; 0.012, -0.085; 0.009, -0.103; -0.009, -0.103 |]
        F.plate m front inset [| -0.012, -0.318; 0.012, -0.318; 0.012, -0.338; -0.012, -0.338 |]
        F.groove m front 0.0006 ironPale [| -0.022, -0.255; -0.006, -0.262; 0.022, -0.262 |]
        for x0, y0, x1, y1 in [| -0.012, -0.135, 0.004, -0.165; 0.008, -0.205, -0.006, -0.228; 0.014, -0.150, 0.010, -0.188 |] do
            F.line m front 0.0007 0.0011 ironPale [| x0, y0; x1, y1 |]
        // Wadenplatte außen
        let leg = calf (fun _ _ -> 0.003)
        F.plate m leg { armour with Rise = 0.011; Sink = 0.004; Face = F.tone iron 0.92; Crown = 0.002 }
            [| 1.72, -0.062; 2.35, -0.066; 2.72, -0.100; 2.72, -0.165; 2.35, -0.215; 1.85, -0.205; 1.72, -0.170 |]
        F.bolt m leg 1.98 -0.088 0.012 0.0038 steel
        F.bolt m leg 2.02 -0.182 0.012 0.0038 steel
        F.plate m leg { armour with Rise = 0.008; Sink = 0.004; Face = ironDark }
            [| 1.72, -0.285; 2.55, -0.285; 2.65, -0.310; 2.45, -0.350; 1.75, -0.350 |]
        for v in [| -0.150; -0.272 |] do
            F.strap m leg 0.024 0.005 (F.tone webbing 0.72) [| for i in 0 .. 16 -> 1.6 + (2.0 * System.Math.PI - 3.2) * float i / 16.0, v |]
        F.build Vec3.zero m

    let private boot () =
        let m = Cast()
        let hide = MeshColor.rubber 0.034 0.034 0.034
        let shaft =
            F.limb
                [| [| -0.055; 0.038; 0.046; 0.050; 0.; 0.010 |]; [| -0.02; 0.041; 0.047; 0.050; 0.; 0.006 |]
                   [| 0.03; 0.044; 0.048; 0.050; 0.; 0. |]; [| 0.066; 0.046; 0.050; 0.052; 0.; 0. |] |]
        F.sleeve m (shaft (F.creases 1.9 (fun _ -> 0.55))) -0.055 0.066 30 16 (fun a y -> F.tone hide (1.0 + 60.0 * F.creases 1.9 (fun _ -> 1.0) a y))
        F.hoop m (shaft (fun _ _ -> 0.001)) 0.040 0.064 { armour with Face = ironDark; Rise = 0.006 }
        // Fuß: Querschnitte von der Ferse (+Z) zur Spitze. Zeilen: z, halbe Breite, Oberkante.
        let foot = F.profile [| [| -0.204; 0.012; -0.066 |]; [| -0.196; 0.028; -0.058 |]; [| -0.172; 0.041; -0.046 |]; [| -0.130; 0.0475; -0.034 |]
                                [| -0.085; 0.0465; -0.012 |]; [| -0.040; 0.042; 0.012 |]; [| 0.010; 0.039; 0.020 |]
                                [| 0.050; 0.037; 0.004 |]; [| 0.072; 0.028; -0.018 |]; [| 0.081; 0.010; -0.045 |] |]
        let ground = -0.070
        let upper lift =
            F.skin (Vec3(0., -0.06, -0.06)) (0.3, -0.08) (fun a z ->
                let r = foot z
                let high = r.[2] - ground
                // Oben rund, zur Sohle hin steil
                let s, c = sin a, cos a
                Vec3((r.[1] + lift) * (if s < 0.0 then -1.0 else 1.0) * System.Math.Pow(abs s, 0.72), ground + (high + lift) * System.Math.Pow(max 0.0 c, 0.62), z))
        F.sheet m (upper 0.0) (-1.5705, 1.5705, 26) (-0.204, 0.081, 40) (fun a z -> F.tone hide (if abs (sin a) > 0.97 then 0.6 else 1.0))
        // Sohle mit Profil
        let outline k = [| for i in 0 .. 28 do
                             let z = 0.083 - 0.291 * float i / 28.0
                             yield Vec3((foot (z * 0.985)).[1] + k, 0., z)
                           for i in 28 .. -1 .. 0 do
                             let z = 0.083 - 0.291 * float i / 28.0
                             yield Vec3(-((foot (z * 0.985)).[1] + k), 0., z) |]
        let ring = outline 0.005
        let level y (color: MeshColor) k =
            let first = m.Count
            for i in 0 .. ring.Length do
                let p = ring.[i % ring.Length]
                let n = Vec3.normalize (Vec3(p.X, 0., (p.Z + 0.06) * 0.35))
                m.Corner(Vec3(p.X * k, y, -0.06 + (p.Z + 0.06) * k), n, color) |> ignore
            first
        let band y0 y1 color k0 k1 =
            let first = level y0 color k0
            level y1 color k1 |> ignore
            m.Grid(first, ring.Length + 1, 2)
        band -0.093 -0.076 gum 0.99 1.0
        band -0.076 -0.066 (F.tone gum 2.2) 1.0 0.985
        let first = m.Count
        for p in ring do m.Corner(Vec3(p.X * 0.99, -0.0905, -0.06 + (p.Z + 0.06) * 0.99), -Vec3.unitY, gum) |> ignore
        let heart = m.Corner(Vec3(0., -0.0905, -0.06), -Vec3.unitY, gum)
        for i in 0 .. ring.Length - 1 do m.Face(first + i, first + (i + 1) % ring.Length, heart)
        // Stollen: Querrippen über Ballen und Ferse, das Fußgewölbe bleibt frei.
        for z in [| -0.180; -0.156; -0.132; -0.108; -0.084; -0.060; 0.022; 0.046; 0.068 |] do
            let half = (foot (z * 0.985)).[1] + 0.001
            for s in [| -1.0; 1.0 |] do
                F.block m (Vec3(s * half * 0.53, -0.0945, z)) Vec3.unitX Vec3.unitY Vec3.unitZ (Vec3(half * 0.43, 0.0050, 0.0075)) 0.0015 (F.tone gum 1.5) (F.tone gum 2.6)
        // Spannplatte und Zehenkappe
        let shell = upper 0.002
        F.plate m shell { armour with Rise = 0.010; Sink = 0.004; Face = ironPale }
            [| -1.22, -0.040; -0.75, -0.030; 0.75, -0.030; 1.22, -0.040; 1.24, -0.078; 0.72, -0.092; -0.72, -0.092; -1.24, -0.078 |]
        F.groove m shell 0.0106 ironPale [| -0.40, -0.034; -0.32, -0.062; 0.32, -0.062; 0.40, -0.034 |]
        F.plate m shell { armour with Rise = 0.006; Sink = 0.004; Face = iron }
            [| -1.30, -0.128; -0.70, -0.116; 0.70, -0.116; 1.30, -0.128; 1.34, -0.176; 0.80, -0.193; -0.80, -0.193; -1.34, -0.176 |]
        both (fun s -> F.bolt m shell (s * 0.98) -0.060 0.010 0.0036 steel)
        F.plate m shell { armour with Rise = 0.007; Sink = 0.004; Face = ironDark }
            [| 1.30, 0.034; 0.80, 0.030; 0.55, 0.056; 0.80, 0.070; 1.38, 0.066 |]
        F.plate m shell { armour with Rise = 0.007; Sink = 0.004; Face = ironDark }
            [| -1.30, 0.034; -0.80, 0.030; -0.55, 0.056; -0.80, 0.070; -1.38, 0.066 |]
        F.build Vec3.zero m

    /// Rechtes und linkes Teil. Links entfallen Kerben und Holster.
    let private pair (right: MeshData) (left: MeshData) = [| right; F.mirror left |]
    let upperArms () = pair (upperArm true) (upperArm false)
    /// Rechter Unterarm mit Schiene, Ellbogen im Ursprung.
    let guardedArm () = foreArm ()
    let foreArms () = let part = foreArm () in pair part part
    let gloves curl = let part = glove curl in pair part part
    let thighs () = pair (thigh true) (thigh false)
    let knees () = let part = knee () in pair part part
    let shins () = let part = shin () in pair part part
    let boots () = let part = boot () in pair part part
