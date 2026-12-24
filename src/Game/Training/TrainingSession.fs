module SpaceEngine.TrainingSession

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.FlightControls
open SpaceEngine.FlightEvents
open SpaceEngine.FlightEffects
open SpaceEngine.ShipDrawing
open SpaceEngine.PortDrawing

// -------------------------------------------------------------------------------------
//  Schleife
// -------------------------------------------------------------------------------------

// Das Training teilt die GPU-Ressourcen, aber weder Welt noch Rundenzustand mit der Kampagne.
// Die Menüszene bleibt unverändert. Damit laufen auch Autosave und Missionsdirektor nicht mit.
let mutable internal duelSession: Scene option = None

let private resizeHud (hud: Hud) =
    let ratio = min 2.0 (max 1.0 window.devicePixelRatio)
    Hud.resize hud (max 1 (int (hud.Canvas.clientWidth * ratio))) (max 1 (int (hud.Canvas.clientHeight * ratio))) ratio

let mutable internal labOpen = false
let mutable internal labSession: (Scene * CombatLab.State) option = None

let internal loadLab (menu: Scene) (state: CombatLab.State option) =
    if not labOpen then Sound.unlock menu.Sound
    labOpen <- true
    (document.getElementById "flight-menu").hidden <- true
    Input.reset menu.Input
    menu.Input.UiMode <- true
    menu.Input.SaveDialogOpen <- true
    GpuParticles.clear menu.GpuParticles
    Hud.clear menu.Hud
    Sound.setMusicCombat menu.Sound false
    Sound.setSceneMode menu.Sound 0
    labSession <-
        state |> Option.map (fun s ->
            let fleet = ShipCatalog.create ()
            fleet.Active <- DuelFlight.catalogHull s.Config.Blue.Hull
            fleet.Kit <- s.Config.Blue.Kit
            let camera, hud =
                match labSession with
                | Some (previous, old) when obj.ReferenceEquals(old.Config, s.Config) -> previous.Camera, previous.Hud
                | _ -> Camera.create (), Hud.create menu.Hud.Canvas
            let view =
                { menu with World = s.World; Brains = Array.init s.Red.Length AI.createBrain
                            Camera = camera; Hud = hud; Fleet = fleet
                            State = Playing; Trading = false; School = FlightSchool.create (); Sortie = CapitalFlight.create ()
                            CombatLights = CombatLights.create (); Time = s.World.Time; LastTimestamp = -1.0 }
            resizeHud view.Hud
            view, s)

let internal exitLab (menu: Scene) =
    labOpen <- false
    labSession <- None
    Input.reset menu.Input
    menu.Input.UiMode <- true
    menu.Input.SaveDialogOpen <- false
    menu.LastTimestamp <- -1.0
    GpuParticles.clear menu.GpuParticles
    resizeHud menu.Hud
    Hud.clear menu.Hud
    setState menu Menu

