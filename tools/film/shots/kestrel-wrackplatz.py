"""kestrel-wrackplatz.mp4 (film D of KestrelWake.fs): the yard, the hulls a pilot can start with, and the cutter, 27.1 seconds.

The yard rumbles on frame 124. Voss speaks on 0, 196 and 376, the pilot on 150. The engine fades to black from 616 on.
"""
import dock_kit as dock

FRAMES = 650
PARTS = ("kestrel-wrackplatz-1-tor", "kestrel-wrackplatz-1b-antwort", "kestrel-wrackplatz-2-reihe", "kestrel-wrackplatz-3-kutter")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "4200k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (0, dock.line("d1_voss"), 0, "hall"),
    (124, "public/assets/sfx/kestrel_sfx_yard.mp3", -4),
    (150, dock.line("d2_vier"), 0),
    (196, dock.line("d3_voss"), 0, "hall"),
    (376, dock.line("d4_voss"), 0, "hall"),
]
