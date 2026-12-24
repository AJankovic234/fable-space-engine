"""The pilot pushes the plate into the reader. On frame LIT the lamp comes on: the stamp of the engine.

Seen from between his own eyes, close.
"""
import math

import numpy as np

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags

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
    spot = kit.gliding(((0, (0.050, 0.150, 0.075)), (14, (0.016, 0.128, 0.022)), (26, (0.002, 0.112, -0.0025)), (34, (0.0, 0.106, -0.0035)), (50, (0.0, 0.050, -0.0035)),
                        (LIT - 2, (0.0, 0.0345, -0.0035)), (LIT + 2, (0.0, 0.0355, -0.0035)), (FRAMES, (0.0, 0.0355, -0.0035))))
    tilt = kit.gliding(((0, (-0.26, 0.42)), (14, (-0.10, 0.14)), (30, (0.0, 0.0)), (FRAMES, (0.0, 0.0))))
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

    you = tags.pilot(film)
    eye0 = (0.055, 1.275, -0.720)
    feet = (eye0[0], eye0[1] - 1.57, eye0[2] - 0.14)
    film.place(you.root, 0, feet, (180, 0, 0))
    mine = lambda p: dock.in_his_eyes(feet, 180, tuple(p))
    my_way = lambda d: dock.in_his_eyes((0, 0, 0), 180, tuple(d))
    pinch, free = (0.44, 0.78, 0.50, 0.45, 0.15), (0.26, 0.40, 0.24, 0.2, 0.3)
    for f in range(0, FRAMES + 1):
        c, r, u, n = lying(min(f, LIT + 1))
        let = kit.smooth((f - LIT - 5) / 6)
        edge = c + r * 0.034 + u * 0.024
        hold = you.touch("R", mine(edge), my_way(-u * 0.35 - r * 0.52 - n * 0.75), my_way(-r * 0.70 + u * 0.55 - n * 0.10), pinch, "pinch")
        away = kit.smooth((f - LIT - 8) / 26)
        wrist = kit.add(hold[:3], my_way(u * 0.05 + r * 0.10 + n * 0.09), away)
        you.pose(f, {"R": (wrist, hold[3:6], hold[6:9], (-0.6, 0.25, -0.75)), "L": ((0.45, 0.1, 0.8), (0, 0, -1), (0, 1, 0))}, {"R": kit.mix(pinch, free, let), "L": (0.4, 0.3)})

    def sight(f):
        u = kit.smooth(f / FRAMES)
        eye = kit.add(kit.mix((0.010, 1.235, -0.775), (0.000, 1.205, -0.815), u), (0, 0.0025 * math.sin(f / 24 * math.tau / 2.5), 0))
        aim = place(*kit.gliding(((0, (0.012, 0.085, 0.03)), (50, (0.004, 0.052, 0.01)), (FRAMES, (-0.010, 0.040, 0.01))))(f))
        return eye, tuple(aim), 0.6 * math.sin(f * 0.03)

    film.camera(sight, lens=52, fstop=4.0, focus=plate)
