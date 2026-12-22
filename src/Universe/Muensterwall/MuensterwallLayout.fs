namespace SpaceEngine

open System

/// Gemeinsame Koordinaten, Wetter- und Glockentakt, Schauer-Korridore, Regenschutz,
/// Promenade-Induktion, Ausreißer und Bewegungen für Münsterwall (Sektor 10 ·
/// neutrales Vertrags-, Archiv- und Bildungssystem · 7,0 km).
[<RequireQualifiedAccess>]
module MuensterwallLayout =
    let sector = 10
    let private v x y z = Vec3(x, y, z)

    // Haupthafen & Einflugtor (exakt gespiegelt in Universe.fs)
    // Speicherstiege liegt bewusst außerhalb der geschlossenen Promenade.
    let port = v 0. 0. -560.
    let gateKestrel = v -3200. 140. 1950.
    let westfalenTrasse = v 3650. 340. -4850.

    // Geschlossener 3,2-km-Doppelring (Promenade) um den befriedeten Stiftskern
    let kernCenter = v 0. 0. -2900.
    let promenadeRadius = 1600.0
    let gateSued = v 0. 0. -1300.
    let gateNord = v 0. 0. -4500.
    let gateWest = v -1600. 0. -2900.
    let gateOst = v 1600. 0. -2900.

    // 8 Kern-POIs innerhalb der Promenade (Friedensbann)
    let uhrwerk = v 0. 40. -2900.
    let prinzipal = v 0. -20. -1950.
    let friedenshalle = v 760. 20. -2220.
    let tuermer = v 0. 90. -3820.
    let akademie = v -860. 30. -2920.
    let aasee = v -720. -140. -2040.
    let sternwarte = v -860. 720. -2920.
    let ueberwasser = v -660. 15. -3680.

    // 3 Ringwall- & Kanal-POIs
    let zwinger = v 1130. 30. -4030.
    let budden = v -1130. 20. -4030.
    let schleusenkanal = v 1250. -60. -680.

    // 9 Umland-POIs außerhalb der Promenade (>= 1,1 km Abstand, freie Einflugschneise)
    let rieselfelder = v -180. -120. -5820.
    let baumberg = v -4150. 80. -2150.
    let baumbergSued = v -3420. -120. -3480.
    let graefteNord = v -2980. -60. -4920.
    let graefteOst = v 3880. -80. -2740.
    let graefteSued = v -2520. -240. 180.
    let sendfeld = v -2580. -20. -2900.
    let wrackAa = v 2120. -160. -5450.
    let wetterboje = v 980. 520. 1680.

    // 4 Stadttore als Array (Süd, Nord, West, Ost)
    let cityGates = [| gateSued; gateNord; gateWest; gateOst |]

    // 5 Namenstafeln / Stelen am Rundgang der Bastion »Zwinger«
    let zwingerStele (i: int) =
        let a = float i * (2. * Math.PI / 5.) + 0.25
        zwinger + v (cos a * 98.) 16. (sin a * 98.)

    // 3 Pegelringe der Horch- & Pegelreihe »Wetterscheide«
    let wetterbojeRing (i: int) =
        wetterboje + v (float (i - 1) * 145.) (float (i - 1) * 24.) (float (i - 1) * -65.)

    // 6 Sammelbecken im Filterfeld »Rieselfelder«
    let rieselfeldBasin (i: int) =
        let col = (i % 3) - 1
        let row = (i / 3) * 2 - 1
        rieselfelder + v (float col * 380.) 0. (float row * 240.)

    // 3 Kuriernischen unter der Bogenzeile »Prinzipal«
    let prinzipalNiche (i: int) =
        prinzipal + v (float (i - 1) * 210.) -10. 0.

    // 5 Glaskuppeln am Akademie-Stift
    let akademieDome (i: int) =
        match i with
        | 0 -> akademie + v 0. 34. 0.
        | 1 -> akademie + v -145. 22. -82.
        | 2 -> akademie + v 145. 22. -82.
        | 3 -> akademie + v -145. 22. 82.
        | _ -> akademie + v 145. 22. 82.

    // 3 durchfliegbare Aquädukt-Bögen an der Stiftsbrücke »Überwasser«
    let ueberwasserArch (i: int) =
        ueberwasser + v (float (i - 1) * 115.) 10. 0.

    // 3 autonome Segel-Sonden auf dem Rückhaltebecken »Aasee«
    let aaseeProbePose (i: int) (t: float) : Vec3 * Quat =
        let phase = t * 0.08 + float i * (2. * Math.PI / 3.)
        let px = sin phase * 260.
        let pz = sin (phase * 0.5) * 95. + float (i - 1) * 65.
        let dx = cos phase * 260. * 0.08
        let dz = cos (phase * 0.5) * 95. * 0.04
        let dir = Vec3.normalize (v dx 0. dz)
        aasee + v px 18. pz, Quat.lookRotation dir Vec3.up

    // 24 Glas-Baumkapsel-Segmente der Promenade (Abstand zu den 4 Toren)
    let promenadeSegmentAngle (i: int) =
        let a = (float i + 0.5) * (2. * Math.PI / 24.)
        a

