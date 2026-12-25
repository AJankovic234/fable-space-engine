module internal SpaceEngine.RescueView

open SpaceEngine
open SpaceEngine.SceneState
open SpaceEngine.HudDrawing
open SpaceEngine.FlightEffects

module R = SilexRescue
module Radio = RescueRadio
module Walk = SilexFlight

let private GreenSoft = "rgba(150, 240, 190, 0.62)"

/// Wo der Name einer Marke steht. Liegen Ziele hintereinander, weichen die Namen einander aus.
type private Label = Auto | Below | Beside

/// Niemand schaut gerade selbst durch Cockpit, Optik oder freie Kamera.
let private directed (scene: Scene) =
    scene.Camera.Mode = Chase && not scene.Input.MouseLook && not scene.LookBack && not scene.Camera.OpticsActive

let consoleShot (scene: Scene) (s: R.State) =
    s.Phase = R.Evacuate && s.Time >= R.readerAt && s.Time < 95. && directed scene

/// Bei den Aufnahmen des Raumgangs liegt die ganze Schattenkarte auf der Figur.
let shadowFocus (scene: Scene) =
    match scene.Rescue with
    | Some s when s.Phase = R.Evacuate && s.Time >= 70. && s.Time < R.readerAt && directed scene ->
        Some (Walk.rootAt scene.World.Player.ObbHalf.X s.Time)
    | _ -> None

// Camera movement is local to the shot. Leave the docked pilot in control
// of cockpit view, free look and the contact camera throughout.
let frame (scene: Scene) (s: R.State) =
    let cam = scene.Camera
    let ship = scene.World.Player
    let t = s.Time
    let follow eye point fov =
        cam.Position <- eye
        cam.Rotation <- Quat.lookRotation (point-eye) Vec3.up
        cam.Fov <- fov
    // Um breite Schiffe herum braucht jede Aufnahme mehr Abstand.
    let size = if ship.ObbHalf.X > 3. then 1.75 else 1.
    if RescueFlight.tracking scene s then
        let eye = ship.Position + Vec3(1.,ship.ObbHalf.Y+2.+12.*R.ease ((t-23.)/4.),-3.)
        let contact = R.bugAt t
        let zoom = min 0.55 (max 0.11 (55. / max 1. (Vec3.distance contact eye)))
        follow eye contact zoom
    elif directed scene then
        match s.Phase with
        | R.Home ->
            let point = RescueFlight.approachPoint
            let wing = R.landingAt t
            if t < 4. then
                // Hinter den dreien her, Kestrel voraus.
                let u = R.ease (t/4.)
                follow (point (Vec3(31.-8.*u,25.-5.*u,436.-44.*u))) (point (Vec3(-20.,-1.,150.))) 0.80
            elif t < 7.5 then
                // Vom Tor aus: Vier und Silex kommen herein, dahinter die Martha.
                let u = R.ease ((t-4.)/3.5)
                follow (point (Vec3(27.-5.*u,2.+2.*u,58.))) (point (Vec3(-24.,4.,190.))) 0.86
            elif t < 15.5 then
                let u = R.ease ((t-7.5)/8.)
                let eye = point (Vec3(-11.+10.*u,7.-4.*u,wing.Z+26.))
                follow eye (point (wing + Vec3(-1.,0.,-3.))) 0.81
            else
                let u = R.ease ((t-15.5)/(R.landingDuration-15.5))
                let eye = point (Vec3(-4.9,2.25,4.-5.7*u))
                follow eye (point (wing+Vec3(0.,0.12,0.45))) 0.67
        | R.Outbound when s.Inspected && R.inspecting s ship && Input.isDown scene.Input GameAction.GhostPulse ->
            follow (R.abandoned + Vec3(-10.,6.,4.)) R.abandoned 0.9
        | R.AlignModule | R.AlignClinic ->
            let pod = R.modulePort ship.ObbHalf.X (R.port s)
            let f = R.ease (t/s.AlignTime)
            let focus = Vec3.lerp ship.Position pod (0.25 + 0.52*f)
            let extra = (if ship.ObbHalf.X > 3. then 15. else 0.) + 0.42*Vec3.distance pod ship.Position
            follow (focus+Vec3(6.+extra,4.-6.*f,15.+extra)) focus 0.82
        | R.Transfer when t >= 15.8 && t < R.freedAt s ->
            // Zelle neun: vergittertes Fenster vorn, das Modul dahinter. Im Hochformat zählt nur das Fenster.
            let u = R.ease ((t-15.8)/22.)
            let aside = if Renderer.aspect scene.Renderer < 1. then 1.2 else 5.5
            follow (RescueModels.cellNine+R.transport+Vec3(15.+3.*u,3.4-1.2*u,-17.+4.*u))
                   (RescueModels.cellNine+R.transport+Vec3(1.,-0.4,aside)) 0.80
        | R.Transfer ->
            let p = R.modulePort ship.ObbHalf.X R.transport
            let u = if t < 15.8 then R.ease (t/15.8) else R.ease ((t-R.freedAt s)/8.5)
            if t < 15.8 then follow (p+Vec3(7.+9.*u,-1.+5.*u,16.-9.*u)*size) p 0.84
            else follow (p+Vec3(17.-6.*u,6.-3.*u,-12.+3.*u)*size) p 0.80
        | R.Evacuate when t < 16. ->
            let u = R.ease (t/16.)
            let pod = R.modulePort ship.ObbHalf.X R.clinic
            follow (pod + Vec3(10.+11.*u,-2.+9.*u,17.-22.*u)*size) pod 0.89
        | R.Evacuate when t >= 44. && t < 62. ->
            // Zweiter Anflug quer über den Bug, auch ohne gehaltene Peiltaste.
            let eye = R.clinic + Vec3(2.,21.,-43.)
            follow eye (R.bugAt t) 0.32
        | R.Evacuate when t >= 70. && t < R.readerAt ->
            let eye, focus, fov = Walk.shotAt ship.ObbHalf.X t
            // In schmalen Fenstern bleibt die Breite des Bildes erhalten.
            let narrow = max 1. (1.5 / max 0.4 (Renderer.aspect scene.Renderer))
            follow eye focus (2.*atan (tan (0.5*fov)*narrow))
        | R.Evacuate when t >= R.readerAt && t < 98. ->
            follow (R.fighterSeat + Vec3(-7.5,5.6,3.)) R.fighterSeat 0.87
        | R.Evacuate when t >= R.breakAt ->
            let u = R.ease ((t-R.breakAt)/(R.evacuation-R.breakAt))
            let eye = R.clinic + Vec3(66.+19.*u,18.+8.*u,-21.-17.*u)
            follow eye (Vec3.lerp (R.wingAt t) (R.bugAt t) 0.5) 0.94
        | R.Evacuate when t >= 108. ->
            let wing = R.wingAt t
            let focus = Vec3.lerp wing (R.bugAt t) 0.23
            follow (wing+Vec3(14.,6.,23.)) focus 0.74
        | R.Evacuate when t >= 98. ->
            let u = R.ease ((t-98.)/10.)
            follow (R.clinic+Vec3(53.,9.+9.*u,-15.)) (R.wingAt t) 0.83
        | _ -> ()

