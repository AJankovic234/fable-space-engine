namespace SpaceEngine

open System

/// Wohnwelten, Waschanlage, das geheime Dock 00 und der 2.600 m tiefe
/// Weltraum-Fahrstuhl »Kabel 0« in Docksburg (Sektor 3). Detailausbau mit
/// klaren Fern-Silhouetten, Spanten, Brücken, Kranauslegern und Fensterbändern.
[<RequireQualifiedAccess>]
module KeplerHabitats =
    let private v x y z = Vec3(x, y, z)
    let private mesh = CivilStations.mesh
    let private frame = CivilStations.frame
    let private part = CivilStations.part
    let private box = CivilStations.block
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private sides = [| -1.; 1. |]

    let private steel = MeshColor.metal 0.26 0.31 0.38
    let private dark = MeshColor.metal 0.08 0.10 0.14
    let private ivory = MeshColor.rgb 0.80 0.79 0.74
    let private iceBlue = MeshColor.rgb 0.44 0.64 0.79
    let private brass = MeshColor.metal 0.70 0.50 0.20
    let private rust = MeshColor.metal 0.50 0.21 0.10
    let private cyan = MeshColor.glow 0.10 0.90 1.0 0.94
    let private amber = MeshColor.glow 1.0 0.56 0.12 0.94
    let private warm = MeshColor.glass 1.0 0.78 0.46 0.86
    let private coolGlass = MeshColor.glass 0.42 0.80 1.0 0.50
    let private darkGlass = MeshColor.glass 0.06 0.10 0.14 0.16

    let private window i =
        match abs i % 9 with
        | 0 | 4 -> darkGlass
        | 2 | 6 -> MeshColor.glass 0.88 0.95 1.0 0.82
        | _ -> warm

    let private site name role position radius parts lamps : CivilStations.Site =
        { Name = name; Role = role; Position = position; Rotation = Quat.identity
          Radius = radius; Parts = parts; Lamps = lamps }

    // Wohnschiff »Nietstadt«: umgebauter Kolonie-Tanker mit vier beleuchteten
    // Wohndecks, Spanten-Gürteln, Heck-Triebwerksglocken, Lade-Kran und Fährsteg.
    let private nietBody = mesh (fun b ->
        let hullRing z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        b.Loft([| hullRing -192. 16. -18. 12.; hullRing -142. 45. -30. 18.
                  hullRing 130. 45. -30. 18.; hullRing 182. 28. -22. 14. |], true, true, steel)
        for s in sides do
            let x = s * 24.
            tube b (v x 30. -124.) (v x 30. 118.) 16.5 18 ivory
            for z in [ -98.; -56.; -14.; 28.; 70.; 106. ] do
                tube b (v x 30. (z - 2.2)) (v x 30. (z + 2.2)) 18.2 18 brass
                b.Box(v (s * 41.2) 30. z, v 1.0 3.2 4.4, window (int z + int s))
            // Untere Fenster-Galerie & Kiel-Bänder
            for i in -4..4 do
                let z = float i * 28.
                b.Box(v (s * 45.5) 0. z, v 1.8 11.5 10.5, window (i * 3 + int s))
                b.Box(v (s * 45.8) 12. z, v 1.2 1.2 11.8, brass)
            // Zwei stillgelegte Triebwerksringe achtern (mit blauem Standlicht)
            tube b (v (s * 17.) -6. 168.) (v (s * 17.) -6. 198.) 13.5 16 dark
            tube b (v (s * 17.) -6. 194.) (v (s * 17.) -6. 201.) 11.2 16 cyan
            // Lade-Kran auf dem Vordeck
            if s < 0. then
                beam b (v -24. 46. -128.) (v -24. 92. -118.) 2.2 rust
                beam b (v -24. 92. -118.) (v -24. 86. -168.) 1.7 ivory
                b.Box(v -24. 82. -166., v 2.8 2.8 2.8, amber)
        // Aufgesetzte Wohndecks mit Balkon-Brüstungen & umlaufender Beleuchtung
        for level in 0..3 do
            let y = 46. + float level * 11.5
            let w = 36. - float level * 3.4
            let d = 80. - float level * 9.0
            b.Box(v 0. y -8., v w 4.8 d, if level % 2 = 0 then ivory else steel)
            b.Box(v 0. (y + 5.1) -8., v (w + 2.4) 0.9 (d + 2.0), brass)
            for s in sides do
                for j in -4..4 do
                    b.Box(v (s * (w + 0.5)) y (float j * (d * 0.21) - 8.), v 0.6 2.3 4.2, window (j * 3 + level))
                beam b (v (s * (w + 2.0)) (y + 6.4) (-8. - d)) (v (s * (w + 2.0)) (y + 6.4) (-8. + d)) 0.35 steel
        // Bug-Brücke & Aussichtsfenster
        b.Box(v 0. 28. -148., v 20. 10. 16., dark)
        b.Box(v 0. 30. -165., v 16. 4.2 1.2, coolGlass)
        // Dock-Steg für Rheinorange & Stempelkarte
        b.Box(v 76. -12. 0., v 36. 4. 28., dark)
        for z in [ -24.; 24. ] do
            b.Box(v 98. -6. z, v 14. 2.2 2.6, cyan)
            beam b (v 44. 4. z) (v 106. -10. z) 1.9 steel
            beam b (v 44. -18. z) (v 106. -14. z) 1.6 rust
        IndustryMeshes.mast b (v 0. 92. -12.) 52. 2.6
        IndustryMeshes.dish b -18. 89. 48. 15.)

    let nietstadt =
        site "Wohnschiff »Nietstadt«" "Wohnwelt & Fährhalt · Werkslinie Rheinorange"
            KeplerLayout.nietstadt 240.
            [| part nietBody CivilStations.once
                   [| yield box 0. -6. 0. 46. 24. 166.
                      yield box 0. 30. 0. 42. 17. 122.
                      yield box 0. 64. -8. 33. 23. 74.
                      yield box 76. -12. 0. 36. 5. 28. |] |]
            [| v 108. -4. -24.; v 108. -4. 24.; v 0. 146. -12.; v -44. 18. 136.; v 0. -6. 202. |]

    // Randstation »Eiswarte«: auskragende Aussichts-Kanzel direkt über Kabel 0
    // mit abgespanntem Fachwerk, Panoramafenstern und unterer Notwinden-Trommel.
    let private eiswarteBody = mesh (fun b ->
        tube b (v 0. -46. 0.) (v 0. 30. 0.) 36. 20 steel
        tube b (v 0. -20. 0.) (v 0. 14. 0.) 54. 20 ivory
        for y in [ -22.; 14. ] do
            tube b (v 0. (y - 1.5) 0.) (v 0. (y + 1.5) 0.) 56. 20 brass
        b.Box(v 0. 36. 0., v 66. 8. 46., dark)
        b.Box(v 0. 46. -12., v 56. 12. 28., iceBlue)
        for s in sides do
            beam b (v (s * 24.) -28. 0.) (v (s * 76.) -4. 48.) 3.2 steel
            beam b (v (s * 42.) 32. 12.) (v (s * 76.) 4. 48.) 1.8 brass
            b.Box(v (s * 76.) 0. 48., v 18. 5. 24., coolGlass)
            b.Box(v (s * 76.) 6. 48., v 19. 1.2 25., ivory)
        // Durchgehende Panoramawand zur blauen Eiswelt
        b.Box(v 0. 46. 19., v 48. 8. 3.2, coolGlass)
        for x in [ -40.; -20.; 0.; 20.; 40. ] do
            b.Box(v x 36. 47., v 3.8 3.2 1.2, warm)
            beam b (v x 38. 19.) (v x 54. 19.) 1.1 brass
        // Untere Notwinden-Trommel (Fangpunkt der 12 s Express-Winde von Kabel 0!)
        tube b (v 0. -72. 0.) (v 0. -46. 0.) 24. 18 dark
        tube b (v 0. -70. 0.) (v 0. -66. 0.) 27. 18 cyan
        beam b (v 0. -66. 0.) (v 120. -160. 240.) 4.5 rust
        IndustryMeshes.mast b (v 0. 58. -12.) 42. 2.2
        IndustryMeshes.dish b 28. 56. -16. 13.)

    let eiswarte =
        site "Randstation »Eiswarte«" "Kopfstation über Kabel 0 · Blick auf die Eiswelt"
            KeplerLayout.eiswarte 190.
            [| part eiswarteBody CivilStations.once
                   [| yield box 0. -4. 0. 50. 38. 48.
                      yield box 0. 42. -4. 60. 16. 36.
                      yield box -76. 0. 48. 19. 8. 24.
                      yield box 76. 0. 48. 19. 8. 24. |] |]
            [| v -76. 8. 48.; v 76. 8. 48.; v 0. 101. -12.; v 0. -72. 0. |]

    // Waschanlage »Klarspüler«: offener 160-m-Durchflugtunnel mit drei türkis-weißen
    // Dampf-Bürstenbögen, Sprühdüsen und Einfahrt-Leitschienen.
    let private washArch = mesh (fun b ->
        for s in sides do
            let x = s * 46.
            b.Box(v x 0. 0., v 7. 42. 10., steel)
            b.Box(v (x - s * 8.) 0. 0., v 3.2 34. 6., iceBlue)
            b.Box(v (x - s * 10.) 0. 0., v 1.5 31. 1.8, cyan)
            // Sprühdüsen-Kranz
            for y in [ -24.; 0.; 24. ] do
                b.Box(v (x - s * 11.) y 0., v 2.2 2.2 2.2, brass)
        for t in sides do
            let y = t * 44.
            b.Box(v 0. y 0., v 50. 6. 11., ivory)
            b.Box(v 0. (y - t * 7.) 0., v 38. 2.2 4., cyan)
        // Rotations-Bürsten (stehende Lamellen)
        for i in -3..3 do
            let z = float i * 2.2
            b.Box(v -35. (float i * 6.) z, v 3.0 1.4 1.4, amber)
            b.Box(v 35. (-float i * 6.) z, v 3.0 1.4 1.4, amber))

    let klarspueler =
        let arches = [| frame (v 0. 0. -58.) 0.; frame (v 0. 0. 0.) 0.; frame (v 0. 0. 58.) 0. |]
        site "Waschanlage »Klarspüler«" "Langsam (≤20 m/s) durch den Tunnel · Scan 0 % & Eis ab"
            KeplerLayout.klarspueler 125.
            [| part washArch arches
                   [| for s in sides do yield box (s * 46.) 0. 0. 8. 42. 10.
                      for t in sides do yield box 0. (t * 44.) 0. 50. 6. 11. |] |]
            [| for z in [ -58.; 0.; 58. ] do for s in sides -> v (s * 40.) 42. z |]

    // Geheimes Dock 00 »Kiel 00«: 310 m unter Kepler-07 verborgen, ohne Boje im Raum.
    // Im Inneren ruht der unversehrte Messing-Prototyp aus dem Jahr 0 mit Zwillingsdüsen.
    let private dock00Body = mesh (fun b ->
        for s in sides do
            b.Box(v (s * 54.) 0. 0., v 8. 32. 74., dark)
            b.Box(v (s * 46.) 24. 0., v 6. 4. 70., brass)
            b.Box(v (s * 46.) -24. 0., v 6. 4. 70., brass)
            for z in [ -48.; 0.; 48. ] do
                b.Box(v (s * 45.) 0. z, v 2.2 22. 2.2, brass)
        b.Box(v 0. -34. 0., v 62. 6. 76., dark)
        b.Box(v 0. 34. 0., v 62. 6. 76., dark)
        // Prototyp »Kiel 00« in warmem Messing
        let sec z w lo hi = ProceduralMeshes.hullSection 0. z w lo hi
        b.Loft([| sec -46. 5. -4. 4.; sec -20. 14. -9. 9.; sec 26. 13. -8. 8.; sec 42. 6. -5. 5. |], true, true, brass)
        for s in sides do
            tube b (v (s * 7.) 0. 34.) (v (s * 7.) 0. 48.) 4.0 10 dark
            tube b (v (s * 7.) 0. 46.) (v (s * 7.) 0. 50.) 3.2 10 amber
        b.Box(v 0. 0. -48., v 2.0 2.0 2.0, warm))

    let dock00 =
        site "Dock 00 »Kiel 00«" "Verborgen unter Kepler-07 · das erste Schiff nach der Eklipse"
            KeplerLayout.dock00 98.
            [| part dock00Body CivilStations.once
                   [| for s in sides do yield box (s * 54.) 0. 0. 8. 32. 74.
                      yield box 0. -34. 0. 62. 6. 76.
                      yield box 0. 34. 0. 62. 6. 76. |] |]
            [| v 0. 0. -74.; v 0. 0. 74.; v -44. 0. 0.; v 44. 0. 0. |]

    // Himmels-Treppe »Kabel 0«: abgerissener 2.600-m-Weltraum-Fahrstuhl in den Eiswelt-Abgrund
    // mit drei farblich unterscheidbaren Kletter-Kabinen aus 00 AE & Notwindenscheibe.
    let private kabelShaft = mesh (fun b ->
        for s in sides do
            for t in sides do
                beam b (v (s * 9.) 40. (t * 9.)) (v (s * 9.) -1560. (t * 9.)) 2.0 steel
        for i in 0..22 do
            let y = -float i * 68.
            b.Box(v 0. y 0., v 15. 3. 15., if i % 4 = 0 then brass else dark)
            if i % 6 = 0 then
                tube b (v 0. (y - 2.) 0.) (v 0. (y + 2.) 0.) 19. 12 cyan
        // Ausgefranste Bruchspitze tief unten
        for k in 0..7 do
            let a = float k * Math.PI * 0.25
            beam b (v (9. * cos a) -1540. (9. * sin a)) (v (54. * cos a) -1740. (54. * sin a)) 1.2 rust
        // Drei eingefrorene Kletter-Kabinen bei y = 0, -700, -1500
        for y, tilt, accent in [ 0., 0.14, ivory; -700., -0.22, iceBlue; -1500., 0.35, amber ] do
            let dx = sin tilt * 14.
            b.Box(v (22. + dx) y 0., v 17. 19. 17., ivory)
            b.Box(v (22. + dx) (y + 16.) 0., v 19. 3.5 19., accent)
            b.Box(v (22. + dx) (y + 3.) 17.6, v 12. 5.5 0.6, warm)
            b.Box(v (22. + dx) (y + 3.) -17.6, v 12. 5.5 0.6, warm)
            b.Box(v (22. + dx) (y - 20.) 0., v 18. 2.8 18., cyan))

    let kabel0 =
        site "Himmels-Treppe »Kabel 0«" "Abgerissener Weltraum-Fahrstuhl · Express-Winde zurück nach oben"
            KeplerLayout.kabel0Head 1800.
            [| part kabelShaft CivilStations.once
                   [| yield box 0. -760. 0. 11. 780. 11.
                      yield box 24. 0. 0. 17. 19. 17.
                      yield box 19. -700. 0. 17. 19. 17.
                      yield box 27. -1500. 0. 17. 19. 17. |] |]
            [| v 24. 22. 19.; v 19. -678. 19.; v 27. -1478. 19.; v 0. -1560. 0. |]
