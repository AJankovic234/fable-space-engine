module SpaceEngine.GuetselFlight

open SpaceEngine.SceneState
open SpaceEngine.FlightState

/// Giganten des Totfelds (alle paar Sekunden neu gesucht) und die schon behandelten Blitze.
let mutable private deadGiants : (Vec3 * float)[] = Array.empty
let mutable private deadScan = -1.0
let private deadHandled = System.Collections.Generic.HashSet<float>()
let mutable private deadBriefed = false

/// Totfeld »Stummer Hund« (DeadField): Funkstille, Entladungen mit Vorwarnung, Ladungsknoten.
let private updateDeadField (scene: Scene) =
    let ship = scene.World.Player
    let inField = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.Sector = DeadField.Sector
    let near = inField && Vec3.distance ship.Position DeadField.centre < DeadField.NodeRange + 600.0
    scene.Hud.Silence <- (inField && DeadField.silent scene.Sector ship.Position) ||
                         (scene.Hud.Theta |> Option.exists (fun fx -> fx.Blackout))
    if inField && scene.Hud.Silence && not deadBriefed then
        deadBriefed <- true
        Hud.notify scene.Hud "FUNKSTILLE · STUMMER HUND"
            "Gravidar 150 m, keine Fernkontakte. Glühen zwei Brocken auf, springt gleich ein Blitz dazwischen." 6.0
    if not near then deadScan <- -1.0
    else
        let time = scene.Time
        if deadScan < 0.0 || time - deadScan > 2.0 || time < deadScan then
            deadGiants <- DeadField.giants scene.World.Asteroids
            deadScan <- time
        if deadHandled.Count > 64 then deadHandled.Clear()
        for strike in DeadField.active deadGiants time do
            if deadHandled.Add strike.Seed then
                if strike.Node && Vec3.distance ship.Position (DeadField.midpoint strike) <= DeadField.NodeRange then
                    Salvage.spawn scene.Pickups (DeadField.midpoint strike) Salvage.PlasmaCoresKind 1
            // Ein Treffer je Blitz: Der Seed wird dafür negativ vermerkt.
            if DeadField.hits strike ship.Position && deadHandled.Add (-strike.Seed - 1.0) then
                Damage.ship scene.World ship DeadField.StrikeDamage
                Hud.notify scene.Hud "ENTLADUNG" "Blitz zwischen den Brocken · aus der Linie fliegen" 2.0

/// Zuletzt gemeldeter Zustand an Herde und Komet; gemeldet wird nur beim Einflug.
let mutable private inHerd = false
let mutable private tailZone = NoTail
let mutable private dustTime = 0.0

/// Herde und Komet (PlaceRules): Mitdriften und Kältehof im Pulk, Schildladung im
/// Gasschweif, Abrieb und Eiskristalle im Staubschweif.
let private updateHerdAndComet (scene: Scene) dt =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0
    // Herde: Der Strom trägt das Schiff mit, die Kälte kühlt die Laser.
    let herd =
        match (if active then DriftStream.orbit scene.Sector else None), scene.DriftCentre with
        | Some orbit, Some centre when HerdRules.inside orbit centre ship.Position ->
            ship.Position <- ship.Position + HerdRules.carry orbit centre ship.Position * dt
            ship.FireCooldown <- max 0.0 (ship.FireCooldown - dt * HerdRules.ColdCooling)
            true
        | _ -> false
    if herd && not inHerd then
        let timetable =
            match scene.DriftCentre |> Option.bind (fun c -> DriftStream.orbit scene.Sector |> Option.map (fun o -> DriftStream.angleOf o c)) with
            | Some angle ->
                match HerdCycle.next scene.Sector angle with
                | Some (station, seconds) ->
                    let place = match station.Kind with Apex -> "Scheitel (sie kalbt)" | NestPassage _ -> station.Name + " (Eisschleppe)"
                    sprintf " Nächste Station: %s in %d min." place (max 1 (int (round (seconds / 60.0))))
                | None -> ""
            | None -> ""
        Hud.notify scene.Hud "IM PULK · DIE HERDE" ("Der Strom trägt dich mit. Im Eis kühlen die Laser schneller." + timetable) 5.0
    inHerd <- herd
    // Komet: blauer Gasschweif lädt, bernsteinfarbener Staubschweif schleift und bringt Kristalle.
    let zone = if active then CometRules.zone scene.Sector ship.Position else NoTail
    match zone with
    | GasTail ->
        ship.Shield <- min ship.MaxShield (ship.Shield + CometRules.ShieldCharge * dt)
    | DustTail ->
        ship.Shield <- max 0.0 (ship.Shield - CometRules.DustAbrasion * dt)
        dustTime <- dustTime + dt
        if dustTime >= CometRules.CrystalEvery then
            dustTime <- 0.0
            Salvage.spawn scene.Pickups (ship.Position + Quat.forward ship.Rotation * 45.0) Salvage.RichCryoOreKind 1
    | NoTail -> ()
    if zone <> tailZone then
        match zone with
        | GasTail -> Hud.notify scene.Hud "GASSCHWEIF · GRUBENLAMPE" "Ionen laden den Schild, auch in der Schildpause." 4.0
        | DustTail -> Hud.notify scene.Hud "STAUBSCHWEIF · GRUBENLAMPE" "Staub schleift am Schild. Dafür verklumpt er zu Eiskristallen." 4.0
        | NoTail -> ()
    tailZone <- zone

