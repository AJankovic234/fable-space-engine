namespace SpaceEngine

// =====================================================================================
//  SupplyChains.fs  -  Betriebe, Bedarf, Frachtlinien und Versorgung (WIRTSCHAFT_2601AE.md)
//
//  Ein Umschlag findet bei jedem Sprung und nach je 240 s Flugzeit statt. Betriebe
//  verarbeiten Waren, Linien tragen den Ausstoß zu den Abnehmern, die Bewohner
//  verbrauchen ihren Bedarf, und ein Hintergrundhandel zieht jedes Lager zum
//  Ruhebestand zurück. Im Ruhezustand geht jede Bilanz auf, deshalb bleiben die
//  heutigen Kurse unverändert. Die Tabellen und die Reihenfolge der Rechenschritte
//  folgen tools/wirtschaft/entwurf-sim.mjs, damit die Zahlen des Entwurfs gelten.
//  Lagen, Gerüchte und Hilfsziele stehen in Situations.fs.
// =====================================================================================

/// Art eines Betriebs. Gärten und Farmen arbeiten auch im Streik.
type PlantKind =
    | Mine = 0
    | Hut = 1
    | Farm = 2
    | Import = 3
    | Yard = 4
    | Relay = 5

type Plant =
    { Port: string
      Name: string
      Kind: PlantKind
      Inputs: (CommodityId * float)[]
      Outputs: (CommodityId * float)[]
      /// Verschleißteil: Ohne es läuft der Betrieb nur halb (Förderung in Kestrel).
      Upkeep: (CommodityId * float) option }

/// Ein Posten einer Linie fährt von einem Lade- zu einem Löschhafen am Weg der Linie.
type LineItem = { From: string; To: string; Good: CommodityId; Amount: float }

type FreightLine = { Name: string; Path: string[]; Items: LineItem[] }

/// Was den Umschlag von außen beeinflusst: die Blockade und die Lagen aus Situations.fs.
type EconomyConditions =
    { BlockedLines: Set<string>
      BlockedSectors: Set<string>
      /// Faktor je "Sektor:Betrieb" oder "Sektor:Art" (Art als Zahl von PlantKind).
      PlantFactor: Map<string, float>
      /// Faktor je "Sektor:Ware" (Ware als Zahl von CommodityId).
      DemandFactor: Map<string, float>
      /// Solange die Blockade steht, bleibt die Medizin in Helios außerhalb der Wirtschaft.
      HeliosBlockaded: bool }

/// Eine angekündigte oder laufende Lage (Situations.fs). Der Katalogindex ist Teil des Spielstands.
type SituationState =
    { Kind: int
      /// Variante: Linie beim Überfall, Sektor bei der Piratenoffensive, sonst -1.
      Target: int
      /// Sektor und Versteck (Index in Marauders.sites) der Räuber beim Überfall, sonst -1.
      Sector: int
      Hideout: int
      /// Umschläge bis zum Beginn; 0, sobald die Lage läuft.
      mutable Rumour: int
      /// Umschläge, die die Lage schon läuft.
      mutable Elapsed: int
      /// Netto gelieferte Menge je Hafen des Hilfsziels.
      Progress: int[]
      /// Geräumte Verstecke als Bits.
      mutable Cleared: int
      /// Häfen (Marktindex als Bit), die in dieser Lage schon eine Dankprämie gezahlt haben.
      mutable Paid: int }

/// Was der Spieler von einem Markt weiß: die ganzen Bestände und der Umschlag, aus dem sie stammen
/// (WIRTSCHAFT_2601AE.md, Marktwissen). Turnover −1 und keine Bestände: keine Kurse bekannt. Via ist
/// der Hafen, an dessen Kursaushang er sie gelesen hat; None, wenn er selbst dort angedockt war.
type MarketNote = { Turnover: int; Stocks: int[]; Via: int option }

/// Gespeicherter Zustand der Wirtschaft. Die ganzen Lagerbestände stehen in den Märkten.
type EconomyState =
    { mutable Turnovers: int
      /// Flugzeit seit dem letzten Umschlag in Sekunden.
      mutable Clock: float
      /// Nachkommastellen der Lager je Markt (Reihenfolge wie Universe.sectors) und Ware.
      Fractions: float[][]
      /// Umschläge in Folge mit Not, je Markt.
      NotCount: int[]
      Strike: bool[]
      /// Eigener Zufallsstand der Lagen (1 bis 2^31 − 2), unabhängig von world.Rng.
      mutable Seed: int
      /// Gerüchte und laufende Lagen: höchstens eine regionale und eine globale.
      mutable Situations: SituationState[]
      /// Umschlag, in dem jede Lage zuletzt endete, je Katalogindex.
      LastEnded: int[]
      /// Versorgung je Markt (Zahl von Supply) nach dem letzten Umschlag, für die Dankprämie.
      SupplyLevels: int[]
      /// Hafenchronik: die letzten Lagen und Dankprämien, neueste zuerst.
      mutable Chronicle: string[]
      /// Marktwissen je Markt. Fehlt in älteren Ständen; Situations.upgrade ergänzt es leer.
      Seen: MarketNote[]
      /// Kursaushang: die Bestände aller Märkte zu Beginn des letzten Umschlags. Die Torfrachter
      /// bringen sie in die Nachbarhäfen. Fehlt in älteren Ständen wie Seen.
      Board: MarketNote[] }

