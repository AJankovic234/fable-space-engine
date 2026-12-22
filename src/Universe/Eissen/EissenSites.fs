namespace SpaceEngine

open System

/// Zivile Anlagen im Kühlkreis Raureif. Maße und Kollisionsformen in Metern.
[<RequireQualifiedAccess>]
module EissenSites =
    let sector = 6
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private pipes = IndustryMeshes.pipeRun
    let private drum = CivilStations.cylinder
    let private polar a r y = v (r*cos a) y (r*sin a)

    // Emaillierte Keramik und petrolfarbene Druckkörper. Warme Fenster zeigen
    // bewohnte Bereiche, die Entnahmestellen tragen gelbe Schutzbügel.
    let private deep = MeshColor.rgb 0.023 0.055 0.095
    let private steel = MeshColor.metal 0.27 0.36 0.46
    let private alloy = MeshColor.metal 0.54 0.66 0.72
    let private snow = MeshColor.rgb 0.83 0.90 0.94
    let private teal = MeshColor.rgb 0.027 0.32 0.39
    let private ochre = MeshColor.rgb 0.89 0.325 0.045
    let private copper = MeshColor.metal 0.64 0.30 0.11
    let private warm = MeshColor.glow 1.0 0.54 0.16 0.95
    let private pearl = MeshColor.glow 0.72 0.90 1.0 0.91
    let private lane = MeshColor.glow 0.06 0.91 1.0 0.94
    let private seam = MeshColor.glow 0.06 0.50 0.69 0.4
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }

    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private moduleBody (b:MeshBuilder) x y z w h d color =
        let section k f = ProceduralMeshes.hullSection x (z+k*d) (w*f) (y-h*f) (y+h*f)
        b.Loft([|section -1. 0.8;section -0.84 1.;section 0.84 1.;section 1. 0.8|],true,true,color)
    let private windows b x y z n pitch light =
        for i in 0..n-1 do
            let dx = float i - 0.5*float (n-1)
            box b (x+dx*pitch) y z (pitch*0.32) 0.85 0.45 (if i%9=3 then steel else light)
    let private mast b p h =
        let point k = p+Vec3.up*(k*h)
        tube b p (point 0.32) (h*0.052) 8 deep
        tube b (point 0.32) (point 1.) (h*0.018) 8 snow
        for k in [0.4;0.63;0.82] do
            beam b (point k - Vec3.right*(h*0.095)) (point k + Vec3.right*(h*0.095)) 0.7 alloy
        IndustryMeshes.globe b (point 1.) 1.3 warm

    // Spröde Bruchflächen. Die Lagen benutzen dieselben Kantenpunkte, damit
    // selbst im Gegenlicht keine Lücken zwischen Kern, Schicht und Firn entstehen.
    let internal glacier seed width height depth = mesh (fun b ->
        let rng = Rng(seed)
        let n = 29
        let strata =
            [|-1.,0.27; -0.73,0.64; -0.34,0.91; -0.13,0.97; -0.08,0.98
              0.21,1.; 0.32,0.99; 0.35,0.99; 0.67,0.92; 0.78,0.9; 0.89,0.70; 0.97,0.28|]
        let blues =
            [|MeshColor.rgb 0.035 0.19 0.31; MeshColor.rgb 0.055 0.35 0.52
              MeshColor.rgb 0.11 0.51 0.66; MeshColor.rgb 0.27 0.66 0.76
              MeshColor.rgb 0.48 0.77 0.86; MeshColor.rgb 0.68 0.87 0.95; snow|]
        let cuts = Array.init n (fun i ->
            tau*(float i+rng.Range(-0.2,0.2))/float n,rng.Range(0.82,1.04),rng.Range(-0.115,0.115))
        let rows =
            strata |> Array.map (fun (h,r) ->
                cuts |> Array.map (fun (a,k,tilt) ->
                    let f = k*r*rng.Range(0.975,1.018)
                    v (width*f*cos a) (height*(h+tilt+0.07*cos (3.*a))) (depth*f*sin a)))
        for i in 0..n-1 do
            let j = (i+1)%n
            for k in 0..rows.Length-2 do
                let color () =
                    if k=6 && i%5<>3 then seam
                    elif k=3 then blues.[3]
                    else blues.[min 6 (max 0 ((k-1)/2+int (rng.Range(0.,2.8))))]
                let a,c = rows.[k].[i],rows.[k].[j]
                let d,e = rows.[k+1].[i],rows.[k+1].[j]
                b.TriangleOutward(a,c,d,Vec3.zero,color())
                b.TriangleOutward(d,c,e,Vec3.zero,color())
            b.TriangleOutward(rows.[0].[i],rows.[0].[j],v 0. (-height*1.14) 0.,Vec3.zero,blues.[0])
            let top = Array.last rows
            b.TriangleOutward(top.[i],top.[j],v 0. height 0.,Vec3.zero,snow)
        // Die scharfkantigen Adern wachsen aus der Kruste, nicht aus dem Raum.
        for i in 0..18 do
            let a = tau*float i/19.
            let p = v (width*0.57*cos a) (height*0.60) (depth*0.57*sin a)
            let h = height*rng.Range(0.28,0.80)
            let r = min width depth*rng.Range(0.055,0.135)
            let baseRing = Array.init 5 (fun j -> p+polar (tau*float j/5.) r 0.)
            let tip = p+polar a (h*0.19) h
            for j in 0..4 do
                b.TriangleOutward(baseRing.[j],baseRing.[(j+1)%5],tip,p+Vec3.up*(h*0.2),blues.[2+(i+j)%5]))

    // Zwei getrennte Schollen. Z bleibt über die ganze Messstrecke offen.
    let private shelf = mesh (fun b ->
        for s in sides do
            beam b (v (s*5.) 0. -55.) (v (s*5.) 0. 55.) 2. steel
        for z in [-42.;0.;42.] do
            box b 0. 0. z 8. 4. 5. ochre
            box b 0. 4. z 7. 1.4 4. lane
        let p = v 151. 0. 0.
        for z in [-44.;44.] do beam b p (v 5. 0. z) 2. alloy)
    let fissure =
        let banks =
            [|for i in 0..1 do
                let s = if i=0 then -1. else 1.
                yield part (glacier (114+i) 224. 188. 438.)
                       [|frame (v (s*336.) 0. 0.) 0.|]
                       [|block 0. 12. 0. 174. 122. 270.;block 0. 5. 0. 96. 85. 365.
                         block 0. 8. 0. 203. 81. 115.;block 0. 126. 0. 126. 49. 232.|]|]
        let guides = [|for s in sides do for z in [-220.;0.;220.] -> frame (v (s*142.) 0. z) (if s < 0. then Math.PI else 0.)|]
        site "Gletscherspalt" "Zwischen den türkisen Messleisten durch den Spalt fliegen"
            (v -2540. -430. 1190.) 705.
            (Array.append banks [|part shelf guides [|block 0. 0. 0. 9. 6. 55.|]|])
            (guides |> Array.map (fun f -> f.Offset+Vec3.up*9.))

    // Eine zusammenhängende Glaskuppel über den Anzuchtbecken. Glas und
    // Skelett teilen die gleichen Stützpunkte, aber nur die Rippen werfen Schatten.
    let private canopy glass = mesh (fun b ->
        let tint = MeshColor.glass 0.065 0.37 0.43 0.13
        let point i j =
            let a = (float i + 0.5*float (j%2))*tau/24.
            let t = Math.PI*float j/16.
            polar a (78.*cos t) (1.+72.*sin t)
        for j in 0..7 do
            for i in 0..23 do
                let p,q = point i j,point (i+1) j
                let c,d = point i (j+1),point (i+1) (j+1)
                let cross = if j%2=0 then c else d
                let foot = if j%2=0 then q else p
                if glass then
                    b.TriangleOutward(p,q,cross,Vec3.zero,tint)
                    if j<7 then b.TriangleOutward(foot,c,d,Vec3.zero,tint)
                else
                    beam b p c 0.55 alloy
                    if j<7 then beam b foot cross 0.38 snow
                    if j%2=0 then beam b p q 0.68 (if j=0 then teal else alloy)
        if not glass then
            drum b 0. 0. 71. 74. 8. teal
            drum b 0. 0. 74. 75. 5. pearl)

    let private gardenBed = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-62.,18.;-52.,45.;-31.,67.;-19.,81.;0.,81.|] steel
        for y,r,h,color in [-37.,63.,4.,teal;-24.,77.,3.,alloy;-16.,82.,6.,deep;-7.,83.,3.,snow;-2.,81.,1.,teal] do
            drum b 0. 0. (y-h) (y+h) r color
        drum b 0. 0. 0. 2. 77. (MeshColor.rgb 0.08 0.22 0.14)
        for i in 0..35 do
            let a = tau*float i/36.
            beam b (polar (a-0.058) 82.4 -15.) (polar (a+0.058) 82.4 -15.) 1.55 warm
            if i%3=0 then
                beam b (polar a 35. -59.) (polar a 81. -19.) 2.25 snow
                tube b (polar a 43. -63.) (polar a 43. -38.) 5. 8 teal
            let row = if i%2=0 then 52. else 34.
            HabitatParks.tree b (polar a row 1.8) (16.+float (i%7)*2.1) (23+i)
        for i in 0..7 do
            let a = tau*float i/8.
            beam b (polar a 4. 2.) (polar a 74. 2.) 1.55 alloy
            beam b (polar a 54. 3.) (polar a 72. 3.) 0.75 warm
        for i in -1..1 do
            for j in -1..1 do HabitatParks.tree b (v (float i*10.) 1.7 (float j*10.)) 34. (8+i*3+j))

    let private gardenFrames =
        [|frame (v 0. 69. 0.) 0.;frame (v -171. 4. 0.) 0.;frame (v 171. 4. 0.) 0.
          frame (v 0. -42. 165.) 0.;frame (v 0. -42. -165.) 0.|]
    let private gardenBase = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-181.,26.;-155.,50.;-97.,56.;-57.,35.;36.,35.|] teal
        for y in [-148.;-103.;-66.;-23.;11.] do
            drum b 0. 0. (y-3.) (y+3.) (if y< -90. then 56. else 39.) snow
        for i in 1..4 do
            let p = gardenFrames.[i].Offset
            let out = Vec3.normalize (v p.X 0. p.Z)
            let side = Vec3.cross Vec3.up out
            let point x y z = out*x + Vec3.up*y + side*z
            for s in sides do
                let z = 12.*s
                let y = p.Y-44.
                beam b (point 24. y z) (point 169. y z) 5.4 snow
                beam b (point 33. -135. z) (point 171. y z) 4.3 steel
                tube b (point 25. (y+8.) z) (point 152. (y+8.) z) 2.1 8 copper
                for j in 0..5 do
                    let x = 30.+float j*22.
                    beam b (point x y z) (point (x+11.) (y-12.) z) 1.9 alloy
                    beam b (point (x+11.) (y-12.) z) (point (x+22.) y z) 1.9 alloy
            let c = point 43. 0. 0.
            tube b (c-Vec3.up*169.) (c-Vec3.up*95.) 10. 12 steel
            tube b (c-Vec3.up*155.) (c-Vec3.up*140.) 11. 12 ochre
        for s in sides do mast b (v (s*49.) -104. 34.) 63.)

    let gardens =
        site "Eisgärten Raureif" "Unter 14 m/s mit [G] die Luftwerte der Kuppeln lesen"
            (v -1010. 445. -2420.) 295.
            [|part gardenBase once [|block 0. -71. 0. 43. 106. 43.;block 0. -45. 0. 164. 14. 16.
                                     block 0. -93. 0. 17. 16. 159.|]
              part gardenBed gardenFrames [|block 0. -20. 0. 66. 23. 52.;block 0. -37. 0. 46. 24. 46.|]
              part (canopy false) gardenFrames [|CivilStations.Ball(v 0. -5. 0.,78.)|]
              {part (canopy true) gardenFrames [||] with Glazed=true}|]
            (gardenFrames |> Array.map (fun f -> f.Offset+Vec3.up*76.))

    // Pumpwerk 3. Die Verdichter sitzen paarweise an einer gemeinsamen Brücke.
    // Das dunkle Laufrad dreht sich hinter dem festen Schutzkranz.
    let private wheel = mesh (fun b ->
        let p a r z = v (r*cos a) (r*sin a) z
        for i in 0..11 do
            let a = tau*float i/12.
            b.Slab([|p a 14. 1.;p (a+0.20) 65. -4.;p (a+0.59) 65. 1.;p (a+0.31) 14. 6.|],
                   [|1.;1.;1.;1.|],Vec3.unitZ,if i%3=0 then snow else steel)
            if i%3=0 then beam b (p (a+0.28) 51. 0.) (p (a+0.37) 62. 2.) 1.65 ochre
        tube b (v 0. 0. -11.) (v 0. 0. 12.) 16. 16 copper
        tube b (v 0. 0. 11.) (v 0. 0. 14.) 11. 16 deep
        tube b (v 0. 0. 13.) (v 0. 0. 15.) 6. 12 lane)

    let private compressor = mesh (fun b ->
        let shell z0 z1 r paint = tube b (v 0. 0. z0) (v 0. 0. z1) r 32 paint
        shell -134. 30. 76. teal
        for z in [-127.;-106.;-51.;-26.;14.] do shell z (z+7.) 79. steel
        shell 29. 36. 81. deep
        shell -71. -58. 77. ochre
        let p a r z = v (r*cos a) (r*sin a) z
        for i in 0..31 do
            let a,c = tau*float i/32.,tau*float (i+1)/32.
            let band r t z d color =
                b.Slab([|p a r z;p a t z;p c t z;p c r z|],[|d;d;d;d|],Vec3.unitZ,color)
            band 67. 85. 50. 16. (if i%8<2 then ochre else snow)
            band 70. 73. 66. 1. deep
            band 78. 82. 66. 1. alloy
            if i%2=0 then
                beam b (p a 78. -123.) (p a 78. 36.) 2.4 alloy
                beam b (p a 81. 67.) (p (a+0.09) 81. 67.) 1.7 pearl
            if i%4=0 then beam b (p a 19. 71.) (p a 70. 71.) 1.5 deep
        shell 68. 74. 20. teal
        shell 74. 76. 14. alloy
        for s in sides do
            let x = s*46.
            drum b x -42. -160. -55. 24. steel
            for y in [-138.;-92.] do drum b x -42. y (y+8.) 26. ochre
            box b x -161. -43. 30. 5. 46. teal)

    let private tower = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-181.,31.;-136.,45.;58.,45.;147.,30.;197.,28.;209.,17.|] snow
        for y in [-130.;-75.;-20.;35.;89.;144.;185.] do
            let r = if y<50. then 46. else if y<100. then 42. else 32.
            drum b 0. 0. (y-7.) (y+7.) r teal
            drum b 0. 0. (y-1.) (y+2.) (r+2.) alloy
            for j in 0..15 do
                let a = tau*float j/16.
                beam b (polar a r (y+5.)) (polar (a+0.28) r (y+5.)) 1.1 warm
        for a in [0.;Math.PI] do
            pipes b [|polar a 20. -126.;polar a 54. -126.;polar a 54. 89.;polar a 25. 89.|] 4. copper
        for i in 0..7 do
            let a = tau*float i/8.
            beam b (polar a 44. 53.) (polar a 30. 150.) 2. steel
        mast b (v 0. 207. 0.) 56.)

    let private pumpBase = mesh (fun b ->
        moduleBody b 0. -165. -52. 327. 18. 85. steel
        moduleBody b 0. -145. -56. 306. 10. 88. snow
        moduleBody b 0. 0. 0. 53. 95. 64. deep
        for i in 0..5 do
            let y = float i*22.-66.
            box b 0. y 65. 36. 8. 4. teal
            windows b 0. y 69. 11 5. pearl
        for s in sides do
            let x = 119.*s
            pipes b [|v x 12. -80.;v x 117. -80.;v (s*245.) 117. -80.;v (s*245.) 51. -80.|] 17. ochre
            pipes b [|v (s*245.) 6. -40.;v (s*245.) 6. 51.;v (s*224.) 6. 51.
                      v (s*224.) -118. 51.;v 0. -118. 51.|] 10. steel
            for j in 0..5 do
                let y = float j*36.-130.
                box b (s*226.) y 51. 15. 3. 16. teal
            for i in 0..12 do
                let xx = s*(26.+float i*22.)
                box b xx -165. 32. 8. 9. 1. deep
                box b xx -165. 33. 6. 1. 0.6 warm
            for x1 in [36.;288.] do
                beam b (v (s*x1) -169. -75.) (v (s*x1*0.68) -255. -75.) 8. alloy
        moduleBody b 0. -106. 56. 34. 34. 36. ochre
        for j in -2..2 do box b 0. (-105.+float j*8.) 93. 22. 2. 1. warm)

    let outlet = v 0. -105. 96.
    let pump =
        let motors z = [|for s in sides -> frame (v (119.*s) 0. z) 0.|]
        site "Pumpwerk 3" "In der Entlastungsphase den Rücklauf unter den Laufrädern mit [G] messen"
            (v 1540. -315. -2390.) 526.
            [|part pumpBase once [|block 0. -160. -52. 326. 22. 84.;block 0. -20. 0. 51. 115. 68.
                                   block 0. -109. 59. 36. 37. 35.;block 0. -118. 51. 221. 10. 10.|]
              part tower [|for s in sides -> frame (v (245.*s) 36. -82.) 0.|]
                   [|block 0. -45. 0. 46. 137. 44.;block 0. 143. 0. 32. 64. 32.|]
              part compressor (motors 0.) [|block 0. 0. -30. 72. 72. 105.;block 0. -104. -48. 67. 54. 38.;
                                             block 63. 0. 39. 14. 44. 26.;block -63. 0. 39. 14. 44. 26.|]
              {part wheel (motors 48.) [||] with Motion=CivilStations.Roll 0.85}
              part (glacier 421 385. 134. 252.) [|frame (v 0. -311. -58.) 0.|]
                   [|block 0. 0. 0. 289. 100. 153.;block 0. 0. 0. 163. 126. 185.|]|]
            [|outlet;outlet+v 28. 0. 0.;outlet-v 28. 0. 0.;v -245. 299. -82.;v 245. 299. -82.|]

    // Wohn- und Notunterkünfte der ersten Schicht. Die gelochten Außenblenden
    // der alten Schlafdecks sind geschlossen, das Lazarett liegt darüber.
    let private cabin = mesh (fun b ->
        moduleBody b 0. 0. 0. 56. 31. 29. snow
        for s in sides do
            box b 0. 1. (s*29.) 42. 19. 1. deep
            for j in -1..1 do
                let y = 11.*float j
                windows b 0. y (s*30.) 14 5.3 (if j= -1 then steel else warm)
                box b 0. (y+4.) (s*30.) 43. 1. 2. alloy
            for i in -3..3 do
                box b (float i*14.) 0. (s*31.) 0.67 21. 1. teal
            box b (s*54.) 0. 0. 3. 24. 19. teal
            for y in [-17.;0.;17.] do
                box b (s*56.) y 0. 2. 4. 11. steel
            pipes b [|v (s*45.) 0. 0.;v (s*45.) 34. 0.;v (s*21.) 34. 0.|] 2. ochre
        moduleBody b 0. 33. 0. 22. 5. 10. steel
        for i in -3..3 do box b (float i*5.) 39. 0. 1.6 1. 6. deep)

    let private winterBase = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-140.,33.;-105.,58.;-28.,72.;-10.,72.;39.,52.;96.,35.|] teal
        for y,r in [-99.,64.;-54.,72.;-16.,80.;45.,56.;86.,44.] do
            drum b 0. 0. y (y+6.) r alloy
            drum b 0. 0. (y+6.) (y+9.) r snow
        for i in 0..11 do
            let a = float i*tau/12.
            for j in 0..3 do
                let y = 51.+float j*8.
                let r = 51.-float j*2.
                beam b (polar a r y) (polar (a+0.41) r y) 1.8 warm
            beam b (polar a 42. 94.) (polar a 57. 45.) 2. steel
        IndustryMeshes.dome b (v 0. 96. 0.) 33. snow
        mast b (v 0. 126. 0.) 70.
        for s in sides do
            for z in [-45.;45.] do
                let p x y = v (s*x) y z
                beam b (p 34. -52.) (p 192. -52.) 7. steel
                beam b (p 32. -94.) (p 191. -52.) 4. snow
                pipes b [|p 45. -66.;p 177. -66.;p 177. -28.|] 4. copper
                for j in 0..6 do
                    let x = 51.+float j*18.
                    beam b (p x -49.) (p (x+11.) -67.) 2. alloy
                mast b (p 194. -54.) 43.
            box b (s*125.) -47. 0. 66. 4. 70. steel
            box b (s*125.) -42. 0. 66. 1. 70. snow)

    let winter =
        let beds = [|for s in sides do for z in [-39.;39.] -> frame (v (s*125.) -10. z) 0.|]
        site "Winterquartier" "Die alten Wohndecks aus der Nähe prüfen"
            (v 970. 520. 2080.) 298.
            [|part winterBase once [|block 0. -25. 0. 54. 86. 54.;CivilStations.Ball(v 0. 84. 0.,43.);
                                      block 0. -52. 0. 192. 11. 68.|]
              part cabin beds [|block 0. 0. 0. 54. 32. 30.|]
              part (glacier 872 193. 84. 142.) [|frame (v 0. -139. 0.) 0.|]
                   [|block 0. 0. 0. 142. 59. 101.|]|]
            [|v 0. 196. 0.;v 194. -11. 45.;v -194. -11. 45.|]

    // Zwölf fächerförmige Spiegel um den Wärmespeicher. Jeder Spiegel erhält
    // ein eigenes Rippenwerk mit schmalen Fugen zwischen den reflektierenden Tafeln.
    let private mirror = mesh (fun b ->
        let gold = MeshColor.metal 0.85 0.57 0.21
        let silver = MeshColor.metal 0.57 0.78 0.85
        let p a r = v (r*sin a) (r*cos a) (r*r/680.-54.)
        for j in 0..5 do
            let a = -0.231+float j*0.077
            let c = a+0.073
            for i in 0..7 do
                let r = 63.+float i*29.
                let t = r+27.
                let paint = if (i+j)%3=0 then gold elif i%3=0 then silver else copper
                b.Slab([|p a r;p a t;p c t;p c r|],[|1.;1.;1.;1.|],Vec3.unitZ,paint)
                beam b (p a r) (p a t) 0.91 alloy
                beam b (p a r) (p c r) 0.93 steel
            beam b (p a 295.) (p c 295.) 2.2 snow
        for s in sides do
            let edge = s*0.235
            for j in 0..7 do
                let r = 63.+29.*float j
                beam b (p edge r) (p edge (r+29.)) 2.6 steel
                beam b (p edge r) (p 0. (r+20.)-Vec3.unitZ*13.) 2.1 teal
            beam b (v 0. 24. -72.) (p edge 265.-Vec3.unitZ*8.) 3.2 deep
            beam b (p edge 256.) (p edge 288.) 1.1 pearl
        moduleBody b 0. 56. -51. 12. 21. 16. steel)

    let private collectorBody = mesh (fun b ->
        let shaft a c r color = tube b (v 0. 0. a) (v 0. 0. c) r 24 color
        shaft -169. -27. 39. teal
        for i in 0..6 do
            let z = -165.+float i*20.
            shaft z (z+5.) 44. snow
        shaft -68. -36. 54. steel
        for s in sides do
            for d in sides do
                beam b (v (s*32.) (d*32.) -45.) (v (s*9.) (d*9.) 141.) 3.2 alloy
                beam b (v (s*32.) (d*32.) -45.) (v (-s*12.) (d*12.) 68.) 1.5 copper
        shaft 121. 145. 21. ochre
        shaft 144. 148. 15. warm
        IndustryMeshes.globe b (v 0. 0. 149.) 11. pearl)

    let private sunward = Quat.lookRotation (-Universe.sectors.[sector].Atmosphere.SunDir) Vec3.up
    let collector =
        let petals : CivilStations.Frame[] =
            [|for i in 0..11 ->
                 {Offset=Vec3.zero; Attitude=Quat.fromAxisAngle Vec3.unitZ (tau*float i/12.)}|]
        let panels = part mirror petals
                         [|block 0. 91. -42. 23. 40. 17.;block 0. 167. -15. 41. 42. 29.
                           block 0. 232. 16. 53. 34. 28.;block 0. 273. 54. 62. 23. 26.|]
        let body = part collectorBody once [|block 0. 0. -100. 40. 40. 71.;block 0. 0. 59. 22. 22. 91.|]
        {site "Sonnenkollektor Ost" "Die helle Empfangsspitze mit [G] anpeilen"
            (v 3290. 330. 130.) 332.
            [|body;{panels with Motion=CivilStations.Roll 0.035}|] [|v 0. 0. 164.|]
         with Rotation=sunward}

    let receiver = collector.Position + Quat.rotateVec3 sunward (v 0. 0. 161.)
    let all = [|gardens;pump;fissure;winter;collector|]
