namespace SpaceEngine

// =====================================================================================
//  Universe.fs  -  Sektoren-Graph, anfliegbare Handelsposten und Sprungtore
//
//  Erweitert die bisherige lineare Wellenfolge zu einem zusammenhaengenden Universum:
//  Jeder Sektor traegt eigene Licht-/Nebelstimmung, mindestens einen physisch im
//  3D-Raum anfliegbaren Handelsposten (Docking-Zone) sowie Sprungtore zu Nachbarn.
// =====================================================================================

type StationKind =
    | MiningDepot
    | Refinery
    | OrbitalYard
    | ResearchRelay
    | FrontierBazaar
    | FleetDock

type Outpost =
    { Id: string
      Name: string
      Kind: StationKind
      Position: Vec3
      DockRadius: float
      ApproachRadius: float
      HasRepair: bool
      HasUpgrades: bool }

type JumpGate =
    { TargetSectorId: string
      Label: string
      Position: Vec3
      TriggerRadius: float }

type SectorAtmosphere =
    { SunDir: Vec3
      SunColor: Vec3
      Ambient: Vec3
      ClearColor: Vec3 }

type SectorDef =
    { Id: string
      Name: string
      Subtitle: string
      DangerLevel: int
      AsteroidDensity: float
      OreRichness: float
      Outpost: Outpost
      Gates: JumpGate[]
      Atmosphere: SectorAtmosphere }

type DockState =
    | TooFar of distance: float
    | Approaching of distance: float
    | ReadyToDock of distance: float
    | BlockedByCombat of distance: float

