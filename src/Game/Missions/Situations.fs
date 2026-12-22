namespace SpaceEngine

// =====================================================================================
//  Situations.fs  -  Lagen der Wirtschaft (WIRTSCHAFT_2601AE.md §7, Stufen 3 und 4)
//
//  Eine Lage kündigt sich als Gerücht im Hafenfunk an. Bei ihrem Beginn ändert sie
//  einmal Lagerbestände, danach gelten ihre Bedingungen einige Umschläge lang. Manche
//  Lagen haben ein Hilfsziel, das sie vorzeitig beendet. Lagen ziehen aus dem eigenen
//  Zufallsstand im EconomyState, nicht aus world.Rng; nach dem Laden kommt dieselbe Lage.
//  Die Wirkungen folgen den Lagen in tools/wirtschaft/entwurf-sim.mjs.
//  Stufe 4: gateHolds nennt je Tor den Grund, aus dem sein Torfrachter wartet (Traffic.hold),
//  chart liefert Zeichen, Angaben und gestrichelte Torverbindungen für die Galaxiekarte.
// =====================================================================================

type SituationScope =
    | Regional = 0
    | Global = 1

/// Hilfsziel einer Lage. Ist es ganz erfüllt, endet die Lage vorzeitig.
type HelpGoal =
    | NoHelp
    /// Netto gelieferte Menge einer Ware (Verkauf minus Rückkauf) je Hafen.
    | Deliver of good: CommodityId * amount: int * ports: string[]
    /// Das Versteck der Räuber oder alle Verstecke im Sektor räumen.
    | ClearHideouts

type SituationKind =
    { Key: string
      Name: string
      /// Kurzform für den Grund am Markt.
      Short: string
      Scope: SituationScope
      /// Umschläge zwischen Gerücht und Beginn.
      Rumour: int
      Duration: int
      /// Orte der Lage. Überfall und Offensive wählen ihren Ort beim Gerücht.
      Ports: string[]
      Help: HelpGoal
      /// Hafen, dessen Dockfigur im Funk spricht.
      Speaker: string }

type SituationEvent =
    /// Streikbeginn und -ende aus dem Umschlag.
    | Labour of EconomyEvent
    | Rumoured of SituationState
    | Began of SituationState
    /// Lage vorbei; true, wenn ein Hilfsziel sie vorzeitig beendet hat.
    | Ended of SituationState * early: bool
    /// Dankprämie eines Hafens (Marktindex) mit Grund.
    | Thanked of market: int * credits: int * reason: string
    /// Ein Versteck der Offensive ist geräumt, es bleiben noch so viele.
    | HideoutCleared of SituationState * left: int

/// Galaxiekarte (Stufe 4): Zeichen je Sektor, gesperrte Torverbindungen und Zeilen der Sektorangaben.
type ChartView =
    { /// Je Sektor: 0 ohne Lage, 1 Gerücht, 2 laufende Lage.
      Marks: int[]
      /// Je Sektor die Zeilen für die Angaben der Karte.
      Notes: string[][]
      /// Torverbindungen, auf denen eine Linie steht, kleinerer Sektorindex zuerst.
      Cuts: (int * int)[]
      /// Je Sektor, woher die Kurse stammen, die der Spieler kennt (MarketKnowledge.label).
      Prices: string[] }

