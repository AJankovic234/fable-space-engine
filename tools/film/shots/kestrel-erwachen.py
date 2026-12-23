"""kestrel-erwachen.mp4 (film A of KestrelWake.fs): the capsule is opened at dock two, 15.75 seconds.

The engine lays the hatch on frame 0, the scan lines on 38, 65 and 91 and Voss's line on 168.
"""
FRAMES = 378
PARTS = ("kestrel-erwachen-1-luke", "kestrel-erwachen-2-voss")

# The same lens and stock as prolog-schleier, a little warmer in the shadows.
LOOK = "vignette=angle=0.42,colorbalance=rs=0.006:bs=-0.006,noise=alls=5:allf=t"

SOUND = [
    (0, "public/assets/sfx/kestrel_sfx_hatch.mp3", 0),
    (0, "public/assets/sfx/kestrel_amb_dock2.mp3", -16),
    (38, "public/assets/sfx/kestrel_sfx_scan_line.mp3", -10),
    (65, "public/assets/sfx/kestrel_sfx_scan_line.mp3", -10),
    (91, "public/assets/sfx/kestrel_sfx_scan_line.mp3", -10),
    (168, "public/assets/sfx/kestrel_wake_01_voss.mp3", 0),
    (308, "public/assets/sfx/kestrel_wake_02_voss.mp3", 0),
]
