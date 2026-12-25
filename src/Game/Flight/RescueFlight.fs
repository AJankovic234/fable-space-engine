module internal SpaceEngine.RescueFlight

open SpaceEngine
open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.DockSession
open SpaceEngine.MissionFlow

module R = SilexRescue

let private snap (scene: Scene) =
    let ship = scene.World.Player
    scene.Input.StickX <- 0.
    scene.Input.StickY <- 0.
    scene.Camera.OpticsActive <- false
    Camera.framePlayer scene.Camera ship
    if scene.Rescue |> Option.exists (fun s -> s.Bare.IsSome && ship.ObbHalf.X < 3.) then
        scene.Camera.ChaseOffset <- Vec3(0.,4.7,21.)
    Camera.snap scene.Camera ship.Position ship.Rotation

let start (scene: Scene) =
    clearScreen scene
    scene.School.Step <- FlightSchool.Off
    scene.Rescue <- Some (R.create ())
    scene.Crew.Home <- Some (currentSector scene).Id
    scene.Camera.Mode <- Chase
    scene.Input.UiMode <- false
    scene.Hud.RadioTime <- 0.
    scene.Hud.BannerTime <- 0.
    scene.Hud.RewardTime <- 0.
    scene.MatchSpeed <- false
    Ship.reset scene.World.Player R.start Quat.identity
    scene.World.Player.Controls.Throttle <- 0.34
    snap scene
    setState scene States.playing

let private release (scene: Scene) (s: R.State) =
    let world = scene.World
    let player = world.Player
    if s.Phase = R.Lost then
        // Retry at the coupling, never replay the two-minute transfer.
        Squadron.reset scene.Squadron world
        world.Particles.Count <- 0
        world.Breakups.Clear()
        world.Lasers.Count <- 0
        world.Events.Clear()
        Ship.reset player (R.berth player.ObbHalf.X R.eight) Quat.identity
        Missiles.reload scene.Missiles
        Hud.resetImpacts scene.Hud
        scene.BoostReserve <- 1.
        scene.BoostLocked <- false
    scene.Crew.Members.[0].XP <- 0
    scene.Crew.Rescued <- Some true
    scene.Crew.Wing <- 0
    player.Shield <- player.MaxShield * (1.-R.shieldCost s)
    if s.Cell = R.Cut then player.ShieldDelay <- player.ShieldRechargeDelay
    CrewFlight.launch scene
    let wing = world.Wingman.Value
    Ship.reset wing (R.wingAt R.evacuation) (R.wingRotation R.evacuation)
    wing.Systems.Enabled <- true
    let bug = world.Enemies.[0]
    let brain = scene.Brains.[0]
    brain.Role <- EnemyRole.Gunship
    EnemyProfiles.configure bug brain.Role 1
    bug.ObbHalf <- ShipHardpoints.kharObbHalf
    bug.ObbCenter <- ShipHardpoints.kharObbCenter
    bug.Radius <- ShipHardpoints.kharRadius
    bug.GunLeft <- ShipHardpoints.kharGunLeft
    bug.GunRight <- ShipHardpoints.kharGunRight
    bug.MaxHull <- 220.
    bug.MaxShield <- 34.
    bug.CruiseSpeed <- 69.
    bug.LaserDamage <- 6.
    bug.FireInterval <- 0.34
    let initial = R.bugAt R.evacuation
    Ship.reset bug initial (Quat.lookRotation (player.Position-initial) Vec3.up)
    bug.Shield <- R.openingShield s bug.MaxShield
    if s.Reacquired then bug.ShieldDelay <- bug.ShieldRechargeDelay
    AI.reset brain bug initial
    player.Controls.Throttle <- 0.38
    player.Velocity <- Vec3(6.,0.,-7.)
    scene.Patrol <- [|brain.Role|]
    scene.Phase <- States.fighting
    scene.Spawned <- 1
    scene.EnemiesAlive <- 1
    scene.Hud.Target <- 0
    scene.Hud.ManualLock <- true
    s.BreakAway <- 0.
    R.enter s R.Defend
    snap scene
    Sound.uiConfirm scene.Sound

let approachPoint (local: Vec3) =
    DuelArena.hangarPosition + Quat.rotateVec3 DuelArena.hangarRotation local

let private finalApproach (world: World) time =
    let place (ship: Ship) p =
        ship.Position <- approachPoint p
        ship.Rotation <- DuelArena.hangarRotation
    place world.Player (R.carrierAt time)
    world.Wingman |> Option.iter (fun ship ->
        ship.Position <- approachPoint (R.landingAt time)
        ship.Rotation <- DuelArena.hangarRotation * R.landingRotation time)

let private home (scene: Scene) s =
    clearScreen scene
    scene.World.Particles.Count <- 0
    scene.World.Breakups.Clear()
    GpuParticles.clear scene.GpuParticles
    let player = scene.World.Player
    let hull,shield = player.Hull,player.Shield
    Ship.reset player (approachPoint (Vec3(5.,3.,166.))) DuelArena.hangarRotation
    player.Hull <- hull
    player.Shield <- shield
    CrewFlight.launch scene
    finalApproach scene.World 0.
    scene.World.Wingman |> Option.iter (fun ship ->
        ship.PrevPosition <- ship.Position
        ship.PrevRotation <- ship.Rotation)
    R.enter s R.Home
    scene.Camera.Mode <- Chase
    snap scene
    Sound.jumpGate scene.Sound

