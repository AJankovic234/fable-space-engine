module SpaceEngine.FlightSave

open SpaceEngine.SceneState
open SpaceEngine.FlightState

let internal snapshot (scene: Scene) =
    let run =
        { Trading = scene.Trading; SectorId = (currentSector scene).Id; Wave = scene.Wave
          CourseTarget = scene.CourseTarget; CourseVia = scene.CourseVia
          WreckSalvage = if scene.WreckSalvage.IsEmpty then None else Some (scene.WreckSalvage |> Map.toArray |> Array.map snd)
          SalvagedMissiles = if scene.Missiles.Reserve > 0 then Some scene.Missiles.Reserve else None
          WreckVoices = if WreckVoices.saved () <> 0 then Some (WreckVoices.saved ()) else None
          PortPackets = if scene.PortPackets = 0 then None else Some scene.PortPackets
          OuterFlight = if scene.Trading then Some scene.OuterFlight else None
          Marauders = if scene.Trading then Some scene.Marauders else None
          Defense = if scene.Trading then Some scene.Defense.Timers else None
          Poi = if scene.Trading then Some scene.Poi else None
          Operation = if scene.Trading then SectorOps.snapshot sectorOps scene.Sector else None
          Watch = if scene.Trading then Some scene.Watch else None
          Phase = (match scene.Phase with Intermission -> 0 | Fighting -> 1 | Salvaging -> 2)
          PhaseTimer = scene.PhaseTimer; Spawned = scene.Spawned; SpawnTimer = scene.SpawnTimer
          Patrol = Array.map int scene.Patrol; Score = scene.Score; Kills = scene.Kills
          Interception = scene.Interception
          Profit = scene.TradeProfit; Trips = scene.Trips; Docked = (scene.State = Refitting)
          Completed = (scene.State = Victory); Combo = scene.Hud.Combo; ComboTimer = scene.Hud.ComboTimer
          HeardContacts = Some (DockContact.heard scene.Contact)
          Dialogue = if scene.Trading && DockDialogue.isRescue scene.Dialogue then Some scene.Dialogue else None
          School = if scene.Trading then Some scene.School else None
          Blockade = if scene.Trading then Some scene.Blockade else None
          Economy = if scene.Trading then Some scene.Economy else None
          Sortie = if scene.Trading then Some scene.Sortie else None
          Fleet = Some scene.Fleet
          Origin = if scene.Trading then KestrelWake.current () else None
          Crew = if scene.Trading then Some scene.Crew else None
          Discovery = if scene.Trading && (Discovery.saved ()).Length > 0 then Some (Discovery.saved ()) else None
          Recovery = None }
    let settings =
        { Camera = (if scene.Camera.Mode = Cockpit then 1 else 0); Muted = scene.Sound.Muted
          InvertPitch = scene.Input.InvertPitch; Sensitivity = scene.Input.MouseSensitivity }
    { GameSave.capture run settings (SaveUi.now()) scene.World scene.Brains scene.Wallet scene.Cargo scene.Markets scene.Upgrades scene.Turret scene.Pickups with
        Research = Some scene.Research
        DaaTurrets = if scene.DaaTurrets.Length > 0 then Some (Array.map GameSave.captureTurret scene.DaaTurrets) else None }

let internal saveFlight (scene: Scene) slot =
    if canSave scene then
        let data = snapshot scene
        let json = GameSave.encode data
        let result = SaveStore.write storage slot json GameSave.isValid
        if result.Ok then
            scene.ResumeJson <- Some json
            scene.Hud.HasSave <- true
        if slot = "auto" then
            scene.SaveDirty <- false
            scene.FlightChanged <- not result.Ok
            scene.SaveTimer <- 0.0
            scene.SaveRetryDelay <- if result.Ok then 0.0 else 20.0
        if result.Ok then
            saveNotice scene false (if slot = "auto" then "Automatisch gesichert · F8" else SaveUi.label slot + " gesichert.")
            if slot <> "auto" then Sound.tradeConfirm scene.Sound
        else
            saveNotice scene true result.Error
            if scene.Saves.Visible then Sound.uiError scene.Sound
