module internal SpaceEngine.RescueView

open SpaceEngine
open SpaceEngine.SceneState
open SpaceEngine.HudDrawing
open SpaceEngine.FlightEffects

module R = SilexRescue

let consoleShot (scene: Scene) (s: R.State) =
    s.Phase = R.Evacuate && s.Time >= R.readerAt && s.Time < 95. &&
    scene.Camera.Mode = Chase && not scene.Input.MouseLook && not scene.LookBack && not scene.Camera.OpticsActive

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
    if RescueFlight.tracking scene s then
        let eye = ship.Position + Vec3(1.,ship.ObbHalf.Y+2.+12.*R.ease ((t-23.)/4.),-3.)
        let contact = R.bugAt t
        let zoom = min 0.55 (max 0.11 (55. / max 1. (Vec3.distance contact eye)))
        follow eye contact zoom
    elif cam.Mode = Chase && not scene.Input.MouseLook && not scene.LookBack && not cam.OpticsActive then
        match s.Phase with
        | R.Home ->
            let point = RescueFlight.approachPoint
            let wing = R.landingAt t
            if t < 7.5 then
                let f = R.ease (t/12.)
                follow (point (Vec3(24.-14.*f,16.-4.*f,205.-108.*f))) (point (Vec3(-5.,2.,65.-46.*f))) 0.88
            elif t < 15.5 then
                let u = R.ease ((t-7.5)/8.)
                let eye = point (Vec3(-11.+10.*u,7.-4.*u,wing.Z+26.))
                follow eye (point (wing + Vec3(-1.,0.,-3.))) 0.81
            else
                let u = R.ease ((t-15.5)/(R.landingDuration-15.5))
                let eye = point (Vec3(-4.9,2.25,4.-5.7*u))
                follow eye (point (wing+Vec3(0.,0.12,0.45))) 0.67
        | R.Seven when s.Inspected && R.inspecting s ship && Input.isDown scene.Input GameAction.GhostPulse ->
            follow (R.abandoned + Vec3(-10.,6.,4.)) R.abandoned 0.9
        | R.Evacuate when t >= 2.2 && t < 16. ->
            let u = R.ease ((t-2.2)/13.8)
            follow (ship.Position + Vec3(18.,6.+6.*u,18.-21.*u)) (ship.Position+Vec3(-3.,0.,0.)) 0.89
        | R.Evacuate when t >= 44. && t < 62. ->
            // Zweiter Anflug quer über den Bug, auch ohne gehaltene Peiltaste.
            let eye = R.eight + Vec3(2.,21.,-43.)
            follow eye (R.bugAt t) 0.32
        | R.Evacuate when t >= 70. && t < 98. ->
            let suit = R.suitAt ship.ObbHalf.X t
            let u = R.ease ((t-73.)/10.)
            let focus = Vec3.lerp suit R.fighterSeat (0.32*u)
            let eye = suit + Vec3(-2.2,3.5,7.) + Vec3(-5.3,2.1,-4.) * u
            follow eye focus (0.58+0.29*u)
        | R.Evacuate when t >= R.breakAt ->
            let u = R.ease ((t-R.breakAt)/(R.evacuation-R.breakAt))
            let eye = R.eight + Vec3(66.+19.*u,18.+8.*u,-21.-17.*u)
            follow eye (Vec3.lerp (R.wingAt t) (R.bugAt t) 0.5) 0.94
        | R.Evacuate when t >= 108. ->
            let wing = R.wingAt t
            let focus = Vec3.lerp wing (R.bugAt t) 0.23
            follow (wing+Vec3(14.,6.,23.)) focus 0.74
        | R.Evacuate when t >= 98. ->
            let u = R.ease ((t-98.)/10.)
            follow (R.eight+Vec3(53.,9.+9.*u,-15.)) (R.wingAt t) 0.83
        | R.Transfer when t > 2.2 ->
            let p = ship.Position
            follow (p+Vec3(19.,9.,23.-t)) (p+Vec3(-3.,0.,-3.)) 0.95
        | _ -> ()

