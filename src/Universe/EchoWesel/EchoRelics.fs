namespace SpaceEngine

open System

/// Die Außenanlagen der ersten Reede tragen noch ihre kupfernen Lichtleiter.
[<RequireQualifiedAccess>]
module EchoRelics =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private roll a = Quat.fromAxisAngle Vec3.unitZ a
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private block = CivilStations.block
    let private once = CivilStations.once
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d c = b.Box(v x y z,v w h d,c)
    let private black = MeshColor.rgb 0.035 0.046 0.064
    let private steel = MeshColor.metal 0.21 0.28 0.32
    let private copper = MeshColor.metal 0.67 0.26 0.08
    let private chalk = MeshColor.rgb 0.80 0.77 0.61
    let private patina = MeshColor.rgb 0.048 0.35 0.34
    let private blue = MeshColor.glow 0.05 0.85 1. 0.79
    let private amber = MeshColor.glow 1. 0.48 0.08 0.83

    // Eine gebrochene Zugschiene. Die Zentren liefern auch die drei
    // Messebenen und die Versätze der Einflugfeuer.
    let mouths = [|v -142. -37. -310.;v 0. 69. 0.;v 142. -37. 310.|]
    let private ribs count center : CivilStations.Frame[] =
        Array.init count (fun i ->
            let q = roll (tau*float i/float count)
            { Offset=center; Attitude=q })
    let private lockArc = mesh (fun b ->
        box b 0. 151. 0. 30. 18. 29. steel
        box b 0. 131. 0. 25. 4. 23. black
        for s in sides do
            box b 0. 154. (s*31.) 31. 12. 3. patina
            box b 0. 129. (s*25.) 20. 3. 4. blue
            tube b (v -32. 172. (s*18.)) (v 32. 172. (s*18.)) 4. 8 copper
        for i in -2..2 do box b (float i*10.) 167. 0. 2. 6. 23. chalk)
    let private keel = mesh (fun b ->
        for center in mouths do
            let foot = v center.X -258. center.Z
            let seat = center-Vec3.up*150.
            beam b foot seat 19. steel
            for s in sides do
                beam b foot (seat+v (58.*s) 6. 0.) 6. copper
            b.Box(foot,v 67. 18. 38.,patina)
            for i in -3..3 do b.Box(foot+v (float i*17.) 0. -39.,v 5. 4. 1.,amber)
        for i in 0..15 do
            let pt k y x = v (-142.+17.75*k+x) y (-310.+38.75*k)
            let y = if i%2=0 then -237. else -284.
            for s in sides do
                let x = s*32.
                beam b (pt (float i) y x) (pt (float (i+1)) (-521.-y) x) 4. steel
        for s in sides do
            for y in [-237.;-284.] do
                beam b (v (-142.+s*32.) y -310.) (v (142.+s*32.) y 310.) 8. copper)
    let locks : CivilStations.Site =
        let lamps = [|for m in mouths do for s in sides -> m+v (s*123.) 0. 0.|]
        { Name="Fluchtschleuse West"; Role="Die drei versetzten Blenden nacheinander durchfliegen"
          Position=EchoLayout.locks; Rotation=Quat.identity; Radius=492.
          Parts=[|part lockArc (mouths |> Array.collect (ribs 16)) [|block 0. 151. 0. 30. 24. 34.|]
                  part keel once
                    [|for m in mouths do
                          let height = (m.Y+108.)*0.5
                          block m.X (height-258.) m.Z 25. height 20.
                          block m.X -258. m.Z 67. 19. 40.
                      for i in -8..8 do block (float i*17.75) -260. (float i*38.75) 41. 30. 20.|]|]
          Lamps=lamps }

    // Die beiden Seismometer stehen 720 m auseinander. Das Gegengewicht
    // hängt am unteren Ende, die Messköpfe schauen zur gleichen Seite.
    let private stem = mesh (fun b ->
        for i in 0..3 do
            let a = tau*float i/4.
            let at a y = v (28.*cos a) y (28.*sin a)
            tube b (at a -357.) (at a 357.) 4. 8 steel
            for j in -8..7 do
                let y = float j*44.
                beam b (at a y) (at (a+Math.PI/2.) (y+44.)) 2.6 copper
        for j in -4..4 do
            let y = float j*86.
            CivilStations.cylinder b 0. 0. (y-6.) (y+6.) 33. patina
        CivilStations.tower b 0. 0. [|-465.,48.;-444.,89.;-390.,89.;-355.,41.;-347.,34.|] steel
        for y in [-437.;-403.] do CivilStations.cylinder b 0. 0. y (y+10.) 92. copper
        CivilStations.tower b 0. 0. [|338.,40.;369.,47.;392.,33.;407.,14.|] chalk
        IndustryMeshes.mast b (v 0. 407. 0.) 62. 8.
        for s in sides do
            let y = 360.*s
            tube b (v 0. y 0.) (v 135. y 0.) 14. 12 steel
            beam b (v 0. (y-s*103.) 0.) (v 108. y 0.) 8. copper
            for x in [57.;75.;94.;114.] do tube b (v x y 0.) (v (x+7.) y 0.) 28. 12 patina
            tube b (v 129. y 0.) (v 160. y 0.) 36. 16 chalk
            tube b (v 160. y 0.) (v 164. y 0.) 32. 16 black
            tube b (v 164. y 0.) (v 166. y 0.) 21. 16 amber)
    let private rotor = mesh (fun b ->
        CivilStations.cylinder b 0. 0. -14. 14. 52. black
        for i in 0..3 do
            let a = float i*tau/4.
            let p r y = v (r*cos a) y (r*sin a)
            for y in [-11.;11.] do beam b (p 45. y) (p 175. y) 5. copper
            b.Box(p 170. 0.,v 12. 34. 12.,patina)
            b.Box(p 170. 28.,v 13. 4. 13.,blue))
    let sounding : CivilStations.Site =
        { Name="Tiefenlot"; Role="Beide Messköpfe am Mast auslesen"
          Position=EchoLayout.sounding; Rotation=Quat.identity; Radius=492.
          Parts=[|part stem once
                    [|block 0. 0. 0. 31. 357. 31.;block 0. -413. 0. 85. 52. 85.
                      block 0. 370. 0. 43. 35. 43.;block 0. 438. 0. 4. 32. 4.
                      for s in sides do
                          block 92. (360.*s) 0. 75. 31. 29.
                          for i in 1..4 do block (float i*21.) (s*(257.+float i*20.)) 0. 15. 15. 8.|]
                  {part rotor once
                      [|block 0. 0. 0. 52. 14. 52.
                        for s in sides do
                            block (s*110.) 0. 0. 59. 15. 6.;block 0. 0. (s*110.) 6. 15. 59.
                            block (s*170.) 0. 0. 13. 34. 13.;block 0. 0. (s*170.) 13. 34. 13.|]
                   with Motion=CivilStations.Spin 0.12}|]
          Lamps=[|v 170. 360. 0.;v 170. -360. 0.|] }

    // Der alte Lichtdruckspeicher hat sechs gefaltete Foliensegel. Jede
    // Bahn besteht aus einzelnen, unterschiedlich erhaltenen Spiegelplatten.
    let private vane = mesh (fun b ->
        let gold = MeshColor.metal 0.88 0.48 0.13
        let oxide = MeshColor.metal 0.40 0.12 0.048
        for i in 0..7 do
            let y = 91.+float i*46.
            let cols = min (2+i) (10-i)
            for j in -cols..cols do
                let x = float j*21.
                let z = 0.16*y + abs x*0.28
                let color = match abs (i*3+j)%9 with 0 -> oxide | 1 | 2 -> copper | _ -> gold
                box b x y z 10.1 22. 2. color
                box b x y (z+2.) 0.7 22. 1. steel
                for dy in [-14.;0.;14.] do box b x (y+dy) (z-2.) 10. 0.6 0.5 black
            for s in sides do
                let x = s*float cols*21.
                beam b (v x (y-22.) (0.16*y+abs x*0.28+4.)) (v 0. y (0.16*y+4.)) 2. steel
        beam b (v 0. 47. 2.) (v 0. 457. 69.) 10. patina
        for s in sides do
            for i in 0..7 do box b (s*8.) (91.+float i*46.) (10.+float i*7.4) 2. 17. 2. chalk
        box b 0. 453. 70. 12. 8. 9. steel)
    let private lens = mesh (fun b ->
        let band z d r c = tube b (v 0. 0. z) (v 0. 0. (z+d)) r 32 c
        band -104. 235. 60. steel
        for z in [-98.;-68.;-38.;-8.;22.;52.;82.] do band z 8. 78. patina
        band -118. 17. 70. chalk
        band -120. 2. 56. black
        band -122. 2. 42. copper
        band -124. 2. 36. amber
        band 130. 52. 34. black
        for i in 0..11 do
            let a = tau*float i/12.
            let p r z = v (r*cos a) (r*sin a) z
            tube b (p 79. -88.) (p 79. 70.) 4. 8 copper
            beam b (p 73. 68.) (p 23. 166.) 3. steel)
    let sail : CivilStations.Site =
        { Name="Segelarchiv"; Role="Die leuchtende Linse von vorn anpeilen"
          Position=EchoLayout.sail; Rotation=Quat.identity; Radius=485.
          Parts=[|part lens once [|block 0. 0. 0. 69. 69. 124.;block 0. 0. 150. 36. 36. 32.|]
                  part vane (ribs 6 Vec3.zero)
                    [|for i in 0..7 do
                          let y = 91.+float i*46.
                          let width = float (min (2+i) (10-i))*21.+10.
                          block 0. y (y*0.16+width*0.14) width 23. (width*0.14+8.)
                      block 0. 441. 70. 12. 21. 12.|]|]
          Lamps=[|yield v 0. 0. -129.;for i in 0..5 -> Quat.rotateVec3 (roll (float i*tau/6.)) (v 0. 462. 70.)|] }
