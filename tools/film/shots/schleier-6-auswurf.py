"""Frames 227 to 383: the seal closes, the capsule goes, the Wraith removes itself.

Frame 42 fires the bolts and frame 107 is the implosion, like ejectAt and implodeAt in
PrologueSimulation.fs. The last twelve frames fade to the black in which the beacon starts.
"""
import math

import schleier_kit as kit

FRAMES = 157
EJECT, FAR, IMPLODE = 42, 92, 107
GONE = IMPLODE + 3

SOUND = [
    (EJECT, "public/assets/sfx/prolog_sfx_capsule_eject.mp3", 0),
    (EJECT + 3, "public/assets/sfx/prolog_23_wraith_destruct.mp3", 0),
    (IMPLODE, "public/assets/sfx/prolog_sfx_wraith_implode.mp3", 0),
]


def ship_at(f):
    return 0.010 * f, 0.003 * f, -0.020 * f


def ship_turn(f):
    return 3 + 0.05 * f, 2 + 0.02 * f, -7 - 0.09 * f


def capsule_at(f):
    """Out of the open spine, towards the lens of the second camera and close past it."""
    t = max(0.0, (f - EJECT) / 24)
    burst = 1 - math.exp(-t * 3.0)
    x, y, z = ship_at(min(f, EJECT))
    out = x + 0.6 * burst, y + 0.95 + 3.3 * burst, z - 2.3 - 1.4 * burst
    return kit.mix(out, (8.0, 12.6, -20.2), (t / 2.12) ** 1.7)


def adrift(f):
    """After the second cut: 45 metres away from the ship, close to the lens."""
    g = f - FAR
    return 4.6 + 0.012 * g, 14.1 + 0.004 * g, -34.0 - 0.020 * g


def over_the_spine(f):
    u = kit.smooth(f / 58)
    eye = kit.mix((2.5, 3.05, 11.2), (1.15, 2.75, 3.4), u)
    return kit.add(eye, ship_at(f)), kit.add(kit.mix((0.1, 1.25, 0), (-0.05, 1.15, -4.2), u), ship_at(f)), -4 + 4 * u


def above(f):
    g = f - EJECT
    eye = kit.mix((7.4, 8.4, -17.5), (10.2, 9.8, -19.0), kit.smooth(g / 56))
    eye = kit.add(eye, kit.shake(f, ((EJECT, 0.22),)))
    follow = kit.smooth((g - 2) / 26)
    return eye, kit.mix((0.2, 1.4, -1.2), kit.mix(ship_at(f), capsule_at(f), 0.52), follow), -7 + 0.10 * g


def beside_the_capsule(f):
    g = f - FAR
    eye = kit.add((12.9, 15.6, -46.6), (0.012 * g, 0.006 * g, -0.030 * g))
    eye = kit.add(eye, kit.shake(f, ((GONE + 3, 0.16),)))
    alone = kit.smooth((f - GONE - 6) / 34)
    return eye, kit.mix((2.2, 10.4, -22), kit.add(adrift(f), (1.2, -0.3, 0)), 0.80 * alone), 3 - 0.05 * g


def tearing(f):
    """The same tear as in the jump, small and from within."""
    if f <= GONE:
        return 0.55 * kit.smooth((f - IMPLODE + 6) / 9), 0.2 + 1.2 * kit.smooth((f - IMPLODE + 7) / 7) + 5 * kit.smooth((f - GONE + 3) / 3) ** 2
    after = (f - GONE) / 24
    return 0.55 * max(0.0, 1 - after * 4) ** 2, 6.4 * math.exp(-after * 5.0)


