"""Frames 122 to 166: silence. The edge of Gütsel, and something small falls out of nothing."""
import math

import schleier_kit as kit

FRAMES = 45
TEAR = (-52.0, 9.0, -30.0)

SOUND = [(0, "public/assets/sfx/prolog_sfx_stack_glitch.mp3", -3),
         (34, "public/assets/sfx/prolog_22_wraith_seal.mp3", 0)]


def ship_at(f):
    t = max(0.0, f - 2) / 24
    run = 1 - math.exp(-t * 1.5)
    return -50 + 56 * run + 2.6 * t, 8.5 - 6.5 * run - 0.6 * t, -30 + 38 * run + 7.5 * t


def camera(f):
    eye = (26 - 0.09 * f, -9 + 0.05 * f, 74 - 0.10 * f)
    return eye, kit.mix((-15, 3.0, -8), (2, 0.8, 8), kit.smooth(f / 44)), 3 - 0.05 * f


def tearing(f):
    """How far the tear gapes and how bright it burns: open at once, shut within half a second."""
    return max(0.0, 1 - max(0, f - 2) / 10) ** 1.5, 0.9 * math.exp(-max(0, f - 6) / 5) + 5.0 * math.exp(-f / 1.3)


def build(film):
    kit.night(film, key=(-0.55, 0.62, -0.20), strength=8.0)

    ship = film.model(*kit.WRAITH)
    for f in range(-1, 47):
        t = f / 24
        # It comes out spinning, the dead drives do not catch it.
        film.place(ship, f, ship_at(f), (-62 - 34 * (1 - math.exp(-t * 1.2)) - 8 * t, 8 - 9 * t, 52 - 165 * math.exp(-t * 1.15)))
        film.key(f, max(0.02, 2.2 * math.exp(-f / 7)) * (1 if f < 10 else 0.3 + 0.7 * (kit.flicker(f, 1.9, 0.7) > 0.4)), lamps=ship)
    film.show(ship, 1)
    for side in (-1, 1):
        kit.plume(film, ship, (side * 1.35, 0.05, 8.3), 0.62, 8.0, (-1, 46),
                  lambda f, s=side: 0.9 * math.exp(-f / 5) * (1 if f < 6 else kit.flicker(f + 3 * s)))
    kit.smoulder(film, ship, (0, 46), watts=900, puffs=6, away=(1.5, 1.0, 13), size=3.4, density=1.7)
    kit.sparks(film, 90, (1, 40), lambda f: ship_at(f), (0, 1, 0), (6, 5, 6), power=110, life=(8, 20), radius=(0.02, 0.05))

    glow = kit.tear(film, TEAR, 62, 20, tearing, 0, 26, seed=7, facing=-35)
    for f in range(0, 34):
        film.key(f, 4.6e5 * min(1.6, tearing(f)[1]) * (0.85 + 0.3 * kit.flicker(f, 1.3, 0.7)), light=glow)
    # Splinters of ice are thrown out with it and keep going.
    kit.sparks(film, 150, (0, 2), TEAR, (34, -2, 16), (26, 20, 22), color=(0.45, 0.92, 1.0), power=36, life=(12, 40),
               radius=(0.035, 0.10), drag=0.8)

    # --- the belt: one giant above, a wall behind, black boulders close to the lens
    kit.rock(film, (-38, 34, -88), 46, 2.0, kind=3, turn=40)
    kit.rock(film, (64, -30, -120), 52, -1.6, kind=7, turn=120)
    kit.rock(film, (-120, -34, -190), 66, 1.0, kind=1, turn=200)
    kit.rock(film, (46, -14, 38), 7.0, 5, kind=5, turn=80)
    kit.rock(film, (-9.5, -17.5, 34), 7.5, -4, kind=2, turn=10)

    def clear(at, size):
        x, y, z = at
        lane = abs(x) < 75 and -14 - size < y < 20 + size and -52 - size < z < 100
        return not lane and math.dist(at, (26, -9, 72)) > 24 + size * 2

    kit.belt(film, clear, count=240, near=40, far=760)
    kit.grit(film, (18, -4, 52), (16, 10, 16), count=320, size=(0.01, 0.045), drift=(0.3, 0.1, 0))
    film.camera(camera, lens=40, fstop=4, focus=ship)
