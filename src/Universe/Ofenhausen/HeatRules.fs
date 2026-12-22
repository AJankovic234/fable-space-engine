namespace SpaceEngine

open System

/// Überdruck-Geysir in der Brennkammer (reine Funktion der Zeit, für Grafik & Schaden identisch).
type SlagGeyser =
    { Base: Vec3
      Top: Vec3
      Start: float
      Duration: float
      Seed: float }

/// Ereignisse in Ofenhausen (`slag-refinery`, Sektor 1).
type OfenEvent =
    | OfenOutlierBegins of SlagOutlier
    | OfenZoneChanged of title: string * detail: string
    | GeyserHit
    | GhostValveFound of Vec3
    | CrucibleBonus of Vec3
    | DrillPanReady of Vec3
    | DrillVentHit
    | FilterDelivered of units: int * stage: int * stageUp: bool
    | ValveReady of Vec3
    | ValveBlasted of Vec3 * double: bool
    | ValveDiverted of Vec3
    | SchachtEchoFound of Vec3
    | ZungeCooled of nest: Vec3 * double: bool
    | OverheatWarn

/// Laufende Umweltwirkung von Ofenhausen pro Frame.
type OfenEffects =
    { Carry: Vec3
      LaserCoolBonus: float
      LaserHeatPenalty: float
      ShieldDrain: float
      HullDrain: float
      Smoke: float
      HeatNote: string }

