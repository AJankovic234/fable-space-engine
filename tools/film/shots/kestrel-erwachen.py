"""kestrel-erwachen.mp4 (film A of KestrelWake.fs): the capsule is opened at dock two, 21 seconds.

The engine lays the hatch on frame 0 and the scan lines on 29, 53 and 77. The lines start on 128 (Voss), 256 (the pilot) and 309 (Voss).
"""
import dock_kit as dock

FRAMES = 504
PARTS = ("kestrel-erwachen-1-luke", "kestrel-erwachen-2-voss", "kestrel-erwachen-3-register")

# The same lens and stock as prolog-schleier, a little warmer in the shadows.
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "5400k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_sfx_hatch.mp3", 0),
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (29, "public/assets/sfx/kestrel_sfx_scan_line.mp3", -10),
    (53, "public/assets/sfx/kestrel_sfx_scan_line.mp3", -10),
    (77, "public/assets/sfx/kestrel_sfx_scan_line.mp3", -10),
    (128, dock.line("a1_voss"), 0, "hall"),
    (256, dock.line("a2_vier"), 0),
    (309, dock.line("a3_voss"), 0, "hall"),
]
