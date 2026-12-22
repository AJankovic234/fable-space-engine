namespace SpaceEngine

// =====================================================================================
//  ZhirMesh.fs  -  XENO-LJ "Zhir-Ikath", leichter Alien-Jäger (Schen-Technologie)
//
//  Halb Gottesanbeterin, halb Libelle: gedrungener Brustpanzer, Wespentaille, geringelter
//  Hinterleib mit Stachel. Vier schmale Flügel aus Zellmembran tragen ihn. Zwischen den
//  Fangarmen liegen die Klingen des Sichelwerfers; sie sind ein eigenes Modell (`blade`),
//  weil sie das Schiff verlassen und zurückkehren.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X. Maße in Metern.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module ZhirMesh =
    open XenoKit

    // ---------------------------------------------------------------------------------
    //  Anbaupunkte
    // ---------------------------------------------------------------------------------

    let private pair x y z = [| v -x y z; v x y z |]

    let private launcher (x: float) = PlayerKit.mount (v x -0.500 0.10) (v 0.0 0.0 -1.0) (v 0.0 -1.0 0.0) (PlayerKit.torpedoSpace PlayerKit.classI)
    let private flare (x: float) =
        PlayerKit.mount (v x -0.275 1.45) (v (0.40 * float (sign x)) -0.40 0.82) (v (float (sign x)) -1.0 0.0) (PlayerKit.flareSpace PlayerKit.classI)

    let hull : PlayerHull =
        { Engines = ShipHardpoints.zhirDrives
          PortLight = v -1.62 0.665 -0.44
          StarboardLight = v 1.62 0.665 -0.44
          Beacon = v 0.0 0.340 3.00
          Retros = pair 0.50 0.03 -0.66
          Shield = pair 0.22 0.335 -0.68
          Armour = pair 0.20 0.335 1.50
          Relay = v 0.0 0.228 0.93
          TorpedoMounts = [| launcher -0.26; launcher 0.26 |]
          FlareMounts = [| flare -0.675; flare 0.675 |] }

    /// Maß einer Klinge im Kiefer. Im Flug entfaltet sie sich auf gut einen Meter Halbmesser.
    let bladeRest = 0.42

    /// Ruheplätze der Klingen zwischen den Fangarmen, vorn beginnend, backbord zuerst.
    let bladeSlots = [| for x, y, z in [ 0.880, -0.265, -2.40; 0.910, -0.255, -2.06; 0.935, -0.250, -1.72 ] do for s in sides -> v (s * x) y z |]

    // ---------------------------------------------------------------------------------
    //  Farben: dunkles Grün und Indigo statt Bronze, Adern aus Jade
    // ---------------------------------------------------------------------------------

    let private moss = v 0.020 0.088 0.046
    let private indigo = v 0.020 0.034 0.090
    let private brass = v 0.165 0.112 0.026

    let private grown (p: Vec3) =
        let n = noise (p * 2.6 + v 5.0 2.0 1.0)
        let m = noise (p * 4.1 + v 1.0 9.0 4.0)
        Vec3.lerp (Vec3.lerp moss indigo (0.80 * smooth 0.36 0.70 n)) brass (0.55 * smooth 0.58 0.84 m)

    let private jade k unrest = MeshColor.plasma (0.13 * k) (1.00 * k) (0.62 * k) unrest
    let private amber k = MeshColor.plasma (1.20 * k) (0.48 * k) (0.09 * k) 0.25
    let private lamp = MeshColor.glow 0.78 1.0 0.90 1.0
    let private coat = XenoKit.coat grown (v 0.460 0.400 0.130) (jade 1.05 0.20)
    let private shell = coat.Shell
    let private hem = coat.Hem

    // ---------------------------------------------------------------------------------
    //  Rumpf: Brust, Taille, Hinterleib
    // ---------------------------------------------------------------------------------

    let private topLine =
        curve [| -1.22, 0.10; -0.95, 0.27; -0.55, 0.42; 0.0, 0.49; 0.45, 0.45; 0.80, 0.30; 1.02, 0.24
                 1.35, 0.345; 1.75, 0.42; 2.20, 0.41; 2.60, 0.335; 2.95, 0.26; 3.12, 0.225 |]
    let private bottomLine =
        curve [| -1.22, -0.14; -0.95, -0.26; -0.55, -0.36; 0.0, -0.39; 0.45, -0.33; 0.80, -0.15; 1.02, -0.06
                 1.35, -0.14; 1.75, -0.155; 2.20, -0.08; 2.60, 0.025; 2.95, 0.12; 3.12, 0.175 |]
    let private halfWidth =
        curve [| -1.22, 0.15; -0.95, 0.28; -0.55, 0.41; 0.0, 0.48; 0.45, 0.42; 0.80, 0.23; 1.02, 0.160
                 1.35, 0.265; 1.75, 0.325; 2.20, 0.285; 2.60, 0.190; 2.95, 0.085; 3.12, 0.030 |]

    /// Punkt und Querschnittsnormale der Haut; Winkel 0 = Rücken, 90° = Flanke, 180° = Bauch.
    let private skin (z: float) (angle: float) =
        let top, bottom, half = topLine z, bottomLine z, halfWidth z
        let mid = mix bottom top 0.45
        let s, c = sin angle, cos angle
        let high = if c >= 0.0 then top - mid else mid - bottom
        v (half * s) (mid + high * c) z, Vec3.normalize (v (s / max 0.03 half) (c / max 0.03 high) 0.0)

    /// Gewebe unter dem Panzer. In der Taille und zwischen den Ringen des Hinterleibs glimmt es.
    let private core pen =
        let n, steps = 14, 30
        let z i = mix -1.10 3.06 (float i / float steps)
        let grid =
            Array.init (steps + 1) (fun i ->
                Array.init (n + 1) (fun k ->
                    let p, out = skin (z i) (tau * float (k % n) / float n)
                    p - out * (if i % 2 = 0 then 0.016 else 0.036)))
        let tones =
            grid |> Array.mapi (fun i ring ->
                ring |> Array.mapi (fun k _ ->
                    if i % 2 = 1 && z i > 1.10 then jade 0.62 0.45
                    elif i % 2 = 1 && z i > 0.72 then jade 0.40 0.45
                    else sinew ((if i % 2 = 0 then 0.80 else 0.32) * (if k % 2 = 0 then 1.0 else 0.72))))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m ->
                let z = (z i + z (i + 1)) * 0.5
                m - v 0.0 (mix (bottomLine z) (topLine z) 0.45) z))

    /// Schuppe zwischen zwei Winkeln (Grad), hinten mit freier Spitze in der Mitte.
    let private plate pen z0 z1 a0 a1 lift spike nu nw =
        let at u w =
            let rear = z1 + spike * (Math.Pow(1.0 - abs w, 1.3) - 0.45 * abs w)
            skin (mix z0 rear u) (rad (mix a0 a1 ((w + 1.0) * 0.5)))
        let height u w = 0.010 + lift * Math.Pow(u, 1.3) + 0.022 * bump 0.0 0.26 w * (0.3 + 0.7 * u) - 0.008 * w * w
        scute pen nu nw at height (0.034 + lift * 0.4) (fun u w -> (0.26 + 0.92 * smooth 0.04 0.44 u) * (1.0 - 0.12 * abs w))

    /// Drei Platten nebeneinander, die Seitenplatten leicht zurückgesetzt.
    let private scales pen z0 z1 spread lift spike =
        for s in sides do plate pen (z0 + 0.05) (z1 + 0.05) (s * spread * 0.36) (s * spread) (lift * 0.8) (spike * 0.7) 4 4
        plate pen z0 z1 (-spread * 0.44) (spread * 0.44) lift spike 5 6

    /// Ring des Hinterleibs: oben eine breite Platte, unten eine flache.
    let private ring pen z0 z1 lift spike =
        plate pen z0 z1 -112.0 112.0 lift spike 4 12
        plate pen z0 (z1 - 0.01) 116.0 244.0 (lift * 0.6) (spike * 0.4) 3 6

    // ---------------------------------------------------------------------------------
    //  Kopf: Keil mit zwei Facettenaugen, Fühlern und Mandibeln
    // ---------------------------------------------------------------------------------

    let private eyeCentre = v 0.275 0.095 -1.46
    let private eyeAxes = v 0.185 0.195 0.305
    let private eyeAim = Vec3.normalize (v 0.78 0.42 -0.66)
    let private eyeSide = Vec3.normalize (Vec3.cross eyeAim Vec3.unitY)
    let private eyeUp = Vec3.cross eyeSide eyeAim

    let private onEye (rho: float) (azimuth: float) (lift: float) =
        let d = eyeAim * cos rho + (eyeSide * cos azimuth + eyeUp * sin azimuth) * sin rho
        eyeCentre + v (d.X * (eyeAxes.X + lift)) (d.Y * (eyeAxes.Y + lift)) (d.Z * (eyeAxes.Z + lift)),
        Vec3.normalize (v (d.X / eyeAxes.X) (d.Y / eyeAxes.Y) (d.Z / eyeAxes.Z))

    /// Bremsenauge: smaragdgrüne Linsen mit kupfernen Querbändern und dunklem Sehfleck.
    let private eye pen =
        let pitch = 0.42
        let place (x: float) (y: float) lift = onEye (sqrt (x * x + y * y)) (atan2 y x) lift
        for j in -4 .. 4 do
            for i in -5 .. 5 do
                let x, y = pitch * (float i + 0.5 * float (abs j % 2)), pitch * 0.866 * float j
                let rho = sqrt (x * x + y * y)
                if rho < 1.50 then
                    let own = 0.75 + 0.50 * hash (float i) (float j) 2.0
                    let tone x y k =
                        let rho = sqrt (x * x + y * y)
                        let band = smooth 0.35 0.85 (sin (y * 4.6 + x * 0.9 + 0.6))
                        let fire = smooth 0.16 0.52 rho * (1.0 - smooth 0.75 1.45 rho) * own
                        let c = Vec3.lerp (v 0.010 0.040 0.040) (Vec3.lerp (v 0.06 0.98 0.42) (v 1.15 0.34 0.10) band) fire * k
                        MeshColor.glass (min 1.4 c.X) (min 1.4 c.Y) (min 1.4 c.Z) (0.14 + 0.56 * fire)
                    let plan k (scale: float) =
                        let a = rad (30.0 + 60.0 * float k)
                        let r = pitch * 0.5774 * scale
                        x + cos a * r, y + sin a * r
                    let corner k scale lift = let x, y = plan k scale in fst (place x y lift)
                    let shine k light = let x, y = plan k 0.84 in tone x y light
                    let top, out = place x y 0.016
                    round pen (fun () ->
                        for k in 0 .. 5 do
                            tri pen top (corner k 0.84 0.010) (corner (k + 1) 0.84 0.010) (tone x y 1.20) (shine k 0.95) (shine (k + 1) 0.95) out)
                    for k in 0 .. 5 do
                        let a, c = corner k 0.84 0.010, corner (k + 1) 0.84 0.010
                        let p, q = corner k 1.0 -0.008, corner (k + 1) 1.0 -0.008
                        tri pen a c q (shine k 0.40) (shine (k + 1) 0.40) dark out
                        tri pen a q p (shine k 0.40) dark dark out

    let private skull pen =
        limb pen 12 7 (spline [| v 0.0 0.02 -1.00; v 0.0 0.06 -1.28; v 0.0 0.04 -1.52; v 0.0 -0.06 -1.74; v 0.0 -0.17 -1.90 |]) Vec3.unitY
            (fun t -> mix 0.235 0.045 (t * t), mix 0.190 0.050 (Math.Pow(t, 1.6)))
            (fun t k p -> if k % 3 = 0 then hem 0.62 p else shell (0.62 + 0.25 * t) p) true true
        // Stirnschild zwischen den Augen, darauf das Zeichen der Schen.
        let brow u w =
            let z = mix -1.02 -1.76 u
            let half = mix 0.235 0.040 (Math.Pow(u, 0.8))
            let y = curve [| 0.0, 0.225; 0.35, 0.262; 0.65, 0.205; 1.0, 0.020 |] u
            v (w * half) (y - 0.09 * w * w) z, Vec3.normalize (v (0.50 * w) 1.0 (-0.55 * u))
        scute pen 7 6 brow (fun u w -> 0.014 + 0.022 * bump 0.0 0.22 w * (1.0 - 0.5 * u)) 0.050 (fun u _ -> 0.96 + 0.18 * u)
        write pen (fun x y -> let p, n = brow (0.40 - 0.22 * y) (0.50 * x) in p + n * 0.034, n) 0.0070 seal

    /// Lidplatte über dem Auge zwischen zwei Azimutwinkeln, vorn zur Spitze ausgezogen.
    let private lid pen a0 a1 r0 r1 peak =
        let at u w =
            let front = r0 - peak * Math.Pow(1.0 - abs w, 1.4)
            onEye (rad (mix front r1 u)) (rad (mix a0 a1 ((w + 1.0) * 0.5))) 0.0
        scute pen 5 6 at (fun u w -> 0.020 + 0.030 * smooth 0.0 0.7 u + 0.010 * bump 0.0 0.35 w) 0.040 (fun u _ -> 0.84 + 0.26 * u)

    let private head pen =
        eye pen
        lid pen 20.0 118.0 78.0 150.0 34.0
        lid pen 112.0 200.0 84.0 150.0 14.0
        horn pen [| v 0.120 -0.10 -1.64; v 0.185 -0.20 -1.82; v 0.165 -0.32 -1.95; v 0.070 -0.40 -2.02 |] 0.050 0.75 Vec3.unitY 1.0
        horn pen [| v 0.200 -0.06 -1.34; v 0.300 -0.17 -1.52; v 0.315 -0.29 -1.70; v 0.250 -0.39 -1.84 |] 0.058 0.70 Vec3.unitY 1.0
        // Fühler: ein langer Bogen nach hinten, die Spitze glimmt.
        let feeler = spline [| v 0.105 0.235 -1.58; v 0.190 0.420 -1.66; v 0.330 0.560 -1.40; v 0.470 0.640 -0.96; v 0.580 0.655 -0.46 |]
        limb pen 6 16 feeler Vec3.unitY
            (fun t -> (let r = mix 0.022 0.006 t * (if int (t * 16.0 + 0.5) % 2 = 0 then 1.25 else 0.85) in r, r))
            (fun t _ p -> if t > 0.80 then jade 1.15 0.10 else hem 0.85 p) true true

    // ---------------------------------------------------------------------------------
    //  Libellenflügel
    // ---------------------------------------------------------------------------------

    /// Vorderkante, Richtung der Flügeltiefe, größte Tiefe.
    type private Vane = { Lead: float -> Vec3; Aft: Vec3; Chord: float }

    let private fore =
        { Lead = spline [| v 0.30 0.335 -0.46; v 0.92 0.490 -0.62; v 1.52 0.610 -0.50; v 2.06 0.660 -0.12; v 2.44 0.635 0.46 |]
          Aft = Vec3.normalize (v -0.12 -0.05 1.0); Chord = 0.55 }
    let private hind =
        { Lead = spline [| v 0.30 0.080 0.06; v 0.86 0.010 0.08; v 1.40 -0.110 0.32; v 1.88 -0.250 0.76; v 2.20 -0.370 1.30 |]
          Aft = Vec3.normalize (v -0.30 0.06 1.0); Chord = 0.62 }

    /// Schmal an der Wurzel, breit hinter der Mitte, außen gerundet.
    let private depth = curve [| 0.0, 0.26; 0.18, 0.46; 0.45, 0.86; 0.68, 1.0; 0.86, 0.80; 0.96, 0.42; 1.0, 0.06 |]

    let private onVane (w: Vane) (s: float) (c: float) =
        let span = w.Lead (min 1.0 (s + 0.02)) - w.Lead (max 0.0 (s - 0.02))
        let raw = Vec3.normalize (Vec3.cross w.Aft span)
        let up = if raw.Y < 0.0 then -raw else raw
        let c = clamp01 c
        // Die Membran hängt zwischen den Adern leicht durch, die Hinterkante schwingt ein.
        w.Lead s + w.Aft * (w.Chord * depth s * c) + up * (0.030 * sin (Math.PI * c) - 0.018 * c), up

    let private vane pen (w: Vane) =
        let rows, cols = 13, 4
        // Zellen aus dünnem Glas; dunkle Stege dazwischen, versetzt wie Ziegel.
        let col i j = clamp01 ((float j + (if i % 2 = 0 then 0.0 else 0.38) * (if j = 0 || j = cols then 0.0 else 1.0)) / float cols)
        for i in 0 .. rows - 1 do
            let s0, s1 = mix 0.05 0.985 (float i / float rows), mix 0.05 0.985 (float (i + 1) / float rows)
            for j in 0 .. cols - 1 do
                let c0, c1 = col i j, col i (j + 1)
                let corners inset =
                    let s0, s1 = mix s0 s1 inset, mix s1 s0 inset
                    let c0, c1 = mix c0 c1 inset, mix c1 c0 inset
                    [| s0, c0; s1, c0; s1, c1; s0, c1 |]
                let k = 0.55 + 0.80 * hash (float i) (float j) (w.Chord * 9.0)
                // Rauchglas, das an den Adern aufleuchtet und zur Spitze ins Violette spielt.
                let cell (s, c) =
                    let near = Math.Pow(1.0 - c, 1.6)
                    let hue = Vec3.lerp (v 0.020 0.300 0.190) (v 0.150 0.120 0.420) (smooth 0.45 1.0 (s + 0.35 * c))
                    let c = hue * (k * (0.22 + 0.95 * near))
                    MeshColor.glass c.X c.Y c.Z (0.10 + 0.30 * near)
                for face in sides do
                    let at lift (s, c) = let p, n = onVane w s c in p + n * (face * lift)
                    let out = snd (onVane w ((s0 + s1) * 0.5) 0.5) * face
                    let rim, pane = corners 0.0 |> Array.map (at 0.012), corners 0.085 |> Array.map (at 0.006)
                    let tones = corners 0.085 |> Array.map cell
                    tri pen pane.[0] pane.[1] pane.[2] tones.[0] tones.[1] tones.[2] out
                    tri pen pane.[0] pane.[2] pane.[3] tones.[0] tones.[2] tones.[3] out
                    for e in 0 .. 3 do
                        let f = (e + 1) % 4
                        quad pen rim.[e] rim.[f] pane.[f] pane.[e] iron out
        // Holm der Vorderkante mit Gelenkringen, darin die leuchtende Hauptader.
        limb pen 8 18 (fun t -> w.Lead (mix 0.0 0.995 t)) Vec3.unitY
            (fun t -> (let r = mix 0.066 0.012 (Math.Pow(t, 0.8)) in r * 1.25, r))
            (fun t k p -> if k = 1 || k = 2 then hem 0.95 p else shell 0.80 p) true true
        let vein s0 s1 c0 c1 r0 =
            strand pen 6 -1 3 12 (fun t -> let p, n = onVane w (mix s0 s1 t) (mix c0 c1 (t * t)) in p + n * 0.012) Vec3.unitY
                (fun t -> (let r = mix r0 (r0 * 0.30) t in r, r)) (fun t _ _ -> jade (mix 1.25 0.75 t) 0.60) false false
        vein 0.02 0.96 0.17 0.34 0.030
        vein 0.10 0.72 0.20 0.98 0.020
        vein 0.30 0.86 0.20 0.90 0.017
        vein 0.48 0.94 0.24 0.68 0.014
        // Randmal: das kräftige Feld nahe der Spitze, wie es Libellen tragen.
        for face in sides do
            let at s c = let p, n = onVane w s c in p + n * (face * 0.020)
            quad pen (at 0.79 0.03) (at 0.89 0.03) (at 0.885 0.25) (at 0.80 0.22) (amber 0.95) (snd (onVane w 0.84 0.1) * face)

    /// Gelenkkapsel zwischen Brust und Flügelwurzel.
    let private hinge pen (w: Vane) =
        let root = w.Lead 0.0
        limb pen 9 5 (spline [| root + v -0.10 -0.07 0.10; root + v 0.03 0.0 0.04; w.Lead 0.10 + w.Aft * 0.05 |]) Vec3.unitY
            (fun t -> (let r = 0.115 * (1.0 - 0.45 * t) * (if int (t * 5.0 + 0.5) % 2 = 0 then 1.0 else 0.82) in r * 1.25, r))
            (fun t k p -> if int (t * 5.0 + 0.5) % 2 = 1 then amber 0.55 elif k % 3 = 0 then hem 0.9 p else shell 0.9 p) true true

    // ---------------------------------------------------------------------------------
    //  Fangarme mit Klingenmagazin
    // ---------------------------------------------------------------------------------

    let private upperArm = spline [| v 0.34 -0.17 -0.58; v 0.66 -0.33 -0.84; v 0.93 -0.45 -1.20; v 1.00 -0.47 -1.46 |]
    let private lowerJaw = spline [| v 1.00 -0.47 -1.40; v 1.01 -0.45 -1.80; v 0.97 -0.42 -2.28; v 0.90 -0.36 -2.66; v 0.82 -0.27 -2.86 |]
    let private upperJaw = spline [| v 1.02 -0.38 -1.34; v 1.10 -0.13 -1.56; v 1.08 -0.03 -2.00; v 0.98 -0.06 -2.46; v 0.85 -0.16 -2.84 |]

    let private arm pen =
        limb pen 10 9 upperArm Vec3.unitY (fun t -> (let r = mix 0.165 0.115 t in r, r * 1.08))
            (fun t k _ -> sinew ((if k % 2 = 0 then 0.95 else 0.42) * (if int (floor (t * 9.0 + 0.5)) % 2 = 0 then 1.0 else 0.55))) false true
        // Schale über dem Oberarm.
        let sleeve u w =
            let t = mix 0.16 (0.90 + 0.06 * (1.0 - w * w)) u
            let axis = Vec3.normalize (upperArm (min 1.0 (t + 0.02)) - upperArm (max 0.0 (t - 0.02)))
            let side = Vec3.normalize (Vec3.cross axis Vec3.unitY)
            let n = side * sin (w * rad 82.0) + Vec3.cross side axis * cos (w * rad 82.0)
            upperArm t + n * mix 0.170 0.120 t, n
        scute pen 5 6 sleeve (fun u w -> 0.014 + 0.020 * u + 0.012 * (1.0 - w * w)) 0.036 (fun u _ -> 0.70 + 0.40 * u)
        // Drehgelenk.
        let hub = v 1.005 -0.435 -1.42
        let axis = Vec3.normalize (v 1.0 0.18 0.10)
        for r, h0, h1, color in [ 0.128, -0.12, 0.12, gunmetal; 0.092, 0.12, 0.150, burnished; 0.052, 0.150, 0.162, amber 0.8 ] do
            limb pen 12 1 (fun t -> hub + axis * mix h0 h1 t) Vec3.unitZ (fun _ -> r, r) (flat color) true true
        // Unterer Greifer: breiter Rücken, innen gezähnt. Der obere Dorn schließt sich darüber.
        let jaw path (fat: float) (tall: float) =
            limb pen 8 14 path Vec3.unitY (fun t -> (let r = fat * (0.05 + 0.95 * Math.Pow(1.0 - t, 0.62)) in r, r * tall))
                (fun t k p -> if t > 0.86 then hem 1.0 p elif k = 1 || k = 2 then hem 0.86 p else shell (0.78 + 0.25 * t) p) true true
        jaw lowerJaw 0.098 1.05
        jaw upperJaw 0.074 1.15
        for i in 0 .. 6 do
            let t = 0.16 + 0.115 * float i
            let p, q = lowerJaw t, upperJaw t
            let grip (a: Vec3) (b: Vec3) long =
                let d = Vec3.normalize (b - a)
                horn pen [| a + d * 0.035; a + d * (0.06 + long * 0.6) + Vec3.unitZ * 0.012; a + d * (0.06 + long) + Vec3.unitZ * 0.040 |] 0.024 0.8 Vec3.unitX 1.0
            grip p q 0.040
            if i % 2 = 0 then grip q p 0.030
        // Leuchtschiene des Magazins: Hier greift das Feld nach den heimkehrenden Klingen.
        strand pen 6 -1 3 16 (fun t -> lowerJaw (mix 0.06 0.90 t) + v 0.075 0.055 0.0) Vec3.unitY
            (fun t -> (let r = 0.019 * (1.0 - 0.5 * t) in r, r)) (fun _ _ _ -> jade 1.30 0.55) false false

    // ---------------------------------------------------------------------------------
    //  Triebwerke, Stachel, Beschläge
    // ---------------------------------------------------------------------------------

    let private engine pen =
        let exit, r = ShipHardpoints.zhirDrives.[1]
        let at dz = v exit.X exit.Y (exit.Z + dz)
        // Vom Brustpanzer läuft ein Muskelstrang in die Trommel.
        limb pen 10 6 (spline [| v 0.30 -0.10 0.22; v 0.43 -0.12 0.52; at -0.78 |]) Vec3.unitY (fun t -> (let r = mix 0.150 0.125 t in r, r))
            (fun t k _ -> sinew ((if k % 2 = 0 then 0.95 else 0.45) * (if int (t * 6.0 + 0.5) % 2 = 0 then 1.0 else 0.6))) true false
        turned pen 16 exit
            [| -0.86, 0.120; -0.82, 0.170; -0.70, 0.215; -0.40, 0.228; -0.38, 0.205; -0.33, 0.205; -0.31, 0.232; -0.24, 0.232; -0.22, 0.212; 0.0, r |]
            (fun i -> if i = 4 then jade 1.25 0.45 elif i <= 1 || i = 7 then iron elif i = 2 || i = 8 then gunmetal else burnished) false
        // Sechs Schubblätter und zwei Haltedornen.
        for i in 0 .. 5 do
            let a = tau * (float i + 0.5) / 6.0
            let out, side = v (cos a) (sin a) 0.0, v -(sin a) (cos a) 0.0
            block pen (at -0.10 + out * 0.212) (side * 0.052) (out * 0.012) (Vec3.unitZ * 0.095) (if i % 2 = 0 then gunmetal else burnished)
        turned pen 16 exit [| 0.0, r; 0.0, r * 0.91 |] (fun _ -> iron) false
        bell pen 16 exit [| 0.0, r * 0.91; -0.07, r * 0.86; -0.16, r * 0.74; -0.24, r * 0.60 |] (v 0.05 0.75 0.40) (v 0.34 1.15 0.72)
        horn pen [| v 0.66 0.00 0.96; v 0.78 0.08 1.16; v 0.85 0.15 1.42; v 0.87 0.18 1.74 |] 0.066 0.55 Vec3.unitZ 1.0

    /// Halsschild der Mantis über der Brust: in der Mitte eben für den Drehkranz, an den
    /// Rändern in den Rücken gezogen, hinten mit einer Spitze.
    let private seat pen =
        let mount = ShipHardpoints.zhirTurret
        let y = mount.Y - 0.48
        let n, flat = 28, 0.532
        let angle k = tau * float (k % n) / float n
        let at r dy k = (let a = angle k in v (cos a * r) (y + dy) (mount.Z + sin a * r))
        // Rand je Richtung: Halbmesser und Abfall. +Z ist hinten. Der Schild läuft wie bei
        // einer Gottesanbeterin in zwei Schulterecken und einen langen Nackendorn aus.
        let edge k =
            let s, c = sin (angle k), abs (cos (angle k))
            let rear, front = max 0.0 s, max 0.0 -s
            let corner = bump 0.42 0.22 s * Math.Pow(c, 2.0)
            0.580 + 0.240 * Math.Pow(rear, 7.0) + 0.215 * corner + 0.085 * Math.Pow(front, 3.0),
            0.185 + 0.085 * Math.Pow(rear, 4.0) - 0.085 * front + 0.055 * corner
        for k in 0 .. n - 1 do
            let p, q = at 0.300 0.0 k, at 0.300 0.0 (k + 1)
            tri pen (v 0.0 y mount.Z) p q (shell 0.50 p) (shell 0.62 p) (shell 0.62 q) Vec3.unitY
            if k % 7 <> 6 then
                quad pen (at 0.205 0.005 k) (at 0.205 0.005 (k + 1)) (at 0.226 0.005 (k + 1)) (at 0.226 0.005 k) (jade 0.75 0.15) Vec3.unitY
        round pen (fun () ->
            let drop t k = (let r, d = edge k in at (mix flat r t) (-d * Math.Pow(t, 1.8)) k)
            let grid =
                [| Array.init (n + 1) (at 0.300 0.0); Array.init (n + 1) (at 0.322 0.007); Array.init (n + 1) (at 0.350 0.0)
                   Array.init (n + 1) (at flat 0.0)
                   for t in [ 0.35; 0.70; 1.0 ] do Array.init (n + 1) (drop t)
                   // Untergeschlagene Kante, sie verschwindet im Rückenpanzer.
                   Array.init (n + 1) (fun k -> let r, d = edge k in at (r - 0.075) (-d - 0.060) k) |]
            let tones =
                grid |> Array.mapi (fun i ring ->
                    ring |> Array.mapi (fun k p ->
                        let rib = if k % 2 = 0 then 1.22 else 0.66
                        if i = 1 then hem 0.80 p elif i = 7 then dark
                        elif i = 6 then hem 1.10 p else shell ([| 0.62; 0.0; 0.70; 0.92; 0.98; 0.86 |].[i] * rib) p))
            sheet pen grid tones (fun i _ m -> (if i <= 2 then Vec3.zero else v m.X 0.0 (m.Z - mount.Z)) + Vec3.unitY * (if i = 6 then -0.5 else 0.7)))

    /// Angeschraubte Kennzeichen der Menschen: Positionslichter, Registerplatte, Bremsdüsen.
    let private fittings (b: MeshBuilder) (parts: RoundParts) =
        for lamp, color in [ hull.PortLight, MeshColor.glow 1.0 0.10 0.04 0.95; hull.StarboardLight, MeshColor.glow 0.08 0.95 0.40 0.90 ] do
            b.Box(lamp - v 0.0 0.018 0.0, v 0.034 0.018 0.056, iron)
            b.Box(lamp, v 0.020 0.013 0.040, color)
        b.Box(hull.Beacon - v 0.0 0.028 0.0, v 0.034 0.028 0.034, iron)
        b.Box(hull.Beacon + v 0.0 0.010 0.0, v 0.020 0.014 0.020, MeshColor.glow 0.86 0.90 0.95 0.90)
        for nozzle in hull.Retros do PlayerKit.retro b parts PlayerKit.classI nozzle gunmetal

    let private build () =
        let b, parts = MeshBuilder(), RoundParts()
        let middle = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        core middle
        skull middle
        for z0, z1, spread, lift, spike in [ -1.10, -0.72, 84.0, 0.050, 0.10; -0.80, -0.36, 90.0, 0.060, 0.12; -0.44, 0.02, 92.0, 0.050, 0.06; 0.34, 0.74, 84.0, 0.050, 0.12 ] do
            scales middle z0 z1 spread lift spike
        seat middle
        for i in 0 .. 5 do
            let z = 1.10 + 0.325 * float i
            ring middle z (z + 0.285) (0.052 - 0.005 * float i) (0.070 - 0.006 * float i)
        for z0, z1 in [ -1.05, -0.62; -0.70, -0.16; -0.24, 0.30; 0.22, 0.70 ] do plate middle z0 z1 128.0 232.0 0.026 0.05 3 6
        // Stachel: der Hinterleib läuft in einen aufgebogenen Dorn mit glühender Rinne aus.
        horn middle [| v 0.0 0.200 2.94; v 0.0 0.215 3.10; v 0.0 0.265 3.24; v 0.0 0.350 3.34 |] 0.068 0.9 Vec3.unitX 1.0
        for side in sides do
            let pen = { middle with Side = side }
            head pen
            for w in [ hind; fore ] do
                vane pen w
                hinge pen w
            arm pen
            engine pen
            for z0, z1 in [ -0.72, -0.22; 0.02, 0.50 ] do plate pen z0 z1 88.0 126.0 0.030 0.04 4 4
            horn pen [| v 0.20 0.36 -0.86; v 0.27 0.50 -0.78; v 0.31 0.60 -0.64; v 0.32 0.66 -0.44 |] 0.052 0.70 Vec3.unitY 1.0
            write pen (fun x y -> let p, n = skin (1.88 + 0.12 * x) (rad (62.0 - 26.0 * y)) in p + n * 0.062, n) 0.0065 rune
        fittings b parts
        // Halme tragen die Torpedoplatten vom Bauch aus.
        for side in sides do
            let pen = { middle with Side = side }
            for z in [ -0.12; 0.30 ] do
                rod pen 7 (v 0.21 -0.26 (z - 0.06)) (v 0.26 -0.488 z) 0.034 gunmetal
        // Registermarke der Menschen auf dem dritten Ring des Hinterleibs, an backbord.
        let mark z angle lift = let p, n = skin z (rad angle) in p + n * lift
        PlayerKit.sinMark b (mark 1.80 -66.0 0.040) (mark 2.00 -66.0 0.062) (mark 2.00 -88.0 0.062) (mark 1.80 -88.0 0.040) (v 0.0 0.05 1.9) 0.010
        let torpedo = hull.TorpedoMounts |> Array.map (PlayerKit.torpedoPlate b PlayerKit.classI)
        let flares = hull.FlareMounts |> Array.map (fun m -> PlayerKit.flareCassette b PlayerKit.classI m 0.06)
        b, parts, { Torpedo = torpedo; Flare = flares }

    /// Rumpf und Vertexbereiche seiner Montageplatten.
    let mounted () : MeshData * LauncherPlates =
        let b, parts, plates = build ()
        PlayerNormals.finish parts (b.Build()) |> XenoLight.bake, plates

    let model () : MeshData = fst (mounted ())

    // ---------------------------------------------------------------------------------
    //  Klinge des Sichelwerfers
    // ---------------------------------------------------------------------------------

    /// Außenhalbmesser 1. Der Bogen öffnet sich nach achtern, gedreht wird um den Nullpunkt.
    let blade () : MeshData =
        let b, parts = MeshBuilder(), RoundParts()
        let pen = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        let steps = 28
        let at i q lift =
            let t = float i / float steps * 2.0 - 1.0
            let a = t * rad 128.0
            let broad = 0.40 * Math.Pow(1.0 - t * t, 0.80) + 0.012
            let r = 1.0 - q * broad - 0.05 * t * t
            v (sin a * r) (lift * Math.Pow(1.0 - t * t, 0.5)) (-cos a * r)
        // Querschnitt von der Schneide außen über den Grat zur Hohlkehle innen.
        let section = [| 0.0, 0.004; 0.20, 0.030; 0.46, 0.062; 0.74, 0.050; 1.0, 0.010 |]
        for i in 0 .. steps - 1 do
            for face in sides do
                for k in 0 .. section.Length - 2 do
                    let (q0, h0), (q1, h1) = section.[k], section.[k + 1]
                    let notch q i = if k = section.Length - 2 && q = 1.0 && i % 4 = 2 then 1.16 else q
                    let p i q h = at i (notch q i) (h * face)
                    let tone p = if k = 0 then jade 1.55 0.35 elif k = 1 then hem 1.15 p else shell (0.95 - 0.12 * float k) p
                    let a, c, d, e = p i q0 h0, p (i + 1) q0 h0, p (i + 1) q1 h1, p i q1 h1
                    tri pen a c d (tone a) (tone c) (tone d) (Vec3.unitY * face)
                    tri pen a d e (tone a) (tone d) (tone e) (Vec3.unitY * face)
        for face in sides do
            write pen (fun x y -> v (0.17 * x) (0.062 * face) (-0.79 + 0.12 * y), Vec3.unitY * face) 0.011 rune
        PlayerNormals.finish parts (b.Build())
