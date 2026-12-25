"""The air comes back: louvres open, ribbons fly, one lamp after the other.

"Na also. Jetzt atme erst mal durch." starts on frame 26. The pilot does.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 112
SAMPLES = 28
OPEN = 9
SOUND = [(7, "public/assets/sfx/kestrel_sfx_luft.mp3", -3), (26, dock.line("c8_voss"), 0, "hall")]

AT = kit.gliding(((0, (0.20, 0, -1.98)), (60, (0.21, 0, -1.97)), (111, (0.20, 0, -1.96))))
YAW = kit.gliding(((0, (2,)), (111, (3,))))


def flow(f):
    """They stick, then they give way."""
    if f < OPEN:
        return 0.0
    return min(1.0, 0.16 * kit.smooth((f - OPEN) / 2) + 0.84 * kit.smooth((f - OPEN - 5) / 5)) - 0.06 * math.exp(-max(0, f - OPEN - 10) / 5) * math.sin(max(0, f - OPEN - 10) * 0.9)


def lit(f):
    return 1.0 if f < OPEN + 4 else min(8.0, 1 + math.floor((f - OPEN - 4) / 5.0 + 1))


def sight(f):
    # He takes a breath when he is told to, the first deep one.
    deep = 0.024 * kit.smooth((f - 62) / 20) * (1 - kit.smooth((f - 90) / 26))
    breath = 0.004 * math.sin(f / 24 * math.tau / 2.4) + deep
    eye = tuple(dock.HATCH - dock.OUT * 0.57 + dock.UP * (-0.02 + breath))
    aim = kit.gliding(((0, (-0.36, 2.02, -2.50)), (18, (-0.36, 2.03, -2.50)), (44, (-0.08, 1.82, -2.35)), (111, (-0.02, 1.80, -2.32))))(f)
    return eye, kit.add(aim, kit.shake(f, ((OPEN, 0.006), (OPEN + 7, 0.010)))), 0.5 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    for name in ("far left", "far right"):
        lamps[name][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    tags.air(film, FRAMES, flow, lit)
    claw = dock.claw(film)
    film.place(claw, 0, (3.2, 5.4, -5.8), (24, 0, 0))
    # The dust shows the draught as well.
    dock.motes(film, (-0.3, 1.8, -2.1), (0.8, 0.5, 0.5), 110, FRAMES, drift=(0.22, 0.16, 0.20))
    dock.panel(film, (-1.5, 2.3, -0.5), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.1), (0.05, 1.5, -2.1), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-1.65, 2.1, -3.1), (0.0, 1.5, -2.1), 34, dock.SODIUM, (0.4, 0.6))
    dock.panel(film, (0.42, 1.30, -0.92), (0.15, 1.50, -1.85), 1.6, dock.WARM, (0.35, 0.25))

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    look = dock.steady(((0, (0.0,)), (22, (0.0,)), (29, (1.0,)), (72, (1.0,)), (77, (0.0,)), (86, (0.0,)), (92, (1.0,)), (111, (1.0,))))
    away = lambda f: tags.HEAD if f < 60 else tags.METER
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (13, 0, 0)), (111, (14, 0, 0)))),
        "chest": kit.gliding(((0, (15, 0, -4)), (34, (17, 0, 0)), (111, (17, 0, 0)))),
        "neck": kit.gliding(((0, (-6, 0, -16)), (20, (-6, 0, -16)), (36, (2, 0, 0)), (70, (2, 0, 0)), (82, (1, 0, -5)), (96, (2, 0, 0)), (111, (3, 0, 0)))),
        "head": kit.gliding(((0, (-13, 3, -28)), (20, (-13, 3, -28)), (35, (-4, 0, 0)), (48, (-3, 2, 0)), (56, (1, 1, 0)), (68, (-4, 0, 0)), (80, (-5, 0, -9)), (94, (-4, 0, 0)), (111, (-3, -1, 0))))},
        hands={side: lambda f, side=side, x=x: tags.on_the_rim(he, side, AT(f), YAW(f)[0], x) for side, x in (("R", -0.10), ("L", 0.46))},
        grip={side: lambda f: g["rim"] for side in "RL"},
        gaze=lambda f: kit.mix(there(f, away(f)), there(f, sight(f)[0]), look(f)[0]), at=AT, yaw=YAW, step=1, seed=4.2)
    for f in (27, 74, 103):
        he.blink(f)
    dock.talk(he, {"c8_voss": 26})
    eye, face = film.camera(sight, lens=27), dock.to_face(he, sight)
    dock.pull(film, eye, {0: 2.6, 26: 2.6, **{f: face(f) for f in range(42, FRAMES, 12)}}, {0: 3.0, 46: 2.2})


def finish(f, source, target):
    # The narrow picture opens again with the air.
    dock.through_lids(source, target, 0.18 * (1 - kit.smooth((f - 16) / 34)))
