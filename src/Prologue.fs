namespace SpaceEngine

// =====================================================================================
//  Prologue.fs  -  Spielbarer Prolog „NULL-SIGNATUR“ (v1, In-Engine + Two-Reel Hook)
//
//  Ablauf (siehe STORY_INTRO_2601AE.md):
//    Opening       (16 s) : FTA-Verband um die Osmium, Spectre-Abtauch-Ping, AETHER-Hinterhalt
//    Battle        (max.) : Spielbare Wraith-Schlacht ohne Game Over und ohne Tarn-Taste
//    EmergencyJump (~19 s): Protokoll [SCHLEIER-0], autonomer torloser Sprung
//    GuetselEject  (~18 s): Außenrand Gütsel, Stack-Versiegelung, Kapsel-Auswurf, Implosion
//    SalvagePickup (~63 s): Doppelpuls-Notbake, Bergung durch „Kalte Ader“, Titel
//    Done                 : Übergabe an die Basis-Schiffswahl (StartHangar)
//
//  Reine Simulation (create/step/skip/skipOpening/obsidianCapsuleMesh) läuft ohne DOM/WebGL
//  und ist in tests/prologue.test.mjs direkt überprüfbar.
// =====================================================================================

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

type ProloguePhase =
    | Opening
    | Battle
    | EmergencyJump
    | GuetselEject
    | SalvagePickup
    | Done

type RadioCueDef =
    { Id: string
      Speaker: string
      Channel: string
      Faction: int
      Pan: float
      Clean: bool
      Text: string
      Duration: float }

type ActiveRadioCue =
    { Cue: RadioCueDef
      mutable Remaining: float }

type PrologueAudioCue =
    | BurstPing
    | WraithLaser of pos: Vec3
    | EnemyLaser of pos: Vec3
    | AllyLaser of pos: Vec3
    | ShieldHit of pos: Vec3 * isPlayer: bool
    | HullHit of pos: Vec3 * isPlayer: bool
    | ShieldBreak
    | EnemyExplode of pos: Vec3 * large: bool
    | CapitalExplode of pos: Vec3
    | PhaseJumpCharge
    | PhaseJumpSnap
    | StackGlitch
    | CapsuleEject
    | WraithImplode
    | BeaconDoublePulse
    | TugClamp
    | RadioCue of cue: RadioCueDef
    | ArcDischarge of targets: int
    | FtaIntercept of pos: Vec3
    | HullScrape of pos: Vec3
    | NiobLaunch
    | NiobImpact
    | StackMemory

type PrologueMusicMix =
    { Calm: float
      Combat: float
      Aether: float
      CombatRate: float
      FilterHz: float }

type PrologueInput =
    { Pitch: float
      Yaw: float
      Roll: float
      Throttle: float
      ThrottleDelta: float
      StrafeX: float
      StrafeY: float
      Drift: bool
      Brake: bool
      Boost: bool
      Fire: bool
      LaunchTorpedo: bool
      CycleTarget: bool
      TargetAttacker: bool
      TargetNearest: bool }

[<AttachMembers>]
type WraithCraft =
    { mutable Position: Vec3
      mutable PrevPosition: Vec3
      mutable Velocity: Vec3
      mutable Rotation: Quat
      mutable PrevRotation: Quat
      mutable PitchRate: float
      mutable YawRate: float
      mutable RollRate: float
      mutable Throttle: float
      mutable Drift: bool
      mutable Boost: float
      mutable BoostReserve: float
      mutable BoostLocked: bool
      Shields: float[]
      mutable ShieldSector: int
      mutable ShieldFlash: float
      mutable Power: CombatCore.Priority
      MaxShield: float
      mutable Hull: float
      MaxHull: float
      mutable ShieldDelay: float
      mutable FireCooldown: float
      mutable FireTarget: int
      mutable BarrelToggle: int
      Arc: ArcLanceState
      mutable HitFlash: float
      mutable DamageFlash: float
      mutable Alive: bool }
    member w.Shield
        with get() = WraithShield.total w.Shields
        and set amount = WraithShield.setTotal w.Shields amount

type AllyKind =
    | AllyOsmium = 0
    | AllyWolfram = 1
    | AllyIridium = 2
    | AllyRhodium = 3
    | AllyBeryllium = 4
    | AllyNiob = 5

type AllyShip =
    { Kind: AllyKind
      Callsign: string
      mutable Position: Vec3
      mutable Rotation: Quat
      mutable Hull: float
      MaxHull: float
      mutable FireCooldown: float
      mutable OrbitPhase: float
      mutable HitFlash: float
      mutable Alive: bool }

type AetherKind =
    | KindMargay = 0
    | KindOcelot = 1
    | KindCaracal = 2
    | KindServal = 3
    | KindGepard = 4
    | KindPanther = 5
    | KindSmilodon = 6

/// Aufgabe im AETHER-Verband. Die Rumpfklasse bleibt davon unabhängig.
type AetherRole =
    | Wing = 0      // Rotte im Anlauf
    | Line = 1      // Kanonenboot in der Feuerlinie
    | Escort = 2    // richtet sich am Kreuzer aus
    | Hunter = 3    // Sonderposten-Rotte auf die Wraith
    | Pursuer = 4   // Claires Verfolger
    | Capital = 5
    | Ace = 6       // VOLLZUG-01: Einzelmaschine im Zweikampf mit der Wraith

/// Eine Rotte folgt einem gedachten Führungspunkt: Anlauf, Abdrehen, Sammeln.
type AetherFlight =
    { Id: int
      Kind: AetherKind
      Hunt: bool
      Side: float
      mutable Speed: float
      mutable Leg: int
      mutable LegTime: float
      mutable Position: Vec3
      mutable Heading: Vec3
      mutable Waypoint: Vec3
      mutable Pass: Vec3
      mutable Volley: float
      mutable Fire: bool
      mutable OnWraith: bool
      /// Der Anlauf gilt Claires Flügel, nicht dem Verband.
      mutable OnWing: bool
      mutable Held: bool
      mutable Seen: int }

/// Rumpf in Scheiben entlang der Längsachse, aus dem Modell gemessen.
type HullProfile =
    { ZMin: float
      ZMax: float
      Step: float
      HalfX: float[]
      YLo: float[]
      YHi: float[]
      Reach: float }

/// Die Reihenfolge entspricht den Montagepunkten in capitalSystems.
[<RequireQualifiedAccess>]
type CapitalPart = Beam = 0 | Guns = 1 | Sensors = 2 | Drive = 3 | Shield = 4

type CapitalSystem =
    { Part: CapitalPart
      Label: string
      Mount: Vec3
      Radius: float
      MaxIntegrity: float
      mutable Integrity: float
      mutable Repair: float }

type PrologueEnemy =
    { Kind: AetherKind
      Role: AetherRole
      mutable Objective: string
      mutable WraithVolleyUntil: float
      Flight: int
      Slot: int
      Station: Vec3
      Damage: float
      MainBattery: BeamState option
      BeamMount: (Vec3 * BeamState) option
      Systems: CapitalSystem[]
      Name: string
      mutable Position: Vec3
      mutable Velocity: Vec3
      mutable BreakAt: float
      mutable BreakAxis: Vec3
      mutable Rotation: Quat
      mutable Hull: float
      MaxHull: float
      Radius: float
      Speed: float
      mutable FireCooldown: float
      mutable OrbitPhase: float
      OrbitRadius: float
      OrbitHeight: float
      mutable HitFlash: float
      mutable Alive: bool
      IsCapital: bool }

type PrologueBolt =
    { mutable Alive: bool
      Team: int // 0=Wraith, 1=FTA, 2=AETHER
      Heavy: bool
      mutable Position: Vec3
      mutable PrevPosition: Vec3
      Velocity: Vec3
      mutable Life: float
      Damage: float }

type PrologueBlast =
    { mutable Alive: bool
      Position: Vec3
      mutable Age: float
      Duration: float
      MaxScale: float
      Kind: int } // 0=fire, 1=cyan shock/implosion, 2=shield flash, 3=Mündungsblitz, 4=Einschlag, 5=Torpedo

/// Schwere Außenlasten der FTA. Die Wraith liefert die Zielbeleuchtung.
type NiobSupport =
    { mutable Remaining: int
      mutable LockTarget: int
      mutable LockTime: float
      mutable InFlight: int
      mutable Position: Vec3
      mutable Velocity: Vec3
      mutable Life: float }

type PrologueState =
    { mutable Phase: ProloguePhase
      mutable PhaseTime: float
      mutable BattleTime: float
      mutable TotalTime: float
      mutable Wave: int
      mutable Kills: int
      mutable ShotsFired: int
      mutable EarlyDeath: bool
      mutable Skipped: bool
      mutable MultiLock: bool
      mutable SigPingTimer: float
      mutable BeaconTimer: float
      mutable BeaconPulseIndex: int
      mutable GlitchTimer: float
      mutable HitMarkerTimer: float
      mutable KillFlashTimer: float
      mutable Shake: float
      mutable BattleCameraSnapped: bool
      mutable LookBack: bool
      mutable PendingInput: PrologueInput
      mutable ShowHelp: bool
      mutable PursuerIdx: int
      mutable OfferPursuer: bool
      mutable ClaireCovered: bool
      mutable ClaireVelocity: Vec3
      mutable ClaireIntent: PilotPersonality.Kind
      mutable ClaireReviewAt: float
      mutable ClaireCall: string
      mutable ClaireCallUntil: float
      mutable WingHeading: Vec3
      mutable CoverTarget: int
      mutable BreakUntil: float
      mutable InterceptAt: float
      Support: NiobSupport
      mutable Returning: bool
      mutable LastSmoke: float
      mutable VeilAlpha: float
      mutable VeilColor: int // 0=black, 1=cyan
      mutable TargetIdx: int
      mutable MatchTarget: int
      mutable Wave2Spawned: bool
      mutable Wave3Spawned: bool
      mutable EscalationStarted: bool
      mutable EscalationTime: float
      mutable EscalationAt: float
      mutable BreachHull: float
      mutable FinalHitApplied: bool
      mutable Marked: bool
      mutable MarkTimer: float
      mutable FireFree: bool
      mutable FireFreeAt: float
      /// Gefechtszeit, zu der die laufende Welle eintraf.
      mutable WaveAt: float
      /// Brenndauer der Panther-Batterien am Bug der Wolfram.
      mutable BowBurn: float
      /// Gefechtsmomente, die schon stattgefunden haben (Beat-Bits).
      mutable Beats: int
      mutable BatteryHits: int
      mutable VeilReady: float
      mutable VeilUntil: float
      mutable VeilSaves: int
      mutable CoverReady: float
      mutable ReserveReady: float
      mutable CoverFlash: float
      mutable CoverOrigin: Vec3
      mutable CoverImpact: Vec3
      mutable CoverSaves: int
      mutable HeavyKills: int
      /// Sekunden, um die schwere Abschüsse den Hüllenbruch verschieben (höchstens 20).
      mutable Relief: float
      mutable ReliefTimer: float
      mutable BumpAt: float
      mutable ReinforceAt: float
      mutable HunterAt: float
      mutable Runs: int
      mutable NextFlight: int
      /// Zweikampf mit VOLLZUG-01: 0 = steht aus, 1 = läuft, 2 = gewonnen, 3 = verloren, 4 = offen.
      mutable Duel: int
      mutable DuelAt: float
      mutable DuelNote: float
      mutable AceIdx: int
      /// 0 = Anlauf, 1 = Abdrehen, 2 = ins Heck setzen, 3 = im Heck, 4 = Ausweichen.
      mutable AceMode: int
      mutable AceTimer: float
      mutable AceJink: float
      mutable AceSighted: float
      mutable AceBurst: int
      mutable AceTailTime: float
      /// Überstandene Schadensschwellen von VOLLZUG-01 (0 bis 2).
      mutable AceStage: int
      /// Restzeit seines Notschilds nach einer Schwelle; läuft für die Anzeige ins Negative.
      mutable AceGuard: float
      /// Das Gefecht folgt direkt auf die Eröffnung: Kamera und Anzeige blenden ein.
      mutable FromFilm: bool
      /// Startplätze der ersten Welle. In der Eröffnung fliegt sie von weiter draußen an
      /// und steht bei der Übergabe wieder genau hier.
      mutable OpeningHome: Vec3[]
      mutable OpeningHomeRot: Quat[]
      mutable FinalVolley: bool
      Flights: ResizeArray<AetherFlight>
      mutable JumpChargeEmitted: bool
      mutable JumpSnapEmitted: bool
      mutable StackGlitchEmitted: bool
      mutable StackMemoryEmitted: bool
      mutable EjectEmitted: bool
      mutable ImplodeEmitted: bool
      mutable TugClampEmitted: bool
      mutable BurstPingEmitted: bool
      mutable WraithImploded: bool
      mutable SpectreAlpha: float
      mutable SpectrePos: Vec3
      mutable CapsulePos: Vec3
      mutable CapsuleRot: Quat
      mutable TugPos: Vec3
      mutable TugRot: Quat
      Wraith: WraithCraft
      Allies: AllyShip[]
      Enemies: ResizeArray<PrologueEnemy>
      Bolts: ResizeArray<PrologueBolt>
      Blasts: ResizeArray<PrologueBlast>
      Breakups: ResizeArray<ShipBreakup.Burst>
      TriggeredRadio: System.Collections.Generic.HashSet<string>
      RadioQueue: ResizeArray<RadioCueDef>
      mutable ActiveRadio: ActiveRadioCue option
      AudioCues: ResizeArray<PrologueAudioCue>
      mutable Seed: int }

