module SpaceEngine.PortDrawing

open SpaceEngine.SceneState
open SpaceEngine.SceneFactory
open SpaceEngine.FlightState
open SpaceEngine.MissionFlow
open SpaceEngine.SectorTravel
open SpaceEngine.FlightEvents
open SpaceEngine.FlightEffects

/// Physische 3D-Sprungtore, rotierende Beschleunigerringe und Portal-Leuchtfeuer.
let internal updateGateCrossing (scene: Scene) =
    let ship = scene.World.Player
    if scene.State = Playing && ship.Alive && scene.Trading && scene.School.Step = FlightSchool.Off && scene.Sortie.Role = 0 then
        let sector = currentSector scene
        let event =
            sector.Gates |> Array.tryPick (fun gate ->
            JumpFlight.trace sector gate scene.Time (Ship.gateRadius ship) ship.PrevPosition ship.Position
                |> Option.map (fun hit -> gate, hit))
        match event with
        | Some (_, struct (FrameContact, fraction)) ->
            let point = Vec3.lerp ship.PrevPosition ship.Position fraction
            let direction = Vec3.normalize (ship.Position - ship.PrevPosition)
            ship.Position <- point - direction * 0.025
            ship.Velocity <- Vec3.zero
            if scene.Time >= scene.GateContactUntil then
                scene.GateContactUntil <- scene.Time + 0.8
                scene.Shake <- max scene.Shake 0.7
                Effects.sparks scene.World point.X point.Y point.Z 14 1.35 0.62 0.22
                Sound.collisionImpact scene.Sound point 0.55 true
                Hud.notify scene.Hud "RAHMENKONTAKT" "Abstand nehmen und die Toröffnung anfliegen." 2.2
        | Some (gate, struct (ApertureCrossed, _)) ->
            let terms = tradeTerms scene
            let destination = Universe.sectors |> Array.findIndex (fun s -> s.Id = gate.TargetSectorId)
            let reciprocal = Universe.sectors.[destination].Gates |> Array.tryFind (fun candidate -> candidate.TargetSectorId = sector.Id)
            match reciprocal, TradeRoutes.tryPlanWithEscort terms scene.Blockade.EscortPort scene.Sector destination false scene.Wallet.Credits with
            | Some exitGate, Some plan ->
                processEvents scene
                if ship.Alive && scene.State = Playing then completeTravel scene terms plan (Some exitGate)
            | _ -> ()
        | None -> ()

/// Fernfeuer: jenseits von `from` Metern wächst ein Lichtpunkt mit der Entfernung mit,
/// damit Tore und Depot quer durch einen kilometerweiten Sektor sichtbar bleiben.
let private farBeacon (scene: Scene) (point: Vec3) (from: float) (r: float) (g: float) (b: float) =
    let distance = Vec3.distance point scene.Camera.Position
    if distance > from then
        let fade = min 1.0 ((distance - from) / from)
        let size = min distance 9000.0 * 0.011
        InstanceBatch.push scene.GlowBatch point scene.Camera.Rotation (Vec3.one * size) (r * fade) (g * fade) (b * fade) 1.0

