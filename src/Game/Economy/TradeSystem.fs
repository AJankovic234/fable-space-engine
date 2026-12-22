namespace SpaceEngine

// =====================================================================================
//  TradeSystem.fs  -  Warenwirtschaft, Frachtraum und dynamische Stationsmaerkte
//
//  Statt nur pauschale Credits zu vergeben, landen Bergungsgüter im Frachtraum des
//  Schiffs. Jede Station besitzt eigene Lagerbestaende und Preis-Multiplikatoren,
//  sodass Handelsrouten zwischen Bergbau-, Raffinerie-, Forschungs- und Flottensektoren
//  entstehen.
// =====================================================================================

type CommodityId =
    | TitaniumScrap = 0
    | CryoOre = 1
    | PlasmaCores = 2
    | NavData = 3
    | FuelCells = 4
    | MedSupplies = 5
    | Rations = 6
    | ConsumerGoods = 7
    | Steel = 8
    | SpareParts = 9
    | Oxygen = 10
    | Electronics = 11
    | Munitions = 12

type CommodityDef =
    { Id: CommodityId
      Name: string
      ShortName: string
      BasePrice: int
      UnitVolume: int }

type PriceTrend =
    | Bargain
    | Normal
    | HighDemand

type MarketEntry =
    { Commodity: CommodityId
      Price: int
      Stock: int
      MaxStock: int
      Trend: PriceTrend }

type StationMarket =
    { SectorId: string
      StationKind: StationKind
      Entries: MarketEntry[] }

/// Ware einer stehenden Linie in einem Linienauftrag (WIRTSCHAFT_2601AE.md, Linienfracht).
type LineLoad = { Line: string; Good: CommodityId }

/// Load fehlt bei gewöhnlicher, versiegelter Auftragsfracht und in älteren Spielständen.
type FreightContract = { Origin: int; Destination: int; Tonnes: int; Fee: int; Load: LineLoad option }

type CargoHold =
    { mutable Capacity: int
      Quantities: int[]
      AvgCost: float[]
      mutable Freight: FreightContract option }

type TradeOutcome =
    { Ok: bool
      CreditsDelta: int
      VolumeDelta: int
      Message: string }

/// Die Dockkonditionen gelten für Vorschau und Abrechnung gleichermaßen. Duties ist der AETHER-Einfuhrzoll
/// in Prozent je Sektorindex (Customs.duties in Freight.fs); fehlt das Feld oder ist es leer, fällt kein Zoll an.
type TradeTerms = { SignalLevel: int; FixerLevel: int; Duties: int[] }

[<RequireQualifiedAccess>]
module TradeTerms =
    let standard = { SignalLevel = 0; FixerLevel = 0; Duties = [||] }

    let servicePrice terms credits =
        if terms.FixerLevel >= 1 then credits * 3 / 4 else credits

    /// Zollsatz in Prozent am Hafen dieses Sektors. Ältere Aufrufer ohne Duties zahlen keinen Zoll.
    let dutyAt terms (sectorId: string) =
        let duties = terms.Duties
        if isNull (box duties) then 0
        else
            match Universe.sectors |> Array.tryFindIndex (fun s -> s.Id = sectorId) with
            | Some i when i < duties.Length -> duties.[i]
            | _ -> 0

    /// Zoll auf einen Ankaufspreis der Station, abgerundet auf ganze Credits.
    let dutyOn terms sectorId price = price * dutyAt terms sectorId / 100

