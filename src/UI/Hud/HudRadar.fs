namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal HudRadar =
    open HudDrawing
    open HudMarkers

    // Gemeinsamer Gravidar. Reichweite und Kontakte bestimmt das jeweilige Gefecht.
    let visibleContact (hud: HudState) i =
        i >= hud.MaskedContacts.Length || not hud.MaskedContacts.[i]

    let drawRadarBase (hud: HudState) radarRange scanElapsed scanRange =
        let ctx = hud.Ctx
        let cx, cy = hud.Width * 0.5, hud.Height - 66.0
        let rx, ry = 74.0, 30.0
        hud.RadarRange <- radarRange
        hud.RadarReadout <- true
        hud.Reserved.Add(HudLayout.rect (cx-92.0) (cy-52.0) 184.0 102.0)
        // Hintergrund-Gehaeuse
        fill ctx "rgba(3, 12, 23, 0.74)"
        ctx.fillRect (cx - 92.0, cy - 52.0, 184.0, 102.0)
        stroke ctx CyanDim
        ctx.lineWidth <- 1.0
        ctx.strokeRect (cx - 92.0, cy - 52.0, 184.0, 102.0)
        fill ctx Cyan
        ctx.fillRect (cx - 18.0, cy - 52.0, 36.0, 2.0)

        // Radarscheibe (geneigte Ellipse: y = x * ry/rx)
        ctx.save ()
        ctx.translate (cx, cy + 4.0)
        ctx.scale (1.0, ry / rx)
        fill ctx "rgba(8, 28, 46, 0.55)"
        ctx.beginPath ()
        ctx.arc (0.0, 0.0, rx, 0.0, 2.0 * Math.PI)
        ctx.fill ()
        stroke ctx "rgba(120, 230, 255, 0.35)"
        ctx.lineWidth <- 1.5
        ctx.stroke ()
        stroke ctx CyanDim
        ctx.beginPath ()
        ctx.arc (0.0, 0.0, rx * 0.5, 0.0, 2.0 * Math.PI)
        ctx.moveTo (-rx, 0.0)
        ctx.lineTo (rx, 0.0)
        ctx.moveTo (0.0, -rx)
        ctx.lineTo (0.0, rx)
        // Blickkegel nach vorn (oben auf der Scheibe = -Z)
        ctx.moveTo (0.0, 0.0)
        ctx.lineTo (-rx * 0.62, -rx * 0.78)
        ctx.moveTo (0.0, 0.0)
        ctx.lineTo (rx * 0.62, -rx * 0.78)
        ctx.stroke ()
        if scanRange > 0.0 && scanElapsed >= 0.0 && scanElapsed < Recovery.pulseDuration then
            let progress = scanElapsed / Recovery.pulseDuration
            let pulseRadius = rx * (scanRange / radarRange) * min 1.0 (progress / 0.8)
            ctx.globalAlpha <- min 1.0 ((1.0 - progress) / 0.2)
            stroke ctx "#deabf3"
            ctx.lineWidth <- 3.0
            ctx.beginPath ()
            ctx.arc (0.0, 0.0, pulseRadius, 0.0, 2.0 * Math.PI)
            ctx.stroke ()
        ctx.restore ()

    let radarContact (hud: HudState) radarRange (playerPosition: Vec3) toLocal p tint glyph size core =
        let ctx = hud.Ctx
        let cx, baseY = hud.Width * 0.5, hud.Height - 62.0
        let rx, ry = 74.0, 30.0
        let local = Quat.rotateVec3 toLocal (p-playerPosition)
        let struct (offset,foot,tip) = HudLayout.radarOffset radarRange rx ry local
        let x,y = cx+offset,baseY+tip
        stroke ctx tint
        ctx.lineWidth <- 1.2
        if abs (tip-foot) >= 1.0 then
            ctx.beginPath ()
            ctx.moveTo (x-2.0,baseY+foot)
            ctx.lineTo (x+2.0,baseY+foot)
            ctx.moveTo (x,baseY+foot)
            ctx.lineTo (x,y)
            ctx.stroke ()
        HudContacts.symbol ctx glyph x y size
        if core > 0.0 then
            fill ctx tint
            ctx.beginPath ()
            ctx.arc (x,y,core,0.0,2.0*Math.PI)
            ctx.fill ()

    let drawRadarCenter (hud: HudState) radarRange =
        let ctx = hud.Ctx
        let cx, cy = hud.Width * 0.5, hud.Height - 66.0
        let baseY = cy + 4.0
        // Eigenes Schiff in der Mitte
        fill ctx Cyan
        ctx.fillRect (cx - 2.0, baseY - 2.0, 4.0, 4.0)
        ctx.textAlign <- "center"
        ctx.textBaseline <- "top"
        ctx.font <- FontSmall
        fill ctx TextDim
        ctx.fillText ((if hud.Silence then "FUNKSTILLE · " else "GRAVIDAR · ") + number hud radarRange + " m", cx, cy - 46.0)

    /// Merkt Standort und Lage des Gravidars, damit spaetere Zeichner Verbuendete nachtragen.
    let radarFrame (hud: HudState) (origin: Vec3) (toLocal: Quat) =
        hud.RadarOrigin <- origin
        hud.RadarToLocal <- toLocal

    /// Verbuendeter auf dem Gravidar: gruenes Delta. Ohne Gravidar im Frame geschieht nichts.
    let radarFriend (hud: HudState) (p: Vec3) size core =
        if hud.RadarRange > 0.0 then
            radarContact hud hud.RadarRange hud.RadarOrigin hud.RadarToLocal p Green HudContacts.Delta size core

    let radarCapsule (hud: HudState) (p: Vec3) =
        if hud.RadarRange > 0.0 then
            radarContact hud hud.RadarRange hud.RadarOrigin hud.RadarToLocal p "#ffe9b0" HudContacts.Diamond 3.6 1.0

    /// Lage rechts am Gravidar: Zahl der Gegner, der naechste in Metern, Zahl der Verbuendeten.
    /// Im freien Flug ohne Kontakte entfaellt sie.
    let drawRadarReadout (hud: HudState) =
        hud.RadarReadout <- false
        if hud.Hostiles > 0 || hud.Friends > 0 then
            let ctx = hud.Ctx
            let friends = hud.Friends > 0
            let hostile = hud.Hostiles > 0
            let width = 66.0
            let height = if friends then 102.0 else 62.0
            let x = hud.Width * 0.5 + 94.0
            let y = hud.Height - 118.0
            hud.Reserved.Add(HudLayout.rect x y width height)
            fill ctx "rgba(3, 12, 23, 0.74)"
            ctx.fillRect (x, y, width, height)
            stroke ctx CyanDim
            ctx.lineWidth <- 1.0
            ctx.strokeRect (x, y, width, height)
            let mid = x + width * 0.5
            let count = hud.Numbers.[min 999 hud.Hostiles]
            let nearest = if hostile then HudContacts.distanceText hud.Nearest.[0] else "–"
            ctx.textBaseline <- "top"
            fill ctx (if hostile then Red else TextDim)
            ctx.fillRect (x, y, width, 2.0)
            ctx.textAlign <- "center"
            ctx.font <- FontSmall
            ctx.fillText ("FEIND", mid, y + 7.0)
            ctx.font <- FontReadout
            ctx.fillText (count, mid, y + 22.0)
            ctx.font <- FontSmall
            ctx.fillText (nearest, mid, y + 43.0)
            if friends then
                fill ctx Green
                ctx.fillRect (x, y + 62.0, width, 2.0)
                ctx.fillText ("FREUND", mid, y + 69.0)
                ctx.font <- FontReadout
                ctx.fillText (hud.Numbers.[min 999 hud.Friends], mid, y + 82.0)
            ctx.font <- FontSmall

    let drawWorldMarkers (hud: HudState) =
        flushRanges hud
        if hud.RadarReadout then drawRadarReadout hud
        HudContacts.draw hud.Ctx hud.Width hud.Height hud.Reserved hud.Markers

    /// 3D-Sensorschirm (Gravidar) unten in der Bildmitte: zeigt Gegner und nahe
    /// Gross-Asteroiden relativ zur Ausrichtung des eigenen Schiffs mit Hoehenlinien.
    let drawRadar
        (hud: HudState)
        (world: World)
        (sector: SectorDef)
        (school: int)
        (sortie: bool)
        (scanElapsed: float)
        (scanRange: float)
        (alpha: float)
        (playerPosition: Vec3)
        (playerRotation: Quat)
        (target: int)
        =
        let ctx = hud.Ctx
        let cx = hud.Width * 0.5
        let cy = hud.Height - 66.0
        let rx = 74.0
        let ry = 30.0
        // Mit Demodulator teilen sich Kontakte und Scanwelle die erweiterte Skala.
        // Funkstille im Totfeld: Der Gravidar sieht nur noch, was ganz nah ist.
        let radarRange = if hud.Silence then DeadField.SilenceRadar else max 460.0 scanRange

        drawRadarBase hud radarRange scanElapsed scanRange
        radarFrame hud playerPosition (Quat.conjugate playerRotation)

        // Konjugierte Schiffs-Quaternion fuer allokationsfreie Welt->Lokal-Rotation
        let qx = -playerRotation.X
        let qy = -playerRotation.Y
        let qz = -playerRotation.Z
        let qw = playerRotation.W
        let baseY = cy + 4.0

        // 1. Nahe, groessere Asteroiden als dezente Punkte auf der Scheibe
        let field = world.Asteroids
        let ad = field.Data
        fill ctx "rgba(130, 175, 200, 0.42)"

        for i in 0 .. field.Count - 1 do
            let o = i * AsteroidField.Stride
            let radius = float ad.[o + 6]

            if radius >= 9.0 then
                let vx = float ad.[o] - playerPosition.X
                let vy = float ad.[o + 1] - playerPosition.Y
                let vz = float ad.[o + 2] - playerPosition.Z

                if vx * vx + vy * vy + vz * vz < radarRange * radarRange then
                    let tx = 2.0 * (qy * vz - qz * vy)
                    let ty = 2.0 * (qz * vx - qx * vz)
                    let tz = 2.0 * (qx * vy - qy * vx)
                    let lx = (vx + qw * tx + (qy * tz - qz * ty)) / radarRange
                    let lz = (vz + qw * tz + (qx * ty - qy * tx)) / radarRange
                    let px = cx + lx * rx
                    let py = baseY + lz * ry
                    ctx.fillRect (px - 1.2, py - 1.2, 2.4, 2.4)

        // Gleiche Projektion fuer Navigations- und Kampfkontakte. Kurzer Fussstrich
        // auf der Scheibe, Symbol am oberen bzw. unteren Ende der Hoehenlinie.
        let toLocal = Quat.conjugate playerRotation
        let contact = radarContact hud radarRange playerPosition toLocal

        if not sortie && not hud.Intercepted && not hud.Silence && (school = FlightSchool.Off || school = FlightSchool.Dock) then
            contact sector.Outpost.Position Cyan HudContacts.Square 3.3 0.0
            if school = FlightSchool.Off then
                for gate in sector.Gates do
                    if hud.FreightGate = Some gate.TargetSectorId then
                        contact gate.Position Green HudContacts.CargoCrate 5.0 0.0
                    elif hud.CourseGate = Some gate.TargetSectorId then
                        contact gate.Position Cyan HudContacts.Diamond 5.0 0.0
                    else
                        contact gate.Position "#ccb36f" HudContacts.Diamond 3.5 0.0
                if hud.Trading then
                    for site in WreckFields.forSector world.SectorIndex do
                        // Ein unbekanntes Wrack hat noch keinen Kontakt (WELT_REGELN, Abschnitt 4).
                        let known = Discovery.forWreck site.Stock.Id |> Option.forall (fun p -> Discovery.stage p > DiscoveryStage.Unknown)
                        if known then contact site.Position Amber HudContacts.CargoCrate 3.8 0.0

        let enemies = world.Enemies
        for i in 0 .. enemies.Length-1 do
            let heard = not hud.Silence || Vec3.distance enemies.[i].Position playerPosition <= radarRange
            if i <> target && enemies.[i].Alive && heard && visibleContact hud i then
                let enemy = enemies.[i]
                contact (Vec3.lerp enemy.PrevPosition enemy.Position alpha) Red HudContacts.Circle 2.3 2.3
        if target >= 0 then
            let enemy = enemies.[target]
            let p = Vec3.lerp enemy.PrevPosition enemy.Position alpha
            contact p HudContacts.TargetTint HudContacts.Circle 5.2 1.6

        drawRadarCenter hud radarRange
        if scanRange > 0.0 then
            fill ctx "#deabf3"
            ctx.fillText ("[G] Archivscan · " + number hud scanRange + " m", cx, cy + 35.0)

    let drawCustoms (hud: HudState) (vp: Mat4) (blockade: BlockadeState) (f: CapitalFlightState) (player: Vec3) freightSix =
        let ctx = hud.Ctx
        let marker (p: Vec3) tint label size priority =
            project hud vp p.X p.Y p.Z
            let quiet = hud.InCombat && f.Role = 0
            if onScreen hud then
                queueMarker hud HudContacts.Square hud.ScreenX hud.ScreenY size tint priority quiet label ""
            elif f.Role <> 0 && p = CapitalFlight.position then
                let length = max 0.0001 (sqrt (hud.ClipX*hud.ClipX + hud.ClipY*hud.ClipY))
                let dx,dy = hud.ClipX/length,-hud.ClipY/length
                let x = hud.Width*0.5 + dx*max 20.0 (hud.Width*0.5-45.0)
                let y = hud.Height*0.5 + dy*max 20.0 (hud.Height*0.5-130.0)
                queueMarker hud (HudContacts.Bearing(dx,dy)) x y 9.0 tint priority false label ""
        ctx.save ()
        ctx.textBaseline <- "top"
        if f.Role = 0 && Vec3.distance player freightSix < 490.0 then
            let clearance =
                if f.Landing >= CapitalFlight.landingTime then "am Liegeplatz"
                elif blockade.Lifted || blockade.Permit = 2 then "Einflug frei"
                else "wartet auf Freigabe"
            marker freightSix Cyan ("Frachter Sechs · " + clearance) 8.0 60
        let distance = Vec3.distance player CapitalFlight.position
        if not blockade.Lifted then
            marker CapitalFlight.position Amber ("AETHER · Tariff VII · " + string (int distance) + " m") 11.0 (if f.Role <> 0 then 120 else 75)
            if f.Role <> 0 && distance < 460.0 then
                for i in 0..1 do
                    if f.Guns.[i] > 0.0 then marker (CapitalFlight.position+CapitalFlight.gunOffsets.[i]) Red "" 5.5 125
        if f.Role = CapitalFlight.Escort && not blockade.Lifted then
            let ally = CapitalFlight.allyPosition f
            drawFriend hud vp player ally "Kepler Zwei" (f.WingHull / 100.0) 110 true false
            radarFriend hud ally 4.2 1.2
        if f.Role <> 0 && not blockade.Lifted then
            let width = min 356.0 (hud.Width - 32.0)
            fill ctx "rgba(7,16,22,0.92)"
            ctx.fillRect (16.0,123.0,width,63.0)
            hud.Reserved.Add(HudLayout.rect 16.0 123.0 width 63.0)
            ctx.textAlign <- "left"
            fill ctx Amber
            ctx.font <- FontLabel
            let loadout =
                if f.Role = CapitalFlight.Bomber then sprintf "TORPEDOS  %d/2" f.Ammo
                else sprintf "KEPLER ZWEI  %d %% HÜLLE" (int (ceil f.WingHull))
            ctx.fillText (loadout + "     PANZERUNG  " + string (2-f.Hits) + "/2",25.0,131.0,width-18.0)
            let hint =
                if f.Flight > 0.0 then "Torpedo unterwegs"
                elif f.Role = CapitalFlight.Escort then
                    if f.Defeated <> 3 then "Abfangjäger ausschalten · rote Batterien mit Laser"
                    else "Bomber im Anflug · Rückendeckung halten"
                elif distance > CapitalFlight.range then "Auf höchstens 420 m heranfliegen"
                elif distance < 35.0 then "Zu nah · Abstand gewinnen"
                elif f.Lock >= CapitalFlight.lockTime then "Ziel erfasst · J zum Abschuss"
                else "Kreuzer im Visier halten · X bremst"
            fill ctx TextColor
            ctx.font <- FontSmall
            ctx.fillText (hint,25.0,151.0,width-18.0)
            bar ctx 25.0 174.0 (width-18.0) 3.0 (if f.Flight > 0.0 then 1.0-f.Flight else f.Lock/CapitalFlight.lockTime) Amber
        ctx.restore ()

    let drawStation (hud: HudState) (viewProj: Mat4) (aspect: float) (outpost: Outpost) (position: Vec3) (dockBlocked: bool) =
        let p = outpost.Position
        let distance = Vec3.distance p position
        project hud viewProj p.X p.Y p.Z
        let x,y,glyph =
            if onScreen hud then hud.ScreenX,hud.ScreenY,HudContacts.Square
            else
                let dx,dy = hud.ClipX / max 0.01 aspect,-hud.ClipY
                let length = sqrt (dx*dx + dy*dy)
                let nx,ny = if length < 0.001 then 0.0,1.0 else dx/length,dy/length
                hud.Width*0.5 + nx*max 16.0 (hud.Width*0.5-30.0),
                hud.Height*0.5 + ny*max 16.0 (hud.Height*0.5-186.0),HudContacts.Bearing(nx,ny)
        let docking = Universe.evaluateDocking outpost position dockBlocked
        let prompt =
            match docking with
            | ReadyToDock _ -> "[B] Andocken · Handel & Ausrüstung"
            | BlockedByCombat _ -> "Dock gesperrt · Sektor sichern"
            | _ -> "Anfliegen · Dockradius " + string (int outpost.DockRadius) + " m"
        match docking with
        | ReadyToDock _ when hud.InCombat ->
            queueMarker hud glyph x y 5.0 Cyan 100 false ("[B] Andocken · " + string (int distance) + " m") ""
        | _ ->
            let far = distance > FarPlace
            queueMarker hud glyph x y 10.0 Cyan 100 hud.InCombat (outpost.Name + " · " + range far distance) (if far then "" else prompt)

    /// Short streaks expand from the projected direction of travel after a jump.
    let drawJumpTransit (hud: HudState) (viewProj: Mat4) (position: Vec3) (direction: Vec3) progress =
        let vanishing = position + direction * 1000.0
        project hud viewProj vanishing.X vanishing.Y vanishing.Z
        if hud.ClipW > 1e-3 then
            let x, y = hud.ScreenX, hud.ScreenY
            let strength = (1.0 - progress) ** 1.6
            let ctx = hud.Ctx
            ctx.save ()
            stroke ctx "#bceaff"
            ctx.lineWidth <- 1.1
            for i in 0 .. 63 do
                let angle = float i * 2.39996323
                let seed = float ((i * 47 + 13) % 67) / 67.0
                let distance = 0.14 + seed * 0.57 + progress * (0.28 + 0.67 * seed)
                let tail = distance - strength * (0.024 + seed * 0.13)
                let dx, dy = cos angle * hud.Width, sin angle * hud.Height
                ctx.globalAlpha <- strength * (0.3 + 0.6 * seed)
                ctx.beginPath ()
                ctx.moveTo(x + dx * tail, y + dy * tail)
                ctx.lineTo(x + dx * distance, y + dy * distance)
                ctx.stroke ()
            ctx.restore ()

    /// Markiert die Sprungtore des aktuellen Sektors im 3D-Raum mit Zielnamen und Distanz.
    let drawJumpGates (hud: HudState) (viewProj: Mat4) (sector: SectorDef) (position: Vec3) =
        for gate in sector.Gates do
            let distance = Vec3.distance gate.Position position
            // Nah am Tor rückt die Marke über den Ring, damit die Durchfahrt frei bleibt.
            let p = if distance < 120.0 then gate.Position + Quat.up (Universe.gateRotation sector gate) * 30.0 else gate.Position
            project hud viewProj p.X p.Y p.Z
            if onScreen hud then
                let far = distance > FarPlace
                let title = gate.Label + " · " + range far distance
                if hud.FreightGate = Some gate.TargetSectorId then
                    queueMarker hud HudContacts.CargoCrate hud.ScreenX hud.ScreenY 9.0 Green 75 hud.InCombat ("Frachtkurs · " + title) ""
                elif hud.CourseGate = Some gate.TargetSectorId then
                    queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY 9.0 Cyan 72 hud.InCombat ("Kurs · " + title) ""
                elif far then
                    queueFar hud HudContacts.Diamond hud.ScreenX hud.ScreenY 8.0 Amber 50 title ""
                else
                    queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY 8.0 Amber 50 hud.InCombat title ""

    /// A seized liner broadcasts locally. Ordinary contacts still require looking at the hull.
    let drawTraffic (hud: HudState) viewProj (fleet: Traffic.Fleet) position =
        if hud.InCombat then
            // Im Gefecht zaehlt nur, wer hilft: FTA-Besatzungen in Deckungsreichweite
            // (FleetDefense) sind Verbuendete. Die beiden naechsten nennen Rufzeichen und Entfernung.
            let reach = 780.0 * 780.0
            let mutable first = reach
            let mutable second = reach
            for entry in fleet.Contacts do
                match entry with
                | Some ship when Traffic.isFta Traffic.models.[int ship.Class] ->
                    let d = Vec3.distanceSq ship.Position position
                    if d < first then
                        second <- first
                        first <- d
                    elif d < second then second <- d
                | _ -> ()
            if first < reach then
                for entry in fleet.Contacts do
                    match entry with
                    | Some ship when Traffic.isFta Traffic.models.[int ship.Class] ->
                        let d = Vec3.distanceSq ship.Position position
                        if d < reach then
                            let named = d <= second
                            let callsign =
                                if named then
                                    let cut = ship.Detail.IndexOf " · "
                                    if cut > 0 then ship.Detail.Substring(0, cut) else ship.Name
                                else ""
                            drawFriend hud viewProj position ship.Position callsign 1.0 44 false (not named)
                            radarFriend hud ship.Position 3.2 0.0
                    | _ -> ()
        else
            let radius = min 90.0 (hud.Height*0.13)
            let mutable best = radius*radius
            let mutable contact = None
            let mutable sx,sy = 0.0,0.0
            for entry in fleet.Contacts do
                match entry with
                | Some ship ->
                    let p = ship.Position
                    let reach = if ship.Broadcast || Traffic.models.[int ship.Class].FleetRole <> "" then 850.0 else 600.0
                    if Vec3.distanceSq p position <= reach*reach then
                        project hud viewProj p.X p.Y p.Z
                        if onScreen hud then
                            if ship.Broadcast then
                                let tint = if ship.Class = Traffic.ShipClass.Registrar then Cyan else Amber
                                queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 tint 43 false ship.Name ship.Detail
                            else
                                let dx,dy = hud.ScreenX-hud.Width*0.5, hud.ScreenY-hud.Height*0.5
                                let score = dx*dx + dy*dy
                                if score < best then
                                    best <- score
                                    contact <- entry
                                    sx <- hud.ScreenX
                                    sy <- hud.ScreenY
                | None -> ()
            match contact with
            | Some ship ->
                let model = Traffic.models.[int ship.Class]
                let tint =
                    if Traffic.isStealth model then "#5ee8ff"
                    elif Traffic.isNox model then "#ff6e5c"
                    elif Traffic.isFta model then "#ffce7b"
                    elif model.FleetRole <> "" then "#d2abff"
                    elif model.Aether then Amber else Cyan
                let distance = int (Vec3.distance ship.Position position)
                queueMarker hud HudContacts.Circle sx sy 4.0 tint 36 false ship.Name (ship.Detail + " · " + string distance + " m")
            | None -> ()

    /// Bemerkter, aber noch nicht benannter Ort: eine Frage ohne Entfernung (WELT_REGELN R2).
    let private noticedDetail (place: DiscoveryPlace) (edge: float) =
        let progress = Discovery.peilProgress place
        if progress > 0.0 then sprintf "Peilung %d %%" (int (100.0 * progress))
        elif edge > place.PeilRange then "Zu weit für eine Peilung · näher heran"
        else "Nase darauf halten zum Peilen"

    /// Liegt die Bildschirmposition des letzten `project` nahe der Bildmitte?
    let private nearCentre (hud: HudState) =
        Math.Sqrt((hud.ScreenX - hud.Width * 0.5) ** 2.0 + (hud.ScreenY - hud.Height * 0.5) ** 2.0) < hud.Height * 0.2

    /// Zeigt einen bemerkten Ort als Frage. Liefert false, wenn der Ort benannt ist und
    /// normal gezeichnet werden soll.
    let private drawUnnamed (hud: HudState) (viewProj: Mat4) glyph tint (place: DiscoveryPlace option) (anchor: Vec3) (edge: float) =
        match place with
        // Die laufende Spur zeichnet drawSpur; ein benanntes Wrack behält seine Bergungsanzeige.
        | Some place when Discovery.isLead place && (place.Class <> Find || not (Discovery.isNamed place)) -> true
        | Some place when not (Discovery.isNamed place) ->
            if Discovery.stage place = DiscoveryStage.Noticed && not hud.InCombat && edge <= place.LureRange then
                project hud viewProj anchor.X anchor.Y anchor.Z
                if onScreen hud then
                    if edge <= FarPlace then
                        queueMarker hud glyph hud.ScreenX hud.ScreenY 4.0 tint 30 (not (nearCentre hud))
                            place.Unknown (noticedDetail place edge)
                    else
                        // Fern steht unter der Frage nur, was man gerade tun kann: peilen.
                        let peiling = Discovery.peilProgress place > 0.0
                        let hint = if peiling || edge <= place.PeilRange then noticedDetail place edge else ""
                        if peiling then
                            queueMarker hud glyph hud.ScreenX hud.ScreenY 4.0 tint 30 false place.Unknown hint
                        else
                            queueFar hud glyph hud.ScreenX hud.ScreenY 4.0 tint 30 place.Unknown hint
            true
        | _ -> false

    /// Die laufende Spur: im Bild mit Beschreibung, sonst als Peilung am Bildrand. Bis der
    /// Ort benannt ist, steht dort keine Entfernung (WELT_REGELN R2).
    let drawSpur (hud: HudState) (viewProj: Mat4) (aspect: float) sector (drift: Vec3 option) (position: Vec3) surveyPin =
        match Discovery.currentLead () with
        | Some place when place.Sector = sector && surveyPin <> Some place.Key && not hud.InCombat && not hud.Silence ->
            match Discovery.extent place drift with
            | Some (centre, radius) ->
                let named = Discovery.isNamed place
                let distance = Vec3.distance centre position
                let localMarker =
                    match place.Source with
                    | Workshop _ -> named && distance <= 430.
                    | _ when sector = HerrfortSites.sector -> named && distance < radius + 420.
                    | _ when sector = EissenSites.sector -> named && distance < radius + 480.
                    | _ when RimSites.contains sector -> named && distance <= radius + place.NameRange
                    | _ -> place.Class = Find && named && distance <= WreckFields.MarkerRange
                if not localMarker && distance > radius then
                    let anchor = centre + Vec3(0.0, min 200.0 (radius * 0.45), 0.0)
                    project hud viewProj anchor.X anchor.Y anchor.Z
                    let x, y, glyph =
                        if onScreen hud then hud.ScreenX, hud.ScreenY, HudContacts.Diamond
                        else
                            let dx, dy = hud.ClipX / max 0.01 aspect, -hud.ClipY
                            let length = sqrt (dx * dx + dy * dy)
                            let nx, ny = if length < 0.001 then 0.0, 1.0 else dx / length, dy / length
                            hud.Width * 0.5 + nx * max 16.0 (hud.Width * 0.5 - 30.0),
                            hud.Height * 0.5 + ny * max 16.0 (hud.Height * 0.5 - 186.0),
                            HudContacts.Bearing(nx, ny)
                    let far = distance - radius > FarPlace
                    let title = if named then Discovery.name place + " · " + range far distance else "Spur · " + place.Unknown
                    let detail =
                        if named then
                            match place.Source with
                            | Workshop i -> sprintf "%s · +%d CR Spur" OfenSites.all.[i].Site.Role Discovery.LeadBonus
                            | _ when far -> sprintf "Spur · +%d CR" Discovery.LeadBonus
                            | _ -> sprintf "Spur · anfliegen und vermessen · +%d CR" Discovery.LeadBonus
                        else noticedDetail place (distance - radius)
                    let shown =
                        if not far then true
                        elif named then underSight hud x y < infinity
                        else Discovery.peilProgress place > 0.0 || distance - radius <= place.PeilRange
                    queueMarker hud glyph x y 7.0 "#ffd27a" 80 false title (if shown then detail else "")
            | None -> ()
        | _ -> ()

    let drawWrecks (hud: HudState) (viewProj: Mat4) sector recoveries (position: Vec3) =
        for site in WreckFields.forSector sector do
            let distance = Vec3.distance site.Position position
            let anchor = site.Position + Vec3(0.0, 13.0, 0.0)
            if drawUnnamed hud viewProj HudContacts.CargoCrate Amber (Discovery.forWreck site.Stock.Id) anchor (distance - 40.0) then ()
            elif distance <= WreckFields.MarkerRange then
                let p = site.Position + Vec3(0.0, 13.0, 0.0)
                project hud viewProj p.X p.Y p.Z
                if onScreen hud then
                    let stock = WreckFields.remaining recoveries site
                    let title = site.Name + " · " + string (int distance) + " m"
                    let voice = WreckVoices.state stock.Id
                    let tint, detail =
                        if not (WreckFields.hasLoot stock) then
                            CyanDim, (match voice with
                                      | Kept -> "Geborgen · Stimme im Archiv"
                                      | Cut -> "Geborgen · Notruf gekappt"
                                      | Sending -> "Bereits geborgen")
                        elif distance <= WreckFields.SalvageRange then
                            match voice with
                            | Sending ->
                                Amber, sprintf "Notruf wird aufgezeichnet %d %% · [G] kappen und bergen" (int (100.0 * WreckVoices.recorded stock.Id))
                            | Kept -> Amber, "Stimme gesichert · [G] Bergen"
                            | Cut -> Amber, "[G] Bergen"
                        elif voice = Sending then Amber, "Sendet noch · Bergung ab 65 m"
                        else Amber, "Bergung ab 65 m"
                    queueMarker hud HudContacts.CargoCrate hud.ScreenX hud.ScreenY 8.0 tint 65 (hud.InCombat && distance > WreckFields.SalvageRange) title detail

    /// Sehenswürdigkeiten des Sektors: aus der Ferne ein dezentes Symbol, in der Nähe der Name.
    let drawSights (hud: HudState) (viewProj: Mat4) sector (position: Vec3) time enhanced =
        for station in Habitats.inSector sector do
            let p = station.Position
            let distance = Vec3.distance p position
            let place = Discovery.forSight sector station.Name
            let workPrompt =
                match place with
                | Some x when sector=ThetaLayout.sector && not hud.InCombat && Discovery.isNamed x &&
                              distance <= station.Radius + x.NameRange ->
                    ThetaRules.marker x.Key time |> Option.map (fun (aim,hint) -> aim,Cyan,hint)
                | Some { Source = Workshop i; Key = key } when distance <= 430. ->
                    OfenSurvey.prompt key |> Option.map (fun hint -> OfenSurvey.target OfenSites.all.[i],Amber,hint)
                | Some x when sector = EchoLayout.sector && EchoExpedition.isSite x.Key && not hud.InCombat &&
                              distance <= station.Radius + x.NameRange && Discovery.stage x = DiscoveryStage.Named ->
                    let aim,hint = EchoExpedition.guide x.Key position
                    Some (aim,(if x.Key="ew-schleuse" then Cyan else Amber),hint)
                | Some x when sector = HerrfortSites.sector && not hud.InCombat &&
                              distance < station.Radius + 420. && Discovery.stage x = DiscoveryStage.Named ->
                    let aim = HerrfortRules.aim x.Key p time
                    let color = if HerrfortRules.waiting x.Key time then Red else Cyan
                    Some (aim,color,HerrfortRules.hint x.Key time enhanced)
                | Some x when sector = EissenSites.sector && not hud.InCombat &&
                              distance < station.Radius + 480. && Discovery.stage x = DiscoveryStage.Named ->
                    let color =
                        match x.Key with
                        | key when EissenRules.waiting key time -> Red
                        | "ei-spalt" | "ei-schacht" | "ei-saege" | "ei-warte" -> Cyan
                        | _ -> Amber
                    Some (EissenRules.aim x.Key p time,color,EissenRules.hint x.Key time enhanced)
                | Some x when x.Key = "dm-strom" && not hud.InCombat && distance <= station.Radius + x.NameRange &&
                              Discovery.stage x = DiscoveryStage.Examined && DortmondRules.unlocked () ->
                    Some (p,Cyan,"Ladebucht frei · unter 6 m/s · Schild bis 120 %")
                | Some x when RimSites.contains sector && not hud.InCombat &&
                              distance <= station.Radius + x.NameRange &&
                              (Discovery.stage x = DiscoveryStage.Named ||
                               (VeilRules.repeatable x.Key && Discovery.stage x = DiscoveryStage.Examined)) ->
                    let color =
                        match x.Key with
                        | "dm-bremse" when DortmondRules.braking time -> Amber
                        | "dm-westwind" | "dm-seil" | "dm-waage" | "dm-mathilde"
                        | "dm-bremse" | "dm-bruecke" | "dm-strom" | "dm-linde"
                        | "bf-kern" | "bf-segel" | "bf-mare" | "bf-nacht" | "bf-licht"
                        | "bf-gabel" | "bf-wache" | "bf-staffel" | "bf-kai" | "bf-auge" -> Cyan
                        | "bf-zug" -> "#63f998"
                        | "dm-boot" | "dm-boje" | "bf-lotte" -> "#f8fcff"
                        | _ when RimRules.waiting x.Key time -> Red
                        | _ -> Amber
                    let aim =
                        if sector = RimSites.bielefehlt then BielefehltRules.aim x.Key (RimRules.target x.Key p time) position time
                        elif x.Key = "dm-linde" then DortmondRules.aim x.Key p position time
                        else RimRules.target x.Key p time
                    Some (aim,color,RimRules.hint x.Key time enhanced)
                | _ -> None
            let edge =
                match place with
                | Some { Source = ZoneSight (_,_,r) } -> distance - r
                | _ -> distance - station.Radius
            match workPrompt with
            | Some (aim,tint,hint) ->
                // Im Bauwerk verschwindet die Mitte oft hinter dem Cockpit.
                // Bedienhinweise bleiben auch dort lesbar.
                project hud viewProj aim.X aim.Y aim.Z
                let x,y =
                    if onScreen hud then hud.ScreenX,hud.ScreenY
                    else hud.Width*0.5,hud.Height*0.63
                let title = sprintf "%s · %d m" station.Name (int (Vec3.distance position aim))
                queueMarker hud HudContacts.Diamond x y 6.0 tint 96 false title hint
            | None when (match place with Some ({ Source = Workshop _ } as x) -> Discovery.isLead x | _ -> false) -> ()
            | None when drawUnnamed hud viewProj HudContacts.Circle Cyan place p edge -> ()
            | None when distance > station.Radius ->
                project hud viewProj p.X p.Y p.Z
                if onScreen hud then
                    let showName = not hud.InCombat && (nearCentre hud || distance < station.Radius+400.)
                    let far = distance - station.Radius > FarPlace
                    let detail =
                        match place with
                        | Some ({ Source = Workshop _ } as x) ->
                            if Discovery.stage x = DiscoveryStage.Examined then "Untersucht"
                            else station.Role
                        | Some x when x.Key="th-klinik" -> station.Role + " · Kein Andocken"
                        | Some x when x.Sector = EchoLayout.sector || x.Sector = ThetaLayout.sector ||
                                      x.Sector = HerrfortSites.sector || x.Sector = EissenSites.sector ||
                                      RimSites.contains x.Sector ->
                            if Discovery.stage x = DiscoveryStage.Examined then "Vermessen" else station.Role
                        | Some x when Discovery.stage x = DiscoveryStage.Examined -> "Vermessen · " + station.Role
                        | Some _ -> (if far then "" else "Mitte durchfliegen · ") + station.Role
                        | None -> station.Role + " · Kein Andocken"
                    let title = station.Name + " · " + range far distance
                    if far then
                        queueFar hud HudContacts.Circle hud.ScreenX hud.ScreenY 6.0 Cyan 32 title detail
                    else
                        queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 6.0 Cyan 32 (not showName) title detail
            | None -> ()
        for s in SectorSights.markedFor sector do
            let distance = Vec3.distance s.Position position
            let p = s.Position + Vec3(0.0, min 200.0 (s.Radius * 0.45), 0.0)
            let place = Discovery.forSight sector s.Name
            let tint =
                if (sector = EchoLayout.sector && s.Position = EchoLayout.ring) ||
                   (sector = ThetaLayout.sector && s.Position = ThetaLayout.bermuda) then Red
                else Cyan
            if drawUnnamed hud viewProj HudContacts.Circle tint place p (distance - s.Radius) then ()
            elif distance > s.Radius then
                project hud viewProj p.X p.Y p.Z
                if onScreen hud then
                    // Benannte Orte nennen Namen und Distanz, sobald die Nase auf sie zeigt.
                    let near = (distance < 700.0 || nearCentre hud) && not hud.InCombat
                    let far = distance - s.Radius > FarPlace
                    let detail =
                        match place with
                        | Some place when Discovery.stage place = DiscoveryStage.Examined -> "Vermessen"
                        | Some _ -> if far then "Noch nicht vermessen" else "Noch nicht vermessen · anfliegen"
                        | None -> ""
                    let title = s.Name + " · " + range far distance
                    if far then queueFar hud HudContacts.Circle hud.ScreenX hud.ScreenY 4.0 tint 25 title detail
                    else queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 4.0 tint 25 (not near) title detail

    /// Das Wanderfeld oder der Tiegel-Konvoi: Name und Distanz, sobald er nah ist oder die Nase darauf zeigt.
    let drawDrift (hud: HudState) (viewProj: Mat4) sector (orbit: DriftOrbit option) (centre: Vec3 option) (position: Vec3) =
        match orbit, centre with
        | Some o, Some c ->
            let distance = Vec3.distance c position
            let place = Discovery.forDrift sector
            if drawUnnamed hud viewProj HudContacts.Circle Green place c (distance - o.Tube) then ()
            elif distance > o.Tube then
                project hud viewProj c.X c.Y c.Z
                if onScreen hud then
                    let near = (distance < 900.0 || nearCentre hud) && not hud.InCombat
                    let far = distance - o.Tube > FarPlace
                    let title = o.Name + " · " + range far distance
                    let detail = "Treibt auf eigener Bahn · etwas Erz im Pulk"
                    if far then queueFar hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 Green 28 title detail
                    else queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 Green 28 (not near) title detail
        | None, Some c when sector = 1 || sector = EchoLayout.sector || sector = ThetaLayout.sector ->
            let reach = if sector = 1 then 140. elif sector = ThetaLayout.sector then 115. else 130.
            let distance = Vec3.distance c position
            let place = Discovery.forDrift sector
            if drawUnnamed hud viewProj HudContacts.Circle Green place c (distance - reach) then ()
            elif distance > reach then
                project hud viewProj c.X c.Y c.Z
                if onScreen hud then
                    let near = (distance < 900.0 || nearCentre hud) && not hud.InCombat
                    let title,hint =
                        if sector = 1 then "Tiegel-Konvoi »Glutfluss«", "Windschatten hinter kaltem Tiegel kühlt"
                        elif sector = ThetaLayout.sector then ThetaCycle.probeName, "2 Sekunden im Kielwasser bleiben"
                        else EchoCycle.courierName, "Eigene Kennung · im Kielwasser Schild laden"
                    let far = distance - reach > FarPlace
                    let label = title + " · " + range far distance
                    if far then queueFar hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 Green 28 label ""
                    else queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 Green 28 (not near) label hint
        | _ -> ()

    /// Sektorlage: der offene Einsatz (am Bildrand als Peilung) und die Erznester des
    /// Sektors mit ihren noch ungebrochenen Erzadern.
    let drawSectorOps (hud: HudState) (viewProj: Mat4) (aspect: float) sector (op: SectorOp option) packets link (asteroids: AsteroidField) (position: Vec3) (log: OuterRoutes.FlightLog) time (poiLog: SectorPoi.Log) drift flightTime =
        let bearing (p: Vec3) glyph =
            project hud viewProj p.X p.Y p.Z
            if onScreen hud then hud.ScreenX,hud.ScreenY,glyph
            else
                let dx,dy = hud.ClipX / max 0.01 aspect,-hud.ClipY
                let length = sqrt (dx*dx + dy*dy)
                let nx,ny = if length < 0.001 then 0.0,1.0 else dx/length,dy/length
                hud.Width*0.5 + nx*max 16.0 (hud.Width*0.5-30.0),
                hud.Height*0.5 + ny*max 16.0 (hud.Height*0.5-186.0),HudContacts.Bearing(nx,ny)
        let guide point label detail =
            let x,y,glyph = bearing point HudContacts.Diamond
            let distance = Vec3.distance position point
            queueMarker hud glyph x y 8.0 "#ffcc7b" 90 hud.InCombat (label + " · " + range (distance > FarPlace) distance) (kept hud x y distance detail)
        let adventure = Adventures.active poiLog sector |> Option.map (fun id -> id,Adventures.stage poiLog id)
        match adventure with
        | Some (_,Adventures.Search (i,place)) ->
            match Discovery.extent place drift with
            | Some (point,radius) ->
                let named = Discovery.isNamed place
                if not named || Vec3.distance position point > radius + place.NameRange then
                    guide point (if named then Discovery.name place else place.Unknown) (sprintf "Abenteuer %d/5 · Spur verfolgen" i)
            | None -> ()
        | Some (_,Adventures.Choose) ->
            if not hud.InCombat then
                guide Universe.sectors.[sector].Outpost.Position "Abenteuer 3/5" "Mit F7 über den Einsatz entscheiden"
        | Some (id,Adventures.Finale) ->
            if Adventures.pathOf id = 1 then
                guide (Adventures.pod sector flightTime) "Rettungskapsel" (Adventures.hint id)
            else
                let points,_ = Adventures.course sector
                guide points.[Adventures.currentGate ()] "Zeitflug" (Adventures.hint id)
        | _ -> ()
        match poiLog.SurveyPin |> Option.bind Discovery.byKey with
        | Some place when place.Sector = sector && Discovery.isNamed place ->
            match Discovery.extent place drift with
            | Some (point,radius) ->
                let distance = Vec3.distance position point
                // In der Nähe übernimmt die präzise Arbeitsmarke der Anlage.
                if hud.InCombat || distance > radius + place.NameRange || Discovery.stage place = DiscoveryStage.Examined then
                    let x,y,glyph = bearing point HudContacts.Diamond
                    let detail = if Discovery.stage place = DiscoveryStage.Examined then "Vermessen" else "Eigene Peilung"
                    let title = Discovery.name place + " · " + range (distance - radius > FarPlace) distance
                    queueMarker hud glyph x y 7.0 "#a7ebac" 86 hud.InCombat title (kept hud x y (distance - radius) detail)
            | None -> ()
        | _ -> ()
        for poi in SectorPoi.bySector.[sector] do
            let task = match adventure with Some (_,Adventures.Service job) -> job.Id = poi.Id | _ -> false
            let pinned = task || poiLog.Pinned = Some poi.Id
            let point = SectorPoi.target poiLog poi
            let distance = Vec3.distance position point
            // Lebenszyklus: Ein noch unbenannter Ort des Ortsverzeichnisses zeigt sich nur als Frage.
            let place = Discovery.forIndex poi.Id
            let unnamed = drawUnnamed hud viewProj HudContacts.Square "#a7ebac" place (poi.Position + Vec3(0.0, 28.0, 0.0)) (max 0.0 (distance - 50.0))
            if not unnamed && (pinned || (not hud.InCombat && distance < 680.)) then
                let x,y,glyph = bearing point HudContacts.Square
                let far = distance > FarPlace
                let detail =
                    if SectorPoi.doneAt poiLog poi then "Abgeschlossen"
                    elif distance < 300. || (pinned && not far) then SectorPoi.instruction poiLog poi
                    else SectorPoi.category poi.Kind
                let tint = if task then "#ffcc7b" else "#a7ebac"
                queueMarker hud glyph x y 7.0 tint (if pinned then 86 else 56) hud.InCombat (poi.Name + " · " + range far distance) (kept hud x y distance detail)
        let outer = OuterRoutes.sites.[sector]
        let distanceToSite = Vec3.distance position outer.Origin
        let found = OuterRoutes.has log.Finds sector
        let guide, _ = OuterRoutes.guidePose sector time
        if not hud.InCombat && (log.Tracking || distanceToSite < 900.) then
            let point, hint = OuterRoutes.bearing sector position log
            let x,y,glyph = bearing point HudContacts.Circle
            let title =
                if found then outer.Name
                elif distanceToSite < 460. then sprintf "Signalquelle · %d m · G scannen" (int (Vec3.distance position point))
                elif OuterRoutes.linked log.Finds sector then "Archivkoordinate · Außenband"
                else "Peilung · Außenband"
            let detail = if found then "Kartiert" elif distanceToSite < 900. then outer.Approach else hint
            queueMarker hud glyph x y 8.0 "#c8adef" 78 false title (kept hud x y distanceToSite detail)
        elif not hud.InCombat && not found && (sector = EchoLayout.sector || sector = ThetaLayout.sector) &&
             drawUnnamed hud viewProj HudContacts.Circle Red (Discovery.forOuter sector) outer.Origin (distanceToSite-120.) then ()
        elif not hud.InCombat && not found && Vec3.distance position guide < 650. then
            project hud viewProj guide.X guide.Y guide.Z
            if onScreen hud then queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 CyanDim 46 false outer.Guide "G · Außenband peilen"
        let site = PortWork.sites.[sector]
        let status = PortWork.status packets sector
        let terminal = PortWork.terminal sector
        let distance = Vec3.distance terminal position
        if status = 0 && distance < 850.0 && not hud.InCombat then
            let x,y,glyph = bearing terminal HudContacts.CargoCrate
            let detail =
                if link > 0.0 then sprintf "Datenfunk · %d %%" (min 100 (int (100.0 * link / PortWork.linkSeconds)))
                elif distance <= PortWork.range then "Für die Übertragung auf 18 m/s abbremsen"
                else sprintf "%s holen · 3 s am Funkbügel · %d CR am Dock" site.Packet site.Fee
            queueMarker hud glyph x y 7.0 Cyan 68 false (sprintf "%s · %d m" site.Name (int distance)) detail
        let d = asteroids.Data
        for nest in (SectorFields.planFor sector).Nests do
            let c = nest.Center
            let distance = Vec3.distance c position
            if distance > nest.Spread * 1.5 then
                project hud viewProj c.X c.Y c.Z
                if onScreen hud then
                    let reach = nest.Spread * 2.6
                    let mutable veins = 0
                    for i in 0 .. asteroids.Count - 1 do
                        if asteroids.Ore.[i] > 0uy then
                            let o = i * AsteroidField.Stride
                            let dx = float d.[o] - c.X
                            let dy = float d.[o + 1] - c.Y
                            let dz = float d.[o + 2] - c.Z
                            if dx * dx + dy * dy + dz * dz <= reach * reach then veins <- veins + 1
                    let far = distance - nest.Spread > FarPlace
                    let detail =
                        if veins = 0 then "Abgebaut"
                        elif far then string veins + " Erzadern"
                        else string veins + " Erzadern · Kruste aufbrechen"
                    let title = "Erznest " + nest.Name + " · " + range far distance
                    let tint = if veins > 0 then Amber else CyanDim
                    if far then queueFar hud HudContacts.Circle hud.ScreenX hud.ScreenY 6.0 tint 40 title detail
                    else queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 6.0 tint 40 hud.InCombat title detail
        match op with
        | Some op when Vec3.distance position outer.Port < Universe.reach sector ->
            let p = op.Position
            let distance = Vec3.distance p position
            let x,y,glyph = bearing p HudContacts.Diamond
            let tint = if op.Kind = Lifeboat then Cyan elif op.Kind = Flotsam then Amber else Red
            if Discovery.signalNamed op then
                queueMarker hud glyph x y 9.0 tint 90 false (op.Title + " · " + range (distance > FarPlace) distance) (kept hud x y distance op.Detail)
            else
                // Unklares Signal: Richtung und Farbe, aber weder Titel noch Entfernung (WELT_REGELN R2).
                let progress = Discovery.signalProgress op
                let detail =
                    if progress > 0.0 then sprintf "Peilung %d %%" (int (100.0 * progress))
                    else Discovery.signalSense op + " · Nase darauf halten zum Peilen"
                queueMarker hud glyph x y 9.0 tint 90 false "Unklares Signal" detail
        | _ -> ()
