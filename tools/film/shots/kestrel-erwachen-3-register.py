"""Film frames 276 to 503: close on Voss, who has looked the pilot up and found nothing.

"... Wo bin ich?" has begun before the cut. "Auf Kestrel, Dock zwei. ..." starts on 33, "Und im Register stehst du auch nicht."
on 156: he reads it off the station's scanner (READ), and it lights his face from below.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 228
SAMPLES = 32
READ = 132
SOUND = [(33, dock.line("a3_voss"), 0, "hall")]

AT = kit.gliding(((0, (0.02, 0, -1.93)), (110, (0.02, 0, -1.93)), (227, (0.02, 0, -1.92))))
YAW = kit.gliding(((0, (0,)), (36, (0,)), (48, (3,)), (70, (0,)), (227, (0,))))


def sight(f):
    breath = 0.005 * math.sin(f / 24 * math.tau / 3.7)
    eye = tuple(dock.HATCH - dock.OUT * (0.56 - 0.035 * kit.smooth(f / 220)) + dock.UP * (0.02 + breath))
    return eye, kit.add((0.050, 1.415, -1.75), (0.005 * math.sin(f * 0.045), 0, 0)), 0.6 * math.sin(f * 0.035)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, lambda f: 1.0, lambda f: 8)
    dock.motes(film, (0.0, 1.35, -1.4), (0.4, 0.25, 0.25), 60, FRAMES, size=(0.0003, 0.0008))
    dock.panel(film, (-1.5, 2.3, -0.9), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -2.0), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-0.42, 1.20, -0.95), (0.05, 1.45, -1.85), 1.4, dock.WARM, (0.35, 0.25))

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    shine, screen = dock.scanner(film, he, "L", turn=-30)
    for f, u in ((0, 0), (READ - 1, 0), (READ, 0.8), (READ + 2, 0.35), (READ + 5, 1.0), (178, 1.0), (227, 1.0)):
        film.key(f, 0.75 * u, light=shine)
        film.key(f, u, lamps=screen)

    def left(f):
        """It lies on his fingers, thumb to the front; he brings it up from the rim, reads and lets it sink."""
        up = kit.smooth((f - 108) / 26) * (1 - kit.smooth((f - 180) / 24))
        read = he.touch("L", (0.075, -0.415 - 0.01 * up, 1.185), (-0.74, -0.62, 0.24), (0.04, 0.30, 0.95), g["flat"], "palm", (0.55, 0.15, -0.8), 0.7)
        low = he.touch("L", (0.24, -0.34, 0.94), (-0.55, -0.80, 0.10), (0.10, 0.20, 0.97), g["flat"], "palm", (0.55, 0.25, -0.8), 0.7)
        return he.between(low, read, up)

    screen_at = (0.03, -0.45, 1.20)
    look = dock.steady(((0, (0.0,)), (37, (0.0,)), (43, (1.0,)), (54, (1.0,)), (60, (0.0,)), (138, (0.0,)), (144, (2.0,)), (169, (2.0,)), (175, (0.0,)), (227, (0.0,))))

    def gaze(f):
        u, eyes = look(f)[0], there(f, sight(f)[0])
        # First into the hall, later down to the screen.
        return kit.mix(eyes, there(f, (2.6, 1.7, -4.0)), u) if f < 100 else kit.mix(eyes, screen_at, u / 2)

    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (14, 0, 0)), (100, (14, 0, 0)), (140, (13, 0, 0)), (227, (14, 0, 0)))),
        "chest": kit.gliding(((0, (17, 0, 0)), (40, (16, 0, 3)), (60, (17, 0, 0)), (108, (17, 0, 0)), (140, (15, 0, 1)), (176, (17, 0, 0)), (227, (17, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 0)), (34, (2, 0, 0)), (46, (0, 0, 7)), (62, (2, 0, 0)), (130, (2, 0, 0)), (146, (7, 0, 2)), (166, (7, 0, 2)), (178, (2, 0, 0)), (227, (2, 0, 0)))),
        # A nod into the hall on "Kestrel", a shrug on the tug, then the screen.
        "head": kit.gliding(((0, (-3, 2, 0)), (18, (-1, 1, 0)), (34, (-4, 0, 0)), (45, (-8, 2, 15)), (54, (-6, 2, 13)), (64, (-3, 0, 0)), (84, (-3, 0, 0)), (100, (-4, 5, 2)), (124, (-3, 3, 0)), (134, (-3, 0, 0)),
                             (147, (9, 0, 3)), (166, (10, 0, 3)), (178, (-3, 0, 0)), (192, (-4, -2, 3)), (201, (-4, -2, -3)), (210, (-3, 0, 0)), (227, (-3, 1, 0))))},
        hands={"L": left, "R": lambda f: tags.on_the_rim(he, "R", AT(f), YAW(f)[0], -0.33)},
        grip={"L": lambda f: g["flat"], "R": lambda f: g["rim"]}, gaze=gaze, at=AT, yaw=YAW, step=1, seed=0.6)
    for f in (12, 40, 82, 128, 141, 172, 205):
        he.blink(f)
    dock.talk(he, {"a3_voss": 33})
    eye, face = film.camera(sight, lens=38), dock.to_face(he, sight)
    dock.pull(film, eye, {f: face(f) for f in range(0, FRAMES, 8)}, {0: 1.9})
