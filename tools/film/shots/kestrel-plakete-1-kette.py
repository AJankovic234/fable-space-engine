"""Voss lets the plate drop out of his fist into its chain, right in front of the pilot.

"Kestrel vier. Die hat Halden gehört, 'nem Kurier. Bei dem war ich zu spät." starts on frame 14, the pilot asks on 158.
The focus leaves the plate when Voss comes to the name. He cannot look at the pilot while he says the last sentence.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 228
SAMPLES = 32
SOUND = [(1, "public/assets/sfx/kestrel_sfx_kette.mp3", -6), (14, dock.line("c1_voss"), 0, "hall"), (158, dock.line("c2_vier"), 0)]

FALL = 2
AT = kit.gliding(((0, (-0.10, 0, -1.95)), (60, (-0.11, 0, -1.93)), (150, (-0.12, 0, -1.94)), (227, (-0.11, 0, -1.92))))
YAW = kit.gliding(((0, (-3,)), (110, (-5,)), (227, (-3,))))
# Between thumb and index finger; the plate hangs a hand's breadth below.
HOLD = kit.gliding(((0, (0.150, 1.258, -1.330)), (FALL + 5, (0.150, 1.244, -1.330)), (40, (0.148, 1.240, -1.326)), (90, (0.154, 1.228, -1.328)), (140, (0.160, 1.206, -1.336)), (170, (0.158, 1.212, -1.330)),
                    (227, (0.152, 1.222, -1.322))))


def sight(f):
    breath = 0.005 * math.sin(f / 24 * math.tau / 2.6)
    eye = tuple(dock.HATCH - dock.OUT * (0.55 - 0.045 * kit.smooth(f / 227)) + dock.UP * (0.02 + breath))
    return eye, kit.add((0.050, 1.386, -1.75), (0.004 * math.sin(f * 0.05), 0, 0)), 0.5 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    # One of these would look like a ninth lamp on the meter, the other like a flame under his hand.
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, lambda f: 0.0, lambda f: 4 if f < 100 else 3.4 if f < 104 else 3)
    dock.motes(film, (0.0, 1.35, -1.4), (0.4, 0.25, 0.25), 60, FRAMES, size=(0.0003, 0.0008))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -2.0), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.85), 1.4, dock.WARM, (0.35, 0.25))
    # For the steel: a strip it can mirror while it turns.
    strip = dock.panel(film, (0.70, 1.35, -0.90), (0.15, 1.10, -1.30), 1.6, dock.WARM, (0.10, 0.45))
    strip.visible_glossy = True
    dock.panel(film, (0.20, 1.30, -0.80), (0.15, 1.10, -1.30), 1.7, dock.WARM, (0.34, 0.16)).visible_glossy = True

    plate = tags.plate(film)

    def spin(f):
        """The chain unwinds, flashes once in the lamp, swings past and comes to rest with the four holes to the pilot.
        A few degrees less and the plate would mirror the lamp for the whole scene."""
        t = max(0, f - FALL)
        return 368 - 168 * math.exp(-t / 16) * math.cos(0.10 * t) + 4 * math.sin(0.045 * t) * kit.smooth(t / 40)

    line, poses = tags.dangling(film, plate, FRAMES, HOLD, spin, length=0.105, caught=(FALL, lambda f: kit.add(HOLD(f), (-0.004, -0.030, 0.012))))
    for f, (c, r, u) in enumerate(poses):
        tags.lay(plate, f, c, r, u)
    tags.beads(film, line)

    he, g = tags.voss_with_the_plate(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)

    def left(f):
        # Back of the hand up and out, thumb and index finger to the pilot: that is how one holds something out.
        return he.touch("L", there(f, HOLD(f)), way(f, (-0.52, 0.12, 0.80)), way(f, (-0.52, -0.76, -0.22)), g["pinch"], "pinch")

    eyes = lambda f: there(f, sight(f)[0])
    look = dock.steady(((0, (1.0,)), (16, (1.0,)), (22, (0.0,)), (48, (0.0,)), (55, (1.0,)), (104, (1.0,)), (111, (0.0,)), (160, (0.0,)), (168, (1.0,)), (227, (1.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (13, 0, 0)), (110, (14, 0, 0)), (150, (15, 0, 0)), (227, (14, 0, 0)))),
        "chest": kit.gliding(((0, (16, 0, 0)), (110, (17, 0, 0)), (146, (20, 0, 2)), (180, (17, 0, 0)), (227, (17, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (24, (3, 0, 3)), (55, (1, 0, 0)), (100, (2, 0, 0)), (116, (9, 0, 4)), (156, (11, 0, 4)), (176, (2, 0, 0)), (227, (2, 0, 0)))),
        "head": kit.gliding(((0, (-4, 0, 0)), (16, (-4, 0, 0)), (26, (9, 2, 5)), (46, (9, 2, 5)), (58, (-4, 0, 0)), (82, (-3, -2, 0)), (102, (-2, -2, 0)), (114, (13, -3, 4)), (152, (15, -3, 6)),
                             (172, (-3, 0, 1)), (196, (-4, 2, -2)), (227, (-3, 2, 0))))},
        hands={"L": left, "R": lambda f: tags.on_the_rim(he, "R", AT(f), YAW(f)[0], -0.33)},
        grip={"L": lambda f: kit.mix(g["fist"], g["pinch"], kit.smooth((f - FALL + 3) / 5)), "R": lambda f: g["rim"]},
        gaze=lambda f: kit.mix(there(f, poses[min(f, FRAMES)][0]), eyes(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=2.8)
    for f in (20, 52, 108, 131, 170, 205):
        he.blink(f)
    dock.talk(he, {"c1_voss": 14})
    eye = film.camera(sight, lens=31)
    face = dock.to_face(he, sight)
    dock.pull(film, eye, {0: 0.60, 46: 0.59, **{f: face(f) for f in (62, 100, 116, 150, 172, 200, 227)}}, {0: 2.0})
