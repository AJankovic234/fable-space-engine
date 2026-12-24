module SpaceEngine.FlightRestore

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.FlightSave
open SpaceEngine.MissionFlow
open SpaceEngine.DockSession
open SpaceEngine.StationActions
open SpaceEngine.SectorTravel
open SpaceEngine.FlightEvents

let private closeSaves (scene: Scene) =
    let wasOpen = scene.Saves.Visible
    SaveUi.hide scene.Saves
    scene.Saves.Imported <- ""
    scene.Input.SaveDialogOpen <- false
    Input.reset scene.Input
    if wasOpen then
        setState scene scene.SaveReturnState
        Sound.uiClick scene.Sound
        if scene.State = Refitting then
            scene.Shop.Root.removeAttribute "hidden"
            DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
            (document.getElementById "depart" :?> HTMLButtonElement).focus()
    scene.Input.UiMode <- scene.State = Refitting || scene.State = Menu
    if wasOpen && scene.State = Menu then (document.getElementById "menu-saves").focus()

let internal openSaves (scene: Scene) =
    if not scene.Saves.Visible then
        scene.SaveReturnState <- scene.State
        if scene.State = Playing then setState scene States.paused
        if scene.State = Refitting then
            DockContact.leave scene.Contact
            Sound.clearRadio scene.Sound
            Shop.hide scene.Shop
        scene.Input.SaveDialogOpen <- true
        scene.Input.UiMode <- true
        Input.reset scene.Input
        SaveUi.show scene.Saves
        Sound.uiClick scene.Sound
        scene.Saves.Status.textContent <-
            if scene.Rescue.IsSome then "Der Rettungsflug wird bei der Rückkehr am Kestrel-Dock gespeichert."
            else scene.Hud.SaveText
        refreshSaveSlots scene

