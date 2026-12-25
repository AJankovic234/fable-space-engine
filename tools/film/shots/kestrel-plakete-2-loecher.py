"""Close to the steel: no name, only four holes. Behind them the lamps of the air meter go out.

"Er braucht sie nicht mehr. Du kriegst damit Luft, Sprit und 'nen Liegeplatz, und AETHERs Drohnen lassen dich durch."
Starts on frame 2, about 7.5 seconds.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags

FRAMES = 184
SAMPLES = 40
SOUND = []

HOLD = kit.gliding(((0, (0.060, 1.905, -1.900)), (60, (0.062, 1.903, -1.899)), (130, (0.058, 1.904, -1.901)), (183, (0.060, 1.905, -1.900))))


def sight(f):
    u = f / 183
    a = math.radians(kit.mix((27.0,), (44.0,), kit.smooth(u))[0])
    far = kit.mix((0.390,), (0.325,), kit.smooth(u))[0]
    aim = (0.066, 1.762 + 0.003 * u, -1.900)
    return (aim[0] + far * math.sin(a), aim[1] - 0.020, aim[2] + far * math.cos(a)), kit.add(aim, (-0.012, 0, 0)), 0.0


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    lamps["far left"][1].hide_render = True
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 3 if f < 58 else 2.4 if f < 64 else 2 if f < 132 else 1.4 if f < 140 else 1)
    dock.motes(film, (0.06, 1.79, -1.92), (0.12, 0.07, 0.10), 60, FRAMES, size=(0.0001, 0.0003), drift=(0.012, 0.010, 0.006))
    # Two strips to mirror and one light through the holes.
    for at, watts, size, color in (((0.62, 2.00, -1.60), 1.5, (0.07, 0.50), dock.WARM), ((-0.10, 1.62, -1.45), 0.45, (0.30, 0.06), (0.80, 0.86, 0.95)), ((-0.42, 2.02, -2.30), 2.6, (0.10, 0.30), dock.SODIUM)):
        dock.panel(film, at, (0.062, 1.78, -1.900), watts, color, size).visible_glossy = True

    plate = tags.plate(film)
    # Nearly still at first, so that one can read it, then once around.
    spin = kit.gliding(((0, (24,)), (40, (30,)), (78, (52,)), (122, (208,)), (150, (246,)), (183, (256,))))
    line, poses = tags.dangling(film, plate, FRAMES, HOLD, lambda f: spin(f)[0], length=0.095)
    for f, (c, r, u) in enumerate(poses):
        tags.lay(plate, f, c, r, u)
    tags.beads(film, line)
    film.camera(sight, lens=62, fstop=3.2, focus=plate)
