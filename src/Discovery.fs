namespace SpaceEngine

// =====================================================================================
//  Discovery.fs  -  Lebenszyklus der Orte (WELT_REGELN.md, Abschnitt 4)
//
//  unbekannt → bemerkt → benannt → untersucht
//
//  Ein unbekannter Ort zeigt höchstens seinen Lockruf (Fernfeuer, Notrufmast), aber
//  keinen Namen und keinen Kontakt. In Lockrufweite wird er bemerkt: Das Cockpit zeigt
//  ihn als Frage ohne Entfernung. Benannt wird er durch Annäherung oder durch eine
//  Peilung, bei der die Nase einige Sekunden auf ihm bleibt. Untersucht ist er, wenn
//  man ihn angeflogen hat; dafür zahlt die Vermessung eine kleine Prämie.
//
//  Spur: Wer einen Ort erreicht, bekommt einen Funkspruch. Der Sprecher erzählt etwas
//  über den Ort und beschreibt einen anderen, noch nicht vermessenen Ort, ohne ihn zu
//  nennen. Dieser Ort wird zur Spur: Das Cockpit peilt ihn an, und wer ihn vermisst,
//  bekommt einen Aufschlag. Die Spur wählt der Zufall, bevorzugt Orte, die noch keinen
//  Namen haben. So führt jeder Fund zum nächsten, ohne dass jemand eine Reihenfolge
//  vorgibt.
//
//  Gilt zuerst für Gütsel (Referenzsystem). Öffentlich bekannte Orte wie Hafen, Tore,
//  Tonnenstriche und Schürflager stehen nicht in der Liste und bleiben immer benannt.
//  Reine Logik ohne Grafik: Main ruft `update`, das HUD fragt die Stufe ab.
// =====================================================================================

type DiscoveryStage =
    | Unknown = 0
    | Noticed = 1
    | Named = 2
    | Examined = 3

type PlaceClass =
    | Landmark
    | Find
    | Hazard
    | Wanderer

type PlaceSource =
    /// Sehenswürdigkeit mit genau diesem Namen (SectorSights).
    | SightPlace of string
    /// Zone mit eigener Mitte und eigenem Radius; im Cockpit steht sie an der Sehenswürdigkeit.
    | ZoneSight of sight: string * centre: Vec3 * radius: float
    /// Wrack mit dieser Bestandskennung (WreckFields).
    | WreckPlace of string
    /// Das Wanderfeld des Sektors; seine Lage kommt jeden Frame von außen.
    | DriftPlace
    /// Ort aus dem Ortsverzeichnis (SectorPoi, F7) mit dieser Kennung.
    | IndexPlace of site: int
    /// Außenroute / Archivort (OuterRoutes) mit dieser Sektornummer.
    | OuterPlace of route: int
    /// Index nur für die Laufzeit. Gespeichert wird stets die stabile Ortskennung.
    | Workshop of index: int

type DiscoveryPlace =
    { /// Feste Kennung im Spielstand. Nie umbenennen.
      Key: string
      Sector: int
      Class: PlaceClass
      Source: PlaceSource
      /// Bezeichnung, solange der Ort noch nicht benannt ist.
      Unknown: string
      /// Ab dieser Entfernung (zum Rand) ist der Lockruf wahrnehmbar.
      LureRange: float
      /// Ab dieser Entfernung (zum Rand) ist der Name lesbar.
      NameRange: float
      /// Bis zu dieser Entfernung (zum Rand) reicht eine Peilung.
      PeilRange: float
      /// Bis auf diese Entfernung (zum Rand) heranfliegen gilt als Untersuchung.
      ExamineRange: float
      /// Vermessungsprämie beim Untersuchen in CR.
      Fee: int
      /// Wie andere den Ort beschreiben, ohne ihn zu nennen (Akkusativ: „einen Bohrturm …“).
      Hint: string
      /// Was der Funk sagt, wenn man den Ort erreicht hat.
      Report: string }

type DiscoveryEvent =
    | PlaceNoticed of DiscoveryPlace
    | PlaceNamed of DiscoveryPlace
    /// Der Ort ist vermessen; `lead`: Er war die laufende Spur.
    | PlaceExamined of place: DiscoveryPlace * lead: bool
    /// Neue Spur; `after`: der Ort, dessen Erreichen sie ausgelöst hat.
    | LeadSet of lead: DiscoveryPlace * after: DiscoveryPlace option

