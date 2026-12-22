namespace SpaceEngine

open System

[<RequireQualifiedAccess>]
module VeilRules =
    /// Fremdsender, Projektion und Ionenwind laufen im selben Minutentakt.
    let broadcast time =
        let start = if int (time/60.) % 5 = 4 then 18. else 36.
        let phase = time % 60.
        let active = phase >= start
        active,int (ceil ((if active then 60. else start) - phase))

    let private wind time = if fst (broadcast time) then 1. else -1.
    let private order = [|0;2;1|]
    let mutable private note = 0
    let mutable private arc = 0.
    let mutable private shelter : float option = None
    let mutable private following : float option = None
    let mutable private aboard : int option = None
    let reset () =
        note <- 0
        arc <- 0.
        shelter <- None
        following <- None
        aboard <- None

    let repeatable key =
        match key with
        | "bf-qualle" | "bf-kern" | "bf-klang" | "bf-mare"
        | "bf-segel" | "bf-nacht" | "bf-licht" -> true
        | _ -> false

    let private current (p:Vec3) =
        let r2 = p.X*p.X+p.Z*p.Z
        abs p.Y <= 115. && r2 >= 265.*265. && r2 <= 445.*445.
    let private sheltered (player:Vec3) speed =
        let p = player-VeilLife.jelly.Position
        p.Y >= -200. && p.Y <= 55. && p.X*p.X+p.Z*p.Z <= 86.*86. && speed < 8.
    let private channel (p:Vec3) = p.X*p.X+p.Y*p.Y <= 100.*100.
    let private radial (p:Vec3) =
        if p.X*p.X+p.Z*p.Z < 1. then Vec3.unitX
        else Vec3.normalize (Vec3(p.X,0.,p.Z))

    /// Exponentielle Annäherung an die lokale Strömung. Die Bremse
    /// entkoppelt den Gleiter sofort, auch wenn er noch im Feld liegt.
    let drift player (velocity:Vec3) brake time dt =
        let rock = player-VeilLife.vortex.Position
        let sail = player-VeilSpace.sail.Position
        if brake then velocity
        elif current rock then
            let r = radial rock
            let tangent = Vec3.cross Vec3.up r
            let inward = 1.45*(335.-Vec3.dot rock r)
            let flow = tangent*105. + r*inward - Vec3.up*(rock.Y*0.55)
            Vec3.lerp velocity flow (1.-exp (-2.8*dt))
        elif channel sail && abs sail.Z <= 300. then
            let dz = wind time * 186. - velocity.Z
            velocity + Vec3.unitZ * (dz*(1.-exp (-2.5*dt)))
        else velocity

    let repair player speed hull maximum dt =
        if sheltered player speed && hull < maximum && Discovery.examined "bf-qualle" then min maximum (hull+4.*dt)
        else hull

    // Nach dem Sprung steht der Gleiter vor der freien Achse des Gegenstücks.
    let arrival key =
        let other = if key="bf-nacht" then VeilSpace.dawn else VeilSpace.night
        other.Position + Vec3.unitZ*330.
    let tone () = order.[note]
    let private pitch i = VeilLife.chimes.Position + VeilLife.chimes.Lamps.[i]
    let private range enhanced = if enhanced then 780. else 580.
    let aim key (center:Vec3) (player:Vec3) time =
        match key with
        | "bf-qualle" -> center-Vec3.up*70.
        | "bf-zug" -> VeilLife.leader time + Vec3.up*85.
        | "bf-klang" -> pitch (tone ())
        | "bf-kern" ->
            let r = radial (player-center)
            center + (r*0.96 + Vec3.cross Vec3.up r*0.28)*335.
        | "bf-segel" ->
            let p = player-center
            let offset = if abs p.Z < 280. && channel p then 280. else -260.
            center + Vec3.unitZ*(wind time*offset)
        | _ -> center

    let hint key time enhanced =
        let active,seconds = broadcast time
        let remain start duration = max 0 (int (ceil (duration+start-time)))
        match key with
        | "bf-qualle" when Discovery.examined key -> "Unter der Glocke · unter 8 m/s · +4 Hülle/s"
        | "bf-qualle" ->
            match shelter with
            | Some t -> sprintf "Fäden schließen sich · noch %d s" (remain t 3.)
            | None -> "Unter der Glocke 3 s unter 8 m/s bleiben"
        | "bf-zug" ->
            match following with
            | Some t -> sprintf "Im Schwarm · noch %d s mitfliegen" (remain t 4.)
            | None -> "4 s über dem Leitfisch · 12–55 m/s · bis 155 m"
        | "bf-kern" when Discovery.examined key -> "Querströmung 265–445 m · Bremsen löst den Sog"
        | "bf-kern" -> sprintf "Sog bei 265–445 m · %d°/90° · Bremse löst" (int (abs arc*180./Math.PI))
        | "bf-klang" -> sprintf "Ton %d/3 · helle Spitze anpeilen · [G] bis %d m" (note+1) (int (range enhanced))
        | "bf-mare" when active -> sprintf "Im Lichtschiff bleiben · Schildimpuls in %d s" seconds
        | "bf-mare" -> sprintf "Über den Projektoren · Lichtschiff in %d s" seconds
        | "bf-segel" -> sprintf "Mit dem Lauflicht fliegen · Wind dreht in %d s · Bremse löst" seconds
        | "bf-nacht" -> "Mitte · unter 12 m/s · [G] Sprung zur Lichtfalte"
        | "bf-licht" when Discovery.examined key -> "Mitte · unter 12 m/s · [G] Sprung zur Nachtfalte"
        | "bf-licht" -> "Mit mindestens 45 m/s durch die helle Mitte"
        | _ -> ""

    let lamp key doneHere time i =
        let lane = Vec3(0.06,1.52,1.8)
        let work = Vec3(1.95,0.83,0.09)
        let pulse = 0.8+0.38*cos (time*2.7-float i*0.79)
        let strength = if doneHere then 0.54 else 1.
        match key with
        | "bf-klang" -> if i=tone () then work*(1.9+pulse) else lane*0.08
        | "bf-qualle" -> (if doneHere then lane else Vec3(1.2,0.38,1.95))*pulse
        | "bf-zug" -> Vec3(0.22,1.64,0.56)*(pulse*strength)
        | "bf-kern" -> lane*(pulse*strength)
        | "bf-segel" ->
            let n = if wind time > 0. then i/2 else 8-i/2
            let step = (int (time*6.) - n + 9) % 9
            lane * (if step=0 then 2.8 elif step=1 then 1.1 else 0.09)
        | "bf-mare" -> if fst (broadcast time) then lane*pulse else work*(pulse*0.46)
        | "bf-nacht" | "bf-licht" -> lane * (if doneHere then 0.7 else pulse)
        | _ -> work*0.28

    let update (previous:Vec3) (player:Vec3) forward speed time enhanced scan =
        let idle = None,false,""
        let complete key = Some key,false,""
        let near p d = Vec3.distanceSq player p <= d*d
        let rock = player-VeilLife.vortex.Position
        let sail = player-VeilSpace.sail.Position
        let ghost = player-VeilSpace.ghost.Position
        let aboardNow = abs ghost.X<=65. && abs ghost.Y<=38. && abs ghost.Z<=145.
        let inShoal = near VeilLife.shoal.Position 400. && speed>=12. && speed<=55. &&
                      near (VeilLife.leader time) 155.
        let under = sheltered player speed
        if not under then shelter <- None
        if not inShoal then following <- None
        if not (current rock) then arc <- 0.
        if not aboardNow then aboard <- None
        if note<>0 && not (near VeilLife.chimes.Position 1100.) then note <- 0
        if under && not (Discovery.examined "bf-qualle") then
            let t = defaultArg shelter time
            shelter <- Some t
            if time >= t+3. then complete "bf-qualle" else idle
        elif inShoal && not (Discovery.examined "bf-zug") then
            let t = defaultArg following time
            following <- Some t
            if time >= t+4. then complete "bf-zug" else idle
        elif current rock && not (Discovery.examined "bf-kern") then
            let p = previous-VeilLife.vortex.Position
            if current p then
                let delta = atan2 (p.X*rock.Z-p.Z*rock.X) (p.X*rock.X+p.Z*rock.Z)
                if abs delta < 0.5 then arc <- arc+delta else arc <- 0.
            else arc <- 0.
            if abs arc >= Math.PI/2. then complete "bf-kern" else idle
        elif scan && near VeilLife.chimes.Position 1100. then
            let tip = pitch (tone ())
            if player.Z < tip.Z+70. then None,true,"Auf die Seite mit den drei leuchtenden Spitzen fliegen"
            elif not (near tip (range enhanced)) then None,true,hint "bf-klang" time enhanced
            elif Vec3.dot forward (Vec3.normalize (tip-player)) < cos (Math.PI/22.5) then
                None,true,"Die bernsteinfarbene Spitze ins Fadenkreuz nehmen"
            else
                note <- (note+1)%3
                if note=0 then Some "bf-klang",true,"Akkord vollständig · 20 s Overdrive"
                else None,true,sprintf "Ton %d/3 · der nächste Kristall antwortet" note
        elif aboardNow then
            let minute = int (time/60.)
            if fst (broadcast time) then
                aboard <- Some minute
                idle
            elif aboard=Some (minute-1) then
                aboard <- None
                Some "bf-mare",false,"Das Nachbild verblasst · Schild geladen"
            else idle
        elif near VeilSpace.sail.Position 550. && not (Discovery.examined "bf-segel") then
            match DortmondRules.crossing VeilSpace.sail.Position previous player with
            | Some p when channel p ->
                if (player.Z-previous.Z)*wind time > 0. then complete "bf-segel"
                else None,false,"Gegenwind · dem Lauflicht zurück durch die Mitte folgen"
            | _ -> idle
        else
            let fold key (site:CivilStations.Site) =
                let d = player-site.Position
                if scan && channel d && abs d.Z<=180. && speed<12. then Some key,true,""
                elif scan then None,true,hint key time enhanced
                else idle
            if scan && near VeilSpace.night.Position 620. then fold "bf-nacht" VeilSpace.night
            elif near VeilSpace.dawn.Position 620. then
                if Discovery.examined "bf-licht" then fold "bf-licht" VeilSpace.dawn
                else
                    match DortmondRules.crossing VeilSpace.dawn.Position previous player with
                    | Some p when channel p && speed>=45. -> complete "bf-licht"
                    | Some p when channel p -> None,false,"Zu langsam · mit mindestens 45 m/s zurückfliegen"
                    | _ -> idle
            else idle
