"""Film frames 186 to 361: Voss turns round to the pilot and tells what happens to people who run away with a number.

"Dann melde ich die Nummer ab, und du stehst wieder ohne Luft da. Aber so schätz ich dich nicht ein." starts on 10.
Behind him the gate stands open and the lamps of the yard burn.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 176
SAMPLES = 32
SOUND = [(10, dock.line("d3_voss"), 0, "hall")]

AT = kit.gliding(((0, (0.92, 0, -3.92)), (14, (0.74, 0, -3.72)), (30, (0.56, 0, -3.52)), (44, (0.52, 0, -3.47)), (120, (0.52, 0, -3.47)), (175, (0.53, 0, -3.46))))
YAW = kit.gliding(((0, (286,)), (10, (322,)), (22, (344,)), (40, (349,)), (110, (350,)), (160, (348,)), (175, (342,))))


def sight(f):
    """The pilot sits in the hatch and looks up at him a little."""
    breath = 0.005 * math.sin(f / 24 * math.tau / 3.9)
    eye = (0.14 + 0.02 * kit.smooth(f / 170), 1.60 + breath, -1.62 - 0.08 * kit.smooth(f / 170))
    aim = kit.gliding(((0, (0.90, 1.50, -3.9)), (16, (0.66, 1.49, -3.7)), (34, (0.44, 1.48, -3.5)), (175, (0.42, 1.48, -3.5))))(f)
    return eye, kit.add(aim, (0.006 * math.sin(f * 0.05), 0.004 * math.sin(f * 0.037), 0)), 0.5 * math.sin(f * 0.035)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.105, 0.072, 0.044), 9.0, 110, 0.62)
    dock.hall(film, FRAMES, gate_open={0: 5.70})
    dock.yard(film)
    dock.panel(film, (-1.0, 7.5, -21.0), (0, 0.5, -9.0), 2400, dock.WARM, (7.0, 3.5))
    dock.shaft(film, (-1.4, 8.2, -19.5), (0.4, 0.0, -9.5), 13.0, 2.6, 4.6, dock.WARM, 0.10)
    dock.motes(film, (0.4, 1.5, -2.9), (0.8, 0.4, 0.6), 60, FRAMES, size=(0.0004, 0.0010))
    dock.welding(film, (6.6, 2.1, -37.2), (0, FRAMES - 1), watts=900, towards=(-0.5, 0.2, 0.9), seed=3, rate=2.0)
    # The lamp over the pit on his face, the yard on his shoulders.
    dock.panel(film, (-1.4, 2.5, -1.9), (0.5, 1.5, -3.4), 26, dock.WARM, (0.9, 0.7))
    dock.panel(film, (1.75, 2.5, -4.7), (0.5, 1.5, -3.5), 55, dock.SODIUM, (0.5, 0.6))
    dock.panel(film, (0.05, 1.25, -2.1), (0.5, 1.5, -3.4), 2.2, dock.WARM, (0.4, 0.3))

    he, g = tags.voss_standing(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    step = lambda f: math.sin((f + 4) * math.tau / 28) * (1 - kit.smooth((f - 22) / 14))
    # Once he looks at the hall behind the pilot, once at the floor.
    look = dock.steady(((0, (1.0,)), (102, (1.0,)), (107, (0.0,)), (114, (0.0,)), (119, (1.0,)), (175, (1.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (2, 0, 4)), (30, (3, 0, 0)), (110, (3, 0, 0)), (175, (3, 0, 0)))),
        "chest": kit.gliding(((0, (3, 0, 8)), (18, (4, 0, 3)), (44, (5, 0, 0)), (110, (6, 0, 0)), (130, (7, 0, 1)), (175, (6, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 20)), (12, (2, 0, 8)), (30, (3, 0, 0)), (104, (3, 0, 0)), (112, (6, 0, 4)), (122, (3, 0, 0)), (175, (3, 0, -2)))),
        # The lens is at the height of his eyes, so his head has to be upright.
        "head": kit.gliding(((0, (-9, 0, 24)), (10, (-10, 0, 8)), (22, (-11, 0, 0)), (40, (-9, -2, 0)), (56, (-11, 0, 0)), (78, (-10, -4, 1)), (100, (-11, -2, 0)), (111, (0, 0, 6)), (122, (-11, 3, 0)),
                             (136, (-12, 6, 1)), (156, (-11, 6, 0)), (168, (-11, 2, 0)), (175, (-10, 0, -8))))},
        hands={side: lambda f, side=side, way=way: he.loose(side, 0.10 * way * step(f)) for side, way in (("R", 1), ("L", -1))},
        grip={side: lambda f: g["rest"] for side in "RL"}, gaze=lambda f: kit.mix(there(f, (1.0, 0.4, -1.6)), there(f, sight(f)[0]), look(f)[0]), at=AT, yaw=YAW, step=1, seed=4.1)
    for f in (5, 57, 106, 119, 152):
        he.blink(f)
    dock.talk(he, {"d3_voss": 10})
    eye, face = film.camera(sight, lens=50), dock.to_face(he, sight)
    dock.pull(film, eye, {f: face(f) for f in range(0, FRAMES, 8)}, {0: 2.2})
