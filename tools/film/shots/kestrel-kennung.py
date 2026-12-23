"""kestrel-kennung.mp4 (film C of KestrelWake.fs): the plate of a dead courier, 15.75 seconds.

The engine starts line 3 on frame 0, the locker on 16, line 4 on 168 and the stamp on 329.
"""
FRAMES = 378
PARTS = ("kestrel-kennung-1-spind", "kestrel-kennung-2-leser")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (0, "public/assets/sfx/kestrel_wake_03_voss.mp3", 0),
    (16, "public/assets/sfx/kestrel_sfx_locker.mp3", -4),
    (168, "public/assets/sfx/kestrel_wake_04_voss.mp3", 0),
    (329, "public/assets/sfx/kestrel_sfx_stamp.mp3", -4),
]
