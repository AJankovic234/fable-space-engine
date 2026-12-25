"""Voss at his locker: forty years behind one door, and the row of plates nobody came back for.

The pilot sees him from the hatch. "Warte, ich hab da was." starts on frame 4, "Von denen ist keiner zurückgekommen ..." on 84.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 112
SAMPLES = 28
SOUND = [(4, dock.line("b5_voss"), 0, "hall"), (24, "public/assets/sfx/kestrel_sfx_locker.mp3", -4), (84, dock.line("b6_voss"), 0, "hall")]

# He pulls it open and lets it swing.
DOOR = kit.gliding(((0, (0,)), (24, (0,)), (27, (5,)), (32, (24,)), (41, (66,)), (50, (106,)), (55, (118,)), (59, (115.5,)), (111, (116,))))
LET_GO = 31
YAW = kit.gliding(((0, (-104,)), (22, (-116,)), (50, (-122,)), (80, (-122,)), (111, (-119,))))


def at(f):
    """He steps up to the door, gives way when it swings open, and steps in front of the row."""
    return tags.in_locker(kit.gliding(((0, (0.70, 0, 0.86)), (20, (0.60, 0, 0.66)), (42, (0.64, 0, 0.72)), (72, (0.40, 0, 0.56)), (111, (0.31, 0, 0.54))))(f))


def sight(f):
    u = kit.smooth(f / 130)
    eye = kit.add(kit.mix((-0.32, 1.53, 0.06), (-0.50, 1.53, -0.12), u), (0.005 * math.sin(f * 0.043), 0.004 * math.sin(f * 0.061), 0))
    aim = kit.mix((-2.34, 1.40, -1.60), (-2.50, 1.47, -1.68), u)
    return eye, aim, 0.4


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 4.0, 40, 0.38)
    dock.hall(film, FRAMES)
    tags.locker(film, FRAMES, lambda f: DOOR(f)[0], FRAMES + 1, {55: 0.22, 80: 0.35})
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 5 if f < 40 else 4.4 if f < 44 else 4)
    dock.motes(film, (-1.7, 1.5, -1.2), (0.7, 0.5, 0.7), 60, FRAMES, size=(0.0006, 0.0014))
    dock.panel(film, (0.6, 2.7, 0.3), (-2.4, 1.3, -1.6), 34, dock.WARM, (0.8, 0.6))
    dock.panel(film, (-0.9, 2.8, -3.4), (-2.2, 1.4, -1.6), 44, dock.SODIUM, (0.5, 0.5))

    he, g = tags.voss_at_the_locker(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(at(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    # Directions of the locker in the set.
    zero = tags.in_locker((0, 0, 0))
    turned = lambda d: kit.add(tags.in_locker(d), zero, -1)
    around_bar = kit.mix(g["lamp"], g["fist"], 0.45)
    step = lambda f: math.sin((f - 44) * math.tau / 30) * kit.smooth((f - 44) / 8) * (1 - kit.smooth((f - 74) / 10))

    def left(f):
        """On the grip of the door, along with it, then to the row: he knows where every one of them hangs."""
        held = min(f, LET_GO)
        a = math.radians(DOOR(held)[0])
        bar = tags.in_locker(tags.door_edge(DOOR(held)[0], 1.09, 0.054))
        out, edge = turned((-math.sin(a), 0, math.cos(a))), turned((math.cos(a), 0, math.sin(a)))
        fingers, palm = kit.add(tuple(-c for c in out), edge, 0.40), kit.add(edge, out, 0.40)
        # The bar lies in the middle of the fist, as in Actor.carry().
        grab = (*there(f, bar), 0.088, 0.034, 0.0, *way(f, fingers), *way(f, palm), 0.35, 0.2, -0.9, 0.8)
        near = he.between(he.loose("L", 0.04), grab, kit.smooth((f - 4) / 15) * (1 - kit.smooth((f - LET_GO) / 17)))
        k = kit.gliding(((58, (5.0,)), (80, (4.3,)), (111, (1.3,))))(f)[0]
        x, y, z = tags.hook_at(0)
        spot = tags.in_locker((x + 0.0765 * k, y - 0.080, z + 0.045))
        stroke = he.touch("L", there(f, spot), way(f, turned((-0.10, 0.35, -1))), way(f, turned((0.30, -0.90, -0.30))), g["flat"], "middle", firm=0.5)
        return he.between(near, stroke, kit.smooth((f - 50) / 28))

    row = lambda f: tags.in_locker((0.10 - 0.26 * kit.smooth((f - 60) / 50), 1.60, -0.16))
    eyes = lambda f: sight(f)[0]
    look = dock.steady(((0, (1.0,)), (12, (1.0,)), (19, (0.0,)), (111, (0.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (4, 0, 0)), (24, (6, 0, 2)), (32, (4, 0, -6)), (46, (4, 0, -8)), (80, (6, 0, 2)), (111, (7, 0, 4)))),
        "chest": kit.gliding(((0, (6, 0, -4)), (24, (8, 0, 4)), (32, (5, 0, -7)), (46, (5, 0, -9)), (80, (8, 0, 2)), (111, (9, 0, 5)))),
        "neck": kit.gliding(((0, (2, 0, 26)), (12, (2, 0, 24)), (24, (4, 0, 6)), (50, (4, 0, 4)), (80, (2, 0, 4)), (111, (4, 0, 6)))),
        "head": kit.gliding(((0, (0, 3, 34)), (12, (1, 3, 30)), (22, (6, 0, 6)), (50, (2, 0, 6)), (80, (-2, 0, 4)), (111, (0, 2, 8))))},
        hands={"L": left, "R": lambda f: he.loose("R", 0.07 * step(f))},
        grip={"L": lambda f: kit.mix(kit.mix(g["rest"], around_bar, kit.smooth((f - 14) / 8) * (1 - kit.smooth((f - LET_GO + 1) / 5))), g["flat"], kit.smooth((f - 56) / 18)), "R": lambda f: g["rest"]},
        gaze=lambda f: kit.mix(there(f, row(f)), there(f, eyes(f)), look(f)[0]), at=at, yaw=YAW, step=1, seed=0.4)
    for f in (15, 61, 97):
        he.blink(f)
    dock.talk(he, {"b5_voss": 4, "b6_voss": 84})
    film.camera(sight, lens=37, fstop=2.4, focus=he.eyes[0], first=0)


def finish(f, source, target):
    dock.through_lids(source, target, 0.13 + 0.05 * math.sin((f + 416) / 24 * math.tau / 2.4))
