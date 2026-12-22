namespace SpaceEngine

open System

/// Die Messung schaltet nur die örtliche Vergütung frei. Transit durch die
/// Schleuse und alle vier Sprungtore bleiben auch während der Erfassung frei.
[<RequireQualifiedAccess>]
module HerrfortRules =
    let private period = 90.
    let private phase time = time % period
    let private evacuation time = int (time / period) % 5 = 4
    let private duration time = if evacuation time then 52. else 32.
    let openLane time = phase time < duration time
    let valves = HerrfortSites.reserve.Position + Vec3(0.,0.,136.)

    let private generator time = int (time/22.5) % 2
    let private contact time = HerrfortSites.power.Position + HerrfortSites.power.Lamps.[generator time]
    let waiting key time =
        match key with
        | "hf-meridian" | "hf-register" -> not (openLane time)
        | "hf-west" -> openLane time
        | _ -> false

    let aim key center time =
        match key with
        | "hf-reserve" -> valves
        | "hf-bergung" -> HerrfortSites.recorder time
        | "hf-funk" -> HerrfortSites.transmitter
        | "hf-lazarett" -> center + Vec3(0.,108.,0.)
        | "hf-notstrom" -> contact time
        | "hf-kueche" -> HerrfortSites.counter
        | "hf-register" -> center + Vec3(0.,0.,230.)
        | _ -> center

    let hint key time enhanced =
        let seconds = int (ceil ((if openLane time then duration time else period) - phase time))
        match key with
        | "hf-meridian" when openLane time ->
            let duty = if evacuation time then "Evakuierung" else "Freigabe"
            sprintf "%s · %d s · Ring mittig durchfliegen" duty seconds
        | "hf-meridian" -> sprintf "Erfassung · Durchflugmessung in %d s" seconds
        | "hf-west" when openLane time -> sprintf "Empfang in %d s · [G] Signal sichern" seconds
        | "hf-west" -> sprintf "[G] Signal sichern · bis %d m · noch %d s" (if enhanced then 650 else 420) seconds
        | "hf-kai" -> "Mittelgang · unter 20 m/s · [G] Passagierliste"
        | "hf-reserve" -> "[G] Ventilbrücke prüfen · bis 115 m an die gelben Lichter"
        | "hf-sperre" -> "Blaue Gasse · auf der X-Achse mittig durchfliegen"
        | "hf-bergung" -> "[G] Flugschreiber · bis 100 m · höchstens 25 m/s"
        | "hf-funk" -> "[G] Weißen Sender mit dem Bug anpeilen · 320–560 m"
        | "hf-lazarett" -> "Auf Höhe der hellen Fenster · 330–475 m zur Mitte"
        | "hf-notstrom" ->
            sprintf "[G] Türkiser Kontakt · bis 105 m · Wechsel in %d s" (int (ceil (22.5 - time%22.5)))
        | "hf-schacht" -> "Von oben durch die Mitte fliegen · den Pfeilen folgen"
        | "hf-kueche" -> "[G] In der Ausgabe halten · höchstens 8 m/s"
        | "hf-register" when openLane time -> sprintf "[G] Vor den Tafeln abgleichen · noch %d s" seconds
        | "hf-register" -> sprintf "Abgleich mit Meridian in %d s · vor den Tafeln warten" seconds
        | _ -> "Zur Sichtprüfung auf 440 m annähern"

    // Eine echte Querung der Z-Ebene zählt, auch wenn ein schneller Flug
    // zwischen zwei Physikschritten die gesamte Messebene überspringt.
    let crosses (a: Vec3) (b: Vec3) =
        let p,q = a - HerrfortSites.meridian.Position,b - HerrfortSites.meridian.Position
        if (p.Z < 0.) = (q.Z < 0.) then false
        else
            let hit = Vec3.lerp p q (p.Z / (p.Z - q.Z))
            hit.X*hit.X + hit.Y*hit.Y <= 175.*175.

    let private throughGate (a: Vec3) (b: Vec3) =
        let x = HerrfortSites.gate.Position.X
        if not ((a.X < x && b.X >= x) || (a.X > x && b.X <= x)) then false
        else
            let hit = Vec3.lerp a b ((x-a.X)/(b.X-a.X)) - HerrfortSites.gate.Position
            abs hit.Y <= 70. && abs hit.Z <= 76.

    let private descending (a: Vec3) (b: Vec3) =
        let y = HerrfortSites.drop.Position.Y
        if a.Y <= y || b.Y > y then false
        else
            let hit = Vec3.lerp a b ((y-a.Y)/(b.Y-a.Y)) - HerrfortSites.drop.Position
            hit.X*hit.X + hit.Z*hit.Z <= 80.*80.


    /// Automatische Vermessung einer Ortszone ohne Scaneingabe.
    let flyby (place: DiscoveryPlace) radius player =
        match place.Source with
        | ZoneSight (_, centre, _) ->
            Vec3.distanceSq player centre <= radius * radius && not (Discovery.examined place.Key)
        | _ -> false

    let update previous (player: Vec3) forward speed time enhanced scan =
        let at (site: CivilStations.Site) radius = Vec3.distanceSq player site.Position <= radius*radius
        let read key ok message =
            if Discovery.examined key then None,false,""
            elif ok then Some key,true,""
            else None,true,message
        if openLane time && crosses previous player && not (Discovery.examined "hf-meridian") then
            Some "hf-meridian",false,""
        elif flyby HerrfortDiscoveries.garrison 440. player then
            Some HerrfortDiscoveries.garrison.Key,false,""
        elif throughGate previous player && not (Discovery.examined "hf-sperre") then
            Some "hf-sperre",false,""
        elif descending previous player && not (Discovery.examined "hf-schacht") then
            Some "hf-schacht",false,""
        elif at HerrfortSites.clinic 475. && not (Discovery.examined "hf-lazarett") then
            let p = player - HerrfortSites.clinic.Position
            if p.Y >= 70. && p.Y <= 150. && Vec3.length p >= 330. then Some "hf-lazarett",false,""
            else None,false,""
        elif scan && at HerrfortSites.array 650. then
            let enough = enhanced || at HerrfortSites.array 420.
            read "hf-west" (enough && not (openLane time))
                (if enough then hint "hf-west" time enhanced else "Empfang zu schwach · auf 420 m annähern")
        elif scan && at HerrfortSites.quay 335. then
            let p = player - HerrfortSites.quay.Position
            let inside = abs p.X <= 76. && abs p.Y <= 44. && abs p.Z <= 160.
            read "hf-kai" (inside && speed < 20.)
                (if inside then "Für die Übertragung auf unter 20 m/s abbremsen" else "Lesekontakt nur im Mittelgang des Kais")
        elif scan && at HerrfortSites.reserve 395. then
            read "hf-reserve" (Vec3.distanceSq player valves <= 115.*115.) (hint "hf-reserve" time enhanced)
        elif scan && at HerrfortSites.rescue 465. then
            let near = Vec3.distanceSq player (HerrfortSites.recorder time) <= 100.*100.
            read "hf-bergung" (near && speed <= 25.) (hint "hf-bergung" time enhanced)
        elif scan && at HerrfortSites.relay 730. then
            let delta = HerrfortSites.transmitter-player
            let range = Vec3.length delta
            let aligned = Vec3.dot delta forward >= range*0.97
            read "hf-funk" (range >= 320. && range <= 560. && aligned)
                (if range < 320. then "Abstand zum Sender auf mindestens 320 m erhöhen"
                 else hint "hf-funk" time enhanced)
        elif scan && at HerrfortSites.power 465. then
            read "hf-notstrom" (Vec3.distanceSq player (contact time) <= 105.*105.) (hint "hf-notstrom" time enhanced)
        elif scan && at HerrfortSites.kitchen 420. then
            let p = player - HerrfortSites.counter
            let berth = abs p.X <= 79. && abs p.Y <= 39. && abs p.Z <= 48.
            read "hf-kueche" (berth && speed <= 8.) (hint "hf-kueche" time enhanced)
        elif scan && at HerrfortSites.register 510. then
            let p = player - HerrfortSites.register.Position
            let inFront = abs p.X <= 200. && abs p.Y <= 120. && p.Z >= 130. && p.Z <= 345.
            read "hf-register" (inFront && openLane time)
                (if inFront then hint "hf-register" time enhanced else "Vor die Namenstafeln fliegen · 130–345 m Abstand")
        else None,false,""

    let lamp key doneHere time i =
        let pulse = 0.62 + 0.38*cos (time*3. - float i*0.52)
        let lane = Vec3(0.04,1.5,1.65)
        let work = Vec3(1.75,0.68,0.11)
        match key with
        | "hf-meridian" | "hf-register" ->
            let signal = if openLane time then lane else Vec3(1.75,0.055,0.02)
            signal * (if doneHere then 0.55 else pulse)
        | _ when doneHere -> lane * 0.34
        | "hf-west" when openLane time -> work * 0.16
        | "hf-notstrom" -> if i = generator time then lane * pulse else Vec3(1.75,0.055,0.02)
        | "hf-kai" | "hf-sperre" | "hf-schacht" -> lane * pulse
        | _ -> work * pulse
