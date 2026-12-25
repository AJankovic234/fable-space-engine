namespace SpaceEngine

open System

/// Rettungsdienst und Prüfanlagen am Wracksaum. +Z zeigt aus der Aufnahmebucht.
[<RequireQualifiedAccess>]
module DortmondSites =
    let private v x y z = Vec3(x,y,z)
    let private tau = 2.*Math.PI
    let private sides = [|-1.;1.|]
    let private spoke a r z = v (r*cos a) (r*sin a) z
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }
    let private dark = MeshColor.rgb 0.036 0.052 0.073
    let private steel = MeshColor.metal 0.24 0.30 0.36
    let private nickel = MeshColor.metal 0.62 0.68 0.69
    let private enamel = MeshColor.rgb 0.86 0.84 0.75
    let private red = MeshColor.rgb 0.69 0.033 0.02
    let private rust = MeshColor.rgb 0.36 0.085 0.037
    let private yellow = MeshColor.rgb 0.97 0.42 0.032
    let private cells = MeshColor.metal 0.04 0.10 0.21
    let private warm = MeshColor.glow 1. 0.52 0.14 0.9
    let private cold = MeshColor.glow 0.53 0.86 1. 0.89
    let private cyan = MeshColor.glow 0.025 0.88 1. 0.97

    // Rettungsboot mit aufgesprengter Verkleidung, ausgefahrenen Solarflächen
    // und zwölf beleuchteten Bullaugen. Die Blitzleuchte sitzt auf dem Bug.
    let private launch = mesh (fun b ->
        for z1,z2,r,c in [-49.,-39.,24.,dark;-39.,29.,29.,enamel;29.,40.,26.,yellow
                          40.,47.,21.,dark;47.,52.,13.,enamel;52.,55.,5.,steel] do
            tube b (v 0. 0. z1) (v 0. 0. z2) r 24 c
        for z in [-36.;17.] do
            tube b (v 0. 0. z) (v 0. 0. (z+9.)) 32. 24 red
            tube b (v 0. 0. z) (v 0. 0. (z+2.)) 33. 24 nickel
        for i in 0..11 do
            let a = tau*float i/12.
            tube b (spoke a 27. 6.) (spoke a 31. 6.) 4.7 8 dark
            tube b (spoke a 31. 6.) (spoke a 31.5 6.) 3.2 8 warm
            beam b (spoke a 29. -25.) (spoke a 29. -3.) 1.4 steel
        for s in sides do
            box b (s*70.) 0. -16. 43. 2. 2. steel
            for j in 0..3 do
                let x = s*(46.+18.*float j)
                box b x 0. -16. 8.6 1.3 24. cells
                for z in [-40.;-28.;-4.;8.] do box b x 0. z 8.5 1.5 0.44 nickel
            for k in sides do
                let a = v (s*14.) (k*14.) -44.
                tube b a (a-Vec3.unitZ*14.) 6. 10 steel
                tube b (a-Vec3.unitZ*14.) (a-Vec3.unitZ*16.) 4.5 10 dark)
    let lifeboat =
        site "Westwind · Rettungsboot 3" "An den weißen Blitz heranfliegen und die Kennung bestätigen"
            (v -780. -1840. 1580.) 130.
            [|part launch once [|block 0. 0. -4. 25. 25. 47.;block 0. 0. -16. 109. 2. 24.
                                 block 0. 0. -50. 18. 18. 9.;block 0. 0. 47. 14. 14. 6.|]|]
            [|v 0. 0. 58.;v 0. 32. 0.;v 0. -32. 0.|]

    // Zwei Sanitätstrakte, verbunden durch eine Brücke über der Anflugachse.
    let private ward = mesh (fun b ->
        let section z w h = ProceduralMeshes.hullSection 0. z w (-h) h
        b.Loft([|section -203. 25. 21.;section -152. 44. 44.;section 135. 44. 44.
                 section 182. 34. 34.;section 199. 26. 20.|],true,true,enamel)
        for z in [-125.;-60.;5.;70.;130.] do
            box b 0. 0. z 45. 45. 3. steel
            box b 0. 0. (z+4.) 45. 45. 1. red
        for s in sides do
            for j in 0..26 do
                let z = -139.+float j*10.
                for y in [-12.;4.;20.] do
                    box b (s*44.) y z 1. 2. 3.6 (if (j+int y)%7=0 then dark else warm)
            box b (s*45.) -25. -7. 1.5 2. 138. cyan
            tube b (v (s*22.) -38. -156.) (v (s*22.) -38. 149.) 9. 12 steel
        box b 0. 0. 200. 23. 17. 2. enamel
        IndustryMeshes.aidSign b (v 0. 0. 202.1) Vec3.unitX Vec3.up Vec3.unitZ 16.
        for z in [-94.;-27.;40.;101.] do
            box b 0. 50. z 30. 7. 23. nickel
            for x in [-18.;0.;18.] do
                tube b (v x 57. (z-21.)) (v x 57. (z+21.)) 7. 10 enamel)
    let private bridge = mesh (fun b ->
        box b 0. 103. 0. 155. 15. 42. steel
        box b 0. 125. 0. 76. 14. 38. enamel
        for s in sides do
            box b (s*128.) 70. 0. 21. 34. 34. red
            box b 0. 122. (s*39.) 69. 5. 2. cold
            for j in -5..5 do box b (float j*12.) 122. (s*41.) 1. 6. 1. dark
            for z in [-32.;32.] do
                beam b (v (s*128.) 48. z) (v (s*56.) 94. z) 5. nickel
            tube b (v (s*64.) 139. 0.) (v (s*64.) 195. 0.) 2. 8 nickel)
    let tender =
        site "Sanitätsfähre Mathilde" "Zwischen den Krankenstationen in der Bucht anhalten"
            (v 1850. 1480. -2340.) 293.
            [|part ward [|for s in sides -> frame (v (s*132.) 0. 0.) 0.|]
                [|block 0. 0. 0. 44. 44. 147.;block 0. 0. 0. 29. 27. 198.;block 0. 51. 0. 29. 13. 120.|]
              part bridge once [|block 0. 103. 0. 155. 15. 42.;block 0. 126. 0. 76. 14. 39.
                                 block -128. 70. 0. 21. 34. 34.;block 128. 70. 0. 21. 34. 34.|]|]
            [|for x in [-83.;83.] do for z in [-130.;130.] -> v x -25. z|]

    // Das orange Speichermodul steckt zwischen drei Greifarmen. Der Lesekopf
    // bleibt beim Schwenken der seitlichen Fächer an derselben Stelle.
    let private hub = mesh (fun b ->
        tube b (v 0. 0. -99.) (v 0. 0. 18.) 44. 12 steel
        for z in [-85.;-63.;-41.;-19.;3.] do
            tube b (v 0. 0. z) (v 0. 0. (z+8.)) 51. 12 dark
        for i in 0..2 do
            let a = tau*float i/3.+Math.PI/2.
            let elbow = spoke a 122. 24.
            for delta in [-0.28;0.28] do
                beam b (spoke (a+delta) 39. -70.) elbow 7. nickel
                tube b (spoke a 42. -8.) (spoke (a+delta) 94. 12.) 5. 8 rust
            tube b elbow (spoke a 57. 104.) 10. 10 yellow
            beam b (spoke a 57. 104.) (spoke a 22. 100.) 8. steel
            IndustryMeshes.globe b elbow 15. dark
        box b 0. 0. 100. 24. 25. 32. yellow
        for z in [80.;118.] do box b 0. 0. z 26. 27. 4. dark
        box b 0. 0. 134. 16. 13. 2. warm)
    let private fins = mesh (fun b ->
        for i in 0..2 do
            let a = tau*float i/3.
            beam b (spoke a 36. 0.) (spoke a 205. 0.) 5. steel
            for j in 0..5 do
                let r = 83.+float j*21.
                beam b (spoke (a-0.23) r 0.) (spoke (a+0.23) r 0.) 7. nickel)
    let recorder =
        let radiator = part fins [|frame (v 0. 0. -63.) 0.|]
                          [|for i in 0..2 do
                                let a = tau*float i/3.
                                yield CivilStations.OrientedBlock(spoke a 132. 0., v 73. 30. 6., Quat.fromAxisAngle Vec3.unitZ a)|]
        site "Flugschreiberlabor" "Den orangefarbenen Speicher anpeilen"
            (v -2140. 1120. -3150.) 235.
            [|part hub once [|yield block 0. 0. -40. 40. 40. 58.
                              yield block 0. 0. 100. 26. 27. 34.
                              for i in 0..2 do
                                  let a = tau*float i/3.+Math.PI/2.
                                  for j in 0..5 do
                                      let t = float j/5.
                                      yield CivilStations.Ball(spoke a (121.-77.*t) (23.+80.*t),14.)|]
              {radiator with Motion=CivilStations.Roll 0.16}|]
            [|v 0. 0. 139.|]
    let reader = recorder.Position + recorder.Lamps.[0]

    // Die Lauflichter führen zum Messpunkt vor der Innenseite der Waage.
    let sectors = 12
    let private slice = mesh (fun b ->
        let angle = Math.PI / float sectors
        let bar r z w c = beam b (spoke -angle r z) (spoke angle r z) w c
        for z in [-32.;32.] do
            bar 268. z 13. rust
            bar 235. z 6. nickel
            for j in -2..2 do
                let a = float j*angle*0.4
                beam b (spoke a 225. z) (spoke a 272. z) 4. steel
        box b 250. 0. 0. 18. 41. 32. dark
        box b 260. 0. 0. 19. 28. 44. yellow
        for s in sides do
            box b 226. 0. (s*31.) 5. 27. 6. cold
            beam b (spoke (angle*s) 268. -33.) (spoke (angle*s) 268. 33.) 7. steel)
    let private azimuth i = tau*float i/float sectors
    let scale =
        let copies : CivilStations.Frame[] =
            Array.init sectors (fun i -> {Offset=Vec3.zero;Attitude=Quat.fromAxisAngle Vec3.unitZ (azimuth i)})
        site "Massenwaage Ost" "Die leuchtende Messstelle am Innenrand durchfliegen"
            (v 3700. 320. -3290.) 305.
            [|part slice copies [|block 249. 0. 0. 30. 69. 42.|]|]
            (Array.init sectors (fun i -> spoke (azimuth i) 208. 0.))
    let weighingPoint i = scale.Position + spoke (azimuth i) 147. 0.
    let all = [|lifeboat;tender;recorder;scale|]
