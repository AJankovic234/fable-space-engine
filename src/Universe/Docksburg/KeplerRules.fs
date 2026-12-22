namespace SpaceEngine

open System

/// Reine Spielregeln von Docksburg (Sektor 3 · Orbitalwerft Kepler-07).
/// Persistiert genau 3 Merker in Discovery (11/16 belegt → 14/16 gesamt, alle Werte < 100.000):
///   - "kb-bau"    : 0..32   (3 Baustufen Kiellegung 0412: 8 / 18 / 32)
///   - "kb-flags"  : 15 Bits (0..32767 < 100000)
///   - "kb-wunder" : bestTenths * 16 + bits (max 9615 << 100000)
[<RequireQualifiedAccess>]
module KeplerRules =
    [<Literal>]
    let BuildMark = "kb-bau"

    [<Literal>]
    let FlagsMark = "kb-flags"

    [<Literal>]
    let WondersMark = "kb-wunder"

    // kb-flags Bits (0..14)
    [<Literal>]
    let BitDockBDelete = 0
    [<Literal>]
    let BitDockBMirror = 1
    [<Literal>]
    let BitTeststand = 2
    [<Literal>]
    let BitKarussell = 3
    [<Literal>]
    let BitStilleHelling = 4
    [<Literal>]
    let BitZaehlhof = 5
    [<Literal>]
    let BitEisDrydock = 6
    [<Literal>]
    let BitFreigabe = 7
    [<Literal>]
    let BitDrehstuhl = 8
    [<Literal>]
    let BitLotUndSchnur = 9
    [<Literal>]
    let BitRisspruefung = 10
    [<Literal>]
    let BitMorgenstern = 11
    [<Literal>]
    let BitBrueckenkopf = 12
    [<Literal>]
    let BitHeimweh = 13
    [<Literal>]
    let BitPassActive = 14
    [<Literal>]
    let BitWaagschale = 15

    // kb-wunder Bits (0..5) + Eichkurs-Bestzeit in Zehntelsekunden * 64 (max 450*64+63 = 28.863 << 100.000)
    [<Literal>]
    let WunderKabel0 = 0
    [<Literal>]
    let WunderEilspur = 1
    [<Literal>]
    let WunderDock00 = 2
    [<Literal>]
    let WunderUnit00 = 3
    [<Literal>]
    let WunderDruckprobe = 4
    [<Literal>]
    let WunderBlindgaenger = 5

    // Laufzeitzustand (wird bei Laden / Neustart / Sektorwechsel zurückgesetzt)
    let mutable ScanStress = 0.0
    let mutable ImmunityLeft = 0.0
    let mutable GlideLeft = 0.0
    let mutable LaserIced = false
    let mutable WinchLeft = 0.0
    let mutable CatapultCooldown = 0.0
    let mutable PrismBumpCooldown = 0.0
    let mutable TapCooldown = 0.0
    let mutable SchalterHold = 0.0
    let mutable WaagschaleHold = 0.0
    let mutable DruckprobeHold = 0.0
    let mutable RangeActive = false
    let mutable RangeTimer = 0.0
    let mutable RangeHits = 0
    let mutable RuhrmarkCooldown = 0.0
    let mutable Unit00EscortLeft = 0.0
    let mutable Unit00ScaredLeft = 0.0
    let mutable KarussellHold = 0.0
    let mutable DockBHold = 0.0
    let mutable BuildTimer = 0.0
    let mutable EichkursActive = false
    let mutable EichkursRing = 0
    let mutable EichkursElapsed = 0.0
    let mutable MorgensternPos = KeplerLayout.morgensternStart
    let mutable MorgensternVel = Vec3.zero
    let mutable PrismSteps = [| 1; 2; 1 |] // 0 = ausgerichtet
    let mutable RissTapped = 0
    let mutable FrostSeals = 0
    let mutable HoloRings = 0
    let mutable KabelCabins = 0
    let mutable SchabloneSeen = 0
    let mutable PreviousCycle = -1
    let mutable TelescopeTarget = ""

    let reset () =
        ScanStress <- 0.0
        ImmunityLeft <- 0.0
        GlideLeft <- 0.0
        LaserIced <- false
        WinchLeft <- 0.0
        CatapultCooldown <- 0.0
        PrismBumpCooldown <- 0.0
        TapCooldown <- 0.0
        SchalterHold <- 0.0
        WaagschaleHold <- 0.0
        DruckprobeHold <- 0.0
        RangeActive <- false
        RangeTimer <- 0.0
        RangeHits <- 0
        RuhrmarkCooldown <- 0.0
        Unit00EscortLeft <- 0.0
        Unit00ScaredLeft <- 0.0
        KarussellHold <- 0.0
        DockBHold <- 0.0
        BuildTimer <- 0.0
        EichkursActive <- false
        EichkursRing <- 0
        EichkursElapsed <- 0.0
        MorgensternPos <- KeplerLayout.morgensternStart
        MorgensternVel <- Vec3.zero
        PrismSteps <- [| 1; 2; 1 |]
        RissTapped <- 0
        FrostSeals <- 0
        HoloRings <- 0
        KabelCabins <- 0
        SchabloneSeen <- 0
        PreviousCycle <- -1
        TelescopeTarget <- ""
        KeplerCycle.ReleaseBeacon <- false
        KeplerCycle.ManualLaunchTime <- -1000.0

    let private read = Discovery.mark
    let private store = Discovery.setMark
    let hasFlag bit = (read FlagsMark &&& (1 <<< bit)) <> 0
    let private setFlag bit = store FlagsMark (read FlagsMark ||| (1 <<< bit))
    let private clearFlag bit = store FlagsMark (read FlagsMark &&& ~~~(1 <<< bit))
    let hasWunder bit = (read WondersMark &&& (1 <<< bit)) <> 0
    let private setWunder bit =
        let cur = read WondersMark
        store WondersMark (cur ||| (1 <<< bit))
    let bestEichkursTenths () = read WondersMark >>> 6
    let private saveBestTenths tenths =
        let clamped = max 1 (min 1500 tenths)
        let bits = read WondersMark &&& 63
        let prev = bestEichkursTenths ()
        if prev = 0 || clamped < prev then store WondersMark (clamped * 64 + bits)

    let buildTotal () = read BuildMark
    let buildStage (total: int) =
        if total >= 32 then 3
        elif total >= 18 then 2
        elif total >= 8 then 1
        else 0

    let syncCycleState () =
        KeplerCycle.BuildStage <- buildStage (buildTotal ())
        KeplerCycle.Dock00Lit <- hasWunder WunderDock00
        KeplerCycle.EilspurOpen <- hasWunder WunderEilspur
        // R11: Angedocktes Bugwappen »Morgenstern« bleibt auch nach Reload an Marga.
        if hasFlag BitMorgenstern then
            MorgensternPos <- KeplerLayout.marga + Vec3(0., 0., -80.)
            MorgensternVel <- Vec3.zero

    let prismAligned () = PrismSteps |> Array.forall ((=) 0)

    /// Echte, je Prisma-Stellung gebrochene Laser-Segmente an »Lot & Schnur«.
    let lotBeamSegments () : (Vec3 * Vec3)[] =
        let p0 = KeplerLayout.lotUndSchnur + Vec3(-140., 18., 0.)
        let p1 = KeplerLayout.lotUndSchnur + Vec3(0., 42., 48.)
        let p2 = KeplerLayout.lotUndSchnur + Vec3(120., 12., -32.)
        let sensor = KeplerLayout.lotUndSchnur + Vec3(160., -45., 0.)
        let stray i step =
            let a = float step * (Math.PI * 0.36) + float i * 0.45
            Vec3(cos a * 115., 35. + sin a * 48., sin (a * 1.3) * 95.)
        if hasFlag BitLotUndSchnur || prismAligned () then
            [| p0, p1; p1, p2; p2, sensor |]
        elif PrismSteps.[0] <> 0 then
            [| p0, p0 + stray 0 PrismSteps.[0] |]
        elif PrismSteps.[1] <> 0 then
            [| p0, p1; p1, p1 + stray 1 PrismSteps.[1] |]
        else
            [| p0, p1; p1, p2; p2, p2 + stray 2 PrismSteps.[2] |]
    let unit00GuidePos time =
        if Unit00ScaredLeft > 0.0 then KeplerLayout.zaehlhof
        else KeplerCycle.unit00Pos time

    let frostSealOffsets = [| Vec3(-78., 0., 34.); Vec3(78., 0., 34.); Vec3(0., 72., -24.) |]
    let crackedPlateIndex = 2

    type Effects =
        { Survey: string option
          Consumed: bool
          Credits: int
          Titanium: int
          Cores: int
          FuelCells: int
          NavData: int
          ConsumeTitanium: int
          ConsumeCores: int
          Shield: float
          ShieldOvercharge: float
          OverdriveBonus: float
          HullRepair: float
          Impulse: Vec3
          Frost: float
          Glint: float
          GlideBoost: bool
          SpawnDrone: bool
          WarningFlash: bool
          Note: string
          Warning: bool
          Message: string
          RadioCall: string
          RadioText: string
          TelescopeHint: string
          Outlier: bool }

    let private emptyEffects =
        { Survey = None; Consumed = false; Credits = 0; Titanium = 0; Cores = 0; FuelCells = 0; NavData = 0
          ConsumeTitanium = 0; ConsumeCores = 0; Shield = 0.0; ShieldOvercharge = 0.0; OverdriveBonus = 0.0; HullRepair = 0.0; Impulse = Vec3.zero
          Frost = 0.0; Glint = 0.0; GlideBoost = false; SpawnDrone = false; WarningFlash = false
          Note = ""; Warning = false; Message = ""; RadioCall = ""; RadioText = ""
          TelescopeHint = ""; Outlier = false }

    let private near (p: Vec3) c r = Vec3.distanceSq p c <= r * r

    /// Schuss-Treffer aus Main.fs (oder Tests) auf Frost-Siegel, Rissprüfung-Platten,
    /// Lot-&-Schnur-Prismen oder UNIT-00.
    let registerShot (hit: Vec3) (phaseRailgun: bool) (time: float) : string * int * int * int * bool =
        let mutable msg = ""
        let mutable cr = 0
        let mutable ti = 0
        let mutable nav = 0
        let mutable scared = false

        // Eis-Drydock Frost-Siegel
        if not (hasFlag BitEisDrydock) && near hit KeplerLayout.eisDrydock 180.0 then
            let hitSeal =
                frostSealOffsets |> Array.tryFindIndex (fun off -> near hit (KeplerLayout.eisDrydock + off) 28.0)
            match hitSeal with
            | Some i ->
                if phaseRailgun then FrostSeals <- 7
                else FrostSeals <- FrostSeals ||| (1 <<< i)
                if FrostSeals = 7 then
                    setFlag BitEisDrydock
                    cr <- 160; nav <- 1
                    msg <- "Eis-Drydock geöffnet · 00-AE-Logspeicher geborgen (+160 CR, 2 Zellen, 1 Nav)"
                else
                    msg <- sprintf "Frost-Siegel %d/3 gebrochen" (i + 1)
            | None -> ()

        // Klangkörper Rissprüfung 06
        if not (hasFlag BitRisspruefung) && near hit KeplerLayout.risspruefung 260.0 then
            let plate =
                [| 0..3 |] |> Array.tryFind (fun i ->
                    let c = KeplerLayout.risspruefung + Vec3((float i - 1.5) * 116., 0., 0.)
                    near hit c 65.0)
            match plate with
            | Some i ->
                RissTapped <- RissTapped ||| (1 <<< i)
                if i = crackedPlateIndex then
                    setFlag BitRisspruefung
                    cr <- 130; ti <- 2; nav <- 1
                    msg <- "Rissprüfung 06 · Hohlklang & Froststaub! Schweißriss geöffnet (+130 CR, 2 Titan, 1 Nav)"
                else
                    msg <- sprintf "Platte %d klingt klar und eisblau · guter Stahl" (i + 1)
            | None -> ()

        // Laser-Richtbank Lot & Schnur
        if not (hasFlag BitLotUndSchnur) && near hit KeplerLayout.lotUndSchnur 210.0 then
            let prismOffsets = [| Vec3(-140., 18., 0.); Vec3(0., 42., 48.); Vec3(120., 12., -32.) |]
            let idx = prismOffsets |> Array.tryFindIndex (fun off -> near hit (KeplerLayout.lotUndSchnur + off) 38.0)
            match idx with
            | Some i ->
                if phaseRailgun then PrismSteps <- [| 0; 0; 0 |]
                else PrismSteps.[i] <- (PrismSteps.[i] + 1) % 4
                if prismAligned () then
                    setFlag BitLotUndSchnur
                    cr <- 155; nav <- 2
                    msg <- "Lot & Schnur · Strahl trifft Kielsensor! Linsensatz B bestätigt (+155 CR, 2 Nav)"
                else
                    msg <- sprintf "Prisma %d gedreht (%d/4)" (i + 1) PrismSteps.[i]
            | None -> ()

        // Schießstand »Blindgänger 04«: 5 kreisende gepanzerte Schießscheiben!
        if near hit KeplerLayout.blindgaenger04 380.0 then
            let discs = KeplerCycle.blindgaengerTargets time
            let hitDisc = discs |> Array.tryFindIndex (fun p -> near hit p 28.0)
            match hitDisc with
            | Some i ->
                if not RangeActive then
                    RangeActive <- true
                    RangeTimer <- 30.0
                    RangeHits <- 0
                if (RangeHits &&& (1 <<< i)) = 0 then
                    RangeHits <- RangeHits ||| (1 <<< i)
                    let count = [ 0..4 ] |> List.sumBy (fun k -> (RangeHits >>> k) &&& 1)
                    if RangeHits = 31 then
                        RangeActive <- false
                        if not (hasWunder WunderBlindgaenger) then
                            setWunder WunderBlindgaenger
                            cr <- 195; nav <- 2
                            msg <- "Blindgänger 04 · 5/5 Treffer! +195 CR, 2 Nav & +30 s Overdrive!"
                        else
                            cr <- 65
                            msg <- "Blindgänger 04 · 5/5 Serie! +65 CR & +30 s Overdrive!"
                    else
                        msg <- sprintf "Blindgänger 04 · Scheibe %d getroffen (%d/5)" (i + 1) count
            | None -> ()

        // UNIT-00 erschreckt
        if Vec3.distanceSq hit (unit00GuidePos time) <= 22.0 * 22.0 then
            Unit00EscortLeft <- 0.0
            Unit00ScaredLeft <- 20.0
            ScanStress <- min 100.0 (ScanStress + 20.0)
            scared <- true
            msg <- "UNIT-00 erschreckt · flieht piepend zum Zählhof (+20 % Scan)"

        msg, cr, ti, nav, scared

    let private nearestUnexamined (fromPos: Vec3) =
        Discovery.forSector KeplerLayout.sector
        |> Array.filter (fun p -> Discovery.stage p < DiscoveryStage.Examined)
        |> Array.choose (fun p -> Discovery.extent p None |> Option.map (fun (c, _) -> p, Vec3.distance fromPos c))
        |> Array.sortBy snd
        |> Array.tryHead
        |> Option.map fst

    /// Zielpunkt des nächsten unentdeckten Orts (für UNIT-00s Blickrichtung & Wegweiserstrahl).
    let unit00Target (fromPos: Vec3) =
        if Unit00EscortLeft > 0.0 then
            nearestUnexamined fromPos
            |> Option.bind (fun p -> Discovery.extent p None |> Option.map fst)
        else None

    /// Zielpunkt für den diegetischen Teleskop-Sichtstrahl an Richt-Linse »Heimweh«.
    let telescopeTargetPos (fromPos: Vec3) =
        if TelescopeTarget <> "" then
            nearestUnexamined fromPos
            |> Option.bind (fun p -> Discovery.extent p None |> Option.map fst)
        else None

    /// Haupt-Update pro Physikframe in Docksburg.
    let update (position: Vec3) (velocity: Vec3) time dt mirrorSpoof phaseRailgun titanium cores scan =
        syncCycleState ()
        let speed = Vec3.length velocity
        let cycle = KeplerCycle.cycle time
        let outlierNow = KeplerCycle.outlier time
        let mutable fx = { emptyEffects with Glint = KeplerCycle.glintIntensity time; Frost = KeplerCycle.frostShower time position }
        let mutable note = ""
        let mutable warn = false
        let mutable radioCall = ""
        let mutable radioText = ""
        let mutable msg = ""
        let addCredits n = fx <- { fx with Credits = fx.Credits + n }
        let addSurvey k = fx <- { fx with Survey = Some k }

        // Zyklus-Ausreißer einmalig ankündigen
        if cycle <> PreviousCycle then
            PreviousCycle <- cycle
            KeplerCycle.ReleaseBeacon <- outlierNow = KeplerOutlier.ReleaseSignal
            match outlierNow with
            | KeplerOutlier.Blackout03AE ->
                fx <- { fx with Outlier = true }
                radioCall <- "WERFTBARKASSE NIETENZÄHLER"
                radioText <- "Stromausfall Null-Drei! Alle Scanner, Zählhof-Tastköpfe und Schalter 14 sind diesen Takt lang aus."
            | KeplerOutlier.WeldStorm ->
                fx <- { fx with Outlier = true }
                radioCall <- "BAUSCHIFF HELLING DREI"
                radioText <- "Schweiß-Gewitter auf allen Linien! Doppeltes Titan und Kerne am Karussell und Teststand."
            | KeplerOutlier.ReleaseSignal ->
                fx <- { fx with Outlier = true }
                radioCall <- "ZÄHLHOF 412"
                radioText <- "[ARCHIV 03 AE] …GTSA-Erde bestätigt… Start… Leitung tot. Am Frost-Krater blinkt eine eisblaue Boje."
            | _ -> ()

        // Timer herunterzählen
        ImmunityLeft <- max 0.0 (ImmunityLeft - dt)
        GlideLeft <- max 0.0 (GlideLeft - dt)
        CatapultCooldown <- max 0.0 (CatapultCooldown - dt)
        PrismBumpCooldown <- max 0.0 (PrismBumpCooldown - dt)
        TapCooldown <- max 0.0 (TapCooldown - dt)
        RuhrmarkCooldown <- max 0.0 (RuhrmarkCooldown - dt)
        if RangeActive then
            RangeTimer <- max 0.0 (RangeTimer - dt)
            if RangeTimer <= 0.0 then
                RangeActive <- false
                RangeHits <- 0
        Unit00EscortLeft <- max 0.0 (Unit00EscortLeft - dt)
        Unit00ScaredLeft <- max 0.0 (Unit00ScaredLeft - dt)
        fx <- { fx with GlideBoost = GlideLeft > 0.0 }

        // Per Schuss gelöste Fundorte zuverlässig in Discovery auf Examined nachziehen.
        if hasFlag BitEisDrydock && not (Discovery.examined "kb-eisdrydock") then addSurvey "kb-eisdrydock"
        elif hasFlag BitRisspruefung && not (Discovery.examined "kb-risspruefung") then addSurvey "kb-risspruefung"
        elif hasFlag BitLotUndSchnur && not (Discovery.examined "kb-lot") then addSurvey "kb-lot"
        elif hasWunder WunderBlindgaenger && not (Discovery.examined "kb-blindgaenger") then addSurvey "kb-blindgaenger"

        // 1. Scan-Balken / Zertifikat-Stress (0..100 %)
        let inDock = near position KeplerLayout.port 180.0
        let inHullCover =
            near position KeplerLayout.jahrnull 130.0
            || near position KeplerLayout.k0412 130.0
            || near position KeplerLayout.stilleHelling 190.0
        let inCanyon =
            abs (position.Z - KeplerLayout.spaltenfeld.Z) < 170.0
            && position.X >= -4750.0 && position.X <= -2650.0
            && abs (position.Y - KeplerLayout.spaltenfeld.Y) < 170.0
        let hellingPos, _ = KeplerCycle.hellingZugPose time
        let inHellingGap = near position hellingPos 95.0
        let openAxis = abs position.X < 340.0 && position.Z > -3850.0 && position.Z < 700.0

        let rate =
            if inDock then -40.0
            elif inHullCover then -32.0
            elif inHellingGap then -30.0
            elif inCanyon then -25.0
            elif KeplerCycle.scanActive time && openAxis && ImmunityLeft <= 0.0 then
                if mirrorSpoof then 7.0 else 14.0
            else -10.0
        ScanStress <- max 0.0 (min 100.0 (ScanStress + rate * dt))
        if inHellingGap && note = "" then note <- "HELLING-ZUG · SCHATTEN"
        elif inCanyon && note = "" then note <- "SPALTENFELD · DECKUNG"
        elif ImmunityLeft > 0.0 && note = "" then note <- sprintf "NULL-BOGEN · IMMUN %.0f s" ImmunityLeft

        // 2. Null-Bogen (420 m Portal → Scan 0 % & +12 s Immunität)
        if near position KeplerLayout.nullBogen 192.0 && abs (position.Z - KeplerLayout.nullBogen.Z) < 48.0 then
            ScanStress <- 0.0
            ImmunityLeft <- 12.0
            addSurvey "kb-nullbogen"
            note <- "NULL-BOGEN · +12 s IMMUN"

        // 3. Waschanlage »Klarspüler« (≤ 20 m/s → Scan 0 %, Eis ab, +45 s Gleiten)
        if near position KeplerLayout.klarspueler 68.0 && speed <= 20.0 then
            let wasIced = LaserIced
            ScanStress <- 0.0
            LaserIced <- false
            GlideLeft <- 45.0
            fx <- { fx with GlideBoost = true; Frost = 0.0 }
            note <- if wasIced then "KLARSPÜLER · EIS & SCAN AB" else "KLARSPÜLER · +20 % GLEITEN"
            if msg = "" && wasIced then
                radioCall <- "WASCHANLAGE KLARSPÜLER"
                radioText <- "Reinfahren, Klappen zu, nicht hupen. Die Bürste nimmt dir den Prüferstaub vom Lack."

        // 4. Reif-Schauer (außerhalb des Kampfes sanfter Schildglanz)
        if fx.Frost > 0.25 then
            fx <- { fx with Shield = fx.Shield + 5.0 * dt }
            if note = "" then note <- "REIF-SCHAUER · SCHILD +5/s"

        // 5. Großer Stapellauf (+40 m/s Schlepp-Kielwasser entlang der Null-Achse!)
        match KeplerCycle.launchHullPos time with
        | Some (hullPos, _, u) when u > 0.08 && abs (position.X - hullPos.X) < 120.0 && abs (position.Y - hullPos.Y) < 90.0 && position.Z > hullPos.Z && position.Z < hullPos.Z + 620.0 ->
            fx <- { fx with Impulse = fx.Impulse + Vec3(0., 0., -40.0) }
            note <- "STAPELLAUF-KIELWASSER · +40 m/s"
        | _ -> ()

        // 6. Werft-Eilspur (dauerhaft +25 % Cruise-Schub auf der Null-Achse nach Eichkurs!)
        if hasWunder WunderEilspur && openAxis && speed > 15.0 then
            fx <- { fx with Impulse = fx.Impulse + Vec3(0., 0., (if velocity.Z < 0. then -26.0 else 26.0)) }

        // 7. Schlepper-Eichkurs (5 Ringe im Schweißfenster, 45 s)
        if KeplerCycle.phase time = KeplerPhase.Schweissfenster && not EichkursActive then
            if near position KeplerLayout.eichkursRings.[0] 72.0 then
                EichkursActive <- true
                EichkursRing <- 1
                EichkursElapsed <- 0.0
                note <- "EICHKURS GESTARTET · RING 2/5"
        if EichkursActive then
            EichkursElapsed <- EichkursElapsed + dt
            if EichkursElapsed > 45.0 then
                EichkursActive <- false
                EichkursRing <- 0
                note <- "EICHKURS ABGELAUFEN"
            else
                if near position KeplerLayout.eichkursRings.[EichkursRing] 72.0 then
                    EichkursRing <- EichkursRing + 1
                    if EichkursRing >= KeplerLayout.eichkursRings.Length then
                        EichkursActive <- false
                        let tenths = int (round (EichkursElapsed * 10.0))
                        saveBestTenths tenths
                        setWunder WunderEilspur
                        KeplerCycle.EilspurOpen <- true
                        addCredits 240
                        radioCall <- "HAFENLEITUNG KEPLER-07"
                        radioText <- sprintf "Das war kein Schleppen, das war Fliegen! %.1f s — die Eilspur steht dir offen." EichkursElapsed
                        msg <- sprintf "Eichkurs geschafft (%.1f s) · +240 CR · Eilspur frei!" EichkursElapsed
                    else
                        note <- sprintf "EICHKURS · RING %d/5 (%.1f s)" (EichkursRing + 1) EichkursElapsed
                else
                    note <- sprintf "EICHKURS · RING %d/5 (%.1f s)" (EichkursRing + 1) EichkursElapsed

        // 8. Kiellegung 0412 (3 Stufen: TitaniumScrap = 1 Pt, PlasmaCores = 3 Pt; fertig = +5 HP/s Gratis-Reparatur!)
        let delivered = buildTotal ()
        if near position KeplerLayout.k0412 135.0 && speed <= 18.0 then
            if delivered >= 32 then
                fx <- { fx with HullRepair = fx.HullRepair + 5.0 }
                note <- "0412 FERTIG · WERFT-CREW FLICKT HÜLLE +5/s"
            elif titanium > 0 || cores > 0 then
                BuildTimer <- BuildTimer + dt
                if BuildTimer >= 0.8 then
                    BuildTimer <- 0.0
                    let prevStage = buildStage delivered
                    if cores > 0 && delivered + 3 <= 32 then
                        let next = delivered + 3
                        store BuildMark next
                        fx <- { fx with ConsumeCores = 1; Credits = fx.Credits + 95 }
                        msg <- sprintf "0412 · Plasmakern verbaut (%d/32)" next
                    elif titanium > 0 then
                        let next = delivered + 1
                        store BuildMark next
                        fx <- { fx with ConsumeTitanium = 1; Credits = fx.Credits + 32 }
                        msg <- sprintf "0412 · Titanschrott geliefert (%d/32)" next
                    let newStage = buildStage (buildTotal ())
                    if newStage > prevStage then
                        KeplerCycle.BuildStage <- newStage
                        if newStage = 3 then
                            KeplerCycle.ManualLaunchTime <- time
                            radioCall <- "MONTAGESCHLEPPER NIETENLOTTE"
                            radioText <- "Nach elftausend Tagen löst sich der Kiel! Alle Lichter stehen — Jubel-Stapellauf!"
                        else
                            radioCall <- "MONTAGESCHLEPPER NIETENLOTTE"
                            radioText <- sprintf "Hörst du das? Stufe %d von Kiellegung 0412 sitzt gerade!" newStage
            else
                note <- sprintf "0412 · STUFE %d/3 (%d/32 · Titan=1, Kern=3)" (buildStage delivered) delivered

        // 9. Trockendock B — R12 Dilemma »Stempel oder Start?«
        if near position KeplerLayout.dockB 120.0 && not (hasFlag BitDockBDelete) && not (hasFlag BitDockBMirror) then
            DockBHold <- DockBHold + dt
            note <- sprintf "DOCK B · G spiegeln · warten löschen (%d %%)" (min 100 (int (DockBHold * 25.0)))
            if scan then
                setFlag BitDockBMirror
                fx <- { fx with Consumed = true; Credits = fx.Credits + 190; NavData = fx.NavData + 2 }
                radioCall <- "TROCKENDOCK B"
                radioText <- "03-AE-Startanfrage auf den offenen Kanal gespiegelt. Ganz Docksburg hört die Leitung wieder."
            elif DockBHold >= 4.0 && speed <= 12.0 then
                setFlag BitDockBDelete
                fx <- { fx with Consumed = false; Credits = fx.Credits + 260; Cores = fx.Cores + 1 }
                radioCall <- "TROCKENDOCK B"
                radioText <- "Startanfrage gelöscht. Die Helling schaltet auf Dunkel — leise Prämie verbucht."
        else
            DockBHold <- 0.0

        // 10. Außenbereich #1: Teststand 09 (gerichteter Puls-Schubwind durch den Canyon!)
        let ts = KeplerCycle.teststandState time
        let tsRel = position - KeplerLayout.teststand09
        let inPlume = tsRel.X >= -60.0 && tsRel.X <= 540.0 && sqrt (tsRel.Y * tsRel.Y + tsRel.Z * tsRel.Z) <= 170.0
        if inPlume || near position KeplerLayout.teststand09 360.0 then
            if ts = 1 then
                warn <- true
                note <- "TESTSTAND 09 · VORGLÜHEN · SCHUB IN 4 s"
            elif ts = 2 && inPlume then
                warn <- true
                let falloff = max 0.4 (1.0 - max 0.0 tsRel.X / 720.0)
                let push = 60.0 * falloff
                fx <- { fx with Impulse = fx.Impulse + Vec3(push, 0., 0.) }
                note <- sprintf "TESTSTAND 09 · SCHUB-WIND +%.0f m/s" push
            elif not (hasFlag BitTeststand) then
                note <- "TESTSTAND 09 · RUHE · G FÜR PRÜFSPULE"
                if scan && near position KeplerLayout.teststand09 145.0 then
                    let mul = if KeplerCycle.isWeldStorm time then 2 else 1
                    setFlag BitTeststand
                    addSurvey "kb-teststand"
                    fx <- { fx with Consumed = true; Credits = fx.Credits + 135; Cores = fx.Cores + mul }
                    msg <- sprintf "Teststand 09 · Prüfspule geborgen (+135 CR, %d Plasmakern)" mul

        // 11. Außenbereich #2: Schrott-Karussell (3 s im wandernden Fangring)
        if not (hasFlag BitKarussell) && near position KeplerLayout.karussell 220.0 then
            let inRing = KeplerCycle.karussellRings time |> Array.exists (fun r -> near position r 34.0)
            if inRing then
                KarussellHold <- KarussellHold + dt
                note <- sprintf "KARUSSELL · FANGEN %d %%" (min 100 (int (KarussellHold * 33.4)))
                if KarussellHold >= 3.0 then
                    let mul = if KeplerCycle.isWeldStorm time then 2 else 1
                    setFlag BitKarussell
                    addSurvey "kb-karussell"
                    fx <- { fx with Credits = fx.Credits + 125; Titanium = fx.Titanium + 4 * mul; FuelCells = fx.FuelCells + 1 }
                    msg <- sprintf "Schrott-Karussell · +%d Titan, 1 Zelle, +125 CR" (4 * mul)
            else
                KarussellHold <- max 0.0 (KarussellHold - dt * 0.5)
                note <- "KARUSSELL · IM MAGNET-RING MITSCHWEBEN"

        // 12. Außenbereich #3: Stille Helling »Wächter 01« (Katapult 180 m/s, 3 s Cooldown!)
        if near position KeplerLayout.stilleHelling 210.0 then
            let rel = position - KeplerLayout.stilleHelling
            if abs rel.X < 58.0 && abs rel.Y < 26.0 && abs rel.Z < 32.0 then
                if CatapultCooldown <= 0.0 then
                    CatapultCooldown <- 3.0
                    let dir = Vec3.normalize (KeplerLayout.dockB - KeplerLayout.stilleHelling)
                    fx <- { fx with Impulse = fx.Impulse + dir * 180.0 }
                note <- "KATAPULT · 180 m/s -> TROCKENDOCK B!"
                if not (hasFlag BitStilleHelling) then
                    setFlag BitStilleHelling
                    addSurvey "kb-helling"
                    fx <- { fx with Credits = fx.Credits + 140; NavData = fx.NavData + 1 }
                    msg <- "Stille Helling · Flugschreiber & Katapult-Start (+140 CR, 1 Nav)"

        // 13. Außenbereich #4: Zählhof »Archiv 412« (4×5×2 Gitter · ≤3 m/s ODER Deckung hinter dunkler Drohne!)
        if near position KeplerLayout.zaehlhof 260.0 && not (KeplerCycle.isBlackout time) then
            let cones = KeplerCycle.zaehlhofScanners time
            let inCone = cones |> Array.exists (fun c -> near position c 82.0)
            let inDroneShadow =
                KeplerLayout.droneGridOffsets
                |> Array.exists (fun off -> near position (KeplerLayout.zaehlhof + off) 26.0)
            if inCone && speed > 3.0 && not inDroneShadow && ImmunityLeft <= 0.0 then
                warn <- true
                ScanStress <- min 100.0 (ScanStress + 60.0 * dt)
                note <- "ZÄHLHOF · STILLHALTEN (≤3 m/s) ODER DECKUNG!"
            elif inCone && inDroneShadow then
                note <- "ZÄHLHOF · DROHNEN-DECKUNG (UNSICHTBAR)"
            elif inCone then
                note <- "ZÄHLHOF · INVENTAR (UNSICHTBAR)"
            if scan && not (hasFlag BitZaehlhof) && near position KeplerLayout.zaehlhof 105.0 then
                setFlag BitZaehlhof
                addSurvey "kb-zaehlhof"
                fx <- { fx with Consumed = true; Credits = fx.Credits + 150; Cores = fx.Cores + 2; NavData = fx.NavData + 1 }
                msg <- "Zählhof 412 ausgelesen · alle Drohnen auf Eisblau (+150 CR, 2 Kerne, 1 Nav)"

        // 14. Außenbereich #5: Eis-Drydock »Nullpunkt« (Laser vereisen!)
        if near position KeplerLayout.eisDrydock 210.0 && not (hasFlag BitEisDrydock) then
            LaserIced <- true
            note <- sprintf "EIS-DRYDOCK · %d/3 SIEGEL (LASER VEREIST)" (let m = FrostSeals in (m &&& 1) + ((m >>> 1) &&& 1) + ((m >>> 2) &&& 1))
            if phaseRailgun then note <- "EIS-DRYDOCK · PHASEN-RAILGUN BRICHT SOFORT!"

        // 15. Ausreißer: Die Freigabe am Frost-Krater
        if KeplerCycle.ReleaseBeacon && not (hasFlag BitFreigabe) && near position KeplerLayout.frostKrater 160.0 && scan then
            setFlag BitFreigabe
            KeplerCycle.ReleaseBeacon <- false
            fx <- { fx with Consumed = true; Credits = fx.Credits + 170; NavData = fx.NavData + 2 }
            radioCall <- "ZÄHLHOF 412"
            radioText <- "[ARCHIV 03 AE] …GTSA-Erde bestätigt… Start… Leitung tot."
            msg <- "Die Freigabe gescannt · +170 CR, 2 Nav-Daten"

        // 16. Sonder-POI #2: Zentrifuge »Drehstuhl 02« (Coriolis-Drall → ruhige Achse)
        if near position KeplerLayout.drehstuhl 150.0 then
            let rel = position - KeplerLayout.drehstuhl
            let radial = Vec3(rel.X, rel.Y, 0.0)
            let rLen = Vec3.length radial
            if rLen > 24.0 && not (hasFlag BitDrehstuhl) then
                let tangent = Vec3(-radial.Y / rLen, radial.X / rLen, 0.0)
                fx <- { fx with Impulse = fx.Impulse + tangent * 26.0 }
                note <- "DREHSTUHL 02 · CORIOLIS-DRALL -> MITTELACHSE"
            elif rLen <= 24.0 && abs rel.Z < 95.0 && not (hasFlag BitDrehstuhl) then
                setFlag BitDrehstuhl
                addSurvey "kb-drehstuhl"
                fx <- { fx with Credits = fx.Credits + 125; NavData = fx.NavData + 1 }
                msg <- "Drehstuhl 02 verriegelt · Schwungrad ruhig (+125 CR, 1 Nav)"

        // 17. Sonder-POI #3: Schalter 14 — »Stempel & Suppe« (G drücken oder 3 s in der Bucht warten!)
        if near position KeplerLayout.schalter14 98.0 then
            let slot = KeplerCycle.ticketSlot time
            let inBay = speed <= 8.0 && near position (KeplerLayout.schalter14 + Vec3(0., -30., 28.)) 48.0
            if inBay && not (hasFlag BitPassActive) then SchalterHold <- SchalterHold + dt
            else SchalterHold <- max 0.0 (SchalterHold - dt)
            let grantPass () =
                setFlag BitPassActive
                SchalterHold <- 0.0
                addSurvey "kb-schalter14"
                fx <- { fx with FuelCells = fx.FuelCells + 1; Credits = fx.Credits + 45 }
                radioCall <- "SCHALTER 14"
                radioText <- "Ohne Beanstandung gestempelt! Gilt einmalig gegen Prüfer und Zählhof. Die Suppe ist leider aus."
                msg <- "Pass »Ohne Beanstandung« erhalten (+45 CR, 1 Zelle)"
            if SchalterHold >= 3.0 && not (hasFlag BitPassActive) then
                grantPass ()
            elif scan then
                fx <- { fx with Consumed = true }
                if slot = 0 || inBay then grantPass ()
                else
                    ScanStress <- min 100.0 (ScanStress + 10.0)
                    radioCall <- "SCHALTER 14"
                    radioText <- sprintf "Ticket %d aktiv. Bitte in die türkise Wartebucht (≤8 m/s) oder Abliefer-Pause abwarten." slot
            else
                note <-
                    if hasFlag BitPassActive then "SCHALTER 14 · PASS AKTIV"
                    elif inBay then sprintf "SCHALTER 14 · NUMMER ZIEHEN %d %%" (min 100 (int (SchalterHold * 33.4)))
                    elif slot = 0 then "SCHALTER 14 · FREI (G)"
                    else sprintf "SCHALTER 14 · TICKET %d · BUCHT ≤8 m/s" slot
        else
            SchalterHold <- 0.0

        // 17B. Sonder-POI #4 & #5: Direkte Bug-Interaktion & Live-Status an Rissprüfung 06 & Lot & Schnur
        if not (hasFlag BitRisspruefung) && near position KeplerLayout.risspruefung 290.0 then
            if TapCooldown <= 0.0 then
                for i in 0..3 do
                    let pc = KeplerLayout.risspruefung + Vec3((float i - 1.5) * 116., 0., 0.)
                    if near position pc 42.0 then
                        TapCooldown <- 1.0
                        let sm, scr, sti, snav, _ = registerShot pc false time
                        if sm <> "" then msg <- sm; fx <- { fx with Credits = fx.Credits + scr; Titanium = fx.Titanium + sti; NavData = fx.NavData + snav }
            let tag i =
                if (RissTapped &&& (1 <<< i)) = 0 then sprintf "%d?" (i + 1)
                elif i = crackedPlateIndex then sprintf "%d!" (i + 1)
                else sprintf "%d✓" (i + 1)
            if note = "" then note <- sprintf "RISSPRÜFUNG · %s %s %s %s" (tag 0) (tag 1) (tag 2) (tag 3)

        if not (hasFlag BitLotUndSchnur) && near position KeplerLayout.lotUndSchnur 260.0 then
            let prismOffsets = [| Vec3(-140., 18., 0.); Vec3(0., 42., 48.); Vec3(120., 12., -32.) |]
            if PrismBumpCooldown <= 0.0 && speed <= 18.0 then
                for i in 0..2 do
                    let pc = KeplerLayout.lotUndSchnur + prismOffsets.[i]
                    if near position pc 34.0 then
                        PrismBumpCooldown <- 1.2
                        let sm, scr, sti, snav, _ = registerShot pc phaseRailgun time
                        if sm <> "" then msg <- sm; fx <- { fx with Credits = fx.Credits + scr; Titanium = fx.Titanium + sti; NavData = fx.NavData + snav }
            let pMark i = if PrismSteps.[i] = 0 then "✓" else "↻"
            if note = "" then note <- sprintf "LOT & SCHNUR · PRISMEN %s %s %s" (pMark 0) (pMark 1) (pMark 2)

        // 18. Sonder-POI #6: Projekt »Brückenkopf« (3 innere Hologramm-Ringe)
        if near position KeplerLayout.brueckenkopf 430.0 && not (hasFlag BitBrueckenkopf) then
            for i in 0..2 do
                if near position KeplerLayout.brueckenkopfRings.[i] 96.0 && (HoloRings &&& (1 <<< i)) = 0 then
                    HoloRings <- HoloRings ||| (1 <<< i)
                    let line =
                        match i with
                        | 0 -> "[ENTWURFSNOTIZ 00 AE] Bug-Spant: das erste Fenster sollte zur Eiswelt stehen."
                        | 1 -> "[ENTWURFSNOTIZ 00 AE] Bucht vier bleibt offen. Hier wollten wir einen Birnbaum pflanzen."
                        | _ -> "[ENTWURFSNOTIZ 00 AE] Ein einziger Spant hat die Werft verlassen — tief im Süden im Eis."
                    radioCall <- "PROJEKT BRÜCKENKOPF"
                    radioText <- line
            if HoloRings = 7 then
                setFlag BitBrueckenkopf
                addSurvey "kb-brueckenkopf"
                fx <- { fx with Credits = fx.Credits + 180; NavData = fx.NavData + 2 }
                msg <- "Projekt Brückenkopf komplett durchflogen (+180 CR, 2 Nav)"
            else
                note <- sprintf "BRÜCKENKOPF · RINGE %d/3" ((HoloRings &&& 1) + ((HoloRings >>> 1) &&& 1) + ((HoloRings >>> 2) &&& 1))

        // 19. Sonder-POI #7: Schub-Boje »Morgenstern« (magnetisch geführtes Schieben → Marga!)
        if not (hasFlag BitMorgenstern) then
            let cradle = KeplerLayout.marga + Vec3(0., 0., -80.)
            let dShip = Vec3.distance position MorgensternPos
            if dShip < 32.0 then
                let pushRaw = MorgensternPos - position
                let pushDir = if Vec3.length pushRaw > 0.1 then Vec3.normalize pushRaw else Vec3.unitZ
                let toCradle =
                    let raw = cradle - MorgensternPos
                    if Vec3.length raw > 0.1 then Vec3.normalize raw else pushDir
                if speed <= 22.0 then
                    // 65 % Schubrichtung + 35 % leichte Magnet-Führung Richtung Wiege
                    let guided = Vec3.normalize (pushDir * 0.65 + toCradle * 0.35)
                    MorgensternVel <- guided * max 10.0 (speed * 0.95)
                    note <- sprintf "MORGENSTERN · %.0f m -> MARGA" (Vec3.distance MorgensternPos cradle)
                else
                    MorgensternVel <- pushDir * 38.0
                    note <- "MORGENSTERN · ZU HART! (≤22 m/s)"
            MorgensternPos <- MorgensternPos + MorgensternVel * dt
            MorgensternVel <- MorgensternVel * exp (-0.75 * dt)
            if near MorgensternPos KeplerLayout.marga 145.0 then
                setFlag BitMorgenstern
                MorgensternPos <- cradle
                MorgensternVel <- Vec3.zero
                addSurvey "kb-morgenstern"
                fx <- { fx with Credits = fx.Credits + 165; Titanium = fx.Titanium + 3 }
                radioCall <- "MATERIALPRAHM MARGA"
                radioText <- "Das alte Messingwappen sitzt wieder am Bug! Die Schlepper blinken dir zum Gruß."
                msg <- "Morgenstern angedockt · +165 CR, 3 Titan"

        // 20. Sonder-POI #8: Richt-Linse »Heimweh« (diegetisches Sol-Teleskop)
        let focusPos = KeplerLayout.heimweh + Vec3(0., 0., 120.)
        if near position focusPos 38.0 then
            let hintTarget =
                nearestUnexamined position
                |> Option.map (fun p -> Discovery.name p)
                |> Option.defaultValue "Alle Orte erfasst"
            TelescopeTarget <- hintTarget
            fx <- { fx with TelescopeHint = hintTarget }
            note <- "SOL-TELESKOP · " + hintTarget
            if not (hasFlag BitHeimweh) then
                setFlag BitHeimweh
                addSurvey "kb-heimweh"
                fx <- { fx with Credits = fx.Credits + 120; NavData = fx.NavData + 1 }
                radioCall <- "RICHT-LINSE HEIMWEH"
                radioText <- sprintf "Sol — letztes Trägersignal vor 197 Jahren. In der Linse glänzt draußen: %s." hintTarget
        else
            TelescopeTarget <- ""

        // 21. Groß-Wunder: Himmels-Treppe »Kabel 0« (-1.760 m + gedämpfte Express-Winde!)
        let cabins = [| KeplerLayout.kabel0Head; KeplerLayout.kabel0Mid; KeplerLayout.kabel0Deep |]
        let cabinCount = (KabelCabins &&& 1) + ((KabelCabins >>> 1) &&& 1) + ((KabelCabins >>> 2) &&& 1)
        if abs (position.X - KeplerLayout.kabel0Head.X) < 160.0 && abs (position.Z - KeplerLayout.kabel0Head.Z) < 160.0 && position.Y < -520.0 && WinchLeft <= 0.0 && note = "" then
            note <- sprintf "KABEL 0 · TIEFE %.0f m · KABINEN %d/3" position.Y cabinCount
        for i in 0..2 do
            if near position cabins.[i] 65.0 && (KabelCabins &&& (1 <<< i)) = 0 then
                KabelCabins <- KabelCabins ||| (1 <<< i)
                if i = 2 then
                    radioCall <- "KABEL 0 — KABINE 3"
                    radioText <- "[00 AE] Falls die Winde noch greift: Lasst die Jacken hängen. Unten ist es schon wieder hell."
                    WinchLeft <- 12.0
                if KabelCabins = 7 && not (hasWunder WunderKabel0) then
                    setWunder WunderKabel0
                    addSurvey "kb-kabel0"
                    fx <- { fx with Credits = fx.Credits + 190; NavData = fx.NavData + 2 }
                    msg <- "Kabel 0 komplett · Express-Winde aktiv (+190 CR, 2 Nav)"
        if WinchLeft > 0.0 then
            if position.Y >= KeplerLayout.eiswarte.Y - 20.0 then
                // Sanfter Halt auf Eiswarte-Höhe statt Überschießen ins Weltall!
                WinchLeft <- 0.0
                note <- "EXPRESS-WINDE · EISWARTE ERREICHT"
            else
                WinchLeft <- max 0.0 (WinchLeft - dt)
                fx <- { fx with Impulse = fx.Impulse + Vec3(0., 135.0, 0.) }
                note <- sprintf "EXPRESS-WINDE · AUFSTIEG %.0f s" WinchLeft

        // 22. Groß-Wunder: Geheimes Dock 00 »Kiel 00« (310 m unter Kepler-07 · stiller Schildschutz!)
        if abs position.X < 140.0 && abs (position.Z - KeplerLayout.port.Z) < 140.0 && position.Y < -60.0 && not (hasWunder WunderDock00) && note = "" then
            note <- "UNTER KEPLER-07 · SCHWACHER MESSINGGLANZ"
        if near position KeplerLayout.dock00 95.0 then
            fx <- { fx with Shield = fx.Shield + 12.0 * dt }
            if not (hasWunder WunderDock00) then
                setWunder WunderDock00
                KeplerCycle.Dock00Lit <- true
                addSurvey "kb-dock00"
                fx <- { fx with Credits = fx.Credits + 250; NavData = fx.NavData + 3 }
                radioCall <- "DOCK 00 — KIEL 00"
                radioText <- "Vier Sektoren, vier halbe Antworten. Kestrel zählt Erz, Helios zählt Hitze, Drift zählt Rufe — und wir zählen weiter ab Null."
                msg <- "Geheimes Dock 00 entdeckt · +250 CR, 3 Nav-Daten"
            elif note = "" then
                note <- "DOCK 00 · KIEL 00 · SCHILD +12/s"

        // 23. UNIT-00 (die scheue 41. Begleitdrohne)
        let uPos = unit00GuidePos time
        if Unit00ScaredLeft <= 0.0 && near position uPos 130.0 then
            if speed <= 15.0 && ScanStress < 40.0 then
                Unit00EscortLeft <- 30.0
                setWunder WunderUnit00
                let targetName = nearestUnexamined position |> Option.map Discovery.name |> Option.defaultValue "Norden"
                note <- "UNIT-00 MORST -> " + targetName
            elif speed > 45.0 || ScanStress > 75.0 then
                Unit00EscortLeft <- 0.0
                Unit00ScaredLeft <- 20.0
                ScanStress <- min 100.0 (ScanStress + 20.0)
                note <- "UNIT-00 ERSCHRECKT (+20 % SCAN)"

        // 24. Easter Egg: 3 alte Schablone-07-Tafeln
        for i in 0..2 do
            if near position KeplerLayout.schablone07.[i] 95.0 && (SchabloneSeen &&& (1 <<< i)) = 0 then
                SchabloneSeen <- SchabloneSeen ||| (1 <<< i)
                if SchabloneSeen = 7 then
                    radioCall <- "BORDLOGBUCH · SCHABLONE 07"
                    radioText <- "Drei schiefe Tafeln, ein Spruch: »Gebaut für Fernweh, abgenommen mit Kreide, bezahlt nie.«"

        // 24B. NEU #1: Schwerkraft-Pendel »Waagschale 07« (340 m schwingender Balken im NNO-Hochorbit!)
        if near position KeplerLayout.waagschale07 230.0 then
            let locked = hasFlag BitWaagschale
            let balanced = KeplerCycle.waagschaleBalanced locked time
            if not locked then
                if not balanced && near position KeplerLayout.waagschale07 175.0 then
                    let ang = KeplerCycle.waagschaleAngle false time
                    fx <- { fx with Impulse = fx.Impulse + Vec3(0., sin ang * 22.0, 0.) }
                if balanced && near position (KeplerLayout.waagschale07 + Vec3(0., 68., 0.)) 65.0 then
                    WaagschaleHold <- WaagschaleHold + dt
                    if scan || WaagschaleHold >= 1.5 then
                        setFlag BitWaagschale
                        WaagschaleHold <- 0.0
                        addSurvey "kb-waagschale"
                        fx <- { fx with Consumed = scan; Credits = fx.Credits + 175; Titanium = fx.Titanium + 2; NavData = fx.NavData + 1 }
                        radioCall <- "WAAGSCHALE 07"
                        radioText <- "Endlich im Lot! Seit achtzig Jahren hing der ganze Nordflügel schief."
                        msg <- "Waagschale 07 arretiert · +175 CR, 2 Titan, 1 Nav"
                    else
                        note <- sprintf "WAAGSCHALE 07 · IM LOT! G ODER HALTEN %d %%" (min 100 (int (WaagschaleHold * 66.7)))
                else
                    WaagschaleHold <- 0.0
                    note <- if balanced then "WAAGSCHALE 07 · GRÜNES FENSTER · OBEN MITTIG!" else "WAAGSCHALE 07 · SCHWINGT · WAAGERECHTE ABWARTEN"
            elif note = "" then
                note <- "WAAGSCHALE 07 · DAUERHAFT IM LOT"

        // 24C. NEU #2: Hüllen-Kammer »Druckprobe 11« (bewegte Schotten + einzigartiger 125 % Schild-Overcharge!)
        if near position KeplerLayout.druckprobe11 230.0 then
            let lockedOpen = hasWunder WunderDruckprobe
            let dState = KeplerCycle.druckprobeState lockedOpen time
            let insideSphere = near position KeplerLayout.druckprobe11 135.0
            if insideSphere then
                if dState = 2 then
                    // Sicherer Not-Ablass-Jet nach Süden statt Soforttod (R7/R13!)
                    warn <- true
                    fx <- { fx with Shield = fx.Shield - 12.0; Impulse = fx.Impulse + Vec3(0., 0., 110.0) }
                    note <- "DRUCKPROBE 11 · SCHOTT ZU · NOT-ABLASS!"
                else
                    DruckprobeHold <- DruckprobeHold + dt
                    fx <- { fx with ShieldOvercharge = 35.0 }
                    if not lockedOpen && (scan || DruckprobeHold >= 2.0) then
                        setWunder WunderDruckprobe
                        DruckprobeHold <- 0.0
                        addSurvey "kb-druckprobe"
                        fx <- { fx with Consumed = scan; Credits = fx.Credits + 185; Cores = fx.Cores + 2; NavData = fx.NavData + 1; ShieldOvercharge = 35.0 }
                        radioCall <- "HÜLLEN-KAMMER DRUCKPROBE 11"
                        radioText <- "Prüfimpuls bestanden! Alle Schotten bleiben offen — dein Schild hält jetzt 125 % Überladung."
                        msg <- "Druckprobe 11 bestanden · +185 CR, 2 Kerne, 1 Nav · 125 % Schild!"
                    else
                        note <-
                            if lockedOpen then "DRUCKPROBE 11 · SCHILD-OVERCHARGE 125 % AKTIV"
                            elif dState = 1 then "DRUCKPROBE 11 · WARNUNG: SCHOTT SCHLIESST!"
                            else sprintf "DRUCKPROBE 11 · KERN LESEN %d %% (ODER G)" (min 100 (int (DruckprobeHold * 50.0)))
            else
                DruckprobeHold <- 0.0
                if note = "" then
                    note <-
                        if lockedOpen then "DRUCKPROBE 11 · OFFEN (125 % SCHILD-OVERCHARGE)"
                        elif dState = 0 then "DRUCKPROBE 11 · SCHOTTE OFFEN · EINFLIEGEN!"
                        elif dState = 1 then "DRUCKPROBE 11 · SCHOTTE SCHLIESSEN GLEICH!"
                        else "DRUCKPROBE 11 · SCHOTTE ZU · TAKT ABWARTEN"

        // 24D. NEU #3: Schießstand »Blindgänger 04« (Live-Countdown & +30 s Overdrive bei 5/5!)
        if near position KeplerLayout.blindgaenger04 420.0 then
            if RangeHits = 31 then
                RangeHits <- 0
                fx <- { fx with OverdriveBonus = 30.0 }
                radioCall <- "WAFFENMEISTER KEPLER-07"
                radioText <- "Fünf von fünf im Flug! Genau dafür haben wir die Schiene gebaut — dreißig Sekunden Overdrive gehen aufs Haus."
            elif RangeActive then
                let count = [ 0..4 ] |> List.sumBy (fun k -> (RangeHits >>> k) &&& 1)
                note <- sprintf "BLINDGÄNGER 04 · %d/5 SCHEIBEN · %.0f s" count RangeTimer
            elif note = "" then
                note <- "BLINDGÄNGER 04 · 5 KREISENDE SCHEIBEN IN 30 s TREFFEN"

        // 24E. NEU #4: Signal-Kran »Ruhrmark« (Leuchtturm-Durchsage zu Takt, Stapellauf & Spur)
        if near position (KeplerLayout.ruhrmark + Vec3(0., 115., 0.)) 145.0 then
            addSurvey "kb-ruhrmark"
            if RuhrmarkCooldown <= 0.0 then
                RuhrmarkCooldown <- 45.0
                let nextLaunch =
                    match KeplerCycle.launchProgress time with
                    | Some _ -> "Stapellauf läuft gerade auf der Null-Achse!"
                    | None ->
                        let mod2 = ((time % (KeplerCycle.period * 2.0)) + KeplerCycle.period * 2.0) % (KeplerCycle.period * 2.0)
                        let waitS = if mod2 < 20.0 then 20.0 - mod2 else (KeplerCycle.period * 2.0 - mod2) + 20.0
                        sprintf "Nächster Stapellauf in %.0f s." waitS
                let hint = nearestUnexamined position |> Option.map Discovery.name |> Option.defaultValue "Alle Orte vermessen"
                radioCall <- "SIGNAL-KRAN RUHRMARK"
                radioText <- sprintf "Leitfeuer klar. Phase: %s. %s Nächster offener Kontakt: %s." (KeplerCycle.phaseLabel (KeplerCycle.phase time)) nextLaunch hint
            if note = "" then note <- "SIGNAL-KRAN RUHRMARK · LEUCHTTURM-FUNK"

        // 25. Scan-Balken == 100 % → Pass abfangen oder Warnstoß!
        if ScanStress >= 100.0 then
            if hasFlag BitPassActive then
                clearFlag BitPassActive
                ScanStress <- 0.0
                radioCall <- "SCHALTER 14 · PASS"
                radioText <- "Pass »Ohne Beanstandung« abgestempelt — Scan lautlos gelöscht!"
            else
                ScanStress <- 35.0
                warn <- true
                fx <- { fx with Shield = fx.Shield - 16.0; SpawnDrone = true; WarningFlash = true }
                radioCall <- "AETHER UNDERWRITER-04"
                radioText <- "Signatur weicht vom Register ab. Prüfabgleich eingeleitet. Räumen Sie den Korridor oder warten Sie auf die Eskorte."

        { fx with Note = note; Warning = warn; Message = msg; RadioCall = radioCall; RadioText = radioText }

    /// Lichtfarbe je Docksburg-Anlage für CivilStations.prepareWith (R11).
    let lamp (key: string) (examined: bool) time (_index: int) =
        let blink = 0.62 + 0.38 * sin (time * 3.8)
        let cyan = Vec3(0.08, 0.88, 1.0)
        let amber = Vec3(1.0, 0.55, 0.10)
        let green = Vec3(0.22, 0.98, 0.58)
        let red = Vec3(1.0, 0.08, 0.05)
        let ice = Vec3(0.65, 0.88, 1.0)
        match key with
        | "kb-zaehlhof" ->
            if hasFlag BitZaehlhof || KeplerCycle.isBlackout time then ice * 0.48
            else red * (0.35 + 0.65 * abs (sin (time * 4.0)))
        | "kb-drehstuhl" -> if hasFlag BitDrehstuhl then green * 0.9 else amber * blink
        | "kb-brueckenkopf" ->
            let sharp = if hasFlag BitBrueckenkopf then 0.95 elif KeplerCycle.scanActive time then 1.0 else 0.35
            cyan * sharp
        | "kb-lot" -> if hasFlag BitLotUndSchnur then cyan * 1.0 else amber * blink
        | "kb-risspruefung" -> if hasFlag BitRisspruefung then cyan * 0.85 else amber * blink
        | "kb-dock00" -> if hasWunder WunderDock00 || KeplerCycle.glintIntensity time > 0.25 then amber * 0.9 else amber * 0.12
        | "kb-schalter14" -> if KeplerCycle.ticketSlot time = 0 then green * 0.95 else amber * blink
        | "kb-waagschale" -> if KeplerCycle.waagschaleBalanced (hasFlag BitWaagschale) time then green * 0.95 else amber * blink
        | "kb-druckprobe" ->
            match KeplerCycle.druckprobeState (hasWunder WunderDruckprobe) time with
            | 0 -> cyan * 0.95
            | 1 -> amber * (0.4 + 0.6 * abs (sin (time * 8.0)))
            | _ -> red * 0.85
        | "kb-blindgaenger" -> if hasWunder WunderBlindgaenger then green * 0.9 else amber * blink
        | "kb-ruhrmark" -> Vec3(0.95, 0.98, 1.0) * (0.6 + 0.4 * abs (sin (time * 2.2)))
        | _ -> cyan * (if examined then 0.85 else blink)
