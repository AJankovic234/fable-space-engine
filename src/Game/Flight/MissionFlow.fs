module SpaceEngine.MissionFlow

open SpaceEngine.SceneState
open SpaceEngine.SceneFactory
open SpaceEngine.FlightState

let internal applySectorAtmosphere (scene: Scene) =
    let sector = sectorIndex scene
    scene.World.Customs <- if scene.Trading && scene.Interception.IsNone && sector = 1 && not scene.Blockade.Lifted then Some scene.Sortie else None
    if scene.World.SectorIndex <> sector then
        scene.Pilot.PulseTime <- 0.0
        clearArchiveScan scene
    scene.World.SectorIndex <- sector
    if not (PilotSkills.contains scene.Pilot.Visited sector) then
        scene.Hud.RewardText <- "+1 STACK-PUNKT · SEKTOR ENTDECKT"
        scene.Hud.RewardTime <- 4.0
    PilotSkills.visit scene.Pilot sector
    let atmo = (currentSector scene).Atmosphere
    Lights.setSun scene.Renderer.Lights atmo.SunDir.X atmo.SunDir.Y atmo.SunDir.Z atmo.SunColor.X atmo.SunColor.Y atmo.SunColor.Z
    Lights.setAmbient scene.Renderer.Lights atmo.Ambient.X atmo.Ambient.Y atmo.Ambient.Z
    SkyLight.apply scene.Renderer.Lights sector
    scene.Renderer.ClearColor.[0] <- float32 atmo.ClearColor.X
    scene.Renderer.ClearColor.[1] <- float32 atmo.ClearColor.Y
    scene.Renderer.ClearColor.[2] <- float32 atmo.ClearColor.Z
/// Ob der aktuelle Hafen diesen Werftauftrag ausführt. Der Khar-Vulkath steht nur im Freihafen.
let internal yardServes (scene: Scene) order =
    let port = (currentSector scene).Outpost
    ShipCatalog.served scene.Fleet port.HasUpgrades (port.Kind = FrontierBazaar) order

let internal canAdvance (scene: Scene) = not scene.Trading && scene.Phase = Salvaging && scene.Wave > 0 && scene.Wave < Mission.stages.Length

let internal encounterRoles (scene: Scene) = if scene.Trading then scene.Patrol else (Mission.stage scene.Wave).Enemies

let internal pirateEncounter (scene: Scene) =
    scene.Trading && scene.Sortie.Role = 0 && not (FlightSchool.onRange scene.School.Step) &&
    not (Marauders.engaged scene.Marauders)

let internal tacticalFlight (scene: Scene) =
    scene.School.Step = FlightSchool.Off && scene.Sortie.Role = 0

let internal dockBlocked (scene: Scene) =
    scene.School.Step = FlightSchool.Off && scene.Phase = Fighting &&
    (not scene.Trading || scene.World.Enemies |> Array.exists (fun enemy -> enemy.Alive && Vec3.distance enemy.Position (currentSector scene).Outpost.Position < 230.0))

let internal clearShippingLanes (scene: Scene) =
    let field = scene.World.Asteroids
    for i in field.Count-1 .. -1 .. 0 do
        let o = i*AsteroidField.Stride
        let point = Vec3(float field.Data.[o],float field.Data.[o+1],float field.Data.[o+2])
        if Traffic.inShippingLane scene.Sector point (float field.Data.[o+6]) then
            AsteroidField.remove field i

let internal seedTradeBelt (scene: Scene) =
    // Jeder Sektor hat seine eigene Landschaft; Erz liegt in Nestern weit weg von der Station.
    SectorFields.generate scene.World.Asteroids scene.World.Rng scene.Sector
    clearShippingLanes scene

let internal clearDockingArea (scene: Scene) =
    let sector = sectorIndex scene
    let cruiserPresent = scene.Trading && sector = Blockade.helios && not scene.Blockade.Lifted
    AsteroidField.clearDockingArea sector cruiserPresent scene.World.Asteroids

/// Liegt der Punkt mit `margin` Abstand ausserhalb aller Asteroiden?
let internal isFreeSpace (field: AsteroidField) (x: float) (y: float) (z: float) (margin: float) : bool =
    let d = field.Data
    let mutable free = true

    for i in 0 .. field.Count - 1 do
        let o = i * AsteroidField.Stride
        let dx = float d.[o] - x
        let dy = float d.[o + 1] - y
        let dz = float d.[o + 2] - z
        let reach = float d.[o + 6] + margin

        if dx * dx + dy * dy + dz * dz < reach * reach then
            free <- false

    free

