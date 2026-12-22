namespace SpaceEngine

/// Gemeinsame Fixpunkte für die Peilung, die Schifffahrt und alle befliegbaren Anlagen.
[<RequireQualifiedAccess>]
module EchoLayout =
    let sector = 2
    let ring = Vec3(-1020., 535., 630.)
    let rig = Vec3(1560., -560., 585.)
    let passage = Vec3(-3350., -850., 1300.)
    let hole = Vec3(-1110., -1260., -4030.)
    let quay = Vec3(2120., -990., -265.)
    let lippemund = Vec3(910., 625., 1650.)
    let muschel = Vec3(3050., 1120., -2670.)
    let ferry = Vec3(-3280., 1450., -2010.)
    let nest = Vec3(-1860., -410., -1060.)
    let grave = Vec3(650., -690., 1180.)
    // Außenbezirke der Drift. Die drei Rettungsstationen liegen abseits
    // der direkten Torachsen, die Versorgung erreicht beide Wohnorte.
    let gardens = Vec3(2900., 80., 2090.)
    let shelter = Vec3(-1870., 1370., 2490.)
    let oxygen = Vec3(1940., -1630., -2800.)
    let havel = Vec3(-1220., -870., 3330.)
    let pier = Vec3(-3230., 420., 0.)
    let watch = Vec3(710., 2150., -1820.)

    // Die erste Reede. Zwischen den Fernzielen bleiben die Torachsen frei.
    let cavern = Vec3(5240., 1472., -3060.)
    let colony = Vec3(2650., 2020., 4050.)
    let locks = Vec3(-3970., -2438., -3560.)
    let sounding = Vec3(160., -5060., 1070.)
    let sail = Vec3(-3100., 4360., 1710.)

/// Zwölf Rufe zu sechs Sekunden. Hinter dem letzten Ruf bleibt das Band zwölf Sekunden frei.
/// Die Uhr läuft mit der gespeicherten Flugzeit. Licht und Flugregeln lesen denselben Takt.
[<RequireQualifiedAccess>]
module EchoCycle =
    let period = 84.
    let cycle time = int (floor (time / period))
    let phase time = time % period
    let slot time = int (phase time / 6.)
    // Ein seltener Bandfehler: jedes Mal fehlen die gefährlichen Sendespitzen.
    let dropout time =
        let n = sin (float (cycle time) * 123.83 + 0.81) * 43758.5453
        n - floor n < 0.16
    let quiet time = slot time >= 12 || dropout time
    let openBand time = quiet time || time % 6. < 3.
    let pulse time = not (quiet time) && time % 6. >= 4.5
    let lamp time index =
        if slot time <> index || quiet time then 0.085
        elif openBand time then 0.36
        elif pulse time then 1.
        else 0.65 + 0.35 * sin (time * 15.)
    // Der Sendepuffer spult zwölf kurze Fragmente immer in derselben Reihenfolge ab.
    let private calls =
        [| "Schlepper Neun. Die Leine ist durch."
           "Sauerstoff für vier. Wir sind sieben."
           "Hafen, macht die Schleuse auf."
           "Die Backbordlampe geht noch."
           "Edda, bitte kommen. Edda?"
           "Ich sehe eure Fenster."
           "Hallo? Ist da noch jemand auf dem alten Band?"
           "Wir kriegen die Kapsel nicht los."
           "Hier ist das Kind von Platz drei."
           "Sagt Kipper, wir haben bezahlt."
           "Da draußen blinkt noch einer."
           "Wer mich hört, zählt mit." |]
    let fragment time =
        if quiet time then ""
        else sprintf "Ruf %02d · %s" (slot time+1) calls.[slot time]
    let courierName = "Spiegelkurier »Niemand«"
    let courier time =
        let a = phase time * (2. * System.Math.PI / period)
        Vec3(210. + 1060. * cos a, 1160. + 170. * sin (2.*a), -510. + 880. * sin a)
