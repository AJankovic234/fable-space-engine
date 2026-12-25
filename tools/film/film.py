"""Film shots with the game's own models: Blender renders, ffmpeg cuts and mixes.

    py tools/film/film.py <shot> --bild 60          one frame at full quality
    py tools/film/film.py <shot> --entwurf          whole shot, half size, few samples
    py tools/film/film.py <shot>                    whole shot, final quality
    py tools/film/film.py <shot> --nur-schnitt      frames are done, only encode and mix again

A shot is a file in tools/film/shots/ with FRAMES, SOUND and build(film). A film of several shots has
PARTS instead of build. finish(frame, source, target) may work on rendered frames, LOOK is an ffmpeg
filter for the whole film. Needs `npm run build` once, because the models are read from build/. Everything lands in .tmp/film/<shot>/:
    bilder/          rendered frames; an interrupted run continues where it stopped
    <shot>.mp4       silent, as the game wants it (docs/story/STORY_MEDIA_REGELN.md)
    <shot>-ton.mp4   the same picture with the sounds of the shot, for judging only
    bogen.jpg        contact sheet

Nothing is copied to public/. That step stays a decision.
"""
import argparse
import importlib.util
import json
import math
import os
import random
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))
SHOTS = Path(__file__).resolve().parent / "shots"
FPS = 24
# The prologue films use a 1920 x 864 aperture inside 1080p.
WIDTH, HEIGHT, FULL_HEIGHT = 1920, 864, 1080

try:
    import bpy
    from mathutils import Euler, Matrix, Quaternion, Vector
except ImportError:
    bpy = None


def load_shot(name):
    path = SHOTS / f"{name}.py"
    if not path.is_file():
        sys.exit(f"film: Einstellung {name} fehlt. Vorhanden: "
                 + ", ".join(sorted(p.stem for p in SHOTS.glob("*.py"))))
    spec = importlib.util.spec_from_file_location("shot", path)
    shot = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(shot)
    return shot


# ---------------------------------------------------------------- inside Blender

EXTRACT = """
import { pathToFileURL } from 'node:url';
const [root, file, name, ...args] = process.argv.slice(1);
const module = await import(pathToFileURL(root + '/build/' + file).href);
const mesh = module[name](...args.map(Number));
console.log(JSON.stringify([Array.from(mesh.Vertices), Array.from(mesh.Indices)]));
"""


def axes(x, y, z):
    """Game Y is up and the bow points to -Z. In Blender the bow points to +Y."""
    return Vector((x, -z, y))


