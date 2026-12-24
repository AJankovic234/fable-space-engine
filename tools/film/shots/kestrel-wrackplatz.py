"""kestrel-wrackplatz.mp4 (film D of KestrelWake.fs): the yard, the hulls a pilot can start with, and the cutter, 19.75 seconds.

The engine starts line 5 on frame 0, the yard on 107 and line 6 on 198. It fades to black from 440 on.
"""
FRAMES = 474
PARTS = ("kestrel-wrackplatz-1-tor", "kestrel-wrackplatz-2-reihe", "kestrel-wrackplatz-3-kutter")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "5800k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (0, "public/assets/sfx/kestrel_wake_05_voss.mp3", 0),
    (107, "public/assets/sfx/kestrel_sfx_yard.mp3", -4),
    (198, "public/assets/sfx/kestrel_wake_06_voss.mp3", 0),
]
