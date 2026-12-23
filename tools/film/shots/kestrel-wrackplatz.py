"""kestrel-wrackplatz.mp4 (film D of KestrelWake.fs): the yard, and a cutter that needs two people, 15.75 seconds.

The engine starts line 5 on frame 0, the yard on 107 and line 6 on 187. It fades to black from 344 on.
"""
FRAMES = 378
PARTS = ("kestrel-wrackplatz-1-tor", "kestrel-wrackplatz-2-kutter")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (0, "public/assets/sfx/kestrel_wake_05_voss.mp3", 0),
    (107, "public/assets/sfx/kestrel_sfx_yard.mp3", -4),
    (187, "public/assets/sfx/kestrel_wake_06_voss.mp3", 0),
]
