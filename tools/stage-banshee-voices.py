#!/usr/bin/env python3
"""Gestagete Erzeugung der 4 Banshee-Prolog-Aufnahmen (VOXTRAL_AUFTRAG_BANSHEE.md).

Erzeugt Kandidaten-Takes ausschließlich unter artifacts/voices-staging/takes/<Clip-ID>/
und verändert public/assets/sfx/ erst durch explizites --promote.

Beispiele:
  py tools/stage-banshee-voices.py --generate
  py tools/stage-banshee-voices.py --qa --asr
  py tools/stage-banshee-voices.py --preview
  py tools/stage-banshee-voices.py --promote prolog_00_banshee_online:enceladus_take_01 ...
"""
from __future__ import annotations

import argparse
import html
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

import numpy as np

for _stream in (sys.stdout, sys.stderr):
    if hasattr(_stream, "reconfigure"):
        _stream.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
TAKES_DIR = ROOT / "artifacts" / "voices-staging" / "takes"
BACKUP_DIR = ROOT / "assets-src" / "voices" / "backup"
LIVE_SFX_DIR = ROOT / "public" / "assets" / "sfx"
PREVIEW_HTML = ROOT / "artifacts" / "voices-staging" / "banshee-preview.html"

CLIPS_EXPECTED = {
    "prolog_00_banshee_online": "Banshee online.",
    "prolog_07_beryllium_wing": (
        "Hier Silex — Abfangjäger auf Achse zwei! Hey, Banshee — keine Ahnung, von welchem Dock du kommst, "
        "aber du fliegst sauber! Allez, bleib an meinem Flügel — allein fressen die uns!"
    ),
    "prolog_16b_beryllium_trapped": (
        "Nein, nein, nein… Druckabfall im Cockpit, Steuerung klemmt! Ich komm hier nicht mehr raus… "
        "Mon dieu, mein Schub ist tot! Banshee — dreh ab, ich zieh die Staffel auf mich…"
    ),
    "prolog_18_beryllium_lost": (
        "Merian ist weg! Alles was noch fliegt — raus hier! Banshee, bitte — lauf! Hinter dir, die schalten alle auf dich—"
    ),
}

BANSHEE_GEMINI_VOICES = ["Enceladus", "Iapetus"]
BANSHEE_STYLE = (
    "Deep, close, quiet, calm male stealth pilot speaking into a dry encrypted cockpit mic in crisp German. "
    "Pronounce Banshee as 'Bän-schi' with stress on the first syllable, followed by a brief quiet breath pause, "
    "then 'online' with a calm falling pitch. Total duration around 1.8 seconds, zero melodrama, zero radio static."
)


def _load_mod(name: str, rel: str):
    spec = importlib.util.spec_from_file_location(name, ROOT / rel)
    mod = importlib.util.module_from_spec(spec)
    assert spec and spec.loader
    spec.loader.exec_module(mod)
    return mod


def _win_user_env(name: str) -> str:
    if sys.platform != "win32":
        return ""
    try:
        import winreg
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as key:
            val, _ = winreg.QueryValueEx(key, name)
            return str(val or "").strip()
    except OSError:
        return ""


def _load_env() -> dict[str, str]:
    env_file = ROOT / ".env"
    if env_file.exists():
        for line in env_file.read_text(encoding="utf-8", errors="replace").splitlines():
            s = line.strip()
            if s and not s.startswith("#") and "=" in s:
                k, v = s.split("=", 1)
                os.environ.setdefault(k.strip(), v.strip().strip('"').strip("'"))
    gemini = (os.environ.get("GEMINI_API_KEY") or _win_user_env("GEMINI_API_KEY")).strip()
    mistral = (os.environ.get("MISTRAL_API_KEY") or _win_user_env("MISTRAL_API_KEY")).strip()
    return {"gemini": gemini, "mistral": mistral}


def _write_wav(path: Path, raw: bytes, sr: int = 24000) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    if raw[:4] == b"RIFF":
        path.write_bytes(raw)
        return
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(raw)


