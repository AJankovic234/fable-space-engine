namespace SpaceEngine

// =====================================================================================
//  NeshMesh.fs  -  XENO-MJ "Nesh-Arakath", die Netzwerferin (Schen-Technologie)
//
//  Eine Spinne als Jäger: Bug mit acht Augen unter einem Visier, dahinter der flache Tropfen des
//  Hinterleibs. Die acht Beine liegen als gepanzerte Klingen in der Flugebene, zwei Paare
//  schwingen nach vorn und zwei nach hinten. Auf jedem Knie sitzt ein Dornenwerfer, die
//  Triebwerke hängen als Gondeln am Hinterleib. Dorn, Netz, Kokon und Faden sind eigene
//  Modelle, weil sie das Schiff verlassen.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X. Maße in Metern.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module NeshMesh =
    open XenoKit

    // ---------------------------------------------------------------------------------
    //  Leib: zwei Drehkörper mit eigener Rücken-, Bauch- und Flankenlinie.
    //  Winkel 0 = Rücken, 90° = Flanke, 180° = Bauch.
    // ---------------------------------------------------------------------------------

    type private Body = { Top: float -> float; Low: float -> float; Half: float -> float; Level: float }

    let private front =
        { Top = curve [| -2.18, 0.10; -2.02, 0.27; -1.74, 0.38; -1.30, 0.435; -0.70, 0.455; -0.20, 0.36; 0.15, 0.19; 0.40, 0.14 |]
          Low = curve [| -2.18, -0.10; -2.02, -0.22; -1.60, -0.32; -0.90, -0.38; -0.30, -0.32; 0.15, -0.15; 0.40, -0.08 |]
          Half = curve [| -2.18, 0.24; -2.02, 0.44; -1.72, 0.58; -1.25, 0.67; -0.65, 0.74; -0.20, 0.62; 0.15, 0.32; 0.40, 0.22 |]
          Level = 0.36 }

    let private rear =
        { Top = curve [| 0.24, 0.13; 0.42, 0.39; 0.80, 0.63; 1.35, 0.735; 1.85, 0.69; 2.35, 0.53; 2.75, 0.35; 3.05, 0.17 |]
          Low = curve [| 0.24, -0.06; 0.42, -0.22; 0.80, -0.36; 1.35, -0.42; 1.85, -0.38; 2.35, -0.26; 2.75, -0.12; 3.05, -0.03 |]
          Half = curve [| 0.24, 0.15; 0.42, 0.42; 0.80, 0.77; 1.30, 0.97; 1.80, 0.93; 2.30, 0.70; 2.70, 0.43; 3.05, 0.16 |]
          Level = 0.42 }

    let private spot body z angle =
        let top, low = body.Top z, body.Low z
        let mid = mix low top body.Level
        let c = cos angle
        v (body.Half z * sin angle) (mid + c * (if c >= 0.0 then top - mid else mid - low)) z

    /// Haut an einer Stelle: Punkt und Normale nach außen.
    let private skin body (z: float) (angle: float) =
        let p = spot body z angle
        let along = spot body (z + 0.01) angle - spot body (z - 0.01) angle
        let across = spot body z (angle + 0.01) - spot body z (angle - 0.01)
        p, Vec3.normalize (Vec3.cross along across)

    /// Rückenhaut über einem Punkt der Draufsicht.
    let private above body x z =
        let s = max -0.98 (min 0.98 (x / body.Half z))
        skin body z (asin s)

    /// Wölbung der Rückenplatte des Hinterleibs über der Haut: flache Gruben an den Muskelansätzen.
    let private pits = [| 0.62, 1.22; 0.24, 0.66; 0.58, 1.90; 0.20, 2.24 |]
    let private swell (p: Vec3) =
        let mutable h = 0.030
        for x, z in pits do h <- h - 0.030 * bump 0.0 0.085 (sqrt ((abs p.X - x) ** 2.0 + (p.Z - z) ** 2.0))
        h

    let private deck x z lift = let p, _ = above rear x z in v x (p.Y + 0.030 + lift) z

    // ---------------------------------------------------------------------------------
    //  Anbaupunkte
    // ---------------------------------------------------------------------------------

    /// Mittellinien der Beine von vorn nach hinten: Hüfte, Knie, Spitze.
    let private booms =
        [| [| v 0.48 -0.04 -1.52; v 0.94 0.08 -1.88; v 1.34 0.13 -2.34; v 1.52 0.07 -2.92; v 1.45 -0.08 -3.50; v 1.10 -0.27 -4.02 |]
           [| v 0.58 -0.02 -1.14; v 1.34 0.16 -1.34; v 2.08 0.25 -1.74; v 2.58 0.18 -2.34; v 2.75 0.02 -3.00; v 2.58 -0.18 -3.62 |]
           [| v 0.60 -0.02 -0.70; v 1.50 0.26 -0.56; v 2.38 0.42 -0.18; v 2.96 0.35 0.52; v 3.15 0.15 1.36; v 2.98 -0.10 2.20 |]
           [| v 0.50 -0.02 -0.30; v 1.10 0.22 0.06; v 1.66 0.36 0.54; v 2.08 0.29 1.24; v 2.24 0.09 2.04; v 2.06 -0.16 2.86 |] |]
        |> Array.map spline

    /// Halbe Breite und halbe Dicke einer Klinge.
    let private chord = curve [| 0.0, 0.140; 0.14, 0.210; 0.34, 0.245; 0.44, 0.225; 0.62, 0.190; 0.82, 0.115; 1.0, 0.012 |]
    let private depth = curve [| 0.0, 0.095; 0.14, 0.105; 0.36, 0.110; 0.46, 0.088; 0.70, 0.056; 0.88, 0.034; 1.0, 0.007 |]

    /// Mitte, Außenkante und Oberseite eines Beins an der Stelle t.
    let private stationOf i t =
        let path: float -> Vec3 = booms.[i]
        let axis = Vec3.normalize (path (min 1.0 (t + 0.01)) - path (max 0.0 (t - 0.01)))
        let out = Vec3.normalize (Vec3.cross axis Vec3.unitY) * (if i < 2 then 1.0 else -1.0)
        let up = Vec3.normalize (Vec3.cross (Vec3.cross axis Vec3.unitY) axis)
        path t, out, up

    let private pairOf (p: Vec3) = [| v -p.X p.Y p.Z; p |]
    let private lamp = let p, out, up = stationOf 2 0.60 in p + out * (0.45 * chord 0.60) + up * (depth 0.60 + 0.012)

    let private launcher (x: float) = PlayerKit.mount (v x -0.590 -0.86) (v 0.0 0.0 -1.0) (v 0.0 -1.0 0.0) (PlayerKit.torpedoSpace PlayerKit.classI)
    let private flare (x: float) =
        PlayerKit.mount (v x -0.470 1.10) (v (0.40 * float (sign x)) -0.40 0.82) (v (float (sign x)) -1.0 0.0) (PlayerKit.flareSpace PlayerKit.classI)

    let hull : PlayerHull =
        { Engines = ShipHardpoints.neshDrives
          PortLight = v -lamp.X lamp.Y lamp.Z
          StarboardLight = lamp
          Beacon = deck 0.0 2.52 0.050
          Retros = pairOf (v 0.30 -0.405 -1.60)
          Shield = pairOf (deck 0.42 0.92 0.006)
          Armour = pairOf (deck 0.42 1.52 0.006)
          Relay = deck 0.0 1.36 0.006
          TorpedoMounts = [| launcher -0.31; launcher 0.31 |]
          FlareMounts = [| flare -0.460; flare 0.460 |] }

    /// Länge des ruhenden Dorns in seiner Scheide und Halbmesser des gespannten Netzes.
    let thornRest = 0.62
    let netRest = 1.42

    // ---------------------------------------------------------------------------------
    //  Farben: Schwarz mit Schieferglanz, elfenbeinhelle Panzerkanten, weißblaue Seide
    // ---------------------------------------------------------------------------------

    let private pitch = v 0.011 0.012 0.018
    let private slate = v 0.046 0.053 0.076

    let private grown (p: Vec3) =
        let n = noise (p * 2.1 + v 5.0 2.0 9.0)
        let m = noise (p * 6.5 + v 1.0 8.0 4.0)
        Vec3.lerp pitch slate (0.50 * smooth 0.38 0.80 n + 0.22 * smooth 0.55 0.90 m)

    let private silk k unrest = MeshColor.plasma (0.56 * k) (0.86 * k) (1.30 * k) unrest
    let private lens k = MeshColor.glass (0.40 * k) (0.74 * k) (1.15 * k) 0.88
    let private flesh shade = MeshColor.rubber (0.052 * shade) (0.052 * shade) (0.070 * shade)
    let private coat = XenoKit.coat grown (v 0.400 0.430 0.490) (silk 0.95 0.20)
    let private shell = coat.Shell
    let private hem = coat.Hem

    /// Elfenbeinhelle Panzerkante.
    let private rim shade (p: Vec3) =
        let c = v 0.500 0.490 0.455 * (shade * (0.80 + 0.36 * noise (p * 5.3)))
        MeshColor.chitin c.X c.Y c.Z

    /// Stufen einer Platte mit scharf begrenztem Rand: Die Kante endet zwischen Stufe 1 und 2.
    let private framed n edge =
        Array.init (n + 1) (fun i ->
            if i = 0 then 0.0
            elif i = n then 1.0
            elif i = 1 then edge
            elif i = n - 1 then 1.0 - edge
            else mix (edge + 0.006) (0.994 - edge) (float (i - 2) / float (n - 4)))

    /// Seidenfaden als flaches Band auf einer Haut.
    let private thread pen (at: float -> Vec3 * Vec3) steps (width: float -> float) (tone: float -> MeshColor) =
        for k in 0 .. steps - 1 do
            let t0, t1 = float k / float steps, float (k + 1) / float steps
            let p, n = at t0
            let q, m = at t1
            let p1, _ = at (min 1.0 (t0 + 0.02))
            let p0, _ = at (max 0.0 (t0 - 0.02))
            let q1, _ = at (min 1.0 (t1 + 0.02))
            let q0, _ = at (max 0.0 (t1 - 0.02))
            let a = Vec3.normalize (Vec3.cross (p1 - p0) n) * width t0
            let c = Vec3.normalize (Vec3.cross (q1 - q0) m) * width t1
            tri pen (p - a) (p + a) (q + c) (tone t0) (tone t0) (tone t1) n
            tri pen (p - a) (q + c) (q - c) (tone t0) (tone t1) (tone t1) n

    // ---------------------------------------------------------------------------------
    //  Vorderleib
    // ---------------------------------------------------------------------------------

    /// Gewebe unter dem Panzer, beide Leiber und der schmale Stiel dazwischen.
    let private core pen =
        let tube body z0 z1 steps n sink (tone: int -> int -> MeshColor) =
            let z i = mix z0 z1 (float i / float steps)
            let grid = Array.init (steps + 1) (fun i -> Array.init (n + 1) (fun k -> (let p, out = skin body (z i) (tau * float (k % n) / float n) in p - out * sink)))
            let tones = grid |> Array.mapi (fun i ring -> ring |> Array.mapi (fun k _ -> tone i k))
            round pen (fun () ->
                sheet pen grid tones (fun i _ m -> m - v 0.0 (mix (body.Low (z i)) (body.Top (z i)) body.Level) ((z i + z (i + 1)) * 0.5))
                for i, dir in [ 0, -Vec3.unitZ; steps, Vec3.unitZ ] do
                    for k in 1 .. n - 2 do tri pen grid.[i].[0] grid.[i].[k] grid.[i].[k + 1] tones.[i].[0] tones.[i].[k] tones.[i].[k + 1] dir)
        tube front -2.17 0.38 10 14 0.012 (fun i k -> flesh (if (i + k) % 2 = 0 then 1.15 else 0.60))
        tube rear 0.26 2.83 12 16 0.010 (fun i k -> flesh (if (i + k) % 2 = 0 then 1.10 else 0.62))
        // Drei Ringe um den Stiel, dazwischen glimmt die Seide.
        for i in 0 .. 2 do
            let z = 0.150 + 0.085 * float i
            limb pen 14 1 (fun t -> v 0.0 0.030 (z + 0.045 * t)) Vec3.unitY (fun _ -> 0.255 - 0.022 * float i, 0.190 - 0.014 * float i) (fun _ k p -> if k % 2 = 0 then hem 0.8 p else shell 1.0 p) true true
        limb pen 14 1 (fun t -> v 0.0 0.030 (mix 0.13 0.40 t)) Vec3.unitY (fun _ -> 0.205, 0.152) (flat (silk 0.75 0.5)) false false

    /// Rückenschild des Vorderleibs. Von der Mitte laufen Furchen zu den Beinen.
    let private shield pen =
        let furrows = [| -58.0; -18.0; 20.0; 56.0 |]
        let hollow (p: Vec3) =
            let dx, dz = abs p.X, p.Z + 0.72
            let r = sqrt (dx * dx + dz * dz)
            let a = atan2 dz (max 0.001 dx) * 180.0 / Math.PI
            let mutable g = 0.0
            for f in furrows do g <- max g (bump f (7.0 + 3.0 / max 0.3 r) a)
            g * smooth 0.50 0.62 r * (1.0 - smooth 0.86 1.04 r)
        let nu, nw = 20, 24
        let at u w = skin front (mix -2.10 0.10 u) (rad (w * 98.0))
        carapace pen (framed nu 0.036) (framed nw 0.040 |> Array.map (fun x -> 2.0 * x - 1.0)) at
            (fun u w -> (let p, _ = at u w in 0.034 - 0.030 * hollow p)) 0.060
            (fun i j p ->
                let g = hollow p
                if i >= nu - 1 || j <= 1 || j >= nw - 1 then rim 1.0 p
                elif g > 0.55 then shell 0.35 p
                else shell (1.45 - 0.85 * g) p)
        // In den Furchen zu den Hüften liegt Seide.
        for f in [| -18.0; 20.0 |] do
            let at t =
                let r = mix 0.66 0.92 t
                let x, z = r * cos (rad f), -0.72 + r * sin (rad f)
                let p, n = above front (min x (0.985 * front.Half z)) z
                p + n * 0.016, n
            for side in sides do thread { pen with Side = side } at 4 (fun t -> 0.012 * (1.0 - 0.5 * t)) (fun _ -> silk 0.9 0.35)

    /// Mandelförmige Linse in dunkler Fassung, außen um `slant` Grad angehoben.
    let private eye pen (c: Vec3) (n: Vec3) r slant bright =
        let count = if r > 0.1 then 14 else 10
        let level = Vec3.normalize (Vec3.cross n Vec3.unitY)
        let side = level * cos (rad slant) + Vec3.cross level n * sin (rad slant)
        let up = Vec3.cross side n
        let ring rho lift k = (let a = tau * float (k % count) / float count in c + (side * (1.22 * cos a) + up * (0.62 * sin a)) * (r * rho) + n * (r * lift))
        let levels = [| 1.34, -0.55; 1.30, 0.10; 1.10, 0.18; 0.98, 0.14; 0.88, 0.28; 0.64, 0.44; 0.34, 0.54 |]
        let grid = levels |> Array.map (fun (rho, lift) -> Array.init (count + 1) (ring rho lift))
        let tones =
            [| iron; gunmetal; iron; lens (0.14 * bright); lens (0.32 * bright); lens (0.62 * bright); lens (1.00 * bright) |]
            |> Array.map (fun tone -> Array.create (count + 1) tone)
        round pen (fun () ->
            sheet pen grid tones (fun i _ m -> (m - c) + n * (if i = 2 then r else 0.0))
            for k in 0 .. count - 1 do
                tri pen (c + n * (r * 0.58)) (ring 0.34 0.54 k) (ring 0.34 0.54 (k + 1)) (lens (1.25 * bright)) (lens (1.00 * bright)) (lens (1.00 * bright)) n)

    let private eyes pen =
        for x, y, z, r, bright in [ 0.158, 0.052, -2.215, 0.112, 1.10; 0.386, 0.110, -2.080, 0.086, 1.00
                                    0.565, 0.170, -1.850, 0.064, 0.95 ] do
            let c = v x y z
            let n = Vec3.normalize (v (x * 0.75) (0.02 + 0.5 * max 0.0 (y - 0.10)) (z + 1.30))
            eye pen c n r 24.0 bright

    /// Visier über den Augen: ein vorgezogener Schild, dessen Kante innen tief sitzt.
    let private visor pen =
        let reach x = 0.62 * x
        let at u w =
            let x = reach w
            let z0, z1 = -2.375 + 0.95 * x * x + 0.05 * bump 0.0 0.05 x, -1.42 + 0.35 * x * x
            let z = mix z0 z1 u
            let base' = (fst (above front (min 0.96 (abs x / front.Half (max -2.0 z)) * front.Half (max -2.0 z)) (max -2.0 z))).Y
            let lip = 0.112 + 0.31 * abs x
            let y = mix lip (base' + 0.045) (smooth 0.0 0.62 u)
            v x (max y (if u > 0.30 then base' + 0.045 else y)) z, Vec3.normalize (v (0.9 * x) 1.0 (-0.55 * (1.0 - u)))
        let nu, nw = 9, 22
        carapace pen (framed nu 0.10) (framed nw 0.035 |> Array.map (fun x -> 2.0 * x - 1.0)) at
            (fun u w -> 0.020 + 0.016 * bump 0.0 0.10 w * (1.0 - u)) 0.050
            (fun i j p -> if i <= 1 || j <= 1 || j >= nw - 1 then rim 1.05 p else shell 1.35 p)

    let private crown pen =
        // Die kleinen Scheitelaugen sitzen im Visier.
        for x, z, r in [ 0.225, -1.86, 0.050; 0.400, -1.70, 0.040 ] do
            let p, n = above front x z
            eye pen (p + v 0.0 0.065 0.0) (Vec3.normalize (n + v 0.0 0.2 -0.55)) r 16.0 0.95

    /// Kiefer als Bugzangen und daneben die Lafetten der Zusatzgeschütze.
    let private jaws pen =
        let jaw = spline [| v 0.150 -0.07 -1.98; v 0.185 -0.15 -2.24; v 0.200 -0.22 -2.52; v 0.180 -0.27 -2.76 |]
        limb pen 9 6 jaw Vec3.unitY (fun t -> (let r = curve [| 0.0, 0.110; 0.35, 0.128; 0.75, 0.100; 1.0, 0.064 |] t in r, r * 0.82))
            (fun t k p -> if t > 0.84 then rim 1.0 p else shell (1.30 - 0.3 * t) p) true true
        horn pen [| v 0.180 -0.27 -2.74; v 0.165 -0.30 -2.94; v 0.120 -0.33 -3.12; v 0.045 -0.35 -3.24 |] 0.052 0.80 Vec3.unitY 1.6
        thread pen (fun t -> (let p = spline [| v 0.150 -0.262 -2.80; v 0.128 -0.292 -2.96; v 0.086 -0.322 -3.10 |] t in p, Vec3.unitY)) 5 (fun t -> 0.012 * (1.0 - 0.7 * t)) (fun _ -> silk 1.3 0.4)
        // Lafette: Panzerschulter, dahinter das Metall des Werfers.
        let gun = ShipHardpoints.neshGunRight
        limb pen 10 5 (spline [| v 0.36 -0.20 -1.46; v 0.50 -0.27 -1.70; v gun.X gun.Y -1.96 |]) Vec3.unitY
            (fun t -> (let r = mix 0.130 0.108 t * (0.90 + 0.18 * sin (Math.PI * t)) in r, r * 0.92))
            (fun t k p -> if t > 0.82 then rim 0.9 p else shell 1.25 p) true true
        turned pen 12 gun
            [| 0.72, 0.070; 0.70, 0.098; 0.52, 0.104; 0.50, 0.086; 0.44, 0.086; 0.42, 0.108; 0.24, 0.112; 0.20, 0.090; 0.05, 0.084; 0.0, 0.076; 0.0, 0.054; 0.08, 0.042 |]
            (fun i -> if i = 3 then silk 1.05 0.35 elif i = 1 || i = 5 then gunmetal elif i = 7 then burnished elif i = 10 then silk 0.9 0.2 else iron) false
        disc pen 12 (gun + v 0.0 0.0 0.075) 0.046 (silk 1.2 0.2) -Vec3.unitZ

    /// Brustplatte und Rippen zwischen den Hüften.
    let private sternum pen =
        let at u w = skin front (mix -1.62 -0.10 u) (rad (180.0 - w * 46.0))
        scute pen 7 8 at (fun u w -> 0.030 + 0.020 * (1.0 - w * w) * sin (Math.PI * u)) 0.050 (fun u w -> 1.0 - 0.25 * abs w)

    // ---------------------------------------------------------------------------------
    //  Beine
    // ---------------------------------------------------------------------------------

    /// Querschnitt einer Klinge von der Außenkante über den Rücken zur Innenkante und unten zurück.
    /// Kante und Saum liegen eng beieinander, damit die Zierleiste scharf begrenzt bleibt.
    let private section =
        [| 1.00, 0.00; 0.80, 0.42; 0.77, 0.47; 0.34, 0.95; -0.24, 0.92; -0.84, 0.34; -0.87, 0.28; -1.00, -0.04
           -0.40, -0.74; 0.62, -0.56 |]

    /// Panzerplatte eines Beins von t0 bis t1. `flare` weitet ihr Ende über das nächste Gelenk.
    let private plate pen i t0 t1 steps lip flare (shade: float -> float) =
        let n = section.Length
        let ts = Array.init (steps + 1) (fun k -> if k = steps then 1.0 elif k = steps - 1 then lip + 0.012 else lip * float k / float (steps - 2))
        let spots = ts |> Array.map (fun s -> stationOf i (mix t0 t1 s))
        let grid =
            Array.init (steps + 1) (fun k ->
                let t = mix t0 t1 ts.[k]
                let p, out, up = spots.[k]
                let puff = 1.0 + flare * smooth 0.55 1.0 ts.[k] - (if k = 0 || k = steps then 0.10 else 0.0)
                Array.init (n + 1) (fun j -> (let a, b = section.[j % n] in p + out * (a * chord t * puff) + up * (b * depth t * puff))))
        let tones =
            grid |> Array.mapi (fun k ring ->
                ring |> Array.mapi (fun j p ->
                    let j = j % n
                    if k >= steps - 1 || j <= 1 then rim 1.0 p
                    elif j = 6 || j = 7 then rim 0.75 p
                    elif j >= 8 then shell (0.80 * shade ts.[k]) p
                    else shell ((if j = 3 || j = 4 then 1.50 else 1.20) * shade ts.[k]) p))
        round pen (fun () ->
            sheet pen grid tones (fun k _ m -> (let a, _, _ = spots.[k] in let c, _, _ = spots.[k + 1] in m - (a + c) * 0.5))
            for k, dir in [ 0, -1.0; steps, 1.0 ] do
                let a, _, _ = spots.[0]
                let c, _, _ = spots.[steps]
                for j in 1 .. n - 2 do tri pen grid.[k].[0] grid.[k].[j] grid.[k].[j + 1] iron iron iron ((c - a) * dir))

    let private leg pen i =
        let station = stationOf i
        let path t = let p, _, _ = station t in p
        // Hüfte: gelagert in Metall, davor ein Ring aus Seide.
        let start, out, _ = station 0.0
        let inner = v (start.X * 0.45) (start.Y - 0.02) (mix start.Z -0.80 0.18)
        limb pen 9 4 (Vec3.lerp inner (path 0.045)) Vec3.unitY (fun t -> (let r = 0.158 - 0.030 * t in r, r * 0.86))
            (fun t k _ -> if t > 0.6 && t < 0.9 then silk 0.95 0.4 elif k % 3 = 0 then burnished else gunmetal) true true
        // Schenkel aus zwei Platten, unten eine Kolbenstange zum Rumpf.
        plate pen i 0.030 0.205 5 0.88 0.10 (fun s -> 1.05 - 0.15 * s)
        plate pen i 0.190 0.385 6 0.90 0.06 (fun s -> 1.05 - 0.15 * s)
        let p, _, up = station 0.20
        let foot = v (0.80 * start.X) -0.24 (mix start.Z -0.85 0.10)
        rod pen 6 foot (Vec3.lerp foot (p - up * 0.08) 0.62) 0.034 gunmetal
        rod pen 5 (Vec3.lerp foot (p - up * 0.08) 0.55) (p - up * 0.06) 0.021 burnished
        // Kniegelenk: dunkles Metall zwischen den Platten, darauf der Dornenwerfer.
        limb pen 10 3 (fun t -> path (mix 0.365 0.455 t)) Vec3.unitY (fun t -> (let r = 0.115 + 0.020 * sin (Math.PI * t) in r * 1.15, r * 0.80))
            (fun t k _ -> if t > 0.5 && t < 0.8 then silk 1.05 0.4 elif k % 2 = 0 then gunmetal else iron) false false
        let muzzle = ShipHardpoints.neshThorns.[2 * i + 1]
        let knee, _, _ = station 0.41
        let cradle = v muzzle.X (muzzle.Y - 0.05) (muzzle.Z + 0.30)
        limb pen 8 2 (Vec3.lerp (knee + v 0.0 0.02 0.0) cradle) Vec3.unitZ (fun t -> (let r = mix 0.105 0.070 t in r * 0.62, r * 1.7))
            (fun _ _ p -> shell 1.2 p) true true
        turned pen 10 muzzle
            [| 0.66, 0.030; 0.60, 0.074; 0.38, 0.102; 0.34, 0.086; 0.27, 0.086; 0.26, 0.106; 0.06, 0.102; 0.0, 0.076; 0.0, 0.054; 0.08, 0.042 |]
            (fun k -> if k <= 1 then gunmetal elif k = 3 then silk 1.15 0.35 elif k = 5 then gunmetal elif k = 6 then burnished elif k = 8 then silk 0.95 0.3 else iron) false
        disc pen 10 (muzzle + v 0.0 0.0 0.075) 0.044 (silk 1.10 0.3) -Vec3.unitZ
        // Schiene und Klaue: zwei Klingen, dazwischen glüht das Gelenk.
        plate pen i 0.440 0.735 9 0.93 0.05 (fun s -> 1.05 - 0.10 * s)
        limb pen 6 1 (fun t -> path (mix 0.725 0.770 t)) Vec3.unitY (fun _ -> 0.085, 0.040) (flat (silk 1.15 0.4)) false false
        plate pen i 0.760 0.998 8 0.60 0.0 (fun s -> 1.0 - 0.15 * s)
        // Seidenader auf dem Rücken der Klinge und die leuchtende Spinnkante innen.
        let vein a c w bright =
            thread pen (fun t ->
                let t = mix a c t
                let p, out, up = station t
                p + out * (0.06 * chord t) + up * (0.945 * depth t + 0.004), up) 7 (fun t -> w * (0.35 + 0.65 * sin (Math.PI * t))) (fun t -> silk (bright * (1.15 - 0.35 * t)) 0.40)
        vein 0.075 0.185 0.013 0.85
        vein 0.480 0.710 0.019 1.10
        vein 0.785 0.890 0.013 1.00
        for j in 0 .. 6 do
            let t = 0.475 + 0.036 * float j
            let p, out, up = station t
            let q, _, _ = station (t + 0.026)
            let edge = -out * (chord t * 1.03)
            quad pen (p + edge + up * 0.012) (q + edge + up * 0.012) (q + edge - up * 0.022) (p + edge - up * 0.022) (silk 1.20 0.45) (-out)

    // ---------------------------------------------------------------------------------
    //  Hinterleib
    // ---------------------------------------------------------------------------------

    let private abdomen pen =
        // Rückenplatte in der Mitte, je drei Flankenplatten, dazwischen leuchtende Fugen.
        let nu, nw = 20, 20
        let at u w = skin rear (mix 0.34 2.98 u) (rad (w * 58.0))
        carapace pen (framed nu 0.030) (framed nw 0.050 |> Array.map (fun x -> 2.0 * x - 1.0)) at (fun u w -> swell (fst (at u w))) 0.045
            (fun i j p ->
                let pit = 1.0 - clamp01 ((swell p - 0.004) / 0.026)
                if i <= 1 || i >= nu - 1 || j <= 1 || j >= nw - 1 then rim 1.0 p else shell (1.30 - 0.80 * pit) p)
        for side in sides do
            let pen = { pen with Side = side }
            thread pen (fun t -> (let p, n = skin rear (mix 0.42 2.84 t) (rad 61.0) in p + n * 0.012, n)) 22 (fun t -> 0.020 * (0.45 + 0.55 * sin (Math.PI * t))) (fun t -> silk (1.05 - 0.25 * t) 0.35)
            for a, c in [ 0.36, 1.12; 1.09, 1.92; 1.89, 2.90 ] do
                // Jede Platte schiebt sich hinten über die nächste.
                scute pen 7 6 (fun u w -> skin rear (mix a c u + 0.05 * w) (rad (mix 64.0 132.0 ((w + 1.0) * 0.5)))) (fun u _ -> 0.026 + 0.022 * smooth 0.5 1.0 u) 0.045 (fun u w -> 1.25 - 0.20 * w)
        // Bauchplatte mit dem Stundenglas.
        let belly u w = skin rear (mix 0.62 2.62 u) (rad (180.0 - w * 40.0))
        scute pen 9 8 belly (fun u w -> 0.024 + 0.014 * (1.0 - w * w)) 0.040 (fun u _ -> 1.0 + 0.2 * u)
        let glass u w = let p, n = belly u w in p + n * (0.050 + 0.014 * (1.0 - w * w)), n
        let steps = 10
        for i in 0 .. steps - 1 do
            let wide t = 0.10 + 0.46 * abs (2.0 * t - 1.0)
            let t0, t1 = float i / float steps, float (i + 1) / float steps
            let u0, u1 = mix 0.26 0.74 t0, mix 0.26 0.74 t1
            for a, c in [ -1.0, 0.0; 0.0, 1.0 ] do
                let (p0, n), (p1, _), (p2, _), (p3, _) = glass u0 (a * wide t0), glass u0 (c * wide t0), glass u1 (c * wide t1), glass u1 (a * wide t1)
                quad pen p0 p1 p2 p3 (silk 0.95 0.35) n

    /// Radnetz auf dem Rücken: Speichen und durchhängende Fäden.
    let private emblem pen =
        let hub = 1.36
        let at a r =
            let x, z = r * cos a * 0.98, hub + r * sin a * (if sin a > 0.0 then 1.25 else 1.02)
            let p, n = above rear x z
            p + n * (swell p + 0.006), n
        let spokes = 12
        let reach k = 0.64 - 0.07 * float (k % 2)
        for k in 0 .. spokes - 1 do
            let a = tau * (float k + 0.5) / float spokes
            thread pen (fun t -> at a (mix 0.07 (reach k) t)) 9 (fun t -> 0.0125 * (1.0 - 0.55 * t)) (fun t -> silk (1.25 - 0.55 * t) 0.30)
        for i, r in Array.indexed [| 0.15; 0.25; 0.355; 0.465; 0.57 |] do
            for k in 0 .. spokes - 1 do
                let a0, a1 = tau * (float k + 0.5) / float spokes, tau * (float k + 1.5) / float spokes
                thread pen (fun t -> at (mix a0 a1 t) (r * (1.0 - 0.13 * sin (Math.PI * t)))) 4 (fun _ -> 0.0085) (fun _ -> silk (1.10 - 0.11 * float i) 0.30)

    /// Heckflossen: zwei nach hinten geschwungene Dornen je Seite.
    let private spikes pen =
        for z, angle, size in [ 1.98, 58.0, 0.62; 2.42, 62.0, 0.50 ] do
            let p, n = skin rear z (rad angle)
            let back = v 0.18 0.10 0.98
            horn pen [| p - n * 0.04 - back * 0.10; p + n * (size * 0.26) + back * (size * 0.18); p + n * (size * 0.44) + back * (size * 0.55); p + n * (size * 0.50) + back * size |] (0.17 * size) 0.42 (Vec3.cross n back) 1.35

    // ---------------------------------------------------------------------------------
    //  Triebwerke, Drehkranz, Beschläge
    // ---------------------------------------------------------------------------------

    /// Triebwerksgondeln an den Flanken, gebaut wie bei den anderen Jägern der Schen.
    let private engine pen =
        let exit, r = ShipHardpoints.neshDrives.[1]
        let at dz = v exit.X exit.Y (exit.Z + dz)
        limb pen 12 7 (spline [| v 0.52 -0.02 0.62; v 0.80 -0.06 0.92; at -1.16 |]) Vec3.unitY (fun t -> (let r = mix 0.215 0.170 t in r, r))
            (fun t k _ -> flesh ((if k % 2 = 0 then 1.15 else 0.55) * (if int (t * 7.0 + 0.5) % 2 = 0 then 1.0 else 0.6))) true false
        turned pen 18 exit
            [| -1.26, 0.150; -1.22, 0.215; -1.04, 0.272; -0.98, 0.272; -0.96, 0.246; -0.88, 0.246; -0.86, 0.284; -0.50, 0.296; -0.48, 0.268; -0.40, 0.268; -0.38, 0.300; -0.26, 0.298; -0.24, 0.276; 0.0, r |]
            (fun i -> if i = 4 || i = 8 then silk 1.15 0.45 elif i <= 1 || i = 11 then iron elif i = 2 || i = 6 || i = 12 then gunmetal else burnished) false
        for i in 0 .. 7 do
            let a = tau * (float i + 0.5) / 8.0
            let out, side = v (cos a) (sin a) 0.0, v -(sin a) (cos a) 0.0
            block pen (at -0.11 + out * 0.272) (side * 0.056) (out * 0.012) (Vec3.unitZ * 0.105) (if i % 2 = 0 then gunmetal else burnished)
            if i % 2 = 0 then block pen (at -0.68 + out * 0.288) (side * 0.062) (out * 0.012) (Vec3.unitZ * 0.130) burnished
        turned pen 18 exit [| 0.0, r; 0.0, r * 0.91 |] (fun _ -> iron) false
        bell pen 18 exit [| 0.0, r * 0.91; -0.08, r * 0.86; -0.18, r * 0.74; -0.30, r * 0.60 |] (v 0.10 0.36 0.90) (v 0.62 0.95 1.25)
        // Panzerrippe über der Gondel.
        horn pen [| v 0.92 0.16 0.96; v 1.12 0.22 1.36; v 1.24 0.17 1.84; v 1.28 0.06 2.40 |] 0.085 0.46 Vec3.unitY 1.25

    /// Spinnwarzen am Heckende: hier läuft die Seide der Netzfalle aus.
    let private spinneret pen =
        limb pen 12 4 (fun t -> v 0.0 (0.070 - 0.01 * t) (mix 2.96 3.14 t)) Vec3.unitY (fun t -> (let r = mix 0.150 0.120 t in r, r * 0.80))
            (fun t k _ -> if t > 0.4 && t < 0.8 then silk 1.1 0.4 elif k % 2 = 0 then gunmetal else iron) true true
        for x, y in [ -0.062, 0.095; 0.062, 0.095; 0.0, 0.010 ] do
            limb pen 8 4 (fun t -> v (x * (1.0 - 0.45 * t)) (mix y 0.06 (0.4 * t)) (mix 3.10 3.40 t)) Vec3.unitY (fun t -> (let r = mix 0.056 0.014 t in r, r))
                (fun t k p -> if t > 0.7 then silk 1.1 0.4 elif k % 2 = 0 then hem 1.1 p else shell 1.2 p) false true

    /// Drehkranz in der Mitte des Rückenschilds: eben, zum Rand in den Panzer gezogen.
    let private seat pen =
        let mount = ShipHardpoints.neshTurret
        let y = mount.Y - 0.48
        let n, flat = 28, 0.532
        let brink k = 0.640 + (if k % 2 = 0 then 0.0 else 0.022)
        let at r height k = (let a = tau * float (k % n) / float n in v (cos a * r) height (mount.Z + sin a * r))
        let sunk r k = (let p = at r y k in (fst (above front p.X p.Z)).Y)
        for k in 0 .. n - 1 do
            let p, q = at 0.300 y k, at 0.300 y (k + 1)
            tri pen (v 0.0 y mount.Z) p q (shell 0.9 p) (shell 1.2 p) (shell 1.2 q) Vec3.unitY
            if k % 4 <> 3 then
                quad pen (at 0.205 (y + 0.005) k) (at 0.205 (y + 0.005) (k + 1)) (at 0.226 (y + 0.005) (k + 1)) (at 0.226 (y + 0.005) k) (silk 0.75 0.15) Vec3.unitY
        round pen (fun () ->
            let grid =
                [| Array.init (n + 1) (at 0.300 y); Array.init (n + 1) (at 0.322 (y + 0.007)); Array.init (n + 1) (at 0.350 y)
                   Array.init (n + 1) (at flat y)
                   Array.init (n + 1) (fun k -> at (mix flat (brink k) 0.5) (mix y (sunk (brink k) k + 0.06) 0.35) k)
                   Array.init (n + 1) (fun k -> at (brink k) (min (y - 0.010) (sunk (brink k) k + 0.052)) k)
                   Array.init (n + 1) (fun k -> at (brink k + 0.01) (sunk (brink k) k - 0.060) k) |]
            let tones =
                grid |> Array.mapi (fun i ring ->
                    ring |> Array.mapi (fun k p ->
                        let rib = if k % 2 = 0 then 1.3 else 0.70
                        if i = 1 then hem 0.90 p elif i <= 3 then shell (0.9 + 0.3 * rib) p elif i = 6 then dark elif i = 5 then hem 1.05 p
                        else shell (1.2 * rib) p))
            sheet pen grid tones (fun i _ m -> (if i <= 2 then Vec3.zero else v m.X 0.0 (m.Z - mount.Z)) + Vec3.unitY * (if i = 5 then -0.2 else 0.7)))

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
        core middle
        shield middle
        seat middle
        sternum middle
        abdomen middle
        emblem middle
        spinneret middle
        visor middle
        for side in sides do
            let pen = { middle with Side = side }
            eyes pen
            crown pen
            jaws pen
            for i in 0 .. 3 do leg pen i
            spikes pen
            engine pen
            // Zeichen der Schen auf den Flanken des Hinterleibs.
            write pen (fun x y -> let p, n = skin rear (0.78 + 0.13 * x) (rad (84.0 - 17.0 * y)) in p + n * 0.048, n) 0.0085 (if side < 0.0 then seal else rune)
            for z in [ -1.06; -0.66 ] do rod pen 7 (v 0.25 -0.33 (z - 0.04)) (v 0.31 -0.562 z) 0.034 gunmetal
        fittings b parts
        // Registermarke der Menschen auf der Backbordflanke.
        let mark z a = let p, n = skin rear z (rad a) in p + n * 0.062
        PlayerKit.sinMark b (mark 1.36 -87.0) (mark 1.78 -87.0) (mark 1.78 -71.0) (mark 1.36 -71.0) (v 0.0 0.1 1.8) 0.010
        let torpedo = hull.TorpedoMounts |> Array.map (PlayerKit.torpedoPlate b PlayerKit.classI)
        let flares = hull.FlareMounts |> Array.map (fun m -> PlayerKit.flareCassette b PlayerKit.classI m 0.06)
        b, parts, { Torpedo = torpedo; Flare = flares }

    /// Rumpf und Vertexbereiche seiner Montageplatten.
    let mounted () : MeshData * LauncherPlates =
        let b, parts, plates = build ()
        PlayerNormals.finish parts (b.Build()) |> XenoLight.bake, plates

    let model () : MeshData = fst (mounted ())

    // ---------------------------------------------------------------------------------
    //  Dorn, Netz, Kokon und Faden
    // ---------------------------------------------------------------------------------

    let private loose build =
        let b, parts = MeshBuilder(), RoundParts()
        build { B = b; Parts = parts; Side = 1.0; Coat = coat }
        PlayerNormals.finish parts (b.Build())

    /// Giftdorn: Länge 1, Wurzel im Ursprung, Spitze bei -Z. In drei Rinnen leuchtet das Gift.
    let thorn () : MeshData =
        loose (fun pen ->
            limb pen 9 9 (fun t -> v 0.0 0.0 (-t)) Vec3.unitY
                (fun t -> (let r = curve [| 0.0, 0.040; 0.12, 0.068; 0.40, 0.060; 0.75, 0.032; 1.0, 0.002 |] t in r, r))
                (fun t k p -> if t > 0.80 then hem 1.3 p elif k % 3 = 0 then silk 1.35 0.35 else shell 1.6 p) true false
            limb pen 9 2 (fun t -> v 0.0 0.0 (mix 0.05 -0.03 t)) Vec3.unitY (fun _ -> 0.056, 0.056) (flat (silk 1.2 0.5)) true true)

    /// Seidenfäden als Dreikantröhren, damit sie von allen Seiten zu sehen sind.
    let private strung pen steps (path: float -> Vec3) radius tone =
        limb pen 3 steps path (v 0.31 0.52 0.79) (fun _ -> radius, radius) (flat tone) false false

    /// Radnetz mit Halbmesser 1 in der Ebene quer zur Flugrichtung, die Mitte hängt nach.
    let private web spokes rings thin =
        loose (fun pen ->
            let at a r = v (cos a * r) (sin a * r) (0.22 * (1.0 - r * r))
            for k in 0 .. spokes - 1 do
                let a = tau * float k / float spokes
                strung pen 5 (fun t -> at a (mix 0.03 1.0 t)) (0.0085 * thin) (silk 1.15 0.25)
            for i, r in Array.indexed rings do
                for k in 0 .. spokes - 1 do
                    let a0, a1 = tau * float k / float spokes, tau * float (k + 1) / float spokes
                    strung pen 3 (fun t -> at (mix a0 a1 t) (r * (1.0 - 0.11 * sin (Math.PI * t)))) (0.0060 * thin) (silk (0.95 - 0.05 * float i) 0.25))

    let net () : MeshData = web 12 [| 0.14; 0.27; 0.41; 0.56; 0.72; 0.88 |] 1.0

    /// Die Falle ist enger und viel feiner geknüpft: Sie öffnet sich dicht vor der Verfolgerkamera.
    let snare () : MeshData = web 16 [| 0.09; 0.18; 0.28; 0.38; 0.49; 0.60; 0.72; 0.84; 0.95 |] 0.30

    /// Kokon um ein gefangenes Schiff: gekreuzte Fäden auf der Einheitskugel.
    let cocoon () : MeshData =
        loose (fun pen ->
            for k in 0 .. 8 do
                let f = float k
                let axis = Vec3.normalize (v (hash f 1.0 2.0 - 0.5) (hash f 3.0 4.0 - 0.5) (hash f 5.0 6.0 - 0.5))
                let side = Vec3.normalize (Vec3.cross axis (if abs axis.Y < 0.8 then Vec3.unitY else Vec3.unitX))
                let up = Vec3.cross side axis
                let lift = 0.55 * (hash f 7.0 8.0 - 0.5)
                strung pen 22 (fun t ->
                    let a = tau * t
                    Vec3.normalize (side * cos a + up * sin a + axis * (lift + 0.07 * sin (5.0 * a + f)))) 0.016 (silk 1.05 0.35))

    /// Faden: Länge 1 nach -Z, Halbmesser 1.
    let filament () : MeshData =
        loose (fun pen -> limb pen 5 1 (fun t -> v 0.0 0.0 (-t)) Vec3.unitY (fun _ -> 1.0, 1.0) (flat (silk 1.25 0.3)) false false)
