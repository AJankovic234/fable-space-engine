namespace SpaceEngine

open System

/// F7 gibt eine Spur vor. Die eigentliche Arbeit bleibt bei den vorhandenen
/// Flugregeln und Hafenaufträgen, auch wenn sie schon vor dem Funkspruch erledigt wurde.
[<RequireQualifiedAccess>]
module Adventures =
    type Branch =
        { Label: string; Place: DiscoveryPlace; Brief: string; Job: SectorPoi.Site; Outcome: string }
    type Story =
        { Name: string; Intro: string; Clue: string; Decision: string
          First: DiscoveryPlace; Second: DiscoveryPlace; Aid: Branch; Run: Branch }
    let private place key = Discovery.byKey key |> Option.get
    let private route name first intro second clue decision aid run =
        let path (label,key,brief,id,result) =
            { Label=label; Place=place key; Brief=brief; Job=SectorPoi.sites.[id]; Outcome=result }
        { Name=name; Intro=intro; Clue=clue; Decision=decision
          First=place first; Second=place second; Aid=path aid; Run=path run }

    let stories =
        [| route "Der dreizehnte Mann" "gs-alte-hoffnung"
               "Auf der stillgelegten Zeche brennt die Lampe deines Vaters. Er hat sie vor zwölf Jahren der Grubenwehr geschenkt."
               "gs-letzte-schicht" "Im Licht der Lampe steckt ein Schichtzeichen. Die Signalmasten sollten die Antwort kennen."
               "Ein alter Förderkorb hängt fest. Die Winde hält noch eine Fahrt. Holst du den Mann heraus oder bringst du die Ersatzwinde zur Schachtöffnung?"
               ("Den Steiger bergen","gs-sohle-dreizehn","Finde die zwölf Bojen tief unter Kestrel. Prüfe den Schacht in ihrer Mitte, bevor du die Grubenwehr rufst.",44,"Der Steiger steigt mit einer öligen Lampe aus. Drinnen steckt noch der Zettel deines Vaters. Die Grubenwehr übernimmt deine Reparaturen.")
               ("Die Winde einfliegen","gs-kumpel-anton","Such das halbfertige Gerippe des Erzleichters hinter den Toren. Dort hängt noch eine passende Winde.",45,"Die neue Winde hebt den Korb samt Steiger und Werkzeug. Am Förderturm leuchten zum ersten Mal alle dreizehn Lampen.")
           route "Die letzte Marke" "of-platz-38"
               "An Platz 38 hängt nach Schichtende noch eine Messingmarke. Niemand will den Ofen löschen, solange ihr Besitzer fehlt."
               "of-dritte-lunge" "Am Ring klebt heller Filterstaub. Hinter der Filterwand ist eine Wartungskammer."
               "Der Filterwart lebt. Die Rauchschleuse klemmt. Hältst du ihm die Luftleitung offen oder lotst du den Löschzug durch den Funkenregen?"
               ("Luft für den Filterwart","of-loeschdepot","Flieg zwischen die Düsen unter den vier Löschflaschen. Starte die Pumpe mit G, damit der Wart Luft bekommt.",48,"Der Wart kommt auf eigenen Beinen heraus und hängt die Marke ab. Seine Schicht hält dir einen Platz in der Werkstatt frei.")
               ("Dem Löschzug voraus","of-waage","Der Löschzug ist schwer. Flieg zur Probe in einem Zug durch beide Portale der Hüttenwaage.",49,"Der Löschzug folgt deinem Kurs. Die Kammer ist frei und Platz 38 bekommt die erste saubere Schicht seit Wochen.")
           route "Die Stimme im Zwischenraum" "ew-ring"
               "Jede zwölfte Wiederholung endet mit einem leisen Atemzug. Am Stimmenring bittet eine Frau um Funkstille."
               "ew-muschel" "Das Geräusch ist live. Der Trichter der Muschel kann die Richtung noch einmal eingrenzen."
               "Zwei Schiffe teilen eine Kennung. Der Rettungsdienst sieht nur eines. Willst du die zweite Besatzung abholen oder beide Kennungen getrennt senden?"
               ("Die zweite Crew holen","ew-kai","Halte dich sechs Sekunden ohne G zwischen den Schubdüsen auf. Bleib bis 59 m an der Mitte und höchstens 10 m/s schnell, um die Liste zu schützen.",36,"Juno zählt neun Atemmasken statt vier. Die Flößer geben deiner Maschine fortan freie Werkstattzeit.")
               ("Den Doppelruf trennen","ew-faehre","Flieg beide Pontons der Pfandfähre an. Kopiere über jedem Deck mit G aus höchstens 51 m einen Frachtbrief.",37,"Die Echogasse trägt beide Namen bis zur Leitstelle. Zwei Schlepper melden unabhängig voneinander die sichere Heimkehr.")
           route "Kielnummer 412" "kb-zaehlhof"
               "Eine ausgemusterte Werftdrohne hat soeben für einen fabrikneuen Kiel unterschrieben. Im Zählhof steht sie noch im Regal."
               "kb-risspruefung" "Ihre Nummer steht auf vier Prüfplatten. Eine davon klingt beim Anschlagen hohl."
               "Der Riss liegt unter dem Schlepper der Prüferin. Stützt du den Bug oder führst du den ganzen Stapellauf am Schadteil vorbei?"
               ("Den Bug abfangen","kb-druckprobe","Die Haltebacken brauchen einen Druckwert. Flieg durch das offene Schott der Prüfkugel zum Kern.",56,"Neptun spannt die Haltebacken um den Bug. Die Prüferin vermerkt deine Kennung auf der Freiliste der Werft.")
               ("Den Stapellauf umlenken","kb-lot","Richte die drei Prismen der Richtbank so aus, dass ihr Strahl den Kielsensor trifft.",57,"Die Rümpfe gleiten in deiner Spur am Sperrbock vorbei. Kiel 412 bleibt zur Beweissicherung in der Halle.")
           route "Eine Sekunde für Sera" "th-wald"
               "Das Gitter hört einen Notruf genau eine Sekunde vor seiner Aussendung. Sera bittet dich, die Schüsseln zu prüfen."
               "th-spiegel" "Die Stimme kommt von einem alten Band. Auf der Rückseite läuft eine zweite Zeitspur."
               "Im nächsten Puls verschwindet das Signal. Willst du den Kliniksender stützen oder die fehlende Sekunde durch das Gitter tragen?"
               ("Die Klinik verbinden","th-klinik","Bleib am Klinikring drei Sekunden lang unter 10 m/s. Die Sanitäter nutzen deine Rumpfprüfung für den Verbindungsaufbau.",40,"Das Krankenbett am anderen Ende meldet einen stabilen Puls. Die Klinik stellt dir ihren Reparaturdienst zur Verfügung.")
               ("Die Zeitlücke treffen","th-lauf","Flieg mit gleichmäßigem Schub durch die drei Uhren. Die Abstände zwischen den Durchflügen müssen übereinstimmen.",41,"Für eine Sekunde schweigen alle Uhren. Seras Warnung erreicht jede einzelne Antenne vor der nächsten Entladung.")
           route "Drei Boote im Schatten" "hf-funk"
               "Aus der Finsternis kommen drei dünne Trägersignale. Der Konvoi meldet 216 Menschen zu wenig."
               "hf-bergung" "Der Rahmen hat die Kennung von Ruf 3 gelesen. Das letzte Boot hat ein zweites im Schlepp."
               "Die Begleitung will eine freie Schneise. Lindenhof braucht eine ruhige Verbindung zu den Verletzten. Wen unterstützt du?"
               ("Lindenhof zuarbeiten","hf-lazarett","Halte dich 330 bis 475 m von der Mitte des Lazaretts entfernt. Flieg auf Höhe der hellen Fenster.",33,"Die Trage meldet alle Patienten an Deck. Der Sanitätsdienst setzt deine Kennung auf die Reparaturliste.")
               ("Den Eskortkurs öffnen","hf-sperre","Flieg zwischen den Wachständen mittig durch die blaue Gasse. Die Eskortjäger warten auf die Freigabe.",34,"Die Jäger sichern deine Linie durch die Finsternis. Die Garnison zählt 216 Neuankömmlinge.")
           route "Kajas letzte Scholle" "ei-kaja"
               "Der Eisernter Kaja steckt fest. Über dem Bug blinkt das Notlicht der vierköpfigen Besatzung."
               "ei-warte" "Kaja meldet Metall unter dem Eis. Ein halber Umlauf an der Magnetwarte verrät die Richtung des Kiels."
               "Unter Kaja bricht die Scholle auf. Gibst du der Nansen eine ruhige Schleppverbindung oder suchst du den kurzen Weg durch das Eis?"
               ("Die Schleppleine halten","ei-winter","Prüfe am Winterquartier aus höchstens 420 m, ob für Kajas Besatzung noch Licht brennt.",28,"Die Leine spannt sich. Vier vereiste Helme liegen vor der Tür des Winterquartiers. Raureif flickt deinen Rumpf bei jeder Landung.")
               ("Den Eisweg vorfliegen","ei-schacht","Flieg senkrecht durch den Polarschacht. Zwischen den türkisfarbenen Leisten ist Platz für den Schleppzug.",30,"Die Schlepper folgen deiner Spur. Kaja bringt sogar das Bohrgestänge zurück. Die Schicht zahlt dir den Finderlohn.")
           route "Die leere Halterung" "dm-kapseln"
               "Drei Rettungskapseln, vier Halterungen. Im Register der Letzten Leine fehlt der Name von Boot drei."
               "dm-westwind" "Der Abwurf ist im Ladeplan der Westwind vermerkt. Die Spanten tragen noch die Kennung."
               "Boot drei treibt zwischen den Scherben. Willst du am Boot bleiben oder eine sichere Gasse für die großen Schlepper legen?"
               ("Beim Boot bleiben","dm-boot","Folge dem weißen Blitz. Bremse auf unter 8 m/s und bestätige die Kennung von Boot drei mit G aus höchstens 210 m.",14,"Die Druckglocke öffnet sich von innen. Der Bootsführer hat den Schlüssel zur Reparaturbucht für dich dagelassen.")
               ("Die Gasse sichern","dm-speicher","Visiere im Flugschreiberlabor den orangefarbenen Speicher an und lies den letzten Kurs mit G aus.",20,"Der Schlepper erreicht Boot drei vor der nächsten Trümmerwelle. Die Westwind hat wieder einen vollständigen Abwurfbericht.")
           route "Das falsche Feuer" "bf-wache"
               "Auf der Nordwache brennt das Licht. Eine zweite Wache antwortet aus einem Stück Nebel, in dem niemand wohnt."
               "bf-sender" "Beide Lichter senden dieselbe Lotsennummer. Die zweite Schüssel verrät sich durch einen Doppelpuls."
               "Lotte ist der falschen Nummer gefolgt. Hältst du ihre Verbindung oder bringst du die richtige Folge zu den Lotsen?"
               ("Lotte nach Hause holen","bf-lotte","Bleib vier Sekunden innerhalb von 135 m am Heck der Fähre und halte deine Geschwindigkeit unter 12 m/s.",24,"Lotte läuft mit kalten Triebwerken am Seil ein. Die Wacht bietet dir freie Reparaturzeit im Nebelhafen an.")
               ("Die Feuer neu setzen","bf-staffel","Flieg in höchstens 18 Sekunden durch die drei Rauten der Nebelstaffel. Beginne an einem der beiden Enden.",27,"Drei Feuer gehen in der richtigen Reihenfolge an. Die Lotsen finden Lotte und streichen den falschen Kurs.")
           route "Unter Verschluss" "nm-speicher-iv"
               "Im Zollspeicher liegt ein versiegeltes Frachtbuch. Die letzte Seite nennt einen Unfall, der laut Kontor nie passiert ist."
               "nm-sperrwerk" "Die Uhr am Sperrwerk blieb beim Aufprall stehen. Vergleiche die Marken an den Pfeilern."
               "Der Lotse wartet im Schlepper. Holst du ihn als Zeugen zurück oder bringst du das Buch vor Torschluss zum Hafenrat?"
               ("Den Zeugen abholen","nm-schleuse","Halte dich drei Sekunden in der Mitte der Kammerschleuse auf, bis der Druckausgleich abgeschlossen ist.",52,"Der Lotse sagt vor dem Hafenrat aus. Die Schlepperwache übernimmt künftig die Arbeit an deiner Außenhaut.")
               ("Das Frachtbuch zustellen","nm-kranallee","Halte dich unter dem blinkenden Kran 2,5 Sekunden lang innerhalb von 58 m. Flieg dabei höchstens 14 m/s schnell.",53,"Die letzte Seite landet rechtzeitig auf dem Ratstisch. Noch am Abend erhalten die Familien ihren ausstehenden Lohn.")
           route "Der stille Siegelbruch" "mw-friedenshalle"
               "Eine Vertragsrolle aus dem Innenhof trägt zwei widersprüchliche Siegel. Die Friedenshalle bittet um ruhige Prüfung."
               "mw-zwinger" "Die zweite Prägung stammt aus den alten Akten der Bastion Zwinger am Nordostwall."
               "Ein Kurier will das fehlende Siegel am Nordtor abgeben. Holst du ihm das Geleit oder eichst du zuerst die Aquädukt-Linie?"
               ("Das Geleit sichern","mw-budden","Warte im Geläut fünf Sekunden lang mit kalten Waffen am Buddenturm.",60,"Der Kurier erreicht die Halle unbeschadet. Das Stift hält dir künftig eine ruhige Liegekammer frei.")
               ("Den Kanalweg eichen","mw-ueberwasser","Durchfliege bei Schauer ohne Nachbrenner alle drei Aquädukt-Bögen von Überwasser.",61,"Der neue Kurs führt die Boten trocken unter dem Schauer hindurch. Die Urkunde trifft vor dem Glockenschlag ein.") |]

    // Drei stabile Werte je System. 0 = Spur, 1 = Hilfe, 2 = Zeitflug.
    let code sector path = sector * 3 + path
    let sectorOf id = id / 3
    let pathOf id = id % 3
    let branch id =
        let story = stories.[sectorOf id]
        if pathOf id = 1 then story.Aid else story.Run
    let ending (log:SectorPoi.Log) sector =
        log.Endings |> Option.bind (Array.tryFind (fun id -> sectorOf id = sector))
    let active (log:SectorPoi.Log) sector =
        log.Adventure |> Option.filter (fun id -> sectorOf id = sector)
    let reward id = if pathOf id = 1 then 320 else 680
    let repair log sector hull maximum =
        if ending log sector = Some (code sector 1) then min 15. (max 0. (maximum-hull)) else 0.

    type Stage = Search of int * DiscoveryPlace | Choose | Service of SectorPoi.Site | Finale
    let stage log id =
        let story = stories.[sectorOf id]
        let needed p = Discovery.stage p <> DiscoveryStage.Examined
        if needed story.First then Search (1,story.First)
        elif needed story.Second then Search (2,story.Second)
        elif pathOf id = 0 then Choose
        else
            let b = branch id
            if needed b.Place then Search (3,b.Place)
            elif not (SectorPoi.doneAt log b.Job) then Service b.Job
            else Finale

    let stepNumber = function Search (i,_) -> i | Choose -> 3 | Service _ -> 4 | Finale -> 5
    let description id step =
        let story = stories.[sectorOf id]
        match step with
        | Search (1,_) -> story.Intro
        | Search (2,_) -> story.Clue
        | Choose -> story.Decision
        | Search _ -> (branch id).Brief
        | Service job -> "Erledige den Hafenauftrag bei " + job.Name + ". Danach beginnt das letzte Manöver."
        | Finale when pathOf id = 1 -> "Halte die weiße Rettungskapsel 4 s im Fadenkreuz. Bleib 65–195 m entfernt und unter 12 m/s."
        | Finale -> "Flieg durch vier Leuchtringe. Am ersten Ring beginnt die Zeit. Bei Ablauf kannst du dort erneut starten."

    // Ein Zeitflug oder Funkkontakt läuft nur während des aktiven Anflugs.
    let mutable private gate = 0
    let mutable private elapsed = 0.
    let reset () =
        gate <- 0
        elapsed <- 0.
    let limit sector = 22. - float (sector % 4) * 2.
    let private v x y z = Vec3(x,y,z)
    let private tracks =
        stories |> Array.mapi (fun i s ->
            let start = s.Run.Job.Position
            let dir = Vec3.normalize (Universe.sectors.[i].Outpost.Position - start)
            let right = Vec3.normalize (Vec3.cross dir Vec3.up)
            let up = Vec3.cross right dir
            let side = if i%2 = 0 then 1. else -1.
            let mark f x y = start + dir*f + right*(side*x) + up*y
            [|mark 290. 0. 0.;mark 640. (85.+float i*9.) 45.
              mark 1030. -65. (if i%3=0 then -175. else 155.);mark 1440. 0. 0.|],dir)
    let course sector = tracks.[sector]
    let pod sector time =
        let s = stories.[sector]
        s.Aid.Job.Position + v (32.*sin(time*0.18)) 206. (28.*cos(time*0.18))
    let currentGate () = gate
    let hint id =
        if pathOf id = 1 then sprintf "65–195 m · unter 12 m/s · anvisieren %.1f/4 s" elapsed
        elif gate = 0 then sprintf "Ring 1/4 · Zeitflug über %d s starten" (int (limit (sectorOf id)))
        else sprintf "Ring %d/4 · noch %.1f s" (gate+1) (max 0. (limit (sectorOf id)-elapsed))

    let private crosses (a:Vec3) (b:Vec3) centre axis =
        let u,w = Vec3.dot (a-centre) axis,Vec3.dot (b-centre) axis
        if (u < 0.) = (w < 0.) then false
        else Vec3.distanceSq (Vec3.lerp a b (u/(u-w))) centre <= 78.*78.

    type Result = Waiting | Signal of string | Finished of SectorPoi.Log * int
    let update log sector previous player forward speed time dt =
        match active log sector with
        | Some id when stage log id = Finale && (ending log sector).IsNone ->
            let finish () =
                reset ()
                let ids = Array.append (defaultArg log.Endings [||]) [|id|]
                Finished ({log with Adventure=None; Endings=Some ids},id)
            if pathOf id = 1 then
                let delta = pod sector time - player
                let d = Vec3.length delta
                let good = d >= 65. && d <= 195. && speed < 12. && Vec3.dot delta forward >= 0.97*d
                elapsed <- if good then elapsed + dt else 0.
                if elapsed >= 4. then finish () else Waiting
            else
                let points,axis = course sector
                if gate > 0 then elapsed <- elapsed+dt
                if elapsed > limit sector then
                    reset ()
                    Signal "Zeit abgelaufen · Am ersten Ring beginnt ein neuer Versuch"
                elif crosses previous player points.[gate] axis then
                    gate <- gate+1
                    if gate = points.Length then finish () else Signal (hint id)
                else Waiting
        | _ -> Waiting
