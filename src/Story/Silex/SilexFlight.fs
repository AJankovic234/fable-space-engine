namespace SpaceEngine

// =====================================================================================
//  SilexFlight.fs  -  Der Raumgang zum Begleitjäger, Sekunde für Sekunde
//
//  Den Funk führt RescueRadio. Hier liegt, was man sieht: Schott und Kanzel, Weg, Drehung
//  und Haltung, Griffe, Kaltgasstöße und Kamera. Alles hängt nur von der Uhr der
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

    // ---------------------------------------------------------------------------------
    //  Weg
    // ---------------------------------------------------------------------------------

    /// Zwei senkrechte Haltestangen gleich hinter dem Schott, im Maß des Moduls.
    let barX, barSide, barRadius = 1.92, 0.56, 0.017
    /// Sie beugt sich vor, zieht sich an den Stangen hinaus und lässt los.
    let private leansAt, pullsAt, leavesAt = 69.95, 71.15, 71.85
    let private pull = 2.25
    /// Danach hält sie sich am Rahmen der Frontscheibe fest und lässt sich in die Kanzel hinunter.
    let arrivesAt = 82.9

    /// Hüfte in der Schleuse, im Maß des Moduls.
    let private inLock t =
        let lean = R.ease ((t - leansAt) / 0.80)
        let u = max 0. (min t leavesAt - pullsAt)
        Vec3(1.17 + 0.05 * lean + 0.5 * pull * u * u, -0.045 - 0.075 * lean, 0.)

    /// Hüfte über der Kanzel, im Maß des Jägers.
    let private inCockpit =
        let seat = AetherWingMeshes.ocelotSeat
        let way =
            SuitForge.profile
                [| [| arrivesAt; -0.08; 1.38; -1.70 |]; [| 83.3; -0.03; 1.16; -1.84 |]; [| 83.7; 0.; 0.95; -1.93 |]
                   [| 84.3; 0.; 0.79; -1.94 |]; [| 85.0; 0.; 0.62; -1.84 |]; [| 85.5; 0.; 0.36; -1.62 |]
                   [| 86.1; seat.X; seat.Y; seat.Z |] |]
        fun t -> let p = way t in Vec3(p.[1], p.[2], p.[3])

    /// Hüfte im Weltraum: gerade durch den Schleusenring, im Bogen über das Seitenleitwerk, von hinten über die Kanzel.
    let rootAt halfWidth t =
        let port = R.modulePort halfWidth R.clinic
        let boarding t = R.fighter + Quat.rotateVec3 R.fighterRot (inCockpit t)
        if t <= leavesAt then port + inLock t
        elif t >= arrivesAt then boarding t
        else
            let long = arrivesAt - leavesAt
            let u = (t - leavesAt) / long
            let v = 1. - u
            let start, goal = port + inLock leavesAt, boarding arrivesAt
            let speed0 = Vec3.unitX * (pull * (leavesAt - pullsAt) * long)
            let speed1 = (boarding (arrivesAt + 0.01) - goal) * (100. * long)
            let arc = sin (u * System.Math.PI)
            let p =
                start * (v * v * (1. + 2. * u)) + goal * (u * u * (3. - 2. * u))
                + speed0 * (u * v * v) - speed1 * (u * u * v)
                + Vec3(3.2, 4.2, 0.) * (arc * arc)
            // Unter einem breiten Rumpf gleitet sie flach bis neben die Bordwand und steigt erst dort.
            let wide = max 0. (min 1. ((halfWidth - 2.7) / 1.5))
            let edge = port.X + halfWidth + 0.9
            let aside = R.ease ((t - leavesAt) / 3.0) * (1. - R.ease ((t - 77.) / 3.))
            let rise = 1. + wide * (R.ease ((t - 73.9) / 4.4) - 1.)
            Vec3(p.X + wide * aside * max 0. (edge - p.X), start.Y + (p.Y - start.Y) * rise, p.Z)

    let private yaw angle = Quat.fromAxisAngle Vec3.unitY angle
    let private pitch angle = Quat.fromAxisAngle Vec3.unitX angle
    let private roll angle = Quat.fromAxisAngle Vec3.unitZ angle

    /// Drehung des Beckens. In der Kammer steht sie aufrecht und beugt sich dann hinaus, im Flug liegt sie
    /// schräg voraus, über der Kanzel richtet sie sich in Flugrichtung des Jägers auf.
    let rec turnAt t =
        if t > R.readerAt then Quat.slerp (turnAt R.readerAt) R.fighterRot (R.ease ((t - R.readerAt) / 0.9)) else
        let inside = yaw (-0.5 * System.Math.PI) * pitch (-0.12 - 0.86 * R.ease ((t - leansAt) / 0.90))
        let flying = yaw -0.44 * pitch -0.98 * roll (0.10 * sin ((t - 73.0) * 0.55))
        let arriving = R.fighterRot * pitch -0.06
        let q = Quat.slerp inside flying (R.ease ((t - 72.0) / 2.2))
        Quat.slerp q arriving (R.ease ((t - 79.2) / 3.9))

    // ---------------------------------------------------------------------------------
    //  Körper
    // ---------------------------------------------------------------------------------

    let private limb = Figure.limb
    let private arm = Figure.arm
    let private pose bow turn look side arms legs grip : Figure.Pose =
        { Bow = bow; Turn = turn; Look = look; Side = side; Tilt = 0.; Arms = arms; Legs = legs; Grip = grip }

    /// In der Kammer schwebt sie: Knie angezogen, die Hände vor der Brust.
    let private crouch =
        pose 0.16 0. 0.12 0. [| arm 0.55 0.30 0.35 1.35 0.10 0.05 0.05; arm 0.62 0.34 0.30 1.20 0.15 0.05 0.05 |]
            [| limb 1.22 0.14 -0.1 1.86 0.10; limb 1.10 0.18 -0.1 1.84 0.05 |] [| 0.25; 0.25 |]
    /// An den Stangen: Oberkörper im Schott, die Beine noch unter ihr.
    let private lean =
        pose 0.10 0. 0.55 0. [| arm 1.30 0.55 0.35 0.75 0.10 0. 0.; arm 1.30 0.55 0.35 0.75 0.10 0. 0. |]
            [| limb 1.10 0.12 -0.1 1.88 -0.15; limb 0.80 0.17 -0.1 1.66 -0.25 |] [| 0.1; 0.1 |]
    /// Losgelassen: Die Arme schwingen nach hinten aus, die Beine sind gestreckt.
    let private away =
        pose -0.08 0.04 0.60 0. [| arm -0.38 0.46 0.10 0.42 0.35 0.05 0.; arm -0.30 0.50 0.10 0.50 0.30 0.05 0. |]
            [| limb -0.06 0.07 -0.1 0.20 -0.55; limb 0.14 0.12 -0.1 0.46 -0.50 |] [| 0.18; 0.22 |]
    /// Gleiten: Arme locker neben dem Körper, die Beine ziehen nach.
    let private glide =
        pose -0.10 0.08 0.66 -0.05 [| arm -0.10 0.44 0.15 0.52 0.35 0.08 0.; arm 0.34 0.50 0.40 0.98 0.30 0.10 0. |]
            [| limb -0.14 0.08 -0.1 0.36 -0.60; limb 0.16 0.13 -0.1 0.78 -0.50 |] [| 0.28; 0.38 |]
    /// Blick zum Jäger, die Arme kommen nach vorn, die Steuerdüsen übernehmen.
    let private steer =
        pose -0.04 -0.06 0.58 0.10 [| arm 0.42 0.46 0.35 0.86 0.25 0.05 0.; arm 0.30 0.52 0.35 0.80 0.30 0.05 0. |]
            [| limb 0.12 0.10 -0.1 0.70 -0.35; limb 0.30 0.14 -0.1 0.98 -0.30 |] [| 0.25; 0.30 |]
    /// Bremsen: Knie angezogen, die Hände gehen vor.
    let private brake =
        pose 0.16 0.02 0.10 -0.06 [| arm 0.86 0.34 0.30 0.88 0.45 -0.10 0.; arm 0.74 0.38 0.30 0.96 0.40 -0.05 0. |]
            [| limb 0.88 0.10 -0.1 1.24 -0.25; limb 0.64 0.14 -0.1 1.30 -0.30 |] [| 0.15; 0.18 |]
    /// Über der Kanzel: Die Beine hängen in den Fußraum, die Hände halten den Scheibenrahmen.
    let private board =
        pose 0.52 0. -0.10 0. [| arm 1.05 0.22 0.20 0.55 0.6 -0.20 0.; arm 1.05 0.22 0.20 0.55 0.6 -0.20 0. |]
            [| limb 0.30 0.08 0. 0.50 0.05; limb 0.16 0.10 0. 0.34 0.05 |] [| 0.2; 0.2 |]
    let private lower =
        pose 0.34 0. -0.06 0. [| arm 1.10 0.24 0.20 0.70 0.6 -0.20 0.; arm 1.10 0.24 0.20 0.70 0.6 -0.20 0. |]
            [| limb 0.72 0.08 0. 1.12 0.05; limb 0.60 0.09 0. 1.00 0.05 |] [| 0.2; 0.2 |]
    let private sit =
        pose -0.24 0. 0.10 0. [| arm 0.55 0.16 0.1 0.95 0.2 0. 0.; arm 0.55 0.16 0.1 0.95 0.2 0. 0. |]
            [| limb 1.45 0.10 0. 0.56 0.; limb 1.45 0.10 0. 0.56 0. |] [| 0.6; 0.6 |]

    let private keys =
        [| opening, crouch; 69.9, crouch; 70.8, lean; 71.2, lean; 72.4, away; 72.6, away; 74.2, glide; 77.8, glide
           79.6, steer; 80.6, steer; 82.3, brake; 83.6, board; 84.2, board; 85.0, lower; 86.1, sit |]

    /// Wo eine Hand zufasst: Stange, Richtung zum Daumen, Druck der Handfläche, Ellbogen. Im Maß von Modul oder Jäger.
    let private handle s =
        Vec3(barX, 0.10, s * barSide), Vec3.unitY, Vec3.unitZ * -s, Vec3(-0.45, -0.60, s * 0.60)
    let private windscreen s =
        Vec3(s * 0.20, 0.90, -2.53), Vec3(s * -0.806, 0.592, 0.), Vec3(0., -0.85, -0.50), Vec3(s * 0.85, -0.10, 0.50)

    /// Hand in einer halben Sekunde von hinten an die Stange, schließen, halten, öffnen, loslassen.
    /// `place` nennt Hüfte und Drehung zu einer Zeit. Nach dem Loslassen bleibt der Arm, wie er war, und schwingt aus.
    let private held side (since, until) (place: float -> Vec3 * Quat) (bar: Vec3, along, press, out) (come: Vec3) t (pose: Figure.Pose) =
        let near = R.ease ((t - since) / 0.45) * (1. - R.ease ((t - until) / 0.75))
        if near <= 0. then pose else
        let shut = R.ease ((t - since - 0.48) / 0.30) * (1. - R.ease ((t - until + 0.12) / 0.28))
        let still = come * (1. - R.ease ((t - since - 0.20) / 0.38))
        let point, toward = Figure.toTrunk side (place (min t until) ||> Figure.trunk pose)
        let arm = Figure.grasp (point (bar + still)) (toward along) (toward press) (toward out)
        { pose with
            Arms = pose.Arms |> Array.mapi (fun i l -> if i = side then Figure.blendLimb l arm near else l)
            Grip = pose.Grip |> Array.mapi (fun i g -> if i = side then g * (1. - near) + near * (0.06 + 0.94 * shut) else g) }

    /// Zwischen den Haltungen weich, dazu das leise Pendeln eines Körpers ohne Gewicht. Wo sie sich
    /// festhält, bestimmt die Stange den Arm.
    let poseAt t : Figure.Pose =
        let last = keys.Length - 1
        let still =
            if t <= fst keys.[0] then snd keys.[0]
            elif t >= fst keys.[last] then snd keys.[last]
            else
                let i = keys |> Array.findIndexBack (fun (at, _) -> at <= t)
                let (a, p), (b, q) = keys.[i], keys.[i + 1]
                Figure.blend p q (R.ease ((t - a) / (b - a)))
        let free = R.ease ((t - 72.0) / 1.4) * (1.0 - R.ease ((t - 82.4) / 1.2))
        let sway k speed size = free * size * sin (t * speed + k * 2.4)
        let drift k (l: Figure.Limb) =
            { l with
                Root = l.Root * pitch (sway k 0.83 0.060) * roll (sway (k + 1.7) 0.61 0.045)
                Bend = max 0.05 (l.Bend + sway (k + 0.6) 0.97 0.075)
                Flex = l.Flex + sway (k + 2.2) 0.90 0.06
                Tip = l.Tip + sway (k + 2.9) 1.13 0.05 }
        let loose =
            { still with
                Bow = still.Bow + sway 0.4 0.52 0.03
                Side = still.Side + sway 1.1 0.71 0.06
                Tilt = still.Tilt + sway 2.2 0.47 0.045
                Arms = still.Arms |> Array.mapi (fun i l -> drift (float i) l)
                Legs = still.Legs |> Array.mapi (fun i l -> drift (float i + 2.5) l) }
        if t < 72.6 then
            let body t = inLock t, turnAt t
            loose
            |> held 0 (70.10, 71.75) body (handle 1.) (Vec3(-0.17, 0., 0.05)) t
            |> held 1 (70.28, 71.71) body (handle -1.) (Vec3(-0.17, 0., -0.05)) t
        elif t > 83. then
            let body t = inCockpit t, Quat.conjugate R.fighterRot * turnAt t
            loose
            |> held 0 (83.15, 85.20) body (windscreen 1.) (Vec3(0.02, 0.10, 0.10)) t
            |> held 1 (83.32, 85.30) body (windscreen -1.) (Vec3(-0.02, 0.10, 0.10)) t
        else loose

    // ---------------------------------------------------------------------------------
    //  Miene
    // ---------------------------------------------------------------------------------

    /// Lautstärke ihrer beiden Sätze aus den Aufnahmen, sechzehn Stufen je Sekunde: So weit geht der Mund auf.
    let private speech =
        [| 73.4, "15566532530566421354444300000065644423534420"
           81.5, "12246650322000006435600463204556423442342212110" |]
    let private blinks = [| 70.6; 72.95; 75.05; 78.4; 80.75; 82.05; 83.55; 84.8 |]

    let faceAt t : Figure.Face =
        let loud =
            speech |> Array.sumBy (fun (since, steps) ->
                let x = (t - since) * 16. - 0.5
                let at i = if i < 0 || i >= steps.Length then 0. else float (int steps.[i] - int '0') / 6.
                let i = int (floor x)
                at i + (at (i + 1) - at i) * (x - float i))
        let shut = blinks |> Array.sumBy (fun at -> R.ease ((t - at) / 0.09) * (1. - R.ease ((t - at - 0.12) / 0.16)))
        { Lids = shut; Mouth = 0.82 * loud }

    // ---------------------------------------------------------------------------------
    //  Gas, Eis und Staub
    // ---------------------------------------------------------------------------------

    /// Leuchtfleck: Ort, Durchmesser, Farbe.
    type Speck = Vec3 * float * Vec3

    /// Kaltgas: Beginn, Dauer und wohin es sie drückt (vorwärts, rückwärts zum Bremsen, zur Seite).
    type private Jet = Ahead | Back | Port | Starboard
    let private jets =
        [| 72.45, 0.50, Ahead; 73.90, 0.34, Ahead; 75.00, 0.16, Starboard; 75.95, 0.45, Ahead; 77.55, 0.20, Port
           78.60, 0.18, Starboard; 79.75, 0.42, Back; 80.95, 0.34, Back; 82.25, 0.40, Back; 83.05, 0.16, Port |]

    /// Mündungen am Rückengerät und Richtung des Strahls, im Maß des Oberkörpers.
    let private nozzles jet =
        match jet with
        | Ahead -> [| for s in [| -1.; 1. |] -> Vec3(s * 0.128, 0.170, 0.163), Vec3(s * 0.10, -1., 0.18) |]
        | Back -> [| for s in [| -1.; 1. |] -> Vec3(s * 0.128, 0.462, 0.163), Vec3(s * 0.45, 0.85, 0.10) |]
        | Port -> [| for y in [| 0.196; 0.436 |] -> Vec3(0.156, y, 0.163), Vec3.unitX |]
        | Starboard -> [| for y in [| 0.196; 0.436 |] -> Vec3(-0.156, y, 0.163), -Vec3.unitX |]

    /// Fester Zufall: Teilchen `k`, Wert `n`, zwischen 0 und 1.
    let private chance k n =
        let x = sin (float k * 127.1 + float n * 311.7) * 43758.5453
        x - floor x

    /// Jeder Stoß wirft Schwaden aus, die sich strecken, blähen und verwehen.
    let private gas halfWidth t : Speck[] =
        let life = 0.62
        jets |> Array.collect (fun (at, long, jet) ->
            if t < at || t > at + long + life then [||] else
            let count = int (long * 46.) + 3
            [| for i in 0 .. count - 1 do
                 let birth = at + long * float i / float count
                 let age = t - birth
                 if age >= 0. && age < life then
                     let turn = turnAt birth
                     // Sie nimmt die Schwaden nicht mit, aber beide sind gleich schnell unterwegs.
                     let chest = rootAt halfWidth t + Quat.rotateVec3 turn (Vec3(0., 0.10, 0.))
                     for k, (mouth, along) in Array.indexed (nozzles jet) do
                         let stray = Vec3(chance (i * 7 + k) 1 - 0.5, chance (i * 7 + k) 2 - 0.5, chance (i * 7 + k) 3 - 0.5)
                         let reach = 0.92 * (1. - exp (-5.2 * age))
                         let p = mouth + (along + stray * 0.30) * reach
                         let fade = (1. - age / life) ** 2.2
                         chest + Quat.rotateVec3 turn p, 0.055 + 0.62 * age, Vec3(0.62, 0.76, 0.92) * (0.155 * fade) |])

    /// Beim Öffnen reißt die Restluft Reif aus der Kammer: Schwaden und glitzernde Körner.
    let private frost halfWidth t : Speck[] =
        if t > opening + 4.4 then [||] else
        let port = R.modulePort halfWidth R.clinic
        [| for k in 0 .. 131 do
             let vapour = k < 22
             let birth = opening + 0.10 + 1.0 * chance k 0 ** 1.6
             let age = t - birth
             let life = if vapour then 1.5 + 0.7 * chance k 6 else 2.2 + 1.6 * chance k 6
             if age >= 0. && age < life then
                 let gap = 0.84 * hatch birth
                 let start = Vec3(1.72, 1.4 * (chance k 1 - 0.5), 2. * gap * (chance k 2 - 0.5))
                 let speed = Vec3(1.5 + 2.6 * chance k 3, 1.5 * (chance k 4 - 0.5) + 0.5 * start.Y, 1.6 * (chance k 5 - 0.5) + 0.7 * start.Z)
                 let fade = 1. - age / life
                 if vapour then
                     let reach = (1. - exp (-1.6 * age)) / 1.6
                     port + start + speed * reach, 0.35 + 1.15 * age, Vec3(0.66, 0.78, 0.90) * (0.050 * fade * fade)
                 else
                     let glitter = max 0.08 (sin (t * (9. + 8. * chance k 7) + 40. * chance k 8)) ** 3.
                     port + start + speed * age, 0.013 + 0.014 * chance k 9, Vec3(0.86, 0.95, 1.05) * ((0.25 + 2.1 * glitter) * min 1. (2.5 * fade)) |]

    /// Feine Splitter stehen entlang ihres Wegs im Raum. An ihnen sieht man, wie schnell sie ist.
    let private dust halfWidth t : Speck[] =
        [| for k in 0 .. 95 do
             let at = 71.8 + 11.4 * (float k + chance k 0) / 96.
             if abs (at - t) < 2.6 then
                 let a, r = 6.283 * chance k 1, 0.75 + 3.0 * chance k 2
                 let side = Vec3(cos a * r, sin a * r, 1.6 * (chance k 3 - 0.5))
                 let near = 1. - abs (at - t) / 2.6
                 let glitter = max 0. (0.45 + 0.55 * sin (t * (2. + 3. * chance k 4) + 30. * chance k 5))
                 rootAt halfWidth at + Quat.rotateVec3 (yaw -0.41) side, 0.009 + 0.016 * chance k 6 ** 2., Vec3(0.80, 0.84, 0.92) * (0.75 * glitter * min 1. (3. * near)) |]

    let specksAt halfWidth t = Array.concat [| gas halfWidth t; frost halfWidth t; dust halfWidth t |]

    // ---------------------------------------------------------------------------------
    //  Kamera und Licht
    // ---------------------------------------------------------------------------------

    /// Schnitte: vor dem Schott ihr entgegen, hinter ihr zum Jäger, Gesicht bei „Silex.“, Einstieg in die Kanzel.
    let cutAcross, cutFace, cutArrival = 75.7, 80.1, 82.95

    let private aside = Quat.rotateVec3 (yaw -0.42)
    let private wing x y z = R.fighter + Quat.rotateVec3 R.fighterRot (Vec3(x, y, z))
    /// Mitte des Helms ohne das leise Pendeln, sonst wackelt die Nahaufnahme.
    let private helmet halfWidth t = rootAt halfWidth t + Quat.rotateVec3 (turnAt t) (Vec3(0., 0.62, -0.02))

    /// Auge, Blickpunkt und Öffnungswinkel der Aufnahme zur Zeit t.
    let shotAt halfWidth t =
        let suit = rootAt halfWidth t
        if t < cutAcross then
            // Dicht vor dem Schott, damit man die Hände an den Stangen sieht. Dann rückwärts vor ihr her.
            let u = R.ease ((t - 72.0) / 2.6)
            let away = aside (Vec3(0.85 - 0.25 * u, 0.02 - 0.30 * u, -3.35 + 0.65 * u))
            let hatchway = R.modulePort halfWidth R.clinic + Vec3(2.0, 0., 0.)
            let follow = R.ease ((t - 71.2) / 1.7)
            let eye = Vec3.lerp (hatchway + Vec3(2.45 - 0.25 * R.ease ((t - 70.) / 1.2), 0.22, -1.30)) (suit + away) follow
            let focus = Vec3.lerp (hatchway + Vec3(-0.35, -0.02, 0.)) (suit + aside (Vec3(-0.08 * u, 0.24 - 0.04 * u, -0.35 - 0.10 * u))) (R.ease ((t - 71.0) / 1.3))
            eye, focus, 0.80 - 0.20 * R.ease ((t - 71.4) / 2.4)
        elif t < cutFace then
            // Auf der Sonnenseite hinter ihr her, vor ihr öffnet sich die Kanzel.
            let u = R.ease ((t - cutAcross) / (cutFace - cutAcross))
            let eye = suit + Vec3.lerp (Vec3(1.55, 0.42, 2.25)) (Vec3(1.85, 1.15, 3.0)) u
            eye, Vec3.lerp suit R.fighter (0.085 + 0.215 * u), 0.72 + 0.06 * u
        elif t < cutArrival then
            let u = (t - cutFace) / (cutArrival - cutFace)
            let head = helmet halfWidth t
            head + Vec3(-0.60 + 0.20 * u, -0.14 + 0.12 * u, -1.92 + 0.38 * u), head + Vec3(0.02, -0.085, 0.), 0.44
        else
            // Über der Nase des Jägers: Die Hände greifen den Scheibenrahmen, dahinter liegt die Martha.
            let u = R.ease ((t - cutArrival) / (R.readerAt - cutArrival))
            wing (1.55 - 0.45 * u) (1.86 - 0.30 * u) (-4.35 + 0.42 * u), wing (0.02) (1.24 - 0.22 * u) -2.22, 0.66

    /// Lichter, die mit ihr wandern: Ort, Reichweite, Farbe, Stärke.
    let lampsAt halfWidth t =
        let suit = rootAt halfWidth t
        let cool, white, warm = Vec3(0.40, 0.66, 1.), Vec3(0.84, 0.92, 1.), Vec3(1., 0.70, 0.42)
        // Die beiden Lampen am Helm leuchten auf ihre Hände.
        let torch = suit + Quat.rotateVec3 (turnAt t) (Vec3(0., 0.66, -0.34)), 1.5, Vec3(1., 0.93, 0.80), 0.42
        if t < cutAcross then
            let port = R.modulePort halfWidth R.clinic
            [| torch; suit + Vec3(-2.3, 1.9, 1.3), 7.5, white, 3.0; suit + Vec3(-1.4, -1.2, 0.9), 4.5, cool, 1.1
               port + Vec3(1.35, 0.45, 0.), 4.6, warm, 2.6 * hatch t |]
        elif t < cutFace then
            // Scheinwerfer des Transporters hinter ihr
            [| torch; suit + Vec3(-0.6, 2.6, 3.6), 9., white, 3.6; suit + Vec3(-2.1, 0.1, -0.7), 5., cool, 2.6 |]
        elif t < cutArrival then
            let head = helmet halfWidth t
            [| head + Vec3(-1.05, 0.55, 1.15), 3.6, cool, 3.6; head + Vec3(1.15, -0.30, 1.0), 3.0, warm, 1.7 |]
        else
            [| torch; wing -1.7 2.2 -0.2, 6., cool, 3.0; wing 1.5 0.9 -0.6, 4.2, warm, 1.0 |]
