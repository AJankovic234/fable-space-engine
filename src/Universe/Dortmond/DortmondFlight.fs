namespace SpaceEngine

[<RequireQualifiedAccess>]
module DortmondFlight =
    let homeCall = "LETZTE LEINE"
    let offerApproach tracking = not tracking && not (Discovery.examined "dm-kapseln")
    let approach = "Letzte Leine · Am Kapselrechen fehlt ein Boot. Unter 12 m/s abbremsen und mit G das Register lesen."

    let survey previous (ship: Ship) forward speed time dt enhanced scan cargo =
        let completed, used, message = RimRules.update RimSites.dortmond previous ship.Position forward speed time enhanced scan
        let accepted, notice =
            match completed with
            | Some "dm-presse" -> DortmondRules.collect cargo time
            | _ -> true, message
        let events = Discovery.updateRim RimSites.dortmond ship.Position forward dt (if accepted then completed else None)
        let receipt =
            if Option.exists DortmondRules.isRecord completed && DortmondRules.unlocked () then DortmondRules.clearance
            else notice
        ship.Shield <- DortmondRules.charge ship.Position speed ship.Shield ship.MaxShield dt
        events, used, receipt

    let prepare (place: DiscoveryPlace) view worldTime rotation distance time =
        let minimum = if place.Key = "dm-boje" then 35. else 14.
        let size = max minimum (min 80. (distance * 0.023))
        let doneHere = Discovery.stage place = DiscoveryStage.Examined
        CivilStations.prepareWith view worldTime rotation size (RimRules.lamp place.Key doneHere time)
