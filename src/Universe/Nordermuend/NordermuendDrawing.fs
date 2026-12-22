module SpaceEngine.NordermuendDrawing

type private NordermuendVisuals =
    { FloodDoor: InstanceBatch
      GantryCrane: InstanceBatch
      Container: InstanceBatch
      BarrierGate: InstanceBatch
      SurgeWave: InstanceBatch
      LockLeaf: InstanceBatch
      PilotLead: InstanceBatch
      ConvoyBarge: InstanceBatch
      DunklesLot: InstanceBatch
      ClockHand: InstanceBatch }

let mutable private nordermuendVisuals : NordermuendVisuals option = None

let private getNordermuendVisuals (renderer: Renderer) =
    match nordermuendVisuals with
    | Some v -> v
    | None ->
        let make (mesh: MeshData) cap blend =
            let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap blend
            if blend = Opaque then
                b.Material <- -3.0
                b.Shininess <- 86.0
                b.Specular <- 0.62
            b
        let v =
            { FloodDoor = make (NordermuendSites.floodDoorMesh ()) 2 Opaque
              GantryCrane = make (NordermuendSites.gantryCraneMesh ()) 6 Opaque
              Container = make (NordermuendSites.containerMesh ()) 6 Opaque
              BarrierGate = make (NordermuendSites.barrierGateMesh ()) 6 Opaque
              SurgeWave = make (NordermuendSites.surgeWaveMesh ()) 1 Additive
              LockLeaf = make (NordermuendSites.lockLeafMesh ()) 4 Opaque
              PilotLead = make (NordermuendSites.pilotLeadMesh ()) 1 Opaque
              ConvoyBarge = make (NordermuendSites.convoyBargeMesh ()) 2 Opaque
              DunklesLot = make (NordermuendSites.dunklesLotMesh ()) 1 Opaque
              ClockHand = make (NordermuendSites.clockHandMesh ()) 4 Opaque }
        nordermuendVisuals <- Some v
        v

let internal draw (renderer: Renderer) t viewer hazeFar frustum =
    let nv = getNordermuendVisuals renderer

    let visible p r =
        Vec3.distanceSq viewer p < (hazeFar + r) * (hazeFar + r)
        && Frustum.intersectsSphere frustum p.X p.Y p.Z r
    // 1. Fluttore Speicherblock IV (schieben bei Ebbe/Stauwasser/Nippzeit auseinander)
    if visible NordermuendLayout.speicherIV 280. then
        let openShift = 42.0 * NordermuendCycle.floodDoorFactor t
        InstanceBatch.clear nv.FloodDoor
        InstanceBatch.push nv.FloodDoor (NordermuendLayout.speicherIV + Vec3(-42. - openShift, -18., 165.)) Quat.identity Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.FloodDoor (NordermuendLayout.speicherIV + Vec3(42. + openShift, -18., 165.)) Quat.identity Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer nv.FloodDoor
    // 2. Portalkräne + angehängte Container am Containerterminal Reiherstieg
    if visible NordermuendLayout.reiherstieg 420. then
        InstanceBatch.clear nv.GantryCrane
        InstanceBatch.clear nv.Container
        for i in 0 .. 5 do
            let cx = NordermuendLayout.craneX i + NordermuendCycle.craneOffset i t
            let basePos = NordermuendLayout.reiherstieg + Vec3(cx, 12., 0.)
            InstanceBatch.push nv.GantryCrane basePos Quat.identity Vec3.one 1. 1. 1. 0.
            let hoistY = NordermuendCycle.craneHoist i t
            InstanceBatch.push nv.Container (basePos + Vec3(0., hoistY, 82.)) Quat.identity Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer nv.GantryCrane
        Renderer.draw renderer nv.Container
    // 3. Sperrwerk »Sturmflut«: 6 rotierende Sektortore + Wellenfront
    if visible NordermuendLayout.sperrwerk 760. then
        let ang = NordermuendCycle.barrierAngle t
        let gateRot = Quat.fromAxisAngle Vec3.unitX ang
        InstanceBatch.clear nv.BarrierGate
        for i in 0 .. 5 do
            InstanceBatch.push nv.BarrierGate (NordermuendLayout.sperrwerkPier i + Vec3(0., -16., 0.)) gateRot Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer nv.BarrierGate
        let isWarn, isHit, wavePos = NordermuendCycle.surgeWave t
        if isWarn || isHit then
            InstanceBatch.clear nv.SurgeWave
            let alpha = if isHit then 0.92 else 0.35 + 0.25 * abs (sin (t * 8.0))
            InstanceBatch.push nv.SurgeWave wavePos Quat.identity Vec3.one alpha alpha alpha alpha
            Renderer.draw renderer nv.SurgeWave
    // 4. Kammerschleuse »Osttor«: 4 Flügeltore
    if visible NordermuendLayout.schleuse 240. then
        let southOpen = if NordermuendRules.LockStage = 0 then 0.72 else 0.0
        let northOpen = if NordermuendRules.LockStage >= 2 then 0.72 else 0.0
        InstanceBatch.clear nv.LockLeaf
        InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(-20., 0., 84.)) (Quat.fromAxisAngle Vec3.up (-southOpen)) Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(20., 0., 84.)) (Quat.fromAxisAngle Vec3.up southOpen) Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(-20., 0., -84.)) (Quat.fromAxisAngle Vec3.up northOpen) Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.LockLeaf (NordermuendLayout.schleuse + Vec3(20., 0., -84.)) (Quat.fromAxisAngle Vec3.up (-northOpen)) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer nv.LockLeaf
    // 5. Lotsenverband »Norderstrom«: Lotsenboot + 2 Schuten
    let cp, crot, cfwd = NordermuendCycle.convoyPose t
    if visible cp 340. then
        InstanceBatch.clear nv.PilotLead
        InstanceBatch.clear nv.ConvoyBarge
        InstanceBatch.push nv.PilotLead cp crot Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.ConvoyBarge (cp - cfwd * 96.) crot Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.ConvoyBarge (cp - cfwd * 224.) crot Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer nv.PilotLead
        Renderer.draw renderer nv.ConvoyBarge
    // 6. Dunkles Lot (nur im Ausreißer-Ebbe-Fenster)
    if NordermuendCycle.dunklesLotActive t then
        let lp = NordermuendCycle.dunklesLotPos t
        if visible lp 80. then
            InstanceBatch.clear nv.DunklesLot
            InstanceBatch.push nv.DunklesLot lp (Quat.fromAxisAngle Vec3.up (t * 0.35)) Vec3.one 1. 1. 1. 0.
            Renderer.draw renderer nv.DunklesLot
    // 7. Uhrzeiger auf Turm »Nordmark« (4 Zifferblätter, synchron zum Gezeitentakt)
    if visible NordermuendLayout.nordmark 280. then
        let clockAng = -(NordermuendCycle.localTime t / NordermuendCycle.Period) * 2.0 * System.Math.PI
        InstanceBatch.clear nv.ClockHand
        InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(0., 82., 46.8)) (Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(0., 82., -46.8)) (Quat.fromAxisAngle Vec3.up System.Math.PI * Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(46.8, 82., 0.)) (Quat.fromAxisAngle Vec3.up (System.Math.PI * 0.5) * Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
        InstanceBatch.push nv.ClockHand (NordermuendLayout.nordmark + Vec3(-46.8, 82., 0.)) (Quat.fromAxisAngle Vec3.up (-System.Math.PI * 0.5) * Quat.fromAxisAngle Vec3.unitZ clockAng) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer nv.ClockHand
