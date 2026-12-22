#!/usr/bin/env python3
"""Gestagete Voice-Pipeline für Space 2601AE (Multi-Take, QA, Preview, Mastering, Promote).

Spiegelt den Workflow von tools/generate-sfx-elevenlabs.py für Stimmen und liest
tools/voice-bible.json. Schreibt NIEMALS direkt nach public/assets/sfx/, bis explizit
--select und --promote ausgeführt werden.

Beispiele:
  py tools/stage-voices.py --list
  py tools/stage-voices.py --dry-run --engine compare
  py tools/stage-voices.py --init-refs
  py tools/stage-voices.py --engine compare --takes 2 --only kestrel_wake_01_voss kestrel_wake_06_voss
  py tools/stage-voices.py --qa [--asr]
  py tools/stage-voices.py --html-preview
  py tools/stage-voices.py --select kestrel_wake_06_voss:voxtral_take_02
  py tools/stage-voices.py --promote --only kestrel_wake_06_voss
"""
from __future__ import annotations

import argparse
import base64
import html
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.error
import urllib.request
import wave
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

import numpy as np

for _stream in (sys.stdout, sys.stderr):
    if hasattr(_stream, "reconfigure"):
        _stream.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
BIBLE_FILE = ROOT / "tools" / "voice-bible.json"
LIVE_SFX_DIR = ROOT / "public" / "assets" / "sfx"
REFS_DIR = ROOT / "assets-src" / "voices" / "refs"
STAGING_DIR = ROOT / "artifacts" / "voices-staging"
TAKES_DIR = STAGING_DIR / "takes"
MANIFEST_FILE = STAGING_DIR / "manifest.json"
PREVIEW_HTML = STAGING_DIR / "preview.html"
FALLBACK_EL_KEY = Path(r"E:\Godot_Signal_Lost\signal_lost\tools\sfx\api_key.txt")

GEMINI_INTERACTIONS_URL = "https://generativelanguage.googleapis.com/v1beta/interactions"
GEMINI_TTS_MODEL = "gemini-3.8-flash-tts"
MISTRAL_SPEECH_URL = "https://api.mistral.ai/v1/audio/speech"
VOXTRAL_MODEL = "voxtral-mini-tts-3-0"
ELEVENLABS_TTS_URL = "https://api.elevenlabs.io/v1/text-to-speech"
ELEVENLABS_TTS_MODEL = "eleven_multilingual_v2"
ELEVENLABS_DEFAULT_VOICE = "onwK4e9ZLuTAKqWW03F9"  # Daniel (Fallback, konfigurierbar über ELEVENLABS_VOICE_ID)


def _ffmpeg_exe() -> str:
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError:
        sys.exit("ffmpeg nicht gefunden: auf den PATH legen oder `py -m pip install imageio-ffmpeg`.")


def _load_qa_module():
    spec = importlib.util.spec_from_file_location("story_media_qa", ROOT / "tools" / "story-media-qa.py")
    mod = importlib.util.module_from_spec(spec)
    assert spec and spec.loader
    spec.loader.exec_module(mod)
    return mod


def _load_bible() -> dict[str, Any]:
    return json.loads(BIBLE_FILE.read_text(encoding="utf-8"))


def _load_manifest() -> dict[str, Any]:
    if not MANIFEST_FILE.exists():
        return {"schema_version": 1, "items": {}}
    return json.loads(MANIFEST_FILE.read_text(encoding="utf-8"))


def _save_manifest(manifest: dict[str, Any]) -> None:
    STAGING_DIR.mkdir(parents=True, exist_ok=True)
    MANIFEST_FILE.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")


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


def _env_get(name: str) -> str:
    val = (os.environ.get(name) or "").strip()
    return val if val else _win_user_env(name)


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


def _env_keys() -> dict[str, str]:
    _load_dotenv()
    gemini = _env_get("GEMINI_API_KEY") or _env_get("GOOGLE_API_KEY")
    mistral = _env_get("MISTRAL_API_KEY")
    eleven = _env_get("ELEVENLABS_API_KEY") or _env_get("XI_API_KEY")
    if not eleven and FALLBACK_EL_KEY.exists():
        eleven = FALLBACK_EL_KEY.read_text(encoding="utf-8").strip()
    return {"gemini": gemini, "voxtral": mistral, "elevenlabs": eleven}


