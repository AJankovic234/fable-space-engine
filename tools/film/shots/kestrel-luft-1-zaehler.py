"""The louvres over the pit fall shut: nobody pays for the air of a man without a number.

"Was war das?" starts on frame 28. Voss goes to the meter, knocks on it (KNOCK) and answers on 56: "Die Lüftung. Die Station
bucht jeden Atemzug auf eine Kennung, und du hast keine. Also dreht sie dir die Luft ab." He says it on his way back to the hatch.
"""
import math

import dock_kit as dock
import schleier_kit as kit
import tag_kit as tags
import voss

FRAMES = 208
SAMPLES = 28
SHUT = 10
KNOCK = (62, 70)
SOUND = [(10, "public/assets/sfx/kestrel_sfx_klappe.mp3", -2), (28, dock.line("b1_vier"), 0), (56, dock.line("b2_voss"), 0, "hall"), (62, "public/assets/sfx/kestrel_sfx_klopfen.mp3", -8)]

AT = kit.gliding(((0, (0.40, 0, -2.30)), (14, (0.38, 0, -2.31)), (30, (0.06, 0, -2.36)), (50, (-0.395, 0, -2.32)), (78, (-0.40, 0, -2.31)), (102, (-0.10, 0, -2.18)),
                  (126, (0.18, 0, -2.00)), (150, (0.20, 0, -1.96)), (207, (0.20, 0, -1.95))))
YAW = kit.gliding(((0, (6,)), (14, (2,)), (30, (-58,)), (50, (-90,)), (80, (-88,)), (102, (-36,)), (126, (2,)), (207, (4,))))


def flow(f):
    """The louvres fall shut in a blow and shiver once."""
    if f <= SHUT:
        return 1.0
    return max(0.0, 1 - (f - SHUT) / 3) + (0.05 * math.exp(-(f - SHUT - 3) / 3) * abs(math.sin((f - SHUT) * 1.3)) if f > SHUT + 3 else 0)


def lit(f):
    return 8 if f < 57 else 7.4 if f < 62 else 7 if f < 146 else 6.4 if f < 150 else 6


