namespace SpaceEngine

open System

/// Feldversuche der alten Forschungsstationen von Bochummen.
[<RequireQualifiedAccess>]
module ThetaFields =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }
    let private rod (a:Vec3) (c:Vec3) r =
        CivilStations.OrientedBlock((a+c)*0.5,v r r (Vec3.length (c-a)*0.5),Quat.lookRotation (c-a) Vec3.up)

    let private black = MeshColor.rgb 0.027 0.041 0.063
    let private steel = MeshColor.metal 0.27 0.33 0.37
    let private white = MeshColor.rgb 0.84 0.87 0.85
    let private red = MeshColor.rgb 0.79 0.027 0.014
    let private copper = MeshColor.metal 0.93 0.29 0.061
    let private brass = MeshColor.metal 0.87 0.56 0.13
    let private warm = MeshColor.glow 1. 0.64 0.12 0.96
    let private ice = MeshColor.glow 0.64 0.96 1. 0.98
    let private blue = MeshColor.glow 0.15 0.42 1. 0.95
    let private mint = MeshColor.glow 0.12 1. 0.81 0.89

    // Durchgehendes Joch mit abgeschrägten Kanten und aufgenieteten Bändern.
    let private bend a r z = v (r*cos a) (-127.-r*sin a) z
    let private yoke = mesh (fun b ->
        let rib a =
            [|for r,z in [157.,-43.;173.,-59.;261.,-59.;277.,-43.;
                           277.,43.;261.,59.;173.,59.;157.,43.] -> bend a r z|]
        b.Loft([|for i in 0..24 -> rib (float i*Math.PI/24.)|],true,true,red)
        for i in [3;8;16;21] do
            let a = float i*Math.PI/24.
            for s in sides do
                beam b (bend a 156. (s*58.)) (bend a 278. (s*58.)) 5. steel
                for r in [168.;262.] do
                    tube b (bend a r (s*62.)) (bend a r (s*66.)) 4. 8 white
            for r in [157.;277.] do beam b (bend a r -60.) (bend a r 60.) 5. steel
        for x in [-217.;217.] do
            for s in sides do
                // Schwarz, weil ein rotes Plus auf dem weißen Pol wie das Rote Kreuz aussähe.
                box b x 194. (s*62.) 31. 6. 2. black
                if x>0. then box b x 194. (s*62.) 6. 31. 2. black)

    let private pole = mesh (fun b ->
        box b 0. 6. 0. 59. 133. 58. red
        box b 0. 144. 0. 67. 12. 67. steel
        box b 0. 196. 0. 63. 40. 62. white
        box b 0. 242. 0. 68. 6. 68. red
        for s in sides do
            let wire i =
                let a = float i*tau/16.
                v (78.*cos a) (s*(56.+float i*0.81)) (78.*sin a)
            for i in 0..79 do tube b (wire i) (wire (i+1)) 5.6 7 copper
            for y in [46.;129.] do
                tube b (v 0. (s*y-4.) 0.) (v 0. (s*y+4.) 0.) 85. 20 black
            for f in sides do
                box b (s*58.) 0. (f*58.) 4. 128. 4. white
        for x,d,r,c in [-57.,-74.,41.,steel;-74.,-82.,37.,copper;
                        -82.,-86.,32.,black;-86.,-88.,24.,ice] do
            tube b (v x 0. 0.) (v d 0. 0.) r 16 c)

    let private spark = mesh (fun b ->
        for s in sides do
            let bolt i = v (-89.-8.*abs (sin (float i*3.7+s))) (float i*8.) (s*20.+6.*cos (float i*5.))
            for i in -4..3 do tube b (bolt i) (bolt (i+1)) (if i%3=0 then 2. else 1.) 5 ice
            tube b (bolt 4) (v -78. 33. (s*18.)) 1. 5 blue)

    let magnet =
        let pair = [|frame (v -217. 0. 0.) Math.PI; frame (v 217. 0. 0.) 0.|]
        let arch =
            [|for i in 0..11 do
                  let a = (float i+0.5)*Math.PI/12.
                  yield CivilStations.OrientedBlock(bend a 217. 0.,v 60. 35. 58.,
                                                      Quat.fromAxisAngle Vec3.unitZ (-a))|]
        site "Polwender" "Zwischen den wechselnden Magnetpolen hindurchfliegen"
            (v -4430. 1780. -2510.) 425.
            [|part yoke once arch
              part pole pair
                  [|block 0. 57. 0. 62. 190. 62.;block -73. 0. 0. 15. 36. 36.
                    block 0. 89. 0. 78. 44. 78.;block 0. -89. 0. 78. 44. 78.|]
              {part spark pair [||] with Motion=CivilStations.Shuttle(v 0. 13. 0.,5.8)}|]
            [|for s in sides -> v (s*125.) 0. 0.|]

    // Versetzte Breitenkreise bilden das Drahtnetz. Am Nordpol fehlen
    // die letzten Dreiecke, so dass die Krone von oben erreichbar bleibt.
    let private circle r y a = v (r*cos a) y (r*sin a)
    let private step = tau/9.
    let private lattice =
        let rows = [|133.,257.;263.,116.;289.,-64.;225.,-198.;124.,-269.;0.,-295.|]
        let point j i =
            let r,y = rows.[j]
            circle r y ((float i+0.5*float (j%2))*step)
        [|for j in 0..4 do
              let a = point j 0
              yield a,point j 1,(if j=0 then 4. else 2.)
              yield a,point (j+1) 0,1.8
              if j<4 then yield a,point (j+1) (if j%2=0 then -1 else 1),1.8|]

    let private wires = mesh (fun b ->
        for a,c,r in lattice do
            tube b a c r 6 brass
            if a.Y=c.Y then
                tube b (a-Vec3.up*6.) (a+Vec3.up*6.) 6. 8 warm
                if a.Y>200. then beam b (a+Vec3.up*4.) (c+Vec3.up*4.) 1.1 mint)

    let private garden = mesh (fun b ->
        let moss = MeshColor.rgb 0.031 0.19 0.14
        let bark = MeshColor.rgb 0.28 0.12 0.055
        let rim y r =
            [|for i in 0..17 do
                  let a = float i*tau/18.
                  yield circle (r*(1.+0.08*sin (7.*a))) (y+5.*sin (3.*a)) a|]
        b.Loft([|rim -234. 28.;rim -178. 127.;rim -129. 174.;rim -110. 164.|],true,true,black)
        b.Loft([|rim -118. 166.;rim -106. 165.;rim -101. 74.|],false,true,moss)
        let trunk x y r = [|for i in 0..8 -> circle r y (step*float i)+v x 0. 0.|]
        b.Loft([|trunk 0. -115. 38.;trunk -13. -69. 24.;trunk 3. -32. 18.
                 trunk 0. 8. 9.;trunk 0. 47. 3.|],true,true,bark)
        for i in 0..8 do
            let a = float i*step
            let knee = circle 62. -94. a
            let root = circle 139. -108. (a+0.28)
            tube b (v -12. -76. 0.) knee 9. 7 bark
            tube b knee root 5. 6 bark
            tube b root (circle 177. -142. a) 3. 6 bark
            tube b (circle 177. -142. a) (circle 140. (-186.-48.*sin a) a) 2. 6 bark
            tube b (circle 22. -79. a) (circle 12. 4. (a+0.44)) 2. 5 mint
        for i in 0..30 do
            let a = float i*2.39
            let r = 83.+float ((i*11)%72)
            let stem = circle r (-86.+7.*cos a) a
            tube b (circle r -117. a) stem 1.4 5 moss
            for j in 0..3 do
                let petal = stem+circle 5. 6. (float j*Math.PI/2.)
                tube b stem petal 2.6 5 (MeshColor.glow 1. 0.12 0.52 0.83))

    let private frond = mesh (fun b ->
        let leaf = MeshColor.rgb 0.019 0.47 0.34
        let vein t = v (16.+138.*t) (13.+31.*sin (t*Math.PI)-6.*t) (14.*sin (t*4.))
        tube b (v 0. -29. 0.) (vein 0.) 7. 7 brass
        for i in 0..8 do
            let t = float i/9.
            let a,c = vein t,vein (t+1./9.)
            tube b a c (4.-2.9*t) 6 mint
            for s in sides do
                let edge = c+v 11. -10. (s*(12.+27.*sin (t*Math.PI)))
                let tip = edge+v 16. -19. (s*7.)
                b.Loft([|[|a;c;edge|];[|a-Vec3.up;c-Vec3.up;edge-Vec3.up|]|],true,true,leaf)
                b.Triangle(c,edge,tip,mint)
                b.Triangle(c,tip,edge,mint)
                tube b a edge 1.2 5 mint)

    let private house glazed = mesh (fun b ->
        let rib z = [|v -27. 0. z;v -27. 32. z;v 0. 48. z;v 27. 32. z;v 27. 0. z|]
        if glazed then
            b.Loft([|rib -47.;rib 47.|],true,true,MeshColor.glass 0.13 0.72 0.58 0.25)
        else
            box b 0. 0. 0. 30. 5. 49. steel
            for z in [-47.;-24.;0.;24.;47.] do
                let row = rib z
                for j in 0..3 do beam b row.[j] row.[j+1] 1.6 white
            for s in sides do
                box b (s*12.) 8. 0. 8. 3. 43. copper
                box b (s*25.) 30. 0. 1. 1. 46. warm)

    let cage =
        let copies n = [|for i in 0..n-1 -> frame Vec3.zero (tau*float i/float n)|]
        let beds = [|frame (v -110. -107. 16.) 0.14;frame (v 110. -107. -16.) 3.28|]
        site "Faradays Garten" "Von oben durch das Drahtnetz über die Baumkrone fliegen"
            (v 3130. -2120. -3970.) 315.
            [|part wires (copies 9) [|for a,c,r in lattice -> rod a c r|]
              part garden once
                  [|block 0. -160. 0. 109. 55. 109.;block 0. -43. 0. 21. 90. 21.
                    block 0. -134. 0. 156. 28. 65.;block 0. -134. 0. 65. 28. 156.|]
              part frond (copies 8) [|block 68. 18. 0. 55. 22. 34.;block 146. 7. 0. 27. 19. 28.|]
              part (house false) beds [|block 0. 19. 0. 27. 23. 47.|]
              {part (house true) beds [||] with Glazed=true}|]
            [|v 0. 135. 0.|]

    // Acht belegte Sektoren. Der neunte beginnt auf der positiven X-Achse.
    let private turnRate = 0.14
    let private roll a = Quat.fromAxisAngle Vec3.unitZ a
    let private edge x s = v x (s*0.332*x) 0.
    let private wing = mesh (fun b ->
        let cell = MeshColor.metal 0.027 0.113 0.45
        let indigo = MeshColor.metal 0.055 0.071 0.28
        let panel a c l r z =
            [|v a (l*a) z;v c (l*c) z;v c (r*c) z;v a (r*a) z|]
        let outline = panel 80. 374. -0.33 0.33
        b.Loft([|outline -6.;outline 6.|],true,true,steel)
        box b 218. 0. 0. 163. 6. 15. white
        box b 378. 0. 0. 5. 127. 11. white
        for s in sides do
            beam b (edge 75. s) (edge 380. s) 5. white
            beam b (edge 115. s+Vec3.unitZ*7.) (edge 376. s+Vec3.unitZ*7.) 1.8 ice
            beam b (edge 115. s-Vec3.unitZ*7.) (edge 376. s-Vec3.unitZ*7.) 1.8 ice
            box b 384. (s*68.) 0. 2. 55. 6. blue
            box b 218. 0. (s*16.) 143. 1.6 1.5 brass
            for i in 0..9 do
                let x = 81.+29.*float i
                for j in -3..2 do
                    let k = 0.108*float j
                    let tile = panel (x+1.) (x+28.) (k+0.004) (k+0.104) (s*6.6)
                    b.PolygonOutward(tile,Vec3.zero,if (i+j)%3=0 then indigo else cell)
                if i%3=0 then box b x 0. (s*8.) 1.6 (x*0.33) 1.6 white
            let mast = v 85. 0. (s*61.)
            beam b mast (v 211. 0. (s*15.)) 4. steel
            for f in sides do
                tube b mast (edge 273. f+Vec3.unitZ*(s*6.)) 1.8 6 copper
                box b 368. (f*110.) (s*10.) 10. 5. 4. warm)

    let private axle = mesh (fun b ->
        let disk z h r paint =
            tube b (v 0. 0. (z-h)) (v 0. 0. (z+h)) r 36 paint
        disk 0. 45. 82. steel
        for s in sides do
            disk (s*46.) 9. 88. white
            disk (s*61.) 7. 74. black
            disk (s*70.) 3. 68. blue
            disk (s*83.) 11. 57. white
            disk (s*98.) 5. 50. black
            disk (s*105.) 3. 38. ice
            disk (s*113.) 6. 29. brass
            for i in 0..17 do
                let a = step*float i*0.5
                let p r z = v (r*cos a) (r*sin a) (s*z)
                tube b (p 76. 54.) (p 57. 90.) 3.5 6 copper
                tube b (p 42. 101.) (p 42. 105.) 2.4 6 warm)

    let fan =
        let copies : CivilStations.Frame[] =
            [|for i in 1..8 -> {Offset=Vec3.zero;Attitude=roll (step*float i)}|]
        let panels =
            [|yield block 216. 0. 0. 163. 7. 15.
              for i in 0..5 do
                  let x = 105.+50.*float i
                  yield block x 0. 0. 25. (0.332*x) 8.
              for s in sides do
                  yield rod (edge 76. s) (edge 380. s) 5.
                  yield rod (v 85. 0. (s*61.)) (v 211. 0. (s*15.)) 5.|]
        let motion = CivilStations.Roll turnRate
        site "Pulsarfächer" "Durch den wandernden Schatten des fehlenden Flügels fliegen"
            (v 2170. 3110. -3770.) 415.
            [|{part axle once
                   [|block 0. 0. 0. 78. 78. 56.;block 0. 0. 0. 52. 52. 97.
                     block 0. 0. 0. 31. 31. 118.|] with Motion=motion}
              {part wing copies panels with Motion=motion}|]
            [|for s in sides -> v 0. 0. (s*124.)|]

    let gap time = fan.Position + Quat.rotateVec3 (roll (turnRate*time)) (v 240. 0. 0.)
    let all = [|magnet;cage;fan|]
