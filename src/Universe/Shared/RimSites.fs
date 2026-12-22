namespace SpaceEngine

open System

/// Bergungsplatz der Westwind und Lotsenstationen am Nebelvorhang.
/// Die beiden Durchflüge liegen in der lokalen XY-Ebene, mit freier Z-Achse.
[<RequireQualifiedAccess>]
module RimSites =
    let dortmond = 7
    let bielefehlt = 8
    let contains sector = sector = dortmond || sector = bielefehlt
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private drum = CivilStations.cylinder
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }

    let private dark = MeshColor.rgb 0.045 0.059 0.085
    let private steel = MeshColor.metal 0.29 0.34 0.38
    let private silver = MeshColor.metal 0.64 0.68 0.71
    let private rust = MeshColor.rgb 0.43 0.105 0.035
    let private yellow = MeshColor.rgb 0.94 0.46 0.05
    let private ivory = MeshColor.rgb 0.84 0.87 0.82
    let private blue = MeshColor.rgb 0.035 0.18 0.33
    let private amber = MeshColor.glow 1. 0.46 0.07 0.9
    let private cyan = MeshColor.glow 0.05 0.85 1. 0.94
    let private white = MeshColor.glow 0.85 0.94 1. 0.95

    // Eine Aufhängung bleibt frei. Die Kapseln haben eigene Kollisionskörper.
    let private rake = mesh (fun b ->
        for y in [66.;92.] do box b 0. y 0. 194. 5. 19. rust
        for i in -8..7 do
            let x = float i*24.
            let h = if i%2=0 then 66. else 92.
            for z in [-15.;15.] do beam b (v x h z) (v (x+24.) (158.-h) z) 3. steel
        for x in [-144.;-48.;48.;144.] do
            box b x 79. 0. 23. 20. 23. yellow
            for s in sides do
                box b (x+s*21.) 43. 0. 4. 18. 11. steel
                box b (x+s*21.) 25. 0. 6. 2. 12. amber)
    let private pod = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-72.,15.;-60.,29.;12.,29.;33.,14.;57.,12.|] ivory
        for y,c in [-60.,rust;-47.,yellow;2.,dark;10.,yellow] do drum b 0. 0. y (y+6.) 30. c
        for i in 0..11 do
            let a = Math.PI*float i/6.
            let p = v (29.*cos a) 0. (29.*sin a)
            tube b (p-Vec3.up*40.) (p-Vec3.up*5.) 1.8 6 steel)
    let capsules =
        let pods = [|for x in [-144.;-48.;144.] -> frame (v x 0. 0.) 0.|]
        site "Kapselrechen" "Langsam an die leere Halterung heranfliegen"
            (v -1340. -740. 610.) 230.
            [|part rake once [|block 0. 79. 0. 194. 19. 21.; block 48. 43. 0. 24. 18. 12.|]
              part pod pods [|block 0. -20. 0. 27. 49. 27.;block 0. 43. 0. 18. 20. 16.|]|]
            [|v 48. 45. -25.;v 48. 45. 25.|]

    // Die Schere hält eine aufgeschnittene Rumpfplatte. Auf der Hafenseite
    // sitzt der Messanschluss am unteren Querträger.
    let private cutter = mesh (fun b ->
        for y in [-127.;127.] do
            box b 0. y 0. 175. 23. 45. rust
            for i in -7..7 do box b (float i*22.) y -46. 8. 14. 2. (if i%2=0 then yellow else dark)
        for s in sides do
            let x = 151.*s
            box b x 0. 0. 20. 107. 40. steel
            for z in [-33.;33.] do drum b x z -101. 101. 11. silver
            box b (s*106.) 0. 0. 24. 82. 23. yellow
            for j in -2..2 do
                let y = float j*29.
                tube b (v (s*130.) y 0.) (v (s*84.) y 0.) 13. 10 dark
                box b (s*81.) y 0. 5. 12. 29. silver
            box b (s*64.) 0. 0. 12. 92. 4. rust
            for y in [-71.;-25.;21.;67.] do box b (s*64.) y 0. 13. 2. 6. steel
        box b 0. -112. -51. 33. 23. 14. yellow
        box b 0. -112. -66. 23. 14. 2. dark
        for x in [-16.;16.] do box b x -112. -69. 2. 11. 1. amber)
    let private socket = v 0. -112. -72.
    let shears =
        site "Schrottschere 4" "In der Schnittpause den gelben Anschluss prüfen"
            (v 2470. 1040. 1240.) 250.
            [|part cutter once
                [|for s in sides do
                      yield block 0. (s*127.) 0. 175. 23. 45.
                      yield block (s*151.) 0. 0. 20. 107. 41.
                      yield block (s*105.) 0. 0. 27. 82. 27.
                      yield block (s*64.) 0. 0. 12. 92. 5.
                  yield block 0. -112. -54. 33. 23. 14.|]|]
            [|socket;v -151. 150. 0.;v 151. 150. 0.|]
    let coupling = shears.Position + socket

    // Wiederverwendete achteckige Spanten, nur noch teilweise beplankt.
    let private rib = mesh (fun b ->
        let point i r z =
            let a = Math.PI*(float i+0.5)/4.
            v (r*cos a) (r*sin a) z
        for i in 0..7 do
            for z in [-7.;7.] do
                beam b (point i 153. z) (point (i+1) 153. z) 6. rust
                beam b (point i 138. z) (point (i+1) 138. z) 2.8 silver
            for j in 0..3 do
                let along r = Vec3.lerp (point i r 0.) (point (i+1) r 0.) (float j/4.)
                beam b (along 137.) (along 157.) 5. steel
            box b (point i 138. 0.).X (point i 138. 0.).Y 0. 4. 4. 10. cyan)
    let private keel = mesh (fun b ->
        for s in sides do
            box b (s*56.) -150. 0. 12. 14. 268. dark
            box b (s*56.) -164. 0. 10. 2. 257. rust
            for j in -3..2 do
                let z = float j*80.+40.
                if j < 1 || s < 0. then
                    box b (s*148.) -9. z 5. 47. 39. (if j%2=0 then rust else steel)
                    box b (s*154.) -34. z 2. 4. 36. yellow
                beam b (v -56. -154. (z-40.)) (v 56. -154. (z+40.)) 5. steel)
    let westwind =
        let ribs = [|for j in -3..3 -> frame (v 0. 0. (float j*80.)) 0.|]
        let solids =
            [|for i in 0..7 do
                  let a = float i*Math.PI/4.
                  yield CivilStations.OrientedBlock(v (135.*cos a) (135.*sin a) 0.,v 11. 60. 10.,Quat.fromAxisAngle Vec3.unitZ a)|]
        site "Spantengerüst der Westwind" "Die Frachtraummitte durchfliegen"
            (v 1000. -1500. -4750.) 335.
            [|part rib ribs solids
              part keel once [|block 0. -151. 0. 67. 15. 266.;block -148. -9. 0. 6. 47. 240.
                               block 148. -9. -80. 6. 47. 160.|]|]
            [|for s in sides do for z in [-250.;250.] -> v (s*123.) 0. z|]
    let salvage = [|capsules;shears;westwind|]

    // Feuerwache mit bewohnten Galerien und drehender Laterne.
    let private watch = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-195.,9.;-131.,36.;-93.,63.;-38.,63.;12.,36.;134.,23.|] ivory
        for y,r,h,c in [-130.,42.,12.,blue;-95.,74.,12.,blue;-42.,77.,10.,steel
                        46.,36.,25.,blue;115.,48.,8.,blue;123.,35.,12.,dark] do
            drum b 0. 0. y (y+h) r c
        for i in 0..23 do
            let a = float i*Math.PI/12.
            let p r y = v (cos a*r) y (sin a*r)
            beam b (p 64. -83.) (p 64. -42.) 2.5 blue
            for y in [-74.;-58.] do beam b (p 66. y) (v (66.*cos (a+0.18)) y (66.*sin (a+0.18))) 2.4 amber
            if i%3=0 then beam b (p 38. -119.) (p 73. -92.) 3.5 steel)
    let private lantern = mesh (fun b ->
        drum b 0. 0. -18. 19. 18. cyan
        for s in sides do
            box b (s*19.) 0. 0. 6. 22. 20. blue
            box b 0. 0. (s*20.) 12. 14. 3. white
        drum b 0. 0. 18. 24. 36. silver
        drum b 0. 0. 24. 57. 3. ivory)
    let lighthouse =
        let lamp = part lantern [|frame (v 0. 154. 0.) 0.|] [|CivilStations.Ball(Vec3.zero,28.);block 0. 40. 0. 3. 17. 3.|]
        site "Feuerwache Nord" "Zur Sichtprüfung an die beleuchteten Decks heranfliegen"
            (v 1690. 1010. 485.) 225.
            [|part watch once [|CivilStations.Ball(v 0. -65. 0.,72.);block 0. 65. 0. 27. 70. 27.
                                block 0. -147. 0. 20. 47. 20.|]
              { lamp with Motion=CivilStations.Spin 0.7 }|]
            [|v 0. 212. 0.|]

    // Hinter der offenen Schüssel versteckt sich der zweite Sender.
    let private aerial = mesh (fun b ->
        let p i r z =
            let a = float i*Math.PI/12.
            v (r*cos a) (r*sin a) z
        for i in 0..23 do
            let a,c = p i 106. 44.,p (i+1) 106. 44.
            let d,e = p i 38. 0.,p (i+1) 38. 0.
            let panel = if i%3=0 then blue else steel
            for face in [-1.;1.] do
                let inside = v 0. 0. (500.*face)
                b.TriangleOutward(a,c,d,inside,panel)
                b.TriangleOutward(c,e,d,inside,panel)
            beam b a c 3. ivory
            beam b a d 1.8 silver
            if i%6=0 then beam b a (v 0. 0. 113.) 2.5 dark
        tube b (v 0. 0. -95.) (v 0. 0. 12.) 32. 16 dark
        for z in [-86.;-62.;-38.] do tube b (v 0. 0. z) (v 0. 0. (z+8.)) 39. 16 blue
        for s in sides do
            box b (s*130.) 0. -60. 99. 3. 28. blue
            for i in 1..8 do box b (s*(32.+float i*24.)) 0. -60. 1.5 4. 29. silver
            box b (s*132.) 0. -60. 101. 4. 2. ivory
        tube b (v 0. 0. 100.) (v 0. 0. 127.) 11. 10 yellow)
    let private feed = v 0. 0. 131.
    let transmitter =
        site "Fremdsender" "Den Doppelpuls an der Spitze aufzeichnen"
            (v -1900. 1550. -2220.) 260.
            [|part aerial once
                [|yield block 0. 0. -47. 31. 31. 49.
                  yield block 0. 0. -60. 230. 4. 28.
                  yield block 0. 0. 114. 11. 11. 14.
                  for i in 0..11 do
                      let a = float i*Math.PI/6.
                      yield CivilStations.OrientedBlock(v (71.*cos a) (71.*sin a) 22.,v 42. 28. 4.,
                          Quat.fromAxisAngle Vec3.unitZ a * Quat.fromAxisAngle Vec3.up -0.575)|]|]
            [|feed|]
    let receiver = transmitter.Position + feed

    // Zwei gleich breite Gassen. Leuchten 0/1 gehören zum echten Lotsenfeuer.
    let laneOffset = 150.
    let private pylon = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-139.,4.;-74.,17.;-31.,24.;31.,24.;74.,17.;139.,4.|] ivory
        drum b 0. 0. -33. 33. 26. blue
        for s in sides do
            drum b 0. 0. (s*68.-8.) (s*68.+8.) 23. blue
            drum b 0. 0. (s*36.-3.) (s*36.+3.) 25. silver
            for z in [-25.;25.] do box b 0. (s*17.) z 7. 3. 2. ivory)
    let fork =
        let towers = [|for s in sides do for edge in sides -> frame (v (s*laneOffset+edge*111.) 0. 0.) 0.|]
        site "Lotsengabel" "Zwischen den Baken im Einzeltakt durchfliegen"
            (v 150. -530. 3950.) 310.
            [|part pylon towers [|block 0. 0. 0. 21. 76. 21.;block 0. 0. 0. 10. 136. 10.|]|]
            [|for t in towers -> t.Offset + v 0. 142. 0.|]
    let pilotage = [|lighthouse;transmitter;fork|]