def sight(f):
    breath = 0.006 * math.sin(f / 24 * math.tau / (3.4 - 0.7 * kit.smooth(f / 200)))
    eye = tuple(dock.HATCH - dock.OUT * (0.60 - 0.05 * kit.smooth(f / 60)) + dock.UP * (-0.03 + breath))
    aim = kit.gliding(((0, (-0.20, 1.98, -2.50)), (SHUT, (-0.22, 1.98, -2.50)), (24, (-0.42, 2.10, -2.55)), (50, (-0.52, 2.06, -2.55)), (84, (-0.48, 2.00, -2.55)),
                       (124, (0.02, 1.66, -2.20)), (207, (0.05, 1.62, -2.10))))(f)
    return eye, kit.add(aim, kit.shake(f, ((SHUT + 2, 0.012),))), 0.6 * math.sin(f * 0.04)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.085, 0.044, 0.018), 2.2, 40, 0.38)
    lamps = dock.hall(film, FRAMES)
    # From here this lamp would look like a ninth one on the meter.
    lamps["far left"][1].hide_render = True
    dock.nest(film)["lamps"] = 0.002
    _, meter = tags.air(film, FRAMES, flow, lit)
    claw = dock.claw(film)
    film.place(claw, 0, (3.2, 5.4, -5.8), (24, 0, 0))
    dock.motes(film, (-0.2, 1.7, -2.2), (0.8, 0.5, 0.5), 90, FRAMES)
    dock.panel(film, (-1.5, 2.3, -0.5), (0, 1.5, -1.9), 15, dock.WARM, (0.9, 0.6))
    dock.panel(film, (1.25, 2.6, -3.1), (0.05, 1.5, -2.1), 60, dock.SODIUM, (0.5, 0.5))
    dock.panel(film, (-1.65, 2.1, -3.1), (0.0, 1.5, -2.1), 34, dock.SODIUM, (0.4, 0.6))
    dock.panel(film, (0.42, 1.30, -0.92), (0.15, 1.50, -1.85), 1.6, dock.WARM, (0.35, 0.25))

    he, g = tags.voss_at_the_hatch(), voss.GRIPS
    there = lambda f, p: dock.in_his_eyes(AT(f), YAW(f)[0], p)
    way = lambda f, d: dock.in_his_eyes((0, 0, 0), YAW(f)[0], d)
    glass, front = tags.on(meter, (0.064, -0.045, 0.052)), kit.add(tags.on(meter, (0, 0, 1)), tags.on(meter, (0, 0, 0)), -1)
    # He walks twice: out to the meter and back. The arms swing along.
    step = lambda f: math.sin((f - 16) * math.tau / 26) * (kit.smooth((f - 14) / 8) * (1 - kit.smooth((f - 42) / 8)) + kit.smooth((f - 82) / 8) * (1 - kit.smooth((f - 118) / 8)))

    def right(f):
        back = max(max(0.0, 1 - abs(f - k) / 4) for k in KNOCK)
        spot = kit.add(glass, front, 0.045 * (1 - back))
        knock = he.touch("R", there(f, spot), way(f, (-front[0] - 0.25, 0.10 - 0.25 * (1 - back), -front[2] + 0.10)), way(f, (-0.25, -0.95, 0.15)), g["knock"], "knuckle")
        # The hand sinks to his side first: straight from the meter to the rim it would pass in front of his mask.
        near = he.between(he.loose("R", 0.10 * step(f)), knock, kit.smooth((f - 36) / 20) * (1 - kit.smooth((f - 73) / 24)))
        return he.between(near, tags.on_the_rim(he, "R", AT(f), YAW(f)[0], -0.12), kit.smooth((f - 100) / 30))

    left = lambda f: he.between(he.loose("L", -0.10 * step(f)), tags.on_the_rim(he, "L", AT(f), YAW(f)[0], 0.46), kit.smooth((f - 96) / 32))
    eyes = lambda f: there(f, sight(f)[0])
    look = dock.steady(((0, (1.0,)), (SHUT + 2, (1.0,)), (SHUT + 7, (0.0,)), (92, (0.0,)), (100, (1.0,)), (207, (1.0,))))
    dock.play(he, film, 0, FRAMES - 1, {
        "belly": kit.gliding(((0, (6, 0, 0)), (52, (2, 0, 0)), (80, (2, 0, 0)), (124, (13, 0, 0)), (207, (15, 0, 0)))),
        "chest": kit.gliding(((0, (9, 0, 0)), (16, (6, 0, -8)), (52, (1, 0, -14)), (74, (1, 0, -14)), (88, (2, 0, -8)), (124, (17, 0, 0)), (207, (17, 0, 0)))),
        "neck": kit.gliding(((0, (6, 0, 0)), (12, (6, 0, 0)), (20, (-10, 0, -20)), (52, (-12, 0, -10)), (80, (-10, 0, -8)), (106, (2, 0, 6)), (126, (2, 0, 0)), (207, (2, 0, 0)))),
        "head": kit.gliding(((0, (2, 0, -4)), (12, (2, 0, -4)), (19, (-14, 4, -34)), (52, (-14, 0, -12)), (62, (-9, 0, -10)), (70, (-12, 0, -10)), (84, (-10, 2, -4)), (104, (-2, -2, 12)), (124, (-5, 0, 0)),
                             (140, (-2, 3, -3)), (156, (1, 2, 0)), (168, (-5, 0, 2)), (184, (0, -3, 0)), (207, (-4, -1, 0))))},
        hands={"R": right, "L": left},
        grip={"R": lambda f: kit.mix(kit.mix(g["rest"], g["knock"], kit.smooth((f - 36) / 14) * (1 - kit.smooth((f - 74) / 16))), g["rim"], kit.smooth((f - 104) / 24)), "L": lambda f: kit.mix(g["rest"], g["rim"], kit.smooth((f - 100) / 24))},
        gaze=lambda f: kit.mix(there(f, tags.HEAD if f < 40 else tags.METER), eyes(f), look(f)[0]), at=AT, yaw=YAW, step=1, seed=0.8)
    for f in (15, 58, 96, 131, 171, 199):
        he.blink(f)
    dock.talk(he, {"b2_voss": 56})

    eye, face = film.camera(sight, lens=27), dock.to_face(he, sight)
    dock.pull(film, eye, {0: 1.9, SHUT + 2: 1.9, 26: 2.7, 80: 2.5, 106: 0.5 * (2.5 + face(124)), **{f: face(f) for f in range(124, FRAMES, 12)}}, {0: 2.4, 26: 3.2, 84: 3.2, 122: 2.4})


def finish(f, source, target):
    # The air gets thin: the picture narrows with every breath.
    tight = kit.smooth((f - 90) / 240)
    dock.through_lids(source, target, max(0.0, 0.13 * tight + 0.05 * tight * math.sin(f / 24 * math.tau / 2.4)))
