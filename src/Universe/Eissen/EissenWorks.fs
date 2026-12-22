namespace SpaceEngine

open System

/// Maschinen und Wärmerückgewinnung im Kühlkreis Raureif.
[<RequireQualifiedAccess>]
module EissenWorks =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private xy a r z = v (r*cos a) (r*sin a) z
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private drum = CivilStations.cylinder
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private wheel b z0 z1 r c = tube b (v 0. 0. z0) (v 0. 0. z1) r 32 c
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }

    let private deep = MeshColor.rgb 0.023 0.055 0.095
    let private steel = MeshColor.metal 0.27 0.36 0.46
    let private alloy = MeshColor.metal 0.54 0.66 0.72
    let private snow = MeshColor.rgb 0.83 0.90 0.94
    let private teal = MeshColor.rgb 0.027 0.32 0.39
    let private copper = MeshColor.metal 0.70 0.32 0.09
    let private brass = MeshColor.metal 0.98 0.64 0.09
    let private warm = MeshColor.glow 1. 0.54 0.16 0.95
    let private warning = MeshColor.glow 1. 0.12 0.019 0.96
    let private hot = MeshColor.glow 1. 0.29 0.035 0.94
    let private lane = MeshColor.glow 0.06 0.91 1. 0.94
    let private gold = MeshColor.glow 1. 0.79 0.11 0.96

    // Der achteckige Querschnitt bleibt auch bei laufendem Rotor ortsfest.
    let private disc center r depth =
        [|for i in 0..3 ->
              CivilStations.OrientedBlock(center,v (r*0.924) (r*0.383) depth,
                                          Quat.fromAxisAngle Vec3.unitZ (float i*tau/8.))|]

    // Beide Ansaugstutzen zeigen nach Osten. Die Warnhauben sitzen auf den vorderen Flanschen.
    let private casing = mesh (fun b ->
        for z0,z1,r,c in [-168.,-96.,41.,teal;-120.,-92.,55.,steel;-92.,75.,77.,snow
                          -87.,-50.,81.,teal;28.,52.,81.,teal;73.,93.,92.,steel
                          93.,98.,87.,snow;98.,101.,76.,deep] do
            wheel b z0 z1 r c
        for i in 0..15 do
            let a = float i*tau/16.
            beam b (xy a 77. -60.) (xy a 77. 74.) 3. steel
            beam b (xy a 84. 97.) (xy a 84. 113.) 4. teal
            beam b (xy a 84. 111.) (xy (a+tau/16.) 84. 111.) 4. snow
        drum b 0. 84. 82. 118. 13. steel
        drum b 0. 84. 114. 133. 19. deep
        drum b 0. 84. 133. 157. 16. warning
        drum b 0. 84. 157. 162. 18. snow)
    let private rotor = mesh (fun b ->
        for i in 0..11 do
            let a = float i*tau/12.
            beam b (xy a 17. 5.) (xy (a+0.38) 46. 7.) 6.5 alloy
            beam b (xy (a+0.38) 46. 7.) (xy (a+0.47) 75. 6.) 7. snow
            beam b (xy (a+0.47) 61. 13.) (xy (a+0.47) 73. 13.) 2. teal
        wheel b -4. 15. 23. teal
        wheel b 15. 23. 16. alloy
        wheel b 23. 26. 8. warm)
    let private header = mesh (fun b ->
        box b -31. -79. 0. 93. 17. 185. steel
        box b -21. -114. 0. 79. 21. 136. teal
        for i in -7..7 do box b 59. -113. (float i*17.) 2. 6. 5. warm
        for s in sides do
            let z = s*107.
            drum b -66. z 69. 156. 21. teal
            for y in [84.;122.;146.] do drum b -66. z y (y+9.) 25. alloy
            tube b (v -66. 150. z) (v -66. 150. 0.) 19. 14 snow
            tube b (v -151. 0. z) (v -151. 0. 0.) 28. 14 steel
        drum b -151. 0. -22. 156. 32. teal
        tube b (v -151. 150. 0.) (v -55. 150. 0.) 24. 16 steel
        for y in [21.;52.;83.;114.] do drum b -151. 0. y (y+17.) 36. snow)
    let compressor =
        let pair x = [|for s in sides -> frame (v x 0. (s*107.)) (Math.PI/2.)|]
        let body =
            [|yield! disc (v 0. 0. 13.) 84. 104.
              yield! disc (v 0. 0. -129.) 46. 39.
              yield block 0. 0. 121. 17. 17. 6.
              yield block 0. 122. 84. 17. 40. 17.|]
        site "Verdichter West" "Bei Hochdruck aus 370 bis 510 Metern messen"
            (v -3770. -1130. -780.) 295.
            [|part casing (pair 0.) body
              { part rotor (pair 101.) [||] with Motion=CivilStations.Roll 1.36 }
              part header once
                  [|block -31. -79. 0. 93. 17. 185.; block -21. -114. 0. 80. 21. 136.
                    block -151. 0. 0. 28. 28. 107.; block -151. 77. 0. 34. 99. 34.
                    block -102. 150. 0. 47. 24. 24.; block -66. 150. 0. 21. 19. 107.
                    block -66. 111. -107. 23. 45. 23.; block -66. 111. 107. 23. 45. 23.|]|]
            [|for s in sides -> v 102. 146. (s*107.)|]

    // Zwei gezahnte Scheiben in der YZ-Ebene. Zwischen den Zahnspitzen bleiben 210 m frei.
    let private blade = mesh (fun b ->
        wheel b -4. 4. 100. alloy
        for i in 0..27 do
            let a = float i*tau/28.
            let tooth z = [|xy a 97. z;xy (a+0.17) 118. z;xy (a+0.19) 97. z|]
            b.Loft([|tooth -3.;tooth 3.|],true,true,snow)
            for s in sides do
                beam b (xy a 80. (s*4.)) (xy (a+0.15) 80. (s*4.)) 2. steel
                if i%2=0 then beam b (xy a 36. (s*4.)) (xy (a+0.16) 65. (s*4.)) 4. deep
        wheel b -8. 8. 33. teal
        wheel b -10. 10. 24. copper)
    let private axle = mesh (fun b -> wheel b -116. 116. 16. steel)
    let private sawFrame = mesh (fun b ->
        for s in sides do
            let y = s*223.
            for x in [-101.;101.] do
                box b x y 0. 17. 17. 159. teal
                tube b (v (x*0.68) y 0.) (v (x*1.25) y 0.) 31. 12 steel
                tube b (v (x*1.25) y 0.) (v (x*1.32) y 0.) 23. 12 warm
                box b x 0. (s*149.) 15. 222. 12. snow
                for h in [-185.;0.;185.] do box b x h (s*149.) 19. 24. 16. teal
            for t in sides do
                let z = t*132.
                box b 0. (s*80.) z 212. 10. 15. steel
                box b 0. (s*80.) (t*116.) 209. 5. 3. lane
                for x in [-205.;205.] do
                    box b x (s*44.) z 8. 44. 12. teal
                    box b x (s*44.) (t*118.) 10. 44. 4. lane
                    beam b (v x (s*80.) z) (v (x*0.50) (s*169.) (t*149.)) 7. snow)
    let saw =
        let axles = [|for s in sides -> frame (v 0. (s*223.) 0.) (s*Math.PI/2.)|]
        let housing =
            [|for s in sides do
                  for x in [-101.;101.] do
                      yield block x (s*223.) 0. 17. 17. 159.
                      yield block x (s*223.) 0. 33. 30. 30.
                      yield block x 0. (s*149.) 16. 222. 14.
                  for t in sides do
                      yield block 0. (s*80.) (t*132.) 212. 10. 19.
                      yield block (s*205.) 0. (t*132.) 10. 88. 18.
                      for u in sides do
                          yield CivilStations.OrientedBlock(v (u*154.) (s*124.) (t*141.),
                                    v 69. 8. 16.,Quat.fromAxisAngle Vec3.unitZ (-u*s*0.715))|]
        site "Eissäge" "Der türkis beleuchteten Schneise zwischen den Sägeblättern folgen"
            (v 3170. -1960. -1450.) 360.
            [|part sawFrame once housing
              part axle axles [|yield! disc Vec3.zero 114. 5.; yield block 0. 0. 0. 16. 16. 116.|]
              { part blade axles [||] with Motion=CivilStations.Roll 0.91 }|]
            [|for x in [-218.;218.] do for z in [-118.;118.] -> v x 0. z|]

    // Zwei Rippenbänke strahlen die Restwärme seitlich ab.
    let private accumulator = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-147.,24.;-110.,52.;102.,52.;142.,28.|] snow
        for y,r,h,c in [-144.,34.,17.,steel;-106.,56.,29.,teal;-44.,54.,9.,copper
                        2.,54.,9.,copper;54.,55.,29.,teal;91.,56.,14.,steel;131.,37.,13.,teal] do
            drum b 0. 0. y (y+h) r c
        for i in 0..11 do
            let a = float i*tau/12.
            let x,z = 53.*cos a,53.*sin a
            box b x -12. z 2. 65. 2. (if i%3=0 then hot else steel))
    let private radiators = mesh (fun b ->
        box b 0. -66. 31. 146. 25. 49. teal
        for s in sides do
            box b (s*141.) 42. 29. 19. 103. 37. steel
            for y in [-53.;137.] do box b (s*226.) y 29. 97. 9. 39. teal
            box b (s*317.) 42. 29. 8. 99. 39. snow
            for i in 0..9 do
                let y = float i*18.-39.
                box b (s*232.) y 29. 79. 6. 34. copper
                for z in [-5.;63.] do box b (s*232.) y z 77. 3. 2. hot
            for x in [173.;227.;281.] do
                for z in [-9.;67.] do box b (s*x) 42. z 3. 91. 3. steel
            tube b (v (s*106.) -108. 8.) (v (s*216.) -108. 8.) 13. 12 snow
            drum b (s*216.) 8. -120. -49. 14. steel
        for z0,z1,r,c in [-103.,-30.,39.,deep;-122.,-91.,53.,brass;-138.,-122.,41.,deep
                          -155.,-137.,31.,gold;-158.,-155.,20.,steel] do wheel b z0 z1 r c)
    let private collar = mesh (fun b ->
        for i in 0..7 do
            let a = float i*tau/8.
            beam b (xy a 44. 0.) (xy (a+tau/8.) 44. 0.) 6. brass
            beam b (xy a 45. 18.) (xy a 45. -12.) 5.5 gold)
    let private socket = v 0. 0. -162.
    let storage =
        let tanks =
            [|yield frame (v 0. 51. 0.) 0.
              for s in sides do yield frame (v (s*107.) -56. 34.) 0.|]
        let supports =
            [|yield block 0. -66. 31. 146. 25. 49.
              yield block 0. 0. -94. 49. 49. 64.
              for s in sides do
                  yield block (s*225.) 42. 29. 100. 104. 41.
                  yield block (s*161.) -108. 8. 55. 13. 13.
                  yield block (s*216.) -85. 8. 14. 36. 14.|]
        site "Wärmespeicher Nord" "Am goldenen Anschluss zwischen den Wärmetauschern ankoppeln"
            (v -2300. 1910. 2590.) 375.
            [|part accumulator tanks
                  [|block 0. 0. 0. 49. 111. 49.; block 0. -127. 0. 33. 20. 33.
                    block 0. 127. 0. 34. 18. 34.|]
              part radiators once supports
              { part collar [|frame (v 0. 0. -138.) 0.|] [||] with Motion=CivilStations.Roll 0.31 }|]
            [|socket;v -318. 151. 29.;v 318. 151. 29.|]
    let coupling = storage.Position + socket

    // Offene Reiftrichter. Pro Segment folgt eine dünne Kollisionsplatte der Schräge.
    let private funnel = mesh (fun b ->
        wheel b -119. -63. 35. teal
        wheel b -71. -61. 40. steel
        wheel b -61. -59. 31. deep
        for i in 0..15 do
            let a,c = float i*tau/16.,float (i+1)*tau/16.
            let p,q,r,t = xy a 34. -62.,xy c 34. -62.,xy c 112. 83.,xy a 112. 83.
            for s in sides do
                let inside = v 0. 0. (s*500.)
                let paint = if s>0. then teal elif i%3=0 then alloy else snow
                b.TriangleOutward(p,q,r,inside,paint)
                b.TriangleOutward(p,r,t,inside,paint)
            beam b p t 3. steel
            beam b t r 5. snow
            beam b (xy a 108. 81.) (xy c 108. 81.) 2. lane
            if i%2=0 then beam b (xy a 61. -7.) (xy a 88. 48.) 4. alloy)
    let private suction = mesh (fun b ->
        for i in 0..5 do
            let a = float i*tau/6.
            beam b (xy a 8. 0.) (xy (a+0.37) 28. 0.) 4. snow
        wheel b -4. 7. 11. copper)
    let private drains = mesh (fun b ->
        box b 0. -52. -89. 53. 90. 45. teal
        for y in [-106.;-32.;16.] do box b 0. y -89. 59. 8. 51. snow
        for x in [-32.;-16.;0.;16.;32.] do box b x -66. -43. 5. 14. 2. warm
        for s in sides do
            let x = s*184.
            for y in [-115.;18.] do tube b (v 0. y -89.) (v x y -89.) 17. 14 snow
            drum b x -89. -135. 0. 21. steel
            for y in [-88.;-61.;-34.] do drum b x -89. y (y+9.) 25. teal
            tube b (v x -115. -89.) (v x -115. 102.) 17. 14 alloy
            for z in [-55.;-11.;33.;77.] do
                tube b (v x -115. z) (v x -115. (z+13.)) 22. 14 snow
            tube b (v x -115. 86.) (v x -115. 112.) 32. 16 copper
            tube b (v x -115. 112.) (v x -115. 120.) 25. 16 deep
            for i in 0..5 do
                let a = float i*tau/6.
                let p t = v (x+24.*cos t) (24.*sin t-115.) 121.
                beam b (p a) (p (a+tau/6.)) 3. warm
                beam b (v x -115. 121.) (p a) 2. brass)
    let private taps = [|v -184. -115. 126.;v 184. -115. 126.|]
    let condenser =
        let pair z = [|for s in sides -> frame (v (s*184.) 23. z) 0.|]
        let shell =
            [|yield block 0. 0. -85. 34. 34. 34.
              for i in 0..15 do
                  let a = (float i+0.5)*tau/16.
                  let q = Quat.fromAxisAngle Vec3.unitZ a * Quat.fromAxisAngle Vec3.up 0.486
                  yield CivilStations.OrientedBlock(xy a 72. 10.5,v 5. 22. 86.,q)|]
        let plumbing =
            [|yield block 0. -52. -89. 55. 90. 47.
              for y in [-115.;18.] do yield block 0. y -89. 184. 17. 17.
              for x in [-184.;184.] do
                  yield block x -68. -89. 22. 67. 22.
                  yield block x -115. 0. 20. 20. 89.
                  yield block x -115. 105. 32. 32. 19.|]
        site "Kondensatfänger" "Beide Messventile unter den Reiftrichtern prüfen"
            (v 1650. 1840. -3850.) 335.
            [|part funnel (pair 0.) shell
              part drains once plumbing
              { part suction (pair -54.) [||] with Motion=CivilStations.Roll 0.85 }|]
            taps
    let valves = taps |> Array.map (fun p -> condenser.Position + p)

    let all = [| compressor; saw; storage; condenser |]
