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

type HudState =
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
      mutable Intercepted: bool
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
      mutable MuensterwallActive: bool
      mutable MuensterwallTime: float
      mutable MuensterwallNote: string
      mutable MuensterwallWarning: bool
      mutable MuensterwallStatus: string
      mutable MuensterwallStatusColor: int
      mutable MuensterwallShower: float
      mutable MuensterwallSheltered: bool
      mutable MuensterwallForecast: string
      mutable MuensterwallContractTitle: string
      mutable MuensterwallContractLeft: float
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
      /// Khar-Vulkath: Schutz des angepassten Panzers in Schichten, Ladung der Plasma-Lanzen (0 bis 1) oder -1.
      mutable HideLayers: int
      mutable LanceCharge: float
      /// Zhir-Ikath: Klingen im Kiefer oder -1, Ladung der Sprungdrüsen (0 bis 1) oder -1.
      mutable BladesHeld: int
      mutable DartCharge: float
      /// Mhor-Ghalath: Hitze des Schlunds (0 bis 1) oder -1, Sperre, ausgeruhte und jagende Junge.
      mutable MawHeat: float
      mutable MawLocked: bool
      mutable YoungReady: int
      mutable YoungOut: int
      /// Skir-Uzath: Abschnitt des Stachels (SkirSystems.Ready ..) oder -1, Abstand, Giftstand, Zug und Beute.
      mutable StingStage: int
      mutable StingRange: float
      mutable StingVenom: float
      mutable StingStrain: float
      mutable StingFeeds: bool
      /// Nesh-Arakath: Dornen im Ziel oder -1, Netze im Vorrat, Vorrat und Fortschritt des nächsten.
      mutable ThornsSet: int
      mutable NetsReady: int
      mutable NetsMax: int
      mutable NetGrowth: float
      /// Vrak-Ghulath: wie weit der Rüssel bereit ist (0 bis 1, darunter kein Rüssel), was er tut
      /// und wie weit die Kapsel schon heraus ist.
      mutable SuckerReady: float
      mutable SuckerStage: int
      mutable SuckerPull: float
      /// Was das Harz um die Kapseln auf dem Rücken noch aushält, je Platz 0 bis 1.
      PodShares: float[]
      /// Ein leeres Schiff liegt in Reichweite des Fadens.
      mutable HuskNear: bool
      /// Ab diesem Anteil der Hülle ist das Ziel mürbe, -1 ohne Rüssel oder Ziel.
      mutable RipeShare: float
      mutable Ripe: bool
      mutable PreyCrewed: bool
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
      /// Der ferne Ort unter dem Visier (Index in `Markers`, -1 keiner) und sein Abstand im Quadrat.
      mutable AimMarker: int
      mutable AimScore: float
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
