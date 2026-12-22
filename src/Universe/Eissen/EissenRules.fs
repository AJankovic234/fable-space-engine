namespace SpaceEngine

open System

[<RequireQualifiedAccess>]
module EissenRules =
    let private period = 96.
    let private phase time = time % period
    // Nach drei kurzen Entlastungen spült die Schicht die Leitungen länger.
    let private start time = if int (time / period) % 4 = 3 then 42. else 60.
    let venting time = phase time >= start time
    let private range enhanced = if enhanced then 620. else 420.
    let private returnLine = EissenSites.pump.Position + EissenSites.outlet
    let private cycle time = int (time / period)
    let private seconds time = int (ceil ((if venting time then period else start time) - phase time))
    let private prism time = int (time / 24.) % EissenIce.tips.Length
    let private prismRange enhanced = if enhanced then 580. else 380.

    // Nur vollständige Messungen landen im Logbuch.
    let mutable private firstCycle = -1
    let mutable private arc = 0.
    let mutable private lockStart = None
    let reset () =
        firstCycle <- -1
        arc <- 0.
        lockStart <- None
    let private valve time = if firstCycle = cycle time then 1 else 0
    let private locked time = lockStart |> Option.map (fun t -> time - t) |> Option.defaultValue 0.

    let waiting key time =
        match key with
        | "ei-pumpe" | "ei-saege" | "ei-ventile" -> not (venting time)
        | "ei-druck" -> venting time
        | _ -> false

    let target key center =
        match key with
        | "ei-pumpe" -> returnLine
        | "ei-sonne" -> EissenSites.receiver
        | "ei-kaja" -> EissenIce.socket
        | "ei-speicher" -> EissenWorks.coupling
        | _ -> center

    let aim key center time =
        match key with
        | "ei-prismen" -> EissenIce.tips.[prism time]
        | "ei-ventile" -> EissenWorks.valves.[valve time]
        | _ -> target key center

    let private load time =
        if venting time then CommodityId.FuelCells,3 else CommodityId.SpareParts,2

    let collect (cargo:CargoHold) time =
        let good,amount = load time
        let def = TradeSystem.commodityDef good
        let need = amount * def.UnitVolume
        if TradeSystem.freeVolume cargo < need then
            false,sprintf "Vorrat bleibt im Speicher · %d t freier Laderaum nötig" need
        else
            TradeSystem.loadSalvage cargo good amount |> ignore
            true,sprintf "%d × %s übernommen" amount def.Name

    let hint key time enhanced =
        match key with
        | "ei-gaerten" -> "Bis 430 m · unter 14 m/s · [G] Luftwerte lesen"
        | "ei-pumpe" when venting time ->
            sprintf "Entlastung · noch %d s · [G] Rücklauf bis 130 m" (int (ceil (period - phase time)))
        | "ei-pumpe" -> sprintf "Rücklauf unter Druck · Entlastung in %d s" (int (ceil (start time - phase time)))
        | "ei-spalt" -> "Mittig zwischen den Messleisten durchfliegen"
        | "ei-sonne" -> sprintf "Spitze ins Fadenkreuz · bis %d m · [G] Leistung messen" (int (range enhanced))
        | "ei-druck" when venting time -> sprintf "Hochdruck in %d s · Abstand 370–510 m" (seconds time)
        | "ei-druck" -> sprintf "Hochdruck noch %d s · [G] aus 370–510 m" (seconds time)
        | "ei-saege" | "ei-ventile" when not (venting time) -> sprintf "Unter Druck · Entlastung in %d s" (seconds time)
        | "ei-saege" -> sprintf "Noch %d s · zwischen den Blättern durchfliegen" (seconds time)
        | "ei-speicher" ->
            let good,amount = load time
            sprintf "[G] bis 130 m · %d × %s · Wechsel in %d s" amount (TradeSystem.commodityDef good).Name (seconds time)
        | "ei-ventile" -> sprintf "Ventil %d/2 · [G] bis 115 m · noch %d s" (valve time+1) (seconds time)
        | "ei-schacht" -> "Senkrecht durch die Mitte des Schachts fliegen"
        | "ei-warte" -> sprintf "Halbkreis %d°/180° · auf Ringhöhe · 315–500 m" (int (abs arc*180./Math.PI))
        | "ei-kaja" -> sprintf "Bug anvisieren · bis 135 m · unter 10 m/s · %.1f/3 s" (locked time)
        | "ei-prismen" -> sprintf "Goldene Spitze · [G] bis %d m · noch %d s" (int (prismRange enhanced)) (int (ceil (24. - time % 24.)))
        | _ -> "Zur Sichtprüfung auf 420 m annähern"

    // Die drei Durchflüge schneiden unterschiedliche Ebenen.
    let private crosses (a:Vec3) (b:Vec3) center axis inside =
        let p,q = a-center,b-center
        let u,w = axis p,axis q
        (u < 0.) <> (w < 0.) && inside (Vec3.lerp p q (u / (u-w)))

    let private orbit (a:Vec3) (b:Vec3) =
        let p,q = a-EissenIce.observatory.Position,b-EissenIce.observatory.Position
        let inBand (v:Vec3) =
            let r2 = v.X*v.X + v.Z*v.Z
            abs v.Y <= 115. && r2 >= 315.*315. && r2 <= 500.*500.
        if inBand p && inBand q then
            // Ein Kurswechsel nimmt den bereits geflogenen Winkel wieder zurück.
            let turn = atan2 (p.X*q.Z-p.Z*q.X) (p.X*q.X+p.Z*q.Z)
            arc <- if abs turn < Math.PI/3. then arc+turn else 0.
        else
            arc <- 0.
        abs arc >= Math.PI - 1e-8

    let update previous (player: Vec3) forward speed time enhanced scan =
        let near p r = Vec3.distanceSq player p <= r*r
        let aligned p degrees = Vec3.dot forward (Vec3.normalize (p-player)) >= cos (degrees*Math.PI/180.)
        if speed < 10. && near EissenIce.socket 135. && aligned EissenIce.socket 15. then
            if lockStart.IsNone then lockStart <- Some time
        else lockStart <- None
        let read key ok message =
            if Discovery.examined key then None,false,""
            elif ok then Some key,true,""
            else None,true,message
        if orbit previous player && not (Discovery.examined "ei-warte") then
            Some "ei-warte",false,""
        elif locked time >= 3. && not (Discovery.examined "ei-kaja") then
            Some "ei-kaja",false,""
        elif crosses previous player EissenSites.fissure.Position (fun p -> p.Z) (fun p -> abs p.X <= 70. && abs p.Y <= 90.)
             && not (Discovery.examined "ei-spalt") then
            Some "ei-spalt",false,""
        elif crosses previous player EissenIce.shaft.Position (fun p -> p.Y) (fun p -> p.X*p.X+p.Z*p.Z <= 95.*95.)
             && not (Discovery.examined "ei-schacht") then
            Some "ei-schacht",false,""
        elif crosses previous player EissenWorks.saw.Position (fun p -> p.X) (fun p -> abs p.Y <= 70. && abs p.Z <= 60.)
             && not (Discovery.examined "ei-saege") then
            if venting time then Some "ei-saege",false,"" else None,false,hint "ei-saege" time enhanced
        elif near EissenSites.winter.Position 420. && not (Discovery.examined "ei-winter") then
            Some "ei-winter",false,""
        elif scan && near EissenSites.gardens.Position 430. then
            read "ei-gaerten" (speed < 14.) "Für die Luftmessung auf unter 14 m/s abbremsen"
        elif scan && near EissenSites.pump.Position 650. then
            let close = near returnLine 130.
            read "ei-pumpe" (close && venting time)
                (if close then hint "ei-pumpe" time enhanced else "Auf 130 m an den Rücklauf unter den Laufrädern heranfliegen")
        elif scan && near EissenSites.receiver 620. then
            let enough = near EissenSites.receiver (range enhanced)
            read "ei-sonne" (enough && aligned EissenSites.receiver 12.)
                (if enough then "Die helle Empfangsspitze ins Fadenkreuz nehmen" else "Für die Leistungsmessung auf 420 m annähern")
        elif scan && near EissenWorks.compressor.Position 730. then
            let r = Vec3.distance player EissenWorks.compressor.Position
            read "ei-druck" (not (venting time) && r >= 370. && r <= 510.) (hint "ei-druck" time enhanced)
        elif scan && near EissenWorks.coupling 620. then
            read "ei-speicher" (near EissenWorks.coupling 130.) (hint "ei-speicher" time enhanced)
        elif scan && near EissenWorks.condenser.Position 740. && not (Discovery.examined "ei-ventile") then
            let i = valve time
            if not (venting time && near EissenWorks.valves.[i] 115.) then None,true,hint "ei-ventile" time enhanced
            elif i = 0 then
                firstCycle <- cycle time
                None,true,sprintf "Erstes Ventil dicht · noch %d s zum zweiten" (seconds time)
            else Some "ei-ventile",true,""
        elif scan && near EissenIce.prisms.Position 900. then
            let tip = EissenIce.tips.[prism time]
            read "ei-prismen" (near tip (prismRange enhanced) && aligned tip 8.) (hint "ei-prismen" time enhanced)
        else None,false,""

    let lamp key doneHere time i =
        let pulse = 0.65 + 0.35*cos (time*3. - float i*0.52)
        let lane = Vec3(0.04,1.5,1.65)
        let work = Vec3(1.75,0.68,0.11)
        match key with
        | "ei-pumpe" when i >= 3 -> Vec3(0.65,0.82,1.)
        | _ when waiting key time -> Vec3(1.4,0.06,0.02)
        | "ei-spalt" | "ei-schacht" | "ei-saege" -> lane * (if doneHere then 0.6 else pulse)
        | _ when doneHere -> work * 0.32
        | "ei-kaja" when i = 0 -> Vec3(1.7,1.9,2.) * (if lockStart.IsSome then 1. else pulse)
        | "ei-ventile" -> if valve time = i then work * 1.4 else lane * 0.21
        | "ei-prismen" -> if prism time = i then work * 1.8 else lane * 0.24
        | "ei-warte" -> if float i*Math.PI/12. < abs arc then work else lane * 0.55
        | "ei-winter" -> work * 0.78
        | _ -> work * pulse
