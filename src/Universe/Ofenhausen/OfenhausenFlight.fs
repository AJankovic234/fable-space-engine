module SpaceEngine.OfenhausenFlight

open SpaceEngine.SceneState
open SpaceEngine.FlightState

/// Ofenhausen (HeatRules / SlagCycle): Rumpfhitzelast, Abstich-Welle, Ruß-Blindheit,
/// Tiegel-Konvoi »Glutfluss«, Filterbank »Dritte Lunge«, Guss-Pfanne und Druckablass-Dilemma.
let internal advance (scene: Scene) dt scan =
    let ship = scene.World.Player
    let active = scene.Trading && ship.Alive && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off
    let titanIndex = int CommodityId.TitaniumScrap
    let medIndex = int CommodityId.MedSupplies
    let hasNullTakt = Research.has scene.Research Research.CapacitorCooling
    let hasDemodulator = PilotSkills.level scene.Pilot 0 >= 1
    let pumpDone = SectorPoi.doneAt scene.Poi SectorPoi.sites.[2]
    let effects, events =
        if active then
            HeatRules.update scene.Sector ship.Position ship.Velocity scene.Time dt
                scene.Cargo.Quantities.[titanIndex] scene.Cargo.Quantities.[medIndex]
                hasNullTakt hasDemodulator pumpDone scan
        else HeatRules.none, []
    scene.Hud.Heat <- if active && scene.Sector = HeatRules.Sector then HeatRules.Heat else 0.0
    scene.Hud.Smoke <- if active then effects.Smoke else 0.0
    scene.Hud.HeatNote <- if active then effects.HeatNote else ""
    if active && scene.Sector = HeatRules.Sector then
        ship.Position <- ship.Position + effects.Carry * dt
        if effects.LaserCoolBonus > 0.0 then
            ship.FireCooldown <- max 0.0 (ship.FireCooldown - dt * effects.LaserCoolBonus)
        elif effects.LaserHeatPenalty > 0.0 && ship.FireCooldown > 0.0 then
            ship.FireCooldown <- ship.FireCooldown + dt * effects.LaserHeatPenalty
        if effects.ShieldDrain > 0.0 then
            if ship.Shield > 0.0 then
                ship.Shield <- max 0.0 (ship.Shield - effects.ShieldDrain * dt)
            elif effects.HullDrain > 0.0 then
                // Hitzeschaden lässt mindestens 1 HP stehen: kein unfairer Soforttod abseits des Kampfs.
                ship.Hull <- max 1.0 (ship.Hull - effects.HullDrain * dt)
    let radio (callsign: string) (text: string) =
        Hud.showRadio scene.Hud callsign text 0 0.0 (max 7.0 (float text.Length / 16.0))
    let mutable consumed = false
    for e in events do
        match e with
        | OfenOutlierBegins kind ->
            scene.SaveDirty <- true
            match kind with
            | ColdTap ->
                radio "HÜTTENLEITSTAND" "Der Abstich fällt diese Schicht aus. Ofen kalt, Geysire still. Wer nach unten in die Brennkammer will, hat bis zum nächsten Ofengang Ruhe."
            | Overburn ->
                radio "SCHMELZER KALLE BRUNS" "Achtung, weiße Charge! Der Abstich brennt doppelt so weit. Wenn der Kram in der Zunge erstarrt, hol dir die Kerne, bevor's wieder kocht."
            | GhostShift _ ->
                radio "WERKSBARKASSE HENKELMANN" "Unten im Ruß klopft wieder ein Ventil, das auf keinem Plan steht. Blauweißes Licht. Die AETHER-Leute fragen nicht danach, also tu ich's auch nicht."
        | OfenZoneChanged (title, detail) ->
            Hud.notify scene.Hud title detail 4.5
        | GeyserHit ->
            Damage.ship scene.World ship HeatRules.GeyserDamage
            Hud.notify scene.Hud "ÜBERDRUCK-GEYSIR" "Heißer Ausbruch aus der Brennkammer · aus der Säule ziehen" 2.5
        | DrillVentHit ->
            Damage.ship scene.World ship 20.0
            Hud.notify scene.Hud "ABSTICH AM BOHRER" "Die Rinne flutet · in der Beschickung zurückkehren" 3.0
        | DrillPanReady p ->
            Salvage.spawn scene.Pickups (p + Vec3(0.0, 28.0, 0.0)) Salvage.PlasmaCoresKind 1
            Salvage.spawn scene.Pickups (p + Vec3(22.0, 18.0, 0.0)) Salvage.TitaniumScrapKind 1
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "GUSS-PFANNE FREI" "Ein Plasmakern und Titanschrott aus der Rinne" 4.0
        | ZungeCooled (p, double) ->
            Salvage.spawn scene.Pickups (p + Vec3(0.0, 48.0, 0.0)) Salvage.RichCryoOreKind (if double then 4 else 2)
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud (if double then "GOLDENE CHARGE ERSTARRT" else "KRUSTE GERISSEN") "Frisches Reicherz liegt über der Schlackenzunge" 4.0
        | CrucibleBonus p ->
            Salvage.spawn scene.Pickups (p + Quat.forward ship.Rotation * 35.0) Salvage.RichCryoOreKind 1
            Hud.notify scene.Hud "TIEGELKRUSTE" "Ein Stück Reicherz vom erkalteten Tiegelrand gelöst" 3.0
        | GhostValveFound p ->
            Discovery.setMark SlagCycle.GhostMark HeatRules.GhostDoneCycle
            scene.SaveDirty <- true
            scene.Wallet.Credits <- scene.Wallet.Credits + HeatRules.GhostReward
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 1
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "SCHWARZSCHICHT-BYPASS" (sprintf "Ungebuchte Leitung erfasst · +%d CR" HeatRules.GhostReward) 4.5
            radio "SCHMELZER KALLE BRUNS" "Lass das Ventil zu, Partner. Das ist unsere Notluft für Schacht neun. Hier, ein paar Daten als Dank für's Wegsehen."
        | SchachtEchoFound p ->
            Discovery.setMark HeatRules.SchachtEchoMark 1
            consumed <- true
            scene.SaveDirty <- true
            scene.Wallet.Credits <- scene.Wallet.Credits + HeatRules.EchoReward
            Salvage.spawn scene.Pickups p Salvage.NavDataKind 1
            Sound.scannerPing scene.Sound
            Hud.notify scene.Hud "RT-9-ECHO · SCHACHT 9" (sprintf "Stumme Schichtmarke im Ruß empfangen · +%d CR" HeatRules.EchoReward) 5.0
            radio "HÜTTENLEITSTAND" "Wie hast du das durch den Ruß gehört? Die Kennungen stehen seit Schacht neun nicht mehr in den Registern."
        | ValveReady _ ->
            Hud.notify scene.Hud "ÜBERDRUCK-VENTIL OFFEN" "Abstichfeld: [G] schnell abblasen (Plasmakern + Ruß) oder 6 s still halten (saubere Luft + Med-Modul)" 6.0
        | ValveBlasted (p, double) ->
            consumed <- true
            Salvage.spawn scene.Pickups (p + Vec3(0.0, 26.0, 0.0)) Salvage.PlasmaCoresKind (if double then 2 else 1)
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "VENTIL GESPRENGT" "Schnelle Plasmakerne · dichte Rußwolke für 20 s" 4.0
            radio "KUPFERBLOCK" "Hört mal auf, den Dreck nach oben zu jagen! Wir kriegen kaum noch Luft durch die Filter!"
        | ValveDiverted _ ->
            let loaded = TradeSystem.loadSalvage scene.Cargo CommodityId.MedSupplies 1
            let bonus = if loaded > 0 then HeatRules.ValveBonusCredits else HeatRules.ValveBonusCredits + 45
            scene.Wallet.Credits <- scene.Wallet.Credits + bonus
            scene.SaveDirty <- true
            Sound.cargoPickup scene.Sound
            Hud.notify scene.Hud "DRUCK UMGELEITET" (sprintf "Luft sauber gehalten · +%d CR%s" bonus (if loaded > 0 then " und 1 Med-Modul" else "")) 4.5
            radio "KUPFERBLOCK" "Danke dir. Diesmal hat oben im Block kein einziges Ventil gepfiffen. Ein Med-Paket lassen wir dir auf dem Rücklauf stehen."
        | FilterDelivered (kind, stage, stageUp) ->
            Discovery.setMark HeatRules.FilterMark HeatRules.FilterUnits
            let idx = if kind < 0 then medIndex else titanIndex
            scene.Cargo.Quantities.[idx] <- max 0 (scene.Cargo.Quantities.[idx] - 1)
            if scene.Cargo.Quantities.[idx] = 0 then scene.Cargo.AvgCost.[idx] <- 0.0
            let finished = stageUp && stage = HeatRules.FilterStages.Length
            let unitPay = if kind < 0 then HeatRules.FilterMedPrice else HeatRules.FilterTitaniumPrice
            let pay = unitPay + (if finished then HeatRules.FilterCompletionBonus else 0)
            scene.Wallet.Credits <- scene.Wallet.Credits + pay
            scene.SaveDirty <- true
            let total = Discovery.mark HeatRules.FilterMark
            if stageUp then
                Sound.cargoPickup scene.Sound
                let line =
                    match stage with
                    | 1 -> "Der erste Lüfter dreht sich wieder. Siehst du, wie der Dunst über der Hütte dünner wird?"
                    | 2 -> "Zweite Bank läuft. Der Kupferblock sagt, sie riechen zum ersten Mal seit Wochen Metall statt Rauch."
                    | _ -> sprintf "Alle drei Stufen online. Die AETHER-Tafel blinkt nicht mehr rot. +%d CR Abschluss." HeatRules.FilterCompletionBonus
                Hud.notify scene.Hud (sprintf "FILTERSTUFE %d/%d · DRITTE LUNGE" stage HeatRules.FilterStages.Length) (sprintf "%d Einheiten · +%d CR" total pay) 4.5
                radio "BAUKOLONNE DRITTE LUNGE" line
            else
                let next = HeatRules.FilterStages |> Array.tryFind (fun t -> t > total)
                let rest = match next with Some t -> sprintf " · noch %d bis zur nächsten Stufe" (t - total) | None -> ""
                let what = if kind < 0 then "Med-Modul" else "Titanschrott"
                Hud.notify scene.Hud "EINGESPEIST" (sprintf "+1 %s · +%d CR%s" what pay rest) 1.5
        | OverheatWarn ->
            Hud.notify scene.Hud "RUMPFTEMPERATUR KRITISCH" "Ins Oberdeck, hinter die Kühlsegel oder in den Tiegelschatten ziehen" 3.5
    consumed
