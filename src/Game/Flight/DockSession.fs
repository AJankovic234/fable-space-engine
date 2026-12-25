module SpaceEngine.DockSession

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.MissionFlow

let internal clearScreen (scene: Scene) =
    CrewFlight.clearEncounter scene
    scene.OuterFlight <- { scene.OuterFlight with Engaged = false }
    scene.Marauders <- Marauders.finish scene.Marauders
    scene.Lookout <- -1
    for enemy in scene.World.Enemies do enemy.Alive <- false
    scene.World.Lasers.Count <- 0
    scene.Patrol <- Array.empty
    scene.Spawned <- 0
    scene.EnemiesAlive <- 0
    scene.Phase <- States.salvaging
    scene.Hud.Target <- -1
    resetTurrets scene

let internal endSchool (scene: Scene) =
    if FlightSchool.onRange scene.School.Step then
        clearScreen scene
        scene.Hud.ManualLock <- false
    scene.School.Step <- FlightSchool.Off
    CrewFlight.launch scene
    scene.SaveDirty <- true
    Hud.showSchool FlightSchool.Off

[<Emit("Promise.all($1.map(id => $0.warm(id))).then(() => $2())")>]
let private whenLoaded (api: obj) (ids: string array) (run: unit -> unit) : unit = jsNative

/// Zählt mit, welches Gespräch gerade läuft. Eine ältere Seite spricht dann nicht mehr weiter.
let mutable private talk = 0

let private hush () =
    talk <- talk + 1
    let api = PrologueAudio.prologAudio ()
    if not (isNull api) then api?stopVoice()

/// Eine Seite wird gesprochen, Zeile für Zeile, bis jemand antwortet oder geht.
let private speak (scene: Scene) answer page =
    talk <- talk + 1
    let mine = talk
    let clips = DockDialogue.spoken answer page
    let api = PrologueAudio.prologAudio ()
    if clips.Length > 0 && not scene.Sound.Muted && not (isNull api) then
        let rec say i =
            if i < clips.Length && mine = talk then
                let who, id, seconds = clips.[i]
                // Vier ist man selbst und klingt nah, Claire sitzt ein paar Schritte weiter in der Halle.
                if who = "Vier" then api?tryVoice(id, 0., true, 0) else api?tryVoice(id, 0.12, true, 4)
                window.setTimeout ((fun () -> say (i+1)), int ((seconds+0.4)*1000.)) |> ignore
        whenLoaded api (clips |> Array.map (fun (_,id,_) -> id)) (fun () -> say 0)

let private dialoguePage (scene: Scene) =
    if scene.Trading then DockDialogue.current (scene.Sector = 0) scene.Dialogue else None

let rec private refreshDialogue (scene: Scene) =
    let page = dialoguePage scene
    let select (reply: DockDialogue.Reply) =
        scene.Dialogue <- reply.Next
        scene.SaveDirty <- true
        refreshDialogue scene
        speak scene reply.Text (dialoguePage scene)
    let opened () =
        DockContact.pauseForDialogue scene.Contact
        speak scene "" page
    DialogueUi.refresh page opened hush select

