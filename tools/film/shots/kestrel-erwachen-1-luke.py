"""Film frames 0 to 149: the hatch breaks open, dock lamps, somebody steps out of the light.

Everything is seen from the pilot's seat. The lid moves with kestrel_sfx_hatch.mp3 (blow at frame 2, hiss until 24).
Frames 52 to 61 are the scan line [SCHLEIER-0]: the only cyan of the film. The pilot's eyes fall shut on 86; when they open
again on 100 the man is back with a lamp. "Ganz ruhig, bleib liegen ..." starts on 128.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 150
SAMPLES = 28
SOUND = [(0, "public/assets/sfx/kestrel_sfx_hatch.mp3", 0), (128, dock.line("a1_voss"), 0, "hall")]

# He pushes it past his shoulder, the springs do the rest.
LID = kit.gliding(((0, (0.0,)), (2, (5.0,)), (5, (6.5,)), (9, (22,)), (16, (70,)), (24, (103,)), (29, (112,)), (33, (109,)), (38, (110,))))
LET_GO = 17
SHUT = kit.gliding(((0, (0.80,)), (8, (0.55,)), (18, (0.30,)), (30, (0.22,)), (37, (1.0,)), (39, (1.0,)), (48, (0.12,)), (76, (0.16,)),
                    (87, (1.0,)), (98, (1.0,)), (106, (0.30,)), (114, (0.10,)), (118, (0.46,)), (132, (0.36,)), (149, (0.34,))))
# While the eyes are shut he fetches the lamp.
GONE, BACK = 92, 93
AT = kit.gliding(((0, (0.0, 0, -2.06)), (30, (0.0, 0, -2.01)), (46, (0.02, 0, -1.98)), (62, (0.05, 0, -1.99)), (76, (0.50, 0, -2.14)), (92, (1.25, 0, -2.36))))
NEAR = kit.gliding(((93, (0.07, 0, -1.93)), (120, (0.05, 0, -1.91)), (149, (0.05, 0, -1.90))))
YAW = kit.gliding(((0, (0,)), (60, (0,)), (76, (34,)), (92, (62,))))


def at(f):
    return AT(f) if f <= GONE else NEAR(f)


def yaw(f):
    return YAW(f) if f <= GONE else (3.0,)


def sight(f):
    """He lies half upright, breathes, and his head finds the light."""
    breath = 0.006 * math.sin(f / 24 * math.tau / 3.6)
    eye = tuple(dock.HATCH - dock.OUT * (0.84 - 0.09 * kit.smooth(f / 150)) + dock.UP * (-0.02 + breath))
    sway = kit.gliding(((0, (-0.10, -0.16)), (24, (-0.02, -0.05)), (60, (0.05, 0.03)), (86, (0.09, -0.02)), (98, (0.04, 0.0)), (118, (-0.03, 0.03)), (149, (0.0, 0.04))))(f)
    aim = dock.Vector(eye) + dock.OUT + dock.Vector((sway[0], 0, 0)) + dock.UP * (sway[1] + 0.05)
    return eye, tuple(aim), -7 + 7 * kit.smooth(f / 90) + 0.6 * math.sin(f * 0.05)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.0, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    dock.switch(film, lamps["far right"], {0: 1, 46: 1, 48: 0.25, 50: 0.9, 52: 0.15, 55: 0.8, 59: 1})
    dock.nest(film)
    # The outlet that kestrel-luft shuts. Here it still blows.
    tags.air(film, FRAMES, lambda f: 1.0, lambda f: 8)
    seam = next(o for o in film.scene.collection.objects if o.name.startswith("seam"))
    cyan = film.lamp((0.10, 0.80, 1.0), 0.05)
    film.place(cyan, 0, dock.hatch_point(0, -0.24, -0.13))
    for f, u in ((0, 0.001), (51, 0.001), (52, 0.13), (53, 0.03), (55, 0.17), (57, 0.04), (58, 0.10), (61, 0.01), (69, 0.001)):
        film.key(f, u, lamps=seam)
        film.key(f, 2.6 * u, light=cyan)

    # What comes in through the hatch and is scattered by the padding.
    inside = film.lamp(dock.WARM, 0.16)
    film.place(inside, 0, tuple(dock.HATCH - dock.OUT * 0.72 + dock.UP * 0.20))
    for f, watts in ((0, 0.25), (8, 0.25), (24, 1.5), (149, 1.6)):
        film.key(f, watts, light=inside)

    lid = dock.lid(film)
    for f in range(0, 40):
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
    way = kit.gliding(((0, (0.55, 4.55, -5.8)), (60, (0.70, 4.75, -5.8)), (149, (2.6, 5.35, -5.8))))
    for f in range(0, FRAMES + 1, 3):
        film.place(claw, f, way(f), (14 + 5 * math.sin(f * 0.035), 1.6 * math.sin(f * 0.13), 2.2 * math.sin(f * 0.11)))
    dock.motes(film, dock.hatch_point(0, 0.05, 0.9), (0.9, 0.5, 0.8), 130, FRAMES)
    # What the padding sends back to him, and an edge of light on hair and shoulders.
    dock.panel(film, (-1.5, 2.3, -0.7), (0, 1.45, -1.8), 12, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.0), (0.05, 1.5, -1.9), 50, dock.SODIUM, (0.5, 0.5))

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(at(f), yaw(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), yaw(f)[0], d)

    def right(f):
        """Pushes the lid up with the open hand until it goes by itself, then rests on the rim."""
        lift = he.touch("R", there(f, dock.on_lid(LID(min(f, LET_GO))[0], -0.24, 0.585, 0.02)), way(f, (0.05, 0.55, 0.80)), way(f, (0.10, 0.80, -0.55)), g["flat"], "palm", (-0.5, 0.2, -0.8), 0.35)
        rim = he.between(lift, tags.on_the_rim(he, "R", at(f), yaw(f)[0], -0.30), kit.smooth((f - LET_GO) / 20))
        return he.between(rim, he.loose("R"), kit.smooth((f - 58) / 16))

    left = lambda f: he.between(tags.on_the_rim(he, "L", at(f), yaw(f)[0], 0.33), he.loose("L"), kit.smooth((f - 60) / 16))
    dock.play(he, film, 0, GONE, {
        "belly": kit.gliding(((0, (12, 0, 0)), (24, (10, 0, 0)), (46, (13, 0, 0)), (58, (13, 0, 0)), (78, (3, 0, 0)), (92, (2, 0, 0)))),
        "chest": kit.gliding(((0, (13, 0, 0)), (24, (9, 0, -3)), (46, (16, 0, 0)), (58, (15, 0, 0)), (78, (4, 0, 4)), (92, (3, 0, 4)))),
        "neck": kit.gliding(((0, (4, 0, 0)), (28, (2, 0, 0)), (46, (4, 2, 0)), (56, (3, 0, 6)), (72, (2, 0, 12)), (92, (2, 0, 6)))),
        "head": kit.gliding(((0, (2, 0, 0)), (24, (-4, 0, 0)), (42, (-2, 3, 0)), (52, (-3, -2, 0)), (62, (0, 0, 22)), (74, (2, 0, 16)), (92, (0, 0, 4))))},
        hands={"R": right, "L": left}, grip={"R": lambda f: kit.mix(g["flat"], g["rim"], kit.smooth((f - LET_GO - 6) / 14)), "L": lambda f: g["rim"]},
        gaze=lambda f: there(f, tuple(dock.HATCH - dock.OUT * 0.8)) if f < 56 else there(f, (2.4, 1.2, -1.6)), at=at, yaw=yaw, step=1)
    before = he.faces
    torch, bulb = dock.torch(film, he, "R", over=True)
    for piece in he.root.children_recursive:
        if piece.name.startswith(("lantern", "bulb", "shape", "torch")) and piece.parent == he.root and piece not in he.parts:
            film.show(piece, BACK)
    for f, u in ((0, 0), (111, 0), (112, 0.7), (113, 0.2), (114, 1.0), (149, 1.0)):
        film.key(f, 26 * u, light=torch)
        film.key(f, u, lamps=bulb)
    dock.play(he, film, BACK, FRAMES - 1, {
        "belly": lambda f: (13, 0, 0), "chest": lambda f: (16, 0, 0), "neck": lambda f: (2, 0, 0),
        "head": kit.gliding(((93, (-3, 0, 0)), (112, (-3, 2, 0)), (126, (-4, 3, 2)), (149, (-4, -3, 1))))},
        hands={"R": lambda f: tags.lamp_beside(he, at(f), yaw(f)[0], sight(f)[0], f), "L": lambda f: tags.on_the_rim(he, "L", at(f), yaw(f)[0], 0.38)},
        grip={"R": lambda f: g["lamp"], "L": lambda f: g["rim"]}, gaze=lambda f: there(f, sight(f)[0]), at=at, yaw=yaw, step=1, seed=1.3)
    he.faces = {**before, **he.faces}
    for f in (26, 50, 104, 131):
        he.blink(f)
    dock.talk(he, {"a1_voss": 128})

    eye, face = film.camera(sight, lens=22), dock.to_face(he, sight)
    dock.pull(film, eye, {0: 0.30, 12: 0.55, 30: face(30), 58: face(58), 74: 3.4, 90: 3.4, 98: face(98), 149: face(149)}, {0: 0.8, 60: 1.0, 149: 1.0})


def finish(f, source, target):
    dock.through_lids(source, target, SHUT(f)[0])
