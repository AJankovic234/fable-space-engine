namespace SpaceEngine

type DiscoveryStage =
    | Unknown = 0
    | Noticed = 1
    | Named = 2
    | Examined = 3

type PlaceClass =
    | Landmark
    | Find
    | Hazard
    | Wanderer

type PlaceSource =
    /// Sehenswürdigkeit mit genau diesem Namen (SectorSights).
    | SightPlace of string
    /// Zone mit eigener Mitte und eigenem Radius; im Cockpit steht sie an der Sehenswürdigkeit.
    | ZoneSight of sight: string * centre: Vec3 * radius: float
    /// Wrack mit dieser Bestandskennung (WreckFields).
    | WreckPlace of string
    /// Das Wanderfeld des Sektors; seine Lage kommt jeden Frame von außen.
    | DriftPlace
    /// Ort aus dem Ortsverzeichnis (SectorPoi, F7) mit dieser Kennung.
    | IndexPlace of site: int
    /// Außenroute / Archivort (OuterRoutes) mit dieser Sektornummer.
    | OuterPlace of route: int
    /// Index nur für die Laufzeit. Gespeichert wird stets die stabile Ortskennung.
    | Workshop of index: int

type DiscoveryPlace =
    { /// Feste Kennung im Spielstand. Nie umbenennen.
      Key: string
      Sector: int
      Class: PlaceClass
      Source: PlaceSource
      /// Bezeichnung, solange der Ort noch nicht benannt ist.
      Unknown: string
      /// Ab dieser Entfernung (zum Rand) ist der Lockruf wahrnehmbar.
      LureRange: float
      /// Ab dieser Entfernung (zum Rand) ist der Name lesbar.
      NameRange: float
      /// Bis zu dieser Entfernung (zum Rand) reicht eine Peilung.
      PeilRange: float
      /// Bis auf diese Entfernung (zum Rand) heranfliegen gilt als Untersuchung.
      ExamineRange: float
      /// Vermessungsprämie beim Untersuchen in CR.
      Fee: int
      /// Wie andere den Ort beschreiben, ohne ihn zu nennen (Akkusativ: „einen Bohrturm …“).
      Hint: string
      /// Was der Funk sagt, wenn man den Ort erreicht hat.
      Report: string }