let prepare (scene: Scene) alpha (s: R.State) =
    let transports,clinics,debris = scene.RescueTransport.Value,scene.RescueClinic.Value,scene.RescueDebris.Value
    let cabin,collar,suit = scene.RescueCabin.Value,scene.RescueCollar.Value,scene.RescueSuit.Value
    let airlock,leaves = scene.RescueAirlock.Value,scene.RescueHatch.Value
    let vacant,hood = scene.OcelotOpen.Value,scene.OcelotHood.Value
    // Auch die Teile der Nahaufnahme entstehen beim Start der Mission, nicht erst beim Schnitt in die Kanzel.
    scene.RescueReader.Value |> ignore
    for batch in [| transports; clinics; debris; cabin; collar; airlock; leaves; vacant; hood |] do InstanceBatch.clear batch
    let fighters, bugs = scene.Ocelot.Value, scene.HullBatches.[ShipCatalog.Khar].Value
    SilexFigure.clear suit
    InstanceBatch.clear bugs
    if scene.Squadron.Wing.IsNone then InstanceBatch.clear fighters
    let light (p: Vec3) range r g b power =
        Lights.addPoint scene.Renderer.Lights p.X p.Y p.Z range r g b power
    let glow p size r g b =
        InstanceBatch.push scene.EngineHaloBatch p scene.Camera.Rotation (Vec3.one*size) r g b 1.
    let bug p rot flash =
        InstanceBatch.push bugs p rot Vec3.one (1.+flash) (1.+flash) (1.+flash) (flash*0.45)
        for nozzle,r in KharMesh.hull.Engines do
            pushEngineHalo scene p rot nozzle (r*3.) 1. 0.65 0.12
        light (p + Quat.rotateVec3 rot (Vec3(0.,3.,-4.))) 15. 1. 0.55 0.14 1.1
    let t = s.Time
    let player = scene.World.Player
    let half = player.ObbHalf.X
    let showModule p q gap =
        if gap <= 0. then InstanceBatch.push cabin p q Vec3.one 1. 1. 1. 0.
        else
            // Beide Schotthälften laufen hinter den Schleusenring, die Kammer ist beleuchtet.
            InstanceBatch.push airlock p q Vec3.one 1. 1. 1. 0.
            for side,half in [| 1.,Quat.identity; -1.,Quat.fromAxisAngle Vec3.unitX System.Math.PI |] do
                InstanceBatch.push leaves (p + Quat.rotateVec3 q (Vec3(0.,0.,side*0.84*gap))) (q*half) Vec3.one 1. 1. 1. 0.
            light (p + Quat.rotateVec3 q (Vec3(1.25,0.52,0.))) 3.4 1. 0.86 0.64 (1.5*gap)
        light (p + Quat.rotateVec3 q (Vec3(2.4,0.,1.))) 6. 0.66 0.83 1. 0.85
    let showTunnel origin q extension =
        if extension > 0.001 then
            let reach = extension * ((R.modulePort half Vec3.zero).X - 2. - 13.8)
            let start = origin + Quat.rotateVec3 q (Vec3(13.8,0.,0.))
            InstanceBatch.push collar start q (Vec3(reach,1.,1.)) 1. 1. 1. 0.
            light (start + Quat.rotateVec3 q (Vec3(reach,1.8,0.))) 5. 0.5 0.84 1. 1.7
    /// Kontaktkranz einer Schleuse: grünes Lauflicht bei Druckschluss, sonst blinkt die Warnlampe.
    let showRing port q connected =
        let at v = port + Quat.rotateVec3 q v
        let lamp = at (Vec3(18.3,4.6,0.))
        if connected then
            for i = 0 to 4 do
                let a = t*2.4 - 0.16*float i
                glow (at (Vec3(18.15,4.68*cos a,4.68*sin a))) (1.7-0.21*float i) 0.16 1.7 0.83
            light lamp 15. 0.15 1. 0.72 1.2
        else
            let pulse = 0.48+0.52*cos (6.*scene.Time)
            glow lamp (2.+2.*pulse) 1. 0.36 0.06
            light lamp 22. 1. 0.45 0.12 (1.+pulse)
    let showMartha port q connected underway =
        let at v = port + Quat.rotateVec3 q v
        InstanceBatch.push clinics port q Vec3.one 1. 1. 1. 0.
        showRing port q connected
        // Blau- und Rotlicht im Wechsel, damit man sie von Weitem als Sanitätsschiff erkennt.
        for side in [| -1.; 1. |] do
            let flash = max 0. (cos (scene.Time*5. + (if side < 0. then 0. else System.Math.PI)))
            let lens = at (CivicMeshes.barLens CivicMeshes.marthaBar side + Vec3(0.,0.6,0.))
            if side < 0. then glow lens (1.5+7.*flash) 1.5 0.12 0.06 else glow lens (1.5+7.*flash) 0.12 0.45 1.7
            if side < 0. then light lens 26. 1. 0.14 0.08 (2.*flash) else light lens 26. 0.14 0.5 1. (2.*flash)
        light (at (Vec3(29.,7.,31.))) 56. 1. 0.95 0.86 1.8
        light (at (Vec3(30.,11.,-33.))) 52. 0.86 0.93 1. 1.5
        for nozzle,r in CivicMeshes.marthaDrives do
            pushEngineHalo scene port q nozzle (r*(if underway then 2.6 else 1.5)) 1. 0.56 0.2
    let boarded = s.Phase = R.Transfer && R.tunnel s >= 1.
    if s.Phase = R.Home then
        // Die Martha fliegt mit und geht draußen auf Reede, das leere Modul noch an der Schleuse.
        HangarLighting.push scene t
        let port,q = RescueFlight.approachPoint (R.clinicAt t),DuelArena.hangarRotation
        showMartha port q true true
        showTunnel port q 1.
        showModule (port + Quat.rotateVec3 q (R.modulePort half Vec3.zero)) q 0.
    else
        InstanceBatch.push transports R.transport Quat.identity Vec3.one 1. 1. 1. 0.
        InstanceBatch.push debris R.transport Quat.identity Vec3.one 1. 1. 1. 0.
        showRing R.transport Quat.identity boarded
        light (R.transport+Vec3(23.,6.,34.)) 56. 0.62 0.80 1. 2.
        light (R.transport+Vec3(23.,5.,-30.)) 46. 0.62 0.80 1. 1.4
        // An den aufgerissenen Triebwerken schlagen noch Funken.
        for i in 0 .. RescueModels.sparks.Length-1 do
            let beat = sin (scene.Time*(7.1+1.9*float i)) * sin (scene.Time*(2.3+0.7*float i)+float i)
            if beat > 0.42 then
                let p = R.transport + RescueModels.sparks.[i]
                glow p (1.4+3.*beat) 0.7 0.95 1.7
                light p 17. 0.6 0.8 1. (2.2*beat)
        // Zelle neun: Das Licht ist an, sonst sind die Zellen dunkel.
        let cell = R.transport + RescueModels.cellNine
        if s.Phase = R.Transfer then
            let opened = s.Time >= R.freedAt s - 0.4
            if s.Cell = R.Cut && not opened then
                let flare = 0.6+0.4*sin (scene.Time*61.)*sin (scene.Time*23.)
                glow (cell+Vec3(0.7,0.,0.)) (1.8+2.4*flare) 1.9 1.35 0.7
                light (cell+Vec3(1.5,0.,0.)) 12. 1. 0.78 0.45 (3.*flare)
            else
                let r,g,b = if opened then 0.2,1.5,0.7 else 1.5,0.72,0.18
                glow (cell+Vec3(0.7,1.9,0.)) 1.5 r g b
                light (cell+Vec3(1.8,0.6,0.)) 8. r g b 1.1
        showMartha R.clinic Quat.identity (s.Phase = R.Evacuate || s.Phase = R.Release) false
        let waiting = not (R.hasModule s) && (R.port s = R.transport || (s.Phase = R.Lost && s.Retry = R.Outbound))
        if waiting then showModule (R.modulePort half R.transport) Quat.identity 0.
        elif not (R.hasModule s) then showModule (R.modulePort half R.clinic) Quat.identity 0.
        elif player.Alive then
            let bank = if scene.Camera.Mode = Chase then player.YawRate / max 0.01 player.MaxYawRate * 0.2 else 0.
            let q = Quat.slerp player.PrevRotation player.Rotation alpha * Quat.fromAxisAngle Vec3.unitZ bank
            let p = Vec3.lerp player.PrevPosition player.Position alpha
            showModule (p + Quat.rotateVec3 q (R.cabinOffset half)) q (if s.Phase = R.Evacuate then Walk.hatch t else 0.)
        showTunnel (if waiting || s.Phase = R.Transfer then R.transport else R.clinic) Quat.identity (R.tunnel s)
        InstanceBatch.push fighters R.abandoned R.abandonedRot Vec3.one 0.9 0.96 1. 0.
        light (R.abandoned+Vec3(-4.,2.,3.)) 13. 0.72 0.84 1. 2.
        if scene.World.Wingman.IsNone then
            let clock = R.skirmish s
            let p,q = R.wingAt clock, R.wingRotation clock
            let gap = Walk.canopy clock
            if gap <= 0. then InstanceBatch.push fighters p q Vec3.one 0.9 1. 1.1 0.
            else
                InstanceBatch.push vacant p q Vec3.one 0.9 1. 1.1 0.
                let travel = AetherWingMeshes.ocelotHoodTravel
                let slide = Vec3(0.,travel.Y*min 1. (gap*6.),travel.Z*gap)
                InstanceBatch.push hood (p + Quat.rotateVec3 q slide) q Vec3.one 0.9 1. 1.1 0.
                light (p + Quat.rotateVec3 q (Vec3(0.,0.42,-1.95))) 2.4 0.46 0.62 1. (1.5*gap)
            light (p+Vec3(4.,4.,0.)) 15. 0.6 0.85 1. 2.
            if Walk.visible clock then
                let pose,turn,pos = Walk.poseAt clock, Walk.turnAt clock, Walk.rootAt half clock
                SilexFigure.show suit pose pos turn
                for spot,range,(tint: Vec3),power in Walk.lampsAt half clock do
                    light spot range tint.X tint.Y tint.Z power
                // Kaltgas: ein dünner, schnell verwehender Strahl je Düse.
                let chest,facing = SilexFigure.trunk pose pos turn
                for side,force in Walk.thrust clock do
                    for mouth,along in Walk.nozzles side do
                        for i = 0 to 7 do
                            let reach = 0.02 + 0.055*float i + 0.010*float (i*i)
                            let fade = force * 0.20 * (1.-float i/8.)
                            glow (chest + Quat.rotateVec3 facing (mouth + along*reach)) (0.05+0.050*float i) (0.72*fade) (0.86*fade) fade
            if clock >= 98. then
                for nozzle,r in AetherWingMeshes.ocelotDrives do
                    pushEngineHalo scene p q nozzle (r*3.) 0.6 0.35 1.3
                    pushFlame scene p q nozzle 2.5 r 0.52 0.35 1.5
            if clock >= 17. then
                let pos = R.bugAt clock
                bug pos (R.bugRotation clock) 0.
                // Die Salve im ersten Anflug, danach kurze Feuerstöße, bis Vier abkoppelt.
                let salvo = clock > 110. && clock < R.breakAt
                if salvo || (s.Phase = R.Release && t > 1.6 && t % 2.9 < 0.8) then
                    let u = (clock*4.) % 1.
                    for side in [-1.;1.] do
                        let muzzle = p + Quat.rotateVec3 q (Vec3(side*4.32,0.,0.26))
                        let beam = Quat.lookRotation (pos-muzzle) Vec3.up
                        InstanceBatch.push scene.VfxStreakBatch (Vec3.lerp muzzle pos u) beam (Vec3(0.13,0.13,2.5)) 0.2 1.8 1.7 1.
                        if u < 0.35 then glow muzzle 1.3 0.25 1.3 1.4
                    if u > 0.75 then
                        glow pos 6. 0.4 1.2 1.5
                        if not s.Reacquired || clock < 111. then
                            InstanceBatch.push scene.ShieldBatch pos (R.bugRotation clock) (ShipHardpoints.kharObbHalf*1.35) 0.3 1.1 1.75 1.
        // Auf dem Weg zur Martha: kurz da, dann wieder weg.
        R.shadowed s |> Option.iter (fun p -> bug p (Quat.lookRotation (Vec3(-58.,9.,20.)) Vec3.up) 0.)
        let e = scene.World.Enemies.[0]
        if e.Alive then
            let p = Vec3.lerp e.PrevPosition e.Position alpha
            let q = Quat.slerp e.PrevRotation e.Rotation alpha
            bug p q e.HitFlash
            if e.ShieldFlash > 0.01 then
                InstanceBatch.push scene.ShieldBatch p q (e.ObbHalf*1.25) e.ShieldFlash (0.7*e.ShieldFlash) 0.1 1.
            // Nach dem zweiten Anflug sieht man ihm an, dass er einsteckt.
            if e.Hull < 0.45*e.MaxHull then
                let flicker = 0.5+0.5*sin (scene.Time*17.)*sin (scene.Time*6.3)
                glow (p + Quat.rotateVec3 q (Vec3(1.7,0.6,1.9))) (1.6+2.2*flicker) 1.6 0.42 0.07
                light p 13. 1. 0.35 0.08 (1.6*flicker)

