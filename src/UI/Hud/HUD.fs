namespace SpaceEngine

// =====================================================================================
//  HUD.fs  -  2D-Overlay auf einem eigenen Canvas ueber dem WebGL-Canvas
//
//  Inhalt im Flug: Fadenkreuz, Zielerfassung (Zielrahmen, Entfernung, Vorhalte-
//  marke), Pfeile am Bildrand fuer Gegner ausserhalb des Sichtfelds, Schild/Huelle,
//  Tempo/Schub/Boost, Welle/Gegner/Punkte, Meldungen und Treffer-Feedback.
//  Dazu die Bildschirme fuer Menue, Pause und Game Over.
//
//  Performance
//    * Gezeichnet wird in CSS-Pixeln; eine einzige Transformation skaliert auf die
//      physische Aufloesung.
//    * Zahlen 0..999 liegen als fertige Strings in einer Tabelle (Tempo, Prozente,
//      Entfernungen) - das Zeichnen pro Frame erzeugt dafuer keine neuen Strings.
//      Groessere Werte (Punkte) werden nur neu formatiert, wenn sie sich aendern.
//    * Die 3D->2D-Projektion laeuft skalar in Scratch-Felder des HUD-Objekts.
// =====================================================================================

open System
open Fable.Core
open Browser.Types

type Hud = HudState

