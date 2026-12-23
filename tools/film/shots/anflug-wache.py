"""First impacts from the port bow, then the flight leader's silent watch.

The cut at frame 44 is the order prompt in the game. The preview waits another
50 frames here. In the game the player alone decides how long the wait lasts.
"""
import anflug_kit as flight
import schleier_kit as kit

FRAMES = 94
HOLD = 44
SAMPLES = 18
SOUND = [(7, "public/assets/sfx/lowFrequency_explosion_000.ogg", -8),
         (31, "public/assets/sfx/explosionCrunch_001.ogg", -12)]


def build(film):
    flight.sector(film)
    flight.convoy(film)
    for i, (hit, at) in enumerate(((7, (-26, 13, -346)), (19, (198, 14, -350)), (31, (-39, 21, -263)),
                                   (48, (215, -4, -284)), (66, (-192, 46, -315)), (81, (29, 19, -197)))):
        for dx in (0, 7):
            kit.bolt(film, (-284 + 95 * i + dx, 212, -1990), kit.add(at, (dx, 0, 0)),
                     hit - 72, 72, color=(1, 0.075, 0.06), length=84, radius=0.78, power=42)
        kit.blast(film, at, 12, hit, life=19, watts=850)
        if i in (0, 2):
            kit.sparks(film, 52, (hit, hit + 3), at, (-36, 22, -18), (54, 46, 61),
                       power=60, life=(8, 21), radius=(0.07, 0.2))
    for i in range(9):
        kit.bolt(film, (-38 if i % 2 else 215, 8, -375), (-420 + 121 * i, 260, -1700),
                 29 + i * 7, 51, color=(1, 0.61, 0.19), length=52, radius=0.48, power=30)

    def impact(f):
        eye = (-168 + 1.15 * f, 57 + 0.5 * f, -507 + 0.6 * f)
        return kit.add(eye, kit.shake(f, ((7, 0.7), (31, 1.2)))), (6, 12, -302), -7 + f * 0.17

    film.camera(impact, lens=37)
    # Looking out of Wraith 01. The canopy and console stay on this side of the cloak.
    for side in (-1, 1):
        rail = film.tube([(side * x, 78 + y, 360 + z) for x, y, z in
                          ((0.32, -0.5, -0.55), (0.50, -0.20, -0.83), (0.56, 0.18, -0.8), (0.23, 0.5, -0.68))],
                         0.041, (0.025, 0.027, 0.038), metal=0.84)
        film.show(rail, HOLD)
        for i in range(4):
            diode = film.box((side * (0.35 + i * 0.012), 77.716 + i * 0.017, 359.27),
                             (0.007, 0.002, 0.004), (0.09, 0.38, 0.57), glow=2)
            film.show(diode, HOLD)
    # A quiet breath while Three waits for a decision.
    def watch(f):
        u = kit.smooth((f - HOLD) / (FRAMES - HOLD))
        return (0.02 * u, 78 + 0.015 * u, 360 - 0.045 * u), (43 - 26 * u, 14, -260), 1.5 - u

    cam = film.camera(watch, lens=26, first=HOLD)
    cam.data.dof.use_dof = True
    cam.data.dof.focus_distance = 620
    cam.data.dof.aperture_fstop = 2.8
