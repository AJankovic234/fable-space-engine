namespace SpaceEngine

open System

/// Die alten Schleusenteile und Hafenmaschinen haben feste Körper. Lichter und
/// Messpunkte teilen die Ortsachsen, damit der Pilot auch ohne Zielmarke durchkommt.
[<RequireQualifiedAccess>]
module EchoSites =
    let private v x y z = Vec3(x,y,z)
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private steel = MeshColor.metal 0.23 0.30 0.32
    let private dark = MeshColor.metal 0.075 0.115 0.125
    let private paint = MeshColor.rgb 0.07 0.39 0.37
    let private chalk = MeshColor.rgb 0.81 0.73 0.57
    let private rust = MeshColor.metal 0.59 0.19 0.075
    let private lane = MeshColor.glow 0.02 0.91 0.95 0.83
    let private amber = MeshColor.glow 1. 0.50 0.08 0.95
    let private red = MeshColor.glow 1. 0.065 0.04 0.87
    let private sides = [|-1.;1.|]
    let private site name role position radius parts lamps : CivilStations.Site =
        { Name=name; Role=role; Position=position; Radius=radius
          Rotation=Quat.identity; Parts=parts; Lamps=lamps }

    // Versetzte, achteckige Rippen einer stillgelegten Frachtkanone.
    let private ribs =
        CivilStations.mesh (fun b ->
            for s in sides do
                let rail y = v (s*31.4) y 0.
                b.Box(rail 81.,v 3. 10. 11.,rust)
                b.Box(rail 93.,v 4. 3. 10.,chalk)
                tube b (rail 68.) (rail 98.) 1.6 8 steel
            b.Box(v 0. 85. 0.,v 29.5 5. 8.,dark)
            for s in sides do
                beam b (v -32. 73. (s*9.)) (v 32. 73. (s*9.)) 2.8 paint
                for j in -3..2 do
                    let x = float j*10.
                    beam b (v x 74. (s*9.)) (v (x+5.) 89. (s*9.)) 1.35 steel
                    beam b (v (x+5.) 89. (s*9.)) (v (x+10.) 74. (s*9.)) 1.35 steel
                b.Box(v 0. 72. (s*11.),v 22. 0.65 0.65,lane)
            for x in [-18.;0.;18.] do
                b.Box(v x 94. 0.,v 7. 4. 5.,chalk)
                b.Box(v x 94. 0.,v 6. 2. 5.3,dark))
    let private alongZ z angle : CivilStations.Frame =
        { Offset=v 0. 0. z; Attitude=Quat.fromAxisAngle Vec3.unitZ angle }
    let passage =
        let frames =
            [|for i in -2..2 do
                  for j in 0..7 -> alongZ (110.*float i) (float j*Math.PI/4. + float i*0.16)|]
        let rails = CivilStations.mesh (fun b ->
            for s in sides do
                for t in sides do
                    let p z = v (s*64.) (t*64.) z
                    tube b (p -242.) (p 242.) 3.6 10 steel
                    for i in -2..2 do
                        let z = float i*110.
                        tube b (p (z-13.)) (p (z+13.)) 5.8 10 rust
                        tube b (p (z-3.)) (p (z+3.)) 6. 10 lane)
        site "Schmugglerwinkel" "Beide Mündungen durchfliegen" EchoLayout.passage 273.
            [| CivilStations.part ribs frames [|box 0. 84. 0. 33. 14. 11.|]
               CivilStations.part rails CivilStations.once
                   [|for s in sides do for t in sides -> box (s*64.) (t*64.) 0. 5. 5. 242.|] |]
            [|for z in [-225.;225.] do for s in sides -> v (s*72.) 0. z|]

    // Vier konkave Kämme, zum roten Zentrum gerichtete Blitzableiter. Die
    // polaren Öffnungen und die Äquatorebene bleiben für die Bergung frei.
    let private comb = CivilStations.mesh (fun b ->
        let p x y = v x y (226. - 0.003*y*y)
        for x in [-26.;0.;26.] do
            for j in -7..6 do
                let y = float j*16.
                beam b (p x y) (p x (y+16.)) 4. dark
                beam b (p x y) (p x (y+16.) + v 0. 0. 13.) 1.7 rust
        for j in -7..7 do
            let y = float j*16.
            let r = 43. - abs (float j)*3.
            beam b (p -r y) (p r y) 4. steel
            for s in sides do
                let tip = p (s*r) y
                tube b tip (tip + v 0. 0. -22.) 1.8 8 chalk
                b.Box(tip + v 0. 0. -22.,v 1.9 1.9 2.7,red)
            if j%2=0 then b.Box(p 0. y + v 0. 0. 8.,v 19. 5. 8.,paint)
        tube b (v 0. 0. 226.) (v 0. 0. 269.) 15. 16 steel
        tube b (v 0. 0. 260.) (v 0. 0. 265.) 16. 16 red)
    let hole =
        let frames = Array.init 4 (fun i -> CivilStations.frame Vec3.zero (float i * Math.PI*0.5))
        site "Echoloch" "Bei freiem Band im Kern mit G auslesen" EchoLayout.hole 280.
            [|CivilStations.part comb frames
                  [|box 0. 0. 246. 15. 15. 23.
                    for j in -3..3 do
                        let y = float j * 32.
                        box 0. y (223.-0.003*y*y) (45.-abs y*0.18) 16. 22.|]|]
            [|for f in frames do for y in [-98.;0.;98.] -> Quat.rotateVec3 f.Attitude (v 0. y (if y=0. then 269. else 199.))|]

    // Umschlagkai aus zwei alten Schubdüsen, darüber die Werkstatt. Die
    // Pritsche bildet den Boden der freien Bucht, am Portal hängen drei Schilder.
    let private quayBody = CivilStations.mesh (fun b ->
        b.Box(v 0. -63. 0.,v 121. 7. 89.,dark)
        for x in -9..9 do
            b.Box(v (float x*12.) -55. 0.,v 5.7 1. 86.,if x%4=0 then paint else steel)
        for s in sides do
            let p y z = v (s*98.) y z
            tube b (p -47. -87.) (p -47. 91.) 26. 20 paint
            for z in [-81.;-31.;27.;83.] do tube b (p -47. (z-4.)) (p -47. (z+4.)) 28. 20 rust
            for z in [-57.;55.] do
                b.Box(p 23. z,v 17. 51. 17.,chalk)
                for y in [-16.;9.;39.;68.] do b.Box(p y z,v 18. 4. 18.,steel)
                beam b (p 12. z) (v (s*51.) 74. z) 5. rust
            for x in [45.;60.] do
                b.Box(v (s*x) -53. 0.,v 1. 1. 83.,lane)
            b.Box(p 85. 0.,v 26. 15. 86.,dark)
            for j in -5..5 do
                let z = float j*14.
                b.Box(p 87. z,v 27. 13. 6.,if j%3=0 then paint else rust)
                b.Box(p 87. z,v 27.5 3. 4.,amber)
        b.Box(v 0. 81. 0.,v 91. 10. 65.,steel)
        for x in [-42.;0.;42.] do
            b.Box(v x 90. 0.,v 18. 13. 71.,chalk)
            b.Box(v x 92. 0.,v 15. 5. 72.,dark)
            for j in -2..2 do b.Box(v (x+5.*float j) 92. 0.,v 1.7 3. 73.,amber)
        IndustryMeshes.mast b (v 0. 104. 0.) 51. 2.4
        IndustryMeshes.dish b -43. 104. 0. 16.)
    let quay =
        site "Kipperkai" "Im Laderaum zwischen den Düsen anhalten" EchoLayout.quay 194.
            [|CivilStations.part quayBody CivilStations.once
                  [|box 0. -61. 0. 121. 8. 89.; box 0. 87. 0. 92. 16. 70.
                    box 0. 129. 0. 3. 26. 3.;box -43. 114. 0. 16. 12. 16.
                    for s in sides do
                        box (s*98.) -47. 0. 27. 27. 89.
                        box (s*98.) 85. 0. 27. 15. 86.
                        for z in [-57.;55.] do
                            box (s*98.) 23. z 18. 51. 18.
                            box (s*73.) 54. z 12. 18. 18.|]|]
            [|for s in sides do for x in [-42.;0.;42.] -> v x 92. (s*75.)|]

    // Ein Frachtbrief liegt auf jeder Seite des auseinandergerissenen Pontons.
    let private barge = CivilStations.mesh (fun b ->
        b.Box(v 0. -12. 0.,v 26. 7. 84.,steel)
        for s in sides do
            let x = s*22.
            tube b (v x -18. -76.) (v x -18. 88.) 7. 10 dark
            for j in -3..3 do
                let z = float j * 23.
                beam b (v x -12. z) (v (x+4.*sin z) (14.+9.*cos z) z) 2. rust
        for j in -2..2 do
            let z = float j * 24.
            b.Box(v 1. 2. z,v 16. 7. 10.,if j=0 then chalk else paint)
            for k in -3..3 do b.Box(v (float k*4.5) 3. z,v 0.45 7. 10.4,dark)
        b.Box(v 0. 12. 0.,v 8. 2. 7.,amber)
        IndustryMeshes.mast b (v 0. -6. -72.) 35. 1.6)
    let ferry =
        let halves = [|for s in sides -> CivilStations.frame (v (s*108.) 0. 0.) (if s<0. then 0.34 else 2.85)|]
        site "Pfandfähre »Doppelmarke«" "Beide Frachtbriefe über den Decks mit G lesen" EchoLayout.ferry 212.
            [|CivilStations.part barge halves
                  [|box 0. -14. 0. 28. 10. 85.;box 0. 4. 0. 20. 9. 61.;box 0. 12. -72. 2. 18. 2.|]|]
            [|for f in halves -> f.Offset + v 0. 20. 0.|]

    let all =
        [| EchoHabitats.lippemund; EchoHabitats.muschel; passage; hole; quay; ferry
           EchoSupply.gardens; EchoSupply.shelter; EchoSupply.oxygen
           EchoRescue.havel; EchoRescue.pier; EchoRescue.watch
           EchoFrontier.cavern; EchoFrontier.colony
           EchoRelics.locks; EchoRelics.sounding; EchoRelics.sail |]
