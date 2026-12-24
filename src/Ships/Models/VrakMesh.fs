namespace SpaceEngine

// =====================================================================================
//  VrakMesh.fs  -  XENO-MR "Vrak-Ghulath", die Raubwanze (Schen-Technologie)
//
//  Eine Raubwanze als Enterjäger, der Menschen sammelt: Hinter dem Halsschild hängt ein praller
//  Brutsack zwischen dunklen Rippen. Er leuchtet, und in jedem Fenster treibt ein Mensch in
//  Lebensgröße, der einmal selbst zu den Schen gehören wird. Darüber stehen zwei gestreifte Halbdecken als Flügel, darunter zwei Klingen,
//  zusammen von hinten ein X. Zwei Fangarme greifen als vorgepfeilte Sensen nach vorn, auf der
//  Brust sitzt der Zahnradkamm der Radwanze. Rüssel, Speichel, Harz und die geraubte
//  Rettungskapsel sind eigene Modelle, weil sie sich bewegen oder das Schiff verlassen.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X. Maße in Metern.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module VrakMesh =
    open XenoKit

    // ---------------------------------------------------------------------------------
    //  Kopf und Halsschild
    // ---------------------------------------------------------------------------------

    let private headTop = curve [| -3.70, -0.02; -3.48, 0.10; -3.12, 0.215; -2.76, 0.270; -2.42, 0.23; -2.16, 0.18; -1.92, 0.20 |]
    let private headLow = curve [| -3.70, -0.20; -3.48, -0.29; -3.12, -0.34; -2.76, -0.32; -2.42, -0.22; -2.16, -0.17; -1.92, -0.20 |]
    let private headHalf = curve [| -3.70, 0.10; -3.48, 0.21; -3.12, 0.30; -2.76, 0.350; -2.42, 0.27; -2.16, 0.225; -1.92, 0.31 |]

    /// Ring aus zwei Halbellipsen: Halbbreite, Oberkante und Unterkante je Station.
    let private hoop (half: float -> float) (top: float -> float) (low: float -> float) share z angle =
        let mid = mix (low z) (top z) share
        let c = cos angle
        v (half z * sin angle) (mid + c * (if c >= 0.0 then top z - mid else mid - low z)) z

    let private headSpot z angle = hoop headHalf headTop headLow 0.46 z angle

    let private skinOf (spot: float -> float -> Vec3) (z: float) (angle: float) =
        let along = spot (z + 0.01) angle - spot (z - 0.01) angle
        let across = spot z (angle + 0.01) - spot z (angle - 0.01)
        spot z angle, Vec3.normalize (Vec3.cross along across)

    let private head z angle = skinOf headSpot z angle

    /// Halsschild: vorn schmal, hinten breit.
    let private neckHalf = curve [| -2.12, 0.44; -1.90, 0.60; -1.55, 0.84; -1.20, 1.08; -0.92, 1.24; -0.70, 1.26; -0.56, 1.14 |]
    let private neckTop = curve [| -2.12, 0.23; -1.90, 0.34; -1.55, 0.465; -1.20, 0.560; -0.92, 0.595; -0.70, 0.565; -0.56, 0.50 |]
    let private neckRim = curve [| -2.12, -0.04; -1.55, 0.00; -1.0, 0.06; -0.56, 0.10 |]

    let private collar w z =
        let s = abs w
        v (w * neckHalf z) (mix (neckTop z) (neckRim z) (Math.Pow(s, 2.3))) z

    /// Punkt und Normale einer Fläche `at w z`, die nach oben zeigt.
    let private roof (at: float -> float -> Vec3) w z =
        let e = 0.004
        let across = at (w + e) z - at (w - e) z
        let along = at w (z + 0.01) - at w (z - 0.01)
        at w z, Vec3.normalize (Vec3.cross along across)

    /// Blatt zwischen zwei Kantenkurven: u läuft längs 0..1, w quer von innen (-1) nach außen (1).
    let private leaf (inner: float -> Vec3) (outer: float -> Vec3) (camber: float -> float) u w =
        let at u w = Vec3.lerp (inner u) (outer u) (0.5 + 0.5 * w) + v 0.0 (camber u * (1.0 - w * w)) 0.0
        let along = at (min 1.0 (u + 0.01)) w - at (max 0.0 (u - 0.01)) w
        let across = at u (w + 0.02) - at u (w - 0.02)
        at u w, Vec3.normalize (Vec3.cross along across)

    // ---------------------------------------------------------------------------------
    //  Magen: ein praller Beutel hinter dem Turm, die Schwanzspitze hebt sich
    // ---------------------------------------------------------------------------------

    let private gutHalf = curve [| -0.58, 0.84; 0.05, 0.98; 0.70, 1.20; 1.40, 1.32; 2.10, 1.25; 2.70, 1.06; 3.10, 0.88 |]
    let private gutTop = curve [| -0.58, 0.42; 0.05, 0.45; 0.62, 0.56; 1.00, 0.74; 1.50, 0.89; 2.10, 0.90; 2.70, 0.79; 3.10, 0.69 |]
    let private gutLow = curve [| -0.58, -0.42; 0.05, -0.54; 0.70, -0.70; 1.40, -0.78; 2.10, -0.73; 2.70, -0.55; 3.10, -0.42 |]
    let private gut z angle = skinOf (hoop gutHalf gutTop gutLow 0.48) z angle

    /// Die Rippen laufen schräg: oben vorn, unten achtern.
    let private slant angle = 0.24 * Math.Pow(clamp01 (abs angle / rad 122.0), 1.3)
    let private ribs = [| 0.68; 1.24; 1.83; 2.43; 3.00 |]
    let private ribTop, ribEnd = rad 13.0, rad 122.0

    /// Heckblase: eine halbe Kugel hinter der letzten Rippe. x quer, y nach unten, aus der Mitte.
    let private bubble x y =
        let a, c, depth = 0.84, 0.50, 0.55
        let r = min 0.985 (sqrt (x * x / (a * a) + y * y / (c * c)))
        let k = sqrt (1.0 - r * r)
        v x (0.135 - y) (3.02 + depth * k), Vec3.normalize (v (x / (a * a)) (-y / (c * c)) (k / depth))

    // ---------------------------------------------------------------------------------
    //  Flügel, Fangarme und Heckklingen
    // ---------------------------------------------------------------------------------

    let private wingInner = spline [| v 1.02 0.32 -0.66; v 1.30 0.43 0.22; v 1.56 0.55 1.10; v 1.90 0.72 2.05; v 2.44 0.98 3.00 |]
    let private wingOuter = spline [| v 1.44 0.28 -1.06; v 2.22 0.56 -0.42; v 2.80 0.84 0.56; v 3.12 1.05 1.76; v 3.02 1.20 3.26 |]
    let private wing u w = leaf wingInner wingOuter (fun u -> 0.075 * sin (Math.PI * mix 0.12 0.95 u)) u w

    let private thigh = spline [| v 0.90 -0.14 -1.14; v 1.38 -0.08 -1.48; v 1.74 0.00 -1.94; v 1.90 0.04 -2.48; v 1.90 0.03 -3.02 |]
    let private claw = spline [| v 1.90 0.03 -2.92; v 1.90 0.00 -3.36; v 1.82 -0.05 -3.78; v 1.66 -0.12 -4.15; v 1.42 -0.20 -4.46 |]
    let private vane = spline [| v 1.00 -0.36 0.06; v 1.60 -0.54 0.52; v 2.12 -0.70 1.20; v 2.50 -0.83 2.06; v 2.76 -0.94 3.16 |]

    let private thighWide = curve [| 0.0, 0.22; 0.20, 0.33; 0.48, 0.37; 0.80, 0.29; 1.0, 0.18 |]
    let private thighDeep = curve [| 0.0, 0.15; 0.20, 0.215; 0.50, 0.225; 0.80, 0.180; 1.0, 0.12 |]
    let private clawWide = curve [| 0.0, 0.19; 0.16, 0.25; 0.50, 0.200; 0.80, 0.115; 1.0, 0.010 |]
    let private clawDeep = curve [| 0.0, 0.13; 0.18, 0.140; 0.50, 0.095; 0.80, 0.055; 1.0, 0.008 |]
    let private vaneWide = curve [| 0.0, 0.18; 0.16, 0.30; 0.36, 0.35; 0.60, 0.28; 0.85, 0.15; 1.0, 0.012 |]
    let private vaneDeep = curve [| 0.0, 0.095; 0.16, 0.090; 0.40, 0.065; 0.70, 0.040; 1.0, 0.006 |]

    /// Eine Gliedmaße als Klinge: Mittellinie, halbe Breite, halbe Dicke, Außenseite und Neigung.
    type private Arm = { Path: float -> Vec3; Wide: float -> float; Deep: float -> float; Out: float; Cant: float }
    let private femur = { Path = thigh; Wide = thighWide; Deep = thighDeep; Out = 1.0; Cant = 0.16 }
    let private tibia = { Path = claw; Wide = clawWide; Deep = clawDeep; Out = 1.0; Cant = 0.10 }
    let private fin = { Path = vane; Wide = vaneWide; Deep = vaneDeep; Out = -1.0; Cant = -0.34 }

    let private stationOf arm t =
        let axis = Vec3.normalize (arm.Path (min 1.0 (t + 0.01)) - arm.Path (max 0.0 (t - 0.01)))
        let out = Vec3.normalize (Vec3.cross axis Vec3.unitY) * arm.Out
        let up = Vec3.normalize (Vec3.cross (Vec3.cross axis Vec3.unitY) axis)
        let c, s = cos arm.Cant, sin arm.Cant
        arm.Path t, out * c + up * s, up * c - out * s

    // ---------------------------------------------------------------------------------
    //  Anbaupunkte
    // ---------------------------------------------------------------------------------

    /// Dicke der Flügelplatten über ihrer Unterlage.
    let private wingLift = 0.032
    let private onWing u w lift = let p, n = wing u w in p + n * (wingLift + lift)
    let private onSpine z lift = let p, n = gut z 0.0 in p + n * (0.050 + lift)

    let private pairOf (p: Vec3) = [| v -p.X p.Y p.Z; p |]
    let private lamp = onWing 0.93 0.55 0.012

    let private launcher (x: float) = PlayerKit.mount (v x -0.640 -0.62) (v 0.0 0.0 -1.0) (v 0.0 -1.0 0.0) (PlayerKit.torpedoSpace PlayerKit.classI)
    let private decoy (side: float) =
        let p, n = gut 0.66 (rad 146.0)
        let p = p + n * 0.125
        PlayerKit.mount (v (p.X * side) p.Y p.Z) (v (0.40 * side) -0.40 0.82) (v (n.X * side) n.Y 0.0) (PlayerKit.flareSpace PlayerKit.classI)

    let hull : PlayerHull =
        { Engines = ShipHardpoints.vrakDrives
          PortLight = v -lamp.X lamp.Y lamp.Z
          StarboardLight = lamp
          Beacon = onSpine 2.84 0.050
          Retros = pairOf (v 0.33 -0.430 -2.02)
          Shield = pairOf (onWing 0.27 -0.10 0.0)
          Armour = pairOf (onWing 0.47 -0.10 0.0)
          Relay = onSpine 1.40 -0.028
          TorpedoMounts = [| launcher -0.33; launcher 0.33 |]
          FlareMounts = [| decoy -1.0; decoy 1.0 |] }

    // ---------------------------------------------------------------------------------
    //  Farben: Schwarzbraun, rostrote Streifen, gallegelber Saft und Honig im Magen
    // ---------------------------------------------------------------------------------

    let private pitch = v 0.014 0.010 0.009
    let private umber = v 0.082 0.044 0.026

    let private grown (p: Vec3) =
        let n = noise (p * 1.9 + v 3.0 7.0 2.0)
        let m = noise (p * 6.1 + v 8.0 1.0 5.0)
        Vec3.lerp pitch umber (0.55 * smooth 0.36 0.80 n + 0.25 * smooth 0.55 0.90 m)

    let private gall k unrest = MeshColor.plasma (1.20 * k) (1.42 * k) (0.11 * k) unrest
    let private lens k = MeshColor.glass (0.95 * k) (0.44 * k) (0.05 * k) 0.80
    /// Harz: trüber Bernstein, glimmt nur schwach.
    let private amber k = MeshColor.plasma (0.46 * k) (0.245 * k) (0.030 * k) 0.12
    /// Mageninhalt: am Rand trübe Galle, in der Mitte heller Honig.
    let private broth t k =
        let c = Vec3.lerp (v 0.30 0.27 0.02) (v 1.25 0.74 0.10) t * k
        MeshColor.plasma c.X c.Y c.Z 0.06
    let private flesh shade = MeshColor.rubber (0.085 * shade) (0.040 * shade) (0.030 * shade)
    let private coat = XenoKit.coat grown (v 0.420 0.255 0.130) (gall 0.95 0.20)
    let private shell = coat.Shell
    let private hem = coat.Hem

    /// Rostrote Platte und strohheller Saum.
    let private rust shade (p: Vec3) =
        let worn = smooth 0.42 0.78 (noise (p * 2.9 + v 5.0 1.0 9.0))
        let c = Vec3.lerp (v 0.400 0.056 0.018) (v 0.070 0.022 0.012) (0.80 * worn) * (shade * (0.74 + 0.44 * noise (p * 4.6)))
        MeshColor.chitin c.X c.Y c.Z
    let private straw shade (p: Vec3) =
        let c = v 0.520 0.360 0.170 * (shade * (0.78 + 0.38 * noise (p * 5.3)))
        MeshColor.chitin c.X c.Y c.Z
    /// Häutiger Teil der Flügel: rauchig, fast schwarz.
    let private smoke shade (p: Vec3) =
        let c = v 0.036 0.026 0.018 * (shade * (0.6 + 0.8 * noise (p * 3.1)))
        MeshColor.chitin c.X c.Y c.Z

    /// Stufen einer Platte mit scharf begrenztem Rand: Die Kante endet zwischen Stufe 1 und 2.
    let private framed n edge =
        Array.init (n + 1) (fun i ->
            if i = 0 then 0.0
            elif i = n then 1.0
            elif i = 1 then edge
            elif i = n - 1 then 1.0 - edge
            else mix (edge + 0.006) (0.994 - edge) (float (i - 2) / float (n - 4)))
    let private across n edge = framed n edge |> Array.map (fun x -> 2.0 * x - 1.0)

    /// Leuchtende Fuge als flaches Band auf einer Haut.
    let private seam pen (at: float -> Vec3 * Vec3) steps (width: float -> float) (tone: float -> MeshColor) =
        for k in 0 .. steps - 1 do
            let t0, t1 = float k / float steps, float (k + 1) / float steps
            let p, n = at t0
            let q, m = at t1
            let ahead t = fst (at (min 1.0 (t + 0.02))) - fst (at (max 0.0 (t - 0.02)))
            let a = Vec3.normalize (Vec3.cross (ahead t0) n) * width t0
            let c = Vec3.normalize (Vec3.cross (ahead t1) m) * width t1
            tri pen (p - a) (p + a) (q + c) (tone t0) (tone t0) (tone t1) n
            tri pen (p - a) (q + c) (q - c) (tone t0) (tone t1) (tone t1) n

    /// Kuppel über einer Fläche: Halbachsen entlang `a`, `c` und der Normalen `n`.
    let private dome pen count rings (centre: Vec3) (a: Vec3) (c: Vec3) (n: Vec3) (tone: int -> int -> Vec3 -> MeshColor) =
        let at i k =
            let lat = Math.PI * 0.5 * float i / float rings
            let turn = tau * float (k % count) / float count
            centre + (a * cos turn + c * sin turn) * cos lat + n * sin lat
        let grid = Array.init rings (fun i -> Array.init (count + 1) (at i))
        let tones = grid |> Array.mapi (fun i ring -> ring |> Array.mapi (fun k p -> tone i (k % count) p))
        let crown = centre + n
        round pen (fun () ->
            sheet pen grid tones (fun _ _ m -> m - centre)
            for k in 0 .. count - 1 do
                tri pen crown grid.[rings - 1].[k] grid.[rings - 1].[k + 1] (tone rings 0 crown) tones.[rings - 1].[k] tones.[rings - 1].[k + 1] n)

    /// Panzerblatt auf einer Fläche `at u w`: Die Kanten liegen als heller Saum obenauf.
    let private panel pen nu nw edgeU edgeW at (u0, u1) (w0, w1) height depth (paint: float -> Vec3 -> MeshColor) =
        carapace pen (framed nu edgeU) (framed nw edgeW) (fun u w -> at (mix u0 u1 u) (mix w0 w1 w)) height depth
            (fun i j p -> if i = 0 || i = nu || j = 0 || j = nw || i = 1 && nu > 3 && j <= 1 then straw 0.85 p elif i = nu - 1 || j = nw - 1 then straw 1.05 p else paint 1.0 p)

    // ---------------------------------------------------------------------------------
    //  Kopf
    // ---------------------------------------------------------------------------------

    let private skull pen =
        let n, steps = 14, 12
        let z i = mix -3.70 -1.94 (float i / float steps)
        let grid = Array.init (steps + 1) (fun i -> Array.init (n + 1) (fun k -> headSpot (z i) (tau * float (k % n) / float n)))
        let tones =
            grid |> Array.mapi (fun i ring ->
                ring |> Array.mapi (fun k p ->
                    let k = k % n
                    if i >= 9 then flesh (if (i + k) % 2 = 0 then 1.2 else 0.6)
                    elif i = 8 then hem 1.0 p
                    else shell (if k > 4 && k < 10 then 0.8 else 1.25) p))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m -> m - v 0.0 (mix (headLow (z i)) (headTop (z i)) 0.46) ((z i + z (i + 1)) * 0.5))
            for k in 1 .. n - 2 do tri pen grid.[0].[0] grid.[0].[k] grid.[0].[k + 1] iron iron iron -Vec3.unitZ)
        // Zwei Halsringe aus Metall, dazwischen läuft der Saft zum Rüssel.
        for i in 0 .. 1 do
            let z = -2.34 + 0.17 * float i
            limb pen 16 1 (fun t -> v 0.0 0.004 (z + 0.075 * t)) Vec3.unitY (fun _ -> headHalf z + 0.035, 0.5 * (headTop z - headLow z) + 0.035)
                (fun _ k p -> if k % 2 = 0 then gunmetal else iron) true true
        limb pen 16 1 (fun t -> v 0.0 0.004 (mix -2.28 -2.14 t)) Vec3.unitY (fun _ -> headHalf -2.22 + 0.012, 0.5 * (headTop -2.22 - headLow -2.22) + 0.012) (flat (gall 0.85 0.45)) false false
        // Nasenrücken mit dem geteilten Sichtschlitz.
        let nu, nw = 9, 10
        carapace pen (framed nu 0.05) (across nw 0.06) (fun u w -> head (mix -3.62 -2.46 u) (rad (w * mix 34.0 26.0 u))) (fun u _ -> 0.026 + 0.020 * u) 0.045
            (fun i j p -> if i <= 1 || i >= nu - 1 || j <= 1 || j >= nw - 1 then straw 0.9 p else shell 1.6 p)
        for x in sides do
            seam pen (fun t -> let p, n = head (mix -3.52 -2.96 t) (rad (x * mix 17.0 13.0 t)) in p + n * 0.044, n) 5 (fun t -> 0.036 * (0.45 + 0.55 * t)) (fun t -> lens (0.7 + 0.5 * t))

    /// Kuppelauge unter der Braue: Facettenreihen in dunkler Fassung. Es ist das Cockpitglas.
    let private eye pen =
        let c = v 0.330 -0.015 -2.860
        let n = Vec3.normalize (v 1.0 0.04 -0.70)
        let a = Vec3.normalize (Vec3.cross Vec3.unitY n)
        let up = Vec3.cross n a
        // Das Auge kippt nach vorn unten, das macht den Blick böse.
        let a, up = a * cos 0.24 + up * sin 0.24, up * cos 0.24 - a * sin 0.24
        dome pen 18 2 (c - n * 0.015) (a * 0.392) (up * 0.268) (n * 0.10) (fun i k p -> if i = 0 then gunmetal else iron)
        dome pen 18 6 (c + n * 0.030) (a * 0.345) (up * 0.225) (n * 0.270)
            (fun i k _ ->
                // Fast schwarze Kuppel mit einem glühenden Schlitz längs.
                let level, turn = cos (Math.PI * float i / 12.0), tau * float k / 18.0
                let fire = (1.0 - smooth 0.12 0.50 (abs (level * sin turn))) * (1.0 - smooth 0.50 0.98 (abs (level * cos turn)))
                let c = Vec3.lerp (if (i + k) % 2 = 0 then v 0.050 0.014 0.004 else v 0.022 0.006 0.002) (v 1.35 0.50 0.05) fire
                MeshColor.glass c.X c.Y c.Z (0.15 + 0.77 * fire))

    /// Braue: kantiges Panzerblatt über dem Auge, läuft hinten als Horn aus.
    let private brow pen =
        let inner = spline [| v 0.03 0.050 -3.74; v 0.12 0.205 -3.28; v 0.18 0.285 -2.82; v 0.24 0.300 -2.40; v 0.42 0.400 -1.94 |]
        let outer = spline [| v 0.11 -0.010 -3.80; v 0.35 0.095 -3.30; v 0.48 0.195 -2.84; v 0.55 0.290 -2.38; v 0.54 0.450 -1.80 |]
        let at = leaf inner outer (fun u -> 0.045 * sin (Math.PI * u))
        carapace pen (framed 9 0.03) (across 6 0.07) at (fun _ _ -> 0.030) 0.075
            (fun i j p -> if j >= 5 then straw 1.15 p elif i >= 8 || j <= 1 then straw 0.8 p elif j = 4 then rust 1.0 p else shell 1.55 p)
        sheet pen (Array.init 7 (fun i -> Array.init 3 (fun j -> let p, n = at (mix 0.02 0.98 (float i / 6.0)) (float j - 1.0) in p - n * 0.040)))
            (Array.init 7 (fun _ -> Array.create 3 iron)) (fun _ _ _ -> -Vec3.unitY)

    /// Fühler als Sensormasten: Glieder, nach vorn und außen.
    let private antenna pen =
        let path = spline [| v 0.110 0.130 -3.46; v 0.28 0.36 -3.72; v 0.58 0.52 -3.94; v 0.94 0.54 -4.14; v 1.24 0.44 -4.30 |]
        limb pen 5 12 path Vec3.unitY (fun t -> (let r = (0.036 - 0.024 * t) * (if t > 0.02 && int (t * 12.0 + 0.5) % 4 = 0 then 1.5 else 1.0) in r, r))
            (fun t _ p -> (let i = int (t * 12.0 + 0.5) in if i % 4 = 0 then straw 1.1 p elif i >= 11 then gall 1.1 0.4 else shell 1.5 p)) true true

    /// Gelenkpfanne des Rüssels unter der Stirn, dazu zwei Kieferzangen als Führung.
    let private socket pen =
        let j = ShipHardpoints.vrakJaw
        limb pen 14 3 (fun t -> v 0.0 (j.Y + 0.01 - 0.02 * t) (mix -3.10 -3.50 t)) Vec3.unitY (fun t -> (let r = mix 0.235 0.190 t in r, r * 0.92))
            (fun t k p -> if t > 0.9 then straw 1.0 p elif k % 2 = 0 then gunmetal else iron) true false
        disc pen 14 (v 0.0 (j.Y - 0.01) -3.47) 0.175 (gall 0.75 0.5) -Vec3.unitZ
        for x in sides do
            let pen = { pen with Side = x }
            horn pen [| v 0.22 (j.Y - 0.04) -2.96; v 0.33 (j.Y - 0.05) -3.36; v 0.31 (j.Y - 0.08) -3.76; v 0.18 (j.Y - 0.13) -4.08 |] 0.078 0.80 Vec3.unitY 1.6

    /// Schulterstücke mit den Fassungen der Zusatzgeschütze.
    let private gunMount pen =
        let gun = ShipHardpoints.vrakGunRight
        limb pen 8 5 (spline [| v 0.42 -0.18 -1.55; v 0.60 -0.27 -1.82; v gun.X gun.Y -2.10; v gun.X gun.Y -2.18 |]) Vec3.unitY
            (fun t -> (let r = mix 0.175 0.120 t * (0.92 + 0.16 * sin (Math.PI * t)) in r, r * 0.92))
            (fun t k p -> if t > 0.80 then straw 0.8 p else shell 1.25 p) true true
        turned pen 10 gun
            [| 0.74, 0.070; 0.72, 0.100; 0.54, 0.106; 0.52, 0.086; 0.46, 0.086; 0.44, 0.110; 0.24, 0.112; 0.20, 0.090; 0.05, 0.084; 0.0, 0.078; 0.0, 0.054; 0.08, 0.042 |]
            (fun i -> if i = 3 then gall 1.05 0.35 elif i = 1 || i = 5 then gunmetal elif i = 7 then burnished elif i = 10 then gall 0.9 0.2 else iron) false
        disc pen 12 (gun + v 0.0 0.0 0.075) 0.046 (gall 1.2 0.2) -Vec3.unitZ

    // ---------------------------------------------------------------------------------
    //  Halsschild mit Zahnradkamm
    // ---------------------------------------------------------------------------------

    let private thorax pen =
        // Gewebe unter den Platten.
        let n, steps = 12, 6
        let ring i =
            let z = mix -2.08 -0.40 (float i / float steps)
            Array.init (n + 1) (fun k ->
                let a = tau * float (k % n) / float n
                let c = cos a
                let half = neckHalf (min -0.56 z) * 0.94
                let top, low = neckTop (min -0.56 z) - 0.03, mix -0.24 -0.40 (smooth -2.1 -1.2 z)
                v (half * sin a) (0.02 + (if c > 0.0 then (top - 0.02) * Math.Pow(c, 0.75) else (low - 0.02) * -(c)) ) z)
        let grid = Array.init (steps + 1) ring
        let tones = grid |> Array.mapi (fun i r -> r |> Array.mapi (fun k _ -> flesh (if (i + k) % 2 = 0 then 1.1 else 0.55)))
        round pen (fun () ->
            sheet pen grid tones (fun i _ m -> v m.X (m.Y - 0.02) 0.0)
            for k in 1 .. n - 2 do tri pen grid.[0].[0] grid.[0].[k] grid.[0].[k + 1] tones.[0].[0] tones.[0].[k] tones.[0].[k + 1] -Vec3.unitZ)
        // Rückenschild, vorn mit Kragen, hinten mit einer Querfurche.
        let nu, nw = 14, 16
        let at u w = roof collar w (mix -2.12 -0.57 u)
        let furrow (p: Vec3) =
            let x = abs p.X
            max (bump -1.70 0.055 p.Z * (1.0 - smooth 0.45 0.75 x)) (bump (0.30 + 0.30 * (p.Z + 1.6)) 0.055 x * smooth -1.62 -1.45 p.Z * (1.0 - smooth -0.95 -0.80 p.Z))
        carapace pen (framed nu 0.034) (across nw 0.030) at (fun u w -> 0.040 - 0.030 * furrow (fst (at u w))) 0.070
            (fun i j p ->
                if i >= nu - 1 || j <= 1 || j >= nw - 1 then straw 1.0 p
                elif i <= 1 then straw 0.8 p
                else shell (1.40 - 0.95 * furrow p) p)
        // Bauchplatte.
        scute pen 7 8 (fun u w -> (let z = mix -1.96 -0.42 u in let x = w * 0.80 * neckHalf (min -0.56 z) in v x (mix -0.27 -0.43 (smooth -2.0 -1.1 z) + 0.16 * w * w) z, Vec3.normalize (v (0.4 * w) -1.0 0.0)))
            (fun _ _ -> 0.018) 0.06 (fun u w -> 1.05 - 0.25 * abs w)

    /// Schulterpanzer: ein schweres Blatt über der Wurzel von Fangarm und Flügel, hinten spitz.
    let private shoulders pen =
        let inner = spline [| v 0.62 0.36 -1.86; v 0.84 0.44 -1.56; v 1.00 0.42 -1.24; v 1.12 0.38 -0.94; v 1.30 0.42 -0.62 |]
        let outer = spline [| v 0.86 0.06 -2.10; v 1.38 0.06 -1.84; v 1.72 0.14 -1.42; v 1.86 0.28 -0.98; v 1.62 0.46 -0.44 |]
        let at = leaf inner outer (fun u -> 0.10 * sin (Math.PI * mix 0.1 0.9 u))
        carapace pen (framed 9 0.03) (across 8 0.06) at (fun _ _ -> 0.030) 0.110
            (fun i j p -> if j >= 7 || i >= 8 then straw 1.1 p elif i <= 1 || j <= 1 then straw 0.75 p elif j = 6 then rust 1.25 p else shell 1.55 p)
        sheet pen (Array.init 6 (fun i -> Array.init 4 (fun j -> let p, n = at (mix 0.02 0.98 (float i / 5.0)) (mix -1.0 1.0 (float j / 3.0)) in p - n * 0.075)))
            (Array.init 6 (fun _ -> Array.create 4 iron)) (fun _ _ _ -> -Vec3.unitY)
        // Drei Dornen am vorderen Rand.
        for u, size in [ 0.20, 0.20; 0.42, 0.25; 0.64, 0.28 ] do
            let p, _ = at u 0.97
            horn pen [| p - v 0.05 0.0 0.0; p + v (0.50 * size) 0.00 (-0.16 * size); p + v (0.86 * size) 0.02 (-0.44 * size); p + v (0.98 * size) 0.05 (-0.92 * size) |] 0.066 0.80 Vec3.unitY 1.5

    /// Der Kamm: ein halbes Zahnrad auf der Mittellinie, wie bei der Rad-Raubwanze.
    let private crest pen =
        let teeth = 8
        let c = v 0.0 0.26 -1.44
        let point a r = v 0.0 (c.Y + 0.92 * r * sin a) (c.Z - r * cos a)
        let a0, a1 = rad 22.0, rad 146.0
        let steps = teeth * 4
        let rim i =
            let phase = i % 4
            // Zahn: steil hoch, kurzer Kopf, steil hinunter.
            0.82 - (if phase = 0 || phase = 3 then 0.115 else 0.0), mix a0 a1 (float i / float steps)
        for side in sides do
            for i in 0 .. steps - 1 do
                let r0, b0 = rim i
                let r1, b1 = rim (i + 1)
                let low0, low1 = point b0 0.30, point b1 0.30
                let mid0, mid1 = point b0 0.56, point b1 0.56
                let top0, top1 = point b0 r0, point b1 r1
                let off w = v (side * w) 0.0 0.0
                quad pen (low0 + off 0.115) (low1 + off 0.115) (mid1 + off 0.075) (mid0 + off 0.075) (shell (if i % 4 < 2 then 1.7 else 1.0) mid0) (off 1.0)
                quad pen (mid0 + off 0.075) (mid1 + off 0.075) (top1 + off 0.036) (top0 + off 0.036) (if i % 4 = 1 || i % 4 = 2 then straw 1.05 top0 else rust 1.1 top0) (off 1.0)
        for i in 0 .. steps - 1 do
            let r0, b0 = rim i
            let r1, b1 = rim (i + 1)
            let p, q = point b0 r0, point b1 r1
            let w = v 0.036 0.0 0.0
            quad pen (p - w) (p + w) (q + w) (q - w) (straw 1.15 p) (p + q - c * 2.0)
        // Zwischen den Zahnwurzeln glimmt der Saft.
        for side in sides do
            for i in 0 .. teeth - 2 do
                let a = mix a0 a1 ((float i + 1.0) / float teeth)
                let p = point a 0.545
                let t = v 0.0 (cos a) (sin a)
                let o = v 0.0 (sin a) (-(cos a))
                let x = v (side * 0.086) 0.0 0.0
                quad pen (p + x - t * 0.034 - o * 0.060) (p + x + t * 0.034 - o * 0.060) (p + x + t * 0.018 + o * 0.075) (p + x - t * 0.018 + o * 0.075) (gall 1.0 0.35) (v side 0.0 0.0)

    // ---------------------------------------------------------------------------------
    //  Klingen
    // ---------------------------------------------------------------------------------

    /// Querschnitt von der Außenkante über den Rücken zur Innenkante und unten zurück.
    let private section =
        [| 1.00, 0.00; 0.80, 0.42; 0.77, 0.47; 0.34, 0.95; -0.24, 0.92; -0.84, 0.34; -0.87, 0.28; -1.00, -0.04
           -0.40, -0.74; 0.62, -0.56 |]

    /// Panzerplatte eines Glieds von t0 bis t1, das Ende weitet sich über das nächste Gelenk.
    let private plate pen arm t0 t1 steps lip widen (paint: float -> Vec3 -> MeshColor) =
        let n = section.Length
        let ts = Array.init (steps + 1) (fun k -> if k = steps then 1.0 elif k = steps - 1 then lip + 0.012 else lip * float k / float (steps - 2))
        let spots = ts |> Array.map (fun s -> stationOf arm (mix t0 t1 s))
        let grid =
            Array.init (steps + 1) (fun k ->
                let t = mix t0 t1 ts.[k]
                let p, out, up = spots.[k]
                let puff = 1.0 + widen * smooth 0.55 1.0 ts.[k] - (if k = 0 || k = steps then 0.10 else 0.0)
                Array.init (n + 1) (fun j -> (let a, b = section.[j % n] in p + out * (a * arm.Wide t * puff) + up * (b * arm.Deep t * puff))))
        let tones =
            grid |> Array.mapi (fun k ring ->
                ring |> Array.mapi (fun j p ->
                    let j = j % n
                    if k >= steps - 1 || j <= 1 then straw 1.0 p
                    elif j = 6 || j = 7 then straw 0.7 p
                    elif j >= 8 then shell 0.80 p
                    else paint (if j = 3 || j = 4 then 1.50 else 1.15) p))
        round pen (fun () ->
            sheet pen grid tones (fun k _ m -> (let a, _, _ = spots.[k] in let c, _, _ = spots.[k + 1] in m - (a + c) * 0.5))
            for k, dir in [ 0, -1.0; steps, 1.0 ] do
                let a, _, _ = spots.[0]
                let c, _, _ = spots.[steps]
                for j in 1 .. n - 2 do tri pen grid.[k].[0] grid.[k].[j] grid.[k].[j + 1] iron iron iron ((c - a) * dir))

    let private joint pen arm t0 t1 k =
        limb pen 9 2 (fun t -> arm.Path (mix t0 t1 t)) Vec3.unitY (fun _ -> arm.Wide t0 * k, arm.Deep t0 * k) (fun t j _ -> if t > 0.3 && t < 0.7 then gall 1.0 0.45 elif j % 2 = 0 then gunmetal else iron) false false

    /// Fangarm: dicker Schenkel, vorgepfeilte Sense und an der Innenseite klebrige Polster.
    let private forearm pen =
        limb pen 10 4 (Vec3.lerp (v 0.46 -0.12 -1.12) (thigh 0.06)) Vec3.unitY (fun t -> (let r = 0.235 - 0.040 * t in r, r * 0.80))
            (fun t k _ -> if t > 0.6 && t < 0.9 then gall 0.95 0.4 elif k % 3 = 0 then burnished else gunmetal) true true
        plate pen femur 0.04 0.33 5 0.90 0.08 shell
        joint pen femur 0.32 0.37 0.80
        plate pen femur 0.35 0.68 5 0.92 0.06 rust
        joint pen femur 0.67 0.71 0.78
        plate pen femur 0.70 0.98 5 0.92 0.05 shell
        // Dornenreihe auf der Innenkante des Schenkels, dort hält sie die Beute fest.
        for j in 0 .. 2 do
            let t = 0.50 + 0.15 * float j
            let p, out, up = stationOf femur t
            let root = p - out * (thighWide t * 0.95)
            horn pen [| root + out * 0.04; root - out * 0.09; root - out * 0.18 + up * 0.02; root - out * 0.26 + up * 0.05 |] 0.056 0.85 up 1.5
        // Kniegelenk.
        limb pen 10 3 (fun t -> Vec3.lerp (thigh 0.95) (claw 0.08) t) Vec3.unitY (fun _ -> 0.160, 0.135) (fun t k _ -> if t > 0.3 && t < 0.7 then gall 1.1 0.4 elif k % 2 = 0 then gunmetal else iron) true true
        plate pen tibia 0.03 0.50 6 0.93 0.05 shell
        joint pen tibia 0.49 0.54 0.75
        plate pen tibia 0.52 0.998 6 0.62 0.0 shell
        // Schneide aus Saft auf dem Rücken der Sense.
        for t0, t1 in [ 0.10, 0.44; 0.57, 0.86 ] do
            seam pen (fun t -> let t = mix t0 t1 t in let p, out, up = stationOf tibia t in p + out * (0.10 * clawWide t) + up * (0.945 * clawDeep t + 0.004), up) 6
                (fun t -> 0.030 * (0.30 + 0.70 * sin (Math.PI * t))) (fun t -> gall (1.15 - 0.3 * t) 0.4)
        // Klebpolster an der Innenseite: So bleibt hängen, was er berührt.
        for j in 0 .. 2 do
            let t = 0.16 + 0.22 * float j
            let p, out, up = stationOf tibia t
            let q = p - out * (clawWide t * 1.00)
            let along = Vec3.normalize (tibia.Path (min 1.0 (t + 0.01)) - tibia.Path t)
            dome pen 8 3 (q + out * 0.02) (along * 0.150) (up * 0.055) (-out * 0.070) (fun i _ _ -> gall (1.02 + 0.20 * float i) 0.45)
        // Kolben zwischen Rumpf und Schenkel.
        let p, out, up = stationOf femur 0.30
        rod pen 6 (v 0.72 -0.30 -1.02) (Vec3.lerp (v 0.72 -0.30 -1.02) (p - up * 0.12) 0.60) 0.050 gunmetal
        rod pen 5 (Vec3.lerp (v 0.72 -0.30 -1.02) (p - up * 0.12) 0.55) (p - up * 0.08) 0.030 burnished

    /// Heckklinge: gestreifte Steuerfläche, nach außen und unten gestellt.
    let private stabiliser pen =
        limb pen 10 3 (Vec3.lerp (v 0.66 -0.26 -0.12) (vane 0.05)) Vec3.unitY (fun t -> (let r = 0.170 - 0.030 * t in r, r * 0.72))
            (fun t k _ -> if t > 0.55 && t < 0.9 then gall 0.95 0.4 elif k % 3 = 0 then burnished else gunmetal) true true
        plate pen fin 0.03 0.27 4 0.88 0.08 shell
        plate pen fin 0.25 0.42 4 0.88 0.06 rust
        joint pen fin 0.41 0.455 0.80
        plate pen fin 0.44 0.62 4 0.90 0.05 shell
        plate pen fin 0.60 0.78 4 0.90 0.05 rust
        plate pen fin 0.76 0.998 5 0.60 0.0 shell

    // ---------------------------------------------------------------------------------
    //  Halbdecken: vorn ledrig und gestreift, hinten häutig mit Adern
    // ---------------------------------------------------------------------------------

    /// Blech von Menschenschiffen, als Flicken in den Flügel eingesetzt.
    let private white = MeshColor.rgb 0.420 0.425 0.420
    let private grey = MeshColor.rgb 0.190 0.200 0.215
    let private orange = MeshColor.rgb 0.560 0.190 0.030

    let private wingBreaks = [| 0.02; 0.20; 0.38; 0.56; 0.72 |]

    let private halfDeck pen =
        let lift = fun _ _ -> wingLift
        for i in 0 .. wingBreaks.Length - 2 do
            let u = wingBreaks.[i], wingBreaks.[i + 1] + 0.012
            // Backbord wie Steuerbord sitzt je eine Platte aus fremder Bordwand.
            let stolen = pen.Side < 0.0 && i = 2 || pen.Side > 0.0 && i = 1
            panel pen 5 5 0.06 0.045 wing u (-1.0, 0.16) lift 0.085 (fun k p -> shell (1.5 * k) p)
            panel pen 5 5 0.06 0.060 wing u (0.17, 1.0) (fun _ w -> wingLift + 0.022 * w) 0.095
                (fun k p -> if stolen then (if pen.Side < 0.0 then white else grey) elif i % 2 = 1 then rust (1.35 * k) p else shell (1.35 * k) p)
            if stolen then
                let at a c = let p, n = wing (mix wingBreaks.[i] wingBreaks.[i + 1] a) (mix 0.17 1.0 c) in p + n * (wingLift + 0.022 * c + 0.008), n
                for k in 0 .. 2 do
                    let a = 0.16 + 0.24 * float k
                    let (p0, n), (p1, _), (p2, _), (p3, _) = at a 0.14, at (a + 0.10) 0.84, at (a + 0.22) 0.84, at (a + 0.12) 0.14
                    quad pen p0 p1 p2 p3 orange n
        // Häutiger Teil: rauchig, mit glimmenden Adern bis zum Rand.
        carapace pen (framed 6 0.04) (across 6 0.05) (fun u w -> wing (mix 0.715 0.998 u) (w * (1.0 - 0.10 * u))) (fun _ _ -> 0.018) 0.050
            (fun i j p -> if i = 0 || i = 6 || j = 0 || j = 6 then straw 0.7 p else smoke 1.6 p)
        for w0, w1 in [ -0.66, -0.50; -0.22, -0.14; 0.22, 0.24; 0.62, 0.58 ] do
            seam pen (fun t -> let p, n = wing (mix 0.735 0.975 t) (mix w0 w1 t) in p + n * 0.024, n) 6 (fun t -> 0.013 * (1.1 - 0.6 * t)) (fun t -> gall (0.95 - 0.6 * t) 0.3)
        // Naht zwischen Innen- und Außenfeld.
        seam pen (fun t -> let p, n = wing (mix 0.03 0.70 t) 0.165 in p + n * 0.030, n) 14 (fun t -> 0.026 * (0.4 + 0.6 * sin (Math.PI * t))) (fun t -> gall (1.15 - 0.2 * t) 0.35)
        // Unterseite mit Holmen.
        let nu, nw = 10, 4
        let grid = Array.init (nu + 1) (fun i -> Array.init (nw + 1) (fun j -> let u = mix 0.02 0.99 (float i / float nu) in let p, n = wing u (mix -0.97 0.97 (float j / float nw) * (1.0 - 0.10 * smooth 0.7 1.0 u)) in p - n * 0.045))
        sheet pen grid (grid |> Array.mapi (fun i row -> row |> Array.map (fun p -> if i % 2 = 0 then shell 1.1 p else rust 0.7 p))) (fun _ _ _ -> -Vec3.unitY)
        for w in [ -0.45; 0.45 ] do
            limb pen 5 5 (fun t -> let p, n = wing (mix 0.0 0.80 t) (w * (1.0 - 0.3 * t)) in p - n * 0.060) Vec3.unitY (fun t -> (let r = mix 0.060 0.018 t in r, r)) (fun t k _ -> if k % 2 = 0 then gunmetal else iron) true true
        // Gelenk am Halsschild.
        limb pen 10 3 (Vec3.lerp (v 0.70 0.16 -0.80) (fst (wing 0.03 0.0))) Vec3.unitY (fun t -> (let r = 0.180 - 0.050 * t in r, r * 0.8))
            (fun t k _ -> if t > 0.5 && t < 0.9 then gall 1.0 0.4 elif k % 2 = 0 then gunmetal else iron) true true

    // ---------------------------------------------------------------------------------
    //  Beute: Menschen in Lebensgröße, als Schatten vor dem leuchtenden Mageninhalt
    // ---------------------------------------------------------------------------------

    /// Haltung in Metern: x längs des Schiffs, y nach unten. Kopf, Rumpf, zwei Arme, zwei Beine.
    type private Pose = { Head: float * float; Crown: float * float; Trunk: (float * float)[]; Limbs: ((float * float)[] * float * float)[] }

    /// Drückt beide Hände gegen die Magenwand.
    let private pressing =
        { Head = (0.00, -0.49); Crown = (0.02, -0.73); Trunk = [| 0.0, -0.50; 0.0, -0.32; 0.01, -0.06; 0.0, 0.14 |]
          Limbs =
            [| [| 0.15, -0.38; 0.27, -0.56; 0.21, -0.86 |], 0.050, 0.040
               [| -0.15, -0.38; -0.28, -0.50; -0.25, -0.80 |], 0.050, 0.040
               [| 0.08, 0.10; 0.19, 0.42; 0.12, 0.80 |], 0.078, 0.042
               [| -0.08, 0.10; -0.15, 0.46; -0.22, 0.82 |], 0.078, 0.042 |] }
    /// Schlaff: Ein Arm treibt nach oben, der Kopf hängt.
    let private limp =
        { Head = (0.02, -0.47); Crown = (0.11, -0.69); Trunk = [| 0.0, -0.48; -0.01, -0.30; -0.03, -0.02; 0.0, 0.18 |]
          Limbs =
            [| [| 0.15, -0.34; 0.27, -0.06; 0.24, 0.22 |], 0.050, 0.040
               [| -0.15, -0.36; -0.27, -0.58; -0.18, -0.86 |], 0.050, 0.040
               [| 0.07, 0.14; 0.20, 0.46; 0.10, 0.80 |], 0.078, 0.042
               [| -0.07, 0.14; -0.12, 0.50; -0.24, 0.80 |], 0.078, 0.042 |] }
    /// Kauert in der Heckblase, Hände und Knie an der Haut.
    let private trapped =
        { Head = (0.00, -0.17); Crown = (0.00, -0.41); Trunk = [| 0.0, -0.18; 0.0, -0.03; 0.0, 0.14; 0.0, 0.27 |]
          Limbs =
            [| [| 0.15, -0.07; 0.36, 0.02; 0.42, -0.27 |], 0.050, 0.046
               [| -0.15, -0.07; -0.38, -0.02; -0.35, -0.32 |], 0.050, 0.046
               [| 0.09, 0.24; 0.40, 0.12; 0.30, 0.43 |], 0.074, 0.044
               [| -0.09, 0.24; -0.42, 0.16; -0.27, 0.45 |], 0.074, 0.044 |] }

    let private bodyShade = MeshColor.rgb 0.020 0.010 0.006
    let private bodyRim = MeshColor.rgb 0.110 0.045 0.014

    /// Mensch dicht unter der Haut. `wall x y` nennt Punkt und Normale der Wand, x und y in Metern.
    let private victim pen (wall: float -> float -> Vec3 * Vec3) flip size pose =
        let spot depth (x, y) = let p, n = wall (x * size * flip) (y * size) in p + n * depth
        let normal (x, y) = snd (wall (x * size * flip) (y * size))
        // Dem Betrachter zugewandt schwarz, am Rand schimmert das Licht durch die Haut.
        let trunk = spline (pose.Trunk |> Array.map (spot -0.050))
        limb pen 6 6 trunk (normal pose.Trunk.[1])
            (fun t -> (let r = curve [| 0.0, 0.075; 0.14, 0.110; 0.24, 0.180; 0.48, 0.155; 0.70, 0.125; 0.88, 0.145; 1.0, 0.09 |] t * size in r, r * 0.50))
            (fun _ k _ -> if k = 0 || k = 3 then bodyRim else bodyShade) true true
        limb pen 7 5 (Vec3.lerp (spot -0.045 pose.Head) (spot -0.035 pose.Crown)) (normal pose.Head)
            (fun t -> (let r = curve [| 0.0, 0.070; 0.20, 0.090; 0.55, 0.112; 0.85, 0.084; 1.0, 0.020 |] t * size in r, r * 0.80)) (fun _ _ _ -> bodyShade) true true
        for pts, r0, r1 in pose.Limbs do
            limb pen 5 4 (spline (pts |> Array.map (spot -0.040))) (normal pts.[1])
                (fun t -> (let r = mix r0 r1 t * size * (if t > 0.86 then 1.25 else 1.0) in r, r * 0.80))
                (fun _ k _ -> if k = 0 || k = 2 then bodyRim else bodyShade) true true

    /// Panzerplatten zwischen Rücken und Rippen, Fenster, Rippen und Bauch.
    let private stomach pen =
        for side in sides do
            let pen = { pen with Side = side }
            // Fenster: das leuchtende Innere liegt tiefer als die Rippen.
            for i in 0 .. ribs.Length - 2 do
                let z0, z1 = ribs.[i], ribs.[i + 1]
                let nu, nw = 5, 8
                let at a c = (let angle = mix (ribTop * 0.8) ribEnd c in let p, n = gut (mix z0 z1 a + slant angle) angle in p - n * 0.115)
                let grid = Array.init (nu + 1) (fun a -> Array.init (nw + 1) (fun c -> at (float a / float nu) (float c / float nw)))
                let tones =
                    grid |> Array.mapi (fun a row ->
                        row |> Array.mapi (fun c _ ->
                            let x, y = 2.0 * float a / float nu - 1.0, 2.0 * float c / float nw - 1.0
                            let k = clamp01 (1.0 - 0.75 * x * x) * clamp01 (1.0 - 0.80 * y * y)
                            broth k (0.55 + 0.45 * k)))
                round pen (fun () -> sheet pen grid tones (fun _ _ m -> v m.X m.Y 0.0))
            // Rippen mit hellem Grat, oben jeweils ein Dorn nach hinten.
            for i, z in Array.indexed ribs do
                let half = if i = 0 then 0.090 else 0.066 - 0.004 * float i
                let nw = 9
                carapace pen [| 0.0; 0.30; 0.50; 0.70; 1.0 |] (framed nw 0.03) (fun u c -> (let angle = mix ribTop ribEnd c in gut (z + slant angle + half * (2.0 * u - 1.0) * (1.0 - 0.35 * c)) angle))
                    (fun u c -> 0.030 + 0.040 * sin (Math.PI * u)) 0.150
                    (fun a c p -> if a = 2 then straw 1.15 p elif c <= 1 || c >= nw - 1 then straw 0.8 p else shell 1.5 p)
            // Vordere Flanke unter Turm und Flügelwurzel.
            scute pen 5 8 (fun u w -> gut (mix -0.54 0.60 u + slant (mix 0.0 (rad 118.0) (0.5 + 0.5 * w)) * u) (mix (rad 24.0) (rad 118.0) (0.5 + 0.5 * w))) (fun u _ -> 0.030 + 0.02 * u) 0.060 (fun u w -> 1.35)
            // Zwei Treibstoffleitungen aus dem Sack in die Gondel.
            for z, r in [ 1.90, 0.055; 2.16, 0.045 ] do
                let p, n = gut z (rad 112.0)
                limb pen 7 5 (spline [| p - n * 0.05; p + n * 0.16; v 1.36 -0.36 (z + 0.10); v 1.46 -0.42 (z + 0.16) |]) Vec3.unitY (fun _ -> r, r) (fun t k _ -> if int (t * 5.0 + 0.5) % 2 = 0 then gall 0.9 0.6 else sinew 1.3) true true
        // Rückgrat: Platten schieben sich nach hinten übereinander, jede endet in einem Dorn.
        let backs = [| 0.60; 1.12; 1.71; 2.31; 3.00 |]
        for i in 0 .. backs.Length - 2 do
            let nu, nw = 5, 6
            let at u w = gut (mix backs.[i] (backs.[i + 1] + 0.05) u) (rad (mix 20.0 16.0 u) * w)
            carapace pen (framed nu 0.07) (across nw 0.05) at (fun u _ -> 0.036 + 0.018 * u) 0.120
                (fun a c p -> if a >= nu - 1 then straw 1.1 p elif c <= 1 || c >= nw - 1 then straw 0.8 p else shell 1.6 p)
            if i > 0 && i < 4 then
                for side in sides do
                    let p, n = gut (backs.[i + 1] - 0.10) (rad 11.0)
                    let size = 0.15 - 0.012 * float i
                    horn { pen with Side = side } [| p; p + n * (0.7 * size) + v 0.0 0.0 (0.3 * size); p + n * (1.1 * size) + v 0.0 0.0 size; p + n * (1.15 * size) + v 0.0 0.0 (1.9 * size) |] 0.050 0.80 Vec3.unitX 1.5
        // Bauch: pralle Platten, der rostrote Streifen läuft über jede zweite.
        let lows = [| -0.52; 0.56; 1.14; 1.74; 2.32; 2.84 |]
        for i in 0 .. lows.Length - 2 do
            let at u w = (let a = Math.PI + w * (Math.PI - ribEnd + 0.03) in gut (mix lows.[i] (lows.[i + 1] - 0.03) u + slant ribEnd * (if i = 0 then u else 1.0)) a)
            let nu, nw = 5, 7
            carapace pen (framed nu 0.07) (across nw 0.05) at (fun u w -> 0.030 + 0.035 * sin (Math.PI * u) * (1.0 - 0.6 * w * w)) 0.130
                (fun a c p -> if a >= nu - 1 || c <= 1 || c >= nw - 1 then straw 0.85 p elif i % 2 = 1 then rust 1.0 p else shell 1.3 p)

    /// Wer in welchem Fenster treibt: Fenster, Winkel, Haltung, Spiegelung, Größe.
    let private prey pen =
        let crew =
            if pen.Side < 0.0 then [ 1, 64.0, limp, 1.0, 0.88; 2, 62.0, pressing, -1.0, 0.90; 3, 62.0, limp, -1.0, 0.82 ]
            else [ 1, 64.0, pressing, 1.0, 0.88; 2, 62.0, limp, 1.0, 0.90; 3, 62.0, pressing, 1.0, 0.82 ]
        for i, angle, pose, flip, size in crew do
            let z0 = 0.5 * (ribs.[i] + ribs.[i + 1])
            let wall x y = (let a = rad angle + y / (0.80 * gutHalf z0) in gut (z0 + x + slant a) a)
            victim pen wall flip size pose

    /// Die Heckblase zwischen vier Krallen. Wer darin steckt, schaut dem Verfolger entgegen.
    let private lantern pen =
        let rings, n = 5, 18
        let at i k =
            let r, a = 0.98 * sin (Math.PI * 0.5 * float i / float rings), tau * float (k % n) / float n
            let p, normal = bubble (0.84 * r * sin a) (-0.50 * r * cos a)
            p - normal * 0.10
        let grid = Array.init (rings + 1) (fun i -> Array.init (n + 1) (at i))
        let tones = Array.init (rings + 1) (fun i -> (let t = 1.0 - 0.80 * Math.Pow(float i / float rings, 2.0) in Array.create (n + 1) (broth t (0.55 + 0.45 * t))))
        round pen (fun () -> sheet pen grid tones (fun _ _ m -> m - v 0.0 0.135 2.6))
        // Haut zwischen Blase und letzter Rippe.
        let hem' = Array.init (n + 1) (fun k -> (let a = tau * float (k % n) / float n in let p, normal = gut (3.00 + slant (if a > Math.PI then tau - a else a)) a in p - normal * 0.03))
        round pen (fun () ->
            sheet pen [| grid.[rings]; hem' |] [| Array.create (n + 1) (broth 0.10 0.55); Array.init (n + 1) (fun k -> flesh (if k % 2 = 0 then 1.4 else 0.8)) |] (fun _ _ m -> v m.X (m.Y - 0.14) 0.6))
        victim pen bubble 1.0 1.0 trapped
        // Gespreizte Finger an beiden Händen.
        for pts, _, _ in [ trapped.Limbs.[0]; trapped.Limbs.[1] ] do
            let x, y = pts.[2]
            let side = float (sign x)
            for turn, long' in [ -62.0, 0.085; -24.0, 0.120; -4.0, 0.130; 15.0, 0.122; 34.0, 0.105 ] do
                let on r = let p, normal = bubble (x + side * r * sin (rad turn)) (y - r * cos (rad turn)) in p - normal * 0.025
                rod pen 4 (on 0.02) (on long') 0.014 bodyShade
        for side in sides do
            for angle, reach in [ 58.0, 0.62; 128.0, 0.52 ] do
                let on r lift = (let a = rad angle in let p, normal = bubble (0.84 * r * sin a) (-0.50 * r * cos a) in p + normal * lift)
                horn { pen with Side = side } [| on 1.0 0.00 + v 0.0 0.0 -0.10; on 0.96 0.07; on (mix 0.96 reach 0.5) 0.09; on reach 0.03 |] 0.062 0.80 Vec3.unitZ 1.6

    /// Drehkranz auf dem Rückenschildchen: eben, zum Rand in den Panzer gezogen.
    let private seat pen =
        let mount = ShipHardpoints.vrakTurret
        let y = mount.Y - 0.48
        let n, flat = 28, 0.532
        let brink k = 0.640 + (if k % 2 = 0 then 0.0 else 0.022)
        let at r height k = (let a = tau * float (k % n) / float n in v (cos a * r) height (mount.Z + sin a * r))
        let sunk r k = (let p = at r y k in if p.Z < -0.57 then (collar (p.X / neckHalf p.Z) p.Z).Y else (let c = min 1.0 (abs p.X / gutHalf p.Z) in let mid = mix (gutLow p.Z) (gutTop p.Z) 0.48 in mid + (gutTop p.Z - mid) * sqrt (1.0 - c * c)))
        for k in 0 .. n - 1 do
            let p, q = at 0.300 y k, at 0.300 y (k + 1)
            tri pen (v 0.0 y mount.Z) p q (shell 0.9 p) (shell 1.2 p) (shell 1.2 q) Vec3.unitY
            if k % 4 <> 3 then
                quad pen (at 0.190 (y + 0.005) k) (at 0.190 (y + 0.005) (k + 1)) (at 0.245 (y + 0.005) (k + 1)) (at 0.245 (y + 0.005) k) (gall 1.25 0.15) Vec3.unitY
        round pen (fun () ->
            let grid =
                [| Array.init (n + 1) (at 0.300 y); Array.init (n + 1) (at 0.322 (y + 0.007)); Array.init (n + 1) (at 0.350 y)
                   Array.init (n + 1) (at flat y)
                   Array.init (n + 1) (fun k -> at (mix flat (brink k) 0.5) (mix y (sunk (brink k) k + 0.04) 0.40) k)
                   Array.init (n + 1) (fun k -> at (brink k) (min (y - 0.010) (sunk (brink k) k + 0.045)) k)
                   Array.init (n + 1) (fun k -> at (brink k + 0.01) (min (y - 0.03) (sunk (brink k) k - 0.060)) k) |]
            let tones =
                grid |> Array.mapi (fun i ring ->
                    ring |> Array.mapi (fun k p ->
                        let rib = if k % 2 = 0 then 1.3 else 0.70
                        if i = 1 then hem 0.90 p elif i <= 3 then shell (0.9 + 0.3 * rib) p elif i = 6 then dark elif i = 5 then straw 0.95 p
                        else shell (1.2 * rib) p))
            sheet pen grid tones (fun i _ m -> (if i <= 2 then Vec3.zero else v m.X 0.0 (m.Z - mount.Z)) + Vec3.unitY * (if i = 5 then -0.2 else 0.7)))

    // ---------------------------------------------------------------------------------
    //  Triebwerke und Beschläge
    // ---------------------------------------------------------------------------------

    /// Triebwerksgondel an einem kurzen Pylon neben dem Magen.
    let private engine pen (exit: Vec3) r length =
        let k = r / 0.30
        let n = if k > 0.8 then 14 else 12
        let at dz = v exit.X exit.Y (exit.Z + dz * k)
        if k < 0.8 then
            turned pen n exit [| for dz, w in [| -length, 0.110; -0.94, 0.300; -0.84, 0.272; -0.70, 0.272; -0.68, 0.334; -0.22, 0.330; 0.0, 0.30 |] do yield dz * k, w * k |]
                (fun i -> if i = 2 then gall 1.15 0.45 elif i = 0 then iron elif i = 5 then gunmetal else burnished) false
        else
          turned pen n exit
            [| for dz, w in [| -length, 0.110; -length + 0.06, 0.200; -1.06, 0.300; -0.98, 0.300; -0.96, 0.272; -0.86, 0.272; -0.84, 0.318; -0.50, 0.334; -0.48, 0.300; -0.40, 0.300; -0.38, 0.340; -0.24, 0.336; -0.22, 0.312; 0.0, 0.30 |] do yield dz * k, w * k |]
            (fun i -> if i = 4 || i = 8 then gall 1.15 0.45 elif i <= 1 || i = 11 then iron elif i = 2 || i = 6 || i = 12 then gunmetal else burnished) false
        // Glühender Einlauf vorn.
        disc pen 14 (at -length) (0.095 * k) (gall 1.05 0.5) -Vec3.unitZ
        if k > 0.8 then
            for i in 0 .. 5 do
                let a = tau * (float i + 0.5) / 6.0
                let out, side = v (cos a) (sin a) 0.0, v -(sin a) (cos a) 0.0
                block pen (at -0.12 + out * (0.318 * k)) (side * (0.080 * k)) (out * 0.012) (Vec3.unitZ * (0.095 * k)) (if i % 2 = 0 then gunmetal else burnished)
                if i % 2 = 0 then block pen (at -0.67 + out * (0.328 * k)) (side * (0.080 * k)) (out * 0.012) (Vec3.unitZ * (0.130 * k)) burnished
        turned pen n exit [| 0.0, r; 0.0, r * 0.91 |] (fun _ -> iron) false
        bell pen n exit [| 0.0, r * 0.91; -0.27 * r, r * 0.86; -0.60 * r, r * 0.74; -1.0 * r, r * 0.60 |] (v 0.42 0.52 0.03) (v 1.10 1.18 0.40)
        // Pylon.
        let z0 = exit.Z - 0.82 * k
        let root = v (0.80 * gutHalf z0 * (if k > 0.8 then 1.0 else 0.4)) (exit.Y + 0.10 * k) z0
        let reach = Vec3.lerp root (v exit.X exit.Y z0) 0.5
        block pen reach ((v exit.X exit.Y z0 - root) * 0.5) (v 0.0 (0.075 * k) 0.0) (v 0.0 0.0 (0.24 * k)) gunmetal

    /// Angeschraubte Kennzeichen der Menschen: Positionslichter und Bremsdüsen.
    let private fittings (b: MeshBuilder) (parts: RoundParts) =
        for lamp, color in [ hull.PortLight, MeshColor.glow 1.0 0.10 0.04 0.95; hull.StarboardLight, MeshColor.glow 0.08 0.95 0.40 0.90 ] do
            b.Box(lamp - v 0.0 0.020 0.0, v 0.034 0.024 0.056, iron)
            b.Box(lamp, v 0.020 0.013 0.040, color)
        b.Box(hull.Beacon - v 0.0 0.028 0.0, v 0.034 0.028 0.034, iron)
        b.Box(hull.Beacon + v 0.0 0.010 0.0, v 0.020 0.014 0.020, MeshColor.glow 0.86 0.90 0.95 0.90)
        for nozzle in hull.Retros do PlayerKit.retro b parts PlayerKit.classI nozzle gunmetal

    let private build () =
        let b, parts = MeshBuilder(), RoundParts()
        let middle = { B = b; Parts = parts; Side = 1.0; Coat = coat }
        skull middle
        socket middle
        thorax middle
        crest middle
        stomach middle
        lantern middle
        seat middle
        for side in sides do
            let pen = { middle with Side = side }
            eye pen
            brow pen
            antenna pen
            gunMount pen
            shoulders pen
            forearm pen
            stabiliser pen
            halfDeck pen
            prey pen
            for i in [ 1; 3 ] do
                let exit, r = ShipHardpoints.vrakDrives.[i]
                engine pen exit r (if i = 1 then 1.42 else 1.20)
            // Zeichen der Schen auf den Flügeln.
            write pen (fun x y -> let p, n = wing (0.11 + 0.055 * y) (-0.42 + 0.26 * x) in p + n * (wingLift + 0.004), n) 0.0085 (if side < 0.0 then rune else seal)
            for z in [ -0.86; -0.38 ] do rod pen 7 (v 0.27 -0.36 (z - 0.04)) (v 0.33 -0.612 z) 0.034 gunmetal
        fittings b parts
        // Registermarke eines Menschenschiffs, das nicht mehr heimkam. Sie steht auf seinem Blech.
        let mark u w = let p, n = wing u w in v -p.X p.Y p.Z + v -n.X n.Y n.Z * (wingLift + 0.024)
        PlayerKit.sinMark b (mark 0.405 0.24) (mark 0.535 0.24) (mark 0.535 0.40) (mark 0.405 0.40) (v 0.0 -2.0 1.6) 0.010
        let torpedo = hull.TorpedoMounts |> Array.map (PlayerKit.torpedoPlate b PlayerKit.classI)
        let flares = hull.FlareMounts |> Array.map (fun m -> PlayerKit.flareCassette b PlayerKit.classI m 0.10)
        b, parts, { Torpedo = torpedo; Flare = flares }

    /// Rumpf und Vertexbereiche seiner Montageplatten.
    let mounted () : MeshData * LauncherPlates =
        let b, parts, plates = build ()
        PlayerNormals.finish parts (b.Build()) |> XenoLight.bake, plates

    let model () : MeshData = fst (mounted ())

    // ---------------------------------------------------------------------------------
    //  Rüssel, Speichel, Harz und Rettungskapsel
    // ---------------------------------------------------------------------------------

    let private loose build =
        let b, parts = MeshBuilder(), RoundParts()
        build { B = b; Parts = parts; Side = 1.0; Coat = coat }
        PlayerNormals.finish parts (b.Build())

    /// Rüssel: Gelenk im Ursprung, Spitze bei -Z, Länge 1. Drei Glieder und eine Stahlspitze.
    let rostrum () : MeshData =
        loose (fun pen ->
            let segment a c r0 r1 paint =
                limb pen 12 6 (fun t -> v 0.0 (0.012 * sin (Math.PI * t)) -(mix a c t)) Vec3.unitY
                    (fun t -> (let r = mix r0 r1 t * (0.90 + 0.22 * sin (Math.PI * min 1.0 (t * 1.1))) in r, r * 0.88))
                    (fun t k p -> if t > 0.90 then straw 1.0 p elif k = 2 || k = 3 then gall 0.95 0.50 else paint 1.5 p) true true
            segment -0.03 0.34 0.110 0.092 shell
            segment 0.31 0.62 0.084 0.066 rust
            segment 0.59 0.86 0.060 0.040 shell
            for z in [ 0.325; 0.605 ] do
                limb pen 12 1 (fun t -> v 0.0 0.0 -(z - 0.02 + 0.04 * t)) Vec3.unitY (fun _ -> 0.074, 0.070) (flat (gall 1.1 0.5)) true true
            limb pen 9 4 (fun t -> v 0.0 0.0 -(mix 0.84 1.0 t)) Vec3.unitY (fun t -> (let r = mix 0.034 0.004 t in r, r)) (fun t k _ -> if k % 3 = 0 then gall 1.3 0.3 else burnished) true false
            // Zwei Leitungen auf der Oberseite pumpen ab, was in den Tanks der Beute ist.
            for x in sides do
                limb pen 6 8 (spline [| v (x * 0.055) 0.080 0.0; v (x * 0.050) 0.092 -0.22; v (x * 0.040) 0.066 -0.46; v (x * 0.024) 0.040 -0.70 |]) Vec3.unitY (fun t -> (let r = mix 0.022 0.012 t in r, r))
                    (fun t k _ -> if int (t * 8.0 + 0.5) % 2 = 0 then sinew 2.0 else sinew 1.1) true true)

    /// Klumpen aus Speichel, Halbmesser 1, etwas gestreckt mit einem Tropfen am Heck.
    let gob () : MeshData =
        loose (fun pen ->
            limb pen 10 9 (fun t -> v 0.0 0.0 (mix -1.0 1.9 t)) Vec3.unitY
                (fun t -> (let r = curve [| 0.0, 0.05; 0.10, 0.52; 0.30, 0.96; 0.50, 0.80; 0.74, 0.34; 0.88, 0.24; 1.0, 0.04 |] t in r, r))
                (fun t k _ -> gall ((1.25 - 0.55 * t) * (if k % 2 = 0 then 1.1 else 0.85)) 0.6) true true)

    /// Harzklumpen mit Halbmesser 1: verklebt die Kapseln auf dem Rücken und das aufgebrochene Cockpit.
    let resin () : MeshData =
        loose (fun pen ->
            for x, y, z, r in [ 0.0, 0.0, 0.0, 0.72; 0.46, -0.06, 0.22, 0.46; -0.40, 0.04, 0.34, 0.44; 0.10, 0.10, -0.52, 0.42; -0.30, -0.12, -0.34, 0.40 ] do
                for up in [ 1.0; -1.0 ] do
                    dome pen 10 4 (v x y z) (v r 0.0 0.0) (v 0.0 0.0 r) (v 0.0 (0.62 * r * up) 0.0) (fun i _ p -> amber (0.45 + 0.20 * float i + 0.25 * hash p.X p.Y p.Z)))

    /// Außenhaut der Kapsel: Punkt und Normale bei `z`, der Winkel zählt von oben.
    let private podHalf = curve [| -1.30, 0.30; -1.25, 0.58; -1.10, 0.85; -0.94, 0.95; -0.55, 1.0; 0.50, 1.0; 0.80, 0.98; 0.96, 0.94; 1.08, 0.86 |]
    let private podSkin z angle =
        let f = podHalf z
        let square x = float (sign x) * Math.Pow(abs x, 0.78)
        v (0.56 * f * square (sin angle)) (0.47 * f * square (cos angle)) z, Vec3.normalize (v (sin angle / 0.56) (cos angle / 0.47) 0.0)

    /// Rettungskapsel eines Jägers, 2,4 Einheiten lang, Kopfende bei -Z. Sie ist geschlossen, nur ein
    /// Bullauge aus Milchglas leuchtet. Die Lebenserhaltung läuft, der Antrieb ist herausgerissen.
    let pod () : MeshData =
        loose (fun pen ->
            let black = MeshColor.rgb 0.030 0.032 0.036
            let n = 24
            let at z k = fst (podSkin z (tau * float ((k % n + n) % n) / float n))
            // Schale: Stationen mit der Farbe bis zur nächsten.
            let stations =
                [| -1.30, grey; -1.25, white; -1.10, black; -1.075, white; -0.94, white; -0.55, white; -0.15, white; 0.25, white; 0.46, black
                   0.49, white; 0.56, orange; 0.78, black; 0.80, white; 0.96, grey; 1.08, iron |]
            round pen (fun () ->
                for i in 0 .. stations.Length - 2 do
                    let z0, color = stations.[i]
                    let z1 = fst stations.[i + 1]
                    for k in -12 .. 11 do
                        let low = k < -8 || k > 7
                        let color =
                            if low && color = white then grey
                            // Warnstreifen über dem Heck.
                            elif z0 = 0.80 && (k + 12) % 4 < 2 then black
                            else color
                        let mid = snd (podSkin (0.5 * (z0 + z1)) (tau * (float k + 0.5) / float n))
                        quad pen (at z0 k) (at z0 (k + 1)) (at z1 (k + 1)) (at z1 k) color (mid + v 0.0 0.0 (if i < 3 then -0.5 else 0.0)))
            for k in 0 .. n - 1 do tri pen (v 0.0 0.0 -1.325) (at -1.30 k) (at -1.30 (k + 1)) grey grey grey (v 0.0 0.0 -1.0)
            // Luke: ein aufgesetzter Deckel mit dunkler Fuge, Scharnieren und Hebel.
            let lid z0 z1 half lift color =
                carapace pen (stops 6) (stops 8 |> Array.map (fun x -> 2.0 * x - 1.0)) (fun u w -> podSkin (mix z0 z1 u) (rad (half * w))) (fun _ _ -> lift) 0.050 (fun i j _ -> if i = 0 || i = 6 || j = 0 || j = 8 then black else color)
            lid -0.90 0.40 46.0 0.030 black
            lid -0.86 0.36 43.0 0.048 white
            for z in [ -0.58; 0.10 ] do
                let p, m = podSkin z (rad -47.0)
                block pen (p + m * 0.045) (Vec3.normalize (Vec3.cross m Vec3.unitZ) * 0.055) (m * 0.020) (v 0.0 0.0 0.085) gunmetal
            let grip z angle lift = let p, m = podSkin z (rad angle) in p + m * lift
            limb pen 6 6 (spline [| grip -0.22 27.0 0.05; grip -0.18 27.0 0.105; grip 0.06 27.0 0.105; grip 0.10 27.0 0.05 |]) Vec3.unitY (fun _ -> 0.017, 0.017) (flat orange) true true
            for z in [ 0.20; 0.27 ] do
                for a in 0 .. 3 do quad pen (grip z (-24.0 + 9.0 * float a) 0.052) (grip z (-18.0 + 9.0 * float a) 0.052) (grip (z + 0.035) (-18.0 + 9.0 * float a) 0.052) (grip (z + 0.035) (-24.0 + 9.0 * float a) 0.052) black Vec3.unitY
            // Bullauge.
            dome pen 14 2 (grip -0.62 0.0 0.045) (v 0.128 0.0 0.0) (v 0.0 0.0 0.128) (v 0.0 0.030 0.0) (fun _ _ _ -> iron)
            dome pen 14 3 (grip -0.62 0.0 0.058) (v 0.094 0.0 0.0) (v 0.0 0.0 0.094) (v 0.0 0.032 0.0) (fun ring _ _ -> (let k = 0.60 + 0.16 * float ring in MeshColor.glow (0.55 * k) (0.76 * k) (0.86 * k) 0.75))

            // Kufen, Griffe und das Gerät der Lebenserhaltung mit neuen Schläuchen und grüner Lampe.
            for s in sides do
                block pen (v (0.36 * s) -0.44 -0.02) (v 0.045 0.0 0.0) (v 0.0 0.050 0.0) (v 0.0 0.0 0.86) iron
                for z in [ -0.70; 0.62 ] do block pen (v (0.36 * s) -0.44 z) (v 0.060 0.0 0.0) (v 0.0 0.065 0.0) (v 0.0 0.0 0.05) burnished
                limb pen 6 6 (spline [| v (0.54 * s) 0.10 -0.62; v (0.61 * s) 0.12 -0.54; v (0.61 * s) 0.12 -0.26; v (0.54 * s) 0.10 -0.18 |]) Vec3.unitY (fun _ -> 0.014, 0.014) (flat orange) true true
            block pen (v 0.52 0.06 0.24) (v 0.075 0.0 0.0) (v 0.0 0.125 0.0) (v 0.0 0.0 0.20) gunmetal
            block pen (v 0.602 0.10 0.17) (v 0.008 0.0 0.0) (v 0.0 0.045 0.0) (v 0.0 0.0 0.07) (MeshColor.glow 0.10 0.95 0.34 1.0)
            for z in [ 0.06; 0.18; 0.30 ] do
                limb pen 6 9 (spline [| v 0.54 0.16 (z + 0.06); v 0.62 0.26 (z + 0.02); v 0.50 0.40 (z + 0.05); v 0.36 0.385 (z + 0.08) |]) Vec3.unitZ (fun _ -> 0.021, 0.021) (fun t _ _ -> if int (t * 9.0 + 0.5) % 3 = 0 then burnished else black) true true
            // Peilsender auf dem Rücken.
            block pen (v 0.0 0.475 0.67) (v 0.055 0.0 0.0) (v 0.0 0.022 0.0) (v 0.0 0.0 0.055) iron
            dome pen 8 3 (v 0.0 0.495 0.67) (v 0.036 0.0 0.0) (v 0.0 0.0 0.036) (v 0.0 0.045 0.0) (fun _ _ _ -> MeshColor.glow 1.0 0.16 0.04 0.9)

            // Heck: Der Antrieb ist weg. Ein schwarzes Loch, verbogene Halter und lose Leitungen.
            turned pen 16 (v 0.0 0.0 0.0) [| 1.08, 0.40; 1.075, 0.33; 0.86, 0.29 |] (fun i -> if i = 0 then iron else black) true
            disc pen 16 (v 0.0 0.0 0.87) 0.30 black Vec3.unitZ
            for k in 0 .. n - 1 do
                let inner k = v (0.39 * sin (tau * float k / float n)) (0.39 * cos (tau * float k / float n)) 1.075
                quad pen (at 1.08 k) (at 1.08 (k + 1)) (inner (k + 1)) (inner k) iron Vec3.unitZ
            for angle, bend, long' in [ 40.0, 0.10, 0.26; 135.0, -0.06, 0.13; 222.0, 0.14, 0.21; 318.0, -0.12, 0.30 ] do
                let c, sn = cos (rad angle), sin (rad angle)
                limb pen 5 5 (spline [| v (0.31 * c) (0.31 * sn) 0.98; v (0.32 * c) (0.32 * sn) (1.10 + 0.4 * long'); v ((0.32 + bend) * c) ((0.32 + bend) * sn) (1.10 + long') |]) Vec3.unitX (fun t -> 0.040 - 0.018 * t, 0.018) (fun t _ _ -> if t > 0.85 then burnished else gunmetal) true true
            for x, y0, dx, dy, long', color in [ -0.10, 0.08, -0.12, -0.20, 0.34, orange; 0.04, -0.06, 0.10, -0.26, 0.42, black; 0.13, 0.10, 0.20, -0.02, 0.27, white; -0.03, 0.14, -0.04, 0.16, 0.22, black ] do
                limb pen 5 8 (spline [| v x y0 0.90; v (x + 0.2 * dx) (y0 + 0.05) (1.02 + 0.3 * long'); v (x + 0.7 * dx) (y0 + 0.4 * dy) (1.04 + 0.8 * long'); v (x + dx) (y0 + dy) (1.02 + long') |]) Vec3.unitX (fun _ -> 0.015, 0.015) (fun t _ _ -> if t > 0.94 then burnished else color) true true)

    /// Was über eine festgeklebte Kapsel wächst, in ihren Maßen: Harz und Stränge von unten herauf.
    let graft () : MeshData =
        loose (fun pen ->
            let on z angle lift = let p, m = podSkin z (rad angle) in p + m * lift
            for s in sides do
                for z, shift, top in [ -0.98, 0.16, 46.0; -0.62, -0.12, 20.0; -0.20, 0.18, 34.0; 0.18, -0.10, 14.0; 0.58, 0.14, 12.0; 0.90, -0.12, 34.0 ] do
                    let long' = spline [| on z (168.0 * s) 0.03; on (z + 0.3 * shift) (122.0 * s) 0.045; on (z + shift) (84.0 * s) 0.035; on (z + 0.6 * shift) (mix 84.0 top 0.6 * s) 0.050; on (z + 1.3 * shift) (top * s) 0.050 |]
                    limb pen 7 14 long' Vec3.unitZ (fun t -> (let r = mix 0.085 0.010 (Math.Pow(t, 0.7)) * (1.0 + 0.16 * sin (t * 23.0 + z * 9.0)) in r, r * 0.62))
                        (fun t k p -> if k = 1 || k = 2 then amber (0.55 + 0.5 * hash p.X p.Y p.Z) else sinew (1.9 - 0.7 * t)) true true
                // Harzwulst an der Kufe.
                for z, r in [ -0.72, 0.21; -0.28, 0.16; 0.20, 0.23; 0.70, 0.18 ] do
                    dome pen 9 4 (v (0.44 * s) -0.40 z) (v r 0.0 0.0) (v 0.0 0.0 (1.25 * r)) (v (0.35 * r * s) (0.95 * r) 0.0) (fun i _ p -> amber (0.40 + 0.18 * float i + 0.25 * hash p.X p.Y p.Z)))
