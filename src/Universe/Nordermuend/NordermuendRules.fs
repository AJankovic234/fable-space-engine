namespace SpaceEngine

open System

/// Dreistufiges Flaggenrecht von Nordermünd (kein Scan-Stress-Prozentbalken!).
type FlagStatus =
    | Offen = 0
    | Akkreditiert = 1
    | Verwiesen = 2

/// Laufende Tiden-Aufträge unter AETHER-Aufsicht.
type NordermuendContractKind =
    | TidenEilfracht
    | KonzessionsQuote
    | SturmflutHavarie
    | GrauFracht

type NordermuendContract =
    { Kind: NordermuendContractKind
      Title: string
      Detail: string
      Destination: Vec3
      Deadline: float
      Reward: int
      Commodity: CommodityId
      Amount: int
      Smuggling: bool }

/// Alle Hafen-, Gezeiten-, Schleusen-, Zoll- und Kontor-Regeln von Nordermünd (Sektor 9).
[<RequireQualifiedAccess>]
module NordermuendRules =
    // Drei dauerhafte Discovery-Merker (MaxMarks = 20 -> 19 / 20 belegt):
    [<Literal>]
    let FlagsMark = "nm-flags"
    [<Literal>]
    let EbbMark = "nm-ebb"
    [<Literal>]
    let LotMark = "nm-lot"

    // Bit-Belegung in nm-flags (Bits 0..15 <= 65535):
    [<Literal>]
    let BitSpeicherClean = 0       // 1 = Urkunde beim Kontor abgegeben
    [<Literal>]
    let BitSpeicherCracked = 1     // 2 = Tresor 4B geknackt
    [<Literal>]
    let BitAltonaLit = 2
    [<Literal>]
    let BitHandlot = 3
    [<Literal>]
    let BitKontorAcc = 4
    [<Literal>]
    let BitTunnelCrossed = 5
    [<Literal>]
    let BitKaispitzeChord = 6
    [<Literal>]
    let BitNordmarkBell = 7
    [<Literal>]
    let BitRuhefeldLit = 8
    [<Literal>]
    let BitSchleuseDone = 9
    [<Literal>]
    let BitStromspanne = 10

    let private read = Discovery.mark
    let private store = Discovery.setMark
    let hasFlag bit = (read FlagsMark &&& (1 <<< bit)) <> 0
    let private setFlag bit = store FlagsMark (read FlagsMark ||| (1 <<< bit))
    let private doneAt = Discovery.examined

    // Laufzeitzustand (beim Sektorwechsel / Laden zurückgesetzt)
    let mutable Status = FlagStatus.Offen
    let mutable AccreditedUntil = -1000.0
    let mutable AlertPatrol = false
    let mutable UnlicensedOre = 0
    let mutable UnlicensedActive = false
    let mutable LockStage = 0             // 0 frei, 1 außen geschlossen / Ausgleich, 2 offen nach oben
    let mutable LockTimer = 0.0
    let mutable VaultHold = 0.0
    let mutable CraneHold = 0.0
    let mutable FruehkaiHold = 0.0
    let mutable LastCraneCycle = -1
    let mutable LastSperrwerkPodCycle = -1
    let mutable KontorRings = 0           // Bitmaske 0..7
    let mutable AltonaBuoys = 0           // Bitmaske 0..7
    let mutable RuhefeldSteles = 0        // Bitmaske 0..31
    let mutable LotshausStakes = 0        // Bitmaske 0..15
    let mutable KaispitzeTimer = 0.0
    let mutable BellSyncedNow = false
    let mutable LastPhase = -1
    let mutable HornCooldown = 0.0
    let mutable ActiveContract : NordermuendContract option = None
    let mutable ContractCooldown = 12.0
    let mutable PreviousCycle = -1
    let mutable private speicherTimer = 0.0
    let mutable private seilerWarn = false

    let reset () =
        Status <- FlagStatus.Offen
        AccreditedUntil <- -1000.0
        AlertPatrol <- false
        UnlicensedOre <- 0
        UnlicensedActive <- false
        LockStage <- 0
        LockTimer <- 0.0
        VaultHold <- 0.0
        CraneHold <- 0.0
        FruehkaiHold <- 0.0
        LastCraneCycle <- -1
        LastSperrwerkPodCycle <- -1
        KontorRings <- 0
        AltonaBuoys <- 0
        RuhefeldSteles <- 0
        LotshausStakes <- 0
        KaispitzeTimer <- 0.0
        BellSyncedNow <- false
        LastPhase <- -1
        HornCooldown <- 0.0
        ActiveContract <- None
        ContractCooldown <- 12.0
        PreviousCycle <- -1
        speicherTimer <- 0.0
        seilerWarn <- false

    /// Aktiver AETHER-Zollanteil auf legale Geschäfte im System.
    let customsShare (time: float) =
        if Status = FlagStatus.Akkreditiert || time < AccreditedUntil || hasFlag BitKontorAcc then 0.05
        elif Status = FlagStatus.Verwiesen then 0.0
        else 0.20

    let statusLabel () =
        match Status with
        | FlagStatus.Akkreditiert -> "AKKREDITIERT (5 % ZOLL)"
        | FlagStatus.Verwiesen -> "VERWIESEN · STREIFE AKTIV"
        | _ -> "OFFEN (20 % ZOLL)"

    let statusColor () =
        match Status with
        | FlagStatus.Akkreditiert -> 1
        | FlagStatus.Verwiesen -> 2
        | _ -> 0

    let hasHandlot () = hasFlag BitHandlot

    /// Hat der Spieler eine aktive Schürferlaubnis in Nordergrund (über Akkreditiert)?
    let hasConcession (time: float) =
        Status = FlagStatus.Akkreditiert || time < AccreditedUntil || hasFlag BitKontorAcc

    let clearVerwiesen () =
        if Status = FlagStatus.Verwiesen then
            Status <- FlagStatus.Offen
            AlertPatrol <- false
            UnlicensedActive <- false
            UnlicensedOre <- 0

    let grantAccredited (time: float) (duration: float) =
        Status <- FlagStatus.Akkreditiert
        AlertPatrol <- false
        AccreditedUntil <- max AccreditedUntil (time + duration)

    /// Beim Abbau von Erz in Nordermünd aufgerufen: markiert Wildschurf, wenn keine Konzession besteht.
    let noteOreHarvested (pos: Vec3) (time: float) (qty: int) =
        if Vec3.distance pos NordermuendLayout.nordergrund <= 380.0 then
            if not (hasConcession time) then
                UnlicensedOre <- UnlicensedOre + qty
                UnlicensedActive <- true

    /// Vergütet bzw. versteuert einen Handel oder eine Prämie nach aktuellem Flaggenrecht.
    let applyCustoms (time: float) (gross: int) =
        let rate = customsShare time
        int (Math.Round(float gross * (1.0 - rate)))

    /// Vergibt automatisch einen neuen Tiden-Auftrag passend zur aktuellen Gezeit.
    let private spawnContract (time: float) (cycle: int) : NordermuendContract =
        if NordermuendCycle.isSturmflut time then
            { Kind = SturmflutHavarie
              Title = "STURMFLUT-HAVARIE"
              Detail = "Verplombte Zollcontainer am Sperrwerk bergen (G) und am Kronwerk abliefern"
              Destination = NordermuendLayout.sperrwerk; Deadline = time + 140.0; Reward = 520
              Commodity = CommodityId.Electronics; Amount = 2; Smuggling = false }
        else
            match cycle % 3 with
            | 0 ->
                { Kind = TidenEilfracht
                  Title = "TIDEN-EILFRACHT"
                  Detail = "Frachtübergabe vor Hochwasser am Containerterminal Reiherstieg"
                  Destination = NordermuendLayout.reiherstieg; Deadline = time + 110.0; Reward = 340
                  Commodity = CommodityId.ConsumerGoods; Amount = 2; Smuggling = false }
            | 1 ->
                { Kind = KonzessionsQuote
                  Title = "KONZESSIONS-QUOTE"
                  Detail = "Erzabgabe in Nordergrund prüfen und zum Kronwerk zurückbringen"
                  Destination = NordermuendLayout.nordergrund; Deadline = time + 130.0; Reward = 310
                  Commodity = CommodityId.CryoOre; Amount = 2; Smuggling = false }
            | _ ->
                { Kind = GrauFracht
                  Title = "GRAU-FRACHT · SÜDTUNNEL"
                  Detail = "Ungebuchtes Los über die Seilerbahn in den Südtunnel schleusen"
                  Destination = NordermuendLayout.suedtunnel; Deadline = time + 125.0; Reward = 440
                  Commodity = CommodityId.NavData; Amount = 1; Smuggling = true }

    type Effects =
        { Survey: string option
          Consumed: bool
          Drift: Vec3
          Impulse: Vec3
          ShieldDelta: float
          BoostFill: bool
          Credits: int
          Ore: int
          Titanium: int
          Cores: int
          FuelCells: int
          Consumer: int
          Electronics: int
          NavData: int
          Note: string
          Message: string
          Warning: bool
          RadioCall: string
          RadioText: string
          HornCue: bool
          BellCue: bool
          WaveFlash: bool
          AetherTension: bool
          StatusText: string
          HandlotActive: bool
          HandlotVec: Vec3 }

    let private emptyEffects time =
        { Survey = None; Consumed = false; Drift = Vec3.zero; Impulse = Vec3.zero
          ShieldDelta = 0.0; BoostFill = false
          Credits = 0; Ore = 0; Titanium = 0; Cores = 0; FuelCells = 0
          Consumer = 0; Electronics = 0; NavData = 0
          Note = ""; Message = ""; Warning = false
          RadioCall = ""; RadioText = ""
          HornCue = false; BellCue = false; WaveFlash = false
          AetherTension = false
          StatusText = statusLabel ()
          HandlotActive = hasHandlot ()
          HandlotVec = Vec3.zero }

    let private near (p: Vec3) c r = Vec3.distanceSq p c <= r * r

    /// Ein Physik-/Regelschritt in Nordermünd.
    let update (pos: Vec3) (vel: Vec3) (time: float) (dt: float) (firing: bool) (boosting: bool) (scan: bool) (deepScan: bool) : Effects =
        let mutable fx = emptyEffects time
        let speed = Vec3.length vel
        let ph = NordermuendCycle.phase time
        let cyc = NordermuendCycle.cycle time
        let outlier = NordermuendCycle.outlier time
        let mutable survey : string option = None
        let finish key = if not (doneAt key) then survey <- Some key
        let drift = NordermuendCycle.tidalDrift pos time
        let mutable impulse = Vec3.zero
        let mutable shieldDelta = 0.0
        let mutable boostFill = false
        let mutable cr = 0
        let mutable ore = 0
        let mutable ti = 0
        let mutable pls = 0
        let mutable trb = 0
        let mutable kon = 0
        let mutable ele = 0
        let mutable nav = 0
        let mutable note = ""
        let mutable msg = ""
        let mutable warn = false
        let mutable rCall = ""
        let mutable rText = ""
        let mutable horn = false
        let mutable bell = false
        let mutable waveFlash = false
        let mutable used = false

        // Zykluswechsel & akustische Leitzeichen
        if HornCooldown > 0.0 then HornCooldown <- HornCooldown - dt
        if int ph <> LastPhase then
            if LastPhase >= 0 then
                if ph = TidePhase.Stauwasser then
                    bell <- true
                    clearVerwiesen ()
                    rCall <- "TURM NORDMARK"
                    rText <- "Stauwasser. Strömung ruht. Schleusen und Speicherblöcke stehen im Gleichgewicht."
                elif ph = TidePhase.Flut && HornCooldown <= 0.0 then
                    horn <- true
                    HornCooldown <- 20.0
                    rCall <- "LOTSE VIER"
                    rText <- "Flut läuft auf. Strömung zieht stromaufwärts. Sperrwerk fährt an."
                elif ph = TidePhase.Hochwasser then
                    horn <- true
                    rCall <- "HAUPTKAI KRONWERK"
                    rText <- "Hochwasser. Innere Fluttore sind verriegelt. Lotsenpflicht im Oberstrom."
            LastPhase <- int ph
        if cyc <> PreviousCycle then
            PreviousCycle <- cyc
            if outlier = NordermuendOutlier.Sturmflut then
                horn <- true
                rCall <- "HAUPTKAI KRONWERK"
                rText <- "Sturmflutwarnung. Wellenfronten am Sperrwerk verstärkt. Doppelte Bergungsquote hinter den Pfeilern."
            elif outlier = NordermuendOutlier.Nippzeit then
                rCall <- "LOTSE VIER"
                rText <- "Nippzeit. Keine Drift im gesamten Zyklus. Speicherblock vier bleibt geöffnet."
            elif outlier = NordermuendOutlier.DunklesLot then
                rCall <- "ZOLLAMT II"
                rText <- "Unbekannte violette Lotboje im Schlicknebel gemeldet. Kennung steht in keinem Register."

        // Ablauf Akkreditierung
        if Status = FlagStatus.Akkreditiert && time >= AccreditedUntil && not (hasFlag BitKontorAcc) then
            Status <- FlagStatus.Offen

        // 1. Lotsenverband »Norderstrom«: 200 m Kielwasser = Schleppstrom + Akkreditierung
        let convoyPos, _, convoyFwd = NordermuendCycle.convoyPose time
        let behind = convoyPos - convoyFwd * 115.0
        let rel = pos - behind
        let along = Vec3.dot rel convoyFwd
        let lateral = Vec3.length (rel - convoyFwd * along)
        if along >= -120.0 && along <= 120.0 && lateral <= 85.0 then
            impulse <- impulse + convoyFwd * 25.0
            grantAccredited time 45.0
            finish "nm-verband"
            note <- "Kielwasser Lotsenverband · +25 m/s Schleppstrom & Akkreditiert"

        // 2. Drucktunnel »Stromsohle«: unsichtbar für Zollscans, löscht Verwiesen
        let inTunnel =
            abs (pos.X - NordermuendLayout.suedtunnel.X) <= 50.0
            && pos.Y >= NordermuendLayout.suedtunnelTubeY - 42.0 && pos.Y <= -590.0
            && pos.Z >= NordermuendLayout.suedtunnelNorth.Z - 55.0 && pos.Z <= NordermuendLayout.suedtunnelSouth.Z + 55.0
        if inTunnel then
            clearVerwiesen ()
            if speed > 35.0 then
                impulse <- impulse - Vec3.normalize vel * ((speed - 35.0) * 1.4)
            if abs (pos.Y - NordermuendLayout.suedtunnelTubeY) < 42.0 && abs (pos.Z - NordermuendLayout.suedtunnel.Z) < 120.0 then
                if not (hasFlag BitTunnelCrossed) then
                    setFlag BitTunnelCrossed
                    cr <- cr + 125
                    msg <- "Drucktunnel »Stromsohle« durchfahren · +125 CR & sicherer Schleichweg kartiert"
                finish "nm-suedtunnel"
            note <- "Stromsohle · scannerblind · max. 35 m/s"

        // 3. Seilerbahn: löscht Verwiesen doppelt schnell & Schleppseil-Zug
        if near pos NordermuendLayout.seilerbahn 290.0 then
            if Status = FlagStatus.Verwiesen then
                seilerWarn <- true
                speicherTimer <- speicherTimer + dt
                if speicherTimer >= 4.0 then
                    clearVerwiesen ()
                    speicherTimer <- 0.0
                    msg <- "Seilerbahn · Kennung im Trossenschatten beruhigt"
            if abs (pos.X - NordermuendLayout.seilerbahn.X) < 38.0 && abs (pos.Z - NordermuendLayout.seilerbahn.Z) < 270.0 && speed < 30.0 then
                impulse <- impulse + Vec3(0., 0., -20.0)
                finish "nm-seilerbahn"
            if note = "" then note <- "Seilerbahn · Trossen-Schlepp & Schutz vor Zollscans"

        // 4. Kammerschleuse »Osttor«: 3-stufiges echtes Durchschleusen
        if abs (pos.X - NordermuendLayout.schleuse.X) < 34.0 && abs (pos.Y - NordermuendLayout.schleuse.Y) < 34.0 && abs (pos.Z - NordermuendLayout.schleuse.Z) < 88.0 then
            if LockStage = 0 then
                LockStage <- 1
                LockTimer <- 0.0
            LockTimer <- LockTimer + dt
            if LockStage = 1 then
                note <- sprintf "Kammerschleuse »Osttor« · Druckausgleich %.0f %%" (min 100.0 (LockTimer / 3.0 * 100.0))
                if LockTimer >= 3.0 then
                    LockStage <- 2
                    grantAccredited time 150.0
                    if not (hasFlag BitSchleuseDone) then
                        setFlag BitSchleuseDone
                        cr <- cr + 110
                        msg <- "Kammerschleuse passiert · +110 CR & Status Akkreditiert"
                    else
                        msg <- "Schleuse geöffnet · Passage für Oberstrom akkreditiert"
                    finish "nm-schleuse"
            else
                note <- "Schleuse offen · freie Fahrt zum Oberstrom"
        elif LockStage > 0 then
            LockStage <- 0
            LockTimer <- 0.0

        // 5. Speicherblock IV »Zollverschluss«: Fluttore & Tresor-4B-Entscheidung (R12)
        if near pos NordermuendLayout.speicherIV 260.0 then
            let openDoors = NordermuendCycle.floodDoorOpen time
            if not openDoors && near pos NordermuendLayout.speicherIV 175.0 then
                note <- "Fluttore verriegelt · erst bei Ebbe, Stauwasser oder Nippzeit offen"
                warn <- true
            elif near pos (NordermuendLayout.speicherIV + Vec3(0., -20., 0.)) 68.0 then
                finish "nm-speicher-iv"
                let decided = hasFlag BitSpeicherClean || hasFlag BitSpeicherCracked
                if not decided then
                    if scan then
                        used <- true
                        setFlag BitSpeicherCracked
                        ele <- ele + 2
                        nav <- nav + 2
                        Status <- FlagStatus.Verwiesen
                        AlertPatrol <- true
                        msg <- "Tresor 4B aufgebrochen · +2 ELE, +2 NAV · Status VERWIESEN"
                        warn <- true
                    elif speed <= 16.0 then
                        VaultHold <- VaultHold + dt
                        note <- sprintf "Tresor 4B · Urkunde halten %.0f %% (oder G zum Aufbruch)" (min 100.0 (VaultHold / 3.0 * 100.0))
                        if VaultHold >= 3.0 then
                            setFlag BitSpeicherClean
                            cr <- cr + 450
                            grantAccredited time 240.0
                            msg <- "Verpfändete Urkunde beim Kontor quittiert · +450 CR & Akkreditiert"
                    else
                        VaultHold <- max 0.0 (VaultHold - dt)
                        note <- "Tresor 4B · ≤ 16 m/s für Urkunde, oder G zum Aufbruch"
                else
                    note <- if hasFlag BitSpeicherClean then "Speicherblock IV · sauber versiegelt" else "Speicherblock IV · rot verriegelt (Einbruch vermerkt)"
        else VaultHold <- 0.0

        // 6. Containerterminal »Reiherstieg«: aktive bernsteinfarbene Ladebucht
        let activeBay = NordermuendCycle.craneBay time
        let bayPos = NordermuendLayout.reiherstieg + Vec3(NordermuendLayout.craneX activeBay, -24., 118.)
        if near pos bayPos 58.0 && speed <= 14.0 then
            let stamp = cyc * 6 + activeBay + 1
            if read EbbMark <> stamp then
                CraneHold <- CraneHold + dt
                note <- sprintf "Kran %d · Containerübernahme %.0f %%" (activeBay + 1) (min 100.0 (CraneHold / 2.5 * 100.0))
                if CraneHold >= 2.5 then
                    store EbbMark (min Discovery.MaxMarkValue stamp)
                    CraneHold <- 0.0
                    let gross = 140
                    let net = applyCustoms time gross
                    cr <- cr + net
                    if activeBay % 3 = 0 then ti <- ti + 2
                    elif activeBay % 3 = 1 then ore <- ore + 2
                    else kon <- kon + 1
                    msg <- sprintf "Reiherstieg Kran %d · +%d CR (nach Zoll) & Fracht übernommen" (activeBay + 1) net
                    finish "nm-kranallee"
            else
                note <- sprintf "Kran %d · Ladebucht leer bis zum nächsten Takt" (activeBay + 1)
        elif near pos NordermuendLayout.reiherstieg 320.0 then
            CraneHold <- max 0.0 (CraneHold - dt)
            if note = "" then note <- sprintf "Reiherstieg · aktive Ladebucht: Kran %d (Bernstein)" (activeBay + 1)

        // 7. Frühkai »Morgentaxe«: 3 Lose bei Ebbe/Stauwasser
        let lot = NordermuendCycle.fruehkaiLot time
        if near pos NordermuendLayout.fruehkai 230.0 then
            if lot < 0 then
                note <- "Frühkai überflutet · nächster Umschlag ab Ebbe"
            else
                let lighter = NordermuendLayout.fruehkaiLighter lot + Vec3(0., 16., 0.)
                if near pos lighter 58.0 && speed <= 18.0 then
                    let ebbStamp = cyc * 10 + lot + 1000
                    if read EbbMark <> ebbStamp then
                        FruehkaiHold <- FruehkaiHold + dt
                        note <- sprintf "Frühkai Los %d · Abnahme %.0f %%" (lot + 1) (min 100.0 (FruehkaiHold / 3.0 * 100.0))
                        if FruehkaiHold >= 3.0 then
                            store EbbMark (min Discovery.MaxMarkValue ebbStamp)
                            FruehkaiHold <- 0.0
                            if lot = 0 then kon <- kon + 2
                            elif lot = 1 then trb <- trb + 2
                            else ti <- ti + 2
                            cr <- cr + 65
                            msg <- sprintf "Frühkai Los %d übernommen · +65 CR & günstiges Zollgut" (lot + 1)
                            finish "nm-fruehkai"
                    else
                        note <- "Frühkai · dieses Los ist bereits übernommen"
                else
                    note <- sprintf "Frühkai offen · aktives Los: Schute %d (Bernstein)" (lot + 1)
        else FruehkaiHold <- 0.0

        // 8. Sperrwerk »Sturmflut«: Wellenfronten, Pfeiler-Lee & 2× Sturmflut-Container
        let isWarn, isHit, wavePos = NordermuendCycle.surgeWave time
        if near pos NordermuendLayout.sperrwerk 580.0 then
            let inLee = NordermuendCycle.inPierLee pos
            if isHit && abs (pos.Z - wavePos.Z) < 88.0 then
                if not inLee then
                    let strength = if NordermuendCycle.isSturmflut time then 1.6 else 1.0
                    impulse <- impulse + Vec3(0., 0., 95.0 * strength)
                    shieldDelta <- shieldDelta - 28.0 * strength * dt
                    waveFlash <- true
                    warn <- true
                    note <- "STURMFLUTWELLE · Deckung hinter den Betonpfeilern!"
                else
                    note <- "Im Lee des Betonpfeilers geschützt"
            elif isWarn then
                warn <- true
                note <- "WARNUNG · Wellenfront läuft in 2 s ans Sperrwerk"
            elif note = "" then
                note <- if inLee then "Sperrwerk Lee-Tasche · ruhig" else "Sperrwerk »Sturmflut« · bei Flut hinter Pfeilern decken"
            // Zollcontainer im Lee bergen mit G (1× pro Zyklus, 2× in Sturmflut)
            if inLee && scan && LastSperrwerkPodCycle <> cyc then
                used <- true
                LastSperrwerkPodCycle <- cyc
                let mult = if NordermuendCycle.isSturmflut time then 2 else 1
                pls <- pls + mult
                ele <- ele + mult
                cr <- cr + 195 * (if doneAt "nm-sperrwerk" then 0 else 1)
                msg <- sprintf "Sperrwerk-Container geborgen · +%d PLS, +%d ELE%s" mult mult (if mult = 2 then " (STURMFLUT 2×)" else "")
                finish "nm-sperrwerk"

        // 9. Binnenbecken & Alster-Arkaden: Hafen-Etikette (kein Boost/Feuer, ≤ 25 m/s)
        if near pos NordermuendLayout.binnenbecken 500.0 && abs (pos.Y - NordermuendLayout.binnenbecken.Y) < 120.0 then
            if firing || boosting || speed > 36.0 then
                if Status <> FlagStatus.Verwiesen then
                    Status <- FlagStatus.Verwiesen
                    AlertPatrol <- true
                    rCall <- "AETHER AUDIT-11"
                    rText <- "Verstoß gegen die Hafenordnung im Binnenbecken. Ihre Passage ist hiermit verwiesen."
                warn <- true
                note <- "Binnenbecken · Verstoß gemeldet (≤ 25 m/s, kein Boost, kein Feuer)"
            elif speed <= 25.0 && not firing then
                shieldDelta <- shieldDelta + 6.0 * dt
                finish "nm-binnenbecken"
                if note = "" then note <- "Binnenbecken · ruhige Etikette eingehalten"

        // 10. Kontorhaus »Kontor Eins«: Drei-Stempel-Passage
        if near pos NordermuendLayout.kontorEins 540.0 then
            for i in 0 .. 2 do
                if near pos NordermuendLayout.kontorRings.[i] 44.0 then
                    if not firing && speed <= 28.0 then
                        KontorRings <- KontorRings ||| (1 <<< i)
                        if KontorRings = 7 && not (hasFlag BitKontorAcc) then
                            setFlag BitKontorAcc
                            grantAccredited time 480.0
                            cr <- cr + 380
                            ele <- ele + 1
                            msg <- "Drei-Stempel-Passage bestanden · +380 CR, +1 ELE & dauerhaft Akkreditiert"
                            finish "nm-kontor-eins"
                        else
                            note <- sprintf "Kontor Eins · Stempel %d/3 gesetzt" (i + 1)
                    else
                        warn <- true
                        note <- "Kontor Eins · ≤ 28 m/s und Waffen kalt für Stempel"

        // 11. Kaispitze »Resonanzhalle«: Echo-Brechung & Booster-Ladung, Akkord bei Stauwasser
        if near pos NordermuendLayout.kaispitze 180.0 then
            boostFill <- true
            if near pos (NordermuendLayout.kaispitze + Vec3(0., 52., 0.)) 75.0 && ph = TidePhase.Stauwasser then
                KaispitzeTimer <- KaispitzeTimer + dt
                note <- sprintf "Resonanzhalle · Grundton %.0f %%" (min 100.0 (KaispitzeTimer / 2.2 * 100.0))
                if KaispitzeTimer >= 2.2 then
                    if not (hasFlag BitKaispitzeChord) then
                        setFlag BitKaispitzeChord
                        bell <- true
                        cr <- cr + 95
                        msg <- "Resonanzhalle abgestimmt · Grundton erklingt über Nordermünd (+95 CR)"
                    finish "nm-kaispitze"
            else
                if note = "" then note <- "Resonanzhalle · Echo-Brechung & voller Booster"
        else KaispitzeTimer <- 0.0

        // 12. Turm »Nordmark«: Glockenring exakt bei Stauwasser
        if near pos (NordermuendLayout.nordmark + Vec3(0., 185., 0.)) 55.0 then
            if ph = TidePhase.Stauwasser then
                if not (hasFlag BitNordmarkBell) then
                    setFlag BitNordmarkBell
                    bell <- true
                    BellSyncedNow <- true
                    cr <- cr + 65
                    msg <- "Turm Nordmark · Bronzeglocke zum Stauwasser ausgelöst (+65 CR)"
                finish "nm-nordmark"
            else
                note <- "Glockenring aktiv zum Stauwasser"

        // 13. Hochbrücke »Stromspanne«: Flut-Laminarschub durch Pylon-Auge
        for sx in [ -270.; 270. ] do
            let eye = NordermuendLayout.stromspanne + Vec3(sx, 62., 0.)
            if near pos eye 44.0 then
                if ph = TidePhase.Flut || ph = TidePhase.Hochwasser then
                    impulse <- impulse + Vec3(0., 0., -85.0)
                    if not (hasFlag BitStromspanne) then
                        setFlag BitStromspanne
                        cr <- cr + 80
                        msg <- "Stromspanne · Laminarschub durch das Pylon-Auge (+80 CR)"
                    finish "nm-stromspanne"
                note <- "Pylon-Auge · Laminarschub bei Flut"

        // 14. Altonaer Reede: 3 Schaltbojen → West-Leuchtturm dauerhaft an
        if near pos NordermuendLayout.altona 280.0 then
            if Status = FlagStatus.Verwiesen then
                clearVerwiesen ()
                msg <- "Altonaer Reede · außerhalb der Zollmauer beruhigt"
            if not (hasFlag BitAltonaLit) then
                for i in 0 .. 2 do
                    if near pos (NordermuendLayout.altonaBuoy i) 42.0 && speed <= 20.0 then
                        if (AltonaBuoys &&& (1 <<< i)) = 0 then
                            AltonaBuoys <- AltonaBuoys ||| (1 <<< i)
                            msg <- sprintf "Altonaer Reede · Boje %d/3 geschaltet" (let mutable c = 0 in (for k in 0..2 do if AltonaBuoys &&& (1 <<< k) <> 0 then c <- c + 1); c)
                if AltonaBuoys = 7 then
                    setFlag BitAltonaLit
                    cr <- cr + 170
                    msg <- "West-Leuchtturm wieder entzündet · +170 CR & dauerhaftes Leitfeuer"
                    finish "nm-altona"
            if note = "" then note <- "Altonaer Reede · sicherer Freiankerplatz"

        // 15. Ruhefeld »Nordhang«: stille Gedenkfahrt (≤ 15 m/s, kein Boost, kein Feuer)
        if near pos NordermuendLayout.ruhefeld 210.0 then
            if firing || boosting || speed > 15.0 then
                note <- "Ruhefeld · bitte leise (≤ 15 m/s, kein Boost, kein Feuer)"
            elif not (hasFlag BitRuhefeldLit) then
                for i in 0 .. 4 do
                    if near pos (NordermuendLayout.ruhefeldStele i) 44.0 then
                        RuhefeldSteles <- RuhefeldSteles ||| (1 <<< i)
                if RuhefeldSteles = 31 then
                    setFlag BitRuhefeldLit
                    cr <- cr + 220
                    nav <- nav + 1
                    msg <- "Ruhefeld »Nordhang« · Bronzeschale brennt dauerhaft (+220 CR, +1 NAV)"
                    finish "nm-ruhefeld"
                else
                    let mutable c = 0
                    for k in 0 .. 4 do if RuhefeldSteles &&& (1 <<< k) <> 0 then c <- c + 1
                    note <- sprintf "Ruhefeld · Stelen gelesen %d/5" c

        // 16. Lotshaus »Sandbank«: 4 Pegelstangen (alle frei bei Ebbe/Nippzeit!) -> Handlot HUD-Pfeil
        if near pos NordermuendLayout.lotshaus 360.0 && not (hasFlag BitHandlot) then
            let lowTide = NordermuendCycle.isNippzeit time || ph = TidePhase.Ebbe
            if lowTide then
                for i in 0 .. 3 do
                    if near pos (NordermuendLayout.lotshausStake i) 44.0 then
                        LotshausStakes <- LotshausStakes ||| (1 <<< i)
                if LotshausStakes = 15 then
                    setFlag BitHandlot
                    cr <- cr + 150
                    msg <- "Handlot geeicht · dauerhafter Gezeiten-Pfeil im Cockpit (+150 CR)"
                    finish "nm-lotshaus"
                else
                    let mutable c = 0
                    for k in 0 .. 3 do if LotshausStakes &&& (1 <<< k) <> 0 then c <- c + 1
                    note <- sprintf "Lotshaus · Pegelstangen %d/4" c
            else
                note <- "Lotshaus · untere Pegelstangen erst bei Ebbe oder Nippzeit frei"

        // 17. Konzessions-Ader »Nordergrund«: Scan auf Wildschurf beim Ausflug
        if near pos NordermuendLayout.nordergrund 355.0 then
            finish "nm-nordergrund"
            if hasConcession time then
                note <- "Nordergrund · Konzession gültig (5 % Zollanteil)"
            elif UnlicensedActive then
                warn <- true
                note <- sprintf "Nordergrund · WILDSCHURF (%d Erz ungemeldet!)" UnlicensedOre
            else
                note <- "Nordergrund · AETHER-Eigentum (20 % Zoll / Wildschurf)"
        elif UnlicensedActive && near pos NordermuendLayout.nordergrund 620.0 then
            if Status <> FlagStatus.Verwiesen then
                Status <- FlagStatus.Verwiesen
                AlertPatrol <- true
                warn <- true
                rCall <- "AETHER TARIFF-04"
                rText <- "Unerlaubter Abbau in Nordergrund erkannt. Zugriff eingeleitet."

        // 18. Ausreißer: Dunkles Lot (nur bei Ebbe im Ausreißer-Zyklus)
        if NordermuendCycle.dunklesLotActive time then
            let lotPos = NordermuendCycle.dunklesLotPos time
            if near pos lotPos (if deepScan then 140.0 else 95.0) then
                let stamp = cyc + 1
                if read LotMark <> stamp then
                    store LotMark (min Discovery.MaxMarkValue stamp)
                    cr <- cr + 260
                    nav <- nav + 2
                    msg <- "Dunkles Lot vermessen · unbekannte Vorkennung (+260 CR, +2 NAV)"
                    if scan then used <- true

        // 19. Dynamische Tiden-Aufträge
        match ActiveContract with
        | None ->
            ContractCooldown <- ContractCooldown - dt
            if ContractCooldown <= 0.0 then
                ActiveContract <- Some (spawnContract time cyc)
                ContractCooldown <- 38.0
        | Some c ->
            if time > c.Deadline then
                if not c.Smuggling then
                    msg <- c.Title + " verpasst · Verzugsvermerk"
                    warn <- true
                ActiveContract <- None
                ContractCooldown <- 24.0
            elif near pos c.Destination 135.0 then
                let pay = if c.Smuggling then c.Reward else applyCustoms time c.Reward
                cr <- cr + pay
                match c.Commodity with
                | CommodityId.Electronics -> ele <- ele + c.Amount
                | CommodityId.CryoOre -> ore <- ore + c.Amount
                | CommodityId.ConsumerGoods -> kon <- kon + c.Amount
                | CommodityId.NavData -> nav <- nav + c.Amount
                | _ -> ()
                if c.Smuggling && Status <> FlagStatus.Akkreditiert then
                    Status <- FlagStatus.Verwiesen
                    AlertPatrol <- true
                msg <- sprintf "%s erfüllt · +%d CR" c.Title pay
                ActiveContract <- None
                ContractCooldown <- 32.0

        { Survey = survey; Consumed = used
          Drift = drift; Impulse = impulse
          ShieldDelta = shieldDelta; BoostFill = boostFill
          Credits = cr; Ore = ore; Titanium = ti; Cores = pls; FuelCells = trb
          Consumer = kon; Electronics = ele; NavData = nav
          Note = note; Message = msg; Warning = warn
          RadioCall = rCall; RadioText = rText
          HornCue = horn; BellCue = bell; WaveFlash = waveFlash
          AetherTension = (Status = FlagStatus.Verwiesen || near pos NordermuendLayout.kontorEins 340.0)
          StatusText = statusLabel ()
          HandlotActive = hasHandlot ()
          HandlotVec = drift }

    /// Zeichensprache (WELT_REGELN.md §6) für alle Nordermünd-Anlagen in CivilStations.prepareWith.
    let lamp (key: string) (examined: bool) (time: float) (i: int) : Vec3 =
        let ph = NordermuendCycle.phase time
        let cyan = Vec3(0.08, 0.96, 1.0)
        let amber = Vec3(1.15, 0.62, 0.12)
        let green = Vec3(0.18, 1.10, 0.56)
        let red = Vec3(1.25, 0.12, 0.08)
        let gold = Vec3(1.05, 0.86, 0.50)
        let white = Vec3(0.95, 0.98, 1.0)
        let violet = Vec3(0.76, 0.30, 1.25)
        let blink = if int (time * 2.5 + float i) % 2 = 0 then 1.0 else 0.18
        match key with
        | "nm-nordmark" -> if ph = TidePhase.Stauwasser then gold * 1.35 else gold * (0.45 + 0.55 * blink)
        | "nm-kaispitze" -> if hasFlag BitKaispitzeChord || ph = TidePhase.Stauwasser then gold * 1.2 else white * 0.72
        | "nm-binnenbecken" -> if Status = FlagStatus.Verwiesen then red * blink elif examined then white * 1.1 else gold * 0.85
        | "nm-stromspanne" -> if ph = TidePhase.Flut || ph = TidePhase.Hochwasser then cyan * 1.15 else gold * 0.7
        | "nm-speicher-iv" ->
            if hasFlag BitSpeicherClean then cyan * 0.95
            elif hasFlag BitSpeicherCracked then red * 0.95
            elif NordermuendCycle.floodDoorOpen time then amber * (0.45 + 0.55 * blink)
            else red * 0.85
        | "nm-kranallee" ->
            if i = NordermuendCycle.craneBay time then amber * 1.35 else cyan * 0.32
        | "nm-fruehkai" ->
            if i = NordermuendCycle.fruehkaiLot time then amber * 1.4 else amber * 0.12
        | "nm-schleuse" -> if LockStage >= 2 then green * 1.1 else cyan * (0.45 + 0.55 * blink)
        | "nm-suedtunnel" -> cyan * 0.95
        | "nm-sperrwerk" ->
            let w, h, _ = NordermuendCycle.surgeWave time
            if h then red * 1.5 elif w then red * blink else amber * 0.45
        | "nm-kontor-eins" -> if hasFlag BitKontorAcc then gold * 1.3 else violet * (0.55 + 0.45 * blink)
        | "nm-altona" -> if hasFlag BitAltonaLit then gold * 1.25 else amber * (if i = 0 then blink else 0.18)
        | "nm-ruhefeld" -> if hasFlag BitRuhefeldLit then white * 1.15 else white * 0.25
        | "nm-lotshaus" -> if hasFlag BitHandlot then cyan * 0.95 else cyan * blink
        | "nm-nordergrund" -> if (int (time * 1.8) % 8) = i then red * 1.2 else amber * 0.55
        | _ -> gold * 0.75