let internal loadFlight (scene: Scene) json =
    match GameSave.decode json with
    | Error error -> saveNotice scene true error
    | Ok data ->
        scene.Rescue <- None
        scene.SovereignWarningArmed <- false
        closeSaves scene
        scene.Skills.Request <- None
        scene.ResearchUi.Request <- None
        Research.reset scene.Research
        SectorOps.reset sectorOps
        Shop.hide scene.Shop
        scene.Input.UiMode <- false
        document.exitPointerLock()
        Squadron.reset scene.Squadron scene.World
        GameSave.restore data scene.World scene.Brains scene.Wallet scene.Cargo scene.Markets scene.Upgrades scene.Turret scene.Pickups
        AI.resync scene.World scene.Brains
        let run = data.Run
        scene.Defense <- FleetDefense.create run.Defense
        Missiles.reload scene.Missiles
        scene.Missiles.Reserve <- defaultArg run.SalvagedMissiles 0
        WreckVoices.restore (defaultArg run.WreckVoices 0)
        Discovery.restore (defaultArg run.Discovery [||])
        Adventures.reset ()
        EissenRules.reset ()
        DortmondRules.reset ()
        BielefehltRules.reset ()
        ThetaRules.reset ()
        scene.Hud.Theta <- None
        EchoRules.reset ()
        scene.Hud.EchoActive <- false
        KeplerRules.reset ()
        KeplerRules.syncCycleState ()
        scene.Hud.KeplerActive <- false
        StructureRules.reset ()
        NestRules.reset ()
        Outliers.reset ()
        HerdCycle.reset ()
        HeatRules.reset ()
        HeatRules.FilterUnits <- Discovery.mark HeatRules.FilterMark
        HeatRules.EchoFound <- Discovery.mark HeatRules.SchachtEchoMark > 0
        HeatRules.GhostDoneCycle <- Discovery.mark SlagCycle.GhostMark
        SlagCycle.FilterStage <- HeatRules.filterStageFor HeatRules.FilterUnits
        KestrelWake.restore run.Origin
        scene.PortPackets <- defaultArg run.PortPackets 0
        scene.OuterFlight <- defaultArg run.OuterFlight OuterRoutes.empty
        scene.Marauders <- defaultArg run.Marauders Marauders.empty
        scene.Lookout <- -1
        scene.Poi <- defaultArg run.Poi SectorPoi.empty
        Discovery.restoreEcho scene.Poi scene.OuterFlight.Finds (WreckVoices.state "stimmen-schuerfer" <> Sending)
        Discovery.restoreTheta scene.Poi scene.OuterFlight.Finds (WreckVoices.state "baender-horchpod" <> Sending)
        Discovery.restoreNordermuend scene.Poi scene.OuterFlight.Finds (WreckVoices.state "nordermuend-kormoran" <> Sending)
        Discovery.restoreMuensterwall scene.Poi scene.OuterFlight.Finds (WreckVoices.state "muensterwall-friedensbote" <> Sending)
        // Ältere Spielstände: Ein schon gepeilter oder erledigter Ort des Ortsverzeichnisses ist bekannt.
        for site in SectorPoi.sites do
            if SectorPoi.doneAt scene.Poi site || scene.Poi.Pinned = Some site.Id then
                Discovery.forIndex site.Id |> Option.iter Discovery.know
        scene.OuterCallHeard <- false
        scene.Watch <- defaultArg run.Watch (Attendance.create (1 + int (data.RandomState % 1000000.)))
        scene.PortLinkTime <- 0.0
        scene.WreckSalvage <-
            defaultArg run.WreckSalvage Array.empty |> Array.map (fun remaining -> remaining.Id,remaining) |> Map.ofArray
        scene.School <- defaultArg run.School (FlightSchool.create ())
        scene.Fleet <- defaultArg run.Fleet (ShipCatalog.create ())
        fitBattery scene
        GameSave.restoreBattery scene.DaaTurrets data
        match data.Research with
        | Some rs ->
            scene.Research.LabInstalled <- rs.LabInstalled
            scene.Research.Unlocked <- rs.Unlocked
        | None -> Research.reset scene.Research
        syncMissileRack scene
        scene.Shop.Shipyard.Request <- None
        scene.Shop.FreightDesk.Request <- None
        scene.Blockade <- defaultArg run.Blockade (Blockade.create ())
        scene.Economy <-
            match run.Economy with
            | Some state -> Situations.upgrade state
            | None -> Situations.create scene.Markets.Length (System.Random().Next(1, 2147483646))
        scene.Sortie <- defaultArg run.Sortie (CapitalFlight.create ())
        scene.Yard.Request <- None
        if run.Trading then Blockade.beginRun scene.Blockade scene.Markets |> ignore
        DockContact.restore scene.Contact (defaultArg run.HeardContacts 0)
        scene.Trading <- run.Trading
        scene.Crew <- defaultArg run.Crew (Crew.create ())
        scene.Dialogue <- defaultArg run.Dialogue DockDialogue.start
        CrewFlight.restore scene
        scene.Sector <- scene.World.SectorIndex
        holdGateFreighters scene true
        run.Operation |> Option.iter (SectorOps.restore sectorOps scene.Sector)
        if scene.Trading && run.Interception.IsNone && (SectorFields.planFor scene.Sector).Shape = Swept then scene.World.Asteroids.Count <- 0
        if scene.Trading && (Seizure.sites.[scene.Sector].IsSome || run.Watch.IsNone) then clearShippingLanes scene
        scene.CourseTarget <- run.CourseTarget
        scene.CourseVia <- if StarMap.validStop scene.Sector run.CourseTarget run.CourseVia then run.CourseVia else None
        scene.Wave <- run.Wave
        clearDockingArea scene
        scene.Phase <- match run.Phase with 0 -> States.intermission | 1 -> States.fighting | _ -> States.salvaging
        scene.PhaseTimer <- run.PhaseTimer
        scene.Spawned <- run.Spawned
        scene.SpawnTimer <- run.SpawnTimer
        scene.Patrol <- run.Patrol |> Array.map enum<EnemyRole>
        scene.Interception <- run.Interception
        scene.Score <- run.Score
        scene.Kills <- run.Kills
        // Wie beim ersten Anflug: In den Kleinstjägern der Piraten sitzen Menschen.
        if pirateEncounter scene then
            for enemy in scene.World.Enemies do enemy.Juice.Crewed <- true
        scene.Trips <- run.Trips
        scene.TradeProfit <- run.Profit
        scene.DeathTimer <- 0.0
        scene.Accumulator <- 0.0
        scene.Shake <- 0.0
        scene.PrevBoostLocked <- false
        scene.PrevOverdrive <- scene.World.Player.Overdrive
        scene.PrevShieldUp <- scene.World.Player.Shield > 0.0
        scene.PrevShieldDelay <- scene.World.Player.ShieldDelay
        scene.UpgradeNotified <- scene.Wallet.TurretOwned || scene.Wallet.Credits >= 350
        scene.JumpNotifiedSector <- -1
        scene.JumpTransitUntil <- 0.0
        scene.GateContactUntil <- 0.0
        scene.Time <- data.WorldTime
        scene.Hud.Target <- -1
        scene.Hud.ManualLock <- false
        scene.Hud.BannerTime <- 0.0
        scene.Hud.RewardTime <- 0.0
        Hud.resetImpacts scene.Hud
        scene.Hud.Combo <- run.Combo
        scene.Hud.ComboTimer <- run.ComboTimer
        scene.Hud.ResultVictory <- run.Completed
        scene.Camera.Mode <- if data.Settings.Camera = 1 then Cockpit else CameraMode.Chase
        scene.Input.InvertPitch <- data.Settings.InvertPitch
        if scene.SensitivityOverride then
            scene.SensitivityOverride <- false
            scene.SaveDirty <- true
        else
            scene.Input.MouseSensitivity <- data.Settings.Sensitivity
        if scene.Sound.Muted <> data.Settings.Muted then Sound.toggleMute scene.Sound
        Sound.unlock scene.Sound
        scene.Hud.Muted <- scene.Sound.Muted
        scene.Camera.OpticsActive <- false
        snapPlayerCamera scene scene.World.Player.Position scene.World.Player.Rotation
        applySectorAtmosphere scene
        setState scene States.paused
        let stage = Mission.stage (if scene.Phase = Intermission then run.Wave + 1 else run.Wave)
        scene.Hud.StageName <- stage.Name
        scene.Hud.Objective <- if scene.Phase = Salvaging then "Erz bergen, Station anfliegen und Fracht verkaufen." else stage.Objective
        updateWaves scene 0.0
        if run.Completed then
            Hud.setResult scene.Hud run.Score run.Wave run.Kills scene.Best false
            setState scene States.victory
        elif run.Docked then showDock scene false
        scene.SaveRetryDelay <- 0.0
        scene.SaveDirty <- true

