namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module NordermuendDiscoveries =
    let places =
        let place key kind source unknown lure fee hint report =
            { Key = key; Sector = NordermuendLayout.sector; Class = kind; Source = source; Unknown = unknown
              LureRange = lure; NameRange = 540.; PeilRange = 2600.; ExamineRange = 0.
              Fee = fee; Hint = hint; Report = report }
        let at (site: CivilStations.Site) r = ZoneSight (site.Name, site.Position, r)
        [| place "nm-kaispitze" Landmark (at NordermuendHabitats.kaispitze 210.) "Gläserne Wellenkrone" 7200. 95
               "eine geschwungene Glaskrone auf dunklem Klinkersockel an der Inselspitze"
               "Die Resonanzhalle. Bei Stauwasser klingt der Grundton durch die offene Galerie."
           place "nm-nordmark" Landmark (at NordermuendSites.nordmark 220.) "Hoher Kupferturm" 8200. 65
               "einen sechshundert Meter hohen Kupferturm mit vier leuchtenden Zifferblättern"
               "Turm Nordmark. Sein Zifferblatt zeigt den Gezeitentakt über den gesamten Strom."
           place "nm-stromspanne" Landmark (at NordermuendSites.stromspanne 240.) "Große Schrägseilbrücke" 7000. 80
               "zwei hohe Pylone mit einem Fächer aus gespannten Stahlseilen über der Westrinne"
               "Hochbrücke Stromspanne. Bei Flut trägt das zentrale Pylon-Auge mit laminarem Schub."
           place "nm-binnenbecken" Landmark (at NordermuendHabitats.binnenbecken 480.) "Helles Spiegelbecken" 6800. 120
               "ein ruhiges weiß-goldenes Ringbecken hoch über dem Nebel"
               "Das Binnenbecken. Wer ruhig und mit kalten Waffen gleitet, bleibt hier unbehelligt."
           place "nm-seilerbahn" Landmark (at NordermuendHabitats.seilerbahn 240.) "Dunkler Trossenkanal" 5400. 60
               "einen schmalen Klinkerkanal, über den schwere geflochtene Seile gespannt sind"
               "Die Seilerbahn. Im Schatten der Trossen beruhigt sich eine verwiesene Kennung doppelt so schnell."
           place "nm-speicher-iv" Find (at NordermuendSites.speicherIV 210.) "Dunkle Klinkerschlucht" 6000. 0
               "vier hohe Backsteinblöcke mit schmalen Eisenbrücken und schweren Messingtoren"
               "Speicherblock vier. Urkunde sauber übergeben oder Tresor aufbrechen — beides bleibt im Register."
           place "nm-kranallee" Landmark (at NordermuendSites.reiherstieg 260.) "Große Portalkräne" 6400. 0
               "sechs verfahrende Portalkräne über beleuchteten Containerstapeln"
               "Containerterminal Reiherstieg. In der bernsteinfarbenen Ladebucht wechseln ganze Lose den Halter."
           place "nm-fruehkai" Landmark (at NordermuendSites.fruehkai 210.) "Niedriges Flutlichtkai" 5600. 0
               "drei vertäute Schuten an einem Kai, der nur bei Niedrigwasser hell leuchtet"
               "Frühkai Morgentaxe. Bei Ebbe und Stauwasser liegen hier freie Zoll-Lose bereit."
           place "nm-schleuse" Landmark (at NordermuendSites.schleuse 140.) "Gepanzerte Schleuse" 6200. 0
               "eine zweitorige Kammer aus Platin und Gold am Aufstieg zum Oberstrom"
               "Kammerschleuse Osttor. Nach dem Druckausgleich gilt die Passage als akkreditiert."
           place "nm-suedtunnel" Landmark (at NordermuendSites.suedtunnel 180.) "Zwei Kupferkuppeln" 5800. 0
               "zwei kupferne Einstiegsdome, zwischen denen ein dunkler Schacht tief hinabführt"
               "Drucktunnel Stromsohle. Unter dem Süderstrom bist du für jeden Zollscan unsichtbar."
           place "nm-sperrwerk" Hazard (at NordermuendSites.sperrwerk 360.) "Schweres Sektortor" 6800. 0
               "sechs gewaltige Betonpfeiler mit roten Warnbojen am Ostausgang des Stroms"
               "Sperrwerk Sturmflut. Bei Flut hinter den Pfeilern decken und die losen Zollbehälter sichern."
           place "nm-kontor-eins" Find (at NordermuendHabitats.kontorEins 340.) "Spitzer Klinkermonolith" 7200. 0
               "ein schiffsbugförmiges Hochhaus mit drei beleuchteten Ringen im Anflug"
               "Kontor Eins. Die drei Stempel sichern dauerhafte Akkreditierung im gesamten Oberstrom."
           place "nm-altona" Find (at NordermuendSites.altona 220.) "Dunkler Freiankerplatz" 6200. 0
               "einen stillen Ankerplatz hinter der Westmole mit erloschenem Leuchtturm"
               "Altonaer Reede. Alle drei Schaltbojen setzen den West-Leuchtturm dauerhaft wieder unter Strom."
           place "nm-ruhefeld" Find (at NordermuendSites.ruhefeld 210.) "Still beleuchtete Stelen" 6000. 0
               "einen nebligen Basaltpark aus dunklen Bäumen und schlanken schwarzen Tafeln"
               "Ruhefeld Nordhang. Langsam und ohne Feuer an allen fünf Stelen vorbeigleiten."
           place "nm-lotshaus" Find (at NordermuendSites.lotshaus 210.) "Einsames Pegelhaus" 6000. 0
               "ein hochbeiniges Backsteinhaus über vier absteigenden Stangen im Nebel"
               "Lotshaus Sandbank. Bei Ebbe oder Nippzeit eichen die vier Stangen das analoge Handlot."
           place "nm-nordergrund" Landmark (at NordermuendSites.nordergrundGate 310.) "Eingezäuntes Erzfeld" 6800. 0
               "acht weiß-karminrote Bojen rund um ein ungewöhnlich reiches Erzfeld"
               "Konzessions-Ader Nordergrund. Mit Akkreditierung sinkt der Zollanteil, ohne sie gilt Wildschurf."
           { wreck "nm-kormoran" "nordermuend-kormoran" "einen halb aufrechten Frachter zwischen gebrochenen Pfählen"
                 "Die Kormoran. Der letzte Spruch ihres Kapitäns lief bis zum Schluss auf dem alten Band."
             with Sector = NordermuendLayout.sector }
           { Key = "nm-verband"; Sector = NordermuendLayout.sector; Class = Wanderer; Source = DriftPlace
             Unknown = "Grünes Konvoilicht"; LureRange = 6400.0; NameRange = 540.0; PeilRange = 2600.0; ExamineRange = 0.0; Fee = 100
             Hint = "einen gold-weißen Schleppverband mit grünem Leitfeuer auf festem Rundkurs"
             Report = "Lotsenverband Norderstrom. Im Kielwasser wirst du gezogen und giltst als begleitet." }
           place "nm-freilager" Find (IndexPlace 18) "Verplombtes Lagerfach" 4800. 0
               "ein dunkles Zollfreilager unterhalb der Südfahrrinne"
               "Zollfreilager Südkai. Die versiegelte Konsumware ist übernommen."
           place "nm-eichring" Find (IndexPlace 19) "Goldener Eichring" 5600. 0
               "einen schwebenden Eichring hoch vor dem Kontor-Anflug"
               "Eichring Kontor-Anflug. Die Anflugmessung steht wieder im Lot."
           place "nm-nordseelot" Find (OuterPlace 9) "Fernes Lotfeuer" 6400. 0
               "eine schwere Kontor-Boje weit jenseits der nördlichen Nebelgrenze"
               "Kontor-Boje Nordsee-Lot. Die alte Grundbuch-Peilung ist gesichert." |]
        |> Array.map (fun p ->
            match p.Source with
            | IndexPlace _ | OuterPlace _ -> { p with ExamineRange = 120.0 }
            | _ -> p)
