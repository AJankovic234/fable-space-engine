#!/usr/bin/env python3
"""Mastering der Prolog-Effektgeräusche.

Liest die Rohdateien aus assets-src/sfx/prologue/ (so wie ElevenLabs sie liefert)
und schreibt spielfertige Dateien nach public/assets/sfx/.

Pro Datei:
  * Hochpass 25 Hz gegen Gleichanteil und unhörbares Rumpeln, das nur Headroom frisst
  * Stille am Anfang abschneiden (Schwelle -50 dBFS, 4 ms Vorlauf), damit der Klang
    genau auf dem Spielereignis sitzt; 3 ms Einblendung gegen Knackser
  * Stille am Ende abschneiden (Schwelle -60 dBFS, 20 ms Nachlauf) und ausblenden
  * Lautheit auf den Zielwert der Rolle (LUFS, EBU R128), True Peak höchstens -1 dBTP
  * fast identische Kanäle werden mono gespeichert
  * MP3 48 kHz (Rate des AudioContext), LAME VBR q4 (etwa 165 kbit/s), ohne Metadaten

Die Zielwerte enthalten den Mix: Prologue.fs spielt jede Datei mit einem festen
Faktor ab (getVol("sfx") * k). Endpegel = Ziel + 20*log10(k). Gemeinsamer Bezug ist
die Funkstimme, die der Code auf etwa -22 dBFS bringt. Wer einen Faktor im Code
ändert, prüft hier den Zielwert.

Aufruf:  py tools/master-prologue-sfx.py            (alle)
         py tools/master-prologue-sfx.py beacon     (nur Dateien, die den Text enthalten)
         py tools/master-prologue-sfx.py --check    (nur messen, nichts schreiben)
Benötigt numpy und ffmpeg (PATH oder das Paket imageio-ffmpeg).
"""
from __future__ import annotations

import argparse
import re
import shutil
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
RAW_DIR = ROOT / "assets-src" / "sfx" / "prologue"
OUT_DIR = ROOT / "public" / "assets" / "sfx"
SR = 48000
TRUE_PEAK_MAX = -1.0

# Datei -> (Ziel-LUFS, Faktor im Code, Ausblendung in ms, Rolle)
SPEC: dict[str, tuple[float, float, int, str]] = {
    "prolog_sfx_burst_ping.mp3":     (-17.0, 0.55, 40, "verschlüsselter Ping beim ersten Kontakt"),
    "prolog_sfx_phase_charge.mp3":   (-15.0, 0.65, 15, "Aufladen vor der Stille; endet hart, daher kurze Blende"),
    "prolog_sfx_phase_snap.mp3":     (-14.0, 0.72, 60, "lautester Moment des Prologs"),
    "prolog_sfx_stack_glitch.mp3":   (-16.0, 0.52, 40, "Stack-Störung nach dem Sprung"),
    "prolog_sfx_capsule_eject.mp3":  (-16.0, 0.65, 50, "Kapselausstoß"),
    "prolog_sfx_wraith_implode.mp3": (-15.0, 0.72, 80, "Implosion der Wraith"),
    "prolog_sfx_beacon_pulse.mp3":   (-20.0, 0.42, 30, "wiederholt sich alle 1,8 s unter dem Funk, bleibt darunter"),
    "prolog_sfx_tug_clamp.mp3":      (-16.0, 0.70, 60, "Greifer des Schürfers"),
    "prolog_sfx_arc_lance.mp3":      (-15.0, 0.48, 40, "Kettenblitz, feuert alle 0,85 s, Folgetreffer leiser"),
    "kestrel_sfx_hatch.mp3":         (-16.0, 0.70, 60, "Lukenschlag an Dock zwei"),
    "kestrel_amb_dock2.mp3":         (-28.0, 0.65, 0,  "Dock-zwei-Raumatmo, nahtlose Schleife"),
    "kestrel_sfx_scan_line.mp3":     (-19.0, 0.45, 25, "Analoger Stationsscanner je Zeile"),
    "kestrel_sfx_stamp.mp3":         (-16.0, 0.65, 35, "Mechanischer Transponder-Verschluss Kestrel-04"),
    "prolog_sfx_stack_memory.mp3":   (-18.5, 0.45, 40, "Erinnerungsfetzen unter WRAITH-Stimme, < 1,5 kHz"),
    "kestrel_sfx_locker.mp3":        (-18.0, 0.42, 40, "Rostiger Wandspind öffnet sich (Film B)"),
    "kestrel_sfx_klappe.mp3":        (-17.0, 0.55, 60, "Lamellen schlagen zu, der Luftstrom stirbt (Film B)"),
    "kestrel_sfx_klopfen.mp3":       (-20.0, 0.35, 25, "Voss klopft an die Luftanzeige (Film B)"),
    "kestrel_sfx_kette.mp3":         (-20.0, 0.40, 40, "Die Marke fällt in ihre Kette (Film C)"),
    "kestrel_sfx_luft.mp3":          (-18.0, 0.50, 250, "Die Luft kommt zurück (Film C)"),
    "kestrel_sfx_yard.mp3":          (-19.0, 0.42, 80, "Weite der Wrackplatz-Halle + fernes Schweißer-Prasseln in Film D"),
}