let private chooseStartShipAt (scene: Scene) trading fromWake =
    (document.getElementById "start-save-note").hidden <- scene.State <> Menu || scene.ResumeJson.IsNone || scene.Saves.Visible
    StartHangar.show trading fromWake (fun fleet ->
        closeSaves scene
        startGame scene trading fleet false)

let internal chooseStartShip (scene: Scene) trading =
    scene.PendingOrigin <- None
    chooseStartShipAt scene trading false

/// Der Prolog eröffnet einen neuen Flug und führt über Kestrel in die Schiffswahl.
let private startPrologue (scene: Scene) =
    scene.Rescue <- None
    Hud.resetImpacts scene.Hud
    closeSaves scene
    scene.Wake <- None
    KestrelWake.hide ()
    Sound.unlock scene.Sound
    Input.reset scene.Input
    scene.Input.UiMode <- true
    scene.Accumulator <- 0.0
    scene.Camera.Mode <- CameraMode.Chase
    scene.Camera.OpticsActive <- false
    let p = Prologue.create ()
    scene.Prologue <- Some p
    setState scene States.prologue
    Prologue.updateCamera p scene.Camera 0.016
    Prologue.syncUi p scene.Input

/// Nach dem Titel: Die Kapsel wird an Dock zwei geöffnet.
let internal beginWake (scene: Scene) (p: PrologueState) =
    let tally = if p.BattleTime > 0.0 then Prologue.flightLog p else ""
    let wake = KestrelWake.create tally
    scene.Wake <- Some wake
    KestrelWake.show ()
    KestrelWake.sync wake

let internal finishPrologue (scene: Scene) =
    let fromWake = scene.Wake.IsSome
    scene.PendingOrigin <- scene.Wake |> Option.map (fun w -> w.Tally)
    scene.Prologue <- None
    scene.Wake <- None
    KestrelWake.hide ()
    Prologue.hideUi ()
    Input.reset scene.Input
    scene.Input.UiMode <- true
    Camera.framePlayer scene.Camera scene.World.Player
    scene.Camera.Jolt <- Quat.identity
    applySectorAtmosphere scene
    setState scene States.menu
    chooseStartShipAt scene true fromWake

