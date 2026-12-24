module SpaceEngine.StationActions

open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.MissionFlow
open SpaceEngine.DockSession

let internal openShop (scene: Scene) =
    let sector = currentSector scene
    match Universe.evaluateDocking sector.Outpost scene.World.Player.Position (dockBlocked scene) with
    | ReadyToDock _ when scene.World.Player.Alive ->
        scene.SaveDirty <- true
        showDock scene true
    | BlockedByCombat _ ->
        Sound.dockJam scene.Sound
        Hud.notify scene.Hud "DOCK GESPERRT" (if scene.Trading then "Feinde bedrohen die Station. Locke sie weg oder schalte sie aus." else "Sichere zuerst diesen Sektor. Abschüsse bringen je 100 CR.") 2.5
    | _ ->
        Sound.uiError scene.Sound
        Hud.notify scene.Hud "STATION ANFLIEGEN" (sector.Outpost.Name + " · Zum Andocken näher als " + string (int sector.Outpost.DockRadius) + " m heranfliegen.") 2.5

let internal buyEquipment (scene: Scene) (item: int) =
    if (currentSector scene).Outpost.HasUpgrades && Economy.buyFor (tradeTerms scene) scene.Wallet scene.World.Player scene.Upgrades item then
        applyPlayerStats scene
        scene.SaveDirty <- true
        scene.Shop.Notice.textContent <- if item = 0 then "Auto-Turret installiert. Er erfasst selbstständig Gegner in 280 m Reichweite." else "Verbesserung eingebaut. Hülle repariert und Schild geladen."
        Sound.tradeConfirm scene.Sound
        if item = 0 then Sound.autoTurretOnline scene.Sound
    else
        Sound.uiError scene.Sound
        scene.Shop.Notice.textContent <- "Nicht genug Credits oder bereits vollständig ausgebaut."
    refreshShop scene

let internal repairHull (scene: Scene) (action: int) =
    let outpost = (currentSector scene).Outpost
    let ok, message =
        if not outpost.HasRepair then false, "Diese Station bietet keine Hüllenreparatur an."
        elif action = 1 then
            if Economy.repairWithCredits (tradeTerms scene) scene.Wallet scene.World.Player then
                true, "Hülle vollständig instand gesetzt und Schild geladen."
            else false, "Reparatur nicht möglich oder nicht genug Credits."
        elif action = 2 then
            if Economy.repairWithScrap scene.Cargo scene.World.Player then
                true, "1 t Titanschrott verbaut: +35 Hülle wiederhergestellt und Schild geladen."
            else false, "Kein Schaden oder kein Titanschrott im Frachtraum."
        else false, ""
    if ok then
        scene.SaveDirty <- true
        Sound.refit scene.Sound
    else Sound.uiError scene.Sound
    if message <> "" then scene.Shop.Notice.textContent <- message
    refreshShop scene