[<RequireQualifiedAccess>]
module Discovery =
    /// So lange muss die Nase auf einem bemerkten Ort bleiben, bis er benannt ist.
    let PeilSeconds = 2.5
    /// Kleinster Zielkegel (Halbwinkel) einer Peilung; große Körper füllen mehr.
    let AimHalfAngle = 6.0 * System.Math.PI / 180.0
    /// Aufschlag, wenn man den Ort einer Spur vermisst.
    let LeadBonus = 30
    /// So lange fliegt man in einem neuen Sektor, bis der Funk die erste Spur legt.
    let FirstLeadDelay = 30.0

    let private landmark key name unknown lure fee hint report =
        { Key = key; Sector = 0; Class = Landmark; Source = SightPlace name; Unknown = unknown
          LureRange = lure; NameRange = 450.0; PeilRange = 3200.0; ExamineRange = 160.0; Fee = fee
          Hint = hint; Report = report }

    let private wreck key id hint report =
        { Key = key; Sector = 0; Class = Find; Source = WreckPlace id; Unknown = "Unbekanntes Signal"
          LureRange = 1800.0; NameRange = 350.0; PeilRange = 1100.0; ExamineRange = 90.0; Fee = 0
          Hint = hint; Report = report }

    /// Gütsel: Landmarken der Sektorlandschaft, das Totfeld, die Wracks und die Herde.
    let private basePlaces : DiscoveryPlace[] =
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
             Report = "Haldens Eichbogen. Flieg einmal durch die Mitte, dann stimmt Haldens Erzkarte wieder. Lot und Lage zahlt für die Messung." }
           // --- Ofenhausen (Sektor 1 · Raffinerie Helios-IV) ---
           { landmark "of-taukranz" OfenHabitats.taukranz.Name "Unbekannter Kühlring" 5400.0 85
                 "türkise Flügel hoch über der Schmelzreserve. Aus dem Loch in der Mitte fällt ein Streifen Dampf"
                 "Das ist der Taukranz. Oben schlafen die Wasserwerker, unten fangen die Flügel den Dampf der Hütte. Der kalte Schacht bringt dich schnell wieder runter."
             with Sector = 1; Source = ZoneSight (OfenHabitats.taukranz.Name, OfenLayout.taukranz, 90.)
                  NameRange = 790.; ExamineRange = 0. }
           { landmark "of-glockengrund" OfenHabitats.glockengrund.Name "Vier unbekannte Lichter" 5250.0 110
                 "vier Reihen warmer Fenster tief hinter Schacht neun. Bleib zwischen den dunklen Graten und flieg über den Schild in die Mitte"
                 "Glockengrund. Den alten Gießdeckel haben sie unter die Häuser gehängt. Hier unten schläft die Nachtschicht, selbst wenn oben der Ofen kocht."
             with Sector = 1; Source = ZoneSight (OfenHabitats.glockengrund.Name, OfenLayout.glockengrund, 48.)
                  NameRange = 850.; ExamineRange = 0. }
           { landmark "of-alte-krone" "Gasometer »Alte Krone«" "Unbekannter Druckspeicher" 4800.0 50
                 "einen riesigen Druckspeicher mit zwei breiten Kühlsegeln hoch über der Hütte"
                 "Die Alte Krone. Hinter den Segeln ist der kälteste Platz im ganzen Sektor, und unter der Düse drückt die Abwärme dich glatt ins Oberdeck."
             with Sector = 1; ExamineRange = 220.0 }
           { landmark "of-dritte-lunge" "Filterbank »Dritte Lunge«" "Stillgelegte Filterwand" 4800.0 40
                 "eine tote Filterwand mit blinkendem Topplicht und roter Grenzwerttafel hoch über der Malochergasse"
                 "Die Dritte Lunge. Seit der letzten Kürzung dreht sich da kein Lüfter mehr. Wenn du Titanschrott oder Med-Module bringst, kriegen wir die Luft vielleicht wieder klar."
             with Sector = 1; Class = Find; ExamineRange = 180.0 }
           { landmark "of-glueck-auf" "Schlackebohrer »Glück auf«" "Unbekanntes Bohrgeräusch" 4200.0 40
                 "einen Schlackebohrer direkt am Rand des Hauptstroms, dessen Fackel über den Felsen brennt"
                 "Glück auf. In der Beschickung kriegst du hier eine Guss-Pfanne raus, wenn du kurz still hältst. Im Abstich räumst du besser."
             with Sector = 1; ExamineRange = 150.0 }
           { landmark "of-brennkammer" "Warnbojen »Brennkammer«" "Unbekannte Rußwand" 5000.0 90
                 "eine dichte, kupferrot glimmende Rußwand unter roten Warnbojen tief unterhalb der Hütte"
                 "Du warst in der Brennkammer? Da helfen keine Augen, nur das Gravidar. Wenn der Boden aufschäumt, zieh raus, sonst kocht dir der Geysir den Schild weg."
             with Sector = 1; Class = Hazard
                  Source = ZoneSight ("Warnbojen »Brennkammer«", HeatRules.brennkammer, HeatRules.SmokeRadius)
                  ExamineRange = 0.0 }
           { Key = "of-glutfluss"; Sector = 1; Class = Wanderer; Source = DriftPlace
             Unknown = "Unbekannte Hitzekette"; LureRange = 5200.0; NameRange = 520.0; PeilRange = 3000.0; ExamineRange = 0.0; Fee = 60
             Hint = "eine Kette aus glimmenden Schlacketiegeln mit grünem Leitfeuer zwischen Hütte und Zunge"
             Report = "Der Glutfluss. Sieben Tiegel auf fester Bahn. Flieg im Windschatten hinter einem abgekühlten, dann trägt dich der Strom kühl vorbei." }
           { wreck "of-wrack-atemzug" "sohle-tanker"
                 "ein schwaches Notrufsignal ganz nah hinter der Hütte"
                 "Die Atemzug. Hatte Filter für Schacht neun geladen und ist am Tor hängen geblieben."
             with Sector = 1; LureRange = 1500.0; NameRange = 260.0; PeilRange = 950.0 }
           { Key = "of-dicke-luft"; Sector = 1; Class = Find; Source = IndexPlace 2
             Unknown = "Unbekannte Druckleitung"; LureRange = 4200.0; NameRange = 450.0; PeilRange = 3000.0; ExamineRange = 120.0; Fee = 0
             Hint = "ein altes Pumpwerk schräg unterhalb vom Raureif-Tor mit einer türkisen Wartungsboje"
             Report = "Pumpwerk Dicke Luft. Bring die zweite Pumpe zum Laufen, dann bläst hier dauerhaft eine Kühlfahne." }
           { Key = "of-nachschicht"; Sector = 1; Class = Find; Source = IndexPlace 3
             Unknown = "Unbekannte Bake"; LureRange = 4600.0; NameRange = 450.0; PeilRange = 3200.0; ExamineRange = 120.0; Fee = 0
             Hint = "eine bernsteinfarbene Bake weit draußen im kühlen Oberdeck hinter der Kühlhalde"
             Report = "Schmelzreserve Nachschicht. Zwei kalte Kerne aus der letzten Ofencharge liegen da noch im Fach." }
           { Key = "of-schachtofen-9"; Sector = 1; Class = Find; Source = OuterPlace 1
             Unknown = "Tiefes Topplicht"; LureRange = 4800.0; NameRange = 450.0; PeilRange = 3200.0; ExamineRange = 170.0; Fee = 0
             Hint = "einen erkalteten Ofen weit draußen hinter der Schlackenzunge, dem der Kühltanker folgt"
             Report = "Schachtofen neun. An der kalten Leitung liegt noch die letzte Schichtliste. Mit G kannst du sie aufnehmen." } |]

    let private workshops =
        OfenSites.all |> Array.mapi (fun i w ->
            { Key=w.Key; Sector=1; Class=Find; Source=Workshop i
              Unknown=w.Unknown; LureRange=w.Lure; NameRange=570.; PeilRange=1950.
              ExamineRange=0.; Fee=w.Fee; Hint=w.Hint; Report=w.Report })

    // Das Hafenband verbindet die Außenorte. Bei den Anlagen gilt die
    // eigentliche Flugaufgabe als Untersuchung, kein bloßer Vorbeiflug.
    let private echoPlaces =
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
               "Die dreizehnte Boje hat eine eigene Batterie. Darum war auf deiner Aufnahme nach dem letzten Ruf noch jemand zu hören." |]

    // Docksburg (Orbitalwerft Kepler-07): leer gefegter Mega-Werftraum mit Eiswelt,
    // Groß-Wundern, fünf Außenbereichen und acht neuartigen Sonder-POIs.
    let private keplerPlaces =
        let place key kind source unknown lure radius fee hint report =
            { Key = key; Sector = KeplerLayout.sector; Class = kind; Source = source; Unknown = unknown
              LureRange = lure; NameRange = 540.; PeilRange = 2200.; ExamineRange = radius
              Fee = fee; Hint = hint; Report = report }
        let at (site: CivilStations.Site) r = ZoneSight (site.Name, site.Position, r)
        [| place "kb-nullbogen" Landmark (at KeplerSites.nullBogen 192.) "Großer Kalibrierbogen" 6600. 0. 60
               "einen monumentalen Bogen auf der Nordachse. Flieg mittig durch, dann lassen dich die Scanner zwölf Sekunden in Ruhe"
               "Der Null-Bogen. Seit dem Jahr eins eicht er jedes Schiff, das die Werft verlässt — und wischt den Prüferbalken sauber."
           place "kb-nietstadt" Landmark (at KeplerHabitats.nietstadt 235.) "Beleuchteter Wohntanker" 5600. 90. 55
               "einen alten Kolonie-Tanker mit warmen Balkondecks. Hier hält Rheinorange beim Schichtwechsel"
               "Nietstadt. Auf den zwei Drucktanks stehen heute vier Wohndecks — die Werft hat nie ganz aufgehört, Leute zu beherbergen."
           place "kb-eiswarte" Landmark (at KeplerHabitats.eiswarte 185.) "Aussichtskanzel am Abgrund" 6200. 90. 65
               "eine Kanzel mit Blick auf die blaue Eiswelt. Direkt darunter stürzt ein altes Fahrstuhlseil in die Tiefe"
               "Die Eiswarte. Von hier aus haben sie am Tag des Risses gesehen, wie Kabel 0 nach unten wegsackte."
           place "kb-klarspueler" Landmark (at KeplerHabitats.klarspueler 125.) "Dampfende Bürstenbögen" 5200. 80. 45
               "zwei türkis-weiße Bögen direkt vor dem Wohntanker. Langsam durchgleiten wäscht scan und Eis vom Rumpf"
               "Klarspüler! Keine andere Werft leistet sich eine Waschstraße im Orbit — der Betreiber schwört auf sauberes Gleiten."
           place "kb-kabel0" Find (ZoneSight ("Himmels-Treppe »Kabel 0«", KeplerLayout.kabel0Head, 120.)) "Abgerissenes Fahrstuhlseil" 6400. 0. 0
               "eine Stahl-Trosse, die zweieinhalb Kilometer senkrecht zur Eiswelt fällt. Unten hängen noch drei Kabinen"
               "Kabel 0. Alle drei Kabinen gelesen — und die Notwinde zieht dich in zwölf Sekunden wieder hoch."
           place "kb-dock00" Find (at KeplerHabitats.dock00 95.) "Schwacher Messingglanz" 3200. 0. 0
               "ein stilles Fach genau unter dem Bauch von Kepler-07. Im Eis-Gegenglanz blitzt dort Messing"
               "Dock 00. Kiel 00 liegt noch genau so da wie am Tag nach der Eklipse — vier Sektoren, vier halbe Antworten."
           place "kb-teststand" Find (at KeplerSites.teststand09 165.) "Periodischer Schubblitz" 6800. 0. 0
               "eine offene Triebwerks-Prüfbank am Ende des Eis-Canyons. Alle achtundzwanzig Sekunden fegt der Schubwind durch"
               "Teststand 09. In der Ruhepause war die alte Prüfspule noch zu retten."
           place "kb-karussell" Find (at KeplerSites.karussell 165.) "Kreisende Magnetlichter" 6400. 0. 0
               "einen dreiarmigen Ausleger bei Marga. Wer drei Sekunden im wandernden Ring mitschwebt, klinkt Titan aus"
               "Das Schrott-Karussell. Die Magnetspulen laufen auch nach zweihundert Jahren noch auf dem letzten Viertel."
           place "kb-helling" Find (at KeplerSites.stilleHelling 245.) "Ausgeweidetes Trägerskelett" 6800. 0. 0
               "einen vierhundert Meter langen Träger im Nordwesten. Zwei Katapult-Röhren halten noch Restladung"
               "Stille Helling »Wächter 01«. Die Mittelröhre schickt dich mit hundertachtzig Metern pro Sekunde direkt Richtung Trockendock B."
           place "kb-zaehlhof" Hazard (at KeplerSites.zaehlhof 225.) "Rotes Scanner-Gitter" 6800. 0. 0
               "vierzig stillgelegte Drohnen im Block weit im Nordosten. Im roten Kegel stillhalten, dann giltst du als Inventar"
               "Zählhof 412. Kaum stehen alle Drohnen auf Eisblau, wirkt der ganze Raum doppelt so groß."
           place "kb-eisdrydock" Find (at KeplerSites.eisDrydock 190.) "Leuchtende Eis-Kuppel" 6800. 0. 0
               "eine halb geplatzte Eisblase weit an der Eiskante. Drinnen liegt ein unversehrtes Rettungsschiff aus dem Jahr Null"
               "Eis-Drydock »Nullpunkt«. Die drei Frost-Siegel sind auf, und der Logspeicher aus dem Jahr Null gehört dir."
           place "kb-drehstuhl" Find (at KeplerSites.drehstuhl 185.) "Drehende Stahltrommel" 5800. 0. 0
               "eine offene Zentrifuge westlich der Werft. Wer den Drall ausgleicht, trifft die stille Mittelachse"
               "Drehstuhl 02. Das Schwungrad rastet wieder ruhig ein — hier übten Schlepper-Crews die Schwerkraft für Kolonieschiffe."
           place "kb-schalter14" Landmark (at KeplerSites.schalter14 115.) "Neon-Kiosk am Kranarm" 5600. 0. 0
               "einen unbemannten Schalter mit drei blinkenden Ticket-Tafeln. Warte deine Nummer ab — oder flieg in der Abliefer-Pause ran"
               "Schalter 14 — »Stempel & Suppe«. Ein Pass »Ohne Beanstandung« ersetzt dir einmalig den Ärger am Prüf-Intervall."
           place "kb-risspruefung" Find (at KeplerSites.risspruefung 260.) "Vier schwebende Panzerplatten" 6000. 0. 0
               "vier riesige Stahlplatten im Osten. Klopf jede einmal an — drei klingen klar, eine bläst Froststaub aus dem Riss"
               "Rissprüfung 06. Der Hohlklang saß genau in Platte drei — der Prüfbereich steht wieder mit türkisem Kreuz offen."
           place "kb-lot" Find (at KeplerSites.lotUndSchnur 215.) "Irrender blauer Richtstrahl" 6200. 0. 0
               "drei schiefe Spiegel-Prismen hinter dem Nullmaß. Dreh sie, bis der Richtstrahl den toten Kielsensor trifft"
               "Lot & Schnur. Linsensatz B sitzt wieder im Licht — dieselbe Referenz wie im Werkstattbuch von 03 AE."
           place "kb-brueckenkopf" Landmark (at KeplerSites.brueckenkopf 440.) "Riesige blaue Drahtgitter-Kontur" 6800. 0. 0
               "ein neunhundert Meter langes Hologramm hoch im Norden. Flieg durch seine drei Spant-Ringe"
               "Projekt Brückenkopf. Nie gebaut, aber jeder Spant trägt noch die Notizen der Ingenieure aus dem Jahr Null."
           place "kb-morgenstern" Find (ZoneSight ("Schub-Boje »Morgenstern«", KeplerLayout.morgensternStart, 60.)) "Treibendes Messingwappen" 5800. 0. 0
               "ein verwaistes Bugwappen vor der Bruchlinie. Schieb es sanft zu Materialprahm Marga"
               "Morgenstern sitzt endlich wieder an Margas Bug. Die Schlepper blinken dir zum Gruß."
           place "kb-heimweh" Landmark (at KeplerSites.heimweh 170.) "Gesprungene Eis-Linse" 6400. 0. 0
               "eine riesige Messinglinse weit im Süden. Gleite in den Fokus-Ring dahinter — sie zeigt noch immer Richtung Erde"
               "Richt-Linse »Heimweh«. Sol ist seit hundertsiebenundneunzig Jahren stumm, aber als Fernrohr über den Sektor taugt sie noch."
           place "kb-waagschale" Find (at KeplerSites.waagschale07 210.) "Schwingender Messingbalken" 6400. 0. 0
               "eine gigantische Schwerkraft-Waage hoch im Nordosten. Arretiere sie genau dann, wenn beide Enden grün im Lot stehen"
               "Waagschale 07. Nach achtzig Jahren Schräglage steht der ganze Nordflügel der Werft endlich wieder waagerecht."
           place "kb-druckprobe" Find (at KeplerSites.druckprobe11 185.) "Pulsierende Prüfkugel" 6400. 0. 0
               "eine dreihundert Meter große Vakuum-Prüfkugel tief im Süden. Schlüpf bei offenem Schott hinein — der Kern überlädt deinen Schild auf 125 %"
               "Druckprobe 11. Die drei Sektions-Schotten bleiben ab sofort offen — der Schild-Overcharge steht dir bei jedem Vorbeiflug zur Verfügung."
           place "kb-blindgaenger" Find (at KeplerSites.blindgaenger04 355.) "Kreisende Schießscheiben" 6200. 0. 0
               "einen alten Waffen-Kalibrierstand hoch im Westen. Triff alle fünf bewegten Scheiben in dreißig Sekunden"
               "Schießstand »Blindgänger 04«. Hier wurden die ersten Phasen-Railguns eingeschossen — deine dreißig Sekunden Overdrive sind verdient."
           place "kb-ruhrmark" Landmark (at KeplerSites.ruhrmark 175.) "Schwenkender Leuchtturm-Kran" 5800. 90. 50
               "einen zweihundertvierzig Meter hohen Drehkran hoch über dem Süd-Anflug. Sein weißer Scheinwerfer streicht über ganz Docksburg"
               "Signal-Kran »Ruhrmark«. Jeder Einflug aus Helios oder Drift-9 richtet sich nach seinem Licht — und oben liest der Funk den ganzen Takt vor."
           place "kb-unit00" Wanderer DriftPlace "Scheues weiß-türkises Auge" 4600. 0. 40
               "eine einzelne, helle Drohne fernab des Zählhofs. Nähere dich langsam, dann weist sie dir den Weg"
               "UNIT-00 — die einundvierzigste Drohne. Wer nicht rast und nicht schießt, bekommt einen stillen Wegweiser."
           { wreck "kb-feierabend" "jahrnull-schlepper" "einen verlorenen Schlepper zwischen Kepler und Kai Ost"
                 "Wrack der »Feierabend«. Tomas Erl hat das Band bis zur letzten Zeile laufen lassen."
             with Sector = KeplerLayout.sector }
           place "kb-nullmass" Find (IndexPlace 6) "Schräger Messring" 4900. 120. 0
               "einen alten Messring nordwestlich von Kepler-07"
               "Keplers Nullmaß. Mit der neuen Referenzzeit stimmen die Schubregler wieder."
           place "kb-marga" Find (IndexPlace 7) "Dunkler Materialprahm" 5900. 120. 0
               "einen stillgelegten Prahm im Südosten bei der Bruchlinie"
               "Materialprahm Marga — sechs Bündel Titan aus dem alten Lager."
           place "kb-dockb" Find (OuterPlace 3) "Fernes Dock-Signal" 6100. 120. 0
               "ein stilles Trockendock weit im Nordosten. Dort läuft noch die Startfreigabe von 03 AE"
               "Trockendock B. Noch immer wartet der Kolonierumpf auf das letzte Wort der Erde." |]

    let private thetaPlaces =
        let place key kind source unknown lure fee hint report =
            { Key=key; Sector=ThetaLayout.sector; Class=kind; Source=source; Unknown=unknown
              LureRange=lure; NameRange=440.; PeilRange=2600.; ExamineRange=0.
              Fee=fee; Hint=hint; Report=report }
        let at (site: CivilStations.Site) = ZoneSight (site.Name,site.Position,site.Radius)
        [| place "th-wald" Landmark (SightPlace "Horchgitter Band 7") "Neun kippende Spiegel" 6000. 60
               "neun kleine Schüsseln gleich am Hafen. Wenn alle leuchten, hören sie zu"
               "Schüssel fünf war richtig eingestellt. Der zweite Puls kommt tatsächlich vor dem ersten. Wir lassen beide auf Band."
           place "th-bermuda" Hazard (SightPlace "Sperrbojen »Bermudadreieck«") "Rote Sperrbojen" 6100. 125
               "einen Ring aus Sperrbojen. Im Horchfenster kannst du den Speicher in der Mitte auslesen"
               "Zwischen den Bojen hat das Register dich für vier Sekunden verloren. Die Rechnung für die Funkgebühr kam trotzdem durch."
           place "th-ohr" Find (at ThetaLandmarks.dish) "Spiegel unter dem Pulsar" 7200. 155
               "eine Schüssel groß wie ein Stadion. Im Brennpunkt hört man, wie der Pulsar hinkt"
               "Deine Aufnahme trennt den Stern vom Störsignal. Der Stern geht richtig. Die zweite Uhr steckt in einem Stück fremder Keramik."
           place "th-spiegel" Find (at ThetaLandmarks.mirror) "Zwei alte Bandspulen" 6400. 145
               "zwei kupferne Spulen am Tor nach Morgenlicht. Das Lesewerk dazwischen hat zwei Ausgänge"
               "14. März 2034. Zwei Signale unter derselben Kennung. Beide wurden empfangen. Ob jemand zurückkam, steht auf keinem der Bänder."
           place "th-sera" Find (at ThetaLandmarks.pod) "Schwaches Seitenband" 4600. 95
               "ein einzelnes warmes Fenster hoch über der Drift-Route. Wer dort wohnt, hört am liebsten leise Schiffe"
               "Das ist Seras Posten. Wenn am Relais jemand eine Stimme löscht, macht sie hier eine Kopie. Sie hat ganze Schichten auf einer Spule."
           place "th-nacht" Landmark (at ThetaSites.homes) "Vier Fensterreihen" 6900. 80
               "vier Wohnschiffe neben dem Raureif-Tor. Zwischen den Häusern ist es still genug zum Schlafen"
               "Hier schlafen die Leute von der Nachtschicht. Sie haben ihre Betten genau da aufgehängt, wo sich die beiden Brummtöne aufheben."
           place "th-lauf" Find (at ThetaSites.delay) "Drei Zahnkränze" 7400. 185
               "drei Uhren im Osten. Flieg mit gleichmäßigem Schub durch alle drei und die mittlere zeigt dir die verlorene Zeit"
               "Dein Flug dauerte in der Mitte eine Millisekunde länger als an den Enden. Jetzt können wir die alten Aufnahmen zeitlich sortieren."
           place "th-linse" Hazard (at ThetaSites.lens) "Gebogene Geröllbahnen" 7300. 205
               "drei Stimmgabeln unter den Steinringen. Lass dich von der Schwerkraft von einer zur nächsten ziehen"
               "Die drei Gabeln messen dieselbe Masse. Auf dem Foto dazwischen ist nichts. Lind hat das Bild neben die Waage gehängt."
           place "th-klinik" Landmark (ZoneSight ("Klinikzentrum »Aesculap«",ThetaLayout.clinic,450.)) "Kreisende Krankenstation" 5500. 50
               "einen Klinikring über Theta. Die Sanitäter dort flicken sogar Risse in der Außenhaut"
               "Die Klinik hört den Puls der Patienten auf einer eigenen Leitung. Die war früher mit dem Archiv verbunden. Das gab seltsame Diagnosen."
           place "th-stift" Wanderer DriftPlace "Grüne Schreibspur" 5000. 100
               "ein grünes Hecklicht unter dem Hafen. Bleib dran, bis der Schreiber dein Flugbuch kopiert hat"
               "Der Bleistift hat deinen Kurs aufgezeichnet. Er hält die letzte Minute im Speicher, falls einer von euch verloren geht."
           { wreck "th-vier" "baender-horchpod" "einen abgerissenen Horchpod direkt neben Theta"
                 "Ohr Vier hat aufgehört zu senden. Auf der Stationsuhr läuft seine letzte Schicht noch immer weiter."
             with Sector=ThetaLayout.sector }
           place "th-uhr" Find (IndexPlace 8) "Verstimmte Zeitmarke" 4800. 0
               "eine Uhr zwischen Hafen und großem Spiegel. Der Wartungsstecker sitzt lose"
               "Die Zeitmarke stimmt wieder. Zum ersten Mal seit Wochen können wir alle neun Empfänger zusammen einschalten."
           place "th-auge" Find (IndexPlace 9) "Zwei stumme Empfänger" 5700. 0
               "ein Paar fremder Spiegel weit draußen. Sie hören denselben Schlag mit einem Umlauf Abstand"
               "Beide Aufnahmen passen aufeinander. Die Pause dazwischen ist exakt eine Spulenlänge."
           place "th-ring" Find (OuterPlace 4) "Gebrochene Kreislinie" 5600. 0
               "ein loses Ringstück hinter den Sperrbojen. Über das Außenband findest du die Bruchkante"
               "Die Keramik antwortet einen Puls zu früh. Wenn du die zweite Frequenz verlängerst, landest du in Eissen." |]

    let private nordermuendPlaces =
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

    let places = Array.concat [basePlaces; workshops; echoPlaces; keplerPlaces; thetaPlaces; nordermuendPlaces]
    let forSector (sector: int) = places |> Array.filter (fun p -> p.Sector = sector)

    let forSight (sector: int) (name: string) =
        places |> Array.tryFind (fun p ->
            p.Sector = sector &&
            match p.Source with
            | SightPlace n -> n = name
            | ZoneSight (n, _, _) -> n = name
            | Workshop i -> OfenSites.all.[i].Site.Name = name
            | _ -> false)

    let forWreck (id: string) =
        places |> Array.tryFind (fun p -> p.Source = WreckPlace id)

    let forDrift (sector: int) =
        places |> Array.tryFind (fun p -> p.Sector = sector && p.Source = DriftPlace)

    let byKey (key: string) = places |> Array.tryFind (fun p -> p.Key = key)

    /// Ort zum Eintrag des Ortsverzeichnisses, falls er den Lebenszyklus durchläuft.
    let forIndex (site: int) =
        places |> Array.tryFind (fun p -> p.Source = IndexPlace site)

    let forOuter route =
        places |> Array.tryFind (fun p -> p.Source = OuterPlace route)

    /// Mittelpunkt und Ausdehnung eines Ortes. Das Wanderfeld braucht seine aktuelle Lage.
    let extent (place: DiscoveryPlace) (drift: Vec3 option) : (Vec3 * float) option =
        match place.Source with
        | SightPlace name ->
            SectorSights.forSector place.Sector
            |> Array.tryFind (fun s -> s.Name = name)
            |> Option.map (fun s -> s.Position, s.Radius)
        | ZoneSight (_, centre, radius) -> Some (centre, radius)
        | Workshop i ->
            let site = OfenSites.all.[i].Site
            Some (site.Position, site.Radius)
        | WreckPlace id ->
            WreckFields.forSector place.Sector
            |> Array.tryFind (fun w -> w.Stock.Id = id)
            |> Option.map (fun w -> w.Position, 40.0)
        | DriftPlace ->
            if place.Sector = EchoLayout.sector then drift |> Option.map (fun centre -> centre, 130.)
            elif place.Sector = ThetaLayout.sector then drift |> Option.map (fun centre -> centre, 115.)
            elif place.Sector = KeplerLayout.sector then drift |> Option.map (fun centre -> centre, 85.)
            elif place.Sector = NordermuendLayout.sector then drift |> Option.map (fun centre -> centre, 180.)
            elif place.Sector = 1 then drift |> Option.map (fun centre -> centre, 140.0)
            else
                match drift, DriftStream.orbit place.Sector with
                | Some centre, Some orbit -> Some (centre, orbit.Tube)
                | _ -> None
        | IndexPlace site ->
            SectorPoi.sites |> Array.tryFind (fun s -> s.Id = site) |> Option.map (fun s -> s.Position, 50.0)
        | OuterPlace route ->
            if route >= 0 && route < OuterRoutes.sites.Length then Some (OuterRoutes.sites.[route].Origin, 120.0)
            else None

    /// Feste Orte ändern ihre Lage nie; nur das Wanderfeld wird jedes Mal neu gefragt.
    let private fixedExtent = places |> Array.map (fun p -> if p.Source = DriftPlace then None else extent p None)

    let private stages = System.Collections.Generic.Dictionary<string, DiscoveryStage>()
    let private peil = System.Collections.Generic.Dictionary<string, float>()
    let private leads = Array.create<string option> Universe.sectors.Length None
    let mutable private activeSector = 0
    let mutable private quiet = 0.0
    let private random = System.Random()

    let stage (place: DiscoveryPlace) =
        match stages.TryGetValue place.Key with
        | true, s -> s
        // Die Adresse des öffentlichen Krankenhauses steht im Hafenverzeichnis.
        | _ when place.Key="th-klinik" -> DiscoveryStage.Named
        | _ -> DiscoveryStage.Unknown

    /// Fortschritt einer laufenden Peilung (0 bis 1).
    let peilProgress (place: DiscoveryPlace) =
        match peil.TryGetValue place.Key with
        | true, t -> min 1.0 (t / PeilSeconds)
        | _ -> 0.0

    /// Ein Ort ist benannt, wenn Name und Entfernung angezeigt werden dürfen.
    let isNamed (place: DiscoveryPlace) = stage place >= DiscoveryStage.Named

    /// Hebt einen Ort mindestens auf »benannt«, etwa wenn ein alter Spielstand ihn schon kennt.
    let know (place: DiscoveryPlace) =
        if stage place < DiscoveryStage.Named then stages.[place.Key] <- DiscoveryStage.Named

    /// Die laufende Spur, falls es eine gibt.
    let currentLead () = leads.[activeSector] |> Option.bind byKey
    let isLead (place: DiscoveryPlace) = leads.[place.Sector] = Some place.Key
    let examined key = byKey key |> Option.exists (fun p -> stage p = DiscoveryStage.Examined)

    /// Merker der Bauwerke (gelieferte Tonnen, gehobene Funde): kleine Zähler, die mit dem Spielstand reisen.
    let private marks = System.Collections.Generic.Dictionary<string, int>()

    [<Literal>]
    let MaxMarks = 20

    [<Literal>]
    let MaxMarkValue = 100000

    let private markKey (key: string) =
        key.Length > 0 && key.Length <= 32
        && key |> Seq.forall (fun c -> (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c = '-')

    /// Wert eines Merkers (0, wenn er nie gesetzt wurde).
    let mark (key: string) =
        match marks.TryGetValue key with
        | true, n -> n
        | _ -> 0

    let setMark (key: string) (value: int) =
        if markKey key then marks.[key] <- max 0 (min MaxMarkValue value)

    /// Spielstand: "Kennung:Stufe" für jeden Ort, der nicht mehr unbekannt ist, dazu "spur:Kennung"
    /// und "merk:Name:Wert" für jeden gesetzten Merker.
    let saved () : string[] =
        Array.concat
            [ places |> Array.choose (fun p ->
                let s = stage p
                if s = DiscoveryStage.Unknown || (p.Key = "th-klinik" && s = DiscoveryStage.Named) then None
                else Some (p.Key + ":" + string (int s)))
              leads |> Array.choose (Option.map (fun key -> "spur:" + key))
              marks |> Seq.filter (fun kv -> kv.Value > 0) |> Seq.sortBy (fun kv -> kv.Key)
              |> Seq.map (fun kv -> "merk:" + kv.Key + ":" + string kv.Value) |> Seq.truncate MaxMarks |> Array.ofSeq ]

    type private Entry =
        | StageEntry of string * DiscoveryStage
        | LeadEntry of string
        | MarkEntry of string * int

    let private parse (entry: string) =
        match entry.Split ':' with
        | [| "spur"; key |] when (byKey key).IsSome -> Some (LeadEntry key)
        | [| "merk"; key; value |] when markKey key ->
            match System.Int32.TryParse value with
            | true, n when n >= 1 && n <= MaxMarkValue -> Some (MarkEntry (key, n))
            | _ -> None
        | [| key; level |] when (byKey key).IsSome ->
            match System.Int32.TryParse level with
            | true, n when n >= 1 && n <= 3 -> Some (StageEntry (key, enum<DiscoveryStage> n))
            | _ -> None
        | _ -> None

    /// Kennung eines Eintrags für die Doppelprüfung: Merker zählen mit ihrem Namen.
    let private entryId (entry: string) =
        let parts = entry.Split ':'
        if parts.[0] = "merk" && parts.Length > 1 then "merk:" + parts.[1]
        elif parts.[0] = "spur" then
            match byKey parts.[1] with Some p -> "spur:" + string p.Sector | None -> entry
        else parts.[0]

    let valid (entries: string[]) =
        not (isNull (box entries))
        && entries.Length <= places.Length + leads.Length + MaxMarks
        && entries |> Array.forall (fun e -> (box e :? string) && (parse e).IsSome)
        && (entries |> Array.map entryId |> Array.distinct |> Array.length) = entries.Length
        && (entries |> Array.filter (fun e -> e.StartsWith "merk:") |> Array.length) <= MaxMarks

    let restore (entries: string[]) =
        stages.Clear()
        peil.Clear()
        marks.Clear()
        Array.fill leads 0 leads.Length None
        activeSector <- 0
        OfenSurvey.reset ()
        quiet <- 0.0
        if valid entries then
            for e in entries do
                match parse e with
                | Some (StageEntry (key, s)) -> stages.[key] <- s
                | Some (LeadEntry key) ->
                    match byKey key with
                    | Some p ->
                        activeSector <- p.Sector
                        leads.[p.Sector] <- Some key
                    | None -> ()
                | Some (MarkEntry (key, n)) -> marks.[key] <- n
                | None -> ()
            // Eine Spur auf einen schon vermessenen Ort ist erledigt.
            for i in 0..leads.Length-1 do
                if Option.exists examined leads.[i] then leads.[i] <- None
        OfenSurvey.depotRunning <- examined OfenSites.depot.Key

    /// Erkundungsgrad eines Sektors: untersuchte und alle verzeichneten Orte.
    let progress (sector: int) =
        let list = forSector sector
        list |> Array.filter (fun p -> stage p = DiscoveryStage.Examined) |> Array.length, list.Length

    /// Zielt die Nase auf den Ort? Große Körper füllen einen weiteren Kegel.
    let aimed (player: Vec3) (forward: Vec3) (centre: Vec3) (radius: float) =
        let toPlace = centre - player
        let d = Vec3.length toPlace
        if d < 1.0 then true
        else
            let half = max AimHalfAngle (atan (radius / d))
            Vec3.dot forward toPlace / d >= cos half

    /// Wählt die nächste Spur: ein noch nicht vermessener Ort des Sektors, bevorzugt einer
    /// ohne Namen. `roll` (0 bis 1) ist der Zufall.
    let pickLead (sector: int) (except: string) (roll: float) =
        let open' = forSector sector |> Array.filter (fun p -> p.Key <> except && stage p < DiscoveryStage.Examined)
        let nameless = open' |> Array.filter (fun p -> stage p < DiscoveryStage.Named)
        let pool = if nameless.Length > 0 then nameless else open'
        if pool.Length = 0 then None
        else Some pool.[min (pool.Length - 1) (int (roll * float pool.Length))]

    let private setLead (place: DiscoveryPlace) =
        leads.[place.Sector] <- Some place.Key
        // Wer eine Spur hat, weiß zumindest, dass da etwas ist.
        if stage place = DiscoveryStage.Unknown then stages.[place.Key] <- DiscoveryStage.Noticed

    /// Pro Frame im ruhigen Flug. `forward` ist die Nasenrichtung (normiert).
    /// Liefert die Ereignisse dieses Frames; ein Ort steigt höchstens bis zur Untersuchung.
    let private advance completed (sector: int) (player: Vec3) (forward: Vec3) (drift: Vec3 option) (dt: float) : DiscoveryEvent list =
        if activeSector <> sector && sector >= 0 && sector < leads.Length then
            activeSector <- sector
            quiet <- 0.
            peil.Clear()
        let mutable events = []
        for i in 0 .. places.Length - 1 do
            let place = places.[i]
            if place.Sector = sector then
                let ext = if place.Source = DriftPlace then extent place drift else fixedExtent.[i]
                match ext with
                | None -> ()
                | Some (centre, radius) ->
                    let edge = max 0.0 (Vec3.distance player centre - radius)
                    let surveyed =
                        match place.Source with
                        | Workshop _ -> completed = Some place.Key
                        | _ when sector = ThetaLayout.sector -> completed = Some place.Key
                        | ZoneSight _ | WreckPlace _ | IndexPlace _ | OuterPlace _ when sector = EchoLayout.sector ->
                            completed = Some place.Key
                        | ZoneSight _ when sector = KeplerLayout.sector && place.ExamineRange <= 0.0 ->
                            completed = Some place.Key
                        | _ when sector = NordermuendLayout.sector && place.ExamineRange <= 0.0 ->
                            completed = Some place.Key
                        | _ -> edge <= place.ExamineRange
                    let mutable s = stage place
                    if s = DiscoveryStage.Unknown && edge <= place.LureRange then
                        s <- DiscoveryStage.Noticed
                        stages.[place.Key] <- s
                        events <- PlaceNoticed place :: events
                    if s = DiscoveryStage.Noticed then
                        let t = match peil.TryGetValue place.Key with | true, t -> t | _ -> 0.0
                        let t =
                            if edge <= place.PeilRange && aimed player forward centre radius then t + dt
                            else max 0.0 (t - dt)
                        peil.[place.Key] <- t
                        if edge <= place.NameRange || t >= PeilSeconds then
                            s <- DiscoveryStage.Named
                            stages.[place.Key] <- s
                            peil.Remove place.Key |> ignore
                            if not surveyed then events <- PlaceNamed place :: events
                    if s < DiscoveryStage.Examined && surveyed then
                        stages.[place.Key] <- DiscoveryStage.Examined
                        if place.Key = OfenSites.depot.Key then OfenSurvey.depotRunning <- true
                        peil.Remove place.Key |> ignore
                        let wasLead = isLead place
                        events <- PlaceExamined (place, wasLead) :: events
                        // Wer einen Ort erreicht, bekommt die nächste Spur (oder behält seine).
                        if wasLead || leads.[sector].IsNone then
                            leads.[sector] <- None
                            match pickLead sector place.Key (random.NextDouble()) with
                            | Some next ->
                                setLead next
                                events <- LeadSet (next, Some place) :: events
                            | None -> ()
        // Die erste Spur legt der Funk nach einer Weile im Sektor, ohne dass man etwas erreicht hat.
        if sector >= 0 && sector < leads.Length && leads.[sector].IsNone then
            quiet <- quiet + dt
            if quiet >= FirstLeadDelay then
                quiet <- 0.0
                match pickLead sector "" (random.NextDouble()) with
                | Some next ->
                    setLead next
                    events <- LeadSet (next, None) :: events
                | None -> ()
        List.rev events

    let update sector player forward drift dt = advance None sector player forward drift dt

    // Die vorhandenen Fundsysteme entscheiden selbst über eine gelungene
    // Bergung. Alte Spielstände übernehmen diese Abschlüsse ohne zweite Prämie.
    let private resolvedElsewhere poi outer wreckDone (p: DiscoveryPlace) =
        match p.Source with
        | IndexPlace id -> SectorPoi.doneAt poi SectorPoi.sites.[id]
        | OuterPlace route -> OuterRoutes.has outer route
        | WreckPlace _ -> wreckDone
        | _ -> false

    let private restoreResolved sites poi outer wreckDone =
        for p in sites do
            if resolvedElsewhere poi outer wreckDone p then
                stages.[p.Key] <- DiscoveryStage.Examined
                if isLead p then leads.[p.Sector] <- None

    let restoreEcho poi outer mika = restoreResolved echoPlaces poi outer mika
    let restoreTheta poi outer ear = restoreResolved thetaPlaces poi outer ear
    let restoreNordermuend poi outer kormoran = restoreResolved nordermuendPlaces poi outer kormoran

    let updateKepler player forward time dt completed unit00 =
        advance completed KeplerLayout.sector player forward (Some unit00) dt

    let private resolve sites completed poi outer wreckDone =
        match completed with
        | Some _ -> completed
        | None ->
            sites |> Array.tryPick (fun p ->
                if stage p < DiscoveryStage.Examined && resolvedElsewhere poi outer wreckDone p then Some p.Key
                else None)

    let updateNordermuend player forward time dt completed poi outer kormoran =
        let resolved = resolve nordermuendPlaces completed poi outer kormoran
        let convoyPos, _, _ = NordermuendCycle.convoyPose time
        advance resolved NordermuendLayout.sector player forward (Some convoyPos) dt

    let updateEcho player forward time dt completed poi outer mika =
        let resolved = resolve echoPlaces completed poi outer mika
        advance resolved EchoLayout.sector player forward (Some (EchoCycle.courier time)) dt

    let updateTheta player forward time dt completed poi outer ear =
        let resolved = resolve thetaPlaces completed poi outer ear
        advance resolved ThetaLayout.sector player forward (Some (ThetaCycle.probe time)) dt

    let updateFlight sector player forward drift dt speed heat time scan =
        let nearby =
            if sector <> 1 then None
            else
                workshops |> Array.tryPick (fun p ->
                    match p.Source with
                    | Workshop i when stage p <> DiscoveryStage.Examined ->
                        let w = OfenSites.all.[i]
                        if Vec3.distanceSq w.Site.Position player <= 430.*430. then Some w else None
                    | _ -> None)
        let completed, consumed = OfenSurvey.update nearby player forward speed heat time dt scan
        advance completed sector player forward drift dt, consumed

    /// Anzeigename eines benannten Ortes.
    let name (place: DiscoveryPlace) =
        match place.Source with
        | SightPlace n -> n
        | ZoneSight (n, _, _) -> n
        | Workshop i -> OfenSites.all.[i].Site.Name
        | WreckPlace id ->
            WreckFields.forSector place.Sector
            |> Array.tryFind (fun w -> w.Stock.Id = id)
            |> Option.map (fun w -> w.Name) |> Option.defaultValue place.Unknown
        | DriftPlace ->
            if place.Sector = EchoLayout.sector then EchoCycle.courierName
            elif place.Sector = ThetaLayout.sector then ThetaCycle.probeName
            elif place.Sector = KeplerLayout.sector then "Drohne »UNIT-00«"
            elif place.Sector = NordermuendLayout.sector then "Lotsenverband »Norderstrom«"
            elif place.Sector = 1 then "Tiegel-Konvoi »Glutfluss«"
            else DriftStream.orbit place.Sector |> Option.map (fun o -> o.Name) |> Option.defaultValue place.Unknown
        | IndexPlace site -> SectorPoi.sites |> Array.tryFind (fun s -> s.Id = site) |> Option.map (fun s -> s.Name) |> Option.defaultValue place.Unknown
        | OuterPlace route ->
            if route >= 0 && route < OuterRoutes.sites.Length then OuterRoutes.sites.[route].Name
            else place.Unknown

    let private speakersFor sector =
        if sector = EchoLayout.sector then [| "FUNKERIN MERLE"; "BOJENWART NACHHALL"; "HAFENBARKASSE OHNE FRAGEN"; "SCHÜRFKUTTER ESELSOHR" |]
        elif sector = ThetaLayout.sector then [| "BANDKAMMER THETA"; "MESSFÄHRE PLANETARIUM"; "KURIER TIEF IM WESTEN"; "RELAISBARKASSE RÜCKKOPPLUNG" |]
        elif sector = KeplerLayout.sector then [| "HAFENLEITUNG KEPLER-07"; "WERFTBARKASSE NIETENZÄHLER"; "MONTAGESCHLEPPER NIETENLOTTE"; "WERFT-SHUTTLE STEMPELKARTE" |]
        elif sector = NordermuendLayout.sector then [| "HAUPTKAI KRONWERK"; "LOTSE VIER"; "KONTORSCHLEPPER NORDERWALL"; "ZOLLAMT II" |]
        elif sector = 1 then [| "HÜTTENLEITSTAND"; "WERKSBARKASSE HENKELMANN"; "SCHMELZER KALLE BRUNS"; "PENDEL RUSSKEHLE" |]
        else [| "DISPO KESTREL"; "VERMESSER LOT UND LAGE"; "SCHLEPPER GRAUE LIESE"; "SCHLEPPER LANGE GRETE" |]

    let private leadLines : (string -> int -> string)[] =
        [| fun hint bonus -> sprintf "Wo du schon draußen bist: Da gibt's %s. Lot und Lage legt %d CR drauf, wenn du es vermisst." hint bonus
           fun hint bonus -> sprintf "Noch was für dein Logbuch. Einer von uns hat %s gesehen. Ich leg dir die Spur aufs Band, %d CR extra, wenn du hinfliegst." hint bonus
           fun hint bonus -> sprintf "Ein Kumpel von mir schwört, da draußen gibt's %s. Flieg hin und sag mir, ob er lügt. Sind %d CR für dich drin." hint bonus |]

    /// Funkspruch zu einer neuen Spur: Rufzeichen und Text. `roll` wählt Sprecher und Satz.
    let leadCall (lead: DiscoveryPlace) (after: DiscoveryPlace option) (roll: int) =
        let speakers = speakersFor lead.Sector
        let speaker = speakers.[abs roll % speakers.Length]
        let line =
            if lead.Sector = EchoLayout.sector then
                sprintf "Auf dem Hafenband melden sie %s. Für die Peilung gibt’s %d CR extra." lead.Hint LeadBonus
            elif lead.Sector = ThetaLayout.sector then
                sprintf "Auf Kanal sieben melden sie %s. Theta zahlt %d CR extra für eine Messung." lead.Hint LeadBonus
            elif lead.Sector = KeplerLayout.sector then
                sprintf "Werftfunk meldet draußen %s. Für die Vermessung schreibt Kepler %d CR gut." lead.Hint LeadBonus
            elif lead.Sector = NordermuendLayout.sector then
                sprintf "Die Hafenwacht verzeichnet %s. Für die Vermessung zahlt das Kontor %d CR zusätzlich." lead.Hint LeadBonus
            else leadLines.[abs (roll / speakers.Length) % leadLines.Length] lead.Hint LeadBonus
        speaker, (match after with Some p -> p.Report + " " + line | None -> line)

    /// Zufallszahl für `leadCall`.
    let roll () = random.Next(1000)

    // ---------------------------------------------------------------------------------
    //  Sektorlage: Ein neuer Einsatz meldet sich in Gütsel erst als unklares Signal.
    //  Die Farbe sagt, welche Art (Zeichensprache), Titel und Entfernung kommen erst mit
    //  der Peilung oder in der Nähe. Der Einsatz selbst ist das Untersuchen.

    /// Ab dieser Entfernung ist ein Einsatz auch ohne Peilung klar.
    let SignalNameRange = 900.0

    /// Ein Funksignal füllt bei der Peilung einen Kegel wie ein Körper dieses Radius.
    let SignalRadius = 60.0

    [<Literal>]
    let SignalMark = "lage-signal"

    /// Kennung eines Einsatzes (Titel und Ort), als Merker speicherbar.
    let signalId (op: SectorOp) =
        let text = sprintf "%s|%.0f|%.0f|%.0f" op.Title op.Position.X op.Position.Y op.Position.Z
        let mutable h = 17
        for c in text do h <- (h * 31 + int c) % 99991
        h + 1

    let mutable private signalPeil = 0.0
    let mutable private signalFor = 0

    /// In den ausgebauten Sektoren beginnt ein Einsatz als unklarer Kontakt.
    let signalLife (op: SectorOp) = (op.Sector >= 0 && op.Sector <= ThetaLayout.sector) || op.Sector = NordermuendLayout.sector

    /// Ist der Einsatz klar (Titel, Ort, Entfernung)?
    let signalNamed (op: SectorOp) = not (signalLife op) || mark SignalMark = signalId op

    /// Peilfortschritt für das laufende unklare Signal (0 bis 1).
    let signalProgress (op: SectorOp) =
        if signalFor = signalId op then min 1.0 (signalPeil / PeilSeconds) else 0.0

    /// Sinn des Signals in der Zeichensprache (WELT_REGELN §6), ohne Titel.
    let signalSense (op: SectorOp) =
        match op.Kind with
        | Lifeboat -> "Weißes Blitzlicht: Leben in Not"
        | Flotsam -> "Bernstein: Bergungsgut"
        | Distress | Bounty -> "Rot: Not oder Gefahr"

    /// Ein Frame für das laufende Angebot. Liefert true, wenn es gerade klar geworden ist.
    let updateSignal (op: SectorOp option) (player: Vec3) (forward: Vec3) (dt: float) =
        match op with
        | Some op when not (signalNamed op) ->
            let id = signalId op
            if signalFor <> id then
                signalFor <- id
                signalPeil <- 0.0
            if aimed player forward op.Position SignalRadius then signalPeil <- signalPeil + dt
            else signalPeil <- max 0.0 (signalPeil - dt * 2.0)
            if signalPeil >= PeilSeconds || Vec3.distance player op.Position <= SignalNameRange then
                setMark SignalMark id
                signalPeil <- 0.0
                true
            else false
        | _ -> false
