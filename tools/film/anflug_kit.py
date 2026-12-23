"""The FTA formation seen from both sides of the ambush, in game coordinates."""
import schleier_kit as kit


def sector(film):
    film.sky((0.0007, 0.001, 0.004), (0.029, 0.031, 0.062), stars=2.2, ambient=0.054)
    film.sun((-0.45, 0.58, -0.68), 4.1, (0.75, 0.84, 1.0), angle=2.2)
    film.sun((0.83, 0.2, 0.5), 2.5, (1.0, 0.53, 0.32), angle=4.5)
    film.haze((0.026, 0.034, 0.058), 95, 1900, 0.48)


def convoy(film):
    for model, at, yaw in (("osmium", (0, 0, -260), 0), ("wolfram", (210, -18, -330), 5.73),
                           ("iridium", (300, 22, -60), 3.44), ("rhodium", (-190, 40, -330), 0),
                           ("niob", (0, 170, -10), 0)):
        hull = film.model("Ships/Models/FtaMeshes.js", model)
        film.place(hull, 0, at, (yaw, 0, 0))
        film.key(0, 0.5, lamps=hull)
    for x in (-130, 130):
        film.place(film.model("Ships/Models/FtaMeshes.js", "beryllium"), 0, (x, 112, -180))


def station(slot):
    return 22 * slot, 2.5 * slot, 15 + 5 * slot if slot else 0


def shadow(film, slot):
    """Refract only the first ray, so hidden interior plates never darken the sky."""
    import bpy
    ship = film.model(*kit.WRAITH)
    if slot:
        return ship
    mat = bpy.data.materials.new("Tarnfeld")
    mat.cycles.emission_sampling = "NONE"
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    ray = nodes.new("ShaderNodeLightPath")
    transparent = nodes.new("ShaderNodeBsdfTransparent")
    lens = nodes.new("ShaderNodeBsdfRefraction")
    lens.inputs["Roughness"].default_value = 0.0
    lens.inputs["IOR"].default_value = 1.012
    lens.inputs["Color"].default_value = (1, 1, 1, 1)
    # Stray light scatters in patches where the field moves through the dust.
    scatter = nodes.new("ShaderNodeTexNoise")
    scatter.noise_dimensions = "4D"
    scatter.inputs["Scale"].default_value = 0.48
    scatter.inputs["Detail"].default_value = 4
    links.new(nodes.new("ShaderNodeTexCoord").outputs["Object"], scatter.inputs["Vector"])
    for f in range(-1, film.scene.frame_end + 2):
        scatter.inputs["W"].default_value = 0.078 * f
        scatter.inputs["W"].keyframe_insert("default_value", frame=f)
    ridge = nodes.new("ShaderNodeMapRange")
    ridge.inputs["From Min"].default_value = 0.57
    ridge.inputs["From Max"].default_value = 0.75
    links.new(scatter.outputs["Fac"], ridge.inputs[0])
    fresnel = nodes.new("ShaderNodeFresnel")
    fresnel.inputs["IOR"].default_value = 1.18
    edge = nodes.new("ShaderNodeMath")
    edge.operation = "MULTIPLY"
    links.new(ridge.outputs[0], edge.inputs[0])
    links.new(fresnel.outputs[0], edge.inputs[1])
    flash = nodes.new("ShaderNodeEmission")
    flash.inputs["Color"].default_value = (0.21, 0.68, 0.98, 1)
    gain = nodes.new("ShaderNodeMath")
    gain.operation = "MULTIPLY"
    links.new(edge.outputs[0], gain.inputs[0])
    bend = nodes.new("ShaderNodeMixShader")
    links.new(transparent.outputs[0], bend.inputs[1])
    links.new(lens.outputs[0], bend.inputs[2])
    for f, value in ((0, 0.65), (12, 1.6), (34, 2.4), (59, 2.1), (76, 0.5), (92, 0)):
        gain.inputs[1].default_value = 0.55 * value
        gain.inputs[1].keyframe_insert("default_value", frame=f)
        bend.inputs[0].default_value = 0.04 * value
        bend.inputs[0].keyframe_insert("default_value", frame=f)
    links.new(gain.outputs[0], flash.inputs["Strength"])
    field = nodes.new("ShaderNodeAddShader")
    links.new(bend.outputs[0], field.inputs[0])
    links.new(flash.outputs[0], field.inputs[1])
    choose = nodes.new("ShaderNodeMixShader")
    links.new(ray.outputs["Is Camera Ray"], choose.inputs[0])
    links.new(transparent.outputs[0], choose.inputs[1])
    links.new(field.outputs[0], choose.inputs[2])
    links.new(choose.outputs[0], nodes["Material Output"].inputs["Surface"])
    ship.data.materials.clear()
    ship.data.materials.append(mat)
    film.scene.cycles.transparent_max_bounces = 96
    return ship
