namespace SpaceEngine

open System

/// Fünf unabhängige Funde zur Räumung der ersten Reede. Nur das laufende
/// Flugmanöver geht beim Verlassen der Anlage verloren.
[<RequireQualifiedAccess>]
module EchoExpedition =
    let private keys = [|"ew-basalt";"ew-reede";"ew-schleuse";"ew-tiefenlot";"ew-segel"|]
    let isSite key = Array.contains key keys
    let closes key = isSite key && Array.forall (fun k -> k=key || Discovery.examined k) keys
    let conclusion = "Die 38 Vermissten kamen auf dem ersten Wohnkahn nach Lippemund."
    let report () =
        let n = keys |> Array.sumBy (fun k -> if Discovery.examined k then 1 else 0)
        if n=keys.Length then conclusion else sprintf "Räumung der Reede · %d/%d Belege" n keys.Length

    let private bore = EchoLayout.cavern + EchoFrontier.cavern.Lamps.[0]
    let private radio = EchoLayout.colony + EchoFrontier.colony.Lamps.[0]
    let private lens = EchoLayout.sail + EchoRelics.sail.Lamps.[0]
    let private gauges = EchoRelics.sounding.Lamps |> Array.map ((+) EchoLayout.sounding)
    let private mouths = EchoRelics.mouths |> Array.map ((+) EchoLayout.locks)
    let private near (p:Vec3) q r = Vec3.distanceSq p q <= r*r
    let mutable private heard = 0.
    let mutable private firstGauge = -1
    let mutable private direction = 0
    let mutable private passed = 0

    let reset () =
        heard <- 0.
        firstGauge <- -1
        direction <- 0
        passed <- 0

    let private nextMouth (p:Vec3) =
        if direction=1 then passed
        elif direction= -1 then 2-passed
        elif Vec3.distanceSq p mouths.[0] < Vec3.distanceSq p mouths.[2] then 0
        else 2
    let private nextGauge p =
        if firstGauge >= 0 then 1-firstGauge
        elif Vec3.distanceSq p gauges.[0] < Vec3.distanceSq p gauges.[1] then 0
        else 1

    // HUD und Lichtzeichen verweisen auf denselben Arbeitspunkt. Die Linse
    // wird aus der Ferne gelesen, daher bleibt die Marke auf der Optik.
    let guide key (p:Vec3) =
        match key with
        | "ew-basalt" -> bore,"Im Stollen · G an der Bohrstelle"
        | "ew-reede" -> radio,"Von oben in den Hof · 4 s über dem Licht"
        | "ew-schleuse" ->
            let i = nextMouth p
            mouths.[i],sprintf "Blende %d/3 · mittig durchfliegen" (passed+1)
        | "ew-tiefenlot" ->
            gauges.[nextGauge p],if firstGauge<0 then "G · ersten Messkopf lesen" else "G · zweiten Messkopf lesen"
        | _ -> lens,"Leuchtseite · Linse mittig anpeilen"

    // Schnittpunkt des tatsächlich geflogenen Segments mit jeder Blende.
    // Ein verfehlter Ring oder ein Rückflug beendet den begonnenen Versuch.
    let private traverse (a:Vec3) (b:Vec3) =
        let step = sign (b.Z-a.Z)
        if step<>0 then
            for j in 0..2 do
                let i = if step>0 then j else 2-j
                let m = mouths.[i]
                let t = (m.Z-a.Z)/(b.Z-a.Z)
                if t>0. && t<=1. then
                    let hit = near (a+(b-a)*t) m 95.
                    if hit && j=0 then
                        direction <- step
                        passed <- 1
                    elif hit && step=direction && j=passed then passed <- passed+1
                    else
                        direction <- 0
                        passed <- 0
        if passed=3 then
            direction <- 0
            passed <- 0
            true
        else false

    let update (previous:Vec3) (p:Vec3) (forward:Vec3) speed dt rt9 scan =
        let mutable found = None
        let mutable note = ""
        let mutable used = false
        let finish key = found <- Some key
        let at centre range key = near p centre range && not (Discovery.examined key)
        if at EchoLayout.locks 915. "ew-schleuse" then
            if traverse previous p then finish "ew-schleuse"
            else note <- sprintf "Blenden %d/3 · ab dem äußeren Ring" passed
        else
            direction <- 0
            passed <- 0

        if at EchoLayout.sounding 940. "ew-tiefenlot" then
            let target = nextGauge p
            let ready = near p gauges.[target] 122.
            note <-
                if ready then "G · Zeitmarke des Messkopfs kopieren"
                elif firstGauge=0 then "Zweite Uhr · 720 m abwärts"
                elif firstGauge=1 then "Zweite Uhr · 720 m aufwärts"
                else "Beide Messköpfe einzeln mit G · bis 122 m"
            if scan && ready then
                used <- true
                if firstGauge<0 then firstGauge <- target
                else finish "ew-tiefenlot"
        else firstGauge <- -1

        if at EchoLayout.colony 920. "ew-reede" then
            let q = p-radio
            if q.Y>0. && q.Y<=135. && q.X*q.X+q.Z*q.Z<=64.*64. && speed<=9. then
                heard <- min 4. (heard+dt)
                note <- sprintf "Hofsender · Namensliste %d %%" (int (heard*25.))
                if heard>=4. then finish "ew-reede"
            else
                heard <- 0.
                note <- "Über der Hofbake · bis 135 m · 4 s bei ≤9 m/s"
        else heard <- 0.

        if at EchoLayout.cavern 905. "ew-basalt" then
            let inside = p.X<bore.X && near p bore 112.
            note <-
                if not inside then "Im Fels zur blinkenden Messstelle · bis 112 m"
                elif speed>15. then "Im Stollen auf ≤15 m/s abbremsen"
                else "G · Kernprobe auswerten"
            if inside && speed<=15. && scan then
                used <- true
                finish "ew-basalt"
        elif at EchoLayout.sail 1230. "ew-segel" then
            let q = lens-p
            let limit = if rt9 then 930. else 680.
            if q.Z<=0. then note <- "Auf die Seite der leuchtenden Linse wechseln"
            elif q.Z<300. || q.Z>limit then note <- sprintf "Abstand zur Linse · 300–%d m" (int limit)
            elif q.X*q.X+q.Y*q.Y>130.*130. then note <- "In die Achse des Objektivs fliegen"
            elif Vec3.dot forward q < Vec3.length q * cos (Math.PI/18.) then note <- "Objektiv anpeilen · ±10°"
            else
                note <- "G · Aufnahme der letzten Nacht sichern"
                if scan then
                    used <- true
                    finish "ew-segel"
        struct (found,used,note)

    let lamp key examined time index =
        let cyan = Vec3(0.06,0.87,1.)
        let amber = Vec3(1.,0.54,0.09)
        let flash = if time%2.4 < 0.38 then 1.55 else 0.42
        if examined then cyan*0.49
        else
            match key with
            | "ew-schleuse" ->
                let i = index/2
                if direction=0 then cyan*(if i=1 then 0.38 else flash)
                elif i=nextMouth Vec3.zero then cyan*1.6 else cyan*0.24
            | "ew-tiefenlot" -> amber*(if index=firstGauge then 0.14 else flash)
            | "ew-basalt" when index>0 -> cyan*flash
            | "ew-segel" when index>0 -> amber*(0.62+0.46*sin (time*2.1-float index*Math.PI/3.))
            | _ -> amber*flash
