"""Film frames 0 to 173: Voss shoves the locker open and takes one of the plates nobody came back for.

The locker sound lies on frame 16: click at once, the door hits its stop at 29. Line 3 runs from 0 to 100,
"Wart mal, ich hab da was" from 63.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import voss

FRAMES = 174
SAMPLES = 28
SOUND = [(0, "public/assets/sfx/kestrel_wake_03_voss.mp3", 0), (16, "public/assets/sfx/kestrel_sfx_locker.mp3", 0)]

LOCKER = (-2.55, 0, -2.6)
TAKEN, TAKE = 2, 62
AT = kit.gliding(((0, (-1.93, 0, -2.30)), (60, (-1.96, 0, -2.31)), (84, (-1.86, 0, -2.30)), (118, (-1.66, 0, -2.26)), (150, (-1.62, 0, -2.24)), (173, (-1.52, 0, -2.18))))
YAW = kit.gliding(((0, (-84,)), (66, (-88,)), (84, (-66,)), (112, (2,)), (130, (16,)), (173, (22,))))
OPEN = kit.gliding(((0, (0.0,)), (17, (0.0,)), (20, (0.12,)), (28, (0.93,)), (29, (1.0,)), (31, (0.975,)), (34, (0.985,))))


def sight(f):
    """Beside the open lid, at the height of his eyes."""
    u = kit.smooth(f / 210)
    eye = kit.mix((-0.30, 1.62, 0.18), (-0.42, 1.56, -0.22), u)
    eye = kit.add(eye, (0.006 * math.sin(f * 0.043), 0.005 * math.sin(f * 0.061), 0))
    aim = kit.gliding(((0, (-1.98, 1.36, -2.32)), (58, (-2.04, 1.38, -2.32)), (112, (-1.74, 1.33, -2.28)), (173, (-1.62, 1.35, -2.22))))(f)
    return eye, aim, 0.4


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 4.0, 40, 0.38)
    dock.hall(film, FRAMES)
    hull = dock.shell(film)
    dock.coaming(film)
    dock.nest(film)["lamps"] = 0.002
    lid = dock.lid(film)
    dock.raise_lid(film, lid, 0, 110)
    lamp, glass, _ = dock.reader(film)
    film.key(0, 0.0, lamps=glass)
    slab, tags, tube = dock.locker(film, LOCKER, lambda f: OPEN(f)[0])
    film.key(0, 26, light=tube)
    dock.motes(film, (-1.7, 1.5, -1.9), (0.7, 0.5, 0.7), 60, FRAMES, size=(0.0006, 0.0014))
    dock.panel(film, (0.9, 2.7, -0.6), (-1.7, 1.3, -2.3), 30, dock.WARM, (0.8, 0.6))
    dock.panel(film, (-0.4, 2.8, -4.4), (-1.8, 1.4, -2.3), 60, dock.SODIUM, (0.5, 0.5))

    # The plates swing when his hand goes along them.
    for k, tag in enumerate(tags):
        x, y, z = LOCKER[0] - 0.255, 1.60 - 0.012 * (k % 3), LOCKER[2] + 0.02 + 0.10 * k
        for f in range(0, FRAMES + 1, 2):
            since = f - (46 + 5 * abs(k - 4)) if k > 1 else f - 66
            swing = 0.30 * math.exp(-since / 26) * math.sin(since * 0.42) if since > 0 else 0
            a = 0.4 * k + swing
            dock.pose_plate(tag, f, (x + 0.05 * swing, y, z + 0.02 * swing), (math.sin(a), 0, -math.cos(a)), (0.02 * (k - 2) + 0.4 * swing, 1, 0.2 * swing))
    film.show(tags[TAKEN], 0, TAKE - 1)

    he = voss.actor("spind", dict(belly=(5, 0, 0), chest=(8, 0, 0), neck=(10, 0, 0), head=(8, 0, 0)),
                    hands={"L": ((0.20, -0.33, 1.20), (-0.75, -0.6, 0.1), (0, 0.4, 0.9)), "R": ((-0.24, -0.26, 1.10), (0.6, -0.7, 0.1), (0.3, 0.3, -0.8))},
                    grip={"L": (0.45, 0.5), "R": (0.35, 0.3)}, legs=True)
    pinch, relaxed = (0.52, 0.55), (0.30, 0.25)

    # The plate leads, the hand follows it. Everything from here on in his own coordinates.
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    hook = (LOCKER[0] - 0.255, 1.60 - 0.024, LOCKER[2] + 0.22)
    spot = lambda f: kit.mix(there(min(f, TAKE), hook), AFTER(f), kit.smooth((f - TAKE) / 12))
    AFTER = kit.gliding(((TAKE, (0.10, -0.50, 1.50)), (78, (0.12, -0.40, 1.42)), (100, (0.06, -0.37, 1.31)), (124, (0.03, -0.35, 1.27)), (173, (0.03, -0.35, 1.275))))
    lean = kit.gliding(((TAKE, (0.72, 0.0, 0.70, 0, 0, 1)), (80, (0.35, 0.35, 0.80, 0, -0.35, 0.95)), (108, (-1, 0.05, 0.0, 0, -0.80, 0.55)), (173, (-1, 0.0, 0.0, 0, -0.86, 0.50))))
    held = dock.plate(film)
    for f in range(TAKE - 1, FRAMES + 1):
        way = lean(f)
        dock.pose_plate(held, f, dock.from_his_eyes(AT(f), YAW(f)[0], spot(f)), dock.from_his_eyes((0, 0, 0), YAW(f)[0], way[:3]),
                        dock.from_his_eyes((0, 0, 0), YAW(f)[0], way[3:]))
    film.show(held, TAKE)

    def left(f):
        grab = there(f, kit.add(dock.handle(LOCKER, min(0.72, OPEN(f)[0])), (0.0, 0, 0.0)))
        push = (*he.touch("L", grab, (0.10, -1, 0.10), (-1, -0.1, 0), (0.55, 0.5), "middle"), 0.7, 0.3, -0.6)
        if f <= 26:
            return push
        along = kit.gliding(((26, (LOCKER[0] - 0.10, 1.40, LOCKER[2] + 0.50)), (44, (LOCKER[0] - 0.20, 1.55, LOCKER[2] + 0.46)), (56, (LOCKER[0] - 0.22, 1.555, LOCKER[2] + 0.27)), (TAKE, kit.add(hook, (0, -0.022, 0)))))
        search = (*he.touch("L", there(f, along(f)), (-0.05, -1, 0.25), (-1, 0, -0.1), pinch), 0.7, 0.3, -0.6)
        way = lean(f)
        edge = kit.add(kit.add(spot(f), way[3:], -0.022 * (1 - kit.smooth((f - 84) / 20))), way[:3], -0.045 * kit.smooth((f - 84) / 20))
        fingers = kit.mix((-0.05, -1, 0.25), (-0.80, -0.55, 0.12), kit.smooth((f - 78) / 28))
        palm = kit.mix((-1, 0, -0.1), (0, 0.40, 0.90), kit.smooth((f - 78) / 28))
        keep = (*he.touch("L", edge, fingers, palm, pinch), 0.6, 0.3, -0.7)
        return kit.mix(push, search, kit.smooth((f - 26) / 14)) if f < TAKE else keep

    def right(f):
        rest = (-0.285, -0.05, 0.845, 0, -0.25, -1, 0.9, 0, 0, -0.4, 0.4, -0.6)
        if f < 112:
            return rest
        way = lean(f)
        wipe = 0.022 * math.sin((f - 142) * 0.24) if f > 142 else 0
        out = dock.Vector(way[:3]).cross(dock.Vector(way[3:]))
        point = kit.add(kit.add(spot(f), way[:3], 0.004 + wipe), tuple(out), 0.012)
        clean = (*he.touch("R", point, (0.72, -0.62, -0.10), tuple(-out), (0.50, 0.40, 0.18), "index"), -0.6, 0.3, -0.7)
        return kit.mix(rest, clean, kit.smooth((f - 114) / 26))

    camera_at = lambda f: there(f, kit.add(tuple(dock.HATCH), (0, 0.10, 0.4)))
    look = dock.steady(((0, (1.0,)), (15, (1.0,)), (22, (0.0,)), (120, (0.0,)), (156, (0.0,)), (163, (1.0,)), (173, (1.0,))))
    inside = lambda f: kit.mix(there(f, (LOCKER[0] - 0.2, 1.52, LOCKER[2] + 0.35)), spot(f), kit.smooth((f - TAKE) / 6))
    dock.play(he, film, 0, 173, {
        "hips": kit.gliding(((0, (0, 0, 0)), (173, (0, 0, 0)))),
        "belly": kit.gliding(((0, (4, 0, 0)), (17, (4, 0, 4)), (28, (6, 0, -10)), (44, (9, 0, 0)), (62, (11, 0, -4)), (84, (4, 0, 6)), (120, (3, 0, 0)), (173, (4, 0, 0)))),
        "chest": kit.gliding(((0, (6, 0, 8)), (17, (7, 0, 6)), (28, (8, 0, -14)), (44, (10, 0, -2)), (62, (13, 0, -6)), (84, (6, 0, 8)), (120, (6, 0, 0)), (173, (7, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 24)), (15, (2, 0, 22)), (26, (6, 0, 0)), (62, (6, 0, 0)), (84, (10, 0, 6)), (120, (13, 0, 0)), (154, (12, 0, 0)), (166, (6, 0, 6)), (173, (6, 0, 6)))),
        "head": kit.gliding(((0, (0, 3, 34)), (14, (1, 3, 30)), (26, (6, 0, -4)), (44, (4, 0, 6)), (62, (2, 0, 0)), (84, (10, 0, 8)), (120, (14, 0, 0)), (154, (13, 0, 0)), (166, (0, 2, 12)), (173, (0, 2, 12))))},
        hands={"L": left, "R": right},
        grip={"L": lambda f: kit.mix((0.62, 0.5), pinch, kit.smooth((f - 28) / 14)), "R": lambda f: kit.mix(relaxed, (0.50, 0.40), kit.smooth((f - 114) / 20))},
        gaze=lambda f: kit.mix(inside(f), camera_at(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=0.4)
    for f in (20, 70, 118, 158):
        he.blink(f)
    loud = "012444143566767643466646456555434254334645342202200000000000000001993574210000000245786524531547641"
    he.speak({k: sum(int(d) for d in loud[k:k + 3]) / 27 for k in range(0, len(loud) - 2, 2)})

    film.camera(sight, lens=37, fstop=2.0, focus=he.eyes[0], first=0)