let draw (scene: Scene) render =
    if scene.Rescue |> Option.exists (fun s -> s.Phase = R.Home) then
        for batch in scene.TrainingHangar.Value do render batch
        render scene.OcelotStand.Value
    render scene.RescueCabin.Value
    render scene.RescueAirlock.Value
    render scene.RescueHatch.Value
    render scene.RescueCollar.Value
    render scene.RescueTransport.Value
    render scene.RescueClinic.Value
    render scene.RescueDebris.Value
    render scene.OcelotOpen.Value
    render scene.OcelotHood.Value
    for batch in scene.RescueSuit.Value.Solid do render batch
    render scene.HullBatches.[ShipCatalog.Khar].Value
    if scene.Squadron.Wing.IsNone then render scene.Ocelot.Value

/// Das klare Visier blendet über alles Deckende, darum kommt es zuletzt.
let drawVisor (scene: Scene) render = render scene.RescueSuit.Value.Visor

let private marker (hud: Hud) vp (p: Vec3) color title radius place =
    let ctx = hud.Ctx
    Hud.project hud vp p.X p.Y p.Z
    let visible = Hud.onScreen hud && hud.ScreenY > 50. && hud.ScreenY < hud.Height - 84.
    if not visible then HudMarkers.edge hud (hud.Width/hud.Height)
    let x,y = if visible then hud.ScreenX,hud.ScreenY else hud.EdgeX,hud.EdgeY
    ctx.save ()
    stroke ctx color
    fill ctx color
    ctx.lineWidth <- 1.8
    if visible then
        HudMarkers.bracket ctx x y radius (min 12. (radius*0.5))
        ctx.stroke ()
    else
        ctx.save ()
        ctx.translate (x,y)
        ctx.rotate (atan2 hud.EdgeDY hud.EdgeDX)
        ctx.beginPath ()
        ctx.moveTo (10.,0.)
        ctx.lineTo (-6.,-7.)
        ctx.lineTo (-3.,0.)
        ctx.lineTo (-6.,7.)
        ctx.closePath ()
        ctx.fill ()
        ctx.restore ()
    ctx.font <- FontLabel
    ctx.textAlign <- "center"
    ctx.textBaseline <- "middle"
    let width = ctx.measureText(title).width + 16.
    let beside = visible && place = Beside
    let tx = min (hud.Width-width/2.-4.) (max (width/2.+4.) (if beside then x+radius+12.+width/2. else x))
    let gap = if visible then radius+18. else 32.
    let ty = if beside then y elif y < hud.Height*0.44 || (visible && place = Below) then y+gap else y-gap
    fill ctx "rgba(4,11,19,.84)"
    ctx.fillRect (tx-width/2.,ty-10.,width,20.)
    fill ctx color
    ctx.fillText (title,tx,ty)
    ctx.restore ()

