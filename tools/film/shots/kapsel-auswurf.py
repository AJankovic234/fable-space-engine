"""The Wraith ejects the capsule and erases itself. Drop-in for frames 239 to 383 of prolog-schleier.mp4.

Frame 30 fires the bolts and frame 95 is the implosion, like ejectAt and implodeAt in
PrologueSimulation.fs. The capsule flies the path the engine uses, slowed for the longer lens.
"""
import math

FRAMES = 145
EJECT, SURGE, IMPLODE = 30, 74, 95

SOUND = [
    (EJECT, "public/assets/sfx/prolog_sfx_capsule_eject.mp3", 0),
    (EJECT + 16, "public/assets/sfx/prolog_23_wraith_destruct.mp3", 0),
    (IMPLODE - 26, "public/assets/sfx/prolog_sfx_wraith_implode.mp3", -2),
]

CYAN, EMBER = (0.10, 0.80, 1.0), (1.0, 0.34, 0.07)


def smooth(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def mix(a, b, u):
    return tuple(p + (q - p) * u for p, q in zip(a, b))


def ship_at(f):
    return (0.012 * f, 0.004 * f, -0.030 * f)


def capsule_at(f):
    """Up out of the spine, then a slow drift towards the camera."""
    t = max(0.0, (f - EJECT) / 24)
    burst = 1 - math.exp(-t * 2.4)
    x, y, z = ship_at(min(f, EJECT))
    return (x + 1.9 * burst + 1.05 * t, y + 1.3 + 3.3 * burst + 0.10 * t, z + 0.6 + 1.6 * burst + 1.55 * t)


def camera(f):
    # Close on the wounded engine, back out for the ejection, then stay with the capsule.
    out = smooth((f - 4) / 40)
    eye = mix((8.6, 5.2, 15.5), (11.5, 6.6, 21.0), out)
    follow = smooth((f - EJECT + 6) / 22)
    alone = smooth((f - IMPLODE - 4) / 34)
    target = mix(mix((0.6, 0.7, 1.0), mix(ship_at(f), capsule_at(f), 0.62), follow), capsule_at(f), 0.55 * alone)
    eye = mix(eye, (eye[0] - 0.6, eye[1] - 0.5, eye[2] - 2.4), smooth((f - 60) / 84))
    # The blast reaches the camera a moment after it is seen.
    kick = sum(a * math.exp(-(f - at) / 5) for at, a in ((EJECT, 0.10), (IMPLODE + 3, 0.16)) if f >= at)
    eye = (eye[0] + kick * math.sin(f * 2.9), eye[1] + kick * math.cos(f * 3.7), eye[2])
    return eye, target, 2.5 - 4 * smooth(f / 144)


def build(film):
    film.sky(low=(0.0010, 0.0016, 0.0030), high=(0.010, 0.017, 0.028), ambient=0.035)
    film.sun((-0.55, 0.50, 0.35), 4.2, (1.0, 0.95, 0.88))
    film.sun((0.75, 0.15, -0.80), 2.2, (0.46, 0.68, 1.0), angle=3)

    # --- the Wraith
    ship = film.model("Ships/Models/StealthWingMeshes.js", "StealthWingMeshes_wraith")
    for f in range(-1, IMPLODE + 1, 4):
        film.place(ship, f, ship_at(f), (4 + 0.05 * f, 0.03 * f, -9 - 0.10 * f))
    # It folds into a point within a third of a second.
    x, y, z = ship_at(IMPLODE)
    film.place(ship, IMPLODE - 5, size=1)
    film.place(ship, IMPLODE - 1, size=0.72)
    film.place(ship, IMPLODE + 3, size=0.01)
    film.show(ship, 0, IMPLODE + 3)
    # Dead in space with flickering seams, then everything comes back at once.
    for f in range(0, SURGE, 3):
        film.key(f, 0.05 + 0.12 * abs(math.sin(f * 0.9) * math.sin(f * 0.37)), lamps=ship)
    film.key(IMPLODE - 3, 1.6, lamps=ship)

    # --- wound on the starboard engine: embers, sparks, smoke
    wound = (2.6, 0.9, 3.4)
    fire = film.lamp(EMBER, 0.25)
    film.place(fire, 0, wound)
    for f in range(0, SURGE, 2):
        film.key(f, 90 + 260 * abs(math.sin(f * 1.7) * math.cos(f * 0.63)), light=fire)
    film.key(IMPLODE - 4, 0, light=fire)
    for n in range(150):
        start = film.random.randint(-14, IMPLODE - 26) if n < 80 else EJECT + film.random.randint(-1, 1)
        origin = wound if n < 80 else (0.2, 1.7, 0.4)
        spread = (film.random.uniform(1.5, 8), film.random.uniform(-2, 5), film.random.uniform(-1, 7)) if n < 80 else \
            tuple(film.random.gauss(m, s) for m, s in ((0.5, 5.5), (6.5, 3.5), (0.8, 5.5)))
        life = film.random.randint(9, 24)
        spark = film.ball(film.random.uniform(0.010, 0.026), (1.0, 0.45, 0.12), 60)
        film.place(spark, start, origin, size=1)
        film.place(spark, start + life, tuple(o + v * life / 24 for o, v in zip(origin, spread)), size=0.2)
        film.show(spark, max(0, start), start + life)
        if start < 0:
            film.show(spark, 0, start + life)
    for n in range(7):
        puff = film.smoke((0.34, 0.33, 0.33), 0, seed=n * 3.1)
        start = -40 + n * 16
        film.place(puff, start, wound, ((0, 1, 0), n * 40), 0.35)
        film.place(puff, start + 74, (wound[0] + 7.5, wound[1] + 0.8, wound[2] + 6.5), ((0.3, 1, 0), n * 40 + 60), 3.4)
        film.key(start, 0, density=puff)
        film.key(start + 10, 1.5, density=puff)
        film.key(start + 74, 0, density=puff)
        film.show(puff, max(0, start), start + 73)

    # --- the ejection: bolts, cold gas, capsule
    bolt = film.lamp((1.0, 0.62, 0.30), 0.3)
    film.place(bolt, 0, (0.3, 2.6, 0.6))
    for f, watts in ((EJECT - 1, 0), (EJECT, 9000), (EJECT + 2, 3800), (EJECT + 8, 0)):
        film.key(f, watts, light=bolt)
    for n, (sx, sz) in enumerate(((-0.9, -1.3), (0.9, -1.3), (-0.9, 1.6), (0.9, 1.6))):
        flash = film.ball(0.09, (1.0, 0.66, 0.34), 260)
        film.place(flash, EJECT - 1, (sx, 1.35, sz), size=0.05)
        film.place(flash, EJECT + 1, (sx * 1.3, 1.7, sz * 1.1), size=1)
        film.place(flash, EJECT + 5, (sx * 1.9, 2.4, sz * 1.3), size=0.05)
        film.show(flash, EJECT - 1, EJECT + 5)
        gas = film.smoke((0.80, 0.88, 0.95), 0, seed=20 + n)
        lean = (sz, 0, -sx)
        film.place(gas, EJECT, (sx, 1.4, sz), (lean, 40), (0.4, 0.8, 0.4))
        film.place(gas, EJECT + 12, (sx * 2.4, 3.2, sz * 1.8), (lean, 48), (1.5, 3.1, 1.5))
        film.place(gas, EJECT + 52, (sx * 4.4, 4.9, sz * 2.8), (lean, 62), (3.4, 5.6, 3.4))
        for f, d in ((EJECT - 1, 0), (EJECT + 2, 4.0), (EJECT + 14, 0.9), (EJECT + 52, 0)):
            film.key(f, d, density=gas)
        film.show(gas, EJECT, EJECT + 51)

    capsule = film.model("Story/Prologue/PrologueModels.js", "obsidianCapsuleMesh")
    for f in range(EJECT - 2, FRAMES + 2):
        t = max(0, f - EJECT) / 24
        film.place(capsule, f, capsule_at(f), ((0.35, 0.85, 0.25), 24 + 25 * t))
    film.show(capsule, EJECT - 2)

    # --- the Wraith erases its traces
    for side in (-1, 1):
        drive = film.lamp(CYAN, 0.5)
        film.attach(drive, ship)
        film.place(drive, 0, (side * 1.35, 0, 9.4))
        for f, u in ((SURGE - 8, 0), (SURGE + 6, 0.35), (IMPLODE - 3, 1), (IMPLODE + 2, 0)):
            film.key(f, 5000 * u, light=drive)
    heart = film.ball(1.0, (0.30, 0.90, 1.0), 220)
    film.place(heart, IMPLODE - 7, ship_at(IMPLODE - 7), size=0.03)
    film.place(heart, IMPLODE, (x, y, z), size=0.30)
    film.place(heart, IMPLODE + 3, size=0.42)
    film.place(heart, IMPLODE + 9, size=0.01)
    film.show(heart, IMPLODE - 7, IMPLODE + 9)
    # Thin gas makes the light visible: drawn in by the collapse, thrown out again by the flash.
    for n in range(3):
        veil = film.smoke((0.55, 0.85, 1.0), 0, seed=40 + n * 5)
        lean = (0.2 * n - 0.2, 1, 0.3)
        film.place(veil, IMPLODE - 14, (x, y, z), (lean, n * 120), 10)
        film.place(veil, IMPLODE + 1, turn=(lean, n * 120 + 50), size=3.2)
        film.place(veil, IMPLODE + 8, turn=(lean, n * 120 + 70), size=7.5)
        film.place(veil, IMPLODE + 30, turn=(lean, n * 120 + 90), size=10)
        for f, d in ((IMPLODE - 14, 0), (IMPLODE + 1, 0.55), (IMPLODE + 8, 0.16), (IMPLODE + 30, 0)):
            film.key(f, d, density=veil)
        film.show(veil, IMPLODE - 13, IMPLODE + 29)
    flare = film.lamp(CYAN, 1.0)
    film.place(flare, 0, (x, y, z))
    for f, watts in ((IMPLODE - 9, 0), (IMPLODE - 1, 9000), (IMPLODE + 3, 34000), (IMPLODE + 9, 6000), (IMPLODE + 24, 0)):
        film.key(f, watts, light=flare)
    # What is left: glitter that was pulled in and drifts on.
    for n in range(110):
        a, b = film.random.uniform(0, math.tau), film.random.uniform(-1, 1)
        ring = math.sqrt(1 - b * b)
        way = (ring * math.cos(a), b, ring * math.sin(a))
        reach = film.random.uniform(2.5, 9)
        mote = film.ball(film.random.uniform(0.012, 0.03), CYAN, 26)
        film.place(mote, IMPLODE + 3, (x, y, z), size=1)
        film.place(mote, IMPLODE + 12, tuple(o + w * reach for o, w in zip((x, y, z), way)))
        film.place(mote, IMPLODE + 46, tuple(o + w * reach * 1.35 for o, w in zip((x, y, z), way)), size=0.1)
        film.show(mote, IMPLODE + 3, IMPLODE + 46)

    # --- the belt of Gütsel
    for n in range(260):
        near = n < 16
        far = film.random.uniform(45, 95) if near else film.random.uniform(110, 900)
        a = film.random.uniform(-1.15, 1.15) - 0.45
        at = (far * math.sin(a), far * film.random.uniform(-0.30, 0.34), -far * math.cos(a))
        size = film.random.uniform(1.2, 5.5) if near else (1.2 + 26 * film.random.random() ** 4) * (far / 300) ** 0.6
        stone = film.model("Engine/Rendering/AsteroidMeshes.js", "rock", 0, film.random.randrange(10), rock=True)
        axis = tuple(film.random.uniform(-1, 1) for _ in range(3))
        turn = film.random.uniform(0, 360)
        film.place(stone, 0, at, (axis, turn), size)
        film.place(stone, FRAMES, (at[0] + film.random.uniform(-0.6, 0.6), at[1], at[2]), (axis, turn + film.random.uniform(-14, 14)))

    film.camera(camera, lens=42, fstop=5.6, focus=ship)
