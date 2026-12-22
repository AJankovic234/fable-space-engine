"""Staged ElevenLabs Sound Effects v3 pipeline for Space 2601AE.

Generates candidate takes from tools/sfx-catalog-elevenlabs.json into
artifacts/sfx-elevenlabs/takes/<id>/take_XX.mp3 WITHOUT touching any live file
in public/assets/sfx/ or src/Engine/Audio/Sound.fs until you explicitly run --promote.

Usage examples:
  # List full catalog & staged take status (offline, 0 credits)
  py tools/generate-sfx-elevenlabs.py --list

  # Preview what would be generated (offline, 0 credits)
  py tools/generate-sfx-elevenlabs.py --dry-run
  py tools/generate-sfx-elevenlabs.py --category weapons --new-only --dry-run

  # Generate 2 candidate takes for new weapon SFX into staging
  py tools/generate-sfx-elevenlabs.py --category weapons --new-only --takes 2

  # Build side-by-side audition HTML page (live vs staged takes)
  py tools/generate-sfx-elevenlabs.py --html-preview

  # Pick winning take and explicitly promote into public/assets/sfx/
  py tools/generate-sfx-elevenlabs.py --select beam_charge:2
  py tools/generate-sfx-elevenlabs.py --promote --only beam_charge
"""

from __future__ import annotations

import argparse
import hashlib
import html
import json
import os
import shutil
import subprocess
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

for stream in (sys.stdout, sys.stderr):
    if hasattr(stream, "reconfigure"):
        stream.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
CATALOG_FILE = Path(__file__).resolve().parent / "sfx-catalog-elevenlabs.json"
LIVE_SFX_DIR = ROOT / "public" / "assets" / "sfx"
STAGING_DIR = ROOT / "artifacts" / "sfx-elevenlabs"
TAKES_DIR = STAGING_DIR / "takes"
MANIFEST_FILE = STAGING_DIR / "manifest.json"
PREVIEW_HTML = STAGING_DIR / "preview.html"

DEFAULT_MODEL = "eleven_text_to_sound_v3"
DEFAULT_OUTPUT_FORMAT = "mp3_44100_128"
API_URL_BASE = "https://api.elevenlabs.io/v1/sound-generation"
FALLBACK_KEY_FILE = Path(r"E:\Godot_Signal_Lost\signal_lost\tools\sfx\api_key.txt")


def _load_key() -> tuple[str, str]:
    for env_name in ("ELEVENLABS_API_KEY", "XI_API_KEY"):
        val = (os.environ.get(env_name) or "").strip()
        if val:
            return val, f"env:{env_name}"
    if FALLBACK_KEY_FILE.exists():
        val = FALLBACK_KEY_FILE.read_text(encoding="utf-8").strip()
        if val:
            return val, str(FALLBACK_KEY_FILE)
    return "", "missing"


def _sanitize(text: str, key: str) -> str:
    return text.replace(key, "[REDACTED]") if key else text


def _load_catalog() -> dict[str, Any]:
    data = json.loads(CATALOG_FILE.read_text(encoding="utf-8"))
    seen: set[str] = set()
    for entry in data.get("entries", []):
        eid = entry["id"]
        if eid in seen:
            raise ValueError(f"Duplicate catalog id: {eid}")
        seen.add(eid)
        for field in ("category", "target_file", "status", "duration_seconds", "prompt_influence", "prompt"):
            if field not in entry:
                raise ValueError(f"Entry '{eid}' missing field '{field}'")
        dur = float(entry["duration_seconds"])
        if not (0.5 <= dur <= 30.0):
            raise ValueError(f"Entry '{eid}' duration {dur} out of [0.5, 30.0]")
        infl = float(entry["prompt_influence"])
        if not (0.0 <= infl <= 1.0):
            raise ValueError(f"Entry '{eid}' prompt_influence {infl} out of [0.0, 1.0]")
    return data


def _load_manifest() -> dict[str, Any]:
    if not MANIFEST_FILE.exists():
        return {"schema_version": 1, "items": {}}
    return json.loads(MANIFEST_FILE.read_text(encoding="utf-8"))


