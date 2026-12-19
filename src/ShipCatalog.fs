namespace SpaceEngine

open Fable.Core

/// Fluggefühl eines Rumpfs. Raten in 1/s; Pitch, Yaw und Roll sind Faktoren auf die Drehraten.
type FlightProfile =
    { Response: float; Release: float; Drift: float; Brake: float
      Pitch: float; Yaw: float; Roll: float }

type HullSpec =
    { Name: string; Role: string; Art: string; Price: int; Hold: int
      Cruise: float; Laser: float; Handling: float
      Difficulty: string; StartingCredits: int; FlightBrief: string
      Profile: FlightProfile }

type ShipKit = { Name: string; Effect: string; Price: int }
type HangarFleet = { mutable Active: int; mutable Owned: int; mutable Kit: int; mutable Kits: int }
type RefitOrder = Hull of int | Kit of int

[<RequireQualifiedAccess>]
module ShipCatalog =
    [<Literal>]
    let Daa = 4
    [<Literal>]
    let Raupe = 5

    let turretMounts index =
        match index with
        | Daa -> ShipHardpoints.daaTurrets
        | Raupe -> ShipHardpoints.raupeTurrets
        | _ -> Array.empty

    let laserPrefix index =
        match index with
        | Daa -> "4 × "
        | Raupe -> "2 × "
        | _ -> ""

    [<Literal>]
    let ShieldRelay = 3
    [<Literal>]
    let RapidBlaster = 4
    [<Literal>]
    let PlasmaCannon = 5
    [<Literal>]
    let ScatterLaser = 6
    [<Literal>]
    let MissilePod = 7
    [<Literal>]
    let TractorRig = 8
    [<Literal>]
    let OverdriveCap = 9
    [<Literal>]
    let CryoDisruptor = 10
    [<Literal>]
    let PhaseRailgun = 11

    let isResearchKit kit = kit = CryoDisruptor || kit = PhaseRailgun

    let rechargeDelay kit =
        match kit with
        | ShieldRelay -> 2.0
        | OverdriveCap -> 2.4
        | _ -> Combat.ShieldRegenDelay

    let fireInterval kit =
        match kit with
        | RapidBlaster -> 0.13 * 0.69
        | PlasmaCannon -> 0.13 * 1.45
        | ScatterLaser -> 0.13 * 1.18
        | CryoDisruptor -> 0.13 * 1.05
        | PhaseRailgun -> 0.13 * 1.75
        | _ -> 0.13

    let boostSpeedFor baseSpeed kit =
        match kit with
        | TractorRig -> baseSpeed + 18.0
        | OverdriveCap -> baseSpeed * 1.2
        | _ -> baseSpeed

    let handlingMultiplier kit = if kit = OverdriveCap then 1.25 else 1.0
    let piercing kit = kit = PlasmaCannon || kit = PhaseRailgun
    let scatter kit = kit = ScatterLaser
    let boltSpeedMultiplier kit = if kit = PhaseRailgun then 2.0 else 1.0
    let magnetBonus kit = if kit = TractorRig then 55.0 else 0.0
    let shieldCapacity level = 100.0 + 30.0 * float level
    let hullStrength level = 100.0 + 25.0 * float level

    /// Der Kutter ist die Referenz aller Flugprofile.
    let private cutterProfile =
        { Response = Ship.cutterResponse; Release = Ship.cutterRelease
          Drift = Ship.cutterDrift; Brake = Ship.cutterBrake
          Pitch = 1.0; Yaw = 1.0; Roll = 1.0 }

    let hulls =
        [| { Name = "Bergungskutter"; Role = "Bergung & Handel"; Art = "kutter"; Price = 200
             Hold = 16; Cruise = Ship.cutterCruise; Laser = 12.0; Handling = 1.0
             Difficulty = "Standard"; StartingCredits = 200
             FlightBrief = "Nach einem 8-t-Auftrag bleibt die halbe Ladefläche für eigenes Erz frei. Der Kutter dreht gutmütig in den Stationsanflug."
             Profile = cutterProfile }
           { Name = "Lastkahn"; Role = "Schwerer Frachter"; Art = "lastkahn"; Price = 380
             Hold = 32; Cruise = 48.0; Laser = 10.0; Handling = 0.8
             Difficulty = "Anspruchsvoll"; StartingCredits = 110
             FlightBrief = "Ein Großauftrag lässt noch acht Tonnen für eigene Ware. Die trägen Kurven verlangen frühe Kurskorrekturen, besonders wenn Piraten den Anflug stören."
             Profile = { cutterProfile with Response = 5.0; Release = 8.0; Drift = 1.8; Brake = 3.5; Roll = 0.75 } }
           { Name = "Sperber"; Role = "Leichte Eskorte"; Art = "sperber"; Price = 320
             Hold = 8; Cruise = 82.0; Laser = 16.0; Handling = 1.25
             Difficulty = "Experte"; StartingCredits = 60
             FlightBrief = "Ein Kleinauftrag füllt den ganzen Laderaum. Mit engen Kurven und dem stärksten Serienlaser kannst du dein knappes Handelsbudget durch Abschussprämien ergänzen."
             Profile = { cutterProfile with Response = 10.0; Release = 15.0; Drift = 3.5; Brake = 9.5; Roll = 1.3 } }
           { Name = "Eisvogel"; Role = "Frachtkurier"; Art = "eisvogel"; Price = 540
             Hold = 24; Cruise = 74.0; Laser = 9.0; Handling = 0.97
             Difficulty = "Entspannt"; StartingCredits = 300
             FlightBrief = "Die Doppelkufen tragen einen ganzen 24-t-Auftrag. Mit hohem Reisetempo und einer Reserve für Geleitschutz kannst du Gefechten ausweichen."
             Profile = { cutterProfile with Response = 6.5; Release = 10.0; Drift = 2.0; Brake = 5.5 } }
           { Name = "DAA Sturmfalke"; Role = "Doppel-A · Schnellfregatte"; Art = "sturmfalke"; Price = 0
             Hold = 16; Cruise = 165.0; Laser = 16.0; Handling = 1.6
             Difficulty = "Nur mit Code"; StartingCredits = 200
             FlightBrief = "Vier schwenkbare Zwillingstürme verteidigen die 25 Meter lange Fregatte ab dem Start. Du steuerst die vier Frontlaser. Mit Boost erreichst du 315 m/s."
             Profile = cutterProfile }
           { Name = "DAA Sozialraupe"; Role = "Doppel-A · Schwerer Transporter"; Art = "sozialraupe"; Price = 1250
             Hold = 144; Cruise = 36.0; Laser = 12.0; Handling = 0.62
             Difficulty = "Schwertransport"; StartingCredits = 120
             FlightBrief = "Fünf Frachtmodule für Hilfsgüter, drei Türme für den Begleitschutz. Die Gelenke dämpfen Asteroidentreffer um 40 %. Plane für die träge Raupe weite Kurven ein."
             Profile = { cutterProfile with Drift = 1.4 } } |]

    /// Bremsverstärkung aus Rumpf (nur Sturmfalke) und Ausbildung.
    let brakeAssist index trained =
        (if index = Daa then hulls.[index].Handling else 1.0) * (if trained then 1.35 else 1.0)

    /// Kurzer Satz zum Fluggefühl: Zeit bis 90 % Drehrate und Bremsweg bis zum Stillstand.
    let flightFeel index (cruise: float) trained =
        let profile = hulls.[index].Profile
        let spool = (sprintf "%.1f" (log 10.0 / profile.Response)).Replace(".", ",")
        let distance = cruise / (profile.Brake * brakeAssist index trained)
        sprintf "Volle Drehrate nach %s s, Bremsweg aus Reisetempo %.0f m." spool distance

    /// Text im Startdialog; die Rollenbeschreibung steht in jedem Modus.
    let startBrief index trading =
        let hull = hulls.[index]
        let text = hull.FlightBrief + " " + flightFeel index hull.Cruise false
        if trading || index = Daa || index = Raupe then text
        else text + " Der erste Gegneranflug beginnt zwölf Sekunden nach dem Start."

    let kits =
        [| { Name = "Serientrimmung"; Effect = "Grundabstimmung des Rumpfs"; Price = 0 }
           { Name = "Kurierdüsen"; Effect = "+12 m/s Reisegeschwindigkeit"; Price = 90 }
           { Name = "Impulsfokus"; Effect = "+25 % Laserschaden · violette Bolzen"; Price = 130 }
           { Name = "Schildrelais"; Effect = "Schild lädt 2 s nach dem letzten Treffer. Serie: 3,5 s."; Price = 150 }
           { Name = "Schnellfeuer-Repetierer"; Effect = "+45 % Feuerrate, −10 % Einzelschaden (+30 % DPS). Ideal gegen Späher & Drohnen."; Price = 190 }
           { Name = "Plasmakanone"; Effect = "+75 % Schaden, langsamere Salve, panzerbrechend (25 % direkt durch Schilde auf Hülle)."; Price = 260 }
           { Name = "Schrot-Streulaser"; Effect = "4 Bolzen je Laserpaar im Fächer (0,62× Schaden je Bolzen)."; Price = 240 }
           { Name = "Raketen-Leitwerk Mk II"; Effect = "+2 Abfangraketen, 9 s statt 16 s Nachladezeit und 52 statt 38 Raketenschaden."; Price = 220 }
           { Name = "Bergungs-Traktorstrahl"; Effect = "+55 m Magnetreichweite auf Erz & Wrackgut sowie +18 m/s Boost-Tempo."; Price = 170 }
           { Name = "Overdrive-Kondensator"; Effect = "+20 % Boost, +25 % Wendigkeit, 2,4 s Schild-Verzögerung und +15 % Laserschaden."; Price = 290 }
           { Name = "Kryo-Disruptor (Forschung)"; Effect = "Unterkühlte Treffer verlangsamen Gegner und blockieren Schildregeneration."; Price = 0 }
           { Name = "Phasen-Railgun (Forschung)"; Effect = "2× Projektiltempo, +115 % Schaden und panzerbrechende Durchschlagskraft."; Price = 0 } |]

    let private fleetFor hull = { Active = hull; Owned = 1 <<< hull; Kit = 0; Kits = 1 }

    // Die Freigabe gilt für diesen Spielstand. Gespeichert wird nur der Besitz.
    let startFleet hull code =
        if hull < 0 || hull >= hulls.Length || (hull = Daa && code <> "DAAone") then None
        else Some (fleetFor hull)

    let startingCredits trading hull = if trading then hull.StartingCredits else 0
    let create () = fleetFor 0
    let owns mask index = mask &&& (1 <<< index) <> 0

    [<Emit("Number.isInteger($0)")>]
    let private integer (_n: int) : bool = jsNative

    let valid fleet =
        let selection index mask count =
            integer index && index >= 0 && index < count && integer mask && mask > 0 &&
            mask < (1 <<< count) && owns mask index
        not (isNull (box fleet)) && selection fleet.Active fleet.Owned hulls.Length &&
        selection fleet.Kit fleet.Kits kits.Length && owns fleet.Kits 0

    let capacityFor fleet (cargo: CargoHold) target =
        cargo.Capacity - hulls.[fleet.Active].Hold + hulls.[target].Hold

    let cruise (hull: HullSpec) kit trained =
        hull.Cruise + (if kit = 1 then 12.0 else 0.0) + (if trained then 6.0 else 0.0)

    let laser (hull: HullSpec) kit level trained =
        let kitFactor =
            match kit with
            | 2 -> 1.25
            | RapidBlaster -> 0.90
            | PlasmaCannon -> 1.75
            | ScatterLaser -> 0.62
            | OverdriveCap -> 1.15
            | CryoDisruptor -> 1.12
            | PhaseRailgun -> 2.15
            | _ -> 1.0
        hull.Laser * (1.0 + 0.2 * float level) * kitFactor * (if trained then 1.2 else 1.0)

    let quote fleet cargo credits canRefit order =
        let offer index count active owned price =
            if index < 0 || index >= count then Error "Unbekannt"
            elif index = active then Error "Im Einsatz"
            elif not canRefit then Error "Am Ausrüstungshafen verfügbar"
            else
                let cost = if owns owned index then 0 else price index
                if credits < cost then Error (sprintf "%d CR fehlen" (cost - credits)) else Ok cost
        match order with
        | Hull Daa when not (owns fleet.Owned Daa) -> Error "Nur mit Startcode"
        | Hull i ->
            match offer i hulls.Length fleet.Active fleet.Owned (fun n -> hulls.[n].Price) with
            | Ok _ when TradeSystem.usedVolume cargo > capacityFor fleet cargo i ->
                Error (sprintf "Zuerst %d t entladen" (TradeSystem.usedVolume cargo - capacityFor fleet cargo i))
            | result -> result
        | Kit i ->
            if isResearchKit i && not (owns fleet.Kits i) then Error "Über Forschung freischalten"
            else offer i kits.Length fleet.Kit fleet.Kits (fun n -> kits.[n].Price)

    let equip fleet cargo credits canRefit order =
        match quote fleet cargo credits canRefit order with
        | Error reason -> Error reason
        | Ok cost ->
            match order with
            | Hull i ->
                cargo.Capacity <- capacityFor fleet cargo i
                fleet.Owned <- fleet.Owned ||| (1 <<< i)
                fleet.Active <- i
            | Kit i ->
                fleet.Kits <- fleet.Kits ||| (1 <<< i)
                fleet.Kit <- i
            Ok cost