/// Unter einem Kilometer in Metern, darüber auf hundert Meter genau.
let private far (distance: float) =
    if distance < 1000. then sprintf "%d m" (int distance)
    else (sprintf "%.1f km" (distance/1000.)).Replace('.',',')

let private objective (s: R.State) (world: World) =
    let player = world.Player
    let t = s.Time
    match s.Phase with
    | R.Outbound | R.Haul ->
        let first = s.Phase = R.Outbound
        let port = R.port s
        let distance = R.distanceToPort player port
        let near = distance <= R.range && R.onDockSide player port
        let help =
            if near then (if first then "[B]  Auf dem Rettungsmodul aufsetzen" else "[B]  Modul an der Martha andocken")
            elif distance <= R.range then
                if first then "Flieg auf die rechte Seite, zum Modul an der Schleuse."
                else "Flieg auf die rechte Seite, da ist die Schleuse."
            elif R.inspecting s player then
                if s.Inspected then "Die Kanzel ist verriegelt. Da sitzt keiner drin."
                else "[V]  halten und in die Kanzel des Jägers schauen"
            elif t < 12. || player.Controls.Throttle < 0.02 then "Flieg zur blauen Marke.   [R] Schub   ·   [Shift] Boost"
            elif first then "Flieg zur blauen Marke und hol die 24 Leute ab."
            else "Bring die 24 Leute zum Sanitätsschiff Martha."
        (if first then "GEFANGENENTRANSPORT 07" else "RETTUNGSMODUL ZUR MARTHA"), help,
        (if near then "IN REICHWEITE" else "NOCH " + (far distance).ToUpperInvariant())
    | R.AlignModule | R.AlignClinic ->
        let first = s.Phase = R.AlignModule
        let dt = t-s.AlignTime
        let help =
            if dt < 0. then (if first then "Du setzt auf dem Rettungsmodul auf." else "Du legst seitlich an der Schleuse an.")
            elif dt < 1.4 then (if first then "Die Klammern greifen." else "Der Tunnel fährt aus.")
            else (if first then "Das Modul kriegt Strom von dir." else "Der Druck gleicht sich an.")
        (if first then "GEFANGENENTRANSPORT 07" else "SANITÄTSSCHIFF MARTHA"), help, sprintf "AUTOPILOT   ·   %d s" (int (ceil (R.couplingTime s-t)))
    | R.Transfer ->
        let help =
            if R.choosing s then "Wer redet mit der Frau in Zelle neun?"
            elif s.Radio = R.Undecided then "Zwei Leute fehlen noch."
            elif R.onLine s && s.Cell <> R.Open then
                if s.Radio = R.Claire then "[B]  Claire mit Zelle neun verbinden"
                elif s.Cell = R.Knocked then "[B]  Noch mal klopfen   ·   1 von 2"
                else "[B]  Zweimal auf die Sprechtaste drücken   ·   0 von 2"
            elif t >= R.freedAt s + 4. then "Alle drin. Der Tunnel fährt ein."
            elif t >= R.freedAt s then "Die letzten zwei steigen ein."
            elif s.Cell = R.Cut then "Der Wachmann schneidet. Das kostet dich 40 % Schild."
            elif s.Cell = R.Open then "Sie hört zu."
            elif s.Radio = R.Claire then "Claire kriegt dein Funkgerät."
            else "Claire sagt dir, was du machen sollst."
        "GEFANGENENTRANSPORT 07", help, sprintf "%d VON 24 IM MODUL" (R.aboard s)
    | R.Evacuate ->
        let left = int (ceil (R.evacuation-t))
        let help =
            if t < 2.2 then "Das Schott geht auf."
            elif t < 17. then "Bleib dran, bis alle drüben sind.   [Mausrad] umsehen"
            elif R.canTrack s then
                if s.Reacquired then "Peilung steht. Claire weiß jetzt, wo er ist."
                else "[Leertaste]  1,5 s auf dem Kontakt bleiben"
            elif t < 44. then "Er ist hinter der Martha. Warte, bis er wieder auftaucht."
            elif t < 67. then "Claire macht ihren Anzug dicht."
            elif t < 71. then "Die Außenluke am Modul geht auf."
            elif t < R.readerAt then "Claire fliegt zum leeren Jäger rüber."
            elif t < R.identifiedAt then "Der Jäger prüft, wer da drinsitzt."
            elif t < 98. then "Der Jäger lässt sie ran."
            elif t < 116. then "Silex hält ihn von der Schleuse weg."
            else "Alle drüben."
        "UMSTEIGEN AUF DIE MARTHA", help, sprintf "%02d:%02d" (left/60) (left%60)
    | R.Release ->
        "ALLE DRÜBEN", "[B]  Vom Modul abkoppeln", (if s.Cell = R.Cut then "SCHILD 60 %" else "START FREI")
    | R.Defend ->
        let e = world.Enemies.[0]
        let help =
            if t < 6. then "[Leertaste] Feuern   ·   [J] Rakete   ·   [Shift] Boost"
            elif s.Hunt.Hide > 0. then "Er lädt hinter der Martha seinen Schild auf."
            else
                match s.Hunt.Prey with
                | R.Hatch -> "Er will an die Schleuse. Schieß ihn da weg!"
                | R.Pilot -> "Er hat’s auf dich abgesehen. Dreh dich auf ihn!"
                | R.Mate -> "Er hängt hinter Silex. Schieß ihn ihr vom Heck!"
        "MARTHA BESCHÜTZEN", help, sprintf "KÄFER · SCHILD %d %% · HÜLLE %d %%" (int (ceil (100.*e.Shield/e.MaxShield))) (int (ceil (100.*e.Hull/e.MaxHull)))
    | R.Withdraw -> "HEIMFLUG", "Flieg los Richtung Kestrel. Die Martha kommt hinterher.", "KURS KESTREL"
    | R.Home ->
        let prompt =
            if R.arrivalDone s then "[B]  Anlegen und Flug speichern"
            elif t < R.landingDuration then "[B]  Anflug überspringen, anlegen und speichern"
            else "[B]  Funk überspringen, anlegen und speichern"
        "KESTREL  ·  HANGAR 04", prompt, (if t < 7.5 then "MARTHA  ·  23 LEUTE" else "SILEX  ·  STELLPLATZ 02")
    | R.Lost ->
        let retry =
            match s.Retry with
            | R.Defend -> "[B]  Noch mal ab dem Abkoppeln"
            | R.Haul -> "[B]  Noch mal ab dem Transporter"
            | _ -> "[B]  Noch mal losfliegen"
        "NICHT GESCHAFFT", retry, (if player.Alive then "SILEX ABGESCHOSSEN" else "SCHIFF VERLOREN")