def _save_manifest(manifest: dict[str, Any]) -> None:
    STAGING_DIR.mkdir(parents=True, exist_ok=True)
    tmp = MANIFEST_FILE.with_suffix(".tmp")
    tmp.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    os.replace(tmp, MANIFEST_FILE)


def _entry_fingerprint(entry: dict[str, Any], model_id: str, output_format: str) -> str:
    payload = {
        "model_id": model_id,
        "output_format": output_format,
        "prompt": entry["prompt"],
        "duration_seconds": entry["duration_seconds"],
        "prompt_influence": entry["prompt_influence"],
        "loop": bool(entry.get("loop", False)),
    }
    raw = json.dumps(payload, sort_keys=True, ensure_ascii=False, separators=(",", ":"))
    return hashlib.sha256(raw.encode("utf-8")).hexdigest()[:16]


def _filter_entries(entries: list[dict[str, Any]], args: argparse.Namespace) -> list[dict[str, Any]]:
    result = entries
    if args.category:
        cats = set(args.category)
        result = [e for e in result if e["category"] in cats]
    if args.only:
        prefixes = tuple(args.only)
        result = [e for e in result if e["id"].startswith(prefixes) or e["id"] in args.only]
    if args.new_only:
        result = [e for e in result if e["status"] == "new_system"]
    if args.existing_only:
        result = [e for e in result if e["status"] == "existing"]
    return result


def _ffmpeg_exe() -> str:
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError as exc:
        raise RuntimeError(
            "Promoting to .ogg requires ffmpeg (install ffmpeg or run: py -m pip install imageio-ffmpeg)"
        ) from exc


def _call_elevenlabs(
    api_key: str,
    model_id: str,
    output_format: str,
    entry: dict[str, Any],
) -> bytes:
    url = f"{API_URL_BASE}?output_format={output_format}"
    payload: dict[str, Any] = {
        "text": entry["prompt"],
        "model_id": model_id,
        "duration_seconds": float(entry["duration_seconds"]),
        "prompt_influence": float(entry["prompt_influence"]),
    }
    if entry.get("loop"):
        payload["loop"] = True
    body = json.dumps(payload).encode("utf-8")
    for attempt in range(5):
        req = urllib.request.Request(
            url,
            data=body,
            headers={
                "Content-Type": "application/json",
                "xi-api-key": api_key,
            },
            method="POST",
        )
        try:
            with urllib.request.urlopen(req, timeout=90) as resp:
                return resp.read()
        except urllib.error.HTTPError as err:
            detail = _sanitize(err.read().decode("utf-8", errors="replace")[:600], api_key)
            if err.code in (429, 500, 502, 503) and attempt < 4:
                wait = min(45.0, 4.0 * (2 ** attempt))
                print(f"  retrying in {wait:.0f}s (HTTP {err.code}: {detail})", file=sys.stderr, flush=True)
                time.sleep(wait)
                continue
            raise RuntimeError(f"ElevenLabs HTTP {err.code} for '{entry['id']}': {detail}") from None
    raise RuntimeError(f"ElevenLabs failed after retries for '{entry['id']}'")


def cmd_list(entries: list[dict[str, Any]], manifest: dict[str, Any]) -> None:
    grouped: dict[str, list[dict[str, Any]]] = {}
    for entry in entries:
        grouped.setdefault(entry["category"], []).append(entry)

    items = manifest.get("items", {})
    total_dur = 0.0
    total_new = 0
    print(f"Catalog: {CATALOG_FILE.relative_to(ROOT)} ({len(entries)} entries, {len(grouped)} categories)")
    for cat, cat_entries in grouped.items():
        print(f"\n[{cat}] ({len(cat_entries)})")
        for e in cat_entries:
            st = items.get(e["id"], {})
            takes = st.get("takes", [])
            sel = st.get("selected")
            loop_tag = " loop" if e.get("loop") else "     "
            status_tag = "NEW " if e["status"] == "new_system" else "REPL"
            sel_info = f"takes={len(takes)}" + (f" sel={sel}" if sel else "")
            if e["status"] == "new_system":
                total_new += 1
            total_dur += float(e["duration_seconds"])
            print(f"  {e['id']:20s} {status_tag} {e['duration_seconds']:4.1f}s{loop_tag} -> {e['target_file']:30s} {sel_info}")
    print(f"\nSummary: {len(entries)} sounds ({total_new} new_system, {len(entries) - total_new} existing), {total_dur:.1f} s total (1 take each).")


