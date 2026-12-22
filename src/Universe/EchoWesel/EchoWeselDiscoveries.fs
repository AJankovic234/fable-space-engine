namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module EchoWeselDiscoveries =
    // Das Hafenband verbindet die Außenorte. Bei den Anlagen gilt die
    // eigentliche Flugaufgabe als Untersuchung, kein bloßer Vorbeiflug.
    let places =
        let place key kind source unknown lure radius fee hint report =
            { Key=key; Sector=EchoLayout.sector; Class=kind; Source=source; Unknown=unknown
              LureRange=lure; NameRange=510.; PeilRange=2100.; ExamineRange=radius
              Fee=fee; Hint=hint; Report=report }
        let at (site: CivilStations.Site) radius = ZoneSight (site.Name,site.Position,radius)
        [| place "ew-ring" Landmark (ZoneSight ("Die zwölf Stimmen", EchoLayout.ring, 70.))
               "Zwölf rote Blitze" 6100. 0. 75
               "zwölf rote Lichter, die reihum angehen. Hör in der Mitte in die Lücke"
               "Zwölf Notrufe, alle sechs Sekunden der nächste. Nach Nummer zwölf bleiben zwölf Sekunden frei. Wer da noch spricht, sitzt auf einer anderen Leitung."
           place "ew-bruecke" Landmark (SightPlace "Schürferplattform »Eselsbrücke«")
               "Unbekannte Gasfackel" 5000. 90. 55
               "eine Fackel unter den Liegeplätzen. Wenn oben Bernstein aufleuchtet, haben die Schweißer Strom"
               "Die Eselsbrücke zapft die Sendeleitung an. Halt im freien Takt still, dann schweißen sie dir die Löcher zu."
           place "ew-lippemund" Landmark (at EchoHabitats.lippemund 52.)
               "Fenster zwischen Segeln" 5750. 0. 90
               "drei Frachter unter Flicksegeln. Zwischen den Küchenfenstern kannst du durchfliegen"
               "Lippemund. Früher sind die drei Schiffe jede Woche umgezogen. Dann haben die Kinder einen Schulweg aus den Ladebrücken gebaut."
           place "ew-muschel" Find (at EchoHabitats.muschel 48.)
               "Unbekannter Trichter" 6000. 0. 130
               "einen riesigen Trichter mit Licht in den Rippen. Bleib vor dem Tonabnehmer zwei Sekunden stehen"
               "In der Muschel hören sie das Hafenband rückwärts ab. Heute kam der Ruf einer Fähre rein, die seit elf Jahren fehlt."
           place "ew-winkel" Find (at EchoSites.passage 245.)
               "Zwei türkise Mündungen" 5650. 0. 145
               "eine alte Frachtkanone zwischen zwei Steinwänden. Rein auf einer Seite und auf der anderen wieder raus"
               "Der Schmugglerwinkel. Die Spulen ziehen dich bei freiem Band durch. Mancher fährt hier seit Jahren und hat noch nie Zoll bezahlt."
           place "ew-loch" Hazard (at EchoSites.hole 270.)
               "Roter Störimpuls" 6000. 0. 190
               "vier rote Kämme tief unter dem Werfttor. Lies die Daten in der Sendepause, sonst frisst der Impuls deinen Schild"
               "Im Echoloch landen die weggeworfenen Flugpläne der Patrouille. Nach jedem Umlauf steht ein neuer Satz im Speicher."
           place "ew-kai" Find (at EchoSites.quay 65.)
               "Unbekanntes Umschlagdeck" 4800. 0. 85
               "eine Bucht zwischen zwei Schubdüsen. Drinnen liegt die Liste der Leute, die sich eine Kennung teilen"
               "Am Kipperkai zählen sie die Betten auf den Schiffen. Auf dem Papier ist jedes davon mit derselben Person belegt."
           place "ew-faehre" Find (at EchoSites.ferry 212.)
               "Zwei offene Laderäume" 5300. 0. 155
               "zwei getrennte Pontons am Ende einer Steinkette. Auf jedem liegt ein Frachtbrief"
               "Beide Nummern sind echt. Auf einem Zettel steht Altmetall, auf dem anderen Filter für Helios. Beide Ladungen sind längst verkauft."
           place "ew-niemand" Wanderer DriftPlace "Grünes Doppelzeichen" 4350. 0. 100
               "ein grünes Hecklicht oben über dem Freihafen. Es schafft eine Runde in genau zwölf Rufen und einer Pause"
               "Auf dem Rückkanal steht deine eigene Kennung. Der Kurier gibt sich als du aus. Auf der Hafenliste ist nur einer von euch gelandet."
           { wreck "ew-mika" "stimmen-schuerfer" "einen abgerissenen Schürfer unter der Krankenbucht"
                 "Mika-04. Die Bojen haben ihren Ruf immer wieder weitergegeben. Hörst du? Jetzt ist der Sender am Wrack still."
             with Sector=EchoLayout.sector }
           place "ew-schwestern" Find (IndexPlace 4) "Versetztes Signalpaar" 4200. 120. 0
               "zwei Empfänger am Weg nach Kestrel. Der westliche hört zuerst"
               "Schwesternfunk. Die Anflugliste ist wieder lesbar. Edda hat vor dem Verstummen noch um einen Liegeplatz gebeten."
           place "ew-edda" Find (IndexPlace 5) "Schwaches Schleusensignal" 5400. 120. 0
               "eine dunkle Fähre weit neben dem Werfttor. Ihre Schleuse verliert Druck"
               "Das ist Edda. Im Quarantänedienst durfte sie nirgendwo anlegen. Die Krankenbucht hat gerade ihren ersten klaren Ruf empfangen."
           place "ew-boje" Find (OuterPlace 2) "Antwort hinter dem Chor" 4750. 80. 0
               "einen einzelnen Sender am Ende der Nachtfahrt. Er antwortet erst nach dem zwölften Ruf"
               "Die dreizehnte Boje hat eine eigene Batterie. Darum war auf deiner Aufnahme nach dem letzten Ruf noch jemand zu hören."
           place "ew-havel" Find (at EchoRescue.havel 168.) "Geteilter Rumpf" 5200. 0. 165
               "zwei Rumpfhälften unter der Route nach Kestrel. Zwischen den Bruchkanten blinkt ein gelber Speicher"
               "Das ist die Havel. Ruf zwei kam von ihrer Brücke. Sieben an Bord, Atemluft für vier. Der Kapitän hat drei ins Beiboot gesetzt."
           place "ew-steg" Find (at EchoRescue.pier 155.) "Boot an vier Seilen" 4900. 0. 140
               "ein orangefarbenes Beiboot unter einem alten Kran. An der Luke im Kiel sitzt noch das Siegel"
               "Das Boot der Havel. Am Bergesteg haben drei Menschen die Luke von innen geöffnet. Jemand hat ihre Namen ins Metall geritzt."
           place "ew-warte" Landmark (at EchoRescue.watch 180.) "Zwei schwenkende Spiegel" 5500. 0. 125
               "zwei Spiegel hoch über Drift-9. Ziele im freien Takt auf die Mitte der Peilwarte"
               "Hinter Ruf zwei liegt die Antwort der Hafenwache. Vier von der Havel wurden von der Brücke geholt. Nach dem Beiboot haben sie noch zwei Tage gesucht."
           place "ew-gaerten" Landmark (at EchoSupply.gardens 225.) "Grüne Glasreihen" 5400. 0. 120
               "zwei Reihen grüner Algenbecken. Flieg zwischen ihnen einmal die ganze Gasse ab"
               "Die Kulturen liefern wieder Atemluft. Nach der Havarie der Havel hat jede Familie in Lippemund ein Becken mitfinanziert."
           place "ew-speicher" Find (at EchoSupply.oxygen 185.) "Weiße Druckbehälter" 4850. 0. 150
               "eine Batterie weißer Flaschen unter der Muschel. Prüfe den Anschluss, solange die Leitung frei ist"
               "Der Druck hält. Am Speicher Ost bleibt jetzt eine Füllung für jedes gemeldete Besatzungsmitglied zurück. Auch für die ohne Kennung."
           place "ew-ufer" Landmark (at EchoSupply.shelter 230.) "Gestaffelte Wohnlichter" 5500. 0. 110
               "ein Rettungsdeck über den Wohnkähnen. Bleib drei Sekunden über dem Licht stehen"
               "Ufer 3 hat die Landefläche freigegeben. Neben der Luke hängen sieben Atemmasken in Kinderhöhe. Auf dem Schrank steht der Name eines alten Luftfrachters."
           place "ew-basalt" Find (at EchoFrontier.cavern 360.) "Lichter im Fels" 8000. 0. 215
               "eine ausgehöhlte Basaltbank weit hinter dem Theta-Tor. Im Stollen blinkt die Messstelle der ersten Siedler"
               "Die Kernprobe trägt das Siegel der Reede. Sechs Stunden vor der Räumung hat eine Schichtleiterin tiefe Risse im Basalt gemeldet."
           place "ew-reede" Find (at EchoFrontier.colony 395.) "Dunkle Wohnblöcke" 7900. 0. 245
               "einen verlassenen Wohnhafen hoch über der Route nach Kestrel. Steig zwischen den Dächern zum Hofsender ab"
               "Der Sender im Hof liest noch die Liste der Evakuierten vor. Bei den letzten 38 Namen fehlt die Nummer des Rettungsschiffs."
           place "ew-schleuse" Landmark (at EchoRelics.locks 390.) "Drei versetzte Lichtpaare" 8150. 0. 220
               "eine verformte Schleuse tief unter der Kepler-Route. Die drei alten Blenden zählen noch jeden Durchflug"
               "Die Schleuse hat nach der letzten offiziellen Abfahrt noch einen Rumpf gemessen. Die Spur ist so breit wie die eines Wohnkahns."
           place "ew-tiefenlot" Find (at EchoRelics.sounding 425.) "Zwei ferne Messblitze" 7650. 0. 190
               "zwei Messköpfe tief unter den Flößern. Beide haben die Erschütterung am Tag der Räumung aufgezeichnet"
               "Die beiden Uhren zeigen dieselbe Stoßwelle. Der Riss lief zuerst durch die Anker der Reede. Ein letzter Kahn hatte neun Minuten zum Ablegen."
           place "ew-segel" Find (at EchoRelics.sail 395.) "Kupferne Spiegel" 8250. 0. 230
               "einen Stern aus Spiegelfolie über dem Bergesteg. Auf der hellen Seite liegt das Lichtarchiv der ersten Reede"
               "Ein Bild aus der letzten Nacht. Über dem Bug des Kahns steht Lippemund. Hinter den Fenstern drängen sich Menschen, die kein Passagierbuch erfasst." |]
