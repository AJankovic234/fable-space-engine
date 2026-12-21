namespace SpaceEngine

open System

/// Lokale Besuchspunkte der Hütte. Der Anflug von +Z führt jeweils zur freien Mitte.
[<RequireQualifiedAccess>]
module OfenWorks =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private once = CivilStations.once
    let private coal = MeshColor.rgb 0.045 0.044 0.042
    let private iron = MeshColor.metal 0.18 0.195 0.212
    let private tin = MeshColor.metal 0.49 0.47 0.41
    let private rust = MeshColor.rgb 0.34 0.093 0.036
    let private brass = MeshColor.metal 0.79 0.436 0.107
    let private ochre = MeshColor.rgb 0.83 0.41 0.035
    let private enamel = MeshColor.rgb 0.78 0.73 0.57
    let private amber = MeshColor.glow 1. 0.39 0.036 0.94
    let private yellow = MeshColor.glow 1. 0.82 0.24 0.93

    // Ehrliches Pfund. An beiden Enden sitzt die Anzeige zwischen den Auslegern.
    // Die äußeren Seilzüge tragen die gestapelten Eichgewichte.
    let private portal = mesh (fun b ->
        b.Box(v 0. -70. 0.,v 87. 11. 14.,iron)
        b.Box(v 0. 69. 0.,v 130. 8. 9.,ochre)
        b.Box(v 0. 60. 0.,v 64. 2. 6.,coal)
        for s in sides do
            let p x y z = v (s*x) y z
            b.Box(p 73. -1. 0.,v 12. 73. 11.,iron)
            for y in [-54.;-31.;31.;54.] do
                b.Box(p 72. y 0.,v 15. 5. 14.,ochre)
                b.Box(p 56.8 y 0.,v 0.9 3. 10.,yellow)
            tube b (p 119. 69. -11.) (p 119. 69. 11.) 10. 16 coal
            tube b (p 119. 69. -12.) (p 119. 69. 12.) 5. 12 tin
            CivilStations.cylinder b (s*119.) 0. 78. 86. 3.1 amber
            for t in sides do
                beam b (p 81. 35. (7.*t)) (p 110. 64. (7.*t)) 3. iron
                tube b (p (119.+8.*t) 69. 0.) (p (119.+8.*t) 8. 0.) 1.05 8 tin
                beam b (p 32. 73. (6.*t)) (p 70. 94. (6.*t)) 2.2 iron
                beam b (p 70. 94. (6.*t)) (p 109. 73. (6.*t)) 2.2 iron
                beam b (p 70. 94. (6.*t)) (p 70. 73. (6.*t)) 2.5 ochre
                for i in -3..3 do
                    let y = float i*6.
                    beam b (p 63. (y-3.) (t*11.2)) (p 82. (y+3.) (t*11.2)) 1.6 ochre
            b.Box(p 119. -15. 0.,v 10. 26. 10.,coal)
            for i in 0..5 do
                b.Box(p 119. (5.-float i*8.) 0.,v 15. 3.2 12.,if i=0 then ochre else iron)
            IndustryMeshes.pipeRun b [|p 78. -60. 0.;p 97. -60. 0.;p 97. 41. 0.;p 82. 41. 0.|] 3.1 rust
        tube b (v 0. 89. -12.) (v 0. 89. 12.) 28. 32 iron
        tube b (v 0. 89. -13.) (v 0. 89. 13.) 25. 32 brass
        tube b (v 0. 89. -14.) (v 0. 89. 14.) 23. 32 coal
        for s in sides do
            let mark a r = v (r*sin a) (89.+r*cos a) (s*14.5)
            for i in -10..10 do
                let a = float i*0.2
                let major = i%5=0
                beam b (mark a (if major then 15. else 18.)) (mark a 22.) 0.82 (if major then yellow else enamel)
            beam b (mark -0.41 -5.) (mark -0.41 18.) 1.25 amber
            tube b (mark 0. 0.) (v 0. 89. (s*17.)) 3.5 12 brass
            for i in -8..8 do
                b.Box(v (float i*9.) -70. (s*14.1),v 2.4 (if i%4=0 then 8. else 4.) 0.65,ochre))

    let private rail = mesh (fun b ->
        for s in sides do
            b.Box(v 72. (10.*s) 0.,v 8. 3. 128.,iron)
            b.Box(v 64. (10.*s) 0.,v 0.7 1.1 128.,amber)
            b.Box(v 72. 0. (s*126.),v 10. 15. 4.,ochre)
            b.Box(v 72. 0. (s*130.),v 6. 2. 0.7,yellow)
        for i in -8..7 do
            let z = float i*16.
            beam b (v 76. -10. z) (v 76. 10. (z+8.)) 1.8 tin
            beam b (v 76. 10. (z+8.)) (v 76. -10. (z+16.)) 1.8 iron
        for i in -20..20 do
            let major = i%5=0
            b.Box(v 65. 0. (float i*6.),v 1. (if major then 10. else 7.) 0.8,if major then yellow else tin)
        b.Box(v 75. 0. 0.,v 14. 19. 17.,ochre)
        IndustryMeshes.socket b (v 61. 0. 0.) -Vec3.unitX 11. brass yellow
        for i in -3..3 do b.Box(v 89. 0. (float i*4.),v 2. 12. 1.1,coal))

    let scale : CivilStations.Part[] =
        [|part portal [|for z in sides -> frame (v 0. 0. (85.*z)) 0.|]
              [|box 0. -70. 0. 87. 11. 14.
                box 0. 68. 0. 130. 10. 10.
                box 0. 92. 0. 24. 23. 14.
                for s in sides do
                    box (73.*s) 0. 0. 15. 62. 12.
                    box (97.*s) -9. 0. 4. 51. 4.
                    box (119.*s) -15. 0. 15. 26. 12.|]
          part rail [|frame Vec3.zero 0.;frame Vec3.zero Math.PI|]
              [|box 72. 0. 0. 9. 13. 130.; box 75. 0. 0. 15. 19. 17.|]|]

    // Flüsterblech. Aus Schrott geschnittene Bahnen folgen einer Parabel
    // mit 97,5 m Brennweite. Zwischen den Blechen sieht man den rückwärtigen Korb.
    let private signal = MeshColor.glow 0.23 0.89 1. 0.96
    let private beacon = MeshColor.glow 1. 0.068 0.035 0.96
    let private aroundZ n : CivilStations.Frame[] =
        Array.init n (fun i ->
            {Offset=Vec3.zero; Attitude=Quat.fromAxisAngle Vec3.unitZ (2.*Math.PI*float i/float n)})
    let private depth r = -164.+r*r/390.
    let private reflector = mesh (fun b ->
        let scrap = [|tin; MeshColor.rgb 0.28 0.39 0.38; iron; tin; rust; MeshColor.rgb 0.52 0.5 0.43|]
        let pt r u dz = v (r*sin (u*Math.PI/16.)) (r*cos (u*Math.PI/16.)) (depth r+dz)
        for i in 0..4 do
            let r = 16.+27.*float i
            for j in -2..1 do
                let u = float j
                let edge = if i=4 && j=1 then r+12. else r+26.6
                let corners =
                    [|pt r (u+0.02) 0.; pt r (u+0.98) 0.
                      pt edge (u+0.98) 0.;pt edge (u+0.02) 0.|]
                b.Slab(corners,[|0.9;0.9;0.9;0.9|],Vec3.unitZ,scrap.[(i*7+j*j+2*i*j)%scrap.Length])
                beam b (pt r u -1.) (pt (r+27.) u -1.) 1.35 iron
                if (i+j)%3=0 then
                    beam b (pt (r+4.) u 1.1) (pt (r+4.) (u+1.) 1.1) 0.9 brass
                if i=4 then
                    beam b (pt 151. u 0.) (pt 151. (u+1.) 0.) 2.45 iron
                    if j=0 then beam b (pt 151. u 2.6) (pt 151. (u+1.) 2.6) 1.1 signal
            let spine d = pt d 0. ((d-151.)*0.24)
            beam b (spine r) (spine (r+27.)) 2.5 iron
            beam b (spine r) (pt (r+27.) 0. -1.) 1.55 rust
            beam b (spine r) (pt r 0. -1.) 1.45 tin)

    let private feedArm = mesh (fun b ->
        for s in sides do
            let foot = v (s*11.) 114. (depth 115.)
            beam b foot (v (s*5.) 6. -66.5) 1.65 iron
            tube b foot (foot+Vec3.unitZ*4.) 4.5 8 rust
        let point y = v 0. y (-66.5-(y-6.)*0.59)
        for i in 0..5 do
            let y = float i*18.+6.
            let w = 5.+float i
            beam b (point y-Vec3.unitX*w) (point (y+18.)+Vec3.unitX*(w+1.)) 0.92 tin
            beam b (point y+Vec3.unitX*w) (point (y+18.)-Vec3.unitX*(w+1.)) 0.92 iron
        tube b (v 5. 6. -64.) (v 11. 114. -127.) 0.78 8 brass)

    let private transmitter = mesh (fun b ->
        let axis a c r color = tube b (v 0. 0. a) (v 0. 0. c) r 24 color
        axis -203. -157. 24. iron
        axis -209. -201. 18. rust
        for z in [-199.;-189.;-179.;-169.] do axis z (z+3.) 27. tin
        axis -81. -61. 11. coal
        axis -80. -75. 15. brass
        axis -69. -64. 13. rust
        axis -61. -54. 5.5 signal
        // Zwei ungleich lange Richtantennen sitzen auf einer angeschweißten Kanzel.
        beam b (v 68. 114. -119.) (v 123. 76. -119.) 6. iron
        b.Box(v 94. 98. -116.,v 15. 12. 14.,rust)
        b.Box(v 94. 98. -101.,v 13. 4. 1.5,coal)
        for i in -2..2 do b.Box(v (94.+float i*5.) 98. -99.,v 1.55 2.5 0.65,signal)
        for x,y,z in [86.,143.,-111.;118.,123.,-109.] do
            let p h = v x h z
            beam b (v x (y-42.) -121.) (p (y-42.)) 3. iron
            tube b (p (y-42.)) (p y) 1.7 8 iron
            for j in 1..5 do
                let span = Vec3.unitX*(4.+float j*1.6)
                let c = p (y-float j*6.2)
                beam b (c-span) (c+span) 0.74 tin
            tube b (p (y-3.)) (p (y+2.)) 2.7 10 beacon)

    let radio : CivilStations.Part[] =
        [|part reflector (aroundZ 8)
              [|box 0. 41. -161. 21. 24. 7.
                box 0. 85. -146. 34. 23. 11.
                box 0. 126. -120. 49. 22. 16.|]
          part feedArm (aroundZ 3)
              [|for y in [24.;60.;96.] -> box 0. y (-66.5-(y-6.)*0.59) 10. 18. 11.|]
          part transmitter once
              [|box 0. 0. -183. 24. 24. 25.; box 0. 0. -68. 12. 12. 13.
                box 94. 98. -116. 16. 13. 15.; box 86. 126. -111. 3. 18. 3.
                box 118. 102. -109. 3. 22. 3.|]|]

    // Platz 38. Die Tragseile steigen zum Schachtzeichen hin an. Die Marken
    // wenden sich den Besuchern in der Gasse zu, links ungerade, rechts gerade.
    let private lamps =
        [|for i in 0..18 do
              for s in sides do
                  yield frame (v (54.*s) (14.-float i*1.5) (float i*12.-90.)) (-0.91*s)|]

    let private pitLamp = mesh (fun b ->
        let shaft a c r paint = tube b (v 0. a 0.) (v 0. c 0.) r 10 paint
        shaft 6. 11. 0.52 brass
        shaft 3.8 6.5 2.8 iron
        shaft 3.4 4.5 4. brass
        shaft -4. 3.4 3. (MeshColor.glow 1. 0.58 0.155 0.99)
        shaft -6. -4. 3.9 brass
        for i in 0..3 do
            let a = Math.PI*(float i+0.5)*0.5
            let p y = v (3.4*cos a) y (3.4*sin a)
            beam b (p -4.) (p 3.4) 0.35 coal
        shaft -9. -6. 0.52 brass
        // Achteckige Fahrmarke mit dunkler Öse.
        let outline w y = [|v -w y -0.5;v w y -0.5;v w y 0.5;v -w y 0.5|]
        b.Loft([|outline 2.2 -19.;outline 3.6 -17.6;outline 3.6 -10.;outline 2.2 -8.6|],true,true,brass)
        tube b (v 0. -10. -0.6) (v 0. -10. 0.6) 0.63 8 coal)

    // Auf den Marken stehen 01 bis 38, auf dem Schachtzeichen die 9.
    let private digits = [|0x3f;0x06;0x5b;0x4f;0x66;0x6d;0x7d;0x07;0x7f;0x6f|]
    let private strokes =
        [|-1.,2.,1.,2.; 1.,2.,1.,0.; 1.,0.,1.,-2.; 1.,-2.,-1.,-2.
          -1.,-2.,-1.,0.; -1.,0.,-1.,2.; -1.,0.,1.,0.|]
    let private stamp b point size digit =
        for i in 0..6 do
            if digits.[digit] &&& (1 <<< i) <> 0 then
                let x,y,u,w = strokes.[i]
                beam b (point (x*size) (y*size)) (point (u*size) (w*size)) (size*0.22) coal

    let private footbridge = mesh (fun b ->
        b.Box(v 0. -51. 18.,v 61. 4. 118.,iron)
        for i in -10..9 do
            let z = 18.+float i*12.
            b.Box(v 0. -46. (z+6.),v 61. 1.6 5.6,if i%3=0 then iron else coal)
        for s in sides do
            let p x y z = v (x*s) y z
            b.Box(p 36. -44. 18.,v 0.9 0.6 120.,brass)
            b.Box(p 58. -51. 18.,v 5. 8. 120.,coal)
            for x in [54.;61.] do
                tube b (p x 26. -98.) (p x -3. 134.) 0.95 8 brass
            for i in 0..6 do
                let z = float i*36.-90.
                let y = 25.-float i*4.5
                beam b (p 61. -45. z) (p 61. (y+1.) z) 1.85 iron
                beam b (p 61. y z) (p 53. y z) 1.3 brass
                beam b (p 61. -24. z) (p 43. -45. z) 1.65 iron
        for i in 0..lamps.Length-1 do
            let f = lamps.[i]
            let point offset x y = f.Offset + Quat.rotateVec3 f.Attitude (v (offset+x) (y-14.) 0.59)
            stamp b (point -1.6) 1.1 ((i+1)/10)
            stamp b (point 1.6) 1.1 ((i+1)%10))

    let private shaftSign = mesh (fun b ->
        b.Box(v 0. -48. -111.,v 47. 8. 14.,iron)
        b.Box(v 0. -39. -111.,v 38. 2. 12.,brass)
        for s in sides do
            let z = -112.+s*4.
            let p x y = v (s*(x+y)) (y-x) z
            beam b (p 0. -39.) (p 0. 40.) 4.8 rust
            beam b (p 0. -34.) (p 0. -19.) 5.3 brass
            let head a width = [|p a (35.-width);p a (35.+width)|]
            let edge = if s>0. then 0.8 else 7.
            let a,c = head -19. 7.,head 21. edge
            b.Slab([|a.[0];a.[1];c.[1];c.[0]|],[|7.;7.;7.;7.|],Vec3.unitZ,iron)
            beam b (p -18. 28.) (p -18. 42.) 2.2 tin
            tube b (p 0. 35.) (p 0. 35.+Vec3.unitZ*8.) 5. 12 brass
        tube b (v 0. 0. -111.) (v 0. 0. -98.) 22. 16 iron
        tube b (v 0. 0. -98.) (v 0. 0. -96.) 18. 16 brass
        stamp b (fun x y -> v x y -95.4) 6.9 9)

    let memorial : CivilStations.Part[] =
        [|part footbridge once
              [|box 0. -51. 18. 62. 7. 120.
                for s in sides do
                    for i in 0..6 do
                        let h = 35.-float i*2.25
                        box (61.*s) (h-45.) (float i*36.-90.) 2. h 2.|]
          part pitLamp lamps [|box 0. -4. 0. 3.8 14. 3.8|]
          part shaftSign once
              [|box 0. -48. -111. 47. 8. 14.;box 0. 0. -106. 20. 20. 11.
                for s in sides do
                    box (28.*s) -28. -112. 11. 11. 9.
                    box (24.*s) 43. -112. 13. 15. 11.
                    box (43.*s) 25. -112. 15. 13. 11.|]|]