def cmd_select(selectors: list[str], entries_by_id: dict[str, dict[str, Any]], manifest: dict[str, Any]) -> None:
    items = manifest.setdefault("items", {})
    for spec in selectors:
        if ":" not in spec:
            raise ValueError(f"Invalid --select format '{spec}' (expected id:take_number)")
        sid, take_str = spec.split(":", 1)
        if sid not in entries_by_id:
            raise ValueError(f"Unknown sound id '{sid}'")
        take_num = int(take_str)
        rec = items.get(sid)
        if not rec or not any(t["take"] == take_num for t in rec.get("takes", [])):
            raise ValueError(f"Take {take_num} not found for '{sid}' in {MANIFEST_FILE}")
        rec["selected"] = take_num
        print(f"Selected {sid}: take_{take_num:02d}")
    _save_manifest(manifest)


def cmd_html_preview(entries: list[dict[str, Any]], manifest: dict[str, Any]) -> None:
    STAGING_DIR.mkdir(parents=True, exist_ok=True)
    items = manifest.get("items", {})
    rows: list[str] = []
    for e in entries:
        sid = e["id"]
        rec = items.get(sid, {})
        takes = rec.get("takes", [])
        selected = rec.get("selected")
        live_path = LIVE_SFX_DIR / e["target_file"]
        live_cell = (
            f'<audio controls preload="none" src="../../public/assets/sfx/{html.escape(e["target_file"])}"></audio>'
            if live_path.exists()
            else '<span class="muted">missing / new</span>'
        )
        if takes:
            take_html = []
            for t in takes:
                mark = " ★" if t["take"] == selected else ""
                rel = f"takes/{html.escape(sid)}/{html.escape(Path(t['path']).name)}"
                take_html.append(
                    f'<div class="take"><span>take_{t["take"]:02d}{mark}</span>'
                    f'<audio controls preload="none" src="{rel}"></audio></div>'
                )
            staged_cell = "".join(take_html)
        else:
            staged_cell = '<span class="muted">not generated yet</span>'
        rows.append(
            f"<tr><td><b>{html.escape(sid)}</b><br><small>{html.escape(e['category'])} · {e['duration_seconds']:.1f}s"
            f"{' · loop' if e.get('loop') else ''}</small></td>"
            f"<td>{html.escape(e['target_file'])}<br><small>{html.escape(e.get('notes', ''))}</small></td>"
            f"<td>{live_cell}</td><td>{staged_cell}</td></tr>"
        )
    doc = f"""<!doctype html>
<html lang="de"><head><meta charset="utf-8"><title>Space 2601AE · ElevenLabs SFX Audition</title>
<style>
body{{font-family:system-ui,sans-serif;background:#0e1217;color:#dbe4ee;margin:24px}}
h1{{font-size:20px;margin:0 0 6px}} p{{color:#8da0b5;font-size:13px;margin:0 0 18px}}
table{{width:100%;border-collapse:collapse;font-size:13px}}
th,td{{border-bottom:1px solid #222b36;padding:10px 8px;text-align:left;vertical-align:middle}}
th{{color:#8da0b5;font-weight:600;background:#141a22}}
audio{{height:30px;width:210px}} .take{{display:flex;align-items:center;gap:8px;margin:3px 0}}
.muted{{color:#5d6c7d;font-style:italic}} small{{color:#7e90a4}}
</style></head><body>
<h1>Space 2601AE — ElevenLabs SFX v3 Staging Audition</h1>
<p>Aktualisiert: {datetime.now(timezone.utc).strftime('%Y-%m-%d %H:%M UTC')} · Links Live-Dateien (<code>public/assets/sfx/</code>), rechts Staging-Takes (<code>artifacts/sfx-elevenlabs/takes/</code>).</p>
<table><thead><tr><th>ID</th><th>Ziel &amp; Notiz</th><th>Live</th><th>ElevenLabs Takes</th></tr></thead>
<tbody>{''.join(rows)}</tbody></table></body></html>
"""
    PREVIEW_HTML.write_text(doc, encoding="utf-8")
    print(f"Wrote preview page: {PREVIEW_HTML.relative_to(ROOT)}")


