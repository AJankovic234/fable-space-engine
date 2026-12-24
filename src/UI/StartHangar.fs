namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core.JsInterop

[<RequireQualifiedAccess>]
module StartHangar =
    /// `fromWake`: Der Flug beginnt nach dem Prolog an Dock zwei. Voss schenkt nichts: Das Schiff
    /// entsteht aus Wracks und Ersatzteilen vom Platz hinter dem Dock und wird abgearbeitet.
    let show trading fromWake launch =
        let get id = document.getElementById id
        let dialog = get "start-hangar"
        (get "start-heading").textContent <- if fromWake then "Wrackplatz hinter Dock zwei" else "Startschiff wählen"
        (get "start-place").textContent <- if fromWake then "Bergbau-Depot Kestrel · Kennung Kestrel-04" else "Bergbau-Depot Kestrel"
        let opener = document.activeElement :?> HTMLElement
        let options = get "start-hulls"
        let code = get "start-code" :?> HTMLInputElement
        let button = get "start-launch" :?> HTMLButtonElement
        let status = get "start-code-status"
        (get "start-lineup").textContent <- if fromWake then "Notruf · Rettungsflug nach dem Prolog" elif trading then "Schwierigkeit im Handelsflug" else "Operation Morgenlicht · Schiffstypen"
        let mutable selected = 0
        let checkCode () =
            button.disabled <- (ShipCatalog.startFleet selected code.value).IsNone
            status.textContent <-
                if selected <> ShipCatalog.Daa then ""
                elif not button.disabled then "Start für diesen Spielstand freigegeben."
                elif code.value.Length < 6 then "6 Zeichen · Groß- und Kleinschreibung beachten"
                else "Code ungültig. Bitte Eingabe prüfen."
        code.value <- ""
        code?oninput <- checkCode
        let select index =
            selected <- index
            let hull = ShipCatalog.hulls.[index]
            let daa = index = ShipCatalog.Daa
            (get "start-clearance").hidden <- not daa
            (get "start-ownership").hidden <- daa
            (get "start-ownership").textContent <-
                if fromWake then "Geschenkt wird hier nichts: Du machst ein Wrack mit Ersatzteilen vom Platz wieder flott und arbeitest die Teile bei Voss ab. Die anderen Serienmodelle kannst du später an Ausrüstungshäfen kaufen."
                elif ShipCatalog.combatOnly index then "Für den Einsatz ist die Fregatte freigegeben. Im Handelsflug gibt es sie nicht."
                elif ShipCatalog.exotic index then sprintf "Für den Einsatz ist der Jäger freigegeben. Im Handelsflug steht er nur auf dem Schwarzmarkt in Drift-9, für %d.000 CR." (hull.Price / 1000)
                else "Dein Startschiff ist kostenlos. Die anderen Serienmodelle kannst du später an Ausrüstungshäfen kaufen."
            checkCode ()
            let photo = get "start-portrait"
            photo.setAttribute ("src", "/assets/ships/" + hull.Art + ".webp")
            photo.setAttribute ("alt", hull.Name + " in der Dreiviertelansicht")
            (get "start-role").textContent <- hull.Role
            (get "start-name").textContent <- hull.Name
            (get "start-brief").textContent <- ShipCatalog.startBrief index trading
            (get "start-credits").textContent <- sprintf "%d CR" (ShipCatalog.startingCredits trading hull)
            (get "start-hold").textContent <- sprintf "%d t" hull.Hold
            (get "start-cruise").textContent <- sprintf "%g m/s" hull.Cruise
            (get "start-laser").textContent <- ShipCatalog.laserText index 0 hull.Laser
            (get "start-hull").textContent <- string hull.BaseHull
            (get "start-shield").textContent <- string hull.BaseShield
            (get "start-rate").textContent <- sprintf "+%g/s" hull.ShieldRate
        options.innerHTML <- ""
        // Die Alien-Jäger gibt es im Handelsflug nur auf dem Schwarzmarkt, die Fregatte gar nicht.
        for index in [| 3; 0; 1; 2; ShipCatalog.Raupe; ShipCatalog.Daa; if not trading then yield! [ ShipCatalog.Khar; ShipCatalog.Zhir; ShipCatalog.Skir; ShipCatalog.Nesh; ShipCatalog.Vrak; ShipCatalog.Mhor ] |] do
            let hull = ShipCatalog.hulls.[index]
            let card = document.createElement "label"
            card.className <- "start-option"
            if index = ShipCatalog.Daa then card.classList.add "start-special"
            card.innerHTML <-
                "<input type='radio' name='start-hull' value='" + hull.Art + "'>" +
                "<img alt='' src='/assets/ships/" + hull.Art + ".webp'>" +
                "<span><strong>" + hull.Name + "</strong><small>" + (if trading || index = ShipCatalog.Daa then hull.Difficulty else hull.Role) + "</small></span>"
            let radio = card.querySelector "input" :?> HTMLInputElement
            radio.``checked`` <- (index = 0)
            radio.addEventListener ("change", fun _ -> if radio.``checked`` then select index)
            options.appendChild card |> ignore
        select 0
        dialog?returnValue <- ""
        dialog?onclose <- fun () ->
            let focused = document.activeElement :?> HTMLElement
            if dialog.contains focused then focused.blur()
            let fleet = ShipCatalog.startFleet selected code.value
            code.value <- ""
            if string dialog?returnValue = "launch" then fleet |> Option.iter launch
            elif opener = document.body && not (get "flight-menu").hidden then
                (get (if trading then "menu-new-game" else "menu-combat")).focus()
            elif not (isNull opener) then opener.focus()
        dialog?onkeydown <- fun (event: Event) -> event.stopPropagation()
        dialog?showModal()
        (options.querySelector "input:checked" :?> HTMLInputElement).focus()