class Film:
    """What a shot may use. All positions are game coordinates in metres, all times are frames."""

    def __init__(self, frames):
        self.scene = bpy.context.scene
        self.random = random.Random(2601)
        self.meshes = {}
        self.fog = None
        self.cameras = []
        self.scene.frame_start, self.scene.frame_end = 0, frames - 1
        self.scene.render.fps = FPS

    # --- models

    def model(self, file, name, *args, rock=False, part=None):
        """An object with a mesh of the game, e.g. model('Ships/Models/X.js', 'X_wraith').

        `part` keeps the triangles whose centre (x, y, z) and material channel pass the test, to take a ship apart.
        """
        key = (file, name, args, part)
        if key not in self.meshes:
            raw = subprocess.run(["node", "--input-type=module", "-e", EXTRACT, str(ROOT), file, name,
                                  *map(str, args)], check=True, capture_output=True, text=True).stdout
            vertices, indices = json.loads(raw)
            if part:
                corner = lambda i: vertices[i * 10:i * 10 + 3]
                indices = [i for at in range(0, len(indices), 3) for i in indices[at:at + 3]
                           if part(*(sum(c) / 3 for c in zip(*map(corner, indices[at:at + 3]))),
                                   vertices[indices[at] * 10 + 9])]
            self.meshes[key] = self._mesh(name, vertices, indices, rock, "Stealth" in file)
        obj = bpy.data.objects.new(name, self.meshes[key])
        obj["lamps"] = 1.0
        obj.rotation_mode = "QUATERNION"
        self.scene.collection.objects.link(obj)
        return obj

    def _mesh(self, name, vertices, indices, rock, stealth=False):
        # Vertex layout: position, normal, colour, emissive. See tools/render-ship-card.py.
        count = len(vertices) // 10
        data = bpy.data.meshes.new(name)
        data.from_pydata([axes(*vertices[i * 10:i * 10 + 3]) for i in range(count)], [],
                         [tuple(indices[i:i + 3]) for i in range(0, len(indices), 3)])
        if rock:
            tone = data.color_attributes.new("tone", "FLOAT_COLOR", "POINT")
            tone.data.foreach_set("color", [c for i in range(count)
                                            for c in (*vertices[i * 10 + 6:i * 10 + 9], 1.0)])
            data.materials.append(rock_material())
        else:
            slots = {}
            # A cruiser has larger plates than a fighter.
            reach = max(vertices[2::10]) - min(vertices[2::10])
            grain = max(1.0, reach / 40)
            look = lambda i: tuple(round(c, 3) for c in vertices[i * 10 + 6:i * 10 + 10])
            for polygon in data.polygons:
                key = look(polygon.vertices[0])
                if key[3] > 0 and any(look(i) != key for i in polygon.vertices):
                    key = "fading"
                if key not in slots:
                    slots[key] = len(slots)
                    data.materials.append(fading_light(data, vertices) if key == "fading" else hull_material(*key, grain, stealth))
                polygon.material_index = slots[key]
        data.polygons.foreach_set("use_smooth", [True] * len(data.polygons))
        if rock:
            return self._weather(data)
        normals = [axes(*vertices[i * 10 + 3:i * 10 + 6]) for i in range(count)]
        data.normals_split_custom_set([normals[loop.vertex_index] for loop in data.loops])
        return data

    def _weather(self, data):
        """The game's boulder keeps its silhouette and gets the rubble a film frame shows."""
        obj = bpy.data.objects.new("boulder", data)
        self.scene.collection.objects.link(obj)
        weld = obj.modifiers.new("weld", "WELD")
        weld.merge_threshold = 0.002
        obj.modifiers.new("fine", "SUBSURF").render_levels = 3
        obj.modifiers["fine"].levels = 3
        for kind, scale, depth in (("CLOUDS", 0.55, 0.20), ("VORONOI", 0.30, -0.09), ("CLOUDS", 0.11, 0.05)):
            texture = bpy.data.textures.new("rubble", kind)
            texture.noise_scale = scale
            if kind == "CLOUDS":
                texture.noise_depth = 5
            push = obj.modifiers.new("push", "DISPLACE")
            push.texture, push.strength, push.texture_coords = texture, depth, "LOCAL"
        bpy.context.view_layer.update()
        broken = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(obj)
        return broken

    def shape(self, points, faces, color, metal=0.0, rough=0.5, glow=0.0, smooth=True, material=None):
        """A mesh of its own, for what the game has no model of. `glow` is the light it gives off."""
        data = bpy.data.meshes.new("shape")
        data.from_pydata([axes(*p) for p in points], [], faces)
        data.polygons.foreach_set("use_smooth", [smooth] * len(data.polygons))
        if material is None:
            material = bpy.data.materials.new("plain")
            shader = material.node_tree.nodes["Principled BSDF"]
            shader.inputs["Base Color"].default_value = (*color, 1)
            shader.inputs["Metallic"].default_value, shader.inputs["Roughness"].default_value = metal, rough
            if glow:
                nodes, links = material.node_tree.nodes, material.node_tree.links
                shader.inputs["Emission Color"].default_value = (*color, 1)
                dim, power = nodes.new("ShaderNodeAttribute"), nodes.new("ShaderNodeMath")
                dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
                power.operation, power.inputs[1].default_value = "MULTIPLY", glow
                links.new(dim.outputs["Fac"], power.inputs[0])
                links.new(power.outputs[0], shader.inputs["Emission Strength"])
        data.materials.append(material)
        obj = bpy.data.objects.new("shape", data)
        obj["lamps"] = 1.0
        obj.rotation_mode = "QUATERNION"
        self.scene.collection.objects.link(obj)
        return obj

    def box(self, at, half, color, bevel=0.0, **look):
        x, y, z = at
        a, b, c = half
        points = [(x + i * a, y + j * b, z + k * c) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        obj = self.shape(points, faces, color, smooth=False, **look)
        if bevel:
            edge = obj.modifiers.new("edge", "BEVEL")
            edge.width, edge.segments = bevel, 3
        return obj

    def tube(self, path, radius, color, sides=12, closed=False, **look):
        """A pipe along points; `radius` is a number or one per point."""
        points, faces, n = [], [], len(path)
        for i, p in enumerate(path):
            here = Vector(p)
            ahead = Vector(path[(i + 1) % n]) if closed or i < n - 1 else here
            back = Vector(path[i - 1]) if closed or i else here
            way = (ahead - back).normalized()
            side = way.cross(Vector((0, 1, 0)) if abs(way.y) < 0.9 else Vector((1, 0, 0))).normalized()
            up = side.cross(way)
            r = radius if isinstance(radius, (int, float)) else radius[i]
            for k in range(sides):
                a = math.tau * k / sides
                points.append(tuple(here + (side * math.cos(a) + up * math.sin(a)) * r))
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            for k in range(sides):
                m = (k + 1) % sides
                faces.append((i * sides + k, i * sides + m, j * sides + m, j * sides + k))
        if not closed:
            faces += [tuple(range(sides))[::-1], tuple(range((n - 1) * sides, n * sides))]
        return self.shape(points, faces, color, **look)

    def ball(self, radius, color, strength):
        """A glowing sphere, e.g. for sparks, lamps and flashes."""
        # Hundreds of sparks share one mesh and one material, or every frame waits for them.
        key = ("ball", color, strength)
        if key not in self.meshes:
            self.meshes[key] = self._glowing(color, strength)
        obj = bpy.data.objects.new("ball", self.meshes[key])
        obj.delta_scale = (radius,) * 3
        obj.rotation_mode = "QUATERNION"
        self.scene.collection.objects.link(obj)
        return obj

    def _glowing(self, color, strength):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1)
        shape = bpy.context.object
        data = shape.data
        bpy.data.objects.remove(shape)
        mat = bpy.data.materials.new("glow")
        # Lamps light the scene, the visible balls only show where they are.
        mat.cycles.emission_sampling = "NONE"
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        nodes.clear()
        glow, out = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeOutputMaterial")
        glow.inputs["Color"].default_value = (*color, 1)
        glow.inputs["Strength"].default_value = strength
        links.new(glow.outputs[0], out.inputs["Surface"])
        data.materials.append(mat)
        return data

    def smoke(self, color, density, seed=0.0):
        """A unit sphere of vapour. Scale it to let it spread, animate with `density`.

        Limit it with `show`: an empty cloud still costs render time.
        """
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1)
        obj = bpy.context.object
        obj.rotation_mode = "QUATERNION"
        mat = bpy.data.materials.new("smoke")
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        nodes.clear()
        out, fog = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeVolumePrincipled")
        fog.inputs["Color"].default_value = (*color, 1)
        fog.inputs["Anisotropy"].default_value = 0.25
        where = nodes.new("ShaderNodeTexCoord")
        shift = nodes.new("ShaderNodeVectorMath")
        shift.inputs[1].default_value = (seed, seed * 1.7, seed * 0.6)
        links.new(where.outputs["Object"], shift.inputs[0])
        noise = nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 2.4
        noise.inputs["Detail"].default_value = 3
        noise.inputs["Distortion"].default_value = 0.7
        links.new(shift.outputs[0], noise.inputs["Vector"])
        length = nodes.new("ShaderNodeVectorMath")
        length.operation = "LENGTH"
        links.new(where.outputs["Object"], length.inputs[0])
        # The further out, the more noise it takes: the cloud frays instead of ending as a ball.
        worn, torn = nodes.new("ShaderNodeMath"), nodes.new("ShaderNodeMapRange")
        worn.operation, worn.inputs[1].default_value = "MULTIPLY_ADD", -0.55
        links.new(length.outputs["Value"], worn.inputs[0])
        links.new(noise.outputs[0], worn.inputs[2])
        torn.inputs["From Min"].default_value, torn.inputs["From Max"].default_value = 0.17, 0.62
        links.new(worn.outputs[0], torn.inputs["Value"])
        amount = nodes.new("ShaderNodeMath")
        amount.operation = "MULTIPLY"
        links.new(torn.outputs[0], amount.inputs[0])
        amount.inputs[1].default_value = density
        amount.name = "density"
        links.new(amount.outputs[0], fog.inputs["Density"])
        links.new(fog.outputs[0], out.inputs["Volume"])
        obj.data.materials.append(mat)
        return obj

    # --- light and sky

    def sun(self, direction, strength, color, angle=0.6):
        """`direction` points from the scene to the light."""
        light = bpy.data.lights.new("sun", "SUN")
        light.energy, light.color, light.angle = strength, color, math.radians(angle)
        obj = bpy.data.objects.new("sun", light)
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = axes(*direction).to_track_quat("Z", "Y")
        self.scene.collection.objects.link(obj)
        return obj

    def lamp(self, color, radius=0.3):
        light = bpy.data.lights.new("lamp", "POINT")
        light.energy, light.color, light.shadow_soft_size = 0, color, radius
        obj = bpy.data.objects.new("lamp", light)
        obj.rotation_mode = "QUATERNION"
        self.scene.collection.objects.link(obj)
        return obj

    def sky(self, low, high, stars=1.0, ambient=0.02):
        """Stars over a faint nebula between two colours. `ambient` lights the shadows."""
        world = bpy.data.worlds.new("sky")
        self.scene.world = world
        nodes, links = world.node_tree.nodes, world.node_tree.links
        nodes.clear()
        out, where = nodes.new("ShaderNodeOutputWorld"), nodes.new("ShaderNodeTexCoord")

        def field(scale, size, strength):
            cells = nodes.new("ShaderNodeTexVoronoi")
            cells.inputs["Scale"].default_value = scale
            links.new(where.outputs["Generated"], cells.inputs["Vector"])
            dot = nodes.new("ShaderNodeMapRange")
            dot.inputs["From Min"].default_value, dot.inputs["From Max"].default_value = size, 0
            links.new(cells.outputs["Distance"], dot.inputs["Value"])
            parts = nodes.new("ShaderNodeSeparateColor")
            links.new(cells.outputs["Color"], parts.inputs[0])
            # Few bright stars, many faint ones.
            weight = nodes.new("ShaderNodeMath")
            weight.operation, weight.inputs[1].default_value = "POWER", 11
            links.new(parts.outputs[0], weight.inputs[0])
            glow = nodes.new("ShaderNodeMath")
            glow.operation = "MULTIPLY"
            links.new(dot.outputs[0], glow.inputs[0])
            links.new(weight.outputs[0], glow.inputs[1])
            power = nodes.new("ShaderNodeMath")
            power.operation, power.inputs[1].default_value = "MULTIPLY", strength * stars
            links.new(glow.outputs[0], power.inputs[0])
            back = nodes.new("ShaderNodeBackground")
            back.inputs[0].default_value = (0.82, 0.90, 1.0, 1)
            links.new(power.outputs[0], back.inputs[1])
            return back.outputs[0]

        def add(a, b):
            node = nodes.new("ShaderNodeAddShader")
            links.new(a, node.inputs[0])
            links.new(b, node.inputs[1])
            return node.outputs[0]

        cloud = nodes.new("ShaderNodeTexNoise")
        cloud.inputs["Scale"].default_value = 2.1
        cloud.inputs["Detail"].default_value = 9
        cloud.inputs["Roughness"].default_value = 0.62
        cloud.inputs["Distortion"].default_value = 0.7
        links.new(where.outputs["Generated"], cloud.inputs["Vector"])
        ramp = nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = 0.44, 0.78
        ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (*low, 1), (*high, 1)
        links.new(cloud.outputs[0], ramp.inputs[0])
        nebula = nodes.new("ShaderNodeBackground")
        links.new(ramp.outputs[0], nebula.inputs[0])
        seen = add(nebula.outputs[0], add(field(420, 0.075, 16), field(120, 0.028, 90)))
        # Only the camera sees the sky. The scene gets even, noise-free fill light instead.
        fill = nodes.new("ShaderNodeBackground")
        fill.inputs[0].default_value = (0.55, 0.72, 1.0, 1)
        fill.inputs[1].default_value = ambient
        path, pick = nodes.new("ShaderNodeLightPath"), nodes.new("ShaderNodeMixShader")
        direct = nodes.new("ShaderNodeMath")
        direct.operation = "MAXIMUM"
        links.new(path.outputs["Is Camera Ray"], direct.inputs[0])
        links.new(path.outputs["Is Transmission Ray"], direct.inputs[1])
        links.new(direct.outputs[0], pick.inputs[0])
        links.new(fill.outputs[0], pick.inputs[1])
        links.new(seen, pick.inputs[2])
        links.new(pick.outputs[0], out.inputs["Surface"])

    def haze(self, color, start, depth, amount=1.0):
        """Dust between the lens and the distance: things fade to `color` from `start` on, over `depth` metres."""
        self.fog = (color, amount)
        self.scene.world.mist_settings.start, self.scene.world.mist_settings.depth = start, depth
        self.scene.world.mist_settings.falloff = "LINEAR"
        self.scene.view_layers[0].use_pass_mist = True

    # --- movement

    def attach(self, obj, parent):
        """From now on the positions of `obj` are relative to `parent`."""
        obj.parent = parent

    def place(self, obj, frame, at=None, turn=None, size=None):
        """Key an object. `turn` is ((axis), degrees) or (yaw, pitch, roll) in degrees."""
        if at is not None:
            obj.location = axes(*at)
            obj.keyframe_insert("location", frame=frame)
        if turn is not None:
            if len(turn) == 2:
                rotation = Quaternion(axes(*turn[0]).normalized(), math.radians(turn[1]))
            else:
                yaw, pitch, roll = (math.radians(a) for a in turn)
                rotation = Euler((pitch, roll, yaw), "YXZ").to_quaternion()
            rotation.make_compatible(obj.rotation_quaternion)
            obj.rotation_quaternion = rotation
            obj.keyframe_insert("rotation_quaternion", frame=frame)
        if size is not None:
            obj.scale = (size,) * 3 if isinstance(size, (int, float)) else (size[0], size[2], size[1])
            obj.keyframe_insert("scale", frame=frame)

    def key(self, frame, value, *, light=None, density=None, lamps=None):
        """Key a lamp (watts), the density of smoke or a ship's own lights (0 to 1)."""
        if lamps:
            lamps["lamps"] = float(value)
            lamps.keyframe_insert('["lamps"]', frame=frame)
        if light:
            light.data.energy = value
            light.data.keyframe_insert("energy", frame=frame)
        if density:
            socket = density.data.materials[0].node_tree.nodes["density"].inputs[1]
            socket.default_value = value
            socket.keyframe_insert("default_value", frame=frame)

    def show(self, obj, first, last=None):
        """The object exists only between two frames."""
        for frame, hidden in ((0, first > 0), (first, False), *(((last + 1, True),) if last is not None else ())):
            obj.hide_render = hidden
            obj.keyframe_insert("hide_render", frame=frame)

    def camera(self, path, lens=40.0, fstop=None, focus=None, first=0):
        """`path(frame)` returns eye, target and roll in degrees. Sampled per frame, so any curve works.

        A shot can cut: the camera with the latest `first` is the one that films.
        """
        data = bpy.data.cameras.new("camera")
        data.lens, data.clip_end = lens, 6000
        cam = bpy.data.objects.new("camera", data)
        cam.rotation_mode = "QUATERNION"
        self.scene.collection.objects.link(cam)
        self.cameras.append((first, cam))
        for frame in range(-1, self.scene.frame_end + 2):
            eye, target, roll = path(frame)
            eye, target = axes(*eye), axes(*target)
            look = (target - eye).to_track_quat("-Z", "Y") @ Quaternion((0, 0, 1), math.radians(roll))
            look.make_compatible(cam.rotation_quaternion)
            cam.location, cam.rotation_quaternion = eye, look
            cam.keyframe_insert("location", frame=frame)
            cam.keyframe_insert("rotation_quaternion", frame=frame)
        if fstop:
            data.dof.use_dof, data.dof.aperture_fstop, data.dof.focus_object = True, fstop, focus
        return cam


