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

type Hud =
    { Canvas: HTMLCanvasElement
      Ctx: CanvasRenderingContext2D
      /// Vorformatierte Strings "0" .. "999".
      Numbers: string[]
      /// Groesse in CSS-Pixeln und Verhaeltnis physische/CSS-Pixel.
      mutable Width: float
      mutable Height: float
      mutable Ratio: float
      /// Roter Randverlauf fuer das Treffer-Feedback (wird bei Groessenaenderung neu erzeugt).
      mutable Vignette: CanvasGradient
      mutable ShieldVignette: CanvasGradient
      mutable Impacts: CombatFeedback.State
      // --- Scratch der Projektion ---
      mutable ClipX: float
      mutable ClipY: float
      mutable ClipW: float
      mutable ScreenX: float
      mutable ScreenY: float
      // --- Zwischengespeicherte Texte ---
      mutable ScoreValue: int
      mutable ScoreText: string
      mutable StatsText: string
      /// Texte der Vollbild-Seiten; werden beim Betreten des Zustands einmal gesetzt.
      mutable BestText: string
      mutable HasSave: bool
      mutable SaveText: string
      mutable SaveFailed: bool
      mutable ResultScoreText: string
      mutable ResultDetailText: string
      mutable ResultBestText: string
      mutable ResultIsBest: bool
      mutable ResultVictory: bool
      mutable StageName: string
      mutable Objective: string
      mutable StageProgress: float
      mutable PendingEnemies: int
      mutable Countdown: int
      mutable Credits: int
      mutable CargoUsed: int
      mutable CargoCapacity: int
      mutable FreightGate: string option
      mutable CourseGate: string option
      mutable Trading: bool
      mutable Trips: int
      mutable TradeProfit: int
      mutable TurretCount: int
      mutable TurretsTracking: int
      mutable MissileAmmo: int
      mutable MissileCapacity: int
      mutable MissileRange: float
      mutable MissileReserve: int
      mutable MissileReload: float
      /// Fortschritt der Raketenaufschaltung auf das markierte Ziel, 0 bis 1.
      mutable MissileLock: float
      mutable ScannerAddon: bool
      /// Zusätzlicher G-Scan-Radius aus der Forschung (Horchantenne) für Archive und Erz.
      mutable ScanBonus: float
      mutable Salvaging: bool
      mutable RewardText: string
      mutable RewardTime: float
      // --- Meldungen und Effekte ---
      mutable Banner: string
      mutable BannerSub: string
      mutable BannerTime: float
      mutable BannerDuration: float
      /// Funkstille (Totfeld): Der Gravidar reicht nur kurz, Fernkontakte fallen aus.
      mutable Silence: bool
      /// Rumpfhitzelast in Ofenhausen (0..100).
      mutable Heat: float
      /// Ruß-Blindheit in Ofenhausen (0..1); das Gravidar bleibt scharf.
      mutable Smoke: float
      /// Kurze Statusnotiz am Wärmestreifen (z. B. KÜHLSEGEL, ABSTICHWELLE).
      mutable HeatNote: string
      mutable EchoActive: bool
      mutable EchoWarning: bool
      mutable EchoTime: float
      mutable EchoNote: string
      mutable Theta: ThetaRules.Effects option
      mutable ThetaTime: float
      mutable KeplerActive: bool
      mutable KeplerScan: float
      mutable KeplerNote: string
      mutable KeplerWarning: bool
      mutable KeplerFrost: float
      mutable KeplerGlint: float
      mutable KeplerPass: bool
      mutable KeplerTime: float
      mutable KeplerIced: bool
      mutable KeplerTelescope: string
      mutable NordermuendActive: bool
      mutable NordermuendTime: float
      mutable NordermuendNote: string
      mutable NordermuendWarning: bool
      mutable NordermuendStatus: string
      mutable NordermuendStatusColor: int
      mutable NordermuendHandlot: bool
      mutable NordermuendDrift: Vec3
      mutable NordermuendWaveFlash: bool
      mutable NordermuendContractTitle: string
      mutable NordermuendContractDetail: string
      mutable NordermuendContractLeft: float
      mutable RadioCallsign: string
      mutable RadioText: string
      mutable RadioFactionTag: int
      mutable RadioPan: float
      mutable RadioTime: float
      mutable RadioDuration: float
      /// > 0: Treffermarke am Fadenkreuz sichtbar (eigener Laser hat getroffen).
      mutable HitMarker: float
      /// 0..1: roter Bildrand nach erlittenem Schaden.
      mutable DamageFlash: float
      /// Index des erfassten Gegners oder -1.
      mutable Target: int
      /// true, wenn das Ziel manuell per T/Tab/RMB aufgeschaltet wurde.
      mutable ManualLock: bool
      /// Aktueller Kill-Kombo-Multiplikator (1..4) und Restzeit.
      mutable Combo: int
      mutable ComboTimer: float
      mutable Muted: bool
      /// Boost-Vorrat 0..1 und Sperre nach dem Leerfliegen (vom Aufrufer pro Frame gesetzt).
      mutable BoostReserve: float
      mutable BoostLocked: bool
      /// Mausmodus fuer Pausentext und Stick-Anzeige.
      mutable HoldStick: bool
      /// Schub ist an das Tempo des Ziels gekoppelt.
      mutable MatchSpeed: bool
      /// Im Simulator ersetzt die Rundenauswahl den Kampagnenauftrag.
      mutable DuelStatus: string
      mutable MaskedContacts: bool[]
      mutable TurnThrottle: float
      Reserved: ResizeArray<HudLayout.Rect>
      Markers: ResizeArray<HudContacts.Marker>
      // --- Freund/Feind-Lage des Frames (clear setzt sie zurueck) ---
      /// Kleinste Gegnerentfernungen aufsteigend, siehe HudContacts.offerNearest.
      Nearest: float[]
      mutable Hostiles: int
      mutable Friends: int
      /// > 0: der Gravidar steht in diesem Frame. Spaetere Zeichner tragen Verbuendete nach.
      mutable RadarRange: float
      mutable RadarOrigin: Vec3
      mutable RadarToLocal: Quat
      /// Die Lagezeile neben dem Gravidar steht noch aus.
      mutable RadarReadout: bool
      // --- Scratch des Randpfeils: Position und Richtung ---
      mutable EdgeX: float
      mutable EdgeY: float
      mutable EdgeDX: float
      mutable EdgeDY: float
      // --- Entfernungsangaben der Gegner: gesammelt, dann nach Rang ohne Ueberlappung gesetzt ---
      RangeX: float[]
      RangeY: float[]
      /// Ausweichplatz ueber dem Rahmen.
      RangeAlt: float[]
      RangeHalf: float[]
      /// Kleiner ist wichtiger: das Ziel -1, sonst die Entfernung.
      RangeRank: float[]
      RangeText: string[]
      RangeTint: string[]
      mutable RangeCount: int
      /// Die ersten Angaben stehen schon im Bild; spaetere weichen ihnen.
      mutable RangePlaced: int
      /// Zielrahmen des Frames (Half 0 = keiner); fremde Angaben weichen ihm.
      mutable TargetX: float
      mutable TargetY: float
      mutable TargetHalf: float
      /// Visier des Frames (projectSight); Angaben halten es frei.
      mutable SightX: float
      mutable SightY: float
      mutable SightOn: bool
      mutable InCombat: bool
      mutable Time: float
      /// Letzter eigener Treffer lag auf dem Schild (blaue statt helle Treffermarke).
      mutable HitShield: bool
      /// > 0: Abschussmarke am Fadenkreuz (klingt ab).
      mutable KillMarker: float
      /// Trefferrichtungen: je Platz [x, y, z, Restzeit], Richtung in Weltkoordinaten.
      DamageDirs: float[]
      /// Dargestellte Kamerarotation des Frames (fuer die Trefferrichtung).
      mutable ViewRotation: Quat }