[<RequireQualifiedAccess>]
module Prologue =

    [<Literal>]
    let OpeningDuration = 16.0
    [<Literal>]
    let EscalationStart = 225.0
    [<Literal>]
    let BeaconPeriod = 1.8

    [<Literal>]
    let CruiseSpeed = DuelFlight.WraithCruise
    [<Literal>]
    let BoostSpeed = DuelFlight.WraithBoost

    // Grundraten wie im Training. Der Kurvenflug skaliert Nick- und Gierrate.
    let private sperber = ShipCatalog.hulls |> Array.find (fun ship -> ship.Art = "sperber")
    let private MaxPitchRate = Ship.cutterPitch * sperber.Handling * sperber.Profile.Pitch
    let private MaxYawRate = Ship.cutterYaw * sperber.Handling * sperber.Profile.Yaw
    let private MaxRollRate = Ship.cutterRoll * sperber.Handling * sperber.Profile.Roll

    let private laser = CombatCore.wraithLaser
    let private silexLaser : CombatCore.LaserProfile =
        { Speed = 360.0; Life = 2.2; Damage = 8.0; Interval = 0.45 }
    [<Literal>]
    let MaxBolts = 220

    let private v x y z = Vec3(x, y, z)

    // Beim Geradeausflug über die 58 m hohe Observatoriumskuppel der Osmium.
    let private battleStart = v 0.0 78.0 40.0
    /// So lange fahren Kamera und Anzeige nach der Eröffnung ins Gefecht.
    let private battleEaseIn = 1.8

    // ---- Eröffnung: fünf Einstellungen in der Engine, mit den Abständen des Gefechts ----
    /// Schnitte: Verband, Abtauch-Ping, AETHER im Anflug, Verband unter Feuer, Start der Wraith.
    let OpeningPing = 4.2
    let OpeningAmbush = 7.0
    let OpeningImpact = 10.6
    let OpeningLaunch = 12.4
    /// Die Wraith hält getarnt hinter dem Verband. Mit dem letzten Schnitt fällt das Tarnfeld,
    /// dann zünden die Triebwerke; sie kommt mit Gefechtsfahrt (45 m/s) am Startpunkt an.
    let private decloakAt = 12.9
    let private decloakTime = 0.9
    let private launchAt = 13.3
    let private launchRun = 60.75
    /// Claire fliegt links hinter der Wraith.
    let private claireWing = v -108.0 24.0 82.0
    /// AETHER läuft mit Marschfahrt an und eröffnet das Feuer aus gut zwei Kilometern.
    let private approachSpeed = 128.0
    let private openFireAt = 7.2
    let private ceaseFireAt = 12.6
    let private openingBoltSpeed = 600.0
    /// So früh ist die Salve zu sehen, die bei der Übergabe schon unterwegs ist.
    let private salvoLead = 3.0
    /// Bis hier fliegt die erste Welle als ein Angriffsverband, danach fächert sie auf ihre Startplätze auf.
    let private fanOutAt = 10.6
    let private fanOutTime = 4.6
    /// Plätze im Angriffsverband, im Rahmen der Führungsrotte: rechts, oben, hinten.
    /// Zweite Jägerrotte rechts oben voraus, die Ocelots folgen links unten.
    let private strikeFlight = [| v 0.0 0.0 0.0; v 44.0 12.0 -20.0; v -28.0 -6.0 120.0 |]
    /// Im Anflug hält jede Rotte eine tiefer gestaffelte Formation als im Gefecht.
    let private strikeSlot = [| v 0.0 0.0 0.0; v -15.0 3.0 14.0; v 16.0 -4.0 21.0; v -31.0 7.0 34.0 |]
    /// Mit diesem Abstand übernimmt die Verfolgerkamera; danach fährt sie auf den Gefechtsabstand zurück.
    let private launchChase = Vec3(0.8, 4.2, 14.5)

    let emptyInput : PrologueInput =
        { Pitch = 0.0
          Yaw = 0.0
          Roll = 0.0
          Throttle = 0.0
          ThrottleDelta = 0.0
          StrafeX = 0.0
          StrafeY = 0.0
          Drift = false
          Brake = false
          Boost = false
          Fire = false
          LaunchTorpedo = false
          CycleTarget = false
          TargetAttacker = false
          TargetNearest = false }

    /// Dialog- und Funkzeilen aus STORY_INTRO_2601AE.md.
    // Laufzeit der MP3 plus 320–480 ms Funkpause, von prologue.test.mjs gegen die Dateien geprüft.
    let scriptLines : RadioCueDef[] =
        [| { Id = "prolog_00_banshee_online"; Speaker = "UNBEKANNT"; Channel = "SIGNAL OHNE KENNNUNG"; Faction = 0; Pan = 0.0; Clean = true; Duration = 2.69
             Text = "Banshee online." }
           { Id = "prolog_01_wraith_init"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · BORDINTERN"; Faction = 0; Pan = 0.0; Clean = true; Duration = 6.72
             Text = "Gefechtsmodus aktiv. Transponder unterdrückt. Waffensysteme bereit." }
           { Id = "prolog_02_osm_ambush"; Speaker = "FTA MERIAN (Reyes)"; Channel = "FTA ANALOG · ALARM"; Faction = 1; Pan = -0.15; Clean = false; Duration = 8.72
             Text = "Merian an gesamten Verband — AETHER-Kontakte aus dem toten Winkel! Wie zum Teufel haben die uns hier draußen geortet?! Alle Schiffe, sofort Gefechtsformation!" }
           { Id = "prolog_03_wolfram_flank"; Speaker = "FTA BOLLWERK (Brenner)"; Channel = "FTA ANALOG"; Faction = 1; Pan = -0.3; Clean = false; Duration = 5.92
             Text = "Bollwerk hat verstanden! Ich schieb den Brechkopf vor eure Steuerbordflanke — die müssen erst durch zehn Meter Stahl, bevor die an eure Kuppel kommen!" }
           { Id = "prolog_04_aether_tariff_open"; Speaker = "AETHER TARIFF-04"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = -0.35; Clean = true; Duration = 13.04
             Text = "Hier spricht AETHER Tariff Vier. Unregistrierte Schiffe — ihr dringt ohne Genehmigung in unseren Sperrkorridor ein. Schaltet sofort eure Triebwerke und Waffen ab. Jede Gegenwehr ist zwecklos und verlängert nur eure Abrechnung." }
           { Id = "prolog_05_aether_audit_open"; Speaker = "AETHER AUDIT-09"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.35; Clean = true; Duration = 12.00
             Text = "Erbärmlich — sie versuchen tatsächlich auszuweichen. Tariff Vier, spar dir die Beschlagnahme. Als schweren Schmuggel verbuchen und sofort räumen. Keine Überlebenden, keine Rückläufer." }
           { Id = "prolog_06_rhodium_swarms"; Speaker = "BORA"; Channel = "FTA ANALOG"; Faction = 1; Pan = 0.25; Clean = false; Duration = 6.72
             Text = "Hier Bora! Zwei Schwärme Abfangjäger stürzen von oben rein! Die kleben sich direkt an Silex — deckt ihre Flanke!" }
           { Id = "prolog_07_beryllium_wing"; Speaker = "SILEX (Claire)"; Channel = "FTA ANALOG · COCKPIT"; Faction = 1; Pan = 0.20; Clean = false; Duration = 7.86
             Text = "Hier Silex — Abfangjäger auf Achse zwei! Hey, Banshee — keine Ahnung, von welchem Dock du kommst, aber du fliegst sauber! Allez, bleib an meinem Flügel — allein fressen die uns!" }
           { Id = "prolog_07b_beryllium_banter"; Speaker = "SILEX (Claire)"; Channel = "FTA ANALOG · COCKPIT"; Faction = 1; Pan = 0.20; Clean = false; Duration = 8.40
             Text = "Haha — magnifique! Hast du gesehen, wie der zerplatzt ist?! Wenn wir hier lebend rauskommen, schuldest du mir ’nen echten Kaffee auf der Merian — kein Dock-Zeug!" }
           { Id = "prolog_08_niob_salvo"; Speaker = "HAGEL"; Channel = "FTA ANALOG · COCKPIT"; Faction = 1; Pan = -0.2; Clean = false; Duration = 5.84
             Text = "Hier Hagel, Außenlasten sind raus! Aber das ist kein normaler Zollstreifen — seit wann schicken die für Schmuggelware ganze Jägerstaffeln?!" }
           { Id = "prolog_09_iridium_hit"; Speaker = "FTA KRANICH"; Channel = "FTA ANALOG · WARNTON"; Faction = 1; Pan = 0.3; Clean = false; Duration = 7.92
             Text = "Kranich unter schwerem Beschuss! Backbord-Tank hat ’nen Volltreffer — wir verlieren Schub! Wenn uns keiner diese Bomber vom Hals hält, gehen wir hoch!" }
           { Id = "prolog_10_osm_shields"; Speaker = "FTA MERIAN (Reyes)"; Channel = "FTA ANALOG · STÖRUNG"; Faction = 1; Pan = -0.1; Clean = false; Duration = 7.12
             Text = "Kranich, sofort abdrehen hinter die Bollwerk! Unsere Schilde fallen unter fünfzig — die legen jedes Langstreckenband mit Störträgern zu!" }
           { Id = "prolog_11_aether_tariff_id"; Speaker = "AETHER TARIFF-04"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = -0.35; Clean = true; Duration = 13.60
             Text = "Der Schlepper ist bereits am Ende — kaum mehr als fliegender Schrott. Aber Audit Neun: Dieser schwarze Jäger trägt überhaupt keine Kennung. Weder FTA noch Gilde. Wer erlaubt sich hier draußen ohne Nummer zu fliegen?" }
           { Id = "prolog_12_aether_audit_writeoff"; Speaker = "AETHER AUDIT-09"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.35; Clean = true; Duration = 9.44
             Text = "Unbedeutend. Ein Schiff ohne Kennung wird nicht registriert — es wird sofort entfernt. Vollzug Eins — jage diesen Sonderposten und räume den Korridor. Sofort." }
           { Id = "prolog_12b_beryllium_hit"; Speaker = "SILEX (Claire)"; Channel = "FTA ANALOG · ALARM"; Faction = 1; Pan = 0.20; Clean = false; Duration = 6.40
             Text = "Merde! Steuerbord-Triebwerk brennt! Meine Schilde sind weg, ich krieg die nicht mehr aus dem Nacken — verdammt, das sind zu viele! Ich halt die Linie… bleib bei der Merian, hörst du?!" }
           { Id = "prolog_12c_bora_malfunction"; Speaker = "BORA"; Channel = "FTA ANALOG · STÖRUNG"; Faction = 1; Pan = 0.25; Clean = false; Duration = 10.00
             Text = "Warnung — meine Feuerleitung ist tot! Die Sensoren spielen komplett verrückt, ich seh nur noch Störrauschen! Merian, wir halten das nicht durch — wir müssen abbrechen und hier raus!" }
           { Id = "prolog_13_wraith_shields"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · BORDINTERN"; Faction = 0; Pan = 0.0; Clean = true; Duration = 6.24
             Text = "Schildintegrität kritisch. Feindliche Feuerleitung priorisiert diese Einheit." }
           { Id = "prolog_14_wolfram_capitals"; Speaker = "FTA BOLLWERK (Brenner)"; Channel = "FTA ANALOG"; Faction = 1; Pan = -0.25; Clean = false; Duration = 6.32
             Text = "Verdammt nochmal — AETHER-Kreuzer direkt voraus! Das ist ’ne ganze Sperrflotte! Alle Jäger, raus aus der Hauptachse!" }
           { Id = "prolog_15_aether_smilodon"; Speaker = "AETHER TILGUNG"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.0; Clean = true; Duration = 14.72
             Text = "Hier Sperrkreuzer AETHER Tilgung. Eure Zeit ist abgelaufen. Ihr seid umstellt, eure Schilde sind bedeutungslos und eure Existenz wird in diesem Augenblick beendet. Hauptbatterien auf die Merian — Feuer frei." }
           { Id = "prolog_16_niob_wolfram_burning"; Speaker = "HAGEL"; Channel = "FTA ANALOG"; Faction = 1; Pan = 0.2; Clean = false; Duration = 4.40
             Text = "Bollwerk brennt! Der halbe Bug ist weg — oh Gott, die schneiden einfach durch uns durch!" }
           { Id = "prolog_16a_bollwerk_flee"; Speaker = "FTA BOLLWERK (Brenner)"; Channel = "FTA ANALOG · NOTFALL"; Faction = 1; Pan = -0.25; Clean = false; Duration = 9.04
             Text = "Kühlkreislauf drei geplatzt — Reaktor geht durch! Verdammt, die Ruder reagieren nicht mehr, meine Sprungberechnung hängt fest! Reyes — rettet die Merian, verschwindet verdammt noch mal ohne mich!" }
           { Id = "prolog_16b_beryllium_trapped"; Speaker = "SILEX (Claire)"; Channel = "FTA ANALOG · NOTRUF"; Faction = 1; Pan = 0.20; Clean = false; Duration = 9.04
             Text = "Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! Ich komm hier nicht mehr raus… Mon dieu, mein Schub ist tot! Banshee — dreh ab, ich zieh die Staffel auf mich…" }
           { Id = "prolog_16c_kranich_surrender"; Speaker = "FTA KRANICH"; Channel = "FTA ANALOG · NOTRUF"; Faction = 1; Pan = 0.30; Clean = false; Duration = 11.20
             Text = "AETHER, hört auf — wir ergeben uns! Unsere Schilde sind unten, wir fahren alle Waffen runter! Nehmt die Fracht, nehmt alles — lasst nur die Leute leben!" }
           { Id = "prolog_16d_aether_reject"; Speaker = "AETHER TILGUNG"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.0; Clean = true; Duration = 11.92
             Text = "Kapitulation abgelehnt. Ihr stellt keine Bedingungen. Eure Schiffe gehören dem Schrott, eure Fracht ist wertlos und euer Flehen ist irrelevant. Die Räumung wird ohne Ausnahme vollzogen." }
           { Id = "prolog_16e_hagel_panic"; Speaker = "HAGEL"; Channel = "FTA ANALOG · ALARM"; Faction = 1; Pan = -0.20; Clean = false; Duration = 5.84
             Text = "Die lassen niemanden raus! Mein Antrieb überhitzt — Notausstieg klemmt! Alle fliehen, sofort auseinanderbrechen — die vernichten uns alle!" }
           { Id = "prolog_17_osm_breach"; Speaker = "FTA MERIAN (Reyes)"; Channel = "FTA ANALOG · ABRISS"; Faction = 1; Pan = -0.15; Clean = false; Duration = 6.32
             Text = "Hüllenbruch am Laborring! Die Kisten — versiegelt die Datenkerne, das darf nicht in deren Beschlagnahme— [Rauschen]" }
           { Id = "prolog_18_beryllium_lost"; Speaker = "SILEX (Claire)"; Channel = "FTA ANALOG · ABRISS"; Faction = 1; Pan = 0.20; Clean = false; Duration = 6.48
             Text = "Merian ist weg! Alles was noch fliegt — raus hier! Banshee, bitte — lauf! Hinter dir, die schalten alle auf dich— [Signal abgerissen]" }
           { Id = "prolog_19_wraith_multilock"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · BORDINTERN"; Faction = 0; Pan = 0.0; Clean = true; Duration = 4.48
             Text = "Mehrfach-Aufschaltung. Ausweichwahrscheinlichkeit: null." }
           { Id = "prolog_20_wraith_schleier"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 7.04
             Text = "Hüllenintegrität kritisch. Pilotensteuerung gesperrt. Protokoll Schleier-Null aktiviert." }
           { Id = "prolog_21_wraith_jump"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 6.00
             Text = "Autonome Evakuierung. Torloses Sprungfeld aufgebaut. Sprung." }
           { Id = "prolog_22_wraith_seal"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 10.64
             Text = "Randsektor erreicht. Niedrige Registerdichte bestätigt. Kortikal-Stack wird versiegelt — Einsatz- und Herkunftsdaten gesperrt." }
           { Id = "prolog_23_wraith_destruct"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 5.04
             Text = "Kapsel-Auswurf abgeschlossen. Spurenvernichtung eingeleitet." }
           { Id = "prolog_24_ader_hail"; Speaker = "SCHÜRFER „KALTE ADER“"; Channel = "GÜTSEL UKW · AUSSENRAND"; Faction = 3; Pan = -0.18; Clean = false; Duration = 13.76
             Text = "Kalte Ader an Kestrel Dispo… kommst du durch? Ich bin ganz draußen am äußeren Rand, noch hinter Zeche Null. Hier treibt ’ne Rettungskapsel im toten Gestein." }
           { Id = "prolog_25_voss_check"; Speaker = "KESTREL DISPO (Voss)"; Channel = "KESTREL ANALOGBAND"; Faction = 3; Pan = 0.2; Clean = false; Duration = 5.04
             Text = "Voss hier. Schon wieder ein Wrack? Oder läuft da ’ne Schleife?" }
           { Id = "prolog_26_ader_anomaly"; Speaker = "SCHÜRFER „KALTE ADER“"; Channel = "GÜTSEL UKW · AUSSENRAND"; Faction = 3; Pan = -0.18; Clean = false; Duration = 14.16
             Text = "Nee, das isses ja — weit und breit kein Wrack, nicht mal ’n Splitter. Keine Kennung auf dem Blech, kein Puffer-Loop auf dem Band. Nur ’n ganz nackter Vitalpuls im Doppeltakt." }
           { Id = "prolog_27_ader_clamp"; Speaker = "SCHÜRFER „KALTE ADER“"; Channel = "GÜTSEL UKW · AUSSENRAND"; Faction = 3; Pan = -0.15; Clean = false; Duration = 7.68
             Text = "Ich hab sie in der Zange. Anzeige sagt, da atmet noch wer drin… aber frag mich nicht, wo die Kiste hergefallen ist." }
           { Id = "prolog_28_voss_dock"; Speaker = "KESTREL DISPO (Voss)"; Channel = "KESTREL ANALOGBAND"; Faction = 3; Pan = 0.2; Clean = false; Duration = 8.16
             Text = "Gut. Zieh sie rein, Dock zwei bleibt für dich offen. Und halt den Kanal klein — AETHER dreht heute wieder Runden am Tor." } |]

    // Alle vier Banshee-Zeilen sind vertont und freigegeben.
    let awaitingVoice (_id: string) = false

    let private findLine id =
        scriptLines |> Array.find (fun l -> l.Id = id)

    // Bildwechsel folgen den Aufnahmen. Die Filme liegen als zwei zusammenhängende
    // Achtsekünder vor, längere Dialoge bekommen zusätzliche Kamerafahrten.
    let private duration id = (findLine id).Duration
    let private warningAt = duration "prolog_17_osm_breach"
    let private lockAt = warningAt + duration "prolog_18_beryllium_lost"
    let EscalationFinalHit = EscalationStart + lockAt + duration "prolog_19_wraith_multilock" + 0.6
    let private jumpOrder = duration "prolog_20_wraith_schleier"
    let private silentAt = jumpOrder + duration "prolog_21_wraith_jump"
    let private snapAt = silentAt + 0.6
    // Takt des Films prolog-02b (16 s): Cockpit ab 0 s, Außenansicht ab 3,5 s, Phasenriss
    // bei 7,4 s, Ankunft ab 8 s, Kapselauswurf bei 11,25 s, Implosion bei 14,6 s.
    // Die Spielszenen folgen demselben Takt, damit Film und Engine dasselbe zeigen.
    let private reelSnap = 7.4
    let private reelEject = 11.25
    let private reelImplode = 14.6
    /// Der Film setzt so ein, dass sein Phasenriss auf den Sprung fällt.
    let private jumpReelAt = snapAt - reelSnap
    let EmergencyJumpDuration = snapAt + (8.0 - reelSnap)
    let private ejectAt = duration "prolog_22_wraith_seal"
    /// Ankunft im Film, danach hält die Engine die Szene bis kurz vor dem Auswurf.
    let private arrivalEnd = 3.0
    let private ejectReelAt = ejectAt - (reelEject - 11.0)
    let private implodeAt = ejectAt + (reelImplode - reelEject)
    let GuetselEjectDuration = ejectAt + 5.8
    let private clampAt =
        1.5 + duration "prolog_24_ader_hail" + duration "prolog_25_voss_check" + duration "prolog_26_ader_anomaly"
    let private titleAt = clampAt + duration "prolog_27_ader_clamp" + duration "prolog_28_voss_dock" + 0.5
    /// Der Bergungsfilm (16 s) zeigt den Greiferschlag bei 12,5 s.
    let private salvageReelAt = clampAt - 12.5
    /// Suchposition des Schürfers und der Punkt über der Kapsel, an dem er anhält.
    let private tugFar = v -160.0 150.0 -520.0
    let private tugHold = v 0.0 46.0 -70.0
    let SalvagePickupDuration = titleAt + 5.0

    let jumpSilence (s: PrologueState) =
        s.Phase = EmergencyJump && s.PhaseTime >= silentAt && s.PhaseTime < snapAt

    let private queueRadio (s: PrologueState) id =
        if s.TriggeredRadio.Add(id) then
            let cue = findLine id
            s.RadioQueue.Add(cue)

    let private forceRadio (s: PrologueState) id =
        if s.TriggeredRadio.Add(id) then
            let cue = findLine id
            s.RadioQueue.Clear()
            s.ActiveRadio <- Some { Cue = cue; Remaining = cue.Duration }
            s.AudioCues.Add(RadioCue cue)

    let private nextRand (s: PrologueState) =
        let x = s.Seed * 1103515245 + 12345
        s.Seed <- x &&& 0x7fffffff
        float (s.Seed % 10000) / 10000.0

    let private clamp (lo: float) (hi: float) (x: float) =
        if x < lo then lo elif x > hi then hi else x

    let private smooth (x: float) =
        let u = clamp 0.0 1.0 x
        u * u * (3.0 - 2.0 * u)

    /// Doppelpuls-Funkfeuer: alle 1,8 s zwei kurze 0,12-s-Pulse im Abstand von 0,22 s.
    let beaconActive (t: float) =
        let m = (if t < 0.0 then 0.0 else t) % BeaconPeriod
        (m >= 0.0 && m < 0.12) || (m >= 0.34 && m < 0.46)

    /// 6-stufige Musik-Eskalation für den Prolog (rein/testbar).
    let musicMix (s: PrologueState) : PrologueMusicMix =
        match s.Phase with
        | Opening ->
            if s.PhaseTime < 8.0 then
                { Calm = 0.16; Combat = 0.0; Aether = 0.0; CombatRate = 1.0; FilterHz = 720.0 }
            else
                let t = clamp 0.0 1.0 ((s.PhaseTime - 8.0) / 7.0)
                { Calm = 0.16 * (1.0 - t)
                  Combat = 0.34 * t
                  Aether = 0.0
                  CombatRate = 1.0
                  FilterHz = 720.0 + 17280.0 * t }
        | Battle ->
            if s.EscalationStarted then
                // Der letzte Orchesterschlag gehört der Osmium. Claire spricht in die Stille.
                let fade = clamp 0.0 1.0 ((warningAt - 1.0 - s.EscalationTime) / 3.2)
                { Calm = 0.0; Combat = 0.26 * fade; Aether = 0.54 * fade; CombatRate = 1.09; FilterHz = 18000.0 }
            elif s.Wave >= 3 then
                { Calm = 0.0; Combat = 0.22; Aether = 0.46; CombatRate = 1.06; FilterHz = 18000.0 }
            elif s.Wave = 2 then
                { Calm = 0.0; Combat = 0.40; Aether = 0.18; CombatRate = 1.03; FilterHz = 18000.0 }
            else
                { Calm = 0.0; Combat = 0.36; Aether = 0.0; CombatRate = 1.00; FilterHz = 18000.0 }
        | EmergencyJump
        | GuetselEject ->
            // Harter Vakuum-Schnitt bei SCHLEIER-0
            { Calm = 0.0; Combat = 0.0; Aether = 0.0; CombatRate = 1.0; FilterHz = 18000.0 }
        | SalvagePickup ->
            if s.PhaseTime < 6.5 then
                { Calm = 0.0; Combat = 0.0; Aether = 0.0; CombatRate = 1.0; FilterHz = 18000.0 }
            else
                let t = clamp 0.0 1.0 ((s.PhaseTime - 6.5) / 6.0)
                let dockCall = clampAt + duration "prolog_27_ader_clamp"
                let fade = clamp 0.0 1.0 ((dockCall - s.PhaseTime - 0.6) / 3.0)
                { Calm = 0.24 * t * fade; Combat = 0.0; Aether = 0.0; CombatRate = 1.0; FilterHz = 18000.0 }
        | Done ->
            { Calm = 0.0; Combat = 0.0; Aether = 0.0; CombatRate = 1.0; FilterHz = 18000.0 }

    // ---- Rumpfprofile -----------------------------------------------------------------
    // Jedes große Schiff wird entlang der Längsachse in Scheiben gemessen. Daran prallt
    // die Wraith ab, daran enden Bolzen, und kleine Maschinen werden hinausgeschoben.
    [<Literal>]
    let private HullSlices = 24

    let private buildProfile (mesh: MeshData) : HullProfile =
        let data = mesh.Vertices
        let idx = mesh.Indices
        let coord (vertex: int) (axis: int) = float data.[vertex * 10 + axis]
        let mutable zMin = infinity
        let mutable zMax = -infinity
        let mutable reach = 0.0
        for i in 0 .. data.length / 10 - 1 do
            let x, y, z = coord i 0, coord i 1, coord i 2
            if z < zMin then zMin <- z
            if z > zMax then zMax <- z
            reach <- max reach (sqrt (x * x + y * y + z * z))
        let step = (zMax - zMin) / float HullSlices
        let halfX = Array.create HullSlices -infinity
        let yLo = Array.create HullSlices infinity
        let yHi = Array.create HullSlices -infinity
        let mark (x: float) (y: float) (z: float) =
            let k = max 0 (min (HullSlices - 1) (int ((z - zMin) / step)))
            if abs x > halfX.[k] then halfX.[k] <- abs x
            if y < yLo.[k] then yLo.[k] <- y
            if y > yHi.[k] then yHi.[k] <- y
        // Kanten abtasten: Die Außenhaut spannt sich zwischen den Spanten.
        for t in 0 .. idx.length / 3 - 1 do
            for edge in 0 .. 2 do
                let a = int idx.[t * 3 + edge]
                let b = int idx.[t * 3 + (edge + 1) % 3]
                for n in 0 .. 6 do
                    let f = float n / 6.0
                    mark (coord a 0 + (coord b 0 - coord a 0) * f)
                         (coord a 1 + (coord b 1 - coord a 1) * f)
                         (coord a 2 + (coord b 2 - coord a 2) * f)
        { ZMin = zMin; ZMax = zMax; Step = step; HalfX = halfX; YLo = yLo; YHi = yHi; Reach = reach }

    // Osmium, Wolfram, Iridium, Rhodium in der Reihenfolge von AllyKind.
    let private allyHulls =
        [| lazy (buildProfile (FtaMeshes.osmium ()))
           lazy (buildProfile (FtaMeshes.wolfram ()))
           lazy (buildProfile (FtaMeshes.iridium ()))
           lazy (buildProfile (FtaMeshes.rhodium ())) |]

    // Serval, Gepard, Panther, Smilodon. Jäger und Drohnen bleiben Kugeln.
    let private enemyHulls =
        [| lazy (buildProfile (AetherFleetMeshes.serval ()))
           lazy (buildProfile (AetherFleetMeshes.gepard ()))
           lazy (buildProfile (AetherFleetMeshes.panther ()))
           lazy (buildProfile (AetherFleetMeshes.smilodon ())) |]

    let private enemyHull (kind: AetherKind) =
        let i = int kind - int AetherKind.KindServal
        if i >= 0 then ValueSome (enemyHulls.[i].Force()) else ValueNone

    let private toLocal (pos: Vec3) (rot: Quat) (point: Vec3) =
        Quat.rotateVec3 (Quat.conjugate rot) (point - pos)

    let private sliceHolds (h: HullProfile) (k: int) (x: float) (y: float) (r: float) =
        k >= 0 && k < HullSlices && abs x < h.HalfX.[k] + r && y > h.YLo.[k] - r && y < h.YHi.[k] + r

    let private sliceOf (h: HullProfile) (z: float) =
        max 0 (min (HullSlices - 1) (int (floor ((z - h.ZMin) / h.Step))))

    // Ein Körper mit Radius r berührt jede Scheibe, die er in Längsrichtung erreicht.
    let insideHull (h: HullProfile) (pos: Vec3) (rot: Quat) (point: Vec3) (r: float) =
        if Vec3.distanceSq pos point > (h.Reach + r) * (h.Reach + r) then false
        else
            let p = toLocal pos rot point
            if p.Z <= h.ZMin - r || p.Z >= h.ZMax + r then false
            else
                let mutable held = false
                for k in sliceOf h (p.Z - r) .. sliceOf h (p.Z + r) do
                    if sliceHolds h k p.X p.Y r then held <- true
                held

    /// Eindringtiefe und Flächennormale in Weltkoordinaten. Tiefe 0 heißt: frei.
    let hullContact (h: HullProfile) (pos: Vec3) (rot: Quat) (point: Vec3) (r: float) : struct (float * Vec3) =
        if Vec3.distanceSq pos point > (h.Reach + r) * (h.Reach + r) then struct (0.0, Vec3.zero)
        else
            let p = toLocal pos rot point
            if p.Z <= h.ZMin - r || p.Z >= h.ZMax + r then struct (0.0, Vec3.zero)
            else
                // Kürzester Weg hinaus: seitlich, oben, unten, oder über eine Stirnfläche.
                let mutable first = -1
                let mutable last = -1
                let mutable side = 0.0
                let mutable top = 0.0
                let mutable bottom = 0.0
                for k in sliceOf h (p.Z - r) .. sliceOf h (p.Z + r) do
                    if sliceHolds h k p.X p.Y r then
                        if first < 0 then first <- k
                        last <- k
                        side <- max side (h.HalfX.[k] + r - abs p.X)
                        top <- max top (h.YHi.[k] + r - p.Y)
                        bottom <- max bottom (p.Y - (h.YLo.[k] - r))
                if first < 0 then struct (0.0, Vec3.zero)
                else
                    // Bug, Heck und jede Stufe zu einer flacheren Nachbarscheibe.
                    while sliceHolds h (first - 1) p.X p.Y r do first <- first - 1
                    while sliceHolds h (last + 1) p.X p.Y r do last <- last + 1
                    let mutable depth = side
                    let mutable normal = Vec3((if p.X < 0.0 then -1.0 else 1.0), 0.0, 0.0)
                    if top < depth then
                        depth <- top
                        normal <- Vec3.unitY
                    if bottom < depth then
                        depth <- bottom
                        normal <- Vec3(0.0, -1.0, 0.0)
                    let front = p.Z - (h.ZMin + float first * h.Step - r)
                    if front < depth then
                        depth <- front
                        normal <- Vec3(0.0, 0.0, -1.0)
                    let back = h.ZMin + float (last + 1) * h.Step + r - p.Z
                    if back < depth then
                        depth <- back
                        normal <- Vec3.unitZ
                    struct (max 0.0 depth, Quat.rotateVec3 rot normal)

    let allyHull (kind: AllyKind) = allyHulls.[int kind].Force()

    // ---- Aufstellung ------------------------------------------------------------------
    // AETHER greift entlang -Z an. Entfernungen zählen vom Flaggschiff aus.
    let private fleetCenter = v 0.0 0.0 -260.0
    [<Literal>]
    let SecondLine = 820.0
    [<Literal>]
    let GunLine = 1500.0
    [<Literal>]
    let CapitalLine = 2000.0
    /// Über diese Hüllenreserve hinaus drückt nur der geskriptete Bruch.
    [<Literal>]
    let private FlagshipFloor = 205.0

    // Gefechtsmomente in PrologueState.Beats. Jeder folgt seiner Funkzeile oder löst
    // sie aus, und jeder findet genau einmal statt.
    let BeatFlank = 1           // Wolfram schiebt sich vor die Steuerbordflanke
    let BeatDive = 2            // zwei Schwärme stürzen auf Claires Flügel
    let BeatSalvo = 4           // Niob wirft die Außenlasten
    let BeatTankHit = 8         // Drohnen treffen den Backbordtank der Iridium
    let BeatTurnAway = 16       // Iridium dreht hinter die Wolfram ab
    let BeatTugDown = 32        // Iridium treibt kampfunfähig
    let BeatClaireHit = 64      // Claires Triebwerk brennt
    let BeatBowCut = 128        // die Panther schneiden den Bug der Wolfram ab
    let BeatClaireTrapped = 256 // Claire treibt ohne Schub

    let private staged (s: PrologueState) (beat: int) = s.Beats &&& beat <> 0
    let private stage (s: PrologueState) (beat: int) = s.Beats <- s.Beats ||| beat

    // Die Hauptbatterie reicht über das ganze Gefechtsfeld. Die Abwehrstrahlen
    // der Türme bleiben bei Beam.aether.
    let private battery =
        { Beam.aether with FullRange = 2300.0; Range = 2900.0; HeatPerSec = 16.0; LockoutTime = 3.5 }

    // Abwehr und Hauptstrahl teilen sich die obere Optik. Der Generator sitzt
    // unter dem Kiel. Die Punkte liegen auf der Außenhaut der Rumpfscheiben.
    let private capitalSystems kind optic =
        let mount part name points panther smilodon =
            let large = kind = AetherKind.KindSmilodon
            { Part = part; Label = name; Mount = if large then smilodon else panther
              Radius = if large then 13.0 else 9.0
              MaxIntegrity = points; Integrity = points; Repair = 0.0 }
        [| mount CapitalPart.Beam "STRAHLTURM" 60.0 optic optic
           mount CapitalPart.Guns "BORDGESCHÜTZ" 48.0 (v 0.0 19.0 -63.0) (v 43.0 33.0 -99.0)
           mount CapitalPart.Sensors "SENSOREN" 36.0 (v 0.0 41.0 53.0) (v 31.0 113.0 110.0)
           mount CapitalPart.Drive "ANTRIEB" 48.0 (v 15.0 0.0 153.0) (v 22.0 -3.0 316.0)
           mount CapitalPart.Shield "SCHILDGENERATOR" 60.0 (v 0.0 -29.0 33.0) (v 0.0 -47.0 173.0) |]

    let private disabled (e: PrologueEnemy) (part: CapitalPart) =
        e.IsCapital && e.Systems.[int part].Integrity <= 0.0

    let private systemPosition (e: PrologueEnemy) (part: CapitalSystem) =
        e.Position + Quat.rotateVec3 e.Rotation part.Mount

    let private createEnemy (kind: AetherKind) (role: AetherRole) (flight: int) (slot: int) (station: Vec3) (pos: Vec3) : PrologueEnemy =
        let name, hull, radius, speed, damage, isCap =
            match kind with
            | AetherKind.KindMargay -> "AETHER Margay", 60.0, 9.0, 128.0, 7.5, false
            | AetherKind.KindOcelot -> "AETHER Ocelot", 72.0, 10.0, 120.0, 9.0, false
            | AetherKind.KindCaracal -> "AETHER Caracal · Drohne", 32.0, 8.0, 135.0, 2.5, false
            | AetherKind.KindServal -> "AETHER Serval", 260.0, 24.0, 60.0, 12.0, false
            | AetherKind.KindGepard -> "AETHER Gepard", 420.0, 42.0, 60.0, 14.0, false
            | AetherKind.KindPanther -> (if station.X < 0.0 then "AETHER Storno" else "AETHER Regress"), 1200.0, 95.0, 55.0, 14.0, true
            | _ -> "AETHER Tilgung", 2400.0, 160.0, 55.0, 16.0, true
        // Drehbare Strahloptik auf dem obersten Geschützturm (AetherFleetMeshes).
        let mount =
            match kind with
            | AetherKind.KindServal -> Some (v 0.0 4.7 9.0)
            | AetherKind.KindGepard -> Some (v 0.0 6.5 -17.0)
            | AetherKind.KindPanther -> Some (v 0.0 30.0 -15.0)
            | AetherKind.KindSmilodon -> Some (v 0.0 53.0 -8.0)
            | _ -> None
        { Kind = kind
          Role = role
          Objective = "—"
          WraithVolleyUntil = 0.0
          Flight = flight
          Slot = slot
          Station = station
          Damage = damage
          MainBattery = if isCap then Some (Beam.create battery) else None
          BeamMount = mount |> Option.map (fun point -> point, Beam.create Beam.aether)
          Systems = if isCap then capitalSystems kind (Option.get mount) else Array.empty
          Name = (if role = AetherRole.Hunter then name + " · Sonderposten" else name)
          Position = pos
          Velocity = Vec3.zero
          BreakAt = -10.0
          BreakAxis = Vec3.zero
          Rotation = Quat.lookRotation (Vec3.normalize (fleetCenter - pos)) Vec3.unitY
          Hull = hull
          MaxHull = hull
          Radius = radius
          Speed = speed
          FireCooldown = 1.2 + 0.23 * float (slot % 5)
          OrbitPhase = float slot
          OrbitRadius = 0.0
          OrbitHeight = pos.Y
          HitFlash = 0.0
          Alive = true
          IsCapital = isCap }

    /// Platz in der Rotte, im Rahmen des Führungspunkts: rechts, oben, hinten.
    let formationOffset (kind: AetherKind) (slot: int) =
        if kind = AetherKind.KindCaracal then
            // Drohnenwand: drei breit, gestaffelt.
            v (float (slot % 3 - 1) * 15.0) (float (slot / 3) * 11.0) (float (slot / 3) * 9.0)
        else
            // Keil hinter dem Führer.
            let rank = float ((slot + 1) / 2)
            let side = if slot % 2 = 1 then -1.0 else 1.0
            v (side * 26.0 * rank) (2.5 * rank) (19.0 * rank)

    /// Versatz, mit dem eine Rotte am Ziel vorbeizieht. Er steht für den ganzen
    /// Anlauf fest, sonst kreist die Rotte um ihr Ziel, statt es zu passieren.
    /// mark: 0 = Verband, 1 = Wraith, 2 = Claires Flügel.
    let private passOffset (from: Vec3) (target: Vec3) (side: float) (mark: int) =
        let flat = Vec3(target.X - from.X, 0.0, target.Z - from.Z)
        let right = if Vec3.lengthSq flat > 1.0 then Vec3.cross (Vec3.normalize flat) Vec3.unitY else Vec3.unitX
        match mark with
        | 1 -> right * (side * 82.0) + Vec3.unitY * 32.0
        | 2 -> right * (side * 74.0) + Vec3.unitY * 34.0
        | _ -> right * (side * 170.0) + Vec3.unitY * 125.0

    let private spawnFlightAt (s: PrologueState) (kind: AetherKind) (count: int) (pos: Vec3) (aim: Vec3) (held: bool) (hunt: bool) =
        let id = s.NextFlight
        s.NextFlight <- id + 1
        let heading = Vec3.normalize (aim - pos)
        let speed =
            match kind with
            | AetherKind.KindMargay -> 128.0
            | AetherKind.KindOcelot -> 120.0
            | _ -> 135.0
        s.Flights.Add
            { Id = id
              Kind = kind
              Hunt = hunt
              Side = (if id % 2 = 0 then -1.0 else 1.0)
              Speed = speed
              Leg = (if held then 2 else 0)
              LegTime = 0.0
              Position = pos
              Heading = heading
              Waypoint = pos + heading * 400.0
              Pass = passOffset pos aim (if id % 2 = 0 then -1.0 else 1.0) (if hunt then 1 else 0)
              Volley = 0.6
              Fire = false
              OnWraith = hunt
              OnWing = false
              Held = held
              Seen = count }
        let frame = Quat.lookRotation heading Vec3.unitY
        let role = if hunt then AetherRole.Hunter else AetherRole.Wing
        for slot in 0 .. count - 1 do
            s.Enemies.Add(createEnemy kind role id slot Vec3.zero (pos + Quat.rotateVec3 frame (formationOffset kind slot)))

    let private spawnFlight (s: PrologueState) (kind: AetherKind) (count: int) (pos: Vec3) (held: bool) (hunt: bool) =
        spawnFlightAt s kind count pos fleetCenter held hunt

    let private spawnWave (s: PrologueState) (wave: int) =
        s.Wave <- wave
        s.WaveAt <- s.BattleTime
        match wave with
        | 1 ->
            // Zwei Schwärme Abfangjäger von oben, eine Rotte hält die zweite Linie.
            spawnFlight s AetherKind.KindMargay 4 (v -420.0 340.0 -1380.0) false false
            spawnFlight s AetherKind.KindMargay 4 (v 480.0 400.0 -1560.0) false false
            spawnFlight s AetherKind.KindOcelot 3 (fleetCenter + v 360.0 170.0 -SecondLine) true false
        | 2 ->
            s.Wave2Spawned <- true
            // Feuerlinie: vier Serval, zwei Gepard, nebeneinander auf Abstand.
            for i in 0 .. 5 do
                let kind = if i = 1 || i = 4 then AetherKind.KindGepard else AetherKind.KindServal
                let start = fleetCenter + v ((float i - 2.5) * 260.0) 60.0 (-GunLine - 1150.0)
                s.Enemies.Add(createEnemy kind AetherRole.Line -1 i Vec3.zero start)
            // Drohnen laufen weit vor der Linie an. Der Funk dazu folgt ihrem ersten Treffer.
            spawnFlight s AetherKind.KindCaracal 6 (v -520.0 210.0 -1700.0) false false
            spawnFlight s AetherKind.KindCaracal 6 (v 560.0 150.0 -1850.0) false false
        | _ ->
            s.Wave3Spawned <- true
            // Jeder Kreuzer rückt mit zwei Eskorten an, die sich an ihm ausrichten.
            let capital kind (station: Vec3) =
                let index = s.Enemies.Count
                let start = station + v 0.0 0.0 -1400.0
                s.Enemies.Add(createEnemy kind AetherRole.Capital -1 0 station start)
                for side in 0 .. 1 do
                    let post = v (if side = 0 then -230.0 else 230.0) 60.0 -180.0
                    s.Enemies.Add(createEnemy AetherKind.KindOcelot AetherRole.Escort index side post (start + post))
            capital AetherKind.KindSmilodon (fleetCenter + v 150.0 110.0 -CapitalLine)
            capital AetherKind.KindPanther (fleetCenter + v -620.0 30.0 (140.0 - CapitalLine))
            capital AetherKind.KindPanther (fleetCenter + v 760.0 -40.0 (80.0 - CapitalLine))
            spawnFlight s AetherKind.KindMargay 4 (v 0.0 260.0 -2300.0) false false
            // „Wolfram brennt“ folgt erst, wenn die Batterien ihren Bug wirklich schneiden.
            queueRadio s "prolog_14_wolfram_capitals"
            queueRadio s "prolog_15_aether_smilodon"

    let private laserOrigin (w: WraithCraft) =
        w.Position + Quat.rotateVec3 w.Rotation (v 0.0 -0.34 0.12)

    let private pickTarget (s: PrologueState) (camera: Camera option) cycle =
        let w = s.Wraith
        // Das zuletzt gezeigte Bild gilt auch beim freien Blick und mit Optik.
        // Vor dem ersten Bild und in der reinen Simulation entlang der Wraith schauen.
        let cam =
            match camera with
            | Some cam when cam.Projection.Data.[11] = -1.0f -> cam
            | _ ->
                let cam = Camera.create ()
                cam.Position <- w.Position
                cam.Rotation <- w.Rotation
                Camera.updateMatrices cam (16.0 / 9.0)
                cam
        let viewProj = Mat4.create ()
        Mat4.multiply viewProj cam.Projection cam.View
        let aspect = float cam.Projection.Data.[5] / float cam.Projection.Data.[0]
        let project p =
            if Mat4.clipW viewProj p <= 1e-3 then ValueNone
            else
                let q = Mat4.transformPoint viewProj p
                if abs q.X <= 1.0 && abs q.Y <= 1.0 then ValueSome q else ValueNone
        let aim =
            match project (laserOrigin w + Quat.forward w.Rotation * 800.0) with
            | ValueSome p -> p
            | ValueNone -> Vec3.zero
        // T von der Visiermitte nach außen, N und Ersatz nach Entfernung.
        // Ohne sichtbare Kontakte bleibt die Entfernung für alle maßgeblich.
        let rank i =
            let p = s.Enemies.[i].Position
            let distance = Vec3.distanceSq w.Position p
            match project p with
            | ValueSome q ->
                let dx, dy = (q.X - aim.X) * aspect, q.Y - aim.Y
                struct (false, (if cycle then dx * dx + dy * dy else 0.0), distance, i)
            | ValueNone -> struct (true, 0.0, distance, i)
        let current =
            if cycle && s.TargetIdx >= 0 && s.TargetIdx < s.Enemies.Count && s.Enemies.[s.TargetIdx].Alive then
                rank s.TargetIdx
            else struct (false, -1.0, 0.0, -1)
        let mutable first = struct (true, infinity, infinity, -1)
        let mutable next = first
        for i in 0 .. s.Enemies.Count - 1 do
            if s.Enemies.[i].Alive then
                let candidate = rank i
                if candidate < first then first <- candidate
                if candidate > current && candidate < next then next <- candidate
        let struct (hidden, _, _, start) = first
        let struct (nextHidden, _, _, following) = next
        s.TargetIdx <- if following >= 0 && nextHidden = hidden then following else start

    let create () : PrologueState =
        let wraith =
            { Position = battleStart
              PrevPosition = battleStart
              Velocity = v 0.0 0.0 -30.0
              Rotation = Quat.identity
              PrevRotation = Quat.identity
              PitchRate = 0.0
              YawRate = 0.0
              RollRate = 0.0
              Throttle = 0.45
              Drift = false
              Boost = 0.0
              BoostReserve = 1.0
              BoostLocked = false
              Shields = WraithShield.create ()
              ShieldSector = -1
              ShieldFlash = 0.0
              Power = CombatCore.Priority.Balanced
              MaxShield = WraithShield.capacity
              Hull = 140.0
              MaxHull = 140.0
              ShieldDelay = 0.0
              FireCooldown = 0.0
              FireTarget = -1
              BarrelToggle = 0
              Arc = ArcLance.create ()
              HitFlash = 0.0
              DamageFlash = 0.0
              Alive = true }
        let allies =
            [| { Kind = AllyKind.AllyOsmium; Callsign = "FTA Merian"; Position = v 0.0 0.0 -260.0; Rotation = Quat.identity; Hull = 1000.0; MaxHull = 1000.0; FireCooldown = 0.9; OrbitPhase = 0.0; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyWolfram; Callsign = "FTA Bollwerk"; Position = v 210.0 -18.0 -330.0; Rotation = Quat.fromAxisAngle Vec3.unitY 0.10; Hull = 760.0; MaxHull = 760.0; FireCooldown = 1.3; OrbitPhase = 1.2; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyIridium; Callsign = "FTA Kranich"; Position = v 300.0 22.0 -60.0; Rotation = Quat.fromAxisAngle Vec3.unitY 0.06; Hull = 540.0; MaxHull = 540.0; FireCooldown = 1.6; OrbitPhase = 2.4; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyRhodium; Callsign = "Bora"; Position = v -190.0 40.0 -330.0; Rotation = Quat.identity; Hull = 260.0; MaxHull = 260.0; FireCooldown = 0.7; OrbitPhase = 0.6; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyBeryllium; Callsign = PilotPersonality.Claire.callsign; Position = v -42.0 16.0 -65.0; Rotation = Quat.identity; Hull = 140.0; MaxHull = 140.0; FireCooldown = 0.5; OrbitPhase = 1.7; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyNiob; Callsign = "Hagel"; Position = v 0.0 170.0 -10.0; Rotation = Quat.identity; Hull = 150.0; MaxHull = 150.0; FireCooldown = 0.8; OrbitPhase = 3.6; HitFlash = 0.0; Alive = true } |]
        let s =
            { Phase = Opening
              PhaseTime = 0.0
              BattleTime = 0.0
              TotalTime = 0.0
              Wave = 0
              Kills = 0
              ShotsFired = 0
              EarlyDeath = false
              Skipped = false
              MultiLock = false
              SigPingTimer = 0.0
              BeaconTimer = 0.0
              BeaconPulseIndex = -1
              GlitchTimer = 0.0
              HitMarkerTimer = 0.0
              KillFlashTimer = 0.0
              Shake = 0.0
              BattleCameraSnapped = false
              LookBack = false
              PendingInput = emptyInput
              ShowHelp = false
              PursuerIdx = -1
              OfferPursuer = false
              ClaireCovered = false
              ClaireVelocity = Vec3.zero
              ClaireIntent = PilotPersonality.Kind.Standard
              ClaireReviewAt = 0.0
              ClaireCall = ""
              ClaireCallUntil = -10.0
              WingHeading = v 0.0 0.0 -1.0
              CoverTarget = -1
              BreakUntil = 0.0
              InterceptAt = 18.0
              Support = { Remaining = 2; LockTarget = -1; LockTime = 0.0; InFlight = -1
                          Position = Vec3.zero; Velocity = Vec3.zero; Life = 0.0 }
              Returning = false
              LastSmoke = -1.0
              VeilAlpha = 0.0
              VeilColor = 0
              TargetIdx = -1
              MatchTarget = -1
              Wave2Spawned = false
              Wave3Spawned = false
              EscalationStarted = false
              EscalationTime = 0.0
              EscalationAt = infinity
              BreachHull = 0.0
              FinalHitApplied = false
              Marked = false
              MarkTimer = 0.0
              FireFree = false
              FireFreeAt = infinity
              WaveAt = 0.0
              BowBurn = 0.0
              Beats = 0
              BatteryHits = 0
              VeilReady = 0.0
              VeilUntil = 0.0
              VeilSaves = 0
              CoverReady = 0.0
              ReserveReady = 0.0
              CoverFlash = 0.0
              CoverOrigin = Vec3.zero
              CoverImpact = Vec3.zero
              CoverSaves = 0
              HeavyKills = 0
              Relief = 0.0
              ReliefTimer = 0.0
              BumpAt = 0.0
              ReinforceAt = 0.0
              HunterAt = 0.0
              Runs = 0
              NextFlight = 0
              Duel = 0
              DuelAt = 0.0
              DuelNote = 0.0
              AceIdx = -1
              AceMode = 0
              AceTimer = 0.0
              AceJink = 1.0
              AceSighted = 0.0
              AceBurst = 0
              AceTailTime = 0.0
              AceStage = 0
              AceGuard = -9.0
              FromFilm = false
              OpeningHome = [||]
              OpeningHomeRot = [||]
              FinalVolley = false
              Flights = ResizeArray()
              JumpChargeEmitted = false
              JumpSnapEmitted = false
              StackGlitchEmitted = false
              StackMemoryEmitted = false
              EjectEmitted = false
              ImplodeEmitted = false
              TugClampEmitted = false
              BurstPingEmitted = false
              WraithImploded = false
              SpectreAlpha = 0.55
              SpectrePos = v 420.0 95.0 -820.0
              CapsulePos = v 0.0 0.0 0.0
              CapsuleRot = Quat.identity
              TugPos = v 0.0 0.0 -90.0
              TugRot = Quat.identity
              Wraith = wraith
              Allies = allies
              Enemies = ResizeArray()
              Bolts = ResizeArray()
              Blasts = ResizeArray()
              Breakups = ResizeArray()
              TriggeredRadio = System.Collections.Generic.HashSet()
              RadioQueue = ResizeArray()
              ActiveRadio = None
              AudioCues = ResizeArray()
              Seed = 2601 }
        spawnWave s 1
        s.OpeningHome <- s.Enemies |> Seq.map (fun e -> e.Position) |> Seq.toArray
        s.OpeningHomeRot <- s.Enemies |> Seq.map (fun e -> e.Rotation) |> Seq.toArray
        pickTarget s None false
        s

    let isDone (s: PrologueState) = s.Phase = Done

    let skip (s: PrologueState) =
        s.Skipped <- true
        s.Phase <- Done
        s.RadioQueue.Clear()
        s.ActiveRadio <- None

    let private enterBattle (s: PrologueState) =
        // Auch beim Überspringen mitten im Signal gehört die erste Funklücke der Wraith.
        s.ActiveRadio <- None
        s.Phase <- Battle
        s.PhaseTime <- 0.0
        s.VeilAlpha <- 0.0
        s.Wraith.Position <- battleStart
        s.Wraith.PrevPosition <- s.Wraith.Position
        s.Wraith.Rotation <- Quat.identity
        s.Wraith.PrevRotation <- Quat.identity
        s.Wraith.Velocity <- v 0.0 0.0 -45.0
        s.Wraith.Throttle <- 0.55
        s.Wraith.Boost <- 0.0
        // Die Eröffnung ist reine Inszenierung: Das Gefecht beginnt immer im selben Zustand.
        for i in 0 .. s.OpeningHome.Length - 1 do
            s.Enemies.[i].Position <- s.OpeningHome.[i]
            s.Enemies.[i].Rotation <- s.OpeningHomeRot.[i]
        s.Bolts.Clear()
        s.Blasts.Clear()
        s.Breakups.Clear()
        for ally in s.Allies do
            ally.HitFlash <- 0.0
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        claire.Position <- battleStart + claireWing
        claire.Rotation <- s.Wraith.Rotation
        s.ClaireVelocity <- s.Wraith.Velocity
        queueRadio s "prolog_01_wraith_init"
        queueRadio s "prolog_02_osm_ambush"
        queueRadio s "prolog_03_wolfram_flank"
        queueRadio s "prolog_04_aether_tariff_open"
        queueRadio s "prolog_05_aether_audit_open"
        pickTarget s None false

    let skipOpening (s: PrologueState) =
        if s.Phase = Opening then
            enterBattle s

    let private triggerEmergencyJump (s: PrologueState) (early: bool) =
        if s.Phase = Battle then
            s.EarlyDeath <- early
            s.Phase <- EmergencyJump
            s.PhaseTime <- 0.0
            s.MultiLock <- false
            s.FromFilm <- false
            // Ein laufender Zweikampf endet mit dem Notsprung: verloren oder unentschieden.
            if s.Duel = 1 then s.Duel <- (if early then 3 else 4)
            s.DuelNote <- 0.0
            s.Wraith.Hull <- s.Wraith.MaxHull * 0.05
            s.Wraith.Shield <- 0.0
            s.Wraith.Boost <- 0.0
            s.Wraith.HitFlash <- 0.6
            s.Wraith.DamageFlash <- 0.5
            s.Shake <- max s.Shake 0.9
            s.JumpChargeEmitted <- false
            forceRadio s "prolog_20_wraith_schleier"

    /// Löst im Gefecht direkt das Notfall-Protokoll [SCHLEIER-0] aus (für schnelle Playtests).
    let triggerEmergencyTest (s: PrologueState) =
        if s.Phase = Battle then
            triggerEmergencyJump s true

    let private addBlast (s: PrologueState) (pos: Vec3) (duration: float) (maxScale: float) (kind: int) =
        if s.Blasts.Count < 48 then
            s.Blasts.Add({ Alive = true; Position = pos; Age = 0.0; Duration = duration; MaxScale = maxScale; Kind = kind })
            if kind = 0 && maxScale >= 46.0 then
                let tier = if maxScale > 200.0 then CombatVfx.TierCruiser else CombatVfx.TierHeavy
                ParticleRecipes.blast s.TotalTime tier pos.X pos.Y pos.Z 0.0 0.0 0.0 (maxScale * 0.16) 1.0

    let private launchBolt heavy (s: PrologueState) (team: int) (origin: Vec3) (dir: Vec3) (speed: float) (damage: float) (life: float) =
        if s.Bolts.Count < MaxBolts then
            s.Bolts.Add
                { Alive = true
                  Team = team
                  Heavy = heavy
                  Position = origin
                  PrevPosition = origin
                  Velocity = Vec3.normalize dir * speed
                  Life = life
                  Damage = damage }

    let private fireBolt = launchBolt false

    [<Literal>]
    let private WraithHitRadius = 8.5

    /// Erste Berührung bei unverändertem Kurs beider Seiten. Nach einer
    /// Ausweichbewegung oder einem Abschuss durch die FTA erlischt die Warnung.
    let incomingFire (s: PrologueState) =
        let w = s.Wraith
        let mutable soonest = infinity
        let mutable source = Vec3.zero
        if s.Phase = Battle && w.Alive && s.BattleTime >= s.VeilUntil then
            for b in s.Bolts do
                if b.Alive && b.Team = 2 && b.Damage > 0.01 then
                    let offset = b.Position - w.Position
                    let relative = b.Velocity - w.Velocity
                    let speedSq = Vec3.lengthSq relative
                    let closing = -Vec3.dot offset relative
                    if closing > 0.0 && speedSq > 1e-8 then
                        let d = closing*closing - speedSq * (Vec3.lengthSq offset - WraithHitRadius*WraithHitRadius)
                        if d >= 0.0 then
                            let time = max 0.0 ((closing - sqrt d) / speedSq)
                            if time < b.Life && time < soonest then
                                soonest <- time
                                source <- offset
        struct (soonest, if soonest < infinity then TargetMonitor.bearing w.Rotation source else "")

    let private segSphereHit (a: Vec3) (b: Vec3) (center: Vec3) (radius: float) =
        CombatCore.segmentSphere a.X a.Y a.Z b.X b.Y b.Z center.X center.Y center.Z radius >= 0.0

    let private updateRadio (s: PrologueState) (dt: float) =
        match s.ActiveRadio with
        | Some active ->
            active.Remaining <- active.Remaining - dt
            if active.Remaining <= 1e-8 then
                s.ActiveRadio <- None
        | None -> ()
        if s.ActiveRadio.IsNone && s.RadioQueue.Count > 0 then
            let next = s.RadioQueue.[0]
            s.RadioQueue.RemoveAt(0)
            s.ActiveRadio <- Some { Cue = next; Remaining = next.Duration }
            s.AudioCues.Add(RadioCue next)

    // Der stille Beobachter: kein Funk, keine eigene Salve. Ein tödlicher Treffer
    // verliert seine Aufschaltung, und die Feuerleitung des Verbands setzt kurz aus.
    let private veil (s: PrologueState) =
        let w = s.Wraith
        s.VeilReady <- s.BattleTime + 45.0
        s.VeilUntil <- s.BattleTime + 3.2
        s.VeilSaves <- s.VeilSaves + 1
        s.SigPingTimer <- 2.1
        s.AudioCues.Add(BurstPing)
        w.Hull <- w.MaxHull * 0.08
        w.ShieldDelay <- 0.0
        for e in s.Enemies do
            if e.Alive then
                e.FireCooldown <- max e.FireCooldown 3.2
                match e.BeamMount with
                | Some (_, beam) -> Beam.interrupt beam
                | None -> ()
        for f in s.Flights do
            f.Volley <- max f.Volley 3.2

    let private absorb (w: WraithCraft) sector damage =
        w.ShieldSector <- sector
        w.ShieldFlash <- 0.65
        let struct (_, overflow) = CombatCore.resolveHit w.Shields w.Shield w.MaxShield sector false damage
        overflow

    let private applyDamageToWraith (s: PrologueState) sector (dmg: float) (hitPos: Vec3) =
        let w = s.Wraith
        if s.Phase = Battle && s.BattleTime >= s.VeilUntil then
            // Ein einzelnes Feld hält nur 30 Punkte. Die Erholung setzt zwischen
            // den Salven ein, bleibt aber während einer Salve unterbrochen.
            w.ShieldDelay <- 0.5
            w.HitFlash <- 1.0
            w.DamageFlash <- min 1.0 (w.DamageFlash + 0.55)
            s.Shake <- max s.Shake 0.45
            let overflow = absorb w sector dmg
            if overflow < dmg then
                s.AudioCues.Add(ShieldHit(hitPos, true))
                if w.Shields.[sector] <= 0.0 then
                    s.AudioCues.Add(ShieldBreak)
                if (w.Shield <= w.MaxShield * 0.35 || w.Shields.[sector] <= 0.0) &&
                   s.BattleTime + duration "prolog_13_wraith_shields" < EscalationStart then
                    queueRadio s "prolog_13_wraith_shields"
            if overflow > 0.0 then
                w.Hull <- max (w.MaxHull * 0.05) (w.Hull - overflow)
                s.AudioCues.Add(HullHit(hitPos, true))
            if w.Hull <= w.MaxHull * 0.05 && not s.EscalationStarted then
                if s.BattleTime >= s.VeilReady then veil s
                else triggerEmergencyJump s true

    /// Rempler an Rümpfen und Maschinen. Kostet Schild und Hülle, löst aber weder
    /// den Beobachter noch das Notfall-Protokoll aus.
    let private scrape (s: PrologueState) (damage: float) (point: Vec3) =
        let w = s.Wraith
        let sector = WraithShield.sector w.Rotation (point - w.Position)
        let overflow = absorb w sector damage
        w.Hull <- min w.Hull (max (w.MaxHull * 0.2) (w.Hull - overflow))
        w.ShieldDelay <- max w.ShieldDelay 1.2
        w.HitFlash <- 1.0
        s.Shake <- max s.Shake 0.5
        s.AudioCues.Add(HullScrape point)

    /// Die 44-m-Serval bleibt für Jäger angreifbar. Ab der Fregatte
    /// durchdringt nur ein schwerer Torpedo die Panzerung.
    let armored (e: PrologueEnemy) =
        e.Kind = AetherKind.KindGepard || e.IsCapital

    /// So lange hält das Notschild von VOLLZUG-01 nach einer Schadensschwelle.
    let private aceGuardTime = 1.5

    let private destroyHull (s: PrologueState) (pos: Vec3) (velocity: Vec3) rotation radius hull cause direction =
        let burst = ShipBreakup.start s.Breakups s.TotalTime pos velocity rotation radius hull cause direction
        let tier =
            match hull with
            | ShipBreakup.Hull.Capital -> CombatVfx.TierCruiser
            | ShipBreakup.Hull.Heavy -> CombatVfx.TierHeavy
            | _ -> CombatVfx.TierLight
        let size = radius * (if cause = ShipBreakup.Cause.Arc then 0.26 elif ShipBreakup.explosive cause then 0.72 else 0.52)
        let v = burst.Drift
        GpuParticles.withHeatTint (ShipBreakup.heatTint cause) (fun () ->
            ParticleRecipes.blast s.TotalTime tier pos.X pos.Y pos.Z v.X v.Y v.Z size 1.0)
        // Im Prolog gibt es keine Physik-Zünder. Wie bei den Kometenschweifen
        // liegt der Geburtszeitpunkt dieser Funken in der Zukunft.
        if hull >= ShipBreakup.Hull.Heavy then
            for i in 2 .. 3 .. burst.Pieces.Length - 1 do
                let piece = burst.Pieces.[i]
                let p = pos + piece.Offset + v * piece.Delay
                ParticleRecipes.secondary (s.TotalTime + piece.Delay) p.X p.Y p.Z v.X v.Y v.Z (radius * 0.25)

    let private penetrate (s: PrologueState) (e: PrologueEnemy) player damage point cause direction =
        let duel = e.Role = AetherRole.Ace
        // Der Zweikampf gehört der Wraith: Feuer des Verbands kratzt VOLLZUG-01 nur an.
        let damage =
            if not duel then damage
            elif s.AceGuard > 0.0 then 0.0
            elif player then damage
            else damage * 0.25
        // Zwei Schwellen teilen den Zweikampf in drei Gänge: Bei zwei Dritteln und einem
        // Drittel Rumpf zündet sein Notschild, er bricht mit Nachbrenner aus und setzt neu an.
        let floor =
            if duel && s.AceStage < 2 then e.MaxHull * (if s.AceStage = 0 then 2.0 / 3.0 else 1.0 / 3.0) else 0.0
        if floor > 0.0 && e.Hull > floor && e.Hull - damage <= floor then
            e.Hull <- floor
            s.AceStage <- s.AceStage + 1
            s.AceGuard <- aceGuardTime
            s.AceMode <- 1
            s.AceTimer <- 0.0
            s.AceJink <- -s.AceJink
            s.AceSighted <- 0.0
            s.AceBurst <- 0
            addBlast s e.Position 0.45 34.0 2
            s.AudioCues.Add(HullHit(point, false))
        else e.Hull <- max 0.0 (e.Hull - damage)
        e.HitFlash <- 1.0
        if player then s.HitMarkerTimer <- 0.16
        if e.Hull <= 0.0 then
            e.Alive <- false
            let heavy = e.IsCapital || e.Role = AetherRole.Line
            if player then
                s.Kills <- s.Kills + 1
                s.KillFlashTimer <- 1.1
                s.Shake <- max s.Shake 0.28
                // Ein schweres Schiff weniger verschafft dem Flaggschiff Zeit.
                if heavy then
                    s.HeavyKills <- s.HeavyKills + 1
                    s.ReliefTimer <- 4.0
                    let bought =
                        match e.Kind with
                        | AetherKind.KindServal -> 3.0
                        | AetherKind.KindGepard -> 5.0
                        | AetherKind.KindPanther -> 8.0
                        | _ -> 20.0
                    s.Relief <- min 20.0 (s.Relief + bought)
            let hull =
                match e.Kind with
                | AetherKind.KindCaracal -> ShipBreakup.Hull.Drone
                | AetherKind.KindMargay | AetherKind.KindOcelot -> ShipBreakup.Hull.Fighter
                | AetherKind.KindServal | AetherKind.KindGepard -> ShipBreakup.Hull.Heavy
                | _ -> ShipBreakup.Hull.Capital
            destroyHull s e.Position e.Velocity e.Rotation e.Radius hull cause direction
            s.AudioCues.Add(EnemyExplode(e.Position, heavy || duel))
            if duel && s.Duel = 1 then
                // Zweikampf gewonnen: Die Jagdrotte bleibt eine Weile aus, die Wraith holt Luft.
                s.Duel <- 2
                s.DuelNote <- 7.0
                s.HunterAt <- s.BattleTime + 22.0
                s.Wraith.Shield <- s.Wraith.MaxShield
                s.Wraith.ShieldFlash <- 0.0
                s.Wraith.ShieldDelay <- 0.0
                s.Wraith.BoostReserve <- 1.0
                s.Wraith.BoostLocked <- false
                s.Shake <- max s.Shake 0.45
                addBlast s e.Position 1.1 90.0 2
            if s.PursuerIdx >= 0 && obj.ReferenceEquals(e, s.Enemies.[s.PursuerIdx]) then
                s.PursuerIdx <- -1
                s.OfferPursuer <- false
                s.ClaireCovered <- player
                queueRadio s "prolog_07b_beryllium_banter"
        else
            // Ein Jäger bleibt bis zum ersten schweren Treffer in der Rotte.
            // Der Flügelmann deckt ihn, während er quer zur Schussbahn ausbricht.
            if duel then
                // Ein Treffer der Wraith lässt ihn ausbrechen, sobald er wieder reagieren kann.
                if player && s.AceSighted >= 0.0 then s.AceSighted <- 1.0
            elif player && (e.Kind = AetherKind.KindMargay || e.Kind = AetherKind.KindOcelot)
               && e.Hull <= e.MaxHull * 0.75 && s.BattleTime > e.BreakAt + 4.0 then
                let side = if e.Slot % 2 = 0 then 1.0 else -1.0
                let axis = Quat.right s.Wraith.Rotation * side + Quat.up s.Wraith.Rotation * (0.6 - float (e.Slot % 3) * 0.55)
                e.BreakAxis <- Vec3.normalize axis
                e.BreakAt <- s.BattleTime + 0.18
            s.AudioCues.Add(HullHit(point, false))

    let private hitEnemy s e player damage point cause direction =
        if not (armored e) then penetrate s e player damage point cause direction

    // Der Bolzen trifft den Aufbau im freien Flug. Wechsel des markierten Ziels
    // nach dem Schuss, Rammen und Treffer auf die Panzerung lösen ihn nicht aus.
    let private hitSystem (s: PrologueState) (e: PrologueEnemy) (b: PrologueBolt) =
        for part in e.Systems do
            if b.Alive && part.Integrity > 0.0 then
                let center = systemPosition e part
                if segSphereHit b.PrevPosition b.Position center part.Radius then
                    b.Alive <- false
                    part.Integrity <- max 0.0 (part.Integrity - b.Damage)
                    s.HitMarkerTimer <- 0.16
                    s.AudioCues.Add(HullHit(center, false))
                    if part.Integrity <= 0.0 then
                        addBlast s center 0.75 (part.Radius * 2.4) 0
                        if part.Part = CapitalPart.Shield then part.Repair <- 24.0
                        if part.Part = CapitalPart.Beam then
                            e.MainBattery |> Option.iter Beam.reset
                            e.BeamMount |> Option.iter (snd >> Beam.reset)
                    else addBlast s center 0.2 4.0 2

    /// Messstrahl und Blitz können keine massiven Rümpfe durchqueren.
    /// Nur nahe am Strahl werden die tatsächlichen Rumpfscheiben abgetastet.
    let private clearLine (s: PrologueState) (a: Vec3) (b: Vec3) source target =
        let delta = b - a
        let length = Vec3.length delta
        let blocked (h: HullProfile) pos rot =
            if not (segSphereHit a b pos h.Reach) then false
            else
                let along = clamp 0.0 length (Vec3.dot (pos - a) delta / max 0.01 length)
                let mutable t = max 0.0 (along - h.Reach)
                let finish = min length (along + h.Reach)
                let mutable hit = false
                while t <= finish && not hit do
                    hit <- insideHull h pos rot (Vec3.lerp a b (t / max 0.01 length)) 0.5
                    t <- t + 3.0
                hit
        let mutable clear = true
        for i in 0 .. 3 do
            let body = s.Allies.[i]
            if clear && body.Alive then
                clear <- not (blocked (allyHull body.Kind) body.Position body.Rotation)
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if clear && i <> source && i <> target && e.Alive then
                match enemyHull e.Kind with
                | ValueSome h -> clear <- not (blocked h e.Position e.Rotation)
                | ValueNone -> ()
        clear

    let private onAxis (w: WraithCraft) (e: PrologueEnemy) cone =
        Vec3.dot (Quat.forward w.Rotation) (Vec3.normalize (e.Position - w.Position)) >= cone

    let private arcCone = cos (12.0 * Math.PI / 180.0)

    let private fireArc (s: PrologueState) =
        let w = s.Wraith
        let enemies = s.Enemies
        let clear source target =
            let from = if source < 0 then w.Position else enemies.[source].Position
            (source >= 0 || onAxis w enemies.[target] arcCone)
            && clearLine s from enemies.[target].Position source target
        if ArcLance.tryFireClear w.Arc w.Position s.TargetIdx enemies.Count
               (fun i -> enemies.[i].Alive && not (armored enemies.[i])) (fun i -> enemies.[i].Position) clear then
            w.FireCooldown <- ArcLance.interval
            w.FireTarget <- w.Arc.Hits.[0]
            s.ShotsFired <- s.ShotsFired + 1
            s.AudioCues.Add(ArcDischarge w.Arc.Hits.Count)
            for hop in 0 .. w.Arc.Hits.Count - 1 do
                let e = enemies.[w.Arc.Hits.[hop]]
                hitEnemy s e true (ArcLance.damage hop) e.Position ShipBreakup.Cause.Arc Vec3.zero

    let private lockDuration (e: PrologueEnemy) =
        if disabled e CapitalPart.Sensors then 0.7 else 1.4

    // Intakte Geschütze können den Sprengkopf noch vor dem Rumpf zünden.
    // Erst ein offener Schild und beide ausgeschalteten Türme erlauben die
    // volle Wirkung: ein Treffer auf Panther, zwei auf Smilodon.
    let private torpedoDamage e =
        if not (disabled e CapitalPart.Shield) then 480.0
        else
            let bonus part = if disabled e part then 240.0 else 0.0
            720.0 + bonus CapitalPart.Beam + bonus CapitalPart.Guns

    let private lockRange = 1200.0
    let private lockCone = cos (10.0 * Math.PI / 180.0)

    /// Niob schießt auf das vom Piloten beleuchtete Schiff. Nach dem Start
    /// hält der Suchkopf sein eigenes Ziel, auch bei einem Wechsel der Wraith.
    let private updateSupport (s: PrologueState) launch dt =
        let pod, w, niob = s.Support, s.Wraith, s.Allies.[int AllyKind.AllyNiob]
        let target = s.TargetIdx
        if pod.LockTarget <> target then
            pod.LockTarget <- target
            pod.LockTime <- 0.0
        let acquiring =
            target >= 0 && target < s.Enemies.Count && pod.InFlight < 0 && pod.Remaining > 0 && niob.Alive
            && s.Enemies.[target].Alive && armored s.Enemies.[target]
            && Vec3.distanceSq w.Position s.Enemies.[target].Position <= lockRange * lockRange
            && onAxis w s.Enemies.[target] lockCone
            && clearLine s w.Position s.Enemies.[target].Position -1 target
        let duration = if acquiring then lockDuration s.Enemies.[target] else 1.4
        pod.LockTime <- if acquiring then min duration (pod.LockTime + dt) else 0.0
        if launch && pod.LockTime >= duration then
            pod.InFlight <- target
            pod.Remaining <- pod.Remaining - 1
            pod.LockTime <- 0.0
            pod.Position <- niob.Position
            pod.Velocity <- Vec3.normalize (s.Enemies.[target].Position - pod.Position) * 90.0
            pod.Life <- 16.0
            s.AudioCues.Add NiobLaunch

        if pod.InFlight >= 0 then
            let e = s.Enemies.[pod.InFlight]
            pod.Life <- pod.Life - dt
            if not e.Alive || pod.Life <= 0.0 then pod.InFlight <- -1
            else
                let offset = e.Position - pod.Position
                let lead = Vec3.mulAdd offset e.Velocity (min 2.0 (Vec3.length offset / 260.0))
                let correction = Vec3.normalize lead * 260.0 - pod.Velocity
                pod.Velocity <- Vec3.mulAdd pod.Velocity correction (min 1.0 (125.0 * dt / max 0.01 (Vec3.length correction)))
                let prev = pod.Position
                pod.Position <- Vec3.mulAdd prev pod.Velocity dt
                let contact h pos rot =
                    insideHull h pos rot pod.Position 2.0 || insideHull h pos rot (Vec3.lerp prev pod.Position 0.5) 2.0
                // Eigene Schiffe sperren den Zünder. Der erste feindliche Rumpf
                // fängt den Torpedo ab, auch wenn ein anderes Schiff markiert war.
                for a in 0 .. 3 do
                    let ally = s.Allies.[a]
                    if pod.InFlight >= 0 && ally.Alive && contact (allyHull ally.Kind) ally.Position ally.Rotation then
                        pod.InFlight <- -1
                for enemy in s.Enemies do
                    if pod.InFlight >= 0 && enemy.Alive then
                        match enemyHull enemy.Kind with
                        | ValueSome hull when contact hull enemy.Position enemy.Rotation ->
                            pod.InFlight <- -1
                            penetrate s enemy true (torpedoDamage enemy) pod.Position ShipBreakup.Cause.Torpedo pod.Velocity
                            if enemy.Alive then addBlast s pod.Position 0.85 40.0 5
                            s.AudioCues.Add NiobImpact
                        | _ -> ()

    let private leadTo weapon (origin: Vec3) (point: Vec3) (vel: Vec3) =
        // Die Bolzen erben keine Geschwindigkeit der Wraith.
        let p = point - origin
        let t = CombatCore.leadTime weapon 1.0 p.X p.Y p.Z vel.X vel.Y vel.Z
        if t > 0.0 then ValueSome (point + vel * t)
        else ValueNone

    let private laserLead origin (enemy: PrologueEnemy) = leadTo laser origin enemy.Position enemy.Velocity

    // Bis zur zugewandten Kante prüfen, einschließlich des eigenen Rumpfs
    // des Ziels. Von oben ist etwa der Generator unter dem Kiel verdeckt.
    let private systemLead s origin (e: PrologueEnemy) part =
        let center = systemPosition e part
        match leadTo laser origin center e.Velocity with
        | ValueSome lead ->
            let near = center + Vec3.normalize (origin - center) * part.Radius
            if clearLine s origin near -1 -1 then ValueSome lead else ValueNone
        | ValueNone -> ValueNone

    let private assistEdge = cos (5.0 * Math.PI / 180.0)
    let private assistInner = cos (3.0 * Math.PI / 180.0)
    let private maxDeflection = tan (4.0 * Math.PI / 180.0)

    // Beide Läufe teilen sich die Visierachse. Die Zielwahl für T/N und die Lanze
    // bleibt unabhängig davon, welcher Vorhaltepunkt gerade am nächsten liegt.
    let private laserAssist (s: PrologueState) mark =
        let origin = laserOrigin s.Wraith
        let forward = Quat.forward s.Wraith.Rotation
        let mutable best = assistEdge
        let mutable idx = -1
        let mutable point = Vec3.zero
        let mutable system = ValueNone
        let consider i part (lead: Vec3) =
            let alignment = Vec3.dot forward (Vec3.normalize (lead - origin))
            if alignment > best then
                best <- alignment
                idx <- i
                point <- lead
                system <- part
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && not (armored e) then
                match laserLead origin e with
                | ValueSome lead -> consider i ValueNone lead
                | ValueNone -> ()
            elif e.Alive && e.IsCapital && i = s.TargetIdx then
                for part in e.Systems do
                    match systemLead s origin e part with
                    | ValueSome lead ->
                        mark part lead
                        if part.Integrity > 0.0 then consider i (ValueSome part) lead
                    | ValueNone -> ()
        let strength = min 1.0 ((best - assistEdge) / (assistInner - assistEdge))
        struct (idx, point, strength, system)

    let private laserDirection (s: PrologueState) (muzzle: Vec3) =
        let forward = Quat.forward s.Wraith.Rotation
        let struct (idx, point, strength, _) = laserAssist s (fun _ _ -> ())
        s.Wraith.FireTarget <- idx
        if idx < 0 then forward
        else
            // Am Kegelrand sanft ausblenden und auch auf kurze Distanz den
            // Schwenkwinkel jedes Laufs begrenzen. Nach dem Abschuss freier Flug.
            let offset = point - muzzle
            let depth = Vec3.dot offset forward
            let lateral = offset - forward * depth
            let limit = depth * maxDeflection / max 1e-6 (Vec3.length lateral)
            forward * depth + lateral * min strength limit

    let private flyWraith (s: PrologueState) (ctrl: PrologueInput) (dt: float) =
        let w = s.Wraith
        // Die Kopplung gilt nur für den gewählten Gegner, auch bei automatischem Zielwechsel.
        if s.MatchTarget <> s.TargetIdx || ctrl.Brake || ctrl.Boost || ctrl.ThrottleDelta <> 0.0 then
            s.MatchTarget <- -1
        if ctrl.Brake then
            w.Throttle <- 0.0
        elif s.MatchTarget >= 0 then
            w.Throttle <- min 1.0 (Vec3.length s.Enemies.[s.MatchTarget].Velocity / CruiseSpeed)
        elif ctrl.ThrottleDelta <> 0.0 then
            w.Throttle <- Flight.adjustThrottle w.Throttle ctrl.ThrottleDelta dt
        elif ctrl.Throttle >= 0.0 then
            w.Throttle <- clamp 0.0 1.0 ctrl.Throttle

        let profile = sperber.Profile
        let turn = DuelFlight.turnFactor -1 w.Throttle w.Boost
        let active = Flight.responseBlend profile.Response dt
        let release = Flight.responseBlend profile.Release dt
        w.PitchRate <- Flight.turnRate active release w.PitchRate ctrl.Pitch (MaxPitchRate * turn)
        w.YawRate <- Flight.turnRate active release w.YawRate ctrl.Yaw (MaxYawRate * turn)
        w.RollRate <- Flight.turnRate active release w.RollRate ctrl.Roll MaxRollRate
        w.Rotation <- Quat.integrateLocal w.Rotation w.PitchRate w.YawRate w.RollRate dt

        let boosting = ctrl.Boost && not ctrl.Brake && not w.BoostLocked && w.BoostReserve > 0.0
        if boosting then
            w.BoostReserve <- max 0.0 (w.BoostReserve - dt / DuelFlight.burnSeconds -1)
            if w.BoostReserve <= 0.0 then w.BoostLocked <- true
        else
            w.BoostReserve <- min 1.0 (w.BoostReserve + dt * 0.32 * CombatCore.rate w.Power CombatCore.Priority.Drive)
            if w.BoostLocked && w.BoostReserve >= 0.3 then w.BoostLocked <- false
        w.Boost <- if ctrl.Brake || w.BoostLocked then 0.0 else Flight.boostLevel w.Boost boosting dt

        // Beim Rückkurs muss der Flugvektor der Nase wieder zum Verband folgen.
        let maneuvering = not ctrl.Brake && not s.Returning
        w.Drift <- maneuvering && ctrl.Drift && not (boosting && not w.BoostLocked)
        let struct (x, y) = if maneuvering then struct (ctrl.StrafeX, ctrl.StrafeY) else struct (0.0, 0.0)
        let speed = DuelFlight.wraithSpeed w.Throttle w.Boost
        let drag = if ctrl.Brake then profile.Brake else profile.Drift
        w.Velocity <- DuelFlight.maneuver -1 w.Rotation w.Velocity speed BoostSpeed drag w.Drift x y dt
        w.Position <- Vec3.mulAdd w.Position w.Velocity dt

    // Der äußere Korridor dreht die Wraith in einem weiten Bogen zum Verband.
    // Es gibt weder einen Positionssprung noch eine unsichtbare Wand bei Vollschub.
    let private returnToFleet (s: PrologueState) dt =
        let w = s.Wraith
        let home = v 0.0 0.0 -260.0 - w.Position
        let distance = Vec3.length home
        if distance < 3200.0 then s.Returning <- false
        elif distance > 3700.0 then s.Returning <- true
        if s.Returning then
            let axis = Quat.forward w.Rotation
            let inward = Vec3.normalize home
            let alignment = Vec3.dot axis inward
            if alignment < 0.85 then
                let turnAxis = Vec3.cross axis inward
                let normal =
                    if Vec3.lengthSq turnAxis < 1e-6 then Quat.up w.Rotation
                    else Vec3.normalize turnAxis
                let rate = clamp 0.0 5.2 ((distance - 3200.0) * 0.003)
                w.Rotation <- Quat.normalize (Quat.fromAxisAngle normal (rate * dt) * w.Rotation)

    let private limitLength limit (velocity: Vec3) =
        if Vec3.lengthSq velocity > limit * limit then Vec3.normalize velocity * limit else velocity

    // Kurze Cockpitmeldungen belegen keinen Platz im getakteten Story-Funk.
    let private claireCall (s: PrologueState) line =
        if s.BattleTime >= s.ClaireCallUntil + 9.0 && line <> s.ClaireCall
           && s.PursuerIdx < 0 && not (s.ActiveRadio |> Option.exists (fun r -> r.Cue.Speaker = "SILEX (Claire)")) then
            s.ClaireCall <- line
            s.ClaireCallUntil <- s.BattleTime + 2.8

    // Bei gleicher Gefahr teilt Silex die Ziele mit der Wraith auf. Die Markierung
    // allein verrät ihr noch nicht, welchen Jäger der Spieler gerade beschießt.
    let private claireTarget (s: PrologueState) (ally: AllyShip) protect =
        let w = s.Wraith
        let firingAt = if w.FireTarget >= 0 && s.Enemies.[w.FireTarget].Alive then w.FireTarget else -1
        let mutable target = -1
        let mutable best = struct (0, false, false, false, -infinity)
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && (e.Role = AetherRole.Hunter || e.Role = AetherRole.Wing || e.Role = AetherRole.Escort) then
                let delta = w.Position - e.Position
                let d = Vec3.lengthSq delta
                if d < 640.0 * 640.0 && Vec3.distanceSq ally.Position e.Position >= 95.0 * 95.0 then
                    let sector = WraithShield.sector w.Rotation (e.Position - w.Position)
                    let volley = e.WraithVolleyUntil > s.BattleTime
                    let attacking = e.Objective = "WRAITH" && s.BattleTime >= s.VeilUntil
                    let danger =
                        if (volley || attacking) && w.Shields.[sector] <= 0.0 then 4
                        elif volley then 3
                        elif attacking then 2
                        // Bei bloßer Annäherung erst in der Nähe ausscheren.
                        elif d < 510.0 * 510.0 && Vec3.dot delta e.Velocity > 0.5 * sqrt (d * Vec3.lengthSq e.Velocity) then 1
                        else 0
                    // Bei Gleichstand im Heck helfen und einen begonnenen Anflug durchziehen.
                    let rank = struct (danger, i <> firingAt, sector = 2, i = s.CoverTarget, -d)
                    if danger > 0 && rank > best then
                        target <- i
                        best <- rank
        if target >= 0 && (target <> s.CoverTarget || protect) then
            let e = s.Enemies.[target]
            let sector = WraithShield.sector w.Rotation (e.Position - w.Position)
            if w.Shields.[sector] <= 0.0 then
                match sector with
                | 1 -> claireCall s "Rechts offen. Ich deck dich!"
                | 3 -> claireCall s "Links offen. Ich deck dich!"
                | 2 -> claireCall s "Schild weg! Ich nehm dein Heck!"
                | _ -> claireCall s "Vorne offen. Ich geh dazwischen!"
            elif firingAt >= 0 && target <> firingAt then claireCall s "Bleib dran, ich nehm den Zweiten!"
            elif sector = 2 then claireCall s "Ich nehm dir den vom Heck!"
            elif e.WraithVolleyUntil > s.BattleTime then claireCall s "Allez, den Schützen nehm ich!"
        s.ClaireReviewAt <- s.BattleTime + 0.35
        target

    /// Nach dem gemeinsamen Start öffnet Silex die Formation. Sie fliegt
    /// auf der Flanke und lässt der Wraith Platz zum Rollen und Abdrehen.
    let private updateClaire (s: PrologueState) (ally: AllyShip) dt =
        let w = s.Wraith
        let fraction = ally.Hull / ally.MaxHull
        let trailing = ally.Position - w.Position
        let distance = Vec3.length trailing
        let threatened = s.PursuerIdx >= 0
        let now = s.BattleTime
        let intent () =
            PilotPersonality.Claire.intent (w.Shield / w.MaxShield) (w.Hull / w.MaxHull) (Array.contains 0.0 w.Shields)
        if fraction < 0.5 || threatened then s.CoverTarget <- -1
        elif s.CoverTarget >= 0 then
            let bandit = s.Enemies.[s.CoverTarget]
            if not bandit.Alive || distance > 440.0 || now >= s.BreakUntil
               || Vec3.distanceSq ally.Position bandit.Position < 95.0 * 95.0 then
                s.CoverTarget <- -1
                s.BreakUntil <- now + 2.4
            else
                // Neue Bedrohungen im Anflug prüfen, bei Schildbruch sofort.
                let protect = s.ClaireIntent = PilotPersonality.Kind.Aggressive && intent () = PilotPersonality.Kind.Loyal
                if protect || now >= s.ClaireReviewAt then
                    let target = claireTarget s ally protect
                    if target >= 0 then s.CoverTarget <- target
                    if protect then s.ClaireIntent <- PilotPersonality.Kind.Loyal
        elif distance < 275.0 && now > s.BreakUntil then
            s.CoverTarget <- claireTarget s ally false
            if s.CoverTarget >= 0 then
                s.ClaireIntent <- intent ()
                s.BreakUntil <- now + 3.2
        if s.CoverTarget < 0 then s.ClaireIntent <- PilotPersonality.Kind.Standard

        if fraction < 0.2 then
            s.ClaireVelocity <- Quat.forward ally.Rotation * 2.5
            ally.Rotation <- Quat.integrateLocal ally.Rotation 0.012 0.0 0.06 dt
        else
            let speed = Vec3.length w.Velocity
            let course = if speed > 8.0 then w.Velocity / speed else Quat.forward w.Rotation
            let heading = Vec3.lerp s.WingHeading course (1.0 - exp (-1.6 * dt))
            s.WingHeading <- Vec3.normalize heading
            let axis = s.WingHeading
            let right = Vec3.normalize (Vec3.cross axis (if abs axis.Y < 0.97 then Vec3.unitY else Quat.up ally.Rotation))
            let up = Vec3.cross right axis
            let mutable pace = 165.0
            let mutable feed = w.Velocity
            let mutable slack = 0.0
            let desired =
                if fraction < 0.5 then
                    pace <- 46.0
                    feed <- Vec3.zero
                    v -240.0 80.0 -60.0
                elif threatened then
                    // Aus der Verfolgerlinie scheren und ihn vor die Wraith ziehen.
                    let phase = (now - 57.0) * 0.95
                    pace <- 235.0
                    w.Position + axis * 205.0 - right * (165.0 + 42.0 * cos phase) + up * (48.0 + 30.0 * sin phase)
                elif s.CoverTarget >= 0 then
                    let e = s.Enemies.[s.CoverTarget]
                    pace <- 205.0
                    // Von der aktuellen Flanke aus schießen. Auch bei Schildbruch
                    // bleibt die Bahn zwischen der Wraith und ihrem Ziel frei.
                    let cover = s.ClaireIntent = PilotPersonality.Kind.Loyal
                    let flank = if Vec3.dot trailing right > 0.0 then right else -right
                    let reach = if cover then 155.0 else 340.0
                    let run = limitLength reach (e.Position + e.Velocity * 0.75 - w.Position)
                    let width = if cover then 140.0 else 170.0
                    if not cover then feed <- Vec3.zero
                    w.Position + run + flank * max 35.0 (width - Vec3.dot run flank) + up * 52.0
                else
                    if distance > 260.0 || speed > 155.0 then pace <- 245.0
                    // Kleine Kurskorrekturen der Wraith muss sie nicht mitfliegen.
                    slack <- 24.0
                    w.Position - right * (170.0 + 0.1 * speed) - axis * 108.0 + up * 50.0
            let error = desired - ally.Position
            let mutable wanted = feed + (error - limitLength slack error) * 1.15
            // Bei kreuzenden Kursen schon vor der engsten Annäherung ausweichen.
            let relative = s.ClaireVelocity - w.Velocity
            let closest = clamp 0.0 1.25 (-Vec3.dot trailing relative / max 1.0 (Vec3.lengthSq relative))
            let miss = Vec3.mulAdd trailing relative closest
            if Vec3.lengthSq miss < 155.0 * 155.0 then
                let away = if Vec3.lengthSq miss > 1.0 then Vec3.normalize miss else up
                wanted <- wanted + away * (280.0 * (1.0 - Vec3.length miss / 155.0))
            // Im Drift liegt das Visier oft weit neben der Flugrichtung.
            let sight = Quat.forward w.Rotation
            let depth = Vec3.dot trailing sight
            if depth > 0.0 && depth < 440.0 then
                let lateral = trailing - sight * depth
                let clearance = 65.0 + depth * 0.16
                if Vec3.lengthSq lateral < clearance * clearance then
                    let escape = if Vec3.lengthSq lateral > 1.0 then Vec3.normalize lateral else Quat.up w.Rotation
                    wanted <- wanted + escape * (210.0 * (1.0 - Vec3.length lateral / clearance))
            let change = limitLength pace wanted - s.ClaireVelocity
            s.ClaireVelocity <- s.ClaireVelocity + limitLength (195.0 * dt) (change * (1.0 - exp (-3.5 * dt)))
            // Seitlich vorbeifliegen und dabei die Nase auf dem Vorhaltepunkt halten.
            let direction =
                if s.CoverTarget >= 0 then
                    let e = s.Enemies.[s.CoverTarget]
                    match leadTo silexLaser ally.Position e.Position e.Velocity with
                    | ValueSome aim -> aim - ally.Position
                    | ValueNone -> e.Position - ally.Position
                elif Vec3.lengthSq s.ClaireVelocity > 100.0 then s.ClaireVelocity
                else axis
            ally.Rotation <- Quat.slerp ally.Rotation (Quat.lookRotation direction up) (1.0 - exp (-5.0 * dt))
        ally.Position <- Vec3.mulAdd ally.Position s.ClaireVelocity dt

    let private updateEscalation (s: PrologueState) dt =
        let flagship = s.Allies.[int AllyKind.AllyOsmium]
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        if not s.EscalationStarted then
            s.EscalationStarted <- true
            // Der Bruch beginnt auf die Sekunde: wie im Drehbuch, plus erkämpfte Zeit.
            let planned = EscalationStart + s.Relief
            s.EscalationAt <- if s.BattleTime - dt < planned then planned else s.BattleTime
            s.BreachHull <- flagship.Hull
            s.FireFree <- true
            forceRadio s "prolog_17_osm_breach"
            flagship.FireCooldown <- infinity
            addBlast s (flagship.Position + v 0.0 34.0 -48.0) 2.2 95.0 0
            s.AudioCues.Add(CapitalExplode flagship.Position)
        let previous = s.EscalationTime
        s.EscalationTime <- previous + dt
        let crosses t = previous < t && s.EscalationTime >= t
        if flagship.Alive then
            flagship.Hull <- s.BreachHull * max 0.0 (1.0 - s.EscalationTime / (warningAt - 0.35))
        if crosses 1.8 || crosses 3.4 then
            let z = if previous < 1.8 then -85.0 else 76.0
            for x in [-32.0; 32.0] do
                addBlast s (flagship.Position + v x 8.0 z) 2.6 135.0 0
            flagship.HitFlash <- 1.0
            s.Shake <- max s.Shake 0.4
        if crosses (warningAt - 0.35) then
            flagship.Alive <- false
            flagship.Hull <- 0.0
            destroyHull s flagship.Position Vec3.zero flagship.Rotation 150.0 ShipBreakup.Hull.Capital ShipBreakup.Cause.Impact Vec3.zero
            addBlast s flagship.Position 3.0 660.0 1
            s.AudioCues.Add(CapitalExplode flagship.Position)
            s.Shake <- 0.95
        if crosses warningAt then queueRadio s "prolog_18_beryllium_lost"
        if crosses (lockAt - 0.2) && claire.Alive then
            claire.Alive <- false
            claire.Hull <- 0.0
            destroyHull s claire.Position s.ClaireVelocity claire.Rotation 9.0 ShipBreakup.Hull.Fighter ShipBreakup.Cause.Impact Vec3.zero
            s.AudioCues.Add(EnemyExplode(claire.Position, true))
        if crosses lockAt then
            s.MultiLock <- true
            queueRadio s "prolog_19_wraith_multilock"
        let finalAt = s.EscalationAt + (EscalationFinalHit - EscalationStart)
        if not s.FinalVolley && s.BattleTime >= finalAt - 0.8 then
            // Die Mehrfach-Aufschaltung feuert: Die Salve läuft sichtbar von allen Seiten
            // auf die Wraith zu und trifft gemeinsam.
            s.FinalVolley <- true
            let w = s.Wraith
            let mark = w.Position + w.Velocity * 0.8
            let mutable sent = 0
            for e in s.Enemies do
                if e.Alive && sent < 8 && Vec3.distanceSq e.Position w.Position < 1500.0 * 1500.0 then
                    sent <- sent + 1
                    let path = mark - e.Position
                    fireBolt s 2 e.Position path (Vec3.length path / 0.8) 0.01 1.1
            for i in sent .. 5 do
                let turn = float i * 1.05
                let from = mark + v (cos turn * 620.0) (180.0 * sin (turn * 1.7)) (sin turn * 620.0)
                fireBolt s 2 from (mark - from) (Vec3.distance mark from / 0.8) 0.01 1.1
            s.AudioCues.Add(EnemyLaser w.Position)
        if not s.FinalHitApplied && s.BattleTime >= finalAt then
            s.FinalHitApplied <- true
            addBlast s s.Wraith.Position 0.9 28.0 0
            addBlast s (s.Wraith.Position + Quat.right s.Wraith.Rotation * 4.0) 1.3 44.0 0
            triggerEmergencyJump s false

    // Rhodium hält sich zwischen dem gefährdeten Schiff und dem nächsten
    // Angreifer. Claires Verfolger gehört zunächst der Wraith.
    let private nearestThreat (s: PrologueState) (ward: Vec3) =
        let mutable nearest = -1
        let mutable distance = infinity
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && (i <> s.PursuerIdx || s.BattleTime >= 65.0) then
                let d = Vec3.distanceSq e.Position ward
                if d < distance then
                    nearest <- i
                    distance <- d
        nearest

    let private cover (ally: AllyShip) (ward: Vec3) distance (threat: Vec3) dt =
        let axis = Vec3.normalize (threat - ward)
        let delta = ward + axis * distance - ally.Position
        ally.Position <- ally.Position + Vec3.normalize delta * min (Vec3.length delta) (118.0 * dt)
        if Vec3.lengthSq axis > 0.0 then
            ally.Rotation <- Quat.slerp ally.Rotation (Quat.lookRotation axis Vec3.unitY) (1.0 - exp (-5.0 * dt))

    let private allyRadius kind =
        match kind with
        | AllyKind.AllyOsmium -> 43.0
        | AllyKind.AllyWolfram -> 28.0
        | AllyKind.AllyIridium -> 20.0
        | AllyKind.AllyRhodium -> 11.0
        | _ -> 7.5

    let private hitAlly (s: PrologueState) (ally: AllyShip) damage heavy direction =
        ally.HitFlash <- 1.0
        // Die Durchbrüche bei Osmium und Claire folgen ihren Funksequenzen.
        match ally.Kind with
        | AllyKind.AllyOsmium | AllyKind.AllyBeryllium -> ()
        | _ ->
            let floor =
                match ally.Kind with
                // Der Brechkopf steht bis zum Bruch, auch wenn er brennt.
                | AllyKind.AllyWolfram when not s.EscalationStarted -> 1.0
                | AllyKind.AllyNiob when not s.Wave3Spawned -> 1.0
                // „Begleitschlepper kampfunfähig“: Die Iridium treibt, sie platzt nicht.
                // Bis TARIFF-04 es meldet, hält sie noch Kurs.
                | AllyKind.AllyIridium -> ally.MaxHull * (if staged s BeatTugDown then 0.12 else 0.3)
                | _ -> 0.0
            ally.Hull <- max floor (ally.Hull - damage)
            if ally.Hull <= 0.0 then
                ally.Alive <- false
                let radius = allyRadius ally.Kind
                let hull = if radius > 10.0 then ShipBreakup.Hull.Heavy else ShipBreakup.Hull.Fighter
                let effect = if heavy then ShipBreakup.Cause.Battery else ShipBreakup.Cause.Hostile
                destroyHull s ally.Position Vec3.zero ally.Rotation radius hull effect direction
                s.AudioCues.Add(EnemyExplode(ally.Position, false))

    /// Eine Funkzeile ist zu hören, sobald sie läuft oder gelaufen ist.
    let private heard (s: PrologueState) id =
        let mutable waiting = false
        for cue in s.RadioQueue do
            if cue.Id = id then waiting <- true
        s.TriggeredRadio.Contains id && not waiting

    /// Eine Funkzeile gilt als Befehl, sobald sie ausgesprochen ist.
    let private spoken (s: PrologueState) id =
        heard s id
        && (match s.ActiveRadio with
            | Some active -> active.Cue.Id <> id
            | None -> true)

    let private flightIndex (s: PrologueState) (id: int) =
        let mutable found = -1
        for i in 0 .. s.Flights.Count - 1 do
            if s.Flights.[i].Id = id then found <- i
        found

    /// Druck auf das Flaggschiff in Hüllenpunkten je Sekunde: der Grunddruck der
    /// Rotten und dazu jedes schwere Schiff, das noch feuert.
    let flagshipStrain (s: PrologueState) =
        let mutable rate = 2.0
        for e in s.Enemies do
            if e.Alive then
                match e.Kind with
                | AetherKind.KindServal -> rate <- rate + 0.2
                | AetherKind.KindGepard -> rate <- rate + 0.4
                | AetherKind.KindPanther | AetherKind.KindSmilodon ->
                    let pressure = if e.Kind = AetherKind.KindPanther then 0.35 else 1.1
                    if not (disabled e CapitalPart.Beam) then rate <- rate + pressure * 0.75
                    if not (disabled e CapitalPart.Guns) then rate <- rate + pressure * 0.25
                | _ -> ()
        rate

    // FTA-Doktrin: Die nächste Besatzung schießt genau den Bolzen ab, der die Wraith
    // wirklich treffen würde. Nach Schildbruch gibt sie auch ihre Reserve her und
    // fällt danach länger aus.
    let private ftaCover (s: PrologueState) (b: PrologueBolt) =
        let w = s.Wraith
        let now = s.BattleTime
        let emergency = now < s.CoverReady
        if emergency && (now < s.ReserveReady || w.Shields.[WraithShield.sector w.Rotation (w.Velocity - b.Velocity)] > 0.0) then false
        else
            let ahead = b.Position + (b.Velocity - w.Velocity) * (min 0.32 b.Life)
            if not (segSphereHit b.Position ahead w.Position WraithHitRadius) then false
            else
                let mutable guard = -1
                let mutable nearest = 780.0 * 780.0
                for i in 0 .. s.Allies.Length - 1 do
                    let ally = s.Allies.[i]
                    if ally.Alive && ally.Hull > ally.MaxHull * 0.2 then
                        let d = Vec3.distanceSq ally.Position b.Position
                        if d < nearest then
                            nearest <- d
                            guard <- i
                if guard < 0 then false
                else
                    s.CoverOrigin <- s.Allies.[guard].Position
                    s.CoverImpact <- b.Position
                    s.CoverFlash <- 0.16
                    s.CoverSaves <- s.CoverSaves + 1
                    if guard = int AllyKind.AllyBeryllium && s.Allies.[guard].Hull >= 0.5 * s.Allies.[guard].MaxHull then
                        claireCall s "Den hab ich dir abgefangen, Banshee!"
                    s.CoverReady <- now + (if emergency then 6.0 else 2.4)
                    if emergency then s.ReserveReady <- now + 16.0
                    s.AudioCues.Add(FtaIntercept s.CoverOrigin)
                    addBlast s b.Position 0.25 7.0 2
                    true

    /// So lange gehört der Luftraum dem Zweikampf. Wer ihn nicht entscheidet, bekommt die
    /// Sonderposten-Rotte dazu: Das Duell hat eine Frist.
    let private duelGrace = 60.0
    let private duelHolds (s: PrologueState) = s.Duel = 1 && s.BattleTime < s.DuelAt + duelGrace

    let private startRun (s: PrologueState) (f: AetherFlight) (primary: Vec3) (ordered: bool) =
        s.Runs <- s.Runs + 1
        // In Welle 1 gilt jeder dritte Anlauf der Wraith, danach jeder zweite.
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        // Die Sturzschwärme bleiben an Claires Flügel, bis die Feuerlinie eintrifft.
        if f.OnWing && (s.Wave2Spawned || not claire.Alive || s.EscalationStarted) then f.OnWing <- false
        // Während des Zweikampfs lassen die übrigen Rotten die Wraith in Ruhe.
        f.OnWraith <-
            not f.OnWing
            && (f.Hunt || s.EscalationStarted || (not (duelHolds s) && (ordered || s.Runs % (if s.Wave >= 2 then 2 else 3) = 0)))
        f.Pass <-
            if f.OnWing then passOffset f.Position claire.Position f.Side 2
            elif f.OnWraith then passOffset f.Position s.Wraith.Position f.Side 1
            else passOffset f.Position primary f.Side 0
        f.Leg <- 0
        f.LegTime <- 0.0
        f.Volley <- 0.5

    // Anlauf in Formation, Salve im gemeinsamen Takt, knapp am Ziel vorbei,
    // abdrehen und im Sammelraum der zweiten Linie neu ordnen.
    let private updateFlight (s: PrologueState) (f: AetherFlight) (primary: Vec3) dt =
        let w = s.Wraith
        if s.EscalationStarted then
            f.Held <- false
            f.OnWraith <- true
            f.OnWing <- false
        let target =
            if f.OnWraith then w.Position
            elif f.OnWing then s.Allies.[int AllyKind.AllyBeryllium].Position
            else primary
        f.LegTime <- f.LegTime + dt
        f.Fire <- false
        match f.Leg with
        | 0 ->
            let toTarget = target - f.Position
            // Ein Vorhaltebogen schneidet den Flugweg, statt einem querenden
            // Jäger bis zum nächsten Sammelpunkt hinterherzulaufen.
            let leadTime = min 2.4 (Vec3.length toTarget / (f.Speed + 50.0))
            let track = if f.OnWraith then w.Velocity elif f.OnWing then s.ClaireVelocity else Vec3.zero
            f.Waypoint <- target + f.Pass + track * leadTime
            f.Volley <- f.Volley - dt
            if f.Volley <= 0.0 && Vec3.lengthSq toTarget < 660.0 * 660.0 && Vec3.dot f.Heading toTarget > 0.64 * Vec3.length toTarget then
                f.Volley <- if f.Kind = AetherKind.KindCaracal then 0.9 else 1.25
                f.Fire <- true
            let rest = f.Waypoint - f.Position
            let left = Vec3.length rest
            if left < 110.0 || (left < 420.0 && Vec3.dot f.Heading rest < 0.0) || f.LegTime > 16.0 then
                f.Leg <- 1
                f.LegTime <- 0.0
                f.Waypoint <- f.Position + f.Heading * (if f.OnWraith || f.OnWing then 420.0 else 640.0) + Vec3.unitY * (f.Side * 140.0)
        | 1 ->
            if Vec3.distanceSq f.Position f.Waypoint < 130.0 * 130.0 || f.LegTime > 7.0 then
                if f.OnWing || (f.OnWraith && (f.Hunt || s.EscalationStarted)) then startRun s f primary false
                else
                    f.Leg <- 2
                    f.LegTime <- 0.0
        | _ ->
            let lane = float (f.Id % 3)
            let anchor = fleetCenter + v (f.Side * (360.0 + 170.0 * lane)) (170.0 + 45.0 * lane) -SecondLine
            let radial = Vec3(f.Position.X - anchor.X, 0.0, f.Position.Z - anchor.Z)
            let near = Vec3.length radial
            if not f.Held && (near < 240.0 || f.LegTime > 16.0) then startRun s f primary false
            elif near < 260.0 && near > 1.0 then
                // Die Reserve kreist, bis eine Lücke frei wird.
                let dir = radial / near
                f.Waypoint <- anchor + Vec3(dir.X * 0.8 - dir.Z * 0.6, 0.0, dir.X * 0.6 + dir.Z * 0.8) * 200.0
            else f.Waypoint <- anchor
        let desired = f.Waypoint - f.Position
        if Vec3.lengthSq desired > 1.0 then
            let aim = Vec3.normalize desired
            // Auch auf exaktem Gegenkurs bleibt die Kurve endlich. Reines
            // Mischen entgegengesetzter Richtungen flog hier geradeaus weiter.
            let alignment = clamp -1.0 1.0 (Vec3.dot f.Heading aim)
            let turn = (if f.Hunt then 1.7 else 1.25) * dt
            if alignment > cos turn then f.Heading <- aim
            else
                let normal = Vec3.cross f.Heading aim
                let axis =
                    if Vec3.lengthSq normal > 1e-8 then Vec3.normalize normal
                    elif abs f.Heading.Y > 0.9 then Vec3.unitX
                    else Vec3.unitY * f.Side
                f.Heading <- Vec3.normalize (Quat.rotateVec3 (Quat.fromAxisAngle axis turn) f.Heading)
        f.Position <- f.Position + f.Heading * (f.Speed * dt)

    let private advance (e: PrologueEnemy) (station: Vec3) dt =
        let delta = station - e.Position
        let dist = Vec3.length delta
        let wanted =
            if dist > 1.0 && not (disabled e CapitalPart.Drive) then delta * (min e.Speed (dist * 0.8) / dist)
            else Vec3.zero
        e.Velocity <- Vec3.lerp e.Velocity wanted (min 1.0 (dt * 1.6))
        e.Position <- e.Position + e.Velocity * dt

    let private pursue (e: PrologueEnemy) (post: Vec3) (limit: float) dt =
        let chase = (post - e.Position) * 1.6
        let len = Vec3.length chase
        let wanted = if len > limit then chase * (limit / len) else chase
        e.Velocity <- Vec3.lerp e.Velocity wanted (min 1.0 (dt * 3.0))
        e.Position <- e.Position + e.Velocity * dt
        if Vec3.lengthSq e.Velocity > 4.0 then
            e.Rotation <- Quat.lookRotation (Vec3.normalize e.Velocity) Vec3.unitY

    // Hauptbatterie auf einen FTA-Rumpf. Liefert, ob der Strahl in diesem Schritt brennt.
    let private fireBattery (s: PrologueState) (e: PrologueEnemy) (beam: BeamState) (ship: AllyShip) (spot: Vec3) dt =
        let mount =
            match e.BeamMount with
            | Some (point, _) -> point
            | None -> Vec3.zero
        beam.Emitter <- e.Position + Quat.rotateVec3 e.Rotation mount
        let target = ship.Position + Quat.rotateVec3 ship.Rotation spot
        let offset = target - beam.Emitter
        let distance = Vec3.length offset
        if beam.Charge <= 0.0 then beam.Axis <- Vec3.normalize offset
        let power =
            if Beam.inCone beam offset distance then Beam.power beam.Profile distance
            else 0.0
        if power > 0.0 then
            // Der Strahl endet an der Außenhaut, nicht im Schiffsinneren.
            let hull = allyHull ship.Kind
            let dir = offset / distance
            let mutable reach = max 0.0 (distance - 240.0)
            let mutable found = false
            while not found && reach < distance do
                if insideHull hull ship.Position ship.Rotation (beam.Emitter + dir * reach) 0.0 then found <- true
                else reach <- reach + 4.0
            beam.Impact <- beam.Emitter + dir * (min reach distance)
        let exposure = Beam.advance beam power dt
        if exposure > 0.0 then
            ship.HitFlash <- 1.0
            s.BatteryHits <- s.BatteryHits + 1
            if s.BatteryHits % 4 = 0 then
                addBlast s beam.Impact 0.8 24.0 0
                s.AudioCues.Add(HullHit(beam.Impact, false))
        exposure > 0.0

    let private bounce (s: PrologueState) (depth: float) (normal: Vec3) =
        let w = s.Wraith
        w.Position <- w.Position + normal * depth
        let closing = -(Vec3.dot w.Velocity normal)
        if closing > 0.0 then
            w.Velocity <- w.Velocity + normal * (closing * 1.35)
            if closing > 22.0 && s.BattleTime >= s.BumpAt then
                s.BumpAt <- s.BattleTime + 0.45
                scrape s (min 45.0 (closing * 0.22)) (w.Position - normal * 4.5)

    // ---- Zweikampf: VOLLZUG-01 ---------------------------------------------------------
    // Nach dem Abschreibungsbefehl von AUDIT-09 kommt eine einzelne Maschine nur für die
    // Wraith. Der Luftraum gehört so lange den beiden: Die Rotten lassen die Wraith in
    // Ruhe, bis einer von beiden fällt, die Frist abläuft oder die Osmium bricht.
    let private aceHull = 210.0
    /// Sekunden nach einem Ausbruch, in denen VOLLZUG-01 nicht erneut ausweicht.
    let private aceWindow = 3.0

    let private startDuel (s: PrologueState) =
        if s.Duel = 0 && not s.EscalationStarted then
            let w = s.Wraith
            // Von vorn oben, noch außerhalb jeder Waffenreichweite.
            let pos = w.Position + Quat.rotateVec3 w.Rotation (v 180.0 140.0 -780.0)
            let dir = Vec3.normalize (w.Position - pos)
            let ace =
                { createEnemy AetherKind.KindOcelot AetherRole.Ace -1 0 Vec3.zero pos with
                    Name = "AETHER VOLLZUG-01"
                    Hull = aceHull
                    MaxHull = aceHull
                    Speed = 150.0
                    Damage = 8.0 }
            ace.Rotation <- Quat.lookRotation dir Vec3.unitY
            ace.Velocity <- dir * ace.Speed
            ace.FireCooldown <- 2.0
            s.AceIdx <- s.Enemies.Count
            s.Enemies.Add ace
            s.Duel <- 1
            s.DuelAt <- s.BattleTime
            s.DuelNote <- 6.0
            s.AceMode <- 0
            s.AceTimer <- 0.0
            s.AceSighted <- 0.0
            s.AceBurst <- 0
            s.TargetIdx <- s.AceIdx

    /// Dreht eine Flugrichtung höchstens um den Winkel `step` auf das Ziel zu.
    let private turnToward (heading: Vec3) (aim: Vec3) (step: float) =
        if Vec3.dot heading aim > cos step then aim
        else
            let normal = Vec3.cross heading aim
            let axis =
                if Vec3.lengthSq normal > 1e-8 then Vec3.normalize normal
                elif abs heading.Y > 0.9 then Vec3.unitX
                else Vec3.unitY
            Vec3.normalize (Quat.rotateVec3 (Quat.fromAxisAngle axis step) heading)

    // Eine abgefeuerte Salve bleibt für ihre geschätzte Flugzeit die akutere Gefahr.
    let private noteVolley (s: PrologueState) (e: PrologueEnemy) speed life =
        e.WraithVolleyUntil <- s.BattleTime + min life (Vec3.distance e.Position s.Wraith.Position / speed)

    let private contactGap (e: PrologueEnemy) = e.Radius * 0.55 + 4.5

    let private avoidWraith (w: WraithCraft) (e: PrologueEnemy) =
        if e.Kind >= AetherKind.KindServal || e.Speed <= 0.0 then ValueNone
        else
            let time = CombatThreat.shipTime e.Position e.Velocity w.Position w.Velocity (contactGap e + 8.0) 0.85
            if time < infinity then
                ValueSome (CombatThreat.passDirection (w.Position - e.Position) (w.Velocity - e.Velocity) time)
            else ValueNone

    /// Anlauf von vorn, abdrehen, ins Heck setzen, Feuerstöße aus dem Heck. Hat die
    /// Wraith ihn im Visier oder trifft sie ihn, bricht er in wechselnde Richtungen aus.
    let private updateAce (s: PrologueState) (e: PrologueEnemy) (veiled: bool) escape dt =
        let w = s.Wraith
        let wf = Quat.forward w.Rotation
        let delta = w.Position - e.Position
        let range = max 1.0 (Vec3.length delta)
        let toW = delta / range
        let speed0 = Vec3.length e.Velocity
        let heading = if speed0 > 1.0 then e.Velocity / speed0 else Quat.forward e.Rotation
        let hurt = e.Hull < e.MaxHull * 0.35
        let side =
            let flat = Vec3.cross heading Vec3.unitY
            if Vec3.lengthSq flat > 1e-4 then Vec3.normalize flat else Vec3.unitX
        let lead =
            let t = Ballistics.interceptTime delta.X delta.Y delta.Z w.Velocity.X w.Velocity.Y w.Velocity.Z 330.0
            if t > 0.0 && t < 3.0 then Vec3.normalize (delta + w.Velocity * t) else toW
        let enter mode =
            s.AceMode <- mode
            s.AceTimer <- 0.0
        s.AceTimer <- s.AceTimer + dt
        s.AceGuard <- max -9.0 (s.AceGuard - dt)
        // Im Visier: vor der Nase der Wraith, in Reichweite, und er zeigt ihr nicht die Stirn.
        let sighted = range < 460.0 && Vec3.dot wf toW < -0.955 && Vec3.dot heading toW < 0.55
        // Nach jedem Ausbruch fliegt er kurz sein Programm weiter, ohne zu reagieren:
        // das Schussfenster der Wraith.
        s.AceSighted <-
            if s.AceSighted < 0.0 then min 0.0 (s.AceSighted + dt)
            elif sighted then s.AceSighted + dt
            else max 0.0 (s.AceSighted - dt * 2.0)
        if s.AceMode <> 4 && s.AceSighted > 0.4 then
            s.AceSighted <- 0.0
            s.AceJink <- -s.AceJink
            enter 4
        let mutable aim = toW
        let mutable speed = e.Speed
        let mutable rate = if hurt then 1.05 else 1.3
        let mutable fire = false
        match s.AceMode with
        | 0 ->
            aim <- lead
            fire <- range < 620.0 && Vec3.dot heading lead > 0.985
            if range < 120.0 then
                s.AceJink <- -s.AceJink
                enter 1
            elif s.AceTimer > 9.0 && not hurt then enter 2
        | 1 ->
            // Am Ziel vorbei, hochziehen und Abstand gewinnen.
            aim <- Vec3.normalize (heading + side * (0.9 * s.AceJink) + Vec3.unitY * 0.55)
            speed <- if s.AceGuard > 0.0 then 250.0 else 185.0
            if s.AceTimer > (if hurt then 2.6 else 1.9) then enter (if hurt then 0 else 2)
        | 2 ->
            let post = w.Position - wf * 170.0 + Quat.up w.Rotation * 22.0
            let toPost = post - e.Position
            let gap = Vec3.length toPost
            if gap > 1.0 then aim <- toPost / gap
            speed <- 190.0
            rate <- rate + 0.2
            if gap < 150.0 && Vec3.dot heading wf > 0.35 then
                s.AceTailTime <- 0.0
                enter 3
            elif s.AceTimer > 8.0 then enter 0
        | 3 ->
            aim <- lead
            speed <- clamp 70.0 235.0 (Vec3.length w.Velocity + (range - 150.0) * 0.9)
            fire <- range < 520.0 && Vec3.dot heading lead > 0.988
            s.AceTailTime <- s.AceTailTime + dt
            if Vec3.dot wf toW < 0.2 || range > 480.0 then enter 2
            elif s.AceTimer > 7.0 then
                // Er lässt ab und holt neu aus: eine Atempause für die Wraith.
                s.AceJink <- -s.AceJink
                enter 1
        | _ ->
            let flip = if int (s.AceTimer / 0.85) % 2 = 0 then s.AceJink else -s.AceJink
            aim <- Vec3.normalize (heading * 0.5 + side * flip + Vec3.unitY * (0.45 * flip))
            speed <- 195.0
            rate <- 1.75
            if s.AceTimer > 2.6 then
                s.AceSighted <- -aceWindow
                enter (if hurt then 0 else 2)
        // Im Schussfenster fängt er die Maschine erst wieder ab: träger und langsamer.
        if s.AceSighted < 0.0 && s.AceMode <> 3 then
            rate <- rate * 0.5
            speed <- min speed 160.0
        match escape with
        | ValueSome axis -> aim <- axis
        | ValueNone -> ()
        let next = turnToward heading aim (rate * dt)
        let pace = speed0 + clamp (-70.0 * dt) (90.0 * dt) (speed - speed0)
        e.Velocity <- next * pace
        e.Position <- e.Position + e.Velocity * dt
        // Schräglage in die Kurve.
        let lateral = aim - next * Vec3.dot aim next
        let roof = Vec3.unitY + lateral * 1.6
        if abs next.Y < 0.97 then
            e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation next (Vec3.normalize roof)) (1.0 - exp (-9.0 * dt))
        if veiled || ValueOption.isSome escape then s.AceBurst <- 0
        elif s.AceBurst > 0 then
            if e.FireCooldown <= 0.0 then
                s.AceBurst <- s.AceBurst - 1
                e.FireCooldown <- if s.AceBurst > 0 then 0.13 elif s.AceMode = 3 then 1.25 else 1.7
                let scatter = side * (0.014 * sin (s.BattleTime * 91.0)) + Vec3.unitY * (0.014 * cos (s.BattleTime * 57.0))
                fireBolt s 2 (e.Position + next * 6.0) (lead + scatter) 330.0 e.Damage 2.4
                noteVolley s e 330.0 2.4
                s.AudioCues.Add(EnemyLaser e.Position)
        elif fire && e.FireCooldown <= 0.0 then s.AceBurst <- 3

    /// Bilanz des Gefechts für das Protokoll und den Abspann.
    let tally (s: PrologueState) =
        let held = int s.BattleTime
        let duel =
            match s.Duel with
            | 2 -> " · DUELL GEWONNEN"
            | 3 -> " · DUELL VERLOREN"
            | 4 -> " · DUELL OFFEN"
            | _ -> ""
        sprintf "%d ABSCHÜSSE · %d SCHWERE%s · VERBAND %d:%02d GEHALTEN" s.Kills s.HeavyKills duel (held / 60) (held % 60)

    /// Das Wrack bestätigt den Verlust von B-2. Claires Schicksal bleibt offen.
    let flightLog (s: PrologueState) =
        if s.Allies.[int AllyKind.AllyBeryllium].Alive then tally s
        else tally s + " · SILEX VERMISST"

    /// Das Ziel aus dem letzten KI-Schritt. Ein aktiver Abwehrstrahl hat Vorrang.
    let enemyObjective (s: PrologueState) (e: PrologueEnemy) : string =
        if not e.Alive || s.Phase <> Battle then "—"
        elif e.Objective = "WRAITH" && s.BattleTime < s.VeilUntil then "—"
        else e.Objective

    /// Feuergeschehen vor Entfernung. Bei Gleichstand bleibt die Reihenfolge stabil.
    let pickAttacker (s: PrologueState) : int =
        let mutable best = -1
        let mutable priority = -1
        let mutable nearest = infinity
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if enemyObjective s e = "WRAITH" then
                let danger =
                    match e.BeamMount with
                    | Some (_, beam) when beam.Firing -> 3
                    | Some (_, beam) when beam.Charge > 0.0 -> 2
                    | _ when e.WraithVolleyUntil > s.BattleTime || (e.Role = AetherRole.Ace && s.AceBurst > 0) -> 2
                    | _ -> 1
                let distance = Vec3.distanceSq e.Position s.Wraith.Position
                if danger > priority || (danger = priority && distance < nearest) then
                    best <- i
                    priority <- danger
                    nearest <- distance
        best

    let private stepBattle (s: PrologueState) (ctrl: PrologueInput) camera (dt: float) =
        let previousTime = s.BattleTime
        s.BattleTime <- s.BattleTime + dt
        let w = s.Wraith
        w.PrevPosition <- w.Position
        w.PrevRotation <- w.Rotation
        w.HitFlash <- max 0.0 (w.HitFlash - dt * 3.5)
        w.DamageFlash <- max 0.0 (w.DamageFlash - dt * 2.2)
        if s.MarkTimer > 0.0 then s.MarkTimer <- max 0.0 (s.MarkTimer - dt)
        if s.DuelNote > 0.0 then s.DuelNote <- max 0.0 (s.DuelNote - dt)
        if s.ReliefTimer > 0.0 then s.ReliefTimer <- max 0.0 (s.ReliefTimer - dt)
        if s.CoverFlash > 0.0 then s.CoverFlash <- max 0.0 (s.CoverFlash - dt)

        // Schild-Erholung
        w.ShieldFlash <- max 0.0 (w.ShieldFlash - dt)
        // Der Gesamtwert der Wraith ist ein Getter über die vier Felder.
        // Eine Zuweisung an w.Shield würde die Verteilung zurücksetzen.
        let regen = 24.0 * CombatCore.rate w.Power CombatCore.Priority.Shields
        CombatCore.recharge w.Shields true w.Shield w.MaxShield w.ShieldDelay regen dt |> ignore
        w.ShieldDelay <- max 0.0 (w.ShieldDelay - dt)

        // Welle-1-Funk nach kurzem Gefechtseinstieg + Claires Story-Bogen
        if s.BattleTime >= 6.0 then queueRadio s "prolog_06_rhodium_swarms"
        if s.BattleTime >= 11.5 then queueRadio s "prolog_07_beryllium_wing"
        // Ein Abfangjäger kreuzt von vorn in Claires Flugbahn.
        // Der Kaffeespruch folgt seinem Abschuss, nie einem bloßen Timer.
        if s.BattleTime >= 57.0 && s.PursuerIdx = -1 && not s.Wave2Spawned && not (s.TriggeredRadio.Contains "prolog_07b_beryllium_banter") then
            let pos = w.Position + Quat.rotateVec3 w.Rotation (v -135.0 52.0 -485.0)
            s.PursuerIdx <- s.Enemies.Count
            s.OfferPursuer <- true
            let attacker = createEnemy AetherKind.KindMargay AetherRole.Pursuer -1 0 Vec3.zero pos
            let intercept = Vec3.normalize (s.Allies.[int AllyKind.AllyBeryllium].Position - pos)
            attacker.Rotation <- Quat.lookRotation intercept Vec3.unitY
            attacker.Velocity <- intercept * attacker.Speed
            s.Enemies.Add attacker
        if s.BattleTime >= 66.0 then queueRadio s "prolog_08_niob_salvo"

        // Mindestzeiten verhindern, dass schnelle Abschüsse den Funk überholen.
        if not s.Wave2Spawned && (s.BattleTime >= 84.0 || (s.BattleTime >= 74.0 && s.Kills >= 4)) then
            s.PursuerIdx <- -1
            s.OfferPursuer <- false
            spawnWave s 2
        if s.Wave2Spawned && (s.BattleTime >= 119.0 || (s.BattleTime >= 108.0 && s.Kills >= 6)) then
            queueRadio s "prolog_12b_beryllium_hit"
        if s.Wave2Spawned && not s.Wave3Spawned && spoken s "prolog_12b_beryllium_hit" then
            queueRadio s "prolog_12c_bora_malfunction"
        if not s.Wave3Spawned && (s.BattleTime >= 145.0 || (s.BattleTime >= 130.0 && s.Kills >= 10)) then
            spawnWave s 3
        if s.Wave3Spawned && not s.EscalationStarted && spoken s "prolog_16_niob_wolfram_burning" then
            queueRadio s "prolog_16a_bollwerk_flee"
        // Silex' Notruf wartet auf Hagel und Brenner, bleibt aber rechtzeitig vor dem Kapitulations-Block.
        if s.Wave3Spawned && staged s BeatBowCut && spoken s "prolog_16a_bollwerk_flee"
           && (s.BattleTime >= 185.0 || (s.BattleTime >= 166.0 && s.Kills >= 12) || not s.EscalationStarted) then
            queueRadio s "prolog_16b_beryllium_trapped"
        if s.Wave3Spawned && not s.EscalationStarted && spoken s "prolog_16b_beryllium_trapped" then
            queueRadio s "prolog_16c_kranich_surrender"
            queueRadio s "prolog_16d_aether_reject"
            queueRadio s "prolog_16e_hagel_panic"

        // AUDIT-09 schreibt die Wraith ab. Ab jetzt hält die Feuerleitung
        // vor, und eine eigene Rotte bleibt an der Wraith.
        if not s.Marked && spoken s "prolog_12_aether_audit_writeoff" then
            s.Marked <- true
            s.MarkTimer <- 6.0
            s.HunterAt <- s.BattleTime
            startDuel s
        // „Feuer frei“: Erst danach brennen die Hauptbatterien.
        if not s.FireFree && spoken s "prolog_15_aether_smilodon" then s.FireFree <- true

        // Bestand zählen und leere Rotten streichen.
        for f in s.Flights do f.Seen <- 0
        let alive = Array.zeroCreate<int> 7
        let mutable wings = 0
        let mutable hunters = 0
        let mutable lineAlive = 0
        for e in s.Enemies do
            if e.Alive then
                alive.[int e.Kind] <- alive.[int e.Kind] + 1
                match e.Role with
                | AetherRole.Wing | AetherRole.Hunter ->
                    if e.Role = AetherRole.Wing then wings <- wings + 1 else hunters <- hunters + 1
                    let fi = flightIndex s e.Flight
                    if fi >= 0 then s.Flights.[fi].Seen <- s.Flights.[fi].Seen + 1
                | AetherRole.Line -> lineAlive <- lineAlive + 1
                | _ -> ()
        for i = s.Flights.Count - 1 downto 0 do
            if s.Flights.[i].Seen = 0 then s.Flights.RemoveAt i

        let flagship = s.Allies.[int AllyKind.AllyOsmium]
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        let iridium = s.Allies.[int AllyKind.AllyIridium]
        // In Welle 2 gilt die Linie der Iridium, bis sie kampfunfähig treibt.
        let coverTug = s.Wave = 2 && iridium.Alive && iridium.Hull > iridium.MaxHull * 0.15
        let primary = if coverTug then iridium.Position else flagship.Position
        let primaryName = if coverTug then "KRANICH" else "MERIAN"
        // Durchbruch: Die Wraith steht vor der Feuerlinie.
        let breakthrough = s.Wave2Spawned && w.Position.Z < fleetCenter.Z - GunLine + 620.0

        // ---- Gefechtsmomente: Funk und Geschehen greifen ineinander ----
        if not (staged s BeatFlank) && heard s "prolog_03_wolfram_flank" then stage s BeatFlank
        if not (staged s BeatDive) && heard s "prolog_06_rhodium_swarms" then
            stage s BeatDive
            // „Zwei Schwärme von oben“: Sie stürzen auf Claire und ihren Flügelmann.
            if claire.Alive && not s.Wave2Spawned then
                for side in [ -1.0; 1.0 ] do
                    let pos = claire.Position + v (side * 340.0) 900.0 -900.0
                    spawnFlightAt s AetherKind.KindMargay 4 pos claire.Position false false
                    let f = s.Flights.[s.Flights.Count - 1]
                    f.OnWing <- true
                    f.Pass <- passOffset pos claire.Position f.Side 2
        if not (staged s BeatSalvo) && heard s "prolog_08_niob_salvo" then
            stage s BeatSalvo
            let niob = s.Allies.[int AllyKind.AllyNiob]
            if niob.Alive then
                // Vier Außenlasten auf die vier nächsten Maschinen.
                let picked = ResizeArray<int>()
                for _ in 1 .. 4 do
                    let mutable best = -1
                    let mutable nearest = 1500.0 * 1500.0
                    for i in 0 .. s.Enemies.Count - 1 do
                        let e = s.Enemies.[i]
                        if e.Alive && e.Radius < 20.0 && not (picked.Contains i) then
                            let d = Vec3.distanceSq e.Position niob.Position
                            if d < nearest then
                                nearest <- d
                                best <- i
                    if best >= 0 then
                        picked.Add best
                        let e = s.Enemies.[best]
                        let lead = e.Position + e.Velocity * (sqrt nearest / 420.0)
                        fireBolt s 1 niob.Position (lead - niob.Position) 420.0 60.0 4.0
                if picked.Count > 0 then s.AudioCues.Add(AllyLaser niob.Position)
        // Der erste Treffer der Drohnen reißt den Backbordtank der Iridium auf.
        let tankHit () =
            stage s BeatTankHit
            if iridium.Alive then
                iridium.Hull <- max (iridium.MaxHull * 0.3) (iridium.Hull - iridium.MaxHull * 0.15)
                iridium.HitFlash <- 1.0
                addBlast s (iridium.Position + Quat.rotateVec3 iridium.Rotation (v -17.0 5.0 22.0)) 1.1 58.0 0
                s.AudioCues.Add(EnemyExplode(iridium.Position, false))
            queueRadio s "prolog_09_iridium_hit"
            queueRadio s "prolog_10_osm_shields"
            queueRadio s "prolog_11_aether_tariff_id"
            queueRadio s "prolog_12_aether_audit_writeoff"
        if s.Wave2Spawned && not (staged s BeatTankHit) && (s.BattleTime >= s.WaveAt + 14.0 || s.Wave3Spawned) then tankHit ()
        if not (staged s BeatTurnAway) && heard s "prolog_10_osm_shields" then stage s BeatTurnAway
        // Die erste Salve nach Reyes' Befehl nimmt der Iridium den Schub.
        if staged s BeatTankHit && not (staged s BeatTugDown) && spoken s "prolog_10_osm_shields"
           && int (s.BattleTime / 2.5) > int (previousTime / 2.5) then
            stage s BeatTugDown
            if iridium.Alive then
                iridium.Hull <- iridium.MaxHull * 0.12
                iridium.HitFlash <- 1.0
                addBlast s (iridium.Position + Quat.rotateVec3 iridium.Rotation (v 0.0 6.0 34.0)) 1.4 76.0 0
                s.AudioCues.Add(EnemyExplode(iridium.Position, true))
                s.Shake <- max s.Shake 0.2
        if not (staged s BeatClaireHit) && heard s "prolog_12b_beryllium_hit" then
            stage s BeatClaireHit
            if claire.Alive then
                claire.HitFlash <- 1.0
                claire.Hull <- claire.MaxHull * 0.45
                addBlast s claire.Position 0.85 26.0 0
        if not (staged s BeatClaireTrapped) && heard s "prolog_16b_beryllium_trapped" then
            stage s BeatClaireTrapped
            if claire.Alive then
                claire.HitFlash <- 1.0
                claire.Hull <- claire.MaxHull * 0.18
                addBlast s claire.Position 1.0 32.0 0
        // Nach „Feuer frei“ schneiden die Panther erst den Bug der Wolfram ab.
        if s.FireFree && Double.IsInfinity s.FireFreeAt then s.FireFreeAt <- s.BattleTime
        if s.FireFree && not (staged s BeatBowCut) && (s.BowBurn >= 2.2 || s.BattleTime >= s.FireFreeAt + 9.0) then
            stage s BeatBowCut
            let wolfram = s.Allies.[int AllyKind.AllyWolfram]
            if wolfram.Alive then
                let bow = wolfram.Position + Quat.rotateVec3 wolfram.Rotation (v 0.0 6.0 -80.0)
                wolfram.Hull <- min wolfram.Hull (wolfram.MaxHull * 0.35)
                wolfram.HitFlash <- 1.0
                addBlast s bow 2.0 150.0 0
                addBlast s (bow + Quat.rotateVec3 wolfram.Rotation (v 0.0 0.0 26.0)) 1.3 70.0 0
                s.AudioCues.Add(CapitalExplode bow)
                s.Shake <- max s.Shake 0.35
            if not s.EscalationStarted then queueRadio s "prolog_16_niob_wolfram_burning"

        // Zweite Linie: Die Reserve rückt nach, wenn vorn eine Rotte fehlt.
        let wanted = if s.Wave >= 2 then 3 else 2
        let mutable active = 0
        for f in s.Flights do
            if not f.Held && not f.Hunt && f.Seen >= 2 then active <- active + 1
        for f in s.Flights do
            if f.Held && (active < wanted || breakthrough) then
                f.Held <- false
                active <- active + 1
                // Durchbruch: Die Reserve nimmt die Wraith direkt an.
                if breakthrough then startRun s f primary true

        // Eine abgesetzte Wraith lässt AETHER nicht unbehelligt durchs Hinterland
        // fliegen. Eine freie Rotte schneidet ihr den Weg ab, die Linie bleibt stehen.
        if s.BattleTime >= s.InterceptAt && Vec3.distanceSq w.Position fleetCenter > 830.0 * 830.0 then
            let mutable nearest = infinity
            let mutable responder = -1
            for i in 0 .. s.Flights.Count - 1 do
                let f = s.Flights.[i]
                let d = Vec3.distanceSq w.Position f.Position
                if f.Seen > 0 && d < nearest then
                    if d < 750.0 * 750.0 || (f.OnWraith && f.Leg = 0 && d < 1200.0 * 1200.0) then
                        nearest <- 0.0
                        responder <- -1
                    elif not f.OnWing && (f.Leg = 2 || (f.Leg = 1 && f.LegTime > 1.5)) then
                        nearest <- d
                        responder <- i
            if responder >= 0 then
                let f = s.Flights.[responder]
                f.Held <- false
                startRun s f primary true
                s.InterceptAt <- s.BattleTime + 10.0
            else s.InterceptAt <- s.BattleTime + 0.6

        // Nachschub kommt von weit hinten und füllt zuerst die zweite Linie.
        let quota = if s.Wave >= 3 then 17 elif s.Wave = 2 then 15 else 9
        if wings < quota && s.BattleTime >= s.ReinforceAt && not s.EscalationStarted then
            s.ReinforceAt <- s.BattleTime + 9.0
            let drones = s.Wave >= 2 && s.NextFlight % 2 = 0
            let kind =
                if drones then AetherKind.KindCaracal
                elif s.Wave = 2 then AetherKind.KindOcelot
                else AetherKind.KindMargay
            let count = if drones then 6 elif kind = AetherKind.KindOcelot then 3 else 4
            if alive.[int kind] + count <= 18 then
                // Wer bis an die Nachschublinie durchstößt, bekommt die neue
                // Rotte auf der offenen Flanke statt unmittelbar vor die Rohre.
                let side =
                    if w.Position.Z < fleetCenter.Z - 1900.0 then (if w.Position.X > 0.0 then -1.0 else 1.0)
                    elif nextRand s > 0.5 then 1.0 else -1.0
                let pos = fleetCenter + v (side * (500.0 + nextRand s * 400.0)) (160.0 + nextRand s * 160.0) -2700.0
                spawnFlight s kind count pos true false
        if s.Marked && not (duelHolds s) && hunters = 0 && s.BattleTime >= s.HunterAt && not s.EscalationStarted && alive.[int AetherKind.KindOcelot] <= 16 then
            s.HunterAt <- s.BattleTime + 16.0
            let side = if s.NextFlight % 2 = 0 then -1.0 else 1.0
            spawnFlight s AetherKind.KindOcelot 2 (fleetCenter + v (side * 700.0) 240.0 -1250.0) false true

        // Das Flaggschiff verliert Hülle im Takt der Angreifer. Jeder schwere
        // Abschuss schiebt den Bruch nach hinten, höchstens um zwanzig Sekunden.
        if not s.EscalationStarted then
            flagship.Hull <- max FlagshipFloor (flagship.Hull - flagshipStrain s * dt)
        let due = s.BattleTime >= EscalationStart + s.Relief
        if s.EscalationStarted || due then updateEscalation s dt
        returnToFleet s dt

        // Zielwechsel
        let attacker = if ctrl.TargetAttacker then pickAttacker s else -1
        if attacker >= 0 then s.TargetIdx <- attacker
        elif ctrl.TargetNearest then
            pickTarget s camera false
            if s.TargetIdx = s.PursuerIdx then s.OfferPursuer <- false
        elif ctrl.CycleTarget && s.OfferPursuer && s.PursuerIdx >= 0 then
            s.TargetIdx <- s.PursuerIdx
            s.OfferPursuer <- false
        elif ctrl.CycleTarget then
            pickTarget s camera true
        elif s.TargetIdx < 0 || s.TargetIdx >= s.Enemies.Count || not s.Enemies.[s.TargetIdx].Alive then
            pickTarget s camera false

        flyWraith s ctrl dt
        updateSupport s ctrl.LaunchTorpedo dt

        // Ein gemeinsamer Abzug in Slot 1. Wechseln umgeht die Schusspause nicht.
        let weaponPower = CombatCore.rate w.Power CombatCore.Priority.Weapons
        ArcLance.tickPowered w.Arc weaponPower dt
        w.FireCooldown <- max 0.0 (w.FireCooldown - dt)
        if w.FireCooldown <= 1e-9 then w.FireTarget <- -1
        if ctrl.Fire && w.FireCooldown <= 1e-9 && w.Arc.Selected then
            fireArc s
        elif ctrl.Fire && w.FireCooldown <= 1e-9 then
            w.FireCooldown <- CombatCore.shotInterval laser.Interval weaponPower false
            w.BarrelToggle <- 1 - w.BarrelToggle
            let side = if w.BarrelToggle = 0 then -3.15 else 3.15
            let muzzle = laserOrigin w + Quat.right w.Rotation * side
            fireBolt s 0 muzzle (laserDirection s muzzle) laser.Speed laser.Damage laser.Life
            s.ShotsFired <- s.ShotsFired + 1
            s.AudioCues.Add(WraithLaser muzzle)

        // FTA: weit auseinandergezogen. Wolfram schiebt sich vor die Steuerbordflanke,
        // Iridium fällt dahinter zurück, Rhodium deckt, Niob fliegt oben Sicherung.
        // Die Rhodium verlässt ihren Posten nur für Maschinen in Not, die sie erreichen kann.
        let exposed =
            not flagship.Alive
            || (w.Shield <= 0.35 * w.MaxShield && Vec3.distanceSq w.Position fleetCenter < 900.0 * 900.0)
        let wingman = claire.Alive && (claire.Hull < 0.5 * claire.MaxHull || s.PursuerIdx >= 0)
        let ward, clearance =
            if exposed then w.Position, 80.0
            elif wingman then claire.Position, 80.0
            elif coverTug then iridium.Position, 130.0
            else flagship.Position, 250.0
        let escort = s.PursuerIdx >= 0 && s.BattleTime >= 65.0
        let threat = if escort then s.PursuerIdx else nearestThreat s ward
        for ally in s.Allies do
            if ally.Alive then
                ally.HitFlash <- max 0.0 (ally.HitFlash - dt * 3.0)
                ally.OrbitPhase <- ally.OrbitPhase + dt * (match ally.Kind with | AllyKind.AllyBeryllium -> 0.55 | AllyKind.AllyNiob -> 0.27 | AllyKind.AllyRhodium -> 0.25 | _ -> 0.04)
                match ally.Kind with
                | AllyKind.AllyWolfram ->
                    // Brenner kündigt es an, dann schiebt sich der Brechkopf vor.
                    if staged s BeatFlank then
                        let flank = if coverTug then v 300.0 0.0 -620.0 else v 170.0 14.0 -640.0
                        ally.Position <- Vec3.lerp ally.Position flank (min 1.0 (dt * 0.12))
                | AllyKind.AllyIridium ->
                    if staged s BeatTugDown then
                        // Ohne Schub: Sie treibt ab und dreht sich langsam weg.
                        ally.Position <- ally.Position + v 0.5 -0.35 1.6 * dt
                        ally.Rotation <- Quat.integrateLocal ally.Rotation 0.0 0.012 0.02 dt
                    elif staged s BeatTurnAway then
                        // Auf Reyes' Befehl dreht sie hinter die Wolfram ab.
                        ally.Position <- Vec3.lerp ally.Position (v 330.0 -24.0 -360.0) (min 1.0 (dt * 0.12))
                | AllyKind.AllyBeryllium -> updateClaire s ally dt
                | AllyKind.AllyNiob ->
                    // Sicherung über dem Verband, höher als jeder Aufbau.
                    let p = ally.OrbitPhase
                    let nextP = v (sin p * 520.0) (200.0 + cos (p * 1.3) * 40.0) (-260.0 + cos p * 250.0)
                    let dir = Vec3.normalize (nextP - ally.Position)
                    if Vec3.lengthSq dir > 1e-4 then ally.Rotation <- Quat.lookRotation dir Vec3.unitY
                    ally.Position <- nextP
                | AllyKind.AllyRhodium ->
                    if (exposed || wingman) && threat >= 0 then
                        cover ally ward clearance s.Enemies.[threat].Position dt
                    else
                        // Posten: Backbordflanke, in Welle 2 vor dem Schlepper.
                        let post = if coverTug then iridium.Position + v -60.0 34.0 -150.0 else v -230.0 30.0 -430.0
                        let delta = post - ally.Position
                        let dist = Vec3.length delta
                        if dist > 0.5 then ally.Position <- ally.Position + delta * (min dist (70.0 * dt) / dist)
                        let face = if dist > 40.0 then delta / dist else Vec3(0.0, 0.0, -1.0)
                        ally.Rotation <- Quat.slerp ally.Rotation (Quat.lookRotation face Vec3.unitY) (1.0 - exp (-2.0 * dt))
                | _ -> ()

                ally.FireCooldown <- ally.FireCooldown - dt
                let guard = ally.Kind = AllyKind.AllyRhodium || ally.Kind = AllyKind.AllyNiob
                let claireFlying = ally.Kind = AllyKind.AllyBeryllium
                let target =
                    if claireFlying then s.CoverTarget
                    elif escort || guard || s.TargetIdx = s.PursuerIdx then threat
                    else s.TargetIdx
                if ally.FireCooldown <= 0.0 && ally.Hull > ally.MaxHull * 0.2 && target >= 0 && target < s.Enemies.Count then
                    let tgt = s.Enemies.[target]
                    // Nur auf Ziele in Reichweite, immer mit Vorhalt.
                    let range = Vec3.distance ally.Position tgt.Position
                    if tgt.Alive && not (armored tgt) && range < 760.0 then
                        if claireFlying then
                            match leadTo silexLaser ally.Position tgt.Position tgt.Velocity with
                            | ValueSome aim ->
                                let dir = Vec3.normalize (aim - ally.Position)
                                if Vec3.dot (Quat.forward ally.Rotation) dir > 0.8 then
                                    ally.FireCooldown <- silexLaser.Interval
                                    fireBolt s 1 ally.Position dir silexLaser.Speed silexLaser.Damage silexLaser.Life
                                    s.AudioCues.Add(AllyLaser ally.Position)
                            | ValueNone -> ()
                        else
                            ally.FireCooldown <- if ally.Kind = AllyKind.AllyOsmium then 1.4 else 1.8
                            let dir = Vec3.normalize (tgt.Position + tgt.Velocity * (range / 360.0) - ally.Position)
                            fireBolt s 1 ally.Position dir 360.0 8.0 2.2
                            if ally.Kind = AllyKind.AllyOsmium then s.AudioCues.Add(AllyLaser ally.Position)

        // AETHER: Die Feuerlinie hält Abstand und schießt im gemeinsamen Takt.
        // Rotten laufen in Formation an, die Kreuzer rücken von weit hinten vor.
        for f in s.Flights do
            updateFlight s f primary dt
            f.Seen <- 0
        let volley = int (s.BattleTime / 2.5)
        let fireOrder = volley > int (previousTime / 2.5)
        let veiled = s.BattleTime < s.VeilUntil
        // Jede vierte Liniensalve gilt nach dem Befehl der Wraith.
        let huntVolley = s.Marked && not (duelHolds s) && volley % 4 = 0
        let wraithAim (from: Vec3) (speed: float) =
            if s.Marked then
                let p = w.Position - from
                let t = Ballistics.interceptTime p.X p.Y p.Z w.Velocity.X w.Velocity.Y w.Velocity.Z speed
                if t > 0.0 && t < 4.5 then w.Position + w.Velocity * t else w.Position
            else w.Position
        let mutable lineRank = 0
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive then
                e.HitFlash <- max 0.0 (e.HitFlash - dt * 4.0)
                e.FireCooldown <- e.FireCooldown - dt
                e.Objective <- "—"
                let mutable engaged = false
                let elapsed = s.BattleTime - e.BreakAt
                let escape = avoidWraith w e
                let breaking =
                    e.Role <> AetherRole.Ace &&
                    (ValueOption.isSome escape || (elapsed >= 0.0 && elapsed < 1.7 && e.Speed > 0.0))
                if breaking then
                    // Ausweichgeschwindigkeit stetig aufbauen, danach wieder
                    // eindrehen. Die übrigen Maschinen halten ihre Plätze.
                    let axis = ValueOption.defaultValue e.BreakAxis escape
                    let desired = axis * e.Speed + Quat.forward e.Rotation * (0.45 * e.Speed)
                    e.Velocity <- e.Velocity + limitLength (220.0 * dt) (desired - e.Velocity)
                    e.Position <- Vec3.mulAdd e.Position e.Velocity dt
                    e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation e.Velocity Vec3.unitY) (1.0 - exp (-6.0 * dt))
                match e.Role with
                | AetherRole.Wing | AetherRole.Hunter ->
                    let fi = flightIndex s e.Flight
                    if breaking && fi >= 0 then s.Flights.[fi].Seen <- s.Flights.[fi].Seen + 1
                    elif fi >= 0 then
                        let f = s.Flights.[fi]
                        if f.Fire || (f.Leg = 0 && not f.Held) then
                            e.Objective <- if f.OnWraith then "WRAITH" elif f.OnWing then "SILEX" else primaryName
                        // Wer fällt, hinterlässt keine Lücke: Die Rotte rückt auf.
                        let slot = f.Seen
                        f.Seen <- slot + 1
                        let frame = Quat.lookRotation f.Heading Vec3.unitY
                        let post = f.Position + Quat.rotateVec3 frame (formationOffset e.Kind slot)
                        let chase = (post - e.Position) * 1.8 + f.Heading * f.Speed
                        let limit = e.Speed * 1.4
                        let len = Vec3.length chase
                        let wantedV = if len > limit then chase * (limit / max 1e-6 len) else chase
                        e.Velocity <- Vec3.lerp e.Velocity wantedV (min 1.0 (dt * 3.2))
                        e.Position <- e.Position + e.Velocity * dt
                        if Vec3.lengthSq e.Velocity > 4.0 then
                            e.Rotation <- Quat.lookRotation (Vec3.normalize e.Velocity) Vec3.unitY
                        if f.Fire && e.FireCooldown <= 0.0 && not (f.OnWraith && veiled) then
                            let aim =
                                if f.OnWraith then wraithAim e.Position 330.0
                                elif f.OnWing then claire.Position
                                else primary
                            fireBolt s 2 e.Position (aim - e.Position) 330.0 e.Damage 2.4
                            if f.OnWraith then noteVolley s e 330.0 2.4
                            if slot = 0 then s.AudioCues.Add(EnemyLaser e.Position)
                | AetherRole.Line ->
                    // Die Linie schließt auf, wenn ein Boot ausfällt.
                    let rank = lineRank
                    lineRank <- rank + 1
                    let x = (float rank - float (lineAlive - 1) * 0.5) * 260.0
                    let station = fleetCenter + v x (60.0 + (if rank % 2 = 0 then 36.0 else -36.0)) -GunLine
                    advance e station dt
                    let facing = primary - e.Position
                    if Vec3.lengthSq facing > 1.0 then
                        e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation (Vec3.normalize facing) Vec3.unitY) (1.0 - exp (-1.5 * dt))
                    if fireOrder && e.FireCooldown <= 0.0 && Vec3.distanceSq e.Position station < 520.0 * 520.0 then
                        e.FireCooldown <- 1.85
                        let aim =
                            if huntVolley && not veiled then
                                noteVolley s e 600.0 3.4
                                wraithAim e.Position 600.0
                            else
                                e.WraithVolleyUntil <- 0.0
                                primary
                        launchBolt true s 2 e.Position (aim - e.Position) 600.0 e.Damage 3.4
                        if rank % 2 = 0 then s.AudioCues.Add(EnemyLaser e.Position)
                    e.Objective <- if e.WraithVolleyUntil > s.BattleTime && not veiled then "WRAITH" else primaryName
                | AetherRole.Capital ->
                    let shield = e.Systems.[int CapitalPart.Shield]
                    if shield.Repair > 0.0 then
                        shield.Repair <- max 0.0 (shield.Repair - dt)
                        if shield.Repair <= 0.0 then shield.Integrity <- shield.MaxIntegrity
                    e.Objective <- primaryName
                    advance e e.Station dt
                    let facing = flagship.Position - e.Position
                    if not (disabled e CapitalPart.Drive) then
                        e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation (Vec3.normalize facing) Vec3.unitY) (1.0 - exp (-0.8 * dt))
                    if fireOrder && not (disabled e CapitalPart.Guns) && e.FireCooldown <= 0.0 && Vec3.distanceSq e.Position primary < 2700.0 * 2700.0 then
                        e.FireCooldown <- 2.2
                        launchBolt true s 2 e.Position (primary - e.Position) 600.0 e.Damage 4.6
                        s.AudioCues.Add(EnemyLaser e.Position)
                    match e.MainBattery with
                    | Some beam ->
                        if s.FireFree && flagship.Alive && not (disabled e CapitalPart.Beam) then
                            engaged <- true
                            let wolfram = s.Allies.[int AllyKind.AllyWolfram]
                            if e.Kind = AetherKind.KindPanther && wolfram.Alive && not (staged s BeatBowCut) then
                                e.Objective <- "BOLLWERK"
                                // Erst der Brechkopf, der im Weg steht.
                                if fireBattery s e beam wolfram (v 0.0 6.0 -84.0) dt then s.BowBurn <- s.BowBurn + dt
                            else
                                // Smilodon auf die Kuppel, Panther auf den Laborring.
                                e.Objective <- "MERIAN"
                                let spot =
                                    if e.Kind = AetherKind.KindSmilodon then v 0.0 34.0 -48.0
                                    else v (if e.Station.X < 0.0 then -30.0 else 30.0) 8.0 40.0
                                fireBattery s e beam flagship spot dt |> ignore
                        else Beam.advance beam 0.0 dt |> ignore
                    | None -> ()
                | AetherRole.Ace ->
                    e.Objective <- "WRAITH"
                    updateAce s e veiled escape dt
                | _ when breaking -> ()
                | AetherRole.Escort ->
                    let lead = s.Enemies.[e.Flight]
                    // Die Eskorte bleibt am Kreuzer, bis die Wraith durchbricht.
                    let guard = lead.Alive && not s.EscalationStarted && Vec3.distanceSq w.Position lead.Position > 760.0 * 760.0
                    if guard then
                        pursue e (lead.Position + Quat.rotateVec3 lead.Rotation e.Station) (e.Speed * 1.3) dt
                        e.Rotation <- lead.Rotation
                    else
                        // Die Eskorte schneidet den Kurs von zwei Seiten. Im
                        // Nahbereich durchziehen, erst nach der Kehre wieder feuern.
                        e.Objective <- "WRAITH"
                        let side = if e.Slot = 0 then -1.0 else 1.0
                        let delta = w.Position - e.Position
                        let range = Vec3.length delta
                        let flank = Vec3.normalize (Vec3.cross delta Vec3.unitY)
                        let post =
                            if range < 145.0 then e.Position + Quat.forward e.Rotation * 240.0 + Vec3.unitY * (side * 46.0)
                            else w.Position + w.Velocity * min 1.6 (range / 210.0) + flank * (side * 68.0)
                        pursue e post (e.Speed * 1.3) dt
                        if fireOrder && e.FireCooldown <= 0.0 && not veiled && range < 640.0
                           && Vec3.dot (Quat.forward e.Rotation) delta > range * 0.72 then
                            e.FireCooldown <- 1.85
                            fireBolt s 2 e.Position (wraithAim e.Position 330.0 - e.Position) 330.0 e.Damage 2.4
                            noteVolley s e 330.0 2.4
                            s.AudioCues.Add(EnemyLaser e.Position)
                | _ ->
                    // Claires Verfolger
                    e.Objective <- "SILEX"
                    let desired = claire.Position - Quat.forward claire.Rotation * 112.0 + Vec3.unitY * 20.0
                    let delta = desired - e.Position
                    let velocity = Vec3.normalize delta * min e.Speed (Vec3.length delta * 2.0)
                    e.Velocity <- Vec3.lerp e.Velocity velocity (min 1.0 (dt * 2.4))
                    e.Position <- e.Position + e.Velocity * dt
                    let heading = if Vec3.lengthSq delta > 35.0 * 35.0 then delta else claire.Position - e.Position
                    if Vec3.lengthSq heading > 0.0 then
                        e.Rotation <- Quat.lookRotation (Vec3.normalize heading) Vec3.unitY
                    if fireOrder && e.FireCooldown <= 0.0 && Vec3.distanceSq e.Position claire.Position < 680.0 * 680.0
                       && Vec3.dot (Quat.forward e.Rotation) (Vec3.normalize (claire.Position - e.Position)) > 0.75 then
                        e.FireCooldown <- 1.85
                        fireBolt s 2 e.Position (claire.Position - e.Position) 310.0 e.Damage 2.5
                        s.AudioCues.Add(EnemyLaser e.Position)

                // Abwehrstrahl der Türme: nur gegen die Wraith, nur auf kurze Distanz.
                match e.BeamMount with
                | Some (mount, beam) ->
                    beam.Emitter <- e.Position + Quat.rotateVec3 e.Rotation mount
                    let offset = w.Position - beam.Emitter
                    let distance = Vec3.length offset
                    if beam.Charge <= 0.0 then beam.Axis <- Vec3.normalize offset
                    // Die Optik sitzt oben. Unter dem Kiel oder hinter dem
                    // Kommandoturm decken die Aufbauten auch die Wraith.
                    let clearArc () =
                        if not e.IsCapital then true
                        else
                            let start = beam.Emitter + offset * (e.Systems.[int CapitalPart.Beam].Radius / distance)
                            clearLine s start w.Position -1 -1
                    let power =
                        if not engaged && not veiled && not (disabled e CapitalPart.Beam)
                           && distance > WraithHitRadius && distance <= beam.Profile.Range
                           && Beam.inCone beam offset distance && clearArc () then
                            beam.Impact <- w.Position - offset * (WraithHitRadius / distance)
                            Beam.power beam.Profile distance
                        else 0.0
                    let exposure = Beam.advance beam power dt
                    if beam.Charge > 0.0 then e.Objective <- "WRAITH"
                    if exposure > 0.0 then
                        let sector = WraithShield.sector w.Rotation (beam.Emitter - w.Position)
                        applyDamageToWraith s sector (Beam.damage beam.Profile w.Shields.[sector] exposure) beam.Impact
                | None -> ()

        // Kollisionen: Rümpfe sind fest. Die Wraith prallt ab, kleine Maschinen weichen.
        for a in 0 .. 3 do
            let body = s.Allies.[a]
            if body.Alive then
                let hull = allyHulls.[a].Force()
                let struct (depth, normal) = hullContact hull body.Position body.Rotation w.Position 4.5
                if depth > 0.0 then bounce s depth normal
                for k in 3 .. 5 do
                    let small = s.Allies.[k]
                    if k <> a && small.Alive then
                        if a < 3 then
                            let struct (d, n) = hullContact hull body.Position body.Rotation small.Position 9.0
                            if d > 0.0 then small.Position <- small.Position + n * d
                        else
                            // Claire und die Niob fliegen feste Bahnen: Die Rhodium weicht.
                            let apart = body.Position - small.Position
                            let d = Vec3.length apart
                            if d < 40.0 then
                                body.Position <- body.Position + (if d > 0.01 then apart / d else Vec3.unitY) * (40.0 - d)
                for e in s.Enemies do
                    if e.Alive && e.Radius < 20.0 then
                        let struct (d, n) = hullContact hull body.Position body.Rotation e.Position 7.0
                        if d > 0.0 then e.Position <- e.Position + n * d
        // Claire und die Niob machen der Wraith Platz, die Niob auch Claire.
        let giveWay (mover: AllyShip) (other: Vec3) (gap: float) =
            if mover.Alive then
                let apart = mover.Position - other
                let d = Vec3.length apart
                if d < gap then
                    mover.Position <- mover.Position + (if d > 0.01 then apart / d else Vec3.unitY) * (gap - d)
        let niob = s.Allies.[int AllyKind.AllyNiob]
        giveWay claire w.Position 32.0
        giveWay niob w.Position 20.0
        if claire.Alive then giveWay niob claire.Position 30.0
        for e in s.Enemies do
            if e.Alive then
                match enemyHull e.Kind with
                | ValueSome hull ->
                    let struct (depth, normal) = hullContact hull e.Position e.Rotation w.Position 4.5
                    if depth > 0.0 then bounce s depth normal
                | ValueNone ->
                    // Rammen: Eine Drohne überlebt das nicht, ein Jäger selten.
                    let gap = contactGap e
                    let apart = w.Position - e.Position
                    let d2 = Vec3.lengthSq apart
                    if d2 < gap * gap then
                        let d = sqrt d2
                        let normal = if d > 0.01 then apart / d else Vec3.unitY
                        w.Position <- w.Position + normal * (gap - d)
                        if s.BattleTime >= s.BumpAt then
                            s.BumpAt <- s.BattleTime + 0.45
                            scrape s 14.0 e.Position
                            hitEnemy s e true 40.0 e.Position ShipBreakup.Cause.Impact normal

        // Projektile bewegen & Kollisionen prüfen
        for i = s.Bolts.Count - 1 downto 0 do
            let b = s.Bolts.[i]
            // FTA-Punktabwehr greift, bevor der Bolzen ankommt.
            if b.Alive && b.Team = 2 && not veiled && ftaCover s b then b.Alive <- false
            if b.Alive then
                b.PrevPosition <- b.Position
                b.Position <- b.Position + b.Velocity * dt
                b.Life <- b.Life - dt
                let mid = Vec3.lerp b.PrevPosition b.Position 0.5
                if b.Life <= 0.0 then b.Alive <- false
                elif b.Team = 0 || b.Team = 1 then
                    for e in s.Enemies do
                        if b.Alive && e.Alive then
                            if b.Team = 0 && e.IsCapital && Vec3.distanceSq b.Position e.Position < 400.0 * 400.0 then
                                hitSystem s e b
                            let hit =
                                match enemyHull e.Kind with
                                | ValueSome hull ->
                                    insideHull hull e.Position e.Rotation b.Position 1.5 || insideHull hull e.Position e.Rotation mid 1.5
                                | ValueNone ->
                                    segSphereHit b.PrevPosition b.Position e.Position (e.Radius + (if b.Team = 0 then 1.5 else 2.5))
                            if b.Alive && hit then
                                b.Alive <- false
                                let cause = if b.Team = 0 then ShipBreakup.Cause.Wraith else ShipBreakup.Cause.Allied
                                hitEnemy s e (b.Team = 0) b.Damage b.Position cause b.Velocity
                    // Eigene Rümpfe schlucken Fehlschüsse der Wraith.
                    if b.Alive && b.Team = 0 then
                        for a in 0 .. 3 do
                            let body = s.Allies.[a]
                            if b.Alive && body.Alive && insideHull (allyHulls.[a].Force()) body.Position body.Rotation b.Position 0.0 then
                                b.Alive <- false
                else
                    // Eine Eskorte in der Schussbahn fängt den Bolzen ab.
                    if not veiled && segSphereHit b.PrevPosition b.Position w.Position WraithHitRadius then
                        b.Alive <- false
                        // Der Bolzen kann in einem Tick die Schiffsmitte passieren.
                        let sector = WraithShield.sector w.Rotation (w.Velocity - b.Velocity)
                        applyDamageToWraith s sector b.Damage b.Position
                    else
                        for a in 0 .. s.Allies.Length - 1 do
                            let ally = s.Allies.[a]
                            if b.Alive && ally.Alive then
                                let hit =
                                    if a <= 3 then
                                        let hull = allyHulls.[a].Force()
                                        insideHull hull ally.Position ally.Rotation b.Position 1.0 || insideHull hull ally.Position ally.Rotation mid 1.0
                                    else segSphereHit b.PrevPosition b.Position ally.Position (allyRadius ally.Kind)
                                if hit then
                                    b.Alive <- false
                                    // Jägerfeuer blitzt an den drei großen FTA-Rümpfen ab.
                                    // Hauptbatterien und die geskripteten Systemtreffer bleiben wirksam.
                                    if a >= 3 || b.Heavy then hitAlly s ally b.Damage b.Heavy b.Velocity
                                    else ally.HitFlash <- 1.0
                                    if a = int AllyKind.AllyIridium && s.Wave2Spawned && not (staged s BeatTankHit)
                                       && s.BattleTime >= s.WaveAt + 7.0 then tankHit ()
            if not b.Alive then s.Bolts.RemoveAt(i)

        // Explosionen/Ringe altern
        for i = s.Blasts.Count - 1 downto 0 do
            let bl = s.Blasts.[i]
            bl.Age <- bl.Age + dt
            if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)

    /// Die Eröffnung endet mitten im Beschuss: Die ersten Salven sind schon unterwegs,
    /// wenn das Spiel übernimmt. Sie richten keinen Schaden an.
    /// `lead` Sekunden vor der Übergabe zeigt dieselbe AETHER-Salve entsprechend weiter draußen.
    let private openingSalvo (s: PrologueState) (lead: float) =
        let flagship = s.Allies.[int AllyKind.AllyOsmium].Position
        for i in 0 .. 9 do
            let from = flagship + v (-380.0 + 85.0 * float i) (150.0 + 22.0 * float (i % 4)) (-520.0 - 60.0 * float (i % 3))
            let aim = flagship + v (float (i % 5 - 2) * 30.0) 10.0 (float (i % 3 - 1) * 60.0)
            if lead <= 0.0 then fireBolt s 2 from (aim - from) 330.0 0.5 2.4
            else fireBolt s 2 (from - Vec3.normalize (aim - from) * (330.0 * lead)) (aim - from) 330.0 0.0 (2.4 + lead)
        if lead <= 0.0 then
            for i in 0 .. 5 do
                let ally = s.Allies.[i % 4]
                fireBolt s 1 (ally.Position + v 0.0 30.0 0.0) (v (float (i - 3) * 0.22) 0.3 -1.0) 360.0 8.0 2.2

    /// Wie weit das Tarnfeld der Wraith gefallen ist: 0 = getarnt, 1 = sichtbar.
    /// Getarnt ist sie nur in der Eröffnung; im Gefecht gibt es keine Tarnung.
    let wraithReveal (s: PrologueState) =
        if s.Phase = Opening then clamp 0.0 1.0 ((s.PhaseTime - decloakAt) / decloakTime) else 1.0

    /// Eröffnung: Anflug der ersten Welle, Fernsalven, Einschläge am Verband, Start der Wraith.
    /// Nichts davon verändert das Gefecht; `enterBattle` stellt den Ausgangszustand her.
    let private stepOpening (s: PrologueState) (dt: float) =
        let t = s.PhaseTime
        // Die erste Welle kommt aus der Tiefe und steht bei der Übergabe auf ihrem Startplatz.
        let lead = max 0.0 (OpeningDuration - t)
        // Sie läuft als ein gestaffelter Angriffsverband hinter der Führungsrotte an und
        // fächert erst nach dem Schnitt auf die Startplätze der drei Rotten auf.
        let course (e: PrologueEnemy) =
            if e.Flight >= 0 && e.Flight < s.Flights.Count then s.Flights.[e.Flight].Heading else Quat.forward e.Rotation
        let together = 1.0 - smooth ((t - fanOutAt) / fanOutTime)
        for i in 0 .. s.OpeningHome.Length - 1 do
            let e = s.Enemies.[i]
            let own = s.OpeningHome.[i] - course e * (approachSpeed * lead)
            if together > 0.0 && s.Flights.Count > 0 && e.Flight >= 0 && e.Flight < strikeFlight.Length && e.Slot < strikeSlot.Length then
                let guide = s.Flights.[0]
                let frame = Quat.lookRotation guide.Heading Vec3.unitY
                let place = guide.Position - guide.Heading * (approachSpeed * lead) + Quat.rotateVec3 frame (strikeFlight.[e.Flight] + strikeSlot.[e.Slot])
                e.Position <- Vec3.lerp own place together
                e.Rotation <- Quat.slerp s.OpeningHomeRot.[i] frame together
            else
                e.Position <- own
                e.Rotation <- s.OpeningHomeRot.[i]
        // Fernsalven auf die großen Rümpfe. Jeder Schuss ist so bemessen, dass er vor der Übergabe ankommt.
        if t >= openFireAt && t < ceaseFireAt then
            for i in 0 .. s.OpeningHome.Length - 1 do
                let shot (time: float) = floor ((time - openFireAt - 0.07 * float i) / 0.8)
                let n = shot t
                if n >= 0.0 && n > shot (t - dt) then
                    let e = s.Enemies.[i]
                    let k = float i * 7.0 + n * 3.0
                    let target = s.Allies.[(i + int n) % 3]
                    let aim = target.Position + v (sin (k * 2.4) * 30.0) (10.0 + cos (k * 1.7) * 9.0) (sin (k * 1.3) * 80.0)
                    let muzzle = e.Position + course e * 10.0
                    let life = Vec3.distance muzzle aim / openingBoltSpeed + 0.2
                    if t + life < OpeningDuration - 0.05 then
                        launchBolt true s 2 muzzle (aim - muzzle) openingBoltSpeed 0.0 life
                        addBlast s muzzle 0.07 7.0 3
                        if i % 4 = 0 then s.AudioCues.Add(EnemyLaser muzzle)
        // Der Verband antwortet, sobald die ersten Treffer sitzen.
        if t >= 11.8 && t < 14.7 then
            for a in 0 .. 3 do
                let shot (time: float) = floor ((time - 11.8 - 0.17 * float a) / 0.62)
                let n = shot t
                if n >= 0.0 && n > shot (t - dt) && s.OpeningHome.Length > 0 then
                    let ally = s.Allies.[a]
                    let muzzle = ally.Position + v 0.0 30.0 0.0
                    let mark = s.Enemies.[(a * 3 + int n) % s.OpeningHome.Length].Position
                    fireBolt s 1 muzzle (mark - muzzle + v (sin (n * 2.1) * 40.0) 0.0 0.0) 360.0 0.0 1.15
                    if a = 0 then s.AudioCues.Add(AllyLaser muzzle)
        // Die Salve, die bei der Übergabe unterwegs ist, kommt schon vorher ins Bild.
        if t >= OpeningDuration - salvoLead && t - dt < OpeningDuration - salvoLead then
            openingSalvo s (OpeningDuration - t)
        for i = s.Bolts.Count - 1 downto 0 do
            let b = s.Bolts.[i]
            b.PrevPosition <- b.Position
            b.Position <- b.Position + b.Velocity * dt
            b.Life <- b.Life - dt
            if b.Heavy then
                let mid = Vec3.lerp b.PrevPosition b.Position 0.5
                for a in 0 .. 3 do
                    let body = s.Allies.[a]
                    if b.Alive then
                        let hull = allyHulls.[a].Force()
                        if insideHull hull body.Position body.Rotation b.Position 1.0 || insideHull hull body.Position body.Rotation mid 1.0 then
                            b.Alive <- false
                            body.HitFlash <- 1.0
                            // Jägerfeuer blitzt an den großen Rümpfen ab: Funken, kein Schaden.
                            let back = Vec3.normalize b.Velocity * -1.0
                            ParticleRecipes.hullHit s.TotalTime b.Position.X b.Position.Y b.Position.Z back.X back.Y back.Z 0.0 0.0 0.0 60.0 14.0
                            addBlast s b.Position 0.3 (if i % 3 = 0 then 16.0 else 10.0) 4
                            if i % 3 = 0 then s.AudioCues.Add(ShieldHit(b.Position, false))
            if b.Life <= 0.0 || not b.Alive then s.Bolts.RemoveAt i
        for ally in s.Allies do
            ally.HitFlash <- max 0.0 (ally.HitFlash - dt * 3.0)
        for i = s.Blasts.Count - 1 downto 0 do
            let bl = s.Blasts.[i]
            bl.Age <- bl.Age + dt
            if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)
        // Die Wraith hält mit Claire hinter dem Verband und startet mit dem letzten Schnitt.
        let w = s.Wraith
        // Das Tarnfeld bricht mit einem Cyan-Ring und Funken zusammen.
        if t >= decloakAt && t - dt < decloakAt && t < OpeningDuration then
            queueRadio s "prolog_00_banshee_online"
        let drop = decloakAt + decloakTime * 0.3
        if t >= drop && t - dt < drop then
            addBlast s w.Position 0.45 20.0 1
            ParticleRecipes.shieldHit s.TotalTime w.Position.X w.Position.Y w.Position.Z 0.0 1.0 0.0 0.0 0.0 0.0 9.0
        w.PrevPosition <- w.Position
        w.PrevRotation <- w.Rotation
        let u = clamp 0.0 1.0 ((t - launchAt) / (OpeningDuration - launchAt))
        w.Position <- battleStart + v 0.0 0.0 (launchRun * (1.0 - u * u))
        w.Velocity <- v 0.0 0.0 (-45.0 * u)
        w.Boost <- min 0.8 (u * 5.0)
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        claire.Position <- w.Position + claireWing
        claire.Rotation <- w.Rotation

    let private stepWithCamera (s: PrologueState) (ctrl: PrologueInput) camera (dt: float) =
        if s.Phase = Done then ()
        else
            let dt = clamp 0.0 0.1 dt
            s.TotalTime <- s.TotalTime + dt
            ShipBreakup.expire s.Breakups s.TotalTime
            s.PhaseTime <- s.PhaseTime + dt
            if s.SigPingTimer > 0.0 then s.SigPingTimer <- max 0.0 (s.SigPingTimer - dt)
            if s.GlitchTimer > 0.0 then s.GlitchTimer <- max 0.0 (s.GlitchTimer - dt)
            if s.HitMarkerTimer > 0.0 then s.HitMarkerTimer <- max 0.0 (s.HitMarkerTimer - dt)
            if s.KillFlashTimer > 0.0 then s.KillFlashTimer <- max 0.0 (s.KillFlashTimer - dt)
            if s.Shake > 0.01 then s.Shake <- s.Shake * exp (-7.0 * dt)
            else s.Shake <- 0.0

            match s.Phase with
            | Opening ->
                // Spectre verschwindet lautlos bei T = 5.5 s mit 0.15-s-Burst-Ping
                if s.PhaseTime >= 5.5 && not s.BurstPingEmitted then
                    s.BurstPingEmitted <- true
                    s.SigPingTimer <- 2.1
                    s.AudioCues.Add(BurstPing)
                if s.PhaseTime < 5.0 then s.SpectreAlpha <- 0.65
                elif s.PhaseTime < 6.3 then s.SpectreAlpha <- max 0.0 (0.65 * (1.0 - (s.PhaseTime - 5.0) / 1.3))
                else s.SpectreAlpha <- 0.0
                s.SpectrePos <- v (420.0 + s.PhaseTime * 18.0) 95.0 (-820.0 - s.PhaseTime * 22.0)

                stepOpening s dt
                if s.PhaseTime >= OpeningDuration then
                    enterBattle s
                    s.FromFilm <- true
                    openingSalvo s 0.0

            | Battle ->
                stepBattle s ctrl camera dt

            | EmergencyJump ->
                let t = s.PhaseTime
                let reel = t - jumpReelAt
                let w = s.Wraith
                // Das Protokoll fängt die Maschine ab, richtet sie auf und nimmt sie aus dem Gefecht.
                w.PrevPosition <- w.Position
                w.PrevRotation <- w.Rotation
                let fwd = Quat.forward w.Rotation
                let level =
                    if fwd.X * fwd.X + fwd.Z * fwd.Z < 0.02 then Vec3.normalize (v 0.3 (fwd.Y * 0.25) -1.0)
                    else Vec3.normalize (v fwd.X (fwd.Y * 0.25) fwd.Z)
                w.Rotation <- Quat.slerp w.Rotation (Quat.lookRotation level Vec3.unitY) (1.0 - exp (-1.6 * dt))
                w.Velocity <- Vec3.lerp w.Velocity (Quat.forward w.Rotation * 96.0) (min 1.0 (dt * 1.8))
                w.Position <- w.Position + w.Velocity * dt
                // Das Gefecht läuft im Hintergrund weiter, trifft die Wraith aber nicht mehr.
                for e in s.Enemies do
                    if e.Alive && not e.IsCapital then e.Position <- e.Position + e.Velocity * dt
                for i = s.Bolts.Count - 1 downto 0 do
                    let b = s.Bolts.[i]
                    b.PrevPosition <- b.Position
                    b.Position <- b.Position + b.Velocity * dt
                    b.Life <- b.Life - dt
                    if b.Life <= 0.0 then s.Bolts.RemoveAt i
                for i = s.Blasts.Count - 1 downto 0 do
                    let bl = s.Blasts.[i]
                    bl.Age <- bl.Age + dt
                    if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)
                w.HitFlash <- max 0.0 (w.HitFlash - dt * 1.4)
                w.DamageFlash <- max 0.0 (w.DamageFlash - dt * 1.2)
                if s.DuelNote > 0.0 then s.DuelNote <- max 0.0 (s.DuelNote - dt)
                if t >= jumpOrder then queueRadio s "prolog_21_wraith_jump"
                if t >= silentAt - 2.8 && not s.JumpChargeEmitted then
                    s.JumpChargeEmitted <- true
                    s.AudioCues.Add(PhaseJumpCharge)
                if t >= snapAt && not s.JumpSnapEmitted then
                    s.JumpSnapEmitted <- true
                    s.Shake <- 1.1
                    s.AudioCues.Add(PhaseJumpSnap)
                    addBlast s (w.Position + Quat.forward w.Rotation * 18.0) 2.2 68.0 1
                elif reel > 5.5 && not s.JumpSnapEmitted then
                    s.Shake <- max s.Shake 0.35
                w.Boost <- clamp 0.2 1.0 ((reel - 3.5) / 2.0)
                s.VeilColor <- 1
                s.VeilAlpha <- clamp 0.0 1.0 ((t - snapAt + 0.3) / 0.35)
                if s.PhaseTime >= EmergencyJumpDuration then
                    s.Phase <- GuetselEject
                    s.PhaseTime <- 0.0
                    s.WraithImploded <- false
                    w.Position <- v 0.0 0.0 46.0
                    w.Velocity <- Vec3.zero
                    w.Rotation <- Quat.identity
                    w.Boost <- 0.0
                    s.CapsulePos <- w.Position
                    s.CapsuleRot <- Quat.identity
                    s.Blasts.Clear()
                    s.Breakups.Clear()
                    s.Bolts.Clear()
                    // Der Riss zerfällt hinter der Maschine.
                    addBlast s (v 0.0 0.0 58.0) 2.6 96.0 1
                    s.AudioCues.Add(StackGlitch)
                    s.StackGlitchEmitted <- true
                    s.GlitchTimer <- 2.2
                    forceRadio s "prolog_22_wraith_seal"

            | GuetselEject ->
                let t = s.PhaseTime
                let w = s.Wraith
                // Ohne Antrieb fällt die Wraith aus dem Riss, bremst im Staub und treibt mit Schlagseite aus.
                w.Position <- v (0.35 * t) (0.12 * t) (46.0 * exp (-t / 1.1) - 0.9 * t)
                w.Rotation <-
                    Quat.multiply (Quat.fromAxisAngle Vec3.unitY (0.018 * t))
                        (Quat.fromAxisAngle Vec3.unitZ (-0.34 * (1.0 - exp (-t / 3.0))))
                if t < 0.6 then
                    s.VeilColor <- 1
                    s.VeilAlpha <- max 0.0 (1.0 - t / 0.6)
                elif t >= 10.12 && t < ejectReelAt + 0.08 then
                    // Saubere schwarze Brücke zwischen Film B (Ende 10,2 s) und Auswurf-Reel 02b ohne WebGL-Blitzer.
                    s.VeilColor <- 0
                    s.VeilAlpha <- clamp 0.0 1.0 (min ((t - 10.12) / 0.08) ((ejectReelAt + 0.08 - t) / 0.08))
                else
                    s.VeilColor <- 0
                    s.VeilAlpha <- clamp 0.0 1.0 (t - ejectAt - 4.3)

                if t >= 5.0 && not s.StackMemoryEmitted then
                    s.StackMemoryEmitted <- true
                    s.AudioCues.Add(StackMemory)
                if t >= ejectAt && not s.EjectEmitted then
                    s.EjectEmitted <- true
                    s.Shake <- max s.Shake 0.3
                    s.AudioCues.Add(CapsuleEject)
                    queueRadio s "prolog_23_wraith_destruct"
                if s.EjectEmitted then
                    // Die Kapsel löst sich nach steuerbord und trudelt langsam weg.
                    let te = t - ejectAt
                    s.CapsulePos <- w.Position + v (3.0 + 7.5 * te) (1.2 - 0.5 * te) (2.0 + 1.5 * te)
                    s.CapsuleRot <- Quat.fromAxisAngle (Vec3.normalize (v 0.3 0.9 0.2)) (te * 0.42)
                else
                    s.CapsulePos <- w.Position
                if t >= implodeAt && not s.ImplodeEmitted then
                    s.ImplodeEmitted <- true
                    s.WraithImploded <- true
                    s.AudioCues.Add(WraithImplode)
                    addBlast s w.Position 1.8 46.0 1
                for i = s.Blasts.Count - 1 downto 0 do
                    let bl = s.Blasts.[i]
                    bl.Age <- bl.Age + dt
                    if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)
                if s.PhaseTime >= GuetselEjectDuration then
                    s.Phase <- SalvagePickup
                    s.PhaseTime <- 0.0
                    s.CapsulePos <- v 0.0 0.0 0.0
                    s.CapsuleRot <- Quat.fromAxisAngle (Vec3.normalize (v 0.2 1.0 0.3)) 0.4
                    s.TugPos <- tugFar
                    s.TugRot <- Quat.lookRotation (Vec3.normalize (s.CapsulePos - s.TugPos)) Vec3.unitY
                    s.BeaconTimer <- 0.0
                    s.BeaconPulseIndex <- -1

            | SalvagePickup ->
                let t = s.PhaseTime
                s.VeilColor <- 0
                // Aufblende, Schwarz vor dem Bergungsfilm (er beginnt selbst im Dunkeln), Abblende zum Titel.
                let dip = min ((t - salvageReelAt + 0.8) / 0.8) (1.0 - (t - salvageReelAt) / 1.2)
                s.VeilAlpha <- clamp 0.0 1.0 (max (1.0 - t / 1.8) (max dip ((t - titleAt + 1.6) / 1.6)))
                if t >= 1.5 then
                    queueRadio s "prolog_24_ader_hail"
                    queueRadio s "prolog_25_voss_check"
                    queueRadio s "prolog_26_ader_anomaly"

                if t < clampAt then
                    s.BeaconTimer <- t
                    let pulseIdx = int (t / BeaconPeriod)
                    if pulseIdx <> s.BeaconPulseIndex then
                        s.BeaconPulseIndex <- pulseIdx
                        s.AudioCues.Add(BeaconDoublePulse)
                    s.CapsuleRot <- Quat.fromAxisAngle (Vec3.normalize (v 0.2 1.0 0.3)) (0.4 + t * 0.16)
                elif not s.TugClampEmitted then
                    s.TugClampEmitted <- true
                    s.AudioCues.Add(TugClamp)
                    queueRadio s "prolog_27_ader_clamp"
                    queueRadio s "prolog_28_voss_dock"

                // Der Schürfer sucht erst von fern das Signal und hält über der Kapsel an.
                // Mit dem Film senkt er sich von oben auf sie herab, wie es die Aufnahme zeigt.
                // Ab dem Greiferschlag bewegen sich Kapsel und Schürfer als Einheit.
                let departure = max 0.0 (t - clampAt - 2.0)
                s.CapsulePos <- v 0.0 0.08 0.52 * (departure * departure)
                let goal = s.CapsulePos + v 0.0 0.0 -14.6
                let level = Quat.fromAxisAngle Vec3.unitY Math.PI
                if t < salvageReelAt then
                    s.TugPos <- Vec3.lerp tugFar tugHold (smooth (t / salvageReelAt))
                    s.TugRot <- Quat.lookRotation (Vec3.normalize (s.CapsulePos - s.TugPos)) Vec3.unitY
                else
                    let descent = smooth ((t - salvageReelAt) / (clampAt - salvageReelAt))
                    s.TugPos <- Vec3.lerp tugHold goal descent
                    s.TugRot <-
                        if descent >= 1.0 then level
                        else Quat.slerp (Quat.lookRotation (Vec3.normalize (s.CapsulePos - tugHold)) Vec3.unitY) level (smooth (descent * 1.6))

                if t >= SalvagePickupDuration && s.ActiveRadio.IsNone && s.RadioQueue.Count = 0 then
                    s.Phase <- Done
                    s.VeilAlpha <- 1.0

            | Done -> ()

            updateRadio s dt

    let step (s: PrologueState) (ctrl: PrologueInput) (dt: float) =
        stepWithCamera s ctrl None dt

    // Kompakte, dunkel-obsidiane Piloten-Kapsel mit matter Cyan-Naht & rotem Notlicht (~4,2 m).
    // Passt sauber zwischen die hydraulischen Greifarme von CivilTrafficMeshes.tug.
    let obsidianCapsuleMesh () : MeshData =
        let b = MeshBuilder()
        let ring z rx ry = ProceduralMeshes.ring(12, 0.0, 0.0, z, rx, ry)
        b.Loft([| ring -2.1 0.55 0.45; ring -1.2 1.28 1.06; ring 1.15 1.28 1.06; ring 2.1 0.72 0.62 |], true, true, StealthLivery.obsidian)
        // Panzerbänder in Tarn-Schiefergrau
        for z in [ -0.9; 0.75 ] do
            b.Loft([| ring z 1.33 1.11; ring (z + 0.34) 1.33 1.11 |], false, false, StealthLivery.slate)
        // Umlaufende matte Cyan-Signaturnaht
        b.Loft([| ring -0.16 1.35 1.13; ring -0.02 1.35 1.13 |], false, false, StealthLivery.cyanDim)
        // Rauchglas-Sichtluke vorn & seitliche Kufen
        b.Box(v 0.0 0.72 -1.25, v 0.62 0.24 0.42, StealthLivery.canopy)
        for sx in [ -1.0; 1.0 ] do
            b.Box(v (sx * 1.16) -0.58 0.0, v 0.16 0.18 1.55, StealthLivery.gunmetal)
            b.Box(v (sx * 1.31) 0.12 -0.25, v 0.05 0.06 0.95, StealthLivery.cyan)
        // Rotes Notbake-Lichtmodul oben
        b.Box(v 0.0 1.18 0.18, v 0.22 0.18 0.26, MeshColor.glow 1.0 0.14 0.10 0.95)
        b.Build()

    // ---------------------------------------------------------------------------------
    //  WebGL2-Batches, Kamera & Rendering
    // ---------------------------------------------------------------------------------

    type Batches =
        { Wraith: InstanceBatch
          Spectre: InstanceBatch
          Capsule: InstanceBatch
          Tug: InstanceBatch
          Allies: InstanceBatch[]
          Enemies: InstanceBatch[]
          Monitor: TargetMonitor.Monitor }

    let private mkBatch (renderer: Renderer) (mesh: MeshData) cap shine spec =
        let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap Opaque
        b.Shininess <- shine
        b.Specular <- spec
        b

    let createBatches (renderer: Renderer) : Batches =
        let enemyModels =
            [| AetherWingMeshes.margay (), 24
               AetherWingMeshes.ocelot (), 28
               AetherWingMeshes.caracal (), 20
               AetherFleetMeshes.serval (), 6
               AetherFleetMeshes.gepard (), 4
               AetherFleetMeshes.panther (), 2
               AetherFleetMeshes.smilodon (), 2 |]
        { Wraith = mkBatch renderer (StealthWingMeshes.wraith ()) 1 56.0 0.42
          Spectre = mkBatch renderer (StealthFleetMeshes.spectre ()) 1 56.0 0.42
          Capsule = mkBatch renderer (obsidianCapsuleMesh ()) 1 52.0 0.40
          Tug = mkBatch renderer (CivilTrafficMeshes.tug ()) 1 32.0 0.26
          Allies =
            [| mkBatch renderer (FtaMeshes.osmium ()) 1 36.0 0.28
               mkBatch renderer (FtaMeshes.wolfram ()) 1 34.0 0.26
               mkBatch renderer (FtaMeshes.iridium ()) 1 34.0 0.26
               mkBatch renderer (FtaMeshes.rhodium ()) 1 38.0 0.30
               mkBatch renderer (FtaMeshes.beryllium ()) 1 42.0 0.32
               mkBatch renderer (FtaMeshes.niob ()) 1 42.0 0.32 |]
          Enemies = enemyModels |> Array.mapi (fun i (mesh, count) ->
              if i < 3 then mkBatch renderer mesh count 68.0 0.52
              elif i < 5 then mkBatch renderer mesh count 66.0 0.50
              else mkBatch renderer mesh count 64.0 0.48)
          Monitor = TargetMonitor.create renderer (enemyModels |> Array.map (fst >> TargetMonitor.bounds)) }

    let private lookAtCamera (cam: Camera) (pos: Vec3) (target: Vec3) (fov: float) =
        cam.Position <- pos
        let dir = target - pos
        if Vec3.lengthSq dir > 1e-6 then
            cam.Rotation <- Quat.lookRotation (Vec3.normalize dir) Vec3.unitY
        cam.Fov <- fov

    // Einmalige Befehle behalten, falls in diesem Bild kein Physikschritt ansteht.
    let captureInput (s: PrologueState) (input: InputState) =
        if s.Phase = Battle then
            let w = s.Wraith
            let wheel = Input.takeWheelThrottle input
            let turn = Input.wasPressed input GameAction.TurnThrottle
            if turn || wheel <> 0.0 || DuelFlight.throttleAxis input <> 0.0 ||
               Input.isDown input GameAction.Brake || Input.isDown input GameAction.Boost then
                s.MatchTarget <- -1
            elif Input.wasPressed input GameAction.MatchSpeed then
                s.MatchTarget <- if s.MatchTarget >= 0 then -1 else s.TargetIdx
            if turn then w.Throttle <- DuelFlight.Optimum
            elif wheel <> 0.0 then w.Throttle <- clamp 0.0 1.0 (w.Throttle + wheel)
            if Input.wasPressed input GameAction.Decoy then w.Arc.Selected <- not w.Arc.Selected
            w.Power <- FlightSystems.selectedPower w.Power input
            for direction in input.ShieldOrders do
                CombatCore.redirect w.Shields direction
            if Input.wasPressed input GameAction.ToggleHelp then s.ShowHelp <- not s.ShowHelp
            let cycle = Input.wasPressed input GameAction.CycleTarget
            let nearest = Input.wasPressed input GameAction.TargetNearest
            let attacker = Input.wasPressed input GameAction.OpenShop // B im Prolog
            let torpedo = Input.wasPressed input GameAction.LaunchTorpedo
            if cycle || nearest || attacker || torpedo then
                let pending = s.PendingInput
                s.PendingInput <-
                    { pending with
                        CycleTarget = pending.CycleTarget || cycle
                        TargetAttacker = pending.TargetAttacker || attacker
                        TargetNearest = pending.TargetNearest || nearest
                        LaunchTorpedo = pending.LaunchTorpedo || torpedo }

    let stepControlled (s: PrologueState) (input: InputState) (cam: Camera) dt =
        if s.Phase = Battle then
            let struct (pitch, yaw, roll) = Input.flightAxes input (Camera.steeringGain cam) dt
            let struct (x, y) =
                if input.ShieldArrows.Count = 0 then DuelFlight.strafeAxes input
                else struct (0.0, 0.0)
            let controls =
                { s.PendingInput with
                    Pitch = pitch; Yaw = yaw; Roll = roll
                    Throttle = -1.0
                    ThrottleDelta = DuelFlight.throttleAxis input
                    StrafeX = x; StrafeY = y
                    Drift = Input.isDown input GameAction.GhostPulse
                    Brake = Input.isDown input GameAction.Brake
                    Boost = Input.isDown input GameAction.Boost
                    Fire = Input.fire input }
            s.PendingInput <- emptyInput
            stepWithCamera s controls (Some cam) dt
        else
            step s emptyInput dt

    let updateCameraWithLook (s: PrologueState) (cam: Camera) (dt: float) lookBack lookX lookY =
        match s.Phase with
        | Opening ->
            let t = s.PhaseTime
            let w = s.Wraith
            cam.Bank <- 0.0
            cam.Jolt <- Quat.identity
            if t < OpeningPing then
                // Totale: der ganze Verband in seiner Gefechtsformation, die Wraith wartet achtern.
                let u = t / OpeningPing
                lookAtCamera cam (Vec3.lerp (v -400.0 190.0 300.0) (v -330.0 160.0 235.0) u) (v 70.0 42.0 -170.0) 0.62
            elif t < OpeningAmbush then
                // Am Sektorrand taucht die Spectre ab.
                let u = (t - OpeningPing) / (OpeningAmbush - OpeningPing)
                lookAtCamera cam (Vec3.lerp (v 150.0 118.0 100.0) (v 158.0 120.0 84.0) u) s.SpectrePos (0.46 - 0.06 * u)
            elif t < OpeningImpact && s.Enemies.Count > 0 then
                // Von hinten durch den Angriffsverband: über die Ocelots hinweg zu den Jägerrotten,
                // weit voraus die Lichter des Verbands.
                let lead = s.Enemies.[0]
                let fwd, right, up = Quat.forward lead.Rotation, Quat.right lead.Rotation, Quat.up lead.Rotation
                let u = smooth ((t - OpeningAmbush) / (OpeningImpact - OpeningAmbush))
                let p = lead.Position + right * (-10.0 + 14.0 * u) + up * (6.0 + 1.0 * u) - fwd * (190.0 - 105.0 * u)
                lookAtCamera cam p (lead.Position + fwd * 800.0 + right * 25.0 - up * 30.0) 0.7
            elif t < OpeningLaunch then
                // Vom Verband aus: Die Salven kommen an.
                let u = (t - OpeningImpact) / (OpeningLaunch - OpeningImpact)
                lookAtCamera cam (Vec3.lerp (v -122.0 119.0 -525.0) (v -106.0 112.0 -500.0) u) (v 40.0 0.0 -250.0) 0.8
            else
                // Start: um die Wraith herum bis in die Verfolgerposition, mit der das Gefecht beginnt.
                let u = clamp 0.0 1.0 ((t - OpeningLaunch) / (OpeningDuration - OpeningLaunch))
                cam.ChaseOffset <- launchChase
                cam.CockpitOffset <- Vec3(0.0, 1.05, -3.35)
                Camera.snap cam w.Position w.Rotation
                let endPos, endRot, endFov = cam.Position, cam.Rotation, cam.Fov
                let k = smooth u
                let angle = 2.25 * (1.0 - k) + 0.06
                let radius = 27.0 - 12.0 * k
                let orbit = w.Position + v (sin angle * radius) (2.0 + 2.4 * k) (cos angle * radius)
                let pos = Vec3.lerp orbit endPos (smooth ((u - 0.6) / 0.4))
                let target = w.Position + v 0.0 1.0 (-40.0 * smooth ((u - 0.6) / 0.4))
                cam.Position <- pos
                cam.Rotation <- Quat.slerp (Quat.lookRotation (Vec3.normalize (target - pos)) Vec3.unitY) endRot (smooth ((u - 0.6) / 0.4))
                cam.Fov <- 0.75 + (endFov - 0.75) * k
        | Battle ->
            let w = s.Wraith
            // Die Eröffnung endet dicht am Heck der Wraith: Von dort fährt die Kamera in die Verfolgerposition zurück.
            let ease = if s.FromFilm then smooth (s.PhaseTime / battleEaseIn) else 1.0
            cam.ChaseOffset <- Vec3.lerp launchChase (Vec3(0.0, 5.4, 21.0)) ease
            cam.CockpitOffset <- Vec3(0.0, 1.05, -3.35)
            let reset = not s.BattleCameraSnapped || lookBack <> s.LookBack
            s.BattleCameraSnapped <- true
            s.LookBack <- lookBack
            let fwdSpeed = Vec3.dot w.Velocity (Quat.forward w.Rotation)
            let turn = w.YawRate / MaxYawRate
            Camera.followPilot cam w.Position w.Rotation (fwdSpeed / CruiseSpeed) turn w.Boost lookBack lookX lookY reset dt
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | EmergencyJump ->
            let t = s.PhaseTime
            let w = s.Wraith
            let reel = t - jumpReelAt
            if reel < 3.5 then
                // Aus der Verfolgerposition um die getroffene Maschine herum bis dicht vor
                // die Kanzel. Dort übernimmt der Film mit dem Blick ins Cockpit.
                let u = smooth (t / jumpReelAt)
                let angle = 2.72 * u + 0.05 * max 0.0 reel
                let radius = 21.0 - 5.0 * u
                let p = w.Position + Quat.rotateVec3 w.Rotation (v (-sin angle * radius) (5.4 - 2.4 * u) (cos angle * radius))
                lookAtCamera cam p (w.Position + Quat.rotateVec3 w.Rotation (v 0.0 u (-2.5 * u))) (0.96 - 0.2 * u)
            else
                // Außenansicht des Films: dicht hinter dem Heck, der Riss öffnet sich voraus.
                let k = reel - 3.5
                let fwd = Quat.forward w.Rotation
                let p = w.Position - fwd * (13.0 + k * 2.6) + Vec3.unitY * (4.2 + k * 0.2)
                lookAtCamera cam p (w.Position + fwd * 14.0) (min 1.5 (0.96 + max 0.0 (k - 1.5) * 0.12))
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | GuetselEject ->
            let t = s.PhaseTime
            let w = s.Wraith
            // Wie im Film: dicht achtern, leicht erhöht. Zwischen Ankunft und Auswurf hält die
            // Engine genau dieses Bild, wandert einmal nach steuerbord aus und kehrt zurück,
            // damit beide Schnitte zum Film auf derselben Einstellung liegen.
            let aft = v 1.5 4.5 17.0
            let camP =
                if t < arrivalEnd then w.Position + Vec3.lerp (v 1.5 7.0 40.0) aft (smooth (t / arrivalEnd))
                elif t < ejectReelAt then
                    let swing = sin (Math.PI * (t - arrivalEnd) / (ejectReelAt - arrivalEnd))
                    let angle = 0.5 * swing
                    let radius = 17.0 + 6.0 * swing
                    w.Position + v (1.5 + sin angle * radius) (4.5 + 2.5 * swing) (cos angle * radius)
                else w.Position + Vec3.lerp aft (v 7.0 5.5 27.0) (smooth ((t - ejectReelAt) / 2.2))
            let target =
                if s.WraithImploded then Vec3.lerp w.Position s.CapsulePos (smooth ((t - implodeAt) / 1.4) * 0.5 + 0.5)
                elif s.EjectEmitted then Vec3.lerp w.Position s.CapsulePos (0.5 * smooth ((t - ejectAt) / 1.2))
                else w.Position
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
            lookAtCamera cam camP target 0.9
        | SalvagePickup ->
            let t = s.PhaseTime
            cam.Jolt <- Quat.identity
            if t < 10.0 then
                // Totale: die Kapsel allein im toten Gestein.
                lookAtCamera cam (Vec3.lerp (v -30.0 10.0 38.0) (v -20.0 7.5 28.0) (t / 10.0)) (v 0.0 0.0 0.0) 0.62
            elif t < 18.5 then
                // Gegenschuss über die Kapsel: fern suchen zwei Natriumlichter das Signal.
                let u = (t - 10.0) / 8.5
                lookAtCamera cam (Vec3.lerp (v 6.5 1.4 15.0) (v 5.0 2.2 12.5) u) (v -6.0 9.0 -30.0) 0.8
            elif t < salvageReelAt then
                // Nah an der Kapsel, wie die erste Einstellung des Bergungsfilms.
                let u = (t - 18.5) / (salvageReelAt - 18.5)
                lookAtCamera cam (Vec3.lerp (v -6.8 5.6 8.8) (v -5.6 4.8 7.6) u) (v 0.3 0.1 0.0) 0.7
            else
                // Von vorn unten: Der Schürfer senkt sich auf die Kapsel, greift und zieht über die Kamera ab.
                let reel = t - salvageReelAt
                if reel < 16.0 then
                    let u = smooth (reel / 16.0)
                    lookAtCamera cam (Vec3.lerp (v 3.4 -2.0 14.0) (v 3.2 -2.4 12.5) u) (Vec3.lerp s.CapsulePos s.TugPos 0.35 + v 0.0 1.5 0.0) 0.85
                else
                    // Nach dem Film: Totale von achtern. Der Schürfer zieht mit der Kapsel ins Dunkel ab.
                    let u = smooth ((reel - 16.0) / 14.0)
                    lookAtCamera cam (Vec3.lerp (v -24.0 9.0 -64.0) (v -20.0 7.0 -58.0) u) (s.TugPos + v 0.0 1.0 0.0) (0.72 - 0.2 * u)
        | Done -> ()

    let updateCamera s cam dt = updateCameraWithLook s cam dt false 0.0 0.0

    let private pushDrivePlume (exhaust: InstanceBatch) (halo: InstanceBatch) (camRot: Quat) (pos: Vec3) (rot: Quat) (nozzle: Vec3) (len: float) (w: float) (r: float) (g: float) (b: float) =
        let center = pos + Quat.rotateVec3 rot (v nozzle.X nozzle.Y (nozzle.Z + len * 0.5))
        if exhaust.Count < exhaust.Capacity then
            InstanceBatch.pushTRS exhaust center.X center.Y center.Z rot.X rot.Y rot.Z rot.W w w len r g b 1.0
        let hp = pos + Quat.rotateVec3 rot (v nozzle.X nozzle.Y (nozzle.Z + 0.15))
        if halo.Count < halo.Capacity then
            InstanceBatch.pushTRS halo hp.X hp.Y hp.Z camRot.X camRot.Y camRot.Z camRot.W (w * 2.2) (w * 2.2) (w * 2.2) r g b 1.0

    let private pushBoltMesh (laser: InstanceBatch) (glow: InstanceBatch) (camRot: Quat) (p: Vec3) (vel: Vec3) (len: float) (w: float) (r: float) (g: float) (b: float) =
        let dir = Vec3.normalize vel
        let q = Quat.lookRotation dir Vec3.unitY
        if laser.Count < laser.Capacity then
            InstanceBatch.push laser p q (v w w len) r g b 1.0
        if glow.Count < glow.Capacity then
            InstanceBatch.push glow p camRot (Vec3.one * (w * 4.5)) (r * 0.6) (g * 0.6) (b * 0.6) 1.0

    /// Wie pushBoltMesh, aber in der Bildsprache `look` (siehe BoltVisuals). Ohne Kern:
    /// Die Prolog-Bolzen tragen nur ihre Saumfarbe.
    let private pushBoltLook (laser: InstanceBatch) (glow: InstanceBatch) (camRot: Quat) look seed time (p: Vec3) (vel: Vec3) (len: float) (w: float) (r: float) (g: float) (b: float) =
        let q = Quat.lookRotation (Vec3.normalize vel) Vec3.unitY
        let lit = BoltVisuals.push laser look seed time p.X p.Y p.Z q.X q.Y q.Z q.W len w r g b 0.0 0.0 0.0
        if lit > 0.0 && glow.Count < glow.Capacity then
            let k = 0.6 * lit
            InstanceBatch.push glow p camRot (Vec3.one * (w * 4.5)) (r * k) (g * k) (b * k) 1.0

    /// Kurzname je Verbündetem am Marker, in der Reihenfolge von AllyKind.
    let private allyTags = [| "FTA MERIAN"; "FTA BOLLWERK"; "FTA KRANICH"; "BORA"; "SILEX (CLAIRE)"; "HAGEL" |]

    /// Gleiche Raumprojektion wie im regulären Flug. Die Halbdistanz
    /// entspricht der Reichweite der Lanze. Die Spitze zeigt die Höhe an.
    /// Verbündete sind grüne Deltas, Gegner rot, das gewählte Ziel gold.
    let private drawWingRadar (s: PrologueState) (hud: Hud) =
        let w = s.Wraith
        let range = ArcLance.range * 2.0
        Hud.drawRadarBase hud range 0.0 0.0
        let contact = Hud.radarContact hud range w.Position (Quat.conjugate w.Rotation)
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        // Der Verband steht auch jenseits der Reichweite auf dem Rand, damit die Richtung bleibt.
        for ally in s.Allies do
            if ally.Alive && ally.Kind <> AllyKind.AllyBeryllium then
                contact ally.Position HudContacts.FriendTint HudContacts.Delta (if ally.Kind = AllyKind.AllyOsmium then 4.4 else 3.2) 0.0
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && i <> s.TargetIdx && Vec3.distanceSq e.Position w.Position <= range * range then
                // Claires Verfolger trägt einen Ring um den Punkt.
                if armored e then contact e.Position HudContacts.HostileTint HudContacts.Square 3.2 0.0
                elif i = s.PursuerIdx then contact e.Position HudContacts.HostileTint HudContacts.Circle 4.4 2.0
                else
                    if i = s.CoverTarget then contact e.Position HudContacts.FriendTint HudContacts.Circle 4.8 0.0
                    contact e.Position HudContacts.HostileTint HudContacts.Circle 2.3 2.3
        if claire.Alive then contact claire.Position HudContacts.FriendTint HudContacts.Delta 4.4 1.3
        if s.TargetIdx >= 0 && s.TargetIdx < s.Enemies.Count && s.Enemies.[s.TargetIdx].Alive then
            contact s.Enemies.[s.TargetIdx].Position HudContacts.TargetTint HudContacts.Circle 5.2 1.6
        Hud.drawRadarCenter hud range
        // Neben dem Gravidar ist erst ab dieser Breite Platz bis zur Waffenanzeige.
        if hud.Width >= 816.0 then Hud.drawRadarReadout hud else hud.RadarReadout <- false
        if claire.Alive then
            let role =
                if claire.Hull < 0.2 * claire.MaxHull then "OHNE SCHUB"
                elif claire.Hull < 0.5 * claire.MaxHull then "RÜCKZUG"
                elif s.PursuerIdx >= 0 then "VERFOLGT"
                elif s.ClaireIntent = PilotPersonality.Kind.Loyal then "DECKT DICH"
                elif s.ClaireIntent = PilotPersonality.Kind.Aggressive then "ANGRIFF"
                else "FLÜGEL"
            hud.Ctx.fillStyle <- U3.Case1 HudContacts.FriendTint
            hud.Ctx.textAlign <- "center"
            hud.Ctx.textBaseline <- "top"
            hud.Ctx.fillText ("SILEX · " + role + " · " + HudContacts.distanceText (Vec3.distance claire.Position w.Position), hud.Width * 0.5, hud.Height - 31.0, 174.0)

    let private battleObjective (s: PrologueState) (hud: Hud) =
        let flagship = s.Allies.[int AllyKind.AllyOsmium]
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        let hp = clamp 0.0 1.0 (flagship.Hull / flagship.MaxHull)
        let title = sprintf "NULL-SIGNATUR  /  FTA MERIAN  %.0f %%" (100.0 * hp)
        let hint =
            if s.Returning then "Rückkurs zum Verband"
            elif s.Duel = 1 && s.AceMode = 3 then "VOLLZUG-01 sitzt im Heck · hart ausbrechen!"
            elif s.Duel = 1 && s.AceGuard > -2.0 then
                (if s.AceStage >= 2 then "VOLLZUG-01 brennt · Notschild · letzter Gang" else "VOLLZUG-01 getroffen · Notschild · er setzt neu an")
            elif s.Duel = 1 && s.AceMode = 4 then "VOLLZUG-01 weicht aus · dranbleiben"
            elif s.Duel = 1 then "Duell · VOLLZUG-01 abschießen"
            elif s.Duel = 2 && s.DuelNote > 0.0 then "Duell gewonnen · Schild und Nachbrenner wieder voll"
            elif s.OfferPursuer then "Silex decken · [T] Verfolger erfassen"
            elif s.PursuerIdx >= 0 then "Silex decken · Verfolger ausschalten"
            elif s.MarkTimer > 0.0 then "AETHER hat die Wraith als Sonderziel markiert"
            elif s.ReliefTimer > 0.0 then "Merian entlastet · Schweres Schiff ausgeschaltet"
            elif s.ClaireCovered && s.BattleTime < 74.0 then "Silex · Heck frei"
            elif s.BattleTime < s.ClaireCallUntil && claire.Alive && claire.Hull >= 0.5 * claire.MaxHull then
                "SILEX  »" + s.ClaireCall + "«"
            else "Schütze die Merian vor AETHER."
        let struct (time, direction) = incomingFire s
        let status =
            if time < infinity then
                let tenths = int (ceil (time*10.0))
                let alert = if s.MultiLock then "MEHRFACH-AUFSCHALTUNG · " else ""
                sprintf "%sBESCHUSS · %s · %d,%d s" alert direction (tenths / 10) (tenths % 10)
            elif s.MultiLock then "WARNUNG · MEHRFACH-AUFSCHALTUNG"
            elif s.Wraith.Drift then "DRIFT · Flugrichtung bleibt erhalten · [V] loslassen zum Einlenken"
            else sprintf "Welle %d · %d Abschüsse · [T/N] Ziel · [2] 33 %% Schub · [V] Drift" s.Wave s.Kills
        Hud.drawObjective hud title hint status hp (s.MultiLock || time < infinity)

    /// Totes Gestein am Außenrand von Gütsel: dicht und dunkel wie in den Filmen. Der Weg
    /// der Wraith, des Schürfers und der Kameras bleibt frei.
    let private rockField =
        lazy (
            let mutable seed = 7919
            let next () =
                seed <- (seed * 1103515245 + 12345) &&& 0x7fffffff
                float (seed % 100000) / 100000.0
            // Abstand eines Punkts zur Strecke a-b.
            let toSegment (p: Vec3) (a: Vec3) (b: Vec3) =
                let ab = b - a
                let u = clamp 0.0 1.0 (Vec3.dot (p - a) ab / max 1e-6 (Vec3.lengthSq ab))
                Vec3.distance p (a + ab * u)
            let lanes =
                [| v 0.0 0.0 70.0, v 0.0 0.0 -16.0, 14.0     // Ankunft der Wraith
                   tugFar, tugHold, 20.0                      // Anflug des Schürfers
                   tugHold, v 0.0 0.0 -14.6, 18.0
                   v 0.0 0.0 -14.6, v 0.0 30.0 170.0, 18.0    // Abflug mit der Kapsel
                   v 14.0 2.0 2.0, v 34.0 -2.0 10.0, 6.0 |]   // Weg der Kapsel nach dem Auswurf
            let cameras =
                [| v -4.0 8.0 62.0; v -7.0 11.0 24.0; v -9.5 12.0 18.5; v -3.0 9.0 37.0
                   v -30.0 10.0 38.0; v -20.0 7.5 28.0; v 6.5 1.4 15.0; v 5.0 2.2 12.5
                   v -6.8 5.6 8.8; v 3.4 -2.0 14.0 |]
            let rocks = ResizeArray<struct (Vec3 * float * Vec3 * float)>()
            let mutable tries = 0
            while rocks.Count < 170 && tries < 4000 do
                tries <- tries + 1
                let p = v ((next () - 0.5) * 560.0) ((next () - 0.5) * 260.0) ((next () - 0.5) * 660.0 - 30.0)
                let kind = next ()
                let radius =
                    if kind > 0.94 then 16.0 + next () * 22.0
                    elif kind > 0.62 then 3.5 + next () * 7.5
                    else 0.5 + next () * 2.0
                let axis = Vec3.normalize (v (next () - 0.5) (0.2 + next ()) (next () - 0.5))
                let spin = (next () - 0.5) * 0.12
                let centre = Vec3.length p
                let free =
                    centre > (if radius < 3.0 then 13.0 else 42.0 + radius)
                    && lanes |> Array.forall (fun (a, b, gap) -> toSegment p a b > gap + radius)
                    && cameras |> Array.forall (fun c -> Vec3.distance p c > 7.0 + radius * 2.2)
                if free then rocks.Add(struct (p, radius, axis, spin))
            rocks.ToArray())

    let private dustMotes =
        lazy (
            let mutable seed = 4201
            let next () =
                seed <- (seed * 1103515245 + 12345) &&& 0x7fffffff
                float (seed % 100000) / 100000.0
            Array.init 110 (fun _ ->
                struct (v ((next () - 0.5) * 120.0) ((next () - 0.5) * 60.0) ((next () - 0.5) * 140.0 + 10.0), 0.10 + next () * 0.22)))

    /// Ansage zum Zweikampf in der Bildmitte und Warnung, solange VOLLZUG-01 im Heck sitzt.
    let private duelBanner (s: PrologueState) (hud: Hud) =
        let ctx = hud.Ctx
        let centre = hud.Width * 0.5
        if s.DuelNote > 0.0 && (s.Duel = 1 || s.Duel = 2) then
            let title, sub, tint =
                if s.Duel = 1 then "DUELL · AETHER VOLLZUG-01", "AUDIT-09 schickt den Vollstrecker. Abschießen, bevor er im Heck sitzt.", "#ff7a68"
                else "VOLLZUG-01 ABGESCHRIEBEN", "Duell gewonnen · Schild und Nachbrenner wieder voll", "#8cf0a0"
            let y = hud.Height * 0.25
            ctx.save ()
            ctx.globalAlpha <- clamp 0.0 1.0 (s.DuelNote / 0.6)
            ctx.textAlign <- "center"
            ctx.textBaseline <- "middle"
            ctx.fillStyle <- U3.Case1 "rgba(3, 12, 23, 0.72)"
            ctx.fillRect (centre - 300.0, y - 24.0, 600.0, 66.0)
            ctx.fillStyle <- U3.Case1 tint
            ctx.fillRect (centre - 300.0, y - 24.0, 600.0, 2.0)
            ctx.font <- "600 24px ui-monospace, Consolas, monospace"
            ctx.fillText (title, centre, y, 580.0)
            ctx.font <- "13px ui-monospace, Consolas, monospace"
            ctx.fillStyle <- U3.Case1 "#d6e4ea"
            ctx.fillText (sub, centre, y + 26.0, 580.0)
            ctx.restore ()
            hud.Reserved.Add(HudLayout.rect (centre - 300.0) (y - 24.0) 600.0 66.0)
        elif s.Duel = 1 && s.AceMode = 3 && s.AceIdx >= 0 && s.AceIdx < s.Enemies.Count then
            let range = Vec3.distance s.Wraith.Position s.Enemies.[s.AceIdx].Position
            let y = hud.Height * 0.5 + 104.0
            ctx.save ()
            ctx.globalAlpha <- 0.7 + 0.3 * sin (s.TotalTime * 11.0)
            ctx.textAlign <- "center"
            ctx.textBaseline <- "middle"
            ctx.font <- "600 15px ui-monospace, Consolas, monospace"
            ctx.fillStyle <- U3.Case1 "#ff6b5c"
            ctx.fillText (sprintf "▼ VOLLZUG-01 IM HECK · %.0f m ▼" range, centre, y)
            ctx.restore ()
            hud.Reserved.Add(HudLayout.rect (centre - 150.0) (y - 11.0) 300.0 22.0)

    let private batteryCharge (e: PrologueEnemy) =
        match e.MainBattery, e.BeamMount with
        | Some beam, _ | _, Some (_,beam) -> beam.Charge / beam.Profile.ChargeTime
        | _ -> 0.0

    let private drawBattleHud (s: PrologueState) (hud: Hud) (camera: Camera) (input: InputState) (renderer: Renderer) (batches: Batches) =
        let viewProj = renderer.ViewProj
        let ctx = hud.Ctx
        let w = s.Wraith
        let width, height = hud.Width, hud.Height
        let origin = laserOrigin w
        let forward = Quat.forward w.Rotation
        let project (p: Vec3) = Hud.project hud viewProj p.X p.Y p.Z
        let target = s.TargetIdx
        let active = target >= 0 && target < s.Enemies.Count && s.Enemies.[target].Alive
        let attacker = pickAttacker s
        let depth = if active then Vec3.dot (s.Enemies.[target].Position - origin) forward else 0.0
        let struct (x, y, visible) = Hud.projectSight hud viewProj origin forward depth
        let sight = HudLayout.around x y (if camera.Mode = Cockpit then 68.0 else 38.0)
        ctx.save ()
        Hud.drawFlightFrame hud camera.Mode w.Alive (w.Hull / w.MaxHull) w.Boost w.DamageFlash
        Hud.drawDriftMarker hud viewProj w.Position w.Velocity
        if visible then hud.Reserved.Add sight
        // Alle sechs Verbündeten tragen Name und Entfernung. Claire und das Flaggschiff
        // behalten außerhalb des Bilds einen grünen Randwinkel.
        for ally in s.Allies do
            if ally.Alive then
                let claire = ally.Kind = AllyKind.AllyBeryllium
                let flagship = ally.Kind = AllyKind.AllyOsmium
                Hud.drawFriend hud viewProj w.Position ally.Position allyTags.[int ally.Kind] (ally.Hull / ally.MaxHull)
                    (if claire then 90 elif flagship then 70 else 40) (claire || flagship) false

        // Lage vor den Markern: Zahl der Gegner und die kleinsten Entfernungen.
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive then Hud.noteHostile hud (Vec3.distance w.Position e.Position)
        let marker (e: PrologueEnemy) selected pursuing =
            project e.Position
            let distance = Vec3.distance w.Position e.Position
            let duel = e.Role = AetherRole.Ace
            let attacking = pursuing || duel || enemyObjective s e = "WRAITH"
            if selected || Hud.onScreen hud || attacking || distance < 250.0 || Hud.isNearest hud distance then
                Hud.drawEnemyMarker hud (width / height) e.Radius distance selected (e.HitFlash > 0.35)
                    (batteryCharge e > 0.0) attacking false "" (if pursuing then "VERFOLGER" elif duel then "VOLLZUG-01" else "")
                    (Hud.rangeShown hud x y selected attacking distance)
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && i <> target then marker e false (i = s.PursuerIdx)
        if active then
            let e = s.Enemies.[target]
            marker e true (target = s.PursuerIdx)
            let inView, tx, ty = Hud.onScreen hud, hud.ScreenX, hud.ScreenY
            let lead =
                if armored e then ValueNone
                elif not w.Arc.Selected then laserLead origin e
                elif Vec3.distance w.Position e.Position <= ArcLance.range then ValueSome e.Position
                else ValueNone
            match lead with
            | ValueSome point when visible ->
                project point
                if Hud.onScreen hud then Hud.drawLead hud x y inView tx ty
            | _ -> ()

        // Nur die Anzeige folgt dem Hauptspiel. Die Lanze und Niob behalten ihre Zielregeln.
        Hud.drawReticle hud input camera.Mode camera.OpticsActive x y visible false s.HitMarkerTimer false (s.KillFlashTimer * 0.6 / 1.1)
        if visible && s.Support.LockTime > 0.0 then
            let start = -Math.PI * 0.5
            ctx.strokeStyle <- U3.Case1 "#ffcc7c"
            ctx.lineWidth <- 2.5
            ctx.beginPath ()
            ctx.arc (x,y,27.0,start,start + Math.PI * 2.0 * s.Support.LockTime / lockDuration s.Enemies.[s.Support.LockTarget])
            ctx.stroke ()
        let mutable aimedSystem = ValueNone
        if not w.Arc.Selected then
            let mark (part: CapitalSystem) lead =
                project lead
                if Hud.onScreen hud then
                    let px, py = hud.ScreenX, hud.ScreenY
                    let tint =
                        if part.Integrity <= 0.0 then "#78909f"
                        elif part.Part = CapitalPart.Shield then "#77cfff"
                        else "#ffb366"
                    ctx.strokeStyle <- U3.Case1 tint
                    ctx.lineWidth <- 1.5
                    ctx.strokeRect (px-5.0, py-5.0, 10.0, 10.0)
                    if part.Integrity > 0.0 then
                        ctx.fillStyle <- U3.Case1 tint
                        ctx.fillRect (px-5.0,py+7.0,10.0 * part.Integrity / part.MaxIntegrity,2.0)
                    else
                        ctx.beginPath ()
                        ctx.moveTo (px-5.0,py+5.0)
                        ctx.lineTo (px+5.0,py-5.0)
                        ctx.stroke ()
            let struct (idx, point, strength, system) = laserAssist s mark
            aimedSystem <- system
            if idx >= 0 then
                project point
                if Hud.onScreen hud then
                    ctx.fillStyle <- U3.Case1 "#7fffff"
                    ctx.beginPath ()
                    ctx.arc (hud.ScreenX, hud.ScreenY, 1.5 + 2.0 * strength, 0.0, 2.0 * Math.PI)
                    ctx.fill ()

        Hud.drawGauges hud input 0.0 DuelFlight.Optimum
            { Shield = w.Shield / w.MaxShield; Hull = w.Hull / w.MaxHull
              Speed = Vec3.length w.Velocity; Throttle = w.Throttle; Brake = Input.isDown input GameAction.Brake
              Boost = w.BoostReserve; BoostLocked = w.BoostLocked; MatchSpeed = active && s.MatchTarget = target
              Alive = w.Alive; Overdrive = false }
        WraithPower.draw hud w.Shields w.ShieldSector w.ShieldFlash w.Power (Input.isDown input GameAction.ScanRelic)
        battleObjective s hud
        duelBanner s hud
        if width >= 760.0 then drawWingRadar s hud
        hud.Reserved.Add(HudLayout.rect 0.0 0.0 width 32.0)
        hud.Reserved.Add(HudLayout.rect (width - 248.0) (height - 174.0) 236.0 164.0)
        if s.ActiveRadio.IsSome then
            // Der Funk steht auf kleinen Bildschirmen unter dem Auftrag, sonst über dem Radar.
            if width < 1100.0 || height <= 570.0 then
                hud.Reserved.Add(HudLayout.rect 16.0 124.0 (min 560.0 (width - 268.0)) 88.0)
            else
                hud.Reserved.Add(HudLayout.rect (width * 0.5 - 270.0) (height - 214.0) 540.0 88.0)
        if active then
            let e = s.Enemies.[target]
            let delta = e.Position - w.Position
            let distance = Vec3.length delta
            let closing = Vec3.dot (w.Velocity - e.Velocity) delta / max 0.001 distance
            let charge = batteryCharge e
            let objective = enemyObjective s e
            let state =
                if ValueOption.isSome aimedSystem then
                    let part = ValueOption.get aimedSystem
                    sprintf "%s %.0f %%" part.Label (100.0 * part.Integrity / part.MaxIntegrity)
                elif charge > 0.0 then "STRAHLKANONE LÄDT"
                elif e.IsCapital then
                    let count = e.Systems |> Array.sumBy (fun part -> if part.Integrity <= 0.0 then 1 else 0)
                    sprintf "SYSTEME AUS %d/%d" count e.Systems.Length
                elif armored e then "NUR TORPEDOS"
                elif target = s.PursuerIdx then "VERFOLGT SILEX"
                elif e.Role = AetherRole.Ace then
                    (match s.AceMode with
                     | 3 -> "IM HECK DER WRAITH"
                     | 4 -> "WEICHT AUS"
                     | 1 -> "DREHT AB"
                     | 2 -> "SETZT SICH INS HECK"
                     | _ -> "ANLAUF")
                elif objective = "WRAITH" then "JAGT DIE WRAITH"
                elif e.Role = AetherRole.Line then "FEUERLINIE"
                elif e.Role = AetherRole.Escort then "GELEITSCHUTZ"
                elif e.Role = AetherRole.Wing || e.Role = AetherRole.Hunter then
                    let fi = flightIndex s e.Flight
                    if s.BattleTime >= e.BreakAt && s.BattleTime < e.BreakAt + 1.7 then "WEICHT AUS"
                    elif fi >= 0 && s.Flights.[fi].Held then "RESERVE"
                    elif fi >= 0 && s.Flights.[fi].Leg = 1 then "DREHT AB"
                    elif fi >= 0 && s.Flights.[fi].Leg = 2 then "SAMMELT SICH"
                    else "ANFLUG"
                else "ANGRIFF"
            let box = HudLayout.monitorBox width height sight hud.Reserved
            hud.Reserved.Add box
            let urgent = charge > 0.0 || target = s.PursuerIdx || (e.Role = AetherRole.Ace && s.AceMode = 3)
            if box.H > 104.0 then
                let source =
                    if attacker < 0 then ""
                    else
                        let offset = s.Enemies.[attacker].Position - w.Position
                        TargetMonitor.bearing w.Rotation offset + " " + HudContacts.distanceText (Vec3.length offset)
                HudContacts.drawTargetHeader ctx box e.Name distance closing
                let kind = int e.Kind
                TargetMonitor.draw ctx renderer batches.Monitor batches.Enemies.[kind] kind width height box
                    w.Rotation e.Rotation delta (clamp 0.0 1.0 (e.Hull/e.MaxHull)) e.HitFlash objective source
                HudContacts.drawTargetState ctx box state urgent charge
            else
                let detail = if objective = "—" || state.Contains objective then state else state + " → " + objective
                HudContacts.drawTargetPanel ctx box e.Name distance closing 0.0 0.0 e.Hull e.MaxHull detail urgent charge
        Hud.drawWorldMarkers hud
        ctx.restore ()

    let render
        (renderer: Renderer)
        (camera: Camera)
        (sky: SkyBackdrop)
        (hud: Hud)
        (input: InputState)
        (batches: Batches)
        (asteroids: InstanceBatch[])
        (exhaust: InstanceBatch)
        (halo: InstanceBatch)
        (laser: InstanceBatch)
        (beams: InstanceBatch)
        (rings: InstanceBatch)
        (glow: InstanceBatch)
        (plates: InstanceBatch)
        (streaks: InstanceBatch)
        (dust: InstanceBatch)
        (gpuParticles: GpuParticleSystem)
        (s: PrologueState)
        =
        if Renderer.resize renderer then
            let ratio = min 2.0 (max 1.0 window.devicePixelRatio)
            let w = max 1 (int (hud.Canvas.clientWidth * ratio))
            let h = max 1 (int (hud.Canvas.clientHeight * ratio))
            if hud.Canvas.width <> float w || hud.Canvas.height <> float h || hud.Ratio <> ratio then
                Hud.resize hud w h ratio

        Camera.updateMatrices camera (Renderer.aspect renderer)
        GpuParticles.setClock gpuParticles s.TotalTime
        Lights.clearPoints renderer.Lights

        let inGuetsel = s.Phase = GuetselEject || s.Phase = SalvagePickup
        // Der Sektor hat kein Register und keinen Planeten, der Außenrand von Gütsel liegt
        // im Dunkeln: So zeigen es die Filme, und so bleibt der Schnitt unauffällig.
        sky.BodyGain <- 0.0
        sky.Gain <- if inGuetsel then 0.42 else 0.85
        if inGuetsel then
            Lights.setSun renderer.Lights -0.52 0.62 0.58 0.50 0.56 0.68
            Lights.setAmbient renderer.Lights 0.030 0.038 0.052
            renderer.ClearColor.[0] <- 0.003f
            renderer.ClearColor.[1] <- 0.005f
            renderer.ClearColor.[2] <- 0.012f
        else
            Lights.setSun renderer.Lights -0.45 0.58 -0.68 0.82 0.90 1.05
            Lights.setAmbient renderer.Lights 0.09 0.12 0.18
            renderer.ClearColor.[0] <- 0.002f
            renderer.ClearColor.[1] <- 0.004f
            renderer.ClearColor.[2] <- 0.011f

        // Leeren der gemeinsamen Additiv-Batches
        InstanceBatch.clear exhaust
        InstanceBatch.clear halo
        InstanceBatch.clear laser
        InstanceBatch.clear beams
        InstanceBatch.clear rings
        InstanceBatch.clear streaks
        InstanceBatch.clear glow
        InstanceBatch.clear dust

        InstanceBatch.clear batches.Wraith
        InstanceBatch.clear batches.Spectre
        InstanceBatch.clear batches.Capsule
        InstanceBatch.clear batches.Tug
        for b in batches.Allies do InstanceBatch.clear b
        for b in batches.Enemies do InstanceBatch.clear b

        let flicker = 0.92 + 0.08 * sin (s.TotalTime * 68.0)

        if not inGuetsel then
            // Wraith (im Cockpit-Modus ausblenden, damit die Haube nicht in der Linse klebt)
            let w = s.Wraith
            // In der Eröffnung fällt das Tarnfeld: erst zeichnet eine Cyan-Linie die Kanten von der
            // Nase zum Heck nach, dann tritt der Rumpf aus dem Schwarz hervor.
            let reveal = wraithReveal s
            let shown = smooth ((reveal - 0.25) / 0.75)
            if not (s.Phase = Battle && camera.Mode = Cockpit) then
                if shown > 0.0 then
                    let tint = (1.0 + w.HitFlash * 0.45) * shown
                    InstanceBatch.push batches.Wraith w.Position w.Rotation Vec3.one tint tint tint (w.HitFlash * 0.25)
                    let pLen = (5.2 + w.Boost * 10.5) * flicker * shown
                    for nz, rad in StealthWingMeshes.wraithDrives do
                        pushDrivePlume exhaust halo camera.Rotation w.Position w.Rotation nz pLen (rad * 0.95) 0.18 0.88 1.0
                if reveal < 1.0 then
                    let front = reveal * 2.4
                    let fade = 1.0 - smooth ((reveal - 0.5) / 0.5)
                    // Getarnt bleibt nur ein Flimmern an den Kanten.
                    let idle (along: float) = if reveal <= 0.0 then 0.06 + 0.05 * sin (s.TotalTime * 23.0 + along * 9.0) else 0.0
                    let edge (a: Vec3) (b: Vec3) (along: float) =
                        let power = max (idle along) (clamp 0.0 1.0 ((front - along) * 4.0) * fade)
                        if power > 0.01 then
                            let from = w.Position + Quat.rotateVec3 w.Rotation a
                            let axis = Quat.rotateVec3 w.Rotation (b - a)
                            InstanceBatch.push beams from (Quat.lookRotation axis Vec3.up) (Vec3(0.07, 0.07, Vec3.length axis)) (0.22 * power) (1.25 * power) (1.55 * power) 1.0
                    edge (v 0.0 0.9 -5.6) (v 0.0 1.1 1.1) 0.15
                    edge (v 0.0 1.1 1.1) (v 0.0 0.9 7.0) 0.57
                    for side in [ -1.0; 1.0 ] do
                        edge (v 0.0 0.1 -8.0) (v (side * 1.8) 0.0 -2.8) 0.0
                        edge (v (side * 1.8) -0.05 -2.8) (v (side * 3.8) -0.1 -0.8) 0.32
                        edge (v (side * 3.8) -0.1 -0.8) (v (side * 6.85) 0.26 3.8) 0.45
                        edge (v (side * 6.85) 0.26 3.8) (v (side * 6.85) 0.26 5.85) 0.74
                        edge (v (side * 6.85) 0.26 5.85) (v (side * 1.8) -0.05 5.4) 0.84
                    if reveal > 0.0 && front < 1.0 then
                        // Die Abtastfront wandert von der Nase zum Heck.
                        let scan = w.Position + Quat.rotateVec3 w.Rotation (v 0.0 0.6 (-8.0 + 16.0 * front))
                        InstanceBatch.push glow scan camera.Rotation (Vec3.one * 2.6) 0.2 1.1 1.4 1.0
                        Lights.addPoint renderer.Lights scan.X scan.Y scan.Z 26.0 0.2 0.9 1.0 2.2
            Lights.addPoint renderer.Lights w.Position.X w.Position.Y w.Position.Z 48.0 0.16 0.85 1.0 (1.4 * shown)
            if s.Phase = EmergencyJump then
                // Die getroffene Maschine zieht Rauch und Funken nach, bis das Sprungfeld lädt.
                let reel = s.PhaseTime - jumpReelAt
                let wound = w.Position + Quat.rotateVec3 w.Rotation (v 3.6 0.7 1.5)
                let ember = 0.5 + 0.5 * sin (s.TotalTime * 31.0)
                InstanceBatch.push halo wound camera.Rotation (Vec3.one * (0.9 + 1.1 * ember)) 1.2 0.45 0.1 1.0
                Lights.addPoint renderer.Lights wound.X wound.Y wound.Z 14.0 1.0 0.36 0.10 (0.7 + 0.7 * ember)
                if s.TotalTime - s.LastSmoke >= 0.04 then
                    s.LastSmoke <- s.TotalTime
                    // Grauer Rauch bleibt hinter der Maschine zurück, Funken stieben quer heraus.
                    let back = w.Velocity * 0.3
                    let phase = s.TotalTime * 43.0
                    let spark = Quat.rotateVec3 w.Rotation (v (sin phase * 5.0) (2.0 + cos (phase * 1.3) * 4.0) (6.0 + cos phase * 5.0))
                    GpuParticles.emit gpuParticles ParticleRecipes.rockDust s.TotalTime wound.X wound.Y wound.Z back.X (back.Y + 0.8) back.Z 2.6 4.2 0.4 0.41 0.45
                    if sin (phase * 0.7) > 0.2 then
                        GpuParticles.emit gpuParticles ParticleRecipes.spark s.TotalTime wound.X wound.Y wound.Z (w.Velocity.X * 0.6 + spark.X) (w.Velocity.Y * 0.6 + spark.Y) (w.Velocity.Z * 0.6 + spark.Z) 0.5 1.0 1.0 0.7 0.3
                if reel > 5.3 then
                    // Das Sprungfeld lädt an den Flügelkanten, voraus reißt der Raum auf.
                    let charge = clamp 0.0 1.0 ((reel - 5.3) / 2.0)
                    for side in [ -1.0; 1.0 ] do
                        for along in [ 0.45; 0.75; 1.0 ] do
                            let edge = w.Position + Quat.rotateVec3 w.Rotation (v (side * 7.6 * along) 0.2 (1.0 + 2.2 * along))
                            InstanceBatch.push halo edge camera.Rotation (Vec3.one * ((2.0 + 3.5 * charge) * flicker)) (0.2 * charge) (1.1 * charge) (1.4 * charge) 1.0
                    let rift = w.Position + Quat.forward w.Rotation * 46.0
                    let size = 8.0 + 48.0 * charge * charge
                    if not s.JumpSnapEmitted then
                        InstanceBatch.push rings rift camera.Rotation (Vec3.one * size) (0.16 * charge) (0.92 * charge) charge 1.0
                        InstanceBatch.push glow rift camera.Rotation (Vec3.one * (size * 0.5)) (0.1 * charge) (0.6 * charge) (0.75 * charge) 1.0
                    Lights.addPoint renderer.Lights rift.X rift.Y rift.Z 160.0 0.2 0.9 1.0 (3.0 * charge)

            // Ferne Spectre-Silhouette (Opening)
            if s.Phase = Opening && s.SpectreAlpha > 0.02 then
                let a = s.SpectreAlpha
                InstanceBatch.push batches.Spectre s.SpectrePos (Quat.fromAxisAngle Vec3.unitY -0.6) (Vec3.one * 2.5) a a a (a * 0.25)

            // FTA-Verband
            let smokeDue = s.TotalTime - s.LastSmoke >= 0.03
            for ally in s.Allies do
                if ally.Alive then
                    let idx = int ally.Kind
                    let t = 1.0 + ally.HitFlash * 0.5
                    InstanceBatch.push batches.Allies.[idx] ally.Position ally.Rotation Vec3.one t t t (ally.HitFlash * 0.2)
                    let drives =
                        match ally.Kind with
                        | AllyKind.AllyOsmium -> FtaMeshes.osmiumDrives
                        | AllyKind.AllyWolfram -> FtaMeshes.wolframDrives
                        | AllyKind.AllyIridium -> FtaMeshes.iridiumDrives
                        | AllyKind.AllyRhodium -> FtaMeshes.rhodiumDrives
                        | AllyKind.AllyBeryllium -> FtaMeshes.berylliumDrives
                        | _ -> FtaMeshes.niobDrives
                    let damaged = ally.Kind = AllyKind.AllyBeryllium && ally.Hull < ally.MaxHull
                    // Die Iridium verliert nach dem Tanktreffer Schub und treibt später ganz.
                    let tug = ally.Kind = AllyKind.AllyIridium
                    let drifting = (damaged && ally.Hull < ally.MaxHull * 0.2) || (tug && s.Beats &&& BeatTugDown <> 0)
                    for nz, rad in drives do
                        if damaged && nz.X > 0.0 then
                            let pos = ally.Position + Quat.rotateVec3 ally.Rotation nz
                            InstanceBatch.push halo pos camera.Rotation (Vec3.one * (4.5 * flicker)) 1.1 0.22 0.04 1.0
                            if smokeDue then
                                let jet = Quat.forward ally.Rotation * -9.0
                                GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime pos.X pos.Y pos.Z jet.X jet.Y jet.Z 1.2 4.0 0.8 1.05 1.6
                                GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime pos.X pos.Y pos.Z jet.X jet.Y jet.Z 0.45 1.8 1.0 0.55 0.25
                        elif not drifting then
                            let power = if damaged then 0.35 elif tug && s.Beats &&& BeatTankHit <> 0 then 0.5 else 1.0
                            pushDrivePlume exhaust halo camera.Rotation ally.Position ally.Rotation nz (rad * 3.4 * flicker * power) (rad * 0.9) 1.0 0.66 0.28
                    // Brände dort, wo der Funk die Treffer meldet.
                    let fire (spot: Vec3) (size: float) =
                        let pos = ally.Position + Quat.rotateVec3 ally.Rotation spot
                        InstanceBatch.push halo pos camera.Rotation (Vec3.one * (16.0 * size * flicker)) 1.1 0.22 0.04 1.0
                        InstanceBatch.push halo pos camera.Rotation (Vec3.one * (6.5 * size * flicker)) 1.7 0.85 0.28 1.0
                        Lights.addPoint renderer.Lights pos.X pos.Y pos.Z (70.0 * size) 1.0 0.42 0.12 (2.4 * flicker)
                        if smokeDue then
                            // Funken stieben in wechselnde Richtungen, der Rauch zieht nach achtern ab.
                            let phase = s.TotalTime * 37.0
                            let spark = Vec3(sin phase, 0.6 + cos (phase * 1.7), cos phase) * (7.0 * size)
                            let drift = Quat.forward ally.Rotation * -6.0 + Vec3.unitY * 3.0
                            GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime pos.X pos.Y pos.Z drift.X drift.Y drift.Z 2.6 (7.0 * size) 0.8 1.05 1.6
                            GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime pos.X pos.Y pos.Z spark.X spark.Y spark.Z 0.9 (3.0 * size) 1.0 0.55 0.25
                            GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime pos.X pos.Y pos.Z -spark.Z spark.Y spark.X 0.7 (2.2 * size) 1.0 0.7 0.3
                    match ally.Kind with
                    | AllyKind.AllyWolfram when s.Beats &&& BeatBowCut <> 0 -> fire (v 0.0 10.0 -104.0) 3.0
                    | AllyKind.AllyIridium when s.Beats &&& BeatTankHit <> 0 ->
                        fire (v -23.5 5.0 22.0) (if s.Beats &&& BeatTugDown <> 0 then 2.2 else 1.4)
                    | _ -> ()
            if smokeDue then s.LastSmoke <- s.TotalTime

            // AETHER-Verband
            for e in s.Enemies do
                if e.Alive then
                    let idx = int e.Kind
                    let t = 1.0 + e.HitFlash * 0.8
                    InstanceBatch.push batches.Enemies.[idx] e.Position e.Rotation Vec3.one t t t (e.HitFlash * 0.4)
                    for part in e.Systems do
                        if part.Integrity <= 0.0 then
                            let pos = systemPosition e part
                            InstanceBatch.push halo pos camera.Rotation (Vec3.one * (part.Radius * 1.5 * flicker)) 1.2 0.28 0.04 1.0
                            if smokeDue then
                                let drift = e.Velocity + Vec3.unitY * 4.0
                                GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime pos.X pos.Y pos.Z drift.X drift.Y drift.Z 2.2 part.Radius 0.85 1.05 1.6
                    match e.BeamMount with
                    | Some (_, beam) when s.Phase = Battle && beam.Charge > 0.0 ->
                        BeamVisuals.push beams glow renderer.Lights camera.Rotation s.TotalTime beam beam.Emitter beam.Impact (if e.IsCapital then 2.5 else 1.4)
                    | _ -> ()
                    // Hauptbatterie: über zwei Kilometer sichtbar, darum breiter als ein Turmstrahl.
                    match e.MainBattery with
                    | Some beam when s.Phase = Battle && beam.Charge > 0.0 ->
                        let charge = beam.Charge / beam.Profile.ChargeTime
                        let pulse = 0.92 + 0.08 * sin (s.TotalTime * 37.0)
                        InstanceBatch.push glow beam.Emitter camera.Rotation (Vec3.one * (46.0 * charge * pulse)) (2.4 * charge) (0.35 * charge) (0.55 * charge) 1.0
                        if beam.Firing then
                            let axis = beam.Impact - beam.Emitter
                            let rotation = Quat.lookRotation axis Vec3.up
                            let length = Vec3.length axis
                            let layer (width: float) r g b =
                                InstanceBatch.push beams beam.Emitter rotation (Vec3(width * pulse, width * pulse, length)) r g b 1.0
                            layer 7.5 0.22 0.006 0.03
                            layer 3.2 1.9 0.12 0.24
                            layer 1.1 2.4 1.5 1.3
                            InstanceBatch.push glow beam.Impact camera.Rotation (Vec3.one * (70.0 * pulse)) 2.4 0.5 0.4 1.0
                            Lights.addPoint renderer.Lights beam.Impact.X beam.Impact.Y beam.Impact.Z 120.0 1.0 0.22 0.2 (3.2 * pulse)
                    | _ -> ()
                    let drives =
                        match e.Kind with
                        | AetherKind.KindMargay -> AetherWingMeshes.margayDrives
                        | AetherKind.KindOcelot -> AetherWingMeshes.ocelotDrives
                        | AetherKind.KindCaracal -> AetherWingMeshes.caracalDrives
                        | AetherKind.KindServal -> AetherFleetMeshes.servalDrives
                        | AetherKind.KindGepard -> AetherFleetMeshes.gepardDrives
                        | AetherKind.KindPanther -> AetherFleetMeshes.pantherDrives
                        | _ -> AetherFleetMeshes.smilodonDrives
                    if not (disabled e CapitalPart.Drive) then
                        for nz, rad in drives do
                            pushDrivePlume exhaust halo camera.Rotation e.Position e.Rotation nz (rad * 3.6 * flicker) (rad * 0.9) 1.0 0.24 0.30

            if s.Phase = Battle && w.Arc.SinceShot < 0.22 then
                let muzzle = w.Position + Quat.rotateVec3 w.Rotation (v 0.0 0.0 -8.0)
                ArcVisuals.push beams glow renderer.Lights camera.Rotation w.Arc muzzle (fun i -> s.Enemies.[i].Position)

            if s.Phase = Battle && s.Support.InFlight >= 0 then
                let torp = s.Support
                let direction = Vec3.normalize torp.Velocity
                let burn = clamp 0.0 1.0 ((16.0 - torp.Life - 0.06)*11.0)
                let range = Vec3.distance torp.Position s.Enemies.[torp.InFlight].Position
                let close = clamp 0.0 1.0 (1.0-range/220.0)
                pushBoltMesh laser glow camera.Rotation torp.Position torp.Velocity 3.8 1.2 1.0 0.65 0.28
                if burn > 0.0 then
                    let length = burn*(18.0+1.6*sin(s.TotalTime*37.0))
                    pushBoltMesh laser glow camera.Rotation (torp.Position-direction*(1.7+length*0.5))
                        torp.Velocity length 0.86 1.7 0.48 0.08
                if close > 0.0 then
                    InstanceBatch.push glow (torp.Position+direction*1.9) camera.Rotation
                        (Vec3.one*(1.2+3.0*close)) (2.2*close) (0.54*close) 0.1 1.0
                Lights.addPoint renderer.Lights torp.Position.X torp.Position.Y torp.Position.Z 24.0 1.0 0.50 0.12 2.5

            // FTA-Punktabwehr: kurzer Bernsteinstrahl von der Besatzung zum abgefangenen Bolzen.
            if s.Phase = Battle && s.CoverFlash > 0.0 then
                let axis = s.CoverImpact - s.CoverOrigin
                let fade = s.CoverFlash / 0.16
                InstanceBatch.push beams s.CoverOrigin (Quat.lookRotation axis Vec3.up) (Vec3(0.32, 0.32, Vec3.length axis)) (2.4 * fade) (1.3 * fade) (0.25 * fade) 1.0
                InstanceBatch.push glow s.CoverImpact camera.Rotation (Vec3.one * 4.0) (2.2 * fade) (1.25 * fade) (0.3 * fade) 1.0

            // Bolzen
            // In der Eröffnung fallen die Salven aus über einem Kilometer: Ferne Bolzen werden als
            // Leuchtspur gezeichnet. Im Gefecht geht das in drei Sekunden auf das normale Maß zurück.
            let tracer =
                if s.Phase = Opening then 1.0
                elif s.Phase = Battle && s.FromFilm then 1.0 - smooth (s.PhaseTime / 3.0)
                else 0.0
            // Jede Seite hat ihre Bildsprache (CombatVfx.Look*): Die Wraith schießt hohle
            // Randfäden ohne Lichthof, die FTA rauscht analog, AETHER feuert ruhige Pakete.
            let mutable n = 0
            for b in s.Bolts do
                if b.Alive then
                    n <- n + 1
                    let far =
                        if tracer <= 0.0 then 1.0
                        else 1.0 + tracer * clamp 0.0 9.0 (Vec3.distance camera.Position b.Position / 140.0 - 1.0)
                    let seed = float n * 0.618
                    match b.Team with
                    | 0 -> pushBoltLook laser glow camera.Rotation CombatVfx.LookHollow seed s.TotalTime b.Position b.Velocity 10.5 0.6 0.3 1.7 1.9
                    | 1 -> pushBoltLook laser glow camera.Rotation CombatVfx.LookFlicker seed s.TotalTime b.Position b.Velocity (9.0 * far) (0.34 * far) 1.0 0.72 0.28
                    | _ -> pushBoltLook laser glow camera.Rotation CombatVfx.LookPackets seed s.TotalTime b.Position b.Velocity (12.5 * far) (0.42 * far) 1.0 0.22 0.32
        else
            // Außenrand Gütsel (Phase 4 & 5)
            let w = s.Wraith
            if s.Phase = GuetselEject && not s.WraithImploded then
                let t = s.PhaseTime
                InstanceBatch.push batches.Wraith w.Position w.Rotation Vec3.one 1.0 1.0 1.0 (if t > ejectAt then 0.65 else 0.15)
                // Schaden am Steuerbordtriebwerk: Funken und grauer Rauch nach steuerbord, wie im Film.
                let wound = w.Position + Quat.rotateVec3 w.Rotation (v 3.0 0.8 2.6)
                let ember = 0.5 + 0.5 * sin (s.TotalTime * 27.0)
                InstanceBatch.push halo wound camera.Rotation (Vec3.one * (0.7 + 0.9 * ember)) 1.3 0.6 0.16 1.0
                Lights.addPoint renderer.Lights wound.X wound.Y wound.Z 12.0 1.0 0.45 0.12 (0.6 + 0.8 * ember)
                if s.TotalTime - s.LastSmoke >= 0.07 then
                    s.LastSmoke <- s.TotalTime
                    let phase = s.TotalTime * 39.0
                    // Die Partikel addieren sich auf: einzeln fast schwarz, erst die Fahne wird grau.
                    GpuParticles.emit gpuParticles ParticleRecipes.rockDust s.TotalTime wound.X wound.Y wound.Z (4.2 + sin phase) (0.7 + 0.5 * cos (phase * 0.7)) 3.4 3.2 2.4 0.085 0.09 0.1
                    if sin (phase * 0.6) > 0.1 then
                        GpuParticles.emit gpuParticles ParticleRecipes.spark s.TotalTime wound.X wound.Y wound.Z (4.0 + sin phase * 5.0) (2.0 + cos (phase * 1.3) * 4.0) (2.0 + cos phase * 5.0) 0.5 1.0 1.0 0.7 0.3
                // Vor der Spurenvernichtung laufen die Triebwerke ein letztes Mal hoch.
                let surge = clamp 0.0 1.0 ((t - ejectAt - 1.9) / (implodeAt - ejectAt - 1.9))
                if surge > 0.0 then
                    for nz, rad in StealthWingMeshes.wraithDrives do
                        let pos = w.Position + Quat.rotateVec3 w.Rotation nz
                        InstanceBatch.push halo pos camera.Rotation (Vec3.one * ((2.0 + 13.0 * surge * surge) * flicker)) (0.3 * surge) (1.5 * surge) (1.9 * surge) 1.0
                    Lights.addPoint renderer.Lights w.Position.X w.Position.Y (w.Position.Z + 6.0) 90.0 0.2 0.9 1.0 (4.0 * surge)
            if s.Phase = SalvagePickup || s.EjectEmitted then
                // Im Bergungsfilm ist die Kapsel bereift: heller als beim Auswurf.
                let frost = if s.Phase = SalvagePickup then 2.3 else 1.0
                InstanceBatch.push batches.Capsule s.CapsulePos s.CapsuleRot Vec3.one frost frost (frost * 1.06) 0.0
                let strobeOn =
                    if s.Phase = SalvagePickup then not s.TugClampEmitted && beaconActive s.BeaconTimer
                    else beaconActive s.PhaseTime
                if strobeOn then
                    let sp = s.CapsulePos + Quat.rotateVec3 s.CapsuleRot (v 0.0 1.38 0.18)
                    InstanceBatch.push halo sp camera.Rotation (Vec3.one * 3.4) 1.25 0.12 0.08 1.0
                    Lights.addPoint renderer.Lights sp.X sp.Y sp.Z 32.0 1.0 0.14 0.10 1.8
            if s.Phase = SalvagePickup then
                InstanceBatch.push batches.Tug s.TugPos s.TugRot Vec3.one 0.52 0.44 0.37 0.0
                for nz, rad in CivilTrafficMeshes.tugDrives do
                    pushDrivePlume exhaust halo camera.Rotation s.TugPos s.TugRot nz (rad * 2.8 * flicker) (rad * 0.85) 0.28 0.78 1.0
                // Warme gelbe Natrium-Scheinwerfer des Rand-Schürfers „Kalte Ader“. Aus der Ferne
                // sind es zwei Lichtpunkte, erst über der Kapsel fällt ihr Kegel auf das Gestein.
                let range = Vec3.distance s.TugPos s.CapsulePos
                let near = clamp 0.0 1.0 ((150.0 - range) / 110.0)
                for sx in [ -4.25; 4.25 ] do
                    let lampPos = s.TugPos + Quat.rotateVec3 s.TugRot (v sx 2.42 -6.2)
                    let glint = 4.8 + Vec3.distance lampPos camera.Position * 0.035
                    InstanceBatch.push halo lampPos camera.Rotation (Vec3.one * glint) 1.5 1.05 0.36 1.0
                    InstanceBatch.push halo lampPos camera.Rotation (Vec3.one * (glint * 0.42)) 2.2 1.9 1.2 1.0
                    if near > 0.0 then
                        // Im Eisstaub streut das Licht zwischen den Lampen und der Kapsel.
                        let samples = min 60 (max 6 (int (Vec3.distance lampPos s.CapsulePos * 0.8)))
                        for j in 1 .. samples do
                            let u = float j / float samples
                            let p = Vec3.lerp lampPos s.CapsulePos u
                            let power = 0.011 * near * (1.0 - 0.85 * u)
                            InstanceBatch.push halo p camera.Rotation (Vec3.one * (3.8 + u * 5.0)) power (power * 0.64) (power * 0.18) 1.0
                Lights.addPoint renderer.Lights (s.CapsulePos.X) (s.CapsulePos.Y + 4.0) (s.CapsulePos.Z - 10.0) 85.0 1.0 0.72 0.28 (3.0 * near)
            // Schwebender Eisstaub fängt das wenige Licht.
            let motes = dustMotes.Force()
            for i in 0 .. motes.Length - 1 do
                let struct (p, size) = motes.[i]
                let twinkle = 0.55 + 0.45 * sin (s.TotalTime * 0.9 + float i * 1.7)
                let c = 0.10 * twinkle
                InstanceBatch.push halo p camera.Rotation (Vec3.one * size) c (c * 1.1) (c * 1.3) 1.0

        ShipBreakup.push s.Breakups s.TotalTime camera.Rotation plates streaks glow rings renderer.Lights

        // Explosionen & Cyan-Phasenringe
        for bl in s.Blasts do
            let u = clamp 0.0 1.0 (bl.Age / bl.Duration)
            let fade = 1.0 - u
            let size = bl.MaxScale * (0.2 + u * 0.8)
            let r, g, b =
                if bl.Kind = 1 then 0.16, 0.92, 1.0
                elif bl.Kind = 2 then 0.35, 0.78, 1.0
                elif bl.Kind = 3 then 1.0, 0.25, 0.32
                else 1.0, 0.58, 0.20
            if bl.Kind = 5 && u > 0.15 then
                InstanceBatch.push rings bl.Position camera.Rotation (Vec3.one * ((u-0.15)*bl.MaxScale*1.7))
                    (1.8*fade) (0.58*fade) (0.18*fade) 1.0
            if (bl.Kind < 3 || bl.Kind = 5) && rings.Count < rings.Capacity then
                InstanceBatch.push rings bl.Position camera.Rotation (Vec3.one * size) (r * fade) (g * fade) (b * fade) 1.0
            if glow.Count < glow.Capacity then
                InstanceBatch.push glow bl.Position camera.Rotation (Vec3.one * (size * 0.65)) (r * fade) (g * fade) (b * fade) 1.0
            Lights.addPoint renderer.Lights bl.Position.X bl.Position.Y bl.Position.Z (size * 2.2) r g b (fade * 3.0)

        renderer.VeilDensity <- if inGuetsel then 0.38 else 0.0
        renderer.HazeNear <- if inGuetsel then 180.0 else 900.0
        renderer.HazeFar <- if inGuetsel then 1800.0 else 8000.0

        Renderer.beginFrame renderer camera.View camera.Projection camera.Position
        SkyBackdrop.draw renderer sky camera (if inGuetsel then 0 else -1)

        if inGuetsel then
            for ab in asteroids do
                InstanceBatch.clear ab
            if asteroids.Length > 0 then
                let rocks = rockField.Force()
                for i in 0 .. rocks.Length - 1 do
                    let struct (pos, rad, axis, spin) = rocks.[i]
                    let batch = asteroids.[i % asteroids.Length]
                    let shade = 0.17 + 0.05 * float (i % 4)
                    InstanceBatch.push batch pos (Quat.fromAxisAngle axis (float i * 0.9 + s.TotalTime * spin)) (Vec3.one * rad) shade (shade * 1.04) (shade * 1.14) 0.0
                for ab in asteroids do
                    if ab.Count > 0 then Renderer.draw renderer ab

        Renderer.draw renderer batches.Wraith
        Renderer.draw renderer batches.Spectre
        Renderer.draw renderer batches.Capsule
        Renderer.draw renderer batches.Tug
        for b in batches.Allies do Renderer.draw renderer b
        for b in batches.Enemies do Renderer.draw renderer b
        Renderer.draw renderer plates

        Renderer.draw renderer exhaust
        Renderer.draw renderer halo
        Renderer.draw renderer laser
        if beams.Count > 0 then Renderer.draw renderer beams
        Renderer.draw renderer rings
        Renderer.draw renderer streaks
        Renderer.draw renderer glow
        GpuParticles.draw renderer gpuParticles camera.View camera.Fov 0.0 0.0 0.0
        Renderer.setEffects renderer s.Wraith.Boost s.Wraith.DamageFlash
        Renderer.endFrame renderer
        Hud.clear hud

        if s.Phase = Battle && hud.Width > 0.0 && hud.Height > 0.0 then
            drawBattleHud s hud camera input renderer batches

    // ---------------------------------------------------------------------------------
    //  Browser-Adapter: Audio (Sound.fs + leichte WebAudio-Signale + Voxtral-Funk-MP3s)
    //  sowie DOM-Overlay & optionaler Two-Reel-Video-Loader (mit In-Engine-Fallback)
    // ---------------------------------------------------------------------------------

    [<Emit("""(() => {
        if (typeof window === "undefined") return null;
        if (window.__space2601PrologAudio) return window.__space2601PrologAudio;
        let ctx = null;
        let currentVoice = null;
        let voiceEndsAt = 0;
        let musicBus = null;
        let musicFilter = null;
        let musicActive = false;
        let wakeAmbGain = null;
        let wakeAmbSrc = null;
        let wakeAmbActive = false;
        let wakeScanIdx = 0;
        let dockReverb = null;
        const getDockReverb = (c) => {
            if (dockReverb) return dockReverb;
            const sr = c.sampleRate;
            const len = Math.max(1, Math.floor(sr * 0.55));
            const pre = Math.floor(sr * 0.014);
            const buf = c.createBuffer(2, len, sr);
            let seed = 260126;
            const rnd = () => { seed = (seed * 1103515245 + 12345) & 0x7fffffff; return (seed / 0x7fffffff) * 2 - 1; };
            for (let ch = 0; ch < 2; ch++) {
                const d = buf.getChannelData(ch);
                let lp = 0;
                for (let i = pre; i < len; i++) {
                    const t = (i - pre) / (len - pre);
                    const raw = rnd() * Math.pow(1 - t, 2.7);
                    lp = lp * 0.72 + raw * 0.28;
                    d[i] = lp;
                }
            }
            dockReverb = c.createConvolver();
            dockReverb.buffer = buf;
            return dockReverb;
        };
        const musicTracks = {
            calm: ["/assets/sfx/music_calm_lyria.mp3", "/assets/sfx/music_calm.wav"],
            combat: ["/assets/sfx/music_combat_lyria.mp3", "/assets/sfx/music_combat.wav"],
            aether: ["/assets/sfx/music_aether.wav"]
        };
        const musicBuffers = Object.create(null);
        const musicLoading = Object.create(null);
        const musicGains = Object.create(null);
        const musicSrcs = Object.create(null);
        // Vorladen und Wiedergabe teilen sich denselben Dekodierauftrag.
        const voices = new Map();
        let voiceRequest = 0, currentNoise = null, output = null, silent = false;
        // Die Voxtral-Aufnahmen kommen ungleich laut aus der Erzeugung: die verdichteten
        // FTA-Kampfzeilen um −14 dBFS, Bordsystem, AETHER und Gütsel-Funk um −23 dBFS.
        // Beim Dekodieren wird jede Zeile auf dieselbe Sprechlautheit gebracht.
        const voiceGain = new WeakMap();
        const speechGain = buf => {
            const data = buf.getChannelData(0), win = Math.max(1, Math.round(buf.sampleRate * 0.05));
            const floor = 0.0056 * 0.0056; // −45 dBFS: Atempausen zählen nicht mit
            let sum = 0, count = 0;
            for (let o = 0; o + win <= data.length; o += win) {
                let e = 0;
                for (let i = o; i < o + win; i++) e += data[i] * data[i];
                e /= win;
                if (e > floor) { sum += e; count++; }
            }
            // Ziel ≈ −16 dBFS über die gesprochenen Stellen.
            return count ? Math.max(0.5, Math.min(3.2, 0.16 / Math.sqrt(sum / count))) : 1;
        };
        // Weiche Spitzenbegrenzung hinter der Anhebung: bis 0,8 linear, darüber sanft gegen 1.
        // Der Eingang wird halbiert angeliefert, damit die Kurve Spitzen bis 2,0 abdeckt.
        const peakCurve = (() => {
            const n = 2048, curve = new Float32Array(n);
            for (let i = 0; i < n; i++) {
                const x = ((i * 2) / (n - 1) - 1) * 2, a = Math.abs(x);
                curve[i] = Math.sign(x) * (a <= 0.8 ? a : 0.8 + 0.2 * Math.tanh((a - 0.8) / 0.2));
            }
            return curve;
        })();
        const loadVoice = (id) => {
            if (voices.has(id)) return voices.get(id);
            const c = ensure();
            if (!c) return Promise.resolve(null);
            const task = fetch("/assets/sfx/" + id + ".mp3")
                .then(r => { if (!r.ok) throw Error("voice " + id); return r.arrayBuffer(); })
                .then(data => c.decodeAudioData(data))
                .then(buf => { voiceGain.set(buf, speechGain(buf)); return buf; })
                .catch(() => null);
            voices.set(id, task);
            return task;
        };
        const releaseVoice = () => {
            for (const source of [currentVoice, currentNoise]) {
                if (source) try { source.stop(); } catch {}
            }
            currentVoice = currentNoise = null;
            voiceEndsAt = 0;
        };
        const getVol = (ch) => {
            try {
                const raw = JSON.parse(localStorage.getItem("space2601.audio") || "{}");
                const m = Number.isFinite(raw.master) ? Math.max(0, Math.min(1, raw.master)) : 1;
                const c = Number.isFinite(raw[ch]) ? Math.max(0, Math.min(1, raw[ch])) : 1;
                return m * c;
            } catch { return 1; }
        };
        const ensure = () => {
            if (!ctx) {
                const C = window.AudioContext || window.webkitAudioContext;
                if (!C) return null;
                ctx = new C();
                output = ctx.createGain();
                output.gain.value = silent ? 0 : 1;
                output.connect(ctx.destination);
            }
            if (ctx.state === "suspended") ctx.resume().catch(() => {});
            return ctx;
        };
        const tone = (freq, dur, type, gainVal, delay = 0, slideTo = null) => {
            const c = ensure(); if (!c) return;
            const t0 = c.currentTime + delay;
            const osc = c.createOscillator();
            const g = c.createGain();
            osc.type = type;
            osc.frequency.setValueAtTime(freq, t0);
            if (slideTo !== null) osc.frequency.exponentialRampToValueAtTime(Math.max(20, slideTo), t0 + dur);
            g.gain.setValueAtTime(0.0001, t0);
            g.gain.linearRampToValueAtTime(gainVal, t0 + 0.012);
            g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
            osc.connect(g); g.connect(output);
            osc.start(t0); osc.stop(t0 + dur + 0.02);
        };
        const sfxFiles = {
            burstPing: "/assets/sfx/prolog_sfx_burst_ping.mp3",
            phaseCharge: "/assets/sfx/prolog_sfx_phase_charge.mp3",
            phaseSnap: "/assets/sfx/prolog_sfx_phase_snap.mp3",
            stackGlitch: "/assets/sfx/prolog_sfx_stack_glitch.mp3",
            stackMemory: "/assets/sfx/prolog_sfx_stack_memory.mp3",
            capsuleEject: "/assets/sfx/prolog_sfx_capsule_eject.mp3",
            wraithImplode: "/assets/sfx/prolog_sfx_wraith_implode.mp3",
            beaconPulse: "/assets/sfx/prolog_sfx_beacon_pulse.mp3",
            tugClamp: "/assets/sfx/prolog_sfx_tug_clamp.mp3",
            arcLance: "/assets/sfx/prolog_sfx_arc_lance.mp3",
            wakeHatch: "/assets/sfx/kestrel_sfx_hatch.mp3",
            wakeScan: "/assets/sfx/kestrel_sfx_scan_line.mp3",
            wakeStamp: "/assets/sfx/kestrel_sfx_stamp.mp3",
            wakeLocker: "/assets/sfx/kestrel_sfx_locker.mp3",
            wakeYard: "/assets/sfx/kestrel_sfx_yard.mp3",
            wakeDockAmb: "/assets/sfx/kestrel_amb_dock2.mp3",
            radioSquelch: "/assets/sfx/radio_squelch.ogg"
        };
        const sfxBuffers = Object.create(null);
        const sfxLoading = Object.create(null);
        const loadSfx = (key) => {
            if (sfxBuffers[key] || sfxLoading[key]) return;
            const c = ensure(); if (!c) return;
            sfxLoading[key] = true;
            fetch(sfxFiles[key])
                .then(r => r.ok ? r.arrayBuffer() : Promise.reject())
                .then(buf => c.decodeAudioData(buf))
                .then(dec => { sfxBuffers[key] = dec; })
                .catch(() => { sfxBuffers[key] = null; });
        };
        const ensureMusicNodes = (c) => {
            if (!musicBus) {
                musicBus = c.createGain();
                musicBus.gain.value = 0.0;
                musicFilter = c.createBiquadFilter();
                musicFilter.type = "lowpass";
                musicFilter.frequency.value = 18000;
                musicFilter.Q.value = 0.6;
                musicFilter.connect(musicBus);
                musicBus.connect(output);
                for (const key of Object.keys(musicTracks)) {
                    const g = c.createGain();
                    g.gain.value = 0.0;
                    g.connect(musicFilter);
                    musicGains[key] = g;
                }
            }
        };
        const startMusicTrack = (key) => {
            if (!ctx || !musicBuffers[key] || musicSrcs[key] || !musicActive) return;
            ensureMusicNodes(ctx);
            const src = ctx.createBufferSource();
            src.buffer = musicBuffers[key];
            src.loop = true;
            src.connect(musicGains[key]);
            src.start();
            musicSrcs[key] = src;
        };
        const loadMusicTrack = (key) => {
            if (musicBuffers[key] !== undefined || musicLoading[key]) return;
            const c = ensure(); if (!c) return;
            musicLoading[key] = true;
            const urls = musicTracks[key] || [];
            const tryIdx = (i) => {
                if (i >= urls.length) { musicBuffers[key] = null; return; }
                fetch(urls[i])
                    .then(r => r.ok ? r.arrayBuffer() : Promise.reject())
                    .then(ab => c.decodeAudioData(ab))
                    .then(buf => {
                        musicBuffers[key] = buf;
                        if (musicActive) startMusicTrack(key);
                    })
                    .catch(() => tryIdx(i + 1));
            };
            tryIdx(0);
        };
        const preloadAllSfx = () => { Object.keys(sfxFiles).forEach(loadSfx); };
        const playBuf = (key, gainVal) => {
            const c = ensure(); if (!c) return false;
            preloadAllSfx();
            const buf = sfxBuffers[key];
            if (!buf) return false;
            const src = c.createBufferSource();
            src.buffer = buf;
            const g = c.createGain();
            g.gain.value = gainVal;
            src.connect(g); g.connect(output);
            src.start();
            return true;
        };
        const makeWarmCurve = () => {
            const n = 256, curve = new Float32Array(n);
            for (let i = 0; i < n; i++) {
                const x = (i * 2) / n - 1;
                curve[i] = Math.tanh(x * 1.55) / Math.tanh(1.55);
            }
            return curve;
        };
        const warmCurve = makeWarmCurve();
        const playStaticBed = (c, dur, gainVal, pan) => {
            const len = Math.max(1, Math.floor(c.sampleRate * Math.min(18.0, dur + 0.08)));
            const nb = c.createBuffer(1, len, c.sampleRate);
            const ch = nb.getChannelData(0);
            for (let i = 0; i < len; i++) ch[i] = Math.random() * 2 - 1;
            const src = c.createBufferSource(); src.buffer = nb;
            const bp = c.createBiquadFilter(); bp.type = "bandpass"; bp.frequency.value = 1650; bp.Q.value = 0.85;
            const g = c.createGain();
            const t0 = c.currentTime;
            g.gain.setValueAtTime(0.0001, t0);
            g.gain.linearRampToValueAtTime(gainVal, t0 + 0.03);
            g.gain.setValueAtTime(gainVal, t0 + Math.max(0.04, dur - 0.05));
            // 45 ms analog squelch tail
            g.gain.linearRampToValueAtTime(gainVal * 2.2, t0 + Math.max(0.05, dur - 0.015));
            g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur + 0.045);
            const p = c.createStereoPanner(); p.pan.value = pan;
            src.connect(bp); bp.connect(g); g.connect(p); p.connect(output);
            currentNoise = src;
            src.start(t0); src.stop(t0 + dur + 0.06);
        };
        const api = {
            preload() { preloadAllSfx(); },
            warm(id) { loadVoice(id); },
            silence(value) {
                if (silent === value) return;
                silent = value;
                if (output) output.gain.setTargetAtTime(silent ? 0 : 1, ctx.currentTime, 0.004);
            },
            arcDischarge(targets) {
                const v = getVol("sfx");
                if (v <= 0.001) return;
                const c = ensure();
                preloadAllSfx();
                const buf = sfxBuffers.arcLance;
                if (c && buf) {
                    const hit = (when, rate, gainVal) => {
                        const src = c.createBufferSource();
                        src.buffer = buf;
                        src.playbackRate.value = rate;
                        const g = c.createGain();
                        g.gain.value = gainVal;
                        src.connect(g); g.connect(output);
                        src.start(when);
                    };
                    hit(c.currentTime, 1.0, v * 0.48);
                    for (let i = 1; i < targets; i++)
                        hit(c.currentTime + i * 0.055, 1.18 + 0.14 * i, v * (0.24 / i));
                    return;
                }
                const fv = v * 0.13;
                tone(1900, 0.10, "sawtooth", fv * 0.48, 0, 95);
                tone(210, 0.22, "triangle", fv, 0, 45);
                for (let i = 1; i < targets; i++)
                    tone(2150 + 300 * i, 0.06, "square", fv * 0.18, i * 0.035, 320);
            },
            burstPing() {
                const v = getVol("sfx") * 0.55;
                if (v <= 0.001) return;
                if (playBuf("burstPing", v)) return;
                tone(1760, 0.11, "sine", v * 0.25, 0, 2420);
                tone(2640, 0.09, "triangle", v * 0.12, 0.04, 1980);
            },
            phaseCharge() {
                const v = getVol("sfx") * 0.65;
                if (v <= 0.001) return;
                if (playBuf("phaseCharge", v)) return;
                tone(68, 2.2, "sawtooth", v * 0.2, 0, 420);
                tone(136, 2.4, "sine", v * 0.28, 0, 740);
            },
            phaseSnap() {
                const v = getVol("sfx") * 0.72;
                if (v <= 0.001) return;
                if (playBuf("phaseSnap", v)) return;
                tone(920, 0.45, "sawtooth", v * 0.3, 0, 42);
                tone(180, 0.6, "sine", v * 0.28, 0.05, 32);
            },
            stackGlitch() {
                const v = getVol("sfx") * 0.52;
                if (v <= 0.001) return;
                if (playBuf("stackGlitch", v)) return;
                for (let i = 0; i < 4; i++) tone(380 + i * 210, 0.06, "square", v * 0.16, i * 0.08, 180);
            },
            stackMemory() {
                const v = getVol("sfx") * 0.45;
                if (v <= 0.001) return;
                if (playBuf("stackMemory", v)) return;
                tone(95, 1.4, "sine", v * 0.12, 0.1, 48);
                tone(1120, 0.05, "triangle", v * 0.12, 4.8, 620);
            },
            wakeHatch() {
                wakeScanIdx = 0;
                const v = getVol("sfx") * 0.70;
                if (v <= 0.001) return;
                if (playBuf("wakeHatch", v)) return;
                if (playBuf("tugClamp", v)) return;
                tone(110, 0.22, "square", v * 0.24, 0, 42);
            },
            wakeScan() {
                const v = getVol("sfx") * 0.45;
                if (v <= 0.001) return;
                const c = ensure();
                preloadAllSfx();
                const buf = sfxBuffers.wakeScan;
                if (c && buf) {
                    const rates = [0.96, 1.0, 1.04];
                    const src = c.createBufferSource();
                    src.buffer = buf;
                    src.playbackRate.value = rates[wakeScanIdx++ % rates.length];
                    const g = c.createGain();
                    g.gain.value = v;
                    src.connect(g); g.connect(output);
                    src.start();
                    return;
                }
                tone(780, 0.06, "square", v * 0.08, 0, 620);
                tone(920, 0.09, "sine", v * 0.10, 0.08, 880);
            },
            wakeStamp() {
                const v = getVol("sfx") * 0.65;
                if (v <= 0.001) return;
                if (playBuf("wakeStamp", v)) return;
                tone(160, 0.08, "square", v * 0.20, 0, 48);
                tone(90, 0.14, "triangle", v * 0.26, 0.04, 34);
            },
            wakeLocker() {
                const v = getVol("sfx") * 0.42;
                if (v <= 0.001) return;
                playBuf("wakeLocker", v);
            },
            wakeYard() {
                const v = getVol("sfx") * 0.42;
                if (v <= 0.001) return;
                playBuf("wakeYard", v);
            },
            updateWakeAmb(level, muted) {
                const want = !muted && level > 0.001;
                if (!ctx && !want) return;
                const c = want ? ensure() : ctx;
                if (!c) return;
                wakeAmbActive = want || level > 0.001;
                if (!wakeAmbGain) {
                    wakeAmbGain = c.createGain();
                    wakeAmbGain.gain.value = 0.0;
                    wakeAmbGain.connect(output);
                }
                const target = muted ? 0.0 : getVol("ambience") * 0.65 * Math.max(0, Math.min(1, level));
                wakeAmbGain.gain.setTargetAtTime(target, c.currentTime, 0.25);
                if (target > 0.001) {
                    const buf = sfxBuffers.wakeDockAmb;
                    if (buf && !wakeAmbSrc) {
                        const src = c.createBufferSource();
                        src.buffer = buf;
                        src.loop = true;
                        src.connect(wakeAmbGain);
                        src.start();
                        wakeAmbSrc = src;
                    } else if (buf === undefined) {
                        loadSfx("wakeDockAmb");
                    }
                }
            },
            stopWakeAmb() {
                wakeAmbActive = false;
                wakeScanIdx = 0;
                if (wakeAmbGain && ctx) {
                    try { wakeAmbGain.gain.setTargetAtTime(0.0, ctx.currentTime, 0.08); } catch {}
                }
                if (wakeAmbSrc) {
                    try { wakeAmbSrc.stop(); } catch {}
                    try { wakeAmbSrc.disconnect(); } catch {}
                    wakeAmbSrc = null;
                }
            },
            capsuleEject() {
                const v = getVol("sfx") * 0.65;
                if (v <= 0.001) return;
                if (playBuf("capsuleEject", v)) return;
                tone(145, 0.28, "triangle", v * 0.32, 0, 38);
            },
            wraithImplode() {
                const v = getVol("sfx") * 0.72;
                if (v <= 0.001) return;
                if (playBuf("wraithImplode", v)) return;
                tone(620, 0.95, "sine", v * 0.28, 0, 48);
                tone(120, 1.15, "triangle", v * 0.32, 0.08, 28);
            },
            beaconPulse() {
                const v = getVol("sfx") * 0.42;
                if (v <= 0.001) return;
                if (playBuf("beaconPulse", v)) return;
                tone(1040, 0.11, "sine", v * 0.24, 0.0);
                tone(1040, 0.11, "sine", v * 0.24, 0.34);
            },
            tugClamp() {
                const v = getVol("sfx") * 0.70;
                if (v <= 0.001) return;
                if (playBuf("tugClamp", v)) return;
                tone(110, 0.22, "square", v * 0.24, 0, 42);
                tone(68, 0.36, "triangle", v * 0.32, 0.02, 30);
            },
            tryVoice(clipId, pan, clean, faction, wakeMuffle = false) {
                const request = ++voiceRequest;
                const v = getVol("radio");
                const c = ensure();
                if (!c || v <= 0.01) return;
                loadVoice(clipId).then(dec => {
                    if (!dec || request !== voiceRequest) return;
                    releaseVoice();
                    const src = c.createBufferSource();
                    src.buffer = dec;
                    const p = c.createStereoPanner();
                    p.pan.value = Math.max(-1, Math.min(1, pan || 0));
                    const g = c.createGain();
                    g.gain.value = v;
                    const level = c.createGain();
                    level.gain.value = (voiceGain.get(dec) || 1) * 0.5;
                    const limit = c.createWaveShaper(); limit.curve = peakCurve; limit.oversample = "2x";
                    src.connect(level); level.connect(limit);
                    if (clean) {
                        const hp = c.createBiquadFilter(); hp.type = "highpass"; hp.frequency.value = faction === 4 ? 90 : (faction === 0 ? 120 : 165);
                        limit.connect(hp);
                        if (faction === 4) {
                            // Dock-2 vor Ort: optionales "Ohren gehen auf"-Tiefpass-Aufziehen + dezente Hallen-Reflexion.
                            let voiceOut = hp;
                            if (wakeMuffle) {
                                const wakeLp = c.createBiquadFilter();
                                wakeLp.type = "lowpass";
                                wakeLp.Q.value = 0.7;
                                wakeLp.frequency.setValueAtTime(1350, c.currentTime);
                                wakeLp.frequency.exponentialRampToValueAtTime(18000, c.currentTime + 2.4);
                                hp.connect(wakeLp);
                                voiceOut = wakeLp;
                            }
                            voiceOut.connect(g); g.connect(p); p.connect(output);
                            const wet = c.createGain();
                            wet.gain.value = 0.16;
                            voiceOut.connect(wet);
                            wet.connect(getDockReverb(c));
                            getDockReverb(c).connect(output);
                        } else {
                            hp.connect(g); g.connect(p); p.connect(output);
                        }
                        if (faction === 2) {
                            // Subtle sterile digital carrier blip for AETHER channels
                            const blip = c.createOscillator();
                            const bg = c.createGain();
                            blip.type = "sine";
                            blip.frequency.setValueAtTime(1680, c.currentTime);
                            blip.frequency.exponentialRampToValueAtTime(1120, c.currentTime + 0.055);
                            bg.gain.setValueAtTime(0.0001, c.currentTime);
                            bg.gain.linearRampToValueAtTime(v * 0.075, c.currentTime + 0.005);
                            bg.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + 0.065);
                            blip.connect(bg); bg.connect(p);
                            blip.start(c.currentTime); blip.stop(c.currentTime + 0.075);
                        }
                    } else {
                        const hp = c.createBiquadFilter(); hp.type = "highpass"; hp.frequency.value = 320;
                        const lp = c.createBiquadFilter(); lp.type = "lowpass"; lp.frequency.value = 3100;
                        const sh = c.createWaveShaper(); sh.curve = warmCurve;
                        limit.connect(hp); hp.connect(lp); lp.connect(sh); sh.connect(g); g.connect(p); p.connect(output);
                        playStaticBed(c, dec.duration, v * (faction === 1 ? 0.045 : 0.028), p.pan.value);
                        // Authentic VHF PTT click-in and squelch-out tail for FTA & Gütsel analog radio
                        const sq = sfxBuffers.radioSquelch;
                        if (sq) {
                            const playSq = (when, durCap, rate, gainMul) => {
                                const ss = c.createBufferSource();
                                ss.buffer = sq;
                                ss.playbackRate.value = rate;
                                const sg = c.createGain();
                                sg.gain.value = v * gainMul;
                                ss.connect(sg); sg.connect(p);
                                ss.start(when, 0, Math.min(sq.duration, durCap));
                            };
                            playSq(c.currentTime, 0.075, 1.15, 0.22);
                            playSq(c.currentTime + Math.max(0.06, dec.duration - 0.03), 0.14, 0.94, 0.26);
                        }
                    }
                    src.onended = () => {
                        if (currentVoice === src) {
                            currentVoice = null;
                            voiceEndsAt = 0;
                        }
                    };
                    src.start();
                    currentVoice = src;
                    voiceEndsAt = c.currentTime + dec.duration + 0.15;
                });
            },
            stopVoice() {
                ++voiceRequest;
                releaseVoice();
                voices.clear();
            },
            updateMusic(calm, combat, aether, combatRate, filterHz, muted) {
                const wantAny = !muted && (calm > 0.001 || combat > 0.001 || aether > 0.001);
                if (!ctx && !wantAny) return;
                const c = wantAny ? ensure() : ctx;
                if (!c) return;
                musicActive = true;
                ensureMusicNodes(c);
                const t = c.currentTime;
                const ducked = t < voiceEndsAt;
                const amb = muted ? 0.0 : getVol("ambience");
                const busTarget = amb * (ducked ? 0.46 : 1.0);
                musicBus.gain.setTargetAtTime(busTarget, t, ducked ? 0.12 : 0.45);
                musicFilter.frequency.setTargetAtTime(Math.max(250, Math.min(20000, filterHz || 18000)), t, 0.25);

                const allZero = calm <= 0.001 && combat <= 0.001 && aether <= 0.001;
                const targets = { calm: muted ? 0.0 : calm, combat: muted ? 0.0 : combat, aether: muted ? 0.0 : aether };
                for (const key of Object.keys(targets)) {
                    const g = targets[key];
                    if (g > 0.001) {
                        if (musicBuffers[key] === undefined) loadMusicTrack(key);
                        else if (musicBuffers[key] && !musicSrcs[key]) startMusicTrack(key);
                    }
                    const tc = allZero ? 0.18 : (key === "calm" ? 1.2 : 0.65);
                    musicGains[key].gain.setTargetAtTime(g, t, tc);
                }
                if (musicSrcs.combat) {
                    musicSrcs.combat.playbackRate.setTargetAtTime(Math.max(0.85, Math.min(1.25, combatRate || 1.0)), t, 0.5);
                }
            },
            stopMusic() {
                musicActive = false;
                if (ctx && musicBus) {
                    try { musicBus.gain.setTargetAtTime(0.0, ctx.currentTime, 0.12); } catch {}
                }
                for (const key of Object.keys(musicSrcs)) {
                    const src = musicSrcs[key];
                    if (src) {
                        try { src.stop(); } catch {}
                        try { src.disconnect(); } catch {}
                        delete musicSrcs[key];
                    }
                }
                for (const key of Object.keys(musicGains)) {
                    try { if (ctx) musicGains[key].gain.setValueAtTime(0.0, ctx.currentTime); } catch {}
                }
            }
        };
        window.__space2601PrologAudio = api;
        return api;
    })()""")>]
    let private prologAudio () : obj = jsNative

    let playAudioCues (s: PrologueState) (sound: SoundEngine) =
        let api = prologAudio ()
        if not (isNull api) then
            api?silence(sound.Muted || jumpSilence s)
            api?preload()
            let warm id = if not (awaitingVoice id) then api?warm(id)
            if s.Phase = Opening && not sound.Muted then
                warm "prolog_00_banshee_online"
                warm "prolog_01_wraith_init"
            for cue in s.AudioCues do
                match cue with
                | BurstPing -> if not sound.Muted then api?burstPing()
                | WraithLaser pos -> Sound.laserAt sound true pos false 1 2 -1
                | ArcDischarge targets -> if not sound.Muted then api?arcDischarge(targets)
                | FtaIntercept pos -> Sound.laserAt sound false pos false 0 0 1
                | HullScrape pos -> Sound.hitAt sound false true pos
                | NiobLaunch -> Sound.torpedoLaunch sound
                | NiobImpact -> Sound.torpedoImpact sound
                | AllyLaser pos -> Sound.laserAt sound false pos false 0 0 1
                | EnemyLaser pos -> Sound.laserAt sound false pos false 0 0 2
                | ShieldHit(pos, isP) -> Sound.hitAt sound true isP pos
                | HullHit(pos, isP) -> Sound.hitAt sound false isP pos
                | ShieldBreak -> Sound.shieldBreak sound
                | EnemyExplode(pos, large) -> Sound.explosionAt sound (if large then 2.2 else 1.0) pos
                | CapitalExplode pos -> Sound.capitalExplosionAt sound pos
                | PhaseJumpCharge -> if not sound.Muted then api?phaseCharge()
                | PhaseJumpSnap -> if not sound.Muted then api?phaseSnap()
                | StackGlitch -> if not sound.Muted then api?stackGlitch()
                | StackMemory -> if not sound.Muted then api?stackMemory()
                | CapsuleEject -> if not sound.Muted then api?capsuleEject()
                | WraithImplode -> if not sound.Muted then api?wraithImplode()
                | BeaconDoublePulse -> if not sound.Muted then api?beaconPulse()
                | TugClamp -> if not sound.Muted then api?tugClamp()
                | RadioCue line ->
                    if not sound.Muted then
                        if not (awaitingVoice line.Id) then api?tryVoice(line.Id, line.Pan, line.Clean, line.Faction)
                        let i = Array.findIndex (fun (def: RadioCueDef) -> def.Id = line.Id) scriptLines
                        if i + 1 < scriptLines.Length then warm scriptLines.[i+1].Id
                        if s.RadioQueue.Count > 0 then warm s.RadioQueue.[0].Id
                        if s.Phase = Battle then warm "prolog_20_wraith_schleier"
            let mix = musicMix s
            api?updateMusic(mix.Calm, mix.Combat, mix.Aether, mix.CombatRate, mix.FilterHz, sound.Muted)
        s.AudioCues.Clear()

    // Film über der Engine. Der Aufrufer nennt Datei, Filmzeit und Deckkraft. Bei Deckkraft 0
    // wird der Film nur geladen und an der Filmzeit angehalten, damit er später ohne
    // Ladepause einsetzt. Fehlt eine Datei, bleibt die In-Engine-Szene sichtbar.
    [<Emit("""(() => {
        if (typeof window === "undefined") return;
        const video = document.getElementById("prologue-video");
        if (!video) return;
        const st = window.__space2601PrologVideo || (window.__space2601PrologVideo = { file: "", ready: false, shown: false, failed: {} });
        const file = $0, time = $1, show = $2;
        if (!file || st.failed[file]) {
            if (st.file) {
                st.file = "";
                st.ready = false;
                video.onerror = video.onloadeddata = null;
                video.pause();
            }
            st.shown = false;
            video.hidden = true;
            return;
        }
        if (st.file !== file) {
            st.file = file;
            st.ready = false;
            st.shown = false;
            video.hidden = true;
            video.onerror = () => { st.failed[file] = true; };
            video.onloadeddata = () => { if (st.file === file) st.ready = true; };
            video.muted = true;
            video.preload = "auto";
            video.src = "/assets/intro/prolog-" + file + ".mp4";
            return;
        }
        if (!st.ready) return;
        const at = Math.max(0, Math.min(time, video.duration - 0.04));
        if (show <= 0) {
            if (!video.paused) video.pause();
            if (!video.seeking && Math.abs(video.currentTime - at) > 0.05) video.currentTime = at;
            st.shown = false;
            video.hidden = true;
            return;
        }
        if (!video.seeking && Math.abs(video.currentTime - at) > 0.35) video.currentTime = at;
        if (video.paused && time < video.duration - 0.05) video.play().catch(() => { st.failed[file] = true; });
        // Erst zeigen, wenn das Bild an der gewünschten Stelle steht.
        if (!st.shown && (video.seeking || Math.abs(video.currentTime - at) > 0.35)) return;
        st.shown = true;
        video.hidden = false;
        video.style.opacity = show >= 1 ? "" : String(show);
    })()""")>]
    let private syncOptionalVideo (_file: string) (_time: float) (_show: float) : unit = jsNative

    [<Emit("""(typeof window !== "undefined" && !!window.__space2601PrologVideo && window.__space2601PrologVideo.shown)""")>]
    let private videoShown () : bool = jsNative

    /// Welcher Film zu welcher Filmzeit mit welcher Deckkraft über der Szene liegt.
    let filmCue (s: PrologueState) : struct (string * float * float) =
        match s.Phase with
        | EmergencyJump ->
            let reel = s.PhaseTime - jumpReelAt
            if reel >= 0.0 then struct ("02b-spurenvernichtung", reel, 1.0)
            elif reel >= -4.0 then struct ("02b-spurenvernichtung", 0.0, 0.0)
            else struct ("", 0.0, 0.0)
        | GuetselEject ->
            let t = s.PhaseTime
            if t < arrivalEnd then struct ("02b-spurenvernichtung", 8.0 + t, clamp 0.0 1.0 ((arrivalEnd - t) / 0.3))
            elif t < 5.0 then struct ("02c-stack-innen", 0.0, 0.0)
            elif t < 10.2 then struct ("02c-stack-innen", t - 5.0, clamp 0.0 1.0 (min ((t - 5.0) / 0.25) ((10.2 - t) / 0.25)))
            elif t < ejectReelAt then struct ("02b-spurenvernichtung", 11.0, 0.0)
            else struct ("02b-spurenvernichtung", 11.0 + t - ejectReelAt, clamp 0.0 1.0 ((t - ejectReelAt) / 0.25))
        | SalvagePickup ->
            let reel = s.PhaseTime - salvageReelAt
            if reel < -5.0 then struct ("", 0.0, 0.0)
            elif reel < 0.0 then struct ("03b-zange", 0.0, 0.0)
            else struct ("03b-zange", reel, clamp 0.0 1.0 ((16.8 - reel) / 0.8))
        | _ -> struct ("", 0.0, 0.0)

    let hideUi () =
        let api = prologAudio ()
        if not (isNull api) then
            api?silence(true)
            api?stopVoice()
            api?stopMusic()
        syncOptionalVideo "" 0.0 0.0
        let el = document.getElementById "prologue-overlay"
        if not (isNull el) then
            el.hidden <- true
            el?hudAlpha <- 1.0
        let canvas = document.getElementById "hud-canvas"
        if not (isNull canvas) then canvas?style?opacity <- ""

    let supportHint (s: PrologueState) =
        let pod = s.Support
        if pod.InFlight >= 0 then
            let range = Vec3.distance pod.Position s.Enemies.[pod.InFlight].Position
            sprintf "HAGEL · Torpedo im Anflug\n%.0f m bis zum Ziel" range
        elif s.TargetIdx < 0 || s.TargetIdx >= s.Enemies.Count then ""
        else
            let e = s.Enemies.[s.TargetIdx]
            if not e.Alive || not (armored e) then ""
            elif not s.Allies.[int AllyKind.AllyNiob].Alive then "GEPANZERT · Hagel ausgefallen"
            elif pod.Remaining = 0 then "GEPANZERT · Keine Torpedos"
            else
                let order =
                    if Vec3.distance s.Wraith.Position e.Position > lockRange then "Bis auf 1.200 m annähern"
                    elif not (onAxis s.Wraith e lockCone) then "Ziel ins Visier nehmen"
                    elif pod.LockTime >= lockDuration e then "J · Torpedo anfordern"
                    elif pod.LockTime <= 0.0 then "Sichtlinie blockiert"
                    else sprintf "Ziel halten · %.0f %%" (100.0 * pod.LockTime / lockDuration e)
                sprintf "HAGEL · Torpedos %d\n%s" pod.Remaining order

    let syncUi (s: PrologueState) (input: InputState) =
        let root = document.getElementById "prologue-overlay"
        if not (isNull root) then
            root.hidden <- s.Phase = Done
            let credits = s.Phase = SalvagePickup && s.PhaseTime >= titleAt
            root.classList.toggle ("credits", credits) |> ignore
            // Zwischensequenzen laufen im Bildformat der Filme; im Gefecht fahren die Balken aus.
            root.classList.toggle ("cine", s.Phase <> Battle || (s.FromFilm && s.PhaseTime < 0.35)) |> ignore
            // Nach der Eröffnung blendet die Fluganzeige ein, statt hart zu erscheinen.
            let hudAlpha = if s.Phase = Battle && s.FromFilm then smooth ((s.PhaseTime - 0.35) / (battleEaseIn - 0.35)) else 1.0
            if root?hudAlpha <> hudAlpha then
                root?hudAlpha <- hudAlpha
                let value = if hudAlpha >= 1.0 then "" else sprintf "%.3f" hudAlpha
                let canvas = document.getElementById "hud-canvas"
                if not (isNull canvas) then canvas?style?opacity <- value
                let flight = document.getElementById "prologue-battle-hud"
                if not (isNull flight) then flight?style?opacity <- value
            let tallyEl = document.getElementById "prologue-tally"
            if not (isNull tallyEl) then
                tallyEl.hidden <- not credits
                if credits then
                    let line = "NULL-SIGNATUR · " + tally s
                    if tallyEl.textContent <> line then tallyEl.textContent <- line
            let title = document.getElementById "prologue-title"
            title.hidden <- not credits
            if credits then
                let t = s.PhaseTime - titleAt
                let opacity = clamp 0.0 1.0 (min (t / 2.0) ((5.0 - t) / 1.2))
                title.setAttribute ("style", sprintf "opacity:%.3f" opacity)
            let phaseText =
                match s.Phase with
                | Opening ->
                    if s.PhaseTime < OpeningAmbush then "SEKTOR: [KEIN REGISTER] · AUFKLÄRUNG"
                    elif s.PhaseTime < OpeningLaunch then "AETHER-KONTAKTE · ANFLUG AUS DEM TOTEN WINKEL"
                    elif wraithReveal s < 1.0 then "WRAITH · TARNFELD FÄLLT"
                    else "WRAITH · ALARMSTART"
                | Battle ->
                    let mode = if input.HoldStick then "HALTEN" else "WISCHEN"
                    if input.PointerLocked then
                        sprintf "[U] %s   [,/.] %d %%   [F1] HILFE" mode (Input.mouseSensitivityPercent input)
                    else "Klick ins Bild für Maussteuerung   [F1] HILFE"
                | EmergencyJump -> "PROTOKOLL [SCHLEIER-0] · NOTFALL-EVAKUIERUNG"
                | GuetselEject -> "RANDSEKTOR · SPURENVERNICHTUNG"
                | SalvagePickup -> if s.TugClampEmitted then "KALTE ADER · KAPSEL GESICHERT" else "GÜTSEL AUSSENRAND · NOTBAKE AKTIV"
                | Done -> ""
            let statusEl = document.getElementById "prologue-status"
            if not (isNull statusEl) then statusEl.textContent <- phaseText

            let sigEl = document.getElementById "prologue-sig-pill"
            if not (isNull sigEl) then sigEl.hidden <- s.SigPingTimer <= 0.0

            let skipOpeningBtn = document.getElementById "prologue-skip-opening"
            if not (isNull skipOpeningBtn) then skipOpeningBtn.hidden <- s.Phase <> Opening