def _chars_by_id(bible: dict[str, Any]) -> dict[str, dict[str, Any]]:
    return {c["id"]: c for c in bible.get("characters", [])}


def _filter_clips(bible: dict[str, Any], only: list[str] | None) -> list[dict[str, Any]]:
    clips = list(bible.get("reference_clips", []))
    if not only:
        return clips
    return [c for c in clips if any(c["id"].startswith(p) or c["id"] == p for p in only)]


def _engines_for(engine_arg: str, keys: dict[str, str], allow_missing: bool) -> list[str]:
    if engine_arg == "compare":
        cands = ["gemini", "voxtral", "elevenlabs"]
        if allow_missing:
            return cands
        return [e for e in cands if keys.get(e)]
    return [engine_arg]


def _extract_audio_b64(data: dict[str, Any]) -> bytes | None:
    for container_key in ("steps", "outputs"):
        items = data.get(container_key)
        if not isinstance(items, list):
            continue
        for item in items:
            if not isinstance(item, dict):
                continue
            if item.get("type") == "audio" and item.get("data"):
                return base64.b64decode(item["data"])
            for part in item.get("content", []) or []:
                if isinstance(part, dict) and part.get("type") == "audio" and part.get("data"):
                    return base64.b64decode(part["data"])
    return None


def _write_wav(path: Path, raw: bytes, default_sr: int = 24000) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    if raw[:4] == b"RIFF":
        path.write_bytes(raw)
        return
    if raw[:3] == b"ID3" or raw[:2] == b"\xff\xfb":
        tmp_mp3 = path.with_suffix(".mp3")
        tmp_mp3.write_bytes(raw)
        subprocess.run(
            [_ffmpeg_exe(), "-y", "-v", "error", "-i", str(tmp_mp3),
             "-ar", str(default_sr), "-ac", "1", "-c:a", "pcm_s16le", str(path)],
            check=True,
        )
        tmp_mp3.unlink(missing_ok=True)
        return
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(default_sr)
        wf.writeframes(raw)


