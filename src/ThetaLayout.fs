namespace SpaceEngine

/// Gemeinsame Fixpunkte für Peilung, Verkehr und Messstrecken um Theta.
[<RequireQualifiedAccess>]
module ThetaLayout =
    let sector = 4
    let array = Vec3(100., -30., -100.)
    let bermuda = Vec3(-750., 40., -500.)
    let dish = Vec3(1830., 440., 2310.)
    let mirror = Vec3(-625., 820., -4200.)
    let pod = Vec3(-1380., 1990., 3010.)
    let homes = Vec3(-3120., -575., 1130.)
    let lens = Vec3(-2680., -1200., -2680.)
    let delay = Vec3(4320., -820., -550.)
    let clinic = Vec3(150., 1250., 50.)
    let clocks = [| -240.; 0.; 240. |]
    // Drei frei schwebende Messgabeln auf dem inneren Umlauf der Anomalie.
    let tine i =
        let a = float i * 2. * System.Math.PI / 3.
        Vec3(245. * sin a, 0., 245. * cos a)

/// Der Schreiber läuft drei Mal je Umlauf an den Kontakten vorbei. Das
/// Horchfenster öffnet sich kurz vor der Rückstellung der Bandmaschine.
[<RequireQualifiedAccess>]
module ThetaCycle =
    let period = 96.
    let cycle t = int (floor (t / period))
    let phase t = t % 32.
    // Der seltene Leerlauf ist aus der gespeicherten Flugzeit reproduzierbar.
    let freeRun t =
        let n = sin (float (cycle t) * 78.233 + 2.3) * 43758.5453
        n - floor n < 0.12
    let listening t = freeRun t || phase t >= 20.
    let warning t = not (listening t) && phase t >= 12.
    let surge t = warning t && phase t >= 16.
    let remaining t =
        if freeRun t then period - t % period
        else
            let p = phase t
            (if p < 12. then 12. elif p < 16. then 16. elif p < 20. then 20. else 32.) - p
    let probeName = "Umlaufspeicher »Bleistift«"
    let probe time =
        let a = time * (2. * System.Math.PI / period)
        Vec3(-280. + 1060. * cos a, -880. + 240. * sin (2.*a), -610. + 1250. * sin a)
    let lamp t i =
        if i >= 9 then
            if listening t then 0.06
            elif surge t then 1.
            elif warning t then 0.6 + 0.4 * sin (t * 13.)
            else 0.23
        elif listening t then 1.
        elif i = int (t * 2.) % 9 then 0.84 else 0.12