let private panel (scene: Scene) (s: R.State) =
    let hud,world = scene.Hud,scene.World
    let ctx,w,h = hud.Ctx,hud.Width,hud.Height
    let title,action,status = objective s world
    let size = if w >= 900. then min 515. (w*0.5-86.) else min 515. (w-32.)
    let top = if w >= 900. then 18. else 39.
    let band y height color =
        fill ctx "rgba(4,13,23,.88)"
        ctx.fillRect (16.,y,size,height)
        fill ctx color
        ctx.fillRect (16.,y,3.,height)
    let text x y room font color (message: string) =
        ctx.font <- font
        fill ctx color
        ctx.fillText (message,x,y,room)
    ctx.save ()
    ctx.textBaseline <- "middle"
    ctx.textAlign <- "left"
    let urgent = R.onLine s && s.Cell <> R.Open
    let tint =
        if s.Phase = R.Lost || (urgent && R.cutAt - s.Time <= 5.) then Red
        elif s.Phase = R.Defend || urgent then Amber
        elif s.Phase = R.Release || s.Phase = R.Home || s.Phase = R.Withdraw then Green
        else Cyan
    ctx.save ()
    ctx.translate(0.,top-18.)
    band 18. 81. tint
    text 32. 35. (size*0.5) FontLabel tint title
    ctx.textAlign <- "right"
    text size 35. (size*0.47) FontLabel Amber status
    ctx.textAlign <- "left"
    text 32. 59. (size-32.) "600 15px system-ui" "#f3f6fb" action
    // Grün ist gerettet, blau sitzt im Modul, der Rest fehlt noch.
    let before = s.Phase = R.Outbound || s.Phase = R.AlignModule || (s.Phase = R.Lost && s.Retry = R.Outbound)
    let safe,aboard = R.safe s,(if before then 0 else R.aboard s)
    text 32. 82. 138. FontSmall TextColor
        (if safe > 0 || aboard = 0 then sprintf "%02d / 24 GERETTET" safe else sprintf "%02d / 24 IM MODUL" aboard)
    let block = (size-182.)/24.
    for seat in 0..23 do
        fill ctx (if seat < safe then Green elif seat < safe+aboard then Cyan else CyanDim)
        ctx.fillRect (178.+block*float seat,79.,max 1. (block-2.),6.)
    if urgent then
        band 102. 33. tint
        let seconds = int (ceil (R.cutAt-s.Time))
        text 32. 118. (size-32.) FontLabel tint (sprintf "NOCH %02d s, DANN SCHNEIDET ER   ·   KOSTET 40 %% SCHILD" seconds)
    elif s.Phase = R.Defend then
        match scene.Squadron.Wing with
        | Some wing ->
            let mate = wing.Ship
            let order =
                match wing.Order with
                | Wingman.Order.Attack -> "ANGRIFF"
                | Wingman.Order.Intercept -> "ABFANGEN"
                | Wingman.Order.FormUp -> "FORMATION"
                | _ -> "DECKUNG"
            band 102. 34. Green
            text 32. 119. (size-32.) FontLabel Green (sprintf "SILEX  ·  %s    SCHILD %02d    HÜLLE %03d    [7] DECKEN  [8] ANGRIFF" order (int mate.Shield) (int mate.Hull))
        | _ -> ()
    elif s.Phase = R.Evacuate && s.Time >= R.hatchOpens then
        let where = if R.eva s.Time then "CLAIRE IST DRAUSSEN" else "CLAIRE SITZT IM JÄGER"
        band 102. 33. tint
        text 32. 118. (size-32.) FontLabel tint (sprintf "NOCH %d IM MODUL    ·    %s" (R.aboard s) where)
    if R.canTrack s && s.Spotted > 0. && not s.Reacquired then
        fill ctx Amber
        ctx.fillRect (16.,99.,size * s.Spotted/R.lockTime,3.)
    ctx.restore ()
    match Radio.line s with
    | Some (speaker,line) ->
        let flying = not (R.anchored s)
        let besideGauges = flying && w >= 715.
        let width = min 675. (if besideGauges then w-348. else w-32.)
        let top = if flying && not besideGauges then top+(if s.Phase = R.Defend then 126. else 93.) else h-97.
        let x = max (if besideGauges then 332. else 16.) ((w-width)/2.)
        let color = if speaker = "CLAIRE" || speaker = "SILEX" then Green elif speaker = "VIER" then Cyan else Amber
        fill ctx "rgba(4,12,22,.92)"
        ctx.fillRect (x,top,width,78.)
        fill ctx color
        ctx.fillRect (x,top,3.,78.)
        text (x+17.) (top+18.) (width-34.) FontLabel color ("◖  "+speaker)
        let font = "500 16px system-ui"
        ctx.font <- font
        let mutable cut = line.Length
        if ctx.measureText(line).width > width-34. then
            let split = line.LastIndexOf(' ',line.Length/2)
            if split > 0 then cut <- split
        text (x+17.) (top+40.) (width-34.) font "#fff" (line.Substring(0,cut))
        if cut < line.Length then text (x+17.) (top+61.) (width-34.) font "#fff" (line.Substring(cut+1))
    | _ -> ()
    if R.choosing s then
        let width = min 600. (w-32.)
        let x = (w-width)/2.
        let option i key label =
            let y = h-184.+float i*41.
            fill ctx "rgba(6,20,30,.97)"
            ctx.fillRect (x,y,width,37.)
            fill ctx CyanDim
            ctx.fillRect (x+7.,y+5.,31.,27.)
            text (x+19.) (y+19.) 20. FontLabel Cyan key
            text (x+51.) (y+19.) (width-62.) "600 15px system-ui" "#f5f8ff" label
        option 0 "1" "„Gebt ihr den Funk.“"
        option 1 "2" "„Ich red mit ihr. Was soll ich sagen?“"
    ctx.restore ()

