namespace SpaceEngine

open Browser.Dom
open Browser.Types
open Fable.Core.JsInterop

/// Posten und Geld werden nur in der Dockschleife geändert.
[<RequireQualifiedAccess>]
module CrewUi =
    type Request = BuyBase of int | Manage of int * Crew.Action
    type State =
        { mutable Selected: int
          mutable Request: Request option
          mutable Notice: string
          mutable Pending: (HTMLCanvasElement * int) list
          Views: HTMLCanvasElement option[] }

    let create () = { Selected = 0; Request = None; Notice = ""; Pending = []; Views = Array.create 2 None }
    let reset ui =
        ui.Selected <- 0
        ui.Request <- None
        ui.Pending <- []
        ui.Notice <- ""

    let private get id = document.getElementById id
    let private add (parent: HTMLElement) tag css text =
        let el = document.createElement tag
        el.className <- css
        el.textContent <- text
        parent.appendChild el |> ignore
        el
    let private label parent tag text = add parent tag "" text |> ignore
    let private button parent css text click =
        let b = add parent "button" css text :?> HTMLButtonElement
        b.setAttribute("type","button")
        b.onclick <- fun _ -> click ()
        b

    let private illustration parent hangar =
        let frame = add parent "div" "crew-frame" ""
        let art = add frame "button" "crew-art" "" :?> HTMLButtonElement
        art.setAttribute("type","button")
        let size expanded =
            art.setAttribute("aria-expanded",if expanded then "true" else "false")
            let action = if expanded then "Bild verkleinern" else "Bild vergrößern"
            art.setAttribute("aria-label","Claire Curie · " + action)
            art.title <- action
        size false
        art.onclick <- fun _ -> size (art.getAttribute "aria-expanded" <> "true")
        let img = add art "img" "" ""
        let change = add frame "button" "crew-angle" "" :?> HTMLButtonElement
        change.setAttribute("type","button")
        let mutable inHangar = hangar
        let update () =
            img.setAttribute("src",if inHangar then "/assets/crew/silex-hangar.png" else "/assets/crew/silex-cockpit.png")
            img.setAttribute("alt",if inHangar then "Silex vor ihrem Jäger" else "Silex im Cockpit")
            change.textContent <- if inHangar then "Im Cockpit ansehen" else "Im Hangar ansehen"
        change.onclick <- fun _ -> inHangar <- not inHangar; update ()
        update ()

    let private portName sector = Universe.sectors.[sector].Outpost.Name

    // Beide Reiter zeigen dieselbe Maschine. Pro Blickwinkel genügt ein
    // einziges Bild aus dem 3D-Hangar, auch nach einem Wechsel am Dock.
    let private copy (target: HTMLCanvasElement) (source: HTMLCanvasElement) =
        target.getContext_2d()?drawImage(source,0.,0.,target.width,target.height) : unit

    let renderViews ui (capture: int -> HTMLCanvasElement) =
        for canvas,angle in ui.Pending do
            match ui.Views.[angle] with
            | Some image -> copy canvas image
            | None ->
                copy canvas (capture angle)
                let image = canvas.cloneNode(false) :?> HTMLCanvasElement
                copy image canvas
                ui.Views.[angle] <- Some image
        ui.Pending <- []

    let private berth ui (crew: Crew.State) port (slot: HTMLElement) =
        let p = crew.Members.[0]
        let parked = Crew.ocelotAtBase crew port
        let status =
            if parked then "Hangar 04  ·  Stellplatz 02"
            elif p.Job = 3 then "Instandsetzung"
            elif p.Left > 0 then "Im Einsatz"
            else "Mit dir am Dock  ·  " + portName port
        let info = add slot "div" "ocelot-info" ""
        label info "small" status
        label info "strong" "AETHER Ocelot"
        label info "span" "Jäger 02  ·  Claire „Silex“ Curie"
        if parked then
            let mutable angle = 0
            let view = add slot "button" "ocelot-view" "" :?> HTMLButtonElement
            view.setAttribute("type","button")
            let canvas = add view "canvas" "" "" :?> HTMLCanvasElement
            canvas.width <- 960.
            canvas.height <- 420.
            let change = add view "span" "" ""
            let show () =
                change.textContent <- if angle = 0 then "Seitenansicht" else "Bugansicht"
                view.setAttribute("aria-label","Silex’ AETHER Ocelot in Hangar 04 · " + change.textContent + " zeigen")
                match ui.Views.[angle] with
                | Some image -> copy canvas image
                | None -> ui.Pending <- (canvas,angle)::ui.Pending
            view.onclick <- fun _ -> angle <- 1-angle; show ()
            show ()

    let private status (crew: Crew.State) id =
        let p = crew.Members.[id]
        if p.XP < 0 then portName (Crew.meetingPort crew id)
        elif crew.Wing = id then "An deinem Flügel"
        elif p.Job = 0 then "Zu Hause"
        elif p.Job = 3 then sprintf "Krankenstation · %d übrig" p.Left
        elif p.Left = 0 then "Bericht abholen"
        else sprintf "Unterwegs · %d übrig" p.Left

    let private table (crew: Crew.State) =
        let here id =
            let p = crew.Members.[id]
            p.XP >= 0 && p.Job = 0 && id <> crew.Wing
        match here 0, here 1, here 2 with
        | true,_,_ when crew.Signal = Some 1 -> "Claire wartet mit zwei Kopfhörern am Tisch. Sie schiebt dir den linken zu."
        | true,_,_ when crew.Signal = Some 2 -> "Neben der Tür hängt ein Foto. Claire hat darunter in ihrer kleinen Schrift »Zwei« geschrieben."
        | true,_,_ when crew.Signal = Some 3 -> "Claire tippt zweimal mit dem Finger gegen ihre Tasse. Du tippst zweimal zurück."
        | true,true,true -> "Elena mischt die Karten. Jonas zählt sie. Claire hat längst gemerkt, dass die dritte Dame an der Unterseite des Tisches klebt."
        | true,true,_ -> "Claire spielt Jonas den Anflug der FTA vor. Er zeichnet ein, wo damals der Zoll stand. Beide benutzen dieselbe Tasse als Tor."
        | true,_,true -> "Elena hat Claire beigebracht, wie man ein Schloss mit einer Gabel öffnet. Voss zählt neuerdings das Besteck."
        | _,true,true -> "Jonas und Elena vergleichen ihre alten Fahndungsfotos. Auf einem sind beide drauf."
        | true,_,_ when crew.Members.[0].Choice = 2 -> "Links neben Claires Becher steht eine saubere Tasse. Die für ihre Schwester."
        | true,_,_ -> "Claire wirft eine Mutter in die Luft und fängt sie mit der falschen Hand. Der Kaffee ist seit einer Stunde kalt."
        | _,true,_ -> "Jonas hat die Vorräte alphabetisch sortiert. Unter K liegt eine einzelne Kaffeebohne."
        | _,_,true -> "Elena näht ein Loch in ihrer Jacke. Als du reinkommst, schiebt sie die Jacke zur Seite und macht dir Platz."
        | _ when crew.Members |> Array.forall (fun p -> p.XP < 0) ->
            "Du hast die Taschen noch nicht abgestellt, da meldet sich der Funk. Die Kennung kennst du von der Merian."
        | _ -> "Alle sind unterwegs. In der Küche läuft noch die Kaffeemaschine."

    let private voice id origin log lifted =
        match id with
        | 0 when not (Crew.available origin log 0) -> "Letzter Funkkontakt bei der Merian. Seitdem fehlt jede Spur."
        | 0 when Crew.missing origin -> "»Drift-9 hat meine Kapsel als Fracht verbucht. Drei Tage neben dem Frischkäse. Danke fürs Nachzählen.«"
        | 0 when Crew.price origin 0 = 0 -> "»Die Kranich hat mir den Weg durch die Sperre gezeigt. Ich schulde jemandem einen Rückflug. Den hier übernehme ich.«"
        | 1 when lifted -> "»Seit Helios wieder offen ist, hole ich morgens die Post für die ganze Etage. Zum ersten Mal sind Briefe dabei.«"
        | 1 when Adventures.ending log 0 = Some (Adventures.code 0 2) -> "»Einen leeren Korb schickt ihr runter. Früher hätte ich das als Fehlfahrt verbucht.«"
        | 2 when Adventures.ending log 2 = Some (Adventures.code 2 2) -> "»Zwei Frachtbriefe, gleiche Nummer. Damit hat mein Bruder ein Haus bezahlt. Du rettest damit Leute.«"
        | 2 when Adventures.ending log 2 = Some (Adventures.code 2 1) -> "»Die fünf Masken zu viel? Ich kenne den, der sie in die Kiste geschmuggelt hat.«"
        | _ -> Crew.pilots.[id].Intro

    let private offerBase ui port credits =
        let station = Universe.sectors.[port]
        let offer = get "base-offer"
        let details = add offer "details" "" ""
        let price = string (Crew.basePrice / 1000) + "." + sprintf "%03d CR" (Crew.basePrice % 1000)
        let summary = add details "summary" "" ""
        label summary "strong" "Eigene Basis"
        label summary "span" (station.Name + "   /   " + price)
        label details "p" ("Ein eigenes Quartier mit Hangar auf dieser Station. Du kannst nur eine Basis besitzen. Der Standort bleibt fest.")
        label details "strong" station.Outpost.Name
        let buy = button details "hangar-action" ("Hier kaufen · " + price) (fun () ->
            if ui.Request.IsNone then ui.Request <- Some (BuyBase port))
        buy.disabled <- credits < Crew.basePrice
        if buy.disabled then label details "small" (sprintf "Dir fehlen %d CR." (Crew.basePrice-credits))

    let refresh ui (crew: Crew.State) trading port credits origin log lifted =
        ui.Pending <- []
        for id in ["crew-berth";"wing-berth"] do
            let slot = get id
            slot.textContent <- ""
            slot.hidden <- not (trading && Crew.hasOcelot crew)
            if not slot.hidden then berth ui crew port slot
        let offer = get "base-offer"
        offer.textContent <- ""
        offer.hidden <- not trading || crew.Home.IsSome
        if not offer.hidden then offerBase ui port credits
        let tab = get "tab-crew"
        let home = Crew.homeSector crew
        tab.hidden <- not trading || home.IsNone
        if tab.hidden then
            if tab.getAttribute "aria-pressed" = "true" then (get "tab-market").click ()
            (get "crew-roster").textContent <- ""
            (get "crew-detail").textContent <- ""
        else
            let station = home.Value
            let local = Crew.atHome crew port
            (get "crew-panel").setAttribute("data-port",station.Outpost.Id)
            let hired = crew.Members |> Array.sumBy (fun p -> if p.XP >= 0 then 1 else 0)
            let ready = crew.Members |> Array.exists (fun p -> p.Job > 0 && p.Left = 0)
            let contacts = [|0..crew.Members.Length-1|] |> Array.filter (Crew.contact crew)
            let missing = crew.Rescued <> Some true && not (Crew.available origin log 0)
            (get "crew-balance").textContent <- if ready then "Bericht" elif crew.Signal = Some 1 then "Gespräch" else ""
            (get "crew-channel").textContent <- station.Name + "   /   " + station.Outpost.Name
            (get "crew-title").textContent <- if not local then "Basis · Fernzugriff" elif Crew.hasOcelot crew then "Hangar 04" else "Zuhause"
            (get "crew-table").textContent <-
                if local && Crew.fliesOcelot crew then "Unter dem Flügel steht ein Hocker. Claire hat ihr Rufzeichen mit Kreide neben die AETHER-Kennung geschrieben."
                elif missing && hired = 0 then "Auf dem Terminal blinkt eine Suchmeldung. Neben dem Rufzeichen steht das Datum des Angriffs auf die Merian."
                else table crew
            (get "crew-occupancy").textContent <-
                if crew.Wing >= 0 then "Wingman · " + Crew.pilots.[crew.Wing].Call
                elif hired = 0 then (if missing then "FTA · Vermisstenstelle" else "Eingehender Ruf · Silex")
                else "Claire Curie · " + status crew 0
            (get "crew-notice").textContent <- ui.Notice
            let roster, profile = get "crew-roster", get "crew-detail"
            let show id =
                ui.Selected <- id
                profile.textContent <- ""
                let p, pilot = crew.Members.[id], Crew.pilots.[id]
                let idle = p.Job = 0 && id <> crew.Wing
                let summary = add profile "div" "crew-summary" ""
                if id = 0 then illustration summary (local && (idle || Crew.fliesOcelot crew) && p.XP >= 0)
                let detail = add summary "div" "crew-data" ""
                let order parent css caption action =
                    button parent css caption (fun () ->
                        if ui.Request.IsNone then ui.Request <- Some (Manage (id,action)))
                let act parent caption action = order parent "" caption action |> ignore
                let info = add detail "div" "crew-bio" ""
                label info "small" (pilot.Call + "   /   " + pilot.Faction)
                label info "h3" pilot.Name
                let greeting =
                    if id = 0 && crew.Rescued = Some true then
                        "»Die Rechnung für den Stellplatz ist gekommen. Ich hab sie weitergeschickt. Rate mal, an wen.«"
                    elif id = 0 && p.XP < 0 && not missing && not (Crew.missing origin) then
                        if Crew.price origin 0 = 0 then "»Banshee? Ich hab der Kranich meine Nummer gegeben. Dann ist mir aufgefallen, dass du wahrscheinlich gar kein Schiff mehr hast. Und jetzt hast du gleich einen ganzen Hangar. Ist links noch frei?«"
                        else "»Claire Curie. Im Funk war’s Silex. Ich hab deinen Namen auf der Liste am Dock gelesen und bin zweimal an der Tür vorbeigelaufen. Fliegst du noch?«"
                    else voice id origin log lifted
                label info "p" greeting
                label info "strong" pilot.Talent
                if p.XP < 0 then
                    let cost = Crew.price origin id
                    if not (Crew.available origin log id) then
                        label detail "p" "Silex wird vermisst. Schließe »Die Stimme im Zwischenraum« in Echo Wesel ab. Die Vermisstenstelle auf Drift-9 verfolgt ihre Spur."
                    elif port <> Crew.meetingPort crew id then
                        let location = portName (Crew.meetingPort crew id)
                        label detail "p" (sprintf "Treffpunkt · %s · %d CR" location cost)
                    else
                        let text = if cost = 0 then "Anheuern · ohne Anzahlung" else sprintf "Anheuern · %d CR" cost
                        let hire = order detail "crew-primary" text Crew.Hire
                        hire.disabled <- credits < cost
                        if hire.disabled then label detail "p" (sprintf "Es fehlen %d CR." (cost-credits))
                else
                    let level = Crew.level p
                    let hull, shield = Crew.limits id p
                    let stats = add detail "div" "crew-stats" ""
                    let progress = if p.XP = Crew.maxXP then "Maximum" else sprintf "%d / %d EP" p.XP Crew.thresholds.[level]
                    label stats "strong" (sprintf "Stufe %d · %s" level progress)
                    label stats "span" (sprintf "Hülle %.0f   /   Schild %.0f   /   Laser %.1f" hull shield (Crew.laser p))
                    let bar = add stats "progress" "" ""
                    bar.setAttribute("aria-label","Erfahrung")
                    bar.setAttribute("max",string Crew.maxXP)
                    bar.setAttribute("value",string p.XP)
                    let duty = add detail "div" "crew-duty" ""
                    if p.Job = 3 then
                        label duty "p" (sprintf "Kapsel geborgen. Wieder einsatzbereit nach %d weiteren Sprüngen." p.Left)
                    elif p.Job > 0 then
                        let job = if p.Job = 1 then "Kurierflug" else pilot.Job
                        label duty "strong" (sprintf "%s · %d CR · %d EP" job (Crew.pay p) (Crew.jobXP p.Job))
                        if p.Left = 0 then act duty "Bericht abholen" Crew.Collect
                        else label duty "p" (sprintf "Noch %d von %d Sprüngen. Danach an einem beliebigen Dock abrechnen." p.Left (Crew.duration p.Job))
                    elif id = crew.Wing then
                        label duty "strong" "Dein Wingman · 10 EP pro Sprung, 8 EP pro Abschuss im Verband"
                        label duty "p" "7 Deckung   /   8 Angriff   /   9 Abfangen   /   0 Formation"
                        act duty "Zur Basis zurückkehren" Crew.Rest
                    else
                        let fly = if crew.Wing < 0 then "Als Wingman mitnehmen" else Crew.pilots.[crew.Wing].Call + " am Flügel ablösen"
                        order duty "crew-primary" fly Crew.Fly |> ignore
                        label duty "p" "Eigener Auftrag · läuft mit deinen Sprüngen weiter"
                        for n in [1;2] do
                            let name = if n = 1 then "Kurierflug · 1 Sprung" else pilot.Job + " · 2 Sprünge"
                            act duty (sprintf "%s · %d CR / %d EP" name (Crew.pay { p with Job = n }) (Crew.jobXP n)) (Crew.Send n)
                    if p.Skill > 0 then
                        label detail "strong" (if p.Skill = 1 then "Schützenauge · +2 Laserschaden" else "Schirmreserve · +15 Schild")
                    elif level < 2 then label detail "small" "Ab Stufe 2 · Schützenauge oder Schirmreserve"
                    elif p.Job = 0 then
                        let skills = add detail "div" "crew-skills" ""
                        label skills "p" "Eine dauerhafte Spezialisierung wählen"
                        act skills "Schützenauge · +2 Laser" (Crew.Learn 1)
                        act skills "Schirmreserve · +15 Schild" (Crew.Learn 2)
                    let story = add profile "section" "crew-story" ""
                    label story "small" "PERSÖNLICH"
                    label story "h4" pilot.Story
                    if p.Choice > 0 then
                        label story "p" (snd pilot.Choices.[p.Choice-1])
                        label story "strong" (if p.Choice = 1 then "+15 Hülle" else "+25 CR je eigenem Auftrag")
                        if id = 0 then
                            label story "h4" "Der Platz links"
                            match crew.Signal with
                            | Some 2 ->
                                label story "p" "Die Antwort kommt als Foto. Zwei sitzt am Küchentisch, den Mund voll, den Kopf schon zur Tür gedreht. »So hat er immer Platz gemacht«, steht auf der Rückseite. Claire hängt es neben die Tür."
                            | Some 3 ->
                                label story "p" "Ihr hört das Band bis zum Ende. Zwei tippt zweimal ans Mikro. Claire tippt zurück, obwohl die Aufnahme längst zu Ende ist. Beim nächsten Start antwortest du ihr."
                            | Some 1 when local && idle ->
                                label story "p" "»Silex hält sich links. Zwei macht ihr Platz.« Danach lacht er kurz. Claire spult genau dieses Stück zurück. »Deine Leute haben mir damals Platz gemacht. Weiß seine Familie noch, wie er gelacht hat?«"
                                label story "p" "»Ich hab die Adresse. Seit drei Tagen.«"
                                act story "Das Lachen seiner Familie schicken" (Crew.Share true)
                                act story "Wir behalten die Aufnahme für uns" (Crew.Share false)
                            | Some 1 -> label story "p" ("Claire hat die zweite Spur. Trefft euch nach dem Einsatz auf deiner Basis · " + station.Outpost.Name)
                            | _ when p.Choice = 1 -> label story "p" "Schick Claire allein auf »Sanitätsfähre decken«. Hol danach ihren Bericht ab. Die Besatzung hat den zweiten Kanal der Merian aufgezeichnet."
                            | _ -> label story "p" "Flieg mit Silex als Wingman nach Bochummen zum Relais Theta. Ruf sie dort mit 0 in Formation. Claire will die beiden Funkspuren im selben Abstand wie damals abspielen."
                    elif not p.Visited then label story "p" (pilot.Lead + " Sprecht danach auf deiner Basis miteinander.")
                    elif not local then label story "p" ("Gespräch bereit. Kehr zu deiner Basis zurück · " + station.Outpost.Name)
                    elif not idle then label story "p" "Gespräch bereit. Beende zuerst den Einsatz."
                    else
                        label story "p" pilot.Question
                        act story (fst pilot.Choices.[0] + " · +15 Hülle") (Crew.Answer 1)
                        act story (fst pilot.Choices.[1] + " · +25 CR je Auftrag") (Crew.Answer 2)
            roster.textContent <- ""
            roster.hidden <- contacts.Length = 1
            if not (Array.contains ui.Selected contacts) then ui.Selected <- 0
            contacts |> Array.iteri (fun index id ->
                let pilot = Crew.pilots.[id]
                let select () =
                    ui.Notice <- ""
                    (get "crew-notice").textContent <- ""
                    for j = 0 to roster.children.length-1 do
                        roster.children.[j].setAttribute("aria-pressed", if j = index then "true" else "false")
                    show id
                let b = button roster "crew-person" "" select
                b.setAttribute("aria-pressed",if id = ui.Selected then "true" else "false")
                let text = add b "span" "" ""
                label text "strong" pilot.Name
                label text "small" (status crew id))
            show ui.Selected
