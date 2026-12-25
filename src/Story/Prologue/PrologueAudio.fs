namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal PrologueAudio =
    open PrologueSimulation

    // WebAudio-Signale, Funk und Musik.

    [<Emit("""(() => {
        if (typeof window === "undefined") return null;
        if (window.__space2601PrologAudio) return window.__space2601PrologAudio;
        let ctx = null;
        let currentVoice = null;
        let voiceEndsAt = 0;
        let musicBus = null;
        let musicFilter = null;
        let musicActive = false;
        let wakeAmbGain = null;
        let wakeAmbSrc = null;
        let wakeAmbActive = false;
        let wakeScanIdx = 0;
        let dockReverb = null;
        const getDockReverb = (c) => {
            if (dockReverb) return dockReverb;
            const sr = c.sampleRate;
            const len = Math.max(1, Math.floor(sr * 0.55));
            const pre = Math.floor(sr * 0.014);
            const buf = c.createBuffer(2, len, sr);
            let seed = 260126;
            const rnd = () => { seed = (seed * 1103515245 + 12345) & 0x7fffffff; return (seed / 0x7fffffff) * 2 - 1; };
            for (let ch = 0; ch < 2; ch++) {
                const d = buf.getChannelData(ch);
                let lp = 0;
                for (let i = pre; i < len; i++) {
                    const t = (i - pre) / (len - pre);
                    const raw = rnd() * Math.pow(1 - t, 2.7);
                    lp = lp * 0.72 + raw * 0.28;
                    d[i] = lp;
                }
            }
            dockReverb = c.createConvolver();
            dockReverb.buffer = buf;
            return dockReverb;
        };
        const musicTracks = {
            calm: ["/assets/sfx/music_calm_lyria.mp3", "/assets/sfx/music_calm.wav"],
            combat: ["/assets/sfx/music_combat_lyria.mp3", "/assets/sfx/music_combat.wav"],
            aether: ["/assets/sfx/music_aether.wav"]
        };
        const musicBuffers = Object.create(null);
        const musicLoading = Object.create(null);
        const musicGains = Object.create(null);
        const musicSrcs = Object.create(null);
        // Vorladen und Wiedergabe teilen sich denselben Dekodierauftrag.
        const voices = new Map();
        let voiceRequest = 0, currentNoise = null, output = null, silent = false;
        // Die Voxtral-Aufnahmen kommen ungleich laut aus der Erzeugung: die verdichteten
        // FTA-Kampfzeilen um −14 dBFS, Bordsystem, AETHER und Gütsel-Funk um −23 dBFS.
        // Beim Dekodieren wird jede Zeile auf dieselbe Sprechlautheit gebracht.
        const voiceGain = new WeakMap();
        const speechGain = buf => {
            const data = buf.getChannelData(0), win = Math.max(1, Math.round(buf.sampleRate * 0.05));
            const floor = 0.0056 * 0.0056; // −45 dBFS: Atempausen zählen nicht mit
            let sum = 0, count = 0;
            for (let o = 0; o + win <= data.length; o += win) {
                let e = 0;
                for (let i = o; i < o + win; i++) e += data[i] * data[i];
                e /= win;
                if (e > floor) { sum += e; count++; }
            }
            // Ziel ≈ −16 dBFS über die gesprochenen Stellen.
            return count ? Math.max(0.5, Math.min(3.2, 0.16 / Math.sqrt(sum / count))) : 1;
        };
        // Weiche Spitzenbegrenzung hinter der Anhebung: bis 0,8 linear, darüber sanft gegen 1.
        // Der Eingang wird halbiert angeliefert, damit die Kurve Spitzen bis 2,0 abdeckt.
        const peakCurve = (() => {
            const n = 2048, curve = new Float32Array(n);
            for (let i = 0; i < n; i++) {
                const x = ((i * 2) / (n - 1) - 1) * 2, a = Math.abs(x);
                curve[i] = Math.sign(x) * (a <= 0.8 ? a : 0.8 + 0.2 * Math.tanh((a - 0.8) / 0.2));
            }
            return curve;
        })();
        const loadVoice = (id) => {
            if (voices.has(id)) return voices.get(id);
            const c = ensure();
            if (!c) return Promise.resolve(null);
            const task = fetch("/assets/sfx/" + id + ".mp3")
                .then(r => { if (!r.ok) throw Error("voice " + id); return r.arrayBuffer(); })
                .then(data => c.decodeAudioData(data))
                .then(buf => { voiceGain.set(buf, speechGain(buf)); return buf; })
                .catch(() => null);
            voices.set(id, task);
            return task;
        };
        const releaseVoice = () => {
            for (const source of [currentVoice, currentNoise]) {
                if (source) try { source.stop(); } catch {}
            }
            currentVoice = currentNoise = null;
            voiceEndsAt = 0;
        };
        const getVol = (ch) => {
            try {
                const raw = JSON.parse(localStorage.getItem("space2601.audio") || "{}");
                const m = Number.isFinite(raw.master) ? Math.max(0, Math.min(1, raw.master)) : 1;
                const c = Number.isFinite(raw[ch]) ? Math.max(0, Math.min(1, raw[ch])) : 1;
                return m * c;
            } catch { return 1; }
        };
        const ensure = () => {
            if (!ctx) {
                const C = window.AudioContext || window.webkitAudioContext;
                if (!C) return null;
                ctx = new C();
                output = ctx.createGain();
                output.gain.value = silent ? 0 : 1;
                output.connect(ctx.destination);
            }
            if (ctx.state === "suspended") ctx.resume().catch(() => {});
            return ctx;
        };
        const tone = (freq, dur, type, gainVal, delay = 0, slideTo = null) => {
            const c = ensure(); if (!c) return;
            const t0 = c.currentTime + delay;
            const osc = c.createOscillator();
            const g = c.createGain();
            osc.type = type;
            osc.frequency.setValueAtTime(freq, t0);
            if (slideTo !== null) osc.frequency.exponentialRampToValueAtTime(Math.max(20, slideTo), t0 + dur);
            g.gain.setValueAtTime(0.0001, t0);
            g.gain.linearRampToValueAtTime(gainVal, t0 + 0.012);
            g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
            osc.connect(g); g.connect(output);
            osc.start(t0); osc.stop(t0 + dur + 0.02);
        };
        const sfxFiles = {
            burstPing: "/assets/sfx/prolog_sfx_burst_ping.mp3",
            phaseCharge: "/assets/sfx/prolog_sfx_phase_charge.mp3",
            phaseSnap: "/assets/sfx/prolog_sfx_phase_snap.mp3",
            stackGlitch: "/assets/sfx/prolog_sfx_stack_glitch.mp3",
            stackMemory: "/assets/sfx/prolog_sfx_seal.mp3",
            flyby: "/assets/sfx/prolog_sfx_flyby.mp3",
            canopy: "/assets/sfx/prolog_sfx_canopy.mp3",
            winch: "/assets/sfx/prolog_sfx_winch.mp3",
            capsuleEject: "/assets/sfx/prolog_sfx_capsule_eject.mp3",
            wraithImplode: "/assets/sfx/prolog_sfx_wraith_implode.mp3",
            beaconPulse: "/assets/sfx/prolog_sfx_beacon_pulse.mp3",
            tugClamp: "/assets/sfx/prolog_sfx_tug_clamp.mp3",
            arcLance: "/assets/sfx/prolog_sfx_arc_lance.mp3",
            wakeHatch: "/assets/sfx/kestrel_sfx_hatch.mp3",
            wakeScan: "/assets/sfx/kestrel_sfx_scan_line.mp3",
            wakeStamp: "/assets/sfx/kestrel_sfx_stamp.mp3",
            wakeLocker: "/assets/sfx/kestrel_sfx_locker.mp3",
            wakeLouvre: "/assets/sfx/kestrel_sfx_klappe.mp3",
            wakeKnock: "/assets/sfx/kestrel_sfx_klopfen.mp3",
            wakeChain: "/assets/sfx/kestrel_sfx_kette.mp3",
            wakeAir: "/assets/sfx/kestrel_sfx_luft.mp3",
            wakeYard: "/assets/sfx/kestrel_sfx_yard.mp3",
            wakeDockAmb: "/assets/sfx/kestrel_amb_dock2.mp3",
            radioSquelch: "/assets/sfx/radio_squelch.ogg"
        };
        const sfxBuffers = Object.create(null);
        const sfxLoading = Object.create(null);
        const loadSfx = (key) => {
            if (sfxBuffers[key] || sfxLoading[key]) return;
            const c = ensure(); if (!c) return;
            sfxLoading[key] = true;
            fetch(sfxFiles[key])
                .then(r => r.ok ? r.arrayBuffer() : Promise.reject())
                .then(buf => c.decodeAudioData(buf))
                .then(dec => { sfxBuffers[key] = dec; })
                .catch(() => { sfxBuffers[key] = null; });
        };
        const ensureMusicNodes = (c) => {
            if (!musicBus) {
                musicBus = c.createGain();
                musicBus.gain.value = 0.0;
                musicFilter = c.createBiquadFilter();
                musicFilter.type = "lowpass";
                musicFilter.frequency.value = 18000;
                musicFilter.Q.value = 0.6;
                musicFilter.connect(musicBus);
                musicBus.connect(output);
                for (const key of Object.keys(musicTracks)) {
                    const g = c.createGain();
                    g.gain.value = 0.0;
                    g.connect(musicFilter);
                    musicGains[key] = g;
                }
            }
        };
        const startMusicTrack = (key) => {
            if (!ctx || !musicBuffers[key] || musicSrcs[key] || !musicActive) return;
            ensureMusicNodes(ctx);
            const src = ctx.createBufferSource();
            src.buffer = musicBuffers[key];
            src.loop = true;
            src.connect(musicGains[key]);
            src.start();
            musicSrcs[key] = src;
        };
        const loadMusicTrack = (key) => {
            if (musicBuffers[key] !== undefined || musicLoading[key]) return;
            const c = ensure(); if (!c) return;
            musicLoading[key] = true;
            const urls = musicTracks[key] || [];
            const tryIdx = (i) => {
                if (i >= urls.length) { musicBuffers[key] = null; return; }
                fetch(urls[i])
                    .then(r => r.ok ? r.arrayBuffer() : Promise.reject())
                    .then(ab => c.decodeAudioData(ab))
                    .then(buf => {
                        musicBuffers[key] = buf;
                        if (musicActive) startMusicTrack(key);
                    })
                    .catch(() => tryIdx(i + 1));
            };
            tryIdx(0);
        };
        const preloadAllSfx = () => { Object.keys(sfxFiles).forEach(loadSfx); };
        const oneShots = new Set();
        const playBuf = (key, gainVal) => {
            const c = ensure(); if (!c) return false;
            preloadAllSfx();
            const buf = sfxBuffers[key];
            if (!buf) return false;
            const src = c.createBufferSource();
            src.buffer = buf;
            const g = c.createGain();
            g.gain.value = gainVal;
            src.connect(g); g.connect(output);
            oneShots.add(src);
            src.onended = () => oneShots.delete(src);
            src.start();
            return true;
        };
        const makeWarmCurve = () => {
            const n = 256, curve = new Float32Array(n);
            for (let i = 0; i < n; i++) {
                const x = (i * 2) / n - 1;
                curve[i] = Math.tanh(x * 1.55) / Math.tanh(1.55);
            }
            return curve;
        };
        const warmCurve = makeWarmCurve();
        const playStaticBed = (c, dur, gainVal, pan) => {
            const len = Math.max(1, Math.floor(c.sampleRate * Math.min(18.0, dur + 0.08)));
            const nb = c.createBuffer(1, len, c.sampleRate);
            const ch = nb.getChannelData(0);
            for (let i = 0; i < len; i++) ch[i] = Math.random() * 2 - 1;
            const src = c.createBufferSource(); src.buffer = nb;
            const bp = c.createBiquadFilter(); bp.type = "bandpass"; bp.frequency.value = 1650; bp.Q.value = 0.85;
            const g = c.createGain();
            const t0 = c.currentTime;
            g.gain.setValueAtTime(0.0001, t0);
            g.gain.linearRampToValueAtTime(gainVal, t0 + 0.03);
            g.gain.setValueAtTime(gainVal, t0 + Math.max(0.04, dur - 0.05));
            // 45 ms analog squelch tail
            g.gain.linearRampToValueAtTime(gainVal * 2.2, t0 + Math.max(0.05, dur - 0.015));
            g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur + 0.045);
            const p = c.createStereoPanner(); p.pan.value = pan;
            src.connect(bp); bp.connect(g); g.connect(p); p.connect(output);
            currentNoise = src;
            src.start(t0); src.stop(t0 + dur + 0.06);
        };
        const api = {
            preload() { preloadAllSfx(); },
            warm(id) { loadVoice(id); },
            flyby() { playBuf("flyby", getVol("sfx") * 0.75); },
            canopy() { playBuf("canopy", getVol("sfx") * 0.46); },
            winch() { playBuf("winch", getVol("sfx") * 0.58); },
            silence(value) {
                if (silent === value) return;
                silent = value;
                if (output) output.gain.setTargetAtTime(silent ? 0 : 1, ctx.currentTime, 0.004);
            },
            arcDischarge(targets) {
                const v = getVol("sfx");
                if (v <= 0.001) return;
                const c = ensure();
                preloadAllSfx();
                const buf = sfxBuffers.arcLance;
                if (c && buf) {
                    const hit = (when, rate, gainVal) => {
                        const src = c.createBufferSource();
                        src.buffer = buf;
                        src.playbackRate.value = rate;
                        const g = c.createGain();
                        g.gain.value = gainVal;
                        src.connect(g); g.connect(output);
                        src.start(when);
                    };
                    hit(c.currentTime, 1.0, v * 0.48);
                    for (let i = 1; i < targets; i++)
                        hit(c.currentTime + i * 0.055, 1.18 + 0.14 * i, v * (0.24 / i));
                    return;
                }
                const fv = v * 0.13;
                tone(1900, 0.10, "sawtooth", fv * 0.48, 0, 95);
                tone(210, 0.22, "triangle", fv, 0, 45);
                for (let i = 1; i < targets; i++)
                    tone(2150 + 300 * i, 0.06, "square", fv * 0.18, i * 0.035, 320);
            },
            dataSignal(hostile) {
                const v = getVol("sfx") * 0.045;
                if (v <= 0.001) return;
                tone(hostile ? 820 : 640, 0.055, "sine", v);
                tone(hostile ? 570 : 960, 0.08, "sine", v, 0.065);
            },
            jumpContact() {
                const v = getVol("sfx");
                tone(52, 0.72, "sine", v * 0.22, 0, 130);
                tone(460, 0.32, "triangle", v * 0.06, 0.12, 72);
            },
            burstPing() {
                const v = getVol("sfx") * 0.55;
                if (v <= 0.001) return;
                if (playBuf("burstPing", v)) return;
                tone(1760, 0.11, "sine", v * 0.25, 0, 2420);
                tone(2640, 0.09, "triangle", v * 0.12, 0.04, 1980);
            },
            phaseCharge() {
                const v = getVol("sfx") * 0.65;
                if (v <= 0.001) return;
                if (playBuf("phaseCharge", v)) return;
                tone(68, 2.2, "sawtooth", v * 0.2, 0, 420);
                tone(136, 2.4, "sine", v * 0.28, 0, 740);
            },
            phaseSnap() {
                const v = getVol("sfx") * 0.72;
                if (v <= 0.001) return;
                if (playBuf("phaseSnap", v)) return;
                tone(920, 0.45, "sawtooth", v * 0.3, 0, 42);
                tone(180, 0.6, "sine", v * 0.28, 0.05, 32);
            },
            stackGlitch() {
                const v = getVol("sfx") * 0.52;
                if (v <= 0.001) return;
                if (playBuf("stackGlitch", v)) return;
                for (let i = 0; i < 4; i++) tone(380 + i * 210, 0.06, "square", v * 0.16, i * 0.08, 180);
            },
            stackMemory() {
                playBuf("stackMemory", getVol("sfx") * 0.36);
            },
            wakeHatch() {
                wakeScanIdx = 0;
                const v = getVol("sfx") * 0.70;
                if (v <= 0.001) return;
                if (playBuf("wakeHatch", v)) return;
                if (playBuf("tugClamp", v)) return;
                tone(110, 0.22, "square", v * 0.24, 0, 42);
            },
            wakeScan() {
                const v = getVol("sfx") * 0.45;
                if (v <= 0.001) return;
                const c = ensure();
                preloadAllSfx();
                const buf = sfxBuffers.wakeScan;
                if (c && buf) {
                    const rates = [0.96, 1.0, 1.04];
                    const src = c.createBufferSource();
                    src.buffer = buf;
                    src.playbackRate.value = rates[wakeScanIdx++ % rates.length];
                    const g = c.createGain();
                    g.gain.value = v;
                    src.connect(g); g.connect(output);
                    src.start();
                    return;
                }
                tone(780, 0.06, "square", v * 0.08, 0, 620);
                tone(920, 0.09, "sine", v * 0.10, 0.08, 880);
            },
            wakeStamp() {
                const v = getVol("sfx") * 0.65;
                if (v <= 0.001) return;
                if (playBuf("wakeStamp", v)) return;
                tone(160, 0.08, "square", v * 0.20, 0, 48);
                tone(90, 0.14, "triangle", v * 0.26, 0.04, 34);
            },
            wakeLocker() {
                const v = getVol("sfx") * 0.42;
                if (v <= 0.001) return;
                playBuf("wakeLocker", v);
            },
            wakeLouvre() {
                const v = getVol("sfx") * 0.55;
                if (v <= 0.001) return;
                playBuf("wakeLouvre", v);
            },
            wakeKnock() {
                const v = getVol("sfx") * 0.35;
                if (v <= 0.001) return;
                playBuf("wakeKnock", v);
            },
            wakeChain() {
                const v = getVol("sfx") * 0.40;
                if (v <= 0.001) return;
                playBuf("wakeChain", v);
            },
            wakeAir() {
                const v = getVol("sfx") * 0.50;
                if (v <= 0.001) return;
                playBuf("wakeAir", v);
            },
            wakeYard() {
                const v = getVol("sfx") * 0.42;
                if (v <= 0.001) return;
                playBuf("wakeYard", v);
            },
            updateWakeAmb(level, muted) {
                const want = !muted && level > 0.001;
                if (!ctx && !want) return;
                const c = want ? ensure() : ctx;
                if (!c) return;
                wakeAmbActive = want || level > 0.001;
                if (!wakeAmbGain) {
                    wakeAmbGain = c.createGain();
                    wakeAmbGain.gain.value = 0.0;
                    wakeAmbGain.connect(output);
                }
                const target = muted ? 0.0 : getVol("ambience") * 0.65 * Math.max(0, Math.min(1, level));
                wakeAmbGain.gain.setTargetAtTime(target, c.currentTime, 0.25);
                if (target > 0.001) {
                    const buf = sfxBuffers.wakeDockAmb;
                    if (buf && !wakeAmbSrc) {
                        const src = c.createBufferSource();
                        src.buffer = buf;
                        src.loop = true;
                        src.connect(wakeAmbGain);
                        src.start();
                        wakeAmbSrc = src;
                    } else if (buf === undefined) {
                        loadSfx("wakeDockAmb");
                    }
                }
            },
            stopWakeAmb() {
                wakeAmbActive = false;
                wakeScanIdx = 0;
                if (wakeAmbGain && ctx) {
                    try { wakeAmbGain.gain.setTargetAtTime(0.0, ctx.currentTime, 0.08); } catch {}
                }
                if (wakeAmbSrc) {
                    try { wakeAmbSrc.stop(); } catch {}
                    try { wakeAmbSrc.disconnect(); } catch {}
                    wakeAmbSrc = null;
                }
            },
            capsuleEject() {
                const v = getVol("sfx") * 0.65;
                if (v <= 0.001) return;
                if (playBuf("capsuleEject", v)) return;
                tone(145, 0.28, "triangle", v * 0.32, 0, 38);
            },
            wraithImplode() {
                const v = getVol("sfx") * 0.72;
                if (v <= 0.001) return;
                if (playBuf("wraithImplode", v)) return;
                tone(620, 0.95, "sine", v * 0.28, 0, 48);
                tone(120, 1.15, "triangle", v * 0.32, 0.08, 28);
            },
            beaconPulse() {
                const v = getVol("sfx") * 0.42;
                if (v <= 0.001) return;
                if (playBuf("beaconPulse", v)) return;
                tone(1040, 0.11, "sine", v * 0.24, 0.0);
                tone(1040, 0.11, "sine", v * 0.24, 0.34);
            },
            tugClamp() {
                const v = getVol("sfx") * 0.70;
                if (v <= 0.001) return;
                if (playBuf("tugClamp", v)) return;
                tone(110, 0.22, "square", v * 0.24, 0, 42);
                tone(68, 0.36, "triangle", v * 0.32, 0.02, 30);
            },
            tryVoice(clipId, pan, clean, faction, wakeMuffle = false) {
                const request = ++voiceRequest;
                const v = getVol("radio");
                const c = ensure();
                if (!c || v <= 0.01) return;
                loadVoice(clipId).then(dec => {
                    if (!dec || request !== voiceRequest) return;
                    releaseVoice();
                    const src = c.createBufferSource();
                    src.buffer = dec;
                    const p = c.createStereoPanner();
                    p.pan.value = Math.max(-1, Math.min(1, pan || 0));
                    const g = c.createGain();
                    g.gain.value = v;
                    const level = c.createGain();
                    level.gain.value = (voiceGain.get(dec) || 1) * 0.5;
                    const limit = c.createWaveShaper(); limit.curve = peakCurve; limit.oversample = "2x";
                    src.connect(level); level.connect(limit);
                    if (faction === 5) {
                        // Only the private Wraith net passes through the scrambler.
                        // Retain a dry core for consonants, add a detuned sideband and tiny dropouts.
                        const band = c.createBiquadFilter();
                        band.type = "highpass"; band.frequency.value = 345;
                        const lp = c.createBiquadFilter();
                        lp.type = "lowpass"; lp.frequency.value = 3150;
                        const drive = c.createWaveShaper(); drive.curve = warmCurve;
                        const carrier = c.createOscillator(), depth = c.createGain(), ring = c.createGain();
                        carrier.type = "sine"; carrier.frequency.value = pan < 0 ? 77 : (pan > 0 ? 93 : 64);
                        depth.gain.value = 0.53; ring.gain.value = 0.79;
                        carrier.connect(depth); depth.connect(ring.gain);
                        limit.connect(band); band.connect(lp); lp.connect(drive); drive.connect(ring);
                        const echo = c.createDelay(0.1); echo.delayTime.value = 0.019;
                        const wet = c.createGain(); wet.gain.value = 0.17;
                        ring.connect(echo); echo.connect(wet); wet.connect(g);
                        ring.connect(g); g.connect(p); p.connect(output);
                        const now = c.currentTime;
                        for (let t = 0.32; t < dec.duration; t += 0.57) {
                            g.gain.setValueAtTime(v, now + t);
                            g.gain.linearRampToValueAtTime(v * 0.2, now + t + 0.006);
                            g.gain.linearRampToValueAtTime(v, now + t + 0.029);
                        }
                        carrier.start(now); carrier.stop(now + dec.duration + 0.03);
                        playStaticBed(c, dec.duration, v * 0.013, p.pan.value);
                    } else if (clean) {
                        const hp = c.createBiquadFilter(); hp.type = "highpass"; hp.frequency.value = faction === 4 ? 90 : (faction === 0 ? 120 : 165);
                        limit.connect(hp);
                        if (faction === 4) {
                            // Dock-2 vor Ort: optionales "Ohren gehen auf"-Tiefpass-Aufziehen + dezente Hallen-Reflexion.
                            let voiceOut = hp;
                            if (wakeMuffle) {
                                const wakeLp = c.createBiquadFilter();
                                wakeLp.type = "lowpass";
                                wakeLp.Q.value = 0.7;
                                wakeLp.frequency.setValueAtTime(2600, c.currentTime);
                                wakeLp.frequency.exponentialRampToValueAtTime(18000, c.currentTime + 0.85);
                                hp.connect(wakeLp);
                                voiceOut = wakeLp;
                            }
                            voiceOut.connect(g); g.connect(p); p.connect(output);
                            const wet = c.createGain();
                            wet.gain.value = 0.09;
                            g.connect(wet);
                            wet.connect(getDockReverb(c));
                            getDockReverb(c).connect(output);
                        } else {
                            hp.connect(g); g.connect(p); p.connect(output);
                        }
                        if (faction === 2) {
                            // Subtle sterile digital carrier blip for AETHER channels
                            const blip = c.createOscillator();
                            const bg = c.createGain();
                            blip.type = "sine";
                            blip.frequency.setValueAtTime(1680, c.currentTime);
                            blip.frequency.exponentialRampToValueAtTime(1120, c.currentTime + 0.055);
                            bg.gain.setValueAtTime(0.0001, c.currentTime);
                            bg.gain.linearRampToValueAtTime(v * 0.075, c.currentTime + 0.005);
                            bg.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + 0.065);
                            blip.connect(bg); bg.connect(p);
                            blip.start(c.currentTime); blip.stop(c.currentTime + 0.075);
                        }
                    } else {
                        const hp = c.createBiquadFilter(); hp.type = "highpass"; hp.frequency.value = faction === 3 ? 175 : 270;
                        const lp = c.createBiquadFilter(); lp.type = "lowpass"; lp.frequency.value = faction === 3 ? 5100 : 3900;
                        const sh = c.createWaveShaper(); sh.curve = warmCurve;
                        limit.connect(hp); hp.connect(lp); lp.connect(sh); sh.connect(g); g.connect(p); p.connect(output);
                        playStaticBed(c, dec.duration, v * (faction === 1 ? 0.024 : 0.010), p.pan.value);
                        // Authentic VHF PTT click-in and squelch-out tail for FTA & Gütsel analog radio
                        const sq = sfxBuffers.radioSquelch;
                        if (sq) {
                            const playSq = (when, durCap, rate, gainMul) => {
                                const ss = c.createBufferSource();
                                ss.buffer = sq;
                                ss.playbackRate.value = rate;
                                const sg = c.createGain();
                                sg.gain.value = v * gainMul;
                                ss.connect(sg); sg.connect(p);
                                ss.start(when, 0, Math.min(sq.duration, durCap));
                            };
                            playSq(c.currentTime, 0.075, 1.15, 0.22);
                            playSq(c.currentTime + Math.max(0.06, dec.duration - 0.03), 0.14, 0.94, 0.26);
                        }
                    }
                    src.onended = () => {
                        if (currentVoice === src) {
                            currentVoice = null;
                            voiceEndsAt = 0;
                        }
                    };
                    src.start();
                    currentVoice = src;
                    voiceEndsAt = c.currentTime + dec.duration + 0.15;
                });
            },
            stopVoice() {
                ++voiceRequest;
                releaseVoice();
                voices.clear();
            },
            updateMusic(calm, combat, aether, combatRate, filterHz, muted) {
                const wantAny = !muted && (calm > 0.001 || combat > 0.001 || aether > 0.001);
                if (!ctx && !wantAny) return;
                const c = wantAny ? ensure() : ctx;
                if (!c) return;
                musicActive = true;
                ensureMusicNodes(c);
                const t = c.currentTime;
                const ducked = t < voiceEndsAt;
                const amb = muted ? 0.0 : getVol("ambience");
                const busTarget = amb * (ducked ? 0.46 : 1.0);
                musicBus.gain.setTargetAtTime(busTarget, t, ducked ? 0.12 : 0.45);
                musicFilter.frequency.setTargetAtTime(Math.max(250, Math.min(20000, filterHz || 18000)), t, 0.25);

                const allZero = calm <= 0.001 && combat <= 0.001 && aether <= 0.001;
                const targets = { calm: muted ? 0.0 : calm, combat: muted ? 0.0 : combat, aether: muted ? 0.0 : aether };
                for (const key of Object.keys(targets)) {
                    const g = targets[key];
                    if (g > 0.001) {
                        if (musicBuffers[key] === undefined) loadMusicTrack(key);
                        else if (musicBuffers[key] && !musicSrcs[key]) startMusicTrack(key);
                    }
                    const tc = allZero ? 0.18 : (key === "calm" ? 1.2 : 0.65);
                    musicGains[key].gain.setTargetAtTime(g, t, tc);
                }
                if (musicSrcs.combat) {
                    musicSrcs.combat.playbackRate.setTargetAtTime(Math.max(0.85, Math.min(1.25, combatRate || 1.0)), t, 0.5);
                }
            },
            stopMusic() {
                musicActive = false;
                for (const src of oneShots) src.stop();
                oneShots.clear();
                if (ctx && musicBus) {
                    try { musicBus.gain.setTargetAtTime(0.0, ctx.currentTime, 0.12); } catch {}
                }
                for (const key of Object.keys(musicSrcs)) {
                    const src = musicSrcs[key];
                    if (src) {
                        try { src.stop(); } catch {}
                        try { src.disconnect(); } catch {}
                        delete musicSrcs[key];
                    }
                }
                for (const key of Object.keys(musicGains)) {
                    try { if (ctx) musicGains[key].gain.setValueAtTime(0.0, ctx.currentTime); } catch {}
                }
            }
        };
        window.__space2601PrologAudio = api;
        return api;
    })()""")>]
    let private createApi () : obj = jsNative

    let prologAudio () = createApi ()

    let playAudioCues (s: PrologueState) (sound: SoundEngine) =
        let api = prologAudio ()
        if not (isNull api) then
            api?silence(sound.Muted || jumpSilence s)
            api?preload()
            let warm id = if not (awaitingVoice id) then api?warm(id)
            if s.Phase = Opening && not sound.Muted then
                warm "prolog_shadow_two"
                warm "prolog_fta_bollwerk_kontakt"
                warm "prolog_fta_kranich_mayday"
                warm "prolog_shadow_three"
                warm "prolog_shadow_order"
                warm "prolog_00_banshee_online"
                warm "prolog_00b_banshee_support"
                warm "prolog_00c_claire_contact"
                warm "prolog_01_wraith_init"
            for cue in s.AudioCues do
                match cue with
                | JumpContact -> if not sound.Muted then api?jumpContact()
                | DataSignal hostile -> if not sound.Muted then api?dataSignal(hostile)
                | BurstPing -> if not sound.Muted then api?burstPing()
                | Flyby -> if not sound.Muted then api?flyby()
                | CanopyHit -> if not sound.Muted then api?canopy()
                | Winch -> if not sound.Muted then api?winch()
                | WraithLaser pos -> Sound.laserAt sound true pos false 1 2 -1
                | ArcDischarge targets -> if not sound.Muted then api?arcDischarge(targets)
                | FtaIntercept pos -> Sound.laserAt sound false pos false 0 0 1
                | HullScrape pos -> Sound.hitAt sound false true pos
                | NiobLaunch -> Sound.torpedoLaunch sound
                | NiobImpact -> Sound.torpedoImpact sound
                | AllyLaser pos -> Sound.laserAt sound false pos false 0 0 1
                | EnemyLaser pos -> Sound.laserAt sound false pos false 0 0 2
                | ShieldHit(pos, isP) -> Sound.hitAt sound true isP pos
                | HullHit(pos, isP) -> Sound.hitAt sound false isP pos
                | ShieldBreak -> Sound.shieldBreak sound
                | EnemyExplode(pos, large) -> Sound.explosionAt sound (if large then 2.2 else 1.0) pos
                | CapitalExplode pos -> Sound.capitalExplosionAt sound pos
                | PhaseJumpCharge -> if not sound.Muted then api?phaseCharge()
                | PhaseJumpSnap -> if not sound.Muted then api?phaseSnap()
                | StackGlitch -> if not sound.Muted then api?stackGlitch()
                | StackMemory -> if not sound.Muted then api?stackMemory()
                | CapsuleEject -> if not sound.Muted then api?capsuleEject()
                | WraithImplode -> if not sound.Muted then api?wraithImplode()
                | BeaconDoublePulse -> if not sound.Muted then api?beaconPulse()
                | TugClamp -> if not sound.Muted then api?tugClamp()
                | RadioCue line ->
                    if not sound.Muted then
                        if not (awaitingVoice line.Id) then api?tryVoice(line.Id, line.Pan, line.Clean, line.Faction)
                        // Staffelrufe haben keine Nachfolgezeile. Sie liegen ab dem ersten Funkspruch bereit.
                        match Array.tryFindIndex (fun (def: RadioCueDef) -> def.Id = line.Id) scriptLines with
                        | Some i when i + 1 < scriptLines.Length -> warm scriptLines.[i+1].Id
                        | _ -> ()
                        if s.Phase = Battle && not s.EscalationStarted then
                            for call in PrologueWing.squadLines do warm call.Id
                        if s.RadioQueue.Count > 0 then warm s.RadioQueue.[0].Id
                        if s.Phase = Battle then warm "prolog_20_wraith_schleier"
            let mix = musicMix s
            api?updateMusic(mix.Calm, mix.Combat, mix.Aether, mix.CombatRate, mix.FilterHz, sound.Muted)
        s.AudioCues.Clear()


    let stop () =
        let api = prologAudio ()
        if not (isNull api) then
            api?silence(true)
            api?stopVoice()
            api?stopMusic()