[<RequireQualifiedAccess>]
module Situations =

    /// Wahrscheinlichkeit je Umschlag für ein neues Gerücht, wenn der Platz frei ist. Am 21.12.2026 von 15 %
    /// und 6 % gesenkt: Vorher lief in 45 % aller Umschläge eine Lage (WIRTSCHAFT_2601AE.md §12).
    [<Literal>]
    let RegionalChance = 0.10

    [<Literal>]
    let GlobalChance = 0.04

    /// Dieselbe Lage kommt frühestens so viele Umschläge nach ihrem Ende wieder.
    [<Literal>]
    let Cooldown = 12

    /// Das erste Gerücht kommt nach dem vierten Umschlag; die erste Lage läuft so frühestens im sechsten.
    [<Literal>]
    let FirstRumour = 4

    [<Literal>]
    let Thanks = 80

    [<Literal>]
    let HistoryLength = 6

    // Katalogindex, Teil des Spielstands.
    [<Literal>]
    let Barbaratag = 0
    [<Literal>]
    let MineFever = 1
    [<Literal>]
    let SmelterStrike = 2
    [<Literal>]
    let Raid = 3
    [<Literal>]
    let Offensive = 4
    [<Literal>]
    let OreRush = 5
    [<Literal>]
    let CropFailure = 6
    [<Literal>]
    let Manoeuvre = 7
    [<Literal>]
    let IonStorm = 8
    [<Literal>]
    let TariffAudit = 9

    let private kestrel = "outer-belt"
    let private helios = "slag-refinery"
    let private drift = "frontier-drift"
    let private theta = "aether-relay"
    let private morgen = "morgenlicht-bastion"
    let private raureif = "kaltstrom"
    let private wacht = "schleierpass"

    let private kind key name short scope rumour duration ports help speaker =
        { Key = key; Name = name; Short = short; Scope = scope; Rumour = rumour; Duration = duration
          Ports = ports; Help = help; Speaker = speaker }

    let catalog: SituationKind[] =
        let r, g = SituationScope.Regional, SituationScope.Global
        [| kind "barbaratag" "Barbaratag" "Barbaratag" r 2 2 [| kestrel; helios; raureif |] NoHelp kestrel
           kind "grubenfieber" "Grubenfieber" "Grubenfieber" r 1 4 [| kestrel; raureif |]
               (Deliver (CommodityId.MedSupplies, 10, [| kestrel; raureif |])) kestrel
           kind "huettenstreik" "Streik in der Hütte" "Streik in der Hütte" r 1 3 [| helios |]
               (Deliver (CommodityId.Rations, 12, [| helios |])) helios
           kind "ueberfall" "Überfall" "überfallen" r 1 5 [||] ClearHideouts kestrel
           kind "offensive" "Piratenoffensive" "Piratenoffensive" r 1 4 [||] ClearHideouts kestrel
           kind "erzrausch" "Erzrausch an der Dicken Berta" "Erzrausch" r 1 5 [| kestrel |] NoHelp kestrel
           kind "ernteausfall" "Ernteausfall in den Eisgärten" "Ernteausfall" r 1 4 [| raureif |] NoHelp raureif
           kind "manoever" "AETHER-Flottenmanöver" "Flottenmanöver" r 2 4 [| morgen |] NoHelp morgen
           kind "ionensturm" "Ionensturm" "Ionensturm" g 1 2 [||] NoHelp theta
           kind "fernlinie" "Fernlinie gesperrt" "Fernlinie gesperrt" g 1 4 [||] NoHelp drift |]

    let private sectorIndex id = Universe.sectors |> Array.findIndex (fun s -> s.Id = id)
    let private marketOf (markets: StationMarket[]) id = markets |> Array.tryFindIndex (fun m -> m.SectorId = id)
    let private bits (mask: int) =
        let mutable n = 0
        for i in 0 .. 30 do
            if mask &&& (1 <<< i) <> 0 then n <- n + 1
        n

    /// Räuber liegen nur in Sektoren ab Gefahrenstufe 2, nie in den AETHER-Sperrzonen Morgenlicht und Nordermünd.
    let private pirateGround sector =
        Universe.sectors.[sector].DangerLevel >= 2 && Universe.sectors.[sector].Id <> morgen
        && Universe.sectors.[sector].Id <> "nordermuend"
        && Universe.sectors.[sector].Id <> "muensterwall"
        && (Marauders.sites sector).Length > 0

    /// Verstecke am Weg einer Linie, aus denen ein Überfall kommen kann.
    let raidHideouts lineIndex =
        [| for id in SupplyChains.lines.[lineIndex].Path do
               let sector = sectorIndex id
               if pirateGround sector then
                   for i in 0 .. (Marauders.sites sector).Length - 1 -> sector, i |]

    /// Frachter Sechs gehört zur Geschichte und wird nicht überfallen.
    let raidLines =
        SupplyChains.lines |> Array.indexed
        |> Array.filter (fun (i, line) -> line.Name <> SupplyChains.freighterSix && (raidHideouts i).Length > 0)
        |> Array.map fst

    let offensiveSectors =
        Universe.sectors |> Array.indexed
        |> Array.filter (fun (i, s) -> s.DangerLevel >= 3 && pirateGround i)
        |> Array.map fst

    let running (s: SituationState) = s.Rumour = 0

    /// Dauerwirkung im u-ten Umschlag einer laufenden Lage (u ab 1).
    let private effect (s: SituationState) (u: int) (c: EconomyConditions) =
        let demand port goods factor c =
            goods |> Array.fold (fun c good -> SupplyChains.scaleDemand port good factor c) c
        match s.Kind with
        | Barbaratag ->
            let c =
                [| kestrel; helios; raureif |] |> Array.fold (fun c port ->
                    c |> demand port [| CommodityId.ConsumerGoods |] 3.0 |> demand port [| CommodityId.Rations |] 2.0) c
            if u = 1 then
                c |> SupplyChains.scalePlantKind kestrel PlantKind.Mine 0.0 |> SupplyChains.scalePlantKind raureif PlantKind.Mine 0.0
            else c
        | MineFever -> c |> demand kestrel [| CommodityId.MedSupplies |] 3.0 |> demand raureif [| CommodityId.MedSupplies |] 3.0
        | SmelterStrike -> SupplyChains.scalePlantKind helios PlantKind.Hut 0.0 c
        | Raid -> SupplyChains.blockLine SupplyChains.lines.[s.Target].Name c
        | Offensive -> SupplyChains.blockSector Universe.sectors.[s.Target].Id c
        | OreRush ->
            c |> SupplyChains.scalePlantKind kestrel PlantKind.Mine 2.0
            |> demand kestrel [| CommodityId.Rations |] 1.5 |> demand kestrel [| CommodityId.ConsumerGoods |] 2.0
        | CropFailure -> SupplyChains.scalePlant raureif "Eisgärten" 0.25 c
        | Manoeuvre ->
            demand morgen [| CommodityId.FuelCells; CommodityId.PlasmaCores; CommodityId.Rations; CommodityId.MedSupplies
                             CommodityId.SpareParts; CommodityId.Electronics; CommodityId.Munitions |] 3.0 c
        | IonStorm ->
            Universe.sectors |> Array.filter (fun sector -> sector.DangerLevel >= 3)
            |> Array.fold (fun c sector -> SupplyChains.blockSector sector.Id c) c
        | TariffAudit -> SupplyChains.scalePlantKind drift PlantKind.Import 0.0 c
        | _ -> c

    /// Sofortwirkung beim Beginn: Hafen, Ware und Faktor auf den Bestand.
    let private startEffect (s: SituationState) : (string * CommodityId * float)[] =
        match s.Kind with
        | Barbaratag ->
            [| for port in [| kestrel; helios; raureif |] do
                   for good in [| CommodityId.ConsumerGoods; CommodityId.Rations |] -> port, good, 0.5 |]
        | MineFever -> [| kestrel, CommodityId.MedSupplies, 0.4; raureif, CommodityId.MedSupplies, 0.4 |]
        | IonStorm -> [| for sector in Universe.sectors -> sector.Id, CommodityId.FuelCells, 0.7 |]
        | TariffAudit ->
            [| for sector in Universe.sectors do
                   for good in [| CommodityId.MedSupplies; CommodityId.ConsumerGoods |] -> sector.Id, good, 0.65 |]
        | _ -> [||]

    /// Bedingungen des nächsten Umschlags: die Blockade und alle laufenden Lagen.
    let conditions (state: EconomyState) blockaded =
        state.Situations |> Array.filter running
        |> Array.fold (fun c s -> effect s (s.Elapsed + 1) c) (SupplyChains.conditions blockaded)

    /// Berührt die Lage diese Ware in diesem Hafen: über Bedarf, Betriebe, Sofortwirkung oder gesperrte Linien.
    let private touches (s: SituationState) sectorId (good: CommodityId) =
        let c = effect s (s.Elapsed + 1) SupplyChains.calm
        let has (items: (CommodityId * float)[]) = items |> Array.exists (fun (g, _) -> g = good)
        c.DemandFactor.ContainsKey (sectorId + ":" + string (int good))
        || SupplyChains.plants |> Array.exists (fun p ->
               p.Port = sectorId
               && (c.PlantFactor.ContainsKey (p.Port + ":" + p.Name) || c.PlantFactor.ContainsKey (p.Port + ":" + string (int p.Kind)))
               && (has p.Inputs || has p.Outputs))
        || startEffect s |> Array.exists (fun (port, g, _) -> port = sectorId && g = good)
        || SupplyChains.lines |> Array.exists (fun line ->
               line.Items |> Array.exists (fun it ->
                   it.Good = good && (it.From = sectorId || it.To = sectorId)
                   && not (SupplyChains.segmentOpen c line it.From it.To)))

    let private touchesPort (s: SituationState) sectorId =
        TradeSystem.commodities |> Array.exists (fun good -> touches s sectorId good.Id)

    // ------------------------------------------------------------------ Texte

    let private listing (names: string[]) =
        match names.Length with
        | 0 -> ""
        | 1 -> names.[0]
        | n -> String.concat ", " names.[0 .. n - 2] + " und " + names.[n - 1]

    let private hideoutName (s: SituationState) = (Marauders.sites s.Sector).[s.Hideout].Name

    /// Titel einer Lage mit Variante.
    let title (s: SituationState) =
        match s.Kind with
        | Raid -> "Überfall auf die " + SupplyChains.lines.[s.Target].Name
        | Offensive -> "Piratenoffensive in " + SupplyChains.portName Universe.sectors.[s.Target].Id
        | k -> catalog.[k].Name

    /// Grund am Markt.
    let label (s: SituationState) =
        match s.Kind with
        | Raid -> SupplyChains.lines.[s.Target].Name + " überfallen"
        | k -> catalog.[k].Short

    let private where (s: SituationState) =
        let kind = catalog.[s.Kind]
        if kind.Scope = SituationScope.Global then " · überall"
        elif kind.Ports.Length = 0 then ""
        else " in " + listing (kind.Ports |> Array.map SupplyChains.portName)

    let private turnovers n = if n = 1 then "1 Umschlag" else sprintf "%d Umschlägen" n

    /// Offenes Hilfsziel einer laufenden Lage.
    let goal (s: SituationState) =
        match catalog.[s.Kind].Help, s.Kind with
        | Deliver (good, amount, ports), _ ->
            let name = TradeSystem.commodities.[int good].Name
            let parts = ports |> Array.mapi (fun i port -> sprintf "%d/%d nach %s" s.Progress.[i] amount (SupplyChains.portName port))
            Some (sprintf "%s liefern: %s · je Hafen %d CR Dankprämie" name (String.concat ", " parts) Thanks)
        | ClearHideouts, Raid ->
            Some (sprintf "Versteck %s in %s räumen · %d CR Dankprämie" (hideoutName s)
                      (SupplyChains.portName Universe.sectors.[s.Sector].Id) Thanks)
        | ClearHideouts, _ ->
            let total = (Marauders.sites s.Target).Length
            Some (sprintf "Alle Verstecke in %s räumen: %d/%d · %d CR Dankprämie"
                      (SupplyChains.portName Universe.sectors.[s.Target].Id) (bits s.Cleared) total Thanks)
        | NoHelp, _ -> None

    /// Kopfzeile eines Gerüchts oder einer laufenden Lage.
    let private headline (s: SituationState) =
        if s.Rumour > 0 then sprintf "Gerücht · %s%s · beginnt in %s" (title s) (where s) (turnovers s.Rumour)
        else
            let left = catalog.[s.Kind].Duration - s.Elapsed
            sprintf "Lage · %s%s · noch %s" (title s) (where s) (if left = 1 then "1 Umschlag" else sprintf "%d Umschläge" left)

    /// Zeilen für die Hafenlage am Dock.
    let notes (state: EconomyState) =
        [| for s in state.Situations do
               yield headline s
               if running s then
                   match goal s with
                   | Some text -> yield "Hilfsziel · " + text
                   | None -> () |]

    // ------------------------------------------------------------------ Im Raum und auf der Karte (Stufe 4)

    /// Linien, die zwischen zwei Nachbarsektoren durch dasselbe Tor fahren. Frachter Sechs hat sein
    /// eigenes Schiff aus der Geschichte und zählt hier nicht.
    let gateLines a b =
        SupplyChains.lines |> Array.filter (fun line ->
            line.Name <> SupplyChains.freighterSix
            && line.Path |> Array.pairwise |> Array.exists (fun (x, y) -> (x = a && y = b) || (x = b && y = a)))

    /// Laufende Lagen, die zwischen den Sektoren a und b eine Linie sperren, mit den gesperrten Linien.
    let private cutsBetween (state: EconomyState) a b =
        let lines = gateLines a b
        [| for s in state.Situations do
               if running s then
                   let c = effect s (s.Elapsed + 1) SupplyChains.calm
                   let stopped = lines |> Array.filter (fun line -> not (SupplyChains.segmentOpen c line a b))
                   if stopped.Length > 0 then yield s, stopped |]

    /// Posten stehender Linien mit dem Titel der Lage, die sie anhält, für die Linienfracht der
    /// Frachtbörse. Frachter Sechs gehört zur Geschichte und fehlt.
    let stoppedItems (state: EconomyState) =
        [| for s in state.Situations do
               if running s then
                   let c = effect s (s.Elapsed + 1) SupplyChains.calm
                   for line in SupplyChains.lines do
                       if line.Name <> SupplyChains.freighterSix then
                           for it in line.Items do
                               if not (SupplyChains.segmentOpen c line it.From it.To) then yield line, it, title s |]
        |> Array.distinctBy (fun (line, it, _) -> line.Name, it.From, it.To, it.Good)

    let private stoppedNames cuts =
        cuts |> Array.collect (fun (_, lines: FreightLine[]) -> lines |> Array.map (fun l -> l.Name)) |> Array.distinct

    /// Je Tor des Sektors der Grund, aus dem sein Torfrachter wartet, etwa „Erzlinie · Überfall auf die
    /// Erzlinie“. Leer, solange er fährt. Gerüchte halten keinen Frachter an.
    let gateHolds (state: EconomyState) sector =
        let here = Universe.sectors.[sector]
        here.Gates |> Array.map (fun gate ->
            match cutsBetween state here.Id gate.TargetSectorId with
            | [||] -> ""
            | cuts -> listing (stoppedNames cuts) + " · " + listing (cuts |> Array.map (fst >> title)))

    /// Sektoren, die auf der Karte das Zeichen einer Lage tragen.
    let private chartSectors (s: SituationState) =
        match s.Kind with
        | Raid -> [| s.Sector |]
        | Offensive -> [| s.Target |]
        | IonStorm ->
            Universe.sectors |> Array.indexed |> Array.filter (fun (_, x) -> x.DangerLevel >= 3) |> Array.map fst
        | TariffAudit -> [| sectorIndex drift |]
        | k -> catalog.[k].Ports |> Array.map sectorIndex

    /// Lagen, Gerüchte und stehende Linien für die Galaxiekarte. Globale Lagen stehen in den Angaben
    /// jedes Sektors, ihr Zeichen nur dort, wo sie wirken.
    let chart (state: EconomyState) : ChartView =
        let count = Universe.sectors.Length
        let marks = Array.zeroCreate<int> count
        let notes = Array.init count (fun _ -> ResizeArray<string>())
        for s in state.Situations do
            let at = chartSectors s
            for i in at do
                marks.[i] <- max marks.[i] (if running s then 2 else 1)
            for i in 0 .. count - 1 do
                let here = Array.contains i at
                if here || catalog.[s.Kind].Scope = SituationScope.Global then
                    notes.[i].Add (headline s)
                    match goal s with
                    | Some text when here && running s -> notes.[i].Add ("Hilfsziel · " + text)
                    | _ -> ()
        let cuts =
            [| for a in 0 .. count - 1 do
                   for gate in Universe.sectors.[a].Gates do
                       match Universe.sectors |> Array.tryFindIndex (fun x -> x.Id = gate.TargetSectorId) with
                       | Some b when (cutsBetween state Universe.sectors.[a].Id gate.TargetSectorId).Length > 0 ->
                           yield min a b, max a b
                       | _ -> () |]
            |> Array.distinct
        for a, b in cuts do
            for here, there in [ a, b; b, a ] do
                let names = stoppedNames (cutsBetween state Universe.sectors.[here].Id Universe.sectors.[there].Id)
                notes.[here].Add (sprintf "Tor nach %s · %s %s" (SupplyChains.portName Universe.sectors.[there].Id)
                                      (listing names) (if names.Length = 1 then "steht" else "stehen"))
        { Marks = marks; Notes = notes |> Array.map (fun l -> l.ToArray()); Cuts = cuts
          Prices = Array.init count (MarketKnowledge.label state) }

    // ------------------------------------------------------------------ Marktwissen

    /// Häfen, deren Kurse eine laufende Lage bewegt: wo ihr Zeichen steht und an beiden Enden jeder
    /// Linie, die sie anhält.
    let private touched (s: SituationState) =
        let c = effect s (s.Elapsed + 1) SupplyChains.calm
        let ends =
            [| for line in SupplyChains.lines do
                   if line.Name <> SupplyChains.freighterSix then
                       for it in line.Items do
                           if not (SupplyChains.segmentOpen c line it.From it.To) then
                               yield sectorIndex it.From
                               yield sectorIndex it.To |]
        Array.append (chartSectors s) ends |> Array.distinct

    /// Laufende Lagen an einem Hafen, die in den Kursen des Spielers noch fehlen: begonnen nach dem
    /// Umschlag, aus dem seine Kurse stammen, oder jede, wenn er keine kennt. Vom Hafenfunk weiß er,
    /// dass sie laufen, die Kurse kennt er nicht.
    let newsAt (state: EconomyState) port =
        let noted = MarketKnowledge.noted state port
        let since =
            if noted < 0 then "Lage dort: "
            else
                match state.Seen.[port].Via with
                | Some _ -> "Seit dem Aushang: "
                | None -> "Seit deinem Besuch: "
        [| for s in state.Situations do
               if running s && Array.contains port (touched s) && state.Turnovers - s.Elapsed > noted then
                   yield since + title s |]

    /// Am Dock: die Kurse des eigenen Hafens festhalten und am Kursaushang die der Nachbarhäfen lesen.
    /// Die Torfrachter bringen sie mit, Stand vom Beginn des letzten Umschlags. Wartet ein Torfrachter,
    /// weil eine Lage eine Linie durch sein Tor anhält, bringt er keine neuen Kurse.
    let learn (state: EconomyState) (markets: StationMarket[]) port =
        MarketKnowledge.note state markets port
        if port >= 0 && port < Universe.sectors.Length then
            let here = Universe.sectors.[port].Id
            for next in TradeRoutes.neighbors port do
                if (cutsBetween state here Universe.sectors.[next].Id).Length = 0 then
                    MarketKnowledge.adopt state next port

    let private voice sectorId =
        match sectorId with
        | "outer-belt" -> "Voss · Kestrel"
        | "slag-refinery" -> "Orlov · Helios"
        | "frontier-drift" -> "Kipper · Drift-9"
        | "kepler-yard" -> "Werftfunk Kepler"
        | "aether-relay" -> "Lind · Theta"
        | "morgenlicht-bastion" -> "Flottenleitung Herrfort"
        | "kaltstrom" -> "Tamm · Raureif"
        | "wracksaum" -> "Karst · Letzte Leine"
        | "schleierpass" -> "Aders · Graue Wacht"
        | "nordermuend" -> "Hauptkontor Kronwerk"
        | "muensterwall" -> "Kanalhafen Speicherstiege"
        | other -> other

    let private speaker (s: SituationState) =
        match s.Kind with
        | Raid -> Universe.sectors.[s.Sector].Id
        | Offensive -> Universe.sectors.[s.Target].Id
        | k -> catalog.[k].Speaker

    let private rumourText (s: SituationState) =
        match s.Kind with
        | Barbaratag -> "»Bald ist Barbaratag. Dann ruht die Schicht, und die Läden in Kestrel, Helios und Raureif brauchen Nachschub.«"
        | MineFever -> "»In Gütsel und Eissen husten sie seit gestern. Wird das Fieber, brauchen wir Med-Module.«"
        | SmelterStrike -> "»Der Schichtbund trifft sich heute Nacht in der Kantine. Wenn keiner Rationen bringt, steht morgen die Hütte.«"
        | Raid ->
            sprintf "»Frachter der %s melden kalte Antriebe bei %s. Da liegt jemand auf der Lauer.«"
                SupplyChains.lines.[s.Target].Name (hideoutName s)
        | Offensive -> "»In allen Verstecken hier laufen Antriebe warm. Das wird eine Offensive.«"
        | OreRush -> "»An der Dicken Berta hat jemand eine reiche Ader angebohrt. Morgen kommen die Schürfer.«"
        | CropFailure -> "»Pumpe drei klingt nicht gut. Fällt der Kühlkreis aus, frieren uns die Eisgärten ein.«"
        | Manoeuvre -> "»AETHER zieht vor Herrfort Schiffe zusammen. Für das Manöver bestellen wir Nachschub in jeder Menge.«"
        | IonStorm -> "»Das Relais misst einen Teilchenschauer. Bald erreicht er die tiefen Sektoren.«"
        | TariffAudit -> "»AETHER kündigt an der Fernlinie eine Tarifprüfung an. Die Leute kaufen schon Medizin auf Vorrat.«"
        | _ -> ""

    /// Hilfsziel als kurzer Auftrag im Funk.
    let private order (s: SituationState) =
        let port sector = SupplyChains.portName Universe.sectors.[sector].Id
        match catalog.[s.Kind].Help, s.Kind with
        | Deliver (good, amount, ports), _ ->
            let each = if ports.Length > 1 then "je " else ""
            Some (sprintf "%s%d %s nach %s" each amount TradeSystem.commodities.[int good].Name
                      (listing (ports |> Array.map SupplyChains.portName)))
        | ClearHideouts, Raid -> Some (sprintf "das Versteck %s in %s räumen" (hideoutName s) (port s.Sector))
        | ClearHideouts, _ -> Some (sprintf "alle %d Verstecke in %s räumen" (Marauders.sites s.Target).Length (port s.Target))
        | NoHelp, _ -> None

    let private endText (s: SituationState) early =
        let line () = SupplyChains.lines.[s.Target].Name
        let port () = SupplyChains.portName Universe.sectors.[s.Target].Id
        match s.Kind, early with
        | Barbaratag, _ -> "Der Barbaratag ist vorbei. Die Schicht fährt wieder an."
        | MineFever, true -> "Das Fieber ist eingedämmt. Danke für die Medizin."
        | MineFever, false -> "Das Grubenfieber klingt ab."
        | SmelterStrike, true -> "Die Kantine ist voll, die Hütte arbeitet wieder. Danke."
        | SmelterStrike, false -> "Der Schichtbund hat sich geeinigt. Die Hütte arbeitet wieder."
        | Raid, true -> sprintf "Das Versteck ist geräumt, die %s fährt wieder. Danke." (line ())
        | Raid, false -> sprintf "Die Räuber sind weitergezogen. Die %s fährt wieder." (line ())
        | Offensive, true -> sprintf "Alle Verstecke sind geräumt. Die Linien durch %s fahren wieder. Danke." (port ())
        | Offensive, false -> sprintf "Die Rotten ziehen ab. Die Linien durch %s fahren wieder." (port ())
        | OreRush, _ -> "Die Ader an der Dicken Berta ist erschöpft. Die Schürfer ziehen weiter."
        | CropFailure, _ -> "Pumpe drei läuft wieder. Die Eisgärten erholen sich."
        | Manoeuvre, _ -> "Das Manöver ist beendet. Die Flotte zieht ab."
        | IonStorm, _ -> "Der Ionensturm ist abgezogen. Die Linien fahren wieder."
        | TariffAudit, _ -> "Die Tarifprüfung ist beendet. Der Freihafen-Import läuft wieder."
        | _ -> title s + " ist vorbei."

    let private beginText (s: SituationState) =
        let help = match order s with Some text -> sprintf " Hilfsziel: %s, %d CR Dankprämie." text Thanks | None -> ""
        let body =
            match s.Kind with
            | Barbaratag -> "Kestrel, Helios und Raureif feiern. Konsumgüter und Rationen gehen weg, im ersten Umschlag ruht die Förderung."
            | MineFever -> "Grubenfieber in Kestrel und Raureif. Medizin wird knapp, ohne Hilfe droht in Kestrel ein Streik."
            | SmelterStrike -> "Die Hütte in Helios steht. Treibstoff, Stahl und Plasma bleiben aus."
            | Raid -> sprintf "Die %s steht." SupplyChains.lines.[s.Target].Name
            | Offensive -> sprintf "Alle Linien durch %s stehen." (SupplyChains.portName Universe.sectors.[s.Target].Id)
            | OreRush -> "Kestrel fördert doppelt so viel Erz. Die Schürfer brauchen Rationen und Konsumgüter."
            | CropFailure -> "Die Eisgärten in Raureif liefern nur ein Viertel. Rationen und Sauerstoff werden knapp."
            | Manoeuvre -> "Morgenlicht braucht dreimal so viel Treibstoff, Plasma, Rationen, Medizin, Ersatzteile, Elektronik und Munition."
            | IonStorm -> "Linien durch Sektoren ab Gefahrenstufe 3 stehen. Treibstoff wird gehortet."
            | TariffAudit -> "Der Freihafen-Import in Drift-9 steht. Medizin und Konsumgüter werden gehamstert."
            | _ -> ""
        body + help

    /// Hafenfunk zu einem Ereignis: Rufzeichen, Text und ob AETHER spricht.
    let radio (event: SituationEvent) : (string * string * bool) option =
        let say (s: SituationState) text =
            let port = speaker s
            Some (voice port, text, (port = morgen))
        match event with
        | Rumoured s -> say s ("Gerücht · " + rumourText s)
        | Began s -> say s (title s + " · " + beginText s)
        | Ended (s, early) -> say s (endText s early)
        | HideoutCleared (s, left) ->
            say s (sprintf "Ein Versteck weniger. Noch %d, dann fahren die Linien wieder." left)
        | Thanked (market, credits, reason) ->
            let port = Universe.sectors.[market].Id
            Some (voice port, sprintf "Dankprämie %d CR · %s" credits reason, (port = morgen))
        | Labour _ -> None

    // ------------------------------------------------------------------ Ablauf

    /// Park-Miller-Generator; alle Zwischenwerte bleiben unter 2^53 und rechnen in .NET und JS gleich.
    let private next (state: EconomyState) =
        let seed = float state.Seed * 48271.0 % 2147483647.0
        state.Seed <- int seed
        seed / 2147483647.0

    let private pick (state: EconomyState) n = min (n - 1) (int (next state * float n))

    let private remember (state: EconomyState) text =
        state.Chronicle <- Array.append [| sprintf "U%d · %s" state.Turnovers text |] state.Chronicle |> Array.truncate HistoryLength

    let private occupied (state: EconomyState) scope =
        state.Situations |> Array.exists (fun s -> catalog.[s.Kind].Scope = scope)

    /// Ein Gerücht der Lage k mit Ort aus dem Zufallsstand; öffentlich für Tests und Werkzeuge.
    let prepare (state: EconomyState) (k: int) : SituationState =
        let target, sector, hideout =
            match k with
            | Raid ->
                let line = raidLines.[pick state raidLines.Length]
                let spots = raidHideouts line
                let sector, hideout = spots.[pick state spots.Length]
                line, sector, hideout
            | Offensive ->
                let sector = offensiveSectors.[pick state offensiveSectors.Length]
                sector, -1, -1
            | _ -> -1, -1, -1
        { Kind = k; Target = target; Sector = sector; Hideout = hideout
          Rumour = catalog.[k].Rumour; Elapsed = 0
          Progress = (match catalog.[k].Help with Deliver (_, _, ports) -> Array.zeroCreate ports.Length | _ -> [||])
          Cleared = 0; Paid = 0 }

    /// Nach jedem Umschlag: Ist der Platz der Reichweite frei, beginnt mit der Wahrscheinlichkeit ein Gerücht.
    let private roll (state: EconomyState) scope chance =
        if state.Turnovers < FirstRumour || occupied state scope then None
        else
            let draw = next state
            let choices =
                catalog |> Array.indexed
                |> Array.filter (fun (k, kind) -> kind.Scope = scope && state.Turnovers - state.LastEnded.[k] >= Cooldown)
                |> Array.map fst
            if draw >= chance || choices.Length = 0 then None
            else Some (prepare state choices.[pick state choices.Length])

    let private start (state: EconomyState) blockaded (markets: StationMarket[]) (s: SituationState) =
        for port, good, factor in startEffect s do
            // Solange die Blockade steht, berührt keine Lage die Medizin in Helios.
            if not (blockaded && port = helios && good = CommodityId.MedSupplies) then
                match marketOf markets port with
                | Some m -> SupplyChains.scaleStock state markets m (int good) factor
                | None -> ()

    let private finish (state: EconomyState) (s: SituationState) early (events: ResizeArray<SituationEvent>) =
        state.Situations <- state.Situations |> Array.filter (fun x -> x.Kind <> s.Kind)
        state.LastEnded.[s.Kind] <- state.Turnovers
        remember state (title s + (if early then " vorzeitig beendet" else " vorbei"))
        events.Add (Ended (s, early))

    let private pay (state: EconomyState) (s: SituationState) market reason (events: ResizeArray<SituationEvent>) =
        let bit = 1 <<< market
        if s.Paid &&& bit = 0 then
            s.Paid <- s.Paid ||| bit
            remember state (sprintf "Dankprämie %s %d CR" (SupplyChains.portName Universe.sectors.[market].Id) Thanks)
            events.Add (Thanked (market, Thanks, reason))

    /// Ein Umschlag mit Lagen: Wirtschaft rechnen, Lagen weiterzählen, Gerüchte beginnen lassen und,
    /// wenn spontaneous gilt, neu würfeln. Tests spielen Lagen ohne Würfe nach.
    let step (state: EconomyState) blockaded (markets: StationMarket[]) spontaneous : SituationEvent list =
        let events = ResizeArray<SituationEvent>()
        MarketKnowledge.snapshot state markets
        for e in SupplyChains.turnover state (conditions state blockaded) markets do events.Add (Labour e)
        for s in state.Situations do
            if running s then
                s.Elapsed <- s.Elapsed + 1
                if s.Elapsed >= catalog.[s.Kind].Duration then finish state s false events
            else
                s.Rumour <- s.Rumour - 1
                if s.Rumour = 0 then
                    start state blockaded markets s
                    remember state (title s + " beginnt")
                    events.Add (Began s)
        if spontaneous then
            for scope, chance in [ SituationScope.Regional, RegionalChance; SituationScope.Global, GlobalChance ] do
                match roll state scope chance with
                | Some s ->
                    state.Situations <- Array.append state.Situations [| s |]
                    remember state ("Gerücht: " + title s)
                    events.Add (Rumoured s)
                | None -> ()
        let after = conditions state blockaded
        for m in 0 .. markets.Length - 1 do
            state.SupplyLevels.[m] <- int (SupplyChains.supply state after markets m)
        List.ofSeq events

    /// Ein Umschlag im Spiel, bei jedem Sprung und nach 240 s Flugzeit.
    let turnover (state: EconomyState) blockaded (markets: StationMarket[]) = step state blockaded markets true

    /// Flugzeit zählt; nach 240 s folgt ein Umschlag mit Lagen.
    let advance (state: EconomyState) blockaded (markets: StationMarket[]) dt =
        state.Clock <- state.Clock + dt
        if state.Clock >= SupplyChains.Interval then turnover state blockaded markets else []

    /// Der Spieler hat in einem Hafen eine Ware verkauft (amount > 0) oder gekauft (amount < 0).
    /// Zählt Hilfsziele und zahlt die Dankprämie, wenn die Lieferung den Hafen aus Knapp oder Not holt.
    let delivered (state: EconomyState) blockaded (markets: StationMarket[]) market (good: CommodityId) (amount: int) =
        let events = ResizeArray<SituationEvent>()
        let sectorId = markets.[market].SectorId
        // Ist hier ein Hilfsziel für diese Ware offen, zahlt nur das Hilfsziel: vier Med-Module
        // gegen das Fieber sollen nicht schon die Prämie für zehn bringen.
        let goalOpen =
            state.Situations |> Array.exists (fun s ->
                running s
                && match catalog.[s.Kind].Help with
                   | Deliver (g, need, ports) ->
                       g = good && (match Array.tryFindIndex ((=) sectorId) ports with Some i -> s.Progress.[i] < need | None -> false)
                   | _ -> false)
        for s in state.Situations |> Array.filter running do
            match catalog.[s.Kind].Help with
            | Deliver (g, need, ports) when g = good ->
                match Array.tryFindIndex ((=) sectorId) ports with
                | Some i when s.Progress.[i] < need ->
                    s.Progress.[i] <- max 0 (s.Progress.[i] + amount)
                    if s.Progress.[i] >= need then
                        s.Progress.[i] <- need
                        pay state s market (sprintf "%s · %d %s geliefert" (title s) need TradeSystem.commodities.[int good].Name) events
                        if s.Progress |> Array.forall (fun p -> p >= need) then finish state s true events
                | _ -> ()
            | _ -> ()
        if amount > 0 && not goalOpen then
            let before = state.SupplyLevels.[market]
            let now = int (SupplyChains.supply state (conditions state blockaded) markets market)
            if now < before then
                state.SupplyLevels.[market] <- now
                match state.Situations |> Array.tryFind (fun s -> running s && s.Paid &&& (1 <<< market) = 0 && touchesPort s sectorId) with
                | Some s ->
                    let from = if before = int Supply.Need then "der Not" else "der Knappheit"
                    pay state s market (sprintf "%s aus %s geholt" (SupplyChains.portName sectorId) from) events
                | None -> ()
        List.ofSeq events

    /// Ist dieses Versteck Ziel einer laufenden Lage?
    let isTarget (state: EconomyState) sector index =
        state.Situations |> Array.exists (fun s ->
            running s
            && ((s.Kind = Raid && s.Sector = sector && s.Hideout = index)
                || (s.Kind = Offensive && s.Target = sector && s.Cleared &&& (1 <<< index) = 0)))

    /// Ein Versteck ist geräumt. Beim Überfall endet die Lage, bei der Offensive mit dem letzten Versteck.
    let hideoutCleared (state: EconomyState) sector index =
        let events = ResizeArray<SituationEvent>()
        for s in state.Situations |> Array.filter running do
            if s.Kind = Raid && s.Sector = sector && s.Hideout = index then
                s.Cleared <- 1
                pay state s sector (title s + " · Versteck geräumt") events
                finish state s true events
            elif s.Kind = Offensive && s.Target = sector && s.Cleared &&& (1 <<< index) = 0 then
                s.Cleared <- s.Cleared ||| (1 <<< index)
                let left = (Marauders.sites sector).Length - bits s.Cleared
                if left <= 0 then
                    pay state s sector (title s + " · alle Verstecke geräumt") events
                    finish state s true events
                else events.Add (HideoutCleared (s, left))
        List.ofSeq events

    /// Hafenlage für den Markt: Gründe aus Lagen vor allen anderen, dazu Gerüchte, Hilfsziele und Chronik.
    let report (state: EconomyState) blockaded (markets: StationMarket[]) market : PortReport =
        let r = SupplyChains.report state (conditions state blockaded) markets market
        let sectorId = markets.[market].SectorId
        let live = state.Situations |> Array.filter running
        let reasons =
            r.Reasons |> Array.mapi (fun g reason ->
                if reason = "" then reason
                else
                    match live |> Array.tryFind (fun s -> touches s sectorId (enum<CommodityId> g)) with
                    | Some s -> reason.Substring (0, 2) + label s
                    | None -> reason)
        { r with Reasons = reasons; Notes = notes state; Chronicle = state.Chronicle }

    // ------------------------------------------------------------------ Spielstand

    let private missing (v: obj) = isNull v

    /// Stände aus Stufe 2 kennen noch keine Lagen; ältere 9-Sektor-Stände werden auf 10 Sektoren erweitert.
    let upgrade (state: EconomyState) : EconomyState =
        let count = Universe.sectors.Length
        let goods = TradeSystem.commodities.Length
        let baseState =
            if missing (box state.Seed) || missing (box state.Situations) || missing (box state.LastEnded)
               || missing (box state.SupplyLevels) || missing (box state.Chronicle) || missing (box state.Seen)
               || missing (box state.Board) then
                { state with
                    Seed = (if missing (box state.Seed) then 20261221 else state.Seed)
                    Situations = (if missing (box state.Situations) then [||] else state.Situations)
                    LastEnded = (if missing (box state.LastEnded) then Array.create catalog.Length -1000 else state.LastEnded)
                    SupplyLevels = (if missing (box state.SupplyLevels) then Array.zeroCreate count else state.SupplyLevels)
                    Chronicle = (if missing (box state.Chronicle) then [||] else state.Chronicle)
                    Seen = (if missing (box state.Seen) then Array.init count (fun _ -> MarketKnowledge.unseen) else state.Seen)
                    Board = (if missing (box state.Board) then Array.init count (fun _ -> MarketKnowledge.unseen) else state.Board) }
            else state
        // Ein Stand aus der Zeit vor einem neuen Sektor hat alle Felder gleich kurz: nur den füllen. Ungleich
        // lange Felder sind beschädigt und bleiben so, damit valid sie ablehnt.
        let lengths =
            if isNull (box baseState.Fractions) || isNull (box baseState.NotCount)
               || isNull (box baseState.Strike) || isNull (box baseState.SupplyLevels) then [||]
            else [| baseState.Fractions.Length; baseState.NotCount.Length; baseState.Strike.Length; baseState.SupplyLevels.Length |]
        // Marktwissen eines neuen Sektors ist leer; ein zu langes Feld bleibt, damit valid es ablehnt.
        let padSeen (a: MarketNote[]) =
            if isNull (box a) || a.Length >= count then a
            else Array.init count (fun i -> if i < a.Length then a.[i] else MarketKnowledge.unseen)
        if lengths.Length = 4 && lengths.[0] < count && lengths |> Array.forall (fun l -> l = lengths.[0]) then
            let padRows (rows: float[][]) =
                Array.init count (fun i -> if i < rows.Length then rows.[i] else Array.zeroCreate goods)
            let padInt (a: int[]) =
                Array.init count (fun i -> if i < a.Length then a.[i] else 0)
            let padBool (a: bool[]) =
                Array.init count (fun i -> if i < a.Length then a.[i] else false)
            { baseState with
                Fractions = padRows baseState.Fractions
                NotCount = padInt baseState.NotCount
                Strike = padBool baseState.Strike
                SupplyLevels = padInt baseState.SupplyLevels
                Seen = padSeen baseState.Seen
                Board = padSeen baseState.Board }
        else baseState

    let private integer (v: int) = not (isNull (box v)) && float v = floor (float v)

    let private validSituation (s: SituationState) =
        not (isNull (box s)) && integer s.Kind && s.Kind >= 0 && s.Kind < catalog.Length
        && (let kind = catalog.[s.Kind]
            let progressOk =
                not (isNull (box s.Progress))
                && match kind.Help with
                   | Deliver (_, amount, ports) ->
                       s.Progress.Length = ports.Length && s.Progress |> Array.forall (fun p -> integer p && p >= 0 && p <= amount)
                   | _ -> s.Progress.Length = 0
            let variantOk =
                integer s.Target && integer s.Sector && integer s.Hideout
                && match s.Kind with
                   | Raid -> Array.contains s.Target raidLines && Array.contains (s.Sector, s.Hideout) (raidHideouts s.Target)
                   | Offensive -> Array.contains s.Target offensiveSectors && s.Sector = -1 && s.Hideout = -1
                   | _ -> s.Target = -1 && s.Sector = -1 && s.Hideout = -1
            // Erst nach variantOk aufrufen: Target ist dann ein gültiger Sektor.
            let clearedLimit () =
                match s.Kind with
                | Offensive -> (1 <<< (Marauders.sites s.Target).Length) - 1
                | Raid -> 1
                | _ -> 0
            integer s.Rumour && s.Rumour >= 0 && s.Rumour <= kind.Rumour
            && integer s.Elapsed && s.Elapsed >= 0 && s.Elapsed < kind.Duration && (s.Rumour = 0 || s.Elapsed = 0)
            && progressOk && variantOk
            && integer s.Cleared && s.Cleared >= 0 && s.Cleared <= clearedLimit ()
            && integer s.Paid && s.Paid >= 0 && s.Paid < (1 <<< Universe.sectors.Length))

    /// Marktwissen oder Kursaushang: je Markt ein Eintrag, Bestände nur mit Umschlag, kein Umschlag nach dem
    /// aktuellen. Einen Aushang hat nur das Wissen, und nur von einem Hafen.
    let private validNotes (state: EconomyState) (notes: MarketNote[]) withVia =
        let count = Universe.sectors.Length
        not (isNull (box notes)) && notes.Length = count
        && notes |> Array.forall (fun n ->
            not (isNull (box n)) && integer n.Turnover && n.Turnover >= -1 && n.Turnover <= state.Turnovers
            && not (isNull (box n.Stocks))
            && (if n.Turnover < 0 then n.Stocks.Length = 0
                else n.Stocks.Length = TradeSystem.commodities.Length && n.Stocks |> Array.forall (fun v -> integer v && v >= 0 && v <= 1000))
            // Roh prüfen: Fable kürzt eine Zahl beim Auspacken der Option auf eine ganze.
            && (isNull (box n.Via)
                || (withVia && n.Turnover >= 0
                    && (let via = unbox<float> (box n.Via) in via = floor via && via >= 0.0 && via < float count))))

    /// Prüft einen geladenen Zustand samt Lagen. Vorher upgrade für Stände aus Stufe 2.
    let valid (state: EconomyState) =
        let count = Universe.sectors.Length
        let ints (a: int[]) n lo hi =
            not (isNull (box a)) && a.Length = n && a |> Array.forall (fun v -> integer v && v >= lo && v <= hi)
        SupplyChains.valid state
        && integer state.Seed && state.Seed >= 1 && state.Seed <= 2147483646
        && ints state.LastEnded catalog.Length -1000 state.Turnovers
        && ints state.SupplyLevels count 0 2
        && not (isNull (box state.Chronicle)) && state.Chronicle.Length <= HistoryLength
        && state.Chronicle |> Array.forall (fun h -> (box h :? string) && h.Length <= 240)
        && not (isNull (box state.Situations)) && state.Situations.Length <= 2
        && state.Situations |> Array.forall validSituation
        && (state.Situations |> Array.map (fun s -> catalog.[s.Kind].Scope) |> Array.distinct).Length = state.Situations.Length
        && validNotes state state.Seen true && validNotes state state.Board false

    /// Neuer Zustand mit eigenem Zufallsstand.
    let create (markets: int) (seed: int) =
        { SupplyChains.create markets with Seed = SupplyChains.seedOf seed }
