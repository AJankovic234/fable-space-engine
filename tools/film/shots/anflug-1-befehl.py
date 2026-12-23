"""Wraith 01 gives the order. The only view of the battle is in the pilot's visor."""
import math

import schleier_kit as kit

FRAMES = 67  # 2.77 s of private radio, rounded to the closest frame
SAMPLES = 20
SOUND = [(0, "public/assets/sfx/prolog_shadow_order.mp3", 0)]


def sight(f):
    u = kit.smooth((f + 14) / 90)
    eye = kit.mix((0.71, 0.045, 0.79), (0.25, 0.012, 0.77), u)
    return eye, kit.mix((-0.076, -0.024, 0.08), (0.018, 0.006, 0.12), u), 4.0 - 5.0 * u


def build(film):
    film.sky((0.001, 0.002, 0.005), (0.028, 0.034, 0.062), ambient=0.11)
    shell, visor = kit.pilot(film)
    # Head follows a salvo, turns to the nose of the ship, then nods on "ein".
    for f, yaw, pitch, roll in ((-1, 23, 3, 5), (10, 22, 3, 4), (26, 13, 1, 2),
                                (39, -5, -2, -2), (49, -4, -1, -2), (57, -3, 5, 0), (67, -2, 1, 0)):
        film.place(shell, f, (0.012 * math.sin(math.radians(yaw)), 0, 0), (yaw, pitch, roll))

    for z in (-0.48, -0.04):
        film.tube([(0.51 * math.cos(k * math.pi / 32), -0.26 + 0.8 * math.sin(k * math.pi / 32), z)
                   for k in range(33)], 0.024, (0.042, 0.047, 0.06), metal=0.75)
    for side in (-1, 1):
        film.tube([(side * 0.50, -0.16, -0.7), (side * 0.50, -0.16, 0.85)],
                  0.028, (0.038, 0.044, 0.05), metal=0.6)
        for i in range(7):
            film.box((0.235 * side, 0.105 - 0.022 * i, -0.063), (0.008, 0.002, 0.001),
                     (0.14, 0.50, 0.7), glow=2.8 if i < 4 else 0.35)
    film.sun((-0.48, 0.55, -0.78), 6.0, (0.7, 0.84, 1.0), angle=3)
    for at, color, keys in (
        ((-0.42, 0.10, 0.16), (1.0, 0.36, 0.10),
         ((0, 2), (6, 9), (8, 84), (10, 23), (14, 38), (22, 4), (37, 1), (40, 35), (46, 1))),
        ((0.31, -0.24, 0.34), kit.CYAN, ((0, 7), (29, 11), (48, 13), (58, 24), (66, 18))),
        ((0.32, 0.32, -0.16), (0.58, 0.78, 1), ((0, 34), (67, 42))),
    ):
        light = film.lamp(color, 0.12)
        light.visible_glossy = at[2] < 0
        film.place(light, 0, at)
        for f, power in keys:
            film.key(f, power, light=light)

    # Reflected cockpit instruments, behind the camera. The two halves go dark on command.
    for side in (-1, 1):
        canopy = film.tube([(side * 1.6, 0.12, 0.7), (side * 1.4, 0.71, 0.93),
                            (side * 0.70, 0.9, 1.45), (side * 0.23, 0.9, 1.47)],
                           0.039, (0.58, 0.80, 1.0), glow=5)
        canopy.visible_diffuse = False
        for i in range(10):
            x = side * (0.25 + i * 0.042)
            line = film.tube([(x, -0.37, 1.48), (x, -0.43 if i % 4 else -0.50, 1.48)],
                             0.007, kit.CYAN, glow=24)
            line.visible_diffuse = False
            film.show(line, 0, 45 + i)
    for first, y, x in ((-3, 0.16, -1.6), (2, 0.20, -1.6), (16, 0.02, -1.3),
                        (26, 0.12, -1.3), (29, 0.16, -1.3), (34, 0.05, -1.8)):
        streak = kit.bolt(film, (x, y, 1.75), (1.45, y - 0.30, 1.75), first, 14,
                          color=(1.0, 0.27, 0.12), length=0.68, radius=0.015, power=85)
        streak.visible_diffuse = False
    film.camera(sight, lens=39, fstop=2.4, focus=visor)