type Supply =
    | Good = 0
    | Short = 1
    | Need = 2

type EconomyEvent =
    | StrikeBegan of sector: int
    | StrikeEnded of sector: int

/// Was der Markt eines Hafens über seine Lage zeigt.
type PortReport =
    { Supply: Supply
      Strike: bool
      /// Betrieb und Auslastung von 0 bis 1.
      Plants: (string * float)[]
      /// Linie und ob sie gerade fährt.
      Lines: (string * bool)[]
      /// Je Ware: Pfeil und Grund, leer im Ruhezustand.
      Reasons: string[]
      SecondsToTurnover: float
      /// Gerüchte, laufende Lagen und offene Hilfsziele.
      Notes: string[]
      /// Hafenchronik, neueste zuerst.
      Chronicle: string[] }

[<RequireQualifiedAccess>]
module SupplyChains =

    /// Flugzeit bis zum nächsten Umschlag, im Takt der Gütseler Schicht.
    [<Literal>]
    let Interval = 240.0

    /// Anteil der Lücke zum Ruhebestand, den der unsichtbare Kleinhandel je Umschlag schließt.
    [<Literal>]
    let Background = 0.20

    let private kestrel = "outer-belt"
    let private helios = "slag-refinery"
    let private drift = "frontier-drift"
    let private kepler = "kepler-yard"
    let private theta = "aether-relay"
    let private morgen = "morgenlicht-bastion"
    let private raureif = "kaltstrom"
    let private leine = "wracksaum"
    let private wacht = "schleierpass"
    let private nord = "nordermuend"
    let private mw = "muensterwall"

    let private plant port name kind inputs outputs =
        { Port = port; Name = name; Kind = kind; Inputs = inputs; Outputs = outputs; Upkeep = None }

    let plants: Plant[] =
        [| { plant kestrel "Förderung" PlantKind.Mine [||] [| CommodityId.CryoOre, 5.0; CommodityId.TitaniumScrap, 2.0 |] with
               Upkeep = Some (CommodityId.SpareParts, 1.0) }
           plant kestrel "Sonnengärten" PlantKind.Farm [||] [| CommodityId.Rations, 1.0 |]
           plant helios "Treibstoffwerk" PlantKind.Hut [| CommodityId.CryoOre, 4.0 |] [| CommodityId.FuelCells, 4.0 |]
           plant helios "Stahlwerk" PlantKind.Hut [| CommodityId.CryoOre, 1.0; CommodityId.TitaniumScrap, 2.0 |] [| CommodityId.Steel, 2.0 |]
           plant helios "Plasmaabzug" PlantKind.Hut [||] [| CommodityId.PlasmaCores, 3.0 |]
           plant drift "Freihafen-Import" PlantKind.Import [||] [| CommodityId.MedSupplies, 6.0; CommodityId.ConsumerGoods, 5.0 |]
           plant drift "Algenfarm" PlantKind.Farm [||] [| CommodityId.Rations, 3.0; CommodityId.Oxygen, 2.0 |]
           plant kepler "Teilewerk" PlantKind.Yard [| CommodityId.Steel, 1.0; CommodityId.PlasmaCores, 1.0 |] [| CommodityId.SpareParts, 2.0 |]
           plant kepler "Rüstwerk" PlantKind.Yard [| CommodityId.Steel, 1.0; CommodityId.FuelCells, 1.0 |] [| CommodityId.Munitions, 2.0 |]
           plant kepler "Helling" PlantKind.Yard [| CommodityId.TitaniumScrap, 2.0; CommodityId.Electronics, 1.0 |] [||]
           plant theta "Relais" PlantKind.Relay [| CommodityId.PlasmaCores, 1.0; CommodityId.CryoOre, 1.0 |] [| CommodityId.NavData, 1.0 |]
           plant theta "Platinenwerk" PlantKind.Relay [| CommodityId.PlasmaCores, 1.0; CommodityId.CryoOre, 1.0 |] [| CommodityId.Electronics, 2.0 |]
           plant raureif "Förderung" PlantKind.Mine [||] [| CommodityId.CryoOre, 3.0 |]
           plant raureif "Eisgärten" PlantKind.Farm [| CommodityId.CryoOre, 1.0; CommodityId.FuelCells, 1.0 |] [| CommodityId.Rations, 4.0; CommodityId.Oxygen, 2.0 |]
           plant leine "Ausschlachtung" PlantKind.Yard [||] [| CommodityId.TitaniumScrap, 2.0; CommodityId.PlasmaCores, 2.0 |]
           plant wacht "Vermessung" PlantKind.Relay [| CommodityId.PlasmaCores, 1.0 |] [| CommodityId.NavData, 1.0 |]
           plant nord "Konzessions-Förderung" PlantKind.Mine [||] [| CommodityId.CryoOre, 6.0; CommodityId.TitaniumScrap, 4.0 |]
           plant nord "Zollhütte" PlantKind.Hut [| CommodityId.CryoOre, 4.0; CommodityId.TitaniumScrap, 2.0 |] [| CommodityId.Steel, 2.0; CommodityId.FuelCells, 2.0 |]
           plant nord "Kontor-Arsenal" PlantKind.Yard [| CommodityId.Steel, 2.0; CommodityId.TitaniumScrap, 1.0 |] [| CommodityId.SpareParts, 2.0; CommodityId.Munitions, 2.0 |]
           plant nord "Kontor-Umschlag" PlantKind.Import [||]
               [| CommodityId.ConsumerGoods, 3.0; CommodityId.MedSupplies, 2.0; CommodityId.Rations, 2.0; CommodityId.Oxygen, 2.0
                  CommodityId.Electronics, 1.0; CommodityId.NavData, 1.0; CommodityId.PlasmaCores, 1.0 |]
           plant mw "Glashaus-Stift" PlantKind.Farm [| CommodityId.CryoOre, 1.0; CommodityId.FuelCells, 1.0 |]
               [| CommodityId.Rations, 3.0; CommodityId.Oxygen, 2.0 |]
           plant mw "Rieselfeld-Aufbereitung" PlantKind.Farm [||]
               [| CommodityId.Oxygen, 2.0; CommodityId.MedSupplies, 2.0 |]
           plant mw "Stiftsarchiv & Druckerei" PlantKind.Relay [| CommodityId.Electronics, 1.0; CommodityId.PlasmaCores, 1.0 |]
               [| CommodityId.NavData, 3.0 |]
           plant mw "Baumberg-Bruch" PlantKind.Mine [||]
               [| CommodityId.CryoOre, 3.0; CommodityId.TitaniumScrap, 2.0 |]
           plant mw "Kanal-Umschlag" PlantKind.Import [||]
               [| CommodityId.Electronics, 2.0; CommodityId.SpareParts, 2.0; CommodityId.ConsumerGoods, 2.0
                  CommodityId.PlasmaCores, 2.0; CommodityId.Steel, 1.0; CommodityId.FuelCells, 2.0; CommodityId.Munitions, 1.0 |] |]

    /// Verbrauch der Bewohner je Umschlag.
    let demand: (string * (CommodityId * float)[])[] =
        [| kestrel, [| CommodityId.Rations, 2.0; CommodityId.MedSupplies, 1.0; CommodityId.ConsumerGoods, 1.0; CommodityId.FuelCells, 1.0; CommodityId.Oxygen, 2.0; CommodityId.NavData, 1.0 |]
           helios, [| CommodityId.Rations, 2.0; CommodityId.MedSupplies, 1.0; CommodityId.ConsumerGoods, 1.0; CommodityId.Oxygen, 1.0 |]
           drift, [| CommodityId.NavData, 1.0; CommodityId.Munitions, 1.0 |]
           kepler, [| CommodityId.Rations, 1.0; CommodityId.ConsumerGoods, 1.0 |]
           morgen, [| CommodityId.FuelCells, 1.0; CommodityId.PlasmaCores, 1.0; CommodityId.NavData, 1.0; CommodityId.MedSupplies, 1.0
                      CommodityId.Rations, 1.0; CommodityId.ConsumerGoods, 1.0; CommodityId.SpareParts, 1.0; CommodityId.Electronics, 1.0; CommodityId.Munitions, 1.0 |]
           raureif, [| CommodityId.MedSupplies, 1.0 |]
           leine, [| CommodityId.MedSupplies, 1.0; CommodityId.Rations, 1.0; CommodityId.ConsumerGoods, 1.0 |]
           wacht, [| CommodityId.MedSupplies, 1.0; CommodityId.Rations, 1.0; CommodityId.ConsumerGoods, 1.0; CommodityId.Oxygen, 1.0 |]
           nord, [| CommodityId.CryoOre, 2.0; CommodityId.TitaniumScrap, 1.0; CommodityId.FuelCells, 2.0; CommodityId.SpareParts, 2.0
                    CommodityId.Munitions, 2.0; CommodityId.ConsumerGoods, 2.0; CommodityId.MedSupplies, 2.0; CommodityId.Rations, 2.0
                    CommodityId.Oxygen, 2.0; CommodityId.Electronics, 1.0; CommodityId.NavData, 1.0; CommodityId.PlasmaCores, 1.0 |]
           mw, [| CommodityId.CryoOre, 2.0; CommodityId.TitaniumScrap, 2.0; CommodityId.Rations, 3.0; CommodityId.Oxygen, 4.0
                  CommodityId.MedSupplies, 2.0; CommodityId.NavData, 2.0; CommodityId.Electronics, 1.0; CommodityId.PlasmaCores, 1.0
                  CommodityId.SpareParts, 2.0; CommodityId.ConsumerGoods, 2.0; CommodityId.Steel, 1.0; CommodityId.FuelCells, 1.0
                  CommodityId.Munitions, 1.0 |] |]

    let private item from target good amount = { From = from; To = target; Good = good; Amount = amount }

    /// Name der Linie, die in der Geschichte vor Helios festsitzt.
    let freighterSix = "Frachter Sechs"

    let lines: FreightLine[] =
        [| { Name = "Erzlinie"; Path = [| kestrel; helios |]
             Items = [| item kestrel helios CommodityId.CryoOre 5.0; item kestrel helios CommodityId.TitaniumScrap 2.0
                        item helios kestrel CommodityId.FuelCells 1.0 |] }
           { Name = "Kestrel-Versorger"; Path = [| drift; kestrel |]
             Items = [| item drift kestrel CommodityId.MedSupplies 1.0; item drift kestrel CommodityId.ConsumerGoods 1.0
                        item drift kestrel CommodityId.Rations 1.0; item drift kestrel CommodityId.Oxygen 2.0 |] }
           { Name = freighterSix; Path = [| drift; kestrel; helios |]
             Items = [| item drift helios CommodityId.MedSupplies 1.0; item drift helios CommodityId.ConsumerGoods 1.0 |] }
           { Name = "Werftlinie"; Path = [| helios; kepler; morgen |]
             Items = [| item helios kepler CommodityId.Steel 2.0; item helios kepler CommodityId.PlasmaCores 1.0
                        item helios kepler CommodityId.FuelCells 1.0; item helios morgen CommodityId.FuelCells 1.0
                        item kepler morgen CommodityId.SpareParts 1.0; item kepler morgen CommodityId.Munitions 1.0 |] }
           { Name = "Kaltstromlinie"; Path = [| helios; raureif; theta; morgen |]
             Items = [| item helios raureif CommodityId.FuelCells 1.0; item helios theta CommodityId.PlasmaCores 2.0
                        item raureif helios CommodityId.Rations 2.0; item raureif helios CommodityId.Oxygen 1.0
                        item raureif theta CommodityId.CryoOre 2.0; item raureif morgen CommodityId.Rations 1.0
                        item theta morgen CommodityId.Electronics 1.0 |] }
           { Name = "Relaislinie"; Path = [| kepler; drift; theta; raureif |]
             Items = [| item drift raureif CommodityId.MedSupplies 1.0; item theta drift CommodityId.NavData 1.0
                        item theta kepler CommodityId.Electronics 1.0 |] }
           { Name = "Docklinie"; Path = [| kestrel; drift; kepler |]
             Items = [| item drift kepler CommodityId.Rations 1.0; item drift kepler CommodityId.ConsumerGoods 1.0
                        item kepler kestrel CommodityId.SpareParts 1.0; item kepler drift CommodityId.Munitions 1.0 |] }
           { Name = "Südlinie"; Path = [| drift; leine; wacht |]
             Items = [| item drift leine CommodityId.MedSupplies 1.0; item drift leine CommodityId.ConsumerGoods 1.0
                        item drift leine CommodityId.Rations 1.0; item drift wacht CommodityId.MedSupplies 1.0
                        item drift wacht CommodityId.ConsumerGoods 1.0 |] }
           { Name = "Flottenlinie"; Path = [| drift; leine; morgen |]
             Items = [| item drift morgen CommodityId.MedSupplies 1.0; item leine morgen CommodityId.PlasmaCores 1.0 |] }
           { Name = "Zollpendel »Pöhler«"; Path = [| wacht; leine; morgen |]
             Items = [| item leine wacht CommodityId.PlasmaCores 1.0; item wacht morgen CommodityId.NavData 1.0 |] }
           { Name = "Schrottlinie"; Path = [| leine; drift; kepler |]
             Items = [| item leine kepler CommodityId.TitaniumScrap 2.0 |] }
           { Name = "Nebellinie"; Path = [| raureif; wacht |]
             Items = [| item raureif wacht CommodityId.Rations 1.0; item raureif wacht CommodityId.Oxygen 1.0 |] }
           { Name = "Hauptlinie Nordermünd"; Path = [| nord; morgen |]
             Items = [| item nord morgen CommodityId.ConsumerGoods 1.0 |] }
           { Name = "Westfalenlinie"; Path = [| mw; kestrel |]
             Items = [| item mw kestrel CommodityId.NavData 1.0 |] } |]

    /// In diesen Häfen legt der Schichtbund nach zwei Umschlägen Not die Arbeit nieder.
    let private unionPorts = [| kestrel; helios |]

    let calm =
        { BlockedLines = Set.empty; BlockedSectors = Set.empty; PlantFactor = Map.empty; DemandFactor = Map.empty
          HeliosBlockaded = false }

    /// Die Blockade vor Helios hält Frachter Sechs fest; die Erzlinie fährt weiter.
    let conditions heliosBlockaded =
        if heliosBlockaded then { calm with BlockedLines = Set.singleton freighterSix; HeliosBlockaded = true }
        else calm

    // Bausteine für Lagen (Situations.fs) und Tests. Treffen zwei Lagen denselben
    // Betrieb oder Bedarf, multiplizieren sich ihre Faktoren.
    let private scaled (m: Map<string, float>) key factor =
        m.Add (key, factor * (Map.tryFind key m |> Option.defaultValue 1.0))
    let blockLine name (c: EconomyConditions) = { c with BlockedLines = c.BlockedLines.Add name }
    let blockSector sectorId (c: EconomyConditions) = { c with BlockedSectors = c.BlockedSectors.Add sectorId }
    let scalePlant sectorId (name: string) factor (c: EconomyConditions) =
        { c with PlantFactor = scaled c.PlantFactor (sectorId + ":" + name) factor }
    let scalePlantKind sectorId (kind: PlantKind) factor (c: EconomyConditions) =
        { c with PlantFactor = scaled c.PlantFactor (sectorId + ":" + string (int kind)) factor }
    let scaleDemand sectorId (good: CommodityId) factor (c: EconomyConditions) =
        { c with DemandFactor = scaled c.DemandFactor (sectorId + ":" + string (int good)) factor }

    /// Zahl der Lagen im Katalog von Situations.fs; bestimmt die Länge von LastEnded.
    [<Literal>]
    let SituationKinds = 10

    /// Startwert für Zufallsstände außerhalb des Bereichs 1 bis 2^31 − 2.
    let seedOf (value: int) =
        let m = 2147483646
        ((value % m) + m) % m + 1

    let create (markets: int) : EconomyState =
        { Turnovers = 0
          Clock = 0.0
          Fractions = Array.init markets (fun _ -> Array.zeroCreate TradeSystem.commodities.Length)
          NotCount = Array.zeroCreate markets
          Strike = Array.zeroCreate markets
          Seed = 20261221
          Situations = [||]
          LastEnded = Array.create SituationKinds -1000
          SupplyLevels = Array.zeroCreate markets
          Chronicle = [||]
          Seen = Array.init markets (fun _ -> { Turnover = -1; Stocks = [||]; Via = None })
          Board = Array.init markets (fun _ -> { Turnover = -1; Stocks = [||]; Via = None }) }

    let valid (state: EconomyState) =
        let count = Universe.sectors.Length
        let integer (v: int) = not (isNull (box v)) && float v = floor (float v)
        not (isNull (box state)) && integer state.Turnovers && state.Turnovers >= 0
        && not (isNull (box state.Clock)) && state.Clock >= 0.0 && state.Clock < Interval
        && not (isNull (box state.Fractions)) && state.Fractions.Length = count
        && state.Fractions |> Array.forall (fun row ->
            not (isNull (box row)) && row.Length = TradeSystem.commodities.Length
            && row |> Array.forall (fun f -> not (isNull (box f)) && f >= 0.0 && f < 1.0))
        && not (isNull (box state.NotCount)) && state.NotCount.Length = count
        && state.NotCount |> Array.forall (fun n -> integer n && n >= 0 && n <= 1000000)
        && not (isNull (box state.Strike)) && state.Strike.Length = count
        && state.Strike |> Array.forall (fun s -> s = true || s = false)

    let private tryIndexOf (markets: StationMarket[]) sectorId =
        markets |> Array.tryFindIndex (fun m -> m.SectorId = sectorId)

    /// Bestand mit Nachkommastellen.
    let stock (state: EconomyState) (markets: StationMarket[]) market good =
        float markets.[market].Entries.[good].Stock + state.Fractions.[market].[good]

    let private demandOf sectorId =
        demand |> Array.tryFind (fun (port, _) -> port = sectorId) |> Option.map snd |> Option.defaultValue [||]

    let private needs sectorId (good: CommodityId) =
        demandOf sectorId |> Array.exists (fun (g, _) -> g = good)

    let private frozen (c: EconomyConditions) sectorId (good: CommodityId) =
        c.HeliosBlockaded && sectorId = helios && good = CommodityId.MedSupplies

    /// Versorgung aus Grundbedarf (Rationen, Medizin, Sauerstoff) und Konsumgütern.
    let private supplyOf (c: EconomyConditions) (markets: StationMarket[]) (s: float[][]) market =
        let sectorId = markets.[market].SectorId
        let rest good = float (TradeSystem.restStock markets.[market] good)
        let basic =
            [| CommodityId.Rations; CommodityId.MedSupplies; CommodityId.Oxygen |]
            |> Array.filter (fun g -> needs sectorId g && not (frozen c sectorId g))
            |> Array.map int
        if basic |> Array.exists (fun g -> s.[market].[g] < 0.25 * rest g) then Supply.Need
        elif basic |> Array.exists (fun g -> s.[market].[g] < 0.60 * rest g)
             || (needs sectorId CommodityId.ConsumerGoods && s.[market].[int CommodityId.ConsumerGoods] < 0.5) then Supply.Short
        else Supply.Good

    /// Setzt einen Bestand mit Nachkommastellen: ganze Einheiten in den Markt, den Rest in den Zustand.
    let setStock (state: EconomyState) (markets: StationMarket[]) market good (value: float) =
        let limit = markets.[market].Entries.[good].MaxStock
        let v = max 0.0 (min (float limit) value)
        let whole = int (floor (v + 1e-9))
        if whole <> markets.[market].Entries.[good].Stock then TradeSystem.setStock markets.[market] good whole
        state.Fractions.[market].[good] <- if whole >= limit then 0.0 else max 0.0 (min 0.999999 (v - float whole))

    /// Sofortwirkung einer Lage: ein Lager um einen Faktor ändern.
    let scaleStock (state: EconomyState) (markets: StationMarket[]) market good factor =
        setStock state markets market good (stock state markets market good * factor)

    let private stocks (state: EconomyState) (markets: StationMarket[]) =
        markets |> Array.mapi (fun m market ->
            Array.init market.Entries.Length (fun g -> float market.Entries.[g].Stock + state.Fractions.[m].[g]))

    let supply (state: EconomyState) (c: EconomyConditions) (markets: StationMarket[]) market =
        supplyOf c markets (stocks state markets) market

    let private plantFactor (c: EconomyConditions) (p: Plant) =
        match Map.tryFind (p.Port + ":" + p.Name) c.PlantFactor with
        | Some f -> f
        | None -> Map.tryFind (p.Port + ":" + string (int p.Kind)) c.PlantFactor |> Option.defaultValue 1.0

    /// Arbeitsfaktor eines Betriebs aus Lage, Versorgung und Streik, ohne Eingänge.
    let private workFactor (state: EconomyState) c supplyLevel market (p: Plant) =
        let x = plantFactor c p * (match supplyLevel with Supply.Need -> 0.5 | Supply.Short -> 0.75 | _ -> 1.0)
        if state.Strike.[market] && p.Kind <> PlantKind.Farm then 0.0 else x

    /// Ein Teilstück fährt, wenn seine Linie frei ist und kein Sektor von Lade- bis Löschhafen gesperrt ist.
    let segmentOpen (c: EconomyConditions) (line: FreightLine) from target =
        if c.BlockedLines.Contains line.Name then false
        else
            let i = Array.findIndex ((=) from) line.Path
            let j = Array.findIndex ((=) target) line.Path
            let lo, hi = min i j, max i j
            line.Path.[lo..hi] |> Array.forall (fun sector -> not (c.BlockedSectors.Contains sector))

    let private lineRuns (c: EconomyConditions) (line: FreightLine) =
        line.Items |> Array.exists (fun it -> segmentOpen c line it.From it.To)

    /// Ein Umschlag. Liefert Beginn und Ende von Streiks.
    let turnover (state: EconomyState) (c: EconomyConditions) (markets: StationMarket[]) : EconomyEvent list =
        let goods = TradeSystem.commodities.Length
        let s = stocks state markets
        let pool = markets |> Array.map (fun _ -> Array.zeroCreate<float> goods)
        let rest m g = float (TradeSystem.restStock markets.[m] g)
        let levels = Array.init markets.Length (supplyOf c markets s)
        // 1. Betriebe: Auslastung nach dem knappsten Eingang, Ausstoß in den Versandpuffer.
        for p in plants do
            match tryIndexOf markets p.Port with
            | None -> ()
            | Some m ->
                let x = workFactor state c levels.[m] m p
                let mutable u = 1.0
                match p.Upkeep with
                | Some (good, need) ->
                    let g = int good
                    let used = min need s.[m].[g]
                    s.[m].[g] <- s.[m].[g] - used
                    u <- 0.5 + 0.5 * used / need
                | None ->
                    for good, n in p.Inputs do
                        u <- min u (s.[m].[int good] / (n * max x 1e-9))
                    for good, n in p.Inputs do
                        s.[m].[int good] <- s.[m].[int good] - n * u * x
                for good, n in p.Outputs do
                    pool.[m].[int good] <- pool.[m].[int good] + n * u * x
        // 2. Linien laden den Ausstoß anteilig, dazu den Überschuss über dem Ruhebestand bis zur Sollmenge.
        let opened = ResizeArray()
        let want = markets |> Array.map (fun _ -> Array.zeroCreate<float> goods)
        for line in lines do
            for it in line.Items do
                match tryIndexOf markets it.From, tryIndexOf markets it.To with
                | Some a, Some b when segmentOpen c line it.From it.To ->
                    opened.Add (a, b, int it.Good, it.Amount)
                    want.[a].[int it.Good] <- want.[a].[int it.Good] + it.Amount
                | _ -> ()
        let share =
            Array.init markets.Length (fun m ->
                Array.init goods (fun g -> if want.[m].[g] > 0.0 then min 1.0 (pool.[m].[g] / want.[m].[g]) else 0.0))
        for a, b, g, n in opened do
            let extra = min n (max 0.0 (s.[a].[g] - rest a g) * n / want.[a].[g])
            s.[a].[g] <- s.[a].[g] - extra
            s.[b].[g] <- s.[b].[g] + n * share.[a].[g] + extra
            pool.[a].[g] <- pool.[a].[g] - n * share.[a].[g]
        // 3. Rest des Puffers ins Lager, 4. Bedarf, 5. Hintergrundhandel und Grenzen.
        for m in 0 .. markets.Length - 1 do
            for g in 0 .. goods - 1 do
                s.[m].[g] <- s.[m].[g] + pool.[m].[g]
        for port, wants in demand do
            match tryIndexOf markets port with
            | None -> ()
            | Some m ->
                for good, n in wants do
                    if not (frozen c port good) then
                        let factor = Map.tryFind (port + ":" + string (int good)) c.DemandFactor |> Option.defaultValue 1.0
                        s.[m].[int good] <- max 0.0 (s.[m].[int good] - n * factor)
        for m in 0 .. markets.Length - 1 do
            for g in 0 .. goods - 1 do
                let entry = markets.[m].Entries.[g]
                if not (frozen c markets.[m].SectorId entry.Commodity) then
                    let v = s.[m].[g] + Background * (rest m g - s.[m].[g])
                    s.[m].[g] <- max 0.0 (min (float entry.MaxStock) v)
        // Ganze Einheiten in den Markt, Nachkommastellen in den Zustand.
        for m in 0 .. markets.Length - 1 do
            for g in 0 .. goods - 1 do
                setStock state markets m g s.[m].[g]
        // 6. Zwei Umschläge Not in Kestrel oder Helios führen zum Streik; er endet mit der Not.
        let events = ResizeArray()
        for port in unionPorts do
            match tryIndexOf markets port with
            | None -> ()
            | Some m ->
                let now = supplyOf c markets s m
                state.NotCount.[m] <- if now = Supply.Need then state.NotCount.[m] + 1 else 0
                if state.NotCount.[m] >= 2 && not state.Strike.[m] then
                    state.Strike.[m] <- true
                    events.Add (StrikeBegan m)
                elif state.Strike.[m] && now <> Supply.Need then
                    state.Strike.[m] <- false
                    events.Add (StrikeEnded m)
        state.Turnovers <- state.Turnovers + 1
        state.Clock <- 0.0
        List.ofSeq events

    /// Flugzeit zählt; nach 240 s folgt ein Umschlag.
    let advance (state: EconomyState) c (markets: StationMarket[]) dt =
        state.Clock <- state.Clock + dt
        if state.Clock >= Interval then turnover state c markets else []

    /// Kurzname eines Hafens für die Gründe am Markt und den Hafenfunk.
    let portName sectorId =
        match sectorId with
        | "outer-belt" -> "Kestrel"
        | "slag-refinery" -> "Helios"
        | "frontier-drift" -> "Drift-9"
        | "kepler-yard" -> "Kepler"
        | "aether-relay" -> "Theta"
        | "morgenlicht-bastion" -> "Morgenlicht"
        | "kaltstrom" -> "Raureif"
        | "wracksaum" -> "Letzte Leine"
        | "schleierpass" -> "Graue Wacht"
        | "nordermuend" -> "Kronwerk"
        | "muensterwall" -> "Speicherstiege"
        | other -> other

    /// Lage eines Hafens für die Marktanzeige. Der Grund je Ware nennt die größte Ursache:
    /// eine gesperrte Linie, dann einen Streik oder gedrosselten Betrieb hier, dann einen
    /// gedrosselten Lieferanten an einer Linie, sonst die Rückkehr zum Ruhebestand.
    let report (state: EconomyState) (c: EconomyConditions) (markets: StationMarket[]) market : PortReport =
        let s = stocks state markets
        let sectorId = markets.[market].SectorId
        let levels = Array.init markets.Length (supplyOf c markets s)
        let usageAt m (p: Plant) =
            let x = workFactor state c levels.[m] m p
            match p.Upkeep with
            | Some (good, need) -> x * (0.5 + 0.5 * min 1.0 (s.[m].[int good] / need))
            | None ->
                let u = p.Inputs |> Array.fold (fun u (good, n) -> min u (s.[m].[int good] / (n * max x 1e-9))) 1.0
                x * u
        let percent usage = sprintf " bei %d %%" (int (round (usage * 100.0)))
        let here = plants |> Array.filter (fun p -> p.Port = sectorId)
        let linesHere = lines |> Array.filter (fun l -> Array.contains sectorId l.Path)
        let makes g (p: Plant) = p.Outputs |> Array.exists (fun (good, _) -> int good = g)
        let uses g (p: Plant) =
            p.Inputs |> Array.exists (fun (good, _) -> int good = g)
            || p.Upkeep |> Option.exists (fun (good, _) -> int good = g)
        let reason g =
            let entry = markets.[market].Entries.[g]
            let dev = s.[market].[g] - float (TradeSystem.restStock markets.[market] g)
            if abs dev < 1.0 || frozen c sectorId entry.Commodity then ""
            else
                let short = dev < 0.0
                let arrow = if short then "▲ " else "▼ "
                let blocked =
                    linesHere |> Array.tryFind (fun l ->
                        l.Items |> Array.exists (fun it ->
                            int it.Good = g && not (segmentOpen c l it.From it.To)
                            && (if short then it.To = sectorId else it.From = sectorId)))
                let local = here |> Array.tryFind (fun p -> (if short then makes g p else uses g p) && usageAt market p < 0.95)
                // Ein Lieferant an einer offenen Linie, der diese Ware gedrosselt herstellt.
                let supplier =
                    if not short then None
                    else
                        linesHere |> Array.tryPick (fun l ->
                            l.Items |> Array.tryPick (fun it ->
                                if int it.Good <> g || it.To <> sectorId || not (segmentOpen c l it.From it.To) then None
                                else
                                    match tryIndexOf markets it.From with
                                    | None -> None
                                    | Some m ->
                                        plants |> Array.tryFind (fun p -> p.Port = it.From && makes g p && usageAt m p < 0.95)
                                        |> Option.map (fun p -> m, p)))
                match blocked, local, supplier with
                | Some l, _, _ when l.Name = freighterSix -> arrow + "Frachter Sechs festgesetzt"
                | Some l, _, _ -> arrow + l.Name + " gesperrt"
                | None, Some _, _ when state.Strike.[market] -> arrow + "Streik des Schichtbunds"
                | None, Some p, _ -> arrow + (if short then "" else "Abnehmer ") + p.Name + percent (usageAt market p)
                | None, None, Some (m, _) when state.Strike.[m] -> arrow + "Streik in " + portName markets.[m].SectorId
                | None, None, Some (m, p) -> arrow + p.Name + " " + portName markets.[m].SectorId + percent (usageAt m p)
                | None, None, None -> arrow + (if short then "Lager füllt sich" else "Lager baut ab")
        { Supply = levels.[market]
          Strike = state.Strike.[market]
          Plants = here |> Array.map (fun p -> p.Name, usageAt market p)
          Lines = linesHere |> Array.map (fun l -> l.Name, lineRuns c l)
          Reasons = Array.init markets.[market].Entries.Length reason
          SecondsToTurnover = max 0.0 (Interval - state.Clock)
          Notes = [||]
          Chronicle = [||] }

