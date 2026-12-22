namespace SpaceEngine

open System

/// Feste Anlagen im Verteidigungsgürtel der Bastion. +Z zeigt zum Anflug von Kepler.
[<RequireQualifiedAccess>]
module HerrfortSites =
    let sector = 5
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private pipe = IndustryMeshes.tube
    let private post = CivilStations.cylinder
    let private roll a = Quat.fromAxisAngle Vec3.unitZ a
    let private radial n =
        Array.init n (fun i ->
            { (frame Vec3.zero 0.) with Attitude=roll (2.*Math.PI*float i/float n) })

    // Graphit und Karmin der Einsatzflotte, helle Kommandodecks, schmale Messingkanten.
    let private carbon = MeshColor.rgb 0.036 0.049 0.074
    let private hull = MeshColor.metal 0.153 0.19 0.25
    let private steel = MeshColor.metal 0.34 0.39 0.45
    let private ceramic = MeshColor.rgb 0.66 0.675 0.68
    let private gold = MeshColor.metal 0.68 0.43 0.13
    let private red = MeshColor.rgb 0.41 0.022 0.035
    let private blue = MeshColor.glow 0.30 0.75 1.0 0.89
    let private ice = MeshColor.glow 0.73 0.9 1.0 0.87
    let private amber = MeshColor.glow 1. 0.47 0.095 0.92
    let private warn = MeshColor.glow 1. 0.055 0.024 0.94

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Radius=radius
          Rotation=Quat.identity; Parts=parts; Lamps=lamps }

    let private box (b:MeshBuilder) x y z w h d c = b.Box(v x y z,v w h d,c)
    let private skin (b: MeshBuilder) outline z depth color =
        b.Slab(outline |> Array.map (fun (x,y) -> v x y z),Array.create 4 depth,Vec3.unitZ,color)
    let private casing (b:MeshBuilder) x y z w h d color =
        let section k f = ProceduralMeshes.hullSection x (z+k*d) (w*f) (y-h*f) (y+h*f)
        b.Loft([|section -1. 0.78;section -0.83 1.;section 0.83 1.;section 1. 0.78|],true,true,color)
    let private mast b x y z h =
        post b x z y (y+h*0.35) (h*0.044) hull
        pipe b (v x y z) (v x (y+h) z) (h*0.015) 8 steel
        for f in [0.35;0.55;0.8] do
            box b x (y+h*f) z (h*0.068) 0.46 0.62 ceramic
        box b x (y+h) z 0.82 1.1 0.82 warn
    let private windows b x y z count pitch glow =
        for i in 0..count-1 do
            let dx = (float i - float (count-1)*0.5)*pitch
            box b (x+dx) y z (pitch*0.32) 0.68 0.32 (if i%7=2 then hull else glow)

    // Ein Bauabschnitt trägt beide Panzerseiten der Schleuse. Die 24 Segmente
    // und die zwölf beweglichen Messköpfe brauchen jeweils nur einen Mesh-Puffer.
    let private ringSegment = mesh (fun b ->
        let band a c r t z d paint =
            let p k h = h*sin k,h*cos k
            skin b [|p a r;p a t;p c t;p c r|] z d paint
        let half = Math.PI/24.
        band -half half 260. 359. 0. 40. carbon
        band -half half 318. 353. 0. 48. hull
        band -half half 256. 269. 0. 44. steel
        for s in sides do
            let strip r t z d color = band (-half+0.006) (half-0.006) r t (z*s) d color
            strip 258. 262. 45. 1.4 steel
            strip 272. 277. 41. 2. gold
            strip 283. 312. 45. 5. hull
            strip 315. 356. 50. 5. ceramic
            strip 343. 352. 56. 1.5 red
            strip 340. 342. 56. 1. gold
            strip 354. 369. 42. 8. steel
            box b 0. 328. (s*56.) 33. 6. 2. carbon
            windows b 0. 328. (s*58.) 17 3.8 ice
            for i in -5..5 do
                let x = float i*5.7
                box b x 298. (s*51.) 1.65 11.6 1.5 (if i%3=0 then steel else carbon)
            for k in sides do
                let x = 36.*k
                box b x 335. (s*54.) 2. 22. 5. gold
                beam b (v (k*27.) 281. (s*52.)) (v x 318. (s*54.)) 2.1 ceramic
        for i in -2..2 do
            let x = float i*14.
            box b x 363. 0. 5. 8. 35. hull
            box b x 372. 0. 4. 1.5 31. steel
        for s in sides do
            pipe b (v (s*27.) 252. -49.) (v (s*27.) 252. 49.) 3. 10 gold
            box b (s*27.) 252. 49. 2. 2. 1. blue)

    let private ringKeep = mesh (fun b ->
        casing b 0. 386. 0. 48. 46. 68. carbon
        casing b 0. 404. 0. 41. 32. 73. hull
        casing b 0. 427. 0. 36. 10. 76. ceramic
        for s in sides do
            skin b [| -46.,354.; -31.,411.; 31.,411.; 46.,354. |] (s*70.) 4. ceramic
            skin b [| -16.,354.; -7.,411.; 7.,411.; 16.,354. |] (s*75.) 1.8 red
            windows b 0. 427. (s*76.) 13 3.8 ice
            box b 0. 419. (s*76.) 23. 1. 1. gold
            for x in [-29.;29.] do
                box b x 394. (s*75.) 2. 14. 1. gold
        for x in [-22.;0.;22.] do mast b x 435. 0. (if x=0. then 61. else 37.))

    let private scanner = mesh (fun b ->
        for i in -3..2 do
            let point k r = let a = float k*Math.PI/36. in r*sin a,r*cos a
            skin b [|point i 231.;point i 242.;point (i+1) 242.;point (i+1) 231.|] 0. 14. steel
        casing b 0. 237. 0. 16. 11. 29. gold
        for s in sides do
            box b 0. 236. (29.*s) 10. 4. 1. carbon
            box b 0. 236. (30.*s) 8. 1.6 0.6 ice)

    // Zwei auskragende Wärmetauscher. Das abgesetzte Leitwerk sitzt nur
    // oben, damit die Piloten beim Einflug eine eindeutige Rollreferenz haben.
    let private vane = mesh (fun b ->
        for s in sides do
            let p x y = v x y (s*23.)
            for y in [-22.;22.] do beam b (p 375. y) (p 761. y) 4.2 steel
            for i in 0..9 do
                let x = 391. + float i*36.
                beam b (p x -22.) (p (x+18.) 22.) 2.8 ceramic
                beam b (p (x+18.) 22.) (p (x+36.) -22.) 2.8 ceramic
                let h = 146. - float i*9.
                for d in sides do
                    let y = d*(24.+h*0.5)
                    box b x y (s*9.) 14. (h*0.5) 3. carbon
                    for j in -2..2 do
                        box b (x+float j*5.4) y (s*12.) 1.6 (h*0.48) 1. steel
                    box b x (y+d*h*0.5) (s*9.) 15. 3. 4. (if i%3=0 then red else ceramic)
            pipe b (p 379. 0.) (p 764. 0.) 3.4 10 gold
        casing b 761. 0. 0. 23. 34. 28. hull
        for d in sides do
            box b 763. (d*32.) 0. 19. 3. 21. red
            box b 784. (d*12.) 0. 1. 3. 13. warn
        for x in [447.;555.;663.] do
            casing b x 0. 0. 15. 29. 33. ceramic
            for z in [-33.;33.] do windows b x 0. z 5 4. amber)

    let private command = mesh (fun b ->
        for x in [-65.;0.;65.] do
            let h = if x=0. then 158. else 95.
            let y = if x=0. then 419. else 349.
            let top = y+h
            skin b [|x-27.,y;x-16.,top;x+16.,top;x+27.,y|] -16. 38. hull
            for i in 1..5 do
                let k = float i/6.
                let w = 29.-k*11.
                casing b x (y+h*k) -16. w 6. 42. (if i=4 then gold else ceramic)
                for s in sides do windows b x (y+h*k) (-16.+s*42.) 7 4. ice
            casing b x top -16. 23. 12. 45. red
            mast b x (top+11.) -16. 53.)

    let meridian =
        let body = part ringSegment (radial 24)
                        [|block 0. 311. 0. 40. 58. 52.|]
        let collar = part scanner (radial 12) [|block 0. 236. 0. 61. 8. 14.;block 0. 236. 0. 16. 11. 29.|]
        let radiator = part vane [|frame Vec3.zero 0.;frame Vec3.zero Math.PI|]
                           [|block 550. 0. 0. 180. 26. 26.;block 763. 0. 0. 24. 34. 29.
                             block 463. 0. 0. 88. 155. 12.;block 642. 0. 0. 90. 110. 12.|]
        site "Kontrollring Meridian" "Kontrollflug durch die Achse bei türkisfarbenem Licht"
            (v -320. 455. -2700.) 800.
            [|body; part ringKeep (radial 4) [|block 0. 391. 0. 43. 47. 73.; block 0. 464. 0. 2. 32. 2.|]
              radiator
              part command once [|block 0. 503. -16. 23. 83. 42.;block -65. 399. -16. 24. 51. 42.;block 65. 399. -16. 24. 51. 42.|]
              {collar with Motion=CivilStations.Roll 0.043}|]
            [|for f in radial 12 do for s in sides -> Quat.rotateVec3 f.Attitude (v 0. 255. (s*62.))|]

    // Fernaufklärung: ein langes Fachwerk trägt drei gemeinsam nachführende Spiegel.
    let private arrayBase = mesh (fun b ->
        casing b 0. -48. 0. 63. 23. 44. hull
        casing b 0. -36. 0. 66. 9. 46. ceramic
        for s in sides do
            windows b 0. -36. (s*46.) 21 4.4 ice
            for z in sides do
                let p x y = v (s*x) y (z*15.)
                for y in [-12.;-47.] do beam b (p 0. y) (p 256. y) 3.8 steel
                for i in 0..7 do
                    let x = 32.*float i
                    beam b (p x -12.) (p (x+16.) -47.) 2.1 ceramic
                    beam b (p (x+16.) -47.) (p (x+32.) -12.) 2.1 ceramic
                pipe b (p 0. -53.) (p 240. -53.) 3. 10 gold
                for x in [74.;116.;195.;229.] do
                    box b (s*x) -30. (z*17.) 4. 23. 6. hull
                    box b (s*x) -30. (z*23.) 2. 7. 0.6 amber
            casing b (s*244.) -31. 0. 15. 23. 22. red
            mast b (s*244.) -8. 0. 79.
            for i in 0..7 do
                let x = s*(80.+float i*16.)
                box b x -86. 0. 6. 36. 6. carbon
                box b x -86. 0. 4. 35. 6.6 steel
                box b x -120. 0. 5. 1. 7. gold
        for i in -3..3 do
            box b (float i*13.) -55. 44. 5.6 7.5 2. steel
            box b (float i*13.) -55. 46. 4. 1. 0.5 amber
        for x in [-161.;0.;161.] do
            post b x 0. -39. 15. 19. hull
            post b x 0. 13. 20. 21. gold
            post b x 0. 19. 35. 12. steel)

    let private reflector = mesh (fun b ->
        let p a r = v (sin a*r) (cos a*r) (r*r/164.-21.)
        for i in 0..31 do
            let a,c = float i*Math.PI/16.,float (i+1)*Math.PI/16.
            for j in 0..3 do
                let r = 8. + 14.*float j
                let t = r+14.
                b.Slab([|p a r;p a t;p c t;p c r|],[|1.;1.;1.;1.|],Vec3.unitZ,
                       if j=3 && i%4=0 then gold elif i%2=0 then ceramic else steel)
            beam b (p a 64.) (p c 64.) 1.65 hull
            if i%2=0 then beam b (p a 64.) (v 0. 0. -33.) 1.55 carbon
            for radius in [22.;36.;50.] do beam b (p a radius) (p c radius) 0.58 hull
            if i%8=0 then
                beam b (p a 61.) (v 0. 0. 53.) 1. gold
                beam b (p a 9.) (p a 62.) 0.58 ice
        pipe b (v 0. 0. -37.) (v 0. 0. -13.) 13. 20 hull
        pipe b (v 0. 0. 46.) (v 0. 0. 62.) 5. 12 red
        box b 0. 0. 62. 2. 2. 1. blue
        beam b (v 0. -65. 0.) (v 0. 0. -30.) 8. hull)

    let array =
        let dishes = part reflector [|for x in [-161.;0.;161.] -> frame (v x 91. 0.) 0.2|]
                         [|block 0. 0. -9. 60. 60. 15.; block 0. 0. 24. 7. 7. 39.|]
        site "Fernaufklärung West" "Im Empfangsfenster mit [G] die Trägerfrequenz sichern"
            (v -2130. 570. -280.) 310.
            [|part arrayBase once [|yield block 0. -31. 0. 257. 22. 17.
                                    yield block 0. -48. 0. 63. 23. 44.
                                    for s in sides do yield block (s*135.) -85. 0. 65. 36. 7.|]
              {dishes with Motion=CivilStations.Sweep 0.74}|]
            [|for x in [-244.;244.] -> v x 71. 0.|]

    // Sammelkai: auf der Ostseite liegt ein evakuierter Transporter am Stromnetz.
    let private quayBody = mesh (fun b ->
        casing b 0. -73. 0. 194. 15. 169. hull
        for s in sides do
            let x = s*146.
            casing b x -55. 0. 43. 12. 201. steel
            box b x -42. 0. 28. 1. 175. carbon
            for z in -5..5 do
                let l = 32.*float z
                box b (s*106.) -41. l 2. 1. 10. blue
                box b (s*186.) -41. l 2. 1. 10. amber
                box b x -40. l 24. 0.8 14. hull
                for k in -2..2 do
                    box b (x+float k*9.) -39. l 2.8 0.5 11. steel
                box b (s*58.) -58. l 39. 1. 13. steel
                box b (s*58.) -56. l 28. 1. 8. hull
                for i in [-1.;1.] do box b (s*58.+i*24.) -54. l 1. 1. 6. amber
                for d in [-12.;12.] do
                    box b (s*58.) -56. (l+d) 35. 1. 0.8 gold
            for z in [-115.;0.;115.] do
                let foot = s*190.
                box b foot 9. z 10. 70. 14. carbon
                for y in [-22.;6.;34.;62.] do
                    box b foot y z 13. 4. 17. steel
                    box b (s*203.) y z 0.6 1.5 11. amber
                pipe b (v (s*201.) -50. z) (v (s*201.) 79. z) 2.6 8 gold
                for side in sides do
                    let p a y = v (s*a) y (z+side*15.)
                    beam b (p 190. -46.) (p 177. 85.) 5. ceramic
                    beam b (p 177. 85.) (p 99. 85.) 5.5 steel
                    beam b (p 182. 34.) (p 133. 85.) 4. gold
                casing b (s*105.) 78. z 16. 11. 19. red
                windows b (s*105.) 78. (z+19.) 6 3.4 ice
                for i in -2..2 do box b (s*(143.+float i*9.)) 85. z 2.3 7. 15. hull
                box b (s*105.) 66. z 9. 1. 12. ice
                box b foot 84. z 2. 2. 2. warn
            casing b (s*78.) -92. 0. 34. 18. 129. carbon
            for i in -3..3 do
                box b (s*78.) -110. (float i*34.) 29. 5. 14. steel
            windows b 0. -73. (s*169.) 50 5.3 amber
            windows b (s*146.) -55. 201. 13 4. ice
            for z in [-123.;123.] do mast b (s*190.) 82. z 29.
        for z in [-96.;-32.;32.;96.] do
            pipe b (v 178. -40. z) (v 178. 0. z) 3.4 12 gold
            pipe b (v 178. 0. z) (v 169. 0. z) 3.4 12 gold
        for x in [-164.;-116.] do pipe b (v x -35. -167.) (v x -35. 167.) 2. 8 gold)

    let private serviceCart = mesh (fun b ->
        casing b 0. 0. 0. 29. 6. 16. red
        casing b 11. 10. 0. 11. 7. 13. ceramic
        for s in sides do
            box b 11. 12. (s*13.) 8. 2. 0.5 blue
            box b (s*19.) 0. 16. 5. 1. 0.5 amber
        for x in [-20.;-9.] do pipe b (v x 9. -12.) (v x 9. 12.) 5. 12 steel)

    let private transport = mesh (fun b ->
        casing b 0. 0. 0. 30. 31. 146. carbon
        for i in -3..3 do
            let z = float i*32.
            casing b 0. 0. z 33. 32. 15. ceramic
            for s in sides do
                box b (s*33.) 0. z 1. 6. 12. red
                for row in [-12.;12.] do
                    for k in -2..2 do
                        box b (s*33.) row (z+float k*4.6) 0.6 1.1 1.5 (if i=3 then ice else hull)
            box b 0. 32. z 14. 1. 12. steel
            box b 0. 34. z 5. 1. 10. carbon
        casing b 0. 14. 130. 24. 19. 25. steel
        windows b 0. 20. 155. 10 3.6 ice
        for s in sides do
            pipe b (v (s*16.) 0. -122.) (v (s*16.) 0. -163.) 13. 16 hull
            pipe b (v (s*16.) 0. -153.) (v (s*16.) 0. -159.) 14. 16 gold)

    let quay =
        site "Sammelkai 3" "Im freien Mittelkorridor anhalten und mit [G] die Passagierliste lesen"
            (v -1180. -380. 1890.) 305.
            [|part quayBody once
                  [|yield block 0. -83. 0. 194. 29. 170.
                    for s in sides do
                        yield block (s*146.) -55. 0. 43. 12. 201.
                        for z in [-115.;0.;115.] do
                            yield block (s*186.) 13. z 15. 66. 18.
                            yield block (s*145.) 80. z 56. 12. 18.|]
              part transport [|frame (v 140. -8. 0.) 0.|] [|block 0. 0. 0. 33. 33. 153.|]
              {part serviceCart [|frame (v -140. -29. 0.) 0.|] [|block 0. 6. 0. 29. 12. 16.|] with
                   Motion=CivilStations.Shuttle(v 0. 0. 142.,0.19)}|]
            [|for s in sides do for z in [-160.;0.;160.] -> v (s*105.) -39. z|]

    // Kryoreserve: vier gekoppelte Druckkörper, sichtbare Bypass-Leitungen und Ventilbrücke.
    let private tank = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-136.,14.;-128.,32.;-108.,44.;104.,44.;123.,34.;132.,15.|] ceramic
        for y in [-111.;-78.;-31.;31.;78.;108.] do
            post b 0. 0. (y-3.) (y+3.) 45.6 hull
            post b 0. 0. (y-1.) (y+1.) 46. gold
        post b 0. 0. 58. 75. 44.6 red
        post b 0. 0. 132. 140. 16. hull
        for i in 0..11 do
            let a = Math.PI*float i/6.
            let p h = v (46.*cos a) h (46.*sin a)
            pipe b (p -104.) (p 104.) 1.35 7 steel
        for s in sides do
            let x = s*30.
            pipe b (v x -116. 51.) (v x 116. 51.) 3. 10 hull
            for y in [-116.;0.;116.] do
                pipe b (v x y 51.) (v x y 0.) 3. 10 gold
        for i in -3..3 do
            box b 0. (float i*6.) 44. 6.5 1.4 1. amber)

    let private manifold = mesh (fun b ->
        for s in sides do
            casing b 0. (s*148.) 0. 119. 11. 109. hull
            for x in [-64.;64.] do
                box b x (s*160.) 0. 35. 2. 90. steel
                pipe b (v x (s*165.) -90.) (v x (s*165.) 90.) 4. 10 gold
                for z in [-74.;-32.;32.;74.] do
                    box b x (s*164.) z 33. 2.6 5. carbon
                    box b x (s*167.) z 19. 1. 2. ceramic
                for d in sides do
                    let p y = v (x+d*25.) (s*y) 105.
                    beam b (p 160.) (p 174.) 1.8 steel
                    pipe b (p 174.) (v x (s*174.) 105.) 1.6 8 gold
            for z in [-66.;66.] do
                pipe b (v (s*122.) -150. z) (v (s*122.) 150. z) 5. 10 carbon
                for j in -2..2 do
                    box b (s*122.) (float j*58.) z 7. 4. 8. red
            windows b 0. (s*148.) 109. 31 5.8 ice
            for x in [-96.;96.] do
                box b x (s*148.) 106. 10. 11. 10. hull
                box b x (s*148.) 116. 6. 2. 1. amber
            for i in -3..3 do
                let y = float i*37.
                let elbow = v (s*122.) (y+18.) 0.
                beam b (v (s*122.) y -65.) elbow 1.9 steel
                beam b elbow (v (s*122.) y 65.) 1.9 steel
        box b 0. 0. 0. 11. 144. 103. hull
        casing b 0. 0. 110. 15. 30. 20. steel
        box b 0. 0. 131. 11. 18. 1. carbon
        for i in -1..1 do box b 0. (float i*9.) 133. 8. 1.7 1. amber)

    let reserve =
        let tanks = [|for x in sides do for z in sides -> frame (v (x*64.) 0. (z*63.)) 0.|]
        site "Treibstoffreserve 12" "Die gelbe Ventilbrücke mit [G] prüfen"
            (v 2280. -410. -1660.) 245.
            [|part tank tanks [|block 0. 0. 0. 43. 136. 44.|]
              part manifold once [|block 0. 0. 8. 12. 144. 123.;block 0. 148. 0. 122. 17. 109.
                                   block 0. -148. 0. 122. 17. 109.|]|]
            [|v 0. 10. 136.;v 0. -10. 136.|]

    // Wohnbauten auf einem gemeinsamen Versorgungskiel. Dunkle Decks markieren
    // geräumte Abschnitte. Der Kommandoturm überragt die Schlaftrakte.
    let private barracks = mesh (fun b ->
        casing b 0. 0. 0. 39. 133. 44. carbon
        for i in -5..5 do
            let y = float i*21.
            casing b 0. y 0. 42. 9.6 47. (if i=4 then red else steel)
            for s in sides do
                box b 0. y (s*47.) 31. 5. 1. carbon
                for j in [-2.;2.] do windows b 0. (y+j) (s*48.) 12 4.7 (if i=2 || i< -2 then hull elif i=0 then amber else ice)
                box b (s*42.) y 0. 1. 4.6 29. hull
                for z in -4..4 do box b (s*43.) y (float z*6.) 0.5 1. 1.7 (if i%3=0 then amber else carbon)
        for s in sides do
            for d in sides do
                beam b (v (s*32.) -125. (d*44.)) (v (s*36.) 131. (d*44.)) 3.6 ceramic
            box b (s*38.) 1. 0. 5. 135. 4. gold
        casing b 0. 132. 0. 44. 9. 49. ceramic
        mast b 21. 141. 14. 28.
        mast b -21. 141. 14. 41.)

    let private backbone = mesh (fun b ->
        casing b 0. -114. 0. 247. 33. 78. carbon
        casing b 0. -95. 0. 250. 15. 84. ceramic
        casing b 0. -140. 0. 216. 12. 66. hull
        casing b 0. -32. -6. 53. 130. 61. hull
        for s in sides do
            // Panzerschild mit den beiden Flügeln des Flottenzeichens.
            let z = if s>0. then 56. else -68.
            skin b [|-43.,-61.;-49.,59.;49.,59.;43.,-61.|] z 2.5 steel
            skin b [|-37.,-54.;-41.,54.;41.,54.;37.,-54.|] (z+s*3.) 1.5 red
            for d in sides do
                for i in 0..2 do
                    let y = 33.-float i*15.
                    let x = 35.-float i*5.
                    skin b [|d*4.,y-17.;d*x,y;d*x,y+8.;d*4.,y-6.|] (z+s*5.) 1. gold
                box b (d*44.) 0. (z+s*3.) 1. 52. 1. gold
                for j in 0..4 do
                    let x = d*(58.+float j*34.)
                    let h = 63.-float j*10.
                    box b x (-147.-h*0.5) (s*34.) 12. (h*0.5) 11. hull
                    for k in -1..1 do box b (x+float k*6.) (-146.-h*0.5) (s*45.) 1.7 (h*0.47) 1. steel
                    box b x (-148.-h) (s*34.) 12. 3. 11. gold
            box b 0. -1. (z+s*5.) 1.6 42. 1. ice
            windows b 0. -96. (s*84.) 61 5.7 ice
            for i in -8..8 do
                let x = float i*23.
                box b x -124. (s*78.) 8. 8. 2. steel
                box b x -124. (s*81.) 6. 1. 1. amber
            for z in [-47.;47.] do
                beam b (v (s*200.) -92. z) (v (s*92.) -183. z) 5.5 steel
                beam b (v (s*92.) -183. z) (v 0. -154. z) 5.5 gold
            for y in [-28.;9.;68.] do
                casing b (s*115.) y 0. 88. 9. 20. ceramic
                for z in sides do
                    windows b (s*115.) y (z*20.) 28 4.1 ice
                    for i in 0..6 do
                        let x = s*(38.+float i*19.)
                        beam b (v x (y-7.) (z*21.)) (v (x+s*17.) (y+7.) (z*21.)) 1.6 gold
            mast b (s*231.) -80. 0. 110.)

    let garrison =
        site "Garnison Falkenried" "Unterkünfte der Sektorwache"
            (v 1040. 650. 1780.) 350.
            [|part backbone once [|block 0. -120. 0. 246. 38. 80.;block 0. -25. 0. 53. 121. 69.
                                   block 0. -10. 0. 205. 27. 20.;block 0. 68. 0. 205. 9. 20.
                                   block 0. -178. 0. 139. 28. 44.|]
              part barracks [|for x,y in [-198.,-17.;-99.,34.;0.,108.;99.,34.;198.,-17.] -> frame (v x y 0.) 0.|]
                   [|block 0. 4. 0. 42. 137. 47.|]|]
            [|v -231. 30. 0.;v 231. 30. 0.;v -21. 290. 14.|]

    // Die Wache hat den Versorgungskonvoi durch einen zweiten Korridor geführt.
    // An beiden Stirnseiten markieren Leuchtwinkel die freie X-Achse.
    let private cyan = MeshColor.glow 0.045 0.92 0.94 0.96
    let private gateHouse = mesh (fun b ->
        for s in sides do
            let z = s*162.
            casing b 0. 0. z 188. 58. 52. hull
            box b 0. 0. (s*109.) 181. 38. 4. red
            for y in [-33.;33.] do box b 0. y (s*104.) 180. 3. 2. cyan
            for i in -3..3 do
                let x = float i*45.
                casing b x 0. (s*214.) 18. 42. 11. steel
                box b x 0. (s*226.) 12. 29. 2. carbon
                for y in [-17.;0.;17.] do box b x y (s*229.) 9. 3. 1. ceramic
            for x in [-135.;135.] do
                box b x 0. z 19. 107. 50. hull
                box b x 88. z 22. 16. 52. red
                box b x -86. z 22. 16. 52. red
                for y in [-112.;112.] do
                    box b x y (s*107.) 16. 13. 107. steel
                    box b x (y*0.88) (s*69.) 17. 3. 69. cyan
            for x in [-188.;188.] do
                box b x 0. z 11. 64. 55. ceramic
                for h in sides do
                    beam b (v (x*1.07) (h*48.) (s*120.)) (v (x*1.07) 0. (s*146.)) 5. cyan
            post b 0. z 52. 81. 49. red)
    let private radar = mesh (fun b ->
        post b 0. 0. 0. 19. 41. carbon
        casing b 0. 36. 0. 64. 22. 24. ceramic
        for z in [-24.;24.] do
            box b 0. 36. z 58. 15. 3. carbon
            for i in -4..4 do box b (float i*13.) 36. (z*1.14) 4. 10. 1. blue)
    let gate =
        let frameBody =
            [|for s in sides do
                  yield block 0. 0. (s*165.) 196. 61. 63.
                  yield block 0. 68. (s*162.) 47. 14. 47.
                  for x in [-135.;135.] do
                      yield block x 0. (s*162.) 22. 107. 52.
                      yield block x (s*112.) 0. 17. 16. 214.|]
        let eyes = [|for z in [-162.;162.] -> frame (v 0. 81. z) 0.|]
        site "Sperrwerk Habicht" "Den blauen Korridor längs der X-Achse durchfliegen"
            (v -3180. -1170. 960.) 325.
            [|part gateHouse once frameBody
              { part radar eyes [|block 0. 32. 0. 64. 27. 28.|] with Motion=CivilStations.Sweep 0.93 }|]
            [|for x in [-205.;205.] do for z in [-127.;127.] -> v x 0. z|]

    // Ein zerbeultes Beiboot hängt noch an der laufenden Traverse.
    let private davits = mesh (fun b ->
        for z in [-28.;28.] do
            box b 0. 113. z 223. 13. 10. steel
            box b 0. 119. z 223. 3. 12. gold
        for s in sides do
            let x = s*199.
            casing b x 12. 0. 28. 113. 47. ceramic
            box b x 14. -47. 22. 59. 3. red
            for y in [-65.;85.] do box b x y 0. 34. 13. 53. hull
            for t in sides do
                beam b (v x -71. 0.) (v x -149. (t*92.)) 12. steel
                box b x -149. (t*92.) 34. 13. 33. red
            box b (s*123.) 113. 0. 9. 19. 45. hull
            box b x 133. 0. 16. 8. 21. amber)
    let private lifeboat = mesh (fun b ->
        casing b 0. 0. 0. 45. 37. 76. ceramic
        casing b 0. 2. 62. 32. 24. 36. red
        for s in sides do
            box b (s*46.) 0. 0. 3. 16. 59. red
            for i in -3..3 do box b (s*50.) 0. (float i*15.) 2. 8. 5. blue
            box b (s*36.) 65. 0. 5. 33. 10. steel
            pipe b (v (s*22.) 0. 87.) (v (s*22.) 0. 113.) 14. 10 carbon
        box b 0. 97. 0. 55. 13. 47. red
        box b 0. 0. -76. 29. 25. 4. carbon
        for y in [-16.;0.;16.] do box b 0. y -81. 14. 3. 2. amber
        box b 12. 0. -81. 3. 17. 2. amber)
    let private tow = CivilStations.Shuttle(v 107. 0. 0.,0.19)
    let rescue =
        let solids =
            [|yield block 0. 114. 0. 223. 14. 40.
              for x in [-199.;199.] do
                  yield block x 12. 0. 30. 120. 50.
                  for s in sides do
                      yield block x -149. (s*92.) 34. 13. 33.
                      yield CivilStations.OrientedBlock(v x -110. (s*46.),v 12. 12. 61.,
                                Quat.fromAxisAngle Vec3.unitX (s*0.703))|]
        site "Bergerahmen Ruf 3" "Den Flugschreiber des bewegten Bootes auslesen"
            (v -2760. 1270. 2130.) 320.
            [|part davits once solids
              { part lifeboat once [|block 0. 0. 0. 49. 37. 81.;block 0. 0. 96. 35. 21. 17.
                                     block 0. 96. 0. 55. 13. 47.;block -36. 63. 0. 5. 30. 10.
                                     block 36. 63. 0. 5. 30. 10.|] with Motion=tow }|]
            [|v -199. 145. 0.;v 199. 145. 0.|]
    let recorder time =
        let p,_ = CivilStations.pose rescue once.[0] tow time
        p + v 0. 0. -86.

    // Der weiße Sender bleibt in der Achse der umlaufenden Yagi-Antennen.
    let private relaySpine = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-262.,9.;-178.,34.;-92.,58.;-28.,52.;22.,31.;135.,15.|] hull
        for y,r,h,c in [-198.,32.,21.,red;-121.,53.,11.,gold;-81.,64.,39.,ceramic
                        -45.,68.,13.,red;10.,47.,19.,steel;107.,33.,21.,red] do
            post b 0. 0. y (y+h) r c
        for i in 0..15 do
            let a = Math.PI*float i/8.
            let p r y = v (r*cos a) y (r*sin a)
            beam b (p 65. -78.) (p 65. -47.) 3. steel
            if i%2=0 then beam b (p 48. 13.) (p 21. 110.) 4. ceramic
        post b 0. 0. 128. 183. 24. ice
        post b 0. 0. 183. 191. 36. gold
        mast b 0. 190. 0. 111.)
    let private dipoles = mesh (fun b ->
        post b 0. 0. -16. 17. 44. red
        for s in sides do
            box b (s*103.) 0. 0. 83. 8. 9. steel
            for i in 0..6 do
                let x = s*(55.+float i*21.)
                let h = 68.-float i*7.
                box b x 0. 0. 4. h 5. ceramic
                for t in sides do box b x (t*h) 0. 5. 4. 6. blue)
    let relay =
        let elements =
            [|for s in sides do
                  yield block (s*81.) 0. 0. 41. 69. 8.
                  yield block (s*154.) 0. 0. 33. 40. 8.|]
        site "Richtfunkmast Kurier" "Die weiße Mastspitze mit dem Bug anpeilen"
            (v -1550. 1670. -3950.) 320.
            [|part relaySpine once
                  [|block 0. -178. 0. 28. 84. 28.;block 0. -77. 0. 55. 50. 55.
                    block 0. 38. 0. 35. 68. 35.;block 0. 149. 0. 27. 42. 27.
                    block 0. 246. 0. 5. 56. 5.|]
              { part dipoles [|frame (v 0. 10. 0.) 0.|] elements with Motion=CivilStations.Spin 0.24 }|]
            [|v 0. 160. 0.;v 0. 304. 0.|]
    let transmitter = relay.Position + relay.Lamps.[0]

    // Drei Krankenflügel um den beleuchteten Rundgang. Die unteren Stationen sind dunkel.
    let private infirmary = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-229.,12.;-151.,58.;-76.,62.;-14.,91.;47.,109.;146.,109.;197.,41.|] ceramic
        for y,r,h,c in [-164.,59.,22.,red;-124.,70.,19.,hull;-37.,93.,41.,steel
                        54.,121.,15.,red;69.,113.,77.,carbon;146.,121.,13.,gold;192.,46.,17.,red] do
            post b 0. 0. y (y+h) r c
        for i in 0..31 do
            let a = float i*Math.PI/16.
            let p t y = v (114.*cos t) y (114.*sin t)
            for y in [82.;107.;132.] do beam b (p a y) (p (a+0.137) y) 4. amber
            if i%4=0 then beam b (p a 67.) (p a 152.) 5. ceramic)
    let private ward = mesh (fun b ->
        casing b 0. -19. 158. 45. 28. 94. ceramic
        casing b 0. -19. 231. 88. 46. 41. hull
        for x in [-66.;66.] do
            box b x -17. 231. 12. 51. 42. red
            for y in [-46.;-17.;12.] do box b x y 274. 7. 3. 1. ice
        for y in [-49.;11.] do windows b 0. y 272. 11 8. carbon
        box b 0. -19. 273. 23. 6. 2. blue
        box b 0. -19. 273. 6. 22. 2. blue)
    let clinic =
        let wings = [|for i in 0..2 -> frame Vec3.zero (float i*2.*Math.PI/3.)|]
        site "Lazarett Lindenhof" "Die beleuchteten Krankenstationen auf Fensterhöhe passieren"
            (v 630. 1610. 3260.) 315.
            [|part infirmary once
                  [|block 0. -191. 0. 36. 38. 36.;block 0. -94. 0. 61. 66. 61.
                    block 0. 22. 0. 89. 53. 89.;block 0. 109. 0. 105. 53. 105.
                    block 0. 183. 0. 57. 26. 57.|]
              part ward wings [|block 0. -19. 132. 45. 28. 68.;block 0. -19. 231. 86. 48. 44.|]
              { part radar [|frame (v 0. 207. 0.) 0.|] [|block 0. 31. 0. 64. 27. 28.|]
                with Motion=CivilStations.Spin 0.33 }|]
            [|v 0. 270. 0.;v 0. -232. 0.|]

    // Zwei Schwungräder versorgen abwechselnd die Notbeleuchtung. Die freien
    // Prüfkontakte stehen vor den Maschinen, auf der Seite der Bastion.
    let private flywheel = mesh (fun b ->
        pipe b (v 0. 0. -48.) (v 0. 0. 48.) 31. 16 steel
        let p a r z = v (r*cos a) (r*sin a) z
        for i in 0..15 do
            let a = float i*Math.PI/8.
            let c = a+Math.PI/8.
            if i%2=0 then beam b (p a 23. 0.) (p (a+0.25) 110. 0.) 10. gold
            for z in [-22.;22.] do
                beam b (p a 109. z) (p c 109. z) 15. hull
                beam b (p a 111. z) (p (a+0.26) 111. z) 16. (if i%4=0 then amber else red)
            beam b (p a 109. -24.) (p a 109. 24.) 8. steel)
    let private dynamo = mesh (fun b ->
        box b 0. -148. 0. 276. 21. 78. steel
        for x in [-148.;148.] do
            for s in sides do
                let z = s*67.
                casing b x 0. z 47. 43. 22. ceramic
                for t in sides do
                    beam b (v (x+t*82.) -133. z) (v x 14. z) 13. hull
                pipe b (v x 0. (s*42.)) (v x 0. (s*98.)) 28. 14 red
            pipe b (v x 0. -94.) (v x 0. -132.) 21. 16 gold
            pipe b (v x 0. -132.) (v x 0. -138.) 29. 16 carbon
            for i in 0..7 do
                let a = float i*Math.PI/4.
                box b (x+23.*cos a) (23.*sin a) -139. 3. 3. 3. gold
        for i in -10..10 do box b (float i*25.) -148. -79. 8. 9. 2. carbon)
    let power =
        let bearings =
            [|yield block 0. -148. 0. 276. 21. 80.
              for x in [-148.;148.] do
                  yield block x 0. -115. 28. 28. 27.
                  for s in sides do
                      yield block x 0. (s*68.) 46. 43. 30.
                      for t in sides do
                          yield CivilStations.OrientedBlock(v (x+t*41.) -59. (s*67.),v 13. 84. 13.,roll (t*0.509))
                  for i in 0..3 do
                      yield CivilStations.OrientedBlock(v x 0. 0.,v 118. 49. 40.,roll (float i*Math.PI/4.))|]
        let axes = [|frame (v -148. 0. 0.) 0.;frame (v 148. 0. 0.) Math.PI|]
        site "Notstromwerk Anker" "Den türkis leuchtenden Kontakt des freien Generators prüfen"
            (v 3450. -1290. 1240.) 345.
            [|part dynamo once bearings
              { part flywheel axes [||] with Motion=CivilStations.Roll 0.63 }|]
            [|v -148. 0. -146.;v 148. 0. -146.|]

    // Vier getrennte Schienenkästen um den lotrechten Abwurfkanal.
    let private chute = mesh (fun b ->
        casing b 0. 0. 156. 103. 154. 37. hull
        box b 0. 0. 118. 73. 149. 4. carbon
        for y in [-133.;0.;133.] do
            box b 0. y 156. 118. 10. 47. red
            box b 0. y 109. 64. 4. 2. cyan
        for s in sides do
            box b (s*84.) 0. 181. 9. 208. 14. steel
            box b (s*84.) 213. 181. 12. 9. 18. ceramic
            box b (s*84.) 223. 181. 9. 3. 14. ice
            for y in [-80.;-15.;50.;115.] do
                beam b (v (s*37.) y 110.) (v 0. (y-27.) 110.) 5. cyan
        for y in [-136.;136.] do
            beam b (v 105. y 165.) (v 165. y 105.) 11. gold
        for y in [-65.;65.] do
            casing b 0. y 199. 56. 38. 24. ceramic
            for x in [-42.;42.] do box b x y 223. 5. 33. 2. red)
    let private pallet = mesh (fun b ->
        casing b 0. 0. 0. 54. 36. 35. red
        for x in [-34.;34.] do box b x 0. 0. 5. 39. 37. gold
        box b 0. 0. 36. 17. 6. 2. amber)
    let private hoist = mesh (fun b ->
        for x in [-34.;34.] do
            box b x 0. 222. 5. 191. 7. steel
            for y in [-133.;133.] do box b x y 212. 9. 13. 18. ceramic)
    let drop =
        let guides = [|for i in 0..3 -> frame Vec3.zero (float i*Math.PI/2.)|]
        let walls =
            [|yield block 0. 0. 156. 105. 154. 48.
              for s in sides do
                  yield block (s*84.) 9. 181. 12. 217. 17.
                  yield block 0. (s*65.) 209. 56. 38. 16.
                  yield CivilStations.OrientedBlock(v 135. (s*136.) 135.,v 43. 11. 11.,
                            Quat.fromAxisAngle Vec3.up (Math.PI/4.))|]
        let tracks = [|frame Vec3.zero 0.;frame Vec3.zero Math.PI|]
        let lifts = [|frame (v 0. 0. 260.) 0.;frame (v 0. 0. -260.) Math.PI|]
        site "Abwurfschacht Lotse" "Mit den Pfeilen von oben nach unten durch den Schacht fliegen"
            (v 1130. -2410. -2870.) 355.
            [|part chute guides walls
              part hoist tracks [|for x in [-34.;34.] -> block x 0. 222. 6. 191. 7.|]
              { part pallet lifts [|block 0. 0. 0. 54. 38. 38.|] with Motion=CivilStations.Shuttle(v 0. 139. 0.,0.27) }|]
            [|for s in sides do for t in sides -> v (s*84.) 229. (t*181.)|]

    // Drei Großküchen über der Ausgabe. Von der Bastion aus sieht man den offenen Vorbau.
    let private boiler = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-73.,27.;-45.,56.;41.,56.;66.,42.;78.,18.|] ceramic
        for y,r,h,c in [-54.,54.,12.,steel;-37.,58.,7.,gold;27.,57.,10.,red
                        40.,60.,8.,gold;74.,22.,33.,steel;101.,28.,14.,red] do
            post b 0. 0. y (y+h) r c
        for i in 0..11 do
            let a = float i*Math.PI/6.
            box b (56.*cos a) -2. (56.*sin a) 3. 22. 3. amber)
    let private galley = mesh (fun b ->
        casing b 0. 31. 0. 223. 36. 85. hull
        casing b 0. -67. 62. 209. 64. 44. ceramic
        box b 0. -62. 15. 169. 41. 4. red
        for y in [-81.;-49.] do
            for i in -10..10 do box b (float i*15.) y 10. 5. 8. 2. amber
        for x in [-182.;182.] do
            casing b x -72. -34. 28. 63. 82. steel
            box b x -59. -117. 20. 33. 3. red
            box b x -59. -121. 6. 25. 2. amber
        for x in [-140.;140.] do
            box b x 35. -88. 46. 22. 6. red
            windows b x 35. -95. 7 11. ice
        box b 0. -136. -39. 205. 9. 89. hull
        for x in [-79.;79.] do box b x -126. -58. 3. 2. 65. amber)
    let kitchen =
        let kettles = [|for x in [-137.;0.;137.] -> frame (v x 126. 0.) 0.|]
        site "Feldküche Abendrot" "In der beleuchteten Ausgabe den Verpflegungsplan lesen"
            (v -820. -1900. -360.) 315.
            [|part galley once
                  [|block 0. 31. 0. 223. 36. 89.;block 0. -67. 58. 209. 64. 49.
                    block -182. -72. -34. 28. 63. 87.;block 182. -72. -34. 28. 63. 87.
                    block 0. -136. -39. 205. 9. 89.|]
              part boiler kettles [|block 0. -4. 0. 51. 65. 51.;block 0. 88. 0. 25. 28. 25.|]|]
            [|v -79. -122. -125.;v 79. -122. -125.|]
    let counter = kitchen.Position + v 0. -66. -60.

    // Eine Leuchte je geretteter Person. Die drei Tafeln zeigen je sechs Reihen à zwölf Namen.
    let private roster = mesh (fun b ->
        casing b 0. 0. 0. 79. 105. 15. ceramic
        box b 0. 0. 16. 72. 96. 3. carbon
        for row in 0..5 do
            let y = float row*29.-72.5
            box b 0. (y-12.) 19. 65. 1. 1. gold
            for col in 0..11 do
                let x = float col*11.-60.5
                box b x y 20. 3. 8. 1.5 (if row%2=0 then amber else ice)
        for x in [-59.;59.] do box b x 0. -16. 6. 96. 3. hull)
    let private plinth = mesh (fun b ->
        casing b 0. -122. 0. 282. 22. 43. steel
        box b 0. -118. 44. 269. 5. 2. red
        for x in [-254.;-85.;85.;254.] do
            box b x 4. -5. 8. 112. 17. hull
            box b x 116. -5. 11. 9. 21. gold
        for x in [-254.;254.] do mast b x 125. -5. 83.)
    let register =
        let panels = [|for x in [-169.;0.;169.] -> frame (v x 0. 0.) 0.|]
        site "Meldewand Klarname" "Die drei Namenstafeln bei freiem Kontrollring abgleichen"
            (v 3350. 1560. -2030.) 345.
            [|part roster panels [|block 0. 0. 0. 79. 105. 21.|]
              part plinth once
                  [|yield block 0. -122. 0. 282. 22. 45.
                    for x in [-254.;-85.;85.;254.] do yield block x 10. -5. 9. 114. 18.
                    for x in [-254.;254.] do yield block x 166. -5. 4. 42. 4.|]|]
            [|v -254. 211. -5.;v 254. 211. -5.|]

    let all =
        [|meridian;array;quay;reserve;garrison
          gate;rescue;relay;clinic;power;drop;kitchen;register|]
