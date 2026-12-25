namespace SpaceEngine

// =====================================================================================
//  Prologue.fs  -  Spielbarer Prolog „NULL-SIGNATUR“
//
//  Ablauf (siehe STORY_INTRO_2601AE.md):
//    Opening       (16 s) : FTA-Verband um die Osmium, Spectre-Abtauch-Ping, AETHER-Hinterhalt
//    Battle        (max.) : Spielbare Wraith-Schlacht ohne Game Over und ohne Tarn-Taste
//    EmergencyJump (~8 s) : Protokoll [SCHLEIER-0], autonomer torloser Sprung
//    GuetselEject  (~11 s): Außenrand Gütsel, Stack-Versiegelung, Kapsel-Auswurf, Implosion
//    SalvagePickup (~31 s): Doppelpuls-Notbake, Bergung durch „Kalte Ader“, Titel
//    Done                 : Aufwachen auf Kestrel, danach Schiffswahl
//
//  Reine Simulation (create/step/skip/skipOpening/obsidianCapsuleMesh) läuft ohne DOM/WebGL
//  und ist in tests/Story/prologue.test.mjs direkt überprüfbar.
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
    | Flyby
    | CanopyHit
    | Winch
    | JumpContact
    | DataSignal of hostile: bool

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
    | AllyWraith = 6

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

/// Bewegungszustand der beiden FTA-Rotten und der getarnten Begleiter.
type FtaFighter =
    { mutable Velocity: Vec3
      mutable Target: int
      mutable Joined: bool }

/// Wie es gerade um Zwei oder Drei steht. Der Ablauf liegt in PrologueStrike.
type StrikeMode =
    | Calm = 0
    | Alarm = 1     // der nächste Schlag wartet auf eine Funklücke
    | Hunted = 2    // Jäger im Heck, der Spieler kann sie abschießen
    | Locked = 3    // die Hauptbatterie eines Kreuzers schaltet auf
    | Burning = 4   // getroffen, die letzten Worte laufen
    | Veiled = 5    // SCHLEIER-0 hat übernommen, der Staffelkanal ist tot

/// Worum es in der Einblendung zu Zwei oder Drei geht.
type StrikeNote =
    | Loss = 0
    | Rescue = 1
    | Veil = 2

/// SCHLEIER-0 einer Begleitmaschine. Zu hören ist davon nichts.
/// Zwei kommt damit weg. Drei bleibt in den Strahlen hängen.
type WingVeil =
    { /// Sekunden seit dem Auslösen, davor negativ.
      mutable Age: float
      /// Richtung, in die sich der Riss öffnet.
      mutable Axis: Vec3
      /// Ladung des Sprungfelds, 0 bis 1.
      mutable Charge: float
      mutable Jumped: bool
      /// Schiffe, deren Strahlen neben der Hauptbatterie auf der Maschine stehen, als Index in Enemies.
      Beams: ResizeArray<int> }

type WingStrike =
    { mutable Mode: StrikeMode
      /// Betroffene Maschine als Index in Allies.
      mutable Prey: int
      /// 0 = erste Jagd, 1 = Hauptbatterie, 2 = letzte Jagd, 3 = vorbei.
      mutable Stage: int
      mutable Since: float
      mutable NextAt: float
      /// Fluchtrichtung im Raum. Sie dreht nicht mit dem Bug des Spielers, sonst wären die Verfolger nie zu treffen.
      mutable Axis: Vec3
      mutable Spin: float
      /// Kreuzer, dessen Hauptbatterie aufschaltet, und das Ende seines Strahls.
      mutable Battery: int
      mutable FlareUntil: float
      mutable Rescues: int
      /// SCHLEIER-0 von Zwei und Drei. Nach dem Bruch kann es bei beiden zugleich laufen.
      Veils: WingVeil[]
      /// Einblendung zu Jagd, Rettung, Notfallprotokoll und Verlust.
      mutable Note: string
      mutable NoteText: string
      mutable NoteKind: StrikeNote
      mutable NoteUntil: float
      /// Funkzeilen, die direkt auf den Schlag folgen. Solange hält das Drehbuch still.
      Lines: ResizeArray<string> }

/// Kurze Datenfunk-Sprüche laufen unabhängig vom gesprochenen Storyfunk.
type FlightMessage =
    { Sender: string
      Text: string
      Hostile: bool
      Expires: float }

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
    | Bomber = 7    // Serval mit einer schweren Außenlast
    | Stalker = 8   // hetzt Zwei oder Drei, bis der Spieler ihn abschießt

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
type PrologueHullProfile =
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
      mutable BombAway: bool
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
      Team: int // 0=Spieler, 1=FTA, 2=AETHER, 3=Wraith-Staffel
      Heavy: bool
      Bomb: bool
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
      Kind: int } // 0=fire, 1=cyan shock/implosion, 2=shield flash, 3=Mündungsblitz, 4=Einschlag, 5=Torpedo, 6=Einsprung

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
      mutable Intervention: bool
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
      mutable ClaireRescued: bool
      mutable ClaireSaves: int
      WingPairs: FtaFighter[]
      Messages: ResizeArray<FlightMessage>
      mutable MessageUntil: float
      mutable RaidTarget: int
      mutable BomberKills: int
      mutable TugEscaped: bool
      mutable JumpCount: int
      mutable NextJump: float
      mutable JumpUntil: float
      mutable ClaireVelocity: Vec3
      mutable ClaireIntent: PilotPersonality.Kind
      mutable ClaireReviewAt: float
      mutable ClaireCall: string
      mutable ClaireCallUntil: float
      mutable WingHeading: Vec3
      /// Gemeinsames Ziel von Zwei und Drei: der Jäger, den der Spieler markiert oder beschießt.
      mutable SquadTarget: int
      mutable SquadUntil: float
      /// Rahmen der Formation: Blickrichtung und Querlage des Spielers, beide gedämpft.
      mutable SquadHeading: Vec3
      mutable SquadUp: Vec3
      /// Kurzer Ruf von Zwei, Drei oder Claire. Er weicht jeder Zeile aus dem Drehbuch.
      mutable SquadCall: ActiveRadioCue option
      mutable SquadCallAt: float
      mutable SquadTurn: int
      SquadSaid: System.Collections.Generic.Dictionary<string, float>
      Strike: WingStrike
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
      /// Bereits gutgeschriebene Entlastung der Merian durch schwere Abschüsse.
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
