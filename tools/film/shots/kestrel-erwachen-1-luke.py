"""Film frames 0 to 167: the hatch breaks open, dock lamps, somebody steps out of the light.

Everything is seen from the pilot's seat. The lid moves with kestrel_sfx_hatch.mp3 (blow at frame 2,
hiss until 24). Frames 63 to 72 are the scan line [SCHLEIER-0]: the only cyan of the film.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 168
SAMPLES = 28
SOUND = [(0, "public/assets/sfx/kestrel_sfx_hatch.mp3", 0)]

LID = kit.gliding(((0, (0.0,)), (2, (5.0,)), (5, (6.5,)), (9, (22,)), (16, (74,)), (23, (106,)), (27, (112,)), (31, (109,)), (36, (110,))))
STAND = (0.0, 0, -2.14)
SHUT = kit.gliding(((0, (0.80,)), (8, (0.55,)), (18, (0.30,)), (30, (0.22,)), (37, (1.0,)), (39, (1.0,)), (48, (0.12,)), (86, (0.10,)),
                    (92, (1.0,)), (94, (0.95,)), (102, (0.05,)), (130, (0.0,)), (167, (0.0,))))


def sight(f):
    """He lies half upright, breathes, and his head finds the light."""
    breath = 0.006 * math.sin(f / 24 * math.tau / 3.6)
    eye = tuple(dock.HATCH - dock.OUT * (0.84 - 0.09 * kit.smooth(f / 150)) + dock.UP * (-0.02 + breath))
    sway = kit.gliding(((0, (-0.10, -0.16)), (24, (-0.02, -0.05)), (60, (0.05, 0.03)), (100, (0.10, 0.06)), (135, (0.03, 0.02)), (167, (0.0, 0.0))))(f)
    aim = dock.Vector(eye) + dock.OUT + dock.Vector((sway[0], 0, 0)) + dock.UP * (sway[1] + 0.05)
    return eye, tuple(aim), -7 + 7 * kit.smooth(f / 90) + 0.6 * math.sin(f * 0.05)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.0, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    dock.switch(film, lamps["far right"], {0: 1, 57: 1, 59: 0.25, 61: 0.9, 63: 0.15, 66: 0.8, 70: 1, 118: 1, 120: 0.4, 122: 1})
    dock.nest(film)
    # The outlet that kestrel-luft shuts. Here it still blows.
    tags.air(film, FRAMES, lambda f: 1.0, lambda f: 8)
    seam = next(o for o in film.scene.collection.objects if o.name.startswith("seam"))
    cyan = film.lamp((0.10, 0.80, 1.0), 0.05)
    film.place(cyan, 0, dock.hatch_point(0, -0.24, -0.13))
    for f, u in ((0, 0.001), (62, 0.001), (63, 0.13), (64, 0.03), (66, 0.17), (68, 0.04), (69, 0.10), (72, 0.01), (80, 0.001)):
        film.key(f, u, lamps=seam)
        film.key(f, 2.6 * u, light=cyan)

    # What comes in through the hatch and is scattered by the padding.
    inside = film.lamp(dock.WARM, 0.16)
    film.place(inside, 0, tuple(dock.HATCH - dock.OUT * 0.72 + dock.UP * 0.20))
    for f, watts in ((0, 0.25), (8, 0.25), (24, 1.5), (167, 1.6)):
        film.key(f, watts, light=inside)

    lid = dock.lid(film)
    for f in range(0, 38):
        dock.raise_lid(film, lid, f, LID(f)[0])
    # Pressure escapes at the edge, warm in the lamps.
    for n, x in enumerate((-0.42, -0.10, 0.30)):
        gas = film.smoke((0.90, 0.84, 0.76), 0, seed=3 + n)
        film.place(gas, 2, dock.hatch_point(x, -0.30, 0.10), size=(0.06, 0.05, 0.08))
        film.place(gas, 14, dock.hatch_point(x * 1.3, -0.24, 0.42), size=(0.26, 0.20, 0.30))
        film.place(gas, 46, dock.hatch_point(x * 1.8 + 0.1, 0.10, 0.85), size=(0.50, 0.42, 0.50))
        for f, d in ((1, 0), (3, 9), (14, 3.2), (30, 0.9), (46, 0)):
            film.key(f, d, density=gas)
        film.show(gas, 2, 45)
    claw = dock.claw(film)
    way = kit.gliding(((0, (0.55, 4.55, -5.8)), (60, (0.70, 4.75, -5.8)), (167, (2.6, 5.35, -5.8))))
    for f in range(0, FRAMES + 1, 3):
        film.place(claw, f, way(f), (14 + 5 * math.sin(f * 0.035), 1.6 * math.sin(f * 0.13), 2.2 * math.sin(f * 0.11)))
    dock.motes(film, dock.hatch_point(0, 0.05, 0.9), (0.9, 0.5, 0.8), 130, FRAMES)

    # Voss pushes the lid open, looks in, and goes to fetch his lamp.
    up = dict(belly=(8, 0, 0), chest=(10, 0, 0), neck=(6, 0, 0), head=(6, 0, 0))
    he = voss.actor("luke", up, hands={"R": ((-0.24, -0.42, 1.45), (0.05, -0.6, 0.8), (0, -0.8, -0.6)), "L": ((0.30, -0.46, 0.98), (-0.2, -0.95, -0.2), (0, 0.2, -1))},
                    grip={"R": (0.35, 0.3), "L": (0.45, 0.4)})
    at = kit.gliding(((0, STAND), (30, (0.0, 0, -2.10)), (46, (0.04, 0, -2.08)), (70, (0.42, -0.02, -2.16)), (88, (1.15, 0.0, -2.30)), (112, (2.6, -0.02, -2.6))))
    yaw = kit.gliding(((0, (0,)), (46, (0,)), (68, (28,)), (100, (62,))))
    loose = {"R": (-0.285, -0.05, 0.845, 0, -0.25, -1, 0.9, 0, 0, -0.4, 0.4, -0.6), "L": (0.285, -0.05, 0.845, 0, -0.25, -1, -0.9, 0, 0, 0.4, 0.4, -0.6)}

    def right(f):
        """One hand lifts the lid until it stands by itself."""
        edge = dock.in_his_eyes(at(f), yaw(f)[0], dock.on_lid(LID(min(f, 36))[0], -0.22, 0.60, 0.12))
        return kit.mix((*edge, 0.1, -0.5, 0.86, 0, -0.86, -0.5, -0.5, 0.3, -0.6), loose["R"], kit.smooth((f - 29) / 20))

    def left(f):
        """The other one holds on to the frame."""
        rim = dock.in_his_eyes(at(f), yaw(f)[0], dock.hatch_point(0.33, -0.36, 0.13))
        return kit.mix((*rim, -0.25, -0.90, 0.05, 0, 0.25, -1, 0.6, 0.3, -0.5), loose["L"], kit.smooth((f - 44) / 20))

    dock.play(he, film, 0, 114, {
        "belly": kit.gliding(((0, (10, 0, 0)), (24, (8, 0, 0)), (44, (11, 0, 0)), (66, (2, 0, 0)))),
        "chest": kit.gliding(((0, (10, 0, 0)), (24, (6, 0, -4)), (44, (12, 0, 0)), (66, (3, 0, 0)))),
        "neck": kit.gliding(((0, (4, 0, 0)), (44, (8, 2, 0)), (62, (3, 0, 0)))),
        "head": kit.gliding(((0, (4, 0, 0)), (24, (2, 0, 0)), (42, (9, 3, 0)), (58, (2, 0, 12))))},
        hands={"R": right, "L": left}, grip={"R": lambda f: (0.4, 0.4), "L": lambda f: (0.4, 0.4)},
        gaze=lambda f: dock.in_his_eyes(at(f), yaw(f)[0], tuple(dock.HATCH - dock.OUT * 0.8)), at=at, yaw=yaw)

    eye = film.camera(sight, lens=22)
    dock.pull(film, eye, {0: 0.30, 12: 0.55, 34: 1.3, 60: 2.2, 96: 5.5, 167: 7.0}, {0: 0.8, 60: 1.0, 110: 1.6, 167: 1.4})


def finish(f, source, target):
    dock.through_lids(source, target, SHUT(f)[0])
