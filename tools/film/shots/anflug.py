"""Short insert from the player's order to the first playable frame, 153 frames at 24 fps.

The observation leading up to the order has variable length and stays interactive.
The game's radio and the launch run overlap. These sounds are for the review mix.
"""
FRAMES = 153
PARTS = ("anflug-1-befehl", "anflug-2-staffel")
LOOK = ("vignette=angle=0.42,colorbalance=rs=-0.012:bs=0.014:rh=0.012:bh=-0.010,"
        "noise=alls=4:allf=t")
SOUND = [
    (0, "public/assets/sfx/cockpit_hum.mp3", -16),
    (0, "public/assets/sfx/prolog_shadow_order.mp3", 0),
    (8, "public/assets/sfx/lowFrequency_explosion_000.ogg", -16),
    (65, "public/assets/sfx/jump_charge.ogg", -7),
    (71, "public/assets/sfx/lowFrequency_explosion_000.ogg", -17),
    (79, "public/assets/sfx/prolog_00_banshee_online.mp3", 0),
    (101, "public/assets/sfx/thrusterFire_000.ogg", -12),
    (106, "public/assets/sfx/prolog_sfx_flyby.mp3", -3),
]