let internal refreshShop (scene: Scene) =
    refreshDialogue scene
    // Marktwissen: Am Dock hält der Spieler die Kurse fest, auch nach jedem eigenen Handel, und liest den Kursaushang.
    if scene.Trading && scene.State = Refitting then Situations.learn scene.Economy scene.Markets (sectorIndex scene)
    let training = document.getElementById "school-replay"
    if canTrain scene then training.removeAttribute "hidden" else training.setAttribute ("hidden","")
    (document.getElementById "open-star-map").hidden <- not scene.Trading
    SkillUi.refresh scene.Skills scene.Pilot true
    ResearchUi.refresh scene.ResearchUi scene.Research (currentSector scene).Id scene.Pilot.Relics scene.Wallet scene.Cargo scene.Trading
    DockContact.refreshArchive scene.Contact scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
    let terms = tradeTerms scene
    Shop.refresh scene.Shop terms scene.Wallet scene.Upgrades scene.Cargo scene.Markets.[sectorIndex scene] (currentSector scene).Outpost (canAdvance scene) scene.Fleet
    Shop.refreshEconomy scene.Shop scene.Trading (Situations.report scene.Economy (heliosBlockaded scene) scene.Markets (sectorIndex scene))
    Shop.refreshRepair scene.Shop terms scene.Wallet scene.Cargo scene.World.Player (currentSector scene).Outpost
    let trained = PilotSkills.level scene.Pilot 2 >= 1
    ShipyardUi.refreshEquipment scene.Fleet scene.Upgrades trained scene.Research
    ShipyardUi.refresh scene.Shop.Shipyard scene.Fleet scene.Cargo scene.Wallet.Credits (yardServes scene) scene.Trading scene.Upgrades trained scene.Research
    FreightUi.refresh scene.Shop.FreightDesk scene.Cargo (sectorIndex scene) scene.Trading terms scene.Blockade.EscortPort scene.Wallet.Credits
        (if scene.Trading then Freight.lineOffers scene.Economy scene.Markets (sectorIndex scene) else [||])
        (if scene.Trading then Freight.shadowOffers scene.Markets (sectorIndex scene) else [||])
        (fun port tonnes -> Customs.scan scene.Economy (NordermuendRules.customsShare scene.Time) terms.FixerLevel port tonnes)
    (document.getElementById "route-hint").hidden <- scene.Trading && scene.Cargo.Freight.IsSome
    let origin = sectorIndex scene
    let nextPort = StarMap.nextPort origin scene.CourseTarget scene.CourseVia
    Shop.refreshRoutes scene.Shop terms scene.Wallet scene.Cargo scene.Markets origin scene.Trading scene.TradeProfit scene.Blockade nextPort scene.Economy
    BlockadeUi.refresh scene.Yard scene.Blockade scene.Trading origin scene.Wallet scene.Cargo scene.Markets
    CrewUi.refresh scene.CrewUi scene.Crew scene.Trading origin scene.Wallet.Credits (KestrelWake.current ()) scene.Poi scene.Blockade.Lifted

let internal handleCrew (scene: Scene) request =
    if scene.Trading && scene.State = Refitting then
        let result =
            match request with
            | CrewUi.BuyBase port when port = scene.Sector -> Crew.buyBase scene.Crew port scene.Wallet.Credits
            | CrewUi.BuyBase _ -> None
            | CrewUi.Manage (id,action) ->
                Crew.act scene.Crew (KestrelWake.current ()) scene.Poi scene.Sector scene.Wallet.Credits id action
        match result with
        | None ->
            scene.CrewUi.Notice <- "Diese Aktion ist gerade nicht möglich."
            Sound.uiError scene.Sound
        | Some (amount, message) ->
            if amount > 0 then Economy.earn scene.Wallet amount false
            elif amount < 0 then scene.Wallet.Credits <- scene.Wallet.Credits + amount
            scene.CrewUi.Notice <- message
            scene.SaveDirty <- true
            Sound.uiClick scene.Sound
        refreshShop scene
        match request,result with
        | CrewUi.BuyBase _,Some _ -> (document.getElementById "tab-crew").click ()
        | _ -> ()

let internal openStarMap (scene: Scene) skills =
    if scene.Rescue.IsNone && (scene.Trading || (skills && scene.State = Refitting)) && scene.World.Player.Alive && not scene.Saves.Visible && not (StarMap.visible ())
       && (scene.State = Playing || scene.State = Paused || scene.State = Refitting) then
        let docked = scene.State = Refitting
        let dockPort = if docked then Some (currentSector scene).Outpost.Id else None
        SkillUi.refresh scene.Skills scene.Pilot docked
        DockContact.openArchive scene.Contact dockPort scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
        Sound.clearRadio scene.Sound
        scene.Input.UiMode <- true
        Input.reset scene.Input
        document.exitPointerLock()
        let setCourse target via =
            scene.CourseTarget <- target
            scene.CourseVia <- via
            scene.SaveDirty <- true
        let close () =
            scene.Input.UiMode <- docked
            Input.reset scene.Input
            scene.Input.FocusLost <- false
            if docked then
                DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
                refreshShop scene
            else DockContact.leave scene.Contact
        let watch = Attendance.watch scene.Watch.Seed scene.World.Time
        let pin id key =
            scene.Poi <- { scene.Poi with Pinned = id; SurveyPin = key }
            scene.SaveDirty <- true
        let follow id =
            Adventures.reset ()
            scene.Poi <- {scene.Poi with Adventure=id}
            scene.SaveDirty <- true
        StarMap.show skills scene.Trading ShipCatalog.hulls.[scene.Fleet.Active] scene.Sector scene.Cargo
            (if scene.Trading then MarketKnowledge.view scene.Economy scene.Markets (sectorIndex scene) else scene.Markets) (fun () -> tradeTerms scene) scene.Blockade (Situations.chart scene.Economy) watch scene.CourseTarget scene.CourseVia setCourse scene.Poi pin follow close