/// Bauwerke (StructureRules): Bohrmannschaften, Notspind, Signalleine, Schachtatem, Eisnebel und
/// Förderkörbe, Abliefern an der Helling, Bertas Sog. Der Schichttakt (ShiftClock) gibt den Rhythmus.
let private updateStructures (scene: Scene) dt =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let titanIndex = int CommodityId.TitaniumScrap
    let titanium = scene.Cargo.Quantities.[titanIndex]
    let effects, events =
        if active then StructureRules.update scene.Sector ship.Position ship.Velocity scene.Time dt titanium
        else StructureRules.none, []
    ship.Position <- ship.Position + effects.Carry * dt
    if effects.Drag > 0.0 then ship.Velocity <- ship.Velocity * max 0.0 (1.0 - effects.Drag * dt)
    if effects.Repair > 0.0 then ship.Hull <- min ship.MaxHull (ship.Hull + effects.Repair * dt)
    for e in events do
        match e with
        | ZoneEntered zone ->
            let title, text = StructureRules.notice zone scene.Time
            Hud.notify scene.Hud title text 5.0
        | LockerOpened p ->
            Salvage.spawn scene.Pickups p Salvage.FuelCellsKind StructureRules.LockerCells
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "NOTSPIND" "Zwei Brennstoffzellen · neu bestückt wird zur nächsten Schicht" 3.5
        | ShaftVented p ->
            Salvage.spawn scene.Pickups p Salvage.RichCryoOreKind StructureRules.VentOre
            Hud.notify scene.Hud "SCHACHTATEM · SOHLE DREIZEHN" "Der Schacht bläst aus · Erz treibt über dem Kopf" 4.0
        | ShaftHit ->
            Damage.ship scene.World ship StructureRules.VentDamage
            Hud.notify scene.Hud "GLUTSÄULE" "Mitten im Schachtatem · bei Gelb den Kreis räumen" 2.5
        | CagesSalvaged p ->
            Salvage.spawn scene.Pickups p Salvage.TitaniumScrapKind StructureRules.CageTitanium
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 1
            scene.SaveDirty <- true
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "FÖRDERKÖRBE GEHOBEN" "Alter Schrott und ein Fahrtenbuch aus der Gründerzeit" 4.0
        | Delivered (tonnes, stage, stageUp) ->
            scene.Cargo.Quantities.[titanIndex] <- max 0 (scene.Cargo.Quantities.[titanIndex] - tonnes)
            if scene.Cargo.Quantities.[titanIndex] = 0 then scene.Cargo.AvgCost.[titanIndex] <- 0.0
            let finished = stageUp && stage = StructureRules.Stages.Length
            let pay = tonnes * StructureRules.DeliverPrice + (if finished then StructureRules.CompletionBonus else 0)
            scene.Wallet.Credits <- scene.Wallet.Credits + pay
            scene.SaveDirty <- true
            let total = Discovery.mark StructureRules.BuildMark
            if stageUp then
                Sound.cargoPickup scene.Sound
                let text =
                    match stage with
                    | 1 -> "Das Gerüst steht wieder. Sieht man die Lampen? Die brennen für dich."
                    | 2 -> "Die Schweißer sind dran. Noch ein paar Tonnen, dann schwimmt der Kumpel."
                    | _ -> sprintf "Fertig. Kumpel Anton liegt wieder auf Kiel. Hier flicken wir dich ab jetzt umsonst. +%d CR Abschluss." StructureRules.CompletionBonus
                Hud.notify scene.Hud (sprintf "BAUSTUFE %d/%d · KUMPEL ANTON" stage StructureRules.Stages.Length) (sprintf "%d t geliefert · +%d CR" total pay) 4.0
                Hud.showRadio scene.Hud "BAUKOLONNE ANTON" text 0 0.0 (max 7.0 (float text.Length / 16.0))
            else
                let next = StructureRules.Stages |> Array.tryFind (fun t -> t > total)
                let rest = match next with Some t -> sprintf " · noch %d t bis zur nächsten Stufe" (t - total) | None -> ""
                Hud.notify scene.Hud "ABGELIEFERT" (sprintf "+%d t Titanschrott · +%d CR%s" tonnes pay rest) 1.5

