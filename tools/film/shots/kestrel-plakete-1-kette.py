"""Voss lets the plate drop out of his fist into its chain, right in front of the pilot.

Line "Kestrel vier. Die hat 'nem Kurier gehört. Bei dem war ich zu spät" starts on frame 14. The focus leaves the
plate when he comes to the part about himself.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 140
SAMPLES = 32
SOUND = []

FALL = 2
AT = kit.gliding(((0, (-0.10, 0, -1.95)), (60, (-0.11, 0, -1.93)), (139, (-0.12, 0, -1.94))))
YAW = kit.gliding(((0, (-3,)), (139, (-5,))))
HOLD = kit.gliding(((0, (0.150, 1.252, -1.305)), (FALL + 5, (0.150, 1.238, -1.305)), (40, (0.148, 1.234, -1.300)), (90, (0.154, 1.226, -1.300)), (139, (0.158, 1.220, -1.304))))


def sight(f):
    breath = 0.005 * math.sin(f / 24 * math.tau / 2.6)
    eye = tuple(dock.HATCH - dock.OUT * (0.55 - 0.03 * kit.smooth(f / 139)) + dock.UP * (0.02 + breath))
    return eye, kit.add((0.045, 1.372, -1.75), (0.004 * math.sin(f * 0.05), 0, 0)), 0.5 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    lamps["far left"][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 4 if f < 70 else 3.4 if f < 74 else 3)
    dock.motes(film, (0.0, 1.35, -1.4), (0.4, 0.25, 0.25), 60, FRAMES, size=(0.0003, 0.0008))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -2.0), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.85), 1.4, dock.WARM, (0.35, 0.25))
    # For the steel: a strip it can mirror while it turns.
    strip = dock.panel(film, (0.70, 1.35, -0.90), (0.15, 1.10, -1.30), 1.6, dock.WARM, (0.10, 0.45))
    strip.visible_glossy = True
    dock.panel(film, (0.20, 1.30, -0.80), (0.15, 1.10, -1.30), 1.7, dock.WARM, (0.34, 0.16)).visible_glossy = True

    plate = tags.plate(film)
    spin = lambda f: 200 + 300 * (1 - math.exp(-max(0, f - FALL) / 34)) + 26 * math.sin(max(0, f - FALL) * 0.045)
    line, poses = tags.dangling(film, plate, FRAMES, HOLD, spin, length=0.105, caught=(FALL, lambda f: kit.add(HOLD(f), (-0.004, -0.030, 0.012))))
    for f, (c, r, u) in enumerate(poses):
        tags.lay(plate, f, c, r, u)
    tags.beads(film, line)

    he = voss.actor("kette", dict(belly=(10, 0, 0), chest=(14, 0, 0), neck=(4, 0, 0), head=(0, 0, 0)),
                    hands={"L": ((0.20, -0.56, 1.30), (-0.3, -0.75, 0.25), (-0.5, 0.1, -0.6)), "R": ((-0.30, -0.46, 1.08), (0.2, -0.95, -0.2), (0, 0.2, -1))},
                    grip={"L": (0.92, 0.85, 0.62, 0.35, 0.0), "R": (0.45, 0.4, 0.42, 0.3, 0.2)})
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    key, fist = (0.92, 0.85, 0.62, 0.35, 0.0), (1.0, 0.95, 0.98, 0.5, 0.0)

    def left(f):
        keep = kit.add(HOLD(f), (0, 0.006, 0))
        return (*he.touch("L", there(f, keep), way(f, (-0.42, -0.10, 0.90)), way(f, (-0.62, -0.62, -0.30)), key, "pinch"), 0.65, 0.15, -0.80)

    def right(f):
        return (*there(f, kit.add(dock.hatch_point(-0.30, -0.365, 0.165), (0, 0.030, -0.055))), *way(f, (0.10, -0.35, 0.92)), *way(f, (0, -0.95, -0.30)), -0.7, 0.3, -0.5)

    eyes = lambda f: there(f, sight(f)[0])
    look = dock.steady(((0, (1.0,)), (16, (1.0,)), (22, (0.0,)), (62, (0.0,)), (69, (1.0,)), (100, (1.0,)), (106, (0.0,)), (139, (0.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (13, 0, 0)), (139, (14, 0, 0)))),
        "chest": kit.gliding(((0, (16, 0, 0)), (139, (18, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (24, (3, 0, 3)), (70, (1, 0, 0)), (108, (9, 0, 3)), (139, (11, 0, 3)))),
        "head": kit.gliding(((0, (-4, 0, 0)), (16, (-4, 0, 0)), (26, (11, 2, 5)), (60, (10, 2, 5)), (72, (-4, 0, 0)), (98, (-3, -2, 0)), (110, (13, -3, 4)), (139, (15, -3, 5))))},
        hands={"L": left, "R": right},
        grip={"L": lambda f: kit.mix(fist, key, kit.smooth((f - FALL + 3) / 5)), "R": lambda f: (0.52, 0.35, 0.50, 0.2, 0.25)},
        gaze=lambda f: kit.mix(there(f, poses[min(f, FRAMES)][0]), eyes(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=2.8)
    for f in (20, 66, 104, 127):
        he.blink(f)
    eye = film.camera(sight, lens=34)
    dock.pull(film, eye, {0: 0.60, 62: 0.59, 80: 1.16, 139: 1.15}, {0: 2.0})
