"""Voss at his locker: forty years behind one door, and the row of plates nobody came back for.

The pilot sees him from the hatch. "Warte, ich hab da was" starts on frame 4.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 112
SAMPLES = 28
SOUND = []

DOOR = kit.gliding(((0, (0,)), (24, (0,)), (27, (7,)), (40, (70,)), (50, (112,)), (54, (118,)), (58, (115.5,)), (111, (116,))))
STAND = (0.60, 0.0, 0.47)
YAW = kit.gliding(((0, (-98,)), (24, (-104,)), (50, (-112,)), (80, (-116,)), (111, (-120,))))


def at(f):
    """He steps up to the door and gives way when it swings open."""
    return tags.in_locker(kit.gliding(((0, (0.66, 0, 0.74)), (22, (0.62, 0, 0.60)), (46, (0.66, 0, 0.62)), (74, (0.40, 0, 0.52)), (111, (0.30, 0, 0.49))))(f))


def sight(f):
    u = kit.smooth(f / 130)
    eye = kit.add(kit.mix((-0.32, 1.53, 0.06), (-0.50, 1.53, -0.12), u), (0.005 * math.sin(f * 0.043), 0.004 * math.sin(f * 0.061), 0))
    aim = kit.mix((-2.34, 1.40, -1.60), (-2.52, 1.47, -1.68), u)
    return eye, aim, 0.4


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 4.0, 40, 0.38)
    dock.hall(film, FRAMES)
    tags.locker(film, FRAMES, lambda f: DOOR(f)[0], FRAMES + 1, {55: 0.22, 88: 0.5})
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 5 if f < 40 else 4.4 if f < 44 else 4)
    dock.motes(film, (-1.7, 1.5, -1.2), (0.7, 0.5, 0.7), 60, FRAMES, size=(0.0006, 0.0014))
    dock.panel(film, (0.6, 2.7, 0.3), (-2.4, 1.3, -1.6), 34, dock.WARM, (0.8, 0.6))
    dock.panel(film, (-0.9, 2.8, -3.4), (-2.2, 1.4, -1.6), 44, dock.SODIUM, (0.5, 0.5))

    there = lambda f, p: dock.in_his_eyes(at(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    # Directions of the locker in the set.
    zero = tags.in_locker((0, 0, 0))
    turned = lambda d: kit.add(tags.in_locker(d), zero, -1)
    he = voss.actor("spind", dict(belly=(5, 0, 0), chest=(8, 0, 0), neck=(8, 0, 0), head=(6, 0, 0)),
                    hands={"L": ((0.26, -0.40, 1.16), (-0.3, -0.9, 0.2), (-0.8, 0.2, 0.1)), "R": ((-0.24, -0.36, 1.20), (0.2, -0.9, 0.3), (0.3, 0.3, -0.8))},
                    grip={"L": (0.7, 0.5, 0.7, 0.2, 0.0), "R": (0.35, 0.3, 0.3, 0.1, 0.3)}, legs=True)
    fist, open_hand = (0.80, 0.70, 0.78, 0.4, 0.0), (0.22, 0.20, 0.16, 0.0, 0.4)

    def right(f):
        """On the grip of the door, along with it, then back to his side."""
        rest = (-0.285, -0.06, 0.850, 0, -0.30, -1, 0.9, 0, 0, -0.4, 0.4, -0.6)
        a = math.radians(DOOR(f)[0])
        hold = tags.in_locker(tags.door_edge(DOOR(f)[0], 1.08, 0.048))
        face, along = turned((-math.sin(a), 0, math.cos(a))), turned((math.cos(a), 0, math.sin(a)))
        fingers = kit.add(tuple(-c for c in face), along, -0.65)
        palm = kit.add(tuple(-c for c in along), face, -0.35)
        grab = (*he.touch("R", there(f, hold), way(f, fingers), way(f, palm), fist, "middle"), -0.6, 0.3, -0.6)
        return kit.mix(kit.mix(rest, grab, kit.smooth((f - 3) / 17)), rest, kit.smooth((f - 34) / 20))

    def left(f):
        """Along the row: he knows where every one of them hangs."""
        rest = (0.285, -0.08, 0.850, 0, -0.35, -1, -0.9, 0, 0, 0.4, 0.4, -0.6)
        k = kit.gliding(((58, (5.2,)), (82, (3.9,)), (111, (1.6,))))(f)[0]
        x, y, z = tags.hook_at(0)
        spot = tags.in_locker((x + 0.0765 * k, y - 0.085, z + 0.075))
        stroke = (*he.touch("L", there(f, spot), way(f, turned((-0.35, 0.25, -1))), way(f, turned((-0.75, -0.35, -0.2))), open_hand, "middle"), 0.45, 0.2, -0.9)
        return kit.mix(rest, stroke, kit.smooth((f - 52) / 30))

    row = lambda f: tags.in_locker((0.12 - 0.10 * kit.smooth((f - 60) / 50), 1.60, -0.16))
    eyes = lambda f: sight(f)[0]
    look = dock.steady(((0, (1.0,)), (12, (1.0,)), (19, (0.0,)), (111, (0.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (4, 0, 0)), (24, (6, 0, 6)), (46, (4, 0, -10)), (80, (6, 0, 4)), (111, (8, 0, 6)))),
        "chest": kit.gliding(((0, (6, 0, -6)), (24, (8, 0, 8)), (46, (5, 0, -12)), (80, (8, 0, 4)), (111, (9, 0, 6)))),
        "neck": kit.gliding(((0, (2, 0, 24)), (12, (2, 0, 22)), (24, (4, 0, 4)), (50, (4, 0, 0)), (80, (2, 0, 2)), (111, (6, 0, 0)))),
        "head": kit.gliding(((0, (0, 3, 32)), (12, (1, 3, 28)), (22, (6, 0, 2)), (50, (2, 0, 4)), (80, (-2, 0, 2)), (111, (5, 2, 0))))},
        hands={"R": right, "L": left},
        grip={"R": lambda f: kit.mix(kit.mix(open_hand, fist, kit.smooth((f - 12) / 9)), open_hand, kit.smooth((f - 33) / 8)),
              "L": lambda f: open_hand},
        gaze=lambda f: kit.mix(there(f, row(f)), there(f, eyes(f)), look(f)[0]), at=at, yaw=YAW, step=1, seed=0.4)
    for f in (15, 61, 97):
        he.blink(f)
    film.camera(sight, lens=37, fstop=2.4, focus=he.eyes[0], first=0)
