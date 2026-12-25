"""Close on Voss while the lamps beside him go out.

"Dann dreh sie wieder auf." starts on frame 4, "Kann ich nicht, die Luft gehört AETHER. Was hier noch steht, reicht vielleicht
zwei Minuten." on 57. While he looks at the meter another lamp dies (DEAD). Then something comes to his mind.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 208
SAMPLES = 32
DEAD = 148
SOUND = [(4, dock.line("b3_vier"), 0), (57, dock.line("b4_voss"), 0, "hall")]

AT = kit.gliding(((0, (0.03, 0, -1.94)), (100, (0.02, 0, -1.93)), (190, (0.02, 0, -1.93)), (207, (-0.03, 0, -1.97))))
YAW = kit.gliding(((0, (0,)), (84, (0,)), (98, (-3,)), (126, (0,)), (190, (0,)), (207, (-12,))))
LOCKER = (-2.4, 1.4, -1.6)


def sight(f):
    breath = 0.007 * math.sin(f / 24 * math.tau / (2.7 - 0.5 * kit.smooth(f / 200)))
    eye = tuple(dock.HATCH - dock.OUT * (0.55 - 0.035 * kit.smooth(f / 200)) + dock.UP * (0.03 + breath) + dock.Vector((-0.010, 0, 0)))
    return eye, kit.add((0.050, 1.440, -1.75), (0.006 * math.sin(f * 0.05), 0, 0)), 0.8 * math.sin(f * 0.035)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 6 if f < DEAD else 5.4 if f < DEAD + 5 else 5)
    dock.motes(film, (0.0, 1.35, -1.4), (0.4, 0.25, 0.25), 60, FRAMES, size=(0.0003, 0.0008))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -2.0), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.85), 1.4, dock.WARM, (0.35, 0.25))

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    look = dock.steady(((0, (0.0,)), (82, (0.0,)), (88, (1.0,)), (102, (1.0,)), (108, (0.0,)), (127, (0.0,)), (133, (1.0,)), (157, (1.0,)), (163, (0.0,)), (193, (0.0,)), (198, (2.0,)), (207, (2.0,))))

    def gaze(f):
        u, meter = look(f)[0], tags.HEAD if f < 115 else tags.METER
        if u > 1:
            return kit.mix(there(f, sight(f)[0]), there(f, LOCKER), u - 1)
        return kit.mix(there(f, sight(f)[0]), there(f, meter), u)

    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (14, 0, 0)), (84, (14, 0, 0)), (100, (13, 0, -2)), (120, (15, 0, 0)), (190, (15, 0, 0)), (207, (12, 0, -4)))),
        "chest": kit.gliding(((0, (17, 0, 0)), (84, (17, 0, 0)), (98, (15, 0, -5)), (116, (18, 0, 0)), (136, (17, 0, -4)), (164, (18, 0, 0)), (190, (18, 0, 0)), (207, (14, 0, -8)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (56, (2, 0, 0)), (82, (1, 0, 0)), (94, (-3, 0, -9)), (112, (2, 0, 0)), (128, (2, 0, 0)), (139, (0, 0, -9)), (156, (0, 0, -9)), (168, (3, 0, 0)), (192, (3, 0, 0)), (207, (1, 0, -14)))),
        # He shakes his head on "Kann ich nicht", jerks it at the outlet, reads the meter, comes back to the pilot.
        "head": kit.gliding(((0, (-3, 0, 0)), (30, (-3, 4, 1)), (52, (-3, 3, 0)), (60, (-2, 1, 7)), (68, (-2, 0, -7)), (76, (-3, 0, 3)), (83, (-3, 0, 0)), (94, (-10, 2, -17)), (101, (-8, 2, -15)), (111, (-3, 0, 0)),
                             (127, (-2, -2, 0)), (138, (-6, 0, -16)), (156, (-5, 0, -16)), (168, (-2, -2, 0)), (178, (2, -1, 0)), (190, (-3, -3, 0)), (207, (-2, 0, -24))))},
        # Both hands let go of the rim as he turns away.
        hands={side: lambda f, side=side, x=x: he.between(tags.on_the_rim(he, side, AT(f), YAW(f)[0], x), he.loose(side), kit.smooth((f - 191) / 22)) for side, x in (("R", -0.30), ("L", 0.40))},
        grip={side: lambda f: g["rim"] for side in "RL"}, gaze=gaze, at=AT, yaw=YAW, step=1, seed=2.6)
    for f in (18, 50, 85, 109, 131, 160, 195):
        he.blink(f)
    dock.talk(he, {"b4_voss": 57})
    eye, face = film.camera(sight, lens=40), dock.to_face(he, sight)
    dock.pull(film, eye, {f: face(f) for f in range(0, FRAMES, 8)}, {0: 1.9})


def finish(f, source, target):
    tight = kit.smooth((f + 118) / 240)
    dock.through_lids(source, target, max(0.0, 0.13 * tight + 0.05 * tight * math.sin((f + 208) / 24 * math.tau / 2.4)))