let internal frameLab (view: Scene) (s: CombatLab.State) timestamp =
    let renderer, camera = view.Renderer, view.Camera
    let elapsed = if view.LastTimestamp < 0.0 then 0.0 else max 0.0 (min 0.1 ((timestamp - view.LastTimestamp) / 1000.0))
    view.LastTimestamp <- timestamp
    // Keine Missionsereignisse, Belohnungen oder Statistik des Spielstands auslösen.
    let observe () =
        for event in s.World.Events do
            CombatLights.observe view.CombatLights s.World event
            match event with
            | LaserFired(team, position, _) ->
                let side = if team = Team.Enemy then s.Config.Red else s.Config.Blue
                Sound.laserAt view.Sound (team <> Team.Enemy) position false 0 (ShipCatalog.shotSound side.Hull side.Kit) 0
                if team <> Team.Enemy && s.Blue |> Array.exists (fun p -> s.World.Time - p.Ship.LastLaserAt < 1.5 * PhysicsStep && p.Ship.LastLaserGuns >= Ship.LanceGuns) then
                    Sound.laserAt view.Sound true position false 0 CombatVfx.LanceEffect 0
            | ChenFired p -> Sound.chenDefense view.Sound p
            | NetThrown(_, p, trap) -> Sound.netThrown view.Sound p trap
            | Netted(_, p, _) -> Sound.netted view.Sound p
            | VenomBurst(_, p) -> Sound.venomBurst view.Sound p
            | Pounced(_, p) -> Sound.pounce view.Sound p
            | Pierced(_, p, soft) -> Sound.pierced view.Sound p soft
            | PodTaken(_, p) -> Sound.podTaken view.Sound p
            | ShakenOff(_, p) -> Sound.shakenOff view.Sound p
            | PodSeated(_, p) -> Sound.podSeated view.Sound p
            | PodFreed(_, p) -> Sound.podFreed view.Sound p
            | PodRescued(_, p) -> Sound.podRescued view.Sound p
            | HuskFlung(_, p) -> Sound.huskFlung view.Sound p
            | HuskBroken(_, p) -> Sound.huskBroken view.Sound p
            | Intercepted(p,_) -> Sound.explosionAt view.Sound 0.45 p
            // Ein Schiff ohne Kapsel explodiert nicht, es treibt leer weiter.
            | ShipDestroyed(victim, position, slot) ->
                let hollow =
                    match victim with
                    | Team.Enemy -> slot >= 0 && s.World.Enemies.[slot].Juice.Hollow
                    | Team.Wingman -> s.World.Wingman |> Option.exists (fun ship -> ship.Juice.Hollow)
                    | _ -> s.World.Player.Juice.Hollow
                if not hollow then Sound.explosionAt view.Sound 1.5 position
            | _ -> ()
    let controls = CombatLabView.advance elapsed observe
    view.Time <- s.World.Time
    if Renderer.resize renderer then resizeHud view.Hud
    let center = CombatLabView.positionCamera s camera controls (Renderer.aspect renderer) elapsed
    Sound.setListener view.Sound camera.Position camera.Rotation
    Sound.setSceneMode view.Sound (if controls.Running then 1 else 2)
    Sound.setMusicCombat view.Sound controls.Running
    Lights.clearPoints renderer.Lights
    GpuParticles.setClock view.GpuParticles view.Time
    pushFlashLights view
    CombatLights.push view.CombatLights renderer.Lights view.Time
    CombatLights.bolts renderer.Lights view.World view.Brains false false 0.0
    pushParticles view 0.0
    OutfitVisuals.clear view.Outfit
    let blue, red = simulatorBatch view s.Config.Blue.Hull, simulatorBatch view s.Config.Red.Hull
    let batches = if obj.ReferenceEquals(blue, red) then [| blue |] else [| blue; red |]
    // Vor den Effekten: Die leeren Schiffe einer Raubwanze liegen in denselben Stapeln.
    for batch in batches do InstanceBatch.clear batch
    let fx = pushLasers view 0.0 None
    // Nach den Partikeln, sonst löscht pushParticles das Leuchten der Täuschkörper.
    InstanceBatch.clear view.MissileBatch
    let missiles (rack: MissileRack) (targets: CombatLab.Pilot[]) =
        for m in rack.Missiles do
            if m.Alive then pushMissile view 1.0 m (Array.tryItem m.Target targets |> Option.map (fun p -> p.Ship))
    missiles s.BlueRack s.Red
    missiles s.RedRack s.Blue
    InstanceBatch.clear view.BeamBatch
    for pilot in Array.append s.Blue s.Red do
        match pilot.Beam with
        | Some beam when pilot.Ship.Alive && beam.Charge > 0.0 ->
            let hit = if beam.Firing then beam.Impact else beam.Emitter
            BeamVisuals.push view.BeamBatch view.GlowBatch renderer.Lights camera.Rotation view.Time beam beam.Emitter hit 0.6
        | _ -> ()
    let rocks =
        if s.World.Asteroids.Count = 0 then Array.empty
        else
            Frustum.update view.AsteroidFrustum renderer.ViewProj
            let batches = view.AsteroidBatches.[0].Value
            pushAsteroids view batches 0.0
            batches
    InstanceBatch.clear view.ShieldBatch
    InstanceBatch.clear view.ExhaustBatch
    InstanceBatch.clear view.EngineHaloBatch
    let ships (side: CombatLab.Pilot[]) hull batch r g b =
        let engines =
            if hull = DuelFlight.WraithHull then StealthWingMeshes.wraithDrives
            else PlayerMeshes.hulls.[hull].Engines
        for pilot in side do
            let ship = pilot.Ship
            if ship.Alive then
                let p, q, flash = ship.Position, ship.Rotation, ship.HitFlash
                WeaponVisuals.defense fx view.Hardware ship p q true pilot.Defense
                if pilot.Beam.IsNone then
                    WeaponVisuals.mounts fx ship p q view.Outfit true (ship.IsDaaFrigate || ship.IsRaupe) false
                    if Ship.throwsBlades ship then
                        WeaponVisuals.blades view.Hardware p q (Physics.heldBlades s.World ship pilot.Slot)
                InstanceBatch.push batch p q Vec3.one (r+flash) (g+flash) (b+flash) (flash*0.35)
                for nozzle, radius in engines do
                    pushEngineHalo view p q nozzle (2.4*radius) r g b
                    pushFlame view p q nozzle (0.5+1.6*ship.Controls.Throttle+3.4*ship.Boost) radius r g b
                if ship.ShieldFlash > 0.01 then
                    let f = ship.ShieldFlash
                    InstanceBatch.push view.ShieldBatch (p+Quat.rotateVec3 q ship.ObbCenter) q (ship.ObbHalf*1.2) (r*f) (g*f) (b*f) 1.0
    ships s.Blue s.Config.Blue.Hull blue 0.46 1.2 1.7
    ships s.Red s.Config.Red.Hull red 1.7 0.68 0.43
    renderer.VeilDensity <- 0.0
    let struct (near, far) = Universe.haze -1
    renderer.HazeNear <- near
    renderer.HazeFar <- far
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    Renderer.beginShadows renderer center Layout.ShadowRadius
    for batch in batches do Renderer.drawShadow renderer batch
    for batch in view.Outfit.Visible do Renderer.drawShadow renderer batch
    WeaponVisuals.each (Renderer.drawShadow renderer) view.Hardware
    for batch in rocks do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer view.MissileBatch
    Renderer.endShadows renderer
    SkyBackdrop.draw renderer view.Sky camera 0
    for batch in rocks do Renderer.draw renderer batch
    for batch in batches do Renderer.draw renderer batch
    for batch in view.Outfit.Visible do Renderer.draw renderer batch
    WeaponVisuals.each (Renderer.draw renderer) view.Hardware
    Renderer.draw renderer view.MissileBatch
    Renderer.draw renderer view.DebrisBatch
    Renderer.draw renderer view.HullFragments
    Renderer.draw renderer view.ShieldBatch
    Renderer.draw renderer view.LaserBatch
    Renderer.draw renderer view.VfxRingBatch
    Renderer.draw renderer view.VfxStreakBatch
    Renderer.draw renderer view.Hardware.Column
    Renderer.draw renderer view.MissileTrailBatch
    if view.BeamBatch.Count > 0 then Renderer.draw renderer view.BeamBatch
    Renderer.draw renderer view.GlowBatch
    Renderer.draw renderer view.ExhaustBatch
    Renderer.draw renderer view.EngineHaloBatch
    GpuParticles.draw renderer view.GpuParticles camera.View camera.Fov 0.0 0.0 0.0
    Renderer.setEffects renderer 0.0 0.0
    Renderer.endFrame renderer
    CombatLabView.drawMarkers view.Hud renderer.ViewProj s

