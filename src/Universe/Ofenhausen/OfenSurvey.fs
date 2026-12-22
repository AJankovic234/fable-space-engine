namespace SpaceEngine

open System
open OfenSites

/// Nur der laufende Anflug ist flüchtig. Ertrag, Funk und dauerhafter
/// Abschluss laufen für alle Außenanlagen über Discovery.PlaceExamined.
[<RequireQualifiedAccess>]
module OfenSurvey =
    let mutable private active : Work option = None
    let mutable private elapsed = 0.
    let mutable private previousZ = 0.
    let mutable private entry = 0.
    let mutable private hot = false
    let mutable private instruction = ""
    let mutable depotRunning = false

    let reset () =
        active <- None
        elapsed <- 0.
        entry <- 0.
        hot <- false
        instruction <- ""

    let prompt key =
        match active with
        | Some work when work.Key = key -> Some instruction
        | _ -> None

    let target (work: Work) =
        match work.Job with
        | Tune -> world work work.Site.Lamps.[0]
        | Ledger -> world work seal
        | _ -> work.Site.Position

    let inBath p =
        if Vec3.distanceSq p baths.Site.Position > 90.*90. then false
        else
            let d = local baths p
            abs d.X <= 46. && d.Y >= -34. && d.Y <= 52. && abs d.Z <= 55.

    let inMist p =
        depotRunning && Vec3.distanceSq p depot.Site.Position < 145.*145.

    let castReady time =
        let t = SlagCycle.local time
        t < SlagCycle.FeedEnd || t >= SlagCycle.TapEnd ||
        (match SlagCycle.rollOutlier (SlagCycle.cycleIndex time) with Some ColdTap -> true | _ -> false)

    // Einflug von beiden Seiten, aber kein Messwert beim Wenden vor dem zweiten Portal.
    let private weigh (d: Vec3) =
        let mutable complete = false
        if abs d.X > 47. || abs d.Y > 47. then entry <- 0.
        elif entry = 0. then
            if previousZ >= 85. && d.Z < 85. then entry <- 1.
            elif previousZ <= -85. && d.Z > -85. then entry <- -1.
        if entry <> 0. then
            if entry*d.Z <= -85. then complete <- true
            elif entry*d.Z >= 85. then entry <- 0.
        previousZ <- d.Z
        instruction <- if entry = 0. then scale.Site.Role else "Erster Messwert · gerade durchs zweite Portal"
        complete

    let private hold dt seconds valid hint =
        elapsed <- if valid then elapsed+dt else 0.
        instruction <- if valid then sprintf "%s · %d %%" hint (int (min 100. (100.*elapsed/seconds))) else hint
        elapsed >= seconds

    /// Ergebnis ist die feste Ortskennung und ob die G-Taste hier verbraucht wurde.
    let update (work: Work option) (position: Vec3) forward speed heat time dt scan =
        match work with
        | None ->
            if active.IsSome then reset ()
            None, false
        | Some w ->
            let d = local w position
            if not (active |> Option.exists (fun a -> a.Key=w.Key)) then
                reset ()
                active <- work
                previousZ <- d.Z
            instruction <- w.Site.Role
            let mutable consumed = false
            let read ready hint =
                instruction <- hint
                consumed <- scan
                ready && scan
            let doneHere =
                match w.Job with
                | Weigh -> weigh d
                | Tune ->
                    let aim = Vec3.normalize (target w - position)
                    if d.Z >= -20. && Vec3.lengthSq d <= 145.*145. then
                        hold dt 3. (Vec3.dot aim forward > 0.9848) w.Site.Role
                    else
                        elapsed <- 0.
                        instruction <- "Von der offenen Seite auf 145 m an die Schüssel"
                        false
                | Remember ->
                    if Vec3.lengthSq d <= 38.*38. then
                        hold dt 4. (speed <= 3.) "Schichtliste hören · höchstens 3 m/s"
                    else
                        elapsed <- 0.
                        instruction <- "Zwischen den Lampen auf 38 m heran"
                        false
                | Cast ->
                    if d.X*d.X + d.Z*d.Z > 43.*43. || d.Y < -33. || d.Y > 47. then false
                    elif castReady time then read true "[G] Kalte Gussprobe nehmen"
                    else
                        let wait = int (ceil (SlagCycle.TapEnd - SlagCycle.local time))
                        read false (sprintf "Guss zu heiß · Probe in %d s" wait)
                | Prime ->
                    if Vec3.lengthSq d > 54.*54. then false
                    elif speed > 12. then read false "Auf höchstens 12 m/s bremsen"
                    else read true "[G] Löschpumpe wieder anwerfen"
                | Bathe ->
                    if not (inBath position) then
                        hot <- false
                        false
                    else
                        if heat >= 20. then hot <- true
                        instruction <-
                            if hot then sprintf "Wärme abgeben · bis 5 %% bleiben · jetzt %d %%" (int (ceil heat))
                            else "Zu kalt · draußen 20 % Hitze aufnehmen"
                        hot && heat <= 5.
                | Ledger ->
                    if d.Z > seal.Z && Vec3.distance d seal <= 42. then read true "[G] Zweiten Frachtbrief auslesen"
                    else false
            if doneHere then
                reset ()
                Some w.Key, consumed
            else None, consumed

    /// Offene Aufgaben blinken, erfasste Anlagen zeigen ein ruhiges Licht.
    let lamp (w: Work) examined time i =
        let phase = (time * 0.82 + float i * 0.18) % 1.
        let flash = if phase < 0.18 then 1. else 0.23
        if examined then
            if w.Job=Prime then Vec3(0.13,0.92,1.)
            elif w.Job=Remember then Vec3(0.84,0.54,0.23)
            else Vec3(0.31,0.25,0.14)
        else
            match w.Job with
            | Cast when not (castReady time) -> Vec3(1.,0.08,0.02)*flash
            | Tune | Prime | Bathe -> Vec3(0.17,0.92,1.)*flash
            | Ledger when i=0 -> Vec3(0.2,0.64,1.)*flash
            | Remember -> Vec3(1.,0.55,0.16)*(0.78+0.22*sin (time*1.6))
            | _ -> Vec3(1.,0.48,0.06)*flash