def _ffmpeg_exe() -> str:
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    import imageio_ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def cmd_generate(force: bool) -> int:
    keys = _load_env()
    if not keys["gemini"]:
        raise SystemExit("GEMINI_API_KEY fehlt (.env prüfen).")
    if not keys["mistral"]:
        raise SystemExit("MISTRAL_API_KEY fehlt.")

    pm = _load_mod("prologue_media", "tools/generate-prologue-media.py")

    # 1) prolog_00_banshee_online (neue tiefe Stimme, 2x Enceladus + 2x Iapetus)
    b_dir = TAKES_DIR / "prolog_00_banshee_online"
    b_dir.mkdir(parents=True, exist_ok=True)
    for voice in BANSHEE_GEMINI_VOICES:
        for t in (1, 2):
            out = b_dir / f"{voice.lower()}_take_{t:02d}.wav"
            if out.exists() and not force:
                print(f"  SKIP {out.relative_to(ROOT)}")
                continue
            raw = pm._call_tts(keys["gemini"], pm.DEFAULT_TTS_MODEL, voice, BANSHEE_STYLE, "Banshee online.")
            _write_wav(out, raw, sr=24000)
            print(f"  OK   {out.relative_to(ROOT)} ({out.stat().st_size / 1024:.1f} KB)", flush=True)

    # 2) Claires 3 Zeilen aus VOXTRAL_CLIPS (je 2 Takes, identische Presets & DSP-Flags)
    claire_ids = [
        "prolog_07_beryllium_wing",
        "prolog_16b_beryllium_trapped",
        "prolog_18_beryllium_lost",
    ]
    vmap = {c[0]: c for c in pm.VOXTRAL_CLIPS}
    for idx, cid in enumerate(claire_ids, 1):
        _stem, vspec, text_input, expr, flag_str = vmap[cid]
        assert vspec[0] == "preset", f"Expected preset for {cid}"
        flags = {f.strip() for f in flag_str.split(",") if f.strip()}
        c_dir = TAKES_DIR / cid
        c_dir.mkdir(parents=True, exist_ok=True)
        for t in (1, 2):
            out = c_dir / f"voxtral_take_{t:02d}.wav"
            if out.exists() and not force:
                print(f"  SKIP {out.relative_to(ROOT)}")
                continue
            raw = pm._call_voxtral_tts(keys["mistral"], pm.DEFAULT_VOXTRAL_MODEL, text_input, expr, voice_id=vspec[1])
            processed = pm._process_voice_wav(raw, flags, seed=260200 + idx * 10 + t)
            _write_wav(out, processed, sr=24000)
            print(f"  OK   {out.relative_to(ROOT)} ({vspec[1]}, flags={flag_str}, {out.stat().st_size / 1024:.1f} KB)", flush=True)
    return 0


