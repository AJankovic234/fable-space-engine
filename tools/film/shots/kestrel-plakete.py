"""kestrel-plakete.mp4 (film C of KestrelWake.fs): the plate Kestrel-04, from Voss's fist into the reader, 50 seconds.

It drops into its chain on frame 2 and lies in the pilot's hand on 724. The stamp of the engine lies on 848, the air is back on 889.
The pilot speaks on 158, 420, 594 and 1003, Voss on 14, 230, 464, 672, 908 and 1070; he knocks on the hatch on 1172 and leaves.
"""
import dock_kit as dock

FRAMES = 1200
PARTS = ("kestrel-plakete-1-kette", "kestrel-plakete-2-loecher", "kestrel-plakete-2b-preis", "kestrel-plakete-3-hand", "kestrel-plakete-4-leser", "kestrel-plakete-5-luft",
         "kestrel-plakete-6-vier")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "2250k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (1, "public/assets/sfx/kestrel_sfx_kette.mp3", -6),
    (14, dock.line("c1_voss"), 0, "hall"),
    (158, dock.line("c2_vier"), 0),
    (230, dock.line("c3_voss"), 0, "hall"),
    (420, dock.line("c4_vier"), 0),
    (464, dock.line("c5_voss"), 0, "hall"),
    (594, dock.line("c6_vier"), 0),
    (672, dock.line("c7_voss"), 0, "hall"),
    (848, "public/assets/sfx/kestrel_sfx_stamp.mp3", -4),
    (889, "public/assets/sfx/kestrel_sfx_luft.mp3", -3),
    (908, dock.line("c8_voss"), 0, "hall"),
    (1003, dock.line("c9_vier"), 0),
    (1070, dock.line("c10_voss"), 0, "hall"),
    (1172, "public/assets/sfx/kestrel_sfx_klopfen.mp3", -7),
]