def fading_light(data, vertices):
    """Light seams that run out: every corner has a brightness of its own."""
    tint = data.color_attributes.new("tint", "FLOAT_COLOR", "POINT")
    tint.data.foreach_set("color", [c for at in range(0, len(vertices), 10)
                                    for c in (*(v * max(0, vertices[at + 9]) for v in vertices[at + 6:at + 9]), 1.0)])
    mat = bpy.data.materials.new("fading")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (0.01, 0.012, 0.016, 1)
    color, dim, power = nodes.new("ShaderNodeVertexColor"), nodes.new("ShaderNodeAttribute"), nodes.new("ShaderNodeMath")
    color.layer_name = "tint"
    dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
    power.operation, power.inputs[1].default_value = "MULTIPLY", 5.0
    links.new(color.outputs["Color"], shader.inputs["Emission Color"])
    links.new(dim.outputs["Fac"], power.inputs[0])
    links.new(power.outputs[0], shader.inputs["Emission Strength"])
    return mat


def hull_material(r, g, b, channel, grain=1.0, stealth=False):
    """Paint, metal, glass or rubber of the game, with the wear a close-up needs.

    `stealth` lays the skin of the secret fleet (StealthSkin.fs): swept panels with sawtooth joints.
    """
    # Materials.fs packs metal, glass and rubber into the negative part of the emissive channel.
    surface = int(-channel) if channel < 0 else 0
    glow = -channel - surface if channel < 0 else channel
    mat = bpy.data.materials.new("hull")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (r, g, b, 1)
    shader.inputs["Metallic"].default_value = (0.25, 0.95, 0.10, 0.0)[surface]
    rough = (0.46, 0.34, 0.07, 0.80)[surface]
    shader.inputs["Roughness"].default_value = rough
    if surface == 2:
        shader.inputs["Coat Weight"].default_value = 1.0
    if r > 0.9 and b < 0.3:
        # Service lamps: pinpricks in the game, lanterns in a close shot. Here they are off.
        r, g, b, glow = r * 0.05, g * 0.05, b * 0.05, 0
    if glow > 0:
        if surface == 0:
            shader.inputs["Base Color"].default_value = (r * 0.06, g * 0.06, b * 0.06, 1)
        shader.inputs["Emission Color"].default_value = (r, g, b, 1)
        # `film.key(frame, value, lamps=obj)` dims the lights of one ship.
        dim, power = nodes.new("ShaderNodeAttribute"), nodes.new("ShaderNodeMath")
        dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
        power.operation, power.inputs[1].default_value = "MULTIPLY", glow * 5.0
        links.new(dim.outputs["Fac"], power.inputs[0])
        links.new(power.outputs[0], shader.inputs["Emission Strength"])
    if glow > 0.3 or surface == 2:
        return mat

    where = nodes.new("ShaderNodeTexCoord")

    def noise(scale, detail, stretch=(1, 1, 1)):
        space = nodes.new("ShaderNodeMapping")
        space.inputs["Scale"].default_value = stretch
        links.new(where.outputs["Object"], space.inputs[0])
        tex = nodes.new("ShaderNodeTexNoise")
        tex.inputs["Scale"].default_value, tex.inputs["Detail"].default_value = scale / grain, detail
        links.new(space.outputs[0], tex.inputs["Vector"])
        return tex.outputs[0]

    def remap(value, low, high, to_low, to_high):
        node = nodes.new("ShaderNodeMapRange")
        for name, number in (("From Min", low), ("From Max", high), ("To Min", to_low), ("To Max", to_high)):
            node.inputs[name].default_value = number
        links.new(value, node.inputs["Value"])
        return node.outputs[0]

    def math_node(operation, a, b):
        node = nodes.new("ShaderNodeMath")
        node.operation = operation
        for socket, value in zip(node.inputs, (a, b)):
            if isinstance(value, (int, float)):
                socket.default_value = value
            else:
                links.new(value, socket)
        return node.outputs[0]

    # Plating: two sizes of panels, laid over the hull from above or from the side. Every panel
    # was painted on a different day, the seams between them are dark.
    parts, facing = nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeSeparateXYZ")
    links.new(where.outputs["Object"], parts.inputs[0])
    links.new(where.outputs["Normal"], facing.inputs[0])
    upright = math_node("LESS_THAN", math_node("ABSOLUTE", facing.outputs[2], 0), 0.55)
    across = nodes.new("ShaderNodeMix")
    links.new(upright, across.inputs[0])
    links.new(parts.outputs[0], across.inputs[2])
    links.new(parts.outputs[2], across.inputs[3])
    plan = nodes.new("ShaderNodeCombineXYZ")
    links.new(parts.outputs[1], plan.inputs[0])
    links.new(across.outputs[0], plan.inputs[1])
    if stealth:
        # The joints run aft with the wing and zigzag, mirrored on both sides, as in WebGLRenderer.fs.
        off = math_node("ABSOLUTE", across.outputs[0], 0)
        saw = math_node("ABSOLUTE", math_node("SUBTRACT", math_node("FRACT", math_node("DIVIDE", off, 0.26 * grain), 0), 0.5), 0)
        sweep = math_node("SUBTRACT", 0.62, math_node("MULTIPLY", upright, 0.37))
        lead = math_node("ADD", parts.outputs[1], math_node("MULTIPLY", sweep, off))
        links.new(off, plan.inputs[0])
        links.new(math_node("SUBTRACT", math_node("MULTIPLY", saw, 0.20 * grain), lead), plan.inputs[1])

    def plating(length, height, gap):
        bricks = nodes.new("ShaderNodeTexBrick")
        links.new(plan.outputs[0], bricks.inputs["Vector"])
        for name, number in (("Scale", 1.0), ("Mortar Size", gap), ("Mortar Smooth", 0.15), ("Bias", 0.0),
                             ("Brick Width", length), ("Row Height", height)):
            bricks.inputs[name].default_value = number
        bricks.offset, bricks.squash = 0.37, 1.0
        bricks.inputs["Color1"].default_value = (0, 0, 0, 1)
        bricks.inputs["Color2"].default_value = (1, 1, 1, 1)
        bricks.inputs["Mortar"].default_value = (0.5, 0.5, 0.5, 1)
        tint = nodes.new("ShaderNodeSeparateColor")
        links.new(bricks.outputs["Color"], tint.inputs[0])
        return bricks.outputs["Fac"], tint.outputs[0]

    length, height = (1.30, 1.95) if stealth else (1.30, 0.52)
    large_gap, large_tint = plating(length * grain, height * grain, 0.010 * grain)
    small_gap, small_tint = plating(length / 3 * grain, height / 3 * grain, 0.006 * grain)
    # The small panels are access hatches, they only cover some places.
    small_gap = math_node("MULTIPLY", small_gap, remap(noise(0.9, 2), 0.50, 0.54, 0, 0.8))
    seams = math_node("MAXIMUM", large_gap, small_gap)
    panels = math_node("ADD", math_node("MULTIPLY", large_tint, 0.65), math_node("MULTIPLY", small_tint, 0.35))

    # Streaks along the flight direction, blotchy gloss, soft dents.
    gloss = remap(noise(2.6, 8, (1, 0.22, 1)), 0.3, 0.7, max(0.05, rough - 0.14), min(1, rough + 0.22))
    links.new(math_node("ADD", gloss, remap(panels, 0, 1, -0.10, 0.12)), shader.inputs["Roughness"])
    bevel = nodes.new("ShaderNodeBevel")
    bevel.samples = 4
    bevel.inputs["Radius"].default_value = 0.025 * grain
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.10
    bump.inputs["Distance"].default_value = 0.02 * grain
    links.new(noise(7, 6), bump.inputs["Height"])
    links.new(bevel.outputs[0], bump.inputs["Normal"])
    groove = nodes.new("ShaderNodeBump")
    groove.inputs["Strength"].default_value, groove.inputs["Distance"].default_value = 0.7, 0.012 * grain
    links.new(math_node("SUBTRACT", 1.0, seams), groove.inputs["Height"])
    links.new(bump.outputs[0], groove.inputs["Normal"])
    links.new(groove.outputs[0], shader.inputs["Normal"])
    # Paint is gone where the bevelled normal leaves the flat one: bare edges.
    geometry = nodes.new("ShaderNodeNewGeometry")
    bend = nodes.new("ShaderNodeVectorMath")
    bend.operation = "DOT_PRODUCT"
    links.new(bevel.outputs[0], bend.inputs[0])
    links.new(geometry.outputs["Normal"], bend.inputs[1])
    edge = nodes.new("ShaderNodeMath")
    edge.operation = "MULTIPLY"
    links.new(remap(bend.outputs["Value"], 0.99, 0.80, 0, 1), edge.inputs[0])
    links.new(remap(noise(9, 5), 0.44, 0.62, 0, 0.75), edge.inputs[1])
    paint = nodes.new("ShaderNodeMix")
    paint.data_type = "RGBA"
    grime = remap(noise(1.3, 7, (1, 0.35, 1)), 0.35, 0.70, 0.62, 1.12)
    tone = nodes.new("ShaderNodeVectorMath")
    tone.operation = "SCALE"
    tone.inputs[0].default_value = (r, g, b)
    worn = math_node("MULTIPLY", grime, remap(panels, 0, 1, 0.70, 1.35))
    if stealth:
        # A paler band of sealant on both sides of every joint, and a thin petrol sheen instead of white gloss.
        tape, _ = plating(length * grain, height * grain, 0.036 * grain)
        worn = math_node("MULTIPLY", worn, math_node("ADD", 1.0, tape))
        shader.inputs["Specular Tint"].default_value = (0.38, 0.72, 0.92, 1)
    links.new(math_node("MULTIPLY", worn, math_node("SUBTRACT", 1.0, math_node("MULTIPLY", seams, 0.8))),
              tone.inputs["Scale"])
    links.new(edge.outputs[0], paint.inputs[0])
    links.new(tone.outputs[0], paint.inputs[6])
    paint.inputs[7].default_value = (0.11, 0.125, 0.15, 1) if stealth else (0.42, 0.45, 0.50, 1)
    links.new(paint.outputs[2], shader.inputs["Base Color"])
    return mat


