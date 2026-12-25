"""Film frames 0 to 185: the hall gate goes up and Voss points at the wrecks behind it.

Seen from the open capsule. "Siehst du die Rümpfe da hinten? ..." starts on frame 0, "Und wenn ich damit abhaue?" on 150.
On frame 124 the yard rumbles (kestrel_sfx_yard.mp3): the yard crane sets a hull down, dust rises, the lamps shake.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 186
SAMPLES = 28
DOWN = 124
SOUND = [(0, dock.line("d1_voss"), 0, "hall"), (DOWN, "public/assets/sfx/kestrel_sfx_yard.mp3", 0), (150, dock.line("d2_vier"), 0)]
AT = kit.gliding(((0, (1.22, 0, -4.25)), (60, (1.20, 0, -4.26)), (120, (1.24, 0, -4.24)), (185, (1.20, 0, -4.22))))
YAW = kit.gliding(((0, (194,)), (34, (190,)), (62, (184,)), (112, (186,)), (166, (188,)), (185, (212,))))
GATE = {0: 1.7, 8: 2.4, 34: 4.7, 50: 5.60, 54: 5.75, 58: 5.70}


def sight(f):
    """The pilot sits up: out of the hatch, high enough to see over its edge."""
    breath = 0.006 * math.sin(f / 24 * math.tau / 3.9)
    rise = kit.smooth(f / 110)
    eye = (0.02 + 0.06 * rise, 1.44 + 0.20 * rise + breath, -1.42 - 0.12 * rise)
    jolt = kit.shake(f, ((DOWN + 1, 0.010),))
    aim = kit.gliding(((0, (0.02, 1.52, -8.0)), (50, (-0.06, 1.86, -8.0)), (100, (-0.10, 2.02, -8.0)), (185, (-0.12, 1.98, -8.0))))(f)
    return kit.add(eye, jolt), aim, 0.5 * math.sin(f * 0.035)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.105, 0.072, 0.044), 9.0, 110, 0.62)
    lamps = dock.hall(film, FRAMES, gate_open=GATE)
    masts = dock.yard(film)
    for n, name in enumerate(("over", "far left", "far right")):
        dock.switch(film, lamps[name], {0: 1, DOWN + 2: 1, DOWN + 4 + n: 0.35, DOWN + 7 + n: 1.05, DOWN + 11: 0.75, DOWN + 15: 1})
    # The yard's light falls through the gate onto the wet floor.
    dock.panel(film, (-1.0, 7.5, -21.0), (0, 0.5, -9.0), 2400, dock.WARM, (7.0, 3.5))
    dock.shaft(film, (-1.4, 8.2, -19.5), (0.4, 0.0, -9.5), 13.0, 2.6, 4.6, dock.WARM, 0.10)
    dock.motes(film, (0.2, 1.5, -2.6), (1.3, 0.6, 1.2), 60, FRAMES, size=(0.0005, 0.0012))
    dock.panel(film, (3.6, 2.6, -1.8), (1.3, 1.3, -3.6), 16, dock.WARM, (0.7, 0.7))

    # The hull on the hook, and the dust it raises.
    hull = dock.wreck(film, dock.SHIPS["sparrow"], (0, 0, 0), (0, 0, 0), 2.4, dock.torn((0.75, 0, 0.5, 1.15), 0.3, 11))
    ropes = dock.Pile()
    for x, z in ((-0.7, -0.9), (0.7, -0.9), (-0.7, 0.7), (0.7, 0.7)):
        ropes.pipe([(x, 0.25, z), (0, 2.1, 0)], 0.014, 6)
    ropes.pipe([(0, 2.1, 0), (0, 9.0, 0)], 0.028, 8).box((0, 2.25, 0), (0.14, 0.22, 0.14))
    film.attach(ropes.build(film, dock.steel((0.055, 0.050, 0.045), 0.35, 0.6, 0.6)), hull)
    height = kit.gliding(((0, (4.7,)), (74, (2.55,)), (112, (1.36,)), (DOWN, (1.02,)), (DOWN + 3, (1.05,)), (DOWN + 6, (1.02,)), (DOWN + 40, (1.02,))))
    for f in range(0, FRAMES + 1):
        loose = 1 if f < DOWN else math.exp(-(f - DOWN) / 5)
        film.place(hull, f, (-1.7 + 0.10 * loose * math.sin(f * 0.07), height(f)[0], -30.5),
                   (24 + 5 * loose * math.sin(f * 0.045), 2.2 * loose * math.sin(f * 0.09), 3 + 3.0 * loose * math.sin(f * 0.075 + 1)))
    blocks = dock.Pile()
    for x, z in ((-3.0, -29.4), (-0.6, -28.8), (-2.8, -32.0), (-0.3, -31.6)):
        blocks.box((x, 0.10, z), (0.55, 0.10, 0.22), (24, 0, 0))
    blocks.build(film, dock.steel((0.20, 0.13, 0.06), 0.6, 0.3), 0.02)
    for n, (x, z) in enumerate(((-3.6, -29.0), (0.6, -28.6), (-1.6, -27.6))):
        dust = film.smoke((0.62, 0.47, 0.33), 0, seed=40 + 3 * n)
        film.place(dust, DOWN, (x, 0.15, z), ((0, 1, 0), 50 * n), (0.8, 0.25, 0.7))
        film.place(dust, DOWN + 18, (x * 1.25 - 0.3, 0.55, z + 0.5), ((0, 1, 0), 50 * n + 10), (2.6, 0.8, 1.9))
        film.place(dust, FRAMES + 20, (x * 1.5 - 0.6, 1.1, z + 1.0), ((0, 1, 0), 50 * n + 25), (4.0, 1.5, 3.0))
        for f, d in ((DOWN - 1, 0), (DOWN + 3, 5.0), (DOWN + 18, 2.4), (FRAMES + 20, 0.5)):
            film.key(f, d, density=dust)
        film.show(dust, DOWN, FRAMES)
    dock.welding(film, (6.6, 2.1, -37.2), (0, FRAMES - 1), watts=900, towards=(-0.5, 0.2, 0.9), seed=3, rate=2.0)

    he, g = voss.actor("zeigen", dict(belly=(2, 0, 0), chest=(3, 0, 0), neck=(2, 0, 0), head=(2, 0, 0)),
                       hands={"L": ((0.34, -0.44, 1.42), (0.35, -0.93, 0.05), (-0.60, -0.25, -0.75)), "R": ((-0.262, -0.045, 0.862), (-0.02, -0.18, -1.0), (1.0, -0.25, 0.0))},
                       grip={"L": voss.GRIPS["point"], "R": voss.GRIPS["rest"]}, legs=True), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)

    def left(f):
        """The arm goes with the look: out to the wrecks on the left, along the row, down again when he turns to the pilot."""
        away = kit.gliding(((0, (24,)), (24, (25,)), (40, (20,)), (58, (3,)), (80, (0,))))(f)[0]
        high = kit.gliding(((0, (0.03,)), (30, (0.05,)), (58, (0.0,))))(f)[0]
        a = math.radians(away)
        ahead = (math.sin(a), -math.cos(a), high)
        tip = kit.add((0.17, -0.02, 1.445), ahead, 0.665)
        show = he.touch("L", tip, ahead, (-0.72, -0.30, -0.62), g["point"], "index tip", (0.6, 0.1, -0.75), 0.9)
        return he.between(he.between(he.loose("L"), show, 0.72 + 0.28 * kit.smooth((f + 6) / 14)), he.loose("L"), kit.smooth((f - 57) / 22))

    back = lambda f: kit.smooth((f - 60) / 14) * (1 - kit.smooth((f - 116) / 9)) + kit.smooth((f - 170) / 14)
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (2, 0, 2)), (60, (1, 0, 3)), (120, (2, 0, 0)), (166, (2, 0, 0)), (185, (2, 0, 5)))),
        "chest": kit.gliding(((0, (3, 0, 3)), (30, (3, 0, 0)), (60, (3, 0, 9)), (78, (3, 0, 14)), (108, (3, 0, 13)), (126, (3, 0, 0)), (166, (4, 0, 0)), (185, (3, 0, 12)))),
        "neck": kit.gliding(((0, (2, 0, 8)), (24, (2, 0, 6)), (50, (2, 0, 4)), (72, (3, 0, 32)), (110, (3, 0, 30)), (124, (2, 0, 6)), (166, (3, 0, 0)), (185, (2, 0, 30)))),
        "head": kit.gliding(((0, (0, 0, 10)), (24, (0, 0, 8)), (50, (0, 0, 6)), (72, (3, 3, 40)), (88, (1, 5, 42)), (108, (4, 2, 38)), (122, (0, 0, 4)), (128, (-2, 0, -2)), (152, (2, 0, 0)), (166, (3, 0, 2)), (185, (2, 0, 36))))},
        hands={"L": left, "R": lambda f: he.loose("R")}, grip={"L": lambda f: kit.mix(g["point"], g["rest"], kit.smooth((f - 56) / 16)), "R": lambda f: g["rest"]},
        gaze=lambda f: kit.mix(there(f, (-2, 1.6, -30)), there(f, sight(f)[0]), back(f)), at=AT, yaw=YAW, step=1, seed=3.3)
    for f in (30, 66, 118, 144, 172):
        he.blink(f)
    dock.talk(he, {"d1_voss": 0})

    eye = film.camera(sight, lens=27)
    dock.pull(film, eye, {0: 4.0, 60: 3.4, 112: 3.4, 130: 14.0, 158: 15.0, 172: 3.4, 185: 3.3}, {0: 2.8, 112: 2.8, 130: 2.2, 158: 2.2, 172: 2.8})
