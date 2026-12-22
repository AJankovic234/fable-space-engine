module SpaceEngine.LocalFlight

open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.SurveyFlight

let internal tryRecoverWreck (scene: Scene) dt scan flightStart =
    let ship = scene.World.Player
    updateWreckVoices scene dt
    let siteUsed = updateDiscovery scene dt scan flightStart
    GuetselFlight.advance scene dt
    if OfenhausenFlight.advance scene dt (scan && not siteUsed) || siteUsed then true
    elif not (scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scan) then false
    else
        match WreckFields.nearest (WreckFields.forSector scene.Sector) ship.Position with
        | None -> false
        | Some site ->
            let stock = WreckFields.remaining scene.WreckSalvage site
            // Wer birgt, solange das Wrack noch sendet, kappt den Sender und nimmt dessen Block mit.
            let cut = WreckFields.hasLoot stock && WreckVoices.cutIfSending stock.Id
            let stock = if cut then { stock with Titanium = stock.Titanium + WreckVoices.CutBonus } else stock
            if cut then
                scene.WreckSalvage <- Map.add stock.Id stock scene.WreckSalvage
                scene.SaveDirty <- true
                Hud.notify scene.Hud "NOTRUF GEKAPPT" (sprintf "Senderblock als Schrott: +%d t Titan am Wrack." WreckVoices.CutBonus) 3.0
            let remaining, titanium, missiles =
                WreckFields.recover scene.Cargo (Missiles.ReserveCapacity - scene.Missiles.Reserve) stock
            if titanium > 0 || missiles > 0 then
                scene.WreckSalvage <- Map.add stock.Id remaining scene.WreckSalvage
                scene.Missiles.Reserve <- scene.Missiles.Reserve + missiles
                scene.Hud.MissileReserve <- scene.Missiles.Reserve
                scene.SaveDirty <- true
                let found =
                    [ if titanium > 0 then yield sprintf "+%d t Titanschrott" titanium
                      if missiles > 0 then yield sprintf "+%d Abfangraketen" missiles ]
                let detail = String.concat " · " found
                Hud.notify scene.Hud "BERGUNG ABGESCHLOSSEN" detail 3.4
                Sound.cargoPickup scene.Sound
            elif WreckFields.hasLoot stock then
                let detail =
                    if stock.Titanium > 0 && stock.Missiles > 0 then "Frachtraum und Raketenreserve voll."
                    elif stock.Titanium > 0 then "Frachtraum voll."
                    else "Raketenreserve voll."
                Hud.notify scene.Hud "BERGUNG" detail 2.5
            else Hud.notify scene.Hud "BERGUNG" "Dieses Wrack ist bereits leer." 2.5
            true

let private poiContact (scene: Scene) (site: SectorPoi.Site) contact =
    let record log =
        scene.Poi <- log
        scene.SaveDirty <- true
        clearArchiveScan scene
    match contact with
    | SectorPoi.OutOfRange -> false
    | SectorPoi.FirstReading log ->
        record log
        Sound.scannerPing scene.Sound
        Hud.notify scene.Hud site.Name "Westpeilung gespeichert. Zum türkisfarbenen Ostempfänger fliegen und mit G messen." 5.
        true
    | SectorPoi.Completed log ->
        record log
        Economy.earn scene.Wallet site.Fee false
        Sound.tradeConfirm scene.Sound
        Hud.notify scene.Hud site.Name (sprintf "+%d CR · %s" site.Fee site.Report) 6.
        true
    | SectorPoi.Advice hint ->
        clearArchiveScan scene
        Hud.notify scene.Hud site.Name hint 4.
        true

let internal tryScanPoi (scene: Scene) scan =
    let ship = scene.World.Player
    scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scan &&
    (SectorPoi.bySector.[scene.Sector] |> Array.exists (fun site ->
        SectorPoi.scan scene.Poi site ship.Position (Vec3.length ship.Velocity) scene.Cargo |> poiContact scene site))

let internal updatePoiCrossing (scene: Scene) =
    let ship = scene.World.Player
    if scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
        for site in SectorPoi.bySector.[scene.Sector] do
            match SectorPoi.flight scene.Poi site ship.PrevPosition ship.Position ship.Radius with
            | SectorPoi.OutOfRange -> ()
            | contact -> poiContact scene site contact |> ignore

