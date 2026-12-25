namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core.JsInterop

[<RequireQualifiedAccess>]
module DialogueUi =
    let private element id = document.getElementById id
    let private dialog () = element "station-dialogue"
    let visible () = (dialog ()).hasAttribute "open"

    let private add (parent: HTMLElement) tag css text =
        let child = document.createElement tag
        child.className <- css
        child.textContent <- text
        parent.appendChild child |> ignore
        child

    // Das Dialogelement ist unabhängig von den Stationstabs. Beim Aktualisieren
    // des Markts nur den Einstieg ersetzen, keine weiteren Handler anhängen.
    let refresh (page: DockDialogue.Page option) onOpen onLeave choose =
        let start = element "dialogue-start"
        start.hidden <- page.IsNone
        match page with
        | None -> start?onclick <- null
        | Some page ->
            let root = dialog ()
            let lines = element "dialogue-lines"
            let answers = element "dialogue-replies"
            start.setAttribute ("data-portrait", page.Portrait)
            (element "dialogue-label").textContent <- page.Label
            let close () : unit = root?close()
            let leave () =
                onLeave ()
                close ()
            let answer index =
                if visible () && index >= 0 && index < page.Replies.Length then
                    let reply = page.Replies.[index]
                    if reply.Action <> DockDialogue.Continue then close ()
                    choose reply
            let render () =
                root.setAttribute ("data-portrait", page.Portrait)
                (element "dialogue-channel").textContent <- page.Channel
                let heading = element "dialogue-speaker"
                heading.textContent <- page.Speaker
                lines.textContent <- ""
                for who, text in page.Lines do
                    if who = "" then add lines "p" "dialogue-note" text |> ignore
                    else
                        let row = add lines "p" (if who = "Vier" then "dialogue-player" else "dialogue-npc") ""
                        add row "b" "" who |> ignore
                        add row "span" "" text |> ignore
                answers.textContent <- ""
                page.Replies |> Array.iteri (fun i r ->
                    let button = add answers "button" "" ""
                    button.setAttribute ("type", "button")
                    add button "kbd" "" (string (i+1)) |> ignore
                    add button "span" "" r.Text |> ignore
                    button.onclick <- fun _ -> answer i)
                if not (visible ()) then root?showModal() |> ignore
                heading.focus()
                root.scrollTop <- 0.
            (element "dialogue-later").onclick <- fun _ -> leave ()
            root?oncancel <- fun _ -> onLeave ()
            // Ziffern am Dock kaufen sonst Ausrüstung. Nur Tastendrücke
            // abfangen, Keyup muss bereits gehaltene Tasten freigeben können.
            root.onkeydown <- fun key ->
                key.stopPropagation()
                if not (key.ctrlKey || key.altKey || key.metaKey) then
                    match key.key with
                    | "1" | "2" | "3" | "4" ->
                        key.preventDefault()
                        if not key.repeat then answer (int key.key - 1)
                    | "Escape" ->
                        key.preventDefault()
                        leave ()
                    | _ -> ()
            start.onclick <- fun _ -> onOpen (); render ()
            if visible () then render ()
