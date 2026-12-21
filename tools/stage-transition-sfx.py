#!/usr/bin/env python3
"""Gestagete Erzeugung der 6 Übergangs-SFX über ElevenLabs Sound Effects v3.

Schreibt Kandidaten-Takes nach artifacts/sfx-transition/takes/<stem>/take_XX.mp3
und verändert weder public/assets/sfx/ noch assets-src/sfx/prologue/.

Aufruf:
  py tools/stage-transition-sfx.py --takes 2
  py tools/stage-transition-sfx.py --takes 2 --only kestrel_sfx_hatch
  py tools/stage-transition-sfx.py --dry-run
"""
from __future__ import annotations

import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

for _stream in (sys.stdout, sys.stderr):
    if hasattr(_stream, "reconfigure"):
        _stream.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
TAKES_DIR = ROOT / "artifacts" / "sfx-transition" / "takes"
FALLBACK_KEY_FILE = Path(r"E:\Godot_Signal_Lost\signal_lost\tools\sfx\api_key.txt")
API_URL = "https://api.elevenlabs.io/v1/sound-generation?output_format=mp3_44100_128"
MODEL_ID = "eleven_text_to_sound_v3"

# (filename, duration_s, prompt_influence, prompt)
CLIPS: list[tuple[str, float, float, str]] = [
    ("kestrel_sfx_hatch.mp3", 3.4, 0.65,
     "Heavy pressurized spacecraft escape pod hatch forced open with steel crowbar right at start: immediate heavy low-bass metallic leverage crack and seal break, followed by sustained loud cold pressurized cryo-gas decompression hiss (0.4-2.0s), then heavy rusted steel hatch lid swinging open with solid damped mechanical thud, grounded hard sci-fi foley, no music, no voice"),
    ("kestrel_sfx_scan_line.mp3", 0.5, 0.70,
     "Warm lo-fi vintage analog hardware scanner telemetry readout, crisp dry mechanical relay click followed by a brief low-pitched warm muffled amber CRT tone around 700 Hz, strictly warm midrange only, no shrill high frequency chirp, no whistle, no music, no voice"),
    ("kestrel_sfx_stamp.mp3", 0.9, 0.68,
     "Heavy industrial metal transponder module sliding and clicking solidly into a dark steel bulkhead port right at start, crisp two-stage mechanical latch lock and heavy relay engagement followed by a brief warm low-mid amber power-up hum, grounded industrial hardware foley, no music, no voice"),
    ("kestrel_amb_dock2.mp3", 26.0, 0.60,
     "Atmospheric spacious industrial asteroid mining-depot hangar ambience, gentle distant air circulation, faint warm sodium-lamp hum, delicate occasional echoing condensation water droplets, subtle far-off metallic hall resonance and airy spatial depth, balanced midrange and subtle crisp air, NOT a heavy bass rumble, zero speech, no music"),
    ("kestrel_sfx_locker.mp3", 1.4, 0.65,
     "Quiet grounded foley of a dented rusted steel industrial wall locker latch unclicking and steel door creaking slowly open inside a dim metal hangar, subtle and natural, no music, no voice"),
    ("kestrel_sfx_yard.mp3", 3.2, 0.60,
     "Quiet spacious industrial hangar air opening out onto a large dark salvage yard, soft echoing metallic hall drafts and very faint distant electric arc-welder sparks crackling softly far away, grounded hard sci-fi ambience transition, zero speech, no music"),
]


def _load_key() -> str:
    for env_name in ("ELEVENLABS_API_KEY", "XI_API_KEY"):
        val = (os.environ.get(env_name) or "").strip()
        if val:
            return val
    if FALLBACK_KEY_FILE.exists():
        val = FALLBACK_KEY_FILE.read_text(encoding="utf-8").strip()
        if val:
            return val
    return ""


def _generate(api_key: str, text: str, duration_s: float, influence: float) -> bytes:
    body = json.dumps({
        "text": text,
        "model_id": MODEL_ID,
        "duration_seconds": duration_s,
        "prompt_influence": influence,
    }).encode("utf-8")
    for attempt in range(5):
        req = urllib.request.Request(
            API_URL,
            data=body,
            headers={"Content-Type": "application/json", "xi-api-key": api_key},
            method="POST",
        )
        try:
            with urllib.request.urlopen(req, timeout=90) as resp:
                return resp.read()
        except urllib.error.HTTPError as e:
            detail = e.read().decode("utf-8", errors="replace").replace(api_key, "[REDACTED]")[:400]
            if e.code in (429, 500, 502, 503) and attempt < 4:
                wait = min(30.0, 3.0 * (2 ** attempt))
                print(f"  retry in {wait:.0f}s (HTTP {e.code}: {detail})", file=sys.stderr, flush=True)
                time.sleep(wait)
                continue
            raise RuntimeError(f"ElevenLabs HTTP {e.code}: {detail}") from None
    raise RuntimeError("ElevenLabs failed after retries")


def main() -> int:
    ap = argparse.ArgumentParser(description="Stage transition SFX candidates via ElevenLabs v3.")
    ap.add_argument("--takes", type=int, default=2)
    ap.add_argument("--only", nargs="*")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--pace", type=float, default=0.6)
    args = ap.parse_args()

    selected = [c for c in CLIPS if not args.only or any(c[0].startswith(p) for p in args.only)]
    if args.dry_run:
        for fname, dur, infl, prompt in selected:
            print(f"  {fname:28s} {dur:4.1f}s infl={infl:.2f} x{args.takes}  {prompt[:70]}")
        return 0

    key = _load_key()
    if not key:
        print("FEHLER: ELEVENLABS_API_KEY nicht gefunden.", file=sys.stderr)
        return 2

    for fname, dur, infl, prompt in selected:
        stem = Path(fname).stem
        out_dir = TAKES_DIR / stem
        out_dir.mkdir(parents=True, exist_ok=True)
        for i in range(1, args.takes + 1):
            out = out_dir / f"take_{i:02d}.mp3"
            if out.exists() and not args.force:
                print(f"  SKIP {out.relative_to(ROOT)}")
                continue
            data = _generate(key, prompt, dur, infl)
            out.write_bytes(data)
            print(f"  OK   {out.relative_to(ROOT)} ({len(data) / 1024:.1f} KB)", flush=True)
            if args.pace > 0:
                time.sleep(args.pace)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