let private duelScreen (view: Scene) =
    let s = view.Training.Value
    let ui = s.Phase = Duel.Briefing || s.Phase = Duel.Paused || s.Phase = Duel.Debrief
    let input = view.Input
    if ui <> input.UiMode then
        Input.reset input
        input.UiMode <- ui
        if ui then document.exitPointerLock()
        else
            (document.activeElement :?> HTMLElement).blur()
            input.FocusLost <- false
    DuelUi.show s

let private newDuel (menu: Scene) start =
    let s = DuelUi.selection ()
    let fleet = ShipCatalog.create ()
    fleet.Active <- DuelFlight.catalogHull s.Hull
    // Klang und Mündungsfeuer richten sich nach der gewählten Bordwaffe.
    fleet.Kit <- s.Kit
    let view =
        { menu with Training = Some s; World = s.World; Brains = s.Brains; Missiles = s.Weapons.Rack
                    Hud = Hud.create menu.Hud.Canvas; Camera = Camera.create (); Fleet = fleet
                    State = Playing; School = FlightSchool.create (); Sortie = CapitalFlight.create ()
                    Trading = false; Wave = 1; Cargo = TradeSystem.createCargo 0
                    Research = Research.create (); Upgrades = Array.zeroCreate 3; Pickups = Salvage.create ()
                    Trails = EngineTrails.create s.World.Enemies.Length 0; CombatLights = CombatLights.create ()
                    Shake = 0.0; LookBack = false; Time = 0.0; LastTimestamp = -1.0; Accumulator = 0.0 }
    view.Camera.Zoom <- menu.Camera.Zoom
    if s.Hull = -1 then
        view.Camera.ChaseOffset <- Vec3(0.0,5.4,21.0)
        view.Camera.CockpitOffset <- Vec3(0.0,1.05,-3.35)
    else Camera.framePlayer view.Camera s.World.Player
    resizeHud view.Hud
    GpuParticles.clear view.GpuParticles
    Input.reset menu.Input
    menu.Input.LookX <- 0.0
    menu.Input.LookY <- 0.0
    duelSession <- Some view
    (document.getElementById "flight-menu").hidden <- true
    if start then Duel.start s
    Camera.snap view.Camera s.World.Player.Position s.World.Player.Rotation
    duelScreen view

