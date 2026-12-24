namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core

type private ContactPhase = OnFile | Tuning | OnAir | TextOnly

type DockContact =
    private
        { Root: HTMLElement
          Name: HTMLElement
          Channel: HTMLElement
          Message: HTMLElement
          Transcript: HTMLElement
          Status: HTMLElement
          Action: HTMLButtonElement
          HomeButton: HTMLButtonElement
          Letter: HTMLElement
          LetterText: HTMLElement
          Sound: SoundEngine
          mutable Port: string
          mutable Home: Transmission option
          mutable Current: Transmission option
          mutable Requested: Transmission option
          mutable ArchiveState: (string * int * int * int * bool * bool * int option) option
          mutable Phase: ContactPhase
          mutable NextAttempt: float
          mutable Deadline: float
          mutable StartedAt: float
          mutable Caption: int
          mutable Heard: int }

[<RequireQualifiedAccess>]
module DockContact =
    [<Emit("performance.now() / 1000")>]
    let private now () : float = jsNative

    let private stop ui =
        ui.Current |> Option.iter (fun call -> Sound.stopBeat ui.Sound call.Beat)

    let private refreshButtons ui =
        let buttons = document.querySelectorAll ("button[data-recording]")
        for i in 0 .. buttons.length-1 do
            let button = buttons.item(i) :?> HTMLButtonElement
            let beat = int (button.getAttribute "data-recording")
            let active = ui.Current |> Option.exists (fun call -> call.Beat = beat && ui.Phase <> OnFile)
            let seen = PilotSkills.contains ui.Heard beat
            button.textContent <-
                if active then
                    match ui.Phase with
                    | Tuning -> "Verbindung abbrechen"
                    | TextOnly -> if ui.Sound.Muted then "Gelesen" else "Abhören"
                    | _ -> "Wiedergabe beenden"
                elif ui.Sound.Muted then (if seen then "Erneut lesen" else "Lesen")
                elif seen then "Erneut abhören"
                else "Abhören"
            button.setAttribute ("aria-pressed", if active then "true" else "false")
            button.setAttribute ("aria-label", button.textContent + " · " + button.title)

    let private setPhase ui phase =
        ui.Phase <- phase
        let state, status, action =
            match phase with
            | Tuning -> "tuning", "Verbindungsaufbau", "Überspringen"
            | OnAir -> "live", "Auf Sendung", "Funk beenden"
            | TextOnly -> "reading", "Textempfang", (if ui.Sound.Muted then "Gelesen" else "Abhören")
            | OnFile ->
                let seen = ui.Current |> Option.exists (fun call -> PilotSkills.contains ui.Heard call.Beat)
                let label = if ui.Sound.Muted then "Erneut lesen" elif seen then "Erneut abhören" else "Abhören"
                "archive", "Aufzeichnung", label
        ui.Root.setAttribute ("data-state", state)
        ui.Status.textContent <- status
        ui.Action.textContent <- action
        if phase = TextOnly || phase = OnFile then ui.Message.textContent <- ui.Transcript.textContent
        refreshButtons ui

    let private read ui =
        stop ui
        // Leave enough reading time for the whole recording, including its last line.
        ui.Deadline <- now() + max 6.0 (float ui.Transcript.textContent.Length / 15.0)
        setPhase ui TextOnly

    let private tune ui delay =
        if ui.Sound.Muted then read ui
        else
            ui.Current |> Option.iter (fun call -> ui.Message.textContent <- call.Subject)
            ui.NextAttempt <- now() + delay
            ui.Deadline <- ui.NextAttempt + 12.0
            setPhase ui Tuning

    let private select ui call =
        stop ui
        ui.Current <- Some call
        ui.Root.setAttribute ("data-portrait", call.Portrait)
        ui.Name.textContent <- call.Name
        ui.Channel.textContent <- call.Channel
        ui.Transcript.textContent <- StoryRadio.transcript call
        ui.Root.removeAttribute "hidden"
        if ui.Home |> Option.exists (fun home -> home.Beat <> call.Beat) then ui.HomeButton.removeAttribute "hidden"
        else ui.HomeButton.setAttribute ("hidden","")

    let private finish ui call =
        stop ui
        ui.Heard <- ui.Heard ||| (1 <<< call.Beat)
        setPhase ui OnFile

    let private toggle ui call =
        let playing = ui.Phase = OnAir || ui.Phase = Tuning || (ui.Phase = TextOnly && ui.Sound.Muted)
        if playing && (ui.Current |> Option.exists (fun active -> active.Beat = call.Beat)) then
            finish ui call
        else
            select ui call
            tune ui 0.0

    let create sound =
        let element id = document.getElementById id
        let ui =
            { Root = element "dock-contact"; Name = element "contact-name"; Channel = element "contact-channel"
              Message = element "contact-message"; Transcript = element "contact-transcript"; Status = element "contact-status"
              Action = element "contact-action" :?> HTMLButtonElement; HomeButton = element "contact-home" :?> HTMLButtonElement
              Sound = sound; Letter = element "dock-letter"; LetterText = element "letter-text"
              Port = ""; Home = None; Current = None; Requested = None; ArchiveState = None; Phase = OnFile; NextAttempt = 0.0; Deadline = 0.0
              StartedAt = 0.0; Caption = 0; Heard = 0 }
        ui.Action.addEventListener ("click", fun _ -> ui.Requested <- ui.Current)
        ui.HomeButton.addEventListener ("click", fun _ -> ui.Requested <- ui.Home)
        ui

    let private appendRecording ui (parent: HTMLElement) (call: Transmission) =
        let details = document.createElement "details"
        let summary = document.createElement "summary"
        let text = document.createElement "p"
        let button = document.createElement "button" :?> HTMLButtonElement
        summary.textContent <- call.Subject
        text.textContent <- StoryRadio.transcript call
        button.setAttribute ("type","button")
        button.setAttribute ("data-recording",string call.Beat)
        button.title <- call.Subject
        button.addEventListener ("click", fun _ -> ui.Requested <- Some call)
        details.appendChild summary |> ignore
        details.appendChild text |> ignore
        details.appendChild button |> ignore
        parent.appendChild details |> ignore

    let refreshArchive ui pilot outerFinds =
        let hasReveal = PilotSkills.level pilot 2 = 3 && PilotSkills.contains pilot.Relics 0
        let key = Some (ui.Port, pilot.Relics, pilot.Visited, WreckVoices.saved (), StoryRadio.hasSideband pilot, hasReveal, outerFinds)
        if ui.ArchiveState <> key then
            ui.ArchiveState <- key
            let clips = StoryRadio.archive pilot
            let local = clips |> Array.filter (fun clip -> clip.Port = ui.Port)
            ui.LetterText.textContent <- ""
            // Frühere Rufe dieser Station bleiben am Dock nachhörbar.
            let previous = StoryRadio.earlier pilot ui.Port
            if local.Length = 0 && previous.Length = 0 then ui.Letter.setAttribute ("hidden","")
            else
                for call in previous do appendRecording ui ui.LetterText call
                for clip in local do appendRecording ui ui.LetterText clip.Call
                ui.Letter.removeAttribute "hidden"
            (document.getElementById "archive-count").textContent <-
                "Fundarchiv · " + string (PilotSkills.count pilot.Relics) + "/" + string RelicArchive.entries.Length
            let log = document.getElementById "archive-entries"
            log.textContent <- ""
            RelicArchive.entries |> Array.iteri (fun i (name, body) ->
                if PilotSkills.contains pilot.Relics i then
                    let p = document.createElement "p"
                    let title = document.createElement "strong"
                    title.textContent <- name + " · "
                    p.appendChild title |> ignore
                    p.appendChild (document.createTextNode body) |> ignore
                    log.appendChild p |> ignore
                    for clip in clips do
                        if clip.Find = Some i then appendRecording ui log clip.Call)
            if pilot.Relics = 0 then
                log.textContent <- "G scannt nach Aufzeichnungen. Ein Archivsender antwortet bis 350 m, mit RT-9 bis 700 m."
            match outerFinds with
            | Some finds ->
                let entry text =
                    let p = document.createElement "p"
                    p.textContent <- text
                    log.appendChild p |> ignore
                let heading = document.createElement "strong"
                heading.textContent <- sprintf "Außenfunde · %d/%d" (PilotSkills.count finds) OuterRoutes.sites.Length
                log.appendChild heading |> ignore
                Universe.sectors |> Array.iteri (fun i sector ->
                    let site = OuterRoutes.sites.[i]
                    if OuterRoutes.has finds i then entry (site.Name + " · " + site.Report)
                    elif sector.Outpost.Id = ui.Port then entry (site.Guide + " · " + site.Hint + " Im Flug mit G peilen."))
                if OuterRoutes.chartComplete finds then entry ("Fremde Sternkarte · " + OuterRoutes.chartReport)
            | None -> ()
            for clip in clips do
                if clip.Find.IsNone then appendRecording ui log clip.Call
            if hasReveal then
                let entry = document.createElement "p"
                entry.textContent <- "Stack-Abgleich · Die Prüfnummer aus Haldens Flugschreiber ist mir noch einmal begegnet. Mein Notfallprotokoll hat sie im eigenen Schiffskern gefunden. Ein Stück von Haldens Speicher war die ganze Zeit mit an Bord."
                log.appendChild entry |> ignore
            // Logbuch: wächst mit jedem besuchten Sektor und jedem Akt.
            let heading = document.createElement "p"
            let title = document.createElement "strong"
            title.textContent <- "Logbuch · Akt " + string (StoryRadio.act pilot) + " von 3"
            heading.appendChild title |> ignore
            log.appendChild heading |> ignore
            let origin = KestrelWake.current () |> Option.map KestrelWake.logEntries |> Option.defaultValue Array.empty
            for place, note in Array.append origin (StoryRadio.logbook pilot) do
                let p = document.createElement "p"
                p.className <- "logbook-entry"
                let label = document.createElement "strong"
                label.textContent <- place + " · "
                p.appendChild label |> ignore
                p.appendChild (document.createTextNode note) |> ignore
                log.appendChild p |> ignore
            // Stimmenarchiv: gesicherte Notrufe der Wracks und die Bilanz der gekappten.
            let voices = WreckVoices.kept ()
            let cut = WreckVoices.cutCount ()
            if voices.Length > 0 || cut > 0 then
                let line (label: string) (body: string) =
                    let p = document.createElement "p"
                    p.className <- "logbook-entry"
                    let strong = document.createElement "strong"
                    strong.textContent <- label
                    p.appendChild strong |> ignore
                    p.appendChild (document.createTextNode body) |> ignore
                    log.appendChild p |> ignore
                line (sprintf "Stimmenarchiv · %d gesichert, %d gekappt" voices.Length cut) ""
                for call in voices do
                    line (call.Speaker + ", " + call.Ship + " · ") ("„" + call.Line + "“")
                if voices.Length > 0 then
                    line "Sera · " (if voices.Length >= 4 then "„Danke. So viele Aufzeichnungen hat hier oben seit Monaten keiner mehr reingebracht. Ich trag sie alle in die Liste ein.“"
                                    else "„Gut, ich hab den Namen auf Band. Den können sie da oben nicht mehr einfach rausstreichen.“")
                if cut > 0 then
                    line "Karst · " (if cut >= 4 then "„Du arbeitest schneller als meine eigene Crew. Wenn du mal keine Lust mehr auf Kurierflüge hast, sag Bescheid.“"
                                     else "„Vernünftig. Der Sender war eh durch, und den Schrott können wir brauchen.“")
            refreshButtons ui

    let leave ui =
        stop ui
        ui.Current <- None
        ui.Requested <- None
        ui.Home <- None
        ui.Port <- ""
        ui.ArchiveState <- None
        ui.Root.setAttribute ("hidden", "")
        ui.Letter.setAttribute ("hidden", "")

    let restore ui heard =
        leave ui
        ui.Heard <- heard

    let heard ui = ui.Heard

    // Ein persönliches Gespräch unterbricht auch eine noch anlaufende Aufnahme.
    // Die Aufnahme bleibt im Stationsfunk manuell abrufbar.
    let pauseForDialogue ui =
        ui.Requested <- None
        if ui.Phase = OnAir || ui.Phase = Tuning then
            stop ui
            setPhase ui OnFile

    /// Keine automatische Begrüßung im Bordcomputer. Am Dock bleibt der lokale Außenfund im Archiv.
    let openArchive ui dockPort pilot outerFinds =
        leave ui
        ui.Port <- defaultArg dockPort ""
        refreshArchive ui pilot outerFinds

    let dock ui port pilot outerFinds =
        leave ui
        ui.Port <- port
        ui.Home <- StoryRadio.contact pilot port
        refreshArchive ui pilot outerFinds
        ui.Home |> Option.iter (fun call ->
            select ui call
            if PilotSkills.contains ui.Heard call.Beat then setPhase ui OnFile
            elif Sound.autoRadioVoice ui.Sound then tune ui 1.8
            else read ui)

    let onMuteChanged ui =
        match ui.Phase with
        | OnAir | Tuning when ui.Sound.Muted -> read ui
        | _ -> setPhase ui ui.Phase

    let update ui =
        ui.Requested |> Option.iter (toggle ui)
        ui.Requested <- None
        match ui.Current with
        | Some call ->
            let time = now()
            match ui.Phase with
            | Tuning when time >= ui.NextAttempt ->
                let duration = Sound.tryContactBeat ui.Sound call.Beat
                if duration > 0.0 then
                    ui.StartedAt <- time
                    ui.Caption <- 0
                    ui.Message.textContent <- snd call.Captions.[0]
                    ui.Deadline <- time + duration
                    setPhase ui OnAir
                elif duration < 0.0 || time >= ui.Deadline then read ui
                else ui.NextAttempt <- time + 0.25
            | OnAir when Sound.contactInterrupted ui.Sound call.Beat -> read ui
            | OnAir | TextOnly when time >= ui.Deadline -> finish ui call
            | OnAir ->
                let mutable cue = ui.Caption
                while cue + 1 < call.Captions.Length && fst call.Captions.[cue+1] <= time - ui.StartedAt do
                    cue <- cue + 1
                if cue <> ui.Caption then
                    ui.Caption <- cue
                    ui.Message.textContent <- snd call.Captions.[cue]
            | _ -> ()
        | None -> ()
