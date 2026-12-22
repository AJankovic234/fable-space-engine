namespace SpaceEngine

/// Persistente Entscheidungen belegen gemeinsam den letzten freien Merker.
/// Die unteren fünf Bits speichern Bandkopie, Nebenkanal und drei Messgabeln.
/// Der Rest bezeichnet die letzte entnommene Datenrolle (1..3000).
[<RequireQualifiedAccess>]
module ThetaRules =
    let private key = "th-band"
    let private flags () = Discovery.mark key &&& 31
    let private has bit = flags () &&& bit <> 0
    let private set bit = Discovery.setMark key (Discovery.mark key ||| bit)
    let private copied = 1
    let private sideband = 2
    let private tineBit i = 4 <<< i
    let private doneAt = Discovery.examined

    type Effects =
        { Survey: string option
          Consumed: bool
          Shield: float
          Hull: float
          Pull: Vec3
          Impulse: Vec3
          ShieldCost: float
          Cool: bool
          NavData: int
          Extra: int
          Note: string
          Warning: bool
          Blackout: bool
          Message: string }

    // Ein abgebrochener Flug zählt weder als Anflug auf die Zeitgeber noch
    // als angefangene Aufnahme. Schon gestimmte Gabeln dagegen bleiben aktiv.
    let mutable private dwell = 0.
    let mutable private recording = ""
    let mutable private previous: Vec3 option = None
    let mutable private entry = 0
    let mutable private start = 0.
    let mutable private split = 0.
    // Ein lokales Band mit höchstens 20 Stützstellen pro Sekunde.
    let private tape = ResizeArray<float * Vec3 * Quat>()
    let mutable private echo: (Vec3 * Quat) option = None
    let projection () = echo
    let private erase () =
        tape.Clear()
        echo <- None
    let reset () =
        erase ()
        dwell <- 0.
        recording <- ""
        previous <- None
        entry <- 0

    // Die beiden Zeiten werden genau am Schnitt der Flugbahn mit den
    // Uhrebenen abgenommen. Anhalten oder seitlich abkürzen bricht den Lauf ab.
    let private run (p: Vec3) t dt =
        let mutable hit = false
        let mutable failed = false
        let aligned (a: Vec3) = a.X*a.X + a.Y*a.Y <= 64.*64.
        match previous with
        | Some _ when dt <= 0. -> ()
        | Some a when aligned a && aligned p && abs p.Z < 425. && dt > 0. ->
            let dz = p.Z-a.Z
            let direction = sign dz
            if entry <> 0 && (direction <> entry || t-start > 24.) then
                entry <- 0
                failed <- true
            if direction <> 0 then
                for i in 0..2 do
                    let z = ThetaLayout.clocks.[if direction > 0 then i else 2-i]
                    let f = (z-a.Z)/dz
                    if f > 0. && f <= 1. then
                        let at = t - dt*(1.-f)
                        if i=0 then
                            entry <- direction
                            start <- at
                            split <- 0.
                        elif entry=direction && i=1 then split <- at-start
                        elif entry=direction then
                            let second = at-start-split
                            hit <- split > 0. && abs (second-split) <= split*0.25
                            failed <- not hit
                            entry <- 0
        | _ -> entry <- 0
        previous <- Some p
        hit,failed

    let private replay time position rotation =
        let stamp i = let t,_,_ = tape.[i] in t
        if tape.Count > 0 then
            let elapsed = time - stamp (tape.Count-1)
            if elapsed < 0. || elapsed > 1. then erase ()
        if tape.Count=0 || time - stamp (tape.Count-1) >= 0.05 then tape.Add(time,position,rotation)
        let target = time-6.
        while tape.Count>2 && stamp 1 <= target do tape.RemoveAt 0
        if tape.Count>=2 && stamp 0 <= target then
            let t,a,q = tape.[0]
            let u,b,r = tape.[1]
            let f = (target-t)/(u-t)
            echo <- Some (Vec3.lerp a b f, Quat.slerp q r f)
        max 0. (stamp 0-target)

    let private canopy = ThetaFields.cage.Position + Vec3.up*135.
    let marker key time =
        match key with
        | "th-garten" -> Some (canopy,"Über der Krone schweben")
        | "th-faecher" -> Some (ThetaFields.gap time,"Lücke durchfliegen")
        | "th-nachlauf" -> echo |> Option.map (fun (p,_) -> p,"Eigene Spur · −6 s")
        | "th-deck" when not (doneAt key) -> Some (ThetaSignals.contact,"Starthilfe · 25 Schild")
        | "th-horizont" -> Some (ThetaSignals.horizon.Position,"Goldene Marke nach oben rollen")
        | "th-pol" -> Some (ThetaFields.magnet.Position,"Mittig passieren")
        | _ -> None

    let update (position: Vec3) (velocity: Vec3) time dt rt9 scan (flightStart: Vec3) (attitude: Quat) brake charge =
        let listen = ThetaCycle.listening time
        let speed = Vec3.length velocity
        let near p r = Vec3.distanceSq position p <= r*r
        let mutable survey = None
        let mutable used = false
        let mutable shield = 0.
        let mutable hull = 0.
        let mutable pull = Vec3.zero
        let mutable impulse = Vec3.zero
        let mutable cost = 0.
        let mutable cool = false
        let mutable data = 0
        let mutable extra = 0
        let mutable note = ""
        let mutable message = ""
        let mutable warn = false
        let mutable blackout = false
        let mutable waiting = ""
        let finish id = if not (doneAt id) then survey <- Some id
        let hold id seconds label =
            waiting <- id
            dwell <- (if recording=id then dwell else 0.) + dt
            note <- sprintf "%s · %d %%" label (min 100 (int (dwell*100./seconds)))
            if dwell >= seconds then finish id

        // Auch beim Boost den Schnittpunkt und die Flügelstellung zur
        // Durchflugzeit prüfen. Der Startpunkt gehört zum vorigen Schritt.
        let crosses (centre: Vec3) check =
            let dz = position.Z-flightStart.Z
            if dt<=0. || dz=0. then false
            else
                let f = (centre.Z-flightStart.Z)/dz
                f>0. && f<=1. && check (Vec3.lerp flightStart position f) (time-dt*(1.-f))

        if near ThetaSignals.recorder.Position 700. then
            let remaining = replay time position attitude
            match echo with
            | None -> note <- sprintf "Nachlauf · noch %.1f s bei den Kämmen bleiben" remaining
            | Some (p,_) ->
                let d = Vec3.distance position p
                let limit = if rt9 then 500. else 340.
                if doneAt "th-nachlauf" then note <- sprintf "Deine Spur vor 6 s · %.0f m" d
                elif d<80. || d>limit then note <- sprintf "Echo %.0f m · Abstand 80 bis %.0f m halten" d limit
                else
                    note <- "G · Beide Kennungen vergleichen"
                    if scan then
                        used <- true
                        finish "th-nachlauf"
                        message <- "Kennung identisch · sechs Sekunden Versatz"
        elif tape.Count>0 then erase ()

        if near ThetaFields.magnet.Position 510. then
            let d = position-ThetaFields.magnet.Position
            if abs d.Z<=260. && abs d.X<140. && abs d.Y<115. && not brake then
                pull <- Vec3.unitX * (if listen then -38. else 38.)
                warn <- true
                note <- "Pol zieht zur hellen Seite · gegensteuern oder bremsen"
            else note <- "Polwender · Mittig durchfliegen · Bremse löst das Feld"
            if crosses ThetaFields.magnet.Position (fun p _ ->
                let offset = p-ThetaFields.magnet.Position
                abs offset.X<=55. && abs offset.Y<=65.) then finish "th-pol"
        elif near ThetaFields.cage.Position 490. then
            if not (near canopy 45.) then note <- "Von oben durch das Netz · über die Baumkrone"
            elif speed>8. then note <- "Über der Krone auf 8 m/s bremsen"
            elif not (doneAt "th-garten") then hold "th-garten" 2. "Funkstille halten"
            else
                shield <- 9.
                note <- "Faradays Garten · Schild +9/s"
        elif near ThetaFields.fan.Position 615. then
            note <- "Fehlender Flügel · Bewegte Lücke durchfliegen"
            if crosses ThetaFields.fan.Position (fun p t -> Vec3.distanceSq p (ThetaFields.gap t)<=60.*60.) then
                finish "th-faecher"
                cool <- true
                message <- "Pulsarfächer · Waffenspulen kalt"
        elif near ThetaSignals.reflector.Position 485. then
            let d = position-ThetaSignals.reflector.Position
            if abs d.Z<70. || abs d.Z>280. || d.X*d.X+d.Y*d.Y>170.*170. then
                note <- "Vor die Spiegelmitte · 70 bis 280 m Abstand"
            elif velocity.Z*d.Z>=0. || abs velocity.Z<30. then note <- "Mit mindestens 30 m/s auf den Spiegel zufliegen"
            else
                note <- "G · Rückstoß auslösen"
                if scan then
                    used <- true
                    impulse <- Vec3.unitZ * (-2.*velocity.Z)
                    finish "th-umkehr"
                    message <- "Rückstoß · Flugnase bleibt auf Kurs"
        elif near ThetaSignals.horizon.Position 540. then
            let tilt = acos (max -1. (min 1. (Vec3.dot (Quat.up attitude) ThetaSignals.top))) * 180./System.Math.PI
            let aligned = tilt<=20. && abs (Quat.forward attitude).Z>=0.8
            note <-
                if aligned then "Lage stimmt · Mittig durch die Skala"
                else sprintf "Q/E · Gold nach oben · %.0f° Abweichung · gerade anfliegen" tilt
            if aligned && crosses ThetaSignals.horizon.Position (fun p _ ->
                Vec3.distanceSq p ThetaSignals.horizon.Position<=80.*80.) then finish "th-horizont"
        elif near ThetaSignals.district.Position 535. then
            if doneAt "th-deck" then note <- "Wohndeck 13 · Heizung und Licht wieder in Betrieb"
            elif not (near ThetaSignals.contact 60.) then note <- "Unter den mittleren Block zum Stromanschluss"
            elif speed>8. then note <- "Zum Koppeln auf 8 m/s bremsen"
            elif charge<26. then note <- "Starthilfe · Mindestens 26 Schildpunkte nötig"
            else
                note <- "G · 25 Schildpunkte für Wohndeck 13 abgeben"
                if scan then
                    used <- true
                    cost <- 25.
                    finish "th-deck"
                    message <- "Wohndeck 13 · Die Fenster leuchten wieder"
        elif near ThetaLayout.bermuda 255. then
            let inside = near ThetaLayout.bermuda 115.
            let stamp = ThetaCycle.cycle time % 3000 + 1
            let empty = Discovery.mark key >>> 5 = stamp
            warn <- ThetaCycle.warning time
            blackout <- inside && ThetaCycle.surge time
            if blackout then
                shield <- -9.
                note <- "KENNUNG WEG · Schild verliert Ladung · Ring verlassen"
            elif warn then note <- "RÜCKLAUF · Roten Kreis meiden, Kennung fällt aus"
            elif not listen then note <- "Sperrbojen · Auf das Horchfenster warten"
            elif empty then note <- sprintf "Band leer · Nachschub in %.0f s" (ThetaCycle.period - time % ThetaCycle.period)
            elif not inside then note <- "Horchfenster · Zwischen den Bojen G drücken"
            else
                note <- "G · Aufzeichnung auslesen"
                if scan then
                    Discovery.setMark key (stamp*32 + flags ())
                    used <- true
                    data <- if ThetaCycle.freeRun time then 3 else 1
                    finish "th-bermuda"
        elif near ThetaLayout.array 235. then
            if doneAt "th-wald" then
                if listen then shield <- 4.
                note <- if listen then "Horchgitter · Schild lädt" else "Horchgitter · Schüsseln schwenken"
            elif not listen then note <- "Horchgitter · Auf neun helle Köpfe warten"
            elif not (near ThetaLayout.array 155.) then note <- "Über die Schüsseln fliegen · bis 155 m"
            else hold "th-wald" 1.5 "Pulsar eichen"
        elif near ThetaLayout.dish 420. then
            let d = position - ThetaLayout.dish
            if doneAt "th-ohr" then note <- "Zweite Uhr isoliert · 14.03.2034"
            elif Vec3.lengthSq d > 48.*48. then note <- sprintf "Von oben zum Brennpunkt · %.0f m" (Vec3.length d)
            elif speed > 14. then note <- "Im Brennpunkt auf 14 m/s bremsen"
            elif not listen then note <- "Im Fokus bleiben · Horchfenster abwarten"
            else
                hold "th-ohr" 3. "Pulsar und zweite Uhr trennen"
                if survey.IsSome then data <- 2
        elif near ThetaLayout.mirror 365. then
            let d = position - ThetaLayout.mirror
            if doneAt "th-spiegel" then
                note <- if has copied then "Bandkopie bei Sera · Nachtzeile versorgt" else "Einzellizenz an CENSOR verkauft"
            elif d.X*d.X + d.Y*d.Y > 50.*50. || abs d.Z > 85. then
                note <- "Zwischen die Spulen · Türkis für Sera, Gelb für CENSOR"
            else
                let keep = d.Y >= 0.
                note <- if keep then "G · Sera kopiert 3 NAV  /  tiefer für 260 CR" else "G · CENSOR zahlt 260 CR  /  höher für Sera"
                if scan then
                    used <- true
                    finish "th-spiegel"
                    if keep then
                        set copied
                        data <- 3
                        message <- "Kopie für Sera"
                    else
                        extra <- 260
                        message <- "CENSOR · Lizenz verkauft · +260 CR"
        elif near ThetaLayout.pod 325. then
            if not (near ThetaLayout.pod 175.) then note <- "Seras Posten · bis auf 175 m heran"
            elif not (doneAt "th-sera") then
                if speed > 9. then note <- "Für den Empfang unter 9 m/s bleiben"
                else hold "th-sera" 2.5 "Auf Seras Trägerwelle einhören"
            elif has sideband then note <- "RT-9 · Zweite Stimme gesichert"
            elif not rt9 then note <- "Zweite Stimme · Mit RT-9-Demodulator wiederkommen"
            else
                note <- "G · Mit RT-9 das Nebenband lesen"
                if scan then
                    used <- true
                    set sideband
                    data <- if has copied then 3 else 2
                    message <- "Sera · »Ich höre beide.«"
        elif near ThetaLayout.homes 275. then
            let d = position - ThetaLayout.homes
            if abs d.X>50. || abs d.Y>36. || abs d.Z>85. then note <- "Nachtzeile · In die obere Gasse rollen"
            elif speed > 12. then note <- "Nachtruhe · Unter 12 m/s bleiben"
            else
                shield <- if has copied then 12. else 4.
                if not (doneAt "th-nacht") then hold "th-nacht" 2. "Brummton ausblenden"
                else note <- sprintf "Nachtzeile · Schild +%.0f/s" shield
        elif near ThetaLayout.clinic 585. then
            if speed > 10. then note <- "Klinikdienst · Auf 10 m/s bremsen"
            else
                hull <- 3.
                if not (doneAt "th-klinik") then hold "th-klinik" 3. "Klinik · Rumpfprüfung"
                else note <- "Aesculap · Reparatur +3/s"
        elif near ThetaLayout.lens 625. then
            let d = ThetaLayout.lens - position
            let r = Vec3.length d
            if r < 465. && r > 1. then
                let strength = if listen || doneAt "th-linse" then 3. else 11.
                pull <- d * (strength * min 1. ((465.-r)/100.) / max 100. r)
            if doneAt "th-linse" then note <- "Fallsaite · Schwerefeld gedämpft"
            else
                warn <- not listen
                let mutable next = infinity
                let mutable count = 0
                for i in 0..2 do
                    let bit = tineBit i
                    let distance = Vec3.distance position (ThetaLayout.lens + ThetaLayout.tine i)
                    if distance <= 54. && not (has bit) then
                        set bit
                        message <- sprintf "Gabel %d gestimmt" (i+1)
                    if has bit then count <- count+1 else next <- min next distance
                if count = 3 then
                    finish "th-linse"
                    data <- 2
                else note <- sprintf "Sog · %d/3 Gabeln · zur nächsten %.0f m" count next
        elif near (ThetaCycle.probe time) 230. then
            if not (near (ThetaCycle.probe time) 115.) then note <- "Bleistift · 2 s im grünen Kielwasser bleiben"
            elif doneAt "th-stift" then
                shield <- 8.
                note <- "Kurs hinterlegt · Schild +8/s"
            else hold "th-stift" 2. "Flugbuch übertragen"

        if near ThetaLayout.delay 540. && not (doneAt "th-lauf") then
            let hit,failed = run (position-ThetaLayout.delay) time dt
            if hit then
                finish "th-lauf"
                message <- sprintf "Gleichlauf · %.2f s zwischen den Uhren" (time-start)
            elif failed then message <- "Zeiten weichen ab · von außen neu anfliegen"
            note <-
                if entry=0 then "Alle drei Uhren längs durchfliegen · Tempo halten"
                elif split=0. then "Uhr 1/3 · Schub halten"
                else sprintf "Uhr 2/3 · %.1f s ±25 %% wiederholen" split
        else
            previous <- None
            entry <- 0
        recording <- waiting
        { Survey=survey; Consumed=used; Shield=shield; Hull=hull; Pull=pull
          Impulse=impulse; ShieldCost=cost; Cool=cool
          NavData=data; Extra=extra; Note=note; Warning=warn; Blackout=blackout; Message=message }

    let lamp key examined time index =
        let amber = Vec3(1.,0.48,0.07)
        let cyan = Vec3(0.06,0.89,0.95)
        let blink = 0.63 + 0.37 * sin (time*4.5)
        match key with
        | "th-pol" -> if (index=0) = ThetaCycle.listening time then amber*1.6 else cyan*0.12
        | "th-horizont" -> amber*1.5
        | "th-deck" when not examined -> if index=0 then amber*blink else Vec3.zero
        | "th-nachlauf" -> cyan * (if echo.IsSome then 1. else blink)
        | "th-linse" when not (has (tineBit index)) -> amber * blink
        | "th-linse" -> cyan*0.68
        | "th-spiegel" when examined && not (has copied) -> amber*0.12
        | "th-sera" when has sideband -> cyan
        | "th-nacht" when has copied -> cyan
        | "th-ohr" when not examined && not (ThetaCycle.listening time) -> amber * 0.11
        | _ when examined -> cyan*0.5
        | "th-lauf" -> cyan * (if int (time*2.)%3=index/2 then 1. else 0.22)
        | _ -> amber * blink
