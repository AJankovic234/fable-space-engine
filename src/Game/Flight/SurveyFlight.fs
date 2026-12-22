module SpaceEngine.SurveyFlight

open SpaceEngine.SceneState
open SpaceEngine.FlightState

/// Notrufe der Wracks: Aufzeichnung in Reichweite, Meldung beim ersten Empfang und beim Sichern.
let internal updateWreckVoices (scene: Scene) dt =
    let ship = scene.World.Player
    if scene.Trading && ship.Alive && scene.Sortie.Role = 0 then
        match WreckVoices.update (WreckFields.forSector scene.Sector) ship.Position dt with
        | Some (WreckVoices.Heard site) ->
            let call = WreckVoices.calls.[site.Stock.Id]
            Hud.notify scene.Hud ("NOTRUF · " + call.Ship) ("„" + call.Line + "“") 7.0
        | Some (WreckVoices.Secured site) ->
            let call = WreckVoices.calls.[site.Stock.Id]
            scene.SaveDirty <- true
            Hud.notify scene.Hud "STIMME GESICHERT" (call.Speaker + " steht jetzt im Archiv.") 4.0
        | None -> ()

/// Lebenszyklus der Orte (Discovery): bemerken, peilen, benennen, vermessen.
let internal movingContact (scene: Scene) sector =
    if sector = 1 then Some (HeatRules.leadCrucible scene.Time)
    elif sector = EchoLayout.sector then Some (EchoCycle.courier scene.Time)
    elif sector = ThetaLayout.sector then Some (ThetaCycle.probe scene.Time)
    elif sector = KeplerLayout.sector then Some (KeplerRules.unit00GuidePos scene.Time)
    elif sector = NordermuendLayout.sector then Some (let p, _, _ = NordermuendCycle.convoyPose scene.Time in p)
    elif sector = MuensterwallLayout.sector then Some (let p, _, _ = MuensterwallCycle.westfaliaPose scene.Time in p)
    else scene.DriftCentre