[<RequireQualifiedAccess>]
module TradeSystem =

    let commodities: CommodityDef[] =
        [| { Id = CommodityId.TitaniumScrap; Name = "Titanschrott"; ShortName = "TIT"; BasePrice = 18; UnitVolume = 1 }
           { Id = CommodityId.CryoOre; Name = "Kryo-Erz"; ShortName = "KRY"; BasePrice = 28; UnitVolume = 1 }
           { Id = CommodityId.PlasmaCores; Name = "Plasmakerne"; ShortName = "PLS"; BasePrice = 64; UnitVolume = 2 }
           { Id = CommodityId.NavData; Name = "Nav-Daten"; ShortName = "NAV"; BasePrice = 52; UnitVolume = 1 }
           { Id = CommodityId.FuelCells; Name = "Treibstoffzellen"; ShortName = "TRB"; BasePrice = 34; UnitVolume = 1 }
           { Id = CommodityId.MedSupplies; Name = "Med-Module"; ShortName = "MED"; BasePrice = 46; UnitVolume = 1 }
           { Id = CommodityId.Rations; Name = "Rationen"; ShortName = "RAT"; BasePrice = 20; UnitVolume = 1 }
           { Id = CommodityId.ConsumerGoods; Name = "Konsumgüter"; ShortName = "KON"; BasePrice = 36; UnitVolume = 1 }
           { Id = CommodityId.Steel; Name = "Hüttenstahl"; ShortName = "STA"; BasePrice = 44; UnitVolume = 2 }
           { Id = CommodityId.SpareParts; Name = "Ersatzteile"; ShortName = "ERS"; BasePrice = 58; UnitVolume = 1 }
           { Id = CommodityId.Oxygen; Name = "Sauerstoff"; ShortName = "OXY"; BasePrice = 24; UnitVolume = 1 }
           { Id = CommodityId.Electronics; Name = "Elektronik"; ShortName = "ELE"; BasePrice = 80; UnitVolume = 1 }
           { Id = CommodityId.Munitions; Name = "Munition"; ShortName = "MUN"; BasePrice = 56; UnitVolume = 1 } |]

    /// So viele Waren kannten Spielstände vor den Lieferketten (WIRTSCHAFT_2601AE.md).
    let legacyCommodityCount = 6

    let inline private idx (id: CommodityId) = int id

    let commodityDef (id: CommodityId) = commodities.[idx id]

    let createCargo (capacity: int) : CargoHold =
        { Capacity = max 4 capacity
          Quantities = Array.zeroCreate commodities.Length
          AvgCost = Array.zeroCreate commodities.Length
          Freight = None }

    let resetCargo (cargo: CargoHold) (capacity: int) =
        cargo.Capacity <- max 4 capacity
        cargo.Freight <- None
        for i in 0 .. cargo.Quantities.Length - 1 do
            cargo.Quantities.[i] <- 0
            cargo.AvgCost.[i] <- 0.0

    let copyCargo (cargo: CargoHold) =
        { cargo with Quantities = Array.copy cargo.Quantities; AvgCost = Array.copy cargo.AvgCost }

    let saleProfit revenue (before: CargoHold) (after: CargoHold) =
        let mutable cost = 0.0
        for i in 0 .. before.Quantities.Length - 1 do
            let sold = before.Quantities.[i] - after.Quantities.[i]
            cost <- cost + float sold * before.AvgCost.[i]
        float revenue - cost

    let goodsVolume (cargo: CargoHold) =
        let mutable total = 0
        for i in 0 .. commodities.Length - 1 do
            total <- total + cargo.Quantities.[i] * commodities.[i].UnitVolume
        total

    let usedVolume cargo =
        goodsVolume cargo + (match cargo.Freight with Some job -> job.Tonnes | None -> 0)

    let freeVolume (cargo: CargoHold) = max 0 (cargo.Capacity - usedVolume cargo)

    let quantityOf (cargo: CargoHold) (id: CommodityId) = cargo.Quantities.[idx id]

    /// Nimmt geborgene Fracht aus dem Raum auf, soweit Platz im Frachtraum ist.
    /// Liefert die tatsaechlich eingelagerte Stueckzahl.
    let loadSalvage (cargo: CargoHold) (id: CommodityId) (amount: int) =
        if amount <= 0 then
            0
        else
            let def = commodityDef id
            let maxFit = freeVolume cargo / max 1 def.UnitVolume
            let taken = min amount maxFit
            if taken > 0 then
                let i = idx id
                let prevQty = cargo.Quantities.[i]
                let newQty = prevQty + taken
                // Gefundene Fracht hat Einstandskosten 0, senkt also die Durchschnitts-Kostenbasis.
                cargo.AvgCost.[i] <- (cargo.AvgCost.[i] * float prevQty) / float newQty
                cargo.Quantities.[i] <- newQty
            taken

    /// Spezifische Angebots-/Nachfragefaktoren pro Stationstyp (< 1.0 = guenstig, > 1.0 = begehrt).
    let private stationFactor (kind: StationKind) (id: CommodityId) =
        match kind, id with
        | MiningDepot, CommodityId.CryoOre -> 0.65
        | MiningDepot, CommodityId.TitaniumScrap -> 0.75
        | MiningDepot, CommodityId.FuelCells -> 1.30
        | MiningDepot, CommodityId.MedSupplies -> 1.25
        | Refinery, CommodityId.CryoOre -> 1.45
        | Refinery, CommodityId.TitaniumScrap -> 1.35
        | Refinery, CommodityId.FuelCells -> 0.72
        | Refinery, CommodityId.PlasmaCores -> 0.82
        | OrbitalYard, CommodityId.TitaniumScrap -> 1.25
        | OrbitalYard, CommodityId.PlasmaCores -> 1.32
        | OrbitalYard, CommodityId.FuelCells -> 0.85
        | ResearchRelay, CommodityId.NavData -> 0.70
        | ResearchRelay, CommodityId.PlasmaCores -> 1.40
        | ResearchRelay, CommodityId.CryoOre -> 1.22
        | FrontierBazaar, CommodityId.MedSupplies -> 0.74
        | FrontierBazaar, CommodityId.NavData -> 1.38
        | FrontierBazaar, CommodityId.PlasmaCores -> 1.18
        | FleetDock, CommodityId.FuelCells -> 1.45
        | FleetDock, CommodityId.MedSupplies -> 1.50
        | FleetDock, CommodityId.PlasmaCores -> 1.48
        | FleetDock, CommodityId.NavData -> 1.35
        // Neue Waren aus WIRTSCHAFT_2601AE.md, Abschnitt 2. Die Werte je Art gelten für den
        // ersten Hafen dieser Art; Raureif, Letzte Leine und Graue Wacht weichen in marketFactor ab.
        | MiningDepot, CommodityId.Rations -> 1.25
        | MiningDepot, CommodityId.ConsumerGoods -> 1.30
        | MiningDepot, CommodityId.SpareParts -> 1.35
        | MiningDepot, CommodityId.Oxygen -> 1.35
        | MiningDepot, CommodityId.Electronics -> 1.10
        | Refinery, CommodityId.Rations -> 1.30
        | Refinery, CommodityId.ConsumerGoods -> 1.30
        | Refinery, CommodityId.Steel -> 0.70
        | Refinery, CommodityId.SpareParts -> 1.05
        | Refinery, CommodityId.Oxygen -> 1.30
        | Refinery, CommodityId.Electronics -> 1.05
        | FrontierBazaar, CommodityId.Rations -> 0.80
        | FrontierBazaar, CommodityId.ConsumerGoods -> 0.70
        | FrontierBazaar, CommodityId.Steel -> 1.05
        | FrontierBazaar, CommodityId.SpareParts -> 1.10
        | FrontierBazaar, CommodityId.Oxygen -> 0.80
        | FrontierBazaar, CommodityId.Electronics -> 1.15
        | FrontierBazaar, CommodityId.Munitions -> 1.30
        | OrbitalYard, CommodityId.Rations -> 1.25
        | OrbitalYard, CommodityId.ConsumerGoods -> 1.25
        | OrbitalYard, CommodityId.Steel -> 1.40
        | OrbitalYard, CommodityId.SpareParts -> 0.72
        | OrbitalYard, CommodityId.Oxygen -> 1.15
        | OrbitalYard, CommodityId.Electronics -> 1.35
        | OrbitalYard, CommodityId.Munitions -> 0.72
        | ResearchRelay, CommodityId.Rations -> 1.10
        | ResearchRelay, CommodityId.ConsumerGoods -> 1.05
        | ResearchRelay, CommodityId.SpareParts -> 1.10
        | ResearchRelay, CommodityId.Oxygen -> 1.10
        | ResearchRelay, CommodityId.Electronics -> 0.70
        | ResearchRelay, CommodityId.Munitions -> 1.05
        | FleetDock, CommodityId.Rations -> 1.40
        | FleetDock, CommodityId.ConsumerGoods -> 1.10
        | FleetDock, CommodityId.Steel -> 1.15
        | FleetDock, CommodityId.SpareParts -> 1.45
        | FleetDock, CommodityId.Oxygen -> 1.10
        | FleetDock, CommodityId.Electronics -> 1.45
        | FleetDock, CommodityId.Munitions -> 1.50
        | _ -> 1.0

    let private marketFactor sectorId kind id =
        match sectorId, id with
        | "kaltstrom", CommodityId.CryoOre -> 0.54
        | "kaltstrom", CommodityId.FuelCells -> 1.64
        | "wracksaum", CommodityId.TitaniumScrap -> 0.65
        | "wracksaum", CommodityId.PlasmaCores -> 0.73
        | "wracksaum", CommodityId.MedSupplies -> 1.49
        | "schleierpass", CommodityId.NavData -> 0.52
        | "schleierpass", CommodityId.MedSupplies -> 1.72
        | "kaltstrom", CommodityId.Rations -> 0.62
        | "kaltstrom", CommodityId.ConsumerGoods -> 1.15
        | "kaltstrom", CommodityId.SpareParts -> 1.15
        | "kaltstrom", CommodityId.Oxygen -> 0.65
        | "kaltstrom", CommodityId.Electronics -> 1.05
        | "wracksaum", CommodityId.Rations -> 1.30
        | "wracksaum", CommodityId.Steel -> 1.15
        | "wracksaum", CommodityId.SpareParts -> 1.15
        | "wracksaum", CommodityId.Electronics -> 1.15
        | "wracksaum", CommodityId.Munitions -> 1.15
        | "schleierpass", CommodityId.Rations -> 1.35
        | "schleierpass", CommodityId.ConsumerGoods -> 1.40
        | "schleierpass", CommodityId.SpareParts -> 1.05
        | "schleierpass", CommodityId.Oxygen -> 1.40
        | "schleierpass", CommodityId.Electronics -> 1.10
        | "schleierpass", CommodityId.Munitions -> 1.15
        | "nordermuend", CommodityId.CryoOre -> 0.66
        | "nordermuend", CommodityId.TitaniumScrap -> 0.72
        | "nordermuend", CommodityId.Steel -> 0.80
        | "nordermuend", CommodityId.Electronics -> 1.52
        | "nordermuend", CommodityId.NavData -> 1.44
        | "nordermuend", CommodityId.PlasmaCores -> 1.50
        | "nordermuend", CommodityId.ConsumerGoods -> 1.38
        | "nordermuend", CommodityId.MedSupplies -> 1.48
        | "nordermuend", CommodityId.Rations -> 1.35
        | "nordermuend", CommodityId.Oxygen -> 1.25
        | "nordermuend", CommodityId.FuelCells -> 1.32
        | "nordermuend", CommodityId.SpareParts -> 1.36
        | "nordermuend", CommodityId.Munitions -> 1.40
        | "muensterwall", CommodityId.Rations -> 0.68
        | "muensterwall", CommodityId.Oxygen -> 0.66
        | "muensterwall", CommodityId.MedSupplies -> 0.72
        | "muensterwall", CommodityId.NavData -> 0.74
        | "muensterwall", CommodityId.CryoOre -> 0.80
        | "muensterwall", CommodityId.TitaniumScrap -> 0.84
        | "muensterwall", CommodityId.Electronics -> 1.44
        | "muensterwall", CommodityId.SpareParts -> 1.38
        | "muensterwall", CommodityId.ConsumerGoods -> 1.34
        | "muensterwall", CommodityId.PlasmaCores -> 1.30
        | "muensterwall", CommodityId.Steel -> 1.18
        | "muensterwall", CommodityId.FuelCells -> 1.16
        | "muensterwall", CommodityId.Munitions -> 0.55
        | _ -> stationFactor kind id

    let private initialStock factor id =
        let maxStock =
            match id with
            | CommodityId.PlasmaCores | CommodityId.Electronics -> 14
            | CommodityId.NavData | CommodityId.SpareParts | CommodityId.Munitions -> 18
            | CommodityId.Steel -> 20
            | CommodityId.ConsumerGoods -> 24
            | _ -> 30
        let stock =
            if factor < 0.85 then int (float maxStock * 0.85)
            elif factor > 1.20 then int (float maxStock * 0.25)
            else int (float maxStock * 0.55)
        stock, maxStock

    let private computePrice (basePrice: int) baseFactor stock maxStock =
        let fill = if maxStock > 0 then float stock / float maxStock else 0.5
        // Knappheit treibt den Preis leicht hoch, Ueberbestand drueckt ihn leicht. Unter 20 % Fuellung
        // steigt er zusaetzlich (leer +0,60), ueber 90 % faellt er zusaetzlich (voll −0,25).
        // Alle Ruhebestaende liegen dazwischen, ihre Kurse bleiben unveraendert (WIRTSCHAFT_2601AE.md).
        let linear = 1.15 - 0.30 * fill
        let stockAdjust =
            if fill < 0.2 then linear + 0.60 * (0.2 - fill) / 0.2
            elif fill > 0.9 then linear - 0.25 * (fill - 0.9) / 0.1
            else linear
        let price = max 5 (int (System.Math.Round(float basePrice * baseFactor * stockAdjust)))
        let ratio = float price / float (max 1 basePrice)
        let trend =
            if ratio <= 0.86 then Bargain
            elif ratio >= 1.18 then HighDemand
            else Normal
        price, trend

    let createMarket (sector: SectorDef) : StationMarket =
        let entries =
            commodities
            |> Array.map (fun def ->
                let factor = marketFactor sector.Id sector.Outpost.Kind def.Id
                let stock, maxStock = initialStock factor def.Id
                let price, trend = computePrice def.BasePrice factor stock maxStock
                { Commodity = def.Id
                  Price = price
                  Stock = stock
                  MaxStock = maxStock
                  Trend = trend })
        { SectorId = sector.Id
          StationKind = sector.Outpost.Kind
          Entries = entries }

    let createUniverseMarkets () =
        Universe.sectors |> Array.map createMarket

    let private refreshEntry (market: StationMarket) (i: int) (newStock: int) =
        let def = commodities.[i]
        let prev = market.Entries.[i]
        let clamped = max 0 (min prev.MaxStock newStock)
        let price, trend = computePrice def.BasePrice (marketFactor market.SectorId market.StationKind def.Id) clamped prev.MaxStock
        market.Entries.[i] <-
            { prev with
                Stock = clamped
                Price = price
                Trend = trend }

    /// Ruhebestand einer Ware: der Startbestand, zu dem die Wirtschaft zurückkehrt.
    let restStock (market: StationMarket) (i: int) =
        fst (initialStock (marketFactor market.SectorId market.StationKind commodities.[i].Id) commodities.[i].Id)

    /// Setzt einen ganzen Bestand und leitet Kurs und Trend neu ab.
    let setStock (market: StationMarket) (i: int) (stock: int) = refreshEntry market i stock

    /// Für validierte Spielstände: Referenzkurse aus den gespeicherten Beständen ableiten.
    /// Ältere Stände kennen weniger Waren; die übrigen bleiben auf dem Startbestand.
    let restoreStocks (market: StationMarket) (stocks: int[]) =
        for i in 0 .. min market.Entries.Length stocks.Length - 1 do refreshEntry market i stocks.[i]

    /// Fracht eines Konvois verändert dieselben Bestände und Kurse wie ein Marktgeschäft.
    let adjustStock (market: StationMarket) (id: CommodityId) delta =
        let i = idx id
        refreshEntry market i (market.Entries.[i].Stock + delta)

    // Eine Bestandskante hat in beiden Richtungen dieselbe Preisbasis:
    // Kauf S -> S-1 verwendet S, Rueckverkauf S-1 -> S ebenfalls S.
    // Auf-/Abschlag und ganzzahlige Rundung sichern eine echte Handelsspanne.
    let private buyQuote (market: StationMarket) i stock =
        let def = commodities.[i]
        let reference, _ = computePrice def.BasePrice (marketFactor market.SectorId market.StationKind def.Id) stock market.Entries.[i].MaxStock
        int (System.Math.Ceiling(float reference * 1.08))

    let private sellQuote (market: StationMarket) i stock =
        let def = commodities.[i]
        let reference, _ = computePrice def.BasePrice (marketFactor market.SectorId market.StationKind def.Id) (stock + 1) market.Entries.[i].MaxStock
        max 1 (int (System.Math.Floor(float reference * 0.92)))

    /// Exakter Preis fuer das naechste einzelne Stueck; 0 bedeutet ausverkauft.
    let buyPrice (market: StationMarket) (id: CommodityId) =
        let i = idx id
        let entry = market.Entries.[i]
        if entry.Stock <= 0 then 0 else buyQuote market i entry.Stock

    /// Exakter Erloes fuer das naechste einzelne Stueck; 0 bedeutet Stationslager voll.
    let sellPrice (market: StationMarket) (id: CommodityId) =
        let i = idx id
        let entry = market.Entries.[i]
        if entry.Stock >= entry.MaxStock then 0 else sellQuote market i entry.Stock

    // Der Zoll geht vom Ankaufspreis der Station ab; die Margenboni rechnen auf den Erlös nach Zoll.
    let private payout terms (market: StationMarket) (cargo: CargoHold) (id: CommodityId) bid =
        let net = bid - TradeTerms.dutyOn terms market.SectorId bid
        let dataBonus = if id = CommodityId.NavData && terms.SignalLevel >= 2 then 35 else 0
        let councilBonus = if terms.FixerLevel >= 3 then 15 else 0
        let margin = max 0.0 (float net - cargo.AvgCost.[idx id])
        net + int (margin * float (dataBonus + councilBonus) / 100.0)

    /// Ohne Ware an Bord ist der spätere Einstand unbekannt. Dann gilt der Basiskurs, nach Zoll.
    let pilotSellPrice terms (market: StationMarket) cargo id =
        let bid = sellPrice market id
        if bid = 0 then 0
        elif quantityOf cargo id = 0 then bid - TradeTerms.dutyOn terms market.SectorId bid
        else payout terms market cargo id bid

    /// Kauft bis zu `amount` Einheiten vom Stationsmarkt in den Frachtraum.
    let buyGood (market: StationMarket) (cargo: CargoHold) (credits: int) (id: CommodityId) (amount: int) =
        let i = idx id
        let entry = market.Entries.[i]
        let def = commodities.[i]
        if amount <= 0 then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Ungültige Menge." }
        elif entry.Stock <= 0 then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = def.Name + " ist hier ausverkauft." }
        elif freeVolume cargo < def.UnitVolume then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Frachtraum voll." }
        elif credits < buyPrice market id then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Nicht genug Credits." }
        else
            let maxBySpace = freeVolume cargo / max 1 def.UnitVolume
            let limit = min amount (min entry.Stock maxBySpace)
            let mutable qty = 0
            let mutable totalCost = 0
            let mutable affordable = true
            while qty < limit && affordable do
                let unitPrice = buyQuote market i (entry.Stock - qty)
                if unitPrice <= credits - totalCost then
                    totalCost <- totalCost + unitPrice
                    qty <- qty + 1
                else
                    affordable <- false
            if qty <= 0 then
                { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Kauf nicht möglich." }
            else
                let prevQty = cargo.Quantities.[i]
                let newQty = prevQty + qty
                cargo.AvgCost.[i] <- (cargo.AvgCost.[i] * float prevQty + float totalCost) / float newQty
                cargo.Quantities.[i] <- newQty
                refreshEntry market i (entry.Stock - qty)
                { Ok = true
                  CreditsDelta = -totalCost
                  VolumeDelta = qty * def.UnitVolume
                  Message = sprintf "%dx %s für %d CR gekauft." qty def.Name totalCost }

    let private dutyNote duty = if duty > 0 then sprintf " AETHER behält %d CR Zoll ein." duty else ""

    // Verkauf mit dem einbehaltenen Zoll; sellGoodFor und sellAllFor nennen ihn in der Meldung.
    let private sellUnits terms (market: StationMarket) (cargo: CargoHold) (id: CommodityId) (amount: int) =
        let i = idx id
        let entry = market.Entries.[i]
        let def = commodities.[i]
        let owned = cargo.Quantities.[i]
        if amount <= 0 || owned <= 0 then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Keine Fracht zum Verkaufen." }, 0
        elif entry.Stock >= entry.MaxStock then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Stationslager für " + def.Name + " voll. Fracht bleibt an Bord." }, 0
        else
            let requested = min amount owned
            let qty = min requested (entry.MaxStock - entry.Stock)
            let mutable revenue = 0
            let mutable duty = 0
            for unit in 0 .. qty - 1 do
                let bid = sellQuote market i (entry.Stock + unit)
                revenue <- revenue + payout terms market cargo id bid
                duty <- duty + TradeTerms.dutyOn terms market.SectorId bid
            cargo.Quantities.[i] <- owned - qty
            if cargo.Quantities.[i] = 0 then cargo.AvgCost.[i] <- 0.0
            refreshEntry market i (entry.Stock + qty)
            { Ok = true
              CreditsDelta = revenue
              VolumeDelta = -(qty * def.UnitVolume)
              Message =
                if qty < requested then
                    sprintf "%dx %s für %d CR verkauft. Stationslager voll; %d bleiben an Bord.%s" qty def.Name revenue (owned - qty) (dutyNote duty)
                else
                    sprintf "%dx %s für %d CR verkauft.%s" qty def.Name revenue (dutyNote duty) }, duty

    /// Verkauft bis zu `amount` Einheiten aus dem Frachtraum an die Station.
    let sellGoodFor terms (market: StationMarket) (cargo: CargoHold) (id: CommodityId) (amount: int) =
        sellUnits terms market cargo id amount |> fst

    let sellGood market cargo id amount = sellGoodFor TradeTerms.standard market cargo id amount

    /// Verkauft alle vorraetigen Waren im Frachtraum auf einen Schlag.
    let sellAllFor terms (market: StationMarket) (cargo: CargoHold) =
        let mutable totalRevenue = 0
        let mutable totalUnits = 0
        let mutable freedVolume = 0
        let mutable totalDuty = 0
        for i in 0 .. commodities.Length - 1 do
            let qty = cargo.Quantities.[i]
            if qty > 0 then
                let res, duty = sellUnits terms market cargo commodities.[i].Id qty
                if res.Ok then
                    totalRevenue <- totalRevenue + res.CreditsDelta
                    totalUnits <- totalUnits + qty - cargo.Quantities.[i]
                    freedVolume <- freedVolume - res.VolumeDelta
                    totalDuty <- totalDuty + duty
        let remaining = Array.sum cargo.Quantities
        if totalUnits = 0 then
            { Ok = false
              CreditsDelta = 0
              VolumeDelta = 0
              Message = if remaining > 0 then "Stationslager voll. Fracht bleibt an Bord."
                        elif cargo.Freight.IsSome then "Nur versiegelte Auftragsfracht an Bord."
                        else "Frachtraum ist leer." }
        else
            { Ok = true
              CreditsDelta = totalRevenue
              VolumeDelta = -freedVolume
              Message =
                if remaining > 0 then
                    sprintf "%d Einheiten für %d CR verkauft. Stationslager voll; %d Einheiten bleiben an Bord.%s" totalUnits totalRevenue remaining (dutyNote totalDuty)
                else
                    sprintf "%d Einheiten Fracht für %d CR verkauft.%s" totalUnits totalRevenue (dutyNote totalDuty) }

    let sellAll market cargo = sellAllFor TradeTerms.standard market cargo

    /// Das abgeschirmte Fach zählt zusätzlich zu den drei kaufbaren Ausbaustufen.
    let hullUpgradePrice terms baseHold (cargo: CargoHold) =
        let shieldedCapacity = if terms.FixerLevel >= 2 then 8 else 0
        let level = max 0 ((cargo.Capacity - shieldedCapacity - baseHold) / 8)
        if level >= 3 then 0 else TradeTerms.servicePrice terms (110 + level * 90)

    let cargoUpgradePriceFor terms cargo = hullUpgradePrice terms 16 cargo
    let cargoUpgradePrice cargo = cargoUpgradePriceFor TradeTerms.standard cargo

    let upgradeHullCargo terms baseHold (cargo: CargoHold) (credits: int) =
        let price = hullUpgradePrice terms baseHold cargo
        if price <= 0 then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Frachtraum bereits maximal ausgebaut." }
        elif credits < price then
            { Ok = false; CreditsDelta = 0; VolumeDelta = 0; Message = "Nicht genug Credits für Frachtraum-Ausbau." }
        else
            cargo.Capacity <- cargo.Capacity + 8
            { Ok = true
              CreditsDelta = -price
              VolumeDelta = 0
              Message = sprintf "Frachtraum auf %d t erweitert." cargo.Capacity }

    let upgradeCargoFor terms cargo credits = upgradeHullCargo terms 16 cargo credits
    let upgradeCargo cargo credits = upgradeCargoFor TradeTerms.standard cargo credits
