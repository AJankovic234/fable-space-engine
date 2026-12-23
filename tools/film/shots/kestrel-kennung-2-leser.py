"""Film frames 174 to 377: the plate of Kestrel four, wiped clean and pushed into the reader.

Seen by the pilot over the edge of the hatch. Line 4 began six frames before the cut. The lamp lights on
frame 155 (329 of the film), that is the stamp of the engine: KENNUNG ZUGEWIESEN.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import voss

FRAMES = 204
SAMPLES = 28
LIT = 155
SOUND = [(-6, "public/assets/sfx/kestrel_wake_04_voss.mp3", 0), (LIT, "public/assets/sfx/kestrel_sfx_stamp.mp3", 0)]
AT, YAW = (0.07, 0, -2.00), 2.0


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.0, 40, 0.38)
    dock.hall(film, FRAMES)
    dock.coaming(film)
    dock.nest(film)["lamps"] = 0.002
    lamp, glass, place = dock.reader(film)
    for f, u in ((0, 0.012), (LIT - 1, 0.012), (LIT, 1.25), (LIT + 2, 0.55), (LIT + 4, 1.1), (LIT + 9, 1.0), (203, 1.0)):
        film.key(f, u, lamps=glass)
        film.key(f, 0.62 * max(0, u - 0.012), light=lamp)
    dock.panel(film, (-0.75, 1.9, -0.9), tuple(place(0, 0.08, 0)), 5.0, dock.WARM, (0.5, 0.35))
    dock.panel(film, (0.95, 1.55, -1.25), tuple(place(0, 0.08, 0)), 6.0, dock.SODIUM, (0.2, 0.3))
    dock.motes(film, tuple(place(0, 0.12, 0.10)), (0.28, 0.14, 0.14), 40, FRAMES, size=(0.0002, 0.0005))

    # The plate leads: held up to the pilot, turned into the slot, pushed down.
    spot = kit.gliding(((0, (0.004, 0.150, 0.050)), (60, (0.000, 0.154, 0.052)), (98, (0.002, 0.150, 0.050)), (118, (0.000, 0.118, 0.000)), (126, (0.0, 0.108, -0.0035)),
                        (143, (0.0, 0.044, -0.0035)), (146, (0.0, 0.035, -0.0035)), (150, (0.0, 0.0355, -0.0035)), (203, (0.0, 0.0355, -0.0035))))
    tilt = kit.gliding(((0, (0.06, 0.13)), (40, (0.03, 0.17)), (60, (-0.02, 0.15)), (98, (0.02, 0.10)), (120, (0.0, 0.0)), (203, (0.0, 0.0))))
    _, right, up, out = dock.reader_frame()

    def lying(f):
        """Centre, right, up and face of the plate, as game vectors."""
        x, y, z = spot(f)
        roll, back = tilt(f)
        r = (right + up * roll).normalized()
        u = (up - out * back - right * roll).normalized()
        return place(x, y, z), r, u, r.cross(u)

    plate = dock.plate(film)
    for f in range(0, FRAMES + 1):
        c, r, u, _ = lying(f)
        dock.pose_plate(plate, f, tuple(c), tuple(r), tuple(u))

    he = voss.actor("leser", dict(belly=(12, 0, 0), chest=(16, 0, 0), neck=(8, 0, 0), head=(6, 0, 0)),
                    hands={"L": ((0.16, -0.62, 0.98), (-0.9, -0.2, -0.3), (0, -0.85, 0.5)), "R": ((-0.17, -0.58, 1.00), (0.85, -0.2, -0.4), (0, 0.85, -0.5))},
                    grip={"L": (0.5, 0.5), "R": (0.45, 0.4)}, legs=True)
    him = lambda p: dock.in_his_eyes(AT, YAW, tuple(p))
    way = lambda d: dock.in_his_eyes((0, 0, 0), YAW, tuple(d))
    hold, free = (0.50, 0.56), (0.22, 0.12)

    def left(f):
        c, r, u, n = lying(min(f, 150))
        keep = (*he.touch("L", him(c + r * 0.047 + u * 0.016 - n * 0.002), way(-r * 0.90 - u * 0.36 + n * 0.10), way(n), hold), 0.6, 0.35, -0.6)
        gone = (0.36, -0.40, 1.06, -0.5, -0.8, -0.2, -0.3, 0.1, -0.9, 0.6, 0.35, -0.6)
        near = (*kit.add(keep[:3], (0.035, 0.02, 0.022)), *keep[3:])
        return kit.mix(kit.mix(keep, near, kit.smooth((f - 151) / 10)), gone, kit.smooth((f - 160) / 34))

    stroke = kit.gliding(((0, (0.030,)), (26, (0.030,)), (42, (-0.030,)), (49, (0.026,)), (64, (-0.034,)), (70, (-0.040,))))
    lift = kit.gliding(((0, (0.060,)), (20, (0.018,)), (26, (0.0105,)), (42, (0.0105,)), (45, (0.022,)), (49, (0.0105,)), (64, (0.0105,)), (72, (0.050,))))

    def wiping(f):
        c, r, u, n = lying(f)
        tip = c + r * stroke(f)[0] + u * (-0.004 + 0.004 * math.sin(f * 0.3)) + n * lift(f)[0]
        clean = (*he.touch("R", him(tip), way(r * 0.80 - u * 0.52 - n * 0.30), way(-n + u * 0.12), (0.62, 0.42, 0.16), "index"), -0.6, 0.35, -0.6)
        gone = (-0.20, -0.24, 1.42, 0.5, -0.4, 0.7, 0.3, 0.8, -0.2, -0.7, 0.45, -0.5)
        return kit.mix(clean, gone, kit.smooth((f - 70) / 26))

    dock.play(he, film, 0, 203, {
        "belly": kit.gliding(((0, (12, 0, 0)), (120, (13, 0, 0)), (146, (14, 0, 0)), (203, (10, 0, 0)))),
        "chest": kit.gliding(((0, (15, 0, 0)), (120, (16, 0, 0)), (146, (18, 0, 0)), (203, (12, 0, 0)))),
        "neck": kit.gliding(((0, (10, 0, 0)), (203, (10, 0, 0)))),
        "head": kit.gliding(((0, (10, 0, 0)), (203, (8, 0, 0))))},
        hands={"L": left, "R": wiping}, grip={"L": lambda f: kit.mix(hold, free, kit.smooth((f - 149) / 7)), "R": lambda f: (0.62, 0.42, 0.16)},
        at=lambda f: AT, yaw=lambda f: (YAW,), step=1, seed=2.1)

    def sight(f):
        u = kit.smooth(f / 203)
        breath = 0.0025 * math.sin(f / 24 * math.tau / 3.8)
        eye = kit.mix((0.050, 1.270, -0.735), (0.036, 1.245, -0.785), u)
        aim = place(*kit.gliding(((0, (0.004, 0.105, 0.03)), (96, (0.002, 0.100, 0.03)), (150, (0.0, 0.062, 0.01)), (203, (-0.004, 0.058, 0.01))))(f))
        return kit.add(eye, (0, breath, 0)), tuple(aim), 0.6 * math.sin(f * 0.03)

    film.camera(sight, lens=56, fstop=4.0, focus=plate)