let prepare (scene: Scene) alpha (s: R.State) =
    let transports, suit = scene.RescueTransport.Value, scene.RescueSuit.Value
    let fighters, bugs = scene.Ocelot.Value, scene.HullBatches.[ShipCatalog.Khar].Value
    InstanceBatch.clear transports
    InstanceBatch.clear suit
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
    if s.Phase = R.Home then
        HangarLighting.push scene t
    else
        for port in [|R.seven;R.eight|] do
            InstanceBatch.push transports port Quat.identity Vec3.one 1. 1. 1. 0.
            let connected =
                (port = R.seven && s.Phase = R.Transfer && t > 2.2) ||
                (port = R.eight && ((s.Phase = R.Evacuate && t > 2.2) || s.Phase = R.Release))
            let pulse = 0.48+0.52*cos (6.*scene.Time)
            let p = port + Vec3(18.3,4.6,0.)
            if connected then
                // Das grüne Lauflicht folgt dem Schleusenring nur bei Druckschluss.
                let angle = t*2.4
                for i = 0 to 4 do
                    let a = angle - 0.16 * float i
                    glow (port+Vec3(18.15,4.68*cos a,4.68*sin a)) (1.7-0.21*float i) 0.16 1.7 0.83
                light p 15. 0.15 1. 0.72 1.2
            else
                glow p (2.+2.*pulse) 1. 0.36 0.06
                light p 22. 1. 0.45 0.12 (1.+pulse)
            light (port+Vec3(21.,6.,36.)) 53. 0.5 0.76 1. 2.
        let emptyRot = Quat.fromAxisAngle Vec3.unitZ 0.85 * Quat.fromAxisAngle Vec3.unitY 1.4
        InstanceBatch.push fighters R.abandoned emptyRot Vec3.one 0.9 0.96 1. 0.
        light (R.abandoned+Vec3(-4.,2.,3.)) 13. 0.72 0.84 1. 2.
        if scene.World.Wingman.IsNone then
            let clock = if s.Phase = R.Release then R.evacuation elif s.Phase = R.Evacuate then t else 0.
            let p,q = R.wingAt clock, R.wingRotation clock
            InstanceBatch.push fighters p q Vec3.one 0.9 1. 1.1 0.
            light (p+Vec3(4.,4.,0.)) 15. 0.6 0.85 1. 2.
            if R.eva clock then
                let pos = R.suitAt scene.World.Player.ObbHalf.X clock
                let glide = Quat.fromAxisAngle Vec3.unitY -0.5 * Quat.fromAxisAngle Vec3.unitX -0.95
                let rot = Quat.slerp glide R.fighterRot (R.ease ((clock-80.)/5.))
                InstanceBatch.push suit pos rot Vec3.one 1. 1. 1. 0.15
                light (pos+Vec3(1.5,1.4,0.)) 5. 0.7 0.87 1. 1.8
            if clock >= 98. then
                for nozzle,r in AetherWingMeshes.ocelotDrives do
                    pushEngineHalo scene p q nozzle (r*3.) 0.6 0.35 1.3
                    pushFlame scene p q nozzle 2.5 r 0.52 0.35 1.5
            if clock >= 17. then
                let pos = R.bugAt clock
                let forward = if clock >= 119.9 then R.eight-pos else R.bugAt (clock+0.05)-pos
                bug pos (Quat.lookRotation forward Vec3.up) 0.
                if clock > 110. && clock < R.breakAt then
                    let u = (clock*4.) % 1.
                    for side in [-1.;1.] do
                        let muzzle = p + Quat.rotateVec3 q (Vec3(side*4.32,0.,0.26))
                        let beam = Quat.lookRotation (pos-muzzle) Vec3.up
                        InstanceBatch.push scene.VfxStreakBatch (Vec3.lerp muzzle pos u) beam (Vec3(0.13,0.13,2.5)) 0.2 1.8 1.7 1.
                        if u < 0.35 then glow muzzle 1.3 0.25 1.3 1.4
                    if u > 0.75 then
                        glow pos 6. 0.4 1.2 1.5
                        if not s.Reacquired || clock < 111. then
                            InstanceBatch.push scene.ShieldBatch pos Quat.identity (ShipHardpoints.kharObbHalf*1.35) 0.3 1.1 1.75 1.
        let e = scene.World.Enemies.[0]
        if e.Alive then
            let p = Vec3.lerp e.PrevPosition e.Position alpha
            let q = Quat.slerp e.PrevRotation e.Rotation alpha
            bug p q e.HitFlash
            if e.ShieldFlash > 0.01 then
                InstanceBatch.push scene.ShieldBatch p q (e.ObbHalf*1.25) e.ShieldFlash (0.7*e.ShieldFlash) 0.1 1.

