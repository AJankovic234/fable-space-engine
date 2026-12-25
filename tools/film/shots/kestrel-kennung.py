"""kestrel-kennung.mp4: the plate of a dead courier, 15.75 seconds. Out of the game since 2026-12-24, replaced by kestrel-luft and kestrel-plakete.

The locker starts on frame 16 and the stamp on 329. The two lines Voss spoke on 0 and 168 no longer exist.
"""
FRAMES = 378
PARTS = ("kestrel-kennung-1-spind", "kestrel-kennung-2-leser")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (16, "public/assets/sfx/kestrel_sfx_locker.mp3", -4),
    (329, "public/assets/sfx/kestrel_sfx_stamp.mp3", -4),
]