let private action (scene: Scene) (s: R.State) =
    match s.Phase with
    | R.Release | R.Lost -> release scene s
    | R.Home ->
        let port = (currentSector scene).Outpost
        let ship = scene.World.Player
        R.detach s ship
        let dock = port.Position + Vec3(0.,0.,port.DockRadius - 5.)
        ship.Position <- dock
        ship.PrevPosition <- dock
        ship.Rotation <- Quat.identity
        ship.PrevRotation <- Quat.identity
        scene.Dialogue <- DockDialogue.afterRescue (R.memory s)
        scene.Rescue <- None
        snap scene
        showDock scene true
        let crewTab = Browser.Dom.document.getElementById "tab-crew"
        crewTab.click ()
        crewTab.focus ()
        scene.Shop.Notice.textContent <- "24 gerettet · Silex hat die AETHER Ocelot in Hangar 04 abgestellt."
        scene.SaveDirty <- true
    | _ when R.dock s scene.World.Player ->
        scene.MatchSpeed <- false
        scene.Camera.OpticsActive <- false
        Sound.dockOpen scene.Sound
    | _ -> ()

let input (scene: Scene) (s: R.State) =
    let key = Input.wasPressed scene.Input
    if R.choosing s then
        if (key GameAction.Decoy || key GameAction.TurnThrottle) && R.answer s (key GameAction.Decoy) then
            Sound.uiConfirm scene.Sound
    elif key GameAction.OpenShop then
        if R.signal s then
            if s.Cell = R.Open then Sound.uiConfirm scene.Sound else Sound.uiClick scene.Sound
        else action scene s
    elif not s.Inspected && Input.isDown scene.Input GameAction.GhostPulse && R.inspecting s scene.World.Player then
        s.Inspected <- true
        Sound.targetLock scene.Sound

let private stop (ship: Ship) =
    let c = ship.Controls
    c.Throttle <- 0.
    c.Pitch <- 0.
    c.Yaw <- 0.
    c.Roll <- 0.
    c.Boost <- false
    c.Brake <- false
    c.Fire <- false
    ship.Velocity <- Vec3.zero
    ship.PitchRate <- 0.
    ship.YawRate <- 0.
    ship.RollRate <- 0.

let beforeStep (scene: Scene) (s: R.State) dt =
    let world = scene.World
    let ship = world.Player
    match s.Phase with
    | R.Seven | R.Eight ->
        let port = if s.Phase = R.Seven then R.seven else R.eight
        let distance = R.distanceToPort ship port
        let closing = Vec3.dot ship.Velocity (R.berth ship.ObbHalf.X port-ship.Position)
        let catchDistance = min 76. (32.+ Vec3.length ship.Velocity / max 1. ship.BrakeDamping)
        if R.onDockSide ship && distance < catchDistance && closing >= 0. then
            ship.Controls.Throttle <- 0.
            ship.Controls.Boost <- false
            ship.Controls.Brake <- true
    | R.Defend | R.Withdraw ->
        let enemy = world.Enemies.[0]
        if enemy.Alive then R.pursue s ship enemy dt
    | _ ->
        stop ship
        world.Wingman |> Option.iter stop
        if s.Phase = R.Home then finalApproach world s.Time
        world.Enemies.[0].Controls.Fire <- false
        if R.aligning s || s.Phase = R.Transfer || s.Phase = R.Evacuate || s.Phase = R.Release then
            let p,q = R.mooring s ship
            ship.Position <- p
            ship.Rotation <- q

let afterStep (world: World) (s: R.State) =
    if not (R.anchored s) then
        R.separate world.Player
        world.Wingman |> Option.iter R.separate
        if world.Enemies.[0].Alive then R.separate world.Enemies.[0]

let tracking (scene: Scene) (s: R.State) =
    R.canTrack s && Input.fire scene.Input

let update (scene: Scene) (s: R.State) dt =
    let world = scene.World
    let previous = s.Phase
    let found = s.Reacquired
    let before = s.Cell
    R.observe s (tracking scene s) dt
    if not found && s.Reacquired then Sound.targetLock scene.Sound
    R.advance s dt
    if before <> R.Cut && s.Cell = R.Cut then Sound.shieldBreak scene.Sound
    if s.Cell = R.Cut && (s.Phase = R.Evacuate || s.Phase = R.Release) then
        world.Player.Shield <- world.Player.MaxShield * (1.-R.shieldCost s)
        world.Player.ShieldDelay <- world.Player.ShieldRechargeDelay
    if previous <> s.Phase then
        Sound.uiConfirm scene.Sound
        if s.Phase = R.Transfer then R.attach s world.Player
        if s.Phase = R.Eight then
            world.Player.Velocity <- Vec3(2.5,0.,-1.5)
            snap scene
    if s.Phase = R.Home && s.Time >= R.pickupAt && s.Bare.IsSome then
        R.detach s world.Player
        Sound.uiConfirm scene.Sound
    match s.Phase with
    | R.Defend | R.Withdraw when not world.Player.Alive || not (world.Wingman |> Option.exists (fun wing -> wing.Alive)) ->
        R.enter s R.Lost
        world.Enemies.[0].Alive <- false
        world.Lasers.Count <- 0
    | R.Defend when R.pressured world.Enemies.[0] ->
        R.enter s R.Withdraw
        scene.Phase <- States.salvaging
        scene.Hud.Target <- -1
        scene.Hud.ManualLock <- false
        scene.MatchSpeed <- false
        scene.Squadron.Wing |> Option.iter (fun w ->
            w.Target <- -1
            w.Order <- Wingman.Order.FormUp)
    | R.Withdraw ->
        if s.Time > 4. then world.Enemies.[0].Alive <- false
        if R.clearOfWrecks world.Player.Position then home scene s
    | _ -> ()
