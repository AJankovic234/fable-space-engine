namespace SpaceEngine

open System

/// Luft und Unterkunft am alten Hafen. Alle drei Anflüge liegen auf den
/// Sektorachsen, die Lampen sitzen jeweils vor dem ersten festen Hindernis.
[<RequireQualifiedAccess>]
module EchoSupply =
    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private frame = CivilStations.frame
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private pipe = IndustryMeshes.pipeRun
    let private sides = [|-1.;1.|]
    let private tau = 2.*Math.PI
    let private steel = MeshColor.metal 0.235 0.31 0.32
    let private seam = MeshColor.rubber 0.047 0.071 0.076
    let private bronze = MeshColor.metal 0.64 0.315 0.115
    let private patina = MeshColor.metal 0.14 0.46 0.394
    let private harbor = MeshColor.rgb 0.047 0.313 0.324
    let private ivory = MeshColor.rgb 0.79 0.715 0.539
    let private oxide = MeshColor.rgb 0.404 0.113 0.047
    let private ochre = MeshColor.rgb 0.90 0.46 0.062
    let private warm = MeshColor.glass 1. 0.603 0.225 0.80
    let private dark = MeshColor.glass 0.061 0.122 0.147 0.11
    let private white = MeshColor.glow 0.86 0.99 1. 0.88
    let private guide = MeshColor.glow 0.043 0.97 0.878 0.84
    let private amber = MeshColor.glow 1. 0.425 0.037 0.94

    // Die Glaskolben haben einzelne Fassungen. Die drehenden Nährfilmträger
    // bleiben mit ihren äußersten Blättern innerhalb des festen Glasmantels.
    let private flask =
        [|-109.,22.;-97.,34.;-71.,41.;-34.,44.;34.,44.;71.,41.;97.,34.;109.,22.|]
    let private rim y r =
        ProceduralMeshes.ring(16,0.,0.,0.,r,r)
        |> Array.map (fun p -> v p.X y p.Y)
    let private glazing = mesh (fun b ->
        let glass = MeshColor.glass 0.085 0.53 0.32 0.16
        b.Loft(Array.map (fun (y,r) -> rim y r) flask,false,false,glass))

    let private flaskFrame = mesh (fun b ->
        let hoops = Array.map (fun (y,r) -> rim y r) flask
        for i in [0;2;5;7] do
            let ring = hoops.[i]
            for j in 0..15 do
                beam b ring.[j] ring.[(j+1)%16] 1.26 (if i=2 || i=5 then patina else bronze)
        for i in [2;6;10;14] do
            for a,c in Array.pairwise hoops do beam b a.[i] c.[i] 1.15 steel
        for s in sides do
            let cap y = v 0. (s*y) 0.
            tube b (cap 101.) (cap 113.) 29. 16 steel
            tube b (cap 105.) (cap 108.) 30. 16 ivory
            tube b (cap 112.) (cap 121.) 23. 16 harbor
            for i in 0..7 do
                let a = float i*tau/8.
                let p = v (24.*cos a) (98.*s) (24.*sin a)
                tube b p (p+Vec3.up*(s*4.)) 2.45 6 guide)

    let private culture = mesh (fun b ->
        let core = MeshColor.glow 0.32 0.96 0.22 0.75
        let fern = MeshColor.glow 0.092 0.62 0.156 0.46
        let lime = MeshColor.glow 0.50 0.91 0.087 0.67
        tube b (v 0. -103. 0.) (v 0. 103. 0.) 11. 12 core
        for j in 0..4 do
            let point i r da =
                let t = float i/26.
                let a = float j*tau/5.+t*tau*1.35+da
                let radius = r*(0.62+0.38*sin (t*Math.PI))
                v (radius*cos a) (t*196.-98.) (radius*sin a)
            for i in 0..25 do
                let blade k =
                    let r = 32.+3.*sin (float (j+2*k))
                    [|point k 9. -0.53;point k r -0.18;point k (r+1.) 0.13;point k 9. -0.16|]
                b.Loft([|blade i;blade (i+1)|],(i=0),(i=25),if (i+3*j)%7<2 then lime else fern)
                if i%3=0 then
                    let p = point i 36. 0.41
                    b.Box(p,v 0.8 1.6 0.8,core))

    // Sammelrohre verlaufen außen. Die quer liegenden Stege lassen das volle
    // Rechteck zwischen den vier türkis markierten Einweismasten frei.
    let private manifold = mesh (fun b ->
        for s in sides do
            let rail x y z = v (s*x) y z
            tube b (rail 220. -137. 0.) (rail 220. 137. 0.) 11. 12 patina
            for t in sides do
                let header x y z = rail x (t*y) z
                b.Box(header 151. 124. 0.,v 32. 8. 222.,steel)
                b.Box(header 151. 133. 0.,v 22. 2.4 222.,harbor)
                tube b (header 190. 128. -224.) (header 190. 128. 224.) 10. 12 patina
                pipe b [|header 154. 137. 0.;header 183. 151. 0.;header 220. 151. 0.;header 220. 134. 0.|] 8. bronze
                for i in -2..2 do
                    let z = float i*92.
                    tube b (header 190. 128. (z-5.)) (header 190. 128. (z+5.)) 12. 12 bronze
                    b.Box(header 151. 137. z,v 19. 3. 16.,if i=1 then oxide else ivory)
                    b.Box(header 118. 124. z,v 1.4 3. 31.,guide)
                let mast x y z = rail x y (z*t)
                b.Box(mast 94. 0. 224.,v 8. 124. 7.,harbor)
                b.Box(mast 94. 0. 229.,v 9. 13. 4.,ochre)
                b.Box(mast 86. 0. 232.,v 2. 9. 2.,guide)
                for u in sides do
                    beam b (mast 94. (u*66.) 224.) (mast 146. (u*121.) 219.) 4. ivory
                    b.Box(mast 86. (u*52.) 224.,v 1.1 27. 5.,guide)
            for z in [-184.;184.] do
                let y = s*123.
                b.Box(v 0. y z,v 125. 7. 13.,steel)
                tube b (v -146. (y+s*10.) z) (v 146. (y+s*10.) z) 5. 10 bronze
                for i in -4..4 do
                    let x = float i*24.
                    b.Box(v x (y-s*7.) z,v 9. 1. 10.,if i%3=0 then guide else ivory)
            // Verglaster Leitstand über dem Einlauf, aufgesetzte Reparaturbleche.
            b.Box(rail 216. 0. 0.,v 20. 33. 42.,harbor)
            b.Box(rail 218. 12. 0.,v 23. 4. 45.,ivory)
            for j in -3..3 do
                b.Box(rail 236. 1. (11.*float j),v 0.9 5. 4.,if j=2 then dark else warm)
            for t in sides do
                b.Box(rail 216. 1. (42.*t),v 15. 5. 1.,warm)
                b.Box(rail 237. -16. (21.*t),v 1.5 8. 11.,if t<0. then oxide else patina))

    let gardens : CivilStations.Site =
        let rows =
            [|for s in sides do
                  for i in -2..2 ->
                      frame (v (151.*s) 0. (float i*92.)) (s*float i*0.39)|]
        let support =
            [|for s in sides do
                  box (s*220.) 0. 0. 12. 149. 12.
                  box (s*218.) 0. 0. 23. 33. 45.
                  for t in sides do
                      box (s*159.) (t*127.) 0. 43. 13. 224.
                      box (s*192.) (t*149.) 0. 39. 12. 11.
                      box (s*94.) 0. (t*224.) 9. 124. 10.
                      box 0. (s*126.) (t*184.) 126. 13. 13.
                      for u in sides do
                          box (s*112.) (u*93.) (t*222.) 15. 22. 7.|]
        { Name="Atemgärten Süd"; Role="Durch die grüne Gasse fliegen"
          Position=EchoLayout.gardens; Rotation=Quat.identity; Radius=351.
          Parts=[|part manifold once support
                  part flaskFrame rows
                      [|box 0. 0. 0. 43. 77. 43.
                        for s in sides do box 0. (s*96.) 0. 32. 22. 32.|]
                  {part culture rows [||] with Motion=CivilStations.Spin 0.13}
                  {part glazing rows [||] with Glazed=true}|]
          Lamps=[|for z in [-235.;235.] do for s in sides -> v (s*82.) 0. z|] }

    // Drei aneinandergezurrte Lastkähne. Die alten Scheuerleisten und die
    // großen Ziffern am Bug bleiben unter den aufgesetzten Wohnterrassen sichtbar.
    let private lighter = mesh (fun b ->
        let rib = ProceduralMeshes.hullSection 0.
        b.Loft([|rib -226. 22. -82. -49.;rib -189. 50. -109. -49.
                 rib -148. 61. -120. -49.;rib 157. 61. -120. -49.
                 rib 197. 51. -105. -49.;rib 207. 46. -87. -49.|],true,true,steel)
        b.Box(v 0. -50. 0.,v 54. 2. 180.,harbor)
        for s in sides do
            let p x y z = v (s*x) y z
            for i in -4..4 do
                let z = float i*33.
                b.Box(p 61. -85. z,v 1.4 15. 15.,if (i+4)%4=1 then oxide else harbor)
                b.Box(p 63. -80. z,v 1. 2. 15.,if i=3 then bronze else ivory)
                tube b (p 64. -101. z) (p 64. -66. z) 2.8 8 seam
                b.Box(p 61. -96. (z+9.),v 2. 3. 4.,steel)
                b.Box(p 19. -119. z,v 16. 2. 14.,if i=2 then oxide else patina)
            for t in sides do
                let z = t*185.
                tube b (p 29. -50. z) (p 29. -38. z) 4. 10 bronze
                tube b (p 29. -41. z) (p 29. -38. z) 5.2 10 ochre
                b.Box(p 29. -37. z,v 3. 1. 3.,amber)
            beam b (p 61. -75. -147.) (p 50. -75. -189.) 2. ochre
            beam b (p 50. -75. -189.) (p 22. -70. -226.) 2. ochre
            tube b (p 23. -71. 204.) (p 23. -71. 217.) 12. 12 seam
            tube b (p 23. -71. 216.) (p 23. -71. 218.) 8. 12 dark
        b.Box(v 0. -65. -226.,v 17. 15. 1.5,oxide)
        for y in [-75.;-65.;-55.] do b.Box(v 0. y -228.,v 8. 1.7 1.,ivory)
        b.Box(v -7. -65. -228.,v 1.7 10. 1.,ivory))

    let private lit i =
        match abs i%11 with
        | 1 | 3 | 4 | 8 -> dark
        | 2 | 9 -> MeshColor.glass 0.87 0.95 0.79 0.64
        | 5 -> MeshColor.glass 1. 0.329 0.067 0.70
        | _ -> warm

    // Zwei Wohngeschosse pro Stufe. Die Rücksprünge schaffen Platz für
    // Außengänge, Sonnenschutz und nachträglich montierte Leitungsschächte.
    let private terrace i w d = mesh (fun b ->
        let color = [|harbor;oxide;steel;patina;harbor;ivory|].[i]
        b.Box(v 0. 14.5 0.,v w 14.5 d,color)
        for s in sides do
            for y in [7.;20.] do
                b.Box(v 0. (y+5.9) 0.,v (w+3.4) 1.1 (d+4.),if y<10. then steel else ivory)
                b.Box(v (s*w) y 0.,v 0.48 4.1 (d-1.),seam)
                b.Box(v 0. y (s*d),v (w-1.) 4.1 0.48,seam)
                let panes width put =
                    let n = int (width/5.6)
                    for j in 0..n-1 do
                        let u = (float j+0.5)*2./float n-1.
                        put (u*width) (lit (17*i+5*j+int (s*y)+j*j))
                panes w (fun x c -> b.Box(v x y (s*(d+0.6)),v 3.65 2.65 0.55,c))
                panes d (fun z c -> b.Box(v (s*(w+0.6)) y z,v 0.55 2.65 3.65,c))
            for t in sides do
                let x = s*(w-4.)
                b.Box(v x 14. (t*(d+2.)),v 2.5 14. 2.,bronze)
                b.Box(v x 14. (t*(d+4.)),v 0.73 13. 0.56,if t=s then guide else ivory)
                let z = t*d*0.47
                b.Box(v (s*(w+1.)) 14. z,v 2.8 14. 5.,steel)
                for y in [5.;18.] do
                    b.Box(v (s*(w+4.)) y z,v 0.48 4. 2.9,if i%2=0 then ochre else harbor)
                    b.Box(v (s*(w+4.)) (y+5.) z,v 0.57 0.45 2.4,white)
                // Schmale, versetzt geflickte Markisen über den Kopffenstern.
                let z0 = t*(d+3.)
                let z1 = t*(d+12.)
                b.Slab([|v (s*6.) 26. z0;v (s*(w-9.)) 26. z0
                         v (s*(w-9.)) 21. z1;v (s*6.) 21. z1|],
                       Array.create 4 0.55,Vec3.up,if int (t*s)+i=2 then patina else ochre)
                beam b (v (s*7.) 21. z1) (v (s*7.) 12. (t*d)) 0.53 bronze)

    let private lifeboat = mesh (fun b ->
        let rib = ProceduralMeshes.hullSection 0.
        b.Loft([|rib -38. 3. -4. 3.;rib -24. 11. -10. 8.
                 rib 20. 12. -10. 8.;rib 32. 7. -7. 4.|],true,true,ochre)
        b.Loft([|rib -21. 7. 7. 9.;rib -6. 8. 7. 15.;rib 14. 7. 7. 13.|],true,true,dark)
        for s in sides do
            b.Box(v (11.*s) 0. 0.,v 1.7 2.2 23.,ivory)
            for i in -2..2 do
                b.Box(v (12.7*s) 0. (float i*8.),v 0.6 1.6 2.4,lit (i+7))
            b.Box(v 0. 16. (s*17.),v 14. 1.3 2.,steel)
            tube b (v 0. 6. (s*17.)) (v 0. 16. (s*17.)) 2.5 8 bronze
        b.Box(v 0. 1. -37.,v 2. 1. 1.5,white))

    let private refuge = mesh (fun b ->
        for s in sides do
            let p x y z = v (s*x) y (z+s*38.)
            for t in sides do
                let z = t*86.
                b.Box(p 70. -44. z,v 24. 7. 20.,steel)
                b.Box(p 70. -35. z,v 22. 3. 17.,ivory)
                b.Box(p 70. -42. (z+t*20.),v 16. 2. 1.,warm)
                for u in sides do
                    let rail = z+u*17.
                    beam b (p 181. 1. rail) (p 231. 1. rail) 2.3 bronze
                    beam b (p 193. -26. rail) (p 217. 1. rail) 1.75 steel
                    b.Box(p 231. 1. rail,v 2. 2. 2.,amber)
            let aerial y = p 145. y 57.
            b.Box(p 145. 45. 57.,v 14. 7. 14.,steel)
            tube b (aerial 51.) (aerial 111.) 2.6 8 ivory
            for j in 0..4 do
                let y = 64.+float j*9.
                let width = 23.-float j*3.
                beam b (p (145.-width) y 57.) (p (145.+width) y 57.) 1.34 patina
                b.Box(aerial y,v 4. 2. 3.,bronze)
            b.Box(aerial 112.,v 2.8 2.8 2.8,amber)
        // Seitlich am Rettungsdeck ist der Zugangsweg beleuchtet. Das
        // weiße Kreuz auf grünem Grund ist aus der Anflugrichtung sichtbar.
        CivilStations.tower b 0. 0. [|123.,36.;132.,45.;138.,51.;142.,51.|] steel
        CivilStations.cylinder b 0. 0. 141. 143.5 47. harbor
        b.Box(v 0. 144. 0.,v 28. 0.88 7.,white)
        b.Box(v 0. 144. 0.,v 7. 1. 28.,white)
        for j in 0..23 do
            let mark t = v (49.*cos t) 143. (49.*sin t)
            let a = tau*float j/24.
            beam b (mark a) (mark (a+0.21)) 1.38 (if j%3=0 then white else guide))

    let shelter : CivilStations.Site =
        let barge x = frame (v (139.*x) 0. (38.*x)) 0.
        let barges = [|barge 0.;barge -1.;barge 1.|]
        let flanks =
            [|for s in sides do
                  for t in sides -> frame (v (217.*s) -15. (38.*s+86.*t)) 0.|]
        let levels =
            [|for i in 0..5 do
                  let w,d = 54.-float i*1.8,147.-float i*17.
                  let y = -51.+float i*29.
                  let floors =
                      [|for p in barges do
                            if i<3 || p.Offset.X=0. then frame (p.Offset+Vec3.up*y) 0.|]
                  part (terrace i w d) floors [|box 0. 14.5 0. (w+4.) 14.5 (d+5.)|]|]
        { Name="Notquartier Ufer 3"; Role="Das Rettungsdeck von oben anfliegen"
          Position=EchoLayout.shelter; Rotation=Quat.identity; Radius=360.
          Parts=[|part lighter barges
                      [|box 0. -84. 0. 65. 37. 157.;box 0. -77. -173. 51. 40. 22.
                        box 0. -69. -211. 33. 22. 18.;box 0. -74. 185. 51. 37. 32.|]
                  yield! levels
                  part lifeboat flanks [|box 0. 3. 0. 14. 14. 35.|]
                  part refuge once
                      [|box 0. 134. 0. 51. 11. 51.
                        for s in sides do
                            box (s*145.) 45. (57.+38.*s) 14. 7. 14.
                            box (s*145.) 82. (57.+38.*s) 18. 31. 3.
                            for t in sides do
                                let z = 38.*s+t*86.
                                box (s*70.) -42. z 24. 10. 20.
                                box (s*201.) -10. z 11. 14. 19.|]|]
          Lamps=[|v 0. 151. 0.;for s in sides do v (s*145.) 119. (57.+38.*s)|] }

    // Sechs liegende Druckflaschen um ein gemeinsames Füllrohr. Die schmalen
    // Stirnleitungen münden im Verteiler hinter der weißen Kupplung.
    let private bottle = mesh (fun b ->
        let enamel = MeshColor.rgb 0.91 0.935 0.866
        let section z r = ProceduralMeshes.ring(20,0.,121.,z,r,r)
        let neck z = v 0. 121. z
        b.Loft([|section -118. 15.;section -111. 28.;section -95. 42.
                 section -79. 48.;section 105. 48.;section 124. 42.
                 section 137. 28.;section 143. 9.|],true,true,enamel)
        for z,r,h,c in [-124.,16.,7.,steel;-108.,35.,3.,harbor;-61.,49.,7.,harbor
                        12.,48.5,2.,patina;79.,49.,7.,harbor;144.,14.,3.,bronze] do
            tube b (neck (z-h)) (neck (z+h)) r 20 c
        for z in [-61.;79.] do
            tube b (neck (z-3.)) (neck (z+3.)) 51. 20 steel
            b.Box(v 0. 67. z,v 15. 16. 11.,steel)
            for s in sides do
                b.Box(v (s*47.) 121. z,v 5. 10. 8.,bronze)
                beam b (v (48.*s) 121. z) (v (65.*s) 112. z) 5. steel
                b.Box(v (17.*s) 168. z,v 3. 4. 10.,ochre)
        // Werkstattmarke O₂ mit tiefgestellter Zwei auf der Außenseite.
        b.Box(v 0. 169. -20.,v 19. 1.4 19.,harbor)
        for s in sides do
            b.Box(v (-7.+s*6.) 171. -20.,v 1.7 1. 12.,ivory)
            b.Box(v -7. 171. (-20.+s*11.),v 6. 1. 1.7,ivory)
        for z in [-20.;-13.;-6.] do b.Box(v 10. 171. z,v 5. 1. 1.25,ivory)
        b.Box(v 14. 171. -16.,v 1. 1. 3.,ivory)
        b.Box(v 6. 171. -9.,v 1. 1. 3.,ivory)
        pipe b [|neck -128.;neck -145.;v 0. 104. -161.;v 0. 58. -161.|] 6.5 patina
        for s in sides do
            pipe b [|v (s*19.) 139. -103.;v (s*19.) 139. -129.;v (s*7.) 121. -134.|] 2.6 bronze
        b.Box(v 0. 121. -150.,v 8. 7. 2.,ochre)
        b.Box(v 0. 121. -153.,v 5. 2. 1.,white)
        // Wagebalken und beleuchtete Kontrollkanzel am hinteren Ende.
        b.Box(v 0. 65. 128.,v 26. 19. 23.,harbor)
        b.Box(v 0. 66. 151.,v 28. 10. 1.5,seam)
        for j in -2..2 do
            b.Box(v (float j*10.) 66. 153.,v 3.9 5. 1.,if j=1 then dark else warm)
        b.Box(v 0. 78. 153.,v 29. 2. 5.,ivory))

    let private filling = mesh (fun b ->
        let shaft z = v 0. 0. z
        tube b (shaft -170.) (shaft 151.) 54. 24 steel
        for z,r,h,c in [151.,58.,6.,harbor;158.,41.,2.,seam;161.,31.,2.,bronze
                        -162.,64.,12.,harbor;-177.,55.,5.,steel;-187.,48.,6.,bronze
                        -195.,43.,3.,seam] do
            tube b (shaft (z-h)) (shaft (z+h)) r 24 c
        let polar a r z = v (r*cos a) (r*sin a) z
        for i in 0..23 do
            let edge j = polar (tau*float j/24.) 39. -201.5
            beam b (edge i) (edge (i+1)) 3.5 white
        for i in 0..11 do
            let a = tau*float i/12.
            tube b (polar a 50. -176.) (polar a 50. -184.) 3. 8 ivory
            if i%2=0 then
                beam b (polar a 48. -181.) (polar a 42. -198.) 5. ochre
                beam b (polar a 42. -195.) (polar a 42. -201.) 3. amber
            beam b (polar a 26. 164.) (polar (a+0.32) 26. 164.) 1.9 guide)

    // Die Nockenscheibe läuft im festen Schutzkranz der Kupplung.
    let private cam = mesh (fun b ->
        for i in 0..5 do
            let a = tau*float i/6.
            let point r da = v (r*cos (a+da)) (r*sin (a+da)) -201.
            beam b (point 12. 0.) (point 29. 0.43) 3. bronze
            beam b (point 29. 0.18) (point 29. 0.68) 2.1 (if i=0 then amber else guide)
        tube b (v 0. 0. -198.) (v 0. 0. -203.) 14. 12 steel
        tube b (v 0. 0. -202.) (v 0. 0. -204.) 10. 12 guide)

    let oxygen : CivilStations.Site =
        let rack : CivilStations.Frame[] =
            [|for i in 0..5 ->
                  {Offset=Vec3.zero;Attitude=Quat.fromAxisAngle Vec3.unitZ (tau*float i/6.)}|]
        { Name="Sauerstoffspeicher Ost"; Role="Den weißen Anschluss an der Stirnseite anfliegen"
          Position=EchoLayout.oxygen; Rotation=Quat.identity; Radius=249.
          Parts=[|part bottle rack
                      [|box 0. 121. 12. 47. 50. 101.
                        box 0. 121. -104. 34. 34. 16.;box 0. 121. 128. 36. 36. 16.
                        box 0. 121. -134. 17. 17. 17.;box 0. 89. -158. 8. 32. 11.
                        box 0. 65. 132. 28. 19. 26.
                        for z in [-61.;79.] do box 0. 67. z 15. 16. 11.|]
                  part filling once
                      [|box 0. 0. 0. 54. 54. 161.;box 0. 0. -162. 62. 62. 13.
                        box 0. 0. -190. 47. 47. 15.|]
                  {part cam once [||] with Motion=CivilStations.Roll 0.28}|]
          Lamps=[|v 0. 0. -211.|] }
