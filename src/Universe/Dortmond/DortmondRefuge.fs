namespace SpaceEngine

open System

/// Wohnraum und Stromversorgung der Bergungsflotte in Dortmond.
[<RequireQualifiedAccess>]
module DortmondRefuge =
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

    let private dark = MeshColor.rgb 0.032 0.050 0.069
    let private steel = MeshColor.metal 0.21 0.28 0.32
    let private silver = MeshColor.metal 0.67 0.72 0.71
    let private cream = MeshColor.rgb 0.83 0.77 0.62
    let private teal = MeshColor.rgb 0.036 0.33 0.29
    let private copper = MeshColor.metal 0.89 0.27 0.065
    let private ochre = MeshColor.rgb 0.96 0.46 0.04
    let private amber = MeshColor.glow 1. 0.39 0.045 0.96
    let private warm = MeshColor.glow 1. 0.72 0.33 0.89
    let private ice = MeshColor.glow 0.44 0.94 1. 0.98
    let private blue = MeshColor.glow 0.025 0.31 1. 0.96

    // Der alte Frachter trägt sechs Frachtkassetten je Seite unter den Balkonen.
    let private freighter = mesh (fun b ->
        let rib = ProceduralMeshes.hullSection 0.
        b.Loft([|rib -324. 21. -49. -14.; rib -284. 55. -75. -12.
                 rib -222. 87. -91. -12.; rib 229. 87. -91. -12.
                 rib 278. 72. -76. -18.|],true,true,teal)
        box b 0. -89. 0. 40. 7. 218. steel
        for s in sides do
            for i in 0..5 do
                let z = float i*72.-180.
                box b (s*86.) -50. z 8. 22. 34. (if i%3=0 then copper else steel)
                for j in -2..2 do box b (s*94.) -50. (z+float j*12.) 2. 20. 1. silver
            let engine z = v (s*41.) -43. z
            for a,c,r,paint in [265.,310.,30.,steel;286.,295.,32.,ochre
                                310.,335.,25.,dark;335.,338.,18.,blue;338.,339.,10.,ice] do
                tube b (engine a) (engine c) r 16 paint
            tube b (v (s*49.) -80. -204.) (v (s*49.) -80. 239.) 9. 10 dark
        // Steuerhaus mit umlaufendem Sonnendach am alten Bug.
        box b 0. 2. -251. 49. 19. 28. cream
        box b 0. 24. -251. 52. 8. 31. dark
        box b 0. 34. -251. 57. 3. 35. teal
        for j in -3..3 do box b (14.*float j) 24. -282. 6. 5. 1. warm
        box b 0. 24. 208. 23. 16. 16. teal
        for x,h in [-13.,128.;12.,96.] do
            drum b x 208. 38. h 2.1 silver
            drum b x 208. (h-6.) (h+1.) 3.6 amber
            box b x (h-22.) 208. 2. 2. 13. steel)

    let private decks = mesh (fun b ->
        for y,w,n in [0.,88.,15;32.,65.,12] do
            let d = 14.*float n+9.
            box b 0. y 0. w 16. d cream
            box b 0. y 0. (w+1.) 8. d dark
            box b 0. (y+15.) 0. (w+6.) 2. (d+2.) teal
            box b 0. (y-12.) 0. (w+7.) 2. (d+2.) silver
            for s in sides do
                for i in -n..n do
                    let z = 14.*float i
                    let light =
                        match (i+2*n+int y)%9 with
                        | 0 | 4 when i<>0 -> steel
                        | 2 | 5 -> amber
                        | _ -> warm
                    box b (s*(w+1.)) y z 1. 5. 5.5 light
                    if i%3=0 then box b (s*(w+3.)) y (z+7.) 4. 13. 1. cream
                box b (s*(w+7.)) (y-7.) 0. 0.7 0.7 d copper
                for j in -4..4 do box b (float j*12.) y (s*d) 5. 5. 1. warm)

    // Die Glashaube und die Rippen der Wintergärten folgen demselben Bogen.
    let private garden glazed = mesh (fun b ->
        let arch i z =
            let a = Math.PI*float i/8.
            v (48.*cos a) (36.*sin a) z
        let tint = MeshColor.glass 0.12 0.59 0.47 0.22
        for i in 0..7 do
            if glazed then
                b.PolygonOutward([|arch i -46.;arch i 46.;arch (i+1) 46.;arch (i+1) -46.|],Vec3.zero,tint)
                for z in [-46.;46.] do b.TriangleOutward(v 0. 0. z,arch i z,arch (i+1) z,Vec3.zero,tint)
            else
                for z in [-46.;0.;46.] do beam b (arch i z) (arch (i+1) z) 1. cream
                if i%2=0 then beam b (arch i -46.) (arch i 46.) 0.9 silver
        if not glazed then
            box b 0. 0. 0. 49. 2. 47. steel
            for s in sides do
                box b (s*19.) 3. 0. 14. 2. 41. copper
                box b (s*34.) 4. 0. 1. 1. 43. warm
                for i in -1..1 do
                    let h = if i=0 then 26. else 21.
                    tower b (s*19.) (float i*26.) [|4.,4.;11.,11.;h-5.,8.;h,2.|]
                        (if i=0 then MeshColor.rgb 0.13 0.46 0.08 else MeshColor.rgb 0.36 0.61 0.11))

    let linden =
        let roofs = [|for z in [-108.;0.;108.] -> frame (v 0. 49. z) 0.|]
        site "Wohnschiff »Linde«" "Die bewohnten Decks von beiden Seiten scannen"
            (v -3550. 2200. 1640.) 360.
            [|part freighter once
                  [|yield block 0. -52. 4. 91. 41. 226.
                    yield block 0. -42. -251. 63. 33. 31.
                    yield block 0. -33. -303. 37. 27. 21.
                    yield block 0. 10. -251. 53. 27. 32.
                    yield block 0. -46. 254. 76. 33. 24.
                    yield block 0. 27. 208. 23. 13. 16.
                    for s in sides do
                        yield block (s*41.) -43. 307. 27. 27. 32.
                        let h = if s<0. then 44. else 28.
                        yield block (s*12.5) (40.+h) 208. 3. h 6.|]
              part decks once [|block 0. 0. 0. 92. 16. 221.;block 0. 32. 0. 69. 17. 179.|]
              part (garden false) roofs [|block 0. 9. 0. 45. 9. 46.;block 0. 26. 0. 31. 9. 46.|]
              {part (garden true) roofs [||] with Glazed=true}|]
            [|for s in sides -> v (s*94.) 0. 0.|]

    // Zwei Fachwerkmasten. Die äußeren Porzellanisolatoren tragen die Abgänge.
    let private pylon = mesh (fun b ->
        box b 0. 0. 0. 34. 269. 30. dark
        for s in sides do
            for f in sides do
                box b (s*43.) 0. (f*40.) 7. 269. 7. silver
                tube b (v (s*27.) -259. (f*38.)) (v (s*27.) 259. (f*38.)) 5. 8 copper
            for j in -4..3 do
                let y = float j*64.
                let x = if j%2=0 then 42. else -42.
                beam b (v x y (s*47.)) (v -x (y+64.) (s*47.)) 4. steel
            box b 0. (s*266.) 0. 55. 18. 52. ochre
            box b 0. (s*289.) 0. 41. 8. 39. steel
            tube b (v 0. (s*296.) 0.) (v 0. (s*326.) 0.) 11. 10 silver
            tube b (v 0. (s*326.) 0.) (v 0. (s*334.) 0.) 9. 10 amber
            box b 0. (s*201.) 0. 62. 23. 55. steel
            box b 0. (s*201.) 0. 63. 6. 56. ochre
            box b -51. (s*100.) 0. 3. 15. 41. ice
            let tap x = v x (s*201.) 0.
            tube b (tap 58.) (tap 134.) 10. 12 copper
            for i in 0..4 do
                let x = 68.+float i*12.
                tube b (tap x) (tap (x+5.)) 23. 12 cream
            tube b (tap 128.) (tap 140.) 17. 12 dark
            // Mastnummer 12, von beiden Einflugseiten lesbar.
            let mark x y w h = box b (s*x) y (s*61.) w h 1.5 cream
            mark -21. 0. 3. 20.
            for y in [-17.;0.;17.] do mark 9. y 13. 3.
            mark 19. 9. 3. 8.
            mark -1. -9. 3. 8.
        box b 0. 0. 0. 62. 40. 59. dark
        for y in [-37.;37.] do box b 0. y 0. 63. 3. 60. ochre)

    // Sammelschiene in der Mitte, leicht durchhängende Kabel an den Rändern.
    let private lines = mesh (fun b ->
        box b 0. 0. 0. 124. 7. 32. steel
        for s in sides do
            let joint x = v x (s*22.) 0.
            tube b (joint -120.) (joint 120.) 7. 12 copper
            for f in sides do
                let lead x = v x (s*(190.+12.*(x/120.)**2.)) (f*31.)
                for i in -3..2 do
                    let x = float i*40.
                    tube b (lead x) (lead (x+41.)) 7. 10 copper
                for x in [-90.;0.;90.] do
                    box b x (s*(190.+12.*(x/120.)**2.)) (f*18.) 5. 9. 22. silver
            tube b (v -124. 0. (s*35.)) (v 124. 0. (s*35.)) 9. 12 copper
            box b 0. 0. (s*44.) 120. 2. 1. amber
        for x in [-87.;-47.;47.;87.] do
            box b x 0. 0. 5. 32. 11. steel
            for s in sides do box b x (s*22.) 0. 7. 9. 13. cream)

    let bridge =
        let pair = [|frame (v -166. 0. 0.) Math.PI; frame (v 166. 0. 0.) 0.|]
        site "Leitungsbrücke 12" "Oberhalb und unterhalb der Sammelschiene durchfliegen"
            (v 2020. -2490. 2260.) 395.
            [|part pylon pair
                  [|yield block 0. 0. 0. 50. 266. 48.
                    yield block 0. 0. 0. 62. 40. 61.
                    for s in sides do
                        yield block 0. (s*272.) 0. 52. 25. 49.
                        yield block 0. (s*315.) 0. 11. 19. 11.
                        yield block 0. (s*201.) 0. 62. 23. 55.
                        yield block 100. (s*201.) 0. 40. 22. 22.|]
              part lines once
                  [|yield block 0. 0. 0. 120. 9. 45.
                    yield block 0. 0. 0. 120. 30. 10.
                    for s in sides do
                        for f in sides do yield block 0. (s*195.) (f*31.) 120. 12. 8.
                        for x in [-90.;0.;90.] do yield block x (s*194.) 0. 5. 12. 39.|]|]
            [|for s in sides -> v 0. (s*100.) 0.|]

    // Zwei gekapselte Blöcke mit freiliegender blauer Plasmasäule.
    let private reactor = mesh (fun b ->
        tower b 0. 0. [|-106.,61.;-65.,46.;0.,41.;65.,46.;106.,61.|] blue
        for i in 0..11 do
            let a = Math.PI*float i/6.
            let p r y = v (r*cos a) y (r*sin a)
            for s in sides do
                tube b (p 42. 0.) (p 46. (s*66.)) 2.5 6 ice
                tube b (p 46. (s*65.)) (p 60. (s*105.)) 2.5 6 ice
        for s in sides do
            let collar y h r paint = drum b 0. 0. (s*y-h) (s*y+h) r paint
            collar 73. 4. 54. silver
            collar 98. 5. 66. ice
            collar 113. 12. 91. dark
            collar 123. 4. 94. copper
            box b 0. (s*161.) 0. 82. 35. 77. steel
            box b 0. (s*153.) 0. 85. 8. 80. ochre
            box b 0. (s*206.) 0. 75. 11. 68. cream
            collar 225. 9. 60. dark
            collar 237. 4. 52. ice
            collar 246. 6. 38. silver
            for f in sides do
                for j in -2..2 do
                    box b (float j*26.) (s*177.) (f*78.) 10. 14. 4. dark
                    box b (float j*26.) (s*177.) (f*82.) 6. 9. 1. blue
                tube b (v 76. (s*182.) (f*34.)) (v 120. (s*182.) (f*34.)) 10. 10 copper
        // Seitlicher Wärmetauscher mit zwei Steigleitungen und Kühlrippen.
        box b 119. 0. 0. 17. 191. 47. dark
        for z in [-34.;34.] do drum b 119. z -193. 193. 13. copper
        for j in -6..6 do
            box b 126. (float j*25.) 0. 27. 5. 62. steel
            box b 153. (float j*25.) 0. 2. 5. 62. silver)

    // Vier einzelne Bügel pro Kern. Die Kollisionskörper folgen jeder Drehung.
    let private bracket = mesh (fun b ->
        box b 81. 0. 0. 7. 106. 13. dark
        box b 88. 0. 0. 2. 94. 5. ice
        for z in [-12.;12.] do
            tube b (v 84. -100. z) (v 84. 100. z) 3. 8 copper
        for s in sides do
            box b 81. (s*89.) 0. 11. 13. 18. cream
            box b 81. (s*84.) 0. 12. 3. 19. ochre)

    let private bay = mesh (fun b ->
        for s in sides do
            box b 0. (s*119.) 0. 120. 18. 58. steel
            box b 0. (s*99.) 0. 76. 6. 55. dark
            for z in [-44.;-22.;0.;22.;44.] do
                box b 0. (s*94.) z 68. 3. 5. copper
                box b 0. (s*91.) z 51. 1. 2. ice
            for f in sides do
                box b 0. (s*119.) (f*59.) 112. 8. 2. dark
                for k in sides do
                    let tip = v (k*25.) (s*119.) (f*62.)
                    for j in sides do
                        beam b tip (v (k*45.) (s*119.+j*8.) (f*62.)) 2. ice
                    box b (k*89.) (s*119.) (f*62.) 13. 4. 2. ochre)

    let power =
        let pair = [|frame (v -190. 0. 0.) Math.PI; frame (v 190. 0. 0.) 0.|]
        let rotor s =
            let copies = [|for i in 0..3 -> frame (v (s*190.) 0. 0.) (float i*Math.PI/2.)|]
            {part bracket copies [|block 82. 0. 0. 9. 104. 15.|] with Motion=CivilStations.Spin (s*0.28)}
        site "Notstromwerk" "In der mittleren Ladebucht die Schutzschilde aufladen"
            (v 220. 2880. -3870.) 415.
            [|part reactor pair
                  [|yield block 0. 0. 0. 44. 103. 44.
                    yield block 118. 0. 0. 17. 193. 47.
                    yield block 127. 0. 0. 27. 155. 61.
                    for s in sides do
                        yield block 0. (s*115.) 0. 85. 14. 60.
                        yield block 0. (s*115.) 0. 60. 14. 85.
                        yield block 0. (s*171.) 0. 81. 46. 78.
                        yield block 0. (s*234.) 0. 46. 18. 46.
                        yield block 93. (s*182.) 0. 15. 10. 44.|]
              rotor -1.
              rotor 1.
              part bay once
                  [|for s in sides do
                        yield block 0. (s*119.) 0. 118. 18. 61.
                        yield block 0. (s*96.) 0. 76. 6. 55.|]|]
            [|for s in sides -> v 0. (s*84.) 0.|]

    let all = [|linden;bridge;power|]
