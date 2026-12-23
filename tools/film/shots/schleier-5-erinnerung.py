"""Frames 167 to 226: three moments of the battle, sealed one after the other.

The pictures are bleached like something already half gone. Then shutters slide over them, and
what is left of the pilot's past is a line of light that goes out. The seal ends at frame 227.
"""
import math

import schleier_kit as kit

FRAMES = 60
CLAIRE, WING, MERIAN, SEALED = 0, 20, 38, 52
# Each picture: when it starts, when the first shutter moves, when the last one is shut.
MOMENTS = ((CLAIRE, 11, 19), (WING, 30, 37), (MERIAN, 45, SEALED))

SOUND = [(0, "public/assets/sfx/prolog_sfx_seal.mp3", -5)]


def build(film):
    film.sky(low=(0.006, 0.006, 0.008), high=(0.34, 0.25, 0.20), stars=0.7, ambient=0.05)
    film.sun((-0.55, 0.42, -0.62), 5.5, (1.0, 0.93, 0.82))
    film.sun((0.6, 0.1, 0.7), 1.0, (0.75, 0.82, 1.0), angle=10)
    film.haze((0.060, 0.050, 0.044), 60, 2300, 0.55)

    # --- Claire at the wing, close enough to see the canopy. She dips it once: still here.
    own = film.model(*kit.WRAITH)
    film.place(own, 0, (0, 0, 0), (0, 0, -4))
    film.place(own, 19, (0, 0.2, 0), (0, 0, 1))
    film.show(own, CLAIRE, WING - 1)
    silex = film.model("Ships/Models/FtaMeshes.js", "beryllium")
    for f in range(-1, 21):
        film.place(silex, f, (-15.5 + 0.05 * f, 1.5 + 0.35 * math.sin(f * 0.24), -9 - 0.10 * f),
                   (-3, 1.5, 6 + 17 * math.sin(max(0, f - 3) * 0.42) * math.exp(-max(0, f - 9) * 0.11)))
    film.show(silex, CLAIRE, WING - 1)
    for x in (-1.71, 1.71):
        jet = kit.plume(film, silex, (x, 0.31, 5.7), 0.55, 5.0, (0, 20), lambda f: 0.75, color=(1.0, 0.62, 0.30))
        film.show(jet, CLAIRE, WING - 1)
    fleet = film.model("Ships/Models/FtaMeshes.js", "osmium")
    film.place(fleet, 0, (-520, 32, -760), (24, 0, 2))
    film.show(fleet, CLAIRE, WING - 1)
    escort = film.model("Ships/Models/FtaMeshes.js", "wolfram")
    film.place(escort, 0, (-300, -46, -830), (18, 0, -2))
    film.show(escort, CLAIRE, WING - 1)
    film.camera(lambda f: ((3.3 - 0.02 * f, 2.55 + 0.01 * f, 3.4), (-15.0, 1.9, -9 - 0.05 * f), 4 - 0.2 * f),
                lens=56, fstop=1.2, focus=silex, first=CLAIRE)

    # --- the other two Wraiths. One of them is a flash, and then a gap.
    HIT = WING + 7
    for n, (x, y, z, roll) in enumerate(((-9.5, 1.4, -20, 14), (9.0, -1.6, -27, -10))):
        mate = film.model(*kit.WRAITH)
        for f in range(WING - 1, MERIAN + 1):
            g = f - WING
            film.place(mate, f, (x + 0.05 * g, y + 0.2 * math.sin(g * 0.3 + n), z - 0.25 * g), (2 - 4 * n, 0, roll + 0.7 * g * (1 - 2 * n)))
        film.key(0, 0.8, lamps=mate)
        film.show(mate, WING, HIT + 1 if n == 0 else MERIAN - 1)
        for side in (-1, 1):
            jet = kit.plume(film, mate, (side * 1.35, 0.05, 8.3), 0.6, 8.0, (WING - 1, MERIAN + 1), lambda f: 0.8)
            film.show(jet, WING, HIT + 1 if n == 0 else MERIAN - 1)
    centre = (-9.2, 1.4, -21.8)
    for k in range(3):
        kit.bolt(film, (26 - 3 * k, 24, -112 + 8 * k), (-9.2, 1.4, -22), HIT - 4 + k, 4, length=9, radius=0.12)
    kit.blast(film, centre, 4.8, HIT, life=24, watts=2200)
    kit.blast(film, kit.add(centre, (3.0, 0.6, 2.5)), 2.8, HIT + 3, life=20, watts=1200)
    kit.sparks(film, 170, (HIT, HIT + 2), centre, (0, 1, 4), (24, 18, 22), power=120, life=(9, 22), radius=(0.03, 0.09))
    # Its wings leave the fire on their own.
    for side in (-1, 1):
        wing = film.model(*kit.WRAITH, part=left_wing if side < 0 else right_wing)
        film.place(wing, HIT + 1, centre, (2, 0, 16))
        film.place(wing, MERIAN + 6, kit.add(centre, (side * 15, 5 + 3 * side, 9)), (90 * side, 130, 200))
        film.key(0, 0.0, lamps=wing)
        film.show(wing, HIT + 1, MERIAN - 1)
    film.camera(lambda f: (kit.add((1.2, 2.6, 6.0 - 0.12 * (f - WING)), kit.shake(f, ((HIT, 0.30),))),
                           (-3.2 - 0.12 * (f - WING), 0.6, -22), -3 + 0.3 * (f - WING)),
                lens=34, fstop=2.8, focus=wing, first=WING)

    # --- Merian. Everyone aboard.
    merian = film.model("Ships/Models/FtaMeshes.js", "osmium")
    film.place(merian, MERIAN - 1, (0, 0, -330), (62, -5, 5))
    film.place(merian, FRAMES, (0, -5, -330), (64.5, -8, 9))
    film.key(0, 0.35, lamps=merian)
    film.show(merian, MERIAN, SEALED)
    along = lambda u, up=0: (136 * u * math.sin(math.radians(-62)) * -1, 12 + up, -330 + 136 * u * math.cos(math.radians(62)))
    for n, (u, first, size) in enumerate(((-0.62, -6, 26), (-0.25, -1, 34), (0.12, 3, 44), (0.45, 6, 30), (0.0, 7, 60), (0.75, 9, 26))):
        kit.blast(film, along(u, 8 * math.sin(n * 2.1)), size, MERIAN + first, life=26, watts=700)
    for n in range(16):
        flame = kit.fire(film, along(film.random.uniform(-0.9, 0.9), film.random.uniform(-10, 16)), film.random.uniform(6, 15))
        film.show(flame, MERIAN, SEALED)
    kit.sparks(film, 260, (MERIAN, MERIAN + 9), lambda f: along(film.random.uniform(-0.7, 0.7)), (0, 10, 30), (70, 55, 60), power=70,
               life=(14, 34), radius=(0.35, 0.95), drag=0.9)
    film.camera(lambda f: (kit.add((10 + 0.3 * (f - MERIAN), -14, 0 - 1.1 * (f - MERIAN)), kit.shake(f, ((MERIAN + 7, 0.6),))),
                           (4, 8, -330), 5 - 0.3 * (f - MERIAN)), lens=44, first=MERIAN)


