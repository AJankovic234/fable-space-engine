namespace SpaceEngine

[<RequireQualifiedAccess>]
module HerrfortDiscoveries =
    let site key kind (s: CivilStations.Site) unknown fee hint report =
        { Key=key; Sector=HerrfortSites.sector; Class=kind; Source=ZoneSight (s.Name,s.Position,s.Radius)
          Unknown=unknown; LureRange=5600.; NameRange=480.; PeilRange=2700.; ExamineRange=0.
          Fee=fee; Hint=hint; Report=report }

    let garrison =
        site "hf-garnison" Landmark HerrfortSites.garrison "Gestaffelte Wohntrakte" 80
            "fünf Wohntrakte hoch über den südlichen Toren. Die Wache bittet um eine Sichtprüfung"
            "Die unteren Decks sind geräumt. In den übrigen Trakten bleibt die Notversorgung über Nacht in Betrieb."

    let places =
        [| site "hf-meridian" Find HerrfortSites.meridian "Rotierender Kontrollring" 205
               "einen Kontrollring hinter der Bastion. Bei türkisfarbenem Licht die Mittelachse durchfliegen"
               "Ihre Kennung ist bestätigt. Im Transitprotokoll fehlt ein ganzer Versorgungskonvoi."
           site "hf-west" Find HerrfortSites.array "Drei schwenkende Spiegel" 155
               "drei Antennen über der Wallader. Wenn der Kontrollring gesperrt ist, den Träger mit G aufzeichnen"
               "Das Signal kommt von drei Rettungssendern. Ihre Positionen sind jetzt beim Suchdienst."
           site "hf-kai" Find HerrfortSites.quay "Einseitig belegter Kai" 185
               "einen Sammelkai unterhalb der Tore. Im Mittelgang abbremsen und mit G die Passagierliste lesen"
               "Die Fähre lief mit 216 Menschen aus. Bei der Rückkehr hat der Kai nur die Besatzung erfasst."
           site "hf-reserve" Hazard HerrfortSites.reserve "Vier Druckbehälter" 165
               "vier Tanks östlich der Bastion. Die gelben Ventile auf der Stirnseite mit G prüfen"
               "Der Druckverlust ist auf Leitung drei begrenzt. Die Wache hat den betroffenen Tank abgeschottet."
           garrison
           site "hf-sperre" Find HerrfortSites.gate "Zwei schwenkende Wachstände" 180
               "eine blaue Fahrgasse im Westen. Das Sperrwerk längs der X-Achse durchfliegen"
               "Die Wache ließ den Konvoi durch die Versorgungsgasse ziehen. Deshalb fehlt er im Protokoll von Meridian."
           site "hf-bergung" Find HerrfortSites.rescue "Boot an einer Laufkatze" 215
               "ein Beiboot am Bergerahmen. An die leuchtende Drei heranfliegen und mit G den Flugschreiber sichern"
               "Die Fähre musste mit einem Riss in der Druckkabine umkehren. Ruf 3 hat die letzten 72 Menschen übernommen."
           site "hf-funk" Find HerrfortSites.relay "Weißer Sender über Drehantennen" 190
               "einen Richtfunkmast jenseits der Bastion. Den weißen Sender aus 320 bis 560 Metern anpeilen und G drücken"
               "Drei Landemeldungen auf dem Sanitätskanal. Jedes Boot meldet 72 Passagiere und die vollständige Besatzung."
           site "hf-lazarett" Landmark HerrfortSites.clinic "Drei Krankenflügel" 125
               "ein Lazarett über Falkenried. Auf Höhe der hellen Fenster an den Krankenflügeln vorbeifliegen"
               "Das Lazarett bestätigt die Aufnahme der Verletzten. Die übrigen Geretteten schlafen im oberen Trakt von Falkenried."
           site "hf-notstrom" Hazard HerrfortSites.power "Zwei gegenläufige Schwungräder" 205
               "zwei Notgeneratoren mit wechselnder Last. Den freien Kontakt bei Türkis mit G prüfen"
               "Die Generatoren wechseln sich ab. So bleiben die Beatmungsgeräte in Lindenhof auch bei abgeschaltetem Hauptnetz in Betrieb."
           site "hf-schacht" Find HerrfortSites.drop "Senkrechte Reihe blauer Pfeile" 195
               "einen Abwurfschacht unter den Toren. Den blauen Pfeilen von oben nach unten folgen"
               "Der Schacht ist frei. Die nächste Palette mit Sauerstoffflaschen kann zu den Sanitätsschleppern hinunter."
           site "hf-kueche" Find HerrfortSites.kitchen "Drei große Kochkessel" 150
               "eine Feldküche unter der Bastion. In der Ausgabe abbremsen und mit G den Speiseplan lesen"
               "Die Küche hat 216 zusätzliche Portionen ausgegeben. Für die Mannschaft der drei Boote steht noch Kaffee auf dem Herd."
           site "hf-register" Find HerrfortSites.register "Drei leuchtende Namenstafeln" 230
               "eine öffentliche Meldestelle. Bei freiem Kontrollring vor den Namenstafeln mit G die Listen abgleichen"
               "Alle 216 Namen stehen auf den Tafeln. Die Wache kann den Angehörigen endlich sagen, wo sie ihre Leute finden." |]
