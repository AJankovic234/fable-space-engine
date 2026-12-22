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
let private rainLayers = 4

// Die Schauer kühlen das direkte Licht ab. Der Ton wechselt kontinuierlich
// und leitet sich immer aus der Sektorfarbe ab, unabhängig von der Bildrate.
let internal cloudCover t =
    let ramp x =
        let u = max 0. (min 1. x)
        u*u*(3. - 2.*u)
    if MuensterwallCycle.isLandregen t then 1.
    elif MuensterwallCycle.isAltweibersommer t then 0.
    else
        let p = MuensterwallCycle.localTime t
        ramp ((p-65.)/40.) * (1. - ramp ((p-172.)/12.))

let internal light (lights: Lights) t =
    let atmo = Universe.sectors.[MuensterwallLayout.sector].Atmosphere
    let d = atmo.SunDir
    let color = Vec3.lerp atmo.SunColor (Vec3(0.52, 0.64, 0.79)) (cloudCover t)
    Lights.setSun lights d.X d.Y d.Z color.X color.Y color.Z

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
              ShowerCurtain = make (MuensterwallSites.showerCurtainMesh ()) (3*rainLayers) Additive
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
    let cover = cloudCover t
    if cover > 0. then
        InstanceBatch.clear mv.ShowerCurtain
        for i in 0 .. 2 do
            let fp = MuensterwallCycle.showerFrontPos i t
            if visible fp 1250. then
                // Ebenen versetzt ein- und ausblenden, damit keine sichtbare
                // Kante zurückspringt. Alle drei Fronten nutzen dasselbe Mesh.
                for j in 0 .. rainLayers - 1 do
                    let u = (t / 5.2 + float j / float rainLayers) % 1.
                    let fade = sin (System.Math.PI * u)
                    let intensity = 0.78 * cover * fade * fade
                    let offset = Vec3(36.*u, 540.*(0.5-u), 0.)
                    let rot = Quat.fromAxisAngle Vec3.up (float i * 0.65 + float j * 0.19)
                    InstanceBatch.push mv.ShowerCurtain (fp+offset) rot Vec3.one intensity intensity intensity 1.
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
    if (MuensterwallCycle.phase t = WeatherPhase.KlareStunde || MuensterwallCycle.isAltweibersommer t) && visible MuensterwallLayout.sendfeld 320. then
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
