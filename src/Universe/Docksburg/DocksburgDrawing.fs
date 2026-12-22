module SpaceEngine.DocksburgDrawing

type private KeplerVisuals =
    { LaunchHull: InstanceBatch
      HellingZug: InstanceBatch
      Morgenstern: InstanceBatch
      Unit00: InstanceBatch
      EichkursHoop: InstanceBatch
      MagnetRing: InstanceBatch
      NullArch: InstanceBatch
      GateHelios: InstanceBatch
      GateDrift: InstanceBatch
      GateMorgen: InstanceBatch
      DrehstuhlRotor: InstanceBatch
      TugEscort: InstanceBatch
      BuildRib: InstanceBatch
      WaagschaleBeam: InstanceBatch
      DruckprobeShutter: InstanceBatch
      TargetDisc: InstanceBatch }

let mutable private keplerVisuals : KeplerVisuals option = None

let private getKeplerVisuals (renderer: Renderer) =
    match keplerVisuals with
    | Some v -> v
    | None ->
        let make mesh cap = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap Opaque
        let v =
            { LaunchHull = make (KeplerSites.launchHullMesh ()) 1
              HellingZug = make (KeplerSites.hellingZugMesh ()) 1
              Morgenstern = make (KeplerSites.morgensternMesh ()) 1
              Unit00 = make (KeplerSites.unit00Mesh ()) 1
              EichkursHoop = make (KeplerSites.hoopMesh 70. 4.2 (MeshColor.rgb 0.16 0.90 0.56) (MeshColor.rgb 0.92 0.98 1.0)) 1
              MagnetRing = make (KeplerSites.hoopMesh 26. 2.6 (MeshColor.rgb 0.12 0.86 1.0) (MeshColor.metal 0.70 0.50 0.19)) 3
              NullArch = make (KeplerSites.nullArchMesh ()) 7
              GateHelios = make (KeplerSites.gateFrameMesh (MeshColor.metal 0.54 0.22 0.10) (MeshColor.rgb 1.0 0.52 0.14)) 1
              GateDrift = make (KeplerSites.gateFrameMesh (MeshColor.rgb 0.10 0.42 0.42) (MeshColor.rgb 0.12 0.94 0.96)) 1
              GateMorgen = make (KeplerSites.gateFrameMesh (MeshColor.rgb 0.80 0.79 0.74) (MeshColor.rgb 0.95 0.82 0.48)) 1
              DrehstuhlRotor = make (KeplerSites.drehstuhlRotorMesh ()) 1
              TugEscort = make (KeplerSites.tugEscortMesh ()) 4
              BuildRib = make (KeplerSites.buildRibMesh ()) 6
              WaagschaleBeam = make (KeplerSites.waagschaleBeamMesh ()) 1
              DruckprobeShutter = make (KeplerSites.druckprobeShutterMesh ()) 2
              TargetDisc = make (KeplerSites.targetDiscMesh ()) 5 }
        keplerVisuals <- Some v
        v

