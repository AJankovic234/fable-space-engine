namespace SpaceEngine

[<RequireQualifiedAccess>]
module EchoRules =
    // Nur unterbrochene Manöver werden zurückgesetzt. Entscheidungen, der
    // erste gelesene Frachtbrief und Einnahmen bleiben im Discovery-Spielstand.
    let mutable private entry = 0
    let mutable private listening = 0.
    let mutable private handover = 0.
    let mutable private previousCycle = -1

    let reset () =
        entry <- 0
        listening <- 0.
        handover <- 0.
        previousCycle <- -1

    type Effects =
        { Survey: string option
          Consumed: bool
          Shield: float
          Hull: float
          CarryZ: float
          NavData: int
          Extra: int
          Note: string
          Warning: bool
          Message: string
          Outlier: bool }

    let private near (p: Vec3) centre r = Vec3.distanceSq p centre <= r*r
    let private inside (p: Vec3) radius depth =
        p.X*p.X + p.Y*p.Y < radius*radius && abs p.Z <= depth

    let private progress t limit = min 100 (int (100.*t/limit))
    let private read = Discovery.mark
    let private doneAt = Discovery.examined
    let private store = Discovery.setMark

    /// Die Schleuse verlangt zwei unterschiedliche Mündungen, in beliebiger
    /// Reihenfolge. Der Bandtakt beeinflusst die Fahrt und die Prämie.
    let update (position: Vec3) (velocity: Vec3) time dt rt9 scan =
        let cycle = EchoCycle.cycle time
        let dropout = EchoCycle.dropout time
        let outlier = dropout && cycle <> previousCycle
        previousCycle <- cycle
        let free = EchoCycle.openBand time
        let live = EchoCycle.pulse time
        let speed = Vec3.length velocity
        let mutable survey = None
        let mutable used = false
        let mutable shield = 0.
        let mutable repair = 0.
        let mutable carry = 0.
        let mutable extra = 0
        let mutable data = 0
        let mutable note = ""
        let mutable message = ""
        let mutable warning = false
        let finish key = if not (doneAt key) then survey <- Some key
        let closeTo centre r = near position centre r

        let tunnel = position - EchoLayout.passage
        if inside tunnel 62. 275. then
            let mouth = if tunnel.Z < -202. then -1 elif tunnel.Z > 202. then 1 else 0
            if mouth <> 0 then
                if entry = -mouth then
                    if not (doneAt "ew-winkel") && free then
                        extra <- 65
                        message <- "Unbemerkt durch die Schleuse · 65 CR zusätzlich"
                    finish "ew-winkel"
                entry <- mouth
            if free && abs velocity.Z > 3. then carry <- 46. * float (sign velocity.Z)
            note <-
                if not free then "Spulen aus · bis zur anderen Mündung"
                elif carry = 0. then "Schub längs der Schleuse geben"
                else "Schleuse zieht · +46 m/s längs"
        else
            entry <- 0
            if closeTo EchoLayout.passage 560. then
                note <- if doneAt "ew-winkel" then "Bei freiem Band zieht die Schleuse" else "Beide Mündungen passieren · bei freiem Band +65 CR"

        if closeTo EchoLayout.ring 430. then
            note <- if doneAt "ew-ring" then EchoCycle.fragment time else "Ringmitte bei freiem Band durchfliegen"
            if closeTo EchoLayout.ring 70. && free then
                finish "ew-ring"
                shield <- 8.
                if EchoCycle.quiet time then note <- "Funkpause · die Bojen speisen den Schild"
        elif closeTo EchoLayout.rig 250. then
            if free && speed <= 18. && closeTo EchoLayout.rig 155. then
                repair <- 3.
                note <- "Schweißstrom · Hülle +3/s"
            else note <- "Schweißer · bei freiem Band bis 155 m · ≤18 m/s"
        elif inside (position - EchoLayout.lippemund) 50. 240. then
            let protectedHomes = read "ew-liste" = 1
            shield <- if protectedHomes then 18. else 9.
            note <- if protectedHomes then "Freie Wohnschiffe · Schild +18/s" else "Wohnschiffe · Schild +9/s"
            if closeTo EchoLayout.lippemund 52. then finish "ew-lippemund"
        elif closeTo (EchoCycle.courier time) 130. then
            shield <- 16.
            note <- "Im Kielwasser deiner Kennung · Schild +16/s"

        if closeTo EchoLayout.muschel 48. && speed <= 12. then
            listening <- listening + dt
            if listening >= 2. then
                finish "ew-muschel"
                note <- "Rückruf gesichert · Aufnahme vor elf Jahren"
                if rt9 && read "ew-analog" = 0 then
                    store "ew-analog" 1
                    extra <- 115
                    message <- "RT-9 · Hinter dem Ruf klappert Eddas Schleuse · 115 CR"
            else note <- sprintf "Rückruf empfangen · %d %%" (progress listening 2.)
        else
            listening <- 0.
            if closeTo EchoLayout.muschel 490. then note <- "Im Trichter bis 48 m · 2 s bei ≤12 m/s lauschen"

        if closeTo EchoLayout.quay 59. && speed <= 10. && not (doneAt "ew-kai") then
            handover <- handover + dt
            note <- sprintf "G Liste verkaufen · warten schützt Familien %d %%" (progress handover 6.)
            if scan || handover >= 6. then
                used <- scan
                store "ew-liste" (if scan then 2 else 1)
                finish "ew-kai"
                if scan then
                    extra <- 220
                    message <- "Kipper hat die Namen · 220 CR zusätzlich"
                else message <- "Liste gelöscht · Lippemund verdoppelt den Ladestrom"
        else
            handover <- 0.
            if closeTo EchoLayout.quay 430. then
                note <-
                    match read "ew-liste" with
                    | 1 -> "Liste gelöscht · doppelter Ladestrom in Lippemund"
                    | 2 -> "Liste verkauft · Kipper kennt die Namen"
                    | _ -> "In der Bucht ≤10 m/s · G verkaufen oder 6 s schweigen"

        if closeTo EchoLayout.ferry 430. && not (doneAt "ew-faehre") then
            let first = read "ew-brief"
            let index = EchoSites.ferry.Lamps |> Array.tryFindIndex (fun offset -> closeTo (EchoLayout.ferry + offset) 51.)
            note <- if first = 0 then "Über beiden Decks einzeln G drücken · bis 51 m" else "Zweiter Brief · über dem blinkenden Deck G"
            match index with
            | Some i when scan ->
                used <- true
                if first = 0 then
                    store "ew-brief" (i+1)
                    message <- "Erste Nummer kopiert · das andere Deck blinkt"
                elif first <> i+1 then
                    finish "ew-faehre"
                    message <- "Zwei Frachtbriefe · eine Seriennummer"
            | _ -> ()

        if closeTo EchoLayout.hole 720. then
            let range = Vec3.distance position EchoLayout.hole
            let recovered = read "ew-flugplan" = cycle+1
            warning <- not free
            if live && range <= 340. then shield <- -26.
            note <-
                if live then "Sendespitze · Schildverlust bis 340 m"
                elif not free then "Achtung, Sendespitze · raus aus 340 m"
                elif recovered then "Flugplan gesichert · neuer Satz im nächsten Umlauf"
                elif range > 85. then "Im Kern G bis 85 m · rote Kämme meiden"
                else "G · Patrouillenplan auslesen"
            if scan && range <= 150. then
                used <- true
                if free && not recovered && range <= 85. then
                    finish "ew-loch"
                    store "ew-flugplan" (cycle+1)
                    data <- if dropout then 3 else 2

        { Survey=survey; Consumed=used; Shield=shield; Hull=repair; CarryZ=carry
          NavData=data; Extra=extra; Note=note; Warning=warning; Message=message; Outlier=outlier }

    // Beim zweiten Fund fällt der Widerspruch auf, unabhängig von der Reihenfolge.
    let matchBills key =
        if (key="ew-faehre" || key="of-pfandlager") && doneAt "ew-faehre" && doneAt "of-pfandlager"
            && read "ew-abgleich" = 0 then
            store "ew-abgleich" 1
            true
        else false

    /// Erledigte Arbeiten zeigen ruhiges Licht. Die Warnkämme bleiben immer aktiv.
    let lamp key examined time index =
        let free = EchoCycle.openBand time
        let blink = 0.62 + 0.38 * sin (time*4.5)
        let cyan = Vec3(0.06,0.87,1.)
        let amber = Vec3(1.,0.54,0.09)
        match key with
        | "ew-loch" ->
            let k = if free then 0.13 elif EchoCycle.pulse time then 1. else 0.55 + 0.4*sin (time*15.)
            Vec3(1.,0.05,0.02)*k
        | "ew-winkel" -> cyan * (if free then 1. else 0.19)
        | "ew-kai" when read "ew-liste" = 1 -> cyan
        | "ew-kai" -> amber * (if examined then 0.37 else blink)
        | "ew-faehre" -> amber * (if examined || read "ew-brief" = index+1 then 0.24 else blink)
        | _ -> cyan * (if examined then 0.83 else blink)

