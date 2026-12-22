namespace SpaceEngine

open System

/// Die vier zivilen Außenanlagen haben weder einen Dock-Trigger noch einen
/// Handelsplatz. Alle Maße in Metern, Oberseite +Y, offene Stirnseite -Z.
/// Gleiche Sektoren eines Rings bzw. gleiche Arme teilen sich einen GPU-Puffer.
[<RequireQualifiedAccess>]
module CivilStations =
    type Solid =
        | Block of center: Vec3 * half: Vec3
        | Ball of center: Vec3 * radius: float
        | OrientedBlock of center: Vec3 * half: Vec3 * orientation: Quat

    type Motion = Fixed | Spin of float | Sweep of float | Shuttle of offset: Vec3 * speed: float | Roll of float
    type Frame = { Offset: Vec3; Attitude: Quat }
    type Part =
        { Mesh: unit -> MeshData
          Copies: Frame[]
          Solids: Solid[]
          Motion: Motion
          Glazed: bool }
    type Site =
        { Name: string; Role: string; Position: Vec3; Rotation: Quat
          Radius: float; Parts: Part[]; Lamps: Vec3[] }

    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private yaw a = Quat.fromAxisAngle Vec3.up a
    let internal frame p a = {Offset=p; Attitude=yaw a}
    let private circle count start p =
        Array.init count (fun i ->
            let a = start + tau*float i/float count
            frame (Quat.rotateVec3 (yaw a) p) a)
    let private radial count start = circle count start Vec3.zero
    let internal once = radial 1 0.
    let internal part mesh copies solids = {Mesh=mesh; Copies=copies; Solids=solids; Motion=Fixed; Glazed=false}
    let internal block x y z w h d = Block(v x y z,v w h d)
    let internal mesh build () =
        let b = MeshBuilder()
        build b
        b.Build()

    let private beam = ProceduralMeshes.beam
    let private rib = ProceduralMeshes.hullSection
    let private tube = IndustryMeshes.tube
    let private alloy = MeshColor.metal 0.39 0.398 0.39
    let private rail = MeshColor.metal 0.19 0.21 0.225
    let private black = MeshColor.rubber 0.026 0.031 0.038
    let private iron = MeshColor.rgb 0.076 0.093 0.11
    let private steel = MeshColor.rgb 0.162 0.183 0.193
    let private panel = MeshColor.rgb 0.29 0.29 0.269
    let private clay = MeshColor.rgb 0.39 0.36 0.305
    let private ivory = MeshColor.rgb 0.50 0.488 0.443
    let private ice = MeshColor.rgb 0.417 0.48 0.487
    let private rust = MeshColor.rgb 0.292 0.095 0.037
    let private orange = MeshColor.rgb 0.57 0.17 0.027
    let private yellow = MeshColor.rgb 0.57 0.348 0.07
    let private red = MeshColor.rgb 0.51 0.036 0.026
    let private green = MeshColor.rgb 0.12 0.198 0.157
    let private solar = MeshColor.metal 0.042 0.086 0.197
    let private glass = MeshColor.glass 0.036 0.118 0.145 0.105
    let private warm = MeshColor.glow 1. 0.51 0.12 0.91
    let private cold = MeshColor.glow 0.41 0.81 1. 0.84
    let private white = MeshColor.glow 0.85 0.94 1. 0.94
    let private warning = MeshColor.glow 1. 0.09 0.025 0.94

    let internal cylinder b x z y0 y1 r paint = tube b (v x y0 z) (v x y1 z) r 24 paint

    let private vertical x z y radius =
        ProceduralMeshes.ring(24,x,z,y,radius,radius) |> Array.map (fun p -> v p.X p.Z p.Y)

    /// Zwei oder mehr gedrehte Spanten mit gestuftem Durchmesser.
    let internal tower (b: MeshBuilder) x z rings color =
        b.Loft(rings |> Array.map (fun (y,r) -> vertical x z y r),true,true,color)

    let private cross (b: MeshBuilder) (p: Vec3) (along: Vec3) (up: Vec3) (normal: Vec3) r =
        let pt x y = p + (along*x+up*y)*r
        for x0,x1,y0,y1 in [-0.32,0.32,-1.,1.;-1.,-0.32,-0.32,0.32;0.32,1.,-0.32,0.32] do
            b.PolygonOutward([|pt x0 y0;pt x1 y0;pt x1 y1;pt x0 y1|],p-normal,red)

    // Hohlträger mit Diagonalstreben und Energieversorgung entlang der Z-Achse.
    let private lattice (b: MeshBuilder) x y z0 z1 w h count gauge =
        let p a c i = v (x+a*w) (y+c*h) (z0+(z1-z0)*float i/float count)
        for s in sides do
            for t in sides do beam b (p s t 0) (p s t count) gauge steel
            for i in 0..count do
                beam b (p s -1. i) (p s 1. i) (0.74*gauge) panel
                beam b (p -1. s i) (p 1. s i) (0.74*gauge) panel
                if i < count then
                    let a = if i%2=0 then 1. else -1.
                    beam b (p s a i) (p s -a (i+1)) (0.65*gauge) alloy
                    beam b (p a s i) (p -a s (i+1)) (0.62*gauge) rail
            tube b (p (s*0.52) 0. 0) (p (s*0.52) 0. count) (gauge*1.24) 8 (if s>0. then rust else steel)

    /// Vollflächige Front mit seitlichen Wartungsdeckeln und Fensterfries.
    let private housing (b: MeshBuilder) x y z w h d paint trim =
        let section k f = rib x (z+k*d) (w*f) (y-h*f) (y+h*f)
        let a,c = section -0.82 1.,section 0.82 1.
        AetherTrafficMeshes.shell b [|section -1. 0.84;a;c;section 1. 0.84|] paint panel steel iron
        let skin = AetherTrafficMeshes.panel b a c
        for face in [0;1;2;3;4;5;6;7] do
            for i in 0..3 do
                let color = if i=0 then trim elif face=4 then steel elif (i+face)%5=0 then clay else paint
                skin face (float i*0.25+0.006) (float i*0.25+0.244) 0.015 0.985 0.61 color iron
        for face in [2;6] do
            skin face 0.28 0.94 0.21 0.72 0.92 iron rail
            for i in 0..7 do
                let t = 0.30+float i*0.079
                skin face t (t+0.057) 0.36 0.57 1.18 (if i%3=0 then warm else glass) black
        IndustryMeshes.vent b (v x (y+h+0.67) (z+d*0.22)) (w*0.4) (d*0.31)

    /// Zwei ausgesteifte Flügel mit einzelnen Solarzellen und Querjochen.
    let private wings (b: MeshBuilder) y z span depth =
        for s in sides do
            let p x h d = v (x*s) (y+h) (z+d)
            beam b (p 0. 0. 0.) (p span 0. 0.) 2.12 steel
            tube b (p 21. 0. 0.) (p 38. 0. 0.) 5.2 12 alloy
            let width = (span-40.)/4.
            for k in 0..3 do
                let a = 40.+width*float k
                let c = a+width-2.
                for side in sides do
                    let d = side*depth
                    let center = p ((a+c)*0.5) 0. (d*0.53)
                    b.Box(center,v ((c-a)*0.5) 0.57 (depth*0.46),solar)
                    for x in [a;c] do beam b (p x 0. 0.) (p x 0. d) 0.83 alloy
                    for i in 1..4 do
                        let q = d*float i/4.
                        beam b (p a 0. q) (p c 0. q) (if i=4 then 0.82 else 0.61) rail
                    for i in 1..2 do
                        let x = a+(c-a)*float i/3.
                        beam b (p x 0. 0.) (p x 0. d) 0.62 steel
            b.Box(p span 1. 0.,v 1.8 1.9 2.5,warning)

    /// Gepanzerter Nabenbau mit Aussichtsgalerie und umlaufenden Wartungsringen.
    let private command (b: MeshBuilder) y radius paint trim =
        tower b 0. 0. [|y-6.,radius;y+6.,radius*1.02;y+22.,radius*0.81|] paint
        cylinder b 0. 0. (y+21.) (y+24.) (radius*0.87) iron
        tower b 0. 0. [|y+23.,radius*0.79;y+33.,radius*0.85|] glass
        tower b 0. 0. [|y+33.,radius*0.90;y+36.,radius*0.90;y+42.,radius*0.72|] paint
        let at i h r =
            let a = tau*float i/24.
            v (radius*r*cos a) (y+h) (radius*r*sin a)
        for i in 0..23 do
            beam b (at i 22. 0.79) (at i 33. 0.85) 0.78 steel
            if i%2=0 then beam b (at i 5. 1.02) (at i 20. 0.84) 1.52 trim
            if i%3=0 then beam b (at i 26. 0.82) (at ((i+1)%24) 26. 0.82) 0.65 cold
        cylinder b 0. 0. (y+41.) (y+46.) (radius*0.56) steel
        for s in sides do IndustryMeshes.vent b (v (s*radius*0.57) (y+42.) 0.) 4. 6.

    // Kurier in einer Bereitschaftsbucht. Ein klar erkennbarer Maßstab neben
    // den großen Hallen, ohne zusätzlichen fliegenden Kontakt oder Antriebseffekt.
    let private launch medic (b: MeshBuilder) =
        let coat = if medic then ivory else orange
        let trim = if medic then red else ivory
        let section z w h = rib 0. z w -4. h
        let rings = [|section -31. 3.8 0.;section -22. 6.7 4.8;section -9. 8. 7.
                      section -4. 8. 7.;section 17. 7.7 6.;section 25. 6. 4.|]
        AetherTrafficMeshes.shell b rings coat coat coat steel
        for face in [0;1;2;6;7] do
            AetherTrafficMeshes.panel b rings.[2] rings.[3] face 0. 1. 0. 1. 0.23 trim steel
        for face in [0;1;7] do
            AetherTrafficMeshes.panel b rings.[0] rings.[1] face 0.22 0.96 0.05 0.95 0.34 glass iron
        for s in sides do
            let x = s*8.7
            let p d = v x 0.5 d
            tube b (p 3.) (p 22.) 3.64 12 coat
            tube b (p 13.) (p 17.) 3.91 12 trim
            tube b (p 22.) (p 27.) 3.22 12 rail
            b.Slab([|v (s*6.) -1. -5.;v (s*18.) -1. 8.;v (s*18.) -1. 14.;v (s*6.) -1. 16.|],
                   [|1.;0.41;0.41;1.|],Vec3.up,coat)
            b.Box(v (s*4.) -5. 3.,v 0.85 1.3 13.,steel)
        if medic then cross b (v 0. 6.99 1.) Vec3.unitX Vec3.unitZ Vec3.up 3.5

    // HEPHAISTOS · vier Fachwerkarme, Kugeltanks und Vakuumschmelze
    let private foundryCore = mesh (fun b ->
        tower b 0. 0. [|-175.,15.;-150.,31.;-91.,42.;-69.,64.;32.,64.;46.,51.;78.,47.|] panel
        for y,r in [-154.,32.;-102.,44.;-64.,67.;-26.,67.;29.,68.;72.,51.] do
            cylinder b 0. 0. y (y+5.) r iron
            cylinder b 0. 0. (y+1.) (y+3.) (r+1.) rust
        cylinder b 0. 0. 77. 122. 34. warm
        for i in 0..15 do
            let a = tau*float i/16.
            let p r y = v (r*cos a) y (r*sin a)
            beam b (p 44. 69.) (p 38. 121.) 3.2 rail
            beam b (p 38. 121.) (p 27. 169.) 2.2 rust
            if i%2=0 then
                IndustryMeshes.pipeRun b [|p 31. -136.;p 49. -103.;p 68. -56.;p 68. 29.;p 43. 53.|] 2.35 steel
        tower b 0. 0. [|119.,41.;127.,39.;145.,32.;169.,25.;182.,16.|] clay
        for y,r in [111.,42.;136.,38.;158.,31.;177.,21.] do
            cylinder b 0. 0. y (y+4.) r steel
        IndustryMeshes.dome b (v 0. 181. 0.) 15. ivory
        IndustryMeshes.mast b (v 0. 193. 0.) 39. 4.
        IndustryMeshes.mast b (v 0. -168. 0.) -42. 3.)

    let private tankBank = mesh (fun b ->
        let o = v 0. -24. -107.
        IndustryMeshes.globe b o 45.6 ivory
        for y,r in [-54.,35.;-27.,46.5;-21.,46.5;2.,38.] do
            cylinder b 0. -107. y (y+3.) r (if y= -27. then rust else steel)
        cylinder b 0. -107. 16. 25. 17. rail
        cylinder b 0. -107. 24. 31. 12. clay
        for s in sides do
            beam b (v (s*42.) -34. -107.) (v (s*16.) -98. -31.) 3.5 rail
            beam b (v (s*42.) -28. -107.) (v (s*68.) 0. -82.) 2.3 steel
            tube b (v (s*51.) 0. -114.) (v (s*51.) 0. -66.) 8.4 12 steel
        IndustryMeshes.pipeRun b [|v 0. 27. -107.;v 0. 47. -107.;v 0. 47. -73.;v 0. 32. -51.|] 5.2 rust
        let lower = v 0. -92. -76.
        IndustryMeshes.globe b lower 26. panel
        cylinder b 0. -76. -93. -89. 26.8 iron
        tube b lower (v 0. -104. -34.) 9. 12 steel
        tube b (v 0. -69. -109.) (v 0. -82. -87.) 6. 12 rail)

    let private worksArm = mesh (fun b ->
        lattice b 0. 0. -347. -49. 18. 16. 12 1.94
        for z in [-288.;-218.;-143.;-70.] do
            b.Box(v 0. 0. z,v 21. 19. 3.,iron)
            b.Box(v 0. 0. z,v 21.5 19.5 1.62,clay)
            b.Box(v 0. 20. z,v 3. 1.5 1.55,warm)
        housing b 0. 0. -264. 34. 28. 44. clay yellow
        for s in sides do
            IndustryMeshes.pipeRun b [|v (s*18.) 23. -245.;v (s*14.) 20. -215.;v (s*14.) 20. -93.;v (s*14.) 12. -50.|] 2.16 rail
            IndustryMeshes.socket b (v (s*34.) 0. -264.) (Vec3.unitX*s) 14. rust black)

    let private freightPier = mesh (fun b ->
        housing b 0. -2. -371. 37. 33. 46. panel rust
        IndustryMeshes.socket b (v 0. 0. -416.) -Vec3.unitZ 26. steel black
        IndustryMeshes.socket b (v 0. 0. -424.) -Vec3.unitZ 14. yellow warm
        cylinder b 0. -370. 24. 36. 17. steel
        for s in sides do
            let p x = v (s*x) -6. -371.
            beam b (p 30.) (p 153.) 5.2 iron
            for i in 0..3 do
                let x = 56.+float i*28.
                IndustryMeshes.crate b (p x) 12.6 12.4 18. (if (i+int s)%3=0 then rust elif i%2=0 then green else clay)
                beam b (p (x-13.6)+Vec3.up*13.) (p (x+13.6)+Vec3.up*13.) 1.28 rail
            IndustryMeshes.chevrons b (v (s*19.-6.) -25. -417.3) Vec3.unitX Vec3.up -Vec3.unitZ 4 3. 5.
            b.Box(p 155.,v 3. 8. 4.,steel)
            b.Box(p 155.+Vec3.up*9.,v 2. 1.8 2.,warning))

    let private loader = mesh (fun b ->
        IndustryMeshes.latticeCrane b Vec3.zero (v 0. 49. -106.) 4.65 yellow
        for s in sides do
            let p = v (s*6.) 10. -106.
            beam b (v 0. 14. -106.) p 1.33 rail
            beam b p (p+v (-s*3.) -6. 0.) 1.11 alloy
        b.Box(v 0. 50. -106.,v 1.7 1.6 1.8,warning))

    let private foundryWing = mesh (fun b ->
        housing b 0. 0. -356. 24. 23. 32. panel steel
        wings b 0. -356. 215. 49.
        IndustryMeshes.socket b (v 0. 0. -388.) -Vec3.unitZ 15. panel glass
        for s in sides do
            let x = s*29.
            cylinder b x -191. -29. 61. 16. clay
            IndustryMeshes.dome b (v x 61. -191.) 16. ivory
            for y in [-22.;11.;52.] do cylinder b x -191. y (y+3.) 17.4 rail
            IndustryMeshes.pipeRun b [|v x 64. -191.;v x 83. -191.;v x 83. -226.;v x 21. -248.|] 3.5 steel
            for i in 0..4 do
                let z = -162.+float i*17.
                let a = v (s*29.) -13. z
                beam b (v (s*16.) -8. z) a 2.5 rail
                beam b a (a+v (s*14.) -76. 0.) 2.6 steel
                if i < 4 then
                    b.Slab([|a;a+Vec3.unitZ*17.;a+v (s*14.) -76. 17.;a+v (s*14.) -76. 0.|],
                           [|1.;1.;1.;1.|],Vec3.unitX,if i%2=0 then panel else iron))

    let private hephaistos =
        let across = Math.PI/2.
        [| part foundryCore once [|block 0. -12. 0. 58. 89. 58.;block 0. 124. 0. 34. 54. 34.
                                   block 0. -130. 0. 27. 48. 27.;block 0. 193. 0. 6. 38. 6.|]
           part tankBank (radial 4 (Math.PI/4.)) [|Ball(v 0. -24. -107.,46.);Ball(v 0. -92. -76.,26.)|]
           part worksArm (radial 4 0.) [|block 0. 0. -195. 18. 16. 148.;block 0. 0. -264. 34. 28. 44.|]
           part freightPier (radial 2 across) [|block 0. -2. -376. 36. 32. 48.;block 0. -6. -371. 156. 12. 18.|]
           { part loader [|frame (v -370. 36. 0.) 0.;frame (v 370. 36. 0.) Math.PI|]
                 [| yield block 0. 9. 0. 6. 9. 6.
                    for j in 0..5 do
                        let t = (float j+0.5)/6.
                        yield block 0. (20.+30.*t) (-106.*t) 4. 5. 9.
                    yield block 0. 31. -106. 3. 19. 3.
                    yield block 0. 10. -106. 7. 4. 3. |] with Motion=Sweep 0.49 }
           part foundryWing (radial 2 0.)
               [| yield block 0. 0. -356. 24. 23. 32.
                  yield block 0. 0. -356. 215. 2. 49.
                  for s in sides do
                      yield block (s*29.) 18. -191. 16. 49. 16.
                      yield block (s*36.) -51. -128. 8. 38. 34. |] |]

    // AESCULAP · festes Klinikdeck und beweglicher Innenring über den Speichen
    // Ein Ringsegment ist ein echter Trapezquerschnitt mit durchgehendem Gang.
    let private wedge (b: MeshBuilder) count r halfWidth y h paint trim =
        let slope = tan (Math.PI/float count)
        let at u radius level = v (radius*slope*u) (y+level) -radius
        let box u0 u1 r0 r1 h0 h1 color =
            let section level = [|at u0 r0 level;at u1 r0 level;at u1 r1 level;at u0 r1 level|]
            b.Hexahedron(Array.append (section h0) (section h1),color)
        let inner,outer = r-halfWidth,r+halfWidth
        box -1. 1. inner outer (-h*0.86) (h*0.86) iron
        box -0.99 0.99 (inner+2.) (outer-2.) -h h paint
        for sign in sides do
            let radius = r+sign*halfWidth
            let wall u0 u1 h0 h1 depth color =
                box u0 u1 (radius-sign*2.7) (radius+sign*depth) h0 h1 color
            wall -0.98 0.98 (-h*0.85) (-h*0.38) 0.54 panel
            wall -0.98 0.98 (h*0.16) (h*0.86) 0.68 paint
            wall -1. -0.90 (-h*0.86) (h*0.86) 1.38 trim
            for i in 0..5 do
                let t = -0.82+float i*0.29
                wall t (t+0.22) (-h*0.22) (h*0.02) 0.61 (if i%3=0 then cold else glass)
            let a = r+sign*(halfWidth-5.)
            box -0.99 0.99 (a-1.6) (a+1.6) h (h+1.49) trim
            box -0.99 0.99 (a-1.) (a+1.) (-h-1.) -h rail
        box -0.98 0.98 (r-halfWidth*0.62) (r+halfWidth*0.62) h (h+0.67) iron
        for k in 0..2 do
            let x = -0.96 + float k*0.64
            box x (x+0.606) (r-halfWidth*0.58) (r+halfWidth*0.58) (h+0.68) (h+1.12) (if k=1 then ice else paint)

    let private clinicCore = mesh (fun b ->
        tower b 0. 0. [|-185.,14.;-135.,25.;-98.,27.;-69.,51.;-42.,59.;14.,59.;27.,47.|] ivory
        for y,r in [-154.,23.;-108.,33.;-73.,52.;-37.,61.;9.,61.] do
            cylinder b 0. 0. y (y+4.) r iron
            cylinder b 0. 0. (y+3.) (y+5.) (r+1.) ice
        command b 20. 50. ivory ice
        tower b 0. 0. [|64.,26.;79.,19.;118.,14.;141.,10.|] ivory
        cylinder b 0. 0. 104. 109. 19. rail
        cylinder b 0. 0. 109. 113. 19.2 red
        IndustryMeshes.mast b (v 0. 139. 0.) 50. 5.
        for s in sides do
            IndustryMeshes.dish b (s*23.) 61. 0. 10.
            let p = v 0. -93. (s*42.)
            tube b (v 0. -93. 0.) p 14. 12 steel
            IndustryMeshes.socket b p (Vec3.unitZ*s) 16. red glass)

    let private clinicSpoke = mesh (fun b ->
        // Die hohen Übergänge enden vor der Laufbahn des Wohnrings.
        tube b (v 0. -16. -284.) (v 0. -16. -42.) 16. 16 ice
        for z in [-227.;-181.;-132.;-74.] do
            tube b (v 0. -16. (z-3.)) (v 0. -16. (z+3.)) 17.8 16 steel
        for s in sides do beam b (v (s*13.) -24. -231.) (v (s*13.) -24. -53.) 1.68 rail
        housing b 0. -2. -90. 20. 20. 29. ivory ice
        b.Box(v 0. 20. -93.,v 16. 1.77 17.,ivory)
        cross b (v 0. 21.9 -93.) Vec3.unitX Vec3.unitZ Vec3.up 13.
        cylinder b 0. -157. -9. 3. 16. steel
        // Querliegende Krankenschleuse am unteren Knoten.
        cylinder b 0. -54. -97. -30. 13. ice
        tube b (v 0. -82. -53.) (v 0. -82. -107.) 12. 14 ivory
        tube b (v 0. -82. -89.) (v 0. -82. -97.) 12.67 14 red
        IndustryMeshes.socket b (v 0. -82. -105.) -Vec3.unitZ 12.5 steel glass)

    let private clinicSector marked = mesh (fun b ->
        wedge b 32 258. 28. 0. 21. ivory ice
        if marked then
            b.Box(v 0. 0. -287.,v 18. 17. 1.6,ivory)
            cross b (v 0. 0. -288.7) Vec3.unitX Vec3.up -Vec3.unitZ 13.
            cylinder b 0. -258. 21.8 24.5 18.8 ivory
            cross b (v 0. 24.66 -258.) Vec3.unitX Vec3.unitZ Vec3.up 14.
        else
            for s in sides do beam b (v (s*19.) 22. -244.) (v (s*19.) 22. -271.) 0.92 rail)

    let private clinicWing = mesh (fun b ->
        tube b (v 0. -8. -388.) (v 0. -8. -272.) 19. 16 ivory
        for z in [-303.;-368.] do tube b (v 0. -8. (z-4.)) (v 0. -8. (z+4.)) 20.8 16 steel
        wings b -8. -345. 204. 39.
        IndustryMeshes.socket b (v 0. -8. -387.) -Vec3.unitZ 20. ice glass
        IndustryMeshes.mast b (v 0. 9. -370.) 29. 3.)

    let private clinicPier = mesh (fun b ->
        housing b 0. 0. -337. 25. 20. 60. ivory ice
        for s in sides do
            let p x = v (s*x) -7. -352.
            tube b (p 22.) (p 56.) 9.54 12 steel
            IndustryMeshes.socket b (p 54.) (Vec3.unitX*s) 12. red black
            beam b (p 38.+v 0. -4. 0.) (p 83.+v 0. -4. 0.) 1.61 iron
            b.Box(p 79.+v 0. -2. 0.,v 14. 1.5 25.,panel)
        cylinder b 0. -322. 19. 51. 12. ice
        cylinder b 0. -322. 42. 46. 12.35 red
        IndustryMeshes.dome b (v 0. 51. -322.) 11. glass
        IndustryMeshes.socket b (v 0. 0. -397.) -Vec3.unitZ 16. rail cold)

    let private aesculap =
        let corners = radial 4 0.
        let outer = radial 32 0.
        let arc = [|block 0. 0. -258. 25.5 21. 28.|]
        [| part clinicCore once [|block 0. -18. 0. 49. 69. 49.;block 0. -116. 0. 22. 67. 22.
                                  block 0. 99. 0. 15. 41. 15.;block 0. 162. 0. 3. 26. 3.|]
           part clinicSpoke corners [|block 0. -16. -147. 15. 16. 98.;block 0. -2. -90. 20. 22. 29.
                                      block 0. -84. -76. 13. 13. 32.|]
           part (clinicSector false) (outer |> Array.indexed |> Array.choose (fun (i,p) -> if i%4=0 then None else Some p)) arc
           part (clinicSector true) (radial 8 0.) arc
           // Starres Lager unterhalb der drehenden Wohnmodule.
           part (mesh (fun b -> IndustryMeshes.collar b (v 0. 1. 0.) Vec3.up 168. 22. 4. steel)) once [||]
           { part (mesh (fun b -> wedge b 24 157. 18. 19. 14. ice panel)) (radial 24 0.)
                 [|block 0. 17. -157. 21. 16. 18.|] with Motion=Spin 0.043 }
           part clinicWing (radial 2 0.) [|block 0. -8. -337. 19. 19. 57.;block 0. -8. -345. 204. 2. 39.|]
           part clinicPier (radial 2 (Math.PI/2.))
               [| yield block 0. 0. -339. 25. 20. 61.
                  yield block 0. 34. -322. 12. 24. 12.
                  for s in sides do
                      yield block (s*40.) -7. -352. 17. 10. 10.
                      yield block (s*77.) -9. -352. 17. 2. 25. |]
           part (mesh (launch true)) (circle 2 (Math.PI/2.) (v 79. -1. -352.)) [|block 0. 0. 0. 9. 6. 28.|] |]

    // ARKONA · vier geschützte Schnellstarthallen und äußere Bergearme
    let private rescueCore = mesh (fun b ->
        tower b 0. 0. [|-174.,10.;-141.,19.;-94.,21.;-67.,57.;-31.,68.;16.,68.;34.,60.|] steel
        for y,r in [-141.,21.;-80.,43.;-42.,68.;17.,70.] do
            cylinder b 0. 0. y (y+8.) r panel
            cylinder b 0. 0. (y+1.) (y+4.) (r+1.) orange
        command b 30. 62. panel orange
        IndustryMeshes.mast b (v 0. 75. 0.) 73. 6.
        for s in sides do
            IndustryMeshes.dish b (s*19.) 76. -10. 8.7
            beam b (v (s*16.) 70. 12.) (v (s*16.) 113. 12.) 1.16 rail
            b.Box(v (s*16.) 113. 12.,v 1.32 1.72 1.32,warning))

    let private rescueSpoke = mesh (fun b ->
        lattice b 0. 0. -168. -62. 13. 11. 5 1.54
        b.Box(v 0. 0. -110.,v 9. 9. 55.,steel)
        for i in 0..4 do
            let z = -73.-float i*20.
            b.Box(v 0. 11. z,v 12. 0.87 9.55,if i=3 then orange else panel)
            b.Box(v 0. 12. z,v 8.4 0.51 7.,steel)
            for s in sides do b.Box(v (s*13.) 12. z,v 0.92 0.81 2.2,warm))

    let private hangar = mesh (fun b ->
        // Die Front bleibt offen. Boden, Deck, Hallenrückwand und Pfeiler
        // umschließen die Bucht, auch in der Kollisionsgeometrie.
        let slice z = abs z*tan (Math.PI/8.)
        let deck y t color =
            let edge z s = v (s*slice z) y z
            b.Slab([|edge -162. -1.;edge -254. -1.;edge -254. 1.;edge -162. 1.|],[|t;t;t;t|],Vec3.up,color)
        deck -29. 5. rail
        deck 28. 7. panel
        b.Box(v 0. 0. -168.,v 66. 24. 7.,iron)
        for s in sides do
            let section z = rib (s*(slice z+56.)*0.5) z ((slice z-56.)*0.5) -31. 29.
            b.Loft([|section -162.;section -218.;section -254.|],true,true,steel)
            for i in 0..3 do
                let z = -175.-float i*21.
                let at w y = v (s*w) y z
                beam b (at 55. -25.) (at 55. 23.) 2.29 panel
                b.Box(at 52. 1.,v 0.85 11. 1.16,warm)
                b.Box(at 41. -23.8,v 2. 0.57 6.4,white)
                b.Box(at 38. 20.75,v 9. 0.54 1.62,warm)
            b.Box(v (s*80.) -2. -254.,v 22. 28. 2.,panel)
            b.Box(v (s*77.) -1. -256.,v 14. 19. 1.2,iron)
            b.Box(v (s*77.) -1. -257.2,v 11. 16. 0.7,steel)
            IndustryMeshes.chevrons b (v (s*77.-10.) -17. -258.) Vec3.unitX Vec3.up -Vec3.unitZ 5 4. 5.
            beam b (v (s*54.) 22. -256.) (v (s*54.) 38. -244.) 3. orange
            beam b (v (s*54.) 38. -244.) (v (s*54.) 38. -168.) 2.56 rail
            b.Box(v (s*51.) 0. -254.,v 1.62 19. 1.12,warm)
            b.Box(v (s*22.) -23.51 -213.,v 0.88 0.61 39.,yellow)
        for i in -2..2 do
            b.Box(v (float i*19.) 35. -208.,v 9.17 1.4 39.,if i=0 then clay else panel)
        b.Box(v 0. 36.68 -208.,v 21. 0.56 22.,ivory)
        cross b (v 0. 37.41 -208.) Vec3.unitX Vec3.unitZ Vec3.up 16.
        b.Box(v 0. 24. -254.,v 52. 2.1 1.54,orange)
        b.Box(v 0. 20.9 -254.,v 40. 0.86 1.43,warm)
        IndustryMeshes.chevrons b (v -50. -34. -254.1) Vec3.unitX Vec3.up -Vec3.unitZ 14 7.14 8.)

    let private rescueArmor = mesh (fun b ->
        wedge b 8 207. 45. 0. 34. panel rail
        for x in [-51.;51.] do
            IndustryMeshes.vent b (v x 35.65 -210.) 12. 19.
            IndustryMeshes.socket b (v x -4. -251.) -Vec3.unitZ 14. rail black
        b.Box(v 0. 0. -251.,v 23. 21. 4.,iron)
        IndustryMeshes.socket b (v 0. 0. -255.) -Vec3.unitZ 19. yellow rail
        for x in [-8.;8.] do beam b (v x 36. -170.) (v x 36. -247.) 1.42 orange)

    let private salvageArm = mesh (fun b ->
        let basePos,elbow,wrist = v 0. 0. -258.,v 0. 26. -307.,v 0. -3. -343.
        beam b basePos elbow 6.9 steel
        beam b (Vec3.lerp basePos elbow 0.17) (Vec3.lerp basePos elbow 0.82) 7.84 panel
        beam b elbow wrist 5.6 rail
        beam b (Vec3.lerp elbow wrist 0.16) (Vec3.lerp elbow wrist 0.79) 6.04 clay
        for s in sides do
            let offset = Vec3.unitX*(s*6.8)
            IndustryMeshes.ram b (basePos+offset) (Vec3.lerp elbow wrist 0.38 + offset) 2.45
            let knuckle = v (s*12.) -10. -354.
            beam b wrist knuckle 3.04 steel
            beam b knuckle (v (s*6.8) -22. -361.) 2.42 alloy
            IndustryMeshes.pin b knuckle Vec3.up 3.43
        IndustryMeshes.pin b elbow Vec3.unitX 9.2
        IndustryMeshes.pin b wrist Vec3.unitX 7.95
        b.Box(v 0. 31. -307.,v 4. 5.2 4.,orange))

    let private arkona =
        let exits,corners = radial 4 0.,radial 4 (Math.PI/4.)
        [| part rescueCore once [|block 0. -7. 0. 58. 72. 58.;block 0. -121. 0. 18. 51. 18.;block 0. 107. 0. 5. 41. 5.|]
           part rescueSpoke (radial 8 0.) [|block 0. 0. -111. 13. 12. 56.|]
           part rescueArmor corners [|block 0. 0. -207. 85. 34. 45.|]
           part salvageArm corners [|block 0. 11. -282. 9. 18. 26.;block 0. 12. -325. 8. 18. 19.;block 0. -10. -351. 13. 13. 10.|]
           part hangar exits [|yield block 0. 0. -168. 66. 26. 7.
                               for s in sides do
                                   yield block 0. (s*29.) -208. 84. 7. 46.
                                   yield block (s*73.) 0. -210. 18. 26. 46.|]
           part (mesh (launch false)) (circle 2 0. (v 0. -17. -235.)) [|block 0. 0. 0. 10. 6. 28.|] |]

    // ORBITAL-REDUX · vier achteckige Portale, freie Längsachse, seitlicher Arbeitsstand
    let private portal = mesh (fun b ->
        let ring z =
            [|-145.,124.;145.,124.;211.,58.;211.,-58.;145.,-124.;-145.,-124.;-211.,-58.;-211.,58.|]
            |> Array.map (fun (x,y) -> v x y z)
        let a,c = ring -11.,ring 11.
        for i in 0..7 do
            let j = (i+1)%8
            for r in [a;c] do beam b r.[i] r.[j] 2.92 panel
            let count = int (Vec3.distance a.[i] a.[j]/19.)
            let p (r: Vec3[]) k = Vec3.lerp r.[i] r.[j] (float k/float count)
            for k in 0..count-1 do
                beam b (p a k) (p c k) 1.7 steel
                let l,r = if k%2=0 then a,c else c,a
                beam b (p l k) (p r (k+1)) 1.26 alloy
            let center = Vec3.lerp a.[i] c.[i] 0.5
            b.Box(center,v 6. 6. 14.,iron)
            b.Box(center,v 6.7 6.7 6.8,clay)
            b.Box(a.[i]-Vec3.unitZ*3.4,v 2.45 2.45 1.,warm)
        for s in sides do
            beam b (v (s*146.) 117. 0.) (v (s*201.) 58. 0.) 3. iron
            b.Box(v (s*120.) 119. 0.,v 14. 4. 10.,steel)
            b.Box(v (s*120.) 114. 0.,v 10. 1.3 7.,white))

    let private dockWall = mesh (fun b ->
        for y in [-54.;54.] do lattice b 211. y -278. 278. 9. 9. 23 1.5
        for y in [-124.;124.] do
            beam b (v 145. y -282.) (v 145. y 282.) 3.5 rail
            beam b (v 140. y -279.) (v 140. y 279.) 2.2 rust
        for z in [-180.;0.;180.] do
            housing b 211. -15. z 23. 32. 55. steel yellow
            IndustryMeshes.socket b (v 234. -17. z) Vec3.unitX 17. panel black
            for d in [-62.;62.] do
                beam b (v 210. -54. (z+d)) (v 210. 54. (z+d)) 5.2 steel
                beam b (v 210. 54. (z+d)) (v 210. 14. z) 2.3 rail
            b.Box(v 181. -9. z,v 7. 21. 26.,rust)
            b.Box(v 173. -10. z,v 1.2 14. 22.,iron)
            for y in [-19.;-12.;-5.;2.] do b.Box(v 171.5 y z,v 0.68 1.45 18.,if y=2. then warm else panel)
            for k in [-1.;1.] do
                IndustryMeshes.crate b (v 211. 33. (z+k*23.)) 16. 15. 21. (if k>0. then clay else green)
        housing b 211. 0. -289. 24. 26. 37. ivory yellow
        IndustryMeshes.socket b (v 211. 0. -325.) -Vec3.unitZ 18. rust glass
        IndustryMeshes.chevrons b (v 191. -28. -320.) Vec3.unitX Vec3.up -Vec3.unitZ 8 5. 4.
        for z in [-129.;129.] do
            for x in [237.;261.] do
                cylinder b x z -33. 35. 11.6 panel
                IndustryMeshes.dome b (v x 35. z) 11.6 ivory
                beam b (v 210. -28. z) (v x -28. z) 4. iron
                tube b (v x 26. z) (v x 30. z) 12.21 12 rust
        // Querjoch mit senkrechten Solarflügeln, eigener Wartungszugang.
        beam b (v 210. 0. 85.) (v 364. 0. 85.) 7. steel
        for x in [310.;349.] do
            for s in sides do
                let cy = s*58.
                b.Box(v x cy 85.,v 18. 51. 1.12,solar)
                for f in [-18.;0.;18.] do
                    beam b (v (x+f) 0. 85.) (v (x+f) (s*110.) 85.) 1.44 alloy
                for i in 0..6 do
                    let y = s*(7.+float i*17.)
                    beam b (v (x-18.) y 85.) (v (x+18.) y 85.) 1.21 rail
        housing b 269. 0. 85. 24. 19. 30. panel rust)

    let private recoveryTools = mesh (fun b ->
        let p x y z = v x y z
        let a,e,g = p 178. 0. 0.,p 128. 21. 3.,p 98. -13. 0.
        beam b a e 5.42 yellow
        beam b e g 4.83 rust
        IndustryMeshes.ram b (a-Vec3.up*8.) (Vec3.lerp e g 0.49) 2.69
        for h in [a;e;g] do IndustryMeshes.pin b h Vec3.unitZ 7.
        for s in sides do
            let q = g+v -18. (s*13.) 0.
            beam b g q 3.18 steel
            beam b q (q+v -8. (-s*6.) 0.) 2.15 rail
        b.Box(g+v -10. 0. 0.,v 2.8 2.4 2.4,cold))

    let private repairBerth = mesh (fun b ->
        // Ein entkernter Erzschlepper sitzt in zwei Wiegen neben der Durchfahrt.
        for z in [-83.;81.] do
            beam b (v -211. -54. z) (v -88. -54. z) 5.7 steel
            for x in [-139.;-99.] do beam b (v x -55. z) (v x -32. z) 4. yellow
        housing b -119. -22. -82. 27. 23. 48. clay rust
        lattice b -119. -22. -42. 52. 19. 18. 5 1.76
        housing b -119. -22. 79. 29. 24. 37. panel green
        for s in sides do
            let x = -119.+s*15.
            tube b (v x -23. 111.) (v x -23. 144.) 11.34 14 steel
            IndustryMeshes.socket b (v x -23. 142.) Vec3.unitZ 11.6 rail black
        IndustryMeshes.socket b (v -119. -22. -128.) -Vec3.unitZ 14. rust black
        for z in [-180.;180.] do
            beam b (v -144. 124. z) (v 144. 124. z) 3.52 panel
            b.Box(v -32. 117. z,v 15. 7. 11.,yellow)
            for x in [-40.;-24.] do beam b (v x 115. z) (v x 79. z) 0.91 rail
            b.Box(v -32. 77. z,v 14. 2.24 5.74,rust)
            IndustryMeshes.chevrons b (v -46. 74.9 (z-5.8)) Vec3.unitX Vec3.up -Vec3.unitZ 7 4. 4.)

    let private dockPortals = [|-270.;-90.;90.;270.|]
    let private redux =
        let walls =
            [|for y in [-54.;54.] do
                  yield block 211. y 0. 10. 10. 278.
                  yield block 145. (y*124./54.) 0. 4. 4. 282.
              for z in [-180.;0.;180.] do yield block 206. 0. z 31. 47. 54.
              for z in [-129.;129.] do yield block 249. 0. z 24. 38. 13.
              yield block 211. 0. -289. 24. 26. 37.
              yield block 269. 0. 85. 24. 19. 30.
              yield block 329. 0. 85. 39. 110. 2.
              yield block 286. 0. 85. 78. 7. 7.|]
        let arches =
            [|for s in sides do
                  yield block 0. (s*124.) 0. 145. 4. 14.
                  yield block (s*211.) 0. 0. 4. 58. 14.
                  for t in sides do
                      for i in 0..3 do
                          let u = (float i+0.5)/4.
                          yield block (s*(145.+66.*u)) (t*(124.-66.*u)) 0. 10.7 10.7 14.|]
        let arms =
            [|for z in [-180.;0.;180.] do yield frame (v 0. 0. z) 0.
              for z in [-180.;180.] do yield frame (v 0. 0. z) Math.PI|]
        [| part portal (dockPortals |> Array.map (fun z -> frame (v 0. 0. z) 0.)) arches
           part dockWall (radial 2 0.) walls
           part recoveryTools arms [|block 151. 10. 0. 29. 14. 6.;block 110. 1. 0. 20. 18. 6.;block 85. -13. 0. 16. 13. 6.|]
           part repairBerth once [|yield block -119. -22. 9. 27. 23. 141.
                                   for z in [-83.;81.] do yield block -147. -50. z 61. 9. 6.
                                   for z in [-180.;180.] do
                                       yield block 0. 124. z 145. 5. 5.
                                       yield block -32. 99. z 15. 24. 10.|] |]

    // Die Hauptansicht zeigt jeweils zum Sektorhafen. Das Licht fällt von
    // oben auf die Arbeitsflächen, auch bei Anlagen oberhalb der Ekliptik.
    let internal placement (sector: SectorDef) name role position radius view parts lamps =
        let toward = Quat.lookRotation (position-sector.Outpost.Position) sector.Atmosphere.SunDir
        let face = Quat.lookRotation -view Vec3.up
        {Name=name; Role=role; Position=position; Rotation=toward*Quat.conjugate face
         Radius=radius; Parts=parts; Lamps=lamps}

    let private sites =
        Universe.sectors |> Array.map (fun sector ->
            let site name role position radius view parts lamps =
                Some (placement sector name role position radius view parts lamps)
            let tips count angle r y = circle count angle (v 0. y -r) |> Array.map (fun p -> p.Offset)
            match sector.Id with
            | "slag-refinery" ->
                site "Industriekomplex »Hephaistos«" "Raffinerie und Erzumschlag" (v 0. -1200. 200.) 485.
                     (v -0.75 0.62 -0.71) hephaistos (tips 4 0. 300. 24.)
            | "aether-relay" ->
                site "Klinikzentrum »Aesculap«" "Hospital und Verwaltung" ThetaLayout.clinic 450.
                     (v -0.75 0.72 -0.94) aesculap (tips 8 0. 258. 25.2)
            | "outer-belt" ->
                site "Rettungsstation »Arkona«" "Notrufleitung und Großbergung" (v 700. -1300. -2100.) 375.
                     (v -0.48 0.56 -1.) arkona (tips 4 (Math.PI/4.) 307. 37.)
            | "wracksaum" ->
                site "Wartungsbasis »Orbital-Redux«" "Recycling und Reparatur" (v -650. 1200. 200.) 490.
                     (v 0.68 0.55 -1.) redux [|for x in [-145.;145.] do for z in [-284.;284.] -> v x 124. z|]
            | _ -> None)

    let forSector index =
        if index < 0 || index >= sites.Length then None else sites.[index]

    let pose (site: Site) (copy: Frame) motion time =
        let q = site.Rotation*copy.Attitude
        let offset, rotation =
            match motion with
            | Fixed -> copy.Offset,q
            | Spin rate -> copy.Offset,q*yaw (time*rate)
            | Roll rate -> copy.Offset,q*Quat.fromAxisAngle Vec3.unitZ (time*rate)
            | Sweep arc -> copy.Offset,q*yaw (arc*sin (time*0.16))
            | Shuttle (delta,speed) -> copy.Offset + delta * sin (time*speed),q
        site.Position+Quat.rotateVec3 site.Rotation offset,rotation

    type View =
        { Site: Site
          Hulls: InstanceBatch[]
          Signals: InstanceBatch }

    let private populate site (part: Part) batch time =
        InstanceBatch.clear batch
        for copy in part.Copies do
            let p,q = pose site copy part.Motion time
            InstanceBatch.push batch p q Vec3.one 1. 1. 1. 0.

    /// Nur sichtbare Anlagen hochladen. Mehrere Gebäude können am selben Ort stehen.
    let create renderer (sectors: Site[][]) =
        let sprite = lazy (Renderer.createMesh renderer (ProceduralMeshes.glowSprite 16 4))
        sectors |> Array.mapi (fun sector -> Array.map (fun site -> site, lazy (
            let hulls = site.Parts |> Array.map (fun part ->
                let blend = if part.Glazed then Alpha else Opaque
                let batch = Renderer.createBatch renderer (Renderer.createMesh renderer (part.Mesh())) part.Copies.Length blend
                if part.Glazed then batch.Material <- -1.
                elif sector = NordermuendLayout.sector then batch.Material <- -3.
                elif sector = MuensterwallLayout.sector then batch.Material <- -3.
                elif sector = ThetaLayout.sector then batch.Material <- -2.
                batch.Shininess <-
                    if sector = NordermuendLayout.sector then 88.
                    elif sector = MuensterwallLayout.sector then 42.
                    elif sector = ThetaLayout.sector then 68.
                    else 36.
                batch.Specular <-
                    if sector = NordermuendLayout.sector then 0.64
                    elif sector = MuensterwallLayout.sector then 0.28
                    elif sector = ThetaLayout.sector then 0.46
                    else 0.31
                populate site part batch 0.
                batch)
            {Site=site;Hulls=hulls;Signals=Renderer.createBatch renderer sprite.Value site.Lamps.Length Additive})))

    let prepareWith (view: View) time camera size (lamp: int -> Vec3) =
        let site = view.Site
        for i in 0..site.Parts.Length-1 do
            let part = site.Parts.[i]
            if part.Motion <> Fixed then populate site part view.Hulls.[i] time
        InstanceBatch.clear view.Signals
        for i in 0..site.Lamps.Length-1 do
            let color = lamp i
            let p = site.Position+Quat.rotateVec3 site.Rotation site.Lamps.[i]
            InstanceBatch.push view.Signals p camera (Vec3.one*size) color.X color.Y color.Z 1.

    /// Schaltbare, fest montierte Beleuchtung ohne erneuten Mesh-Upload.
    let setLights (view: View) index enabled =
        let batch = view.Hulls.[index]
        if not enabled then InstanceBatch.clear batch
        elif batch.Count=0 then populate view.Site view.Site.Parts.[index] batch 0.

    let prepare (view: View) time camera =
        prepareWith view time camera (min 14. (view.Site.Radius*0.072)) (fun i ->
            let cycle = (time*0.64+float i*0.5)%1.
            let intensity = if cycle<0.12 || (cycle>0.21 && cycle<0.30) then 1. else 0.13
            Vec3(1.35*intensity,0.32*intensity,0.09*intensity))
