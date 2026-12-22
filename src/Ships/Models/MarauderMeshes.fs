namespace SpaceEngine

/// Einzelstücke aus der Werft. Alle Anschlüsse in lokalen Metern, Bug nach -Z.
[<RequireQualifiedAccess>]
module MarauderMeshes =
    let private v x y z = Vec3(x, y, z)
    let private rib = ProceduralMeshes.hullSection
    let private beam = ProceduralMeshes.beam
    let private shell = AetherTrafficMeshes.shell
    let private panel = AetherTrafficMeshes.panel
    let private black = MeshColor.rubber 0.026 0.031 0.038
    let private iron = MeshColor.rgb 0.105 0.115 0.125
    let private zinc = MeshColor.metal 0.39 0.41 0.42
    let private rust = MeshColor.rgb 0.275 0.093 0.044
    let private cream = MeshColor.rgb 0.55 0.51 0.41
    let private orange = MeshColor.rgb 0.61 0.125 0.032
    let private blue = MeshColor.rgb 0.07 0.23 0.39
    let private yellow = MeshColor.rgb 0.61 0.385 0.046
    let private glass = MeshColor.glass 0.05 0.18 0.22 0.24
    let private workLight = MeshColor.glow 1.0 0.83 0.55 0.95
    let private amber = MeshColor.glow 1.0 0.45 0.09 0.94

    let private frame center half left right size engines beacon strobes : EnemyHull =
        { ObbCenter = center
          ObbHalf = half
          Radius = Vec3.length center + Vec3.length half
          GunLeft = left
          GunRight = right
          Batteries = [||]
          MuzzleSize = size
          Engines = engines
          Beacon = beacon
          Strobes = strobes }

    let private finish (b: MeshBuilder) (hull: EnemyHull) =
        for nozzle, r in hull.Engines do
            AetherTrafficMeshes.driveWith workLight amber b nozzle r
        b.Box(hull.Beacon, v 0.075 0.075 0.11, amber)
        for p in hull.Strobes do
            b.Box(p, v 0.065 0.06 0.09, MeshColor.glow 1.0 0.13 0.06 0.92)
        b.Build()

    let private round x y z r = ProceduralMeshes.ring (8, x, y, z, r, r)

    /// Nachgerüstete Lafette mit zwei verschraubten Bügeln. Die Vorderkante der
    /// Mündungsbremse ist zugleich der Ursprung für Geschoss und Mündungsfeuer.
    let private gun (b: MeshBuilder) (p: Vec3) mountZ r paint =
        let at x y z = v (p.X + x*r) (p.Y + y*r) (mountZ + z*r)
        let tube z scale = round p.X p.Y z (scale*r)
        b.Box(at 0.0 0.0 0.0, v 2.0 1.8 3.6 * r, iron)
        for dz in [| -2.2; 2.2 |] do
            b.Box(at 0.0 0.0 dz, v 2.24 2.0 0.54 * r, paint)
            for dx in [| -1.5; 1.5 |] do
                b.Box(at dx 2.05 dz, v 0.34 0.24 0.34 * r, zinc)
        b.Loft([| tube (mountZ - 3.5*r) 1.45; tube (p.Z + 2.5*r) 0.9 |], false, false, zinc)
        let lip, bore = tube p.Z 1.1, tube p.Z 0.74
        b.Loft([| tube (p.Z + 2.7*r) 1.35; tube (p.Z + 0.6*r) 1.35; lip |], true, false, iron)
        b.Loft([| tube (p.Z + 2.2*r) 1.42; tube (p.Z + 1.7*r) 1.42 |], true, true, paint)
        for i in 0 .. lip.Length - 1 do
            let j = (i + 1) % lip.Length
            b.PolygonOutward([| lip.[i]; lip.[j]; bore.[j]; bore.[i] |], p + Vec3.unitZ, zinc)
        b.PolygonOutward(bore, p + Vec3.unitZ, black)

    // Splitter – ein hochgebogener Restflügel, gegenüber eine offene Strebe
    // mit dem kleineren Motor eines zweiten Fliegers.
    let splinterHull =
        frame (v -0.3 0.28 -0.26) (v 2.94 1.15 3.65)
            (v -1.28 -0.18 -3.32) (v 1.54 0.14 -2.96) 0.8
            [| v -0.1 -0.06 3.36, 0.47; v 1.78 -0.02 2.75, 0.31 |]
            (v -0.34 1.32 2.35) [| v -3.13 0.48 1.46; v 2.52 -0.2 1.75 |]

    let splinter () : MeshData =
        let b = MeshBuilder()
        let nose = rib -0.10 -3.88 0.14 -0.16 0.08
        let bow = rib -0.10 -2.13 0.48 -0.35 0.32
        let mid = rib -0.10 0.14 0.73 -0.54 0.53
        let aft = rib -0.10 2.86 0.56 -0.55 0.42
        shell b [| nose; bow; mid; aft |] cream orange iron black
        panel b nose bow 0 0.1 0.62 0.04 0.91 0.025 rust iron
        panel b mid aft 1 0.05 0.44 0.03 0.97 0.04 blue iron
        panel b mid aft 0 0.06 0.33 0.08 0.85 0.04 iron black
        panel b mid aft 4 0.44 0.93 0.12 0.9 0.04 rust iron
        b.Loft([| rib -0.18 -2.24 0.26 0.20 0.31; rib -0.18 -1.33 0.41 0.29 0.81
                  rib -0.18 -0.58 0.41 0.37 0.83; rib -0.18 0.22 0.28 0.43 0.56 |], true, true, glass)
        beam b (v -0.18 0.81 -1.34) (v -0.18 0.84 -0.57) 0.04 iron
        b.Box(v -0.1 -0.04 -3.88, v 0.085 0.048 0.02, workLight)
        // Backbord: zwei verschiedene Bleche auf dem abgewinkelten Holm.
        let wing x z = v x (-0.18*x - 0.09) z
        b.Slab([| wing -0.54 -1.61; wing -3.16 0.58; wing -3.16 1.66; wing -0.54 2.29 |],
               [| 0.15; 0.065; 0.065; 0.15 |], Vec3.unitY, iron)
        let skin x z = wing x z + Vec3.unitY * (0.157 + 0.032*x)
        ProceduralMeshes.armorPanel b
            [| skin -0.81 -1.19; skin -2.18 -0.07; skin -2.18 1.79; skin -0.81 2.07 |]
            Vec3.unitY 0.04 orange black
        ProceduralMeshes.armorPanel b
            [| skin -2.23 0.01; skin -3.08 0.7; skin -3.08 1.56; skin -2.23 1.78 |]
            Vec3.unitY 0.035 cream rust
        beam b (skin -1.5 -0.38) (skin -2.04 1.83) 0.061 zinc
        beam b (v -0.55 -0.14 -0.96) (v -1.32 -0.13 -0.77) 0.135 rust
        gun b splinterHull.GunLeft -0.79 0.108 orange
        // Steuerbord: Dreiecksverband und ein abgesägter Flügelstummel.
        beam b (v 0.29 -0.06 -1.6) (v 1.78 -0.04 -0.62) 0.12 zinc
        beam b (v 0.48 0.12 0.61) (v 1.71 0.02 -0.61) 0.085 rust
        beam b (v 0.46 -0.17 1.16) (v 1.76 -0.16 1.75) 0.14 iron
        let pod = round 1.78 -0.02
        b.Loft([| pod -0.68 0.22; pod 0.18 0.41; pod 2.38 0.37 |], true, true, blue)
        for z in [| 0.32; 1.86 |] do
            b.Loft([| pod z 0.43; pod (z + 0.17) 0.43 |], true, true, zinc)
        b.Box(v 2.26 -0.2 1.74, v 0.29 0.075 0.35, rust)
        gun b splinterHull.GunRight -0.75 0.093 cream
        b.Slab([| v -0.34 0.39 0.85; v -0.34 1.32 2.1; v -0.34 1.32 2.56; v -0.34 0.35 2.73 |],
               [| 0.11; 0.06; 0.06; 0.11 |], Vec3.unitX, rust)
        beam b (v -0.34 0.51 0.96) (v -0.34 1.32 2.1) 0.062 cream
        b.Box(v 0.03 -0.65 0.88, v 0.28 0.19 0.83, iron)
        finish b splinterHull

    // Maultier – Zustellfrachter mit versetztem Fahrerhaus. An den alten
    // Ladebügeln hängen zwei Zusatztanks, an der Stoßstange die Geschütze.
    let muleHull =
        frame (v 0.18 0.35 0.06) (v 2.31 1.82 4.26)
            (v -1.73 -0.36 -4.17) (v 1.68 0.13 -4.02) 1.05
            [| v -0.23 -0.09 4.27, 0.86 |]
            (v -0.49 2.06 -1.19) [| v -2.02 0.1 1.94; v 2.38 -0.34 1.94 |]

    let mule () : MeshData =
        let b = MeshBuilder()
        let box x y z w h d color = b.Box(v x y z, v w h d, color)
        let baseRib = rib -0.23
        shell b [| baseRib -3.69 1.11 -0.69 -0.16; baseRib -2.86 1.49 -1.08 0.23
                   baseRib 2.67 1.49 -1.08 0.23; baseRib 3.28 1.02 -1.01 0.78 |]
            iron rust blue black
        // Kastenaufbau mit gekanteten Sicken und einer überlackierten Kennung.
        let front = baseRib -0.71 1.5 -0.47 1.27
        let back = baseRib 2.66 1.5 -0.47 1.27
        shell b [| front; back |] blue cream blue iron
        for i in 0 .. 6 do
            let t = 0.035 + 0.14 * float i
            panel b front back 0 t (t + 0.09) 0.065 0.935 0.052 (if i = 2 then rust else blue) iron
            panel b front back 6 t (t + 0.09) 0.06 0.93 0.052 (if i < 2 then cream else blue) iron
        box -1.82 0.4 0.94 0.055 0.31 0.69 rust
        for z in [| 0.55; 0.81 |] do
            box -1.883 0.44 z 0.012 0.17 0.055 cream
        for z in [| -0.45; 1.94 |] do
            box -1.86 -0.13 z 0.15 0.77 0.092 zinc
            box -0.1 -0.95 z 1.87 0.14 0.11 iron
            box -0.23 1.3 z 1.17 0.065 0.097 iron
        // Fahrerhaus mit schräger geteilter Frontscheibe und Sonnenblende.
        let cab = rib -0.57
        let sill = cab -3.48 0.96 -0.21 0.68
        let roof = cab -2.83 0.96 -0.16 1.52
        let rear = cab -0.79 0.96 -0.14 1.52
        shell b [| sill; roof; rear |] cream blue cream iron
        for u in [| 0.018; 0.518 |] do
            panel b sill roof 0 0.08 0.96 u (u + 0.46) 0.05 glass black
        for face in [| 1; 7 |] do
            panel b roof rear face 0.04 0.73 0.02 0.96 0.04 glass black
        panel b roof rear 6 0.06 0.64 0.12 0.94 0.036 blue iron
        box -0.57 1.54 -2.93 0.83 0.06 0.19 blue
        box -0.57 0.16 -3.5 0.5 0.19 0.045 iron
        for x in [| -1.31; 0.17 |] do
            box x 0.18 -3.49 0.115 0.08 0.045 workLight
        beam b (v -0.49 1.5 -1.33) muleHull.Beacon 0.045 zinc
        // Zwei ungleiche Flaschen über der offenen Steuerbordseite.
        for y, paint in [| 0.5, rust; -0.42, cream |] do
            let tank = round 1.81 y
            b.Loft([| tank -1.55 0.21; tank -1.23 0.44; tank 2.29 0.44; tank 2.59 0.24 |],
                   true, true, paint)
            for z in [| -0.45; 1.94 |] do
                b.Loft([| tank (z - 0.11) 0.51; tank (z + 0.11) 0.51 |], true, true, iron)
        for z in [| -0.45; 1.94 |] do
            beam b (v 1.04 1.11 z) (v 1.83 0.95 z) 0.09 zinc
            box 2.3 0.04 z 0.074 0.57 0.09 yellow
        // Seitlich versetzte Waffen auf einem durchgehenden Querträger.
        box 0.0 -0.49 -2.47 1.96 0.155 0.19 iron
        beam b (v 0.25 0.26 -1.78) (v 1.68 0.04 -2.25) 0.13 rust
        box 1.68 -0.18 -2.47 0.15 0.34 0.17 zinc
        gun b muleHull.GunLeft -2.48 0.155 yellow
        gun b muleHull.GunRight -2.25 0.13 rust
        for x in [| -1.11; 0.65 |] do
            box x -1.24 -0.16 0.16 0.2 2.44 iron
            box x -0.13 2.99 0.35 0.77 0.36 rust
            for y in [| -0.52; -0.22; 0.08; 0.38 |] do
                box x y 3.36 0.29 0.06 0.06 zinc
        finish b muleHull

    // Klammer – Bergungsschlepper mit freier Seilwinde zwischen den Auslegern.
    // Nur die Backbordklaue ist noch ganz. Innen sitzen die schweren Rohre.
    let clampHull =
        frame (v 0.0 0.41 -0.48) (v 4.3 1.77 4.55)
            (v -1.81 0.0 -4.84) (v 1.81 0.0 -4.71) 1.5
            [| v -3.14 -0.1 3.76, 0.63; v 3.14 -0.1 3.76, 0.73
               v 0.0 -0.78 4.02, 0.43 |]
            (v 1.07 2.07 1.85) [| v -4.12 0.18 -3.43; v 4.12 0.18 -2.52 |]

    let clamp () : MeshData =
        let b = MeshBuilder()
        let beamFront = rib 0.0 -0.89 2.14 -0.86 0.65
        let beamBack = rib 0.0 1.97 2.92 -0.92 0.74
        shell b [| beamFront; beamBack; rib 0.0 3.06 1.38 -0.9 0.56 |] yellow rust iron black
        panel b beamFront beamBack 0 0.03 0.52 0.04 0.4 0.07 cream iron
        panel b beamFront beamBack 4 0.09 0.78 0.6 0.94 0.055 orange iron
        let keel = round 0.0 -0.78
        b.Loft([| keel 0.17 0.36; keel 0.91 0.54; keel 3.52 0.51 |], true, true, iron)
        // Quer eingehängte Trommel mit zwei Bordscheiben und Wicklungen.
        let drum x radius =
            round 0.0 0.0 x radius |> Array.map (fun p -> v p.Z p.Y (p.X - 1.05))
        b.Loft([| drum -1.08 0.43; drum 1.08 0.43 |], true, true, iron)
        for i in -3 .. 3 do
            let x = float i * 0.195
            b.Loft([| drum (x - 0.074) 0.49; drum (x + 0.074) 0.49 |], true, true, zinc)
        for side in [| -1.0; 1.0 |] do
            b.Loft([| drum (0.78*side) 0.68; drum (0.98*side) 0.68 |], true, true, rust)
        // Versetztes Steuerhaus mit umlaufender Verglasung und Arbeitsscheinwerfern.
        let cab = rib 0.91
        let windscreen = cab -0.63 0.76 0.58 1.49
        let roof = cab -0.26 0.93 0.59 1.78
        let rear = cab 1.91 0.93 0.56 1.78
        shell b [| windscreen; roof; rear |] cream yellow cream iron
        for x in [| 0.45; 1.37 |] do
            b.Box(v x 1.07 -0.645, v 0.386 0.224 0.034, glass)
            b.Box(v x 0.8 -0.92, v 0.16 0.09 0.12, workLight)
            beam b (v x 0.75 -0.91) (v x 0.63 -0.52) 0.085 iron
        for face in [| 2; 6 |] do
            panel b roof rear face 0.05 0.57 0.08 0.93 0.04 glass black
        b.Box(v 1.07 1.88 1.78, v 0.25 0.16 0.21, iron)
        // Freigelegter Kühler auf der anderen Schulter.
        b.Box(v -1.19 0.78 1.31, v 0.73 0.19 0.8, black)
        for i in 0 .. 5 do
            let z = 0.65 + float i * 0.26
            beam b (v -1.86 0.96 z) (v -0.51 0.96 z) 0.073 zinc
        for side in [| -1.0; 1.0 |] do
            let port = side < 0.0
            let p x y z = v (x*side) y z
            let arm = rib (3.14*side)
            let jointZ = if port then -3.43 else -2.52
            let paint = if port then yellow else rust
            let start = arm -1.22 0.68 -0.73 0.49
            let mid = arm 0.67 0.94 -1.04 0.88
            let aft = arm 3.07 0.8 -0.97 0.79
            shell b [| start; mid; aft |] paint yellow iron black
            panel b mid aft 0 0.09 0.92 0.05 0.94 0.063 (if port then iron else blue) black
            let face = if port then 6 else 2
            for i in 0 .. 2 do
                let t = 0.08 + 0.29 * float i
                panel b mid aft face t (t + 0.24) 0.08 0.86 0.058 (if i = 1 then cream else paint) iron
            // Hydraulikzylinder und Gelenk am äußeren Holm.
            b.Box(p 3.15 -0.09 (jointZ * 0.5), v 0.4 0.39 (-jointZ * 0.5), iron)
            beam b (p 3.89 -0.04 0.22) (p 3.89 -0.04 -1.68) 0.213 paint
            beam b (p 3.89 -0.04 -1.6) (p 3.89 -0.04 jointZ) 0.115 zinc
            b.Box(p 3.48 -0.04 jointZ, v 0.69 0.51 0.34, paint)
            b.Box(p 4.19 -0.04 jointZ, v 0.055 0.27 0.24, zinc)
            for z in [| -1.49; -1.93 |] do
                b.Box(p 3.15 -0.09 z, v 0.43 0.428 0.107, yellow)
            // Schrägstreben gegen den Rückstoß, über und unter der Lafette.
            for height in [| -0.45; 0.45 |] do
                beam b (p 2.91 height -0.59) (p 1.81 (height * 0.8) -1.78) 0.125 zinc
            b.Box(p 1.81 0.0 -1.12, v 0.46 0.46 0.56, iron)
            gun b (if port then clampHull.GunLeft else clampHull.GunRight) -1.91 0.23 paint
        // Eingedrehter Greifhaken; am abgerissenen Ende rechts sitzt ein Ersatzblech.
        b.Slab([| v -3.83 0.0 -3.61; v -3.59 0.0 -4.6; v -2.37 0.0 -4.97; v -3.02 0.0 -3.58 |],
               [| 0.38; 0.32; 0.12; 0.35 |], Vec3.unitY, yellow)
        beam b (v -2.45 0.0 -4.89) (v -2.99 0.0 -3.78) 0.118 zinc
        b.Box(v 3.48 -0.04 -2.9, v 0.61 0.41 0.072, cream)
        finish b clampHull