let hud (scene: Scene) (s: R.State) position rotation alpha =
    let h,world,cam = scene.Hud,scene.World,scene.Camera
    let ship,vp = world.Player,scene.Renderer.ViewProj
    let label title p = sprintf "%s  ·  %s" title (far (Vec3.distance position p))
    let mark p color title radius = marker h vp p color (label title p) radius Auto
    let target p color title = mark p color title 14.
    Hud.drawFlightFrame h cam.Mode ship.Alive (ship.Hull / ship.MaxHull) ship.Boost h.DamageFlash
    if not (R.anchored s) then
        let struct (x,y,visible,_) = Hud.prepareFlight h vp world alpha position rotation false
        Hud.drawReticle h scene.Input cam.Mode cam.OpticsActive x y visible false h.HitMarker h.HitShield h.KillMarker
        Hud.drawPlayerGauges h scene.Input 0. ship
        if s.Phase = R.Defend then
            let bug = world.Enemies.[0]
            target bug.Position Red "KÄFER"
            let dx,dv = bug.Position-position,bug.Velocity-ship.Velocity
            let flight = Ballistics.interceptTime dx.X dx.Y dx.Z dv.X dv.Y dv.Z (Combat.LaserSpeed*ship.BoltSpeedScale)
            let lead = bug.Position + dv * max 0. flight
            Hud.project h vp lead.X lead.Y lead.Z
            if Hud.onScreen h then Hud.drawLead h x y false 0. 0.
            DuelUi.drawLock scene.Squadron.Weapons h
        match world.Wingman with
        | Some wing when wing.Alive -> target wing.Position Green "SILEX"
        | _ -> ()
    match s.Phase with
    | R.Outbound ->
        let looking = R.inspecting s ship && Input.isDown scene.Input GameAction.GhostPulse
        if not looking then
            if not s.Inspected && Vec3.distance position R.abandoned < 1400. then
                marker h vp R.abandoned Amber (label "JÄGER 01" R.abandoned) 14. Beside
            // Ab dem Angebot der Martha weiß Vier, wohin die Leute sollen.
            // Beide liegen fast hintereinander, darum steht ihr Name unter der Marke.
            if Vec3.distance position R.transport < 3900. then
                marker h vp R.clinic GreenSoft (label "MARTHA" R.clinic) 8. Below
            target (R.berth ship.ObbHalf.X R.transport) Cyan "TRANSPORT 07"
    | R.Haul ->
        R.shadowed s |> Option.iter (fun p -> target p Amber "UNBEKANNT")
        target (R.berth ship.ObbHalf.X R.clinic) Cyan "MARTHA"
    | R.Evacuate when R.canTrack s ->
        let label =
            if s.Reacquired then "PEILUNG GESENDET"
            elif s.Spotted > 0. then sprintf "PEILUNG  %d %%" (int (100.*s.Spotted/R.lockTime))
            else "UNBEKANNT"
        let p = R.bugAt s.Time
        let span = max 1. (Vec3.distance cam.Position p * tan (cam.Fov * 0.5))
        let radius = max 14. (min (h.Height * 0.14) (2.9*h.Height/span))
        mark p (if s.Reacquired then Green else Amber) label radius
    | R.Withdraw ->
        target (FlightState.currentSector scene).Outpost.Position Cyan "KESTREL"
        // Am Bildrand läge ihr Name auf dem von Silex.
        Hud.project h vp R.clinic.X R.clinic.Y R.clinic.Z
        if Hud.onScreen h then mark R.clinic GreenSoft "MARTHA" 8.
    | _ -> ()
    panel scene s