let draw (scene: Scene) render =
    if scene.Rescue |> Option.exists (fun s -> s.Phase = R.Home) then
        for batch in scene.TrainingHangar.Value do render batch
        render scene.OcelotStand.Value
    render scene.RescueTransport.Value
    render scene.RescueSuit.Value
    render scene.HullBatches.[ShipCatalog.Khar].Value
    if scene.Squadron.Wing.IsNone then render scene.Ocelot.Value

let private marker (hud: Hud) vp (p: Vec3) color title radius =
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
    let tx = min (hud.Width-width/2.-4.) (max (width/2.+4.) x)
    let gap = if visible then radius+18. else 32.
    let ty = if y < hud.Height*0.44 then y+gap else y-gap
    fill ctx "rgba(4,11,19,.84)"
    ctx.fillRect (tx-width/2.,ty-10.,width,20.)
    fill ctx color
    ctx.fillText (title,tx,ty)
    ctx.restore ()

let private objective (s: R.State) (world: World) =
    let player = world.Player
    let t = s.Time
    match s.Phase with
    | R.Seven | R.Eight ->
        let port,no = if s.Phase = R.Seven then R.seven,"07" else R.eight,"08"
        let near = R.distanceToPort player port <= R.range
        let help =
            if near then "[B]  Andocken und Überlebende aufnehmen"
            elif R.inspecting s player then
                if s.Inspected then "Ocelot 01   /   Kanzel verriegelt   ·   Pilotensitz leer"
                else "[V]  Halten und die Kanzel des Begleitjägers prüfen"
            elif s.Phase = R.Eight && player.Controls.Throttle < 0.02 then "[R]  Schub geben und Schleuse 08 anfliegen"
            else "[R / F]  Schub   ·   [WASD]  Steuern   ·   [X]  Bremsen"
        "TRANSPORT "+no, help, (if near then "IN REICHWEITE" else "Anflug auf die Schleuse")
    | R.Transfer when R.choosing s -> "TRANSPORT 07", "Wer spricht mit der Gefangenen auf der Acht?", "BORDFUNK"
    | R.Transfer -> "TRANSPORT 07", "Wachpersonal und Gefangene gehen an Bord.", "SCHLEUSE VERBUNDEN"
    | R.Evacuate ->
        let left = int (ceil (R.evacuation-t))
        let help =
            if t < 2.2 then "Schleusen werden verbunden."
            elif t < 17. then "Angedockt   ·   Mausrad halten für freie Sicht   ·   [P] Pause"
            elif R.onLine s && s.Cell <> R.Open then
                if s.Radio = R.Claire then "[B]  Claire mit Zelle 09 verbinden"
                elif s.Cell = R.Knocked then "[B]  Zweites Klopfzeichen senden   ·   1 von 2"
                else "[B]  Zweimal kurz drücken   ·   0 von 2 Klopfzeichen"
            elif s.Cell = R.Cut && t < 58. then "Notöffnung   ·   40 % Schildladung an den Schneider"
            elif s.Cell = R.Open && t < s.SignalAt+6.5 then "Sprechverbindung   ·   Zelle 09"
            elif s.Cell = R.Open && t < s.SignalAt+9. then "Zelle 09 offen   ·   Achtzehnte Person gefunden"
            elif R.canTrack s then
                if s.Reacquired then "Peilung im Bordfunk. [Leertaste] halten zum Verfolgen."
                else "[Leertaste]  1,5 s halten und Peilung an Bordfunk senden"
            elif t < 44. then "Kontakt hinter der Hülle verloren."
            elif t < 71. then "Außenschleuse öffnet sich."
            elif t < R.readerAt then "Claire setzt zum Begleitjäger über."
            elif t < R.identifiedAt then "AETHER Ocelot 02   ·   Biometrie aktiv"
            elif t < 98. then "AETHER Ocelot 02   ·   Pilotin autorisiert"
            else "Jäger online. Verbindung bis zur letzten Trage halten."
        "EVAKUIERUNG", help, sprintf "%02d:%02d" (left/60) (left%60)
    | R.Release ->
        let order = if s.Reacquired then "[B]  Abdocken   ·   Käfer ohne Schild" else "[B]  Abdocken und mit Silex den Käfer abwehren"
        "ALLE GERETTET", order, (if s.Cell = R.Cut then "SCHILD 60 %" else "START FREI")
    | R.Defend ->
        let e = world.Enemies.[0]
        "KÄFER VERTREIBEN", "[Leertaste]  Feuer auf den Vorhaltepunkt   ·   [J]  Rakete", sprintf "SCHILD %d   /   HÜLLE %d %%" (int e.Shield) (int (100.*e.Hull/e.MaxHull))
    | R.Withdraw -> "GEMEINSAM RAUS", "Zum Sprungpunkt fliegen oder 700 m Abstand zur Acht gewinnen.", "KURS KESTREL"
    | R.Home ->
        let prompt =
            if R.arrivalDone s then "[B]  Anlegen und Flug speichern"
            elif t < R.landingDuration then "[B]  Anflug überspringen, anlegen und speichern"
            else "[B]  Funk überspringen, anlegen und speichern"
        "KESTREL  ·  HANGAR 04", prompt, "SILEX  /  STELLPLATZ 02"
    | R.Lost ->
        let who = if player.Alive then "Silex abgeschossen" else "Schiff verloren"
        "RETTUNG GESCHEITERT", "[B]  Ab dem Abdocken erneut versuchen", who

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
    let aboard = R.passengers s
    text 32. 82. 138. FontSmall TextColor (sprintf "%02d / 24 GERETTET" aboard)
    let block = (size-182.)/24.
    for seat in 0..23 do
        fill ctx (if seat >= aboard then CyanDim elif seat < 6 then Cyan else Green)
        ctx.fillRect (178.+block*float seat+(if seat >= 6 then 4. else 0.),79.,max 1. (block-2.),6.)
    if urgent then
        band 102. 33. tint
        let seconds = int (ceil (R.cutAt-s.Time))
        text 32. 118. (size-32.) FontLabel tint (sprintf "NOTÖFFNUNG IN %02d s   /   KOSTET 40 %% SCHILD" seconds)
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
    if R.canTrack s && s.Spotted > 0. && not s.Reacquired then
        fill ctx Amber
        ctx.fillRect (16.,99.,size * s.Spotted/R.lockTime,3.)
    ctx.restore ()
    match R.line s with
    | Some (_,speaker,line) ->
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
        option 0 "1" "„Gib ihr den Funk. Sie kennt die Frau.“"
        option 1 "2" "„Ich ruf sie. Sag mir, was ich sagen soll.“"
    ctx.restore ()

