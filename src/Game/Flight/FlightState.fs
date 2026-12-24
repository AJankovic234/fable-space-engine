module SpaceEngine.FlightState

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState

// -------------------------------------------------------------------------------------
//  Spielablauf
// -------------------------------------------------------------------------------------

let internal clearArchiveScan (scene: Scene) =
    scene.ArchiveScan <- None
    Hud.hideRecovery ()
    Sound.receiver scene.Sound -1.0

let internal setState (scene: Scene) (state: GameState) =
    scene.State <- state
    if state <> Playing && state <> Paused then scene.Camera.OpticsActive <- false
    Hud.showSchool (if state = Playing then scene.School.Step else FlightSchool.Off)
    scene.StateTime <- 0.0
    if state = Paused || state = Menu || state = GameOver || state = PlayingPrologue then Sound.clearRadio scene.Sound
    if state <> Playing then clearArchiveScan scene
    if state <> PlayingPrologue then
        Prologue.hideUi ()
        // Der Prolog dimmt Himmel und Himmelskörper für seine Filmszenen; das Spiel sieht sie voll.
        scene.Sky.Gain <- 1.0
        scene.Sky.BodyGain <- 1.0
    let menu = document.getElementById "flight-menu"
    if state = Menu then menu.removeAttribute "hidden" else menu.setAttribute ("hidden", "")

let internal sectorIndex (scene: Scene) = if scene.Trading then scene.Sector else max 0 (scene.Wave - 1)
let internal currentSector (scene: Scene) = Universe.sectorByIndex (sectorIndex scene)

let internal archivePosition (scene: Scene) sector =
    if scene.Trading then OuterRoutes.sites.[sector].Archive
    else RelicArchive.position (currentSector scene).Outpost.Position sector

let internal storage =
    { Read = fun key -> window.localStorage.getItem key
      Write = fun key json -> window.localStorage.setItem(key, json) }

let internal readSlot slot = SaveStore.read storage slot GameSave.isValid

let internal canSave (scene: Scene) =
    scene.Rescue.IsNone && scene.Training.IsNone && scene.State <> Menu && scene.State <> GameOver && scene.State <> PlayingPrologue && scene.World.Player.Alive

let internal saveNotice (scene: Scene) failed text =
    scene.Hud.SaveFailed <- failed
    scene.Hud.SaveText <- text
    scene.Saves.Status.textContent <- text
    if scene.State = Menu then (document.getElementById "menu-notice").textContent <- if failed then text else ""

let internal refreshSaveSlots (scene: Scene) =
    let entries = SaveStore.slots |> Array.map (fun slot -> slot, readSlot slot)
    let latest =
        entries
        |> Array.choose (fun (_, entry) ->
            entry.Json |> Option.bind (fun json ->
                match GameSave.decode json with
                | Ok data -> Some(data, json)
                | Error _ -> None))
        |> Array.sortByDescending (fun (data, _) -> data.SavedAt)
        |> Array.tryHead
    scene.ResumeJson <- latest |> Option.map snd
    scene.Hud.HasSave <- latest.IsSome
    let brief = document.getElementById "menu-brief"
    (document.getElementById "menu-launch").hidden <- latest.IsNone
    (document.getElementById "menu-new-key").hidden <- latest.IsSome
    let record = document.getElementById "menu-record"
    match latest with
    | Some(data, _) ->
        brief.setAttribute ("hidden","")
        record.textContent <- SaveUi.summary data
    | None ->
        brief.removeAttribute "hidden"
        record.textContent <- "Vier Startschiffe und eine DAA-Schnellfregatte mit Code"
    match entries |> Array.tryFind (fun (_, entry) -> entry.Error <> "") with
    | Some(_, entry) -> saveNotice scene true entry.Error
    | None -> ()
    if scene.Saves.Visible then SaveUi.render scene.Saves entries (canSave scene)

let internal sectorOps = SectorOps.create ()
