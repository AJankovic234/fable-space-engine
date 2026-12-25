"""From inside the locker: the row of plates, behind it the man who kept them. He takes one off its hook.

"Von denen ist keiner zurückgekommen." runs over the cut, "Ich hab sie nie abgemeldet, ..." starts on frame 36.
His left hand comes along the row from the edge of the picture, so nothing passes in front of his face.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 136
SAMPLES = 32
SOUND = []

TAKE = 76
YAW = kit.gliding(((0, (-119,)), (60, (-117,)), (118, (-118,)), (135, (-125,))))


def at(f):
    return tags.in_locker(kit.gliding(((0, (0.31, 0, 0.55)), (60, (0.30, 0, 0.53)), (96, (0.30, 0, 0.56)), (135, (0.275, 0, 0.585))))(f))


def sight(f):
    u = kit.smooth(f / 150)
    eye = tags.in_locker(kit.mix((-0.115, 1.535, -0.610), (-0.085, 1.535, -0.570), u))
    aim = tags.in_locker(kit.mix((0.040, 1.565, 0.0), (0.052, 1.560, 0.0), u))
    return kit.add(eye, (0, 0.0012 * math.sin(f * 0.06), 0)), aim, 0.0


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 3.0, 40, 0.38)
    dock.hall(film, FRAMES)
    tags.locker(film, FRAMES, lambda f: 116, TAKE, {8: 0.25, 34: 0.30, TAKE - 6: 0.30, TAKE + 2: 0.65}, wall_until=-1, clear=True)
    dock.panel(film, tags.in_locker((0.85, 1.95, 0.40)), tags.in_locker((0.1, 1.55, 0.50)), 5.0, dock.WARM, (0.3, 0.3))
    dock.panel(film, tags.in_locker((-0.30, 1.90, -0.52)), tags.in_locker((0.0, 1.62, -0.17)), 1.0, dock.WARM, (0.3, 0.1))
    dock.panel(film, tags.in_locker((-0.9, 2.2, 1.5)), tags.in_locker((0.1, 1.6, 0.6)), 26, dock.SODIUM, (0.4, 0.4))
    # What the shelf under the plates throws back into his eyes.
    dock.panel(film, tags.in_locker((0.06, 1.35, -0.24)), tags.in_locker((0.24, 1.53, 0.30)), 0.9, dock.WARM, (0.45, 0.16))
    dock.motes(film, tags.in_locker((0.0, 1.62, 0.05)), (0.30, 0.16, 0.20), 40, FRAMES, size=(0.0002, 0.0006))

    he, g = tags.voss_at_the_locker(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(at(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    zero = tags.in_locker((0, 0, 0))
    turned = lambda d: kit.add(tags.in_locker(d), zero, -1)

    # From the hook to his eyes. The fingers hold the chain just under the hook, the plate hangs as far below as before.
    hx, hy, hz = tags.hook_at(tags.MINE)
    path = kit.gliding(((TAKE, (hx, hy - 0.020, hz + 0.004)), (TAKE + 6, (hx, hy + 0.016, hz + 0.012)), (TAKE + 14, (hx + 0.002, hy + 0.012, hz + 0.075)),
                        (TAKE + 32, (hx + 0.022, hy - 0.030, hz + 0.205)), (FRAMES, (hx + 0.036, hy - 0.040, hz + 0.225))))
    held_at = lambda f: tags.in_locker(path(max(f, TAKE)))
    held = tags.plate(film)
    turn0 = tags.LOCKER_TURN + 22 * math.sin(1.7 * tags.MINE + 0.4)
    line, poses = tags.dangling(film, held, FRAMES, held_at, lambda f: turn0 + 42 * math.exp(-max(0, f - TAKE) / 55) * math.sin(max(0, f - TAKE) * 0.11) + 0.25 * max(0, f - TAKE), length=0.0265, count=17)
    for f, (c, r, u) in enumerate(poses):
        tags.lay(held, f, c, r, u)
    tags.seen(film, held, TAKE)
    film.show(tags.beads(film, line, 0.0013), TAKE)

    almost = kit.mix(g["rest"], g["pinch"], 0.55)

    def left(f):
        k = kit.gliding(((0, (1.25,)), (8, (1.45,)), (30, (2.6,)), (46, (3.3,)), (60, (3.8,))))(f)[0]
        x, y, z = tags.hook_at(0)
        stroke = he.touch("L", there(f, tags.in_locker((x + 0.0765 * k, y - 0.076, z + 0.040))), way(f, turned((-0.05, 0.35, -1))), way(f, turned((0.30, -0.90, -0.30))), g["flat"], "middle", firm=0.5)
        # Thumb to his right, the index finger to his left, the chain between them.
        fingers, palm = he.around("L", g["pinch"], way(f, turned((-1, 0, -0.25))), way(f, turned((0, 1, 0.55))))
        hold = he.touch("L", there(f, held_at(f)), fingers, palm, grip(f), "pinch", firm=0.6)
        return he.between(stroke, hold, kit.smooth((f - 44) / 22))

    grip = lambda f: kit.mix(kit.mix(g["flat"], almost, kit.smooth((f - 42) / 18)), g["pinch"], kit.smooth((f - 64) / 8))
    row = lambda f: tags.in_locker(kit.gliding(((0, (-0.20, 1.60, -0.16)), (30, (-0.12, 1.60, -0.16)), (56, (-0.03, 1.61, -0.16)), (135, (-0.03, 1.60, -0.12))))(f))
    look = lambda f: there(f, row(f)) if f < TAKE else there(f, kit.mix(row(f), poses[min(f, FRAMES)][0], kit.smooth((f - TAKE) / 8)))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (7, 0, 4)), (60, (8, 0, 2)), (100, (5, 0, 0)), (135, (4, 0, -3)))),
        "chest": kit.gliding(((0, (9, 0, 5)), (60, (12, 0, 2)), (100, (8, 0, 0)), (135, (7, 0, -4)))),
        "neck": kit.gliding(((0, (3, 0, 8)), (34, (3, 0, 5)), (60, (3, 0, 2)), (100, (6, 0, 4)), (118, (6, 0, 4)), (135, (4, 0, -4)))),
        "head": kit.gliding(((0, (0, 2, 10)), (34, (-2, 0, 6)), (60, (-1, -2, 2)), (90, (4, 0, 5)), (108, (8, 2, 6)), (120, (8, 2, 6)), (135, (2, 0, -8))))},
        hands={"L": left, "R": lambda f: he.loose("R")}, grip={"L": grip, "R": lambda f: g["rest"]}, gaze=look, at=at, yaw=YAW, step=1, seed=1.4)
    for f in (18, 52, 99, 124):
        he.blink(f)
    dock.talk(he, {"b6_voss": -28})

    eye, face = film.camera(sight, lens=33), dock.to_face(he, sight)

    def depth(f, p):
        """How far a place is from the lens along the line of sight."""
        (a, b, _), rel = sight(f), None
        line, rel = kit.add(b, a, -1), kit.add(p, a, -1)
        return sum(u * v for u, v in zip(line, rel)) / math.dist(a, b)

    dock.pull(film, eye, {0: face(0), 40: face(40), **{f: depth(f, poses[TAKE][0]) for f in (60, TAKE)}, **{f: depth(f, poses[f][0]) for f in range(TAKE + 4, FRAMES, 4)}}, {0: 2.8})