def rock_material():
    """Broken stone: the game's colours, real displacement and craters for close shots."""
    mat = bpy.data.materials.new("rock")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = 0.93
    shader.inputs["Specular IOR Level"].default_value = 0.2
    where, tone = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeVertexColor")
    tone.layer_name = "tone"
    coarse, fine, pits, grain = (nodes.new("ShaderNodeTexNoise"), nodes.new("ShaderNodeTexNoise"),
                                 nodes.new("ShaderNodeTexVoronoi"), nodes.new("ShaderNodeTexNoise"))
    grain.inputs["Detail"].default_value = 10
    for tex, scale in ((coarse, 2.2), (fine, 11), (pits, 5.5), (grain, 46)):
        tex.inputs["Scale"].default_value = scale
        links.new(where.outputs["Object"], tex.inputs["Vector"])
    coarse.inputs["Detail"].default_value = fine.inputs["Detail"].default_value = 8
    previous = None
    for height, strength, distance in ((coarse.outputs[0], 0.5, 0.10), (pits.outputs["Distance"], 0.4, 0.05),
                                       (fine.outputs[0], 0.8, 0.05), (grain.outputs[0], 0.9, 0.016)):
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = strength, distance
        links.new(height, bump.inputs["Height"])
        if previous:
            links.new(previous, bump.inputs["Normal"])
        previous = bump.outputs[0]
    links.new(previous, shader.inputs["Normal"])
    dust = nodes.new("ShaderNodeMapRange")
    dust.inputs["From Min"].default_value, dust.inputs["From Max"].default_value = 0.3, 0.7
    dust.inputs["To Min"].default_value, dust.inputs["To Max"].default_value = 0.10, 0.34
    links.new(coarse.outputs[0], dust.inputs["Value"])
    shade = nodes.new("ShaderNodeVectorMath")
    shade.operation = "SCALE"
    # The edge of Gütsel is dead slate. The game's stone is lit for close mining and too brown here.
    slate = nodes.new("ShaderNodeHueSaturation")
    slate.inputs["Saturation"].default_value, slate.inputs["Value"].default_value = 0.22, 0.55
    links.new(tone.outputs["Color"], slate.inputs["Color"])
    links.new(slate.outputs[0], shade.inputs[0])
    links.new(dust.outputs[0], shade.inputs["Scale"])
    links.new(shade.outputs[0], shader.inputs["Base Color"])
    return mat


