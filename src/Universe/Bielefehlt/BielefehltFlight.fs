namespace SpaceEngine

[<RequireQualifiedAccess>]
module BielefehltFlight =
    let homeCall = "GRAUE WACHT"
    let offerApproach tracking = not tracking && not (Discovery.examined "bf-gabel")
    let approach = "Graue Wacht · An der Lotsengabel blitzt die freie Spur einmal. Wer zweimal blinkt, verlangt Geld."
    let offerCustomsApproach tracking = not tracking && not (Discovery.examined "bf-zoll")
    let approachCustoms = "Graue Wacht · Am Spiegelzoll brauchen wir die gefälschte Quittung. Den roten Doppelblitz mit G auslesen."

    let survey previous (ship: Ship) forward speed time dt enhanced scan cargo sound =
        let tone = VeilRules.tone ()
        let completed, used, message = RimRules.update RimSites.bielefehlt previous ship.Position forward speed time enhanced scan
        let accepted, notice =
            match completed with
            | Some "bf-gas" -> BielefehltRules.collect cargo ship.Position
            | _ -> true, message
        let events = Discovery.updateRim RimSites.bielefehlt ship.Position forward dt (if accepted then completed else None)
        if tone <> VeilRules.tone () && used then Sound.crystal sound tone
        ship.Velocity <- VeilRules.drift ship.Position ship.Velocity ship.Controls.Brake time dt
        ship.Hull <- VeilRules.repair ship.Position speed ship.Hull ship.MaxHull dt
        let fold =
            match completed with
            | Some ("bf-nacht" | "bf-licht" as key) when used -> Some key
            | Some "bf-klang" ->
                ship.Overdrive <- max ship.Overdrive 20.
                None
            | Some "bf-mare" ->
                ship.Shield <- max ship.Shield ship.MaxShield
                ship.ShieldFlash <- 1.
                Sound.scannerPing sound
                None
            | _ -> None
        events, used, notice, fold

    let prepare (place: DiscoveryPlace) view worldTime rotation distance time =
        let size = max 14. (min 80. (distance * 0.023))
        let doneHere = Discovery.stage place = DiscoveryStage.Examined
        CivilStations.prepareWith view worldTime rotation size (RimRules.lamp place.Key doneHere time)
        if place.Key = "bf-mare" && not (fst (BielefehltRules.broadcast time)) then
            for batch in view.Hulls do
                if batch.Blend = Alpha then InstanceBatch.clear batch
