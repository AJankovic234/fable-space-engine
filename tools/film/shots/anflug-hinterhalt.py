"""Frames 168–253. Ride over the Ocelots as they open fire on Merian."""
import math

import anflug_kit as flight
import schleier_kit as kit

FRAMES = 86
SAMPLES = 16
SOUND = [(0, "public/assets/sfx/prolog_sfx_flyby.mp3", -4),
         (6, "public/assets/sfx/laser_enemy.mp3", -7)]


def position(f, offset):
    # 128 m/s towards the convoy, from just over two kilometres away.
    return kit.add((-128 + f * 0.32, 164 - f * 0.42, -2390 + f * 5.31), offset)


def camera(f):
    u = kit.smooth((f + 10) / 105)
    eye = position(f, kit.mix((-9, 3, -28), (-6, 6, 18), u))
    aim = position(f, kit.mix((1, -0.5, 6), (-4, -1.5, 74), u))
    return kit.add(eye, kit.shake(f, ((6, 0.055), (14, 0.045)))), aim, 8 - 13 * u


def build(film):
    flight.sector(film)
    flight.convoy(film)
    for i, at in enumerate(((0, 0, 0), (17, 3, 10), (-18, -1, 21), (-14, 2, 55),
                            (7, -4, 48), (22, 6, 74), (-31, 5, 91), (3, 6, 118))):
        fighter = i >= 3
        kind = "margay" if fighter else "ocelot"
        ship = film.model("Ships/Models/AetherWingMeshes.js", "AetherWingMeshes_" + kind)
        for f in range(-1, FRAMES + 2):
            roll = 10 * math.sin(i * 3.2 + f / 31) + (12 if i % 2 else -12)
            film.place(ship, f, position(f, at), (176.55, -4.5, roll))
        for x in ((-1.6, 1.6) if fighter else (0,)):
            kit.plume(film, ship, (x, 0, 7.65 if fighter else 5.6), 0.78 if fighter else 0.63,
                      9.5, (-1, FRAMES + 2), lambda f: 0.85 + 0.12 * kit.flicker(f), color=(1, 0.14, 0.09))
        for first in (6 + i * 7, 14 + i * 7, 55 + i * 3):
            muzzle = kit.add(position(first, at), (0, -0.5, 7.9 if fighter else 6))
            kit.bolt(film, muzzle, (15 * i - 42, 18, -255), first, 86,
                     color=(1, 0.06, 0.065), length=17, radius=0.16, power=46)
            light = film.lamp((1, 0.04, 0.02), 0.8)
            film.attach(light, ship)
            film.place(light, 0, (0, -0.2, -8 if fighter else -6.5))
            for f, energy in ((first - 1, 0), (first, 1600), (first + 3, 0)):
                film.key(f, energy, light=light)
    film.camera(camera, lens=33)
