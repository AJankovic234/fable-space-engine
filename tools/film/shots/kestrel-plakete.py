"""kestrel-plakete.mp4 (film C of KestrelWake.fs): the plate Kestrel-04, from Voss's fist into the reader, 28.08 seconds.

It drops into its chain on frame 2. Voss lets go of it on 408. The stamp of the engine lies on 516, the air is back on 559.
"""
FRAMES = 674
PARTS = ("kestrel-plakete-1-kette", "kestrel-plakete-2-loecher", "kestrel-plakete-3-hand", "kestrel-plakete-4-leser", "kestrel-plakete-5-luft")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "4100k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (1, "public/assets/sfx/kestrel_sfx_kette.mp3", -6),
    (14, "public/assets/sfx/kestrel_wake_04_voss.mp3", 0),
    (144, "public/assets/sfx/kestrel_wake_04b_voss.mp3", 0),
    (334, "public/assets/sfx/kestrel_wake_04c_voss.mp3", 0),
    (516, "public/assets/sfx/kestrel_sfx_stamp.mp3", -4),
    (557, "public/assets/sfx/kestrel_sfx_luft.mp3", -3),
    (576, "public/assets/sfx/kestrel_wake_04d_voss.mp3", 0),
]
