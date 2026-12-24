namespace SpaceEngine

/// The transports occupy a separate pocket of space. No gates, markets or
/// encounter rolls participate until the two ships reach Kestrel again.
[<RequireQualifiedAccess>]
module SilexRescue =
    type Phase = Seven | Transfer | Eight | Evacuate | Release | Defend | Withdraw | Home | Lost
    type Radio = Undecided | Claire | Four
    type Cell = Closed | Knocked | Open | Cut

    type State =
        { mutable Phase: Phase
          mutable Time: float
          mutable From: Vec3
          mutable Heading: Quat
          mutable Reacquired: bool
          mutable Spotted: float
          mutable Radio: Radio
          mutable Cell: Cell
          mutable SignalAt: float
          mutable Inspected: bool
          mutable DockCallAt: float
          mutable BreakAway: float }

    let create () =
        { Phase = Seven; Time = 0.; From = Vec3.zero; Heading = Quat.identity
          Reacquired = false; Spotted = 0.; BreakAway = 0.
          Radio = Undecided; Cell = Closed; SignalAt = -1.; Inspected = false; DockCallAt = 0. }

    let private inspectionDuration = 12.5
    let enter s phase =
        if s.Phase = Withdraw && phase = Home then
            // Ein schneller Sprung darf Claires Beobachtung nicht abschneiden.
            s.DockCallAt <- max 0. (inspectionDuration - s.Time)
        s.Phase <- phase
        s.Time <- 0.

    let seven = Vec3(0., 8200., 0.)
    let eight = seven + Vec3(0., 0., -410.)
    let start = seven + Vec3(35., 0., 590.)
    let exit = eight + Vec3(0., 0., -550.)
    let fighter = eight + Vec3(41., 5., -32.)
    let fighterRot = Quat.fromAxisAngle Vec3.unitY 0.64
    let fighterSeat = fighter + Quat.rotateVec3 fighterRot (Vec3(0., 1.15, -1.65))
    let abandoned = seven + Vec3(43., 2.5, 194.)
    let berth halfWidth port = port + Vec3(18. + halfWidth,0.,0.)
    let range = 78.
    let evacuation = 120.
    let private saturate v = max 0. (min 1. v)
    let ease t =
        let u = saturate t
        u*u*(3.-2.*u)

    // Die Ocelot dreht vor dem Tor und gleitet mit dem Heck voran durch
    // die lichte Öffnung. Erst senken, wenn der Rumpf über dem Bock steht.
    let landingDuration = 20.
    let landingAt t =
        let pad = Hangar04.berth02
        let approach = ease (t/12.)
        let reverse = ease ((t-12.)/6.)
        let lower = ease ((t-18.)/(landingDuration-18.))
        Vec3(-16. + (pad.X+16.) * ease (t/9.),
             5. - 4.55 * ease (t/10.) + (pad.Y-0.45)*lower,
             151. - 137.*approach + (pad.Z-14.)*reverse)

    let landingRotation t =
        let pivot = ease ((t-8.)/4.)
        let bank = 0.15*sin (System.Math.PI*pivot)
        Quat.slerp Quat.identity Hangar04.facing02 pivot * Quat.fromAxisAngle Vec3.unitZ bank

    let arrivalDone s = s.Time >= max landingDuration (s.DockCallAt+17.5)

    let anchored s =
        match s.Phase with Transfer | Evacuate | Release | Lost | Home -> true | _ -> false

    let choosing s = s.Phase = Transfer && s.Time >= 6. && s.Radio = Undecided

    let answer s giveClaireRadio =
        if choosing s then
            s.Radio <- if giveClaireRadio then Claire else Four
            true
        else false

    let inspecting s (ship: Ship) =
        s.Phase = Seven && Vec3.distance ship.Position abandoned < 150. &&
        Vec3.distance ship.Position (berth ship.ObbHalf.X seven) > range

    // Claire sends the first two knocks herself if she has the handset.
    // A missed reply costs the shield charge, never the missing passenger.
    let cutAt = 53.
    let onLine s = s.Phase = Evacuate && s.Time >= 32. && s.Time < cutAt
    let signal s =
        if not (onLine s) || (s.SignalAt >= 0. && s.Time-s.SignalAt < 0.08) then false
        elif s.Cell = Closed || s.Cell = Knocked then
            s.Cell <- if s.Radio = Claire || s.Cell = Knocked then Open else Knocked
            s.SignalAt <- s.Time
            true
        else false

    let shieldCost s = if s.Cell = Cut then 0.40 else 0.
    let memory s =
        if s.Cell = Cut then "cut"
        elif s.Radio = Claire then "claire"
        else "vier"

    let passengers s =
        match s.Phase with
        | Seven -> 0
        | Transfer -> min 6 (int (max 0. (s.Time-2.) * 0.8))
        | Eight -> 6
        | Evacuate -> 6 + int (max 0. (s.Time-2.) * 18. / (evacuation-2.))
        | _ -> 24

    let distanceToPort (ship: Ship) port =
        Vec3.distance ship.Position (berth ship.ObbHalf.X port)

    let dock s (ship: Ship) =
        let port = if s.Phase = Seven then seven else eight
        if (s.Phase = Seven || s.Phase = Eight) && distanceToPort ship port <= range then
            s.From <- ship.Position
            s.Heading <- ship.Rotation
            enter s (if s.Phase = Seven then Transfer else Evacuate)
            true
        else false

    // A soft capture brings the ship the last metres to the airlock.
    let mooring s (ship: Ship) =
        let port = if s.Phase = Transfer then seven else eight
        let t = if s.Phase = Release then 1. else ease (s.Time / 2.2)
        Vec3.lerp s.From (berth ship.ObbHalf.X port) t, Quat.slerp s.Heading Quat.identity t

    let advance s dt =
        s.Time <- s.Time + dt
        match s.Phase with
        | Transfer when s.Radio = Undecided -> s.Time <- min 6. s.Time
        | Transfer when s.Time >= 11. -> enter s Eight
        | Evacuate ->
            if s.Time >= cutAt && s.Cell <> Open then s.Cell <- Cut
            if s.Time >= evacuation then enter s Release
        | _ -> ()

    /// At first the blip vanishes behind the hull. The close passes give
    /// the player another chance to follow it with the optics.
    let contact t = t >= 17. && (t < 31. || t >= 44.)
    let canTrack s = s.Phase = Evacuate && contact s.Time && s.Time < 62.
    let lockTime = 1.5
    let readerAt = 85.
    let scanDuration = 5.2
    let identifiedAt = readerAt + scanDuration
    let eva t = t >= 71. && t < readerAt
    let observe s tracking dt =
        if canTrack s then
            // Nur Zeit innerhalb des Sichtfensters zählt, auch bei niedrigen FPS.
            let visible = (if s.Time < 31. then 31. else 62.) - s.Time
            s.Spotted <- if tracking then min lockTime (s.Spotted + min dt visible) else 0.
            if s.Spotted >= lockTime then s.Reacquired <- true
        else s.Spotted <- 0.

    let suitAt halfWidth t =
        let origin = berth halfWidth eight + Vec3(halfWidth * 0.58, 1.2, -2.4)
        // Abstoßen, über das Seitenleitwerk gleiten, zur Kanzel abbremsen.
        let f = saturate ((t-71.)/14.)
        let glide = f * (1. + f * (1.-f))
        Vec3.lerp origin fighterSeat glide + Vec3(0., 4.2*sin (f*System.Math.PI), 0.)

    // Same physical positions for the markers, the models and the hand-off
    // to flight physics. A bank to starboard at the last instant saves Vier.
    let bugAt t =
        let a = (t-44.) * 0.154
        let radius = 72. + 198. * (1.-saturate ((t-36.)/62.))
        let orbit = Vec3(47.+0.73*radius*sin a, 17.+0.11*radius*cos (a*1.6), -45.-radius*cos a)
        // Der erste Überflug führt über die Acht, dann hinter ihren Rumpf.
        let pass = 58. * ease ((t-22.)/5.) * (1.-ease ((t-29.)/4.))
        let approach = Vec3.lerp (Vec3(207.,58.,-760.)) orbit (ease ((t-17.)/14.)) + Vec3.unitY * pass
        let run = Vec3.lerp (Vec3(35.,15.,-174.)) (Vec3(34.,4.,-16.)) (ease ((t-109.)/6.))
        let turn = Vec3.lerp run (Vec3(68.,18.,-131.)) (ease ((t-114.)/6.))
        eight + Vec3.lerp approach turn (ease ((t-99.)/10.))

    let wingAt t =
        let intercept = Vec3.lerp fighter (eight + Vec3(24.,12.,-34.)) (ease ((t-101.)/10.))
        Vec3.lerp intercept (eight + Vec3(19.,14.,-85.)) (ease ((t-113.)/7.))
    let breakAt = 113.
    let wingRotation t =
        let aim time = Quat.lookRotation (bugAt time - wingAt time) Vec3.up
        if t < breakAt then Quat.slerp fighterRot (aim t) (ease ((t-98.)/5.))
        else
            // Nach der Salve ausweichen. Beim Kreuzen der Flugbahnen
            // nicht mit der Nase bis zum Heck hinter dem Käfer herdrehen.
            let bank = 0.76 * sin (System.Math.PI * ease ((t-breakAt)/4.))
            let turn = Quat.slerp (aim breakAt) Quat.identity (ease ((t-breakAt)/2.))
            Quat.slerp turn (aim evacuation) (ease ((t-115.)/5.)) * Quat.fromAxisAngle Vec3.unitZ bank

    // The bearing Vier sends lets Claire take down the shield on her first pass.
    let openingShield s capacity = if s.Reacquired then 0. else capacity
    let pressured (enemy: Ship) = not enemy.Alive || enemy.Hull <= 0.64 * enemy.MaxHull
    let clearOfWrecks (p: Vec3) = Vec3.distance p exit < 105. || Vec3.distance p eight >= 700.

    /// The heavy fighter closes, fires a short burst and banks away before
    /// a collision. After enough hull damage it retreats without a kill bonus.
    let pursue s (player: Ship) (enemy: Ship) dt =
        let d = player.Position - enemy.Position
        let distance = Vec3.length d
        let retreat = s.Phase = Withdraw
        s.BreakAway <- max 0. (s.BreakAway-dt)
        if distance < 39. && s.BreakAway <= 0. then s.BreakAway <- 2.3
        let lead = Vec3.normalize (d + player.Velocity * (distance / Combat.LaserSpeed))
        let dir =
            if retreat then Vec3.normalize (Vec3(0.7,0.3,1.))
            elif s.BreakAway > 0. then Vec3.normalize (Quat.forward enemy.Rotation + Vec3(0.18,0.48,0.))
            else lead
        AI.steerTowards enemy dir 1.55
        let c = enemy.Controls
        c.Fire <- not retreat && s.Time >= 1.35 && s.BreakAway <= 0. && distance < 196. && Vec3.dot (Quat.forward enemy.Rotation) lead > 0.996
        c.Throttle <- if retreat || s.BreakAway > 0. || distance > 170. then 1. else 0.62
        c.Boost <- retreat || distance > 390.

    // Leave the open flight lane alongside the ships clear, including for
    // the frigate. Keep friend and foe out of the transport hulls.
    let separate (ship: Ship) =
        let avoid (port: Vec3) =
            let d = ship.Position - port
            let hw = ship.ObbHalf.X
            if abs d.Z < 64.+hw && abs d.X < 18.+hw && abs d.Y < 13.+hw then
                let nx,ny,nz = 18.+hw-abs d.X, 13.+hw-abs d.Y, 64.+hw-abs d.Z
                let axis v = if v >= 0. then 1. else -1.
                let n,depth =
                    if nx <= ny && nx <= nz then Vec3(axis d.X,0.,0.),nx
                    elif nz < ny then Vec3(0.,0.,axis d.Z),nz
                    else Vec3(0.,axis d.Y,0.),ny
                ship.Position <- ship.Position + n * depth
                ship.Velocity <- ship.Velocity - n * min 0. (Vec3.dot n ship.Velocity)
        avoid seven
        avoid eight

    // Only the radio and the visible aftermath tell this part of the story.
    let private first =
        [| 0., "VOSS", "Zwölftausend Bergelohn, wenn der Kahn noch ganz ist."
           3.6, "VIER", "Und die Leute?"
           5.6, "VOSS", "Für die zahlt keiner."
           8., "TRANSPORT 7", "Mayday! Wir haben Verletzte. Wir brauchen sofort medizinische Hilfe."
           12., "VIER", "Wo ist euer Geleitschutz?"
           14.2, "TRANSPORT 7", "Der ist noch da."
           17., "VIER", "Ich krieg keine Antwort."
           19.3, "TRANSPORT 7", "Ich weiß." |]
    let private boarding =
        [| 0., "VIER", "Schleuse steht. Alle rüber."
           2.4, "WACHMANN", "Zwo-eins-sechs, Finger vom Funk!"
           4.7, "GEFANGENE", "In der Neun sitzt noch eine. Mit euch redet die nicht." |]
    let private second =
        [| 0., "TRANSPORT 8", "Vier, ich hab siebzehn Leute an der Schleuse."
           4., "VIER", "Achtzehn. Guck in die Neun."
           8., "TRANSPORT 8", "Die Tür ist zu. Auf der Liste steht die Zelle leer." |]
    let private rescue =
        [| 0., "TRANSPORT 8", "Zwei Minuten. Die Tragen passen nur einzeln durch."
           5., "WACHMANN", "Hinter der Tür klopft’s. Woher wusstest du das?"
           9., "CLAIRE", "Bis heute früh hatte ich die Zehn."
           12., "CLAIRE", "Nachts haben wir durch die Wand geredet."
           17., "VIER", "Hab was auf dem Schirm. Hört ihr mich da draußen?"
           23., "WACHMANN", "Die Neun muss von innen auf. Roter Griff, links unten."
           27., "VIER", "Und wenn sie den nicht zieht?"
           29.5, "WACHMANN", "Dann schneid ich auf. Brauch dafür deinen Schildakku."
           58., "VIER", "Der kommt jedes Mal näher."
           62., "BORDFUNK", "Sag mal, funktioniert deine Außenschleuse? Hast du ’nen Anzug?"
           65., "VIER", "Was hast du vor?"
           67., "BORDFUNK", "Siehst du den Jäger da drüben? Den nehm ich."
           71., "VIER", "Kannst du das Ding überhaupt fliegen?"
           74., "CLAIRE", "Finden wir gleich raus."
           78., "WACHMANN", "Zwo-eins-sechs, hörst du mich?"
           81., "CLAIRE", "Silex."
           83., "WACHMANN", "Was?"
           85., "CLAIRE", "Wenn ich fliege, heiß ich Silex."
           identifiedAt, "AETHER  ·  JÄGER 02", "Biometrische Identifikation abgeschlossen."
           92.6, "AETHER  ·  JÄGER 02", "Pilotenautorisierung bestätigt."
           95., "AETHER  ·  JÄGER 02", "Waffensysteme freigegeben."
           98., "CLAIRE", "Okay. Ich hab gute und schlechte Nachrichten."
           101., "VIER", "Die guten?"
           103., "CLAIRE", "Der Vogel fliegt."
           105., "VIER", "Und die schlechten?"
           107., "CLAIRE", "Ich hab absolut keine Ahnung, was das da draußen ist."
           111., "CLAIRE", "Kopf runter!"
           116., "WACHMANN", "Letzte Trage kommt. Noch einen Moment!" |]
    let private departure =
        [| 0., "SILEX", "Ich häng mich links dran."
           4., "SILEX", "Der will an deine Schleuse. Dreh ihm die Nase zu!" |]
    let private away =
        [| 0., "SILEX", "Wir haben Luft. Bring die Leute weg!"
           3.5, "SILEX", "Du hast da ein paar ziemlich hässliche Kratzer."
           6.4, "VIER", "Wie tief?"
           8.8, "SILEX", "Kaum durch den Lack. Aber alle um deine Luftschleuse." |]
    let private dockRadio =
        [| 0., "DOCKKONTROLLE", "Kestrel Vier, für den zweiten Stellplatz brauch ich noch einen Rechnungsempfänger."
           5., "CLAIRE", "AETHER. Abteilung Gefangenentransport."
           8.5, "DOCKKONTROLLE", "Hast du da eine Kundennummer?"
           11.5, "CLAIRE", "Ja. Moment."
           14., "CLAIRE", "Ach, die kann ich sogar auswendig." |]

    let line s =
        let lines =
            match s.Phase with
            | Seven -> first | Transfer -> boarding | Eight -> second | Evacuate -> rescue
            | Defend -> departure | Withdraw -> away
            | Home -> if s.Time < s.DockCallAt then away else dockRadio
            | _ -> Array.empty
        if s.Phase = Transfer && s.Radio = Claire then
            Some (6., "CLAIRE", "Danke. Claire übrigens. Gib mir Bescheid, wenn du an der Acht bist.")
        elif s.Phase = Transfer && s.Radio = Four then
            Some (6., "CLAIRE", "Sag ihr, Claire ist da. Zweimal klopfen. Dann weiß sie, dass es stimmt.")
        elif s.Phase = Seven && s.Inspected && s.Time >= 21.6 && s.Time < 27. then
            Some (21.6, "VIER", "Die Kanzel ist zu. Wo zum Teufel ist der Pilot?")
        elif s.Phase = Evacuate && s.Cell = Open && s.Time < s.SignalAt + 9. then
            let elapsed = s.Time - s.SignalAt
            match s.Radio with
            | Claire when elapsed < 3.5 -> Some (s.SignalAt, "CLAIRE", "Hörst du den Lüfter? Ich bin drüben. Zieh mal links unten.")
            | Claire when elapsed < 6.5 -> Some (s.SignalAt+3.5, "ZELLE 09", "Du klingst besser durch die Wand.")
            | _ when elapsed < 3.5 -> Some (s.SignalAt, "VIER", "Claire ist hier. Sie sagt, du musst links unten ziehen.")
            | _ when elapsed < 6.5 -> Some (s.SignalAt+3.5, "ZELLE 09", "Claire klopft anders. … Ich zieh ja schon.")
            | _ -> Some (s.SignalAt+6.5, "WACHMANN", "Tür auf. Sie läuft selber.")
        elif s.Phase = Evacuate && s.Time >= 32. && s.Time < 58. then
            if s.Cell = Cut then Some (cutAt, "WACHMANN", "Tür ist raus. Ich hab sie. Zieh den Stecker, der Akku kocht!")
            elif s.Cell = Knocked && s.Time < s.SignalAt + 2. then Some (s.SignalAt, "CLAIRE", "Noch mal. Sie hört dich.")
            elif s.Time >= 44. && s.Time < 48. then Some (44., "VIER", "Über der Acht! Da ist er wieder.")
            elif s.Cell = Open then None
            elif s.Time >= 48. then Some (48., "WACHMANN", "Noch fünf Sekunden. Dann hol ich den Schneider.")
            elif s.Radio = Claire then Some (32., "CLAIRE", "Sie klopft zurück. Vier, schalt mich auf die Neun. Ich erklär ihr das mit dem Griff.")
            else Some (32., "CLAIRE", "Drück zweimal kurz die Sprechtaste. Unsere Wand hat genauso geknackt.")
        elif s.Phase = Evacuate && s.Reacquired && s.Time >= 111. && s.Time < 116. then
            Some (111., "CLAIRE", "Danke für die Peilung, Vier. Sein Schild ist weg!")
        else
            let clock =
                if s.Phase <> Home then s.Time
                elif s.Time < s.DockCallAt then inspectionDuration + s.Time - s.DockCallAt
                else s.Time - s.DockCallAt
            lines |> Array.tryFindBack (fun (t,_,_) -> t <= clock && t+5.5 > clock)
