namespace SpaceEngine

// =====================================================================================
//  Discovery.fs  -  Lebenszyklus der Orte (WELT_REGELN.md, Abschnitt 4)
//
//  unbekannt → bemerkt → benannt → untersucht
//
//  Ein unbekannter Ort zeigt höchstens seinen Lockruf (Fernfeuer, Notrufmast), aber
//  keinen Namen und keinen Kontakt. In Lockrufweite wird er bemerkt: Das Cockpit zeigt
//  ihn als Frage ohne Entfernung. Benannt wird er durch Annäherung oder durch eine
//  Peilung, bei der die Nase einige Sekunden auf ihm bleibt. Untersucht ist er, wenn
//  man ihn angeflogen hat; dafür zahlt die Vermessung eine kleine Prämie.
//
//  Spur: Wer einen Ort erreicht, bekommt einen Funkspruch. Der Sprecher erzählt etwas
//  über den Ort und beschreibt einen anderen, noch nicht vermessenen Ort, ohne ihn zu
//  nennen. Dieser Ort wird zur Spur: Das Cockpit peilt ihn an, und wer ihn vermisst,
//  bekommt einen Aufschlag. Die Spur wählt der Zufall, bevorzugt Orte, die noch keinen
//  Namen haben. So führt jeder Fund zum nächsten, ohne dass jemand eine Reihenfolge
//  vorgibt.
//
//  Gilt zuerst für Gütsel (Referenzsystem). Öffentlich bekannte Orte wie Hafen und Tore
//  stehen nicht in der Liste und bleiben immer benannt. Tonnenstriche und Schürflager
//  haben gar keine eigene Marke (SectorSights.markedFor).
//  Reine Logik ohne Grafik: Main ruft `update`, das HUD fragt die Stufe ab.
// =====================================================================================
type DiscoveryEvent =
    | PlaceNoticed of DiscoveryPlace
    | PlaceNamed of DiscoveryPlace
    /// Der Ort ist vermessen; `lead`: Er war die laufende Spur.
    | PlaceExamined of place: DiscoveryPlace * lead: bool
    /// Neue Spur; `after`: der Ort, dessen Erreichen sie ausgelöst hat.
    | LeadSet of lead: DiscoveryPlace * after: DiscoveryPlace option