def ffmpeg_exe() -> str:
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError:
        sys.exit("ffmpeg nicht gefunden: auf den PATH legen oder `pip install imageio-ffmpeg`.")


FF = ffmpeg_exe()


def decode(path: Path, af: str | None = None) -> np.ndarray:
    cmd = [FF, "-v", "error", "-i", str(path)]
    if af:
        cmd += ["-af", af]
    cmd += ["-f", "f32le", "-ac", "2", "-ar", str(SR), "-"]
    raw = subprocess.run(cmd, capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).reshape(-1, 2).copy()


def measure(path: Path) -> tuple[float, float]:
    """Integrierte Lautheit (LUFS) und True Peak (dBTP)."""
    err = subprocess.run(
        [FF, "-hide_banner", "-nostats", "-i", str(path), "-af", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True, errors="replace").stderr
    summary = err[err.rfind("Summary:"):]
    lufs = float(re.search(r"I:\s+(-?[\d.]+) LUFS", summary).group(1))
    peak = re.search(r"Peak:\s+(-?[\d.]+|-inf) dBFS", summary).group(1)
    return lufs, float(peak)


def write_wav(path: Path, x: np.ndarray) -> None:
    pcm = (np.clip(x, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(x.shape[1])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def trim(x: np.ndarray, fade_ms: int) -> tuple[np.ndarray, float, float]:
    level = np.max(np.abs(x), axis=1)
    on = np.flatnonzero(level > 10 ** (-50 / 20))
    off = np.flatnonzero(level > 10 ** (-60 / 20))
    if len(on) == 0:
        return x, 0.0, 0.0
    start = max(0, on[0] - int(0.004 * SR))
    end = min(len(x), off[-1] + int(0.020 * SR))
    y = x[start:end].copy()
    fin = min(len(y), int(0.003 * SR))
    y[:fin] *= np.linspace(0.0, 1.0, fin, dtype=np.float32)[:, None]
    fout = min(len(y) // 4, int(fade_ms / 1000 * SR))
    if fout > 0:
        y[-fout:] *= (np.cos(np.linspace(0.0, np.pi / 2, fout, dtype=np.float32)) ** 2)[:, None]
    return y, start / SR, (len(x) - end) / SR


def is_mono(x: np.ndarray) -> bool:
    l, r = x[:, 0].astype(np.float64), x[:, 1].astype(np.float64)
    el, er = np.sum(l * l), np.sum(r * r)
    if el == 0 or er == 0:
        return False
    corr = np.sum(l * r) / np.sqrt(el * er)
    return corr > 0.995 and abs(10 * np.log10(el / er)) < 0.5


def encode(src: Path, dst: Path, gain_db: float, mono: bool) -> None:
    subprocess.run(
        [FF, "-v", "error", "-y", "-i", str(src), "-af", f"volume={gain_db:.2f}dB",
         "-ac", "1" if mono else "2", "-ar", str(SR), "-c:a", "libmp3lame", "-q:a", "4",
         "-map_metadata", "-1", str(dst)],
        check=True)


def make_seamless_loop(x: np.ndarray, xfade_s: float = 2.5) -> np.ndarray:
    """Equal-power crossfade der letzten xfade_s Sekunden über den Anfang für nahtlose Schleifen."""
    n = min(int(xfade_s * SR), x.shape[0] // 3)
    if n <= 0:
        return x
    body = x[:-n].copy()
    tail = x[-n:]
    theta = np.linspace(0.0, np.pi / 2.0, n, dtype=np.float32)[:, None]
    fade_in = np.sin(theta)
    fade_out = np.cos(theta)
    body[:n] = body[:n] * fade_in + tail * fade_out
    return body


def _measure_mono_sum_peak_db(path: Path) -> float:
    raw = subprocess.run(
        [FF, "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"],
        capture_output=True, check=True,
    ).stdout
    x = np.frombuffer(raw, dtype=np.float32)
    peak = float(np.max(np.abs(x))) if len(x) else 0.0
    return float(20.0 * np.log10(max(peak, 1e-9)))


def _place_seg(dst: np.ndarray, src: np.ndarray, start_s: float, gain: float,
               fade_in_ms: int = 8, fade_out_ms: int = 20) -> None:
    i0 = int(start_s * SR)
    if i0 >= dst.shape[0] or src.shape[0] == 0:
        return
    seg = src.copy()
    fi = min(seg.shape[0], int(fade_in_ms / 1000.0 * SR))
    fo = min(seg.shape[0], int(fade_out_ms / 1000.0 * SR))
    if fi > 1:
        seg[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)[:, None]
    if fo > 1:
        seg[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)[:, None]
    m = min(seg.shape[0], dst.shape[0] - i0)
    dst[i0:i0 + m] += seg[:m] * gain


def _norm_peak(x: np.ndarray) -> np.ndarray:
    p = float(np.max(np.abs(x))) if x.size else 0.0
    return x / p if p > 1e-6 else x


def _add_hatch_sub_weight(x: np.ndarray) -> np.ndarray:
    """Falls der rohe Luken-Take < 18 % Energie unter 250 Hz hat, satten Rumpf-Schlag ergänzen."""
    mono = x.mean(axis=1)
    spec = np.abs(np.fft.rfft(mono)) ** 2
    freqs = np.fft.rfftfreq(len(mono), 1.0 / SR)
    low_share = float(np.sum(spec[freqs < 250.0]) / (np.sum(spec) + 1e-12))
    if low_share >= 0.18:
        return x
    lfe_path = OUT_DIR / "lowFrequency_explosion_001.ogg"
    if not lfe_path.exists():
        return x
    thump = _norm_peak(decode(lfe_path, "highpass=f=32:poles=2,lowpass=f=160:poles=2"))
    y = x.copy()
    _place_seg(y, thump[:int(0.55 * SR)], 0.0, 0.58, fade_in_ms=3, fade_out_ms=140)
    if y.shape[0] > int(0.85 * SR):
        _place_seg(y, thump[:int(0.45 * SR)], 0.35, 0.30, fade_in_ms=4, fade_out_ms=120)
    return y


def shape_stack_memory(x: np.ndarray) -> np.ndarray:
    """5,20 s echte, tiefpassgefilterte Erinnerungsfetzen aus Prolog-Assets — ohne Sinus-Piep."""
    total_n = int(5.20 * SR)
    silence_at = int(4.92 * SR)
    y = np.zeros((total_n, 2), dtype=np.float32)

    # 1) Roh-Basisbett (direkt ab 0.00 s für Onset < 40 ms)
    base = _norm_peak(x)
    base_len = min(base.shape[0], int(2.6 * SR))
    _place_seg(y, base[:base_len], 0.0, 0.28, fade_in_ms=6, fade_out_ms=260)

    def load_opt(fname: str, af: str) -> np.ndarray | None:
        p = OUT_DIR / fname
        if not p.exists():
            return None
        return _norm_peak(decode(p, af))

    exp = load_opt("explosion.mp3", "highpass=f=45:poles=2,lowpass=f=520:poles=2")
    warn = load_opt("low_hull_warn.ogg", "highpass=f=120:poles=2,lowpass=f=1050:poles=2")
    arc = load_opt("prolog_sfx_arc_lance.mp3", "highpass=f=90:poles=2,lowpass=f=1150:poles=2")
    sq = load_opt("radio_squelch.ogg", "highpass=f=180:poles=2,lowpass=f=1150:poles=2")
    glitch = load_opt("prolog_sfx_stack_glitch.mp3", "highpass=f=70:poles=2,lowpass=f=1350:poles=2")
    implode = load_opt("prolog_sfx_wraith_implode.mp3", "highpass=f=38:poles=2,lowpass=f=980:poles=2")
    tick = load_opt("printer_tick.ogg", "highpass=f=140:poles=2,lowpass=f=1300:poles=2")

    # 2) 0.00–0.45 s: gedämpftes Cockpit-/Vakuum-Dröhnen (Onset sofort am Anfang)
    if implode is not None:
        _place_seg(y, implode[:int(0.55 * SR)], 0.0, 0.50, fade_in_ms=4, fade_out_ms=120)

    # 3) Drei kurze Schlacht-Erinnerungsfetzen (0.48 s / 1.08 s / 1.62 s), je durch Glitch abgeschnitten
    if exp is not None:
        _place_seg(y, exp[:int(0.50 * SR)], 0.48, 0.62, fade_in_ms=8, fade_out_ms=28)
    if warn is not None:
        _place_seg(y, warn[:int(0.38 * SR)], 0.54, 0.30, fade_in_ms=10, fade_out_ms=30)
    if glitch is not None:
        _place_seg(y, glitch[:int(0.14 * SR)], 0.94, 0.42, fade_in_ms=2, fade_out_ms=18)

    if arc is not None:
        _place_seg(y, arc[:int(0.48 * SR)], 1.08, 0.55, fade_in_ms=6, fade_out_ms=24)
    if sq is not None:
        _place_seg(y, sq[:int(0.24 * SR)], 1.24, 0.32, fade_in_ms=5, fade_out_ms=20)
    if glitch is not None:
        g_off = min(glitch.shape[0] - int(0.14 * SR), int(0.18 * SR))
        _place_seg(y, glitch[max(0, g_off):max(0, g_off) + int(0.14 * SR)], 1.48, 0.42, fade_in_ms=2, fade_out_ms=18)

    if exp is not None:
        _place_seg(y, exp[:int(0.48 * SR)], 1.62, 0.68, fade_in_ms=6, fade_out_ms=30)
    if warn is not None:
        _place_seg(y, warn[:int(0.34 * SR)], 1.66, 0.24, fade_in_ms=8, fade_out_ms=24)
    if glitch is not None:
        _place_seg(y, glitch[:int(0.18 * SR)], 2.02, 0.48, fade_in_ms=2, fade_out_ms=22)

    # 4) 2.15–4.78 s: hohle, nach innen ziehende Kompression (rückwärts abgespielte Implosion)
    if implode is not None:
        rev_len = int(2.63 * SR)
        imp_src = implode[:min(implode.shape[0], int(1.95 * SR))][::-1].copy()
        if imp_src.shape[0] < rev_len:
            idx = np.linspace(0, imp_src.shape[0] - 1, rev_len).astype(np.int32)
            imp_src = imp_src[idx]
        ramp = (np.linspace(0.18, 1.0, rev_len, dtype=np.float32) ** 1.6)[:, None]
        _place_seg(y, imp_src * ramp, 2.15, 0.56, fade_in_ms=90, fade_out_ms=16)

    # 5) 4.80 s: trockener Sub-Drop + mechanischer Relais-Verschluss (KEIN Sinus-Piep!)
    if implode is not None:
        _place_seg(y, implode[:int(0.12 * SR)], 4.79, 0.72, fade_in_ms=2, fade_out_ms=55)
    if tick is not None:
        _place_seg(y, tick[:int(0.05 * SR)], 4.80, 0.62, fade_in_ms=1, fade_out_ms=18)

    # Saubere Blende in absolute Vakuum-Stille bis 4.92 s
    fade_start = int(4.84 * SR)
    fade_len = max(1, silence_at - fade_start)
    y[fade_start:silence_at] *= np.linspace(1.0, 0.0, fade_len, dtype=np.float32)[:, None]
    y[silence_at:] = 0.0
    return np.tanh(y * 1.15) / np.tanh(1.15)


def master(name: str, check_only: bool) -> None:
    target, code_gain, fade_ms, role = SPEC[name]
    raw = RAW_DIR / name
    out = OUT_DIR / name
    if check_only:
        lufs, tp = measure(out)
        final = lufs + 20 * np.log10(code_gain)
        print(f"{name:32s} {lufs:6.1f} LUFS  {tp:5.1f} dBTP  im Spiel {final:6.1f}  {out.stat().st_size / 1024:5.1f} KB")
        return
    if name == "kestrel_amb_dock2.mp3":
        x = decode(
            raw,
            "highpass=f=60:poles=2,equalizer=f=135:t=q:w=0.9:g=-6,equalizer=f=2400:t=q:w=1.2:g=-3,lowpass=f=9500:poles=2",
        )
        y = make_seamless_loop(x, 2.5)
        cut_lead, cut_tail = 0.0, 0.0
    elif name == "prolog_sfx_stack_memory.mp3":
        x = decode(raw, "highpass=f=35:poles=2,lowpass=f=1250:poles=2")
        y = shape_stack_memory(x)
        cut_lead, cut_tail = 0.0, 0.0
    elif name == "kestrel_sfx_scan_line.mp3":
        x = decode(raw, "highpass=f=80:poles=2,lowpass=f=2900:poles=2")
        y, cut_lead, cut_tail = trim(x, fade_ms)
    elif name == "kestrel_sfx_hatch.mp3":
        x = decode(raw, "highpass=f=30:poles=2")
        y, cut_lead, cut_tail = trim(x, fade_ms)
        y = _add_hatch_sub_weight(y)
    else:
        x = decode(raw, "highpass=f=30:poles=2")
        y, cut_lead, cut_tail = trim(x, fade_ms)
    mono = is_mono(y)
    with tempfile.TemporaryDirectory() as tmp:
        stage = Path(tmp) / "stage.wav"
        write_wav(stage, y[:, :1] if mono else y)
        lufs, tp = measure(stage)
        gain = min(target - lufs, TRUE_PEAK_MAX - tp)
        tmp_out = Path(tmp) / name
        for _ in range(6):
            encode(stage, tmp_out, gain, mono)
            out_lufs, out_tp = measure(tmp_out)
            mono_pk = _measure_mono_sum_peak_db(tmp_out) if not mono else out_tp
            tp_ok = out_tp <= TRUE_PEAK_MAX + 0.05
            mono_ok = mono or mono_pk <= -0.4
            if tp_ok and mono_ok:
                break
            drop = 0.0
            if not tp_ok:
                drop = max(drop, out_tp - TRUE_PEAK_MAX + 0.15)
            if not mono_ok:
                drop = max(drop, mono_pk + 0.5)
            gain -= drop
        OUT_DIR.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(tmp_out, out)
    final = out_lufs + 20 * np.log10(code_gain)
    print(f"{name:32s} roh {lufs:6.1f} -> {out_lufs:6.1f} LUFS  TP {out_tp:5.1f}  "
          f"Anfang -{cut_lead * 1000:4.0f} ms  Ende -{cut_tail * 1000:4.0f} ms  "
          f"{'mono  ' if mono else 'stereo'} {out.stat().st_size / 1024:5.1f} KB  im Spiel {final:6.1f}  ({role})")


def main() -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("only", nargs="*", help="nur Dateien, deren Name einen dieser Texte enthält")
    ap.add_argument("--check", action="store_true", help="nur die fertigen Dateien messen")
    args = ap.parse_args()
    names = [n for n in SPEC if not args.only or any(o in n for o in args.only)]
    missing = [n for n in names if not (OUT_DIR if args.check else RAW_DIR).joinpath(n).exists()]
    if missing:
        print("fehlt: " + ", ".join(missing), file=sys.stderr)
        return 1
    for n in names:
        master(n, args.check)
    return 0


if __name__ == "__main__":
    sys.exit(main())
