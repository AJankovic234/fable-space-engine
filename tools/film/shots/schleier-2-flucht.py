"""Frames 60 to 83: the Wraith runs from the battle, straight at the lens. Merian dies behind it."""
import math

import schleier_kit as kit

FRAMES = 24
SPEED = 4.0  # metres per frame, like the 96 m/s of the engine

SOUND = []


def ship_at(f):
    return 0.5 * math.sin(f * 0.21), 0.35 * math.sin(f * 0.33 + 1), -SPEED * f


def camera(f):
    # The lens flies ahead and loses ground: the ship grows until it fills the frame.
    ahead = 25.0 - 10.0 * kit.smooth(f / 26)
    x, y, z = ship_at(f)
    eye = (-7.6 + 0.07 * f, 6.6 - 0.09 * f, z - ahead)
    eye = kit.add(eye, kit.shake(f, ((2, 0.10), (11, 0.22), (18, 0.10))))
    return eye, (x * 0.4 + 0.6, 2.1 - 0.02 * f, z + 3), -9 + 0.3 * f


def build(film):
    film.sky(low=(0.0012, 0.0014, 0.0030), high=(0.050, 0.030, 0.052), ambient=0.022)
    film.sun((-0.70, 0.62, -0.18), 2.5, (0.84, 0.92, 1.0))
    film.sun((0.55, 0.25, 0.80), 2.4, (1.0, 0.46, 0.20), angle=6)
    film.haze((0.020, 0.013, 0.016), 150, 2600, 0.58)

    ship = film.model(*kit.WRAITH)
    for f in range(-1, 26):
        film.place(ship, f, ship_at(f), (2.5 * math.sin(f * 0.23), 1.2 * math.sin(f * 0.31), 17 - 0.8 * f + 2 * math.sin(f * 0.8)))
        # The jump field charges: light runs along the edges, stronger with every pulse.
        film.key(f, 0.25 + 0.04 * f + 0.6 * kit.flicker(f, 0.9, 0.31), lamps=ship)
    kit.smoulder(film, ship, (0, 24), watts=700, puffs=7, away=(1.6, 0.9, 26), size=4.2, density=2.2)
    kit.sparks(film, 90, (-8, 22), lambda f: kit.add(ship_at(f), kit.WOUND), (3, 3, 30), (4, 4, 14), power=80, life=(7, 16),
               radius=(0.012, 0.03))
    for side in (-1, 1):
        kit.plume(film, ship, (side * 1.35, 0.05, 8.3), 0.62, 9.0, (-1, 26), lambda f, s=side: (0.9 if s < 0 else 0.45 + 0.4 * kit.flicker(f)))

    # --- the fleets, low behind the ship because the lens looks down on it
    merian = film.model("Ships/Models/FtaMeshes.js", "osmium")
    hulk = lambda f: (-84 + 0.1 * f, -62 - 0.15 * f, 520)
    film.place(merian, 0, hulk(0), (72, -8, 14))
    film.place(merian, 24, hulk(24), (73.5, -9, 16))
    film.key(0, 0.10, lamps=merian)
    tilgung = film.model("Ships/Models/AetherFleetMeshes.js", "smilodon")
    film.place(tilgung, 0, (330, -10, 1150), (31, -2, -3))
    film.place(tilgung, 24, (318, -11, 1126))
    panther = film.model("Ships/Models/AetherFleetMeshes.js", "panther")
    film.place(panther, 0, (-330, 40, 1500), (-22, -4, 4))
    # The main battery cuts the Merian open.
    for first, last, end in ((3, 9, (-52, -52, 505)), (13, 20, (-114, -62, 512))):
        for dy in (0, 7):
            lance = film.tube([(222, -14 + dy, 880), end], 1.0, (1.0, 0.20, 0.26), sides=8, glow=30)
            film.show(lance, first, last)
        kit.blast(film, end, 30, first, watts=900)
        kit.blast(film, kit.add(end, (18, 10, 0)), 20, first + 4, watts=900)
    for n in range(26):
        a = film.random.uniform(-125, 125)
        kit.fire(film, (-84 + a, -48 + film.random.uniform(-12, 12), 512 + a * 0.32), film.random.uniform(5, 17), heat=0.8)
    for n in range(6):
        soot = film.smoke((0.10, 0.09, 0.09), 0.045, seed=30 + n * 3)
        film.place(soot, 0, (-174 + 34 * n, -22 + 14 * (n % 3), 520), ((0, 1, 0), n * 60), 34 + 6 * n)
        film.place(soot, 24, (-170 + 34 * n, -15 + 14 * (n % 3), 520))

    # --- two hunters on its tail and what they send after it
    for n, (dx, dy, dz, roll) in enumerate(((13, 1.5, 58, -26), (-10, 4.5, 92, 30))):
        hunter = film.model("Ships/Models/AetherWingMeshes.js", "AetherWingMeshes_ocelot")
        for f in range(-1, 26):
            x, y, z = ship_at(f)
            film.place(hunter, f, (dx + 1.4 * math.sin(f * 0.16 + n), dy + 0.8 * math.sin(f * 0.2 + n), z + dz - 0.55 * f),
                       (4 * math.sin(f * 0.16 + n), -3, roll + 9 * math.sin(f * 0.18 + n)))
        for k in range(4):
            first = -3 + 6 * k + 3 * n
            z0 = ship_at(first)[2] + dz - 6
            aim = (film.random.uniform(-1, 11), film.random.uniform(-4, 7))
            for side in (-1, 1):
                kit.bolt(film, (dx + side * 1.6, dy - 0.4, z0), (aim[0] + side * 1.6, aim[1], z0 - 190), first, 11, length=6, radius=0.07)

    film.camera(camera, lens=35, fstop=4, focus=ship)