def cmd_promote(entries: list[dict[str, Any]], manifest: dict[str, Any], dry_run: bool) -> None:
    items = manifest.get("items", {})
    promoted = 0
    for e in entries:
        sid = e["id"]
        rec = items.get(sid)
        if not rec or not rec.get("takes"):
            continue
        takes = rec["takes"]
        sel = rec.get("selected")
        chosen = next((t for t in takes if t["take"] == sel), takes[-1])
        src = ROOT / chosen["path"]
        if not src.exists():
            print(f"  MISSING {sid}: {src}")
            continue
        dst = LIVE_SFX_DIR / e["target_file"]
        if dry_run:
            action = "transcode->ogg" if dst.suffix.lower() == ".ogg" else "copy"
            print(f"  DRY  {sid:20s} take_{chosen['take']:02d} --({action})--> public/assets/sfx/{e['target_file']}")
            promoted += 1
            continue
        dst.parent.mkdir(parents=True, exist_ok=True)
        if dst.suffix.lower() == ".ogg":
            cmd = [
                _ffmpeg_exe(), "-y", "-loglevel", "error",
                "-i", str(src), "-c:a", "libvorbis", "-q:a", "5", str(dst),
            ]
            r = subprocess.run(cmd, capture_output=True, text=True)
            if r.returncode != 0:
                raise RuntimeError(f"OGG transcode failed for {sid}: {r.stderr.strip()}")
        else:
            shutil.copy2(src, dst)
        print(f"  PROMOTED {sid:20s} take_{chosen['take']:02d} -> public/assets/sfx/{e['target_file']}")
        promoted += 1
    if promoted == 0:
        print("No staged takes available to promote for the selected filter.")


def cmd_generate(
    entries: list[dict[str, Any]],
    manifest: dict[str, Any],
    args: argparse.Namespace,
    model_id: str,
    output_format: str,
    api_key: str,
    key_src: str,
) -> None:
    takes_count = max(1, min(6, args.takes))
    total_sec = sum(float(e["duration_seconds"]) * takes_count for e in entries)
    print(
        f"ElevenLabs SFX v3 staging run: {len(entries)} sound(s) x {takes_count} take(s) "
        f"= {len(entries) * takes_count} file(s), {total_sec:.1f} s audio "
        f"(model={model_id}, key={key_src if api_key else 'MISSING'})"
    )
    if args.dry_run:
        for e in entries:
            loop_tag = " [loop]" if e.get("loop") else ""
            print(f"  {e['id']:20s} [{e['category']:16s}] {e['duration_seconds']:4.1f}s{loop_tag:7s} -> {e['target_file']}")
        print(f"\nDry run only: 0 API calls made, 0 files written. Staging target: {STAGING_DIR.relative_to(ROOT)}")
        return
    if not api_key:
        raise SystemExit(
            "ERROR: No ElevenLabs API key found. Set ELEVENLABS_API_KEY or ensure "
            f"{FALLBACK_KEY_FILE} exists."
        )

    items = manifest.setdefault("items", {})
    for idx, e in enumerate(entries, 1):
        sid = e["id"]
        fp = _entry_fingerprint(e, model_id, output_format)
        rec = items.setdefault(sid, {"target_file": e["target_file"], "takes": [], "selected": None})
        existing_same_fp = [t for t in rec["takes"] if t.get("fingerprint") == fp]
        if existing_same_fp and not args.force and len(existing_same_fp) >= takes_count:
            print(f"  [{idx:02d}/{len(entries):02d}] SKIP {sid:20s} (already have {len(existing_same_fp)} matching take(s))")
            continue
        out_dir = TAKES_DIR / sid
        out_dir.mkdir(parents=True, exist_ok=True)
        next_num = max((t["take"] for t in rec["takes"]), default=0) + 1
        needed = takes_count if args.force else (takes_count - len(existing_same_fp))
        for _ in range(needed):
            data = _call_elevenlabs(api_key, model_id, output_format, e)
            out_path = out_dir / f"take_{next_num:02d}.mp3"
            out_path.write_bytes(data)
            rel_path = out_path.relative_to(ROOT).as_posix()
            rec["takes"].append({
                "take": next_num,
                "path": rel_path,
                "bytes": len(data),
                "model": model_id,
                "fingerprint": fp,
                "created_utc": datetime.now(timezone.utc).isoformat(timespec="seconds"),
            })
            if rec.get("selected") is None:
                rec["selected"] = next_num
            _save_manifest(manifest)
            print(
                f"  [{idx:02d}/{len(entries):02d}] OK   {sid:20s} take_{next_num:02d}.mp3 "
                f"({len(data) / 1024:.1f} KB)",
                flush=True,
            )
            next_num += 1
            if args.pace > 0:
                time.sleep(args.pace)