let internal duelCommand (menu: Scene) command =
    match command, duelSession with
    | DuelUi.Choose, _ when menu.State = Menu ->
        Sound.unlock menu.Sound
        newDuel menu false
    | DuelUi.Exit, Some _ ->
        duelSession <- None
        (document.getElementById "duel").hidden <- true
        document.exitPointerLock()
        Input.reset menu.Input
        menu.Input.UiMode <- true
        menu.Input.LookX <- 0.0
        menu.Input.LookY <- 0.0
        menu.LastTimestamp <- -1.0
        GpuParticles.clear menu.GpuParticles
        resizeHud menu.Hud
        Hud.clear menu.Hud
        Sound.setMusicCombat menu.Sound false
        Sound.updateEngine menu.Sound false 0.0 0.0
        setState menu Menu
        (document.getElementById "menu-duel").focus()
    | DuelUi.Restart, Some _ -> newDuel menu true
    | DuelUi.Next, Some view ->
        let s = view.Training.Value
        match s.Exercise with
        | Some ex when s.Phase = Duel.Debrief ->
            DuelUi.advance ex.Lesson
            newDuel menu true
        | _ -> ()
    | DuelUi.Launch, Some view ->
        let s = view.Training.Value
        Duel.start s
        Camera.snap view.Camera s.World.Player.Position s.World.Player.Rotation
        view.LastTimestamp <- -1.0
        view.Accumulator <- 0.0
        GpuParticles.clear view.GpuParticles
        duelScreen view
    | DuelUi.Continue, Some view ->
        Duel.resume view.Training.Value
        view.LastTimestamp <- -1.0
        duelScreen view
    | _ -> ()

let private pushDuelShields (view: Scene) alpha =
    let draw (ship: Ship) scale =
        if ship.ShieldFlash > 0.02 then
            let q = Quat.slerp ship.PrevRotation ship.Rotation alpha
            let p = Vec3.lerp ship.PrevPosition ship.Position alpha
            let size = Vec3.one * (0.12 * ship.Radius)
            DuelFeedback.shieldWave ship scale (fun local intensity ->
                InstanceBatch.push view.GlowBatch (p + Quat.rotateVec3 q local) view.Camera.Rotation size
                    (0.35*intensity) (1.8*intensity) (3.4*intensity) 1.0)
    let s = view.Training.Value
    let p = s.World.Player
    if view.Camera.Mode = Chase then
        draw p (playerShieldScale view (s.Hull = -1))
    for ship in s.World.Enemies do draw ship (ship.ObbHalf * 1.2)
    match s.Wing with
    | Some wing when p.Alive || view.Camera.Mode = Chase -> draw wing.Ship (wing.Ship.ObbHalf * 1.2)
    | _ -> ()

