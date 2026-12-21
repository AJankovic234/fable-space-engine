namespace SpaceEngine

open System

/// Ein auseinandergerissenes Walzwerk. Die Schneise läuft längs Z.
[<RequireQualifiedAccess>]
module OfenScrap =
    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private sides = [|-1.;1.|]
    let private soot = MeshColor.rgb 0.048 0.041 0.039
    let private iron = MeshColor.metal 0.19 0.216 0.235
    let private silver = MeshColor.metal 0.52 0.53 0.49
    let private oxide = MeshColor.rgb 0.38 0.095 0.033
    let private copper = MeshColor.metal 0.81 0.325 0.108
    let private paint = MeshColor.rgb 0.91 0.54 0.055
    let private ember = MeshColor.glow 1. 0.19 0.02 0.76

    let private tilt roll yaw =
        Quat.fromAxisAngle Vec3.unitZ roll * Quat.fromAxisAngle Vec3.unitY yaw

    let private loose p roll yaw : CivilStations.Frame =
        { Offset=p; Attitude=tilt roll yaw }

    let private stand p : CivilStations.Frame =
        let q = tilt 0.43 0.29
        { Offset=Quat.rotateVec3 q p; Attitude=q }

    // Zwei offene Wangen mit ausgerissenen Zugankern und schräger Warnschraffur.
    let private cheek = mesh (fun b ->
        b.Box(v -444. 0. 0.,v 38. 251. 23.,iron)
        b.Box(v -303. 214. 0.,v 178. 34. 24.,oxide)
        b.Box(v -361. -212. 0.,v 123. 39. 25.,soot)
        for s in sides do
            let p x y z = v x y (s*z)
            b.Box(p -444. 0. 24.,v 19. 174. 3.,oxide)
            b.Box(p -305. 219. 25.,v 169. 13. 3.,soot)
            b.Box(p -365. -217. 26.,v 110. 12. 3.,paint)
            for i in 0..11 do
                let x = -461. + 27.*float i
                beam b (p x 207. 28.) (p (x+16.) 231. 28.) 6. (if i=9 || i=10 then oxide else paint)
            for y in [-148.;-103.;-58.;-13.;32.;77.;122.] do
                b.Box(p -447. y 27.,v 33. 5. 3.,if y=77. then paint else iron)
            for t in sides do
                beam b (p -419. (t*108.) 12.) (p -337. (t*189.) 12.) 11. silver
        for i in 0..4 do
            let y = float i*13.
            let x = -180.+29.*sin y
            let tip = v x (y-252.+11.*sin (y+2.)) (15.*cos y)
            beam b (v -243. (y-240.) 0.) tip 5. (if i%2=0 then iron else copper)
            b.Box(tip,v 1.5 4. 4.,ember))

    let private drive = mesh (fun b ->
        b.Box(v -447. 0. 0.,v 43. 245. 68.,iron)
        for s in sides do
            let y = s*67.
            tube b (v -520. y 0.) (v -395. y 0.) 58. 16 soot
            tube b (v -527. y 0.) (v -518. y 0.) 53. 16 paint
            tube b (v -541. y 0.) (v -524. y 0.) 30. 8 iron
            b.Box(v -354. (211.*s) 0.,v 84. 26. 71.,iron)
            for i in 0..4 do
                let x = -405.+30.*float i
                b.Box(v x (s*245.) 0.,v 6. 9. 104.,if i=0 then paint else silver)
                beam b (v x (s*181.) -83.) (v (x+26.) (s*181.) 83.) 5. oxide
            let pipe h = v -504. h (s*56.)
            tube b (pipe -195.) (pipe 174.) 8. 8 copper
            beam b (pipe 174.) (v -534. 218. (s*56.)) 7. copper
            for h in [-167.;-26.;84.;158.] do
                b.Box(pipe h,v 19. 6. 11.,iron))

    // Die hellen Kaliberringe lassen den dunklen Walzenkern in jeder Rille frei.
    let private roll = mesh (fun b ->
        let axle x = v x 0. 0.
        tube b (axle -148.) (axle 148.) 23. 16 iron
        tube b (axle -109.) (axle 109.) 52. 20 soot
        for i in -3..3 do
            let x = float i*25.
            tube b (axle (x-9.)) (axle (x+9.)) 61. 20 (if i=2 then iron else silver)
        for s in sides do
            let collar a d r color = tube b (axle (s*a)) (axle (s*d)) r 16 color
            collar 91. 107. 64. oxide
            collar 96. 103. 65. paint
            collar 108. 119. 39. copper
            collar 147. 150. 16. soot
            for i in 0..7 do
                let a = Math.PI*float i/4.
                b.Box(v (s*110.) (45.*cos a) (45.*sin a),v 3. 3. 3.,silver))

    // Die Spirale geht am Scheitel tangential in das geknickte Band über.
    let private coil = mesh (fun b ->
        let section x y dx dy =
            let point s z = v (x+s*dx) (y+s*dy) z
            [|point -1. -58.;point 1. -58.;point 1. 58.;point -1. 58.|]
        let rings =
            [|for i in 0..45 do
                  let a = Math.PI*float i/10.
                  let r = 43.+1.5*float i
                  section (r*cos a) (r*sin a) (5.*cos a) (5.*sin a)
              section -76. 111. 0. 5.
              section -147. 134. 2. 4.
              section -220. 170. 0. 5.
              section -285. 151. -2. 4.|]
        for i in 0..rings.Length-2 do
            let material =
                if i<20 then iron elif i=38 || i=46 then oxide
                elif i=43 then paint else silver
            b.Hexahedron(Array.append rings.[i] rings.[i+1],material)
            if i>=24 then
                for edge in [1;2] do
                    beam b rings.[i].[edge] rings.[i+1].[edge] 2. copper
        for i in 0..5 do
            let z = -49.+float i*19.
            beam b (v -282. 152. z) (v (-318.+25.*sin z) (142.+12.*cos z) z) 5. iron)

    let private girder = mesh (fun b ->
        for s in sides do
            b.Box(v 0. (s*19.) 0.,v 120. 4. 14.,if s>0. then paint else iron)
            for i in 0..7 do
                let x = -120.+30.*float i
                let y = if i%2=0 then 19. else -19.
                beam b (v x y (s*11.)) (v (x+30.) -y (s*11.)) 3. iron
            beam b (v 117. (s*19.) 0.) (v (156.+s*14.) (s*36.) 23.) 4. oxide
        for x in [-111.;-39.;62.] do
            b.Box(v x 0. 0.,v 7. 25. 16.,oxide))

    // Kleine, nicht massive Splitter. Ihre Verteilung bleibt auch nach dem Laden gleich.
    let private splinters = mesh (fun b ->
        let metals = [|iron;oxide;silver;paint;copper;iron;silver;soot|]
        for i in 0..183 do
            let n = float i
            let a = n*2.39996
            let r = 130.+float ((i*179)%438)
            let z = sin (n*8.13) * sqrt (730.*730.-r*r)
            let p = v (r*cos a) (r*sin a) z
            let q = tilt (n*0.71) (n*1.52)
            let u = Quat.rotateVec3 q Vec3.unitX * (5.+float (i%21))
            let w = Quat.rotateVec3 q Vec3.unitY * (3.+float (i%9))
            let color = metals.[i%metals.Length]
            if i%3=0 then
                beam b (p-u) (p+u) 2.6 color
            else
                b.Slab([|p-u-w;p+u-w;p+u*0.6+w;p-u+w|],[|1.;1.;1.;1.|],
                       Quat.rotateVec3 q Vec3.unitZ,color))

    let parts : CivilStations.Part[] =
        [|part cheek [|for s in sides -> stand (v 0. 0. (s*92.))|]
              [|box -444. 0. 0. 38. 251. 27.
                box -303. 214. 0. 178. 34. 28.
                box -361. -212. 0. 123. 39. 28.|]
          part drive [|stand Vec3.zero|]
              [|box -447. 0. 0. 47. 245. 68.
                box -516. 0. 0. 24. 122. 51.
                for s in sides do box -354. (s*213.) 0. 84. 32. 71.|]
          part roll [|stand (v -261. 67. 0.);stand (v -261. -67. 0.)
                      loose (v 217. 12. -252.) 1.14 -0.61|]
              [|box 0. 0. 0. 108. 57. 57.;box 0. 0. 0. 149. 23. 23.|]
          part coil [|loose (v 409. 162. 132.) 0.13 -0.36|]
              [|for s in sides do
                    box (s*68.) 0. 0. 29. 55. 58.
                    box 0. (s*72.) 0. 61. 32. 58.
                box -40. 111. 0. 40. 6. 58.
                box -112. 123. 0. 36. 13. 58.
                box -183. 152. 0. 36. 18. 58.
                box -253. 161. 0. 33. 11. 58.|]
          part girder [|loose (v 285. -294. 131.) 0.54 -0.67
                        loose (v 19. 410. -260.) -0.31 0.27
                        loose (v -201. 160. 390.) 0.87 0.67
                        loose (v -61. -246. -416.) -0.47 -0.78|]
              [|box 0. 0. 0. 120. 23. 14.|]
          part splinters CivilStations.once [||]|]
