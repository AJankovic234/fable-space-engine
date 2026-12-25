"""kestrel-luft.mp4 (film B of KestrelWake.fs): the station shuts off the air, and Voss goes to his locker, 27.7 seconds.

The louvres fall shut on frame 10, he knocks on the meter on 62, the locker opens on 440. The pilot speaks on 28 and 212, Voss on 56, 265, 420 and 500.
"""
import dock_kit as dock

FRAMES = 664
PARTS = ("kestrel-luft-1-zaehler", "kestrel-luft-1b-gesicht", "kestrel-luft-2-spind", "kestrel-luft-3-reihe")
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"
MAXRATE = "4100k"  # keeps the file under 15 MB

SOUND = [
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (10, "public/assets/sfx/kestrel_sfx_klappe.mp3", -2),
    (28, dock.line("b1_vier"), 0),
    (56, dock.line("b2_voss"), 0, "hall"),
    (62, "public/assets/sfx/kestrel_sfx_klopfen.mp3", -8),
    (212, dock.line("b3_vier"), 0),
    (265, dock.line("b4_voss"), 0, "hall"),
    (420, dock.line("b5_voss"), 0, "hall"),
    (440, "public/assets/sfx/kestrel_sfx_locker.mp3", -4),
    (500, dock.line("b6_voss"), 0, "hall"),
]
