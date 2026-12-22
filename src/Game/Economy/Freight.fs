namespace SpaceEngine

open Fable.Core

type FreightAction =
    | AcceptLoad of destination: int * tonnes: int
    | DeliverLoad
    | ReturnLoad
    /// Linienfracht: einen Posten einer stehenden Linie übernehmen.
    | AcceptLine of line: string * good: CommodityId * destination: int * tonnes: int
    /// Schattenfracht: Ware eines Fixers ohne Zollsiegel übernehmen.
    | AcceptShadow of run: string * tonnes: int

/// Angebot der Frachtbörse für einen Posten einer stehenden Linie. Stock ist der Bestand der Ware im
/// Starthafen; mehr Einheiten kann die Station nicht stellen.
type LineOffer = { Line: string; Good: CommodityId; Origin: int; Destination: int; Cause: string; Stock: int }

/// Ein Fixer schickt Ware ohne Zollsiegel in einen AETHER-Hafen (WIRTSCHAFT_2601AE.md, Zoll und Schattenfracht).
/// Name steht im Spielstand als Load.Line des Auftrags.
type ShadowRun = { Name: string; Fixer: string; Origin: string; Destination: string; Good: CommodityId; Story: string }

/// Stock ist der Bestand im Hafen des Fixers, Room der freie Platz im Lager des Ziels.
type ShadowOffer = { Run: ShadowRun; Origin: int; Destination: int; Stock: int; Room: int }

