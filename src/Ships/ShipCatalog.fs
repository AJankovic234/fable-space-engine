namespace SpaceEngine

open Fable.Core

/// Fluggefühl eines Rumpfs. Raten in 1/s; Pitch, Yaw und Roll sind Faktoren auf die Drehraten.
type FlightProfile =
    { Response: float; Release: float; Drift: float; Brake: float
      Pitch: float; Yaw: float; Roll: float }

type HullSpec =
    { Name: string; Role: string; Art: string; Price: int; Hold: int
      Cruise: float; Laser: float; Handling: float
      BaseHull: float; BaseShield: float; ShieldRate: float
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
    [<Literal>]
    let Khar = 6
    [<Literal>]
    let Zhir = 7
    [<Literal>]
    let Mhor = 8
    [<Literal>]
    let Skir = 9
    [<Literal>]
    let Nesh = 10
    [<Literal>]
    let Vrak = 11

    /// Die Alien-Jäger verkauft nur der Schwarzmarkt.
    let exotic index = index = Khar || index = Zhir || index = Skir || index = Nesh || index = Vrak

    /// Die Fregatte der Schen fliegt vorerst nur in Gefechten. Keine Werft verkauft sie.
    let combatOnly index = index = Mhor

    let turretMounts index =
        match index with
        | Daa -> ShipHardpoints.daaTurrets
        | Raupe -> ShipHardpoints.raupeTurrets
        | _ -> Array.empty

    let laserPrefix index =
        match index with
        | Daa | Khar -> "4 × "
        | Raupe -> "2 × "
        | _ -> ""

    [<Literal>]
    let ImpulseFocus = 2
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
    [<Literal>]
    let ChenChen = 12

    let isResearchKit kit = kit = CryoDisruptor || kit = PhaseRailgun

    let rechargeDelay kit =
        match kit with
        | ShieldRelay -> 2.0
        | OverdriveCap -> 2.4
        | _ -> Combat.ShieldRegenDelay

    /// Ladepause eines Rumpfs mit Kit. Der Bio-Reaktor des Khar-Vulkath verkürzt jede davon.
    let hullDelay index kit =
        rechargeDelay kit * (if index = Khar then KharSystems.reactorDelay else 1.0)

    let fireInterval kit =
        let interval = CombatCore.standardLaser.Interval
        match kit with
        | RapidBlaster -> interval * 0.69
        | PlasmaCannon -> interval * 1.45
        | CryoDisruptor -> interval * 1.05
        | PhaseRailgun -> interval * 1.75
        | ChenChen -> 0.075
        | _ -> interval

    let boostSpeedFor baseSpeed kit =
        match kit with
        | TractorRig -> baseSpeed + 18.0
        | OverdriveCap -> baseSpeed * 1.2
        | _ -> baseSpeed

    let handlingMultiplier kit = if kit = OverdriveCap then 1.05 else 1.0
    let piercing kit = kit = PlasmaCannon || kit = PhaseRailgun
    let scatter kit = kit = ScatterLaser
    let shotEffect kit =
        match kit with
        | ImpulseFocus -> ShipBreakup.Cause.Focus
        | RapidBlaster -> ShipBreakup.Cause.Repeater
        | PlasmaCannon -> ShipBreakup.Cause.Plasma
        | ScatterLaser -> ShipBreakup.Cause.Scatter
        | CryoDisruptor -> ShipBreakup.Cause.Cryo
        | PhaseRailgun -> ShipBreakup.Cause.Rail
        | ChenChen -> ShipBreakup.Cause.Chen
        | _ -> ShipBreakup.Cause.Laser

    /// Ohne Waffenkit feuert der Khar-Vulkath seine gewachsenen Partikelwerfer, der
    /// Zhir-Ikath wirft Klingen, die Mhor-Ghalath brennt aus dem Schlund und der Skir-Uzath
    /// schießt seinen Stachel, die Nesh-Arakath Dornen aus acht Knien und die Vrak-Ghulath speit.
    let hullEffect index kit =
        match shotEffect kit with
        | ShipBreakup.Cause.Laser when index = Khar -> ShipBreakup.Cause.Particle
        | ShipBreakup.Cause.Laser when index = Zhir -> ShipBreakup.Cause.Sickle
        | ShipBreakup.Cause.Laser when index = Mhor -> ShipBreakup.Cause.Beam
        | ShipBreakup.Cause.Laser when index = Skir -> ShipBreakup.Cause.Barb
        | ShipBreakup.Cause.Laser when index = Nesh -> ShipBreakup.Cause.Thorn
        | ShipBreakup.Cause.Laser when index = Vrak -> ShipBreakup.Cause.Spit
        | effect -> effect

    /// Klangnummer der Bordwaffe: das Kit, bei den gewachsenen Werfern ihre Wirkung.
    let shotSound index kit =
        match hullEffect index kit with
        | ShipBreakup.Cause.Particle -> int ShipBreakup.Cause.Particle
        | ShipBreakup.Cause.Sickle -> int ShipBreakup.Cause.Sickle
        | ShipBreakup.Cause.Beam -> int ShipBreakup.Cause.Beam
        | ShipBreakup.Cause.Barb -> int ShipBreakup.Cause.Barb
        | ShipBreakup.Cause.Thorn -> int ShipBreakup.Cause.Thorn
        | ShipBreakup.Cause.Spit -> int ShipBreakup.Cause.Spit
        | _ -> kit
    let boltSpeedMultiplier kit =
        if kit = PhaseRailgun then 2.0 elif kit = ChenChen then 1.35 else 1.0

    let private sickles index kit = hullEffect index kit = ShipBreakup.Cause.Sickle
    let private barbed index kit = hullEffect index kit = ShipBreakup.Cause.Barb
    let private thorned index kit = hullEffect index kit = ShipBreakup.Cause.Thorn
    let private drooling index kit = hullEffect index kit = ShipBreakup.Cause.Spit
    let hullBoltSpeed index kit =
        boltSpeedMultiplier kit *
        (if sickles index kit then ZhirSystems.bladeSpeed elif barbed index kit then SkirSystems.barbSpeed
         elif thorned index kit then NeshSystems.thornSpeed elif drooling index kit then VrakSystems.spitSpeed else 1.0)
    let hullInterval index kit =
        if sickles index kit then ZhirSystems.throwInterval elif barbed index kit then SkirSystems.rest
        elif thorned index kit then NeshSystems.thornInterval elif drooling index kit then VrakSystems.spitInterval else fireInterval kit

    /// Schadensangabe für Werft und Hangar: Zahl der Rohre oder Klingen und Schaden je Treffer.
    let laserText index kit (damage: float) =
        let number (x: float) = (sprintf "%g" (System.Math.Round (x, 1))).Replace(".", ",")
        // Der Schlund nennt seinen Schaden je Sekunde gegen Schilde.
        if hullEffect index kit = ShipBreakup.Cause.Beam then number (damage * MhorSystems.lanceShield) + " / s"
        // Beim Stachel zählt, was er mit vollem Gift herausreißt.
        elif barbed index kit then number (damage * SkirSystems.rip 1.0)
        // Beim Speichel zählt, was ein Klumpen mit seiner Säure anrichtet.
        elif drooling index kit then number (damage * (1.0 + VrakSystems.acid))
        else
            let count, damage =
                if sickles index kit then sprintf "%d × " ZhirSystems.Blades, damage * ZhirSystems.bladeDamage
                elif thorned index kit then sprintf "%d × " NeshSystems.Legs, damage
                else laserPrefix index, damage
            count + number damage
    let magnetBonus kit = if kit = TractorRig then 55.0 else 0.0

    // Waffen wachsen in Prozent vom Serienlaser, Schutz in Prozent der Schutzsumme aus Grundhülle
    // und Grundschild. Damit ist eine Stufe auf jedem Rumpf etwa gleich viel wert. Hülle lädt im
    // Gefecht nicht nach, deshalb gibt sie mehr Punkte und verkürzt Systemausfälle.
    let laserStep = 0.15
    let shieldStep = 0.20
    let hullStep = 0.25
    let downtimeStep = 0.20
    let trainedLaser = 0.08
    let trainedTurn = 1.05
    let frame (hull: HullSpec) = hull.BaseHull + hull.BaseShield
    let shieldCapacity (hull: HullSpec) level = hull.BaseShield + frame hull * shieldStep * float level
    let hullStrength (hull: HullSpec) level = hull.BaseHull + frame hull * hullStep * float level
    let downtime level = 1.0 - downtimeStep * float level
    /// Prozente auf den Laser werden addiert. Module, Können und Forschung zählen alle vom Serienwert.
    let weaponPower level trained = 1.0 + laserStep * float level + (if trained then trainedLaser else 0.0)

    /// Gleicher Restanteil beim Rumpfwechsel und bei der Übernahme alter Spielstände.
    let transfer value previous capacity =
        if previous = capacity then value
        elif previous <= 0.0 then 0.0
        else min 1.0 (max 0.0 (value / previous)) * capacity

    /// Der Kutter ist die Referenz aller Flugprofile.
    let private cutterProfile =
        { Response = Ship.cutterResponse; Release = Ship.cutterRelease
          Drift = Ship.cutterDrift; Brake = Ship.cutterBrake
          Pitch = 1.0; Yaw = 1.0; Roll = 1.0 }

    let hulls =
        [| { Name = "Bergungskutter"; Role = "Bergung & Handel"; Art = "kutter"; Price = 200
             Hold = 16; Cruise = Ship.cutterCruise; Laser = CombatCore.standardLaser.Damage; Handling = 1.0
             BaseHull = 100.0; BaseShield = 100.0; ShieldRate = Combat.ShieldRegenRate
             Difficulty = "Standard"; StartingCredits = 200
             FlightBrief = "Nach einem 8-t-Auftrag bleibt die halbe Ladefläche für eigenes Erz frei. Der Kutter dreht gutmütig in den Stationsanflug."
             Profile = cutterProfile }
           { Name = "Lastkahn"; Role = "Schwerer Frachter"; Art = "lastkahn"; Price = 380
             Hold = 32; Cruise = 48.0; Laser = 12.0; Handling = 0.8
             BaseHull = 170.0; BaseShield = 90.0; ShieldRate = 16.0
             Difficulty = "Anspruchsvoll"; StartingCredits = 110
             FlightBrief = "Ein Großauftrag lässt noch acht Tonnen für eigene Ware. Die trägen Kurven verlangen frühe Kurskorrekturen, besonders wenn Piraten den Anflug stören."
             Profile = { cutterProfile with Response = 5.5; Release = 9.0; Drift = 1.8; Brake = 3.5; Roll = 0.75 } }
           { Name = "Sperber"; Role = "Leichte Eskorte"; Art = "sperber"; Price = 320
             Hold = 8; Cruise = 82.0; Laser = 14.0; Handling = 1.25
             BaseHull = 65.0; BaseShield = 85.0; ShieldRate = 12.0
             Difficulty = "Experte"; StartingCredits = 60
             FlightBrief = "Ein Kleinauftrag füllt den ganzen Laderaum. Mit engen Kurven und dem stärksten Serienlaser kannst du dein knappes Handelsbudget durch Abschussprämien ergänzen."
             Profile = { cutterProfile with Response = 8.5; Release = 13.0; Drift = 3.5; Brake = 9.5; Roll = 1.3 } }
           { Name = "Eisvogel"; Role = "Frachtkurier"; Art = "eisvogel"; Price = 540
             Hold = 24; Cruise = 74.0; Laser = 9.0; Handling = 0.97
             BaseHull = 90.0; BaseShield = 120.0; ShieldRate = 20.0
             Difficulty = "Entspannt"; StartingCredits = 300
             FlightBrief = "Die Doppelkufen tragen einen ganzen 24-t-Auftrag. Mit hohem Reisetempo und einer Reserve für Geleitschutz kannst du Gefechten ausweichen."
             Profile = { cutterProfile with Response = 6.5; Release = 10.0; Drift = 2.0; Brake = 5.5 } }
           { Name = "DAA Sturmfalke"; Role = "Doppel-A · Schnellfregatte"; Art = "sturmfalke"; Price = 0
             Hold = 16; Cruise = 165.0; Laser = 16.0; Handling = 1.6
             BaseHull = 180.0; BaseShield = 180.0; ShieldRate = 18.0
             Difficulty = "Nur mit Code"; StartingCredits = 200
             FlightBrief = "Vier Zwillingstürme und zwei Chen-Chen zur Raketenabwehr schützen die 25 m lange Fregatte. Du steuerst vier Bugrohre. Mit Boost erreichst du 315 m/s."
             Profile = cutterProfile }
           { Name = "DAA Sozialraupe"; Role = "Doppel-A · Schwerer Transporter"; Art = "sozialraupe"; Price = 1250
             Hold = 144; Cruise = 36.0; Laser = 12.0; Handling = 0.62
             BaseHull = 260.0; BaseShield = 120.0; ShieldRate = 15.0
             Difficulty = "Schwertransport"; StartingCredits = 120
             FlightBrief = "Fünf Frachtmodule, drei Zwillingstürme und zwei Chen-Chen zur Raketenabwehr. Die Gelenke dämpfen Asteroidentreffer um 40 %. Plane weite Kurven ein."
             Profile = { cutterProfile with Drift = 1.4 } }
           { Name = "Khar-Vulkath"; Role = "Exotisch · Schwerer Alien-Jäger"; Art = "khar-vulkath"; Price = 380000
             Hold = 8; Cruise = 86.0; Laser = 11.0; Handling = 1.35
             BaseHull = 240.0; BaseShield = 170.0; ShieldRate = 26.0
             Difficulty = "Exotisch"; StartingCredits = 60
             FlightBrief = "Vier Partikelwerfer feuern gemeinsam, jede sechste Salve löst zwei schwere Plasma-Lanzen aus. Der Chitinpanzer stellt sich auf jede Waffe ein, die ihn trifft."
             Profile = { cutterProfile with Response = 6.0; Release = 11.0; Drift = 5.0; Brake = 9.0; Roll = 1.15 } }
           { Name = "Zhir-Ikath"; Role = "Exotisch · Leichter Alien-Jäger"; Art = "zhir-ikath"; Price = 140000
             Hold = 8; Cruise = 98.0; Laser = 13.0; Handling = 1.5
             BaseHull = 60.0; BaseShield = 80.0; ShieldRate = 12.0
             Difficulty = "Exotisch"; StartingCredits = 60
             FlightBrief = "Sechs Klingen schneiden durch das Ziel, kehren um und schneiden auf dem Rückweg härter. Feuer loslassen ruft sie zurück. Der Boost schlägt erst einen Haken in Steuerrichtung."
             Profile = { cutterProfile with Response = 11.0; Release = 15.0; Drift = 7.0; Brake = 12.0; Roll = 1.45 } }
           { Name = "Mhor-Ghalath"; Role = "Exotisch · Alien-Fregatte"; Art = "mhor-ghalath"; Price = 0
             Hold = 40; Cruise = 72.0; Laser = 16.0; Handling = 0.85
             BaseHull = 900.0; BaseShield = 700.0; ShieldRate = 45.0
             Difficulty = "Nur Gefecht"; StartingCredits = 200
             FlightBrief = "Feuer halten lädt den Schlund, sein Strahl schneidet durch alles auf der Bahn. Vier Augen zielen selbst, sechs Junge schwärmen aus und beißen. Die 28 m lange Fregatte dreht träge."
             Profile = { cutterProfile with Response = 4.5; Release = 8.5; Drift = 2.0; Brake = 4.5; Roll = 0.7 } }
           { Name = "Skir-Uzath"; Role = "Exotisch · Alien-Zehrer"; Art = "skir-uzath"; Price = 155000
             Hold = 8; Cruise = 94.0; Laser = 13.0; Handling = 1.4
             BaseHull = 75.0; BaseShield = 70.0; ShieldRate = 10.0
             Difficulty = "Exotisch"; StartingCredits = 60
             FlightBrief = "Feuer halten schießt den Stachel an einer lebenden Sehne. Sitzt er, hängst du am Gegner, saugst ihm den Schild ab und pumpst Gift hinein. Loslassen reißt ihn heraus. Boost holt dich heran."
             Profile = { cutterProfile with Response = 9.0; Release = 13.0; Drift = 5.0; Brake = 10.0; Roll = 1.25 } }
           { Name = "Nesh-Arakath"; Role = "Exotisch · Alien-Netzwerferin"; Art = "nesh-arakath"; Price = 240000
             Hold = 8; Cruise = 90.0; Laser = 10.0; Handling = 1.35
             BaseHull = 140.0; BaseShield = 130.0; ShieldRate = 15.0
             Difficulty = "Exotisch"; StartingCredits = 60
             FlightBrief = "Acht Beine schießen reihum Giftdornen, beim achten Treffer birst das Gift. J wirft ein Netz: Es bremst die Beute und näht eng fliegende Gegner zusammen, dann trifft jeder Schuss alle. Mit gehaltener Bremse bleibt das Netz als Falle stehen."
             Profile = { cutterProfile with Response = 7.5; Release = 12.0; Drift = 4.5; Brake = 9.5; Roll = 1.2 } }
           { Name = "Vrak-Ghulath"; Role = "Exotisch · Alien-Raubwanze"; Art = "vrak-ghulath"; Price = 320000
             Hold = 8; Cruise = 84.0; Laser = 14.0; Handling = 1.3
             BaseHull = 190.0; BaseShield = 110.0; ShieldRate = 14.0
             Difficulty = "Exotisch"; StartingCredits = 60
             FlightBrief = "Der Speichel frisst Schild und Hülle an, bis die Beute mürbe ist. J springt sie an und reißt die Rettungskapsel samt Pilot heraus. Was noch in den Tanks ist, flickt deine Hülle. Drei Kapseln kleben auf deinem Rücken, ihr Harz fängt Treffer ab. Mit gehaltener Bremse schleudert J das leere Schiff auf den nächsten. In Drohnen sitzt niemand, da gibt es nichts zu holen."
             Profile = { cutterProfile with Response = 6.8; Release = 11.5; Drift = 4.5; Brake = 9.0; Roll = 1.15 } } |]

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
        if trading || index >= Daa then text
        else text + " Der erste Gegneranflug beginnt zwölf Sekunden nach dem Start."

    let kits =
        [| { Name = "Serientrimmung"; Effect = "Grundabstimmung des Rumpfs"; Price = 0 }
           { Name = "Kurierdüsen"; Effect = "+12 m/s Reisegeschwindigkeit"; Price = 90 }
           { Name = "Impulsfokus"; Effect = "+25 % Laserschaden · violette Bolzen"; Price = 130 }
           { Name = "Schildrelais"; Effect = "Schild lädt 2 s nach dem letzten Treffer. Serie: 3,5 s."; Price = 150 }
           { Name = "Schnellfeuer-Repetierer"; Effect = "+45 % Feuerrate, −10 % Einzelschaden (+30 % DPS). Ideal gegen Späher & Drohnen."; Price = 190 }
           { Name = "Plasmakanone"; Effect = "+75 % Schaden, langsamere Salve, panzerbrechend (25 % direkt durch Schilde auf Hülle)."; Price = 260 }
           { Name = "Schrot-Streulaser"; Effect = "4 Bolzen pro Salve mit je 62 % Schaden. Das zweite Paar kreuzt sich bei 125 m und streut danach."; Price = 240 }
           { Name = "Raketen-Leitwerk Mk II"; Effect = "+2 Abfangraketen, 9 s statt 16 s Nachladezeit und 52 statt 38 Raketenschaden."; Price = 220 }
           { Name = "Bergungs-Traktorstrahl"; Effect = "+55 m Magnetreichweite auf Erz & Wrackgut sowie +18 m/s Boost-Tempo."; Price = 170 }
           { Name = "Overdrive-Kondensator"; Effect = "+20 % Boost, +5 % Wendigkeit, 2,4 s Schild-Verzögerung und +10 % Laserschaden."; Price = 290 }
           { Name = "Kryo-Disruptor (Forschung)"; Effect = "Unterkühlte Treffer verlangsamen Gegner und blockieren Schildregeneration."; Price = 0 }
           { Name = "Phasen-Railgun (Forschung)"; Effect = "2× Projektiltempo, +115 % Schaden und panzerbrechende Durchschlagskraft."; Price = 0 }
           { Name = "Chen-Chen Gun"; Effect = "Mechanisches MG mit Stahlrauten. Bei Dauerfeuer rund doppelter Hüllenschaden. Schilde nehmen nur ein Viertel der Geschosswirkung auf."; Price = 240 } |]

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

    /// Serienlaser mit Kit, noch ohne Ausbau.
    let kitLaser (hull: HullSpec) kit =
        let kitFactor =
            match kit with
            | 2 -> 1.25
            | RapidBlaster -> 0.90
            | PlasmaCannon -> 1.75
            | ScatterLaser -> 0.62
            | OverdriveCap -> 1.10
            | CryoDisruptor -> 1.12
            | PhaseRailgun -> 2.15
            | ChenChen -> 1.20
            | _ -> 1.0
        hull.Laser * kitFactor

    let laser hull kit level trained = kitLaser hull kit * weaponPower level trained

    /// Verkauft werden die Alien-Jäger nur auf dem Schwarzmarkt. Alles andere braucht einen
    /// Ausrüstungshafen, auch der spätere Wechsel zwischen eigenen Schiffen.
    let served fleet hasUpgrades blackMarket order =
        match order with
        | Hull i when exotic i && not (owns fleet.Owned i) -> blackMarket
        | _ -> hasUpgrades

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
        | Hull i when combatOnly i && not (owns fleet.Owned i) -> Error "Nur in Gefechten"
        | Hull i when exotic i && not (canRefit || owns fleet.Owned i) -> Error "Nur auf dem Schwarzmarkt in Drift-9"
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
