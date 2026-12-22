namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core
open Fable.Core.JsInterop

[<RequireQualifiedAccess>]
module StarMap =
    // Feste Positionen in Prozent der Kartenfläche, unabhängig von Kurs und Zoom.
    let private layout =
        [| "outer-belt", ("Kestrel", 29, 38)
           "slag-refinery", ("Helios-IV", 42, 13)
           "frontier-drift", ("Drift-9", 42, 56)
           "kepler-yard", ("Kepler-07", 56, 36)
           "aether-relay", ("Theta", 60, 3)
           "morgenlicht-bastion", ("Morgenlicht", 74, 50)
           "kaltstrom", ("Raureif", 25, 6)
           "wracksaum", ("Letzte Leine", 58, 72)
           "schleierpass", ("Graue Wacht", 24, 72)
           "nordermuend", ("Kronwerk", 76, 11)
           "muensterwall", ("Speicherstiege", 8, 42) |]
        |> Map.ofArray

    /// Symbol und Kurzwort der Stationsart für Knoten und Legende.
    let kindMark = function
        | MiningDepot -> "◆", "Bergbau"
        | Refinery -> "▲", "Hütte"
        | FrontierBazaar -> "✦", "Freihafen"
        | OrbitalYard -> "⬢", "Werft"
        | ResearchRelay -> "◎", "Relais"
        | FleetDock -> "⬟", "Flotte"

    /// Gefahrenstufe 1..4 als gefüllte und leere Marken.
    let dangerPips level =
        let filled = max 0 (min 4 level)
        String.replicate filled "▮" + String.replicate (4 - filled) "▯"

    let private sectors = Universe.sectors
    // Nur Kartenplätze. Es gibt dafür weder Sektor-IDs noch Tore oder Märkte.
    let private planned =
        [| 92, 4; 92, 44; 89, 82; 73, 92; 52, 98
           36, 90; 19, 98; 8, 77; 9, 12 |]

    let chartLayout (systems: SectorDef[]) =
        let mutable used = 0
        let ports =
            systems |> Array.map (fun sector ->
                match Map.tryFind sector.Id layout with
                | Some node -> node
                | None ->
                    let x,y = planned.[used]
                    used <- used + 1
                    sector.Name, x, y)
        ports, planned.[used..]

    let private nodes, future = chartLayout sectors

    let tryPort id = sectors |> Array.tryFindIndex (fun s -> s.Id = id)

    let nextPort origin target via =
        Option.orElse target via |> Option.bind tryPort |> Option.bind (TradeRoutes.nextHop origin)

    let route origin target =
        let ports = ResizeArray<int>()
        ports.Add origin
        let mutable next = TradeRoutes.nextHop origin target
        while next.IsSome do
            let port = next.Value
            ports.Add port
            next <- TradeRoutes.nextHop port target
        if ports.[ports.Count-1] = target then ports.ToArray() else Array.empty

    /// Concatenate two legs only when they form a route without backtracking.
    let routeThrough origin target via =
        let first, second = route origin via, route via target
        if first.Length < 2 || second.Length < 2 then None
        else
            let path = Array.append first second.[1..]
            if (Array.distinct path).Length = path.Length then Some path else None

    let validStop origin target via =
        match Option.bind tryPort target, Option.bind tryPort via with
        | Some destination, Some stop -> (routeThrough origin destination stop).IsSome
        | _ -> false

    let private edges =
        [| for origin in 0 .. sectors.Length-1 do
               for target in TradeRoutes.neighbors origin do
                   if origin < target || not (Array.contains origin (TradeRoutes.neighbors target)) then
                       yield origin,target |]

    let private get id = document.getElementById id
    let private dialog () = get "star-map"
    let visible () = (dialog ()).hasAttribute "open"

    [<Import("drawLinks", "../../src/UI/chart.js")>]
    let private drawLinks (buttons: HTMLButtonElement[]) (edges: (int * int)[]) (path: int[]) (cuts: (int * int)[]) : unit = jsNative

    [<Import("mountChart", "../../src/UI/chart.js")>]
    let private mountChart (root: HTMLElement) (skills: bool) (trading: bool)
                           (refresh: unit -> unit) (sectors: SectorDef[]) (hull: HullSpec)
                           (planned: (int * int)[]) : unit = jsNative

    let private storyCard sector local (log:SectorPoi.Log) follow =
        let panel = get "chart-story"
        let story = Adventures.stories.[sector]
        let actions = get "story-actions"
        actions.textContent <- ""
        let button label detail next =
            let b = document.createElement "button" :?> HTMLButtonElement
            b.setAttribute("type","button")
            b.textContent <- label
            if detail <> "" then
                let info = document.createElement "small"
                info.textContent <- detail
                b.appendChild info |> ignore
            if next = None then b.className <- "story-pause"
            b.onclick <- fun _ -> follow next
            actions.appendChild b |> ignore
        let finished = Adventures.ending log sector
        let active = Adventures.active log sector
        let completed = log.Endings |> Option.map Array.length |> Option.defaultValue 0
        panel?toggleAttribute("data-complete",finished.IsSome)
        (get "story-name").textContent <- story.Name
        let write status line target =
            (get "story-status").textContent <- sprintf "Abenteuer · %s · %d/%d gelöst" status completed Adventures.stories.Length
            (get "story-brief").textContent <- line
            (get "story-target").textContent <- target
        match finished with
        | Some id ->
            let ending = Adventures.branch id
            let extra = if Adventures.pathOf id = 1 then " · je Landung bis zu 15 Hüllenpunkte" else ""
            write "Abgeschlossen" ending.Outcome (sprintf "%s · %d CR%s" ending.Label (Adventures.reward id) extra)
        | None ->
            let id = defaultArg active (Adventures.code sector 0)
            let step = Adventures.stage log id
            let target =
                match step with
                | Adventures.Search (_,p) -> if Discovery.isNamed p then Discovery.name p else p.Unknown
                | Adventures.Choose -> "Wähle deinen Einsatz. Wechsel bis zum Abschluss möglich."
                | Adventures.Service job -> job.Name + " · " + SectorPoi.instruction log job
                | Adventures.Finale -> (Adventures.branch id).Job.Name + " · " + Adventures.hint id
            let status = sprintf "%s %d/5" (if active.IsSome then "Aktiv" else "Etappe") (Adventures.stepNumber step)
            let chosen = Adventures.pathOf id <> 0
            let brief = Adventures.description id step
            write status (if chosen then (Adventures.branch id).Label + " · " + brief else brief) target
            let course = if local then "" else " · mit Sprungkurs"
            let option path (b:Adventures.Branch) detail =
                let choice = Adventures.code sector path
                let label = if chosen then "Wechseln · " + b.Label else b.Label
                if choice <> id then button label (detail + course) (Some choice)
            if step = Adventures.Choose || chosen then
                option 1 story.Aid "Hilfe · 320 CR und Reparaturdienst"
                option 2 story.Run (sprintf "Zeitflug · %d s · 680 CR" (int (Adventures.limit sector)))
            elif active.IsNone then
                button (if local then "Spur aufnehmen" else "Kurs setzen und Spur aufnehmen") "Zwei mögliche Ausgänge" (Some id)
            if active.IsSome then button "Spur ausblenden" "" None

    /// economy: Lagen, Gerüchte und stehende Linien aus Situations.chart (WIRTSCHAFT_2601AE.md, Stufe 4).
    let show skills trading hull origin (cargo: CargoHold) (markets: StationMarket[]) terms (blockade: BlockadeState) (economy: ChartView) (watch: Attendance.Watch) target via onCourse (poiLog: SectorPoi.Log) onPin onAdventure onClose =
        let root = dialog ()
        let graph = get "star-map-nodes"
        let here,_,_ = nodes.[watch.Sector]
        let next,_,_ = nodes.[watch.Next]
        (get "chart-origin").textContent <- sectors.[origin].Name
        (get "star-map-watch").textContent <- sprintf "Doppel-A · %s → %s" here next
        graph.innerHTML <- ""
        let mutable course = target
        let mutable courseVia = via
        let mutable selectedVia = via
        let mutable selected = target |> Option.bind tryPort |> Option.defaultValue origin
        let mutable pinned = poiLog.Pinned
        let mutable surveyPin = poiLog.SurveyPin
        let mutable adventure = poiLog.Adventure
        let poiList = get "star-map-pois"
        poiList.textContent <- ""
        // Die Länge hängt vom ausgewählten Sektor und seinen benannten Orten ab.
        // Beim Umschalten einer Peilung bleiben die Schaltflächen im DOM.
        let mutable rows = [||]
        let buttonsFor count =
            if rows.Length <> count then
                poiList.textContent <- ""
                rows <- Array.init count (fun _ ->
                    let button = document.createElement "button" :?> HTMLButtonElement
                    button.className <- "poi-button"
                    button.setAttribute("type","button")
                    let part tag =
                        let child = document.createElement tag
                        button.appendChild child |> ignore
                        child
                    let name = part "strong"
                    let info = part "small"
                    let action = part "span"
                    action.className <- "poi-action"
                    poiList.appendChild button |> ignore
                    button,name,info,action)
            rows
        let buttons =
            nodes |> Array.mapi (fun i (label,x,y) ->
                let button = document.createElement "button" :?> HTMLButtonElement
                button.setAttribute("type", "button")
                button.className <- "star-map-node"
                let sector = sectors.[i]
                button.setAttribute("data-port", sector.Id)
                if i = watch.Sector then button.setAttribute("data-watch","")
                button.setAttribute("data-danger", string (max 1 (min 4 sector.DangerLevel)))
                let part tag cls text =
                    let node = document.createElement tag
                    node.className <- cls
                    node.textContent <- text
                    button.appendChild node |> ignore
                let world = document.createElement "img" :?> HTMLImageElement
                world.src <- "/assets/chart/" + sector.Id + ".webp"
                world.alt <- ""
                world.draggable <- false
                button.appendChild world |> ignore
                part "span" "chart-marker" ""
                part "span" "chart-cargo" "▣"
                part "span" "chart-situation" "⚠"
                match economy.Marks.[i] with
                | 2 -> button.setAttribute("data-situation", "running")
                | 1 -> button.setAttribute("data-situation", "rumour")
                | _ -> ()
                part "b" "star-map-sector" sector.Name
                if label <> sector.Name then
                    part "small" "star-map-call" (fst (kindMark sector.Outpost.Kind) + " " + label)
                part "span" "star-map-danger" (dangerPips sector.DangerLevel)
                button.title <- sprintf "%s · %s · Gefahr %d/4%s%s" sector.Name sector.Outpost.Name sector.DangerLevel
                                    (if i = watch.Sector then " · Doppel-A" else "")
                                    (match economy.Marks.[i] with 2 -> " · Lage" | 1 -> " · Gerücht" | _ -> "")
                button.setAttribute("style", sprintf "left:%d%%;top:%d%%" x y)
                graph.appendChild button |> ignore
                button)
        let set = get "star-map-set" :?> HTMLButtonElement
        let clear = get "star-map-clear" :?> HTMLButtonElement
        let stops = get "star-map-stop" :?> HTMLSelectElement
        let updateStops () =
            stops.innerHTML <- ""
            let add id label =
                let option = document.createElement "option" :?> HTMLOptionElement
                option.value <- id
                option.textContent <- label
                stops.appendChild option |> ignore
            add "" "Kein Zwischenstopp"
            for i in 0 .. sectors.Length-1 do
                if (routeThrough origin selected i).IsSome then
                    let label,_,_ = nodes.[i]
                    add sectors.[i].Id ("Über " + label)
            stops.hidden <- stops.options.length = 1
            stops.value <- defaultArg selectedVia ""
            if stops.value = "" then
                selectedVia <- None
                stops.value <- ""
        let rec update () =
            let path =
                selectedVia |> Option.bind tryPort |> Option.bind (routeThrough origin selected)
                |> Option.defaultWith (fun () -> route origin selected)
            let prices = terms ()
            drawLinks buttons edges path economy.Cuts
            for i in 0 .. buttons.Length-1 do
                let button = buttons.[i]
                let mark = Array.tryFindIndex ((=) i) path
                let isFreight = cargo.Freight |> Option.exists (fun freight -> freight.Destination = i)
                button.setAttribute("aria-pressed", if i = selected then "true" else "false")
                button?toggleAttribute("data-current", i = origin)
                button?toggleAttribute("data-freight", isFreight)
                let isStop = selectedVia = Some sectors.[i].Id
                button.setAttribute("aria-label", button.title + (if i = origin then " · eigener Sektor" else "") + (if isFreight then " · Lieferziel" else "") + (if isStop then " · Zwischenstopp" else ""))
                button.setAttribute("data-leg", mark |> Option.map string |> Option.defaultValue "")
                button?toggleAttribute("data-waypoint", isStop)
            let sector = sectors.[selected]
            (get "chart-kind").textContent <- snd (kindMark sector.Outpost.Kind)
            (get "star-map-title").textContent <- sector.Name
            (get "star-map-station").textContent <- sector.Outpost.Name
            let pois = SectorPoi.bySector.[selected]
            let count = pois |> Array.filter (SectorPoi.doneAt poiLog) |> Array.length
            let surveys = Discovery.chartSurveys selected
            let known = surveys |> Array.filter Discovery.isNamed
            let poiButtons = buttonsFor (pois.Length + known.Length)
            let found = known |> Array.filter (fun p -> Discovery.stage p = DiscoveryStage.Examined) |> Array.length
            let total = surveys.Length
            let completed,available = count+found,pois.Length+total
            (get "star-map-poi-title").textContent <- sprintf "Erkundungsziele · %d/%d" completed available
            let survey = get "chart-survey"
            survey.hidden <- (total = 0)
            survey.textContent <- sprintf "Hafenaufträge %d/%d · Vermessungen %d/%d · Noch unbekannt %d" count pois.Length found total (total-known.Length)
            let progress = 100 * completed / max 1 available
            survey.setAttribute("style", sprintf "--survey:%d%%" progress)
            (get "chart-story").hidden <- not trading
            if trading then
                storyCard selected (selected = origin) {poiLog with Adventure=adventure} (fun next ->
                    adventure <- next
                    onAdventure next
                    if next.IsSome && selected <> origin then change (Some sector.Id) selectedVia
                    else update ())
            let bind j id key blocked =
                let button,name,info,action = poiButtons.[j]
                let marked = (pinned,surveyPin) = (id,key)
                button.disabled <- blocked
                action.textContent <-
                    if blocked then "Noch nicht gefunden"
                    elif marked then "Peilung aufheben" elif selected = origin then "Im Cockpit peilen" else "Kurs setzen und peilen"
                button.setAttribute("aria-pressed",if marked then "true" else "false")
                button.onclick <- fun _ ->
                    if not blocked then
                        pinned <- if marked then None else id
                        surveyPin <- if marked then None else key
                        onPin pinned surveyPin
                        if not marked && selected <> origin then change (Some sector.Id) selectedVia
                        else update ()
                name,info
            for j in 0 .. pois.Length-1 do
                let poi = pois.[j]
                let km = (Vec3.distance sector.Outpost.Position poi.Position / 1000.).ToString("0.0").Replace(".",",")
                // Lebenszyklus: Ein Ort, den noch keiner gefunden hat, steht nur als Gerücht im Verzeichnis.
                let rumour = Discovery.forIndex poi.Id |> Option.filter (fun p -> not (Discovery.isNamed p))
                let name,info = bind j (Some poi.Id) None rumour.IsSome
                name.textContent <- if rumour.IsSome then "Unbekannter Ort" else poi.Name
                info.textContent <-
                    match rumour with
                    | Some place -> sprintf "Gerücht · Es soll %s geben. Erst finden, dann peilen." place.Hint
                    | None when SectorPoi.doneAt poiLog poi -> "Abgeschlossen · " + poi.Report
                    | None -> sprintf "%s · %s km ab Hafen · %d CR" (SectorPoi.category poi.Kind) km poi.Fee
            for j in 0 .. known.Length-1 do
                let place = known.[j]
                let name,info = bind (pois.Length+j) None (Some place.Key) false
                name.textContent <- Discovery.name place
                info.textContent <-
                    if Discovery.stage place = DiscoveryStage.Examined then
                        let report =
                            if selected=EchoLayout.sector then EchoRules.chartReport place
                            elif selected=RimSites.dortmond then DortmondRules.chartReport place
                            else place.Report
                        "Vermessen · " + report
                    else
                        let location =
                            match Discovery.extent place None with
                            | Some (p,_) -> sprintf "%d m ab Hafen" (int (Vec3.distance sector.Outpost.Position p))
                            | None -> "Bewegliches Ziel"
                        let fee = if place.Fee > 0 then sprintf " · %d CR" place.Fee else ""
                        "Vermessung · " + location + fee
            (get "star-map-lore").textContent <- sector.Subtitle
            let situation = get "chart-situation"
            let notes = economy.Notes.[selected]
            situation.hidden <- notes.Length = 0
            let list = get "chart-situation-notes"
            list.textContent <- ""
            for note in notes do
                let item = document.createElement "li"
                item.textContent <- note
                item.setAttribute("data-kind",
                    if note.StartsWith "Gerücht" then "rumour"
                    elif note.StartsWith "Hilfsziel" then "help"
                    elif note.StartsWith "Tor nach" then "cut"
                    else "running")
                list.appendChild item |> ignore
            (get "star-map-portrait").setAttribute("data-port", sector.Outpost.Id)
            let risk = get "chart-risk"
            risk.setAttribute("data-danger", string sector.DangerLevel)
            risk.textContent <- "Gefahr " + dangerPips sector.DangerLevel
            risk.setAttribute("aria-label", sprintf "Gefahr %d von 4" sector.DangerLevel)
            (get "star-map-summary").textContent <-
                let services = if sector.Outpost.HasUpgrades then "Handel · Ausrüstung" else "Handel"
                if (WreckFields.forSector selected).Length > 0 then services + " · Trümmerfeld" else services
            (get "chart-jumps").textContent <-
                match path.Length with
                | 0 | 1 -> "Kursplanung"
                | 2 -> "Route · 1 Sprung"
                | n -> sprintf "Route · %d Sprünge" (n - 1)
            (get "star-map-course").textContent <-
                if selected = origin then "Ziel auf der Karte wählen"
                elif path.Length = 0 then "Kein Kurs verfügbar"
                else path |> Array.map (fun i -> let label,_,_ = nodes.[i] in label) |> String.concat "  →  "
            let forecast = get "star-map-forecast"
            forecast.hidden <- path.Length <= 1
            if path.Length > 1 then
                let next = path.[1]
                let market = Blockade.forecastMarket blockade next markets.[next]
                let sale, _ = TradeRoutes.quoteSaleFor prices market cargo
                let fee = TradeRoutes.convoyFee prices blockade.EscortPort next
                forecast.textContent <-
                    let port,_,_ = nodes.[next]
                    // markets ist im Handelsflug das Marktwissen (MarketKnowledge.view), nicht der echte Stand.
                    let known = if trading && next < economy.Prices.Length then " · " + economy.Prices.[next] else ""
                    sprintf "%s · Verkauf %d CR · Geleit %d CR%s" port sale.CreditsDelta fee known
            (get "star-map-freight").textContent <-
                match cargo.Freight with
                | Some job -> sprintf "%d t Auftragsfracht nach %s · %d CR bei Ablieferung" job.Tonnes (Freight.portName job.Destination) job.Fee
                | None -> ""
            (get "star-map-active").textContent <-
                course |> Option.bind tryPort |> Option.map (fun i ->
                    let destination,_,_ = nodes.[i]
                    match courseVia |> Option.bind tryPort with
                    | Some stop ->
                        let label,_,_ = nodes.[stop]
                        "Aktiver Kurs · " + destination + " über " + label
                    | None -> "Aktiver Kurs · " + destination)
                |> Option.defaultValue ""
            set.hidden <- path.Length <= 1 || (course = Some sector.Id && courseVia = selectedVia)
            clear.hidden <- course.IsNone
        and change next stop =
            course <- next
            courseVia <- stop
            selectedVia <- stop
            onCourse next stop
            updateStops ()
            update ()
        let neighbors = get "chart-neighbors"
        let rec select i =
            if selected <> i then
                selected <- i
                selectedVia <- if course = Some sectors.[i].Id then courseVia else None
                updateStops ()
                update ()
                showNeighbors ()
                (root.querySelector ".chart-detail").scrollTop <- 0.
        and showNeighbors () =
            neighbors.textContent <- ""
            for i in TradeRoutes.neighbors selected do
                let link = document.createElement "button" :?> HTMLButtonElement
                link.textContent <- sectors.[i].Name
                link.onclick <- fun _ ->
                    select i
                    buttons.[i].focus ()
                neighbors.appendChild link |> ignore
        buttons |> Array.iteri (fun i button -> button.onclick <- fun _ -> select i)
        stops?onchange <- fun () ->
            selectedVia <- if stops.value = "" then None else Some stops.value
            update ()
        set?onclick <- fun () -> change (Some sectors.[selected].Id) selectedVia
        clear?onclick <- fun () -> change None None
        root?onclose <- fun () -> onClose ()
        updateStops ()
        update ()
        showNeighbors ()
        mountChart root skills trading update sectors hull future
