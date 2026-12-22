namespace SpaceEngine

open System

/// Die Wohnorte am Rand der Hütte. Oben treiben die Verdichter einen kalten
/// Fallstrom an, unten hängt ein Dorf über einem gemeinsamen Strahlungsschild.
[<RequireQualifiedAccess>]
module OfenHabitats =
    let private v x y z = Vec3(x,y,z)
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private tower = CivilStations.tower
    let private drum = CivilStations.cylinder
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private sides = [|-1.;1.|]
    let private radial n =
        Array.init n (fun i -> frame Vec3.zero (2.*Math.PI*float i/float n))
    let private iron = MeshColor.metal 0.18 0.19 0.21
    let private basalt = MeshColor.rgb 0.063 0.057 0.053
    let private porcelain = MeshColor.rgb 0.75 0.68 0.54
    let private copper = MeshColor.metal 0.62 0.225 0.079
    let private red = MeshColor.rgb 0.41 0.074 0.027
    let private verdigris = MeshColor.rgb 0.046 0.343 0.322
    let private water = MeshColor.glass 0.043 0.25 0.32 0.28
    let private frost = MeshColor.glow 0.21 0.96 1. 0.91
    let private amber = MeshColor.glow 1. 0.53 0.09 0.94
    let private window i =
        match abs i % 11 with
        | 0 | 2 | 5 | 7 -> MeshColor.glass 0.038 0.052 0.058 0.06
        | 3 | 9 -> MeshColor.glass 1. 0.79 0.45 0.78
        | _ -> MeshColor.glass 1. 0.42 0.12 0.87

    // Ein Zwölftel des Wasserwerks. Die Wohnzeilen liegen an der Innenseite,
    // die außenliegenden Drucktanks sind bis hinunter zur Hütte sichtbar.
    let private cistern = mesh (fun b ->
        let deck d w y h c =
            let face r =
                let x = r * tan (Math.PI/12.)
                [|v -x (y-h) r; v x (y-h) r; v x (y+h) r; v -x (y+h) r|]
            b.Hexahedron(Array.append (face (d-w)) (face (d+w)),c)
        deck 153. 29. 0. 18. iron
        deck 149. 28.5 -17. 5. verdigris
        deck 151. 31.5 18. 3. porcelain
        deck 133. 10. 24. 3.5 iron
        deck 131. 9. 27.5 0.65 frost
        for i in 0..5 do
            let y = float i*4.8-12.
            deck 124. 3.8 y 0.64 porcelain
            for j in -5..5 do
                b.Box(v (float j*5.7) (y+2.25) 123.6,v 2.19 1.27 0.55,window (j+7*i))
        for s in sides do
            let x = s*22.
            tower b x 183. [|-54.,5.;-48.,14.;-39.,17.;27.,17.;36.,12.;39.,5.|] porcelain
            for y in [-35.;-9.;18.] do
                drum b x 183. y (y+3.) 17.9 verdigris
            drum b x 183. -31. -26. 17.2 water
            drum b x 183. 14. 16. 17.25 frost
            IndustryMeshes.pipeRun b [|v x 38. 183.;v x 46. 183.;v x 46. 151.;v x 19. 151.|] 2.6 copper
            tube b (v x -49. 183.) (v (x*0.75) -18. 126.) 3.2 12 iron
            beam b (v (s*32.) -18. 120.) (v (s*32.) 22. 120.) 1.25 copper
        b.Box(v 0. -1. 183.,v 4. 25. 4.,verdigris)
        for y in [-17.;-9.;-1.;7.;15.] do b.Box(v 0. y 187.,v 2.9 1.8 0.6,frost))

    // Langsam umlaufende, gefaltete Kondensatorflügel unter dem festen Ring.
    // Jede Rippe ist ein eigenes Trapez, die Achse bleibt ganz frei.
    let private vane = mesh (fun b ->
        let tip t u h =
            v (t*45.+u*(51.-t*28.)) (-95.+t*t*159.+u*12.+h) (134.+t*157.)
        beam b (tip 0. 1. 0.) (tip 0. -1. 0.) 2. iron
        for s in sides do
            beam b (tip 0. s 0.) (v (s*26.) -19. 149.) 2. copper
        for i in 0..9 do
            let a,d = float i/10.,float (i+1)/10.
            let panel h = [|tip a -1. h;tip d -1. h;tip d 1. h;tip a 1. h|]
            b.Hexahedron(Array.append (panel -1.) (panel 1.),if i%3=0 then verdigris else water)
            beam b (tip a -1. 1.1) (tip a 1. 1.1) 0.84 porcelain
            for s in sides do
                beam b (tip a s 0.) (tip d s 0.) 1.82 iron
                beam b (tip a s 1.9) (tip d s 1.9) 0.54 frost
        beam b (tip 1. -1. 0.) (tip 1. 1. 0.) 2.1 frost)

    let taukranz : CivilStations.Site =
        let rotor = part vane (radial 8)
                        [| for i in 0..6 do
                               let t = (float i+0.5)/7.
                               yield box (45.*t) (-95.+159.*t*t) (134.+157.*t)
                                         (54.-28.*t) (15.+23.*t) 11.6
                           yield box 0. -55. 142. 48. 37. 10. |]
        { Name="Wasserwerk »Taukranz«"; Role="Wohnring · Kaltstrom durch die Mitte"
          Position=OfenLayout.taukranz; Rotation=Quat.identity; Radius=318.
          Parts=[|part cistern (radial 12)
                      [|box 0. 3. 151. 39. 25. 31.
                        for s in sides do box (s*22.) -3. 183. 17. 49. 17.|]
                  {rotor with Motion=CivilStations.Spin 0.036}|]
          Lamps=[|for f in radial 6 -> Quat.rotateVec3 f.Attitude (v 0. 29. 131.)|] }

    // Vier Druckglocken hängen an einem gemeinsamen Träger über dem Basaltschild.
    // Zwischen den Glocken bleiben zwei querende, ebene Einflugschneisen frei.
    let private bell = mesh (fun b ->
        tower b 0. 0. [|-37.,18.;-31.,45.;-24.,51.;-16.,47.;34.,44.;53.,36.;66.,20.;67.,9.|] red
        drum b 0. 0. -33. -27. 52. copper
        drum b 0. 0. -27. -23. 53. basalt
        drum b 0. 0. -23. -21. 52. amber
        drum b 0. 0. 60. 83. 18. iron
        drum b 0. 0. 69. 74. 20. copper
        for j in 0..7 do
            let y = -17.+float j*6.46
            let r = 48.5-float j*0.42
            drum b 0. 0. y (y+1.6) (r+1.) (if j%3=0 then copper else porcelain)
            drum b 0. 0. (y+1.6) (y+6.46) r basalt
            for k in 0..35 do
                let a = Math.PI*float k/18.
                let point u d h = v (d*sin a+u*cos a) (y+h) (d*cos a-u*sin a)
                let face d = [|point -2.46 d 2.4;point 2.46 d 2.4;point 2.46 d 5.37;point -2.46 d 5.37|]
                b.Hexahedron(Array.append (face (r-0.31)) (face (r+0.23)),window (5*k+3*j))
        for k in 0..11 do
            let a = Math.PI*(float k+0.5)/6.
            let p d y = v (d*sin a) y (d*cos a)
            beam b (p 51. -26.) (p 46. 34.) 1.32 iron
            beam b (p 46. 34.) (p 18. 69.) 1.42 copper
            if k%3=0 then tube b (p 42. 38.) (p 24. 64.) 3.4 8 porcelain)

    let private shield = mesh (fun b ->
        let wedge r y half =
            let w = r*tan (Math.PI/16.)*0.995
            [|v -w (y-half) r; v w (y-half) r;v w (y+half) r;v -w (y+half) r|]
        for i in 0..3 do
            let r = 38.+float i*50.
            let y = -66.-float i*4.
            b.Hexahedron(Array.append (wedge r y 5.) (wedge (r+49.7) (y-4.) 5.),if i%2=0 then iron else basalt)
            beam b (v 0. (y-6.) r) (v 0. (y-10.) (r+50.)) 2.2 copper
            beam b (v 0. (y+5.) r) (v 0. (y+1.) (r+50.)) 1.4 iron
        b.Box(v 0. -82. 234.,v 44. 7. 4.7,copper)
        for s in sides do
            b.Box(v (s*23.) -82. 239.,v 13. 1.3 0.55,amber)
            beam b (v 0. -72. 176.) (v (s*39.) -76. 234.) 2.3 basalt)

    let private gantry = mesh (fun b ->
        for s in sides do
            let p x y z = v (x*s) y z
            for t in sides do
                let here d h = p d h (t*d)
                tube b (here 105. 78.) (here 105. 117.) 9. 12 iron
                beam b (here 105. 112.) (here 10. 144.) 6.5 copper
                beam b (here 105. 85.) (here 10. 116.) 5. iron
                for i in 0..4 do
                    let u = float i/5.
                    let pt a h = here (105.-95.*a) (85.+32.*a+h)
                    beam b (pt u 0.) (pt (u+0.1) 27.) 2.1 porcelain
                    beam b (pt (u+0.1) 27.) (pt (u+0.2) 0.) 2.1 iron
                tube b (here 105. -74.) (here 105. -32.) 11. 12 iron
            tube b (p 105. 89. -105.) (p 105. 89. 105.) 4. 10 iron
            tube b (v -105. 89. (s*105.)) (v 105. 89. (s*105.)) 4. 10 iron
        tower b 0. 0. [|104.,12.;112.,27.;135.,26.;146.,33.;155.,14.|] iron
        drum b 0. 0. 136. 140. 28. amber
        IndustryMeshes.mast b (v 0. 154. 0.) 39. 3.2
        IndustryMeshes.dish b 16. 151. 0. 10.
        drum b 0. 0. -81. -60. 40. basalt
        // Vier beleuchtete Stege zeigen beim flachen Anflug die kühle Mitte.
        drum b 0. 0. -60. -58. 37. copper
        drum b 0. 0. -58. -57. 31. iron
        IndustryMeshes.socket b (v 0. -57. 0.) Vec3.up 17. porcelain water
        for i in 0..3 do
            let q = Quat.fromAxisAngle Vec3.up (float i*Math.PI*0.5)
            let pt x d h = Quat.rotateVec3 q (v x (h-55.-0.085*d) d)
            for s in sides do
                beam b (pt (s*12.) 32. 0.) (pt (s*12.) 232. 0.) 2.8 iron
                for j in 0..8 do
                    let d = 38.+float j*22.
                    beam b (pt (s*12.) d 3.) (pt (s*12.) (d+12.) 3.) 1.35 frost
            for j in 0..22 do
                let d = 35.+float j*8.6
                beam b (pt -10. d 0.) (pt 10. d 0.) 2.2 (if j%4=0 then copper else basalt)
        IndustryMeshes.socket b (v 0. -80. 0.) -Vec3.up 24. copper red)

    let glockengrund : CivilStations.Site =
        let towers = [|for x in sides do for z in sides -> frame (v (x*105.) 0. (z*105.)) 0.|]
        { Name="Hängesiedlung »Glockengrund«"; Role="Im Kreuz der vier Glocken kühlt der Rumpf"
          Position=OfenLayout.glockengrund; Rotation=Quat.identity; Radius=265.
          Parts=[|part bell towers
                      [|box 0. -24. 0. 45. 9. 45.;box 0. 8. 0. 39. 25. 39.
                        box 0. 45. 0. 31. 12. 31.;box 0. 84. 0. 15. 30. 15.
                        box 0. -51. 0. 11. 20. 11.|]
                  part shield (radial 16)
                      [|box 0. -69. 85. 20. 10. 49.;box 0. -78. 187. 39. 11. 52.|]
                  part gantry CivilStations.once
                      [|box 0. -70. 0. 39. 12. 39.;box 0. 132. 0. 25. 24. 25.
                        box 0. 174. 0. 4. 20. 4.
                        for x in sides do
                            box (x*105.) 89. 0. 4. 4. 105.
                            box 0. 89. (x*105.) 105. 4. 4.
                            for z in sides do
                                for d in [32.;62.;92.] do box (x*d) (133.-d*0.32) (z*d) 16. 19. 16.|]|]
          Lamps=[|v 0. 193. 0.;for f in radial 4 do Quat.rotateVec3 f.Attitude (v 0. -74. 238.)|] }
