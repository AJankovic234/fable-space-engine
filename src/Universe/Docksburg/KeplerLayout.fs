namespace SpaceEngine

open System

/// Gemeinsame Koordinaten, Taktgeber, Ausreißer und Bewegungen für Docksburg
/// (Orbitalwerft Kepler-07, Sektor 3). 360°- und 3D-Höhenverteilung über drei
/// Entdeckungsringe (Innen 0,3–2,0 km · Mittel 2,1–4,0 km · Eis-Horizont 4,4–6,2 km).
[<RequireQualifiedAccess>]
module KeplerLayout =
    let sector = 3
    let private v x y z = Vec3(x, y, z)

    // Bestehende Fixpunkte (unverändert für 100 % Save-, Blockade- und Seizure-Kompatibilität)
    let port = v 0. 40. -560.
    let k0412 = v -650. 30. -650.
    let jahrnull = v 0. -40. 60.
    let kaiOst = v 700. -40. -300.
    let feierabend = v 380. -40. -420.
    let spantlagerB = port + v -310. 90. -75.
    let nullmass = port + v -1330. 420. -730.
    let dockB = port + v 1960. 370. -2160.
    let marga = port + v 3260. -490. 2170.

    // Option-B-Sprungtore (exakt gespiegelt in Universe.fs)
    let gateHelios = v -2680. -120. 2320.
    let gateDrift = v 1980. -80. 2860.
    let gateMorgenlicht = v 0. 190. -3780.

    // Wohnwelten, große Wegmarken und Natur-Rahmen (sauber entzerrt über alle 8 Oktanten!)
    let nullBogen = v 0. 55. -1980.
    let nietstadt = v 1640. 440. -580.
    let eiswarte = v -1780. -340. 1940.
    let ruhrmark = v 120. 480. 1320. // NEU: 240 m Signal-Kran mit schwenkendem Leuchtturm-Strahl (Süd-Mitte)
    let spaltenfeld = v -3820. -120. -560.
    let bruchlinie = v 4120. -260. 2240.
    let frostKrater = v 2940. 760. -4480.
    let eiskante = v -1400. -940. 5400.

    // Die 5 Außenbereiche (4,7–6,1 km)
    let teststand09 = v -4680. -120. -620.
    let karussell = v 4980. -160. 1280.
    let stilleHelling = v -3480. 860. -4120.
    let zaehlhof = v 4960. 420. -3180.
    let eisDrydock = v -2280. -1180. 4960.

    // Die 8 + 3 = 11 kreativen Sonder-POIs (sauber auf 360° & 3 Höhenstufen verteilt!)
    let klarspueler = v 1980. 380. -320.
    let drehstuhl = v -2240. 240. -120.
    let schalter14 = v 1920. -140. 780.
    let risspruefung = v 2920. -220. -1460.
    let lotUndSchnur = v -2680. 580. -2060.
    let brueckenkopf = v -1280. 1240. -3520.
    let morgensternStart = v 3560. -340. 1080.
    let heimweh = v -620. -760. 4680.

    // Drei brandneue Werft-Erfindungen für die vorher freien 3D-Oktanten:
    let waagschale07 = v 1480. 1080. -4080. // NNO Hoch-Orbit: 340 m schwingendes Schwerkraft-Pendel!
    let druckprobe11 = v 960. -680. 3740.   // Süd-Tiefraum: 320 m Vakuum-Prüfkugel mit bewegten Schotten + 125 % Schild-Overcharge!
    let blindgaenger04 = v -3480. 560. 640. // WNW Hochraum: Orbitaler Schießstand mit 5 kreisenden Zielscheiben + Overdrive!

    // Groß-Wunder: geheimes Dock 00, Himmels-Treppe »Kabel 0«, Werft-Regatta »Eichkurs«
    let dock00 = v 0. -270. -560.
    let kabel0Head = v -1620. -260. 2320.
    let kabel0Mid = v -1620. -960. 2320.
    let kabel0Deep = v -1620. -1760. 2320.

    // 5 sequenzielle Ringe für den Schlepper-Eichkurs (Null-Bogen -> Spaltenfeld)
    let eichkursRings =
        [| v 0. 55. -1980.
           v -740. 110. -1740.
           v -1520. 80. -1420.
           v -2340. 10. -1040.
           v -3140. -80. -640. |]

    // 7 monumentale 00-AE-Bögen entlang der Null-Achse
    let nullAchseArches =
        [| v 0. 180. -3520.
           v 0. 150. -2920.
           v 0. 125. -2420.
           v 0. 55. -1980.
           v 0. 80. -1280.
           v 0. -10. 640.
           v 0. -90. 1420. |]

    // 3 alte Schablone-07-Tafeln (Easter Egg, PlayerMeshes-Kanon)
    let schablone07 = [| k0412 + v 0. 75. 0.; jahrnull + v 0. 60. 0.; marga + v 0. 45. 0. |]

    // Koordinaten der 3 inneren Ringe in Projekt Brückenkopf (lokal: Bug -> Reaktor -> Brücke)
    let brueckenkopfRings =
        [| brueckenkopf + v 0. 0. -270.
           brueckenkopf + v 0. 0. 0.
           brueckenkopf + v 0. 0. 260. |]

    // 380-m-Rumpfsektion »Langer Kerl« (Helling-Zug)
    let hellingWaypoints = [| kaiOst + v 0. 90. 0.; k0412 + v 0. 110. 0.; jahrnull + v 0. 110. 0. |]

    // 4×5×2 = 40 Drohnen im Zählhof »Archiv 412«
    let droneGridOffsets =
        [| for ix in 0..3 do
               for iy in 0..4 do
                   for iz in 0..1 ->
                       v ((float ix - 1.5) * 62.) ((float iy - 2.0) * 48.) ((float iz - 0.5) * 90.) |]

