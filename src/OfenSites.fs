namespace SpaceEngine

open System

/// Außenanlagen von Helios. Die Kennung bleibt über Spielstände stabil,
/// die Position ist zugleich der freie Arbeitspunkt des jeweiligen Bauwerks.
module OfenSites =
    type Job = Weigh | Tune | Remember | Cast | Prime | Bathe | Ledger
    type Work =
        { Key: string; Job: Job; Site: CivilStations.Site
          Unknown: string; Lure: float; Fee: int; Hint: string; Report: string }

    let private v x y z = Vec3(x,y,z)
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private drum = CivilStations.cylinder
    let private tube = IndustryMeshes.tube
    let private beam = ProceduralMeshes.beam
    let private sides = [|-1.;1.|]
    let private radial n = Array.init n (fun i -> frame Vec3.zero (float i * 2.*Math.PI/float n))
    let private iron = MeshColor.metal 0.18 0.20 0.22
    let private seam = MeshColor.rgb 0.046 0.049 0.055
    let private firebrick = MeshColor.rgb 0.47 0.125 0.048
    let private clay = MeshColor.rgb 0.70 0.60 0.41
    let private brass = MeshColor.metal 0.64 0.34 0.076
    let private oxide = MeshColor.rgb 0.05 0.31 0.29
    let private amber = MeshColor.glow 1. 0.56 0.09 0.92
    let private cyan = MeshColor.glow 0.12 0.86 1. 0.93
    let private warm = MeshColor.glass 1. 0.63 0.24 0.78
    let private dark = MeshColor.glass 0.04 0.065 0.073 0.13

    // Abguss durch die offene Krone. Vier Spannbacken halten die zwölf
    // einzelnen Schalen. Unter dem Messpunkt ist der erkaltete Guss sichtbar.
    let private casting =
        let shell = mesh (fun b ->
            let edge r y =
                let x = r * 0.264
                v -x y r,v x y r
            let band lo hi r0 r1 depth paint =
                let face delta =
                    let a,b = edge (r0+delta) lo
                    let c,d = edge (r1+delta) hi
                    [|a;b;d;c|]
                b.Hexahedron(Array.append (face 0.) (face depth),paint)
            band -62. 38. 52. 75. 11. iron
            band -49. 37. 49. 71. 5. clay
            for h in [-48.;-16.;16.] do
                let r = 63.+(h+62.)*0.23
                band h (h+26.) (r-1.) (r+5.) 4.2 firebrick
                band h (h+3.) r (r+0.7) 7. brass
            band 34. 43. 69. 69. 28. iron
            band 42. 44. 74. 74. 6. amber
            for x in sides do
                beam b (v (x*12.) -65. 66.) (v (x*19.) 35. 92.) 2.5 seam
                b.Box(v (x*17.) 44. 88.,v 1.9 1.4 2.2,clay))
        let jaw = mesh (fun b ->
            b.Box(v 0. -29. 97.,v 11. 51. 9.,iron)
            b.Box(v 0. 22. 98.,v 13. 6. 15.,brass)
            tube b (v 0. 0. 80.) (v 0. 0. 122.) 13. 12 seam
            IndustryMeshes.socket b (v 0. 0. 122.) Vec3.unitZ 13. brass amber
            tube b (v 0. -71. 22.) (v 0. -71. 105.) 8. 10 iron
            for x in sides do
                beam b (v (x*9.) -77. 93.) (v (x*9.) 2. 118.) 2.3 brass)
        let basePlate = mesh (fun b ->
            drum b 0. 0. -76. -61. 66. seam
            drum b 0. 0. -62. -50. 54. iron
            drum b 0. 0. -50. -46. 49. firebrick
            IndustryMeshes.socket b (v 0. -46. 0.) Vec3.up 24. brass seam
            for k in 0..5 do
                let a = Math.PI*float k/3.
                let p d = v (d*sin a) -45. (d*cos a)
                beam b (p 26.) (p 47.) 0.8 amber)
        [|part shell (radial 12)
              [|for i in 0..3 do
                    let y = float i*26.-49.
                    let r = 62.+float i*6.
                    yield box 0. y r (r*0.265) 13. 11.
                yield box 0. 39. 83. 23. 5. 14.|]
          part jaw (radial 4) [|box 0. -25. 99. 13. 54. 12.;box 0. 0. 112. 13. 13. 11.
                                box 0. -71. 73. 9. 8. 34.|]
          part basePlate CivilStations.once [|box 0. -61. 0. 49. 16. 49.|]|]

    // Löschdepot. Zwischen den hohen Druckflaschen bleibt die Kuppelstelle
    // von beiden Seiten offen. Die beiden Düsen schauen in diese Gasse.
    let private fireStation =
        let tank = mesh (fun b ->
            CivilStations.tower b 0. 0. [|-91.,9.;-84.,24.;-64.,31.;66.,31.;83.,24.;90.,10.|] firebrick
            for y in [-62.;-32.;29.;59.] do
                drum b 0. 0. y (y+4.) 32.5 iron
                drum b 0. 0. (y+4.) (y+6.) 32. clay
            drum b 0. 0. -20. 20. 31.5 clay
            drum b 0. 0. 9. 12. 32. oxide
            drum b 0. 0. 89. 97. 11. iron
            IndustryMeshes.socket b (v 0. 97. 0.) Vec3.up 9. brass cyan
            for k in 0..7 do
                let a = Math.PI*float k/4.
                let at y = v (32.*cos a) y (32.*sin a)
                tube b (at -70.) (at 71.) 1.3 8 iron
            for y in -4..4 do b.Box(v 0. (float y*3.) 31.7,v (if y%2=0 then 4. else 2.) 0.55 0.4,seam))
        let frameMesh = mesh (fun b ->
            for s in sides do
                let x = 89.*s
                let pt d y = v (s*d) y 0.
                for y in [-49.;49.] do
                    tube b (v x y -43.) (v x y 43.) 10. 10 iron
                    beam b (pt 89. y) (pt 47. 0.) 3.2 iron
                IndustryMeshes.pipeRun b [|pt 89. -49.;pt 48. -49.;pt 48. 0.|] 4.8 brass
                tube b (pt 74. 0.) (pt 44. 0.) 12. 12 iron
                IndustryMeshes.socket b (pt 43. 0.) (Vec3.unitX * -s) 10. clay cyan
                beam b (v -89. -97. (s*42.)) (v 89. -97. (s*42.)) 6. iron
                for z in sides do
                    tube b (v x -98. (z*42.)) (v x -81. (z*42.)) 10. 10 iron
                    beam b (v x -97. (z*42.)) (v (x*0.42) -97. (-z*42.)) 2.2 clay
            b.Box(v 0. -95. 0.,v 30. 11. 47.,oxide)
            for x in -2..2 do b.Box(v (float x*10.) -95. 47.5,v 3.5 2. 0.75,warm))
        [|part tank [|for x in sides do for z in sides -> frame (v (x*89.) 0. (z*42.)) 0.|]
              [|box 0. 0. 0. 29. 70. 29.;box 0. 0. 0. 21. 85. 21.;box 0. 91. 0. 10. 7. 10.|]
          part frameMesh CivilStations.once
              [|box 0. -95. 0. 30. 11. 47.
                for s in sides do
                    box (s*67.) 0. 0. 26. 12. 12.
                    box (s*48.) -28. 0. 5. 24. 5.
                    box 0. -97. (s*42.) 95. 8. 7.
                    box (s*60.) -97. 0. 29. 5. 42.|]|]

    // Schichtbad. Das Schiff fliegt über den offenen Wärmetauscher, zwischen
    // zwei gekachelten Badehäusern mit gläsernen Tonnendächern.
    let private bath =
        let house = mesh (fun b ->
            b.Box(v 0. 0. 0.,v 25. 29. 84.,oxide)
            for s in sides do
                let x = s*25.
                for y in [-24.;-13.;-2.;9.;20.] do
                    b.Box(v x y 0.,v 1.4 1.1 85.,clay)
                    for j in -8..8 do
                        let c = if (int y+j*3)%7=0 then dark else warm
                        b.Box(v x (y+5.4) (float j*9.5),v 0.8 2.8 3.4,c)
                for i in -3..3 do
                    b.Box(v (float i*6.6) 0. (s*84.),v 2. 20. 1.1,iron)
                    b.Box(v (float i*6.6) 7. (s*85.),v 1.4 10. 0.5,warm)
            for i in 0..11 do
                let p k z =
                    let a = Math.PI*float k/12.
                    v (25.*cos a) (29.+20.*sin a) z
                let panel z = [|p i z;p (i+1) z;p (i+1) z - Vec3.up;p i z - Vec3.up|]
                b.Hexahedron(Array.append (panel -84.) (panel 84.),MeshColor.glass 0.08 0.42 0.44 0.32)
                for j in -4..4 do
                    let z = float j*21.
                    beam b (p i z) (p (i+1) z) 0.89 brass
            for z in [-72.;72.] do
                drum b 0. z 45. 80. 6. iron
                drum b 0. z 76. 79. 7. clay
                drum b 0. z 80. 82. 5. cyan)
        let exchanger = mesh (fun b ->
            drum b 0. 0. -66. -52. 65. iron
            for i in 0..5 do
                let r = 55.-float i*8.
                let y = -51.+float i*1.6
                drum b 0. 0. y (y+1.) r (if i%2=0 then brass else cyan)
                drum b 0. 0. (y-1.) y r seam
            for s in sides do
                b.Box(v (s*79.) -41. 0.,v 28. 12. 86.,iron)
                for i in -4..4 do
                    let z = 17.*float i
                    b.Box(v (s*79.) -42. z,v 29. 6. 5.,brass)
                for z in sides do
                    beam b (v (s*85.) -50. (z*70.)) (v 0. -63. (z*44.)) 4.5 oxide
                    tube b (v (s*82.) -40. (z*59.)) (v 0. -58. (z*32.)) 3.6 8 clay)
        [|part house [|for s in sides -> frame (v (s*79.) 0. 0.) 0.|]
              [|box 0. 0. 0. 26. 29. 85.;box 0. 38. 0. 20. 10. 84.
                for z in sides do box 0. 64. (z*72.) 6. 18. 6.|]
          part exchanger CivilStations.once
              [|box 0. -55. 0. 52. 12. 52.
                for s in sides do box (s*79.) -41. 0. 28. 12. 86.|]|]

    // Ein ausgelagerter Frachtplatz. Die leere Lücke einer ganzen
    // Containerreihe gibt den Blick auf die blaue Plombe am hinteren Stapel frei.
    let seal = v 0. 0. -78.
    let private yard =
        let crate paint = mesh (fun b ->
            b.Box(Vec3.zero,v 15. 12. 30.,paint)
            for s in sides do
                for t in sides do
                    b.Box(v (s*15.) (t*12.) 0.,v 1. 1. 31.,iron)
                    b.Box(v (s*15.) 0. (t*30.),v 1. 12. 1.,iron)
                for k in -4..4 do
                    b.Box(v (s*15.) 0. (float k*6.),v 0.65 11.8 1.2,seam)
                for x in sides do
                    b.Box(v (x*7.) 0. (s*30.),v 6.4 10.8 0.65,iron)
                    tube b (v (x*5.) -9. (s*31.)) (v (x*5.) 9. (s*31.)) 0.7 6 clay
                b.Box(v 9. 6. (s*31.),v 3.6 2. 0.6,clay))
        let pallets =
            [|for s in sides do
                  for col in 0..1 do
                      for j in 0..2 do
                          let count = 2 + (int s + j + col + 2)%4
                          for i in 0..count-1 do
                              yield (i+j*2+col)%3, frame (v (s*(59.+float col*33.)) (float i*26.-26.) (float j*63.-48.)) 0.
              for i in -1..1 do yield 2,frame (v 0. (float i*26.) -96.) (Math.PI/2.)|]
        let platform = mesh (fun b ->
            b.Box(v 0. -44. 0.,v 117. 5. 119.,iron)
            for s in sides do
                for j in -6..6 do
                    b.Box(v (s*35.) -38. (float j*17.),v 1.2 0.6 5.,amber)
                b.Box(v (s*112.) -34. 0.,v 4. 5. 119.,brass)
                IndustryMeshes.mast b (v (s*96.) -39. -109.) 142. 7.
            b.Box(seal,v 8. 8. 2.,seam)
            IndustryMeshes.socket b (seal+v 0. 0. 2.) Vec3.unitZ 6. brass cyan)
        [|for i,c in Array.indexed [|firebrick;oxide;brass|] do
              let copies = pallets |> Array.choose (fun (n,p) -> if n=i then Some p else None)
              yield part (crate c) copies [|box 0. 0. 0. 16. 13. 31.|]
          yield part platform CivilStations.once
                    [|box 0. -44. 0. 117. 5. 119.;box 0. 0. -78. 8. 8. 3.
                      for s in sides do box (s*96.) 32. -109. 2. 71. 2.|]|]

    // +Z zeigt zur Hütte. Der Anflug auf den Schmelztiegel erfolgt von oben.
    let private work job key name role (p: Vec3) radius parts lamps unknown lure fee hint report =
        let d = p - Universe.sectors.[1].Outpost.Position
        let site : CivilStations.Site =
            { Name=name; Role=role; Position=p; Rotation=Quat.lookRotation (v d.X 0. d.Z) Vec3.up
              Radius=radius; Parts=parts; Lamps=lamps }
        { Job=job; Key=key; Site=site; Unknown=unknown; Lure=lure; Fee=fee; Hint=hint; Report=report }

    let scale =
        work Weigh "of-waage" "Hüttenwaage »Ehrliches Pfund«" "Beide Portale in einem Zug durchfliegen"
            (v -2540. 480. 2630.) 215. OfenWorks.scale
            [|for x in sides do for z in sides -> v (119.*x) 84. (85.*z)|]
            "Zwei Messportale" 3300. 130
            "zwei Messportale über dem alten Ofen. Wer durch beide fliegt, sieht sein Gewicht auf dem Frachtzettel"
            "Die Waage zieht bei jedem Durchflug genau 38 Kilo ab. Kalle hat beide Messprotokolle aufgehoben."

    let radio =
        work Tune "of-fluesterblech" "Schwarzsender »Flüsterblech«" "Den hellen Empfangskopf 3 s anpeilen"
            (v -4100. 1910. -2100.) 225. OfenWorks.radio
            [|v 0. 0. -55.;v 86. 143. -111.;v 118. 123. -109.|]
            "Abgehacktes Klopfsignal" 3550. 145
            "eine Schüssel aus Blechflicken weit hinter der Filterbank. Halt die Nase auf den hellen Kopf, dann hörst du den Rückkanal"
            "Da liest jemand die Frühschicht von Schacht neun vor. Die Uhr im Hintergrund schlägt gerade dreizehn."

    let memorial =
        work Remember "of-platz-38" "Markensteg »Platz 38«" "Zwischen den Grubenlampen 4 s stillhalten"
            (v -5060. 130. 260.) 175. OfenWorks.memorial
            [|v -54. 14. -90.;v 54. 14. -90.;v -54. -13. 126.;v 54. -13. 126.|]
            "Zwei Reihen Grubenlicht" 3050. 115
            "zwei Reihen Grubenlampen über den vier Glocken. Wenn die Triebwerke schweigen, hörst du die Marken anschlagen"
            "Siebenunddreißig Namen und eine blanke Marke. Die letzte hängt hier jeden Morgen an einem anderen Haken."

    let mould =
        work Cast "of-fingerhut" "Gussform »Fingerhut«" "Von oben in den Tiegel · kalte Probe mit G"
            (v 2530. -900. 2260.) 155. casting
            [|for f in radial 4 -> Quat.rotateVec3 f.Attitude (v 0. 45. 87.)|]
            "Glühende Gussform" 2420. 165
            "eine offene Form unter der Schmelzreserve. Wenn der Rand bernsteinfarben blinkt, kannst du von oben an die Probe"
            "Das ist dasselbe Metall wie an den Türen von Schacht neun. Laut Lieferschein haben sie hier bloß Pfannen gegossen."

    let depot =
        work Prime "of-loeschdepot" "Löschdepot »Letzter Tropfen«" "Zwischen den Düsen mit G die Pumpe starten"
            (v -3340. -670. 3060.) 165. fireStation
            [|v -43. 0. 0.;v 43. 0. 0.|]
            "Vier rote Druckflaschen" 2570. 140
            "vier rote Löschflaschen unterhalb der Waage. Die Pumpe dazwischen lässt sich vom Schiff aus starten"
            "Endlich Druck auf der Reserveleitung. Löschzug Neun kann hier wieder auffüllen. Die Kühlfahne gehört dir."

    let baths =
        work Bathe "of-werksbad" "Werksbad »Samstag«" "Mit mindestens 20 % Hitze über den Tauscher"
            (v -625. -1020. 4350.) 175. bath
            [|for x in sides do for z in sides -> v (79.*x) 83. (72.*z)|]
            "Warme Fenster im Dampf" 3100. 120
            "ein gekacheltes Badehaus weit unterhalb vom Kestrel-Anflug. Die heizen das Wasser mit der Abwärme der Kutter"
            "Warmwasser bis zum Schichtwechsel! An der Garderobe hängt noch eine Jacke mit dem Abzeichen vom alten Löschzug."

    let store =
        work Ledger "of-pfandlager" "Pfandlager »Doppelte Bücher«" "Blaue Plombe am Ende der Gasse mit G lesen"
            (v 4440. 90. -1710.) 205. yard
            [|seal+v 0. 0. 4.;v -96. 103. -109.;v 96. 103. -109.|]
            "Unverzeichnete Fracht" 3060. 135
            "einen Stapel Container hinter der Raureif-Linie. Die blaue Plombe findest du ganz hinten in der freien Gasse"
            "Dieselbe Seriennummer steht auf zwei Frachtbriefen. Einmal für Filter nach Helios, einmal für Altmetall nach Drift-9."

    let all = [|scale;radio;memorial;mould;depot;baths;store|]
    let local (work: Work) p = Quat.rotateVec3 (Quat.conjugate work.Site.Rotation) (p-work.Site.Position)
    let world (work: Work) p = work.Site.Position + Quat.rotateVec3 work.Site.Rotation p
