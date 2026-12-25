"""What the plate costs. Close on Voss, the plate still between them.

The pilot asks on frame 8, "Dass du sie abarbeitest. Ich hab Fracht hier stehen und zu wenig Piloten." starts on 52.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 176
SAMPLES = 32
SOUND = [(8, dock.line("c4_vier"), 0), (52, dock.line("c5_voss"), 0, "hall")]

AT = kit.gliding(((0, (-0.09, 0, -1.93)), (94, (-0.10, 0, -1.93)), (112, (-0.12, 0, -1.94)), (175, (-0.09, 0, -1.91))))
YAW = kit.gliding(((0, (-2,)), (94, (-2,)), (112, (-6,)), (136, (-5,)), (175, (-2,))))
HOLD = kit.gliding(((0, (0.150, 1.236, -1.330)), (60, (0.148, 1.238, -1.326)), (100, (0.158, 1.226, -1.334)), (140, (0.152, 1.236, -1.326)), (175, (0.146, 1.246, -1.318))))


def sight(f):
    breath = 0.005 * math.sin(f / 24 * math.tau / 2.3 + 0.8)
    eye = tuple(dock.HATCH - dock.OUT * (0.54 - 0.04 * kit.smooth(f / 175)) + dock.UP * (0.04 + breath) + dock.Vector((0.015, 0, 0)))
    return eye, kit.add((0.066, 1.450, -1.75), (0.005 * math.sin(f * 0.05 + 1), 0, 0)), -0.8 + 0.6 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 1 if f < 96 else 0.5 if f < 100 else 1)
    dock.motes(film, (0.0, 1.35, -1.4), (0.4, 0.25, 0.25), 60, FRAMES, size=(0.0003, 0.0008))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -2.0), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.85), 1.4, dock.WARM, (0.35, 0.25))
    strip = dock.panel(film, (0.70, 1.35, -0.90), (0.15, 1.10, -1.30), 1.6, dock.WARM, (0.10, 0.45))
    strip.visible_glossy = True

    plate = tags.plate(film)
    line, poses = tags.dangling(film, plate, FRAMES, HOLD, lambda f: 146 + 24 * math.sin(f * 0.030 + 0.4), length=0.105)
    for f, (c, r, u) in enumerate(poses):
        tags.lay(plate, f, c, r, u)
    tags.beads(film, line)

    he, g = tags.voss_with_the_plate(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    left = lambda f: he.touch("L", there(f, HOLD(f)), way(f, (-0.52, 0.12, 0.80)), way(f, (-0.52, -0.76, -0.22)), g["pinch"], "pinch")
    # On "Ich hab Fracht hier stehen" he nods back at the hall behind him.
    eyes, crates = lambda f: there(f, sight(f)[0]), lambda f: there(f, (-3.4, 1.3, -6.0))
    look = dock.steady(((0, (1.0,)), (95, (1.0,)), (101, (0.0,)), (128, (0.0,)), (136, (1.0,)), (175, (1.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (14, 0, 0)), (94, (14, 0, 0)), (112, (13, 0, -4)), (138, (14, 0, -2)), (175, (15, 0, 0)))),
        "chest": kit.gliding(((0, (17, 0, 0)), (48, (17, 0, 0)), (62, (18, 0, 0)), (94, (17, 0, 0)), (112, (16, 0, -5)), (138, (17, 0, -2)), (175, (18, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (40, (2, 1, 0)), (56, (4, 0, 0)), (94, (3, 0, 0)), (110, (1, 0, -8)), (126, (1, 0, -8)), (140, (3, 0, 0)), (175, (3, 0, 0)))),
        "head": kit.gliding(((0, (-3, 2, 0)), (30, (-3, 4, 1)), (52, (-3, 2, 0)), (60, (2, 0, 0)), (72, (-3, 0, 0)), (92, (-3, 0, 0)), (108, (-3, 3, -15)), (116, (2, 3, -16)), (126, (-3, 2, -14)), (138, (-4, 0, 0)),
                             (150, (1, -2, 0)), (162, (-3, -3, 1)), (175, (-3, -2, 0))))},
        hands={"L": left, "R": lambda f: tags.on_the_rim(he, "R", AT(f), YAW(f)[0], -0.33)},
        grip={"L": lambda f: g["pinch"], "R": lambda f: g["rim"]},
        gaze=lambda f: kit.mix(crates(f), eyes(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=5.1)
    for f in (24, 57, 99, 133, 168):
        he.blink(f)
    dock.talk(he, {"c5_voss": 52})
    eye, face = film.camera(sight, lens=40), dock.to_face(he, sight)
    dock.pull(film, eye, {f: face(f) for f in range(0, FRAMES, 12)}, {0: 1.8})
