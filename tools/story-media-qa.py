#!/usr/bin/env python3
"""Automatisiertes QA- und Contact-Sheet-Werkzeug für Story-Videos und -Audio.

Prüft Audios gegen die 5-Stem-Mix-Hierarchie und Videos gegen den 16-Sekunden-Standard
aus STORY_MEDIA_REGELN.md. Erzeugt auf Wunsch Contact-Sheets und einen HTML-Prüfbericht
unter artifacts/media-qa/.

Beispiele:
  py tools/story-media-qa.py --audit-transition
  py tools/story-media-qa.py --audit-transition --no-sheets --json artifacts/media-qa/audit.json
  py tools/story-media-qa.py --audio public/assets/sfx/kestrel_wake_a1_voss.mp3 --role voice
  py tools/story-media-qa.py --video public/assets/intro/kestrel-erwachen.mp4
  py tools/story-media-qa.py --asr-check public/assets/sfx/kestrel_wake_c1_voss.mp3 --expected "Kestrel vier ..."
"""
from __future__ import annotations

import argparse
import html
import json
import mimetypes
import os
import re
import shutil
import subprocess
import sys
import urllib.error
import urllib.request
import uuid
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

import numpy as np

for _stream in (sys.stdout, sys.stderr):
    if hasattr(_stream, "reconfigure"):
        _stream.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
QA_DIR = ROOT / "artifacts" / "media-qa"
SHEETS_DIR = QA_DIR / "sheets"
REPORT_HTML = QA_DIR / "report.html"
SR = 48000

TRANSITION_VIDEOS: list[tuple[str, bool, str]] = [
    ("public/assets/intro/kestrel-erwachen.mp4", False, "Film A · Aufwachen an Dock zwei"),
    ("public/assets/intro/kestrel-luft.mp4", False, "Film B · Die Station sperrt die Luft"),
    ("public/assets/intro/kestrel-plakete.mp4", False, "Film C · Die Marke Kestrel-04"),
    ("public/assets/intro/kestrel-wrackplatz.mp4", False, "Film D · Wrackplatz hinter Dock zwei"),
    ("public/assets/intro/prolog-schleier.mp4", False, "Schleier-0 · Sprung, Versiegelung und Auswurf"),
]

TRANSITION_AUDIOS: list[tuple[str, str, str]] = [
    ("public/assets/sfx/kestrel_sfx_hatch.mp3", "foley", "T1 · Lukenschlag"),
    ("public/assets/sfx/kestrel_amb_dock2.mp3", "ambience", "T2 · Dock-2-Raumatmo"),
    ("public/assets/sfx/kestrel_sfx_scan_line.mp3", "ui", "T3 · Scanner-Zeile"),
    ("public/assets/sfx/kestrel_sfx_stamp.mp3", "foley", "T4 · Kennungsstempel"),
    ("public/assets/sfx/prolog_sfx_seal.mp3", "foley", "T5 · Stack-Erinnerungsfetzen"),
    ("public/assets/sfx/kestrel_sfx_klappe.mp3", "foley", "T6 · Lamellen schlagen zu"),
    ("public/assets/sfx/kestrel_sfx_klopfen.mp3", "foley", "T7 · Klopfen an der Luftanzeige"),
    ("public/assets/sfx/kestrel_sfx_kette.mp3", "foley", "T8 · Marke an der Kette"),
    ("public/assets/sfx/kestrel_sfx_luft.mp3", "foley", "T9 · Die Luft kommt zurück"),
    ("public/assets/sfx/kestrel_wake_a1_voss.mp3", "voice", "Voss a1"),
    ("public/assets/sfx/kestrel_wake_a2_vier.mp3", "voice", "Pilot a2"),
    ("public/assets/sfx/kestrel_wake_a3_voss.mp3", "voice", "Voss a3"),
    ("public/assets/sfx/kestrel_wake_b1_vier.mp3", "voice", "Pilot b1"),
    ("public/assets/sfx/kestrel_wake_b2_voss.mp3", "voice", "Voss b2"),
    ("public/assets/sfx/kestrel_wake_b3_vier.mp3", "voice", "Pilot b3"),
    ("public/assets/sfx/kestrel_wake_b4_voss.mp3", "voice", "Voss b4"),
    ("public/assets/sfx/kestrel_wake_b5_voss.mp3", "voice", "Voss b5"),
    ("public/assets/sfx/kestrel_wake_b6_voss.mp3", "voice", "Voss b6"),
    ("public/assets/sfx/kestrel_wake_c1_voss.mp3", "voice", "Voss c1"),
    ("public/assets/sfx/kestrel_wake_c2_vier.mp3", "voice", "Pilot c2"),
    ("public/assets/sfx/kestrel_wake_c3_voss.mp3", "voice", "Voss c3"),
    ("public/assets/sfx/kestrel_wake_c4_vier.mp3", "voice", "Pilot c4"),
    ("public/assets/sfx/kestrel_wake_c5_voss.mp3", "voice", "Voss c5"),
    ("public/assets/sfx/kestrel_wake_c6_vier.mp3", "voice", "Pilot c6"),
    ("public/assets/sfx/kestrel_wake_c7_voss.mp3", "voice", "Voss c7"),
    ("public/assets/sfx/kestrel_wake_c8_voss.mp3", "voice", "Voss c8"),
    ("public/assets/sfx/kestrel_wake_c9_vier.mp3", "voice", "Pilot c9"),
    ("public/assets/sfx/kestrel_wake_c10_voss.mp3", "voice", "Voss c10"),
    ("public/assets/sfx/kestrel_wake_d1_voss.mp3", "voice", "Voss d1"),
    ("public/assets/sfx/kestrel_wake_d2_vier.mp3", "voice", "Pilot d2"),
    ("public/assets/sfx/kestrel_wake_d3_voss.mp3", "voice", "Voss d3"),
    ("public/assets/sfx/kestrel_wake_d4_voss.mp3", "voice", "Voss d4"),
]


