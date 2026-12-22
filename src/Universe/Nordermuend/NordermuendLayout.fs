namespace SpaceEngine

open System

/// Gemeinsame Koordinaten, Gezeitentakt, Ausreißer und Bewegungen für Nordermünd
/// (Sektor 9 · AETHER-Stammsystem · 7,2 km über drei Höhenstufen).
[<RequireQualifiedAccess>]
module NordermuendLayout =
    let sector = 9
    let private v x y z = Vec3(x, y, z)

    // Hafen & Einflugtor (exakt gespiegelt in Universe.fs)
    let port = v 0. 0. -600.
    let gateMorgenlicht = v -3920. 90. 2120.

    // Drei Höhenstufen:
    //   Oberstrom (+900..+1600): Binnenbecken, Kontor Eins, Tor Kernroute
    //   Hauptstrom (-300..+400): Kronwerk, Stromspanne, Nordmark, Kaispitze, Speicher IV,
    //                            Reiherstieg, Frühkai, Schleuse, Sperrwerk, Seilerbahn, Altona, Nordergrund, Ostplate
    //   Stromsohle (-600..-1800): Südtunnel, Ruhefeld, Lotshaus, Kormoran, Dunkles Lot
    let kronwerkArkaden = v 0. -20. -1040.
    let stromspanne = v -2780. 45. 1360.
    let nordmark = v -1280. 190. 340.
    let kaispitze = v 1220. 220. -1480.
    let binnenbecken = v 760. 1240. -1860.
    let kontorEins = v 2820. 1180. -2860.
    let kernroute = v 1650. 1380. -5150.
    let speicherIV = v -1120. -120. -1580.
    let reiherstieg = v 1820. -180. 780.
    let fruehkai = v 1160. -150. -240.
    let schleuse = v 1920. 420. -1480.
    let sperrwerk = v 3680. -260. 2120.
    let seilerbahn = v -2180. -210. -640.
    let altona = v -4320. -280. -1840.
    let nordergrund = v 3380. 140. -720.
    let ostplate = v 1920. -360. 2580.

    // Stromsohle & Unterquerung
    let suedtunnelNorth = v 320. -640. 620.
    let suedtunnelSouth = v 320. -640. 1570.
    let suedtunnelTubeY = -1120.
    let suedtunnel = v 320. -920. 1095.
    let ruhefeld = v -2940. -1180. -3320.
    let lotshaus = v -1780. -980. 2860.
    let kormoran = v -820. -1040. 1980.
    let dunklesLotBase = v -1480. -1080. 740.

    // Drei ausgerichtete Salut-Ringe vor dem Bug von Kontor Eins (Zoll, Bank, Register)
    let kontorRings =
        [| kontorEins + v -360. -10. 340.
           kontorEins + v -210. 15. 215.
           kontorEins + v -70. 40. 95. |]

    // 6 Betonpfeiler des Sperrwerks (mit klaren Lee-Taschen und breiten Durchfahrten)
    let sperrwerkPierOffset i =
        let a = -0.78 + float i * 0.312
        v (sin a * 440.) 0. (cos a * 440. - 360.)

    let sperrwerkPier (i: int) = sperrwerk + sperrwerkPierOffset i

    // 6 Positionen für fahrende Portalkräne am Containerterminal Reiherstieg
    let craneX (i: int) = -225. + float i * 90.

    // 4 absteigende Pegelstangen am Lotshaus »Sandbank«
    let lotshausStake (i: int) =
        lotshaus + v (float i * 52. - 78.) (-35. - float i * 62.) (65. + float i * 48.)

    // 5 Obsidian-Stelen im Ruhefeld »Nordhang«
    let ruhefeldStele (i: int) =
        let a = float i * (2. * Math.PI / 5.) + 0.3
        ruhefeld + v (cos a * 125.) 6. (sin a * 125.)

    // 3 Schaltbojen auf der Altonaer Reede
    let altonaBuoy (i: int) =
        match i with
        | 0 -> altona + v -135. -20. 95.
        | 1 -> altona + v 105. 28. -110.
        | _ -> altona + v 155. -18. 125.

    // 3 moored Schuten am Frühkai »Morgentaxe«
    let fruehkaiLighter (i: int) =
        fruehkai + v (float i * 110. - 110.) -14. 58.

    // 8 AETHER-Eigentumsbojen rund um die Konzessions-Ader »Nordergrund«
    let nordergrundPylon (i: int) =
        let a = float i * (Math.PI / 4.)
        nordergrund + v (cos a * 310.) 0. (sin a * 310.)

    // 2 Paar Dalben-Leitlinien entlang der türkisen Hauptfahrrinne (tor → kronwerk)
    let fairwayBuoy (i: int) =
        let t = 0.14 + float i * 0.105
        let spine = Vec3.lerp gateMorgenlicht port t
        let dir = Vec3.normalize (port - gateMorgenlicht)
        let side = Vec3.normalize (Vec3.cross Vec3.up dir)
        let offset = if i % 2 = 0 then -135. else 135.
        spine + side * offset + v 0. -28. 0.