let internal applyPlayerStats (scene: Scene) =
    Research.applyLoadout scene.Research scene.World.Player scene.Upgrades scene.Pilot scene.Fleet

let internal syncMissileRack (scene: Scene) =
    scene.Missiles.Mounts <- MissileVisuals.mounts scene.Fleet.Active
    Missiles.configure scene.Missiles
        (scene.Fleet.Kit = ShipCatalog.MissilePod)
        (Economy.hasAddon scene.Wallet Economy.AddonMissileLoader)
    Missiles.applyResearch scene.Missiles
        (Research.has scene.Research Research.CapacitorCooling)
        (Research.has scene.Research Research.SwarmMissiles)
    if scene.Fleet.Active = ShipCatalog.Khar || scene.Fleet.Active = ShipCatalog.Mhor then Missiles.loadSpores scene.Missiles
    // Leitwerk, Nachlader und Kühlung helfen auch den Spinndrüsen.
    scene.World.Player.Nesh |> Option.iter (fun weaver ->
        NeshSystems.provision weaver
            (scene.Fleet.Kit = ShipCatalog.MissilePod)
            (Economy.hasAddon scene.Wallet Economy.AddonMissileLoader)
        if Research.has scene.Research Research.CapacitorCooling then weaver.SpinTime <- weaver.SpinTime * 0.85)
    // Und dem Rüssel.
    scene.World.Player.Vrak |> Option.iter (fun hunter ->
        VrakSystems.provision hunter
            (scene.Fleet.Kit = ShipCatalog.MissilePod)
            (Economy.hasAddon scene.Wallet Economy.AddonMissileLoader)
        if Research.has scene.Research Research.CapacitorCooling then hunter.Recovery <- hunter.Recovery * 0.85)

/// Zoll-Scan beim Andocken in Morgenlicht oder Kronwerk mit Schattenfracht an Bord (Customs.scan, Freight.confiscate).
let private inspectShadow (scene: Scene) =
    match scene.Cargo.Freight with
    | Some job when Freight.isShadow job && Customs.isPort scene.Sector ->
        let good = job.Load.Value.Good
        let chance = Customs.scan scene.Economy (NordermuendRules.customsShare scene.Time) (PilotSkills.level scene.Pilot 1) scene.Sector job.Tonnes
        if Customs.roll scene.Economy scene.Sector < chance then
            match Freight.confiscate scene.Economy scene.Markets scene.Cargo scene.Sector scene.Wallet.Credits with
            | Some fine ->
                scene.Wallet.Credits <- scene.Wallet.Credits - fine
                scene.TradeProfit <- scene.TradeProfit - float fine
                scene.SaveDirty <- true
                Sound.uiError scene.Sound
                Some (sprintf "Zoll-Scan mit Fund. AETHER zieht %d %s ein, der Auftrag verfällt. Strafe %d CR."
                          (Freight.units good job.Tonnes) TradeSystem.commodities.[int good].Name fine)
            | None -> None
        else Some (sprintf "Zoll-Scan ohne Befund (Risiko %d %%). Die Schattenfracht ist durch." chance)
    | _ -> None

