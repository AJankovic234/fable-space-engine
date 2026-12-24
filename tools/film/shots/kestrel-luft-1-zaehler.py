"""The louvres over the pit fall shut: nobody pays for the air of a man without a number.

Line 3 starts on frame 26. The strips of cloth on the outlet drop, the lamps on the meter go out one after the other.
Voss knocks on the meter, then he comes to the hatch and explains what a man without a number is here.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags

FRAMES = 236
SAMPLES = 28
SHUT = 10
SOUND = []

AT = kit.gliding(((0, (0.40, 0, -2.30)), (14, (0.38, 0, -2.31)), (30, (0.10, 0, -2.40)), (52, (-0.33, 0, -2.40)), (80, (-0.34, 0, -2.40)), (100, (-0.10, 0, -2.24)),
                  (124, (0.20, 0, -2.00)), (150, (0.22, 0, -1.96)), (235, (0.21, 0, -1.95))))
YAW = kit.gliding(((0, (6,)), (14, (2,)), (30, (-46,)), (52, (-66,)), (80, (-64,)), (100, (-24,)), (124, (3,)), (235, (4,))))
KNOCK = (62, 70)


def flow(f):
    """The louvres fall shut in a blow and shiver once."""
    if f <= SHUT:
        return 1.0
    return max(0.0, 1 - (f - SHUT) / 3) + (0.05 * math.exp(-(f - SHUT - 3) / 3) * abs(math.sin((f - SHUT) * 1.3)) if f > SHUT + 3 else 0)


def lit(f):
    return 8 if f < 56 else 7.4 if f < 61 else 7 if f < 118 else 6.4 if f < 122 else 6 if f < 180 else 5.4 if f < 184 else 5


def sight(f):
    breath = 0.006 * math.sin(f / 24 * math.tau / (3.4 - 0.7 * kit.smooth(f / 200)))
    eye = tuple(dock.HATCH - dock.OUT * (0.60 - 0.05 * kit.smooth(f / 60)) + dock.UP * (-0.03 + breath))
    aim = kit.gliding(((0, (-0.20, 1.98, -2.50)), (SHUT, (-0.22, 1.98, -2.50)), (24, (-0.42, 2.10, -2.55)), (50, (-0.52, 2.06, -2.55)), (84, (-0.48, 2.00, -2.55)),
                       (122, (0.02, 1.60, -2.20)), (235, (0.05, 1.55, -2.10))))(f)
    return eye, kit.add(aim, kit.shake(f, ((SHUT + 2, 0.012),))), 0.6 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    # From here this lamp would look like a ninth one on the meter.
    lamps["far left"][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, flow, lit)
    claw = dock.claw(film)
    film.place(claw, 0, (3.2, 5.4, -5.8), (24, 0, 0))
    dock.motes(film, (-0.2, 1.7, -2.2), (0.8, 0.5, 0.5), 90, FRAMES)
    dock.panel(film, (-1.5, 2.3, -0.5), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.1), (0.05, 1.5, -2.1), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-1.65, 2.1, -3.1), (0.0, 1.5, -2.1), 34, dock.SODIUM, (0.4, 0.6))
    dock.panel(film, (0.42, 1.30, -0.92), (0.15, 1.50, -1.85), 1.6, dock.WARM, (0.35, 0.25))

    he = tags.voss_at_the_hatch()
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    glass = (-0.800, 1.985, -2.585)

    def right(f):
        rest = (-0.285, -0.08, 0.850, 0, -0.35, -1, 0.9, 0, 0, -0.4, 0.4, -0.6)
        back = max(max(0.0, 1 - abs(f - k) / 4) for k in KNOCK)
        spot = kit.add(glass, (0.150 - 0.070 * back, 0.012 - 0.030 * (1 - back), 0.035))
        knock = (*there(f, spot), *way(f, (-0.93, 0.18, -0.25)), *way(f, (-0.12, -0.95, 0.2)), -0.5, 0.2, -0.8)
        rim = (*there(f, kit.add(dock.hatch_point(-0.22, -0.365, 0.165), (0, 0.030, -0.055))), *way(f, (0.10, -0.35, 0.92)), *way(f, (0, -0.95, -0.30)), -0.7, 0.3, -0.5)
        return kit.mix(kit.mix(rest, knock, kit.smooth((f - 34) / 22)), rim, kit.smooth((f - 78) / 44))

    def left(f):
        rest = (0.285, -0.08, 0.850, 0, -0.35, -1, -0.9, 0, 0, 0.4, 0.4, -0.6)
        rim = (*there(f, kit.add(dock.hatch_point(0.36, -0.350, 0.165), (0, 0.030, -0.055))), *way(f, (-0.10, -0.35, 0.92)), *way(f, (0, -0.95, -0.30)), 0.7, 0.3, -0.5)
        return kit.mix(rest, rim, kit.smooth((f - 92) / 34))

    eyes = lambda f: there(f, sight(f)[0])
    look = dock.steady(((0, (1.0,)), (SHUT + 2, (1.0,)), (SHUT + 7, (0.0,)), (96, (0.0,)), (104, (1.0,)), (235, (1.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (6, 0, 0)), (52, (3, 0, 0)), (84, (3, 0, 0)), (124, (13, 0, 0)), (235, (15, 0, 0)))),
        "chest": kit.gliding(((0, (9, 0, 0)), (16, (6, 0, -8)), (52, (2, 0, 6)), (84, (3, 0, 4)), (124, (17, 0, 0)), (235, (18, 0, 0)))),
        "neck": kit.gliding(((0, (6, 0, 0)), (12, (6, 0, 0)), (20, (-10, 0, -20)), (52, (-12, 0, -4)), (84, (-9, 0, -2)), (112, (4, 0, 4)), (235, (2, 0, 0)))),
        "head": kit.gliding(((0, (2, 0, -4)), (12, (2, 0, -4)), (19, (-14, 4, -34)), (52, (-13, 0, -6)), (62, (-9, 0, -4)), (84, (-11, 2, -4)), (108, (0, -2, 8)), (124, (-6, 0, 0)),
                             (150, (-4, 3, -3)), (178, (-5, 0, 3)), (196, (0, -3, 0)), (214, (3, -2, 0)), (235, (-3, 0, 0))))},
        hands={"R": right, "L": left},
        grip={"R": lambda f: kit.mix(kit.mix((0.35, 0.3, 0.30, 0.2, 0.3), (0.92, 0.85, 0.80, 0.4, 0.0), kit.smooth((f - 34) / 16)), (0.52, 0.35, 0.50, 0.2, 0.25), kit.smooth((f - 92) / 24)),
              "L": lambda f: kit.mix((0.35, 0.3, 0.30, 0.2, 0.3), (0.52, 0.35, 0.50, 0.2, 0.25), kit.smooth((f - 100) / 24))},
        gaze=lambda f: kit.mix(there(f, tags.HEAD if f < 40 else tags.METER), eyes(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=0.8)
    for f in (15, 58, 99, 133, 171, 212):
        he.blink(f)

    eye = film.camera(sight, lens=27)
    dock.pull(film, eye, {0: 1.9, SHUT + 2: 1.9, 26: 2.7, 84: 2.5, 122: 1.30, 235: 1.22}, {0: 2.4, 26: 3.2, 84: 3.2, 122: 2.2, 235: 2.2})


def finish(f, source, target):
    # The air gets thin: the picture narrows with every breath.
    tight = kit.smooth((f - 90) / 150)
    dock.through_lids(source, target, max(0.0, 0.13 * tight + 0.05 * tight * math.sin(f / 24 * math.tau / 2.4)))
