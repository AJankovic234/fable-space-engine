namespace SpaceEngine

// =====================================================================================
//  SilexFlight.fs  -  Der Raumgang zum Begleitjäger, Sekunde für Sekunde
//
//  Der Weg steht in SilexRescue, der Funk in RescueRadio. Hier liegt, was man dabei sieht: Schott und Kanzel,
//  Drehung und Haltung, Kaltgasstöße und Kamera. Alles hängt nur von der Uhr der
//  Evakuierung ab, jeder Moment lässt sich einzeln prüfen.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexFlight =
    module R = SilexRescue
    module Figure = SilexFigure

    /// Ab hier läuft das Außenschott auf, sie wartet schon in der Kammer.
    let opening = 69.4
    /// Danach ist die Haube über ihr zu.
    let seated = 87.6
    let visible t = t >= opening && t < seated
    /// 0 geschlossen, 1 offen
    let hatch t = R.ease ((t - opening) / 1.25) * (1.0 - R.ease ((t - 77.2) / 1.5))
    let canopy t = R.ease ((t - 75.9) / 3.2) * (1.0 - R.ease ((t - 85.9) / 1.6))

    /// Der Weg aus SilexRescue endet über dem Sitz. Wer ihr mit freier Kamera folgt, sieht sie noch hineinsinken.
    let rootAt halfWidth t =
        let seat = R.fighter + Quat.rotateVec3 R.fighterRot AetherWingMeshes.ocelotSeat
        Vec3.lerp (R.suitAt halfWidth t) seat (R.ease ((t - R.readerAt) / 1.0))

    // ---------------------------------------------------------------------------------
    //  Körper
    // ---------------------------------------------------------------------------------

    let private limb = Figure.limb
    let private pose bow turn look side arms legs grip : Figure.Pose =
        { Bow = bow; Turn = turn; Look = look; Side = side; Tilt = 0.; Arms = arms; Legs = legs; Grip = grip }

    /// In der Kammer: gehockt, beide Hände am Schleusenrand.
    let private crouch =
        pose 0.30 0. 0.22 0. [| limb 1.02 0.62 0.2 0.80 0.2; limb 1.10 0.58 0.2 0.72 0.2 |]
            [| limb 1.18 0.16 0.1 1.72 0.45; limb 0.96 0.20 0.1 1.52 0.40 |] [| 1.; 1. |]
    /// Abstoß: Beine strecken, Hände geben den Rand frei.
    let private push =
        pose -0.05 0.05 0.42 0. [| limb 0.75 0.95 0.2 0.45 0.1; limb 0.35 1.00 0.2 0.40 0.1 |]
            [| limb -0.12 0.08 0.1 0.22 -0.55; limb 0.22 0.12 0.1 0.62 -0.50 |] [| 0.; 0. |]
    /// Gleiten: ein Arm tastet vor, die Beine ziehen locker nach.
    let private glide =
        pose -0.12 0.08 0.66 -0.05 [| limb 1.25 0.62 0.3 0.72 0.15; limb -0.15 0.58 0.2 0.52 0.1 |]
            [| limb -0.16 0.10 0.1 0.38 -0.60; limb 0.14 0.13 0.1 0.86 -0.50 |] [| 0.; 0. |]
    /// Blick zum Jäger, der Arm sinkt, die Steuerdüsen übernehmen.
    let private steer =
        pose -0.04 -0.06 0.60 0.10 [| limb 0.55 0.72 0.2 0.85 0.1; limb 0.25 0.80 0.2 0.80 0.1 |]
            [| limb 0.10 0.12 0.1 0.72 -0.35; limb 0.30 0.14 0.1 1.02 -0.30 |] [| 0.; 0. |]
    /// Bremsen: Knie angezogen, Unterschenkel zurück, Arme halten das Gleichgewicht.
    let private brake =
        pose 0.12 0.04 0.06 -0.10 [| limb 0.62 0.74 0.2 0.80 0.1; limb 0.86 0.60 0.2 0.70 0.1 |]
            [| limb 0.92 0.13 0.1 1.34 -0.30; limb 0.44 0.16 0.1 1.02 -0.42 |] [| 0.; 0. |]
    /// Über der Kanzel: Hände tasten seitlich nach dem Rand, die Beine finden den Sitz.
    let private board =
        pose 0.20 0. -0.16 0.06 [| limb 0.30 0.52 0.1 0.52 0.1; limb 0.42 0.60 0.1 0.46 0.1 |]
            [| limb 1.36 0.12 0.05 1.36 0.05; limb 1.12 0.14 0.05 1.24 0.05 |] [| 0.; 0. |]

    let private sit =
        pose -0.24 0. 0.10 0. [| limb 0.55 0.16 0.1 0.95 0.; limb 0.55 0.16 0.1 0.95 0. |]
            [| limb 1.42 0.10 0.05 1.05 0.; limb 1.42 0.10 0.05 1.05 0. |] [| 1.; 1. |]

    let private keys =
        [| opening, crouch; 71.05, crouch; 72.0, push; 73.4, glide; 77.6, glide; 79.6, steer
           81.6, brake; 83.3, brake; 84.8, board; 85.0, board; 85.9, sit |]

    /// Zwischen den Haltungen weich, dazu das leise Pendeln eines Körpers ohne Gewicht.
    let poseAt t : Figure.Pose =
        let last = keys.Length - 1
        let still =
            if t <= fst keys.[0] then snd keys.[0]
            elif t >= fst keys.[last] then snd keys.[last]
            else
                let i = keys |> Array.findIndexBack (fun (at, _) -> at <= t)
                let (a, p), (b, q) = keys.[i], keys.[i + 1]
                Figure.blend p q (R.ease ((t - a) / (b - a)))
        let free = R.ease ((t - 71.4) / 1.4) * (1.0 - R.ease ((t - 83.4) / 1.2))
        let sway k speed size = free * size * sin (t * speed + k * 2.4)
        let drift k (l: Figure.Limb) =
            { l with
                Swing = l.Swing + sway k 0.83 0.060
                Spread = l.Spread + sway (k + 1.7) 0.61 0.045
                Bend = max 0.05 (l.Bend + sway (k + 0.6) 0.97 0.075)
                Tip = l.Tip + sway (k + 2.9) 1.13 0.07 }
        { still with
            Bow = still.Bow + sway 0.4 0.52 0.03
            Side = still.Side + sway 1.1 0.71 0.06
            Tilt = still.Tilt + sway 2.2 0.47 0.045
            Arms = still.Arms |> Array.mapi (fun i l -> drift (float i) l)
            Legs = still.Legs |> Array.mapi (fun i l -> drift (float i + 2.5) l) }

    let private yaw angle = Quat.fromAxisAngle Vec3.unitY angle
    let private pitch angle = Quat.fromAxisAngle Vec3.unitX angle
    let private roll angle = Quat.fromAxisAngle Vec3.unitZ angle

    /// Drehung des Beckens. In der Kammer schaut sie nach Steuerbord hinaus, im Flug liegt sie
    /// schräg voraus, über der Kanzel sitzt sie in Flugrichtung des Jägers.
    let rec turnAt t =
        if t > R.readerAt then Quat.slerp (turnAt R.readerAt) R.fighterRot (R.ease ((t - R.readerAt) / 0.9)) else
        let inside = yaw (-0.5 * System.Math.PI) * pitch -0.12
        let flying = yaw -0.44 * pitch -0.98 * roll (0.10 * sin ((t - 73.0) * 0.55))
        let arriving = R.fighterRot * pitch 0.10
        let q = Quat.slerp inside flying (R.ease ((t - 71.0) / 2.1))
        Quat.slerp q arriving (R.ease ((t - 78.9) / 4.5))

    /// Kaltgas: Beginn, Dauer und Seite der Stöße (0 = beide Düsen nach vorn, zum Bremsen).
    let private jets =
        [| 72.7, 0.30, 1.; 75.2, 0.18, -1.; 77.9, 0.22, 1.; 79.3, 0.30, -1.; 80.6, 0.55, 0.; 81.8, 0.50, 0.; 83.0, 0.35, 0. |]
    let thrust t =
        jets |> Array.choose (fun (at, long, side) ->
            let u = (t - at) / long
            if u >= 0. && u < 1. then Some (side, sin (System.Math.PI * sqrt u)) else None)

    /// Mündung und Richtung einer Düse am Rückengerät, im Maß des Oberkörpers.
    let nozzles side =
        if side = 0. then
            [| for s in [| -1.; 1. |] -> Vec3(s * 0.151, 0.336, 0.163), Vec3.normalize (Vec3(s, 0.1, -0.55)) |]
        else [| for y in [| 0.096; 0.336 |] -> Vec3(side * 0.151, y, 0.163), Vec3.unitX * side |]

    // ---------------------------------------------------------------------------------
    //  Kamera und Licht
    // ---------------------------------------------------------------------------------

    /// Schnitte: ihr entgegen, hinter ihr zum Jäger, Gesicht bei „Silex.“, Ankunft an der Kanzel.
    let cutAcross, cutFace, cutArrival = 75.7, 80.1, 82.5

    let private aside = Quat.rotateVec3 (yaw -0.42)
    let private wing x y z = R.fighter + Quat.rotateVec3 R.fighterRot (Vec3(x, y, z))
    /// Mitte des Helms ohne das leise Pendeln, sonst wackelt die Nahaufnahme.
    let private helmet halfWidth t = R.suitAt halfWidth t + Quat.rotateVec3 (turnAt t) (Vec3(0., 0.62, -0.02))

    /// Auge, Blickpunkt und Öffnungswinkel der Aufnahme zur Zeit t.
    let shotAt halfWidth t =
        let suit = R.suitAt halfWidth t
        if t < cutAcross then
            // Rückwärts vor ihr her: erst das Schott, dann ihr Gesicht.
            let u = R.ease ((t - 71.2) / 3.0)
            let away = aside (Vec3(0.95 - 0.35 * u, 0.10 - 0.42 * u, -4.5 + 1.75 * u))
            let hatchway = R.modulePort halfWidth R.clinic + Vec3(2.0, 0.05, 0.)
            let lead = Vec3.lerp hatchway suit (R.ease ((t - 70.9) / 1.4))
            let eye = Vec3.lerp (hatchway + Vec3(3.9, 0.35, -2.5)) (suit + away) (R.ease ((t - 70.9) / 1.6))
            eye, lead + aside (Vec3(-0.10 * u, 0.20 - 0.02 * u, -0.45 * u)), 0.70 - 0.12 * u
        elif t < cutFace then
            // Auf der Sonnenseite hinter ihr her, vor ihr öffnet sich die Kanzel.
            let u = R.ease ((t - cutAcross) / (cutFace - cutAcross))
            let eye = suit + Vec3.lerp (Vec3(1.5, 0.5, 3.2)) (Vec3(1.9, 1.3, 3.6)) u
            eye, Vec3.lerp suit R.fighter (0.16 + 0.19 * u), 0.72 + 0.06 * u
        elif t < cutArrival then
            let u = (t - cutFace) / (cutArrival - cutFace)
            let head = helmet halfWidth t
            head + Vec3(-0.62 + 0.16 * u, -0.16 + 0.10 * u, -2.0 + 0.35 * u), head + Vec3(0.02, -0.09, 0.), 0.44
        else
            // Über der Nase des Jägers, die offene Kanzel im Vordergrund.
            let u = R.ease ((t - cutArrival) / (R.readerAt - cutArrival))
            let eye = Vec3.lerp (wing 2.3 1.35 -5.6) (wing 1.9 1.55 -4.7) u
            eye, Vec3.lerp (suit + Vec3(0., -0.35, 0.)) (suit + Vec3(0., 0.12, 0.)) u, 0.60

    /// Lichter, die mit ihr wandern: Ort, Reichweite, Farbe, Stärke.
    let lampsAt halfWidth t =
        let suit = rootAt halfWidth t
        let cool, white = Vec3(0.40, 0.66, 1.), Vec3(0.80, 0.90, 1.)
        if t < cutAcross then
            let eye, _, _ = shotAt halfWidth t
            [| eye + Vec3(0.5, 0.8, 0.), 7., white, 0.55; suit + Vec3(-1.3, 1.5, 1.6), 5., cool, 1.2 |]
        elif t < cutFace then
            // Scheinwerfer des Transporters hinter ihr
            [| suit + Vec3(-0.6, 1.9, 4.4), 11., white, 2.0; suit + Vec3(-1.6, 0.4, 0.6), 4., cool, 0.8 |]
        elif t < cutArrival then
            let head = helmet halfWidth t
            [| head + Vec3(-1.1, 0.1, -1.9), 4.5, white, 0.40; head + Vec3(-1.0, 0.6, 1.1), 3.2, cool, 1.9 |]
        else
            [| suit + Vec3(-1.2, 1.1, -2.2), 5.5, white, 1.1; suit + Vec3(1.1, 1.2, 1.4), 4., cool, 1.1 |]
