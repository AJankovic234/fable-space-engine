namespace SpaceEngine

/// Eine überschaubare Mission statt unendlich wachsender Gegnerwerte.
type MissionStage =
    { Name: string
      Objective: string
      Hint: string
      Enemies: EnemyRole[] }

[<RequireQualifiedAccess>]
module Mission =
    let stages =
        [| { Name = "GÜTSEL"
             Objective = "Räume die erste Patrouille aus dem Sprungkorridor."
             Hint = "Drohnen feuern im Schwarm gleichzeitig. Mit T ein Ziel wählen und der Vorhaltemarke folgen."
             Enemies = [| EnemyRole.Drone; EnemyRole.Drone; EnemyRole.Drone; EnemyRole.Scout |] }
           { Name = "SPÄHERNETZ"
             Objective = "Fange die Späher ab, bevor du weiter vorrückst."
             Hint = "Späher kommen von der Seite, ziehen vorbei und setzen sich ab. Triff sie im Anflug."
             Enemies = [| EnemyRole.Scout; EnemyRole.Drone; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Drone; EnemyRole.Scout |] }
           { Name = "BLOCKADE"
             Objective = "Zerschlage die Kanonenboote und ihre Eskorte."
             Hint = "Glüht das Bugrohr rot, flieg quer zum Strahl oder geh hinter einem Asteroiden in Deckung."
             Enemies = [| EnemyRole.Gunship; EnemyRole.Drone; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Drone; EnemyRole.Gunship; EnemyRole.Scout; EnemyRole.Drone |] }
           { Name = "SCHWERES GESCHWADER"
             Objective = "Schalte die Bomber im inneren Asteroidenfeld aus."
             Hint = "Bomber zielen beim Aufglühen auf deinen Kurs. Danach die Richtung wechseln."
             Enemies = [| EnemyRole.Bomber; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Drone; EnemyRole.Gunship; EnemyRole.Scout; EnemyRole.Bomber; EnemyRole.Drone; EnemyRole.Drone; EnemyRole.Scout |] }
           { Name = "LETZTE VERTEIDIGUNG"
             Objective = "Öffne den Zugang zur feindlichen Kommandozentrale."
             Hint = "Erst leichte Ziele abbauen. Jeder Abschuss gibt Schildenergie zurück."
             Enemies = [| EnemyRole.Gunship; EnemyRole.Scout; EnemyRole.Drone; EnemyRole.Bomber; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Gunship; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Bomber; EnemyRole.Drone; EnemyRole.Scout |] }
           { Name = "MORGENLICHT"
             Objective = "Zerstöre das Kommandoschiff und die gesamte Eskorte."
             Hint = "Die Korvette kämpft in drei Phasen und ruft Eskorte. Nach jedem Aufglühen den Kurs wechseln."
             Enemies = [| EnemyRole.Commander; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Drone; EnemyRole.Gunship; EnemyRole.Scout; EnemyRole.Bomber; EnemyRole.Drone; EnemyRole.Scout; EnemyRole.Gunship; EnemyRole.Drone; EnemyRole.Bomber; EnemyRole.Scout; EnemyRole.Drone |] } |]

    let stage (wave: int) = stages.[max 0 (min (stages.Length - 1) (wave - 1))]

    let resetPlayer (ship: Ship) =
        ship.BrakeAssist <- 1.0
        ship.MaxHull <- ShipCatalog.hulls.[0].BaseHull
        ship.MaxShield <- ShipCatalog.hulls.[0].BaseShield
        ship.ShieldRate <- ShipCatalog.hulls.[0].ShieldRate
        ship.ShieldRechargeDelay <- Combat.ShieldRegenDelay
        ship.LaserDamage <- CombatCore.standardLaser.Damage
        ship.BaseLaser <- ship.LaserDamage
        ship.WeaponPower <- 1.0
        ship.Cooling <- 1.0
        ship.Frame <- ShipCatalog.frame ShipCatalog.hulls.[0]
        ship.Systems.Downtime <- 1.0
        ship.FireInterval <- CombatCore.standardLaser.Interval
        Ship.configureHull ship false false false false
        ship.PiercingShots <- false
        ship.ShotEffect <- ShipBreakup.Cause.Laser
        ship.ScatterShots <- false
        ship.BoltSpeedScale <- 1.0
        ship.CruiseSpeed <- Ship.cutterCruise
        ship.BoostSpeed <- Ship.cutterBoost
        ship.MaxPitchRate <- Ship.cutterPitch
        ship.MaxYawRate <- Ship.cutterYaw
        ship.MaxRollRate <- Ship.cutterRoll

    let fit (ship: Ship) (modules: int[]) pilot fleet maxHull maxShield =
        let hull = ShipCatalog.hulls.[fleet.Active]
        ship.Hull <- ShipCatalog.transfer ship.Hull ship.MaxHull maxHull
        ship.Shield <- ShipCatalog.transfer ship.Shield ship.MaxShield maxShield
        ship.MaxHull <- maxHull
        ship.MaxShield <- maxShield
        let daa = fleet.Active = ShipCatalog.Daa
        let raupe = fleet.Active = ShipCatalog.Raupe
        let khar = fleet.Active = ShipCatalog.Khar
        let zhir = fleet.Active = ShipCatalog.Zhir
        let mhor = fleet.Active = ShipCatalog.Mhor
        let skir = fleet.Active = ShipCatalog.Skir
        let nesh = fleet.Active = ShipCatalog.Nesh
        let vrak = fleet.Active = ShipCatalog.Vrak
        // Die Kapseln auf dem Rücken überstehen jeden Umbau in der Werft.
        let captives = ship.Vrak |> Option.map VrakSystems.captives
        let trained = PilotSkills.level pilot 2 >= 1
        let turns = hull.Handling * ShipCatalog.handlingMultiplier fleet.Kit * (if trained then ShipCatalog.trainedTurn else 1.0)
        ship.BaseLaser <- ShipCatalog.kitLaser hull fleet.Kit
        ship.WeaponPower <- ShipCatalog.weaponPower modules.[0] trained
        ship.Cooling <- 1.0
        ship.LaserDamage <- ship.BaseLaser * ship.WeaponPower
        ship.Frame <- ShipCatalog.frame hull
        ship.Systems.Downtime <- ShipCatalog.downtime modules.[2]
        ship.FireInterval <- ShipCatalog.hullInterval fleet.Active fleet.Kit
        Ship.configureHull ship daa raupe khar zhir
        if mhor then Ship.configureMother ship
        if skir then Ship.configureStinger ship
        if nesh then Ship.configureWeaver ship
        if vrak then
            Ship.configureSucker ship
            captives |> Option.iter (VrakSystems.restore ship.Vrak.Value)
        ship.PiercingShots <- ShipCatalog.piercing fleet.Kit
        ship.ShotEffect <- ShipCatalog.hullEffect fleet.Active fleet.Kit
        ship.ScatterShots <- ShipCatalog.scatter fleet.Kit
        ship.BoltSpeedScale <- ShipCatalog.hullBoltSpeed fleet.Active fleet.Kit
        ship.ShieldRechargeDelay <- ShipCatalog.hullDelay fleet.Active fleet.Kit
        ship.ShieldRate <- hull.ShieldRate
        let profile = hull.Profile
        ship.MaxPitchRate <- Ship.cutterPitch * turns * profile.Pitch
        ship.MaxYawRate <- Ship.cutterYaw * turns * profile.Yaw
        ship.MaxRollRate <- Ship.cutterRoll * turns
        ship.RollAgility <- profile.Roll
        ship.TurnResponse <- profile.Response
        ship.TurnRelease <- profile.Release
        ship.DriftDamping <- profile.Drift
        ship.BrakeDamping <- profile.Brake
        ship.CruiseSpeed <- ShipCatalog.cruise hull fleet.Kit trained
        let boost = if daa then 150.0 elif raupe then 24.0 elif khar then 95.0 elif zhir then 88.0 elif mhor then 58.0 elif skir then 92.0 elif nesh then 90.0 elif vrak then 92.0 else Ship.cutterBoost
        ship.BoostSpeed <- ShipCatalog.boostSpeedFor boost fleet.Kit
        ship.BrakeAssist <- ShipCatalog.brakeAssist fleet.Active trained

    let applyLoadout ship (modules: int[]) pilot fleet =
        let hull = ShipCatalog.hulls.[fleet.Active]
        fit ship modules pilot fleet (ShipCatalog.hullStrength hull modules.[2]) (ShipCatalog.shieldCapacity hull modules.[1])

    let applyPilot ship modules pilot = applyLoadout ship modules pilot (ShipCatalog.create ())

    // Der Leihbomber hat eigene Werte. Das Spielerschiff bleibt während des Einsatzes geparkt.
    let bomberHull = 100.0
    let bomberShield = 100.0
    let configureBomber (ship: Ship) =
        Ship.configureHull ship false false false false
        ship.ShotEffect <- ShipBreakup.Cause.Laser
        ship.BoostSpeed <- Ship.cutterBoost
        ship.BrakeAssist <- 1.0
        ship.ShieldRechargeDelay <- Combat.ShieldRegenDelay
        ship.CruiseSpeed <- 46.0
        ship.MaxYawRate <- 0.87
        ship.MaxPitchRate <- 0.94
        ship.LaserDamage <- 11.0
        ship.BaseLaser <- 11.0
        ship.WeaponPower <- 1.0
        ship.Cooling <- 1.0
        ship.Frame <- bomberHull + bomberShield
        ship.Systems.Downtime <- 1.0
        ship.MaxHull <- bomberHull
        ship.MaxShield <- bomberShield
        ship.ShieldRate <- Combat.ShieldRegenRate

    /// Genau einmal beim Verlassen der Werkstatt aufrufen. Stufen gelten nur für diesen Flug.
    let applyUpgrade (ship: Ship) (levels: int[]) (choice: int) =
        if choice >= 0 && choice < 3 then
            let level = levels.[choice]
            levels.[choice] <- level + 1
            // Nur den Zuwachs einbauen. Rumpf, Kit, Ausbildung und Forschung bleiben erhalten.
            let plating = if choice = 2 then ship.Frame * ShipCatalog.hullStep else 0.0
            match choice with
            | 0 ->
                ship.WeaponPower <- ship.WeaponPower + ShipCatalog.laserStep
                ship.LaserDamage <- ship.BaseLaser * ship.WeaponPower
            | 1 -> ship.MaxShield <- ship.MaxShield + ship.Frame * ShipCatalog.shieldStep
            | _ ->
                ship.MaxHull <- ship.MaxHull + plating
                ship.Systems.Downtime <- ship.Systems.Downtime - ShipCatalog.downtimeStep
            ship.Hull <- min ship.MaxHull (ship.Hull + 35.0 + plating)
            ship.Shield <- ship.MaxShield
            ship.ShieldDelay <- 0.0
            ship.Overdrive <- 0.0