def render_setup(scene, draft, fog=None, samples=48):
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "ONEAPI", "HIP", "CUDA"):
        try:
            prefs.compute_device_type = kind
        except TypeError:
            continue
        prefs.get_devices()
        cards = [d for d in prefs.devices if d.type == kind]
        if cards:
            for device in prefs.devices:
                device.use = device in cards
            print(f"film: Rendert auf {', '.join(d.name for d in cards)} ({kind})", flush=True)
            break
    scene.render.engine = "CYCLES"
    scene.cycles.device = "GPU" if cards else "CPU"
    scene.cycles.samples = min(24, samples) if draft else samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.06 if draft else 0.96 / samples
    scene.cycles.use_denoising = True
    scene.cycles.denoising_use_gpu = True
    scene.cycles.max_bounces = 5
    # Gas costs ten times the rest of a frame. Coarse steps are enough for soft clouds.
    scene.cycles.volume_bounces = 0
    scene.cycles.volume_biased = True
    scene.cycles.volume_step_rate = 4
    scene.cycles.volume_max_steps = 24
    scene.cycles.sample_clamp_indirect = 6
    scene.cycles.sample_clamp_direct = 60
    scene.render.use_persistent_data = True
    scene.render.use_motion_blur = True
    scene.render.motion_blur_shutter = 0.5
    scene.render.resolution_x, scene.render.resolution_y = WIDTH, HEIGHT
    scene.render.resolution_percentage = 50 if draft else 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_depth = "16"
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    # The lens: bright cyan blooms, the edges fringe a little.
    tree = bpy.data.node_groups.new("lens", "CompositorNodeTree")
    tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    layers, bloom = tree.nodes.new("CompositorNodeRLayers"), tree.nodes.new("CompositorNodeGlare")
    bloom.inputs["Type"].default_value = "Bloom"
    bloom.inputs["Quality"].default_value = "High"
    bloom.inputs["Threshold"].default_value = 1.2
    bloom.inputs["Strength"].default_value = 0.55
    bloom.inputs["Size"].default_value = 0.55
    bloom.inputs["Clamp"].default_value = True
    bloom.inputs["Maximum"].default_value = 24
    # Only the brightest sources draw the horizontal streak of an anamorphic lens.
    streak = tree.nodes.new("CompositorNodeGlare")
    streak.inputs["Type"].default_value = "Streaks"
    streak.inputs["Threshold"].default_value = 14
    streak.inputs["Clamp"].default_value = True
    streak.inputs["Maximum"].default_value = 40
    streak.inputs["Streaks"].default_value = 2
    streak.inputs["Strength"].default_value = 0.10
    streak.inputs["Fade"].default_value = 0.95
    streak.inputs["Iterations"].default_value = 4
    streak.inputs["Color Modulation"].default_value = 0
    fringe, out = tree.nodes.new("CompositorNodeLensdist"), tree.nodes.new("NodeGroupOutput")
    fringe.inputs["Dispersion"].default_value = 0.008
    picture = layers.outputs["Image"]
    if fog:
        color, amount = fog
        thick, blend = tree.nodes.new("ShaderNodeMath"), tree.nodes.new("ShaderNodeMix")
        thick.operation, thick.inputs[1].default_value = "MULTIPLY", amount
        blend.data_type = "RGBA"
        tree.links.new(layers.outputs["Mist"], thick.inputs[0])
        tree.links.new(thick.outputs[0], blend.inputs[0])
        tree.links.new(picture, blend.inputs[6])
        blend.inputs[7].default_value = (*color, 1)
        picture = blend.outputs[2]
    tree.links.new(picture, bloom.inputs["Image"])
    tree.links.new(bloom.outputs["Image"], streak.inputs["Image"])
    tree.links.new(streak.outputs["Image"], fringe.inputs["Image"])
    tree.links.new(fringe.outputs["Image"], out.inputs[0])
    scene.compositing_node_group = tree