let private renderDuel (view: Scene) alpha =
    let s = view.Training.Value
    let renderer, camera, hud = view.Renderer, view.Camera, view.Hud
    let player = Duel.activePilot s
    let preview = s.Phase = Duel.Briefing
    if Renderer.resize renderer then resizeHud hud
    let position = Vec3.lerp player.PrevPosition player.Position alpha
    let rotation =
        if preview then
            let azimuth = 2.5 + 0.32 * sin (view.Time * 0.35)
            let compact = hud.Width <= 820.0
            let offset = if compact then Vec3(0.0,-0.28,1.0) else Vec3(-0.19 * Renderer.aspect renderer,0.0,1.0)
            let distance = (if compact then 6.8 else 3.0) * max 2.5 player.Radius
            camera.Fov <- 0.82
            camera.Position <- position + offset * distance
            camera.Rotation <- Quat.identity
            Quat.fromAxisAngle Vec3.unitX 0.38 * Quat.fromAxisAngle Vec3.unitY azimuth
        else
            Quat.slerp player.PrevRotation player.Rotation alpha
    let backstep = (1.0 - alpha) * PhysicsStep
    Camera.updateMatrices camera (Renderer.aspect renderer)
    let rocks =
        if s.World.Asteroids.Count = 0 then Array.empty
        else
            Frustum.update view.AsteroidFrustum renderer.ViewProj
            let batches = view.AsteroidBatches.[0].Value
            pushAsteroids view batches backstep
            batches
    Lights.clearPoints renderer.Lights
    GpuParticles.setClock view.GpuParticles s.World.Time
    EngineTrails.frame view.Trails view.GpuParticles
    if not preview && s.Arena.Belt then
        EngineTrails.beltDust view.Trails view.GpuParticles s.World.Asteroids camera.Position
    if preview then
        let r = player.Radius
        Lights.addPoint renderer.Lights position.X (position.Y + r) (position.Z + r) (r * 4.0) 0.65 0.87 1.0 2.4
        Lights.addPoint renderer.Lights (position.X - r) (position.Y + r) (position.Z - r) (r * 4.0) 1.0 0.6 0.28 2.0
    else
        pushFlashLights view
        CombatLights.push view.CombatLights renderer.Lights s.World.Time
        CombatLights.bolts renderer.Lights s.World s.Brains false false backstep
    pushShips view position rotation alpha
    let wingBatch = if preview then None else s.Wing |> Option.bind (fun wing -> pushWingman view wing alpha)
    if preview then
        for batch in view.EnemyBatches do InstanceBatch.clear batch
    pushParticles view backstep
    pushLasers view backstep (Some (position,rotation,alpha)) |> ignore
    pushDuelMissiles view s.Weapons alpha
    if not preview then pushDuelShields view alpha
    if not preview then pushDust view
    renderer.VeilDensity <- 0.0
    let struct (near, far) = Universe.haze -1
    renderer.HazeNear <- near
    renderer.HazeFar <- far
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    let hull = playerBatch view
    // Wer selbst die Vrak-Ghulath fliegt, teilt sich den Stapel mit ihr.
    let hunters = hunterBatch view |> Option.filter (fun batch -> not preview && not (obj.ReferenceEquals(batch, hull)))
    Renderer.beginShadows renderer position Layout.ShadowRadius
    Renderer.drawShadow renderer hull
    for batch in view.Outfit.Visible do Renderer.drawShadow renderer batch
    WeaponVisuals.each (Renderer.drawShadow renderer) view.Hardware
    for batch in rocks do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer view.MissileBatch
    wingBatch |> Option.iter (Renderer.drawShadow renderer)
    for batch in view.EnemyBatches do Renderer.drawShadow renderer batch
    hunters |> Option.iter (Renderer.drawShadow renderer)
    Renderer.endShadows renderer
    SkyBackdrop.draw renderer view.Sky camera 0
    for batch in rocks do Renderer.draw renderer batch
    Renderer.draw renderer hull
    wingBatch |> Option.iter (Renderer.draw renderer)
    for batch in view.Outfit.Visible do Renderer.draw renderer batch
    WeaponVisuals.each (Renderer.draw renderer) view.Hardware
    if not preview then
        for batch in view.EnemyBatches do Renderer.draw renderer batch
        hunters |> Option.iter (Renderer.draw renderer)
        Renderer.draw renderer view.DebrisBatch
        Renderer.draw renderer view.HullFragments
        Renderer.draw renderer view.DustBatch
        Renderer.draw renderer view.ShieldBatch
        Renderer.draw renderer view.LaserBatch
        Renderer.draw renderer view.MissileBatch
        Renderer.draw renderer view.VfxRingBatch
        Renderer.draw renderer view.VfxStreakBatch
        Renderer.draw renderer view.Hardware.Column
        Renderer.draw renderer view.MissileTrailBatch
        Renderer.draw renderer view.GlowBatch
    Renderer.draw renderer view.ExhaustBatch
    Renderer.draw renderer view.EngineHaloBatch
    if not preview then
        let v = player.Velocity
        GpuParticles.draw renderer view.GpuParticles camera.View camera.Fov v.X v.Y v.Z
    Renderer.setEffects renderer player.Boost player.HitFlash
    Renderer.endFrame renderer
    Hud.clear hud
    if not preview then
        hud.ViewRotation <- Camera.viewRotation camera
        hud.Muted <- view.Sound.Muted
        DuelUi.prepareHud s view.Input hud
        let sight = Hud.prepareFlight hud renderer.ViewProj s.World alpha position rotation true
        Hud.drawFlight hud renderer.ViewProj (Renderer.aspect renderer) camera.Mode camera.OpticsActive
            s.World s.Brains 0 view.Pickups -1.0 view.Input alpha position rotation 1 0
            (Duel.remaining s) true FlightSchool.Off sight
        DuelUi.drawWing s hud renderer.ViewProj alpha
        DuelUi.drawCapsules s hud renderer.ViewProj alpha
        DuelUi.drawWeapons s hud
        DuelUi.drawSucker s hud
        if s.Exercise.IsNone then DuelUi.drawSystems s.World hud s.Weapons true
        Hud.drawWorldMarkers hud


