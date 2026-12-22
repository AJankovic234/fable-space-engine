namespace SpaceEngine

open System

/// Die beiden Falten, das alte Lichtsegel und das Nachbild am Rand des Schleiers.
[<RequireQualifiedAccess>]
module VeilSpace =
    let private v x y z = Vec3(x,y,z)
    let private tau = 2.*Math.PI
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private frame = CivilStations.frame
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private site name role position radius parts lamps : CivilStations.Site =
        {Name=name;Role=role;Position=position;Rotation=Quat.identity;Radius=radius;Parts=parts;Lamps=lamps}
    let private black = MeshColor.rgb 0.026 0.026 0.068
    let private bronze = MeshColor.metal 0.59 0.25 0.067
    let private steel = MeshColor.metal 0.25 0.34 0.45
    let private gold = MeshColor.metal 0.99 0.68 0.19
    let private pearl = MeshColor.rgb 0.88 0.8 0.68
    let private sun = MeshColor.glow 1. 0.54 0.11 0.96
    let private cyan = MeshColor.glow 0.02 0.9 1. 0.97
    let private violet = MeshColor.glow 0.7 0.18 1. 0.94
    let private ice = MeshColor.glow 0.68 0.9 1. 0.92
    let private radial a r z = v (r*cos a) (r*sin a) z
    let private wheel n : CivilStations.Frame[] =
        Array.init n (fun i ->
            {Offset=Vec3.zero;Attitude=Quat.fromAxisAngle Vec3.unitZ (tau*float i/float n)})

    // Gebrochene Obsidianplatten. Nur die Scherben sind fest. Die Lichtbögen
    // laufen in entgegengesetzter Richtung und lassen eine freie Sichtachse.
    let private shard paint length = mesh (fun b ->
        let p x y z = v (241.+x) y z
        let face = [|p -48. -36. -17.; p 15. -56. 6.; p length 18. -36.
                     p 21. 49. 15.; p -59. 28. 28.|]
        for i in 0..4 do
            let a,b' = face.[i],face.[(i+1)%5]
            b.PolygonOutward([|a;b';p 4. 7. 81.|],p 0. 0. 0.,if i%2=0 then steel else black)
            b.PolygonOutward([|a;b';p -6. -12. -77.|],p 0. 0. 0.,black)
            beam b a b' (if i=4 then 3.8 else 1.3) paint
        beam b face.[4] (p 4. 7. 81.) 1.6 paint
        beam b face.[0] (p -6. -12. -77.) 1.6 paint)
    let private spiral sign paint = mesh (fun b ->
        for j in 0..2 do
            let point i =
                let f = float i/26.
                radial (sign*(f*1.98+float j*0.09)) (131.+f*f*168.+float j*9.) ((f-0.42)*245.+float j*11.)
            for i in 0..25 do
                if j<>2 || i%3=0 then
                    beam b (point i) (point (i+1)) (if j=0 then 3.8 else 1.4) (if j=1 then ice else paint))
    let private fold name role center count sign paint =
        let rock = part (shard paint (if sign>0. then 123. else 83.)) (wheel count)
                       [| block 236. 0. 0. 51. 39. 61.;block 308. 3. -12. 35. 20. 21.|]
        let flux = part (spiral sign paint) (wheel (if sign>0. then 3 else 5)) [||]
        site name role center 405.
            [|{rock with Motion=CivilStations.Roll (sign*0.075)}
              {flux with Motion=CivilStations.Roll (-sign*0.45)}|]
            (Array.init 8 (fun i -> radial (float i*tau/8.) 116. 0.))
    let night =
        fold "Nachtfalte" "Im violetten Schlund abbremsen · G für den Sprung"
            (v -5340. 330. -365.) 7 1. violet
    let dawn =
        fold "Lichtfalte" "Die helle Kehle mit mindestens 45 m/s durchfliegen"
            (v 5040. -550. 460.) 10 -1. cyan

    // Vier gewölbte, aus einzelnen Folien zusammengenähte Sturmsegel.
    let private foil = mesh (fun b ->
        let knot i j =
            let f,g = float i/8.,float j/6.
            v (151.+f*206.) ((2.*g-1.)*(92.+f*85.)) (104.*sin (Math.PI*f)*sin (Math.PI*g)-55.-f*32.)
        for i in 0..7 do
            for j in 0..5 do
                let q = [|knot i j;knot (i+1) j;knot (i+1) (j+1);knot i (j+1)|]
                let c = if i=0 || j=0 then bronze elif (i+j)%3=0 then pearl else gold
                let mid = (q.[0]+q.[2])*0.5
                b.PolygonOutward(q,mid-Vec3.unitZ*45.,c)
                b.PolygonOutward(q,mid+Vec3.unitZ*45.,c)
                beam b q.[0] q.[1] 0.9 (if j=0 || j=3 then sun else bronze)
                beam b q.[0] q.[3] 0.75 steel
        for i in [0;8] do
            for j in 0..5 do beam b (knot i j) (knot i (j+1)) 4. steel
        for j in [0;6] do
            beam b (knot 0 j) (knot 8 j) 5. gold
            beam b (knot 0 j) (v 144. 0. 183.) 3. steel
            beam b (knot 8 j) (v 144. 0. -208.) 2. steel
        tube b (v 144. 0. -214.) (v 144. 0. 190.) 11. 10 steel
        for j in -4..4 do
            let z = float j*45.
            tube b (v 144. 0. z) (v 144. 0. (z+11.)) 15. 10 sun)
    let sail =
        site "Sturmsegel" "Mit dem Lichtlauf durch die Segelmitte"
            (v -1040. 3650. 2940.) 435.
            [|part foil (wheel 4)
                  [|yield block 144. 0. -12. 13. 13. 202.
                    for i in 0..7 do
                        let f = (float i+0.5)/8.
                        let x = 151.+f*206.
                        for j in 0..5 do
                            let g = (float j+0.5)/6.
                            yield block x ((g*2.-1.)*(92.+85.*f)) (104.*sin (Math.PI*f)*sin (Math.PI*g)-55.-f*32.)
                                13. (16.+14.*f) 21.|]|]
            [|for i in -4..4 do
                for s in sides do yield v (s*106.) 0. (float i*55.)|]

    // Unter der Projektion treiben nur die drei Schreibköpfe des alten
    // Flugschreibers. Das Lichtbild ist hohl und hat keine Kollisionskörper.
    let private projector = mesh (fun b ->
        for h0,h1,r,c in [-49.,-29.,14.,bronze;-29.,4.,28.,steel;4.,11.,31.,gold;11.,17.,23.,cyan] do
            CivilStations.cylinder b 0. 0. h0 h1 r c
        for s in sides do
            box b (s*52.) -10. 0. 27. 2. 18. black
            for i in 0..4 do box b (s*(32.+float i*11.)) -7. 0. 0.9 1. 18. gold)
    let private image = mesh (fun b ->
        let glass = MeshColor.glass 0.066 0.52 0.63 0.36
        let line = MeshColor.glow 0.09 0.74 1. 0.67
        let section z w h = ProceduralMeshes.hullSection 0. z w (-h) h
        b.Loft([|section -302. 12. 6.;section -173. 87. 49.;section 119. 107. 59.
                 section 232. 76. 44.|],true,true,glass)
        for i in 0..20 do
            let z = float i*14.-168.
            let ring = section z (90.+float i) (52.+float i*0.5)
            for j in 0..ring.Length-1 do
                if (i+j)%7<>0 then beam b ring.[j] ring.[(j+1)%ring.Length] 1.3 line
        for s in sides do
            let tip = v (s*255.) 24. 182.
            let wing = [|v (s*84.) 0. -87.;tip;v (s*91.) 0. 103.|]
            for side in sides do b.PolygonOutward(wing,v 0. (side*120.) 0.,glass)
            beam b wing.[0] tip 3. line
            beam b wing.[2] tip 3. line
            tube b (v (s*57.) 0. 192.) (v (s*57.) 0. 263.) 40. 16 glass
            tube b (v (s*57.) 0. 259.) (v (s*57.) 0. 264.) 34. 16 line
        box b 0. 75. 85. 41. 31. 29. glass
        box b 0. 112. 83. 73. 16. 34. glass
        for j in -6..6 do box b (float j*10.) 113. 48. 3. 4. 1. line
        for z in [-180.;0.;180.] do
            for s in sides do beam b (v 0. -151. z) (v (s*65.) -34. z) 0.95 line)
    let ghost =
        let pulse = part image once [||]
        site "Nachbild der »Mare«" "Im Bauch des Lichtschiffs das Ende der Sendung abwarten"
            (v -1780. -3200. 3030.) 350.
            [|part projector [|for z in [-180.;0.;180.] -> frame (v 0. -173. z) 0.|]
                  [|block 0. -10. 0. 78. 3. 18.;block 0. -15. 0. 26. 32. 26.|]
              {pulse with Glazed=true; Motion=CivilStations.Shuttle(Vec3.up*6.,0.74)}|]
            [|for z in [-180.;0.;180.] -> v 0. -151. z|]
    let all = [|night;dawn;sail;ghost|]
