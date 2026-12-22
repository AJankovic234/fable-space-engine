namespace SpaceEngine

open System

[<RequireQualifiedAccess>]
module BielefehltRules =
    /// Der Fremdsender und die falsche Kasse arbeiten im selben Sendefenster.
    /// Das Lotsenarchiv lässt sich nur dazwischen störungsfrei lesen.
    let broadcast time = VeilRules.broadcast time

    let falseHead time = int (time/60.) % 2
    let waiting key time =
        match key with
        | "bf-sender" | "bf-zoll" -> not (fst (broadcast time))
        | "bf-archiv" -> fst (broadcast time)
        | _ -> false

    // Nur ein laufendes Flugmanöver ist flüchtig. Erfolgreiche Messungen
    // speichert Discovery auch nach einem Sprung.
    type private Run = { Direction:int; Next:int; Until:float }
    let mutable private run : Run option = None
    let mutable private contact : float option = None
    let reset () =
        VeilRules.reset ()
        run <- None
        contact <- None

    let private gates = BielefehltSites.gates
    let private entrance (player:Vec3) =
        if player.Z < gates.[1].Z then 0 else 2
    let private active time = run |> Option.filter (fun r -> time <= r.Until)
    let private nearer (player:Vec3) a b =
        if Vec3.distanceSq player a <= Vec3.distanceSq player b then a else b
    let private supply player = nearer player BielefehltHarbor.oxygen BielefehltHarbor.fuel

    let aim key center player time =
        match key with
        | "bf-staffel" ->
            let next = match active time with Some r -> r.Next | None -> entrance player
            gates.[next]
        | "bf-archiv" -> BielefehltHarbor.lens
        | "bf-spindel" -> center + Vec3.up*108.
        | "bf-gas" -> supply player
        | "bf-auge" -> BielefehltSites.lens
        | "bf-lotte" -> BielefehltSites.socket
        | "bf-zoll" -> nearer player BielefehltSites.heads.[0] BielefehltSites.heads.[1]
        | _ -> VeilRules.aim key center player time

    let private archiveRange enhanced = if enhanced then 620. else 390.
    let private eyeRange enhanced = if enhanced then 750. else 560.
    let hint key time enhanced =
        match key with
        | "bf-staffel" ->
            match active time with
            | None -> "Am Ende einfliegen · alle drei Rauten in 18 s"
            | Some r -> sprintf "Rahmen %d/3 · noch %d s" (if r.Next=1 then 2 else 3) (int (ceil (r.Until-time)))
        | "bf-kai" -> "Mittig unter dem Dach · unter 6 m/s · [G] abgleichen"
        | "bf-spindel" -> "Auf Höhe der hellen Fenster · 330–520 m seitlich"
        | "bf-archiv" ->
            let interference,seconds = broadcast time
            if interference then sprintf "Störsignal · Lesefenster in %d s" seconds
            else sprintf "Noch %d s · Linse anpeilen · [G] bis %d m" seconds (int (archiveRange enhanced))
        | "bf-zoll" ->
            let transmitting,seconds = broadcast time
            if transmitting then sprintf "Roten Doppelblitz lesen · [G] bis 125 m · noch %d s" seconds
            else sprintf "Funkstille · Kassen senden in %d s" seconds
        | "bf-gas" -> "Weiß 4 t O₂ oder Gelb 3 t Zellen · [G] bis 125 m"
        | "bf-lotte" ->
            match contact with
            | Some since -> sprintf "Notfunk halten · noch %d s" (max 0 (int (ceil (since+4.-time))))
            | None -> "Am Heck 4 s unter 12 m/s bleiben · bis 135 m"
        | "bf-auge" -> sprintf "Durch beide Blenden zielen · [G] bei 360–%d m" (int (eyeRange enhanced))
        | _ -> VeilRules.hint key time enhanced

    let collect (cargo:CargoHold) player =
        let port = supply player
        let good,amount =
            if port = BielefehltHarbor.oxygen then CommodityId.Oxygen,4 else CommodityId.FuelCells,3
        let def = TradeSystem.commodityDef good
        let need = amount * def.UnitVolume
        if Vec3.distanceSq player port > 125.*125. then false,"Auf 125 m an einen Anschluss heranfliegen"
        elif TradeSystem.freeVolume cargo < need then
            false,sprintf "%s bleibt am Werk · %d t freier Laderaum nötig" def.Name need
        else
            TradeSystem.loadSalvage cargo good amount |> ignore
            true,sprintf "%d × %s übernommen" amount def.Name

    // Jede tatsächlich durchquerte Ebene in Flugrichtung prüfen. Der erste
    // Außenrahmen legt die Reihenfolge fest, Wenden startet einen neuen Versuch.
    let private traverse (previous:Vec3) (player:Vec3) time =
        let mutable notice = ""
        let mutable complete = false
        match run with
        | Some r when time > r.Until ->
            run <- None
            notice <- "Zeit abgelaufen · an einem Außenrahmen neu beginnen"
        | _ -> ()
        let dz = player.Z-previous.Z
        if dz <> 0. then
            let direction = if dz > 0. then 1 else -1
            for step in 0..2 do
                let i = if direction=1 then step else 2-step
                let t = (gates.[i].Z-previous.Z)/dz
                if t>0. && t<=1. then
                    let hit = Vec3.lerp previous player t - gates.[i]
                    let inside = hit.X*hit.X + hit.Y*hit.Y <= 68.*68.
                    match run with
                    | Some r when inside && r.Next=i && r.Direction=direction ->
                        if step=2 then
                            complete <- true
                            run <- None
                        else run <- Some {r with Next=i+direction}
                    | _ when inside && step=0 ->
                        run <- Some {Direction=direction;Next=1;Until=time+18.}
                        notice <- ""
                    | Some _ ->
                        run <- None
                        notice <- "Messreihe unterbrochen · durch einen Außenrahmen neu einfliegen"
                    | None -> ()
        if complete then Some "bf-staffel",false,"" else None,false,notice

    let update previous (player:Vec3) forward speed time enhanced scan =
        let near p r = Vec3.distanceSq player p <= r*r
        let aligned p degrees = Vec3.dot forward (Vec3.normalize (p-player)) >= cos (Math.PI*degrees/180.)
        let idle = None,false,""
        let read key ok msg =
            if Discovery.examined key then idle
            elif ok then Some key,true,""
            else None,true,msg
        let onStation = speed < 12. && near BielefehltSites.socket 135.
        if not onStation then contact <- None
        let sp = player - BielefehltHarbor.spindle.Position
        let lateral = sp.X*sp.X+sp.Z*sp.Z
        if sp.Y >= 50. && sp.Y <= 165. && lateral >= 330.*330. && lateral <= 520.*520. &&
           not (Discovery.examined "bf-spindel") then
            Some "bf-spindel",false,""
        elif onStation && not (Discovery.examined "bf-lotte") then
            let since = defaultArg contact time
            if time-since >= 4. then
                contact <- None
                Some "bf-lotte",scan,""
            else
                contact <- Some since
                None,scan,""
        elif scan && near BielefehltSites.socket 455. then
            read "bf-lotte" false (hint "bf-lotte" time enhanced)
        elif scan && near BielefehltHarbor.lens 620. then
            let ok = near BielefehltHarbor.lens (archiveRange enhanced) && aligned BielefehltHarbor.lens 12.
            read "bf-archiv" (ok && not (waiting "bf-archiv" time)) (hint "bf-archiv" time enhanced)
        elif scan && near BielefehltHarbor.quay.Position 480. then
            let p = player-BielefehltHarbor.quay.Position
            read "bf-kai" (abs p.X<=55. && abs p.Y<=45. && abs p.Z<=110. && speed<6.) (hint "bf-kai" time enhanced)
        elif scan && near (supply player) 510. then
            read "bf-gas" (near (supply player) 125.) (hint "bf-gas" time enhanced)
        elif scan && near BielefehltSites.customs.Position 620. then
            let wrong = near BielefehltSites.heads.[1-falseHead time] 125.
            let active = not (waiting "bf-zoll" time)
            read "bf-zoll" (active && near BielefehltSites.heads.[falseHead time] 125.)
                (if active && wrong then "Das ist die echte Kasse · den roten Doppelblitz am anderen Kopf lesen"
                 else hint "bf-zoll" time enhanced)
        elif scan && near BielefehltSites.lens 760. then
            let p = player-BielefehltSites.lens
            let axis = p.Z>0. && p.X*p.X+p.Y*p.Y <= 65.*65.
            let range = Vec3.length p
            read "bf-auge" (axis && range>=360. && range<=eyeRange enhanced && aligned BielefehltSites.lens 9.)
                (if axis then hint "bf-auge" time enhanced else "Vor die offene Seite fliegen und beide Blenden zur Deckung bringen")
        elif not (Discovery.examined "bf-staffel") &&
             (run.IsSome || near BielefehltSites.relay.Position 1000. || Vec3.distanceSq previous BielefehltSites.relay.Position <= 1000.*1000.) then
            traverse previous player time
        else VeilRules.update previous player forward speed time enhanced scan

    let relayLight time i =
        match active time with
        | None -> if i/2=1 then 0.22 else 1.
        | Some r -> if i/2=r.Next then 1.8 else 0.08
