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
      Brake: bool
      Boost: bool
      Fire: bool
      LaunchTorpedo: bool
      CycleTarget: bool
      TargetNearest: bool }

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
      mutable Boost: float
      mutable BoostReserve: float
      mutable BoostLocked: bool
      mutable Shield: float
      MaxShield: float
      mutable Hull: float
      MaxHull: float
      mutable ShieldDelay: float
      mutable FireCooldown: float
      mutable BarrelToggle: int
      Arc: ArcLanceState
      mutable HitFlash: float
      mutable DamageFlash: float
      mutable Alive: bool }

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

type PrologueEnemy =
    { Kind: AetherKind
      Role: AetherRole
      Flight: int
      Slot: int
      Station: Vec3
      Damage: float
      MainBattery: BeamState option
      BeamMount: (Vec3 * BeamState) option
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
      Kind: int } // 0=fire, 1=cyan shock/implosion, 2=shield flash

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
      mutable PursuerIdx: int
      mutable OfferPursuer: bool
      mutable ClaireCovered: bool
      mutable ClaireVelocity: Vec3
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
      Flights: ResizeArray<AetherFlight>
      mutable JumpChargeEmitted: bool
      mutable JumpSnapEmitted: bool
      mutable StackGlitchEmitted: bool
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
    let CruiseSpeed = 120.0
    [<Literal>]
    let BoostSpeed = 245.0
    [<Literal>]
    let private MaxYawRate = 2.7
    [<Literal>]
    let private LaserSpeed = 540.0
    [<Literal>]
    let private LaserLife = 1.25
    [<Literal>]
    let MaxBolts = 220

    let private v x y z = Vec3(x, y, z)

    // Beim Geradeausflug über die 58 m hohe Observatoriumskuppel der Osmium.
    let private battleStart = v 0.0 78.0 40.0

    let emptyInput : PrologueInput =
        { Pitch = 0.0
          Yaw = 0.0
          Roll = 0.0
          Throttle = 0.0
          ThrottleDelta = 0.0
          Brake = false
          Boost = false
          Fire = false
          LaunchTorpedo = false
          CycleTarget = false
          TargetNearest = false }

    /// Alle 31 abgestimmten Dialog- und Funkzeilen aus STORY_INTRO_2601AE.md (Fassung v3.1).
    // Laufzeit der WAV plus 320–420 ms Funkpause, von prologue.test.mjs gegen die Dateien geprüft.
    let scriptLines : RadioCueDef[] =
        [| { Id = "prolog_01_wraith_init"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · BORDINTERN"; Faction = 0; Pan = 0.0; Clean = true; Duration = 6.5
             Text = "Gefechtsmodus aktiv. Transponder unterdrückt. Waffensysteme bereit." }
           { Id = "prolog_02_osm_ambush"; Speaker = "FTA OSMIUM (Reyes)"; Channel = "FTA ANALOG · ALARM"; Faction = 1; Pan = -0.15; Clean = false; Duration = 8.0
             Text = "Osmium an gesamten Verband — AETHER-Kontakte aus dem toten Winkel! Wie haben die uns hier draußen geortet?! Alle Schiffe sofort Gefechtsformation!" }
           { Id = "prolog_03_wolfram_flank"; Speaker = "FTA WOLFRAM (Brenner)"; Channel = "FTA ANALOG"; Faction = 1; Pan = -0.3; Clean = false; Duration = 8.8
             Text = "Wolfram hat verstanden! Ich schieb den Brechkopf vor eure Steuerbordflanke — die müssen erst durch zehn Meter Stahl, bevor sie an die Kuppel kommen!" }
           { Id = "prolog_04_aether_tariff_open"; Speaker = "AETHER TARIFF-04"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = -0.35; Clean = true; Duration = 11.6
             Text = "Flugkontrolle Tariff Vier. Nicht angemeldete Fracht- und Forschungsschiffe im Sperrkorridor bestätigt. Keine Zollfreigabe, keine Ladepapiere." }
           { Id = "prolog_05_aether_audit_open"; Speaker = "AETHER AUDIT-09"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.35; Clean = true; Duration = 7.9
             Text = "Als schweren Schmuggel einstufen. Aufbringung ausgesetzt — sofortige Räumung freigegeben. Keine Fracht, keine Rückläufer." }
           { Id = "prolog_06_rhodium_swarms"; Speaker = "FTA RHODIUM-3"; Channel = "FTA ANALOG"; Faction = 1; Pan = 0.25; Clean = false; Duration = 4.7
             Text = "Rhodium drei meldet zwei Schwärme Abfangjäger von oben! Die kleben sich direkt an die Beryllium-Staffel!" }
           { Id = "prolog_07_beryllium_wing"; Speaker = "BERYLLIUM-2 (Claire)"; Channel = "FTA ANALOG · COCKPIT"; Faction = 1; Pan = 0.20; Clean = false; Duration = 9.1
             Text = "Abfangjäger auf Achse zwei! Hey, schwarzer Jäger ohne Kennung — keine Ahnung, von welchem Dock du kommst, aber du fliegst sauber! Allez, bleib an meinem Flügel — allein fressen sie uns!" }
           { Id = "prolog_07b_beryllium_banter"; Speaker = "BERYLLIUM-2 (Claire)"; Channel = "FTA ANALOG · COCKPIT"; Faction = 1; Pan = 0.20; Clean = false; Duration = 8.4
             Text = "Haha — magnifique! Hast du gesehen, wie der zerplatzt ist?! Wenn wir hier lebend rauskommen, schuldest du mir ’nen echten Kaffee auf der Osmium — kein Dock-Zeug!" }
           { Id = "prolog_08_niob_salvo"; Speaker = "NIOB-4"; Channel = "FTA ANALOG · COCKPIT"; Faction = 1; Pan = -0.2; Clean = false; Duration = 8.1
             Text = "Niob vier, Außenlasten sind raus! Aber das ist kein normaler Zollstreifen — seit wann schicken die für Schmuggelware ganze Jägerstaffeln?!" }
           { Id = "prolog_09_iridium_hit"; Speaker = "FTA IRIDIUM"; Channel = "FTA ANALOG · WARNTON"; Faction = 1; Pan = 0.3; Clean = false; Duration = 7.9
             Text = "Iridium unter schwerem Beschuss! Backbord-Tank hat ’nen Treffer — wir verlieren Schub! Wenn uns keiner die Bomber vom Hals hält, gehen wir hoch!" }
           { Id = "prolog_10_osm_shields"; Speaker = "FTA OSMIUM (Reyes)"; Channel = "FTA ANALOG · STÖRUNG"; Faction = 1; Pan = -0.1; Clean = false; Duration = 9.1
             Text = "Iridium, abdrehen hinter die Wolfram! Unsere Schilde fallen unter fünfzig — die legen jedes Langstreckenband mit Störträgern zu!" }
           { Id = "prolog_11_aether_tariff_id"; Speaker = "AETHER TARIFF-04"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = -0.35; Clean = true; Duration = 10.0
             Text = "Begleitschlepper der Schmugglergruppe kampfunfähig. Hinweis: Ein dunkler Jäger im Verband führt keine gültige Kennung — weder FTA noch Gilde." }
           { Id = "prolog_12_aether_audit_writeoff"; Speaker = "AETHER AUDIT-09"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.35; Clean = true; Duration = 6.3
             Text = "Sonderposten. Nicht ins Register aufnehmen — direkt abschreiben. Der verlässt diesen Sektor nicht." }
           { Id = "prolog_12b_beryllium_hit"; Speaker = "BERYLLIUM-2 (Claire)"; Channel = "FTA ANALOG · ALARM"; Faction = 1; Pan = 0.20; Clean = false; Duration = 7.8
             Text = "Merde! Steuerbord-Triebwerk brennt! Meine Schilde sind weg, ich krieg die nicht mehr aus dem Nacken — verdammt, das sind zu viele! Ich halt die Linie… bleib bei der Osmium, hörst du?!" }
           { Id = "prolog_13_wraith_shields"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · BORDINTERN"; Faction = 0; Pan = 0.0; Clean = true; Duration = 6.7
             Text = "Schildintegrität kritisch. Feindliche Feuerleitung priorisiert diese Einheit." }
           { Id = "prolog_14_wolfram_capitals"; Speaker = "FTA WOLFRAM (Brenner)"; Channel = "FTA ANALOG"; Faction = 1; Pan = -0.25; Clean = false; Duration = 8.9
             Text = "Verdammt — AETHER-Kreuzer direkt voraus! Das ist ’ne ganze Sperrflotte! Alle Jäger, weicht aus der Hauptachse!" }
           { Id = "prolog_15_aether_smilodon"; Speaker = "AETHER SMILODON"; Channel = "AETHER · 0 % RAUSCHEN"; Faction = 2; Pan = 0.0; Clean = true; Duration = 11.1
             Text = "Sperrkreuzer Smilodon im Schussfeld. Zollverstoß bestätigt. Hauptbatterien auf Primärziel Osmium — Feuer frei." }
           { Id = "prolog_16_niob_wolfram_burning"; Speaker = "NIOB-4"; Channel = "FTA ANALOG"; Faction = 1; Pan = 0.2; Clean = false; Duration = 7.1
             Text = "Wolfram brennt! Der halbe Bug ist weg — die schneiden einfach durch uns durch!" }
           { Id = "prolog_16b_beryllium_trapped"; Speaker = "BERYLLIUM-2 (Claire)"; Channel = "FTA ANALOG · NOTRUF"; Faction = 1; Pan = 0.20; Clean = false; Duration = 8.8
             Text = "Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! Ich komm hier nicht mehr raus… Mon dieu, mein Schub ist tot! Schwarzer — dreh ab, ich zieh die Staffel auf mich…" }
           { Id = "prolog_17_osm_breach"; Speaker = "FTA OSMIUM (Reyes)"; Channel = "FTA ANALOG · ABRISS"; Faction = 1; Pan = -0.15; Clean = false; Duration = 6.1
             Text = "Hüllenbruch am Laborring! Die Kisten — versiegelt die Datenkerne, das darf nicht in deren Beschlagnahme— [Rauschen]" }
           { Id = "prolog_18_beryllium_lost"; Speaker = "BERYLLIUM-2 (Claire)"; Channel = "FTA ANALOG · ABRISS"; Faction = 1; Pan = 0.20; Clean = false; Duration = 6.2
             Text = "Osmium ist weg! Alles was noch fliegt — raus hier! Schwarzer, bitte — lauf! Hinter dir, sie schalten alle auf dich— [Signal abgerissen]" }
           { Id = "prolog_19_wraith_multilock"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · BORDINTERN"; Faction = 0; Pan = 0.0; Clean = true; Duration = 5.1
             Text = "Mehrfach-Aufschaltung. Ausweichwahrscheinlichkeit: null." }
           { Id = "prolog_20_wraith_schleier"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 9.1
             Text = "Hüllenintegrität kritisch. Pilotensteuerung gesperrt. Protokoll Schleier-Null aktiviert." }
           { Id = "prolog_21_wraith_jump"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 6.2
             Text = "Autonome Evakuierung. Torloses Sprungfeld aufgebaut. Sprung." }
           { Id = "prolog_22_wraith_seal"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 12.5
             Text = "Randsektor erreicht. Niedrige Registerdichte bestätigt. Kortikal-Stack wird versiegelt — Einsatz- und Herkunftsdaten gesperrt." }
           { Id = "prolog_23_wraith_destruct"; Speaker = "WRAITH-SYSTEM"; Channel = "WRAITH · SCHLEIER-0"; Faction = 0; Pan = 0.0; Clean = true; Duration = 5.6
             Text = "Kapsel-Auswurf abgeschlossen. Spurenvernichtung eingeleitet." }
           { Id = "prolog_24_ader_hail"; Speaker = "SCHÜRFER „KALTE ADER“"; Channel = "GÜTSEL UKW · AUSSENRAND"; Faction = 3; Pan = -0.18; Clean = false; Duration = 14.6
             Text = "Kalte Ader an Kestrel Dispo… kommst du durch? Ich bin ganz draußen am äußeren Rand, noch hinter Zeche Null. Hier treibt ’ne Rettungskapsel im toten Gestein." }
           { Id = "prolog_25_voss_check"; Speaker = "KESTREL DISPO (Voss)"; Channel = "KESTREL ANALOGBAND"; Faction = 3; Pan = 0.2; Clean = false; Duration = 6.4
             Text = "Voss hier. Schon wieder ein Wrack? Oder läuft da ’ne Schleife?" }
           { Id = "prolog_26_ader_anomaly"; Speaker = "SCHÜRFER „KALTE ADER“"; Channel = "GÜTSEL UKW · AUSSENRAND"; Faction = 3; Pan = -0.18; Clean = false; Duration = 16.4
             Text = "Nee, das isses ja — weit und breit kein Wrack, nicht mal ’n Splitter. Keine Kennung auf dem Blech, kein Puffer-Loop auf dem Band. Nur ’n ganz nackter Vitalpuls im Doppeltakt." }
           { Id = "prolog_27_ader_clamp"; Speaker = "SCHÜRFER „KALTE ADER“"; Channel = "GÜTSEL UKW · AUSSENRAND"; Faction = 3; Pan = -0.15; Clean = false; Duration = 8.9
             Text = "Ich hab sie in der Zange. Anzeige sagt, da atmet noch wer drin… aber frag mich nicht, wo die Kiste hergefallen ist." }
           { Id = "prolog_28_voss_dock"; Speaker = "KESTREL DISPO (Voss)"; Channel = "KESTREL ANALOGBAND"; Faction = 3; Pan = 0.2; Clean = false; Duration = 9.5
             Text = "Gut. Zieh sie rein, Dock zwei bleibt für dich offen. Und halt den Kanal klein — AETHER dreht heute wieder Runden am Tor." } |]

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
    let EmergencyJumpDuration = snapAt + 2.8
    let private ejectAt = duration "prolog_22_wraith_seal"
    let GuetselEjectDuration = ejectAt + 5.8
    let private clampAt =
        1.5 + duration "prolog_24_ader_hail" + duration "prolog_25_voss_check" + duration "prolog_26_ader_anomaly"
    let private titleAt = clampAt + duration "prolog_27_ader_clamp" + duration "prolog_28_voss_dock" + 0.5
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

    let private createEnemy (kind: AetherKind) (role: AetherRole) (flight: int) (slot: int) (station: Vec3) (pos: Vec3) : PrologueEnemy =
        let name, hull, radius, speed, damage, isCap =
            match kind with
            | AetherKind.KindMargay -> "AETHER Margay", 60.0, 9.0, 128.0, 7.5, false
            | AetherKind.KindOcelot -> "AETHER Ocelot", 72.0, 10.0, 120.0, 9.0, false
            | AetherKind.KindCaracal -> "AETHER Caracal · Drohne", 32.0, 8.0, 135.0, 2.5, false
            | AetherKind.KindServal -> "AETHER Serval", 260.0, 24.0, 60.0, 12.0, false
            | AetherKind.KindGepard -> "AETHER Gepard", 420.0, 42.0, 60.0, 14.0, false
            | AetherKind.KindPanther -> "AETHER Panther", 1200.0, 95.0, 55.0, 14.0, true
            | _ -> "AETHER Smilodon", 2400.0, 160.0, 55.0, 16.0, true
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
          Flight = flight
          Slot = slot
          Station = station
          Damage = damage
          MainBattery = if isCap then Some (Beam.create battery) else None
          BeamMount = mount |> Option.map (fun point -> point, Beam.create Beam.aether)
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

    let private pickNearestTarget (s: PrologueState) =
        let mutable best = -1
        let mutable bestDist = infinity
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive then
                let d = Vec3.distanceSq s.Wraith.Position e.Position
                if d < bestDist then
                    bestDist <- d
                    best <- i
        s.TargetIdx <- best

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
              Boost = 0.0
              BoostReserve = 1.0
              BoostLocked = false
              Shield = 120.0
              MaxShield = 120.0
              Hull = 140.0
              MaxHull = 140.0
              ShieldDelay = 0.0
              FireCooldown = 0.0
              BarrelToggle = 0
              Arc = ArcLance.create ()
              HitFlash = 0.0
              DamageFlash = 0.0
              Alive = true }
        let allies =
            [| { Kind = AllyKind.AllyOsmium; Callsign = "FTA Osmium"; Position = v 0.0 0.0 -260.0; Rotation = Quat.identity; Hull = 1000.0; MaxHull = 1000.0; FireCooldown = 0.9; OrbitPhase = 0.0; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyWolfram; Callsign = "FTA Wolfram"; Position = v 210.0 -18.0 -330.0; Rotation = Quat.fromAxisAngle Vec3.unitY 0.10; Hull = 760.0; MaxHull = 760.0; FireCooldown = 1.3; OrbitPhase = 1.2; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyIridium; Callsign = "FTA Iridium"; Position = v 300.0 22.0 -60.0; Rotation = Quat.fromAxisAngle Vec3.unitY 0.06; Hull = 540.0; MaxHull = 540.0; FireCooldown = 1.6; OrbitPhase = 2.4; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyRhodium; Callsign = "FTA Rhodium-3"; Position = v -190.0 40.0 -330.0; Rotation = Quat.identity; Hull = 260.0; MaxHull = 260.0; FireCooldown = 0.7; OrbitPhase = 0.6; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyBeryllium; Callsign = "Beryllium-2 (Claire)"; Position = v -42.0 16.0 -65.0; Rotation = Quat.identity; Hull = 140.0; MaxHull = 140.0; FireCooldown = 0.5; OrbitPhase = 1.7; HitFlash = 0.0; Alive = true }
               { Kind = AllyKind.AllyNiob; Callsign = "Niob-4"; Position = v 0.0 170.0 -10.0; Rotation = Quat.identity; Hull = 150.0; MaxHull = 150.0; FireCooldown = 0.8; OrbitPhase = 3.6; HitFlash = 0.0; Alive = true } |]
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
              PursuerIdx = -1
              OfferPursuer = false
              ClaireCovered = false
              ClaireVelocity = Vec3.zero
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
              Flights = ResizeArray()
              JumpChargeEmitted = false
              JumpSnapEmitted = false
              StackGlitchEmitted = false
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
              TriggeredRadio = System.Collections.Generic.HashSet()
              RadioQueue = ResizeArray()
              ActiveRadio = None
              AudioCues = ResizeArray()
              Seed = 2601 }
        spawnWave s 1
        pickNearestTarget s
        s

    let isDone (s: PrologueState) = s.Phase = Done

    let skip (s: PrologueState) =
        s.Skipped <- true
        s.Phase <- Done
        s.RadioQueue.Clear()
        s.ActiveRadio <- None

    let private enterBattle (s: PrologueState) =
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
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        claire.Position <- battleStart + v -108.0 24.0 82.0
        claire.Rotation <- s.Wraith.Rotation
        s.ClaireVelocity <- s.Wraith.Velocity
        queueRadio s "prolog_01_wraith_init"
        queueRadio s "prolog_02_osm_ambush"
        queueRadio s "prolog_03_wolfram_flank"
        queueRadio s "prolog_04_aether_tariff_open"
        queueRadio s "prolog_05_aether_audit_open"
        pickNearestTarget s

    let skipOpening (s: PrologueState) =
        if s.Phase = Opening then
            enterBattle s

    let private triggerEmergencyJump (s: PrologueState) (early: bool) =
        if s.Phase = Battle then
            s.EarlyDeath <- early
            s.Phase <- EmergencyJump
            s.PhaseTime <- 0.0
            s.MultiLock <- false
            s.Wraith.Hull <- s.Wraith.MaxHull * 0.05
            s.Wraith.Shield <- 0.0
            s.Wraith.Boost <- 0.0
            s.Wraith.HitFlash <- 0.6
            s.Wraith.DamageFlash <- 0.5
            s.Shake <- max s.Shake 0.55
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

    let private segSphereHit (a: Vec3) (b: Vec3) (center: Vec3) (radius: float) =
        let ab = b - a
        let lenSq = Vec3.lengthSq ab
        let t =
            if lenSq < 1e-8 then 0.0
            else clamp 0.0 1.0 (Vec3.dot (center - a) ab / lenSq)
        let closest = Vec3.lerp a b t
        Vec3.distanceSq closest center <= radius * radius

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

    let private applyDamageToWraith (s: PrologueState) (dmg: float) (hitPos: Vec3) =
        let w = s.Wraith
        if s.Phase = Battle && s.BattleTime >= s.VeilUntil then
            w.ShieldDelay <- if s.Wave = 1 then 1.15 elif s.Wave = 2 then 1.75 else 2.4
            w.HitFlash <- 1.0
            w.DamageFlash <- min 1.0 (w.DamageFlash + 0.55)
            s.Shake <- max s.Shake 0.45
            if w.Shield > 0.0 then
                let absorbed = min w.Shield dmg
                w.Shield <- w.Shield - absorbed
                let overflow = dmg - absorbed
                s.AudioCues.Add(ShieldHit(hitPos, true))
                if w.Shield <= 0.0 then
                    s.AudioCues.Add(ShieldBreak)
                if w.Shield <= w.MaxShield * 0.35 && s.BattleTime + duration "prolog_13_wraith_shields" < EscalationStart then
                    queueRadio s "prolog_13_wraith_shields"
                if overflow > 0.0 then
                    w.Hull <- max (w.MaxHull * 0.05) (w.Hull - overflow)
                    s.AudioCues.Add(HullHit(hitPos, true))
            else
                w.Hull <- max (w.MaxHull * 0.05) (w.Hull - dmg)
                s.AudioCues.Add(HullHit(hitPos, true))
            if w.Hull <= w.MaxHull * 0.05 && not s.EscalationStarted then
                if s.BattleTime >= s.VeilReady then veil s
                else triggerEmergencyJump s true

    /// Rempler an Rümpfen und Maschinen. Kostet Schild und Hülle, löst aber weder
    /// den Beobachter noch das Notfall-Protokoll aus.
    let private scrape (s: PrologueState) (damage: float) (point: Vec3) =
        let w = s.Wraith
        let absorbed = min w.Shield damage
        w.Shield <- w.Shield - absorbed
        w.Hull <- min w.Hull (max (w.MaxHull * 0.2) (w.Hull - (damage - absorbed)))
        w.ShieldDelay <- max w.ShieldDelay 1.2
        w.HitFlash <- 1.0
        s.Shake <- max s.Shake 0.5
        s.AudioCues.Add(HullScrape point)

    /// Die 44-m-Serval bleibt für Jäger angreifbar. Ab der Fregatte
    /// durchdringt nur ein schwerer Torpedo die Panzerung.
    let armored (e: PrologueEnemy) =
        e.Kind = AetherKind.KindGepard || e.IsCapital

    let private penetrate (s: PrologueState) (e: PrologueEnemy) player damage point =
        e.Hull <- max 0.0 (e.Hull - damage)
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
            addBlast s e.Position (if e.IsCapital then 2.6 elif heavy then 1.2 else 0.75)
                (if e.IsCapital then 320.0 elif heavy then e.Radius * 3.4 else e.Radius * 2.8) 0
            s.AudioCues.Add(EnemyExplode(e.Position, heavy))
            if s.PursuerIdx >= 0 && obj.ReferenceEquals(e, s.Enemies.[s.PursuerIdx]) then
                s.PursuerIdx <- -1
                s.OfferPursuer <- false
                s.ClaireCovered <- player
                queueRadio s "prolog_07b_beryllium_banter"
        else
            // Ein Jäger bleibt bis zum ersten schweren Treffer in der Rotte.
            // Der Flügelmann deckt ihn, während er quer zur Schussbahn ausbricht.
            if player && (e.Kind = AetherKind.KindMargay || e.Kind = AetherKind.KindOcelot)
               && e.Hull <= e.MaxHull * 0.75 && s.BattleTime > e.BreakAt + 4.0 then
                let side = if e.Slot % 2 = 0 then 1.0 else -1.0
                let axis = Quat.right s.Wraith.Rotation * side + Quat.up s.Wraith.Rotation * (0.6 - float (e.Slot % 3) * 0.55)
                e.BreakAxis <- Vec3.normalize axis
                e.BreakAt <- s.BattleTime + 0.18
            s.AudioCues.Add(HullHit(point, false))

    let private hitEnemy s e player damage point =
        if not (armored e) then penetrate s e player damage point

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
            s.ShotsFired <- s.ShotsFired + 1
            s.AudioCues.Add(ArcDischarge w.Arc.Hits.Count)
            for hop in 0 .. w.Arc.Hits.Count - 1 do
                let e = enemies.[w.Arc.Hits.[hop]]
                hitEnemy s e true (ArcLance.damage hop) e.Position

    let private lockDuration = 1.4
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
        pod.LockTime <- if acquiring then min lockDuration (pod.LockTime + dt) else 0.0
        if launch && pod.LockTime >= lockDuration then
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
                            penetrate s enemy true 480.0 pod.Position
                            addBlast s pod.Position 0.85 40.0 0
                            s.AudioCues.Add NiobImpact
                        | _ -> ()

    let private laserOrigin (w: WraithCraft) =
        w.Position + Quat.rotateVec3 w.Rotation (v 0.0 -0.34 0.12)

    let private laserLead (origin: Vec3) (enemy: PrologueEnemy) =
        // Die Bolzen erben keine Geschwindigkeit der Wraith.
        let p = enemy.Position - origin
        let vel = enemy.Velocity
        let t = Ballistics.interceptTime p.X p.Y p.Z vel.X vel.Y vel.Z LaserSpeed
        if t > 0.0 && t < LaserLife then ValueSome (enemy.Position + vel * t)
        else ValueNone

    let private assistEdge = cos (5.0 * Math.PI / 180.0)
    let private assistInner = cos (3.0 * Math.PI / 180.0)
    let private maxDeflection = tan (4.0 * Math.PI / 180.0)

    // Beide Läufe teilen sich die Visierachse. Die Zielwahl für T/N und die Lanze
    // bleibt unabhängig davon, welcher Vorhaltepunkt gerade am nächsten liegt.
    let private laserAssist (s: PrologueState) =
        let origin = laserOrigin s.Wraith
        let forward = Quat.forward s.Wraith.Rotation
        let mutable best = assistEdge
        let mutable idx = -1
        let mutable point = Vec3.zero
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && not (armored e) then
                match laserLead origin e with
                | ValueSome lead ->
                    let alignment = Vec3.dot forward (Vec3.normalize (lead - origin))
                    if alignment > best then
                        best <- alignment
                        idx <- i
                        point <- lead
                | ValueNone -> ()
        let strength = min 1.0 ((best - assistEdge) / (assistInner - assistEdge))
        struct (idx, point, strength)

    let private laserDirection (s: PrologueState) (muzzle: Vec3) =
        let forward = Quat.forward s.Wraith.Rotation
        let struct (idx, point, strength) = laserAssist s
        if idx < 0 then forward
        else
            // Am Kegelrand sanft ausblenden und auch auf kurze Distanz den
            // Schwenkwinkel jedes Laufs begrenzen. Nach dem Abschuss freier Flug.
            let offset = point - muzzle
            let depth = Vec3.dot offset forward
            let lateral = offset - forward * depth
            let limit = depth * maxDeflection / max 1e-6 (Vec3.length lateral)
            forward * depth + lateral * min strength limit

    let private flyWraith (w: WraithCraft) (ctrl: PrologueInput) (dt: float) =
        // Feine Korrekturen um die Stickmitte, volle Drehrate bei Ausweichmanövern.
        // Beim Loslassen und Gegensteuern greifen die Steuerdüsen stärker zu.
        let steer rate command limit =
            let target = command * (0.7 + 0.3 * abs command) * limit
            let response = if rate * target <= 0.0 && rate <> 0.0 then 32.0 else 18.0
            target + (rate - target) * exp (-response * dt)
        w.PitchRate <- steer w.PitchRate ctrl.Pitch 2.85
        w.YawRate <- steer w.YawRate ctrl.Yaw MaxYawRate
        w.RollRate <- steer w.RollRate ctrl.Roll 3.8
        w.Rotation <- Quat.integrateLocal w.Rotation w.PitchRate w.YawRate w.RollRate dt

        if ctrl.Brake then
            w.Throttle <- 0.0
            w.Boost <- 0.0
        elif abs ctrl.ThrottleDelta > 1e-6 then
            w.Throttle <- clamp 0.0 1.0 (w.Throttle + ctrl.ThrottleDelta * dt)
        elif ctrl.Throttle >= 0.0 then
            w.Throttle <- clamp 0.0 1.0 ctrl.Throttle

        if ctrl.Boost && not ctrl.Brake && not w.BoostLocked && w.BoostReserve > 0.0 then
            w.Boost <- min 1.0 (w.Boost + dt * 10.0)
            w.BoostReserve <- max 0.0 (w.BoostReserve - dt * 0.28)
            if w.BoostReserve <= 0.0 then w.BoostLocked <- true
        else
            w.Boost <- max 0.0 (w.Boost - dt * 8.0)
            w.BoostReserve <- min 1.0 (w.BoostReserve + dt * 0.32)
            if w.BoostLocked && w.BoostReserve >= 0.3 then w.BoostLocked <- false

        // Boost aus dem Stand erreicht dasselbe Tempo wie bei vollem Schub.
        let cruise = CruiseSpeed * w.Throttle
        let speed = cruise + (BoostSpeed - cruise) * w.Boost
        let response = if ctrl.Brake then 22.0 else 12.0
        let desired = Quat.forward w.Rotation * speed
        w.Velocity <- Vec3.lerp w.Velocity desired (1.0 - exp (-response * dt))
        w.Position <- w.Position + w.Velocity * dt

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

    /// B-2 hält die hintere Backbordstaffel. Der Kurs folgt dem Flugweg,
    /// nicht der Rollachse der Wraith. Nur ein kurzer Abfangstoß löst die
    /// Formation auf, danach sammelt sich Claire wieder hinter dem Spieler.
    let private updateClaire (s: PrologueState) (ally: AllyShip) dt =
        let w = s.Wraith
        let fraction = ally.Hull / ally.MaxHull
        let trailing = ally.Position - w.Position
        let distance = Vec3.length trailing
        let threatened = s.PursuerIdx >= 0
        let now = s.BattleTime
        if fraction < 0.5 || threatened then s.CoverTarget <- -1
        elif s.CoverTarget >= 0 then
            let bandit = s.Enemies.[s.CoverTarget]
            if not bandit.Alive || distance > 380.0 || now >= s.BreakUntil
               || Vec3.distanceSq ally.Position bandit.Position < 115.0 * 115.0 then
                s.CoverTarget <- -1
                s.BreakUntil <- now + 4.0
        elif distance < 240.0 && now > s.BreakUntil then
            let mutable nearest = 510.0 * 510.0
            for i in 0 .. s.Enemies.Count - 1 do
                let e = s.Enemies.[i]
                if e.Alive && (e.Role = AetherRole.Hunter || e.Role = AetherRole.Wing || e.Role = AetherRole.Escort) then
                    let delta = w.Position - e.Position
                    let d = Vec3.lengthSq delta
                    if d < nearest && Vec3.dot delta e.Velocity > 0.5 * sqrt (d * Vec3.lengthSq e.Velocity) then
                        nearest <- d
                        s.CoverTarget <- i
            if s.CoverTarget >= 0 then s.BreakUntil <- now + 3.2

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
            let desired =
                if fraction < 0.5 then
                    pace <- 46.0
                    feed <- Vec3.zero
                    v -240.0 80.0 -60.0
                elif threatened then
                    // Aus der Verfolgerlinie scheren und ihn vor die Wraith ziehen.
                    let phase = (now - 57.0) * 0.95
                    pace <- 235.0
                    w.Position + axis * 165.0 - right * (94.0 + 62.0 * cos phase) + up * (24.0 + 35.0 * sin phase)
                elif s.CoverTarget >= 0 then
                    let e = s.Enemies.[s.CoverTarget]
                    feed <- Vec3.zero
                    e.Position + e.Velocity * 0.75 - right * 58.0 + up * 26.0
                else
                    if distance > 260.0 || speed > 155.0 then pace <- 245.0
                    w.Position - right * (90.0 + 0.18 * speed) - axis * (74.0 + 0.34 * speed) + up * 26.0
            let mutable wanted = feed + (desired - ally.Position) * 1.15
            // Bei einem kreuzenden Kurs rechtzeitig aus der Schussbahn steigen.
            let relative = s.ClaireVelocity - w.Velocity
            let closest = clamp 0.0 0.8 (-Vec3.dot trailing relative / max 1.0 (Vec3.lengthSq relative))
            let miss = Vec3.mulAdd trailing relative closest
            if Vec3.lengthSq miss < 76.0 * 76.0 then
                let away = Vec3.normalize (miss + up * 18.0)
                wanted <- wanted + away * (165.0 * (1.0 - Vec3.length miss / 76.0))
            let change = limitLength pace wanted - s.ClaireVelocity
            s.ClaireVelocity <- s.ClaireVelocity + limitLength (195.0 * dt) (change * (1.0 - exp (-3.5 * dt)))
            let direction = if Vec3.lengthSq s.ClaireVelocity > 100.0 then Vec3.normalize s.ClaireVelocity else axis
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
            addBlast s flagship.Position 5.5 510.0 0
            addBlast s flagship.Position 3.0 660.0 1
            s.AudioCues.Add(CapitalExplode flagship.Position)
            s.Shake <- 0.95
        if crosses warningAt then queueRadio s "prolog_18_beryllium_lost"
        if crosses (lockAt - 0.2) && claire.Alive then
            claire.Alive <- false
            claire.Hull <- 0.0
            addBlast s claire.Position 1.6 56.0 0
            s.AudioCues.Add(EnemyExplode(claire.Position, true))
        if crosses lockAt then
            s.MultiLock <- true
            queueRadio s "prolog_19_wraith_multilock"
        if not s.FinalHitApplied && s.BattleTime >= s.EscalationAt + (EscalationFinalHit - EscalationStart) then
            s.FinalHitApplied <- true
            addBlast s s.Wraith.Position 0.9 28.0 0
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

    let private hitAlly (s: PrologueState) (ally: AllyShip) damage =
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
                addBlast s ally.Position 1.4 (allyRadius ally.Kind * 3.0) 0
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
                | AetherKind.KindPanther -> rate <- rate + 0.35
                | AetherKind.KindSmilodon -> rate <- rate + 1.1
                | _ -> ()
        rate

    // FTA-Doktrin: Die nächste Besatzung schießt genau den Bolzen ab, der die Wraith
    // wirklich treffen würde. Nach Schildbruch gibt sie auch ihre Reserve her und
    // fällt danach länger aus.
    let private ftaCover (s: PrologueState) (b: PrologueBolt) =
        let w = s.Wraith
        let now = s.BattleTime
        let emergency = now < s.CoverReady
        if emergency && not (w.Shield <= 0.0 && now >= s.ReserveReady) then false
        else
            let ahead = b.Position + (b.Velocity - w.Velocity) * (min 0.32 b.Life)
            if not (segSphereHit b.Position ahead w.Position 8.5) then false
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
                    s.CoverReady <- now + (if emergency then 6.0 else 2.4)
                    if emergency then s.ReserveReady <- now + 16.0
                    s.AudioCues.Add(FtaIntercept s.CoverOrigin)
                    addBlast s b.Position 0.25 7.0 2
                    true

    let private startRun (s: PrologueState) (f: AetherFlight) (primary: Vec3) (ordered: bool) =
        s.Runs <- s.Runs + 1
        // In Welle 1 gilt jeder dritte Anlauf der Wraith, danach jeder zweite.
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        // Die Sturzschwärme bleiben an Claires Flügel, bis die Feuerlinie eintrifft.
        if f.OnWing && (s.Wave2Spawned || not claire.Alive || s.EscalationStarted) then f.OnWing <- false
        f.OnWraith <- not f.OnWing && (f.Hunt || s.EscalationStarted || ordered || s.Runs % (if s.Wave >= 2 then 2 else 3) = 0)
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
        let wanted = if dist > 1.0 then delta * (min e.Speed (dist * 0.8) / dist) else Vec3.zero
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
                scrape s (min 45.0 (closing * 0.22)) w.Position

    let private stepBattle (s: PrologueState) (ctrl: PrologueInput) (dt: float) =
        let previousTime = s.BattleTime
        s.BattleTime <- s.BattleTime + dt
        let w = s.Wraith
        w.PrevPosition <- w.Position
        w.PrevRotation <- w.Rotation
        w.HitFlash <- max 0.0 (w.HitFlash - dt * 3.5)
        w.DamageFlash <- max 0.0 (w.DamageFlash - dt * 2.2)
        if s.MarkTimer > 0.0 then s.MarkTimer <- max 0.0 (s.MarkTimer - dt)
        if s.ReliefTimer > 0.0 then s.ReliefTimer <- max 0.0 (s.ReliefTimer - dt)
        if s.CoverFlash > 0.0 then s.CoverFlash <- max 0.0 (s.CoverFlash - dt)

        // Schild-Erholung
        if w.ShieldDelay > 0.0 then w.ShieldDelay <- max 0.0 (w.ShieldDelay - dt)
        elif w.Shield < w.MaxShield then w.Shield <- min w.MaxShield (w.Shield + 24.0 * dt)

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
        if not s.Wave3Spawned && (s.BattleTime >= 145.0 || (s.BattleTime >= 130.0 && s.Kills >= 10)) then
            spawnWave s 3
        // Claires Notruf wartet, bis die Niob den Schnitt durch die Wolfram gemeldet hat.
        if s.Wave3Spawned && staged s BeatBowCut && (s.BattleTime >= 185.0 || (s.BattleTime >= 166.0 && s.Kills >= 12)) then
            queueRadio s "prolog_16b_beryllium_trapped"

        // AUDIT-09 schreibt den schwarzen Jäger ab: Ab jetzt hält die Feuerleitung
        // vor, und eine eigene Rotte bleibt an der Wraith.
        if not s.Marked && spoken s "prolog_12_aether_audit_writeoff" then
            s.Marked <- true
            s.MarkTimer <- 6.0
            s.HunterAt <- s.BattleTime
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
        if s.Marked && hunters = 0 && s.BattleTime >= s.HunterAt && not s.EscalationStarted && alive.[int AetherKind.KindOcelot] <= 16 then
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
        flyWraith w ctrl dt

        // Zielwechsel
        if ctrl.TargetNearest then
            pickNearestTarget s
            if s.TargetIdx = s.PursuerIdx then s.OfferPursuer <- false
        elif ctrl.CycleTarget && s.OfferPursuer && s.PursuerIdx >= 0 then
            s.TargetIdx <- s.PursuerIdx
            s.OfferPursuer <- false
        elif ctrl.CycleTarget && s.Enemies.Count > 0 then
            let mutable found = -1
            for stepI in 1 .. s.Enemies.Count do
                let idx = (max 0 s.TargetIdx + stepI) % s.Enemies.Count
                if found < 0 && s.Enemies.[idx].Alive then found <- idx
            s.TargetIdx <- found
        elif s.TargetIdx < 0 || s.TargetIdx >= s.Enemies.Count || not s.Enemies.[s.TargetIdx].Alive then
            pickNearestTarget s

        updateSupport s ctrl.LaunchTorpedo dt

        // Ein gemeinsamer Abzug in Slot 1. Wechseln umgeht die Schusspause nicht.
        ArcLance.tick w.Arc dt
        w.FireCooldown <- max 0.0 (w.FireCooldown - dt)
        if ctrl.Fire && w.FireCooldown <= 1e-9 && w.Arc.Selected then
            fireArc s
        elif ctrl.Fire && w.FireCooldown <= 1e-9 then
            w.FireCooldown <- 0.14
            w.BarrelToggle <- 1 - w.BarrelToggle
            let side = if w.BarrelToggle = 0 then -3.15 else 3.15
            let muzzle = laserOrigin w + Quat.right w.Rotation * side
            fireBolt s 0 muzzle (laserDirection s muzzle) LaserSpeed 12.0 LaserLife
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
                    if tgt.Alive && not (armored tgt) && range < 760.0
                       && (not claireFlying || Vec3.dot (Quat.forward ally.Rotation) (tgt.Position - ally.Position) > range * 0.8) then
                        ally.FireCooldown <- if ally.Kind = AllyKind.AllyOsmium then 1.4 else 1.8
                        let dir = Vec3.normalize (tgt.Position + tgt.Velocity * (range / 360.0) - ally.Position)
                        fireBolt s 1 ally.Position dir 360.0 8.0 2.2
                        if ally.Kind = AllyKind.AllyBeryllium || ally.Kind = AllyKind.AllyOsmium then
                            s.AudioCues.Add(AllyLaser ally.Position)

        // AETHER: Die Feuerlinie hält Abstand und schießt im gemeinsamen Takt.
        // Rotten laufen in Formation an, die Kreuzer rücken von weit hinten vor.
        for f in s.Flights do
            updateFlight s f primary dt
            f.Seen <- 0
        let volley = int (s.BattleTime / 2.5)
        let fireOrder = volley > int (previousTime / 2.5)
        let veiled = s.BattleTime < s.VeilUntil
        // Jede vierte Liniensalve gilt nach dem Befehl der Wraith.
        let huntVolley = s.Marked && volley % 4 = 0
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
                let mutable engaged = false
                let elapsed = s.BattleTime - e.BreakAt
                let breaking = elapsed >= 0.0 && elapsed < 1.7 && e.Speed > 0.0
                if breaking then
                    // Ausweichgeschwindigkeit stetig aufbauen, danach wieder
                    // eindrehen. Die übrigen Maschinen halten ihre Plätze.
                    let desired = e.BreakAxis * e.Speed + Quat.forward e.Rotation * (0.45 * e.Speed)
                    e.Velocity <- e.Velocity + limitLength (220.0 * dt) (desired - e.Velocity)
                    e.Position <- Vec3.mulAdd e.Position e.Velocity dt
                    e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation e.Velocity Vec3.unitY) (1.0 - exp (-6.0 * dt))
                match e.Role with
                | AetherRole.Wing | AetherRole.Hunter ->
                    let fi = flightIndex s e.Flight
                    if breaking && fi >= 0 then s.Flights.[fi].Seen <- s.Flights.[fi].Seen + 1
                    elif fi >= 0 then
                        let f = s.Flights.[fi]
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
                        let aim = if huntVolley && not veiled then wraithAim e.Position 600.0 else primary
                        launchBolt true s 2 e.Position (aim - e.Position) 600.0 e.Damage 3.4
                        if rank % 2 = 0 then s.AudioCues.Add(EnemyLaser e.Position)
                | AetherRole.Capital ->
                    advance e e.Station dt
                    let facing = flagship.Position - e.Position
                    e.Rotation <- Quat.slerp e.Rotation (Quat.lookRotation (Vec3.normalize facing) Vec3.unitY) (1.0 - exp (-0.8 * dt))
                    if fireOrder && e.FireCooldown <= 0.0 && Vec3.distanceSq e.Position primary < 2700.0 * 2700.0 then
                        e.FireCooldown <- 2.2
                        launchBolt true s 2 e.Position (primary - e.Position) 600.0 e.Damage 4.6
                        s.AudioCues.Add(EnemyLaser e.Position)
                    match e.MainBattery with
                    | Some beam ->
                        if s.FireFree && flagship.Alive then
                            engaged <- true
                            let wolfram = s.Allies.[int AllyKind.AllyWolfram]
                            if e.Kind = AetherKind.KindPanther && wolfram.Alive && not (staged s BeatBowCut) then
                                // Erst der Brechkopf, der im Weg steht.
                                if fireBattery s e beam wolfram (v 0.0 6.0 -84.0) dt then s.BowBurn <- s.BowBurn + dt
                            else
                                // Smilodon auf die Kuppel, Panther auf den Laborring.
                                let spot =
                                    if e.Kind = AetherKind.KindSmilodon then v 0.0 34.0 -48.0
                                    else v (if e.Station.X < 0.0 then -30.0 else 30.0) 8.0 40.0
                                fireBattery s e beam flagship spot dt |> ignore
                        else Beam.advance beam 0.0 dt |> ignore
                    | None -> ()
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
                            s.AudioCues.Add(EnemyLaser e.Position)
                | _ ->
                    // Claires Verfolger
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
                    let power =
                        if not engaged && not veiled && distance > 8.5 && Beam.inCone beam offset distance then
                            beam.Impact <- w.Position - offset * (8.5 / distance)
                            Beam.power beam.Profile distance
                        else 0.0
                    let exposure = Beam.advance beam power dt
                    if exposure > 0.0 then
                        applyDamageToWraith s (Beam.damage beam.Profile w.Shield exposure) beam.Impact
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
                    let gap = e.Radius * 0.55 + 4.5
                    let apart = w.Position - e.Position
                    let d2 = Vec3.lengthSq apart
                    if d2 < gap * gap then
                        let d = sqrt d2
                        let normal = if d > 0.01 then apart / d else Vec3.unitY
                        w.Position <- w.Position + normal * (gap - d)
                        if s.BattleTime >= s.BumpAt then
                            s.BumpAt <- s.BattleTime + 0.45
                            scrape s 14.0 e.Position
                            hitEnemy s e true 40.0 e.Position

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
                            let hit =
                                match enemyHull e.Kind with
                                | ValueSome hull ->
                                    insideHull hull e.Position e.Rotation b.Position 1.5 || insideHull hull e.Position e.Rotation mid 1.5
                                | ValueNone ->
                                    segSphereHit b.PrevPosition b.Position e.Position (e.Radius + (if b.Team = 0 then 1.5 else 2.5))
                            if hit then
                                b.Alive <- false
                                hitEnemy s e (b.Team = 0) b.Damage b.Position
                    // Eigene Rümpfe schlucken Fehlschüsse der Wraith.
                    if b.Alive && b.Team = 0 then
                        for a in 0 .. 3 do
                            let body = s.Allies.[a]
                            if b.Alive && body.Alive && insideHull (allyHulls.[a].Force()) body.Position body.Rotation b.Position 0.0 then
                                b.Alive <- false
                else
                    // Eine Eskorte in der Schussbahn fängt den Bolzen ab.
                    if not veiled && segSphereHit b.PrevPosition b.Position w.Position 8.5 then
                        b.Alive <- false
                        applyDamageToWraith s b.Damage b.Position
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
                                    if a >= 3 || b.Heavy then hitAlly s ally b.Damage
                                    else ally.HitFlash <- 1.0
                                    if a = int AllyKind.AllyIridium && s.Wave2Spawned && not (staged s BeatTankHit)
                                       && s.BattleTime >= s.WaveAt + 7.0 then tankHit ()
            if not b.Alive then s.Bolts.RemoveAt(i)

        // Explosionen/Ringe altern
        for i = s.Blasts.Count - 1 downto 0 do
            let bl = s.Blasts.[i]
            bl.Age <- bl.Age + dt
            if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)

    let step (s: PrologueState) (ctrl: PrologueInput) (dt: float) =
        if s.Phase = Done then ()
        else
            let dt = clamp 0.0 0.1 dt
            s.TotalTime <- s.TotalTime + dt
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
                if s.PhaseTime < 4.5 then s.SpectreAlpha <- 0.65
                elif s.PhaseTime < 6.2 then s.SpectreAlpha <- max 0.0 (0.65 * (1.0 - (s.PhaseTime - 4.5) / 1.7))
                else s.SpectreAlpha <- 0.0
                s.SpectrePos <- v (420.0 + s.PhaseTime * 18.0) 95.0 (-820.0 - s.PhaseTime * 22.0)

                // Wraith-Vorbeiflug beim Ende von Reel 1b
                let w = s.Wraith
                w.PrevPosition <- w.Position
                w.PrevRotation <- w.Rotation
                if s.PhaseTime < 10.0 then
                    w.Position <- v 0.0 18.0 120.0
                    w.Boost <- 0.0
                else
                    let t = (s.PhaseTime - 10.0) / 6.0
                    w.Position <- Vec3.lerp (v 0.0 18.0 120.0) battleStart (min 1.0 t)
                    w.Boost <- if t > 0.25 then 0.8 else 0.0
                if s.PhaseTime >= OpeningDuration then
                    enterBattle s

            | Battle ->
                stepBattle s ctrl dt

            | EmergencyJump ->
                let t = s.PhaseTime
                let reel = t - (EmergencyJumpDuration - 8.0)
                // Die Wraith löst sich aus der Formation, während das Protokoll übernimmt.
                s.Wraith.Position <- s.Wraith.Position + Quat.forward s.Wraith.Rotation * (42.0 * dt)
                for i = s.Blasts.Count - 1 downto 0 do
                    let bl = s.Blasts.[i]
                    bl.Age <- bl.Age + dt
                    if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)
                s.Wraith.HitFlash <- max 0.0 (s.Wraith.HitFlash - dt * 1.4)
                s.Wraith.DamageFlash <- max 0.0 (s.Wraith.DamageFlash - dt * 1.2)
                if t >= jumpOrder then queueRadio s "prolog_21_wraith_jump"
                if t >= silentAt - 2.8 && not s.JumpChargeEmitted then
                    s.JumpChargeEmitted <- true
                    s.AudioCues.Add(PhaseJumpCharge)
                if t >= snapAt && not s.JumpSnapEmitted then
                    s.JumpSnapEmitted <- true
                    s.Shake <- 1.1
                    s.AudioCues.Add(PhaseJumpSnap)
                    addBlast s (s.Wraith.Position + Quat.forward s.Wraith.Rotation * 18.0) 2.2 68.0 1
                elif reel > 3.5 && not s.JumpSnapEmitted then
                    s.Shake <- max s.Shake 0.35
                s.Wraith.Boost <- clamp 0.2 1.0 ((reel - 3.5) / 2.0)
                s.VeilColor <- 1
                s.VeilAlpha <- clamp 0.0 1.0 ((reel - 6.4) / 1.4)
                if s.PhaseTime >= EmergencyJumpDuration then
                    s.Phase <- GuetselEject
                    s.PhaseTime <- 0.0
                    s.WraithImploded <- false
                    s.Wraith.Position <- v 0.0 0.0 0.0
                    s.Wraith.Rotation <- Quat.identity
                    s.CapsulePos <- s.Wraith.Position
                    s.CapsuleRot <- Quat.identity
                    s.Blasts.Clear()
                    s.Bolts.Clear()
                    s.AudioCues.Add(StackGlitch)
                    s.StackGlitchEmitted <- true
                    s.GlitchTimer <- 2.2
                    forceRadio s "prolog_22_wraith_seal"

            | GuetselEject ->
                let reel = s.PhaseTime - (GuetselEjectDuration - 8.0)
                if s.PhaseTime < 0.8 then
                    s.VeilColor <- 1
                    s.VeilAlpha <- max 0.0 (1.0 - s.PhaseTime / 0.8)
                elif reel >= 6.6 then
                    s.VeilColor <- 0
                    s.VeilAlpha <- clamp 0.0 1.0 ((reel - 6.6) / 1.3)
                else
                    s.VeilAlpha <- 0.0

                if s.PhaseTime >= ejectAt && not s.EjectEmitted then
                    s.EjectEmitted <- true
                    s.AudioCues.Add(CapsuleEject)
                    queueRadio s "prolog_23_wraith_destruct"
                if s.EjectEmitted then
                    let te = s.PhaseTime - ejectAt
                    s.CapsulePos <- v (te * 2.2) (-te * 0.8) (te * 8.5)
                    s.CapsuleRot <- Quat.fromAxisAngle (Vec3.normalize (v 0.3 0.9 0.2)) (te * 0.42)
                if reel >= 4.6 && not s.ImplodeEmitted then
                    s.ImplodeEmitted <- true
                    s.WraithImploded <- true
                    s.AudioCues.Add(WraithImplode)
                    addBlast s s.Wraith.Position 1.8 46.0 1
                for i = s.Blasts.Count - 1 downto 0 do
                    let bl = s.Blasts.[i]
                    bl.Age <- bl.Age + dt
                    if bl.Age >= bl.Duration then s.Blasts.RemoveAt(i)
                if s.PhaseTime >= GuetselEjectDuration then
                    s.Phase <- SalvagePickup
                    s.PhaseTime <- 0.0
                    s.CapsulePos <- v 0.0 0.0 0.0
                    s.CapsuleRot <- Quat.fromAxisAngle (Vec3.normalize (v 0.2 1.0 0.3)) 0.4
                    s.TugPos <- v -4.0 3.0 -96.0
                    s.TugRot <- Quat.lookRotation (Vec3.normalize (s.CapsulePos - s.TugPos)) Vec3.unitY
                    s.BeaconTimer <- 0.0
                    s.BeaconPulseIndex <- -1

            | SalvagePickup ->
                let t = s.PhaseTime
                s.VeilColor <- 0
                s.VeilAlpha <- clamp 0.0 1.0 (max (1.0 - t / 1.2) ((t - titleAt + 1.6) / 1.6))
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

                // Erst das Signal orten, dann auf den letzten Metern abbremsen.
                // Ab dem Greiferschlag bewegen sich Kapsel und Schürfer als Einheit.
                let approach = clamp 0.0 1.0 (t / clampAt)
                let departure = max 0.0 (t - clampAt - 2.0)
                s.CapsulePos <- v 0.0 0.08 0.52 * (departure * departure)
                let goal = s.CapsulePos + v 0.0 0.0 -14.6
                s.TugPos <- Vec3.lerp (v -4.0 3.0 -96.0) goal (approach * approach * (3.0 - 2.0 * approach))
                s.TugRot <- Quat.fromAxisAngle Vec3.unitY Math.PI

                if t >= SalvagePickupDuration && s.ActiveRadio.IsNone && s.RadioQueue.Count = 0 then
                    s.Phase <- Done
                    s.VeilAlpha <- 1.0

            | Done -> ()

            if s.Phase = EmergencyJump then s.Bolts.Clear()
            updateRadio s dt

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
          Enemies: InstanceBatch[] }

    let private mkBatch (renderer: Renderer) (mesh: MeshData) cap shine spec =
        let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap Opaque
        b.Shininess <- shine
        b.Specular <- spec
        b

    let createBatches (renderer: Renderer) : Batches =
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
          Enemies =
            [| mkBatch renderer (AetherWingMeshes.margay ()) 24 68.0 0.52
               mkBatch renderer (AetherWingMeshes.ocelot ()) 28 68.0 0.52
               mkBatch renderer (AetherWingMeshes.caracal ()) 20 68.0 0.52
               mkBatch renderer (AetherFleetMeshes.serval ()) 6 66.0 0.50
               mkBatch renderer (AetherFleetMeshes.gepard ()) 4 66.0 0.50
               mkBatch renderer (AetherFleetMeshes.panther ()) 2 64.0 0.48
               mkBatch renderer (AetherFleetMeshes.smilodon ()) 2 64.0 0.48 |] }

    let private lookAtCamera (cam: Camera) (pos: Vec3) (target: Vec3) (fov: float) =
        cam.Position <- pos
        let dir = target - pos
        if Vec3.lengthSq dir > 1e-6 then
            cam.Rotation <- Quat.lookRotation (Vec3.normalize dir) Vec3.unitY
        cam.Fov <- fov

    let updateCamera (s: PrologueState) (cam: Camera) (dt: float) =
        match s.Phase with
        | Opening ->
            let t = s.PhaseTime
            if t < 8.0 then
                let p = v (-260.0 + t * 28.0) (68.0 - t * 3.0) (90.0 - t * 18.0)
                let tgt = if t < 4.5 then v 0.0 0.0 -260.0 else Vec3.lerp (v 0.0 0.0 -260.0) s.SpectrePos ((t - 4.5) / 3.5)
                lookAtCamera cam p tgt 0.96
            else
                let t2 = t - 8.0
                let p = Vec3.lerp (v 60.0 42.0 185.0) (battleStart + v 0.0 5.0 22.0) (clamp 0.0 1.0 (t2 / 7.5))
                lookAtCamera cam p s.Wraith.Position (0.94 + clamp 0.0 0.14 ((t2 - 5.0) * 0.04))
        | Battle ->
            let w = s.Wraith
            cam.ChaseOffset <- Vec3(0.0, 5.4, 21.0)
            cam.CockpitOffset <- Vec3(0.0, 1.05, -3.35)
            if not s.BattleCameraSnapped then
                Camera.snap cam w.Position w.Rotation
                s.BattleCameraSnapped <- true
            let fwdSpeed = Vec3.dot w.Velocity (Quat.forward w.Rotation)
            let turn = w.YawRate / MaxYawRate
            Camera.feel cam (fwdSpeed / CruiseSpeed) turn dt
            Camera.updateWithChaseResponse cam w.Position w.Rotation w.Boost 3.0 dt
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | EmergencyJump ->
            let t = s.PhaseTime * 8.0 / EmergencyJumpDuration
            let w = s.Wraith
            let dist = 16.0 + t * 3.5
            let p = w.Position - Quat.forward w.Rotation * dist + Vec3.unitY * (3.5 + t * 0.4)
            let fov = 0.96 + (if t > 3.5 then (t - 3.5) * 0.11 else 0.0)
            lookAtCamera cam p (w.Position + Quat.forward w.Rotation * 12.0) (min 1.52 fov)
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | GuetselEject ->
            let t = s.PhaseTime
            let angle = min 1.0 (t / ejectAt) * 1.25
            let camP = s.CapsulePos + v (sin angle * 14.0) 4.5 (cos angle * 15.0)
            let target = Vec3.lerp s.Wraith.Position s.CapsulePos (if s.EjectEmitted then 0.25 else 0.0)
            cam.Jolt <- Quat.identity
            lookAtCamera cam camP target 0.98
        | SalvagePickup ->
            let t = s.PhaseTime
            if t < 15.5 then
                // Die Kapsel vor dem herannahenden Schürfer, dann über dessen Schulter.
                let angle = -0.24 + t * 0.032
                let camP = v (sin angle * 14.0) (2.4 + 0.09 * t) (cos angle * 14.0)
                lookAtCamera cam camP (v 0.0 0.0 -6.0) 0.78
            elif t < clampAt then
                let p = clamp 0.0 1.0 ((t - 15.5) / 14.0)
                let camP = s.TugPos + v (12.0 + 8.0 * p) (7.5 - p * 3.0) (-17.0 + 26.0 * p)
                lookAtCamera cam camP (Vec3.lerp s.TugPos s.CapsulePos 0.45) 0.95
            else
                let d = t - clampAt
                let camP = s.TugPos + v (25.0 + d * 1.8) (7.0 + d) (22.0 - d * 4.2)
                lookAtCamera cam camP (s.TugPos + v 0.0 0.0 7.0) 0.92
        | Done -> ()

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

    /// Gleiche Raumprojektion wie im regulären Flug. Die Halbdistanz
    /// entspricht der Reichweite der Lanze. Die Spitze zeigt die Höhe an.
    let private drawWingRadar (s: PrologueState) (ctx: CanvasRenderingContext2D) height =
        let w = s.Wraith
        let claire = s.Allies.[int AllyKind.AllyBeryllium]
        let frame = Quat.conjugate w.Rotation
        let range = ArcLance.range * 2.0
        let rx, ry = 93.0, 34.0
        ctx.save ()
        ctx.translate (132.0, height - 177.0)
        ctx.save ()
        ctx.scale (1.0, ry / rx)
        ctx.lineWidth <- 1.4
        ctx.strokeStyle <- U3.Case1 "rgba(98,210,239,0.6)"
        ctx.fillStyle <- U3.Case1 "rgba(5,19,30,0.82)"
        ctx.beginPath ()
        ctx.arc (0.0, 0.0, rx, 0.0, 2.0 * Math.PI)
        ctx.fill ()
        ctx.stroke ()
        ctx.strokeStyle <- U3.Case1 "rgba(98,210,239,0.32)"
        ctx.beginPath ()
        ctx.arc (0.0, 0.0, rx * 0.5, 0.0, 2.0 * Math.PI)
        ctx.moveTo (-rx,0.0); ctx.lineTo (rx,0.0)
        ctx.moveTo (-50.0,-78.0); ctx.lineTo (0.0,0.0); ctx.lineTo (50.0,-78.0)
        ctx.stroke ()
        ctx.restore ()
        let contact position (color: string) size selected =
            let local = Quat.rotateVec3 frame (position - w.Position)
            let struct (x, foot, tip) = HudLayout.radarOffset range rx ry local
            ctx.strokeStyle <- U3.Case1 color
            ctx.fillStyle <- U3.Case1 color
            ctx.beginPath ()
            ctx.moveTo (x,foot); ctx.lineTo (x,tip)
            ctx.stroke ()
            ctx.fillRect (x-size, tip-size, size*2.0, size*2.0)
            if selected then
                ctx.beginPath ()
                ctx.arc (x,tip,6.0,0.0,Math.PI*2.0)
                ctx.stroke ()
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && (i = s.TargetIdx || Vec3.distanceSq e.Position w.Position <= range * range) then
                contact e.Position (if i = s.PursuerIdx then "#ffae58" else "#ff5367") (if armored e then 3.2 else 1.9) (i = s.TargetIdx)
        if claire.Alive then
            contact claire.Position "#ffe39d" 2.8 false
            let role =
                if claire.Hull < 0.2 * claire.MaxHull then "OHNE SCHUB"
                elif claire.Hull < 0.5 * claire.MaxHull then "RÜCKZUG"
                elif s.PursuerIdx >= 0 then "VERFOLGT"
                elif s.CoverTarget >= 0 then "ABFANGKURS"
                else "FLÜGEL"
            ctx.fillText (sprintf "B-2  ·  %s  ·  %.0f m" role (Vec3.distance claire.Position w.Position),0.0,51.0)
        ctx.fillStyle <- U3.Case1 "#8df2ff"
        ctx.beginPath ()
        ctx.moveTo (0.0,-5.0); ctx.lineTo (3.5,3.0); ctx.lineTo (-3.5,3.0)
        ctx.fill ()
        ctx.restore ()

    let render
        (renderer: Renderer)
        (camera: Camera)
        (sky: SkyBackdrop)
        (hud: Hud)
        (batches: Batches)
        (asteroids: InstanceBatch[])
        (exhaust: InstanceBatch)
        (halo: InstanceBatch)
        (laser: InstanceBatch)
        (beams: InstanceBatch)
        (rings: InstanceBatch)
        (glow: InstanceBatch)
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
        if inGuetsel then
            Lights.setSun renderer.Lights 0.62 0.48 -0.45 0.72 0.78 0.88
            Lights.setAmbient renderer.Lights 0.08 0.10 0.14
            SkyLight.apply renderer.Lights 0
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
            if not (s.Phase = Battle && camera.Mode = Cockpit) then
                let tint = 1.0 + w.HitFlash * 0.45
                InstanceBatch.push batches.Wraith w.Position w.Rotation Vec3.one tint tint tint (w.HitFlash * 0.25)
                let pLen = (5.2 + w.Boost * 10.5) * flicker
                for nz, rad in StealthWingMeshes.wraithDrives do
                    pushDrivePlume exhaust halo camera.Rotation w.Position w.Rotation nz pLen (rad * 0.95) 0.18 0.88 1.0
            Lights.addPoint renderer.Lights w.Position.X w.Position.Y w.Position.Z 48.0 0.16 0.85 1.0 1.4

            // Ferne Spectre-Silhouette (Opening)
            if s.Phase = Opening && s.SpectreAlpha > 0.02 then
                let a = s.SpectreAlpha
                InstanceBatch.push batches.Spectre s.SpectrePos (Quat.fromAxisAngle Vec3.unitY -0.6) Vec3.one a a a (a * 0.25)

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
                    for nz, rad in drives do
                        pushDrivePlume exhaust halo camera.Rotation e.Position e.Rotation nz (rad * 3.6 * flicker) (rad * 0.9) 1.0 0.24 0.30

            if s.Phase = Battle && w.Arc.SinceShot < 0.22 then
                let muzzle = w.Position + Quat.rotateVec3 w.Rotation (v 0.0 0.0 -8.0)
                ArcVisuals.push beams glow renderer.Lights camera.Rotation w.Arc muzzle (fun i -> s.Enemies.[i].Position)

            if s.Phase = Battle && s.Support.InFlight >= 0 then
                let torp = s.Support
                pushBoltMesh laser glow camera.Rotation torp.Position torp.Velocity 19.0 1.1 1.0 0.60 0.12
                Lights.addPoint renderer.Lights torp.Position.X torp.Position.Y torp.Position.Z 24.0 1.0 0.50 0.12 2.5

            // FTA-Punktabwehr: kurzer Bernsteinstrahl von der Besatzung zum abgefangenen Bolzen.
            if s.Phase = Battle && s.CoverFlash > 0.0 then
                let axis = s.CoverImpact - s.CoverOrigin
                let fade = s.CoverFlash / 0.16
                InstanceBatch.push beams s.CoverOrigin (Quat.lookRotation axis Vec3.up) (Vec3(0.32, 0.32, Vec3.length axis)) (2.4 * fade) (1.3 * fade) (0.25 * fade) 1.0
                InstanceBatch.push glow s.CoverImpact camera.Rotation (Vec3.one * 4.0) (2.2 * fade) (1.25 * fade) (0.3 * fade) 1.0

            // Bolzen
            for b in s.Bolts do
                if b.Alive then
                    match b.Team with
                    | 0 -> pushBoltMesh laser glow camera.Rotation b.Position b.Velocity 10.5 0.42 0.16 0.94 1.0
                    | 1 -> pushBoltMesh laser glow camera.Rotation b.Position b.Velocity 9.0 0.34 1.0 0.72 0.28
                    | _ -> pushBoltMesh laser glow camera.Rotation b.Position b.Velocity 11.0 0.42 1.0 0.22 0.32
        else
            // Außenrand Gütsel (Phase 4 & 5)
            if s.Phase = GuetselEject && not s.WraithImploded then
                InstanceBatch.push batches.Wraith s.Wraith.Position s.Wraith.Rotation Vec3.one 1.0 1.0 1.0 (if s.PhaseTime > ejectAt then 0.65 else 0.15)
                Lights.addPoint renderer.Lights s.Wraith.Position.X s.Wraith.Position.Y s.Wraith.Position.Z 55.0 0.18 0.90 1.0 2.0
            if s.Phase = SalvagePickup || s.EjectEmitted then
                InstanceBatch.push batches.Capsule s.CapsulePos s.CapsuleRot Vec3.one 1.0 1.0 1.0 0.0
                let strobeOn =
                    if s.Phase = SalvagePickup then not s.TugClampEmitted && beaconActive s.BeaconTimer
                    else beaconActive s.PhaseTime
                if strobeOn then
                    let sp = s.CapsulePos + Quat.rotateVec3 s.CapsuleRot (v 0.0 1.38 0.18)
                    InstanceBatch.push halo sp camera.Rotation (Vec3.one * 3.4) 1.25 0.12 0.08 1.0
                    Lights.addPoint renderer.Lights sp.X sp.Y sp.Z 32.0 1.0 0.14 0.10 1.8
            if s.Phase = SalvagePickup then
                InstanceBatch.push batches.Tug s.TugPos s.TugRot Vec3.one 1.0 1.0 1.0 0.0
                for nz, rad in CivilTrafficMeshes.tugDrives do
                    pushDrivePlume exhaust halo camera.Rotation s.TugPos s.TugRot nz (rad * 2.8 * flicker) (rad * 0.85) 0.28 0.78 1.0
                // Warme gelbe Natrium-Scheinwerfer des Rand-Schürfers „Kalte Ader“
                for sx in [ -4.25; 4.25 ] do
                    let lampPos = s.TugPos + Quat.rotateVec3 s.TugRot (v sx 2.42 -6.2)
                    InstanceBatch.push halo lampPos camera.Rotation (Vec3.one * 4.8) 1.0 0.72 0.24 1.0
                    // Im Eisstaub streut das Licht zwischen den Lampen und der Kapsel.
                    let samples = max 6 (int (Vec3.distance lampPos s.CapsulePos * 0.8))
                    for j in 1 .. samples do
                        let u = float j / float samples
                        let p = Vec3.lerp lampPos s.CapsulePos u
                        let power = 0.008 * (1.0 - 0.85 * u)
                        InstanceBatch.push halo p camera.Rotation (Vec3.one * (3.8 + u * 5.0)) power (power * 0.64) (power * 0.18) 1.0
                Lights.addPoint renderer.Lights (s.CapsulePos.X) (s.CapsulePos.Y + 4.0) (s.CapsulePos.Z - 10.0) 85.0 1.0 0.72 0.28 2.6

        // Explosionen & Cyan-Phasenringe
        for bl in s.Blasts do
            let u = clamp 0.0 1.0 (bl.Age / bl.Duration)
            let fade = 1.0 - u
            let size = bl.MaxScale * (0.2 + u * 0.8)
            let r, g, b =
                if bl.Kind = 1 then 0.16, 0.92, 1.0
                elif bl.Kind = 2 then 0.35, 0.78, 1.0
                else 1.0, 0.58, 0.20
            if rings.Count < rings.Capacity then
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
                let rockOffsets =
                    [| v -58.0 12.0 34.0, 14.0
                       v 64.0 -18.0 42.0, 18.0
                       v -82.0 -26.0 -68.0, 22.0
                       v 92.0 32.0 -88.0, 26.0
                       v 18.0 54.0 -132.0, 32.0
                       v -48.0 -48.0 110.0, 24.0
                       v 140.0 -22.0 -20.0, 28.0
                       v -150.0 28.0 -18.0, 30.0 |]
                for i in 0 .. rockOffsets.Length - 1 do
                    let pos, rad = rockOffsets.[i]
                    let batch = asteroids.[i % asteroids.Length]
                    InstanceBatch.push batch pos (Quat.fromAxisAngle (Vec3.normalize (v 0.4 0.8 0.3)) (float i * 0.9)) (Vec3.one * rad) 0.48 0.50 0.55 0.0
                    Renderer.draw renderer batch

        Renderer.draw renderer batches.Wraith
        Renderer.draw renderer batches.Spectre
        Renderer.draw renderer batches.Capsule
        Renderer.draw renderer batches.Tug
        for b in batches.Allies do Renderer.draw renderer b
        for b in batches.Enemies do Renderer.draw renderer b

        Renderer.draw renderer exhaust
        Renderer.draw renderer halo
        Renderer.draw renderer laser
        if beams.Count > 0 then Renderer.draw renderer beams
        Renderer.draw renderer rings
        Renderer.draw renderer glow
        GpuParticles.draw renderer gpuParticles camera.View camera.Fov 0.0 0.0 0.0
        Renderer.setEffects renderer s.Wraith.Boost s.Wraith.DamageFlash
        Renderer.endFrame renderer
        Hud.clear hud

        // 2D-Zielmarken, Vorhaltepunkt, Randpfeile & Trefferfeedback direkt auf dem HUD-Canvas
        if s.Phase = Battle && hud.Width > 0.0 && hud.Height > 0.0 then
            let ctx = hud.Ctx
            let m = renderer.ViewProj.Data
            let hw = hud.Width * 0.5
            let hh = hud.Height * 0.5
            let projectPoint (p: Vec3) =
                let cx = float m.[0] * p.X + float m.[4] * p.Y + float m.[8] * p.Z + float m.[12]
                let cy = float m.[1] * p.X + float m.[5] * p.Y + float m.[9] * p.Z + float m.[13]
                let cw = float m.[3] * p.X + float m.[7] * p.Y + float m.[11] * p.Z + float m.[15]
                if cw > 1e-3 then
                    let sx = (cx / cw * 0.5 + 0.5) * hud.Width
                    let sy = (0.5 - cy / cw * 0.5) * hud.Height
                    let inside = sx >= 16.0 && sx <= hud.Width - 16.0 && sy >= 16.0 && sy <= hud.Height - 16.0
                    struct (sx, sy, true, inside, cx, cy)
                else
                    struct (0.0, 0.0, false, false, cx, cy)

            ctx.save ()
            ctx.font <- "600 10px Consolas, ui-monospace, monospace"
            ctx.textAlign <- "center"
            if hud.Width >= 720.0 && hud.Height >= 510.0 then drawWingRadar s ctx hud.Height

            let w = s.Wraith
            let origin = laserOrigin w
            // Schussachse statt Bildschirmmitte: Die Kamera darf in Kurven nachlaufen.
            let struct (ax, ay, front, inside, _, _) = projectPoint (origin + Quat.forward w.Rotation * 240.0)
            let reticleX, reticleY = if front && inside then ax, ay else hw, hh
            let struct (assistIdx, assistPoint, strength) =
                if w.Arc.Selected then struct (-1, Vec3.zero, 0.0) else laserAssist s

            // Dezente Bernsteinfarb-Marken für die großen FTA-Schiffe
            for ally in s.Allies do
                if ally.Alive && (ally.Kind = AllyKind.AllyOsmium || ally.Kind = AllyKind.AllyWolfram || ally.Kind = AllyKind.AllyIridium) then
                    let struct (sx, sy, inFront, inside, _, _) = projectPoint ally.Position
                    if inFront && inside then
                        ctx.strokeStyle <- U3.Case1 "rgba(244, 190, 107, 0.65)"
                        ctx.lineWidth <- 1.1
                        ctx.beginPath ()
                        ctx.moveTo (sx, sy - 6.0)
                        ctx.lineTo (sx + 6.0, sy)
                        ctx.lineTo (sx, sy + 6.0)
                        ctx.lineTo (sx - 6.0, sy)
                        ctx.closePath ()
                        ctx.stroke ()
                        ctx.fillStyle <- U3.Case1 "rgba(244, 190, 107, 0.85)"
                        ctx.fillText (ally.Callsign.ToUpperInvariant(), sx, sy - 10.0)

            let claire = s.Allies.[int AllyKind.AllyBeryllium]
            if claire.Alive then
                let struct (x, y, front, inside, _, _) = projectPoint claire.Position
                if front && inside then
                    let color = if claire.Hull < claire.MaxHull then "#ffae6e" else "#ffe3a3"
                    ctx.strokeStyle <- U3.Case1 color
                    ctx.fillStyle <- U3.Case1 color
                    ctx.lineWidth <- 1.5
                    ctx.beginPath ()
                    ctx.moveTo (x - 9.0, y - 10.0)
                    ctx.lineTo (x, y - 15.0)
                    ctx.lineTo (x + 9.0, y - 10.0)
                    ctx.stroke ()
                    ctx.fillText ("CLAIRE  /  B-2", clamp 50.0 (hud.Width - 50.0) x, max 14.0 (y - 21.0))

            // Gegner-Marken + Vorhaltepunkt & Randpfeil für das erfasste Ziel
            for i in 0 .. s.Enemies.Count - 1 do
                let e = s.Enemies.[i]
                if e.Alive then
                    let isTarget = i = s.TargetIdx
                    let struct (sx, sy, inFront, inside, cx, cy) = projectPoint e.Position
                    if inFront && inside then
                        if i = s.PursuerIdx then
                            ctx.fillStyle <- U3.Case1 "#ffd68d"
                            ctx.fillText ("VERFOLGER", sx, sy - 23.0)
                        if isTarget then
                            let sz = if e.IsCapital then 22.0 else 15.0
                            let br = 6.0
                            ctx.strokeStyle <- U3.Case1 "rgba(255, 76, 94, 0.95)"
                            ctx.lineWidth <- 1.8
                            ctx.beginPath ()
                            // Vier Ecken
                            ctx.moveTo (sx - sz, sy - sz + br); ctx.lineTo (sx - sz, sy - sz); ctx.lineTo (sx - sz + br, sy - sz)
                            ctx.moveTo (sx + sz - br, sy - sz); ctx.lineTo (sx + sz, sy - sz); ctx.lineTo (sx + sz, sy - sz + br)
                            ctx.moveTo (sx - sz, sy + sz - br); ctx.lineTo (sx - sz, sy + sz); ctx.lineTo (sx - sz + br, sy + sz)
                            ctx.moveTo (sx + sz - br, sy + sz); ctx.lineTo (sx + sz, sy + sz); ctx.lineTo (sx + sz, sy + sz - br)
                            ctx.stroke ()
                            let dist = Vec3.distance s.Wraith.Position e.Position
                            ctx.fillStyle <- U3.Case1 "#ff9aa3"
                            let labelY = sy + sz + 12.0
                            let nearSight = abs (sx - reticleX) < 100.0 && labelY > reticleY - 26.0 && labelY < reticleY + 47.0
                            let y = if nearSight then sy - sz - (if i = s.PursuerIdx then 22.0 else 11.0) else labelY
                            ctx.fillText (sprintf "%.0f m" dist, sx, y)

                            let lead =
                                if armored e then ValueNone
                                elif not w.Arc.Selected then laserLead origin e
                                elif dist <= ArcLance.range then ValueSome e.Position
                                else ValueNone
                            match lead with
                            | ValueNone -> ()
                            | ValueSome point ->
                                let struct (lx, ly, lFront, lInside, _, _) = projectPoint point
                                if lFront && lInside then
                                    ctx.strokeStyle <- U3.Case1 "rgba(56, 232, 255, 0.45)"
                                    ctx.lineWidth <- 1.0
                                    ctx.beginPath ()
                                    ctx.moveTo (sx, sy)
                                    ctx.lineTo (lx, ly)
                                    ctx.stroke ()
                                    ctx.strokeStyle <- U3.Case1 "rgba(56, 232, 255, 0.95)"
                                    ctx.lineWidth <- 1.5
                                    ctx.beginPath ()
                                    ctx.arc (lx, ly, 7.0, 0.0, 6.283185)
                                    ctx.stroke ()
                        else
                            ctx.strokeStyle <- U3.Case1 "rgba(255, 86, 104, 0.58)"
                            ctx.lineWidth <- 1.1
                            ctx.beginPath ()
                            ctx.moveTo (sx, sy - 5.0)
                            ctx.lineTo (sx + 5.0, sy)
                            ctx.lineTo (sx, sy + 5.0)
                            ctx.lineTo (sx - 5.0, sy)
                            ctx.closePath ()
                            ctx.stroke ()
                    elif isTarget then
                        // Richtungs-Pfeil am elliptischen Bildrand
                        // Clip-Koordinaten vor der Division durch w bleiben
                        // auch bei einem Ziel hinter der Kamera seitenrichtig.
                        let dx = cx * hud.Width / hud.Height
                        let dy = -cy
                        let len = sqrt (dx * dx + dy * dy)
                        let nx, ny = if len > 1e-4 then dx / len, dy / len else 0.0, -1.0
                        let ex = hw + nx * (hw - 42.0)
                        let ey = hh + ny * (hh - 48.0)
                        ctx.fillStyle <- U3.Case1 "#ff4c5e"
                        ctx.beginPath ()
                        ctx.moveTo (ex + nx * 12.0, ey + ny * 12.0)
                        ctx.lineTo (ex - nx * 6.0 - ny * 7.0, ey - ny * 6.0 + nx * 7.0)
                        ctx.lineTo (ex - nx * 6.0 + ny * 7.0, ey - ny * 6.0 - nx * 7.0)
                        ctx.closePath ()
                        ctx.fill ()

            let x, y = reticleX, reticleY
            ctx.strokeStyle <- U3.Case1 (if assistIdx >= 0 then "#adffff" else "rgba(56, 232, 255, 0.78)")
            ctx.lineWidth <- 1.4
            ctx.beginPath ()
            ctx.arc (x, y, 13.0, 0.0, 2.0 * Math.PI)
            ctx.stroke ()
            if s.Support.LockTime > 0.0 then
                let start = -Math.PI * 0.5
                ctx.strokeStyle <- U3.Case1 "#ffcc7c"
                ctx.lineWidth <- 2.5
                ctx.beginPath ()
                ctx.arc (x,y,22.0,start,start + Math.PI * 2.0 * s.Support.LockTime / lockDuration)
                ctx.stroke ()
                ctx.lineWidth <- 1.4
            ctx.beginPath ()
            ctx.moveTo (x - 19.0, y); ctx.lineTo (x - 8.0, y)
            ctx.moveTo (x + 19.0, y); ctx.lineTo (x + 8.0, y)
            ctx.moveTo (x, y - 19.0); ctx.lineTo (x, y - 8.0)
            ctx.moveTo (x, y + 19.0); ctx.lineTo (x, y + 8.0)
            ctx.stroke ()
            if assistIdx >= 0 then
                let struct (lx, ly, visible, onScreen, _, _) = projectPoint assistPoint
                if visible && onScreen then
                    ctx.fillStyle <- U3.Case1 "#7fffff"
                    ctx.beginPath ()
                    ctx.arc (lx, ly, 1.5 + 2.0 * strength, 0.0, 2.0 * Math.PI)
                    ctx.fill ()

            if s.HitMarkerTimer > 0.0 then
                let a = min 1.0 (s.HitMarkerTimer / 0.16)
                ctx.strokeStyle <- U3.Case1 (sprintf "rgba(56, 232, 255, %.2f)" a)
                ctx.lineWidth <- 2.0
                ctx.beginPath ()
                ctx.moveTo (x - 9.0, y - 9.0); ctx.lineTo (x - 3.5, y - 3.5)
                ctx.moveTo (x + 9.0, y - 9.0); ctx.lineTo (x + 3.5, y - 3.5)
                ctx.moveTo (x - 9.0, y + 9.0); ctx.lineTo (x - 3.5, y + 3.5)
                ctx.moveTo (x + 9.0, y + 9.0); ctx.lineTo (x + 3.5, y + 3.5)
                ctx.stroke ()
            if s.KillFlashTimer > 0.0 then
                let a = min 1.0 (s.KillFlashTimer / 0.5)
                ctx.fillStyle <- U3.Case1 (sprintf "rgba(56, 232, 255, %.2f)" a)
                ctx.fillText ("ABSCHUSS", x, y - 26.0)

            // Tempo & Schub knapp unter dem Fadenkreuz
            let spd = Vec3.length s.Wraith.Velocity
            ctx.fillStyle <- U3.Case1 "rgba(182, 236, 246, 0.85)"
            ctx.fillText (sprintf "%.0f m/s · SCHUB %.0f %%" spd (w.Throttle * 100.0), x, y + 32.0)
            ctx.restore ()

    // ---------------------------------------------------------------------------------
    //  Browser-Adapter: Audio (Sound.fs + leichte WebAudio-Signale + opt. TTS-WAV)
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
        const loadVoice = (id) => {
            if (voices.has(id)) return voices.get(id);
            const c = ensure();
            if (!c) return Promise.resolve(null);
            const decode = async ext => {
                const r = await fetch("/assets/sfx/" + id + ext);
                if (!r.ok) throw Error("voice " + id);
                return c.decodeAudioData(await r.arrayBuffer());
            };
            const task = decode(".mp3").catch(() => decode(".wav")).catch(() => null);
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
            capsuleEject: "/assets/sfx/prolog_sfx_capsule_eject.mp3",
            wraithImplode: "/assets/sfx/prolog_sfx_wraith_implode.mp3",
            beaconPulse: "/assets/sfx/prolog_sfx_beacon_pulse.mp3",
            tugClamp: "/assets/sfx/prolog_sfx_tug_clamp.mp3"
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
                const v = getVol("sfx") * 0.13;
                if (v <= 0.001) return;
                tone(1900, 0.10, "sawtooth", v * 0.48, 0, 95);
                tone(210, 0.22, "triangle", v, 0, 45);
                for (let i = 1; i < targets; i++)
                    tone(2150 + 300 * i, 0.06, "square", v * 0.18, i * 0.035, 320);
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
            tryVoice(clipId, pan, clean, faction) {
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
                    if (clean) {
                        const hp = c.createBiquadFilter(); hp.type = "highpass"; hp.frequency.value = faction === 0 ? 120 : 165;
                        src.connect(hp); hp.connect(g); g.connect(p); p.connect(output);
                    } else {
                        const hp = c.createBiquadFilter(); hp.type = "highpass"; hp.frequency.value = 320;
                        const lp = c.createBiquadFilter(); lp.type = "lowpass"; lp.frequency.value = 3100;
                        const sh = c.createWaveShaper(); sh.curve = warmCurve;
                        src.connect(hp); hp.connect(lp); lp.connect(sh); sh.connect(g); g.connect(p); p.connect(output);
                        playStaticBed(c, dec.duration, v * (faction === 1 ? 0.045 : 0.028), p.pan.value);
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
            if s.Phase = Opening && not sound.Muted then api?warm(scriptLines.[0].Id)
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
                | CapsuleEject -> if not sound.Muted then api?capsuleEject()
                | WraithImplode -> if not sound.Muted then api?wraithImplode()
                | BeaconDoublePulse -> if not sound.Muted then api?beaconPulse()
                | TugClamp -> if not sound.Muted then api?tugClamp()
                | RadioCue line ->
                    if not sound.Muted then
                        api?tryVoice(line.Id, line.Pan, line.Clean, line.Faction)
                        let i = Array.findIndex (fun (def: RadioCueDef) -> def.Id = line.Id) scriptLines
                        if i + 1 < scriptLines.Length then api?warm(scriptLines.[i+1].Id)
                        if s.RadioQueue.Count > 0 then api?warm(s.RadioQueue.[0].Id)
                        if s.Phase = Battle then api?warm("prolog_20_wraith_schleier")
            let mix = musicMix s
            api?updateMusic(mix.Calm, mix.Combat, mix.Aether, mix.CombatRate, mix.FilterHz, sound.Muted)
        s.AudioCues.Clear()

    // Optionaler Video-Loader: Multi-Turn-Extension (Reel B) enthält den nahtlosen 16-s-Master.
    // Fehlt ein Reel, läuft die In-Engine-Cutscene.
    [<Emit("""(() => {
        if (typeof window === "undefined") return;
        const video = document.getElementById("prologue-video");
        if (!video) return;
        const state = window.__space2601PrologVideo || (window.__space2601PrologVideo = { key: "", time: 0 });
        const key = $0;
        // The second half of the 16 s master resumes after the in-engine seal.
        state.time = $1 + (key === "eject" ? 8 : 0);
        if (state.key === key) {
            if (key && !video.hidden && !video.seeking && Math.abs(video.currentTime - state.time) > 0.35)
                video.currentTime = state.time;
            return;
        }
        state.key = key;
        video.pause();
        video.hidden = true;
        video.onended = video.onerror = video.onloadedmetadata = video.onplaying = null;
        if (!key) return;
        const groups = {
            opening: ["01b-hinterhalt"],
            jump: ["02a-notsprung", "02b-spurenvernichtung"],
            eject: ["02b-spurenvernichtung"],
            salvage: ["03b-zange"]
        };
        const play = index => {
            if (state.key !== key || index >= groups[key].length) return;
            video.onerror = () => { video.hidden = true; play(index + 1); };
            video.onended = () => { video.hidden = true; };
            video.onloadedmetadata = () => {
                if (state.key !== key || state.time >= video.duration) return;
                video.currentTime = state.time;
                video.play().catch(() => { if (state.key === key) video.hidden = true; });
            };
            video.onplaying = () => { if (state.key === key) video.hidden = false; };
            video.muted = true;
            video.src = "/assets/intro/prolog-" + groups[key][index] + ".mp4";
        };
        play(0);
    })()""")>]
    let private syncOptionalVideo (_group: string) (_elapsed: float) : unit = jsNative

    let hideUi () =
        let api = prologAudio ()
        if not (isNull api) then
            api?silence(true)
            api?stopVoice()
            api?stopMusic()
        syncOptionalVideo "" 0.0
        let el = document.getElementById "prologue-overlay"
        if not (isNull el) then el.hidden <- true

    let supportHint (s: PrologueState) =
        let pod = s.Support
        if pod.InFlight >= 0 then
            let range = Vec3.distance pod.Position s.Enemies.[pod.InFlight].Position
            sprintf "NIOB-4 · Torpedo im Anflug\n%.0f m bis zum Ziel" range
        elif s.TargetIdx < 0 || s.TargetIdx >= s.Enemies.Count then ""
        else
            let e = s.Enemies.[s.TargetIdx]
            if not e.Alive || not (armored e) then ""
            elif not s.Allies.[int AllyKind.AllyNiob].Alive then "GEPANZERT · Niob ausgefallen"
            elif pod.Remaining = 0 then "GEPANZERT · Keine Torpedos"
            else
                let order =
                    if Vec3.distance s.Wraith.Position e.Position > lockRange then "Bis auf 1.200 m annähern"
                    elif not (onAxis s.Wraith e lockCone) then "Ziel ins Visier nehmen"
                    elif pod.LockTime >= lockDuration then "J · Torpedo anfordern"
                    elif pod.LockTime <= 0.0 then "Sichtlinie blockiert"
                    else sprintf "Ziel halten · %.0f %%" (100.0 * pod.LockTime / lockDuration)
                sprintf "NIOB-4 · Torpedos %d\n%s" pod.Remaining order

    let syncUi (s: PrologueState) =
        let root = document.getElementById "prologue-overlay"
        if not (isNull root) then
            root.hidden <- s.Phase = Done
            let credits = s.Phase = SalvagePickup && s.PhaseTime >= titleAt
            root.classList.toggle ("credits", credits) |> ignore
            let title = document.getElementById "prologue-title"
            title.hidden <- not credits
            if credits then
                let t = s.PhaseTime - titleAt
                let opacity = clamp 0.0 1.0 (min (t / 2.0) ((5.0 - t) / 1.2))
                title.setAttribute ("style", sprintf "opacity:%.3f" opacity)
            let phaseText =
                match s.Phase with
                | Opening -> "SEKTOR: [KEIN REGISTER] · AUFKLÄRUNG"
                | Battle -> sprintf "SEKTOR: [KEIN REGISTER] · WELLE %d · ABSCHÜSSE %d" s.Wave s.Kills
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
                    let setWidth id pct =
                        let el = document.getElementById id
                        if not (isNull el) then el.setAttribute ("style", sprintf "width:%.1f%%" (clamp 0.0 100.0 pct))
                    setWidth "prologue-shield-bar" (w.Shield / w.MaxShield * 100.0)
                    setWidth "prologue-hull-bar" (w.Hull / w.MaxHull * 100.0)
                    setWidth "prologue-boost-bar" (w.BoostReserve * 100.0)
                    let weapon = document.getElementById "prologue-weapon"
                    if not (isNull weapon) then
                        let arc = w.Arc
                        let target = s.TargetIdx
                        let active = target >= 0 && target < s.Enemies.Count && s.Enemies.[target].Alive
                        let plating = active && armored s.Enemies.[target]
                        let status =
                            if plating then "Gepanzert · Nur Torpedos"
                            elif not arc.Selected then "Wechsel zur Kettenblitz-Lanze"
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
                        weapon.classList.toggle ("low", arc.Energy < 3.0 * ArcLance.cost) |> ignore
                        setWidth "prologue-arc-bar" (arc.Energy / ArcLance.capacity * 100.0)
                        let chain = document.getElementById "prologue-chain"
                        chain.hidden <- arc.SinceShot >= 1.0
                        if not chain.hidden then
                            chain.textContent <- "◆" + String.replicate (arc.Hits.Count - 1) " ─ ◆"
                    let wing = document.getElementById "prologue-wing"
                    let hint =
                        if s.OfferPursuer then "CLAIRE DECKEN · T FÜR VERFOLGER"
                        elif s.PursuerIdx >= 0 then "CLAIRE DECKEN · VERFOLGER AUSSCHALTEN"
                        elif s.MarkTimer > 0.0 then "AETHER-FEUERLEITUNG · SONDERPOSTEN: SCHWARZER JÄGER"
                        elif s.ReliefTimer > 0.0 then "OSMIUM ENTLASTET · SCHWERES SCHIFF AUSGESCHALTET"
                        elif s.ClaireCovered && s.BattleTime < 74.0 then "BERYLLIUM-2 · HECK FREI"
                        elif s.Returning then "RÜCKKURS ZUM VERBAND"
                        else ""
                    wing.hidden <- (hint = "")
                    wing.textContent <- hint
                    let flagship = s.Allies.[int AllyKind.AllyOsmium]
                    setWidth "prologue-osmium-bar" (100.0 * flagship.Hull / flagship.MaxHull)
                    let tgtEl = document.getElementById "prologue-target"
                    if not (isNull tgtEl) then
                        if s.TargetIdx >= 0 && s.TargetIdx < s.Enemies.Count && s.Enemies.[s.TargetIdx].Alive then
                            let e = s.Enemies.[s.TargetIdx]
                            let d = Vec3.distance w.Position e.Position
                            tgtEl.textContent <- sprintf "%s · %.0f m · %.0f %%" e.Name d (max 0.0 (e.Hull / e.MaxHull * 100.0))
                        else
                            tgtEl.textContent <- "KEIN ZIEL"
                    let warnEl = document.getElementById "prologue-multilock"
                    if not (isNull warnEl) then warnEl.hidden <- not s.MultiLock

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
                veilEl.setAttribute ("style", sprintf "background:rgba(%s,%.3f)" col s.VeilAlpha)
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

            // Optionales Video-Sync
            match s.Phase with
            | Opening -> syncOptionalVideo "opening" s.PhaseTime
            | EmergencyJump when s.PhaseTime >= EmergencyJumpDuration - 8.0 ->
                syncOptionalVideo "jump" (s.PhaseTime - EmergencyJumpDuration + 8.0)
            | GuetselEject when s.PhaseTime >= GuetselEjectDuration - 8.0 ->
                syncOptionalVideo "eject" (s.PhaseTime - GuetselEjectDuration + 8.0)
            | SalvagePickup when s.PhaseTime >= clampAt - 12.5 && s.PhaseTime < clampAt + 3.5 ->
                syncOptionalVideo "salvage" (s.PhaseTime - clampAt + 12.5)
            | _ -> syncOptionalVideo "" 0.0