/// Gezeitentakt (240 s, synchron zu SupplyChains.Interval), deterministische Ausreißer
/// und physisches Strömungsfeld von Nordermünd.
type TidePhase =
    | Ebbe = 0
    | Stauwasser = 1
    | Flut = 2
    | Hochwasser = 3

type NordermuendOutlier =
    | NormalTide = 0
    | Sturmflut = 1
    | Nippzeit = 2
    | DunklesLot = 3

[<RequireQualifiedAccess>]
module NordermuendCycle =
    let Period = 240.0
    let cycle (t: float) = int (floor (max 0.0 t / Period))
    let localTime (t: float) =
        let m = t % Period
        if m < 0.0 then m + Period else m

    let private hash (n: float) =
        let x = sin (n * 91.345 + 17.13) * 43758.5453
        x - floor x

    let outlier (t: float) : NordermuendOutlier =
        let c = cycle t
        if c = 0 then NordermuendOutlier.NormalTide
        else
            let r = hash (float c * 0.618 + 3.1)
            if r < 0.12 then NordermuendOutlier.Sturmflut
            elif r < 0.24 then NordermuendOutlier.Nippzeit
            elif r < 0.34 then NordermuendOutlier.DunklesLot
            else NordermuendOutlier.NormalTide

    let isSturmflut (t: float) = outlier t = NordermuendOutlier.Sturmflut
    let isNippzeit (t: float) = outlier t = NordermuendOutlier.Nippzeit
    let isDunklesLot (t: float) = outlier t = NordermuendOutlier.DunklesLot

    let phase (t: float) : TidePhase =
        let p = localTime t
        if p < 75.0 then TidePhase.Ebbe
        elif p < 110.0 then TidePhase.Stauwasser
        elif p < 195.0 then TidePhase.Flut
        else TidePhase.Hochwasser

    let phaseName = function
        | TidePhase.Ebbe -> "EBBE"
        | TidePhase.Stauwasser -> "STAUWASSER"
        | TidePhase.Flut -> "FLUT"
        | _ -> "HOCHWASSER"

    let outlierName = function
        | NordermuendOutlier.Sturmflut -> "STURMFLUT"
        | NordermuendOutlier.Nippzeit -> "NIPPZEIT"
        | NordermuendOutlier.DunklesLot -> "DUNKLES LOT"
        | _ -> ""

    let remaining (t: float) =
        let p = localTime t
        if p < 75.0 then 75.0 - p
        elif p < 110.0 then 110.0 - p
        elif p < 195.0 then 195.0 - p
        else 240.0 - p

    /// Fluttore in Speicherblock IV sind bei Ebbe, Stauwasser und durchgehend in der Nippzeit offen.
    let floodDoorOpen (t: float) =
        isNippzeit t || phase t = TidePhase.Ebbe || phase t = TidePhase.Stauwasser

    /// 0 = komplett geschlossen, 1 = weit offen (sanfte Bewegung über 5 s).
    let floodDoorFactor (t: float) =
        if isNippzeit t then 1.0
        else
            let p = localTime t
            if p < 105.0 then 1.0
            elif p < 110.0 then 1.0 - (p - 105.0) / 5.0
            elif p < 235.0 then 0.0
            else (p - 235.0) / 5.0

    /// Drehwinkel der 6 radialen Sektortore am Sperrwerk »Sturmflut« (0 = offen, 1.05 rad = verriegelt).
    let barrierAngle (t: float) =
        if isNippzeit t then 0.0
        else
            let p = localTime t
            let baseClose =
                if p < 105.0 then 0.08
                elif p < 130.0 then 0.08 + 0.62 * (p - 105.0) / 25.0
                elif p < 195.0 then 0.70
                elif p < 210.0 then 0.70 + 0.35 * (p - 195.0) / 15.0
                else 1.05
            if isSturmflut t then min 1.18 (baseClose * 1.15) else baseClose

    /// Frühkai »Morgentaxe«: aktives Los (0..2) während Ebbe/Stauwasser, sonst -1.
    let fruehkaiLot (t: float) =
        match phase t with
        | TidePhase.Ebbe | TidePhase.Stauwasser ->
            int (localTime t / 37.0) % 3
        | _ -> -1

    /// Aktive bernsteinfarbene Ladebucht am Containerterminal »Reiherstieg« (0..5).
    let craneBay (t: float) = int (floor (t / 40.0)) % 6

    /// Seitliche Kranfahrt auf der Schiene am Terminal »Reiherstieg« (in Metern).
    let craneOffset (i: int) (t: float) =
        let active = craneBay t = i
        if active then 0.0 else 18.0 * sin (t * 0.21 + float i * 1.15)

    /// Hubhöhe des Containers unter Portalkran i.
    let craneHoist (i: int) (t: float) =
        let active = craneBay t = i
        if active then -26.0 - 8.0 * (0.5 + 0.5 * sin (t * 0.6))
        else -12.0 - 18.0 * (0.5 + 0.5 * sin (t * 0.31 + float i * 0.9))

    /// Wellenfront am Sperrwerk »Sturmflut« während Flut/Hochwasser:
    /// Zyklus 16 s (8 s in Sturmflut); liefert (isWarning, isActive, waveWorldPos).
    let surgeWave (t: float) =
        let ph = phase t
        if isNippzeit t then false, false, NordermuendLayout.sperrwerk + Vec3(0., 0., -900.)
        elif ph <> TidePhase.Flut && ph <> TidePhase.Hochwasser then
            false, false, NordermuendLayout.sperrwerk + Vec3(0., 0., -900.)
        else
            let span = if isSturmflut t then 10.0 else 16.0
            let u = localTime t % span
            let warnAt = span - 4.0
            let hitAt = span - 2.0
            let isWarn = u >= warnAt && u < hitAt
            let isHit = u >= hitAt
            let travel =
                if isHit then (u - hitAt) / 2.0
                elif isWarn then -0.25 * (hitAt - u)
                else -1.0
            let zPos = -520. + travel * 780.
            isWarn, isHit, NordermuendLayout.sperrwerk + Vec3(0., 0., zPos)

    /// Befindet sich `pos` im Wind-/Wellenschatten eines der 6 dicken Betonpfeiler des Sperrwerks?
    let inPierLee (pos: Vec3) =
        if pos.Z < NordermuendLayout.sperrwerk.Z - 420. || pos.Z > NordermuendLayout.sperrwerk.Z + 380. then false
        else
            seq { 0 .. 5 } |> Seq.exists (fun i ->
                let pier = NordermuendLayout.sperrwerkPier i
                abs (pos.X - pier.X) <= 38.0 && abs (pos.Y - pier.Y) <= 135.0 && pos.Z > pier.Z - 10.0)

    /// Liegt `pos` in einer strömungsfreien Schutzzone (Binnenbecken, Südtunnel, Altona, Seilerbahn, Dock)?
    let isSheltered (pos: Vec3) =
        Vec3.distanceSq pos NordermuendLayout.port < 320. * 320.
        || pos.Y > 780.
        || (abs (pos.X - NordermuendLayout.suedtunnel.X) < 95. && pos.Y < -540. && pos.Z > NordermuendLayout.suedtunnelNorth.Z - 100. && pos.Z < NordermuendLayout.suedtunnelSouth.Z + 100.)
        || Vec3.distanceSq pos NordermuendLayout.altona < 520. * 520.
        || Vec3.distanceSq pos NordermuendLayout.seilerbahn < 420. * 420.
        || Vec3.distanceSq pos NordermuendLayout.ruhefeld < 420. * 420.
        || inPierLee pos

    /// Physische Gezeiten-Strömung (m/s) im Hauptstrom (-450 <= y <= 480).
    let tidalDrift (pos: Vec3) (t: float) : Vec3 =
        if isNippzeit t || isSheltered pos || pos.Y < -480. || pos.Y > 520. then Vec3.zero
        else
            let scale = if isSturmflut t then 1.8 else 1.0
            let mag =
                match phase t with
                | TidePhase.Ebbe -> 9.0 * scale
                | TidePhase.Stauwasser -> 0.0
                | TidePhase.Flut -> -12.0 * scale
                | _ -> -17.0 * scale
            if mag = 0.0 then Vec3.zero
            else
                // Strömung läuft schräg über den Hauptstrom zwischen Stromspanne und Sperrwerk.
                let dir = Vec3.normalize (Vec3(0.86, 0.0, 0.50))
                dir * (-mag)

    /// Dunkles Lot: Position der mysteriösen violetten Lotboje (nur bei Ebbe im Ausreißer-Zyklus sichtbar).
    let dunklesLotActive (t: float) = isDunklesLot t && phase t = TidePhase.Ebbe
    let dunklesLotPos (t: float) =
        let rise = min 1.0 (localTime t / 18.0)
        NordermuendLayout.dunklesLotBase + Vec3(0., rise * 680. + 18. * sin (t * 0.4), 0.)

    /// Lotsenverband »Norderstrom«: geschlossener 240-s-Rundkurs um Hafen, Strominsel und Norderstrom,
    /// garantiert frei von allen Bauwerken, Toren und Verkehrslinien.
    let convoyWaypoints =
        [| Vec3(-1850., 280., -2350.)
           Vec3(-150., 310., -2450.)
           Vec3(1850., 310., -2350.)
           Vec3(2750., 250., -1450.)
           Vec3(2820., 180., -120.)
           Vec3(2420., 150., 1180.)
           Vec3(1080., 180., 1960.)
           Vec3(-480., 220., 1860.)
           Vec3(-1980., 260., 780.)
           Vec3(-2350., 280., -1180.) |]

    let convoyPose (t: float) : Vec3 * Quat * Vec3 =
        let n = convoyWaypoints.Length
        let u = (localTime t / Period) * float n
        let i0 = int (floor u) % n
        let i1 = (i0 + 1) % n
        let i2 = (i0 + 2) % n
        let ip = (i0 + n - 1) % n
        let s = u - floor u
        // Catmull-Rom für ruhige, große Kurvenfahrten des Schubverbands.
        let p0, p1, p2, p3 = convoyWaypoints.[ip], convoyWaypoints.[i0], convoyWaypoints.[i1], convoyWaypoints.[i2]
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
        let rot = Quat.lookRotation fwd Vec3.up
        pos, rot, fwd

    /// Geschaltete Lichtzeichen für SectorSights (Code >= 500).
    let lamp (code: int) (t: float) =
        let slot = code - 500
        let ph = phase t
        if slot < 12 then
            // Türkise Dalben-Leitreihe: ruhiger Puls, schneller in der Flut.
            let rate = if ph = TidePhase.Flut || ph = TidePhase.Hochwasser then 1.4 else 0.7
            0.35 + 0.65 * Math.Pow(max 0.0 (sin (t * rate - float slot * 0.55)), 2.0)
        elif slot < 24 then
            // AETHER-Eigentumsbojen um Nordergrund: langsames taktmäßiges Prüfleuchten.
            let step = int (t * 1.5) % 8
            if slot - 12 = step then 1.0 else 0.25
        else
            match ph with
            | TidePhase.Ebbe -> 0.45
            | TidePhase.Stauwasser -> 1.0
            | TidePhase.Flut -> 0.72 + 0.28 * sin (t * 2.5)
            | _ -> 0.35 + 0.65 * abs (sin (t * 5.0))
