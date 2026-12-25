"""The pilot pushes the plate into the reader. On frame LIT the lamp comes on: the stamp of the engine.

Seen from between his own eyes, close. Voss' last words run on over the first second. The thumb is in front of the plate and
two fingers behind it, close to its upper edge: only so the glove clears the housing until the plate is in.
"""
import math

import numpy as np

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 92
SAMPLES = 32
LIT = 58
SOUND = []


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.0, 40, 0.38)
    dock.hall(film, FRAMES)
    dock.coaming(film)
    dock.nest(film)["lamps"] = 0.002
    lamp, glass, place = dock.reader(film)
    for f, u in ((0, 0.012), (LIT - 1, 0.012), (LIT, 1.25), (LIT + 2, 0.55), (LIT + 4, 1.1), (LIT + 9, 1.0), (FRAMES, 1.0)):
        film.key(f, u, lamps=glass)
        film.key(f, 0.62 * max(0, u - 0.012), light=lamp)
    # Four holes, four lights: the reader counts the number aloud.
    front = dock.reader_frame()[3]
    pitch = -math.degrees(math.atan2(front.y, front.z))
    for k in range(4):
        dot = dock.Pile().box(place(-0.030 + 0.020 * k, -0.012, 0.0214), (0.0058, 0.0085, 0.0006), (0, pitch, 0)).build(film, dock.glow(dock.AMBER, 2.2), name="digit")
        for f, u in ((0, 0.0), (LIT + 4 + 5 * k, 0.0), (LIT + 5 + 5 * k, 1.0), (FRAMES, 0.9)):
            film.key(f, u, lamps=dot)
    dock.panel(film, (-0.75, 1.9, -0.9), tuple(place(0, 0.08, 0)), 5.0, dock.WARM, (0.5, 0.35))
    dock.panel(film, (0.95, 1.55, -1.25), tuple(place(0, 0.08, 0)), 6.0, dock.SODIUM, (0.2, 0.3))
    strip = dock.panel(film, (-0.30, 1.55, -1.45), tuple(place(0, 0.06, 0)), 1.2, dock.WARM, (0.35, 0.05))
    strip.visible_glossy = True
    dock.motes(film, tuple(place(0, 0.12, 0.10)), (0.28, 0.14, 0.14), 40, FRAMES, size=(0.0002, 0.0005))

    # The plate leads: turned into the slot, pushed down, a click.
    spot = kit.gliding(((0, (0.066, 0.118, 0.150)), (15, (0.022, 0.122, 0.045)), (25, (0.003, 0.108, 0.002)), (31, (0.0, 0.094, -0.0035)), (41, (0.0, 0.066, -0.0035)), (49, (0.0, 0.0610, -0.0035)),
                        (LIT - 2, (0.0, 0.0345, -0.0035)), (LIT + 2, (0.0, 0.0355, -0.0035)), (FRAMES, (0.0, 0.0355, -0.0035))))
    tilt = kit.gliding(((0, (-0.24, 0.55)), (15, (-0.09, 0.20)), (27, (0.0, 0.0)), (FRAMES, (0.0, 0.0))))
    _, right, up, out = dock.reader_frame()

    def lying(f):
        x, y, z = spot(f)
        roll, back = tilt(f)
        r = (right + up * roll).normalized()
        u = (up - out * back - right * roll).normalized()
        return place(x, y, z), r, u, r.cross(u)

    plate = tags.plate(film)
    for f in range(0, FRAMES + 1):
        c, r, u, _ = lying(f)
        tags.lay(plate, f, tuple(c), tuple(r), tuple(u))

    # Its chain hangs down over the reader.
    count = 85
    origin = place(0, 0, 0)

    def eyelet(f):
        c, r, u, n = lying(f)
        return tuple(c + r * tags.EYELET[0] + u * tags.EYELET[1])

    def body(f, points):
        rel = points - np.array(origin)
        x, y, z = rel @ np.array(right), rel @ np.array(up), rel @ np.array(out)
        inside = (np.abs(x) < 0.115) & (y < 0.034) & (y > -0.08) & (z < 0.0235) & (z > -0.02)
        to_top, to_front = 0.034 - y, 0.0235 - z
        over = inside & (to_top < to_front)
        return points + np.where(over, to_top, 0)[:, None] * np.array(up) + np.where(inside & ~over, to_front, 0)[:, None] * np.array(out)

    forward = lambda f, p: np.tile(np.array(out) * 5.5, (len(p), 1))
    line = tags.rope(count, 0.29, FRAMES, lambda f: {0: eyelet(f), count - 1: kit.add(eyelet(f), (0.0018, 0.0006, 0.0010))}, wind=forward, solid=body, damp=0.96)
    tags.beads(film, line)

    you, g = tags.pilot(film), voss.GRIPS
    feet = kit.gliding(((0, (0.050, -0.352, -0.890)), (30, (0.050, -0.352, -0.925)), (LIT, (0.050, -0.358, -0.935)), (FRAMES, (0.050, -0.352, -0.900))))
    steps = []
    for f in range(0, FRAMES + 1):
        film.place(you.root, f, feet(f), (180, 0, 0))
        mine = lambda p: dock.in_his_eyes(feet(f), 180, tuple(p))
        my_way = lambda d: dock.in_his_eyes((0, 0, 0), 180, tuple(d))
        c, r, u, n = lying(min(f, LIT + 1))
        # Later the hand opens, lifts off and sinks back to the right.
        away = kit.smooth((f - LIT - 8) / 24)
        held = c + r * 0.034 + u * (0.030 + 0.030 * away) + n * 0.075 * away + r * 0.070 * away
        above = u * math.cos(math.radians(12)) + r * math.sin(math.radians(12))
        ways = you.around("R", g["card"], my_way(-n * 0.88 + above * 0.47), my_way(above))
        relaxed = my_way((-0.35, 0.05, -0.93)), my_way((-0.35, -0.90, 0.10))
        fingers, palm = (kit.mix(a, b, 0.7 * away) for a, b in zip(ways, relaxed))
        steps.append((f, {"R": you.touch("R", mine(held), fingers, palm, g["card"], "three", firm=2 - 1.4 * away), "L": you.loose("L")}))
    ways = you.rehearse([({}, reach) for _, reach in steps])
    for (f, reach), way in zip(steps, ways):
        let = kit.smooth((f - LIT - 5) / 9)
        you.pose(f, reach, {"R": kit.mix(g["card"], g["rest"], let), "L": g["rest"]}, None, way)

    def sight(f):
        u = kit.smooth(f / FRAMES)
        eye = kit.add(kit.mix((-0.010, 1.245, -0.770), (-0.020, 1.215, -0.810), u), (0, 0.0025 * math.sin(f / 24 * math.tau / 2.5), 0))
        aim = place(*kit.gliding(((0, (0.030, 0.082, 0.05)), (30, (0.018, 0.064, 0.02)), (LIT, (0.006, 0.050, 0.01)), (FRAMES, (-0.004, 0.044, 0.01))))(f))
        return eye, tuple(aim), 0.6 * math.sin(f * 0.03)

    film.camera(sight, lens=47, fstop=4.0, focus=plate)


def finish(f, source, target):
    # His sight narrows until the lamp is on and the air comes back.
    dock.through_lids(source, target, 0.05 + 0.13 * kit.smooth(f / LIT))