let private spawnEnemyAt (scene: Scene) index position =
    let world = scene.World
    let enemy, brain = world.Enemies.[index], scene.Brains.[index]
    let role = (encounterRoles scene).[index]
    let level = if scene.Trading then (currentSector scene).DangerLevel - 1 else scene.Wave - 1
    EnemyProfiles.configureEncounter enemy role level (not scene.Trading || scene.Sortie.Role <> 0) scene.Interception.IsSome
    // Piraten sitzen selbst in ihren Kleinstjägern, das Kartell lässt sie leer fliegen.
    if pirateEncounter scene then enemy.Juice.Crewed <- true
    brain.Role <- role
    Ship.reset enemy position (Quat.lookRotation (world.Player.Position - position) Vec3.unitY)
    AI.reset brain enemy world.Player.Position
    PilotPersonality.campaign brain.Personality role world.SectorIndex index

/// Verstärkungen kommen mit Abstand und vorwiegend aus dem vorderen Halbraum.
/// Sein Patrouillengebiet ist die aktuelle Position des Spielers - er fliegt
/// also heran und entdeckt ihn dabei.
let internal spawnEnemy (scene: Scene) (index: int) =
    let world = scene.World
    let rng = world.Rng
    let player = world.Player
    let mutable position = player.Position
    let mutable attempts = 0
    let mutable placed = false

    // Am Überfallpunkt liegen die Nox schon hinter den Trümmern, nur ihr Sprecher zeigt sich.
    if scene.Interception.IsSome then
        match CombatDoctrine.lair world player (encounterRoles scene) index with
        | Some post ->
            position <- post
            placed <- true
        | None -> ()

    while not placed && attempts < 12 do
        let angle = float index * 2.39996 + rng.Range(-0.25, 0.25)
        let local = Vec3(sin angle * 0.9, rng.Range(-0.22, 0.22), -0.7 - abs (cos angle) * 0.5)
        let direction = Quat.rotateVec3 player.Rotation (Vec3.normalize local)
        position <-
            match if scene.OuterFlight.Engaged then OuterRoutes.threat scene.Sector world.Time |> Option.map fst
                  else SectorOps.anchor sectorOps scene.Sector with
            // Einsätze der Sektorlage: die Gegner sind schon am Einsatzort.
            | Some point ->
                let d = rng.UnitVector()
                point + Vec3(d.X, d.Y * 0.35, d.Z) * rng.Range(110.0, 220.0)
            | None -> player.Position + direction * rng.Range(320.0, 440.0)
        placed <- isFreeSpace world.Asteroids position.X position.Y position.Z 30.0
        attempts <- attempts + 1

    // In den Missionen tritt AETHER als Wand an. Der gewürfelte Platz oben bleibt der Ersatz.
    if not scene.Trading && scene.Interception.IsNone then
        match CombatDoctrine.muster world (fun i -> scene.Brains.[i].Role) (fun i -> scene.Brains.[i].Order.Leader) (encounterRoles scene).[index] with
        | Some post when isFreeSpace world.Asteroids post.X post.Y post.Z 14.0 -> position <- post
        | _ -> ()
    spawnEnemyAt scene index position

/// Schließt einen laufenden Einsatz der Sektorlage ab: Prämie, Dank und Meldung.
/// false, wenn kein Einsatz lief (dann war es die Einflugpatrouille).
let internal finishSectorOp (scene: Scene) =
    match SectorOps.complete sectorOps scene.Sector with
    | Some op ->
        if op.Reward > 0 then Economy.earn scene.Wallet op.Reward false
        if op.Kind <> OpKind.Flotsam then
            let ship = scene.World.Player
            let drop = ship.Position + Quat.rotateVec3 ship.Rotation (Vec3(0.0, 0.0, -28.0))
            for kind, count in op.Loot do Salvage.spawn scene.Pickups drop kind count
        let title, thanks =
            match op.Kind with
            | OpKind.Lifeboat -> "KAPSEL STABILISIERT", "Notsauerstoff gekoppelt. Die Sanitätsfähre hat die Position."
            | OpKind.Distress -> "BESATZUNG GERETTET", "Die Crew schießt dir Reicherz herüber."
            | OpKind.Bounty -> "KOPFGELD KASSIERT", "Nav-Daten aus dem Bordrechner des Anführers."
            | OpKind.Flotsam -> "TREIBGUT GESICHERT", "Container einsammeln, bevor sie abtreiben."
        Hud.notify scene.Hud title ((if op.Reward > 0 then "+" + string op.Reward + " CR · " else "") + thanks) 5.0
        Sound.sectorClear scene.Sound
        scene.SaveDirty <- true
        true
    | None -> false