def build(film):
    kit.night(film, key=(-0.58, 0.60, 0.42), strength=4.4)

    # --- the Wraith, hull and canopy apart
    ship = film.model(*kit.WRAITH, part=kit.is_hull)
    hood = film.model(*kit.WRAITH, part=kit.is_canopy)
    for f in range(-1, GONE + 2, 3):
        film.place(ship, f, ship_at(f), ship_turn(f))
    film.place(ship, IMPLODE - 3, ship_at(IMPLODE), size=1)
    film.place(ship, IMPLODE, size=(0.55, 1.05, 0.7))
    film.place(ship, GONE + 1, size=(0.01, 1.3, 0.05))
    film.show(ship, 0, GONE)
    film.attach(hood, ship)
    film.place(hood, EJECT - 1, (0, 0, 0), (0, 0, 0))
    film.place(hood, EJECT + 4, (0.6, 2.6, 0.9), (4, 22, 14))
    film.place(hood, EJECT + 22, (3.4, 7.8, 7.6), (18, 105, 60))
    film.place(hood, FAR, (7.0, 14.5, 17.5), (36, 260, 130))
    film.show(hood, 0, FAR - 1)
    for f in range(0, EJECT, 2):
        # One system after the other goes dark.
        film.key(f, (0.30 * (1 - f / 40) + 0.02) * (0.4 + 0.6 * (kit.flicker(f, 1.9, 0.7) > 0.25)), lamps=ship)
    film.key(EJECT, 0.015, lamps=ship)
    film.key(EJECT + 30, 0.015, lamps=ship)
    film.key(IMPLODE - 16, 0.25, lamps=ship)
    film.key(IMPLODE - 1, 2.2, lamps=ship)
    film.key(0, 0.02, lamps=hood)
    # The pit under the canopy.
    steps = [-4.9 + 0.35 * n for n in range(17)]
    wide = lambda z: kit.sill(z) + 0.13
    # The back is arched, so the dark sheet follows it across in nine lines.
    pit = film.shape([(k / 4 * wide(z), kit.deck(z, k / 4 * wide(z)) + 0.035, z) for z in steps for k in range(-4, 5)],
                     [(9 * n + k, 9 * n + k + 1, 9 * n + k + 10, 9 * n + k + 9) for n in range(len(steps) - 1) for k in range(8)],
                     (0.003, 0.004, 0.005), rough=0.95)
    # No gloss at all, or the low sun turns the hole into a grey plate.
    pit.data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = 0.0
    film.attach(pit, ship)
    rims = [film.tube([(side * wide(z), kit.deck(z, wide(z)) + 0.05, z) for z in steps], 0.016, (0.12, 0.80, 1.0), sides=6, glow=14)
            for side in (-1, 1)]
    for rim in rims:
        film.attach(rim, ship)
        for f, u in ((EJECT, 1.0), (EJECT + 20, 0.5), (EJECT + 40, 0.12), (FAR, 0)):
            film.key(f, u, lamps=rim)
    film.show(pit, EJECT, GONE - 4)
    # Locks along the canopy: light walks forward, pair by pair, and stays.
    for n in range(7):
        for side in (-1, 1):
            z = 0.95 - 0.85 * n
            wall = kit.sill(z) + 0.08
            lock = film.box((side * wall, kit.deck(z, wall) + 0.05, z), (0.030, 0.030, 0.17), (0.12, 0.80, 1.0), bevel=0.01, glow=14)
            film.attach(lock, ship)
            at = 5 + 4 * n
            for f, u in ((at - 1, 0), (at, 2.4), (at + 5, 0.7)):
                film.key(f, u, lamps=lock)
            film.show(lock, at - 1, EJECT + 1)

    kit.smoulder(film, ship, (0, IMPLODE - 12), watts=200, puffs=8, away=(7.0, 1.6, 6.0), size=3.2, density=1.3)
    kit.sparks(film, 70, (-10, 84), lambda f: kit.add(ship_at(f), kit.WOUND), (3.5, 1.4, 2.5), (2.4, 2.0, 2.6), life=(9, 24),
               radius=(0.008, 0.02))
    # Gas from the seals just before the bolts fire.
    for n, (side, z) in enumerate(((-1, -3.6), (1, -1.6), (-1, 0.4))):
        jet = film.smoke((0.80, 0.88, 0.95), 0, seed=60 + n)
        film.attach(jet, ship)
        first = 24 + 5 * n
        film.place(jet, first, (side * 0.66, 0.95, z), ((0, 0, 1), -side * 70), (0.08, 0.2, 0.08))
        film.place(jet, first + 12, (side * 2.1, 1.7, z), ((0, 0, 1), -side * 70), (0.5, 1.3, 0.5))
        for f, d in ((first, 0), (first + 2, 7), (first + 12, 0)):
            film.key(f, d, density=jet)
        film.show(jet, first, first + 11)

    # --- bolts, cold gas, splinters
    flash = film.lamp((1.0, 0.70, 0.42), 0.3)
    film.attach(flash, ship)
    film.place(flash, 0, (0.2, 2.4, -2.2))
    for f, watts in ((EJECT - 1, 0), (EJECT, 7000), (EJECT + 2, 2600), (EJECT + 9, 0)):
        film.key(f, watts, light=flash)
    for n, (sx, sz) in enumerate(((-0.8, -4.2), (0.8, -4.2), (-0.8, -0.4), (0.8, -0.4))):
        flame = kit.fire(film, (sx, 1.2, sz), 0.55, EJECT, life=7, heat=1.2)
        film.attach(flame, ship)
        gas = film.smoke((0.80, 0.88, 0.95), 0, seed=20 + n)
        film.attach(gas, ship)
        lean = (sz + 2.3, 0, -sx)
        film.place(gas, EJECT, (sx, 1.3, sz), (lean, 40), (0.4, 0.8, 0.4))
        film.place(gas, EJECT + 12, (sx * 3.4, 2.7, sz * 1.2), (lean, 52), (1.4, 2.8, 1.4))
        film.place(gas, EJECT + 50, (sx * 7.0, 4.2, sz * 1.6), (lean, 66), (3.2, 5.0, 3.2))
        for f, d in ((EJECT - 1, 0), (EJECT + 2, 4.0), (EJECT + 14, 0.8), (EJECT + 49, 0)):
            film.key(f, d, density=gas)
        film.show(gas, EJECT, EJECT + 48)
    kit.sparks(film, 110, (EJECT, EJECT + 1), kit.add(ship_at(EJECT), (0, 1.4, -2.2)), (0.4, 6.5, -0.5), (5.0, 3.2, 5.0), life=(9, 26),
               radius=(0.008, 0.024))

    # --- the capsule
    # One for each side of the cut, or the last frame before it smears across the scene.
    leaving, capsule = film.model(*kit.CAPSULE), film.model(*kit.CAPSULE)
    for f in range(EJECT - 1, FAR + 1):
        film.place(leaving, f, capsule_at(f), ((0.75, 0.35, 0.40), 3 + 34 * max(0, f - EJECT) / 24), kit.CAPSULE_SIZE)
    film.show(leaving, EJECT, FAR - 1)
    for f in range(FAR - 1, FRAMES + 2):
        film.place(capsule, f, adrift(f), ((0.45, 0.85, 0.20), 64 + 9 * (f - EJECT) / 24), kit.CAPSULE_SIZE)
    film.show(capsule, FAR)
    for f, u in ((GONE + 8, 0.9), (GONE + 26, 0.30), (FRAMES, 0.12)):
        film.key(f, u, lamps=capsule)

    # --- the drives come back once, then the tear from within
    for side in (-1, 1):
        jet = kit.plume(film, ship, (side * 1.35, 0.05, 8.3), 0.62, 7.0, (EJECT + 24, GONE + 1),
                        lambda f: 1.5 * kit.smooth((f - IMPLODE + 24) / 22) ** 2)
        film.show(jet, EJECT + 24, GONE - 2)
    heart = kit.add(ship_at(IMPLODE), (0, 0.4, 0.5))
    glow = kit.tear(film, heart, 27, 9, tearing, IMPLODE - 6, FRAMES - 12, seed=4, facing=-12)
    film.key(IMPLODE - 7, 0, light=glow)
    for f in range(IMPLODE - 6, FRAMES):
        film.key(f, 6.5e4 * tearing(f)[1] * (0.9 + 0.2 * kit.flicker(f, 1.3, 0.7)), light=glow)
    # Everything loose falls into it. What it throws back out is only light.
    for n in range(200):
        a, b, r = film.random.uniform(0, math.tau), film.random.uniform(-1, 1), film.random.uniform(7, 24)
        ring = math.sqrt(1 - b * b)
        start = kit.add(heart, (r * ring * math.cos(a), r * b, r * ring * math.sin(a)))
        first = film.random.randint(IMPLODE - 13, IMPLODE - 3)
        mote = film.ball(film.random.uniform(0.015, 0.045), (0.45, 0.92, 1.0), 16)
        film.place(mote, first, start, size=0.1)
        film.place(mote, first + 3, kit.mix(start, heart, 0.12), size=1)
        film.place(mote, GONE, kit.swallowed(start, heart, 9, tearing(GONE)[0]), size=0.6)
        film.show(mote, first, GONE)
    kit.sparks(film, 130, (GONE, GONE + 2), heart, (0, 0, -3), (15, 13, 15), color=(0.45, 0.92, 1.0), power=26, life=(14, 44),
               radius=(0.012, 0.045), drag=0.8)

    # --- the belt
    kit.rock(film, (-34, -30, 52), 30, 1.4, kind=3, turn=40)
    kit.rock(film, (30, -36, 84), 40, -1.2, kind=7, turn=120)
    kit.rock(film, (-70, 30, 120), 52, 0.8, kind=1, turn=200)
    kit.rock(film, (-26, -24, -40), 13, 2.0, kind=5, turn=80)
    kit.rock(film, (-9, -46, -6), 24, 1.0, kind=2, turn=300)
    eyes = ((2, 3, 9), (7, 9, -19), (13, 16, -48), (8, 14, -36), (0, 0, 0))

    def clear(at, size):
        return all(math.dist(at, eye) > 16 + size * 2.2 for eye in eyes)

    stones = kit.belt(film, clear, count=300, near=30, far=720)
    # For the first camera this upright rock stands exactly on a nearer one. Together they look like a bad joke.
    film.show(stones[136], EJECT)
    kit.grit(film, (2, 6, -14), (16, 9, 34), count=420, size=(0.006, 0.028))

    film.camera(over_the_spine, lens=30, fstop=2.0, focus=capsule_anchor(film, ship), first=0)
    film.camera(above, lens=34, fstop=5.6, focus=ship, first=EJECT)
    film.camera(beside_the_capsule, lens=36, fstop=5.6, focus=capsule, first=FAR)


def capsule_anchor(film, ship):
    """Something to focus on where the canopy is."""
    point = film.box((0, 1.3, -1.0), (0.001, 0.001, 0.001), (0, 0, 0))
    film.attach(point, ship)
    return point


def finish(f, source, target):
    """Fade into the black in which the beacon starts."""
    import shutil

    import numpy as np
    from PIL import Image

    left = 1 - kit.smooth((f - (FRAMES - 13)) / 11)
    if left >= 1:
        shutil.copyfile(source, target)
        return
    picture = np.asarray(Image.open(source).convert("RGB")).astype(np.float32) * left
    Image.fromarray((picture + np.random.default_rng(f).random(picture.shape)).clip(0, 255).astype(np.uint8)).save(target)
