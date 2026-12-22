namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module GuetselDiscoveries =
    /// Gütsel: Landmarken der Sektorlandschaft, das Totfeld, die Wracks und die Herde.
    let places : DiscoveryPlace[] =
        [| landmark "gs-alte-hoffnung" "Bohrturm »Alte Hoffnung« · stillgelegt" "Unbekanntes Bauwerk" 5200.0 40
               "einen stillgelegten Bohrturm hoch über der Ebene, dessen Topplicht trotzdem blinkt"
               "Alte Hoffnung, ja. Seit der letzten Schicht ist da keiner mehr hoch. Wer das Topplicht am Laufen hält, weiß keiner."
           landmark "gs-neues-glueck" "Bohrturm »Neues Glück«" "Unbekanntes Bauwerk" 5200.0 40
               "einen Bohrturm, auf dem die Fackel noch brennt"
               "Neues Glück fördert noch. Die Fackel brennt, solange Gas kommt, und Gas kommt, solange keiner nachrechnet."
           landmark "gs-sohle-dreizehn" "Bojenkreis »Sohle Dreizehn«" "Unbekannter Bojenkreis" 5200.0 40
               "einen Kreis aus zwölf Bojen tief unter der Station, in dessen Mitte ein Schacht glüht"
               "Sohle Dreizehn. Zwölf Bojen, eine Sperrkette und unten Glut. Frag lieber nicht, warum auf der Tafel dreizehn steht."
           landmark "gs-letzte-schicht" "Signalmasten »Letzte Schicht«" "Unbekannte Lichterkette" 5200.0 40
               "eine Reihe Gittermasten, auf deren Signalleine ein Licht wandert"
               "Letzte Schicht. Die Ampel zeigt immer noch die Schicht an, als würde gleich einer einfahren."
           landmark "gs-kumpel-anton" "Erzleichter-Gerippe »Kumpel Anton«" "Unbekanntes Gerüst" 5200.0 40
               "ein halbfertiges Rumpfgerippe jenseits der Tore"
               "Kumpel Anton. Sollte mal ein Erzleichter werden. Das Geld kam nie, nur das Gerüstlicht flackert noch."
           landmark "gs-bertas-zahn" "Bohrturm »Bertas Zahn«" "Unbekanntes Bauwerk" 7000.0 50
               "einen Bohrturm draußen im Außenring, direkt an einem Riesenbrocken"
               "Bertas Zahn. Bohrt in den dicksten Brocken vom ganzen Gürtel und kommt trotzdem kaum rein."
           landmark "gs-dicke-berta" "Brocken »Dicke Berta«" "Unbekannter Großkörper" 9000.0 60
               "einen Brocken im Außenring, so groß, dass ihn kein Laser bricht"
               "Die Dicke Berta. Vierhundert Meter Gestein, und an ihrer Schürze liegt das beste Erz im Sektor."
           landmark "gs-stille-schicht" "Schiffsfriedhof »Stille Schicht«" "Unbekanntes Trümmerfeld" 7000.0 60
               "ein Trümmerfeld im Außenring, in dem ein Kreuzer in zwei Hälften treibt"
               "Stille Schicht. Ein Kreuzer, mitten durchgebrochen, und drumherum alles, was nicht mehr nach Hause kam. Ein paar Notrufe laufen da noch."
           landmark "gs-grubenlampe" "Komet »Grubenlampe«" "Unbekannter Schweifkörper" 9000.0 60
               "einen Kometen mit kilometerlangem Schweif"
               "Die Grubenlampe. Im blauen Schweif lädt dein Schild, im gelben schleift der Staub, aber da klumpt auch Eis zusammen. Die alten Kumpel holen sich da ihr Kühlwasser."
           landmark "gs-zeche-null" "Förderturm »Zeche Null« · seit der Gründerzeit kalt" "Unbekanntes Bauwerk" 7000.0 50
               "einen vereisten Förderturm, auf dessen Dach eine halbe Leuchtschrift stottert"
               "Zeche Null. Die erste Zeche im Gürtel und die erste, die dichtgemacht hat. Die Körbe hängen noch, wo sie stehengeblieben sind."
           // Das Totfeld gilt als vermessen, sobald man in die Funkstille einfliegt.
           { landmark "gs-stummer-hund" "Warnbojen »Stummer Hund«" "Unbekanntes Wetterleuchten" 7000.0 90
                 "ein schwarzes Geröllfeld unter roten Warnbojen, in dem es wetterleuchtet"
                 "Du warst im Stummen Hund? Da drin hört dich keiner. Wenn zwei Brocken aufglühen, raus aus der Linie, dazwischen springt's gleich."
             with Class = Hazard
                  Source = ZoneSight ("Warnbojen »Stummer Hund«", DeadField.centre, DeadField.SilenceRadius)
                  ExamineRange = 0.0 }
           // Wracks: Der Notrufmast ist der Lockruf; der Name steht erst nahe am Rumpf fest.
           wreck "gs-wrack-kestrel-09" "haldens-kurier"
               "ein schwaches Notrufsignal unterhalb der Station"
               "Die Kestrel-09. Die stand mal auf unserer Liste. Gut, dass jemand nachgesehen hat."
           wreck "gs-wrack-schichtende" "friedhof-leichter"
               "einen Notruf mitten aus dem Schiffsfriedhof"
               "Die Schichtende. Hat es aus dem Friedhof nicht mehr rausgeschafft."
           wreck "gs-wrack-letzter-gruss" "friedhof-geleit"
               "einen zweiten Notruf am Rand vom Schiffsfriedhof"
               "Der Letzte Gruß. Das Warnlicht brennt immer noch, wie versprochen."
           // Die Herde: Das grüne Leitfeuer und die Staubfahne sind weithin zu sehen.
           { Key = "gs-herde"; Sector = 0; Class = Wanderer; Source = DriftPlace
             Unknown = "Unbekannter Pulk"; LureRange = 8000.0; NameRange = 600.0; PeilRange = 3200.0; ExamineRange = 0.0; Fee = 60
             Hint = "einen Pulk Eisschollen, der mit grünem Leitfeuer ums Depot zieht"
             Report = "Die Herde. Dreißig Schollen auf Wanderschaft, einmal rum in dreizehn Minuten. Mittendrin trägt dich der Strom, und in der Kälte kühlen die Laser schneller." }
           // Ortsverzeichnis: Erst wer die Bake gefunden hat, findet den Ort in F7 und kann ihn peilen.
           // Das Honorar zahlt die Aufgabe vor Ort, die Vermessung legt nichts drauf.
           { Key = "gs-zellenbunker"; Sector = 0; Class = Find; Source = IndexPlace 0
             Unknown = "Unbekannte Bake"; LureRange = 4000.0; NameRange = 450.0; PeilRange = 3200.0; ExamineRange = 120.0; Fee = 0
             Hint = "einen alten Bunker schräg über der Station, an dem eine bernsteinfarbene Bake blinkt"
             Report = "Zellenbunker Sieben. Da liegt noch Schichtreserve drin, die keiner abgeholt hat. Mit G kannst du sie verladen, wenn du Platz hast." }
           { Key = "gs-eichbogen"; Sector = 0; Class = Find; Source = IndexPlace 1
             Unknown = "Unbekannter Lichtbogen"; LureRange = 4500.0; NameRange = 450.0; PeilRange = 3200.0; ExamineRange = 120.0; Fee = 0
             Hint = "einen Bogen aus Lichtschranken tief unten im Gürtel, durch den früher die Erzkarten geeicht wurden"
             Report = "Haldens Eichbogen. Flieg einmal durch die Mitte, dann stimmt Haldens Erzkarte wieder. Lot und Lage zahlt für die Messung." } |]
