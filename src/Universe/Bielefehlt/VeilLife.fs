namespace SpaceEngine

open System

/// Lebewesen und Resonanzphänomene im Nebel von Bielefehlt.
[<RequireQualifiedAccess>]
module VeilLife =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private polar a r y = v (r*cos a) y (r*sin a)
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private ball p r = CivilStations.Ball(p,r)
    let private tube = IndustryMeshes.tube
    let private glow = MeshColor.glow
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }

    let private pearl = glow 1. 0.90 0.61 0.99
    let private rose = glow 1. 0.12 0.44 0.92
    let private sky = glow 0.21 0.84 1. 0.96
    let private lilac = glow 0.63 0.30 1. 0.92
    let private gold = glow 1. 0.48 0.04 0.94
    let private aqua = glow 0.01 1. 0.73 0.94
    let private night = MeshColor.rgb 0.023 0.033 0.070

    let private bead (b:MeshBuilder) (p:Vec3) r paint =
        b.Loft([|for y,w in [-0.95,0.28;0.,1.;0.95,0.28] ->
                     [|for i in 0..5 -> p + polar (tau*float i/6.) (w*r) (y*r)|]|],true,true,paint)

    // Zwölf Lappen am gewellten Saum. Die Leuchtrippen und die transparente
    // Außenhaut bewegen sich zusammen, die innere Glocke im eigenen Rhythmus.
    let private bell glass = mesh (fun b ->
        let edge i j =
            let a = tau*float i/48.
            let t = float j/9.
            let r = 9.+206.*sin (t*1.75)+9.*cos (a*12.)*t*t
            polar a r (121.+172.*cos (t*Math.PI/2.)+11.*cos (a*12.)*t*t)
        if glass then
            b.Loft([|for j in 0..9 -> [|for i in 0..47 -> edge i j|]|],
                   true,false,MeshColor.glass 0.28 0.33 0.94 0.26)
        else
            bead b (v 0. 291. 0.) 14. pearl
            for i in 0..47 do
                tube b (edge i 9) (edge (i+1) 9) 2.7 6 sky
                if i%4=0 then
                    for j in 0..8 do
                        tube b (edge i j) (edge i (j+1)) (1.+float j*0.16) 5 lilac
                    for j in [5;7;9] do bead b (edge i j) (float j*0.64) pearl)

    let private heart = mesh (fun b ->
        CivilStations.tower b 0. 0. [|117.,23.;139.,72.;183.,98.;229.,70.;258.,12.|] lilac
        for i in 0..11 do
            let a = tau*float i/12.
            let p = polar a
            bead b (p 94. 164.) 21. (if i%2=0 then rose else sky)
            tube b (p 46. 138.) (p 113. 131.) 5. 8 pearl
            tube b (p 112. 131.) (p 185. 148.) 3. 6 rose)

    // Der Fächer bleibt auch bei maximalem Ausschlag an den Seiten der Glocke.
    let private threadPoint i =
        let t = float i
        v (191.+16.*sin (t*0.63)) (143.-22.*t) (13.*cos (t*0.85))

    let private thread = mesh (fun b ->
        let side i = threadPoint i + v (9.*cos (float i)) 0. (18.*sin (float i*0.57))
        for i in 0..19 do
            let p,q = threadPoint i,threadPoint (i+1)
            tube b p q (5.4-float i*0.21) 6 (if i%5=0 then pearl else sky)
            tube b (side i) (side (i+1)) 1.2 5 rose
            if i%4=2 then
                bead b p (8.-float i*0.22) lilac
                tube b p (side i) 1.3 5 pearl
        bead b (threadPoint 20) 4. pearl)

    let jelly =
        let pulse = CivilStations.Shuttle(v 0. 8. 0.,0.72)
        let folds =
            [|for y,h,r in [145.,27.,207.;195.,23.,190.;242.,24.,153.;279.,13.,83.] do
                  for i in 0..3 do
                      yield CivilStations.OrientedBlock(v 0. y 0.,v (r*0.92) h (r*0.38),
                                                        Quat.fromAxisAngle Vec3.up (float i*Math.PI/4.))|]
        let strands s =
            let copies = [|for a in [0.;Math.PI] do
                               for t in [0.23;0.71] -> frame (v 0. (if t>0.5 then 24. else 0.) 0.) (a+s*t)|]
            let stems = [|for i in 1..2..19 do
                              let p = threadPoint i
                              yield block p.X p.Y p.Z 10. 23. 11.|]
            {part thread copies stems with Motion=CivilStations.Sweep (s*0.09)}
        site "Schleierqualle" "Die Hülle zwischen den leuchtenden Fangfäden regenerieren"
            (v -4420. -2110. -1820.) 390.
            [|{part (bell false) once folds with Motion=pulse}
              {part heart once [||] with Motion=CivilStations.Shuttle(v 0. 14. 0.,0.94)}
              strands -1.
              strands 1.
              {part (bell true) once [||] with Motion=pulse;Glazed=true}|]
            [|for s in sides -> v (s*56.) 92. 0.|]

    // Flugfische mit gegabeltem Schwanz, langen Brustflossen und einer Laterne
    // am Stirnfaden. Die Nase weist in Flugrichtung, lokal nach −Z.
    let private schoolRate = 0.125
    let private pathRadius = 230.
    let private fish radius size paint copies =
        let p x y z = v (radius+size*x) (size*y) (size*z)
        let body = mesh (fun b ->
            let section z w h =
                [|for i in 0..9 do
                      let a = tau*float i/10.
                      yield p (w*cos a) (h*sin a) z|]
            b.Loft([|section -23. 1. 2.;section -13. 6. 8.;section 0. 5. 7.
                     section 15. 1.5 2.;section 21. 1. 1.|],true,true,night)
            for s in sides do
                let flank x = p (s*x)
                bead b (flank 5.6 2. -14.) (2.1*size) paint
                bead b (flank 7.1 2. -14.) size pearl
                for j in 0..4 do
                    bead b (flank (5.8-float j*0.8) -2. (float j*4.-7.)) (size*0.94) gold
                let root = flank 4. 1. -10.
                let fin =
                    [|flank 6. 2. -11.;flank 20. 6. -4.;flank 32. 8. 9.
                      flank 39. 6. 24.;flank 23. 5. 15.;flank 13. 3. 14.;flank 4. 2. 6.|]
                for i in 0..fin.Length-2 do
                    let a,c = fin.[i],fin.[i+1]
                    b.Triangle(root,a,c,paint)
                    b.Triangle(root,c,a,paint)
                    tube b root c (size*0.38) 5 pearl
                let fork = p 0. (s*12.) 35.
                b.Triangle(p 0. 0. 15.,fork,p 0. 0. 26.,paint)
                b.Triangle(p 0. 0. 26.,fork,p 0. 0. 15.,paint)
                tube b (p 0. 0. 15.) fork (size*0.75) 5 gold
            tube b (p 0. 6. -13.) (p 0. 15. -15.) (size*0.5) 5 paint
            tube b (p 0. 15. -15.) (p 0. 13. -23.) (size*0.5) 5 paint
            bead b (p 0. 13. -23.) (size*3.) pearl)
        let shape x y z w h d = CivilStations.Block(p x y z,v w h d * size)
        let solids =
            [|yield shape 0. 0. -5. 5.5 7. 17.
              yield shape 0. 0. 23. 1.5 6. 10.
              yield shape 0. 3. 1. 19. 2. 9.
              for s in sides do yield shape (s*27.) 6. 11. 8. 2. 7.|]
        {part body copies solids with Motion=CivilStations.Spin schoolRate}

    let shoal =
        let row offset y =
            [|for a in [0.71;1.22;1.81;2.65;3.15;3.53;4.56;5.25] ->
                  frame (v 0. (y+12.*sin (a*4.)) 0.) (offset-a)|]
        site "Laternenzug" "Vier Sekunden lang mit dem großen Laternenfisch schwimmen"
            (v 3080. 2510. 2230.) 348.
            [|fish pathRadius 2.2 gold once
              fish 185. 0.87 rose (row 0. -29.)
              fish 237. 1.15 sky (row -0.17 20.)
              fish 271. 0.75 gold (row -0.3 -17.)|]
            [|for i in 0..11 ->
                  polar (float i*tau/12.) (211.+39.*cos (float i*7.)) (46.*sin (float i*2.))|]

    let leader time =
        shoal.Position + Quat.rotateVec3 (Quat.fromAxisAngle Vec3.up (time*schoolRate)) (v pathRadius 0. 0.)

    // Aus einem unregelmäßigen Dreiecksnetz heben sich einzelne Schollen.
    // Zwischen den Bruchkanten bleibt der glühende Untergrund sichtbar.
    let private slate = MeshColor.metal 0.15 0.18 0.25
    let private crust = mesh (fun b ->
        let point i j =
            let a = tau*float (i%10)/10.+0.26*float (j%2)
            let t = Math.PI*float j/6.
            let r = sin t*(117.+15.*cos (a*3.+t)+9.*sin (a*7.-t*3.))
            polar a r (104.*cos t+0.12*r*sin (a*4.))
        let plate (a:Vec3) (c:Vec3) (d:Vec3) n =
            let center = (a+c+d)*(1./3.)
            let lift = 1.05+0.12*sin (float n*5.)
            let top p = (center+(p-center)*0.925)*lift
            let wall (x:Vec3) (y:Vec3) =
                b.PolygonOutward([|x*0.82;y*0.82;top y;top x|],center*0.9,night)
            b.TriangleOutward(a*0.82,c*0.82,d*0.82,Vec3.zero,aqua)
            wall a c
            wall c d
            wall d a
            b.TriangleOutward(top a,top c,top d,Vec3.zero,if n%4=0 then slate else night)
        for j in 0..5 do
            for i in 0..9 do
                let a,c = point i j,point (i+1) j
                let d,e = point i (j+1),point (i+1) (j+1)
                let n = 20*j+2*i
                if j>0 then plate a c d n
                if j<5 then plate d e c (n+1))

    let private chips = [|0.,209.,17.;0.25,218.,7.;0.41,204.,10.;0.60,212.,3.;1.71,190.,13.;2.1,199.,5.|]
    let private rubble = mesh (fun b ->
        for a,r,k in chips do
            let p = polar a r 0.
            let edge (t:float) = p + polar t (k*(1.+0.24*cos (t*3.))) (0.32*k*sin (t*2.))
            let tip = p+v (0.31*k) k 0.
            for i in 0..4 do
                let x,y = edge (tau*float i/5.),edge (tau*float (i+1)/5.)
                b.TriangleOutward(x,y,tip,p,if i%2=0 then slate else night)
                b.TriangleOutward(x,y,p-Vec3.up*k,p,night)
            tube b tip (edge a) 1.3 5 aqua
            for i in 1..3 do
                bead b (polar (a+float i*0.054) r 0.) (2.1-0.42*float i) sky)

    // Frei schwebende Staubspuren auf der nutzbaren Strömung. Die dünnen
    // Schweife zeigen entgegen der Drehrichtung, die festeren Brocken bleiben innen.
    let private dust = mesh (fun b ->
        for i in 0..28 do
            let a = tau*float i/29. + 0.045*sin (float i*3.)
            let r = 335.+44.*cos (float i*11.)
            let y = 31.*sin (float i*4.)
            let p j = polar (a+float j*0.032) r y
            let k = if i%4=0 then 3.6 else 1.8
            bead b (p 0) k pearl
            for j in 0..3 do
                tube b (p j) (p (j+1)) (k*(0.62-0.15*float j)) 5 (if j=0 then aqua else sky))

    let vortex =
        let orbit tilt speed =
            let plane : CivilStations.Frame =
                {Offset=Vec3.zero;Attitude=Quat.fromAxisAngle Vec3.unitZ tilt}
            let stones = [|for a,r,k in chips -> ball (polar a r 0.) k|]
            {part rubble [|plane|] stones with Motion=CivilStations.Spin speed}
        site "Gezeitenkern" "Dem Strudel auf einer waagerechten Kreisbahn folgen"
            (v -3210. 2620. -3230.) 390.
            [|{part crust once [|ball Vec3.zero 119.|] with Motion=CivilStations.Spin 0.075}
              {part dust once [||] with Motion=CivilStations.Spin 0.26}
              orbit 0.42 0.34
              orbit -0.61 -0.23|]
            [|for i in 0..5 -> polar (float i*tau/6.) 149. (24.*cos (float i*Math.PI))|]

    // Jede Nadel hat einen eigenen Grundton. Die Spitze bleibt fest, nur die
    // Lichtwellen um die Kristalle laufen auf und ab.
    let private crystals =
        [|v -171. -163. 0., v -246. 130. 0., 40., MeshColor.metal 0.62 0.06 0.21, rose
          v    0. -163. 0., v    0. 301. 0., 50., MeshColor.metal 0.08 0.36 0.69, sky
          v  175. -163. 0., v  244.  68. 0., 35., MeshColor.metal 0.72 0.31 0.04, gold|]

    let private needles = mesh (fun b ->
        let prism (foot:Vec3) (tip:Vec3) width face light =
            let axis = tip-foot
            let center = foot+axis*0.45
            let ring t r i = foot+axis*t+polar (float i*tau/6.) (width*r) 0.
            for i in 0..5 do
                let a,c = ring 0. 0.67 i,ring 0. 0.67 (i+1)
                let d,e = ring 0.24 1. i,ring 0.24 1. (i+1)
                let f,g = ring 0.78 0.72 i,ring 0.78 0.72 (i+1)
                b.PolygonOutward([|a;c;e;d|],center,if i%2=0 then face else slate)
                b.TriangleOutward(d,e,g,center,face)
                b.TriangleOutward(d,g,f,center,if i%3=0 then light else face)
                b.TriangleOutward(f,g,tip,center,if i%2=0 then light else face)
                tube b f tip (width*0.036) 5 pearl
                tube b d f (width*0.031) 5 light
        for foot,tip,width,face,light in crystals do
            prism foot tip width face light
            for s in sides do
                let root = foot+v (s*29.) 0. (s*18.)
                prism root (root+v (s*57.) (width*2.7) (s*17.)) (width*0.39) face light)

    let private outcrop = mesh (fun b ->
        let ring x y r =
            [|for i in 0..8 do
                  let a = tau*float i/9.
                  let k = r*(1.+0.19*sin (x*0.7+a*3.))
                  yield v x (y+k*cos a) (k*sin a*1.35)|]
        b.Loft([|ring -252. -167. 13.;ring -185. -172. 51.;ring -99. -169. 30.
                 ring -16. -193. 78.;ring 92. -180. 39.;ring 183. -166. 51.
                 ring 251. -181. 9.|],true,true,slate)
        for i in -4..4 do
            let x = float i*45.
            let y = -221.-25.*cos (x*0.071)
            let inside = v x -180. 0.
            for j in 0..5 do
                let p k = inside+polar (float k*tau/6.) 40. 0.
                b.TriangleOutward(p j,p (j+1),v (x-19.) y 11.,inside-Vec3.up*5.,night))

    let private resonance light = mesh (fun b ->
        for i in 0..2 do
            let r = 51.+float i*10.
            let p j =
                let a = float j*tau/24.
                polar a r (11.*sin (2.*a)+15.*float i)
            for j in 0..23 do
                if (j+2*i)%8<>0 then tube b (p j) (p (j+1)) 0.84 5 light
                else bead b (p j) 2. pearl)

    let chimes =
        let solids =
            [|for foot,tip,width,_,_ in crystals do
                  let d = tip-foot
                  let q = Quat.fromAxisAngle Vec3.unitZ (atan2 (-d.X) d.Y)
                  for t,h,r in [0.38,0.38,0.81;0.86,0.10,0.43] do
                      yield CivilStations.OrientedBlock(foot+d*t,v (width*r) (Vec3.length d*h) (width*r),q)
                  for s in sides do
                      let length = width*2.7
                      let side = Quat.fromAxisAngle Vec3.unitZ (atan2 (-s*57.) length)
                      yield CivilStations.OrientedBlock(foot+v (s*57.) (length*0.5) (s*26.),
                                                        v 13. (length*0.52) 14.,side)|]
        site "Singende Nadeln" "Die Spitzen der drei Klangkristalle einzeln anvisieren"
            (v 1600. -3080. -3760.) 360.
            [|yield part outcrop once
                  [|block 0. -185. 0. 234. 36. 47.;block -16. -199. 0. 51. 66. 85.
                    block -185. -175. 0. 41. 47. 59.;block 183. -173. 0. 41. 45. 58.|]
              yield part needles once solids
              for foot,tip,width,_,light in crystals do
                  let crown = frame (foot+(tip-foot)*0.71) 0.
                  yield {part (resonance light) [|crown|] [||] with
                             Motion=CivilStations.Shuttle(v 0. 18. 0.,width*0.04)}|]
            [|for _,tip,_,_,_ in crystals -> tip+v 0. 0. 20.|]

    let all = [|jelly;shoal;vortex;chimes|]