[<RequireQualifiedAccess>]
module Discovery =
    /// So lange muss die Nase auf einem bemerkten Ort bleiben, bis er benannt ist.
    let PeilSeconds = 2.5
    /// Kleinster Zielkegel (Halbwinkel) einer Peilung; große Körper füllen mehr.
    let AimHalfAngle = 6.0 * System.Math.PI / 180.0
    /// Aufschlag, wenn man den Ort einer Spur vermisst.
    let LeadBonus = 30
    /// So lange fliegt man in einem neuen Sektor, bis der Funk die erste Spur legt.
    let FirstLeadDelay = 30.0

    // Die gespeicherte Reihenfolge bleibt auch bei getrennten Katalogen stabil.
    let places =
        Array.concat
            [ GuetselDiscoveries.places
              OfenhausenDiscoveries.places
              OfenhausenDiscoveries.workshops
              EchoWeselDiscoveries.places
              DocksburgDiscoveries.places
              BochummenDiscoveries.places
              HerrfortDiscoveries.places
              EissenDiscoveries.places
              DortmondDiscoveries.places
              BielefehltDiscoveries.places
              NordermuendDiscoveries.places
              MuensterwallDiscoveries.places ]

    let forSector (sector: int) = places |> Array.filter (fun p -> p.Sector = sector)

    let forSight (sector: int) (name: string) =
        places |> Array.tryFind (fun p ->
            p.Sector = sector &&
            match p.Source with
            | SightPlace n -> n = name
            | ZoneSight (n, _, _) -> n = name
            | Workshop i -> OfenSites.all.[i].Site.Name = name
            | _ -> false)

    let forWreck (id: string) =
        places |> Array.tryFind (fun p -> p.Source = WreckPlace id)

    let forDrift (sector: int) =
        places |> Array.tryFind (fun p -> p.Sector = sector && p.Source = DriftPlace)

    let byKey (key: string) = places |> Array.tryFind (fun p -> p.Key = key)

    // Hafenaufträge stehen schon unter ihrer numerischen Kennung auf der Karte.
    let private chartSurvey (p:DiscoveryPlace) =
        match p.Source with
        | IndexPlace _ -> false
        | _ -> true

    let chartSurveys sector = places |> Array.filter (fun p -> p.Sector = sector && chartSurvey p)
    let validSurveyPin key = byKey key |> Option.exists chartSurvey

    /// Ort zum Eintrag des Ortsverzeichnisses, falls er den Lebenszyklus durchläuft.
    let forIndex (site: int) =
        places |> Array.tryFind (fun p -> p.Source = IndexPlace site)

    let forOuter route =
        places |> Array.tryFind (fun p -> p.Source = OuterPlace route)

    /// Mittelpunkt und Ausdehnung eines Ortes. Das Wanderfeld braucht seine aktuelle Lage.
    let extent (place: DiscoveryPlace) (drift: Vec3 option) : (Vec3 * float) option =
        match place.Source with
        | SightPlace name ->
            SectorSights.forSector place.Sector
            |> Array.tryFind (fun s -> s.Name = name)
            |> Option.map (fun s -> s.Position, s.Radius)
        | ZoneSight (_, centre, radius) -> Some (centre, radius)
        | Workshop i ->
            let site = OfenSites.all.[i].Site
            Some (site.Position, site.Radius)
        | WreckPlace id ->
            WreckFields.forSector place.Sector
            |> Array.tryFind (fun w -> w.Stock.Id = id)
            |> Option.map (fun w -> w.Position, 40.0)
        | DriftPlace ->
            if place.Sector = EchoLayout.sector then drift |> Option.map (fun centre -> centre, 130.)
            elif place.Sector = ThetaLayout.sector then drift |> Option.map (fun centre -> centre, 115.)
            elif place.Sector = KeplerLayout.sector then drift |> Option.map (fun centre -> centre, 85.)
            elif place.Sector = NordermuendLayout.sector then drift |> Option.map (fun centre -> centre, 180.)
            elif place.Sector = MuensterwallLayout.sector then drift |> Option.map (fun centre -> centre, 200.)
            elif place.Sector = 1 then drift |> Option.map (fun centre -> centre, 140.0)
            else
                match drift, DriftStream.orbit place.Sector with
                | Some centre, Some orbit -> Some (centre, orbit.Tube)
                | _ -> None
        | IndexPlace site ->
            SectorPoi.sites |> Array.tryFind (fun s -> s.Id = site) |> Option.map (fun s -> s.Position, 50.0)
        | OuterPlace route ->
            if route >= 0 && route < OuterRoutes.sites.Length then Some (OuterRoutes.sites.[route].Origin, 120.0)
            else None

    /// Feste Orte ändern ihre Lage nie; nur das Wanderfeld wird jedes Mal neu gefragt.
    let private fixedExtent = places |> Array.map (fun p -> if p.Source = DriftPlace then None else extent p None)

    let private stages = System.Collections.Generic.Dictionary<string, DiscoveryStage>()
    let private peil = System.Collections.Generic.Dictionary<string, float>()
    let private leads = Array.create<string option> Universe.sectors.Length None
    let mutable private activeSector = 0
    let mutable private quiet = 0.0
    let private random = System.Random()

    let stage (place: DiscoveryPlace) =
        match stages.TryGetValue place.Key with
        | true, s -> s
        // Die Adresse des öffentlichen Krankenhauses steht im Hafenverzeichnis.
        | _ when place.Key="th-klinik" -> DiscoveryStage.Named
        | _ -> DiscoveryStage.Unknown

    /// Fortschritt einer laufenden Peilung (0 bis 1).
    let peilProgress (place: DiscoveryPlace) =
        match peil.TryGetValue place.Key with
        | true, t -> min 1.0 (t / PeilSeconds)
        | _ -> 0.0

    /// Ein Ort ist benannt, wenn Name und Entfernung angezeigt werden dürfen.
    let isNamed (place: DiscoveryPlace) = stage place >= DiscoveryStage.Named

    /// Hebt einen Ort mindestens auf »benannt«, etwa wenn ein alter Spielstand ihn schon kennt.
    let know (place: DiscoveryPlace) =
        if stage place < DiscoveryStage.Named then stages.[place.Key] <- DiscoveryStage.Named

    /// Die laufende Spur, falls es eine gibt.
    let currentLead () = leads.[activeSector] |> Option.bind byKey
    let isLead (place: DiscoveryPlace) = leads.[place.Sector] = Some place.Key
    let examined key = byKey key |> Option.exists (fun p -> stage p = DiscoveryStage.Examined)

    /// Merker der Bauwerke (gelieferte Tonnen, gehobene Funde): kleine Zähler, die mit dem Spielstand reisen.
    let private marks = System.Collections.Generic.Dictionary<string, int>()

    [<Literal>]
    let MaxMarks = 24

    [<Literal>]
    let MaxMarkValue = 100000

    let private markKey (key: string) =
        key.Length > 0 && key.Length <= 32
        && key |> Seq.forall (fun c -> (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c = '-')

    /// Wert eines Merkers (0, wenn er nie gesetzt wurde).
    let mark (key: string) =
        match marks.TryGetValue key with
        | true, n -> n
        | _ -> 0

    let setMark (key: string) (value: int) =
        if markKey key then marks.[key] <- max 0 (min MaxMarkValue value)

    /// Spielstand: "Kennung:Stufe" für jeden Ort, der nicht mehr unbekannt ist, dazu "spur:Kennung"
    /// und "merk:Name:Wert" für jeden gesetzten Merker.
    let saved () : string[] =
        Array.concat
            [ places |> Array.choose (fun p ->
                let s = stage p
                if s = DiscoveryStage.Unknown || (p.Key = "th-klinik" && s = DiscoveryStage.Named) then None
                else Some (p.Key + ":" + string (int s)))
              leads |> Array.choose (Option.map (fun key -> "spur:" + key))
              marks |> Seq.filter (fun kv -> kv.Value > 0) |> Seq.sortBy (fun kv -> kv.Key)
              |> Seq.map (fun kv -> "merk:" + kv.Key + ":" + string kv.Value) |> Seq.truncate MaxMarks |> Array.ofSeq ]

    type private Entry =
        | StageEntry of string * DiscoveryStage
        | LeadEntry of string
        | MarkEntry of string * int

    let private parse (entry: string) =
        match entry.Split ':' with
        | [| "spur"; key |] when (byKey key).IsSome -> Some (LeadEntry key)
        | [| "merk"; key; value |] when markKey key ->
            match System.Int32.TryParse value with
            | true, n when n >= 1 && n <= MaxMarkValue -> Some (MarkEntry (key, n))
            | _ -> None
        | [| key; level |] when (byKey key).IsSome ->
            match System.Int32.TryParse level with
            | true, n when n >= 1 && n <= 3 -> Some (StageEntry (key, enum<DiscoveryStage> n))
            | _ -> None
        | _ -> None

    /// Kennung eines Eintrags für die Doppelprüfung: Merker zählen mit ihrem Namen.
    let private entryId (entry: string) =
        let parts = entry.Split ':'
        if parts.[0] = "merk" && parts.Length > 1 then "merk:" + parts.[1]
        elif parts.[0] = "spur" then
            match byKey parts.[1] with Some p -> "spur:" + string p.Sector | None -> entry
        else parts.[0]

    let valid (entries: string[]) =
        not (isNull (box entries))
        && entries.Length <= places.Length + leads.Length + MaxMarks
        && entries |> Array.forall (fun e -> (box e :? string) && (parse e).IsSome)
        && (entries |> Array.map entryId |> Array.distinct |> Array.length) = entries.Length
        && (entries |> Array.filter (fun e -> e.StartsWith "merk:") |> Array.length) <= MaxMarks

    let restore (entries: string[]) =
        stages.Clear()
        peil.Clear()
        marks.Clear()
        Array.fill leads 0 leads.Length None
        activeSector <- 0
        OfenSurvey.reset ()
        quiet <- 0.0
        if valid entries then
            for e in entries do
                match parse e with
                | Some (StageEntry (key, s)) -> stages.[key] <- s
                | Some (LeadEntry key) ->
                    match byKey key with
                    | Some p ->
                        activeSector <- p.Sector
                        leads.[p.Sector] <- Some key
                    | None -> ()
                | Some (MarkEntry (key, n)) -> marks.[key] <- n
                | None -> ()
            // Eine Spur auf einen schon vermessenen Ort ist erledigt.
            for i in 0..leads.Length-1 do
                if Option.exists examined leads.[i] then leads.[i] <- None
        OfenSurvey.depotRunning <- examined OfenSites.depot.Key

    /// Erkundungsgrad eines Sektors: untersuchte und alle verzeichneten Orte.
    let progress (sector: int) =
        let list = forSector sector
        list |> Array.filter (fun p -> stage p = DiscoveryStage.Examined) |> Array.length, list.Length

    /// Zielt die Nase auf den Ort? Große Körper füllen einen weiteren Kegel.
    let aimed (player: Vec3) (forward: Vec3) (centre: Vec3) (radius: float) =
        let toPlace = centre - player
        let d = Vec3.length toPlace
        if d < 1.0 then true
        else
            let half = max AimHalfAngle (atan (radius / d))
            Vec3.dot forward toPlace / d >= cos half

    /// Wählt die nächste Spur: ein noch nicht vermessener Ort des Sektors, bevorzugt einer
    /// ohne Namen. `roll` (0 bis 1) ist der Zufall.
    let pickLead (sector: int) (except: string) (roll: float) =
        let open' = forSector sector |> Array.filter (fun p -> p.Key <> except && stage p < DiscoveryStage.Examined)
        let nameless = open' |> Array.filter (fun p -> stage p < DiscoveryStage.Named)
        let pool = if nameless.Length > 0 then nameless else open'
        if pool.Length = 0 then None
        else Some pool.[min (pool.Length - 1) (int (roll * float pool.Length))]

    let private setLead (place: DiscoveryPlace) =
        leads.[place.Sector] <- Some place.Key
        // Wer eine Spur hat, weiß zumindest, dass da etwas ist.
        if stage place = DiscoveryStage.Unknown then stages.[place.Key] <- DiscoveryStage.Noticed

    /// Pro Frame im ruhigen Flug. `forward` ist die Nasenrichtung (normiert).
    /// Liefert die Ereignisse dieses Frames; ein Ort steigt höchstens bis zur Untersuchung.
    let private advance completed (sector: int) (player: Vec3) (forward: Vec3) (drift: Vec3 option) (dt: float) : DiscoveryEvent list =
        if activeSector <> sector && sector >= 0 && sector < leads.Length then
            activeSector <- sector
            quiet <- 0.
            peil.Clear()
        let mutable events = []
        for i in 0 .. places.Length - 1 do
            let place = places.[i]
            if place.Sector = sector then
                let ext = if place.Source = DriftPlace then extent place drift else fixedExtent.[i]
                match ext with
                | None -> ()
                | Some (centre, radius) ->
                    let edge = max 0.0 (Vec3.distance player centre - radius)
                    let surveyed =
                        match place.Source with
                        | Workshop _ -> completed = Some place.Key
                        | ZoneSight _ when RimSites.contains sector -> completed = Some place.Key
                        | _ when sector = ThetaLayout.sector || sector = HerrfortSites.sector || sector = EissenSites.sector -> completed = Some place.Key
                        | ZoneSight _ | WreckPlace _ | IndexPlace _ | OuterPlace _ when sector = EchoLayout.sector ->
                            completed = Some place.Key
                        | ZoneSight _ when sector = KeplerLayout.sector && place.ExamineRange <= 0.0 ->
                            completed = Some place.Key
                        | _ when (sector = NordermuendLayout.sector || sector = MuensterwallLayout.sector) && place.ExamineRange <= 0.0 ->
                            completed = Some place.Key
                        | _ -> edge <= place.ExamineRange
                    let mutable s = stage place
                    if s = DiscoveryStage.Unknown && edge <= place.LureRange then
                        s <- DiscoveryStage.Noticed
                        stages.[place.Key] <- s
                        events <- PlaceNoticed place :: events
                    if s = DiscoveryStage.Noticed then
                        let t = match peil.TryGetValue place.Key with | true, t -> t | _ -> 0.0
                        let t =
                            if edge <= place.PeilRange && aimed player forward centre radius then t + dt
                            else max 0.0 (t - dt)
                        peil.[place.Key] <- t
                        if edge <= place.NameRange || t >= PeilSeconds then
                            s <- DiscoveryStage.Named
                            stages.[place.Key] <- s
                            peil.Remove place.Key |> ignore
                            if not surveyed then events <- PlaceNamed place :: events
                    if s < DiscoveryStage.Examined && surveyed then
                        stages.[place.Key] <- DiscoveryStage.Examined
                        if place.Key = OfenSites.depot.Key then OfenSurvey.depotRunning <- true
                        peil.Remove place.Key |> ignore
                        let wasLead = isLead place
                        events <- PlaceExamined (place, wasLead) :: events
                        // Wer einen Ort erreicht, bekommt die nächste Spur (oder behält seine).
                        if wasLead || leads.[sector].IsNone then
                            leads.[sector] <- None
                            match pickLead sector place.Key (random.NextDouble()) with
                            | Some next ->
                                setLead next
                                events <- LeadSet (next, Some place) :: events
                            | None -> ()
        // Die erste Spur legt der Funk nach einer Weile im Sektor, ohne dass man etwas erreicht hat.
        if sector >= 0 && sector < leads.Length && leads.[sector].IsNone then
            quiet <- quiet + dt
            if quiet >= FirstLeadDelay then
                quiet <- 0.0
                match pickLead sector "" (random.NextDouble()) with
                | Some next ->
                    setLead next
                    events <- LeadSet (next, None) :: events
                | None -> ()
        List.rev events

    let update sector player forward drift dt = advance None sector player forward drift dt

    // Die vorhandenen Fundsysteme entscheiden selbst über eine gelungene
    // Bergung. Alte Spielstände übernehmen diese Abschlüsse ohne zweite Prämie.
    let private resolvedElsewhere poi outer wreckDone (p: DiscoveryPlace) =
        match p.Source with
        | IndexPlace id -> SectorPoi.doneAt poi SectorPoi.sites.[id]
        | OuterPlace route -> OuterRoutes.has outer route
        | WreckPlace _ -> wreckDone
        | _ -> false

    let private restoreResolved sites poi outer wreckDone =
        for p in sites do
            if resolvedElsewhere poi outer wreckDone p then
                stages.[p.Key] <- DiscoveryStage.Examined
                if isLead p then leads.[p.Sector] <- None

    let restoreEcho poi outer mika = restoreResolved EchoWeselDiscoveries.places poi outer mika
    let restoreTheta poi outer ear = restoreResolved BochummenDiscoveries.places poi outer ear
    let restoreNordermuend poi outer kormoran = restoreResolved NordermuendDiscoveries.places poi outer kormoran
    let restoreMuensterwall poi outer friedensbote = restoreResolved MuensterwallDiscoveries.places poi outer friedensbote

    let updateKepler player forward time dt completed unit00 =
        advance completed KeplerLayout.sector player forward (Some unit00) dt

    let updateHerrfort player forward dt completed =
        advance completed HerrfortSites.sector player forward None dt

    let updateEissen player forward dt completed =
        advance completed EissenSites.sector player forward None dt

    let updateRim sector player forward dt completed =
        advance completed sector player forward None dt

    let private resolve sites completed poi outer wreckDone =
        match completed with
        | Some _ -> completed
        | None ->
            sites |> Array.tryPick (fun p ->
                if stage p < DiscoveryStage.Examined && resolvedElsewhere poi outer wreckDone p then Some p.Key
                else None)

    let updateNordermuend player forward time dt completed poi outer kormoran =
        let resolved = resolve NordermuendDiscoveries.places completed poi outer kormoran
        let convoyPos, _, _ = NordermuendCycle.convoyPose time
        advance resolved NordermuendLayout.sector player forward (Some convoyPos) dt

    let updateMuensterwall player forward time dt completed poi outer friedensbote =
        let resolved = resolve MuensterwallDiscoveries.places completed poi outer friedensbote
        let convoyPos, _, _ = MuensterwallCycle.westfaliaPose time
        advance resolved MuensterwallLayout.sector player forward (Some convoyPos) dt

    let updateEcho player forward time dt completed poi outer mika =
        let resolved = resolve EchoWeselDiscoveries.places completed poi outer mika
        advance resolved EchoLayout.sector player forward (Some (EchoCycle.courier time)) dt

    let updateTheta player forward time dt completed poi outer ear =
        let resolved = resolve BochummenDiscoveries.places completed poi outer ear
        advance resolved ThetaLayout.sector player forward (Some (ThetaCycle.probe time)) dt

    let updateFlight sector player forward drift dt speed heat time scan =
        let nearby =
            if sector <> 1 then None
            else
                OfenhausenDiscoveries.workshops |> Array.tryPick (fun p ->
                    match p.Source with
                    | Workshop i when stage p <> DiscoveryStage.Examined ->
                        let w = OfenSites.all.[i]
                        if Vec3.distanceSq w.Site.Position player <= 430.*430. then Some w else None
                    | _ -> None)
        let completed, consumed = OfenSurvey.update nearby player forward speed heat time dt scan
        advance completed sector player forward drift dt, consumed

    /// Anzeigename eines benannten Ortes.
    let name (place: DiscoveryPlace) =
        match place.Source with
        | SightPlace n -> n
        | ZoneSight (n, _, _) -> n
        | Workshop i -> OfenSites.all.[i].Site.Name
        | WreckPlace id ->
            WreckFields.forSector place.Sector
            |> Array.tryFind (fun w -> w.Stock.Id = id)
            |> Option.map (fun w -> w.Name) |> Option.defaultValue place.Unknown
        | DriftPlace ->
            if place.Sector = EchoLayout.sector then EchoCycle.courierName
            elif place.Sector = ThetaLayout.sector then ThetaCycle.probeName
            elif place.Sector = KeplerLayout.sector then "Drohne »UNIT-00«"
            elif place.Sector = NordermuendLayout.sector then "Lotsenverband »Norderstrom«"
            elif place.Sector = MuensterwallLayout.sector then "Schlichter-Konvoi »Westfalia«"
            elif place.Sector = 1 then "Tiegel-Konvoi »Glutfluss«"
            else DriftStream.orbit place.Sector |> Option.map (fun o -> o.Name) |> Option.defaultValue place.Unknown
        | IndexPlace site -> SectorPoi.sites |> Array.tryFind (fun s -> s.Id = site) |> Option.map (fun s -> s.Name) |> Option.defaultValue place.Unknown
        | OuterPlace route ->
            if route >= 0 && route < OuterRoutes.sites.Length then OuterRoutes.sites.[route].Name
            else place.Unknown

    let private speakersFor sector =
        if sector = HerrfortSites.sector then [| "FLUGLEITUNG MORGENLICHT"; "WESTWACHT"; "NORDWACHT" |]
        elif sector = EissenSites.sector then [| "KÜHLKREIS RAUREIF"; "LEITSTAND PUMPE 3"; "EISERNTER NANSEN" |]
        elif sector = RimSites.dortmond then [| "LETZTE LEINE"; "BERGUNGSSCHLEPPER PHOENIX"; "BERGUNGSBOHRER EXPORT" |]
        elif sector = RimSites.bielefehlt then [| "GRAUE WACHT"; "FEUERWART WIM ADERS"; "BAKENSCHLEPPER LEINEWEBER" |]
        elif sector = EchoLayout.sector then [| "FUNKERIN MERLE"; "BOJENWART NACHHALL"; "HAFENBARKASSE LIPPE"; "SCHÜRFKUTTER BASALT" |]
        elif sector = ThetaLayout.sector then [| "BANDKAMMER THETA"; "MESSFÄHRE PLANETARIUM"; "KURIER TIEF IM WESTEN"; "RELAISBARKASSE RÜCKKOPPLUNG" |]
        elif sector = KeplerLayout.sector then [| "HAFENLEITUNG KEPLER-07"; "WERFTBARKASSE NIETENZÄHLER"; "MONTAGESCHLEPPER NIETENLOTTE"; "WERFT-SHUTTLE STEMPELKARTE" |]
        elif sector = NordermuendLayout.sector then [| "HAUPTKAI KRONWERK"; "LOTSE VIER"; "KONTORSCHLEPPER NORDERWALL"; "ZOLLAMT II" |]
        elif sector = MuensterwallLayout.sector then [| "KANALHAFEN SPEICHERSTIEGE"; "WACHTURM TÜRMER"; "SCHLICHTER WESTFALIA"; "FRIEDENSHALLE" |]
        elif sector = 1 then [| "HÜTTENLEITSTAND"; "WERKSBARKASSE HENKELMANN"; "SCHMELZER KALLE BRUNS"; "PENDEL RUSSKEHLE" |]
        else [| "DISPO KESTREL"; "VERMESSER LOT UND LAGE"; "SCHLEPPER GRAUE LIESE"; "SCHLEPPER LANGE GRETE" |]

    let private leadLines : (string -> int -> string)[] =
        [| fun hint bonus -> sprintf "Wo du schon draußen bist: Da gibt's %s. Lot und Lage legt %d CR drauf, wenn du es vermisst." hint bonus
           fun hint bonus -> sprintf "Noch was für dein Logbuch. Einer von uns hat %s gesehen. Ich leg dir die Spur aufs Band, %d CR extra, wenn du hinfliegst." hint bonus
           fun hint bonus -> sprintf "Ein Kumpel von mir schwört, da draußen gibt's %s. Flieg hin und sag mir, ob er lügt. Sind %d CR für dich drin." hint bonus |]

    /// Funkspruch zu einer neuen Spur: Rufzeichen und Text. `roll` wählt Sprecher und Satz.
    let leadCall (lead: DiscoveryPlace) (after: DiscoveryPlace option) (roll: int) =
        let speakers = speakersFor lead.Sector
        let speaker = speakers.[abs roll % speakers.Length]
        let line =
            if lead.Sector = HerrfortSites.sector then
                sprintf "Die Aufklärung meldet %s. Für die Bestätigung erhalten Sie %d CR zusätzlich." lead.Hint LeadBonus
            elif lead.Sector = EissenSites.sector then
                sprintf "Die Schicht meldet %s. Raureif vergütet die Prüfung mit %d CR zusätzlich." lead.Hint LeadBonus
            elif lead.Sector = RimSites.dortmond then
                sprintf "Die Berger melden %s. Das Dock zahlt %d CR extra." lead.Hint LeadBonus
            elif lead.Sector = RimSites.bielefehlt then
                sprintf "Die Lotsen melden %s. Die Wacht legt %d CR dazu." lead.Hint LeadBonus
            elif lead.Sector = EchoLayout.sector then
                sprintf "Auf dem Hafenband melden sie %s. Für die Peilung gibt’s %d CR extra." lead.Hint LeadBonus
            elif lead.Sector = ThetaLayout.sector then
                sprintf "Auf Kanal sieben melden sie %s. Theta zahlt %d CR extra für eine Messung." lead.Hint LeadBonus
            elif lead.Sector = KeplerLayout.sector then
                sprintf "Werftfunk meldet draußen %s. Für die Vermessung schreibt Kepler %d CR gut." lead.Hint LeadBonus
            elif lead.Sector = NordermuendLayout.sector then
                sprintf "Die Hafenwacht verzeichnet %s. Für die Vermessung zahlt das Kontor %d CR zusätzlich." lead.Hint LeadBonus
            elif lead.Sector = MuensterwallLayout.sector then
                sprintf "Das Stiftsarchiv vermerkt %s. Für die Bestätigung zahlt die Speicherstiege %d CR zusätzlich." lead.Hint LeadBonus
            else leadLines.[abs (roll / speakers.Length) % leadLines.Length] lead.Hint LeadBonus
        speaker, (match after with Some p -> p.Report + " " + line | None -> line)

    /// Zufallszahl für `leadCall`.
    let roll () = random.Next(1000)

    // ---------------------------------------------------------------------------------
    //  Sektorlage: Ein neuer Einsatz meldet sich in Gütsel erst als unklares Signal.
    //  Die Farbe sagt, welche Art (Zeichensprache), Titel und Entfernung kommen erst mit
    //  der Peilung oder in der Nähe. Der Einsatz selbst ist das Untersuchen.

    /// Ab dieser Entfernung ist ein Einsatz auch ohne Peilung klar.
    let SignalNameRange = 900.0

    /// Ein Funksignal füllt bei der Peilung einen Kegel wie ein Körper dieses Radius.
    let SignalRadius = 60.0

    [<Literal>]
    let SignalMark = "lage-signal"

    /// Kennung eines Einsatzes (Titel und Ort), als Merker speicherbar.
    let signalId (op: SectorOp) =
        let text = sprintf "%s|%.0f|%.0f|%.0f" op.Title op.Position.X op.Position.Y op.Position.Z
        let mutable h = 17
        for c in text do h <- (h * 31 + int c) % 99991
        h + 1

    let mutable private signalPeil = 0.0
    let mutable private signalFor = 0

    /// In den ausgebauten Sektoren beginnt ein Einsatz als unklarer Kontakt.
    let signalLife (op: SectorOp) = (op.Sector >= 0 && op.Sector <= ThetaLayout.sector) || op.Sector = NordermuendLayout.sector || op.Sector = MuensterwallLayout.sector

    /// Ist der Einsatz klar (Titel, Ort, Entfernung)?
    let signalNamed (op: SectorOp) = not (signalLife op) || mark SignalMark = signalId op

    /// Peilfortschritt für das laufende unklare Signal (0 bis 1).
    let signalProgress (op: SectorOp) =
        if signalFor = signalId op then min 1.0 (signalPeil / PeilSeconds) else 0.0

    /// Sinn des Signals in der Zeichensprache (WELT_REGELN §6), ohne Titel.
    let signalSense (op: SectorOp) =
        match op.Kind with
        | Lifeboat -> "Weißes Blitzlicht: Leben in Not"
        | Flotsam -> "Bernstein: Bergungsgut"
        | Distress | Bounty -> "Rot: Not oder Gefahr"

    /// Ein Frame für das laufende Angebot. Liefert true, wenn es gerade klar geworden ist.
    let updateSignal (op: SectorOp option) (player: Vec3) (forward: Vec3) (dt: float) =
        match op with
        | Some op when not (signalNamed op) ->
            let id = signalId op
            if signalFor <> id then
                signalFor <- id
                signalPeil <- 0.0
            if aimed player forward op.Position SignalRadius then signalPeil <- signalPeil + dt
            else signalPeil <- max 0.0 (signalPeil - dt * 2.0)
            if signalPeil >= PeilSeconds || Vec3.distance player op.Position <= SignalNameRange then
                setMark SignalMark id
                signalPeil <- 0.0
                true
            else false
        | _ -> false
