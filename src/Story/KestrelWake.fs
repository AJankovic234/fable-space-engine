namespace SpaceEngine

// Übergang vom Prolog „NULL-SIGNATUR“ ins Hauptspiel: Die Kapsel wird an Dock zwei
// des Bergbau-Depots Kestrel geöffnet. Voss findet einen Piloten ohne Namen, ohne SIN
// und mit einer gesperrten Stack-Partition (SCHLEIER-0) und gibt ihm die Kennung
// Kestrel-04 eines Toten. Danach öffnet sich die Schiffswahl als Voss' Angebot.
//
// Vier Filme geben den Takt vor: Sätze, Geräusche und Stempel liegen auf festen Filmbildern
// (tools/film/shots/kestrel-*.py nennt dieselben Bildnummern).
// tests/Story/kestrel-wake.test.mjs prüft die Schnitte gegen die Mediendateien.

open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

/// `Who`: Name über dem Untertitel. Der Pilot hat keinen, bis Voss ihm einen gibt.
/// `Voice`: Länge der Aufnahme in Sekunden (MP3 ohne Encoder-Polster).
/// `At`: Nummer des Films und das Bild darin, auf dem der Satz beginnt.
/// `Turns`: Sekunden im Satz, an denen der Untertitel zum nächsten der letzten Teilsätze wechselt.
type WakeLine = { Id: string; Who: string; Text: string; Voice: float; At: int * int; Turns: float[] }

type WakeState =
    { mutable Time: float
      /// Tonereignisse, die der letzte Schritt überquert hat (für `playCues`).
      Cues: ResizeArray<string>
      /// Gefechtsbilanz des Prologs; sie bleibt als einzige lesbare Zeile im Stack.
      Tally: string }

