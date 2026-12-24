"""Film frames 168 to 377: Voss leans in, checks the pilot's eyes and waits for a name.

His lines start at frame 0 (question at 65) and 140. The mask hides that the lips do not follow.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 210
SAMPLES = 28
SOUND = [(0, "public/assets/sfx/kestrel_wake_01_voss.mp3", 0), (140, "public/assets/sfx/kestrel_wake_02_voss.mp3", 0)]
# Loudness of the two recordings, one digit for every film frame.
LOUD = {0: "1388643200000000555659512565466541000000000147349854648568776530000014848657777545322003335577867477331",
        140: "2798678805775310000000047765419994576556684564285555665606872"}

AT = kit.gliding(((0, (0.62, 0.0, -2.12)), (24, (0.10, 0.0, -1.90)), (40, (0.05, 0, -1.86)), (110, (0.06, 0, -1.87)), (150, (0.04, 0, -1.85)), (209, (0.05, 0, -1.85))))
YAW = kit.gliding(((0, (24,)), (24, (4,)), (110, (2,)), (209, (3,))))


def sight(f):
    breath = 0.005 * math.sin(f / 24 * math.tau / 3.9 + 1)
    eye = tuple(dock.HATCH - dock.OUT * (0.94 - 0.14 * kit.smooth(f / 200)) + dock.UP * (-0.03 + breath))
    # The lamp hurts: he turns away a little and comes back.
    away = kit.gliding(((0, (0.10, 0.0)), (12, (0.05, 0.02)), (24, (-0.05, -0.05)), (46, (-0.03, -0.03)), (76, (0.02, 0.015)), (209, (0.02, 0.02))))(f)
    aim = dock.Vector(eye) + dock.OUT + dock.Vector((away[0], 0, 0)) + dock.UP * (away[1] + 0.125)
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
    dock.motes(film, (0, 1.45, -1.9), (0.7, 0.4, 0.5), 90, FRAMES)
    # What the hall behind the pilot sends back to his face, and an edge of light on hair and shoulders.
    dock.panel(film, (-1.5, 2.3, -0.5), (0, 1.5, -1.7), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.15, 2.5, -2.9), (0.05, 1.5, -1.8), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-1.25, 2.2, -2.8), (0.05, 1.5, -1.8), 34, dock.SODIUM, (0.4, 0.6))

    # The torch and the hatch throw some light back up. It opens his eyes.
    dock.panel(film, (-0.42, 1.30, -0.92), (0.05, 1.50, -1.65), 1.3, dock.WARM, (0.35, 0.25))
    inside = film.lamp(dock.WARM, 0.16)
    film.place(inside, 0, tuple(dock.HATCH - dock.OUT * 0.72 + dock.UP * 0.20))
    film.key(0, 0.9, light=inside)

    lens = lambda f: dock.in_his_eyes(AT(f), YAW(f)[0], sight(f)[0])
    he = voss.actor("lampe", dict(belly=(12, 0, 0), chest=(16, 0, 0), neck=(4, 0, 0), head=(-4, 0, 0)),
                    hands={"R": ((-0.27, -0.46, 1.27), (0.1, -0.3, 0.9), (0.5, -0.6, -0.2)), "L": ((0.25, -0.30, 1.00), (-0.55, -0.8, 0.1), (0, 0, 1))},
                    grip={"R": (0.85, 0.7), "L": (0.35, 0.5)})
    torch, bulb = dock.torch(film, he, "R")
    for f, u in ((0, 0), (5, 0), (6, 0.9), (48, 1.0), (56, 1.0), (60, 0.0)):
        film.key(f, 26 * u, light=torch)
        film.key(f, u, lamps=bulb)
    shine, screen = dock.scanner(film, he, "L")
    for f, u in ((0, 0), (108, 0), (111, 0.8), (113, 0.45), (116, 1.0), (160, 0.95), (163, 0.8), (209, 0.9)):
        film.key(f, 1.1 * u, light=shine)
        film.key(f, u, lamps=screen)

    # Right hand: the lamp searches one eye, then the other, and goes down.
    where = kit.gliding(((0, (-0.32, -0.22, 1.05)), (12, (-0.27, -0.44, 1.28)), (30, (-0.22, -0.48, 1.31)), (44, (-0.29, -0.47, 1.30)), (54, (-0.30, -0.42, 1.22)),
                         (74, (-0.30, -0.16, 0.90)), (209, (-0.30, -0.14, 0.89))))
    aside = kit.gliding(((0, (0.5, -0.9)), (12, (0.05, 0.05)), (24, (-0.07, 0.02)), (36, (0.09, 0.03)), (46, (0.02, 0.0)), (56, (0.3, -0.5)), (74, (0.4, -1.4)), (209, (0.4, -1.5))))

    def right(f):
        wrist, (dx, dz) = where(f), aside(f)
        beam = dock.Vector(lens(f)) - dock.Vector(wrist) + dock.Vector((dx, 0, dz))
        fingers, palm = he.wield("R", beam, (0.35, -0.10, 0.9))
        return (*wrist, *fingers, *palm, -0.5, 0.25, -0.8)

    left = dock.steady(((0, (0.285, -0.05, 0.845, -0.1, -0.5, -0.9, -0.8, 0, 0.1, 0.5, 0.4, -0.7)), (92, (0.285, -0.05, 0.845, -0.1, -0.5, -0.9, -0.8, 0, 0.1, 0.5, 0.4, -0.7)),
                        (116, (0.215, -0.355, 1.085, -0.80, -0.35, 0.36, 0.10, 0.76, 0.68, 0.5, 0.35, -0.8)),
                        (150, (0.215, -0.355, 1.075, -0.80, -0.35, 0.36, 0.10, 0.76, 0.68, 0.5, 0.35, -0.8)), (209, (0.22, -0.35, 1.055, -0.80, -0.35, 0.34, 0.10, 0.76, 0.68, 0.5, 0.35, -0.8))))
    screen_at = (0.13, -0.42, 1.12)
    watch = dock.steady(((0, (0.0,)), (108, (0.0,)), (115, (1.0,)), (146, (1.0,)), (151, (0.0,)), (174, (0.0,)), (179, (1.0,)), (190, (1.0,)), (195, (0.0,))))
    # He is bent over the hatch for the whole shot, so the head carries the play.
    dock.play(he, film, 0, 209, {
        "belly": kit.gliding(((0, (4, 0, 0)), (24, (12, 0, 0)), (60, (13, 0, 0)), (96, (11, 0, 0)), (209, (12, 0, 0)))),
        "chest": kit.gliding(((0, (8, 0, -6)), (24, (16, 0, 0)), (46, (17, 0, 1)), (96, (14, 0, 0)), (209, (15, 0, 0)))),
        "neck": kit.gliding(((0, (8, 0, -6)), (20, (3, 0, 0)), (60, (2, 0, 0)), (74, (4, 3, 0)), (100, (4, 3, 0)), (116, (10, 0, 2)), (146, (9, 0, 1)), (154, (4, -1, 0)), (209, (4, 0, 0)))),
        "head": kit.gliding(((0, (4, 0, -10)), (20, (-5, 2, 0)), (30, (-4, -4, 2)), (44, (-5, 3, -2)), (62, (-5, 0, 0)), (74, (-3, 7, 0)), (98, (-3, 7, 1)), (114, (9, 0, 3)),
                             (134, (11, 0, 3)), (144, (7, -1, 2)), (148, (0, 0, 5)), (153, (-2, 0, -5)), (158, (-3, 1, 4)), (163, (-3, 1, -3)), (168, (-4, 1, 0)), (176, (1, 0, 2)),
                             (188, (2, 0, 2)), (196, (-4, 2, 0)), (209, (-4, 3, 0))))},
        hands={"R": right, "L": left}, grip={"R": lambda f: (0.86, 0.72), "L": lambda f: (0.20, 0.35)},
        gaze=lambda f: kit.mix(lens(f), screen_at, watch(f)[0]), at=AT, yaw=YAW, seed=1.3)
    for f in (13, 69, 101, 131, 170, 193):
        he.blink(f)
    loud = {}
    for start, digits in LOUD.items():
        for k in range(0, len(digits) - 2, 2):
            loud[start + k] = sum(int(d) for d in digits[k:k + 3]) / 27
    he.speak(loud)

    eye = film.camera(sight, lens=42)
    dock.pull(film, eye, {0: 2.6, 18: 1.50, 40: 1.36, 120: 1.32, 209: 1.24}, {0: 1.6, 40: 2.0, 209: 2.0})


BLINK = kit.gliding(((0, (0.0,)), (9, (0.1,)), (12, (0.75,)), (16, (0.62,)), (26, (0.38,)), (40, (0.32,)), (60, (0.0,)), (124, (0.0,)), (127, (1.0,)), (129, (1.0,)), (134, (0.0,)), (209, (0.0,))))


def finish(f, source, target):
    dock.through_lids(source, target, BLINK(f)[0])
