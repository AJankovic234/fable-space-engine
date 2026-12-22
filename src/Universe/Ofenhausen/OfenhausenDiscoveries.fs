namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module OfenhausenDiscoveries =
    let places : DiscoveryPlace[] =
        [| { landmark "of-taukranz" OfenHabitats.taukranz.Name "Unbekannter Kühlring" 5400.0 85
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

    let workshops =
        OfenSites.all |> Array.mapi (fun i w ->
            { Key=w.Key; Sector=1; Class=Find; Source=Workshop i
              Unknown=w.Unknown; LureRange=w.Lure; NameRange=570.; PeilRange=1950.
              ExamineRange=0.; Fee=w.Fee; Hint=w.Hint; Report=w.Report })