[<RequireQualifiedAccess>]
module Hud =
    open HudDrawing
    open HudMarkers
    open HudRadar

    type FlightReadings = HudGauges.FlightReadings

    let projectSight hud viewProj muzzle forward depth = HudTargeting.projectSight hud viewProj muzzle forward depth
    let prepareFlight hud viewProj world alpha position rotation sortie =
        HudTargeting.prepareFlight hud viewProj world alpha position rotation sortie

    let queueMarker hud glyph x y radius tint priority quiet title detail = HudMarkers.queueMarker hud glyph x y radius tint priority quiet title detail
    [<Literal>]
    let FarPlace = HudMarkers.FarPlace
    let noteHostile hud distance = HudMarkers.noteHostile hud distance
    let isNearest hud distance = HudMarkers.isNearest hud distance
    let project hud viewProj x y z = HudMarkers.project hud viewProj x y z
    let onScreen hud = HudMarkers.onScreen hud
    let flushRanges hud = HudMarkers.flushRanges hud
    let drawFriend hud viewProj viewer p name hull priority key quiet = HudMarkers.drawFriend hud viewProj viewer p name hull priority key quiet
    let drawCapsule hud viewProj viewer p left nearest = HudMarkers.drawCapsule hud viewProj viewer p left nearest
    let radarCapsule hud p = HudRadar.radarCapsule hud p
    let drawRadarBase hud radarRange scanElapsed scanRange = HudRadar.drawRadarBase hud radarRange scanElapsed scanRange
    let radarContact hud radarRange playerPosition toLocal p tint glyph size core = HudRadar.radarContact hud radarRange playerPosition toLocal p tint glyph size core
    let drawRadarCenter hud radarRange = HudRadar.drawRadarCenter hud radarRange
    let radarFrame hud origin toLocal = HudRadar.radarFrame hud origin toLocal
    let radarFriend hud p size core = HudRadar.radarFriend hud p size core
    let drawRadarReadout hud = HudRadar.drawRadarReadout hud
    let drawWorldMarkers hud = HudRadar.drawWorldMarkers hud
    let drawCustoms hud vp blockade f player freightSix = HudRadar.drawCustoms hud vp blockade f player freightSix
    let drawStation hud viewProj aspect outpost position dockBlocked = HudRadar.drawStation hud viewProj aspect outpost position dockBlocked
    let drawJumpTransit hud viewProj position direction progress = HudRadar.drawJumpTransit hud viewProj position direction progress
    let drawJumpGates hud viewProj sector position = HudRadar.drawJumpGates hud viewProj sector position
    let drawTraffic hud viewProj fleet position = HudRadar.drawTraffic hud viewProj fleet position
    let drawSpur hud viewProj aspect sector drift position surveyPin = HudRadar.drawSpur hud viewProj aspect sector drift position surveyPin
    let drawWrecks hud viewProj sector recoveries position = HudRadar.drawWrecks hud viewProj sector recoveries position
    let drawSights hud viewProj sector position time enhanced = HudRadar.drawSights hud viewProj sector position time enhanced
    let drawDrift hud viewProj sector orbit centre position = HudRadar.drawDrift hud viewProj sector orbit centre position
    let drawSectorOps hud viewProj aspect sector op packets link asteroids position log time poiLog drift flightTime = HudRadar.drawSectorOps hud viewProj aspect sector op packets link asteroids position log time poiLog drift flightTime
    let gaugeBarWidth w = HudGauges.gaugeBarWidth w
    let drawGauges hud input scanRange turnThrottle values = HudGauges.drawGauges hud input scanRange turnThrottle values
    let drawPlayerGauges hud input scanRange player = HudGauges.drawPlayerGauges hud input scanRange player
    let drawObjective hud title objective status progress warning = HudWarnings.drawObjective hud title objective status progress warning

    let private receiverPanel = lazy (
        let byId id = Browser.Dom.document.getElementById id
        byId "recovery-instrument", byId "recovery-title", byId "recovery-instruction",
        byId "recovery-trace", Browser.Dom.document.querySelector(".recovery-meter i") :?> HTMLElement)

    let private lessonPanel = lazy (
        let byId id = Browser.Dom.document.getElementById id
        byId "flight-school", byId "school-progress", byId "school-title", byId "school-instruction")

    let showSchool step =
        let panel,progress,title,instruction = lessonPanel.Value
        if step = FlightSchool.Off then panel.setAttribute ("hidden","")
        else
            let heading,keys =
                match step with
                | FlightSchool.Accelerate -> "Nimm Fahrt auf", "Halte <kbd>↑</kbd> oder <kbd>R</kbd>, bis du 18 m/s erreichst."
                | FlightSchool.Brake -> "Bremse dein Schiff ab", "<kbd>↓</kbd> senkt den Schub. Halte jetzt <kbd>X</kbd>, bis du unter 4 m/s bist."
                | FlightSchool.FirstTarget -> "Triff die Zieldrohne", "Ziele mit <kbd>A</kbd>/<kbd>D</kbd> und <kbd>W</kbd>/<kbd>S</kbd>. Feuere mit der <kbd>Leertaste</kbd>. Die Drohne ist unbewaffnet."
                | FlightSchool.MovingTarget -> "Folge dem beweglichen Ziel", "Die zweite Drohne pendelt seitwärts. Nimm sie ins Fadenkreuz und halte die <kbd>Leertaste</kbd>."
                | _ -> "Zurück ans Handelsdock", "Flieg mit <kbd>↑</kbd> zur Stationsmarke. Unter 90 m kannst du mit <kbd>B</kbd> andocken."
            title.textContent <- heading
            instruction.innerHTML <- keys
            progress.textContent <- string step + "/5"
            panel.removeAttribute "hidden"

    let hideRecovery () =
        let root,_,_,_,_ = receiverPanel.Value
        if not root.hidden then root.hidden <- true

    let showRecovery title instruction trace meter =
        let root,head,action,line,bar = receiverPanel.Value
        if root.hidden then root.hidden <- false
        if head.textContent <> title then head.textContent <- title
        if action.textContent <> instruction then action.textContent <- instruction
        if line.textContent <> trace then line.textContent <- trace
        let style = "transform:scaleX(" + string (round (100.0 * max 0.0 (min 1.0 meter)) / 100.0) + ")"
        if bar.getAttribute "style" <> style then bar.setAttribute ("style", style)


    let create (canvas: HTMLCanvasElement) : Hud =
        { Canvas = canvas
          Ctx = canvas.getContext_2d ()
          Numbers = Array.init 1000 string
          Width = 1.0
          Height = 1.0
          Ratio = 1.0
          Vignette = Unchecked.defaultof<CanvasGradient>
          ShieldVignette = Unchecked.defaultof<CanvasGradient>
          Impacts = CombatFeedback.create ()
          ClipX = 0.0
          ClipY = 0.0
          ClipW = 0.0
          ScreenX = 0.0
          ScreenY = 0.0
          ScoreValue = -1
          ScoreText = "0"
          StatsText = ""
          BestText = ""
          HasSave = false
          SaveText = ""
          SaveFailed = false
          ResultScoreText = ""
          ResultDetailText = ""
          ResultBestText = ""
          ResultIsBest = false
          ResultVictory = false
          StageName = ""
          Objective = ""
          StageProgress = 0.0
          PendingEnemies = 0
          Countdown = 0
          Credits = 0
          CargoUsed = 0
          CargoCapacity = 16
          FreightGate = None
          CourseGate = None
          Trading = true
          Intercepted = false
          Trips = 0
          TradeProfit = 0
          TurretCount = 0
          TurretsTracking = 0
          MissileAmmo = Missiles.MaxAmmo
          MissileCapacity = Missiles.MaxAmmo
          MissileRange = MissileProfiles.interceptor.Range
          MissileReserve = 0
          MissileReload = 0.0
          MissileLock = 0.0
          ScannerAddon = false
          ScanBonus = 0.0
          Salvaging = false
          RewardText = ""
          RewardTime = 0.0
          Banner = ""
          BannerSub = ""
          BannerTime = 0.0
          BannerDuration = 1.0
          Silence = false
          Heat = 0.0
          Smoke = 0.0
          HeatNote = ""
          EchoActive = false
          EchoWarning = false
          EchoTime = 0.
          EchoNote = ""
          Theta = None
          ThetaTime = 0.
          KeplerActive = false
          KeplerScan = 0.0
          KeplerNote = ""
          KeplerWarning = false
          KeplerFrost = 0.0
          KeplerGlint = 0.0
          KeplerPass = false
          KeplerTime = 0.0
          KeplerIced = false
          KeplerTelescope = ""
          NordermuendActive = false
          NordermuendTime = 0.0
          NordermuendNote = ""
          NordermuendWarning = false
          NordermuendStatus = ""
          NordermuendStatusColor = 0
          NordermuendHandlot = false
          NordermuendDrift = Vec3.zero
          NordermuendWaveFlash = false
          NordermuendContractTitle = ""
          NordermuendContractDetail = ""
          NordermuendContractLeft = 0.0
          MuensterwallActive = false
          MuensterwallTime = 0.0
          MuensterwallNote = ""
          MuensterwallWarning = false
          MuensterwallStatus = ""
          MuensterwallStatusColor = 0
          MuensterwallShower = 0.0
          MuensterwallSheltered = false
          MuensterwallForecast = ""
          MuensterwallContractTitle = ""
          MuensterwallContractLeft = 0.0
          RadioCallsign = ""
          RadioText = ""
          RadioFactionTag = 0
          RadioPan = 0.0
          RadioTime = 0.0
          RadioDuration = 1.0
          HitMarker = 0.0
          DamageFlash = 0.0
          Target = -1
          ManualLock = false
          Combo = 1
          ComboTimer = 0.0
          Muted = false
          BoostReserve = 1.0
          HideLayers = 0
          LanceCharge = -1.0
          BladesHeld = -1
          DartCharge = -1.0
          MawHeat = -1.0
          MawLocked = false
          YoungReady = 0
          YoungOut = 0
          StingStage = -1
          ThornsSet = -1
          NetsReady = 0
          NetsMax = 0
          NetGrowth = 0.0
          SuckerReady = -1.0
          SuckerStage = 0
          SuckerPull = 0.0
          PodShares = Array.zeroCreate VrakSystems.Seats
          HuskNear = false
          RipeShare = -1.0
          Ripe = false
          PreyCrewed = false
          StingRange = 0.0
          StingVenom = 0.0
          StingStrain = 0.0
          StingFeeds = false
          BoostLocked = false
          HoldStick = false
          MatchSpeed = false
          DuelStatus = ""
          MaskedContacts = Array.empty
          TurnThrottle = 0.0
          Reserved = ResizeArray()
          Markers = ResizeArray()
          AimMarker = -1
          AimScore = infinity
          Nearest = Array.create HudContacts.AttackersShown infinity
          Hostiles = 0
          Friends = 0
          RadarRange = 0.0
          RadarOrigin = Vec3.zero
          RadarToLocal = Quat.identity
          RadarReadout = false
          EdgeX = 0.0
          EdgeY = 0.0
          EdgeDX = 0.0
          EdgeDY = 1.0
          RangeX = Array.zeroCreate RangeSlots
          RangeY = Array.zeroCreate RangeSlots
          RangeAlt = Array.zeroCreate RangeSlots
          RangeHalf = Array.zeroCreate RangeSlots
          RangeRank = Array.zeroCreate RangeSlots
          RangeText = Array.create RangeSlots ""
          RangeTint = Array.create RangeSlots ""
          RangeCount = 0
          RangePlaced = 0
          TargetX = 0.0
          TargetY = 0.0
          TargetHalf = 0.0
          SightX = 0.0
          SightY = 0.0
          SightOn = false
          InCombat = false
          Time = 0.0
          HitShield = false
          KillMarker = 0.0
          DamageDirs = Array.zeroCreate (4 * DamageSlots)
          ViewRotation = Quat.identity }

    /// Haelt das HUD-Canvas deckungsgleich mit dem WebGL-Canvas. Nur bei
    /// Groessenaenderung aufrufen (setzt die Canvas-Groesse, was den Inhalt loescht).
    let resize (hud: Hud) (pixelWidth: int) (pixelHeight: int) (ratio: float) =
        hud.Canvas.width <- float pixelWidth
        hud.Canvas.height <- float pixelHeight
        hud.Ratio <- ratio
        hud.Width <- float pixelWidth / ratio
        hud.Height <- float pixelHeight / ratio
        let cx = hud.Width * 0.5
        let cy = hud.Height * 0.5
        let outer = sqrt (cx * cx + cy * cy)
        let gradient = hud.Ctx.createRadialGradient (cx, cy, outer * 0.55, cx, cy, outer)
        gradient.addColorStop (0.0, "rgba(255, 40, 20, 0)")
        gradient.addColorStop (1.0, "rgba(255, 40, 20, 0.85)")
        hud.Vignette <- gradient
        let shield = hud.Ctx.createRadialGradient (cx, cy, outer * 0.59, cx, cy, outer)
        shield.addColorStop (0.0, "rgba(54, 158, 255, 0)")
        shield.addColorStop (1.0, "rgba(80, 183, 255, 0.76)")
        hud.ShieldVignette <- shield

    /// Zeigt eine Meldung in der oberen Bildmitte.
    let notify (hud: Hud) (text: string) (sub: string) (duration: float) =
        hud.Banner <- text
        hud.BannerSub <- sub
        hud.BannerTime <- duration
        hud.BannerDuration <- duration

    /// Zeigt einen laufenden Fraktions-Funkspruch als kompakten Ticker im Cockpit-HUD.
    let showRadio (hud: Hud) (callsign: string) (text: string) (factionTag: int) (pan: float) (duration: float) =
        hud.RadioCallsign <- callsign
        hud.RadioText <- text
        hud.RadioFactionTag <- factionTag
        hud.RadioPan <- pan
        hud.RadioTime <- duration
        hud.RadioDuration <- max 0.5 duration

    /// Eigener Laser hat ein Schiff getroffen.
    let hitMarker (hud: Hud) = hud.HitMarker <- HitMarkerTime

    /// Treffermarke mit Unterscheidung Schild (blau) / Huelle (hell).
    let confirmHit (hud: Hud) (shield: bool) =
        hud.HitMarker <- HitMarkerTime
        hud.HitShield <- shield

    /// Abschussbestaetigung: rotes Kreuz und Ring am Fadenkreuz.
    let confirmKill (hud: Hud) =
        hud.KillMarker <- KillMarkerTime
        hud.HitMarker <- 0.0
        hud.Impacts.TargetBreak <- 0.0

    let resetImpacts (hud: Hud) =
        hud.Impacts <- CombatFeedback.create ()
        hud.HitMarker <- 0.0
        hud.KillMarker <- 0.0
        hud.DamageFlash <- 0.0
        Array.fill hud.DamageDirs 0 hud.DamageDirs.Length 0.0

    /// Merkt eine Trefferrichtung (Welt, vom Spieler zur Quelle). Treffer aus fast
    /// derselben Richtung frischen ihren Platz auf, sonst wird der aelteste ersetzt.
    let damageFrom (hud: Hud) (direction: Vec3) =
        let d = hud.DamageDirs
        let mutable slot = -1
        let mutable oldest = 0
        for i in 0 .. DamageSlots - 1 do
            let o = i * 4
            if d.[o + 3] < d.[oldest * 4 + 3] then oldest <- i
            if slot < 0 && d.[o + 3] > 0.0
               && d.[o] * direction.X + d.[o + 1] * direction.Y + d.[o + 2] * direction.Z > 0.94 then
                slot <- i
        let o = (if slot >= 0 then slot else oldest) * 4
        d.[o] <- direction.X
        d.[o + 1] <- direction.Y
        d.[o + 2] <- direction.Z
        d.[o + 3] <- CombatFeedback.DamageIndicatorTime

    /// Schild und Hülle können beide beim selben Treffer nachgeben.
    /// Der Sichtstoß gilt einmal pro Treffer, unabhängig von der Anzahl der Balken.
    let playerImpact (hud: Hud) (ship: Ship) shieldDamage hullDamage broken =
        CombatFeedback.impact hud.Impacts ship shieldDamage hullDamage broken
        let kick =
            if hullDamage > 1e-6 then
                hud.DamageFlash <- min 1.0 (hud.DamageFlash + 0.25 + hullDamage * 0.03)
                min 1.15 (0.35 + hullDamage * 0.045)
            else min 0.55 (0.12 + shieldDamage * 0.02)
        if broken then max 0.75 kick else kick

    /// Statistikzeile (FPS usw.); wird vom Aufrufer nur einige Male pro Sekunde gesetzt.
    let setStats (hud: Hud) (text: string) = hud.StatsText <- text

    /// Bestwert fuer den Titelbildschirm (0 = noch keiner).
    let setBest (hud: Hud) (best: int) =
        hud.BestText <- (if best > 0 then "Bestwert  " + string best else "")

    /// Ergebnis fuer den Game-Over-Bildschirm. Einmal beim Spielende aufrufen -
    /// die Texte werden hier formatiert, nicht in jedem Frame.
    let setResult (hud: Hud) (score: int) (wave: int) (kills: int) (best: int) (isBest: bool) =
        hud.ResultScoreText <- string score + " Punkte"
        hud.ResultDetailText <- "Sektor " + string wave + " / 6   ::   " + string kills + " Abschüsse"
        hud.ResultBestText <- (if isBest then "Neuer Bestwert!" else "Bestwert  " + string best)
        hud.ResultIsBest <- isBest

    /// Laesst Meldungen und Effekte abklingen (einmal pro Frame).
    let update (hud: Hud) (dt: float) =
        hud.Time <- hud.Time + dt
        CombatFeedback.advance hud.Impacts dt
        hud.RewardTime <- max 0.0 (hud.RewardTime - dt)
        hud.BannerTime <- Math.Max(0.0, hud.BannerTime - dt)
        hud.RadioTime <- Math.Max(0.0, hud.RadioTime - dt)
        hud.HitMarker <- Math.Max(0.0, hud.HitMarker - dt)
        hud.KillMarker <- Math.Max(0.0, hud.KillMarker - dt)
        hud.DamageFlash <- Math.Max(0.0, hud.DamageFlash - dt * 1.6)
        for i in 0 .. DamageSlots - 1 do
            let o = i * 4 + 3
            if hud.DamageDirs.[o] > 0.0 then hud.DamageDirs.[o] <- Math.Max(0.0, hud.DamageDirs.[o] - dt)

        if hud.ComboTimer > 0.0 then
            hud.ComboTimer <- Math.Max(0.0, hud.ComboTimer - dt)

            if hud.ComboTimer <= 0.0 then
                hud.Combo <- 1

    /// Schaltet manuell auf den naechsten lebenden Gegner weiter.
    let cycleTarget (hud: Hud) (enemies: Ship[]) : bool =
        let n = enemies.Length
        let start = if hud.Target >= 0 then hud.Target + 1 else 0
        let mutable found = -1

        for step in 0 .. n - 1 do
            let idx = (start + step) % n

            if found < 0 && enemies.[idx].Alive then
                found <- idx

        if found >= 0 then
            hud.Target <- found
            hud.ManualLock <- true
            true
        else
            hud.Target <- -1
            hud.ManualLock <- false
            false

    /// Schaltet auf das naechstgelegene Ziel, bei erneutem Druck auf das naechstfernere (N).
    let targetNearest (hud: Hud) (enemies: Ship[]) (position: Vec3) : bool =
        let next = CombatFeedback.nextByDistance enemies position (if hud.ManualLock then hud.Target else -1)
        if next >= 0 then
            hud.Target <- next
            hud.ManualLock <- true
            true
        else
            false

    /// Loescht das Overlay und stellt die Zeichen-Transformation ein.
    /// Erster Aufruf jedes Frames, vor allen draw*-Funktionen.
    let clear (hud: Hud) =
        let ctx = hud.Ctx
        ctx.setTransform (hud.Ratio, 0.0, 0.0, hud.Ratio, 0.0, 0.0)
        ctx.clearRect (0.0, 0.0, hud.Width, hud.Height)
        hud.Reserved.Clear()
        hud.Markers.Clear()
        hud.AimMarker <- -1
        hud.AimScore <- infinity
        HudContacts.resetNearest hud.Nearest
        hud.Hostiles <- 0
        hud.Friends <- 0
        hud.RadarRange <- 0.0
        hud.RadarReadout <- false
        hud.RangeCount <- 0
        hud.RangePlaced <- 0
        hud.TargetHalf <- 0.0
        hud.SightOn <- false


    /// Zeichnet die Cockpit-Kanzelstreben in der Ich-Perspektive (inkl. feiner Scheibenrisse bei schwerem Huellenschaden).
    let private drawCockpitCanopy (ctx: CanvasRenderingContext2D) (w: float) (h: float) (hullFraction: float) =
        stroke ctx "rgba(26, 48, 66, 0.85)"
        ctx.lineWidth <- 10.0
        ctx.beginPath ()
        // Obere und untere Kanzelstreben
        ctx.moveTo (w * 0.14, 0.0)
        ctx.lineTo (w * 0.25, h * 0.16)
        ctx.lineTo (w * 0.18, h)
        ctx.moveTo (w * 0.86, 0.0)
        ctx.lineTo (w * 0.75, h * 0.16)
        ctx.lineTo (w * 0.82, h)
        ctx.moveTo (w * 0.25, h * 0.16)
        ctx.lineTo (w * 0.75, h * 0.16)
        ctx.stroke ()

        stroke ctx CyanDim
        ctx.lineWidth <- 1.5
        ctx.beginPath ()
        ctx.moveTo (w * 0.145, 0.0)
        ctx.lineTo (w * 0.254, h * 0.16)
        ctx.lineTo (w * 0.184, h)
        ctx.moveTo (w * 0.855, 0.0)
        ctx.lineTo (w * 0.746, h * 0.16)
        ctx.lineTo (w * 0.816, h)
        ctx.stroke ()

        // Armaturenbrett: traegt Statusblock, Radar und Wertung als Instrumente.
        // Feste Pixelhoehen, weil die Instrumente ebenfalls am unteren Rand verankert sind.
        let edge = h - 198.0
        let dip = h - 142.0
        let hump = h - 178.0
        let console () =
            ctx.beginPath ()
            ctx.moveTo (0.0, edge)
            ctx.lineTo (w * 0.24, edge + 10.0)
            ctx.lineTo (w * 0.33, dip)
            ctx.lineTo (w * 0.40, dip)
            ctx.lineTo (w * 0.43, hump)
            ctx.lineTo (w * 0.57, hump)
            ctx.lineTo (w * 0.60, dip)
            ctx.lineTo (w * 0.67, dip)
            ctx.lineTo (w * 0.76, edge + 10.0)
            ctx.lineTo (w, edge)
        console ()
        ctx.lineTo (w, h)
        ctx.lineTo (0.0, h)
        ctx.closePath ()
        fill ctx "rgba(6, 13, 21, 0.93)"
        ctx.fill ()
        // Blendschutz-Kante mit schwachem Instrumentenlicht
        console ()
        stroke ctx "rgba(26, 48, 66, 0.95)"
        ctx.lineWidth <- 7.0
        ctx.stroke ()
        console ()
        stroke ctx "rgba(118, 229, 249, 0.34)"
        ctx.lineWidth <- 1.2
        ctx.stroke ()
        // Kontrollleuchten links und rechts der Mittelkonsole
        for k in 0 .. 3 do
            let offset = w * 0.345 + float k * w * 0.012
            fill ctx (if k = 0 && hullFraction < 0.3 then "rgba(255, 84, 60, 0.9)" else "rgba(118, 229, 249, 0.42)")
            ctx.fillRect (offset, dip + 9.0, w * 0.007, 3.0)
            ctx.fillRect (w - offset - w * 0.007, dip + 9.0, w * 0.007, 3.0)

        if hullFraction < 0.45 then
            let crackAlpha = Math.Min(0.55, (0.45 - hullFraction) * 1.4 + 0.12)
            stroke ctx ("rgba(180, 235, 255, " + crackAlpha.ToString("0.00") + ")")
            ctx.lineWidth <- 1.1
            ctx.beginPath ()
            ctx.moveTo (w * 0.24, h * 0.16)
            ctx.lineTo (w * 0.18, h * 0.24)
            ctx.lineTo (w * 0.14, h * 0.29)
            ctx.moveTo (w * 0.18, h * 0.24)
            ctx.lineTo (w * 0.21, h * 0.31)
            if hullFraction < 0.25 then
                ctx.moveTo (w * 0.76, h * 0.16)
                ctx.lineTo (w * 0.83, h * 0.27)
                ctx.lineTo (w * 0.80, h * 0.35)
                ctx.moveTo (w * 0.83, h * 0.27)
                ctx.lineTo (w * 0.88, h * 0.31)
            ctx.stroke ()


    let drawFlightFrame (hud: Hud) cameraMode alive hullFrac (boost: float) (damageFlash: float) =
        let ctx, w, h = hud.Ctx, hud.Width, hud.Height
        let centerX, centerY = w * 0.5, h * 0.5
        if cameraMode = Cockpit && alive then
            drawCockpitCanopy ctx w h hullFrac

        // ---- Ofenhausen: Ruß-Blindheit im Cockpit (Gravidar und Kontakte bleiben scharf!) ----
        if alive && hud.Smoke > 0.01 then
            let s = min 0.88 hud.Smoke
            let grad = ctx.createRadialGradient (centerX, centerY, min w h * 0.08, centerX, centerY, max w h * 0.65)
            grad.addColorStop (0.0, "rgba(38, 18, 10, " + (s * 0.62).ToString("0.00") + ")")
            grad.addColorStop (0.55, "rgba(24, 10, 6, " + (s * 0.88).ToString("0.00") + ")")
            grad.addColorStop (1.0, "rgba(10, 4, 2, " + (min 0.96 (s * 1.08)).ToString("0.00") + ")")
            ctx.fillStyle <- U3.Case2 grad
            ctx.fillRect (0.0, 0.0, w, h)

        // ---- Docksburg: Eis-Gegenglanz, Reif-Schauer-Rand & Sol-Teleskop ----
        if alive && hud.KeplerActive then
            if hud.KeplerFrost > 0.25 then
                let fk = min 0.40 (hud.KeplerFrost * 0.42)
                let frostGrad = ctx.createRadialGradient (centerX, centerY, min w h * 0.34, centerX, centerY, max w h * 0.68)
                frostGrad.addColorStop (0.0, "rgba(180, 232, 255, 0)")
                frostGrad.addColorStop (1.0, "rgba(180, 232, 255, " + sprintf "%.3f" fk + ")")
                ctx.fillStyle <- U3.Case2 frostGrad
                ctx.fillRect (0.0, 0.0, w, h)
            if hud.KeplerGlint > 0.08 then
                let gk = min 0.14 (hud.KeplerGlint * 0.14)
                let glintGrad = ctx.createLinearGradient (0.0, h, 0.0, h * 0.55)
                glintGrad.addColorStop (0.0, "rgba(130, 210, 255, " + sprintf "%.3f" gk + ")")
                glintGrad.addColorStop (1.0, "rgba(130, 210, 255, 0)")
                ctx.fillStyle <- U3.Case2 glintGrad
                ctx.fillRect (0.0, 0.0, w, h)
            if hud.KeplerTelescope <> "" then
                let r = min w h * 0.34
                ctx.save ()
                ctx.strokeStyle <- U3.Case1 "rgba(130, 235, 255, 0.72)"
                ctx.lineWidth <- 1.6
                ctx.beginPath ()
                ctx.arc (centerX, centerY, r, 0.0, 2.0 * Math.PI)
                ctx.stroke ()
                ctx.font <- FontLabel
                ctx.textAlign <- "center"
                fill ctx Cyan
                ctx.fillText ("SOL-TELESKOP · " + hud.KeplerTelescope, centerX, centerY - r - 12.0)
                ctx.restore ()

        // ---- Nordermünd: kühler Sturmflut-Schleier bei Wellenaufprall ----
        if alive && hud.NordermuendActive && hud.NordermuendWaveFlash then
            let wGrad = ctx.createRadialGradient (centerX, centerY, min w h * 0.25, centerX, centerY, max w h * 0.72)
            wGrad.addColorStop (0.0, "rgba(140, 210, 240, 0)")
            wGrad.addColorStop (1.0, "rgba(110, 195, 235, 0.42)")
            ctx.fillStyle <- U3.Case2 wGrad
            ctx.fillRect (0.0, 0.0, w, h)

        // ---- Münsterwall: feiner blaugrauer Silikat-Schauer-Schleier (sofort klar im Regenschutz) ----
        if alive && hud.MuensterwallActive && not hud.MuensterwallSheltered && hud.MuensterwallShower > 0.15 then
            let sAlpha = min 0.34 (hud.MuensterwallShower * 0.32)
            let sGrad = ctx.createRadialGradient (centerX, centerY, min w h * 0.28, centerX, centerY, max w h * 0.74)
            sGrad.addColorStop (0.0, "rgba(145, 175, 192, 0)")
            sGrad.addColorStop (1.0, sprintf "rgba(130, 162, 182, %.3f)" sAlpha)
            ctx.fillStyle <- U3.Case2 sGrad
            ctx.fillRect (0.0, 0.0, w, h)

        // ---- Ofenhausen: Flimmernder Wärmerand ab 50 % Rumpfhitzelast ----
        if alive && hud.Heat > 50.0 then
            let k = min 1.0 ((hud.Heat - 50.0) / 50.0)
            let pulse = if hud.Heat > 80.0 then 0.72 + 0.28 * sin (hud.Time * 9.0) else 1.0
            let heatGrad = ctx.createRadialGradient (centerX, centerY, min w h * 0.30, centerX, centerY, max w h * 0.70)
            heatGrad.addColorStop (0.0, "rgba(255, 110, 30, 0)")
            heatGrad.addColorStop (1.0, "rgba(255, " + (if hud.Heat > 80.0 then "52, 22" else "132, 42") + ", " + (0.28 * k * pulse).ToString("0.00") + ")")
            ctx.fillStyle <- U3.Case2 heatGrad
            ctx.fillRect (0.0, 0.0, w, h)

        // ---- Radiale Boost-Speedlines am Bildrand ----
        if alive && boost > 0.15 then
            let b = Math.Min(1.0, boost)
            let maxR = Math.Sqrt(centerX * centerX + centerY * centerY)
            ctx.save ()
            stroke ctx ("rgba(118, 229, 249, " + (0.14 + b * 0.22).ToString("0.00") + ")")
            ctx.lineWidth <- 1.3
            ctx.beginPath ()
            for k in 0 .. 17 do
                let ang = float k * (2.0 * Math.PI / 18.0) + 0.08 * sin (hud.Time * 3.0 + float k)
                let inner = maxR * (0.76 - 0.08 * b + 0.04 * sin (hud.Time * 19.0 + float k * 2.1))
                let outer = maxR * 0.99
                ctx.moveTo (centerX + cos ang * inner, centerY + sin ang * inner)
                ctx.lineTo (centerX + cos ang * outer, centerY + sin ang * outer)
            ctx.stroke ()
            ctx.restore ()

        // Der blaue Schildimpuls darf einen Hüllentreffer nicht übermalen.
        if hud.Impacts.ShieldGlow > 0.01 && damageFlash < 0.1 then
            ctx.globalAlpha <- hud.Impacts.ShieldGlow
            ctx.fillStyle <- U3.Case2 hud.ShieldVignette
            ctx.fillRect (0.0, 0.0, w, h)
            ctx.globalAlpha <- 1.0

        // ---- Treffer-Feedback & kritische Huellen-Warnung: roter Bildrand ----
        let lowHullPulse =
            if alive && hullFrac < 0.35 then
                0.16 + 0.12 * sin (hud.Time * 6.0)
            else
                0.0
        let edgeAlpha = Math.Max(damageFlash, lowHullPulse)
        if edgeAlpha > 0.01 then
            ctx.globalAlpha <- edgeAlpha
            ctx.fillStyle <- U3.Case2 hud.Vignette
            ctx.fillRect (0.0, 0.0, w, h)
            ctx.globalAlpha <- 1.0

    let drawDriftMarker (hud: Hud) viewProj (playerPosition: Vec3) (velocity: Vec3) =
        let ctx = hud.Ctx
        // ---- Prograde-Drift-Marke (tatsaechlicher Geschwindigkeitsvektor) ----
        let speed = Vec3.length velocity

        if speed > 6.0 then
            project
                hud
                viewProj
                (playerPosition.X + velocity.X * 12.0)
                (playerPosition.Y + velocity.Y * 12.0)
                (playerPosition.Z + velocity.Z * 12.0)

            if onScreen hud then
                let vx = hud.ScreenX
                let vy = hud.ScreenY
                stroke ctx "rgba(120, 230, 255, 0.52)"
                ctx.lineWidth <- 1.3
                ctx.beginPath ()
                ctx.arc (vx, vy, 5.0, 0.0, 2.0 * Math.PI)
                ctx.moveTo (vx - 10.0, vy)
                ctx.lineTo (vx - 5.0, vy)
                ctx.moveTo (vx + 5.0, vy)
                ctx.lineTo (vx + 10.0, vy)
                ctx.moveTo (vx, vy - 10.0)
                ctx.lineTo (vx, vy - 5.0)
                ctx.stroke ()

    /// Gehoert zum zuletzt projizierten Gegner eine Entfernungsangabe? aimX/aimY ist das Visier.
    let rangeShown (hud: Hud) (aimX: float) (aimY: float) isTarget attacking (distance: float) =
        let nearAim =
            onScreen hud &&
            (let dx, dy = hud.ScreenX - aimX, hud.ScreenY - aimY
             let reach = Math.Max(70.0, hud.Height * 0.14)
             dx * dx + dy * dy <= reach * reach)
        HudContacts.showsRange hud.Nearest isTarget attacking nearAim distance

    /// Zeichnet den zuletzt projizierten Gegner: rote Eckwinkel im Bild, roter Pfeil am Rand,
    /// das gewaehlte Ziel in Gold. accent ist die Rollenfarbe (kleine Marke am Rahmen, "" ohne),
    /// tag ein kurzer Zusatz vor der Entfernung, showRange siehe rangeShown.
    let drawEnemyMarker (hud: Hud) aspect radius distance isTarget struck charging attacking training
                        (accent: string) (tag: string) showRange =
        let ctx, h = hud.Ctx, hud.Height
        let tint = if isTarget then HudContacts.TargetTint elif training then HudContacts.PracticeTint else Red
        if onScreen hud then
            let x = hud.ScreenX
            let y = hud.ScreenY
            let apparent = radius * 0.72 * h / hud.ClipW
            let size = if isTarget then max 23.0 (min 94.0 apparent) else max 7.0 (min 23.0 apparent)
            hud.Reserved.Add(HudLayout.around x y (size+7.0))
            if isTarget then
                stroke ctx "rgba(5,12,18,0.9)"
                ctx.lineWidth <- 5.0
                bracket ctx x y size (size*0.38)
            // Angreifer stehen voll im Bild, der Rest tritt zurueck.
            ctx.globalAlpha <- if isTarget || struck || attacking then 1.0 else 0.68
            stroke ctx (if struck then "#ffffff" else tint)
            ctx.lineWidth <- if isTarget then 2.8 elif attacking then 1.9 else 1.25
            bracket ctx x y size (size*0.38)
            if accent <> "" then
                fill ctx accent
                ctx.fillRect (x-3.0, y+size-1.5, 6.0, 3.0)
            ctx.globalAlpha <- 1.0
            if charging || isTarget then
                fill ctx (if charging then "#ff9155" else HudContacts.TargetTint)
                arrow ctx x (y-size-3.0) 0.0 1.0 (if isTarget then 6.0 else 3.5)
            if isTarget then
                hud.TargetX <- x
                hud.TargetY <- y
                hud.TargetHalf <- size + 4.0
            if showRange then
                let above = y - size - (if charging || isTarget then 21.0 else 11.0)
                // Am unteren Bildrand steht die Angabe ueber dem Rahmen.
                let below = if y + size + 19.0 > h then above else y + size + 11.0
                queueRange hud x below above distance (if isTarget then TargetRank else distance) tag tint
        else
            edge hud aspect
            let x, y, sx, sy = hud.EdgeX, hud.EdgeY, hud.EdgeDX, hud.EdgeDY
            // Angreifer pulsieren, nahe Gegner bekommen groessere Pfeile
            let pulse = if attacking then 0.75 + 0.25 * sin (hud.Time * 12.0) else 1.0
            let size = if isTarget then 14.0 else (if distance < 250.0 then 9.5 else 7.0) * pulse
            fill ctx (if isTarget || training || attacking then tint else RedSoft)
            arrow ctx x y sx sy size
            hud.Reserved.Add(HudLayout.around x y (size+2.0))
            if showRange then
                // Die Angabe steht bildeinwaerts neben dem Pfeil.
                let reach = 20.0 + 3.7 * float (tag.Length + 6)
                let ty = y - sy * 21.0
                queueRange hud (x - sx * reach) ty ty distance (if isTarget then TargetRank else distance) tag tint

    let drawLead (hud: Hud) aimX aimY targetVisible targetX targetY =
        // Die Entfernungsangaben gehoeren unter Vorhaltemarke und Visier.
        flushRanges hud
        let ctx = hud.Ctx
        let lx = hud.ScreenX
        let ly = hud.ScreenY
        hud.Reserved.Add(HudLayout.around lx ly 11.0)
        let ax = lx - aimX
        let ay = ly - aimY
        // Fadenkreuz auf der Marke = Schussloesung
        let locked = ax * ax + ay * ay < 13.0 * 13.0
        stroke ctx (if locked then Green else Amber)
        ctx.lineWidth <- 1.5
        ctx.beginPath ()
        ctx.arc (lx, ly, 7.0, 0.0, 2.0 * Math.PI)

        if targetVisible then
            ctx.moveTo (targetX, targetY)
            ctx.lineTo (lx, ly)

        ctx.stroke ()
        fill ctx (if locked then Green else Amber)
        ctx.fillRect (lx - 1.5, ly - 1.5, 3.0, 3.0)

    /// Der kleine Punkt sitzt am Bauteil. Die offene Raute markiert den
    /// Vorhalt und lässt selbst auf große Entfernung die Zielmitte frei.
    let private drawSubsystem (hud: Hud) viewProj (offset: Vec3) (solution: SubsystemAim.Solution) =
        flushRanges hud
        let ctx = hud.Ctx
        let spot = solution.Spot + offset
        project hud viewProj spot.X spot.Y spot.Z
        let sx, sy, shown = hud.ScreenX, hud.ScreenY, onScreen hud
        let lead = solution.Lead + offset
        project hud viewProj lead.X lead.Y lead.Z
        ctx.save ()
        if shown then
            fill ctx "#a8f3ec"
            ctx.fillRect (sx-1.5,sy-1.5,3.0,3.0)
        if onScreen hud then
            let x,y = hud.ScreenX,hud.ScreenY
            hud.Reserved.Add(HudLayout.around x y 12.0)
            let dx,dy = sx-x,sy-y
            let length = sqrt (dx*dx + dy*dy)
            if shown && length > 14.0 then
                stroke ctx "rgba(141,230,224,0.65)"
                ctx.lineWidth <- 1.0
                ctx.beginPath ()
                ctx.moveTo (sx,sy)
                ctx.lineTo (x+dx*11.0/length,y+dy*11.0/length)
                ctx.stroke ()
            ctx.beginPath ()
            ctx.moveTo (x,y-9.0)
            ctx.lineTo (x+9.0,y)
            ctx.lineTo (x,y+9.0)
            ctx.lineTo (x-9.0,y)
            ctx.closePath ()
            stroke ctx "#081823"
            ctx.lineWidth <- 4.0
            ctx.stroke ()
            stroke ctx "#8fffea"
            ctx.lineWidth <- 1.8
            ctx.stroke ()
        ctx.restore ()

    let drawReticle (hud: Hud) (input: InputState) cameraMode opticsActive aimX aimY aimVisible overdrive hitMarker hitShield killMarker =
        flushRanges hud
        let ctx = hud.Ctx
        let centerX, centerY = hud.Width * 0.5, hud.Height * 0.5
        // ---- Fadenkreuz und Treffermarke ----
        if aimVisible then
            if opticsActive then
                ctx.save ()
                ctx.font <- FontSmall
                ctx.textAlign <- "left"
                ctx.textBaseline <- "middle"
                fill ctx Cyan
                ctx.fillText ("OPTIK 1,8×", aimX + 29.0, aimY - 13.0)
                ctx.restore ()
            stroke ctx (if overdrive then Amber else Cyan)
            ctx.lineWidth <- 1.5
            ctx.beginPath ()
            ctx.arc (aimX, aimY, 13.0, 0.0, 2.0 * Math.PI)
            if overdrive then
                ctx.arc (aimX, aimY, 19.0, -0.45, 0.45)
                ctx.moveTo (aimX - 19.0 * cos 0.45, aimY - 19.0 * sin 0.45)
                ctx.arc (aimX, aimY, 19.0, Math.PI - 0.45, Math.PI + 0.45)
            ctx.moveTo (aimX - 24.0, aimY)
            ctx.lineTo (aimX - 8.0, aimY)
            ctx.moveTo (aimX + 8.0, aimY)
            ctx.lineTo (aimX + 24.0, aimY)
            ctx.moveTo (aimX, aimY - 24.0)
            ctx.lineTo (aimX, aimY - 8.0)
            ctx.moveTo (aimX, aimY + 8.0)
            ctx.lineTo (aimX, aimY + 24.0)
            ctx.stroke ()

            if cameraMode = Cockpit then
                // Dezente Cockpit-Fluegelmarken links/rechts vom Fadenkreuz
                stroke ctx "rgba(118, 229, 249, 0.34)"
                ctx.lineWidth <- 1.2
                ctx.beginPath ()
                ctx.moveTo (aimX - 64.0, aimY)
                ctx.lineTo (aimX - 46.0, aimY)
                ctx.lineTo (aimX - 46.0, aimY + 5.0)
                ctx.moveTo (aimX + 64.0, aimY)
                ctx.lineTo (aimX + 46.0, aimY)
                ctx.lineTo (aimX + 46.0, aimY + 5.0)
                ctx.stroke ()

            let diagonals (inner: float) (outer: float) =
                ctx.beginPath ()
                ctx.moveTo (aimX - outer, aimY - outer)
                ctx.lineTo (aimX - inner, aimY - inner)
                ctx.moveTo (aimX + outer, aimY - outer)
                ctx.lineTo (aimX + inner, aimY - inner)
                ctx.moveTo (aimX - outer, aimY + outer)
                ctx.lineTo (aimX - inner, aimY + inner)
                ctx.moveTo (aimX + outer, aimY + outer)
                ctx.lineTo (aimX + inner, aimY + inner)
                ctx.stroke ()

            if hitMarker > 0.0 then
                // Kurz nach aussen springend; Schildtreffer blau, Huellentreffer hell-orange
                let k = hitMarker / HitMarkerTime
                ctx.globalAlpha <- Math.Min(1.0, hitMarker * 8.0)
                stroke ctx (if hitShield then "rgb(130, 200, 255)" else "rgb(255, 228, 190)")
                ctx.lineWidth <- 2.0 + k
                diagonals (10.0 + 3.0 * k) (19.0 + 5.0 * k)
                ctx.globalAlpha <- 1.0

            if hud.Impacts.TargetBreak > 0.0 && killMarker <= 0.0 then
                // Vier auseinanderlaufende Scherben bleiben auch beim nächsten
                // Hüllentreffer kurz sichtbar. Der Abschussring hat Vorrang.
                let k = hud.Impacts.TargetBreak / CombatFeedback.BreakTime
                let radius = 26.0 + (1.0 - k) * 23.0
                ctx.globalAlpha <- min 1.0 (k * 1.7)
                stroke ctx "#8adfff"
                ctx.lineWidth <- 1.0 + 2.0 * k
                for i in 0 .. 3 do
                    let a = float i * Math.PI * 0.5
                    ctx.beginPath ()
                    ctx.arc (aimX, aimY, radius, a - 0.44 * k, a + 0.44 * k)
                    ctx.stroke ()
                ctx.globalAlpha <- 1.0

            if killMarker > 0.0 then
                let k = killMarker / KillMarkerTime
                ctx.globalAlpha <- Math.Min(1.0, killMarker * 5.0)
                stroke ctx Red
                ctx.lineWidth <- 3.0
                diagonals 12.0 (30.0 + 6.0 * (1.0 - k))
                ctx.globalAlpha <- 0.8 * k
                ctx.lineWidth <- 2.0
                ctx.beginPath ()
                ctx.arc (aimX, aimY, 18.0 + 30.0 * (1.0 - k), 0.0, 2.0 * Math.PI)
                ctx.stroke ()
                ctx.globalAlpha <- 1.0

        // ---- Virtueller Joystick der Maus ----
        if input.PointerLocked then
            stroke ctx CyanDim
            ctx.lineWidth <- 1.0
            ctx.beginPath ()
            ctx.arc (centerX, centerY, 70.0, 0.0, 2.0 * Math.PI)
            ctx.stroke ()
            if input.HoldStick then
                // Totzone des Modus "Halten": Innerhalb dieses Rings fliegt das Schiff geradeaus.
                ctx.beginPath ()
                ctx.arc (centerX, centerY, 70.0 * 0.06 + 2.0, 0.0, 2.0 * Math.PI)
                ctx.stroke ()
            fill ctx Amber
            ctx.beginPath ()
            ctx.arc (centerX + input.StickX * 70.0, centerY + input.StickY * 70.0, 3.5, 0.0, 2.0 * Math.PI)
            ctx.fill ()


    /// Das Flug-HUD.
    ///   viewProj/aspect : Kamera des aktuellen Frames
    ///   alpha           : Interpolationsfaktor zwischen den letzten Physikzustaenden
    ///   playerPosition/-Rotation : interpolierte Darstellungspose des Spielers
    let drawFlight
        (hud: Hud)
        (viewProj: Mat4)
        (aspect: float)
        (cameraMode: CameraMode)
        (opticsActive: bool)
        (world: World)
        (brains: AiBrain[])
        (sectorIndex: int)
        (pickups: ResizeArray<MineralPickup>)
        (scanElapsed: float)
        (input: InputState)
        (alpha: float)
        (playerPosition: Vec3)
        (playerRotation: Quat)
        (wave: int)
        (score: int)
        (enemiesAlive: int)
        (sortie: bool)
        (school: int)
        sight
        =
        let ctx = hud.Ctx
        let w = hud.Width
        let h = hud.Height
        let player = HudTargeting.flightPlayer world
        let enemies = world.Enemies
        let centerX = w * 0.5
        let centerY = h * 0.5

        drawFlightFrame hud cameraMode player.Alive (player.Hull / player.MaxHull) player.Boost hud.DamageFlash

        // ---- Trefferrichtung: rote Boegen um die Bildmitte zeigen zur Schadensquelle ----
        if player.Alive then
            let toView = Quat.conjugate hud.ViewRotation
            let radius = Math.Min(w, h) * 0.22
            let d = hud.DamageDirs
            ctx.save ()
            ctx.lineCap <- "round"
            if hud.Impacts.PassLeft > 0.0 then
                // Zwei kurze Striche auf der Seite des Vorbeiflugs. Kein
                // Schadenspfeil und keine Veränderung der Zielrichtung.
                let local = Quat.rotateVec3 toView hud.Impacts.PassOffset
                let struct (angle, _) = CombatFeedback.indicator local.X local.Y local.Z
                let k = hud.Impacts.PassLeft / CombatFeedback.PassTime
                let r = radius + 16.0 + (1.0 - k) * 25.0
                stroke ctx "#ffdb87"
                for i in 0 .. 1 do
                    ctx.globalAlpha <- k * (if i = 0 then 1.0 else 0.55)
                    ctx.lineWidth <- if i = 0 then 3.0 else 1.5
                    let arc = if i = 0 then 0.115 else 0.07
                    ctx.beginPath ()
                    ctx.arc (centerX, centerY, r + float i * 7.0, angle - arc, angle + arc)
                    ctx.stroke ()
            for slot in 0 .. DamageSlots - 1 do
                let o = slot * 4
                let life = d.[o + 3]
                if life > 0.0 then
                    let local = Quat.rotateVec3 toView (Vec3(d.[o], d.[o + 1], d.[o + 2]))
                    let struct (angle, weight) = CombatFeedback.indicator local.X local.Y local.Z
                    // Frisch kraeftig, in der letzten halben Sekunde ausblenden
                    let fresh = (life - (CombatFeedback.DamageIndicatorTime - 0.25)) / 0.25
                    ctx.globalAlpha <- Math.Min(1.0, life / 0.5) * weight
                    stroke ctx "rgba(255, 60, 40, 0.32)"
                    ctx.lineWidth <- 14.0 + 6.0 * Math.Max(0.0, fresh)
                    ctx.beginPath ()
                    ctx.arc (centerX, centerY, radius, angle - 0.36, angle + 0.36)
                    ctx.stroke ()
                    stroke ctx Red
                    ctx.lineWidth <- 3.0
                    ctx.beginPath ()
                    ctx.arc (centerX, centerY, radius + 6.0, angle - 0.3, angle + 0.3)
                    ctx.stroke ()
                    fill ctx Red
                    let ux = cos angle
                    let uy = sin angle
                    arrow ctx (centerX + ux * (radius + 20.0)) (centerY + uy * (radius + 20.0)) ux uy 8.0
            ctx.restore ()

        let struct (aimX, aimY, aimVisible, focus) = sight

        let sightBounds =
            let r = if cameraMode = Cockpit then 68.0 else 38.0
            HudLayout.rect (aimX-r) (aimY-38.0) (r + (if opticsActive then 112.0 else r)) 76.0
        hud.Reserved.Add sightBounds

        if player.Alive then drawDriftMarker hud viewProj playerPosition player.Velocity

        let target = hud.Target
        let sector = Universe.sectorByIndex sectorIndex
        // Archivposition erst nach erfolgreichem Scan einblenden.
        if school = FlightSchool.Off && PilotSkills.contains world.Pilot.Relics sectorIndex then
            let p = if hud.Trading then OuterRoutes.sites.[sectorIndex].Archive else RelicArchive.position sector.Outpost.Position sectorIndex
            let distance = Vec3.distance p playerPosition
            if distance <= RelicArchive.range world.Pilot + hud.ScanBonus then
                project hud viewProj p.X p.Y p.Z
                if onScreen hud then
                    queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 7.0 "#deabf3" 65 hud.InCombat
                        ("Archiv · " + fst RelicArchive.entries.[sectorIndex]) (string (int distance) + " m")
        if school = FlightSchool.Off && scanElapsed >= 0.0 && scanElapsed <= 5.5 then
            let scanRange = RelicArchive.range world.Pilot + hud.ScanBonus + (if hud.ScannerAddon then 250.0 else 0.0)
            let maxPings = if hud.ScannerAddon then 12 else 6
            let scanRangeSq = scanRange * scanRange
            let asteroids = world.Asteroids
            let data = asteroids.Data
            let mutable shown = 0
            for i in 0 .. asteroids.Count - 1 do
                let ore = int asteroids.Ore.[i]
                if ore > 0 && shown < maxPings then
                    let o = i * 16
                    let ax = float data.[o]
                    let ay = float data.[o + 1]
                    let az = float data.[o + 2]
                    let dx = ax - playerPosition.X
                    let dy = ay - playerPosition.Y
                    let dz = az - playerPosition.Z
                    let dSq = dx * dx + dy * dy + dz * dz
                    if dSq <= scanRangeSq then
                        project hud viewProj ax ay az
                        if onScreen hud then
                            let tint = if ore = 2 then Amber else Cyan
                            let tag = if ore = 2 then "ERZ+ · " else "ERZ · "
                            queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY 5.5 tint 32 hud.InCombat
                                (tag + number hud (sqrt dSq) + " m") ""
                            shown <- shown + 1
        for pickup in pickups do
            let p = pickup.Position
            project hud viewProj p.X p.Y p.Z
            if onScreen hud then
                let tint, prefix =
                    match pickup.Kind with
                    | 2 -> Amber, "ERZ+ · "
                    | 3 -> "#deabf3", "NAV · "
                    | 4 -> "#cbd8e3", "TIT · "
                    | 5 -> "#ff9b4a", "PLS · "
                    | 6 -> "#f3c66b", "TRB · "
                    | _ -> Cyan, ""
                queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY 6.0 tint 35 hud.InCombat
                    (prefix + number hud (Vec3.distance p playerPosition) + " m") ""

        // ---- Gegner-Marker: Rahmen im Bild, Pfeile am Rand ----
        ctx.textAlign <- "center"
        ctx.textBaseline <- "middle"
        ctx.font <- FontSmall
        let mutable targetX = 0.0
        let mutable targetY = 0.0
        let mutable targetVisible = false
        let training = FlightSchool.onRange school
        // Nächster Jäger, der im Heck sitzt (AI: AiManeuver.Tail).
        let mutable tailRange = infinity
        let followsPilot i = world.Wingman.IsNone || obj.ReferenceEquals(AI.opponent world i, player)

        // Lage vor den Markern: Zahl der Gegner und die kleinsten Entfernungen.
        for i in 0 .. enemies.Length - 1 do
            let enemy = enemies.[i]
            if enemy.Alive && visibleContact hud i then
                let dx = enemy.PrevPosition.X + (enemy.Position.X - enemy.PrevPosition.X) * alpha - playerPosition.X
                let dy = enemy.PrevPosition.Y + (enemy.Position.Y - enemy.PrevPosition.Y) * alpha - playerPosition.Y
                let dz = enemy.PrevPosition.Z + (enemy.Position.Z - enemy.PrevPosition.Z) * alpha - playerPosition.Z
                let distance = sqrt (dx * dx + dy * dy + dz * dz)
                // Uebungsziele sind keine Gegner, tragen aber dieselben Entfernungsangaben.
                if training then HudContacts.offerNearest hud.Nearest distance else noteHostile hud distance
                if not training && brains.[i].Maneuver = AiManeuver.Tail && followsPilot i && distance < tailRange then tailRange <- distance

        let drawEnemy i =
            let enemy = enemies.[i]

            if enemy.Alive && visibleContact hud i then
                let ex = enemy.PrevPosition.X + (enemy.Position.X - enemy.PrevPosition.X) * alpha
                let ey = enemy.PrevPosition.Y + (enemy.Position.Y - enemy.PrevPosition.Y) * alpha
                let ez = enemy.PrevPosition.Z + (enemy.Position.Z - enemy.PrevPosition.Z) * alpha
                project hud viewProj ex ey ez
                let dx = ex - playerPosition.X
                let dy = ey - playerPosition.Y
                let dz = ez - playerPosition.Z
                let distance = sqrt (dx * dx + dy * dy + dz * dz)
                let isTarget = i = target

                let tailing = not training && brains.[i].Maneuver = AiManeuver.Tail && followsPilot i
                let attacking =
                    match brains.[i].State with
                    | AiState.Attack -> followsPilot i
                    | _ -> false

                let charging = brains.[i].WeaponCharge > 0.0 && brains.[i].Role >= EnemyRole.Gunship
                if isTarget && onScreen hud then
                    targetX <- hud.ScreenX
                    targetY <- hud.ScreenY
                    targetVisible <- true
                drawEnemyMarker hud aspect enemy.Radius distance isTarget (enemy.HitFlash > 0.35) charging attacking training
                    (if training then "" else HudContacts.foeColor enemy brains.[i]) (if tailing then "IM HECK" else "") (rangeShown hud aimX aimY isTarget attacking distance)

        for i in 0 .. enemies.Length-1 do
            if i <> target then drawEnemy i
        if target >= 0 then drawEnemy target

        // Ein Jäger im Heck ist von vorn nicht zu sehen: Warnung unter dem Visier.
        if tailRange < infinity && player.Alive then
            let y = hud.Height * 0.5 + 104.0
            ctx.save ()
            ctx.globalAlpha <- 0.7 + 0.3 * sin (hud.Time * 11.0)
            ctx.textAlign <- "center"
            ctx.textBaseline <- "middle"
            ctx.font <- "600 15px ui-monospace, Consolas, monospace"
            fill ctx Red
            ctx.fillText ("▼ JÄGER IM HECK · " + HudContacts.distanceText tailRange + " ▼", hud.Width * 0.5, y)
            ctx.restore ()
            hud.Reserved.Add(HudLayout.rect (hud.Width * 0.5 - 140.0) (y - 11.0) 280.0 22.0)

        // ---- Vorhaltemarke: Wohin zielen, damit der Bolt das Ziel trifft? ----
        if target >= 0 && player.Alive then
            let enemy = enemies.[target]
            let ex = enemy.PrevPosition.X + (enemy.Position.X - enemy.PrevPosition.X) * alpha
            let ey = enemy.PrevPosition.Y + (enemy.Position.Y - enemy.PrevPosition.Y) * alpha
            let ez = enemy.PrevPosition.Z + (enemy.Position.Z - enemy.PrevPosition.Z) * alpha
            let px = ex - playerPosition.X
            let py = ey - playerPosition.Y
            let pz = ez - playerPosition.Z
            // Bolts erben die Geschwindigkeit des Schiffs: es zaehlt die Relativbewegung
            let vx = enemy.Velocity.X - player.Velocity.X
            let vy = enemy.Velocity.Y - player.Velocity.Y
            let vz = enemy.Velocity.Z - player.Velocity.Z

            match focus with
            | Some (_, SubsystemTarget.Exposed aim) ->
                drawSubsystem hud viewProj (Vec3(ex,ey,ez) - enemy.Position) aim
            | Some _ -> ()
            | None when px * px + py * py + pz * pz < LeadRange * LeadRange ->
                let time = CombatCore.leadTime (Ship.gunProfile player) player.BoltSpeedScale px py pz vx vy vz

                if time > 0.0 then
                    project hud viewProj (ex + vx * time) (ey + vy * time) (ez + vz * time)

                    if onScreen hud then
                        drawLead hud aimX aimY targetVisible targetX targetY
            | None -> ()

        drawReticle hud input cameraMode opticsActive aimX aimY (aimVisible && player.Alive)
            (player.Overdrive > 0.0) hud.HitMarker hud.HitShield hud.KillMarker

        let scanRange = if not hud.Intercepted && school = FlightSchool.Off && hud.DuelStatus = "" then RelicArchive.range world.Pilot + hud.ScanBonus else 0.0
        hud.LanceCharge <- if player.IsKhar then KharSystems.lanceCharge player.LanceSalvos else -1.0
        hud.HideLayers <- if player.IsKhar && world.Time < player.Hide.Until then player.Hide.Layers else 0
        hud.BladesHeld <- if Ship.throwsBlades player then Physics.heldBlades world player -1 else -1
        hud.DartCharge <- if player.IsZhir then ZhirSystems.charge player.Dart else -1.0
        match player.Mhor with
        | Some state ->
            hud.MawHeat <- if Ship.lances player then state.Lance.Heat / 100.0 else 0.0
            hud.MawLocked <- state.Lance.Lockout > 0.0 && state.Lance.Heat > 50.0
            hud.YoungReady <- MhorSystems.ready state
            let mutable out = 0
            for drone in state.Brood do
                if drone.Stage <> MhorSystems.Nested then out <- out + 1
            hud.YoungOut <- out
        | None -> hud.MawHeat <- -1.0
        match player.Skir with
        | Some state when Ship.stings player ->
            hud.StingStage <- state.Stage
            hud.StingRange <- Vec3.distance state.Position player.Position
            hud.StingVenom <- state.Venom
            hud.StingStrain <- state.Strain
            hud.StingFeeds <- state.Catch <> SkirSystems.Rock
        | _ -> hud.StingStage <- -1
        match player.Nesh with
        | Some state ->
            hud.ThornsSet <- if Ship.bristles player && target >= 0 then enemies.[target].Web.Thorns else 0
            hud.NetsReady <- state.Stock
            hud.NetsMax <- state.Capacity
            hud.NetGrowth <- state.Spin / state.SpinTime
        | None -> hud.ThornsSet <- -1
        match player.Vrak with
        | Some state ->
            hud.SuckerReady <- VrakSystems.readiness state
            hud.SuckerStage <- state.Stage
            hud.SuckerPull <- state.Clock / state.Span
            for seat in 0 .. VrakSystems.Seats - 1 do
                hud.PodShares.[seat] <-
                    match VrakSystems.seated state seat with
                    | Some pod -> pod.Strength / pod.Full
                    | None -> 0.0
            hud.HuskNear <- (VrakSystems.throwable state player.Position).IsSome
            if target >= 0 && enemies.[target].Alive then
                let prey = enemies.[target]
                hud.RipeShare <- min 1.0 (max (VrakSystems.ripeShare prey.Juice.Soft) (VrakSystems.thin * player.LaserDamage / prey.MaxHull))
                hud.Ripe <- VrakCombat.ripe player prey
                hud.PreyCrewed <- prey.Juice.Crewed
            else
                hud.RipeShare <- -1.0
                hud.Ripe <- false
        | None ->
            hud.SuckerReady <- -1.0
            hud.RipeShare <- -1.0
        drawPlayerGauges hud input scanRange player

        // ---- Mitte: gefangen im Netz einer Spinne ----
        if player.Alive && NeshSystems.held player.Web then
            let width = 190.0
            let x, y = w * 0.5 - width * 0.5, h * 0.5 + 92.0
            hud.Reserved.Add(HudLayout.rect (x - 10.0) (y - 6.0) (width + 20.0) 34.0)
            fill ctx "rgba(3, 12, 23, 0.74)"
            ctx.fillRect (x - 10.0, y - 6.0, width + 20.0, 34.0)
            ctx.textAlign <- "center"
            ctx.font <- FontLabel
            fill ctx "#dfe9ff"
            ctx.fillText ("IM NETZ · ROLLEN MIT Q / E", w * 0.5, y, width)
            // Hell der schon aufgerissene Teil, dünn darunter die Restzeit.
            bar ctx x (y + 16.0) width 5.0 (player.Web.Torn / NeshSystems.tearRoll) "#dfe9ff"
            fill ctx "#7f9ad0"
            ctx.fillRect (x, y + 23.0, width * player.Web.Held / max 0.01 player.Web.Span, 1.5)
            ctx.textAlign <- "left"

        // ---- Mitte: Der Rüssel sitzt und zieht die Kapsel heraus ----
        if player.Alive && hud.SuckerReady >= 0.0 && hud.SuckerStage = VrakSystems.Pulling then
            let width = 190.0
            // Knapp unter dem Visier: tiefer läge die Anzeige in der Verfolgerkamera auf dem Schiff.
            let x, y = w * 0.5 - width * 0.5, h * 0.5 + 40.0
            hud.Reserved.Add(HudLayout.rect (x - 10.0) (y - 6.0) (width + 20.0) 32.0)
            fill ctx "rgba(16, 14, 3, 0.76)"
            ctx.fillRect (x - 10.0, y - 6.0, width + 20.0, 32.0)
            ctx.textAlign <- "center"
            ctx.font <- FontLabel
            fill ctx "#e8f27a"
            ctx.fillText ("RÜSSEL SITZT · KAPSEL LÖST SICH", w * 0.5, y, width)
            bar ctx x (y + 16.0) width 5.0 hud.SuckerPull "#cfe34a"
            ctx.textAlign <- "left"

        // ---- Unten Mitte: 3D-Sensorschirm (Gravidar) ----
        if w >= 760.0 && player.Alive then
            drawRadar hud world sector school sortie scanElapsed scanRange alpha playerPosition playerRotation target

        // ---- Unten rechts: Welle, Gegner, Punkte + Kill-Kombo ----
        if score <> hud.ScoreValue then
            hud.ScoreValue <- score
            hud.ScoreText <- string score

        let right = w - 24.0
        let scoreBottom = if w < 680.0 then h - 156.0 else h

        if not sortie && school = FlightSchool.Off then
            let comboActive = hud.Combo > 1 && hud.ComboTimer > 0.0
            if comboActive then
                fill ctx "rgba(3, 12, 23, 0.78)"
                ctx.fillRect (right - 190.0, scoreBottom - 166.0, 202.0, 34.0)
                hud.Reserved.Add(HudLayout.rect (right-190.0) (scoreBottom-166.0) 202.0 34.0)
                stroke ctx Amber
                ctx.strokeRect (right - 190.0, scoreBottom - 166.0, 202.0, 34.0)
                ctx.textAlign <- "left"
                ctx.font <- FontLabel
                fill ctx Amber
                ctx.fillText ("KOMBO x" + hud.Numbers.[hud.Combo], right - 178.0, scoreBottom - 158.0)
                bar ctx (right - 96.0) (scoreBottom - 154.0) 96.0 6.0 (hud.ComboTimer / 8.0) Amber

            let missileY = if comboActive then scoreBottom - 204.0 else scoreBottom - 166.0
            let lockReady =
                target >= 0 && enemies.[target].Alive && hud.MissileAmmo + hud.MissileReserve > 0 &&
                Vec3.distance playerPosition enemies.[target].Position <= hud.MissileRange
            fill ctx "rgba(3, 12, 23, 0.74)"
            ctx.fillRect (right - 190.0, missileY, 202.0, 32.0)
            hud.Reserved.Add(HudLayout.rect (right-190.0) missileY 202.0 32.0)
            stroke ctx (if lockReady then Amber else CyanDim)
            ctx.strokeRect (right - 190.0, missileY, 202.0, 32.0)
            ctx.textAlign <- "left"
            ctx.font <- FontLabel
            fill ctx (if lockReady then Amber else TextColor)
            // Wie im Jägertraining startet J erst nach voller Aufschaltung im Suchkegel.
            let missileStatus =
                if hud.SuckerReady >= 0.0 then
                    if hud.SuckerStage <> VrakSystems.Ready then "RÜSSEL IM EINSATZ"
                    elif player.Controls.Brake && hud.HuskNear then "LEERES SCHIFF [J]"
                    elif lockReady && hud.Ripe then "KAPSEL HOLEN [J]"
                    else "RÜSSEL [J]"
                elif hud.ThornsSet >= 0 then (if player.Controls.Brake then "FALLE LEGEN [J]" else "WURFNETZ [J]")
                elif not lockReady then "RAKETEN [J]"
                elif hud.MissileLock >= 1.0 then "RAKETE [J] · AUFGESCHALTET"
                elif hud.MissileLock > 0.0 then sprintf "RAKETE [J] · ERFASST %d %%" (int (hud.MissileLock * 100.0))
                else "RAKETE · ZIEL INS VISIER"
            let reserve = if hud.MissileReserve > 0 then "  +" + string hud.MissileReserve + " RES." else ""
            ctx.fillText (missileStatus + reserve, right - 178.0, missileY + 6.0, 184.0)
            let cap = max 1 hud.MissileCapacity
            let step = min 28.0 (118.0 / float cap)
            let pipW = max 7.0 (step - 5.0)
            for p in 0 .. cap - 1 do
                let px = right - 178.0 + float p * step
                let filled = p < hud.MissileAmmo
                fill ctx (if filled then (if lockReady then Amber else Cyan) else "rgba(120, 175, 195, 0.18)")
                ctx.fillRect (px, missileY + 21.0, pipW, 5.0)
            if hud.MissileAmmo < cap then
                bar ctx (right - 54.0) (missileY + 21.0) 54.0 5.0 hud.MissileReload CyanDim

            fill ctx "rgba(3, 12, 23, 0.72)"
            ctx.fillRect (right - 190.0, scoreBottom - 126.0, 202.0, 116.0)
            hud.Reserved.Add(HudLayout.rect (right-190.0) (scoreBottom-126.0) 202.0 116.0)
            stroke ctx CyanDim
            ctx.strokeRect (right - 190.0, scoreBottom - 126.0, 202.0, 116.0)
            fill ctx Amber
            ctx.fillRect (right - 22.0, scoreBottom - 126.0, 34.0, 2.0)
            ctx.textAlign <- "right"
            ctx.font <- FontLabel
            fill ctx TextColor
            ctx.fillText ((if hud.Trading then "REISEN" else "SEKTOR"), right - 78.0, scoreBottom - 98.0)
            ctx.fillText ("GEGNER", right - 78.0, scoreBottom - 68.0)
            ctx.fillText ((if hud.Trading then "GEWINN" else "PUNKTE"), right - 78.0, scoreBottom - 38.0)
            ctx.font <- FontValue
            fill ctx Cyan
            ctx.fillText ((if hud.Trading then string hud.Trips else number hud (float (max 1 wave)) + "/6"), right, scoreBottom - 105.0)
            fill ctx (if enemiesAlive > 0 then Red else TextDim)
            ctx.fillText (number hud (float (enemiesAlive + hud.PendingEnemies)), right, scoreBottom - 75.0)
            fill ctx Amber
            ctx.fillText ((if hud.Trading then string hud.TradeProfit else hud.ScoreText), right, scoreBottom - 45.0)

        // Auftrag bleibt sichtbar, auch wenn die kurze Sektormeldung verschwunden ist.
        if hud.DuelStatus <> "" then
            drawObjective hud hud.StageName hud.Objective hud.DuelStatus hud.StageProgress false
        elif school = FlightSchool.Off then
            let title = (if hud.Intercepted then "ÜBERFALL  /  " elif sortie then "KEPLER-FLUGDIENST  /  " elif hud.Trading then "HANDELSFLUG  /  " else "MORGENLICHT  /  ") + hud.StageName
            let status =
                if hud.Intercepted then "Piratenschiffe im Feld · " + string enemiesAlive
                elif sortie then "Abfangjäger im Feld · " + string enemiesAlive
                elif hud.Trading && hud.Salvaging then "↑ Schub · X Stopp · B Dock · Handelsziel: " + string hud.TradeProfit + " / 1.000 CR"
                elif hud.Salvaging then "BERGUNG · Station anfliegen · [B] am Dock"
                elif hud.Countdown > 0 then "Feindlicher Anflug in " + string hud.Countdown + " s"
                else string enemiesAlive + " im Feld · " + string hud.PendingEnemies + " Verstärkungen unterwegs"
            let pulse =
                if PilotSkills.level world.Pilot 0 < 3 then ""
                elif world.Pilot.PulseCooldown <= 0.0 then " · V Störimpuls bereit"
                else " · V in " + string (int (ceil world.Pilot.PulseCooldown)) + " s"
            drawObjective hud title hud.Objective (status + pulse) hud.StageProgress false

        // Geld ist Kaufkraft, Punkte bleiben die getrennte Flugwertung.
        let compactTarget = target >= 0 && (w < 680.0 || h < 500.0)
        if school <> FlightSchool.Off && w >= 680.0 && not compactTarget then
            fill ctx "rgba(3, 12, 23, 0.85)"
            ctx.fillRect (w-236.0,42.0,220.0,62.0)
            hud.Reserved.Add(HudLayout.rect (w-236.0) 42.0 220.0 62.0)
            ctx.textAlign <- "right"
            ctx.font <- FontValue
            fill ctx Amber
            ctx.fillText (string hud.Credits + " CR",w-28.0,49.0)
            ctx.font <- FontSmall
            fill ctx TextColor
            ctx.fillText ("Je Übungsziel einmalig 100 CR",w-28.0,80.0,200.0)
        elif not sortie && school = FlightSchool.Off && not compactTarget then
            let walletY = if w < 680.0 then 128.0 else 42.0
            fill ctx "rgba(3, 12, 23, 0.85)"
            ctx.fillRect (w - 236.0, walletY, 220.0, 113.0)
            hud.Reserved.Add(HudLayout.rect (w-236.0) walletY 220.0 113.0)
            ctx.textAlign <- "right"
            ctx.font <- FontValue
            fill ctx Amber
            ctx.fillText (string hud.Credits + " CR", w-28.0, walletY+8.0)
            ctx.font <- FontSmall
            fill ctx (if hud.TurretCount > 0 then Cyan else TextDim)
            let turret =
                match hud.TurretCount with
                | 0 -> "AUTO-TURRET · WERFT: 350 CR"
                | 1 -> if hud.TurretsTracking > 0 then "AUTO-TURRET · ZIEL ERFASST" else "AUTO-TURRET · SUCHT ZIEL"
                | n -> sprintf "%d TÜRME · %d MIT ZIEL" n hud.TurretsTracking
            ctx.fillText (turret, w-28.0, walletY+43.0)
            fill ctx (if hud.CargoUsed >= hud.CargoCapacity then Amber else Cyan)
            ctx.fillText ("FRACHT " + string hud.CargoUsed + "/" + string hud.CargoCapacity + " t" + (if hud.Intercepted then "" elif hud.CargoUsed >= hud.CargoCapacity then " · VOLL → STATION" else " · KRYO-ERZ BERGEN"),w-28.0,walletY+67.0,200.0)
            fill ctx (if hud.SaveFailed then Amber else TextDim)
            let saveStatus = if hud.SaveFailed then "Speicherhinweis · Details mit F8" else hud.SaveText
            ctx.fillText (saveStatus, w - 28.0, walletY + 90.0, 200.0)
        elif hud.SaveFailed then
            ctx.textAlign <- "right"
            fill ctx Amber
            ctx.fillText ("Speicherhinweis · Details mit F8", w-16.0, 21.0)
        if hud.RewardTime > 0.0 then
            ctx.textAlign <- "center"
            fill ctx Amber
            ctx.font <- FontLabel
            ctx.fillText (hud.RewardText, centerX, h-185.0, w-32.0)
            let width = min (w-32.0) (ctx.measureText(hud.RewardText).width)
            hud.Reserved.Add(HudLayout.rect (centerX-width*0.5) (h-188.0) width 20.0)

        // ---- Meldung (blendet am Ende aus) ----
        if hud.BannerTime > 0.0 then
            let fadeOut = Math.Min(1.0, hud.BannerTime / 0.6)
            let fadeIn = Math.Min(1.0, (hud.BannerDuration - hud.BannerTime) / 0.25)
            ctx.globalAlpha <- fadeOut * fadeIn
            ctx.textAlign <- "center"
            ctx.font <- FontBanner
            fill ctx Cyan
            let bannerY = max 145.0 (h * 0.2)
            ctx.fillText (hud.Banner, centerX, bannerY, w - 32.0)
            let titleWidth = ctx.measureText(hud.Banner).width
            ctx.font <- FontSmall
            fill ctx TextColor
            ctx.fillText (hud.BannerSub, centerX, bannerY + 40.0, w - 32.0)
            let width = min (w-32.0) (max titleWidth (ctx.measureText(hud.BannerSub).width))
            hud.Reserved.Add(HudLayout.rect (centerX-width*0.5) bannerY width 56.0)
            ctx.globalAlpha <- 1.0

        // ---- Fraktions-Funk-Ticker (unten mittig) ----
        if hud.RadioTime > 0.0 && hud.RadioText <> "" then
            let fadeOut = Math.Min(1.0, hud.RadioTime / 0.45)
            let fadeIn = Math.Min(1.0, (hud.RadioDuration - hud.RadioTime) / 0.20)
            let accent =
                match hud.RadioFactionTag with
                | 0 -> Amber
                | 2 -> Red
                | 3 -> "#9be7d8"
                | _ -> Cyan
            let panHint =
                if hud.RadioPan < -0.2 then "◀ "
                elif hud.RadioPan > 0.2 then "▶ "
                else "· "
            let header = panHint + "FUNK // " + hud.RadioCallsign
            let boxW = min 540.0 (max 280.0 (w - 40.0))
            let boxX = centerX - boxW * 0.5
            // Über dem Gravidar, damit ein Funkspruch die Kontakte darauf nicht verdeckt. Unter
            // 1200 px träfe er dort Schild und Hülle und rückt über alle unteren Anzeigen.
            let boxY = if w < 1200.0 then h - 222.0 elif hud.RadarRange > 0.0 then h - 172.0 else h - 122.0
            ctx.globalAlpha <- fadeOut * fadeIn
            fill ctx "rgba(3, 12, 23, 0.84)"
            ctx.fillRect (boxX, boxY, boxW, 46.0)
            fill ctx accent
            ctx.fillRect (boxX, boxY, 3.0, 46.0)
            stroke ctx CyanDim
            ctx.lineWidth <- 1.0
            ctx.strokeRect (boxX, boxY, boxW, 46.0)
            ctx.textAlign <- "left"
            ctx.textBaseline <- "top"
            ctx.font <- FontSmall
            fill ctx accent
            ctx.fillText (header, boxX + 12.0, boxY + 6.0, boxW - 24.0)
            fill ctx TextColor
            ctx.fillText (hud.RadioText, boxX + 12.0, boxY + 24.0, boxW - 24.0)
            hud.Reserved.Add(HudLayout.rect boxX boxY boxW 46.0)
            ctx.globalAlpha <- 1.0

        // ---- Statistik oben links & Systemstatus oben rechts ----
        ctx.textAlign <- "left"
        ctx.font <- FontSmall
        fill ctx TextDim
        ctx.fillText (hud.StatsText, 16.0, 12.0)

        ctx.textAlign <- "right"
        let camLabel = if cameraMode = Cockpit then "COCKPIT" else "VERFOLGER"
        let soundLabel = if hud.Muted then "TON AUS" else "TON AN"
        let targetKey = if hud.DuelStatus = "" then "   [T] ZIEL" else "   [O] OPTIK"
        let helpKey = if hud.DuelStatus <> "" then "[P] PAUSE" else "[F1] HILFE"
        let systemKey =
            if w >= 680.0 && target >= 0 && world.Player.Alive && world.Player.Systems.Enabled &&
               enemies.[target].Systems.Enabled && world.DamageEnabled then "   [Z] SYSTEM" else ""
        ctx.fillText (helpKey + "   [C] " + camLabel + targetKey + systemKey + "   [M] " + soundLabel, right, 12.0)

        hud.Reserved.Add(HudLayout.rect 0.0 0.0 w 32.0)
        if scanElapsed >= 0.0 then
            hud.Reserved.Add(HudLayout.rect 16.0 (if w < 680.0 then 123.0 else max 129.0 (0.31*h)) 300.0 118.0)
        if target >= 0 && player.Alive then
            let enemy = enemies.[target]
            let delta = Vec3.lerp enemy.PrevPosition enemy.Position alpha - playerPosition
            let distance = Vec3.length delta
            let closing = Vec3.dot (player.Velocity-enemy.Velocity) delta / max 0.001 distance
            if not sortie && h >= 520.0 && w >= 493.0 && (world.Wingman |> Option.exists (fun mate -> mate.Alive)) then
                hud.Reserved.Add(HudLayout.rect (w-236.0) 164.0 220.0 100.0)
            if player.Systems.Enabled && w < 1160.0 then
                hud.Reserved.Add(HudLayout.rect 16.0 (if sortie then 181.0 else 126.0) 302.0 52.0)
            let box = HudLayout.targetBoxForHeight w h (not compactTarget && not sortie) sightBounds hud.Reserved
                            (if focus.IsSome then 128.0 else 104.0)
            hud.Reserved.Add box
            let suffix = if world.Wingman.IsSome then " " + string (target+1) else ""
            HudContacts.targetPanelWithId ctx box enemy brains.[target] distance closing (FlightSchool.onRange school) hud.Intercepted suffix (followsPilot target)
            if hud.RipeShare >= 0.0 then
                HudContacts.ripeness ctx box hud.RipeShare (hud.Ripe && hud.SuckerStage = VrakSystems.Ready) hud.PreyCrewed (hud.SuckerReady >= 1.0 && distance <= VrakSystems.leapRange + enemy.Radius)
            focus |> Option.iter (HudContacts.subsystemRow ctx box enemy player.PiercingShots)

    /// Abgedunkelter Hintergrund fuer die Vollbild-Texte (Menue, Pause, Game Over).
    let private dim (hud: Hud) (opacity: float) =
        let ctx = hud.Ctx
        ctx.globalAlpha <- opacity
        fill ctx "rgb(2, 3, 10)"
        ctx.fillRect (0.0, 0.0, hud.Width, hud.Height)
        ctx.globalAlpha <- 1.0

    /// Blinkende Aufforderung am unteren Rand des Textblocks.
    let private prompt (hud: Hud) (text: string) (y: float) =
        let ctx = hud.Ctx
        ctx.globalAlpha <- 0.7 + 0.3 * sin (hud.Time * 4.0)
        ctx.font <- FontLabel
        fill ctx Cyan
        ctx.fillText (text, hud.Width * 0.5, y)
        ctx.globalAlpha <- 1.0

    /// Pausen-Overlay (ueber dem weiter sichtbaren Flug-HUD).
    let drawPaused (hud: Hud) (mouseSensitivity: int) =
        let ctx = hud.Ctx
        dim hud 0.5
        ctx.textAlign <- "center"
        ctx.textBaseline <- "top"
        ctx.font <- FontTitle
        fill ctx Cyan
        ctx.fillText ("PAUSE", hud.Width * 0.5, hud.Height * 0.36)
        ctx.font <- FontLabel
        fill ctx TextColor
        ctx.fillText ("Maus " + string mouseSensitivity + " %   ·   Komma langsamer   ·   Punkt schneller", hud.Width * 0.5, hud.Height * 0.36 + 60.0, hud.Width - 28.0)
        ctx.fillText ("Mausmodus: " + (if hud.HoldStick then "HALTEN (Stick bleibt stehen)" else "WISCHEN (Stick federt zurück)") + "   ·   U wechselt", hud.Width * 0.5, hud.Height * 0.36 + 84.0, hud.Width - 28.0)
        prompt hud "P / ENTER / KLICK zum Fortsetzen · F8 für Spielstände" (hud.Height * 0.36 + 116.0)

    let private helpRows =
        [| "W / S · A / D", "Nase senken/heben · gieren"
           "Q / E", "Rollen"
           "Maus", "Steuern (Klick fängt die Maus, Esc gibt frei)"
           "U", "Mausmodus Wischen / Halten"
           "Mitteltaste", "Frei umsehen (halten)"
           "↑ / ↓ · Mausrad", "Schub regeln"
           "→ · ←", "Vollschub · Nullschub"
           "X", "Bremsen bis zum Stillstand"
           "Shift", "Boost (Vorrat im BOOST-Balken)"
           "L", "Tempo ans erfasste Ziel angleichen"
           "Leertaste · LMB", "Feuern"
           "T / Tab · RMB", "Ziel wechseln"
           "N · Z / Y", "Nächstes Ziel · Zielsystem wechseln"
           "V · J", "Störimpuls · Rakete / Torpedo"
           "K + Pfeile", "K halten für Drift · Pfeile versetzen"
           "1", "Täuschkörper bei Raketenalarm"
           "3 / 4 / 5 / 6", "Antrieb / Waffen / Schild / Normal"
           "G + Pfeile", "Schild verlagern · G gleicht aus"
           "7 / 8 / 9 / 0", "Falke 2 · Deckung / Angriff / Abfangen / Ruf"
           "B · G", "Andocken · Archivscan / Wrack bergen"
           "C · H", "Kamera wechseln · Heckblick (halten)"
           "Bild ↑ / ↓", "Verfolgerkamera näher / weiter"
           "O", "Flugoptik 1,8× und Feinsteuerung"
           "Komma · Punkt", "Maus-Empfindlichkeit − / +"
           "I · M", "Pitch invertieren · Ton"
           "P · F8", "Pause · Spielstände"
           "F3 · F4", "Bildrate · Schatten an/aus"
           "F7", "Galaxiekarte und Bordcomputer" |]

    /// Tastenübersicht über dem Flugbild (F1). Der Flug läuft darunter weiter.
    let drawHelp (hud: Hud) =
        let ctx = hud.Ctx
        let columns = if hud.Width >= 860.0 then 2 else 1
        let perColumn = (helpRows.Length + columns - 1) / columns
        let rowHeight = min 23.0 (max 13.0 ((hud.Height - 94.0) / float perColumn))
        let width = Math.Min(hud.Width - 32.0, (if columns = 2 then 820.0 else 430.0))
        let height = 62.0 + float perColumn * rowHeight
        let x0 = (hud.Width - width) * 0.5
        let y0 = Math.Max(16.0, (hud.Height - height) * 0.5)
        let columnWidth = width / float columns
        fill ctx "rgba(3, 12, 23, 0.94)"
        ctx.fillRect (x0, y0, width, height)
        stroke ctx CyanDim
        ctx.lineWidth <- 1.0
        ctx.strokeRect (x0, y0, width, height)
        fill ctx Cyan
        ctx.fillRect (x0, y0, 34.0, 2.0)
        ctx.textBaseline <- "top"
        ctx.textAlign <- "left"
        ctx.font <- FontLabel
        ctx.fillText ("FLUGSTEUERUNG", x0 + 18.0, y0 + 16.0)
        ctx.textAlign <- "right"
        ctx.font <- FontSmall
        fill ctx TextDim
        ctx.fillText ("F1 schließt", x0 + width - 18.0, y0 + 18.0)
        ctx.textAlign <- "left"

        for i in 0 .. helpRows.Length - 1 do
            let key, text = helpRows.[i]
            let x = x0 + 18.0 + float (i / perColumn) * columnWidth
            let y = y0 + 48.0 + float (i % perColumn) * rowHeight
            fill ctx Amber
            ctx.fillText (key, x, y, 128.0)
            fill ctx TextColor
            ctx.fillText (text, x + 136.0, y, columnWidth - 160.0)

    /// Game-Over-Bildschirm mit dem per setResult hinterlegten Ergebnis.
    let drawGameOver (hud: Hud) =
        let ctx = hud.Ctx
        let cx = hud.Width * 0.5
        let top = hud.Height * 0.26
        dim hud 0.55
        ctx.textAlign <- "center"
        ctx.textBaseline <- "top"
        ctx.font <- FontTitle
        fill ctx (if hud.ResultVictory then Cyan else Red)
        ctx.fillText ((if hud.ResultVictory then "ROUTE GESICHERT" else "SCHIFF ZERSTÖRT"), cx, top, hud.Width - 32.0)
        if hud.ResultVictory then
            ctx.font <- FontSmall
            fill ctx TextColor
            ctx.fillText ("Die Blockade ist gefallen. Operation Morgenlicht abgeschlossen.", cx, top + 54.0, hud.Width - 32.0)
        ctx.font <- FontValue
        fill ctx Amber
        ctx.fillText (hud.ResultScoreText, cx, top + 78.0)
        ctx.font <- FontLabel
        fill ctx TextColor
        ctx.fillText (hud.ResultDetailText, cx, top + 118.0)
        fill ctx (if hud.ResultIsBest then Green else TextDim)
        ctx.fillText (hud.ResultBestText, cx, top + 144.0)
        let action =
            if hud.ResultVictory then "ENTER / Klick · Neuen Flug wählen"
            elif hud.HasSave then "ENTER / Klick · Letzten Spielstand laden"
            else "ENTER / Klick · Neuer Versuch"
        prompt hud (action + "     F8 · Spielstände") (top + 196.0)
