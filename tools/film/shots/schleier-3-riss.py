"""Frames 84 to 121: no gate anywhere, so the Wraith tears space open itself.

Frame 24 is the PhaseJumpSnap. The sound of the engine stops 14 frames before it.
"""
import math

import schleier_kit as kit

FRAMES = 38
SNAP = 24
TEAR = (4.0, 5.0, -150.0)

SOUND = [(SNAP, "public/assets/sfx/prolog_sfx_phase_snap.mp3", 0)]


def ship_at(f):
    # Steady run, then the tear pulls.
    pull = max(0.0, f - 13)
    return 0.04 * f, 0.10 * f, -2.6 * f - 0.075 * pull ** 3


def tearing(f):
    """How far the tear gapes and how bright it burns."""
    if f <= SNAP:
        return kit.smooth((f - 7) / 14) ** 1.6, 0.25 + 0.9 * kit.smooth((f - 3) / 12) + 5.0 * kit.smooth((f - SNAP + 3) / 3) ** 2
    after = (f - SNAP) / 24
    return max(0.0, 1 - after * 7) ** 2, 9.0 * math.exp(-after * 9)


def camera(f):
    x, y, z = ship_at(min(f, 14))
    # It stays behind when the ship leaps.
    eye = (-7.5 + 0.10 * f, 5.6 - 0.05 * f, z + 21 - 0.10 * f - 1.1 * max(0, min(f, 24) - 14))
    eye = kit.add(eye, kit.shake(f, ((SNAP, 0.55),)))
    look = kit.mix((0.6, -0.4, z - 14), TEAR, kit.smooth((f - 8) / 14))
    return eye, look, -6 + 0.22 * f


def build(film):
    film.sky(low=(0.0010, 0.0013, 0.0028), high=(0.012, 0.011, 0.024), stars=1.6, ambient=0.020)
    film.sun((-0.62, 0.50, 0.40), 3.0, (1.0, 0.94, 0.88))
    film.sun((0.7, 0.1, -0.7), 0.35, (0.45, 0.62, 1.0), angle=8)

    ship = film.model(*kit.WRAITH)
    for f in range(-1, SNAP + 2):
        stretch = 1 + 1.9 * kit.smooth((f - 17) / 7) ** 2
        film.place(ship, f, ship_at(f), (-0.6 * kit.smooth(f / 20), 1.5, -9 + 9 * kit.smooth(f / 16)),
                   (1 - 0.35 * (stretch - 1) / 1.9, 1 - 0.35 * (stretch - 1) / 1.9, stretch))
        film.key(f, 0.5 + 0.7 * kit.smooth(f / 18) + 0.5 * kit.flicker(f, 0.9, 0.31) + 2 * kit.smooth((f - 16) / 6), lamps=ship)
    film.show(ship, 0, SNAP)
    kit.smoulder(film, ship, (0, SNAP - 6), watts=420, puffs=5, away=(2.0, 1.0, 17), size=3.0, density=1.4)
    kit.sparks(film, 46, (-8, 15), lambda f: kit.add(ship_at(f), kit.WOUND), (3, 3, 18), (3, 3, 9), power=80, life=(6, 14),
               radius=(0.010, 0.022))
    for side in (-1, 1):
        jet = kit.plume(film, ship, (side * 1.35, 0.05, 8.3), 0.62, 11.0, (-1, SNAP + 2),
                        lambda f, s=side: (0.6 + 0.5 * kit.smooth((f - 10) / 8)) * (1 if s < 0 else 0.55 + 0.45 * kit.flicker(f)))
        film.show(jet, 0, SNAP)

    # --- the tear: a hair of light, then it gapes
    glow = kit.tear(film, TEAR, 64, 28, tearing, 3, FRAMES - 1, seed=2)
    for f in range(0, FRAMES):
        film.key(f, 5.0e5 * tearing(f)[0] * (0.8 + 0.4 * kit.flicker(f, 1.3, 0.7)) if f <= SNAP else 0, light=glow)
    burst = film.lamp((0.4, 0.9, 1.0), 6)
    film.place(burst, 0, kit.add(TEAR, (0, 0, 8)))
    for f, w in ((SNAP - 3, 0), (SNAP, 6e6), (SNAP + 3, 1.2e6), (SNAP + 9, 0)):
        film.key(f, w, light=burst)
    # Dust falls in from all sides, later the rest of it drifts back out.
    for n in range(420):
        a, r = film.random.uniform(0, math.tau), film.random.uniform(14, 62)
        first = film.random.randint(2, 17)
        start = kit.add(TEAR, (r * math.cos(a), r * 0.9 * math.sin(a), film.random.uniform(-4, 70)))
        mote = film.ball(film.random.uniform(0.02, 0.07), (0.45, 0.92, 1.0), 14)
        film.place(mote, first, start, size=0.1)
        film.place(mote, first + 3, kit.mix(start, TEAR, 0.10), size=1)
        last = min(SNAP, first + 13)
        film.place(mote, last, kit.swallowed(start, TEAR, 28, tearing(last)[0]), size=0.5)
        film.show(mote, first, last)
    kit.sparks(film, 170, (SNAP, SNAP + 1), kit.add(TEAR, (0, 0, 4)), (0, 0, 40), (62, 44, 46), color=(0.4, 0.92, 1.0),
               power=50, life=(7, 14), radius=(0.03, 0.10))

    # --- the shots of the hunters overtake it
    for n in range(7):
        x, y = film.random.uniform(-13, 11), film.random.uniform(-3, 10)
        first = -5 + 5 * n
        kit.bolt(film, (x, y, 50 - 2.6 * first), (x * 0.7, y, -240 - 2.6 * first), first, 13, length=9, radius=0.13)
    kit.grit(film, (0, 2, -55), (16, 9, 70), count=160, size=(0.01, 0.05))

    film.camera(camera, lens=30, fstop=5.6, focus=ship)
