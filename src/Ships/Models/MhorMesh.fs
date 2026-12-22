namespace SpaceEngine

// =====================================================================================
//  MhorMesh.fs  -  "Mhor-Ghalath", Fregatte der Schen
//
//  Ein Muttertier: breiter Rückenschild, vorn ein Schlund aus vier Kiefern, zwei
//  Mantaschwingen, unter dem Bauch die Brutbeutel, dahinter ein geringelter Leib zwischen
//  zwei Triebwerkssäcken. Die Augen auf den Stielen sind ein eigenes Modell (`eye`), weil
//  sie sich drehen, und die Jungen ebenso (`drone`), weil sie das Schiff verlassen.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X. Maße in Metern, Länge 28 m.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module MhorMesh =
    open XenoKit

    // ---------------------------------------------------------------------------------
    //  Anbaupunkte
    // ---------------------------------------------------------------------------------

    let private pair x y z = [| v -x y z; v x y z |]

    let private launcher (x: float) = PlayerKit.mount (v x -1.34 -1.60) (v 0.0 0.0 -1.0) (v 0.0 -1.0 0.0) (PlayerKit.torpedoSpace PlayerKit.classI)
    let private flare (x: float) =
        PlayerKit.mount (v x -1.075 9.60) (v (0.40 * float (sign x)) -0.40 0.82) (v (float (sign x)) -1.0 0.0) (PlayerKit.flareSpace PlayerKit.classI)

    let hull : PlayerHull =
        { Engines = ShipHardpoints.mhorDrives
          PortLight = v -8.46 -1.52 4.30
          StarboardLight = v 8.46 -1.52 4.30
          Beacon = v 0.0 3.42 -2.40
          Retros = pair 2.95 0.30 -9.20
          Shield = pair 1.90 2.473 -4.00
          Armour = pair 1.80 2.128 3.10
          Relay = v 0.0 2.053 6.40
          TorpedoMounts = [| launcher -5.45; launcher 5.45 |]
          FlareMounts = [| flare -4.50; flare 4.50 |] }

    // ---------------------------------------------------------------------------------
    //  Farben: tiefes Pflaumenbraun und Bronze, Glut aus Bernstein, Augen violett
    // ---------------------------------------------------------------------------------

    let private plum = v 0.066 0.020 0.066
    let private umber = v 0.098 0.034 0.024
    let private bronze = v 0.170 0.090 0.030

    let private grown (p: Vec3) =
        let n = noise (p * 0.62 + v 3.0 7.0 1.0)
        let m = noise (p * 1.10 + v 8.0 2.0 5.0)
        Vec3.lerp (Vec3.lerp plum umber (0.85 * smooth 0.34 0.70 n)) bronze (0.60 * smooth 0.56 0.84 m)

    let private ember k unrest = MeshColor.plasma (1.25 * k) (0.50 * k) (0.10 * k) unrest
    let private violet k = MeshColor.plasma (0.50 * k) (0.20 * k) (1.10 * k) 0.30
    let private lamp = MeshColor.glow 1.0 0.86 0.62 1.0
    let private coat = XenoKit.coat grown (v 0.540 0.270 0.160) (ember 1.05 0.20)
    let private shell = coat.Shell
    let private hem = coat.Hem

    // ---------------------------------------------------------------------------------
    //  Leib
    // ---------------------------------------------------------------------------------

    let private topLine =
        curve [| -10.6, 1.00; -8.5, 1.95; -5.5, 2.55; -2.0, 2.72; 1.0, 2.62; 3.5, 2.34; 5.2, 1.60
                 6.8, 1.98; 9.0, 1.70; 11.0, 1.05; 12.4, 0.58; 13.3, 0.34 |]
    let private bottomLine =
        curve [| -10.6, -1.30; -8.5, -1.80; -5.5, -2.05; -2.0, -2.15; 1.0, -2.05; 3.5, -1.65; 5.2, -0.95
                 6.8, -1.32; 9.0, -1.18; 11.0, -0.72; 12.4, -0.30; 13.3, -0.05 |]
    let private halfWidth =
        curve [| -10.6, 1.55; -8.5, 2.85; -5.5, 4.10; -2.0, 4.55; 1.0, 4.30; 3.5, 3.25; 5.2, 1.60
                 6.8, 2.35; 9.0, 1.95; 11.0, 1.05; 12.4, 0.42; 13.3, 0.14 |]

    /// Punkt und Querschnittsnormale der Haut; Winkel 0 = Rücken, 90° = Flanke, 180° = Bauch.
    let private skin (z: float) (angle: float) =
        let top, bottom, half = topLine z, bottomLine z, halfWidth z
        let mid = mix bottom top 0.42
        let s, c = sin angle, cos angle
        let high = if c >= 0.0 then top - mid else mid - bottom
        v (half * s) (mid + high * c) z, Vec3.normalize (v (s / max 0.1 half) (c / max 0.1 high) 0.0)

    /// Gewebe unter dem Panzer. In den Fugen glimmt es, am Hinterleib am stärksten.
    let private core pen =
        let n, steps = 18, 32
        let z i = mix -10.4 12.9 (float i / float steps)
        let grid =
            Array.init (steps + 1) (fun i ->
                Array.init (n + 1) (fun k ->
                    let p, out = skin (z i) (tau * float (k % n) / float n)
                    p - out * (if i % 2 = 0 then 0.07 else 0.17)))
        let tones =
            grid |> Array.mapi (fun i ring ->
                ring |> Array.mapi (fun k _ ->
                    if i % 2 = 1 && z i > 5.6 && z i < 11.5 then ember 0.70 0.45
                    elif i % 2 = 1 && z i > -9.0 && z i < 5.0 then ember 0.40 0.40
                    else sinew ((if i % 2 = 0 then 0.80 else 0.34) * (if k % 2 = 0 then 1.0 else 0.72))))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m ->
                let z = (z i + z (i + 1)) * 0.5
                m - v 0.0 (mix (bottomLine z) (topLine z) 0.42) z))

    /// Schuppe zwischen zwei Winkeln (Grad), hinten mit freier Spitze in der Mitte.
    let private plate pen z0 z1 a0 a1 lift spike nu nw =
        let at u w =
            let rear = z1 + spike * (Math.Pow(1.0 - abs w, 1.3) - 0.45 * abs w)
            skin (mix z0 rear u) (rad (mix a0 a1 ((w + 1.0) * 0.5)))
        let height u w = 0.030 + lift * Math.Pow(u, 1.3) + 0.075 * bump 0.0 0.26 w * (0.3 + 0.7 * u) - 0.028 * w * w
        scute pen nu nw at height (0.14 + lift * 0.4) (fun u w -> (0.28 + 0.92 * smooth 0.04 0.44 u) * (1.0 - 0.12 * abs w))

    /// Ring des Hinterleibs: oben eine breite Platte, unten eine flache.
    let private ring pen z0 z1 lift spike =
        plate pen z0 z1 -112.0 112.0 lift spike 4 10
        plate pen z0 (z1 - 0.05) 118.0 242.0 (lift * 0.5) (spike * 0.3) 3 5

    // ---------------------------------------------------------------------------------
    //  Schlund: vier Kiefer um eine glühende Kehle
    // ---------------------------------------------------------------------------------

    let private upperJaw = spline [| v 2.05 0.40 -9.60; v 2.55 0.42 -11.20; v 2.10 0.18 -12.75; v 1.20 -0.08 -13.80; v 0.55 -0.30 -14.15 |]
    let private lowerJaw = spline [| v 2.15 -1.40 -9.60; v 2.50 -1.68 -11.20; v 2.05 -1.62 -12.75; v 1.20 -1.28 -13.80; v 0.60 -0.90 -14.12 |]

    let private jaws pen =
        for path, inward, fat in [ upperJaw, -1.0, 0.56; lowerJaw, 1.0, 0.50 ] do
            limb pen 8 13 path Vec3.unitY (fun t -> (let r = fat * (0.07 + 0.93 * Math.Pow(1.0 - t, 0.60)) in r, r * 1.10))
                (fun t k p -> if t > 0.86 then hem 1.05 p elif k = 1 || k = 2 then hem 0.82 p else shell (0.72 + 0.30 * t) p) true true
            // Reißzähne zeigen zur Kehle.
            for i in 0 .. 4 do
                let t = 0.30 + 0.135 * float i
                let p = path t
                let toward = Vec3.normalize (v 0.0 -0.55 p.Z - p + v 0.0 (0.25 * inward) 0.0)
                let from = p + toward * (fat * (1.0 - t) * 0.6)
                horn pen [| from; from + toward * 0.34 + v 0.0 0.0 0.05; from + toward * 0.62 + v 0.0 0.0 0.18 |] 0.11 0.75 Vec3.unitZ 1.0
            // Glutader auf dem Kieferrücken.
            strand pen 6 -1 3 12 (fun t -> path (mix 0.05 0.72 t) + v 0.10 (-inward * fat * 0.62) 0.0) Vec3.unitY
                (fun t -> (let r = 0.075 * (1.0 - 0.6 * t) in r, r)) (fun _ _ _ -> ember 1.15 0.60) false false

    /// Die Kehle: ein Trichter aus Ringen, ganz hinten das Feuer des Schlunds.
    let private throat pen =
        let centre = v 0.0 -0.55 -11.35
        turned pen 20 centre [| -0.95, 1.45; -0.55, 1.62; 0.15, 1.55; 0.75, 1.20 |]
            (fun i -> if i = 0 then sinew 1.15 elif i = 1 then sinew 0.70 else dark) false
        turned pen 20 centre [| -0.95, 1.45; -0.62, 1.16; -0.30, 0.92; 0.05, 0.66; 0.35, 0.40 |]
            (fun i -> [| sinew 0.8; ember 0.55 0.5; sinew 0.5; ember 1.25 0.7 |].[i]) true
        disc pen 20 (centre + v 0.0 0.0 0.35) 0.42 lamp (-Vec3.unitZ)
        // Lanzendorn im Zentrum des Feuers: hier setzt der Strahl an.
        for i in 0 .. 5 do
            let a = tau * float i / 6.0
            let out = v (cos a) (sin a) 0.0
            horn pen [| centre + out * 1.30 + v 0.0 0.0 -0.70; centre + out * 1.12 + v 0.0 0.0 -1.30; centre + out * 0.70 + v 0.0 0.0 -1.72 |] 0.14 0.8 out 1.0

    /// Stirnschild über der Kehle mit dem Zeichen der Schen.
    let private brow pen =
        let face u w =
            let z = mix -9.30 -12.90 u
            let half = mix 2.35 0.30 (Math.Pow(u, 1.2))
            let y = curve [| 0.0, 1.72; 0.35, 1.58; 0.68, 1.08; 1.0, 0.36 |] u
            v (w * half) (y - 0.62 * w * w) z, Vec3.normalize (v (0.45 * w) 1.0 (-0.45 * u))
        scute pen 7 8 face (fun u w -> 0.07 + 0.11 * bump 0.0 0.20 w * (1.0 - 0.5 * u)) 0.24 (fun u _ -> 0.96 + 0.20 * u)
        write pen (fun x y -> let p, n = face (0.36 - 0.26 * y) (0.46 * x) in p + n * 0.17, n) 0.040 seal

    // ---------------------------------------------------------------------------------
    //  Die beiden festen Sinnesaugen am Kopf
    // ---------------------------------------------------------------------------------

    let private eyeCentre = v 2.35 0.78 -10.20
    let private eyeAxes = v 0.60 0.56 0.86
    let private eyeAim = Vec3.normalize (v 0.80 0.34 -0.58)
    let private eyeSide = Vec3.normalize (Vec3.cross eyeAim Vec3.unitY)
    let private eyeUp = Vec3.cross eyeSide eyeAim

    let private onEye (rho: float) (azimuth: float) (lift: float) =
        let d = eyeAim * cos rho + (eyeSide * cos azimuth + eyeUp * sin azimuth) * sin rho
        eyeCentre + v (d.X * (eyeAxes.X + lift)) (d.Y * (eyeAxes.Y + lift)) (d.Z * (eyeAxes.Z + lift)),
        Vec3.normalize (v (d.X / eyeAxes.X) (d.Y / eyeAxes.Y) (d.Z / eyeAxes.Z))

    let private senses pen =
        let pitch = 0.46
        let place (x: float) (y: float) lift = onEye (sqrt (x * x + y * y)) (atan2 y x) lift
        for j in -3 .. 3 do
            for i in -4 .. 4 do
                let x, y = pitch * (float i + 0.5 * float (abs j % 2)), pitch * 0.866 * float j
                let rho = sqrt (x * x + y * y)
                if rho < 1.35 then
                    let own = 0.75 + 0.50 * hash (float i) (float j) 5.0
                    let tone x y k =
                        // Dunkler Sehfleck, darum ein violetter Brand, der zum Lid hin erlischt.
                        let rho = sqrt (x * x + y * y)
                        let fire = smooth 0.14 0.50 rho * (1.0 - smooth 0.60 1.30 rho) * own
                        let c = Vec3.lerp (v 0.026 0.010 0.050) (Vec3.lerp (v 0.50 0.06 1.05) (v 1.25 0.50 1.10) (fire * fire)) fire * k
                        MeshColor.glass (min 1.4 c.X) (min 1.4 c.Y) (min 1.4 c.Z) (0.16 + 0.70 * fire)
                    let plan k (scale: float) =
                        let a = rad (30.0 + 60.0 * float k)
                        let r = pitch * 0.5774 * scale
                        x + cos a * r, y + sin a * r
                    let corner k scale lift = let x, y = plan k scale in fst (place x y lift)
                    let shine k light = let x, y = plan k 0.90 in tone x y light
                    let top, out = place x y 0.045
                    round pen (fun () ->
                        for k in 0 .. 5 do
                            tri pen top (corner k 0.90 0.020) (corner (k + 1) 0.90 0.020) (tone x y 1.20) (shine k 0.92) (shine (k + 1) 0.92) out)
        // Lid über dem Auge.
        let lid u w =
            onEye (rad (mix (58.0 - 26.0 * Math.Pow(1.0 - abs w, 1.4)) 140.0 u)) (rad (mix 20.0 160.0 ((w + 1.0) * 0.5))) 0.0
        scute pen 4 6 lid (fun u w -> 0.06 + 0.09 * smooth 0.0 0.7 u + 0.03 * bump 0.0 0.35 w) 0.12 (fun u _ -> 0.84 + 0.26 * u)

    // ---------------------------------------------------------------------------------
    //  Mantaschwingen und Rückenflossen
    // ---------------------------------------------------------------------------------

    /// Vorderkante, Richtung der Flügeltiefe, größte Tiefe, Zellenreihen.
    type private Vane = { Lead: float -> Vec3; Aft: Vec3; Chord: float; Rows: int; Spar: float }

    let private wing =
        { Lead = spline [| v 3.70 0.30 -6.40; v 5.80 0.15 -5.40; v 7.45 -0.30 -3.10; v 8.30 -0.95 0.30; v 8.38 -1.52 4.30 |]
          Aft = Vec3.normalize (v -0.40 0.0 1.0); Chord = 4.60; Rows = 9; Spar = 0.30 }
    let private dorsal =
        { Lead = spline [| v 1.15 1.55 6.20; v 1.95 2.30 7.50; v 2.75 2.95 9.10; v 3.35 3.40 10.90 |]
          Aft = Vec3.normalize (v -0.10 -0.08 1.0); Chord = 1.90; Rows = 5; Spar = 0.15 }

    /// Breit an der Wurzel, am breitesten vor der Mitte, außen spitz.
    let private depth = curve [| 0.0, 0.62; 0.20, 0.86; 0.42, 1.0; 0.68, 0.80; 0.88, 0.46; 1.0, 0.05 |]

    let private onVane (w: Vane) (s: float) (c: float) =
        let span = w.Lead (min 1.0 (s + 0.02)) - w.Lead (max 0.0 (s - 0.02))
        let raw = Vec3.normalize (Vec3.cross w.Aft span)
        let up = if raw.Y < 0.0 then -raw else raw
        let c = clamp01 c
        w.Lead s + w.Aft * (w.Chord * depth s * c) + up * (w.Spar * (0.55 * sin (Math.PI * c) - 0.30 * c)), up

    let private vane pen (w: Vane) =
        let rows, cols = w.Rows, 3
        let col i j = clamp01 ((float j + (if i % 2 = 0 then 0.0 else 0.36) * (if j = 0 || j = cols then 0.0 else 1.0)) / float cols)
        for i in 0 .. rows - 1 do
            let s0, s1 = mix 0.02 0.985 (float i / float rows), mix 0.02 0.985 (float (i + 1) / float rows)
            for j in 0 .. cols - 1 do
                let c0, c1 = col i j, col i (j + 1)
                let corners inset =
                    let s0, s1 = mix s0 s1 inset, mix s1 s0 inset
                    let c0, c1 = mix c0 c1 inset, mix c1 c0 inset
                    [| s0, c0; s1, c0; s1, c1; s0, c1 |]
                // Die vordere Zellenreihe ist gepanzert, dahinter liegt durchscheinende Haut.
                let k = 0.60 + 0.75 * hash (float i) (float j) (w.Chord * 9.0)
                let membrane (s, c) =
                    // An der Zellkante zur Ader hin glüht die Haut, außen läuft sie ins Violette aus.
                    let near = Math.Pow(1.0 - (c - c0) / max 1e-6 (c1 - c0), 1.5)
                    let hue = Vec3.lerp (v 0.560 0.130 0.040) (v 0.210 0.050 0.260) (smooth 0.35 1.0 (0.6 * s + 0.6 * c))
                    let c = hue * (k * (0.14 + 0.62 * near))
                    MeshColor.glass c.X c.Y c.Z (0.10 + 0.30 * near)
                for face in sides do
                    let at lift (s, c) = let p, n = onVane w s c in p + n * (face * lift)
                    let out = snd (onVane w ((s0 + s1) * 0.5) ((c0 + c1) * 0.5)) * face
                    let cell place =
                        if j = 0 then shell (0.80 + 0.30 * hash (float i) 1.0 2.0) (at 0.0 (s0, c0)) else membrane place
                    let lift = if j = 0 then w.Spar * 0.34 else w.Spar * 0.10
                    let rim, pane = corners 0.0 |> Array.map (at lift), corners 0.07 |> Array.map (at (lift * 0.7))
                    let tones = corners 0.07 |> Array.map cell
                    tri pen pane.[0] pane.[1] pane.[2] tones.[0] tones.[1] tones.[2] out
                    tri pen pane.[0] pane.[2] pane.[3] tones.[0] tones.[2] tones.[3] out
                    for e in 0 .. 3 do
                        let f = (e + 1) % 4
                        quad pen rim.[e] rim.[f] pane.[f] pane.[e] iron out
        // Holm der Vorderkante.
        limb pen 8 16 (fun t -> w.Lead (mix 0.0 0.995 t)) Vec3.unitY
            (fun t -> (let r = mix w.Spar (w.Spar * 0.18) (Math.Pow(t, 0.8)) in r * 1.20, r))
            (fun t k p -> if k = 1 || k = 2 then hem 0.95 p else shell 0.82 p) true true
        // Zwei Glutadern auf der Oberseite.
        for s0, s1, c0, c1, r0 in [ 0.04, 0.92, 0.30, 0.55, 0.11; 0.12, 0.70, 0.36, 0.92, 0.08 ] do
            strand pen 6 -1 3 12 (fun t -> let p, n = onVane w (mix s0 s1 t) (mix c0 c1 (t * t)) in p + n * (w.Spar * 0.18)) Vec3.unitY
                (fun t -> (let r = mix r0 (r0 * 0.30) t in r, r)) (fun t _ _ -> ember (mix 1.15 0.70 t) 0.60) false false

    /// Muskelwulst zwischen Leib und Schwingenwurzel.
    let private shoulder pen =
        limb pen 10 8 (spline [| v 3.00 -0.10 -7.20; v 4.00 0.20 -5.80; v 4.10 0.10 -3.20; v 3.60 -0.20 -0.60 |]) Vec3.unitY
            (fun t -> (let r = 0.30 + 0.55 * sin (Math.PI * clamp01 (0.08 + 0.84 * t)) in r * 1.25, r * 0.80))
            (fun t k p -> if int (t * 8.0 + 0.5) % 2 = 1 then sinew 0.75 elif k % 3 = 0 then hem 0.9 p else shell 0.85 p) true true

    // ---------------------------------------------------------------------------------
    //  Brutbeutel
    // ---------------------------------------------------------------------------------

    let private pouch pen (socket: Vec3) =
        let c = socket + v 0.0 0.52 0.0
        turned pen 10 c [| -1.20, 0.06; -0.95, 0.46; -0.35, 0.74; 0.40, 0.70; 0.95, 0.42; 1.20, 0.05 |]
            (fun i -> if i = 2 then MeshColor.glass 0.90 0.40 0.08 0.34 elif i = 1 || i = 3 then MeshColor.glass 0.55 0.20 0.06 0.24 else sinew 0.8) false
        // Der Keim glüht durch die Haut.
        turned pen 6 (c + v 0.0 -0.30 0.0) [| -0.62, 0.02; -0.20, 0.30; 0.35, 0.26; 0.66, 0.02 |] (fun i -> ember (if i = 1 then 1.20 else 0.70) 0.65) false
        for dz in [ -0.62; 0.62 ] do
            let at t = let a = rad (mix 70.0 290.0 t) in c + v (sin a * 0.70) (cos a * 0.70) dz
            limb pen 5 8 at Vec3.unitZ (fun _ -> 0.075, 0.075) (fun _ _ p -> hem 0.75 p) true true

    // ---------------------------------------------------------------------------------
    //  Augenstiele, Triebwerke, Kamm und Schwanz
    // ---------------------------------------------------------------------------------

    /// Stiel und Schale unter einem Augenturm. Das Auge selbst ist `eye`.
    let private stalk pen (seat: Vec3) =
        let side = seat.X
        let foot = v (side * 0.66) (seat.Y - 1.45) (seat.Z + 0.60)
        limb pen 8 6 (spline [| foot; v (side * 0.86) (seat.Y - 0.98) (seat.Z + 0.30); v side (seat.Y - 0.62) seat.Z |]) Vec3.unitZ
            (fun t -> (let r = mix 0.46 0.26 t * (if int (t * 6.0 + 0.5) % 2 = 0 then 1.12 else 0.90) in r, r))
            (fun t k p -> if int (t * 6.0 + 0.5) % 2 = 1 then sinew 0.8 elif k % 3 = 0 then hem 0.9 p else shell 0.8 p) true false
        limb pen 10 2 (fun t -> v side (seat.Y - 0.70 + 0.34 * t) seat.Z) Vec3.unitZ
            (fun t -> (let r = 0.28 + 0.36 * Math.Pow(t, 0.6) in r, r)) (fun t _ p -> if t > 0.7 then hem 1.0 p else shell 0.85 p) true true

    /// Triebwerkssack: ein gerippter Leib, hinten die Düse mit sechs Schubblättern.
    let private drive pen (exit: Vec3) (r: float) =
        let k = r / 0.95
        let at dz = v exit.X exit.Y (exit.Z + dz * k)
        turned pen 16 exit
            [| -4.30 * k, 0.20 * k; -3.95 * k, 0.72 * k; -3.20 * k, 1.04 * k; -1.95 * k, 1.14 * k; -1.90 * k, 0.99 * k
               -1.55 * k, 0.99 * k; -1.48 * k, 1.12 * k; -1.10 * k, 1.12 * k; -1.00 * k, 1.01 * k; 0.0, r |]
            (fun i -> if i = 4 then ember 1.05 0.45 elif i <= 1 || i = 7 then iron elif i = 2 || i = 8 then gunmetal else burnished) false
        for i in 0 .. 5 do
            let a = tau * (float i + 0.5) / 6.0
            let out, side = v (cos a) (sin a) 0.0, v -(sin a) (cos a) 0.0
            block pen (at -0.45 + out * (1.00 * k)) (side * (0.24 * k)) (out * (0.055 * k)) (Vec3.unitZ * (0.43 * k)) (if i % 2 = 0 then gunmetal else burnished)
        turned pen 16 exit [| 0.0, r; 0.0, r * 0.91 |] (fun _ -> iron) false
        bell pen 16 exit [| 0.0, r * 0.91; -0.30 * k, r * 0.86; -0.70 * k, r * 0.74; -1.05 * k, r * 0.60 |]
            (v 0.90 0.30 0.04) (v 1.20 0.62 0.20)

    let private engines pen =
        let big, r = ShipHardpoints.mhorDrives.[1]
        drive pen big r
        let small, s = ShipHardpoints.mhorDrives.[3]
        drive pen small s
        // Muskelstränge vom Leib in die Säcke.
        limb pen 10 6 (spline [| v 1.90 0.10 4.20; v 2.80 0.05 5.60; v big.X big.Y (big.Z - 3.90) |]) Vec3.unitY
            (fun t -> (let r = mix 0.80 0.55 t in r, r))
            (fun t k _ -> sinew ((if k % 2 = 0 then 0.95 else 0.45) * (if int (t * 6.0 + 0.5) % 2 = 0 then 1.0 else 0.6))) true false
        // Dorn auf jedem Sack.
        horn pen [| v 4.10 0.78 8.20; v 4.50 1.35 9.20; v 4.75 1.70 10.60; v 4.80 1.85 12.10 |] 0.30 0.55 Vec3.unitZ 1.0

    let private crest pen =
        // Die Dornen wachsen steil aus dem Panzer und krümmen sich erst danach nach achtern.
        horn pen [| v 1.10 1.70 -8.10; v 1.62 2.62 -7.70; v 2.02 3.22 -6.90; v 2.20 3.52 -5.60 |] 0.46 0.85 Vec3.unitZ 1.0
        horn pen [| v 2.80 0.80 -8.20; v 4.05 1.30 -7.95; v 5.10 1.80 -7.10; v 5.75 2.25 -5.70 |] 0.44 0.80 Vec3.unitZ 1.0
        horn pen [| v 3.70 0.40 -2.60; v 4.95 0.95 -2.30; v 5.95 1.62 -1.35; v 6.50 2.30 0.10 |] 0.42 0.80 Vec3.unitZ 0.95
        horn pen [| v 2.90 0.70 1.50; v 4.05 1.30 1.80; v 4.95 2.05 2.75; v 5.40 2.80 4.20 |] 0.38 0.80 Vec3.unitZ 0.95

    /// Nesselwimpern der Raketenabwehr: ein Büschel kurzer Halme um eine glimmende Warze.
    let private cilia pen (socket: Vec3) =
        let foot = socket + v 0.0 -0.55 0.0
        limb pen 8 3 (fun t -> Vec3.lerp foot socket t) Vec3.unitZ (fun t -> (let r = mix 0.34 0.17 t in r, r))
            (fun t _ p -> if t > 0.7 then ember 0.9 0.6 else shell 0.8 p) false true
        for i in 0 .. 5 do
            let a = tau * float i / 6.0
            let out = v (cos a) 0.0 (sin a)
            horn pen [| foot + out * 0.28 + v 0.0 0.25 0.0; socket + out * 0.46 + v 0.0 -0.05 0.0; socket + out * 0.56 + v 0.0 0.30 0.0 |] 0.055 0.9 out 1.0

    /// Ebene Fassung im Rückenschild für den zugekauften Drehkranz.
    let private seat pen =
        let mount = ShipHardpoints.mhorTurret
        let y = mount.Y - 0.48
        let n = 20
        let at r dy k = (let a = tau * float (k % n) / float n in v (cos a * r) (y + dy) (mount.Z + sin a * r))
        for k in 0 .. n - 1 do
            tri pen (v 0.0 y mount.Z) (at 0.52 0.0 k) (at 0.52 0.0 (k + 1)) (shell 0.50 mount) (shell 0.64 (at 0.52 0.0 k)) (shell 0.64 (at 0.52 0.0 (k + 1))) Vec3.unitY
            quad pen (at 0.52 0.0 k) (at 0.52 0.0 (k + 1)) (at 0.74 0.0 (k + 1)) (at 0.74 0.0 k) (ember 0.60 0.15) Vec3.unitY
            quad pen (at 0.74 0.0 k) (at 0.74 0.0 (k + 1)) (at 1.35 -0.55 (k + 1)) (at 1.35 -0.55 k) (hem 0.85 (at 1.0 0.0 k)) (v (cos (tau * float k / float n)) 1.0 (sin (tau * float k / float n)))

    // ---------------------------------------------------------------------------------
    //  Beschläge der Menschen
    // ---------------------------------------------------------------------------------

    let private fittings (b: MeshBuilder) (parts: RoundParts) =
        for lamp, color in [ hull.PortLight, MeshColor.glow 1.0 0.10 0.04 0.95; hull.StarboardLight, MeshColor.glow 0.08 0.95 0.40 0.90 ] do
            b.Box(lamp - v 0.0 0.05 0.0, v 0.08 0.05 0.12, iron)
            b.Box(lamp, v 0.050 0.032 0.085, color)
        b.Box(hull.Beacon - v 0.0 0.24 0.0, v 0.07 0.24 0.07, iron)
        b.Box(hull.Beacon + v 0.0 0.02 0.0, v 0.05 0.035 0.05, MeshColor.glow 0.86 0.90 0.95 0.90)
        for nozzle in hull.Retros do PlayerKit.retro b parts PlayerKit.classI nozzle gunmetal

    let private build () =
        let b, parts = MeshBuilder(), RoundParts()
        let middle = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        core middle
        // Rückenschild: je Reihe eine Mittelplatte und zwei Flankenplatten.
        for z0, z1, spread, lift, spike in
            [ -10.55, -8.10, 92.0, 0.17, 0.55; -8.55, -5.60, 98.0, 0.20, 0.70; -6.05, -2.90, 100.0, 0.19, 0.60
              -3.35, -0.30, 100.0, 0.13, 0.35; 0.05, 2.45, 98.0, 0.11, 0.30; 2.20, 4.70, 92.0, 0.17, 0.75 ] do
            plate middle z0 z1 (-spread * 0.40) (spread * 0.40) lift spike 5 5
            for s in sides do
                let pen = { middle with Side = s }
                plate pen (z0 + 0.25) (z1 + 0.25) (spread * 0.33) spread (lift * 0.8) (spike * 0.6) 4 4
        // Geringelter Hinterleib.
        for i in 0 .. 3 do
            let z = 5.55 + 1.70 * float i
            ring middle z (z + 1.55) (0.24 - 0.035 * float i) (0.45 - 0.06 * float i)
        // Bauchplatten.
        for z0, z1 in [ -10.2, -7.0; -7.5, -3.8; -4.3, -0.6; -1.1, 2.4; 1.9, 4.8 ] do
            plate middle z0 z1 132.0 228.0 0.10 0.25 3 5
        brow middle
        throat middle
        seat middle
        // Schwanzstachel.
        horn middle [| v 0.0 0.30 12.2; v 0.0 0.46 12.7; v 0.0 0.78 13.05; v 0.0 1.20 13.22 |] 0.28 0.8 Vec3.unitX 1.0
        for side in sides do
            let pen = { middle with Side = side }
            jaws pen
            senses pen
            shoulder pen
            vane pen wing
            vane pen dorsal
            crest pen
            engines pen
            for z0, z1 in [ -7.4, -4.4; -2.6, 0.4; 1.2, 3.8 ] do plate pen z0 z1 104.0 138.0 0.10 0.20 3 4
            write pen (fun x y -> let p, n = skin (8.20 + 0.55 * x) (rad (64.0 - 20.0 * y)) in p + n * 0.34, n) 0.034 rune
        // Sockel, Beutel und Wimpern sind je Seite eigene Teile.
        for socket in ShipHardpoints.mhorEyes do stalk middle socket
        for socket in ShipHardpoints.mhorPouches do pouch middle socket
        for socket in ShipHardpoints.mhorDefense do cilia middle socket
        // Kit-Rohre neben dem Schlund.
        for gun in [ ShipHardpoints.mhorGunLeft; ShipHardpoints.mhorGunRight ] do
            turned middle 10 gun [| 0.0, 0.09; 0.14, 0.13; 0.95, 0.17; 1.90, 0.30 |] (fun i -> if i = 0 then iron elif i = 1 then burnished else gunmetal) false
        fittings b parts
        // Ausleger tragen die Torpedoplatten unter den Schwingen.
        for side in sides do
            let pen = { middle with Side = side }
            for z in [ -1.80; -1.40 ] do rod pen 7 (v 3.90 -1.02 z) (v 5.42 -1.262 z) 0.075 gunmetal
        // Registermarke der Menschen auf dem zweiten Ring, an backbord.
        let mark z angle lift = let p, n = skin z (rad angle) in p + n * lift
        PlayerKit.sinMark b (mark 7.55 -52.0 0.34) (mark 8.45 -52.0 0.34) (mark 8.45 -86.0 0.34) (mark 7.55 -86.0 0.34) (v 0.0 0.2 8.0) 0.02
        let torpedo = hull.TorpedoMounts |> Array.map (PlayerKit.torpedoPlate b PlayerKit.classI)
        let flares = hull.FlareMounts |> Array.map (fun m -> PlayerKit.flareCassette b PlayerKit.classI m 0.08)
        b, parts, { Torpedo = torpedo; Flare = flares }

    /// Rumpf und Vertexbereiche seiner Montageplatten.
    let mounted () : MeshData * LauncherPlates =
        let b, parts, plates = build ()
        PlayerNormals.finish parts (b.Build()) |> XenoLight.bake, plates

    let model () : MeshData = fst (mounted ())

    /// Vertexzahl vor dem Bauen, für Tests und Werkzeuge.
    let vertexCount () = let b, _, _ = build () in b.VertexCount

    // ---------------------------------------------------------------------------------
    //  Augenturm: dreht sich im Kelch und speit aus der Pupille
    // ---------------------------------------------------------------------------------

    /// Plätze der Augentürme, für Kartenbild und Anzeige.
    let eyeSlots = ShipHardpoints.mhorEyes

    /// Halbmesser 0,62 m um den Nullpunkt, Blick nach -Z.
    let eye () : MeshData =
        let b, parts = MeshBuilder(), RoundParts()
        let pen = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        let r = 0.58
        // Augapfel mit der Pupille voraus: Ringe von der Pupille nach hinten.
        let steps, n = 9, 18
        let grid =
            Array.init (steps + 1) (fun i ->
                let a = Math.PI * float i / float steps
                Array.init (n + 1) (fun k ->
                    let t = tau * float (k % n) / float n
                    v (sin a * cos t * r) (sin a * sin t * r) (-(cos a) * r)))
        let tones =
            grid |> Array.mapi (fun i ring ->
                ring |> Array.mapi (fun k _ ->
                    if i <= 1 then MeshColor.glow 0.95 0.70 1.0 0.95
                    elif i = 2 then violet 1.10
                    elif i <= 4 then MeshColor.glass 0.26 0.10 (0.44 + 0.12 * float (k % 2)) 0.35
                    else sinew (if k % 2 = 0 then 0.9 else 0.6)))
        round pen (fun () -> sheet pen grid tones (fun _ _ m -> m))
        // Zwei Lider und die Speiröhre unter der Pupille.
        for turn in [ 1.0; -1.0 ] do
            let lid u w =
                let a = rad (mix 46.0 160.0 u)
                let t = rad (90.0 * turn + 74.0 * w)
                let out = v (sin a * cos t) (sin a * sin t) (-(cos a))
                out * r, out
            scute pen 4 6 lid (fun u w -> 0.05 + 0.06 * u + 0.02 * bump 0.0 0.3 w) 0.08 (fun u _ -> 0.8 + 0.3 * u)
        turned pen 10 (v 0.0 -0.40 0.0) [| -0.75, 0.085; -0.62, 0.13; -0.20, 0.15 |] (fun i -> if i = 0 then iron else gunmetal) false
        disc pen 10 (v 0.0 -0.40 -0.73) 0.07 (ember 1.2 0.5) (-Vec3.unitZ)
        PlayerNormals.finish parts (b.Build())

    // ---------------------------------------------------------------------------------
    //  Ein Junges der Brut
    // ---------------------------------------------------------------------------------

    /// Gut zwei Meter lang, Kopf nach -Z: Zangen, vier Flossen, glühender Hinterleib.
    let drone () : MeshData =
        let b, parts = MeshBuilder(), RoundParts()
        let pen = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        limb pen 8 12 (spline [| v 0.0 0.0 -0.85; v 0.0 0.10 -0.40; v 0.0 0.02 0.15; v 0.0 -0.02 0.75; v 0.0 0.14 1.25 |]) Vec3.unitY
            (fun t ->
                let r = curve [| 0.0, 0.16; 0.20, 0.34; 0.42, 0.22; 0.62, 0.38; 0.82, 0.26; 1.0, 0.03 |] t
                r * 1.15, r)
            (fun t k p ->
                if t > 0.46 && t < 0.86 && int (t * 12.0 + 0.5) % 2 = 1 then ember 1.25 0.55
                elif k % 4 = 0 then hem 1.10 p else shell 1.05 p) true true
        for side in sides do
            let pen = { pen with Side = side }
            horn pen [| v 0.16 -0.04 -0.72; v 0.40 -0.12 -1.05; v 0.34 -0.16 -1.32; v 0.14 -0.14 -1.44 |] 0.10 0.7 Vec3.unitY 1.1
            disc pen 8 (v 0.20 0.14 -0.66) 0.09 (violet 1.4) (Vec3.normalize (v 0.6 0.5 -0.6))
            // Flossen: dünne Häute, beidseitig.
            for root, tip, back in [ v 0.24 0.10 -0.30, v 1.30 0.34 0.20, v 0.20 0.08 0.20; v 0.24 -0.02 0.30, v 0.98 -0.26 0.92, v 0.16 0.0 0.66 ] do
                let skinTone = MeshColor.glass 0.62 0.24 0.10 0.30
                tri pen root tip back skinTone skinTone skinTone Vec3.unitY
                tri pen root tip back skinTone skinTone skinTone (-Vec3.unitY)
                rod pen 5 root tip 0.030 (hem 0.9 root)
        PlayerNormals.finish parts (b.Build())
