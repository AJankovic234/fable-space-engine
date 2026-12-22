namespace SpaceEngine

// =====================================================================================
//  KharMesh.fs  -  XENO-HSF "Khar-Vulkath", schwerer Alien-Jäger (Schen-Technologie)
//
//  Kein Werftbau, sondern gewachsener Panzer: Rückenschuppen überlappen wie Dachziegel,
//  darunter liegt dunkles Muskelgewebe. Statt einer Kanzel trägt der Kopf ein Facettenauge.
//  Alle Formen sind Flächen über zwei Parametern. Gebaut wird die Steuerbordseite,
//  `Pen.Side` spiegelt sie nach Backbord.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X. Maße in Metern.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module KharMesh =
    open XenoKit

    // ---------------------------------------------------------------------------------
    //  Anbaupunkte
    // ---------------------------------------------------------------------------------

    let private pair x y z = [| v -x y z; v x y z |]

    /// Freie Torpedoplätze unter dem Außenflügel, Täuschkörper auf der hinteren Plattenreihe.
    let private launcher (x: float) = PlayerKit.mount (v x -0.130 0.94) (v 0.0 0.0 -1.0) (v 0.0 -1.0 0.0) (PlayerKit.torpedoSpace PlayerKit.classI)
    let private flare (x: float) =
        PlayerKit.mount (v x 0.270 1.40) (v (0.34 * float (sign x)) 0.62 0.70) (v 0.0 1.0 0.0) (PlayerKit.flareSpace PlayerKit.classI)

    let hull : PlayerHull =
        { Engines = ShipHardpoints.kharDrives
          PortLight = v -3.40 -0.135 0.70
          StarboardLight = v 3.40 -0.135 0.70
          Beacon = v 0.0 0.700 3.36
          Retros = pair 0.93 -0.02 -1.30
          Shield = pair 1.82 0.258 0.78
          Armour = pair 0.30 0.905 -0.30
          Relay = v 0.0 0.866 2.45
          TorpedoMounts = [| launcher -2.72; launcher 2.72 |]
          FlareMounts = [| flare -2.42; flare 2.42 |] }

    /// Spitzen der Sporentorpedos unter den Flügeln, von innen nach außen.
    let sporeTips = [| for x in [ 1.90; 2.19 ] do for s in sides -> v (s * x) -0.31 -0.52 |]

    // ---------------------------------------------------------------------------------
    //  Farben
    // ---------------------------------------------------------------------------------

    let private bronze = v 0.128 0.092 0.066
    let private violet = v 0.090 0.066 0.096
    let private teal = v 0.052 0.084 0.086

    let private grown (p: Vec3) =
        let n = noise (p * 1.7 + v 3.0 1.0 7.0)
        let m = noise (p * 2.9 + v 11.0 5.0 2.0)
        Vec3.lerp (Vec3.lerp bronze violet (0.85 * smooth 0.38 0.72 n)) teal (0.62 * smooth 0.54 0.82 m)

    /// Panzer und Saum; `shade` dunkelt überdeckte Stellen ab.
    let private coat = XenoKit.coat grown (MeshColor.plasma 1.05 0.30 0.52 0.22)
    let private shell = coat.Shell
    let private hem = coat.Hem
    let private plasma k = MeshColor.plasma (0.50 * k) (0.24 * k) (1.02 * k) 0.55
    let private calm k = MeshColor.plasma (0.46 * k) (0.25 * k) (0.98 * k) 0.12
    let private lamp = MeshColor.glow 0.90 0.78 1.0 1.0

    // ---------------------------------------------------------------------------------
    //  Rumpf
    // ---------------------------------------------------------------------------------

    let private topLine =
        curve [| -1.95, -0.02; -1.55, 0.28; -1.05, 0.53; -0.45, 0.76; 0.20, 0.915; 0.70, 0.955; 1.25, 0.95
                 1.75, 0.90; 2.40, 0.77; 3.10, 0.66; 3.70, 0.60; 4.02, 0.60 |]
    let private bottomLine =
        curve [| -1.95, -0.34; -1.55, -0.50; -1.05, -0.58; -0.45, -0.66; 0.20, -0.68; 1.25, -0.58
                 2.40, -0.24; 3.10, 0.06; 3.70, 0.32; 4.02, 0.50 |]
    let private halfWidth =
        curve [| -1.95, 0.20; -1.55, 0.38; -1.05, 0.58; -0.45, 0.86; 0.20, 1.00; 1.25, 0.95; 1.75, 0.82
                 2.40, 0.55; 3.10, 0.36; 3.70, 0.19; 4.02, 0.05 |]

    /// Punkt und Querschnittsnormale der Haut; Winkel 0 = Rücken, 90° = Flanke, 180° = Bauch.
    let private skin (z: float) (angle: float) =
        let top, bottom, half = topLine z, bottomLine z, halfWidth z
        let mid = mix bottom top 0.42
        let s, c = sin angle, cos angle
        let power (x: float) = float (sign x) * Math.Pow(abs x, 0.90)
        let high = if c >= 0.0 then top - mid else mid - bottom
        v (half * power s) (mid + high * power c) z, Vec3.normalize (v (s / max 0.05 half) (c / max 0.05 high) 0.0)

    /// Muskelstränge unter dem Panzer. Quer laufende Rippen bleiben in den Fugen sichtbar.
    let private core pen =
        let n, steps = 16, 21
        let z i = mix -1.32 3.94 (float i / float steps)
        let grid =
            Array.init (steps + 1) (fun i ->
                Array.init (n + 1) (fun k ->
                    let p, out = skin (z i) (tau * float (k % n) / float n)
                    p - out * (if i % 2 = 0 then 0.035 else 0.068)))
        let tones = grid |> Array.mapi (fun i ring -> ring |> Array.mapi (fun k _ -> sinew ((if i % 2 = 0 then 0.95 else 0.34) * (if k % 2 = 0 then 1.0 else 0.72))))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m ->
                let z = (z i + z (i + 1)) * 0.5
                m - v 0.0 (mix (bottomLine z) (topLine z) 0.45) z)
            for k in 1 .. n - 2 do
                tri pen grid.[steps].[0] grid.[steps].[k] grid.[steps].[k + 1] dark dark dark Vec3.unitZ)

    /// Schwanzschuppe von z0 bis z1. Vorn taucht sie unter die vorige, die hintere Kante hebt
    /// ab und läuft in drei Spitzen aus. Ein Grat zieht über die Mitte, zwei flache daneben.
    let private tail pen z0 z1 spread lift spike =
        let at u w =
            let a = abs w
            let rear = z1 + spike * Math.Pow(1.0 - a, 1.3) + spike * 0.62 * bump 0.62 0.17 a - spike * 0.75 * a
            skin (mix z0 rear u) (w * rad spread)
        let height u w =
            let a = abs w
            let rise = Math.Pow(u, 1.35)
            -0.012 + lift * rise + (0.050 * bump 0.0 0.11 a + 0.032 * bump 0.62 0.15 a) * (0.25 + 0.75 * u)
            - 0.020 * bump 0.32 0.14 a * u
        scute pen 5 10 at height (0.060 + lift * 0.42) (fun u w -> (0.20 + 0.92 * smooth 0.05 0.46 u) * (1.0 - 0.16 * abs w))

    /// Schuppenreihe: Kielplatte in der Mitte, zwei Seitenplatten leicht nach achtern versetzt.
    /// Jede läuft hinten in eine freie Spitze aus.
    let private scales pen z0 z1 spread lift spike =
        let plate centre half back rise lean nu nw =
            let at u w =
                let a = abs (w - lean) / (1.0 + abs lean)
                skin (mix (z0 + back) (z1 + back + spike * Math.Pow(1.0 - a, 1.25) - spike * 0.70 * a) u) ((centre + w * half) * rad spread)
            let height u w =
                rise + lift * Math.Pow(u, 1.35) + 0.046 * bump lean 0.30 w * (0.30 + 0.70 * u) - 0.018 * w * w
            scute pen nu nw at height (0.062 + lift * 0.42) (fun u w -> (0.18 + 0.98 * smooth 0.05 0.44 u) * (1.0 - 0.10 * abs w))
        for s in sides do plate (s * 0.70) 0.36 0.09 -0.014 (s * 0.25) 4 5
        plate 0.0 0.42 0.0 0.024 0.0 5 6

    /// Schuppe an Schulter oder Lende zwischen zwei Winkeln.
    let private lateral pen z0 z1 a0 a1 lift =
        let at u w =
            let a = mix a0 a1 ((w + 1.0) * 0.5)
            skin (mix z0 (z1 + 0.12 * bump 0.35 0.45 w) u) (rad a)
        scute pen 4 4 at (fun u w -> 0.018 + lift * u + 0.02 * (1.0 - w * w)) 0.06 (fun u _ -> 0.34 + 0.70 * smooth 0.0 0.6 u)

    /// Bauchpanzer: breite, flache Querplatten.
    let private belly pen z0 z1 =
        scute pen 3 6 (fun u w -> skin (mix z0 (z1 + 0.10 * (1.0 - w * w)) u) (Math.PI + w * rad 52.0))
            (fun u _ -> 0.02 + 0.05 * u) 0.06 (fun u _ -> 0.36 + 0.42 * u)

    // ---------------------------------------------------------------------------------
    //  Flankenband mit Kiemen
    // ---------------------------------------------------------------------------------

    let private bandTop =
        spline [| v 0.70 0.12 -1.12; v 0.98 0.17 -0.60; v 1.09 0.16 -0.02; v 1.11 0.16 0.62; v 1.05 0.25 1.26; v 0.88 0.42 1.86; v 0.68 0.54 2.42 |]
    let private bandLow =
        spline [| v 0.80 -0.24 -1.42; v 1.24 -0.30 -0.72; v 1.42 -0.24 -0.04; v 1.45 -0.15 0.64; v 1.34 -0.01 1.32; v 1.12 0.12 1.98; v 0.86 0.20 2.66 |]

    let private band (t: float) (w: float) =
        let at t w =
            let k = (w + 1.0) * 0.5
            let p = Vec3.lerp (bandTop t) (bandLow t) k
            // Die Platte wölbt sich über die Flanke nach außen.
            p + v 0.07 0.05 0.0 * (1.0 - w * w)
        let p = at t w
        let along = at (min 1.0 (t + 0.01)) w - at (max 0.0 (t - 0.01)) w
        let down = at t (min 1.0 (w + 0.02)) - at t (max -1.0 (w - 0.02))
        let n = Vec3.normalize (Vec3.cross down along)
        p, (if n.X + n.Y < 0.0 then -n else n)

    let private bandPlate pen t0 t1 lift =
        let at u w = band (mix t0 (t1 + 0.018 * bump 0.55 0.35 w) u) w
        scute pen 5 5 at (fun u w -> 0.012 + lift * u + 0.016 * bump -0.2 0.3 w) 0.080 (fun u w -> (0.44 + 0.66 * smooth 0.0 0.42 u) * (1.0 - 0.14 * w))

    let private gillAxis (s: float) = v (mix 1.045 0.90 s) (mix 0.265 0.585 s) (mix -0.02 1.50 s)
    let private gillUp = Vec3.normalize (v -0.50 0.86 0.0)
    let private gillOut = Vec3.normalize (v 0.86 0.50 0.0)
    let private gillHalf (s: float) = 0.158 * Math.Pow(max 0.0 (sin (Math.PI * clamp01 s)), 0.70)

    /// Mandelförmige Öffnung mit glühenden Kiemen, darüber ein spitz auslaufendes Lid.
    let private gill pen =
        let rows, cols = 13, 4
        let grid =
            Array.init (rows + 1) (fun i ->
                let s = float i / float rows
                Array.init (cols + 1) (fun j ->
                    let q = 2.0 * float j / float cols - 1.0
                    gillAxis s + gillUp * (q * gillHalf s * 1.08) + gillOut * (-0.045 + 0.075 * (1.0 - q * q))))
        let tones =
            grid |> Array.map (fun row ->
                row |> Array.mapi (fun j _ ->
                    let q = 2.0 * float j / float cols - 1.0
                    let k = 1.0 - q * q
                    let k = k * k
                    MeshColor.plasma (mix 0.16 1.02 k) (mix 0.014 0.33 k) (mix 0.004 0.050 k) 0.10))
        round pen (fun () -> sheet pen grid tones (fun _ _ _ -> gillOut))
        for i in 0 .. 8 do
            let s = 0.085 + float i * 0.102
            let h = gillHalf s * 1.10
            let foot = gillAxis s
            strand pen 5 -1 2 4
                (fun t ->
                    let q = 2.0 * t - 1.0
                    foot + gillUp * (q * h) + gillOut * (-0.01 + 0.062 * (1.0 - q * q)) + Vec3.unitZ * (0.055 * q * q))
                gillOut (fun t -> 0.026 + 0.012 * (1.0 - abs (2.0 * t - 1.0)), 0.028)
                (fun t _ _ -> sinew (0.40 + 0.75 * (1.0 - abs (2.0 * t - 1.0)))) false false
        let lid u w =
            let s = mix -0.10 1.16 u
            let k = (w + 1.0) * 0.5
            let reach = mix 0.185 0.0 (Math.Pow(clamp01 (u * 1.02), 2.2))
            gillAxis s + gillUp * (gillHalf s + 0.004 + k * reach) + gillOut * (0.052 - 0.05 * k + 0.02 * u), gillOut
        scute pen 7 3 lid (fun u w -> 0.03 * (1.0 - w * w) + 0.03 * u) 0.07 (fun u w -> 0.80 + 0.24 * u - 0.10 * w)

    // ---------------------------------------------------------------------------------
    //  Kopf
    // ---------------------------------------------------------------------------------

    let private eyeCentre = v 0.0 -0.06 -1.40
    let private eyeAxes = v 0.47 0.44 0.66
    let private eyeAim = Vec3.normalize (v 0.0 0.30 -1.0)
    let private eyeUp = Vec3.cross Vec3.unitX eyeAim

    /// Punkt auf dem Augapfel: Winkel zur Blickachse und Azimut (90° = oben).
    let private onEye (rho: float) (azimuth: float) (lift: float) =
        let d = eyeAim * cos rho + (Vec3.unitX * cos azimuth + eyeUp * sin azimuth) * sin rho
        eyeCentre + v (d.X * (eyeAxes.X + lift)) (d.Y * (eyeAxes.Y + lift)) (d.Z * (eyeAxes.Z + lift)),
        Vec3.normalize (v (d.X / eyeAxes.X) (d.Y / eyeAxes.Y) (d.Z / eyeAxes.Z))

    /// Facettenauge: sechseckige Linsen aus Glas mit eigenem Licht, dunkle Stege dazwischen.
    let private eye pen =
        let pitch = 0.405
        let place (x: float) (y: float) lift = onEye (sqrt (x * x + y * y)) (atan2 y x) lift
        for j in -5 .. 5 do
            for i in -7 .. 7 do
                let x, y = pitch * (float i + 0.5 * float (abs j % 2)), pitch * 0.866 * float j
                let rho = sqrt (x * x + y * y)
                if rho < 1.44 then
                    let h = hash (float i * 1.7) (float j * 2.3) 4.0
                    let rim = smooth 0.35 1.45 rho
                    let c = Vec3.lerp (v 0.40 0.62 1.05) (v 0.36 0.20 0.82) (clamp01 (rim * 0.85 + 0.35 * (h - 0.4)))
                    let c = c * (0.78 + 0.44 * hash (float j) (float i * 3.1) 9.0) * (1.0 - 0.30 * rim)
                    let tone k = MeshColor.glass (min 1.4 (c.X * k)) (min 1.4 (c.Y * k)) (min 1.4 (c.Z * k)) 0.66
                    let corner k (scale: float) (lift: float) =
                        let a = rad (30.0 + 60.0 * float k)
                        let r = pitch * 0.5774 * scale
                        fst (place (x + cos a * r) (y + sin a * r) lift)
                    let top, out = place x y 0.034
                    round pen (fun () ->
                        for k in 0 .. 5 do
                            tri pen top (corner k 0.83 0.020) (corner (k + 1) 0.83 0.020) (tone 1.45) (tone 0.92) (tone 0.92) out)
                    for k in 0 .. 5 do
                        let a, c = corner k 0.83 0.020, corner (k + 1) 0.83 0.020
                        let p, q = corner k 1.0 -0.012, corner (k + 1) 1.0 -0.012
                        tri pen a c q (tone 0.42) (tone 0.42) dark out
                        tri pen a q p (tone 0.42) dark dark out

    /// Haubenplatte am Rand des Auges zwischen zwei Azimutwinkeln.
    let private hood pen a0 a1 r0 r1 peak nw =
        let at u w =
            let front = r0 - peak * Math.Pow(1.0 - abs w, 1.3)
            onEye (rad (mix front r1 u)) (rad (mix a0 a1 ((w + 1.0) * 0.5))) 0.0
        scute pen 6 nw at (fun u w -> 0.050 + 0.055 * smooth 0.0 0.7 u + 0.020 * bump 0.0 0.35 w) 0.080 (fun u _ -> 0.82 + 0.26 * u)

    let private head pen =
        // Kinn und Kiefer: Fangzähne unter dem Auge, seitlich zwei breite Mandibeln.
        horn pen [| v 0.275 -0.30 -1.66; v 0.395 -0.50 -1.90; v 0.360 -0.72 -2.06; v 0.250 -0.90 -2.13 |] 0.105 0.72 Vec3.unitY 1.0
        horn pen [| v 0.165 -0.38 -1.80; v 0.200 -0.54 -1.96; v 0.150 -0.74 -2.02 |] 0.058 0.9 Vec3.unitY 1.0
        horn pen [| v 0.060 -0.40 -1.86; v 0.070 -0.54 -1.98; v 0.048 -0.67 -2.00 |] 0.042 0.9 Vec3.unitY 1.0
        horn pen [| v 0.455 -0.16 -1.22; v 0.560 -0.36 -1.48; v 0.570 -0.58 -1.76; v 0.475 -0.78 -1.98 |] 0.135 0.62 Vec3.unitY 1.0
        // Wangenplatten übereinander.
        hood pen 6.0 54.0 92.0 146.0 12.0 6
        hood pen -40.0 4.0 86.0 142.0 14.0 6

    let private skull pen =
        limb pen 10 4 (spline [| v 0.0 -0.30 -1.02; v 0.0 -0.36 -1.45; v 0.0 -0.37 -1.84 |]) Vec3.unitY
            (fun t -> mix 0.46 0.20 (t * t), mix 0.30 0.10 (t * t)) (fun t k _ -> sinew (0.35 + 0.25 * float (k % 2) + 0.2 * t)) true true
        hood pen 54.0 126.0 84.0 150.0 24.0 8

    // ---------------------------------------------------------------------------------
    //  Fangarme mit Plasmaklingen
    // ---------------------------------------------------------------------------------

    let private clawOuter =
        spline [| v 1.70 -0.68 -1.12; v 1.86 -0.73 -1.72; v 1.78 -0.79 -2.36; v 1.53 -0.86 -3.02; v 1.17 -0.94 -3.62; v 0.82 -1.02 -4.08; v 0.580 -1.075 -4.36 |]
    let private clawInner =
        spline [| v 1.15 -0.70 -1.14; v 1.11 -0.76 -1.72; v 1.15 -0.82 -2.28; v 1.09 -0.89 -2.84; v 0.91 -0.96 -3.42; v 0.715 -1.03 -3.92; v 0.570 -1.075 -4.36 |]
    let private clawThick = curve [| 0.0, 0.165; 0.18, 0.185; 0.42, 0.150; 0.68, 0.100; 0.88, 0.055; 1.0, 0.006 |]

    let private claw pen =
        // Klinge: dicker Rücken außen, nach innen zur Schneide abfallend.
        let profile =
            [| 0.0, 0.0; 0.12, 0.78; 0.34, 1.0; 0.62, 0.70; 0.88, 0.22; 1.0, 0.02
               0.88, -0.16; 0.58, -0.56; 0.28, -0.84; 0.10, -0.62; 0.0, 0.0 |]
        let steps = 16
        let grid =
            Array.init (steps + 1) (fun i ->
                let s = float i / float steps
                let o, e, h = clawOuter s, clawInner s, clawThick s
                profile |> Array.map (fun (q, k) -> Vec3.lerp o e q + Vec3.unitY * (k * h)))
        let tones =
            grid |> Array.mapi (fun i ring ->
                let s = float i / float steps
                ring |> Array.mapi (fun k p ->
                    if k = 5 then hem 0.55 p
                    elif k <= 1 || k = 10 then hem (0.72 + 0.35 * s) p
                    else shell (0.80 + 0.30 * s - (if k > 5 then 0.30 else 0.0)) p))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m ->
                let s = (float i + 0.5) / float steps
                m - Vec3.lerp (clawOuter s) (clawInner s) 0.45)
            for k in 1 .. profile.Length - 3 do
                tri pen grid.[0].[0] grid.[0].[k] grid.[0].[k + 1] dark dark dark Vec3.unitZ)
        // Schneide: hinten knöcherne Sägezähne, zur Spitze hin glühendes Plasma.
        let edge = 48
        let tooth s =
            let x = (s - 0.10) / 0.62 * 8.0
            if x < 0.0 || x > 8.0 then 0.0 else (1.0 - (x - floor x)) * mix 0.085 0.050 (x / 8.0)
        let glow s = smooth 0.26 0.46 s
        let root i k =
            let s = mix 0.07 0.995 (float i / float edge)
            Vec3.lerp (clawOuter s) (clawInner s) 0.86 + Vec3.unitY * (k * clawThick s * 0.24)
        let tip i =
            let s = mix 0.07 0.995 (float i / float edge)
            let o, e = clawOuter s, clawInner s
            e + Vec3.normalize (e - o) * (tooth s + 0.030 * (1.0 - s)) + v 0.0 -0.012 0.0
        let tone i inner =
            let s = mix 0.07 0.995 (float i / float edge)
            let g = glow s
            if g < 0.02 then (if inner then hem 0.95 (tip i) else sinew 0.8)
            else
                let k = g * (if inner then mix 1.05 1.45 s else mix 0.45 0.85 s)
                MeshColor.plasma (0.52 * k) (0.24 * k) (1.02 * k) 0.35
        round pen (fun () ->
            for i in 0 .. edge - 1 do
                for k in sides do
                    let a, c = root i k, root (i + 1) k
                    let ta, tc = tone i false, tone (i + 1) false
                    let ea, ec = tone i true, tone (i + 1) true
                    tri pen a c (tip (i + 1)) ta tc ec (Vec3.unitY * k)
                    tri pen a (tip (i + 1)) (tip i) ta ec ea (Vec3.unitY * k))
        // Deckplatte der Zangenwurzel mit Zeichen und nach achtern gezogenem Sporn.
        let cover (u: float) (w: float) =
            let s = mix 0.015 0.44 u
            let k = (w + 1.0) * 0.5
            let q = mix 0.03 (mix 0.86 0.16 (u * u)) k
            let h = clawThick s
            let lift = curve [| 0.0, 0.10; 0.12, 0.78; 0.34, 1.0; 0.62, 0.70; 0.88, 0.22; 1.0, 0.0 |] q
            Vec3.lerp (clawOuter s) (clawInner s) q + Vec3.unitY * (lift * h), Vec3.normalize (v (0.30 - 0.7 * (q - 0.34)) 1.0 0.0)
        scute pen 7 5 cover (fun u w -> 0.030 + 0.020 * (1.0 - w * w)) 0.055 (fun u _ -> 0.96 + 0.16 * u)
        write pen (fun x y ->
                let p, n = cover (0.30 + 0.26 * y) (0.02 + 0.52 * x)
                p + n * 0.050, n) 0.0085 seal
        horn pen [| v 1.50 -0.66 -1.36; v 1.72 -0.62 -0.98; v 1.80 -0.52 -0.62; v 1.76 -0.38 -0.34 |] 0.175 0.50 Vec3.unitY 1.0
        // Ladespule außen unter der Zange, drei Ringe glühen.
        let coil t = spline [| v 1.70 -0.85 -1.06; v 1.80 -0.89 -1.38; v 1.78 -0.93 -1.70 |] t
        limb pen 8 11 coil Vec3.unitY (fun t -> (let r = 0.086 * (if t < 0.05 || t > 0.95 then 0.65 else 1.0) in r, r))
            (fun t _ _ ->
                let k = int (floor (t * 11.0 + 0.5))
                if k = 2 || k = 3 || k = 5 || k = 6 || k = 8 || k = 9 then MeshColor.plasma 0.74 0.15 0.66 0.10 else gunmetal) true true

    let private armPath = spline [| v 0.86 -0.28 -0.36; v 1.12 -0.40 -0.62; v 1.33 -0.52 -0.96; v 1.42 -0.62 -1.30 |]

    let private arm pen =
        let bulk = curve [| 0.0, 0.34; 0.30, 0.31; 0.62, 0.225; 1.0, 0.185 |]
        limb pen 10 10 armPath Vec3.unitY (fun t -> bulk t * 0.96, bulk t)
            (fun t k _ -> sinew ((if k % 2 = 0 then 1.0 else 0.42) * (if int (floor (t * 10.0 + 0.5)) % 2 = 0 then 1.0 else 0.55))) false true
        // Zwei Schalen über dem Oberarm; auf der äußeren steht ein Zeichen.
        let sleeve a0 a1 t0 t1 u w =
            let t = mix t0 (t1 + 0.05 * (1.0 - w * w)) u
            let p = armPath t
            let axis = Vec3.normalize (armPath (min 1.0 (t + 0.02)) - armPath (max 0.0 (t - 0.02)))
            let side = Vec3.normalize (Vec3.cross axis Vec3.unitY)
            let up = Vec3.cross side axis
            let a = rad (mix a0 a1 ((w + 1.0) * 0.5))
            let n = side * -(cos a) + up * sin a
            p + n * (bulk t), n
        scute pen 5 5 (sleeve 62.0 164.0 0.22 0.90) (fun u w -> 0.022 + 0.03 * u + 0.018 * (1.0 - w * w)) 0.055 (fun u _ -> 0.74 + 0.34 * u)
        scute pen 5 5 (sleeve -48.0 56.0 0.24 0.88) (fun u w -> 0.022 + 0.03 * u + 0.018 * (1.0 - w * w)) 0.055 (fun u _ -> 0.74 + 0.34 * u)
        write pen (fun x y ->
                let p, n = sleeve -48.0 56.0 0.24 0.88 (0.52 + 0.32 * y) (0.42 * x)
                p + n * 0.058, n) 0.0080 rune
        // Drehgelenk: gestufte Ringe um die Hochachse.
        let hub = v 1.42 -0.545 -1.32
        let up = Vec3.normalize (v 0.16 1.0 0.0)
        for r, h0, h1, color in [ 0.200, -0.24, 0.035, gunmetal; 0.150, 0.035, 0.062, burnished; 0.095, 0.062, 0.070, iron; 0.060, 0.070, 0.085, burnished ] do
            limb pen 14 1 (fun t -> hub + up * mix h0 h1 t) Vec3.unitZ (fun _ -> r, r) (flat color) false true

    // ---------------------------------------------------------------------------------
    //  Partikelwerfer: je Seite zwei Rohre übereinander, das obere mit offener Plasmakammer
    // ---------------------------------------------------------------------------------

    let private launcherGuns pen =
        let upper, lower = ShipHardpoints.kharGunRight, ShipHardpoints.kharLowerRight
        let x, y = upper.X, upper.Y
        let at dy z = v x (y + dy) z
        // Gehäuse mit abgeschrägten Kanten.
        let section z w lo hi =
            let c = 0.045
            [| v (x - w + c) (y + lo) z; v (x + w - c) (y + lo) z; v (x + w) (y + lo + c) z; v (x + w) (y + hi - c) z
               v (x + w - c) (y + hi) z; v (x - w + c) (y + hi) z; v (x - w) (y + hi - c) z; v (x - w) (y + lo + c) z |]
        let casing (rings: Vec3[][]) color =
            for i in 0 .. rings.Length - 2 do
                let a, c = rings.[i], rings.[i + 1]
                let mid = Array.reduce (+) a / 8.0
                for k in 0 .. 7 do
                    let j = (k + 1) % 8
                    let m = (a.[k] + a.[j]) * 0.5
                    quad pen a.[k] a.[j] c.[j] c.[k] color (m - v mid.X mid.Y m.Z)
            for ring, dir in [ rings.[0], -Vec3.unitZ; rings.[rings.Length - 1], Vec3.unitZ ] do
                for k in 1 .. 6 do tri pen ring.[0] ring.[k] ring.[k + 1] color color color dir
        casing [| section -1.70 0.085 -0.09 0.09; section -1.58 0.135 -0.15 0.14; section -0.98 0.150 -0.17 0.16; section -0.66 0.105 -0.12 0.11 |] gunmetal
        casing [| section -1.62 0.060 0.13 0.20; section -1.36 0.075 0.14 0.235; section -1.06 0.070 0.14 0.21 |] burnished
        casing [| section -1.56 0.105 -0.380 -0.15; section -1.38 0.125 -0.40 -0.15; section -0.94 0.100 -0.34 -0.15 |] iron
        // Beleuchtete Anzeigefelder an der Flanke.
        for z in [ -1.46; -1.37; -1.28; -1.19 ] do
            block pen (v (x + 0.146) (y + 0.015) z) (Vec3.unitX * 0.008) (Vec3.unitY * 0.030) (Vec3.unitZ * 0.024) (calm 1.0)
        block pen (v (x + 0.004) (y + 0.232) -1.30) (Vec3.unitX * 0.030) (Vec3.unitY * 0.008) (Vec3.unitZ * 0.070) (MeshColor.plasma 1.15 0.42 0.10 0.10)
        // Federbalg, offene Plasmakammer zwischen zwei Schienen, Mündungsblock.
        turned pen 8 (at 0.0 -1.95) (Array.init 8 (fun i -> float i * 0.032, (if i % 2 = 0 then 0.052 else 0.084))) (fun _ -> burnished) false
        limb pen 10 4 (fun t -> at 0.0 (mix -2.56 -1.72 t)) Vec3.unitY (fun _ -> 0.056, 0.056) (fun _ _ _ -> plasma 1.12) false false
        for s in sides do
            limb pen 6 1 (fun t -> at (s * 0.105) (mix -2.62 -1.66 t)) Vec3.unitY (fun _ -> 0.040, 0.022) (flat gunmetal) true true
        turned pen 12 (at 0.0 -2.90)
            [| 0.0, 0.052; 0.0, 0.072; 0.05, 0.088; 0.14, 0.088; 0.16, 0.112; 0.34, 0.118; 0.38, 0.088; 0.42, 0.050 |]
            (fun i -> if i = 3 || i = 4 then burnished else gunmetal) false
        turned pen 12 (at 0.0 -2.90) [| 0.0, 0.052; 0.030, 0.044 |] (fun _ -> iron) true
        disc pen 12 (at 0.0 -2.87) 0.044 lamp -Vec3.unitZ
        // Zwei gebogene Fänge rahmen die Mündung. Der untere bleibt über der Schusslinie des zweiten Rohrs.
        for s, reach, girth in [ 1.0, 1.0, 0.070; -1.0, 0.86, 0.056 ] do
            let fang dy z = at (s * reach * dy) z
            horn pen [| fang 0.13 -2.44; fang 0.185 -2.70; fang 0.180 -2.92; fang 0.115 -3.10 |] girth 0.55 Vec3.unitY 1.0
        // Zweites Rohr darunter.
        let bore = v lower.X lower.Y
        turned pen 10 (bore lower.Z)
            [| 0.0, 0.036; 0.0, 0.056; 0.06, 0.062; 0.10, 0.048; 0.42, 0.046; 0.44, 0.070; 0.62, 0.074; 0.64, 0.060 |]
            (fun i -> if i >= 4 then burnished else gunmetal) false
        turned pen 10 (bore lower.Z) [| 0.0, 0.036; 0.030, 0.030 |] (fun _ -> iron) true
        disc pen 10 (bore (lower.Z + 0.03)) 0.030 lamp -Vec3.unitZ
        // Halterung zur Schulter.
        rod pen 8 (v x (y + 0.06) -0.80) (v 0.62 -0.14 -0.62) 0.075 iron
        rod pen 8 (v x (y - 0.02) -1.10) (v 0.60 -0.28 -0.92) 0.060 (sinew 0.8)

    // ---------------------------------------------------------------------------------
    //  Sichelflügel mit Energiekanal
    // ---------------------------------------------------------------------------------

    let private leading =
        spline [| v 0.90 -0.04 0.06; v 1.52 0.05 0.40; v 2.14 0.09 0.48; v 2.78 0.01 0.24; v 3.37 -0.27 -0.16; v 3.93 -0.72 -0.58; v 4.36 -1.27 -1.00 |]
    let private trailing =
        spline [| v 0.90 0.02 2.02; v 1.52 0.07 2.02; v 2.14 0.09 1.86; v 2.78 0.02 1.52; v 3.37 -0.25 0.96; v 3.93 -0.70 0.20; v 4.37 -1.28 -0.97 |]
    let private wingThick = curve [| 0.0, 0.175; 0.28, 0.135; 0.55, 0.092; 0.80, 0.055; 1.0, 0.010 |]

    /// Punkt und Normale der Flügelhaut; `face` 1 = oben, -1 = unten.
    let private wing face (s: float) (c: float) =
        let chord = trailing s - leading s
        let span = leading (min 1.0 (s + 0.01)) + trailing (min 1.0 (s + 0.01)) - leading (max 0.0 (s - 0.01)) - trailing (max 0.0 (s - 0.01))
        let raw = Vec3.normalize (Vec3.cross chord span)
        let up = if raw.Y < 0.0 then -raw else raw
        let belly = Math.Pow(max 0.0 (sin (Math.PI * Math.Pow(clamp01 c, 0.80))), 0.72)
        let p = leading s + chord * c + up * (face * belly * wingThick s * (if face > 0.0 then 1.0 else 0.72))
        p, up * face

    let private channel (s: float) = curve [| 0.0, 0.36; 0.25, 0.46; 0.45, 0.50; 0.65, 0.47; 0.85, 0.52; 1.0, 0.55 |] s

    let private wingPart pen =
        // Grundkörper aus Gewebe, oben und unten.
        for face in sides do
            let rows, cols = 12, (if face > 0.0 then 4 else 6)
            let grid = Array.init (rows + 1) (fun i -> Array.init (cols + 1) (fun j -> let p, n = wing face (float i / float rows) (float j / float cols) in p - n * 0.012))
            let tones =
                grid |> Array.map (Array.mapi (fun j p ->
                    if face > 0.0 then sinew (if j % 2 = 0 then 0.62 else 0.34) else shell (0.40 + 0.16 * float (j % 2)) p))
            round pen (fun () -> sheet pen grid tones (fun i j _ -> snd (wing face ((float i + 0.5) / float rows) ((float j + 0.5) / float cols))))
        // Vordere und hintere Plattenreihe, dazwischen der Kanal. Hinten stehen Dornen über die Kante.
        let plate s0 s1 c0 c1 (barb: float) lift nu =
            let at u w =
                let s = mix s0 s1 u
                let k = (w + 1.0) * 0.5
                let gap = 0.085 * (1.0 - 0.55 * s)
                let lo, hi = (if c0 < 0.0 then 0.0 else channel s + gap), (if c1 < 0.0 then channel s - gap else 1.0)
                let p, n = wing 1.0 s (mix lo hi k)
                // Der Dorn sitzt am äußeren Ende der Platte, davor schwingt die Kante ein.
                let thorn = barb * Math.Pow(k, 5.0) * Math.Pow(u, 5.0)
                let bay = barb * 0.36 * k * k * bump 0.45 0.32 u
                p + (trailing s - leading s) * ((thorn - bay) / 1.6) + v (0.62 * thorn) (-0.10 * thorn) 0.0, n
            scute pen nu 5 at (fun u w -> 0.014 + lift * u + 0.014 * (1.0 - w * w)) 0.055 (fun u w -> (0.46 + 0.64 * smooth 0.0 0.40 u) * (0.94 + 0.10 * w))
        plate 0.06 0.31 -1.0 -1.0 0.0 0.044 5
        plate 0.30 0.52 -1.0 -1.0 0.0 0.038 5
        plate 0.51 0.77 -1.0 -1.0 0.0 0.030 5
        plate 0.04 0.30 0.0 1.0 0.62 0.044 6
        plate 0.29 0.50 0.0 1.0 0.66 0.038 6
        plate 0.49 0.77 0.0 1.0 0.62 0.030 6
        // Klauenspitze aus einem Stück.
        scute pen 6 6
            (fun u w -> wing 1.0 (mix 0.76 0.998 u) (mix 0.0 1.0 ((w + 1.0) * 0.5)))
            (fun u w -> 0.020 * (1.0 - 0.7 * u) + 0.014 * bump 0.0 0.35 w * (1.0 - u)) 0.034 (fun u _ -> 0.92 + 0.25 * u)
        // Energiekanal: innen violett, zur Spitze hin orange Entladung.
        let heat s = smooth 0.20 0.62 s
        let along s0 s1 lift t =
            let s = mix s0 s1 t
            let p, n = wing 1.0 s (channel s)
            p + n * lift
        strand pen 8 -1 4 18 (along 0.0 0.93 0.012) Vec3.unitY
            (fun t -> (let r = mix 0.092 0.020 (Math.Pow(t, 0.9)) in r * 1.12, r))
            (fun t k _ ->
                let h = heat t
                let c = Vec3.lerp (v 0.50 0.22 1.00) (v 1.18 0.40 0.10) h
                let k = if k % 4 = 0 then 0.72 else 1.0
                MeshColor.plasma (c.X * k) (c.Y * k) (c.Z * k) (mix 0.80 0.62 h)) false false
        for s in [ 0.075; 0.135; 0.205 ] do
            limb pen 8 1 (along s (s + 0.022) 0.012) Vec3.unitY (fun _ -> 0.118, 0.106) (flat burnished) true true
            limb pen 8 1 (along (s + 0.022) (s + 0.029) 0.012) Vec3.unitY (fun _ -> 0.110, 0.099) (flat (MeshColor.plasma 1.15 0.42 0.12 0.2)) false false
        // Verästelungen auf den Platten.
        let crack (points: (float * float)[]) =
            for k in 1 .. points.Length - 1 do
                let place (s, c) = let p, n = wing 1.0 s c in p + n * 0.062, n
                let p, n = place points.[k - 1]
                let q, _ = place points.[k]
                let w = Vec3.normalize (Vec3.cross (q - p) n) * mix 0.013 0.005 (float k / float points.Length)
                quad pen (p - w) (p + w) (q + w) (q - w) (MeshColor.plasma 1.20 0.42 0.12 0.35) n
        crack [| 0.56, 0.52; 0.575, 0.60; 0.60, 0.63; 0.605, 0.74; 0.635, 0.78 |]
        crack [| 0.605, 0.68; 0.625, 0.66; 0.64, 0.70 |]
        crack [| 0.66, 0.44; 0.68, 0.36; 0.665, 0.29; 0.69, 0.22 |]
        crack [| 0.36, 0.55; 0.375, 0.64; 0.36, 0.72; 0.385, 0.79 |]
        // Violette Feldstabilisatoren in der Vorderkante.
        for s0, s1, r in [ 0.315, 0.475, 0.058; 0.625, 0.745, 0.040 ] do
            limb pen 7 4 (fun t -> (let s = mix s0 s1 t in leading s + (leading s - trailing s) * 0.004 + v 0.0 0.012 0.0)) Vec3.unitY
                (fun t -> (let r = r * (0.55 + 0.45 * sin (Math.PI * clamp01 (t * 0.9 + 0.05))) in r, r)) (fun _ _ _ -> calm 0.86) true true

    // ---------------------------------------------------------------------------------
    //  Triebwerke, Leitflossen, Sporentorpedos
    // ---------------------------------------------------------------------------------

    let private engine pen =
        let exit, r = ShipHardpoints.kharDrives.[1]
        let at dz = v exit.X exit.Y (exit.Z + dz)
        // Leuchtender Zulauf aus dem Rumpf, dahinter die Trommel mit aufgesetzten Stegen.
        limb pen 12 3 (spline [| v 0.80 0.14 1.62; v 0.92 0.12 2.02; at -1.62 |]) Vec3.unitY (fun _ -> 0.190, 0.190) (fun _ _ _ -> calm 0.95) false false
        turned pen 14 exit
            [| -1.98, 0.200; -1.96, 0.245; -1.86, 0.245; -1.84, 0.205 |] (fun _ -> burnished) false
        turned pen 20 exit
            [| -1.72, 0.190; -1.70, 0.320; -1.55, 0.435; -0.88, 0.452; -0.82, 0.412; -0.74, 0.412; -0.74, 0.426; -0.65, 0.426
               -0.65, 0.445; -0.57, 0.445; -0.55, 0.400; 0.0, r |]
            (fun i -> if i = 6 then plasma 1.25 elif i <= 1 || i = 4 || i = 5 then iron elif i = 2 then gunmetal elif i >= 9 then iron else burnished) false
        for i in 0 .. 7 do
            let a = tau * (float i + 0.5) / 8.0
            let out = v (cos a) (sin a) 0.0
            let side = v -(sin a) (cos a) 0.0
            let long = i % 2 = 0
            block pen (at (if long then -1.20 else -1.32) + out * 0.455) (side * 0.105) (out * 0.026) (Vec3.unitZ * (if long then 0.27 else 0.13)) (if long then gunmetal else burnished)
            if long then block pen (at -1.20 + out * 0.482) (side * 0.030) (out * 0.007) (Vec3.unitZ * 0.170) iron
        // Zwölf Schubblätter um die Düse.
        for i in 0 .. 11 do
            let a = tau * float i / 12.0
            let edge t w lift =
                let r = mix 0.440 0.372 t + lift
                let a = a + w * 0.215
                v (exit.X + cos a * r) (exit.Y + sin a * r) (exit.Z - mix 0.56 0.012 t)
            let out = v (cos a) (sin a) 0.0
            quad pen (edge 0.0 -1.0 0.022) (edge 0.0 1.0 0.022) (edge 1.0 0.86 0.010) (edge 1.0 -0.86 0.010) (if i % 2 = 0 then gunmetal else burnished) out
            for s in sides do
                quad pen (edge 0.0 s 0.022) (edge 1.0 (s * 0.86) 0.010) (edge 1.0 (s * 0.86) -0.030) (edge 0.0 s -0.030) iron (v -(sin a) (cos a) 0.0 * s)
            quad pen (edge 1.0 -0.86 0.010) (edge 1.0 0.86 0.010) (edge 1.0 0.86 -0.022) (edge 1.0 -0.86 -0.022) iron Vec3.unitZ
        // Glocke: glühende Wand und heller Kern.
        turned pen 20 exit [| 0.0, r; 0.0, r * 0.93 |] (fun _ -> iron) false
        turned pen 20 exit [| 0.0, r * 0.93; -0.10, r * 0.88; -0.26, r * 0.78; -0.40, r * 0.66 |]
            (fun i -> if i = 0 then MeshColor.glow 0.16 0.07 0.34 0.35 elif i = 1 then MeshColor.glow 0.40 0.18 0.80 0.60 else MeshColor.glow 0.66 0.36 1.0 0.85) true
        disc pen 20 (at -0.40) (r * 0.66) lamp Vec3.unitZ
        // Sehnen halten die Trommel am Rumpf.
        for y0, y1, z0, z1 in [ 0.52, 0.42, 1.80, 2.66; -0.06, -0.12, 1.86, 2.70 ] do
            limb pen 6 3 (spline [| v 0.44 y0 z0; v 0.56 (mix y0 y1 0.4 + 0.05) (mix z0 z1 0.5); v 0.70 y1 z1 |]) Vec3.unitY
                (fun t -> (let r = 0.055 + 0.018 * sin (t * 20.0) in r, r)) (fun _ k _ -> sinew (if k % 2 = 0 then 0.95 else 0.5)) true true

    /// Leitflosse mit vergittertem Feldprojektor an der schrägen Stirn und Leuchtleiste unter der Spitze.
    let private winglet pen (front: Vec3) (rear: Vec3) (up: Vec3) height half =
        let along = rear - front
        let aft = Vec3.normalize along
        let side = Vec3.normalize (Vec3.cross up aft)
        let up = Vec3.cross aft side
        let at a y w = front + along * a + up * (y * height) + side * (w * half)
        let stations =
            [| 0.0, -0.02, 0.10, 1.0; 0.235, -0.06, 0.94, 1.0; 0.46, -0.06, 1.0, 0.92; 0.565, 0.40, 1.02, 0.80; 0.96, 0.82, 1.06, 0.46; 1.0, 0.96, 1.05, 0.30 |]
        let ring (a, lo, hi, w) =
            let c = min 0.16 ((hi - lo) * 0.35)
            [| at a lo -w; at a lo w; at a (hi - c) w; at a hi (w * 0.62); at a hi (-w * 0.62); at a (hi - c) -w; at a lo -w |]
        let grid = stations |> Array.map ring
        for i in 0 .. grid.Length - 2 do
            let a, c = grid.[i], grid.[i + 1]
            let middle = (a.[0] + a.[3] + c.[0] + c.[3]) * 0.25
            for k in 0 .. 5 do
                let m = (a.[k] + a.[k + 1] + c.[k] + c.[k + 1]) * 0.25
                let away = m - middle
                let dir = away - aft * (Vec3.dot away aft * 0.4)
                let tone p = if i = 0 && k = 3 then iron elif k = 3 then hem 0.92 p else shell (0.92 - 0.35 * (if k = 0 then 1.0 else 0.0)) p
                tri pen a.[k] a.[k + 1] c.[k + 1] (tone a.[k]) (tone a.[k + 1]) (tone c.[k + 1]) dir
                tri pen a.[k] c.[k + 1] c.[k] (tone a.[k]) (tone c.[k + 1]) (tone c.[k]) dir
        for ring, dir in [ grid.[0], -aft; grid.[grid.Length - 1], aft ] do
            for k in 1 .. 4 do tri pen ring.[0] ring.[k] ring.[k + 1] iron iron iron dir
        // Gitter auf der schrägen Stirn: Rahmen, sechs leuchtende Lamellen.
        let face t w lift =
            let p = Vec3.lerp (at 0.0 0.10 (w * 0.60)) (at 0.235 0.94 (w * 0.60)) t
            let n = Vec3.normalize (Vec3.cross side (at 0.235 0.94 0.0 - at 0.0 0.10 0.0))
            let n = if Vec3.dot n up < 0.0 then -n else n
            p + n * lift, n
        let point t w lift = fst (face t w lift)
        let out = snd (face 0.5 0.0 0.0)
        quad pen (point 0.08 -1.35 0.012) (point 0.08 1.35 0.012) (point 0.97 1.35 0.012) (point 0.97 -1.35 0.012) dark out
        for i in 0 .. 5 do
            let t = 0.14 + float i * 0.137
            quad pen (point t -1.12 0.020) (point t 1.12 0.020) (point (t + 0.085) 1.12 0.020) (point (t + 0.085) -1.12 0.020) (calm 1.35) out
        for s in sides do
            block pen (fst (face 0.525 (1.38 * s) 0.014)) (side * 0.010) (out * 0.016) ((point 0.98 0.0 0.0 - point 0.06 0.0 0.0) * 0.5) burnished
        // Leuchtleiste unter dem schlanken Heck.
        for i in 0 .. 4 do
            let a0 = 0.60 + float i * 0.068
            let y a = mix 0.40 0.82 ((a - 0.565) / 0.395) - 0.02
            quad pen (at a0 (y a0) -0.40) (at a0 (y a0) 0.40) (at (a0 + 0.05) (y (a0 + 0.05)) 0.36) (at (a0 + 0.05) (y (a0 + 0.05)) -0.36) (calm 1.2) -up
        at

    let private stern pen =
        engine pen
        let top, low = Vec3.normalize (v 0.42 1.0 0.0), Vec3.normalize (v 0.75 -1.0 0.0)
        let fin = winglet pen (v 1.12 0.70 2.06) (v 1.40 0.98 3.98) top 0.36 0.115
        // Registerplatte des Verbunds, auf die fremde Flosse geschraubt.
        let place a y w = let p: Vec3 = fin a y w in Vec3(p.X * pen.Side, p.Y, p.Z)
        let inside = place 0.36 0.36 0.0
        pen.B.PolygonOutward([| place 0.242 0.14 1.09; place 0.462 0.14 1.04; place 0.462 0.62 1.04; place 0.242 0.62 1.09 |], inside, gunmetal)
        PlayerKit.sinMark pen.B (place 0.252 0.22 1.10) (place 0.452 0.22 1.05) (place 0.452 0.54 1.05) (place 0.252 0.54 1.10) inside 0.004
        winglet pen (v 1.24 -0.36 2.16) (v 1.70 -0.66 3.92) low 0.27 0.095 |> ignore
        for a, c, r in [ v 1.18 0.72 2.50, v 1.04 0.46 2.62, 0.060; v 1.21 0.74 2.86, v 1.05 0.48 2.92, 0.050
                         v 1.32 -0.38 2.58, v 1.10 -0.22 2.66, 0.055; v 1.38 -0.41 2.88, v 1.12 -0.24 2.94, 0.045 ] do
            rod pen 8 a c r gunmetal

    let private spores pen =
        for x in [ 1.90; 2.19 ] do
            let p z = v x -0.31 z
            turned pen 12 (p -0.10)
                [| -0.42, 0.010; -0.35, 0.056; -0.22, 0.090; -0.03, 0.108; -0.03, 0.128; 0.05, 0.128; 0.05, 0.116; 0.62, 0.122
                   0.66, 0.136; 0.74, 0.136; 1.02, 0.080 |]
                (fun i -> if i <= 2 then calm (1.30 - 0.14 * float i) elif i = 4 || i = 8 then burnished else gunmetal) false
            for z in [ 0.18; 0.26 ] do
                block pen (v x -0.188 z) (Vec3.unitX * 0.030) (Vec3.unitY * 0.006) (Vec3.unitZ * 0.026) (MeshColor.plasma 1.10 0.34 0.12 0.10)
        block pen (v 2.045 -0.195 0.42) (Vec3.unitX * 0.175) (Vec3.unitY * 0.055) (Vec3.unitZ * 0.300) iron
        block pen (v 2.045 -0.085 0.55) (Vec3.unitX * 0.085) (Vec3.unitY * 0.085) (Vec3.unitZ * 0.250) gunmetal

    /// Vier glühende Schlitze im unteren Flankengewebe hinter dem Arm.
    let private lowerGill pen =
        let at u w =
            let p, n = skin (mix 0.10 0.80 u) (rad (mix 112.0 134.0 ((w + 1.0) * 0.5)))
            p + n * 0.030, n
        scute pen 6 4 at (fun _ _ -> 0.02) 0.05 (fun _ _ -> 0.62)
        for i in 0 .. 4 do
            let u = 0.16 + float i * 0.155
            let p w = let p, n = at (u + 0.03 * w) w in p + n * 0.030
            let n = snd (at u 0.0)
            quad pen (p -0.62) (p -0.62 + Vec3.unitZ * 0.052) (p 0.62 + Vec3.unitZ * 0.052) (p 0.62) (MeshColor.plasma 1.20 0.46 0.10 0.20) n

    /// Runde Knochenplatte im Rücken: Sitz des Geschützturms, eben auf Flanschhöhe.
    let private sigil pen =
        let mount = ShipHardpoints.kharTurret
        let y = mount.Y - 0.48
        let n = 24
        let at r dy k = (let a = tau * float (k % n) / float n in v (cos a * r) (y + dy) (mount.Z + sin a * r))
        for k in 0 .. n - 1 do
            let p, q = at 0.475 0.0 k, at 0.475 0.0 (k + 1)
            tri pen (v 0.0 y mount.Z) p q (shell 0.50 p) (shell 0.62 p) (shell 0.62 q) Vec3.unitY
        round pen (fun () ->
            let rings = [| 0.475, 0.0; 0.500, 0.014; 0.560, 0.012; 0.630, -0.035; 0.720, -0.150; 0.800, -0.300 |]
            let grid =
                rings |> Array.mapi (fun i (r, dy) ->
                    Array.init (n + 1) (fun k -> at (r + (if i >= 3 then 0.022 * cos (tau * float (k % n) / 6.0) else 0.0)) dy k))
            let tones = grid |> Array.mapi (fun i ring -> ring |> Array.map (fun p -> if i = 1 || i = 2 then hem 0.86 p else shell (0.86 - 0.08 * float i) p))
            sheet pen grid tones (fun i _ m -> (if i = 0 then Vec3.zero else v m.X 0.0 (m.Z - mount.Z)) + Vec3.unitY * 0.6))
        // Eingelegter Leuchtring und sechs Zeichenstriche.
        for k in 0 .. n - 1 do
            if k % 4 <> 3 then
                quad pen (at 0.335 0.006 k) (at 0.335 0.006 (k + 1)) (at 0.362 0.006 (k + 1)) (at 0.362 0.006 k) (calm 0.62) Vec3.unitY
        for i in 0 .. 5 do
            let a = tau * (float i + 0.875) / 6.0
            let dir, side = v (cos a) 0.0 (sin a), v -(sin a) 0.0 (cos a)
            let p r w = v 0.0 (y + 0.006) mount.Z + dir * r + side * w
            quad pen (p 0.14 -0.010) (p 0.14 0.010) (p 0.30 0.016) (p 0.30 -0.016) (calm 0.55) Vec3.unitY

    /// Angeschraubte Kennzeichen der Menschen: Positionslichter, Registerplatte, Bremsdüsen.
    let private fittings (b: MeshBuilder) (parts: RoundParts) =
        for lamp, color in [ hull.PortLight, MeshColor.glow 1.0 0.10 0.04 0.95; hull.StarboardLight, MeshColor.glow 0.08 0.95 0.40 0.90 ] do
            b.Box(lamp - v 0.0 0.026 0.0, v 0.050 0.022 0.080, iron)
            b.Box(lamp, v 0.030 0.018 0.055, color)
        b.Box(hull.Beacon - v 0.0 0.030 0.0, v 0.045 0.030 0.045, iron)
        b.Box(hull.Beacon + v 0.0 0.014 0.0, v 0.026 0.018 0.026, MeshColor.glow 0.86 0.90 0.95 0.90)
        for nozzle in hull.Retros do PlayerKit.retro b parts PlayerKit.classI nozzle gunmetal
        for m in hull.TorpedoMounts do b.Box(m.Position + v 0.0 0.088 0.0, v 0.060 0.070 0.240, iron)

    let private build () =
        let b, parts = MeshBuilder(), RoundParts()
        let middle = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        core middle
        skull middle
        eye middle
        // Rückenschuppen vom Nacken bis vor den Drehkranz, dahinter der Schwanz.
        for z0, z1, spread, lift, spike in
            [ -1.22, -0.76, 74.0, 0.125, 0.17; -0.84, -0.32, 78.0, 0.150, 0.21; -0.40, 0.12, 80.0, 0.155, 0.21; 0.04, 0.58, 78.0, 0.085, 0.08 ] do
            scales middle z0 z1 spread lift spike
        sigil middle
        for i in 0 .. 5 do
            let z = 1.72 + 0.345 * float i
            tail middle z (z + 0.39) (74.0 - 1.5 * float i) (0.120 - 0.011 * float i) (0.14 - 0.010 * float i)
        for z0, z1 in [ -1.10, -0.30; -0.42, 0.42; 0.28, 1.14; 1.00, 1.86; 1.72, 2.62 ] do belly middle z0 z1
        for side in sides do
            let pen = { middle with Side = side }
            head pen
            for z0, z1, a0, a1 in [ -1.06, -0.50, 70.0, 108.0; -0.62, -0.02, 74.0, 104.0; 1.46, 2.02, 66.0, 112.0; 1.90, 2.52, 66.0, 116.0 ] do
                lateral pen z0 z1 a0 a1 0.05
            for t0, t1 in [ 0.0, 0.175; 0.165, 0.335; 0.325, 0.50; 0.49, 0.665; 0.655, 0.835; 0.825, 0.985 ] do bandPlate pen t0 t1 0.030
            write pen (fun x y -> let p, n = band (0.578 + 0.050 * x) (0.10 - 0.62 * y) in p + n * 0.052, n) 0.0095 seal
            write pen (fun x y -> let p, n = band (0.745 + 0.050 * x) (0.10 - 0.60 * y) in p + n * 0.052, n) 0.0090 rune
            gill pen
            lowerGill pen
            arm pen
            claw pen
            launcherGuns pen
            wingPart pen
            stern pen
            spores pen
            horn pen [| v 0.62 0.56 -0.50; v 0.78 0.84 0.00; v 0.86 1.02 0.52; v 0.80 1.14 1.12 |] 0.118 0.80 Vec3.unitY 1.0
            horn pen [| v 0.72 0.56 1.52; v 0.86 0.92 1.74; v 0.94 1.22 2.00; v 0.98 1.42 2.32 |] 0.165 0.52 Vec3.unitZ 1.0
            horn pen [| v 1.02 0.24 1.62; v 1.18 0.44 1.80; v 1.28 0.62 2.06; v 1.32 0.76 2.40 |] 0.115 0.70 Vec3.unitZ 1.0
        fittings b parts
        let torpedo = hull.TorpedoMounts |> Array.map (PlayerKit.torpedoPlate b PlayerKit.classI)
        let flares = hull.FlareMounts |> Array.map (fun m -> PlayerKit.flareCassette b PlayerKit.classI m 0.10)
        b, parts, { Torpedo = torpedo; Flare = flares }

    /// Rumpf und Vertexbereiche seiner Montageplatten.
    let mounted () : MeshData * LauncherPlates =
        let b, parts, plates = build ()
        PlayerNormals.finish parts (b.Build()), plates

    let model () : MeshData = fst (mounted ())