def render_in_blender(argv):
    name, folder, draft, single = argv[0], Path(argv[1]), argv[2] == "1", [int(n) for n in argv[3:]]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    shot = load_shot(name)
    film = Film(shot.FRAMES)
    shot.build(film)
    # A soft, evenly lit interior needs fewer rays than ships against black: SAMPLES in the shot file.
    render_setup(film.scene, draft, film.fog, getattr(shot, "SAMPLES", 48))
    for frame in single or range(shot.FRAMES):
        target = folder / f"{frame:04d}.png"
        if not single and target.exists():
            continue
        began = time.time()
        film.scene.camera = max((c for c in film.cameras if c[0] <= frame), key=lambda c: c[0])[1]
        film.scene.frame_set(frame)
        partial = folder / f"_{frame:04d}.png"
        film.scene.render.filepath = str(partial)
        bpy.ops.render.render(write_still=True)
        # Renamed only when complete, so an interrupted run never keeps half a frame.
        os.replace(partial, target)
        print(f"film: Bild {frame + 1}/{shot.FRAMES} in {time.time() - began:.1f} s", flush=True)


# ---------------------------------------------------------------- outside Blender

def find_blender():
    found = os.environ.get("BLENDER") or shutil.which("blender")
    if not found:
        installed = sorted(Path("C:/Program Files/Blender Foundation").glob("*/blender.exe"))
        found = str(installed[-1]) if installed else None
    return found or sys.exit("film: Blender nicht gefunden. Installieren oder BLENDER auf blender.exe setzen.")