/// Umwelt-, Hitze- und Ortsregeln für Ofenhausen (Raffinerie Helios-IV, Sektor 1).
/// Bewusster Kontrast zu Gütsel: vertikaler Schmelztrichter (oben kühl, unten Glut),
/// räumlich wandernde Abstich-Welle, Ruß-Blindheit bei scharfem Gravidar, Tiegel-Konvoi
/// »Glutfluss«, Kühlsegel-Schatten, Druckablass-Dilemma und Filterbank »Dritte Lunge«.
[<RequireQualifiedAccess>]
module HeatRules =

    [<Literal>]
    let Sector = 1

    // --- Feste Ortskoordinaten (abgestimmt auf bestehende Tore, Hafen, Hephaistos & Traffic) ---
    let alteKrone = OfenLayout.alteKrone
    let kupferblock = OfenLayout.kupferblock
    let dritteLunge = OfenLayout.dritteLunge
    let brennkammer = OfenLayout.brennkammer
    let hephaistos = Vec3(0.0, -1200.0, 200.0)
    let abstichFeld = OfenLayout.abstichFeld
    let glueckAuf = OfenLayout.glueckAuf
    let schlackenZunge = OfenLayout.schlackenZunge
    let kuehlHalde = OfenLayout.kuehlHalde
    let pumpwerk = Vec3(970.0, -340.0, -1540.0)

    [<Literal>]
    let SmokeRadius = 680.0

    [<Literal>]
    let GeyserWarnTime = 1.2

    [<Literal>]
    let GeyserRadius = 38.0

    [<Literal>]
    let GeyserDamage = 22.0

    [<Literal>]
    let GeyserHeatSpike = 32.0

    [<Literal>]
    let FilterMark = "bau-dritte-lunge"

    [<Literal>]
    let SchachtEchoMark = "fund-schacht9-echo"

    /// Einheiten für Baustufen 1, 2 und 3 der Filterbank »Dritte Lunge«.
    let FilterStages = [| 8; 20; 36 |]

    [<Literal>]
    let FilterTitaniumPrice = 27

    [<Literal>]
    let FilterMedPrice = 62

    [<Literal>]
    let FilterCompletionBonus = 180

    [<Literal>]
    let HoverSpeed = 14.0

    [<Literal>]
    let FilterRange = 165.0

    [<Literal>]
    let DrillRange = 135.0

    [<Literal>]
    let ValveRange = 110.0

    [<Literal>]
    let ValveHoldSeconds = 6.0

    [<Literal>]
    let ValveBonusCredits = 95

    [<Literal>]
    let GhostReward = 140

    [<Literal>]
    let EchoReward = 110

    // --- Tiegel-Konvoi »Glutfluss« (gerichtete Bahn statt Gütsels Eis-Ellipse) ---
    let convoyCenter = Vec3(-640.0, -580.0, 140.0)
    let convoyA = Vec3(580.0, -320.0, 420.0)
    let convoyB = Vec3(-340.0, 120.0, -520.0)
    let convoyCount = 7
    let convoySpeed = 0.065 // Radiant/s → voller Umlauf ~97 s

    let convoyPoint (angle: float) = convoyCenter + convoyA * cos angle + convoyB * sin angle
    let convoyTangent (angle: float) = Vec3.normalize (convoyB * cos angle - convoyA * sin angle)

    /// Alle Tiegel auf ihrer Bahn zur Weltzeit `time`, mit Abkühlgrad 0 (heiß) .. 1 (kalt).
    let crucibles (time: float) =
        let tau = 2.0 * Math.PI
        Array.init convoyCount (fun i ->
            let a = (time * convoySpeed + float i * tau / float convoyCount) % tau
            let cooled = 0.5 - 0.5 * cos a // 0 bei Hephaistos (a≈0), 1 auf der kühlen Seite (a≈π)
            convoyPoint a, convoyTangent a, cooled)

    /// Leitposition des Konvois (der erste kühle Tiegel oder Tiegel 0) für Entdeckung & HUD.
    let leadCrucible (time: float) =
        let tau = 2.0 * Math.PI
        let a = (time * convoySpeed) % tau
        convoyPoint a

    /// Liegt der Punkt im Hitzeschatten direkt hinter einem Tiegel?
    let crucibleShadow (time: float) (p: Vec3) =
        crucibles time
        |> Array.tryPick (fun (pos, dir, cooled) ->
            let behind = pos - dir * 58.0
            let d = Vec3.distance p behind
            if d < 72.0 then
                let speed = Vec3.length (convoyA * sin (time * convoySpeed) * convoySpeed)
                Some (dir * max 12.0 speed, cooled)
            else None)

    // --- Überdruck-Geysire in der Brennkammer ---
    let private geyserPeriods = [| 3.2; 4.1 |]

    let private hash (n: float) =
        let s = sin (n * 127.1) * 43758.5453
        s - floor s

    let geyser (channel: int) (slot: float) : SlagGeyser option =
        let period = geyserPeriods.[channel]
        let start = (slot - float channel * 0.41) * period
        let seed = slot * 4.3 + float channel * 53.0
        if hash (seed + 0.5) < 0.32 then None
        else
            let angle = hash (seed + 0.1) * 2.0 * Math.PI
            let r = 80.0 + 440.0 * hash (seed + 0.2)
            let b = brennkammer + Vec3(cos angle * r, -260.0 + 120.0 * hash (seed + 0.3), sin angle * r)
            let h = 280.0 + 180.0 * hash (seed + 0.4)
            Some { Base = b; Top = b + Vec3(0.0, h, 0.0); Start = start; Duration = 1.1; Seed = seed }

    let private geyserSlot channel time = floor (time / geyserPeriods.[channel] + float channel * 0.41)

    let activeGeysers (time: float) =
        if SlagCycle.isColdTap time then []
        else
            [ for channel in 0 .. 1 do
                  match geyser channel (geyserSlot channel time) with
                  | Some g when time >= g.Start && time < g.Start + g.Duration -> yield g
                  | _ -> () ]

    let chargingGeysers (time: float) =
        if SlagCycle.isColdTap time then []
        else
            [ for channel in 0 .. 1 do
                  match geyser channel (geyserSlot channel time + 1.0) with
                  | Some g when g.Start - time <= GeyserWarnTime ->
                      yield g, 1.0 - (g.Start - time) / GeyserWarnTime
                  | _ -> () ]

    let hitsGeyser (g: SlagGeyser) (p: Vec3) =
        let ab = g.Top - g.Base
        let t = max 0.0 (min 1.0 (Vec3.dot (p - g.Base) ab / max 1e-6 (Vec3.lengthSq ab)))
        Vec3.distance p (g.Base + ab * t) <= GeyserRadius

    // --- Zonenabfragen (rein) ---
    let private sunDir = (Universe.sectorByIndex Sector).Atmosphere.SunDir

    /// Schattenseite hinter dem Gasometer »Alte Krone« und seinen Kühlsegeln.
    let inKroneShadow (p: Vec3) =
        let away = -sunDir
        let rel = p - alteKrone
        let along = Vec3.dot rel away
        if along < 25.0 || along > 420.0 then false
        else
            let perp = Vec3.length (rel - away * along)
            perp < 210.0

    /// Heiße Druckablass-Düse an der Unterseite von »Alte Krone« (Aufwind als Expresslift).
    let kroneVentPos = alteKrone + Vec3(0.0, -240.0, 0.0)

    let kroneUpdraft (p: Vec3) =
        let dx = p.X - alteKrone.X
        let dz = p.Z - alteKrone.Z
        let horiz = sqrt (dx * dx + dz * dz)
        if horiz < 85.0 && p.Y > alteKrone.Y - 620.0 && p.Y < alteKrone.Y + 60.0 then
            let k = max 0.0 (1.0 - horiz / 85.0)
            Vec3(0.0, 55.0 * k, 0.0)
        else Vec3.zero

    let inPumpCooling (p: Vec3) =
        SlagCycle.PumpRunning && Vec3.distance p pumpwerk < 240.0

    let inHephaistosShade (p: Vec3) =
        let d = Vec3.distance p hephaistos
        d >= 360.0 && d <= 560.0

    let inHephaistosCore (p: Vec3) =
        Vec3.distance p hephaistos < 340.0

    let inBrennkammer (p: Vec3) =
        Vec3.distance p brennkammer < SmokeRadius

    // Nur geschützte Innenräume kühlen. Die Renderkugeln schließen auch
    // Außenhaut, Türme und Rotor ein und wären als Schutzbereich zu groß.
    let inCopperLane (p: Vec3) =
        let d = p - kupferblock
        if Vec3.lengthSq d > 170.*170. then false
        else
            let q = Quat.rotateVec3 (Quat.conjugate Kupferblock.site.Rotation) d
            abs q.Z <= 160. && q.X*q.X + q.Y*q.Y < 48.*48.

    let inBellShade (p: Vec3) =
        let d = p - OfenLayout.glockengrund
        d.Y > -50. && d.Y < 74. && d.X*d.X + d.Z*d.Z < 185.*185.

    let inWaterShaft (p: Vec3) =
        let d = p - OfenLayout.taukranz
        abs d.Y < 260. && d.X*d.X + d.Z*d.Z < 96.*96.

    /// Der Kondensator zieht während Hochbrand und Abstich mehr Dampf ab.
    let downflow time =
        if SlagCycle.isColdTap time then 0.
        else
            match SlagCycle.phase time with
            | SlagPhase.HighBurn | SlagPhase.Tap -> 48.
            | _ -> 16.

    let atFilterBank (p: Vec3) =
        Vec3.distance p dritteLunge < FilterRange

    let atDrill (p: Vec3) =
        Vec3.distance p glueckAuf < DrillRange

    let atValve (p: Vec3) =
        Vec3.distance p abstichFeld < ValveRange

    let atSchlackenzunge (p: Vec3) =
        Vec3.distance p schlackenZunge < 210.0

    /// Baustufe der Filterbank (0..3).
    let filterStageFor (units: int) =
        FilterStages |> Array.filter (fun t -> units >= t) |> Array.length

    /// Dynamische Ruß-Dichte (0..1) für die Cockpit-Sicht; das Gravidar bleibt scharf!
    let smokeBlindness (sector: int) (p: Vec3) =
        if sector <> Sector then 0.0
        else
            let d = Vec3.distance p brennkammer
            let chamber =
                if d < SmokeRadius then
                    let k = 1.0 - d / SmokeRadius
                    min 0.85 (0.28 + 0.65 * k)
                else 0.0
            let blast =
                match SlagCycle.BlastCloud with
                | Some (c, rem) when rem > 0.0 ->
                    let bd = Vec3.distance p c
                    if bd < 260.0 then min 0.72 (0.72 * (1.0 - bd / 260.0) * min 1.0 (rem / 6.0)) else 0.0
                | _ -> 0.0
            max chamber blast

    /// Dynamischer Distanznebel für Ofenhausen: lichtet sich mit »Dritte Lunge« und in der Höhe.
    let sectorHaze (filterStage: int) (y: float) =
        let lift = max 0.0 (min 1.0 ((y + 900.0) / 1800.0))
        let clear = float filterStage * 300.0
        let struct (baseNear, baseFar) = Universe.haze Sector
        let near = baseNear + (lift - 0.5) * 950.0 + clear
        let far = baseFar + (lift - 0.5) * 3200.0 + clear * 1.1
        struct (near, far)

    /// Wärmerate in Prozentpunkten je Sekunde (negativ = Kühlung).
    let heatRate (p: Vec3) (time: float) (portPos: Vec3) (hasNullTakt: bool) =
        let cold = SlagCycle.isColdTap time
        let overburn = SlagCycle.isOverburn time
        // Dock-Schutzbereich kühlt schnell ab.
        if Vec3.distance p portPos < 280.0 then -40.0
        else
            let mutable rate =
                // Höhenschichtung: Oberdeck kühlt, Glutsohle heizt.
                if p.Y >= 450.0 then -12.0 - 10.0 * min 1.0 ((p.Y - 450.0) / 700.0)
                elif p.Y >= -350.0 then -4.0
                elif cold then -14.0
                else 3.0 + 7.0 * min 1.0 ((-p.Y - 350.0) / 900.0)
            if inKroneShadow p then rate <- rate - 36.0
            if inPumpCooling p then rate <- rate - 32.0
            if inCopperLane p then rate <- rate - 10.
            elif inBellShade p then rate <- -27.
            elif inWaterShaft p then rate <- -36.
            elif OfenSurvey.inBath p then rate <- -22.
            elif OfenSurvey.inMist p then rate <- -34.
            elif OfenTerrain.inChannel p then rate <- -38.
            elif not cold then
                let glow = OfenTerrain.radiation p
                if glow > 0. then rate <- rate + glow * (8. + 13. * SlagCycle.furnaceLevel time)
            if Vec3.lengthSq (kroneUpdraft p) > 0.0 then rate <- rate + 10.0
            if inHephaistosCore p && not cold then rate <- rate + 14.0
            elif inHephaistosShade p then rate <- rate - 14.0
            if inBrennkammer p && not cold then rate <- rate + 7.0
            if atSchlackenzunge p && not cold then
                match SlagCycle.phase time with
                | SlagPhase.Tap -> rate <- rate + (if overburn then 28.0 else 18.0)
                | SlagPhase.Cool -> rate <- rate + 4.0
                | _ -> ()
            match SlagCycle.wavePoint time with
            | Some wp ->
                let reach = if overburn then 310.0 else 190.0
                let d = Vec3.distance p wp
                if d < reach then rate <- rate + 26.0 * (1.0 - d / reach)
            | None -> ()
            match crucibleShadow time p with
            | Some (_, cooled) -> rate <- rate - (14.0 + 14.0 * cooled)
            | None -> ()
            // Null-Takt-Kühlung (Orlov · Schacht 9) reduziert jede positive Wärmezufuhr um 35 %.
            if rate > 0.0 && hasNullTakt then rate * 0.65 else rate

    /// Schichtet den Namen für die kurze Statusnotiz am Wärmestreifen.
    let heatNote (p: Vec3) (time: float) =
        if inKroneShadow p then "KÜHLSEGEL"
        elif inPumpCooling p then "KÜHLFAHNE"
        elif OfenSurvey.inBath p then "WERKSBAD"
        elif OfenSurvey.inMist p then "LÖSCHNEBEL"
        elif OfenTerrain.inChannel p then "GLASRIFF"
        elif not (SlagCycle.isColdTap time) && OfenTerrain.radiation p > 0. then "FEUERBRUCH"
        elif inCopperLane p then "WERKSGASSE"
        elif inBellShade p then "GLOCKENSCHATTEN"
        elif inWaterShaft p then (if downflow time > 0. then "FALLSTROM" else "KALTSCHACHT")
        elif inHephaistosShade p then "SCHATTENARM"
        elif (crucibleShadow time p).IsSome then "TIEGELSCHATTEN"
        elif Vec3.lengthSq (kroneUpdraft p) > 0.0 then "AUFWIND"
        elif (match SlagCycle.wavePoint time with Some wp -> Vec3.distance p wp < (if SlagCycle.isOverburn time then 310.0 else 190.0) | None -> false) then "ABSTICHWELLE"
        elif inBrennkammer p && not (SlagCycle.isColdTap time) then "RUßWAND"
        elif p.Y >= 450.0 then "OBERDECK"
        elif p.Y < -350.0 && not (SlagCycle.isColdTap time) then "GLUTSOHLE"
        else ""

    // --- Laufzeitzustand (Persistenz-Merker spiegelt Main.fs in Discovery.mark) ---
    let mutable Heat = 0.0
    let mutable FilterUnits = 0
    let mutable EchoFound = false
    let mutable GhostDoneCycle = -1
    let mutable private lastCycle : int option = None
    let mutable private lastZone = ""
    let mutable private overheatWarned = false
    let mutable private drillCycle = Int32.MinValue
    let mutable private drillHold = 0.0
    let mutable private drillHitCycle = Int32.MinValue
    let mutable private valveDoneCycle = Int32.MinValue
    let mutable private valveHold = 0.0
    let mutable private valveAnnounced = Int32.MinValue
    let mutable private zungeCycle = Int32.MinValue
    let mutable private crucibleCycle = Int32.MinValue
    let mutable private filterDelivery = 0.0
    let private geyserHandled = System.Collections.Generic.HashSet<float>()

    let none =
        { Carry = Vec3.zero
          LaserCoolBonus = 0.0
          LaserHeatPenalty = 0.0
          ShieldDrain = 0.0
          HullDrain = 0.0
          Smoke = 0.0
          HeatNote = "" }

    let reset () =
        Heat <- 0.0
        FilterUnits <- 0
        EchoFound <- false
        GhostDoneCycle <- -1
        lastCycle <- None
        lastZone <- ""
        overheatWarned <- false
        drillCycle <- Int32.MinValue
        drillHold <- 0.0
        drillHitCycle <- Int32.MinValue
        valveDoneCycle <- Int32.MinValue
        valveHold <- 0.0
        valveAnnounced <- Int32.MinValue
        zungeCycle <- Int32.MinValue
        crucibleCycle <- Int32.MinValue
        filterDelivery <- 0.0
        geyserHandled.Clear()
        SlagCycle.reset ()

    /// Prüft, ob das Druckablass-Ventil gerade offen steht.
    let valveOpen (time: float) =
        let c = SlagCycle.cycleIndex time
        let ph = SlagCycle.phase time
        not (SlagCycle.isColdTap time) && valveDoneCycle <> c && (ph = SlagPhase.HighBurn || ph = SlagPhase.Tap)

    /// Sprengt das Ventil (Option A des Druckablass-Dilemmas).
    let blastValve (time: float) =
        if not (valveOpen time) then false
        else
            valveDoneCycle <- SlagCycle.cycleIndex time
            valveHold <- 0.0
            SlagCycle.BlastCloud <- Some (abstichFeld, 20.0)
            true

    /// Pro Frame in Ofenhausen. Liefert Effekte und Ereignisse (Schaden, Pickups, Zahlungen trägt Main).
    let update
        (sector: int)
        (position: Vec3)
        (velocity: Vec3)
        (time: float)
        (dt: float)
        (titanium: int)
        (meds: int)
        (hasNullTakt: bool)
        (hasDemodulator: bool)
        (pumpDone: bool)
        (scanPressed: bool)
        : OfenEffects * OfenEvent list =
        SlagCycle.FilterStage <- filterStageFor FilterUnits
        SlagCycle.PumpRunning <- pumpDone
        if sector <> Sector then
            Heat <- 0.0
            lastZone <- ""
            SlagCycle.BlastCloud <- None
            none, []
        else
            let events = ResizeArray<OfenEvent>()
            let cycle = SlagCycle.cycleIndex time
            let ph = SlagCycle.phase time
            let hovering = Vec3.length velocity < HoverSpeed

            // Zykluswechsel + deterministischer Ausreißer.
            match lastCycle with
            | None ->
                lastCycle <- Some cycle
                SlagCycle.ActiveOutlier <- SlagCycle.rollOutlier cycle
                match SlagCycle.ActiveOutlier with
                | Some (GhostShift p) when GhostDoneCycle <> cycle + 1 ->
                    SlagCycle.GhostBeacon <- Some p
                | _ -> SlagCycle.GhostBeacon <- None
            | Some prev when prev <> cycle ->
                lastCycle <- Some cycle
                SlagCycle.ActiveOutlier <- SlagCycle.rollOutlier cycle
                SlagCycle.GhostBeacon <- None
                match SlagCycle.ActiveOutlier with
                | Some (GhostShift p as kind) when GhostDoneCycle <> cycle + 1 ->
                    SlagCycle.GhostBeacon <- Some p
                    events.Add(OfenOutlierBegins kind)
                | Some kind -> events.Add(OfenOutlierBegins kind)
                | None -> ()
            | Some _ -> ()

            // Rußwolke nach gesprengtem Ventil abbauen.
            match SlagCycle.BlastCloud with
            | Some (c, rem) ->
                if rem - dt <= 0.0 then SlagCycle.BlastCloud <- None
                else SlagCycle.BlastCloud <- Some (c, rem - dt)
            | None -> ()

            // Schwarzschicht-Ventil gefunden?
            match SlagCycle.GhostBeacon with
            | Some gp when Vec3.distance position gp < 85.0 ->
                SlagCycle.GhostBeacon <- None
                GhostDoneCycle <- cycle + 1
                events.Add(GhostValveFound gp)
            | _ -> ()

            // Rumpfhitzelast fortschreiben.
            let port = (Universe.sectorByIndex Sector).Outpost.Position
            let rate = heatRate position time port hasNullTakt
            Heat <- max 0.0 (min 100.0 (Heat + rate * dt))
            if Heat >= 82.0 && not overheatWarned then
                overheatWarned <- true
                events.Add OverheatWarn
            elif Heat < 60.0 then
                overheatWarned <- false

            // Zonenmeldung beim Einflug.
            let zone, title, detail =
                if inKroneShadow position then "krone-shade", "KÜHLSEGEL · ALTE KRONE", "Tiefster Kältepunkt im Sektor. Hitze fällt ab, Laser kühlen 30 % schneller."
                elif Vec3.lengthSq (kroneUpdraft position) > 0.0 then "krone-vent", "DRUCKABLASS · ALTE KRONE", "Heißer Aufwind trägt dich direkt ins Oberdeck."
                elif inPumpCooling position then "pump-cool", "KÜHLFAHNE · DICKE LUFT", "Die zweite Pumpe läuft. Hier wird die Hülle rasch kalt."
                elif inCopperLane position then "kupfer", "KUPFERBLOCK · WERKSGASSE", "Im Schutz der Platten kühlt der Rumpf. Die Rohrseilbahn kreuzt über dir."
                elif inBellShade position then "glocken", "GLOCKENGRUND · STRAHLUNGSSCHILD", "Zwischen den vier Glocken bist du im Kühlen. Über den Rand beginnt wieder die Glutsohle."
                elif inWaterShaft position then "tau", "TAUKRANZ · KALTSCHACHT", "Der Dampf zieht dich abwärts. Im Hochbrand und beim Abstich wird der Sog dreimal so stark."
                elif inBrennkammer position then "brennkammer", "BRENNKAMMER · RUßWAND", "Sicht weg, Gravidar scharf. Auf schäumende Überdruck-Geysire achten."
                elif atFilterBank position then "dritte-lunge", "FILTERBANK · DRITTE LUNGE", "Titanschrott oder Med-Module langsam einspeisen. Jede Stufe klärt die Luft."
                elif atDrill position then "glueck-auf", "SCHLACKEBOHRER · GLÜCK AUF", "In der Beschickung still halten für Guss-Pfannen. Im Abstich wird es heiß."
                elif atSchlackenzunge position then "zunge", "SCHLACKENZUNGE", "Im Abstich glühend heiß. In der Abkühlung reißt die Kruste für Reicherz auf."
                elif (crucibleShadow time position).IsSome then "crucible", "TIEGELSCHATTEN · GLUTFLUSS", "Im Windschatten hinter dem Tiegel treibst du geschützt und kühl mit."
                elif inHephaistosShade position then "heph-shade", "SCHATTENARME · HEPHAISTOS", "Zwischen den Fachwerkarmen kühlt der Rumpf ab."
                elif inHephaistosCore position then "heph-core", "VAKUUMSCHMELZE · HEPHAISTOS", "Hohe Strahlungshitze am Ofenkern."
                else
                    match OfenTerrain.approach position with
                    | Some site -> site.Name,site.Name.ToUpperInvariant(),site.Role
                    | None -> "", "", ""
            if zone <> lastZone then
                lastZone <- zone
                if zone <> "" then events.Add(OfenZoneChanged (title, detail))

            // Überdruck-Geysire in der Brennkammer.
            if inBrennkammer position || Vec3.distance position brennkammer < SmokeRadius + 400.0 then
                if geyserHandled.Count > 48 then geyserHandled.Clear()
                for g in activeGeysers time do
                    if hitsGeyser g position && geyserHandled.Add g.Seed then
                        Heat <- min 100.0 (Heat + GeyserHeatSpike)
                        events.Add GeyserHit

            // RT-9-Demodulator öffnet die stumme Schichtmarke aus Schacht 9 in der Brennkammer (R8).
            if hasDemodulator && inBrennkammer position && not EchoFound && scanPressed then
                EchoFound <- true
                events.Add(SchachtEchoFound position)

            // Schlackebohrer »Glück auf«: Guss-Pfanne in der Beschickung, Hitze im Abstich.
            if atDrill position then
                if ph = SlagPhase.Tap && not (SlagCycle.isColdTap time) && drillHitCycle <> cycle then
                    drillHitCycle <- cycle
                    Heat <- min 100.0 (Heat + 28.0)
                    events.Add DrillVentHit
                elif hovering && ph = SlagPhase.Feeding && drillCycle <> cycle then
                    drillHold <- drillHold + dt
                    if drillHold >= 2.0 then
                        drillHold <- 0.0
                        drillCycle <- cycle
                        events.Add(DrillPanReady position)
                else drillHold <- 0.0
            else drillHold <- 0.0

            // Schlackenzunge: im Abkühl-Fenster reißt die Kruste für Reicherz auf.
            if atSchlackenzunge position && ph = SlagPhase.Cool && zungeCycle <> cycle then
                zungeCycle <- cycle
                events.Add(ZungeCooled (schlackenZunge, SlagCycle.isOverburn time))

            // Tiegel-Konvoi »Glutfluss«: kleiner Krustenfund einmal je Zyklus im Windschatten.
            match crucibleShadow time position with
            | Some (_, cooled) when cooled > 0.65 && crucibleCycle <> cycle ->
                crucibleCycle <- cycle
                events.Add(CrucibleBonus position)
            | _ -> ()

            // Druckablass-Dilemma (R12) am Abstichfeld.
            if valveOpen time then
                if valveAnnounced <> cycle then
                    valveAnnounced <- cycle
                    events.Add(ValveReady abstichFeld)
                if atValve position then
                    if scanPressed && blastValve time then
                        events.Add(ValveBlasted (abstichFeld, SlagCycle.isOverburn time))
                    elif hovering then
                        valveHold <- valveHold + dt
                        if valveHold >= ValveHoldSeconds then
                            valveDoneCycle <- cycle
                            valveHold <- 0.0
                            events.Add(ValveDiverted abstichFeld)
                    else valveHold <- 0.0
                else valveHold <- 0.0
            else valveHold <- 0.0

            // Filterbank »Dritte Lunge«: Titanschrott (1 Pt) & Med-Module (2 Pt) sanieren die Luft.
            let delivered = FilterUnits
            let beforeStage = filterStageFor delivered
            if atFilterBank position && hovering && (titanium > 0 || meds > 0) && beforeStage < FilterStages.Length then
                filterDelivery <- filterDelivery + 2.0 * dt
                if filterDelivery >= 1.0 then
                    filterDelivery <- filterDelivery - 1.0
                    let useMed = meds > 0
                    let pts = if useMed then 2 else 1
                    let total = delivered + pts
                    FilterUnits <- total
                    let afterStage = filterStageFor total
                    SlagCycle.FilterStage <- afterStage
                    events.Add(FilterDelivered ((if useMed then -1 else 1), afterStage, afterStage > beforeStage))
            else filterDelivery <- 0.0

            let carry =
                if inWaterShaft position then -Vec3.up * downflow time
                else kroneUpdraft position + (match crucibleShadow time position with Some (v, _) -> v | None -> Vec3.zero)
            let laserHeatPenalty =
                if Heat > 50.0 then 0.25 * min 1.0 ((Heat - 50.0) / 30.0) else 0.0
            let shieldDrain =
                if Heat > 80.0 then 6.0 * min 1.0 ((Heat - 80.0) / 20.0) else 0.0
            let hullDrain =
                if Heat > 88.0 then 2.5 * min 1.0 ((Heat - 88.0) / 12.0) else 0.0
            let effects =
                { Carry = carry
                  LaserCoolBonus = (if inKroneShadow position then 0.30 else 0.0)
                  LaserHeatPenalty = laserHeatPenalty
                  ShieldDrain = shieldDrain
                  HullDrain = hullDrain
                  Smoke = smokeBlindness sector position
                  HeatNote = heatNote position time }
            effects, List.ofSeq events
