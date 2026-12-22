namespace SpaceEngine

open System

[<RequireQualifiedAccess>]
module RimRules =
    let waiting key time =
        BielefehltRules.waiting key time || DortmondRules.waiting key time

    let private socketRange enhanced = if enhanced then 220. else 145.
    let private signalRange enhanced = if enhanced then 650. else 420.

    let target key center time =
        match key with
        | "dm-schere" -> RimSites.coupling
        | "bf-sender" -> RimSites.receiver
        | _ -> DortmondRules.target key center time

    let hint key time enhanced =
        match key with
        | "dm-kapseln" -> "Bis 360 m · unter 12 m/s · [G] Register lesen"
        | "dm-westwind" -> "Mittig durch die offenen Spanten fliegen"
        | "bf-wache" -> "Zur Sichtprüfung auf 390 m annähern"
        | "bf-gabel" -> "Zwischen zwei Baken mit Einzelblitz durchfliegen"
        | "dm-schere" ->
            let active,seconds = DortmondRules.shift time
            if active then sprintf "Pause · noch %d s · [G] Anschluss bis %d m" seconds (int (socketRange enhanced))
            else sprintf "Schere läuft · Schnittpause in %d s" seconds
        | "bf-sender" ->
            let active,seconds = BielefehltRules.broadcast time
            if active then sprintf "Noch %d s · Spitze anpeilen · [G] bis %d m" seconds (int (signalRange enhanced))
            else sprintf "Funkstille · Doppelpuls in %d s" seconds
        | _ when key.StartsWith "bf-" -> BielefehltRules.hint key time enhanced
        | _ -> DortmondRules.hint key time enhanced

    let update sector previous (player:Vec3) forward speed time enhanced scan =
        let near p r = Vec3.distanceSq player p <= r*r
        let idle = None,false,""
        let read key ok msg =
            if Discovery.examined key then idle
            elif ok then Some key,true,""
            else None,true,msg
        if sector = RimSites.dortmond then
            if scan && near RimSites.capsules.Position 360. then
                read "dm-kapseln" (speed < 12.) "Zum Lesen des Registers auf unter 12 m/s abbremsen"
            elif scan && near RimSites.coupling 620. then
                let close = near RimSites.coupling (socketRange enhanced)
                read "dm-schere" (close && not (waiting "dm-schere" time))
                    (if close then hint "dm-schere" time enhanced
                     else sprintf "Am unteren Querträger auf %d m an den Anschluss heranfliegen" (int (socketRange enhanced)))
            else
                match DortmondRules.crossing RimSites.westwind.Position previous player with
                | Some p when p.X*p.X+p.Y*p.Y <= 95.*95. && not (Discovery.examined "dm-westwind") ->
                    Some "dm-westwind",false,""
                | _ -> DortmondRules.update previous player forward speed time enhanced scan
        elif sector = RimSites.bielefehlt then
            if near RimSites.lighthouse.Position 390. && not (Discovery.examined "bf-wache") then
                Some "bf-wache",false,""
            elif scan && near RimSites.receiver 650. then
                let close = near RimSites.receiver (signalRange enhanced)
                let aligned = Vec3.dot forward (Vec3.normalize (RimSites.receiver-player)) >= cos (Math.PI/15.)
                read "bf-sender" (close && aligned && not (waiting "bf-sender" time))
                    (if not close then "Auf 420 m an die Sendespitze heranfliegen"
                     elif not aligned then "Die Sendespitze ins Fadenkreuz nehmen"
                     else hint "bf-sender" time enhanced)
            else
                match DortmondRules.crossing RimSites.fork.Position previous player with
                | Some p when abs p.Y <= 105. && abs (abs p.X - RimSites.laneOffset) <= 68. &&
                              not (Discovery.examined "bf-gabel") ->
                    if p.X < 0. then Some "bf-gabel",false,""
                    else None,false,"Doppelblitz · falsche Spur. Durch die andere Gasse zurückfliegen."
                | _ -> BielefehltRules.update previous player forward speed time enhanced scan
        else idle

    let lamp key doneHere time i =
        let lane = Vec3(0.05,1.52,1.8)
        let work = Vec3(1.95,0.83,0.09)
        let hazard = Vec3(1.85,0.08,0.025)
        let flash twice =
            let t = time % 1.8
            if t < 0.26 || (twice && t >= 0.47 && t < 0.73) then 1. else 0.045
        match key with
        | "bf-gabel" when i >= 2 -> if doneHere then Vec3.zero else hazard * flash true
        | "bf-gabel" | "bf-wache" -> lane * (if doneHere then 0.52 else flash false)
        | "bf-staffel" -> lane * (if doneHere then 0.34 else BielefehltRules.relayLight time i)
        | "bf-zoll" when doneHere -> lane * 0.45
        | "bf-zoll" when waiting key time -> Vec3.zero
        | "bf-zoll" when i = BielefehltRules.falseHead time -> hazard * flash true
        | "bf-zoll" -> lane * flash false
        | "bf-gas" when i=0 -> Vec3(1.,1.,0.95) * (if doneHere then 0.2 else 1.15)
        | "bf-zug" -> VeilRules.lamp key doneHere time i
        | _ when VeilRules.repeatable key -> VeilRules.lamp key doneHere time i
        | "dm-boot" | "bf-lotte" when not doneHere -> Vec3(2.,2.,2.) * flash true
        | "dm-strom" when doneHere && DortmondRules.unlocked () -> lane * 1.4
        | "dm-boje" when not doneHere ->
            if DortmondRules.light key time i then Vec3(2.,2.,2.) * (0.8+0.2*cos (time*7.))
            else work * 0.06
        | "dm-bruecke" | "dm-bremse" | "dm-linde" when not doneHere ->
            if DortmondRules.light key time i then
                (if key="dm-bremse" && i>=2 then work else lane) * (1.3+0.4*cos (time*4.))
            elif key="dm-bruecke" then hazard
            else work * 0.08
        | "dm-alke" when not doneHere && i > 0 -> lane * 0.6
        | "dm-waage" ->
            if doneHere then lane * 0.32
            elif i = DortmondRules.segment time then lane * 2.6
            else lane * 0.045
        | "dm-mathilde" | "dm-seil" | "dm-westwind" | "bf-kai" | "bf-auge" -> lane * (if doneHere then 0.52 else 0.68+0.32*cos (time*3.))
        | _ when doneHere -> work * 0.28
        | "bf-sender" -> if waiting key time then Vec3.zero else hazard * flash true
        | _ when waiting key time -> hazard
        | _ -> work * (0.72+0.28*cos (time*3.))