def find_ffmpeg():
    found = shutil.which("ffmpeg")
    if not found:
        import imageio_ffmpeg
        found = imageio_ffmpeg.get_ffmpeg_exe()
    return found


def render_slot():
    """Wait until no other shot renders. One shot takes about 5.5 GB of graphics memory, three at once crashed the PC.

    The system frees the lock when the process ends, so a crash never leaves it behind.
    """
    slot, told = open(ROOT / ".tmp" / "film" / "render.lock", "a+"), False
    while True:
        try:
            if os.name == "nt":
                import msvcrt
                slot.seek(0)
                msvcrt.locking(slot.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(slot, fcntl.LOCK_EX | fcntl.LOCK_NB)
            return slot
        except OSError:
            if not told:
                print("film: Eine andere Einstellung rendert gerade, diese wartet.", flush=True)
            told = True
            time.sleep(2)


def assemble(shot, args, folder, frames):
    """A film of several shots: render what is missing, then line the frames up."""
    count = 0
    for part in shot.PARTS:
        piece = load_shot(part)
        if not args.nur_schnitt:
            command = [sys.executable, str(Path(__file__).resolve()), part]
            subprocess.run(command + ["--entwurf"] * args.entwurf + ["--neu"] * args.neu, check=True)
        source = ROOT / ".tmp" / "film" / part / (("entwurf" if args.entwurf else "bilder")
                                                  + ("-fertig" if hasattr(piece, "finish") else ""))
        for n in range(piece.FRAMES):
            target = frames / f"{count:04d}.png"
            target.unlink(missing_ok=True)
            try:
                os.link(source / f"{n:04d}.png", target)
            except OSError:
                shutil.copyfile(source / f"{n:04d}.png", target)
            count += 1
    if count != shot.FRAMES:
        sys.exit(f"film: {count} Bilder statt {shot.FRAMES}.")


def cut(shot, name, folder, frames):
    ffmpeg = find_ffmpeg()
    silent, loud = folder / f"{name}.mp4", folder / f"{name}-ton.mp4"
    source = ["-framerate", str(FPS), "-i", str(frames / "%04d.png")]
    # A trace of grain hides banding in the dark sky.
    look = getattr(shot, "LOOK", "noise=alls=3:allf=t")
    picture = (f"scale={WIDTH}:{HEIGHT}:flags=lanczos,format=gbrp16le,{look},"
               f"pad={WIDTH}:{FULL_HEIGHT}:0:{(FULL_HEIGHT - HEIGHT) // 2},"
               # Converted and labelled as HD video, or every browser guesses the colours in its own way.
               "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p,"
               "setparams=range=tv:colorspace=bt709:color_primaries=bt709:color_trc=bt709")
    subprocess.run([ffmpeg, "-y", "-loglevel", "error", *source, "-frames:v", str(shot.FRAMES), "-vf", picture,
                    "-an", "-c:v", "libx264", "-preset", "slow", "-crf", "16",
                    "-maxrate", getattr(shot, "MAXRATE", "6500k"),
                    "-bufsize", "9000k", "-g", "24", "-movflags", "+faststart", str(silent)], check=True)
    step = max(1, shot.FRAMES // 12)
    subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-i", str(silent), "-vf",
                    f"select='not(mod(n\\,{step}))',scale=640:-1,tile=4x3:padding=4", "-frames:v", "1",
                    str(folder / "bogen.jpg")], check=True)
    if not shot.SOUND:
        return silent, None
    inputs, chains = [], []
    for i, (frame, file, gain, *room) in enumerate(shot.SOUND, 1):
        # A sound that began before the film is already running.
        inputs += ["-ss", str(max(0, -frame) / FPS), "-i", str(ROOT / file)]
        delay = round(max(0, frame) / FPS * 1000)
        # A voice on the other side of a hall comes back from its walls.
        walls = "aecho=0.9:0.95:31|53|89|137:0.10|0.075|0.055|0.035," if room else ""
        chains.append(f"[{i}:a]aresample=48000,aformat=channel_layouts=stereo,{walls}volume={gain}dB,"
                      f"adelay={delay}|{delay}[a{i}]")
    mix = "".join(f"[a{i}]" for i in range(1, len(shot.SOUND) + 1))
    seconds = shot.FRAMES / FPS
    chains.append(f"{mix}amix=inputs={len(shot.SOUND)}:normalize=0,alimiter=limit=0.89:level=0,"
                  # Silence only up to the end of the film: with an endless apad ffmpeg 7.1 can hang.
                  f"apad=whole_dur={seconds},atrim=0:{seconds},afade=t=out:st={seconds - 0.5}:d=0.5[mix]")
    subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-i", str(silent), *inputs, "-filter_complex",
                    ";".join(chains), "-map", "0:v", "-map", "[mix]", "-c:v", "copy", "-c:a", "aac",
                    "-b:a", "256k", "-movflags", "+faststart", str(loud)], check=True)
    return silent, loud