let hud (scene: Scene) (s: R.State) position rotation alpha =
    let h,world,cam = scene.Hud,scene.World,scene.Camera
    let ship,vp = world.Player,scene.Renderer.ViewProj
    let mark p color title radius = marker h vp p color (sprintf "%s  ·  %d m" title (int (Vec3.distance position p))) radius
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
    | R.Seven when R.inspecting s ship && not s.Inspected ->
        target R.abandoned Amber "JÄGER 01"
        target (R.berth ship.ObbHalf.X R.seven) Cyan "SCHLEUSE 07"
    | R.Seven when not (R.inspecting s ship && Input.isDown scene.Input GameAction.GhostPulse) ->
        target (R.berth ship.ObbHalf.X R.seven) Cyan "SCHLEUSE 07"
    | R.Eight -> target (R.berth ship.ObbHalf.X R.eight) Cyan "SCHLEUSE 08"
    | R.Evacuate when R.canTrack s ->
        let label =
            if s.Reacquired then "PEILUNG GESENDET"
            elif s.Spotted > 0. then sprintf "PEILUNG  %d %%" (int (100.*s.Spotted/R.lockTime))
            else "UNBEKANNT"
        let p = R.bugAt s.Time
        let span = max 1. (Vec3.distance cam.Position p * tan (cam.Fov * 0.5))
        let radius = max 14. (min (h.Height * 0.14) (2.9*h.Height/span))
        mark p (if s.Reacquired then Green else Amber) label radius
    | R.Withdraw -> target R.exit Cyan "SPRUNG"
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
