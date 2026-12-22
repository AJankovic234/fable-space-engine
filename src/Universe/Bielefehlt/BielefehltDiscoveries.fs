namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module BielefehltDiscoveries =
    let places =
        [| rimSite RimSites.bielefehlt "bf-wache" Landmark RimSites.lighthouse "Drehendes Leuchtfeuer" 80
               "Licht in der nördlichen Feuerwache. Bitte nach den Wohnfenstern sehen"
               "Alle Wohnfenster sind hell. Die Lotsen haben die Mannschaft eines gestrandeten Kühlpendels aufgenommen."
           rimSite RimSites.bielefehlt "bf-sender" Find RimSites.transmitter "Breite Schüssel im Nebel" 175
               "einen zweiten Sender hinter der Wacht. Die Spitze der Schüssel anpeilen und beim Doppelpuls G drücken"
               "Die Stimme auf dem Band gehört Wim Aders. Jemand hat seine Kursansage vor eine Zahlungsaufforderung geschnitten."
           rimSite RimSites.bielefehlt "bf-gabel" Find RimSites.fork "Zwei Bakengassen" 190
               "eine gefälschte Spur. Durch die Gasse mit dem einzelnen Blitz fliegen"
               "Die Peilung stimmt mit dem freien Kurs der Wacht überein. Das Zollfeuer gibt die Messung an alle ankommenden Schiffe weiter."
           rimSite RimSites.bielefehlt "bf-archiv" Find BielefehltHarbor.archive "Goldene Leselinse" 185
               "eine alte Aufnahme im Lotsenarchiv. In der Sendepause die goldene Linse anpeilen und mit G lesen"
               "Hier ist die ungekürzte Ansage. Aders nennt den Kurs und bittet die Frachter, ihn kostenlos weiterzugeben."
           rimSite RimSites.bielefehlt "bf-kai" Find BielefehltHarbor.quay "Überdachte Messbucht" 150
               "eine fremde Kennung am Prüfkai. Zwischen den Scannern abbremsen und mit G das Register abgleichen"
               "Drei Schiffe fahren mit derselben Lotsennummer. Die echte Barkasse liegt seit Wochen zur Reparatur am Kai."
           rimSite RimSites.bielefehlt "bf-spindel" Landmark BielefehltHarbor.spindle "Ein Gürtel aus warmen Fenstern" 120
               "einen Stromausfall im Wohngebiet. Auf Höhe der hellen Fenster seitlich an der Spindel vorbeifliegen"
               "Die unteren Decks sind dunkel. Die Familien haben ihre Betten nach oben gebracht. Dort reicht der Strom zum Heizen."
           rimSite RimSites.bielefehlt "bf-gas" Find BielefehltHarbor.gasworks "Zwei farbige Anschlüsse" 115
               "eine freie Lieferung am Leuchtgaswerk. Mit G am weißen Anschluss Sauerstoff oder am gelben Zellen übernehmen"
               "Die Lieferung ist quittiert. Der andere Posten ist für den Nachtdienst der Lotsen zurückgelegt."
           rimSite RimSites.bielefehlt "bf-staffel" Find BielefehltSites.relay "Drei versetzte Rauten" 260
               "eine Lücke in der Nebelkarte. Die drei Rauten in achtzehn Sekunden der Reihe nach durchfliegen"
               "Die Messungen ergeben eine freie Passage unter der Staubbank. Die Pendler können die nächste Schicht wieder selbst anfliegen."
           rimSite RimSites.bielefehlt "bf-zoll" Find BielefehltSites.customs "Zwei baugleiche Kassen" 215
               "eine Kopie unserer Zollstelle. Diesmal brauchen wir den roten Doppelblitz. Den blinkenden Kopf mit G auslesen"
               "Das Geleitgeld geht an einen privaten Schlepper. Die Wacht hat seine Quittungen an die betroffenen Frachter geschickt."
           rimSite RimSites.bielefehlt "bf-lotte" Find BielefehltSites.ferry "Weißer Notblitz am Heck" 200
               "eine Fähre mit Triebwerksausfall. Am Heck vier Sekunden lang die Funkverbindung halten"
               "Lottes Kapitän hat unseren Kurs empfangen. Mit dem verbliebenen Antrieb schafft er es bis zum Prüfkai."
           rimSite RimSites.bielefehlt "bf-auge" Find BielefehltSites.eye "Zwei leuchtende Blenden" 190
               "eine Verschiebung der Nebelfront. Durch beide Blenden zielen und mit G die Linse ablesen"
               "Die Staubbank zieht nach Norden. Die Frühschicht verlegt die Reihe der Warnbaken um achthundert Meter."
           rimSite RimSites.bielefehlt "bf-qualle" Landmark VeilLife.jelly "Ein atmender Schirm" 190
               "ein Leuchten zwischen langen Fäden unterhalb des Archivs. Drei Sekunden unter der Glocke treiben lassen"
               "Das Zeug an der Außenhaut wird fest. Die Qualle klebt sogar Risse zu. Unter ihrer Glocke kannst du die Hülle ausbessern."
           rimSite RimSites.bielefehlt "bf-zug" Wanderer VeilLife.shoal "Wandernde grüne Funken" 235
               "eine Spur lebender Lichter über der Feuerwache. Vier Sekunden mit dem vordersten Tier fliegen"
               "Die Tiere halten genau 29 Meter pro Sekunde. Die Lotsen haben sich bei ihnen den Abstand für ihre Kolonnen abgeschaut."
           rimSite RimSites.bielefehlt "bf-kern" Hazard VeilLife.vortex "Splitter im Sog eines schwarzen Kerns" 225
               "einen Strudel hinter dem Fremdsender. Seitlich einfliegen und eine Vierteldrehung mitnehmen"
               "Der Gleiter hat den Kurs geändert, obwohl die Düsen aus waren. Im äußeren Strom kannst du wenden. Mit der Bremse kommst du wieder frei."
           rimSite RimSites.bielefehlt "bf-klang" Landmark VeilLife.chimes "Drei tönende Spitzen" 210
               "drei Töne tief unter dem Nebelauge. Die leuchtenden Spitzen nacheinander anpeilen und mit G antworten"
               "Der dritte Ton schwingt in den Waffenspulen weiter. Spiel die Folge noch einmal, wenn du zwanzig Sekunden Overdrive brauchst."
           rimSite RimSites.bielefehlt "bf-segel" Landmark VeilSpace.sail "Vier goldene Segel" 175
               "einen Ionenwind hoch über der Lotsengabel. Mit dem Lauflicht durch die Segel fliegen"
               "Der Störsender dreht den Wind bei jedem Sendebeginn um. Wer sich vom Licht tragen lässt, spart den Schub. Bremsen nimmt dich aus dem Strom."
           rimSite RimSites.bielefehlt "bf-mare" Landmark VeilSpace.ghost "Drei Projektoren im Dunkeln" 215
               "ein Schiff, das nur während der Störsendung zu sehen ist. Bis zum Verblassen im Laderaum bleiben"
               "Das ist die Mare vor ihrem letzten Sprung. Beim Erlöschen des Bildes entladen sich die Projektoren in deinen Schild. Das klappt bei jeder Sendung."
           rimSite RimSites.bielefehlt "bf-nacht" Landmark VeilSpace.night "Violette Spirale" 165
               "einen Riss am Westrand. In der Mitte abbremsen und mit G ans andere Ende des Nebels springen"
               "Die Mare ist hier verschwunden. Ihr letzter Funkspruch kam zehn Kilometer weiter östlich an. Der violette Riss trägt dich zur Lichtfalte."
           rimSite RimSites.bielefehlt "bf-licht" Landmark VeilSpace.dawn "Fünf helle Wirbelarme" 185
               "ein zweites Ende des Risses im Osten. Mit mindestens 45 Metern pro Sekunde durch die helle Mitte fliegen"
               "Hier kam die Mare wieder heraus. Die Besatzung hat den Rückweg markiert. Im Zentrum abbremsen und mit G zur Nachtfalte springen." |]
