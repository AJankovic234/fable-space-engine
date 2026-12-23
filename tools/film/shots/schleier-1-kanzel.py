"""Frames 0 to 59: the last hit, then the machine takes the stick away from the pilot.

Frame 0 is the CanopyHit of the engine. Nobody ever sees a face: the visor carries the battle.
"""
import math

import schleier_kit as kit

FRAMES = 60
DEAD, TAKEN = 33, 37

SOUND = [(0, "public/assets/sfx/prolog_sfx_canopy.mp3", -3),
         (32, "public/assets/sfx/prolog_sfx_phase_charge.mp3", -4)]


def alarm(f):
    """Red emergency light: dead for a moment after the hit, then two beats per second."""
    if f < 7 or f >= DEAD:
        return 0.0
    beat = 0.5 - 0.5 * math.cos((f - 7) / 24 * math.tau * 1.9)
    return beat ** 1.6


def camera(f):
    push = kit.smooth(f / 75)
    eye = kit.mix((0.30, 0.035, 1.16), (0.10, -0.015, 0.92), push)
    eye = kit.add(eye, kit.shake(f, ((0, 0.035), (15, 0.007))))
    return eye, (0.012, -0.022, 0.0), -5 + 6 * push


def build(film):
    film.sky(low=(0.0010, 0.0014, 0.0026), high=(0.012, 0.014, 0.024), stars=1.2, ambient=0.006)
    film.sun((-0.80, 0.55, -0.55), 5.0, (0.95, 0.97, 1.0), angle=1.5)

    shell, visor = kit.pilot(film)
    # The hit throws the head to the side. It comes up again when the light turns.
    for f, yaw, pitch, roll in ((-1, 4, 2, 0), (0, 4, 2, 0), (3, 19, -7, -11), (8, 15, -15, -9), (20, 9, -13, -5),
                                (DEAD, 8, -12, -4), (TAKEN + 8, 2, -1, -1), (60, 0, 1, 0)):
        film.place(shell, f, (0.012 * math.sin(math.radians(yaw)), 0, 0), (yaw, pitch, roll))

    # --- canopy frame, rails, side consoles
    dark = dict(metal=0.6, rough=0.45)
    for z, r in ((-0.55, 0.020), (0.34, 0.016)):
        film.tube([(0.62 * math.cos(math.pi * k / 24), -0.26 + 0.82 * math.sin(math.pi * k / 24), z) for k in range(25)],
                  r, (0.020, 0.023, 0.028), **dark)
    for side in (-1, 1):
        film.tube([(side * 0.62, -0.26, -1.0), (side * 0.62, -0.26, 0.9)], 0.026, (0.022, 0.025, 0.030), **dark)
        film.tube([(side * 0.36, 0.44, -1.0), (side * 0.36, 0.44, 0.34)], 0.011, (0.022, 0.025, 0.030), **dark)
        film.box((side * 0.50, -0.44, 0.10), (0.13, 0.10, 0.75), (0.016, 0.018, 0.022), bevel=0.02, rough=0.6)
    lamps = []
    for n in range(46):
        side = -1 if n % 2 else 1
        at = (side * film.random.uniform(0.40, 0.60), -0.335, film.random.uniform(-0.45, 0.42))
        lamps.append((film.box(at, (film.random.choice((0.004, 0.010, 0.018)), 0.004, 0.004), (0.12, 0.80, 1.0), glow=9), n))
    for lamp, n in lamps:
        for f in range(0, DEAD, 3):
            film.key(f, 0.0 if f < 6 else 0.5 * (math.sin(f * 1.3 + n * 2.1) > 0.2), lamps=lamp)
        film.key(DEAD, 0, lamps=lamp)
        on = TAKEN + 2 + (n * 7) % 14
        film.key(on, 0, lamps=lamp)
        film.key(on + 1, 1, lamps=lamp)

    # --- light on the pilot
    left = film.lamp((1.0, 0.055, 0.025), 0.05)
    film.place(left, 0, (-0.42, -0.30, 0.42))
    right = film.lamp((1.0, 0.055, 0.025), 0.05)
    film.place(right, 0, (0.46, -0.22, 0.30))
    cold = film.lamp(kit.CYAN, 0.10)
    film.place(cold, 0, (0.0, -0.42, 0.55))
    # A lamp this close would show up in the visor as a ball.
    cold.visible_glossy = False
    blast = film.lamp((1.0, 0.60, 0.28), 0.10)
    film.place(blast, 0, (-0.52, 0.16, 0.30))
    for f in range(0, 60):
        film.key(f, 9.0 * alarm(f), light=left)
        film.key(f, 4.0 * alarm(f - 3), light=right)
    for f, w in ((0, 260), (1, 420), (4, 120), (9, 8), (14, 0), (15, 60), (17, 6), (20, 0)):
        film.key(f, w, light=blast)
    for f, w in ((TAKEN, 0), (TAKEN + 1, 4.5), (TAKEN + 3, 0.6), (TAKEN + 9, 3.0), (60, 5.0)):
        film.key(f, w, light=cold)

    # --- what the visor sees. All of it stands behind the lens.
    def mirrored(points, r, color, glow):
        line = film.tube(points, r, color, sides=6, glow=glow)
        line.visible_diffuse = False
        return line

    instruments = [mirrored([(x0, y, 1.35), (x1, y, 1.35)], 0.006, (1.0, 0.10, 0.05), 26)
                   for x0, x1, y in ((-0.50, -0.20, -0.42), (-0.44, -0.26, -0.47), (0.16, 0.52, -0.42),
                                     (0.24, 0.40, -0.47), (-0.10, 0.08, -0.46))]
    for line in instruments:
        for f in range(0, 60):
            film.key(f, 0.12 * (f > 5 and f < DEAD) + alarm(f), lamps=line)
    # Hostile fire and burning hulls out there.
    for n, (f, x0, y0, x1, y1) in enumerate(((9, -1.6, 0.9, -0.3, 0.35), (13, 1.8, 0.8, 0.5, 0.25), (18, -1.9, 0.3, -0.7, 0.2),
                                             (22, 0.2, 1.2, 0.1, 0.45), (27, 1.4, 1.1, 0.35, 0.5))):
        bolt = film.tube([(-0.18, 0, 0), (0.18, 0.0, 0)], 0.010, (1.0, 0.25, 0.20), sides=6, glow=130)
        lean = math.degrees(math.atan2(y1 - y0, x1 - x0))
        film.place(bolt, f, (x0, y0, 2.4), ((0, 0, 1), lean))
        film.place(bolt, f + 4, (x1, y1, 2.0))
        film.show(bolt, f, f + 4)
    for f, x, y, r in ((6, 0.9, 0.75, 0.34), (17, -1.1, 0.95, 0.42), (25, 0.35, 1.15, 0.30)):
        fire = film.ball(1.0, (1.0, 0.42, 0.13), 22)
        film.place(fire, f, (x, y, 2.6), size=0.05)
        film.place(fire, f + 3, size=r)
        film.place(fire, f + 11, size=0.04)
        film.show(fire, f, f + 11)
    # The takeover: one line climbs over the visor, then a thin horizon stays.
    sweep = mirrored([(-1.3, 0, 0), (1.3, 0, 0)], 0.010, (0.45, 0.92, 1.0), 75)
    film.place(sweep, TAKEN, (0, -0.75, 1.5))
    film.place(sweep, TAKEN + 11, (0, 1.25, 1.5))
    film.show(sweep, TAKEN, TAKEN + 11)
    for x0, x1, y, at in ((-0.62, -0.16, 0.06, 6), (0.16, 0.62, 0.06, 6), (-0.16, -0.16, 0.0, 8), (-0.70, -0.34, -0.42, 9),
                          (0.34, 0.70, -0.42, 9), (-0.70, -0.46, -0.47, 11), (0.46, 0.70, -0.47, 11)):
        line = mirrored([(x0, y, 1.4), (x1 if x1 != x0 else x0 + 0.001, y, 1.4)], 0.0055, (0.18, 0.84, 1.0), 38)
        film.show(line, TAKEN + at)
    ring = film.tube([(0.115 * math.cos(math.tau * k / 60), 0.06 + 0.115 * math.sin(math.tau * k / 60), 1.4)
                      for k in range(60)], 0.0045, (0.55, 0.95, 1.0), sides=6, closed=True, glow=42)
    ring.visible_diffuse = False
    film.show(ring, TAKEN + 8)

    # --- the hit: splinters of glass, sparks, thin smoke
    burst = (-0.50, 0.10, 0.14)
    kit.sparks(film, 150, (0, 3), burst, (1.1, 0.15, 0.55), (0.9, 0.8, 0.7), life=(8, 26), radius=(0.0008, 0.0022), power=120)
    kit.sparks(film, 60, (14, 18), (-0.47, -0.30, 0.10), (0.35, 1.1, 0.35), (0.45, 0.5, 0.4), life=(7, 18),
               radius=(0.0007, 0.0018), power=120)
    for n in range(40):
        size = film.random.uniform(0.004, 0.017)
        chip = film.shape([(0, 0, 0), (size, 0.2 * size, 0), (0.3 * size, size * film.random.uniform(0.6, 1.6), 0)], [(0, 1, 2)],
                          (0.10, 0.13, 0.15), metal=0.9, rough=0.06, smooth=False)
        axis = tuple(film.random.uniform(-1, 1) for _ in range(3))
        way = (film.random.uniform(0.2, 1.5), film.random.gauss(0.1, 0.5), film.random.uniform(-0.2, 1.1))
        film.place(chip, 0, burst, (axis, 0))
        film.place(chip, 6, kit.add(burst, way, 0.22), (axis, 170))
        film.place(chip, 60, kit.add(burst, way, 0.95), (axis, 420))
    for n in range(3):
        wisp = film.smoke((0.50, 0.50, 0.52), 0, seed=6 + 4 * n)
        film.place(wisp, 2, (-0.42, -0.20 + 0.06 * n, -0.02), ((0, 0, 1), n * 70), 0.10)
        film.place(wisp, 66, (-0.12 + 0.20 * n, 0.12, -0.10), ((0.2, 0, 1), n * 70 + 50), 0.46)
        for f, d in ((2, 0), (10, 5.0), (40, 2.2), (66, 1.0)):
            film.key(f, d, density=wisp)
        film.show(wisp, 3, 59)

    # --- behind him the Merian burns
    merian = film.model("Ships/Models/FtaMeshes.js", "osmium")
    film.place(merian, 0, (-215, 58, -560), (63, 4, -7))
    film.key(0, 0.4, lamps=merian)
    for n in range(12):
        fire = film.ball(film.random.uniform(3, 9), (1.0, 0.42, 0.13), 30)
        film.place(fire, 0, (-215 + film.random.uniform(-110, 110), 62 + film.random.uniform(-12, 22), -560 + film.random.uniform(-40, 60)))
        for f in range(0, 60, 4):
            film.place(fire, f, size=film.random.uniform(0.5, 1.2))

    film.camera(camera, lens=50, fstop=2.2, focus=visor)
