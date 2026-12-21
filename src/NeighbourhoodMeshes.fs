namespace SpaceEngine

/// Nahverkehr in Gütsel. Alle Maße in Metern, Bug in Richtung -Z.
[<RequireQualifiedAccess>]
module NeighbourhoodMeshes =
    let private v x y z = Vec3(x,y,z)
    let private sides = [| -1.0; 1.0 |]
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private socket = IndustryMeshes.socket
    let private seal = MeshColor.rubber 0.016 0.023 0.028
    let private black = MeshColor.rgb 0.024 0.032 0.040
    let private iron = MeshColor.metal 0.119 0.146 0.156
    let private steel = MeshColor.metal 0.37 0.39 0.38
    let private copper = MeshColor.metal 0.49 0.265 0.109
    let private yellow = MeshColor.rgb 0.585 0.348 0.019
    let private ochre = MeshColor.rgb 0.41 0.195 0.026
    let private cream = MeshColor.rgb 0.58 0.533 0.404
    let private teal = MeshColor.rgb 0.032 0.327 0.302
    let private petrol = MeshColor.rgb 0.028 0.132 0.145
    let private glass = MeshColor.glass 0.011 0.051 0.096 0.085
    let private cabin = MeshColor.glass 0.048 0.098 0.114 0.31
    let private amber = MeshColor.glow 1.0 0.53 0.073 0.89
    let private white = MeshColor.glow 1.0 0.86 0.57 0.96
    let private ice = MeshColor.glow 0.28 0.79 1.0 0.93
    let private red = MeshColor.glow 1.0 0.046 0.015 0.95
    let private green = MeshColor.glow 0.03 1.0 0.32 0.95
    let private drive = AetherTrafficMeshes.driveWith ice (MeshColor.glow 0.02 0.29 0.51 0.72)

    let private navigation (b: MeshBuilder) (lamps: Vec3[]) =
        for p in lamps do
            let side = if p.X < 0.0 then -1.0 else 1.0
            b.Box(p - v (side*0.08) 0.0 0.0, v 0.10 0.105 0.29, iron)
            b.Box(p, v 0.06 0.078 0.18, (if side < 0.0 then red else green))

    // Die Leuchtpunkte sitzen auf der Außenseite der Tafel. Auch im Gegenverkehr
    // wird der Schriftzug von links nach rechts gelesen.
    let private display (b: MeshBuilder) (origin: Vec3) facing pitch (rows: string[]) =
        let w = float rows.[0].Length * pitch * 0.5
        let h = float rows.Length * pitch * 0.5
        b.Box(origin, v (w+0.12) (h+0.093) 0.125, iron)
        let face = origin + v 0.0 0.0 (facing*0.131)
        b.Box(face, v (w+0.074) (h+0.051) 0.016, black)
        for j in 0..rows.Length-1 do
            for i in 0..rows.[j].Length-1 do
                if rows.[j].[i] = '#' then
                    let at x y = face + v (facing*((float i+x)*pitch-w)) (h-(float j+y)*pitch) (facing*0.021)
                    b.PolygonOutward([|at 0.06 0.06; at 0.94 0.06; at 0.94 0.94; at 0.06 0.94|],origin,amber)

    // Zweiflügelige Drucktür mit gelber Einfassung, Kontrollleuchten und Tritt.
    let private entry (b: MeshBuilder) side x z paint =
        let p dx y dz = v (side*(x+dx)) y (z+dz)
        b.Box(p -0.13 0.05 0.0, v 0.18 1.08 0.655, black)
        b.Box(p 0.06 0.05 0.0, v 0.018 1.025 0.615, yellow)
        for leaf in sides do
            let at dx y = p dx y (leaf*0.282)
            b.Box(at 0.085 0.05, v 0.017 0.953 0.268, paint)
            b.Box(at 0.105 0.435, v 0.014 0.411 0.198, seal)
            b.Box(at 0.122 0.435, v 0.010 0.353 0.163, cabin)
            b.Box(p 0.129 -0.29 (leaf*0.115), v 0.026 0.149 0.024, steel)
            b.Box(p 0.09 1.069 (leaf*0.34), v 0.023 0.024 0.162, amber)
        b.Box(p -0.05 -1.06 0.0, v 0.29 0.047 0.64, iron)
        b.Box(p 0.24 -1.06 0.0, v 0.013 0.034 0.55, yellow)

    let taxiDrives = [| for s in sides -> v (s*2.52) -0.53 5.60, 0.56 |]
    let taxiLights = [| for s in sides -> v (s*3.23) -0.53 2.73 |]
    let taxiRadius = 6.55
    let taxiDoor = v -2. 0.05 -0.73

    let taxi () : MeshData =
        let b = MeshBuilder()
        let rib = ProceduralMeshes.hullSection 0.0
        let hull =
            [| rib -5.60 0.91 -0.79 0.02; rib -4.65 1.52 -1.24 0.23
               rib -3.06 1.90 -1.39 1.63; rib 2.24 1.90 -1.39 1.63
               rib 3.75 1.50 -1.16 1.04; rib 4.20 1.20 -0.91 0.54 |]
        AetherTrafficMeshes.shell b hull yellow ochre yellow black
        let panel i face t0 t1 u0 u1 color =
            AetherTrafficMeshes.panel b hull.[i] hull.[i+1] face t0 t1 u0 u1 0.032 color seal
        // Geteilte Panoramascheibe, um die vorderen Schultern herumgezogen.
        for u in [0.006;0.503] do panel 1 0 0.034 0.989 u (u+0.491) glass
        for face in [1;7] do
            panel 1 face 0.031 0.996 0.014 0.986 glass
            panel 2 face 0.009 0.283 0.03 0.97 glass
            panel 2 face 0.557 0.971 0.08 0.92 yellow
            panel 3 face 0.04 0.90 0.12 0.90 black
        panel 2 0 0.54 0.92 0.16 0.84 black
        panel 3 0 0.02 0.86 0.06 0.94 glass
        b.Box(v 0.0 1.699 -1.66, v 0.975 0.082 0.296, ochre)
        display b (v 0.0 2.027 -1.66) -1.0 0.105
            [|"### .#. #.# ###"; ".#. #.# #.# .#."; ".#. ### .#. .#."; ".#. #.# #.# .#."; ".#. #.# #.# ###"|]
        IndustryMeshes.vent b (v 0.0 1.68 0.89) 0.62 0.73
        b.Box(v 0.0 -0.465 -5.61, v 0.68 0.115 0.056, seal)
        b.Box(v 0.0 -0.47 -5.675, v 0.47 0.027 0.017, white)
        for exit,r in taxiDrives do
            let side = float (sign exit.X)
            let p x y z = v (side*x) y z
            entry b side 1.91 taxiDoor.Z yellow
            // Durchgehendes Schachband, nur an der Tür unterbrochen.
            for z0,n in [-3.02,7; -0.025,10] do
                let last = z0 + float n*0.225
                b.Box(p 1.911 -0.415 ((z0+last)*0.5),v 0.016 0.242 ((last-z0)*0.5),black)
                for k in 0..n-1 do
                    let z = z0+(float k+0.5)*0.225
                    b.Box(p 1.93 (-0.5275+float (k%2)*0.225) z,v 0.007 0.1125 0.1125,yellow)
            for z,w in [-2.235,0.735;0.48,0.46;1.59,0.56] do
                b.Box(p 1.915 0.33 z,v 0.022 0.45 w,seal)
                b.Box(p 1.944 0.33 z,v 0.013 0.395 (w-0.053),(if z<0.0 then glass else cabin))
                b.Box(p 1.963 0.659 z,v 0.009 0.012 (w-0.104),steel)
            socket b (p 1.048 -0.36 -5.38) (-Vec3.unitZ) 0.208 steel white
            socket b (p 1.695 -0.55 -3.96) (Vec3.unitX*side) 0.195 ochre iron
            b.Box(p 0.85 -0.21 4.20,v 0.235 0.092 0.036,red)
            // Zwei Kufen schützen den Kabinenboden.
            b.Box(p 0.83 -1.406 -0.38,v 0.105 0.075 2.68,iron)
            beam b (p 1.48 -0.46 1.48) (p 2.52 -0.53 2.15) 0.29 black
            beam b (p 1.23 -0.46 3.42) (p 2.52 -0.53 3.81) 0.255 ochre
            let ring z radius = ProceduralMeshes.ring(12,exit.X,exit.Y,z,radius,radius)
            b.Loft([|ring 1.53 0.44; ring 2.03 0.67; ring 3.96 0.67; ring 4.74 0.53|],true,true,yellow)
            b.Loft([|ring 2.11 0.69;ring 2.32 0.69|],false,false,black)
            b.Loft([|ring 3.72 0.695;ring 3.91 0.695|],false,false,iron)
            socket b (p 2.52 -0.53 1.51) (-Vec3.unitZ) 0.376 steel black
            socket b (p 2.52 0.106 3.18) Vec3.unitY 0.173 iron seal
            drive b exit r
        navigation b taxiLights
        b.Build()

    let sozialraupeDrives = ShipHardpoints.raupeDrives
    let sozialraupeLights = [| for s in sides -> v (s*6.64) 0.12 -0.43 |]
    let sozialraupeRadius = 12.60
    let sozialraupeDoor = v 2.58 0.05 (ShipHardpoints.raupeSections.[0]-0.56)

    // Abgeflachte Schnauze mit geteilter, bis über die Schultern reichender Kanzel.
    let private cab (b: MeshBuilder) =
        let oval z y w h = ProceduralMeshes.ring(16,0.0,y,z,w,h)
        let rings =
            [| oval -12.02 -0.46 0.67 0.47; oval -11.64 -0.27 1.32 0.99
               oval -10.62 -0.06 1.98 1.68; oval -9.48 0.0 2.26 2.10
               oval -8.46 0.0 2.33 2.26; oval -8.00 0.0 2.18 2.13 |]
        for i in 0..rings.Length-2 do
            let a,c = rings.[i],rings.[i+1]
            let center = (a.[0]+a.[8]+c.[0]+c.[8])*0.25
            for j in 0..15 do
                let k = (j+1)%16
                let pane = j<8 && (i=1 || i=2 || (i=3 && (j<2 || j>5)))
                let color = if pane then glass elif j<8 then cream elif j=8 || j=15 then teal else petrol
                b.PolygonOutward([|a.[j];a.[k];c.[k];c.[j]|],center,color)
                if pane && (j%2=0 || j=7) then beam b a.[j] c.[j] 0.039 iron
                if j<8 && (i=1 || i=3) then beam b a.[j] a.[k] 0.049 cream
        b.PolygonOutward(rings.[0],v 0.0 0.0 -10.0,teal)
        b.Box(v 0.0 -0.47 -12.06,v 0.43 0.22 0.103,black)
        for x in -2..2 do b.Box(v (float x*0.154) -0.47 -12.17,v 0.032 0.154 0.014,steel)
        for side in sides do
            let p x y z = v (side*x) y z
            let stem,tip = p 0.9 1.79 -9.12,p 1.37 3.02 -9.60
            beam b stem tip 0.036 iron
            beam b stem (Vec3.lerp stem tip 0.36) 0.088 copper
            b.Box(tip,v 0.053 0.069 0.057,amber)
            let lamp z r = ProceduralMeshes.ring(12,side*1.58,-0.41,z,r,r)
            b.Loft([|lamp -11.63 0.32; lamp -11.04 0.44; lamp -10.29 0.51|],true,true,teal)
            socket b (p 1.58 -0.41 -11.64) (-Vec3.unitZ) 0.319 copper white
            socket b (p 1.94 -0.76 -9.84) (Vec3.unitX*side) 0.269 steel iron
        // Liniennummer 01, über der Stirnscheibe zwischen den beiden Fühlern.
        b.Box(v 0.0 2.15 -9.12,v 0.83 0.24 0.33,teal)
        display b (v 0.0 2.55 -9.31) -1.0 0.137
            [|"### .#."; "#.# ##."; "#.# .#."; "#.# .#."; "### ###"|]

    let private strut (b: MeshBuilder) side z =
        let p x y dz = v (side*x) y (z+dz)
        let hip,knee,ankle = p 1.96 -1.55 0.0,p 2.45 -2.91 0.34,p 2.67 -3.69 -0.03
        tube b (p 1.48 -1.55 0.0) (p 2.32 -1.55 0.0) 0.602 12 iron
        socket b (p 2.32 -1.55 0.0) (Vec3.unitX*side) 0.474 teal copper
        beam b hip knee 0.258 petrol
        beam b (p 2.19 -1.83 0.04) (p 2.47 -2.61 0.24) 0.285 cream
        tube b (p 2.11 -2.91 0.34) (p 2.78 -2.91 0.34) 0.335 10 iron
        for dz in [-0.235;0.235] do
            let shift = Vec3.unitZ*dz
            tube b (knee+shift) (ankle+shift) 0.094 8 steel
        b.Box(ankle,v 0.32 0.15 0.42,teal)
        for dz in [-0.34;0.34] do
            let toe = p 2.87 -3.95 (dz-0.03)
            beam b ankle toe 0.127 iron
            b.Box(toe,v 0.36 0.113 0.215,seal)
            b.Box(toe+Vec3.unitY*0.114,v 0.31 0.039 0.198,steel)

    let private pressureModule (b: MeshBuilder) i z =
        let ring dz r = ProceduralMeshes.ring(16,0.0,0.0,z+dz,r,r)
        let front,back = ring -1.29 2.49,ring 1.29 2.49
        b.Loft([|ring -1.66 2.26;front|],false,false,cream)
        b.Loft([|back;ring 1.66 2.26|],false,false,teal)
        let axis = v 0.0 0.0 z
        for j in 0..15 do
            let k = (j+1)%16
            let color =
                if j=0 || j=7 then petrol
                elif j<8 then cream
                elif j=8 || j=15 then teal
                else iron
            b.PolygonOutward([|front.[j];front.[k];back.[k];back.[j]|],axis,color)
        // Drei Falten zwischen den Druckschotten, darüber blanke Spannringe.
        let folds =
            [| yield ring -2.13 2.26
               for k in 0..6 do yield ring (-2.10+float k*0.072) (if k%2=0 then 2.15 else 2.31)
               yield ring -1.66 2.26 |]
        b.Loft(folds,false,false,seal)
        for dz in [-2.08;-1.68] do
            b.Loft([|ring (dz-0.054) 2.17; ring dz 2.34; ring (dz+0.052) 2.19|],false,false,iron)
        b.Loft([|ring -1.36 2.47;ring -1.30 2.537;ring -1.23 2.537;ring -1.19 2.486|],false,false,copper)
        IndustryMeshes.vent b (v 0.0 2.475 z) 0.58 0.74
        for side in sides do
            let p x y dz = v (side*x) y (z+dz)
            strut b side z
            let hose = [|p 1.68 1.78 -2.54; p 1.99 2.04 -2.22; p 1.99 2.04 -1.57; p 1.68 1.78 -1.11|]
            for a,c in Array.pairwise hose do beam b a c 0.078 (if a.Y=c.Y then ice else steel)
            // An den Gondeln liegen die Fenster in der oberen Schrägfläche.
            let raised = i=1 || i=2
            let door = i=0 || i=4
            if door then entry b side 2.49 (z-0.56) cream
            let normal,up =
                if raised then v (side*0.83147) 0.55557 0.0, v (-side*0.55557) 0.83147 0.0
                else v side 0.0 0.0,Vec3.unitY
            let window dz w paint =
                let basePoint = axis + Vec3.unitZ*dz + normal*(if raised then 2.44 else 2.494)
                let pane d h width color =
                    let at x y = basePoint + normal*d + Vec3.unitZ*x + up*y
                    b.PolygonOutward([|at -width -h; at width -h; at width h; at -width h|],axis,color)
                let at x y = basePoint + Vec3.unitZ*x + up*y
                ProceduralMeshes.armorPanel b
                    [|at -w -0.319; at w -0.319; at w 0.319; at -w 0.319|] normal 0.014 seal iron
                pane 0.028 0.255 (w-0.052) paint
                let strip y color =
                    let a = basePoint + normal*0.036 + up*y
                    let span = Vec3.unitZ*(w-0.064)
                    beam b (a-span) (a+span) 0.012 color
                strip 0.137 steel
                strip 0.221 (if i%2=0 then white else amber)
            if door then window 0.685 0.496 cabin
            else
                for k in -1..1 do window (float k*0.802) 0.381 (if i+k=2 then glass else cabin)
            if not raised then
                let center,length = if door then 0.68,0.544 else 0.0,1.204
                b.Box(p 2.454 -0.433 center,v 0.056 0.082 length,teal)
                b.Box(p 2.51 -0.435 center,v 0.015 0.018 length,cream)

    let private pod (b: MeshBuilder) (exit: Vec3) radius =
        let side = float (sign exit.X)
        let p x y z = v (side*x) y z
        let ring z r = ProceduralMeshes.ring(16,exit.X,exit.Y,z,r,r)
        for z in [-2.27;0.69] do
            b.Box(p 2.91 0.02 z,v 0.91 0.77 0.67,iron)
            b.Box(p 2.94 0.139 z,v 0.81 0.71 0.54,teal)
            beam b (p 2.32 0.87 z) (p 3.71 0.87 z) 0.052 copper
        b.Loft([|ring -3.68 1.32;ring -3.23 1.44;ring -2.63 1.63|],true,false,teal)
        b.Loft([|ring -2.63 1.63;ring 0.97 1.63|],false,false,cream)
        b.Loft([|ring 0.97 1.63;ring 1.34 1.49;ring 1.65 1.41;ring 1.70 1.00|],false,false,petrol)
        socket b (p 4.95 0.12 -3.68) (-Vec3.unitZ) 1.29 copper seal
        for z,r,color in [-3.23,1.45,copper; -2.32,1.69,iron; 0.56,1.69,teal; 1.46,1.51,copper] do
            b.Loft([|ring (z-0.116) (r-0.10);ring (z-0.064) r;ring (z+0.07) r;ring (z+0.116) (r-0.11)|],false,false,color)
        for z in [-1.57;0.10] do IndustryMeshes.vent b (p 4.95 1.77 z) 0.48 0.55
        b.Box(p 6.536 0.12 -0.84,v 0.062 0.302 1.36,petrol)
        for z in [-1.51;0.203] do b.Box(p 6.606 0.12 z,v 0.017 0.038 0.30,ice)
        drive b exit radius

    let sozialraupe () : MeshData =
        let b = MeshBuilder()
        cab b
        ShipHardpoints.raupeSections |> Array.iteri (pressureModule b)
        for i in 0..1 do
            let exit,r = sozialraupeDrives.[i]
            pod b exit r
        let tail,radius = sozialraupeDrives.[2]
        let ring z r = ProceduralMeshes.ring(16,0.0,0.0,z,r,r)
        b.Loft([|ring 10.78 2.26; ring 11.13 2.12; ring 11.34 1.77; ring 11.36 1.46|],false,false,teal)
        for side in sides do
            b.Box(v (side*1.93) 0.34 11.11,v 0.143 0.254 0.185,iron)
            b.Box(v (side*1.93) 0.34 11.304,v 0.109 0.187 0.024,red)
        for z in [11.53;11.81;12.09] do
            b.Loft([|ring (z-0.085) 1.49;ring z 1.94;ring (z+0.074) 1.53|],false,false,copper)
        drive b tail radius
        navigation b sozialraupeLights
        b.Build()
