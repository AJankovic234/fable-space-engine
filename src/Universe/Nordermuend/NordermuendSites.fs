namespace SpaceEngine

open System

/// Interaktive Hafen-, Gezeiten-, Zoll- und Kontor-Bauwerke von Nordermünd (Sektor 9)
/// sowie dynamische Mesh-Erzeuger — vollständig aus einem Guss im Gütsel-Standard:
/// leuchtende dielektrische Werkstoffe, orbitale Kiele & Ballastrümpfe, druckdichte
/// Glasbrücken, Solarflügel und fest verankerte Ausleger ohne freihängende Einzelteile.
[<RequireQualifiedAccess>]
module NordermuendSites =
    open AetherLivery

    let private chalk = NordermuendHabitats.chalk
    let private shellStone = NordermuendHabitats.shellStone
    let private platinum = NordermuendHabitats.platinum
    let private ivoryStone = NordermuendHabitats.ivoryStone
    let private paleGold = NordermuendHabitats.paleGold
    let private goldMetal = NordermuendHabitats.goldMetal
    let private beatenGold = NordermuendHabitats.beatenGold
    let private klinker = NordermuendHabitats.klinker
    let private klinkerDark = NordermuendHabitats.klinkerDark
    let private patina = NordermuendHabitats.patina
    let private crimson = NordermuendHabitats.crimson
    let private keelSteel = NordermuendHabitats.keelSteel
    let private granite = NordermuendHabitats.granite
    let private seamDark = NordermuendHabitats.seamDark
    let private slateDark = NordermuendHabitats.slateDark
    let private panes = NordermuendHabitats.panes
    let private lit = NordermuendHabitats.lit
    let private crystalGlass = NordermuendHabitats.crystalGlass
    let private warmGlass = NordermuendHabitats.warmGlass
    let private darkPane = NordermuendHabitats.darkPane
    let private sodium = NordermuendHabitats.sodium
    let private ivoryGlow = NordermuendHabitats.ivoryGlow
    let private amberWarm = NordermuendHabitats.amberWarm
    let private softGold = NordermuendHabitats.softGold
    let private cyan = NordermuendHabitats.cyan
    let private orbitalKeel = NordermuendHabitats.orbitalKeel
    let private hullKeel = NordermuendHabitats.hullKeel
    let private pressurizedBridge = NordermuendHabitats.pressurizedBridge
    let private solarWing = NordermuendHabitats.solarWing
    let private steppedLoggia = NordermuendHabitats.steppedLoggia
    let private facadeWindows = NordermuendHabitats.facadeWindows
    let private archOpening = NordermuendHabitats.archOpening
    let private baroqueDome = NordermuendHabitats.baroqueDome
    let private steppedGable = NordermuendHabitats.steppedGable
    let private corrugatedBox = NordermuendHabitats.corrugatedBox
    let private latticeTruss = NordermuendHabitats.latticeTruss
    let private circularClockBezel = NordermuendHabitats.circularClockBezel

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
    let private shield = AetherTrafficMeshes.fleetShield

    let private amber = MeshColor.glow 1.0 0.56 0.10 0.94
    let private redGlow = MeshColor.glow 1.0 0.10 0.06 0.92
    let private green = MeshColor.glow 0.20 0.96 0.56 0.92

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name = name; Role = role; Position = position; Rotation = Quat.identity
          Radius = radius; Parts = parts; Lamps = lamps }

    // -------------------------------------------------------------------------
    // 1. Turm »Nordmark« (620 m orbitale Chronometer-Zitadelle mit Versorgungskiel,
    //    4 Andockstutzen, Solarflügeln, geradem Schacht & offenem Glockenring!)
    // -------------------------------------------------------------------------
    let private nordmarkMesh = mesh (fun b ->
        // Tiefer orbitaler Versorgungskiel unter der Bastion (y = -320..-255)
        orbitalKeel b 0. 0. -255. 65. 74.
        // 4 radiale Andock-Ausleger & Solarflügel an der Bastion
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let n = v (sin a) 0. (cos a)
            pressurizedBridge b (n * 64. + v 0. -220. 0.) (n * 102. + v 0. -220. 0.) 4.2
            IndustryMeshes.socket b (n * 104. + v 0. -220. 0.) n 6.0 paleGold panes
            let ca = a + Math.PI * 0.25
            let sd = v (sin ca) 0. (cos ca)
            solarWing b (sd * 66. + v 0. -205. 0.) sd 66. 26.
        // Oktagonale Granit-Elfenbein-Bastion mit 4 Portalen & 2 Loggia-Ringen
        CivilStations.tower b 0. 0. [| -258., 76.; -210., 68.; -150., 56. |] granite
        CivilStations.tower b 0. 0. [| -150., 59.; -138., 59. |] paleGold
        CivilStations.tower b 0. 0. [| -138., 55.; -132., 53. |] chalk
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let n = v (sin a) 0. (cos a)
            archOpening b (n * 62. + v 0. -248. 0.) n 15. 36. 14. 8.0 8 chalk paleGold warmGlass
            steppedLoggia b (n * 62. + v 0. -186. 0.) n 48. 0. 4 4.2 (15 + i * 3) paleGold
        // Gerader Klinker-Turmschaft mit gestuftem Kragen, hohen Kathedral-Fenstern & Strebepfeilern
        CivilStations.tower b 0. 0. [| -138., 47.; -132., 42. |] beatenGold
        CivilStations.tower b 0. 0. [| -132., 42.; 38., 42. |] klinker
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let n = v (sin a) 0. (cos a)
            facadeWindows b (n * 42.2 + v 0. -118. 0.) n 38. 11.5 12 6 (11 + i * 7) paleGold true
            let ca = a + Math.PI * 0.25
            beam b (v (cos ca * 44.) -134. (sin ca * 44.)) (v (cos ca * 44.) 40. (sin ca * 44.)) 5.0 chalk
            beam b (v (cos ca * 46.5) -134. (sin ca * 46.5)) (v (cos ca * 46.5) 40. (sin ca * 46.5)) 1.7 goldMetal
        // Uhrenkammer mit auskragender Gold-Galerie und 4 runden 24-Segment-Zifferblättern
        b.Box (v 0. 82. 0., v 43. 40. 43., slateDark)
        b.Box (v 0. 40. 0., v 48. 4.2 48., paleGold)
        b.Box (v 0. 124. 0., v 48. 4.2 48., paleGold)
        b.Box (v 0. 129. 0., v 46. 2.2 46., chalk)
        for sx in sides do
            for sz in sides do
                beam b (v (sx * 43.) 40. (sz * 43.)) (v (sx * 43.) 124. (sz * 43.)) 3.2 shellStone
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let n = v (sin a) 0. (cos a)
            circularClockBezel b (n * 44.5 + v 0. 82. 0.) n 25. goldMetal ivoryGlow seamDark
            shield b (n * 43.5 + v 0. 14. 0.) (v (cos a) 0. (-sin a) * 12.) (Vec3.unitY * 15.) n
        // Offene 8-Säulen-Barock-Rotunde als Glockenstube (Mitte ±28 m frei für Stauwasser-Durchflug!)
        for i in 0 .. 7 do
            let a = float i * (tau / 8.0) + tau / 16.0
            let p r y = v (cos a * r) y (sin a * r)
            beam b (p 39. 128.) (p 36. 238.) 3.8 chalk
            beam b (p 40.5 128.) (p 37.5 238.) 1.3 goldMetal
            let na = float ((i + 1) % 8) * (tau / 8.0) + tau / 16.0
            let np r y = v (cos na * r) y (sin na * r)
            beam b (p 36. 238.) (np 36. 238.) 3.8 paleGold
            beam b (p 39. 134.) (np 39. 134.) 1.4 beatenGold
        CivilStations.tower b 0. 0. [| 212., 12.; 218., 8.5; 228., 5.2; 234., 2.2 |] beatenGold
        beam b (v 0. 234. 0.) (v 0. 242. 0.) 1.8 goldMetal
        baroqueDome b 0. 0. 240. 76. 38. 16 patina paleGold ivoryGlow)

    let private nordmarkLantern = mesh (fun b ->
        CivilStations.cylinder b 0. 0. 0. 4. 5.5 chalk
        for k in 0 .. 5 do
            let a = float k * (tau / 6.0)
            beam b (v (cos a * 4.2) 4. (sin a * 4.2)) (v (cos a * 4.2) 15. (sin a * 4.2)) 0.65 goldMetal
        CivilStations.cylinder b 0. 0. 4. 14. 3.1 ivoryGlow
        CivilStations.tower b 0. 0. [| 14., 5.2; 21., 1.8; 25., 0.5 |] patina)

    let private nordmarkLanternCopies =
        [| frame (v -42. 129. -42.) 0.
           frame (v 42. 129. -42.) 0.
           frame (v -42. 129. 42.) 0.
           frame (v 42. 129. 42.) 0. |]

    let nordmark =
        site "Turm »Nordmark«" "620 m Gezeiten-Uhrturm · Glockenring bei Stauwasser"
            NordermuendLayout.nordmark 410.
            [| part nordmarkMesh once
                   [| box 0. -205. 0. 62. 55. 62.
                      box 0. -50. 0. 42. 90. 42.
                      box 0. 82. 0. 44. 42. 44.
                      box 0. 300. 0. 28. 62. 28. |]
               part nordmarkLantern nordmarkLanternCopies [||] |]
            [| v 0. 360. 0.; v 46. 146. 46.; v -46. 146. -46.; v 0. 240. 0. |]

    // -------------------------------------------------------------------------
    // 2. Hochbrücke »Stromspanne« (Brückenkopf-Terminals an BEIDEN Enden +
    //    Ballast-Kielpontons unter jedem A-Pylon-Fuß!)
    // -------------------------------------------------------------------------
    let private stromspanneDeck = mesh (fun b ->
        latticeTruss b (v -555. -31. 0.) (v 555. -31. 0.) 26. 6.5 22 1.15 keelSteel shellStone
        b.Box (v 0. -22. 0., v 558. 2.2 29., granite)
        b.Box (v 0. -19. 0., v 560. 1.6 29.5, slateDark)
        // Schmale goldene Seitenleitplanken & helle Fahrbahnmarkierungen statt gelber Decke
        for sz in sides do
            b.Box (v 0. -17.2 (sz * 30.2), v 560. 2.0 1.1, paleGold)
            b.Box (v 0. -17.2 (sz * 14.0), v 558. 0.18 0.45, cyan)
            b.Box (v 0. -17.2 (sz * 27.0), v 558. 0.18 0.42, chalk)
        for ix in -11 .. 11 do
            let x = float ix * 46.
            b.Box (v x -17.2 0., v 10. 0.22 0.65, ivoryGlow)
            for sz in sides do
                beam b (v x -19. (sz * 29.)) (v x -2. (sz * 29.)) 0.85 chalk
                beam b (v x -2. (sz * 29.)) (v x -1. (sz * 24.)) 0.65 goldMetal
                b.Box (v x -2. (sz * 24.), v 2.2 0.8 1.2, ivoryGlow)
        // Komplette orbitale Brückenkopf-Terminals an BEIDEN Enden (x = ±552)
        for sx in sides do
            let tx = sx * 552.
            orbitalKeel b tx 0. -38. 52. 34.
            CivilStations.tower b tx 0. [| -38., 38.; -16., 36.; 8., 28.; 14., 26. |] chalk
            CivilStations.cylinder b tx 0. -18. -14. 39. paleGold
            facadeWindows b (v (tx + sx * 29.) -6. 0.) (Vec3.unitX * sx) 34. 7.0 2 5 (23 + int sx) paleGold true
            baroqueDome b tx 0. 14. 16. 20. 12 patina paleGold ivoryGlow
            IndustryMeshes.socket b (v tx -10. 34.) Vec3.unitZ 5.5 paleGold panes
            IndustryMeshes.socket b (v tx -10. -34.) (-Vec3.unitZ) 5.5 paleGold panes
            solarWing b (v tx -24. 36.) Vec3.unitZ 52. 22.
            solarWing b (v tx -24. -36.) (-Vec3.unitZ) 52. 22.)

    let private stromspannePylon = mesh (fun b ->
        // Geschlossene Ballast-Kielpontons verankern beide Pylon-Füße (y = -188..-156)
        for sz in sides do
            let foot = v 0. -165. (sz * 50.)
            let waist = v 0. -20. (sz * 38.)
            let top = v 0. 216. (sz * 9.)
            hullKeel b 0. (sz * 50.) -158. 30. 18. 18.
            b.Box (v 0. -156. (sz * 50.), v 20. 4. 20., shellStone)
            beam b foot waist 11.5 chalk
            beam b waist top 9.8 chalk
            // Gestufte seitliche Pfeiler-Fasen, eingelassene Beobachtungsschlitze & Goldkanten
            for sx in sides do
                beam b (foot + v (sx * 11.5) 0. 0.) (waist + v (sx * 10.2) 0. 0.) 2.2 shellStone
                beam b (waist + v (sx * 10.2) 0. 0.) (top + v (sx * 8.2) 0. 0.) 1.8 shellStone
                beam b (foot + v (sx * 12.6) 0. (sz * 2.2)) (top + v (sx * 9.0) 0. (sz * 2.2)) 0.72 goldMetal
                for k in 0 .. 5 do
                    let t = 0.14 + float k * 0.13
                    let sp = if t < 0.42 then Vec3.lerp foot waist (t / 0.42) else Vec3.lerp waist top ((t - 0.42) / 0.58)
                    b.Box (sp + v (sx * 11.8) 0. 0., v 0.8 7.5 1.8, slateDark)
                    if k % 2 = 0 then
                        b.Box (sp + v (sx * 12.2) 0. 0., v 0.5 4.2 1.0, lit)
            // Karminrote AETHER-Hoheitsstreifen unter dem oberen Querriegel
            beam b (waist + v 0. 115. (sz * -4.2)) (top + v 0. -24. (sz * 2.2)) 2.1 crimson
            beam b (foot + v 0. 0. (sz * 3.5)) (top + v 0. 0. (sz * 3.5)) 2.0 beatenGold
            beam b (v 0. -165. (sz * 42.)) (v 0. 212. (sz * 6.)) 1.4 keelSteel
        hullKeel b 0. 0. -168. 18. 14. 44.
        for y, hw in [ -40., 40.; 116., 24.; 208., 12. ] do
            latticeTruss b (v 0. y -hw) (v 0. y hw) 6.0 4.5 4 1.2 paleGold keelSteel
        b.Box (v 0. 218. 0., v 9. 4.5 14., paleGold)
        b.Box (v 0. 224. 0., v 3.0 3.0 3.0, amber)
        shield b (v 0. 116. 29.) (Vec3.unitX * 12.) (Vec3.unitY * 14.) Vec3.unitZ
        for k in 1 .. 12 do
            let dx = float k * 21.5
            let hy = 124. + float k * 7.2
            for dSign in sides do
                for sz in sides do
                    beam b (v 0. hy (sz * 10.)) (v (dSign * dx) -20. (sz * 27.)) 0.92 keelSteel
                    b.Box (v (dSign * dx) -19. (sz * 27.), v 1.4 1.8 1.4, goldMetal))

    let private pylonCopies =
        [| frame (v -270. 0. 0.) 0.
           frame (v 270. 0. 0.) 0. |]

    let stromspanne =
        site "Hochbrücke »Stromspanne«" "Schrägseilbrücke · Flut-Laminarschub durch Pylon-Auge"
            NordermuendLayout.stromspanne 640.
            [| part stromspanneDeck once [| box 0. -28. 0. 560. 9. 28. |]
               part stromspannePylon pylonCopies
                   [| box 0. 25. -34. 13. 185. 14.
                      box 0. 25. 34. 13. 185. 14. |] |]
            [| v -270. 224. 0.; v 270. 224. 0.; v 0. -18. 30.; v 0. -18. -30. |]

    // -------------------------------------------------------------------------
    // 3. Versiegeltes Tor »Kernroute« (durchgehender Flansch + 4 Reaktor-Pods)
    // -------------------------------------------------------------------------
    let private kernrouteSeg = mesh (fun b ->
        let r = 440.
        let halfA = tau / 32.0
        let pt a rr z = v (sin a * rr) (cos a * rr - r) z
        b.Hexahedron ([| pt -halfA (r - 18.) -18.; pt halfA (r - 18.) -18.; pt halfA (r + 18.) -18.; pt -halfA (r + 18.) -18.
                         pt -halfA (r - 18.) 18.; pt halfA (r - 18.) 18.; pt halfA (r + 18.) 18.; pt -halfA (r + 18.) 18. |], slateDark)
        b.Hexahedron ([| pt (-halfA * 0.85) (r + 14.) -20.; pt (halfA * 0.85) (r + 14.) -20.; pt (halfA * 0.85) (r + 28.) -20.; pt (-halfA * 0.85) (r + 28.) -20.
                         pt (-halfA * 0.85) (r + 14.) 20.; pt (halfA * 0.85) (r + 14.) 20.; pt (halfA * 0.85) (r + 28.) 20.; pt (-halfA * 0.85) (r + 28.) 20. |], chalk)
        beam b (pt -halfA (r + 29.) 0.) (pt halfA (r + 29.) 0.) 3.6 paleGold
        beam b (pt -halfA (r - 20.) 14.) (pt halfA (r - 20.) 14.) 2.2 goldMetal
        beam b (pt -halfA (r - 20.) -14.) (pt halfA (r - 20.) -14.) 2.2 goldMetal
        b.Box (v 0. -19. 0., v 26. 3.2 7.5, violet)
        for rx in [ -48.; -24.; 0.; 24.; 48. ] do
            b.Box (v rx 8. 20.5, v 2.8 18. 3.2, shellStone)
            b.Box (v rx 8. -20.5, v 2.8 18. 3.2, shellStone))

    let private kernrouteCopies =
        Array.init 16 (fun i ->
            let a = float i * tau / 16.0
            let q = Quat.fromAxisAngle Vec3.unitZ (-a)
            { CivilStations.Offset = v (sin a * 440.) (cos a * 440.) 0.
              CivilStations.Attitude = q })

    let private kernrouteLocks = mesh (fun b ->
        let r = 432.
        for aDeg in [ 0.; 60.; -60. ] do
            let a = aDeg * Math.PI / 180.
            let p0 = v (cos a * -r) (sin a * -r) 0.
            let p1 = v (cos a * r) (sin a * r) 0.
            latticeTruss b p0 p1 10. 8. 14 2.4 beatenGold keelSteel
            beam b (p0 + v 0. 0. 15.) (p1 + v 0. 0. 15.) 3.4 redGlow
            for s in sides do
                b.Box (v (cos a * s * (r - 12.)) (sin a * s * (r - 12.)) 0., v 16. 16. 22., chalk)
        // 4 kardinale externe Reaktor-/Stabilisator-Pods am Außenring
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let p = v (cos a * 476.) (sin a * 476.) 0.
            b.Box (p, v 18. 18. 24., shellStone)
            b.Box (p + v (cos a * 18.) (sin a * 18.) 0., v 6. 6. 18., patina)
            beam b (v (cos a * 448.) (sin a * 448.) 0.) p 6.0 keelSteel
        CivilStations.tower b 0. 0. [| -22., 76.; 0., 84.; 22., 76. |] slateDark
        for s in sides do
            let z = s * 22.
            shield b (v 0. 0. (z + s * 4.)) (Vec3.unitX * 42.) (Vec3.unitY * 48.) (Vec3.unitZ * s)
            for k in 0 .. 7 do
                let a = float k * tau / 8.0
                let na = float (k + 1) * tau / 8.0
                beam b (v (cos a * 78.) (sin a * 78.) z) (v (cos na * 78.) (sin na * 78.) z) 3.8 goldMetal)

    let kernroute =
        site "Versiegeltes Tor »Kernroute«" "Monolithisches Grenzportal · versiegelt"
            NordermuendLayout.kernroute 520.
            [| part kernrouteSeg kernrouteCopies [||]
               part kernrouteLocks once [| box 0. 0. 0. 455. 455. 24. |] |]
            [| v 0. 462. 0.; v 0. -462. 0.; v 462. 0. 0.; v -462. 0. 0. |]

    // -------------------------------------------------------------------------
    // 4. Speicherblock IV »Zollverschluss« (EIN gigantisches Zitadellen-Deck
    //    mit Unterbaukiel, fest verankertem Tresor 4B & Fluttor-Portalrahmen!)
    // -------------------------------------------------------------------------
    let private speicherBlock = mesh (fun b ->
        b.Box (v 0. -72. 0., v 74. 20. 74., granite)
        b.Box (v 0. -51. 0., v 75.5 2.4 75.5, shellStone)
        b.Box (v 0. 18. 0., v 72. 68. 72., klinker)
        b.Box (v 0. 88. 0., v 75. 3.2 75., paleGold)
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let n = v (sin a) 0. (cos a)
            facadeWindows b (n * 72.6 + v 0. -42. 0.) n 126. 9.5 12 14 (17 + i * 13) paleGold true
            archOpening b (n * 74.3 + v 0. -90. 0.) n 14. 16. 12. 6.0 6 granite paleGold darkPane
            steppedGable b (n * 71.5 + v 0. 88. 0.) n 44. 26. 5 klinker paleGold true
        let r0 = [| v -73. 90. -73.; v 73. 90. -73.; v 73. 90. 73.; v -73. 90. 73. |]
        let r1 = [| v -42. 108. -42.; v 42. 108. -42.; v 42. 108. 42.; v -42. 108. 42. |]
        b.Loft ([| r0; r1 |], true, true, patina)
        for sx in sides do
            for sz in sides do
                CivilStations.tower b (sx * 64.) (sz * 64.) [| 90., 9.5; 106., 9.0; 118., 1.8 |] patina
                b.Box (v (sx * 64.) 120. (sz * 64.), v 1.4 1.6 1.4, goldMetal)
        shield b (v 0. 42. 74.2) (Vec3.unitX * 14.) (Vec3.unitY * 18.) Vec3.unitZ)

    let private speicherCopies =
        [| frame (v -116. 0. -116.) Math.PI
           frame (v 116. 0. -116.) Math.PI
           frame (v -116. 0. 116.) 0.
           frame (v 116. 0. 116.) 0. |]

    let private speicherBridgesAndVault = mesh (fun b ->
        // EIN einheitliches Zitadellen-Deck mit Kiel trägt ALLE 4 Speicher & den Innenhof!
        b.Box (v 0. -95. 0., v 188. 4.2 188., granite)
        hullKeel b 0. 0. -99. 24. 172. 172.
        // Fluttor-Portalrahmen auf z = +165 (fasst beide bewegten floodDoorMesh-Flügel ein!)
        b.Box (v 0. 28. 165., v 88. 6.5 11., chalk)
        b.Box (v 0. 35. 165., v 90. 2.0 12., paleGold)
        b.Box (v 0. -62. 165., v 88. 3.5 11., keelSteel)
        for sx in sides do
            b.Box (v (sx * 86.) -18. 165., v 6. 48. 10., shellStone)
        // Verglaste Himmelsbrücken & Stahl-Fachwerkstege über den offenen Fleeten
        for z in [ -90.; 90. ] do
            pressurizedBridge b (v -44. 44. z) (v 44. 44. z) 3.8
            latticeTruss b (v -44. 76. z) (v 44. 76. z) 4.2 3.2 6 0.65 keelSteel paleGold
        for x in [ -90.; 90. ] do
            pressurizedBridge b (v x 58. -44.) (v x 58. 44.) 3.8
        // Fest auf dem Hofsockel verankerter Tresor 4B (y = -92..-8)
        CivilStations.tower b 0. 0. [| -92., 34.; -66., 28.; -44., 22.; -14., 20.; -10., 22. |] shellStone
        CivilStations.cylinder b 0. 0. -12. -8. 22.5 paleGold
        baroqueDome b 0. 0. -8. 16. 18. 12 patina paleGold amber
        b.Box (v 0. -26. 20.6, v 9.5 9.5 1.4, amber))

    let speicherIV =
        site "Speicherblock IV »Zollverschluss«" "Fluttore öffnen bei Ebbe/Stauwasser · Tresor 4B"
            NordermuendLayout.speicherIV 315.
            [| part speicherBlock speicherCopies [| box 0. 0. 0. 75. 95. 75. |]
               part speicherBridgesAndVault once [| box 0. -26. 0. 18. 16. 18. |] |]
            [| v -116. 122. -116.; v 116. 122. 116.; v 0. 16. 0. |]

    // -------------------------------------------------------------------------
    // 5. Containerterminal »Reiherstieg« (tiefer Dock-Kiel + 6 Pfeiler unter Ponton)
    // -------------------------------------------------------------------------
    let private reiherstiegQuay = mesh (fun b ->
        hullKeel b 0. 0. -76. 34. 285. 108.
        b.Box (v 0. -58. 0., v 295. 18. 115., granite)
        // Dunkles Hafenasphalt-Deck mit schmalen goldenen Sicherheitskanten & Fahrbahnmarkierungen
        b.Box (v 0. -39. 0., v 296. 2.2 117., slateDark)
        for sz in sides do
            b.Box (v 0. -36.5 (sz * 116.5), v 296. 1.0 1.8, paleGold)
        for sx in sides do
            b.Box (v (sx * 294.5) -36.5 0., v 1.8 1.0 117., paleGold)
        for i in -9 .. 9 do
            let x = float i * 30.
            b.Box (v x -56. 117., v 4.5 14. 3.2, slateDark)
            b.Box (v x -36.6 -50., v 0.5 0.16 42., chalk)
            CivilStations.cylinder b x 110. -38. -33. 2.2 goldMetal
        for sz in [ -90.; 72. ] do
            beam b (v -288. -36. sz) (v 288. -36. sz) 2.8 keelSteel
        for mx in [ -255.; -155.; -55.; 55.; 155.; 255. ] do
            latticeTruss b (v mx -36. -104.) (v mx 48. -104.) 2.2 2.2 6 0.45 keelSteel shellStone
            b.Box (v mx 50. -98., v 10. 3.2 4.8, ivoryGlow)
        // Terminal-Leitstand mit echten 3,6 m Loggia-Geschossen
        b.Box (v -268. -10. -18., v 18. 28. 22., chalk)
        steppedLoggia b (v -268. -32. 4.4) Vec3.unitZ 32. 0. 8 4.2 13 patina
        b.Box (v -268. 24. -18., v 24. 7. 26., crystalGlass)
        b.Box (v -268. 33. -18., v 26. 2.2 28., paleGold)
        // Fest verankertes Übergabe-Ponton vorn (+Z) mit 6 Tragpfeilern zum Hauptkai!
        b.Box (v 0. -42. 108., v 240. 6. 22., granite)
        b.Box (v 0. -35.8 129., v 240. 1.0 1.4, amber)
        for px in [ -200.; -120.; -40.; 40.; 120.; 200. ] do
            beam b (v px -74. 92.) (v px -46. 108.) 4.2 keelSteel
            beam b (v px -46. 96.) (v px -46. 114.) 3.6 chalk
        shield b (v -275. -56. 116.) (Vec3.unitX * 16.) (Vec3.unitY * 14.) Vec3.unitZ)

    let private containerStack = mesh (fun b ->
        corrugatedBox b (v 0. -30. 0.) 22. 6.5 13.5 chalk keelSteel paleGold
        corrugatedBox b (v 0. -16. 0.) 22. 6.5 13.5 klinker slateDark beatenGold
        corrugatedBox b (v 0. -2. 0.) 22. 6.5 13.5 patina keelSteel chalk)

    let private containerStackCopies =
        Array.init 10 (fun i ->
            let x = -238. + float i * 52.8
            frame (v x 0. -50.) (if i % 3 = 0 then 0.0 else Math.PI))

    let reiherstieg =
        site "Containerterminal »Reiherstieg«" "6 Portalkräne · Live-Containerumschlag"
            NordermuendLayout.reiherstieg 365.
            [| part reiherstiegQuay once [| box 0. -56. 0. 296. 20. 116. |]
               part containerStack containerStackCopies [||] |]
            [| for i in 0 .. 5 -> v (NordermuendLayout.craneX i) -30. 122. |]

    // -------------------------------------------------------------------------
    // 6. Frühkai »Morgentaxe« (Kai zurückgezogen auf z = -72..+26, 4 offene
    //    Liege-Fingerpiers zwischen den 3 Schuten — NULL Überlappung!)
    // -------------------------------------------------------------------------
    let private fruehkaiMesh = mesh (fun b ->
        hullKeel b 0. -23. -58. 30. 202. 46.
        for sx in sides do
            solarWing b (v (sx * 110.) -46. -68.) (-Vec3.unitZ) 48. 20.
        b.Box (v 0. -46. -23., v 210. 12. 49., granite)
        // Dunkles Schiefer-Kaideck mit schmalen goldenen Sicherheitskanten
        b.Box (v 0. -33. -23., v 210. 1.8 49.5, slateDark)
        for kz in [ -72.; 26. ] do
            b.Box (v 0. -31. kz, v 210. 0.9 1.5, paleGold)
        for sx in sides do
            b.Box (v (sx * 209.5) -31. -23., v 1.5 0.9 50., paleGold)
        for sx in sides do
            b.Box (v (sx * 145.) -16. -24., v 32. 18. 34., klinker)
            b.Box (v (sx * 145.) 4. -24., v 34. 2.2 36., paleGold)
            facadeWindows b (v (sx * 145.) -24. 10.6) Vec3.unitZ 54. 12. 2 5 (19 + int sx) paleGold false
            steppedGable b (v (sx * 145.) 4. 10.4) Vec3.unitZ 26. 18. 4 klinker paleGold true
            steppedGable b (v (sx * 145.) 4. -58.4) (-Vec3.unitZ) 26. 18. 4 klinker paleGold false
        for cx, col in [ -176., chalk; -152., patina; 152., klinker; 176., beatenGold ] do
            corrugatedBox b (v cx -26. 14.) 9. 4.8 8. col keelSteel paleGold
            corrugatedBox b (v cx -16. 14.) 8. 4.5 7. shellStone keelSteel beatenGold
        for bx in [ -180.; -140.; -80.; -40.; 40.; 80.; 140.; 180. ] do
            CivilStations.cylinder b bx 22. -32. -27. 2.2 goldMetal
        // Dunkle Stahl-Auktionshalle mit goldenem First & warmen Stirngiebel-Bögen
        for i in -4 .. 4 do
            let x = float i * 26.
            beam b (v x -32. -58.) (v x 10. -58.) 1.8 keelSteel
            beam b (v x -32. 10.) (v x 10. 10.) 1.8 keelSteel
            for k in 0 .. 7 do
                let a0 = Math.PI * float k / 8.0
                let a1 = Math.PI * float (k + 1) / 8.0
                let pt a = v x (10. + sin a * 26.) (-24. - cos a * 34.)
                beam b (pt a0) (pt a1) 1.45 keelSteel
        beam b (v -105. 36.5 -24.) (v 105. 36.5 -24.) 1.4 paleGold
        for sx in sides do
            let ex = sx * 104.
            archOpening b (v ex -28. -24.) (Vec3.unitX * sx) 22. 22. 22. 3.0 8 keelSteel paleGold warmGlass
        // 4 schlanke Fingerpiers ZWISCHEN den 3 Schuten — offene Liegeplätze ohne Clipping!
        for fx in [ -162.; -55.; 55.; 162. ] do
            b.Box (v fx -38. 51., v 5.5 4.0 25., granite)
            b.Box (v fx -33.8 51., v 5.8 0.8 25.2, slateDark)
            for sx in sides do
                b.Box (v (fx + sx * 5.2) -33.0 51., v 0.7 0.7 25.2, paleGold)
            beam b (v fx -56. 20.) (v fx -40. 48.) 2.8 keelSteel
            CivilStations.cylinder b fx 72. -34. -29. 1.6 goldMetal
        // Feste Gangways & Ladeausleger direkt von der Kaikante (z = 20..22) zu jeder Schute
        for mx in [ -110.; 0.; 110. ] do
            pressurizedBridge b (v mx -26. 20.) (v mx -18. 42.) 2.0
            latticeTruss b (v mx -32. 22.) (v mx 24. 46.) 1.3 1.3 5 0.45 keelSteel paleGold
            b.Box (v mx 24. 46., v 2.4 2.4 2.4, amber)
        for mx in [ -168.; -56.; 56.; 168. ] do
            beam b (v mx -32. -64.) (v mx 22. -64.) 1.6 chalk
            b.Box (v mx 22. -60., v 7.5 2.0 4.0, sodium))

    let private fruehkaiGlass = mesh (fun b ->
        for i in -4 .. 3 do
            let x0 = float i * 26.
            let x1 = x0 + 26.
            for k in 0 .. 7 do
                let a0 = Math.PI * float k / 8.0
                let a1 = Math.PI * float (k + 1) / 8.0
                let pt x a = v x (10. + sin a * 26.) (-24. - cos a * 34.)
                b.PolygonOutward ([| pt x0 a0; pt x1 a0; pt x1 a1; pt x0 a1 |], v ((x0 + x1) * 0.5) 0. -24., crystalGlass))

    let private fruehkaiLighterMesh = mesh (fun b ->
        let h x w lo hi = ProceduralMeshes.hullSection 0. x w lo hi
        AetherTrafficMeshes.shell b
            [| h -36. 6. -8. 4.; h -24. 16. -10. 7.; h 24. 16. -10. 7.; h 36. 9. -8. 6. |]
            shellStone chalk klinkerDark seamDark
        corrugatedBox b (v 0. 9. -4.) 10. 4.5 14. klinker keelSteel beatenGold
        b.Box (v 0. 11. 22., v 8. 5.5 6.5, chalk)
        b.Box (v 0. 13. 28.8, v 6.2 2.4 0.5, lit)
        CivilStations.cylinder b 0. -22. 7. 12. 3.2 goldMetal
        latticeTruss b (v 0. 12. -18.) (v 0. 28. 2.) 0.9 0.9 4 0.35 keelSteel paleGold
        beam b (v 0. 16. 22.) (v 0. 30. 22.) 0.65 goldMetal
        beam b (v -4.5 26. 22.) (v 4.5 26. 22.) 0.42 chalk
        b.Box (v 0. 31. 22., v 1.8 1.8 1.8, amber))

    let private fruehkaiLighterCopies =
        [| frame (v -110. -18. 58.) (Math.PI * 0.5)
           frame (v 0. -18. 58.) (Math.PI * 0.5)
           frame (v 110. -18. 58.) (Math.PI * 0.5) |]

    let fruehkai =
        site "Frühkai »Morgentaxe«" "Nur bei Ebbe/Stauwasser · 3 Zoll-Lose"
            NordermuendLayout.fruehkai 270.
            [| part fruehkaiMesh once [| box 0. -46. -23. 210. 14. 50. |]
               { part fruehkaiGlass once [||] with Glazed = true }
               part fruehkaiLighterMesh fruehkaiLighterCopies [||] |]
            [| v -110. 32. 40.; v 0. 32. 40.; v 110. 32. 40. |]

    // -------------------------------------------------------------------------
    // 7. Kammerschleuse »Osttor« (Druckausgleichs-Station mit Seitentanks,
    //    kompakten Solarflügeln & Kontrollturm — 76 × 76 m Durchflug frei!)
    // -------------------------------------------------------------------------
    let private schleuseRib = mesh (fun b ->
        for s in sides do
            b.Box (v (s * 48.) 0. 0., v 11. 48. 9.5, chalk)
            b.Box (v (s * 59.5) 0. 0., v 1.6 34. 7.0, beatenGold)
            b.Box (v (s * 36.5) 0. 0., v 1.4 8. 8.0, cyan)
            latticeTruss b (v (s * 48.) -42. -10.5) (v (s * 48.) 42. -10.5) 1.6 1.4 5 0.45 keelSteel paleGold
            latticeTruss b (v (s * 48.) -42. 10.5) (v (s * 48.) 42. 10.5) 1.6 1.4 5 0.45 keelSteel paleGold
            for t in sides do
                beam b (v (s * 36.) (t * 42.) 0.) (v (s * 42.) (t * 36.) 0.) 1.8 beatenGold
        for t in sides do
            b.Box (v 0. (t * 48.) 0., v 59. 10. 9.5, slateDark)
            b.Box (v 0. (t * 58.5) 0., v 50. 1.6 8.2, paleGold)
            latticeTruss b (v -42. (t * 59.5) 0.) (v 42. (t * 59.5) 0.) 2.0 1.8 6 0.45 keelSteel paleGold)

    let private schleuseRibCopies =
        Array.init 6 (fun i -> frame (v 0. 0. (-78. + float i * 31.2)) 0.)

    let private schleuseBridge = mesh (fun b ->
        for s in sides do
            for dy in [ -22.; 22. ] do
                IndustryMeshes.pipeRun b [| v (s * 37.) dy -88.; v (s * 37.) dy 88. |] 1.8 cyan
                for rz in [ -60.; -20.; 20.; 60. ] do
                    IndustryMeshes.collar b (v (s * 37.) dy rz) Vec3.unitZ 2.6 1.6 1.8 goldMetal
            // Seitliche Druckausgleichs-Tankwiegen (x = ±68, innerhalb Radius 160!)
            tube b (v (s * 68.) 0. -58.) (v (s * 68.) 0. 58.) 7.5 12 shellStone
            for rz in [ -44.; 0.; 44. ] do
                IndustryMeshes.collar b (v (s * 68.) 0. rz) Vec3.unitZ 8.4 2.4 2.0 patina
                beam b (v (s * 54.) 0. rz) (v (s * 68.) 0. rz) 2.2 keelSteel
            solarWing b (v (s * 60.) 0. 0.) (Vec3.unitX * s) 34. 20.
            for sz in sides do
                b.Box (v (s * 38.) 0. (sz * 88.), v 8. 40. 8.5, beatenGold)
                IndustryMeshes.collar b (v (s * 38.) 16. (sz * 88.)) Vec3.up 9.2 2.2 2.2 chalk
                IndustryMeshes.collar b (v (s * 38.) -16. (sz * 88.)) Vec3.up 9.2 2.2 2.2 chalk
        // Unterer Stabilisator-Rumpf unter der Schleusenkammer
        hullKeel b 0. 0. -58. 20. 52. 84.
        b.Box (v 0. 64. 0., v 52. 6.5 18., chalk)
        facadeWindows b (v 0. 64. 18.4) Vec3.unitZ 88. 6.0 1 10 31 paleGold false
        facadeWindows b (v 0. 64. -18.4) (-Vec3.unitZ) 88. 6.0 1 10 47 paleGold false
        b.Box (v 0. 72. 0., v 54. 2.2 20., paleGold)
        latticeTruss b (v -46. 74. 0.) (v 46. 74. 0.) 2.0 2.0 6 0.45 keelSteel paleGold
        beam b (v 0. 74. 0.) (v 0. 92. 0.) 1.1 chalk
        beam b (v -6. 88. 0.) (v 6. 88. 0.) 0.65 amber
        shield b (v 0. 64. 19.6) (Vec3.unitX * 10.) (Vec3.unitY * 8.) Vec3.unitZ)

    let schleuse =
        site "Kammerschleuse »Osttor«" "Einfahren & Druckausgleich · vergibt Akkreditiert"
            NordermuendLayout.schleuse 160.
            [| part schleuseRib schleuseRibCopies [||]
               part schleuseBridge once
                   [| box -48. 0. 0. 12. 48. 96.
                      box 48. 0. 0. 12. 48. 96.
                      box 0. -48. 0. 60. 10. 96.
                      box 0. 48. 0. 60. 10. 96. |] |]
            [| v -36. 0. 96.; v 36. 0. 96.; v -36. 0. -96.; v 36. 0. -96. |]

    // -------------------------------------------------------------------------
    // 8. Drucktunnel »Stromsohle« (hohle achteckige Panzer-Schachttürme &
    //    abgefaste 12-seitige Druckröhre mit Außenrippen!)
    // -------------------------------------------------------------------------
    let private tunnelRotunda = mesh (fun b ->
        let segs = 8
        let rIn = 40.
        let rOut = 50.
        let octPt r a y = v (sin a * r) y (cos a * r)
        // 8 massive achteckige Eckpilaster & 7 geschlossene Panzer-Seitenwände
        // (+Z-Öffnung für y < -150 bleibt exakt für die Druckröhre frei!)
        for i in 0 .. segs - 1 do
            let a0 = float i * tau / float segs - tau / 16.0
            let a1 = float (i + 1) * tau / float segs - tau / 16.0
            let am = (a0 + a1) * 0.5
            let isTubeMouth = i = 0
            // Eckpilaster
            beam b (octPt 48.5 a0 -244.) (octPt 48.5 a0 262.) 4.2 chalk
            beam b (octPt 51.0 a0 -244.) (octPt 51.0 a0 262.) 1.5 keelSteel
            // Geschlossene Wandtafel
            let yBot = if isTubeMouth then -148. else -244.
            let wallRing y = [| octPt rIn a0 y; octPt rIn a1 y; octPt rOut a1 y; octPt rOut a0 y |]
            b.Hexahedron (Array.append (wallRing yBot) (wallRing 262.), if i % 2 = 0 then granite else klinkerDark)
            // Vergoldeter Portal-Sturz über dem Tunnelmaul
            if isTubeMouth then
                beam b (octPt 47. a0 -148.) (octPt 47. a1 -148.) 4.5 paleGold
                b.Box (v 0. -142. 46.5, v 12. 3.2 2.2, cyan)
            // Dezente waagerechte Sehschlitze außen an den 7 geschlossenen Seiten
            else
                let outN = v (sin am) 0. (cos am)
                for wy in [ -116.; -68.; -20.; 28.; 76.; 124.; 172.; 220. ] do
                    b.Box (octPt 47.2 am wy + outN * 0.8, v (if abs outN.X > 0.7 then 0.8 else 9.5) 2.2 (if abs outN.Z > 0.7 then 0.8 else 9.5), if int (abs wy) % 96 = 0 then amberWarm else panes)
        // Gestufte achteckige Druck-Kragenringe alle 48 m außen um den Schacht
        for y in [ -140.; -92.; -44.; 4.; 52.; 100.; 148.; 196.; 244. ] do
            for i in 0 .. segs - 1 do
                let a0 = float i * tau / float segs - tau / 16.0
                let a1 = float (i + 1) * tau / float segs - tau / 16.0
                beam b (octPt 52.5 a0 y) (octPt 52.5 a1 y) 2.8 shellStone
                beam b (octPt 54.0 a0 (y + 3.2)) (octPt 54.0 a1 (y + 3.2)) 1.15 paleGold
        // Kompakte Solarflügel an den Außenflanken
        for sx in sides do
            solarWing b (v (sx * 50.) 180. 0.) (Vec3.unitX * sx) 34. 20.
        // Feine 12-Säulen-Barock-Kuppelkrone oben auf dem Schachtturm
        let cSegs = 12
        for i in 0 .. cSegs - 1 do
            let a0 = float i * tau / float cSegs
            let a1 = float (i + 1) * tau / float cSegs
            let pt a r y = v (cos a * r) y (sin a * r)
            beam b (pt a0 46. 262.) (pt a0 46. 296.) 3.4 chalk
            beam b (pt a0 48. 296.) (pt a1 48. 296.) 3.8 paleGold
            beam b (pt a0 48. 296.) (pt a0 32. 316.) 3.4 patina
            beam b (pt a0 32. 316.) (pt a1 32. 316.) 3.0 paleGold
            beam b (pt a0 46. 262.) (pt a1 46. 262.) 2.8 cyan
            let am = (a0 + a1) * 0.5
            let n = v (cos am) 0. (sin am)
            archOpening b (n * 46. + v 0. 268. 0.) n 7.5 12. 7.0 2.0 6 chalk paleGold warmGlass)

    let private rotundaCopies =
        [| frame (v 0. 0. -475.) 0.
           frame (v 0. 0. 475.) Math.PI |]

    let private tunnelTube = mesh (fun b ->
        let yTube = -200.
        // Innere Druckkanal-Wände (72 x 72 m Durchflug bleibt 100 % offen!)
        for sx in sides do
            b.Box (v (sx * 44.) yTube 0., v 8. 36. 480., klinkerDark)
            b.Box (v (sx * 52.) yTube 0., v 2.6 24. 480., granite)
            for dy in [ -16.; 16. ] do
                IndustryMeshes.pipeRun b [| v (sx * 35.5) (yTube + dy) -470.; v (sx * 35.5) (yTube + dy) 470. |] 1.35 (if dy > 0. then sodium else cyan)
                IndustryMeshes.pipeRun b [| v (sx * 54.5) (yTube + dy) -460.; v (sx * 54.5) (yTube + dy) 460. |] 1.25 (if dy > 0. then cyan else sodium)
            // 45°-abgefaste äußere Panzerschürzen oben und unten
            for sy in sides do
                let r0 = [| v (sx * 36.) (yTube + sy * 48.) -475.
                            v (sx * 54.) (yTube + sy * 26.) -475.
                            v (sx * 46.) (yTube + sy * 22.) -475.
                            v (sx * 32.) (yTube + sy * 40.) -475. |]
                let r1 = [| v (sx * 36.) (yTube + sy * 48.) 475.
                            v (sx * 54.) (yTube + sy * 26.) 475.
                            v (sx * 46.) (yTube + sy * 22.) 475.
                            v (sx * 32.) (yTube + sy * 40.) 475. |]
                b.Loft ([| r0; r1 |], true, true, slateDark)
        for sy in sides do
            b.Box (v 0. (yTube + sy * 44.) 0., v 42. 8. 480., slateDark)
        // Durchgehender Unterbau-Kiel unter der 950 m langen Druckröhre
        hullKeel b 0. 0. (yTube - 52.) 22. 46. 455.)

    let private tunnelRib = mesh (fun b ->
        let yTube = -200.
        // Innere Leitspanten
        beam b (v -36. (yTube + 36.) 0.) (v 36. (yTube + 36.) 0.) 2.0 sodium
        beam b (v -36. (yTube - 36.) 0.) (v 36. (yTube - 36.) 0.) 2.0 beatenGold
        for s in sides do
            beam b (v (s * 36.) (yTube - 36.) 0.) (v (s * 36.) (yTube + 36.) 0.) 1.8 paleGold
            beam b (v (s * 36.) (yTube + 22.) 0.) (v (s * 22.) (yTube + 36.) 0.) 1.6 chalk
            b.Box (v (s * 34.) (yTube + 28.) 0., v 1.8 1.6 4.2, sodium)
            b.Box (v (s * 34.) (yTube - 28.) 0., v 1.6 1.6 3.2, cyan)
        // Schwere achteckige Außen-Druckspanten alle 60 m rund um die Röhre
        let pts =
            [| v -56. (yTube - 24.) 0.; v -56. (yTube + 24.) 0.
               v -34. (yTube + 53.) 0.; v 34. (yTube + 53.) 0.
               v 56. (yTube + 24.) 0.; v 56. (yTube - 24.) 0.
               v 34. (yTube - 53.) 0.; v -34. (yTube - 53.) 0. |]
        for i in 0 .. pts.Length - 1 do
            let a = pts.[i]
            let c = pts.[(i + 1) % pts.Length]
            beam b a c 2.8 (if i % 2 = 0 then chalk else shellStone)
            beam b (a + v 0. 0. 3.2) (c + v 0. 0. 3.2) 1.05 goldMetal)

    let private tunnelRibCopies =
        Array.init 16 (fun i -> frame (v 0. 0. (-450. + float i * 60.)) 0.)

    let suedtunnel =
        site "Drucktunnel »Stromsohle«" "Scannerblinder Schleichweg unter dem Süderstrom"
            NordermuendLayout.suedtunnel 640.
            [| part tunnelRotunda rotundaCopies [||]
               part tunnelTube once
                   [| for sz in sides do
                          for sx in sides do
                              yield box (sx * 48.) 60. (sz * 475.) 8. 260. 48.
                      yield box -44. -200. 0. 8. 44. 480.
                      yield box 44. -200. 0. 8. 44. 480.
                      yield box 0. -244. 0. 52. 8. 480.
                      yield box 0. -156. 0. 52. 8. 480. |]
               part tunnelRib tunnelRibCopies [||] |]
            [| v 0. 308. -475.; v 0. 308. 475.; v 0. -168. 0. |]

    // -------------------------------------------------------------------------
    // 9. Sperrwerk »Sturmflut« (gestufte Panzerbastionen, massiver unterer
    //    Sperrschwellen-Rumpf & schwere gekrümmte Tainter-Sektortore!)
    // -------------------------------------------------------------------------
    let private sperrwerkPierMesh = mesh (fun b ->
        // Verjüngte achteckige AETHER-Verteidigungsbastion (4 Höhenstufen!)
        let bastionRing y wx zBack zFront =
            let cx = wx * 0.62
            [| v -cx y zBack; v cx y zBack
               v wx y (zBack * 0.55); v wx y (zFront * 0.50)
               v (cx * 0.72) y (zFront * 0.85); v 0. y zFront
               v (-cx * 0.72) y (zFront * 0.85); v -wx y (zFront * 0.50)
               v -wx y (zBack * 0.55) |]
        b.Loft ([| bastionRing -120. 32. 40. -52.
                   bastionRing -36. 28. 36. -48.
                   bastionRing 48. 24. 33. -45.
                   bastionRing 118. 22. 30. -42. |], true, true, granite)
        // Gestufte gepanzerte Galerie-Gürtel mit Telemetrie-Bändern bei y = -38 & +46
        for gy, wx, zB, zF, glowCol in [ -38., 31., 39., -51., cyan; 46., 27., 36., -48., amber ] do
            b.Loft ([| bastionRing (gy - 3.5) wx zB zF; bastionRing (gy + 3.5) (wx + 0.8) (zB + 0.8) (zF - 0.8) |], true, true, chalk)
            b.Loft ([| bastionRing (gy + 3.5) (wx + 1.2) (zB + 1.2) (zF - 1.2); bastionRing (gy + 5.8) (wx + 1.2) (zB + 1.2) (zF - 1.2) |], true, true, paleGold)
            b.Box (v 0. (gy + 0.5) (zF - 0.6), v 14. 1.5 1.4, glowCol)
        // Eingelassene vertikale Panzerkanäle & goldene Zierfluten an beiden Flanken
        for s in sides do
            for zOff in [ -12.; 8. ] do
                beam b (v (s * 29.5) -114. zOff) (v (s * 23.0) 114. zOff) 2.2 slateDark
                beam b (v (s * 30.4) -114. zOff) (v (s * 23.8) 114. zOff) 0.72 goldMetal
            b.Box (v (s * 28.) 122. 0., v 4.2 1.2 34., slateDark)
            beam b (v (s * 31.8) 126. -32.) (v (s * 31.8) 126. 32.) 0.55 goldMetal
        b.Box (v 0. 122. -4., v 28. 5. 38., shellStone)
        b.Box (v 0. 129. -4., v 22. 4. 26., paleGold)
        tube b (v -27. -16. 0.) (v 27. -16. 0.) 11. 12 beatenGold
        for s in sides do
            IndustryMeshes.collar b (v (s * 26.5) -16. 0.) Vec3.unitX 13.5 3.2 2.4 chalk
            IndustryMeshes.collar b (v (s * 26.5) -16. 0.) Vec3.unitX 9.5 1.8 1.6 slateDark
        b.Box (v 0. 0. -46.8, v 4.0 96. 2.2, redGlow)
        for py in [ -90.; -60.; -30.; 0.; 30.; 60.; 90. ] do
            b.Box (v 0. py -49.5, v 7.5 1.8 1.4, if int (abs py) % 60 = 0 then amber else ivoryGlow)
        // Zweigeschossiges Wachhaus mit schräger Kristallglas-Kanzel & Patinadach
        b.Box (v 0. 136. -2., v 19. 9. 21., klinker)
        b.Box (v 0. 146. -2., v 21. 1.8 23., paleGold)
        b.Box (v 0. 151. -4., v 15. 4.5 16., crystalGlass)
        let r0 = [| v -18. 156. -22.; v 18. 156. -22.; v 18. 156. 14.; v -18. 156. 14. |]
        let r1 = [| v -8. 166. -12.; v 8. 166. -12.; v 8. 166. 4.; v -8. 166. 4. |]
        b.Loft ([| r0; r1 |], true, true, patina)
        beam b (v 0. 166. -4.) (v 0. 184. -4.) 0.85 goldMetal
        b.Box (v 0. 186. -4., v 1.8 1.8 1.8, amber)
        facadeWindows b (v 0. 133. 19.2) Vec3.unitZ 32. 6.0 2 4 31 paleGold false
        facadeWindows b (v 0. 133. -23.2) (-Vec3.unitZ) 32. 6.0 2 4 37 paleGold false
        for s in sides do
            facadeWindows b (v (s * 19.2) 133. -2.) (Vec3.unitX * s) 34. 6.0 2 4 (43 + int s) paleGold false
        shield b (v 0. 80. 34.) (Vec3.unitX * 14.) (Vec3.unitY * 14.) Vec3.unitZ)

    let private sperrwerkPierCopies =
        Array.init 6 (fun i -> frame (NordermuendLayout.sperrwerkPierOffset i) 0.)

    let private sperrwerkBridges = mesh (fun b ->
        // Durchgehender oberer Betriebsviadukt + massiver unterer Sperrschwellen-Rumpf!
        for i in 0 .. 4 do
            let p = NordermuendLayout.sperrwerkPierOffset i
            let q = NordermuendLayout.sperrwerkPierOffset (i + 1)
            latticeTruss b (p + v 0. 118. 0.) (q + v 0. 118. 0.) 5.5 4.8 6 0.95 keelSteel paleGold
            pressurizedBridge b (p + v 0. 128. 0.) (q + v 0. 128. 0.) 3.6
            // Solider abgefaste Sperrschwellen-Betonbalken (y = -135..-113) verbindet alle 6 Bastionen!
            let dir = Vec3.normalize (q - p)
            let nOut = Vec3.normalize (Vec3.cross dir Vec3.up)
            let sillAt (pt: Vec3) =
                [| pt + nOut * -22. + v 0. -135. 0.
                   pt + nOut * 22. + v 0. -135. 0.
                   pt + nOut * 26. + v 0. -122. 0.
                   pt + nOut * 20. + v 0. -112. 0.
                   pt + nOut * -20. + v 0. -112. 0.
                   pt + nOut * -26. + v 0. -122. 0. |]
            b.Loft ([| sillAt p; sillAt q |], true, true, granite)
            beam b (p + nOut * 21. + v 0. -112. 0.) (q + nOut * 21. + v 0. -112. 0.) 1.8 paleGold
            beam b (p + nOut * -21. + v 0. -112. 0.) (q + nOut * -21. + v 0. -112. 0.) 1.8 keelSteel
        // End-Bastionen mit Solarflügeln an Pfeiler 0 und 5
        let p0 = NordermuendLayout.sperrwerkPierOffset 0
        let p5 = NordermuendLayout.sperrwerkPierOffset 5
        solarWing b (p0 + v -26. 68. 0.) (-Vec3.unitX) 54. 24.
        solarWing b (p5 + v 26. 68. 0.) Vec3.unitX 54. 24.)

    let sperrwerk =
        site "Sperrwerk »Sturmflut«" "Wellenfronten bei Flut · Deckung hinter den Pfeilern"
            NordermuendLayout.sperrwerk 520.
            [| part sperrwerkPierMesh sperrwerkPierCopies [| box 0. 0. 0. 26. 122. 34. |]
               part sperrwerkBridges once [||] |]
            [| for i in 0 .. 5 -> NordermuendLayout.sperrwerkPierOffset i + v 0. 136. 0. |]

    // -------------------------------------------------------------------------
    // 10. Altonaer Reede (vereinheitlichte Außenreede: Ballast-Ankerring unten,
    //     Fingerpiers zu den Hulks & radiales Mooring-Gantry oben!)
    // -------------------------------------------------------------------------
    let private altonaMesh = mesh (fun b ->
        // Tiefer Ballast-Kiel unter der Wellenbrecher-Mole
        hullKeel b -180. 0. -58. 34. 24. 160.
        b.Box (v -180. -40. 0., v 26. 18. 165., granite)
        b.Box (v -180. -21. 0., v 28. 2.4 166., paleGold)
        // Gestreifter Klinker-und-Kreide-Leuchtturm mit Laternenkäfig
        CivilStations.tower b -180. -145. [| -22., 19.; 14., 16.5 |] klinker
        CivilStations.tower b -180. -145. [| 14., 16.5; 44., 14.2 |] chalk
        CivilStations.tower b -180. -145. [| 44., 14.2; 78., 11.8 |] klinker
        CivilStations.cylinder b -180. -145. 77. 82. 15.8 paleGold
        for k in 0 .. 7 do
            let a = float k * (tau / 8.0)
            beam b (v (-180. + cos a * 12.2) 82. (-145. + sin a * 12.2))
                   (v (-180. + cos a * 12.2) 102. (-145. + sin a * 12.2)) 0.72 chalk
        baroqueDome b -180. -145. 101. 18. 13.0 12 patina paleGold sodium
        // Feste Fingerpiers & Glasgänge verbinden BEIDE Hulks direkt mit der Mole!
        pressurizedBridge b (v -154. -22. -62.) (v 20. -18. -62.) 3.2
        beam b (v -154. -40. -62.) (v 20. -24. -62.) 2.2 keelSteel
        pressurizedBridge b (v -154. -24. 84.) (v 66. -22. 84.) 3.2
        beam b (v -154. -40. 84.) (v 66. -28. 84.) 2.2 keelSteel
        // Sauberer unterer Anker-Ring (y = -58, r = 178) & 5 äußere Festmache-Pylone (KEIN Kabel-Spinnennetz!)
        let segs = 24
        let ringR = 178.
        for k in 0 .. segs - 1 do
            let a0 = float k * tau / float segs
            let a1 = float (k + 1) * tau / float segs
            let p0 = v (cos a0 * ringR) -58. (sin a0 * ringR)
            let p1 = v (cos a1 * ringR) -58. (sin a1 * ringR)
            beam b p0 p1 4.8 granite
            beam b (p0 + v 0. 4.8 0.) (p1 + v 0. 4.8 0.) 1.25 paleGold
            beam b (p0 - v 0. 4.8 0.) (p1 - v 0. 4.8 0.) 2.0 keelSteel
        // 4 waagerechte Radialträger binden den Ankerring sauber an den Wellenbrecher-Kiel
        for rz in [ -120.; -40.; 40.; 120. ] do
            let dx = Math.Sqrt(max 0.0 (ringR * ringR - rz * rz))
            latticeTruss b (v -168. -58. rz) (v (-dx) -58. rz) 2.2 2.2 2 0.55 keelSteel paleGold
        // 5 aufrechte, gepanzerte Außen-Festmachepylone rund um den Ankerring (Schiffe bleiben komplett frei!)
        for a in [ 0.25; 0.85; 1.55; 4.75; 5.45 ] do
            let px, pz = cos a * ringR, sin a * ringR
            CivilStations.tower b px pz [| -58., 6.8; -18., 5.2; 14., 4.6 |] chalk
            for py in [ -46.; -20.; 6. ] do
                IndustryMeshes.collar b (v px py pz) Vec3.up 6.0 2.0 1.8 beatenGold
            beam b (v px 14. pz) (v px 22. pz) 0.85 keelSteel
            IndustryMeshes.globe b (v px 24. pz) 3.4 sodium
        // 3 Schaltbojen sauber vom Ankerring-Niveau (y = -58) getragen
        for i in 0 .. 2 do
            let p = NordermuendLayout.altonaBuoy i - NordermuendLayout.altona
            beam b (v p.X -58. p.Z) (v p.X (p.Y - 14.) p.Z) 2.2 keelSteel
            let len = Math.Sqrt(p.X * p.X + p.Z * p.Z)
            let rp = v (p.X / len * ringR) -58. (p.Z / len * ringR)
            beam b rp (v p.X -58. p.Z) 1.8 keelSteel
            CivilStations.tower b p.X p.Z [| p.Y - 14., 7.2; p.Y + 8., 5.8 |] chalk
            latticeTruss b (p + v 0. 8. 0.) (p + v 0. 22. 0.) 2.0 2.0 3 0.45 keelSteel paleGold
            b.Box (p + v 0. 24. 0., v 2.4 2.4 2.4, amber))

    let private altonaFresnel = mesh (fun b ->
        CivilStations.cylinder b 0. 0. -7. 7. 7.5 goldMetal
        for s in sides do
            b.Box (v (s * 8.2) 0. 0., v 2.4 5.5 5.5, ivoryGlow))

    let private altonaHulk = mesh (fun b ->
        let h z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        AetherTrafficMeshes.shell b
            [| h -52. 6. -12. 8.; h -30. 18. -16. 12.; h 32. 18. -16. 12.; h 50. 10. -12. 10. |]
            shellStone klinkerDark chalk seamDark
        b.Box (v 0. 18. 18., v 12. 8. 10., chalk)
        b.Box (v 0. 20. 8., v 11. 2.6 0.6, amberWarm)
        CivilStations.cylinder b 0. 28. 20. 34. 3.8 klinker
        beam b (v 0. 12. -24.) (v 0. 30. -4.) 1.2 keelSteel)

    let private altonaHulkCopies =
        [| frame (v 42. -18. -62.) (Math.PI * 0.42)
           frame (v 88. -22. 84.) (Math.PI * 0.56) |]

    let altona =
        site "Altonaer Reede" "Freiankerplatz · Ankerketten & West-Leuchtturm"
            NordermuendLayout.altona 310.
            [| part altonaMesh once
                   [| box -180. -40. 0. 26. 18. 165.
                      box -180. 45. -145. 18. 68. 18. |]
               { part altonaFresnel [| frame (v -180. 92. -145.) 0. |] [||] with Motion = CivilStations.Spin 1.1 }
               part altonaHulk altonaHulkCopies [| box 0. 0. 0. 20. 16. 52. |] |]
            [| yield v -180. 102. -145.
               for i in 0 .. 2 do yield NordermuendLayout.altonaBuoy i - NordermuendLayout.altona + v 0. 24. 0. |]

    // -------------------------------------------------------------------------
    // 11. Ruhefeld »Nordhang« (stille Gedenkinsel mit tiefem Kiel & Steinbrüstung)
    // -------------------------------------------------------------------------
    let private ruhefeldIsland = mesh (fun b ->
        orbitalKeel b 0. 0. -24. 48. 138.
        CivilStations.tower b 0. 0. [| -24., 168.; -10., 162.; -6., 158. |] seamDark
        CivilStations.cylinder b 0. 0. -7. -5. 142. granite
        // Durchgehende äußere Steinbrüstung
        let segs = 24
        for i in 0 .. segs - 1 do
            let a0 = float i * tau / float segs
            let a1 = float (i + 1) * tau / float segs
            beam b (v (cos a0 * 156.) -2. (sin a0 * 156.)) (v (cos a1 * 156.) -2. (sin a1 * 156.)) 1.8 shellStone
        for i in 0 .. 4 do
            let a = float i * (tau / 5.0) + 0.3
            beam b (v 0. -4.5 0.) (v (cos a * 126.) -4.5 (sin a * 126.)) 3.2 chalk
        CivilStations.tower b 0. 0. [| -6., 24.; 2., 20.; 10., 26.; 15., 20. |] beatenGold
        CivilStations.cylinder b 0. 0. 14. 18. 14. amberWarm
        for k in 0 .. 5 do
            let a = float k * (tau / 6.0)
            beam b (v (cos a * 28.) -5. (sin a * 28.)) (v (cos a * 26.) 28. (sin a * 26.)) 1.5 chalk
            let na = float (k + 1) * (tau / 6.0)
            beam b (v (cos a * 26.) 28. (sin a * 26.)) (v (cos na * 26.) 28. (sin na * 26.)) 1.4 goldMetal)

    let private ruhefeldTrees = mesh (fun b ->
        for i in 0 .. 11 do
            let a = float i * (tau / 12.0)
            let tx, tz = cos a * 144., sin a * 144.
            CivilStations.cylinder b tx tz -6. -2. 7.5 granite
            HabitatParks.tree b (v tx -2. tz) 34. (i * 5))

    let private ruhefeldSteleMesh = mesh (fun b ->
        // Gestufter Steinsockel trägt jeden Obsidian-Monolith fest auf der Insel!
        CivilStations.cylinder b 0. 0. -12. -6. 9.0 granite
        CivilStations.tower b 0. 0. [| -6., 5.8; 32., 3.2; 40., 0.8 |] seamDark
        for y in [ 6.; 18.; 28. ] do
            b.Box (v 0. y 0., v 4.6 0.65 4.6, chalk)
        b.Box (v 0. 35. 0., v 1.8 2.2 1.8, softGold))

    let private ruhefeldSteleCopies =
        Array.init 5 (fun i ->
            frame (NordermuendLayout.ruhefeldStele i - NordermuendLayout.ruhefeld) (float i * tau / 5.0))

    let ruhefeld =
        site "Ruhefeld »Nordhang«" "Stille Gedenkfahrt · ≤ 15 m/s, kein Boost & kein Feuer"
            NordermuendLayout.ruhefeld 215.
            [| part ruhefeldIsland once [| box 0. -14. 0. 152. 10. 152. |]
               part ruhefeldTrees once [||]
               part ruhefeldSteleMesh ruhefeldSteleCopies [||] |]
            [| yield v 0. 22. 0.
               for i in 0 .. 4 do yield NordermuendLayout.ruhefeldStele i - NordermuendLayout.ruhefeld + v 0. 38. 0. |]

    // -------------------------------------------------------------------------
    // 12. Lotshaus »Sandbank« (Ballast-Sonar-Kiel + diagonaler Peil-Fachwerkausleger
    //     verbindet ALLE 4 Pegelstangen ohne schwebende Pfähle!)
    // -------------------------------------------------------------------------
    let private lotshausMesh = mesh (fun b ->
        // Schwerer orbitaler Ballast- & Sonar-Kiel trägt alle 4 Fachwerkstelzen (y = -102..-70)
        orbitalKeel b 0. 0. -70. 32. 46.
        CivilStations.cylinder b 0. 0. -74. -68. 48. shellStone
        for sx in sides do
            for sz in sides do
                beam b (v (sx * 28.) -72. (sz * 28.)) (v (sx * 20.) 6. (sz * 20.)) 2.6 keelSteel
            beam b (v (sx * 26.) -54. -26.) (v (sx * 22.) -12. 22.) 1.3 keelSteel
            beam b (v (sx * 26.) -54. 26.) (v (sx * 22.) -12. -22.) 1.3 keelSteel
            beam b (v -26. -54. (sx * 26.)) (v 22. -12. (sx * 22.)) 1.3 keelSteel
            beam b (v -26. -12. (sx * 26.)) (v 22. -54. (sx * 22.)) 1.3 keelSteel
        b.Box (v 0. 4. 0., v 30. 3.2 30., chalk)
        b.Box (v 0. 26. 0., v 25. 20. 25., klinker)
        b.Box (v 0. 48. 0., v 30. 3.0 30., paleGold)
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            let n = v (sin a) 0. (cos a)
            facadeWindows b (n * 25.5 + v 0. 18. 0.) n 40. 10. 2 4 (41 + i) paleGold false
            beam b (n * 29. + v 0. 11. 0. - v (cos a) 0. (-sin a) * 29.)
                   (n * 29. + v 0. 11. 0. + v (cos a) 0. (-sin a) * 29.) 0.65 goldMetal
        baroqueDome b 0. 0. 50. 22. 22. 12 patina paleGold ivoryGlow
        // Sauber triangulierter Diagonal-Peilausleger (setzt Linie s3..s0 direkt ins Lotshaus fort!)
        let s0 = NordermuendLayout.lotshausStake 0 - NordermuendLayout.lotshaus
        let s1 = NordermuendLayout.lotshausStake 1 - NordermuendLayout.lotshaus
        let s2 = NordermuendLayout.lotshausStake 2 - NordermuendLayout.lotshaus
        let s3 = NordermuendLayout.lotshausStake 3 - NordermuendLayout.lotshaus
        latticeTruss b (v -18. 2. 22.) (s0 + v 0. -18. 0.) 2.2 2.2 4 0.52 keelSteel chalk
        latticeTruss b (s0 + v 0. -18. 0.) (s1 + v 0. -18. 0.) 2.2 2.2 4 0.52 keelSteel chalk
        latticeTruss b (s1 + v 0. -18. 0.) (s2 + v 0. -18. 0.) 2.2 2.2 4 0.52 keelSteel chalk
        latticeTruss b (s2 + v 0. -18. 0.) (s3 + v 0. -18. 0.) 2.2 2.2 4 0.52 keelSteel chalk
        // Zwei Zugseile von der oberen Wachhaus-Kranzgesims-Ecke & untere Druckstrebe vom Kiel
        beam b (v -14. 48. 24.) (s0 + v 0. 8. 0.) 0.65 keelSteel
        beam b (v -14. 48. 24.) (s1 + v 0. 8. 0.) 0.55 keelSteel
        b.Box (v -14. 48. 24., v 2.2 2.2 2.2, goldMetal)
        beam b (v -24. -70. 22.) (s0 + v 0. -18. 0.) 1.85 keelSteel
        for p in [ s0; s1; s2; s3 ] do
            latticeTruss b (p + v 0. -18. 0.) (p + v 0. 18. 0.) 1.8 1.8 4 0.42 chalk keelSteel
            // Rot-weiße Gezeiten-Pegeltafeln & feiner Cyan-Warnring statt greller Vollleuchte
            for k, dy in [ 0, -10.; 1, -2.; 2, 6. ] do
                b.Box (p + v 0. dy 2.1, v 2.8 1.8 0.45, if k % 2 = 0 then crimson else chalk)
            IndustryMeshes.collar b (p + v 0. 14. 0.) Vec3.up 2.6 0.9 1.0 cyan
            b.Box (p + v 0. 20. 0., v 2.0 2.0 2.0, cyan))

    let private anemometer = mesh (fun b ->
        for i in 0 .. 3 do
            let a = float i * (Math.PI * 0.5)
            beam b (v 0. 0. 0.) (v (cos a * 12.) 0. (sin a * 12.)) 0.65 goldMetal
            IndustryMeshes.globe b (v (cos a * 13.) 0. (sin a * 13.)) 2.2 ivoryGlow)

    let lotshaus =
        site "Lotshaus »Sandbank«" "4 Pegelstangen · dauerhafter Gezeiten-Pfeil im HUD"
            NordermuendLayout.lotshaus 340.
            [| part lotshausMesh once [| box 0. 28. 0. 28. 32. 28. |]
               { part anemometer [| frame (v 0. 80. 0.) 0. |] [||] with Motion = CivilStations.Spin 1.6 } |]
            [| yield v 0. 82. 0.
               for i in 0 .. 3 do yield NordermuendLayout.lotshausStake i - NordermuendLayout.lotshaus + v 0. 22. 0. |]

    // -------------------------------------------------------------------------
    // 13. Konzessions-Ader »Nordergrund« · festes achteckiges Fachwerk-Gehege!
    // -------------------------------------------------------------------------
    let private nordergrundPylon = mesh (fun b ->
        CivilStations.tower b 0. 0. [| -88., 8.5; -68., 6.2; 68., 5.4; 84., 7.8 |] chalk
        for y, r, col in [ -82., 10.2, beatenGold; -42., 7.8, slateDark; 0., 8.4, paleGold; 42., 7.6, slateDark; 80., 9.8, paleGold ] do
            IndustryMeshes.collar b (v 0. y 0.) Vec3.up r 2.6 2.2 col
        for k in 0 .. 3 do
            let a = float k * (Math.PI * 0.5) + Math.PI * 0.25
            let d = v (cos a) 0. (sin a)
            beam b (d * 13. - v 0. 62. 0.) (d * 7. + v 0. 58. 0.) 1.4 crimson
            beam b (d * 14.5 - v 0. 62. 0.) (d * 8.2 + v 0. 58. 0.) 0.65 goldMetal
            latticeTruss b (d * 7.5 - v 0. 58. 0.) (d * 6.5 + v 0. 58. 0.) 1.1 1.1 5 0.35 keelSteel shellStone
        b.Box (v 0. 0. 0., v 6.2 32. 6.2, slateDark)
        b.Box (v 0. 28. 0., v 7.6 4.4 7.6, amber)
        IndustryMeshes.dome b (v 0. 86. 0.) 6.8 crimson
        b.Box (v 0. -90. 0., v 7.2 5.2 7.2, paleGold)
        shield b (v 0. 2. 6.8) (Vec3.unitX * 4.2) (Vec3.unitY * 5.0) Vec3.unitZ)

    let private nordergrundCopies =
        Array.init 8 (fun i ->
            let a = float i * (Math.PI / 4.0)
            frame (NordermuendLayout.nordergrundPylon i - NordermuendLayout.nordergrund) (-a + Math.PI * 0.5))

    let private nordergrundRings = mesh (fun b ->
        for i in 0 .. 7 do
            let p = NordermuendLayout.nordergrundPylon i - NordermuendLayout.nordergrund
            let q = NordermuendLayout.nordergrundPylon ((i + 1) % 8) - NordermuendLayout.nordergrund
            // Schwere doppelgurtige Fachwerk-Ringträger verbinden alle 8 Türme zu EINEM Rahmen!
            latticeTruss b (p + v 0. 72. 0.) (q + v 0. 72. 0.) 2.4 2.4 8 0.55 keelSteel paleGold
            latticeTruss b (p + v 0. -72. 0.) (q + v 0. -72. 0.) 2.4 2.4 8 0.55 keelSteel crimson
            beam b (p + v 0. 76. 0.) (q + v 0. 76. 0.) 1.0 redGlow)

    let nordergrundGate =
        site "Konzessions-Ader »Nordergrund«" "AETHER-Eigentumsfeld · Konzession oder Wildschurf"
            NordermuendLayout.nordergrund 365.
            [| part nordergrundPylon nordergrundCopies [| box 0. 0. 0. 7. 90. 7. |]
               part nordergrundRings once [||] |]
            [| for i in 0 .. 7 -> NordermuendLayout.nordergrundPylon i - NordermuendLayout.nordergrund + v 0. 94. 0. |]

    let all : CivilStations.Site[] =
        [| nordmark; stromspanne; kernroute; speicherIV; reiherstieg; fruehkai
           schleuse; suedtunnel; sperrwerk; altona; ruhefeld; lotshaus; nordergrundGate |]

    // =========================================================================
    //  Dynamische Meshes für Main.fs (exakt dieselbe leuchtende Material-Sprache)
    // =========================================================================

    let floodDoorMesh = mesh (fun b ->
        b.Box (v 0. 0. 0., v 42. 42. 6.2, beatenGold)
        b.Box (v 0. 0. 6.8, v 36. 35. 1.2, slateDark)
        b.Box (v 0. 0. 8.0, v 30. 4.2 1.2, crimson)
        for dx in [ -28.; -14.; 0.; 14.; 28. ] do
            beam b (v dx -40. 6.5) (v dx 40. 6.5) 1.3 goldMetal
        for dy in [ -24.; 24. ] do
            beam b (v -40. dy 6.8) (v 40. dy 6.8) 1.2 chalk)

    let gantryCraneMesh = mesh (fun b ->
        // Authentischer Hamburger HHLA-Containerportalkran: weiße A-Portale,
        // hoher Zentral-Pylon (y = 82) & schlanke Stahl-Schrägseile!
        for sx in sides do
            let x = sx * 16.
            // A-Portal-Beine konvergieren sauber zur Portalbrücke bei y = 50
            latticeTruss b (v x -36. -66.) (v x 50. -24.) 1.5 1.5 5 0.48 chalk keelSteel
            latticeTruss b (v x -36. 58.) (v x 50. 24.) 1.5 1.5 5 0.48 chalk keelSteel
            beam b (v x 12. -44.) (v x 12. 40.) 1.35 keelSteel
            // Karminrote AETHER-Portalschwinge
            b.Box (v x 44. 0., v 1.8 2.4 26., crimson)
            // Hoher Zentral-A-Pylon über dem Ausleger (y = 50..82)
            beam b (v x 50. -22.) (v (sx * 14.) 82. 6.) 1.4 chalk
            beam b (v x 50. 22.) (v (sx * 14.) 82. 6.) 1.4 chalk
            // Schlanke Zwillingsträger des Auslegers (kein dicker gelber Balken!)
            beam b (v x 52. -64.) (v x 52. 110.) 1.55 chalk
            beam b (v x 54. -64.) (v x 54. 110.) 0.65 slateDark
            // Diagonale Stahl-Abspannseile vom Pylon-Kopf zu beiden Ausleger-Enden
            beam b (v (sx * 14.) 82. 6.) (v x 53. 106.) 0.45 keelSteel
            beam b (v (sx * 14.) 82. 6.) (v x 53. 64.) 0.45 keelSteel
            beam b (v (sx * 14.) 82. 6.) (v x 53. -58.) 0.45 keelSteel
            b.Box (v x 53.5 109.5, v 1.4 1.4 1.4, amber)
        // Querriegel & Pylon-Krone
        beam b (v -16. 50. -24.) (v 16. 50. -24.) 1.6 chalk
        beam b (v -16. 50. 24.) (v 16. 50. 24.) 1.6 chalk
        beam b (v -14. 82. 6.) (v 14. 82. 6.) 1.8 paleGold
        beam b (v -16. 52. 108.) (v 16. 52. 108.) 1.1 slateDark
        beam b (v -16. 52. -62.) (v 16. 52. -62.) 1.1 slateDark
        // Kompakte Laufkatze & feine Hubseile
        b.Box (v 0. 45. 46., v 6.5 4.2 6.0, chalk)
        b.Box (v 0. 45. 52.3, v 4.8 2.2 0.5, lit)
        for sx in [ -6.; 6. ] do
            beam b (v sx 50. 82.) (v sx -8. 82.) 0.40 keelSteel)

    let containerMesh = mesh (fun b ->
        corrugatedBox b (v 0. 0. 0.) 10. 7. 22. chalk keelSteel paleGold
        b.Box (v 0. 7.6 0., v 4.2 1.2 14., amber))

    let barrierGateMesh = mesh (fun b ->
        // Schweres gekrümmtes Hydro-Orbital-Tainter-Sektortor
        let segs = 6
        let arcPt i zOff yOff =
            let t = -1. + 2. * float i / float segs
            let ang = t * 0.34
            v (t * 62.) (yOff) (18. + cos ang * 10. + zOff)
        for i in 0 .. segs - 1 do
            let r0 = [| arcPt i 0. -24.; arcPt (i + 1) 0. -24.; arcPt (i + 1) 4. -24.; arcPt i 4. -24. |]
            let r1 = [| arcPt i 0. 24.; arcPt (i + 1) 0. 24.; arcPt (i + 1) 4. 24.; arcPt i 4. 24. |]
            b.Hexahedron (Array.append r0 r1, if i % 2 = 0 then slateDark else granite)
            beam b (arcPt i 4.8 20.) (arcPt (i + 1) 4.8 20.) 2.0 paleGold
            beam b (arcPt i 4.8 0.) (arcPt (i + 1) 4.8 0.) 2.2 crimson
            beam b (arcPt i 4.8 -20.) (arcPt (i + 1) 4.8 -20.) 2.0 paleGold
        // 4 tiefe dreieckige Hydraulik-Druckarme zurück zur Lagerachse (z = 0)
        for dx in [ -48.; -16.; 16.; 48. ] do
            beam b (v dx 0. 0.) (v dx 14. 24.) 1.8 keelSteel
            beam b (v dx 0. 0.) (v dx -14. 24.) 1.8 keelSteel
            beam b (v dx 14. 24.) (v dx -14. 24.) 1.4 beatenGold)

    let surgeWaveMesh = mesh (fun b ->
        b.Box (v 0. -18. 0., v 520. 72. 16., MeshColor.glow 0.18 0.56 0.84 0.62)
        b.Box (v 0. 42. 5., v 520. 28. 20., MeshColor.glow 0.42 0.78 0.96 0.80)
        b.Box (v 0. 76. 8., v 520. 14. 24., MeshColor.glow 0.88 0.96 1.0 0.95))

    let lockLeafMesh = mesh (fun b ->
        b.Box (v 0. 0. 0., v 20. 38. 5.8, chalk)
        b.Box (v 0. 0. 6.4, v 16. 4. 1.2, cyan)
        b.Box (v 0. 28. 6.4, v 18. 3. 1.2, paleGold)
        for dy in [ -24.; 0.; 24. ] do
            beam b (v -18. dy 6.2) (v 18. dy 6.2) 0.95 slateDark)

    let pilotLeadMesh = mesh (fun b ->
        let hull z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        AetherTrafficMeshes.shell b
            [| hull -30. 2. -4. 2.; hull -14. 9.5 -7. 8.5; hull 14. 11. -7. 10.; hull 28. 8. -6. 6. |]
            chalk paleGold slateDark seamDark
        b.Box (v 0. 12. 2., v 6.5 5.2 10., shellStone)
        b.Box (v 0. 13. -8.3, v 5.2 2.4 0.6, crystalGlass)
        b.Box (v 0. 18. 6., v 2.0 4.5 2.0, green)
        b.Box (v 0. 0. 29., v 4.5 2.5 1.5, green)
        shield b (v 0. 2. -24.) (Vec3.unitX * 3.5) (Vec3.unitY * 3.5) (-Vec3.unitZ))

    let convoyBargeMesh = mesh (fun b ->
        let hull z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        AetherTrafficMeshes.shell b
            [| hull -56. 8. -10. 2.; hull -44. 18. -12. 4.; hull 44. 18. -12. 4.; hull 56. 14. -10. 4. |]
            shellStone chalk klinkerDark seamDark
        for row in [ -32.; -10.; 12.; 34. ] do
            for s in sides do
                corrugatedBox b (v (s * 9.) 10. row) 7.2 6.0 9.2
                    (if int (abs row) % 2 = 0 then beatenGold else chalk) keelSteel slateDark
        b.Box (v 0. 12. 48., v 12. 6. 6., chalk)
        b.Box (v 0. 14. 54.4, v 8.2 2.6 0.5, lit)
        b.Box (v 0. 4. 56.8, v 4. 3. 1.2, green))

    let dunklesLotMesh = mesh (fun b ->
        CivilStations.tower b 0. 0. [| -24., 3.5; -8., 11.; 8., 10.; 24., 3. |] seamDark
        for r, rot in [ 14., 0.; 18., Math.PI * 0.35 ] do
            for k in 0 .. 15 do
                let a0 = float k * tau / 16.0
                let a1 = float (k + 1) * tau / 16.0
                let p a = v (cos a * r) (sin a * r * cos rot) (sin a * r * sin rot)
                beam b (p a0) (p a1) 0.95 goldMetal
        b.Box (v 0. 22. 0., v 4.5 5.5 4.5, violet)
        b.Box (v 0. 0. 0., v 11. 2.0 11., violet))

    let clockHandMesh = mesh (fun b ->
        b.Box (v 0. 9.5 0., v 1.1 10.5 0.9, seamDark)
        b.Box (v 0. 16.5 0.2, v 2.0 2.0 1.2, goldMetal)
        b.Box (v 0. 20.5 0.2, v 1.0 2.2 1.0, redGlow)
        CivilStations.cylinder b 0. 0. -1.2 1.2 2.2 paleGold)
