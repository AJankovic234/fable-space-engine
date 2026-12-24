namespace SpaceEngine

/// Die Reihenfolge ist auch die Kennung im Spielstand. Personen ohne
/// festen Treffpunkt melden sich direkt bei der eigenen Basis.
[<RequireQualifiedAccess>]
module Crew =
    type Pilot =
        { Name: string; Call: string; Faction: string
          Port: int option; Fee: int; Talent: string; Intro: string
          Destination: int; Story: string; Lead: string; Question: string
          Choices: (string * string)[]; Job: string; Report: string }

    let pilots =
        [| { Name = "Claire Curie"; Call = "SILEX"; Faction = "FTA"
             Port = None; Fee = 90; Talent = "Abfangjägerin · 5 Schuss/s statt 4,2"
             Intro = "»Ich fliege links. Wenn ich mal rechts auftauche, hast du hinten ein Problem.«"
             Destination = 2; Story = "Ein Atemzug zu viel"
             Lead = "»Meine Schwester hat den Kanal der Merian jede Nacht mitgeschnitten. Auf Drift-9 gibt’s eine zweite Spur. Fliegst du mit? Ich will wissen, wer da nach mir noch Luft holt.«"
             Question = "Claire spielt die letzten Sekunden von Drift-9 ab. Ein Atemzug. Dann ein Wort. »Links.« Sie hält das Band an. »Das ist einer von deinen beiden, oder? Meine Schwester glaubt seit Wochen, ich wär das. Wie sag ich ihr das?«"
             Choices = [| "Ihr das ganze Band schicken", "Ihre Schwester antwortet mit einer Aufnahme vom Abendessen. Klirrendes Besteck, dann ihre Stimme. »Die Sanitätsfähre hatte den anderen Kanal. Ich hab dir ihren Flugplan geschickt.«"
                          "Wir sagen es ihr zusammen", "Nach dem Besuch stehen zwei gleiche Tassen auf dem Tisch. Unter einer klebt ein Zettel ihrer Schwester. »Relais Theta. Die speichern dort beide Seiten eines Funkspruchs.«" |]
             Job = "Sanitätsfähre decken"; Report = "»Die Kleine auf Platz sechs durfte landen. Der Pilot sah hinterher schlimmer aus als die Patienten.«" }
           { Name = "Jonas Keller"; Call = "KELLER"; Faction = "AETHER · ehemaliger Zollpilot"
             Port = Some 1; Fee = 240; Talent = "Verstärkter Schild · 20 zusätzliche Schildpunkte"
             Intro = "»Ladung, Herkunft, Ziel. Entschuldige. Dreißig Jahre am Tor. Ich arbeite dran.«"
             Destination = 5; Story = "Der vierte Stempel"
             Lead = "Jonas trägt einen ausgesägten Zollstempel am Gürtel. Auf der Bastion Morgenlicht in Herrfort führt jemand unter seinem Namen weiter Dienst."
             Question = "Die Bescheide tragen die alte Dienstnummer von Jonas. Seine Nachfolgerin stempelt damit Kinder durch, deren Eltern keine zweite SIN bezahlen können. »Mein Pensionsantrag zieht eine Prüfung nach sich. Vier, das ist mein ganzes Geld.«"
             Choices = [| "Den Antrag zurückziehen", "Jonas nimmt wieder Nachtschichten an. Morgens stehen auf dem Tisch aus alten Zollformularen gefaltete Tiere."
                          "Als Zeuge für sie unterschreiben", "Der Antrag hängt im Einspruch. Auf der nächsten Liste stehen beide Namen nebeneinander. Jonas rahmt den Durchschlag ein." |]
             Job = "Beschlagnahmte Filter auslösen"; Report = "»Es fehlte Blatt vier. Ich habe sie gebeten, mir Blatt vier zu zeigen. Wir haben die Filter.«" }
           { Name = "Elena Cruz"; Call = "CRUZ"; Faction = "Piraten"
             Port = Some 2; Fee = 310; Talent = "Geschützexpertin · 25 % schnellere Geschosse"
             Intro = "»Wenn ich dich ausnehmen wollte, würdest du jetzt mit meinem Bruder verhandeln. Der ist billiger.«"
             Destination = 7; Story = "Die leere Schleppöse"
             Lead = "Elena kennt die Kerbe im Ring einer geborgenen Kapsel. Fliegt gemeinsam zur Letzten Leine in Dortmond und fragt nach dem alten Schleppschein."
             Question = "Der Schein zeigt, wer die Kapsel damals vom Seil geschnitten hat. Elena legt ihr Messer daneben. »Ich war siebzehn. Er hat die ganze Zeit von innen geklopft. Was schreib ich seiner Tochter?«"
             Choices = [| "Ihr die Wahrheit schreiben", "Ein Brief kommt zurück. Elena liest ihn einmal und lässt ihn auf dem Tisch liegen. »Sie will wissen, ob er Angst hatte.«"
                          "Den Schleppschein persönlich übergeben", "Die Tochter lässt Elena vor der Tür stehen. Am nächsten Tag schickt sie ihr die Koordinaten von drei weiteren Booten." |]
             Job = "Eine gestohlene Winde bergen"; Report = "»Der Verkäufer hat mich erkannt. Hat uns beiden die Verhandlung erspart.«" } |]

    // XP -1: noch nicht angeheuert. Auftrag 0: frei, 1: Kurier, 2: Fachauftrag,
    // 3: nach dem Ausstieg in der Krankenstation. Nur abgeschlossene Sprünge zählen.
    type Berth =
        { mutable XP: int; mutable Skill: int; mutable Job: int; mutable Left: int
          mutable Visited: bool; mutable Choice: int }
    // Signal fehlt in älteren Spielständen. 1 = zweite Spur gefunden,
    // 2 = den Familien geschickt, 3 = Aufnahme bleibt bei Claire.
    // Missing in legacy saves. The rescue supersedes a wartime missing-person
    // report without altering the prologue log or completing a side quest.
    type State = { Members: Berth[]; mutable Wing: int; mutable Home: string option; mutable Signal: int option
                   mutable Rescued: bool option }
    let create () =
        { Wing = -1; Home = None; Signal = None; Rescued = None
          Members = Array.init pilots.Length (fun _ ->
              { XP = -1; Skill = 0; Job = 0; Left = 0; Visited = false; Choice = 0 }) }

    let basePrice = 5000
    // Bereits angeheuerte Begleiter bleiben in alten Spielständen einsatzfähig.
    let contact crew id = id = 0 || crew.Members.[id].XP >= 0
    let homeSector crew = crew.Home |> Option.bind Universe.tryFindSector
    let atHome crew port = crew.Home = Some Universe.sectors.[port].Id
    // Der geretteten Claire gehört Jäger 02. Der Rettungsstatus bleibt
    // auch bei einem Wechsel des Wingmans und in älteren Rettungssaves erhalten.
    let hasOcelot crew = crew.Rescued = Some true && crew.Members.[0].XP >= 0
    let fliesOcelot crew = crew.Wing = 0 && hasOcelot crew
    let ocelotAtBase crew port =
        hasOcelot crew && crew.Members.[0].Left = 0 && (crew.Wing <> 0 || atHome crew port)
    let meetingPort crew id =
        match pilots.[id].Port with
        | Some port -> port
        | None -> Universe.sectors |> Array.findIndex (fun s -> crew.Home = Some s.Id)

    let buyBase crew port credits =
        if crew.Home.IsSome || credits < basePrice || port < 0 || port >= Universe.sectors.Length then None
        else
            let sector = Universe.sectors.[port]
            crew.Home <- Some sector.Id
            crew.Wing <- -1
            Some (-basePrice,"Basis gekauft · " + sector.Outpost.Name + " · " + string basePrice + " CR")

    let thresholds = [|0; 20; 50; 90; 140|]
    let maxXP = Array.last thresholds
    let level p = thresholds |> Array.sumBy (fun n -> if p.XP >= n then 1 else 0)
    let private award p amount = p.XP <- min maxXP (p.XP + amount)
    let private marks (origin: string option) key =
        origin |> Option.exists (fun text -> text.Split([|" · "|], System.StringSplitOptions.None) |> Array.contains key)
    let missing origin = marks origin "SILEX VERMISST"
    let price origin id = if id = 0 && marks origin "SILEX ENTWISCHT" then 0 else pilots.[id].Fee
    let available origin log id = id <> 0 || not (missing origin) || (Adventures.ending log 2).IsSome
    let duration job = if job = 1 then 1 else 2
    let pay p = (if p.Job = 1 then 55 else 150) + 10 * (level p - 1) + (if p.Choice = 2 then 25 else 0)
    let jobXP job = if job = 1 then 12 else 30
    let assigned crew = if crew.Wing < 0 then None else Some crew.Members.[crew.Wing]
    let active crew = if crew.Home.IsNone then None else assigned crew
    let departure crew =
        match crew.Wing,crew.Members.[crew.Wing].Choice with
        | 0,_ when crew.Signal = Some 2 -> "Seine Familie hat geantwortet. Sie wollen wissen, ob ich noch links fliege."
        | 0,_ when crew.Signal = Some 3 -> "Der Kanal bleibt zwischen uns, Banshee. Ich bin links."
        | 0,_ when crew.Signal = Some 1 -> "Ich hab die ganze Aufnahme. Lass uns zu Hause reden."
        | 0,1 -> "Hörst du das Besteck? Meine Schwester. Gut, ich bin links."
        | 0,2 -> "Die zweite Tasse ist fest. Ich bin links."
        | 0,_ -> "Falls du mich suchst, sieh nach links. Ein Stück tiefer."
        | 1,1 -> "Weck mich, wenn der Kaffee durch ist. War eine lange Schicht."
        | 1,2 -> "Zwei Unterschriften. Zum ersten Mal flieg ich gern am Zoll vorbei."
        | 1,_ -> "Ausflug genehmigt. Warte. Das darf ich gar nicht mehr."
        | _,1 -> "Ob er Angst hatte, hat sie gefragt. Ich weiß es noch."
        | _,2 -> "Drei Boote. Drei Kerben. Ich hab die Koordinaten dabei."
        | _ -> "Schöne Maschine. Was zahlen die für dich in einem Stück?"

    let limits id p =
        let rank = level p - 1
        let hull = 100 + 5*rank + (if p.Choice = 1 then 15 else 0)
        let shield = 50 + 3*rank + (if id = 1 then 20 else 0) + (if p.Skill = 2 then 15 else 0)
        float hull, float shield
    let laser p = 8. + 0.5 * float (level p - 1) + (if p.Skill = 1 then 2. else 0.)

    let equip id p (ship: Ship) =
        let hull, shield = limits id p
        ship.MaxHull <- hull
        ship.MaxShield <- shield
        ship.LaserDamage <- laser p
        if id = 0 then ship.FireInterval <- 0.20
        if id = 2 then ship.BoltSpeedScale <- 1.25

    let escort crew leader =
        let ship = Wingman.createEscort leader
        match active crew with
        | Some p ->
            equip crew.Wing p ship
            if fliesOcelot crew then
                // Ocelot, Bug -Z. Die beiden Lanzen liegen an den Flügelspitzen.
                ship.ObbCenter <- Vec3(0.,0.77,-0.5)
                ship.ObbHalf <- Vec3(4.55,1.66,6.)
                ship.Radius <- 6.6
                ship.GunLeft <- Vec3(-4.32,0.,0.26)
                ship.GunRight <- Vec3(4.32,0.,0.26)
            ship.Hull <- ship.MaxHull
            ship.Shield <- ship.MaxShield
        | None -> ()
        ship

    /// Keine Abrechnung pro Bild oder beim Laden. Eine fertige Schicht
    /// bleibt bis zur einmaligen Abholung im Hafen im Auftragsbuch stehen.
    let jump crew destination =
        if crew.Home.IsSome then
            crew.Members |> Array.iteri (fun id p ->
                if p.Left > 0 then
                    p.Left <- p.Left-1
                    if p.Left = 0 && p.Job = 3 then p.Job <- 0
                elif id = crew.Wing then
                    award p 10
                    if destination = pilots.[id].Destination then p.Visited <- true)

    let victory crew =
        active crew |> Option.iter (fun p -> award p 8)

    let eject crew =
        active crew |> Option.iter (fun p ->
            p.Job <- 3
            p.Left <- 2
            crew.Wing <- -1)

    let formation crew port =
        if crew.Home.IsSome && crew.Wing = 0 && crew.Members.[0].Choice = 2 && crew.Signal.IsNone && port = 4 then
            crew.Signal <- Some 1
            Some "»Silex hält sich links.« Hörst du ihn, Banshee? Ich hab den Rest."
        else None

    type Action = Hire | Fly | Rest | Send of int | Collect | Learn of int | Answer of int | Share of bool

    /// Ausschließlich am Dock. Derselbe Vertrag kann nie gleichzeitig als
    /// Eskorte und als eigener Flug laufen. Ungültige Wünsche ändern nichts.
    let act crew origin log port credits id action =
        if crew.Home.IsNone || id < 0 || id >= pilots.Length || not (contact crew id) || port < 0 || port >= Universe.sectors.Length then None
        else
            let p = crew.Members.[id]
            let who = pilots.[id]
            let fee = price origin id
            let idle = p.XP >= 0 && p.Job = 0
            let home = idle && atHome crew port && crew.Wing <> id
            let ok line = Some (0,line)
            match action with
            | Hire when p.XP = -1 && port = meetingPort crew id && credits >= fee && available origin log id ->
                p.XP <- 0
                let welcome = who.Name + " gehört jetzt zu deiner Crew."
                if fee = 0 then ok welcome else Some (-fee,welcome)
            | Fly when idle && crew.Wing <> id ->
                crew.Wing <- id
                ok (who.Call + " startet beim Abdocken mit dir.")
            | Rest when crew.Wing = id ->
                crew.Wing <- -1
                ok (who.Name + " ist wieder auf der Basis.")
            | Send job when idle && crew.Wing <> id && (job = 1 || job = 2) ->
                p.Job <- job
                p.Left <- duration job
                ok (who.Call + " ist unterwegs.")
            | Collect when (p.Job = 1 || p.Job = 2) && p.Left = 0 ->
                let reward = pay p
                let xp = min (maxXP-p.XP) (jobXP p.Job)
                let line =
                    if id = 0 && p.Job = 2 && p.Choice = 1 && crew.Signal.IsNone then
                        crew.Signal <- Some 1
                        "»Die Fähre hat alles mitgeschnitten. Komm nach Hause, Banshee. Hör dir das an.«"
                    elif p.Job = 2 then who.Report
                    else "»Post abgeliefert. Quittung liegt bei.«"
                award p xp
                p.Job <- 0
                Some (reward, sprintf "%s   +%d CR · +%d EP" line reward xp)
            | Learn skill when idle && level p >= 2 && p.Skill = 0 && (skill = 1 || skill = 2) ->
                p.Skill <- skill
                ok "Spezialisierung eingetragen."
            | Answer choice when home && p.Visited && p.Choice = 0 && (choice = 1 || choice = 2) ->
                p.Choice <- choice
                award p 20
                ok "Das Gespräch steht in deinem Logbuch."
            | Share send when id = 0 && home && crew.Signal = Some 1 ->
                crew.Signal <- Some (if send then 2 else 3)
                award p 20
                ok "Claire schaltet das Aufnahmegerät aus."
            | _ -> None
