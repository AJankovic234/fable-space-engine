"""The pilot gets a name. Close on Voss.

"Und wie nennst du mich jetzt?" starts on frame 9, "Vier. Das steht drauf, und im Funk versteht's jeder." on 76. He looks down
at the plate in the reader, knocks twice on the frame (178, 184) and goes.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 206
SAMPLES = 32
SOUND = [(9, dock.line("c9_vier"), 0), (76, dock.line("c10_voss"), 0, "hall"), (178, "public/assets/sfx/kestrel_sfx_klopfen.mp3", -6)]

KNOCKS = (178, 184)
AT = kit.gliding(((0, (0.03, 0, -1.94)), (100, (0.02, 0, -1.93)), (176, (0.03, 0, -1.93)), (190, (0.05, 0, -1.98)), (205, (0.26, 0, -2.18))))
YAW = kit.gliding(((0, (0,)), (100, (1,)), (178, (1,)), (190, (14,)), (205, (62,))))
PLATE = (0.030, 0.985, -1.500)


def sight(f):
    breath = 0.006 * math.sin(f / 24 * math.tau / 3.4 + 0.6)
    eye = tuple(dock.HATCH - dock.OUT * (0.545 - 0.03 * kit.smooth(f / 150)) + dock.UP * (0.03 + breath) + dock.Vector((-0.010, 0, 0)))
    return eye, kit.add((0.052, 1.445, -1.75), (0.005 * math.sin(f * 0.045), 0.030 * kit.smooth((f - 184) / 20), 0)), 0.6 * math.sin(f * 0.035 + 1)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, lambda f: 1.0, lambda f: 8)
    dock.motes(film, (0.0, 1.35, -1.4), (0.4, 0.25, 0.25), 70, FRAMES, size=(0.0003, 0.0008), drift=(0.16, 0.10, 0.14))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -2.0), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.85), 1.4, dock.WARM, (0.35, 0.25))

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    knock = lambda f: sum(max(0.0, 1 - abs(f - k + 1) / 3) for k in KNOCKS)
    leaves = lambda f: kit.smooth((f - 188) / 13)

    def right(f):
        lean = tags.on_the_rim(he, "R", AT(f), YAW(f)[0], -0.30)
        lean = (*kit.add(lean[:3], (0, 0, 0.030 * knock(f))), *lean[3:])
        return kit.mix(lean, he.loose("R"), leaves(f))

    left = lambda f: kit.mix(tags.on_the_rim(he, "L", AT(f), YAW(f)[0], 0.40), he.loose("L"), kit.smooth((f - 180) / 14))
    eyes = lambda f: there(f, sight(f)[0])
    look = dock.steady(((0, (1.0,)), (52, (1.0,)), (57, (0.0,)), (69, (0.0,)), (74, (1.0,)), (102, (1.0,)), (107, (0.0,)), (126, (0.0,)), (132, (1.0,)), (186, (1.0,)), (192, (2.0,)), (205, (2.0,))))

    def gaze(f):
        u = look(f)[0]
        if u > 1:
            return kit.mix(eyes(f), there(f, (2.6, 1.5, -5.0)), u - 1)
        return kit.mix(there(f, PLATE), eyes(f), u)

    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (14, 0, 0)), (100, (15, 0, 0)), (176, (14, 0, 0)), (192, (6, 0, 0)), (205, (2, 0, 0)))),
        "chest": kit.gliding(((0, (17, 0, 0)), (70, (18, 0, 0)), (110, (18, 0, 3)), (150, (17, 0, 0)), (176, (17, 0, 0)), (192, (8, 0, 5)), (205, (4, 0, 6)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (50, (2, 1, 0)), (60, (6, 0, 0)), (74, (2, 0, 0)), (102, (2, 0, 0)), (112, (6, 0, 0)), (126, (6, 0, 0)), (138, (2, 0, 0)), (184, (3, 0, 0)), (194, (3, 0, 14)), (205, (3, 0, 10)))),
        "head": kit.gliding(((0, (-3, 0, 0)), (26, (-3, 4, 0)), (48, (-3, 4, 1)), (60, (5, 1, 0)), (73, (-4, 0, 0)), (80, (3, 0, 0)), (92, (-3, 0, 0)), (102, (-3, 0, 0)), (112, (6, 1, 0)), (126, (6, 0, 0)), (138, (-4, -2, 0)),
                             (150, (0, -3, 0)), (164, (-4, -1, 0)), (182, (-2, 0, 0)), (194, (0, 0, 20)), (205, (0, 0, 14))))},
        hands={"R": right, "L": left},
        grip={"R": lambda f: kit.mix(g["rim"], g["rest"], leaves(f)), "L": lambda f: kit.mix(g["rim"], g["rest"], kit.smooth((f - 180) / 12))},
        gaze=gaze, at=AT, yaw=YAW, step=1, seed=1.7)
    for f in (22, 55, 98, 142, 187):
        he.blink(f)
    dock.talk(he, {"c10_voss": 76})
    eye, face = film.camera(sight, lens=40), dock.to_face(he, sight)
    dock.pull(film, eye, {f: face(f) for f in range(0, FRAMES, 8)}, {0: 1.9})