[<RequireQualifiedAccess>]
module Hud =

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

    [<Literal>]
    let private Cyan = "rgba(120, 230, 255, 0.92)"

    [<Literal>]
    let private CyanDim = "rgba(120, 230, 255, 0.16)"

    [<Literal>]
    let private TextColor = "rgba(205, 220, 240, 0.85)"

    [<Literal>]
    let private TextDim = "rgba(205, 220, 240, 0.5)"

    [<Literal>]
    let private Red = HudContacts.HostileTint

    [<Literal>]
    let private RedSoft = "rgba(255, 90, 70, 0.62)"

    [<Literal>]
    let private Amber = "rgba(255, 200, 100, 0.95)"

    [<Literal>]
    let private Green = HudContacts.FriendTint

    [<Literal>]
    let private ShieldBlue = "rgba(90, 170, 255, 0.95)"

    [<Literal>]
    let private FontSmall = "12px ui-monospace, Consolas, monospace"

    [<Literal>]
    let private FontLabel = "600 12px ui-monospace, Consolas, monospace"

    [<Literal>]
    let private FontValue = "600 22px ui-monospace, Consolas, monospace"

    [<Literal>]
    let private FontReadout = "600 17px ui-monospace, Consolas, monospace"

    [<Literal>]
    let private FontBanner = "600 30px ui-monospace, Consolas, monospace"

    [<Literal>]
    let private FontTitle = "600 46px ui-monospace, Consolas, monospace"

    /// Abstand der Randpfeile vom Bildschirmrand (CSS-Pixel).
    [<Literal>]
    let private EdgeMargin = 46.0

    /// Bis zu dieser Entfernung wird eine Vorhaltemarke angezeigt (Laser-Reichweite).
    [<Literal>]
    let private LeadRange = SubsystemTarget.Range

    /// Gleichzeitig angezeigte Trefferrichtungen.
    [<Literal>]
    let private DamageSlots = 4

    [<Literal>]
    let private HitMarkerTime = 0.22

    [<Literal>]
    let private KillMarkerTime = 0.6

    /// Hoechstzahl gesammelter Entfernungsangaben je Frame.
    [<Literal>]
    let private RangeSlots = 24

    [<Literal>]
    let private TargetRank = -1.0

    [<Literal>]
    let private FriendRank = -0.5

    let inline private fill (ctx: CanvasRenderingContext2D) (color: string) = ctx.fillStyle <- U3.Case1 color
    let inline private stroke (ctx: CanvasRenderingContext2D) (color: string) = ctx.strokeStyle <- U3.Case1 color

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
          BoostLocked = false
          HoldStick = false
          MatchSpeed = false
          DuelStatus = ""
          MaskedContacts = Array.empty
          TurnThrottle = 0.0
          Reserved = ResizeArray()
          Markers = ResizeArray()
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
        HudContacts.resetNearest hud.Nearest
        hud.Hostiles <- 0
        hud.Friends <- 0
        hud.RadarRange <- 0.0
        hud.RadarReadout <- false
        hud.RangeCount <- 0
        hud.RangePlaced <- 0
        hud.TargetHalf <- 0.0
        hud.SightOn <- false

    let queueMarker (hud: Hud) glyph x y radius tint priority quiet title detail =
        hud.Markers.Add
            { Glyph = glyph; X = x; Y = y; Radius = if quiet then min 5.0 radius else radius
              Tint = tint; Priority = priority; Quiet = quiet; Title = title; Detail = detail }

    /// Meldet einen lebenden Gegner fuer Lagezeile und Entfernungsangaben. Vor den Markern aufrufen.
    let noteHostile (hud: Hud) (distance: float) =
        hud.Hostiles <- hud.Hostiles + 1
        HudContacts.offerNearest hud.Nearest distance

    /// Gehoert der Kontakt zu den naechsten Gegnern des Frames?
    let isNearest (hud: Hud) (distance: float) = distance <= hud.Nearest.[HudContacts.NearestShown - 1]

    /// String fuer eine Zahl aus der Tabelle (auf 0..999 begrenzt).
    let private number (hud: Hud) (value: float) : string =
        let n = int (value + 0.5)
        hud.Numbers.[(if n < 0 then 0 elif n > 999 then 999 else n)]

    /// Projiziert einen Weltpunkt: Clip-Koordinaten und (falls vor der Kamera)
    /// Bildschirmkoordinaten landen in den Scratch-Feldern des HUD.
    let project (hud: Hud) (viewProj: Mat4) (x: float) (y: float) (z: float) =
        let m = viewProj.Data
        let cx = float m.[0] * x + float m.[4] * y + float m.[8] * z + float m.[12]
        let cy = float m.[1] * x + float m.[5] * y + float m.[9] * z + float m.[13]
        let cw = float m.[3] * x + float m.[7] * y + float m.[11] * z + float m.[15]
        hud.ClipX <- cx
        hud.ClipY <- cy
        hud.ClipW <- cw

        if cw > 1e-3 then
            hud.ScreenX <- (cx / cw * 0.5 + 0.5) * hud.Width
            hud.ScreenY <- (0.5 - cy / cw * 0.5) * hud.Height

    /// Liegt der zuletzt projizierte Punkt sichtbar im Bild?
    let onScreen (hud: Hud) : bool =
        hud.ClipW > 1e-3
        && hud.ScreenX >= 0.0
        && hud.ScreenX <= hud.Width
        && hud.ScreenY >= 0.0
        && hud.ScreenY <= hud.Height

    /// Vier Eckwinkel um (x, y).
    let private bracket (ctx: CanvasRenderingContext2D) (x: float) (y: float) (size: float) (corner: float) =
        ctx.beginPath ()
        ctx.moveTo (x - size, y - size + corner)
        ctx.lineTo (x - size, y - size)
        ctx.lineTo (x - size + corner, y - size)
        ctx.moveTo (x + size - corner, y - size)
        ctx.lineTo (x + size, y - size)
        ctx.lineTo (x + size, y - size + corner)
        ctx.moveTo (x + size, y + size - corner)
        ctx.lineTo (x + size, y + size)
        ctx.lineTo (x + size - corner, y + size)
        ctx.moveTo (x - size + corner, y + size)
        ctx.lineTo (x - size, y + size)
        ctx.lineTo (x - size, y + size - corner)
        ctx.stroke ()

    /// Gefuelltes Dreieck bei (x, y), Spitze in Richtung (dx, dy) (normalisiert).
    let private arrow (ctx: CanvasRenderingContext2D) (x: float) (y: float) (dx: float) (dy: float) (size: float) =
        // Senkrechte zur Pfeilrichtung
        let px = -dy
        let py = dx
        ctx.beginPath ()
        ctx.moveTo (x + dx * size, y + dy * size)
        ctx.lineTo (x - dx * size * 0.6 + px * size * 0.75, y - dy * size * 0.6 + py * size * 0.75)
        ctx.lineTo (x - dx * size * 0.6 - px * size * 0.75, y - dy * size * 0.6 - py * size * 0.75)
        ctx.closePath ()
        ctx.fill ()

    /// Randpunkt und Richtung fuer den zuletzt projizierten Punkt ausserhalb des Bilds;
    /// das Ergebnis steht in den Edge-Feldern.
    let private edge (hud: Hud) (aspect: float) =
        let centerX, centerY = hud.Width * 0.5, hud.Height * 0.5
        // Bildschirmrichtung zum Kontakt. Die Clip-Koordinaten VOR der Division
        // durch w zeigen auch fuer Ziele hinter der Kamera in die richtige
        // Richtung; aspect entzerrt die Projektion.
        let mutable sx = hud.ClipX * aspect
        let mutable sy = -hud.ClipY
        let len = sqrt (sx * sx + sy * sy)

        if len > 1e-6 then
            sx <- sx / len
            sy <- sy / len
        else
            // Genau hinter dem Spieler: nach unten zeigen
            sx <- 0.0
            sy <- 1.0

        // Vom Bildmittelpunkt in Pfeilrichtung bis an den (eingerueckten) Rand
        let limitX = centerX - EdgeMargin
        // Nach unten frueher stoppen: dort stehen Statusblock, Radar und Wertung.
        let limitY = if sy > 0.0 then Math.Max(60.0, centerY - 186.0) else centerY - EdgeMargin

        let scale =
            Math.Min(
                (if abs sx > 1e-6 then limitX / abs sx else Double.MaxValue),
                (if abs sy > 1e-6 then limitY / abs sy else Double.MaxValue)
            )

        hud.EdgeX <- centerX + sx * scale
        hud.EdgeY <- centerY + sy * scale
        hud.EdgeDX <- sx
        hud.EdgeDY <- sy

    /// Kurzer Markertext mit dunklem Saum, lesbar vor Sonne, Planet und Explosion.
    let private haloText (ctx: CanvasRenderingContext2D) (text: string) (x: float) (y: float) =
        ctx.font <- FontSmall
        ctx.textAlign <- "center"
        ctx.textBaseline <- "middle"
        ctx.lineJoin <- "round"
        ctx.lineWidth <- 3.0
        stroke ctx "rgba(3, 10, 18, 0.88)"
        ctx.strokeText (text, x, y)
        ctx.lineJoin <- "miter"
        ctx.fillText (text, x, y)

    /// Merkt eine Entfernungsangabe vor; flushRanges setzt sie nach Rang.
    /// rank: kleiner ist wichtiger (TargetRank, FriendRank, sonst die Entfernung).
    let private queueRange (hud: Hud) (x: float) (y: float) (alt: float) (distance: float) (rank: float) (tag: string) (tint: string) =
        let i = hud.RangeCount
        if i < RangeSlots then
            let range = HudContacts.distanceText distance
            let text = if tag = "" then range else tag + " · " + range
            hud.RangeX.[i] <- x
            hud.RangeY.[i] <- y
            hud.RangeAlt.[i] <- alt
            hud.RangeHalf.[i] <- 4.0 + 3.7 * float text.Length
            hud.RangeRank.[i] <- rank
            hud.RangeText.[i] <- text
            hud.RangeTint.[i] <- tint
            hud.RangeCount <- i + 1

    let private swapRange (hud: Hud) a b =
        if a <> b then
            let x = hud.RangeX.[a]
            let y = hud.RangeY.[a]
            let alt = hud.RangeAlt.[a]
            let half = hud.RangeHalf.[a]
            let rank = hud.RangeRank.[a]
            let text = hud.RangeText.[a]
            let tint = hud.RangeTint.[a]
            hud.RangeX.[a] <- hud.RangeX.[b]
            hud.RangeY.[a] <- hud.RangeY.[b]
            hud.RangeAlt.[a] <- hud.RangeAlt.[b]
            hud.RangeHalf.[a] <- hud.RangeHalf.[b]
            hud.RangeRank.[a] <- hud.RangeRank.[b]
            hud.RangeText.[a] <- hud.RangeText.[b]
            hud.RangeTint.[a] <- hud.RangeTint.[b]
            hud.RangeX.[b] <- x
            hud.RangeY.[b] <- y
            hud.RangeAlt.[b] <- alt
            hud.RangeHalf.[b] <- half
            hud.RangeRank.[b] <- rank
            hud.RangeText.[b] <- text
            hud.RangeTint.[b] <- tint

    /// Ist der Platz (x, y) fuer die Angabe k frei von Visier, Zielrahmen und gesetzten Angaben?
    let private rangeFree (hud: Hud) k placed (x: float) (y: float) =
        let half = hud.RangeHalf.[k]
        let rank = hud.RangeRank.[k]
        let mutable free =
            not hud.SightOn || abs (x - hud.SightX) >= half + 15.0 || abs (y - hud.SightY) >= 23.0
        // Nur Gegner weichen dem Zielrahmen; ein Verbuendeter darf darin stehen.
        if rank >= 0.0 && hud.TargetHalf > 0.0 && abs (x - hud.TargetX) < half + hud.TargetHalf && abs (y - hud.TargetY) < 8.0 + hud.TargetHalf then
            free <- false
        if free && rank <> TargetRank then
            for j in 0 .. placed - 1 do
                if abs (x - hud.RangeX.[j]) < half + hud.RangeHalf.[j] + 3.0 && abs (y - hud.RangeY.[j]) < 15.0 then free <- false
        free

    /// Setzt die gesammelten Entfernungsangaben: das Ziel zuerst, dann die naeheren Gegner.
    /// Ist der Platz unter dem Rahmen belegt, steht die Angabe darueber. Was auch dort das
    /// Visier, den Zielrahmen oder eine gesetzte Angabe ueberdecken wuerde, entfaellt.
    let flushRanges (hud: Hud) =
        let n = hud.RangeCount
        if n > hud.RangePlaced then
            let ctx = hud.Ctx
            let xs, ys, halves, ranks = hud.RangeX, hud.RangeY, hud.RangeHalf, hud.RangeRank
            let mutable placed = hud.RangePlaced
            for k in placed .. n - 1 do
                let mutable best = k
                for j in k + 1 .. n - 1 do
                    if ranks.[j] < ranks.[best] then best <- j
                swapRange hud k best
                let x = xs.[k]
                let half = halves.[k]
                let mutable y = ys.[k]
                let mutable free = rangeFree hud k placed x y
                if not free then
                    let alt = hud.RangeAlt.[k]
                    if rangeFree hud k placed x alt then
                        y <- alt
                        free <- true
                    // Die Angabe des Ziels steht immer.
                    elif ranks.[k] = TargetRank then free <- true
                if free then
                    ys.[k] <- y
                    fill ctx hud.RangeTint.[k]
                    haloText ctx hud.RangeText.[k] x y
                    hud.Reserved.Add(HudLayout.rect (x - half) (y - 8.0) (2.0 * half) 16.0)
                    swapRange hud k placed
                    placed <- placed + 1
            hud.RangePlaced <- placed
            hud.RangeCount <- placed

    /// Verbuendeter Kontakt: gruenes Delta mit Name und Entfernung im Beschriftungslayout.
    /// Wichtige Verbuendete ausserhalb des Bilds behalten einen gruenen Randwinkel.
    /// hull 0..1; unter 35 % steht die Huelle als Warnung in der zweiten Zeile.
    let drawFriend (hud: Hud) (viewProj: Mat4) (viewer: Vec3) (p: Vec3) (name: string) (hull: float) priority key quiet =
        project hud viewProj p.X p.Y p.Z
        hud.Friends <- hud.Friends + 1
        let weak = hull < 0.35
        if onScreen hud then
            if quiet then queueMarker hud HudContacts.Delta hud.ScreenX hud.ScreenY 5.0 Green priority true "" ""
            else
                let detail = if weak then "! HÜLLE " + number hud (hull * 100.0) + " %" else ""
                queueMarker hud HudContacts.Delta hud.ScreenX hud.ScreenY 7.0 Green priority false
                    (HudContacts.friendTitle name (Vec3.distance viewer p)) detail
        elif key then
            // Offener Winkel statt des gefuellten Gegnerpfeils; Name und Entfernung bildeinwaerts.
            edge hud (hud.Width / hud.Height)
            let ctx = hud.Ctx
            let x, y, dx, dy = hud.EdgeX, hud.EdgeY, hud.EdgeDX, hud.EdgeDY
            let r = 9.0
            stroke ctx Green
            ctx.lineWidth <- 2.2
            ctx.beginPath ()
            ctx.moveTo (x - dx * r - dy * r * 0.8, y - dy * r + dx * r * 0.8)
            ctx.lineTo (x + dx * r, y + dy * r)
            ctx.lineTo (x - dx * r + dy * r * 0.8, y - dy * r - dx * r * 0.8)
            ctx.stroke ()
            hud.Reserved.Add(HudLayout.around x y (r + 2.0))
            let tag = if weak then "! " + name else name
            let reach = 20.0 + 3.7 * float (tag.Length + 9)
            let ty = y - dy * 21.0
            queueRange hud (x - dx * reach) ty (ty + (if dy > 0.0 then -16.0 else 16.0)) (Vec3.distance viewer p) FriendRank tag Green

    /// Beschrifteter Balken: Hintergrund plus gefuellter Anteil 0..1.
    let private bar
        (ctx: CanvasRenderingContext2D)
        (x: float)
        (y: float)
        (width: float)
        (height: float)
        (fraction: float)
        (color: string)
        =
        fill ctx CyanDim
        ctx.fillRect (x, y, width, height)
        fill ctx color
        ctx.fillRect (x, y, width * Math.Max(0.0, Math.Min(1.0, fraction)), height)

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

    // Gemeinsamer Gravidar. Reichweite und Kontakte bestimmt das jeweilige Gefecht.
    let private visibleContact (hud: Hud) i =
        i >= hud.MaskedContacts.Length || not hud.MaskedContacts.[i]

    let drawRadarBase (hud: Hud) radarRange scanElapsed scanRange =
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

    let radarContact (hud: Hud) radarRange (playerPosition: Vec3) toLocal p tint glyph size core =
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

    let drawRadarCenter (hud: Hud) radarRange =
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
    let radarFrame (hud: Hud) (origin: Vec3) (toLocal: Quat) =
        hud.RadarOrigin <- origin
        hud.RadarToLocal <- toLocal

    /// Der Funk-Ticker des Flug-HUD liegt ab 860 px Breite ueber der oberen Gravidar-Haelfte.
    let private radioOverRadar (hud: Hud) =
        hud.RadioTime > 0.0 && hud.RadioText <> "" && hud.Width >= 860.0

    /// Verbuendeter auf dem Gravidar: gruenes Delta. Ohne Gravidar im Frame geschieht nichts.
    /// Nachgetragene Kontakte bleiben unter einem laufenden Funkspruch.
    let radarFriend (hud: Hud) (p: Vec3) size core =
        if hud.RadarRange > 0.0 then
            if radioOverRadar hud then
                let ctx = hud.Ctx
                ctx.save ()
                ctx.beginPath ()
                ctx.rect (hud.Width * 0.5 - 92.0, hud.Height - 76.0, 184.0, 60.0)
                ctx.clip ()
                radarContact hud hud.RadarRange hud.RadarOrigin hud.RadarToLocal p Green HudContacts.Delta size core
                ctx.restore ()
            else
                radarContact hud hud.RadarRange hud.RadarOrigin hud.RadarToLocal p Green HudContacts.Delta size core

    /// Lage rechts am Gravidar: Zahl der Gegner, der naechste in Metern, Zahl der Verbuendeten.
    /// Im freien Flug ohne Kontakte entfaellt sie. Unter einem Funkspruch rueckt sie zusammen.
    let drawRadarReadout (hud: Hud) =
        hud.RadarReadout <- false
        if hud.Hostiles > 0 || hud.Friends > 0 then
            let ctx = hud.Ctx
            let compact = radioOverRadar hud
            let friends = hud.Friends > 0
            let hostile = hud.Hostiles > 0
            let width = 66.0
            let height =
                if compact then (if friends then 58.0 else 40.0)
                elif friends then 102.0 else 62.0
            let x = hud.Width * 0.5 + 94.0
            let y = if compact then hud.Height - 16.0 - height else hud.Height - 118.0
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
            if compact then
                ctx.font <- FontLabel
                ctx.textAlign <- "left"
                ctx.fillText ("FEIND", x + 6.0, y + 7.0)
                ctx.textAlign <- "right"
                ctx.fillText (count, x + width - 6.0, y + 7.0)
                ctx.font <- FontSmall
                ctx.fillText (nearest, x + width - 6.0, y + 22.0)
                if friends then
                    fill ctx Green
                    ctx.font <- FontLabel
                    ctx.fillText (hud.Numbers.[min 999 hud.Friends], x + width - 6.0, y + 41.0)
                    ctx.textAlign <- "left"
                    ctx.fillText ("FREUND", x + 6.0, y + 41.0)
            else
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

    let drawWorldMarkers (hud: Hud) =
        flushRanges hud
        if hud.RadarReadout then drawRadarReadout hud
        HudContacts.draw hud.Ctx hud.Width hud.Height hud.Reserved hud.Markers

    /// 3D-Sensorschirm (Gravidar) unten in der Bildmitte: zeigt Gegner und nahe
    /// Gross-Asteroiden relativ zur Ausrichtung des eigenen Schiffs mit Hoehenlinien.
    let private drawRadar
        (hud: Hud)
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

        if not sortie && not hud.Silence && (school = FlightSchool.Off || school = FlightSchool.Dock) then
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

    let drawCustoms (hud: Hud) (vp: Mat4) (blockade: BlockadeState) (f: CapitalFlightState) (player: Vec3) freightSix =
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

    let drawStation (hud: Hud) (viewProj: Mat4) (aspect: float) (outpost: Outpost) (position: Vec3) (dockBlocked: bool) =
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
            queueMarker hud glyph x y 10.0 Cyan 100 hud.InCombat (outpost.Name + " · " + string (int distance) + " m") prompt

    /// Short streaks expand from the projected direction of travel after a jump.
    let drawJumpTransit (hud: Hud) (viewProj: Mat4) (position: Vec3) (direction: Vec3) progress =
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
    let drawJumpGates (hud: Hud) (viewProj: Mat4) (sector: SectorDef) (position: Vec3) =
        for gate in sector.Gates do
            let distance = Vec3.distance gate.Position position
            // Nah am Tor rückt die Marke über den Ring, damit die Durchfahrt frei bleibt.
            let p = if distance < 120.0 then gate.Position + Quat.up (Universe.gateRotation sector gate) * 30.0 else gate.Position
            project hud viewProj p.X p.Y p.Z
            if onScreen hud then
                let title = gate.Label + " · " + string (int distance) + " m"
                if hud.FreightGate = Some gate.TargetSectorId then
                    queueMarker hud HudContacts.CargoCrate hud.ScreenX hud.ScreenY 9.0 Green 75 hud.InCombat ("Frachtkurs · " + title) ""
                elif hud.CourseGate = Some gate.TargetSectorId then
                    queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY 9.0 Cyan 72 hud.InCombat ("Kurs · " + title) ""
                else
                    queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY 8.0 Amber 50 hud.InCombat title ""

    /// A seized liner broadcasts locally. Ordinary contacts still require looking at the hull.
    let drawTraffic (hud: Hud) viewProj (fleet: Traffic.Fleet) position =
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
    let private nearCentre (hud: Hud) =
        Math.Sqrt((hud.ScreenX - hud.Width * 0.5) ** 2.0 + (hud.ScreenY - hud.Height * 0.5) ** 2.0) < hud.Height * 0.2

    /// Zeigt einen bemerkten Ort als Frage. Liefert false, wenn der Ort benannt ist und
    /// normal gezeichnet werden soll.
    let private drawUnnamed (hud: Hud) (viewProj: Mat4) glyph tint (place: DiscoveryPlace option) (anchor: Vec3) (edge: float) =
        match place with
        // Die laufende Spur zeichnet drawSpur; ein benanntes Wrack behält seine Bergungsanzeige.
        | Some place when Discovery.isLead place && (place.Class <> Find || not (Discovery.isNamed place)) -> true
        | Some place when not (Discovery.isNamed place) ->
            if Discovery.stage place = DiscoveryStage.Noticed && not hud.InCombat && edge <= place.LureRange then
                project hud viewProj anchor.X anchor.Y anchor.Z
                if onScreen hud then
                    queueMarker hud glyph hud.ScreenX hud.ScreenY 4.0 tint 30 (not (nearCentre hud))
                        place.Unknown (noticedDetail place edge)
            true
        | _ -> false

    /// Die laufende Spur: im Bild mit Beschreibung, sonst als Peilung am Bildrand. Bis der
    /// Ort benannt ist, steht dort keine Entfernung (WELT_REGELN R2).
    let drawSpur (hud: Hud) (viewProj: Mat4) (aspect: float) sector (drift: Vec3 option) (position: Vec3) =
        match Discovery.currentLead () with
        | Some place when place.Sector = sector && not hud.InCombat && not hud.Silence ->
            match Discovery.extent place drift with
            | Some (centre, radius) ->
                let named = Discovery.isNamed place
                let distance = Vec3.distance centre position
                let localMarker =
                    match place.Source with
                    | Workshop _ -> named && distance <= 430.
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
                    let title = if named then sprintf "%s · %d m" (Discovery.name place) (int distance) else "Spur · " + place.Unknown
                    let detail =
                        if named then
                            match place.Source with
                            | Workshop i -> sprintf "%s · +%d CR Spur" OfenSites.all.[i].Site.Role Discovery.LeadBonus
                            | _ -> sprintf "Spur · anfliegen und vermessen · +%d CR" Discovery.LeadBonus
                        else noticedDetail place (distance - radius)
                    queueMarker hud glyph x y 7.0 "#ffd27a" 80 false title detail
            | None -> ()
        | _ -> ()

    let drawWrecks (hud: Hud) (viewProj: Mat4) sector recoveries (position: Vec3) =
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
    let drawSights (hud: Hud) (viewProj: Mat4) sector (position: Vec3) =
        for station in Habitats.inSector sector do
            let p = station.Position
            let distance = Vec3.distance p position
            let place = Discovery.forSight sector station.Name
            let workPrompt =
                match place with
                | Some { Source = Workshop i; Key = key } when distance <= 430. ->
                    OfenSurvey.prompt key |> Option.map (fun hint -> OfenSites.all.[i],hint)
                | _ -> None
            let edge =
                match place with
                | Some { Source = ZoneSight (_,_,r) } -> distance - r
                | _ -> distance - station.Radius
            match workPrompt with
            | Some (work,hint) ->
                // Im Bauwerk verschwindet die Mitte oft hinter dem Cockpit.
                // Bedienhinweise bleiben auch dort lesbar.
                let aim = OfenSurvey.target work
                project hud viewProj aim.X aim.Y aim.Z
                let x,y =
                    if onScreen hud then hud.ScreenX,hud.ScreenY
                    else hud.Width*0.5,hud.Height*0.63
                let title = sprintf "%s · %d m" station.Name (int (Vec3.distance position aim))
                queueMarker hud HudContacts.Diamond x y 6.0 Amber 96 false title hint
            | None when (match place with Some ({ Source = Workshop _ } as x) -> Discovery.isLead x | _ -> false) -> ()
            | None when drawUnnamed hud viewProj HudContacts.Circle Cyan place p edge -> ()
            | None when distance > station.Radius ->
                project hud viewProj p.X p.Y p.Z
                if onScreen hud then
                    let showName = not hud.InCombat && (nearCentre hud || distance < station.Radius+400.)
                    let detail =
                        match place with
                        | Some ({ Source = Workshop _ } as x) ->
                            if Discovery.stage x = DiscoveryStage.Examined then "Untersucht"
                            else station.Role
                        | Some x when x.Key="th-klinik" -> station.Role + " · Kein Andocken"
                        | Some x when x.Sector = EchoLayout.sector || x.Sector = ThetaLayout.sector ->
                            if Discovery.stage x = DiscoveryStage.Examined then "Vermessen" else station.Role
                        | Some x when Discovery.stage x = DiscoveryStage.Examined -> "Vermessen · " + station.Role
                        | Some _ -> "Mitte durchfliegen · " + station.Role
                        | None -> station.Role + " · Kein Andocken"
                    queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 6.0 Cyan 32 (not showName)
                        (station.Name + " · " + string (int distance) + " m") detail
            | None -> ()
        for s in SectorSights.forSector sector do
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
                    let detail =
                        match place with
                        | Some place when Discovery.stage place = DiscoveryStage.Examined -> "Vermessen"
                        | Some _ -> "Noch nicht vermessen · anfliegen"
                        | None -> ""
                    queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 4.0 tint 25 (not near)
                        (s.Name + " · " + string (int distance) + " m") detail

    /// Das Wanderfeld oder der Tiegel-Konvoi: Name und Distanz, sobald er nah ist oder die Nase darauf zeigt.
    let drawDrift (hud: Hud) (viewProj: Mat4) sector (orbit: DriftOrbit option) (centre: Vec3 option) (position: Vec3) =
        match orbit, centre with
        | Some o, Some c ->
            let distance = Vec3.distance c position
            let place = Discovery.forDrift sector
            if drawUnnamed hud viewProj HudContacts.Circle Green place c (distance - o.Tube) then ()
            elif distance > o.Tube then
                project hud viewProj c.X c.Y c.Z
                if onScreen hud then
                    let near = (distance < 900.0 || nearCentre hud) && not hud.InCombat
                    queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 Green 28 (not near)
                        (o.Name + " · " + string (int distance) + " m") "Treibt auf eigener Bahn · etwas Erz im Pulk"
        | None, Some c when sector = 1 || sector = EchoLayout.sector || sector = ThetaLayout.sector ->
            let range = if sector = 1 then 140. elif sector = ThetaLayout.sector then 115. else 130.
            let distance = Vec3.distance c position
            let place = Discovery.forDrift sector
            if drawUnnamed hud viewProj HudContacts.Circle Green place c (distance - range) then ()
            elif distance > range then
                project hud viewProj c.X c.Y c.Z
                if onScreen hud then
                    let near = (distance < 900.0 || nearCentre hud) && not hud.InCombat
                    let title,hint =
                        if sector = 1 then "Tiegel-Konvoi »Glutfluss«", "Windschatten hinter kaltem Tiegel kühlt"
                        elif sector = ThetaLayout.sector then ThetaCycle.probeName, "2 Sekunden im Kielwasser bleiben"
                        else EchoCycle.courierName, "Eigene Kennung · im Kielwasser Schild laden"
                    queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 5.0 Green 28 (not near)
                        (title + " · " + string (int distance) + " m") hint
        | _ -> ()

    /// Sektorlage: der offene Einsatz (am Bildrand als Peilung) und die Erznester des
    /// Sektors mit ihren noch ungebrochenen Erzadern.
    let drawSectorOps (hud: Hud) (viewProj: Mat4) (aspect: float) sector (op: SectorOp option) packets link (asteroids: AsteroidField) (position: Vec3) (log: OuterRoutes.FlightLog) time (poiLog: SectorPoi.Log) =
        let bearing (p: Vec3) glyph =
            project hud viewProj p.X p.Y p.Z
            if onScreen hud then hud.ScreenX,hud.ScreenY,glyph
            else
                let dx,dy = hud.ClipX / max 0.01 aspect,-hud.ClipY
                let length = sqrt (dx*dx + dy*dy)
                let nx,ny = if length < 0.001 then 0.0,1.0 else dx/length,dy/length
                hud.Width*0.5 + nx*max 16.0 (hud.Width*0.5-30.0),
                hud.Height*0.5 + ny*max 16.0 (hud.Height*0.5-186.0),HudContacts.Bearing(nx,ny)
        for poi in SectorPoi.bySector.[sector] do
            let pinned = poiLog.Pinned = Some poi.Id
            let point = SectorPoi.target poiLog poi
            let distance = Vec3.distance position point
            // Lebenszyklus: Ein noch unbenannter Ort des Ortsverzeichnisses zeigt sich nur als Frage.
            let place = Discovery.forIndex poi.Id
            let unnamed = drawUnnamed hud viewProj HudContacts.Square "#a7ebac" place (poi.Position + Vec3(0.0, 28.0, 0.0)) (max 0.0 (distance - 50.0))
            if not unnamed && (pinned || (not hud.InCombat && distance < 680.)) then
                let x,y,glyph = bearing point HudContacts.Square
                let detail =
                    if SectorPoi.doneAt poiLog poi then "Abgeschlossen"
                    elif pinned || distance < 300. then SectorPoi.instruction poiLog poi
                    else SectorPoi.category poi.Kind
                queueMarker hud glyph x y 7.0 "#a7ebac" (if pinned then 86 else 56) hud.InCombat (sprintf "%s · %d m" poi.Name (int distance)) detail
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
            queueMarker hud glyph x y 8.0 "#c8adef" 78 false title detail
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
                    let detail = if veins > 0 then string veins + " Erzadern · Kruste aufbrechen" else "Abgebaut"
                    queueMarker hud HudContacts.Circle hud.ScreenX hud.ScreenY 6.0 (if veins > 0 then Amber else CyanDim) 40 hud.InCombat
                        ("Erznest " + nest.Name + " · " + string (int distance) + " m") detail
        match op with
        | Some op when Vec3.distance position outer.Port < Universe.reach sector ->
            let p = op.Position
            let distance = Vec3.distance p position
            let x,y,glyph = bearing p HudContacts.Diamond
            let tint = if op.Kind = Lifeboat then Cyan elif op.Kind = Flotsam then Amber else Red
            if Discovery.signalNamed op then
                queueMarker hud glyph x y 9.0 tint 90 false (op.Title + " · " + string (int distance) + " m") op.Detail
            else
                // Unklares Signal: Richtung und Farbe, aber weder Titel noch Entfernung (WELT_REGELN R2).
                let progress = Discovery.signalProgress op
                let detail =
                    if progress > 0.0 then sprintf "Peilung %d %%" (int (100.0 * progress))
                    else Discovery.signalSense op + " · Nase darauf halten zum Peilen"
                queueMarker hud glyph x y 9.0 tint 90 false "Unklares Signal" detail
        | _ -> ()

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

    /// Waffenachse auf Zieltiefe projizieren, damit die Verfolgerkamera keinen Zielfehler erzeugt.
    let projectSight (hud: Hud) viewProj (muzzle: Vec3) (forward: Vec3) depth =
        let aimDistance = if depth > 5.0 then min 800.0 depth else 800.0
        let sight = muzzle + forward * aimDistance
        project hud viewProj sight.X sight.Y sight.Z
        let aimVisible = hud.ClipW > 1e-3
        let aimX = if aimVisible then hud.ScreenX else hud.Width * 0.5
        let aimY = if aimVisible then hud.ScreenY else hud.Height * 0.5
        hud.SightX <- aimX
        hud.SightY <- aimY
        hud.SightOn <- aimVisible
        struct (aimX, aimY, aimVisible)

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

    [<Struct>]
    type FlightReadings =
        { Shield: float; Hull: float; Speed: float; Throttle: float; Brake: bool
          Boost: float; BoostLocked: bool; MatchSpeed: bool; Alive: bool; Overdrive: bool }

    let gaugeBarWidth w =
        if w >= 760.0 then min 190.0 (w * 0.5 - 230.0) else min 190.0 (max 84.0 (w - 380.0))

    let private rechargeLabel tenths =
        "LÄDT IN " + string (tenths / 10) + "," + string (tenths % 10) + " s"

    let private rechargeLabels = Array.init 100 rechargeLabel

    let private drawGaugesCore (hud: Hud) (input: InputState) scanRange turnThrottle (values: FlightReadings) shieldDelay =
        let ctx, w, h = hud.Ctx, hud.Width, hud.Height
        // ---- Unten links: Schild, Huelle, Tempo, Schub, Boost ----
        let left = 24.0
        let barX = left + 62.0
        // Neben dem mittigen Gravidar genügend Platz für die Zahlen lassen.
        let barW = gaugeBarWidth w
        let baseY = h - 156.0
        let hullFraction = values.Hull
        let critical = hullFraction < Damage.CriticalHull
        fill ctx "rgba(3, 12, 23, 0.72)"
        ctx.fillRect (left - 12.0, baseY - 18.0, barW + 118.0, 164.0)
        hud.Reserved.Add(HudLayout.rect (left-12.0) (baseY-18.0) (barW+118.0) 164.0)
        fill ctx Cyan
        ctx.fillRect (left - 12.0, baseY - 18.0, 34.0, 2.0)
        stroke ctx CyanDim
        ctx.strokeRect (left - 12.0, baseY - 18.0, barW + 118.0, 164.0)
        ctx.textAlign <- "left"
        ctx.textBaseline <- "top"
        ctx.font <- FontLabel
        if w < 760.0 && scanRange > 0.0 && values.Alive then
            fill ctx "#deabf3"
            let labelWidth = if w < 680.0 then max 64.0 (w - 242.0) else 200.0
            ctx.fillText ("[G] Scan " + number hud scanRange + " m", left, baseY - 15.0, labelWidth)
        fill ctx TextColor
        ctx.fillText ("SCHILD", left, baseY)
        ctx.fillText ("HÜLLE", left, baseY + 22.0)
        ctx.fillText ("TEMPO", left, baseY + 54.0)
        ctx.fillText ("SCHUB", left, baseY + 84.0)
        ctx.fillText ("BOOST", left, baseY + 102.0)
        bar ctx barX (baseY + 1.0) barW 10.0 values.Shield ShieldBlue
        bar ctx barX (baseY + 23.0) barW 10.0 hullFraction (if critical then Red else Green)
        let loss y remaining lost color =
            let width = barW * min lost (1.0 - remaining)
            if width >= 0.5 then
                fill ctx color
                // Der volle Balken bleibt der verfügbaren Energie vorbehalten.
                ctx.fillRect (barX + barW * remaining, y + 3.5, width, 3.0)
        loss (baseY + 1.0) values.Shield hud.Impacts.ShieldLoss "#bbeaff"
        loss (baseY + 23.0) hullFraction hud.Impacts.HullLoss "#ffb27e"
        // Die zwölf Pixel zwischen den Balken bleiben auch bei schmalem HUD frei.
        match shieldDelay with
        | ValueSome delay when values.Alive && values.Shield < 1.0 ->
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            fill ctx (if delay > 0.0 then Amber else Cyan)
            let label =
                if Double.IsInfinity delay then "GESPERRT"
                elif delay <= 0.0 then "LÄDT"
                else
                    let tenths = int (ceil (delay * 10.0))
                    if tenths < rechargeLabels.Length then rechargeLabels.[tenths] else rechargeLabel tenths
            ctx.fillText (label, barX, baseY + 11.0, barW)
        | _ -> ()
        bar ctx barX (baseY + 86.0) barW 6.0 values.Throttle (if values.Brake then Red else Cyan)
        bar ctx barX (baseY + 104.0) barW 6.0 values.Boost (if values.BoostLocked then Red else Amber)
        if turnThrottle > 0.0 then
            let middle = barX + turnThrottle * barW
            fill ctx (if abs (values.Throttle - turnThrottle) <= 0.08 then Green else Amber)
            ctx.fillRect (middle - 0.08 * barW, baseY + 82.0, 0.16 * barW, 2.0)
            ctx.fillRect (middle - 1.0, baseY + 82.0, 2.0, 12.0)
            ctx.font <- FontSmall
            ctx.fillText (number hud (values.Throttle * 100.0), barX + barW + 8.0, baseY + 82.0)
        ctx.font <- FontSmall
        fill ctx TextColor
        ctx.fillText (number hud (values.Shield * 100.0), barX + barW + 8.0, baseY)
        ctx.fillText (number hud (hullFraction * 100.0), barX + barW + 8.0, baseY + 22.0)
        ctx.font <- FontValue
        fill ctx Cyan
        ctx.fillText (number hud values.Speed + " m/s", barX, baseY + 46.0)
        if values.MatchSpeed then
            ctx.font <- FontSmall
            fill ctx Amber
            ctx.textAlign <- "right"
            ctx.fillText ("= ZIELTEMPO", barX + barW + 30.0, baseY + 56.0)
            ctx.textAlign <- "left"
        let keyWidth = (barW + 88.0) / 3.0
        let key index label action =
            let x = left + float index * (keyWidth + 3.0)
            let pressed =
                if turnThrottle > 0.0 && index < 2 then input.HeldCodes.Contains (if index = 0 then "KeyR" else "KeyF")
                else Input.isDown input action
            fill ctx (if pressed then "#87e5d7" else "#1d3642")
            ctx.fillRect (x, baseY+118.0, keyWidth, 21.0)
            ctx.font <- FontLabel
            fill ctx (if pressed then "#08232b" else "#d9f4ee")
            ctx.fillText (label, x+5.0, baseY+122.0, keyWidth-8.0)
        key 0 (if turnThrottle > 0.0 then "R Schub +" else "↑ Schub +") GameAction.ThrottleUp
        key 1 (if turnThrottle > 0.0 then "F Schub −" else "↓ Schub −") GameAction.ThrottleDown
        key 2 "X Bremse" GameAction.Brake

        let warning text color =
            fill ctx "rgba(10, 13, 23, 0.94)"
            ctx.fillRect (left - 12.0, baseY - 44.0, 140.0, 22.0)
            fill ctx color
            ctx.fillRect (left - 12.0, baseY - 44.0, 3.0, 22.0)
            ctx.font <- FontLabel
            ctx.fillText (text, left, baseY - 38.0)
        // Bei kritischer Hülle bleibt der Hinweis auch zwischen den Pulsen lesbar.
        if critical && values.Alive then
            warning "HÜLLE KRITISCH" (if sin (hud.Time * 6.0) > 0.0 then "#ffae91" else Red)
        elif hud.Heat >= 80.0 && values.Alive then
            warning "ÜBERHITZUNG · KÜHLEN" (if sin (hud.Time * 8.0) > 0.0 then "#ffb870" else Red)
        elif hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0 && values.Alive then
            warning "SCHILD AUS" Amber
        elif values.Overdrive && values.Alive then
            ctx.font <- FontLabel
            fill ctx Amber
            ctx.fillText ("WAFFEN-OVERDRIVE AKTIV", left, baseY - 38.0)

        // Das Hafenband bleibt auch ohne Ton lesbar. Die zwölf Segmente
        // rücken synchron zur roten Bojenkette vor.
        if values.Alive && hud.EchoActive then
            let t = hud.EchoTime
            let slot = EchoCycle.slot t
            let free = EchoCycle.openBand t
            let color = if hud.EchoWarning then Red elif free then Cyan else Amber
            let y = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0. && values.Shield <= 0.) then 82. else 58.)
            let width = min 354. (hud.Width * 0.42)
            fill ctx "rgba(2, 15, 21, 0.84)"
            ctx.fillRect (left-9.,y-4.,width+18.,if hud.EchoNote = "" then 21. else 41.)
            ctx.font <- FontLabel
            fill ctx color
            let label =
                if EchoCycle.dropout t then "SENDEAUSFALL"
                elif slot=12 then "FUNKPAUSE"
                elif free then "BAND FREI"
                elif EchoCycle.pulse t then "SPITZE"
                else "SENDUNG"
            let seconds =
                if EchoCycle.quiet t then EchoCycle.period - EchoCycle.phase t
                elif free then 3. - t%6.
                elif EchoCycle.pulse t then 6. - t%6.
                else 4.5 - t%6.
            ctx.fillText (sprintf "%s  %.1f s" label seconds,left,y,width*0.52)
            let step = width*0.036
            for i in 0..11 do
                let active = i = slot && not (EchoCycle.dropout t)
                fill ctx (if active then color else "rgba(113,200,198,0.34)")
                ctx.fillRect (left+width*0.565+float i*step,y+(if active then 0. else 4.),max 1. (step-2.),if active then 11. else 5.)
            if hud.EchoNote <> "" then
                fill ctx (if hud.EchoWarning then Red else "#e1fbff")
                ctx.font <- FontSmall
                ctx.fillText (hud.EchoNote,left,y+19.,width)

        // Kompakter Docksburg-Streifen (Werfttakt mit 4 Segmenten, Restzeit, Scan-Stress, Eis/Pass & Zonennotiz).
        match hud.Theta with
        | Some fx when values.Alive ->
            let t = hud.ThetaTime
            let color =
                if fx.Warning || ThetaCycle.warning t then Red
                elif ThetaCycle.listening t then Cyan else Amber
            let label =
                if ThetaCycle.freeRun t then "FREILAUF"
                elif ThetaCycle.listening t then "HORCHFENSTER"
                elif ThetaCycle.surge t then "RÜCKLAUF"
                elif ThetaCycle.warning t then "VORWARNUNG"
                else "AUFNAHME"
            let y = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0. && values.Shield <= 0.) then 82. else 58.)
            let width = min 382. (hud.Width * 0.45)
            fill ctx "rgba(8, 10, 28, 0.86)"
            ctx.fillRect (left-9.,y-4.,width+18.,if fx.Note="" then 21. else 41.)
            ctx.font <- FontLabel
            fill ctx color
            ctx.fillText (sprintf "THETA  ·  %s  %.1f s" label (ThetaCycle.remaining t),left,y,width*0.65)
            let step = width*0.0195
            for i in 0..15 do
                let active = int (ThetaCycle.phase t/2.) = i
                let tint = if i<6 then Amber elif i<10 then Red else Cyan
                fill ctx (if active then "#ffffff" elif ThetaCycle.freeRun t then Cyan else tint)
                ctx.fillRect (left + width*0.69 + float i*step,y+(if active then 0. else 4.),max 1. (step-2.),if active then 12. else 5.)
            if fx.Note <> "" then
                fill ctx (if fx.Warning then Red else "#e1fbff")
                ctx.font <- FontSmall
                ctx.fillText (fx.Note,left,y+19.,width)
        | _ -> ()

        if values.Alive && hud.KeplerActive then
            let ky = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) then 88.0 else 64.0)
            let kc = if hud.KeplerWarning || hud.KeplerScan >= 80.0 then Red elif hud.KeplerScan > 45.0 then Amber else Cyan
            let width = min 396.0 (hud.Width * 0.46)
            let kt = hud.KeplerTime
            let kphase = KeplerCycle.phase kt
            let pt = KeplerCycle.phaseTime kt
            let kleft =
                match kphase with
                | KeplerPhase.Kranschicht -> 85.0 - pt
                | KeplerPhase.PruefIntervall -> 145.0 - pt
                | KeplerPhase.Schweissfenster -> 205.0 - pt
                | _ -> 240.0 - pt
            let pc =
                if KeplerCycle.isBlackout kt then Cyan
                elif kphase = KeplerPhase.PruefIntervall then Red
                elif kphase = KeplerPhase.Schweissfenster then Amber
                else Cyan
            fill ctx "rgba(4, 14, 24, 0.86)"
            ctx.fillRect (left - 9.0, ky - 6.0, width + 18.0, if hud.KeplerNote = "" then 38.0 else 56.0)
            ctx.font <- FontLabel
            fill ctx pc
            let phaseText =
                if KeplerCycle.isBlackout kt then "STROMAUSFALL"
                else KeplerCycle.phaseLabel kphase
            ctx.fillText (sprintf "%s  %.0f s" phaseText (max 0.0 kleft), left, ky - 2.0, width * 0.62)
            // 4 Takt-Segmente rechts oben
            let segW = max 10.0 (width * 0.075)
            let activeIdx = int kphase
            for i in 0..3 do
                fill ctx (if i = activeIdx then pc else "rgba(130, 195, 225, 0.25)")
                ctx.fillRect (left + width * 0.65 + float i * (segW + 3.0), ky + (if i = activeIdx then 0.0 else 3.0), segW, if i = activeIdx then 9.0 else 4.0)
            // Zweite Zeile: Scan-Balken + EIS / PASS Badges
            fill ctx kc
            let badges = (if hud.KeplerIced then " · EIS" else "") + (if hud.KeplerPass then " · PASS" else "")
            ctx.fillText (sprintf "SCAN %.0f %%%s" hud.KeplerScan badges, left, ky + 14.0, 146.0)
            let bw = max 48.0 (width - 158.0)
            bar ctx (left + 150.0) (ky + 17.0) bw 7.0 (min 1.0 (hud.KeplerScan / 100.0)) kc
            if hud.KeplerNote <> "" then
                fill ctx (if hud.KeplerWarning then Red else "#e1f4ff")
                ctx.font <- FontSmall
                ctx.fillText (hud.KeplerNote, left, ky + 34.0, width)

        if values.Alive && hud.NordermuendActive then
            let extraNote = if hud.NordermuendNote <> "" then 18.0 else 0.0
            let extraContract = if hud.NordermuendContractTitle <> "" then 16.0 else 0.0
            let panelH = 40.0 + extraNote + extraContract
            let ny = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) then 88.0 else 64.0) - (panelH - 38.0)
            let width = min 416.0 (hud.Width * 0.48)
            let nt = hud.NordermuendTime
            let ph = NordermuendCycle.phase nt
            let outl = NordermuendCycle.outlier nt
            let outlName = NordermuendCycle.outlierName outl
            let phLeft = NordermuendCycle.remaining nt
            let gold = "rgba(232, 198, 126, 0.96)"
            let pc =
                match outl with
                | NordermuendOutlier.Sturmflut -> Red
                | NordermuendOutlier.DunklesLot -> "rgba(195, 130, 255, 0.96)"
                | NordermuendOutlier.Nippzeit -> Cyan
                | _ ->
                    match ph with
                    | TidePhase.Ebbe -> Cyan
                    | TidePhase.Stauwasser -> gold
                    | TidePhase.Flut -> Amber
                    | _ -> Red
            let sc =
                match hud.NordermuendStatusColor with
                | 1 -> Green
                | 2 -> Red
                | _ -> gold
            fill ctx "rgba(6, 14, 22, 0.88)"
            ctx.fillRect (left - 9.0, ny - 6.0, width + 18.0, panelH)
            stroke ctx (if hud.NordermuendWarning then Red else "rgba(212, 180, 114, 0.42)")
            ctx.lineWidth <- 1.0
            ctx.strokeRect (left - 9.0, ny - 6.0, width + 18.0, panelH)
            ctx.font <- FontLabel
            fill ctx pc
            let head =
                if outlName <> "" then sprintf "%s  %.0f s  ·  %s" (NordermuendCycle.phaseName ph) (max 0.0 phLeft) outlName
                else sprintf "%s  %.0f s" (NordermuendCycle.phaseName ph) (max 0.0 phLeft)
            ctx.fillText (head, left, ny - 1.0, width * 0.66)
            let segW = max 10.0 (width * 0.068)
            let activeIdx = int ph
            for i in 0 .. 3 do
                fill ctx (if i = activeIdx then pc else "rgba(170, 190, 210, 0.24)")
                ctx.fillRect (left + width * 0.68 + float i * (segW + 3.0), ny + (if i = activeIdx then 1.0 else 4.0), segW, if i = activeIdx then 9.0 else 4.0)
            fill ctx sc
            ctx.fillText (hud.NordermuendStatus, left, ny + 16.0, width * 0.72)
            // Handlot-Strömungsvektor (Kompasspfeil nach Freischaltung am Lotshaus)
            if hud.NordermuendHandlot then
                let dx, dz = hud.NordermuendDrift.X, hud.NordermuendDrift.Z
                let mag = sqrt (dx * dx + dz * dz)
                let ax = left + width - 58.0
                let ay = ny + 21.0
                fill ctx Cyan
                ctx.font <- FontSmall
                ctx.fillText (sprintf "LOT %.0f" mag, ax + 14.0, ay - 5.0, 52.0)
                stroke ctx Cyan
                ctx.lineWidth <- 1.5
                ctx.beginPath ()
                ctx.arc (ax, ay, 8.0, 0.0, 2.0 * Math.PI)
                ctx.stroke ()
                if mag > 0.2 then
                    let nx, nyDir = dx / mag, dz / mag
                    ctx.beginPath ()
                    ctx.moveTo (ax - nx * 4.0, ay - nyDir * 4.0)
                    ctx.lineTo (ax + nx * 7.0, ay + nyDir * 7.0)
                    ctx.stroke ()
            let mutable rowY = ny + 33.0
            if hud.NordermuendNote <> "" then
                fill ctx (if hud.NordermuendWarning then Red else "#e8f2f7")
                ctx.font <- FontSmall
                ctx.fillText (hud.NordermuendNote, left, rowY, width)
                rowY <- rowY + 18.0
            if hud.NordermuendContractTitle <> "" then
                fill ctx gold
                ctx.font <- FontSmall
                ctx.fillText (sprintf "%s · %.0f s" hud.NordermuendContractTitle (max 0.0 hud.NordermuendContractLeft), left, rowY, width)

        // Kompakter Wärmestreifen (nur in Ofenhausen sichtbar, sobald Hitze oder Zonennotiz aktiv ist).
        if values.Alive && (hud.Heat > 1.0 || hud.HeatNote <> "") then
            let hy = baseY - (if critical || hud.Heat >= 80.0 || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) || values.Overdrive then 62.0 else 38.0)
            let hc =
                if hud.Heat >= 80.0 then Red
                elif hud.Heat > 50.0 then Amber
                elif hud.HeatNote = "KÜHLSEGEL" || hud.HeatNote = "KÜHLFAHNE" || hud.HeatNote = "TIEGELSCHATTEN" || hud.HeatNote = "SCHATTENARM" || hud.HeatNote = "OBERDECK" then Cyan
                else Amber
            fill ctx "rgba(3, 12, 23, 0.78)"
            ctx.fillRect (left - 12.0, hy - 3.0, barW + 118.0, 18.0)
            ctx.font <- FontLabel
            fill ctx hc
            let tag = if hud.HeatNote <> "" then "HITZE · " + hud.HeatNote else "HITZE"
            ctx.fillText (tag, left - 6.0, hy, 114.0)
            let hw = max 28.0 (barW - 50.0)
            bar ctx (left + 112.0) (hy + 2.0) hw 7.0 (min 1.0 (hud.Heat / 100.0)) hc
            ctx.font <- FontSmall
            ctx.fillText (number hud hud.Heat + " %", left + barW + 76.0, hy - 1.0)

    let drawGauges hud input scanRange turnThrottle values =
        drawGaugesCore hud input scanRange turnThrottle values ValueNone

    let drawPlayerGauges (hud: Hud) input scanRange (player: Ship) =
        let hasShield = player.MaxShield > 0.0
        drawGaugesCore hud input scanRange hud.TurnThrottle
            { Shield = (if hasShield then player.Shield / player.MaxShield else 0.0)
              Hull = player.Hull / player.MaxHull
              Speed = Vec3.length player.Velocity; Throttle = player.Controls.Throttle; Brake = player.Controls.Brake
              Boost = hud.BoostReserve; BoostLocked = hud.BoostLocked; MatchSpeed = hud.MatchSpeed
              Alive = player.Alive; Overdrive = player.Overdrive > 0.0 }
            (if hasShield then ValueSome player.ShieldDelay else ValueNone)

    let drawObjective (hud: Hud) (title: string) (objective: string) (status: string) progress warning =
        let ctx, w = hud.Ctx, hud.Width
        let missionWidth = if w < 680.0 then w-32.0 else min 560.0 (w-268.0)
        fill ctx "rgba(3, 12, 23, 0.78)"
        ctx.fillRect (16.0, 38.0, missionWidth, 80.0)
        hud.Reserved.Add(HudLayout.rect 16.0 38.0 missionWidth 80.0)
        ctx.textAlign <- "left"
        ctx.font <- FontLabel
        fill ctx Cyan
        ctx.fillText (title, 28.0, 49.0, missionWidth - 24.0)
        ctx.font <- FontSmall
        fill ctx TextColor
        ctx.fillText (objective, 28.0, 69.0, missionWidth - 24.0)
        fill ctx (if warning then Red else TextDim)
        ctx.fillText (status, 28.0, 88.0, missionWidth - 24.0)
        bar ctx 28.0 109.0 (missionWidth - 24.0) 3.0 progress Cyan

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
        =
        let ctx = hud.Ctx
        let w = hud.Width
        let h = hud.Height
        let player =
            match world.Wingman with
            | Some mate when not world.Player.Alive && mate.Alive -> mate
            | _ -> world.Player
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

        // ---- Zielpunkt des Schiffs (Fadenkreuz) ----
        let forward = Quat.forward playerRotation
        // In der Verfolgerkamera entsteht bei nahen Zielen Parallaxe. Das Visier
        // zeigt die Schussachse auf Zieltiefe, ohne die Geschosse zu lenken.
        let muzzle = playerPosition + Quat.rotateVec3 playerRotation ((player.GunLeft + player.GunRight) * 0.5)
        let focus = SubsystemTarget.resolve world hud.Target
        let depth =
            if hud.Target >= 0 && hud.Target < enemies.Length && enemies.[hud.Target].Alive && visibleContact hud hud.Target then
                Vec3.dot (enemies.[hud.Target].Position - muzzle) forward
            else 0.0
        let struct (aimX, aimY, aimVisible) =
            match focus with
            | Some (_, SubsystemTarget.Exposed aim) when aim.Depth > 10.0 ->
                projectSight hud viewProj playerPosition forward aim.Depth
            | _ -> projectSight hud viewProj muzzle forward depth

        let sightBounds =
            let r = if cameraMode = Cockpit then 68.0 else 38.0
            HudLayout.rect (aimX-r) (aimY-38.0) (r + (if opticsActive then 112.0 else r)) 76.0
        hud.Reserved.Add sightBounds

        if player.Alive then drawDriftMarker hud viewProj playerPosition player.Velocity

        // ---- Zielerfassung: manuell gewaehltes Ziel bleibt bestehen, solange es lebt;
        //      sonst der Gegner, der dem Fadenkreuz am naechsten liegt.
        let mutable target = -1

        if hud.ManualLock && hud.Target >= 0 && hud.Target < enemies.Length && enemies.[hud.Target].Alive then
            if visibleContact hud hud.Target then target <- hud.Target
        else
            hud.ManualLock <- false
            let mutable bestScore = Double.MaxValue

            for i in 0 .. enemies.Length - 1 do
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

                    let mutable candidate =
                        if onScreen hud then
                            let sx = hud.ScreenX - aimX
                            let sy = hud.ScreenY - aimY
                            sqrt (sx * sx + sy * sy)
                        else
                            10000.0 + distance

                    if i = hud.Target then
                        candidate <- candidate * 0.6

                    if candidate < bestScore then
                        bestScore <- candidate
                        target <- i

        hud.Target <- target

        hud.InCombat <- sortie || (target >= 0 && enemies |> Array.exists (fun e ->
            e.Alive && Vec3.distanceSq e.Position playerPosition <= LeadRange*LeadRange))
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

                let profile = EnemyProfiles.profile brains.[i].Role

                let charging = brains.[i].WeaponCharge > 0.0 && brains.[i].Role >= EnemyRole.Gunship
                if isTarget && onScreen hud then
                    targetX <- hud.ScreenX
                    targetY <- hud.ScreenY
                    targetVisible <- true
                drawEnemyMarker hud aspect enemy.Radius distance isTarget (enemy.HitFlash > 0.35) charging attacking training
                    (if training then "" else profile.Color) (if tailing then "IM HECK" else "") (rangeShown hud aimX aimY isTarget attacking distance)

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
                let time = CombatCore.leadTime CombatCore.standardLaser player.BoltSpeedScale px py pz vx vy vz

                if time > 0.0 then
                    project hud viewProj (ex + vx * time) (ey + vy * time) (ez + vz * time)

                    if onScreen hud then
                        drawLead hud aimX aimY targetVisible targetX targetY
            | None -> ()

        drawReticle hud input cameraMode opticsActive aimX aimY (aimVisible && player.Alive)
            (player.Overdrive > 0.0) hud.HitMarker hud.HitShield hud.KillMarker

        let scanRange = if school = FlightSchool.Off && hud.DuelStatus = "" then RelicArchive.range world.Pilot + hud.ScanBonus else 0.0
        drawPlayerGauges hud input scanRange player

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
                if not lockReady then "RAKETEN [J]"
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
            let title = (if sortie then "KEPLER-FLUGDIENST  /  " elif hud.Trading then "HANDELSFLUG  /  " else "MORGENLICHT  /  ") + hud.StageName
            let status =
                if sortie then "Abfangjäger im Feld · " + string enemiesAlive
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
            ctx.fillText ("FRACHT " + string hud.CargoUsed + "/" + string hud.CargoCapacity + " t" + (if hud.CargoUsed >= hud.CargoCapacity then " · VOLL → STATION" else " · KRYO-ERZ BERGEN"),w-28.0,walletY+67.0,200.0)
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
            let boxY = if w < 860.0 then h - 222.0 else h - 122.0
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
            HudContacts.targetPanelWithId ctx box enemy brains.[target] distance closing (FlightSchool.onRange school) suffix (followsPilot target)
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
