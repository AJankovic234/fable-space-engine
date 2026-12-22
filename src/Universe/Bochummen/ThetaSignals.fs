namespace SpaceEngine

open System

/// Außenanlagen an den beiden alten Empfangsleitungen von Theta.
[<RequireQualifiedAccess>]
module ThetaSignals =
    let private v x y z = Vec3(x,y,z)
    let private tau = 2.*Math.PI
    let private sides = [|-1.;1.|]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private frame = CivilStations.frame
    let private block = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private box (b:MeshBuilder) x y z w h d c = b.Box(v x y z,v w h d,c)
    let private steel = MeshColor.metal 0.26 0.32 0.40
    let private silver = MeshColor.metal 0.67 0.72 0.8
    let private bronze = MeshColor.metal 0.59 0.25 0.09
    let private rust = MeshColor.rgb 0.48 0.075 0.035
    let private dark = MeshColor.rgb 0.032 0.04 0.059
    let private shell = MeshColor.rgb 0.85 0.85 0.75
    let private ochre = MeshColor.rgb 0.96 0.43 0.04
    let private amber = MeshColor.glow 1. 0.46 0.07 0.94
    let private cyan = MeshColor.glow 0.025 0.89 1. 0.96
    let private purple = MeshColor.glow 0.61 0.24 1. 0.93
    let private site name role position radius parts lamps : CivilStations.Site =
        {Name=name; Role=role; Position=position; Rotation=Quat.identity
         Radius=radius; Parts=parts; Lamps=lamps}

    // Zwei Kämme aus Lichtleitern schreiben und lesen die Kontur des Gleiters.
    // Das offene Volumen zwischen ihnen bleibt der Projektion vorbehalten.
    let private comb = mesh (fun b ->
        box b 0. -57. 0. 22. 20. 247. dark
        for z in [-221.;-110.;0.;110.;221.] do
            box b 0. -57. z 28. 27. 13. bronze
            box b 0. -55. z 29. 28. 4. silver
        for i in -10..10 do
            let z = float i*22.
            let h = 74. + 76.*cos (float i*0.49)
            tube b (v 0. -35. z) (v 0. h z) 7. 8 steel
            tube b (v 0. h z) (v 0. (h+24.) z) 6. 8 cyan
            beam b (v 0. h z) (v 29. (h+19.) z) 3. silver
            box b 31. (h+19.) z 4. 6. 6. purple
        for s in sides do
            tube b (v (26.*s) -65. -267.) (v (26.*s) -65. 267.) 7. 12 bronze
            for i in 0..15 do
                let z = float i*32.-240.
                box b (s*31.) -64. z 5. 4. 10. cyan)
    let recorder =
        let pair = [|frame (v -203. 0. 0.) 0.;frame (v 203. 0. 0.) Math.PI|]
        site "Nachlaufkammer" "Zwischen den Lichtkämmen der eigenen Spur begegnen"
            (v 1050. 3870. 2020.) 390.
            [|part comb pair
                  [|yield block 0. -57. 0. 33. 24. 258.
                    for i in -10..10 do
                        let h = 74.+76.*cos (float i*0.49)
                        yield block 0. ((h-12.)/2.) (float i*22.) 7. ((h+60.)/2.) 7.
                        yield block 17. (h+12.) (float i*22.) 17. 12. 6.|]|]
            [|for i in -5..5 do
                for s in sides do yield v (s*164.) -50. (float i*44.)|]

    // Zwei Sätze gegeneinander laufender Lichtwellen in einem ruhenden
    // Facettenspiegel. Das Feld ist durchlässig, die Randsegmente sind massiv.
    let private radial a r z = v (r*cos a) (r*sin a) z
    let private facets : CivilStations.Frame[] =
        Array.init 12 (fun i -> {Offset=Vec3.zero;Attitude=Quat.fromAxisAngle Vec3.unitZ (tau*float i/12.)})
    let private coil = mesh (fun b ->
        let a = tau/24.
        for s in sides do
            for r in [233.;289.] do
                beam b (radial -a r (s*44.)) (radial a r (s*44.)) 9. silver
            box b 266. 0. (s*40.) 38. 36. 10. dark
            box b 255. 0. (s*52.) 20. 21. 4. bronze
            box b 255. 0. (s*57.) 13. 13. 2. cyan
        for i in -4..4 do
            box b 263. (float i*12.) 0. 42. 4. 29. bronze
        tube b (v 204. 0. 0.) (v 322. 0. 0.) 12. 10 steel
        box b 204. 0. 0. 6. 9. 9. purple)
    let private ripples = mesh (fun b ->
        for i in 0..7 do
            let angle = float i*tau/8.
            for j in 0..13 do
                let wave k =
                    let t = float k/14.
                    radial (angle+t*t*1.35) (19.+t*175.) (12.*sin (t*tau))
                beam b (wave j) (wave (j+1)) (1.+float j*0.13) (if i%2=0 then cyan else purple))
    let reflector =
        let glint sign =
            {part ripples [|frame (v 0. 0. (sign*15.)) 0.|] [||] with Motion=CivilStations.Roll (sign*0.41)}
        site "Rückstoßspiegel" "Vor dem Spiegel G drücken, während der Gleiter auf ihn zufliegt"
            (v -4200. -2680. 1230.) 345.
            [|part coil facets [|block 265. 0. 0. 40. 64. 51.;block 260. 0. 0. 60. 13. 12.|]
              glint 1.; glint -1.|]
            [|for i in 0..11 -> radial (float i*tau/12.) 195. 0.|]

    // Der Horizont ist gegenüber dem Sektor um 45 Grad gekippt. Ein
    // Bernsteinlicht markiert die Oberseite auch beim Anflug von hinten.
    let bank = Quat.fromAxisAngle Vec3.unitZ (Math.PI/4.)
    let top = Quat.up bank
    let private ruler = mesh (fun b ->
        for s in sides do
            box b (s*240.) 0. 0. 86. 15. 23. steel
            for z in sides do
                box b (s*239.) 0. (z*24.) 84. 4. 2. cyan
                for j in 0..10 do
                    let h = if j%5=0 then 24. else 11.
                    box b (s*(164.+15.*float j)) h (z*25.) 2. h 2. shell
            box b (s*144.) 0. 0. 16. 102. 31. dark
            box b (s*127.) 0. 0. 2. 100. 24. cyan
            for y in sides do
                beam b (v (s*144.) (y*90.) 0.) (v (s*298.) (y*14.) 0.) 6. steel
                box b (s*144.) (y*97.) 0. 19. 9. 34. (if y>0. then ochre else silver)
                beam b (v (s*144.) (y*99.) 0.) (v 0. (y*158.) 0.) 4. silver
        for y in sides do
            tube b (v 0. (y*156.) -38.) (v 0. (y*156.) 38.) 27. 16 dark
            for z in sides do
                box b 0. (y*156.) (z*39.) 17. 17. 2. (if y>0. then amber else steel))
    let horizon =
        site "Künstlicher Horizont" "Den Gleiter mit Q oder E auf die geneigte Skala rollen"
            (v -3440. 1100. 3180.) 355.
            [|part ruler [|{Offset=Vec3.zero;Attitude=bank}|]
                  [|for s in sides do
                        yield block (s*144.) 0. 0. 19. 106. 32.
                        yield block (s*241.) 0. 0. 85. 20. 24.
                        yield block 0. (s*156.) 0. 26. 26. 39.
                        for k in sides do
                            for i in 1..5 do
                                let t = float i/6.
                                yield block (s*144.*t) (k*(158.-59.*t)) 0. 13. 7. 5.
                                yield block (s*(144.+t*154.)) (k*(90.-76.*t)) 0. 14. 10. 6.|]|]
            [|for s in sides -> Quat.rotateVec3 bank (v 0. 156. (s*44.))|]

    // Drei getrennte Wohnwagen der Nachtschicht. Die Fensterfront wird
    // erst nach der Starthilfe als zweite, leuchtende Schicht zugeschaltet.
    let private carriage = mesh (fun b ->
        box b 0. 0. 0. 84. 79. 55. dark
        for i in -2..2 do
            let y = float i*32.
            box b 0. (y-13.) 0. 88. 4. 60. shell
            for s in sides do
                box b (s*75.) y 0. 6. 13. 56. rust
                for j in -3..3 do
                    box b (float j*20.) y (s*56.) 9. 9. 2. steel
        box b 0. 80. 0. 90. 6. 61. rust
        for s in sides do
            tube b (v (s*54.) 85. 0.) (v (s*54.) 112. 0.) 16. 12 silver
            tube b (v (s*94.) -58. 0.) (v (s*94.) 80. 0.) 5. 8 bronze)
    let private windows = mesh (fun b ->
        for s in sides do
            for i in -2..2 do
                for j in -3..3 do
                    if (i+j*3)%5<>0 then box b (float j*20.) (float i*32.) (s*59.) 7. 7. 1. amber)
    let private trunk = mesh (fun b ->
        for s in sides do
            tube b (v -312. 0. (s*23.)) (v 312. 0. (s*23.)) 14. 12 silver
        box b 0. -122. 0. 39. 45. 32. steel
        box b 0. -169. 0. 44. 11. 40. ochre
        box b 0. -181. 0. 23. 3. 23. cyan)
    let district =
        let row = [|for i in -1..1 -> frame (v (220.*float i) 0. 0.) 0.|]
        site "Abgetrenntes Wohndeck 13" "Unter dem mittleren Wohnblock Starthilfe geben"
            (v 2550. -2260. 3170.) 350.
            [|part carriage row [|block 0. 0. 0. 91. 84. 60.;block 0. 98. 0. 70. 14. 16.|]
              part trunk once [|block 0. 0. 0. 310. 14. 37.;block 0. -132. 0. 41. 52. 36.|]
              part windows row [||]|]
            [|v 0. -190. 0.;v -315. 0. 0.;v 315. 0. 0.|]
    let contact = district.Position-Vec3.up*255.
    let all = [|recorder;reflector;horizon;district|]
