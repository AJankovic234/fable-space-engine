"""The air comes back: louvres open, ribbons fly, one lamp after the other.

"Na also. Und jetzt atme, Kestrel vier." starts on frame 26 and lasts about 2.8 seconds.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags

FRAMES = 124
SAMPLES = 28
OPEN = 9
SOUND = []

AT = kit.gliding(((0, (0.20, 0, -1.98)), (88, (0.21, 0, -1.98)), (104, (0.27, 0, -2.10)), (123, (0.52, 0, -2.42))))
YAW = kit.gliding(((0, (2,)), (86, (3,)), (104, (40,)), (123, (112,))))


def flow(f):
    """They stick, then they give way."""
    if f < OPEN:
        return 0.0
    return min(1.0, 0.16 * kit.smooth((f - OPEN) / 2) + 0.84 * kit.smooth((f - OPEN - 5) / 5)) - 0.06 * math.exp(-max(0, f - OPEN - 10) / 5) * math.sin(max(0, f - OPEN - 10) * 0.9)


def lit(f):
    return 1.0 if f < OPEN + 4 else min(8.0, 1 + math.floor((f - OPEN - 4) / 5.0 + 1))


def sight(f):
    # He takes a breath, the first deep one.
    deep = 0.022 * kit.smooth((f - 22) / 20) * (1 - kit.smooth((f - 52) / 26))
    breath = 0.004 * math.sin(f / 24 * math.tau / 3.6) + deep
    eye = tuple(dock.HATCH - dock.OUT * 0.57 + dock.UP * (-0.02 + breath))
    aim = kit.gliding(((0, (-0.36, 2.02, -2.50)), (18, (-0.36, 2.03, -2.50)), (44, (-0.10, 1.84, -2.35)), (90, (-0.06, 1.82, -2.32)), (123, (0.02, 1.80, -2.35))))(f)
    return eye, kit.add(aim, kit.shake(f, ((OPEN, 0.006), (OPEN + 7, 0.010)))), 0.5 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    lamps["far left"][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, flow, lit)
    claw = dock.claw(film)
    film.place(claw, 0, (3.2, 5.4, -5.8), (24, 0, 0))
    # The dust shows the draught as well.
    dock.motes(film, (-0.3, 1.8, -2.1), (0.8, 0.5, 0.5), 110, FRAMES, drift=(0.22, 0.16, 0.20))
    dock.panel(film, (-1.5, 2.3, -0.5), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.1), (0.05, 1.5, -2.1), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-1.65, 2.1, -3.1), (0.0, 1.5, -2.1), 34, dock.SODIUM, (0.4, 0.6))
    dock.panel(film, (0.42, 1.30, -0.92), (0.15, 1.50, -1.85), 1.6, dock.WARM, (0.35, 0.25))

    he = tags.voss_at_the_hatch()
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    rest = lambda side: (side * 0.285, -0.08, 0.850, 0, -0.35, -1, -side * 0.9, 0, 0, side * 0.4, 0.4, -0.6)

    def rim(f, x):
        return (*there(f, kit.add(dock.hatch_point(x, -0.350, 0.165), (0, 0.030, -0.055))), *way(f, (-0.4 * x, -0.35, 0.92)), *way(f, (0, -0.95, -0.30)), math.copysign(0.7, x), 0.3, -0.5)

    # Two knocks on the frame before he goes.
    knock = lambda f: sum(max(0.0, 1 - abs(f - k) / 3) for k in (82, 88))
    right = lambda f: kit.mix(kit.add(rim(f, -0.22), (0, 0, 0.030 * knock(f)) + (0,) * 9), rest(-1), kit.smooth((f - 92) / 14))
    left = lambda f: kit.mix(rim(f, 0.36), rest(1), kit.smooth((f - 78) / 18))
    eyes = lambda f: there(f, sight(f)[0])
    look = dock.steady(((0, (0.0,)), (30, (0.0,)), (37, (1.0,)), (92, (1.0,)), (99, (0.0,)), (123, (0.0,))))
    away = lambda f: tags.HEAD if f < 70 else (1.6, 1.7, -5.0)
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (13, 0, 0)), (86, (14, 0, 0)), (106, (6, 0, 0)), (123, (3, 0, 0)))),
        "chest": kit.gliding(((0, (15, 0, -4)), (34, (17, 0, 0)), (86, (17, 0, 0)), (106, (8, 0, 6)), (123, (5, 0, 4)))),
        "neck": kit.gliding(((0, (-6, 0, -16)), (28, (-6, 0, -16)), (42, (2, 0, 0)), (92, (3, 0, 0)), (106, (3, 0, 10)), (123, (3, 0, 4)))),
        "head": kit.gliding(((0, (-13, 3, -28)), (28, (-13, 3, -28)), (41, (-4, 0, 0)), (62, (-4, 2, 0)), (70, (3, 0, 0)), (76, (6, 0, 0)), (84, (-3, 0, 0)), (92, (-2, 0, 2)), (106, (0, 0, 16)), (123, (0, 0, 8))))},
        hands={"R": right, "L": left},
        grip={"R": lambda f: kit.mix((0.52, 0.35, 0.50, 0.2, 0.25), (0.35, 0.3, 0.30, 0.2, 0.3), kit.smooth((f - 92) / 12)),
              "L": lambda f: kit.mix((0.52, 0.35, 0.50, 0.2, 0.25), (0.35, 0.3, 0.30, 0.2, 0.3), kit.smooth((f - 78) / 14))},
        gaze=lambda f: kit.mix(there(f, away(f)), eyes(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=4.2)
    for f in (33, 66, 97):
        he.blink(f)
    eye = film.camera(sight, lens=27)
    dock.pull(film, eye, {0: 2.6, 28: 2.6, 46: 1.24, 92: 1.24, 123: 1.6}, {0: 3.0, 46: 2.2})


def finish(f, source, target):
    # The narrow picture opens again with the first deep breath.
    dock.through_lids(source, target, 0.18 * (1 - kit.smooth((f - 16) / 30)))
