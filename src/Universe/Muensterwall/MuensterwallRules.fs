namespace SpaceEngine

open System

/// Dreistufiges Zweizonen-Recht von Münsterwall (Waffenruhe-Statut).
type PeaceStatus =
    | Neutral = 0
    | GeprueftesGeleit = 1
    | Bannbruch = 2

/// Sechs eigene Vertragsarten unter dem Waffenruhe-Statut.
type MuensterwallContractKind =
    | AsylGeleit
    | SchauerKurier
    | GraeftenVermittlung
    | RieselfeldErnte
    | BaumbergBruchquote
    | BannbruchSchlichtung

type MuensterwallContract =
    { Kind: MuensterwallContractKind
      Title: string
      Detail: string
      Destination: Vec3
      Deadline: float
      Reward: int
      Commodity: CommodityId
      Amount: int }

/// Alle Biom-, Wetter-, Geläut-, Promenade-, Friedensbann-, Asyl- und POI-Regeln
/// von Münsterwall (Sektor 10).
[<RequireQualifiedAccess>]
module MuensterwallRules =
    // Drei dauerhafte Discovery-Merker (MaxMarks = 24 -> 22 / 24 belegt):
    [<Literal>]
    let FlagsMark = "mw-flags"
    [<Literal>]
    let MesseMark = "mw-messe"
    [<Literal>]
    let GelautMark = "mw-gelaut"

    // Bit-Belegung in mw-flags (Bits 0..13 <= 16383 << MaxMarkValue = 100000):
    [<Literal>]
    let BitFriedensPublic = 0
    [<Literal>]
    let BitFriedensSold = 1
    [<Literal>]
    let BitZwingerLit = 2
    [<Literal>]
    let BitBuddenGeleit = 3
    [<Literal>]
    let BitWetterForecast = 4
    [<Literal>]
    let BitKuppelsaal = 5
    [<Literal>]
    let BitUeberwasser = 6
    [<Literal>]
    let BitNottuln = 7
    [<Literal>]
    let BitHuelshoff = 8
    [<Literal>]
    let BitVischeringClean = 9
    [<Literal>]
    let BitVischeringSold = 10
    [<Literal>]
    let BitUhrwerkSync = 11
    [<Literal>]
    let BitTuermerRadar = 12
    [<Literal>]
    let BitPromenadeLoop = 13

    let private read = Discovery.mark
    let private store = Discovery.setMark
    let hasFlag bit = (read FlagsMark &&& (1 <<< bit)) <> 0
    let private setFlag bit = store FlagsMark (read FlagsMark ||| (1 <<< bit))
    let private doneAt = Discovery.examined

    // Laufzeitzustand (beim Sektorwechsel / Laden zurückgesetzt)
    let mutable Status = PeaceStatus.Neutral
    let mutable AlertPatrol = false
    let mutable LastPhase = -1
    let mutable PreviousCycle = -1
    let mutable HornCooldown = 0.0
    let mutable ZwingerSteles = 0
    let mutable WetterRings = 0
    let mutable UeberwasserArches = 0
    let mutable SternwarteScans = 0
    let mutable BuddenHold = 0.0
    let mutable FriedensHold = 0.0
    let mutable VischeringHold = 0.0
    let mutable LastRieselCycle = -1
    let mutable LastAkademieCycle = -1
    let mutable LastMesseCycle = -1
    let mutable LastPrinzipalCycle = -1
    let mutable BannbruchCycle = -1
    let mutable ActiveContract : MuensterwallContract option = None
    let mutable ContractCooldown = 14.0
    let mutable private shelterAnnounced = false

    let reset () =
        Status <- PeaceStatus.Neutral
        AlertPatrol <- false
        LastPhase <- -1
        PreviousCycle <- -1
        HornCooldown <- 0.0
        ZwingerSteles <- 0
        WetterRings <- 0
        UeberwasserArches <- 0
        SternwarteScans <- 0
        BuddenHold <- 0.0
        FriedensHold <- 0.0
        VischeringHold <- 0.0
        LastRieselCycle <- -1
        LastAkademieCycle <- -1
        LastMesseCycle <- -1
        LastPrinzipalCycle <- -1
        BannbruchCycle <- -1
        ActiveContract <- None
        ContractCooldown <- 14.0
        shelterAnnounced <- false

    let statusLabel () =
        match Status with
        | PeaceStatus.GeprueftesGeleit -> "GEPRÜFTES GELEIT"
        | PeaceStatus.Bannbruch -> "BANNBRUCH · WACHE AKTIV"
        | _ -> "NEUTRAL · FRIEDENSBANN"

    let statusColor () =
        match Status with
        | PeaceStatus.GeprueftesGeleit -> 1
        | PeaceStatus.Bannbruch -> 2
        | _ -> 0

    let hasForecast () = hasFlag BitWetterForecast

    let grantGeleit () =
        Status <- PeaceStatus.GeprueftesGeleit
        AlertPatrol <- false
        setFlag BitBuddenGeleit

    let clearBannbruch () =
        if Status = PeaceStatus.Bannbruch then
            Status <- if hasFlag BitBuddenGeleit || hasFlag BitFriedensPublic then PeaceStatus.GeprueftesGeleit else PeaceStatus.Neutral
            AlertPatrol <- false

    let private spawnContract (time: float) (cycle: int) : MuensterwallContract =
        if Status = PeaceStatus.Bannbruch then
            { Kind = BannbruchSchlichtung
              Title = "BANNBRUCH-SCHLICHTUNG"
              Detail = "Schlichtungspunkt am Wachturm Türmer ohne Feuer anfliegen"
              Destination = MuensterwallLayout.tuermer; Deadline = time + 120.0; Reward = 360
              Commodity = CommodityId.NavData; Amount = 1 }
        else
            match cycle % 5 with
            | 0 ->
                { Kind = AsylGeleit
                  Title = "ASYL-GELEIT"
                  Detail = "Sicher von der Gräfte zur Friedenshalle in den Friedensbann fliegen"
                  Destination = MuensterwallLayout.friedenshalle; Deadline = time + 130.0; Reward = 340
                  Commodity = CommodityId.NavData; Amount = 1 }
            | 1 ->
                { Kind = SchauerKurier
                  Title = "SCHAUER-KURIER"
                  Detail = "Eilpost unter den Arkaden von Prinzipal abgeben"
                  Destination = MuensterwallLayout.prinzipal; Deadline = time + 115.0; Reward = 300
                  Commodity = CommodityId.ConsumerGoods; Amount = 2 }
            | 2 ->
                { Kind = GraeftenVermittlung
                  Title = "GRÄFTEN-VERMITTLUNG"
                  Detail = "Urkunde nach Haus Hülshoff überführen"
                  Destination = MuensterwallLayout.graefteNord; Deadline = time + 140.0; Reward = 320
                  Commodity = CommodityId.NavData; Amount = 1 }
            | 3 ->
                { Kind = RieselfeldErnte
                  Title = "RIESELFELD-ERNTE"
                  Detail = "OXY/MED-Lose im Filterfeld Rieselfelder übernehmen"
                  Destination = MuensterwallLayout.rieselfelder; Deadline = time + 135.0; Reward = 380
                  Commodity = CommodityId.Oxygen; Amount = 2 }
            | _ ->
                { Kind = BaumbergBruchquote
                  Title = "BAUMBERG-BRUCHQUOTE"
                  Detail = "Abbau-Lieferung am Kalkbruch Baumberg quittieren"
                  Destination = MuensterwallLayout.baumberg; Deadline = time + 130.0; Reward = 290
                  Commodity = CommodityId.CryoOre; Amount = 2 }

    type Effects =
        { Survey: string option
          Consumed: bool
          Drift: Vec3
          Impulse: Vec3
          ShieldDelta: float
          HullDelta: float
          Shower: float
          Sheltered: bool
          CoolingBoost: float
          StealthFactor: float
          InPeaceZone: bool
          GelaeutActive: bool
          Credits: int
          Ore: int
          Titanium: int
          Cores: int
          Oxygen: int
          Rations: int
          MedSupplies: int
          Consumer: int
          Electronics: int
          SpareParts: int
          NavData: int
          Note: string
          Message: string
          Warning: bool
          RadioCall: string
          RadioText: string
          HornCue: bool
          BellCue: bool
          StatusText: string
          ForecastText: string }

    let private emptyEffects pos time =
        let shower = MuensterwallCycle.showerIntensity pos time
        let sheltered = MuensterwallCycle.isSheltered pos
        { Survey = None; Consumed = false; Drift = Vec3.zero; Impulse = Vec3.zero
          ShieldDelta = 0.0; HullDelta = 0.0
          Shower = shower; Sheltered = sheltered
          CoolingBoost = if shower > 0.2 then 1.0 + 0.55 * shower else 1.0
          StealthFactor = if shower > 0.2 then 1.0 - 0.50 * shower else 1.0
          InPeaceZone = MuensterwallCycle.inPeaceZone pos time
          GelaeutActive = MuensterwallCycle.gelaeutRingRadius time > 0.0
          Credits = 0; Ore = 0; Titanium = 0; Cores = 0
          Oxygen = 0; Rations = 0; MedSupplies = 0; Consumer = 0
          Electronics = 0; SpareParts = 0; NavData = 0
          Note = ""; Message = ""; Warning = false
          RadioCall = ""; RadioText = ""
          HornCue = false; BellCue = false
          StatusText = statusLabel ()
          ForecastText = "" }

    let private near (p: Vec3) c r = Vec3.distanceSq p c <= r * r

    /// Ein Physik-/Regelschritt in Münsterwall (Sektor 10).
    let update (pos: Vec3) (vel: Vec3) (time: float) (dt: float) (firing: bool) (boosting: bool) (scan: bool) (deepScan: bool) (rt9: bool) : Effects =
        let speed = Vec3.length vel
        let ph = MuensterwallCycle.phase time
        let cyc = MuensterwallCycle.cycle time
        let outlier = MuensterwallCycle.outlier time
        let shower = MuensterwallCycle.showerIntensity pos time
        let sheltered = MuensterwallCycle.isSheltered pos
        let inPeace = MuensterwallCycle.inPeaceZone pos time
        let drift = MuensterwallCycle.showerDownwash pos time
        let mutable impulse = Vec3.zero
        let mutable shieldDelta = 0.0
        let mutable hullDelta = 0.0
        let mutable survey : string option = None
        let finish key = if not (doneAt key) then survey <- Some key
        let mutable cr = 0
        let mutable ore = 0
        let mutable ti = 0
        let mutable pls = 0
        let mutable oxy = 0
        let mutable rat = 0
        let mutable med = 0
        let mutable kon = 0
        let mutable ele = 0
        let mutable ers = 0
        let mutable nav = 0
        let mutable note = ""
        let mutable msg = ""
        let mutable warn = false
        let mutable rCall = ""
        let mutable rText = ""
        let mutable horn = false
        let mutable bell = false
        let mutable used = false

        if HornCooldown > 0.0 then HornCooldown <- HornCooldown - dt

        // Phasenwechsel & akustische Signale
        if int ph <> LastPhase then
            if LastPhase >= 0 then
                if ph = WeatherPhase.Aufzug && HornCooldown <= 0.0 then
                    horn <- true
                    HornCooldown <- 20.0
                    rCall <- "WACHTURM TÜRMER"
                    rText <- "Schauerfront zieht von Nordwest über die Rieselfelder. Wer Schutz sucht, nimmt die Arkaden."
                elif ph = WeatherPhase.Gelaeut then
                    if not (MuensterwallCycle.isStummesGelaeut time) then
                        bell <- true
                        rCall <- "STIFTSTURM UHRWERK"
                        rText <- "Geläut setzt ein. Die Resonanzwelle bricht den Schauer. Archivschleusen stehen offen."
                    if Status = PeaceStatus.Bannbruch && not inPeace && BannbruchCycle < cyc then
                        clearBannbruch ()
                        msg <- "Bannbruch nach vollständigem Geläut ohne weiteren Verstoß aufgehoben"
            LastPhase <- int ph

        if cyc <> PreviousCycle then
            PreviousCycle <- cyc
            if outlier = MuensterwallOutlier.Landregen then
                horn <- true
                rCall <- "WACHTURM TÜRMER"
                rText <- "Landregen über dem gesamten Umlauf. Doppelte Ausbeute in den Rieselfeldern."
            elif outlier = MuensterwallOutlier.Altweibersommer then
                rCall <- "AKADEMIE-STIFT"
                rText <- "Altweibersommer. Klare Sicht bis an den Rand, alle Kuppeln und Gräften stehen offen."
            elif outlier = MuensterwallOutlier.StummesGelaeut then
                rCall <- "STIFTSTURM UHRWERK"
                rText <- "Das Geläut bleibt stumm. Eine alte Archivkapsel steigt aus dem Uhrwerkschacht."

        // 1. Zweizonen-Recht: Waffenruhe-Statut (Friedensbann)
        if firing && inPeace then
            if Status <> PeaceStatus.Bannbruch then
                Status <- PeaceStatus.Bannbruch
                AlertPatrol <- true
                BannbruchCycle <- cyc
                warn <- true
                rCall <- "WACHTURM TÜRMER"
                rText <- "Bannbruch im Friedensbann gemeldet. Ringwache und Schlichter rücken aus."
                msg <- "BANNBRUCH · Waffenverbot im Innenring verletzt!"

        // 2. Geschlossene Promenade: Einbahn-Induktionsschub
        let promBoost = MuensterwallCycle.promenadeBoost pos vel firing
        if Vec3.lengthSq promBoost > 0.1 then
            impulse <- impulse + promBoost
            if not (hasFlag BitPromenadeLoop) && speed > 10.0 then
                setFlag BitPromenadeLoop
                cr <- cr + 70
                msg <- "Der Grüne Ring (Promenade) · Einbahn-Induktionsschub aktiv (+70 CR)"
            finish "mw-promenade"
            note <- "Promenade · Einbahn-Induktionsschub (Friedensbann)"

        // 3. Schlichter-Konvoi »Westfalia«: mobile 250-m-Friedensblase
        let wp, _, wfwd = MuensterwallCycle.westfaliaPose time
        if near pos wp 250.0 && not firing then
            finish "mw-schlichter"
            if Status = PeaceStatus.Neutral then
                Status <- PeaceStatus.GeprueftesGeleit
            impulse <- impulse + wfwd * 10.0
            note <- "Westfalia · Mobile Friedensblase (Geleit)"

        // 4. Bogenzeile »Prinzipal«: echter Regenschutz & Kuriernischen
        if sheltered && near pos MuensterwallLayout.prinzipal 370.0 then
            if not shelterAnnounced && ph = WeatherPhase.Schauer then
                shelterAnnounced <- true
                msg <- "Prinzipal-Arkaden · Regenschutz aktiv (0 Abtrieb)"
            if LastPrinzipalCycle <> cyc && ph = WeatherPhase.Schauer then
                for i in 0 .. 2 do
                    if near pos (MuensterwallLayout.prinzipalNiche i) 55.0 then
                        LastPrinzipalCycle <- cyc
                        kon <- kon + 1
                        nav <- nav + 1
                        cr <- cr + 90
                        finish "mw-prinzipal"
                        msg <- "Kuriernische Prinzipal · Schauer-Post übernommen (+90 CR, +1 KON, +1 NAV)"
            if note = "" then note <- "Prinzipal-Arkaden · Regenschutz"
        else
            shelterAnnounced <- false

        // 5. Stiftsturm »Uhrwerk«: Geläut-Sync & Stummes-Geläut-Kapsel
        if near pos MuensterwallLayout.uhrwerk 165.0 && ph = WeatherPhase.Gelaeut && not firing then
            if not (hasFlag BitUhrwerkSync) then
                setFlag BitUhrwerkSync
                cr <- cr + 75
                msg <- "Stiftsturm »Uhrwerk« · Borduhr im Geläut synchronisiert (+75 CR)"
            finish "mw-uhrwerk"
        if MuensterwallCycle.silentPodActive time then
            let podPos = MuensterwallCycle.silentPodPos time
            if near pos podPos (if deepScan then 135.0 else 95.0) then
                let stamp = cyc + 1
                if read GelautMark <> stamp then
                    store GelautMark (min Discovery.MaxMarkValue stamp)
                    cr <- cr + 260
                    nav <- nav + 2
                    msg <- "Stummes Geläut · Alte Archiv-Kapsel geborgen (+260 CR, +2 NAV)"
                    if scan then used <- true

        // 6. Friedenshalle: R12-Entscheidung (öffentliche Hinterlegung vs. Diskretverkauf)
        if near pos MuensterwallLayout.friedenshalle 135.0 && not firing then
            if not (hasFlag BitFriedensPublic) && not (hasFlag BitFriedensSold) then
                if scan then
                    setFlag BitFriedensSold
                    cr <- cr + 560
                    nav <- nav + 1
                    used <- true
                    finish "mw-friedenshalle"
                    msg <- "Friedenshalle · Protokoll diskret verkauft (+560 CR, +1 NAV, ohne Geleit-Siegel)"
                elif speed <= 15.0 then
                    FriedensHold <- FriedensHold + dt
                    note <- sprintf "Friedenshalle · Stillhalten %.1f/3 s = öffentlich · G = verkaufen" FriedensHold
                    if FriedensHold >= 3.0 then
                        setFlag BitFriedensPublic
                        Status <- PeaceStatus.GeprueftesGeleit
                        cr <- cr + 320
                        finish "mw-friedenshalle"
                        msg <- "Friedenshalle · Protokoll hinterlegt (+320 CR, dauerhaftes Geprüftes Geleit)"

        // 7. Wachturm »Türmer«: Wetter-Radar-Kalibrierung
        if near pos MuensterwallLayout.tuermer 175.0 && speed <= 25.0 && not firing then
            if not (hasFlag BitTuermerRadar) then
                setFlag BitTuermerRadar
                cr <- cr + 65
                msg <- "Wachturm »Türmer« · Schauer-Richtungsfeuer geeicht (+65 CR)"
            finish "mw-tuermer"

        // 8. Akademie-Stift & Glashaus-Kranz: Saatgut bei Klarer Stunde
        if near pos MuensterwallLayout.akademie 225.0 && not firing then
            if ph = WeatherPhase.KlareStunde || MuensterwallCycle.isAltweibersommer time then
                if speed <= 15.0 && LastAkademieCycle <> cyc then
                    LastAkademieCycle <- cyc
                    rat <- rat + 2
                    oxy <- oxy + 2
                    med <- med + 1
                    finish "mw-akademie"
                    msg <- "Akademie-Kuppeln · Saatgut-Probe geladen (+2 RAT, +2 OXY, +1 MED)"
                elif note = "" then note <- "Akademie-Kuppeln offen · max. 15 m/s für Saatgut-Abnahme"

        // 9. Rückhaltebecken »Aasee«: Sensor-Entladung im Schauer
        if near pos MuensterwallLayout.aasee 360.0 && speed <= 20.0 && not firing then
            if ph = WeatherPhase.Schauer || MuensterwallCycle.isLandregen time then
                shieldDelta <- shieldDelta + 14.0 * dt
                finish "mw-aasee"
                note <- "Aasee · Sensor-Entladung & Schild-Ruhe"

        // 10. Observatorium »Kuppelsaal«: 3 Parallaxen-Scans bei Klarer Stunde (RT-9 Bonus)
        if near pos MuensterwallLayout.sternwarte (if rt9 then 280.0 else 185.0) && not firing then
            if ph = WeatherPhase.KlareStunde || MuensterwallCycle.isAltweibersommer time then
                if scan && SternwarteScans < 3 then
                    SternwarteScans <- SternwarteScans + 1
                    used <- true
                    if SternwarteScans >= 3 then
                        if not (hasFlag BitKuppelsaal) then
                            setFlag BitKuppelsaal
                            cr <- cr + 240
                            nav <- nav + 2
                            msg <- "Observatorium »Kuppelsaal« · 3 Parallaxen-Scans komplett (+240 CR, +2 NAV)"
                        finish "mw-sternwarte"
                    else
                        note <- sprintf "Kuppelsaal · Parallaxen-Scan %d/3" SternwarteScans

        // 11. Stiftsbrücke »Überwasser«: 3 Aquädukt-Bögen im Schauer ohne Boost
        if not boosting && (ph = WeatherPhase.Schauer || MuensterwallCycle.isLandregen time) then
            for i in 0 .. 2 do
                if near pos (MuensterwallLayout.ueberwasserArch i) 48.0 then
                    UeberwasserArches <- UeberwasserArches ||| (1 <<< i)
            if UeberwasserArches = 7 && not (hasFlag BitUeberwasser) then
                setFlag BitUeberwasser
                cr <- cr + 165
                ers <- ers + 1
                finish "mw-ueberwasser"
                msg <- "Stiftsbrücke »Überwasser« · Alle 3 Bögen im Schauer durchflogen (+165 CR, +1 ERS)"

        // 12. Bastion »Zwinger«: Schweigefahrt (<= 12 m/s, kein Boost, kalte Waffen)
        if near pos MuensterwallLayout.zwinger 165.0 && speed <= 12.0 && not boosting && not firing then
            for i in 0 .. 4 do
                if near pos (MuensterwallLayout.zwingerStele i) 45.0 then
                    ZwingerSteles <- ZwingerSteles ||| (1 <<< i)
            if ZwingerSteles = 31 && not (hasFlag BitZwingerLit) then
                setFlag BitZwingerLit
                cr <- cr + 210
                nav <- nav + 1
                finish "mw-zwinger"
                msg <- "Bastion »Zwinger« · Alle 5 Tafeln gewürdigt (+210 CR, +1 NAV, Mahnlicht brennt)"
            else
                note <- "Zwinger · Schweigefahrt (<= 12 m/s, Waffen kalt)"

        // 13. Pulverturm »Buddenturm«: 5 s Waffen kalt im Geläut -> Geprüftes Geleit
        if near pos MuensterwallLayout.budden 145.0 && ph = WeatherPhase.Gelaeut && not firing && speed <= 10.0 then
            BuddenHold <- BuddenHold + dt
            note <- sprintf "Buddenturm · Entwaffnungs-Probe %.1f/5 s" BuddenHold
            if BuddenHold >= 5.0 then
                if not (hasFlag BitBuddenGeleit) then
                    cr <- cr + 150
                    msg <- "Pulverturm »Buddenturm« · Geprüftes Geleit erteilt (+150 CR)"
                grantGeleit ()
                finish "mw-budden"

        // 14. Kanalbogen »Schleusentreppe«: schauerfrei + Treidel-Schub im Geläut
        if abs (pos.X - MuensterwallLayout.schleusenkanal.X) <= 440.
           && abs (pos.Y - MuensterwallLayout.schleusenkanal.Y) <= 48.
           && abs (pos.Z - MuensterwallLayout.schleusenkanal.Z) <= 58. then
            if ph = WeatherPhase.Gelaeut then
                impulse <- impulse + Vec3(35.0, 0.0, 0.0)
                note <- "Schleusentreppe · Treidel-Schub (+35 m/s)"
            else
                note <- "Schleusentreppe · Regenschutz"
            finish "mw-schleusenkanal"

        // 15. Filterfeld »Rieselfelder«: höchster OXY/MED-Ertrag (2x bei Landregen)
        if near pos MuensterwallLayout.rieselfelder 680.0 && not firing then
            if (ph = WeatherPhase.Schauer || MuensterwallCycle.isLandregen time) && LastRieselCycle <> cyc then
                if speed <= 25.0 || scan then
                    LastRieselCycle <- cyc
                    let mult = if MuensterwallCycle.isLandregen time then 2 else 1
                    oxy <- oxy + 2 * mult
                    med <- med + 1 * mult
                    if MuensterwallCycle.isLandregen time then pls <- pls + 1
                    finish "mw-rieselfelder"
                    if scan then used <- true
                    msg <- sprintf "Rieselfelder · Kondensat-Ernte (+%d OXY, +%d MED%s)" (2 * mult) mult (if mult = 2 then ", +1 PLS" else "")
            elif note = "" then
                note <- "Rieselfelder · Schauer-Abtrieb aktiv"

        // 16. Kalkbruch »Baumberg«: klare Sicht im Schauer (Staub gebunden)
        if near pos MuensterwallLayout.baumberg 260.0 then
            finish "mw-baumberg"
            if ph = WeatherPhase.Schauer || MuensterwallCycle.isLandregen time then
                note <- "Kalkbruch Baumberg · Staub gebunden (klare Abbausicht)"
            else
                note <- "Kalkbruch Baumberg · KRY/TIT-Terrassen"

        // 17. Gräften-Hof »Haus Hülshoff«: Zugbrücke bei Klarer Stunde / Aufzug
        if near pos MuensterwallLayout.graefteNord 160.0 && not firing then
            if MuensterwallCycle.huelshoffOpen time then
                if not (hasFlag BitHuelshoff) then
                    setFlag BitHuelshoff
                    cr <- cr + 260
                    nav <- nav + 1
                    msg <- "Haus Hülshoff · Archivzugang gewährt (+260 CR, +1 NAV)"
                finish "mw-graefte-nord"
            else
                note <- "Haus Hülshoff · Zugbrücke während Schauer geschlossen"

        // 18. Gräften-Feste »Haus Vischering«: 28-s-Unterbogen-Luke + R12-Wahl
        if near pos MuensterwallLayout.graefteOst 175.0 && not firing then
            if MuensterwallCycle.vischeringHatchOpen time then
                if not (hasFlag BitVischeringClean) && not (hasFlag BitVischeringSold) then
                    if scan then
                        setFlag BitVischeringSold
                        cr <- cr + 480
                        ele <- ele + 1
                        used <- true
                        finish "mw-graefte-ost"
                        msg <- "Haus Vischering · Dossier verkauft (+480 CR, +1 ELE)"
                    elif speed <= 15.0 then
                        VischeringHold <- VischeringHold + dt
                        note <- sprintf "Vischering-Luke offen · Halten %.1f/3 s = Friedenshalle · G = verkaufen" VischeringHold
                        if VischeringHold >= 3.0 then
                            setFlag BitVischeringClean
                            cr <- cr + 310
                            nav <- nav + 1
                            finish "mw-graefte-ost"
                            msg <- "Haus Vischering · Dossier der Friedenshalle übergeben (+310 CR, +1 NAV)"
            else
                warn <- true
                note <- "Haus Vischering · Luke nur kurz im Schauer offen (118–146 s)"

        // 19. Kloster-Stift »Nottuln«: kostenlose Notflickung (+6 HP/s) bei kalten Waffen
        if near pos MuensterwallLayout.graefteSued 155.0 && not firing && Status <> PeaceStatus.Bannbruch then
            if not (hasFlag BitNottuln) then
                setFlag BitNottuln
                cr <- cr + 180
                msg <- "Kloster-Stift »Nottuln« · Kreuzgang geöffnet (+180 CR, Notflickung aktiv)"
            finish "mw-graefte-sued"
            hullDelta <- hullDelta + 6.0 * dt
            note <- "Kloster-Stift »Nottuln« · Notflickung (+6 HP/s)"

        // 20. Freifeld »Schlossplatz«: zollfreie Wechsel-Lose bei Klarer Stunde
        if near pos MuensterwallLayout.sendfeld 220.0 && (ph = WeatherPhase.KlareStunde || MuensterwallCycle.isAltweibersommer time) && not firing then
            if LastMesseCycle <> cyc && speed <= 18.0 then
                LastMesseCycle <- cyc
                store MesseMark (min Discovery.MaxMarkValue (cyc + 1))
                kon <- kon + 1
                ers <- ers + 1
                finish "mw-sendfeld"
                msg <- "Schlossplatz · Zollfreies Wechsel-Los übernommen (+1 KON, +1 ERS)"

        // 21. Horch- & Pegelreihe »Wetterscheide«: 3 Ringe bei Aufzug -> HUD-Vorhersage
        if ph = WeatherPhase.Aufzug then
            for i in 0 .. 2 do
                if near pos (MuensterwallLayout.wetterbojeRing i) 48.0 then
                    WetterRings <- WetterRings ||| (1 <<< i)
            if WetterRings = 7 && not (hasFlag BitWetterForecast) then
                setFlag BitWetterForecast
                cr <- cr + 175
                finish "mw-wetterboje"
                msg <- "Wetterscheide · Ausreißer-Vorhersage im Cockpit-HUD freigeschaltet (+175 CR)"

        // 22. Dynamische Aufträge
        match ActiveContract with
        | None ->
            ContractCooldown <- ContractCooldown - dt
            if ContractCooldown <= 0.0 then
                ActiveContract <- Some (spawnContract time cyc)
                ContractCooldown <- 40.0
        | Some c ->
            if time > c.Deadline then
                msg <- c.Title + " abgelaufen"
                warn <- true
                ActiveContract <- None
                ContractCooldown <- 26.0
            elif near pos c.Destination 145.0 then
                cr <- cr + c.Reward
                match c.Commodity with
                | CommodityId.NavData -> nav <- nav + c.Amount
                | CommodityId.ConsumerGoods -> kon <- kon + c.Amount
                | CommodityId.Oxygen -> oxy <- oxy + c.Amount
                | CommodityId.CryoOre -> ore <- ore + c.Amount
                | _ -> ()
                if c.Kind = BannbruchSchlichtung then clearBannbruch ()
                msg <- sprintf "%s erfüllt · +%d CR" c.Title c.Reward
                ActiveContract <- None
                ContractCooldown <- 34.0

        // Vorhersage des nächsten Zyklus-Ausreißers (nur mit Wetterscheide-Eichung)
        let forecast =
            if hasForecast () then
                let nextOut = MuensterwallCycle.outlier ((float (cyc + 1)) * MuensterwallCycle.Period + 1.0)
                match MuensterwallCycle.outlierName nextOut with
                | "" -> "NÄCHST: NORMAL"
                | name -> "NÄCHST: " + name
            else ""

        let finalNote =
            if note <> "" then note
            elif sheltered then "Regenschutz · 0 Abtrieb"
            elif shower > 0.25 then sprintf "Silikat-Schauer %.0f %% · Kühlung +" (shower * 100.0)
            else ""

        { Survey = survey; Consumed = used
          Drift = drift; Impulse = impulse
          ShieldDelta = shieldDelta; HullDelta = hullDelta
          Shower = shower; Sheltered = sheltered
          CoolingBoost = if shower > 0.2 then 1.0 + 0.55 * shower else 1.0
          StealthFactor = if shower > 0.2 then 1.0 - 0.50 * shower else 1.0
          InPeaceZone = inPeace
          GelaeutActive = MuensterwallCycle.gelaeutRingRadius time > 0.0
          Credits = cr; Ore = ore; Titanium = ti; Cores = pls
          Oxygen = oxy; Rations = rat; MedSupplies = med; Consumer = kon
          Electronics = ele; SpareParts = ers; NavData = nav
          Note = finalNote; Message = msg; Warning = warn
          RadioCall = rCall; RadioText = rText
          HornCue = horn; BellCue = bell
          StatusText = statusLabel ()
          ForecastText = forecast }

    /// Zeichensprache (WELT_REGELN.md §6) für alle Münsterwall-Anlagen.
    let lamp (key: string) (examined: bool) (time: float) (i: int) : Vec3 =
        let ph = MuensterwallCycle.phase time
        let cyan = Vec3(0.10, 0.94, 0.98)
        let amber = Vec3(1.12, 0.64, 0.14)
        let green = Vec3(0.20, 1.06, 0.56)
        let red = Vec3(1.22, 0.14, 0.08)
        let brass = Vec3(1.02, 0.82, 0.44)
        let white = Vec3(0.94, 0.94, 0.88)
        let blink = if int (time * 2.2 + float i) % 2 = 0 then 1.0 else 0.22
        match key with
        | "mw-promenade" -> if Status = PeaceStatus.Bannbruch then red * blink else green * 0.92
        | "mw-prinzipal" -> if ph = WeatherPhase.Schauer then amber * 1.25 else brass * 0.85
        | "mw-uhrwerk" -> if ph = WeatherPhase.Gelaeut then brass * 1.35 else brass * (0.55 + 0.45 * blink)
        | "mw-friedenshalle" ->
            if hasFlag BitFriedensPublic then cyan * 1.15
            elif hasFlag BitFriedensSold then amber * 1.05
            else brass * 0.85
        | "mw-tuermer" ->
            if ph = WeatherPhase.Aufzug then amber * blink
            elif ph = WeatherPhase.Schauer then red * 0.85
            else brass * 0.72
        | "mw-akademie" -> if ph = WeatherPhase.KlareStunde then green * 1.05 else white * 0.55
        | "mw-aasee" -> if ph = WeatherPhase.Schauer then cyan * 1.0 else amber * 0.55
        | "mw-sternwarte" -> if hasFlag BitKuppelsaal then cyan * 1.1 elif ph = WeatherPhase.KlareStunde then white * 1.0 else brass * 0.45
        | "mw-ueberwasser" -> if hasFlag BitUeberwasser then brass * 1.15 else amber * 0.65
        | "mw-zwinger" -> if hasFlag BitZwingerLit then white * 1.15 else white * 0.22
        | "mw-budden" -> if hasFlag BitBuddenGeleit then brass * 1.25 else green * (0.5 + 0.5 * blink)
        | "mw-schleusenkanal" -> if ph = WeatherPhase.Gelaeut then green * 1.25 else cyan * 0.88
        | "mw-rieselfelder" -> if ph = WeatherPhase.Schauer || MuensterwallCycle.isLandregen time then amber * 1.3 else amber * 0.45
        | "mw-baumberg" -> amber * 0.78
        | "mw-graefte-nord" -> if MuensterwallCycle.huelshoffOpen time then brass * 1.1 else red * 0.6
        | "mw-graefte-ost" -> if MuensterwallCycle.vischeringHatchOpen time then cyan * 1.25 else red * blink
        | "mw-graefte-sued" -> if hasFlag BitNottuln then green * 1.05 else white * 0.65
        | "mw-sendfeld" -> if ph = WeatherPhase.KlareStunde then amber * 1.15 else amber * 0.2
        | "mw-wetterboje" -> if hasFlag BitWetterForecast then cyan * 1.1 else cyan * blink
        | _ -> if examined then brass * 0.85 else white * 0.65