let private flyDuel (view: Scene) dt =
    let s, input, camera = view.Training.Value, view.Input, view.Camera
    let before = Duel.activePilot s
    let pressed = Input.wasPressed input
    if s.Phase <> Duel.Debrief then
        if pressed GameAction.ToggleCamera then Camera.toggleMode camera
        if pressed GameAction.ToggleOptics then camera.OpticsActive <- not camera.OpticsActive
        if pressed GameAction.ToggleMouseMode then Input.toggleMouseMode input
        if pressed GameAction.InvertPitch then input.InvertPitch <- not input.InvertPitch
        if pressed GameAction.ToggleMute then Sound.toggleMute view.Sound
        if pressed GameAction.MouseSlower || pressed GameAction.MouseFaster then
            Input.adjustMouseSensitivity input (pressed GameAction.MouseFaster)
            Hud.notify view.Hud "MAUS" (string (Input.mouseSensitivityPercent input) + " %") 1.0
        if pressed GameAction.ZoomIn then camera.Zoom <- max 0.6 (camera.Zoom - 0.2)
        if pressed GameAction.ZoomOut then camera.Zoom <- min 2.2 (camera.Zoom + 0.2)
        Duel.capture s input
    let simDt = simulationDelta (s.Phase = Duel.Flying) dt
    view.Time <- view.Time + simDt
    view.Accumulator <- min (PhysicsStep * float MaxStepsPerFrame) (view.Accumulator + simDt)
    while view.Accumulator >= PhysicsStep do
        Duel.step s input (Camera.steeringGain camera) PhysicsStep
        processEvents view
        match s.Feedback.Pass with
        | Some pass ->
            Sound.flyby view.Sound pass.Pan pass.Sweep pass.Speed pass.Gain
            s.Feedback.Pass <- None
        | None -> ()
        for cue in s.Weapons.Cues do
            match cue with
            | DuelWeapons.Locked -> Sound.targetLock view.Sound
            | DuelWeapons.Fired -> Sound.torpedoLaunch view.Sound
            | DuelWeapons.Warning -> Sound.missileAlert view.Sound
            | DuelWeapons.Ejected -> Sound.flareLaunch view.Sound
            | DuelWeapons.Denied -> Sound.uiError view.Sound
            | DuelWeapons.Impact point ->
                Sound.explosionAt view.Sound 0.9 point
                CombatLights.explosion view.CombatLights s.World.Time point 24.0
        if CombatCues.takeTail s.Cues then Sound.tailWarning view.Sound
        Hud.update view.Hud PhysicsStep
        view.Accumulator <- view.Accumulator - PhysicsStep
    let alpha = view.Accumulator / PhysicsStep
    let player = Duel.activePilot s
    // Ohne Kapsel gibt es kein Cockpit mehr. Du siehst dein leeres Schiff von außen.
    if not player.Alive && player.Juice.Hollow && camera.Mode = Cockpit then
        camera.Mode <- Chase
        Camera.snap camera player.Position player.Rotation
    if not (obj.ReferenceEquals(player,before)) then
        Hud.resetImpacts view.Hud
        camera.Mode <- Chase
        Camera.snap camera player.Position player.Rotation
    let rotation = Quat.slerp player.PrevRotation player.Rotation alpha
    let position = Vec3.lerp player.PrevPosition player.Position alpha
    let back = Input.isDown input GameAction.LookBack
    Input.relaxLook input dt
    let speed = Vec3.dot player.Velocity (Quat.forward rotation) / player.CruiseSpeed
    let turn = player.YawRate / player.MaxYawRate
    Camera.followPilot camera position rotation speed turn player.Boost back input.LookX input.LookY (back <> view.LookBack) dt
    camera.Position <- camera.Position + DuelFeedback.cameraOffset s.Feedback camera
    if s.Arena.Belt then keepCameraOutOfRock view
    view.LookBack <- back
    camera.Jolt <- if view.Shake > 0.01 then Camera.shakeRotation view.Shake s.World.Time else Quat.identity
    view.Shake <- view.Shake * exp (-7.0 * dt)
    duelScreen view