let internal pushJumpGates (scene: Scene) (playerPosition: Vec3) =
    InstanceBatch.clear scene.GateFrameBatch
    InstanceBatch.clear scene.GateRingBatch
    let sector = currentSector scene
    for gate in sector.Gates do
        let gp = gate.Position
        let prox = Universe.gateProximity gate playerPosition
        let frameRot = Universe.gateRotation sector gate
        let ringRot = Universe.gateRingRotation sector gate scene.Time
        let ringTint = Vec3.lerp (Vec3(0.42, 0.90, 1.18)) (Vec3(1.18, 0.86, 0.44)) prox
        InstanceBatch.push scene.GateFrameBatch gp frameRot Vec3.one 1.0 1.0 1.0 0.0
        InstanceBatch.push scene.GateRingBatch gp ringRot Vec3.one ringTint.X ringTint.Y ringTint.Z (0.1 + 0.12 * prox)
        let wave = (scene.Time * 0.72 % 1.0) * 1.36 - 0.18
        let up = Quat.up frameRot
        for emitter in ProceduralMeshes.jumpGateEmitters do
            let offset = Quat.rotateVec3 ringRot emitter
            let rise = 0.5 + 0.5 * Vec3.dot (Vec3.normalize offset) up
            let strength = max 0.0 (1.0 - abs (rise - wave) * 5.5)
            let point = gp + offset
            let glow = 1.0 + strength * (1.8 + prox)
            let tint = ringTint * (0.33 + strength * 0.95)
            InstanceBatch.push scene.GlowBatch point scene.Camera.Rotation (Vec3.one * glow) tint.X tint.Y tint.Z 1.0
        Lights.addPoint scene.Renderer.Lights gp.X gp.Y gp.Z 78.0 0.28 0.78 1.0 (1.0 + 0.65 * prox)
        farBeacon scene gp 600.0 (0.30 * (0.7 + 0.3 * sin (scene.Time * 1.7 + gp.X))) 0.75 1.0
    // Das Depot trägt auf Kilometer-Distanz ein warmes Ansteuerungsfeuer mit Doppelblitz.
    let flash = System.Math.Pow(max 0.0 (sin (scene.Time * 2.1)), 12.0) + System.Math.Pow(max 0.0 (sin (scene.Time * 2.1 - 0.55)), 12.0)
    let glow = 0.4 + 0.6 * min 1.0 flash
    farBeacon scene sector.Outpost.Position 900.0 (1.0 * glow) (0.78 * glow) (0.45 * glow)
    // Ein grünes Leitfeuer wandert mit dem Wanderfeld, damit man seine Bahn aus der Ferne verfolgen kann.
    scene.DriftCentre <-
        if scene.Trading then DriftStream.orbit scene.Sector |> Option.bind (fun orbit -> DriftStream.centroid orbit scene.World.Asteroids)
        else None
    // Einsätze senden ein Fernsignal in ihrer Farbe: Notruf rot, Kopfgeld orange, Treibgut gelb, Rettungskapsel weiß.
    match sectorOps.Current with
    | Some op when scene.Trading && sectorOps.Sector = scene.Sector && not sectorOps.Inbound ->
        let strobe rate = System.Math.Pow(max 0.0 (sin (scene.Time * rate)), 10.0)
        let struct (r, g, b, k) =
            match op.Kind with
            | OpKind.Distress -> struct (1.0, 0.12, 0.08, 0.25 + 0.75 * max (strobe 4.2) (strobe 4.2 * 0.0 + System.Math.Pow(max 0.0 (sin (scene.Time * 4.2 - 0.7)), 10.0)))
            | OpKind.Bounty -> struct (1.0, 0.45, 0.08, 0.5 + 0.5 * strobe 2.0)
            | OpKind.Flotsam -> struct (1.0, 0.8, 0.35, 0.5 + 0.25 * sin (scene.Time * 1.3))
            | OpKind.Lifeboat -> struct (0.95, 0.97, 1.0, 0.15 + 0.85 * strobe 6.0)
        farBeacon scene (op.Position + Vec3(0.0, 40.0, 0.0)) 350.0 (r * k) (g * k) (b * k)
    | _ -> ()
    match scene.DriftCentre with
    | Some centre ->
        let beat = 0.55 + 0.45 * sin (scene.Time * 3.1)
        farBeacon scene centre 450.0 (0.45 * beat) (1.0 * beat) (0.55 * beat)
    | None -> ()