/// Marktwissen (WIRTSCHAFT_2601AE.md, Abschnitt 10): Fremde Kurse kennt der Spieler von seinem letzten
/// Andocken dort oder vom Kursaushang eines Nachbarhafens. Sonst zeigt er Richtpreise aus den Ruhebeständen.
[<RequireQualifiedAccess>]
module MarketKnowledge =
    let unseen = { Turnover = -1; Stocks = [||]; Via = None }

    let private known (state: EconomyState) port =
        not (isNull (box state.Seen)) && port >= 0 && port < state.Seen.Length && state.Seen.[port].Turnover >= 0

    /// Hält die Bestände des Hafens fest, an dem der Spieler angedockt ist.
    let note (state: EconomyState) (markets: StationMarket[]) port =
        if not (isNull (box state.Seen)) && port >= 0 && port < state.Seen.Length && port < markets.Length then
            state.Seen.[port] <- { Turnover = state.Turnovers; Stocks = markets.[port].Entries |> Array.map (fun e -> e.Stock); Via = None }

    /// Zu Beginn eines Umschlags: die Bestände aller Märkte für den Kursaushang festhalten.
    let snapshot (state: EconomyState) (markets: StationMarket[]) =
        if not (isNull (box state.Board)) && state.Board.Length = markets.Length then
            for m in 0 .. markets.Length - 1 do
                state.Board.[m] <- { Turnover = state.Turnovers; Stocks = markets.[m].Entries |> Array.map (fun e -> e.Stock); Via = None }

    /// Am Kursaushang des Hafens via die Kurse des Nachbarhafens port lesen, wenn sie neuer sind als
    /// das, was der Spieler schon weiß. Ob der Torfrachter fährt, prüft Situations.learn.
    let adopt (state: EconomyState) port via =
        if not (isNull (box state.Seen)) && not (isNull (box state.Board))
           && port >= 0 && port < state.Seen.Length && port < state.Board.Length then
            let posted = state.Board.[port]
            if posted.Turnover >= 0 && posted.Turnover > state.Seen.[port].Turnover then
                state.Seen.[port] <- { posted with Via = Some via }

    /// Umschlag des letzten Andockens; −1, wenn der Spieler dort nie angedockt hat.
    let noted (state: EconomyState) port = if known state port then state.Seen.[port].Turnover else -1

    /// Alter der Kurse in Umschlägen; None, wenn der Spieler dort nie angedockt hat.
    let age (state: EconomyState) port =
        if known state port then Some (max 0 (state.Turnovers - state.Seen.[port].Turnover)) else None

    /// Die Märkte, wie der Spieler sie kennt: der Hafen des Sektors, in dem er ist, mit den echten
    /// Beständen, die anderen nach seinem Marktwissen, unbekannte mit ihren Ruhebeständen. Die anderen
    /// sind Kopien; die echten Märkte bleiben unverändert.
    let view (state: EconomyState) (markets: StationMarket[]) here : StationMarket[] =
        markets |> Array.mapi (fun i market ->
            if i = here then market
            else
                let copy = { market with Entries = Array.copy market.Entries }
                let stocks = if known state i then state.Seen.[i].Stocks else [||]
                for g in 0 .. copy.Entries.Length - 1 do
                    TradeSystem.setStock copy g (if g < stocks.Length then stocks.[g] else TradeSystem.restStock market g)
                copy)

    /// Woher die Kurse eines Hafens stammen, für Routenkarten und Galaxiekarte.
    let label (state: EconomyState) port =
        let source =
            if known state port then
                match state.Seen.[port].Via with
                | Some via when via >= 0 && via < Universe.sectors.Length ->
                    " · Aushang in " + SupplyChains.portName Universe.sectors.[via].Id
                | _ -> ""
            else ""
        match age state port with
        | None -> "Richtpreise · keine Kurse bekannt"
        | Some 0 -> "Kurse von diesem Umschlag" + source
        | Some 1 -> "Kurse vom letzten Umschlag" + source
        | Some n -> sprintf "Kurse von vor %d Umschlägen%s" n source
