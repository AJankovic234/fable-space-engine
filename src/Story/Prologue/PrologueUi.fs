namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal PrologueUi =
    open PrologueSimulation

    // Film über der Engine. Der Aufrufer nennt Datei, Filmzeit und Deckkraft. Bei Deckkraft 0
    // wird der Film nur geladen und an der Filmzeit angehalten, damit er später ohne
    // Ladepause einsetzt. Fehlt eine Datei, bleibt die In-Engine-Szene sichtbar.
    [<Emit("""(() => {
        if (typeof window === "undefined") return;
        const video = document.getElementById("prologue-video");
        if (!video) return;
        const st = window.__space2601PrologVideo || (window.__space2601PrologVideo = { file: "", ready: false, shown: false, failed: {} });
        const file = $0, time = $1, show = $2;
        if (!file || st.failed[file]) {
            if (st.file) {
                st.file = "";
                st.ready = false;
                video.onerror = video.onloadeddata = null;
                video.pause();
            }
            st.shown = false;
            video.hidden = true;
            return;
        }
        if (st.file !== file) {
            st.file = file;
            st.ready = false;
            st.shown = false;
            video.hidden = true;
            video.onerror = () => { st.failed[file] = true; };
            video.onloadeddata = () => { if (st.file === file) st.ready = true; };
            video.muted = true;
            video.preload = "auto";
            video.src = "/assets/intro/prolog-" + file + ".mp4";
            return;
        }
        if (!st.ready) return;
        const at = Math.max(0, Math.min(time, video.duration - 0.04));
        if (show <= 0) {
            if (!video.paused) video.pause();
            if (!video.seeking && Math.abs(video.currentTime - at) > 0.05) video.currentTime = at;
            st.shown = false;
            video.hidden = true;
            return;
        }
        if (!video.seeking && Math.abs(video.currentTime - at) > 0.35) video.currentTime = at;
        if (video.paused && time < video.duration - 0.05) video.play().catch(() => { st.failed[file] = true; });
        // Erst zeigen, wenn das Bild an der gewünschten Stelle steht.
        if (!st.shown && (video.seeking || Math.abs(video.currentTime - at) > 0.35)) return;
        st.shown = true;
        video.hidden = false;
        video.style.opacity = show >= 1 ? "" : String(show);
    })()""")>]
    let private syncOptionalVideo (_file: string) (_time: float) (_show: float) : unit = jsNative

    [<Emit("""(typeof window !== "undefined" && !!window.__space2601PrologVideo && window.__space2601PrologVideo.shown)""")>]
    let private videoShown () : bool = jsNative

    /// Welcher Film zu welcher Filmzeit mit welcher Deckkraft über der Szene liegt.
    let filmCue (s: PrologueState) : struct (string * float * float) =
        match s.Phase with
        | EmergencyJump ->
            let reel = s.PhaseTime - jumpReelAt
            if reel >= 0.0 then struct ("02b-spurenvernichtung", reel, 1.0)
            elif reel >= -4.0 then struct ("02b-spurenvernichtung", 0.0, 0.0)
            else struct ("", 0.0, 0.0)
        | GuetselEject ->
            let t = s.PhaseTime
            if t < arrivalEnd then struct ("02b-spurenvernichtung", 8.0 + t, clamp 0.0 1.0 ((arrivalEnd - t) / 0.3))
            elif t < 5.0 then struct ("02c-stack-innen", 0.0, 0.0)
            elif t < 10.2 then struct ("02c-stack-innen", t - 5.0, clamp 0.0 1.0 (min ((t - 5.0) / 0.25) ((10.2 - t) / 0.25)))
            elif t < ejectReelAt then struct ("02b-spurenvernichtung", 11.0, 0.0)
            else struct ("02b-spurenvernichtung", 11.0 + t - ejectReelAt, clamp 0.0 1.0 ((t - ejectReelAt) / 0.25))
        | SalvagePickup ->
            let reel = s.PhaseTime - salvageReelAt
            if reel < -5.0 then struct ("", 0.0, 0.0)
            elif reel < 0.0 then struct ("03b-zange", 0.0, 0.0)
            else struct ("03b-zange", reel, clamp 0.0 1.0 ((16.8 - reel) / 0.8))
        | _ -> struct ("", 0.0, 0.0)

    let hideUi () =
        PrologueAudio.stop ()
        syncOptionalVideo "" 0.0 0.0
        let el = document.getElementById "prologue-overlay"
        if not (isNull el) then
            el.hidden <- true
            el?hudAlpha <- 1.0
        let canvas = document.getElementById "hud-canvas"
        if not (isNull canvas) then canvas?style?opacity <- ""

    let supportHint (s: PrologueState) =
        let pod = s.Support
        if pod.InFlight >= 0 then
            let range = Vec3.distance pod.Position s.Enemies.[pod.InFlight].Position
            sprintf "HAGEL · Torpedo im Anflug\n%.0f m bis zum Ziel" range
        elif s.TargetIdx < 0 || s.TargetIdx >= s.Enemies.Count then ""
        else
            let e = s.Enemies.[s.TargetIdx]
            if not e.Alive || not (armored e) then ""
            elif not s.Allies.[int AllyKind.AllyNiob].Alive then "GEPANZERT · Hagel ausgefallen"
            elif pod.Remaining = 0 then "GEPANZERT · Keine Torpedos"
            else
                let order =
                    if Vec3.distance s.Wraith.Position e.Position > lockRange then "Bis auf 1.200 m annähern"
                    elif not (onAxis s.Wraith e lockCone) then "Ziel ins Visier nehmen"
                    elif pod.LockTime >= lockDuration e then "J · Torpedo anfordern"
                    elif pod.LockTime <= 0.0 then "Sichtlinie blockiert"
                    else sprintf "Ziel halten · %.0f %%" (100.0 * pod.LockTime / lockDuration e)
                sprintf "HAGEL · Torpedos %d\n%s" pod.Remaining order

    let syncUi (s: PrologueState) (input: InputState) =
        let root = document.getElementById "prologue-overlay"
        if not (isNull root) then
            root.hidden <- s.Phase = Done
            let credits = s.Phase = SalvagePickup && s.PhaseTime >= titleAt
            root.classList.toggle ("credits", credits) |> ignore
            // Zwischensequenzen laufen im Bildformat der Filme; im Gefecht fahren die Balken aus.
            root.classList.toggle ("cine", s.Phase <> Battle || (s.FromFilm && s.PhaseTime < 0.35)) |> ignore
            // Nach der Eröffnung blendet die Fluganzeige ein, statt hart zu erscheinen.
            let hudAlpha = if s.Phase = Battle && s.FromFilm then smooth ((s.PhaseTime - 0.35) / (battleEaseIn - 0.35)) else 1.0
            if root?hudAlpha <> hudAlpha then
                root?hudAlpha <- hudAlpha
                let value = if hudAlpha >= 1.0 then "" else sprintf "%.3f" hudAlpha
                let canvas = document.getElementById "hud-canvas"
                if not (isNull canvas) then canvas?style?opacity <- value
                let flight = document.getElementById "prologue-battle-hud"
                if not (isNull flight) then flight?style?opacity <- value
            let tallyEl = document.getElementById "prologue-tally"
            if not (isNull tallyEl) then
                tallyEl.hidden <- not credits
                if credits then
                    let line = "NULL-SIGNATUR · " + tally s
                    if tallyEl.textContent <> line then tallyEl.textContent <- line
            let title = document.getElementById "prologue-title"
            title.hidden <- not credits
            if credits then
                let t = s.PhaseTime - titleAt
                let opacity = clamp 0.0 1.0 (min (t / 2.0) ((5.0 - t) / 1.2))
                title.setAttribute ("style", sprintf "opacity:%.3f" opacity)
            let phaseText =
                match s.Phase with
                | Opening ->
                    if s.PhaseTime < OpeningAmbush then "SEKTOR: [KEIN REGISTER] · AUFKLÄRUNG"
                    elif s.PhaseTime < OpeningLaunch then "AETHER-KONTAKTE · ANFLUG AUS DEM TOTEN WINKEL"
                    elif wraithReveal s < 1.0 then "WRAITH · TARNFELD FÄLLT"
                    else "WRAITH · ALARMSTART"
                | Battle ->
                    let mode = if input.HoldStick then "HALTEN" else "WISCHEN"
                    if input.PointerLocked then
                        sprintf "[U] %s   [,/.] %d %%   [F1] HILFE" mode (Input.mouseSensitivityPercent input)
                    else "Klick ins Bild für Maussteuerung   [F1] HILFE"
                | EmergencyJump -> "PROTOKOLL [SCHLEIER-0] · NOTFALL-EVAKUIERUNG"
                | GuetselEject -> "RANDSEKTOR · SPURENVERNICHTUNG"
                | SalvagePickup -> if s.TugClampEmitted then "KALTE ADER · KAPSEL GESICHERT" else "GÜTSEL AUSSENRAND · NOTBAKE AKTIV"
                | Done -> ""
            let statusEl = document.getElementById "prologue-status"
            if not (isNull statusEl) then statusEl.textContent <- phaseText

            let sigEl = document.getElementById "prologue-sig-pill"
            if not (isNull sigEl) then sigEl.hidden <- s.SigPingTimer <= 0.0

            let skipOpeningBtn = document.getElementById "prologue-skip-opening"
            if not (isNull skipOpeningBtn) then skipOpeningBtn.hidden <- s.Phase <> Opening