/// Sektorlage im ruhigen Handelsflug: Lagebild beim Betreten, neue Einsätze, Auslösung vor Ort.
let private updateSectorOps (scene: Scene) dt =
    let sector = currentSector scene
    let ship = scene.World.Player
    match SectorOps.tick sectorOps scene.Sector sector.DangerLevel ship.Position dt with
    | OpSignal.Quiet -> ()
    | OpSignal.Arrived label -> Hud.notify scene.Hud ("LAGEBILD · " + sector.Name) label 4.5
    | OpSignal.Offered op ->
        scene.SaveDirty <- true
        // Gütsel: Ein neuer Einsatz ist erst ein unklares Signal; Titel und Entfernung bringt die Peilung.
        if Discovery.signalNamed op then
            Hud.notify scene.Hud op.Title (op.Detail + " · " + string (int (Vec3.distance op.Position ship.Position)) + " m") 6.0
        else
            Hud.notify scene.Hud "UNKLARES SIGNAL" (Discovery.signalSense op + " · Nase darauf halten zum Peilen") 6.0
        Sound.scannerPing scene.Sound
    | OpSignal.Engaged op ->
        if op.Kind = OpKind.Flotsam then
            for kind, count in op.Loot do Salvage.spawn scene.Pickups op.Position kind count
        if op.Roster.Length = 0 then finishSectorOp scene |> ignore
        else
            scene.SaveDirty <- true
            scene.Patrol <- op.Roster
            scene.Spawned <- min 2 op.Roster.Length
            for i in 0 .. scene.Spawned - 1 do spawnEnemy scene i
            scene.EnemiesAlive <- scene.Spawned
            scene.SpawnTimer <- 8.0
            scene.Phase <- States.fighting
            let hint =
                match op.Kind with
                | OpKind.Lifeboat -> op.Detail
                | OpKind.Distress -> "Die Besatzung liegt unter Beschuss · 100 CR je Abschuss · X bremst."
                | OpKind.Bounty -> "Der Anführer hat dich erfasst · Prämie, wenn sein Verband fällt."
                | OpKind.Flotsam -> "Plünderer im Anflug · Container einsammeln und verteidigen."
            if sectorOps.Inbound then
                Hud.notify scene.Hud "ABFANGROTTE · PIRATEN" "Die Rotte verlässt ihre Position und kommt auf dich zu. Hafenanflug oder Gefecht." 5.0
            else Hud.notify scene.Hud op.Title hint 4.5
            Sound.pirateAmbush scene.Sound

/// Die stillen Kontakte starten von ihren Liegeplätzen. Ist inzwischen ein Brocken
/// dorthin gedriftet, weichen sie senkrecht aus. Kein Verbrauch des Welt-Zufalls.
let private springAmbush (scene: Scene) index (site: Marauders.Hideout) =
    let world = scene.World
    let positions =
        site.Berths |> Array.choose (fun berth ->
            let rec clear step =
                let dy = float ((step + 1) / 2) * (if step % 2 = 0 then -42. else 42.)
                let p = berth + Vec3.up * dy
                if Vec3.distanceSq p world.Player.Position > 90. * 90. &&
                   isFreeSpace world.Asteroids p.X p.Y p.Z 24. then Some p
                elif step < 12 then clear (step + 1)
                else None
            clear 0)
    if positions.Length = site.Roster.Length then
        scene.Marauders <- Marauders.engage scene.Marauders index
        scene.Lookout <- -1
        scene.Patrol <- site.Roster
        scene.Spawned <- positions.Length
        Array.iteri (spawnEnemyAt scene) positions
        scene.EnemiesAlive <- scene.Spawned
        scene.SpawnTimer <- 0.
        scene.Phase <- States.fighting
        scene.SaveDirty <- true
        Hud.notify scene.Hud "MARAUDER · FRAKTIONSLOS"
            (sprintf "%d bewaffnete Umbauten bei %s. Weit abdrehen oder die Gruppe stellen." scene.Spawned site.Name) 5.
        Sound.waveStart scene.Sound

