"""The plate goes into the pilot's own hand. Voss does not let go of the chain before he has said what it costs.

"Geschenkt ist die nicht, die arbeitest du ab. Los, schieb sie rein." starts on frame 10, "Los" on about 78.
"""
import math

import numpy as np

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 134
SAMPLES = 32
SOUND = []

LAID, GONE = 26, 84
AT, YAW = (0.02, 0, -1.93), 0.0
EYE = (0.015, 1.330, -0.700)
# The middle of the pilot's palm, and how the palm lies.
PALM = kit.gliding(((0, (0.075, 1.095, -1.220)), (16, (0.070, 1.120, -1.240)), (LAID, (0.068, 1.115, -1.240)), (LAID + 6, (0.068, 1.111, -1.237)), (62, (0.068, 1.113, -1.235)),
                    (GONE, (0.068, 1.112, -1.230)), (112, (0.064, 1.105, -1.190)), (133, (0.060, 1.100, -1.170))))
UP, FINGERS = (0.10, 0.93, 0.36), (-0.30, 0.10, -0.95)


def sight(f):
    breath = 0.004 * math.sin(f / 24 * math.tau / 2.5)
    return kit.add(EYE, (0, breath, 0)), kit.add((0.045, 1.170, -1.235), (0, 0.4 * breath - 0.025 * kit.smooth((f - 88) / 40), 0)), 0.6 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.0, 40, 0.38)
    dock.hall(film, FRAMES)
    dock.coaming(film)
    dock.nest(film)["lamps"] = 0.002
    _, glass, _ = dock.reader(film)
    film.key(0, 0.012, lamps=glass)
    dock.panel(film, (-0.75, 1.9, -0.9), (0.05, 1.05, -1.2), 5.0, dock.WARM, (0.5, 0.35))
    dock.panel(film, (0.95, 1.60, -1.30), (0.05, 1.05, -1.2), 6.0, dock.SODIUM, (0.2, 0.3))
    dock.panel(film, (-0.10, 1.85, -1.00), (0.07, 1.10, -1.24), 3.2, dock.WARM, (0.30, 0.20))
    dock.motes(film, (0.05, 1.10, -1.15), (0.28, 0.12, 0.14), 40, FRAMES, size=(0.0002, 0.0005))

    up, along = dock.Vector(UP).normalized(), dock.Vector(FINGERS).normalized()
    along = (along - up * along.dot(up)).normalized()
    across = along.cross(up)
    # The plate lies askew on the open hand, its eyelet towards Voss.
    in_hand = lambda f: tuple(dock.Vector(PALM(f)) + along * 0.008 - across * 0.007 + up * 0.0205)
    right_in, up_in = -across * 0.94 - along * 0.34, along * 0.94 - across * 0.34
    eyelet = lambda f: tuple(dock.Vector(in_hand(f)) + right_in * tags.EYELET[0] + up_in * tags.EYELET[1])

    HOLD = kit.gliding(((0, (0.050, 1.385, -1.305)), (14, (0.060, 1.300, -1.300)), (LAID, (0.050, 1.235, -1.315)), (LAID + 12, (0.030, 1.203, -1.345)), (52, (0.028, 1.197, -1.347)),
                        (60, (0.026, 1.205, -1.353)), (GONE, (0.028, 1.197, -1.347)), (GONE + 14, (0.040, 1.220, -1.400)), (133, (0.09, 1.185, -1.615))))

    count = 61
    middle = count // 2

    def pins(f):
        """Hanging from his fingers, then on the palm and still in his fingers, then only on the palm."""
        held = {0: HOLD(f), count - 1: kit.add(HOLD(f), (0.0022, 0.0010, 0.0010))} if f < GONE else {}
        if f >= LAID - 8:
            u = kit.smooth((f - LAID + 8) / 8)
            free = kit.add(HOLD(f), (0.0, -0.115, 0.0))
            held[middle] = kit.mix(free, eyelet(f), u)
        return held

    def palm(f, points):
        """The chain comes to rest on the hand: a shallow bowl with a round edge."""
        rel = points - np.array(PALM(f))
        s, t, h = rel @ np.array(along), rel @ np.array(across), rel @ np.array(up)
        r = np.hypot((s - 0.01) / 0.085, t / 0.043)
        floor = 0.0200 - 0.05 * np.maximum(0, r - 0.80) ** 2
        inside = (r < 1.35) & (h < floor) & (h > -0.05)
        return points + np.where(inside, floor - h, 0)[:, None] * np.array(up)

    line = tags.rope(count, 0.23, FRAMES, pins, weight={middle: 26}, solid=palm, damp=0.985)
    plate = tags.plate(film)
    for f in range(FRAMES + 1):
        eye = line[f, middle]
        hang = dock.Vector(tuple(line[f, middle - 7] + line[f, middle + 7] - 2 * eye)).normalized()
        a = math.radians(196 + 0.3 * f)
        side = dock.Vector((math.cos(a), 0, -math.sin(a)))
        side = (side - hang * side.dot(hang)).normalized()
        lean = math.radians(-38)
        r, u = side * math.cos(lean) + hang * math.sin(lean), hang * math.cos(lean) - side * math.sin(lean)
        k = kit.smooth((f - LAID + 8) / 9)
        r, u = r.lerp(right_in, k).normalized(), u.lerp(up_in, k).normalized()
        # His pull tilts it a little.
        tug = 0.10 * kit.smooth((f - 52) / 7) * (1 - kit.smooth((f - 64) / 8))
        u = (u + up * tug).normalized()
        at = dock.Vector(tuple(eye)) - r * tags.EYELET[0] - u * tags.EYELET[1]
        tags.lay(plate, f, tuple(at), tuple(r), tuple(u))
    tags.beads(film, line)

    you = tags.pilot(film)
    feet = (EYE[0], EYE[1] - 1.57, EYE[2] - 0.10)
    film.place(you.root, 0, feet, (180, 0, 0))
    mine = lambda p: dock.in_his_eyes(feet, 180, tuple(p))
    my_way = lambda d: dock.in_his_eyes((0, 0, 0), 180, tuple(d))
    opened, closed = (0.13, 0.10, 0.10, 0.0, 0.55), (0.55, 0.55, 0.52, 0.45, 0.1)
    for f in range(0, FRAMES + 1):
        wrist = dock.Vector(PALM(f)) - along * 0.075 - up * 0.020
        you.pose(f, {"R": (mine(wrist), my_way(along), my_way(up), (-0.5, 0.2, -0.8)), "L": ((0.45, 0.1, 0.8), (0, 0, -1), (0, 1, 0))},
                 {"R": kit.mix(opened, closed, kit.smooth((f - GONE - 4) / 16)), "L": (0.4, 0.3)})

    he = voss.actor("gabe", dict(belly=(13, 0, 0), chest=(17, 0, 0), neck=(8, 0, 0), head=(6, 0, 0)),
                    hands={"L": ((0.10, -0.60, 1.30), (-0.3, -0.75, -0.4), (-0.4, 0.1, -0.7)), "R": ((-0.13, 0.20, 1.010), (0.85, 0.1, -0.35), (0, 1, 0.1))},
                    grip={"L": (0.40, 0.75, 0.46, 0.5, 0.3), "R": (0.45, 0.4, 0.42, 0.3, 0.2)}, legs=True)
    there = lambda p: dock.in_his_eyes(AT, YAW, tuple(p))
    way = lambda d: dock.in_his_eyes((0, 0, 0), YAW, tuple(d))
    pinch, free = (0.46, 0.80, 0.50, 0.5, 0.2), (0.24, 0.35, 0.22, 0.1, 0.4)

    def left(f):
        grip = kit.mix(pinch, free, kit.smooth((f - GONE + 2) / 6))
        keep = he.touch("L", there(kit.add(HOLD(f), (0, 0.004, 0))), way((-0.38, -0.42, 0.82)), way((-0.45, -0.80, -0.35)), pinch, "pinch")
        return (*keep, 0.75, 0.25, -0.60)

    # The other hand rests on his back.
    right = lambda f: (-0.13, 0.20, 1.010, 0.85, 0.1, -0.35, 0, 1, 0.1, -0.85, 0.45, -0.25)
    look = dock.steady(((0, (0.0,)), (36, (0.0,)), (43, (1.0,)), (80, (1.0,)), (88, (0.0,)), (133, (0.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (14, 0, 0)), (90, (15, 0, 0)), (133, (10, 0, 0)))),
        "chest": kit.gliding(((0, (18, 0, 0)), (90, (19, 0, 0)), (133, (12, 0, 0)))),
        "neck": kit.gliding(((0, (10, 0, 0)), (36, (9, 0, 0)), (46, (4, 0, 0)), (80, (4, 0, 0)), (133, (8, 0, 0)))),
        "head": kit.gliding(((0, (10, 0, 0)), (36, (9, 0, 0)), (46, (-2, 0, 0)), (80, (-1, 0, 0)), (94, (6, 0, 0)), (133, (6, 0, 0))))},
        hands={"L": left, "R": right}, grip={"L": lambda f: kit.mix(pinch, free, kit.smooth((f - GONE + 2) / 6)), "R": lambda f: (0.52, 0.35, 0.50, 0.2, 0.25)},
        gaze=lambda f: kit.mix(there(PALM(f)), there(EYE), look(f)[0]), at=lambda f: AT, yaw=lambda f: (YAW,), step=1, seed=3.3)
    for f in (39, 70, 90):
        he.blink(f)
    eye = film.camera(sight, lens=30)
    dock.pull(film, eye, {0: 0.60, 36: 0.58, 133: 0.55}, {0: 4.0})
