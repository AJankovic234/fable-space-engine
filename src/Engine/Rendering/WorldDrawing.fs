module SpaceEngine.WorldDrawing

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.SceneFactory
open SpaceEngine.FlightState
open SpaceEngine.SystemModels
open SpaceEngine.MissionFlow
open SpaceEngine.SurveyFlight
open SpaceEngine.FlightEffects
open SpaceEngine.ShipDrawing
open SpaceEngine.PortDrawing

let private resize (scene: Scene) =
    let hud = scene.Hud
    if Renderer.resize scene.Renderer then
        // Schrift und Zielmarken behalten beim Skalieren der 3D-Szene ihre Schärfe.
        let ratio = min 2.0 (max 1.0 window.devicePixelRatio)
        let width = max 1 (int (hud.Canvas.clientWidth * ratio))
        let height = max 1 (int (hud.Canvas.clientHeight * ratio))
        if hud.Canvas.width <> float width || hud.Canvas.height <> float height || hud.Ratio <> ratio then
            Hud.resize hud width height ratio

let private renderWorld (scene: Scene) (position: Vec3) (rotation: Quat) (alpha: float) =
    let renderer = scene.Renderer
    let camera = scene.Camera
    let hud = scene.Hud
    hud.BoostReserve <- scene.BoostReserve
    hud.BoostLocked <- scene.BoostLocked
    hud.HoldStick <- scene.Input.HoldStick
    hud.MatchSpeed <- scene.MatchSpeed

    // Rein optische Querneigung: Das Aussenmodell legt sich in Gierkurven, waehrend
    // Flugphysik, Kamera und Zielhilfe bei der echten Lage bleiben.
    let player = scene.World.Player
    let bank = if camera.Mode = Chase then player.YawRate / System.Math.Max(0.01, player.MaxYawRate) * 0.2 else 0.0
    let hull = if bank <> 0.0 then rotation * Quat.fromAxisAngle Vec3.unitZ bank else rotation
    // Die Welt steht einen Bruchteil eines Physikschritts "vor" dem Darstellungs-
    // zeitpunkt; bewegte Pool-Objekte werden um diese Zeit zurueckgerechnet.
    let backstep = (1.0 - alpha) * PhysicsStep

    scene.Rescue |> Option.iter (RescueView.frame scene)
    Camera.updateMatrices camera (Renderer.aspect renderer)
    hud.ViewRotation <- Camera.viewRotation camera

    // Lichter: Alle Quellen melden Kandidaten; beginFrame waehlt die wichtigsten aus.
    Lights.clearPoints renderer.Lights
    if scene.Trading && scene.Sector = MuensterwallLayout.sector then
        MuensterwallDrawing.light renderer.Lights scene.World.Time
    pushFlashLights scene
    CombatLights.push scene.CombatLights renderer.Lights scene.World.Time
    CombatLights.bolts renderer.Lights scene.World scene.Brains (player.Overdrive > 0.0) (scene.Fleet.Kit = 2 && scene.Sortie.Role <> CapitalFlight.Bomber) backstep

    // GPU-Partikel laufen auf der gezeichneten Weltzeit (steht in der Pause).
    GpuParticles.setClock scene.GpuParticles (scene.World.Time - backstep)
    EngineTrails.frame scene.Trails scene.GpuParticles
    EngineTrails.beltDust scene.Trails scene.GpuParticles scene.World.Asteroids camera.Position

    // Instanzen schreiben
    // Im freien Raum gehören die Nox-Instanzen den Kampfschiffen statt dem Sektorverkehr.
    if scene.Interception.IsSome then
        Traffic.clear scene.Traffic
        InstanceBatch.clear scene.FreighterBatch
    pushShips scene position hull alpha
    let wingBatch = scene.Squadron.Wing |> Option.bind (fun wing -> pushWingman scene wing alpha)
    pushParticles scene backstep
    pushLasers scene backstep (Some (position,hull,alpha)) |> ignore
    pushBeams scene position alpha
    pushEquipmentAndMinerals scene position hull alpha
    pushJumpGates scene position
    pushDust scene
    if scene.Interception.IsNone then pushFreighters scene
    pushApproachBuoys scene
    pushCustomsShips scene position hull
    pushCustomsGlow scene
    scene.Rescue |> Option.iter (RescueView.prepare scene alpha)

    // Zeichnen: erst deckend, dann additiv
    renderer.VeilDensity <- if scene.Trading then OuterRoutes.veilDensity scene.Sector camera.Position scene.World.Time else 0.
    let struct (hazeNear, hazeFar) =
        if scene.Trading && scene.Sector = 1 then HeatRules.sectorHaze SlagCycle.FilterStage position.Y
        elif scene.Trading && scene.Sector = EchoLayout.sector then
            let k = max 0. (min 1. ((850. - Vec3.distance position EchoLayout.hole) / 550.))
            let mist = k * (if EchoCycle.pulse scene.Time then 1. else 0.72)
            let struct (near,far) = Universe.haze scene.Sector
            // Am Pulsmaximum bleibt die alte Sichtgrenze im Echoloch erhalten.
            struct (near - 1020.*mist, far - (far-780.)*mist)
        else Universe.haze (if scene.Trading then scene.Sector else -1)
    renderer.HazeNear <- hazeNear
    renderer.HazeFar <- hazeFar
    Renderer.beginFrame renderer camera.View camera.Projection camera.Position
    Frustum.update scene.AsteroidFrustum renderer.ViewProj
    let facilities =
        scene.CivilStations.[sectorIndex scene]
        |> Array.choose (fun (site,batches) ->
            let p = site.Position
            let range = hazeFar+site.Radius
            if Vec3.distanceSq camera.Position p < range*range &&
               Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z site.Radius then
                let view = batches.Value
                match Discovery.forSight (sectorIndex scene) site.Name with
                | Some ({ Source = Workshop i } as place) ->
                    let doneHere = Discovery.stage place = DiscoveryStage.Examined
                    let size = max 10. (min 44. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (OfenSurvey.lamp OfenSites.all.[i] doneHere scene.Time)
                | Some place when place.Sector = EchoLayout.sector ->
                    let distance = Vec3.distance camera.Position p
                    let size =
                        if EchoExpedition.isSite place.Key then max 8. (min 105. (distance*0.017))
                        else max 7. (min 54. (distance*0.010))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (EchoRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | Some place when place.Sector = HerrfortSites.sector ->
                    HerrfortFlight.prepare place view scene.World.Time camera.Rotation (Vec3.distance camera.Position p) scene.Time
                | Some place when place.Sector = EissenSites.sector ->
                    EissenFlight.prepare place view scene.World.Time camera.Rotation (Vec3.distance camera.Position p) scene.Time
                | Some place when place.Sector = RimSites.dortmond ->
                    DortmondFlight.prepare place view scene.World.Time camera.Rotation (Vec3.distance camera.Position p) scene.Time
                | Some place when place.Sector = RimSites.bielefehlt ->
                    BielefehltFlight.prepare place view scene.World.Time camera.Rotation (Vec3.distance camera.Position p) scene.Time
                | Some place when place.Sector = ThetaLayout.sector ->
                    let size = max 8. (min 60. (Vec3.distance camera.Position p * 0.011))
                    let examined = Discovery.stage place = DiscoveryStage.Examined
                    if place.Key="th-deck" then CivilStations.setLights view 2 examined
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (ThetaRules.lamp place.Key examined scene.Time)
                | Some place when place.Sector = KeplerLayout.sector ->
                    let size = max 8. (min 56. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (KeplerRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | Some place when place.Sector = NordermuendLayout.sector ->
                    let size = max 8. (min 58. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (NordermuendRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | Some place when place.Sector = MuensterwallLayout.sector ->
                    let size = max 8. (min 56. (Vec3.distance camera.Position p * 0.011))
                    CivilStations.prepareWith view scene.World.Time camera.Rotation size
                        (MuensterwallRules.lamp place.Key (Discovery.stage place = DiscoveryStage.Examined) scene.Time)
                | _ -> CivilStations.prepare view scene.World.Time camera.Rotation
                Some view
            else None)
    let rocks =
        if scene.World.Asteroids.Count = 0 then Array.empty
        else scene.AsteroidBatches.[min (scene.AsteroidBatches.Length - 1) (sectorIndex scene)].Value
    pushAsteroids scene rocks backstep
    let wrecks = scene.WreckBatches.[sectorIndex scene].Value

    // Sonnenschatten: alle deckenden Koerper in Spielernaehe in die Tiefenkarte.
    // Im freien Flug eng um das Schiff (scharf); nahe der Station, eines Sprungtors oder des Zollkreuzers weitet sich der Bereich.
    let curSector = currentSector scene
    let stationDistance = Vec3.distance position curSector.Outpost.Position
    let nearStation = 1.0 - System.Math.Max(0.0, System.Math.Min(1.0, (stationDistance - 260.0) / 240.0))
    let nearGate =
        curSector.Gates
        |> Array.fold (fun best gate ->
            let gd = Vec3.distance position gate.Position
            max best (1.0 - System.Math.Max(0.0, System.Math.Min(1.0, (gd - 220.0) / 220.0)))) 0.0
    let nearCruiser =
        if scene.World.Customs.IsSome then
            let cd = Vec3.distance position CapitalFlight.position
            1.0 - System.Math.Max(0.0, System.Math.Min(1.0, (cd - 320.0) / 280.0))
        else 0.0
    let shadowSpan = Layout.ShadowRadius + max (150.0 * nearStation * nearStation) (max (190.0 * nearCruiser * nearCruiser) (140.0 * nearGate * nearGate))
    match RescueView.shadowFocus scene with
    | Some focus -> Renderer.beginShadows renderer focus 14.0
    | None -> Renderer.beginShadows renderer position shadowSpan
    if scene.Rescue.IsSome then RescueView.draw scene (Renderer.drawShadow renderer)
    for batch in rocks do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.HullBatches.[scene.Fleet.Active].Value
    wingBatch |> Option.iter (Renderer.drawShadow renderer)
    for batch in scene.Outfit.Visible do Renderer.drawShadow renderer batch
    WeaponVisuals.each (Renderer.drawShadow renderer) scene.Hardware
    for batch in scene.DeckCargoBatches do Renderer.drawShadow renderer batch
    for batch in scene.EnemyBatches do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.StationBatches.[sectorIndex scene].Value
    for view in facilities do
        if Vec3.distance position view.Site.Position < view.Site.Radius + shadowSpan*1.75 then
            for batch in view.Hulls do
                if batch.Blend = Opaque then Renderer.drawShadow renderer batch
    for site,batch in wrecks do
        if Vec3.distanceSq position site.Position < 420.0*420.0 then
            Renderer.drawShadow renderer batch
    drawCustomsShadow scene
    Renderer.drawShadow renderer scene.FreighterBatch
    for batch in scene.Traffic.Hulls do Renderer.drawShadow renderer batch
    for batch in scene.Traffic.Gear do Renderer.drawShadow renderer batch
    Renderer.drawShadow renderer scene.Traffic.Bridge
    Renderer.drawShadow renderer scene.Traffic.Optic
    Renderer.drawShadow renderer scene.GateFrameBatch
    Renderer.drawShadow renderer scene.GateRingBatch
    Renderer.drawShadow renderer scene.TurretBaseBatch
    Renderer.drawShadow renderer scene.TurretBatch
    Renderer.drawShadow renderer scene.MissileBatch
    Renderer.endShadows renderer

    SkyBackdrop.draw renderer scene.Sky camera (sectorIndex scene)
    if scene.Rescue.IsSome then RescueView.draw scene (Renderer.draw renderer)

    for batch in rocks do Renderer.draw renderer batch
    for site,batch in wrecks do
        let p = site.Position
        if Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z WreckFields.debrisRadius then
            Renderer.draw renderer batch

    Renderer.draw renderer scene.DebrisBatch
    Renderer.draw renderer scene.HullFragments
    Renderer.draw renderer scene.HullBatches.[scene.Fleet.Active].Value
    wingBatch |> Option.iter (Renderer.draw renderer)
    for batch in scene.Outfit.Visible do Renderer.draw renderer batch
    WeaponVisuals.each (Renderer.draw renderer) scene.Hardware
    for batch in scene.DeckCargoBatches do Renderer.draw renderer batch
    for batch in scene.EnemyBatches do Renderer.draw renderer batch
    let sector = sectorIndex scene
    Renderer.draw renderer scene.StationBatches.[sector].Value
    for view in facilities do
        for batch in view.Hulls do
            if batch.Blend = Opaque then Renderer.draw renderer batch
    if PortWork.hasHoist sector && Vec3.distanceSq position (PortWork.center sector) < 1200.0*1200.0 then
        let batch = scene.TrolleyBatch.Value
        InstanceBatch.clear batch
        InstanceBatch.push batch (PortWork.trolley sector scene.World.Time) Quat.identity Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer batch
    match sectorOps.Current with
    | Some op when scene.Trading && scene.Sortie.Role = 0 && op.Sector = sector && op.Kind = Lifeboat && not sectorOps.Active ->
        let batch = scene.LifeboatBatch.Value
        InstanceBatch.clear batch
        let rotation = Quat.fromAxisAngle Vec3.unitZ (scene.World.Time * 0.19)
        InstanceBatch.push batch op.Position rotation Vec3.one 1.0 1.0 1.0 0.0
        Renderer.draw renderer batch
        if scene.World.Time % 2.0 < 0.24 then
            pushEngineHalo scene op.Position rotation (Vec3(0.,3.4,0.)) 8.0 1.0 1.0 0.95
    | _ -> ()
    drawCustomsShips scene
    LandmarkMeshes.drawOpaque renderer scene.Landmarks sector scene.AsteroidFrustum scene.Time
    if scene.Trading then
        let sights =
            match sightModels with
            | Some models -> models
            | None ->
                let models = SectorSights.create renderer
                sightModels <- Some models
                models
        SectorSights.drawOpaque renderer sights sector scene.World.Asteroids scene.AsteroidFrustum scene.Time
        let site = OuterRoutes.sites.[sector]
        let guide, heading = OuterRoutes.guidePose sector scene.World.Time
        let visible (p: Vec3) radius = Frustum.intersectsSphere scene.AsteroidFrustum p.X p.Y p.Z radius
        if visible site.Origin 320. then
            let pulse =
                match scene.ArchiveScan with
                | Some scan when Vec3.distance position site.Origin < 460. -> max 0. (1. - scan.Elapsed / 1.4)
                | _ -> 0.
            OuterSiteMeshes.draw renderer scene.OuterModels.Value sector site.Origin scene.World.Time pulse
        if visible guide 60. then OuterSiteMeshes.drawGuide renderer scene.OuterModels.Value sector guide heading scene.World.Time
        for poi in SectorPoi.bySector.[sector] do
            if visible poi.Position 180. then
                PoiMeshes.draw renderer scene.PoiModels.Value (SectorPoi.kindIndex poi.Kind) sector poi.Position scene.World.Time (SectorPoi.doneAt scene.Poi poi)
        match Adventures.active scene.Poi sector with
        | Some id when Adventures.stage scene.Poi id = Adventures.Finale ->
            if Adventures.pathOf id = 1 then
                PoiMeshes.drawPod renderer scene.PoiModels.Value (Adventures.pod sector scene.Time) scene.Time
            else
                let points,axis = Adventures.course sector
                PoiMeshes.drawCourse renderer scene.PoiModels.Value points axis (Adventures.currentGate ())
        | _ -> ()
        if sector = KeplerLayout.sector then
            DocksburgDrawing.draw renderer scene.World.Time position (currentSector scene) visible
        if sector = NordermuendLayout.sector then
            NordermuendDrawing.draw renderer scene.World.Time camera.Position hazeFar scene.AsteroidFrustum
        if sector = MuensterwallLayout.sector then
            MuensterwallDrawing.draw renderer scene.World.Time camera.Position hazeFar scene.AsteroidFrustum
    let origin = archivePosition scene sector
    if Frustum.intersectsSphere scene.AsteroidFrustum origin.X origin.Y origin.Z 9.0 then
        let batch = scene.RelicBatches.[sector].Value
        InstanceBatch.clear batch
        InstanceBatch.push batch origin (Recovery.rotation (currentSector scene).Outpost.Kind) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer batch
    Renderer.draw renderer scene.FreighterBatch
    for batch in scene.Traffic.Hulls do Renderer.draw renderer batch
    for batch in scene.Traffic.Gear do Renderer.draw renderer batch
    Renderer.draw renderer scene.Traffic.Bridge
    Renderer.draw renderer scene.Traffic.Optic
    Renderer.draw renderer scene.BuoyFrames
    Renderer.draw renderer scene.BuoyLenses
    Renderer.draw renderer scene.GateFrameBatch
    Renderer.draw renderer scene.GateRingBatch
    Renderer.draw renderer scene.CrystalBatch
    Renderer.draw renderer scene.TurretBaseBatch
    Renderer.draw renderer scene.TurretBatch
    Renderer.draw renderer scene.MissileBatch
    for view in facilities do
        for batch in view.Hulls do
            if batch.Blend = Alpha then Renderer.draw renderer batch
    if scene.Rescue.IsSome then RescueView.drawVisor scene (Renderer.draw renderer)
    Renderer.draw renderer scene.DustBatch
    Renderer.draw renderer scene.Landmarks.Horizon
    for view in facilities do Renderer.draw renderer view.Signals
    if scene.Trading && scene.Sector=ThetaLayout.sector && scene.Sortie.Role=0 then
        match ThetaRules.projection () with
        // Im Stillstand würde die Aufnahme das eigene Cockpit überblenden.
        | Some (p,q) when Vec3.distanceSq p position > 15.*15. && Vec3.distanceSq p camera.Position > 12.*12. ->
            let copy = scene.ThetaCopies.[scene.Fleet.Active].Value
            InstanceBatch.clear copy
            InstanceBatch.push copy p q (Vec3.one*1.4) 0.12 2.4 3.2 1.
            Renderer.draw renderer copy
        | _ -> ()
    match sightModels with
    | Some sights when scene.Trading -> SectorSights.drawAdditive renderer sights
    | _ -> ()
    if player.Alive && camera.Mode = Chase then
        ShipEmblem.draw renderer scene.Emblem position hull scene.Fleet scene.Cargo.Freight.IsSome (scene.Sortie.Role = CapitalFlight.Bomber) scene.Wallet.TurretOwned
    Renderer.draw renderer scene.ShieldBatch
    Renderer.draw renderer scene.ExhaustBatch
    Renderer.draw renderer scene.EngineHaloBatch
    Renderer.draw renderer scene.Traffic.Scan
    Renderer.draw renderer scene.LaserBatch
    if scene.BeamBatch.Count > 0 then Renderer.draw renderer scene.BeamBatch
    Renderer.draw renderer scene.VfxRingBatch
    Renderer.draw renderer scene.VfxStreakBatch
    Renderer.draw renderer scene.Hardware.Column
    Renderer.draw renderer scene.MissileTrailBatch
    Renderer.draw renderer scene.GlowBatch
    let v = scene.World.Player.Velocity
    GpuParticles.draw renderer scene.GpuParticles camera.View camera.Fov v.X v.Y v.Z
    Renderer.setEffects renderer scene.World.Player.Boost scene.World.Player.HitFlash
    Renderer.endFrame renderer

    // HUD je nach Game-State
    Hud.clear hud
    let scanElapsed = match scene.ArchiveScan with Some scan -> scan.Elapsed | None -> -1.0

    match scene.State with
    | Menu -> ()
    | Playing | Paused when scene.Rescue.IsSome ->
        RescueView.hud scene scene.Rescue.Value position rotation alpha
        if scene.State = Paused then Hud.drawPaused hud (Input.mouseSensitivityPercent scene.Input)
    | Playing ->
        if scene.JumpTransitUntil > scene.Time then
            let progress = 1.0 - (scene.JumpTransitUntil - scene.Time) / JumpFlight.transitDuration
            Hud.drawJumpTransit hud renderer.ViewProj position (Quat.forward rotation) progress
        let sight = Hud.prepareFlight hud renderer.ViewProj scene.World alpha position rotation (scene.Sortie.Role <> 0)
        Hud.drawFlight
            hud
            renderer.ViewProj
            (Renderer.aspect renderer)
            camera.Mode
            camera.OpticsActive
            scene.World
            scene.Brains
            sector
            scene.Pickups
            scanElapsed
            scene.Input
            alpha
            position
            rotation
            scene.Wave
            scene.Score
            scene.EnemiesAlive
            (scene.Sortie.Role <> 0)
            scene.School.Step
            sight
        if tacticalFlight scene && scene.World.Player.Alive then
            let weapons = scene.Squadron.Weapons
            let sys = scene.World.Player.Systems
            if scene.Phase = Fighting || sys.Heat > 0.01 || sys.Power <> CombatCore.Priority.Balanced || sys.Directed then
                DuelUi.drawSystems scene.World hud weapons false
            if scene.Phase = Fighting then
                DuelUi.drawThreat scene.World weapons hud "1"
            if scene.Trading || scene.Phase = Fighting then
                DuelUi.drawCompanion scene.World scene.Squadron.Wing hud renderer.ViewProj alpha
        if scene.World.Player.Alive then DuelUi.drawLock scene.Squadron.Weapons hud
        if scene.Interception.IsNone && (scene.Sortie.Role = 0 || scene.Blockade.Lifted) && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
            // Funkstille im Totfeld: keine Fernkontakte, auch nicht die Station.
            if not hud.Silence then Hud.drawStation hud renderer.ViewProj (Renderer.aspect renderer) (currentSector scene).Outpost position (dockBlocked scene)
            if scene.Trading && scene.School.Step = FlightSchool.Off && not hud.Silence then
                Hud.drawJumpGates hud renderer.ViewProj (currentSector scene) position
                Hud.drawTraffic hud renderer.ViewProj scene.Traffic position
                Hud.drawWrecks hud renderer.ViewProj sector scene.WreckSalvage position
                let driftPos = movingContact scene sector
                Hud.drawSectorOps hud renderer.ViewProj (Renderer.aspect renderer) sector (if sectorOps.Active then None else sectorOps.Current) scene.PortPackets scene.PortLinkTime scene.World.Asteroids position scene.OuterFlight scene.World.Time scene.Poi driftPos scene.Time
                Hud.drawSights hud renderer.ViewProj sector position scene.Time (PilotSkills.level scene.Pilot 0 >= 1)
                Hud.drawDrift hud renderer.ViewProj sector (if scene.Trading then DriftStream.orbit sector else None) driftPos position
                if (Adventures.active scene.Poi sector).IsNone then
                    Hud.drawSpur hud renderer.ViewProj (Renderer.aspect renderer) sector driftPos position scene.Poi.SurveyPin
        if scene.Interception.IsNone && scene.Trading && scene.Sector = Blockade.helios then
            let port = (currentSector scene).Outpost.Position
            let berth = port + Quat.rotateVec3 stationOrientation (Vec3(30.5,-12.0,14.7))
            Hud.drawCustoms hud renderer.ViewProj scene.Blockade scene.Sortie position (CapitalFlight.freightSix port berth scene.Sortie.Landing)
        Hud.drawWorldMarkers hud
    | Paused ->
        let sight = Hud.prepareFlight hud renderer.ViewProj scene.World alpha position rotation (scene.Sortie.Role <> 0)
        Hud.drawFlight
            hud
            renderer.ViewProj
            (Renderer.aspect renderer)
            camera.Mode
            camera.OpticsActive
            scene.World
            scene.Brains
            sector
            scene.Pickups
            scanElapsed
            scene.Input
            alpha
            position
            rotation
            scene.Wave
            scene.Score
            scene.EnemiesAlive
            (scene.Sortie.Role <> 0)
            scene.School.Step
            sight

        if scene.Interception.IsNone && (scene.Sortie.Role = 0 || scene.Blockade.Lifted) && (scene.School.Step = FlightSchool.Off || scene.School.Step = FlightSchool.Dock) then
            // Funkstille im Totfeld: keine Fernkontakte, auch nicht die Station.
            if not hud.Silence then Hud.drawStation hud renderer.ViewProj (Renderer.aspect renderer) (currentSector scene).Outpost position (dockBlocked scene)
            if scene.Trading && scene.School.Step = FlightSchool.Off && not hud.Silence then
                Hud.drawJumpGates hud renderer.ViewProj (currentSector scene) position
                Hud.drawTraffic hud renderer.ViewProj scene.Traffic position
                Hud.drawWrecks hud renderer.ViewProj sector scene.WreckSalvage position
                let driftPos = movingContact scene sector
                Hud.drawSectorOps hud renderer.ViewProj (Renderer.aspect renderer) sector (if sectorOps.Active then None else sectorOps.Current) scene.PortPackets scene.PortLinkTime scene.World.Asteroids position scene.OuterFlight scene.World.Time scene.Poi driftPos scene.Time
                Hud.drawSights hud renderer.ViewProj sector position scene.Time (PilotSkills.level scene.Pilot 0 >= 1)
                Hud.drawDrift hud renderer.ViewProj sector (if scene.Trading then DriftStream.orbit sector else None) driftPos position
                if (Adventures.active scene.Poi sector).IsNone then
                    Hud.drawSpur hud renderer.ViewProj (Renderer.aspect renderer) sector driftPos position scene.Poi.SurveyPin
        if scene.Interception.IsNone && scene.Trading && scene.Sector = Blockade.helios then
            let port = (currentSector scene).Outpost.Position
            let berth = port + Quat.rotateVec3 stationOrientation (Vec3(30.5,-12.0,14.7))
            Hud.drawCustoms hud renderer.ViewProj scene.Blockade scene.Sortie position (CapitalFlight.freightSix port berth scene.Sortie.Landing)
        Hud.drawWorldMarkers hud
        Hud.drawPaused hud (Input.mouseSensitivityPercent scene.Input)
    | Refitting -> () // Die bebilderte, klickbare Werft liegt als HTML über der Szene.
    | Victory
    | GameOver -> Hud.drawGameOver hud
    | PlayingPrologue -> ()

    if scene.ShowHelp && (scene.State = Playing || scene.State = Paused) then
        Hud.drawHelp hud

let internal render (scene: Scene) (position: Vec3) (rotation: Quat) (alpha: float) =
    match scene.State, scene.Prologue with
    | PlayingPrologue, Some p ->
        Prologue.render
            scene.Renderer
            scene.Camera
            scene.Sky
            scene.Hud
            scene.Input
            scene.PrologueBatches.Value
            scene.AsteroidBatches.[0].Value
            scene.ExhaustBatch
            scene.EngineHaloBatch
            scene.LaserBatch
            scene.BeamBatch
            scene.VfxRingBatch
            scene.GlowBatch
            scene.HullFragments
            scene.VfxStreakBatch
            scene.DustBatch
            scene.GpuParticles
            p
    | _ ->
        resize scene
        if scene.State = Refitting && not scene.CrewUi.Pending.IsEmpty then
            CrewUi.renderViews scene.CrewUi (CrewHangar.capture scene)
        match scene.Rescue with
        | Some s when RescueView.consoleShot scene s -> RescueView.renderConsole scene s
        | Some _ ->
            // Die Verfolgerkamera glättet ihre letzte Pose. Eine geschnittene
            // Aufnahme darf deshalb nicht in die nächste Flugansicht hineinziehen.
            let cam = scene.Camera
            let eye,orientation,fov = cam.Position,cam.Rotation,cam.Fov
            renderWorld scene position rotation alpha
            cam.Position <- eye
            cam.Rotation <- orientation
            cam.Fov <- fov
        | _ -> renderWorld scene position rotation alpha
