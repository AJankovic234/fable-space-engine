namespace SpaceEngine

// =====================================================================================
//  SkirMesh.fs  -  XENO-LJ "Skir-Uzath", der Zehrer (Schen-Technologie)
//
//  Halb Höhlenskorpion, halb Pfeilschwanzkrebs: ein flacher, bleicher Schild, weit
//  gespreizte Scheren, drei Paar zurückgelegte Beine statt Flügeln. Hinter dem Schild
//  steigt der gegliederte Schwanz auf und biegt sich über den Rücken nach vorn. Stachel
//  (`barb`) und Sehne (`link`) sind eigene Modelle, weil sie das Schiff verlassen.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X. Maße in Metern.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module SkirMesh =
    open XenoKit

    // ---------------------------------------------------------------------------------
    //  Schild: eine Hufeisenfläche über (u längs 0..1, w quer -1..1)
    // ---------------------------------------------------------------------------------

    let private wide = 1.42
    let private front w = 0.15 - 1.80 * sqrt (max 0.0 (1.0 - 0.970 * w * w))
    let private rear (w: float) = 0.62 + 0.85 * Math.Pow(abs w, 3.5)
    let private rim w = -0.10 - 0.06 * w * w

    let private crown (u: float) (w: float) =
        let across = Math.Pow(max 0.0 (1.0 - Math.Pow(abs w, 2.4)), 0.75)
        let along = Math.Pow(max 0.0 (1.0 - Math.Pow(1.0 - clamp01 u, 2.4)), 0.62)
        0.56 * across * along * (1.0 - 0.20 * u * u * u)

    let private over (height: float -> float -> float) u w =
        let at u w = v (wide * w) (rim w + height u w) (mix (front w) (rear w) u)
        let w = max -0.985 (min 0.985 w)
        let e = 0.012
        let du = at (min 1.0 (u + e)) w - at (max 0.0 (u - e)) w
        let dw = at u (min 0.99 (w + e)) - at u (max -0.99 (w - e))
        at u w, Vec3.normalize (Vec3.cross du dw)

    /// Rücken des Schilds: Punkt und Normale nach oben.
    let private dome u w = over crown u w

    /// Bauchseite, Normale nach unten.
    let private belly u w =
        let p, n =
            over (fun u w ->
                -0.30 * Math.Pow(max 0.0 (1.0 - w * w), 0.6) * Math.Pow(sin (Math.PI * clamp01 (0.06 + 0.88 * u)), 0.7)) u w
        p, -n

    /// Höhe des Rückens samt Platte an einem Ort.
    let private deck x z lift =
        let w = x / wide
        v x (fst (dome ((z - front w) / (rear w - front w)) w)).Y z + v 0.0 lift 0.0

    // ---------------------------------------------------------------------------------
    //  Anbaupunkte
    // ---------------------------------------------------------------------------------

    let private pairOf (p: Vec3) = [| v -p.X p.Y p.Z; p |]

    let private launcher (x: float) = PlayerKit.mount (v x -0.590 -0.05) (v 0.0 0.0 -1.0) (v 0.0 -1.0 0.0) (PlayerKit.torpedoSpace PlayerKit.classI)
    let private flare (x: float) =
        PlayerKit.mount (v x -0.300 1.68) (v (0.40 * float (sign x)) -0.40 0.82) (v (float (sign x)) -1.0 0.0) (PlayerKit.flareSpace PlayerKit.classI)

    let hull : PlayerHull =
        { Engines = ShipHardpoints.skirDrives
          PortLight = v -1.42 -0.055 0.62
          StarboardLight = v 1.42 -0.055 0.62
          Beacon = v 0.0 2.015 1.98
          Retros = pairOf (v 0.52 -0.17 -1.62)
          Shield = pairOf (deck 0.70 -0.50 0.040)
          Armour = pairOf (deck 0.52 0.20 0.030)
          Relay = deck 0.0 -0.10 0.045
          TorpedoMounts = [| launcher -0.28; launcher 0.28 |]
          FlareMounts = [| flare -1.030; flare 1.030 |] }

    /// Maß des Stachels am Schwanzende. Im Flug spreizt er seine Haken und wächst.
    let barbRest = 0.62

    // ---------------------------------------------------------------------------------
    //  Farben: Knochen und Asche mit Umbra-Sätteln, darunter dunkelrotes Gewebe
    // ---------------------------------------------------------------------------------

    let private bone = v 0.450 0.350 0.232
    let private ash = v 0.270 0.198 0.132
    let private umber = v 0.086 0.030 0.022

    let private grown (p: Vec3) =
        let n = noise (p * 2.3 + v 3.0 7.0 2.0)
        let m = noise (p * 4.4 + v 8.0 1.0 6.0)
        // Dunkle Winkelbänder ziehen quer über den bleichen Rücken.
        let band = smooth 0.30 0.95 (sin (p.Z * 6.2 - abs p.X * 3.4 + 2.6 * n))
        Vec3.lerp (Vec3.lerp bone ash (0.70 * smooth 0.40 0.78 n)) umber (max (0.80 * smooth 0.62 0.86 m) (0.62 * band))

    let private coral k unrest = MeshColor.plasma (1.30 * k) (0.185 * k) (0.115 * k) unrest
    let private venom k = MeshColor.glass (0.80 * k) (0.075 * k) (0.035 * k) 0.85
    let private flesh shade = MeshColor.rubber (0.190 * shade) (0.034 * shade) (0.030 * shade)
    let private coat = XenoKit.coat grown (v 0.640 0.540 0.400) (coral 0.95 0.25)
    let private shell = coat.Shell
    let private hem = coat.Hem
    let private saddle shade (p: Vec3) =
        let c = umber * (shade * (0.80 + 0.40 * noise (p * 6.3)))
        MeshColor.chitin c.X c.Y c.Z

    /// Kleiner Dorn mit wenigen Flächen für Zähne, Höcker und Kämme.
    let private thorn pen (pts: Vec3[]) radius slim reference shade =
        limb pen 5 3 (spline pts) reference (fun t -> (let r = radius * (0.03 + 0.97 * Math.Pow(1.0 - t, 0.72)) in r, r * slim))
            (fun t k p -> if t > 0.6 || k = 1 then hem shade p else shell (0.85 * shade) p) false false

    // ---------------------------------------------------------------------------------
    //  Schild und Bauch
    // ---------------------------------------------------------------------------------

    /// Gewebe unter den Platten, oben und unten; in den Fugen des Rückens glimmt es.
    let private core pen =
        let nu, nw = 16, 18
        for skin, sink in [ dome, 0.020; belly, 0.0 ] do
            let bed = Array.init (nu + 1) (fun i -> Array.init (nw + 1) (fun j -> skin (float i / float nu) (mix -0.985 0.985 (float j / float nw))))
            let grid = bed |> Array.map (Array.map (fun (p, n) -> p - n * sink))
            let tones =
                Array.init (nu + 1) (fun i ->
                    Array.init (nw + 1) (fun j ->
                        if sink > 0.0 then coral 0.34 0.55
                        else flesh ((if i % 2 = 0 then 0.95 else 0.50) * (if j % 2 = 0 then 1.0 else 0.75))))
            round pen (fun () -> sheet pen grid tones (fun i j _ -> snd bed.[i].[j]))
        // Abschluss hinten zwischen Rücken und Bauch.
        for j in 0 .. nw - 1 do
            let w k = mix -0.985 0.985 (float k / float nw)
            let top k = fst (dome 1.0 (w k)) - v 0.0 0.02 0.0
            let low k = fst (belly 1.0 (w k))
            quad pen (top j) (top (j + 1)) (low (j + 1)) (low j) (flesh 0.55) Vec3.unitZ

    /// Rückenplatte zwischen u0..u1 und w0..w1, die Hinterkante mit freier Spitze.
    let private plate pen u0 u1 w0 w1 lift spike nu nw =
        let at u w =
            let back = u1 + spike * (Math.Pow(1.0 - abs w, 1.3) - 0.40 * abs w)
            dome (mix u0 back u) (mix w0 w1 ((w + 1.0) * 0.5))
        let height u w = 0.012 + lift * Math.Pow(u, 1.4) + 0.012 * bump 0.0 0.45 w - 0.006 * w * w
        scute pen nu nw at height (0.034 + lift * 0.4) (fun u w -> (0.42 + 0.72 * smooth 0.02 0.50 u) * (1.0 - 0.10 * abs w))

    /// Körnige Kiele: Reihen kleiner Höcker, wie sie Skorpione auf dem Schild tragen.
    let private keel pen w u0 u1 count size =
        for i in 0 .. count - 1 do
            let t = float i / float (count - 1)
            let p, n = dome (mix u0 u1 t) w
            let r = size * (0.65 + 0.35 * sin (Math.PI * t))
            thorn pen [| p + n * 0.006; p + n * (0.030 + r * 0.9) + Vec3.unitZ * (r * 0.25); p + n * (0.030 + r * 1.5) + Vec3.unitZ * (r * 0.95) |] r 0.85 Vec3.unitX 1.0

    /// Wulst um den Schild, hinten in den langen Wangendorn ausgezogen. Darunter läuft die Leuchtnaht.
    let private brim pen =
        let path =
            spline [| v 0.0 -0.100 -1.665; v 0.55 -0.108 -1.515; v 1.00 -0.132 -1.130; v 1.32 -0.152 -0.55; v 1.435 -0.162 0.10
                      v 1.430 -0.168 0.80; v 1.370 -0.172 1.46; v 1.245 -0.170 2.02 |]
        limb pen 8 30 path Vec3.unitY
            (fun t -> (let r = 0.082 * (0.03 + 0.97 * Math.Pow(1.0 - smooth 0.62 1.0 t, 0.85)) in r, r * 0.86))
            (fun t k p -> if k = 1 || k = 2 then hem 1.02 p else shell (0.74 + 0.20 * t) p) false false
        strand pen 6 3 7 26 (fun t -> path (0.80 * t) + v 0.0 -0.052 0.030) Vec3.unitY
            (fun _ -> 0.030, 0.030) (fun t _ _ -> coral (1.25 - 0.50 * t) 0.45) false false
        // Drei Randdornen vor dem Wangendorn.
        for t in [ 0.50; 0.61; 0.72 ] do
            let p = path t
            thorn pen [| p; p + v 0.10 0.0 0.10; p + v 0.17 0.01 0.26 |] 0.046 0.70 Vec3.unitY 1.0

    let private shield pen =
        // Seitenfelder zweireihig, die Naht dazwischen glimmt.
        plate pen 0.060 0.470 0.335 0.640 0.034 0.05 5 5
        plate pen 0.500 0.965 0.335 0.640 0.040 0.03 5 5
        plate pen 0.070 0.520 0.675 0.960 0.030 0.04 5 5
        plate pen 0.555 0.985 0.675 0.960 0.036 0.02 5 5
        keel pen 0.305 0.52 0.93 5 0.034
        keel pen 0.657 0.16 0.94 9 0.026

    /// Bauchplatten, zwei Reihen leuchtender Kämme (Fühlorgane) und die Kieferklauen.
    let private under pen =
        for u0, u1 in [ 0.14, 0.40; 0.43, 0.66; 0.69, 0.90 ] do
            let at u w = belly (mix u0 u1 u) (mix 0.05 0.60 ((w + 1.0) * 0.5))
            scute pen 4 5 at (fun u _ -> 0.010 + 0.020 * u) 0.034 (fun u _ -> 0.50 + 0.30 * u)
        for i in 0 .. 6 do
            let p = v (0.52 + 0.085 * float i) (-0.385 + 0.022 * float i) (0.42 + 0.030 * float i)
            thorn pen [| p; p + v 0.012 -0.075 0.060; p + v 0.020 -0.095 0.165 |] 0.030 0.45 Vec3.unitX 0.9
            strand pen 6 0 6 2 (fun t -> p + v (0.014 * t) (-0.092 - 0.010 * t) (0.060 + 0.080 * t)) Vec3.unitY (fun t -> (let r = 0.014 * (1.0 - 0.6 * t) in r, r))
                (fun _ _ _ -> coral 1.05 0.40) false false
        // Kieferklauen unter der Stirn.
        limb pen 8 5 (spline [| v 0.13 -0.17 -1.40; v 0.155 -0.17 -1.62; v 0.165 -0.185 -1.82 |]) Vec3.unitY
            (fun t -> (let r = 0.075 + 0.030 * sin (Math.PI * t) in r, r * 1.1)) (fun t k p -> if k % 3 = 0 then hem 0.85 p else shell (0.62 + 0.25 * t) p) true true
        horn pen [| v 0.205 -0.18 -1.80; v 0.225 -0.20 -1.93; v 0.165 -0.215 -2.06 |] 0.040 0.8 Vec3.unitY 1.0
        horn pen [| v 0.120 -0.19 -1.80; v 0.095 -0.21 -1.91; v 0.120 -0.22 -2.01 |] 0.034 0.8 Vec3.unitY 1.0

    /// Augen: zwei Scheitelaugen auf einem Hügel vor dem Drehkranz und je drei Randaugen.
    let private eyes pen =
        let bead (c: Vec3) (n: Vec3) r =
            let side = Vec3.normalize (Vec3.cross n Vec3.unitZ)
            let up = Vec3.cross side n
            let ring rho lift k = (let a = tau * float (k % 8) / 8.0 in c + (side * cos a + up * sin a) * (r * rho) + n * (r * lift))
            let levels = [| 1.22, -0.35; 1.00, 0.10; 0.80, 0.58; 0.44, 0.90 |]
            let grid = levels |> Array.map (fun (rho, lift) -> Array.init 9 (ring rho lift))
            let tones = [| iron; venom 0.45; venom 1.25; venom 0.30 |] |> Array.map (fun tone -> Array.create 9 tone)
            round pen (fun () ->
                sheet pen grid tones (fun _ _ m -> m - c)
                for k in 0 .. 7 do tri pen (c + n * r) (ring 0.44 0.90 k) (ring 0.44 0.90 (k + 1)) (venom 0.02) (venom 0.30) (venom 0.30) n)
        let u, w = 0.052, 0.080
        let p, n = dome u w
        bead (p + n * 0.045) (Vec3.normalize (n + v 0.35 0.25 -0.25)) 0.072
        for u, w, r in [ 0.050, 0.350, 0.050; 0.056, 0.430, 0.044; 0.064, 0.505, 0.036 ] do
            let p, n = dome u w
            bead (p + n * 0.020) n r

    // ---------------------------------------------------------------------------------
    //  Scheren
    // ---------------------------------------------------------------------------------

    let private claw pen =
        let joint (c: Vec3) r =
            limb pen 10 2 (fun t -> c + v 0.0 (mix -0.5 0.5 t * r * 2.2) 0.0) Vec3.unitX (fun t -> (let k = r * (0.80 + 0.35 * sin (Math.PI * t)) in k, k)) (flat (flesh 0.85)) true true
            limb pen 10 1 (fun t -> c + v 0.0 (mix 0.95 1.18 t * r) 0.0) Vec3.unitX (fun _ -> r * 0.50, r * 0.50) (flat (coral 0.95 0.30)) false true
        let part a b (r0: float) (r1: float) steps =
            limb pen 9 steps (spline a) Vec3.unitY
                (fun t -> (let r = mix r0 r1 t * (0.80 + 0.30 * Math.Pow(sin (Math.PI * clamp01 (0.08 + 0.84 * t)), 0.7)) in r, r * b))
                (fun t k p -> if t < 0.13 || t > 0.90 then saddle 1.1 p elif k = 1 || k = 2 then hem 0.98 p else shell 0.92 p) true true
        part [| v 0.92 -0.16 -0.96; v 1.22 -0.09 -1.16; v 1.52 -0.05 -1.30 |] 0.95 0.120 0.135 7
        joint (v 1.55 -0.06 -1.33) 0.112
        part [| v 1.58 -0.06 -1.35; v 1.80 -0.10 -1.52; v 1.90 -0.15 -1.78 |] 0.95 0.130 0.140 7
        joint (v 1.90 -0.16 -1.84) 0.105
        // Handteller: dick, oben mit zwei Kielen, zur Gabel hin offen.
        let palm = spline [| v 1.90 -0.17 -1.84; v 1.88 -0.19 -2.08; v 1.80 -0.20 -2.32; v 1.76 -0.20 -2.52 |]
        limb pen 14 12 palm Vec3.unitY
            (fun t ->
                let r = curve [| 0.0, 0.120; 0.18, 0.215; 0.45, 0.292; 0.72, 0.285; 0.92, 0.225; 1.0, 0.165 |] t
                r, r * 0.80)
            (fun t k p ->
                if t < 0.10 then saddle 1.0 p
                elif k = 2 || k = 4 then hem 1.05 p
                elif k = 3 then shell 1.05 p
                elif t > 0.90 then flesh 0.8
                else shell (0.95 - 0.12 * t) p) true true
        // Rohrmund des Zusatzgeschützes zwischen den Fingern.
        turned pen 12 (v 1.76 -0.20 -2.52) [| 0.10, 0.125; 0.0, 0.112; 0.0, 0.074; 0.09, 0.055 |] (fun i -> if i = 1 then burnished else iron) false
        disc pen 10 (v 1.76 -0.20 -2.46) 0.062 (coral 0.75 0.2) -Vec3.unitZ
        let finger path (fat: float) =
            limb pen 8 11 path Vec3.unitY (fun t -> (let r = fat * (0.04 + 0.96 * Math.Pow(1.0 - t, 0.60)) in r, r * 1.15))
                (fun t k p -> if t > 0.74 then saddle 0.95 p elif k = 1 || k = 2 then hem 1.0 p else shell (0.90 + 0.15 * t) p) true true
        let outer = spline [| v 1.965 -0.20 -2.34; v 2.105 -0.205 -2.62; v 2.080 -0.21 -2.94; v 1.900 -0.215 -3.22 |]
        let inner = spline [| v 1.590 -0.20 -2.36; v 1.450 -0.205 -2.62; v 1.470 -0.21 -2.88; v 1.620 -0.215 -3.12 |]
        finger outer 0.120
        finger inner 0.102
        // Zähne an den Innenkanten.
        for i in 0 .. 5 do
            let t = 0.30 + 0.105 * float i
            for path, side in [ outer, -1.0; inner, 1.0 ] do
                let p = path t + v (side * 0.060 * (1.0 - 0.7 * t)) 0.0 0.0
                thorn pen [| p; p + v (side * 0.028) 0.0 -0.008; p + v (side * 0.052) 0.0 -0.022 |] 0.022 0.8 Vec3.unitY 1.0

    // ---------------------------------------------------------------------------------
    //  Beine: zurückgelegt, die Endglieder flach wie Flossen
    // ---------------------------------------------------------------------------------

    let private leg pen i =
        let z = -0.52 + 0.50 * float i
        let out = [| 0.0; 0.04; -0.10 |].[i]
        let hip, knee, shin = v 1.12 -0.24 z, v (1.82 + out) 0.16 (z + 0.24), v (2.20 + out) -0.06 (z + 0.84)
        let tip = v (2.10 + out) -0.52 (z + 1.56)
        let seg a b (r0: float) (r1: float) slim =
            limb pen 8 6 (fun t -> Vec3.lerp a b t + v 0.0 (0.05 * sin (Math.PI * t)) 0.0) Vec3.unitY
                (fun t -> (let r = mix r0 r1 t * (0.82 + 0.26 * sin (Math.PI * t)) in r, r * slim))
                (fun t k p -> if t > 0.88 || t < 0.10 then saddle 1.0 p elif k = 1 || k = 2 then hem 0.95 p else shell 0.88 p) true true
        seg hip knee 0.092 0.076 1.10
        seg knee shin 0.074 0.056 1.15
        limb pen 8 2 (fun t -> knee + v (mix -0.055 0.055 t) 0.0 0.0) Vec3.unitY (fun _ -> 0.060, 0.060) (flat (coral 0.85 0.35)) true true
        // Endglied als flache Klinge mit leuchtender Schneide.
        let blade = spline [| shin; Vec3.lerp shin tip 0.42 + v 0.05 -0.02 0.02; tip |]
        limb pen 8 9 blade Vec3.unitX (fun t -> (let r = 0.120 * (0.04 + 0.96 * Math.Pow(1.0 - t, 0.70)) * (0.55 + 0.45 * smooth 0.0 0.25 t) in r, r * 0.26))
            (fun t k p -> if k = 0 || k = 7 then hem 1.05 p elif t > 0.70 then saddle 1.0 p else shell 0.95 p) true true
        strand pen 6 0 6 8 (fun t -> blade (mix 0.10 0.80 t) + v 0.030 0.018 0.0) Vec3.unitY (fun t -> (let r = 0.013 * (1.0 - 0.6 * t) in r, r))
            (fun _ _ _ -> coral 1.10 0.45) false false

    // ---------------------------------------------------------------------------------
    //  Hinterleib und Schwanz
    // ---------------------------------------------------------------------------------

    let private topLine = curve [| 0.30, 0.30; 0.70, 0.335; 1.20, 0.325; 1.70, 0.315; 2.20, 0.330; 2.50, 0.345 |]
    let private bottomLine = curve [| 0.30, -0.28; 0.70, -0.25; 1.20, -0.215; 1.70, -0.150; 2.20, -0.045; 2.50, 0.030 |]
    let private halfWidth = curve [| 0.30, 0.56; 0.70, 0.545; 1.20, 0.475; 1.70, 0.385; 2.20, 0.270; 2.50, 0.200 |]

    /// Haut des Hinterleibs; Winkel 0 = Rücken, 90° = Flanke, 180° = Bauch.
    let private skin (z: float) (angle: float) =
        let top, bottom, half = topLine z, bottomLine z, halfWidth z
        let mid = mix bottom top 0.45
        let s, c = sin angle, cos angle
        let high = if c >= 0.0 then top - mid else mid - bottom
        v (half * s) (mid + high * c) z, Vec3.normalize (v (s / half) (c / high) 0.0)

    let private abdomen pen =
        let n, steps = 14, 15
        let z i = mix 0.40 2.50 (float i / float steps)
        let grid = Array.init (steps + 1) (fun i -> Array.init (n + 1) (fun k -> (let p, out = skin (z i) (tau * float (k % n) / float n) in p - out * 0.020)))
        let tones = grid |> Array.mapi (fun i ring -> ring |> Array.mapi (fun k _ -> if i % 3 = 0 then coral 0.55 0.50 else flesh (if k % 2 = 0 then 0.9 else 0.6)))
        round pen (fun () -> sheet pen grid tones (fun i _ m -> m - v 0.0 0.05 ((z i + z (i + 1)) * 0.5)))
        for i in 0 .. 4 do
            let z0 = 0.52 + 0.385 * float i
            let z1 = z0 + 0.345
            let ring a0 a1 lift nw shade =
                let at u w = skin (mix z0 (z1 + 0.035 * (1.0 - w * w)) u) (rad (mix a0 a1 ((w + 1.0) * 0.5)))
                scute pen 4 nw at (fun u w -> 0.010 + lift * Math.Pow(u, 1.4) + 0.010 * bump 0.0 0.18 w) 0.040 (fun u _ -> shade * (0.40 + 0.75 * smooth 0.02 0.55 u))
            ring -108.0 108.0 0.040 12 1.0
            ring 114.0 246.0 0.022 6 0.75

    /// Mittellinie des Schwanzes: hinten hoch, über dem Rücken nach vorn, die Blase am Ende gesenkt.
    let private arch =
        spline [| v 0.0 0.17 2.34; v 0.0 0.32 2.70; v 0.0 0.72 2.95; v 0.0 1.22 2.93; v 0.0 1.62 2.62; v 0.0 1.80 2.13
                  v 0.0 1.85 1.58; v 0.0 1.79 1.08 |]

    let private tail pen =
        let count = 6
        for i in 0 .. count - 1 do
            let t0, t1 = float i / float count, float (i + 1) / float count
            let a, c = mix t0 t1 0.05, mix t0 t1 0.93
            let r = mix 0.225 0.150 (float i / float (count - 1))
            limb pen 12 8 (fun t -> arch (mix a c t)) Vec3.unitX
                (fun t -> (let k = r * (0.74 + 0.30 * Math.Pow(sin (Math.PI * clamp01 (0.06 + 0.86 * t)), 0.55)) in k, k * 1.08))
                (fun t k p ->
                    if t > 0.86 then saddle 1.0 p
                    elif k % 3 = 1 then hem 1.05 p
                    elif i = count - 1 then saddle (1.2 + 0.5 * t) p
                    else shell (0.86 + 0.20 * t) p) true true
            // Glimmendes Gelenk zum nächsten Glied.
            limb pen 10 2 (fun t -> arch (min 1.0 (mix (c - 0.012) (t1 + 0.012) t))) Vec3.unitX (fun _ -> r * 0.70, r * 0.74) (flat (coral 0.90 0.50)) false false
            // Zwei Dornen am hinteren Rand, außen am Bogen.
            let p = arch (mix a c 0.86)
            let course = Vec3.normalize (arch (min 1.0 (c + 0.01)) - arch (c - 0.03))
            let outward = Vec3.normalize (Vec3.cross course Vec3.unitX)
            let outward = if Vec3.dot outward (p - v 0.0 1.0 1.7) < 0.0 then -outward else outward
            for s in sides do
                let root = p + v (s * r * 0.55) 0.0 0.0 + outward * (r * 0.72)
                thorn pen [| root; root + outward * 0.050 + course * 0.030; root + outward * 0.085 + course * 0.110 |] 0.034 0.8 Vec3.unitX 1.0

    /// Giftblase und Köcher. Durch die Haut der Blase leuchtet das Gift.
    let private bulb pen =
        let tip = ShipHardpoints.skirSting
        let path = spline [| v 0.0 1.785 1.05; v 0.0 1.755 0.82; v 0.0 1.700 0.58; v 0.0 tip.Y (tip.Z + 0.14) |]
        limb pen 14 12 path Vec3.unitX
            (fun t -> (let r = curve [| 0.0, 0.110; 0.20, 0.205; 0.46, 0.248; 0.70, 0.205; 0.90, 0.130; 1.0, 0.118 |] t in r, r * 0.96))
            (fun t k p ->
                if t < 0.08 then saddle 1.0 p
                elif t > 0.86 then saddle 0.9 p
                elif k % 7 = 3 || k % 7 = 4 then venom (0.45 + 0.75 * sin (Math.PI * t))
                elif k % 7 = 0 then hem 1.05 p
                else shell 0.98 p) true false
        turned pen 14 tip [| 0.16, 0.128; 0.02, 0.122; 0.0, 0.104; 0.0, 0.078; 0.10, 0.060 |] (fun i -> if i = 2 then burnished elif i = 3 then coral 1.0 0.3 else iron) false
        disc pen 12 (tip + v 0.0 0.0 0.10) 0.064 (coral 1.15 0.3) -Vec3.unitZ

    // ---------------------------------------------------------------------------------
    //  Triebwerke, Drehkranz, Beschläge
    // ---------------------------------------------------------------------------------

    let private engine pen =
        let exit, r = ShipHardpoints.skirDrives.[1]
        let at dz = v exit.X exit.Y (exit.Z + dz)
        limb pen 10 6 (spline [| v 0.62 -0.12 0.40; v 0.76 -0.13 0.72; at -0.86 |]) Vec3.unitY (fun t -> (let r = mix 0.175 0.135 t in r, r))
            (fun t k _ -> flesh ((if k % 2 = 0 then 1.05 else 0.50) * (if int (t * 6.0 + 0.5) % 2 = 0 then 1.0 else 0.6))) true false
        turned pen 16 exit
            [| -0.94, 0.125; -0.90, 0.180; -0.76, 0.222; -0.44, 0.236; -0.42, 0.212; -0.36, 0.212; -0.34, 0.240; -0.25, 0.240; -0.23, 0.220; 0.0, r |]
            (fun i -> if i = 4 then coral 1.20 0.45 elif i <= 1 || i = 7 then iron elif i = 2 || i = 8 then gunmetal else burnished) false
        for i in 0 .. 5 do
            let a = tau * (float i + 0.5) / 6.0
            let out, side = v (cos a) (sin a) 0.0, v -(sin a) (cos a) 0.0
            block pen (at -0.10 + out * 0.220) (side * 0.054) (out * 0.012) (Vec3.unitZ * 0.095) (if i % 2 = 0 then gunmetal else burnished)
        turned pen 16 exit [| 0.0, r; 0.0, r * 0.91 |] (fun _ -> iron) false
        bell pen 16 exit [| 0.0, r * 0.91; -0.07, r * 0.86; -0.16, r * 0.74; -0.25, r * 0.60 |] (v 0.90 0.09 0.05) (v 1.20 0.42 0.26)
        // Rippe des Schilds über der Trommel.
        horn pen [| v 0.86 0.10 0.70; v 0.90 0.20 1.02; v 0.92 0.18 1.34; v 0.90 0.10 1.62 |] 0.075 0.50 Vec3.unitZ 1.0

    /// Scheitelhügel mit dem Drehkranz: in der Mitte eben, zum Rand in den Schild gezogen.
    let private seat pen =
        let mount = ShipHardpoints.skirTurret
        let y = mount.Y - 0.48
        let n, flat = 28, 0.532
        // Vorn fällt der Hügel knapp vor den Scheitelaugen ab, seitlich und hinten läuft er breit aus.
        let brink k = (let s = sin (tau * float (k % n) / float n) in 0.640 + 0.300 * smooth -0.45 0.55 s + (if k % 2 = 0 then 0.0 else 0.030 * smooth -0.3 0.4 s))
        let at r height k = (let a = tau * float (k % n) / float n in v (cos a * r) height (mount.Z + sin a * r))
        let sunk r k =
            let p = at r y k
            (deck p.X (max (front (p.X / wide) + 0.02) p.Z) 0.0).Y
        for k in 0 .. n - 1 do
            let p, q = at 0.300 y k, at 0.300 y (k + 1)
            tri pen (v 0.0 y mount.Z) p q (saddle 0.9 p) (saddle 1.2 p) (saddle 1.2 q) Vec3.unitY
            if k % 4 <> 3 then
                quad pen (at 0.205 (y + 0.005) k) (at 0.205 (y + 0.005) (k + 1)) (at 0.226 (y + 0.005) (k + 1)) (at 0.226 (y + 0.005) k) (coral 0.75 0.15) Vec3.unitY
        round pen (fun () ->
            let grid =
                [| Array.init (n + 1) (at 0.300 y); Array.init (n + 1) (at 0.322 (y + 0.007)); Array.init (n + 1) (at 0.350 y)
                   Array.init (n + 1) (at flat y)
                   Array.init (n + 1) (fun k -> at (mix flat (brink k) 0.42) (mix y (sunk (brink k) k) (if k % 2 = 0 then 0.24 else 0.40)) k)
                   Array.init (n + 1) (fun k -> at (brink k) (sunk (brink k) k + 0.058) k)
                   Array.init (n + 1) (fun k -> at (brink k - 0.03) (sunk (brink k) k - 0.080) k) |]
            let tones =
                grid |> Array.mapi (fun i ring ->
                    ring |> Array.mapi (fun k p ->
                        let rib = if k % 2 = 0 then 1.15 else 0.42
                        if i = 1 then hem 0.90 p elif i <= 3 then saddle (1.0 + 0.3 * rib) p elif i = 6 then dark elif i = 5 then hem 1.05 p
                        else shell ([| 0.70; 0.0; 0.80; 0.98; 1.04 |].[i] * rib) p))
            sheet pen grid tones (fun i _ m -> (if i <= 2 then Vec3.zero else v m.X 0.0 (m.Z - mount.Z)) + Vec3.unitY * (if i = 5 then -0.5 else 0.7)))

    /// Angeschraubte Kennzeichen der Menschen: Positionslichter und Bremsdüsen.
    let private fittings (b: MeshBuilder) (parts: RoundParts) =
        for lamp, color in [ hull.PortLight, MeshColor.glow 1.0 0.10 0.04 0.95; hull.StarboardLight, MeshColor.glow 0.08 0.95 0.40 0.90 ] do
            b.Box(lamp - v 0.0 0.020 0.0, v 0.034 0.020 0.056, iron)
            b.Box(lamp, v 0.020 0.013 0.040, color)
        b.Box(hull.Beacon - v 0.0 0.028 0.0, v 0.034 0.028 0.034, iron)
        b.Box(hull.Beacon + v 0.0 0.010 0.0, v 0.020 0.014 0.020, MeshColor.glow 0.86 0.90 0.95 0.90)
        for nozzle in hull.Retros do PlayerKit.retro b parts PlayerKit.classI nozzle gunmetal

    let private build () =
        let b, parts = MeshBuilder(), RoundParts()
        let middle = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        core middle
        plate middle 0.085 0.420 -0.300 0.300 0.020 0.03 4 6
        plate middle 0.455 0.700 -0.300 0.300 0.030 0.02 4 6
        plate middle 0.730 0.985 -0.300 0.300 0.040 0.03 4 6
        seat middle
        abdomen middle
        tail middle
        bulb middle
        for side in sides do
            let pen = { middle with Side = side }
            shield pen
            brim pen
            under pen
            eyes pen
            claw pen
            for i in 0 .. 2 do leg pen i
            engine pen
            // Zeichen der Schen auf den Seitenfeldern.
            write pen (fun x y -> let p, n = dome (0.74 - 0.17 * y) (0.480 + 0.110 * x) in p + n * 0.046, n) 0.0075 (if side < 0.0 then seal else rune)
            for z in [ -0.27; 0.15 ] do rod pen 7 (v 0.23 -0.34 (z - 0.04)) (v 0.28 -0.562 z) 0.034 gunmetal
        fittings b parts
        // Registermarke der Menschen auf dem äußeren Feld an backbord.
        let mark u w = let p, n = dome u w in p + n * 0.046
        PlayerKit.sinMark b (mark 0.66 -0.90) (mark 0.66 -0.72) (mark 0.86 -0.72) (mark 0.86 -0.90) (v 0.0 -1.0 0.3) 0.010
        let torpedo = hull.TorpedoMounts |> Array.map (PlayerKit.torpedoPlate b PlayerKit.classI)
        let flares = hull.FlareMounts |> Array.map (fun m -> PlayerKit.flareCassette b PlayerKit.classI m 0.06)
        b, parts, { Torpedo = torpedo; Flare = flares }

    /// Rumpf und Vertexbereiche seiner Montageplatten.
    let mounted () : MeshData * LauncherPlates =
        let b, parts, plates = build ()
        PlayerNormals.finish parts (b.Build()) |> XenoLight.bake, plates

    let model () : MeshData = fst (mounted ())

    // ---------------------------------------------------------------------------------
    //  Stachel und Sehne
    // ---------------------------------------------------------------------------------

    /// Länge 1, Wurzel im Ursprung, Spitze bei -Z. Die drei Haken zeigen nach hinten.
    let barb () : MeshData =
        let b, parts = MeshBuilder(), RoundParts()
        let pen = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        limb pen 9 10 (fun t -> v 0.0 0.0 (-t)) Vec3.unitY
            (fun t -> (let r = curve [| 0.0, 0.060; 0.10, 0.092; 0.32, 0.105; 0.55, 0.070; 0.80, 0.034; 1.0, 0.002 |] t in r, r))
            (fun t k p -> if t > 0.62 then saddle 0.7 p elif k % 3 = 0 then coral 1.30 0.35 else hem (0.85 + 0.2 * t) p) true false
        limb pen 9 2 (fun t -> v 0.0 0.0 (mix 0.07 -0.03 t)) Vec3.unitY (fun _ -> 0.080, 0.080) (flat (flesh 1.0)) true true
        for i in 0 .. 2 do
            let a = tau * float i / 3.0 + Math.PI * 0.5
            let out = v (cos a) (sin a) 0.0
            let across = v -(sin a) (cos a) 0.0
            horn pen [| out * 0.055 - Vec3.unitZ * 0.62; out * 0.150 - Vec3.unitZ * 0.50; out * 0.255 - Vec3.unitZ * 0.32; out * 0.300 - Vec3.unitZ * 0.12 |] 0.050 0.55 across 1.05
        PlayerNormals.finish parts (b.Build())

    /// Ein Stück Sehne: Länge 1 nach -Z, Halbmesser 1. Drei Stränge winden sich um ein
    /// Drittel, deshalb setzt sich das Muster von Glied zu Glied fort.
    let link () : MeshData =
        let b, parts = MeshBuilder(), RoundParts()
        let pen = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        for i in 0 .. 2 do
            limb pen 6 5 (fun t -> (let a = tau * (float i + t) / 3.0 in v (cos a * 0.50) (sin a * 0.50) (-t))) Vec3.unitY
                (fun _ -> 0.50, 0.50) (fun _ k _ -> if k % 3 = 0 then flesh 1.9 else flesh 1.2) false false
        PlayerNormals.finish parts (b.Build())