def cmd_qa(use_asr: bool) -> int:
    _load_env()
    qa = _load_mod("story_media_qa", "tools/story-media-qa.py")
    rows = []
    for cid, expected in CLIPS_EXPECTED.items():
        c_dir = TAKES_DIR / cid
        if not c_dir.exists():
            continue
        print(f"\n=== {cid} ===")
        for wav in sorted(c_dir.glob("*.wav")):
            res = qa.analyze_audio(wav, role="voice", label=f"{cid}:{wav.stem}")
            if use_asr:
                res["asr"] = qa.asr_check(wav, expected)
            b = res.get("bands", {})
            codes = ",".join(i["code"] for i in res["issues"]) or "ok"
            asr_str = ""
            if use_asr and res.get("asr", {}).get("available"):
                asr_str = f'  WER={res["asr"]["wer"]:.2f} "{res["asr"]["transcript"]}"'
            print(f'  [{res["status"]:4s}] {wav.name:24s} dur={res["duration_s"]:5.2f}s  '
                  f'lufs={res["lufs"]:5.1f}  tp={res["true_peak_dbtp"]:5.1f}  on={res["onset_ms"]:4.0f}ms  '
                  f'<250:{b["low_lt_250"]:4.1f}%  {codes}{asr_str}')
            rows.append((cid, wav, res))

    # Kurzes HTML-Preview schreiben
    sections = []
    for cid, expected in CLIPS_EXPECTED.items():
        c_dir = TAKES_DIR / cid
        if not c_dir.exists():
            continue
        cards = []
        for c, wav, res in rows:
            if c != cid:
                continue
            rel = Path(os.path.relpath(wav.resolve(), PREVIEW_HTML.parent.resolve())).as_posix()
            asr_line = ""
            if res.get("asr", {}).get("available"):
                asr_line = f' · WER {res["asr"]["wer"]:.2f}: „{html.escape(res["asr"]["transcript"])}“'
            cards.append(f"""
            <div class="row">
              <div><code>{html.escape(wav.name)}</code> <b>[{html.escape(res['status'])}]</b> · {res['duration_s']:.2f} s · {res['lufs']:.1f} LUFS · TP {res['true_peak_dbtp']:.1f}{asr_line}</div>
              <audio controls preload="none" src="{html.escape(rel)}"></audio>
            </div>""")
        sections.append(f'<section class="card"><h3>{html.escape(cid)}</h3><p><i>„{html.escape(expected)}“</i></p>{"".join(cards)}</section>')
    PREVIEW_HTML.write_text(
        '<!doctype html><html lang="de"><head><meta charset="utf-8"><title>Banshee Staging Preview</title>'
        '<style>body{font:14px/1.5 system-ui,sans-serif;background:#0f1115;color:#ece5da;padding:24px}'
        '.card{background:#171a22;border:1px solid #2b3040;border-radius:8px;padding:14px;margin-bottom:14px}'
        'h3{color:#ffd08a;margin-top:0}.row{border-top:1px solid #252a36;padding:8px 0}audio{width:100%;max-width:520px}</style></head>'
        f'<body><h1>Banshee Prolog · Staging-Hörvergleich</h1>{"".join(sections)}</body></html>',
        encoding="utf-8",
    )
    print(f"\nPreview: {PREVIEW_HTML}")
    return 0


