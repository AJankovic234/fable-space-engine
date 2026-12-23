"""Film frames 0 to 185: the hall gate goes up and Voss points at the wrecks behind it.

Seen from the open capsule. Line 5 starts on frame 0. On frame 107 the yard rumbles (kestrel_sfx_yard.mp3):
the yard crane sets a hull down, dust rises, the lamps shake.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import voss

FRAMES = 186
SAMPLES = 28
DOWN = 107
SOUND = [(0, "public/assets/sfx/kestrel_wake_05_voss.mp3", 0), (DOWN, "public/assets/sfx/kestrel_sfx_yard.mp3", 0)]
AT = kit.gliding(((0, (1.22, 0, -4.25)), (60, (1.20, 0, -4.26)), (120, (1.24, 0, -4.24)), (185, (1.20, 0, -4.26))))
YAW = kit.gliding(((0, (186,)), (34, (190,)), (60, (182,)), (110, (187,)), (185, (189,))))
GATE = {0: 0.75, 8: 1.1, 40: 3.9, 62: 5.55, 66: 5.75, 70: 5.70}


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
    height = kit.gliding(((0, (4.7,)), (70, (2.35,)), (100, (1.34,)), (DOWN, (1.02,)), (DOWN + 3, (1.05,)), (DOWN + 6, (1.02,)), (DOWN + 40, (1.02,))))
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

    he = voss.actor("zeigen", dict(belly=(2, 0, 0), chest=(3, 0, 0), neck=(2, 0, 0), head=(2, 0, 0)),
                    hands={"L": ((0.36, -0.44, 1.34), (0.05, -1, 0.02), (-0.5, 0, -0.85)), "R": ((-0.28, -0.12, 0.92), (0, -0.25, -1), (0.9, 0, 0))},
                    grip={"L": (0.75, 0.6, 0.06), "R": (0.35, 0.3)}, legs=True)
    down = (0.285, -0.05, 0.845, 0, -0.25, -1, -0.9, 0, 0, 0.4, 0.4, -0.6)
    raised = (0.27, -0.50, 1.40, 0.02, -1, 0.05, -0.55, 0, -0.83, 0.75, 0.2, -0.55)
    along = (0.44, -0.40, 1.36, 0.30, -1, 0.03, -0.50, 0, -0.85, 0.80, 0.2, -0.5)
    left = kit.gliding(((0, kit.mix(down, raised, 0.12)), (8, kit.mix(down, raised, 0.45)), (18, raised), (32, along), (40, kit.mix(along, down, 0.12)),
                        (56, kit.mix(along, down, 0.85)), (64, down), (185, down)))
    rest = (-0.285, -0.05, 0.845, 0, -0.25, -1, 0.9, 0, 0, -0.4, 0.4, -0.6)
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    dock.play(he, film, 0, 185, {
        "belly": kit.gliding(((0, (2, 0, 0)), (60, (1, 0, 3)), (110, (2, 0, 0)), (185, (2, 0, 0)))),
        "chest": kit.gliding(((0, (3, 0, -5)), (20, (3, 0, -9)), (50, (3, 0, 6)), (64, (3, 0, 14)), (92, (3, 0, 13)), (112, (3, 0, 0)), (185, (4, 0, 0)))),
        "neck": kit.gliding(((0, (2, 0, 10)), (24, (2, 0, 2)), (44, (2, 0, 10)), (60, (3, 0, 32)), (94, (3, 0, 30)), (108, (2, 0, 6)), (185, (3, 0, 0)))),
        "head": kit.gliding(((0, (0, 0, 14)), (24, (0, 0, 2)), (44, (0, 0, 12)), (60, (3, 3, 40)), (76, (1, 5, 42)), (94, (4, 2, 38)), (107, (0, 0, 4)), (111, (-2, 0, -2)), (150, (3, 0, 0)), (185, (4, 0, 0))))},
        hands={"L": left, "R": lambda f: rest}, grip={"L": lambda f: kit.mix((0.78, 0.62, 0.05), (0.35, 0.3, 0.32), kit.smooth((f - 40) / 18)), "R": lambda f: (0.35, 0.3)},
        gaze=lambda f: kit.mix(there(f, (-2, 1.6, -30)), there(f, sight(f)[0]), kit.smooth((f - 48) / 10) * (1 - kit.smooth((f - 94) / 8))), at=AT, yaw=YAW, seed=3.3)
    for f in (30, 58, 100, 140):
        he.blink(f)

    eye = film.camera(sight, lens=27)
    dock.pull(film, eye, {0: 4.0, 60: 4.0, 100: 4.4, 116: 14.0, 185: 16.0}, {0: 2.8, 100: 2.8, 116: 2.2, 185: 2.2})
