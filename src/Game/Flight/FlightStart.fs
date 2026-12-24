module SpaceEngine.FlightStart

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.SceneFactory
open SpaceEngine.FlightState
open SpaceEngine.FlightSave
open SpaceEngine.MissionFlow
open SpaceEngine.DockSession
open SpaceEngine.StationActions
open SpaceEngine.SectorTravel
open SpaceEngine.FlightControls
open SpaceEngine.FlightRestore
open SpaceEngine.TrainingSession

let internal initializeFlight () : Scene option =
    try
        let scene = createScene ()
        DuelUi.attach (duelCommand scene)
        CombatLabView.mount (loadLab scene) (fun () -> exitLab scene)
        bindGameSpeed ()
        refreshSaveSlots scene
        scene.Camera.Zoom <- System.Math.Max(0.6, System.Math.Min(2.2, loadSetting ZoomKey 1.0))
        let menu = document.getElementById "flight-menu"
        setState scene States.menu
        scene.Input.UiMode <- true
        menu.addEventListener ("keydown", fun e ->
            let key = unbox<KeyboardEvent> e
            if document.activeElement.tagName = "BUTTON" && (key.key = "Enter" || key.code = "Space") then e.stopPropagation())
        (document.getElementById "menu-launch").addEventListener ("click", fun _ -> scene.Input.Clicked <- true)
        (document.getElementById "menu-new-game").addEventListener ("click", fun _ -> handleSaveAction scene "newgame" "" false)
        (document.getElementById "menu-rescue").addEventListener ("click", fun _ -> handleSaveAction scene "rescue" "" false)
        // Ein Klick irgendwo in die Szene (auch auf „Weiter“) springt zum nächsten Satz.
        (document.getElementById "kestrel-wake").addEventListener ("click", fun _ ->
            scene.Wake |> Option.iter KestrelWake.advance)
        (document.getElementById "wake-skip").addEventListener ("click", fun (e: Event) ->
            e.stopPropagation ()
            scene.Wake |> Option.iter KestrelWake.skip)
        (document.getElementById "prologue-skip").addEventListener ("click", fun _ ->
            match scene.Prologue with
            | Some p -> Prologue.skip p
            | None -> ())
        (document.getElementById "prologue-skip-opening").addEventListener ("click", fun _ ->
            match scene.Prologue with
            | Some p -> Prologue.intervene p
            | None -> ())
        (document.getElementById "prologue-trigger-jump").addEventListener ("click", fun _ ->
            match scene.Prologue with
            | Some p -> Prologue.triggerEmergencyTest p
            | None -> ())
        (document.getElementById "school-skip").addEventListener ("click", fun _ -> scene.Input.Pressed.[int GameAction.LeaveSchool] <- 1uy)
        (document.getElementById "school-replay").addEventListener ("click", fun _ ->
            if scene.State = Refitting && canTrain scene then
                departShop scene
                Input.reset scene.Input
                beginSchool scene)
        (document.getElementById "menu-combat").addEventListener ("click", fun _ -> scene.Input.Pressed.[int GameAction.StartCombat] <- 1uy)
        (document.getElementById "open-star-map").addEventListener ("click", fun _ -> openStarMap scene false)
        (document.getElementById "tab-skills").addEventListener ("click", fun _ -> openStarMap scene true)
        (document.getElementById "menu-saves").addEventListener ("click", fun _ -> scene.Saves.Action <- "open")
        // Mausempfindlichkeit schon im Hauptmenue: startet mit dem Wert des juengsten
        // Spielstands; ein bewegter Regler gilt danach auch beim Fortsetzen.
        let slider = document.getElementById "menu-sensitivity"
        let sliderValue = document.getElementById "menu-sensitivity-value"
        scene.ResumeJson |> Option.iter (fun json ->
            match GameSave.decode json with
            | Ok data -> scene.Input.MouseSensitivity <- data.Settings.Sensitivity
            | Error _ -> ())
        let showSensitivity () =
            let percent = Input.mouseSensitivityPercent scene.Input
            slider?value <- string percent
            sliderValue.textContent <- string percent + " %"
        showSensitivity ()
        slider.addEventListener ("input", fun _ ->
            Input.setMouseSensitivityPercent scene.Input (int (float (string slider?value)))
            scene.SensitivityOverride <- true
            showSensitivity ())
        let audioPrefixes = [| "audio-"; "save-audio-" |]
        let audioChannels = [| "master"; "sfx"; "radio"; "ambience" |]
        let syncAudioUi () =
            let vols = Sound.getVolumes scene.Sound
            for prefix in audioPrefixes do
                let voice = document.getElementById (prefix + "voice") :?> HTMLInputElement
                voice.``checked`` <- Sound.autoRadioVoice scene.Sound
                for i in 0 .. audioChannels.Length - 1 do
                    let pct = int (round (vols.[i] * 100.0))
                    let el = document.getElementById (prefix + audioChannels.[i])
                    let outEl = document.getElementById (prefix + audioChannels.[i] + "-value")
                    if not (isNull el) then el?value <- string pct
                    if not (isNull outEl) then outEl.textContent <- string pct + " %"
        syncAudioUi ()
        for prefix in audioPrefixes do
            let voice = document.getElementById (prefix + "voice") :?> HTMLInputElement
            voice.addEventListener ("change", fun _ ->
                Sound.setAutoRadioVoice scene.Sound voice.``checked``
                syncAudioUi ())
            for i in 0 .. audioChannels.Length - 1 do
                let el = document.getElementById (prefix + audioChannels.[i])
                if not (isNull el) then
                    el.addEventListener ("input", fun _ ->
                        let vols = Sound.getVolumes scene.Sound
                        vols.[i] <- System.Math.Max(0.0, System.Math.Min(1.0, float (string el?value) / 100.0))
                        Sound.setVolumes scene.Sound vols.[0] vols.[1] vols.[2] vols.[3]
                        syncAudioUi ())
            let testBtn = document.getElementById (prefix + "test")
            if not (isNull testBtn) then
                testBtn.addEventListener ("click", fun _ ->
                    Sound.unlock scene.Sound
                    Sound.tradeConfirm scene.Sound)
        menu.addEventListener ("keydown", fun e ->
            let key = unbox<KeyboardEvent> e
            if key.code = "Enter" || key.code = "Space" then e.stopPropagation())
        let flush () =
            if scene.SaveRetryDelay <= 0.0 && (scene.FlightChanged || scene.SaveDirty) then saveFlight scene "auto"
        window.addEventListener("pagehide", fun _ -> flush ())
        document.addEventListener("visibilitychange", fun _ ->
            if document?visibilityState = "hidden" then
                DockContact.leave scene.Contact
                flush ()
            elif scene.State = Refitting && not scene.Saves.Visible && not (StarMap.visible ()) then
                DockContact.dock scene.Contact (currentSector scene).Outpost.Id scene.Pilot (if scene.Trading then Some scene.OuterFlight.Finds else None)
                if DialogueUi.visible () then DockContact.pauseForDialogue scene.Contact)
        if window.location.search = "?silex" then
            handleSaveAction scene "rescue" "" false
        Some scene
    with ex ->
        // Klartext statt schwarzem Bildschirm, falls WebGL2 fehlt oder ein Shader bricht.
        let box = document.getElementById "error"
        box.textContent <- ex.Message
        box.removeAttribute "hidden"
        console.error ex
        None
