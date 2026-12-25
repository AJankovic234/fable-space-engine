namespace SpaceEngine

/// Ein Blatt zeigt einen kurzen Austausch. Nur die gewählte Antwort verändert
/// den Spielstand. Fenster schließen, Laden und erneutes Lesen tun das nicht.
[<RequireQualifiedAccess>]
module DockDialogue =
    type State = { Page: string; Contact: string }
    type Action = Continue | Close
    type Reply = { Text: string; Next: State; Action: Action }
    type Page =
        { Label: string
          Channel: string
          Speaker: string
          Portrait: string
          Lines: (string * string) array
          Replies: Reply array }

    /// Noch kein Gespräch offen.
    let start = { Page = ""; Contact = "" }
    let afterRescue memory = { Page = "silex"; Contact = memory }
    let isRescue s = s.Page.StartsWith("silex")

    // Stabile Namen statt der Position einer Antwort in der Liste.
    let valid s =
        not (isNull (box s)) &&
        match s.Page with
        | "silex" | "silex-hand" | "silex-name" | "silex-share" | "silex-left" | "silex-done" ->
            s.Contact = "claire" || s.Contact = "vier" || s.Contact = "cut"
        | _ -> false

    let private reply text action next = { Text = text; Action = action; Next = next }

    // The pilot is already in the crew. Let the player finish this conversation
    // on a later visit without having to buy a contract or follow an errand.
    let private hangar s =
        let next page text = reply text Continue { s with Page = page }
        let finish = reply "„Bis morgen, Silex.“" Close { s with Page = "silex-done" }
        let page lines replies =
            Some { Label = "Mit Claire sprechen"; Channel = "Kestrel · Hangar 04"
                   Speaker = "Claire Curie"; Portrait = "silex"; Lines = lines; Replies = replies }
        let hand = next "silex-hand" "„Wieso hat der Jäger deine Hand erkannt?“"
        let name = next "silex-name" "„Wie heißt die Frau aus der Neun eigentlich?“"
        let share = next "silex-share" "„Für die Tour gibt’s kein Geld. Voss zahlt den Sprit.“"
        let left = next "silex-left" "„Morgen früh um sechs muss ich wieder raus.“"
        match s.Page with
        | "silex" ->
            let memory =
                match s.Contact with
                | "claire" -> "Die Frau aus der Neun wollte wissen, wie du heißt. Ich hab gesagt, Vier. Sie meint, das ist doch auch bloß eine Nummer."
                | "vier" -> "Die Frau aus der Neun lässt dir Danke sagen. Dir allein hätte sie nicht aufgemacht. Nur weil ich dich geschickt hab."
                | _ -> "Der Wachmann hat sich beim Schneiden die Hand verbrannt. Die Frau aus der Neun hat ihn verbunden. Gestern hat er sie noch eingeschlossen."
            page [| "", "Claire sitzt auf einem Hocker unter dem Flügel der Ocelot und schraubt eine Klappe fest. Ihr Gefangenenarmband liegt durchgeschnitten auf der Werkbank."
                    "Claire", "Die Martha hat gerade gefunkt. Die beiden Schwerverletzten kommen durch."
                    "Claire", memory |] [| name; hand; share |]
        | "silex-name" ->
            page [| "Claire", "Weiß ich nicht. Ich hab sie nie gefragt."
                    "Vier", "Ihr habt fünfzehn Tage lang Wand an Wand gesessen."
                    "Claire", "Die Wachen haben uns mit Nummern gerufen. Sie war zwo-eins-sieben, ich zwo-eins-sechs."
                    "", "Sie dreht das Armband um, bis die Nummer unten liegt."
                    "Claire", "Nach einer Woche hab ich sie auch so gerufen. Das ist mir erst vorhin aufgefallen." |] [| hand; share |]
        | "silex-hand" ->
            page [| "", "Claire hält den Schraubenschlüssel an der Klappe, dreht aber nicht weiter."
                    "Claire", "Das frag ich mich auch. Ich hab die Anzeige genauso gesehen wie du."
                    "Vier", "War dein Profil schon vorher im System, oder hat AETHER es dort hinterlegt?"
                    "Claire", "Ich war nie bei AETHER. Fünfzehn Tage Zelle, dann der Transport, mehr war da nicht."
                    "", "Sie schaut kurz zur offenen Kanzel."
                    "Claire", "Trotzdem wusste ich beim Reinklettern, wo die Hauptsicherung sitzt, noch bevor das Licht anging. Unterm Sitz, ganz hinten links. Wenn du dafür eine Erklärung hast, hör ich sie mir gern an." |]
                [| share; left |]
        | "silex-share" ->
            page [| "Claire", "Und bei der nächsten?"
                    "Vier", "Fracht, Geleitschutz, was gerade reinkommt. Wenn du mitfliegst, reden wir über deinen Anteil."
                    "Claire", "Die Hälfte vom Geld. Und ich red mit, wo wir hinfliegen. D’accord?"
                    "", "Sie hält dir die Hand hin. Du schlägst ein." |] [| left |]
        | "silex-left" ->
            page [| "Claire", "Bon. Dann bin ich um sechs am Schiff."
                    "Vier", "Du musst nicht gleich wieder mit."
                    "Claire", "Ich hab fünfzehn Tage auf eine Wand geguckt. Ich flieg links. Und bring Kaffee mit, hier gibt’s keinen." |] [| finish |]
        | _ -> None

    let current atKestrel s =
        if atKestrel then hangar s else None

    /// Aufnahmen des Gesprächs im Hangar: Satz, Datei, Länge in Sekunden.
    /// Wer einen Satz ändert, muss ihn neu aufnehmen. Bis dahin bleibt er stumm.
    let voiceClips =
        [| "Die Martha hat gerade gefunkt. Die beiden Schwerverletzten kommen durch.", "rescue_dock_01_claire", 3.93
           "Die Frau aus der Neun wollte wissen, wie du heißt. Ich hab gesagt, Vier. Sie meint, das ist doch auch bloß eine Nummer.", "rescue_dock_02a_claire", 5.58
           "Die Frau aus der Neun lässt dir Danke sagen. Dir allein hätte sie nicht aufgemacht. Nur weil ich dich geschickt hab.", "rescue_dock_02b_claire", 5.91
           "Der Wachmann hat sich beim Schneiden die Hand verbrannt. Die Frau aus der Neun hat ihn verbunden. Gestern hat er sie noch eingeschlossen.", "rescue_dock_02c_claire", 6.47
           "Weiß ich nicht. Ich hab sie nie gefragt.", "rescue_dock_03_claire", 2.52
           "Ihr habt fünfzehn Tage lang Wand an Wand gesessen.", "rescue_dock_04_vier", 2.35
           "Die Wachen haben uns mit Nummern gerufen. Sie war zwo-eins-sieben, ich zwo-eins-sechs.", "rescue_dock_05_claire", 4.98
           "Nach einer Woche hab ich sie auch so gerufen. Das ist mir erst vorhin aufgefallen.", "rescue_dock_06_claire", 4.40
           "Das frag ich mich auch. Ich hab die Anzeige genauso gesehen wie du.", "rescue_dock_07_claire", 3.22
           "War dein Profil schon vorher im System, oder hat AETHER es dort hinterlegt?", "rescue_dock_08_vier", 4.48
           "Ich war nie bei AETHER. Fünfzehn Tage Zelle, dann der Transport, mehr war da nicht.", "rescue_dock_09_claire", 4.80
           "Trotzdem wusste ich beim Reinklettern, wo die Hauptsicherung sitzt, noch bevor das Licht anging. Unterm Sitz, ganz hinten links. Wenn du dafür eine Erklärung hast, hör ich sie mir gern an.", "rescue_dock_10_claire", 9.91
           "Und bei der nächsten?", "rescue_dock_11_claire", 1.10
           "Fracht, Geleitschutz, was gerade reinkommt. Wenn du mitfliegst, reden wir über deinen Anteil.", "rescue_dock_12_vier", 4.93
           "Die Hälfte vom Geld. Und ich red mit, wo wir hinfliegen. D’accord?", "rescue_dock_13_claire", 3.68
           "Bon. Dann bin ich um sechs am Schiff.", "rescue_dock_14_claire", 2.29
           "Du musst nicht gleich wieder mit.", "rescue_dock_15_vier", 1.86
           "Ich hab fünfzehn Tage auf eine Wand geguckt. Ich flieg links. Und bring Kaffee mit, hier gibt’s keinen.", "rescue_dock_16_claire", 5.45
           "Wieso hat der Jäger deine Hand erkannt?", "rescue_dock_q1_vier", 2.38
           "Wie heißt die Frau aus der Neun eigentlich?", "rescue_dock_q2_vier", 2.76
           "Für die Tour gibt’s kein Geld. Voss zahlt den Sprit.", "rescue_dock_q3_vier", 3.55
           "Morgen früh um sechs muss ich wieder raus.", "rescue_dock_q4_vier", 3.19
           "Bis morgen, Silex.", "rescue_dock_q5_vier", 1.59 |]

    /// Was auf einer Seite zu hören ist: erst die gewählte Antwort, dann Zeile für Zeile.
    let spoken (answer: string) (page: Page option) =
        [| if answer <> "" then yield "Vier", answer.Trim('„', '“')
           match page with
           | Some p -> yield! p.Lines
           | None -> () |]
        |> Array.choose (fun (who, text) ->
            voiceClips
            |> Array.tryFind (fun (line,_,_) -> line = text)
            |> Option.map (fun (_,id,seconds) -> who, id, seconds))
