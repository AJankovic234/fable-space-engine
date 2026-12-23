"""Rebuild the jump master or the three Kestrel edits from local footage.

Run from the project root. Preview and check the staged master before copying it
to public/assets/intro. Cue frames live in PrologueSimulation.fs and KestrelWake.fs.

The films in the game come from tools/film/shots since 2026-12-23: schleier.py for the jump, kestrel-*.py for
Dock 2. This script rebuilds the versions before them.
"""
import argparse
import shutil
import subprocess
from pathlib import Path


def cut_kestrel(ffmpeg, folder):
    # Each film runs 378 frames at 24 fps. Cut before the former close-up
    # of Voss enters the hatch and time the reader light to the stamp cue.
    def shot(index, source_seconds, frames):
        scale = frames / 24 / source_seconds
        return (
            f"[{index}:v]trim=start=0:duration={source_seconds},"
            f"setpts={scale}*(PTS-STARTPTS),fps=24,scale=1920:1080,"
            f"setsar=1,format=yuv420p,tpad=stop_mode=clone:stop_duration=0.1,"
            f"trim=end_frame={frames}[v{index}]"
        )

    for name, seconds, cut in [
        ("erwachen", 6.65, 168),
        ("kennung", 7.25, 174),
        ("wrackplatz", 7.75, 186),
    ]:
        base = f"assets-src/intro/kestrel-{name}"
        edit = ";".join([
            shot(0, seconds, cut), shot(1, 8, 378 - cut),
            "[v0][v1]concat=n=2:v=1:a=0[v]",
        ])
        subprocess.run([
            ffmpeg, "-y", "-loglevel", "error", "-i", base + "-a.mp4",
            "-i", base + "-detail.mp4", "-filter_complex", edit, "-map", "[v]",
            "-an", "-c:v", "libx264", "-preset", "fast", "-crf", "16",
            "-maxrate", "6200k", "-bufsize", "7500k", "-g", "24",
            "-movflags", "+faststart", str(folder / f"kestrel-{name}.mp4")
        ], check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--kestrel", action="store_true", help="Cut the three Dock 2 films")
    args = parser.parse_args()
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        import imageio_ffmpeg
        ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    src = Path("public/assets/intro")
    dst = Path("artifacts/media-qa/prolog-schleier.mp4")
    dst.parent.mkdir(parents=True, exist_ok=True)
    if args.kestrel:
        cut_kestrel(ffmpeg, dst.parent)
        return
    # Cut on the cockpit going blue. The 72 frames saved here pay for the
    # interrupted memory between rift exit and the ejection squibs firing.
    # Skip evenly through the collapsing scan line, never hold on black.
    shots = [
        (0, 0, 60, ""),
        (0, 132, 239, ""),
        (1, 11, 59, ""),
        (1, 60, 120, r",select='eq(mod(n\,5)\,0)+eq(mod(n\,5)\,2)'"),
        (0, 239, 384, ""),
    ]
    cuts = [
        f"[{src_id}:v]trim=start_frame={start}:end_frame={end}{edit},"
        f"settb=1/24,setpts=N,setsar=1[v{i}]"
        for i, (src_id, start, end, edit) in enumerate(shots)
    ]
    # One aperture all the way through, including the source's change of aspect.
    cuts.append("".join(f"[v{i}]" for i in range(len(shots))) +
                f"concat=n={len(shots)}:v=1:a=0,crop=1920:864,pad=1920:1080:0:108,"
                "fade=out:start_frame=372:nb_frames=11[film]")
    subprocess.run([
        ffmpeg, "-y", "-loglevel", "error",
        "-i", str(src / "prolog-02b-spurenvernichtung.mp4"),
        "-i", str(src / "prolog-02c-stack-innen.mp4"),
        "-filter_complex", ";".join(cuts), "-map", "[film]", "-an", "-r", "24",
        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "fast",
        "-crf", "16", "-maxrate", "6500k", "-bufsize", "9000k", "-g", "24",
        "-movflags", "+faststart", str(dst)
    ], check=True)


if __name__ == "__main__":
    main()
