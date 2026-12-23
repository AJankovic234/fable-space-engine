"""prolog-schleier.mp4: from the last hit to the capsule alone in the belt, 16 seconds.

Cut marks and sounds are those of the engine (PrologueSimulation.fs, one continuous reel):
hit 0, exterior 60, snap 108, arrival 122, memory 167, ejection 269, implosion 334.
"""
FRAMES = 384
PARTS = ("schleier-1-kanzel", "schleier-2-flucht", "schleier-3-riss", "schleier-4-ankunft",
         "schleier-5-erinnerung", "schleier-6-auswurf")

# One lens and one stock for all shots: slightly dark corners, cold shadows, fine grain.
LOOK = ("vignette=angle=0.42,colorbalance=rs=-0.012:bs=0.014:rh=0.012:bh=-0.010,"
        "noise=alls=5:allf=t")

SOUND = [
    (-64, "public/assets/sfx/prolog_20_wraith_schleier.mp3", 0),
    (0, "public/assets/sfx/prolog_sfx_canopy.mp3", -4),
    (25, "public/assets/sfx/prolog_21_wraith_jump.mp3", 0),
    (32, "public/assets/sfx/prolog_sfx_phase_charge.mp3", -5),
    (108, "public/assets/sfx/prolog_sfx_phase_snap.mp3", 0),
    (122, "public/assets/sfx/prolog_sfx_stack_glitch.mp3", -5),
    (156, "public/assets/sfx/prolog_22_wraith_seal.mp3", 0),
    (167, "public/assets/sfx/prolog_sfx_seal.mp3", -9),
    (269, "public/assets/sfx/prolog_sfx_capsule_eject.mp3", -3),
    (272, "public/assets/sfx/prolog_23_wraith_destruct.mp3", 0),
    (334, "public/assets/sfx/prolog_sfx_wraith_implode.mp3", -2),
]
