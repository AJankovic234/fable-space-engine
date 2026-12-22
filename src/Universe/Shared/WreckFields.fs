namespace SpaceEngine

type WreckKind = FreighterWreck | PatrolWreck

type WreckStock =
    { Id: string
      Titanium: int
      Missiles: int }

type WreckSite =
    { Name: string
      Position: Vec3
      Rotation: Quat
      Kind: WreckKind
      Stock: WreckStock }

[<RequireQualifiedAccess>]
module WreckFields =
    let private v x y z = Vec3(x, y, z)

    [<Literal>]
    let SalvageRange = 65.0

    [<Literal>]
    let MarkerRange = 1100.0

    let debrisRadius = 94.0

    let private site id name kind position yaw roll titanium missiles =
        { Name = name; Position = position; Kind = kind
          Rotation = Quat.fromAxisAngle Vec3.up yaw * Quat.fromAxisAngle Vec3.unitZ roll
          Stock = { Id = id; Titanium = titanium; Missiles = missiles } }

    let private fields =
        Universe.sectors |> Array.map (fun sector ->
            match sector.Id with
            | "wracksaum" ->
                [| site "wracksaum-konvoi" "Wrack der »Mittagsschicht«" FreighterWreck (v 258 85 -415) 0.42 -0.19 9 0
                   site "wracksaum-eskorte" "Wrack der »Zaunkönig«" PatrolWreck (v 382 121 -490) -0.61 0.51 3 2 |]
            | "schleierpass" ->
                [| site "schleierpass-wache" "Wrack der »Graue Sieben«" PatrolWreck (v 216 -61 -459) -0.95 -0.39 4 3
                   site "schleierpass-depot" "Wrack der »Tante Mila«" FreighterWreck (v 332 -113 -539) 0.89 0.46 7 1 |]
            // Je ein einzelnes Wrack abseits von Station und Toren in den übrigen Sektoren.
            | "outer-belt" ->
                [| site "haldens-kurier" "Wrack der Kestrel-09" PatrolWreck (v 900 -700 -1500) 0.80 0.33 3 1
                   // Schiffsfriedhof »Stille Schicht« im Außenring: zwei Wracks beiderseits des Kreuzers.
                   site "friedhof-leichter" "Wrack der »Schichtende«" FreighterWreck (v 1700 -1420 -5560) -0.52 0.27 8 0
                   site "friedhof-geleit" "Wrack der »Letzter Gruß«" PatrolWreck (v 1250 -1560 -5930) 1.34 -0.44 4 3 |]
            | "slag-refinery" -> [| site "sohle-tanker" "Wrack der »Atemzug«" FreighterWreck (v -560 90 -330) -0.35 0.24 6 0 |]
            | "frontier-drift" -> [| site "stimmen-schuerfer" "Wrack der »Mika-04«" FreighterWreck (v 393 -98 -67) 1.10 -0.28 5 0 |]
            | "kepler-yard" -> [| site "jahrnull-schlepper" "Wrack der »Feierabend«" PatrolWreck (v 380 -40 -420) -1.25 0.41 4 1 |]
            | "aether-relay" -> [| site "baender-horchpod" "Wrack der »Ohr Vier«" PatrolWreck (v 120 -30 -500) 0.55 -0.47 2 1 |]
            | "morgenlicht-bastion" -> [| site "finsternis-stoerer" "Wrack der »Alte Schuld«" PatrolWreck (v -190 -60 -520) -0.70 0.29 3 2 |]
            | "kaltstrom" -> [| site "kaltstrom-zellen" "Wrack der »Erster Winter«" FreighterWreck (v -220 40 -470) 0.25 0.36 6 0 |]
            | "nordermuend" -> [| site "nordermuend-kormoran" "Wrack der »Kormoran«" FreighterWreck NordermuendLayout.kormoran 0.38 -0.22 8 2 |]
            | "muensterwall" -> [| site "muensterwall-friedensbote" "Wrack der »Friedensbote«" FreighterWreck MuensterwallLayout.wrackAa -0.44 0.18 6 2 |]
            | _ -> Array.empty)

    let forSector index = fields.[index]
    let stocks = fields |> Array.collect (Array.map (fun site -> site.Stock))

    let remaining (recoveries: Map<string, WreckStock>) site =
        recoveries |> Map.tryFind site.Stock.Id |> Option.defaultValue site.Stock

    let hasLoot stock = stock.Titanium > 0 || stock.Missiles > 0

    let nearest (sites: WreckSite[]) position =
        sites
        |> Array.choose (fun site ->
            let distance = Vec3.distance position site.Position
            if distance <= SalvageRange then Some(site, distance) else None)
        |> Array.sortBy snd
        |> Array.tryHead
        |> Option.map fst

    /// Take just what fits and leave the rest attached to the wreck.
    let recover cargo freeMissiles stock =
        let titanium = TradeSystem.loadSalvage cargo CommodityId.TitaniumScrap stock.Titanium
        let missiles = min stock.Missiles (max 0 freeMissiles)
        { stock with Titanium = stock.Titanium - titanium; Missiles = stock.Missiles - missiles }, titanium, missiles

    /// Only the solid hull forms cover. Loose sheets and broken antennae decorate the field.
    let solidHalf kind =
        match kind with
        | FreighterWreck -> v 9.0 4.8 14.8
        | PatrolWreck -> v 4.2 2.6 11.2

    let private steel = MeshColor.rgb 0.13 0.17 0.195
    let private bare = MeshColor.metal 0.34 0.35 0.35
    let private soot = MeshColor.rgb 0.055 0.06 0.068
    let private hazard = MeshColor.rgb 0.50 0.20 0.05
    let private lamp = MeshColor.glow 1.0 0.49 0.18 0.85
    let private beam = ProceduralMeshes.beam
    let private signal = MeshColor.glow 1.0 0.1 0.05 0.9
    let private hot = MeshColor.glow 1.0 0.34 0.07 0.75

    /// Notrufsender: Gittermast mit Sendekasten, Querstreben und rotem Topplicht.
    let private transmitter (b: MeshBuilder) (foot: Vec3) height =
        let top = foot + v 0.0 height 0.0
        for dx, dz in [ -0.5, -0.5; 0.5, -0.5; 0.0, 0.6 ] do
            beam b (foot + v dx 0.0 dz) (top + v (dx * 0.3) 0.0 (dz * 0.3)) 0.09 bare
        for k in 1 .. 4 do
            let y = height * float k / 5.0
            beam b (foot + v -0.45 y -0.45) (foot + v 0.45 y -0.45) 0.06 bare
        b.Box(foot + v 0.0 0.6 0.0, v 0.9 0.6 0.8, hazard)
        b.Box(top + v 0.0 0.35 0.0, v 0.28 0.35 0.28, signal)
        // Kleine Richtantenne, schief vom Aufprall.
        b.Slab([| top + v -0.2 -1.6 0.3; top + v 1.6 -2.2 1.0; top + v 1.8 -0.6 1.4; top + v 0.0 -0.2 0.4 |],
            [| 0.05; 0.05; 0.05; 0.05 |], Vec3.normalize (v -0.3 0.2 1.0), bare)

    let private freighter (b: MeshBuilder) =
        // A torn-off bow leaves the carrier bed and three cargo bays exposed.
        let section z w lo hi = ProceduralMeshes.hullSection 0.0 z w lo hi
        b.Loft([| section -17. 8.2 -3.9 -1.0; section -12. 10. -4.7 -1.3
                  section 10. 10. -4.7 -0.9; section 17. 7.6 -4. 2.6 |], true, true, steel)
        for x in [-8.2; 8.2] do
            let z = if x < 0. then -18. else -13.9
            beam b (v x 0.0 z) (v x 0.0 15.8) 1.05 bare
            beam b (v x 3.7 (z+2.)) (v x 3.7 12.) 0.55 steel
            for bay in [-11.;-4.;3.;10.] do
                beam b (v x -2. bay) (v x 3.7 (bay+1.3)) 0.62 hazard
                b.Box(v x -0.4 bay, v 0.5 0.65 1.35, lamp)
        for x,z in [-4.5,-6.; 3.9,0.; -3.8,7.] do
            b.Box(v x 0.5 z, v 2.95 1.65 3.1, if x > 0. then hazard else steel)
            for dz in [-1.9;0.;1.9] do
                b.Box(v x 2.3 (z+dz), v 2.88 0.22 0.21, bare)
        b.Loft([| section 7. 4.3 0. 3.0; section 12. 5.6 -0.7 5.6
                  section 18. 4.5 -1.0 4.2 |], true, true, soot)
        for x in [-5.6;5.6] do
            let ring z r = ProceduralMeshes.ring(10, x, -1.6, z, r, r)
            b.Loft([| ring 13. 2.4; ring 19. 2.6; ring 21. 1.9 |], true, false, steel)
            b.Loft([| ring 21. 1.9; ring 19.4 1.2 |], false, true, soot)
        // Abgerissener Bug: Spanten ragen verbogen aus der Bruchkante, Bleche klappen nach außen.
        for k, z in [ 0, -18.4; 1, -20.6; 2, -22.6 ] do
            let w = 7.8 - float k * 1.1
            let bend = float k * 0.9
            beam b (v -w -3.6 z) (v (-w - 0.3) 0.8 (z - bend * 0.4)) 0.34 bare
            if k < 2 then beam b (v (-w - 0.3) 0.8 (z - bend * 0.4)) (v (-w * 0.35) (1.9 + bend) (z - 0.9)) 0.3 bare
            beam b (v w -3.6 z) (v (w + 0.4 * float k) (-0.2 - bend) (z - 0.6)) 0.34 bare
            beam b (v -w -3.7 z) (v (w * (1.0 - 0.3 * float k)) -3.7 (z + 0.3)) 0.3 steel
        b.Slab([| v -8.3 -2.2 -16.8; v -10.2 -1.0 -21.0; v -9.2 1.0 -19.8; v -8.0 0.2 -16.9 |], [| 0.1; 0.1; 0.1; 0.1 |], Vec3.unitX, steel)
        b.Slab([| v 8.0 -3.4 -14.4; v 10.9 -2.6 -19.4; v 9.8 -0.6 -18.2; v 8.3 -0.9 -14.6 |], [| 0.1; 0.1; 0.1; 0.1 |], Vec3.unitX, soot)
        b.Slab([| v -3.0 -1.0 -16.9; v 2.6 -0.9 -17.0; v 3.4 0.6 -20.4; v -2.2 1.4 -19.6 |], [| 0.1; 0.1; 0.1; 0.1 |], Vec3.normalize (v 0.0 1.0 0.3), soot)
        // Abgerissene Kabelstränge hängen aus dem Rumpf.
        for x, dx, len in [ -3.0, -1.2, 7.0; 1.5, 0.8, 9.5; 4.2, 1.9, 6.0; -5.6, -0.4, 5.0 ] do
            let top = v x -1.6 -17.0
            let mid = top + v (dx * 0.5) (-len * 0.5) -2.0
            beam b top mid 0.13 soot
            beam b mid (mid + v (dx * 0.5) (-len * 0.5) 0.9) 0.11 soot
        // Im offenen Laderaum glimmt noch ein Kabelbrand.
        b.Box(v -4.5 -1.2 -10.0, v 2.2 0.25 1.6, hot)
        transmitter b (v -2.0 5.5 13.0) 8.4

    let private patrol (b: MeshBuilder) =
        let section z w lo hi = ProceduralMeshes.hullSection 0.0 z w lo hi
        b.Loft([| section -13. 2.6 -1.6 1.0; section -7. 4.3 -2.1 2.6
                  section 6. 4.9 -2.4 3.1; section 13. 3.5 -2.0 1.9 |], true, true, steel)
        b.Slab([|v 3.2 0.1 -8.; v 12. -1.2 5.; v 8.5 -0.8 11.; v 3.0 0.2 6.|],
            [|0.85;0.40;0.55;0.84|], Vec3.up, hazard)
        b.Slab([|v -3.2 0.1 -8.; v -7.6 0.7 -0.3; v -6.4 -0.2 7.; v -3.0 0.2 7.|],
            [|0.80;0.65;0.33;0.80|], Vec3.up, soot)
        for x in [-3.2; 3.2] do
            beam b (v x 1.2 -9.) (v (x*0.8) 2.7 9.) 0.52 bare
            b.Box(v x 1.15 -8.9, v 0.65 0.29 1.62, lamp)
        beam b (v 2.7 2.8 1.) (v 5.7 9.6 8.) 0.28 bare
        b.Box(v 5.7 9.6 8., v 0.25 0.25 0.4, lamp)
        for z in [-6.; -2.; 2.; 6.] do
            beam b (v -3.7 -0.5 z) (v -6.2 0.9 (z+1.)) 0.31 bare
        // Der linke Flügel ist abgebrochen: Holme stehen aus der Bruchkante, ein Kabel hängt heraus.
        for z, len in [ -5.0, 3.4; -1.0, 2.6; 3.0, 3.0 ] do
            beam b (v -6.3 0.2 z) (v (-6.3 - len) (0.6 + len * 0.15) (z + 0.8)) 0.22 bare
        beam b (v -6.9 0.1 6.6) (v -8.2 -3.4 7.6) 0.1 soot
        beam b (v -8.2 -3.4 7.6) (v -8.0 -6.8 9.2) 0.09 soot
        // Ausgebrannte Triebwerke, im rechten glimmt der Reaktorrest.
        for x in [ -1.6; 1.6 ] do
            let ring z r = ProceduralMeshes.ring(8, x, 0.2, z, r, r)
            b.Loft([| ring 12.4 1.25; ring 14.6 1.45 |], false, false, soot)
            b.Loft([| ring 14.6 1.45; ring 14.0 0.7 |], false, true, (if x > 0.0 then hot else soot))

    /// Lichtpunkte im Modell (lokal): Topplicht des Notrufsenders, Funkenschlag an den Bruchkanten,
    /// Gasleck (Ort und Richtung) und Glutnester.
    let signalTip kind =
        match kind with
        | FreighterWreck -> v -2.0 14.3 13.0
        | PatrolWreck -> v 5.7 9.9 8.0

    let sparks kind =
        match kind with
        | FreighterWreck -> [| v -7.9 0.8 -18.6; v 6.6 -3.2 -17.5; v 1.8 -1.0 -17.3 |]
        | PatrolWreck -> [| v -9.4 1.0 -4.2; v -6.5 0.2 2.8 |]

    let leak kind =
        match kind with
        | FreighterWreck -> v 5.6 -1.6 21.0, v 0.25 0.1 1.0
        | PatrolWreck -> v -6.4 0.1 -1.0, v -1.0 0.25 -0.2

    let embers kind =
        match kind with
        | FreighterWreck -> [| v -4.5 -0.6 -10.0; v 3.9 0.2 -0.4 |]
        | PatrolWreck -> [| v 1.6 0.2 14.2 |]

    let mesh kind =
        let b = MeshBuilder()
        match kind with
        | FreighterWreck -> freighter b
        | PatrolWreck -> patrol b
        let rng = Rng(if kind = FreighterWreck then 2811 else 5107)
        for i in 0 .. 25 do
            let p = rng.UnitVector() * rng.Range(25., 81.)
            let q = Quat.fromAxisAngle (rng.UnitVector()) (rng.Range(0., 6.28))
            let w, d = rng.Range(0.6, 4.7), rng.Range(1.2, 6.3)
            let at x z = p + Quat.rotateVec3 q (v x 0. z)
            let paint = if i%7=0 then hazard elif i%3=0 then soot else bare
            b.Slab([|at (-w) (-d); at (w*0.64) (-d*0.75); at w d; at (-w*0.66) (d*0.93)|],
                [|0.28;0.16;0.19;0.32|], Quat.up q, paint)
        b.Build()

    let batches renderer sector =
        lazy (forSector sector |> Array.map (fun site ->
            let batch = Renderer.createBatch renderer (Renderer.createMesh renderer (mesh site.Kind)) 1 Opaque
            batch.Shininess <- 67.0
            batch.Specular <- 0.42
            InstanceBatch.push batch site.Position site.Rotation Vec3.one 1.0 1.0 1.0 0.0
            site,batch))

