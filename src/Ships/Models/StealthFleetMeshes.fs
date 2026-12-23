namespace SpaceEngine

open System

/// Großkampfschiffe, Kreuzer, Fregatten und Korvetten der Geheimflotte »Die Unbekannten«.
/// Maße in Metern, Bug -Z, oben +Y, rechts +X.
[<RequireQualifiedAccess>]
module StealthFleetMeshes =
    open StealthLivery
    let private v x y z = Vec3(x, y, z)
    let private sides = StealthWingMeshes.sides
    let private pair x y z = StealthWingMeshes.pair x y z
    let private engines x y z r = pair x y z |> Array.map (fun p -> p, r)
    let private beam = ProceduralMeshes.beam
    let private octBeam = NoxWingMeshes.octBeam
    let private stealthHull = StealthWingMeshes.stealthHull
    let private stealthHullWith = StealthWingMeshes.stealthHullWith
    let private hullArmorGrid = StealthWingMeshes.hullArmorGrid
    let private stealthEmitterPod = StealthWingMeshes.stealthEmitterPod
    let private plasmaBlister = StealthWingMeshes.plasmaBlister
    let private rcsQuad = StealthWingMeshes.rcsQuad
    let private stealthVentGrille = StealthWingMeshes.stealthVentGrille
    let private stealthAirlock = StealthWingMeshes.stealthAirlock
    let private conduitSpine = StealthWingMeshes.conduitSpine
    let private ecmBladeCluster = StealthWingMeshes.ecmBladeCluster
    let private curvedWing = StealthWingMeshes.curvedWing
    let private wingPlate = StealthWingMeshes.wingPlate
    let private stealthFin = StealthWingMeshes.stealthFin
    let private louverBay = StealthWingMeshes.louverBay
    let private stealthDrive = StealthWingMeshes.stealthDrive
    let private stealthLamp = StealthWingMeshes.stealthLamp
    let private stealthCanopy = StealthWingMeshes.stealthCanopy
    let private cockpitGlow = StealthWingMeshes.cockpitGlow
    let private cylNacelle = StealthWingMeshes.cylNacelle
    let private sensorMast = StealthWingMeshes.sensorMast
    let private lightSeam = StealthWingMeshes.lightSeam
    let private wingLine = StealthWingMeshes.wingLine

    let private finish (smooth: SmoothTracker) (b: MeshBuilder) (drives: (Vec3 * float)[]) (lamps: Vec3[]) lampSize =
        for p, r in drives do stealthDrive smooth b p r
        for p in lamps do stealthLamp b p lampSize
        NoxWingMeshes.smoothMesh smooth (b.Build())

    /// Flacher gepanzerter Brücken-/Visierschlitz mit Eisblau-/Cyan-Konsolenband.
    let private bridgeVisor (smooth: SmoothTracker) (b: MeshBuilder) x y z halfW halfH length =
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib x (z - length * 0.50) (halfW * 0.72) (y - halfH * 0.35) (y + halfH * 0.45)
               rib x (z - length * 0.10) halfW (y - halfH * 0.40) (y + halfH)
               rib x (z + length * 0.35) (halfW * 0.94) (y - halfH * 0.30) (y + halfH * 0.92)
               rib x (z + length * 0.50) (halfW * 0.68) (y - halfH * 0.15) (y + halfH * 0.45) |]
            (max 0.08 (halfH * 0.08))
        // Gepanzerter Unterbau und fünf einzeln gefasste Sichtschlitze an
        // der Vorderkante. Die Lichter sitzen vor der opaken Rauchglasfläche.
        let p dx h dz = v (x+dx*halfW) (y+h*halfH) (z+dz*length)
        let baseAt dz w = rib x (z+dz*length) (w*halfW) (y-1.6*halfH) (y-0.18*halfH)
        AetherTrafficMeshes.shell b [|baseAt -0.61 0.71; baseAt -0.08 1.14; baseAt 0.55 0.85|]
                                  gunmetal cobalt carbon seam
        b.Box(p 0. 0.09 -0.503,v (0.58*halfW) (0.21*halfH) (0.018*length),obsidian)
        for i in -2..2 do
            let dx = float i*0.222
            b.Box(p dx 0.09 -0.524,v (0.096*halfW) (0.086*halfH) (0.008*length),if i=0 then iceBlue else cyanDim)
        for s in sides do
            beam b (p (s*0.69) 0.16 -0.5) (p (s*0.99) 0.38 -0.1) (halfH*0.115) titanium
            beam b (p (s*0.98) 0.38 -0.1) (p (s*0.94) 0.34 0.3) (halfH*0.085) cyanDim

    let private deckPlate (b: MeshBuilder) x y z0 z1 w0 w1 thick col =
        let pts = [| v (x - w0) y z0; v (x + w0) y z0; v (x + w1) y z1; v (x - w1) y z1 |]
        let lower = pts |> Array.map (fun q -> v (x+(q.X-x)*0.82) (y-thick*4.5) q.Z)
        b.Loft([|lower;pts|],true,false,carbon)
        ProceduralMeshes.armorPanel b pts Vec3.unitY thick col seam

    // Keilförmige Sockel für Einbauten auf der abfallenden Rumpfschulter.
    let private fairing (b: MeshBuilder) x y z width length =
        let at t w h = ProceduralMeshes.hullSection x (z+length*t) (width*w) (y-2.2*width) (y+h*width)
        AetherTrafficMeshes.shell b [|at -1. 0.25 -1.2;at -0.5 0.96 0.;at 0.5 1. 0.;at 1. 0.54 -0.86|]
                                  carbon cobalt obsidian seam
        for side in sides do
            let p t = v (x+side*width*0.68) y (z+t*length)
            beam b (p -0.45) (p 0.46) (0.055*width) gunmetal

    // Eingelassene Energielanze. Die Flanken tragen eine durchgehende,
    // schmale Lichtfuge und einzeln eingefasste Induktionssegmente.
    let private lance (b: MeshBuilder) x z0 z1 y0 y1 width =
        let p dx h t = v (x+width*dx) (y0+t*(y1-y0)+h*width) (z0+t*(z1-z0))
        let bed t w =
            [|p -w 0. t;p w 0. t;p (w*0.78) -1.05 t;p (-w*0.78) -1.05 t|]
        b.Loft([|bed 0. 0.42;bed 0.18 0.85;bed 0.82 1.;bed 1. 0.72|],true,true,obsidian)
        beam b (p 0. 0.01 0.025) (p 0. 0.01 0.98) (width*0.072) cyan
        for s in sides do
            let rail dx h t = p (s*dx) h t
            beam b (rail 0.31 0.02 0.05) (rail 0.31 0.02 0.97) (width*0.08) titanium
            for i in 0..4 do
                let t = 0.16+float i*0.16
                let corners = [|rail 0.38 0. t;rail 0.86 0. (t+0.042)
                                rail 0.86 0. (t+0.15);rail 0.38 0. (t+0.122)|]
                ProceduralMeshes.armorPanel b corners Vec3.unitY (width*0.21) (if i=0 then cobaltTrim else gunmetal) seam
                beam b (rail 0.41 0.23 (t+0.032)) (rail 0.8 0.23 (t+0.067)) (width*0.03) cyanDim

    // =========================================================================
    //  1. SCHATTEN-KORVETTE »VOID« (46 m, z ∈ [-23.0, +23.0])
    // =========================================================================
    let voidDrives = Array.concat [ engines 9.6 0.3 21.8 2.85; engines 3.2 0.1 23.0 1.65 ]
    let voidLights = pair 15.8 -0.35 12.0

    let voidCorvette () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let hullProf =
            [| -23.0, 0.9, -1.2, -0.1
               -18.5, 4.2, -2.8, 2.2
               -11.0, 6.8, -3.8, 4.2
               -1.0, 8.2, -4.4, 5.2
               11.0, 8.0, -4.2, 4.8
               19.5, 6.6, -3.4, 3.8
               21.3, 5.4, -2.8, 3.1 |]
        stealthHull b 0.0 hullProf carbon obsidian obsidian seam
        hullArmorGrid b 0.0 hullProf 0.42 1.0 3 false
        cockpitGlow b 0.0 2.6 -14.8 1.85
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -19.2 2.4 0.8 2.4
               rib 0.0 -14.2 4.2 1.8 4.6
               rib 0.0 -8.8 4.0 2.6 5.2
               rib 0.0 -4.8 2.8 3.2 4.9 |] 0.14
        deckPlate b 0.0 5.25 -4.0 16.5 3.6 2.8 0.35 slate
        deckPlate b 0.0 5.58 0.0 13.0 1.9 1.4 0.25 cobalt
        plasmaBlister smooth b 0.0 5.38 1.5 1.15
        stealthVentGrille b 0.0 5.8 13.7 1.95 2.6
        stealthAirlock b (v 0.0 5.52 -2.4) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 1.05
        ecmBladeCluster smooth b (v 0.0 4.13 18.0) 0.85
        stealthHull b 0.0
            [| -16.0, 1.4, -4.1, -3.0
               -4.0, 3.2, -5.0, -3.8
               12.0, 2.8, -4.8, -3.6
               19.0, 1.6, -3.6, -2.6 |]
            obsidian carbon seam seam
        for s in sides do
            louverBay b (v (s * 7.85) 0.2 -3.8) s 1.35 4.4 0.82 5 true
            let rootWing =
                [| 5.8, -5.0, 15.5, 0.2, 1.15
                   9.6, -1.5, 16.5, 0.25, 0.95 |]
            curvedWing b s rootWing carbon obsidian slate
            cylNacelle smooth b (s * 9.6) 0.3 2.0 21.8 3.55
            conduitSpine smooth b (v (s * 6.9) 2.4 2.5) (v (s * 6.9) 2.4 17.5) 0.22
            let tipWing =
                [| 11.4, 3.5, 16.5, 0.10, 0.80
                   14.2, 7.5, 15.2, -0.35, 0.42
                   16.2, 11.2, 14.6, -0.68, 0.22 |]
            curvedWing b s tipWing carbon obsidian slate
            wingPlate b s tipWing 0 0.24 0.66 0.12 0.86 0.06 cobalt
            wingLine b s tipWing 0 0.14 0.06 0.95 0.070 cyan
            wingLine b s tipWing 1 0.14 0.05 0.92 0.055 iceBlue
            stealthFin b (v (s * 5.2) 3.6 7.5) s 0.42 8.2 9.5 6.8 4.4 0.34 true
            b.Box(v (s * 15.7) -0.35 12.0, v 0.38 0.26 0.95, gunmetal)
            rcsQuad b (v (s * 6.4) -0.2 -12.0) s 1.55
            rcsQuad b (v (s * 12.4) 0.2 5.2) s 1.45
            octBeam smooth b (v (s * 2.2) -2.1 -15.0) (v (s * 2.2) -2.1 -21.2) 0.28 0.16 silverTrim
            b.Box(v (s * 2.2) -2.1 -21.25, v 0.14 0.14 0.14, cyanCore)
        finish smooth b voidDrives voidLights 0.32

    // =========================================================================
    //  2. AUFKLÄRUNGS-FREGATTE »REVENANT« (96 m, z ∈ [-48.0, +48.0])
    // =========================================================================
    let revenantDrives = Array.concat [ [| v 0.0 0.2 48.0, 3.6 |]; engines 7.8 0.0 46.4 2.6 ]
    let revenantLights = pair 19.6 0.1 26.5

    let revenant () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let hullProf =
            [| -44.0, 2.2, -1.8, 0.2
               -37.0, 5.8, -4.4, 3.4
               -24.0, 8.2, -6.2, 5.4
               -4.0, 9.6, -7.2, 6.2
               18.0, 10.4, -7.4, 6.4
               36.0, 9.2, -6.2, 5.4
               44.0, 7.6, -4.8, 4.4 |]
        stealthHull b 0.0 hullProf carbon obsidian obsidian seam
        hullArmorGrid b 0.0 hullProf 0.42 1.0 3 true
        cockpitGlow b 0.0 2.0 -39.0 2.2
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -42.4 3.4 0.6 2.8
               rib 0.0 -37.2 5.1 1.6 4.6
               rib 0.0 -30.5 4.6 2.8 5.4 |] 0.18
        stealthHull b 0.0
            [| -12.0, 4.2, 5.4, 8.8
               -2.0, 5.8, 5.4, 10.6
               14.0, 5.4, 5.2, 9.8
               28.0, 4.2, 4.6, 8.2 |]
            slate cobalt obsidian seam
        bridgeVisor smooth b 0.0 10.1 -6.5 4.4 1.6 7.5
        stealthEmitterPod smooth b (v 0.0 10.55 6.0) Vec3.unitY 1.35
        ecmBladeCluster smooth b (v 0.0 9.95 14.5) 1.85
        stealthVentGrille b 0.0 6.35 32.0 3.0 5.0
        stealthAirlock b (v 0.0 6.35 -21.0) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 1.55
        stealthHull b 0.0
            [| -34.0, 2.2, -6.0, -4.0
               -10.0, 4.4, -8.8, -6.2
               22.0, 4.0, -8.6, -6.0
               38.0, 2.4, -6.2, -4.4 |]
            obsidian carbon seam seam
        for s in sides do
            sensorMast smooth b (v (s * 2.4) -2.4 -37.5) (v (s * 2.0) -2.6 -48.0) 0.30 0.09
            b.Box(v (s * 2.0) -2.6 -47.95, v 0.14 0.14 0.20, tealGlow)
            louverBay b (v (s * 9.35) -1.2 -4.0) s 2.05 11.8 1.05 10 true
            louverBay b (v (s * 9.65) -1.2 14.5) s 1.75 5.4 0.92 5 false
            deckPlate b (s * 6.2) 5.95 -18.0 24.0 2.0 2.2 0.42 slate
            conduitSpine smooth b (v (s * 5.8) 6.5 -10.0) (v (s * 5.8) 6.5 22.0) 0.30
            fairing b (s*6.75) 3.92 -24. 1.94 5.
            stealthAirlock b (v (s * 8.68) 2.4 -24.0) (Vec3.unitX * s) (Vec3.unitZ * (-s)) Vec3.unitY 1.35
            let wing =
                [| 8.8, 12.0, 36.0, 0.0, 1.35
                   14.8, 21.0, 35.0, -0.2, 0.72
                   20.0, 29.0, 34.0, -0.5, 0.35 |]
            curvedWing b s wing carbon obsidian slate
            wingPlate b s wing 0 0.24 0.66 0.12 0.86 0.08 cobalt
            wingLine b s wing 0 0.14 0.06 0.95 0.110 cyan
            wingLine b s wing 1 0.14 0.05 0.92 0.085 iceBlue
            stealthFin b (v (s * 5.4) 5.2 16.0) s 0.28 16.5 17.5 14.0 6.2 0.48 true
            stealthFin b (v (s * 6.8) -3.4 24.0) s 0.65 -9.5 10.5 11.0 5.5 0.36 false
            b.Box(v (s * 19.5) 0.1 26.5, v 0.45 0.30 1.25, gunmetal)
            rcsQuad b (v (s * 7.8) 0.5 -27.0) s 1.8
            fairing b (s*4.8) 9.8 6. 2.25 6.6
            sensorMast smooth b (v (s * 4.8) 9.8 6.0) (v (s * 6.2) 14.6 9.5) 0.18 0.06
            for t in [0.36;0.55;0.74] do
                let center = v (s*(4.8+t*1.4)) (9.8+t*4.8) (6.+t*3.5)
                let arm = Vec3.unitZ*(2.1-t*1.45)
                beam b (center-arm) (center+arm) 0.098 titanium
                b.Box(center-arm,v 0.14 0.13 0.2,cyanDim)
            b.Box(v (s * 6.2) 14.7 9.5, v 0.14 0.14 0.14, tealGlow)
        finish smooth b revenantDrives revenantLights 0.34

    // =========================================================================
    //  3. TARN-ZERSTÖRER »NIGHTSHADE« (128 m, z ∈ [-64.0, +64.0])
    // =========================================================================
    let nightshadeDrives = Array.concat [ engines 12.2 0.2 62.9 4.4; engines 4.4 0.0 64.0 3.2 ]
    let nightshadeLights = pair 27.6 -0.2 42.0

    let nightshade () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let hullProf =
            [| -64.0, 1.2, -1.6, 0.2
               -46.0, 6.4, -4.6, 3.2
               -22.0, 12.8, -6.8, 6.2
               4.0, 16.8, -7.8, 7.6
               32.0, 17.8, -7.6, 7.4
               54.0, 15.8, -6.6, 6.4
               59.2, 13.8, -5.8, 5.4 |]
        stealthHullWith b 0.0 hullProf 0.38 1.04 carbon obsidian obsidian seam
        hullArmorGrid b 0.0 hullProf 0.38 1.04 4 true
        deckPlate b 0.0 3.8 -52.0 -22.0 1.8 6.8 0.48 slate
        deckPlate b 0.0 6.5 -26.0 10.0 6.2 10.6 0.56 cobalt
        deckPlate b 0.0 7.75 10.0 48.0 9.6 8.4 0.52 slate
        plasmaBlister smooth b 0.0 6.85 -22.0 2.05
        plasmaBlister smooth b 0.0 7.90 48.0 1.95
        stealthHull b 0.0
            [| -12.0, 5.4, 6.2, 10.6
               2.0, 8.6, 6.8, 13.8
               24.0, 8.8, 6.8, 14.2
               44.0, 6.6, 6.2, 11.4 |]
            slate cobalt obsidian seam
        bridgeVisor smooth b 0.0 12.9 -4.5 6.4 1.8 9.0
        stealthEmitterPod smooth b (v 0.0 14.25 18.0) Vec3.unitY 1.85
        ecmBladeCluster smooth b (v 0.0 14.05 9.0) 2.25
        stealthVentGrille b 0.0 13.95 31.0 3.4 5.6
        stealthHull b 0.0
            [| -48.0, 2.2, -5.8, -3.8
               -12.0, 7.2, -10.2, -6.8
               32.0, 6.8, -9.8, -6.6
               52.0, 4.4, -7.6, -5.2 |]
            obsidian carbon seam seam
        for s in sides do
            stealthHull b (s * 14.8)
                [| -24.0, 2.8, -4.4, 3.6
                   -12.0, 5.2, -5.4, 4.8
                   14.0, 5.4, -5.2, 4.8
                   28.0, 4.6, -4.4, 4.0 |]
                slate cobalt obsidian seam
            louverBay b (v (s * 19.65) -0.4 -6.0) s 2.65 9.2 1.38 8 true
            conduitSpine smooth b (v (s * 13.0) 4.95 -10.0) (v (s * 13.0) 4.95 24.0) 0.40
            b.Box(v (s * 14.8) -0.4 -24.15, v 2.0 1.4 0.35, seam)
            for h in [-1.12; -0.4; 0.32] do
                b.Box(v (s*14.8) h -24.56,v 1.78 0.13 0.11,if h= -0.4 then iceBlue else cyanDim)
            b.Box(v (s * 14.8) -0.4 -24.59, v 0.18 1.35 0.13, silverTrim)
            lance b (s*14.8) -20. 12. 4.54 4.93 1.9
            let wing =
                [| 15.8, 18.0, 54.0, -0.4, 1.85
                   23.0, 28.0, 52.0, -0.5, 1.05
                   28.0, 38.0, 49.0, -0.2, 0.45 |]
            curvedWing b s wing carbon obsidian slate
            wingPlate b s wing 0 0.24 0.66 0.14 0.86 0.10 cobalt
            wingLine b s wing 0 0.14 0.06 0.95 0.150 cyan
            wingLine b s wing 1 0.14 0.05 0.92 0.115 iceBlue
            stealthFin b (v (s * 9.8) 6.2 28.0) s 0.34 15.2 19.5 15.5 6.8 0.56 true
            stealthAirlock b (v (s * 11.4) 6.4 16.0) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 1.85
            b.Box(v (s * 27.4) -0.2 42.0, v 0.55 0.38 1.65, gunmetal)
            rcsQuad b (v (s * 11.2) 0.4 -31.0) s 2.2
            octBeam smooth b (v (s * 2.8) -2.2 -38.0) (v (s * 2.2) -1.8 -56.0) 0.42 0.22 silverTrim
            b.Box(v (s * 2.2) -1.8 -56.1, v 0.20 0.20 0.22, cyanCore)
        finish smooth b nightshadeDrives nightshadeLights 0.34

    // =========================================================================
    //  4. SCHWERER SCHATTENKREUZER »SPECTRE« (190 m, z ∈ [-95.0, +95.0])
    // =========================================================================
    let spectreDrives = Array.concat [ engines 30.0 1.0 93.7 7.8; engines 9.8 0.2 95.0 4.8 ]
    let spectreLights = pair 58.2 -4.8 66.5

    let spectre () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let hullProf =
            [| -95.0, 0.8, -1.6, 0.4
               -72.0, 5.6, -4.4, 3.2
               -36.0, 12.6, -7.8, 6.2
               4.0, 19.2, -9.8, 9.2
               42.0, 22.8, -10.2, 10.6
               76.0, 21.4, -9.2, 9.4
               90.5, 18.2, -7.8, 7.6 |]
        stealthHullWith b 0.0 hullProf 0.36 1.06 carbon obsidian obsidian seam
        hullArmorGrid b 0.0 hullProf 0.36 1.06 4 true
        deckPlate b 0.0 3.6 -76.0 -34.0 1.8 6.4 0.60 slate
        deckPlate b 0.0 6.8 -42.0 8.0 5.4 12.6 0.72 cobalt
        deckPlate b 0.0 10.2 4.0 74.0 12.2 11.4 0.78 slate
        // Leuchtender dorsaler Energielanzen-Kanal auf dem Nadelbug.
        lance b 0. -74. -38. 4.46 7.85 1.98
        plasmaBlister smooth b 0.0 8.35 -28.0 2.75
        plasmaBlister smooth b 0.0 10.85 74.0 2.60
        for s in sides do
            sensorMast smooth b (v (s * 1.4) -1.2 -86.0) (v (s * 0.8) -1.0 -94.8) 0.34 0.10
            b.Box(v (s * 0.8) -1.0 -94.75, v 0.18 0.18 0.22, tealGlow)
            octBeam smooth b (v (s * 3.8) -3.4 -60.0) (v (s * 3.2) -3.0 -78.0) 0.56 0.28 silverTrim
            b.Box(v (s * 3.2) -3.0 -78.1, v 0.26 0.26 0.28, cyanCore)
        stealthHull b 0.0
            [| -10.0, 6.4, 8.8, 14.4
               10.0, 9.8, 9.6, 18.8
               38.0, 10.2, 9.8, 19.2
               68.0, 7.6, 8.6, 15.6 |]
            slate cobalt obsidian seam
        bridgeVisor smooth b 0.0 17.25 -2.0 7.4 2.2 11.5
        stealthFin b (v 0.0 18.2 16.0) 0.0 0.0 24.5 28.0 22.0 10.0 1.15 true
        ecmBladeCluster smooth b (v 0.0 42.7 48.0) 2.2
        stealthVentGrille b 0.0 18.1 56.0 3.8 8.5
        stealthHull b 0.0
            [| -70.0, 2.2, -5.8, -3.6
               -16.0, 9.2, -13.4, -8.8
               44.0, 8.8, -13.0, -8.6
               78.0, 5.2, -9.4, -6.2 |]
            obsidian carbon seam seam
        for s in sides do
            let rootWing =
                [| 16.5, 4.0, 78.0, 0.4, 3.8
                   24.0, 18.0, 80.0, 0.8, 3.2
                   30.0, 26.0, 79.0, 1.0, 2.6 |]
            curvedWing b s rootWing carbon obsidian slate
            wingPlate b s rootWing 0 0.24 0.66 0.12 0.86 0.20 slate
            cylNacelle smooth b (s * 30.0) 1.0 24.0 93.7 9.6
            conduitSpine smooth b (v (s * 22.0) 6.2 26.0) (v (s * 22.0) 6.2 78.0) 0.62
            louverBay b (v (s * 39.2) 1.0 54.0) s 2.6 12.8 1.38 9 true
            let tipWing =
                [| 36.5, 36.0, 79.0, 0.2, 2.15
                   48.5, 51.0, 76.0, -2.6, 1.15
                   59.0, 64.0, 72.0, -5.2, 0.48 |]
            curvedWing b s tipWing carbon obsidian slate
            wingPlate b s tipWing 0 0.24 0.66 0.12 0.88 0.16 cobalt
            wingLine b s tipWing 0 0.14 0.06 0.95 0.230 cyan
            wingLine b s tipWing 1 0.14 0.05 0.92 0.180 iceBlue
            louverBay b (v (s * 18.2) -1.2 4.0) s 2.2 9.5 1.25 7 false
            fairing b (s*14.5) 10.6 24. 3.65 8.
            stealthEmitterPod smooth b (v (s * 14.5) 10.6 24.0) Vec3.unitY 2.15
            fairing b (s*16.5) 10.5 10. 3.8 7.
            stealthAirlock b (v (s * 16.5) 10.5 10.0) Vec3.unitY Vec3.unitX (-Vec3.unitZ) 2.2
            b.Box(v (s * 58.0) -4.8 66.5, v 0.75 0.48 2.2, gunmetal)
            rcsQuad b (v (s * 14.0) 0.2 -38.0) s 2.6
            stealthFin b (v (s * 16.5) 7.4 48.0) s 0.48 13.5 18.0 15.0 7.0 0.65 false
        finish smooth b spectreDrives spectreLights 0.34

    // Zwei offene, abgeschrägte Schächte. Außenhaut und Innenwand sind am
    // Portal verbunden, die Mitte bleibt bis zum hinteren Schott frei.
    let private launchTunnel (b: MeshBuilder) x =
        let p dx y z = v (x+dx) y z
        let section z w lo hi cut =
            [| p (-w+cut) hi z; p (w-cut) hi z; p w (hi-cut) z; p w (lo+cut) z
               p (w-cut) lo z; p (-w+cut) lo z; p -w (lo+cut) z; p -w (hi-cut) z |]
        let entry = section -55. 9.55 12.4 20.7 2.
        let throat = section -55. 8. 14.2 19.35 0.88
        let rear = section -35.02 8. 14.2 19.35 0.88
        let shoulder = section -35. 10.1 10.7 22.1 2.7
        let inside = p 0. 16.8 -42.
        for i in 0..7 do
            let j = (i+1)%8
            b.PolygonOutward([|entry.[i];entry.[j];throat.[j];throat.[i]|],inside,gunmetal)
            b.PolygonOutward([|entry.[i];shoulder.[i];shoulder.[j];entry.[j]|],inside,
                             if i=0 then slate elif i%2=0 then carbon else cobalt)
            let wall = [|throat.[i];throat.[j];rear.[j];rear.[i]|]
            b.PolygonOutward(wall,(throat.[i]+rear.[j])-inside,if i=4 then armor else seam)
            beam b throat.[i] throat.[j] 0.12 (if i=0 || i=4 then cyanDim else titanium)
        b.PolygonOutward(rear,p 0. 16.8 -32.,obsidian)
        // Gleitbett und seitliche Führungsschienen mit versetzten Anfluglichtern.
        b.Box(p 0. 14.37 -44.,v 1.8 0.18 9.95,gunmetal)
        for s in sides do
            b.Box(p (s*5.25) 14.25 -44.,v 0.13 0.08 10.75,iceBlue)
            b.Box(p (s*8.62) 16.7 -55.05,v 0.32 1.42 0.11,obsidian)
            for h in [15.92;17.45] do b.Box(p (s*8.62) h -55.2,v 0.19 0.31 0.08,amberPip)
            for z in [-53.; -48.; -43.; -38.] do
                b.Box(p (s*7.9) 16.75 z,v 0.19 1.57 0.24,gunmetal)
                b.Box(p (s*6.1) 19.23 z,v 0.62 0.14 0.29,cyanDim)
            let line dx z = p (s*dx) (20.7+(z+55.)*0.07) z
            beam b (line 6.7 -54.) (line 6.7 -36.) 0.24 titanium
            for z in [-51.; -46.; -41.] do
                beam b (line 1.2 z) (line 5.8 (z+2.25)) 0.26 obsidian
        // Übergang vom rechteckigen Schott zum abgeflachten Trägerrücken.
        let ridge = ProceduralMeshes.hullSection x
        AetherTrafficMeshes.shell b [|shoulder;ridge -27. 9.6 11.4 21.8;ridge 28. 9.8 11.4 22.
                                      ridge 64. 8.4 10.6 19.6;ridge 88. 6.8 9. 15.8|]
                                  slate cobalt obsidian seam

    // Unverändertes Flugmodell im Backbordschacht, fest auf dem Gleitbett.
    let private dockedEclipse (b: MeshBuilder) =
        let fighter = StealthWingMeshes.eclipse ()
        let data = fighter.Vertices
        let vec i = v (float data.[i]) (float data.[i+1]) (float data.[i+2])
        let mutable bottom = 0.
        for i in 1..10..data.length-1 do bottom <- min bottom (float data.[i])
        let origin = v -17.5 (14.56-bottom) -47.5
        for j in 0..fighter.Indices.length-1 do
            let i = int fighter.Indices.[j]*10
            b.Vertex(origin + vec i,vec (i+3),
                     { R=float data.[i+6]; G=float data.[i+7]; B=float data.[i+8]; Emissive=float data.[i+9] })

    // =========================================================================
    //  5. TARN-TRÄGERSCHIFF »MIRAGE« (220 m, z ∈ [-110.0, +110.0], Spannweite ~256 m)
    // =========================================================================
    let mirageDrives = Array.concat [ engines 26.0 0.6 109.0 8.2; engines 9.2 0.4 110.0 5.4 ]
    let mirageLights = pair 126.5 10.6 32.0

    let mirage () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let hullProf =
            [| -110.0, 3.2, -3.6, 1.4
               -94.0, 10.8, -7.8, 7.2
               -68.0, 22.0, -11.5, 11.4
               -30.0, 32.0, -13.8, 13.6
               22.0, 36.0, -14.2, 13.8
               72.0, 33.0, -12.6, 11.8
               98.0, 26.0, -10.4, 9.6
               102.0, 22.0, -8.8, 8.2 |]
        stealthHullWith b 0.0 hullProf 0.34 1.04 carbon obsidian obsidian seam
        hullArmorGrid b 0.0 hullProf 0.34 1.04 4 true
        cockpitGlow b 0.0 4.6 -96.0 4.2
        let rib = ProceduralMeshes.hullSection
        stealthCanopy smooth b
            [| rib 0.0 -102.0 6.2 0.6 5.8
               rib 0.0 -94.0 9.6 1.8 8.8
               rib 0.0 -80.0 10.4 4.2 10.4 |] 0.36
        stealthEmitterPod smooth b (v 0.0 -8.2 -86.0) (-Vec3.unitY) 2.2
        stealthVentGrille b 0.0 13.95 58.0 6.5 10.5
        ecmBladeCluster smooth b (v 0.0 11.3 80.0) 2.8
        stealthHull b 0.0
            [| -78.0, 6.2, -10.8, -7.2
               -20.0, 15.0, -16.2, -11.2
               52.0, 14.0, -15.8, -10.8
               92.0, 9.0, -11.4, -7.8 |]
            obsidian carbon seam seam
        for s in sides do
            let wing =
                [| 24.0, -68.0, 92.0, -0.8, 8.4
                   48.0, -44.0, 82.0, -2.0, 5.8
                   78.0, -18.0, 74.0, -2.8, 3.6
                   104.0, 6.0, 62.0, 0.8, 2.0
                   120.0, 20.0, 52.0, 6.2, 1.15
                   128.0, 30.0, 44.0, 11.4, 0.65 |]
            curvedWing b s wing carbon obsidian slate
            wingPlate b s wing 0 0.24 0.66 0.42 0.90 0.30 slate
            wingPlate b s wing 1 0.24 0.66 0.08 0.92 0.26 cobalt
            wingPlate b s wing 2 0.24 0.66 0.08 0.92 0.22 slate
            wingPlate b s wing 3 0.24 0.66 0.08 0.92 0.18 cobalt
            wingLine b s wing 0 0.12 0.30 0.96 0.300 cyan
            wingLine b s wing 1 0.12 0.04 0.97 0.300 cyan
            wingLine b s wing 2 0.12 0.04 0.97 0.280 cyan
            wingLine b s wing 3 0.13 0.04 0.96 0.230 iceBlue
            wingLine b s wing 4 0.15 0.05 0.92 0.170 iceBlue
            launchTunnel b (s*17.5)
            // Dorsale Startschacht-Leitschlitze & Spantenrippen.
            b.Box(v (s * 17.5) 22.05 4.0, v 1.15 0.25 34.0, seam)
            lightSeam b (v (s * 17.5) 22.32 -24.0) (v (s * 17.5) 22.32 34.0) Vec3.unitY 0.24 cyan
            conduitSpine smooth b (v (s * 10.2) 17.6 -22.0) (v (s * 10.2) 17.6 54.0) 0.65
            plasmaBlister smooth b (s * 17.5) 22.25 -22.0 2.55
            stealthEmitterPod smooth b (s * 21.0 |> fun x -> v x 20.6 32.0) Vec3.unitY 2.1
            stealthAirlock b (v (s * 26.0) 15.8 -12.0) (Vec3.unitX * s) (Vec3.unitZ * (-s)) Vec3.unitY 2.4
            louverBay b (v (s * 27.6) 1.6 -46.0) s 4.0 14.5 2.45 9 true
            // Ventrale Drohnen-Auswurfschächte mit Cyan-Umrandung.
            b.Box(v (s * 17.5) -14.8 4.0, v 5.2 0.45 24.0, seam)
            b.Box(v (s * 17.5) -14.9 -20.2, v 5.0 0.26 0.90, cyanCore)
            b.Box(v (s * 17.5) -14.9 28.2, v 5.0 0.26 0.90, cyanCore)
            stealthFin b (v (s * 22.0) 14.2 44.0) s 0.28 24.5 28.0 22.0 11.0 0.95 true
            b.Box(v (s * 126.4) 10.6 32.0, v 0.95 0.60 2.6, gunmetal)
            rcsQuad b (v (s * 28.0) 0.4 -68.0) s 3.0
        b.Box(v 0.0 13.85 6.0, v 1.5 0.22 58.0, obsidian)
        lightSeam b (v 0.0 14.10 -50.0) (v 0.0 14.10 20.0) Vec3.unitY 0.26 cyan
        dockedEclipse b
        finish smooth b mirageDrives mirageLights 0.34

    // =========================================================================
    //  6. TARN-DREADNOUGHT »PHANTOM« (340 m, z ∈ [-170.0, +170.0], Spannweite ~196 m)
    // =========================================================================
    let phantomDrives =
        Array.concat
            [ engines 14.0 2.0 170.0 11.5
              engines 38.0 3.0 164.5 9.6
              engines 24.0 -5.2 166.0 6.8 ]
    let phantomLights = pair 96.5 -2.2 18.0

    let phantom () : MeshData =
        let b = MeshBuilder()
        let smooth = SmoothTracker()
        let hullProf =
            [| -170.0, 4.5, -4.0, 1.5
               -142.0, 22.0, -14.0, 14.0
               -102.0, 38.0, -21.0, 24.5
               -46.0, 49.0, -25.0, 30.0
               18.0, 54.0, -26.0, 31.5
               82.0, 52.0, -24.0, 29.0
               134.0, 45.0, -19.0, 23.0
               156.0, 36.0, -14.0, 17.5 |]
        stealthHullWith b 0.0 hullProf 0.38 1.04 carbon obsidian obsidian seam
        hullArmorGrid b 0.0 hullProf 0.38 1.04 4 true
        stealthHull b 0.0
            [| -128.0, 9.0, -19.0, -11.0
               -40.0, 24.0, -31.0, -20.0
               58.0, 25.0, -31.5, -20.0
               130.0, 16.0, -24.0, -15.0 |]
            obsidian carbon seam seam
        // Langgezogene Kommandozitadelle mit Kobalt-Panzerung & Fensterreihen.
        let citProf =
            [| -82.0, 10.5, 22.0, 34.0
               -38.0, 19.5, 25.0, 42.5
               24.0, 22.0, 25.0, 44.0
               78.0, 17.5, 22.0, 38.5
               118.0, 11.0, 17.5, 29.0 |]
        stealthHullWith b 0.0 citProf 0.40 1.02 slate cobalt obsidian seam
        hullArmorGrid b 0.0 citProf 0.40 1.02 2 true
        bridgeVisor smooth b 0.0 44.1 -26.0 13.0 3.4 18.0
        bridgeVisor smooth b 0.0 40.1 -58.0 8.5 2.3 14.0
        lance b 0. -143. -83. 15.4 29.45 5.6
        b.Box(v 0.0 44.2 12.0, v 4.2 1.1 26.0, gunmetal)
        stealthVentGrille b 0.0 45.35 9.0 2.3 15.0
        // Vier schwere Plasma-Energiewaffentürme.
        plasmaBlister smooth b 0.0 44.4 -4.0 3.8
        plasmaBlister smooth b 0.0 43.2 44.0 3.6
        stealthVentGrille b 0.0 41.55 64.0 6.5 10.5
        ecmBladeCluster smooth b (v 0.0 42.5 30.0) 3.4
        stealthFin b (v 0.0 21.0 82.0) 0.0 0.0 28.0 46.0 38.0 16.0 1.75 true
        for s in sides do
            let hullAtZ (zq: float) =
                if zq <= -102.0 then
                    let u = (zq + 142.0) / 40.0
                    22.0 + u * 16.0, -14.0 - u * 7.0, 14.0 + u * 10.5
                else
                    let u = (zq + 102.0) / 56.0
                    38.0 + u * 11.0, -21.0 - u * 4.0, 24.5 + u * 5.5
            // 14 bündige Bug-Kiemenlamellen mit dezentem Cyan-Tiefenschimmer.
            for k in 0 .. 13 do
                let t = float k / 13.0
                let zTop = -132.0 + t * 58.0
                let zBot = zTop + 7.5
                let wTop, loTop, hiTop = hullAtZ zTop
                let wBot, loBot, hiBot = hullAtZ zBot
                let cyTop = loTop + (hiTop - loTop) * 0.38
                let cyBot = loBot + (hiBot - loBot) * 0.38
                let xTop = s * (wTop * 0.72)
                let yTop = cyTop + (hiTop - cyTop) * 0.50
                let xBot = s * (wBot * 0.96)
                let yBot = cyBot + (hiBot - cyBot) * 0.12
                octBeam smooth b (v (xTop + s * 0.35) (yTop - 0.35) zTop) (v (xBot + s * 0.35) (yBot - 0.1) zBot) 1.50 1.30 seam
                if k % 2 = 0 then
                    octBeam smooth b (v (xTop + s * 0.72) (yTop - 1.2) (zTop + 1.8)) (v (xBot + s * 0.10) (yBot + 0.4) (zBot - 1.0)) 0.52 0.30 cyanDim
                octBeam smooth b (v (xTop + s * 0.62) yTop (zTop - 1.2)) (v (xBot + s * 0.30) yBot (zBot - 1.2)) 0.74 0.40 armor
            // Mehrstufige Bug- & Mittelflanken-Emitterbuchten.
            louverBay b (v (s * 24.5) -10.8 -106.0) s 3.9 18.5 3.3 10 true
            louverBay b (v (s * 49.8) -4.2 -10.0) s 7.0 29.0 4.2 14 true
            lightSeam b (v (s * 14.5) -14.4 -136.0) (v (s * 14.5) -17.6 -102.0) -Vec3.unitY 0.50 cyan
            // Zwei weitere schwere Seitentürme, Tarnfeldgeneratoren, Schleusen & Leitungen.
            fairing b (s*32.) 30.8 -18. 6.8 18.
            plasmaBlister smooth b (s * 32.0) 30.8 -18.0 3.2
            fairing b (s*28.) 31.8 56. 6.8 17.
            stealthEmitterPod smooth b (v (s * 28.0) 31.8 56.0) Vec3.unitY 3.6
            conduitSpine smooth b (v (s * 22.0) 27.5 -24.0) (v (s * 22.0) 27.5 112.0) 0.95
            fairing b (s*41.4) 18. 38. 5.85 14.
            stealthAirlock b (v (s * 47.1) 14.0 38.0) (Vec3.unitX * s) (Vec3.unitZ * (-s)) Vec3.unitY 3.6
            rcsQuad b (v (s * 34.0) 0.5 -84.0) s 3.6
            let wing =
                [| 42.0, -48.0, 74.0, -1.5, 8.8
                   64.0, -24.0, 58.0, -2.5, 5.2
                   86.0, 2.0, 40.0, -2.6, 2.6
                   98.0, 14.0, 32.0, -2.2, 1.3 |]
            curvedWing b s wing carbon obsidian slate
            wingPlate b s wing 0 0.24 0.66 0.12 0.88 0.34 cobalt
            wingPlate b s wing 1 0.24 0.66 0.14 0.86 0.26 slate
            wingLine b s wing 0 0.13 0.10 0.96 0.420 cyan
            wingLine b s wing 1 0.13 0.04 0.96 0.360 cyan
            wingLine b s wing 2 0.15 0.05 0.92 0.260 iceBlue
            // Kreisrunde Heck-Energiekerne mit 6 radialen Silber-Statorstreben.
            let coreX, coreY, coreZ = s * 51.8, 3.5, 92.0
            let coreRing r off =
                Array.init 14 (fun i ->
                    let ang = 2.0 * Math.PI * float i / 14.0
                    v (coreX + s * off) (coreY + sin ang * r) (coreZ + cos ang * r))
            smooth.Add(b, fun () ->
                b.Loft([| coreRing 10.6 -1.2; coreRing 11.2 1.8; coreRing 8.6 2.6 |], true, false, carbon)
                b.Loft([| coreRing 8.0 2.4; coreRing 5.8 1.5 |], false, false, cobaltTrim))
            // Drei schmale Ringe um den dunklen Kern.
            for r, off, color in [ 5.7, 1.60, cyanDim; 5.1, 1.66, seam; 4.4, 1.72, cyan; 3.7, 1.78, seam; 2.6, 1.84, iceBlue; 2.0, 1.90, obsidian ] do
                b.PolygonOutward(coreRing r off, v 0.0 coreY coreZ, color)
            for k in 0 .. 5 do
                let ang = float k * Math.PI / 3.0
                let outer = v (coreX + s * 2.5) (coreY + sin ang * 8.4) (coreZ + cos ang * 8.4)
                let inner = v (coreX + s * 2.1) (coreY + sin ang * 3.0) (coreZ + cos ang * 3.0)
                beam b inner outer 0.40 titanium
            stealthFin b (v (s * 34.0) 12.5 104.0) s 0.44 19.5 26.0 24.0 12.0 1.25 true
            // Flache Schubabschirmung über dem äußeren Düsenpaar. Das Heck
            // behält die breite Kontur, ohne die Austrittsringe zu verdecken.
            let shroud = ProceduralMeshes.hullSection (s*32.)
            AetherTrafficMeshes.shell b [|shroud 127. 7.6 4. 15.; shroud 144. 9. 6. 18.5
                                          shroud 159. 7.2 12.8 17.5; shroud 169.5 3.8 13. 14.8|]
                                      slate cobalt carbon obsidian
            for dx in [-2.;2.] do
                let rail y z = v (s*(32.+dx)) y z
                beam b (rail 18.5 144.) (rail 17.5 159.) 0.36 gunmetal
                beam b (rail 17.5 159.) (rail 15. 168.7) 0.3 cobaltTrim
            b.Box(v (s*32.) 14. 169.51,v 1.95 0.15 0.08,cyanDim)
            b.Box(v (s * 96.4) -2.2 18.0, v 1.15 0.65 2.8, gunmetal)
        finish smooth b phantomDrives phantomLights 0.34
