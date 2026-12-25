"""Film frames 150 to 275: Voss looks into the pilot's eyes with a lamp and asks for a name.

"... bleib liegen. Ich bin Voss. Weißt du, wie du heißt?" has begun before the cut. The pilot answers on 106.
The mask hides that the lips do not follow.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 126
SAMPLES = 28
OFF = 53
SOUND = [(106, dock.line("a2_vier"), 0)]

AT = kit.gliding(((0, (0.05, 0, -1.90)), (60, (0.05, 0, -1.89)), (125, (0.04, 0, -1.90))))
YAW = lambda f: (3.0,)


def sight(f):
    breath = 0.005 * math.sin(f / 24 * math.tau / 3.9 + 1)
    eye = tuple(dock.HATCH - dock.OUT * (0.80 - 0.10 * kit.smooth(f / 150)) + dock.UP * (-0.01 + breath))
    # The lamp hurts: he turns away a little and comes back.
    away = kit.gliding(((0, (0.02, 0.0)), (10, (0.06, 0.02)), (26, (-0.03, -0.02)), (50, (-0.01, -0.01)), (76, (0.02, 0.010)), (125, (0.02, 0.012))))(f)
    aim = dock.Vector(eye) + dock.OUT + dock.Vector((away[0], 0, 0)) + dock.UP * (away[1] + 0.085)
    return eye, tuple(aim), 1.5 - 1.5 * kit.smooth(f / 60) + 0.5 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    dock.hall(film, FRAMES)
    dock.nest(film)["lamps"] = 0.002
    # The outlet that kestrel-luft shuts. Here it still blows.
    tags.air(film, FRAMES, lambda f: 1.0, lambda f: 8)
    claw = dock.claw(film)
    for f in range(0, FRAMES + 1, 6):
        film.place(claw, f, (2.7 + 0.004 * f, 5.4, -5.8), (22 + 3 * math.sin(f * 0.03), 0, 1.4 * math.sin(f * 0.1)))
    dock.motes(film, (0, 1.45, -1.7), (0.7, 0.4, 0.4), 90, FRAMES)
    # What the hall behind the pilot sends back to his face, and an edge of light on hair and shoulders.
    dock.panel(film, (-1.5, 2.3, -0.7), (0, 1.5, -1.8), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -1.9), 60, dock.SODIUM, (0.5, 0.5))
    # The torch and the hatch throw some light back up. It opens his eyes.
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.75), 1.4, dock.WARM, (0.35, 0.25))
    inside = film.lamp(dock.WARM, 0.16)
    film.place(inside, 0, tuple(dock.HATCH - dock.OUT * 0.72 + dock.UP * 0.20))
    film.key(0, 0.9, light=inside)

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    torch, bulb = dock.torch(film, he, "R", over=True)
    for f, u in ((0, 1.0), (OFF - 2, 1.0), (OFF, 0.0)):
        film.key(f, 26 * u, light=torch)
        film.key(f, u, lamps=bulb)

    # The lamp looks into one eye, then into the other, and goes down.
    right = lambda f: he.between(tags.lamp_beside(he, AT(f), YAW(f)[0], sight(f)[0], f + 57), he.loose("R", 0.02), kit.smooth((f - OFF - 3) / 26))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (13, 0, 0)), (60, (14, 0, 0)), (125, (13, 0, 0)))),
        "chest": kit.gliding(((0, (16, 0, 0)), (40, (17, 0, 1)), (76, (16, 0, 0)), (125, (17, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (56, (2, 0, 0)), (70, (2, 3, 0)), (96, (2, 3, 0)), (125, (2, 0, 0)))),
        "head": kit.gliding(((0, (-4, -3, 1)), (12, (-5, -4, 3)), (28, (-4, 3, -3)), (44, (-4, 2, 0)), (60, (-4, 0, 0)), (72, (-3, 6, 0)), (92, (-3, 6, 1)), (106, (-3, 5, 0)), (118, (-1, 2, 0)), (125, (-2, 1, 0))))},
        hands={"R": right, "L": lambda f: tags.on_the_rim(he, "L", AT(f), YAW(f)[0], 0.38)},
        grip={"R": lambda f: g["lamp"], "L": lambda f: g["rim"]},
        gaze=lambda f: there(f, kit.add(sight(f)[0], (0.032 * math.cos(0.10 * f) * (1 - kit.smooth((f - 44) / 10)), 0, 0))), at=AT, yaw=YAW, step=1, seed=1.3)
    for f in (9, 47, 80, 113):
        he.blink(f)
    dock.talk(he, {"a1_voss": -22})

    eye, face = film.camera(sight, lens=35), dock.to_face(he, sight)
    dock.pull(film, eye, {f: face(f) for f in range(0, FRAMES, 12)}, {0: 1.8})


SQUINT = kit.gliding(((0, (0.34,)), (6, (0.62,)), (12, (0.50,)), (22, (0.36,)), (30, (0.42,)), (OFF - 3, (0.30,)), (OFF + 14, (0.0,)), (125, (0.0,))))


def finish(f, source, target):
    dock.through_lids(source, target, SQUINT(f)[0])
