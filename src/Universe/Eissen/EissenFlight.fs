namespace SpaceEngine

[<RequireQualifiedAccess>]
module EissenFlight =
    let homeCall = "KÜHLKREIS RAUREIF"
    let offerApproach tracking = not tracking && not (Discovery.examined "ei-pumpe")
    let approach = "Raureif · Pumpe 3 vibriert. Unter den Laufrädern bei gelbem Licht mit G den Rücklauf messen."

    let survey previous position forward speed time dt enhanced scan cargo =
        let completed, used, message = EissenRules.update previous position forward speed time enhanced scan
        let accepted, notice =
            if completed = Some "ei-speicher" then EissenRules.collect cargo time
            else true, message
        let events = Discovery.updateEissen position forward dt (if accepted then completed else None)
        events, used, notice

    let prepare (place: DiscoveryPlace) view worldTime rotation distance time =
        let size = max 10. (min 48. (distance * 0.016))
        let doneHere = Discovery.stage place = DiscoveryStage.Examined
        CivilStations.prepareWith view worldTime rotation size (EissenRules.lamp place.Key doneHere time)
