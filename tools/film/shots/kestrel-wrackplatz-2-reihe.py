"""Along the lane: three of the four hulls a new pilot can start with, as they stand in Voss's yard.

The fourth, the cutter, has the last shot for itself. Voss warns of AETHER from frame 14 on.
"""
import math

import dock_kit as dock
import schleier_kit as kit

FRAMES = 132
SAMPLES = 28
SOUND = []
SIZE = 2.4


def sight(f):
    u = f / (FRAMES - 1)
    eye = kit.gliding(((0, (2.6, 1.35, -19.0)), (66, (1.3, 1.55, -25.2)), (131, (0.2, 1.75, -31.4))))(f)
    aim = kit.gliding(((0, (-5.2, 2.1, -29.0)), (40, (-3.2, 2.0, -31.5)), (80, (3.6, 2.0, -35.5)), (131, (0.6, 2.2, -44.0))))(f)
    return kit.add(eye, (0.010 * math.sin(f * 0.11), 0.012 * math.sin(f * 0.23), 0)), aim, 0.5 * math.sin(f * 0.03)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.105, 0.072, 0.044), 9.0, 110, 0.62)
    dock.yard(film, without=("bomber", "hauler", "clamp", "beryllium", "kingfisher", "niob"))
    # Each lacks something else: a drive, a wing tip, half of its skin.
    hauler = dock.wreck(film, dock.SHIPS["hauler"], (-7.4, 1.62, -30.0), (-34, 0, 1.5), SIZE, lambda x, y, z, _: not (z > 1.0 and x > 0.9), 1.0)
    sparrow = dock.wreck(film, dock.SHIPS["sparrow"], (6.3, 1.50, -36.5), (38, -1, -2.0), SIZE, dock.torn((0.95, 0, 0.2, 1.75), 0.10, 5), 0.9)
    king = dock.wreck(film, dock.SHIPS["kingfisher"], (-4.6, 1.70, -44.0), (24, 0, -1.0), SIZE, lambda x, y, z, _: not (z > 1.15 and x < -0.95), 0.9)
    legs, blocks = dock.Pile(), dock.Pile()
    for (x, _, z), yaw in (((-7.4, 0, -30.0), -34), ((6.3, 0, -36.5), 38), ((-4.6, 0, -44.0), 24)):
        c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        for a, b in ((0.0, -2.6), (-1.6, 1.8), (1.6, 1.8)):
            dock.stand(legs, x + a * c + b * s, z + b * c - a * s, 0.92, 0.9, yaw)
    legs.build(film, dock.steel((0.40, 0.20, 0.040), 0.5, 0.45), 0.008)
    # A work lamp for every hull, so each one gets its moment.
    for at, aim, watts in (((-7.6, 4.8, -22.6), (-7.0, 1.8, -29.5), 620), ((8.6, 5.0, -29.4), (6.2, 1.7, -36.0), 640), ((-8.6, 4.6, -38.6), (-4.6, 1.9, -43.6), 560)):
        dock.lantern(film, at, aim, watts, dock.WARM, size=0.22, angle=84, beam=0.10, reach=5.0, glare=36)
        blocks.bar((at[0], 0, at[2]), (at[0], at[1], at[2]), 0.05, 0.05, (1, 0, 0))
        for a in (0, 120, 240):
            blocks.bar((at[0], 0.9, at[2]), (at[0] + 0.6 * math.cos(math.radians(a)), 0, at[2] + 0.6 * math.sin(math.radians(a))), 0.035, 0.035)
    blocks.build(film, dock.steel((0.055, 0.050, 0.045), 0.35, 0.6, 0.6))
    clutter, drums = dock.Pile(), dock.Pile()
    for x, z, half, yaw in ((-1.9, -25.4, (0.55, 0.38, 0.40), 20), (3.6, -30.4, (0.6, 0.42, 0.45), -20), (-1.4, -38.0, (0.5, 0.36, 0.4), 12)):
        dock.chest(clutter, (x, 0, z), half, yaw)
    clutter.build(film, dock.steel((0.085, 0.080, 0.045), 0.5, 0.45), 0.01)
    for x, z in ((3.0, -27.6), (3.6, -27.9), (-2.6, -34.6)):
        dock.barrel(drums, (x, 0, z))
    drums.build(film, dock.steel((0.20, 0.045, 0.022), 0.55, 0.5))
    dock.panel(film, (7.5, 8.0, -24.0), (-4, 2.0, -31.0), 700, dock.SODIUM, (2.0, 2.0))
    dock.panel(film, (-8.5, 8.0, -34.0), (5, 2.0, -37.0), 700, (0.80, 0.87, 0.96), (2.0, 2.0))
    dock.welding(film, (4.9, 2.3, -38.6), (0, FRAMES - 1), watts=520, towards=(-0.5, 0.3, 0.7), seed=2, rate=3.0)
    dock.welding(film, (12.2, 2.6, -48.0), (0, FRAMES - 1), watts=900, towards=(-0.6, 0.2, 0.7), seed=5, rate=1.5)
    dock.motes(film, (0.5, 1.7, -25.5), (2.6, 1.0, 4.0), 110, FRAMES, size=(0.0010, 0.0032))

    eye = film.camera(sight, lens=27)
    dock.pull(film, eye, {0: 12.0, 131: 12.5}, {0: 2.8})
