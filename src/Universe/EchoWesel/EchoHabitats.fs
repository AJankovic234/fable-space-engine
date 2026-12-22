namespace SpaceEngine

open System

/// Wohnschiffe im Fahrwasser und die Hörterrassen am Ende der Leitung.
[<RequireQualifiedAccess>]
module EchoHabitats =
    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private ring z r = ProceduralMeshes.ring(32,0.,0.,z,r,r)
    let private sides = [|-1.;1.|]
    let private tar = MeshColor.rgb 0.042 0.052 0.068
    let private steel = MeshColor.metal 0.185 0.233 0.254
    let private copper = MeshColor.metal 0.65 0.28 0.105
    let private clay = MeshColor.rgb 0.49 0.144 0.064
    let private linen = MeshColor.rgb 0.82 0.733 0.535
    let private teal = MeshColor.rgb 0.038 0.356 0.344
    let private nacre = MeshColor.metal 0.649 0.55 0.467
    let private indigo = MeshColor.rgb 0.184 0.15 0.265
    let private guide = MeshColor.glow 0.12 0.96 0.89 0.77
    let private window i =
        match abs i % 13 with
        | 0 | 3 | 4 | 9 -> MeshColor.glass 0.083 0.132 0.142 0.11
        | 2 | 5 | 7 -> MeshColor.glass 1. 0.81 0.504 0.82
        | _ -> MeshColor.glass 1. 0.49 0.19 0.76

    // Aus den ehemaligen Mannschaftsräumen führen Türen auf die umlaufenden
    // Balkone. Von der Gasse aus sieht man bis in die alten Laderäume.
    let private quarters (b: MeshBuilder) x baseY z w d levels color =
        for i in 0..levels-1 do
            let y = baseY+8.*float i
            let r = w-float i*1.6
            b.Box(v x (y+4.) z,v r 4. d,if i%3=0 then color else steel)
            b.Box(v x (y+7.82) z,v (r+2.6) 0.68 (d+2.25),if i%2=0 then copper else linen)
            for s in sides do
                let wall along depth = v (x+along) (y+4.3) (z+depth)
                for j in -2..2 do
                    let p = wall (float j*r*0.362) (s*d)
                    b.Box(p,v (r*0.137) 1.93 0.48,window (j+7*i+int z))
                let count = int (d/3.3)
                for j in 0..count-1 do
                    let u = (float j+0.5)*2./float count-1.
                    let p = wall (s*r) (d*u)
                    b.Box(p,v 0.45 1.87 2.26,window (3*j+5*i+int x))
                beam b (v (x+s*(r+2.)) (y+9.3) (z-d)) (v (x+s*(r+2.)) (y+9.3) (z+d)) 0.23 steel
                for t in sides do
                    let p = v (x+s*(r+2.)) (y+8.) (z+t*d)
                    beam b p (p+Vec3.up*1.4) 0.26 steel

    let private hull (b: MeshBuilder) x color sections =
        let rings = sections |> Array.map (fun (z,w,lo,hi) -> ProceduralMeshes.hullSection x z w lo hi)
        b.Loft(rings,true,true,color)
        for i in 1..rings.Length-1 do
            let a,c = rings.[i-1],rings.[i]
            let panel = AetherTrafficMeshes.panel b a c
            let count = max 1 (int ((c.[0].Z-a.[0].Z)/7.))
            for face in [2;6] do
                panel face 0.01 0.99 0.03 0.94 0.74 tar steel
                for j in 0..count-1 do
                    let t u = (float j+u)/float count
                    panel face (t 0.15) (t 0.86) 0.26 0.69 1.08 (window (i+3*j+face)) copper
                panel (face-1) 0.01 0.99 0.38 0.75 0.61 copper tar
                panel (face+1) 0.025 0.975 0.08 0.93 0.65 (if i%2=0 then steel else color) tar

    let private fleet = mesh (fun b ->
        // Backbord liegt der lange Dreidecker. In den Düsen sitzen jetzt Fenster.
        hull b -119. teal
            [|-221.,5.,8.,33.;-166.,28.,-19.,26.;-109.,41.,-26.,24.
              103.,41.,-26.,24.;159.,34.,-18.,27.|]
        for s in sides do
            AetherTrafficMeshes.driveWith (window 5) tar b (v (-119.+s*17.) 3. 177.) 15.8
            let p = v (-119.+s*18.) 26. -163.
            beam b p (v -119. 49. -234.) 1.57 copper
        beam b (v -119. 49. -234.) (v -119. 25. -218.) 0.76 steel
        quarters b -117. 24. -107. 22. 26. 3 linen
        quarters b -98. 23. -27. 13. 47. 2 clay
        quarters b -112. 23. 81. 24. 33. 5 linen
        IndustryMeshes.dish b -103. 65. 92. 13.
        IndustryMeshes.mast b (v -115. 63. 61.) 39. 4.

        // Steuerbord ist ein Gastanker festgemacht. Die zwei Druckbehälter
        // tragen noch die alten Spannreifen und den Kranz der Füllstutzen.
        hull b 130. clay
            [|-71.,27.,-18.,16.;-46.,47.,-27.,18.;124.,47.,-27.,18.
              169.,37.,-17.,23.;208.,11.,-2.,19.|]
        for s in sides do
            let x = 130.+s*23.
            let tank z r = ProceduralMeshes.ring(18,x,31.,z,r,r)
            b.Loft([|tank -52. 6.;tank -42. 18.;tank -26. 21.;tank 111. 21.
                     tank 128. 17.;tank 135. 6.|],true,true,linen)
            for z in [-22.;11.;44.;77.;110.] do
                tube b (v x 31. (z-2.)) (v x 31. (z+2.)) 21.76 18 teal
                tube b (v x 48. z) (v x 59. z) 4.3 10 copper
            IndustryMeshes.pipeRun b [|v x 31. 134.;v x 31. 141.;v 130. 31. 141.|] 3.7 copper
        quarters b 130. 18. 158. 23. 17. 4 teal
        quarters b 131. 51. 5. 19. 26. 2 clay

        // Im Heck des kurzen Schleppers steht die Schankstube zwischen den
        // beiden ehemaligen Schubgondeln. Ein Laufsteg führt zum Tanker.
        hull b 123. linen
            [|-235.,24.,-13.,15.;-205.,46.,-30.,24.;-148.,46.,-30.,24.
              -105.,25.,-12.,10.|]
        quarters b 123. 23. -174. 26. 20. 3 teal
        for s in sides do
            let x = 123.+s*41.
            tube b (v x -4. -205.) (v x -4. -139.) 16. 12 clay
            AetherTrafficMeshes.driveWith tar copper b (v x -4. -127.) 17.
            beam b (v x -4. -198.) (v (123.+s*32.) -4. -247.) 5. steel
            b.Box(v (123.+s*32.) -4. -247.,v 11. 21. 5.,tar)
        b.Box(v 127. 4. -87.,v 9. 3. 23.,copper)
        for s in sides do
            let x = 127.+s*8.
            beam b (v x 10. -107.) (v x 10. -67.) 1.2 steel
            tube b (v (x+s*11.) -9. -112.) (v (x+s*11.) -9. -66.) 2.3 8 tar)

    // Ausgebauchte Bahnen mit unregelmäßigen Flicken. Beide Großsegel
    // verwenden dieselben Spanten, Nähte und aufgespannten Stoffbahnen.
    let private canvas = mesh (fun b ->
        let p t u =
            v (-(13.+5.*sin (Math.PI*u))*sin (Math.PI*t))
              (12.+t*19.+u*(122.-71.*t)) (-109.*t)
        beam b (v 0. -3. 0.) (v 0. 143. 0.) 2.2 copper
        beam b (v 0. 137. 0.) (v 34. -1. 0.) 0.81 linen
        for u in [0.;1.] do
            for i in 0..7 do
                beam b (p (float i/8.) u) (p (float (i+1)/8.) u) 1.19 steel
        beam b (v 0. 142. 0.) (p 1. 1.) 0.62 linen
        beam b (v 0. 0. 0.) (p 1. 0.) 1.03 copper
        for i in 0..7 do
            let a,c = float i/8.,float (i+1)/8.
            for j in 0..5 do
                let lo,hi = float j/6.,float (j+1)/6.
                let cloth =
                    match (i,j) with
                    | (2,1) | (6,4) | (4,2) -> clay
                    | _ when i+j=5 || j=0 -> linen
                    | _ when i<2 || i+j>8 -> copper
                    | _ -> teal
                b.Slab([|p a lo;p c lo;p c hi;p a hi|],Array.create 4 0.31,Vec3.unitX,cloth)
                beam b (p c lo) (p c hi) 0.43 tar)

    // Der zweite Steg hängt kopfüber an den Kielen. Die Lichtmarken liegen
    // jeweils auf der Seite zum freien Fahrwasser.
    let private bridge = mesh (fun b ->
        b.Box(v 0. -6. 0.,v 119. 2.4 8.,steel)
        for s in sides do
            let x = s*119.
            tube b (v x -61. 0.) (v x 16. 0.) 6. 12 steel
            for y in [-31.;-15.;10.] do
                tube b (v x y 0.) (v x (y+4.) 0.) 10. 12 copper
            for t in sides do
                let pt d y = v (s*d) y (t*8.)
                beam b (pt 0. 6.) (pt 119. 6.) 1.45 copper
                beam b (pt 119. 11.) (pt 49. 6.) 0.71 linen
                for i in 0..5 do
                    let d = float i*19.8
                    beam b (pt d -5.) (pt (d+9.9) 6.) 0.93 linen
                    beam b (pt (d+9.9) 6.) (pt (d+19.8) -5.) 0.93 copper
                    beam b (pt (d+4.) -9.) (pt (d+15.) -9.) 1.03 guide)

    let lippemund : CivilStations.Site =
        let bridges =
            [|frame (v 0. 81. 66.) 0.
              {Offset=v 0. -79. -153.;Attitude=Quat.fromAxisAngle Vec3.unitZ Math.PI}|]
        let sails = [|for z in [-31.;101.] -> frame (v -142. 24. z) 0.61|]
        { Name="Floßviertel »Lippemund«"; Role="Im Schutz der Wohnschiffe den Schild laden"
          Position=EchoLayout.lippemund; Rotation=Quat.identity; Radius=310.
          Parts=[|part fleet CivilStations.once
                      [|box -119. 14. -197. 15. 16. 27.;box -119. 3. -145. 31. 22. 29.
                        box -119. 40. -224. 5. 8. 10.
                        box -119. 0. 14. 40. 25. 131.;box -119. 4. 160. 32. 18. 17.
                        box -117. 35. -107. 22. 13. 26.;box -98. 31. -27. 13. 9. 47.
                        box -112. 44. 81. 23. 21. 34.;box -115. 82. 61. 2. 20. 2.
                        box -103. 82. 88. 12. 10. 7.
                        box 130. -3. 45. 45. 23. 101.;box 130. 5. 156. 34. 19. 18.
                        box 130. 8. 190. 18. 13. 18.;box 130. 35. 158. 23. 16. 17.
                        box 131. 59. 5. 19. 9. 26.;box 130. 31. 41. 42. 20. 89.
                        box 123. -2. -176. 44. 26. 33.;box 123. 35. -174. 26. 13. 20.
                        box 123. 0. -221. 32. 16. 15.;box 123. 0. -125. 28. 15. 20.
                        box 127. 2. -87. 11. 6. 24.;box 130. 0. -63. 32. 16. 9.
                        for s in sides do
                            box (123.+s*41.) -4. -166. 16. 16. 40.
                            box (123.+s*32.) -4. -247. 11. 21. 5.|]
                  part canvas sails
                      [|box 0. 70. 0. 2. 72. 2.
                        for i in 0..4 do
                            let t = (float i+0.5)/5.
                            box (-13.*sin (t*Math.PI)-2.) (73.-26.*t) (-109.*t) 6. (61.-35.*t) 11.|]
                  part bridge bridges
                      [|box 0. -1. 0. 119. 8. 9.
                        for s in sides do box (s*119.) -22. 0. 7. 38. 7.|]|]
          Lamps=[|for f in bridges do
                      for s in sides do f.Offset+Quat.rotateVec3 f.Attitude (v (s*49.) -10. 8.)|] }

    // Muschel öffnet sich nach +Z. Je zwei benachbarte Rippen teilen sich
    // die Talnaht. Am Mund schlägt die Schale nach außen um.
    let private lobes = 12
    let private spread = tan (Math.PI/float lobes)
    let private roll a = Quat.fromAxisAngle Vec3.unitZ a
    let private around i : CivilStations.Frame =
        { Offset=Vec3.zero; Attitude=roll (2.*Math.PI*float i/float lobes) }
    // Abstand von der Hörachse, Tiefe, Wölbung, Überstand am Wellenkamm
    let private contour =
        [| 47.,-126.,0.,0.; 82.,-103.,5.,0.; 120.,-76.,8.,0.; 151.,-42.,11.,0.
           174.,-5.,13.,1.; 190.,39.,16.,3.; 198.,85.,17.,10.
           209.,117.,19.,23.; 226.,128.,20.,28.; 239.,117.,19.,26. |]
    let private shellPoint (r,z,fold,lip) u dr =
        let ridge = 1.-u*u
        v (u*r*spread) (r+dr+ridge*fold) (z+ridge*lip)

    let private shell = mesh (fun b ->
        for i in 1..contour.Length-1 do
            let a,c = shellPoint contour.[i-1],shellPoint contour.[i]
            for j in -3..2 do
                let l,h = float j/3.,float (j+1)/3.
                let skin dr = [|a l dr;a h dr;c h dr;c l dr|]
                let color =
                    if i>=8 then copper
                    elif j= -3 || j=2 then indigo
                    elif i=6 then linen
                    else nacre
                b.Hexahedron(Array.append (skin -3.) (skin 3.),color)
                if i=9 then beam b (c l 0.) (c h 0.) 3.2 linen
            beam b (a -1. 0.) (c -1. 0.) 4.1 steel
            beam b (a 0. 3.) (c 0. 3.) 3.2 copper
            for s in sides do
                let u = s/3.
                beam b (a u -3.) (c u -3.) 1.18 copper
            if i>=5 && i<=7 then
                beam b (a -1. -4.) (c -1. -4.) 0.86 guide

        // Die Frontscheiben blicken aus dem Trichter. An der Unterseite
        // jedes Rangs geben schmale Lichtschächte den Blick zur Membran frei.
        for level in 0..3 do
            let d = float level
            let r,z = 84.+19.*d,-79.+17.*d
            let w = (r-10.)*spread-1.6
            let p x y depth = v x (r+y) (z+depth)
            b.Box(p 0. 0. -11.,v w 10. 13.,if level%2=0 then indigo else steel)
            b.Box(p 0. 9. -9.,v (w+1.5) 1.7 14.,copper)
            b.Box(p 0. -8. -8.,v (w+1.) 1.15 12.5,linen)
            let count = int (w/3.1)
            for j in 0..count-1 do
                let x = w*((2.*float j+1.)/float count-1.)
                for s in sides do
                    b.Box(p x (3.3*s) 2.,v 2.25 1.97 0.48,window (level*7+j*3+int s))
                b.Box(p x -10. -3.,v 2.1 0.39 2.84,window (level*3+j))
            for s in sides do
                let x = s*(w-1.)
                beam b (p x -9. 3.) (p x 10. 3.) 0.89 copper
                beam b (p x 9. 4.) (p x 23. -11.) 1.26 steel)

    // Dieselbe Profillinie für die befahrbare Innenseite und die Außenhaut.
    // Die kurze letzte Biegung bildet mit dem davorliegenden Stück den Saum.
    let private shellSolids =
        [| for i in 1..contour.Length-2 do
               let r,z,fold,lip = contour.[i-1]
               let t,h,rise,overhang = contour.[i]
               let slope = atan2 (h-z) (t-r)
               let length = sqrt ((h-z)*(h-z)+(t-r)*(t-r))
               let mid = v 0. ((r+t)*0.5+(fold+rise)*0.25) ((z+h)*0.5+(lip+overhang)*0.25)
               yield CivilStations.OrientedBlock(mid,v (t*spread) (length*0.5+3.) (5.+rise*0.5),Quat.fromAxisAngle Vec3.unitX slope)
           yield box 0. 242. 134. 62. 15. 16.
           for level in 0..3 do
               let r = 84.+19.*float level
               yield box 0. r (-90.+17.*float level) ((r-10.)*spread) 10. 13. |]

    // Große, gefaltete Membran mit Schwingspule. Die Spinne hält den
    // Abnehmer über dem Konus, noch deutlich hinter dem Hörplatz.
    let private receiver = mesh (fun b ->
        b.Loft([|ring -209. 17.;ring -185. 28.;ring -154. 31.;ring -130. 57.;ring -113. 54.|],true,true,steel)
        for i in 0..5 do
            let z = -184.+5.*float i
            tube b (v 0. 0. z) (v 0. 0. (z+3.)) (31.+float i*0.51) 24 copper
        IndustryMeshes.collar b (v 0. 0. -117.) Vec3.unitZ 56. 6. 15. copper
        b.Loft([|ring -109. 51.;ring -98. 46.;ring -103. 40.;ring -96. 35.;ring -108. 14.|],false,true,tar)
        for i in 0..31 do
            let p d z = Quat.rotateVec3 (roll (float i*Math.PI/16.)) (v 0. d z)
            beam b (p 15. -106.) (p 35. -95.) 0.72 indigo
            if i%4=0 then
                beam b (p 54. -105.) (p 10. -79.) 1.24 copper
                beam b (p 9. -83.) (p 9. -65.) 0.97 linen
        tube b (v 0. 0. -87.) (v 0. 0. -64.) 8.8 16 tar
        for z in [-83.;-78.;-73.;-68.] do
            IndustryMeshes.collar b (v 0. 0. z) Vec3.unitZ 10.3 2. 1.7 copper
        IndustryMeshes.socket b (v 0. 0. -65.) Vec3.unitZ 10. linen (window 5))

    // Stimmgabeln am äußeren Rücken, mit verschiebbaren Messinggewichten.
    let private fork = mesh (fun b ->
        tube b (v 0. 174. -23.) (v 0. 234. -23.) 7. 12 steel
        b.Box(v 0. 233. -23.,v 21. 6. 10.,copper)
        for s in sides do
            let x = s*16.
            b.Box(v x 258. -23.,v 4.2 27. 7.,linen)
            b.Box(v x (263.+s*9.) -23.,v 7.3 7. 10.,copper)
            b.Box(v x (263.+s*9.) -12.8,v 5.1 2. 0.63,tar)
            tube b (v x 248. -23.) (v (s*7.) 248. -23.) 4.6 10 steel
            beam b (v 0. 232. -23.) (v (s*22.) 202. 32.) 2.6 copper)

    let muschel : CivilStations.Site =
        let pickups = [|around 0;around 4;around 8|]
        { Name="Horchhaus »Muschel«"; Role="Im Trichter langsam nach dem Rückruf lauschen"
          Position=EchoLayout.muschel; Rotation=Quat.identity; Radius=304.
          Parts=[|part shell (Array.init lobes around) shellSolids
                  part receiver CivilStations.once
                      [|box 0. 0. -172. 28. 28. 33.;box 0. 0. -124. 44. 44. 23.
                        box 0. 0. -86. 15. 15. 22.|]
                  part fork pickups
                      [|box 0. 203. -23. 8. 30. 8.;box 0. 233. -23. 21. 6. 10.
                        for s in sides do box (s*16.) 261. -23. 5. 24. 8.|]|]
          Lamps=[|for f in pickups -> Quat.rotateVec3 f.Attitude (shellPoint contour.[7] -1. -5.)|] }
