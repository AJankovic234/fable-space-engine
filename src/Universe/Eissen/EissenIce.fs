namespace SpaceEngine

open System

/// Eisformationen und Außenstationen im Kühlkreis Raureif.
[<RequireQualifiedAccess>]
module EissenIce =
    let private v x y z = Vec3(x,y,z)
    let private tau = Math.PI*2.
    let private polar a r y = v (r*cos a) y (r*sin a)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private frame = CivilStations.frame
    let private block = CivilStations.block
    let private once = CivilStations.once
    let private drum = CivilStations.cylinder
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d c = b.Box(v x y z,v w h d,c)
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name;Role=role;Position=position;Rotation=Quat.identity;Radius=radius;Parts=parts;Lamps=lamps }
    let private ink = MeshColor.rgb 0.021 0.047 0.072
    let private teal = MeshColor.rgb 0.03 0.26 0.33
    let private frost = MeshColor.rgb 0.78 0.92 0.96
    let private nickel = MeshColor.metal 0.58 0.69 0.73
    let private brass = MeshColor.metal 0.68 0.31 0.08
    let private yellow = MeshColor.rgb 0.98 0.42 0.03
    let private warm = MeshColor.glow 1. 0.58 0.14 0.94
    let private cyan = MeshColor.glow 0.04 0.9 1. 0.95
    let private rime = MeshColor.rgb 0.34 0.67 0.79
    let private blue = MeshColor.rgb 0.024 0.18 0.32
    let private vein = MeshColor.glow 0.06 0.57 0.77 0.52

    // Ein senkrechter, vollständig offener Schacht. Die Innenwand ist aus
    // denselben geschlossenen Lagen wie die beiden zerklüfteten Ränder gebaut.
    let private bore = mesh (fun b ->
        let rng = Rng(2461)
        let strata =
            [| 164.,-153.,blue; 140.,-91.,rime; 138.,-20.,vein; 138.,-13.,blue
               140.,72.,rime; 166.,150.,frost; 251.,182.,rime; 372.,124.,frost
               415.,53.,rime; 431.,22.,blue; 431.,12.,rime; 397.,-56.,blue
               354.,-149.,rime; 240.,-190.,blue |]
        let n = 52
        let points =
            Array.init n (fun i ->
                let a = tau*(float i+rng.Range(-0.2,0.2))/float n
                let h = rng.Range(0.65,1.15)
                let w = rng.Range(0.82,1.09)
                strata |> Array.map (fun (r,y,_) ->
                    polar a (r*(if r<180. then rng.Range(0.96,1.05) else w)) (y*h)))
        for i in 0..n-1 do
            let p,q = points.[i],points.[(i+1)%n]
            let inside = polar (tau*(float i+0.5)/float n) 235. 0.
            for j in 0..strata.Length-1 do
                let k = (j+1)%strata.Length
                let _,_,paint = strata.[j]
                b.TriangleOutward(p.[j],q.[j],p.[k],inside,paint)
                b.TriangleOutward(q.[j],q.[k],p.[k],inside,(if j=6 && i%4=0 then frost else paint))
        for i in 0..7 do
            let p = polar (tau*float i/8.) 131. 0.
            tube b (p-Vec3.up*169.) (p+Vec3.up*169.) 5. 8 ink
            for j in -3..3 do
                let at h = p+Vec3.up*(float j*48.+h)
                tube b (at -16.) (at 16.) 5.5 8 cyan
                tube b (at 16.) (at 21.) 9. 8 yellow)
    let shaft =
        let slices =
            [| for i in 0..23 do
                   let a = tau*float i/24.
                   let rot = Quat.fromAxisAngle Vec3.up -a
                   yield CivilStations.OrientedBlock(polar a 249. 0.,v 115. 96. 42.,rot)
                   yield CivilStations.OrientedBlock(polar a 241. 0.,v 68. 142. 34.,rot)
                   if i%3=0 then yield CivilStations.OrientedBlock(polar a 131. 0.,v 7. 168. 7.,rot) |]
        site "Polarschacht" "Senkrecht zwischen den türkisfarbenen Leisten hindurchfliegen"
            (v -180. -1290. -5030.) 510. [|part bore once slices|]
            [|for i in 0..3 do for s in sides -> polar (float i*tau/4.) 131. (172.*s)|]

    // Die Magnetwarte misst den Vorbeiflug in der Ebene ihres Äquators.
    let private instrument = mesh (fun b ->
        CivilStations.tower b 0. 0. [|-205.,8.;-125.,22.;-84.,46.;-34.,34.;-24.,83.
                                      24.,83.;34.,34.;84.,46.;125.,22.;205.,8.|] frost
        for s in sides do
            for y,r,h,c in [32.,52.,8.,ink;72.,50.,15.,teal;90.,42.,4.,brass;127.,24.,9.,yellow] do
                drum b 0. 0. (s*y-h) (s*y+h) r c
            for i in 0..7 do
                let a = tau*float i/8.
                beam b (polar a 76. (20.*s)) (polar a 22. (125.*s)) 2.4 nickel
        for i in 0..35 do
            let a = tau*float i/36.
            let arc r y width paint = beam b (polar a r y) (polar (a+tau/36.) r y) width paint
            arc 84. 0. 10. ink
            arc 94. 0. 2.5 (if i%3=0 then teal else warm)
            arc 204. 0. 6. teal
            for s in sides do arc 203. (s*5.) 1.5 cyan
            if i%3=0 then
                beam b (polar a 80. 0.) (polar a 208. 0.) 4. nickel
                IndustryMeshes.globe b (polar a 205. 0.) 9. yellow)
    let private coil = mesh (fun b ->
        for i in 0..39 do
            let p j r = polar (tau*float j/40.) r 0.
            for r in [111.;126.;141.] do beam b (p i r) (p (i+1) r) 3. brass
            if i%5=0 then beam b (p i 108.) (p i 145.) 5. frost)
    let observatory =
        let rings = [|for s in sides -> frame (v 0. (s*71.) 0.) 0.|]
        let arcs r w h =
            Array.init 24 (fun i ->
                let a = tau*float i/24.
                CivilStations.OrientedBlock(polar a r 0.,v w h (r*0.136),Quat.fromAxisAngle Vec3.up -a))
        let core =
            [|yield CivilStations.Ball(Vec3.zero,80.)
              yield block 0. 0. 0. 30. 137. 30.
              yield block 0. 0. 0. 9. 202. 9.
              yield! arcs 204. 8. 8.
              for i in 0..5 do
                  yield CivilStations.OrientedBlock(Vec3.zero,v 205. 4. 4.,Quat.fromAxisAngle Vec3.up (Math.PI*float i/6.))|]
        site "Magnetwarte" "Auf Höhe des Leuchtrings einen Halbkreis fliegen"
            (v -4350. 1300. 360.) 240.
            [|part instrument once core; {part coil rings (arcs 126. 18. 4.) with Motion=CivilStations.Spin 0.24}|]
            [|for i in 0..11 -> polar (tau*float i/12.) 207. 10.|]

    // Die Scholle reicht bis unter den Rumpf des Eisernters. Auf der
    // Hafenseite ragt die gelbe Notkupplung aus dem vereisten Bug.
    let private harvester = mesh (fun b ->
        let rib z w low high = ProceduralMeshes.hullSection 0. z w low high
        b.Loft([|rib -182. 32. -11. 29.;rib -120. 55. -34. 50.;rib 95. 64. -38. 36.
                 rib 155. 44. -33. 28.;rib 171. 38. -19. 17.|],true,true,teal)
        for j in -3..3 do
            let z = float j*31.
            box b 0. 29. z 65. 20. 13. frost
            box b 0. 50. z 47. 2. 6. rime
        box b 0. 65. 74. 42. 16. 31. ink
        box b 0. 82. 74. 45. 4. 34. yellow
        for i in -4..4 do box b (float i*9.) 69. 105. 3. 4. 1. warm
        for s in sides do
            let x = s*88.
            box b x 14. 0. 38. 10. 57. nickel
            tube b (v x 12. -106.) (v x 12. 151.) 22. 12 yellow
            for j in 0..6 do
                let z = 135.-35.*float j
                tube b (v x 12. z) (v x 12. (z+8.)) 25. 12 ink
            tube b (v x 12. 151.) (v x 12. 197.) 17. 12 nickel
            for j in 0..5 do
                let a = float j*tau/6.
                beam b (v (x+16.*cos a) (12.+16.*sin a) 180.) (v x 12. 223.) 3. frost
        tube b (v 0. 0. 169.) (v 0. 0. 185.) 18. 12 yellow
        tube b (v 0. 0. 185.) (v 0. 0. 188.) 11. 12 ink)
    let kaja =
        site "Eisernter Kaja" "Den Notanschluss am Bug mit dem Scanner im Blick halten"
            (v 2670. -1560. 2710.) 355.
            [|part (EissenSites.glacier 271 218. 91. 246.) [|frame (v 0. -89. -22.) 0.|]
                  [|block 0. -10. 0. 143. 62. 154.;block 0. -10. 0. 76. 52. 213.|]
              part harvester once
                  [|yield block 0. 10. -6. 54. 39. 145.
                    yield block 0. 0. 153. 36. 21. 17.
                    yield block 0. 1. 178. 14. 14. 9.
                    yield block 0. 66. 74. 44. 20. 32.
                    for s in sides do yield block (s*88.) 12. 51. 21. 21. 157.|]|]
            [|v 0. 0. 191.;v 0. 90. 74.|]
    let socket = kaja.Position+kaja.Lamps.[0]

    // Facettierte Eisnadeln, deren Köpfe nacheinander das Licht vom Kollektor brechen.
    let private needle height = mesh (fun b ->
        let ring r y = Array.init 6 (fun i -> polar (tau*float i/6.) r y)
        let low,high = ring 66. -46.,ring 46. (height-71.)
        let tip = v 0. height 0.
        for i in 0..5 do
            let j = (i+1)%6
            let paint = [|rime;blue;frost;teal;blue;rime|].[i]
            b.TriangleOutward(low.[i],low.[j],high.[j],Vec3.zero,paint)
            b.TriangleOutward(high.[i],low.[i],high.[j],Vec3.zero,(if i%2=0 then rime else blue))
            b.TriangleOutward(high.[i],high.[j],tip,Vec3.zero,(if i%2=0 then vein else frost))
            beam b low.[i] high.[i] 1.6 vein
            beam b high.[i] tip 1.2 frost
        drum b 0. 0. 1. 8. 65. nickel
        drum b 0. 0. 8. 11. 66. yellow)
    let private heights = [|142.;232.;169.|]
    let private foot i = v (float (i-1)*180.) -21. (if i=1 then -44. else 36.)
    let prisms =
        let baseIce = part (EissenSites.glacier 481 325. 74. 148.) [|frame (v 0. -85. 0.) 0.|]
                          [|block 0. 0. 0. 229. 51. 87.;block 0. 0. 0. 292. 37. 54.|]
        site "Prismenfeld" "Die Spitze mit dem goldenen Reflex anpeilen"
            (v 210. 3110. -1980.) 390.
            [|yield baseIce
              for i in 0..2 do
                  let h = heights.[i]
                  yield part (needle h) [|frame (foot i) (float i*0.37)|]
                      [|block 0. (h*0.5-40.) 0. 43. (h*0.5-13.) 43.;block 0. (h-33.) 0. 19. 26. 19.|]|]
            (heights |> Array.mapi (fun i h -> foot i + Vec3.up*(h+4.)))
    let tips = prisms.Lamps |> Array.map (fun p -> prisms.Position+p)
    let all = [|shaft;observatory;kaja;prisms|]
