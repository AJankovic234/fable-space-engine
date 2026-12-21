#!/usr/bin/env python3
"""Mastering der Schussgeräusche für die Bordwaffen der Spielerschiffe.

Liest die Rohdateien aus assets-src/sfx/weapons/ (ElevenLabs-Takes, ausgewählt mit
generate-sfx-elevenlabs.py --select) und schreibt spielfertige Dateien nach
public/assets/sfx/.

Pro Datei:
  * Hochpass 25 Hz
  * Ausschnitt ab `start` mit höchstens `length` Sekunden. Waffen feuern alle 0,09 bis
    0,23 s, ein langer Ausklang würde sich stapeln. Beim Repetierer liefert ElevenLabs
    eine ganze Salve, der Ausschnitt nimmt nur den ersten Schuss.
  * 2 ms Einblendung, Ausblendung (cos²) über `fade` Millisekunden
  * Pegel wie die Bordkanone (laser_player.mp3): gleicher K-gewichteter Effektivwert
    über die ersten 200 ms, plus `offset` dB. Häufig feuernde Waffen liegen darunter,
    schwere darüber.
  * Spitzen per Limiter auf -1 dBFS, MP3 48 kHz wie im Prolog-Mastering

Aufruf:  py tools/master-weapon-sfx.py           (alle)
         py tools/master-weapon-sfx.py rail      (nur Dateien, die den Text enthalten)
         py tools/master-weapon-sfx.py --check   (nur messen)
"""
from __future__ import annotations

import argparse
import importlib.util
import subprocess
import tempfile
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
RAW_DIR = ROOT / "assets-src" / "sfx" / "weapons"
OUT_DIR = ROOT / "public" / "assets" / "sfx"
REFERENCE = OUT_DIR / "laser_player.mp3"
WINDOW = 0.2
K_WEIGHT = "highpass=f=38:poles=2,highshelf=f=1500:g=4"

_spec = importlib.util.spec_from_file_location("prologue_master", ROOT / "tools" / "master-prologue-sfx.py")
_prologue = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(_prologue)
FF, SR, decode, write_wav, is_mono = _prologue.FF, _prologue.SR, _prologue.decode, _prologue.write_wav, _prologue.is_mono

# Datei -> (Start in s, Länge in s, Ausblendung in ms, Pegel zur Bordkanone in dB, Rolle)
SPEC: dict[str, tuple[float, float, int, float, str]] = {
    "weapon_focus.mp3":    (0.000, 0.38, 150,  0.0, "Impulsfokus: gläsernes Singen, feuert alle 0,13 s"),
    "weapon_repeater.mp3": (0.000, 0.105, 20, -3.0, "Repetierer: erster Schuss der Salve, feuert alle 0,09 s"),
    "weapon_plasma.mp3":   (0.000, 0.60, 220,  1.5, "Plasmakanone: tiefer Schub, feuert alle 0,19 s"),
    "weapon_scatter.mp3":  (0.000, 0.42, 160,  0.5, "Streulaser: breites Krachen, vier Bolzen je Salve"),
    "weapon_cryo.mp3":     (0.000, 0.30,  90, -2.0, "Kryo-Disruptor: Eisknistern, sehr hell, daher leiser"),
    "weapon_rail.mp3":     (0.008, 0.50, 200,  1.0, "Phasen-Railgun: elektrisches Reißen, feuert alle 0,23 s"),
}


def loudness(x: np.ndarray) -> float:
    """K-gewichteter Effektivwert der ersten 200 ms in dBFS."""
    with tempfile.TemporaryDirectory() as tmp:
        wav = Path(tmp) / "x.wav"
        write_wav(wav, x)
        y = decode(wav, K_WEIGHT)
    y = y[: int(WINDOW * SR)]
    return float(20 * np.log10(np.sqrt(np.mean(y ** 2)) + 1e-12))


def cut(x: np.ndarray, start: float, length: float, fade_ms: int) -> np.ndarray:
    y = x[int(start * SR): int((start + length) * SR)].copy()
    fin = min(len(y), int(0.002 * SR))
    y[:fin] *= np.linspace(0.0, 1.0, fin, dtype=np.float32)[:, None]
    fout = min(len(y) // 2, int(fade_ms / 1000 * SR))
    if fout > 0:
        y[-fout:] *= (np.cos(np.linspace(0.0, np.pi / 2, fout, dtype=np.float32)) ** 2)[:, None]
    return y


def encode(src: Path, dst: Path, gain_db: float, mono: bool) -> None:
    subprocess.run(
        [FF, "-v", "error", "-y", "-i", str(src),
         "-af", f"volume={gain_db:.2f}dB,alimiter=limit=0.84:attack=0.5:release=20:level=disabled",
         "-ac", "1" if mono else "2", "-ar", str(SR), "-c:a", "libmp3lame", "-q:a", "4",
         "-map_metadata", "-1", str(dst)],
        check=True)


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("only", nargs="?", default="")
    ap.add_argument("--check", action="store_true")
    args = ap.parse_args()
    reference = loudness(decode(REFERENCE))
    print(f"Bezug laser_player.mp3: {reference:.1f} dBFS (K, erste {WINDOW * 1000:.0f} ms)")
    for name, (start, length, fade, offset, role) in SPEC.items():
        if args.only not in name:
            continue
        raw = RAW_DIR / name
        if not raw.exists():
            print(f"  fehlt  {raw.relative_to(ROOT)}")
            continue
        y = cut(decode(raw, "highpass=f=25:poles=2"), start, length, fade)
        gain = reference + offset - loudness(y)
        mono = is_mono(y)
        print(f"  {name:<20} {len(y) / SR:.3f} s  {gain:+5.1f} dB  {'mono' if mono else 'stereo'}  {role}")
        if args.check:
            continue
        with tempfile.TemporaryDirectory() as tmp:
            wav = Path(tmp) / "cut.wav"
            write_wav(wav, y)
            encode(wav, OUT_DIR / name, gain, mono)
        out = decode(OUT_DIR / name)
        print(f"  {'':<20} -> {loudness(out):.1f} dBFS, Spitze {20 * np.log10(np.max(np.abs(out)) + 1e-12):.1f} dBFS")


if __name__ == "__main__":
    main()
