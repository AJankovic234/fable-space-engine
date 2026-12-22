namespace SpaceEngine

module SectorPoi =
    type Kind = Depot of CommodityId * int | ReceiverPair | Maintenance | CalibrationRing
    type Site =
        { Id: int; Sector: int; Kind: Kind; Name: string; Position: Vec3; Fee: int; Report: string }

    // Neue Orte erhalten neue, feste Ids. Die Reihenfolge entspricht dem Index.
    let private site id sector kind name x y z fee report =
        { Id = id; Sector = sector; Kind = kind; Name = name; Fee = fee; Report = report
          Position = Universe.sectors.[sector].Outpost.Position + Vec3(x,y,z) }

    let sites =
        [| site 0 0 (Depot (CommodityId.FuelCells,3)) "Zellenbunker Sieben" 1100. 1300. -700. 85 "Drei Zellen aus der alten Schichtreserve sind verladen. Auf dem Schott steht noch die Kreidezahl der letzten Inventur."
           site 1 0 CalibrationRing "Haldens Eichbogen" -2600. -1900. 2200. 270 "Die Flugzeit zwischen den Lichtschranken stimmt wieder mit Haldens Erzkarte überein."
           site 2 1 Maintenance "Pumpwerk »Dicke Luft«" 1150. -375. -1060. 175 "Die zweite Pumpe läuft. Der Nachtdienst kann den Kühlkreis wieder unter Druck setzen, und in Schacht neun wird die Luft ein wenig dünner vom Ruß."
           site 3 1 (Depot (CommodityId.PlasmaCores,2)) "Schmelzreserve »Nachschicht«" 3190. 470. 1790. 160 "Zwei abgekühlte Kerne aus der letzten Ofencharge sind verladen. Jemand hat mit Kreide »Schicht im Schacht« an die Klappe geschrieben."
           site 4 2 ReceiverPair "Schwesternfunk" -940. 320. 1390. 205 "Aus den beiden Empfangsspuren lässt sich die Anflugliste der verschollenen Lazarettfähre lesen."
           site 5 2 Maintenance "Quarantänefähre Edda" -2690. -540. -2760. 305 "Eddas Luftschleuse hält wieder Druck. Die Krankenbucht hat ihren Heimathafen gerufen."
           site 6 3 CalibrationRing "Keplers Nullmaß" -1330. 420. -730. 180 "Mit der neuen Referenzzeit kann die Werft die Schubregler ihrer Schlepper abgleichen."
           site 7 3 (Depot (CommodityId.TitaniumScrap,6)) "Materialprahm Marga" 3260. -490. 2170. 195 "Sechs Titanbündel sind vom stillgelegten Materialprahm übernommen."
           site 8 4 Maintenance "Uhrmacherplattform" 1210. -360. 980. 190 "Die Atomuhr hält ihren Takt. Das Horchgitter empfängt seine Zeitmarke wieder."
           site 9 4 ReceiverPair "Das stumme Doppelauge" 3130. 820. -2240. 365 "Die beiden fremden Spiegel zeigen denselben Puls mit genau einem Umlauf Abstand."
           site 10 5 (Depot (CommodityId.MedSupplies,3)) "Sanitätsdepot 6" 1450. 310. 590. 135 "Drei versiegelte Med-Module aus dem äußeren Sanitätslager sind an Bord. Laut Etikett waren sie für Platin-Kennungen reserviert."
           site 11 5 CalibrationRing "Eklipsenlinie" 2210. -630. -3220. 330 "Der Durchflug bestimmt den Eintritt des nächsten Schattens für den Lotsendienst."
           site 12 6 CalibrationRing "Eislot" -1320. -300. 1020. 160 "Die Destille hat die Driftmessung und kann die nächste Eisernte ansetzen."
           site 13 6 ReceiverPair "Frostharfe" -2410. 760. -2890. 340 "Zwei Echos ergeben das Profil eines Hohlraums unter der Eisrinde."
           site 14 7 Maintenance "Druckglocke Neun" 1040. 505. -1320. 245 "Die Bergungscrew kann das geflutete Deck wieder über die Druckglocke erreichen."
           site 15 7 (Depot (CommodityId.NavData,3)) "Kurierrahmen Ulla" 3150. -550. 2430. 240 "Drei unversehrte Nav-Kassetten sind aus dem Übergabefach geborgen."
           site 16 8 ReceiverPair "Schattentelegraph" 1220. 405. -1060. 215 "In der Differenz der Signale liegt eine alte Lotsendurchsage für die Graue Wacht."
           site 17 8 CalibrationRing "Lotsenschleuse Nachtglas" -2310. 640. 3490. 370 "Die Wacht hat die Laufzeit durch den Nebel bestätigt. Das Lotsenfeuer ist geeicht."
           site 18 9 (Depot (CommodityId.ConsumerGoods,3)) "Zollfreilager »Südkai«" -460. -260. 1420. 220 "Drei versiegelte Kisten Konsumgüter aus dem Südkai-Freilager wurden übernommen."
           site 19 9 CalibrationRing "Eichring »Kontor-Anflug«" 3480. 940. -1380. 390 "Die Anflugstrecke vor den oberen Kontoren ist sauber eingemessen."
           site 20 7 CalibrationRing "Schleppstrecke Nord" 1045. 1552. 3675. 205 "Die Winde hat den Durchhang gemessen. Die Schlepper dürfen den nächsten Rumpf zu zweit ziehen."
           site 21 7 ReceiverPair "Suchnetz der Letzten Leine" -3025. -1808. 3005. 285 "Beide Empfänger haben dasselbe Klopfen aufgezeichnet. Es kommt aus einem versiegelten Frachtraum. Ein Bergungstrupp ist unterwegs."
           site 22 7 (Depot (CommodityId.TitaniumScrap,5)) "Schrottkahn Ilse" -325. 2422. -1105. 110 "Fünf Titanplatten sind verladen. Ilse hat jetzt genug Platz für die nächste Schicht."
           site 23 7 Maintenance "Schlepperstützpunkt Tiefkai" 645. -2888. -1295. 185 "Das defekte Ventil ist überbrückt. Zwei Schlepper können wieder mit Atemluft versorgt werden."
           site 24 8 Maintenance "Leuchtfeuer Grenzbank" 1005. 1935. 2610. 175 "Die Ersatzlampe brennt. Die Barkassen sehen die östliche Einfahrt wieder."
           site 25 8 ReceiverPair "Westpeilung der Grauen Wacht" -3095. -995. 2880. 285 "Die beiden Empfänger verorten das falsche Geleitfeuer außerhalb der Zollroute. Die Wacht gibt eine Warnung heraus."
           site 26 8 (Depot (CommodityId.NavData,3)) "Kartenfähre Ida" -325. 2805. 360. 130 "Drei aktuelle Kurskarten sind an Bord. Jede Kopie trägt den Vermerk der Lotsen, dass die Durchfahrt frei ist."
           site 27 8 CalibrationRing "Tiefenlot Süd" 275. -2735. -570. 235 "Das Lot meldet eine freie Passage unter der Staubbank. Die Wacht hat die Untergrenze neu eingetragen."
           site 28 6 Maintenance "Heizschleuse Ost" 2395. 2135. -130. 185 "Das Heizelement zieht wieder Strom. Die Barkassen können hier ihre Düsen enteisen."
           site 29 6 (Depot (CommodityId.CryoOre,4)) "Eisleichter Maja" -925. -2145. -990. 125 "Vier Einheiten Kryo-Erz sind verladen. Die Mannschaft kann den leeren Behälter zum Glasbruch zurückbringen."
           site 30 6 CalibrationRing "Frostgrenze Süd" 25. -455. 4560. 255 "Der Gefrierpunkt liegt tiefer als gestern. Raureif verlegt die Wartezone der Tanker."
           site 31 6 ReceiverPair "Gletscherhorchposten" -3295. -2115. 3230. 295 "Beide Empfänger hören denselben Riss. Die Eisernter ziehen ihre Bohrköpfe zurück, bevor sich die Scholle teilt."
           site 32 5 (Depot (CommodityId.Rations,6)) "Proviantleichter Anni" 1960. -1110. 2240. 115 "Sechs Kisten Feldrationen sind verladen. Anni hat für die Nachtwache noch einen Topf Linsensuppe warm gehalten."
           site 33 5 Maintenance "Sanitätsschlepper Trage" -3400. -1780. -2230. 230 "Die Schleuse hält wieder Druck. Der Schlepper kann auch liegende Patienten nach Lindenhof bringen."
           site 34 5 CalibrationRing "Eskortkurs Schwalbe" 320. 2140. -1510. 235 "Der neue Kurs führt die Begleitjäger hoch über den geschützten Anflug der Rettungsboote."
           site 35 5 ReceiverPair "Suchfunk Goldammer" 3800. 1560. -3530. 310 "Die Suchmannschaft hört den letzten Ruf des Konvois auf beiden Kanälen. Alle drei Beiboote haben geantwortet."
           site 36 2 Maintenance "Luftbrücke Juno" -1750. -2400. -225. 180 "Der Schlauch sitzt. Die kleinen Fähren tanken jetzt am äußeren Ende der Brücke Atemluft."
           site 37 2 CalibrationRing "Echogasse" -625. 3075. -2975. 315 "Die zweite Antwort kommt sieben Sekunden zu spät. Die Lotsen haben das falsche Leuchtfeuer aus der Karte gestrichen."
           site 38 2 (Depot (CommodityId.MedSupplies,2)) "Apothekenkahn Mila" 575. -2800. -1925. 120 "Zwei gekühlte Med-Module sind an Bord. Die alten Pfandmarken stecken noch am Verschluss."
           site 39 2 ReceiverPair "Nachtwache der Flößer" 0. -3300. 2325. 275 "Die Stimmen vom Südrand gehören einer einzigen Familie. Im Funkloch hat sich jeder Satz verdoppelt."
           site 40 4 Maintenance "Hilfeleitstelle Band 3" 525. -2500. -1525. 205 "Die Leitstelle trennt wieder Notrufe von den Zeitzeichen. Die Klinik hört mit."
           site 41 4 CalibrationRing "Pulsfenster Null" -250. -3650. 2300. 330 "Dein Durchflug markiert die kurze Pause zwischen zwei Pulsen. In dieser Lücke kommen selbst schwache Sender durch."
           site 42 4 (Depot (CommodityId.Electronics,2)) "Messkoffer Orion" -2300. 2275. 1250. 140 "Zwei versiegelte Elektronikmodule aus der alten Empfangsanlage sind an Bord."
           site 43 4 ReceiverPair "Doppelspiegel Süd" 2475. -3025. 950. 290 "Die Spiegel hören den eigenen Sender über eine Reflexion am Außenring. Die Schicht löscht den vermeintlichen Eindringling."
           site 44 0 Maintenance "Grubenwehr Ost" 1250. -1525. 2225. 160 "Der Seilzug läuft wieder. Die Grubenwehr lässt einen leeren Korb zur Probe hinab."
           site 45 0 CalibrationRing "Förderstrecke Emil" 2850. 800. 3150. 255 "Die Winde hat deinen Durchflug erfasst. Der freie Korridor reicht für zwei gegenläufige Körbe."
           site 46 0 (Depot (CommodityId.Oxygen,4)) "Wetterschacht Ida" -3300. 900. 500. 95 "Vier Flaschen Sauerstoff sind verladen. Auf jedem Ventil sitzt die rote Plombe der Grubenwehr."
           site 47 0 ReceiverPair "Klopfposten Neun" 1075. 3350. 1975. 245 "Drei Schläge, Pause, drei Schläge. Beide Geber orten den alten Förderkorb im selben Stollen."
           site 48 1 Maintenance "Rauchschleuse Drei" 1250. 2400. 1250. 195 "Die Klappe rastet wieder ein. In den Schlafkojen über der Gießhalle zieht der Rauch ab."
           site 49 1 CalibrationRing "Funkenstrecke" 300. -3500. -2525. 300 "Deine Spur zeigt, wie weit die Funken getragen werden. Die Schlepper fahren jetzt unter der Wolke durch."
           site 50 1 (Depot (CommodityId.Steel,2)) "Brammenlager Else" -525. -925. -3275. 130 "Zwei kalte Stahlbrammen liegen festgezurrt im Laderaum. Die Walzstraße ist wieder frei."
           site 51 1 ReceiverPair "Schichtglocken" 3000. -2650. 425. 260 "Die Glocken rufen um drei Minuten versetzt zum Schichtwechsel. Der Meister stellt beide auf die Zeit von Helios."
           site 52 9 Maintenance "Schlepperwache Binnenhafen" 400. 2350. 1800. 230 "Die Schleppleine hat wieder Zug. Die Wache kann auch Schiffe ohne Kontorkennung ins Becken holen."
           site 53 9 CalibrationRing "Freifahrt Unterelbe" 2325. -3575. -675. 365 "Die Lotsen haben deine Spur beglaubigt. Der Tiefgang der alten Zollkähne reicht für die Passage."
           site 54 9 (Depot (CommodityId.ConsumerGoods,4)) "Zollkahn Adele" -1775. 2925. -475. 155 "Vier freigegebene Kisten mit Geschirr stehen an Bord. Aus der letzten klingt ein leises Klirren."
           site 55 9 ReceiverPair "Havarieamt West" -2200. -3300. 750. 325 "Die Signaluhren stimmen überein. Das Sperrwerk schloss vor dem Unfall, wie es die Lotsin ausgesagt hat."
           site 56 3 Maintenance "Notdock Neptun" 1650. -2475. 50. 205 "Die Haltebacken lösen einzeln. Der Schlepper kann den beschädigten Bug aus der Form ziehen."
           site 57 3 CalibrationRing "Stapellauf Sieben" -1725. -3425. -2000. 335 "Die Werft hat den freien Weg bis zur äußeren Bake vermessen. Für den Stapellauf ist genug Platz."
           site 58 3 (Depot (CommodityId.SpareParts,3)) "Teilefähre Puck" 1275. 2775. 1625. 150 "Drei Sätze Ersatzteile sind verladen. Der letzte enthält noch die handgeschriebene Stückliste."
           site 59 3 ReceiverPair "Nietprüfstand" -2450. 3200. -50. 305 "Der zweite Hammerschlag klingt hohl. Die Werft ersetzt eine ganze Reihe Nieten vor der Abnahme."
           site 60 10 Maintenance "Schlichtungsposten Südtor" 960. 280. -1220. 220 "Die Schrankenleuchte steht wieder auf Grün. Auch unbewaffnete Kuriere passieren das Südtor ohne Verzögerung."
           site 61 10 CalibrationRing "Aquädukt-Eichring West" -2650. 240. -2150. 320 "Deine Spur bestätigt die freie Durchfahrt unter der westlichen Zufuhr."
           site 62 10 (Depot (CommodityId.Oxygen,4)) "Saatgutkahn »Linde«" -1750. -210. -400. 140 "Vier versiegelte Sauerstoffflaschen aus dem Vorrat der Akademie wurden geladen."
           site 63 10 ReceiverPair "Wetterpeilung »Aa-Bogen«" -1250. 380. -4420. 290 "Beide Pegel melden dieselbe Frontbewegung über den Rieselfeldern."
           site 64 10 (Depot (CommodityId.Rations,5)) "Proviantbarkasse »Aasee-West«" -3120. 340. -1380. 150 "Fünf versiegelte Rationskisten aus dem Stiftsspeicher liegen an Bord."
           site 65 10 Maintenance "Pegelwarte »Rieselsaum«" 620. 340. -4820. 235 "Die Sonde am Rieselsaum sendet wieder ruhige Wasserstände." |]

    let bySector = Universe.sectors |> Array.mapi (fun i _ -> sites |> Array.filter (fun s -> s.Sector = i))
    // Die ersten 28 Kennungen bleiben in den bisherigen Bitmasken. Weitere
    // Hafenaufträge erhalten eigene Listen, da JS-Bitoperationen nur 32 Bit haben.
    let legacyCount = 28
    type Log =
        { Done: int; WestFix: int; Pinned: int option; SurveyPin: string option
          ExtraDone: int[] option; ExtraWestFix: int[] option
          Adventure: int option; Endings: int[] option }
    let empty =
        { Done=0; WestFix=0; Pinned=None; SurveyPin=None; ExtraDone=None; ExtraWestFix=None
          Adventure=None; Endings=None }
    let private bit site = if site.Id < legacyCount then 1 <<< site.Id else 0
    let private contains mask ids site =
        if site.Id < legacyCount then mask &&& bit site <> 0
        else ids |> Option.exists (Array.contains site.Id)
    let doneAt log site = contains log.Done log.ExtraDone site
    let private westRead log site = contains log.WestFix log.ExtraWestFix site
    let private add site ids =
        if site.Id < legacyCount then ids
        else Some (Array.append (defaultArg ids [||]) [|site.Id|])
    let private clearReading site ids =
        if site.Id < legacyCount then ids
        else ids |> Option.map (Array.filter ((<>) site.Id)) |> Option.filter (Array.isEmpty >> not)
    let allMask = sites |> Array.fold (fun mask s -> mask ||| bit s) 0
    let receiverMask = sites |> Array.fold (fun mask s -> if s.Kind = ReceiverPair then mask ||| bit s else mask) 0

    let kindIndex = function Depot _ -> 0 | ReceiverPair -> 1 | Maintenance -> 2 | CalibrationRing -> 3
    let category = function Depot _ -> "Frachtdepot" | ReceiverPair -> "Peilanlage" | Maintenance -> "Wartungsstelle" | CalibrationRing -> "Messring"
    let target log site =
        match site.Kind with
        | ReceiverPair when not (doneAt log site) ->
            site.Position + Vec3((if westRead log site then 85. else -85.),0.,0.)
        | _ -> site.Position

    let instruction log site =
        match site.Kind with
        | Depot (good,count) ->
            let def = TradeSystem.commodityDef good
            sprintf "G bis 90 m · %d × %s · %d t Laderaum" count def.Name (count * def.UnitVolume)
        | ReceiverPair ->
            if westRead log site then "Ostempfänger · türkis · G bis 48 m"
            else "Westempfänger · bernsteinfarben · G bis 48 m"
        | Maintenance -> "Auf höchstens 12 m/s bremsen · G bis 90 m zum Ankoppeln"
        | CalibrationRing -> "Durch die freie Ringmitte fliegen"

    type Contact = OutOfRange | Advice of string | FirstReading of Log | Completed of Log

    let private finish log site =
        Completed { log with Done = log.Done ||| bit site; WestFix = log.WestFix &&& ~~~(bit site)
                             ExtraDone = add site log.ExtraDone; ExtraWestFix = clearReading site log.ExtraWestFix
                             Pinned = if log.Pinned = Some site.Id then None else log.Pinned }

    let scan log site position speed cargo =
        if Vec3.distanceSq position site.Position > 195. * 195. then OutOfRange
        elif doneAt log site then Advice site.Report
        else
            let distance = Vec3.distance position (target log site)
            match site.Kind with
            | ReceiverPair when distance <= 48. ->
                if westRead log site then finish log site
                else
                    FirstReading { log with WestFix = log.WestFix ||| bit site
                                            ExtraWestFix = add site log.ExtraWestFix
                                            Pinned = Some site.Id; SurveyPin = None }
            | Maintenance when distance <= 90. && speed <= 12. -> finish log site
            | Depot (good,amount) when distance <= 90. ->
                let needed = amount * (TradeSystem.commodityDef good).UnitVolume
                if TradeSystem.freeVolume cargo < needed then Advice (sprintf "Der Posten bleibt im Depot. Benötigter freier Laderaum: %d t." needed)
                else
                    TradeSystem.loadSalvage cargo good amount |> ignore
                    finish log site
            | _ -> Advice (instruction log site)

    /// Der ganze Physikschritt zählt, auch wenn der Boost die Messebene überspringt.
    let flight log site (start: Vec3) (finishPos: Vec3) radius =
        if site.Kind <> CalibrationRing || doneAt log site then OutOfRange
        else
            let a = start.Z - site.Position.Z
            let b = finishPos.Z - site.Position.Z
            if (a < 0. && b >= 0.) || (a > 0. && b <= 0.) then
                let p = Vec3.lerp start finishPos (a / (a-b)) - site.Position
                let aperture = 44. - radius
                if aperture > 0. && p.X*p.X + p.Y*p.Y < aperture*aperture then finish log site else OutOfRange
            else OutOfRange
