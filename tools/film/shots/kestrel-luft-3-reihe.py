"""From inside the locker: the row of plates, behind it the man who kept them. He takes one off its hook.

"Die Leute dazu kommen nicht mehr zurück" runs over the cut.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 128
SAMPLES = 32
SOUND = []

TAKE = 72
YAW = kit.gliding(((0, (-131,)), (60, (-133,)), (128, (-128,))))


def at(f):
    return tags.in_locker(kit.gliding(((0, (0.13, 0, 0.56)), (60, (0.10, 0, 0.53)), (90, (0.11, 0, 0.55)), (128, (0.14, 0, 0.60))))(f))


def sight(f):
    u = kit.smooth(f / 150)
    eye = tags.in_locker(kit.mix((-0.085, 1.545, -0.620), (-0.050, 1.545, -0.575), u))
    aim = tags.in_locker(kit.mix((0.010, 1.592, 0.0), (0.028, 1.590, 0.0), u))
    return kit.add(eye, (0, 0.0012 * math.sin(f * 0.06), 0)), aim, 0.0


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 3.0, 40, 0.38)
    dock.hall(film, FRAMES)
    base, light, bulb = tags.locker(film, FRAMES, lambda f: 116, TAKE, {26: 0.30, 44: 0.35, TAKE - 6: 0.40, TAKE + 2: 0.65}, wall_until=-1, clear=True)
    dock.panel(film, tags.in_locker((0.85, 1.95, 0.40)), tags.in_locker((0.1, 1.55, 0.50)), 5.0, dock.WARM, (0.3, 0.3))
    dock.panel(film, tags.in_locker((-0.30, 1.90, -0.52)), tags.in_locker((0.0, 1.62, -0.17)), 1.0, dock.WARM, (0.3, 0.1))
    dock.panel(film, tags.in_locker((-0.9, 2.2, 1.5)), tags.in_locker((0.1, 1.6, 0.6)), 26, dock.SODIUM, (0.4, 0.4))
    dock.motes(film, tags.in_locker((0.0, 1.62, 0.05)), (0.30, 0.16, 0.20), 40, FRAMES, size=(0.0002, 0.0006))

    there = lambda f, p: dock.in_his_eyes(at(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    zero = tags.in_locker((0, 0, 0))
    turned = lambda d: kit.add(tags.in_locker(d), zero, -1)
    he = voss.actor("reihe", dict(belly=(6, 0, 0), chest=(9, 0, 0), neck=(6, 0, 0), head=(4, 0, 0)),
                    hands={"L": ((0.16, -0.42, 1.44), (-0.2, -0.9, 0.35), (-0.7, 0.2, -0.3)), "R": ((-0.27, -0.10, 0.92), (0.0, -0.3, -1), (0.9, 0, 0))},
                    grip={"L": (0.40, 0.75, 0.46, 0.5, 0.3), "R": (0.35, 0.3, 0.3, 0.1, 0.3)})
    pinch, soft_hand = (0.52, 0.80, 0.50, 0.45, 0.2), (0.24, 0.30, 0.16, 0.1, 0.4)

    # From the hook to his chest: the plate leads on its string, the fingers hold the string.
    hx, hy, hz = tags.hook_at(tags.MINE)
    start = (hx, hy - 0.020, hz + 0.012)
    path = kit.gliding(((TAKE, start), (TAKE + 7, (hx + 0.004, hy + 0.018, hz + 0.030)), (TAKE + 16, (hx + 0.012, hy + 0.012, hz + 0.095)), (TAKE + 34, (hx + 0.020, hy - 0.040, hz + 0.215)), (FRAMES, (hx + 0.030, hy - 0.055, hz + 0.260))))
    held_at = lambda f: tags.in_locker(path(max(f, TAKE)))
    held = tags.plate(film)
    turn0 = tags.LOCKER_TURN + 22 * math.sin(1.7 * tags.MINE + 0.4)
    line, poses = tags.dangling(film, held, FRAMES, held_at, lambda f: turn0 + 50 * math.exp(-max(0, f - TAKE) / 60) * math.sin(max(0, f - TAKE) * 0.11) + 0.4 * max(0, f - TAKE), length=0.052, count=31)
    for f, (c, r, u) in enumerate(poses):
        tags.lay(held, f, c, r, u)
    tags.seen(film, held, TAKE)
    film.show(tags.beads(film, line, 0.0013), TAKE)

    def left(f):
        away = tags.in_locker((0.26, 1.33, 0.42))
        k = kit.gliding(((8, (8.4,)), (30, (6.4,)), (46, (4.9,)), (56, (4.5,)), (TAKE, (4.0,))))(f)[0]
        x, y, z = tags.hook_at(0)
        along = tags.in_locker((x + 0.0765 * k, y - 0.055, z + 0.034))
        spot = kit.mix(kit.mix(away, along, kit.smooth((f - 2) / 22)), held_at(TAKE), kit.smooth((f - 50) / 20)) if f < TAKE else held_at(f)
        grip = kit.mix(soft_hand, pinch, kit.smooth((f - 56) / 14))
        rise = kit.smooth((f - 46) / 24)
        fingers = turned(kit.mix((-0.25, 0.35, -1), (-0.45, 0.10, -1), rise))
        palm = turned(kit.mix((-0.70, -0.45, -0.1), (-0.65, -0.65, 0.0), rise))
        reach = lambda finger: he.touch("L", there(f, spot), way(f, fingers), way(f, palm), grip, finger)
        return (*kit.mix(reach("middle"), reach("pinch"), kit.smooth((f - 43) / 8)), 0.95, 0.10, -0.35)

    face = lambda f: tags.in_locker((-0.06, 1.60, -0.30))
    row = lambda f: tags.in_locker(kit.gliding(((0, (0.10, 1.62, -0.17)), (40, (0.03, 1.61, -0.17)), (128, (0.0, 1.60, -0.10))))(f))
    look = lambda f: there(f, row(f)) if f < TAKE else there(f, kit.mix(row(f), poses[min(f, FRAMES)][0], kit.smooth((f - TAKE) / 8)))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (6, 0, 0)), (60, (8, 0, 0)), (100, (4, 0, 0)), (128, (3, 0, 0)))),
        "chest": kit.gliding(((0, (9, 0, 0)), (60, (12, 0, -3)), (100, (7, 0, 0)), (128, (6, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 6)), (40, (3, 0, 2)), (64, (4, 0, 0)), (100, (8, 0, 0)), (128, (10, 0, 0)))),
        "head": kit.gliding(((0, (-2, 2, 6)), (40, (-1, 0, 2)), (64, (0, -2, 0)), (90, (6, 0, 0)), (108, (12, 0, 0)), (128, (13, 0, 0))))},
        hands={"L": left}, grip={"L": lambda f: kit.mix(soft_hand, pinch, kit.smooth((f - 56) / 14))}, gaze=look, at=at, yaw=YAW, step=1, seed=1.4)
    for f in (18, 52, 99):
        he.blink(f)
    eye = film.camera(sight, lens=33)
    dock.pull(film, eye, {0: 1.02, 38: 1.02, 58: 0.44, 84: 0.45, 110: 0.66, 128: 0.70}, {0: 2.8})
