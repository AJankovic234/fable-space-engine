namespace SpaceEngine

open Browser.Dom
open Browser.Types

type ShopUi =
    { Root: HTMLElement
      Shipyard: ShipyardUi
      FreightDesk: FreightUi
      Buttons: HTMLButtonElement[]
      Prices: HTMLElement[]
      Credits: HTMLElement
      Heading: HTMLElement
      Bulletin: HTMLElement
      Notice: HTMLElement
      Cargo: HTMLElement
      CargoMeter: HTMLProgressElement
      MarketButtons: HTMLButtonElement[]
      BuyFiveButtons: HTMLButtonElement[]
      SellButtons: HTMLButtonElement[]
      SellFiveButtons: HTMLButtonElement[]
      Stock: HTMLElement[]
      Owned: HTMLElement[]
      /// Pfeil und Grund je Warenzeile (SupplyChains.report).
      Trends: HTMLElement[]
      /// Hafenlage über der Markttabelle: Versorgung, Betriebe, Linien.
      PortEconomy: HTMLElement
      SellAll: HTMLButtonElement
      Expand: HTMLButtonElement
      RepairCredits: HTMLButtonElement
      RepairScrap: HTMLButtonElement
      RepairStatus: HTMLElement
      AddonButtons: HTMLButtonElement[]
      Next: HTMLButtonElement
      mutable Purchase: int
      mutable AddonPurchase: int
      mutable TradeAction: int
      mutable RepairAction: int
      mutable TravelAction: int
      mutable Depart: bool
      mutable Advance: bool
      mutable TabChanged: bool }

/// Handelsaktionen am Markt. Je Ware gibt es Kaufen, Verkaufen und beides für fünf Einheiten.
[<RequireQualifiedAccess>]
module MarketAction =
    let sellAll = 1000
    let expand = 1001
    let buy good = good
    let sell good = 100 + good
    let buyFive good = 200 + good
    let sellFive good = 300 + good

