namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module DocksburgDiscoveries =
    // Docksburg (Orbitalwerft Kepler-07): leer gefegter Mega-Werftraum mit Eiswelt,
    // Groß-Wundern, fünf Außenbereichen und acht neuartigen Sonder-POIs.
    let places =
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
