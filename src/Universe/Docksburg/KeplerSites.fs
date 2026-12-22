namespace SpaceEngine

open System

/// Alle großen Wahrzeichen, Außenbereiche, neuartigen Sonder-POIs und
/// beweglichen 3D-Wunder-Meshes von Docksburg (Sektor 3).
[<RequireQualifiedAccess>]
module KeplerSites =
    let private v x y z = Vec3(x, y, z)
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private sides = [| -1.; 1. |]

    let private steel = MeshColor.metal 0.25 0.31 0.38
    let private dark = MeshColor.metal 0.075 0.095 0.135
    let private ivory = MeshColor.rgb 0.80 0.79 0.74
    let private ice = MeshColor.rgb 0.50 0.74 0.92
    let private iceGlass = MeshColor.glass 0.44 0.82 1.0 0.38
    let private holoBlue = MeshColor.glass 0.18 0.74 1.0 0.44
    let private brass = MeshColor.metal 0.70 0.50 0.19
    let private rust = MeshColor.metal 0.50 0.20 0.09
    let private cyan = MeshColor.glow 0.08 0.90 1.0 0.94
    let private amber = MeshColor.glow 1.0 0.55 0.10 0.94
    let private red = MeshColor.glow 1.0 0.08 0.05 0.92
    let private green = MeshColor.glow 0.22 0.98 0.58 0.92
    let private white = MeshColor.glow 0.88 0.96 1.0 0.94

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name = name; Role = role; Position = position; Rotation = Quat.identity
          Radius = radius; Parts = parts; Lamps = lamps }

    // 1. Der Null-Bogen (420 m Kalibrierportal auf der Null-Achse)
    let private ringBody segments radius thickness color = mesh (fun b ->
        for i in 0..segments - 1 do
            let a0 = float i * 2. * Math.PI / float segments
            let a1 = float (i + 1) * 2. * Math.PI / float segments
            let p a r = v (cos a * r) (sin a * r) 0.
            beam b (p a0 radius) (p a1 radius) thickness color
            if i % 2 = 0 then
                beam b (p a0 (radius - thickness * 1.4)) (p a0 (radius + thickness * 2.3)) 2.6 brass
                b.Box(p a0 (radius - thickness * 1.8), v 3.8 3.8 6.5, cyan))

    let nullBogen =
        let arch = ringBody 24 210. 10. ivory
        site "Der Null-Bogen" "Mittig durchfliegen · Scan 0 % & +12 s Immunität"
            KeplerLayout.nullBogen 235.
            [| part arch CivilStations.once
                   [| for i in 0..11 do
                          let a = float i * Math.PI / 6.
                          yield CivilStations.OrientedBlock(v (cos a * 210.) (sin a * 210.) 0., v 52. 11. 12., Quat.fromAxisAngle Vec3.unitZ (a + Math.PI * 0.5)) |] |]
            [| for i in 0..3 ->
                   let a = float i * Math.PI * 0.5
                   v (cos a * 210.) (sin a * 210.) 10. |]

    // 2. Teststand 09 (Triebwerks-Prüfbank am Ausgang des Spaltenfelds)
    let private teststandBody = mesh (fun b ->
        for s in sides do
            for t in sides do
                b.Box(v (s * 74.) (t * 62.) 0., v 10. 10. 112., steel)
                b.Box(v (s * 74.) (t * 62.) 112., v 12. 12. 4., brass)
            b.Box(v (s * 88.) 0. 0., v 6. 54. 95., rust)
        b.Box(v 0. 0. -95., v 82. 70. 16., dark)
        tube b (v 0. 0. -88.) (v 0. 0. 52.) 38. 20 steel
        tube b (v 0. 0. 48.) (v 0. 0. 98.) 46. 20 brass
        tube b (v 0. 0. 94.) (v 0. 0. 102.) 40. 20 amber
        for k in 0..7 do
            let a = float k * Math.PI / 4.
            beam b (v (cos a * 44.) (sin a * 44.) 45.) (v (cos a * 72.) (sin a * 62.) -80.) 2.4 dark)

    let teststand09 =
        site "Teststand 09" "Alle 28 s Puls-Schubwind (60 m/s) · in der Pause Prüfspule mit G"
            KeplerLayout.teststand09 165.
            [| part teststandBody CivilStations.once
                   [| yield box 0. 0. -95. 82. 70. 16.
                      yield box 0. 0. 0. 42. 42. 86.
                      for s in sides do for t in sides do yield box (s * 74.) (t * 62.) 0. 10. 10. 112. |] |]
            [| v -74. 62. 116.; v 74. 62. 116.; v 0. 0. 106. |]

    // 3. Schrott-Karussell (3-armiges Magnet-Mobile bei Marga)
    let private karussellBody = mesh (fun b ->
        tube b (v 0. -92. 0.) (v 0. 92. 0.) 14. 16 dark
        b.Box(v 0. 0. 0., v 22. 22. 22., brass)
        for i in 0..2 do
            let a = float i * (2. * Math.PI / 3.)
            let tip = v (cos a * 118.) 0. (sin a * 118.)
            beam b Vec3.zero tip 4.4 rust
            b.Box(tip + v 0. 18. 0., v 16. 9. 16., steel)
            b.Box(tip + v 0. -18. 0., v 16. 9. 16., ivory)
            b.Box(tip + v 0. 0. 0., v 4. 18. 4., cyan))

    let karussell =
        site "Schrott-Karussell" "3 s in einem wandernden Magnet-Fangring mitschweben"
            KeplerLayout.karussell 165.
            [| part karussellBody CivilStations.once
                   [| box 0. 0. 0. 22. 92. 22. |] |]
            [| for i in 0..2 ->
                   let a = float i * (2. * Math.PI / 3.)
                   v (cos a * 118.) 28. (sin a * 118.) |]

    // 4. Stille Helling »Wächter 01« (420 m Träger-Skelett mit 6 Startkatapult-Röhren)
    let private carrierBody = mesh (fun b ->
        for s in sides do
            b.Box(v (s * 76.) -18. 0., v 14. 28. 206., dark)
            b.Box(v (s * 76.) 18. 0., v 10. 12. 190., steel)
            for z in [ -160.; -80.; 0.; 80.; 160. ] do
                beam b (v (s * 76.) 24. z) (v (s * 24.) 52. z) 3.2 rust
        for s in sides do
            for z in [ -110.; 0.; 110. ] do
                let c = v (s * 34.) 2. z
                b.Box(c + v 0. 22. 0., v 22. 4. 26., ivory)
                b.Box(c - v 0. 22. 0., v 22. 4. 26., steel)
                b.Box(c + v 0. 0. 26., v 2.4 20. 2.4, if z = 0. then green else amber)
        b.Box(v 0. 58. -168., v 64. 16. 26., ivory)
        b.Box(v 0. 62. -141., v 52. 6. 1.5, iceGlass)
        IndustryMeshes.mast b (v 0. 74. -168.) 42. 2.2)

    let stilleHelling =
        site "Stille Helling »Wächter 01«" "Katapult-Röhren mit 180 m/s Restladung · Flugschreiber in der Mittelbucht"
            KeplerLayout.stilleHelling 245.
            [| part carrierBody CivilStations.once
                   [| for s in sides do yield box (s * 76.) -4. 0. 15. 36. 206.
                      yield box 0. 58. -168. 64. 16. 26. |] |]
            [| v -34. 24. 110.; v 34. 24. 110.; v 0. 118. -168. |]

    // 5. Zählhof »Archiv 412« (4×5×2 = 40 Drohnen im 3D-Gitter)
    let private droneUnit = mesh (fun b ->
        b.Box(Vec3.zero, v 6.5 3.6 10.5, dark)
        b.Box(v 0. 0. 10.8, v 3.0 1.8 1.2, steel)
        for s in sides do
            beam b (v (s * 6.5) 0. -2.) (v (s * 16.) 0. -6.) 1.4 steel
            b.Box(v (s * 16.5) 0. -6., v 2.2 4.8 4.8, ice))

    let zaehlhof =
        let frames = KeplerLayout.droneGridOffsets |> Array.map (fun p -> frame p 0.)
        site "Zählhof »Archiv 412«" "Gefahrenzone · im Kegel ≤3 m/s stillhalten (Inventar!)"
            KeplerLayout.zaehlhof 225.
            [| part droneUnit frames [| box 0. 0. 0. 8. 4.5 11. |] |]
            [| v -93. 96. 45.; v 93. 96. 45.; v 0. 0. 60.; v 0. 0. -60. |]

    // 6. Eis-Drydock »Nullpunkt« (340 m Eis-Kuppel mit eingefrorenem 00-AE-Rettungsschiff)
    let private drydockBody = mesh (fun b ->
        for i in 0..7 do
            let a = float i * Math.PI * 0.25
            for j in 0..4 do
                let e0 = float j * Math.PI * 0.19 - 0.5
                let e1 = float (j + 1) * Math.PI * 0.19 - 0.5
                let p e = v (cos a * cos e * 145.) (sin e * 145.) (sin a * cos e * 145.)
                beam b (p e0) (p e1) 3.4 ice
        let sec z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        b.Loft([| sec -52. 8. -6. 6.; sec -20. 18. -12. 12.; sec 28. 16. -11. 11.; sec 48. 9. -7. 7. |], true, true, ivory)
        for s in sides do
            tube b (v (s * 10.) 0. 38.) (v (s * 10.) 0. 52.) 4.5 10 dark
        b.Box(v 0. 0. 0., v 46. 28. 64., iceGlass))

    let eisDrydock =
        site "Eis-Drydock »Nullpunkt«" "3 Frost-Siegel aufschießen (Phasen-Railgun sofort!) · Laser vereisen"
            KeplerLayout.eisDrydock 190.
            [| part drydockBody CivilStations.once
                   [| box 0. 0. 0. 22. 16. 52. |] |]
            [| v -78. 14. 34.; v 78. 14. 34.; v 0. 86. -24. |]

    // 7. Zentrifuge »Drehstuhl 02« (280 m drehende Stahltrommel)
    let private centrifugeBody = mesh (fun b ->
        for s in sides do
            let z = s * 62.
            for i in 0..15 do
                let a0 = float i * Math.PI / 8.
                let a1 = float (i + 1) * Math.PI / 8.
                beam b (v (cos a0 * 136.) (sin a0 * 136.) z) (v (cos a1 * 136.) (sin a1 * 136.) z) 6.5 steel
                if i % 2 = 0 then
                    beam b (v (cos a0 * 136.) (sin a0 * 136.) -62.) (v (cos a0 * 136.) (sin a0 * 136.) 62.) 4.2 ivory
                    b.Box(v (cos a0 * 138.) (sin a0 * 138.) 0., v 4. 4. 18., amber)
        tube b (v 0. 0. -88.) (v 0. 0. 88.) 12. 12 dark
        b.Box(v 0. 0. 92., v 8. 8. 2., cyan)
        b.Box(v 0. 0. -92., v 8. 8. 2., cyan))

    let drehstuhl =
        site "Zentrifuge »Drehstuhl 02«" "Gegen Coriolis-Drall in die ruhige Mittelachse fliegen"
            KeplerLayout.drehstuhl 185.
            [| part centrifugeBody CivilStations.once
                   [| box 0. 0. 0. 12. 12. 88. |] |]
            [| v 0. 0. 96.; v 0. 0. -96.; v 136. 0. 0.; v -136. 0. 0. |]

    // 8. Schalter 14 — »Stempel & Suppe« (Neon-Warteschlangen-Kiosk)
    let private kioskBody = mesh (fun b ->
        b.Box(v 0. 0. 0., v 32. 22. 24., ivory)
        b.Box(v 0. 28. 0., v 38. 6. 28., brass)
        b.Box(v 0. 6. 25., v 22. 8. 1.2, amber)
        for i in -1..1 do
            b.Box(v (float i * 16.) 42. 25., v 5.5 7. 1.5, if i = 0 then green else cyan)
        for s in sides do
            b.Box(v (s * 42.) -36. 28., v 2.8 2.8 36., cyan)
            beam b (v (s * 32.) -20. 0.) (v (s * 42.) -36. 0.) 1.8 steel
        b.Box(v 0. -38. 28., v 42. 1.8 36., dark))

    let schalter14 =
        site "Schalter 14 — »Stempel & Suppe«" "Ticket-Takt beachten oder in der Abliefer-Pause anfliegen · Pass!"
            KeplerLayout.schalter14 115.
            [| part kioskBody CivilStations.once
                   [| yield box 0. 0. 0. 32. 22. 24.
                      yield box 0. -38. 28. 42. 2. 36. |] |]
            [| v -16. 42. 28.; v 0. 42. 28.; v 16. 42. 28.; v 0. -32. 64. |]

    // 9. Klangkörper »Rissprüfung 06« (4 gebogene Panzerplatten wie Stimmgabeln)
    let private gongPlate = mesh (fun b ->
        b.Box(v 0. 0. 0., v 48. 58. 6., steel)
        b.Box(v 0. 0. 6.5, v 36. 42. 1.2, ice)
        for s in sides do
            b.Box(v (s * 46.) 0. 0., v 4. 58. 9., brass)
        b.Box(v 0. 62. 0., v 12. 4. 8., amber))

    let risspruefung =
        let plates = [| for i in 0..3 -> frame (v ((float i - 1.5) * 116.) 0. 0.) 0. |]
        site "Klangkörper »Rissprüfung 06«" "Alle 4 Platten anschießen · 3 klingen klar, 1 ist hohl/rissig"
            KeplerLayout.risspruefung 260.
            [| part gongPlate plates [| box 0. 0. 0. 48. 58. 7. |] |]
            [| for i in 0..3 -> v ((float i - 1.5) * 116.) 68. 0. |]

    // 10. Laser-Richtbank »Lot & Schnur« (3 Spiegel-Prismen + Kielsensor)
    let private prismBody = mesh (fun b ->
        b.Box(v 0. 0. 0., v 18. 24. 8., brass)
        b.Box(v 0. 0. 9., v 13. 18. 1.5, iceGlass)
        beam b (v 0. -36. 0.) (v 0. -24. 0.) 3.0 dark)

    let private sensorSpine = mesh (fun b ->
        beam b (v -170. -45. 0.) (v 170. -45. 0.) 6.0 steel
        b.Box(v 175. -45. 0., v 14. 26. 18., ivory)
        b.Box(v 160. -45. 0., v 2. 16. 12., cyan))

    let lotUndSchnur =
        let prisms = [| frame (v -140. 18. 0.) 0.25; frame (v 0. 42. 48.) -0.18; frame (v 120. 12. -32.) 0.22 |]
        site "Laser-Richtbank »Lot & Schnur«" "3 Prismen anschießen/antippen bis der Strahl den Kielsensor trifft"
            KeplerLayout.lotUndSchnur 215.
            [| part prismBody prisms [| box 0. 0. 0. 18. 24. 9. |]
               part sensorSpine CivilStations.once [| box 175. -45. 0. 14. 26. 18. |] |]
            [| v -140. 48. 0.; v 0. 72. 48.; v 120. 42. -32.; v 175. -16. 0. |]

    // 11. Projekt »Brückenkopf« (900 m durchfliegbares Hologramm-Kolonieschiff mit
    // zentraler Wirbelsäule, Brücken-Turm und 3 leuchtenden inneren Spant-Ringen!)
    let private holoArk = mesh (fun b ->
        let hullZ = [| -420., 32.; -270., 98.; -110., 128.; 120., 124.; 280., 84.; 390., 40. |]
        for i in 0..hullZ.Length - 2 do
            let z0, r0 = hullZ.[i]
            let z1, r1 = hullZ.[i + 1]
            for k in 0..11 do
                let a = float k * Math.PI / 6.
                beam b (v (cos a * r0) (sin a * r0) z0) (v (cos a * r1) (sin a * r1) z1) 1.9 holoBlue
        // Zentrale Wirbelsäule + Brücken-Turm-Kontur
        beam b (v 0. 0. -420.) (v 0. 0. 390.) 1.5 cyan
        b.Box(v 0. 145. -160., v 22. 28. 44., holoBlue)
        // 3 innere Durchflug-Spant-Ringe
        for z, r in [ -270., 98.; 0., 126.; 260., 88. ] do
            for k in 0..15 do
                let a0 = float k * Math.PI / 8.
                let a1 = float (k + 1) * Math.PI / 8.
                beam b (v (cos a0 * r) (sin a0 * r) z) (v (cos a1 * r) (sin a1 * r) z) 2.8 cyan)

    let brueckenkopf =
        site "Projekt »Brückenkopf«" "900-m-Hologramm · die 3 inneren Spant-Ringe durchfliegen"
            KeplerLayout.brueckenkopf 450.
            [| part holoArk CivilStations.once [||] |]
            [| v 0. 0. -270.; v 0. 0. 0.; v 0. 0. 260.; v 0. 176. -160. |]

    // 12. Richt-Linse »Heimweh« (180 m Eis-Teleskop auf Sol)
    let private lensBody = mesh (fun b ->
        for i in 0..19 do
            let a0 = float i * Math.PI / 10.
            let a1 = float (i + 1) * Math.PI / 10.
            beam b (v (cos a0 * 88.) (sin a0 * 88.) 0.) (v (cos a1 * 88.) (sin a1 * 88.) 0.) 5.2 brass
        b.Box(v 0. 0. 0., v 72. 72. 2.5, iceGlass)
        for i in 0..11 do
            let a0 = float i * Math.PI / 6.
            let a1 = float (i + 1) * Math.PI / 6.
            beam b (v (cos a0 * 24.) (sin a0 * 24.) 120.) (v (cos a1 * 24.) (sin a1 * 24.) 120.) 1.8 cyan
        for s in sides do
            beam b (v (s * 86.) 0. 0.) (v (s * 24.) 0. 120.) 2.0 steel)

    let heimweh =
        site "Richt-Linse »Heimweh«" "In den Fokus-Ring hinter der Linse gleiten · Sol-Teleskop"
            KeplerLayout.heimweh 170.
            [| part lensBody CivilStations.once
                   [| yield box 0. 88. 0. 70. 7. 7.
                      yield box 0. -88. 0. 70. 7. 7. |] |]
            [| v 0. 92. 0.; v 0. -92. 0.; v 0. 26. 120. |]

    // 13. Schwerkraft-Pendel »Waagschale 07« (NNO Hoch-Orbit: Pfeiler-Sockel + Mittel-Kapsel;
    // der 340-m-Waagebalken selbst schwingt live animiert in Main.fs!)
    let private balanceBase = mesh (fun b ->
        tube b (v 0. -95. 0.) (v 0. 45. 0.) 18. 16 steel
        tube b (v 0. -98. 0.) (v 0. -72. 0.) 32. 16 dark
        b.Box(v 0. 52. 0., v 26. 18. 26., brass)
        b.Box(v 0. 74. 0., v 16. 6. 16., cyan)
        for s in sides do
            beam b (v (s * 42.) -78. 0.) (v (s * 18.) 44. 0.) 3.2 ivory)

    let waagschale07 =
        site "Schwerkraft-Pendel »Waagschale 07«" "Im Waagerecht-Fenster (grün) mittig mit G oder 1,5 s arretieren"
            KeplerLayout.waagschale07 210.
            [| part balanceBase CivilStations.once
                   [| yield box 0. -25. 0. 20. 72. 20.
                      yield box 0. 52. 0. 26. 18. 26. |] |]
            [| v 0. 82. 0.; v -34. 52. 0.; v 34. 52. 0. |]

    // 14. Hüllen-Kammer »Druckprobe 11« (320 m geodätische Vakuum-Prüfkugel im Süd-Tiefraum)
    let private chamberBody = mesh (fun b ->
        // Geodätische Rippen mit 3 weiten offenen Einflug-Schotten (N, S, O)
        for i in 0..7 do
            let a = float i * Math.PI * 0.25
            for j in 0..5 do
                let e0 = float j * Math.PI / 6. - Math.PI * 0.5
                let e1 = float (j + 1) * Math.PI / 6. - Math.PI * 0.5
                // Einflugfenster am Äquator (j=2,3) auf Achse ±Z freilassen
                if not ((j = 2 || j = 3) && (i = 2 || i = 6)) then
                    let p e = v (cos a * cos e * 152.) (sin e * 152.) (sin a * cos e * 152.)
                    beam b (p e0) (p e1) 4.4 steel
        // Äquator-Spannring & zentraler Druckkern
        for k in 0..15 do
            let a0 = float k * Math.PI / 8.
            let a1 = float (k + 1) * Math.PI / 8.
            if k <> 3 && k <> 4 && k <> 11 && k <> 12 then
                beam b (v (cos a0 * 154.) 0. (sin a0 * 154.)) (v (cos a1 * 154.) 0. (sin a1 * 154.)) 5.0 brass
        b.Box(Vec3.zero, v 18. 18. 18., dark)
        b.Box(v 0. 22. 0., v 12. 4. 12., cyan)
        b.Box(v 0. -22. 0., v 12. 4. 12., cyan))

    let druckprobe11 =
        site "Hüllen-Kammer »Druckprobe 11«" "Bei offenem Schott einfliegen · Kern liefert 125 % Schild-Overcharge!"
            KeplerLayout.druckprobe11 185.
            [| part chamberBody CivilStations.once
                   [| yield box 0. 152. 0. 68. 10. 68.
                      yield box 0. -152. 0. 68. 10. 68.
                      yield box 152. 0. 0. 10. 68. 68.
                      yield box -152. 0. 0. 10. 68. 68. |] |]
            [| v 0. 0. -158.; v 0. 0. 158.; v 0. 162. 0.; v 0. -162. 0. |]

    // 15. Schießstand »Blindgänger 04« (Orbitaler Waffen-Kalibrierstand im WNW-Hochraum)
    let private rangeBody = mesh (fun b ->
        b.Box(v 0. -28. 0., v 46. 10. 46., dark)
        tube b (v 0. -24. 0.) (v 0. 58. 0.) 14. 16 steel
        b.Box(v 0. 64. 0., v 44. 12. 14., ivory)
        // 5 Treffer-Lampen-Sockel auf der Anzeigetafel
        for i in -2..2 do
            b.Box(v (float i * 14.) 66. 8., v 4. 5. 1.5, amber)
        IndustryMeshes.mast b (v 0. 76. 0.) 34. 2.0)

    let blindgaenger04 =
        site "Schießstand »Blindgänger 04«" "5 kreisende Zielscheiben in 30 s treffen · +30 s Waffen-Overdrive!"
            KeplerLayout.blindgaenger04 355.
            [| part rangeBody CivilStations.once
                   [| yield box 0. -28. 0. 46. 10. 46.
                      yield box 0. 20. 0. 16. 42. 16.
                      yield box 0. 64. 0. 44. 12. 14. |] |]
            [| v -28. 66. 10.; v 0. 66. 10.; v 28. 66. 10.; v 0. 112. 0. |]

    // 16. Signal-Kran »Ruhrmark« (240 m Leuchtturm-Kran im Süd-Zentrum über der Einflugschneise)
    let private craneLighthouse = mesh (fun b ->
        for s in sides do
            for t in sides do
                beam b (v (s * 18.) -115. (t * 18.)) (v (s * 10.) 110. (t * 10.)) 2.4 steel
        for i in -4..4 do
            let y = float i * 24.
            b.Box(v 0. y 0., v 18. 2.5 18., if i % 2 = 0 then brass else dark)
        b.Box(v 0. 118. 0., v 26. 14. 26., ivory)
        b.Box(v 0. 120. 27., v 16. 6. 1.5, white)
        b.Box(v 0. 120. -27., v 16. 6. 1.5, white)
        beam b (v 0. 126. 0.) (v 0. 126. 95.) 3.6 rust
        beam b (v 0. 126. 0.) (v 0. 126. -55.) 3.6 steel
        b.Box(v 0. 126. 96., v 6. 6. 6., cyan))

    let ruhrmark =
        site "Signal-Kran »Ruhrmark«" "Werft-Leuchtturm · liefert live Takt-, Stapellauf- & Spur-Durchsage"
            KeplerLayout.ruhrmark 175.
            [| part craneLighthouse CivilStations.once
                   [| yield box 0. 0. 0. 18. 116. 18.
                      yield box 0. 118. 0. 26. 14. 26. |] |]
            [| v 0. 136. 0.; v 0. 126. 98.; v 0. -118. 0. |]

    // --- Exportierte prozedurale 3D-Meshes für Main.fs (echte Modelle statt Glow-Punkte!) ---

    let morgensternMesh () =
        let b = MeshBuilder()
        b.Box(Vec3.zero, v 7.0 4.5 9.5, brass)
        b.Box(v 0. 0. 10.5, v 3.2 3.2 2.2, white)
        b.Box(v 0. 5.4 0., v 2.2 1.4 5.0, cyan)
        for s in sides do
            beam b (v (s * 7.0) 0. -6.) (v (s * 12.5) 0. 6.) 1.4 ivory
        b.Build()

    let unit00Mesh () =
        let b = MeshBuilder()
        b.Box(Vec3.zero, v 5.5 3.0 9.0, ivory)
        b.Box(v 0. 0. 9.4, v 2.8 1.8 1.4, cyan)
        for s in sides do
            beam b (v (s * 5.5) 0. -2.) (v (s * 15.0) 0. -5.) 1.3 brass
            b.Box(v (s * 15.5) 0. -5., v 2.2 4.4 4.4, cyan)
        b.Build()

    /// 260 m frischer Neubau-Rumpf für den Großen Stapellauf entlang der Null-Achse.
    let launchHullMesh () =
        let b = MeshBuilder()
        let sec z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        b.Loft([| sec -130. 10. -8. 10.; sec -84. 26. -18. 18.; sec 86. 26. -18. 18.; sec 126. 18. -14. 14. |], true, true, ivory)
        b.Box(v 0. 22. -24., v 16. 9. 28., steel)
        b.Box(v 0. 26. -52., v 12. 3.5 1.2, cyan)
        for s in sides do
            b.Box(v (s * 27.) 0. 0., v 1.4 5.5 92., brass)
            tube b (v (s * 12.) -2. 122.) (v (s * 12.) -2. 142.) 7.5 14 dark
            tube b (v (s * 12.) -2. 139.) (v (s * 12.) -2. 145.) 6.2 14 cyan
        b.Build()

    /// 380 m Rumpfsektion »Langer Kerl« (Helling-Zug mit offenem Mittelspalt für Schattenflug!).
    let hellingZugMesh () =
        let b = MeshBuilder()
        for s in sides do
            let x = s * 36.
            b.Box(v x 0. 0., v 10. 18. 190., steel)
            for z in [ -150.; -75.; 0.; 75.; 150. ] do
                b.Box(v x 20. z, v 12. 4. 8., ivory)
                b.Box(v x -20. z, v 12. 4. 8., rust)
                beam b (v x 18. z) (v -x 18. z) 2.2 brass
            b.Box(v x 0. -192., v 6. 6. 4., amber)
            b.Box(v x 0. 192., v 6. 6. 4., cyan)
        b.Build()

    /// Leuchtring für den Schlepper-Eichkurs (r = 70 m) & Magnet-Karussell (r = 26 m).
    let hoopMesh (radius: float) (thick: float) (paint: MeshColor) (glowPaint: MeshColor) =
        let b = MeshBuilder()
        for i in 0..19 do
            let a0 = float i * Math.PI / 10.
            let a1 = float (i + 1) * Math.PI / 10.
            beam b (v (cos a0 * radius) (sin a0 * radius) 0.) (v (cos a1 * radius) (sin a1 * radius) 0.) thick paint
            if i % 4 = 0 then
                b.Box(v (cos a0 * (radius - thick * 0.9)) (sin a0 * (radius - thick * 0.9)) 0., v 3.6 3.6 5.0, glowPaint)
        b.Build()

    /// Monumentaler 00-AE-Bogen für die Null-Achse (ohne Kollisionskörper → volle Verkehrsfreiheit!).
    let nullArchMesh () =
        let b = MeshBuilder()
        for i in 0..15 do
            let a0 = float i * Math.PI / 8.
            let a1 = float (i + 1) * Math.PI / 8.
            beam b (v (cos a0 * 212.) (sin a0 * 212.) 0.) (v (cos a1 * 212.) (sin a1 * 212.) 0.) 6.8 ivory
            if i % 4 = 0 then
                b.Box(v (cos a0 * 204.) (sin a0 * 204.) 0., v 6. 6. 10., brass)
        b.Build()

    /// Charakter-Pylon für die drei Option-B-Sprungtore (rust/copper, amber/cyan, ivory/brass).
    let gateFrameMesh (accent: MeshColor) (lamp: MeshColor) =
        let b = MeshBuilder()
        for s in sides do
            b.Box(v (s * 145.) 0. 0., v 10. 78. 12., accent)
            b.Box(v (s * 134.) 0. 0., v 3.5 64. 4., lamp)
        b.Box(v 0. 82. 0., v 155. 9. 12., steel)
        b.Build()

    /// Rotierender Innen-Rotor der Zentrifuge »Drehstuhl 02« (macht den Coriolis-Drall sofort sichtbar!).
    let drehstuhlRotorMesh () =
        let b = MeshBuilder()
        for i in 0..5 do
            let a = float i * Math.PI / 3.
            let p r = v (cos a * r) (sin a * r) 0.
            beam b (p 22.) (p 126.) 2.6 brass
            b.Box(p 118., v 7. 7. 24., if i % 2 = 0 then cyan else amber)
        b.Build()

    /// Kleiner Begleitschlepper (flankiert Stapellauf-Rumpf & Helling-Zug mit gelb-türkisen Arbeitslichtern).
    let tugEscortMesh () =
        let b = MeshBuilder()
        b.Box(Vec3.zero, v 7. 4.5 13., ivory)
        b.Box(v 0. 5. -3., v 5. 2.5 5., dark)
        b.Box(v 0. 0. -14., v 4. 2.5 1.5, amber)
        b.Box(v 0. 0. 14., v 4.5 2.5 1.5, cyan)
        b.Build()

    /// R11-Ausbaurippe für Kiellegung 0412 (wächst sichtbar je Baustufe 1..3!).
    let buildRibMesh () =
        let b = MeshBuilder()
        for s in sides do
            b.Box(v (s * 54.) 0. 0., v 6. 38. 6., ivory)
            b.Box(v (s * 48.) 28. 0., v 3. 4. 4., amber)
        beam b (v -54. 36. 0.) (v 54. 36. 0.) 3.8 brass
        beam b (v -54. -36. 0.) (v 54. -36. 0.) 3.8 steel
        b.Build()

    /// 340 m schwingender Waagebalken mit zwei riesigen Messing-Gegengewichten (Waagschale 07!).
    let waagschaleBeamMesh () =
        let b = MeshBuilder()
        beam b (v -168. 0. 0.) (v 168. 0. 0.) 5.2 ivory
        beam b (v -160. 14. 0.) (v 0. 26. 0.) 2.6 steel
        beam b (v 160. 14. 0.) (v 0. 26. 0.) 2.6 steel
        for s in sides do
            let x = s * 168.
            tube b (v x -34. 0.) (v x 18. 0.) 24. 16 brass
            b.Box(v x 22. 0., v 10. 6. 10., green)
        b.Build()

    /// Bewegtes Sektions-Schott für Hüllen-Kammer »Druckprobe 11« (öffnet & schließt alle 24 s!).
    let druckprobeShutterMesh () =
        let b = MeshBuilder()
        b.Box(Vec3.zero, v 42. 46. 5., steel)
        b.Box(v 0. 0. 6., v 32. 34. 1.5, rust)
        b.Box(v 0. 0. -6., v 32. 34. 1.5, amber)
        b.Build()

    /// Gepanzerte runde Schießscheibe für Schießstand »Blindgänger 04« (5 kreisende Ziele!).
    let targetDiscMesh () =
        let b = MeshBuilder()
        tube b (v 0. 0. -3.) (v 0. 0. 3.) 18. 16 ivory
        tube b (v 0. 0. -4.) (v 0. 0. 4.) 11. 16 rust
        tube b (v 0. 0. -5.) (v 0. 0. 5.) 5. 12 amber
        b.Build()

    let all =
        [| KeplerHabitats.nietstadt
           KeplerHabitats.eiswarte
           KeplerHabitats.klarspueler
           KeplerHabitats.dock00
           KeplerHabitats.kabel0
           nullBogen
           teststand09
           karussell
           stilleHelling
           zaehlhof
           eisDrydock
           drehstuhl
           schalter14
           risspruefung
           lotUndSchnur
           brueckenkopf
           heimweh
           waagschale07
           druckprobe11
           blindgaenger04
           ruhrmark |]