let internal updateArchiveScan (scene: Scene) dt scan =
    let sector = sectorIndex scene
    let kind = (currentSector scene).Outpost.Kind
    let ship = scene.World.Player
    if not ship.Alive then
        if scene.ArchiveScan.IsSome then clearArchiveScan scene
    elif scan then
        let source = archivePosition scene sector
        let bonus = Research.bonusScanRange scene.Research
        let radius = RelicArchive.range scene.Pilot + bonus
        let echo = Recovery.scan scene.Pilot sector bonus ship.Position source
        scene.ArchiveScan <- Some { Echo = echo; Elapsed = 0.0 }
        Sound.receiver scene.Sound -1.0
        Sound.scannerPing scene.Sound
        if echo <> NoEcho then scene.SaveDirty <- true
        let exploring = scene.Trading && scene.Sortie.Role = 0
        let log, fee =
            if exploring then OuterRoutes.survey sector ship.Position scene.OuterFlight
            else scene.OuterFlight, 0
        if fee > 0 then
            scene.OuterFlight <- log
            Economy.earn scene.Wallet fee false
            scene.SaveDirty <- true
            Sound.printerTick scene.Sound
            let s = OuterRoutes.sites.[sector]
            let credit = if (match echo with NewRecording _ -> true | _ -> false) then " · +1 Stack-Punkt" else ""
            let report =
                if sector = 7 then
                    let crate = ship.Position + Quat.forward ship.Rotation * 22.
                    Salvage.spawn scene.Pickups crate Salvage.PlasmaCoresKind 2
                    Salvage.spawn scene.Pickups crate Salvage.NavDataKind 1
                    "Frachtregister gesichert. Zwei Plasmakerne und ein Nav-Datensatz sind zur Bergung freigegeben."
                elif fee > s.Fee then OuterRoutes.chartReport
                else s.Report
            Hud.showRecovery s.Name (sprintf "Außenfund kartiert · +%d CR%s" fee credit) report 1.
        else
          match echo with
          | NoEcho when exploring ->
            let s = OuterRoutes.sites.[sector]
            scene.OuterFlight <- { scene.OuterFlight with Tracking = true }
            scene.SaveDirty <- true
            let _,hint = OuterRoutes.bearing sector ship.Position scene.OuterFlight
            let status = if scene.OuterFlight.Engaged then "Gefechtskontakt · Abstand gewinnen oder Rotte vertreiben"
                         elif OuterRoutes.has log.Finds sector then "Position im Fundarchiv"
                         else "Peilung im Cockpit · G für Nahaufnahme"
            Hud.showRecovery ("Außenband · " + s.Guide) status hint 0.25
          | NoEcho ->
            Hud.showRecovery "Kein Archivecho" (sprintf "Scanradius %d m" (int radius)) "Versuche es an einer anderen Stelle im Stationsanflug." 0.0
          | KnownRecording distance | NewRecording distance ->
            let status =
                match echo with
                | NewRecording _ ->
                    scene.SaveDirty <- true
                    Sound.printerTick scene.Sound
                    "+1 Stack-Punkt · Bericht am Dock"
                | _ -> "Bereits im Fundarchiv"
            let detail =
                if exploring && not (OuterRoutes.has log.Finds sector) then
                    scene.OuterFlight <- { scene.OuterFlight with Tracking = true }
                    OuterRoutes.sites.[sector].Approach
                else snd RelicArchive.entries.[sector]
            Hud.showRecovery (fst RelicArchive.entries.[sector]) (sprintf "Echo auf %d m · %s" (int (round distance)) status)
                detail (1.0 - distance / radius)
    else
        match scene.ArchiveScan with
        | Some scan ->
            scan.Elapsed <- scan.Elapsed + dt
            if scan.Elapsed >= Recovery.readoutDuration then clearArchiveScan scene
            elif kind = FrontierBazaar && scan.Echo <> NoEcho then Sound.receiver scene.Sound 1.0
        | None -> ()