def _master_banshee_clip(src: Path, dst: Path, is_cutoff: bool, is_banshee_online: bool) -> tuple[float, float, float]:
    """Mastert auf 48 kHz mono, -18.0 LUFS, TP <= -1.0 dBTP; bewahrt cutoff-Rauschabriss."""
    sr = 48000
    ff = _ffmpeg_exe()
    qa = _load_mod("story_media_qa", "tools/story-media-qa.py")

    def decode_with(af: str) -> np.ndarray:
        raw = subprocess.run(
            [ff, "-v", "error", "-i", str(src), "-af", af,
             "-f", "f32le", "-ac", "1", "-ar", str(sr), "-"],
            capture_output=True, check=True,
        ).stdout
        return np.frombuffer(raw, dtype=np.float32).copy()

    x0 = decode_with("highpass=f=85:poles=2")
    af_parts = ["highpass=f=85:poles=2"]
    if len(x0) > 0:
        spec = np.abs(np.fft.rfft(x0)) ** 2
        freqs = np.fft.rfftfreq(len(x0), 1.0 / sr)
        low_share = float(np.sum(spec[freqs < 250.0]) / (np.sum(spec) + 1e-12))
        if low_share > 0.58:
            dip = -5.5 if low_share > 0.70 else -3.8
            af_parts.append(f"equalizer=f=155:t=q:w=1.0:g={dip:.1f}")
    if is_banshee_online:
        # Tief & nah, ruhig komprimiert, ohne Bass-Dröhnen
        af_parts.append("acompressor=threshold=-25dB:ratio=3.0:attack=6:release=110:makeup=3dB")
    else:
        af_parts.append("acompressor=threshold=-24dB:ratio=2.8:attack=6:release=100:makeup=2dB")
    af_parts.append("alimiter=limit=0.84:attack=3:release=40:level=disabled")
    x = decode_with(",".join(af_parts))

    on = np.flatnonzero(np.abs(x) > 10.0 ** (-44.0 / 20.0))
    if len(on) > 0:
        start = max(0, int(on[0]) - int(0.015 * sr))
        if is_cutoff:
            # Harten VHF-Static-Abriss am Ende NICHT trimmen oder weich ausblenden!
            end = len(x)
        else:
            end = min(len(x), int(on[-1]) + int(0.045 * sr))
        x = x[start:end].copy()

    fin = min(len(x), int(0.006 * sr))
    if fin > 0:
        x[:fin] *= np.linspace(0.0, 1.0, fin, dtype=np.float32)
    if not is_cutoff:
        fout = min(len(x), int(0.025 * sr))
        if fout > 0:
            x[-fout:] *= np.linspace(1.0, 0.0, fout, dtype=np.float32)

    target_lufs = -18.0
    tp_max = -1.0
    with tempfile.TemporaryDirectory() as tmp:
        stage_wav = Path(tmp) / "stage.wav"
        pcm = (np.clip(x, -1.0, 1.0) * 32767.0).astype("<i2")
        with wave.open(str(stage_wav), "wb") as wf:
            wf.setnchannels(1)
            wf.setsampwidth(2)
            wf.setframerate(sr)
            wf.writeframes(pcm.tobytes())
        lufs, tp = qa._measure_ebur128(stage_wav)
        if lufs is None:
            lufs = float(20.0 * np.log10(np.sqrt(np.mean(x * x) + 1e-12)))
        if tp is None or tp == float("-inf"):
            tp = float(20.0 * np.log10(max(float(np.max(np.abs(x))), 1e-9)))
        gain = min(target_lufs - lufs, tp_max - tp)
        tmp_mp3 = Path(tmp) / dst.name
        out_lufs, out_tp = lufs, tp
        for _ in range(5):
            subprocess.run(
                [ff, "-v", "error", "-y", "-i", str(stage_wav), "-af", f"volume={gain:.2f}dB",
                 "-ac", "1", "-ar", str(sr), "-c:a", "libmp3lame", "-q:a", "3",
                 "-map_metadata", "-1", str(tmp_mp3)],
                check=True,
            )
            ol, otp = qa._measure_ebur128(tmp_mp3)
            out_lufs = ol if ol is not None else out_lufs
            out_tp = otp if (otp is not None and otp != float("-inf")) else out_tp
            if out_tp <= tp_max + 0.05:
                break
            gain -= (out_tp - tp_max + 0.1)
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(tmp_mp3, dst)
    return round(len(x) / float(sr), 2), round(out_lufs, 1), round(out_tp, 1)


def cmd_promote(selections: list[str]) -> int:
    BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    for spec in selections:
        cid, tname = spec.split(":", 1)
        src = TAKES_DIR / cid / (tname if tname.endswith(".wav") else f"{tname}.wav")
        if not src.exists():
            raise FileNotFoundError(src)
        dst = LIVE_SFX_DIR / f"{cid}.mp3"
        bkp = BACKUP_DIR / f"{cid}.mp3"
        if dst.exists() and not bkp.exists():
            shutil.copyfile(dst, bkp)
        dur, lufs, tp = _master_banshee_clip(
            src,
            dst,
            is_cutoff=(cid == "prolog_18_beryllium_lost"),
            is_banshee_online=(cid == "prolog_00_banshee_online"),
        )
        print(f"  PROMOTED {dst.name:34s} <- {src.name:22s}  {dur:5.2f} s  {lufs:5.1f} LUFS  TP {tp:5.1f} dBTP")
    return 0


def main() -> int:
    ap = argparse.ArgumentParser(description="Stage Banshee prologue voices.")
    ap.add_argument("--generate", action="store_true")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--qa", action="store_true")
    ap.add_argument("--asr", action="store_true")
    ap.add_argument("--promote", nargs="*", help="List of <clip_id>:<take_name>")
    args = ap.parse_args()

    if args.generate:
        cmd_generate(args.force)
    if args.qa:
        cmd_qa(args.asr)
    if args.promote:
        cmd_promote(args.promote)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