[<RequireQualifiedAccess>]
module Universe =

    let private v x y z = Vec3(x, y, z)

    let sectors: SectorDef[] =
        [| { Id = "outer-belt"
             Name = "GÜTSEL"
             Subtitle = "Letzter Erzgürtel mit Schichtbetrieb. Erzschlepper pendeln kilometerweit zum Depot Kestrel, hoch über dem Gürtel liegt das Wrack der Kestrel-04."
             DangerLevel = 1
             AsteroidDensity = 1.0
             OreRichness = 0.35
             Outpost =
                 { Id = "station-kestrel"
                   Name = "Bergbau-Depot Kestrel"
                   Kind = MiningDepot
                   Position = v 260.0 24.0 -520.0
                   DockRadius = 90.0
                   ApproachRadius = 260.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "slag-refinery"
                      Label = "Sprungtor → Helios-IV"
                      Position = v -2140.0 -626.0 -2520.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "frontier-drift"
                      Label = "Sprungtor → Drift-9"
                      Position = v 2510.0 874.0 -2170.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "muensterwall"
                      Label = "Sprungtor → Münsterwall"
                      Position = v 260.0 900.0 3100.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.65 0.55 -0.45)
                   SunColor = v 1.05 0.98 0.90
                   Ambient = v 0.14 0.17 0.23
                   ClearColor = v 0.004 0.006 0.016 } }

           { Id = "slag-refinery"
             Name = "OFENHAUSEN"
             Subtitle = "Schacht 9 über der Lavawelt, unter einem Gasometer aus der Gründerzeit. Die Hütte schluckt Roherz und Schrott in jeder Menge."
             DangerLevel = 2
             AsteroidDensity = 0.85
             OreRichness = 0.25
             Outpost =
                 { Id = "station-helios"
                   Name = "Raffinerie Helios-IV"
                   Kind = Refinery
                   Position = v -180.0 35.0 -480.0
                   DockRadius = 95.0
                   ApproachRadius = 280.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "outer-belt"
                      Label = "Sprungtor → Kestrel"
                      Position = v 1840.0 260.0 2380.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "kepler-yard"
                      Label = "Sprungtor → Kepler-07"
                      Position = v 1160.0 1410.0 -3890.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "kaltstrom"
                      Label = "Sprungtor → Raureif"
                      Position = v 2160.0 -140.0 -1760.0
                      TriggerRadius = 85.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v -0.5 0.6 -0.6)
                   SunColor = v 1.15 0.86 0.62
                   Ambient = v 0.18 0.13 0.11
                   ClearColor = v 0.014 0.006 0.004 } }

           { Id = "frontier-drift"
             Name = "ECHO WESEL"
             Subtitle = "Freihafen Drift-9. Zwölf alte Notrufe laufen in einer Schleife. Auf den Wohnschiffen warten Familien noch immer auf Antwort."
             DangerLevel = 2
             AsteroidDensity = 1.15
             OreRichness = 0.30
             Outpost =
                 { Id = "station-bazaar"
                   Name = "Freihafen Drift-9"
                   Kind = FrontierBazaar
                   Position = v 310.0 -28.0 -540.0
                   DockRadius = 90.0
                   ApproachRadius = 260.0
                   HasRepair = true
                   HasUpgrades = false }
             Gates =
                 [| { TargetSectorId = "outer-belt"
                      Label = "Sprungtor → Kestrel"
                      Position = v 650.0 355.0 2940.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "aether-relay"
                      Label = "Sprungtor → Theta"
                      Position = v 4330.0 380.0 -660.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "kepler-yard"
                      Label = "Sprungtor → Kepler-07"
                      Position = v -2070.0 -850.0 -5150.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "wracksaum"
                      Label = "Sprungtor → Letzte Leine"
                      Position = v -4590.0 -650.0 1200.0
                      TriggerRadius = 85.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.4 0.7 0.5)
                   SunColor = v 0.85 1.02 0.96
                   Ambient = v 0.12 0.18 0.17
                   ClearColor = v 0.004 0.012 0.012 } }

           { Id = "kepler-yard"
             Name = "DOCKSBURG"
             Subtitle = "Die größte Werft im Gürtel zählt ihre eigenen Jahre. Schiffsausbau und Flottenversorgung."
             DangerLevel = 3
             AsteroidDensity = 0.65
             OreRichness = 0.15
             Outpost =
                 { Id = "station-kepler"
                   Name = "Orbitalwerft Kepler-07"
                   Kind = OrbitalYard
                   Position = v 0.0 40.0 -560.0
                   DockRadius = 105.0
                   ApproachRadius = 300.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "slag-refinery"
                      Label = "Sprungtor → Helios-IV"
                      Position = v -2680.0 -120.0 2320.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "frontier-drift"
                      Label = "Sprungtor → Drift-9"
                      Position = v 1980.0 -80.0 2860.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "morgenlicht-bastion"
                      Label = "Sprungtor → Morgenlicht"
                      Position = v 0.0 190.0 -3780.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.3 0.8 -0.5)
                   SunColor = v 0.92 0.98 1.15
                   Ambient = v 0.13 0.16 0.24
                   ClearColor = v 0.004 0.008 0.018 } }

           { Id = "aether-relay"
             Name = "BOCHUMMEN"
             Subtitle = "Zwei Signale, eine Kennung. Im Horchfenster hört Theta die Bänder von 2034. Hoch über dem Relais zeichnet eine alte Versuchsanlage selbst heute noch jeden Vorbeiflug zweimal auf."
             DangerLevel = 3
             AsteroidDensity = 0.90
             OreRichness = 0.28
             Outpost =
                 { Id = "station-aether"
                   Name = "Forschungs-Relais Theta"
                   Kind = ResearchRelay
                   Position = v -280.0 65.0 -610.0
                   DockRadius = 90.0
                   ApproachRadius = 260.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "frontier-drift"
                      Label = "Sprungtor → Drift-9"
                      Position = v 1820.0 240.0 3590.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "morgenlicht-bastion"
                      Label = "Sprungtor → Morgenlicht"
                      Position = v -1680.0 540.0 -5280.0
                      TriggerRadius = 90.0 }
                    { TargetSectorId = "kaltstrom"
                      Label = "Sprungtor → Raureif"
                      Position = v -4190.0 -470.0 950.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v -0.7 0.4 -0.5)
                   SunColor = v 0.78 0.92 1.20
                   Ambient = v 0.11 0.16 0.26
                   ClearColor = v 0.005 0.007 0.022 } }

           { Id = "morgenlicht-bastion"
             Name = "HERRFORT"
             Subtitle = "AETHER sperrt den Anflug auf die Bastion Morgenlicht. Zwei Abwehrplattformen sichern die Docks. Die Vorräte werden knapp."
             DangerLevel = 4
             AsteroidDensity = 1.20
             OreRichness = 0.22
             Outpost =
                 { Id = "station-bastion"
                   Name = "Bastion Morgenlicht"
                   Kind = FleetDock
                   Position = v 220.0 30.0 -640.0
                   DockRadius = 100.0
                   ApproachRadius = 280.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "kepler-yard"
                      Label = "Sprungtor → Kepler-07"
                      Position = v -360.0 -20.0 420.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "aether-relay"
                      Label = "Sprungtor → Theta"
                      Position = v 360.0 20.0 420.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "wracksaum"
                      Label = "Sprungtor → Letzte Leine"
                      Position = v 870.0 -50.0 -140.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "nordermuend"
                      Label = "Sprungtor → Nordermünd"
                      Position = v 1060.0 95.0 -780.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.8 0.35 -0.45)
                   SunColor = v 1.20 0.82 0.55
                   Ambient = v 0.18 0.12 0.14
                   ClearColor = v 0.016 0.005 0.008 } }

           { Id = "kaltstrom"
             Name = "EISSEN"
             Subtitle = "Raureif versorgt die Flotte mit Kühlmittel. Für die eigenen Eisgärten und Wohnquartiere bleiben nur die kurzen Entlastungsphasen der Pumpen."
             DangerLevel = 1
             AsteroidDensity = 0.70
             OreRichness = 0.45
             Outpost =
                 { Id = "station-kaltstrom"
                   Name = "Destille Raureif"
                   Kind = MiningDepot
                   Position = v 175.0 -35.0 -580.0
                   DockRadius = 90.0
                   ApproachRadius = 265.0
                   HasRepair = true
                   HasUpgrades = false }
             Gates =
                 [| { TargetSectorId = "slag-refinery"
                      Label = "Sprungtor → Helios-IV"
                      Position = v -490.0 -25.0 365.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "aether-relay"
                      Label = "Sprungtor → Theta"
                      Position = v 635.0 125.0 -70.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "schleierpass"
                      Label = "Sprungtor → Graue Wacht"
                      Position = v 82.0 185.0 -1120.0
                      TriggerRadius = 85.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.30 0.8 -0.5)
                   SunColor = v 0.72 1.04 1.22
                   Ambient = v 0.10 0.17 0.23
                   ClearColor = v 0.004 0.010 0.017 } }

           { Id = "wracksaum"
             Name = "DORTMOND"
             Subtitle = "Die Berger der Letzten Leine zerlegen die Westwind. Zwei Plasmakerne fehlen im Laderaum. Seit der Havarie brennt auf dem Wohnschiff draußen am Trümmerstrom wieder Licht."
             DangerLevel = 4
             AsteroidDensity = 1.25
             OreRichness = 0.12
             Outpost =
                 { Id = "station-wracksaum"
                   Name = "Schlepperdock Letzte Leine"
                   Kind = OrbitalYard
                   Position = v -195.0 28.0 -465.0
                   DockRadius = 100.0
                   ApproachRadius = 300.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "frontier-drift"
                      Label = "Sprungtor → Drift-9"
                      Position = v -640.0 40.0 325.0
                      TriggerRadius = 90.0 }
                    { TargetSectorId = "morgenlicht-bastion"
                      Label = "Sprungtor → Morgenlicht"
                      Position = v 535.0 -110.0 -120.0
                      TriggerRadius = 90.0 }
                    { TargetSectorId = "schleierpass"
                      Label = "Sprungtor → Graue Wacht"
                      Position = v 420.0 126.0 -1050.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.65 0.55 -0.45)
                   SunColor = v 1.14 0.78 0.58
                   Ambient = v 0.15 0.12 0.17
                   ClearColor = v 0.013 0.006 0.013 } }

           { Id = "schleierpass"
             Name = "BIELEFEHLT"
             Subtitle = "Die Graue Wacht hält die Nebelroute kostenlos offen. Am Spiegelzoll verlangt jemand unter ihrer Kennung Geleitgeld. Draußen folgen die Lotsen einem Zug leuchtender Tiere. Auf den Karten von AETHER fehlt der ganze Sektor."
             DangerLevel = 3
             AsteroidDensity = 0.90
             OreRichness = 0.21
             Outpost =
                 { Id = "station-schleierpass"
                   Name = "Zollfeuer Graue Wacht"
                   Kind = ResearchRelay
                   Position = v -105.0 45.0 -540.0
                   DockRadius = 90.0
                   ApproachRadius = 270.0
                   HasRepair = true
                   HasUpgrades = false }
             Gates =
                 [| { TargetSectorId = "kaltstrom"
                      Label = "Sprungtor → Raureif"
                      Position = v -620.0 70.0 240.0
                      TriggerRadius = 85.0 }
                    { TargetSectorId = "wracksaum"
                      Label = "Sprungtor → Letzte Leine"
                      Position = v 585.0 130.0 -20.0
                      TriggerRadius = 85.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.20 0.63 -0.75)
                   SunColor = v 0.72 1.04 1.28
                   Ambient = v 0.105 0.145 0.23
                   ClearColor = v 0.009 0.008 0.021 } }

           { Id = "nordermuend"
             Name = "NORDERMÜND"
             Subtitle = "Stammsystem von AETHER. Reich an Erz, Umschlag und Kontoraufträgen unter strengem Flaggenrecht und Gezeitentakt."
             DangerLevel = 4
             AsteroidDensity = 0.90
             OreRichness = 0.55
             Outpost =
                 { Id = "station-nordermuend"
                   Name = "Hauptkai »Kronwerk«"
                   Kind = FleetDock
                   Position = v 0.0 0.0 -600.0
                   DockRadius = 105.0
                   ApproachRadius = 300.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "morgenlicht-bastion"
                      Label = "Sprungtor → Morgenlicht"
                      Position = v -3920.0 90.0 2120.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.62 0.54 0.57)
                   SunColor = v 1.14 1.04 0.92
                   Ambient = v 0.13 0.175 0.235
                   ClearColor = v 0.005 0.010 0.019 } }

           { Id = "muensterwall"
             Name = "MÜNSTERWALL"
             Subtitle = "Neutrales Vertrags-, Archiv- und Bildungssystem. Die geschlossene Promenade hält den Friedensbann; draußen ziehen Silikat-Schauer über stille Gräften."
             DangerLevel = 2
             AsteroidDensity = 0.80
             OreRichness = 0.36
             Outpost =
                 { Id = "station-muensterwall"
                   Name = "Kanalhafen »Speicherstiege«"
                   Kind = ResearchRelay
                   Position = v 0.0 0.0 -560.0
                   DockRadius = 100.0
                   ApproachRadius = 290.0
                   HasRepair = true
                   HasUpgrades = true }
             Gates =
                 [| { TargetSectorId = "outer-belt"
                      Label = "Sprungtor → Kestrel"
                      Position = v -3200.0 140.0 1950.0
                      TriggerRadius = 90.0 } |]
             Atmosphere =
                 { SunDir = Vec3.normalize (v 0.78 0.39 0.43)
                   SunColor = v 1.12 0.97 0.79
                   Ambient = v 0.21 0.235 0.24
                   ClearColor = v 0.006 0.009 0.011 } } |]

    // Indices and IDs of the original six sectors are stable in version-1 saves.
    let legacySectorCount = 6

    /// Jeder Sektor hat inzwischen einen eigenen Himmel; die Zuordnung bleibt als Haken
    /// für künftige Sektoren, die sich einen teilen.
    let skyTemplate (id: string) = id

    let tryFindSector (id: string) =
        sectors |> Array.tryFind (fun s -> s.Id = id)

    let sectorByIndex (index: int) =
        sectors.[max 0 (min (sectors.Length - 1) index)]

    /// Radius um die Station, in dem der Sektor bespielt wird (Einsätze und ihre Peilung).
    /// Gütsel ist auf Kilometer-Distanzen in alle Raumrichtungen ausgebaut, Ofenhausen
    /// als dreistöckiger Schmelztrichter über der Lavawelt.
    let reach (index: int) =
        if index = 0 then 6500.0
        elif index = 1 then 6200.0
        elif index = 2 then 6600.0
        elif index = 3 then 6800.0
        elif index = 4 then 6000.0
        elif index = 5 then 5600.0
        elif index = 6 then 5800.0
        elif index = 7 then 5400.0
        elif index = 8 then 6200.0
        elif index = 9 then 7200.0
        elif index = 10 then 7000.0
        else 1450.0

    /// Distanznebel (Beginn, volle Stärke): weite Sektoren bleiben bis an den Rand lesbar.
    let haze (index: int) =
        if index = 0 then struct (2400.0, 11000.0)
        elif index = 1 then struct (1650.0, 9200.0)
        elif index = 2 then struct (1150.0, 10500.0)
        elif index = 3 then struct (2100.0, 11200.0)
        elif index = 4 then struct (1800.0, 10200.0)
        elif index = 5 then struct (1900.0, 9600.0)
        elif index = 6 then struct (2100.0, 9700.0)
        elif index = 7 then struct (1850.0, 9100.0)
        elif index = 8 then struct (1100.0, 9600.0)
        elif index = 9 then struct (2400.0, 12200.0)
        elif index = 10 then struct (2200.0, 11800.0)
        else struct (700.0, 2600.0)

    /// The model's local XY plane is the crossing plane, with -Z facing the sector interior.
    let gateRotation (sector: SectorDef) (gate: JumpGate) =
        let offset = sector.Outpost.Position * 0.35 - gate.Position
        Quat.lookRotation (Vec3(offset.X, offset.Y * 0.35, offset.Z)) Vec3.up

    let gateProximity (gate: JumpGate) position =
        max 0.0 (1.0 - Vec3.distance position gate.Position / (gate.TriggerRadius * 2.6))

    let gateRingRotation sector (gate: JumpGate) time =
        gateRotation sector gate * Quat.fromAxisAngle Vec3.unitZ (time * 0.75)

    /// Bewertet, ob das Schiff nahe genug am Handelsposten ist, um anzudocken.
    /// Aktiver Kampf blockiert das Andocken nur, wenn Feinde noch nahe der Station stehen.
    let evaluateDocking (outpost: Outpost) (shipPos: Vec3) (combatActive: bool) =
        let dist = Vec3.distance shipPos outpost.Position
        if dist <= outpost.DockRadius then
            if combatActive then BlockedByCombat dist
            else ReadyToDock dist
        elif dist <= outpost.ApproachRadius then
            Approaching dist
        else
            TooFar dist

    /// Normierter Fortschritt 0..1 innerhalb der Anflugzone (fuer HUD-Balken / Leitstrahl).
    let approachProgress (outpost: Outpost) (shipPos: Vec3) =
        let dist = Vec3.distance shipPos outpost.Position
        if dist <= outpost.DockRadius then 1.0
        elif dist >= outpost.ApproachRadius then 0.0
        else 1.0 - (dist - outpost.DockRadius) / max 1.0 (outpost.ApproachRadius - outpost.DockRadius)

    /// Findet ein Tor in der Anflugzone.
    let findTriggeredGate (sector: SectorDef) (shipPos: Vec3) =
        sector.Gates
        |> Array.tryFind (fun gate -> Vec3.distance shipPos gate.Position <= gate.TriggerRadius)
