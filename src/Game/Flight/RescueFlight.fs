module internal SpaceEngine.RescueFlight

open SpaceEngine
open Fable.Core.JsInterop
open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.DockSession
open SpaceEngine.MissionFlow

module R = SilexRescue
module Radio = RescueRadio
module Hunter = RescueHunter

let mutable private lastVoice = ""

let private stopVoice () =
    lastVoice <- ""
    let api = PrologueAudio.prologAudio ()
    if not (isNull api) then api?stopVoice()

let private warmVoices () =
    let api = PrologueAudio.prologAudio ()
    if not (isNull api) then
        for id,_,_,_,_,_ in Radio.voiceClips do api?warm(id)

let private syncVoice (scene: Scene) (s: R.State) =
    if not scene.Sound.Muted then
        let api = PrologueAudio.prologAudio ()
        if not (isNull api) then
            match Radio.voiceOf s with
            | Some (id,pan,clean,net) when id <> lastVoice ->
                lastVoice <- id
                api?tryVoice(id,pan,clean,net)
            | _ -> ()

let private snap (scene: Scene) =
    let ship = scene.World.Player
    scene.Input.StickX <- 0.
    scene.Input.StickY <- 0.
    scene.Camera.OpticsActive <- false
    Camera.framePlayer scene.Camera ship
    if scene.Rescue |> Option.exists (fun s -> s.Bare.IsSome && ship.ObbHalf.X < 3.) then
        scene.Camera.ChaseOffset <- Vec3(0.,4.7,21.)
    Camera.snap scene.Camera ship.Position ship.Rotation

/// Vier fliegt selbst hin. Nach der Zusage bleibt das Schiff, wo es ist, samt Fahrt und Richtung.
let start (scene: Scene) briefed =
    clearScreen scene
    stopVoice ()
    warmVoices ()
    let ship = scene.World.Player
    if not briefed then
        // Einstieg ohne Probeflug: Kestrel im Rücken, Nase zur Marke.
        let dock = (currentSector scene).Outpost.Position
        let course = Vec3.normalize (R.transport-dock)
        Ship.reset ship (dock + course*320. + Vec3.unitY*40.) (Quat.lookRotation course Vec3.up)
        ship.Controls.Throttle <- 0.6
    ship.Hull <- ship.MaxHull
    ship.Shield <- ship.MaxShield
    ship.ShieldDelay <- 0.
    scene.School.Step <- FlightSchool.Off
    scene.Rescue <- Some { R.create () with Briefed = briefed; Origin = ship.Position; Course = ship.Rotation }
    scene.Crew.Home <- Some (currentSector scene).Id
    scene.Input.UiMode <- false
    scene.Hud.RadioTime <- 0.
    scene.Hud.BannerTime <- 0.
    scene.Hud.RewardTime <- 0.
    scene.MatchSpeed <- false
    if not briefed then
        scene.Camera.Mode <- Chase
        snap scene
    setState scene States.playing

/// Frischer Anlauf nach einem Verlust, ohne Trümmer und Schüsse von vorhin.
let private wipe (scene: Scene) =
    let world = scene.World
    Squadron.reset scene.Squadron world
    world.Particles.Count <- 0
    world.Breakups.Clear()
    world.Lasers.Count <- 0
    world.Events.Clear()
    world.Enemies.[0].Alive <- false
    Missiles.reload scene.Missiles
    Hud.resetImpacts scene.Hud
    scene.BoostReserve <- 1.
    scene.BoostLocked <- false

/// Anfang des Abschnitts, in dem Vier verunglückt ist. Umsteigen und Zelle neun wiederholen sich nie.
let private resume (scene: Scene) (s: R.State) =
    wipe scene
    let ship = scene.World.Player
    if s.Retry = R.Haul then Ship.reset ship (R.berth ship.ObbHalf.X R.transport) Quat.identity
    else Ship.reset ship s.Origin s.Course
    Radio.silence s
    stopVoice ()
    R.enter s s.Retry
    snap scene
    Sound.uiConfirm scene.Sound

/// Das leere Modul bleibt an der Martha. Ab hier fliegt das Schiff wieder frei, und der Käfer kommt.
let private release (scene: Scene) (s: R.State) =
    let world = scene.World
    let player = world.Player
    let retry = s.Phase = R.Lost
    let clock = if retry then R.evacuation else R.skirmish s
    R.detach s player
    if retry then
        wipe scene
        Ship.reset player (R.berth player.ObbHalf.X R.clinic) Quat.identity
        player.Shield <- player.MaxShield * (1.-R.shieldCost s)
    scene.Crew.Members.[0].XP <- 0
    scene.Crew.Rescued <- Some true
    scene.Crew.Wing <- 0
    CrewFlight.launch scene
    let wing = world.Wingman.Value
    Ship.reset wing (R.wingAt clock) (R.wingRotation clock)
    wing.Systems.Enabled <- true
    Hunter.coldStart s wing
    let bug = world.Enemies.[0]
    let brain = scene.Brains.[0]
    brain.Role <- EnemyRole.Gunship
    Hunter.arm bug
    Ship.reset bug (R.bugAt clock) (R.bugRotation clock)
    bug.Shield <- R.openingShield s bug.MaxShield
    if s.Reacquired then bug.ShieldDelay <- bug.ShieldRechargeDelay
    AI.reset brain bug bug.Position
    Hunter.engage s
    player.Controls.Throttle <- 0.45
    player.Velocity <- Vec3(5.,8.,-9.)
    scene.Patrol <- [|brain.Role|]
    scene.Phase <- States.fighting
    scene.Spawned <- 1
    scene.EnemiesAlive <- 1
    scene.Hud.Target <- 0
    scene.Hud.ManualLock <- true
    Radio.silence s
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

