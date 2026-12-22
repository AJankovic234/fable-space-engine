module SpaceEngine.MuensterwallDrawing

type private MuensterwallVisuals =
    { Astrolabe: InstanceBatch
      GelaeutRing: InstanceBatch
      ShowerCurtain: InstanceBatch
      WestfaliaLead: InstanceBatch
      WestfaliaFerry: InstanceBatch
      SailProbe: InstanceBatch
      FairBarge: InstanceBatch
      ArchivePod: InstanceBatch }

let mutable private muensterwallVisuals : MuensterwallVisuals option = None

let private getMuensterwallVisuals (renderer: Renderer) =
    match muensterwallVisuals with
    | Some v -> v
    | None ->
        let make (mesh: MeshData) cap blend =
            let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap blend
            if blend = Opaque then
                b.Material <- -3.0
                b.Shininess <- 44.0
                b.Specular <- 0.30
            b
        let v =
            { Astrolabe = make (MuensterwallSites.astrolabeMesh ()) 1 Opaque
              GelaeutRing = make (MuensterwallSites.gelaeutRingMesh ()) 1 Additive
              ShowerCurtain = make (MuensterwallSites.showerCurtainMesh ()) 3 Additive
              WestfaliaLead = make (MuensterwallSites.westfaliaLeadMesh ()) 1 Opaque
              WestfaliaFerry = make (MuensterwallSites.westfaliaFerryMesh ()) 2 Opaque
              SailProbe = make (MuensterwallSites.sailProbeMesh ()) 3 Opaque
              FairBarge = make (MuensterwallSites.fairBargeMesh ()) 3 Opaque
              ArchivePod = make (MuensterwallSites.archivePodMesh ()) 1 Opaque }
        muensterwallVisuals <- Some v
        v

let internal draw (renderer: Renderer) t viewer hazeFar frustum =
    let mv = getMuensterwallVisuals renderer

    let visible p r =
        Vec3.distanceSq viewer p < (hazeFar + r) * (hazeFar + r)
        && Frustum.intersectsSphere frustum p.X p.Y p.Z r
    // 1. 3D-Astrolabium-Scheibe am Stiftsturm »Uhrwerk« (synchron zum 210-s-Takt)
    if visible MuensterwallLayout.uhrwerk 240. then
        let astroAng = (MuensterwallCycle.localTime t / MuensterwallCycle.Period) * 2.0 * System.Math.PI
        InstanceBatch.clear mv.Astrolabe
        InstanceBatch.push mv.Astrolabe (MuensterwallLayout.uhrwerk + Vec3(0., 102., 48.)) (Quat.fromAxisAngle Vec3.unitZ astroAng) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer mv.Astrolabe
    // 2. Wachsender Resonanzring beim Geläut
    let ringR = MuensterwallCycle.gelaeutRingRadius t
    if ringR > 0.0 then
        InstanceBatch.clear mv.GelaeutRing
        let alpha = max 0.0 (1.0 - (ringR - 120.0) / 5680.0) * 0.85
        InstanceBatch.push mv.GelaeutRing (MuensterwallLayout.uhrwerk + Vec3(0., 102., 0.)) Quat.identity (Vec3(ringR, 1.0, ringR)) alpha alpha alpha alpha
        Renderer.draw renderer mv.GelaeutRing
    // 3. Ziehende vertikale Silikat-Schauer-Vorhänge
    let ph = MuensterwallCycle.phase t
    if not (MuensterwallCycle.isAltweibersommer t) && (MuensterwallCycle.isLandregen t || ph = WeatherPhase.Aufzug || ph = WeatherPhase.Schauer) then
        InstanceBatch.clear mv.ShowerCurtain
        let rainA = if MuensterwallCycle.isLandregen t then 0.55 elif ph = WeatherPhase.Schauer then 0.42 else 0.20
        for i in 0 .. 2 do
            let fp = MuensterwallCycle.showerFrontPos i t
            if visible fp 600. then
                InstanceBatch.push mv.ShowerCurtain fp (Quat.fromAxisAngle Vec3.up (float i * 0.65)) Vec3.one rainA rainA rainA rainA
        Renderer.draw renderer mv.ShowerCurtain
    // 4. Schlichter-Konvoi »Westfalia« + 2 Begleit-Barkassen
    let wp, wrot, wfwd = MuensterwallCycle.westfaliaPose t
    if visible wp 320. then
        InstanceBatch.clear mv.WestfaliaLead
        InstanceBatch.clear mv.WestfaliaFerry
        InstanceBatch.push mv.WestfaliaLead wp wrot Vec3.one 1. 1. 1. 0.
        InstanceBatch.push mv.WestfaliaFerry (wp - wfwd * 82. + Vec3(36., -6., 0.)) wrot Vec3.one 1. 1. 1. 0.
        InstanceBatch.push mv.WestfaliaFerry (wp - wfwd * 82. - Vec3(36., 6., 0.)) wrot Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer mv.WestfaliaLead
        Renderer.draw renderer mv.WestfaliaFerry
    // 5. Autonome Segel-Sonden auf dem Rückhaltebecken »Aasee«
    if visible MuensterwallLayout.aasee 580. then
        InstanceBatch.clear mv.SailProbe
        for i in 0 .. 2 do
            let sp, srot = MuensterwallLayout.aaseeProbePose i t
            InstanceBatch.push mv.SailProbe sp srot Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer mv.SailProbe
    // 6. Wechselnde Wander-Händlerbarkassen auf dem Schlossplatz (Klare Stunde)
    if (ph = WeatherPhase.KlareStunde || MuensterwallCycle.isAltweibersommer t) && visible MuensterwallLayout.sendfeld 320. then
        InstanceBatch.clear mv.FairBarge
        for i in 0 .. 2 do
            let bx = float (i - 1) * 95.
            InstanceBatch.push mv.FairBarge (MuensterwallLayout.sendfeld + Vec3(bx, 10. + sin (t * 0.5 + float i) * 3.0, 0.)) (Quat.fromAxisAngle Vec3.up (0.4 * float i)) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer mv.FairBarge
    // 7. Archiv-Kapsel bei »Stummes Geläut«
    if MuensterwallCycle.silentPodActive t then
        let pp = MuensterwallCycle.silentPodPos t
        if visible pp 80. then
            InstanceBatch.clear mv.ArchivePod
            InstanceBatch.push mv.ArchivePod pp (Quat.fromAxisAngle Vec3.up (t * 0.4)) Vec3.one 1. 1. 1. 0.
            Renderer.draw renderer mv.ArchivePod
