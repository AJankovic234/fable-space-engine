namespace SpaceEngine

// =====================================================================================
//  RescueRadio.fs  -  Der Funk der Rettung
//
//  Im freien Flug laufen Gespräche nacheinander, ausgelöst durch Abstand oder Ereignis. An
//  den Schleusen hängt jede Zeile an der Uhr der Szene, weil Bild und Text zusammengehören.
//  Jede Zeile soll auch der verstehen, der die davor nicht gelesen hat.
// =====================================================================================

[<RequireQualifiedAccess>]
module RescueRadio =
    module R = SilexRescue

    let private vier, voss = "VIER", "VOSS"
    let private seven, guard = "TRANSPORT 07", "WACHMANN"
    let private martha, claire, silex = "MARTHA", "CLAIRE", "SILEX"
    let private onboard = "AETHER  ·  JÄGER 02"

    /// Fertige Aufnahmen: Datei, Text, Seite, ohne Rauschen, Funknetz, Länge in Sekunden. Gesucht wird nach dem Wortlaut.
    /// Wer eine Zeile umschreibt, hört deshalb nie die alte Aufnahme dazu, sondern nur nichts.
    let voiceClips : (string * string * float * bool * int * float) array =
        [| "rescue_56_ai", "Biometrische Identifikation abgeschlossen.", 0., true, 2, 2.94
           "rescue_57_ai", "Pilotenautorisierung bestätigt.", 0., true, 2, 2.31
           "rescue_58_ai", "Waffensysteme freigegeben.", 0., true, 2, 1.86
           "rescue_r_01_voss", "Vier, ein Gefangenentransport von AETHER funkt seit zwei Stunden Mayday. Vierundzwanzig Leute, der Antrieb ist tot.", 0.18, false, 3, 7.23
           "rescue_r_02_voss", "Am Schiff hängt ein Rettungsmodul. Nimm es unter den Bauch und bring es zur Martha, das ist unser Sanitätsschiff.", 0.18, false, 3, 7.42
           "rescue_r_03_vier", "Bin unterwegs, Voss. Wo treiben die genau?", -0.15, false, 3, 2.64
           "rescue_r_04_voss", "Gut sieben Kilometer raus, hinter dem Gürtel. Ich hab dir die Stelle markiert.", 0.18, false, 3, 4.83
           "rescue_r_05_vier", "Transport sieben, hier ist Kestrel Vier. Ich hol euch da raus. Wie sieht es bei euch aus?", -0.15, false, 3, 5.25
           "rescue_r_06_t7", "Kestrel Vier, Sie fliegen nicht für AETHER.", -0.25, false, 1, 3.27
           "rescue_r_07_vier", "Nein. Aber AETHER antwortet euch ja nicht.", -0.15, false, 3, 2.97
           "rescue_r_08_t7", "Das ist wahr. Vierundzwanzig Personen, acht davon verletzt, zwei schwer. Die Atemluft reicht noch für eine halbe Stunde.", -0.25, false, 1, 7.25
           "rescue_r_09_vier", "Was ist passiert?", -0.15, false, 3, 1.26
           "rescue_r_10_t7", "Zuerst fiel das Radar aus, dann der Antrieb. Geschossen hat niemand, und ein fremdes Schiff haben wir nicht gesehen.", -0.25, false, 1, 5.65
           "rescue_r_11_vier", "Und euer Geleitschutz?", -0.15, false, 3, 1.60
           "rescue_r_12_t7", "Drei Jäger. Einer hat sich abgesetzt. Die beiden anderen treiben noch in unserer Nähe, aber ihre Piloten antworten nicht.", -0.25, false, 1, 6.61
           "rescue_r_13_martha", "Kestrel Vier, hier ist die Martha. Wir warten drei Kilometer hinter dem Transporter. Näher kommen wir durch die Trümmer nicht ran.", -0.22, false, 3, 7.10
           "rescue_r_14_vier", "Dann bring ich die Leute zu euch.", -0.15, false, 3, 1.87
           "rescue_r_15_martha", "Gut. Wir machen schon mal die Betten fertig.", -0.22, false, 3, 2.35
           "rescue_r_16_t7", "Wir sehen Sie, Kestrel Vier. Das Rettungsmodul hängt rechts an unserer Schleuse. Setzen Sie bitte von oben darauf auf.", -0.25, false, 1, 6.63
           "rescue_r_17_vier", "Ich bin gerade an einem eurer Jäger vorbei. Die Kanzel ist zu, aber da sitzt keiner drin.", -0.15, false, 3, 5.53
           "rescue_r_18_t7", "Das ist nicht möglich. Der Pilot hat sich vor zwei Stunden noch gemeldet.", -0.25, false, 1, 3.59
           "rescue_r_19_vier", "Martha, ich hab sie. Vierundzwanzig Leute, alle im Modul.", -0.15, false, 3, 4.30
           "rescue_r_20_martha", "Sehr gut, Vier! Komm mit dem Modul an unsere rechte Seite, da ist die Schleuse.", -0.22, false, 3, 4.13
           "rescue_r_21_vier", "Da war gerade was hinter uns. Jetzt ist es wieder weg.", -0.15, false, 3, 4.07
           "rescue_r_22_guard", "Genau so hat es bei uns begonnen. Erst antwortete der eine Jäger nicht mehr, dann der andere.", -0.28, false, 1, 5.41
           "rescue_r_23_vier", "Haben die auf irgendwas geschossen?", -0.15, false, 3, 2.11
           "rescue_r_24_guard", "Kein einziges Mal.", -0.28, false, 1, 1.68
           "rescue_r_25_martha", "Ich seh dich, Vier. Mach langsam. Ab achtzig Metern hilft dir der Autopilot.", -0.22, false, 3, 4.55
           "rescue_r_26_silex", "Ich häng mich links dran.", 0.22, false, 1, 1.08
           "rescue_r_27_silex", "Er hat es auf die Schleuse abgesehen. Halt ihn von der Martha weg!", 0.22, false, 1, 2.84
           "rescue_r_28_silex", "Et voilà — er haut ab! Soll ich hinterher?", 0.22, false, 1, 2.18
           "rescue_r_29_vier", "Nein. Wir bringen die Leute nach Hause.", -0.15, false, 3, 2.97
           "rescue_r_30_martha", "Dreiundzwanzig hab ich versorgt. Die Vierundzwanzigste sollte sich auch mal einer ansehen.", -0.22, false, 3, 4.33
           "rescue_r_31_silex", "Die Vierundzwanzigste fliegt gerade. Später, versprochen.", 0.22, false, 1, 3.90
           "rescue_r_32_silex", "Martha, ich bin eben an eurer Schleuse vorbei. Rund um die Luke ist alles zerkratzt.", 0.22, false, 1, 5.01
           "rescue_r_33_martha", "Einschüsse?", -0.22, false, 3, 0.64
           "rescue_r_34_silex", "Nein, Kratzer. Der wollte euch nicht abschießen. Der wollte rein.", 0.22, false, 1, 4.16
           "rescue_r_35_silex", "Sein Schild ist unten! Jetzt drauf!", 0.22, false, 1, 2.15
           "rescue_r_36_silex", "Er geht hinter die Martha und lädt seinen Schild auf. Der kommt wieder.", 0.22, false, 1, 3.83
           "rescue_r_37_martha_down", "Er kommt zurück! Unter uns!", -0.22, false, 3, 2.08
           "rescue_r_38_martha_up", "Er kommt zurück! Über uns!", -0.22, false, 3, 1.47
           "rescue_r_39_martha_left", "Er kommt zurück! Links von uns!", -0.22, false, 3, 1.68
           "rescue_r_40_martha_right", "Er kommt zurück! Rechts von uns!", -0.22, false, 3, 1.91
           "rescue_r_41_silex", "Er geht wieder in Deckung. Nutz das, dein Schild lädt jetzt auch.", 0.22, false, 1, 3.81
           "rescue_r_42_silex", "Jetzt hängt er hinter mir. Schieß ihn mir vom Heck, Vier!", 0.22, false, 1, 3.52
           "rescue_r_43_silex", "Er verliert Panzerung! Bleib dran, gleich bricht er ab!", 0.22, false, 1, 3.04
           "rescue_r_44_silex", "Vier, deine Hülle ist halb durch. Dreh ab, ich zieh ihn auf mich!", 0.22, false, 1, 4.65
           "rescue_r_45_silex", "Mein Schild ist weg, und die Hülle reißt. Vier, ich brauch dich hier!", 0.22, false, 1, 3.60
           "rescue_r_46_t7", "Langsam. Ja, genau so. Die Klammern greifen von selbst.", -0.25, false, 1, 3.59
           "rescue_r_47_vier", "Sitzt. Ihr hängt jetzt an meinem Strom.", -0.15, false, 3, 2.59
           "rescue_r_48_guard", "Zweiundzwanzig sind im Modul. Zwei fehlen noch.", -0.28, false, 1, 2.11
           "rescue_r_49_vier", "Wo sind die?", -0.15, false, 3, 1.12
           "rescue_r_50_guard", "Eine sitzt in Zelle neun. Die Tür lässt sich nur noch von innen öffnen, und sie weigert sich.", -0.28, false, 1, 5.80
           "rescue_r_51_guard", "Gefangene zwo-eins-sechs geht nicht ohne sie.", -0.28, false, 1, 1.73
           "rescue_r_52_claire", "Ich heiß Claire, und sie hat Angst vor euch. Gebt mir den Funk, auf mich hört sie.", 0.22, false, 1, 4.63
           "rescue_r_53_vier", "Gebt ihr den Funk.", -0.15, false, 3, 1.47
           "rescue_r_54_guard", "Zwanzig Sekunden. Danach schneide ich die Tür auf.", -0.28, false, 1, 2.67
           "rescue_r_55_claire", "Vier, stell mich auf die Neun durch.", 0.22, false, 1, 2.34
           "rescue_r_56_vier", "Ich red mit ihr. Was soll ich sagen?", -0.15, false, 3, 2.69
           "rescue_r_57_claire", "Erst mal nichts. Drück zweimal die Sprechtaste, das klingt bei ihr wie Klopfen. So haben wir uns nachts gemeldet.", 0.22, false, 1, 5.80
           "rescue_r_58_guard", "Beeilen Sie sich. Sonst schneide ich die Tür auf.", -0.28, false, 1, 2.91
           "rescue_r_59_claire", "Noch mal!", 0.22, false, 1, 0.91
           "rescue_r_60_claire", "Ich bin’s, Claire, von nebenan. Wir kommen hier raus. Zieh den roten Griff.", 0.22, false, 1, 5.20
           "rescue_r_61_cell9", "Claire? Ich dachte, die hätten dich längst weggebracht.", 0.05, false, 1, 3.73
           "rescue_r_62_vier", "Claire schickt mich. Zieh den roten Griff links unten, dann geht die Tür auf.", -0.15, false, 3, 5.62
           "rescue_r_63_cell9", "Ist Claire bei euch? … Ich seh sie. Ich zieh jetzt.", 0.05, false, 1, 4.12
           "rescue_r_64_guard", "Die Tür ist offen. Los, beide ins Modul!", -0.28, false, 1, 2.55
           "rescue_r_65_guard", "Die Zeit ist um, ich schneide. Das nimmt Strom aus Ihrem Schild, Vier.", -0.28, false, 1, 4.23
           "rescue_r_66_guard", "Die Tür ist durch. Los, beide ins Modul!", -0.28, false, 1, 1.96
           "rescue_r_67_guard", "Alle vierundzwanzig sind drin. Bringen Sie uns hier weg.", -0.28, false, 1, 2.17
           "rescue_r_68_vier", "Martha, ich komm mit dem Modul längsseits.", -0.15, false, 3, 2.89
           "rescue_r_69_martha", "Der Tunnel kommt. Schott noch zulassen!", -0.22, false, 3, 1.91
           "rescue_r_70_martha", "Druck passt. Die Verletzten zuerst. Gebt mir zwei Minuten, dann hab ich alle drüben.", -0.22, false, 3, 4.15
           "rescue_r_71_vier", "Was ist das für ein Jäger neben euch?", -0.15, false, 3, 2.78
           "rescue_r_72_martha", "Eine Ocelot vom Geleitschutz. Die Kanzel ist von innen verriegelt, aber da sitzt keiner drin.", -0.22, false, 3, 6.11
           "rescue_r_73_vier", "Und wo ist der Pilot?", -0.15, false, 3, 2.23
           "rescue_r_74_martha", "Das wüsste ich auch gern.", -0.22, false, 3, 1.14
           "rescue_r_75_vier", "Kontakt, sechshundert Meter voraus! Gehört der zu euch?", -0.15, false, 3, 3.82
           "rescue_r_76_martha", "Nein. Außer uns ist hier keiner.", -0.22, false, 3, 1.97
           "rescue_r_77_guard", "Dann ist er das. Er hat sich unsere Piloten geholt.", -0.28, false, 1, 3.20
           "rescue_r_78_vier", "Er geht hinter euren Rumpf. Ich hab ihn verloren.", -0.15, false, 3, 2.81
           "rescue_r_79_claire", "Martha, hat der Jäger neben euch noch Strom?", 0.22, false, 1, 2.09
           "rescue_r_80_martha", "Der Reaktor läuft. Aber die Steuerung lässt nur AETHER-Piloten ran.", -0.22, false, 3, 3.54
           "rescue_r_81_vier", "Da ist er wieder, dreihundert Meter. Er kommt mit jeder Runde näher.", -0.15, false, 3, 4.24
           "rescue_r_82_martha", "Ich komm hier nicht weg, solange ihr an der Schleuse hängt.", -0.22, false, 3, 2.51
           "rescue_r_83_vier", "Und ich kann nicht abkoppeln, solange da Leute drin sind.", -0.15, false, 3, 3.43
           "rescue_r_84_claire", "Dann hol ich mir den Jäger. Ich bin Abfangjägerin.", 0.22, false, 1, 3.08
           "rescue_r_85_guard", "Das waren Sie, zwo-eins-sechs. Sie bleiben im Modul!", -0.28, false, 1, 2.42
           "rescue_r_86_claire", "Mein Anzug ist dicht. Vier, mach mir die Außenluke auf.", 0.22, false, 1, 3.73
           "rescue_r_87_vier", "Und wenn der Jäger dich nicht nimmt?", -0.15, false, 3, 2.77
           "rescue_r_88_claire", "Dann schießt das Ding auf mich und nicht auf euch.", 0.22, false, 1, 2.72
           "rescue_r_89_guard", "Zwo-eins-sechs, zurück! Sie haben keine Freigabe!", -0.28, false, 1, 2.26
           "rescue_r_90_claire", "Silex. Im Cockpit heiß ich Silex.", 0.22, false, 1, 2.91
           "rescue_r_91_guard", "Ausgeschlossen. Sie ist eine Gefangene.", -0.28, false, 1, 2.08
           "rescue_r_92_silex_b", "Reaktor läuft, Waffen sind scharf. Und deine Peilung hab ich auch.", 0.22, false, 1, 4.23
           "rescue_r_93_silex_nb", "Reaktor läuft, Waffen sind scharf. Vier, wo steckt er?", 0.22, false, 1, 2.80
           "rescue_r_94_vier", "Er kommt von vorn, keine zweihundert Meter. Er will an die Schleuse!", -0.15, false, 3, 4.70
           "rescue_r_95_silex", "Ich hab ihn. Nicht bewegen, Vier, ich schieß an dir vorbei!", 0.22, false, 1, 2.90
           "rescue_r_96_martha", "Der Letzte ist drüben! Vier, du kannst abkoppeln!", -0.22, false, 3, 2.32
           "rescue_r_97_silex_b", "Sein Schild ist weg, aber er dreht nicht ab. Vier, lass das Modul hier und koppel ab!", 0.22, false, 1, 5.32
           "rescue_r_98_silex_nb", "Er weicht aus, aber er dreht nicht ab. Vier, lass das Modul hier und koppel ab!", 0.22, false, 1, 3.97
           "rescue_r_99_martha", "Das leere Modul kann bei uns hängen bleiben. Raus mit dir!", -0.22, false, 3, 2.96
           "rescue_r_100_silex", "Allez, koppel ab, Vier! Allein halt ich den nicht lange auf.", 0.22, false, 1, 3.11
           "rescue_r_101_voss", "Vier, wie viele hast du rausgekriegt?", 0.18, false, 3, 3.02
           "rescue_r_102_vier", "Alle vierundzwanzig.", -0.15, false, 3, 1.81
           "rescue_r_103_voss", "Gut. Auf Kestrel bleibt die Kantine offen, da kriegt jeder was Warmes. Auch die Wachen.", 0.18, false, 3, 6.12
           "rescue_r_104_dock", "Vier, du kommst zu zweit rein. Für den zweiten Anflug brauch ich noch einen Rechnungsempfänger.", 0.18, false, 3, 6.58
           "rescue_r_105_silex", "AETHER. Abteilung Gefangenentransport.", 0.22, false, 1, 3.79
           "rescue_r_106_dock", "Hast du da eine Kundennummer?", 0.18, false, 3, 2.96
           "rescue_r_107_silex", "Ja. Moment.", 0.22, false, 1, 1.38
           "rescue_r_108_silex", "Bon — die kann ich sogar auswendig.", 0.22, false, 1, 2.63 |]

    let private clipOf text = voiceClips |> Array.tryFind (fun (_,words,_,_,_,_) -> words = text)

    /// So lange steht eine Zeile: Zeit zum Lesen, mindestens aber die Aufnahme und ein Atemzug danach.
    let hold (text: string) =
        let read = 1.1 + 0.055 * float text.Length
        match clipOf text with
        | Some (_,_,_,_,_,spoken) -> max read (spoken+0.4)
        | None -> read

    // ---------------------------------------------------------------------------------
    //  Gespräche im freien Flug
    // ---------------------------------------------------------------------------------

    /// Ohne den Anruf im Probeflug erklärt Voss erst, worum es geht.
    let private called =
        [ voss, "Vier, ein Gefangenentransport von AETHER funkt seit zwei Stunden Mayday. Vierundzwanzig Leute, der Antrieb ist tot."
          voss, "Am Schiff hängt ein Rettungsmodul. Nimm es unter den Bauch und bring es zur Martha, das ist unser Sanitätsschiff." ]

    let private leaving =
        [ vier, "Bin unterwegs, Voss. Wo treiben die genau?"
          voss, "Gut sieben Kilometer raus, hinter dem Gürtel. Ich hab dir die Stelle markiert."
          vier, "Transport sieben, hier ist Kestrel Vier. Ich hol euch da raus. Wie sieht es bei euch aus?"
          seven, "Kestrel Vier, Sie fliegen nicht für AETHER."
          vier, "Nein. Aber AETHER antwortet euch ja nicht."
          seven, "Das ist wahr. Vierundzwanzig Personen, acht davon verletzt, zwei schwer. Die Atemluft reicht noch für eine halbe Stunde."
          vier, "Was ist passiert?"
          seven, "Zuerst fiel das Radar aus, dann der Antrieb. Geschossen hat niemand, und ein fremdes Schiff haben wir nicht gesehen."
          vier, "Und euer Geleitschutz?"
          seven, "Drei Jäger. Einer hat sich abgesetzt. Die beiden anderen treiben noch in unserer Nähe, aber ihre Piloten antworten nicht." ]

    let private offer =
        [ martha, "Kestrel Vier, hier ist die Martha. Wir warten drei Kilometer hinter dem Transporter. Näher kommen wir durch die Trümmer nicht ran."
          vier, "Dann bring ich die Leute zu euch."
          martha, "Gut. Wir machen schon mal die Betten fertig." ]

    let private inSight =
        [ seven, "Wir sehen Sie, Kestrel Vier. Das Rettungsmodul hängt rechts an unserer Schleuse. Setzen Sie bitte von oben darauf auf." ]

    let private emptySeat =
        [ vier, "Ich bin gerade an einem eurer Jäger vorbei. Die Kanzel ist zu, aber da sitzt keiner drin."
          seven, "Das ist nicht möglich. Der Pilot hat sich vor zwei Stunden noch gemeldet." ]

    let private loaded =
        [ vier, "Martha, ich hab sie. Vierundzwanzig Leute, alle im Modul."
          martha, "Sehr gut, Vier! Komm mit dem Modul an unsere rechte Seite, da ist die Schleuse." ]

    let private followed =
        [ vier, "Da war gerade was hinter uns. Jetzt ist es wieder weg."
          guard, "Genau so hat es bei uns begonnen. Erst antwortete der eine Jäger nicht mehr, dann der andere."
          vier, "Haben die auf irgendwas geschossen?"
          guard, "Kein einziges Mal." ]

    let private closeBy =
        [ martha, "Ich seh dich, Vier. Mach langsam. Ab achtzig Metern hilft dir der Autopilot." ]

    let private free =
        [ silex, "Ich häng mich links dran."
          silex, "Er hat es auf die Schleuse abgesehen. Halt ihn von der Martha weg!" ]

    let private away =
        [ silex, "Et voilà — er haut ab! Soll ich hinterher?"
          vier, "Nein. Wir bringen die Leute nach Hause."
          martha, "Dreiundzwanzig hab ich versorgt. Die Vierundzwanzigste sollte sich auch mal einer ansehen."
          silex, "Die Vierundzwanzigste fliegt gerade. Später, versprochen."
          silex, "Martha, ich bin eben an eurer Schleuse vorbei. Rund um die Luke ist alles zerkratzt."
          martha, "Einschüsse?"
          silex, "Nein, Kratzer. Der wollte euch nicht abschießen. Der wollte rein." ]

    /// Ein Bit je Gespräch. Nach einem Verlust wiederholt sich keins.
    module private Topic =
        let leaving, offer, inSight, emptySeat = 1, 2, 4, 8
        let loaded, followed, closeBy = 16, 32, 64
        let free, stripped, firstTurn, firstReturn = 128, 256, 512, 1024
        let secondTurn, secondReturn, weary = 2048, 4096, 8192
        let smoking, limping, beaten = 16384, 32768, 65536

    let private once (s: R.State) topic =
        let fresh = s.Talk.Said &&& topic = 0
        s.Talk.Said <- s.Talk.Said ||| topic
        fresh

    let private say s topic lines = if once s topic then s.Talk.Queue <- s.Talk.Queue @ lines
    /// Gleich nach dem laufenden Satz, aber nie zwischen einer Frage und ihrer Antwort.
    let private squeeze s topic lines =
        if once s topic then
            s.Talk.Queue <-
                match s.Talk.Speech, s.Talk.Queue with
                | Some (who,_), answer :: rest when who = vier -> answer :: lines @ rest
                | _, rest -> lines @ rest
    /// Dringendes wartet nicht auf das Gespräch davor.
    let private interrupt s topic lines =
        if once s topic then
            s.Talk.Queue <- lines
            s.Talk.Hold <- 0.

    let silence (s: R.State) =
        s.Talk.Queue <- []
        s.Talk.Speech <- None
        s.Talk.Hold <- 0.

    /// So lange dauert, was noch zu sagen ist.
    let remaining (s: R.State) =
        (if s.Talk.Speech.IsSome then max 0. s.Talk.Hold else 0.) + (s.Talk.Queue |> List.sumBy (snd >> hold))

    let private speak (s: R.State) dt =
        s.Talk.Hold <- s.Talk.Hold - dt
        if s.Talk.Hold <= 0. then
            match s.Talk.Queue with
            | next :: rest ->
                s.Talk.Speech <- Some next
                s.Talk.Queue <- rest
                s.Talk.Hold <- hold (snd next)
            | [] -> s.Talk.Speech <- None

    /// Wo der Käfer hinter der Martha wieder auftaucht, aus Sicht ihrer Brücke.
    let private bearing (p: Vec3) =
        let d = p - R.clinic
        if d.Y < -abs d.X * 0.8 then "Unter uns!"
        elif d.Y > abs d.X * 0.8 then "Über uns!"
        elif d.X < 0. then "Links von uns!"
        else "Rechts von uns!"

    let advance (s: R.State) (world: World) dt =
        let ship = world.Player
        match s.Phase with
        | R.Outbound ->
            say s Topic.leaving (if s.Briefed then leaving else called @ leaving)
            let left = Vec3.distance ship.Position R.transport
            if left < 3900. then say s Topic.offer offer
            if left < 1500. then squeeze s Topic.inSight inSight
            if s.Inspected then squeeze s Topic.emptySeat emptySeat
        | R.Haul ->
            say s Topic.loaded loaded
            if s.Shadow.IsSome then squeeze s Topic.followed followed
            if Vec3.distance ship.Position R.clinic < 650. then say s Topic.closeBy closeBy
        | R.Defend ->
            let bug,hunt = world.Enemies.[0],s.Hunt
            say s Topic.free free
            if bug.Shield <= 0. && hunt.Round = 0 && not s.Reacquired && s.Time > 3. then
                interrupt s Topic.stripped [ silex, "Sein Schild ist unten! Jetzt drauf!" ]
            if hunt.Round = 1 && hunt.Hide > 0. then
                interrupt s Topic.firstTurn [ silex, "Er geht hinter die Martha und lädt seinen Schild auf. Der kommt wieder." ]
            if hunt.Round = 1 && hunt.Hide <= 0. then
                interrupt s Topic.firstReturn [ martha, "Er kommt zurück! " + bearing bug.Position ]
            if hunt.Round = 2 && hunt.Hide > 0. then
                interrupt s Topic.secondTurn [ silex, "Er geht wieder in Deckung. Nutz das, dein Schild lädt jetzt auch." ]
            if hunt.Round = 2 && hunt.Hide <= 0. then
                interrupt s Topic.secondReturn [ silex, "Jetzt hängt er hinter mir. Schieß ihn mir vom Heck, Vier!" ]
            if hunt.Round = 2 && bug.Hull < 0.26*bug.MaxHull then
                interrupt s Topic.weary [ silex, "Er verliert Panzerung! Bleib dran, gleich bricht er ab!" ]
            if hunt.Decoyed then
                interrupt s Topic.smoking [ silex, "Vier, deine Hülle ist halb durch. Dreh ab, ich zieh ihn auf mich!" ]
            match world.Wingman with
            | Some mate when mate.Shield <= 0. && mate.Hull < 0.40*mate.MaxHull ->
                interrupt s Topic.limping [ silex, "Mein Schild ist weg, und die Hülle reißt. Vier, ich brauch dich hier!" ]
            | _ -> ()
        | R.Withdraw -> interrupt s Topic.beaten away
        | _ -> ()
        speak s dt

    // ---------------------------------------------------------------------------------
    //  Szenen an der Schleuse
    // ---------------------------------------------------------------------------------

    let private boarding =
        [| 0., guard, "Zweiundzwanzig sind im Modul. Zwei fehlen noch."
           3.8, vier, "Wo sind die?"
           5.8, guard, "Eine sitzt in Zelle neun. Die Tür lässt sich nur noch von innen öffnen, und sie weigert sich."
           12.2, guard, "Gefangene zwo-eins-sechs geht nicht ohne sie."
           15., claire, "Ich heiß Claire, und sie hat Angst vor euch. Gebt mir den Funk, auf mich hört sie." |]
    let private handsOver =
        [| R.choiceAt, vier, "Gebt ihr den Funk."
           R.choiceAt+2.2, guard, "Zwanzig Sekunden. Danach schneide ich die Tür auf."
           R.choiceAt+5.4, claire, "Vier, stell mich auf die Neun durch." |]
    let private takesOver =
        [| R.choiceAt, vier, "Ich red mit ihr. Was soll ich sagen?"
           R.choiceAt+3.2, claire, "Erst mal nichts. Drück zweimal die Sprechtaste, das klingt bei ihr wie Klopfen. So haben wir uns nachts gemeldet."
           R.choiceAt+10.8, guard, "Beeilen Sie sich. Sonst schneide ich die Tür auf." |]
    // Ab hier zählt die Zeit seit der Verbindung oder dem ersten Schnitt.
    let private inside = guard, "Alle vierundzwanzig sind drin. Bringen Sie uns hier weg."
    let private reached speaker words answer =
        [| 0., speaker, words
           5.9, "ZELLE 09", answer
           R.doorAfter, guard, "Die Tür ist offen. Los, beide ins Modul!"
           R.doorAfter+3.6, fst inside, snd inside |]
    let private friendly =
        reached claire "Ich bin’s, Claire, von nebenan. Wir kommen hier raus. Zieh den roten Griff."
            "Claire? Ich dachte, die hätten dich längst weggebracht."
    let private strange =
        reached vier "Claire schickt mich. Zieh den roten Griff links unten, dann geht die Tür auf."
            "Ist Claire bei euch? … Ich seh sie. Ich zieh jetzt."
    let private torch =
        [| 0., guard, "Die Zeit ist um, ich schneide. Das nimmt Strom aus Ihrem Schild, Vier."
           R.cutThrough-R.cutAt, guard, "Die Tür ist durch. Los, beide ins Modul!"
           R.cutThrough-R.cutAt+4., fst inside, snd inside |]

    let private twoMinutes bearing =
        [| 0., martha, "Druck passt. Die Verletzten zuerst. Gebt mir zwei Minuten, dann hab ich alle drüben."
           5.9, vier, "Was ist das für ein Jäger neben euch?"
           9.1, martha, "Eine Ocelot vom Geleitschutz. Die Kanzel ist von innen verriegelt, aber da sitzt keiner drin."
           15.6, vier, "Und wo ist der Pilot?"
           18.2, martha, "Das wüsste ich auch gern."
           20.2, vier, "Kontakt, sechshundert Meter voraus! Gehört der zu euch?"
           24.4, martha, "Nein. Außer uns ist hier keiner."
           27.4, guard, "Dann ist er das. Er hat sich unsere Piloten geholt."
           31.4, vier, "Er geht hinter euren Rumpf. Ich hab ihn verloren."
           35.3, claire, "Martha, hat der Jäger neben euch noch Strom?"
           38.9, martha, "Der Reaktor läuft. Aber die Steuerung lässt nur AETHER-Piloten ran."
           44., vier, "Da ist er wieder, dreihundert Meter. Er kommt mit jeder Runde näher."
           48.9, martha, "Ich komm hier nicht weg, solange ihr an der Schleuse hängt."
           53.3, vier, "Und ich kann nicht abkoppeln, solange da Leute drin sind."
           57.6, claire, "Dann hol ich mir den Jäger. Ich bin Abfangjägerin."
           61.5, guard, "Das waren Sie, zwo-eins-sechs. Sie bleiben im Modul!"
           66., claire, "Mein Anzug ist dicht. Vier, mach mir die Außenluke auf."
           70.2, vier, "Und wenn der Jäger dich nicht nimmt?"
           73.4, claire, "Dann schießt das Ding auf mich und nicht auf euch."
           77.4, guard, "Zwo-eins-sechs, zurück! Sie haben keine Freigabe!"
           81.5, claire, "Silex. Im Cockpit heiß ich Silex."
           R.identifiedAt, onboard, "Biometrische Identifikation abgeschlossen."
           93.4, onboard, "Pilotenautorisierung bestätigt."
           95.9, onboard, "Waffensysteme freigegeben."
           98., guard, "Ausgeschlossen. Sie ist eine Gefangene."
           101.3, silex, (if bearing then "Reaktor läuft, Waffen sind scharf. Und deine Peilung hab ich auch."
                          else "Reaktor läuft, Waffen sind scharf. Vier, wo steckt er?")
           106.1, vier, "Er kommt von vorn, keine zweihundert Meter. Er will an die Schleuse!"
           111., silex, "Ich hab ihn. Nicht bewegen, Vier, ich schieß an dir vorbei!"
           116., martha, "Der Letzte ist drüben! Vier, du kannst abkoppeln!" |]

    let private hooked bearing =
        [| 0., silex, (if bearing then "Sein Schild ist weg, aber er dreht nicht ab. Vier, lass das Modul hier und koppel ab!"
                       else "Er weicht aus, aber er dreht nicht ab. Vier, lass das Modul hier und koppel ab!")
           5.8, martha, "Das leere Modul kann bei uns hängen bleiben. Raus mit dir!"
           11.5, silex, "Allez, koppel ab, Vier! Allein halt ich den nicht lange auf." |]

    let private kestrel =
        [| 0., voss, "Vier, wie viele hast du rausgekriegt?"
           3.4, vier, "Alle vierundzwanzig."
           5.6, voss, "Gut. Auf Kestrel bleibt die Kantine offen, da kriegt jeder was Warmes. Auch die Wachen."
           12.1, "DOCKKONTROLLE", "Vier, du kommst zu zweit rein. Für den zweiten Anflug brauch ich noch einen Rechnungsempfänger."
           19.1, silex, "AETHER. Abteilung Gefangenentransport."
           23.2, "DOCKKONTROLLE", "Hast du da eine Kundennummer?"
           26.6, silex, "Ja. Moment."
           28.8, silex, "Bon — die kann ich sogar auswendig." |]

    let private at clock (lines: (float * string * string) array) =
        lines
        |> Array.tryFindBack (fun (since,_,_) -> since <= clock)
        |> Option.bind (fun (since,who,text) -> if clock < since + hold text + 0.6 then Some (who,text) else None)

    /// Was gerade im Funk zu lesen ist: wer spricht und was.
    let line (s: R.State) =
        match s.Phase with
        | R.Outbound | R.Haul | R.Defend | R.Withdraw -> s.Talk.Speech
        | R.AlignModule ->
            Some (if s.Time < s.AlignTime then seven, "Langsam. Ja, genau so. Die Klammern greifen von selbst."
                  else vier, "Sitzt. Ihr hängt jetzt an meinem Strom.")
        | R.Transfer ->
            match s.Cell with
            | R.Open -> at (s.Time - s.SignalAt) (if s.Radio = R.Claire then friendly else strange)
            | R.Cut -> at (s.Time - R.cutAt) torch
            | R.Knocked when s.Time < s.SignalAt + 2.4 -> Some (claire, "Noch mal!")
            | _ ->
                match s.Radio with
                | R.Undecided -> at s.Time boarding
                | R.Claire -> at s.Time handsOver
                | R.Four -> at s.Time takesOver
        | R.AlignClinic ->
            Some (if s.Time < s.AlignTime then vier, "Martha, ich komm mit dem Modul längsseits."
                  else martha, "Der Tunnel kommt. Schott noch zulassen!")
        | R.Evacuate -> at s.Time (twoMinutes s.Reacquired)
        | R.Release -> at s.Time (hooked s.Reacquired)
        | R.Home when s.Time < s.DockCallAt -> s.Talk.Speech
        | R.Home -> at (s.Time - R.dockCall s) kestrel
        | R.Lost -> None

    let voiceOf (s: R.State) =
        line s
        |> Option.bind (snd >> clipOf)
        |> Option.map (fun (id,_,pan,clean,net,_) -> id,pan,clean,net)
