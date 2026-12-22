namespace SpaceEngine

open System

/// Interaktive Türme, Gräften-Höfe, Kanalbauwerke, Außenfelder & dynamische Meshes
/// für Münsterwall (Sektor 10) — konstruktiv aus einem Guss im Sandstein-/Glas-Stil.
[<RequireQualifiedAccess>]
module MuensterwallSites =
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

    let private sandstone = MuensterwallHabitats.sandstone
    let private sandstoneDark = MuensterwallHabitats.sandstoneDark
    let private limestone = MuensterwallHabitats.limestone
    let private chalkWarm = MuensterwallHabitats.chalkWarm
    let private slateRoof = MuensterwallHabitats.slateRoof
    let private workStone = MuensterwallHabitats.workStone
    let private basaltWet = MuensterwallHabitats.basaltWet
    let private mossGreen = MuensterwallHabitats.mossGreen
    let private agedBrass = MuensterwallHabitats.agedBrass
    let private copperInductor = MuensterwallHabitats.copperInductor
    let private keelSteel = MuensterwallHabitats.keelSteel
    let private trussSteel = MuensterwallHabitats.trussSteel
    let private brassMetal = MuensterwallHabitats.brassMetal
    let private greenhouseGlass = MuensterwallHabitats.greenhouseGlass
    let private waterMirror = MuensterwallHabitats.waterMirror
    let private clearPane = MuensterwallHabitats.clearPane
    let private warmGlass = MuensterwallHabitats.warmGlass
    let private seamDark = MuensterwallHabitats.seamDark
    let private warmLantern = MuensterwallHabitats.warmLantern
    let private softIvory = MuensterwallHabitats.softIvory
    let private cyanBeacon = MuensterwallHabitats.cyanBeacon
    let private greenGlide = MuensterwallHabitats.greenGlide
    let private amberWork = MuensterwallHabitats.amberWork
    let private redAlert = MuensterwallHabitats.redAlert

    let private orbitalKeel = MuensterwallHabitats.orbitalKeel
    let private hullKeel = MuensterwallHabitats.hullKeel
    let private pressurizedBridge = MuensterwallHabitats.pressurizedBridge
    let private facadeWindows = MuensterwallHabitats.facadeWindows
    let private steppedLoggia = MuensterwallHabitats.steppedLoggia
    let private archOpening = MuensterwallHabitats.archOpening
    let private circularClockBezel = MuensterwallHabitats.circularClockBezel
    let private glassDome = MuensterwallHabitats.glassDome
    let private latticeTruss = MuensterwallHabitats.latticeTruss

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name = name; Role = role; Position = position; Rotation = Quat.identity
          Radius = radius; Parts = parts; Lamps = lamps }

    // -------------------------------------------------------------------------
    // 1. Stiftsturm »Uhrwerk« (540 m Doppelturm, offener Glockenbogen & Kiel)
    // -------------------------------------------------------------------------
    let private uhrwerkMesh = mesh (fun b ->
        orbitalKeel b 0. 0. -240. 68. 92.
        b.Box (v 0. -228. 0., v 96. 14. 72., limestone)
        b.Box (v 0. -188. 0., v 84. 32. 56., sandstone)
        // Zweiturm-Westwerk (St.-Paulus-Dom-Anklang: wuchtig, klar, flache Hauben)
        for s in sides do
            let tx = s * 56.
            b.Box (v tx -22. 0., v 30. 180. 32., sandstone)
            for y in [ -148.; -26.; 62.; 156. ] do
                b.Box (v tx y 0., v 32. 2.4 34., chalkWarm)
                b.Box (v tx (y-3.) 0., v 32. 0.9 34., agedBrass)
            // Durchbrochene Glockenstube über dem massiven Westwerk.
            for face in sides do
                for j in -1 .. 1 do
                    b.Box (v (tx+float j*26.) 184. (face*27.), v 2.6 27. 2.6, chalkWarm)
                for dx in [-13.; 13.] do
                    MuensterwallHabitats.archRib b (v (tx+dx) 191. (face*27.)) (v 13. 0. 0.) 15. 2.2 8 chalkWarm
            CivilStations.tower b tx 0. [| 169.,17.; 175.,13.; 194.,9.; 202.,4. |] brassMetal
            b.Box (v tx 205. 0., v 3. 6. 3., keelSteel)
            b.Box (v tx 211. 0., v 32. 4. 34., slateRoof)
            CivilStations.tower b tx 0. [| 215.,31.; 232.,19.; 236.,10. |] copperInductor
            b.Box (v tx 240. 0., v 4. 5. 4., agedBrass)
            b.Box (v tx 246. 0., v 3.0 3.0 3.0, warmLantern)
            for face in sides do
                facadeWindows b (v tx -120. (face * 32.5)) (v 0. 0. face) 46. 6.0 14 5 (if s < 0. then 5 else 11) chalkWarm true
                for dx in [-26.; 26.] do
                    b.Box (v (tx+dx) 4. (face*33.), v 2.4 152. 2.6, chalkWarm)
                for i in -1 .. 1 do
                    let px = tx + float i * 15.
                    MuensterwallHabitats.lancet b (v px -14. (face*32.)) face 5.8 63. clearPane
                    MuensterwallHabitats.lancet b (v px 73. (face*32.)) face 5.8 74. warmGlass
        // Zentrales Glockenschiff hoch oben + unterer Pendelbogen offen für Sync-Flug!
        b.Box (v 0. 98. 0., v 32. 24. 26., sandstoneDark)
        b.Box (v 0. 128. 0., v 36. 8. 28., slateRoof)
        // Großer Messing-Pendelbogen (Zifferblatt-Sockel)
        for face in sides do
            circularClockBezel b (v 0. 102. (face * 27.5)) (v 0. 0. face) 20. brassMetal warmLantern seamDark
            MuensterwallHabitats.archRib b (v 0. 53. (face*27.)) (v 27. 0. 0.) 23. 3. 12 chalkWarm
        // Radiale Versorgungsarme & Brücken
        for s in sides do
            pressurizedBridge b (v (s * 84.) -170. 0.) (v (s * 124.) -170. 0.) 4.0)

    let uhrwerk =
        site "Stiftsturm »Uhrwerk«" "Taktgeber · 210-s-Astrolabium & Geläut"
            MuensterwallLayout.uhrwerk 340.
            [| part uhrwerkMesh once [| box -56. -18. 0. 30. 182. 32.; box 56. -18. 0. 30. 182. 32. |] |]
            [| v -56. 246. 0.; v 56. 246. 0.; v 0. 102. 32.; v 0. 102. -32. |]

    // -------------------------------------------------------------------------
    // 2. Wachturm »Türmer« (460 m schlanker Sandstein-Turm & 3 Mahn-Körbe)
    // -------------------------------------------------------------------------
    let private tuermerMesh = mesh (fun b ->
        orbitalKeel b 0. 0. -210. 52. 62.
        CivilStations.tower b 0. 0. [| -210., 60.; -145., 46.; -90., 30.; 90., 26.; 130., 32. |] sandstone
        CivilStations.tower b 0. 0. [| 130., 34.; 142., 34. |] chalkWarm
        // Offene gotische Laterne
        for i in 0 .. 7 do
            let a = tau * float i / 8.
            beam b (v (cos a * 22.) 142. (sin a * 22.)) (v (cos a * 20.) 202. (sin a * 20.)) 2.4 chalkWarm
        CivilStations.tower b 0. 0. [| 200., 24.; 222., 14.; 248., 5. |] agedBrass
        b.Box (v 0. 252. 0., v 4.5 5.5 4.5, amberWork)
        // Drei dunkle historische Mahn-Körbe am Schaft (schlicht, ernst)
        for i in 0 .. 2 do
            let kx, kz = (float (i - 1) * 18.), 31.
            beam b (v kx 105. 24.) (v kx 105. kz) 1.0 keelSteel
            b.Box (v kx 98. kz, v 3.5 5.5 3.5, workStone)
        for i in 0 .. 3 do
            let a = float i * Math.PI * 0.5
            let n = v (sin a) 0. (cos a)
            facadeWindows b (n * 27. + v 0. -72. 0.) n 30. 6.5 14 4 (i * 7 + 3) chalkWarm false)

    let tuermer =
        site "Wachturm »Türmer«" "Wetterwache · Türmer-Horn & Front-Peilung"
            MuensterwallLayout.tuermer 290.
            [| part tuermerMesh once [| box 0. -30. 0. 32. 175. 32. |] |]
            [| v 0. 252. 0.; v 0. 158. 28.; v 0. 158. -28. |]

    // -------------------------------------------------------------------------
    // 3. Observatorium »Kuppelsaal« (Hochlage über der Nebelschicht)
    // -------------------------------------------------------------------------
    let private sternwarteStone = mesh (fun b ->
        orbitalKeel b 0. 0. -42. 46. 64.
        CivilStations.cylinder b 0. 0. -42. -6. 66. sandstone
        CivilStations.cylinder b 0. 0. -6. 4. 70. chalkWarm
        CivilStations.cylinder b 0. 0. 4. 16. 52. limestone
        // Auskragender Fernrohr-Ausleger
        beam b (v 0. 24. 0.) (v 0. 48. 68.) 4.2 brassMetal
        b.Box (v 0. 48. 72., v 6.5 6.5 8.5, chalkWarm)
        b.Box (v 0. 48. 82., v 4. 4. 2.0, cyanBeacon)
        for s in sides do
            b.Box (v (s * 48.) -24. 0., v 16. 18. 16., sandstoneDark)
            b.Box (v (s * 48.) -4. 0., v 18. 4. 18., slateRoof))

    let private sternwarteGlass = mesh (fun b ->
        glassDome b 0. 14. 0. 50. 6 16 trussSteel clearPane)

    let sternwarte =
        site "Observatorium »Kuppelsaal«" "Hochlage · Optische Parallaxen-Scans"
            MuensterwallLayout.sternwarte 130.
            [| part sternwarteStone once [| box 0. -8. 0. 66. 34. 66. |]
               { part sternwarteGlass once [||] with Glazed = true } |]
            [| v 0. 66. 0.; v 0. 48. 82. |]

    // -------------------------------------------------------------------------
    // 4. Stiftsbrücke »Überwasser« (Flacher Turm & 3 Aquädukt-Bögen)
    // -------------------------------------------------------------------------
    let private ueberwasserMesh = mesh (fun b ->
        hullKeel b 0. 0. -66. 32. 220. 44.
        // Flacher, schwerer Sandstein-Turm am Westende
        b.Box (v -195. 8. 0., v 34. 72. 34., sandstone)
        b.Box (v -195. 82. 0., v 38. 6. 38., slateRoof)
        facadeWindows b (v -195. -40. 34.5) Vec3.unitZ 48. 5.5 14 5 19 chalkWarm true
        // 4 massive Aquädukt-Pfeiler -> 3 weite durchfliegbare Bögen!
        for i in 0 .. 3 do
            let x = -172. + float i * 115.
            b.Box (v x -2. 0., v 12. 62. 26., sandstone)
            b.Box (v x -62. 0., v 18. 8. 32., workStone)
        // Oberer Wasser-Trog über allen 3 Bögen
        b.Box (v 0. 66. 0., v 215. 10. 28., chalkWarm)
        b.Box (v 0. 77. 0., v 210. 3. 22., waterMirror)
        for i in 0 .. 2 do
            let bx = float (i - 1) * 115.
            for face in sides do
                MuensterwallHabitats.archRib b (v bx 28. (face*26.)) (v 47. 0. 0.) 30. 3.8 14 chalkWarm
                MuensterwallHabitats.archRib b (v bx 28. (face*30.)) (v 47. 0. 0.) 30. 1. 14 agedBrass
            b.Box (v bx 54. 0., v 14. 2.2 28., amberWork))

    let ueberwasser =
        site "Stiftsbrücke »Überwasser«" "Aquädukt · 3-Bogen-Präzisionsflug"
            MuensterwallLayout.ueberwasser 265.
            [| part ueberwasserMesh once [| box -195. 8. 0. 36. 74. 36.; box 0. 66. 0. 215. 12. 28. |] |]
            [| v -115. 54. 0.; v 0. 54. 0.; v 115. 54. 0.; v -195. 88. 0. |]

    // -------------------------------------------------------------------------
    // 5. Bastion »Zwinger« (dunkler halbrunder Rundturm & 5 Namenstafeln)
    // -------------------------------------------------------------------------
    let private zwingerMesh = mesh (fun b ->
        orbitalKeel b 0. 0. -58. 52. 86.
        // Schwere, ernste dunkle Rundmauer (ohne Prunk, ohne Gold)
        CivilStations.cylinder b 0. 0. -58. -46. 112. basaltWet
        CivilStations.tower b 0. 0. [| -46., 66.; 22., 66.; 34., 68. |] workStone
        CivilStations.cylinder b 0. 0. 34. 44. 64. slateRoof
        for i in 0 .. 11 do
            let a = tau * float i / 12.
            let x, z = cos a * 68., sin a * 68.
            b.Box (v x -4. z, v 3.0 34. 3.0, basaltWet)
        // 5 schlichte dunkle Namenstafeln auf dem Außenkranz
        for i in 0 .. 4 do
            let a = float i * (2. * Math.PI / 5.) + 0.25
            let sx, sz = cos a * 98., sin a * 98.
            b.Box (v sx -34. sz, v 5.5 14. 2.2, workStone)
            b.Box (v sx -20. sz, v 2.6 2.6 2.6, softIvory))

    let zwinger =
        site "Bastion »Zwinger«" "Mahnmal · Schweigefahrt & 5 Tafeln"
            MuensterwallLayout.zwinger 145.
            [| part zwingerMesh once [| box 0. -10. 0. 68. 46. 68. |] |]
            [| v 0. 48. 0.; v 98. -18. 0.; v -98. -18. 0. |]

    // -------------------------------------------------------------------------
    // 6. Pulverturm »Buddenturm« (ältestes Ringwall-Tor · Geprüftes Geleit)
    // -------------------------------------------------------------------------
    let private buddenMesh = mesh (fun b ->
        orbitalKeel b 0. 0. -48. 44. 62.
        CivilStations.cylinder b 0. 0. -48. -38. 78. limestone
        CivilStations.tower b 0. 0. [| -38., 44.; 34., 42.; 44., 46. |] sandstone
        CivilStations.tower b 0. 0. [| 44., 46.; 86., 18.; 106., 4. |] slateRoof
        b.Box (v 0. 110. 0., v 3.5 4.5 3.5, greenGlide)
        // Schlichter Prüf-Kreis (Tore/Lampen) vor dem Turm
        for i in 0 .. 7 do
            let a = tau * float i / 8.
            beam b (v (cos a * 62.) -36. (sin a * 62.)) (v (cos a * 62.) -18. (sin a * 62.)) 1.6 agedBrass
            b.Box (v (cos a * 62.) -16. (sin a * 62.), v 2.2 2.2 2.2, cyanBeacon))

    let budden =
        site "Pulverturm »Buddenturm«" "Prüfturm · Geprüftes Geleit"
            MuensterwallLayout.budden 125.
            [| part buddenMesh once [| box 0. 0. 0. 44. 44. 44. |] |]
            [| v 0. 110. 0.; v 62. -16. 0.; v -62. -16. 0. |]

    // -------------------------------------------------------------------------
    // 7. Kanalbogen »Schleusentreppe« (900 m schauerfreies Schwerlast-Gewölbe)
    // -------------------------------------------------------------------------
    let private schleusenkanalMesh = mesh (fun b ->
        hullKeel b 0. 0. -58. 34. 455. 82.
        b.Box (v 0. -54. 0., v 460. 5. 84., workStone)
        b.Box (v 0. 58. 0., v 460. 6. 82., slateRoof)
        // Rippenbögen entlang des 900-m-Gewölbes (Flugkanal |y| <= 48, |z| <= 62 frei)
        for i in -7 .. 7 do
            let x = float i * 60.
            for s in sides do
                beam b (v x -52. (s * 74.)) (v x 56. (s * 74.)) 4.5 sandstone
                b.Box (v x -30. (s * 68.), v 2.5 1.8 1.5, cyanBeacon)
            b.Box (v x 50. 0., v 4.5 3.5 76., chalkWarm)
            b.Box (v x 48. 0., v 2.0 1.4 20., greenGlide)
        for s in sides do
            b.Box (v 0. 2. (s * 80.), v 458. 52. 8., sandstoneDark))

    let schleusenkanal =
        site "Kanalbogen »Schleusentreppe«" "Schwerlast-Kanal · Regenschutz & Treidel-Schub"
            MuensterwallLayout.schleusenkanal 495.
            [| part schleusenkanalMesh once
                   [| box 0. -58. 0. 460. 10. 84.
                      box 0. 60. 0. 460. 8. 84.
                      box 0. 2. -82. 458. 52. 10.
                      box 0. 2. 82. 458. 52. 10. |] |]
            [| v -440. 44. 0.; v 0. 44. 0.; v 440. 44. 0. |]

    // -------------------------------------------------------------------------
    // 8. Filterfeld »Rieselfelder« (1,8 km Raster aus 6 Sammelbecken)
    // -------------------------------------------------------------------------
    let private rieselBasinStone = mesh (fun b ->
        hullKeel b 0. 0. -18. 20. 152. 96.
        b.Box (v 0. -12. 0., v 156. 8. 98., basaltWet)
        for s in sides do
            b.Box (v 0. 0. (s * 92.), v 156. 6. 8., limestone)
            b.Box (v (s * 148.) 0. 0., v 8. 6. 96., limestone)
        // Nebel-Pylonen & Arbeitslichter
        for sx in sides do
            for sz in sides do
                beam b (v (sx * 146.) 4. (sz * 90.)) (v (sx * 146.) 58. (sz * 90.)) 2.4 keelSteel
                b.Box (v (sx * 146.) 60. (sz * 90.), v 3.5 3.5 3.5, amberWork)
        // Schilf-/Algenkassetten
        for i in -2 .. 2 do
            b.Box (v (float i * 52.) -4. 0., v 18. 2. 46., mossGreen))

    let private rieselBasinWater = mesh (fun b ->
        b.Box (v 0. -4.5 0., v 140. 1.5 82., waterMirror))

    let private rieselCopies =
        [| for i in 0 .. 5 ->
               let p = MuensterwallLayout.rieselfeldBasin i - MuensterwallLayout.rieselfelder
               frame p 0. |]

    let rieselfelder =
        site "Filterfeld »Rieselfelder«" "Gefahrenzone · Höchster OXY/MED-Ertrag"
            MuensterwallLayout.rieselfelder 780.
            [| part rieselBasinStone rieselCopies [||]
               { part rieselBasinWater rieselCopies [||] with Glazed = true } |]
            [| v -380. 60. -240.; v 0. 60. -240.; v 380. 60. -240.
               v -380. 60. 240.; v 0. 60. 240.; v 380. 60. 240. |]

    // -------------------------------------------------------------------------
    // 9. Kalkbruch »Baumberg« (gestufte helle Terrassen & Arbeitsgerüste)
    // -------------------------------------------------------------------------
    let private baumbergMesh = mesh (fun b ->
        hullKeel b 0. 0. -58. 38. 135. 105.
        for tier in 0 .. 3 do
            let s = 1.0 - float tier * 0.18
            let y = -48. + float tier * 24.
            b.Box (v 0. y 0., v (130. * s) 12. (100. * s), if tier % 2 = 0 then limestone else chalkWarm)
        // Arbeits-Ausleger & Förderturm
        latticeTruss b (v 0. 34. 0.) (v 0. 122. 0.) 7. 7. 8 1.2 keelSteel trussSteel
        latticeTruss b (v -18. 98. 0.) (v 108. 98. 0.) 5. 5. 7 1.0 trussSteel keelSteel
        b.Box (v 0. 126. 0., v 5.5 5.5 5.5, amberWork)
        for sx in sides do
            b.Box (v (sx * 88.) -28. 76., v 14. 16. 16., workStone)
            b.Box (v (sx * 88.) -8. 76., v 4. 4. 4., amberWork))

    let baumberg =
        site "Kalkbruch »Baumberg«" "Abbaufeld · KRY & TIT in Bruch-Terrassen"
            MuensterwallLayout.baumberg 215.
            [| part baumbergMesh once [| box 0. -18. 0. 132. 40. 102. |] |]
            [| v 0. 126. 0.; v -88. -6. 76.; v 88. -6. 76. |]

    // -------------------------------------------------------------------------
    // 10. Gräften-Hof »Haus Hülshoff« (quadratische Wasserburg + Doppelgräfte)
    // -------------------------------------------------------------------------
    let private huelshoffStone = mesh (fun b ->
        orbitalKeel b 0. 0. -52. 52. 130.
        // Äußerer Gräften-Ringgraben-Sockel
        for s in sides do
            b.Box (v 0. -28. (s * 118.), v 128. 14. 12., workStone)
            b.Box (v (s * 118.) -28. 0., v 12. 14. 128., workStone)
        // Quadratisches Haupthaus aus hellem Sandstein & Schieferdach
        b.Box (v 0. 0. 0., v 56. 34. 48., sandstone)
        b.Box (v 0. 40. 0., v 60. 8. 52., slateRoof)
        for sx in sides do
            b.Box (v (sx * 48.) 16. 44., v 14. 44. 14., chalkWarm)
            b.Box (v (sx * 48.) 64. 44., v 16. 10. 16., slateRoof)
        facadeWindows b (v 0. -18. 48.6) Vec3.unitZ 78. 5.0 7 9 31 chalkWarm true
        // Zugbrücken-Schneise (nach +Z)
        b.Box (v 0. -18. 92., v 18. 2.5 34., agedBrass)
        b.Box (v 0. -14. 124., v 6. 6. 4., warmLantern))

    let private huelshoffWater = mesh (fun b ->
        for s in sides do
            b.Box (v 0. -20. (s * 86.), v 106. 2. 22., waterMirror)
            b.Box (v (s * 86.) -20. 0., v 22. 2. 64., waterMirror))

    let graefteNord =
        site "Gräften-Hof »Haus Hülshoff«" "Wasserburg · Doppelgräfte & Zugbrücke"
            MuensterwallLayout.graefteNord 195.
            [| part huelshoffStone once [| box 0. 2. 0. 60. 40. 52. |]
               { part huelshoffWater once [||] with Glazed = true } |]
            [| v 0. -12. 124.; v -48. 72. 44.; v 48. 72. 44. |]

    // -------------------------------------------------------------------------
    // 11. Gräften-Feste »Haus Vischering« (runde Wehr-Wasserburg + Warnring)
    // -------------------------------------------------------------------------
    let private vischeringStone = mesh (fun b ->
        orbitalKeel b 0. 0. -56. 56. 125.
        // Runder Außenring + dunkle Gräfte
        CivilStations.cylinder b 0. 0. -44. -20. 118. basaltWet
        CivilStations.tower b 0. 0. [| -24., 62.; 32., 58.; 44., 62. |] sandstoneDark
        CivilStations.tower b 0. 0. [| 44., 62.; 64., 26.; 76., 10. |] slateRoof
        // Schießscharten-Galerie & Unterbogen-Luke (+Z)
        for i in 0 .. 11 do
            let a = tau * float i / 12.
            b.Box (v (cos a * 61.) 18. (sin a * 61.), v 3.5 3.5 3.5, redAlert)
        archOpening b (v 0. -24. 62.2) Vec3.unitZ 14. 16. 12. 6. 8 workStone redAlert seamDark)

    let private vischeringWater = mesh (fun b ->
        CivilStations.cylinder b 0. 0. -22. -18. 108. waterMirror)

    let graefteOst =
        site "Gräften-Feste »Haus Vischering«" "Wehr-Wasserburg · 28-s-Unterbogen-Luke"
            MuensterwallLayout.graefteOst 185.
            [| part vischeringStone once [| box 0. 4. 0. 62. 46. 62. |]
               { part vischeringWater once [||] with Glazed = true } |]
            [| v 0. 80. 0.; v 0. -4. 70.; v 62. 18. 0.; v -62. 18. 0. |]

    // -------------------------------------------------------------------------
    // 12. Kloster-Stift »Nottuln« (Kreuzgang-Hof & kostenlose Notflickung)
    // -------------------------------------------------------------------------
    let private nottulnStone = mesh (fun b ->
        hullKeel b 0. 0. -42. 34. 112. 112.
        b.Box (v 0. -34. 0., v 114. 6. 114., limestone)
        // Quadratischer Kreuzgang (Mitte frei für ruhige Notflickung)
        for s in sides do
            b.Box (v 0. -4. (s * 88.), v 104. 26. 18., sandstone)
            b.Box (v 0. 26. (s * 88.), v 108. 5. 22., slateRoof)
            b.Box (v (s * 88.) -4. 0., v 18. 26. 70., sandstone)
            b.Box (v (s * 88.) 26. 0., v 22. 5. 74., slateRoof)
            // Kreuzgang-Arkaden & Fensterreihen entlang aller vier Flügel
            facadeWindows b (v 0. -20. (s * 69.4)) (v 0. 0. (-s)) 128. 4.6 6 10 (if s < 0. then 7 else 13) chalkWarm true
            facadeWindows b (v (s * 69.4) -20. 0.) (v (-s) 0. 0.) 112. 4.6 6 9 (if s < 0. then 3 else 11) chalkWarm true
        // Eckpfeiler mit flachen Schieferhauben & Laternen
        for sx in sides do
            for sz in sides do
                b.Box (v (sx * 92.) 36. (sz * 92.), v 16. 12. 16., chalkWarm)
                b.Box (v (sx * 92.) 50. (sz * 92.), v 18. 4. 18., slateRoof)
                b.Box (v (sx * 92.) 56. (sz * 92.), v 2.8 3.2 2.8, warmLantern)
        // Schlichter Brunnen-Sockel im Kreuzgang
        CivilStations.cylinder b 0. 0. -28. -16. 18. chalkWarm
        CivilStations.cylinder b 0. 0. -16. -12. 10. agedBrass
        b.Box (v 0. -8. 0., v 4.5 4.5 4.5, greenGlide))

    let graefteSued =
        site "Kloster-Stift »Nottuln«" "Kreuzgang · Außenraum-Notflickung (+6 HP/s)"
            MuensterwallLayout.graefteSued 175.
            [| part nottulnStone once [| box 0. -4. -88. 104. 26. 18.; box 0. -4. 88. 104. 26. 18. |] |]
            [| v 0. -10. 0.; v -88. 34. -88.; v 88. 34. 88. |]

    // -------------------------------------------------------------------------
    // 13. Freifeld »Schlossplatz« (zollfreie Wander-Händlerlose)
    // -------------------------------------------------------------------------
    let private sendfeldMesh = mesh (fun b ->
        hullKeel b 0. 0. -30. 30. 185. 145.
        b.Box (v 0. -22. 0., v 188. 8. 148., limestone)
        b.Box (v 0. -13. 0., v 170. 2.5 128., chalkWarm)
        // 6 klappbare Markt-Pavillons
        for i in 0 .. 5 do
            let x = float ((i % 3) - 1) * 95.
            let z = float ((i / 3) * 2 - 1) * 65.
            for sx in sides do
                beam b (v (x + sx * 22.) -11. (z - 16.)) (v (x + sx * 22.) 16. (z - 16.)) 1.4 agedBrass
                beam b (v (x + sx * 22.) -11. (z + 16.)) (v (x + sx * 22.) 16. (z + 16.)) 1.4 agedBrass
            b.Box (v x 18. z, v 26. 2.8 20., if i % 2 = 0 then mossGreen else sandstone)
            b.Box (v x 12. z, v 3.0 2.0 3.0, amberWork))

    let sendfeld =
        site "Freifeld »Schlossplatz«" "Marktplatz · Zollfreie Wechsel-Lose"
            MuensterwallLayout.sendfeld 255.
            [| part sendfeldMesh once [| box 0. -22. 0. 188. 10. 148. |] |]
            [| v -95. 14. -65.; v 0. 14. -65.; v 95. 14. -65.
               v -95. 14. 65.; v 0. 14. 65.; v 95. 14. 65. |]

    // -------------------------------------------------------------------------
    // 14. Horch- & Pegelreihe »Wetterscheide« (3 verbundene Mess-Masten)
    // -------------------------------------------------------------------------
    let private wetterbojeMesh = mesh (fun b ->
        // Verbindender Fachwerk-Längsträger unter allen 3 Ringen
        latticeTruss b (v -170. -58. 78.) (v 170. -10. -78.) 5. 5. 10 1.0 keelSteel trussSteel
        for i in 0 .. 2 do
            let x = float (i - 1) * 145.
            let y = float (i - 1) * 24.
            let z = float (i - 1) * -65.
            beam b (v x (y - 68.) z) (v x (y - 26.) z) 3.4 sandstoneDark
            // Offener türkiser Pegelring (Mitte 26 m frei für Aufzugs-Durchflug!)
            for k in 0 .. 11 do
                let a0 = tau * float k / 12.
                let a1 = tau * float (k + 1) / 12.
                let p a = v (x + cos a * 28.) (y + sin a * 28.) z
                beam b (p a0) (p a1) 2.1 (if k % 3 = 0 then cyanBeacon else chalkWarm)
            b.Box (v x (y + 34.) z, v 3.5 3.5 3.5, softIvory))

    let wetterboje =
        site "Horch- & Pegelreihe »Wetterscheide«" "Messreihe · Ausreißer-Vorhersage"
            MuensterwallLayout.wetterboje 245.
            [| part wetterbojeMesh once [||] |]
            [| v -145. 10. 65.; v 0. 34. 0.; v 145. 58. -65. |]

    // -------------------------------------------------------------------------
    // 15. Versiegeltes Tor »Westfalen-Trasse« (1,0 km Sandstein-Monument)
    // -------------------------------------------------------------------------
    let private westfalenTrasseMesh = mesh (fun b ->
        let rOuter = 440.
        let rInner = 396.
        for i in 0 .. 23 do
            let a0 = tau * float i / 24.
            let a1 = tau * float (i + 1) / 24.
            let mid a r = v (cos a * r) (sin a * r) 0.
            let midZ a r z = v (cos a * r) (sin a * r) z
            beam b (mid a0 rOuter) (mid a1 rOuter) 18. (if i % 3 = 0 then chalkWarm else sandstone)
            beam b (mid a0 rInner) (mid a1 rInner) 10. workStone
            // Flanken-Ringe und Querverstrebungen für monumentale Tiefe
            for sz in sides do
                beam b (midZ a0 (rOuter + 8.) (sz * 22.)) (midZ a1 (rOuter + 8.) (sz * 22.)) 8. sandstoneDark
                beam b (mid a0 rInner) (midZ a0 rOuter (sz * 22.)) 4.5 agedBrass
            if i % 2 = 0 then
                beam b (mid a0 (rOuter + 18.)) (mid a0 (rOuter + 58.)) 10. (if i % 4 = 0 then agedBrass else chalkWarm)
                b.Box (mid a0 (rOuter + 62.), v 14. 14. 18., slateRoof)
        // Drei monumentale Sperrriegel (dauerhaft versiegelt) + Mittel-Siegel
        for dy in [ -140.; 0.; 140. ] do
            beam b (v -395. dy 0.) (v 395. dy 0.) 14. workStone
            beam b (v -385. dy 16.) (v 385. dy 16.) 4.0 sandstoneDark
            for sx in [ -260.; -130.; 0.; 130.; 260. ] do
                b.Box (v sx dy 0., v 16. 20. 22., sandstone)
                b.Box (v sx dy 24., v 6. 8. 4., agedBrass)
        CivilStations.cylinder b 0. 0. -26. 26. 44. workStone
        b.Box (v 0. 0. 0., v 30. 30. 28., agedBrass)
        b.Box (v 0. 0. 30., v 16. 16. 4., softIvory))

    let westfalenTrasse =
        site "Versiegeltes Tor »Westfalen-Trasse«" "Monument · Künftige Fernroute"
            MuensterwallLayout.westfalenTrasse 520.
            [| part westfalenTrasseMesh once [| box 0. 0. 0. 395. 18. 22. |] |]
            [| v 0. 440. 0.; v 0. -440. 0.; v 440. 0. 0.; v -440. 0. 0. |]

    let all : CivilStations.Site[] =
        [| uhrwerk; tuermer; sternwarte; ueberwasser; zwinger; budden; schleusenkanal
           rieselfelder; baumberg; graefteNord; graefteOst; graefteSued; sendfeld; wetterboje; westfalenTrasse |]

    // =========================================================================
    //  Dynamische Meshes (gerendert in Main.fs)
    // =========================================================================

    /// Rotierende 3D-Astrolabium-Scheibe (180 m Durchmesser) am Stiftsturm »Uhrwerk«.
    let astrolabeMesh = mesh (fun b ->
        for r, w, col in [ 90., 3.2, brassMetal; 68., 2.2, chalkWarm; 42., 1.8, agedBrass ] do
            for i in 0 .. 23 do
                let a0 = tau * float i / 24.
                let a1 = tau * float (i + 1) / 24.
                beam b (v (cos a0 * r) (sin a0 * r) 0.) (v (cos a1 * r) (sin a1 * r) 0.) w col
        for i in 0 .. 47 do
            let a = tau * float i / 48.
            let p r = v (cos a * r) (sin a * r) 0.
            if i%8=0 then beam b (p 12.) (p 88.) 1.8 brassMetal
            if i%4=0 then beam b (p 74.) (p 88.) 1.6 warmLantern
            else beam b (p 83.) (p 88.) 1. agedBrass
        tube b (v 0. 0. -5.) (v 0. 0. 5.) 16. 24 brassMetal
        tube b (v 0. 0. 5.) (v 0. 0. 7.) 11. 24 warmLantern
        // Der einzelne Himmelskörper macht die Drehung über 210 s ablesbar.
        tube b (v 0. 68. -4.) (v 0. 68. 4.) 7. 16 copperInductor
        tube b (v 0. 68. 4.) (v 0. 68. 6.) 4. 16 softIvory)

    /// Wachsender Resonanzring beim Geläut (skaliert in Main.fs per Radius).
    let gelaeutRingMesh = mesh (fun b ->
        let glow = MeshColor.glow 1.0 0.84 0.44 0.45
        for i in 0 .. 31 do
            let a0 = tau * float i / 32.
            let a1 = tau * float (i + 1) / 32.
            beam b (v (cos a0) 0. (sin a0)) (v (cos a1) 0. (sin a1)) 0.016 glow)

    /// Auslaufende Fäden und breitere Dunstschleier. Zwei gekreuzte Flächen
    /// halten sie auch beim seitlichen Durchflug sichtbar, ohne Lichtberechnung.
    let showerCurtainMesh = mesh (fun b ->
        let fade = MeshColor.glow 0. 0. 0. 1.
        let noise k =
            let f = sin (k*78.233 + 13.5) * 43758.5453
            f - floor f
        for i in 0 .. 223 do
            let k = float i * 7.
            let mist = i % 12 = 0
            let x = 1550. * (noise k - 0.5)
            let y = 410. * (noise (k+1.) - 0.5)
            let z = 420. * (noise (k+2.) - 0.5) + 110. * sin (x*0.009)
            let width = if mist then 42. + 80.*noise (k+3.) else 0.35 + 0.85*noise (k+3.)
            let length = if mist then 260. else 22. + 70.*noise (k+4.)
            let light = if mist then 0.054 else 0.28 + 0.56 * noise (k+5.)
            let glow = MeshColor.glow (light*0.54) (light*0.78) light 1.
            let mid = v x y z
            let drift = v (-0.065 * length) length 0.
            for axis in [| Vec3.unitX; Vec3.unitZ |] do
                let edge = axis * width
                for dir in sides do
                    let tip = mid + drift * dir
                    b.TriangleColors (mid, mid+edge, tip, glow, fade, fade)
                    b.TriangleColors (mid, tip, mid-edge, glow, fade, fade)
                    b.TriangleColors (mid, tip, mid+edge, glow, fade, fade)
                    b.TriangleColors (mid, mid-edge, tip, glow, fade, fade))

    /// Schlichter-Korvette »Westfalia« (weiß-sandsteinfarbenes neutrales Leitschiff).
    let westfaliaLeadMesh = mesh (fun b ->
        b.Box (v 0. 0. 0., v 12. 7. 42., chalkWarm)
        b.Box (v 0. 8. -6., v 7. 6. 18., sandstone)
        b.Box (v 0. 15. -10., v 4. 3. 8., agedBrass)
        b.Box (v 0. 0. -44., v 8. 4. 5., greenGlide)
        for s in sides do
            b.Box (v (s * 14.) 0. 14., v 3. 4. 20., workStone)
            b.Box (v (s * 14.) 0. 36., v 2.6 2.6 2.0, softIvory))

    /// Unbewaffnete Begleit-Barkasse der »Westfalia«.
    let westfaliaFerryMesh = mesh (fun b ->
        b.Box (v 0. 0. 0., v 9. 5. 24., sandstone)
        b.Box (v 0. 6. -4., v 6. 4. 10., chalkWarm)
        b.Box (v 0. 10. 0., v 2.2 1.8 4.0, greenGlide))

    /// Autonome Segel-Sonde auf dem Rückhaltebecken »Aasee«.
    let sailProbeMesh = mesh (fun b ->
        b.Box (v 0. -4. 0., v 3.2 2.2 10., workStone)
        beam b (v 0. -2. 0.) (v 0. 26. 0.) 0.65 brassMetal
        b.Box (v 0. 14. 2., v 0.35 12. 6.5, chalkWarm)
        b.Box (v 0. 28. 0., v 1.4 1.4 1.4, amberWork))

    /// Wechselnde zollfreie Händlerbarkasse auf dem Freifeld »Schlossplatz«.
    let fairBargeMesh = mesh (fun b ->
        b.Box (v 0. 0. 0., v 8. 5. 22., mossGreen)
        b.Box (v 0. 6. -4., v 5.5 3.5 9., chalkWarm)
        b.Box (v 0. 10. 6., v 3.0 1.8 3.0, amberWork))

    /// Seltene Archiv-Kapsel bei »Stummes Geläut«.
    let archivePodMesh = mesh (fun b ->
        CivilStations.cylinder b 0. 0. -10. 10. 6.5 brassMetal
        CivilStations.cylinder b 0. 0. -2. 2. 7.8 cyanBeacon
        for i in 0 .. 3 do
            let a = float i * Math.PI * 0.5
            beam b (v (cos a * 6.) 0. (sin a * 6.)) (v (cos a * 18.) 0. (sin a * 18.)) 0.9 chalkWarm)