#if DEBUG
            let triggerJumpBtn = document.getElementById "prologue-trigger-jump"
            if not (isNull triggerJumpBtn) then triggerJumpBtn.hidden <- s.Phase <> Battle
#endif

            // Battle HUD
            let battleHud = document.getElementById "prologue-battle-hud"
            if not (isNull battleHud) then
                battleHud.hidden <- s.Phase <> Battle
                if s.Phase = Battle then
                    let w = s.Wraith
                    (document.getElementById "prologue-controls").hidden <- not s.ShowHelp
                    let weapon = document.getElementById "prologue-weapon"
                    if not (isNull weapon) then
                        let arc = w.Arc
                        let target = s.TargetIdx
                        let active = target >= 0 && target < s.Enemies.Count && s.Enemies.[target].Alive
                        let plating = active && armored s.Enemies.[target]
                        let status =
                            if active && s.Enemies.[target].IsCapital then
                                let e = s.Enemies.[target]
                                let shield = e.Systems.[int CapitalPart.Shield]
                                if shield.Repair > 0.0 then sprintf "Offen %.0f s · Torpedo %.0f" (ceil shield.Repair) (torpedoDamage e)
                                elif arc.Selected then "1 · Laser auf Systeme"
                                else "Oben Türme · unten Schild"
                            elif plating then "Gepanzert · Nur Torpedos"
                            elif not arc.Selected then
                                if active && ValueOption.isNone (laserLead (laserOrigin w) s.Enemies.[target]) then "Außer Reichweite · 675 m"
                                else "Reichweite · 675 m"
                            elif arc.Energy < ArcLance.cost then "Kondensator lädt"
                            elif not active then "Kein Ziel"
                            elif Vec3.distance w.Position s.Enemies.[s.TargetIdx].Position > ArcLance.range then "Zu weit · max. 380 m"
                            elif not (onAxis w s.Enemies.[target] arcCone) then "Ziel ins Visier"
                            elif w.FireCooldown > 0.0 then "Lädt"
                            elif not (clearLine s w.Position s.Enemies.[target].Position -1 target) then "Sicht blockiert"
                            else "Bereit"
                        (document.getElementById "prologue-slot").textContent <-
                            if arc.Selected then "KETTENBLITZ-LANZE" else "ZWILLINGSLASER"
                        (document.getElementById "prologue-arc-status").textContent <-
                            if arc.Selected && not plating then sprintf "%s · %d / 100" status (int arc.Energy) else status
                        let support = document.getElementById "prologue-support"
                        let notice = supportHint s
                        support.hidden <- (notice = "")
                        if support.textContent <> notice then support.textContent <- notice
                        weapon.classList.toggle ("low", arc.Selected && arc.Energy < ArcLance.cost) |> ignore
                        let meter = document.getElementById "prologue-arc-meter"
                        meter.hidden <- not arc.Selected && arc.Energy >= ArcLance.capacity
                        if not meter.hidden then
                            (document.getElementById "prologue-arc-bar").setAttribute ("style", sprintf "width:%.1f%%" (100.0 * arc.Energy / ArcLance.capacity))
                        let chain = document.getElementById "prologue-chain"
                        chain.hidden <- arc.SinceShot >= 1.0
                        if not chain.hidden then
                            chain.textContent <- "◆" + String.replicate (arc.Hits.Count - 1) " ─ ◆"

            // Protocol Overlay (Phase 3 & 4)
            let protoEl = document.getElementById "prologue-protocol"
            if not (isNull protoEl) then
                let showProto =
                    (s.Phase = EmergencyJump && s.PhaseTime < snapAt) ||
                    (s.Phase = GuetselEject && not s.WraithImploded)
                protoEl.hidden <- not showProto
                if showProto then
                    protoEl.classList.toggle ("glitch", s.GlitchTimer > 0.0) |> ignore
                    let linesEl = document.getElementById "prologue-protocol-lines"
                    if not (isNull linesEl) then
                        let message =
                            if s.Phase = EmergencyJump then
                                "<p>HÜLLENINTEGRITÄT 5 %</p>"
                                + "<p class='accent'>PROTOKOLL [SCHLEIER-0] AKTIV</p>"
                                + "<p>PILOTEN-STEUERUNG GESPERRT · AUTONOME EVAKUIERUNG</p>"
                                + sprintf "<p>EIGEN-SPRUNGFELD OHNE TOR-ANKER · LADUNG %.0f %%</p>" (100.0 * min 1.0 (s.PhaseTime / silentAt))
                                + "<p>ZIEL: RANDSEKTOR [NIEDRIGE REGISTERDICHTE]</p>"
                                + "<p class='tally'>GEFECHTSBILANZ · " + flightLog s + "</p>"
                            else
                                "<p>SPRUNG ABGESCHLOSSEN · AUSWURF-SEKTOR ERREICHT</p>"
                                + "<p class='accent'>KORTIKAL-STACK VERSIEGELT</p>"
                                + "<p>EINSATZ- &amp; FRAKTIONSDATEN: GESPERRT</p>"
                                + (if s.EjectEmitted then "<p>KAPSEL-AUSWURF · SPURENVERNICHTUNG</p>" else "<p>RETTUNGSKAPSEL WIRD VORBEREITET</p>")
                        if linesEl?lastReport <> message then
                            linesEl?lastReport <- message
                            linesEl.innerHTML <- message

            // Veil & Notbake-Punkt
            let veilEl = document.getElementById "prologue-veil"
            if not (isNull veilEl) then
                let col = if s.VeilColor = 1 then "24, 210, 240" else "2, 4, 8"
                // Der Film bringt seinen Phasenriss selbst mit; der Cyan-Schleier gilt nur der Engine.
                let alpha = if s.VeilColor = 1 && videoShown () then 0.0 else s.VeilAlpha
                veilEl.setAttribute ("style", sprintf "background:rgba(%s,%.3f)" col alpha)
            let beaconDot = document.getElementById "prologue-beacon-dot"
            if not (isNull beaconDot) then
                let showDot = (s.Phase = SalvagePickup && not s.TugClampEmitted) || (s.Phase = GuetselEject && s.WraithImploded)
                let pulseOn = showDot && beaconActive (if s.Phase = SalvagePickup then s.BeaconTimer else s.PhaseTime)
                beaconDot.hidden <- not pulseOn

            // Funk-Untertitel
            let radioEl = document.getElementById "prologue-radio"
            if not (isNull radioEl) then
                match s.ActiveRadio with
                | Some active ->
                    radioEl.hidden <- false
                    radioEl.setAttribute ("data-faction", string active.Cue.Faction)
                    let sp = document.getElementById "prologue-radio-speaker"
                    let ch = document.getElementById "prologue-radio-channel"
                    let tx = document.getElementById "prologue-radio-text"
                    if not (isNull sp) then sp.textContent <- active.Cue.Speaker
                    if not (isNull ch) then ch.textContent <- active.Cue.Channel
                    if not (isNull tx) then tx.textContent <- "»" + active.Cue.Text + "«"
                | None -> radioEl.hidden <- true

            // Film über der Szene
            let struct (film, filmTime, filmShow) = filmCue s
            syncOptionalVideo film filmTime filmShow