/// Den langen Rückweg kürzt der Anflug auf Hangar 04 ab. Was noch gesagt wird, läuft weiter.
let private home (scene: Scene) (s: R.State) =
    s.DockCallAt <- Radio.remaining s
    clearScreen scene
    scene.World.Particles.Count <- 0
    scene.World.Breakups.Clear()
    GpuParticles.clear scene.GpuParticles
    let player = scene.World.Player
    let hull,shield = player.Hull,player.Shield
    Ship.reset player (approachPoint (R.carrierAt 0.)) DuelArena.hangarRotation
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

let private action (scene: Scene) (s: R.State) =
    match s.Phase with
    | R.Release -> release scene s
    | R.Lost -> if s.Retry = R.Defend then release scene s else resume scene s
    | R.Home ->
        stopVoice ()
        let port = (currentSector scene).Outpost
        let ship = scene.World.Player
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
        scene.Shop.Notice.textContent <- "Alle 24 gerettet · Silex hat ihre AETHER Ocelot in Hangar 04 abgestellt."
        scene.SaveDirty <- true
    | _ when R.dock s scene.World.Player ->
        Radio.silence s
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
    | R.Outbound | R.Haul ->
        let port = R.port s
        let distance = R.distanceToPort ship port
        let closing = Vec3.dot ship.Velocity (R.berth ship.ObbHalf.X port-ship.Position)
        let catchDistance = min 76. (32.+ Vec3.length ship.Velocity / max 1. ship.BrakeDamping)
        if R.onDockSide ship port && distance < catchDistance && closing >= 0. then
            ship.Controls.Throttle <- 0.
            ship.Controls.Boost <- false
            ship.Controls.Brake <- true
    | R.Defend | R.Withdraw ->
        if world.Enemies.[0].Alive then Hunter.steer s world dt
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
    if R.flying s then
        let halfWidth = world.Player.ObbHalf.X
        R.separate s halfWidth world.Player
        world.Wingman |> Option.iter (R.separate s halfWidth)
        let bug = world.Enemies.[0]
        if bug.Alive then R.separate s halfWidth bug
        if s.Phase = R.Defend || s.Phase = R.Withdraw then Hunter.settle s bug
        Hunter.absorb world

let tracking (scene: Scene) (s: R.State) =
    R.canTrack s && Input.fire scene.Input

let private lose (scene: Scene) (s: R.State) retry =
    s.Retry <- retry
    Radio.silence s
    R.enter s R.Lost
    scene.World.Enemies.[0].Alive <- false
    scene.World.Lasers.Count <- 0

let update (scene: Scene) (s: R.State) dt =
    let world = scene.World
    let ship = world.Player
    let previous = s.Phase
    let found = s.Reacquired
    let before = s.Cell
    R.observe s (tracking scene s) dt
    if not found && s.Reacquired then Sound.targetLock scene.Sound
    R.advance s dt
    if before <> R.Cut && s.Cell = R.Cut then Sound.shieldBreak scene.Sound
    // Der Schneider hat den Schild angezapft. Er lädt erst wieder, wenn das Modul ab ist.
    if s.Cell = R.Cut && R.hasModule s then
        ship.Shield <- min ship.Shield (ship.MaxShield * (1.-R.shieldCost s))
        ship.ShieldDelay <- ship.ShieldRechargeDelay
    if previous <> s.Phase then
        Sound.uiConfirm scene.Sound
        Radio.silence s
        if s.Phase = R.Transfer then R.attach s ship
        if s.Phase = R.Haul then
            ship.Velocity <- Vec3(2.5,0.,-1.5)
            snap scene
    if R.glimpse s ship then Sound.tailWarning scene.Sound
    Radio.advance s world dt
    syncVoice scene s
    match s.Phase with
    | R.Outbound | R.Haul when not ship.Alive -> lose scene s s.Phase
    | R.Defend | R.Withdraw when not ship.Alive || not (world.Wingman |> Option.exists (fun wing -> wing.Alive)) ->
        lose scene s R.Defend
    | R.Defend when Hunter.beaten s ->
        R.enter s R.Withdraw
        scene.Phase <- States.salvaging
        scene.Hud.Target <- -1
        scene.Hud.ManualLock <- false
        scene.MatchSpeed <- false
        scene.Squadron.Wing |> Option.iter (fun w ->
            w.Target <- -1
            w.Order <- Wingman.Order.FormUp)
    | R.Withdraw ->
        if s.Time > 10. then world.Enemies.[0].Alive <- false
        if R.homeward ship.Position then home scene s
    | _ -> ()