def left_wing(x, y, z, _):
    return x < -2.6


def right_wing(x, y, z, _):
    return x > 2.6


def finish(f, source, target):
    """Bleach the picture, then let the shutters close over it."""
    import random

    import numpy as np
    from PIL import Image

    picture = np.asarray(Image.open(source).convert("RGB")).astype(np.float32) / 255
    rows, columns = picture.shape[:2]
    unit = rows / 864
    dice = random.Random(f)
    start, first, last = next(m for m in reversed(MOMENTS) if f >= m[0])

    if f < SEALED:
        grey = picture @ np.array((0.30, 0.59, 0.11), np.float32)
        picture = grey[..., None] * 0.62 + picture * 0.38
        picture = np.clip(picture * 1.10 + 0.018, 0, 1) ** 0.92 * np.array((0.97, 1.0, 1.02), np.float32)
        # The first two frames of a moment arrive too bright, like an eye that opens.
        picture = np.clip(picture * (1 + 1.6 * math.exp(-(f - start) / 1.1)), 0, 1)
        # The signal is disturbed: colours apart, some lines slip.
        apart = round((2 + 7 * math.exp(-(f - start) / 1.5) + (4 if f >= first else 0)) * unit)
        picture = np.stack((np.roll(picture[..., 0], apart, 1), picture[..., 1], np.roll(picture[..., 2], -apart, 1)), -1)
        for _ in range(3 if f < first else 7):
            y, h = dice.randrange(rows), round(dice.uniform(3, 26) * unit)
            picture[y:y + h] = np.roll(picture[y:y + h], round(dice.gauss(0, 34) * unit), 1)
    else:
        picture = np.zeros_like(picture)

    # Shutters: strips of different height, each with its own moment, alternating sides.
    plan = random.Random(start + 5)
    edges = [0]
    while edges[-1] < 864:
        edges.append(edges[-1] + plan.choice((26, 34, 48, 62, 90)))
    cyan = np.array((0.20, 0.86, 1.0), np.float32)
    if f < SEALED:
        for n, (top, bottom) in enumerate(zip(edges, edges[1:])):
            shuts = first + (last - first - 3) * plan.random()
            u = kit.smooth((f - shuts + 1) / 3.2)
            if u <= 0:
                continue
            a, b = round(top * unit), min(rows, round(bottom * unit))
            edge = round(columns * u)
            span = slice(0, edge) if n % 2 else slice(columns - edge, columns)
            picture[a:b, span] = np.array((0.004, 0.007, 0.010), np.float32)
            if edge < columns:
                x = np.arange(columns)
                front = edge if n % 2 else columns - edge
                glow = np.exp(-np.abs(x - front) / (5 * unit)) + 0.25 * np.exp(-np.abs(x - front) / (60 * unit))
                picture[a:b] += (glow[None, :, None] * cyan)
            else:
                # Shut: a seam glows for two frames, then the strip is only black.
                left = max(0.0, 1 - (f - shuts - 2.2) / 3)
                picture[b - max(1, round(1.5 * unit)):b] += cyan * 0.55 * left
    else:
        # One line is left, it shortens and goes out.
        age = (f - SEALED) / (FRAMES - SEALED)
        y, x = np.mgrid[0:rows, 0:columns].astype(np.float32)
        half = columns * 0.5 * (1 - kit.smooth(age * 1.25)) + 1
        side = np.clip((half - np.abs(x - columns / 2)) / (columns * 0.05), 0, 1)
        away = np.abs(y - rows / 2)
        light = (np.exp(-(away / (1.3 * unit)) ** 2) * 1.5 + 0.22 * np.exp(-away / (16 * unit))) * side * (1 - age) ** 0.6
        picture += light[..., None] * cyan + np.clip(light - 0.8, 0, 1)[..., None] * 0.7
    noise = np.random.default_rng(f).normal(0, 0.006, picture.shape).astype(np.float32)
    Image.fromarray((np.clip(picture + noise, 0, 1) * 255 + 0.5).astype(np.uint8)).save(target)
