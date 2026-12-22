namespace SpaceEngine

open System

/// Bergungswerft Dortmond. Alle Maße in Metern, die Seilprüfung öffnet nach ±Z.
[<RequireQualifiedAccess>]
module DortmondYard =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private drum = CivilStations.cylinder
    let private tower = CivilStations.tower
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }

    let private dark = MeshColor.rgb 0.048 0.057 0.071
    let private steel = MeshColor.metal 0.28 0.32 0.35
    let private silver = MeshColor.metal 0.63 0.67 0.68
    let private rust = MeshColor.rgb 0.48 0.113 0.036
    let private yellow = MeshColor.rgb 0.98 0.52 0.045
    let private amber = MeshColor.glow 1. 0.42 0.05 0.94
    let private ember = MeshColor.glow 1. 0.11 0.014 0.95
    let private hot = MeshColor.glow 1. 0.83 0.39 0.98
    let private cyan = MeshColor.glow 0.025 0.95 0.84 0.95

    // Zwei Gitterstützen tragen die Kranbrücke. Der Steuerstand sitzt außen am rechten Fuß.
    let private pier = mesh (fun b ->
        box b 0. -191. 0. 42. 29. 90. dark
        box b 0. -167. 0. 44. 8. 92. rust
        for s in sides do
            box b 0. -195. (s*87.) 36. 10. 5. yellow
            for t in sides do
                box b (s*28.) -10. (t*37.) 7. 152. 7. rust
                beam b (v (s*28.) -159. (t*81.)) (v (s*28.) -62. (t*37.)) 6. steel
            for i in 0..4 do
                let y = float i*60.-160.
                let a = if i%2=0 then 1. else -1.
                beam b (v (a*28.) y (s*37.)) (v (-a*28.) (y+60.) (s*37.)) 4. yellow
                beam b (v (s*28.) y (a*37.)) (v (s*28.) (y+60.) (-a*37.)) 4. steel
                box b 0. y (s*37.) 32. 3. 7. rust)
    let private bridge = mesh (fun b ->
        for z in [-39.;39.] do
            for y in [143.;203.] do box b 0. y z 275. 8. 9. rust
            for i in -5..4 do
                let x = float i*54.
                let y = if i%2=0 then 143. else 203.
                beam b (v x y z) (v (x+54.) (346.-y) z) 5. yellow
            for s in sides do box b (s*266.) 173. z 8. 31. 10. steel
        for x in [-266.;-210.;0.;210.;266.] do
            box b x 144. 0. 8. 7. 40. steel
            box b x 204. 0. 8. 7. 40. steel
        // Laufkatze und vier gespannte Tragseile mit angeschlagenem Antriebsblock.
        box b -42. 175. 0. 67. 42. 50. yellow
        box b -42. 218. 0. 44. 13. 32. steel
        for s in sides do
            box b -42. 172. (s*51.) 55. 19. 2. dark
            for i in -3..3 do box b (float i*15.-42.) 172. (s*54.) 3. 14. 2. amber
            for t in sides do
                let x,z = -42.+s*54.,t*32.
                tube b (v x -4. z) (v x 134. z) 2.8 8 silver
                box b x 0. z 9. 8. 10. yellow
            box b (-42.+s*54.) -47. 0. 8. 46. 48. yellow
        box b -42. -47. 0. 84. 39. 45. steel
        for x in [-77.;-7.] do
            tube b (v x -47. -52.) (v x -47. 54.) 32. 14 dark
            for z in [-55.;55.] do
                tube b (v x -47. (z*0.94)) (v x -47. z) 29. 14 rust
                tube b (v x -47. z) (v x -47. (z*1.03)) 22. 14 dark
        box b 210. -184. 96. 36. 27. 13. yellow
        box b 210. -184. 110. 27. 19. 2. dark
        for x in [191.;229.] do box b x -184. 113. 3. 15. 2. amber
        for y in [-194.;-184.;-174.] do box b 210. y 113. 9. 2. 2. hot
        box b 202. -184. 113. 2. 11. 2. hot
        box b 218. -189. 113. 2. 6. 2. hot)
    let private console = v 210. -184. 120.
    let crane =
        site "Schwerlastkran 6" "In der Hubpause das gelbe Pult am rechten Kranfuß prüfen"
            (v -2860. -860. -1940.) 375.
            [|part pier [|for s in sides -> frame (v (s*210.) 0. 0.) 0.|]
                  [|block 0. -190. 0. 44. 31. 92.; block 0. -10. 0. 35. 152. 44.
                    block 0. -131. 0. 34. 29. 74.|]
              part bridge once
                  [|yield block 0. 173. 0. 275. 38. 48.
                    yield block -42. 182. 0. 67. 49. 55.
                    yield block -42. -43. 0. 84. 51. 55.
                    for x in [-96.;12.] do
                        for z in [-32.;32.] do yield block x 68. z 3. 66. 3.
                    yield block 210. -184. 99. 36. 27. 16.|]|]
            [|console; v -266. 215. 0.; v 266. 215. 0.|]
    let cranePanel = crane.Position + console

    // Der glühende Schmelzspiegel liegt unter dem Rand der segmentierten Ofenmündung.
    let private stack = mesh (fun b ->
        tower b 0. 0. [|-197.,39.;-141.,66.;-33.,75.;63.,64.;125.,47.;189.,47.|] rust
        for y,r,h,c in [-179.,53.,14.,steel;-142.,71.,17.,dark;-78.,77.,10.,steel
                        -36.,78.,8.,ember;58.,68.,9.,yellow;119.,54.,24.,dark;163.,52.,13.,steel] do
            drum b 0. 0. y (y+h) r c
        drum b 0. 0. 185. 192. 47. ember
        drum b 0. 0. 192. 194. 38. amber
        drum b 0. 0. 194. 196. 26. hot
        for i in 0..11 do
            let a = float i*Math.PI/6.
            let p r y = v (r*cos a) y (r*sin a)
            tube b (p 45. 177.) (p 54. 211.) 9. 8 steel
            tube b (p 71. -121.) (p 79. -34.) 4.5 8 silver
            tube b (p 79. -34.) (p 64. 65.) 4.5 8 dark
            tube b (p 49. 142.) (p 49. 163.) 3.5 6 amber)
    let private plumbing = mesh (fun b ->
        box b 0. -140. 0. 239. 18. 72. steel
        box b 0. -152. 0. 241. 4. 73. yellow
        for s in sides do
            let x = s*213.
            tower b x 21. [|-129.,24.;-110.,39.;32.,39.;49.,27.;55.,16.|] silver
            for y in [-102.;-33.;19.] do drum b x 21. y (y+10.) 42. rust
            drum b x 21. 51. 105. 13. dark
            tube b (v x 102. 21.) (v (s*109.) 102. 21.) 12. 12 steel
            drum b x 21. 89. 115. 17. yellow
            for i in -2..2 do
                let y = float i*17.-66.
                tube b (v (s*89.) y 38.) (v (s*89.) y 97.) 6. 8 dark
                tube b (v (s*89.) y 97.) (v 0. y 97.) 6. 8 rust
        box b 0. -77. 93. 29. 52. 23. dark
        for y in [-101.;-85.;-69.;-53.] do box b 0. y 117. 24. 4. 2. amber)
    let furnace =
        site "Plasmaschmelze" "Die Ofentemperatur aus 340 bis 500 Metern ablesen"
            (v 3080. -1360. -1950.) 310.
            [|part stack [|for s in sides -> frame (v (s*89.) 0. -15.) 0.|]
                  [|block 0. -100. 0. 58. 97. 58.; block 0. -34. 0. 74. 98. 74.
                    block 0. 137. 0. 51. 74. 51.|]
              part plumbing once
                  [|yield block 0. -140. 0. 241. 18. 73.
                    yield block 0. -66. 96. 95. 41. 8.
                    yield block 0. -77. 93. 29. 52. 26.
                    for s in sides do
                        yield block (s*213.) -35. 21. 38. 89. 38.
                        yield block (s*213.) 78. 21. 16. 37. 16.
                        yield block (s*166.) 102. 21. 47. 12. 12.|]|]
            [|for s in sides -> v (s*89.) 218. -15.|]

    // Der gleiche Antrieb sitzt um 180° versetzt auf der Gegenseite.
    let private winch = mesh (fun b ->
        let wheel z0 z1 r c = tube b (v 0. 0. z0) (v 0. 0. z1) r 24 c
        wheel -74. 74. 62. dark
        for i in -6..6 do
            let z = float i*10.
            wheel (z-4.) (z+4.) 65. steel
        for s in sides do
            wheel (s*66.) (s*78.) 88. rust
            wheel (s*78.) (s*81.) 81. dark
            wheel (s*81.) (s*97.) 27. yellow
            for i in 0..9 do
                let a = float i*Math.PI/5.
                let p r = v (r*cos a) (r*sin a) (s*82.)
                beam b (p 26.) (p 79.) 5. (if i%2=0 then yellow else steel)
                tube b (p 69.) (p 69.+Vec3.unitZ*(s*6.)) 3.5 6 silver)
    let private rack = mesh (fun b ->
        box b 0. -137. 0. 272. 14. 123. rust
        for z in [-119.;119.] do
            box b 0. -136. z 264. 4. 6. yellow
            box b 0. -122. z 94. 3. 5. cyan
        for s in sides do
            let x = s*198.
            tube b (v x 0. -138.) (v x 0. 138.) 19. 12 silver
            for t in sides do
                let z = t*114.
                for dx in [-57.;57.] do beam b (v (x+dx) -126. z) (v x 0. z) 12. steel
                tube b (v x 0. (t*97.)) (v x 0. (t*134.)) 35. 12 rust
                tube b (v x 0. (t*134.)) (v x 0. (t*141.)) 15. 12 amber
                box b (s*109.) -15. z 7. 109. 10. dark
                for j in -2..2 do box b (s*106.) (float j*38.) z 5. 14. 12. cyan)
    let cable =
        let motors = [|frame (v -198. 0. 0.) 0.; frame (v 198. 0. 0.) Math.PI|]
        // Die Außenkontur der drehenden Trommeln bleibt fest.
        let solids =
            [|yield block 0. -137. 0. 272. 14. 125.
              for s in sides do
                  let x = s*198.
                  yield block x 0. 0. 60. 60. 66.
                  for t in sides do
                      yield block x 0. (t*74.) 82. 45. 12.
                      yield block x 0. (t*74.) 45. 82. 12.
                      yield block x 0. (t*114.) 33. 33. 27.
                      yield block x -81. (t*114.) 58. 48. 12.
                      yield block (s*109.) -15. (t*114.) 8. 109. 12.|]
        site "Seilprüfung Süd" "Zwischen den türkis markierten Pfosten hindurchfliegen"
            (v -1960. 1120. 3110.) 350.
            [|part rack once solids
              { part winch motors [||] with Motion=CivilStations.Roll 0.39 }|]
            [|for x in [-106.;106.] do for z in [-129.;129.] -> v x 94. z|]

    // Ein Paket steckt unter dem Stempel, zwei weitere liegen verzurrt auf dem Auslauf.
    let private bale = mesh (fun b ->
        box b 0. 0. 0. 42. 39. 45. dark
        for i in 0..6 do
            let y = float i*12.-36.
            let d = if i%3=0 then 48. else 46.
            box b (float (i%2)*5.-3.) y 0. 44. 5. d (if i%3=1 then rust else steel)
            for s in sides do
                let x = s*float ((i*17)%30)
                box b x y (s*d) 10. 4. 1.5 (if i=3 then yellow else dark)
        for s in sides do box b (s*25.) 0. 0. 3. 43. 50. silver)
    let private ram = mesh (fun b ->
        box b 18. -155. 0. 235. 20. 86. steel
        for i in -7..9 do
            let x = float i*27.+1.
            tube b (v x -135. -63.) (v x -135. 63.) 11. 10 dark
        for s in sides do
            box b 18. -146. (s*79.) 235. 19. 9. rust
            for i in -6..7 do box b (float i*32.) -146. (s*89.) 9. 12. 2. yellow
            for t in sides do
                let x,z = -82.+s*95.,t*75.
                drum b x z -134. 168. 14. silver
                for y in [-127.;117.] do drum b x z y (y+21.) 20. dark
            let x = -82.+s*48.
            drum b x 0. -22. 103. 21. silver
            drum b x 0. 45. 201. 33. rust
            for y in [45.;81.;188.] do drum b x 0. y (y+12.) 37. yellow
            for t in sides do
                let z = t*54.
                tube b (v x 166. 0.) (v x 166. z) 7. 8 steel
                tube b (v x 166. z) (v x 135. z) 7. 8 steel
        box b -82. 117. 0. 124. 22. 98. rust
        box b -82. -21. 0. 81. 17. 65. yellow
        box b -82. -37. 0. 84. 5. 68. dark
        for z in [-99.;99.] do
            box b -82. 117. z 79. 15. 2. dark
            for i in -4..4 do box b (float i*17.-82.) 117. z 4. 10. 3. amber)
    let press =
        let packages = [|for x in [-82.;40.;162.] -> frame (v x -82. 0.) 0.|]
        site "Ballenpresse" "Die gepressten Schrottpakete vom Auslauf aus prüfen"
            (v -3950. -1250. 460.) 335.
            [|part ram once
                  [|yield block 18. -149. 0. 235. 26. 91.
                    yield block -82. 117. 0. 124. 22. 102.
                    yield block -82. -23. 0. 84. 19. 68.
                    for s in sides do
                        yield block (-82.+s*48.) 23. 0. 21. 28. 21.
                        yield block (-82.+s*48.) 123. 0. 34. 78. 37.
                        for t in sides do yield block (-82.+s*95.) 20. (t*75.) 15. 148. 15.|]
              part bale packages [|block 0. 0. 0. 47. 43. 50.|]|]
            [|v 253. -120. -78.; v 253. -120. 78.; v -82. 143. 0.|]

    let all = [| crane; furnace; cable; press |]
