module SpaceEngine.Main

// =====================================================================================
//  Main.fs  -  Spielschleife, Missionsabschnitte und Aufrüstung
//
//  Ablauf eines Frames (requestAnimationFrame, variable Bildrate):
//    1. Eingabe-Flanken auswerten (Start, Pause, Kamera)
//    2. Simulation in festen 120-Hz-Schritten ueber einen Akkumulator:
//         Spieler-Eingabe -> AI.update -> Physics.step
//    3. Ereignisse der Simulation auswerten (Punkte, Treffer-Feedback, Spielende)
//    4. Wave-System fortschreiben
//    5. Kamera nachfuehren, Szene interpoliert zeichnen, HUD zeichnen
//
//  Playing <-> Paused; abgeschlossener Sektor -> Refitting -> Playing.
//  Sechs gesicherte Sektoren -> Victory; Schiff zerstört -> GameOver.
//  Pro Sektor treffen feste gemischte Verbände in Verstärkungsgruppen ein.
// =====================================================================================

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.FlightSave
open SpaceEngine.MissionFlow
open SpaceEngine.DockSession
open SpaceEngine.LocalFlight
open SpaceEngine.StationActions
open SpaceEngine.SectorTravel
open SpaceEngine.FlightControls
open SpaceEngine.FlightEvents
open SpaceEngine.FlightRestore
open SpaceEngine.PortDrawing
open SpaceEngine.WorldDrawing
open SpaceEngine.TrainingSession
open SpaceEngine.FlightStart

let private scene =
    if Bench.requested () then
        try Bench.start (unbox<HTMLCanvasElement> (document.getElementById "gl-canvas"))
        with ex ->
            let box = document.getElementById "error"
            box.textContent <- ex.Message
            box.removeAttribute "hidden"
            console.error ex
        None
    else initializeFlight ()

#if DEBUG
// Nur im Watch-Modus (npm run dev): Szene fuer Tests in der Browser-Konsole.
window?spaceEngine <- scene
#endif

/// Haelt den requestAnimationFrame-Callback als einmal erzeugtes Funktionsobjekt.
/// Wuerde `frame` direkt uebergeben, erzeugte Fable in jedem Frame eine neue Closure.
type private Loop =
    { mutable Callback: float -> unit }

let private loop: Loop = { Callback = ignore }

/// Aktualisiert die Statistikzeile des HUD viermal pro Sekunde.
let private updateStats (scene: Scene) (dt: float) =
    scene.FrameCounter <- scene.FrameCounter + 1
    scene.StatTimer <- scene.StatTimer + dt

    if not scene.ShowStats then
        scene.FrameCounter <- 0
        scene.StatTimer <- 0.0
    elif scene.StatTimer >= 0.25 then
        let renderer = scene.Renderer
        let fps = int (float scene.FrameCounter / scene.StatTimer + 0.5)
        scene.FrameCounter <- 0
        scene.StatTimer <- 0.0

        Hud.setStats
            scene.Hud
            (string fps
             + " FPS   "
             + string renderer.DrawCalls
             + " Draw-Calls   "
             + string renderer.InstancesDrawn
             + " Instanzen   "
             + GraphicsQuality.label scene.Graphics.Tier
             + " " + string (int (round (renderer.RenderScale * 100.0))) + " %   "
             + (if renderer.Post.Msaa then "MSAA " + string renderer.Post.MsaaSamples + "x" else "MSAA aus")
             + (if renderer.ShadowsOn then "   Schatten an" else "   Schatten aus"))

