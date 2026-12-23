"""The camera catches up between Wraith 02 and 03, ending at the game's chase camera.

Local frame 0 is OpeningLaunch (12.4 s). Nothing outlines the ships before the
order. A moving cross section uncovers the actual hull, including its running lights.
"""
import math

import anflug_kit as flight
import schleier_kit as kit

FRAMES = 86
SAMPLES = 20
REVEAL, IGNITION = 12, 34
SOUND = [(REVEAL, "public/assets/sfx/prolog_00_banshee_online.mp3", 0)]


def lead(f):
    # PrologueSimulation.stepOpening, from rest at 620 m astern of Merian to 45 m/s.
    u = min(1.0, max(0.0, (f / 24 - 1.4) / 2.2))
    final = 45 * 2.2 / 320
    a, b, c = 6 - 3 * final, 5 * final - 8, 3 - 2 * final
    return 0, 78, 360 - 320 * u * u * (a + u * (b + c * u))


def sight(f):
    # Hold the wide composition through ignition, pass the two escorts, settle on 01.
    x, y, z, roll = DOLLY(f)
    aim = kit.smooth((f - 61) / 25)
    eye = kit.add(lead(f), (x, y, z))
    eye = kit.add(eye, kit.shake(f, ((36, 0.13), (55, 0.055))))
    target = kit.mix((0, 1.0, 1), (0.8, 4.2 - 60 * math.tan(0.063), -45.5), aim)
    return eye, kit.add(lead(f), target), roll


DOLLY = kit.gliding(((-22, (34, 26, 91, -6)), (0, (27, 24, 85, -4)),
                     (32, (16, 23, 73, 1.5)), (43, (10, 20, 68, 3)),
                     (62, (-3, 10, 33, -2)), (76, (-0.5, 5.2, 18, -0.5)),
                     (86, (0.8, 4.2, 14.5, 0))))