/// Einfuhrzoll und Zoll-Scan der beiden AETHER-Häfen.
[<RequireQualifiedAccess>]
module Customs =
    let private sectorOf id = Universe.sectors |> Array.findIndex (fun s -> s.Id = id)

    /// Morgenlicht (Sperrzone Herrfort) und Kronwerk (Nordermünd).
    let bastion = sectorOf "morgenlicht-bastion"
    let kronwerk = sectorOf "nordermuend"
    let isPort port = port = bastion || port = kronwerk

    /// Einfuhrzoll in Morgenlicht in Prozent des Ankaufspreises.
    let bastionDuty = 10

    /// Zollsätze je Sektorindex für TradeTerms.Duties. share ist der Anteil in Kronwerk nach Flaggenrecht
    /// (NordermuendRules.customsShare): 0,20 offen, 0,05 akkreditiert, 0 verwiesen.
    let duties (share: float) =
        Array.init Universe.sectors.Length (fun i ->
            if i = bastion then bastionDuty
            elif i = kronwerk then int (System.Math.Round (share * 100.0))
            else 0)

    /// Läuft die AETHER-Tarifprüfung (Lage „Fernlinie gesperrt“)?
    let audit (economy: EconomyState) =
        economy.Situations |> Array.exists (fun s -> s.Kind = Situations.TariffAudit && Situations.running s)

    /// Zoll-Scan in Prozent beim Andocken mit Schattenfracht dieser Größe: Morgenlicht 20 %, Kronwerk 20 % offen,
    /// 10 % akkreditiert, 40 % verwiesen. Bis 8 t passt die Ladung in das abgeschirmte Fach des Doppel-Transponders
    /// (Schatten-Fixer 2), dort findet der Scan sie halb so oft. Die Tarifprüfung verdoppelt den Scan und
    /// durchleuchtet auch das Fach. Werte nach der Händlersimulation (WIRTSCHAFT_2601AE.md §12).
    let scan (economy: EconomyState) (share: float) fixerLevel port tonnes =
        let basis =
            if port = bastion then 20
            elif port = kronwerk then (if share <= 0.0 then 40 elif share <= 0.05 then 10 else 20)
            else 0
        if audit economy then min 90 (2 * basis)
        elif fixerLevel >= 2 && tonnes <= 8 then basis / 2
        else basis

    /// Würfel des Scans, 0 bis 99, fest je Umschlag und Hafen. Er dreht den Zufallsstand der Lagen nicht weiter;
    /// wer neu lädt und im selben Umschlag wieder andockt, erlebt denselben Scan.
    let roll (economy: EconomyState) port =
        let mutable x = (float economy.Seed + 7919.0 * float economy.Turnovers + 104729.0 * float (port + 1)) % 2147483647.0
        if x <= 0.0 then x <- x + 2147483646.0
        for _ in 1 .. 3 do x <- x * 48271.0 % 2147483647.0
        min 99 (int (x / 2147483647.0 * 100.0))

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

    // ------------------------------------------------------------------ Schattenfracht
    // Kipper und Karst schicken Ware ohne Zollsiegel nach Morgenlicht, zum vierfachen Satz der Auftragsfracht
    // je Sprung. Beim Andocken in einem AETHER-Hafen kann der Zoll-Scan sie finden (Customs.scan, confiscate).

    /// Vielfaches des Satzes der Auftragsfracht für Schattenfracht.
    let shadowRate = 4

    let shadowRuns: ShadowRun[] =
        [| { Name = "Schattenfracht Kipper"; Fixer = "Kipper"; Origin = "frontier-drift"; Destination = "morgenlicht-bastion"
             Good = CommodityId.MedSupplies; Story = "Med-Module aus dem Freihafen, ohne Tarifsiegel" }
           { Name = "Schattenfracht Karst"; Fixer = "Karst"; Origin = "wracksaum"; Destination = "morgenlicht-bastion"
             Good = CommodityId.PlasmaCores; Story = "Plasmakerne aus der Ausschlachtung, ohne Herkunftsnachweis" } |]

    let shadowFee origin destination tonnes = shadowRate * (tonnes * 6 * hops origin destination + fee destination 0)

    let private shadowNamed name = shadowRuns |> Array.tryFind (fun run -> run.Name = name)

    let private shadowOffered name origin destination (good: CommodityId) tonnes =
        isPort origin && isPort destination && Array.contains tonnes sizes
        && match shadowNamed name with
           | Some run ->
               sectorOf run.Origin = origin && sectorOf run.Destination = destination && run.Good = good
               && tonnes % TradeSystem.commodities.[int good].UnitVolume = 0
           | None -> false

    /// Der Fixer, dessen Ware dieser Auftrag fährt; None bei Auftrags- und Linienfracht.
    let shadowRun (job: FreightContract) =
        match job.Load with
        | Some load when shadowOffered load.Line job.Origin job.Destination load.Good job.Tonnes -> shadowNamed load.Line
        | _ -> None

    let isShadow job = (shadowRun job).IsSome

    /// Schattenfracht, die ein Fixer in diesem Hafen anbietet.
    let shadowOffers (markets: StationMarket[]) port : ShadowOffer[] =
        shadowRuns
        |> Array.filter (fun run -> sectorOf run.Origin = port)
        |> Array.map (fun run ->
            let destination = sectorOf run.Destination
            let here = markets.[marketOf markets port].Entries.[int run.Good]
            let there = markets.[marketOf markets destination].Entries.[int run.Good]
            { Run = run; Origin = port; Destination = destination; Stock = here.Stock; Room = there.MaxStock - there.Stock })

    /// Ein Angebot dieser Größe steht, solange das Lager hier die Ware stellt und das Lager im Ziel sie aufnimmt.
    let shadowFits (offer: ShadowOffer) tonnes =
        let amount = units offer.Run.Good tonnes
        amount <= offer.Stock && amount <= offer.Room

    let valid (job: FreightContract) =
        not (isNull (box job)) && integer job.Fee && integer job.Tonnes
        && match job.Load with
           | None -> offered job.Origin job.Destination job.Tonnes && job.Fee = fee job.Destination job.Tonnes
           | Some load ->
               not (isNull (box load.Line))
               && ((lineOffered load.Line job.Origin job.Destination load.Good job.Tonnes
                    && job.Fee = lineFee job.Origin job.Destination job.Tonnes)
                   || (shadowOffered load.Line job.Origin job.Destination load.Good job.Tonnes
                       && job.Fee = shadowFee job.Origin job.Destination job.Tonnes))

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
        | AcceptShadow (name, tonnes), None when TradeSystem.freeVolume cargo >= tonnes ->
            match shadowNamed name with
            | Some run when sectorOf run.Origin = port && shadowOffered name port (sectorOf run.Destination) run.Good tonnes ->
                let destination = sectorOf run.Destination
                cargo.Freight <-
                    Some { Origin = port; Destination = destination; Tonnes = tonnes; Fee = shadowFee port destination tonnes
                           Load = Some { Line = run.Name; Good = run.Good } }
                Some 0
            | _ -> None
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
            | AcceptLine _
            | AcceptShadow _ ->
                add job.Origin -amount
                []
            | ReturnLoad ->
                add job.Origin amount
                []
            | DeliverLoad ->
                add job.Destination amount
                Situations.delivered economy blockaded markets (marketOf markets job.Destination) load.Good amount
            | AcceptLoad _ -> []

    /// Zoll-Scan mit Fund: AETHER zieht die Schattenfracht ins Lager dieses Hafens ein, der Auftrag verfällt.
    /// Gibt die Strafe zurück: das Honorar, höchstens das Guthaben. None, wenn keine Schattenfracht an Bord ist.
    let confiscate (economy: EconomyState) (markets: StationMarket[]) (cargo: CargoHold) port credits =
        match cargo.Freight with
        | Some job when isShadow job && Customs.isPort port ->
            let good = int job.Load.Value.Good
            let m = marketOf markets port
            SupplyChains.setStock economy markets m good (SupplyChains.stock economy markets m good + float (units job.Load.Value.Good job.Tonnes))
            cargo.Freight <- None
            Some (max 0 (min credits job.Fee))
        | _ -> None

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