let internal handleSaveAction (scene: Scene) action slot confirmed =
    let ui = scene.Saves
    let ask action slot message = SaveUi.ask ui action slot message
    match action with
    | "open" -> openSaves scene
    | "close" -> closeSaves scene
    | "newtrade" | "newcombat" ->
        if not confirmed && (scene.ResumeJson.IsSome || canSave scene) then
            openSaves scene
            ask action "" "Neuen Flug starten? Der automatische Spielstand wird ersetzt. Deine manuellen Speicherplätze bleiben erhalten."
        else chooseStartShip scene (action = "newtrade")
    | "rescue" ->
        if not confirmed && (scene.ResumeJson.IsSome || canSave scene) then
            openSaves scene
            ask action "" "Direkt mit dem Bergungskutter zum Notruf? Bei der Rückkehr wird der automatische Spielstand ersetzt. Manuelle Spielstände bleiben erhalten."
        else
            closeSaves scene
            scene.PendingOrigin <- None
            startGame scene true (ShipCatalog.create ()) true
    | "newgame" ->
        if not confirmed && (scene.ResumeJson.IsSome || canSave scene) then
            openSaves scene
            ask action "" "Neues Spiel mit Prolog und Rettungsflug beginnen? Bei der Rückkehr nach Kestrel wird der automatische Spielstand ersetzt. Deine manuellen Speicherplätze bleiben erhalten."
        else startPrologue scene
    | "save" when canSave scene && Array.contains slot SaveStore.slots ->
        let existing = readSlot slot
        if slot <> "auto" && not confirmed && (existing.Json.IsSome || existing.Error <> "") then
            ask action slot (SaveUi.label slot + " mit dem aktuellen Flug überschreiben?")
        else
            saveFlight scene slot
            refreshSaveSlots scene
    | "load" | "export" ->
        let entry = readSlot slot
        match entry.Json with
        | None -> saveNotice scene true (if entry.Error = "" then "Dieser Speicherplatz ist leer." else entry.Error)
        | Some json when action = "export" ->
            SaveUi.download json ("fable-space-" + slot + ".json")
        | Some _ when not confirmed && canSave scene ->
            ask action slot "Diesen Spielstand laden und den aktuellen Flug ersetzen?"
        | Some json -> loadFlight scene json
    | "exportcurrent" when canSave scene ->
        let json = snapshot scene |> GameSave.encode
        match GameSave.decode json with
        | Ok _ -> SaveUi.download json "fable-space-flug.json"
        | Error error -> saveNotice scene true error
    | "import" when slot = "slot1" || slot = "slot2" || slot = "slot3" ->
        match GameSave.decode ui.Imported with
        | Error error ->
            ui.Imported <- ""
            saveNotice scene true error
        | Ok _ ->
            let existing = readSlot slot
            if not confirmed && (existing.Json.IsSome || existing.Error <> "") then
                ask action slot (SaveUi.label slot + " mit der importierten Datei überschreiben?")
            else
                let result = SaveStore.write storage slot ui.Imported GameSave.isValid
                ui.Imported <- ""
                if result.Ok then
                    refreshSaveSlots scene
                    saveNotice scene false ("Datei in " + SaveUi.label slot + " importiert.")
                else saveNotice scene true result.Error
    | _ -> ()

let internal processSaveUi (scene: Scene) =
    let ui = scene.Saves
    let action = ui.Action
    let slot = ui.Slot
    ui.Action <- ""
    if not ui.Visible && (action = "open" || Input.wasPressed scene.Input GameAction.OpenSaves) then
        openSaves scene
        true
    elif ui.Visible then
        match ui.Pending, action with
        | Some(pending, target), "confirm" ->
            SaveUi.cancel ui
            handleSaveAction scene pending target true
        | Some _, "cancel" ->
            ui.Imported <- ""
            SaveUi.cancel ui
        | _, "close" -> closeSaves scene
        | None, action when action <> "" -> handleSaveAction scene action slot false
        | _ -> ()
        true
    else false
