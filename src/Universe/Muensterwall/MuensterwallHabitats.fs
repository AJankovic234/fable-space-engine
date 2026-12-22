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
    let private promenadeSegmentMesh = mesh (fun b ->
        // Geschwungener Doppelbogen-Träger in Ring-Tangente (Z-Achse lokal, Breite ~380 m)
        let len = 398.0
        for s in sides do
            let x = s * 64.0
            b.Box (v x -26. 0., v 9. 12. (len * 0.5), workStone)
            b.Box (v x -16. 0., v 6. 3. (len * 0.5), sandstone)
            beam b (v x -44. (-len * 0.5)) (v x -44. (len * 0.5)) 2.6 keelSteel
            beam b (v x -32. (-len * 0.5)) (v x -14. (len * 0.5)) 1.6 trussSteel
            // Kupfer-Induktionsspulen (Richtungsleiste)
            for k in -4 .. 4 do
                let z = float k * 42.0
                b.Box (v x -26. z, v 10.5 14. 3.4, copperInductor)
                b.Box (v (x - s * 10.5) -14. z, v 0.7 1.4 10., greenGlide)
        // Unterer Querriegel unterhalb der Flugbahn (Flugkorridor y = -10..+65 völlig frei!)
        for k in -2 .. 2 do
            let z = float k * 82.0
            b.Box (v 0. -36. z, v 68. 4.5 5.0, workStone)
            beam b (v -64. -44. z) (v 64. -44. z) 2.2 keelSteel
            for s in sides do
                beam b (v (s * 64.) -32. z) (v (s * 64.) -12. z) 2.0 sandstone
        // Moosgrüne Baum-Kapsel-Allee auf beiden Seiten der Bahn
        for s in sides do
            let x = s * 64.0
            for k in -3 .. 3 do
                let z = float k * 52.0
                b.Box (v x -11. z, v 5.2 2.4 20., mossGreen)
                b.Box (v x -8. z, v 3.0 2.0 13., mossGreen)
                CivilStations.cylinder b x (z - 10.) -11. -5. 4.2 mossGreen
                CivilStations.cylinder b x (z + 10.) -11. -5. 4.2 mossGreen)

    let private promenadeGlassMesh = mesh (fun b ->
        // Verglaste Gewölbe-Hauben über den Baum-Kapseln (beidseitig, Mitte frei)
        for s in sides do
            let x = s * 64.0
            for k in -3 .. 3 do
                let z = float k * 52.0
                b.Box (v x -1. z, v 7.5 11. 21., greenhouseGlass)
                beam b (v (x - 7.6) 10. (z - 21.)) (v (x + 7.6) 10. (z - 21.)) 0.42 trussSteel
                beam b (v (x - 7.6) 10. (z + 21.)) (v (x + 7.6) 10. (z + 21.)) 0.42 trussSteel)

    let private cityGateMesh = mesh (fun b ->
        // Monumentales Sandstein-Stadttor (Durchflug >= 112 m breit, 96 m hoch frei!)
        for s in sides do
            let x = s * 78.0
            hullKeel b x 0. -52. 36. 26. 34.
            b.Box (v x 18. 0., v 24. 70. 32., sandstone)
            b.Box (v x -48. 0., v 28. 6. 36., workStone)
            b.Box (v x 88. 0., v 26. 4. 34., slateRoof)
            b.Box (v x 95. 0., v 22. 5. 30., sandstone)
            for face in sides do
                facadeWindows b (v x -20. (face * 32.5)) (v 0. 0. face) 34. 4.8 10 5 (if s < 0. then 7 else 13) chalkWarm true
                b.Box (v (x - s * 22.) 16. (face * 33.), v 2.2 48. 1.2, cyanBeacon)
            // Schmale Flankentürmchen
            b.Box (v x 108. -18., v 9. 14. 9., sandstoneDark)
            b.Box (v x 108. 18., v 9. 14. 9., sandstoneDark)
            b.Box (v x 124. -18., v 6. 8. 6., slateRoof)
            b.Box (v x 124. 18., v 6. 8. 6., slateRoof)
        // Hoher Tor-Bogen & Treppengiebelbrücke weit über der Flugschneise (y = 88..134)
        b.Box (v 0. 96. 0., v 98. 10. 28., sandstone)
        b.Box (v 0. 108. 0., v 92. 3.5 30., chalkWarm)
        b.Box (v 0. 116. 0., v 88. 6. 24., slateRoof)
        b.Box (v 0. 124. 0., v 16. 10. 18., agedBrass)
        b.Box (v 0. 85. 0., v 58. 1.6 2.2, cyanBeacon)
        // Unterer Schwellenkiel (y = -62..-48, Flugbahn y >= -40 frei)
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
    let private prinzipalMesh = mesh (fun b ->
        // Durchgehende U-Bodenplatte + Langkiel (unter dem Flugkanal y = -55)
        hullKeel b 0. 0. -56. 34. 365. 96.
        b.Box (v 0. -54. 0., v 368. 4. 98., limestone)
        // Oberes geschlossenes Regendach / Tonnengewölbe (y = +54..+66)
        b.Box (v 0. 56. 0., v 368. 5. 94., slateRoof)
        b.Box (v 0. 62. 0., v 364. 3. 86., chalkWarm)
        // 14 Treppengiebel-Bürgerhäuser entlang Nord- und Südseite
        for s in sides do
            let zWall = s * 84.0
            b.Box (v 0. 0. zWall, v 362. 52. 14., sandstone)
            for i in 0 .. 13 do
                let x = -325. + float i * 50.
                let hVar = if i % 3 = 0 then 28. elif i % 2 = 0 then 20. else 14.
                let col = if i % 4 = 0 then chalkWarm elif i % 2 = 0 then sandstone else sandstoneDark
                b.Box (v x (54. + hVar * 0.5) (s * 82.), v 22. (hVar * 0.5) 18., col)
                b.Box (v x (54. + hVar + 3.) (s * 82.), v 15. 3.5 16., col)
                b.Box (v x (54. + hVar + 9.) (s * 82.), v 8. 3. 14., agedBrass)
                // Arkaden-Pfeiler nach innen & außen
                beam b (v (x - 21.) -52. (s * 68.)) (v (x - 21.) 52. (s * 68.)) 3.2 chalkWarm
                beam b (v (x - 21.) -52. (s * 96.)) (v (x - 21.) 52. (s * 96.)) 2.4 sandstone
                // Warm beleuchtetes Arkaden-Gesims innen
                b.Box (v x -42. (s * 69.), v 18. 1.6 1.4, warmLantern)
                b.Box (v x 44. (s * 69.), v 18. 1.6 1.4, softIvory)
                // Außenfenster
                facadeWindows b (v x -30. (s * 98.5)) (v 0. 0. s) 38. 4.6 9 4 (i * 5 + 3) chalkWarm false
            // Stirn-Portalrahmen (Ost/West) mit hohem offenen Bogentor
            for ex in sides do
                beam b (v (ex * 362.) -52. (s * 70.)) (v (ex * 362.) 52. (s * 70.)) 4.5 chalkWarm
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
            [| part prinzipalMesh once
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
            b.Box (v 0. (y + 5.5) 36., v (w * 0.92) 1.4 3.5, agedBrass)
        // 4-Bogen-Vertragsloggia vorn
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
        // Ufermauern & niedrige Promenade um das dunkle Becken
        for s in sides do
            b.Box (v 0. -16. (s * 182.), v 535. 14. 16., sandstone)
            b.Box (v (s * 525.) -16. 0., v 16. 14. 188., sandstone)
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