[<RequireQualifiedAccess>]
module Shop =
    let private cargoIcon (id: CommodityId) =
        "<i class='cargo-icon cargo-icon-" + string (int id) + "' data-code='" + (TradeSystem.commodityDef id).ShortName + "' aria-hidden='true'></i>"

    let create () =
        let element id = document.getElementById id
        let body = element "market-rows"
        for good in TradeSystem.commodities do
            let i = string (int good.Id)
            let row = document.createElement "tr"
            row.innerHTML <-
                "<th scope='row'><span class='good-name'>" + cargoIcon good.Id + "<span>" + good.Name + "<small>" + string good.UnitVolume + " t / Einheit</small><small class='market-trend' id='trend-" + i + "'></small><small class='market-intel' id='intel-" + i + "'></small></span></span></th>" +
                "<td id='stock-" + i + "'></td><td id='owned-" + i + "'></td>" +
                "<td><div class='trade-cell'><button type='button' id='trade-buy-" + i + "' aria-label='Eine Einheit " + good.Name + " kaufen'></button><button type='button' class='bulk-btn' id='trade-buy5-" + i + "' aria-label='Bis zu fünf Einheiten " + good.Name + " kaufen'>×5</button></div></td>" +
                "<td><div class='trade-cell'><button type='button' id='trade-sell-" + i + "' aria-label='Eine Einheit " + good.Name + " verkaufen'></button><button type='button' class='bulk-btn' id='trade-sell5-" + i + "' aria-label='Bis zu fünf Einheiten " + good.Name + " verkaufen'>×5</button></div></td>"
            body.appendChild row |> ignore
        let ui =
            { Root = element "hangar"
              Shipyard = ShipyardUi.create ()
              FreightDesk = FreightUi.create ()
              Buttons = Array.init 4 (fun i -> unbox<HTMLButtonElement> (element ("buy-" + string i)))
              Prices = Array.init 4 (fun i -> element ("price-" + string i))
              Credits = element "shop-credits"
              Heading = element "shop-heading"
              Bulletin = element "port-bulletin"
              Notice = element "shop-notice"
              Cargo = element "cargo-status"
              CargoMeter = unbox<HTMLProgressElement> (element "cargo-meter")
              MarketButtons = Array.init TradeSystem.commodities.Length (fun i -> unbox<HTMLButtonElement> (element ("trade-buy-" + string i)))
              BuyFiveButtons = Array.init TradeSystem.commodities.Length (fun i -> unbox<HTMLButtonElement> (element ("trade-buy5-" + string i)))
              SellButtons = Array.init TradeSystem.commodities.Length (fun i -> unbox<HTMLButtonElement> (element ("trade-sell-" + string i)))
              SellFiveButtons = Array.init TradeSystem.commodities.Length (fun i -> unbox<HTMLButtonElement> (element ("trade-sell5-" + string i)))
              Stock = Array.init TradeSystem.commodities.Length (fun i -> element ("stock-" + string i))
              Owned = Array.init TradeSystem.commodities.Length (fun i -> element ("owned-" + string i))
              Trends = Array.init TradeSystem.commodities.Length (fun i -> element ("trend-" + string i))
              PortEconomy =
                let section = document.createElement "section"
                section.id <- "port-economy"
                section.setAttribute ("aria-label", "Hafenlage")
                section.setAttribute ("hidden", "")
                let scroll = (element "market-panel").querySelector ".market-scroll"
                scroll.parentNode.insertBefore (section, scroll) |> ignore
                section
              SellAll = unbox<HTMLButtonElement> (element "sell-all")
              Expand = unbox<HTMLButtonElement> (element "cargo-upgrade")
              RepairCredits = unbox<HTMLButtonElement> (element "repair-credits")
              RepairScrap = unbox<HTMLButtonElement> (element "repair-scrap")
              RepairStatus = element "repair-status"
              AddonButtons =
                let host = element "addon-cards"
                Economy.addons |> Array.map (fun addon ->
                    let card = document.createElement "article"
                    card.className <- "addon-card"
                    card.innerHTML <-
                        "<p class='eyebrow'>" + addon.Tag + "</p><h3>" + addon.Name + "</h3><p>" + addon.Effect + "</p>" +
                        "<button type='button' class='buy-button'><span>INSTALLIEREN</span><strong>" + string addon.Price + " CR</strong></button>"
                    host.appendChild card |> ignore
                    card.querySelector("button") :?> HTMLButtonElement)
              Next = unbox<HTMLButtonElement> (element "next-sector")
              Purchase = -1
              AddonPurchase = -1
              TradeAction = -1
              RepairAction = -1
              TravelAction = -1
              Depart = false
              Advance = false
              TabChanged = false }
        for i in 0..3 do
            ui.Buttons.[i].addEventListener ("click", fun _ -> ui.Purchase <- i)
        (element "depart").addEventListener ("click", fun _ -> ui.Depart <- true)
        ui.Next.addEventListener ("click", fun _ -> ui.Advance <- true)
        for i in 0 .. TradeSystem.commodities.Length - 1 do
            ui.MarketButtons.[i].addEventListener ("click", fun _ -> ui.TradeAction <- MarketAction.buy i)
            ui.BuyFiveButtons.[i].addEventListener ("click", fun _ -> ui.TradeAction <- MarketAction.buyFive i)
            ui.SellButtons.[i].addEventListener ("click", fun _ -> ui.TradeAction <- MarketAction.sell i)
            ui.SellFiveButtons.[i].addEventListener ("click", fun _ -> ui.TradeAction <- MarketAction.sellFive i)
        ui.SellAll.addEventListener ("click", fun _ -> ui.TradeAction <- MarketAction.sellAll)
        ui.Expand.addEventListener ("click", fun _ -> ui.TradeAction <- MarketAction.expand)
        ui.RepairCredits.addEventListener ("click", fun _ -> ui.RepairAction <- 1)
        ui.RepairScrap.addEventListener ("click", fun _ -> ui.RepairAction <- 2)
        for i in 0 .. ui.AddonButtons.Length - 1 do
            ui.AddonButtons.[i].addEventListener ("click", fun _ -> ui.AddonPurchase <- i)
        let tabs = [| "market"; "equipment"; "routes"; "research"; "blockade"; "ships" |]
        let selectTab selected =
            for name in tabs do
                if name = selected then (element (name + "-panel")).removeAttribute "hidden"
                else (element (name + "-panel")).setAttribute ("hidden", "")
                (element ("tab-" + name)).setAttribute ("aria-pressed", if name = selected then "true" else "false")
        for name in tabs do
            (element ("tab-" + name)).addEventListener ("click", fun _ ->
                selectTab name
                ui.TabChanged <- true)
        // Enter/Leertaste auf einem Button soll ihn bedienen, nicht den Flug starten.
        ui.Root.addEventListener ("keydown", fun e ->
            let key = unbox<KeyboardEvent> e
            if key.code = "Enter" || key.code = "Space" then e.stopPropagation ())
        ui

    let refresh (ui: ShopUi) terms (wallet: Wallet) (levels: int[]) (cargo: CargoHold) (market: StationMarket) (outpost: Outpost) (canAdvance: bool) fleet =
        ui.Credits.textContent <- string wallet.Credits + " CR"
        let used = TradeSystem.usedVolume cargo
        let contractSpace = match cargo.Freight with Some job -> sprintf " · %d t versiegelt" job.Tonnes | None -> ""
        ui.Cargo.textContent <- string used + " / " + string cargo.Capacity + " t" + (if used = cargo.Capacity then " · VOLL" else "") + contractSpace
        ui.CargoMeter.max <- float cargo.Capacity
        ui.CargoMeter.value <- float used
        ui.Next.disabled <- not canAdvance
        let sale = TradeRoutes.quoteCargoFor terms market cargo
        ui.SellAll.disabled <- not sale.Ok
        ui.SellAll.textContent <- if sale.Ok then sprintf "FRACHT VERKAUFEN · %d CR" sale.CreditsDelta else "FRACHT VERKAUFEN"
        let expansion = TradeSystem.hullUpgradePrice terms ShipCatalog.hulls.[fleet.Active].Hold cargo
        let duty = TradeTerms.dutyAt terms market.SectorId
        let dutyNote = document.getElementById "market-duty"
        if not (isNull dutyNote) then
            if duty > 0 then
                dutyNote.textContent <- sprintf "AETHER-Einfuhrzoll %d %% auf jeden Verkauf. Die Verkaufspreise stehen nach Zoll, der Einkauf ist zollfrei." duty
                dutyNote.removeAttribute "hidden"
            else dutyNote.setAttribute ("hidden", "")
        ui.Expand.disabled <- expansion = 0 || wallet.Credits < expansion || not outpost.HasUpgrades
        ui.Expand.textContent <-
            if expansion = 0 then "FRACHTRAUM MAXIMAL"
            else
                let price = sprintf "AUF %d t AUSBAUEN · %d CR" (cargo.Capacity + 8) expansion
                if not outpost.HasUpgrades then price + " · AUSBAU AN ANDEREM HAFEN"
                elif wallet.Credits < expansion then sprintf "%s · %d CR FEHLEN" price (expansion - wallet.Credits)
                else price
        for i in 0 .. TradeSystem.commodities.Length - 1 do
            let good = TradeSystem.commodities.[i]
            let entry = market.Entries.[i]
            let ask = TradeSystem.buyPrice market good.Id
            let bid = TradeSystem.pilotSellPrice terms market cargo good.Id
            ui.Stock.[i].textContent <- string entry.Stock + " / " + string entry.MaxStock
            ui.Owned.[i].textContent <- string (TradeSystem.quantityOf cargo good.Id)
            ui.Owned.[i].title <- "Durchschnittlicher Einstand: " + string (int (System.Math.Round cargo.AvgCost.[i])) + " CR / Einheit"
            ui.MarketButtons.[i].textContent <- if ask = 0 then "AUSVERKAUFT" else string ask + " CR"
            ui.SellButtons.[i].textContent <- if bid = 0 then "LAGER VOLL" else string bid + " CR"
            let canBuy = ask > 0 && wallet.Credits >= ask && TradeSystem.freeVolume cargo >= good.UnitVolume
            let owned = TradeSystem.quantityOf cargo good.Id
            let canSell = bid > 0 && owned > 0
            ui.MarketButtons.[i].disabled <- not canBuy
            ui.BuyFiveButtons.[i].disabled <- not canBuy || entry.Stock < 2 || TradeSystem.freeVolume cargo < good.UnitVolume * 2
            ui.SellButtons.[i].disabled <- not canSell
            ui.SellFiveButtons.[i].disabled <- not canSell || owned < 2 || entry.Stock >= entry.MaxStock - 1
        let turretTitle =
            match fleet.Active with
            | ShipCatalog.Daa -> "Fünfter Turm · Mitteldeck"
            | ShipCatalog.Raupe -> "Vierter Turm · Frachtdeck"
            | _ -> "Auto-Turret"
        (document.getElementById "turret-title").textContent <- turretTitle
        ui.Buttons.[0].setAttribute ("aria-label", turretTitle + " kaufen")
        for i in 0..3 do
            let available = Economy.available wallet levels i
            let price = Economy.priceFor terms levels i
            ui.Buttons.[i].disabled <- not available || wallet.Credits < price || not outpost.HasUpgrades
            ui.Prices.[i].textContent <-
                if not available then (if i = 0 then "INSTALLIERT" else "MAXIMAL AUSGEBAUT")
                else string price + " CR" + (if i > 0 then " · STUFE " + string (levels.[i-1] + 1) else "")
        for i in 0 .. ui.AddonButtons.Length - 1 do
            let btn = ui.AddonButtons.[i]
            let owned = Economy.hasAddon wallet i
            let cost = Economy.addonPriceFor terms i
            btn.disabled <- owned || wallet.Credits < cost || not outpost.HasUpgrades
            btn.closest "article" |> Option.iter (fun card -> card.setAttribute ("data-owned", if owned then "true" else "false"))
            (btn.querySelector "span").textContent <- if owned then "INSTALLIERT" else "EINBAUEN"
            (btn.querySelector "strong").textContent <-
                if owned then "AKTIV"
                elif not outpost.HasUpgrades then string cost + " CR · ANDERER HAFEN"
                else string cost + " CR"

    /// Hafenlage und Gründe je Ware; nur im Handelsflug, wo die Lieferketten laufen.
    let refreshEconomy (ui: ShopUi) trading (report: PortReport) =
        if not trading then
            ui.PortEconomy.setAttribute ("hidden", "")
            for trend in ui.Trends do trend.textContent <- ""
        else
            ui.PortEconomy.removeAttribute "hidden"
            let supply, tone =
                match report.Supply with
                | Supply.Need -> "Not", "need"
                | Supply.Short -> "knapp", "short"
                | _ -> "gut", "good"
            ui.PortEconomy.setAttribute ("data-supply", if report.Strike then "strike" else tone)
            let plants =
                if report.Plants.Length = 0 then "keine"
                else report.Plants |> Array.map (fun (name, usage) -> sprintf "%s <b>%d %%</b>" name (int (round (usage * 100.0)))) |> String.concat " · "
            let lines =
                report.Lines |> Array.map (fun (name, runs) -> if runs then name else name + " <b>steht</b>") |> String.concat " · "
            let wait = int (ceil report.SecondsToTurnover)
            let escape (text: string) = text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
            // Gerüchte, laufende Lagen und Hilfsziele; die Art steht vor dem ersten Mittelpunkt.
            let situations =
                report.Notes |> Array.map (fun note ->
                    let kind =
                        if note.StartsWith "Gerücht" then "rumour"
                        elif note.StartsWith "Hilfsziel" then "help"
                        else "running"
                    sprintf "<p class='port-situation' data-kind='%s'>%s</p>" kind (escape note))
                |> String.concat ""
            let chronicle =
                if report.Chronicle.Length = 0 then ""
                else "<p class='port-chronicle'>Hafenchronik: " + (report.Chronicle |> Array.truncate 3 |> Array.map escape |> String.concat " · ") + "</p>"
            ui.PortEconomy.innerHTML <-
                "<p class='eyebrow'>HAFENLAGE</p>" +
                "<p class='port-supply'>Versorgung <b>" + supply + "</b>" + (if report.Strike then " · Streik des Schichtbunds" else "") + "</p>" +
                situations +
                "<p>Betriebe: " + plants + "</p>" +
                "<p>Linien: " + (if lines = "" then "keine" else lines) + "</p>" +
                sprintf "<p class='port-clock'>Nächster Umschlag beim Sprung oder nach %d:%02d min Flugzeit.</p>" (wait / 60) (wait % 60) +
                chronicle
            for i in 0 .. ui.Trends.Length - 1 do
                let reason = report.Reasons.[i]
                ui.Trends.[i].textContent <- reason
                ui.Trends.[i].className <-
                    if reason.StartsWith "▲" then "market-trend up"
                    elif reason.StartsWith "▼" then "market-trend down"
                    else "market-trend"

    let show (ui: ShopUi) (outpost: Outpost) =
        ui.Purchase <- -1
        ui.AddonPurchase <- -1
        ui.TradeAction <- -1
        ui.RepairAction <- -1
        ui.TravelAction <- -1
        ui.Shipyard.Request <- None
        ui.FreightDesk.Request <- None
        ui.Depart <- false
        ui.Advance <- false
        ui.Heading.textContent <- outpost.Name
        ui.Root.setAttribute ("data-port", outpost.Id)
        ui.Notice.textContent <- ""
        ui.Bulletin.textContent <-
            match outpost.Id with
            | "station-kestrel" -> "Dock 2 frei. Vorläufige Liegeerlaubnis erteilt, Status im Zentralregister weiter offen."
            | "station-helios" -> "Schichtbüro Helios-IV: Schmelzbetrieb läuft. Filterausgabe für Schacht 9 gestoppt, Zugänge durch AETHER gesichert."
            | "station-bazaar" -> "Freihafen Drift-9. Liegegebühr bar, kein Zollscan. Werkstatt Kipper in Bucht 4."
            | "station-kepler" -> "Orbitalwerft Kepler-07. Anflugkontrolle automatisiert, abgelaufene Kennungen werden abgewiesen."
            | "station-aether" -> "Relais Theta. Messbetrieb auf Kanal RT-9, Störungen im Nahbereich möglich."
            | "station-bastion" -> "Sperrzone Herrfort. Zutritt nur mit aktiver Platin-Kennung. Nicht gelistete Schiffe werden eingezogen."
            | "station-kaltstrom" -> "Destille Raureif · Kühlkreis unter Volllast für Morgenlicht. Bezahlung nur in Zellen oder Fracht."
            | "station-wracksaum" -> "Letzte Leine · Schlepper 44 im Einsatz. Annahme von Titanschrott und Kernen an Luke B."
            | "station-schleierpass" -> "Graue Wacht · Baken 1 bis 6 aktiv. Keine Gebühren für Durchflug, Warnung vor fremden Geleitrufen."
            | "station-nordermuend" -> "Hauptkai »Kronwerk« · Souveränes AETHER-Kontor. Flaggenrecht und Konzessionsanteil nach Registerstand."
            | "station-muensterwall" -> "Kanalhafen »Speicherstiege« · Neutraler Frachtkai außerhalb der Promenade. Waffenruhe-Statut gilt hinter allen vier Toren."
            | _ -> outpost.Name + " · Angedockt."
        ui.Root.removeAttribute "hidden"
        document.exitPointerLock ()
        (ui.Root.querySelector(".station-tabs [aria-pressed='true']") :?> HTMLButtonElement).focus ()
        ui.Root.scrollTop <- 0.0

    /// Im Handelsflug rechnen Marktzeilen und Routenkarten mit den Kursen, die der Spieler kennt
    /// (MarketKnowledge.view): der eigene Hafen echt, fremde vom letzten Andocken.
    let refreshRoutes (ui: ShopUi) terms (wallet: Wallet) (cargo: CargoHold) (markets: StationMarket[]) origin trading (profit: float) blockade nextPort (economy: EconomyState) =
        let element id = document.getElementById id
        if trading then
            (element "tab-routes").removeAttribute "hidden"
            ui.Next.setAttribute ("hidden", "")
        else
            (element "tab-routes").setAttribute ("hidden", "")
            ui.Next.removeAttribute "hidden"
            if (element "tab-routes").getAttribute "aria-pressed" = "true" then
                (element "tab-market").click ()
        let used = TradeSystem.usedVolume cargo
        (element "route-summary").textContent <-
            "Handelsergebnis: " + string (int profit) + " / 1.000 CR · Handelsmarge und Frachthonorare abzüglich Geleitschutz. Fracht: " + string used + "/" + string cargo.Capacity + " t."
        let cards = element "route-cards"
        cards.innerHTML <- ""
        let forecastMarkets =
            if trading then MarketKnowledge.view economy markets origin |> Array.mapi (fun i m -> Blockade.forecastMarket blockade i m)
            else markets
        let stale target =
            match MarketKnowledge.age economy target with
            | None -> " · Richtpreis"
            | Some 1 -> " · vor 1 Umschlag"
            | Some n when n > 1 -> sprintf " · vor %d Umschlägen" n
            | Some _ -> ""
        for i in 0 .. TradeSystem.commodities.Length - 1 do
            let intel = element ("intel-" + string i)
            if not (isNull intel) then
                if trading then
                    let good = TradeSystem.commodities.[i]
                    let ask = TradeSystem.buyPrice markets.[origin] good.Id
                    let avg = TradeRoutes.galacticAverageSell forecastMarkets good.Id
                    match TradeRoutes.bestNeighborBid terms forecastMarkets cargo origin good.Id with
                    | Some(target, bid) ->
                        let margin = if ask > 0 then bid - ask else 0
                        let port = Universe.sectors.[target].Outpost.Name
                        let suffix = if margin > 0 then sprintf " (+%d CR)" margin else ""
                        intel.textContent <- sprintf "Ø %d CR · Beste Route: %s %d CR%s%s" avg port bid suffix (stale target)
                        intel.className <- if margin > 0 then "market-intel deal" else "market-intel"
                    | None ->
                        intel.textContent <- if avg > 0 then sprintf "Ø %d CR im Netz" avg else ""
                        intel.className <- "market-intel"
                else
                    intel.textContent <- ""
                    intel.className <- "market-intel"
        if trading then
            let manifest = Blockade.manifestLeg blockade origin
            let escortPort = blockade.EscortPort
            let transportPort = blockade.TransportPort
            for target in TradeRoutes.neighbors origin do
                let sector = Universe.sectors.[target]
                let market = forecastMarkets.[target]
                let quote, margin = TradeRoutes.quoteSaleFor terms market cargo
                let saleable = TradeSystem.goodsVolume cargo
                let remaining = saleable + quote.VolumeDelta
                let honorarium = match cargo.Freight with Some job when job.Destination = target -> job.Fee | _ -> 0
                let fee = TradeRoutes.convoyFee terms escortPort target
                let count = (TradeRoutes.patrol target).Length
                let card = document.createElement "article"
                card.className <- "route-card"
                let courseLabel = if Some target = nextPort then "Gesetzter Kurs · " else ""
                let manifestLabel =
                    match manifest with
                    | Some leg when leg.NextPort = Some target -> "Frachtbrief nach Helios · "
                    | _ -> ""
                let freightLabel =
                    match cargo.Freight with
                    | Some job when TradeRoutes.nextHop origin job.Destination = Some target -> "Lieferroute · "
                    | _ -> ""
                let duty = TradeTerms.dutyAt terms sector.Id
                // Der Zollsatz in Kronwerk folgt dem Flaggenrecht und bestimmt dort auch den Scan.
                let shadowRisk =
                    match cargo.Freight with
                    | Some job when Freight.isShadow job && Customs.isPort target ->
                        Some (Customs.scan economy (float duty / 100.0) terms.FixerLevel target job.Tonnes)
                    | _ -> None
                let knowledge =
                    let age = MarketKnowledge.age economy target
                    let news =
                        Situations.newsAt economy target
                        |> Array.map (fun line -> "<p class='route-news'>" + line + "</p>") |> String.concat ""
                    let customs =
                        (if duty > 0 then sprintf "<p class='route-duty'>AETHER-Zoll %d %% · Ankauf dort nach Zoll</p>" duty else "") +
                        (match shadowRisk with
                         | Some risk -> sprintf "<p class='route-shadow'>Schattenfracht an Bord · Zoll-Scan beim Andocken %d %%</p>" risk
                         | None -> "")
                    sprintf "<p class='route-knowledge' data-age='%s'>%s</p>%s%s"
                        (match age with Some n -> string n | None -> "none") (MarketKnowledge.label economy target) customs news
                let fleetBadges =
                    let tags =
                        [ if transportPort = target then yield "<span>EIGENER TRANSPORTER · +3 TREIBSTOFF</span>"
                          if escortPort = target then yield "<span>EIGENE ESKORTE STATIONIERT</span>" ]
                    if List.isEmpty tags then ""
                    else "<div class='fleet-tags'>" + String.concat "" tags + "</div>"
                let prices =
                    TradeSystem.commodities |> Array.map (fun good ->
                        let price = TradeSystem.pilotSellPrice terms market cargo good.Id
                        let trend =
                            if terms.FixerLevel < 1 then ""
                            else
                                match market.Entries.[int good.Id].Trend with
                                | Bargain -> "<small>Günstig</small>"
                                | HighDemand -> "<small>Hohe Nachfrage</small>"
                                | Normal -> "<small>Normal</small>"
                        "<span>" + cargoIcon good.Id + good.Name + " <b>" + (if price = 0 then "VOLL" else string price + " CR") + "</b>" + trend + "</span>") |> String.concat ""
                card.innerHTML <-
                    "<div class='port-portrait' data-port='" + sector.Id + "' aria-hidden='true'></div>" +
                    "<p class='eyebrow'>" + courseLabel + freightLabel + manifestLabel + (if count = 0 then "GESICHERTER KORRIDOR" else string count + " PIRATEN BEI EIGENFLUG") + "</p><h2>" + sector.Outpost.Name + "</h2>" + fleetBadges + knowledge +
                    "<p class='route-value'>Erwarteter Erlös am Ziel<strong>" + string quote.CreditsDelta + " CR</strong><small>" +
                    (if used = 0 then "Frachtraum leer." elif saleable = 0 then "Nur versiegelte Auftragsfracht." elif remaining = 0 then "Eigene Ware vollständig verkäuflich." else string remaining + " t eigene Ware bleiben an Bord.") +
                    (if honorarium > 0 then sprintf " Zusätzlich %d CR bei Ablieferung." honorarium else "") + "</small></p>" +
                    "<p class='eyebrow'>ANKAUF DORT / NÄCHSTE EINHEIT</p><div class='route-prices'>" + prices + "</div>"
                let depart escorted label =
                    let button = document.createElement "button" :?> HTMLButtonElement
                    button.textContent <- label
                    let net = System.Math.Round(margin + float honorarium - (if escorted then float fee else 0.0), 1)
                    let result = document.createElement "strong"
                    result.className <- if net < 0.0 then "route-net loss" else "route-net"
                    let signed = (if net > 0.0 then "+" else "") + (string net).Replace(".", ",")
                    let estimate = if MarketKnowledge.age economy target = Some 0 then "" else "≈ "
                    result.textContent <- "Handelsergebnis " + estimate + signed + " CR"
                    button.appendChild result |> ignore
                    button.setAttribute ("data-route", string target)
                    button.setAttribute ("data-escort", if escorted then "true" else "false")
                    button.disabled <- escorted && wallet.Credits < fee
                    button.addEventListener ("click", fun _ -> ui.TravelAction <- target * 2 + (if escorted then 1 else 0))
                    card.appendChild button |> ignore
                if count > 0 then
                    depart true (if escortPort = target then "EIGENE ESKORTE · KOSTENLOS" else "MIT GELEITSCHUTZ · " + string fee + " CR")
                depart false (if count = 0 then "SICHER REISEN · KOSTENLOS" else sprintf "EIGENFLUG · 0 CR · PIRATEN IN %d S" (int (TradeRoutes.patrolDelay terms)))
                cards.appendChild card |> ignore

    let refreshRepair (ui: ShopUi) terms (wallet: Wallet) (cargo: CargoHold) (ship: Ship) (outpost: Outpost) =
        let missing = Economy.repairNeeded ship
        let hullNow = int (System.Math.Floor ship.Hull)
        let hullMax = int (System.Math.Round ship.MaxHull)
        let cost = Economy.repairCostFor terms ship
        let scrap = TradeSystem.quantityOf cargo CommodityId.TitaniumScrap
        ui.RepairStatus.textContent <-
            if missing <= 0 then sprintf "%d / %d Hülle · INTAKT" hullMax hullMax
            else sprintf "%d / %d Hülle · −%d Schaden" hullNow hullMax missing
        ui.RepairCredits.disabled <- not outpost.HasRepair || missing <= 0 || wallet.Credits < cost
        ui.RepairCredits.textContent <-
            if missing <= 0 then "HÜLLE INTAKT"
            elif not outpost.HasRepair then "KEINE REPARATUR"
            elif wallet.Credits < cost then sprintf "REPARIEREN · %d CR (%d CR FEHLEN)" cost (cost - wallet.Credits)
            else sprintf "VOLL REPARIEREN · %d CR" cost
        ui.RepairScrap.disabled <- not outpost.HasRepair || missing <= 0 || scrap < 1
        ui.RepairScrap.textContent <-
            if missing <= 0 then "KEIN SCHADEN"
            elif scrap < 1 then "1 t TITANSCHROTT (+35) · 0 AN BORD"
            else sprintf "1 t TITANSCHROTT (+35) · %d AN BORD" scrap

    let hide (ui: ShopUi) = ui.Root.setAttribute ("hidden", "")
