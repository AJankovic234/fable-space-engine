#!/usr/bin/env python3
"""Montiert Film B (public/assets/intro/prolog-02c-stack-innen.mp4) aus echten Prolog-Frames.

Verwendet 100 % echte 1080p-Frames aus prolog-02b-spurenvernichtung.mp4 (Cockpit) und
prolog-01b-hinterhalt.mp4 (Schlacht-Erinnerungsfetzen), gegradet als überbelichtete,
entsättigte Erinnerungsblitze mit feinen Cyan-Rissen, Glitch-Abrissen synchron zu
prolog_sfx_stack_memory.mp3 (0,94 / 1,48 / 2,02 s), horizontalem Cyan-Reißverschluss
(2,10-4,78 s) und klinischem Versiegelungs-Blitz exakt bei 4,80 s in reines Schwarz.

Ausgabe: 1920x1080, 24 fps, H.264, yuv420p, stumm (-an), +faststart, exakt 8,00 s (192 Frames).
Kosten: 0 € (rein lokal mit numpy + ffmpeg).
"""
from __future__ import annotations

import shutil
import subprocess
import sys
from pathlib import Path

import numpy as np

for _stream in (sys.stdout, sys.stderr):
    if hasattr(_stream, "reconfigure"):
        _stream.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
COCKPIT_SRC = ROOT / "public" / "assets" / "intro" / "prolog-02b-spurenvernichtung.mp4"
BATTLE_SRC = ROOT / "public" / "assets" / "intro" / "prolog-01b-hinterhalt.mp4"
BACKUP_DIR = ROOT / "assets-src" / "intro" / "_prev"
OUT_MP4 = ROOT / "public" / "assets" / "intro" / "prolog-02c-stack-innen.mp4"

W, H = 1920, 1080
FPS = 24
TOTAL_FRAMES = 192  # 8.00 s


def ffmpeg_exe() -> str:
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except ImportError:
        sys.exit("ffmpeg nicht gefunden: auf den PATH legen oder `py -m pip install imageio-ffmpeg`.")


FF = ffmpeg_exe()


