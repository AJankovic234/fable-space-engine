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

[<RequireQualifiedAccess>]
module Prologue =
    type Batches = PrologueModels.Batches

    [<Literal>]
    let OpeningDuration = PrologueSimulation.OpeningDuration
    [<Literal>]
    let BeaconPeriod = PrologueSimulation.BeaconPeriod
    [<Literal>]
    let CruiseSpeed = PrologueSimulation.CruiseSpeed
    [<Literal>]
    let BoostSpeed = PrologueSimulation.BoostSpeed
    [<Literal>]
    let MaxBolts = PrologueSimulation.MaxBolts
    let OpeningPing = PrologueSimulation.OpeningPing
    let OpeningAmbush = PrologueSimulation.OpeningAmbush
    let OpeningImpact = PrologueSimulation.OpeningImpact
    let OpeningLaunch = PrologueSimulation.OpeningLaunch
    let emptyInput = PrologueSimulation.emptyInput
    let scriptLines = PrologueSimulation.scriptLines
    let squadLines = PrologueWing.squadLines
    let onAir s = PrologueWing.onAir s
    let awaitingVoice _id = PrologueSimulation.awaitingVoice _id
    let FinalSequenceDuration = PrologueSimulation.FinalSequenceDuration
    let EmergencyJumpDuration = PrologueSimulation.EmergencyJumpDuration
    let GuetselEjectDuration = PrologueSimulation.GuetselEjectDuration
    let SalvagePickupDuration = PrologueSimulation.SalvagePickupDuration
    let jumpSilence s = PrologueSimulation.jumpSilence s
    let beaconActive t = PrologueSimulation.beaconActive t
    let musicMix s = PrologueSimulation.musicMix s
    let insideHull h pos rot point r = PrologueSimulation.insideHull h pos rot point r
    let hullContact h pos rot point r = PrologueSimulation.hullContact h pos rot point r
    let allyHull kind = PrologueSimulation.allyHull kind
    [<Literal>]
    let SecondLine = PrologueSimulation.SecondLine
    [<Literal>]
    let GunLine = PrologueSimulation.GunLine
    [<Literal>]
    let CapitalLine = PrologueSimulation.CapitalLine
    let BeatFlank = PrologueSimulation.BeatFlank
    let BeatDive = PrologueSimulation.BeatDive
    let BeatSalvo = PrologueSimulation.BeatSalvo
    let BeatTankHit = PrologueSimulation.BeatTankHit
    let BeatTurnAway = PrologueSimulation.BeatTurnAway
    let BeatTugDown = PrologueSimulation.BeatTugDown
    let BeatClaireHit = PrologueSimulation.BeatClaireHit
    let BeatBowCut = PrologueSimulation.BeatBowCut
    let BeatClaireTrapped = PrologueSimulation.BeatClaireTrapped
    let formationOffset kind slot = PrologueSimulation.formationOffset kind slot
    let create () = PrologueSimulation.create ()
    let isDone s = PrologueSimulation.isDone s
    let skip s = PrologueSimulation.skip s
    let intervene s = PrologueSimulation.intervene s
    let skipOpening s = PrologueSimulation.skipOpening s
    let triggerEmergencyTest s = PrologueSimulation.triggerEmergencyTest s
    let incomingFire s = PrologueSimulation.incomingFire s
    let armored e = PrologueSimulation.armored e
    let flagshipStrain s = PrologueSimulation.flagshipStrain s
    let tally s = PrologueSimulation.tally s
    let flightLog s = PrologueSimulation.flightLog s
    let enemyObjective s e = PrologueSimulation.enemyObjective s e
    let pickAttacker s = PrologueSimulation.pickAttacker s
    let wraithReveal s = PrologueSimulation.wraithReveal s
    let step s ctrl dt = PrologueSimulation.step s ctrl dt
    let captureInput s input = PrologueSimulation.captureInput s input
    let stepControlled s input cam dt = PrologueSimulation.stepControlled s input cam dt
    let updateCameraWithLook s cam dt lookBack lookX lookY = PrologueCamera.updateCameraWithLook s cam dt lookBack lookX lookY
    let updateCamera s cam dt = PrologueCamera.updateCamera s cam dt
    let obsidianCapsuleMesh () = PrologueModels.obsidianCapsuleMesh ()
    let createBatches renderer = PrologueModels.createBatches renderer
    let render renderer camera sky hud input batches asteroids exhaust halo laser beams rings glow plates streaks dust gpuParticles s = PrologueRender.render renderer camera sky hud input batches asteroids exhaust halo laser beams rings glow plates streaks dust gpuParticles s
    let playAudioCues s sound = PrologueAudio.playAudioCues s sound
    let filmCue s = PrologueUi.filmCue s
    let hideUi () = PrologueUi.hideUi ()
    let supportHint s = PrologueUi.supportHint s
    let syncUi s input = PrologueUi.syncUi s input