let internal trade (scene: Scene) (action: int) =
    let market = scene.Markets.[sectorIndex scene]
    let terms = tradeTerms scene
    let before = TradeSystem.copyCargo scene.Cargo
    let good = action % 100
    let result =
        if action = MarketAction.sellAll then TradeSystem.sellAllFor terms market scene.Cargo
        elif action = MarketAction.expand then
            if (currentSector scene).Outpost.HasUpgrades then TradeSystem.upgradeHullCargo terms ShipCatalog.hulls.[scene.Fleet.Active].Hold scene.Cargo scene.Wallet.Credits
            else { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Diese Station bietet keinen Ausbau an." }
        elif action < 0 || action >= 400 || good >= TradeSystem.commodities.Length then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Unbekannte Handelsaktion." }
        else
            let id = enum<CommodityId> good
            match action / 100 with
            | 0 -> TradeSystem.buyGood market scene.Cargo scene.Wallet.Credits id 1
            | 1 -> TradeSystem.sellGoodFor terms market scene.Cargo id 1
            | 2 -> TradeSystem.buyGood market scene.Cargo scene.Wallet.Credits id 5
            | _ -> TradeSystem.sellGoodFor terms market scene.Cargo id 5
    let mutable thanks = ""
    if result.Ok then
        scene.SaveDirty <- true
        if scene.Trading then
            // Netto-Lieferungen zählen für Hilfsziele; holt ein Verkauf den Hafen aus Knapp oder Not, gibt es die Dankprämie.
            let events =
                [ for g in 0 .. TradeSystem.commodities.Length - 1 do
                      let sold = before.Quantities.[g] - scene.Cargo.Quantities.[g]
                      if sold <> 0 then
                          yield! Situations.delivered scene.Economy (heliosBlockaded scene) scene.Markets (sectorIndex scene) (enum<CommodityId> g) sold ]
            announceEconomy scene events
            for event in events do
                match event with
                | Thanked (_, credits, reason) -> thanks <- thanks + sprintf " Dankprämie +%d CR: %s." credits reason
                | _ -> ()
        if result.CreditsDelta > 0 then
            Economy.earn scene.Wallet result.CreditsDelta true
            let profit = TradeSystem.saleProfit result.CreditsDelta before scene.Cargo
            let researchPct = Research.marginBonusPercent scene.Research
            let researchBonus = if profit > 0.0 && researchPct > 0 then int (profit * float researchPct / 100.0) else 0
            if researchBonus > 0 then Economy.earn scene.Wallet researchBonus true
            scene.TradeProfit <- scene.TradeProfit + profit + float researchBonus
            if profit > 0.0 then Sound.tradeProfit scene.Sound
        else scene.Wallet.Credits <- scene.Wallet.Credits + result.CreditsDelta
        Sound.tradeConfirm scene.Sound
    else Sound.uiError scene.Sound
    scene.Shop.Notice.textContent <- result.Message + thanks
    refreshShop scene

let internal handleResearch (scene: Scene) request =
    if scene.Trading && scene.State = Refitting then
        let sectorId = (currentSector scene).Id
        let outcome =
            match request with
            | InstallLab -> Research.installLab scene.Research sectorId scene.Wallet scene.Cargo
            | UnlockTech id -> Research.unlock scene.Research sectorId scene.Pilot.Relics scene.Wallet scene.Cargo scene.Fleet id
        match outcome with
        | Ok msg ->
            let ship = scene.World.Player
            let hullLoss, shieldLoss = ship.MaxHull - ship.Hull, ship.MaxShield - ship.Shield
            applyPlayerStats scene
            syncMissileRack scene
            match request with
            | UnlockTech id when id = Research.ResonanceCoils ->
                ship.Shield <- ship.MaxShield - max 0.0 shieldLoss
            | UnlockTech id when id = Research.CompositeArmour ->
                ship.Hull <- ship.MaxHull - hullLoss
            | UnlockTech id when id = Research.SwarmMissiles ->
                Missiles.reload scene.Missiles
            | _ -> ()
            scene.SaveDirty <- true
            scene.Shop.Notice.textContent <- msg
            Sound.refit scene.Sound
        | Error msg ->
            scene.Shop.Notice.textContent <- msg
            Sound.uiError scene.Sound
        refreshShop scene

let internal buyAddon (scene: Scene) (id: int) =
    if (currentSector scene).Outpost.HasUpgrades && Economy.buyAddonFor (tradeTerms scene) scene.Wallet id then
        syncMissileRack scene
        if id = Economy.AddonMissileLoader then Missiles.reload scene.Missiles
        scene.SaveDirty <- true
        scene.Shop.Notice.textContent <- Economy.addons.[id].Name + " installiert: " + Economy.addons.[id].Effect
        Sound.tradeConfirm scene.Sound
    else
        Sound.uiError scene.Sound
        scene.Shop.Notice.textContent <- "Addon bereits installiert, nicht genug Credits oder kein Ausrüstungshafen."
    refreshShop scene

let internal snapPlayerCamera (scene: Scene) position rotation =
    Camera.framePlayer scene.Camera scene.World.Player
    Camera.snap scene.Camera position rotation

let internal refitShip (scene: Scene) order =
    let available = match order with Hull _ -> true | Kit _ -> scene.Trading
    if available && scene.State = Refitting then
        match ShipCatalog.equip scene.Fleet scene.Cargo scene.Wallet.Credits (yardServes scene order) order with
        | Error message ->
            scene.Shop.Notice.textContent <- message
            Sound.uiError scene.Sound
        | Ok cost ->
            scene.Wallet.Credits <- scene.Wallet.Credits - cost
            applyPlayerStats scene
            match order with
            | Hull _ ->
                resetTurrets scene
                snapPlayerCamera scene scene.World.Player.Position scene.World.Player.Rotation
            | Kit _ -> ()
            syncMissileRack scene
            if scene.Fleet.Kit = ShipCatalog.MissilePod then Missiles.reload scene.Missiles
            let hull = ShipCatalog.hulls.[scene.Fleet.Active]
            let kit = ShipCatalog.kits.[scene.Fleet.Kit]
            scene.Shop.Notice.textContent <- sprintf "%s flugbereit · %s · %d t Frachtraum." hull.Name kit.Name scene.Cargo.Capacity
            scene.SaveDirty <- true
            Sound.refit scene.Sound
        refreshShop scene

let internal handleFreight (scene: Scene) action =
    if scene.Trading && scene.State = Refitting then
        // Linienfracht nur, solange die Börse sie anbietet und das Lager die Menge stellen kann.
        let current =
            match action with
            | AcceptLine (line, good, destination, tonnes) ->
                Freight.lineOffers scene.Economy scene.Markets scene.Sector
                |> Array.exists (fun o -> o.Line = line && o.Good = good && o.Destination = destination && o.Stock >= Freight.units good tonnes)
            | AcceptShadow (name, tonnes) ->
                Freight.shadowOffers scene.Markets scene.Sector |> Array.exists (fun o -> o.Run.Name = name && Freight.shadowFits o tonnes)
            | _ -> true
        let before = scene.Cargo.Freight
        let shadow = before |> Option.bind Freight.shadowRun
        match (if current then Freight.apply scene.Cargo scene.Sector action else None) with
        | None -> Sound.uiError scene.Sound
        | Some payment ->
            scene.SaveDirty <- true
            let job = match action with AcceptLine _ | AcceptShadow _ -> scene.Cargo.Freight | _ -> before
            let events =
                match job with
                | Some job -> Freight.settle scene.Economy (heliosBlockaded scene) scene.Markets job action
                | None -> []
            announceEconomy scene events
            let thanks =
                events |> List.choose (function Thanked (_, credits, reason) -> Some (sprintf " Dankprämie +%d CR: %s." credits reason) | _ -> None)
                |> String.concat ""
            let line = job |> Option.bind (fun j -> j.Load)
            scene.Shop.Notice.textContent <-
                match action, line with
                | AcceptLine (name, good, destination, tonnes), _ ->
                    sprintf "Linienfracht verladen: %d %s für die %s nach %s. Die Lieferroute ist unter Routen & Kurse markiert."
                        (Freight.units good tonnes) TradeSystem.commodities.[int good].Name name (Freight.portName destination)
                | AcceptShadow (_, tonnes), Some load ->
                    let destination = scene.Cargo.Freight.Value.Destination
                    let chance = Customs.scan scene.Economy (NordermuendRules.customsShare scene.Time) (PilotSkills.level scene.Pilot 1) destination tonnes
                    sprintf "Schattenfracht verladen: %d %s ohne Zollsiegel nach %s. Beim Andocken dort scannt der Zoll mit %d %%."
                        (Freight.units load.Good tonnes) TradeSystem.commodities.[int load.Good].Name (Freight.portName destination) chance
                | AcceptShadow _, None -> ""
                | AcceptLoad _, _ -> "Fracht verladen. Die Lieferroute ist unter Routen & Kurse markiert."
                | ReturnLoad, Some _ when shadow.IsSome -> shadow.Value.Fixer + " nimmt die Schattenfracht zurück ins Lager."
                | ReturnLoad, Some _ -> "Die Station hat die Linienfracht zurück ins Lager genommen."
                | ReturnLoad, None -> "Die Station hat die versiegelte Ladung zurückgenommen."
                | DeliverLoad, _ ->
                    Economy.earn scene.Wallet payment false
                    scene.TradeProfit <- scene.TradeProfit + float payment
                    match line with
                    | Some load when shadow.IsSome ->
                        sprintf "Schattenfracht übergeben. %d CR Honorar von %s, %d %s gehen ins Lager.%s" payment shadow.Value.Fixer
                            (Freight.units load.Good before.Value.Tonnes) TradeSystem.commodities.[int load.Good].Name thanks
                    | Some load ->
                        sprintf "Linienfracht übergeben. %d CR Honorar gutgeschrieben, %d %s gehen ins Lager.%s" payment
                            (Freight.units load.Good before.Value.Tonnes) TradeSystem.commodities.[int load.Good].Name thanks
                    | None -> sprintf "Lieferung quittiert. %d CR Honorar gutgeschrieben." payment
            Sound.tradeConfirm scene.Sound
            refreshShop scene

let internal departShop (scene: Scene) =
    DockContact.leave scene.Contact
    Sound.clearRadio scene.Sound
    Sound.undock scene.Sound
    CrewFlight.launch scene
    scene.SaveDirty <- true
    scene.Input.UiMode <- false
    Shop.hide scene.Shop
    scene.Input.StickX <- 0.0
    scene.Input.StickY <- 0.0
    scene.Hud.Target <- -1
    scene.Hud.ManualLock <- false
    match scene.Squadron.Wing with
    | Some wing when scene.Trading && scene.Crew.Wing >= 0 ->
        Hud.notify scene.Hud (wing.Callsign + "  ·  BEFEHLE 7–0") wing.Reply 4.5
    | _ -> Hud.notify scene.Hud "ABGEDOCKT" "Schub mit ↑ erhöhen · Weiter bergen oder zum Stationsmarkt zurückkehren." 3.0
    setState scene States.playing
