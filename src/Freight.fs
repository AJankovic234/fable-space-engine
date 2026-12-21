namespace SpaceEngine

open Fable.Core

type FreightAction =
    | AcceptLoad of destination: int * tonnes: int
    | DeliverLoad
    | ReturnLoad
    /// Linienfracht: einen Posten einer stehenden Linie übernehmen.
    | AcceptLine of line: string * good: CommodityId * destination: int * tonnes: int

/// Angebot der Frachtbörse für einen Posten einer stehenden Linie. Stock ist der Bestand der Ware im
/// Starthafen; mehr Einheiten kann die Station nicht stellen.
type LineOffer = { Line: string; Good: CommodityId; Origin: int; Destination: int; Cause: string; Stock: int }

[<RequireQualifiedAccess>]
module Freight =
    let sizes = [| 8; 24 |]
    let portName port = Universe.sectors.[port].Outpost.Name
    let private consignments =
        [| "Bohrkronen"; "Filterpatronen"; "Transponderteile"; "Werftwerkzeug"; "Messsonden"; "Ersatzpumpen"
           "Kälteschutzventile"; "Magnetkupplungen"; "Kalibrierkassetten"; "Präzisionsventile" |]
    let goods origin = consignments.[origin]

    let private riskPremium = [| 0; 0; 28; 50; 70 |]
    let fee destination tonnes =
        let danger = Universe.sectors.[destination].DangerLevel
        tonnes * 6 + riskPremium.[danger]

    [<Emit("Number.isInteger($0)")>]
    let private integer (_value: int): bool = jsNative

    let private isPort value = integer value && value >= 0 && value < Universe.sectors.Length

    let private offered origin destination tonnes =
        isPort origin && isPort destination && Array.contains tonnes sizes &&
        Array.contains destination (TradeRoutes.neighbors origin)

    // ------------------------------------------------------------------ Linienfracht
    // Steht eine Linie wegen einer Lage, übernimmt der Spieler einen ihrer Posten: echte Ware aus dem
    // Lager des Starthafens in das Lager des Ziels, zum dreifachen Satz der Auftragsfracht je Sprung.

    let private sectorOf id = Universe.sectors |> Array.findIndex (fun s -> s.Id = id)
    let private marketOf (markets: StationMarket[]) port =
        markets |> Array.findIndex (fun m -> m.SectorId = Universe.sectors.[port].Id)

    /// Sprünge auf dem kürzesten Weg.
    let hops origin destination =
        let rec walk here n =
            if here = destination || n > Universe.sectors.Length then n
            else
                match TradeRoutes.nextHop here destination with
                | Some next -> walk next (n + 1)
                | None -> n
        max 1 (walk origin 0)

    /// Vielfaches des Satzes der Auftragsfracht. Am 21.12.2026 von 2 auf 3 gehoben (WIRTSCHAFT_2601AE.md, Abschnitt 12).
    let lineRate = 3

    let lineFee origin destination tonnes = lineRate * (tonnes * 6 * hops origin destination + fee destination 0)

    /// Einheiten der Ware in so vielen Tonnen.
    let units (good: CommodityId) tonnes = tonnes / TradeSystem.commodities.[int good].UnitVolume

    let private lineItem name origin destination (good: CommodityId) =
        isPort origin && isPort destination && name <> SupplyChains.freighterSix
        && SupplyChains.lines |> Array.exists (fun line ->
               line.Name = name
               && line.Items |> Array.exists (fun it ->
                      it.From = Universe.sectors.[origin].Id && it.To = Universe.sectors.[destination].Id && it.Good = good))

    let private lineOffered name origin destination good tonnes =
        lineItem name origin destination good && Array.contains tonnes sizes
        && tonnes % TradeSystem.commodities.[int good].UnitVolume = 0

    /// Linienfracht, die die Frachtbörse dieses Hafens gerade anbietet.
    let lineOffers (economy: EconomyState) (markets: StationMarket[]) port : LineOffer[] =
        let here = Universe.sectors.[port].Id
        Situations.stoppedItems economy
        |> Array.filter (fun (_, it, _) -> it.From = here)
        |> Array.map (fun (line, it, cause) ->
            { Line = line.Name; Good = it.Good; Origin = port; Destination = sectorOf it.To; Cause = cause
              Stock = markets.[marketOf markets port].Entries.[int it.Good].Stock })

    let valid (job: FreightContract) =
        not (isNull (box job)) && integer job.Fee && integer job.Tonnes
        && match job.Load with
           | None -> offered job.Origin job.Destination job.Tonnes && job.Fee = fee job.Destination job.Tonnes
           | Some load ->
               not (isNull (box load.Line)) && lineOffered load.Line job.Origin job.Destination load.Good job.Tonnes
               && job.Fee = lineFee job.Origin job.Destination job.Tonnes

    // Der Frachtplatz ist im selben Objekt wie die Ladung reserviert. Eine Übergabe
    // verbraucht den Auftrag, bevor sein Honorar an die Buchhaltung zurückgeht.
    let apply (cargo: CargoHold) port action =
        match action, cargo.Freight with
        | AcceptLoad (destination, tonnes), None when offered port destination tonnes && TradeSystem.freeVolume cargo >= tonnes ->
            cargo.Freight <- Some { Origin = port; Destination = destination; Tonnes = tonnes; Fee = fee destination tonnes; Load = None }
            Some 0
        | AcceptLine (line, good, destination, tonnes), None
            when lineOffered line port destination good tonnes && TradeSystem.freeVolume cargo >= tonnes ->
            cargo.Freight <-
                Some { Origin = port; Destination = destination; Tonnes = tonnes; Fee = lineFee port destination tonnes
                       Load = Some { Line = line; Good = good } }
            Some 0
        | DeliverLoad, Some job when port = job.Destination ->
            cargo.Freight <- None
            Some job.Fee
        | ReturnLoad, Some job when port = job.Origin ->
            cargo.Freight <- None
            Some 0
        | _ -> None

    /// Lagerwechsel der Linienfracht nach einem gelungenen Schritt: Annehmen nimmt die Ware aus dem Lager
    /// des Starthafens, Rückgabe legt sie zurück, Übergabe legt sie ins Lager des Ziels und meldet sie
    /// den Lagen (Hilfsziel, Dankprämie). job ist der Auftrag, um den es geht.
    let settle (economy: EconomyState) blockaded (markets: StationMarket[]) (job: FreightContract) action : SituationEvent list =
        match job.Load with
        | None -> []
        | Some load ->
            let amount = units load.Good job.Tonnes
            let add port delta =
                let m = marketOf markets port
                SupplyChains.setStock economy markets m (int load.Good) (SupplyChains.stock economy markets m (int load.Good) + float delta)
            match action with
            | AcceptLine _ ->
                add job.Origin -amount
                []
            | ReturnLoad ->
                add job.Origin amount
                []
            | DeliverLoad ->
                add job.Destination amount
                Situations.delivered economy blockaded markets (marketOf markets job.Destination) load.Good amount
            | AcceptLoad _ -> []

    type private Directions = { DockHint: string; FlightHint: string; Gate: string option }

    let private directions =
        Universe.sectors |> Array.mapi (fun destination _ ->
            Universe.sectors |> Array.mapi (fun origin sector ->
                match TradeRoutes.nextHop origin destination with
                | Some next ->
                    let id = Universe.sectors.[next].Id
                    let gate = sector.Gates |> Array.find (fun gate -> gate.TargetSectorId = id)
                    { DockHint = sprintf "Auftragsfracht · Am Dock „%s“ wählen." (portName next)
                      FlightHint = "Frachtkurs · " + gate.Label; Gate = Some id }
                | None ->
                    let hint = if origin = destination then "Auftragsfracht am Handelsmarkt abliefern." else "Auftragsfracht an Bord."
                    { DockHint = hint; FlightHint = hint; Gate = None }))

    let hint port (job: FreightContract) = directions.[job.Destination].[port].DockHint
    let flightHint port (job: FreightContract) = directions.[job.Destination].[port].FlightHint
    let nextGate port (job: FreightContract) = directions.[job.Destination].[port].Gate
