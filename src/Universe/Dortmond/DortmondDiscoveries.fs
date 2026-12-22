namespace SpaceEngine

open DiscoverySites

[<RequireQualifiedAccess>]
module DortmondDiscoveries =
    let places =
        [| rimSite RimSites.dortmond "dm-kapseln" Find RimSites.capsules "Drei Kapseln am Träger" 145
               "eine leere Halterung am Kapselrechen. Langsam heranfliegen und mit G das Register lesen"
               "Zwölf Menschen sind in Boot drei gestiegen. Der Rechen hat das Boot schon beim Aussetzen als geborgen gezählt. Der Suchdienst hat den Eintrag korrigiert."
           rimSite RimSites.dortmond "dm-schere" Find RimSites.shears "Gelbe Schneidbacken" 165
               "einen heißen Rumpfabschnitt. In der Schnittpause mit G den Anschluss am unteren Träger prüfen"
               "Hinter der Platte läuft noch die Notstromleitung der Westwind. Die Schicht trennt sie ab, bevor sie den nächsten Schnitt setzt."
           rimSite RimSites.dortmond "dm-westwind" Find RimSites.westwind "Offene Rumpfspanten" 185
               "eine Lücke im Ladeplan der Westwind. Ein Durchflug durch die Spanten reicht für den Abgleich"
               "Zwei leere Kernhalterungen tragen frische Schnittspuren. Jemand war vor den Schleppern hier."
           rimSite RimSites.dortmond "dm-boot" Find DortmondSites.lifeboat "Weißes Notlicht" 190
               "einen weißen Blitz tief unter den Toren. Langsam anfliegen und die Kennung mit G bestätigen"
               "Boot drei antwortet. Alle zwölf leben. Mathilde hat die Position und schickt ihre Barkasse."
           rimSite RimSites.dortmond "dm-mathilde" Find DortmondSites.tender "Zwei helle Decks mit einer Brücke" 155
               "eine freie Bucht zwischen zwei Krankenstationen. In der Mitte anhalten und mit G die Funkbrücke prüfen"
               "Die Verbindung steht. Die Ärztin kann jetzt mit den Rettungsbooten sprechen, solange die Schleusen besetzt sind."
           rimSite RimSites.dortmond "dm-speicher" Find DortmondSites.recorder "Drei Greifarme" 180
               "einen geborgenen Flugschreiber. Den orangefarbenen Speicher anpeilen und mit G auslesen"
               "Die Westwind hat ihre Boote vor dem ersten Treffer ausgesetzt. Die Besatzung wusste, was auf sie zukam."
           rimSite RimSites.dortmond "dm-waage" Find DortmondSites.scale "Ein Licht wandert am Innenring" 245
               "eine verstimmte Massenwaage im Osten. Den hellen Abschnitt am Innenrand durchfliegen"
               "Die Waage hat pro Zug sechs Tonnen zu viel gemeldet. Die Schlepper bekommen ihre einbehaltene Prämie zurück."
           rimSite RimSites.dortmond "dm-kran" Find DortmondYard.crane "Last unter einer Gitterbrücke" 185
               "eine Schieflage am Kran. In der Hubpause das gelbe Pult am Fuß mit G prüfen"
               "Die Bremse hält. Ein verbogener Lasthaken zieht die Traverse nach Steuerbord. Der Kranführer setzt die Last ab."
           rimSite RimSites.dortmond "dm-ofen" Hazard DortmondYard.furnace "Glühende Ofenmündungen" 165
               "einen Ausfall der Temperaturfühler. Während der Schmelze aus 340 bis 500 Metern mit G messen"
               "Die Temperatur steigt nur im linken Ofen. Der Leitstand drosselt dort die Zufuhr und hält den zweiten Ofen in Betrieb."
           rimSite RimSites.dortmond "dm-seil" Find DortmondYard.cable "Zwei gegenläufige Trommeln" 175
               "ein gedehntes Schleppseil. Für die Messung mit 30 bis 90 Metern pro Sekunde zwischen den Trommeln durchfliegen"
               "Die mittlere Litze ist gerissen. Das Seil trägt noch eine Barkasse. Für schwere Rümpfe ist es gesperrt."
           rimSite RimSites.dortmond "dm-presse" Find DortmondYard.press "Schrottpakete auf einer Rampe" 110
               "einen freien Posten an der Presse. Vom Auslauf aus mit G übernehmen. In der Schnittpause gibt es Kerne"
               "Die Presse hat den Posten ausgebucht. Die übrigen Pakete gehen an die Werft."
           rimSite RimSites.dortmond "dm-boje" Find DortmondTransfer.beacon "Drei Blitze am Schüsselrand" 175
               "ein Abwurfsignal über dem Ostfeld. Von vorn den hellen Sender am Schüsselrand anpeilen und mit G lesen"
               "Die Brücke der Westwind hat den Abwurf selbst ausgelöst. Im Funkbuch stehen zwei Seriennummern und der Ruf der Alke."
           rimSite RimSites.dortmond "dm-alke" Find DortmondTransfer.tug "Zwei orange Schubarme" 165
               "ein Schubboot tief unter dem Trümmerstrom. Zwischen die Arme fliegen, abbremsen und mit G die Kupplung auslesen"
               "Auf dem Kuppler der Alke sitzen noch zwei rote Siegel der Westwind. Der Bootsführer hat den Empfang am Bremsstand quittiert."
           rimSite RimSites.dortmond "dm-bremse" Find DortmondTransfer.brake "Türkiser und gelber Rahmen" 245
               "zwei Lastspuren auf der Bremsstrecke im Westen. Durch Türkis einfliegen und bis Gelb auf höchstens 25 Meter pro Sekunde abbremsen"
               "Beide Behälter kamen unversehrt an. Der Bremsmeister schickte sie mit der ersten Barkasse zum Notstromwerk."
           rimSite RimSites.dortmond "dm-linde" Find DortmondRefuge.linden "Warme Fensterreihen am Frachter" 205
               "wieder Licht auf dem Wohnschiff. Mit G die Zähler an beiden Schiffsseiten lesen"
               "Auf der Linde laufen die Luftwäscher beider Decks. Die Familien können aus dem Maschinenraum zurück in ihre Kabinen."
           rimSite RimSites.dortmond "dm-bruecke" Find DortmondRefuge.bridge "Zwei übereinanderliegende Leitungsfenster" 180
               "eine umgelegte Stromleitung. Durch die türkise Öffnung zwischen den Masten fliegen"
               "Leitung zwölf versorgt die Linde auch dann, wenn die Schere läuft. Die Werft kann das alte Kabel jetzt kappen."
           rimSite RimSites.dortmond "dm-strom" Find DortmondRefuge.power "Zwei blaue Reaktorblöcke" 160
               "einen zweiten Generator hoch über dem Trümmerstrom. Zwischen den Blöcken vier Sekunden stillhalten"
               "Beide Reaktoren laufen mit frisch eingesetzten Plasmakernen. Die Ladebucht öffnet sich, sobald die sechs Übergabebelege vorliegen." |]
