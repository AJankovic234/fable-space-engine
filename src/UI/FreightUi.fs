namespace SpaceEngine

open Browser.Dom
open Browser.Types

type FreightUi =
    { Destination: HTMLSelectElement; Offers: HTMLButtonElement[]; Deliver: HTMLButtonElement; Return: HTMLButtonElement
      mutable Origin: int; mutable Select: unit -> unit; mutable Request: FreightAction option }

[<RequireQualifiedAccess>]
module FreightUi =
    let private get id = document.getElementById id
    let private button id = get id :?> HTMLButtonElement
    let private show (node: HTMLElement) visible =
        if visible then node.removeAttribute "hidden" else node.setAttribute ("hidden","")

    let create () =
        let ui =
            { Destination = get "freight-destination" :?> HTMLSelectElement
              Offers = Freight.sizes |> Array.map (fun tonnes -> button ("freight-accept-" + string tonnes))
              Deliver = button "freight-deliver"; Return = button "freight-return"
              Origin = -1; Select = ignore; Request = None }
        ui.Destination.addEventListener ("change", fun _ -> ui.Select ())
        ui.Offers |> Array.iteri (fun i offer ->
            offer.addEventListener ("click", fun _ -> ui.Request <- Some (AcceptLoad(int ui.Destination.value, Freight.sizes.[i]))))
        ui.Deliver.addEventListener ("click", fun _ -> ui.Request <- Some DeliverLoad)
        ui.Return.addEventListener ("click", fun _ -> ui.Request <- Some ReturnLoad)
        (button "freight-route").addEventListener ("click", fun _ -> (button "tab-routes").click (); (button "tab-routes").focus ())
        ui

    /// Linienfracht stehender Linien: je Posten zwei Größen, solange Platz und Lager reichen.
    let private showLines ui (cargo: CargoHold) (offers: LineOffer[]) =
        let list = get "freight-line-offers"
        list.innerHTML <- ""
        show (get "freight-lines") (offers.Length > 0)
        let free = TradeSystem.freeVolume cargo
        for offer in offers do
            let good = TradeSystem.commodities.[int offer.Good]
            let row = document.createElement "article"
            row.className <- "freight-line"
            let title = document.createElement "p"
            title.textContent <- sprintf "%s · %s nach %s" offer.Line good.Name (Freight.portName offer.Destination)
            let cause = document.createElement "small"
            cause.textContent <- sprintf "%s · Lager hier %d · %d %s" offer.Cause offer.Stock
                                     (Freight.hops offer.Origin offer.Destination)
                                     (if Freight.hops offer.Origin offer.Destination = 1 then "Sprung" else "Sprünge")
            let buttons = document.createElement "div"
            buttons.className <- "freight-buttons"
            for tonnes in Freight.sizes do
                let amount = Freight.units offer.Good tonnes
                let accept = document.createElement "button" :?> HTMLButtonElement
                accept.setAttribute ("type", "button")
                accept.disabled <- tonnes > free || amount > offer.Stock
                accept.textContent <- sprintf "%d t · %d CR" tonnes (Freight.lineFee offer.Origin offer.Destination tonnes)
                let detail = document.createElement "small"
                detail.textContent <-
                    if tonnes > free then sprintf "%d t Platz fehlen" (tonnes - free)
                    elif amount > offer.Stock then sprintf "Lager reicht nicht für %d" amount
                    else sprintf "%d %s übernehmen" amount good.ShortName
                accept.appendChild detail |> ignore
                accept.addEventListener ("click", fun _ ->
                    ui.Request <- Some (AcceptLine (offer.Line, offer.Good, offer.Destination, tonnes)))
                buttons.appendChild accept |> ignore
            row.appendChild title |> ignore
            row.appendChild cause |> ignore
            row.appendChild buttons |> ignore
            list.appendChild row |> ignore

    /// Schattenfracht der Fixer: je Angebot zwei Größen mit Honorar und Zoll-Scan am Ziel.
    /// scan nennt den Scan in Prozent für Zielhafen und Tonnen (Customs.scan).
    let private showShadow ui (cargo: CargoHold) (offers: ShadowOffer[]) (scan: int -> int -> int) =
        let list = get "freight-shadow-offers"
        list.innerHTML <- ""
        show (get "freight-shadow") (offers.Length > 0)
        let free = TradeSystem.freeVolume cargo
        for offer in offers do
            let good = TradeSystem.commodities.[int offer.Run.Good]
            let row = document.createElement "article"
            row.className <- "freight-line freight-shadow-run"
            let title = document.createElement "p"
            title.textContent <- sprintf "%s · %s nach %s" offer.Run.Fixer good.Name (Freight.portName offer.Destination)
            let hops = Freight.hops offer.Origin offer.Destination
            let story = document.createElement "small"
            story.textContent <- sprintf "%s · Lager hier %d · %d %s" offer.Run.Story offer.Stock hops (if hops = 1 then "Sprung" else "Sprünge")
            let buttons = document.createElement "div"
            buttons.className <- "freight-buttons"
            for tonnes in Freight.sizes do
                let amount = Freight.units offer.Run.Good tonnes
                let fee = Freight.shadowFee offer.Origin offer.Destination tonnes
                let risk = scan offer.Destination tonnes
                let accept = document.createElement "button" :?> HTMLButtonElement
                accept.setAttribute ("type", "button")
                accept.disabled <- tonnes > free || not (Freight.shadowFits offer tonnes)
                accept.textContent <- sprintf "%d t · %d CR" tonnes fee
                let detail = document.createElement "small"
                detail.textContent <-
                    if tonnes > free then sprintf "%d t Platz fehlen" (tonnes - free)
                    elif amount > offer.Stock then sprintf "Lager reicht nicht für %d" amount
                    elif amount > offer.Room then sprintf "%s nimmt keine %d mehr auf" (Freight.portName offer.Destination) amount
                    else sprintf "%d %s · Zoll-Scan %d %%, bei Fund %d CR Strafe" amount good.ShortName risk fee
                accept.appendChild detail |> ignore
                accept.addEventListener ("click", fun _ -> ui.Request <- Some (AcceptShadow (offer.Run.Name, tonnes)))
                buttons.appendChild accept |> ignore
            row.appendChild title |> ignore
            row.appendChild story |> ignore
            row.appendChild buttons |> ignore
            list.appendChild row |> ignore

    /// lines: Linienfracht der Frachtbörse aus Freight.lineOffers; shadow: Schattenfracht aus Freight.shadowOffers.
    let refresh ui cargo port trading terms escortPort credits (lines: LineOffer[]) (shadow: ShadowOffer[]) (scan: int -> int -> int) =
        show (get "freight-board") trading
        if trading then
            show (get "freight-offers") cargo.Freight.IsNone
            show (get "freight-active") cargo.Freight.IsSome
            let origin = match cargo.Freight with Some job -> job.Origin | None -> port
            let run = cargo.Freight |> Option.bind Freight.shadowRun
            (get "freight-goods").textContent <-
                match cargo.Freight |> Option.bind (fun job -> job.Load), run with
                | Some load, Some run -> TradeSystem.commodities.[int load.Good].Name + " · Schattenfracht von " + run.Fixer
                | Some load, None -> TradeSystem.commodities.[int load.Good].Name + " · " + load.Line
                | None, _ -> Freight.goods origin
            match cargo.Freight with
            | Some job ->
                (get "freight-manifest").textContent <-
                    match job.Load, run with
                    | Some load, Some run ->
                        sprintf "%d %s ohne Zollsiegel von %s · %s → %s · %d CR bei Übergabe" (Freight.units load.Good job.Tonnes)
                            TradeSystem.commodities.[int load.Good].Name run.Fixer (Freight.portName job.Origin) (Freight.portName job.Destination) job.Fee
                    | Some load, None ->
                        sprintf "%d %s für die %s · %s → %s · %d CR bei Übergabe" (Freight.units load.Good job.Tonnes)
                            TradeSystem.commodities.[int load.Good].Name load.Line (Freight.portName job.Origin) (Freight.portName job.Destination) job.Fee
                    | None, _ ->
                        sprintf "%d t versiegelt · %s → %s · %d CR bei Übergabe" job.Tonnes (Freight.portName job.Origin) (Freight.portName job.Destination) job.Fee
                (get "freight-instruction").textContent <-
                    match run with
                    | Some _ when port <> job.Destination ->
                        Freight.hint port job +
                            sprintf " Zoll-Scan beim Andocken in %s: %d %%. Bei Fund zieht AETHER die Ware ein, Strafe %d CR."
                                (Freight.portName job.Destination) (scan job.Destination job.Tonnes) job.Fee
                    | _ -> Freight.hint port job
                show ui.Deliver (port = job.Destination)
                show ui.Return (port = job.Origin)
                show (button "freight-route") (port <> job.Destination)
            | None ->
                if ui.Origin <> port then
                    ui.Origin <- port
                    ui.Destination.innerHTML <- ""
                    for target in TradeRoutes.neighbors port do
                        let opt = document.createElement "option" :?> HTMLOptionElement
                        opt.value <- string target
                        opt.textContent <- Freight.portName target
                        ui.Destination.appendChild opt |> ignore
                let free = TradeSystem.freeVolume cargo
                ui.Select <- fun () ->
                    let target = int ui.Destination.value
                    let fee = TradeRoutes.convoyFee terms escortPort target
                    (get "freight-passage").textContent <-
                        if fee = 0 then "Die Station stellt die Ladung. Die sichere Überfahrt ist kostenlos."
                        elif credits < fee then
                            sprintf "Die Station stellt die Ladung. Für das Geleit fehlen %d CR. Der Eigenflug ist kostenlos." (fee - credits)
                        else
                            sprintf "Die Station stellt die Ladung. Geleit kostet %d CR. Bis zur Ablieferung bleiben dir damit %d CR." fee (credits - fee)
                    ui.Offers |> Array.iteri (fun i offer ->
                        let tonnes = Freight.sizes.[i]
                        offer.disabled <- tonnes > free
                        offer.textContent <- sprintf "%d t · %d CR" tonnes (Freight.fee target tonnes)
                        let detail = document.createElement "small"
                        detail.textContent <-
                            if offer.disabled then sprintf "%d t Platz fehlen" (tonnes - free)
                            elif tonnes = free then "Annehmen · füllt den Frachtraum"
                            else sprintf "Annehmen · danach %d t frei" (free - tonnes)
                        offer.appendChild detail |> ignore)
                ui.Select ()
                showLines ui cargo lines
                showShadow ui cargo shadow scan
