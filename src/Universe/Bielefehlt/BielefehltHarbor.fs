namespace SpaceEngine

open System

/// Lotsenhafen am Nebelvorhang. Alle Anschlüsse liegen auf der Seite zum positiven Z.
[<RequireQualifiedAccess>]
module BielefehltHarbor =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private frame = CivilStations.frame
    let private block = CivilStations.block
    let private tower = CivilStations.tower
    let private drum = CivilStations.cylinder
    let private tube = IndustryMeshes.tube
    let private beam = ProceduralMeshes.beam
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private barrel b x y z0 z1 r c = tube b (v x y z0) (v x y z1) r 24 c
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }

    let private dark = MeshColor.rgb 0.027 0.054 0.08
    let private blue = MeshColor.rgb 0.035 0.16 0.32
    let private teal = MeshColor.rgb 0.024 0.31 0.31
    let private ivory = MeshColor.rgb 0.85 0.88 0.80
    let private brass = MeshColor.metal 0.87 0.54 0.16
    let private silver = MeshColor.metal 0.51 0.62 0.65
    let private yellow = MeshColor.rgb 1. 0.62 0.025
    let private cyan = MeshColor.glow 0.025 0.95 0.84 0.94
    let private warm = MeshColor.glow 1. 0.59 0.21 0.9
    let private white = MeshColor.glow 0.85 0.96 1. 0.94
    let private gold = MeshColor.glow 1. 0.72 0.055 0.95

    // Vier gestaffelte Kartenmagazine flankieren den Leseturm.
    let private magazine = mesh (fun b ->
        tower b 0. 0. [|-94.,20.;-73.,40.;78.,40.;92.,26.|] teal
        for i in -3..3 do
            let y = float i*21.
            drum b 0. 0. (y-7.) (y+7.) 42. (if i=0 then brass else ivory)
            for s in sides do
                box b 0. y (s*41.) 14. 5. 2. blue
                box b 0. y (s*44.) (float (i+6)) 1.6 1. cyan
        for s in sides do box b (s*40.) 0. 0. 4. 76. 8. blue
        drum b 0. 0. 78. 82. 41. brass
        drum b 0. 0. 90. 102. 24. dark)
    let private library = mesh (fun b ->
        box b 0. -83. -17. 197. 13. 32. blue
        box b 0. -79. -17. 191. 3. 34. brass
        tower b 0. 0. [|-167.,15.;-101.,50.;92.,50.;136.,26.;207.,8.|] ivory
        for y,r,h,c in [-120.,46.,16.,teal;-77.,53.,12.,blue;63.,53.,22.,dark
                        84.,58.,9.,teal;129.,34.,12.,brass;168.,23.,13.,blue] do
            drum b 0. 0. y (y+h) r c
        for i in 0..15 do
            let a = Math.PI*float i/8.
            let p t = v (54.*cos t) 74. (54.*sin t)
            beam b (p a) (p (a+0.27)) 4. warm
        drum b 0. 0. 199. 266. 4. silver
        for y in [211.;231.;251.] do
            let w = 277.-y
            box b 0. y 0. w 2. 4. teal
            for s in sides do box b (s*w) y 0. 3. 4. 5. brass
        barrel b 0. 0. 17. 78. 49. blue
        barrel b 0. 0. 61. 70. 57. brass)
    let private reader = mesh (fun b ->
        for z0,z1,r,c in [-7.,25.,43.,teal;18.,31.,53.,brass;31.,34.,43.,dark
                          34.,42.,31.,gold;42.,49.,23.,brass;49.,55.,16.,warm;55.,58.,9.,white] do
            barrel b 0. 0. z0 z1 r c
        for i in 0..11 do
            let a = float i*Math.PI/6.
            let p t r = v (r*cos t) (r*sin t) 36.
            beam b (p a 48.) (p (a+0.25) 31.) 3. (if i%3=0 then gold else brass))
    let private eye = v 0. 0. 140.
    let archive =
        let stores =
            [|for s in sides do
                  yield frame (v (s*96.) -23. -4.) 0.
                  yield frame (v (s*192.) -84. -35.) 0.|]
        let optic = part reader [|frame (v 0. 0. 80.) 0.|] [||]
        site "Lotsenarchiv" "Den goldenen Lesekopf am mittleren Turm anpeilen"
            (v -2830. -1410. -410.) 315.
            [|part magazine stores [|block 0. 4. 0. 40. 96. 40.|]
              part library once
                  [|block 0. -83. -17. 197. 13. 34.; block 0. -6. 0. 49. 104. 49.
                    block 0. -137. 0. 25. 30. 25.; block 0. 144. 0. 28. 50. 28.
                    block 0. 228. 0. 6. 38. 6.; block 0. 211. 0. 68. 4. 5.
                    block 0. 231. 0. 48. 4. 5.; block 0. 251. 0. 28. 4. 5.
                    block 0. 0. 75. 48. 48. 39.; block 0. 0. 126. 23. 23. 12.|]
              { optic with Motion=CivilStations.Roll 0.48 }|]
            [|eye; v 0. 268. 0.|]
    let lens = archive.Position + eye

    // Die Laufwagen messen in Längsrichtung. Die innersten Messleisten bleiben bei ±80 m.
    let private hall = mesh (fun b ->
        box b 0. -106. 0. 154. 14. 211. blue
        box b 0. -91. 0. 92. 3. 209. teal
        box b 0. 122. 0. 152. 9. 208. teal
        box b 0. 136. 0. 53. 9. 199. ivory
        for i in -4..4 do
            let z = float i*48.
            box b 0. 130. z 147. 5. 4. brass
            for s in sides do
                box b (s*140.) 11. z 12. 108. 8. ivory
                box b (s*140.) -66. z 15. 23. 11. teal
                beam b (v (s*140.) 45. z) (v (s*79.) 118. z) 8. blue
                box b (s*80.) -86. z 5. 2. 17. cyan
                box b (s*50.) 112. z 3. 3. 18. cyan
        for s in sides do
            box b (s*140.) 0. 0. 22. 20. 204. blue
            for y in [-12.;12.] do box b (s*116.) y 0. 4. 4. 202. silver
            box b (s*149.) 112. 0. 12. 19. 210. blue
            box b (s*151.) 111. 0. 12. 4. 211. brass
            for z in [-202.;202.] do
                box b (s*109.) 0. z 13. 80. 8. teal
                box b (s*97.) 0. z 3. 72. 9. cyan
                beam b (v (s*96.) 73. z) (v (s*65.) 103. z) 4. cyan
        for z in [-202.;202.] do box b 0. 104. z 66. 4. 4. cyan)
    let private scanner = mesh (fun b ->
        box b 111. 0. 0. 12. 27. 22. brass
        box b 96. 0. 0. 8. 64. 8. ivory
        for i in -2..2 do
            let y = float i*26.
            box b 88. y 0. 6. 11. 13. dark
            box b 82. y 0. 2. 8. 11. cyan)
    let quay =
        let cars = part scanner [|frame Vec3.zero 0.;frame Vec3.zero Math.PI|]
                       [|block 111. 0. 0. 12. 27. 22.; block 92. 0. 0. 12. 64. 13.|]
        let supports =
            [|yield block 0. -104. 0. 154. 16. 211.
              yield block 0. 121. 0. 157. 14. 210.
              yield block 0. 140. 0. 53. 5. 199.
              for s in sides do
                  yield block (s*137.) 0. 0. 25. 20. 204.
                  yield block (s*149.) 112. 0. 14. 19. 210.
                  for i in -4..4 do
                      let z = float i*48.
                      yield block (s*140.) 11. z 13. 108. 9.
                      yield CivilStations.OrientedBlock(v (s*110.) 81. z,v 8. 48. 8.,
                                Quat.fromAxisAngle Vec3.unitZ (s*0.696))
                  for z in [-202.;202.] do yield block (s*108.) 0. z 14. 80. 9.|]
        site "Prüfkai West" "Zwischen den türkisen Messleisten abbremsen"
            (v -2010. 1840. 1460.) 310.
            [|part hall once supports
              { cars with Motion=CivilStations.Shuttle(v 0. 0. 147.,0.52) }|]
            [|for z in [-214.;214.] do for x in [-97.;97.] -> v x 70. z|]

    // Die Spindel dreht als Ganzes. Nur die oberen Wohndecks sind noch belegt.
    let private radial a r y = v (r*cos a) y (r*sin a)
    let private ribs =
        [|24.,-218.,132.,-119.;132.,-119.,172.,-3.;172.,-3.,179.,108.
          179.,108.,136.,172.;136.,172.,24.,249.|]
    let private decks = mesh (fun b ->
        tower b 0. 0. [|-314.,5.;-220.,24.;-148.,44.;-102.,82.;-34.,46.
                        9.,39.;63.,107.;146.,101.;189.,51.;249.,24.;308.,5.|] ivory
        for y,r,h,c in [-232.,29.,17.,teal;-147.,66.,15.,brass;-121.,116.,49.,blue
                        -58.,69.,11.,teal;-26.,54.,21.,brass;32.,83.,20.,blue
                        50.,151.,12.,teal;62.,150.,92.,dark;153.,143.,16.,ivory
                        170.,108.,9.,brass;216.,44.,11.,teal;254.,24.,17.,blue] do
            drum b 0. 0. y (y+h) r c
        for y in [83.;107.;131.] do drum b 0. 0. y (y+4.) 154. ivory
        for i in 0..39 do
            let a = float i*Math.PI/20.
            for j in 0..3 do
                let y = 72.+float j*24.
                let light = if (i+j*3)%11=0 then teal else warm
                beam b (radial a 151. y) (radial (a+0.112) 151. y) 4. light
            for y in [-107.;-86.] do
                beam b (radial a 117. y) (radial (a+0.112) 117. y) 4. dark
        for i in 0..7 do
            let a = float i*Math.PI/4.
            for r0,y0,r1,y1 in ribs do
                beam b (radial a r0 y0) (radial a r1 y1) 7. (if i%2=0 then teal else blue)
            for y,r in [-112.,135.;74.,177.;145.,154.] do
                beam b (radial a (r-24.) y) (radial a (r+5.) y) 7. brass)
    let spindle =
        let solids =
            [|yield block 0. 0. 0. 42. 192. 42.
              for s in sides do yield block 0. (s*252.) 0. 20. 62. 20.
              for i in 0..3 do
                  let q = Quat.fromAxisAngle Vec3.up (float i*Math.PI/4.)
                  for y,h,r in [-98.,29.,116.;41.,11.,83.;108.,57.,153.;172.,10.,102.] do
                      yield CivilStations.OrientedBlock(v 0. y 0.,v (r*0.93) h (r*0.39),q)
              for i in 0..7 do
                  let a = float i*Math.PI/4.
                  for r0,y0,r1,y1 in ribs do
                      let dr,dy = r1-r0,y1-y0
                      let p = radial a ((r0+r1)*0.5) ((y0+y1)*0.5)
                      let q = Quat.fromAxisAngle Vec3.up (-a) * Quat.fromAxisAngle Vec3.unitZ (atan2 (-dr) dy)
                      yield CivilStations.OrientedBlock(p,v 7. (sqrt (dr*dr+dy*dy)*0.5) 7.,q)|]
        site "Wohnspindel Dämmergrund" "Auf Höhe der warm erleuchteten Fenster vorbeifliegen"
            (v 3400. 990. -1380.) 340.
            [|{ part decks once solids with Motion=CivilStations.Spin 0.065 }|]
            [|v 0. 312. 0.; v 0. -318. 0.|]

    // Zwei birnenförmige Speicher teilen sich die Pumpe. Jeder hat seinen eigenen Abgang.
    let private cistern = mesh (fun b ->
        tower b 0. 0. [|-169.,19.;-144.,54.;-103.,80.;-47.,91.;13.,87.
                        82.,64.;130.,36.;159.,22.|] teal
        for y,r,h,c in [-177.,25.,15.,brass;-126.,72.,11.,blue;-57.,94.,16.,ivory
                        3.,91.,10.,brass;78.,68.,11.,ivory;130.,38.,13.,blue;153.,27.,14.,brass] do
            drum b 0. 0. y (y+h) r c
        for i in 0..11 do
            let a = float i*Math.PI/6.
            for r0,y0,r1,y1 in [25.,-167.,72.,-121.;72.,-121.,94.,-49.;94.,-49.,90.,8.
                                90.,8.,67.,83.;67.,83.,36.,137.] do
                beam b (radial a r0 y0) (radial a r1 y1) 3. silver)
    let private pipes = mesh (fun b ->
        tower b 0. 0. [|-143.,21.;-87.,43.;79.,43.;143.,23.|] blue
        for y in [-84.;55.] do drum b 0. 0. y (y+23.) 54. ivory
        drum b 0. 0. 133. 200. 12. silver
        for s in sides do
            let x = s*168.
            let paint,light = if s<0. then ivory,white else yellow,gold
            for y in [-65.;49.] do
                tube b (v 0. y 0.) (v x y 0.) 18. 12 brass
            drum b x 0. 158. 203. 11. silver
            tube b (v x 195. 0.) (v 0. 195. 0.) 11. 12 silver
            for dx in [0.;65.;130.] do tube b (v (x-s*dx) 195. 0.) (v (x-s*(dx+10.)) 195. 0.) 15. 12 paint
            barrel b x -26. 62. 134. 32. paint
            barrel b x -26. 103. 112. 39. dark
            barrel b x -26. 124. 137. 46. paint
            barrel b x -26. 137. 140. 37. light
            barrel b x -26. 140. 142. 25. dark
            for i in 0..7 do
                let a = float i*Math.PI/4.
                barrel b (x+41.*cos a) (41.*sin a-26.) 136. 140. 2.5 brass
        barrel b 0. 0. 24. 54. 54. brass
        barrel b 0. 0. 54. 59. 48. dark)
    let private impeller = mesh (fun b ->
        for i in 0..5 do
            let a = float i*Math.PI/3.
            let p t r = v (r*cos t) (r*sin t) 0.
            beam b (p a 9.) (p (a+0.53) 41.) 5. ivory
        barrel b 0. 0. -4. 8. 14. teal
        barrel b 0. 0. 8. 11. 7. cyan)
    let private outlet x = v x -26. 144.
    let gasworks =
        let tanks = [|for s in sides -> frame (v (s*168.) 0. 0.) 0.|]
        let manifolds =
            [|yield block 0. 0. 0. 42. 136. 42.
              yield block 0. 165. 0. 12. 32. 12.
              yield block 0. 195. 0. 179. 14. 14.
              yield block 0. 0. 47. 48. 48. 24.
              for y in [-65.;49.] do yield block 0. y 0. 168. 18. 18.
              for x in [-168.;168.] do
                  yield block x 180. 0. 12. 23. 12.
                  yield block x -26. 107. 39. 39. 35.|]
        site "Leuchtgaswerk" "Weißer Stutzen für Sauerstoff, gelber für Treibstoff"
            (v 1650. -1320. 2710.) 335.
            [|part cistern tanks
                  [|CivilStations.Ball(v 0. -57. 0.,93.); CivilStations.Ball(v 0. 11. 0.,87.)
                    CivilStations.Ball(v 0. 73. 0.,67.); block 0. 138. 0. 31. 29. 31.
                    block 0. -151. 0. 38. 26. 38.|]
              part pipes once manifolds
              { part impeller [|frame (v 0. 0. 63.) 0.|] [||] with Motion=CivilStations.Roll 0.83 }|]
            [|outlet -168.; outlet 168.; v 0. 210. 0.|]
    let oxygen = gasworks.Position + outlet (-168.)
    let fuel = gasworks.Position + outlet 168.

    let all = [| archive; quay; spindle; gasworks |]
