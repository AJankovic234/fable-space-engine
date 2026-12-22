namespace SpaceEngine

/// Gemeinsame Vorlagen für Sektorkataloge ohne Zugriff auf den Spielstand.
module internal DiscoverySites =
    let landmark key name unknown lure fee hint report =
        { Key = key; Sector = 0; Class = Landmark; Source = SightPlace name; Unknown = unknown
          LureRange = lure; NameRange = 450.0; PeilRange = 3200.0; ExamineRange = 160.0; Fee = fee
          Hint = hint; Report = report }

    let wreck key id hint report =
        { Key = key; Sector = 0; Class = Find; Source = WreckPlace id; Unknown = "Unbekanntes Signal"
          LureRange = 1800.0; NameRange = 350.0; PeilRange = 1100.0; ExamineRange = 90.0; Fee = 0
          Hint = hint; Report = report }

    let rimSite sector key kind (s: CivilStations.Site) unknown fee hint report =
        { Key=key; Sector=sector; Class=kind; Source=ZoneSight (s.Name,s.Position,s.Radius)
          Unknown=unknown; LureRange=5500.; NameRange=550.; PeilRange=2700.; ExamineRange=0.
          Fee=fee; Hint=hint; Report=report }