// Keep centimetre-scale geometry in its own camera and depth buffer. The
// player's camera continues following the docked ship during this shot.
let private readerCamera = lazy (Camera.create ())

let renderConsole (scene: Scene) (s: R.State) =
    let r,cam,model = scene.Renderer,readerCamera.Value,scene.RescueReader.Value
    let aspect = Renderer.aspect r
    let t = s.Time-R.readerAt
    let eye,q,fov = RescueConsole.camera Vec3.zero t aspect
    cam.Position <- eye
    cam.Rotation <- q
    cam.Fov <- fov
    cam.Near <- 0.018
    cam.Far <- 4.
    Camera.updateMatrices cam aspect
    RescueConsole.prepare model r.Lights Vec3.zero t
    Renderer.beginFrame r cam.View cam.Projection eye
    Renderer.beginShadows r Vec3.zero 0.7
    RescueConsole.draw model (Renderer.drawShadow r)
    Renderer.endShadows r
    RescueConsole.draw model (Renderer.draw r)
    Renderer.setEffects r 0. 0.
    Renderer.endFrame r
    let env = (FlightState.currentSector scene).Atmosphere
    Lights.setSun r.Lights env.SunDir.X env.SunDir.Y env.SunDir.Z env.SunColor.X env.SunColor.Y env.SunColor.Z
    Lights.setAmbient r.Lights env.Ambient.X env.Ambient.Y env.Ambient.Z
    SkyLight.apply r.Lights scene.Sector
    Hud.clear scene.Hud
    panel scene s
    if scene.State = Paused then Hud.drawPaused scene.Hud (Input.mouseSensitivityPercent scene.Input)
    if scene.ShowHelp then Hud.drawHelp scene.Hud
