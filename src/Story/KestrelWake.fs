namespace SpaceEngine

// Übergang vom Prolog „NULL-SIGNATUR“ ins Hauptspiel: Die Kapsel wird an Dock zwei
// des Bergbau-Depots Kestrel geöffnet. Voss findet einen Piloten ohne Namen, ohne SIN
// und mit einer gesperrten Stack-Partition (SCHLEIER-0) und gibt ihm die Kennung
// Kestrel-04 eines Toten. Danach öffnet sich die Schiffswahl als Voss' Angebot.
//
// Drei Filme teilen sich die Zeitachse mit Sprache, Untertiteln und Geräuschen.
// tests/Story/kestrel-wake.test.mjs prüft auch die Schnitte gegen die Mediendateien.

open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

/// `Voice`: Länge der Aufnahme in Sekunden (MP3 ohne Encoder-Polster), 0 ohne Aufnahme.
type WakeLine = { Id: string; Text: string; Recorded: bool; Voice: float }

type WakeState =
    { mutable Time: float
      /// Tonereignisse, die der letzte Schritt überquert hat (für `playCues`).
      Cues: ResizeArray<string>
      /// Gefechtsbilanz des Prologs; sie bleibt als einzige lesbare Zeile im Stack.
      Tally: string }

[<RequireQualifiedAccess>]
module KestrelWake =
    let Speaker = "VOSS"
    let Heading = "KESTREL · DOCK ZWEI"
    let Subheading = "31 STUNDEN SPÄTER"

    /// Hauptfilm der Szene (Film A). Zusammen mit Film C und D in `videoClips`.
    let VideoFile : string option = Some "/assets/intro/kestrel-erwachen.mp4"

    let lines : WakeLine[] =
        [| { Id = "kestrel_wake_01_voss"; Recorded = true; Voice = 4.32
             Text = "Hey, ganz ruhig. Ich bin Voss. Weißt du noch, wie du heißt?" }
           { Id = "kestrel_wake_02_voss"; Recorded = true; Voice = 2.57
             Text = "Schon gut. Dein Stack verrät mir auch nichts." }
           { Id = "kestrel_wake_03_voss"; Recorded = true; Voice = 4.16
             Text = "Ohne Kennung drehen sie dir hier sogar die Luft ab. Wart mal, ich hab da was." }
           { Id = "kestrel_wake_04_voss"; Recorded = true; Voice = 5.09
             Text = "Kestrel vier. Die hat ’nem Kurier gehört. Bei dem war ich zu spät." }
           { Id = "kestrel_wake_05_voss"; Recorded = true; Voice = 4.23
             Text = "Siehst du die Wracks da hinten? Wenn du mit anpackst, kriegen wir eins davon wieder hoch." }
           // Voss' eigene offene Rechnung mit AETHER: Haken für seine Rolle in Akt III.
           { Id = "kestrel_wake_06_voss"; Recorded = true; Voice = 5.83
             Text = "Und wenn dir da draußen AETHER über den Weg läuft, ruf mich. Mit denen hab ich noch was zu klären." } |]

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
    let ScanAt = 5.0
    let ScanStep = 1.1
    // Schnitt auf Voss, sobald die Luke offen ist.
    let VoiceAt = HatchAt + 7.0
    /// Nach diesem Satz erscheint der Kennungsstempel.
    let StampLine = 3
    // Zeit nach dem Untertitel. Voss wartet auf eine Antwort, holt die Kennung
    // aus dem Spind und lässt den Piloten zuletzt einen Blick ins Dock werfen.
    let private pauses = [| 1.25; 0.11; 2.60; 1.35; 3.30; 0.49 |]
    let private StampHold = 2.05
    let FadeTime = 1.4

    /// Lesezeit eines Satzes, solange er nur als Untertitel läuft.
    let readTime (text: string) = max 4.0 (1.5 + float text.Length * 0.052)

    /// Wie lange ein Satz im Bild steht: die Aufnahme plus ein kurzer Nachklang, sonst die Lesezeit.
    let lineLength (line: WakeLine) = if line.Recorded then line.Voice + 0.25 else readTime line.Text

    let lineStarts =
        let starts = Array.zeroCreate lines.Length
        let mutable t = VoiceAt
        for i in 0 .. lines.Length - 1 do
            starts.[i] <- t
            t <- t + lineLength lines.[i] + pauses.[i]
            if i = StampLine then t <- t + StampHold
        starts

    let lineEnd i = lineStarts.[i] + lineLength lines.[i]
    // Im Film leuchtet der Leser 13,70 s nach dem Schnitt auf den Spind auf.
    let StampAt = lineEnd StampLine + pauses.[StampLine]
    let EndAt = lineEnd (lines.Length - 1) + Array.last pauses
    /// Schnitt auf den Wrackplatz nach dem Stempel.
    let ClearAt = lineStarts.[min (lines.Length - 1) (StampLine + 1)]
    let Duration = EndAt + FadeTime

    /// Filme A, C und D nach Startzeit. Der nächste Schnitt folgt der Dialogpause.
    let videoClips : (float * string)[] =
        [| HatchAt, "/assets/intro/kestrel-erwachen.mp4"
           lineStarts.[2], "/assets/intro/kestrel-kennung.mp4"
           lineStarts.[4], "/assets/intro/kestrel-wrackplatz.mp4" |]

    /// Aktiver Film und dessen interne Filmzeit (0 vor dem Lukenschlag).
    let activeVideo (t: float) : (string * float) option =
        let mutable chosen : (string * float) option = None
        for startAt, file in videoClips do
            if t >= startAt then chosen <- Some (file, t - startAt)
        chosen

    /// Haltepunkte für Leertaste und Klick: Luke, jeder Satz, Stempel, Abblende.
    let stops =
        Array.concat [ [| HatchAt |]; lineStarts; [| StampAt; EndAt |] ] |> Array.sort

    let create (tally: string) : WakeState =
        { Time = 0.0; Cues = ResizeArray(); Tally = tally }

    let isDone (s: WakeState) = s.Time >= Duration

    /// Index des Satzes, der gerade gesprochen wird, sonst -1.
    let activeLine (t: float) =
        let mutable found = -1
        for i in 0 .. lines.Length - 1 do
            if t >= lineStarts.[i] && t < lineEnd i then found <- i
        found

    // Der letzte Satz erscheint erst an der Sprechpause, insbesondere beim Kurier.
    let private captions =
        let changes = [| 2.70; 0.0; 2.62; 3.57; 1.48; 4.12 |]
        lines |> Array.mapi (fun i line ->
            let split = max (line.Text.LastIndexOf(". ")) (line.Text.LastIndexOf("? "))
            if split < 0 || changes.[i] = 0.0 then 0.0, line.Text, line.Text
            else lineStarts.[i] + changes.[i], line.Text.Substring(0, split + 1), line.Text.Substring(split + 2))

    let captionAt i t =
        let change, first, last = captions.[i]
        if t < change then first else last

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
                 lineStarts.[2] + 0.65, "locker"
                 StampAt, "stamp"
                 // Erst beim Gang durchs Tor hallt die Werft herein.
                 lineEnd 4, "yard" |]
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
            // Voss' Aufnahmen und Tonpaket T1–T4 früh laden, damit auch ein Sprung per Leertaste sofort spielt.
            if s.Time < 1.0 then
                api?preload()
                for line in lines do
                    if line.Recorded then api?warm(line.Id)
            // Keine Percussion-/Melodie-Musik während Aufwachen & Scan (Dock-2-Atmo + Foley + Voss).
            // Erst bei Satz 6 (Voss' eigene Rechnung mit AETHER) schleicht sich ein tiefer, gedämpfter Unterton ein.
            // Kein Doppel-Ducking mehr — updateMusic duckt einmalig selbst.
            let env = light s.Time * (1.0 - fade s.Time)
            let lateDrone = activeLine s.Time = 5 || s.Time >= lineStarts.[5]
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
                    | "locker" -> api?wakeLocker()
                    | "stamp" -> api?wakeStamp()
                    | "yard" -> api?wakeYard()
                    | c when c.StartsWith "line:" ->
                        let idx = int (c.Substring 5)
                        let line = lines.[idx]
                        if line.Recorded then api?tryVoice(line.Id, 0.0, true, 4, idx = 0)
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
    /// So gibt es beim Wechsel A → C → D weder Schwarzbild noch harten Schnitt.
    let private filmSlots = [| "wake-video"; "wake-video-b" |]

    /// So viele Sekunden vor seinem Einsatz lädt ein Film vor.
    let PreloadLead = 8.0

    /// Die drei Kamerafahrten reichen bis zum nächsten Schnitt bzw. bis Schwarz.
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
                        if unbox<bool> video?paused then video?play() |> ignore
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
            setText (el "wake-speaker") Speaker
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
            if i >= 0 then setText (el "wake-text") (captionAt i t)
            setHidden (el "wake-stamp") (t < StampAt || t >= ClearAt)
            syncVideo root t