/// Lokale Einsätze und Außenhinterhalte teilen sich denselben Gefechtszustand.
let internal updateTradeEncounters (scene: Scene) dt =
    let sector, pos = scene.Sector, scene.World.Player.Position
    if OuterRoutes.triggers sector scene.World.Time pos scene.OuterFlight then
        SectorOps.reset sectorOps
        scene.OuterFlight <- { scene.OuterFlight with Sprung = scene.OuterFlight.Sprung ||| (1 <<< sector); Engaged = true }
        scene.Patrol <- OuterRoutes.defenders sector
        scene.Spawned <- scene.Patrol.Length
        for i in 0 .. scene.Spawned - 1 do spawnEnemy scene i
        scene.EnemiesAlive <- scene.Spawned
        scene.Phase <- States.fighting
        scene.SpawnTimer <- 0.
        scene.SaveDirty <- true
        let title =
            match sector with
            | 5 -> "REGISTERPATROUILLE · Kennung erfasst"
            | 7 -> "HINTERHALT · Triebwerke im Konvoi"
            | _ -> "HINTERHALT · Falsches Zollfeuer"
        Hud.notify scene.Hud title "Die Rotte sichert den Fundort. Über einen Kilometer Abstand gewinnen oder den Kontakt ausfechten." 5.
        Sound.pirateAmbush scene.Sound
    else
        let previous = scene.Lookout
        let index = Marauders.lookout sector scene.Marauders previous pos
        scene.Lookout <- index
        if index >= 0 then
            let site = (Marauders.sites sector).[index]
            if Marauders.triggers site scene.World.Player then springAmbush scene index site
            elif previous <> index then
                if Situations.isTarget scene.Economy sector index then
                    Hud.notify scene.Hud "RESTWÄRME · ZIEL DER LAGE"
                        (site.Name + " · Hier liegen die Räuber aus dem Hafenfunk. Wer sie stellt, erhält die Dankprämie.") 4.5
                else
                    Hud.notify scene.Hud "RESTWÄRME · KEINE KENNUNG"
                        (site.Name + " · Mehrere kalte Antriebe. Ein Arbeitslicht blinkt. Weiträumig umfliegen.") 4.5
                Sound.scannerPing scene.Sound
        if scene.Phase = Salvaging && Vec3.distance pos (currentSector scene).Outpost.Position < Universe.reach sector then
            updateSectorOps scene dt

/// Neue Abschnitte haben feste gemischte Verbände und zeitversetzte Verstärkung.
let internal startWave (scene: Scene) =
    scene.SaveDirty <- true
    scene.Wave <- scene.Wave + 1
    clearDockingArea scene
    applySectorAtmosphere scene
    let stage = Mission.stage scene.Wave
    scene.Spawned <- min 3 stage.Enemies.Length
    scene.SpawnTimer <- 5.0
    for i in 0 .. scene.Spawned - 1 do
        spawnEnemy scene i
    scene.EnemiesAlive <- scene.Spawned
    scene.Phase <- States.fighting
    scene.Hud.Objective <- stage.Objective
    scene.Hud.StageName <- stage.Name
    if stage.Enemies.[0] = EnemyRole.Commander then
        scene.SovereignWarningArmed <- true
        Sound.capitalHornAt scene.Sound scene.World.Enemies.[0].Position
        Sound.capitalComm scene.Sound 2
    else Sound.waveStart scene.Sound
    Hud.notify scene.Hud ("SEKTOR " + string scene.Wave + " / 6") stage.Hint 5.0

let internal finishGame (scene: Scene) (won: bool) =
    Shop.hide scene.Shop
    let isBest = scene.Score > scene.Best
    if isBest then
        scene.Best <- scene.Score
        saveBest scene.Best
        Hud.setBest scene.Hud scene.Best
    scene.Hud.ResultVictory <- won
    Hud.setResult scene.Hud scene.Score scene.Wave scene.Kills scene.Best isBest
    if scene.Trading then
        scene.Hud.ResultDetailText <- string scene.Trips + " Reisen · " + string (int scene.TradeProfit) + " CR Handelsergebnis · " + string scene.Kills + " Abschüsse"
    if won then Sound.waveCleared scene.Sound else Sound.gameOver scene.Sound
    setState scene (if won then States.victory else States.gameOver)