let internal frameDuel (menu: Scene) (view: Scene) timestamp =
    let s, input = view.Training.Value, view.Input
    let dt = if view.LastTimestamp < 0.0 then 0.0 else max 0.0 (min 0.1 ((timestamp - view.LastTimestamp) / 1000.0))
    view.LastTimestamp <- timestamp
    let pressed = Input.wasPressed input
    let pause = pressed GameAction.Pause || (s.Wing.IsNone && pressed GameAction.ToggleHelp)
    if s.Phase <> Duel.Briefing && pressed GameAction.LeaveSchool then duelCommand menu DuelUi.Choose
    else
        match s.Phase with
        | Duel.Briefing ->
            view.Time <- view.Time + dt
            if pressed GameAction.Confirm then duelCommand menu DuelUi.Launch
        | Duel.Paused ->
            if pause || pressed GameAction.Confirm then duelCommand menu DuelUi.Continue
        | Duel.Debrief when s.FinishDelay <= 0.0 ->
            if pressed GameAction.Confirm then duelCommand menu (if s.Exercise.IsSome then DuelUi.Next else DuelUi.Restart)
        | Duel.Flying when pressed GameAction.Confirm && Duel.rescuing s ->
            Duel.leave s
            duelScreen view
        | Duel.Flying | Duel.Countdown when pause || input.FocusLost ->
            Duel.pause s
            duelScreen view
        | _ -> flyDuel view dt
        let live = s.Phase = Duel.Flying
        Sound.setSceneMode view.Sound (if live then 1 elif s.Phase = Duel.Paused then 2 else 0)
        Sound.setListener view.Sound view.Camera.Position view.Camera.Rotation
        Sound.setMusicCombat view.Sound (live && (s.Exercise.IsSome || s.World.Time < s.Feedback.CombatUntil))
        Sound.setFlightContext view.Sound view.Fleet.Active 0 0 (view.Camera.Mode = Cockpit) 0 0.0 false
        let pilot = Duel.activePilot s
        Sound.updateEngine view.Sound live pilot.Controls.Throttle pilot.Boost
        view.Graphics.Frame(live, dt * 1000.0)
        renderDuel view (view.Accumulator / PhysicsStep)
    Input.endFrame input