let internal updateDiscovery (scene: Scene) dt scan flightStart =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let echoActive = active && scene.Sector = EchoLayout.sector
    let keplerActive = active && scene.Sector = KeplerLayout.sector
    let nordermuendActive = active && scene.Sector = NordermuendLayout.sector
    let muensterwallActive = active && scene.Sector = MuensterwallLayout.sector
    let thetaActive = active && scene.Sector = ThetaLayout.sector
    if not thetaActive && scene.Hud.Theta.IsSome then
        scene.Hud.Theta <- None
        ThetaRules.reset ()
    if not echoActive then
        if scene.Hud.EchoActive then EchoRules.reset ()
        scene.Hud.EchoActive <- false
    if not keplerActive then
        scene.Hud.KeplerActive <- false
        scene.Hud.KeplerTelescope <- ""
        scene.Hud.KeplerFrost <- 0.0
        scene.Hud.KeplerGlint <- 0.0
    if not nordermuendActive then
        scene.Hud.NordermuendActive <- false
        scene.Hud.NordermuendWaveFlash <- false
        scene.Hud.NordermuendNote <- ""
        scene.Hud.NordermuendContractTitle <- ""
    if not muensterwallActive then
        scene.Hud.MuensterwallActive <- false
        scene.Hud.MuensterwallNote <- ""
        scene.Hud.MuensterwallContractTitle <- ""
        scene.Hud.MuensterwallForecast <- ""
        scene.Hud.MuensterwallShower <- 0.0
        scene.Hud.MuensterwallSheltered <- false
    if active then
        let offer = if sectorOps.Active || sectorOps.Sector <> scene.Sector then None else sectorOps.Current
        if Discovery.updateSignal offer ship.Position (Quat.forward ship.Rotation) dt then
            match offer with
            | Some op ->
                scene.SaveDirty <- true
                Sound.scannerPing scene.Sound
                Hud.notify scene.Hud op.Title (op.Detail + " · " + string (int (Vec3.distance op.Position ship.Position)) + " m") 5.0
            | None -> ()
        let forward = Quat.forward ship.Rotation
        let mutable receipt = ""
        let mutable fold = None
        let giveData amount extra message =
            if message <> "" || amount > 0 then
                scene.SaveDirty <- true
                let loaded = TradeSystem.loadSalvage scene.Cargo CommodityId.NavData amount
                let credit = (amount-loaded)*35
                scene.Wallet.Credits <- scene.Wallet.Credits + extra + credit
                receipt <-
                    if amount = 0 then message
                    else
                        let prefix = if message = "" then "" else message + " · "
                        if credit = 0 then sprintf "%s%d Nav-Daten geladen" prefix loaded
                        else sprintf "%s%d NAV geladen · Rest für %d CR verkauft" prefix loaded credit
                Sound.scannerPing scene.Sound
        let events, consumed =
            if echoActive then
                let effect = EchoRules.update ship.Position ship.Velocity scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan flightStart forward
                scene.Hud.EchoActive <- true
                scene.Hud.EchoNote <- effect.Note
                scene.Hud.EchoWarning <- effect.Warning
                scene.Hud.EchoTime <- scene.Time
                ship.Shield <- max 0. (min ship.MaxShield (ship.Shield + effect.Shield * dt))
                ship.Hull <- min ship.MaxHull (ship.Hull + effect.Hull * dt)
                ship.Position <- ship.Position + Vec3.unitZ * (effect.CarryZ * dt)
                if effect.Outlier then
                    Hud.showRadio scene.Hud "BOJENWART NACHHALL" "Der Verstärker ist durch. Ein Umlauf ohne Spitzen. Die Patrouille sendet ihre Flugpläne jetzt dreifach." 0 0. 9.
                giveData effect.NavData effect.Extra effect.Message
                Discovery.updateEcho ship.Position forward scene.Time dt effect.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "stimmen-schuerfer" <> Sending), effect.Consumed
            elif scene.Sector = HerrfortSites.sector then
                let events, used, message =
                    HerrfortFlight.survey flightStart ship.Position forward (Vec3.length ship.Velocity)
                        scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan
                receipt <- message
                events, used
            elif scene.Sector = EissenSites.sector then
                let events, used, message =
                    EissenFlight.survey flightStart ship.Position forward (Vec3.length ship.Velocity)
                        scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan scene.Cargo
                receipt <- message
                events, used
            elif scene.Sector = RimSites.dortmond then
                let events, used, message =
                    DortmondFlight.survey flightStart ship forward (Vec3.length ship.Velocity)
                        scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan scene.Cargo
                receipt <- message
                events, used
            elif scene.Sector = RimSites.bielefehlt then
                let events, used, message, jump =
                    BielefehltFlight.survey flightStart ship forward (Vec3.length ship.Velocity)
                        scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1) scan scene.Cargo scene.Sound
                receipt <- message
                fold <- jump
                events, used
            elif thetaActive then
                let effect =
                    ThetaRules.update ship.Position ship.Velocity scene.Time dt (PilotSkills.level scene.Pilot 0 >= 1)
                        scan flightStart ship.Rotation ship.Controls.Brake ship.Shield
                scene.Hud.Theta <- Some effect
                scene.Hud.ThetaTime <- scene.Time
                if effect.Shield <> 0. then
                    ship.Shield <- max 0. (min ship.MaxShield (ship.Shield + effect.Shield * dt))
                if effect.Hull > 0. then ship.Hull <- min ship.MaxHull (ship.Hull + effect.Hull * dt)
                ship.Velocity <- ship.Velocity + effect.Pull * dt + effect.Impulse
                if effect.ShieldCost>0. then ship.Shield <- ship.Shield-effect.ShieldCost
                if effect.Cool then
                    ship.Systems.Heat <- 0.
                    ship.Systems.Hot <- false
                    ship.FireCooldown <- 0.
                giveData effect.NavData effect.Extra effect.Message
                Discovery.updateTheta ship.Position forward scene.Time dt effect.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "baender-horchpod" <> Sending), effect.Consumed
            elif keplerActive then
                let hasPhase = Research.has scene.Research Research.PhaseRailgun
                let hasMirror = Research.has scene.Research Research.TradeMatrix
                // Live-Treffer eigener Laser-/Railgun-Bolzen an Frost-Siegeln, Platten, Prismen & UNIT-00
                let lasers = scene.World.Lasers
                let mutable li = lasers.Count - 1
                while li >= 0 do
                    if lasers.Team.[li] = byte Team.Player then
                        let o = li * LaserPool.Stride
                        let hitPos = Vec3(float lasers.Data.[o], float lasers.Data.[o + 1], float lasers.Data.[o + 2])
                        let smsg, scr, sti, snav, _ = KeplerRules.registerShot hitPos hasPhase scene.Time
                        if smsg <> "" then
                            lasers.Data.[o + 10] <- 0.0f
                            scene.SaveDirty <- true
                            scene.Wallet.Credits <- scene.Wallet.Credits + scr
                            if sti > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap sti |> ignore
                            if snav > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData snav |> ignore
                            Sound.scannerPing scene.Sound
                            receipt <- smsg
                    li <- li - 1
                let tiHave = TradeSystem.quantityOf scene.Cargo CommodityId.TitaniumScrap
                let coreHave = TradeSystem.quantityOf scene.Cargo CommodityId.PlasmaCores
                let kfx = KeplerRules.update ship.Position ship.Velocity scene.Time dt hasMirror hasPhase tiHave coreHave scan
                scene.Hud.KeplerActive <- true
                scene.Hud.KeplerScan <- KeplerRules.ScanStress
                scene.Hud.KeplerNote <- kfx.Note
                scene.Hud.KeplerWarning <- kfx.Warning
                scene.Hud.KeplerFrost <- kfx.Frost
                scene.Hud.KeplerGlint <- kfx.Glint
                scene.Hud.KeplerPass <- KeplerRules.hasFlag KeplerRules.BitPassActive
                scene.Hud.KeplerTime <- scene.Time
                scene.Hud.KeplerIced <- KeplerRules.LaserIced && not hasPhase
                scene.Hud.KeplerTelescope <- kfx.TelescopeHint
                // Echte Vereisung im Eis-Drydock: bremst die eigene Feuerrate auf 1 Schuss/s (außer Phasen-Railgun).
                if KeplerRules.LaserIced && not hasPhase && ship.FireCooldown > 0.0 && ship.FireCooldown < 1.0 then
                    ship.FireCooldown <- 1.0
                if kfx.WarningFlash then
                    ship.ShieldFlash <- 1.0
                    scene.Hud.DamageFlash <- max scene.Hud.DamageFlash 0.55
                if kfx.Shield <> 0.0 then
                    ship.Shield <- max 0.0 (min ship.MaxShield (ship.Shield + kfx.Shield))
                if kfx.ShieldOvercharge > 0.0 then
                    ship.Shield <- min (ship.MaxShield * 1.25) (max ship.Shield (ship.MaxShield + kfx.ShieldOvercharge))
                if kfx.OverdriveBonus > 0.0 then
                    ship.Overdrive <- max ship.Overdrive kfx.OverdriveBonus
                if kfx.HullRepair > 0.0 then
                    ship.Hull <- min ship.MaxHull (ship.Hull + kfx.HullRepair * dt)
                if Vec3.lengthSq kfx.Impulse > 1e-4 then
                    ship.Velocity <- ship.Velocity + kfx.Impulse * dt
                if kfx.GlideBoost then
                    ship.Velocity <- ship.Velocity * (1.0 + 0.08 * dt)
                if kfx.ConsumeTitanium > 0 then
                    let idxTi = int CommodityId.TitaniumScrap
                    scene.Cargo.Quantities.[idxTi] <- max 0 (scene.Cargo.Quantities.[idxTi] - kfx.ConsumeTitanium)
                if kfx.ConsumeCores > 0 then
                    let idxCore = int CommodityId.PlasmaCores
                    scene.Cargo.Quantities.[idxCore] <- max 0 (scene.Cargo.Quantities.[idxCore] - kfx.ConsumeCores)
                if kfx.Credits > 0 || kfx.Titanium > 0 || kfx.Cores > 0 || kfx.FuelCells > 0 || kfx.NavData > 0 then
                    scene.SaveDirty <- true
                    scene.Wallet.Credits <- scene.Wallet.Credits + kfx.Credits
                    if kfx.Titanium > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap kfx.Titanium |> ignore
                    if kfx.Cores > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.PlasmaCores kfx.Cores |> ignore
                    if kfx.FuelCells > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.FuelCells kfx.FuelCells |> ignore
                    if kfx.NavData > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData kfx.NavData |> ignore
                    Sound.cargoPickup scene.Sound
                if kfx.RadioText <> "" then
                    Hud.showRadio scene.Hud kfx.RadioCall kfx.RadioText 0 0.0 (max 7.0 (float kfx.RadioText.Length / 16.0))
                if kfx.Message <> "" then
                    receipt <- kfx.Message
                Discovery.updateKepler ship.Position forward scene.Time dt kfx.Survey (KeplerRules.unit00GuidePos scene.Time), kfx.Consumed
            elif nordermuendActive then
                let nfx = NordermuendRules.update ship.Position ship.Velocity scene.Time dt ship.Controls.Fire ship.Controls.Boost scan (PilotSkills.level scene.Pilot 0 >= 1)
                scene.Hud.NordermuendActive <- true
                scene.Hud.NordermuendTime <- scene.Time
                scene.Hud.NordermuendNote <- nfx.Note
                scene.Hud.NordermuendWarning <- nfx.Warning
                scene.Hud.NordermuendStatus <- nfx.StatusText
                scene.Hud.NordermuendStatusColor <- NordermuendRules.statusColor ()
                scene.Hud.NordermuendHandlot <- nfx.HandlotActive
                scene.Hud.NordermuendDrift <- nfx.HandlotVec
                scene.Hud.NordermuendWaveFlash <- nfx.WaveFlash
                match NordermuendRules.ActiveContract with
                | Some c ->
                    scene.Hud.NordermuendContractTitle <- c.Title
                    scene.Hud.NordermuendContractDetail <- c.Detail
                    scene.Hud.NordermuendContractLeft <- c.Deadline - scene.Time
                | None ->
                    scene.Hud.NordermuendContractTitle <- ""
                    scene.Hud.NordermuendContractDetail <- ""
                    scene.Hud.NordermuendContractLeft <- 0.0
                if Vec3.lengthSq nfx.Drift > 1e-4 then
                    ship.Position <- ship.Position + nfx.Drift * dt
                if Vec3.lengthSq nfx.Impulse > 1e-4 then
                    ship.Velocity <- ship.Velocity + nfx.Impulse * dt
                if nfx.ShieldDelta <> 0.0 then
                    ship.Shield <- max 0.0 (min ship.MaxShield (ship.Shield + nfx.ShieldDelta))
                if nfx.BoostFill then
                    ship.Boost <- min 1.0 (ship.Boost + 0.55 * dt)
                if nfx.HornCue then Sound.capitalHornAt scene.Sound ship.Position
                if nfx.BellCue then Sound.scannerPing scene.Sound
                if nfx.WaveFlash then
                    ship.ShieldFlash <- 0.9
                    scene.Hud.DamageFlash <- max scene.Hud.DamageFlash 0.35
                if nfx.Credits > 0 || nfx.Ore > 0 || nfx.Titanium > 0 || nfx.Cores > 0 || nfx.FuelCells > 0
                   || nfx.Consumer > 0 || nfx.Electronics > 0 || nfx.NavData > 0 then
                    scene.SaveDirty <- true
                    scene.Wallet.Credits <- scene.Wallet.Credits + nfx.Credits
                    if nfx.Ore > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.CryoOre nfx.Ore |> ignore
                    if nfx.Titanium > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap nfx.Titanium |> ignore
                    if nfx.Cores > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.PlasmaCores nfx.Cores |> ignore
                    if nfx.FuelCells > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.FuelCells nfx.FuelCells |> ignore
                    if nfx.Consumer > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.ConsumerGoods nfx.Consumer |> ignore
                    if nfx.Electronics > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.Electronics nfx.Electronics |> ignore
                    if nfx.NavData > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData nfx.NavData |> ignore
                    Sound.cargoPickup scene.Sound
                if nfx.RadioText <> "" then
                    Hud.showRadio scene.Hud nfx.RadioCall nfx.RadioText 0 0.0 (max 7.0 (float nfx.RadioText.Length / 16.0))
                if nfx.Message <> "" then
                    receipt <- nfx.Message
                Discovery.updateNordermuend ship.Position forward scene.Time dt nfx.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "nordermuend-kormoran" <> Sending), nfx.Consumed
            elif muensterwallActive then
                let mfx = MuensterwallRules.update ship.Position ship.Velocity scene.Time dt ship.Controls.Fire ship.Controls.Boost scan (PilotSkills.level scene.Pilot 0 >= 1) (Research.has scene.Research Research.DeepSensors)
                scene.Hud.MuensterwallActive <- true
                scene.Hud.MuensterwallTime <- scene.Time
                scene.Hud.MuensterwallNote <- mfx.Note
                scene.Hud.MuensterwallWarning <- mfx.Warning
                scene.Hud.MuensterwallStatus <- mfx.StatusText
                scene.Hud.MuensterwallStatusColor <- MuensterwallRules.statusColor ()
                scene.Hud.MuensterwallShower <- mfx.Shower
                scene.Hud.MuensterwallSheltered <- mfx.Sheltered
                scene.Hud.MuensterwallForecast <- mfx.ForecastText
                match MuensterwallRules.ActiveContract with
                | Some c ->
                    scene.Hud.MuensterwallContractTitle <- c.Title
                    scene.Hud.MuensterwallContractLeft <- c.Deadline - scene.Time
                | None ->
                    scene.Hud.MuensterwallContractTitle <- ""
                    scene.Hud.MuensterwallContractLeft <- 0.0
                if Vec3.lengthSq mfx.Drift > 1e-4 then
                    ship.Position <- ship.Position + mfx.Drift * dt
                if Vec3.lengthSq mfx.Impulse > 1e-4 then
                    ship.Velocity <- ship.Velocity + mfx.Impulse * dt
                if mfx.ShieldDelta <> 0.0 then
                    ship.Shield <- max 0.0 (min ship.MaxShield (ship.Shield + mfx.ShieldDelta))
                if mfx.HullDelta <> 0.0 then
                    ship.Hull <- max 0.0 (min ship.MaxHull (ship.Hull + mfx.HullDelta))
                if mfx.CoolingBoost > 1.0 then
                    ship.Boost <- min 1.0 (ship.Boost + (mfx.CoolingBoost - 1.0) * 0.16 * dt)
                if mfx.HornCue then Sound.capitalHornAt scene.Sound ship.Position
                if mfx.BellCue then Sound.scannerPing scene.Sound
                if mfx.Credits > 0 || mfx.Ore > 0 || mfx.Titanium > 0 || mfx.Cores > 0
                   || mfx.Oxygen > 0 || mfx.Rations > 0 || mfx.MedSupplies > 0
                   || mfx.Consumer > 0 || mfx.Electronics > 0 || mfx.SpareParts > 0 || mfx.NavData > 0 then
                    scene.SaveDirty <- true
                    scene.Wallet.Credits <- scene.Wallet.Credits + mfx.Credits
                    if mfx.Ore > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.CryoOre mfx.Ore |> ignore
                    if mfx.Titanium > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.TitaniumScrap mfx.Titanium |> ignore
                    if mfx.Cores > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.PlasmaCores mfx.Cores |> ignore
                    if mfx.Oxygen > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.Oxygen mfx.Oxygen |> ignore
                    if mfx.Rations > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.Rations mfx.Rations |> ignore
                    if mfx.MedSupplies > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.MedSupplies mfx.MedSupplies |> ignore
                    if mfx.Consumer > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.ConsumerGoods mfx.Consumer |> ignore
                    if mfx.Electronics > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.Electronics mfx.Electronics |> ignore
                    if mfx.SpareParts > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.SpareParts mfx.SpareParts |> ignore
                    if mfx.NavData > 0 then TradeSystem.loadSalvage scene.Cargo CommodityId.NavData mfx.NavData |> ignore
                    Sound.cargoPickup scene.Sound
                if mfx.RadioText <> "" then
                    Hud.showRadio scene.Hud mfx.RadioCall mfx.RadioText 0 0.0 (max 7.0 (float mfx.RadioText.Length / 16.0))
                if mfx.Message <> "" then
                    receipt <- mfx.Message
                Discovery.updateMuensterwall ship.Position forward scene.Time dt mfx.Survey scene.Poi scene.OuterFlight.Finds
                    (WreckVoices.state "muensterwall-friedensbote" <> Sending), mfx.Consumed
            else
                Discovery.updateFlight scene.Sector ship.Position forward (movingContact scene scene.Sector) dt
                    (Vec3.length ship.Velocity) HeatRules.Heat scene.Time scan
        let homeCall =
            if echoActive then "FUNKERIN MERLE"
            elif scene.Sector = HerrfortSites.sector then HerrfortFlight.homeCall
            elif scene.Sector = EissenSites.sector then EissenFlight.homeCall
            elif scene.Sector = RimSites.dortmond then DortmondFlight.homeCall
            elif scene.Sector = RimSites.bielefehlt then BielefehltFlight.homeCall
            elif thetaActive then "BANDKAMMER THETA"
            elif keplerActive then "HAFENLEITUNG KEPLER-07"
            elif nordermuendActive then "HAUPTKAI KRONWERK"
            elif muensterwallActive then "KANALHAFEN SPEICHERSTIEGE"
            elif scene.Sector = 1 then "HÜTTENLEITSTAND" else "DISPO KESTREL"
        let radio (callsign: string) (text: string) =
            Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
        for e in events do
            scene.SaveDirty <- true
            match e with
            | PlaceNoticed _ -> ()
            | PlaceNamed place ->
                Sound.scannerPing scene.Sound
                Hud.notify scene.Hud "PEILUNG" (Discovery.name place + " · noch nicht vermessen") 3.0
            | PlaceExamined (place, wasLead) ->
                if scene.Poi.SurveyPin = Some place.Key then
                    scene.Poi <- {scene.Poi with SurveyPin=None}
                if EchoRules.matchBills place.Key then
                    scene.Wallet.Credits <- scene.Wallet.Credits + 80
                    receipt <- "Abgleich Drift-9 und Pfandlager Helios · 80 CR zusätzlich"
                let examined, total = Discovery.progress scene.Sector
                let survey = sprintf "%s %d/%d vermessen" (currentSector scene).Name examined total
                let pay = place.Fee + (if wasLead then Discovery.LeadBonus else 0)
                if pay > 0 then
                    scene.Wallet.Credits <- scene.Wallet.Credits + pay
                    Sound.cargoPickup scene.Sound
                    let what = if wasLead then "Prämie mit Spuraufschlag" else "Vermessungsprämie"
                    Hud.notify scene.Hud "ORT VERMESSEN" (sprintf "%s · +%d CR %s · %s" (Discovery.name place) pay what survey) 4.0
                elif not echoActive && not thetaActive then
                    // Auf Drift-9 hat die Flugaufgabe gerade ihre eigene Quittung gezeigt.
                    Hud.notify scene.Hud "ORT ERFASST" (Discovery.name place + " · " + survey) 3.5
                // Erreichen löst immer einen Funkspruch aus; mit neuer Spur kommt er bei LeadSet.
                let followed = events |> List.exists (function LeadSet (_, Some after) -> after.Key = place.Key | _ -> false)
                if not followed then radio homeCall place.Report
            | LeadSet (lead, after) ->
                let callsign, text = Discovery.leadCall lead after (Discovery.roll ())
                radio callsign text
        if receipt <> "" then
            let survey = events |> List.tryPick (function
                | PlaceExamined (p,lead) -> Some (p.Fee + (if lead then Discovery.LeadBonus else 0))
                | _ -> None)
            let title =
                match survey with
                | Some n -> sprintf "VERMESSEN · +%d CR" n
                | None when thetaActive -> "RELAIS THETA"
                | None when scene.Sector = HerrfortSites.sector || scene.Sector = EissenSites.sector ||
                            RimSites.contains scene.Sector -> homeCall
                | None -> "HAFENBAND"
            Hud.notify scene.Hud title receipt 5.
        match Adventures.active scene.Poi scene.Sector with
        | Some id ->
            let story = Adventures.stories.[scene.Sector]
            let step = Adventures.stage scene.Poi id
            let reached = events |> List.exists (function
                | PlaceExamined (p,_) ->
                    p.Key = story.First.Key || p.Key = story.Second.Key ||
                    (Adventures.pathOf id <> 0 && p.Key = (Adventures.branch id).Place.Key)
                | _ -> false)
            if reached then
                let prompt = if step = Adventures.Choose then " · F7 für die Entscheidung" else ""
                radio story.Name (Adventures.description id step + prompt)
            match Adventures.update scene.Poi scene.Sector flightStart ship.Position forward (Vec3.length ship.Velocity) scene.Time dt with
            | Adventures.Waiting -> ()
            | Adventures.Signal line ->
                Sound.scannerPing scene.Sound
                Hud.notify scene.Hud story.Name line 3.
            | Adventures.Finished (log,choice) ->
                scene.Poi <- log
                scene.SaveDirty <- true
                let pay = Adventures.reward choice
                Economy.earn scene.Wallet pay false
                Sound.tradeConfirm scene.Sound
                let extra = if Adventures.pathOf choice = 1 then " · Reparaturdienst freigeschaltet" else ""
                Hud.notify scene.Hud story.Name (sprintf "Abenteuer abgeschlossen · +%d CR%s" pay extra) 7.
                radio story.Name (Adventures.branch choice).Outcome
        | None -> ()
        // Erst nach der Auswertung lokaler Flugstrecken versetzen. Zwischen
        // den Falten darf keine fremde Torebene als durchflogen zählen.
        match fold with
        | Some key ->
            let point = VeilRules.arrival key
            ship.Position <- point
            ship.PrevPosition <- point
            ship.Rotation <- Quat.identity
            ship.PrevRotation <- ship.Rotation
            ship.Controls.Throttle <- 0.
            ship.Boost <- 0.
            ship.Velocity <- Vec3.zero
            Camera.snap scene.Camera point ship.Rotation
            Sound.jumpGate scene.Sound
            BielefehltRules.reset ()
            scene.SaveDirty <- true
            Hud.notify scene.Hud "FALTENSPRUNG" "Gegenöffnung voraus · Antrieb im Leerlauf" 3.
        | None -> ()
        consumed
    else
        OfenSurvey.reset ()
        false