let internal draw (renderer: Renderer) t position (secDef: SectorDef) visible =
    let kv = getKeplerVisuals renderer

    let pushOne b (pos: Vec3) (rot: Quat) =
        InstanceBatch.clear b
        InstanceBatch.push b pos rot Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer b
    // 1. Stapellauf-Rumpf (260 m)
    match KeplerCycle.launchHullPos t with
    | Some (hp, _, _) when visible hp 260. -> pushOne kv.LaunchHull hp Quat.identity
    | _ -> ()
    // 2. Helling-Zug »Langer Kerl« (380 m Rumpfsektion mit offenem Mittelspalt)
    let hPos, hRot = KeplerCycle.hellingZugPose t
    if visible hPos 280. then pushOne kv.HellingZug hPos hRot
    // 3. Schub-Boje »Morgenstern« (lose schiebbar oder dauerhaft an Margas Bug!)
    if visible KeplerRules.MorgensternPos 60. then
        let mRot =
            if KeplerRules.hasFlag KeplerRules.BitMorgenstern then Quat.identity
            else Quat.fromAxisAngle Vec3.up (t * 0.45)
        pushOne kv.Morgenstern KeplerRules.MorgensternPos mRot
    // 4. UNIT-00 (schaut bei Begleitung auf das nächste unentdeckte Ziel!)
    let uPos = KeplerRules.unit00GuidePos t
    if visible uPos 45. then
        let uRot =
            match KeplerRules.unit00Target position with
            | Some tgt -> Quat.lookRotation (tgt - uPos) Vec3.up
            | None -> Quat.fromAxisAngle Vec3.up (t * 0.35)
        pushOne kv.Unit00 uPos uRot
    // 5. Schlepper-Eichkurs: echter 140-m-Durchflugring
    let hoopOpt =
        if KeplerRules.EichkursActive && KeplerRules.EichkursRing < KeplerLayout.eichkursRings.Length then
            Some KeplerLayout.eichkursRings.[KeplerRules.EichkursRing]
        elif KeplerCycle.phase t = KeplerPhase.Schweissfenster then
            Some KeplerLayout.eichkursRings.[0]
        else None
    match hoopOpt with
    | Some hp when visible hp 110. -> pushOne kv.EichkursHoop hp (Quat.fromAxisAngle Vec3.unitZ (t * 0.4))
    | _ -> ()
    // 6. Schrott-Karussell: 3 rotierende Magnet-Fangringe
    InstanceBatch.clear kv.MagnetRing
    let mRings = KeplerCycle.karussellRings t
    for i in 0..mRings.Length - 1 do
        if visible mRings.[i] 60. then
            InstanceBatch.push kv.MagnetRing mRings.[i] (Quat.fromAxisAngle Vec3.up (t * 1.1 + float i)) Vec3.one 1. 1. 1. 0.
    if kv.MagnetRing.Count > 0 then Renderer.draw renderer kv.MagnetRing
    // 7. 6 weitere monumentale 00-AE-Bögen entlang der Null-Achse (ohne Kollisionsblockade!)
    InstanceBatch.clear kv.NullArch
    for i in 0..KeplerLayout.nullAchseArches.Length - 1 do
        let ap = KeplerLayout.nullAchseArches.[i]
        if i <> 3 && visible ap 260. then
            InstanceBatch.push kv.NullArch ap Quat.identity Vec3.one 1. 1. 1. 0.
    if kv.NullArch.Count > 0 then Renderer.draw renderer kv.NullArch
    // 8. Drei Charakter-Rahmen für die Option-B-Tore

    if secDef.Gates.Length >= 3 then
        let drawGateArch b (g: JumpGate) =
            let rot = Universe.gateRotation secDef g
            if visible g.Position 220. then pushOne b (g.Position - Quat.rotateVec3 rot (Vec3(0., 0., -38.))) rot
        drawGateArch kv.GateHelios secDef.Gates.[0]
        drawGateArch kv.GateDrift secDef.Gates.[1]
        drawGateArch kv.GateMorgen secDef.Gates.[2]
    // 9. Drehstuhl 02: aktiv rotierender Innen-Rotor (verlangsamt sich ruhig nach Verriegelung!)
    if visible KeplerLayout.drehstuhl 185. then
        let spinRate = if KeplerRules.hasFlag KeplerRules.BitDrehstuhl then 0.18 else 1.35
        pushOne kv.DrehstuhlRotor KeplerLayout.drehstuhl (Quat.fromAxisAngle Vec3.unitZ (t * spinRate))
    // 10. Begleitschlepper an Stapellauf-Rumpf & Helling-Zug (sichtbare Schlepper-Arbeit!)
    InstanceBatch.clear kv.TugEscort
    match KeplerCycle.launchHullPos t with
    | Some (hp, _, _) when visible hp 300. ->
        for sx in [ -56.; 56. ] do
            InstanceBatch.push kv.TugEscort (hp + Vec3(sx, 12., -65.)) Quat.identity Vec3.one 1. 1. 1. 0.
    | _ -> ()
    if visible hPos 300. then
        let side = Quat.rotateVec3 hRot (Vec3(58., 0., -155.))
        InstanceBatch.push kv.TugEscort (hPos + side) hRot Vec3.one 1. 1. 1. 0.
        InstanceBatch.push kv.TugEscort (hPos - side) hRot Vec3.one 1. 1. 1. 0.
    if kv.TugEscort.Count > 0 then Renderer.draw renderer kv.TugEscort
    // 11. R11-Ausbaurippen an Kiellegung 0412 (2 Rippen je fertiger Baustufe 1..3!)
    let stage0412 = KeplerCycle.BuildStage
    if stage0412 > 0 && visible KeplerLayout.k0412 220. then
        InstanceBatch.clear kv.BuildRib
        let ribCount = min 6 (stage0412 * 2)
        for i in 0 .. ribCount - 1 do
            let dz = (float i - 2.5) * 34.0
            InstanceBatch.push kv.BuildRib (KeplerLayout.k0412 + Vec3(0., 0., dz)) (Quat.fromAxisAngle Vec3.up 0.9) Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer kv.BuildRib
    // 12. Schwerkraft-Pendel »Waagschale 07«: 340 m live schwingender Messingbalken!
    if visible KeplerLayout.waagschale07 260. then
        let wAng = KeplerCycle.waagschaleAngle (KeplerRules.hasFlag KeplerRules.BitWaagschale) t
        pushOne kv.WaagschaleBeam (KeplerLayout.waagschale07 + Vec3(0., 52., 0.)) (Quat.fromAxisAngle Vec3.unitZ wAng)
    // 13. Hüllen-Kammer »Druckprobe 11«: zwei bewegte Sektions-Schotten (gleiten auf & zu!)
    if visible KeplerLayout.druckprobe11 240. then
        let dState = KeplerCycle.druckprobeState (KeplerRules.hasWunder KeplerRules.WunderDruckprobe) t
        let openShift = if dState = 0 then 64.0 elif dState = 1 then 34.0 + 4.0 * sin (t * 28.0) else 0.0
        InstanceBatch.clear kv.DruckprobeShutter
        InstanceBatch.push kv.DruckprobeShutter (KeplerLayout.druckprobe11 + Vec3(openShift, 0., -152.)) Quat.identity Vec3.one 1. 1. 1. 0.
        InstanceBatch.push kv.DruckprobeShutter (KeplerLayout.druckprobe11 + Vec3(-openShift, 0., 152.)) Quat.identity Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer kv.DruckprobeShutter
    // 14. Schießstand »Blindgänger 04«: 5 kreisende gepanzerte Schießscheiben!
    if visible KeplerLayout.blindgaenger04 400. then
        InstanceBatch.clear kv.TargetDisc
        let discs = KeplerCycle.blindgaengerTargets t
        for i in 0..4 do
            let isHit = (KeplerRules.RangeHits &&& (1 <<< i)) <> 0
            let rot = if isHit then Quat.fromAxisAngle Vec3.unitX (System.Math.PI * 0.5) else Quat.fromAxisAngle Vec3.up (t * 0.8 + float i)
            InstanceBatch.push kv.TargetDisc discs.[i] rot Vec3.one 1. 1. 1. 0.
        Renderer.draw renderer kv.TargetDisc
