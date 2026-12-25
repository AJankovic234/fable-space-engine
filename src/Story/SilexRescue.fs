namespace SpaceEngine

// =====================================================================================
//  SilexRescue.fs  -  Die Rettung: Ablauf, Orte und Bahnen
//
//  Gefangenentransport 07 treibt sieben Kilometer hinter dem Gürtel. Knapp drei Kilometer
//  weiter wartet das Sanitätsschiff Martha, näher kommt es wegen der Trümmer nicht heran.
//  Vier fliegt selbst hin, nimmt das Rettungsmodul unter den Bauch, bringt es zur Martha und
//  koppelt dort ab. Tore, Märkte und Überfälle ruhen, bis beide Schiffe wieder am Dock sind.
//
//  Der Funk steht in RescueRadio, das Gefecht mit dem Käfer in RescueHunter.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexRescue =
    type Phase = Outbound | AlignModule | Transfer | Haul | AlignClinic | Evacuate | Release | Defend | Withdraw | Home | Lost
    type Radio = Undecided | Claire | Four
    type Cell = Closed | Knocked | Open | Cut
    /// Auf wen es der Käfer gerade abgesehen hat.
    type Prey = Hatch | Pilot | Mate

    type BareHull =
        { Center: Vec3; Half: Vec3; Radius: float
          Turn: float; Brake: float; Drift: float; Roll: float }

    /// Was im freien Flug über Funk läuft. Gespräche folgen aufeinander, keins wird abgeschnitten.
    type Talk =
        { mutable Queue: (string * string) list
          mutable Speech: (string * string) option
          mutable Hold: float
          /// Ein Bit je Gespräch, das schon dran war.
          mutable Said: int }

    type Hunt =
        { mutable Round: int
          mutable Prey: Prey
          /// Restzeit im Schutz der Martha
          mutable Hide: float
          /// Restzeit bis zum nächsten Zielwechsel
          mutable Patience: float
          mutable BreakAway: float
          mutable BreakTo: Vec3
          /// So lange liegt der Käfer schon vor den Rohren des Spielers.
          mutable Marked: float
          /// So viel Schild und Hülle hatte seine Beute, als dieser Anflug begann.
          mutable Toll: float
          /// So lange hat er die Beute in diesem Anflug schon genau vor sich.
          mutable Aim: float
          mutable Jink: float
          mutable JinkSide: float
          /// Silex hat ihn einmal von Vier weggelockt.
          mutable Decoyed: bool
          /// Ihre Lanzen sind nach dem Kaltstart noch nicht auf voller Leistung.
          mutable Cold: bool }

    type State =
        { Briefed: bool
          mutable Phase: Phase
          mutable Time: float
          mutable From: Vec3
          mutable Heading: Quat
          mutable ApproachVelocity: Vec3
          mutable AlignTime: float
          mutable Bare: BareHull option
          mutable Reacquired: bool
          mutable Spotted: float
          mutable Radio: Radio
          mutable Cell: Cell
          mutable SignalAt: float
          mutable Inspected: bool
          mutable DockCallAt: float
          /// Kurzer Kontakt im Heck auf dem Weg zur Martha: Beginn und Ort
          mutable Shadow: (float * Vec3) option
          /// Nach einem Verlust geht es am Anfang dieses Abschnitts weiter.
          mutable Retry: Phase
          mutable Origin: Vec3
          mutable Course: Quat
          Talk: Talk
          Hunt: Hunt }

    let create () =
        { Briefed = false; Phase = Outbound; Time = 0.; From = Vec3.zero; Heading = Quat.identity
          ApproachVelocity = Vec3.zero; AlignTime = 0.; Bare = None
          Reacquired = false; Spotted = 0.; Radio = Undecided; Cell = Closed; SignalAt = -1.
          Inspected = false; DockCallAt = 0.; Shadow = None
          Retry = Outbound; Origin = Vec3.zero; Course = Quat.identity
          Talk = { Queue = []; Speech = None; Hold = 0.; Said = 0 }
          Hunt = { Round = 0; Prey = Hatch; Hide = 0.; Patience = 0.; BreakAway = 0.; BreakTo = Vec3.up
                   Marked = 0.; Toll = 0.; Aim = 0.; Jink = 0.; JinkSide = 1.; Decoyed = false; Cold = false } }

    let enter s phase =
        s.Phase <- phase
        s.Time <- 0.

    // ---------------------------------------------------------------------------------
    //  Orte
    // ---------------------------------------------------------------------------------

    let transport = Vec3(2010.,1564.,-7100.)
    let clinic = transport + Vec3(700.,250.,-2800.)
    /// Zwei der drei Begleitjäger treiben leer herum: einer am Anflug, einer neben der Martha.
    let abandoned = transport + Vec3(-62.,-84.,405.)
    let abandonedRot = Quat.fromAxisAngle Vec3.unitZ 0.85 * Quat.fromAxisAngle Vec3.unitY 1.4
    let fighter = clinic + Vec3(41.,5.,-32.)
    let fighterRot = Quat.fromAxisAngle Vec3.unitY 0.64
    let fighterSeat = fighter + Quat.rotateVec3 fighterRot (Vec3(0.,1.15,-1.65))

    let private saturate v = max 0. (min 1. v)
    let ease t =
        let u = saturate t
        u*u*(3.-2.*u)

    // Das Modul hat zwei gegenüberliegende Schotten. Der Spieler greift
    // den Sattel oben, die großen Schiffe koppeln an der Backbordseite an.
    let cabinOffset halfWidth =
        let depth =
            if halfWidth = ShipHardpoints.raupeObbHalf.X then 4.12
            elif halfWidth = ShipHardpoints.daaObbHalf.X then 1.7
            elif halfWidth = ShipHardpoints.mhorObbHalf.X then 2.15
            else 0.35
        Vec3(0.,-1.82-depth,0.)
    let modulePort halfWidth port = port + Vec3(20.8+halfWidth,0.,0.)
    let berth halfWidth port = modulePort halfWidth port - cabinOffset halfWidth

    /// Schleuse, um die es gerade geht.
    let port s =
        match s.Phase with
        | Outbound | AlignModule | Transfer -> transport
        | _ -> clinic

    let hasModule s = s.Bare.IsSome

    let attach s (ship: Ship) =
        if s.Bare.IsNone then
            let h,c = ship.ObbHalf,ship.ObbCenter
            s.Bare <- Some { Center=c; Half=h; Radius=ship.Radius; Turn=ship.TurnResponse
                             Brake=ship.BrakeDamping; Drift=ship.DriftDamping; Roll=ship.RollAgility }
            let low,high = (cabinOffset h.X).Y-1.5, c.Y+h.Y
            let front,back = min -4.4 (c.Z-h.Z),max 4.4 (c.Z+h.Z)
            ship.ObbCenter <- Vec3(0.,(low+high)*0.5,(front+back)*0.5)
            ship.ObbHalf <- Vec3(h.X,(high-low)*0.5,(back-front)*0.5)
            ship.Radius <- Vec3.length (Vec3(h.X,max high (-low),max back (-front)))
            // Mehr Trägheit, besonders bei einem kleinen Schiff. Der Antrieb
            // erreicht auf längeren Strecken weiterhin seine Reisegeschwindigkeit.
            let response = 1. - 0.21 * min 1. (2.1 / h.X)
            ship.TurnResponse <- ship.TurnResponse * response
            ship.DriftDamping <- ship.DriftDamping * response
            ship.BrakeDamping <- ship.BrakeDamping * response
            ship.RollAgility <- ship.RollAgility * response

    let detach s (ship: Ship) =
        match s.Bare with
        | None -> ()
        | Some hull ->
            ship.ObbCenter <- hull.Center
            ship.ObbHalf <- hull.Half
            ship.Radius <- hull.Radius
            ship.TurnResponse <- hull.Turn
            ship.BrakeDamping <- hull.Brake
            ship.DriftDamping <- hull.Drift
            ship.RollAgility <- hull.Roll
            s.Bare <- None

    // ---------------------------------------------------------------------------------
    //  Am Gefangenentransport
    // ---------------------------------------------------------------------------------

    let range = 78.
    let distanceToPort (ship: Ship) port = Vec3.distance ship.Position (berth ship.ObbHalf.X port)
    let onDockSide (ship: Ship) (port: Vec3) = ship.Position.X - port.X >= 18. + ship.ObbHalf.X - 0.01

    let inspecting s (ship: Ship) =
        s.Phase = Outbound && Vec3.distance ship.Position abandoned < 260. &&
        distanceToPort ship transport > range

    /// Bei der Frage, wer mit Zelle neun redet, wartet die Szene auf eine Antwort.
    let choiceAt = 18.5
    let choosing s = s.Phase = Transfer && s.Time >= choiceAt && s.Radio = Undecided

    let answer s giveClaireRadio =
        if choosing s then
            s.Radio <- if giveClaireRadio then Claire else Four
            true
        else false

    // Hat Claire den Funk, reicht eine Verbindung. Selbst klopft Vier zweimal.
    // Wer die zwanzig Sekunden verpasst, zahlt mit Schildladung, nie mit einem Menschen.
    let listenAt = 21.
    let cutAt = listenAt + 20.
    let cutThrough = cutAt + 5.
    let onLine s = s.Phase = Transfer && s.Radio <> Undecided && s.Time >= listenAt && s.Time < cutAt
    let signal s =
        if not (onLine s) || (s.SignalAt >= 0. && s.Time-s.SignalAt < 0.08) then false
        elif s.Cell = Closed || s.Cell = Knocked then
            s.Cell <- if s.Radio = Claire || s.Cell = Knocked then Open else Knocked
            s.SignalAt <- s.Time
            true
        else false

    /// Erst muss die Frau in Zelle neun zu Ende geredet haben.
    let doorAfter = 10.4
    /// Ab hier laufen die beiden Letzten aus Zelle neun los.
    let freedAt s =
        match s.Cell with
        | Open -> s.SignalAt + doorAfter
        | Cut -> cutThrough
        | _ -> infinity
    let castOff s = freedAt s + 8.5

    let shieldCost s = if s.Cell = Cut then 0.40 else 0.
    let memory s =
        if s.Cell = Cut then "cut"
        elif s.Radio = Claire then "claire"
        else "vier"

    // ---------------------------------------------------------------------------------
    //  An der Martha
    // ---------------------------------------------------------------------------------

    let evacuation = 120.
    let hatchOpens = 71.
    // Erst die acht Tragen, die belegen die Schleuse länger. Danach alle, die laufen können.
    let private landed =
        [| 6.;14.;22.;31.;40.;49.;57.;65.; 69.;72.;75.;79.;82.;86.;89.;93.;96.;100.;103.;106.;109.;113.;116. |]
    let private through (times: float[]) time =
        let mutable n = 0
        while n < times.Length && times.[n] <= time do n <- n+1
        n

    /// Die Ocelot dreht vor dem Tor und gleitet mit dem Heck voran in die Halle.
    let landingDuration = 20.

    /// In Sicherheit. Claire zählt erst, wenn sie gelandet ist.
    let safe s =
        match s.Phase with
        | Evacuate -> through landed s.Time
        | Release | Defend | Withdraw -> landed.Length
        | Home -> if s.Time >= landingDuration then 24 else landed.Length
        | Lost when s.Retry = Defend -> landed.Length
        | _ -> 0

    /// Im Rettungsmodul. Zweiundzwanzig sitzen schon drin, wenn Vier ankommt.
    let aboard s =
        match s.Phase with
        | Outbound | AlignModule -> 22
        | Transfer ->
            let since = s.Time - freedAt s
            if since >= 4. then 24 elif since >= 2.5 then 23 else 22
        | Haul | AlignClinic -> 24
        | Evacuate -> 24 - safe s - (if s.Time >= hatchOpens then 1 else 0)
        | Lost when s.Retry = Haul -> 24
        | Lost when s.Retry = Outbound -> 22
        | _ -> 0

    let aligning s = s.Phase = AlignModule || s.Phase = AlignClinic
    let latched s =
        (aligning s && s.Time >= s.AlignTime) ||
        s.Phase = Transfer || s.Phase = Evacuate || s.Phase = Release
    let anchored s = aligning s || s.Phase = Transfer || s.Phase = Evacuate || s.Phase = Release || s.Phase = Lost || s.Phase = Home
    let flying s = s.Phase = Outbound || s.Phase = Haul || s.Phase = Defend || s.Phase = Withdraw
    let couplingTime s = s.AlignTime + 2.4

    /// 0 eingefahren, 1 angedockt. An der Martha bleibt der Tunnel dran, er hält das leere Modul.
    let tunnel s =
        match s.Phase with
        | Outbound | AlignModule -> 1.
        | Transfer -> 1.-ease ((s.Time - freedAt s - 6.5)/1.5)
        | Haul -> 0.
        | AlignClinic -> ease ((s.Time-s.AlignTime)/1.4)
        | Lost when s.Retry <> Defend -> if s.Retry = Outbound then 1. else 0.
        | _ -> 1.

    let dock s (ship: Ship) =
        let target = port s
        let d = distanceToPort ship target
        if (s.Phase = Outbound || s.Phase = Haul) && d <= range && onDockSide ship target then
            s.From <- ship.Position
            s.Heading <- ship.Rotation
            s.ApproachVelocity <- ship.Velocity
            s.AlignTime <- 2.8 + d/14.
            enter s (if s.Phase = Outbound then AlignModule else AlignClinic)
            true
        else false

    // A soft capture brings the ship the last metres to the airlock.
    let mooring s (ship: Ship) =
        let first = s.Phase = AlignModule || s.Phase = Transfer
        let at = if first then transport else clinic
        let target = berth ship.ObbHalf.X at
        if not (aligning s) then target,Quat.identity
        else
            // Geschwindigkeit abbauen, parallel stellen, die letzten Meter
            // senkrecht auf den Sattel bzw. seitlich zur Schleuse der Martha.
            let u = saturate (s.Time / s.AlignTime)
            let drift = s.ApproachVelocity * (0.24 * (1.-exp (-s.Time/0.24)))
            let p = s.From+drift
            let start = Vec3(max p.X (at.X+18.+ship.ObbHalf.X),p.Y,p.Z)
            let standOff = if first then Vec3(0.,3.6,0.) else Vec3(3.6,0.,0.)
            let slide = ease (u/0.74)
            let close = ease ((u-0.74)/0.26)
            let pos = Vec3.lerp start (target+standOff) slide - standOff*close
            pos,Quat.slerp s.Heading Quat.identity (ease (u/0.65))

    let advance s dt =
        s.Time <- s.Time + dt
        match s.Phase with
        | AlignModule | AlignClinic when s.Time >= couplingTime s ->
            let extra = s.Time - couplingTime s
            enter s (if s.Phase = AlignModule then Transfer else Evacuate)
            s.Time <- min 6. extra
        | Transfer when s.Radio = Undecided -> s.Time <- min choiceAt s.Time
        | Transfer ->
            if s.Time >= cutAt && s.Cell <> Open then s.Cell <- Cut
            if s.Time >= castOff s then enter s Haul
        | Evacuate when s.Time >= evacuation -> enter s Release
        | _ -> ()

    /// At first the blip vanishes behind the hull. The close passes give
    /// the player another chance to follow it with the optics.
    let contact t = t >= 17. && (t < 31. || t >= 44.)
    let canTrack s = s.Phase = Evacuate && contact s.Time && s.Time < 62.
    let lockTime = 1.5
    let readerAt = 85.
    let scanDuration = 5.2
    let identifiedAt = readerAt + scanDuration
    let eva t = t >= hatchOpens && t < readerAt
    let observe s tracking dt =
        if canTrack s then
            // Nur Zeit innerhalb des Sichtfensters zählt, auch bei niedrigen FPS.
            let visible = (if s.Time < 31. then 31. else 62.) - s.Time
            s.Spotted <- if tracking then min lockTime (s.Spotted + min dt visible) else 0.
            if s.Spotted >= lockTime then s.Reacquired <- true
        else s.Spotted <- 0.

    /// Auf dem Weg zur Martha taucht für drei Sekunden etwas im Heck auf und ist wieder weg.
    let shadowDistance = 1650.
    let shadowDuration = 3.2
    let shadowed s =
        match s.Shadow with
        | Some (since,point) when s.Phase = Haul && s.Time - since < shadowDuration ->
            Some (point + Vec3(-58.,9.,20.) * (s.Time - since))
        | _ -> None
    let glimpse s (ship: Ship) =
        if s.Phase = Haul && s.Shadow.IsNone && Vec3.distance ship.Position clinic < shadowDistance then
            s.Shadow <- Some (s.Time, ship.Position + Quat.rotateVec3 ship.Rotation (Vec3(150.,95.,680.)))
            true
        else false

    // ---------------------------------------------------------------------------------
    //  Bahnen während der zwei Minuten
    // ---------------------------------------------------------------------------------

    let suitAt halfWidth t =
        let port = modulePort halfWidth clinic
        // Abstoßen, über das Seitenleitwerk gleiten, zur Kanzel abbremsen.
        let f = saturate ((t-hatchOpens)/14.)
        let glide = f * (1. + f * (1.-f))
        let arc = sin (f*System.Math.PI)
        let point = Vec3.lerp (port + Vec3(2.4,0.,0.)) fighterSeat glide + Vec3(3.2*arc,4.2*arc,0.)
        // Sie beginnt in der Kammer und muss erst geradeaus durch den Schleusenring.
        let x = point.X - 1.3*(1.-ease ((t-71.)/1.5))
        let out = ease ((t-71.35)/1.9)
        // Unter einem breiten Rumpf gleitet sie flach bis neben die Bordwand und steigt erst dort.
        let wide = saturate ((halfWidth-2.7)/1.5)
        let edge = port.X + halfWidth + 0.9
        let aside = ease ((t-71.4)/2.6) * (1.-ease ((t-77.)/3.))
        let rise = out + wide*(ease ((t-73.5)/4.5)-out)
        Vec3(x + wide*aside*max 0. (edge-x),port.Y+(point.Y-port.Y)*rise,port.Z+(point.Z-port.Z)*out)

    /// Ist der Letzte drüben, kreisen die beiden vor der Schleuse, bis Vier abkoppelt.
    let private circling (from: Vec3) shrink t =
        let u = t - evacuation
        let center = clinic + Vec3(48.,18.,-186.)
        let angle = u - 1.1*(1.-exp (-u/1.1))
        let r = (from-center) * (1. + (shrink-1.)*ease (u/3.))
        center + Quat.rotateVec3 (Quat.fromAxisAngle Vec3.unitY angle) r + Vec3.unitY*(8.*sin (angle*1.3))

    // Same physical positions for the markers, the models and the hand-off
    // to flight physics. A bank to starboard at the last instant saves Vier.
    let private bugTurn = clinic + Vec3(68.,18.,-131.)
    let bugAt t =
        if t >= evacuation then circling bugTurn 1. t else
        let a = (t-44.) * 0.154
        let radius = 72. + 198. * (1.-saturate ((t-36.)/62.))
        let orbit = Vec3(47.+0.73*radius*sin a, 17.+0.11*radius*cos (a*1.6), -45.-radius*cos a)
        // Der erste Überflug führt über die Martha, dann hinter ihren Rumpf.
        let pass = 58. * ease ((t-22.)/5.) * (1.-ease ((t-29.)/4.))
        let approach = Vec3.lerp (Vec3(207.,58.,-760.)) orbit (ease ((t-17.)/14.)) + Vec3.unitY * pass
        let run = Vec3.lerp (Vec3(35.,15.,-174.)) (Vec3(34.,4.,-16.)) (ease ((t-109.)/6.))
        let turn = Vec3.lerp run (bugTurn-clinic) (ease ((t-114.)/6.))
        clinic + Vec3.lerp approach turn (ease ((t-99.)/10.))

    let bugRotation t =
        let along time = Quat.lookRotation (bugAt (time+0.05) - bugAt time) Vec3.up
        if t < 118.8 then along t
        else Quat.slerp (along 118.8) (along (max t 120.6)) (ease ((t-118.8)/2.2))

    let private wingTurn = clinic + Vec3(19.,14.,-85.)
    let wingAt t =
        if t >= evacuation then circling wingTurn 0.62 t else
        let intercept = Vec3.lerp fighter (clinic + Vec3(24.,12.,-34.)) (ease ((t-101.)/10.))
        Vec3.lerp intercept wingTurn (ease ((t-113.)/7.))
    let breakAt = 113.
    let wingRotation t =
        let aim time = Quat.lookRotation (bugAt time - wingAt time) Vec3.up
        if t < breakAt then Quat.slerp fighterRot (aim t) (ease ((t-98.)/5.))
        else
            // Nach der Salve ausweichen. Beim Kreuzen der Flugbahnen
            // nicht mit der Nase bis zum Heck hinter dem Käfer herdrehen.
            let bank = 0.76 * sin (System.Math.PI * ease ((t-breakAt)/4.)) + 0.55 * ease ((t-evacuation)/2.)
            let turn = Quat.slerp (aim breakAt) Quat.identity (ease ((t-breakAt)/2.))
            Quat.slerp turn (aim (max evacuation t)) (ease ((t-115.)/5.)) * Quat.fromAxisAngle Vec3.unitZ bank

    /// Uhr der beiden Jäger: Sie läuft weiter, solange Vier noch am Modul hängt.
    let skirmish s =
        match s.Phase with
        | Evacuate -> s.Time
        | Release -> evacuation + s.Time
        | _ -> 0.

    // The bearing Vier sends lets Claire take down the shield on her first pass.
    let openingShield s capacity = if s.Reacquired then 0. else capacity

    /// Weit genug von der Martha weg, um Kurs auf Kestrel zu nehmen.
    let clearDistance = 950.
    let homeward (p: Vec3) = Vec3.distance p clinic >= clearDistance

    // ---------------------------------------------------------------------------------
    //  Rümpfe
    // ---------------------------------------------------------------------------------

    /// Mitte und halbe Kanten der festen Rümpfe. Das Modul an der Martha kommt nach dem Abkoppeln dazu.
    let transportHull = transport, Vec3(18.,13.,64.)
    let clinicHull = clinic + Vec3(0.,2.,0.), Vec3(18.,15.,62.)

    let push (center: Vec3, half: Vec3) (ship: Ship) =
        let d = ship.Position - center
        let hw = ship.ObbHalf.X
        if abs d.Z < half.Z+hw && abs d.X < half.X+hw && abs d.Y < half.Y+hw then
            let nx,ny,nz = half.X+hw-abs d.X, half.Y+hw-abs d.Y, half.Z+hw-abs d.Z
            let axis v = if v >= 0. then 1. else -1.
            let n,depth =
                if nx <= ny && nx <= nz then Vec3(axis d.X,0.,0.),nx
                elif nz < ny then Vec3(0.,0.,axis d.Z),nz
                else Vec3(0.,axis d.Y,0.),ny
            ship.Position <- ship.Position + n * depth
            ship.Velocity <- ship.Velocity - n * min 0. (Vec3.dot n ship.Velocity)

    // Leave the open flight lane alongside the ships clear, including for
    // the frigate. Keep friend and foe out of the hulls.
    let separate s halfWidth (ship: Ship) =
        push transportHull ship
        push clinicHull ship
        // Direkt nach dem Abkoppeln liegt das Schiff noch auf dem Sattel.
        if s.Phase = Withdraw || (s.Phase = Defend && s.Time > 4.) then
            push (modulePort halfWidth clinic, Vec3(2.,1.9,4.4)) ship

    /// Der Schild ist weg und die Hülle halb durch: Vier braucht eine Pause.
    let smoking (ship: Ship) = ship.Shield <= 0. && ship.Hull < 0.5*ship.MaxHull

    /// Liegt der Punkt in einem der beiden Rümpfe?
    let solid (p: Vec3) =
        let inside (center: Vec3, half: Vec3) =
            let d = p - center
            abs d.X < half.X*0.86 && abs d.Y < half.Y*0.80 && abs d.Z < half.Z*0.95
        inside clinicHull || inside transportHull

    // ---------------------------------------------------------------------------------
    //  Landung auf Kestrel
    // ---------------------------------------------------------------------------------

    // Die Ocelot dreht vor dem Tor und gleitet mit dem Heck voran durch
    // die lichte Öffnung. Erst senken, wenn der Rumpf über dem Bock steht.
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

    let carrierAt t = Vec3(5.,3.,166.-106.*ease (t/17.))
    /// Die Martha folgt mit den 23 Geretteten und bleibt draußen auf Reede.
    let clinicAt t = Vec3(-74.,4.,322.-70.*ease (t/17.))

    /// Erst zu Ende reden, dann meldet sich Kestrel.
    let dockCall s = max 1. s.DockCallAt
    let dockTalk = 32.5
    let arrivalDone s = s.Time >= dockCall s + dockTalk
