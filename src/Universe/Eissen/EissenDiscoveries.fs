namespace SpaceEngine

[<RequireQualifiedAccess>]
module EissenDiscoveries =
    let places =
        let site key kind (s: CivilStations.Site) unknown fee hint report =
            { Key=key; Sector=EissenSites.sector; Class=kind; Source=ZoneSight (s.Name,s.Position,s.Radius)
              Unknown=unknown; LureRange=5700.; NameRange=490.; PeilRange=2700.; ExamineRange=0.
              Fee=fee; Hint=hint; Report=report }
        [| site "ei-gaerten" Find EissenSites.gardens "Fünf Glaskuppeln" 145
               "einen Druckabfall in den Eisgärten. An den Kuppeln abbremsen und mit G die Luftwerte lesen"
               "Die vierte Kuppel verliert Sauerstoff. Die Gärtner haben die Schleuse geschlossen und bringen die Setzlinge ins Nachbarbecken."
           site "ei-pumpe" Find EissenSites.pump "Zwei Laufräder" 185
               "Schwingungen an Pumpe drei. Bei der Entlastung mit G den Rücklauf unter den Laufrädern prüfen"
               "Ilka Tamm hat die Messung bestätigt. Eis im Rücklauf belastet das Lager. Die Nachtschicht taut die Leitung auf."
           site "ei-spalt" Find EissenSites.fissure "Zwei getrennte Schollen" 180
               "eine Verschiebung am Gletscherspalt. Zwischen den türkisfarbenen Messleisten durchfliegen"
               "Seit der letzten Schicht sind die Schollen elf Meter näher gerückt. Die Eisernter passieren die Engstelle jetzt einzeln."
           site "ei-winter" Landmark EissenSites.winter "Beleuchtete Wohndecks" 80
               "Licht im alten Winterquartier. Zur Sichtprüfung an die Wohndecks heranfliegen"
               "Hier überwinterte die erste Bohrmannschaft. Heute hält die Leitstelle zwei Decks für gestrandete Besatzungen warm."
           site "ei-sonne" Find EissenSites.collector "Goldene Spiegelflächen" 165
               "einen Leistungsabfall am östlichen Kollektor. Die helle Empfangsspitze anvisieren und mit G messen"
               "Drei Spiegel tragen eine dünne Eisschicht. Bis zur Reinigung bezieht das Winterquartier Strom aus der Reserve."
           site "ei-druck" Find EissenWorks.compressor "Zwei laufende Turbinen" 195
               "ein Pfeifen im Weststrang. Bei Hochdruck aus 370 bis 510 Metern mit G messen"
               "Der Ton kommt vom Einlass der hinteren Turbine. Ein loses Sieb schlägt gegen das Gehäuse. Beim nächsten Druckabfall tauscht die Schicht es aus."
           site "ei-saege" Find EissenWorks.saw "Zwei gezahnte Scheiben" 240
               "schiefe Schnittkanten. Bei Entlastung der türkisen Spur zwischen den Sägeblättern folgen"
               "Die obere Welle läuft drei Fingerbreit zu tief. Die nächste Scholle bleibt am Haken, bis die Lager neu ausgerichtet sind."
           site "ei-speicher" Find EissenWorks.storage "Drei isolierte Tanks" 105
               "freie Vorräte am Wärmespeicher. Mit G am goldenen Anschluss Ersatzteile oder bei Entlastung Zellen übernehmen"
               "Der Speicher hält die Leitungen jetzt aus eigener Kraft warm. Die Schicht hat dir den Rest ihrer Reserve überlassen."
           site "ei-ventile" Find EissenWorks.condenser "Zwei Reiftrichter" 275
               "einen Verlust am Kondensatfänger. Bei derselben Entlastung beide Ventile in der angezeigten Reihenfolge mit G prüfen"
               "Beide Trichter liefern gleich viel Wasser. Erst hinter dem zweiten Ventil fehlt ein Viertel. Die Kolonne gräbt den Abzweig frei."
           site "ei-schacht" Find EissenIce.shaft "Ein Loch im Packeis" 210
               "einen zugewachsenen Bohrkanal. Zwischen den Leuchtstäben senkrecht durch den Schacht fliegen"
               "Die Mitte ist frei. Am Rand hängt noch das alte Bohrgestänge. Raureif gibt den Schacht für die kleinen Schlepper frei."
           site "ei-warte" Find EissenIce.observatory "Ein leuchtender Äquator" 280
               "eine Abweichung im Magnetfeld. Auf Höhe des Leuchtrings im Abstand von 315 bis 500 Metern einen Halbkreis fliegen"
               "Der Ausschlag wandert mit der Scholle unter der Warte. Im Eis steckt der eiserne Kiel eines alten Leichters. Die Lotsen haben die Peilung berichtigt."
           site "ei-kaja" Find EissenIce.kaja "Ein weißes Notsignal" 230
               "einen festgefrorenen Eisernter. Am Bug abbremsen und den weißen Notanschluss drei Sekunden anvisieren"
               "Kajas Funk läuft wieder. Vier Leute warten im warmen Steuerhaus. Die Nansen hat ihre Position und bringt eine Schleppleine."
           site "ei-prismen" Find EissenIce.prisms "Drei schillernde Spitzen" 205
               "wandernde Reflexe über dem Nordfeld. Die goldene Spitze ins Fadenkreuz nehmen und mit G messen"
               "Die Nadeln lenken das Licht genau ins Fenster der Nachtschicht. Auf Raureif bekommt der Schlafsaal endlich einen zweiten Laden." |]
