namespace SpaceEngine

open System

/// Repräsentative, aus einem Guss konstruierte Orbital-Architektur von Münsterwall (Sektor 10).
/// Materialwelt: warmer Baumberger Sandstein, Kalk-Elfenbein, Schiefer, Moosgrün, klares
/// Gewächshaus-Glas und gealtertes Messing — alle Anlagen über Versorgungskiele, Langkiele
/// und Fachwerk-Ringträger fest verankert, ohne freihängende Einzelteile.
[<RequireQualifiedAccess>]
module MuensterwallHabitats =
    let private v x y z = Vec3(x, y, z)
    let private tau = 2.0 * Math.PI
    let private sides = [| -1.0; 1.0 |]
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private once = CivilStations.once
    let private frame = CivilStations.frame
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube

    // Leuchtende dielektrische PBR-Palette für Baumberger Sandstein & Glasgärten.
    let internal sandstone = MeshColor.rgb 0.68 0.59 0.44
    let internal sandstoneDark = MeshColor.rgb 0.48 0.40 0.30
    let internal limestone = MeshColor.rgb 0.66 0.64 0.56
    let internal chalkWarm = MeshColor.rgb 0.80 0.76 0.66
    let internal slateRoof = MeshColor.rgb 0.19 0.22 0.25
    let internal workStone = MeshColor.rgb 0.28 0.27 0.24
    let internal basaltWet = MeshColor.rgb 0.14 0.16 0.17
    let internal mossGreen = MeshColor.rgb 0.24 0.36 0.23
    let internal agedBrass = MeshColor.rgb 0.72 0.56 0.28
    let internal copperInductor = MeshColor.rgb 0.20 0.36 0.31
    let internal seamDark = MeshColor.rgb 0.055 0.062 0.068

    // Metalle ausschließlich für Kiele, Fachwerk, Induktoren und Messing-Uhrwerk
    let internal keelSteel = MeshColor.metal 0.22 0.25 0.27
    let internal trussSteel = MeshColor.metal 0.30 0.32 0.33
    let internal brassMetal = MeshColor.metal 0.82 0.64 0.30

    // Sauberes Glas & Rückhaltewasser (frei vom Platten-Shader)
    let internal greenhouseGlass = MeshColor.glass 0.18 0.44 0.34 0.20
    let internal waterMirror = MeshColor.glass 0.04 0.09 0.10 0.28
    let internal clearPane = MeshColor.glass 0.08 0.14 0.18 0.12
    let internal warmGlass = MeshColor.glass 0.94 0.78 0.42 0.40

    // Zeichensprache (WELT_REGELN.md §6)
    let internal warmLantern = MeshColor.glow 1.0 0.76 0.38 0.88
    let internal softIvory = MeshColor.glow 0.98 0.92 0.76 0.84
    let internal cyanBeacon = MeshColor.glow 0.14 0.92 0.96 0.94
    let internal greenGlide = MeshColor.glow 0.22 0.96 0.56 0.92
    let internal amberWork = MeshColor.glow 1.0 0.62 0.14 0.92
    let internal redAlert = MeshColor.glow 1.0 0.14 0.08 0.94

    // Gemeinsame Orbital-Helfer aus dem Nordermünd-Baukasten
    let internal orbitalKeel = NordermuendHabitats.orbitalKeel
    let internal hullKeel = NordermuendHabitats.hullKeel
    let internal pressurizedBridge = NordermuendHabitats.pressurizedBridge
    let internal facadeWindows = NordermuendHabitats.facadeWindows
    let internal steppedLoggia = NordermuendHabitats.steppedLoggia
    let internal archOpening = NordermuendHabitats.archOpening
    let internal steppedGable = NordermuendHabitats.steppedGable
    let internal circularClockBezel = NordermuendHabitats.circularClockBezel
    let internal latticeTruss = NordermuendHabitats.latticeTruss

    // Spitzbogenfenster vor einer Wand in ±Z. Die tiefen Laibungen, die beiden
    // Bleiglasbahnen und das Oberlicht teilen sich einen steinernen Rahmen.
    let internal lancet (b: MeshBuilder) (basePt: Vec3) face halfW height glass =
        let at x y d = basePt + v (x * halfW) (y * height) (face * d)
        let inside = at 0. 0. -1.
        let pane cx w sill shoulder top depth color =
            b.PolygonOutward (
                [| at (cx-w) sill depth; at (cx+w) sill depth; at (cx+w) shoulder depth
                   at cx top depth; at (cx-w) shoulder depth |], inside, color)
        pane 0. 1. 0. 0.74 1. 0.28 seamDark
        for side in sides do
            pane (side * 0.43) 0.34 0.08 0.65 0.78 0.52 glass
        b.PolygonOutward (
            [| at -0.22 0.8 0.52; at 0. 0.72 0.52; at 0.22 0.8 0.52; at 0. 0.9 0.52 |],
            inside, softIvory)
        b.Box (at 0. 0. 0.6, v (halfW * 1.1) 0.72 1.15, chalkWarm)

    // Echte Bogenrippen, ohne Rückwand. Die Endpunkte liegen auf den Pfeilern.
    let internal archRib (b: MeshBuilder) (spring: Vec3) (axis: Vec3) rise width segments color =
        let point i =
            let a = Math.PI * float i / float segments
            spring + axis * cos a + Vec3.up * (rise * sin a)
        for i in 0 .. segments - 1 do
            beam b (point i) (point (i+1)) width color

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name = name; Role = role; Position = position; Rotation = Quat.identity
          Radius = radius; Parts = parts; Lamps = lamps }

    /// Geodätische Gewächshaus-Kuppel aus Stahlrippen & klarem Glas.
    let internal glassDome (b: MeshBuilder) (cx: float) (cy: float) (cz: float) (radius: float) (rings: int) (segs: int) (frameCol: MeshColor) (glassCol: MeshColor) =
        let ringPts j =
            let lat = (float j / float rings) * (Math.PI * 0.5)
            let r = cos lat * radius
            let y = cy + sin lat * radius
            Array.init segs (fun i ->
                let a = tau * float i / float segs
                v (cx + cos a * r) y (cz + sin a * r))
        let rows = Array.init (rings + 1) ringPts
        for j in 0 .. rings - 1 do
            for i in 0 .. segs - 1 do
                let ni = (i + 1) % segs
                b.PolygonOutward ([| rows.[j].[i]; rows.[j].[ni]; rows.[j + 1].[ni]; rows.[j + 1].[i] |], v cx cy cz, glassCol)
                beam b rows.[j].[i] rows.[j + 1].[i] (max 0.25 (radius * 0.024)) frameCol
            for i in 0 .. segs - 1 do
                let ni = (i + 1) % segs
                beam b rows.[j].[i] rows.[j].[ni] (max 0.22 (radius * 0.020)) frameCol

    // -------------------------------------------------------------------------
    // 1. Der Grüne Ring (Promenade): 3,2 km geschlossener Doppelring aus
    //    24 verbundenen Glas-Baumkapseln, Fachwerk-Kielträgern & 4 Stadttoren.
    //    Innenraum und Tor-Bögen bleiben weit frei für Einbahn-Gleitverkehr!
    // -------------------------------------------------------------------------
    // Jeder Träger endet radial auf derselben Gehrung wie der Nachbar. Die
    // Außenschiene ist dabei pro Segment gut 33 m länger als die Innenschiene.
    let private promenadeSegmentMesh = mesh (fun b ->
        let endZ x = (MuensterwallLayout.promenadeRadius + x) * tan (Math.PI / 24.)
        let rail x y w h col =
            let edge u height = v u height (endZ u)
            let section height =
                let l, r = edge (x-w) height, edge (x+w) height
                [| l; r; v r.X height -r.Z; v l.X height -l.Z |]
            b.Hexahedron (Array.append (section (y-h)) (section (y+h)), col)
        for s in sides do
            let x = s * 64.
            rail x -26. 9. 12. workStone
            rail x -16. 7. 3. sandstone
            rail x -44. 3. 3. keelSteel
            rail (x+s*9.) -23. 0.6 0.75 copperInductor
            for k in -4 .. 4 do
                let z = float k * 42.
                b.Box (v x -26. z, v 10.5 14. 3.4, copperInductor)
                b.Box (v (x - s * 10.5) -14. z, v 0.7 1.4 10., greenGlide)
                b.Box (v (x + s * 10.5) -19. z, v 0.65 0.8 2., warmLantern)
            // Geschlossene Baumgalerien. Die letzten Meter vor jedem Tor bleiben frei.
            for k in -2 .. 2 do
                let z = float k * 52.
                b.Box (v x -11. z, v 7. 2.4 26., mossGreen)
                for j in -1 .. 1 do
                    let pz = z + float j * 16.
                    let h = 6. + 2. * cos (float (j + k*3))
                    b.Box (v x -4. pz, v 0.85 5. 0.85, sandstoneDark)
                    let ring y r =
                        Array.init 6 (fun i ->
                            let a = tau * float i / 6.
                            v (x + r*cos a) y (pz + r*sin a))
                    b.Loft ([| ring -2. 4.; ring h 7.; ring (h+6.) 1.8 |], true, true,
                            if j=0 then MeshColor.rgb 0.38 0.55 0.21 else mossGreen)
            rail x -9. 8. 1.2 copperInductor
            b.Box (v x 16.4 0., v 0.8 0.8 130., copperInductor)
            for k in 0 .. 5 do
                let z = float k * 52. - 130.
                for side in sides do
                    let px = x + side * 9.
                    b.Box (v px -1. z, v 0.9 9. 0.9, trussSteel)
                archRib b (v x 8. z) (v 9. 0. 0.) 8.5 0.85 6 copperInductor
        for k in -2 .. 2 do
            let z = float k * 82.
            b.Box (v 0. -36. z, v 68. 4.5 5., workStone)
            beam b (v -64. -44. z) (v 64. -44. z) 2.2 keelSteel)

    let private promenadeGlassMesh = mesh (fun b ->
        for s in sides do
            let x = s * 64.
            let section z =
                [| yield v (x+9.) -9. z
                   for i in 0 .. 6 do
                       let a = Math.PI * float i / 6.
                       yield v (x+9.*cos a) (8.+8.5*sin a) z
                   yield v (x-9.) -9. z |]
            b.Loft ([| section -130.; section 130. |], true, true, greenhouseGlass))

    let private cityGateMesh = mesh (fun b ->
        // Die beiden Fronten rahmen denselben freien Durchflug (±54 m, bis y=82 m).
        for s in sides do
            let x = s * 78.
            hullKeel b x 0. -52. 36. 26. 34.
            // Zwischen den beiden Torfassaden läuft die Promenade quer hindurch.
            b.Box (v x -32. 0., v 24. 20. 32., sandstone)
            b.Box (v x 104. 0., v 24. 22. 32., sandstone)
            b.Box (v x -48. 0., v 28. 6. 36., workStone)
            for y in [-12.; 84.; 125.] do
                b.Box (v x y 0., v 26. 2. 34., chalkWarm)
            for face in sides do
                b.Box (v x 35. (face*29.), v 24. 47. 3., sandstone)
                b.Box (v x 12. (face*29.), v 26. 2. 5., chalkWarm)
                let edge = x + face*24.
                archRib b (v edge 62. 0.) (v 0. 0. 27.) 20. 1.8 12 chalkWarm
                for dir in sides do
                    b.Box (v edge 26. (dir*26.), v 1.2 36. 1.2, copperInductor)
                    b.Box (v edge 27. (dir*24.5), v 0.75 24. 0.7, greenGlide)
                for j in -1 .. 1 do
                    let px = x + float j * 12.
                    lancet b (v px 21. (face*32.)) face 4.6 50. warmGlass
                    lancet b (v px 92. (face*32.)) face 4.6 26. clearPane
                b.Box (v (x - s * 22.) 16. (face * 33.), v 2. 48. 1.2, cyanBeacon)
                b.Box (v (x + s * 22.) 36. (face * 32.), v 2.6 88. 3., chalkWarm)
            // Offene Laterne über der Tordurchfahrt, als Paar von weitem erkennbar.
            CivilStations.tower b x 0. [| 126.,29.; 142.,16. |] slateRoof
            for i in 0 .. 7 do
                let a = tau * float i / 8.
                b.Box (v (x+14.*cos a) 155. (14.*sin a), v 1.4 14. 1.4, chalkWarm)
            CivilStations.tower b x 0. [| 142.,6.; 168.,5. |] warmLantern
            CivilStations.tower b x 0. [| 168.,18.; 173.,17.; 185.,6. |] copperInductor
            b.Box (v x 187. 0., v 2.2 4. 2.2, brassMetal)
        b.Box (v 0. 117. 0., v 54. 9. 26., sandstone)
        b.Box (v 0. 128. 0., v 55. 3. 30., slateRoof)
        for face in sides do
            archRib b (v 0. 85. (face*27.)) (v 56. 0. 0.) 28. 3. 16 chalkWarm
            archRib b (v 0. 85. (face*30.)) (v 56. 0. 0.) 28. 0.9 16 cyanBeacon
            for j in -3 .. 3 do
                lancet b (v (float j*13.) 115. (face*26.)) face 3.8 10. warmGlass
            b.Box (v 0. 114. (face*29.), v 3.8 8. 2.4, brassMetal)
        b.Box (v 0. -58. 0., v 96. 7. 26., workStone))

    let private promenadeRingCopies =
        [| for i in 0 .. 23 ->
               let a = MuensterwallLayout.promenadeSegmentAngle i
               let r = MuensterwallLayout.promenadeRadius
               let pos = v (cos a * r) 0. (sin a * r)
               // Lokale Z-Achse zeigt tangential am Ring entlang.
               let yaw = -a
               frame pos yaw |]

    let private cityGateCopies =
        [| frame (v 0. 0. 1600.) 0.
           frame (v 0. 0. -1600.) Math.PI
           frame (v -1600. 0. 0.) (Math.PI * 0.5)
           frame (v 1600. 0. 0.) (-Math.PI * 0.5) |]

    let promenade =
        site "Der Grüne Ring (Promenade)" "Ringwall · Friedensbann & Einbahn-Gleitbahn"
            MuensterwallLayout.kernCenter 1790.
            [| part promenadeSegmentMesh promenadeRingCopies [||]
               { part promenadeGlassMesh promenadeRingCopies [||] with Glazed = true }
               part cityGateMesh cityGateCopies [||] |]
            [| v 0. 84. 1600.; v 0. 84. -1600.; v -1600. 84. 0.; v 1600. 84. 0.
               v 1130. 12. 1130.; v -1130. 12. 1130.; v 1130. 12. -1130.; v -1130. 12. -1130. |]

    // -------------------------------------------------------------------------
    // 2. Bogenzeile »Prinzipal« (720 m befliegbare Sandstein-Arkade mit 14
    //    Treppengiebeln, durchgehendem Langkiel & 100 % echtem Regenschutz).
    //    Mittelkorridor |y| <= 48, |z| <= 60 bleibt sauber offen!
    // -------------------------------------------------------------------------
    let private prinzipalRow = mesh (fun b ->
        // Vierzehn Hausbreiten je Seite. Staffelung, Fenster und Licht variieren
        // von Haus zu Haus, die durchgehende Laube bindet beide Zeilen zusammen.
        let heights = [| 86.; 74.; 68.; 78.; 96.; 72.; 80. |]
        b.Box (v 0. 0. 84., v 362. 52. 14., sandstone)
        b.Box (v 0. -44. 102., v 355. 4. 10., workStone)
        b.Box (v 0. 6. 103., v 355. 2.5 9., slateRoof)
        b.Box (v 0. 10. 103., v 355. 1.5 10., chalkWarm)
        b.Box (v 0. -49. 46., v 364. 0.6 1.1, brassMetal)
        b.Box (v 0. 46. 63., v 364. 1.1 2.2, agedBrass)
        for i in 0 .. 13 do
            let x = -325. + float i * 50.
            let h = heights.[i % 7]
            let col = if i % 4 = 0 then chalkWarm elif i % 2 = 0 then sandstone else sandstoneDark
            let lit = if i % 3 = 0 then clearPane else warmGlass
            let steps = 3 + i % 3
            let dz = 101. + float (i%3)
            b.Box (v x ((h+11.)*0.5) dz, v 24.7 ((h-11.)*0.5) 3., col)
            // Geschlossene Schieferdächer hinter den Werksteingiebeln.
            b.Box (v x ((h+54.)*0.5) 80., v 24. ((h-54.)*0.5) 20., col)
            for j in 0 .. steps-1 do
                let w = 24. - 19. * float j / float (steps-1)
                let y = h + 4. + float j*8.
                b.Box (v x y 88., v w 4. 18., col)
                b.Box (v x (y+4.) 88., v (w+0.9) 0.85 19., slateRoof)
                b.Box (v x (y+3.4) 107., v (w+0.8) 0.8 1.1, chalkWarm)
            lancet b (v x (h+1.) 106.) 1. 4.4 16. lit
            for j in -1 .. 1 do
                let px = x+float j*14.
                lancet b (v px 17. (dz+3.)) 1. 5.2 23. lit
                lancet b (v px 46. (dz+3.)) 1. 5.2 (h-50.) (if j=0 then warmGlass else clearPane)
            b.Box (v x 42. (dz+3.), v 24. 0.9 1.4, chalkWarm)
            // Die tiefe Schattenfuge hinter dem äußeren Arkadengang bleibt sichtbar.
            b.Box (v x -18. 98.4, v 21. 22. 0.6, seamDark)
            archRib b (v x -13. 109.) (v 25. 0. 0.) 18. 2. 8 chalkWarm
            for j in -1 .. 1 do
                lancet b (v (x+float j*12.) -37. 99.) 1. 4.2 28. lit
            // Die gleichen Joche als beleuchtete Loggien im Inneren.
            b.Box (v x -7. 69., v 21. 36. 1., sandstoneDark)
            archRib b (v x 14. 67.) (v 25. 0. 0.) 28. 2.3 8 chalkWarm
            for j in -1 .. 1 do
                lancet b (v (x+float j*12.) -33. 68.) -1. 5. (if j=0 then 57. else 47.) lit
            b.Box (v x -42. 68., v 19. 1.4 2., warmLantern)
            b.Box (v x 41. 64., v 2. 2.4 1.2, warmLantern)
        for i in 0 .. 14 do
            let x = -350. + float i*50.
            b.Box (v x -19. 109., v 2.8 24. 3., chalkWarm)
            b.Box (v x -13. 109., v 3.8 2. 3.8, agedBrass)
            b.Box (v x 0. 67., v 3.2 52. 3., chalkWarm)
            b.Box (v x 14. 67., v 4.3 2. 4., agedBrass))

    let private prinzipalMesh = mesh (fun b ->
        // Durchgehende U-Bodenplatte + Langkiel (unter dem Flugkanal y = -55)
        hullKeel b 0. 0. -56. 34. 365. 96.
        b.Box (v 0. -54. 0., v 368. 4. 98., limestone)
        // Oberes geschlossenes Regendach / Tonnengewölbe (y = +54..+66)
        b.Box (v 0. 56. 0., v 368. 5. 94., slateRoof)
        b.Box (v 0. 62. 0., v 364. 3. 86., chalkWarm)
        // Querliegende Gewölberippen und ein durchgehendes Lichtband über den Nischen.
        for i in -3 .. 3 do
            archRib b (v (float i*100.) 36. 0.) (v 0. 0. 66.) 14. 1.6 12 sandstone
        for s in sides do
            b.Box (v 0. 50. (s*10.), v 364. 1.3 1.1, softIvory)
        // 3 beleuchtete Kuriernischen auf dem Boden der Arkade
        for i in 0 .. 2 do
            let nx = float (i - 1) * 210.
            b.Box (v nx -50. 0., v 22. 1.2 24., agedBrass)
            b.Box (v nx -48.5 0., v 16. 0.7 16., amberWork)
        // Dach-Lichtfirst entlang der Mittelachse
        for i in -6 .. 6 do
            b.Box (v (float i * 54.) 65. 0., v 18. 1.4 10., warmGlass))

    let prinzipal =
        site "Bogenzeile »Prinzipal«" "Arkade · Regenschutz & Kuriernischen"
            MuensterwallLayout.prinzipal 415.
            [| part prinzipalRow [| frame Vec3.zero 0.; frame Vec3.zero Math.PI |] [||]
               part prinzipalMesh once
                   [| box 0. -60. 0. 368. 12. 98.
                      box 0. 60. 0. 368. 10. 96.
                      box 0. 0. -84. 364. 52. 16.
                      box 0. 0. 84. 364. 52. 16. |] |]
            [| v -210. -42. 0.; v 0. -42. 0.; v 210. -42. 0.
               v -360. 48. 0.; v 360. 48. 0. |]

    // -------------------------------------------------------------------------
    // 3. Friedenshalle (neutrales Vertrags-Archiv mit Stufengiebel & Loggia)
    // -------------------------------------------------------------------------
    let private friedenshalleMesh = mesh (fun b ->
        orbitalKeel b 0. 0. -68. 78. 94.
        // Gestufte Sandstein-Plattform & Ehrenhof
        b.Box (v 0. -62. 0., v 118. 8. 92., limestone)
        b.Box (v 0. -52. 0., v 104. 5. 78., chalkWarm)
        // Haupthalle
        b.Box (v 0. -6. -12., v 68. 44. 48., sandstone)
        b.Box (v 0. 40. -12., v 72. 4. 52., chalkWarm)
        b.Box (v 0. 52. -12., v 64. 12. 44., slateRoof)
        // Monumentaler Treppengiebel nach vorn (+Z)
        for step in 0 .. 6 do
            let w = 68. - float step * 8.5
            let y = 44. + float step * 11.
            b.Box (v 0. y 34., v w 6. 7., chalkWarm)
            b.Box (v 0. (y + 5.5) 41., v (w + 0.8) 1.4 1.8, agedBrass)
        // Maßwerk der Ratsstube und ein goldener Kranz um das Friedenssiegel.
        for i in -3 .. 3 do
            let x = float i * 18.
            lancet b (v x -7. 36.) 1. 6.6 39. (if i%2=0 then warmGlass else clearPane)
        for s in sides do
            for k in 0 .. 2 do
                lancet b (v (s*(28.+float k*12.)) 46. 43.) 1. 4.  (32.-float k*9.) clearPane
            b.Box (v (s*64.) -5. 38., v 2.4 43. 4., chalkWarm)
        tube b (v 0. 72. 41.) (v 0. 72. 44.) 21. 24 brassMetal
        tube b (v 0. 72. 44.) (v 0. 72. 45.) 18. 24 copperInductor
        for i in 0 .. 11 do
            let a = tau * float i / 12.
            let p r = v (r*cos a) (72.+r*sin a) 45.4
            beam b (p 7.) (p 16.) 1.2 softIvory
        tube b (v 0. 72. 45.) (v 0. 72. 47.) 6. 12 brassMetal
        // Drei Bögen vor der Vertragsloggia.
        for i in -1 .. 1 do
            let bx = float i * 32.
            archOpening b (v bx -46. 36.2) Vec3.unitZ 12. 22. 10. 6. 8 chalkWarm agedBrass warmGlass
        // Seitenfassaden & Fenster
        for s in sides do
            facadeWindows b (v (s * 68.6) -34. -12.) (v s 0. 0.) 84. 4.8 11 10 (if s < 0. then 3 else 9) chalkWarm true
            steppedLoggia b (v (s * 68.6) -34. -12.) (v s 0. 0.) 74. 0. 3 4.6 17 agedBrass
        // 12 neutrale Wappen-Pylonen rund um den Ehrenhof
        for i in 0 .. 11 do
            let a = tau * float i / 12.
            let px, pz = cos a * 96., sin a * 72.
            beam b (v px -50. pz) (v px -18. pz) 2.2 sandstoneDark
            b.Box (v px -16. pz, v 3.0 3.0 3.0, if i % 3 = 0 then agedBrass else warmLantern)
        // Dachreiter mit feiner Laterne
        CivilStations.tower b 0. -12. [| 58., 9.; 86., 7.; 104., 4. |] brassMetal
        b.Box (v 0. 108. -12., v 3.2 4.5 3.2, softIvory))

    let friedenshalle =
        site "Friedenshalle" "Archiv · Neutrales Vertrags-Statut"
            MuensterwallLayout.friedenshalle 175.
            [| part friedenshalleMesh once [| box 0. 6. -8. 72. 62. 56. |] |]
            [| v 0. 112. -12.; v 0. -20. 48.; v -88. -14. 0.; v 88. -14. 0. |]

    // -------------------------------------------------------------------------
    // 4. Akademie-Stift & Glashaus-Kranz (Dreiflügeliges Sandstein-Schloss +
    //    5 gekoppelte botanische Glaskuppeln mit echten HabitatParks-Bäumen!)
    // -------------------------------------------------------------------------
    let private akademieStoneMesh = mesh (fun b ->
        // Zentraler Langkiel & Ehrenhof-Platte
        hullKeel b 0. 0. -32. 46. 210. 155.
        b.Box (v 0. -28. 0., v 214. 5. 162., limestone)
        b.Box (v 0. -22. 0., v 202. 3. 148., chalkWarm)
        // Dreiflügeliger Sandstein-Bau im Westen
        b.Box (v 0. 2. -108., v 138. 24. 28., sandstone)
        b.Box (v 0. 28. -108., v 142. 4. 32., slateRoof)
        b.Box (v 0. 16. -108., v 32. 22. 34., chalkWarm)
        b.Box (v 0. 44. -108., v 26. 8. 26., slateRoof)
        b.Box (v 0. 58. -108., v 10. 12. 10., agedBrass)
        facadeWindows b (v 0. -16. -79.4) Vec3.unitZ 220. 4.6 7 18 21 chalkWarm true
        for s in sides do
            b.Box (v (s * 124.) 2. -24., v 26. 24. 72., sandstone)
            b.Box (v (s * 124.) 28. -24., v 30. 4. 76., slateRoof)
            facadeWindows b (v (s * 97.4) -16. -24.) (v (-s) 0. 0.) 118. 4.6 7 10 (if s < 0. then 5 else 11) chalkWarm true
        // 5 gemauerte Kuppel-Sockel & Verbindungsbrücken
        let domes = [| 0., 0., 56.; -145., -82., 34.; 145., -82., 34.; -145., 82., 34.; 145., 82., 34. |]
        for dx, dz, r in domes do
            CivilStations.cylinder b dx dz -22. 12. (r + 5.) chalkWarm
            CivilStations.cylinder b dx dz 10. 16. (r + 7.) agedBrass
            CivilStations.cylinder b dx dz -22. 8. (r - 2.) mossGreen
            if dx <> 0. then
                pressurizedBridge b (v dx 2. dz) (v 0. 2. 0.) 4.2
        // Zarte Warmlicht-Laternen im Ehrenhof
        for i in -3 .. 3 do
            let x = float i * 48.
            b.Box (v x -16. 128., v 2.0 3.0 2.0, warmLantern))

    let private akademieGlassMesh = mesh (fun b ->
        let domes = [| 0., 0., 56.; -145., -82., 34.; 145., -82., 34.; -145., 82., 34.; 145., 82., 34. |]
        for dx, dz, r in domes do
            glassDome b dx 14. dz r 6 14 trussSteel greenhouseGlass)

    let private akademieParkCopies =
        [| frame (v 0. -18. 0.) 0.
           frame (v -145. -18. -82.) 0.9
           frame (v 145. -18. -82.) 2.1
           frame (v -145. -18. 82.) 3.2
           frame (v 145. -18. 82.) 4.4 |]

    let akademie =
        site "Akademie-Stift & Glashaus-Kranz" "Bio-Kuppeln · Saatgut & Klare Stunde"
            MuensterwallLayout.akademie 265.
            [| part akademieStoneMesh once [| box 0. 4. -108. 142. 30. 34. |]
               { part akademieGlassMesh once [||] with Glazed = true }
               part (HabitatParks.build 28.) akademieParkCopies [||] |]
            [| v 0. 72. 0.; v -145. 46. -82.; v 145. 46. -82.; v -145. 46. 82.; v 145. 46. 82. |]

    // -------------------------------------------------------------------------
    // 5. Rückhaltebecken »Aasee« (1,2 km spiegelglatter Kondensat-Trog mit
    //    Ballastkiel, Sandstein-Ufern & 4 Mess-Stegen)
    // -------------------------------------------------------------------------
    let private aaseeStoneMesh = mesh (fun b ->
        hullKeel b 0. 0. -30. 32. 520. 185.
        // Dunkler Beckenboden unter dem durchsichtigen Wasserspiegel.
        b.Box (v 0. -26. 0., v 512. 2. 168., MeshColor.rgb 0.025 0.115 0.135)
        // Ufermauern & niedrige Promenade um das dunkle Becken
        for s in sides do
            b.Box (v 0. -16. (s * 182.), v 535. 14. 16., sandstone)
            b.Box (v (s * 525.) -16. 0., v 16. 14. 188., sandstone)
            b.Box (v 0. -4. (s * 182.), v 534. 1.5 17., chalkWarm)
            b.Box (v 0. -12. (s * 166.), v 510. 1.2 1.2, copperInductor)
            for k in -4 .. 3 do
                let x = float k * 116. + 58.
                b.Box (v x -1. (s*182.), v 43. 2. 9., mossGreen)
                for j in -2 .. 2 do
                    let px = x + float j*17.
                    let h = 8. + 2. * cos (float (j + k*5))
                    b.Box (v px 3. (s*182.), v 0.9 3. 0.9, sandstoneDark)
                    tube b (v px 5. (s*182.)) (v px (h+5.) (s*182.)) 6. 7 mossGreen
            for k in -4 .. 4 do
                let x = float k * 116.
                b.Box (v x -2. (s * 182.), v 4. 5. 4., chalkWarm)
                b.Box (v x 4. (s * 182.), v 2.0 2.0 2.0, warmLantern)
        // 4 schlanke Mess-Stege ragen in das Spiegelbecken
        for i in 0 .. 3 do
            let x = -300. + float i * 200.
            let s = if i % 2 = 0 then -1. else 1.
            b.Box (v x -14. (s * 118.), v 12. 3. 62., workStone)
            b.Box (v x -10. (s * 60.), v 10. 5. 10., agedBrass)
            b.Box (v x -4. (s * 60.), v 2.4 2.4 2.4, amberWork))

    let private aaseeWaterMesh = mesh (fun b ->
        b.Box (v 0. -21. 0., v 510. 2.5 168., waterMirror))

    let aasee =
        site "Rückhaltebecken »Aasee«" "Spiegelbecken · Sensor-Entladung & Segel-Sonden"
            MuensterwallLayout.aasee 585.
            [| part aaseeStoneMesh once [| box 0. -26. 0. 525. 10. 185. |]
               { part aaseeWaterMesh once [||] with Glazed = true } |]
            [| v -300. 2. -60.; v -100. 2. 60.; v 100. 2. -60.; v 300. 2. 60. |]

    let all : CivilStations.Site[] =
        [| promenade; prinzipal; friedenshalle; akademie; aasee |]
