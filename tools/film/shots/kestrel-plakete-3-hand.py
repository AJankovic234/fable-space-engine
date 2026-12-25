"""The plate goes into the pilot's own hand.

"Ich weiß nicht mal, ob ich fliegen kann." starts on frame 6: the pilot looks at the empty hand, then up at Voss, who answers
on 84. On "das reicht mir" the plate comes to lie (DOWN to LAID), on "Los" he lets go of the chain (GONE). His last words run
over the cut to the reader.
"""
import math

import numpy as np

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 202
SAMPLES = 32
SOUND = [(6, dock.line("c6_vier"), 0), (84, dock.line("c7_voss"), 0, "hall")]

DOWN, LAID, GONE = 136, 150, 172
AT, YAW = (0.02, 0, -1.93), 0.0
EYE = (0.015, 1.220, -0.700)
# The middle of the pilot's palm: it comes up empty, sinks while nobody looks, comes back under the plate and takes the weight.
PALM = kit.gliding(((0, (0.030, 0.935, -1.150)), (22, (0.022, 0.980, -1.196)), (72, (0.026, 0.984, -1.200)), (100, (0.044, 0.930, -1.180)), (116, (0.056, 0.950, -1.195)), (132, (0.064, 0.990, -1.226)),
                    (LAID, (0.065, 0.992, -1.230)), (LAID + 6, (0.065, 0.986, -1.226)), (GONE, (0.065, 0.989, -1.222)), (FRAMES - 1, (0.060, 0.976, -1.175))))
