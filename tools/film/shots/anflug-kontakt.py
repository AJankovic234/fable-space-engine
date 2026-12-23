"""Frames 101–167. A Spectre on the edge of the sector slips away at the burst ping."""
import anflug_kit as flight
import schleier_kit as kit

FRAMES = 67
SAMPLES = 14
PING = 31
SOUND = [(PING, "public/assets/sfx/prolog_sfx_burst_ping.mp3", -5)]


def build(film):
    flight.sector(film)
    spectre = film.model("Ships/Models/StealthFleetMeshes.js", "spectre")
    film.scene.cycles.transparent_max_bounces = 96
    film.show(spectre, 0, 50)
    film.place(spectre, 0, (-20, 0, 18))
    film.place(spectre, 67, (30, 0, -43))
    for frame, lamps in ((0, 0.06), (29, 0.09), (31, 0.8), (34, 0.07), (38, 0)):
        film.key(frame, lamps, lamps=spectre)
    # One shared dissolve across all plates. Keep it dark enough that the contact is easy to miss.
    for material in spectre.data.materials:
        nodes, links = material.node_tree.nodes, material.node_tree.links
        out = nodes["Material Output"].inputs["Surface"]
        blend = nodes.new("ShaderNodeMixShader")
        links.new(nodes.new("ShaderNodeBsdfTransparent").outputs[0], blend.inputs[1])
        links.new(out.links[0].from_socket, blend.inputs[2])
        links.new(blend.outputs[0], out)
        for frame, opacity in ((0, 0.36), (20, 0.34), (31, 0.21), (48, 0)):
            blend.inputs[0].default_value = opacity
            blend.inputs[0].keyframe_insert("default_value", frame=frame)
    # The long lens loses the contact between two outcrops.
    kit.rock(film, (-500, 48, 186), 49, spin=2)
    kit.rock(film, (281, -117, -325), 68, spin=1)
    kit.rock(film, (450, 112, 78), 86, spin=2)
    film.camera(lambda f: ((-914 + f * 0.75, 161, 538 - f * 0.65),
                           (0, -6, -45 * kit.smooth(f / 60)), 3.2), lens=65)