/// Erznester (NestRules): Ergiebigkeit am Schürflager, Nachschub zur neuen Schicht, reiche Ader.
let private updateNests (scene: Scene) dt =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let sector = if active then scene.Sector else -1
    let list = NestRules.nests (max 0 scene.Sector)
    for e in NestRules.update sector scene.World.Asteroids scene.World.Rng ship.Position scene.Time dt do
        match e with
        | NestEntered (i, share) ->
            let rich = if ShiftClock.RichNest = i then " Hier liegt die reiche Ader." else ""
            let hint =
                if sector = EchoLayout.sector then "Nach dem zwölften Ruf und der Pause kommt Nachschub, wenn du mehr als 1,2 km weg bist."
                else "Zur neuen Schicht legen die Schürfer Erz nach, solange hier keiner schießt."
            Hud.notify scene.Hud (sprintf "%s · ERGIEBIG %d %%" (list.[i].Name.ToUpperInvariant()) (int (round (share * 100.0))))
                (hint + rich) 5.0
        | NestsRenewed added ->
            scene.SaveDirty <- true
            let names = added |> Array.mapi (fun i n -> if n > 0 then Some list.[i].Name else None) |> Array.choose id
            Hud.notify scene.Hud (if sector = EchoLayout.sector then "NEUER UMLAUF" else "SCHICHTWECHSEL") ("Neues Erz in " + String.concat ", " names) 4.0
        | RichVein (i, _) ->
            scene.SaveDirty <- true
            let callsign, text =
                if sector = EchoLayout.sector then "SCHÜRFKUTTER BASALT", list.[i].Name + " hat eine frische Ader. Haltet euch ans Bernsteinlicht."
                else NestRules.veinCall list.[i] (ShiftClock.cycleIndex scene.Time)
            Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))

/// Ausreißer (Outliers): Mutterader, schweigendes Totfeld, fremdes Signal; je Schicht gewürfelt.
/// Umlauf der Herde (HerdCycle): Eisschleppe an den Nestern, Kalben am Scheitel.
let private updateHerdCycle (scene: Scene) =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let radio (callsign: string) (text: string) =
        Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
    for e in HerdCycle.update (if active then scene.Sector else -1) scene.World.Asteroids scene.World.Rng scene.DriftCentre do
        match e with
        | HerdPassedNest (nest, added) when added > 0 ->
            scene.SaveDirty <- true
            let name = (NestRules.nests scene.Sector).[nest].Name
            radio "SCHLEPPER GRAUE LIESE" (sprintf "Die Herde zieht am Nest %s vorbei. Da bleibt immer Eis hängen, und im Eis steckt Erz. %d frische Brocken, schätz ich." name added)
        | HerdPassedNest _ -> ()
        | HerdCalved _ ->
            scene.SaveDirty <- true
            radio "VERMESSER LOT UND LAGE" "Die Herde kalbt am Scheitel. Eine dicke Scholle ist abgebrochen und treibt nach außen weg, Bernstein im Eis. Liegt da jetzt still, neben dem Strom."

let private updateOutliers (scene: Scene) =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let radio (callsign: string) (text: string) =
        Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
    for e in Outliers.update (if active then scene.Sector else -1) scene.World.Asteroids ship.Position scene.Time do
        match e with
        | OutlierBegins kind ->
            scene.SaveDirty <- true
            let callsign, text = Outliers.beginCall kind
            radio callsign text
        | CalmVisited ->
            Salvage.spawn scene.Pickups (ship.Position + Quat.forward ship.Rotation * 60.0) Salvage.PlasmaCoresKind Outliers.CalmCores
            Hud.notify scene.Hud "STILLER HUND" "Das Feld schweigt · lose Plasmakerne treiben zwischen den Brocken" 4.0
        | ForeignFound p ->
            scene.SaveDirty <- true
            scene.Wallet.Credits <- scene.Wallet.Credits + Outliers.ForeignReward
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 2
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "FREMDES SIGNAL" (sprintf "Keine Kennung, kein Hersteller · +%d CR für die Peilung" Outliers.ForeignReward) 4.5
            radio "DISPO KESTREL" "Die Boje ist weg, sagst du? Einfach erloschen? Dann schreiben wir's unter »ungeklärt« ins Logbuch. Die Daten nehmen wir trotzdem."

let internal advance (scene: Scene) dt =
    updateDeadField scene
    updateHerdAndComet scene dt
    updateStructures scene dt
    updateNests scene dt
    updateOutliers scene
    updateHerdCycle scene