/// Was mit dem Notruf eines Wracks geschehen ist.
type WreckVoice =
    | Sending
    /// Aufgezeichnet, bevor geborgen wurde: Der Name steht im Archiv.
    | Kept
    /// Vor dem Ende der Aufzeichnung gekappt: mehr Beute, kein Name.
    | Cut

type WreckCall =
    { Ship: string
      Speaker: string
      Line: string }

/// Jedes Wrack sendet noch. In Bergungsreichweite zeichnet der Bordfunk den Notruf auf.
/// Wer vor dem Ende birgt, kappt den Sender und nimmt dessen Block als Schrott mit.
/// Wer wartet, sichert die Stimme. Ein Spiel, ein Zustand: Main lädt und speichert die Maske.
[<RequireQualifiedAccess>]
module WreckVoices =
    /// Sekunden in Reichweite bis zur vollständigen Aufzeichnung.
    [<Literal>]
    let RecordSeconds = 7.0

    /// Zusätzlicher Titanschrott aus dem gekappten Senderblock.
    [<Literal>]
    let CutBonus = 2

    let private call ship speaker line = { Ship = ship; Speaker = speaker; Line = line }

    let calls =
        Map.ofList
            [ "haldens-kurier", call "Kurier »Kestrel-09«" "Pilotin Enna Ruck" "Kestrel Neun, hört mich wer? Meine eigene Kennung meldet sich gerade auf dem Sektorband. Voss, nimm mich nicht aus der Liste, ich bin noch hier."
              "sohle-tanker", call "Filtertanker »Atemzug«" "Maschinist Pavel Dorn" "Hier Tanker Atemzug, wir haben die Filter für Schacht neun geladen. Der Zoll lässt uns seit heute früh einfach vor dem Tor hängen."
              "stimmen-schuerfer", call "Schürfer »Mika-04«" "Schürferin Mika Voss" "Hallo? Ist da noch jemand auf dem alten Band? Ich krieg hier nur noch Endlosschleifen rein... Papa, wenn du das hörst, ich treib ab."
              "jahrnull-schlepper", call "Werftschlepper »Feierabend«" "Schleppführer Tomas Erl" "Dock B, hier Erl. Wir warten immer noch auf die Freigabe zum Abdocken. Meldet euch mal, sobald oben wieder wer sitzt."
              "baender-horchpod", call "Horch-Pod »Ohr Vier«" "Funkwächter Jost Abel" "Sera, schreib kurz mit. Ich hab noch drei alte Kennungen aus dem Puffer gefischt, bevor mir hier der Saft ausgeht."
              "finsternis-stoerer", call "Störschlepper »Alte Schuld«" "Schlepper ohne Kennung" "Bin im Sperrkorridor. Transponder ist eh gesperrt. Wenn sie mich suchen, finden sie mich zumindest nicht mehr im Register."
              "kaltstrom-zellen", call "Zellenfrachter »Erster Winter«" "Zahlmeisterin Gerte Lohm" "Pumpen laufen seit zwei Stunden auf Reserve. Wenn aus Helios heute keine Zellen mehr kommen, müssen wir das Schlafdeck abklemmen."
              "wracksaum-konvoi", call "Erzfrachter »Mittagsschicht«" "Lademeisterin Brit Sommer" "Antrieb ist tot, die Erzpresse läuft aber noch. Falls uns jemand einsammelt, die Rettungskapseln hängen an Backbord. Bitte kurz bestätigen."
              "wracksaum-eskorte", call "Eskorte »Zaunkönig«" "Leutnant Aki Brandt" "Hier Zaunkönig, der Konvoi sollte raus sein. Meine Steuerdüsen sind hin. Ich bleib auf dem Kanal, bis das jemand quittiert."
              "schleierpass-wache", call "Wachschiff »Graue Sieben«" "Wachführer Leo Aders" "Wir sind genau auf der vermessenen Spur, Baken stehen. Warte mal, da kommt was ohne Kennung aus dem Nebel, die schießen auf uns!"
              "friedhof-leichter", call "Erzleichter »Schichtende«" "Schiffsführer Karl Wittek" "Schichtende an Kestrel. Der Kreuzer vor uns ist mitten durchgebrochen, wir stecken in seinen Trümmern fest. Zählt uns bei der Ausfahrt nicht mit, wir kommen nach."
              "friedhof-geleit", call "Geleitboot »Letzter Gruß«" "Bootsmann Rike Sand" "Letzter Gruß an alle hinter uns: nicht in die Lücke einfliegen, da treibt das Heck quer. Ich halte das Warnlicht an, solange die Batterie reicht."
              "schleierpass-depot", call "Versorger »Tante Mila«" "Proviantmeister Ole Rask" "Vierzig Zellen für Raureif sind noch an Bord, aber der Antrieb nimmt kein Gas mehr an. Sagt denen Bescheid, es wird später."
              "nordermuend-kormoran", call "Frachter »Kormoran«" "Kapitän M. Holst" "Kormoran an Kronwerk. Ruder fest zwischen den Dalben im Schlickfeld. Ladung ist vollständig versiegelt. Wir halten das Licht an, bis der Lotse übernimmt."
              "muensterwall-friedensbote", call "Kurierschiff »Friedensbote«" "Kuriermeister H. Beckmann" "Friedensbote an Speicherstiege. Im schweren Schauer über dem Nordostfeld verloren. Die Vertragsrolle bleibt trocken im Tresor. Bitte um ruhige Bergung." ]

    // Später hinzugekommene Wracks stehen hinten, damit die Bits älterer Spielstände ihren Platz behalten.
    let private order =
        let late, early =
            WreckFields.stocks
            |> Array.map (fun stock -> stock.Id)
            |> Array.partition (fun id -> id.StartsWith "friedhof-" || id = "nordermuend-kormoran" || id = "muensterwall-friedensbote")
        Array.append early late
    let private slot id = Array.findIndex ((=) id) order

    /// Zwei Bit je Wrack in der Reihenfolge von WreckFields.stocks: 0 sendet, 1 gesichert, 2 gekappt.
    let mutable private mask = 0
    let private progress = Array.zeroCreate<float> order.Length
    let private announced = Array.zeroCreate<bool> order.Length

    let maxMask = (1 <<< (2 * order.Length)) - 1

    let valid value =
        value >= 0 && value <= maxMask
        && (Seq.init order.Length id |> Seq.forall (fun i -> (value >>> (2 * i)) &&& 3 <> 3))

    let saved () = mask

    let restore value =
        mask <- if valid value then value else 0
        Array.fill progress 0 progress.Length 0.0
        Array.fill announced 0 announced.Length false

    let state id =
        match (mask >>> (2 * slot id)) &&& 3 with
        | 1 -> Kept
        | 2 -> Cut
        | _ -> Sending

    let private set id value =
        let shift = 2 * slot id
        mask <- (mask &&& ~~~(3 <<< shift)) ||| (value <<< shift)

    /// Anteil 0..1 der laufenden Aufzeichnung.
    let recorded id =
        match state id with
        | Kept -> 1.0
        | Cut -> 0.0
        | Sending -> min 1.0 (progress.[slot id] / RecordSeconds)

    type Event =
        /// Das Schiff ist in Reichweite gekommen: Der Notruf wird hörbar.
        | Heard of WreckSite
        /// Die Aufzeichnung ist vollständig.
        | Secured of WreckSite

    /// Schreibt die Aufzeichnung fort. Höchstens ein Ereignis je Aufruf.
    let update (sites: WreckSite[]) (position: Vec3) dt =
        let mutable result = None
        for site in sites do
            let i = slot site.Stock.Id
            if state site.Stock.Id = Sending && Vec3.distance position site.Position <= WreckFields.SalvageRange then
                if not announced.[i] then
                    announced.[i] <- true
                    if result.IsNone then result <- Some (Heard site)
                progress.[i] <- progress.[i] + dt
                if progress.[i] >= RecordSeconds then
                    set site.Stock.Id 1
                    if result.IsNone then result <- Some (Secured site)
        result

    /// Beim Bergen: Ein noch sendendes Wrack wird gekappt. Liefert true, wenn das jetzt geschah.
    let cutIfSending id =
        if state id = Sending then
            set id 2
            true
        else false

    let private tally wanted =
        order |> Array.filter (fun id -> state id = wanted)

    /// Gesicherte Stimmen als (Schiff, Sprecher, Wortlaut).
    let kept () = tally Kept |> Array.map (fun id -> calls.[id])
    let cutCount () = (tally Cut).Length