def ffmpeg_exe() -> str:
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError:
        sys.exit("ffmpeg nicht gefunden: auf den PATH legen oder `py -m pip install imageio-ffmpeg`.")


def _probe_stderr(path: Path) -> str:
    return subprocess.run(
        [ffmpeg_exe(), "-hide_banner", "-i", str(path)],
        capture_output=True, text=True, errors="replace",
    ).stderr


def _parse_duration_s(stderr: str) -> float:
    m = re.search(r"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)", stderr)
    if not m:
        return 0.0
    return int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3))


def _measure_ebur128(path: Path) -> tuple[float | None, float | None]:
    err = subprocess.run(
        [ffmpeg_exe(), "-hide_banner", "-nostats", "-i", str(path),
         "-af", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True, errors="replace",
    ).stderr
    idx = err.rfind("Summary:")
    section = err[idx:] if idx >= 0 else err
    lufs_m = re.search(r"I:\s+(-?[\d.]+)\s+LUFS", section)
    peak_m = re.search(r"Peak:\s+(-?[\d.]+|-inf)\s+dBFS", section)
    lufs = float(lufs_m.group(1)) if lufs_m else None
    peak: float | None = None
    if peak_m:
        raw_p = peak_m.group(1)
        peak = float("-inf") if raw_p == "-inf" else float(raw_p)
    return lufs, peak


def _decode_mono_f32(path: Path, sr: int = SR) -> np.ndarray:
    raw = subprocess.run(
        [ffmpeg_exe(), "-v", "error", "-i", str(path),
         "-f", "f32le", "-ac", "1", "-ar", str(sr), "-"],
        capture_output=True, check=True,
    ).stdout
    return np.frombuffer(raw, dtype=np.float32).copy()


def _longest_internal_pause_s(x: np.ndarray, sr: int, thresh_db: float = -42.0) -> float:
    if len(x) == 0:
        return 0.0
    win = max(1, int(sr * 0.02))
    frames = len(x) // win
    if frames < 3:
        return 0.0
    trimmed = x[: frames * win].reshape(frames, win)
    rms = np.sqrt(np.mean(trimmed * trimmed, axis=1) + 1e-12)
    active = np.flatnonzero(rms > 10.0 ** (thresh_db / 20.0))
    if len(active) < 2:
        return 0.0
    first, last = int(active[0]), int(active[-1])
    longest = 0
    run = 0
    for i in range(first, last + 1):
        if rms[i] <= 10.0 ** (thresh_db / 20.0):
            run += 1
            if run > longest:
                longest = run
        else:
            run = 0
    return longest * 0.02


def _add_issue(issues: list[dict[str, str]], severity: str, code: str, message: str) -> None:
    issues.append({"severity": severity, "code": code, "message": message})


def _status_from_issues(issues: list[dict[str, str]]) -> str:
    if any(i["severity"] == "FAIL" for i in issues):
        return "FAIL"
    if any(i["severity"] == "WARN" for i in issues):
        return "WARN"
    return "PASS"


def analyze_audio(path: Path | str, role: str = "voice", label: str = "") -> dict[str, Any]:
    p = Path(path)
    issues: list[dict[str, str]] = []
    result: dict[str, Any] = {
        "kind": "audio",
        "path": str(p),
        "label": label or p.name,
        "role": role,
        "exists": p.exists(),
        "issues": issues,
        "status": "FAIL",
    }
    if not p.exists():
        _add_issue(issues, "FAIL", "FILE_MISSING", f"Datei fehlt: {p}")
        return result

    stderr = _probe_stderr(p)
    sr_m = re.search(r"Audio:.*?,\s*(\d+)\s*Hz,\s*([^,]+)", stderr)
    orig_sr = int(sr_m.group(1)) if sr_m else 0
    orig_ch = sr_m.group(2).strip() if sr_m else "unknown"
    size_kb = p.stat().st_size / 1024.0

    x = _decode_mono_f32(p, SR)
    duration = len(x) / float(SR)
    if duration <= 0.0:
        _add_issue(issues, "FAIL", "EMPTY_AUDIO", "Audio hat Dauer 0 s.")
        return result

    rms = float(np.sqrt(np.mean(x * x) + 1e-12))
    rms_db = float(20.0 * np.log10(rms))
    sample_peak = float(np.max(np.abs(x)))
    peak_db = float(20.0 * np.log10(max(sample_peak, 1e-9)))

    ebur_lufs, ebur_tp = _measure_ebur128(p)
    # Bei sehr kurzen Clips (< 0,5 s) liefert ebur128 oft -70 LUFS; dann RMS-Näherung nutzen.
    short_fallback = False
    lufs = ebur_lufs
    if lufs is None or (duration < 0.6 and lufs <= -65.0 and rms_db > -50.0):
        lufs = rms_db
        short_fallback = True
    true_peak = ebur_tp if (ebur_tp is not None and ebur_tp != float("-inf")) else peak_db

    # Onset (> -35 dBFS) und Endstille
    thresh = 10.0 ** (-35.0 / 20.0)
    on_idx = np.flatnonzero(np.abs(x) > thresh)
    onset_ms = float(on_idx[0] / (SR / 1000.0)) if len(on_idx) else duration * 1000.0
    tail_silence_ms = float((len(x) - 1 - on_idx[-1]) / (SR / 1000.0)) if len(on_idx) else duration * 1000.0

    # 4-Band-Energieverteilung
    spec = np.abs(np.fft.rfft(x)) ** 2
    freqs = np.fft.rfftfreq(len(x), 1.0 / SR)
    e_tot = float(np.sum(spec)) + 1e-12
    bands = {
        "low_lt_250": round(float(np.sum(spec[freqs < 250.0]) / e_tot * 100.0), 1),
        "mid_250_1500": round(float(np.sum(spec[(freqs >= 250.0) & (freqs < 1500.0)]) / e_tot * 100.0), 1),
        "vox_1500_4000": round(float(np.sum(spec[(freqs >= 1500.0) & (freqs < 4000.0)]) / e_tot * 100.0), 1),
        "hi_gt_4000": round(float(np.sum(spec[freqs >= 4000.0]) / e_tot * 100.0), 1),
    }
    max_pause_s = round(_longest_internal_pause_s(x, SR), 2) if role == "voice" else 0.0

    # Allgemeine harte Gates
    if true_peak > -0.9:
        _add_issue(issues, "FAIL", "TRUE_PEAK_CLIPPING",
                   f"True Peak {true_peak:.1f} dBTP überschreitet -0.9 dBTP (Ziel ≤ -1.0 dBTP).")
    if orig_ch != "mono" and peak_db > 0.0:
        _add_issue(issues, "WARN", "MONO_SUM_CLIPPING",
                   f"Mono-Summe (-ac 1) erreicht +{peak_db:.1f} dBFS (Stereo True Peak {true_peak:.1f} dBTP).")

    # Rollenbasierte Regeln
    if role == "voice":
        if not (-21.0 <= lufs <= -15.0):
            _add_issue(issues, "WARN", "LUFS_OUT_OF_RANGE",
                       f"Lautheit {lufs:.1f} LUFS außerhalb [-21.0, -15.0] LUFS (Ziel -18.0 LUFS).")
        if orig_sr and orig_sr != 48000:
            _add_issue(issues, "WARN", "SAMPLE_RATE_MISMATCH",
                       f"Sample-Rate {orig_sr} Hz statt 48000 Hz.")
        if onset_ms > 120.0:
            _add_issue(issues, "WARN", "EXCESS_LEADING_SILENCE",
                       f"Vorlauf-Stille {onset_ms:.0f} ms > 120 ms.")
        if bands["low_lt_250"] > 65.0:
            _add_issue(issues, "WARN", "MUDDY_VOICE",
                       f"{bands['low_lt_250']:.1f} % Energie < 250 Hz (> 65 %).")
        if max_pause_s > 0.9:
            _add_issue(issues, "WARN", "LONG_INTERNAL_PAUSE",
                       f"Lange interne Pause {max_pause_s:.2f} s (> 0.90 s).")
    elif role == "foley":
        if onset_ms > 60.0:
            _add_issue(issues, "WARN", "LATE_ONSET",
                       f"Onset {onset_ms:.0f} ms > 60 ms (Anschlag sollte am Dateianfang sitzen).")
        if bands["low_lt_250"] < 10.0:
            _add_issue(issues, "WARN", "THIN_LOW_END",
                       f"Nur {bands['low_lt_250']:.1f} % Energie < 250 Hz (wirkt dünn/blechern).")
        if not (-20.0 <= lufs <= -12.0):
            _add_issue(issues, "WARN", "LUFS_OUT_OF_RANGE",
                       f"Lautheit {lufs:.1f} LUFS außerhalb [-20.0, -12.0] LUFS.")
    elif role == "ui":
        if bands["hi_gt_4000"] > 45.0:
            _add_issue(issues, "WARN", "SHRILL_HIGH_FREQ",
                       f"{bands['hi_gt_4000']:.1f} % Energie > 4000 Hz (> 45 %, klingt schrill).")
        if not (-24.0 <= lufs <= -16.0):
            _add_issue(issues, "WARN", "LUFS_OUT_OF_RANGE",
                       f"Lautheit {lufs:.1f} LUFS außerhalb [-24.0, -16.0] LUFS.")
    elif role == "ambience":
        if bands["low_lt_250"] > 80.0:
            _add_issue(issues, "WARN", "MUDDY_SUB_BASS",
                       f"{bands['low_lt_250']:.1f} % Energie < 250 Hz (> 80 %, dröhnt gegen Stimme).")
        if bands["vox_1500_4000"] + bands["hi_gt_4000"] < 0.5:
            _add_issue(issues, "WARN", "DEAD_HIGHS",
                       f"Nur {bands['vox_1500_4000'] + bands['hi_gt_4000']:.1f} % Energie > 1500 Hz (< 0.5 %).")
        if not (-31.0 <= lufs <= -25.0):
            _add_issue(issues, "WARN", "LUFS_OUT_OF_RANGE",
                       f"Lautheit {lufs:.1f} LUFS außerhalb [-31.0, -25.0] LUFS.")
    elif role == "music":
        if not (-24.0 <= lufs <= -12.0):
            _add_issue(issues, "WARN", "LUFS_OUT_OF_RANGE",
                       f"Lautheit {lufs:.1f} LUFS außerhalb [-24.0, -12.0] LUFS.")

    result.update({
        "size_kb": round(size_kb, 1),
        "sample_rate": orig_sr,
        "channels": orig_ch,
        "duration_s": round(duration, 2),
        "lufs": round(lufs, 1),
        "lufs_is_rms_fallback": short_fallback,
        "true_peak_dbtp": round(true_peak, 1),
        "rms_db": round(rms_db, 1),
        "mono_sum_peak_db": round(peak_db, 1),
        "onset_ms": round(onset_ms, 1),
        "tail_silence_ms": round(tail_silence_ms, 1),
        "max_pause_s": max_pause_s,
        "bands": bands,
        "status": _status_from_issues(issues),
    })
    return result


def generate_contact_sheet(video_path: Path, out_jpg: Path, duration_s: float) -> Path | None:
    if duration_s <= 0.0:
        return None
    out_jpg.parent.mkdir(parents=True, exist_ok=True)
    if duration_s >= 12.0:
        vf = "fps=1,scale=480:-1,tile=4x4"
    elif duration_s >= 6.0:
        vf = "fps=1,scale=480:-1,tile=4x2"
    else:
        vf = "fps=2,scale=480:-1,tile=4x2"
    r = subprocess.run(
        [ffmpeg_exe(), "-y", "-v", "error", "-i", str(video_path),
         "-vf", vf, "-frames:v", "1", str(out_jpg)],
        capture_output=True, text=True, errors="replace",
    )
    if r.returncode != 0 or not out_jpg.exists():
        return None
    return out_jpg


def analyze_video(
    path: Path | str,
    allow_short: bool = False,
    make_sheet: bool = False,
    label: str = "",
) -> dict[str, Any]:
    p = Path(path)
    issues: list[dict[str, str]] = []
    result: dict[str, Any] = {
        "kind": "video",
        "path": str(p),
        "label": label or p.name,
        "allow_short": allow_short,
        "exists": p.exists(),
        "issues": issues,
        "status": "FAIL",
        "contact_sheet": None,
    }
    if not p.exists():
        _add_issue(issues, "FAIL", "FILE_MISSING", f"Datei fehlt: {p}")
        return result

    stderr = _probe_stderr(p)
    duration = _parse_duration_s(stderr)
    size_mb = p.stat().st_size / (1024.0 * 1024.0)

    v_line = next((line for line in stderr.splitlines() if "Video:" in line), "")
    codec_m = re.search(r"Video:\s*([a-zA-Z0-9_]+)", v_line)
    res_m = re.search(r"(\d{3,5})x(\d{3,5})", v_line)
    fps_m = re.search(r"(\d+(?:\.\d+)?)\s*fps", v_line)
    has_audio = any("Audio:" in line for line in stderr.splitlines())

    codec = codec_m.group(1).lower() if codec_m else "unknown"
    width = int(res_m.group(1)) if res_m else 0
    height = int(res_m.group(2)) if res_m else 0
    fps = float(fps_m.group(1)) if fps_m else 0.0

    if width != 1920 or height != 1080:
        _add_issue(issues, "WARN", "RESOLUTION_MISMATCH",
                   f"Auflösung {width}x{height} statt 1920x1080.")
    if abs(fps - 24.0) > 0.25:
        _add_issue(issues, "WARN", "FPS_MISMATCH", f"Bildrate {fps:.2f} fps statt 24 fps.")
    if codec != "h264":
        _add_issue(issues, "WARN", "CODEC_MISMATCH", f"Codec '{codec}' statt 'h264'.")
    if has_audio:
        _add_issue(issues, "FAIL", "HAS_AUDIO_STREAM", "Video enthält eine Tonspur (muss stumm/-an sein).")
    if size_mb > 15.0:
        _add_issue(issues, "FAIL", "TOO_LARGE", f"Dateigröße {size_mb:.2f} MB > 15.0 MB.")
    if not allow_short and duration < 15.5:
        _add_issue(issues, "WARN", "SHORT_CLIP_AI_RISK",
                   f"Dauer {duration:.2f} s < 15.5 s (16-s-Standard gegen KI-Morphing/Standbilder).")

    sheet_path: Path | None = None
    if make_sheet:
        sheet_path = generate_contact_sheet(p, SHEETS_DIR / f"{p.stem}_sheet.jpg", duration)

    result.update({
        "size_mb": round(size_mb, 2),
        "duration_s": round(duration, 2),
        "width": width,
        "height": height,
        "fps": round(fps, 2),
        "codec": codec,
        "has_audio": has_audio,
        "contact_sheet": str(sheet_path) if sheet_path else None,
        "status": _status_from_issues(issues),
    })
    return result


_ONES = ["null", "eins", "zwei", "drei", "vier", "fünf", "sechs", "sieben", "acht", "neun", "zehn", "elf", "zwölf"]


def _number_de(match: re.Match[str]) -> str:
    n = int(match.group())
    if n < len(_ONES):
        return _ONES[n]
    tens = ["", "zehn", "zwanzig", "dreißig", "vierzig", "fünfzig", "sechzig", "siebzig", "achtzig", "neunzig"]
    if 20 <= n < 100:
        one = {0: "", 1: "einund"}.get(n % 10, _ONES[n % 10] + "und")
        return one + tens[n // 10]
    return match.group()


def _normalize_de(text: str) -> list[str]:
    t = re.sub(r"\[[^\]]*\]", " ", text.lower())  # Regieanweisungen wie [Rauschen]
    t = t.replace("äther", "aether")
    t = re.sub(r"\d+", _number_de, t)
    t = re.sub(r"(?<![a-zäöüß])[’'](ne|nem|nen)\b", r"ei\1", t)
    t = re.sub(r"[^a-z0-9äöüß]+", " ", t)
    return [w for w in t.split() if w]


def _sound_de(word: str) -> str:
    """Schreibweisen gleicher Aussprache zusammenlegen: Voss/Foss, Wracks/Frax, Tariff/Tarif."""
    for old, new in (("sch", "S"), ("ch", "X"), ("ck", "k"), ("chs", "ks"), ("x", "ks"), ("ph", "f"), ("th", "t"),
                     ("ß", "s"), ("ie", "i"), ("ae", "e"), ("ä", "e"), ("qu", "kw"), ("c", "k"),
                     ("v", "f"), ("w", "f"), ("z", "ts"), ("y", "i")):
        word = word.replace(old, new)
    word = re.sub(r"(?<=[aeiouöü])h", "", word)
    return re.sub(r"(.)\1+", r"\1", word)


def _misheard(expected: list[str], heard: list[str]) -> tuple[list[str], list[str]]:
    """Wörter, die fehlen, und Wörter, die nicht im Text stehen. Getrennt/zusammen und ein e am Ende zählen nicht."""
    def absent(words: list[str], others: list[str]) -> list[str]:
        joined, single = "".join(map(_sound_de, others)), [_sound_de(w) for w in others]
        return [w for w in words
                if _sound_de(w) not in joined and _sound_de(w).rstrip("e") not in single]
    return absent(expected, heard), absent(heard, expected)


def _word_error_rate(expected_words: list[str], actual_words: list[str]) -> float:
    n = len(expected_words)
    if n == 0:
        return 0.0 if not actual_words else 1.0
    dp = list(range(len(actual_words) + 1))
    for i, ew in enumerate(expected_words, 1):
        prev = dp[0]
        dp[0] = i
        for j, aw in enumerate(actual_words, 1):
            cur = dp[j]
            cost = 0 if ew == aw else 1
            dp[j] = min(dp[j] + 1, dp[j - 1] + 1, prev + cost)
            prev = cur
    return dp[-1] / float(n)


def _load_dotenv() -> None:
    env_path = ROOT / ".env"
    if not env_path.exists():
        return
    for line in env_path.read_text(encoding="utf-8", errors="replace").splitlines():
        s = line.strip()
        if not s or s.startswith("#") or "=" not in s:
            continue
        k, v = s.split("=", 1)
        k = k.strip()
        v = v.strip().strip('"').strip("'")
        if k and v:
            os.environ.setdefault(k, v)


ASR_MODELS = ("voxtral-mini-transcribe-3-1", "voxtral-small-transcribe-3-1")
MISTRAL_TRANSCRIBE_URL = "https://api.mistral.ai/v1/audio/transcriptions"


def _mistral_key() -> str:
    _load_dotenv()
    key = (os.environ.get("MISTRAL_API_KEY") or "").strip()
    if not key and sys.platform == "win32":
        import winreg
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as env:
                key = str(winreg.QueryValueEx(env, "MISTRAL_API_KEY")[0]).strip()
        except OSError:
            pass
    return key


def _transcribe(api_key: str, model: str, audio_path: Path) -> str:
    mark = uuid.uuid4().hex
    body = b"".join(
        f'--{mark}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'.encode()
        for name, value in (("model", model), ("language", "de")))
    mime = mimetypes.guess_type(audio_path.name)[0] or "audio/mpeg"
    body += (f'--{mark}\r\nContent-Disposition: form-data; name="file"; filename="clip{audio_path.suffix}"\r\n'
             f"Content-Type: {mime}\r\n\r\n").encode() + audio_path.read_bytes() + f"\r\n--{mark}--\r\n".encode()
    req = urllib.request.Request(MISTRAL_TRANSCRIBE_URL, data=body, method="POST", headers={
        "Authorization": f"Bearer {api_key}", "Content-Type": f"multipart/form-data; boundary={mark}"})
    with urllib.request.urlopen(req, timeout=60) as resp:
        return json.loads(resp.read().decode("utf-8"))["text"].strip()


def asr_check(audio_path: Path, expected_text: str) -> dict[str, Any]:
    """Zwei Modelle hören unabhängig zu. Ein Wort gilt erst als falsch, wenn beide es nicht hören."""
    if not audio_path.exists():
        return {"available": False, "error": f"Datei fehlt: {audio_path}"}
    api_key = _mistral_key()
    if not api_key:
        return {"available": False, "error": "MISTRAL_API_KEY ist nicht gesetzt (ASR-Check übersprungen)."}
    try:
        with ThreadPoolExecutor(len(ASR_MODELS)) as pool:
            heard = list(pool.map(lambda model: _transcribe(api_key, model, audio_path), ASR_MODELS))
    except urllib.error.HTTPError as e:
        detail = e.read().decode("utf-8", errors="replace").replace(api_key, "[REDACTED]")[:300]
        return {"available": False, "error": f"HTTP {e.code}: {detail}"}
    except (urllib.error.URLError, TimeoutError) as e:
        return {"available": False, "error": f"Mistral nicht erreichbar: {e}"}

    expected = _normalize_de(expected_text)
    results = [_misheard(expected, _normalize_de(text)) for text in heard]
    missing = [w for w in dict.fromkeys(expected) if all(w in result[0] for result in results)]
    extra = results[0][1] if all(result[1] for result in results) else []
    rates = [_word_error_rate(expected, _normalize_de(text)) for text in heard]
    best = rates.index(min(rates))
    return {
        "available": True,
        "expected": expected_text,
        "transcript": heard[best],
        "transcripts": dict(zip(ASR_MODELS, heard)),
        "wer": round(rates[best], 3),
        "ok": not missing and not extra,
        "missing_words": missing,
        "extra_words": extra,
    }


def _rel_href(target: Path, base_dir: Path) -> str:
    try:
        rel = os.path.relpath(target.resolve(), base_dir.resolve())
        return Path(rel).as_posix()
    except ValueError:
        return target.as_uri()


def _badge_html(status: str) -> str:
    cls = {"PASS": "pass", "WARN": "warn", "FAIL": "fail"}.get(status, "warn")
    return f'<span class="badge {cls}">{html.escape(status)}</span>'


def write_html_report(report: dict[str, Any], out_path: Path) -> None:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    base = out_path.parent
    videos_html = []
    for item in report.get("videos", []):
        p = Path(item["path"])
        sheet_html = ""
        if item.get("contact_sheet"):
            sh = _rel_href(Path(item["contact_sheet"]), base)
            sheet_html = f'<a href="{html.escape(sh)}" target="_blank"><img class="sheet" src="{html.escape(sh)}" alt="Contact-Sheet {html.escape(p.name)}"></a>'
        issues_html = "".join(
            f'<li class="iss {i["severity"].lower()}"><b>{html.escape(i["code"])}</b>: {html.escape(i["message"])}</li>'
            for i in item.get("issues", [])
        ) or '<li class="iss ok">Keine Befunde</li>'
        videos_html.append(f"""
        <article class="card">
          <header>
            <div><strong>{html.escape(item.get("label", p.name))}</strong> <code>{html.escape(p.name)}</code></div>
            {_badge_html(item["status"])}
          </header>
          <p class="meta">Dauer: {item.get("duration_s", "?")} s · {item.get("width", "?")}×{item.get("height", "?")} · {item.get("fps", "?")} fps · {html.escape(str(item.get("codec", "?")))} · {item.get("size_mb", "?")} MB · Tonspur: {"JA" if item.get("has_audio") else "nein"}</p>
          {sheet_html}
          <ul>{issues_html}</ul>
        </article>""")

    audios_html = []
    for item in report.get("audios", []):
        p = Path(item["path"])
        href = _rel_href(p, base)
        b = item.get("bands", {})
        issues_html = "".join(
            f'<li class="iss {i["severity"].lower()}"><b>{html.escape(i["code"])}</b>: {html.escape(i["message"])}</li>'
            for i in item.get("issues", [])
        ) or '<li class="iss ok">Keine Befunde</li>'
        audios_html.append(f"""
        <article class="card">
          <header>
            <div><strong>{html.escape(item.get("label", p.name))}</strong> <span class="role">{html.escape(item.get("role", ""))}</span> <code>{html.escape(p.name)}</code></div>
            {_badge_html(item["status"])}
          </header>
          <audio controls preload="none" src="{html.escape(href)}"></audio>
          <p class="meta">Dauer: {item.get("duration_s", "?")} s · {item.get("sample_rate", "?")} Hz ({html.escape(str(item.get("channels", "?")))}) · {item.get("lufs", "?")} LUFS{" (RMS)" if item.get("lufs_is_rms_fallback") else ""} · TP: {item.get("true_peak_dbtp", "?")} dBTP · Onset: {item.get("onset_ms", "?")} ms · Pause max: {item.get("max_pause_s", 0)} s</p>
          <p class="meta">Bänder: &lt;250 Hz: {b.get("low_lt_250", 0)}% · 250–1.5k: {b.get("mid_250_1500", 0)}% · 1.5–4k: {b.get("vox_1500_4000", 0)}% · &gt;4k: {b.get("hi_gt_4000", 0)}%</p>
          <ul>{issues_html}</ul>
        </article>""")

    s = report["summary"]
    doc = f"""<!doctype html>
<html lang="de">
<head>
<meta charset="utf-8">
<title>Space 2601AE · Story-Media-QA-Bericht</title>
<style>
  body {{ font: 14px/1.5 system-ui, "Segoe UI", sans-serif; background: #0f1115; color: #e8e2d8; margin: 0; padding: 24px; }}
  h1, h2 {{ font-weight: 600; color: #ffd08a; }}
  .summary {{ background: #191c24; padding: 12px 16px; border-radius: 6px; margin-bottom: 20px; border-left: 3px solid #e0a24c; }}
  .card {{ background: #171a22; border: 1px solid #2b3040; border-radius: 8px; padding: 14px 16px; margin-bottom: 14px; }}
  .card header {{ display: flex; justify-content: space-between; align-items: center; gap: 12px; margin-bottom: 8px; }}
  .meta {{ color: #aeb6c7; font-size: 12.5px; margin: 4px 0; }}
  .role {{ background: #262c3a; color: #d8c3a2; padding: 1px 6px; border-radius: 4px; font-size: 11px; text-transform: uppercase; }}
  code {{ color: #8ad6ff; font-size: 12px; }}
  audio {{ width: 100%; max-width: 520px; margin: 6px 0; }}
  img.sheet {{ width: 100%; max-width: 960px; border-radius: 4px; border: 1px solid #2b3040; margin: 8px 0; display: block; }}
  ul {{ margin: 6px 0 0 18px; padding: 0; }}
  .iss {{ font-size: 12.5px; margin: 2px 0; }}
  .iss.fail {{ color: #ff8e8e; }}
  .iss.warn {{ color: #ffd07a; }}
  .iss.ok {{ color: #8ce3a4; }}
  .badge {{ padding: 2px 8px; border-radius: 4px; font-size: 11px; font-weight: 700; letter-spacing: .06em; }}
  .badge.pass {{ background: #1d4d2f; color: #9df2b7; }}
  .badge.warn {{ background: #594114; color: #ffd88a; }}
  .badge.fail {{ background: #5c1f24; color: #ffa6ab; }}
</style>
</head>
<body>
<h1>Space 2601AE · Story-Media-QA-Bericht</h1>
<div class="summary">
  Stand: {html.escape(report["generated_at"])} · Gesamt: <b>{s["total"]}</b> · PASS: <b>{s["pass"]}</b> · WARN: <b>{s["warn"]}</b> · FAIL: <b>{s["fail"]}</b>
</div>
<h2>Videos ({len(report.get("videos", []))})</h2>
{''.join(videos_html) or '<p class="meta">Keine Videos geprüft.</p>'}
<h2>Audios ({len(report.get("audios", []))})</h2>
{''.join(audios_html) or '<p class="meta">Keine Audios geprüft.</p>'}
</body>
</html>
"""
    out_path.write_text(doc, encoding="utf-8")


def _print_summary(report: dict[str, Any]) -> None:
    if report.get("videos"):
        print("\n=== VIDEOS ===")
        for v in report["videos"]:
            codes = ", ".join(i["code"] for i in v["issues"]) or "ok"
            print(f"  [{v['status']:4s}] {Path(v['path']).name:32s} {v.get('duration_s', 0):5.2f}s  "
                  f"{v.get('width', 0)}x{v.get('height', 0)}  {v.get('fps', 0):4.1f}fps  "
                  f"{v.get('size_mb', 0):5.2f}MB  {codes}")
    if report.get("audios"):
        print("\n=== AUDIOS ===")
        for a in report["audios"]:
            codes = ", ".join(i["code"] for i in a["issues"]) or "ok"
            b = a.get("bands", {})
            print(f"  [{a['status']:4s}] {Path(a['path']).name:32s} {a['role']:8s} {a.get('duration_s', 0):5.2f}s  "
                  f"{a.get('lufs', 0):5.1f} LUFS  TP {a.get('true_peak_dbtp', 0):5.1f}  "
                  f"on {a.get('onset_ms', 0):5.0f}ms  <250:{b.get('low_lt_250', 0):4.1f}% >4k:{b.get('hi_gt_4000', 0):4.1f}%  {codes}")
    s = report["summary"]
    print(f"\nGesamt: {s['total']} | PASS: {s['pass']} | WARN: {s['warn']} | FAIL: {s['fail']}")


def main() -> int:
    ap = argparse.ArgumentParser(description="Story-Media-QA für Space 2601AE (Audio/Video/Contact-Sheets/ASR).")
    ap.add_argument("--audit-transition", action="store_true", help="Alle 4 Übergangs-Videos & 11 Übergangs-Audios prüfen.")
    ap.add_argument("--audio", nargs="*", help="Einzelne Audiodateien prüfen.")
    ap.add_argument("--video", nargs="*", help="Einzelne Videodateien prüfen.")
    ap.add_argument("--role", choices=["voice", "foley", "ui", "ambience", "music"], default="voice")
    ap.add_argument("--allow-short", action="store_true", help="Videos < 15.5 s ohne Warnung erlauben.")
    ap.add_argument("--no-sheets", action="store_true", help="Keine Contact-Sheets erzeugen.")
    ap.add_argument("--json", help="JSON-Bericht unter diesem Pfad speichern.")
    ap.add_argument("--html", help="HTML-Berichtspfad (Standard bei --audit-transition: artifacts/media-qa/report.html).")
    ap.add_argument("--strict", action="store_true", help="Exit-Code 1 bei FAIL (oder WARN falls streng).")
    ap.add_argument("--asr-check", help="Audio von zwei Voxtral-Modellen gegen --expected prüfen lassen.")
    ap.add_argument("--expected", default="", help="Soll-Text für --asr-check.")
    args = ap.parse_args()

    if args.asr_check:
        res = asr_check(Path(args.asr_check), args.expected)
        print(json.dumps(res, ensure_ascii=False, indent=2))
        if not res.get("available"):
            return 2
        return 0 if res.get("ok") else 1

    videos: list[dict[str, Any]] = []
    audios: list[dict[str, Any]] = []
    make_sheets = not args.no_sheets

    if args.audit_transition:
        for rel, allow_short, label in TRANSITION_VIDEOS:
            videos.append(analyze_video(ROOT / rel, allow_short=allow_short, make_sheet=make_sheets, label=label))
        for rel, role, label in TRANSITION_AUDIOS:
            audios.append(analyze_audio(ROOT / rel, role=role, label=label))
    else:
        for vp in (args.video or []):
            videos.append(analyze_video(Path(vp), allow_short=args.allow_short, make_sheet=make_sheets))
        for apath in (args.audio or []):
            audios.append(analyze_audio(Path(apath), role=args.role))

    if not videos and not audios:
        ap.print_help()
        return 0

    all_items = videos + audios
    report = {
        "schema_version": 1,
        "generated_at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "videos": videos,
        "audios": audios,
        "summary": {
            "total": len(all_items),
            "pass": sum(1 for i in all_items if i["status"] == "PASS"),
            "warn": sum(1 for i in all_items if i["status"] == "WARN"),
            "fail": sum(1 for i in all_items if i["status"] == "FAIL"),
        },
    }
    _print_summary(report)

    if args.json:
        jp = Path(args.json)
        jp.parent.mkdir(parents=True, exist_ok=True)
        jp.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"JSON: {jp}")

    html_target = Path(args.html) if args.html else (REPORT_HTML if args.audit_transition else None)
    if html_target:
        write_html_report(report, html_target)
        print(f"HTML: {html_target}")

    if args.strict and report["summary"]["fail"] > 0:
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