def load_frames(src: Path, start_s: float, count: int, zoom: float = 1.0) -> np.ndarray:
    """Liest `count` Frames als uint8 (count, H, W, 3) RGB."""
    vf_parts = []
    if zoom > 1.001:
        zw = int(round(W * zoom))
        zh = int(round(H * zoom))
        vf_parts.append(f"scale={zw}:{zh},crop={W}:{H}")
    else:
        vf_parts.append(f"scale={W}:{H}")
    vf_parts.append(f"fps={FPS}")
    raw = subprocess.run(
        [FF, "-v", "error", "-ss", f"{start_s:.3f}", "-i", str(src),
         "-vf", ",".join(vf_parts), "-frames:v", str(count),
         "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
        capture_output=True, check=True,
    ).stdout
    frame_bytes = W * H * 3
    got = len(raw) // frame_bytes
    if got == 0:
        raise RuntimeError(f"Keine Frames aus {src} @ {start_s}s gelesen.")
    arr = np.frombuffer(raw[: got * frame_bytes], dtype=np.uint8).reshape(got, H, W, 3).copy()
    if got < count:
        pad = np.repeat(arr[-1:], count - got, axis=0)
        arr = np.concatenate([arr, pad], axis=0)
    return arr


def build_crack_mask(rng: np.random.Generator, count: int) -> np.ndarray:
    """Erzeugt feine, scharfe, verzweigte Cyan-Risslinien als float32-Maske (H, W) in [0, 1]."""
    mask = np.zeros((H, W), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W]
    for _ in range(count):
        x = float(rng.uniform(W * 0.08, W * 0.92))
        y = float(rng.uniform(H * 0.08, H * 0.92))
        ang = float(rng.uniform(-0.8, 0.8)) + (np.pi if rng.random() < 0.5 else 0.0)
        steps = int(rng.integers(45, 95))
        step_len = float(rng.uniform(9.0, 18.0))
        pts = [(x, y)]
        for _s in range(steps):
            ang += float(rng.uniform(-0.35, 0.35))
            x += np.cos(ang) * step_len
            y += np.sin(ang) * step_len
            if x < 0 or x >= W or y < 0 or y >= H:
                break
            pts.append((x, y))
        for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
            n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
            xs = np.clip(np.round(np.linspace(x0, x1, n)).astype(np.int32), 0, W - 1)
            ys = np.clip(np.round(np.linspace(y0, y1, n)).astype(np.int32), 0, H - 1)
            mask[ys, xs] = 1.0
            if rng.random() < 0.7:
                mask[np.clip(ys + 1, 0, H - 1), xs] = np.maximum(mask[np.clip(ys + 1, 0, H - 1), xs], 0.55)
    # Leichter horizontaler/vertikaler Halo um die Risse (rein über numpy-Shifts)
    glow = (
        0.22 * np.roll(mask, 2, axis=0) + 0.22 * np.roll(mask, -2, axis=0)
        + 0.22 * np.roll(mask, 2, axis=1) + 0.22 * np.roll(mask, -2, axis=1)
        + 0.14 * np.roll(mask, 5, axis=0) + 0.14 * np.roll(mask, -5, axis=0)
        + 0.14 * np.roll(mask, 5, axis=1) + 0.14 * np.roll(mask, -5, axis=1)
    )
    return np.clip(mask + glow * 0.65, 0.0, 1.0)


def memory_grade(frame: np.ndarray, rng: np.random.Generator, exposure: float, crack: np.ndarray,
                 crack_strength: float, glitch_tear: bool = False) -> np.ndarray:
    f = frame.astype(np.float32) / 255.0
    lum = 0.299 * f[..., 0] + 0.587 * f[..., 1] + 0.114 * f[..., 2]
    # Stark entsättigt, überbelichtet, kühl-klinisch getönt
    gray = lum[..., None]
    f = f * 0.22 + gray * 0.78
    f = np.clip((f - 0.18) * exposure + 0.12, 0.0, 1.0)
    f[..., 0] *= 0.88
    f[..., 1] *= 0.99
    f[..., 2] = np.clip(f[..., 2] * 1.12 + 0.02, 0.0, 1.0)
    # Feines analoges Korn
    grain = rng.normal(0.0, 0.032, (H, W, 1)).astype(np.float32)
    f = np.clip(f + grain, 0.0, 1.0)
    # Cyan-Risse
    if crack_strength > 0.0:
        cm = (crack * crack_strength)[..., None]
        cyan = np.array([0.14, 0.89, 1.0], dtype=np.float32)
        f = np.clip(f * (1.0 - cm * 0.35) + cyan * cm * 1.15, 0.0, 1.0)
    # Glitch-Abriss (synchron zu prolog_sfx_stack_memory.mp3)
    if glitch_tear:
        for _ in range(14):
            y0 = int(rng.integers(0, H - 16))
            bh = int(rng.integers(8, 46))
            shift = int(rng.integers(-90, 90))
            f[y0:y0 + bh] = np.roll(f[y0:y0 + bh], shift, axis=1)
        f = np.clip(f * 0.65 + np.array([0.08, 0.62, 0.78], dtype=np.float32) * 0.28, 0.0, 1.0)
    return f


def cockpit_grade(frame: np.ndarray, vignette: np.ndarray) -> np.ndarray:
    f = frame.astype(np.float32) / 255.0
    f *= vignette[..., None]
    f[..., 0] *= 0.76
    f[..., 1] *= 0.96
    f[..., 2] = np.clip(f[..., 2] * 1.10 + 0.01, 0.0, 1.0)
    return np.clip(f, 0.0, 1.0)


def main() -> int:
    if not COCKPIT_SRC.exists() or not BATTLE_SRC.exists():
        raise SystemExit("Quellvideos fehlen (prolog-02b oder prolog-01b).")

    if OUT_MP4.exists():
        BACKUP_DIR.mkdir(parents=True, exist_ok=True)
        bkp = BACKUP_DIR / OUT_MP4.name
        if not bkp.exists():
            shutil.copyfile(OUT_MP4, bkp)

    rng = np.random.default_rng(260120)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    ny = (yy - H * 0.5) / (H * 0.5)
    nx = (xx - W * 0.5) / (W * 0.5)
    rad = np.sqrt(nx * nx * 0.8 + ny * ny)
    vignette = np.clip(1.05 - 0.52 * (rad ** 1.8), 0.35, 1.0)

    # Echte Prolog-Frames laden
    cockpit = load_frames(COCKPIT_SRC, 2.15, 12, zoom=1.0)
    flash1 = load_frames(BATTLE_SRC, 10.2, 13, zoom=1.14)  # Merian unter Beschuss
    flash2 = load_frames(BATTLE_SRC, 9.2, 13, zoom=1.10)   # AETHER-Abfangjäger im Anflug
    flash3 = load_frames(BATTLE_SRC, 14.5, 13, zoom=1.08)  # Wraith taucht ins Feuer

    crack1 = build_crack_mask(rng, 10)
    crack2 = np.maximum(crack1, build_crack_mask(rng, 14))
    crack3 = np.maximum(crack2, build_crack_mask(rng, 18))

    dist_y = np.abs(yy - H * 0.5)
    dist_x = np.abs(xx - W * 0.5)
    dist_center = np.sqrt((nx * W / H) ** 2 + ny ** 2)
    cyan_col = np.array([0.16, 0.90, 1.0], dtype=np.float32)

    cmd = [
        FF, "-y", "-v", "error",
        "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
        "-an", "-c:v", "libx264", "-crf", "19", "-preset", "medium",
        "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(OUT_MP4),
    ]
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    assert proc.stdin is not None

    last_mem = np.zeros((H, W, 3), dtype=np.float32)
    for idx in range(TOTAL_FRAMES):
        t = idx / float(FPS)
        if t < 0.48:
            fi = min(len(cockpit) - 1, idx)
            out = cockpit_grade(cockpit[fi], vignette)
        elif t < 1.02:
            fi = min(len(flash1) - 1, int(round((t - 0.48) * FPS)))
            prog = (t - 0.48) / 0.54
            glitch = t >= 0.94
            out = memory_grade(flash1[fi], rng, 1.48 - 0.12 * prog, crack1, min(1.0, 0.25 + prog * 0.8), glitch)
            last_mem = out
        elif t < 1.56:
            fi = min(len(flash2) - 1, int(round((t - 1.02) * FPS)))
            prog = (t - 1.02) / 0.54
            glitch = t >= 1.48
            out = memory_grade(flash2[fi], rng, 1.52 - 0.10 * prog, crack2, min(1.0, 0.45 + prog * 0.7), glitch)
            last_mem = out
        elif t < 2.10:
            fi = min(len(flash3) - 1, int(round((t - 1.56) * FPS)))
            prog = (t - 1.56) / 0.54
            glitch = t >= 2.02
            out = memory_grade(flash3[fi], rng, 1.56 - 0.08 * prog, crack3, min(1.0, 0.65 + prog * 0.5), glitch)
            last_mem = out
        elif t < 2.90:
            # Vertikal in eine einzige scharfe horizontale Cyan-Naht ziehen
            u = (t - 2.10) / 0.80
            u_e = u * u * (3.0 - 2.0 * u)
            half_band = max(2.0, (H * 0.5) * (1.0 - u_e))
            band = np.clip((half_band - dist_y) / 6.0, 0.0, 1.0)[..., None]
            seam_w = 2.0 + 18.0 * (1.0 - u_e * 0.55)
            seam = np.exp(-(dist_y ** 2) / (2.0 * (seam_w * 0.35) ** 2))
            core = np.exp(-(dist_y ** 2) / (2.0 * 1.9 ** 2))
            out = last_mem * band * (1.0 - 0.55 * u_e)
            out += cyan_col * (seam * (0.45 + 0.55 * u_e))[..., None]
            out += np.array([0.85, 0.98, 1.0], dtype=np.float32) * (core * (0.35 + 0.65 * u_e))[..., None]
            out = np.clip(out, 0.0, 1.0)
        elif t < 4.78:
            # Horizontale Naht schließt sich wie ein Reißverschluss von außen zur Bildmitte
            u = (t - 2.90) / 1.88
            half_len = (W * 0.5) * (1.0 - (u ** 1.18))
            horiz = np.clip((half_len - dist_x) / 18.0, 0.0, 1.0)
            seam = np.exp(-(dist_y ** 2) / (2.0 * 6.5 ** 2)) * horiz
            core = np.exp(-(dist_y ** 2) / (2.0 * 1.6 ** 2)) * horiz
            tip = np.exp(-((dist_x - half_len) ** 2 + dist_y ** 2) / (2.0 * 22.0 ** 2)) * (0.9 if half_len > 2 else 0.0)
            out = cyan_col * (seam * 0.85 + tip * 0.65)[..., None]
            out += np.array([0.92, 0.99, 1.0], dtype=np.float32) * (core * 0.95 + tip * 0.5)[..., None]
            out = np.clip(out, 0.0, 1.0)
        elif t < 5.12:
            # Exakt bei 4,80 s klinisches Cyan-Aufblitzen, dann Nachglüh-Linie bis Schwarz
            u = (t - 4.78) / 0.34
            flash = np.exp(-((t - 4.80) / 0.048) ** 2) if t >= 4.78 else 0.0
            glow_pt = np.exp(-(dist_center ** 2) / (2.0 * 0.095 ** 2)) * flash
            after_line = np.exp(-(dist_y ** 2) / (2.0 * 1.8 ** 2)) * np.exp(-(dist_x / (W * 0.16)) ** 2) * max(0.0, 1.0 - u)
            out = cyan_col * (glow_pt * 1.3 + after_line * 0.55)[..., None]
            out += np.array([0.95, 1.0, 1.0], dtype=np.float32) * (glow_pt * 0.95)[..., None]
            out = np.clip(out, 0.0, 1.0)
        else:
            out = np.zeros((H, W, 3), dtype=np.float32)

        proc.stdin.write((out * 255.0 + 0.5).astype(np.uint8).tobytes())

    proc.stdin.close()
    rc = proc.wait()
    if rc != 0:
        raise RuntimeError(f"ffmpeg exited with code {rc}")
    print(f"OK -> {OUT_MP4.relative_to(ROOT)} ({OUT_MP4.stat().st_size / (1024 * 1024):.2f} MB, {TOTAL_FRAMES / FPS:.2f} s)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
