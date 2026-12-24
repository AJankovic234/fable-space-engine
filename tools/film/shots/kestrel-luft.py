"""kestrel-luft.mp4 (film B of KestrelWake.fs): the station shuts off the air, and Voss goes to his locker, 19.83 seconds.

The louvres fall shut on frame 10. The locker opens on 260.
"""
FRAMES = 476
PARTS = ("kestrel-luft-1-zaehler", "kestrel-luft-2-spind", "kestrel-luft-3-reihe")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "5800k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (10, "public/assets/sfx/kestrel_sfx_klappe.mp3", -2),
    (26, "public/assets/sfx/kestrel_wake_03_voss.mp3", 0),
    (62, "public/assets/sfx/kestrel_sfx_klopfen.mp3", -8),
    (241, "public/assets/sfx/kestrel_wake_03b_voss.mp3", 0),
    (260, "public/assets/sfx/kestrel_sfx_locker.mp3", -4),
    (360, "public/assets/sfx/kestrel_wake_03c_voss.mp3", 0),
]
