namespace SpaceEngine

open System

/// Sechs Wohnhöfe über dem Hitzeschild. Die Gasse bleibt in beiden
/// Richtungen auf der Z-Achse frei, auch wenn die Seilbahn kreuzt.
[<RequireQualifiedAccess>]
module Kupferblock =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private pipe = IndustryMeshes.pipeRun
    let private box (b: MeshBuilder) x y z w h d paint = b.Box(v x y z,v w h d,paint)
    let private soot = MeshColor.rgb 0.044 0.041 0.046
    let private iron = MeshColor.metal 0.17 0.192 0.201
    let private tin = MeshColor.metal 0.41 0.396 0.355
    let private copper = MeshColor.rgb 0.46 0.154 0.058
    let private oxide = MeshColor.rgb 0.235 0.066 0.033
    let private enamel = MeshColor.rgb 0.57 0.469 0.311
    let private patina = MeshColor.rgb 0.063 0.264 0.24
    let private ochre = MeshColor.rgb 0.78 0.377 0.047
    let private amber = MeshColor.glow 1. 0.56 0.067 0.9
    let private blue = MeshColor.glow 0.23 0.88 1. 0.88
    let private ember = MeshColor.glow 0.94 0.108 0.022 0.61
    let private panes =
        [| amber; MeshColor.glass 0.056 0.076 0.08 0.07
           MeshColor.glow 1. 0.728 0.268 0.78; MeshColor.glow 0.73 0.312 0.051 0.48
           MeshColor.glow 1. 0.665 0.09 0.95 |]

    // Eine Lage Glas vor dem dunklen Fassadenband. Halb geschlossene Läden
    // und unterschiedlich große Küchenfenster brechen das Raster auf.
    let private windows (b: MeshBuilder) (center: Vec3) (outward: Vec3) span floors count seed =
        let along = Vec3.cross Vec3.up outward
        let at x y d = center + along*x + Vec3.up*y + outward*d
        let panel x y w h d color =
            b.PolygonOutward([|at (x-w) (y-h) d;at (x+w) (y-h) d
                               at (x+w) (y+h) d;at (x-w) (y+h) d|],center,color)
        let step = span/float count
        for i in 0..floors-1 do
            let y = float i*8.
            panel 0. y (span*0.5) 2.45 0.13 soot
            for j in 0..count-1 do
                let key = (seed+13*j+7*i+3*i*j+j*j)%37
                let x = step*(float j+0.5)-span*0.5
                let w = step*(if key%4=0 then 0.246 else 0.365)
                let h = if key%6=0 then 0.81 else 1.48
                panel x (y+h-1.48) w h 0.24 panes.[key%panes.Length]
                if key%3=0 then panel x y 0.2 1.53 0.3 iron

    // Die Rückwand ist ein Hochhaus. Die beiden kurzen Flügel enden
    // auf verschiedenen Etagen, dazwischen liegt der offene Markthof.
    let private court = mesh (fun b ->
        let add = box b
        add 125. -47. 0. 66. 8. 51. iron
        add 125. -39. 0. 64. 1.3 50. copper
        add 104. -37.65 0. 37. 0.22 18. tin
        add 170. 10. 0. 20. 49. 48. oxide
        add 170. 59. 0. 21.6 2. 50. iron
        add 170. 62. -7. 15. 1.5 36. enamel
        for i in -3..3 do
            add 170. 65. (float i*9.-7.) 12. 3. 1.2 patina
        for side in sides do
            let normal = Vec3.unitZ*side
            windows b (v 170. -32. (side*48.)) normal 33. 11 5 (if side>0. then 9 else 2)
            for y in [-9.;16.;41.] do add 170. y (side*48.4) 20. 0.83 1.1 copper
            let z = side*35.
            let rows = if side>0. then 8 else 6
            let h = float rows*4.
            let top = -38.+2.*h
            add 111. (h-38.) z 40. h 13. (if side>0. then copper else enamel)
            add 111. top z 41.5 1.2 14.5 soot
            add 113. (top+1.6) z 36. 0.72 11. tin
            add 125. (top+4.) z 12. 2.8 7. iron
            for i in -2..2 do add (125.+float i*4.) (top+7.) z 1. 0.65 6. patina
            windows b (v 71. -33. z) -Vec3.unitX 21. rows 3 (rows+3)
            for s in sides do
                let wall = z+s*13.
                windows b (v 111. -33. wall) (Vec3.unitZ*s) 72. rows 10 (rows+int (s*5.))
                for i in 0..2..rows-1 do
                    add 110. (float i*8.-36.) (wall+s) 39. 0.7 1.65 iron
                add 72. (h-38.) wall 1.4 h 1.3 ochre
                add 98. (h-38.) wall 1. h 0.94 oxide
            // Durchgehende Laubengänge zur außenliegenden Treppe.
            for i in 0..2..rows-1 do
                let y = float i*8.-36.
                add 67. y z 4.7 0.7 14.5 iron
                add 62.7 (y+2.6) z 0.42 0.42 14.4 tin
                beam b (v 65. y (z-11.)) (v 65. (y+8.) (z+11.)) 1.05 copper
                beam b (v 65. (y+8.) (z+11.)) (v 65. (y+16.) (z-11.)) 1.05 copper
            for dz in [-12.;12.] do
                add 63. (h-38.) (z+dz) 0.86 h 0.86 tin
            for i in 0..3 do
                let x = 81.+float i*17.
                add x -34. (side*17.) 6.1 3.5 4.4 iron
                add x -30. (side*16.) 7. 0.78 6. (if i%2=0 then patina else ochre)
                add x -32. (side*12.5) 4.8 1. 0.26 panes.[i]
        windows b (v 190. -33. 0.) Vec3.unitX 88. 11 13 3
        windows b (v 150. -33. 0.) -Vec3.unitX 38. 11 6 16
        for z in [-42.;-18.;18.;42.] do
            add 191. 10. z 1.52 49. 1.4 copper
            add 149. 41. z 1.5 17. 1.4 enamel
        for i in 0..2 do
            let y = 28.+float i*8.
            add 148. y 0. 3. 0.7 48. iron
            add 144.9 (y+1.4) 0. 0.47 1.4 48. patina
        add 58.8 -45. 0. 0.52 1.4 43. soot
        for i in -3..3 do add 58.2 -45. (float i*12.) 0.3 0.53 3.1 blue)

    let private levels = [|-106.,0.;0.,20.;106.,10.|]

    // Mit der Schräglage der Schuppen steigen die seitlichen Schildränder
    // an. Die roten Fugen sind von der Glutsohle aus sichtbar.
    let private skirt = mesh (fun b ->
        let tile x0 y0 x1 y1 z d h color =
            b.Slab([|v x0 y0 (z-d);v x1 y1 (z-d);v x1 y1 (z+d);v x0 y0 (z+d)|],
                   [|h;h;h;h|],Vec3.up,color)
        for i in 0..7 do
            let z = float i*40.-140.
            tile 58. -99. 196. -86. z 20. 4. soot
            tile 196. -86. 236. -57. z 20. 4. iron
            for j in 0..3 do
                let x = 59.+float j*34.
                let y = -104.+float j*3.2
                let color = if (i+j)%3=0 then oxide else iron
                tile x y (x+32.7) (y+3.1) z 18.9 2. color
                tile (x+4.) (y-1.9) (x+28.) (y+0.4) (z-17.) 0.56 0.56 ember
            tile 198. -90. 235. -63. z 18.7 1.8 (if i%3=1 then copper else oxide)
            beam b (v 192. -79. z) (v 235. -51. z) 2.3 tin
            beam b (v 188. -54. z) (v 234. -55. z) 1.72 copper
        box b 235. -55. 0. 3. 3. 160. copper
        box b 125. -60. 0. 67. 5. 159. iron
        for z,rise in levels do
            for s in sides do
                let at x y = v x y (z+s*40.)
                beam b (at 67. -97.) (at 107. -61.) 3.1 oxide
                beam b (at 185. -86.) (at 148. -61.) 3.1 oxide
                beam b (at 71. -98.) (at 71. -61.) 2.55 tin
                beam b (at 182. -86.) (at 182. -61.) 2.55 tin
            if rise>0. then
                box b 125. (-55.+rise*0.5) z 61. (rise*0.5) 48. soot
                for i in -3..3 do
                    box b 63. (-55.+rise*0.5) (z+float i*14.) 2. (rise*0.5) 1.5 copper
        for x,y in [76.,-79.;92.,-82.;159.,-74.] do
            tube b (v x y -156.) (v x y 156.) 4.1 10 copper
            for i in -3..3 do
                let z = float i*50.
                tube b (v x y (z-1.6)) (v x y (z+1.6)) 5.2 10 tin)

    // Zwei Filterpatronen in einem gemeinsamen Wechselgestell. Der kurze
    // Rücklauf mündet über den Dächern, die Sammelleitung versorgt alle Höfe.
    let private filters = mesh (fun b ->
        let add = box b
        let p y z = v 211. y z
        for z,cap in [-54.,147.;-14.,111.] do
            let drum y0 y1 r paint = tube b (p y0 z) (p y1 z) r 16 paint
            drum -60. cap 13. iron
            drum -36. 60. 15.8 patina
            drum 62. (cap-14.) 15. copper
            for y in [-39.;-13.;17.;47.;63.;cap-17.] do
                drum y (y+3.) 17.2 tin
                drum (y+3.) (y+5.) 16.3 soot
            for i in 0..7 do
                let a = float i*Math.PI/4.
                let x,d = 211.+16.*cos a,z+16.*sin a
                add x 12. d 0.94 48. 0.94 iron
                add x (cap-6.) d 1.1 6. 1.1 enamel
            drum (cap-10.) (cap-5.) 13.3 amber
            drum (cap-1.) (cap+2.) 17. iron
            drum (cap+2.) (cap+3.) 13. soot
            for i in -2..2 do add 211. (cap+3.5) (z+float i*4.) 10. 0.58 0.8 tin
            for y in [-51.;28.;55.] do add 198. y z 12. 3. 10. oxide
        pipe b [|p 103. -54.;p 103. -42.;p 86. -29.;p 86. -14.|] 4.7 ochre
        pipe b [|p 96. -14.;v 183. 96. -14.;v 171. 85. -14.|] 4.4 patina
        for y in [-20.;-6.] do
            pipe b [|v 187. y -133.;v 202. y -133.;v 211. y -121.;p y -66.|] 3.3 copper
            pipe b [|p y -2.;p y 129.;v 202. y 138.;v 187. y 138.|] 3.3 copper
            for z in [-115.;-88.;7.;43.;78.;113.] do
                tube b (p y (z-1.)) (p y (z+1.)) 4.6 10 tin
                add 200. y z 10. 1.5 2. iron
        IndustryMeshes.mast b (p 150. -54.) 28. 4.)

    let private crossing = mesh (fun b ->
        let add = box b
        add 0. -99. 0. 60. 4. 160. soot
        for i in -3..3 do
            let x = float i*16.
            add x -95. 0. 6.8 1. 159. iron
            add x -104. 0. 6.9 1.6 159. oxide
            for j in -2..2 do add x -106. (float j*64.) 0.77 0.65 25. ember
        for s in sides do
            for i in -3..3 do
                let z = float i*44.
                add (s*42.) -93. z 2.5 1.2 17. patina
                add (s*42.) -91.8 z 0.87 0.42 13. blue
            // Bahnsteige und Dachstiele sitzen auf den mittleren Höfen.
            add (s*139.) 82. 0. 19. 2. 14. iron
            add (s*140.) 96. 0. 8. 12. 12. copper
            add (s*137.) 108. 0. 20. 2. 14. ochre
            add (s*131.9) 92. 0. 0.42 4. 8. soot
            add (s*131.4) 97. 0. 0.28 0.88 8. amber
            for t in sides do
                let at x y = v (s*x) y (t*11.)
                beam b (at 148. 58.) (at 121. 82.) 1.8 oxide
                beam b (at 121. 82.) (at 121. 108.) 1.1 tin
            tube b (v -138. 102. (s*3.)) (v 138. 102. (s*3.)) 1.06 10 tin)

    let private cabin = mesh (fun b ->
        let add = box b
        let axle x0 x1 r paint = tube b (v x0 91. 0.) (v x1 91. 0.) r 12 paint
        axle -12. 12. 5.6 ochre
        add 0. 97. 0. 9. 1. 3.7 iron
        for s in sides do
            axle (s*9.5) (s*10.4) 5.9 iron
            axle (s*12.) (s*12.3) 4.5 soot
            axle (s*12.3) (s*12.5) 3.3 blue
            add 0. 91. (s*5.45) 9.3 2.2 0.24 soot
            for i in -2..2 do add (float i*3.5) 91. (s*5.76) 1.37 1.57 0.17 amber
            for t in sides do
                add (s*7.) 99. (t*3.) 1.1 2.5 1.1 copper
                tube b (v (s*5.) 102. (t*3.)) (v (s*9.) 102. (t*3.)) 1.8 10 iron)

    /// Halt der Werksbarkasse, von +Z anzufliegen.
    let bargeStop = v -104. 0. 232.

    let private pier = mesh (fun b ->
        let add = box b
        add -104. -7. 173. 24. 2.2 19. iron
        add -104. 1. 161. 21. 6. 8. enamel
        add -104. 0. 169. 9. 5. 0.8 soot
        add -104. 6. 170. 10. 0.7 1.3 blue
        for s in sides do
            let x = -104.+s*21.
            beam b (v x -25. 152.) (v x -8. 191.) 1.8 oxide
            add x 0. 187. 1.6 7. 1.6 ochre
            add x 8. 187. 1.8 1.3 1.8 amber
            add (-104.+s*8.) -4.74 180. 0.75 0.25 11. ochre
            for i in 0..2 do
                let z = 173.+float i*5.
                add (-104.+s*15.) -2. z 3. 2.9 2.1 (if i=1 then copper else patina)
                add (-104.+s*15.) 1. z 1.6 0.22 1.95 tin)

    let site : CivilStations.Site =
        let banks = [|frame Vec3.zero 0.;frame Vec3.zero Math.PI|]
        let courts =
            [|for z,rise in levels do
                  yield frame (v 0. rise z) 0.
                  yield frame (v 0. rise -z) Math.PI|]
        let parts =
            [| part skirt banks
                   [|block 127. -93. 0. 69. 11. 160.;block 217. -70. 0. 21. 18. 160.
                     block 125. -69. 0. 67. 14. 159.;block 125. -45. 0. 61. 10. 48.
                     block 125. -50. 106. 61. 5. 48.|]
               part court courts
                   [|block 125. -47. 0. 66. 9. 51.;block 170. 12. 0. 22. 54. 49.
                     block 106. -14. -35. 44. 26. 14.;block 106. -6. 35. 44. 34. 14.|]
               part filters banks
                   [|block 211. 47. -54. 17. 104. 17.;block 211. 28. -14. 17. 87. 17.
                     block 211. 164. -54. 2. 14. 2.;block 205. -13. 0. 10. 11. 138.|]
               part crossing CivilStations.once
                   [|block 0. -99. 0. 60. 7. 160.;block 0. 102. 0. 132. 1.1 4.
                     block -138. 95. 0. 19. 15. 14.;block 138. 95. 0. 19. 15. 14.|]
               { part cabin CivilStations.once [|block 0. 91. 0. 12.5 6. 6.|]
                     with Motion=CivilStations.Shuttle(v 117. 0. 0.,0.17) }
               part pier CivilStations.once
                   [|block -104. -7. 173. 24. 2.2 19.;block -104. 1. 161. 21. 6. 9.
                     block -125. 1. 187. 1.8 8. 1.8;block -83. 1. 187. 1.8 8. 1.8|] |]
        { Name="Schichtkessel »Kupferblock«"; Role="Wohnhöfe und Werksbarkasse"
          Position=OfenLayout.kupferblock; Rotation=Quat.fromAxisAngle Vec3.up -0.55
          Radius=310.; Parts=parts
          Lamps=[|v 211. 178. -54.;v -211. 178. 54.
                  v -235. -55. -160.;v 235. -55. 160.;v -125. 8. 187.;v -83. 8. 187.|] }
