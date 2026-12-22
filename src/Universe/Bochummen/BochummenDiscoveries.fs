namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module BochummenDiscoveries =
    let places =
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
               "Die Keramik antwortet einen Puls zu früh. Wenn du die zweite Frequenz verlängerst, landest du in Eissen."
           place "th-pol" Hazard (at ThetaFields.magnet) "Zwei wechselnde Pollichter" 6800. 185
               "eine seitliche Drift hinter dem Nachtbus. Zwischen den Polen gegensteuern und mittig durchfliegen"
               "Der Feldwechsel folgt der Bandmaschine. Im Horchfenster zieht es dich zum anderen Pol. Mit der Bremse kannst du den Gleiter jederzeit stabilisieren."
           place "th-garten" Landmark (at ThetaFields.cage) "Ein Baum im Drahtgeflecht" 6100. 160
               "ein grünes Licht unter dem Doppelauge. Von oben über der Krone zur Ruhe kommen"
               "Die Techniker haben den ersten Samen im Schirm eines Empfängers gezogen. Im Garten lädt dein Schild auch während des Rücklaufs."
           place "th-faecher" Find (at ThetaFields.fan) "Ein wandernder Schatten" 7200. 235
               "eine Lücke hoch über dem Doppelauge. Durch den Schatten des fehlenden Flügels fliegen"
               "Im Schatten der Lamellen kühlen die Waffenspulen schlagartig ab. Der fehlende Flügel wurde vor dem ersten Funkspruch ausgebaut."
           place "th-nachlauf" Find (at ThetaSignals.recorder) "Zwei Kämme aus blauem Licht" 7300. 220
               "einen zweiten Gleiter über dem Relais. Sechs Sekunden bei den Lichtkämmen bleiben und mit G beide Kennungen vergleichen"
               "Der zweite Gleiter fliegt deinen Kurs mit sechs Sekunden Verspätung. Das erklärt den alten Notruf nicht. Auf Seras Band kam die zweite Stimme zu früh."
           place "th-umkehr" Landmark (at ThetaSignals.reflector) "Gegenläufige Lichtwellen" 7200. 190
               "einen Spiegel unterhalb der Nachtzeile. Auf die Mitte zufliegen und mit G den Rückstoß auslösen"
               "Die Spulen werfen den Gleiter zurück. Die Nase bleibt auf Kurs. Früher haben die Lotsen so beim Rückwärtsflug eine defekte Düse ersetzt."
           place "th-horizont" Find (at ThetaSignals.horizon) "Schräge Skala mit einer goldenen Marke" 6700. 205
               "eine gekippte Fluglage westlich von Seras Posten. Die Kabine mit Q oder E auf die Skala rollen und hindurchfliegen"
               "Die Markierung lag auf dem alten Band unten. Jemand hat die Aufnahme beim Überspielen um eine halbe Drehung versetzt."
           place "th-deck" Landmark (at ThetaSignals.district) "Drei dunkle Wohnwagen" 7100. 180
               "einen stillen Hilferuf unter dem Ohr des Westens. Mit G am unteren Anschluss 25 Schildpunkte für den Notstart abgeben"
               "Die Heizung läuft wieder. Hinter den Fenstern hängen die Leute ihre Decken zum Trocknen auf. Sie haben Seras Ruf schon vor dem Stromausfall gehört." |]