type KeplerPhase =
    | Kranschicht = 0
    | PruefIntervall = 1
    | Schweissfenster = 2
    | AblieferPause = 3

type KeplerOutlier =
    | KeplerNormal = 0
    | Blackout03AE = 1
    | WeldStorm = 2
    | ReleaseSignal = 3

/// Werfttakt von Docksburg (240 s). Lampencodes 300..339 liegen getrennt von
/// ShiftClock (1..39), SlagCycle (101..131) und EchoCycle (200..239).
[<RequireQualifiedAccess>]
module KeplerCycle =
    let period = 240.0

    [<Literal>]
    let LampBase = 300

    [<Literal>]
    let LampNullBogen = 301

    [<Literal>]
    let LampAxis = 302

    [<Literal>]
    let LampWeld = 303

    [<Literal>]
    let LampScan = 304

    [<Literal>]
    let LampRelease = 305

    [<Literal>]
    let LampLaunch = 306

    // Laufzeitzustand (gespiegelt durch Main.fs aus KeplerRules)
    let mutable BuildStage = 0
    let mutable ReleaseBeacon = false
    let mutable ManualLaunchTime = -1000.0
    let mutable Dock00Lit = false
    let mutable EilspurOpen = false

    let cycle time = int (floor (max 0.0 time / period))
    let phaseTime time = ((time % period) + period) % period

    let phase time =
        let t = phaseTime time
        if t < 85.0 then KeplerPhase.Kranschicht
        elif t < 145.0 then KeplerPhase.PruefIntervall
        elif t < 205.0 then KeplerPhase.Schweissfenster
        else KeplerPhase.AblieferPause

    let phaseLabel = function
        | KeplerPhase.Kranschicht -> "KRANSCHICHT"
        | KeplerPhase.PruefIntervall -> "PRÜF-INTERVALL"
        | KeplerPhase.Schweissfenster -> "SCHWEISSFENSTER"
        | _ -> "ABLIEFER-PAUSE"

    let outlier time =
        let c = cycle time
        let h = sin (float c * 91.73 + 2.17) * 43758.5453
        let r = h - floor h
        if r < 0.09 then KeplerOutlier.Blackout03AE
        elif r < 0.18 then KeplerOutlier.WeldStorm
        elif r < 0.27 then KeplerOutlier.ReleaseSignal
        else KeplerOutlier.KeplerNormal

    let isBlackout time = outlier time = KeplerOutlier.Blackout03AE
    let isWeldStorm time = outlier time = KeplerOutlier.WeldStorm
    let isRelease time = outlier time = KeplerOutlier.ReleaseSignal

    let scanActive time =
        phase time = KeplerPhase.PruefIntervall && not (isBlackout time)

    /// Ticket-Nr. von Schalter 14 (1..3 im Takt, 0 = frei während Abliefer-Pause / Stromausfall).
    let ticketSlot time =
        if isBlackout time then 0
        else
            match phase time with
            | KeplerPhase.Kranschicht -> 1
            | KeplerPhase.PruefIntervall -> 2
            | KeplerPhase.Schweissfenster -> 3
            | _ -> 0

    /// Dynamischer Eis-Gegenglanz der Eiswelt während des Schweißfensters (0..1).
    let glintIntensity time =
        let t = phaseTime time
        if t >= 145.0 && t <= 205.0 then
            let u = (t - 145.0) / 60.0
            sin (u * Math.PI)
        else 0.0

    /// Reif-Schauer-Stärke an Eiskante & Frost-Krater (0..1).
    let frostShower time (pos: Vec3) =
        let nearEdge = max 0.0 (1.0 - Vec3.distance pos KeplerLayout.eiskante / 2200.0)
        let nearCrater = max 0.0 (1.0 - Vec3.distance pos KeplerLayout.frostKrater / 1200.0)
        max nearEdge nearCrater * (0.55 + 0.45 * sin (time * 0.23))

    /// Großer Stapellauf: alle 2 Zyklen (8 Min.) oder manuell nach Stufe 3 von 0412.
    let launchProgress time =
        let manualAge = time - ManualLaunchTime
        if manualAge >= 0.0 && manualAge < 75.0 then Some (manualAge / 75.0, true)
        else
            let mod2 = ((time % (period * 2.0)) + period * 2.0) % (period * 2.0)
            if mod2 >= 20.0 && mod2 < 95.0 then Some ((mod2 - 20.0) / 75.0, false)
            else None

    let launchHullPos time =
        launchProgress time
        |> Option.map (fun (u, isManual) ->
            let start = KeplerLayout.port + Vec3(0., 35., -200.)
            let target = KeplerLayout.gateMorgenlicht + Vec3(0., -10., 120.)
            Vec3.lerp start target (u * u * 0.45 + u * 0.55), isManual, u)

    /// 380-m-Helling-Zug zwischen Werftkai Ost, Kiellegung 0412 und Rumpf Jahrnull.
    let hellingZugPose time =
        let pts = KeplerLayout.hellingWaypoints
        let span = 180.0
        let u = (((time % span) + span) % span) / span
        let seg = u * 3.0
        let i = int (floor seg) % 3
        let j = (i + 1) % 3
        let t = seg - floor seg
        let ease = t * t * (3.0 - 2.0 * t)
        let p = Vec3.lerp pts.[i] pts.[j] ease
        let dir = pts.[j] - pts.[i]
        p, Quat.lookRotation dir Vec3.up

    /// UNIT-00: die 41. entlaufene Drohne streift weit über die Werft.
    let unit00Pos time =
        let a = time * 0.042
        Vec3(1200. * cos a - 400., 340. + 220. * sin (a * 1.7), -1100. + 1650. * sin a)

    /// Puls-Schubwind von Teststand 09 (alle 28 s: 4 s Vorwarnung, 6 s 60 m/s Wind).
    let teststandState time =
        let u = ((time % 28.0) + 28.0) % 28.0
        if u < 4.0 then 1
        elif u < 10.0 then 2
        else 0

    /// 3 wandernde Magnet-Fangringe am Schrott-Karussell.
    let karussellRings time =
        Array.init 3 (fun i ->
            let a = time * 0.24 + float i * (2.0 * Math.PI / 3.0)
            KeplerLayout.karussell + Vec3(cos a * 118.0, 18.0 * sin (a * 2.0), sin a * 118.0))

    /// 2 aktive Scanner-Kegel im Zählhof »Archiv 412« (12 s hin, 12 s zurück).
    let zaehlhofScanners time =
        let s = sin (time * (Math.PI / 12.0))
        let z1 = KeplerLayout.zaehlhof + Vec3(s * 96.0, 24.0, -45.0)
        let z2 = KeplerLayout.zaehlhof + Vec3(-s * 96.0, -24.0, 45.0)
        [| z1; z2 |]

    /// Waagschale 07 (340 m Schwerkraft-Pendel): Neigung in Radiant (±28°, 24-s-Takt).
    /// Im Lot (grünes Fenster ~2,15 s alle 12 s), wenn |sin| <= 0,28.
    let waagschaleAngle (locked: bool) time =
        if locked then 0.0
        else 0.48 * sin (time * (Math.PI / 12.0))

    let waagschaleBalanced (locked: bool) time =
        locked || abs (sin (time * (Math.PI / 12.0))) <= 0.28

    /// Druckprobe 11 (320 m Vakuum-Prüfkugel): 24-s-Schott-Takt (0 = offen, 1 = Warnung, 2 = zu).
    let druckprobeState (lockedOpen: bool) time =
        if lockedOpen then 0
        else
            let u = ((time % 24.0) + 24.0) % 24.0
            if u < 9.0 then 0
            elif u < 12.0 then 1
            else 2

    /// Schießstand »Blindgänger 04«: 5 kreisende, gepanzerte Schießscheiben auf konzentrischen Ringen.
    let blindgaengerTargets time =
        Array.init 5 (fun i ->
            let r = 135.0 + float i * 44.0
            let dir = if i % 2 = 0 then 1.0 else -1.0
            let speed = (0.34 - float i * 0.035) * dir
            let a = time * speed + float i * 1.25
            KeplerLayout.blindgaenger04 + Vec3(cos a * r, sin (a * 1.5) * 34.0, sin a * r))

    /// Signal-Kran »Ruhrmark«: langsam schwenkende Leuchtturm-Richtung über Docksburg.
    let ruhrmarkSweep time =
        let a = time * 0.22
        Vec3.normalize (Vec3(cos a, -0.16, sin a))

    let lamp code time =
        let t = phaseTime time
        let blackout = isBlackout time
        match code with
        | LampNullBogen -> if blackout then 0.14 else 0.72 + 0.28 * sin (time * 2.4)
        | LampAxis ->
            if EilspurOpen then 0.85 + 0.15 * sin (time * 3.1)
            elif blackout then 0.10
            else 0.45 + 0.25 * sin (time * 1.4 + float code)
        | LampWeld ->
            let mul = if isWeldStorm time then 1.0 elif phase time = KeplerPhase.Schweissfenster then 0.78 else 0.12
            let flash = max 0.0 (sin (time * 21.0) * sin (time * 13.7))
            mul * (0.2 + 0.8 * flash)
        | LampScan ->
            if scanActive time then 0.4 + 0.6 * abs (sin (time * 4.2))
            else 0.08
        | LampRelease ->
            if isRelease time || ReleaseBeacon then 0.35 + 0.65 * abs (sin (time * 3.6))
            else 0.0
        | LampLaunch ->
            match launchProgress time with
            | Some _ -> 0.55 + 0.45 * abs (sin (time * 5.0))
            | None -> if t > 205.0 then 0.18 else 0.35
        | _ -> 0.35