def main() -> int:
    ap = argparse.ArgumentParser(description="Staged ElevenLabs SFX v3 generator for Space 2601AE (does not modify live audio unless --promote is passed).")
    ap.add_argument("--list", action="store_true", help="Print full catalog grouped by category")
    ap.add_argument("--dry-run", action="store_true", help="Preview generation or promotion without API calls or writes")
    ap.add_argument("--category", nargs="*", help="Filter by category name(s)")
    ap.add_argument("--only", nargs="*", help="Filter by sound id or prefix")
    ap.add_argument("--new-only", action="store_true", help="Only entries with status 'new_system'")
    ap.add_argument("--existing-only", action="store_true", help="Only entries with status 'existing'")
    ap.add_argument("--takes", type=int, default=1, help="Candidate takes per sound (1..6, default: 1)")
    ap.add_argument("--force", action="store_true", help="Render additional takes even if matching fingerprint exists")
    ap.add_argument("--select", nargs="*", metavar="ID:TAKE", help="Select preferred take in manifest.json")
    ap.add_argument("--html-preview", action="store_true", help="Write artifacts/sfx-elevenlabs/preview.html audition page")
    ap.add_argument("--promote", action="store_true", help="Copy/transcode selected takes into public/assets/sfx/")
    ap.add_argument("--model", default=None, help=f"Override ElevenLabs SFX model (default: {DEFAULT_MODEL})")
    ap.add_argument("--pace", type=float, default=0.4, help="Delay in seconds between API requests (default: 0.4)")
    args = ap.parse_args()

    catalog = _load_catalog()
    model_id = args.model or catalog.get("default_model", DEFAULT_MODEL)
    output_format = catalog.get("output_format", DEFAULT_OUTPUT_FORMAT)
    all_entries: list[dict[str, Any]] = catalog["entries"]
    entries_by_id = {e["id"]: e for e in all_entries}
    selected = _filter_entries(all_entries, args)
    manifest = _load_manifest()

    if args.list:
        cmd_list(selected, manifest)
        return 0
    if args.select:
        cmd_select(args.select, entries_by_id, manifest)
        if not (args.promote or args.html_preview):
            return 0
    if args.html_preview:
        cmd_html_preview(all_entries, manifest)
        if not args.promote and not args.dry_run:
            return 0
    if args.promote:
        cmd_promote(selected, manifest, args.dry_run)
        return 0

    api_key, key_src = _load_key()
    cmd_generate(selected, manifest, args, model_id, output_format, api_key, key_src)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