#if DEBUG
            let triggerJumpBtn = document.getElementById "prologue-trigger-jump"
            if not (isNull triggerJumpBtn) then triggerJumpBtn.hidden <- s.Phase <> Battle
#endif

            // Battle HUD
            let battleHud = document.getElementById "prologue-battle-hud"
            if not (isNull battleHud) then
                battleHud.hidden <- s.Phase <> Battle
                if s.Phase = Battle then
                    let w = s.Wraith
                    (document.getElementById "prologue-controls").hidden <- not s.ShowHelp
                    let weapon = document.getElementById "prologue-weapon"
                    if not (isNull weapon) then
                        let arc = w.Arc
                        let target = s.TargetIdx
                        let active = target >= 0 && target < s.Enemies.Count && s.Enemies.[target].Alive
                        let plating = active && armored s.Enemies.[target]
                        let status =
                            if active && s.Enemies.[target].IsCapital then
                                let e = s.Enemies.[target]
                                let shield = e.Systems.[int CapitalPart.Shield]
                                if shield.Repair > 0.0 then sprintf "Offen %.0f s · Torpedo %.0f" (ceil shield.Repair) (torpedoDamage e)
                                elif arc.Selected then "1 · Laser auf Systeme"
                                else "Oben Türme · unten Schild"
                            elif plating then "Gepanzert · Nur Torpedos"
                            elif not arc.Selected then
                                if active && ValueOption.isNone (laserLead (laserOrigin w) s.Enemies.[target]) then "Außer Reichweite · 675 m"
                                else "Reichweite · 675 m"
                            elif arc.Energy < ArcLance.cost then "Kondensator lädt"
                            elif not active then "Kein Ziel"
                            elif Vec3.distance w.Position s.Enemies.[s.TargetIdx].Position > ArcLance.range then "Zu weit · max. 380 m"
                            elif not (onAxis w s.Enemies.[target] arcCone) then "Ziel ins Visier"
                            elif w.FireCooldown > 0.0 then "Lädt"
                            elif not (clearLine s w.Position s.Enemies.[target].Position -1 target) then "Sicht blockiert"
                            else "Bereit"
                        (document.getElementById "prologue-slot").textContent <-
                            if arc.Selected then "KETTENBLITZ-LANZE" else "ZWILLINGSLASER"
                        (document.getElementById "prologue-arc-status").textContent <-
                            if arc.Selected && not plating then sprintf "%s · %d / 100" status (int arc.Energy) else status
                        let support = document.getElementById "prologue-support"
                        let notice = supportHint s
                        support.hidden <- (notice = "")
                        if support.textContent <> notice then support.textContent <- notice
                        weapon.classList.toggle ("low", arc.Selected && arc.Energy < ArcLance.cost) |> ignore
                        let meter = document.getElementById "prologue-arc-meter"
                        meter.hidden <- not arc.Selected && arc.Energy >= ArcLance.capacity
                        if not meter.hidden then
                            (document.getElementById "prologue-arc-bar").setAttribute ("style", sprintf "width:%.1f%%" (100.0 * arc.Energy / ArcLance.capacity))
                        let chain = document.getElementById "prologue-chain"
                        chain.hidden <- arc.SinceShot >= 1.0
                        if not chain.hidden then
                            chain.textContent <- "◆" + String.replicate (arc.Hits.Count - 1) " ─ ◆"

            // Protocol Overlay (Phase 3 & 4)
            let protoEl = document.getElementById "prologue-protocol"
            if not (isNull protoEl) then
                let showProto =
                    (s.Phase = EmergencyJump && s.PhaseTime < snapAt) ||
                    (s.Phase = GuetselEject && not s.WraithImploded)
                protoEl.hidden <- not showProto
                if showProto then
                    protoEl.classList.toggle ("glitch", s.GlitchTimer > 0.0) |> ignore
                    let linesEl = document.getElementById "prologue-protocol-lines"
                    if not (isNull linesEl) then
                        let message =
                            if s.Phase = EmergencyJump then
                                "<p>HÜLLENINTEGRITÄT 5 %</p>"
                                + "<p class='accent'>PROTOKOLL [SCHLEIER-0] AKTIV</p>"
                                + "<p>PILOTEN-STEUERUNG GESPERRT · AUTONOME EVAKUIERUNG</p>"
                                + sprintf "<p>EIGEN-SPRUNGFELD OHNE TOR-ANKER · LADUNG %.0f %%</p>" (100.0 * min 1.0 (s.PhaseTime / silentAt))
                                + "<p>ZIEL: RANDSEKTOR [NIEDRIGE REGISTERDICHTE]</p>"
                                + "<p class='tally'>GEFECHTSBILANZ · " + flightLog s + "</p>"
                            else
                                "<p>SPRUNG ABGESCHLOSSEN · AUSWURF-SEKTOR ERREICHT</p>"
                                + "<p class='accent'>KORTIKAL-STACK VERSIEGELT</p>"
                                + "<p>EINSATZ- &amp; FRAKTIONSDATEN: GESPERRT</p>"
                                + (if s.EjectEmitted then "<p>KAPSEL-AUSWURF · SPURENVERNICHTUNG</p>" else "<p>RETTUNGSKAPSEL WIRD VORBEREITET</p>")
                        if linesEl?lastReport <> message then
                            linesEl?lastReport <- message
                            linesEl.innerHTML <- message

            // Veil & Notbake-Punkt
            let veilEl = document.getElementById "prologue-veil"
            if not (isNull veilEl) then
                let col = if s.VeilColor = 1 then "24, 210, 240" else "2, 4, 8"
                // Der Film bringt seinen Phasenriss selbst mit; der Cyan-Schleier gilt nur der Engine.
                let alpha = if s.VeilColor = 1 && videoShown () then 0.0 else s.VeilAlpha
                veilEl.setAttribute ("style", sprintf "background:rgba(%s,%.3f)" col alpha)
            let beaconDot = document.getElementById "prologue-beacon-dot"
            if not (isNull beaconDot) then
                let showDot = (s.Phase = SalvagePickup && not s.TugClampEmitted) || (s.Phase = GuetselEject && s.WraithImploded)
                let pulseOn = showDot && beaconActive (if s.Phase = SalvagePickup then s.BeaconTimer else s.PhaseTime)
                beaconDot.hidden <- not pulseOn

            // Funk-Untertitel
            let radioEl = document.getElementById "prologue-radio"
            if not (isNull radioEl) then
                match s.ActiveRadio with
                | Some active ->
                    radioEl.hidden <- false
                    radioEl.setAttribute ("data-faction", string active.Cue.Faction)
                    let sp = document.getElementById "prologue-radio-speaker"
                    let ch = document.getElementById "prologue-radio-channel"
                    let tx = document.getElementById "prologue-radio-text"
                    if not (isNull sp) then sp.textContent <- active.Cue.Speaker
                    if not (isNull ch) then ch.textContent <- active.Cue.Channel
                    if not (isNull tx) then tx.textContent <- "»" + active.Cue.Text + "«"
                | None -> radioEl.hidden <- true

            // Film über der Szene
            let struct (film, filmTime, filmShow) = filmCue s
            syncOptionalVideo film filmTime filmShow