/// Der Sektor ist erst ohne lebende UND ohne ausstehende Gegner abgeschlossen.
let internal completeWave (scene: Scene) =
    Squadron.reset scene.Squadron scene.World
    scene.SaveDirty <- true
    let bonus = 250 * scene.Wave
    scene.Score <- scene.Score + bonus
    scene.World.Lasers.Count <- 0
    scene.Hud.BannerTime <- 0.0
    scene.Hud.Combo <- 1
    scene.Hud.ComboTimer <- 0.0
    scene.Accumulator <- 0.0
    if scene.Wave = Mission.stages.Length then
        scene.Score <- scene.Score + 2000
        finishGame scene true
    else
        Sound.waveCleared scene.Sound
        scene.World.Player.Hull <- min scene.World.Player.MaxHull (scene.World.Player.Hull + 25.0)
        scene.World.Player.Shield <- scene.World.Player.MaxShield
        scene.Phase <- States.salvaging
        scene.Hud.Objective <- "Erz bergen, Station anfliegen und Fracht verkaufen."
        Hud.notify scene.Hud "SEKTOR GESICHERT" "Freie Bergung · Stationsmarker folgen · Im Andockradius [B] drücken. +25 Hülle." 5.0

let internal heliosBlockaded (scene: Scene) = scene.Blockade.Started && not scene.Blockade.Lifted

/// Torfrachter gesperrter Linien warten am Tor (WIRTSCHAFT_2601AE.md, Stufe 4). arrived: Der Spieler ist
/// eben in den Sektor gekommen, Wartende stehen schon dort.
let internal holdGateFreighters (scene: Scene) arrived =
    Traffic.hold scene.Traffic.Holds scene.Sector scene.World.Time (Situations.gateHolds scene.Economy scene.Sector) arrived

/// Streiks und Dankprämien kommen als Meldung, Lagen als Hafenfunk. Der Hafenfunk reiht sich
/// in die Funkwarteschlange ein und verdrängt keine andere Meldung.
let internal announceEconomy (scene: Scene) (events: SituationEvent list) =
    for event in events do
        match event with
        | Labour (StrikeBegan m) ->
            Hud.notify scene.Hud "STREIK" (Universe.sectors.[m].Outpost.Name + " · Der Schichtbund legt die Arbeit nieder, bis Rationen, Medizin und Luft wieder reichen.") 6.0
        | Labour (StrikeEnded m) ->
            Hud.notify scene.Hud "STREIK BEENDET" (Universe.sectors.[m].Outpost.Name + " · Die Schicht fährt wieder an.") 5.0
        | Thanked (market, credits, reason) ->
            Economy.earn scene.Wallet credits true
            scene.TradeProfit <- scene.TradeProfit + float credits
            Hud.notify scene.Hud (sprintf "DANKPRÄMIE · +%d CR" credits) (Universe.sectors.[market].Outpost.Name + " · " + reason) 5.0
            Sound.tradeProfit scene.Sound
        | _ -> ()
        match event with
        | Labour _ -> ()
        | _ -> scene.SaveDirty <- true
        match Situations.radio event with
        | Some (callsign, text, aether) ->
            let line =
                { Faction = (if aether then RadioFaction.Aether else RadioFaction.Civilian)
                  Callsign = callsign; Text = text; AudioKey = ""; Pan = 0.0; CleanFilter = aether }
            scene.RadioPending <- scene.RadioPending @ [ line ]
        | None -> ()
    if events |> List.exists (function Began _ | Ended _ -> true | _ -> false) then holdGateFreighters scene false

/// AETHER-Zoll: Morgenlicht fest, Kronwerk nach Flaggenrecht. Nur im Handelsflug, die Kampagne bleibt zollfrei.
let internal tradeTerms (scene: Scene) =
    { SignalLevel = PilotSkills.level scene.Pilot 0; FixerLevel = PilotSkills.level scene.Pilot 1
      Duties = if scene.Trading then Customs.duties (NordermuendRules.customsShare scene.Time) else [||] }

let internal canTrain (scene: Scene) =
    scene.Trading && scene.Sector = 0 && scene.Phase = Salvaging && scene.Sortie.Role = 0

let internal fitBattery (scene: Scene) =
    scene.DaaTurrets <- ShipCatalog.turretMounts scene.Fleet.Active |> Array.map (fun _ -> Turret.create ())

let internal resetTurrets (scene: Scene) =
    Turret.reset scene.Turret
    fitBattery scene