/// Ships in transit and the freighters stationed at the port.
let internal pushFreighters (scene: Scene) =
    let sector = if scene.Trading then scene.Sector else -1
    Traffic.push scene.Traffic sector scene.Watch.Seed scene.World.Time scene.World.Player.Position scene.Camera.Position (pushFlame scene) (pushEngineHalo scene)
    EngineTrails.traffic scene.Trails scene.GpuParticles scene.Traffic sector scene.Camera.Position
    let batch = scene.FreighterBatch
    InstanceBatch.clear batch
    let port = (currentSector scene).Outpost.Position
    if scene.Trading && Vec3.distanceSq port scene.Camera.Position < 1000.0 * 1000.0 then
        let berth = port + Quat.rotateVec3 stationOrientation (Vec3(30.5,-12.0,14.7))
        let berthedHeading = stationOrientation * Quat.fromAxisAngle Vec3.unitY 0.60
        let helios = scene.Sector = Blockade.helios
        let holding = port + Vec3(-71.0,21.0,174.0)
        let t = scene.Sortie.Landing / CapitalFlight.landingTime
        let eased = t*t*(3.0-2.0*t)
        let freightSix = if helios then CapitalFlight.freightSix port berth scene.Sortie.Landing else berth
        let aligned = if helios then Quat.slerp (Quat.lookRotation (berth-holding) Vec3.up) berthedHeading eased else berthedHeading
        InstanceBatch.push batch freightSix aligned (Vec3(0.70,0.70,0.70)) 0.78 0.89 1.0 0.0
        // An elevated holding orbit clears the centreline of the player's approach.
        let phase = 2.35 + float scene.Sector * 0.81 + scene.World.Time * 0.042
        let offset = Vec3(76.0 * cos phase, 34.0, 41.0 * sin phase - 9.0)
        let yaw = atan2 (76.0 * sin phase) (-41.0 * cos phase)
        let ownTransport = scene.Blockade.TransportPort = scene.Sector
        let tr, tg, tb = if ownTransport then 0.56, 0.96, 1.06 else 1.0, 1.0, 1.0
        if helios && not scene.Blockade.Lifted then
            InstanceBatch.push batch (holding+Vec3(64.0,5.0,48.0)) Quat.identity Vec3.one tr tg tb 0.0
        else InstanceBatch.push batch (port + offset) (Quat.fromAxisAngle Vec3.unitY yaw) Vec3.one tr tg tb 0.0
        // Optionale eigene Eskorte (Wing Commander: Armada-Faktor): patrouilliert sichtbar ueber dem Einsatzhafen.
        if scene.Blockade.EscortPort = scene.Sector then
            let scoutBatch = scene.EnemyBatches.[int EnemyRole.Scout]
            if scoutBatch.Count < scoutBatch.Capacity then
                let ep = scene.World.Time * 0.24 + 1.1
                let escortPos = port + Vec3(96.0 * cos ep, 22.0 + 4.0 * sin (ep * 2.0), 96.0 * sin ep)
                let escortDir = Vec3(-sin ep, 0.08 * cos (ep * 2.0), cos ep)
                let escortRot = Quat.lookRotation escortDir Vec3.unitY * Quat.fromAxisAngle Vec3.unitZ 0.24
                InstanceBatch.push scoutBatch escortPos escortRot (scene.EnemyScale * 0.95) 0.34 1.18 0.96 0.08
                let escortEngine = fst (EnemyMeshes.hull (int EnemyRole.Scout)).Engines.[0]
                if scene.ExhaustBatch.Count < scene.ExhaustBatch.Capacity then
                    pushFlame scene escortPos escortRot (escortEngine * 0.95) 2.2 0.36 0.16 0.92 0.82
                if scene.EngineHaloBatch.Count < scene.EngineHaloBatch.Capacity then
                    pushEngineHalo scene escortPos escortRot (escortEngine * 0.95) 0.95 0.14 0.85 0.78

/// Drive plumes, the stern light and the slow red strobes of the customs cruiser.
/// Runs before beginFrame so the drive light reaches the hull.
let internal pushCustomsGlow (scene: Scene) =
    if scene.World.Customs.IsSome then
        let p, k = CapitalFlight.position, CapitalFlight.hullScale
        let flicker = 0.93 + 0.07 * sin (scene.Time * 53.0)
        // Plumes extend along their local +Z; this turn points them aft (-X).
        let aft = Quat.fromAxisAngle Vec3.unitY (-0.5 * System.Math.PI)
        for nozzle, radius in CapitalMeshes.drives do
            let exit = p + nozzle * k
            pushFlame scene exit aft Vec3.zero (radius * k * 7.0 * flicker) (radius * k * 2.0) 0.35 0.60 1.2
            pushEngineHalo scene exit aft Vec3.zero (radius * k * 2.4) 0.35 0.55 1.0
        let q = scene.Camera.Rotation
        for i in 0 .. CapitalMeshes.beacons.Length - 1 do
            let on = if (scene.Time * 0.7 + float i * 0.137) % 1.0 < 0.09 then 1.0 else 0.12
            let size = 1.6 * k * (0.6 + 0.4 * on)
            let b = p + CapitalMeshes.beacons.[i] * k
            InstanceBatch.pushTRS scene.EngineHaloBatch b.X b.Y b.Z q.X q.Y q.Z q.W size size size (1.6 * on) (0.12 * on) (0.06 * on) 1.0
        let stern = p + Vec3(-95.0 * k, 0.0, 0.0)
        Lights.addPoint scene.Renderer.Lights stern.X stern.Y stern.Z (140.0 * k) 0.35 0.55 1.0 2.2

