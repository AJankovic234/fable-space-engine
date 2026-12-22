namespace SpaceEngine

open System

[<RequireQualifiedAccess>]
module DortmondRules =
    /// Kran und Schere halten gleichzeitig. Der vierte Werkzeugwechsel dauert länger.
    let shift time =
        let start = if int (time/48.) % 4 = 3 then 14. else 30.
        let phase = time % 48.
        let pause = phase >= start
        pause,int (ceil ((if pause then 48. else start) - phase))

    let waiting key time =
        match key with
        | "dm-schere" | "dm-kran" -> not (fst (shift time))
        | "dm-ofen" -> fst (shift time)
        | _ -> false

    // Eine Schicht umfasst vier Messstellen. Der Lichtwechsel, die Peilung
    // und die tatsächliche Messfläche verwenden denselben Index.
    let segment time = int (time/12.) % DortmondSites.sectors
    let private readerRange enhanced = if enhanced then 610. else 380.
    let private outlet = DortmondYard.press.Position + Vec3(255.,-116.,0.)

    // Die Übergabe lässt sich in beliebiger Reihenfolge belegen. Für Freigabe
    // und Flugstand sind die sechs Vermessungen die einzige Quelle.
    let private records = [|"dm-boje";"dm-alke";"dm-bremse";"dm-bruecke";"dm-linde";"dm-strom"|]
    let isRecord key = Array.contains key records
    let released visited = Array.forall visited records
    let unlocked () = released Discovery.examined
    let capacity shield = shield * 1.2
    let clearance = "Beide Kerne der Westwind versorgen die Linde. Ladebucht am Notstromwerk frei bis 120 % Schild."
    let chartReport (place:DiscoveryPlace) =
        if place.Key <> "dm-westwind" && not (isRecord place.Key) then place.Report
        elif unlocked () then
            match place.Key with
            | "dm-westwind" | "dm-strom" -> clearance + " Zwischen den Reaktoren unter 6 m/s bleiben."
            | _ -> place.Report
        else
            let missing = records |> Array.filter (Discovery.examined >> not)
            let next = Discovery.byKey missing.[0] |> Option.get
            let clue = if Discovery.isNamed next then Discovery.name next else next.Unknown
            sprintf "%s · Kernübergabe %d/%d · Offene Spur · %s" place.Report (records.Length-missing.Length) records.Length clue

    // Nur der laufende Anflug ist flüchtig. Jede Messung hat eigene Abbruchbedingungen.
    let mutable private deadline : float option = None
    let mutable private firstSide : int option = None
    let mutable private stable : float option = None
    let reset () =
        deadline <- None
        firstSide <- None
        stable <- None
    let braking time = deadline |> Option.exists (fun t -> time <= t)
    let private brakePoint sign =
        DortmondTransfer.brake.Position + Vec3.unitZ * (sign * DortmondTransfer.brakeGap)
    let transmitter time = int (time/16.) % 3
    let circuit time = if fst (shift time) then 0 else 1
    let private meter side =
        DortmondRefuge.linden.Position + Vec3.unitX * (if side=0 then -260. else 260.)
    let private insideBay (player:Vec3) speed =
        let p = player-DortmondRefuge.power.Position
        abs p.X <= 55. && abs p.Y <= 50. && abs p.Z <= 90. && speed < 6.
    let charge player speed shield maximum dt =
        if insideBay player speed && shield < capacity maximum && unlocked () then
            min (capacity maximum) (shield + maximum*0.2*dt)
        else shield

    let target key center time =
        match key with
        | "dm-boje" -> center + DortmondTransfer.beacon.Lamps.[transmitter time]
        | "dm-alke" -> center + Vec3.unitZ*80.
        | "dm-bremse" -> brakePoint (if braking time then -1. else 1.)
        | "dm-bruecke" -> center + DortmondRefuge.bridge.Lamps.[circuit time]
        | "dm-linde" -> meter (1-defaultArg firstSide 0)
        | "dm-kran" -> DortmondYard.cranePanel
        | "dm-presse" -> outlet
        | "dm-speicher" -> DortmondSites.reader
        | "dm-waage" -> DortmondSites.weighingPoint (segment time)
        | _ -> center

    let aim key (center:Vec3) (player:Vec3) time =
        if key="dm-linde" && firstSide.IsNone then meter (if player.X < center.X then 0 else 1)
        else target key center time

    let light key time i =
        match key with
        | "dm-boje" -> i = transmitter time
        | "dm-bruecke" -> i = circuit time
        | "dm-bremse" -> (i>=2) = braking time
        | "dm-linde" -> firstSide <> Some i
        | _ -> false

    let hint key time enhanced =
        let pause,seconds = shift time
        match key with
        | "dm-boje" -> sprintf "Hellen Sender von vorn anpeilen · [G] bis %d m · %d s" (int (readerRange enhanced)) (int (ceil (16.-time%16.)))
        | "dm-alke" -> "Zwischen den Armen unter 10 m/s · [G] Kuppler lesen"
        | "dm-bremse" ->
            match deadline with
            | Some t when t >= time -> sprintf "Bis Gelb auf höchstens 25 m/s bremsen · %d s" (int (ceil (t-time)))
            | _ -> "Mit 50–110 m/s von Türkis nach Gelb"
        | "dm-bruecke" -> sprintf "Durch die türkise Öffnung %s · Wechsel in %d s" (if pause then "unten" else "oben") seconds
        | "dm-linde" when firstSide.IsSome -> "1/2 · Schiff umrunden · [G] am anderen Zähler"
        | "dm-linde" -> "Seitlich an beide Fensterreihen · je einmal [G]"
        | "dm-strom" ->
            match stable with
            | Some t -> sprintf "Spannung halten · noch %d s" (max 0 (int (ceil (t+4.-time))))
            | None -> "Zwischen den Reaktoren 4 s unter 6 m/s bleiben"
        | "dm-boot" -> "Bis 210 m · unter 8 m/s · [G] Kennung bestätigen"
        | "dm-mathilde" -> "In der Bucht unter 5 m/s · [G] Funk testen"
        | "dm-speicher" -> sprintf "Speicher anpeilen · [G] bis %d m" (int (readerRange enhanced))
        | "dm-waage" -> sprintf "Durch die Raute fliegen · Wechsel in %d s" (int (ceil (12.-time%12.)))
        | "dm-kran" when pause -> sprintf "Hubpause · noch %d s · [G] Pult bis 130 m" seconds
        | "dm-kran" -> sprintf "Kran fährt · Hubpause in %d s" seconds
        | "dm-ofen" when pause -> sprintf "Öfen ruhen · Messung in %d s" seconds
        | "dm-ofen" -> sprintf "Noch %d s · 340–500 m Abstand · [G] messen" seconds
        | "dm-seil" -> "30–90 m/s · mittig zwischen den Trommeln hindurch"
        | "dm-presse" when pause -> sprintf "[G] bis 180 m · 1 Plasmakern (2 t) · noch %d s" seconds
        | "dm-presse" -> sprintf "[G] bis 180 m · 3 t Titan · Kern in %d s" seconds
        | _ -> ""

    let collect (cargo:CargoHold) time =
        let good,amount =
            if fst (shift time) then CommodityId.PlasmaCores,1 else CommodityId.TitaniumScrap,3
        let def = TradeSystem.commodityDef good
        let need = amount * def.UnitVolume
        if TradeSystem.freeVolume cargo < need then
            false,sprintf "Posten bleibt am Auslauf · %d t freier Laderaum nötig" need
        else
            TradeSystem.loadSalvage cargo good amount |> ignore
            true,sprintf "%d × %s übernommen" amount def.Name

    /// Die Messebene zählt auch bei einem schnellen Flug über mehrere Physikschritte.
    let crossing (center:Vec3) (a:Vec3) (b:Vec3) =
        let p,q = a-center,b-center
        if (p.Z < 0.) = (q.Z < 0.) then None
        else Some (Vec3.lerp p q (p.Z/(p.Z-q.Z)))

    // Der Einlauf zählt nur in Richtung des gelben Rahmens. Ein Wenden,
    // Abkürzen um die Träger oder ein verpasster Auslauf beendet den Versuch.
    let private brakeRun (previous:Vec3) (player:Vec3) speed time =
        let idle = None,false,""
        let fail text =
            deadline <- None
            None,false,text
        let p = player-DortmondTransfer.brake.Position
        let inside (point:Vec3) = abs point.X <= 70. && abs point.Y <= 85.
        if deadline.IsSome && not (braking time) then fail "Zeit abgelaufen · bei Türkis neu einfliegen"
        elif deadline.IsSome && player.Z > previous.Z then fail "Gewendet · bei Türkis neu einfliegen"
        elif deadline.IsSome && (abs p.X > 90. || abs p.Y > 105.) then fail "Bremsstrecke verlassen"
        elif player.Z >= previous.Z then idle
        elif deadline.IsSome then
            match crossing (brakePoint -1.) previous player with
            | Some hit when inside hit && speed <= 25. ->
                deadline <- None
                Some "dm-bremse",false,""
            | Some hit when inside hit -> fail "Am Auslauf höchstens 25 m/s · bei Türkis neu beginnen"
            | Some _ -> fail "Gelben Rahmen verfehlt · bei Türkis neu einfliegen"
            | None -> idle
        else
            match crossing (brakePoint 1.) previous player with
            | Some hit when inside hit && speed >= 50. && speed <= 110. && p.Z >= -DortmondTransfer.brakeGap ->
                deadline <- Some (time+12.)
                None,false,"Messung läuft · bis Gelb auf höchstens 25 m/s bremsen"
            | Some hit when inside hit -> fail "Am Einlauf 50–110 m/s halten"
            | _ -> idle

    let private meters (player:Vec3) =
        let p = player-DortmondRefuge.linden.Position
        let side = if p.X < 0. then 0 else 1
        if abs p.X < 170. || abs p.X > 390. || abs p.Z > 100. || abs p.Y > 60. then
            None,true,"Auf Höhe der Fenster seitlich an die Raute fliegen"
        else
            match firstSide with
            | None ->
                firstSide <- Some side
                None,true,"Ein Zähler bestätigt · auf der anderen Seite mit G den zweiten prüfen"
            | Some i when i = side -> None,true,"Dieser Zähler ist erfasst · die andere Seite prüfen"
            | _ ->
                firstSide <- None
                Some "dm-linde",true,""

    let update previous (player:Vec3) forward speed time enhanced scan =
        let near p r = Vec3.distanceSq player p <= r*r
        let idle = None,false,""
        let read key ok msg =
            if Discovery.examined key then idle
            elif ok then Some key,true,""
            else None,true,msg
        if firstSide.IsSome && not (near DortmondRefuge.linden.Position 800.) then firstSide <- None
        if not (insideBay player speed) then stable <- None
        if scan && near DortmondTransfer.beacon.Position 840. then
            let head = target "dm-boje" DortmondTransfer.beacon.Position time
            let delta = player-head
            let aligned = Vec3.dot forward (Vec3.normalize (head-player)) >= cos (Math.PI/24.)
            let front = delta.Z >= 30. && delta.Z >= 0.65 * Vec3.length delta
            read "dm-boje" (front && aligned && near head (readerRange enhanced))
                (if front then hint "dm-boje" time enhanced else "Vor die offene Schüssel fliegen und den hellen Sender anpeilen")
        elif scan && near DortmondTransfer.tug.Position 560. then
            let p = player-DortmondTransfer.tug.Position
            read "dm-alke" (abs p.X <= 48. && abs p.Y <= 40. && p.Z >= 20. && p.Z <= 140. && speed < 10.)
                (hint "dm-alke" time enhanced)
        elif scan && near DortmondRefuge.linden.Position 750. && not (Discovery.examined "dm-linde") then
            meters player
        elif insideBay player speed && not (Discovery.examined "dm-strom") then
            match stable with
            | Some t when time >= t+4. ->
                stable <- None
                Some "dm-strom",false,""
            | None -> stable <- Some time; idle
            | _ -> idle
        elif (deadline.IsSome || near DortmondTransfer.brake.Position 680.) && not (Discovery.examined "dm-bremse") then
            brakeRun previous player speed time
        elif near DortmondRefuge.bridge.Position 650. && not (Discovery.examined "dm-bruecke") then
            match crossing DortmondRefuge.bridge.Position previous player with
            | Some p when abs p.X <= 70. && abs (abs p.Y-100.) <= 50. ->
                if (p.Y < 0.) = (circuit time = 0) then Some "dm-bruecke",false,""
                else None,false,"Leitung unter Last · durch die türkise Öffnung zurückfliegen"
            | _ -> idle
        elif scan && near DortmondSites.lifeboat.Position 400. then
            read "dm-boot" (near DortmondSites.lifeboat.Position 210. && speed < 8.) (hint "dm-boot" time enhanced)
        elif scan && near DortmondSites.tender.Position 500. then
            let p = player-DortmondSites.tender.Position
            read "dm-mathilde" (abs p.X <= 60. && abs p.Y <= 52. && abs p.Z <= 110. && speed < 5.)
                "Unter der Brücke mittig zwischen den Decks auf unter 5 m/s abbremsen"
        elif scan && near DortmondSites.reader 610. then
            let aligned = Vec3.dot forward (Vec3.normalize (DortmondSites.reader-player)) >= cos (Math.PI/18.)
            read "dm-speicher" (near DortmondSites.reader (readerRange enhanced) && aligned) (hint "dm-speicher" time enhanced)
        elif scan && near DortmondYard.cranePanel 600. then
            read "dm-kran" (near DortmondYard.cranePanel 130. && not (waiting "dm-kran" time)) (hint "dm-kran" time enhanced)
        elif scan && near DortmondYard.furnace.Position 710. then
            let d = Vec3.distance player DortmondYard.furnace.Position
            read "dm-ofen" (d >= 340. && d <= 500. && not (waiting "dm-ofen" time)) (hint "dm-ofen" time enhanced)
        elif scan && near outlet 560. then
            read "dm-presse" (near outlet 180.) (hint "dm-presse" time enhanced)
        else
            match crossing DortmondYard.cable.Position previous player with
            | Some p when abs p.X <= 75. && abs p.Y <= 90. && not (Discovery.examined "dm-seil") ->
                if speed >= 30. && speed <= 90. then Some "dm-seil",false,""
                else None,false,"Messung verworfen · mit 30 bis 90 m/s zurück durch die Gasse fliegen"
            | _ ->
                let aim = DortmondSites.weighingPoint (segment time)
                match crossing aim previous player with
                | Some p when p.X*p.X+p.Y*p.Y <= 54.*54. && not (Discovery.examined "dm-waage") ->
                    Some "dm-waage",false,""
                | Some p when near DortmondSites.scale.Position 260. && not (Discovery.examined "dm-waage") ->
                    None,false,"Waage verfehlt · durch die türkisfarbene Raute zurückfliegen"
                | _ -> idle