def main():
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("shot")
    parser.add_argument("--bild", type=int, nargs="+", default=[], help="nur diese Bilder rendern")
    parser.add_argument("--entwurf", action="store_true", help="halbe Größe, wenige Strahlen")
    parser.add_argument("--neu", action="store_true", help="fertige Bilder verwerfen und neu rendern")
    parser.add_argument("--nur-schnitt", action="store_true", help="nur Schnitt und Ton erneuern")
    args = parser.parse_args()
    shot = load_shot(args.shot)
    if not (ROOT / "build" / "Ships").is_dir():
        sys.exit("film: build/ fehlt. Zuerst `npm run build` ausführen.")
    folder = ROOT / ".tmp" / "film" / args.shot
    frames = folder / ("einzeln" if args.bild else "entwurf" if args.entwurf else "bilder")
    if args.neu and frames.is_dir():
        shutil.rmtree(frames)
    frames.mkdir(parents=True, exist_ok=True)
    if hasattr(shot, "PARTS"):
        if args.bild:
            sys.exit("film: Einzelbilder gibt es je Einstellung: " + ", ".join(shot.PARTS))
        assemble(shot, args, folder, frames)
    elif not args.nur_schnitt:
        with render_slot():
            run = subprocess.run([find_blender(), "--background", "--factory-startup", "--python-exit-code", "1",
                                  "--python", str(Path(__file__).resolve()), "--", args.shot, str(frames),
                                  "1" if args.entwurf else "0", *map(str, args.bild)],
                                 stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                                 errors="replace")
        if run.returncode:
            sys.exit(run.stdout[-3000:] + "\nfilm: Blender ist mit einem Fehler ausgestiegen.")
        print("\n".join(line for line in run.stdout.splitlines() if line.startswith("film:"))[:4000])
    if hasattr(shot, "finish"):
        # Work on finished frames, e.g. a disturbed picture. The rendered ones stay as they are.
        done = frames.parent / (frames.name + "-fertig")
        done.mkdir(exist_ok=True)
        for n in args.bild or range(shot.FRAMES):
            if (frames / f"{n:04d}.png").exists():
                shot.finish(n, frames / f"{n:04d}.png", done / f"{n:04d}.png")
        frames = done
    if args.bild:
        # Side by side, so one look compares them.
        sheet = folder / "einzeln.jpg"
        inputs = [part for n in args.bild for part in ("-i", str(frames / f"{n:04d}.png"))]
        cells = "".join(f"[{i}:v]scale=960:-1[c{i}];" for i in range(len(args.bild)))
        row = "".join(f"[c{i}]" for i in range(len(args.bild)))
        places = "|".join(f"{i % 2 * 960}_{i // 2 * 432}" for i in range(len(args.bild)))
        stack = f"xstack=inputs={len(args.bild)}:layout={places}:fill=black" if len(args.bild) > 1 else "null"
        subprocess.run([find_ffmpeg(), "-y", "-loglevel", "error", *inputs, "-filter_complex", cells + row + stack,
                        "-frames:v", "1", str(sheet)], check=True)
        print(sheet)
        return
    missing = [n for n in range(shot.FRAMES) if not (frames / f"{n:04d}.png").exists()]
    if missing:
        sys.exit(f"film: {len(missing)} Bilder fehlen, das erste ist {missing[0]}.")
    for path in cut(shot, args.shot + ("-entwurf" if args.entwurf else ""), folder, frames):
        if path:
            print(path)


if __name__ == "__main__":
    if bpy:
        render_in_blender(sys.argv[sys.argv.index("--") + 1:])
    else:
        main()