let internal pushCustomsShips (scene: Scene) (playerPosition: Vec3) (playerRotation: Quat) =
    match scene.World.Customs with
    | None -> ()
    | Some f ->
        let models = scene.CustomsBatches.Value
        let p = CapitalFlight.position
        let scale = Vec3(CapitalFlight.hullScale, CapitalFlight.hullScale, CapitalFlight.hullScale)
        let shutter = if f.Hits > 0 then models.Breach else models.Shutter
        InstanceBatch.clear models.Cruiser
        InstanceBatch.push models.Cruiser p Quat.identity scale 1.0 1.0 1.0 0.0
        InstanceBatch.clear shutter
        InstanceBatch.push shutter p Quat.identity scale 1.0 1.0 1.0 0.0
        // The batteries train on whoever they would fire at, within their side's arc.
        let target = if f.Role = CapitalFlight.Escort then CapitalFlight.allyPosition f else playerPosition
        InstanceBatch.clear models.Battery
        for i in 0..1 do
            if f.Guns.[i] > 0.0 then
                let gun = p + CapitalFlight.gunOffsets.[i]
                let yaw =
                    if Vec3.distance gun target < 900.0 then max (-1.75) (min 1.75 (atan2 (target.X - gun.X) (target.Z - gun.Z)))
                    else 0.0
                InstanceBatch.push models.Battery gun (Quat.fromAxisAngle Vec3.unitY yaw) scale 1.0 1.0 1.0 0.0

    let f = scene.Sortie
    if f.Role <> 0 then
        let models = scene.CustomsBatches.Value
        InstanceBatch.clear models.Bomber
        InstanceBatch.clear models.Torpedoes
        let own = f.Role = CapitalFlight.Bomber
        if (own && scene.World.Player.Alive && scene.Camera.Mode = Chase) || (not own && not scene.Blockade.Lifted) then
            let p = if own then playerPosition else CapitalFlight.allyPosition f
            let q = if own then playerRotation else Quat.lookRotation (CapitalFlight.position-p) Vec3.up
            let flash = if own then scene.World.Player.HitFlash else 0.0
            let tint = 1.0 + flash*0.5
            InstanceBatch.push models.Bomber p q Vec3.one tint tint tint (flash*0.25)
            for i in 0 .. f.Ammo-1 do
                let rack = p + Quat.rotateVec3 q ShipHardpoints.bomberRails.[i]
                InstanceBatch.push models.Torpedoes rack q Vec3.one tint tint tint (flash*0.25)
            if not own then
                pushFlame scene p q ShipHardpoints.playerEngineLeft 1.65 0.30 0.17 0.58 1.0
                pushFlame scene p q ShipHardpoints.playerEngineRight 1.65 0.30 0.17 0.58 1.0
        if f.Flight > 0.0 && not scene.Blockade.Lifted then
            let q = Quat.lookRotation (CapitalFlight.position-f.Launch) Vec3.up
            let p = CapitalFlight.torpedoPosition f
            InstanceBatch.push models.Torpedoes p q Vec3.one 1.0 1.0 1.0 0.0
            let motor = Vec3(0.0,0.0,1.08)
            let travel = Vec3.distance f.Launch p
            let forward = Quat.forward q
            let burn = min 1.0 (max 0.0 ((travel-3.0)/6.0))
            if burn > 0.0 then
                pushFlame scene p q motor (4.2*burn) 0.31 1.45 0.51 0.10
                pushEngineHalo scene p q motor (1.9*burn) 1.05 0.39 0.065
                let nozzle = p-forward*1.08
                for i in 0 .. 9 do
                    let a = 4.6*float i
                    let b = min (travel-3.0) (a+4.6)
                    if b > a then
                        MissileVisuals.pushTrail scene.MissileTrailBatch scene.Camera.Position
                            (nozzle-forward*((a+b)*0.5)) (forward*(b-a)) 0.58 (1.0-a/46.0) 1.4 0.36 0.065
            let approach = max 0.0 (1.0 - Vec3.distance p CapitalFlight.position/110.0)
            if approach > 0.0 then
                InstanceBatch.push scene.GlowBatch (p+forward*1.2) scene.Camera.Rotation
                    (Vec3.one*(1.0+2.7*approach)) (2.1*approach) (0.53*approach) 0.08 1.0