/// Wetter- und Glockentakt (210 s: Klare Stunde, Aufzug, Schauer, Geläut) und
/// deterministische Ausreißer für Münsterwall.
type WeatherPhase =
    | KlareStunde = 0
    | Aufzug = 1
    | Schauer = 2
    | Gelaeut = 3

type MuensterwallOutlier =
    | NormalWetter = 0
    | Landregen = 1
    | Altweibersommer = 2
    | StummesGelaeut = 3

[<RequireQualifiedAccess>]
module MuensterwallCycle =
    let Period = 210.0
    let cycle (t: float) = int (floor (max 0.0 t / Period))
    let localTime (t: float) =
        let m = t % Period
        if m < 0.0 then m + Period else m

    let private hash (n: float) =
        let x = sin (n * 78.233 + 41.7) * 43758.5453
        x - floor x

    let outlier (t: float) : MuensterwallOutlier =
        let c = cycle t
        if c = 0 then MuensterwallOutlier.NormalWetter
        else
            let r = hash (float c * 0.754 + 5.2)
            if r < 0.12 then MuensterwallOutlier.Landregen
            elif r < 0.24 then MuensterwallOutlier.Altweibersommer
            elif r < 0.34 then MuensterwallOutlier.StummesGelaeut
            else MuensterwallOutlier.NormalWetter

    let isLandregen (t: float) = outlier t = MuensterwallOutlier.Landregen
    let isAltweibersommer (t: float) = outlier t = MuensterwallOutlier.Altweibersommer
    let isStummesGelaeut (t: float) = outlier t = MuensterwallOutlier.StummesGelaeut

    let phase (t: float) : WeatherPhase =
        let p = localTime t
        if p < 65.0 then WeatherPhase.KlareStunde
        elif p < 105.0 then WeatherPhase.Aufzug
        elif p < 175.0 then WeatherPhase.Schauer
        else WeatherPhase.Gelaeut

    let phaseName = function
        | WeatherPhase.KlareStunde -> "KLARE STUNDE"
        | WeatherPhase.Aufzug -> "AUFZUG"
        | WeatherPhase.Schauer -> "SCHAUER"
        | _ -> "GELÄUT"

    let outlierName = function
        | MuensterwallOutlier.Landregen -> "LANDREGEN"
        | MuensterwallOutlier.Altweibersommer -> "ALTWEIBERSOMMER"
        | MuensterwallOutlier.StummesGelaeut -> "STUMMES GELÄUT"
        | _ -> ""

    let remaining (t: float) =
        let p = localTime t
        if p < 65.0 then 65.0 - p
        elif p < 105.0 then 105.0 - p
        elif p < 175.0 then 175.0 - p
        else 210.0 - p

    /// Radialer Abstand im XZ-Feld um den Mittelpunkt des Stiftskerns.
    let kernRadial (pos: Vec3) =
        let dx = pos.X - MuensterwallLayout.kernCenter.X
        let dz = pos.Z - MuensterwallLayout.kernCenter.Z
        sqrt (dx * dx + dz * dz)

    /// Echter baulicher Regenschutz unter Arkaden, Kuppeln, Kanalbogen, Kreuzgang und Hafen.
    let isSheltered (pos: Vec3) =
        let r = kernRadial pos
        Vec3.distanceSq pos MuensterwallLayout.port <= 300. * 300.
        || (abs (pos.X - MuensterwallLayout.prinzipal.X) <= 360.
            && abs (pos.Y - MuensterwallLayout.prinzipal.Y) <= 55.
            && abs (pos.Z - MuensterwallLayout.prinzipal.Z) <= 65.)
        || (abs (pos.X - MuensterwallLayout.schleusenkanal.X) <= 450.
            && abs (pos.Y - MuensterwallLayout.schleusenkanal.Y) <= 55.
            && abs (pos.Z - MuensterwallLayout.schleusenkanal.Z) <= 65.)
        || Vec3.distanceSq pos MuensterwallLayout.akademie <= 190. * 190.
        || Vec3.distanceSq pos MuensterwallLayout.graefteSued <= 140. * 140.
        || (abs (r - MuensterwallLayout.promenadeRadius) <= 75. && abs pos.Y <= 70.)

    /// Position der 3 ziehenden vertikalen Silikat-Schauer-Korridore.
    let showerFrontPos (i: int) (t: float) : Vec3 =
        let u = (localTime t / Period)
        match i with
        | 0 -> Vec3(-3400. + u * 6800., 60., -5200. + u * 1900.)
        | 1 -> Vec3(3000. - u * 5400., 40., -2900. + sin (u * Math.PI * 2.) * 1200.)
        | _ -> Vec3(-2200. + u * 4800., 80., 300. - u * 1800.)

    /// Niederschlagstärke 0..1 am Ort `pos`. Null im Regenschutz und im Altweibersommer.
    let showerIntensity (pos: Vec3) (t: float) : float =
        if isAltweibersommer t || isSheltered pos then 0.0
        else
            let ph = phase t
            let baseRain =
                if isLandregen t then 0.92
                elif ph = WeatherPhase.Schauer then 0.72
                elif ph = WeatherPhase.Aufzug then 0.30
                else 0.0
            let rieselBonus =
                let d = Vec3.distance pos MuensterwallLayout.rieselfelder
                if d < 920.0 then 0.32 * (1.0 - d / 920.0) else 0.0
            let mutable front = 0.0
            if isLandregen t || ph = WeatherPhase.Aufzug || ph = WeatherPhase.Schauer then
                for i in 0 .. 2 do
                    let fp = showerFrontPos i t
                    let dx = pos.X - fp.X
                    let dz = pos.Z - fp.Z
                    let d = sqrt (dx * dx + dz * dz)
                    if d < 1250.0 then
                        let k = 1.0 - d / 1250.0
                        if k > front then front <- k
            // Im Geläut reißen die Schauer durch die Resonanzwelle auf.
            if ph = WeatherPhase.Gelaeut && not (isLandregen t) then
                max 0.0 (rieselBonus * 0.4)
            else
                min 1.0 (baseRain * (0.45 + 0.55 * front) + rieselBonus)

    /// Vertikaler Abtrieb (Downwash, m/s) in aktiven Silikat-Schauern.
    let showerDownwash (pos: Vec3) (t: float) : Vec3 =
        let s = showerIntensity pos t
        if s <= 0.02 then Vec3.zero
        else
            let rieselBoost =
                if Vec3.distanceSq pos MuensterwallLayout.rieselfelder < 950. * 950. || isLandregen t then 15.0
                else 11.0
            Vec3(0.0, -(rieselBoost * s), 0.0)

    /// Einbahn-Induktionsschub entlang der geschlossenen Promenade bei kalten Waffen:
    /// innen im Uhrzeigersinn, außen gegen den Uhrzeigersinn.
    let promenadeBoost (pos: Vec3) (vel: Vec3) (firing: bool) : Vec3 =
        if firing then Vec3.zero
        else
            let r = kernRadial pos
            if r < 1470.0 || r > 1730.0 || abs pos.Y > 85.0 then Vec3.zero
            else
                let dx = pos.X - MuensterwallLayout.kernCenter.X
                let dz = pos.Z - MuensterwallLayout.kernCenter.Z
                let radial = Vec3.normalize (Vec3(dx, 0.0, dz))
                // Innen (r < 1600): Uhrzeigersinn in XZ (draufsicht -Y); außen: Gegenrichtung.
                let cw = Vec3(-radial.Z, 0.0, radial.X)
                let dir = if r < MuensterwallLayout.promenadeRadius then cw else cw * -1.0
                let speed = Vec3.length vel
                if speed < 1.0 || Vec3.dot (Vec3.normalize vel) dir >= -0.15 then dir * 28.0
                else Vec3.zero

    /// Radius des wachsenden Resonanzrings beim Geläut (120..5800 m), sonst -1.0.
    let gelaeutRingRadius (t: float) =
        if isStummesGelaeut t || phase t <> WeatherPhase.Gelaeut then -1.0
        else
            let u = (localTime t - 175.0) / 35.0
            120.0 + max 0.0 (min 1.0 u) * 5680.0

    /// Zugbrücke von Haus Hülshoff: offen bei Klarer Stunde, Aufzug oder Altweibersommer.
    let huelshoffOpen (t: float) =
        isAltweibersommer t || phase t = WeatherPhase.KlareStunde || phase t = WeatherPhase.Aufzug

    /// Unterbogen-Luke von Haus Vischering: 28-s-Fenster mitten im Schauer (118..146 s) oder Altweibersommer.
    let vischeringHatchOpen (t: float) =
        if isAltweibersommer t then true
        else
            let p = localTime t
            p >= 118.0 && p <= 146.0

    /// Stummes Geläut: seltene alte Archiv-Kapsel steigt aus dem Uhrwerk-Schacht.
    let silentPodActive (t: float) = isStummesGelaeut t && phase t = WeatherPhase.Gelaeut
    let silentPodPos (t: float) =
        let u = max 0.0 (min 1.0 ((localTime t - 175.0) / 30.0))
        MuensterwallLayout.uhrwerk + Vec3(95., 180. + u * 340. + 12. * sin (t * 0.4), 60.)

    /// Schlichter-Konvoi »Westfalia«: geschlossener 210-s-Außenring außerhalb der Promenade.
    let westfaliaWaypoints =
        [| for i in 0 .. 9 ->
               let a = float i * (2. * Math.PI / 10.)
               let r = 2150.0 + 110.0 * sin (float i * 1.7)
               let y = 210.0 + 30.0 * cos (float i * 1.3)
               MuensterwallLayout.kernCenter + Vec3(cos a * r, y, sin a * r) |]

    let westfaliaPose (t: float) : Vec3 * Quat * Vec3 =
        let n = westfaliaWaypoints.Length
        let u = (localTime t / Period) * float n
        let i0 = int (floor u) % n
        let i1 = (i0 + 1) % n
        let i2 = (i0 + 2) % n
        let ip = (i0 + n - 1) % n
        let s = u - floor u
        let p0, p1, p2, p3 = westfaliaWaypoints.[ip], westfaliaWaypoints.[i0], westfaliaWaypoints.[i1], westfaliaWaypoints.[i2]
        let s2, s3 = s * s, s * s * s
        let pos =
            ((p1 * 2.0)
             + (p2 - p0) * s
             + (p0 * 2.0 - p1 * 5.0 + p2 * 4.0 - p3) * s2
             + (-p0 + p1 * 3.0 - p2 * 3.0 + p3) * s3) * 0.5
        let tangent =
            ((p2 - p0)
             + (p0 * 2.0 - p1 * 5.0 + p2 * 4.0 - p3) * (2.0 * s)
             + (-p0 + p1 * 3.0 - p2 * 3.0 + p3) * (3.0 * s2))
        let fwd = if Vec3.lengthSq tangent > 1e-6 then Vec3.normalize tangent else Vec3.forward
        pos, Quat.lookRotation fwd Vec3.up, fwd

    /// Zweizonen-Friedensbann: innerhalb der Promenade ODER in der 250-m-Blase der »Westfalia«.
    let inPeaceZone (pos: Vec3) (t: float) =
        let insideRing = kernRadial pos <= 1650.0 && abs pos.Y <= 900.0
        if insideRing then true
        else
            let wp, _, _ = westfaliaPose t
            Vec3.distanceSq pos wp <= 250.0 * 250.0

    /// Geschaltete Lichtzeichen für SectorSights (Code >= 600).
    let lamp (code: int) (t: float) =
        let slot = code - 600
        let ph = phase t
        if slot < 8 then
            // Türkise Stadttore: ruhiger Dauerpuls.
            0.55 + 0.45 * Math.Pow(max 0.0 (sin (t * 0.9 - float slot * 0.7)), 2.0)
        elif slot < 20 then
            // Grüne Promenade-Gleitmarken: ruhiges Lauflicht im Ring.
            let rate = if ph = WeatherPhase.Gelaeut then 2.2 else 1.2
            0.40 + 0.60 * Math.Pow(max 0.0 (sin (t * rate - float (slot - 8) * 0.52)), 2.0)
        else
            // Türmer-Wetterfeuer: hell und schneller bei Aufzug/Schauer/Landregen.
            if isAltweibersommer t then 0.25
            elif isLandregen t || ph = WeatherPhase.Schauer then 0.55 + 0.45 * sin (t * 2.8 + float slot)
            elif ph = WeatherPhase.Aufzug then 0.35 + 0.65 * Math.Pow(max 0.0 (sin (t * 2.0)), 2.0)
            else 0.45
