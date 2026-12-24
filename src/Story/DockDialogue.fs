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
        let name = next "silex-name" "„Was ist mit der Frau aus der Neun?“"
        let share = next "silex-share" "„Zwölftausend für den Kahn. Weißt du, was wir kriegen?“"
        let left = next "silex-left" "„Wie sieht’s morgen bei dir aus?“"
        match s.Page with
        | "silex" ->
            let memory =
                match s.Contact with
                | "claire" -> "Die aus der Neun hat mir ihre Decke gegeben. Ich soll sie dir vorbeibringen. Für den Lüfter."
                | "vier" -> "Die aus der Neun will dir was beibringen. Hat zweimal auf die Bettkante geklopft und gesagt, so geht das."
                | _ -> "Der Wachmann hat sich beim Aufschneiden die Hand verbrannt. Sie hält ihm jetzt das Eis drauf. Vorhin hat er sie noch eingeschlossen."
            page [| "", "Claire hat sich einen Hocker unter den Flügel der Ocelot gezogen. Das Armband liegt in zwei Stücken auf der Werkbank."
                    "Claire", memory |] [| name; hand; share |]
        | "silex-name" ->
            page [| "Vier", "Und? Wie heißt sie?"
                    "Claire", "Keine Ahnung."
                    "Vier", "Ihr habt jede Nacht miteinander geredet."
                    "Claire", "Ja. Durch ’ne Wand. Gestern hab ich versucht, ihr beizubringen, wie man mit den Zähnen pfeift."
                    "", "Von der Krankenstation kommt ein kurzer, schiefer Pfiff."
                    "Claire", "Wird besser." |] [| hand; share |]
        | "silex-hand" ->
            page [| "Vier", "Eine Gefangene legt die Hand auf den Leser und kriegt scharfe Waffen?"
                    "", "Claire wischt sich den Ölrand vom Daumen. Dann noch einmal."
                    "Claire", "Der Schalter für die Sicherung ist unterm Sitz. Ganz hinten links."
                    "Vier", "Und?"
                    "Claire", "Ich hab den im Dunkeln gefunden." |]
                [| next "silex-share" "„Okay. Ich frag dich ein andermal.“"; left |]
        | "silex-share" ->
            page [| "Vier", "Kein Kahn am Haken, kein Bergelohn."
                    "Claire", "Halbe-halbe?"
                    "Vier", "Gern. Ich hab sogar passend."
                    "", "Sie hält die Hand auf. Du schlägst ein."
                    "Claire", "Gilt auch, wenn wir mal was verdienen." |] [| left |]
        | "silex-left" ->
            page [| "Claire", "Um sechs. Ich flieg links."
                    "Vier", "Du weißt doch gar nicht, wo ich hinwill."
                    "Claire", "Doch. Erst mal Kaffee holen. Hier ist keiner." |] [| finish |]
        | _ -> None

    let current atKestrel s =
        if atKestrel then hangar s else None