let internal drawCustomsShadow (scene: Scene) =
    if scene.World.Customs.IsSome || scene.Sortie.Role <> 0 then
        let models = scene.CustomsBatches.Value
        match scene.World.Customs with
        | Some f ->
            let shutter = if f.Hits > 0 then models.Breach else models.Shutter
            Renderer.drawShadow scene.Renderer models.Cruiser
            Renderer.drawShadow scene.Renderer shutter
            Renderer.drawShadow scene.Renderer models.Battery
        | None -> ()
        if scene.Sortie.Role <> 0 then
            Renderer.drawShadow scene.Renderer models.Bomber
            Renderer.drawShadow scene.Renderer models.Torpedoes

let internal drawCustomsShips (scene: Scene) =
    if scene.World.Customs.IsSome || scene.Sortie.Role <> 0 then
        let models = scene.CustomsBatches.Value
        match scene.World.Customs with
        | Some f ->
            let shutter = if f.Hits > 0 then models.Breach else models.Shutter
            Renderer.draw scene.Renderer models.Cruiser
            Renderer.draw scene.Renderer shutter
            Renderer.draw scene.Renderer models.Battery
        | None -> ()
        if scene.Sortie.Role <> 0 then
            Renderer.draw scene.Renderer models.Bomber
            Renderer.draw scene.Renderer models.Torpedoes

/// The clear arrival corridor runs along world +Z. Light travels from the outer
/// pair toward the dock. Closed ports show a steady amber signal instead.
let internal pushApproachBuoys (scene: Scene) =
    InstanceBatch.clear scene.BuoyFrames
    InstanceBatch.clear scene.BuoyLenses
    let port = (currentSector scene).Outpost
    if Vec3.distanceSq scene.Camera.Position port.Position < 800.0 * 800.0 then
        let closed = dockBlocked scene
        let inner = port.DockRadius * 0.66
        let outer = port.ApproachRadius * 0.91
        for pair in 0 .. ApproachPairs-1 do
            let t = float pair / float (ApproachPairs-1)
            let depth = inner + t*(outer-inner)
            let width = 10.0 + 12.0*t
            let signal = 0.5 + 0.5*cos (scene.World.Time*2.55 + float pair*1.27)
            let intensity = 0.59 + 1.65*signal*signal*signal
            let r,g,b = if closed then 1.92,0.56,0.045 else 0.11*intensity,1.04*intensity,0.86*intensity
            for side in 0..1 do
                let x = if side = 0 then -width else width
                let p = port.Position + Vec3(x,-5.6,depth)
                InstanceBatch.push scene.BuoyFrames p Quat.identity Vec3.one 1.0 1.0 1.0 0.0
                InstanceBatch.push scene.BuoyLenses p Quat.identity Vec3.one r g b 1.0

/// Schiebt die Verfolgerkamera aus groesseren Asteroiden heraus. Camera.update
/// berechnet die Position jeden Frame neu, die Korrektur haeuft sich also nicht auf.
let internal keepCameraOutOfRock (scene: Scene) =
    let field = scene.World.Asteroids
    let a = field.Data
    let mutable p = scene.Camera.Position
    let mutable moved = false

    for i in 0 .. field.Count - 1 do
        let o = i * AsteroidField.Stride
        let radius = float a.[o + 6]

        if radius > 3.0 then
            // Das Mesh fuellt seine Huellkugel nicht ganz aus.
            let keepOut = radius * 0.92 + 0.6
            let dx = p.X - float a.[o]
            let dy = p.Y - float a.[o + 1]
            let dz = p.Z - float a.[o + 2]
            let distanceSq = dx * dx + dy * dy + dz * dz

            if distanceSq < keepOut * keepOut && distanceSq > 1e-6 then
                let push = keepOut / sqrt distanceSq
                p <- Vec3(float a.[o] + dx * push, float a.[o + 1] + dy * push, float a.[o + 2] + dz * push)
                moved <- true

    let port = (currentSector scene).Outpost.Position
    let portGap = p - port
    let portDistSq = Vec3.lengthSq portGap
    let portKeepOut = 34.0
    if portDistSq < portKeepOut * portKeepOut && portDistSq > 1e-6 then
        p <- port + portGap * (portKeepOut / sqrt portDistSq)
        moved <- true

    if moved then
        scene.Camera.Position <- p