UP, FINGERS = (0.06, 0.86, 0.50), (-0.22, 0.34, -0.91)
# He looks up when Voss starts to answer, and down again after Voss did.
RAISED = dock.steady(((0, (0.0,)), (74, (0.0,)), (91, (1.0,)), (122, (1.0,)), (140, (0.0,)), (FRAMES - 1, (0.0,))))


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.0, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    # Lying flat the plate would throw this lamp straight into his eyes, so it mirrors a quarter of it.
    over = lamps["over"][0]
    glint = over.copy()
    glint.data = over.data.copy()
    film.scene.collection.objects.link(glint)
    glint.data.energy *= 0.22
    over.visible_glossy = glint.visible_diffuse = glint.visible_volume_scatter = glint.visible_transmission = False
    dock.coaming(film)
    dock.nest(film)["lamps"] = 0.002
    _, glass, _ = dock.reader(film)
    film.key(0, 0.012, lamps=glass)
    dock.panel(film, (-0.75, 1.8, -0.9), (0.05, 0.98, -1.2), 6.0, dock.WARM, (0.5, 0.35))
    dock.panel(film, (0.95, 1.50, -1.30), (0.05, 0.98, -1.2), 7.0, dock.SODIUM, (0.2, 0.3))
    dock.panel(film, (-0.10, 1.85, -0.95), (0.07, 0.99, -1.24), 3.6, dock.WARM, (0.30, 0.20))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.6), 12, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -1.8), 55, dock.SODIUM, (0.5, 0.5))
    # For the steel: something it can mirror while it hangs.
    dock.panel(film, (0.70, 1.30, -0.90), (0.12, 1.02, -1.30), 1.6, dock.WARM, (0.10, 0.45)).visible_glossy = True
    dock.panel(film, (0.20, 1.22, -0.80), (0.08, 1.02, -1.26), 1.5, dock.WARM, (0.34, 0.16)).visible_glossy = True
    dock.motes(film, (0.05, 1.12, -1.15), (0.28, 0.16, 0.14), 46, FRAMES, size=(0.0002, 0.0005))

    # ---------------------------------------------- the pilot's hand
    you, g = tags.pilot(film), voss.GRIPS
    feet = (EYE[0], EYE[1] - 1.57, EYE[2] - 0.10)
    film.place(you.root, 0, feet, (180, 0, 0))
    mine = lambda p: dock.in_his_eyes(feet, 180, tuple(p))
    my_way = lambda d: dock.in_his_eyes((0, 0, 0), 180, tuple(d))
    opened = kit.mix(g["flat"], g["rest"], 0.45)
    waiting = kit.mix(opened, g["rest"], 0.5)
    # The fingers close around the edge of the plate, the thumb comes down on it. It moves with them.
    rest_on = lambda grip: tags.come_to_rest(tags.relief(you, "R", grip), (0.103, -0.004), 12, face=-1)
    closed = (22, 42, 26, 4, 23, 46, 28, -1, 24, 48, 28, -7, 25, 46, 27, -15, *g["rest"][16:])
    closed = tags.thumb_on(you, "R", closed, *rest_on(closed)[:3])
    tried = dock.steady(((0, (0.55,)), (16, (0.0,)), (30, (0.0,)), (46, (1.0,)), (64, (0.1,)), (90, (0.4,)), (118, (0.0,))))
    half = kit.mix(opened, closed, 0.72)
    shape = lambda f: kit.mix(kit.mix(waiting, half, tried(f)[0]), closed, kit.smooth((f - GONE - 4) / 15))
    first, first_floor, rests = rest_on(waiting), tags.relief(you, "R", waiting), {}
    for f in range(GONE + 5, GONE + 20):
        rests[f] = rest_on(shape(f))
    rest = lambda f: first if f <= GONE + 4 else rests[min(max(int(f), GONE + 5), GONE + 19)]
    reach = [{"R": you.touch("R", mine(PALM(f)), my_way(FINGERS), my_way(UP), opened, "palm")} for f in range(FRAMES + 1)]
    hands = []
    for f, way in enumerate(you.rehearse([({}, wish) for wish in reach])):
        basis = you.pose(f, reach[f], {"R": shape(f)}, None, way)
        wrist, *ways = you.hand(basis, "R")
        hands.append([dock.from_his_eyes(feet, 180, wrist), *(dock.from_his_eyes((0, 0, 0), 180, way) for way in ways)])
    # (frame, wrist or direction, xyz): along the fingers, to the thumb, out of the palm.
    hands = np.array(hands)

    def hand(f):
        k = min(max(f, 0), FRAMES - 1e-3)
        return hands[int(k)] + (hands[int(k) + 1] - hands[int(k)]) * (k - int(k))

    on = lambda f, p: tuple(hand(f)[0] + np.array(p) @ hand(f)[1:])

    # ---------------------------------------------- the plate on its chain
    # It hangs askew because the eyelet is in the corner. Its lower edge touches the hand first (DOWN), then it falls away
    # from the pilot until it lies (LAID), always just touching the glove.
    lean = math.radians(-38)
    unit = lambda v: np.array(v) / np.linalg.norm(v)

    def hanging(f):
        a = math.radians(196 + 26 * math.sin(f * 0.034) + 0.10 * f)
        side, hang = np.array((math.cos(a), 0, -math.sin(a))), np.array((0.0, 1.0, 0.0))
        return side * math.cos(lean) + hang * math.sin(lean), hang * math.cos(lean) - side * math.sin(lean)

    def falling(f):
        """Middle, right and up of the plate from the moment it touches the hand."""
        k = kit.smooth((f - DOWN) / (LAID - DOWN))
        frame, (lies, right, up, _) = hand(f)[1:], rest(f)
        r0, u0 = (frame @ v for v in hanging(DOWN))
        r = unit(r0 * (1 - k) + np.array(right) * k)
        u = u0 * (1 - k) + np.array(up) * k
        u = unit(u - r * (u @ r))
        at = [a + (b - a) * k for a, b in zip((0.088, -0.012), lies)]
        out = lies[2] if k >= 1 else tags.touching(first_floor, r, u, at)
        return np.array(on(f, (*at, out))), r @ frame, u @ frame

    eyelet = lambda f: falling(f)[0] + tags.EYELET[0] * falling(f)[1] + tags.EYELET[1] * falling(f)[2]
    touch, down = eyelet(DOWN), eyelet(LAID)
    above = lambda x, y, z: kit.add(tuple(touch), (x, 0.1155 + y, z))
    # First beside the hand as in the shot before, then over it.
    HOLD = kit.gliding(((0, (0.158, 1.236, -1.330)), (40, (0.154, 1.230, -1.326)), (84, (0.158, 1.238, -1.322)), (106, (0.150, 1.244, -1.326)), (122, above(0.020, 0.052, -0.024)), (DOWN, above(0, 0, 0)),
                        (LAID, kit.add(tuple(down), (-0.010, 0.111, -0.012))), (LAID + 9, kit.add(tuple(down), (-0.022, 0.084, -0.030))), (GONE, kit.add(tuple(down), (-0.026, 0.080, -0.036))),
                        (GONE + 14, kit.add(tuple(down), (0.000, 0.112, -0.110))), (FRAMES - 1, (0.085, 1.215, -1.520))))
    count = 61
    middle = count // 2

    def pins(f):
        """Hanging from his fingers, then on the palm and still in his fingers, then only on the palm."""
        held = {0: HOLD(f), count - 1: kit.add(HOLD(f), (0.0022, 0.0010, 0.0010))} if f < GONE else {}
        if f >= DOWN:
            held[middle] = eyelet(f)
        return held

    def palm(f, points):
        """The chain comes to rest on the hand and on the plate, or slides over the edge."""
        if f < LAID - 4:
            return points
        wrist, *ways = hand(f)
        rel, loaded = (points - wrist) @ np.array(ways).T, rest(f)[3]
        i, j = (((rel[:, k] - tags.EDGE[k]) / tags.CELL).astype(int) for k in (0, 1))
        there = (i >= 0) & (i < loaded.shape[0]) & (j >= 0) & (j < loaded.shape[1])
        high = np.where(there, loaded[np.clip(i, 0, loaded.shape[0] - 1), np.clip(j, 0, loaded.shape[1] - 1)], -1.0) + 0.0019
        sunk = np.where((high > -0.5) & (rel[:, 2] < high) & (rel[:, 2] > high - 0.030), high - rel[:, 2], 0.0)
        return points + sunk[:, None] * ways[2]

    chain = tags.rope(count, 0.23, FRAMES, pins, weight={middle: 26}, solid=palm, damp=0.985)
    plate = tags.plate(film)
    for f in range(FRAMES + 1):
        if f >= DOWN:
            at, r, u = falling(f)
        else:
            r, u = hanging(f)
            tilt = unit(chain[f, middle - 7] + chain[f, middle + 7] - 2 * chain[f, middle]) - (0.0, 1.0, 0.0)
            r, u = unit(r + tilt * r[1]), unit(u + tilt * u[1])
            at = chain[f, middle] - tags.EYELET[0] * r - tags.EYELET[1] * u
        tags.lay(plate, f, *(tuple(float(c) for c in v) for v in (at, r, u)))
    tags.beads(film, chain)
    # The plate must not go through a finger on its way.
    close = []
    for f in range(0, DOWN):
        r, u = hanging(f)
        wrist, *ways = hand(f)
        place = np.array(ways) @ (chain[f, middle] - tags.EYELET[0] * r - tags.EYELET[1] * u - wrist)
        close.append((place[2] - tags.touching(first_floor, np.array(ways) @ r, np.array(ways) @ u, place), f))
    print("film: Marke über der Hand, Abstand in mm: " + ", ".join(f"Bild {f}: {1000 * d:.0f}" for d, f in sorted(close)[:4]))

    # ---------------------------------------------- Voss
    he = voss.actor("gabe", dict(belly=(13, 0, 0), chest=(17, 0, 0), neck=(8, 0, 0), head=(6, 0, 0)),
                    hands={"L": ((0.06, -0.60, 1.26), (-0.50, -0.85, 0.05), (-0.45, 0.20, -0.85)), "R": ((-0.24, -0.40, 1.00), (0.12, -0.80, -0.55), (0, 0.45, -0.85))},
                    grip={"L": g["pinch"], "R": g["rim"]}, legs=True)
    there = lambda p: dock.in_his_eyes(AT, YAW, tuple(p))
    way = lambda d: dock.in_his_eyes((0, 0, 0), YAW, tuple(d))
    left = lambda f: he.touch("L", there(HOLD(f)), way((-0.50, 0.02, 0.86)), way((-0.45, -0.86, -0.24)), g["pinch"], "pinch")
    look = dock.steady(((0, (0.0,)), (8, (0.0,)), (15, (1.0,)), (114, (1.0,)), (121, (0.0,)), (GONE - 4, (0.0,)), (GONE + 3, (1.0,)), (FRAMES - 1, (1.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (13, 0, 0)), (110, (13, 0, 0)), (LAID, (15, 0, 0)), (GONE, (15, 0, 0)), (FRAMES - 1, (11, 0, 0)))),
        "chest": kit.gliding(((0, (17, 0, 0)), (110, (17, 0, 0)), (LAID, (19, 0, 0)), (GONE, (19, 0, 0)), (FRAMES - 1, (14, 0, 0)))),
        "neck": kit.gliding(((0, (0, 0, 0)), (62, (0, 0, 0)), (80, (-2, 0, 0)), (112, (-2, 0, 0)), (128, (9, 0, 0)), (GONE - 4, (9, 0, 0)), (GONE + 8, (0, 0, 0)), (FRAMES - 1, (0, 0, 0)))),
        "head": kit.gliding(((0, (-8, 0, 0)), (62, (-9, 2, 0)), (80, (-12, 3, 1)), (90, (-7, 1, 0)), (100, (-12, -1, 0)), (113, (-10, -1, 0)), (128, (9, 0, 0)), (GONE - 4, (9, 0, 0)), (GONE + 8, (-8, 0, 0)),
                             (FRAMES - 1, (-10, 0, 0))))},
        hands={"L": left, "R": lambda f: tags.on_the_rim(he, "R", AT, YAW, -0.36)},
        grip={"L": lambda f: kit.mix(g["pinch"], g["rest"], kit.smooth((f - GONE + 2) / 7)), "R": lambda f: g["rim"]},
        gaze=lambda f: kit.mix(there(PALM(f)), there(EYE), look(f)[0]), at=lambda f: AT, yaw=lambda f: (YAW,), step=1, seed=3.3)
    for f in (30, 78, 116, 176):
        he.blink(f)
    dock.talk(he, {"c7_voss": 84})

    # ---------------------------------------------- what the pilot looks at
    def sight(f):
        breath, u = 0.004 * math.sin(f / 24 * math.tau / 2.5), RAISED(f)[0]
        eye = kit.add(EYE, (0, breath - 0.020 * u, 0.020 * u))
        low = kit.add((0.050, 1.058, -1.235), (0, 0.4 * breath + 0.012 * kit.smooth((f - 90) / 40) - 0.026 * kit.smooth((f - 150) / 45), 0))
        high = kit.add(he.faces[min(max(int(f), 0), FRAMES - 1)], (0.020, -0.125, 0))
        ways = [np.array(p) - np.array(eye) for p in (low, high)]
        aim = sum(w / np.linalg.norm(w) * k for w, k in zip(ways, (1 - u, u)))
        return eye, tuple(np.array(eye) + aim), 0.6 * math.sin(f * 0.04) + 0.8 * u * (1 - u)

    eye, face = film.camera(sight, lens=30), dock.to_face(he, sight)
    near = kit.gliding(((0, (0.62,)), (110, (0.60,)), (LAID, (0.57,)), (FRAMES - 1, (0.54,))))
    dock.pull(film, eye, {f: near(f)[0] + (face(f) - near(f)[0]) * RAISED(f)[0] for f in range(0, FRAMES, 3)}, {0: 4.0})


def finish(f, source, target):
    # The air is running out: his sight begins to narrow.
    dock.through_lids(source, target, 0.05 * kit.smooth((f - 150) / 52))