def _synth_gemini(api_key: str, char: dict[str, Any], clip: dict[str, Any]) -> bytes:
    text = clip.get("phonetic_text") or clip["text"]
    payload = {
        "model": GEMINI_TTS_MODEL,
        "input": [{
            "type": "user_input",
            "content": [{
                "type": "text",
                "text": text,
                "annotations": [{"type": "speech_metadata", "style": char["gemini_style"]}],
            }],
        }],
        "response_format": {"type": "audio"},
        "generation_config": {"speech_config": [{"voice": char["gemini_voice"]}]},
    }
    req = urllib.request.Request(
        GEMINI_INTERACTIONS_URL,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json", "x-goog-api-key": api_key},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=90) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    raw = _extract_audio_b64(data)
    if not raw:
        raise RuntimeError(f"Gemini TTS lieferte kein Audio: {list(data.keys())}")
    return raw


def _synth_voxtral(api_key: str, char: dict[str, Any], clip: dict[str, Any]) -> bytes:
    expr = min(float(clip.get("expressiveness", 2.0)), float(char.get("voxtral_expressiveness_max", 2.6)))
    payload: dict[str, Any] = {
        "model": VOXTRAL_MODEL,
        "input": clip.get("voxtral_input") or (clip.get("phonetic_text") or clip["text"]),
        "response_format": "wav",
        "expressiveness": expr,
    }
    ref_rel = char.get("voxtral_ref")
    if ref_rel and (ROOT / ref_rel).exists():
        payload["ref_audio"] = base64.b64encode((ROOT / ref_rel).read_bytes()).decode("ascii")
    elif char.get("voxtral_preset"):
        payload["voice_id"] = char["voxtral_preset"]
    else:
        raise FileNotFoundError(f"Clean-Ref fehlt für {char['id']}: {ref_rel} (erst --init-refs ausführen)")
    req = urllib.request.Request(
        MISTRAL_SPEECH_URL,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json", "Authorization": f"Bearer {api_key}"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=90) as resp:
        raw = resp.read()
        if raw[:4] == b"RIFF":
            return raw
        data = json.loads(raw.decode("utf-8"))
        b64 = data.get("audio_data") or data.get("audio")
        if not b64:
            raise RuntimeError(f"Voxtral TTS lieferte kein audio_data: {list(data.keys())}")
        return base64.b64decode(b64)


def _synth_elevenlabs(api_key: str, char: dict[str, Any], clip: dict[str, Any]) -> bytes:
    voice_id = (os.environ.get("ELEVENLABS_VOICE_ID") or char.get("elevenlabs_voice_id") or ELEVENLABS_DEFAULT_VOICE).strip()
    text = clip.get("phonetic_text") or clip["text"]
    payload = {
        "text": text,
        "model_id": ELEVENLABS_TTS_MODEL,
        "voice_settings": {"stability": 0.55, "similarity_boost": 0.78, "style": 0.15},
    }
    req = urllib.request.Request(
        f"{ELEVENLABS_TTS_URL}/{voice_id}?output_format=mp3_44100_128",
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json", "xi-api-key": api_key},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=90) as resp:
        return resp.read()


def cmd_list(bible: dict[str, Any], manifest: dict[str, Any]) -> int:
    print(f"Voice Bible: {BIBLE_FILE.relative_to(ROOT)} ({len(bible['characters'])} Figuren, {len(bible['reference_clips'])} Referenz-Clips)\n")
    print("Akustik-Profile:")
    for pid, pinfo in bible["acoustic_profiles"].items():
        print(f"  - {pid:16s} {pinfo['label']}")
    print("\nFiguren:")
    for c in bible["characters"]:
        ref_rel = c.get("voxtral_ref")
        ref_state = "preset:" + str(c["voxtral_preset"]) if not ref_rel else ("REF OK" if (ROOT / ref_rel).exists() else "ref fehlt")
        print(f"  {c['id']:10s} {c['name']:24s} {c['acoustic_profile']:16s} gemini={c['gemini_voice']:8s} {ref_state}")
    print("\nReferenz-Clips:")
    items = manifest.get("items", {})
    for clip in bible["reference_clips"]:
        cid = clip["id"]
        entry = items.get(cid, {})
        takes = entry.get("takes", {})
        sel = entry.get("selected") or "-"
        live = "LIVE" if (LIVE_SFX_DIR / f"{cid}.mp3").exists() else "----"
        print(f"  {cid:24s} [{live}] {c_short(clip['text'])}  (takes={len(takes)}, selected={sel})")
    return 0


def c_short(text: str, limit: int = 48) -> str:
    return text if len(text) <= limit else text[: limit - 1] + "…"


def cmd_init_refs(bible: dict[str, Any], force: bool) -> int:
    REFS_DIR.mkdir(parents=True, exist_ok=True)
    done: set[str] = set()
    created = 0
    for c in bible["characters"]:
        ref_rel = c.get("voxtral_ref")
        seed = c.get("seed_source")
        if not ref_rel or not seed or ref_rel in done:
            continue
        done.add(ref_rel)
        dst = ROOT / ref_rel
        if dst.exists() and not force:
            print(f"  SKIP {ref_rel} (Clean-Ref existiert bereits; --force zum Überschreiben)")
            continue
        src = ROOT / seed["file"]
        if not src.exists():
            print(f"  WARN {ref_rel}: Quelle fehlt ({seed['file']})")
            continue
        subprocess.run(
            [_ffmpeg_exe(), "-y", "-v", "error",
             "-ss", str(seed["start_s"]), "-t", str(seed["duration_s"]),
             "-i", str(src), "-ar", "24000", "-ac", "1", "-c:a", "pcm_s16le", str(dst)],
            check=True,
        )
        created += 1
        print(f"  OK   {ref_rel} ({seed['file']} @ {seed['start_s']}s +{seed['duration_s']}s)")
    print(f"Clean-Refs fertig: {created} neu erstellt.")
    return 0


def cmd_generate(bible: dict[str, Any], manifest: dict[str, Any], args: argparse.Namespace) -> int:
    keys = _env_keys()
    engines = _engines_for(args.engine, keys, allow_missing=args.dry_run)
    clips = _filter_clips(bible, args.only)
    chars = _chars_by_id(bible)

    if args.dry_run:
        print(f"DRY-RUN · Engines: {', '.join(engines)} · Takes pro Engine: {args.takes} · Clips: {len(clips)}")
        print("Key-Status:", {k: ("SET" if v else "unset") for k, v in keys.items()})
        for clip in clips:
            ch = chars[clip["character"]]
            for eng in engines:
                for t_idx in range(1, args.takes + 1):
                    out = TAKES_DIR / clip["id"] / f"{eng}_take_{t_idx:02d}.wav"
                    print(f"  plan: {out.relative_to(ROOT)}  [{ch['id']} / {eng}]  {c_short(clip['text'], 52)}")
        return 0

    if not engines:
        print("FEHLER: Keine passende API-Key-Umgebungsvariable gesetzt (GEMINI_API_KEY / MISTRAL_API_KEY / ELEVENLABS_API_KEY).", file=sys.stderr)
        return 2
    for eng in engines:
        if not keys.get(eng):
            print(f"FEHLER: Key für Engine '{eng}' fehlt.", file=sys.stderr)
            return 2

    items = manifest.setdefault("items", {})
    for clip in clips:
        cid = clip["id"]
        ch = chars[clip["character"]]
        entry = items.setdefault(cid, {"character": ch["id"], "text": clip["text"], "takes": {}, "selected": None})
        for eng in engines:
            for t_idx in range(1, args.takes + 1):
                tname = f"{eng}_take_{t_idx:02d}"
                out = TAKES_DIR / cid / f"{tname}.wav"
                if out.exists() and not args.force:
                    print(f"  SKIP {cid}:{tname} (existiert)")
                    continue
                if eng == "gemini":
                    raw = _synth_gemini(keys[eng], ch, clip)
                elif eng == "voxtral":
                    raw = _synth_voxtral(keys[eng], ch, clip)
                else:
                    raw = _synth_elevenlabs(keys[eng], ch, clip)
                _write_wav(out, raw)
                entry["takes"][tname] = {
                    "engine": eng,
                    "path": str(out.relative_to(ROOT).as_posix()),
                    "created_at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
                    "qa": None,
                }
                print(f"  OK   {cid}:{tname} -> {out.relative_to(ROOT)}")
    _save_manifest(manifest)
    return 0


def cmd_qa(bible: dict[str, Any], manifest: dict[str, Any], use_asr: bool) -> int:
    qa = _load_qa_module()
    items = manifest.get("items", {})
    checked = 0
    for cid, entry in items.items():
        for tname, tinfo in entry.get("takes", {}).items():
            p = ROOT / tinfo["path"]
            res = qa.analyze_audio(p, role="voice", label=f"{cid}:{tname}")
            if use_asr:
                res["asr"] = qa.asr_check(p, entry.get("text", ""))
            tinfo["qa"] = res
            checked += 1
            asr_info = ""
            if use_asr:
                heard = res["asr"]
                wrong = heard.get("missing_words", []) + heard.get("extra_words", [])
                asr_info = (f"  ASR FEHLT: {heard['error']}" if not heard["available"]
                            else "  Sprache ok" if heard["ok"] else f"  FALSCH GESPROCHEN: {', '.join(wrong)}")
            print(f"  [{res['status']:4s}] {cid}:{tname:18s} {res.get('duration_s', 0):5.2f}s  "
                  f"{res.get('lufs', 0):5.1f} LUFS  TP {res.get('true_peak_dbtp', 0):5.1f}{asr_info}")
    _save_manifest(manifest)
    print(f"QA abgeschlossen: {checked} Takes geprüft.")
    return 0


def _rel_href(target: Path, base_dir: Path) -> str:
    return Path(os.path.relpath(target.resolve(), base_dir.resolve())).as_posix()


def cmd_html_preview(bible: dict[str, Any], manifest: dict[str, Any]) -> int:
    STAGING_DIR.mkdir(parents=True, exist_ok=True)
    items = manifest.get("items", {})
    sections = []
    for clip in bible["reference_clips"]:
        cid = clip["id"]
        entry = items.get(cid, {})
        takes = entry.get("takes", {})
        sel = entry.get("selected")
        live_path = LIVE_SFX_DIR / f"{cid}.mp3"
        live_html = (
            f'<div class="row"><b>LIVE</b> <audio controls preload="none" src="{html.escape(_rel_href(live_path, STAGING_DIR))}"></audio></div>'
            if live_path.exists() else '<p class="meta">Keine Live-Datei.</p>'
        )
        take_rows = []
        for tname, tinfo in sorted(takes.items()):
            tp = ROOT / tinfo["path"]
            qa = tinfo.get("qa") or {}
            badge = qa.get("status", "NEU")
            cls = {"PASS": "pass", "WARN": "warn", "FAIL": "fail"}.get(badge, "new")
            star = " ★ GEWÄHLT" if sel == tname else ""
            asr_line = ""
            if qa.get("asr", {}).get("available"):
                asr_line = f' · WER {qa["asr"]["wer"]:.2f} („{html.escape(qa["asr"]["transcript"])}“)'
            take_rows.append(f"""
            <div class="row{' sel' if sel == tname else ''}">
              <div><code>{html.escape(tname)}</code> <span class="badge {cls}">{html.escape(badge)}</span>{star}</div>
              <audio controls preload="none" src="{html.escape(_rel_href(tp, STAGING_DIR))}"></audio>
              <div class="meta">Dauer {qa.get('duration_s', '?')} s · {qa.get('lufs', '?')} LUFS · TP {qa.get('true_peak_dbtp', '?')} dBTP{asr_line}</div>
              <div class="cmd">py tools/stage-voices.py --select {html.escape(cid)}:{html.escape(tname)}</div>
            </div>""")
        sections.append(f"""
        <section class="card">
          <h3>{html.escape(cid)} <span class="meta">({html.escape(clip['character'])})</span></h3>
          <p class="script">„{html.escape(clip['text'])}“</p>
          {f'<p class="meta">Hinweis: {html.escape(clip["notes"])}</p>' if clip.get("notes") else ''}
          {live_html}
          {''.join(take_rows) or '<p class="meta">Noch keine gestagten Takes vorhanden.</p>'}
        </section>""")

    doc = f"""<!doctype html>
<html lang="de"><head><meta charset="utf-8"><title>Space 2601AE · Voice-Staging-Vergleich</title>
<style>
  body {{ font: 14px/1.5 system-ui, "Segoe UI", sans-serif; background: #0f1115; color: #ece5da; margin: 0; padding: 24px; }}
  h1, h3 {{ color: #ffd08a; margin-top: 0; }}
  .card {{ background: #171a22; border: 1px solid #2b3040; border-radius: 8px; padding: 14px 16px; margin-bottom: 14px; }}
  .script {{ font-style: italic; color: #f6eedf; margin: 4px 0 8px; }}
  .meta {{ font-size: 12px; color: #a7b0c2; }}
  .row {{ border-top: 1px solid #252a36; padding: 8px 0; }}
  .row.sel {{ background: rgba(224, 162, 76, 0.08); padding: 8px; border-radius: 4px; }}
  .cmd {{ font: 11.5px Consolas, monospace; color: #8ad6ff; margin-top: 2px; }}
  audio {{ width: 100%; max-width: 520px; margin-top: 4px; display: block; }}
  .badge {{ padding: 1px 6px; border-radius: 4px; font-size: 11px; font-weight: 700; }}
  .badge.pass {{ background: #1d4d2f; color: #9df2b7; }}
  .badge.warn {{ background: #594114; color: #ffd88a; }}
  .badge.fail {{ background: #5c1f24; color: #ffa6ab; }}
  .badge.new {{ background: #2c3342; color: #cbd5e1; }}
</style></head><body>
<h1>Space 2601AE · Voice-Staging-Vergleich</h1>
{''.join(sections)}
</body></html>
"""
    PREVIEW_HTML.write_text(doc, encoding="utf-8")
    print(f"Preview geschrieben: {PREVIEW_HTML}")
    return 0


def cmd_select(manifest: dict[str, Any], spec: str) -> int:
    if ":" not in spec:
        print("FEHLER: Format ist <clip_id>:<take_name>", file=sys.stderr)
        return 2
    cid, tname = spec.split(":", 1)
    entry = manifest.get("items", {}).get(cid)
    if not entry or tname not in entry.get("takes", {}):
        print(f"FEHLER: Take '{spec}' nicht im Manifest gefunden.", file=sys.stderr)
        return 1
    entry["selected"] = tname
    _save_manifest(manifest)
    print(f"Ausgewählt: {cid} -> {tname}")
    return 0


def _master_voice_to_mp3(src: Path, dst: Path, cfg: dict[str, Any]) -> tuple[float, float, float]:
    sr = int(cfg.get("voice_sample_rate", 48000))
    hp_hz = max(90, int(cfg.get("voice_highpass_hz", 90)))
    target_lufs = float(cfg.get("voice_target_lufs", -18.0))
    tp_max = float(cfg.get("voice_true_peak_max_dbtp", -1.0))
    lead_s = float(cfg.get("voice_lead_pad_ms", 15)) / 1000.0
    trail_s = float(cfg.get("voice_trail_pad_ms", 40)) / 1000.0
    ff = _ffmpeg_exe()

    def decode_with(af: str) -> np.ndarray:
        raw = subprocess.run(
            [ff, "-v", "error", "-i", str(src), "-af", af,
             "-f", "f32le", "-ac", "1", "-ar", str(sr), "-"],
            capture_output=True, check=True,
        ).stdout
        return np.frombuffer(raw, dtype=np.float32).copy()

    x = decode_with(f"highpass=f={hp_hz}:poles=2")
    # Prüfe Energie < 250 Hz; dröhnt ein tiefer Bariton (> 58 %), sanft bei 155 Hz ausdünnen.
    af_parts = [f"highpass=f={hp_hz}:poles=2"]
    if len(x) > 0:
        spec = np.abs(np.fft.rfft(x)) ** 2
        freqs = np.fft.rfftfreq(len(x), 1.0 / sr)
        low_share = float(np.sum(spec[freqs < 250.0]) / (np.sum(spec) + 1e-12))
        if low_share > 0.58:
            dip_db = -6.0 if low_share > 0.70 else -4.2
            af_parts.append(f"equalizer=f=155:t=q:w=1.0:g={dip_db:.1f}")
    # Sanfte Broadcast-Kompression + True-Peak-Schutz, damit einzelne Plosive nicht -18 LUFS blockieren.
    af_parts.append("acompressor=threshold=-26dB:ratio=3.2:attack=6:release=110:makeup=3dB")
    af_parts.append("alimiter=limit=0.82:attack=3:release=40:level=disabled")
    x = decode_with(",".join(af_parts))
    on = np.flatnonzero(np.abs(x) > 10.0 ** (-44.0 / 20.0))
    if len(on) > 0:
        start = max(0, int(on[0]) - int(lead_s * sr))
        end = min(len(x), int(on[-1]) + int(trail_s * sr))
        x = x[start:end].copy()
    fin = min(len(x), int(0.008 * sr))
    fout = min(len(x), int(0.025 * sr))
    if fin > 0:
        x[:fin] *= np.linspace(0.0, 1.0, fin, dtype=np.float32)
    if fout > 0:
        x[-fout:] *= np.linspace(1.0, 0.0, fout, dtype=np.float32)

    qa = _load_qa_module()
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
        for _ in range(4):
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
    dur_s = len(x) / float(sr)
    return round(dur_s, 2), round(out_lufs, 1), round(out_tp, 1)


def cmd_master_existing(bible: dict[str, Any], only: list[str] | None) -> int:
    cfg = bible.get("mastering", {})
    backup_dir = ROOT / "assets-src" / "voices" / "backup"
    backup_dir.mkdir(parents=True, exist_ok=True)
    clips = _filter_clips(bible, only)
    for clip in clips:
        cid = clip["id"]
        live = LIVE_SFX_DIR / f"{cid}.mp3"
        bkp = backup_dir / f"{cid}.mp3"
        if not bkp.exists():
            if not live.exists():
                print(f"  WARN {cid}.mp3 fehlt (weder Backup noch Live)")
                continue
            shutil.copyfile(live, bkp)
        dur_s, lufs, tp = _master_voice_to_mp3(bkp, live, cfg)
        print(f"  MASTERED {cid}.mp3  Voice = {dur_s:.2f} s  {lufs:.1f} LUFS  TP {tp:.1f} dBTP")
    return 0


def cmd_promote(bible: dict[str, Any], manifest: dict[str, Any], only: list[str] | None) -> int:
    cfg = bible.get("mastering", {})
    items = manifest.get("items", {})
    targets = [cid for cid in items if not only or any(cid.startswith(p) or cid == p for p in only)]
    promoted = 0
    for cid in targets:
        entry = items[cid]
        sel = entry.get("selected")
        if not sel:
            print(f"  SKIP {cid} (kein Take gewählt — erst --select)")
            continue
        src = ROOT / entry["takes"][sel]["path"]
        dst = LIVE_SFX_DIR / f"{cid}.mp3"
        dur_s, lufs, tp = _master_voice_to_mp3(src, dst, cfg)
        entry["promoted"] = {
            "take": sel,
            "target": str(dst.relative_to(ROOT).as_posix()),
            "duration_s": dur_s,
            "lufs": lufs,
            "true_peak_dbtp": tp,
            "at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        }
        promoted += 1
        print(f"  PROMOTED {cid}.mp3  ({sel})  Voice = {dur_s:.2f} s  {lufs:.1f} LUFS  TP {tp:.1f} dBTP")
    _save_manifest(manifest)
    print(f"Promotion fertig: {promoted} Datei(en) nach public/assets/sfx/ gemastert.")
    return 0


def main() -> int:
    ap = argparse.ArgumentParser(description="Gestagete Voice-Pipeline für Space 2601AE.")
    ap.add_argument("--list", action="store_true", help="Voice Bible & Staging-Status anzeigen (0 Credits).")
    ap.add_argument("--dry-run", action="store_true", help="Geplante Generierungen anzeigen (0 Credits).")
    ap.add_argument("--init-refs", action="store_true", help="Unveränderliche 24-kHz-Clean-Refs anlegen.")
    ap.add_argument("--engine", choices=["gemini", "voxtral", "elevenlabs", "compare"], default="compare")
    ap.add_argument("--takes", type=int, default=2, help="Anzahl Takes pro Engine (Standard: 2).")
    ap.add_argument("--only", nargs="*", help="Nur bestimmte Clip-IDs (Präfix oder exakt).")
    ap.add_argument("--qa", action="store_true", help="Alle gestagten Takes mit story-media-qa.py prüfen.")
    ap.add_argument("--asr", action="store_true", help="Zusätzlich ASR-Wortcheck bei --qa ausführen.")
    ap.add_argument("--html-preview", action="store_true", help="Vergleichsseite artifacts/voices-staging/preview.html erzeugen.")
    ap.add_argument("--select", help="Gewinner-Take wählen (<clip_id>:<take_name>).")
    ap.add_argument("--promote", action="store_true", help="Gewählten Take mastern (-18 LUFS, 48 kHz) und nach public/assets/sfx/ schreiben.")
    ap.add_argument("--master-existing", action="store_true", help="Bestehende Live-MP3s (mit Backup) auf -18 LUFS / 48 kHz / 90 Hz HPF mastern.")
    ap.add_argument("--force", action="store_true", help="Vorhandene Takes/Refs überschreiben.")
    args = ap.parse_args()

    bible = _load_bible()
    manifest = _load_manifest()

    if args.list:
        return cmd_list(bible, manifest)
    if args.init_refs:
        return cmd_init_refs(bible, args.force)
    if args.select:
        return cmd_select(manifest, args.select)
    if args.qa:
        return cmd_qa(bible, manifest, args.asr)
    if args.html_preview:
        return cmd_html_preview(bible, manifest)
    if args.promote:
        return cmd_promote(bible, manifest, args.only)
    if args.master_existing:
        return cmd_master_existing(bible, args.only)
    if args.dry_run or args.only or args.engine:
        return cmd_generate(bible, manifest, args)
    ap.print_help()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