def field(material):
    """A rippled, thin emissive edge on the last exposed centimetres of each surface."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    surface = nodes["Material Output"].inputs["Surface"]
    hull = surface.links[0].from_socket

    def calc(op, a, b=0):
        node = nodes.new("ShaderNodeMath")
        node.operation = op
        for socket, value in zip(node.inputs, (a, b)):
            if isinstance(value, (int, float)):
                socket.default_value = value
            else:
                links.new(value, socket)
        return node.outputs[0]

    coords = nodes.new("ShaderNodeTexCoord").outputs["Object"]
    local = nodes.new("ShaderNodeSeparateXYZ")
    links.new(coords, local.inputs[0])
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.8
    noise.inputs["Detail"].default_value = 3.0
    links.new(coords, noise.inputs["Vector"])
    wave = calc("MULTIPLY", calc("SUBTRACT", noise.outputs["Fac"], 0.5), 1.15)
    front = nodes.new("ShaderNodeAttribute")
    front.attribute_type, front.attribute_name = "OBJECT", "front"
    # Blender local +Y points to the bow. At release the front moves from +8 to -8 m.
    distance = calc("ADD", calc("SUBTRACT", local.outputs["Y"], front.outputs["Fac"]), wave)
    rim = calc("POWER", calc("MAXIMUM", 0, calc("SUBTRACT", 1, calc("MULTIPLY", distance, 1.35))), 3)
    hot = nodes.new("ShaderNodeEmission")
    hot.inputs["Color"].default_value = (0.08, 0.85, 1.0, 1)
    links.new(calc("MULTIPLY", rim, 22), hot.inputs["Strength"])
    lit = nodes.new("ShaderNodeAddShader")
    links.new(hull, lit.inputs[0])
    links.new(hot.outputs[0], lit.inputs[1])
    reveal = nodes.new("ShaderNodeMixShader")
    links.new(calc("GREATER_THAN", distance, 0), reveal.inputs[0])
    links.new(nodes.new("ShaderNodeBsdfTransparent").outputs[0], reveal.inputs[1])
    links.new(lit.outputs[0], reveal.inputs[2])
    links.new(reveal.outputs[0], surface)
    material.cycles.emission_sampling = "NONE"


def formation(film):
    # Even overlapping plates must pass the background through the unrevealed part.
    film.scene.cycles.transparent_max_bounces = 96
    for slot in (0, -1, 1):
        ship = film.model(*kit.WRAITH)
        if slot == 0:
            for material in ship.data.materials:
                field(material)
        station = flight.station(slot)
        film.show(ship, REVEAL)
        for f in range(REVEAL - 1, IGNITION + 1):
            ship["front"] = 8.3 - 17.7 * (f - REVEAL) / (IGNITION - REVEAL)
            ship.keyframe_insert('["front"]', frame=f)
        for f in range(REVEAL - 1, FRAMES + 2):
            bank = math.sin(math.pi * kit.smooth((f - IGNITION) / 42))
            film.place(ship, f, kit.add(lead(f), station), (0, -1.6 * bank, slot * 7 * bank))
        for f, strength in ((12, 0.12), (31, 0.15), (34, 1.8), (42, 0.9), (86, 0.65)):
            film.key(f, strength, lamps=ship)
        for side in (-1, 1):
            def thrust(f):
                return kit.smooth((f - IGNITION + 1) / 4) * (1.45 - 0.75 * kit.smooth((f - 40) / 33))
            jet = kit.plume(film, ship, (side * 1.35, 0.05, 8.2), 0.61, 8.4,
                            (IGNITION - 1, FRAMES + 2), thrust)
            film.show(jet, IGNITION)


def ambush(film):
    # Keep the corridor above the flagship clear, as it is in the simulation.
    flight.convoy(film)
    # Tracer pairs converge from the port bow. Shield strikes do not destroy the escort.
    for n, (hit, at) in enumerate(((4, (32, 22, -219)), (18, (-186, 44, -328)),
                                    (32, (208, 7, -330)), (50, (-34, 20, -274)),
                                    (67, (-191, 44, -310)), (80, (14, 31, -225)))):
        for offset in (0, 10):
            start = (-510 + 75 * n + offset, 340 + offset, -1560)
            kit.bolt(film, start, kit.add(at, (offset, 0, 0)), hit - 40, 40,
                     color=(1.0, 0.13, 0.12), length=92, radius=0.82, power=40)
        kit.blast(film, at, 10, hit, life=15, watts=520)
    for n in range(8):
        kit.bolt(film, (190 if n % 2 else -28, 12, -335),
                 (-530 + 130 * n, 180 + 28 * n, -1580), 9 * n, 32,
                 color=(1.0, 0.63, 0.23), length=65, radius=0.56, power=35)


def build(film):
    flight.sector(film)
    formation(film)
    ambush(film)
    kit.grit(film, (0, 78, 195), (32, 13, 210), count=180, size=(0.02, 0.08))
    # Small bits of reflective debris picked up during a half-frame exposure.
    for i in range(120):
        x = film.random.choice((-1, 1)) * film.random.uniform(3.0, 37.0)
        at = (x, film.random.uniform(65, 110), film.random.uniform(60, 343))
        chip = film.ball(film.random.uniform(0.012, 0.034), (0.60, 0.76, 1.0), 1.5)
        film.place(chip, 0, at)
        for f, length in ((34, 1), (50, 40), (63, 54), (76, 28), (86, 8)):
            film.place(chip, f, size=(1, 1, length))
    cam = film.camera(sight, lens=31)
    # Match the game's 60° vertical FOV in the full 16:9 frame, before the letterbox crop.
    chase = 36 / (2 * (16 / 9) * math.tan(math.pi / 6))
    for f in range(0, FRAMES + 1):
        cam.data.lens = 31 + (chase - 31) * kit.smooth((f - 32) / 47)
        cam.data.keyframe_insert("lens", frame=f)