[<RequireQualifiedAccess>]
module KestrelWake =
    let Voss = "VOSS"
    /// Der Pilot, solange er keinen Namen hat, und danach.
    let Nobody = "DU"
    let Vier = "VIER"
    let Heading = "KESTREL · DOCK ZWEI"
    let Subheading = "31 STUNDEN SPÄTER"

    /// Filme A bis D mit ihrer Länge in Bildern. Sie laufen ohne Lücke hintereinander.
    let private films =
        [| "kestrel-erwachen", 504
           "kestrel-luft", 664
           "kestrel-plakete", 1200
           "kestrel-wrackplatz", 650 |]

    let lines : WakeLine[] =
        [| { Id = "kestrel_wake_a1_voss"; Who = Voss; Voice = 4.58; At = (0, 128); Turns = [| 3.50 |]
             Text = "Ganz ruhig, bleib liegen. Ich bin Voss. Weißt du, wie du heißt?" }
           { Id = "kestrel_wake_a2_vier"; Who = Nobody; Voice = 1.78; At = (0, 256); Turns = [||]
             Text = "Nein. Wo bin ich?" }
           { Id = "kestrel_wake_a3_voss"; Who = Voss; Voice = 7.55; At = (0, 309); Turns = [| 5.06 |]
             Text = "Auf Kestrel, Dock zwei. Ein Erzschlepper hat deine Kapsel aufgelesen. Und im Register stehst du auch nicht." }
           // Die Station sperrt die Luft: Not vor der Kennung.
           { Id = "kestrel_wake_b1_vier"; Who = Nobody; Voice = 0.55; At = (1, 28); Turns = [||]
             Text = "Was war das?" }
           { Id = "kestrel_wake_b2_voss"; Who = Voss; Voice = 6.05; At = (1, 56); Turns = [| 1.07; 4.69 |]
             Text = "Die Lüftung. Die Station bucht jeden Atemzug auf eine Kennung, und du hast keine. Also dreht sie dir die Luft ab." }
           { Id = "kestrel_wake_b3_vier"; Who = Nobody; Voice = 1.75; At = (1, 212); Turns = [||]
             Text = "Dann dreh sie wieder auf." }
           { Id = "kestrel_wake_b4_voss"; Who = Voss; Voice = 5.83; At = (1, 265); Turns = [| 2.93 |]
             Text = "Kann ich nicht, die Luft gehört AETHER. Was hier noch steht, reicht vielleicht zwei Minuten." }
           { Id = "kestrel_wake_b5_voss"; Who = Voss; Voice = 1.89; At = (1, 420); Turns = [||]
             Text = "Warte, ich hab da was." }
           { Id = "kestrel_wake_b6_voss"; Who = Voss; Voice = 6.24; At = (1, 500); Turns = [| 2.59 |]
             Text = "Von denen ist keiner zurückgekommen. Ich hab sie nie abgemeldet, deshalb laufen ihre Nummern noch." }
           // Die Kennung hat einen Preis, und der Pilot fragt danach.
           { Id = "kestrel_wake_c1_voss"; Who = Voss; Voice = 5.42; At = (2, 14); Turns = [| 4.23 |]
             Text = "Kestrel vier. Die hat Halden gehört, ’nem Kurier. Bei dem war ich zu spät." }
           { Id = "kestrel_wake_c2_vier"; Who = Nobody; Voice = 2.61; At = (2, 158); Turns = [||]
             Text = "Ich soll die Nummer von einem Toten nehmen?" }
           { Id = "kestrel_wake_c3_voss"; Who = Voss; Voice = 7.51; At = (2, 230); Turns = [| 1.48 |]
             Text = "Er braucht sie nicht mehr. Du kriegst damit Luft, Sprit und ’nen Liegeplatz, und AETHERs Drohnen lassen dich durch." }
           { Id = "kestrel_wake_c4_vier"; Who = Nobody; Voice = 1.44; At = (2, 420); Turns = [||]
             Text = "Und was willst du dafür?" }
           { Id = "kestrel_wake_c5_voss"; Who = Voss; Voice = 4.78; At = (2, 464); Turns = [| 1.82 |]
             Text = "Dass du sie abarbeitest. Ich hab Fracht hier stehen und zu wenig Piloten." }
           { Id = "kestrel_wake_c6_vier"; Who = Nobody; Voice = 2.83; At = (2, 594); Turns = [||]
             Text = "Ich weiß nicht mal, ob ich fliegen kann." }
           { Id = "kestrel_wake_c7_voss"; Who = Voss; Voice = 5.98; At = (2, 672); Turns = [| 3.50 |]
             Text = "Du hast in ’ner Pilotenkapsel gelegen, das reicht mir. Los, schieb sie rein, bevor dir schwarz wird." }
           { Id = "kestrel_wake_c8_voss"; Who = Voss; Voice = 3.34; At = (2, 908); Turns = [||]
             Text = "Na also. Jetzt atme erst mal durch." }
           { Id = "kestrel_wake_c9_vier"; Who = Nobody; Voice = 2.41; At = (2, 1003); Turns = [||]
             Text = "Und wie nennst du mich jetzt?" }
           { Id = "kestrel_wake_c10_voss"; Who = Voss; Voice = 3.94; At = (2, 1070); Turns = [| 1.08 |]
             Text = "Vier. Das steht drauf, und im Funk versteht’s jeder." }
           { Id = "kestrel_wake_d1_voss"; Who = Voss; Voice = 5.03; At = (3, 0); Turns = [| 2.90 |]
             Text = "Siehst du die Rümpfe da hinten? Such dir einen aus. Wenn du mit anpackst, kriegen wir ihn wieder hoch." }
           { Id = "kestrel_wake_d2_vier"; Who = Vier; Voice = 1.48; At = (3, 150); Turns = [||]
             Text = "Und wenn ich damit abhaue?" }
           { Id = "kestrel_wake_d3_voss"; Who = Voss; Voice = 6.59; At = (3, 196); Turns = [| 4.39 |]
             Text = "Dann melde ich die Nummer ab, und du stehst wieder ohne Luft da. Aber so schätz ich dich nicht ein." }
           // Voss' eigene offene Rechnung mit AETHER: Haken für seine Rolle in Akt III. Vier zitiert den Satz beim ersten Abflug.
           { Id = "kestrel_wake_d4_voss"; Who = Voss; Voice = 7.09; At = (3, 376); Turns = [| 5.56 |]
             Text = "Und wenn du da draußen AETHER begegnest, ruf mich an, bevor du mit denen redest. Mit denen hab ich noch was zu klären." } |]

    /// Bernsteinfarbener Scan des alten Stationsscanners. Die markierte Zeile trägt
    /// den letzten Cyan-Rest der Wraith.
    let scanLines =
        [| "KAPSEL GEÖFFNET · VITALWERTE STABIL"
           "KORTIKAL-STACK LESBAR · 1 PARTITION GESPERRT"
           "SIN: KEINE · REGISTER: KEIN TREFFER" |]
    let PartitionLine = 1
    let PartitionTag = "[SCHLEIER-0]"

    let StampTitle = "KENNUNG ZUGEWIESEN · KESTREL-04"
    let StampDetail = "DOCKFREIGABE VORLÄUFIG · SAUERSTOFF GEDECKT"

    /// Vitalpuls im Doppeltakt (1,8 s wie die Notbake), bis die Luke aufgeht.
    let pulses = [| 0.3; 2.1 |]
    let HatchAt = 3.4
    let HeadAt = 4.0
    let ScanAt = 4.6
    let ScanStep = 1.0
    /// Nach diesem Satz schiebt der Pilot die Marke in den Leser und der Kennungsstempel erscheint.
    let StampLine = 15
    let FadeTime = 1.4

    let private filmStarts =
        films |> Array.scan (fun start (_, frames) -> start + float frames / 24.0) HatchAt
    /// Szenenzeit eines Filmbilds.
    let private frameAt (film, frame) = filmStarts.[film] + float (frame: int) / 24.0

    let lineStarts = lines |> Array.map (fun line -> frameAt line.At)

    /// Die kürzesten Sätze blieben sonst nicht lange genug im Bild.
    let MinCaption = 1.4
    /// Wie lange ein Satz im Bild steht: die Aufnahme plus ein Nachklang. Vor dem nächsten Satz ist der
    /// Untertitel einen Wimpernschlag leer, sonst fällt der Wechsel der Sprecher nicht auf.
    let lineEnd i =
        let until = lineStarts.[i] + max MinCaption (lines.[i].Voice + 0.5)
        if i + 1 < lines.Length then min until (lineStarts.[i + 1] - 0.08) else until
    /// Voss' erster Satz. Kurz davor geben Überschrift und Scan den Blick auf ihn frei.
    let VoiceAt = lineStarts.[0]
    /// Die Lampe am Leser leuchtet auf.
    let StampAt = frameAt (2, 848)
    /// Die Luft ist wieder da und Voss spricht weiter: Der Stempel macht den Untertiteln Platz.
    let ClearAt = lineStarts.[StampLine + 1]
    let Duration = Array.last filmStarts
    let EndAt = Duration - FadeTime

    /// Filme A bis D nach Startzeit.
    let videoClips : (float * string)[] =
        films |> Array.mapi (fun i (name, _) -> filmStarts.[i], "/assets/intro/" + name + ".mp4")

    /// Aktiver Film und dessen interne Filmzeit (0 vor dem Lukenschlag).
    let activeVideo (t: float) : (string * float) option =
        let mutable chosen : (string * float) option = None
        for startAt, file in videoClips do
            if t >= startAt then chosen <- Some (file, t - startAt)
        chosen

    /// Haltepunkte für Leertaste und Klick: Luke, jeder Satz, Stempel, Abblende.
    /// Der erste Satz eines neuen Films hält auf dem Schnitt, damit dessen Geräusch nicht fehlt.
    let stops =
        let sentences =
            lines |> Array.mapi (fun i line ->
                let film = fst line.At
                if i > 0 && film <> fst lines.[i - 1].At then filmStarts.[film] else lineStarts.[i])
        Array.concat [ [| HatchAt |]; sentences; [| StampAt; EndAt |] ] |> Array.sort

    let create (tally: string) : WakeState =
        { Time = 0.0; Cues = ResizeArray(); Tally = tally }

    let isDone (s: WakeState) = s.Time >= Duration

    /// Index des Satzes, der gerade gesprochen wird, sonst -1.
    let activeLine (t: float) =
        let mutable found = -1
        for i in 0 .. lines.Length - 1 do
            if t >= lineStarts.[i] && t < lineEnd i then found <- i
        found

    // Jeder Teilsatz erscheint erst an seiner Sprechpause, insbesondere beim Kurier.
    let private captions =
        lines |> Array.map (fun line ->
            let rec split (text: string) turns =
                if turns = 0 then [ text ]
                else
                    let at = max (text.LastIndexOf(". ")) (text.LastIndexOf("? "))
                    split (text.Substring(0, at + 1)) (turns - 1) @ [ text.Substring(at + 2) ]
            split line.Text line.Turns.Length |> List.toArray)

    let captionAt i t =
        let into = t - lineStarts.[i]
        captions.[i].[lines.[i].Turns |> Array.filter (fun turn -> into >= turn) |> Array.length]

    /// Wie viele Scanzeilen schon stehen.
    let scanCount (t: float) =
        if t < ScanAt then 0 else min scanLines.Length (1 + int ((t - ScanAt) / ScanStep))

    /// Öffnung der Luke: 0 = geschlossen, 1 = voll im Natriumlicht.
    let light (t: float) =
        let u = (t - HatchAt) / 2.6
        if u <= 0.0 then 0.0 elif u >= 1.0 then 1.0 else u * u * (3.0 - 2.0 * u)

    /// Abblende am Ende (0 = Bild, 1 = schwarz).
    let fade (t: float) =
        let u = (t - EndAt) / FadeTime
        if u <= 0.0 then 0.0 elif u >= 1.0 - 1e-9 then 1.0 else u

    let private events =
        Array.concat
            [ pulses |> Array.map (fun at -> at, "pulse")
              [| HatchAt, "hatch"
                 ScanAt, "scan"
                 ScanAt + ScanStep, "scan"
                 ScanAt + ScanStep * float PartitionLine, "glitch"
                 ScanAt + ScanStep * 2.0, "scan"
                 // Die Station sperrt die Luft, Voss klopft an die Anzeige und geht zum Spind.
                 frameAt (1, 10), "louvre"
                 frameAt (1, 62), "knock"
                 frameAt (1, 440), "locker"
                 // Die Marke fällt in ihre Kette. Nach dem Stempel kommt die Luft zurück, dann klopft Voss auf die Luke und geht.
                 frameAt (2, 1), "chain"
                 StampAt, "stamp"
                 frameAt (2, 889), "air"
                 frameAt (2, 1172), "knock"
                 // Hinter dem Tor setzt der Kran einen Rumpf ab.
                 frameAt (3, 124), "yard" |]
              lineStarts |> Array.mapi (fun i at -> at, "line:" + string i) ]

    let step (s: WakeState) (dt: float) =
        let before = s.Time
        s.Time <- min Duration (s.Time + dt)
        for at, cue in events do
            // Ereignisse, die ein Sprung weit hinter sich gelassen hat, bleiben stumm.
            if at > before && at <= s.Time && s.Time - at < 0.35 then s.Cues.Add cue

    /// Leertaste oder Klick: zum nächsten Haltepunkt; in der Abblende sofort fertig.
    let advance (s: WakeState) =
        match stops |> Array.tryFind (fun at -> at > s.Time + 0.05) with
        | Some at -> s.Time <- at - 0.001
        | None -> s.Time <- Duration

    /// K: direkt in die Abblende.
    let skip (s: WakeState) =
        if s.Time < EndAt then s.Time <- EndAt

    // ---- Herkunft im Spielstand ------------------------------------------------------
    // Wer den Prolog über „Neues Spiel“ gespielt hat, trägt dessen Bilanz im Flug.

    let mutable private origin : string option = None
    let restore (value: string option) = origin <- value
    let current () = origin
    let MaxTally = 160
    let validOrigin (value: string) = value.Length <= MaxTally

    /// Logbuch-Einträge für einen Flug, der im Prolog begann.
    let logEntries (tally: string) =
        [| yield "Gütsel · Außenrand",
                 "Aufgewacht in einer Kapsel, ohne Namen und ohne Kennung. Die Kalte Ader hat mich von ganz draußen geholt, Voss hat mir die SIN eines Toten gegeben: Kestrel-04."
           if tally <> "" then
               yield "Stack · " + PartitionTag,
                     "Gesperrt. Lesbar ist nur eine Prüfzeile, mit der ich nichts anfangen kann: " + tally + "." |]

    // ---- Ton --------------------------------------------------------------------------

    [<Emit("(typeof window !== 'undefined' && window.__space2601PrologAudio) || null")>]
    let private prologAudio () : obj = jsNative

    let playCues (s: WakeState) (sound: SoundEngine) =
        let api = prologAudio ()
        if not (isNull api) then
            api?silence(sound.Muted)
            // Die Aufnahmen und Tonpaket T1–T4 früh laden, damit auch ein Sprung per Leertaste sofort spielt.
            if s.Time < 1.0 then
                api?preload()
                for line in lines do api?warm(line.Id)
            // Keine Percussion-/Melodie-Musik während Aufwachen & Scan (Dock-2-Atmo + Foley + Voss).
            // Erst beim letzten Satz (Voss' eigene Rechnung mit AETHER) schleicht sich ein tiefer, gedämpfter Unterton ein.
            // Kein Doppel-Ducking mehr — updateMusic duckt einmalig selbst.
            let env = light s.Time * (1.0 - fade s.Time)
            let lateDrone = s.Time >= Array.last lineStarts
            let calm = if lateDrone then 0.14 * env else 0.0
            api?updateMusic(calm, 0.0, 0.0, 1.0, 480.0, sound.Muted)
            api?updateWakeAmb(env, sound.Muted)
            if not sound.Muted then
                for cue in s.Cues do
                    match cue with
                    | "pulse" -> api?beaconPulse()
                    | "hatch" -> api?wakeHatch()
                    | "scan" -> api?wakeScan()
                    | "glitch" -> api?stackGlitch()
                    | "louvre" -> api?wakeLouvre()
                    | "knock" -> api?wakeKnock()
                    | "locker" -> api?wakeLocker()
                    | "chain" -> api?wakeChain()
                    | "air" -> api?wakeAir()
                    | "stamp" -> api?wakeStamp()
                    | "yard" -> api?wakeYard()
                    | c when c.StartsWith "line:" ->
                        let idx = int (c.Substring 5)
                        let line = lines.[idx]
                        // Voss steht in der Halle, die eigene Stimme sitzt im Kopf.
                        api?tryVoice(line.Id, 0.0, true, (if line.Who = Voss then 4 else 0), idx = 0)
                    | _ -> ()
        s.Cues.Clear()

    // ---- Darstellung ------------------------------------------------------------------

    let private el id = document.getElementById id

    let private setText (node: HTMLElement) (value: string) =
        if not (isNull node) && node.textContent <> value then node.textContent <- value

    let private setHidden (node: HTMLElement) (value: bool) =
        if not (isNull node) && node.hidden <> value then node.hidden <- value

    [<Emit("""(() => {
        if (typeof window === "undefined") return {};
        return window.__space2601WakeVideoFailed || (window.__space2601WakeVideoFailed = {});
    })()""")>]
    let private failedVideos () : obj = jsNative

    // Direkt als JS: der dynamische Setter `failedVideos ()?(file) <- "1"` im onerror-Abschluss
    // übersetzt Fable zu Code mit undefiniertem `copyOfStruct` – fehlende Filme blieben dann aktiv.
    [<Emit("""(window.__space2601WakeVideoFailed || (window.__space2601WakeVideoFailed = {}))[$0] = "1" """)>]
    let private markVideoFailed (_file: string) : unit = jsNative

    let private isVideoFailed (file: string) =
        let failed = failedVideos ()
        unbox<string> failed?(file) = "1"

    /// Zwei übereinanderliegende Filmebenen: Der nächste Film lädt verdeckt in der anderen Ebene
    /// vor und wird über den alten geblendet, sobald sein erstes Bild steht (CSS-Übergang auf `.on`).
    /// So gibt es beim Wechsel zwischen den vier Filmen weder Schwarzbild noch harten Schnitt.
    let private filmSlots = [| "wake-video"; "wake-video-b" |]

    /// So viele Sekunden vor seinem Einsatz lädt ein Film vor.
    let PreloadLead = 8.0

    /// Jeder Film reicht bis zum nächsten Schnitt bzw. bis Schwarz.
    /// Bei einer geänderten Aufnahme keine extreme Zeitlupe oder Zeitraffer erzwingen.
    let clipRate i duration =
        let stop = if i + 1 < videoClips.Length then fst videoClips.[i + 1] else Duration
        min 1.1 (max 0.85 (duration / (stop - fst videoClips.[i])))

    let private setClass (node: HTMLElement) (name: string) (on: bool) =
        if not (isNull node) && node.classList.contains name <> on then
            if on then node.classList.add name else node.classList.remove name

    let private pauseFilm (video: HTMLVideoElement) =
        if not (unbox<bool> video?paused) then video?pause()

    let private ensureFilm (video: HTMLVideoElement) (file: string) =
        if unbox<string> video?dataset?file <> file then
            video?dataset?file <- file
            let failedFile = file
            video?onerror <- fun (_: obj) -> markVideoFailed failedFile
            video.src <- file
            video?load()

    let private filmReady (video: HTMLVideoElement) = unbox<int> video?readyState >= 2

    let private syncVideo (root: HTMLElement) (t: float) =
        let slots = filmSlots |> Array.map (fun id -> el id :?> HTMLVideoElement)
        if slots |> Array.forall (fun v -> not (isNull v)) then
            let usable i = not (isVideoFailed (snd videoClips.[i]))
            let slotOf i = i % slots.Length
            // Zuletzt gestarteter, nicht fehlgeschlagener Film; danach der nächste brauchbare.
            let mutable active = -1
            for i in 0 .. videoClips.Length - 1 do
                if t >= fst videoClips.[i] && usable i then active <- i
            let mutable next = -1
            for i in videoClips.Length - 1 .. -1 .. active + 1 do
                if usable i then next <- i
            let mutable shown = -1
            if active >= 0 then
                let video = slots.[slotOf active]
                let startAt, file = videoClips.[active]
                ensureFilm video file
                if filmReady video then
                    let dur = unbox<float> video?duration
                    let rate = if dur > 0.1 then clipRate active dur else 1.0
                    if abs (unbox<float> video?playbackRate - rate) > 0.001 then video?playbackRate <- rate
                    let clipTime = (t - startAt) * rate
                    let targetAt = if dur > 0.1 then max 0.0 (min clipTime (dur - 0.04)) else 0.0
                    let cur = unbox<float> video?currentTime
                    if not (unbox<bool> video?seeking) && abs (cur - targetAt) > 0.12 then
                        video?currentTime <- targetAt
                    if dur > 0.1 && clipTime < dur - 0.05 then
                        if unbox<bool> video?paused then
                            // Ein Schnitt oder Überspringen kann den noch ausstehenden
                            // Wiedergabestart abbrechen. Der Clip bleibt dann verwendbar.
                            let playback = video?play()
                            playback?catch (fun (error: obj) ->
                                if unbox<string> error?name <> "AbortError" && unbox<string> video?dataset?file = file then
                                    markVideoFailed file) |> ignore
                    else pauseFilm video
                    shown <- slotOf active
            let activeSlot = if active >= 0 then slotOf active else -1
            if next >= 0 && slotOf next <> activeSlot && t >= fst videoClips.[next] - PreloadLead then
                let video = slots.[slotOf next]
                ensureFilm video (snd videoClips.[next])
                pauseFilm video
                if filmReady video && unbox<float> video?currentTime > 0.05 then video?currentTime <- 0.0
            // Ohne fertiges neues Bild bleibt der bisher sichtbare Film stehen.
            if shown >= 0 then
                slots |> Array.iteri (fun i v ->
                    setClass v "on" (i = shown)
                    if i <> shown then pauseFilm v)
            elif active < 0 then
                for v in slots do
                    setClass v "on" false
                    pauseFilm v
            setClass root "filmed" (slots |> Array.exists (fun v -> v.classList.contains "on"))

    let show () =
        let root = el "kestrel-wake"
        if not (isNull root) then
            root.hidden <- false
            setText (el "wake-heading") Heading
            setText (el "wake-sub") Subheading
            setText (el "wake-stamp-title") StampTitle
            setText (el "wake-stamp-detail") StampDetail
            let scan = el "wake-scan"
            scan.innerHTML <- ""
            scanLines |> Array.iteri (fun i line ->
                let p = document.createElement "p"
                p.textContent <- line
                if i = PartitionLine then
                    let tag = document.createElement "span"
                    tag.className <- "wake-partition"
                    tag.textContent <- " " + PartitionTag
                    p.appendChild tag |> ignore
                p.hidden <- true
                scan.appendChild p |> ignore)

    let hide () =
        let api = prologAudio ()
        if not (isNull api) then
            api?stopWakeAmb()
            api?stopMusic()
            api?stopVoice()
        let root = el "kestrel-wake"
        if not (isNull root) then root.hidden <- true
        for id in filmSlots do
            let video = el id :?> HTMLVideoElement
            if not (isNull video) then
                pauseFilm video
                setClass video "on" false
        if not (isNull root) then
            setClass root "filmed" false
            setClass root "scanned" false

    let sync (s: WakeState) =
        let root = el "kestrel-wake"
        if not (isNull root) then
            let t = s.Time
            root?style?setProperty("--wake-light", string (light t))
            root?style?setProperty("--wake-fade", string (fade t))
            let head = el "wake-head"
            setHidden head (t < HeadAt)
            setClass root "scanned" (t >= VoiceAt - 0.45)
            let scan = el "wake-scan"
            let shown = scanCount t
            for i in 0 .. scan.children.length - 1 do
                setHidden (scan.children.[i] :?> HTMLElement) (i >= shown)
            let glitching = t >= ScanAt + ScanStep * float PartitionLine && t < ScanAt + ScanStep * float PartitionLine + 0.9
            if root.classList.contains "glitch" <> glitching then root.classList.toggle "glitch" |> ignore
            let i = activeLine t
            setHidden (el "wake-caption") (i < 0)
            if i >= 0 then
                setText (el "wake-speaker") lines.[i].Who
                setText (el "wake-text") (captionAt i t)
            setHidden (el "wake-stamp") (t < StampAt || t >= ClearAt)
            syncVideo root t
