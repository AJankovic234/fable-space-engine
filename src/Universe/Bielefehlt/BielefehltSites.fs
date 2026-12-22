namespace SpaceEngine

open System

/// Anlagen entlang der freien Spur. Bei den Messrahmen werden Bauwerk, Licht
/// und Durchflug aus denselben Mittelpunkten berechnet.
[<RequireQualifiedAccess>]
module BielefehltSites =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private drum = CivilStations.cylinder
    let private box (b:MeshBuilder) x y z w h d c = b.Box(v x y z,v w h d,c)
    let private radial a r z = v (r*cos a) (r*sin a) z
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }
    let private ink = MeshColor.rgb 0.023 0.04 0.081
    let private teal = MeshColor.rgb 0.015 0.27 0.32
    let private enamel = MeshColor.rgb 0.81 0.85 0.78
    let private steel = MeshColor.metal 0.26 0.34 0.41
    let private brass = MeshColor.metal 0.84 0.47 0.13
    let private silver = MeshColor.metal 0.61 0.74 0.78
    let private glass = MeshColor.metal 0.085 0.16 0.38
    let private orange = MeshColor.rgb 0.96 0.31 0.04
    let private amber = MeshColor.glow 1. 0.55 0.12 0.94
    let private ice = MeshColor.glow 0.52 0.88 1. 0.9
    let private cyan = MeshColor.glow 0.04 0.93 1. 0.9

    // Drei versetzte Rauten. Der helle Innenrand folgt der freien Flugöffnung.
    let private hoop = mesh (fun b ->
        for i in 0..3 do
            let a = Math.PI*float i/2.
            let p r z = radial a r z
            let q r z = radial (a+Math.PI/2.) r z
            for z in [-11.;11.] do
                beam b (p 178. z) (q 178. z) 9. teal
                beam b (p 152. z) (q 152. z) 4. enamel
                for j in 1..6 do
                    let t = float j/7.
                    let pt r k = Vec3.lerp (p r z) (q r z) k
                    beam b (pt 178. t) (pt 152. t) 3. brass
                    beam b (pt 149. (t-0.045)) (pt 149. (t+0.045)) 2.2 cyan
            tube b (p 171. -26.) (p 171. 26.) 20. 8 ink
            tube b (p 171. -19.) (p 171. 19.) 23. 8 silver
            for s in sides do
                tube b (p 171. (26.*s)) (p 171. (28.*s)) 13. 8 brass)
    let private hoopSolids =
        [| for i in 0..3 do
               let a = (float i+0.5)*Math.PI/2.
               yield CivilStations.OrientedBlock(radial a 117. 0.,v 16. 118. 17.,Quat.fromAxisAngle Vec3.unitZ a)
               yield CivilStations.Ball(radial (Math.PI*float i/2.) 171. 0.,25.) |]
    let private offsets = [|v -66. 0. -330.;v 82. 28. 0.;v -66. 0. 330.|]
    let relay =
        site "Nebelstaffel" "Alle drei Messrahmen in einem Zug durchfliegen"
            (v -820. -1420. -4490.) 455.
            [|part hoop (offsets |> Array.map (fun p -> frame p 0.)) hoopSolids|]
            [|for p in offsets do for s in sides -> p + v 0. (s*171.) 30.|]
    let gates = offsets |> Array.map (fun p -> relay.Position+p)

    // Beide Kassen haben dasselbe Gehäuse der Wacht. Die Kennung wechselt
    // zwischen den beiden Köpfen, ohne dass das Bauwerk seine Lage ändert.
    let private counter = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-114.,16.;-73.,47.;-35.,59.;32.,59.;53.,43.;70.,27.|] teal
        for y,h,r,c in [-74.,10.,51.,brass;-51.,13.,57.,ink;-36.,8.,61.,enamel
                        17.,7.,61.,brass;25.,11.,61.,enamel;47.,11.,46.,steel;69.,12.,31.,brass] do
            drum b 0. 0. y (y+h) r c
        for j in 0..15 do
            let a = float j*tau/16.
            let p r y = v (r*cos a) y (r*sin a)
            beam b (p 60. -27.) (p 60. 18.) 2.6 silver
            if j%2=0 then beam b (p 60. -19.) (p 60. 10.) 1.4 amber
            beam b (p 48. -67.) (p 22. -111.) 3. brass
        drum b 0. 0. 80. 133. 19. ink
        for y in [86.;97.;108.;119.] do drum b 0. 0. y (y+4.) 24. silver
        drum b 0. 0. 132. 141. 31. enamel
        drum b 0. 0. 141. 152. 11. brass)
    let private truss = mesh (fun b ->
        for s in sides do
            box b 0. -37. (s*18.) 178. 5. 5. steel
            box b 0. -72. (s*18.) 178. 4. 4. enamel
            for j in -5..4 do
                let x = float j*30.
                let y = if j%2=0 then -37. else -72.
                beam b (v x y (s*18.)) (v (x+30.) (-109.-y) (s*18.)) 2.6 brass
        box b 0. -52. 0. 40. 34. 34. ink
        for i in -3..3 do box b (float i*10.) -52. 0. 3. 36. 36. teal)
    let customs =
        site "Spiegelzoll" "Den Kopf mit dem roten Doppelblitz auslesen"
            (v -3730. 1320. 1350.) 290.
            [|part counter [|for s in sides -> frame (v (s*188.) 0. 0.) 0.|]
                  [|block 0. -13. 0. 50. 65. 50.;block 0. -93. 0. 22. 20. 22.;block 0. 99. 0. 22. 48. 22.|]
              part truss once [|block 0. -55. 0. 157. 21. 21.;block 0. -52. 0. 40. 36. 36.|]|]
            [|for s in sides -> v (s*188.) 158. 0.|]
    let heads = customs.Lamps |> Array.map (fun p -> customs.Position+p)

    // Die Fähre treibt mit einem dunklen Triebwerk. Der Notanschluss liegt
    // zwischen den Düsen am Heck und bleibt von hinten frei zugänglich.
    let private hull = mesh (fun b ->
        let rib z w low high = ProceduralMeshes.hullSection 0. z w low high
        b.Loft([|rib -226. 28. -6. 15.;rib -182. 52. -32. 35.;rib -110. 68. -44. 44.
                 rib 101. 68. -44. 44.;rib 168. 51. -33. 32.;rib 180. 39. -24. 24.|],true,true,enamel)
        box b 0. -36. 0. 46. 16. 128. teal
        box b 0. 50. -42. 33. 13. 65. ink
        box b 0. 65. -42. 35. 3. 68. teal
        for s in sides do
            box b (s*67.) -15. 0. 3. 8. 109. teal
            for j in -10..10 do
                let z = float j*10.
                box b (s*68.) 8. z 1.6 4. 4. (if j>5 && s>0. then ink else amber)
                if j%3=0 then box b (s*69.) -13. z 2. 14. 1.5 steel
            for j in -5..5 do box b (s*34.) 53. (float j*11.-42.) 1. 4. 4. ice
            box b (s*75.) -16. 97. 37. 13. 56. steel
            let axis z = v (s*101.) -14. z
            tube b (axis 31.) (axis 173.) 30. 16 teal
            for z in [38.;67.;134.;156.] do tube b (axis z) (axis (z+8.)) 32. 16 silver
            tube b (axis 173.) (axis 200.) 24. 16 ink
            tube b (axis 199.) (axis 201.) 17. 16 (if s>0. then steel else ice)
        for j in 0..4 do
            let z = 36.+float j*12.
            box b 0. 44. z 44. 4. 4. steel
        box b 0. 0. 182. 26. 19. 6. orange
        box b 0. 0. 189. 17. 13. 2. ink
        for x in [-12.;12.] do box b x 0. 192. 2. 10. 1. amber)
    let ferry =
        site "Pendelfähre Lotte" "Am Heck vier Sekunden lang den Notfunk halten"
            (v 2210. -1650. -2890.) 265.
            [|part hull once
                [|yield block 0. 0. -3. 67. 41. 111.
                  yield block 0. 0. -152. 49. 28. 42.
                  yield block 0. 0. -206. 30. 15. 20.
                  yield block 0. 0. 143. 49. 29. 36.
                  yield block 0. 0. 182. 25. 19. 9.
                  yield block 0. 53. -42. 34. 14. 66.
                  for s in sides do yield block (s*101.) -14. 115. 28. 28. 83.|]|]
            [|v 0. 0. 196.;v 0. 70. -90.|]
    let socket = ferry.Position + ferry.Lamps.[0]

    // Zwei Blenden im Abstand von 195 m bilden eine optische Achse. Nur wer
    // beide im Blick hat, sieht die kleine Messfläche im Grund des Teleskops.
    let private iris = mesh (fun b ->
        for i in 0..23 do
            let a = float i*tau/24.
            let link r z w c = beam b (radial a r z) (radial (a+tau/24.) r z) w c
            link 102. 0. 10. teal
            link 82. 0. 5. brass
            link 76. 2. 2. cyan
            beam b (radial a 82. 0.) (radial a 116. 0.) 4. silver)
    let private lensCase = mesh (fun b ->
        tube b (v 0. 0. -159.) (v 0. 0. -106.) 112. 24 ink
        tube b (v 0. 0. -106.) (v 0. 0. -99.) 76. 24 glass
        tube b (v 0. 0. -98.) (v 0. 0. -92.) 14. 12 ice
        for i in 0..5 do
            let a = float i*tau/6.
            beam b (radial a 106. -146.) (radial a 106. 136.) 6. silver
            for s in sides do
                let p = radial (a+s*0.28) 205. -56.
                beam b (radial a 95. -148.) p 7. brass
                beam b p (radial a 107. 16.) 4. steel
                let q = radial (a+s*0.28) 241. -35.
                beam b p q 12. enamel
            for j in 0..5 do
                let r = 148.+float j*16.
                let p k = radial (a+k) r (-95.+float j*10.)
                beam b (p -0.29) (p 0.29) 9. (if j%2=0 then glass else teal))
    let eye =
        let edges =
            [|for i in 0..11 do
                  let a = float i*tau/12.
                  yield CivilStations.OrientedBlock(radial a 95. 0.,v 20. 28. 9.,Quat.fromAxisAngle Vec3.unitZ a)|]
        site "Nebelauge" "Durch beide Blenden auf die Linse zielen"
            (v 650. 2520. -3190.) 280.
            [|part iris [|frame (v 0. 0. -60.) 0.;frame (v 0. 0. 135.) 0.|] edges
              part lensCase once
                [|yield block 0. 0. -128. 87. 87. 31.
                  for i in 0..5 do
                      let a = float i*tau/6.
                      let rot = Quat.fromAxisAngle Vec3.unitZ a
                      yield CivilStations.OrientedBlock(radial a 106. -6.,v 6. 6. 142.,rot)
                      yield CivilStations.OrientedBlock(radial a 186. -69.,v 55. 52. 13.,rot*Quat.fromAxisAngle Vec3.up -0.55)|]|]
            [|v 0. 0. -87.;v 0. 115. 136.;v 0. -115. 136.|]
    let lens = eye.Position + eye.Lamps.[0]
    let all = [|relay;customs;ferry;eye|]
