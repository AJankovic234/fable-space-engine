namespace SpaceEngine

open System

/// Die Wohnzeilen hängen paarweise am Fahrstuhl. Die Messanlagen teilen
/// ihre lokalen Achsen mit den Durchflugprüfungen in ThetaRules.
[<RequireQualifiedAccess>]
module ThetaSites =
    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private box = CivilStations.block
    let private part = CivilStations.part
    let private beam = ProceduralMeshes.beam
    let private pipe = IndustryMeshes.tube
    let private iron = MeshColor.metal 0.21 0.245 0.31
    let private bronze = MeshColor.metal 0.67 0.30 0.12
    let private blue = MeshColor.rgb 0.095 0.122 0.25
    let private bone = MeshColor.rgb 0.71 0.69 0.58
    let private tar = MeshColor.rubber 0.045 0.054 0.084
    let private guide = MeshColor.glow 0.02 0.88 0.96 0.82
    let private warm = MeshColor.glow 1. 0.54 0.14 0.82
    let private sides = [|-1.;1.|]

    // Zwei Reihen Obstbäume unter einem verglasten Tonnengewölbe.
    let private roof j z =
        let a = Math.PI * float j / 12.
        v (13.*cos a) (45.+16.*sin a) z
    let private glass = mesh (fun b ->
        let tint = MeshColor.glass 0.036 0.255 0.38 0.13
        let inside = v 0. 44. 0.
        for i in 0..11 do
            let a,c,d,e = roof i -55.,roof (i+1) -55.,roof i 55.,roof (i+1) 55.
            b.TriangleOutward(a,c,d,inside,tint)
            b.TriangleOutward(c,d,e,inside,tint)
            b.TriangleOutward(a,c,v 0. 45. -55.,inside,tint)
            b.TriangleOutward(d,e,v 0. 45. 55.,inside,tint))

    // Abgetreppter Querschnitt mit vorgelagerten Balkonen und Lichtschächten.
    let private block = mesh (fun b ->
        let hull z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        b.Loft([|hull -83. 13. -11. 10.; hull -68. 29. -18. 12.
                 hull 66. 29. -18. 12.; hull 83. 14. -9. 9.|],true,true,blue)
        for i in 0..4 do
            let y = 12. + float i * 7.
            let w = 27. - float i * 2.8
            b.Box(v 0. y 0., v w 3.6 62., if i%2=0 then iron else blue)
            b.Box(v 0. (y-3.) 0., v (w+2.6) 0.65 64.,bone)
            for side in sides do
                let x = w * side
                for j in -8..8 do
                    let z = float j * 7.
                    let light =
                        match abs (i*13 + j*7 + int side) % 9 with
                        | 0 | 4 -> warm
                        | 1 | 3 | 6 -> MeshColor.glow 0.80 0.88 1. 0.49
                        | _ -> tar
                    b.Box(v x y z,v 0.5 1.55 2.25,light)
                b.Box(v (x+2.5*side) (y-1.6) 0., v 0.25 0.22 62.,bronze)
                for j in -4..4 do
                    b.Box(v (x+1.15*side) y (float j*14.+3.45),v 1.65 3.2 0.38,iron)
        for s in sides do
            for j in -2..2 do
                let z = float j*27.
                b.Box(v (s*28.) -2. z, v 3. 10. 4.,bronze)
                b.Box(v (s*31.) -2. z, v 0.3 6. 2.,tar)
            pipe b (v (s*11.) -16. -62.) (v (s*11.) -16. 62.) 6. 12 iron
            b.Box(v 0. 22. (s*62.),v 8. 16. 4.,bone)
            b.Box(v 0. 22. (s*66.),v 5. 16. 0.4,blue)
            for floor in 0..4 do
                let y = float floor * 7. + 10.
                b.Box(v 0. y (s*66.5),v 4. 1.8 0.45,if floor=2 then guide else warm)
            b.Box(v 0. -1. (s*83.),v 11. 7. 1.,iron)
            b.Box(v 0. -1. (s*84.),v 10. 4.5 0.65,tar)
            for i in -3..3 do
                b.Box(v (float i*2.7) -1. (s*85.),v 0.89 2.9 0.5,if i%3=0 then blue else warm)
            for side in sides do
                let x = 20.*side
                pipe b (v x 5. (s*57.)) (v x 5. (s*76.)) 5.5 8 iron
                pipe b (v x 5. (s*75.)) (v x 5. (s*77.)) 4.4 8 bronze
                pipe b (v x 5. (s*77.)) (v x 5. (s*78.)) 3.3 8 tar
        b.Box(v 0. 44. 0.,v 14. 1.8 56.,iron)
        for s in sides do
            b.Box(v (6.*s) 46. 0.,v 4.6 0.5 54.,MeshColor.rgb 0.09 0.21 0.09)
            for j in 0..11 do
                let z = -49.5+float j*9.
                HabitatParks.tree b (v (s*5.7) 46.4 z) (8.+2.*sin (z+s)) (j+5+int s)
            b.Box(v (s*12.) 45. 0.,v 0.6 0.5 55.,guide)
        for j in 0..8 do
            let z = -55.+float j*13.75
            for i in 0..11 do
                beam b (roof i z) (roof (i+1) z) 0.72 (if j%4=0 then bone else bronze)
        for i in [3;6;9] do beam b (roof i -55.) (roof i 55.) 0.68 iron)

    let hatch = v 0. -55. -136.
    let homes : CivilStations.Site =
        let deck = mesh (fun b ->
            b.Box(v 0. -62. 0.,v 23. 7. 136.,blue)
            for s in sides do
                let x = 89.*s
                for z in [-47.;47.] do
                    let truss dy =
                        let at f offset = v (x*f) (-62.+dy*f+offset) z
                        for k in [-6.;6.] do beam b (at 0. k) (at 1. k) 2.5 bronze
                        for j in 0..7 do
                            let t = float j/8.
                            let h = if j%2=0 then 6. else -6.
                            beam b (at t h) (at (t+0.125) -h) 2. iron
                    truss 44.
                    truss -38.
                    pipe b (v x -112. z) (v x -15. z) 5. 10 iron
                b.Box(v (s*21.) -54. 0.,v 1. 1. 135.,guide)
                for i in -6..6 do
                    let z = float i*20.
                    b.Box(v (s*11.) -54. z,v 9. 0.65 9.6,iron)
                    b.Box(v (s*5.) -53. z,v 1. 0.4 6.,bone)
                    b.Box(v (s*18.) -52. z,v 1.8 2. 4.,blue)
                    b.Box(v (s*18.) -50. z,v 1.1 0.4 3.,warm)
                for i in 0..8 do
                    let z = -112. + 28.*float i
                    b.Box(v (s*23.) -62. z,v 2. 5. 6.,bone)
                    b.Box(v (s*25.) -62. z,v 0.4 2. 4.,warm)
            b.Box(hatch,v 11. 6. 2.,bone)
            b.Box(hatch-v 0. 0. 2.,v 8. 4.5 0.3,tar))
        let copies =
            [|for side in sides do
                  yield CivilStations.frame (v (side*89.) 0. 0.) 0.
                  yield CivilStations.frame (v (side*89.) -90. 0.) Math.PI|]
        { Name="Nachtzeile"; Role="Schlafdecks · zwischen den Häusern ausrollen"
          Position=ThetaLayout.homes; Rotation=Quat.identity; Radius=196.
          Parts=[|part block copies [|box 0. -5. 0. 30. 17. 75.;box 0. 28. 0. 26. 18. 64.
                                      box 0. -1. 0. 12. 8. 85.;box 0. 52. 0. 12. 9. 55.|]
                  {part glass copies [||] with Glazed=true}
                  part deck CivilStations.once
                      [|yield box 0. -61. 0. 24. 12. 138.
                        for s in sides do
                            for z in [-47.;47.] do
                                for dy in [44.;-38.] do
                                    let q = Quat.fromAxisAngle Vec3.unitZ (atan2 dy (s*89.))
                                    yield CivilStations.OrientedBlock(v (s*44.5) (-62.+dy/2.) z,v 50. 7. 2.,q)|]|]
          Lamps=[|for s in sides do for z in [-55.;55.] -> v (s*89.) 62. z|] }

    // Zehn einzelne, leicht versetzte Zeitgeber pro Ebene. Die offene
    // Mittelachse ist über die gesamte Strecke breiter als der Messkorridor.
    let delay : CivilStations.Site =
        let tooth = mesh (fun b ->
            b.Box(v 0. 90. 0.,v 25. 8. 8.,blue)
            b.Box(v 0. 81. 0.,v 19. 1. 7.,guide)
            for s in sides do
                pipe b (v (-30.) 92. (s*9.)) (v 30. 92. (s*9.)) 2.1 8 bronze
                b.Box(v (s*19.) 90. 0.,v 3.5 10. 10.,bone)
                b.Box(v 0. 90. (s*10.),v 15. 5.5 1.2,tar)
                for tick in -5..5 do
                    let h = if tick%5=0 then 3.6 else 1.6
                    b.Box(v (float tick*2.7) (86.+h) (s*11.4),v 0.48 h 0.5,if tick=0 then warm else bone)
                beam b (v (s*20.) 99. 0.) (v 0. 122. 0.) 2. iron
                pipe b (v (s*23.) 102. -4.) (v (s*23.) 102. 4.) 4. 8 iron
            for i in -2..2 do
                let x = float i*5.
                let h = 132. - abs x*2.
                pipe b (v x 97. 0.) (v x h 0.) 1.8 8 iron
                pipe b (v x (h-6.) 0.) (v x (h+1.) 0.) 2. 8 warm)
        let clock z =
            let copies : CivilStations.Frame[] =
                [|for i in 0..9 ->
                      { Offset=v 0. 0. z; Attitude=Quat.fromAxisAngle Vec3.unitZ (float i * Math.PI/5. + z*0.001) }|]
            let rim = part tooth copies [|box 0. 90. 0. 28. 10. 12.;box 0. 115. 0. 12. 17. 2.|]
            {rim with Motion=CivilStations.Roll (if z=0. then -0.084 else 0.048)}
        { Name="Laufzeitstrecke"; Role="Drei Zeitgeber · gleichmäßig längs durchfliegen"
          Position=ThetaLayout.delay; Rotation=Quat.identity; Radius=290.
          Parts=Array.map clock ThetaLayout.clocks
          Lamps=[|for z in ThetaLayout.clocks do for side in sides -> v (side*75.) 0. z|] }

    let lens : CivilStations.Site =
        let fork = mesh (fun b ->
            for s in sides do
                let x = 72.*s
                pipe b (v x -100. 0.) (v x 111. 0.) 5. 12 bronze
                for y in [-82.;-28.;28.;82.] do
                    b.Box(v x y 0.,v 11. 22. 9.,blue)
                    b.Box(v (x-s*11.) y 0.,v 0.8 19. 8.,guide)
                    for side in sides do
                        pipe b (v (s*82.) (y-25.) (side*11.)) (v (s*82.) (y+25.) (side*11.)) 1.3 8 bronze
                    for j in -2..2 do
                        b.Box(v x (y+float j*7.) 0.,v 10. 1. 12.,bone)
                        b.Box(v x (y+float j*7.+3.) 0.,v 5. 0.8 10.,if j=0 then warm else bronze)
                pipe b (v x 98. 0.) (v x 130. 0.) 3. 12 warm
                for y in [105.;113.;121.] do pipe b (v x y 0.) (v x (y+3.) 0.) 7. 8 bronze
                beam b (v x -98. 0.) (v 0. -125. 0.) 9. iron
                beam b (v x -74. 0.) (v 0. -125. 0.) 3. bronze
                for j in 1..5 do
                    let t = float j/6.
                    beam b (v (x*t) (t*27.-125.) 0.) (v (x*t) (t*51.-125.) 0.) 2. bone
            b.Box(v 0. -119. 0.,v 23. 11. 16.,bone)
            b.Box(v 0. -120. 0.,v 12. 7. 17.,bronze)
            pipe b (v 0. -119. -20.) (v 0. -119. 20.) 9. 12 tar
            pipe b (v 0. -119. -21.) (v 0. -119. 21.) 5. 12 guide)
        let copies = Array.init 3 (fun i -> CivilStations.frame (ThetaLayout.tine i) (float i*2.*Math.PI/3.))
        { Name="Fallsaite"; Role="Schwerkraftlinse · alle drei Gabeln streifen"
          Position=ThetaLayout.lens; Rotation=Quat.identity; Radius=305.
          Parts=[|part fork copies
                      [|box -72. 12. 0. 12. 117. 12.;box 72. 12. 0. 12. 117. 12.
                        box 0. -114. 0. 67. 14. 14.;box 0. -119. 0. 22. 11. 21.|]|]
          Lamps=[|for i in 0..2 -> ThetaLayout.tine i + v 0. -86. 0.|] }

    let all = [|ThetaLandmarks.dish; ThetaLandmarks.mirror; ThetaLandmarks.pod; homes; delay; lens|]
