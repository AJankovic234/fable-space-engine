namespace SpaceEngine

open System

/// Die Spur von Ruf 02. +Y ist oben, der Bug der Havel liegt auf -Z.
[<RequireQualifiedAccess>]
module EchoRescue =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d color = b.Box(v x y z,v w h d,color)
    let private hull (b:MeshBuilder) x sections color =
        b.Loft(sections |> Array.map (fun (z,w,lo,hi) -> ProceduralMeshes.hullSection x z w lo hi),true,true,color)

    let private black = MeshColor.rgb 0.036 0.047 0.064
    let private steel = MeshColor.metal 0.20 0.26 0.29
    let private silver = MeshColor.metal 0.57 0.64 0.64
    let private rust = MeshColor.metal 0.45 0.16 0.068
    let private red = MeshColor.rgb 0.83 0.119 0.036
    let private bone = MeshColor.rgb 0.78 0.76 0.61
    let private teal = MeshColor.rgb 0.045 0.36 0.34
    let private yellow = MeshColor.rgb 0.93 0.51 0.055
    let private solar = MeshColor.metal 0.042 0.078 0.205
    let private warm = MeshColor.glow 1. 0.55 0.16 0.93
    let private cold = MeshColor.glow 0.55 0.86 1. 0.87

    // Zwei offene Schotten. Die Spanten sind zur Bruchstelle hin aufgebogen.
    // Zwischen den Hälften bleibt ein durchgehender Schacht für die Bergung.
    let private fracture (b:MeshBuilder) side =
        let z = 66.*side
        box b 0. 0. z 42. 33. 2. black
        for i in -3..3 do
            let x = float i*12.
            box b x 0. (z-side*2.) 1.6 31. 1. rust
            for s in sides do
                let edge = v x (s*32.) z
                let tip = v (x+sin x*6.) (s*(39.+8.*cos x)) (z-side*(12.+8.*sin (x+s)))
                beam b edge tip 1.8 steel
                if i%2=0 then beam b tip (tip+v 6. (s*4.) 0.) 1.1 rust
        for s in sides do
            for y in [-22.;0.;22.] do
                let a = v (41.*s) y z
                let bend = a+v (s*13.) -3. (-side*19.)
                tube b a bend 2.2 7 silver
                tube b bend (bend+v (s*5.) (sin y*9.) (-side*7.)) 2. 7 rust
    let private bow = mesh (fun b ->
        hull b 0. [|-204.,11.,-13.,-2.;-168.,36.,-27.,21.;-125.,47.,-36.,35.;-68.,46.,-34.,34.|] bone
        hull b 0. [|-177.,24.,-16.,-11.;-127.,48.,-28.,-7.;-69.,47.,-29.,-8.|] teal
        hull b 0. [|-151.,28.,17.,24.;-135.,36.,28.,54.;-96.,32.,29.,51.|] steel
        hull b 0. [|-144.,34.,38.,41.;-137.,37.,38.,49.;-100.,35.,38.,48.|] black
        box b 0. 53. -116. 36. 2. 21. bone
        IndustryMeshes.mast b (v -25. 55. -111.) 31. 4.
        for s in sides do
            for z in [-115.;-103.;-91.;-79.] do
                box b (s*46.) 3. z 2. 24. 2. steel
            beam b (v (s*30.) 2. -178.) (v (s*46.) 12. -105.) 2. rust
            for i in 1..4 do box b (s*float i*7.) 44. -141. 0.7 5. 3. steel
        fracture b -1.
        // Geschützter Speicher direkt hinter der früheren Brücke.
        box b 0. 0. -57. 13. 11. 8. yellow
        box b 0. 0. -48. 9. 7. 1. black
        for x in [-6.;6.] do box b x 0. -46. 1. 5. 0.7 warm)
    let private stern = mesh (fun b ->
        hull b 0. [|68.,43.,-35.,34.;98.,50.,-40.,39.;158.,48.,-37.,34.;185.,31.,-25.,21.|] steel
        fracture b 1.
        for s in sides do
            let x = s*46.
            tube b (v x 0. 83.) (v x 0. 168.) 23. 16 bone
            for z in [91.;120.;155.] do tube b (v x 0. z) (v x 0. (z+5.)) 24. 16 teal
            for y in [-19.;19.] do
                let ring z r = ProceduralMeshes.ring(16,x,y,z,r,r)
                b.Loft([|ring 157. 18.;ring 174. 13.;ring 205. 18.;ring 205. 15.;ring 181. 9.|],true,true,black)
                for z in [168.;177.;185.;198.] do
                    let r = if z>190. then 18. else 16.
                    tube b (v x y z) (v x y (z+2.)) r 16 rust
            for z in [83.;112.;141.] do
                box b (s*21.) 45. z 4. 13. 3. rust
                beam b (v (s*21.) 56. z) (v (s*32.) 62. (z+3.)) 2. steel
        box b 0. -39. 132. 15. 7. 47. teal)
    let private aft : CivilStations.Frame =
        { Offset=v 16. -12. 0.
          Attitude=Quat.fromAxisAngle Vec3.up 0.14 * Quat.fromAxisAngle Vec3.unitZ -0.29 }
    let havel : CivilStations.Site =
        { Name="Luftfrachter »Havel«"; Role="Im Riss den gelben Speicher mit G lesen"
          Position=EchoLayout.havel; Rotation=Quat.identity; Radius=245.
          Parts=[|part bow once
                    [|block 0. -6. -181. 26. 17. 22.;block 0. 0. -118. 46. 34. 51.
                      block 0. 42. -119. 35. 12. 23.;block -25. 70. -111. 3. 16. 3.
                      block 0. 0. -56. 13. 11. 9.
                      for s in sides do
                          block 0. (s*37.) -57. 39. 9. 11.
                          block (s*50.) 0. -53. 9. 25. 13.|]
                  part stern [|aft|]
                    [|block 0. 0. 125. 47. 39. 59.;block 0. -41. 132. 15. 6. 47.
                      block 0. 50. 112. 30. 11. 32.
                      for s in sides do
                          block 0. (s*37.) 57. 39. 9. 11.
                          block (s*50.) 0. 53. 9. 25. 13.
                          block (s*48.) 0. 125. 21. 23. 42.
                          block (s*46.) 0. 185. 18. 36. 20.|]|]
          Lamps=[|v 0. 0. -44.;v -25. 87. -111.|] }

    // Ein ausgedienter Lastenkran trägt noch das geborgene Beiboot.
    // Zwei Gurte und vier Zugseile halten den Kiel von unten zugänglich.
    let private gantry = mesh (fun b ->
        for z in [-38.;38.] do
            for h in [84.;116.] do box b 0. h z 204. 4. 6. yellow
            for i in -8..7 do
                let x = float i*25.
                let y = if i%2=0 then 84. else 116.
                beam b (v x y z) (v (x+25.) (200.-y) z) 2.6 steel
            for s in sides do
                box b (s*45.) 85. z 12. 12. 9. rust
                for x in [41.;49.] do
                    tube b (v (x*s) 77. z) (v (x*s) -19. (z*0.81)) 0.85 6 silver
                beam b (v (s*45.) -19. (z*0.81)) (v (s*45.) -33. (z*0.36)) 4. yellow
        for s in sides do
            box b (s*45.) -33. 0. 4. 2. 15. yellow
            box b (s*188.) 94. 0. 16. 12. 48. steel
            for z in [-32.;32.] do
                beam b (v (s*174.) 87. z) (v (s*149.) -78. z) 9. teal
                beam b (v (s*135.) 87. z) (v (s*165.) -63. z) 4. silver
            box b (s*153.) -72. 0. 34. 18. 64. steel
            for i in -4..4 do
                box b (s*153.) -54. (float i*14.) 20. 1. 3. (if i%2=0 then bone else yellow)
        box b -164. 126. 0. 33. 17. 29. teal
        box b -164. 131. 0. 34. 6. 30. black
        for j in -3..3 do
            box b (-164.+float j*9.) 131. -31. 3. 3. 1. warm
        IndustryMeshes.mast b (v -179. 142. 3.) 39. 4.)
    let private boat = mesh (fun b ->
        let shell xs color =
            let sections = xs |> Array.map (fun (x,w,lo,hi) ->
                ProceduralMeshes.hullSection 0. x w lo hi |> Array.map (fun p -> v p.Z p.Y -p.X))
            b.Loft(sections,true,true,color)
        shell [|-86.,13.,-13.,9.;-62.,28.,-26.,17.;44.,30.,-30.,16.;73.,21.,-17.,12.;91.,4.,0.,6.|] red
        shell [|-88.,16.,-9.,-3.;-62.,30.,-9.,-3.;44.,32.,-9.,-3.;92.,6.,0.,5.|] black
        shell [|-60.,22.,14.,21.;-36.,23.,15.,34.;26.,23.,15.,32.;50.,18.,13.,18.|] bone
        for s in sides do
            for i in -3..3 do
                box b (float i*9.) 24. (s*23.) 3. 3. 1. black
                box b (float i*9.) 24. (s*24.) 2. 1.8 0.5 cold
            IndustryMeshes.aidSign b (v 0. 5.8 (s*30.1)) Vec3.unitX Vec3.up (Vec3.unitZ*s) 8.4
        box b 0. -30. 0. 18. 5. 14. steel
        box b 0. -36. 0. 12. 1. 9. warm)
    let pier : CivilStations.Site =
        { Name="Bergesteg West"; Role="Unter dem orangefarbenen Boot die Luke prüfen"
          Position=EchoLayout.pier; Rotation=Quat.identity; Radius=275.
          Parts=[|part gantry once
                    [|block 0. 100. 0. 204. 20. 45.;block -164. 129. 0. 34. 15. 31.
                      block -179. 161. 3. 2. 20. 2.
                      for s in sides do
                          block (s*155.) 9. 0. 25. 73. 40.
                          block (s*153.) -72. 0. 34. 19. 64.
                          for z in [-34.;34.] do block (s*45.) 27. z 6. 48. 5.|]
                  part boat once
                    [|block 0. 0. 0. 69. 32. 30.;block 0. -34. 0. 18. 3. 14.
                      block -78. 0. 0. 10. 14. 16.;block 80. 0. 0. 12. 11. 14.|]|]
          Lamps=[|v 0. -39. 0.;v -202. 122. 0.;v 202. 122. 0.|] }

    // Zwei schwenkende Spiegel auf einer gemeinsamen Messbasis. Die
    // Solarflächen hängen unter der Basis, frei vom Schwenkbereich.
    let private crossbar = mesh (fun b ->
        for z in [-18.;18.] do
            for y in [-21.;4.] do box b 0. y z 186. 3. 4. teal
            for i in -7..6 do
                let x = float i*26.
                let y = if i%2=0 then -21. else 4.
                beam b (v x y z) (v (x+26.) (-17.-y) z) 2. steel
        for s in sides do
            CivilStations.cylinder b (s*164.) 0. -32. 16. 28. steel
            CivilStations.cylinder b (s*164.) 0. 9. 13. 29. yellow
            for i in 0..3 do
                let x = s*(75.+float i*47.)
                box b x -97. 0. 22. 62. 2. solar
                for j in -5..5 do box b x (-97.+float j*11.) 0. 22. 0.55 2.45 silver
                for edge in [-22.;22.] do box b (x+edge) -97. 0. 1. 63. 3. steel
            box b (s*146.) -34. 0. 96. 3. 4. silver
        CivilStations.tower b 0. 0. [|-92.,14.;-60.,40.;-31.,41.;-24.,52.;22.,52.;43.,32.;56.,32.|] bone
        for y in [-62.;-48.;-17.;8.;34.] do
            CivilStations.cylinder b 0. 0. y (y+5.) (if abs y>30. then 43. else 54.) teal
        for i in 0..31 do
            let a = float i*Math.PI/16.
            box b (52.*sin a) 0. (52.*cos a) 2.8 3. 2.8 (if i%4=0 then black else cold)
        IndustryMeshes.mast b (v 0. 54. 0.) 106. 9.
        for y in [72.;96.;120.] do CivilStations.cylinder b 0. 0. y (y+3.) (39.-y*0.19) silver)
    let private arrayHead = mesh (fun b ->
        IndustryMeshes.dish b 0. 0. 0. 89.
        for s in sides do
            beam b (v (s*12.) 4. 0.) (v (s*54.) 107. 16.) 4. steel
            beam b (v (s*54.) 107. 16.) (v 0. 111. 0.) 4. rust
        CivilStations.cylinder b 0. 0. 0. 31. 17. silver)
    let watch : CivilStations.Site =
        { Name="Peilwarte Nord"; Role="Im freien Band die Mitte der Messbasis anpeilen"
          Position=EchoLayout.watch; Rotation=Quat.identity; Radius=345.
          Parts=[|part crossbar once
                    [|block 0. -10. 0. 185. 15. 21.;block 0. 0. 0. 49. 49. 49.
                      block 0. -70. 0. 32. 21. 32.;block 0. 105. 0. 6. 54. 6.
                      for y in [72.;96.;120.] do block 0. y 0. (39.-y*0.19) 2. (39.-y*0.19)
                      for s in sides do
                          block (s*146.) -96. 0. 94. 64. 4.
                          block (s*164.) -8. 0. 28. 24. 28.|]
                  { part arrayHead [|for s in sides -> CivilStations.frame (v (s*164.) 16. 0.) 0.|]
                        [|block 0. 52. 0. 15. 52. 15.
                          CivilStations.OrientedBlock(v 0. 121. -14.,v 86. 87. 17.,Quat.fromAxisAngle Vec3.unitX 0.608)
                          block 0. 161. -73. 8. 8. 9.|]
                    with Motion=CivilStations.Sweep 0.91 }|]
          Lamps=[|v 0. 163. 0.;v -237. -159. 0.;v 237. -159. 0.|] }