let internal showDock (scene: Scene) arrived =
    Adventures.reset ()
    CrewUi.reset scene.CrewUi
    let ship = scene.World.Player
    let repaired =
        if arrived && scene.Trading then Adventures.repair scene.Poi scene.Sector ship.Hull ship.MaxHull else 0.
    if repaired > 0. then
        ship.Hull <- ship.Hull + repaired
        scene.SaveDirty <- true
    let packets, fee = PortWork.deliver scene.PortPackets scene.Sector
    if scene.Trading && arrived && fee > 0 then
        scene.PortPackets <- packets
        Economy.earn scene.Wallet fee false
        scene.TradeProfit <- scene.TradeProfit + float fee
        scene.SaveDirty <- true
    syncMissileRack scene
    Missiles.reload scene.Missiles
    let graduated = scene.School.Step = FlightSchool.Dock
    if scene.School.Step <> FlightSchool.Off then endSchool scene
    if scene.Trading then CrewFlight.standDown scene
    let sector = currentSector scene
    scene.Input.UiMode <- true
    Shop.show scene.Shop sector.Outpost
    DockContact.dock scene.Contact sector.Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
    if scene.Trading then Situations.learn scene.Economy scene.Markets (sectorIndex scene)
    let customs = if scene.Trading && arrived then inspectShadow scene else None
    refreshShop scene
    let next = Universe.sectorByIndex scene.Wave
    let route = document.getElementById "route-hint"
    route.textContent <-
        if scene.Trading then
            if scene.Dialogue.Page = "silex" && scene.Sector = 0 then
                "Claire sitzt unter ihrem Jäger. Über „Mit Claire sprechen“ erreichst du sie in Hangar 04."
            elif scene.Trips = 0 then "Helios kauft Kryo-Erz. Für einen Transport ohne Wareneinkauf wählst du unten an der Frachtbörse einen Auftrag."
            else "Vergleiche unter Routen & Kurse die Nachbarstationen. Der Warenwert berücksichtigt deren freie Lager; Geleitschutz geht extra vom Guthaben ab."
        elif canAdvance scene then
            "Nächster Halt: " + next.Outpost.Name + " · Kryo-Erz-Ankauf dort aktuell " + string (TradeSystem.pilotSellPrice (tradeTerms scene) scene.Markets.[scene.Wave] scene.Cargo CommodityId.CryoOre) + " CR. Fracht mitnehmen oder hier verkaufen."
        else "Blaue Kristalle laden 1 t, goldene 2 t Kryo-Erz. Erst beim Verkauf erhältst du Credits."
    scene.World.Player.Velocity <- Vec3.zero
    scene.World.Player.Controls.Throttle <- 0.0
    scene.Input.StickX <- 0.0
    scene.Input.StickY <- 0.0
    scene.Input.MouseFire <- false
    scene.Accumulator <- 0.0
    setState scene States.refitting
    if graduated then scene.Shop.Notice.textContent <- "Flugschule abgeschlossen. Kestrels Handelsmarkt und Frachtbörse stehen dir offen."
    if scene.Trading && arrived && fee > 0 then
        scene.Shop.Notice.textContent <- sprintf "%s quittiert · %d CR Kurierlohn." PortWork.sites.[scene.Sector].Packet fee
    if repaired > 0. then
        scene.Shop.Notice.textContent <- scene.Shop.Notice.textContent + sprintf " Reparaturdienst · +%.1f Hülle." repaired
    customs |> Option.iter (fun text ->
        let before = scene.Shop.Notice.textContent
        scene.Shop.Notice.textContent <- if before = "" then text else before + " " + text)
    if arrived then
        Sound.clearRadio scene.Sound
        match sector.Outpost.Kind with
        | OrbitalYard ->
            Sound.shipyardEnter scene.Sound
            Sound.capitalComm scene.Sound 1
        | FleetDock -> Sound.shipyardEnter scene.Sound
        | _ -> Sound.dockOpen scene.Sound

let internal learnSkill (scene: Scene) branch rank =
    if PilotSkills.learn scene.Pilot branch rank then
        if branch = 1 && rank = 2 then scene.Cargo.Capacity <- scene.Cargo.Capacity + 8
        applyPlayerStats scene
        scene.SaveDirty <- true
        Sound.uiConfirm scene.Sound
        refreshShop scene
        scene.Shop.Notice.textContent <- "Fähigkeit gelernt. Der Vorteil ist jetzt aktiv."
