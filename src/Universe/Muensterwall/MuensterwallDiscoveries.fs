namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module MuensterwallDiscoveries =
    let places =
        let place key kind source unknown lure fee hint report =
            { Key = key; Sector = MuensterwallLayout.sector; Class = kind; Source = source; Unknown = unknown
              LureRange = lure; NameRange = 540.; PeilRange = 2600.; ExamineRange = 0.
              Fee = fee; Hint = hint; Report = report }
        let at (site: CivilStations.Site) r = ZoneSight (site.Name, site.Position, r)
        [| place "mw-promenade" Landmark (at MuensterwallHabitats.promenade 1700.) "Grüner Glasring" 7600. 70
               "einen geschlossenen Doppelring aus Glas-Baumkapseln mit vier großen Sandsteintoren"
               "Der Grüne Ring. Innen gilt der Friedensbann, und bei kalten Waffen trägt das Induktionsfeld mit."
           place "mw-prinzipal" Landmark (at MuensterwallHabitats.prinzipal 370.) "Sandstein-Arkade" 6800. 90
               "eine lange, warm erleuchtete Sandstein-Arkade mit hohen Treppengiebeln"
               "Bogenzeile Prinzipal. Unter dem Gewölbe herrscht trockene Stille auch im schwersten Schauer."
           place "mw-uhrwerk" Landmark (at MuensterwallSites.uhrwerk 210.) "Doppelturm mit Messingrad" 7600. 75
               "einen mächtigen Doppelturm mit langsam kreisender Astrolabium-Scheibe"
               "Stiftsturm Uhrwerk. Im Geläut zerbricht die Resonanzwelle die Schauerfronten."
           place "mw-friedenshalle" Find (at MuensterwallHabitats.friedenshalle 165.) "Heller Treppengiebelbau" 6200. 0
               "ein helles Sandsteinhaus mit Stufengiebel und offenem Arkadenhof"
               "Friedenshalle. Protokoll öffentlich hinterlegen oder diskret weiterreichen — beide Wege bleiben im Archiv."
           place "mw-tuermer" Landmark (at MuensterwallSites.tuermer 190.) "Schlanker Wachturm" 7200. 65
               "einen hohen, schlanken Turm mit drei dunklen Körben und bernsteinfarbener Laterne"
               "Wachturm Türmer. Sein Horn kündigt jede Schauerfront über dem Vorland an."
           place "mw-akademie" Landmark (at MuensterwallHabitats.akademie 240.) "Fünf Glaskuppeln" 6600. 0
               "einen dreiflügeligen Sandsteinbau mit fünf leuchtenden botanischen Kuppeln"
               "Akademie-Stift. Bei Klarer Stunde öffnen die Kuppeln zur Saatgut-Abnahme."
           place "mw-aasee" Landmark (at MuensterwallHabitats.aasee 380.) "Dunkles Spiegelbecken" 6200. 0
               "ein langes, spiegelglattes Rückhaltebecken mit weißen Segel-Sonden"
               "Rückhaltebecken Aasee. Im Schauer entlädt ruhiges Gleiten die Rest-Statik."
           place "mw-sternwarte" Find (at MuensterwallSites.sternwarte 195.) "Hohe Silberkuppel" 6800. 0
               "eine einsame Kuppel hoch über der Nebelschicht des Stiftskerns"
               "Observatorium Kuppelsaal. Bei Klarer Stunde reichen drei optische Parallaxen-Scans."
           place "mw-ueberwasser" Find (at MuensterwallSites.ueberwasser 220.) "Drei Aquädukt-Bögen" 6400. 0
               "einen flachen Sandsteinturm, von dem drei hohe Steinbögen über den Kanal ziehen"
               "Stiftsbrücke Überwasser. Alle drei Bögen im Schauer ohne Nachbrenner durchfliegen."
           place "mw-zwinger" Find (at MuensterwallSites.zwinger 175.) "Dunkler Rundturm" 6600. 0
               "eine stille, dunkle Rundmauer direkt im Nordostbogen des Rings"
               "Bastion Zwinger. Langsam und mit kalten Waffen an allen fünf Namenstafeln vorbeigleiten."
           place "mw-budden" Find (at MuensterwallSites.budden 160.) "Runder Wehrturm" 6400. 0
               "einen alten Rundturm mit kegelförmigem Schieferdach am Nordwestwall"
               "Pulverturm Buddenturm. Fünf Sekunden Waffen kalt im Geläut verleihen das Geprüfte Geleit."
           place "mw-schleusenkanal" Landmark (at MuensterwallSites.schleusenkanal 450.) "Langes Steingewölbe" 6600. 0
               "ein neunhundert Meter langes Kanalgewölbe für Schwerlast-Frachter"
               "Schleusentreppe. Schauerfrei bei jedem Wetter, und im Geläut zieht der Treidel-Schub."
           place "mw-rieselfelder" Hazard (at MuensterwallSites.rieselfelder 690.) "Flaches Nebelraster" 7200. 0
               "ein weites Raster aus flachen Sammelbecken unter dichtem Sprühnebel"
               "Rieselfelder. Stärkster Abtrieb im Sektor, aber reichster Ertrag an Sauerstoff und Medizin."
           place "mw-baumberg" Landmark (at MuensterwallSites.baumberg 270.) "Helle Steinstufen" 6800. 0
               "gestufte weiße Kalk- und Sandstein-Terrassen weit im Westen"
               "Kalkbruch Baumberg. Im Schauer bindet das Wasser den Staub und klärt die Sicht."
           place "mw-graefte-nord" Find (at MuensterwallSites.graefteNord 185.) "Wasserburg mit Gräfte" 6600. 0
               "ein helles Sandsteinhaus, das rundum von einem dunklen Ringgraben umschlossen ist"
               "Haus Hülshoff. Die Zugbrücke öffnet sich nur außerhalb der schweren Schauer."
           place "mw-graefte-ost" Hazard (at MuensterwallSites.graefteOst 195.) "Runde Wehrburg" 6800. 0
               "eine runde, von einem roten Warnring umgebene Wasserburg im Ost-Umland"
               "Haus Vischering. Die Unterbogen-Luke öffnet sich mitten im Schauer für achtundzwanzig Sekunden."
           place "mw-graefte-sued" Find (at MuensterwallSites.graefteSued 170.) "Ruhiger Kreuzgang" 6200. 0
               "ein stilles Sandstein-Karree mit offenem Innenhof im Südwestnebel"
               "Kloster-Stift Nottuln. Bei kalten Waffen bietet der Kreuzgang ruhige Notflickung."
           place "mw-sendfeld" Landmark (at MuensterwallSites.sendfeld 235.) "Markt-Pavillons" 6400. 0
               "ein weites Sandsteinfeld mit sechs bunten Pavillons vor dem Westtor"
               "Schlossplatz. Bei Klarer Stunde legen hier zollfreie Wander-Händlerbarkassen an."
           { wreck "mw-friedensbote" "muensterwall-friedensbote" "ein weiß-sandsteinfarbenes Kurierschiff in einer Schauerbank"
                 "Die Friedensbote. Im Nordost-Schauer verloren, doch die Vertragsrolle blieb trocken."
             with Sector = MuensterwallLayout.sector }
           { Key = "mw-schlichter"; Sector = MuensterwallLayout.sector; Class = Wanderer; Source = DriftPlace
             Unknown = "Weißes Schlichterlicht"; LureRange = 6800.0; NameRange = 540.0; PeilRange = 2600.0; ExamineRange = 0.0; Fee = 110
             Hint = "eine weiße Schlichter-Korvette mit zwei unbewaffneten Barkassen auf dem Außenring"
             Report = "Schlichter-Konvoi Westfalia. Im Umkreis von zweihundertfünfzig Metern gilt der mobile Friedensbann." }
           place "mw-wetterboje" Find (at MuensterwallSites.wetterboje 220.) "Drei Pegelringe" 6600. 0
               "drei hohe Mess-Masten mit türkisen Ringen über dem südlichen Nebelfeld"
               "Wetterscheide. Alle drei Ringe im Aufzug durchfliegen schaltet die Wettervorhersage frei." |]
