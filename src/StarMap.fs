namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core
open Fable.Core.JsInterop

[<RequireQualifiedAccess>]
module StarMap =
    // Koordinaten in Prozent der nutzbaren Fläche, unabhängig von Zoom und Fenstergröße.
    let private layout =
        [| "outer-belt", ("Kestrel", 22, 46)
           "slag-refinery", ("Helios-IV", 40, 20)
           "frontier-drift", ("Drift-9", 39, 67)
           "kepler-yard", ("Kepler-07", 65, 44)
           "aether-relay", ("Theta", 74, 5)
           "morgenlicht-bastion", ("Morgenlicht", 80, 56)
           "kaltstrom", ("Raureif", 12, 8)
           "wracksaum", ("Letzte Leine", 64, 94)
           "schleierpass", ("Graue Wacht", 11, 92)
           "nordermuend", ("Kronwerk", 94, 42) |]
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
    let private nodes =
        sectors |> Array.mapi (fun i sector ->
            Map.tryFind sector.Id layout
            |> Option.defaultValue (sector.Name, 20 + (i % 4)*20, 25 + (i / 4)*35))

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

    [<Import("drawLinks", "../src/chart.js")>]
    let private drawLinks (buttons: HTMLButtonElement[]) (edges: (int * int)[]) (path: int[]) (cuts: (int * int)[]) : unit = jsNative

    [<Import("mountChart", "../src/chart.js")>]
    let private mountChart (root: HTMLElement) (skills: bool) (trading: bool)
                           (refresh: unit -> unit) (sectors: SectorDef[]) (hull: HullSpec) : unit = jsNative

    /// economy: Lagen, Gerüchte und stehende Linien aus Situations.chart (WIRTSCHAFT_2601AE.md, Stufe 4).
    let show skills trading hull origin (cargo: CargoHold) (markets: StationMarket[]) terms (blockade: BlockadeState) (economy: ChartView) (watch: Attendance.Watch) target via onCourse (poiLog: SectorPoi.Log) onPin onClose =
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
        let poiList = get "star-map-pois"
        poiList.textContent <- ""
        let poiButtons =
            SectorPoi.bySector.[selected] |> Array.map (fun _ ->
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
        let update () =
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
            (get "star-map-poi-title").textContent <- sprintf "Erkundungsziele · %d/%d" count pois.Length
            let found,total = Discovery.progress selected
            let survey = get "chart-survey"
            survey.hidden <- (total = 0)
            survey.textContent <- sprintf "%d von %d Orten vermessen" found total
            survey.setAttribute("style", sprintf "--survey:%d%%" (100 * found / max 1 total))
            for j in 0 .. pois.Length-1 do
                let poi = pois.[j]
                let button,name,info,action = poiButtons.[j]
                let marked = pinned = Some poi.Id
                let km = (Vec3.distance sector.Outpost.Position poi.Position / 1000.).ToString("0.0").Replace(".",",")
                // Lebenszyklus: Ein Ort, den noch keiner gefunden hat, steht nur als Gerücht im Verzeichnis.
                let rumour = Discovery.forIndex poi.Id |> Option.filter (fun p -> not (Discovery.isNamed p))
                button.disabled <- rumour.IsSome
                name.textContent <- if rumour.IsSome then "Unbekannter Ort" else poi.Name
                info.textContent <-
                    match rumour with
                    | Some place -> sprintf "Gerücht · Es soll %s geben. Erst finden, dann peilen." place.Hint
                    | None when SectorPoi.doneAt poiLog poi -> "Abgeschlossen · " + poi.Report
                    | None -> sprintf "%s · %s km ab Hafen · %d CR" (SectorPoi.category poi.Kind) km poi.Fee
                action.textContent <-
                    if rumour.IsSome then "Noch nicht gefunden"
                    elif marked then "Peilung aufheben" elif selected = origin then "Im Cockpit peilen" else "Kurs setzen und peilen"
                button.setAttribute("aria-pressed",if marked then "true" else "false")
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
        let change next stop =
            course <- next
            courseVia <- stop
            selectedVia <- stop
            onCourse next stop
            updateStops ()
            update ()
        set?onclick <- fun () -> change (Some sectors.[selected].Id) selectedVia
        clear?onclick <- fun () -> change None None
        poiButtons |> Array.iteri (fun j (button,_,_,_) ->
            button.onclick <- fun _ ->
                let poi = SectorPoi.bySector.[selected].[j]
                let rumour = Discovery.forIndex poi.Id |> Option.exists (fun p -> not (Discovery.isNamed p))
                if not rumour then
                    pinned <- if pinned = Some poi.Id then None else Some poi.Id
                    onPin pinned
                    if pinned.IsSome && selected <> origin then change (Some sectors.[selected].Id) selectedVia
                    else update ())
        root?onclose <- fun () -> onClose ()
        updateStops ()
        update ()
        showNeighbors ()
        mountChart root skills trading update sectors hull