let private frame (timestamp: float) =
    match scene with
    | Some menu when labOpen ->
        labSession |> Option.iter (fun (view, s) -> frameLab view s timestamp)
        Input.endFrame menu.Input
        window.requestAnimationFrame loop.Callback |> ignore
    | Some menu when duelSession.IsSome ->
        frameDuel menu duelSession.Value timestamp
        window.requestAnimationFrame loop.Callback |> ignore
    | Some scene ->
        let input = scene.Input
        let world = scene.World
        let ship = world.Player
        // G erst beim Loslassen auswerten. Ein Schildbefehl darf weder einen
        // Archivscan noch eine Bergung am nächsten Wrack auslösen.
        let scan =
            if tacticalFlight scene then input.ShieldOrders.Contains -1 && not ship.Systems.Directed
            else Input.wasPressed input GameAction.ScanRelic
        // dt deckeln, damit ein Tab-Wechsel keinen Zeitsprung erzeugt
        let elapsed =
            if scene.LastTimestamp < 0.0 then
                0.0
            else
                System.Math.Max(0.0, (timestamp - scene.LastTimestamp) / 1000.0)
        let dt = System.Math.Min(0.1, elapsed)

        scene.LastTimestamp <- timestamp
        if Input.wasPressed input GameAction.OpenStarMap then openStarMap scene false
        let mapVisible = StarMap.visible ()
        if not mapVisible then scene.StateTime <- scene.StateTime + dt

        // ---- 1. Eingabe-Flanken: gehoeren zum Frame, nicht zum Physikschritt ----
        let confirm = Input.wasPressed input GameAction.Confirm || input.Clicked

        let saveUiHandled = mapVisible || processSaveUi scene
        // Der Piloten-Stack liegt im pausierten Bordcomputer. Lernen bleibt an das Dock gebunden.
        match scene.Skills.Request with
        | Some (branch, rank) ->
            scene.Skills.Request <- None
            if scene.State = Refitting && not scene.Saves.Visible then learnSkill scene branch rank
        | None -> ()
        match scene.State with
        | _ when saveUiHandled -> ()
        | Menu ->
            if Input.wasPressed input GameAction.StartCombat then handleSaveAction scene "newcombat" "" false
            elif confirm then
                match scene.ResumeJson with
                | Some json -> loadFlight scene json
                | None -> handleSaveAction scene "newgame" "" false
        | PlayingPrologue ->
            match scene.Wake, scene.Prologue with
            | Some wake, _ ->
                if Input.wasPressed input GameAction.LeaveSchool then KestrelWake.skip wake
                elif confirm || Input.wasPressed input GameAction.Fire then KestrelWake.advance wake
            | None, Some p ->
                if Input.wasPressed input GameAction.LeaveSchool then
                    Prologue.skip p
                elif p.Phase = Opening && (confirm || Input.wasPressed input GameAction.Fire) then
                    Prologue.intervene p
            | None, None -> finishPrologue scene
        | Playing ->
            if ship.Alive then
                let tactical = tacticalFlight scene
                if tactical && not (scene.Rescue |> Option.exists SilexRescue.anchored) then
                    let wingOrders = if scene.Trading then scene.Squadron.Wing.IsSome else scene.Phase = Fighting
                    let reply = Squadron.capture scene.Squadron world input wingOrders scene.Hud.Target
                    if reply <> "" then
                        let caller = scene.Squadron.Wing |> Option.map (fun w -> w.Callsign) |> Option.defaultValue "FALKE 2"
                        let signal =
                            match scene.Squadron.Wing with
                            | Some wing when scene.Trading && wing.Ship.Alive && wing.Order = Wingman.Order.FormUp && Input.wasPressed input GameAction.WingRecall ->
                                Crew.formation scene.Crew scene.Sector
                            | _ -> None
                        Hud.notify scene.Hud caller (defaultArg signal reply) (if signal.IsSome then 5.0 else 2.2)
                        scene.SaveDirty <- true
                let wheel = Input.takeWheelThrottle input
                if wheel <> 0.0 then
                    ship.Controls.Throttle <- System.Math.Max(0.0, System.Math.Min(1.0, ship.Controls.Throttle + wheel))
                let arrows = not (tactical && Squadron.arrowOverride input)
                let full = arrows && Input.wasPressed input GameAction.ThrottleFull
                let zero = arrows && Input.wasPressed input GameAction.ThrottleZero
                if full then ship.Controls.Throttle <- 1.0
                if zero then ship.Controls.Throttle <- 0.0

                // Tempo angleichen: Der Schub folgt dem erfassten Ziel, bis der Pilot
                // selbst regelt oder das Ziel verschwindet.
                let target = scene.Hud.Target
                let hasTarget = target >= 0 && target < world.Enemies.Length && world.Enemies.[target].Alive
                if Input.wasPressed input GameAction.MatchSpeed then
                    if scene.MatchSpeed then
                        scene.MatchSpeed <- false
                        Sound.uiClick scene.Sound
                        Hud.notify scene.Hud "TEMPO FREI" "Der Schub bleibt auf dem letzten Wert stehen." 2.0
                    elif hasTarget then
                        scene.MatchSpeed <- true
                        Sound.uiClick scene.Sound
                        Hud.notify scene.Hud "TEMPO ANGEGLICHEN" "Der Schub folgt dem erfassten Ziel. Jede eigene Schubeingabe löst die Kopplung." 3.0
                    else
                        Sound.uiError scene.Sound
                        Hud.notify scene.Hud "KEIN ZIEL" "Tempo angleichen braucht ein erfasstes Ziel." 2.0
                elif scene.MatchSpeed then
                    let change = if tactical then Squadron.throttle input else Input.throttleChange input
                    let manual = wheel <> 0.0 || full || zero || change <> 0.0 || Input.isDown input GameAction.Brake
                    if manual || not hasTarget then
                        scene.MatchSpeed <- false
                    else
                        ship.Controls.Throttle <- System.Math.Min(1.0, Vec3.length world.Enemies.[target].Velocity / ship.CruiseSpeed)
            else
                scene.MatchSpeed <- false

            // Esc gibt die Maus frei, Alt+Tab nimmt den Fokus: beides haelt den Flug an.
            if Input.wasPressed input GameAction.Pause || input.FocusLost then
                scene.SaveDirty <- true
                Sound.uiClick scene.Sound
                setState scene States.paused
            elif scene.Rescue.IsSome then
                RescueFlight.input scene scene.Rescue.Value
            elif scene.School.Step <> FlightSchool.Off && Input.wasPressed input GameAction.LeaveSchool then
                endSchool scene
                Hud.notify scene.Hud "KESTREL · FREIER FLUG" "Am Handelsdock kannst du die Flugschule erneut starten." 3.0
            elif Input.wasPressed input GameAction.OpenShop && ship.Alive then
                if scene.Interception.IsSome then
                    if scene.PhaseTimer <= 0. then resumeTravel scene
                    else Hud.notify scene.Hud "SPRUNG GESPERRT" "Aus dem Störfeld fliegen oder die Piraten ausschalten." 2.
                elif scene.Sortie.Role <> 0 then
                    recoverSortie scene (if scene.Blockade.Lifted then "Orlov hat die erste Lieferung quittiert. Der Verkehr nach Helios läuft wieder." else "Zurück in Helios. Der Bomber wird neu bestückt. Bereits getroffene Ziele bleiben beschädigt.")
                else openShop scene
            elif ship.Alive && Input.wasPressed input GameAction.GhostPulse && PilotSkills.pulse scene.Pilot then
                scene.SaveDirty <- true
                Sound.ecmJam scene.Sound
                Hud.notify scene.Hud "GEISTER-PROTOKOLL" "Drohnenfeuer für 3 s gestört · Feindliche Schildregeneration für 8 s blockiert." 3.0
        | Paused ->
            Input.takeWheelThrottle input |> ignore
            if Input.wasPressed input GameAction.Pause || Input.wasPressed input GameAction.Confirm || input.Clicked then
                Sound.uiClick scene.Sound
                setState scene States.playing
        | Refitting ->
            if scene.Shop.TabChanged then
                scene.Shop.TabChanged <- false
                Sound.uiClick scene.Sound
            match scene.CrewUi.Request with
            | Some request ->
                scene.CrewUi.Request <- None
                handleCrew scene request
            | None -> ()
            match scene.Shop.FreightDesk.Request with
            | Some action ->
                scene.Shop.FreightDesk.Request <- None
                handleFreight scene action
            | None -> ()
            match scene.Shop.Shipyard.Request with
            | Some order ->
                scene.Shop.Shipyard.Request <- None
                refitShip scene order
            | None -> ()
            match scene.ResearchUi.Request with
            | Some req ->
                scene.ResearchUi.Request <- None
                handleResearch scene req
            | None -> ()
            let purchase =
                if Input.wasPressed input GameAction.Decoy then 0
                elif Input.wasPressed input GameAction.TurnThrottle then 1
                elif Input.wasPressed input GameAction.PowerDrive then 2
                elif Input.wasPressed input GameAction.PowerWeapons then 3
                else scene.Shop.Purchase
            scene.Shop.Purchase <- -1
            if purchase >= 0 then buyEquipment scene purchase
            let addonPurchase = scene.Shop.AddonPurchase
            scene.Shop.AddonPurchase <- -1
            if addonPurchase >= 0 then buyAddon scene addonPurchase
            let tradeAction = scene.Shop.TradeAction
            scene.Shop.TradeAction <- -1
            if tradeAction >= 0 then trade scene tradeAction
            let repairAction = scene.Shop.RepairAction
            scene.Shop.RepairAction <- -1
            if repairAction > 0 then repairHull scene repairAction
            let travelAction = scene.Shop.TravelAction
            scene.Shop.TravelAction <- -1
            if scene.Yard.Request.IsSome then
                let request = scene.Yard.Request.Value
                scene.Yard.Request <- None
                yardAction scene request
            elif travelAction >= 0 then travel scene travelAction
            elif scene.Shop.Advance then
                scene.Shop.Advance <- false
                advanceSector scene
            elif scene.Shop.Depart || Input.wasPressed input GameAction.Confirm || Input.wasPressed input GameAction.OpenShop then
                scene.Shop.Depart <- false
                departShop scene
        | Victory ->
            if confirm && scene.StateTime > 1.0 then openSaves scene
        | GameOver ->
            // Kurze Sperre, damit ein noch gedrueckter Feuerknopf nicht sofort neu startet
            if confirm && scene.StateTime > 1.0 then
                match (readSlot "auto").Json |> Option.orElse scene.ResumeJson with
                | Some json -> loadFlight scene json
                | None -> chooseStartShip scene scene.Trading

        let wraithFlight =
            match scene.State, scene.Prologue with
            | PlayingPrologue, Some p -> p.Phase = Battle
            | _ -> false
        if not saveUiHandled && ((scene.State = Playing && ship.Alive) || wraithFlight) && Input.wasPressed input GameAction.ToggleOptics then
            scene.Camera.OpticsActive <- not scene.Camera.OpticsActive
            Sound.uiClick scene.Sound

        if not saveUiHandled && Input.wasPressed input GameAction.ToggleCamera then
            Camera.toggleMode scene.Camera
            Sound.uiClick scene.Sound
            scene.SaveDirty <- canSave scene

        if not saveUiHandled && (scene.State = Playing || scene.State = Paused || wraithFlight) then
            if Input.wasPressed input GameAction.ToggleMouseMode then
                Input.toggleMouseMode input
                Sound.uiClick scene.Sound
                if scene.State = Playing then
                    if input.HoldStick then
                        Hud.notify scene.Hud "MAUS · HALTEN" "Der Stick bleibt stehen. Maus zur Mitte zurückführen oder X zum Zentrieren." 3.0
                    else
                        Hud.notify scene.Hud "MAUS · WISCHEN" "Der Stick federt nach jeder Bewegung zur Mitte zurück." 3.0
            if not wraithFlight && Input.wasPressed input GameAction.ToggleStats then
                scene.ShowStats <- not scene.ShowStats
                if not scene.ShowStats then Hud.setStats scene.Hud ""
            if not wraithFlight && Input.wasPressed input GameAction.ToggleHelp then
                scene.ShowHelp <- not scene.ShowHelp
            if Input.wasPressed input GameAction.ToggleShadows then
                let on = scene.Graphics.ToggleShadows()
                if scene.State = Playing then
                    Hud.notify scene.Hud (if on then "SCHATTEN AN" else "SCHATTEN AUS") "F4 schaltet die Sonnenschatten um." 2.0
            // Kameraabstand der Verfolgerperspektive in Stufen
            if Input.wasPressed input GameAction.ZoomIn then
                scene.Camera.Zoom <- System.Math.Max(0.6, scene.Camera.Zoom - 0.2)
                saveSetting ZoomKey scene.Camera.Zoom
            if Input.wasPressed input GameAction.ZoomOut then
                scene.Camera.Zoom <- System.Math.Min(2.2, scene.Camera.Zoom + 0.2)
                saveSetting ZoomKey scene.Camera.Zoom
            let slower = Input.wasPressed input GameAction.MouseSlower
            let faster = Input.wasPressed input GameAction.MouseFaster
            if slower <> faster then
                Input.adjustMouseSensitivity input faster
                Sound.uiClick scene.Sound
                scene.SaveDirty <- canSave scene || scene.State = Paused
                if scene.State = Playing then
                    Hud.notify scene.Hud "MAUS · EMPFINDLICHKEIT" (string (Input.mouseSensitivityPercent input) + " % (Komma / Punkt)") 1.6

        if not saveUiHandled && Input.wasPressed input GameAction.InvertPitch then
            input.InvertPitch <- not input.InvertPitch
            scene.SaveDirty <- canSave scene

        if not saveUiHandled && Input.wasPressed input GameAction.ToggleMute then
            Sound.toggleMute scene.Sound
            DockContact.onMuteChanged scene.Contact
            scene.Hud.Muted <- scene.Sound.Muted
            scene.SaveDirty <- canSave scene

        if not saveUiHandled && scene.State <> PlayingPrologue && Input.wasPressed input GameAction.CycleTarget then
            if Hud.cycleTarget scene.Hud world.Enemies then
                Sound.targetLock scene.Sound

        if not saveUiHandled && scene.State = Playing && Input.wasPressed input GameAction.TargetNearest then
            if Hud.targetNearest scene.Hud world.Enemies ship.Position then
                Sound.targetLock scene.Sound

        if not saveUiHandled && scene.State = Playing && scene.Phase = Fighting && tacticalFlight scene &&
           Input.wasPressed input GameAction.CycleSubsystem then
            if SubsystemTarget.cycle world scene.Hud.Target then
                scene.Hud.ManualLock <- true
                Sound.targetLock scene.Sound

        // Kontinuierlicher Triebwerksklang, Sektor-Ambience & 3D-Hoerer im aktiven Flug
        let engineActive =
            match scene.State with
            | Playing -> ship.Alive
            | _ -> false

        let curSector = currentSector scene
        let mutable gateProx = 0.0
        if engineActive && scene.Trading && scene.Rescue.IsNone && scene.School.Step = FlightSchool.Off then
            for gate in curSector.Gates do
                gateProx <- max gateProx (Universe.gateProximity gate ship.Position)
            if gateProx <= 0.3 then scene.JumpNotifiedSector <- -1
            if gateProx > 0.45 && scene.Sortie.Role = 0 && scene.JumpNotifiedSector <> sectorIndex scene then
                scene.JumpNotifiedSector <- sectorIndex scene
                Sound.jumpReady scene.Sound

        if engineActive then
            if not scene.PrevBoostLocked && scene.BoostLocked then Sound.boostEmpty scene.Sound
            elif scene.PrevBoostLocked && not scene.BoostLocked then Sound.boostReady scene.Sound
            scene.PrevBoostLocked <- scene.BoostLocked
            if scene.PrevOverdrive <= 0.0 && ship.Overdrive > 0.0 then Sound.overdriveOn scene.Sound
            scene.PrevOverdrive <- ship.Overdrive
            let shieldUp = ship.Shield > 0.0
            if scene.PrevShieldUp && not shieldUp then Sound.shieldBreak scene.Sound
            if scene.PrevShieldDelay > 0.0 && ship.ShieldDelay <= 0.0 && ship.Shield < ship.MaxShield then
                Sound.shieldRecharge scene.Sound
            scene.PrevShieldUp <- shieldUp
            scene.PrevShieldDelay <- ship.ShieldDelay
            if scene.Trading && not scene.UpgradeNotified && not scene.Wallet.TurretOwned && scene.Wallet.Credits >= 350 && scene.School.Step = FlightSchool.Off then
                scene.UpgradeNotified <- true
                Sound.upgradeReady scene.Sound
        else
            scene.PrevBoostLocked <- scene.BoostLocked
            scene.PrevOverdrive <- ship.Overdrive
            scene.PrevShieldUp <- ship.Shield > 0.0
            scene.PrevShieldDelay <- ship.ShieldDelay

        let outpostKind =
            match curSector.Outpost.Kind with
            | MiningDepot -> 0 | Refinery -> 1 | OrbitalYard -> 2
            | ResearchRelay -> 3 | FrontierBazaar -> 4 | FleetDock -> 5
        Sound.setListener scene.Sound scene.Camera.Position scene.Camera.Rotation
        Sound.setFlightContext scene.Sound scene.Fleet.Active scene.Fleet.Kit (sectorIndex scene) (scene.Camera.Mode = Cockpit) outpostKind gateProx (scene.World.Customs.IsSome)
        let sceneMode =
            match scene.State with
            | Playing when mapVisible -> 2
            | Playing -> 1
            | Paused -> 2
            | Refitting -> 3
            | Menu | Victory | GameOver | PlayingPrologue -> 0
        Sound.setSceneMode scene.Sound sceneMode
        let musicInCombat =
            match scene.State, scene.Prologue with
            | PlayingPrologue, _ -> false
            | Playing, _ ->
                scene.School.Step = FlightSchool.Off
                && ((scene.Phase = Fighting && (scene.World.Enemies |> Array.exists (fun e -> e.Alive)))
                    || (scene.Sortie.Role <> 0 && not scene.Blockade.Lifted))
            | _ -> false
        Sound.setMusicCombat scene.Sound musicInCombat
        let aetherTrafficNear =
            scene.Traffic.Contacts
            |> Array.exists (function
                | Some c ->
                    let m = Traffic.models.[int c.Class]
                    m.Aether && Vec3.distanceSq ship.Position c.Position <= 780.0 * 780.0
                | None -> false)
        let musicAetherPresent =
            match scene.State, scene.Prologue with
            | PlayingPrologue, _ -> false
            | Playing, _ ->
                scene.School.Step = FlightSchool.Off
                && ((currentSector scene).Id = "morgenlicht-bastion"
                    || (currentSector scene).Id = "nordermuend"
                    || scene.World.Customs.IsSome
                    || aetherTrafficNear)
            | _ -> false
        Sound.setMusicAether scene.Sound musicAetherPresent
        let thrust = if ship.Controls.Brake then 0.0 else ship.Controls.Throttle
        Sound.updateEngine scene.Sound (engineActive && not mapVisible) thrust ship.Boost

        // ---- 2. Simulation mit festem Zeitschritt (steht in der Pause) ----
        let simulate =
            match scene.State with
            | _ when scene.Saves.Visible || mapVisible -> false
            | Menu | Paused | Refitting | Victory | PlayingPrologue -> false
            | _ -> true

        if simulate then
            // Bei reduziertem Tempo kann ein Bild ohne Physikschritt vergehen.
            // Den einzelnen Tastendruck vor Input.endFrame genau einmal verarbeiten.
            let restrained = scene.Rescue |> Option.exists SilexRescue.anchored
            if scene.State = Playing && not restrained && not (FlightSchool.onRange scene.School.Step) then
                syncMissileRack scene
                // Gestartet wird im nächsten Physikschritt, nach derselben Aufschaltung wie im Jägertraining.
                if scene.Sortie.Role <> CapitalFlight.Bomber && scene.School.Step = FlightSchool.Off && Input.wasPressed input GameAction.LaunchTorpedo then
                    scene.Squadron.Weapons.Fire <- true

            scene.Accumulator <- scene.Accumulator + simulationDelta (scene.State = Playing) dt
            // Die Vermessung läuft einmal pro Bild. PrevPosition enthält nach
            // mehreren Physikschritten nur das letzte Teilstück des Durchflugs.
            let startSector, flightStart = scene.Sector, ship.Position
            let mutable steps = 0

            while scene.Accumulator >= PhysicsStep && steps < MaxStepsPerFrame do
                scene.Time <- scene.Time + PhysicsStep
                match scene.State with
                | Playing ->
                    if ship.Alive && not restrained then
                        applyPlayerInput scene input ship PhysicsStep
                        // Am Dock und in der Pause steht die Uhr der Lieferketten.
                        if scene.Trading && scene.Rescue.IsNone then
                            Situations.advance scene.Economy (heliosBlockaded scene) scene.Markets PhysicsStep |> announceEconomy scene
                | _ -> ()

                if scene.Rescue.IsSome then
                    RescueFlight.beforeStep scene scene.Rescue.Value PhysicsStep
                elif FlightSchool.onRange scene.School.Step then
                    FlightSchool.guideTarget scene.School.Step world.Time world.Enemies.[0]
                elif Marauders.engaged scene.Marauders then
                    AI.ambushArmed world scene.Brains scene.Missiles PhysicsStep
                elif pirateEncounter scene && scene.Phase = Fighting then
                    AI.raidArmed world scene.Brains scene.Cargo scene.Missiles PhysicsStep
                    if scene.State = Playing then FleetDefense.update world scene.Brains scene.Defense
                else AI.updateArmed world scene.Brains scene.Missiles PhysicsStep
                let combatActive = scene.State = Playing && not restrained && not (FlightSchool.onRange scene.School.Step)
                let tactical = combatActive && tacticalFlight scene
                ship.Systems.Enabled <- tactical
                if tactical && scene.Phase = Fighting && scene.Rescue.IsNone then
                    for e in world.Enemies do
                        if e.Alive then e.Systems.Enabled <- true
                    let pirates = pirateEncounter scene && not sectorOps.Active && not scene.OuterFlight.Engaged
                    let reserves = scene.Spawned < (encounterRoles scene).Length && (scene.Trading || scene.Wave < Mission.stages.Length)
                    let struct (call, message) = Squadron.decide scene.Squadron world scene.Brains scene.Pickups pirates reserves
                    if call then scene.SpawnTimer <- min scene.SpawnTimer 1.5
                    if message <> "" then
                        Hud.notify scene.Hud (if call then "VERSTÄRKUNG IM ANFLUG" else "GEFECHTSFUNK") message 2.8
                        scene.SaveDirty <- true
                if tactical && (scene.Trading || scene.Phase = Fighting) then
                    scene.Squadron.Wing |> Option.iter (fun wing -> Wingman.update world wing scene.Hud.Target PhysicsStep)
                if combatActive then
                    Turret.update world scene.Turret (scene.Wallet.TurretOwned && scene.Sortie.Role <> CapitalFlight.Bomber) PhysicsStep
                    if scene.DaaTurrets.Length > 0 then Turret.updateBattery world scene.DaaTurrets PhysicsStep
                    scene.Hud.ScannerAddon <- Economy.hasAddon scene.Wallet Economy.AddonSalvageScanner
                    scene.Hud.ScanBonus <- Research.bonusScanRange scene.Research
                    scene.CountermeasureCooldown <- max 0.0 (scene.CountermeasureCooldown - PhysicsStep)
                    if Economy.hasAddon scene.Wallet Economy.AddonCountermeasures && scene.CountermeasureCooldown <= 0.0 && ship.Alive && ship.Shield <= 0.0 && scene.PrevShieldUp then
                        ship.Shield <- min ship.MaxShield 30.0
                        ship.ShieldFlash <- 1.0
                        scene.CountermeasureCooldown <- 22.0
                        Hud.notify scene.Hud "TÄUSCHKÖRPER AKTIV" "+30 Notfallschild · Zielerfassung gestört" 2.4
                        Sound.refit scene.Sound
                    if ship.ShieldDelay > 0.0 then scene.NaniteTimer <- 6.0
                    else scene.NaniteTimer <- max 0.0 (scene.NaniteTimer - PhysicsStep)
                    if Economy.hasAddon scene.Wallet Economy.AddonHullNanites && scene.NaniteTimer <= 0.0 && ship.Alive && ship.Hull < ship.MaxHull then
                        ship.Hull <- min ship.MaxHull (ship.Hull + 2.5 * PhysicsStep)
                    scene.ReflectorCooldown <- max 0.0 (scene.ReflectorCooldown - PhysicsStep)
                    if Research.has scene.Research Research.PhaseReflector && ship.Alive && ship.Controls.Boost && not scene.PrevBoostDown && scene.ReflectorCooldown <= 0.0 then
                        let cleared = Physics.clearEnemyBolts world ship.Position 45.0
                        let beams = BeamCombat.reflect world
                        if cleared + beams > 0 then
                            scene.ReflectorCooldown <- 12.0
                            ship.ShieldFlash <- 0.9
                            let message =
                                if beams = 0 then sprintf "%d feindliche Bolzen abgelenkt" cleared
                                elif beams = 1 then "Strahl unterbrochen"
                                else sprintf "%d Strahlen unterbrochen" beams
                            Hud.notify scene.Hud "PHASEN-REFLEKTOR" message 1.8
                            Sound.refit scene.Sound
                    scene.PrevBoostDown <- ship.Controls.Boost
                // Das Wanderfeld folgt seiner Bahn, auch während eines Gefechts.
                if scene.Trading then
                    match DriftStream.orbit scene.Sector with
                    | Some orbit -> DriftStream.steer orbit world.Asteroids PhysicsStep
                    | None -> ()
                SubsystemTarget.update world (if tactical && scene.Phase = Fighting then scene.Hud.Target else -1) 0.0
                // Die Brut der Fregatte geht zuerst auf das erfasste Ziel.
                world.Player.Mhor |> Option.iter (fun mother -> mother.Favored <- scene.Hud.Target)
                world.Player.Nesh |> Option.iter (fun weaver -> weaver.Favored <- scene.Hud.Target)
                world.Player.Vrak |> Option.iter (fun hunter -> hunter.Favored <- scene.Hud.Target)
                if tactical then Physics.stepWithPilot world PhysicsStep (Squadron.fly input scene.Fleet.Active)
                else Physics.step world PhysicsStep
                // Erst jetzt liegen Start- und Endpunkt der Ziele für diesen Schritt vor.
                if combatActive then
                    let weapons = scene.Squadron.Weapons
                    weapons.Cues.Clear()
                    let reserveBefore = scene.Missiles.Reserve
                    if scene.Sortie.Role <> CapitalFlight.Bomber && scene.School.Step = FlightSchool.Off then
                        DuelWeapons.aimRack weapons scene.Missiles world scene.Hud.Target PhysicsStep
                    else
                        weapons.Lock <- 0.0
                        weapons.Fire <- false
                    if scene.Missiles.Reserve <> reserveBefore then scene.SaveDirty <- true
                    let impacts = DuelWeapons.advance weapons world scene.Brains (tactical && scene.Phase = Fighting) PhysicsStep
                    for cue in weapons.Cues do
                        match cue with
                        | DuelWeapons.Locked -> Sound.targetLock scene.Sound
                        | DuelWeapons.Fired ->
                            Sound.torpedoLaunch scene.Sound
                            scene.Hud.RewardText <- scene.Missiles.Profile.Name.ToUpperInvariant() + " GESTARTET"
                            scene.Hud.RewardTime <- 1.4
                        | DuelWeapons.Denied ->
                            // Die Meldung steht in der Bildmitte, nicht zusätzlich in der Systemleiste.
                            Sound.uiError scene.Sound
                            scene.Hud.RewardText <- weapons.Notice
                            scene.Hud.RewardTime <- 1.8
                            weapons.NoticeUntil <- 0.0
                        | DuelWeapons.Warning -> Sound.missileAlert scene.Sound
                        | DuelWeapons.Ejected -> Sound.flareLaunch scene.Sound
                        | DuelWeapons.Impact point ->
                            Sound.explosionAt scene.Sound 0.9 point
                            CombatLights.explosion scene.CombatLights world.Time point 24.0
                    for impact in impacts do
                        if impact.HitEnemy then
                            Sound.torpedoImpact scene.Sound
                            Hud.confirmHit scene.Hud false
                        else
                            Sound.explosionAt scene.Sound 0.9 impact.Position
                        CombatLights.explosion scene.CombatLights world.Time impact.Position 24.0
                    scene.Hud.MissileAmmo <- scene.Missiles.Ammo
                    scene.Hud.MissileCapacity <- scene.Missiles.Capacity
                    scene.Hud.MissileRange <- scene.Missiles.Profile.Range * FlightSystems.range ship.Systems
                    scene.Hud.MissileReload <- scene.Missiles.ReloadTimer / max 1.0 scene.Missiles.ReloadInterval
                    scene.Hud.MissileLock <- if weapons.Target = scene.Hud.Target then weapons.Lock else 0.0
                    // Die Nesh-Arakath trägt Netze statt Raketen.
                    world.Player.Nesh |> Option.iter (fun weaver ->
                        scene.Hud.MissileAmmo <- weaver.Stock
                        scene.Hud.MissileCapacity <- weaver.Capacity
                        scene.Hud.MissileRange <- NeshSystems.netRange
                        scene.Hud.MissileReload <- weaver.Spin / weaver.SpinTime)
                    // Die Vrak-Ghulath hat dort ihren Rüssel.
                    world.Player.Vrak |> Option.iter (fun hunter ->
                        scene.Hud.MissileAmmo <- if hunter.Rest <= 0.0 then 1 else 0
                        scene.Hud.MissileCapacity <- 1
                        scene.Hud.MissileRange <- VrakSystems.leapRange
                        scene.Hud.MissileReload <- VrakSystems.readiness hunter)
                    // Gegnerzustände ohne Text: Mündungsglühen, Nachbrenner, Düsen, Schildschimmer, Heckwarnung.
                    CombatCues.update scene.Squadron.Cues world scene.Brains Array.empty
                    if CombatCues.takeTail scene.Squadron.Cues then Sound.tailWarning scene.Sound
                if scene.Rescue.IsSome then
                    RescueFlight.afterStep world scene.Rescue.Value
                elif scene.Interception.IsNone then
                    updatePoiCrossing scene
                    updateGateCrossing scene
                if scene.State = Playing && scene.Sortie.Role <> CapitalFlight.Bomber then
                    let baseRadius = if PilotSkills.level scene.Pilot 0 >= 1 then 85.0 else Salvage.MagnetRadius
                    let radius =
                        baseRadius + ShipCatalog.magnetBonus scene.Fleet.Kit +
                        (if Economy.hasAddon scene.Wallet Economy.AddonSalvageScanner then 40.0 else 0.0) +
                        Research.bonusMagnet scene.Research
                    let collected = Salvage.collectCargo scene.Pickups ship scene.Cargo radius PhysicsStep
                    if scene.Trading && scene.Sector = NordermuendLayout.sector then
                        let orePicked = collected.[int CommodityId.CryoOre] + collected.[int CommodityId.TitaniumScrap]
                        if orePicked > 0 then NordermuendRules.noteOreHarvested ship.Position scene.Time orePicked
                    let goods =
                        [ for i in 0 .. collected.Length - 1 do
                            if collected.[i] > 0 then
                                yield "+" + string collected.[i] + " " + TradeSystem.commodities.[i].Name.ToUpperInvariant() ]
                    if not (List.isEmpty goods) then
                        scene.Hud.RewardText <- String.concat " · " goods
                        scene.Hud.RewardTime <- 2.5
                        Sound.cargoPickup scene.Sound
                scene.Accumulator <- scene.Accumulator - PhysicsStep
                steps <- steps + 1

            if scene.Accumulator >= PhysicsStep then
                scene.Accumulator <- scene.Accumulator % PhysicsStep

            // ---- 3. + 4. Ereignisse und Wave-System ----
            let simulatedTime = float steps * PhysicsStep
            processEvents scene
            match scene.Rescue with
            | Some mission -> RescueFlight.update scene mission (if restrained then min 0.25 elapsed else simulatedTime)
            | None ->
                updateWaves scene simulatedTime
                if scene.State = Playing then updateSortie scene simulatedTime
            let from = if scene.Sector = startSector then flightStart else ship.Position
            if scene.Rescue.IsSome then ()
            elif scene.State = Playing && scene.School.Step <> FlightSchool.Off then
                if ship.Alive then advanceSchool scene
            elif scene.State = Playing && scene.Interception.IsNone && not (tryRecoverWreck scene simulatedTime scan from) && not (tryScanPoi scene scan) then
                updateArchiveScan scene simulatedTime scan

            if scene.Rescue.IsNone && scene.State = Playing && ship.Alive && scene.Interception.IsNone && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
                let outpost = (currentSector scene).Outpost
                match Universe.evaluateDocking outpost ship.Position (dockBlocked scene) with
                | Approaching _ -> Sound.stationComm scene.Sound outpost.Id 0
                | ReadyToDock _ -> Sound.stationComm scene.Sound outpost.Id 1
                | BlockedByCombat _ -> Sound.stationComm scene.Sound outpost.Id 2
                | TooFar _ -> Sound.resetStationComm scene.Sound outpost.Id
            if scene.Rescue.IsNone && scene.State = Playing && ship.Alive && scene.Interception.IsNone && scene.School.Step = FlightSchool.Off then
                if scene.Trading && not scene.Hud.InCombat && scene.Hud.RadioTime <= 0.0 && List.isEmpty scene.RadioPending then
                    match Seizure.sites.[scene.Sector] with
                    | Some site ->
                        match Seizure.transmission site scene.World.Time simulatedTime ship.Position with
                        | Some (callsign,text,faction) ->
                            Hud.showRadio scene.Hud callsign text faction 0.0 5.0
                            scene.RadioTimer <- max scene.RadioTimer 5.5
                        | None -> ()
                    | None -> ()
                    if scene.Sortie.Role = 0 && scene.Hud.RadioTime <= 0.0 && not scene.OuterCallHeard then
                        let site = OuterRoutes.sites.[scene.Sector]
                        let nearRelay = Vec3.distanceSq ship.Position site.Relay < 470. * 470.
                        if nearRelay || OuterRoutes.nearSite scene.Sector ship.Position then
                            Hud.showRadio scene.Hud site.Guide OuterRoutes.workRadio.[scene.Sector] 0 0. 6.5
                            scene.OuterCallHeard <- true
                            scene.RadioTimer <- max scene.RadioTimer 7.
                    if scene.Sortie.Role = 0 && scene.Hud.RadioTime <= 0.0 then
                        let watch = Attendance.watch scene.Watch.Seed scene.World.Time
                        match Attendance.cue scene.Watch watch scene.Sector ship.Position with
                        | Some cue ->
                            let pan = if cue.Reply then -0.28 else 0.18
                            let audio = Sound.playFactionRadio scene.Sound cue.Clip pan (not cue.Reply)
                            if audio >= 0. then
                                let duration = max (float cue.Text.Length * 0.05 + 2.0) (audio + 0.45)
                                Hud.showRadio scene.Hud cue.Callsign cue.Text 1 pan duration
                                scene.RadioTimer <- max scene.RadioTimer (duration + 0.6)
                                scene.Watch <- {scene.Watch with Heard=cue.Id}
                                scene.SaveDirty <- true
                        | None -> ()
                let playRadioLine (line: RadioLine) =
                    let audioDur = Sound.playFactionRadio scene.Sound line.AudioKey line.Pan line.CleanFilter
                    if audioDur < 0.0 then None
                    else
                        let displayDur = max 3.8 (if audioDur > 0.0 then audioDur + 0.55 else float line.Text.Length * 0.055 + 1.5)
                        Hud.showRadio scene.Hud line.Callsign line.Text (RadioChatter.factionTag line.Faction) line.Pan displayDur
                        Some displayDur
                match scene.RadioPending with
                | nextLine :: rest ->
                    scene.RadioPendingDelay <- scene.RadioPendingDelay - simulatedTime
                    if scene.RadioPendingDelay <= 0.0 then
                        match playRadioLine nextLine with
                        | Some dur ->
                            scene.RadioPending <- rest
                            scene.RadioPendingDelay <- if List.isEmpty rest then 0.0 else dur + 0.45
                        | None -> scene.RadioPendingDelay <- 0.75
                | [] ->
                    scene.RadioTimer <- scene.RadioTimer - simulatedTime
                    if scene.RadioTimer <= 0.0 then
                        let cur = currentSector scene
                        let aetherNear =
                            scene.World.Customs.IsSome
                            || cur.Id = "morgenlicht-bastion"
                            || cur.Id = "nordermuend"
                            || cur.Id = "kepler-yard"
                            || cur.Id = "slag-refinery"
                            || scene.World.Enemies.Length > 0
                        let ctx: RadioContext =
                            { SectorId = cur.Id
                              Act = StoryRadio.act scene.World.Pilot
                              AetherNear = aetherNear
                              CombatActive = scene.Hud.InCombat }
                        match RadioChatter.pick ctx (Array.ofList scene.RadioRecent) (System.Random().NextDouble()) with
                        | Some ex when ex.Lines.Length > 0 ->
                            scene.RadioRecent <- (ex.Id :: scene.RadioRecent) |> List.truncate 6
                            scene.RadioPending <- Array.toList ex.Lines
                            scene.RadioPendingDelay <- 0.0
                            scene.RadioTimer <- 24.0 + System.Random().NextDouble() * 18.0
                        | _ -> scene.RadioTimer <- 16.0
            Hud.update scene.Hud simulatedTime
            if canSave scene then scene.FlightChanged <- true

        scene.SaveRetryDelay <- max 0.0 (scene.SaveRetryDelay - elapsed)
        if (scene.State = Refitting || mapVisible) && not scene.Saves.Visible then
            let before = DockContact.heard scene.Contact
            DockContact.update scene.Contact
            if before <> DockContact.heard scene.Contact then scene.SaveDirty <- true
        if canSave scene then
            scene.SaveTimer <- scene.SaveTimer + elapsed
            if scene.SaveRetryDelay <= 0.0 && (scene.SaveDirty || (scene.SaveTimer >= 20.0 && scene.FlightChanged)) then
                saveFlight scene "auto"

        // Separater Simulationspfad für den spielbaren Prolog „NULL-SIGNATUR“
        if scene.State = PlayingPrologue && not saveUiHandled then
            match scene.Wake, scene.Prologue with
            | Some wake, _ ->
                // Das Prologbild bleibt schwarz stehen; die Szene liegt als Overlay darüber.
                scene.Input.UiMode <- true
                KestrelWake.step wake (min 0.25 elapsed)
                KestrelWake.playCues wake scene.Sound
                KestrelWake.sync wake
                if KestrelWake.isDone wake then finishPrologue scene
            | None, Some p ->
                Prologue.captureInput p input
                // Auch bei 10–15 Bildern/s müssen die Filmschnitte im Takt des Tons bleiben.
                // Nur im spielbaren Gefecht greifen Zeitfaktor und Physikbudget.
                let combat = p.Phase = Battle
                let limit = if combat then MaxStepsPerFrame else 30
                let delta = if combat then simulationDelta true dt else min 0.25 elapsed
                scene.Accumulator <- scene.Accumulator + delta
                let mutable pSteps = 0
                while scene.Accumulator >= PhysicsStep && pSteps < limit do
                    Prologue.stepControlled p input scene.Camera PhysicsStep
                    scene.Accumulator <- scene.Accumulator - PhysicsStep
                    pSteps <- pSteps + 1
                if scene.Accumulator >= PhysicsStep then
                    scene.Accumulator <- scene.Accumulator % PhysicsStep
                Prologue.playAudioCues p scene.Sound
                scene.Input.UiMode <- p.Phase <> Battle
                if scene.Input.UiMode && input.PointerLocked then document.exitPointerLock()
                Input.relaxLook input dt
                Prologue.updateCameraWithLook p scene.Camera dt (Input.isDown input GameAction.LookBack) input.LookX input.LookY
                Prologue.syncUi p scene.Input
                if Prologue.isDone p then beginWake scene p
            | None, None -> finishPrologue scene

        // Menüs bleiben animiert; Kampfzeit und Aufrüstungswahl bleiben eingefroren.
        if not simulate then
            scene.Hud.Time <- scene.Hud.Time + dt

        // ---- 5. Darstellung zwischen letztem und aktuellem Physikzustand interpolieren ----
        let alpha = scene.Accumulator / PhysicsStep
        let position = Vec3.lerp ship.PrevPosition ship.Position alpha
        let rotation = Quat.slerp ship.PrevRotation ship.Rotation alpha

        if simulate then
            // Heckblick (H halten): Die Kamera dreht sich um die Hochachse des Schiffs.
            let lookBack = scene.State = Playing && ship.Alive && Input.isDown input GameAction.LookBack
            let behind = if lookBack then rotation * Quat.fromAxisAngle Vec3.unitY System.Math.PI else rotation
            Input.relaxLook input dt
            let speed = if ship.Alive then Vec3.dot ship.Velocity (Quat.forward rotation) / max 0.01 ship.CruiseSpeed else 0.0
            let turn = if ship.Alive then ship.YawRate / max 0.01 ship.MaxYawRate else 0.0
            Camera.followPilot scene.Camera position rotation speed turn ship.Boost lookBack input.LookX input.LookY (lookBack <> scene.LookBack) dt
            scene.LookBack <- lookBack
            if scene.Camera.Mode = Chase then keepCameraOutOfRock scene

            // Kamerawackeln als kleine Drehung: klingt exponentiell ab und haeuft sich
            // nicht auf, weil es nur in die Darstellung (View) eingeht.
            if scene.Shake > 0.01 then
                scene.Camera.Jolt <- Camera.shakeRotation scene.Shake scene.Time
                scene.Shake <- scene.Shake * exp (-7.0 * dt)
            else
                scene.Shake <- 0.0
                scene.Camera.Jolt <- Quat.identity

        scene.Graphics.Frame((scene.State = Playing), elapsed * 1000.0)
        // Qualitaetsstufe -> Partikel- und Lichtbudget (reine Zuweisungen).
        GpuParticles.setBudget scene.GpuParticles scene.Graphics.Preset.Particles
        Lights.setBudget scene.Renderer.Lights scene.Graphics.Preset.PointLights

        updateStats scene elapsed
        if scene.State <> Menu then
            render scene position rotation alpha
        Input.endFrame input
        window.requestAnimationFrame loop.Callback |> ignore
    | None -> ()

if Option.isSome scene then
    loop.Callback <- frame
    window.requestAnimationFrame loop.Callback |> ignore
