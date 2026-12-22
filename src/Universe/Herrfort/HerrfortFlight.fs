namespace SpaceEngine

[<RequireQualifiedAccess>]
module HerrfortFlight =
    let homeCall = "FLUGLEITUNG MORGENLICHT"
    let offerApproach tracking = not tracking && not (Discovery.examined "hf-meridian")
    let approach = "Morgenlicht · Hinter der Bastion liegt der Kontrollring. Bei türkisfarbenem Licht die Mittelachse durchfliegen."

    let survey previous position forward speed time dt enhanced scan =
        let completed, used, message =
            HerrfortRules.update previous position forward speed time enhanced scan
        Discovery.updateHerrfort position forward dt completed, used, message

    let prepare (place: DiscoveryPlace) view worldTime rotation distance time =
        let size = max 7. (min 48. (distance * 0.011))
        let doneHere = Discovery.stage place = DiscoveryStage.Examined
        CivilStations.prepareWith view worldTime rotation size (HerrfortRules.lamp place.Key doneHere time)
