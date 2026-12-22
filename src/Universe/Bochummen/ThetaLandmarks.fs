namespace SpaceEngine

open System

[<RequireQualifiedAccess>]
module ThetaLandmarks =
    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private once = CivilStations.once
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private sides = [|-1.;1.|]
    let private ivory = MeshColor.rgb 0.73 0.68 0.55
    let private chalk = MeshColor.rgb 0.48 0.46 0.41
    let private indigo = MeshColor.rgb 0.062 0.074 0.19
    let private steel = MeshColor.metal 0.24 0.29 0.36
    let private copper = MeshColor.metal 0.68 0.26 0.095
    let private dark = MeshColor.rubber 0.032 0.038 0.065
    let private amber = MeshColor.glow 1. 0.48 0.085 0.92
    let private lane = MeshColor.glow 0.035 0.88 0.83 0.86
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Radius=radius
          Rotation=Quat.identity; Parts=parts; Lamps=lamps }

    // Eine Speiche mit einem Sechstel der beiden Flansche. Der Versatz der
    // Spulen ist unabhängig vom Wickelstand und von der Lage des Bandes.
    let private spoke = mesh (fun b ->
        let p a r z = v (r*cos a) (r*sin a) z
        let arc = Math.PI/6.
        for side in sides do
            let plate a c r t z h color =
                b.Slab([|p a r z;p a t z;p c t z;p c r z|], [|h;h;h;h|], Vec3.unitZ, color)
            let z = side*16.
            for i in -2..1 do
                let a = arc*float i/2.
                let c = a+arc/2.
                plate a c 73. 84. z 3. (if i=1 then chalk else ivory)
                plate a c 81. 84. (side*19.4) 0.5 copper
            b.Slab([|v 15. -15. z;v 74. -7. z;v 74. 7. z;v 15. 15. z|],
                   [|3.;3.;3.;3.|],Vec3.unitZ,ivory)
            b.Box(v 49. 0. (side*19.),v 18. 3. 0.6,indigo)
            b.Box(v 77. 0. (side*19.5),v 2. 6. 0.7,amber)
            for i in -3..3 do
                let angle = float i*0.134
                let p = p angle 78. (side*19.4)
                b.Box(p,v 1.15 1.15 0.55,steel)
            for i in 0..5 do
                let x = 35.+float i*5.
                b.Box(v x 0. (side*19.7),v 1.4 2.4 0.4,if i=0 then lane else steel)
            tube b (v 27. 0. z) (v 27. 0. (side*21.)) 2.6 6 steel)

    let private axle s = v (149.*s) 26. 0.
    let private winding s = if s<0. then 66. else 44.
    // Gemeinsame äußere Tangente von Bandwickel und Umlenkrolle.
    let private tapeSpan s =
        let radius = winding s
        let d = v 53. 114. 0.
        let a = atan2 d.X d.Y + asin ((radius-9.) / Vec3.length d)
        let n = v (s*cos a) (-sin a) 0.
        axle s + n*radius, v (96.*s) -88. 0. + n*9.

    let private recorder = mesh (fun b ->
        let oxide = MeshColor.rgb 0.245 0.093 0.045
        b.Box(v 0. -125. 0.,v 177. 19. 34.,indigo)
        for j in -5..5 do
            let x = 31.*float j
            b.Box(v x -125. 0.,v 14.7 16. 35.,if j%3=0 then chalk else ivory)
            b.Box(v x -126. 0.,v 12. 9. 36.,steel)
            for k in -1..1 do
                b.Box(v (x+7.*float k) -126. 0.,v 2. 7. 36.5,dark)
                let z = if (k+j)%2=0 then -37. else 37.
                for i in 0..4 do
                    b.Box(v (x+7.*float k) (-131.+2.5*float i) z, v 1.8 0.5 0.6,if (j+k+i*3)%7=0 then amber else steel)
            b.Box(v x -113. 0.,v 10. 0.8 36.,if j%3=0 then lane else indigo)
            b.Box(v x -141. 0.,v 12. 0.55 36.,copper)
        for s in sides do
            let at z = axle s + v 0. 0. z
            let drum z0 z1 r color = tube b (at z0) (at z1) r 32 color
            // Abgestufter Strahlenschutz hinter den Spulenlagern.
            b.Box(v (149.*s) -54. 36.,v 21. 67. 11.,steel)
            for y in [-98.;-58.;-18.] do
                let post x dy = v ((149.+x)*s) (y+dy) 51.
                beam b (post -18. 0.) (post 18. 35.) 2.6 copper
                beam b (post 18. 0.) (post -18. 35.) 2.6 copper
            for i in 0..15 do
                let a = Math.PI*float i/8.
                let bolt z = at z + v (54.*cos a) (54.*sin a) 0.
                tube b (bolt 38.) (bolt 42.) 3. 6 steel
            drum 21. 33. 82. indigo
            drum 33. 39. 66. chalk
            drum 39. 44. 43. copper
            drum 44. 49. 30. steel
            let r = winding s
            drum -11. 11. r oxide
            drum -11.4 -11. (r-3.) copper
            drum -12. -11.4 (r-6.) oxide
            for j in 1..4 do
                let edge = (r-23.) * float (4-j)/4.+23.
                let z = -12. - 0.65*float j
                drum z (z+0.7) edge (if j%2=0 then oxide else MeshColor.metal 0.40 0.166 0.075)
            drum -21. 21. 23. indigo
            drum -25. -20. 16. copper
            drum -28. -24. 10. dark
            drum -29. -27. 5. amber
            let strip (a: Vec3) (c: Vec3) =
                let normal = Vec3.normalize (Vec3.cross (c-a) Vec3.unitZ)
                b.Slab([|a-normal;a+normal;c+normal;c-normal|],[|10.;10.;10.;10.|],Vec3.unitZ,copper)
            let a,c = tapeSpan s
            strip a c
            strip (v (96.*s) -97. 0.) (v (40.*s) -97. 0.)
            strip (v (40.*s) -97. 0.) (v (18.*s) -88. 0.)
            for x,y,r in [96.,-88.,9.;40.,-91.,6.] do
                let p z = v (x*s) y z
                b.Box(p 18.,v 7. 20. 5.,steel)
                tube b (p -15.) (p 15.) r 12 dark
                tube b (p -17.) (p -15.) (r+1.) 12 ivory
                tube b (p -18.) (p -16.) 3. 8 amber
        b.Box(v 0. -93. 0.,v 26. 20. 25.,steel)
        b.Box(v 0. -82. 0.,v 21. 8. 27.,ivory)
        b.Box(v 0. -95. 0.,v 22. 9. 28.,dark)
        for j in -5..5 do
            let h = 2.+float ((j*j+4)%6)
            b.Box(v (float j*3.8) (-102.+h) 0.,v 1.2 h 28.5,amber)
        b.Box(v 0. -72. 0.,v 17. 1.5 22.,lane))

    let mirror =
        // Beide Wickel bewegen dasselbe Band. Die kleinere Spule dreht schneller.
        let reel s =
            let spokes : CivilStations.Frame[] =
                [|for i in 0..5 ->
                    { Offset=axle s; Attitude=Quat.fromAxisAngle Vec3.unitZ (float i*Math.PI/3.+s*0.19) }|]
            { part spoke spokes [||] with Motion=CivilStations.Roll (12./winding s) }
        let solids =
            [|box 0. -125. 0. 177. 19. 36.
              box 0. -92. 0. 26. 21. 28.
              for s in sides do
                  for i in 0..5 do
                      CivilStations.OrientedBlock(axle s + v 0. 0. 7.,v 82. 22. 26.,Quat.fromAxisAngle Vec3.unitZ (float i*Math.PI/6.))
                  box (149.*s) 26. 36. 54. 54. 3.
                  box (149.*s) 26. 10. 31. 31. 39.
                  box (149.*s) -54. 36. 21. 67. 11.
                  box (67.*s) -94. 3. 39. 14. 20.
                  let a,c = tapeSpan s
                  CivilStations.OrientedBlock((a+c)*0.5,v 1.5 10. (Vec3.length (c-a)*0.5),Quat.lookRotation (c-a) Vec3.unitZ)|]
        site "Bandspiegel 2034" "Strahlengeschütztes RT-9-Analogarchiv" ThetaLayout.mirror 249.
            [|part recorder once solids; reel -1.; reel 1.|]
            [|for s in sides -> v (149.*s) 26. -31.|]

    // Paraboloid mit Scheitel bei -116 und Brennpunkt im freien Messraum.
    // Die äußere Bahn ist ein offenes Drahtgitter. Die Tragwerke liegen hinten.
    let private depth r = r*r/(4.*116.)-116.
    let private sectorAngle = Math.PI/16.
    let private polar a r y = v (r*sin a) y (r*cos a)
    let private reflector = mesh (fun b ->
        let edge = sectorAngle
        let point a r h = polar a r (depth r+h)
        let rim r h w color =
            for a in [-edge;0.] do
                beam b (point a r h) (point (a+edge) r h) w color
        for i in 0..5 do
            let r = 36.+44.*float i
            let t = r+44.
            beam b (point -edge r -4.) (point -edge t -4.) 3.2 indigo
            beam b (point -edge r -4.) (point -edge r -13.) 1.8 steel
            beam b (point -edge r -13.) (point -edge t -5.) 1.8 copper
            rim r -3. 1.8 steel
            if i<5 then
                for a in [-edge;0.] do
                    let u,w = a+0.006,a+edge-0.006
                    let p angle d = point angle d 0.
                    let paint = if i=2 then steel elif (i%2=0)=(a<0.) then chalk else ivory
                    b.Slab([|p u (r+1.);p w (r+1.);p w (t-1.);p u (t-1.)|],
                           [|1.;1.;1.;1.|],Vec3.up,paint)
                    // Wartungsschienen auf der Rückseite, Kupferbahnen und
                    // Kalibrierpunkte auf der Spiegelfläche.
                    beam b (point a r -13.) (point w t -12.) 1.7 steel
                    beam b (point a t -12.) (point w r -13.) 1.4 steel
                    if i%2=0 then
                        beam b (point u (r+5.) 2.4) (point w (r+5.) 2.4) 0.82 copper
                        b.Box(point (u+0.025) (r+5.) 2.3,v 1. 1. 1.,lane)
            else
                for j in -3..3 do
                    let a = edge*float j/4.
                    beam b (point a r 0.) (point a t 0.) 0.9 chalk
                for k in [267.;278.;289.] do rim k 0. 1. copper
        rim 300. 0. 4.5 ivory
        rim 300. -8. 4. indigo
        b.Box(point 0. 300. 0.,v 10. 6. 6.,copper)
        b.Box(point 0. 300. 6.,v 7. 1.3 2.,lane)
        // Der Empfängerkranz lässt die gesamte Anflugachse frei.
        let ring r y width color = beam b (polar -edge r y) (polar edge r y) width color
        ring 79. 0. 7. indigo
        ring 73. 7. 1.6 lane
        b.Box(v 0. 0. 77.,v 7. 11. 10.,ivory)
        tube b (v 0. 0. 69.) (v 0. 0. 64.) 6. 8 copper
        tube b (v 0. 0. 64.) (v 0. 0. 62.) 4. 8 amber)

    let private suspension = mesh (fun b ->
        for s in sides do
            let foot = polar (s*0.17) 278. (depth 278.)
            let head = v (s*5.) 3. 80.
            beam b head foot 3.5 ivory
            beam b (head+v 0. 7. 0.) (foot+v 0. 9. 0.) 1.7 copper
            for j in 0..9 do
                let a = Vec3.lerp head foot (float j/10.)
                let c = Vec3.lerp head foot (float (j+1)/10.)
                beam b a (c+v 0. 8. 0.) 1.2 steel
                beam b a (a+v 0. 8. 0.) 0.8 steel
            b.Box(foot,v 7. 12. 9.,indigo)
            b.Box(foot + v 0. 12. 0.,v 5. 1.5 6.,amber)
        b.Box(v 0. 8. 82.,v 12. 6. 9.,steel)
        b.Box(v 0. 15. 82.,v 9. 1.5 5.,lane))

    let dish =
        let radial n = Array.init n (fun i -> CivilStations.frame Vec3.zero (float i*2.*Math.PI/float n))
        let shell =
            [|for i in 0..2 do
                  let r = 36.+88.*float i
                  let t = r+88.
                  let rise = depth t-depth r
                  let center = v 0. ((depth t+depth r)*0.5-6.) (r+42.)
                  CivilStations.OrientedBlock(center,v (t*sin sectorAngle) 12. (sqrt (88.*88.+rise*rise)*0.5+5.),
                                              Quat.fromAxisAngle Vec3.unitX (atan2 -rise 88.))
              box 0. 1. 76. 16. 11. 14.|]
        let braces =
            [|for s in sides do
                  let foot = polar (s*0.17) 278. (depth 278.)
                  let head = v (s*5.) 3. 80.
                  CivilStations.Block(foot,v 7. 13. 9.)
                  CivilStations.OrientedBlock((foot+head)*0.5+v 0. 4. 0.,v 4. 8. (Vec3.length (foot-head)*0.5),
                                              Quat.lookRotation (foot-head) Vec3.up)
              box 0. 8. 82. 12. 8. 9.|]
        let pedestal = mesh (fun b ->
            let drum = CivilStations.cylinder b 0. 0.
            drum -141. -112. 42. indigo
            drum -116. -109. 32. copper
            drum -110. -107. 22. dark
            drum -107. -105. 13. amber
            drum -164. -140. 34. chalk
            drum -158. -152. 35. copper
            drum -172. -163. 24. steel)
        site "Ohr des Westens" "Parabolantenne für den Fernempfang" ThetaLayout.dish 325.
            [|part reflector (radial 16) shell
              part suspension (radial 4) braces
              part pedestal once [|box 0. -138. 0. 40. 34. 40.|]|]
            [|for i in 0..7 -> polar (float i*Math.PI/4.) 61. 0.|]

    // Drei einzeln gerahmte Solarflügel pro Seite, Zellen auf beiden Flächen.
    let private arrayWing = mesh (fun b ->
        let cell = MeshColor.metal 0.054 0.098 0.29
        let spare = MeshColor.metal 0.12 0.21 0.35
        tube b (v 16. 0. 0.) (v 90. 0. 0.) 1.8 8 steel
        tube b (v 22. 0. 0.) (v 29. 0. 0.) 3.2 10 copper
        for i in 0..2 do
            let x = 40.+20.*float i
            b.Box(v x 0. 0.,v 9.5 0.7 20.,steel)
            for j in -2..1 do
                let z = float j*9.6+4.8
                b.Box(v x 0. z,v 8.7 0.87 4.5,if i=2 && j=1 then spare else cell)
            for j in -5..5 do
                b.Box(v (x+float j*1.65) 0. 0.,v 0.055 0.94 19.,if j%3=0 then chalk else copper)
            for j in -6..6 do
                b.Box(v x 0. (float j*2.85),v 8.8 0.96 0.055,indigo)
            for s in sides do b.Box(v x 0. (s*20.),v 9.8 1. 0.65,ivory)
        b.Box(v 90. 0. 0.,v 1. 1.8 4.,copper)
        b.Box(v 91. 0. 0.,v 0.6 1. 2.,lane))

    let private cabin = mesh (fun b ->
        let section z k =
            [|for x,y in [-14.,-18.;14.,-18.;20.,-12.;20.,12.;14.,18.;-14.,18.;-20.,12.;-20.,-12.] ->
                v (x*k) (y*k) z|]
        b.Loft([|section -25. 0.82; section -17. 1.; section 19. 1.; section 26. 0.76|],true,true,ivory)
        for z in [-15.;5.;17.] do
            b.Loft([|section (z-1.6) 1.04;section (z+1.6) 1.04|],false,false,indigo)
        // Erker mit tiefen Fensterlaibungen, Kupferblende und einer Nachtlampe.
        b.Box(v 0. 5. -24.,v 15. 7. 4.,indigo)
        b.Box(v 0. 12. -26.,v 16. 1. 5.,copper)
        for j in -2..2 do
            let x = float j*5.7
            let pane = MeshColor.glass 1. (if j=1 then 0.34 else 0.61) 0.14 0.84
            b.Box(v x 5. -28.,v 2.45 4.7 0.4,if j = -2 then steel else pane)
            b.Box(v x 7. -28.5,v 2.5 0.35 0.25,dark)
            for k in 0..(if j = -2 then 7 else 1) do
                b.Box(v x (9.5-float k*1.18) -28.6,v 2.5 0.22 0.34,steel)
        // Empfänger, Pflanzen und Bücher auf der Fensterbank.
        b.Box(v 0. 0. -29.,v 15. 0.32 1.4,steel)
        for i in 0..4 do
            let h = 0.65+0.28*float (i%3)
            b.Box(v (3.8+float i*0.85) h -29.,v 0.36 h 0.66,if i%2=0 then copper else dark)
        for x in [-7.;-4.2] do
            tube b (v x 0. -29.) (v x 1.5 -29.) 0.94 7 copper
            for i in -2..2 do
                let a = float i*0.52
                beam b (v x 1.3 -29.) (v (x+1.4*sin a) (1.7+1.7*cos a) -29.) 0.4 (MeshColor.rgb 0.09 0.38 0.175)
        for s in sides do
            let x = 12.*s
            b.Box(v x -7.5 -23.,v 2.4 4. 1.,indigo)
            for i in -1..1 do
                b.Box(v x (-7.5+float i*1.45) -24.,v 2.1 0.29 0.6,steel)
        for s in sides do
            let x = s*19.8
            b.Box(v x 5. -5.,v 1. 4. 8.,indigo)
            for j in -1..1 do b.Box(v (s*21.) 5. (-5.+float j*5.),v 0.3 2.7 1.9,amber)
            let tank z = v (s*12.) -16. z
            tube b (tank -11.) (tank 23.) 4.7 12 steel
            for z in [-8.;15.] do tube b (tank z) (tank (z+2.)) 5.1 12 copper
        // Schleuse und kleiner Wartungsaustritt unter dem Wohnraum.
        b.Box(v -5. -8. -25.,v 5. 6. 2.,steel)
        b.Box(v -5. -9. -27.,v 3.6 4.6 0.4,indigo)
        b.Box(v -5. -6. -27.5,v 2.5 0.8 0.3,lane)
        b.Box(v -3. -14. -29.,v 11. 0.8 7.,chalk)
        for x in [-13.;-7.;-1.;7.] do beam b (v x -14. -35.) (v x -10. -35.) 0.22 steel
        beam b (v -13. -10. -35.) (v 7. -10. -35.) 0.35 copper
        b.Box(v 8. -8. -25.,v 4. 3. 1.,indigo)
        for i in -1..1 do b.Box(v 8. (-8.+1.6*float i) -26.,v 3. 0.4 0.4,steel)
        tube b (v 0. 0. 25.) (v 0. 0. 32.) 12. 12 indigo
        tube b (v 0. 0. 31.) (v 0. 0. 34.) 9. 12 copper
        tube b (v 0. 0. 33.) (v 0. 0. 35.) 7. 12 steel
        b.Box(v -8. 18. -6.,v 6. 2. 6.,steel)
        IndustryMeshes.dish b -8. 20. -6. 14.
        IndustryMeshes.mast b (v 11. 18. 12.) 40. 2.7
        for s in sides do
            beam b (v (11.+s*6.) 16. 12.) (v 11. 41. 12.) 0.65 copper
        b.Box(v 11. 58. 12.,v 1. 1.2 1.,amber)
        tube b (v -13. 16. 14.) (v -13. 40. 14.) 0.55 6 steel
        b.Box(v -13. 40. 14.,v 1. 0.8 1.,amber))

    let pod =
        let wings = [|for a in [0.;Math.PI] -> CivilStations.frame (v 0. -3. 8.) a|]
        site "Seras Horchposten" "Bewohnte Funkmesskapsel" ThetaLayout.pod 98.
            [|part cabin once
                  [|box 0. 0. 0. 20. 18. 23.
                    box 0. 0. -25. 15. 13. 4.
                    box -3. -13. -30. 11. 2. 6.
                    box 0. 0. 29. 12. 12. 6.
                    box -8. 27. -6. 2. 10. 2.
                    CivilStations.OrientedBlock(v -8. 38.8 -7.8,v 14. 14. 2.5,Quat.fromAxisAngle Vec3.unitX (atan2 0.57 0.82))
                    box -8. 43. -14. 2. 4. 5.
                    box 11. 38. 12. 4. 21. 2.
                    box -13. 29. 14. 1. 12. 1.
                    box -12. -16. 6. 5. 5. 17.
                    box 12. -16. 6. 5. 5. 17.|]
              part arrayWing wings [|box 24. 0. 0. 6. 3. 3.;box 60. 0. 0. 31. 1.5 20.5|]|]
            [|v 11. 59. 12.;v -13. 41. 14.|]
