namespace SpaceEngine

open System

/// Außenposten jenseits der befahrenen Hafenarme.
[<RequireQualifiedAccess>]
module EchoFrontier =
    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private frame = CivilStations.frame
    let private box = CivilStations.block
    let private tube = IndustryMeshes.tube
    let private beam = ProceduralMeshes.beam
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private steel = MeshColor.metal 0.24 0.30 0.313
    let private seam = MeshColor.rgb 0.051 0.068 0.078
    let private patina = MeshColor.metal 0.09 0.379 0.35
    let private teal = MeshColor.rgb 0.045 0.255 0.258
    let private oxide = MeshColor.rgb 0.41 0.132 0.073
    let private bone = MeshColor.rgb 0.69 0.632 0.48
    let private copper = MeshColor.metal 0.59 0.31 0.133
    let private hazard = MeshColor.rgb 0.89 0.467 0.068
    let private glass = MeshColor.glass 0.04 0.086 0.109 0.035
    let private warm = MeshColor.glass 1. 0.59 0.215 0.76
    let private amber = MeshColor.glow 1. 0.38 0.053 0.83
    let private signal = MeshColor.glow 0.16 0.93 0.884 0.84

    // Ein gemeinsames Netz für beide Wände und die gebrochenen Stirnflächen.
    // Der Sektor 0 schließt an 19 an, auch bei den unregelmäßigen Bruchkanten.
    let private spokes = 20
    let private angle i = tau*float (i%spokes)/float spokes
    let private polar a r z = v (r*cos a) (r*sin a) z
    let private rockPoint outer i j =
        let a = angle i
        let k = float j-4.
        let wobble = sin (a*7.+k*13.4) + cos (a*9.-k*2.7)
        let z = 84.*k+11.*wobble
        let inner = 157.+1.4*k*k+13.*cos (a*4.-k*0.68)-10.*wobble
        let r =
            if outer then max (inner+38.) (341.-6.9*k*k+19.*sin (a*3.+k*0.49)+13.*wobble)
            else inner
        polar (a+0.026*wobble) r z

    let private basalt = mesh (fun b ->
        let stone =
            [|MeshColor.rgb 0.103 0.092 0.090;MeshColor.rgb 0.164 0.134 0.114
              MeshColor.rgb 0.124 0.116 0.114;MeshColor.rgb 0.222 0.159 0.117
              MeshColor.rgb 0.079 0.081 0.087;MeshColor.rgb 0.15 0.143 0.135|]
        let ore = MeshColor.metal 0.375 0.71 0.603
        let split (a:Vec3) (c:Vec3) (d:Vec3) (e:Vec3) (inside:Vec3) seed =
            let center = (a+c+d+e)*0.25
            let n = Vec3.normalize (center-inside)
            let crest = center+n*(float (seed%19)-3.)+(c-a)*(0.04*float (seed%9-4))
            let edges = [|a;c;d;e|]
            for h in 0..3 do
                let p,q = edges.[h],edges.[(h+1)%4]
                b.TriangleOutward(p,q,crest,inside,stone.[(seed+5*h)%stone.Length])
                if (seed+h)%7=0 then
                    // Eine dünne Erzader folgt der Facette statt über der Wand zu schweben.
                    let vein t = Vec3.lerp p q t + n*0.32
                    b.TriangleOutward(vein 0.32,vein 0.41,crest+n*0.32,inside,copper)
                    b.TriangleOutward(vein 0.41,vein 0.49,crest+n*0.32,inside,ore)
        for i in 0..spokes-1 do
            let a = angle i+Math.PI/float spokes
            for j in 0..7 do
                let inside = polar a 214. (84.*(float j-3.5))
                for outer in [false;true] do
                    let p = rockPoint outer
                    split (p i j) (p (i+1) j) (p (i+1) (j+1)) (p i (j+1)) inside
                          (31*i+19*j+(if outer then 7 else 0))
            for j in [0;8] do
                let s = if j=0 then -1. else 1.
                let inner,outer = rockPoint false,rockPoint true
                let inside = polar a 202. (s*261.)
                split (inner i j) (inner (i+1) j) (outer (i+1) j) (outer i j) inside (i*37+j)
                // Bündel polygonaler Basaltsäulen, am Mund der Röhre abgebrochen.
                for k in 0..3 do
                    let seed = 41*i+17*k+3*j
                    let u = a+(float k-1.5)*0.076
                    let p = polar u (194.+float (seed%29)) (s*303.)
                    let r = 9.+float (seed%8)
                    let lip = 351.+float (seed%33)
                    let ring z radius =
                        ProceduralMeshes.ring(6,p.X,p.Y,s*z,radius,radius)
                    b.Loft([|ring 302. r;ring (lip-7.) r;ring lip (r*0.71)|],false,true,stone.[seed%6])
                    if seed%3=0 then
                        let c = p+Vec3.unitZ*(s*(lip-305.))
                        tube b c (c+Vec3.unitZ*(s*13.)) (r*0.46) 5 ore)

    // Ein aufgegebener Kernbohrer mit abgedeckter Winde und schmalem
    // Wartungssteg. Nur der alte Messgeber an der inneren Kante meldet sich.
    let private bore = mesh (fun b ->
        b.Box(v 145. -18. 0.,v 43. 4. 67.,steel)
        b.Box(v 103. -17. 0.,v 2. 4. 68.,hazard)
        for s in sides do
            let z = 60.*s
            beam b (v 105. -21. z) (v 178. -76. z) 4. oxide
            tube b (v 137. -18. z) (v 137. 44. z) 2. 8 copper
            beam b (v 137. 43. z) (v 178. 43. z) 2.1 steel
            beam b (v 137. 43. z) (v 124. 38. z) 1.6 hazard
            b.Box(v 124. 37. z,v 3. 2. 5.,glass)
        b.Box(v 146. 1. 30.,v 25. 15. 23.,teal)
        b.Box(v 147. 17. 30.,v 29. 2. 26.,bone)
        for i in 0..4 do
            let z = 13.+float i*8.
            b.Box(v 121. 5. z,v 1. 6. 3.4,glass)
            b.Box(v 121. -7. z,v 1. 4. 3.4,if i=3 then oxide else patina)
        let axis x = v x 3. -32.
        tube b (axis 111.) (axis 193.) 8. 12 steel
        for i in 0..6 do
            let x = 119.+float i*7.
            tube b (axis x) (axis (x+3.)) 11. 10 (if i%2=0 then hazard else seam)
        for x in [118.;148.] do
            b.Box(v x -8. -32.,v 5. 8. 16.,oxide)
            tube b (axis x) (axis (x+4.)) 13. 12 patina
        IndustryMeshes.pipeRun b [|axis 115.;v 111. 20. -32.;v 123. 26. 20.;v 132. 15. 20.|] 2. copper
        for i in -5..5 do
            let z = float i*12.
            b.Box(v 104. -9. z,v 0.7 5. 0.7,steel)
        b.Box(v 104. -4. 0.,v 0.7 0.7 61.,bone)
        b.Box(v 104. -3. 0.,v 4. 11. 5.,oxide)
        b.Box(v 100. 0. 0.,v 1. 3. 3.,amber)
        for s in sides do
            for t in sides do
                let p x y = v (s*x) y (t*326.)
                tube b (p 132. 0.) (p 207. 0.) 5. 8 steel
                for x in [138.;151.;164.] do tube b (p x 0.) (p (x+5.) 0.) 6. 8 hazard
                b.Box(p 132. 0.,v 5. 20. 6.,teal)
                b.Box(p 127. 0.,v 1. 16. 5.,amber))

    let cavern : CivilStations.Site =
        let shell =
            [|for i in 0..spokes-1 do
                  let a = angle i+Math.PI/float spokes
                  for j in 0..3 do
                      let mean outer =
                          let radial k h = Vec3.dot (polar a 1. 0.) (rockPoint outer k h)
                          let sample h = radial i h + radial (i+1) h
                          let h = j*2
                          (sample h+2.*sample (h+1)+sample (h+2))/8.
                      let lo,hi = mean false-5.,mean true
                      let center = polar a ((hi+lo)*0.5) (168.*(float j-1.5))
                      yield CivilStations.OrientedBlock(center,v ((hi-lo)*0.5) 39. 86.,Quat.fromAxisAngle Vec3.unitZ a)
                  for s in sides do yield box (208.*cos a) (208.*sin a) (s*351.) 25. 25. 24.|]
        { Name="Basalthöhle"; Role="Die Bohrstelle an der Höhlenwand untersuchen"
          Position=EchoLayout.cavern; Rotation=Quat.identity; Radius=475.
          Parts=[|part basalt once shell
                  part bore once
                      [|box 143. -17. 0. 42. 5. 68.;box 103. 0. 0. 4. 7. 5.
                        box 146. 2. 30. 26. 17. 24.;box 136. 4. -32. 25. 17. 14.
                        for s in sides do
                            box 139. 12. (s*60.) 6. 32. 5.
                            for t in sides do
                                box (s*173.) 0. (t*326.) 39. 6. 6.
                                box (s*132.) 0. (t*326.) 5. 20. 6.|]|]
          Lamps=[|yield v 96. 0. 0.;for z in [-326.;326.] do for s in sides -> v (s*123.) 0. z|] }

    // Vier unterschiedlich weit ausgebaute Wohntürme. Je zwei Geschosse mit
    // außenliegenden Treppenhäusern teilen eine tragende Kassette.
    let private blocks =
        [|205.,-205.,9; -205.,205.,8; -205.,-205.,6; 205.,205.,5|]
    let private width level = if level<4 then 78. elif level<7 then 68. else 56.
    let private homes w = mesh (fun b ->
        let paint = if w=78. then teal elif w=68. then steel else oxide
        b.Box(v 0. 18. 0.,v w 18. w,paint)
        b.Box(v 0. 34. 0.,v (w+4.) 2. (w+4.),steel)
        for i in 0..3 do
            let a = tau*float i/4.
            let normal,along = polar a 1. 0.,polar (a+Math.PI/2.) 1. 0.
            let wall u y d =
                v (normal.X*(w+d)+along.X*u) y (normal.Y*(w+d)+along.Y*u)
            let panel u y d length height depth color =
                let half = if i%2=0 then v depth height length else v length height depth
                b.Box(wall u y d,half,color)
            let count = int (w/11.)
            let step = (w-8.)/float count
            for j in -count..count-1 do
                let x = (float j+0.5)*step
                let code = (i*23+17*j+int w+150)%41
                panel x 16. 0.4 (step*0.47) 15. 0.7 (if code%5=0 then oxide else seam)
                for y in [8.;24.] do
                    let pane = if code=7 && y=24. then warm elif code%7=2 then steel else glass
                    panel x y 1.3 (step*0.35) 4.1 0.69 pane
                    if code%3=0 then panel x (y+2.7) 2.2 (step*0.38) 1.6 0.7 patina
                if j%3=0 then panel (x-step*0.5) 16. 1.3 0.78 16. 1.8 bone
            for y in [15.;31.] do
                panel 0. y 2.2 w 0.85 2.6 (if y<20. then steel else bone)
                beam b (wall -w (y+3.) 4.4) (wall w (y+3.) 4.4) 0.33 copper
                for k in -3..3 do
                    let u = w*float k/3.
                    beam b (wall u y 4.4) (wall u (y+3.) 4.4) 0.36 steel
            let stair = w-10.
            panel stair 17. 3. 7. 17. 5. teal
            for t in 0..3 do
                let y = float t*8.
                let run = if t%2=0 then 5. else -5.
                beam b (wall (stair-run) (y+1.) 8.5) (wall (stair+run) (y+8.) 8.5) 1.2 steel
            tube b (wall (-w+4.) 0. 3.) (wall (-w+4.) 36. 3.) 2.8 8 copper)

    // Geschlossene Gänge unter den offenen Stegen, mit ein paar zugeschweißten
    // Fenstern und den alten tarnfarbenen Wasserleitungen an der Unterseite.
    let private gallery = mesh (fun b ->
        let section = ProceduralMeshes.hullSection 0.
        b.Loft([|section -148. 40. -22. 20.;section 148. 40. -22. 20.|],true,true,steel)
        for s in sides do
            let side x y z = v (s*x) y z
            tube b (side 16. -26. -148.) (side 16. -26. 148.) 5. 10 patina
            for i in -6..6 do
                let z = float i*21.
                b.Box(side 40. -1. z,v 1.3 10. 9.,if i=3 then oxide else seam)
                b.Box(side 41. -1. z,v 0.7 6. 7.3,if (i+6)%5=0 then teal else glass)
                b.Box(side 40. -1. (z+9.),v 2.3 12. 0.8,bone)
                beam b (side 36. -19. (z-9.)) (side 41. 10. (z+9.)) 1.35 steel
                beam b (side 30. 19. z) (side 30. 26. z) 0.7 oxide
            beam b (side 30. 26. -145.) (side 30. 26. 145.) 0.8 copper
        for z in [-91.;-31.;29.;89.] do
            b.Box(v 0. 20. z,v 21. 1.5 26.,teal)
            for i in -2..2 do b.Box(v (float i*8.) 22. z,v 3. 0.7 21.,seam))

    let private rooftops = mesh (fun b ->
        for x,z,n in blocks do
            let top = float n*36.-102.
            let roof u h d = v (x+u) (top+h) (z+d)
            b.Box(roof 0. 6. 0.,v 31. 6. 27.,teal)
            for s in sides do
                for j in -2..2 do
                    b.Box(roof (float j*10.) 6. (s*27.),v 4. 3. 1.,glass)
                let pipe h = roof (42.*s) h 28.
                tube b (pipe 0.) (pipe 24.) 8. 10 steel
                tube b (pipe 17.) (pipe 20.) 9. 10 oxide
                tube b (pipe 24.) (pipe 25.) 6. 10 seam
            if n>=8 then
                let height = (if n=9 then 285. else 245.)-top
                let mast h = roof 0. h 0.
                tube b (mast 12.) (mast (height-5.)) 2.4 8 bone
                for s in sides do
                    beam b (roof (s*25.) 12. 0.) (mast 40.) 1.55 copper
                    beam b (roof 0. 12. (s*20.)) (mast 40.) 1.55 steel
                for h in [27.;42.] do
                    beam b (roof -18. h 0.) (roof 18. h 0.) 1.4 patina
                b.Box(mast (height-6.),v 3. 2. 3.,amber))

    let private court = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-185.,91.;-151.,182.;-131.,253.;-104.,253.|] steel
        CivilStations.cylinder b 0. 0. -106. -102. 164. teal
        for x,z,_ in blocks do
            b.Box(v x -129. z,v 81. 27. 81.,steel)
            b.Box(v x -151. z,v 83. 5. 83.,oxide)
            for s in sides do
                tube b (v (x+s*51.) -155. z) (v (x+s*51.) -179. z) 21. 12 patina
        for i in 0..23 do
            let a = tau*float i/24.
            let mark r t = v (cos t*r) -101. (sin t*r)
            beam b (mark 93. a) (mark 93. (a+0.21)) 1.4 (if i%3=0 then hazard else bone)
            if i%6=0 then
                for s in sides do
                    let offset = mark (s*22.) (a+Math.PI/2.) + Vec3.up*101.
                    beam b (mark 36. a+offset) (mark 168. a+offset) 1.55 bone
                    let stop = mark 154. a+offset
                    tube b stop (stop+Vec3.up*15.) 3. 8 hazard
            elif i%2=0 then
                let p = mark 118. a
                b.Box(p,v 11. 5. 11.,oxide)
                b.Box(p+Vec3.up*5.,v 12. 1.5 12.,seam)
        // Der letzte Sender sitzt dort, wo die vier Wege zusammentreffen.
        CivilStations.cylinder b 0. 0. -102. -96. 33. seam
        CivilStations.cylinder b 0. 0. -96. -94. 29. bone
        CivilStations.cylinder b 0. 0. -94. -83. 10. steel
        CivilStations.cylinder b 0. 0. -88. -86. 11. signal)

    let private aerial = mesh (fun b ->
        let dish x y z = v x (y*0.94-z*0.342) (z*0.94+y*0.342)
        let rim y r =
            ProceduralMeshes.ring(16,0.,0.,0.,r,r)
            |> Array.map (fun p -> dish p.X y p.Y)
        b.Loft([|rim -4. 5.;rim -2. 12.;rim 2. 18.;rim 3. 18.;rim 0. 12.;rim -2. 5.|],true,true,bone)
        for i in 0..2 do
            let a = tau*float i/3.
            beam b (dish (16.*cos a) 2. (16.*sin a)) (dish 0. 10. 0.) 0.62 copper
        tube b (dish 0. 8. 0.) (dish 0. 12. 0.) 2.4 8 signal)

    let colony : CivilStations.Site =
        let houses =
            [|for w in [78.;68.;56.] do
                  let floors =
                      [|for x,z,n in blocks do
                            for i in 0..n-1 do
                                if width i=w then
                                    frame (v x (36.*float i-102.) z) (float i*Math.PI/2.)|]
                  part (homes w) floors [|box 0. 18. 0. (w+5.) 18. (w+5.)|]|]
        let bridges =
            [|for s in sides do
                  frame (v (s*205.) -79. 0.) 0.
                  frame (v 0. -79. (s*205.)) (Math.PI/2.)
              frame (v 205. 35. 0.) 0.
              frame (v 0. 71. -205.) (Math.PI/2.)
              frame (v -205. 17. 0.) 0.|]
        { Name="Wohnhafen Reede"; Role="Von oben zur Funkstelle im Hof hinabsteigen"
          Position=EchoLayout.colony; Rotation=Quat.identity; Radius=475.
          Parts=[|yield! houses
                  part gallery bridges [|box 0. -2. 0. 42. 28. 148.|]
                  part rooftops once
                      [|for x,z,n in blocks do
                            let y = float n*36.-102.
                            box x (y+6.) z 31. 6. 28.
                            for s in sides do box (x+s*42.) (y+12.) (z+28.) 9. 13. 9.
                            if n>=8 then box x (y+34.) z 15. 24. 10.|]
                  part court once
                      [|box 0. -122. 0. 180. 20. 180.;box 0. -161. 0. 110. 24. 110.
                        box 0. -85. 0. 19. 17. 19.;box 0. -99. 0. 33. 4. 33.
                        for s in sides do
                            box (s*210.) -119. 0. 43. 15. 125.
                            box 0. -119. (s*210.) 125. 15. 43.
                        for x,z,_ in blocks do box x -140. z 83. 38. 83.|]
                  {part aerial [|frame (v 0. -81. 0.) 0.|] [||] with Motion=CivilStations.Spin 0.23}|]
          Lamps=[|v 0. -65. 0.;v 205. 285. -205.;v -205. 245. 205.|] }
