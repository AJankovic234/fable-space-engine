namespace SpaceEngine

open System

/// Vom Abwurf an der Westwind bis zur Übergabe an die Schlepper.
[<RequireQualifiedAccess>]
module DortmondTransfer =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Rotation=Quat.identity
          Radius=radius; Parts=parts; Lamps=lamps }
    let private dark = MeshColor.rgb 0.032 0.047 0.067
    let private steel = MeshColor.metal 0.24 0.31 0.37
    let private silver = MeshColor.metal 0.62 0.67 0.7
    let private ivory = MeshColor.rgb 0.87 0.81 0.68
    let private rust = MeshColor.rgb 0.39 0.076 0.026
    let private orange = MeshColor.rgb 0.98 0.26 0.026
    let private amber = MeshColor.glow 1. 0.54 0.12 0.94
    let private ice = MeshColor.glow 0.42 0.88 1. 0.91
    let private cyan = MeshColor.glow 0.02 0.86 1. 0.97

    // Zwei Schubgondeln umfassen eine offene, nach +Z zeigende Aufnahme.
    let private engine = mesh (fun b ->
        let section z w h = ProceduralMeshes.hullSection 0. z w (-h) h
        b.Loft([|section -162. 33. 35.; section -123. 42. 46.; section -36. 42. 46.
                 section 8. 25. 25.; section 137. 23. 22.|],true,true,orange)
        for z in [-115.;-56.] do
            box b 0. 0. z 43. 47. 6. dark
            box b 0. 0. (z+5.) 44. 48. 1.8 silver
        for a,bz,r,c in [-196.,-181.,33.,steel;-181.,-159.,28.,dark;-197.,-196.,27.,ice
                         132.,158.,14.,silver;158.,166.,34.,steel;166.,172.,31.,dark] do
            tube b (v 0. 0. a) (v 0. 0. bz) r 16 c
        for s in sides do
            tube b (v (s*27.) 0. -48.) (v (s*27.) 0. 126.) 6. 10 steel
            for i in 0..5 do
                box b (s*42.) 0. (-103.+float i*8.) 1.5 24. 2. steel
        for i in 0..3 do
            let z = 18.+float i*32.
            box b 0. 0. z 28. 27. 4. dark
            box b 0. 0. (z+4.) 28.5 27.5 1.6 ivory
            box b 0. 27. z 13. 1. 2. ice)
    let private wheelhouse = mesh (fun b ->
        box b 0. 0. -84. 106. 26. 44. steel
        box b 0. 0. -41. 54. 30. 5. rust
        for s in sides do
            for y in [-22.;22.] do
                beam b (v (s*90.) y -10.) (v (s*38.) y -53.) 6. silver
            beam b (v (s*50.) 25. -84.) (v (s*26.) 66. -84.) 8. orange
            tube b (v (s*42.) 95. -92.) (v (s*42.) 128. -92.) 1.5 8 silver
            box b (s*42.) 130. -92. 2. 3. 2. amber
        box b 0. 62. -84. 47. 8. 25. orange
        box b 0. 80. -84. 54. 11. 29. dark
        box b 0. 95. -84. 58. 5. 33. ivory
        for i in -5..5 do box b (float i*9.5) 81. -54. 4. 6. 1. ice
        for z0,z1,r,c in [-37.,-31.,24.,dark;-31.,-28.,20.,amber;-28.,-25.,14.,steel] do
            tube b (v 0. 0. z0) (v 0. 0. z1) r 20 c)
    let tug =
        site "Schubboot »Alke«" "Zwischen den Schubarmen den gelben Kuppler prüfen"
            (v -1000. -3150. -3490.) 270.
            [|part engine (sides |> Array.map (fun s -> CivilStations.frame (v (s*110.) 0. 0.) 0.))
                  [|block 0. 0. -98. 41. 45. 62.;block 0. 0. -177. 30. 30. 19.
                    block 0. 0. 52. 32. 26. 90.;block 0. 0. 157. 30. 30. 15.|]
              part wheelhouse once
                  [|block 0. 0. -78. 86. 27. 42.;block 0. 0. -31. 22. 22. 6.
                    block 0. 76. -84. 55. 24. 30.;block 0. 40. -84. 43. 15. 10.|]|]
            [|v 0. 0. -24.;v -110. 0. 175.;v 110. 0. 175.|]

    // Der Einlauf ist türkis, am engeren Auslauf hängen gelbe Bremsbacken.
    let brakeGap = 168.
    let private magnet width color light = mesh (fun b ->
        for s in sides do
            let x = s*(width+31.)
            box b x 0. 0. 30. 133. 33. dark
            for i in -3..3 do
                let y = float i*33.
                box b x y 0. 34. 13. 36. color
                box b (s*(width-5.)) y 0. 3. 12. 29. light
                for z in [-37.;37.] do
                    box b x y z 24. 9. 1. steel
                    box b x y (z*1.04) 18. 3. 1. silver
            let y = s*133.
            box b 0. y 0. (width+64.) 15. 23. steel
            for z in [-25.;25.] do
                for i in -3..3 do
                    let x = float i*25.
                    box b x y z 10. 8. 3. color
                    box b x y (z*1.14) 7. 2. 1. light)
    let private rails = mesh (fun b ->
        for s in sides do
            for t in sides do
                let pt x z = v (s*x) (t*133.) z
                for x in [110.;160.] do
                    beam b (pt x -brakeGap) (pt x brakeGap) 6. steel
                for i in 0..7 do
                    let z = -brakeGap+42.*float i
                    let x = if i%2=0 then 110. else 160.
                    beam b (pt x z) (pt (270.-x) (z+42.)) 4. orange
                for z in [-76.;0.;76.] do
                    for y in [-1.;1.] do
                        beam b (pt 110. (z+16.*y)) (pt 133. (z-21.)) 3. amber)
    let brake =
        let gate z width color light =
            part (magnet width color light) [|CivilStations.frame (v 0. 0. z) 0.|]
                [|for s in sides do
                    yield block (s*(width+28.)) 0. 0. 36. 116. 36.
                    yield block 0. (s*133.) 0. (width+64.) 15. 24.|]
        site "Bremsstrecke West" "Am türkisfarbenen Einlauf beginnen, bis zum gelben Rahmen abbremsen"
            (v -4310. 640. -2850.) 350.
            [|gate brakeGap 116. ivory cyan;gate -brakeGap 92. orange amber
              part rails once [|for s in sides do
                                    for t in sides do yield block (s*135.) (t*133.) 0. 30. 6. brakeGap|]|]
            [|for z in [brakeGap;-brakeGap] do
                for s in sides do yield v 0. (s*110.) z|]

    // Gefaltete Reflektorschale mit drei optischen Sendern am Außenrand.
    let private radial a r z = v (r*cos a) (r*sin a) z
    let private petal = mesh (fun b ->
        let a = Math.PI/12.
        let panel r0 z0 r1 z1 c =
            let p = [|radial -a r0 z0;radial a r0 z0;radial a r1 z1;radial -a r1 z1|]
            b.PolygonOutward(p,v 0. 0. -180.,c)
            b.PolygonOutward(p,v 0. 0. 180.,rust)
        panel 24. -31. 103. -18. silver
        panel 103. -18. 157. 5. ivory
        panel 157. 5. 174. 18. orange
        beam b (radial a 22. -31.) (radial a 103. -18.) 2. steel
        beam b (radial a 103. -18.) (radial a 174. 18.) 2. steel
        beam b (radial -a 174. 18.) (radial a 174. 18.) 3. steel
        beam b (radial a 157. 5.) (v 0. 0. -85.) 2. dark)
    let private feed = mesh (fun b ->
        beam b (v 163. 0. 13.) (v 184. 0. 38.) 6. steel
        for z0,z1,r,c in [21.,33.,16.,dark;33.,61.,21.,orange;61.,67.,23.,steel;67.,69.,16.,dark] do
            tube b (v 184. 0. z0) (v 184. 0. z1) r 16 c)
    let private post = mesh (fun b ->
        for z0,z1,r,c in [-139.,-106.,27.,orange;-106.,-72.,38.,steel;-72.,-28.,28.,dark;
                         -28.,10.,23.,orange;10.,110.,5.,silver;110.,140.,13.,dark;140.,145.,11.,amber] do
            tube b (v 0. 0. z0) (v 0. 0. z1) r 18 c
        for i in 0..2 do
            beam b (radial (float i*2.*Math.PI/3.) 112. -14.) (v 0. 0. 115.) 2.5 steel)
    let beacon =
        let angle n i = Math.PI/2.+2.*Math.PI*float i/float n
        let copies n : CivilStations.Frame[] =
            Array.init n (fun i -> {Offset=Vec3.zero;Attitude=Quat.fromAxisAngle Vec3.unitZ (angle n i)})
        site "Abwurfboje 8" "Den hellsten der drei Sender am Schüsselrand ins Fadenkreuz nehmen"
            (v 3740. 2320. -460.) 235.
            [|part post once [|block 0. 0. -65. 28. 28. 74.;block 0. 0. 78. 8. 8. 68.|]
              part petal (copies 12) [|block 62. 0. -25. 41. 22. 9.;block 129. 0. -6. 27. 37. 13.
                                       block 164. 0. 12. 11. 44. 10.|]
              part feed (copies 3) [|block 184. 0. 45. 20. 20. 24.|]|]
            (Array.init 3 (fun i -> radial (angle 3 i) 184. 72.))

    let all = [|tug;brake;beacon|]
