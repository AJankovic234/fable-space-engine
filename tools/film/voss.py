"""Voss for the films: a body with bones, an old face, hair, respirator and work clothes.

The naked body comes from Blender Studio's Human Base Meshes (CC0, free for any use). The archive is
downloaded once from blender.org and checked. Everything that makes him Voss is built here after his
portrait in the game (public/assets/portraits/voss.jpg). Inside this file coordinates are Blender's:
metres, Z up, he looks along -Y and his left hand is at +X.
"""
import hashlib
import math
import urllib.request
import zipfile
from pathlib import Path

import numpy as np

try:
    import bpy
    from mathutils import Matrix, Quaternion, Vector
    from mathutils.bvhtree import BVHTree
    from mathutils.kdtree import KDTree
except ImportError:
    # film.py also loads the shots outside Blender.
    bpy = None

STORE = Path(__file__).resolve().parents[2] / ".tmp" / "film" / "material"
BUNDLE = "human-base-meshes-bundle-v1.4.1"
ADDRESS = f"https://download.blender.org/demo/asset-bundles/human-base-meshes/{BUNDLE}.zip"
CHECKSUM = "811f43accbb31a88266d932f8f5563b2d13586fca0ba2693aad1f5fe582b3515"
BODY = "GEO-body_male_realistic"

# The sculptor's face sets of the body, by part. Right side first, it is at -X.
HEAD = {17, 22, 3, 5, 2, 4, 7, 8}
TORSO, BELLY, HIPS = 1, 19, 18
UPPER_ARM, LOWER_ARM, HAND = (20, 21), (11, 12), (10, 9)
THIGH, SHIN, FOOT = (23, 24), (16, 15), (13, 14)
FINGERS = {"thumb": ((84, 85, 86), (80, 81, 82)), "index": ((88, 89, 90), (76, 77, 78)),
           "middle": ((92, 93, 94), (72, 73, 74)), "ring": ((96, 97, 98), (68, 69, 70)),
           "little": ((100, 101, 102), (64, 65, 66))}
SIDES = ("R", "L")

EYE = (0.0332, -0.1222, 1.5740)
SKULL = (0, -0.020, 1.585)


def source():
    """The path of the base meshes; downloads them the first time."""
    blend = STORE / BUNDLE / "human_base_meshes_bundle.blend"
    if not blend.is_file():
        STORE.mkdir(parents=True, exist_ok=True)
        archive = STORE / f"{BUNDLE}.zip"
        if not archive.is_file():
            urllib.request.urlretrieve(ADDRESS, archive)
        if hashlib.sha256(archive.read_bytes()).hexdigest() != CHECKSUM:
            archive.unlink()
            raise SystemExit("film: Das Körpermodell hat nicht die erwartete Prüfsumme.")
        with zipfile.ZipFile(archive) as bundle:
            bundle.extract(f"{BUNDLE}/human_base_meshes_bundle.blend", STORE)
    return blend


# ---------------------------------------------------------------- small helpers

def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def only(obj):
    for other in bpy.context.selected_objects:
        other.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def apply_all(obj):
    only(obj)
    for modifier in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=modifier.name)


def points_of(mesh):
    flat = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", flat)
    return flat.reshape(-1, 3)


def normals_of(mesh):
    flat = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("normal", flat)
    return flat.reshape(-1, 3)


def write_points(mesh, points):
    mesh.vertices.foreach_set("co", np.asarray(points, dtype=float).ravel())
    mesh.update()


def soft(x, low, high):
    u = np.clip((np.asarray(x, dtype=float) - low) / (high - low), 0, 1)
    return u * u * (3 - 2 * u)


def material(name, color, rough=0.6, metal=0.0, **more):
    mat = bpy.data.materials.new(name)
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value, shader.inputs["Metallic"].default_value = rough, metal
    for socket, value in more.items():
        shader.inputs[socket.replace("_", " ")].default_value = value
    return mat


class Wiring:
    """Short names for shader nodes."""

    def __init__(self, mat):
        self.nodes, self.links = mat.node_tree.nodes, mat.node_tree.links
        self.shader = self.nodes["Principled BSDF"]

    def put(self, socket, value):
        if hasattr(value, "links") or hasattr(value, "is_linked"):
            self.links.new(value, socket)
        else:
            socket.default_value = value

    def where(self, kind="Object"):
        """Coordinates for a pattern. "Rest" is where the point was before the bones moved it, see follow()."""
        if kind == "Rest":
            return self.attribute("rest", "Vector")
        return self.nodes.new("ShaderNodeTexCoord").outputs[kind]

    def noise(self, vector, scale, detail=4, rough=0.55, stretch=None):
        if stretch:
            space = self.nodes.new("ShaderNodeMapping")
            space.inputs["Scale"].default_value = stretch
            self.links.new(vector, space.inputs[0])
            vector = space.outputs[0]
        node = self.nodes.new("ShaderNodeTexNoise")
        node.inputs["Scale"].default_value, node.inputs["Detail"].default_value = scale, detail
        node.inputs["Roughness"].default_value = rough
        self.links.new(vector, node.inputs["Vector"])
        return node.outputs[0]

    def cells(self, vector, scale, feature="F1", out="Distance"):
        node = self.nodes.new("ShaderNodeTexVoronoi")
        node.feature = feature
        node.inputs["Scale"].default_value = scale
        self.links.new(vector, node.inputs["Vector"])
        return node.outputs[out]

    def ramp(self, value, low, high, to_low=0.0, to_high=1.0):
        node = self.nodes.new("ShaderNodeMapRange")
        for name, number in (("From Min", low), ("From Max", high), ("To Min", to_low), ("To Max", to_high)):
            node.inputs[name].default_value = number
        self.links.new(value, node.inputs["Value"])
        return node.outputs[0]

    def calc(self, kind, a, b=0.0):
        node = self.nodes.new("ShaderNodeMath")
        node.operation = kind
        self.put(node.inputs[0], a)
        self.put(node.inputs[1], b)
        return node.outputs[0]

    def blend(self, amount, a, b, kind="MIX"):
        node = self.nodes.new("ShaderNodeMix")
        node.data_type, node.blend_type = "RGBA", kind
        self.put(node.inputs[0], amount)
        for socket, value in ((node.inputs[6], a), (node.inputs[7], b)):
            self.put(socket, (*value, 1) if isinstance(value, tuple) and len(value) == 3 else value)
        return node.outputs[2]

    def bump(self, height, strength, distance, normal=None):
        node = self.nodes.new("ShaderNodeBump")
        node.inputs["Strength"].default_value, node.inputs["Distance"].default_value = strength, distance
        self.links.new(height, node.inputs["Height"])
        if normal:
            self.links.new(normal, node.inputs["Normal"])
        return node.outputs[0]

    def attribute(self, name, out="Fac"):
        node = self.nodes.new("ShaderNodeAttribute")
        node.attribute_name = name
        return node.outputs[out]


# ---------------------------------------------------------------- body and bones

def load_body():
    with bpy.data.libraries.load(str(source()), link=False) as (_, wanted):
        wanted.objects = [BODY]
    body = link(wanted.objects[0])
    body.location = (0, 0, 0)
    body.data.materials.clear()
    if hasattr(body, "asset_clear"):
        body.asset_clear()
    return body


def part_ids(mesh):
    ids = np.empty(len(mesh.polygons), dtype=np.int32)
    mesh.attributes[".sculpt_face_set"].data.foreach_get("value", ids)
    return ids


def seam(mesh, ids, one, other):
    """The middle of the edge loop between two parts: that is where the joint sits."""
    touched = [set(), set()]
    for polygon in mesh.polygons:
        for k, part in enumerate((one, other)):
            if ids[polygon.index] == part:
                touched[k].update(polygon.vertices)
    shared = touched[0] & touched[1]
    return sum((mesh.vertices[i].co for i in shared), Vector()) / len(shared)


def centre(mesh, ids, part):
    middle = [p.center for p in mesh.polygons if ids[p.index] == part]
    return sum(middle, Vector()) / len(middle)


def bones_for(body):
    mesh, ids = body.data, part_ids(body.data)
    joints = {"hips": ((0, 0.01, 0.90), (0, 0.005, 1.00), None),
              "belly": ((0, 0.005, 1.00), (0, 0.01, 1.14), "hips"),
              "chest": ((0, 0.01, 1.14), (0, 0.03, 1.40), "belly"),
              "neck": ((0, 0.03, 1.40), (0, 0.005, 1.495), "chest"),
              "head": ((0, 0.005, 1.495), (0, 0.005, 1.69), "neck")}
    for k, side in enumerate(SIDES):
        way = -1 if side == "R" else 1
        shoulder = Vector((way * 0.172, 0.018, 1.355))
        elbow, wrist = seam(mesh, ids, UPPER_ARM[k], LOWER_ARM[k]), seam(mesh, ids, LOWER_ARM[k], HAND[k])
        palm = centre(mesh, ids, FINGERS["middle"][k][0])
        joints[f"collar.{side}"] = ((way * 0.025, -0.01, 1.385), shoulder, "chest")
        joints[f"upper.{side}"] = (shoulder, elbow, f"collar.{side}")
        joints[f"lower.{side}"] = (elbow, wrist, f"upper.{side}")
        joints[f"hand.{side}"] = (wrist, wrist.lerp(palm, 0.8), f"lower.{side}")
        for finger, sets in FINGERS.items():
            a, b, c = sets[k]
            root, mid, tip = (seam(mesh, ids, HAND[k], a), seam(mesh, ids, a, b), seam(mesh, ids, b, c))
            if finger != "thumb":
                # A finger bends at its knuckle, not where it leaves the hand.
                root = root - (mid - root).normalized() * 0.017
            end = tip + (tip - mid).normalized() * 0.024
            joints[f"{finger}1.{side}"] = (root, mid, f"hand.{side}")
            joints[f"{finger}2.{side}"] = (mid, tip, f"{finger}1.{side}")
            joints[f"{finger}3.{side}"] = (tip, end, f"{finger}2.{side}")
        hip = Vector((way * 0.092, 0.0, 0.87))
        knee, ankle = seam(mesh, ids, THIGH[k], SHIN[k]), seam(mesh, ids, SHIN[k], FOOT[k])
        joints[f"thigh.{side}"] = (hip, knee, "hips")
        joints[f"shin.{side}"] = (knee, ankle, f"thigh.{side}")
        joints[f"foot.{side}"] = (ankle, ankle + Vector((way * 0.03, -0.13, -0.05)), f"shin.{side}")
    frame = bpy.data.armatures.new("bones")
    rig = link(bpy.data.objects.new("voss", frame))
    only(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (start, end, parent) in joints.items():
        bone = frame.edit_bones.new(name)
        bone.head, bone.tail = start, end
        if parent:
            bone.parent = frame.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    only(rig)
    body.select_set(True)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    body.parent = None
    body.modifiers.remove(next(m for m in body.modifiers if m.type == "ARMATURE"))
    # Skull, jaw and ears move as one piece.
    head = body.vertex_groups["head"]
    skull = {i for p in mesh.polygons if ids[p.index] in HEAD for i in p.vertices if mesh.vertices[i].co.z > 1.49}
    for group in body.vertex_groups:
        if group.name != "head":
            group.remove(list(skull))
    head.add(list(skull), 1.0, "REPLACE")
    # A finger listens to its own bones only, or it would pull at its neighbours.
    for k, side in enumerate(SIDES):
        for finger, sets in FINGERS.items():
            own = {f"hand.{side}", *(f"{finger}{n}.{side}" for n in (1, 2, 3))}
            flesh = list({i for p in mesh.polygons if ids[p.index] in (*sets[k], sets[k][2] + 1) for i in p.vertices})
            for group in body.vertex_groups:
                if group.name not in own:
                    group.remove(flesh)
    return rig


def cut_out(body, parts, level, name):
    """A copy of some parts of the body, subdivided with the sculpted detail."""
    copy = link(body.copy())
    copy.data, copy.name = body.data.copy(), name
    copy.hide_render = False
    fine = next(m for m in copy.modifiers if m.type == "MULTIRES")
    fine.levels = fine.render_levels = fine.sculpt_levels = level
    apply_all(copy)
    ids = part_ids(copy.data)
    keep = np.isin(ids, list(parts))
    only(copy)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.object.mode_set(mode="OBJECT")
    copy.data.polygons.foreach_set("select", ~keep)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.mesh.delete(type="FACE")
    bpy.ops.object.mode_set(mode="OBJECT")
    copy.data.polygons.foreach_set("use_smooth", [True] * len(copy.data.polygons))
    return copy


def follow(obj, rig, bone=None):
    """The mesh moves with the bones; with `bone` it hangs rigidly on one of them."""
    if bone:
        obj.vertex_groups.clear()
        obj.vertex_groups.new(name=bone).add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    # Without it pores and stains would stand still while the hand moves on under them.
    if "rest" not in obj.data.attributes:
        obj.data.attributes.new("rest", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", points_of(obj.data).ravel())
    modifier = obj.modifiers.new("bones", "ARMATURE")
    modifier.object = rig
    return obj


def hang(obj, rig, bone):
    """For hair and other things without vertex groups: a constraint instead of a modifier."""
    rule = obj.constraints.new("ARMATURE")
    target = rule.targets.new()
    target.target, target.subtarget = rig, bone
    return obj


# ---------------------------------------------------------------- the face

def near_line(points, line):
    """Distance of every point to a polyline, and how far along it (0 to 1) the nearest place is."""
    line = np.asarray(line, dtype=float)
    best, along = np.full(len(points), 9.0), np.zeros(len(points))
    for k in range(len(line) - 1):
        a, b = line[k], line[k + 1]
        way = b - a
        u = np.clip(((points - a) @ way) / max(way @ way, 1e-12), 0, 1)
        d = np.linalg.norm(points - a - u[:, None] * way, axis=1)
        closer = d < best
        best[closer], along[closer] = d[closer], (k + u[closer]) / (len(line) - 1)
    return best, along


def on_face(tree, x, z):
    hit = tree.ray_cast(Vector((x, -0.4, z)), Vector((0, 1, 0)))[0]
    return tuple(hit) if hit else (x, -0.08, z)


def curve_through(marks, count=14):
    """Points on a soft curve through (x, z) marks."""
    marks = np.asarray(marks, dtype=float)
    at = np.linspace(0, len(marks) - 1, count)
    base = np.arange(len(marks))
    if len(marks) < 3:
        return np.stack([np.interp(at, base, marks[:, i]) for i in (0, 1)], axis=1)
    fit = [np.polyfit(base, marks[:, i], min(3, len(marks) - 1)) for i in (0, 1)]
    return np.stack([np.polyval(p, at) for p in fit], axis=1)


def age(head):
    """Sixty years: folds, bags under the eyes, sunken temples and cheeks."""
    mesh = head.data
    points, normals = points_of(mesh), normals_of(mesh)
    tree = BVHTree.FromPolygons([tuple(p) for p in points], [tuple(p.vertices) for p in mesh.polygons])
    dice = np.random.default_rng(7)
    front = points[:, 1] < -0.02
    move = np.zeros(len(points))

    def swell(at, radius, height):
        d = np.linalg.norm(points - np.asarray(at), axis=1)
        move[:] += height * np.exp(-(d / radius) ** 2)

    def fold(marks, depth, width, fade=0.25, lip=0.4):
        line = [on_face(tree, x, z) for x, z in curve_through(marks)]
        d, u = near_line(points, line)
        ends = np.minimum(soft(u, 0, fade), soft(1 - u, 0, fade)) if fade else 1.0
        shape = -np.exp(-(d / width) ** 2) + lip * np.exp(-((d - 2.0 * width) / (1.1 * width)) ** 2)
        move[front] += (depth * shape * ends)[front]

    # Forehead: long folds that sag in the middle, never quite parallel.
    for k, z in enumerate((1.6125, 1.6215, 1.6305, 1.6400)):
        half = (0.043, 0.047, 0.044, 0.036)[k]
        wave = [(x * half, z + 0.0035 * abs(x) - 0.0022 * (1 - abs(x)) + dice.normal(0, 0.0007))
                for x in (-1, -0.62, -0.25, 0.12, 0.5, 1)]
        fold(wave, (0.0006, 0.0008, 0.0007, 0.0004)[k], 0.0014)
    for way in (-1, 1):
        s = lambda *marks: [(way * x, z) for x, z in marks]
        fold(s((0.0060, 1.583), (0.0085, 1.594), (0.0070, 1.609)), 0.0007, 0.0016, lip=0.15)
        # Crow's feet.
        for tilt, reach, depth in ((-0.62, 0.017, 0.0007), (-0.28, 0.021, 0.0009), (0.04, 0.020, 0.0009),
                                   (0.36, 0.016, 0.0007)):
            x, z = 0.0535, 1.5735 + tilt * 0.006
            fold(s((x, z), (x + 0.5 * reach, z + tilt * 0.5 * reach), (x + reach, z + 1.25 * tilt * reach)),
                 depth, 0.0011, fade=0.35)
        # Bags under the eyes and the crease below them.
        bag = s((0.0185, 1.5665), (0.0260, 1.5585), (0.0365, 1.5560), (0.0490, 1.5610))
        fold(bag, 0.0015, 0.0018)
        for x, z in ((0.026, 1.5625), (0.034, 1.5605), (0.042, 1.5622)):
            swell(on_face(tree, way * x, z), 0.0048, 0.0009)
        fold(s((0.0170, 1.5600), (0.0290, 1.5490), (0.0480, 1.5440)), 0.0010, 0.0022)
        # Heavy lids: the brow has come down over the outer corner.
        for x, z, h in ((0.030, 1.5895, 0.0016), (0.042, 1.5875, 0.0026), (0.050, 1.5835, 0.0022)):
            swell(on_face(tree, way * x, z), 0.0062, h)
        swell(on_face(tree, way * 0.020, 1.5965), 0.010, 0.0016)
        # Folds from the nose to the mouth, creases in the cheeks.
        fold(s((0.0175, 1.5480), (0.0265, 1.5350), (0.0330, 1.5160), (0.0345, 1.4960)), 0.0028, 0.0030)
        fold(s((0.0500, 1.5450), (0.0500, 1.5250), (0.0460, 1.5000)), 0.0012, 0.0024)
        swell((way * 0.070, -0.062, 1.606), 0.020, -0.0040)
        swell((way * 0.058, -0.088, 1.527), 0.017, -0.0034)
        swell((way * 0.055, -0.085, 1.553), 0.011, 0.0014)
    fold([(-0.011, 1.5775), (0, 1.5790), (0.011, 1.5775)], 0.0009, 0.0012)
    swell((0, -0.145, 1.566), 0.008, 0.0012)
    swell((0, -0.160, 1.543), 0.011, 0.0018)
    write_points(mesh, points + normals * move[:, None])

    # What the skin shader needs to know: red places, dark sockets.
    red = np.zeros(len(points))
    for at, r, amount in (((0, -0.160, 1.541), 0.017, 0.9), ((0.052, -0.095, 1.545), 0.020, 0.55),
                          ((-0.052, -0.095, 1.545), 0.020, 0.55), ((0.082, -0.035, 1.553), 0.026, 0.8),
                          ((-0.082, -0.035, 1.553), 0.026, 0.8), ((0, -0.13, 1.60), 0.02, 0.25)):
        red += amount * np.exp(-(np.linalg.norm(points - np.asarray(at), axis=1) / r) ** 2)
    dark = sum(np.exp(-(np.linalg.norm((points - np.asarray((w * EYE[0], -0.120, 1.570))) * (0.8, 0.5, 1.25),
                                       axis=1) / 0.017) ** 2) for w in (-1, 1))
    for name, values in (("red", red), ("dark", dark + np.clip(-move / 0.0016, 0, 1) * 0.55)):
        mesh.attributes.new(name, "FLOAT", "POINT").data.foreach_set("value", np.clip(values, 0, 1))
    return tree


def skin():
    mat = material("skin", (0.40, 0.23, 0.16), 0.48, Subsurface_Weight=0.16, Subsurface_Scale=0.006)
    mat.node_tree.nodes["Principled BSDF"].inputs["Subsurface Radius"].default_value = (1.0, 0.32, 0.18)
    w = Wiring(mat)
    where = w.where("Rest")
    blotch = w.ramp(w.noise(where, 38, 6), 0.35, 0.70)
    tone = w.blend(blotch, (0.33, 0.185, 0.125), (0.47, 0.285, 0.205))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("red"), 0.55), tone, (0.46, 0.150, 0.105))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("dark"), 0.62), tone, (0.150, 0.070, 0.055))
    # Age spots and dock dirt in the pores.
    spots = w.calc("MULTIPLY", w.ramp(w.noise(where, 130, 3), 0.64, 0.72), 0.35)
    tone = w.blend(spots, tone, (0.20, 0.10, 0.065))
    grime = w.calc("MULTIPLY", w.ramp(w.noise(where, 17, 9, 0.68), 0.50, 0.74), 0.50)
    tone = w.blend(grime, tone, (0.075, 0.052, 0.040))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("scalp"), 0.80), tone, (0.135, 0.126, 0.116))
    w.put(w.shader.inputs["Base Color"], tone)
    w.put(w.shader.inputs["Roughness"], w.ramp(w.noise(where, 60, 5), 0.3, 0.7, 0.36, 0.62))
    pores = w.bump(w.cells(where, 900), 0.30, 0.0004)
    lines = w.bump(w.noise(where, 420, 5, 0.6, (1, 1, 2.6)), 0.45, 0.0007, pores)
    w.put(w.shader.inputs["Normal"], lines)
    return mat


def strands(name, roots, ways, lengths, radius, mat, bend=None, dice=None):
    """Hair as curves: root, direction, length. `bend` pulls the tips."""
    steps = 6
    count = len(roots)
    curves = bpy.data.hair_curves.new(name)
    curves.add_curves([steps] * count)
    u = np.linspace(0, 1, steps)[None, :, None]
    ways = ways / np.linalg.norm(ways, axis=1, keepdims=True)
    path = roots[:, None, :] + ways[:, None, :] * lengths[:, None, None] * u
    if bend is not None:
        path = path + bend[:, None, :] * lengths[:, None, None] * u ** 2
    if dice is not None:
        path = path + dice.normal(0, 1, (count, 1, 3)) * lengths[:, None, None] * 0.10 * u ** 2
    curves.attributes["position"].data.foreach_set("vector", path.ravel())
    thick = np.broadcast_to(radius * (1 - 0.75 * u[..., 0] ** 2), (count, steps))
    spot = curves.attributes.get("radius") or curves.attributes.new("radius", "FLOAT", "POINT")
    spot.data.foreach_set("value", np.ascontiguousarray(thick).ravel())
    curves.materials.append(mat)
    return link(bpy.data.objects.new(name, curves))


def hair_material(dark, light, rough=0.42):
    mat = material("hair", light, rough, Specular_IOR_Level=0.35)
    w = Wiring(mat)
    info = w.nodes.new("ShaderNodeHairInfo")
    w.put(w.shader.inputs["Base Color"], w.blend(w.ramp(info.outputs["Random"], 0.15, 0.85), dark, light))
    return mat


def scatter(mesh, weight, count, dice):
    """Random places on the triangles of a mesh, more where `weight` (per vertex) is higher."""
    mesh.calc_loop_triangles()
    flat = np.empty(len(mesh.loop_triangles) * 3, dtype=np.int64)
    mesh.loop_triangles.foreach_get("vertices", flat)
    tri = flat.reshape(-1, 3)
    points, normals = points_of(mesh), normals_of(mesh)
    a, b, c = (points[tri[:, i]] for i in range(3))
    chance = np.linalg.norm(np.cross(b - a, c - a), axis=1) * weight[tri].mean(axis=1)
    chosen = dice.choice(len(tri), count, p=chance / chance.sum())
    r, s = np.sqrt(dice.random(count)), dice.random(count)
    mix = np.stack([1 - r, r * (1 - s), r * s], axis=1)
    at = sum(mix[:, i, None] * points[tri[chosen, i]] for i in range(3))
    up = sum(mix[:, i, None] * normals[tri[chosen, i]] for i in range(3))
    return at, up / np.linalg.norm(up, axis=1, keepdims=True)


def grow_hair(head, tree):
    mesh, dice = head.data, np.random.default_rng(21)
    points = points_of(mesh)
    out = points - np.asarray(SKULL)
    far = np.linalg.norm(out, axis=1)
    height = np.degrees(np.arcsin(np.clip(out[:, 2] / far, -1, 1)))
    around = np.degrees(np.abs(np.arctan2(out[:, 0], -out[:, 1])))
    # The hairline by angle from the nose: receding above the temples, down to the neck behind.
    line = np.interp(around, (0, 18, 34, 47, 57, 65, 71, 77, 88, 104, 130, 180),
                     (41, 43, 50, 43, 25, 3, -13, -4, 5, 4, -22, -30))
    scalp = soft(height - line, -2.0, 7.0) * (out[:, 1] > -0.09)
    ears = np.exp(-(np.linalg.norm((np.abs(points) - (0.083, 0.035, 1.553)) * (1, 0.8, 0.8), axis=1) / 0.019) ** 2)
    scalp = scalp * (1 - soft(ears, 0.25, 0.6))
    thin = 1 - 0.55 * np.exp(-((out[:, 1] - 0.045) / 0.035) ** 2) * soft(height, 55, 75)
    # From some metres away the hair is finer than a pixel. The skin under it carries the grey.
    under = soft(height - line, -5.0, 8.0 + 14.0 * soft(around, 95, 140)) * (out[:, 1] > -0.09) * (1 - soft(ears, 0.25, 0.6))
    mesh.attributes.new("scalp", "FLOAT", "POINT").data.foreach_set("value", np.clip(under * thin, 0, 1))
    objects = []
    grey = hair_material((0.030, 0.030, 0.032), (0.27, 0.27, 0.28))
    at, up = scatter(mesh, scalp * thin, 26000, dice)
    rel = at - np.asarray(SKULL)
    top = soft(rel[:, 2], 0.045, 0.085)[:, None]
    comb = np.stack([0.35 * np.sign(rel[:, 0]) * (1 - top[:, 0]) + 0.35 * top[:, 0], 0.75 + 0 * rel[:, 0],
                     -0.75 * (1 - top[:, 0])], axis=1)
    comb = comb - up * np.sum(comb * up, axis=1, keepdims=True)
    way = up * (0.30 - 0.06 * top) + comb + dice.normal(0, 0.12, at.shape)
    length = (0.010 + 0.013 * top[:, 0]) * dice.uniform(0.7, 1.25, len(at))
    objects.append(strands("hair", at, way, length, 0.000080, grey, comb * 0.45, dice))
    # Brows: bushy, combed outwards.
    brow = np.zeros(len(points))
    for w in (-1, 1):
        marks = curve_through([(w * 0.0125, 1.5885), (w * 0.027, 1.5940), (w * 0.042, 1.5938), (w * 0.0565, 1.5860)])
        d, u = near_line(points, [on_face(tree, x, z) for x, z in marks])
        brow = np.maximum(brow, np.exp(-(d / (0.0034 - 0.0014 * u)) ** 2) * (points[:, 1] < -0.06))
    at, up = scatter(mesh, brow ** 1.2, 1100, dice)
    side = np.sign(at[:, 0])
    way = up * 0.45 + np.stack([side * 0.9, 0.25 + 0 * side, 0.55 - 14 * (np.abs(at[:, 0]) - 0.014)], axis=1)
    objects.append(strands("brows", at, way + dice.normal(0, 0.30, at.shape), dice.uniform(0.005, 0.009, len(at)),
                           0.00005, hair_material((0.075, 0.070, 0.066), (0.36, 0.35, 0.34)),
                           np.stack([side * 0.5, 0.3 + 0 * side, -0.35 + 0 * side], axis=1), dice))
    # Stubble on jaw, chin and in front of the ears.
    jaw = soft(1.552 - points[:, 2] + 0.32 * soft(np.abs(points[:, 0]), 0.055, 0.075) * 0.09, 0, 0.012)
    jaw = jaw * soft(points[:, 2], 1.432, 1.455) * soft(-points[:, 1], -0.012, 0.012)
    lips = np.exp(-(np.linalg.norm((points - (0, -0.148, 1.508)) * (0.62, 1, 2.1), axis=1) / 0.017) ** 4)
    nose = np.exp(-(np.linalg.norm((points - (0, -0.150, 1.543)) * (1, 0.6, 1), axis=1) / 0.021) ** 4)
    beard = np.clip(jaw * (1 - lips) * (1 - nose), 0, 1)
    at, up = scatter(mesh, beard, 9000, dice)
    way = up * 0.6 + np.array([0, 0.15, -0.8]) + dice.normal(0, 0.25, at.shape)
    objects.append(strands("stubble", at, way, dice.uniform(0.0016, 0.0042, len(at)), 0.00006,
                           hair_material((0.12, 0.10, 0.085), (0.60, 0.57, 0.53))))
    # Lashes along the upper lids.
    roots, ways = [], []
    for w in (-1, 1):
        for u in np.linspace(-1, 1, 70):
            x, z = EYE[0] + 0.0140 * u, EYE[2] + 0.0052 * (1 - u * u) ** 0.8 - 0.0012 * u
            hit = tree.ray_cast(Vector((w * x, -0.4, z + 0.0012)), Vector((0, 1, 0)))[0]
            if hit:
                roots.append(tuple(hit))
                ways.append((w * (0.35 * u + dice.normal(0, 0.1)), -1, -0.35 + dice.normal(0, 0.12)))
    objects.append(strands("lashes", np.array(roots), np.array(ways), np.full(len(roots), 0.0062), 0.00005,
                           hair_material((0.03, 0.025, 0.02), (0.10, 0.085, 0.07)),
                           np.tile((0.0, 0.0, 0.45), (len(roots), 1))))
    return objects


def lids(head):
    """A shape key that closes his eyes: the upper lid rolls down until it meets the lower one."""
    points = points_of(head.data)
    closed = points.copy()
    for way in (-1, 1):
        middle = np.array((way * EYE[0], EYE[1] + 0.0115, EYE[2]))
        rel = points - middle
        # Measured on the mesh: the gap is 21 mm wide and opens by 20 degrees around the ball, from -16 to 4.
        side = np.abs(rel[:, 0] * way - 0.0012) / 0.0112
        far = np.hypot(rel[:, 1], rel[:, 2])
        tilt = np.degrees(np.arctan2(rel[:, 2], -rel[:, 1]))
        upper = (side < 1) & (far < 0.030) & (rel[:, 1] < 0.004) & (tilt > -7)
        # The rim follows the gap; the fold above it has to run out softly to both sides.
        opening = np.clip(1 - side ** 2, 0, 1)[upper] ** (0.5 + 1.6 * soft(tilt[upper], 5, 32))
        part = 1 - soft(tilt[upper], 4, 56)
        turn = np.radians(-21 * opening * part)
        y, z = rel[upper, 1], rel[upper, 2]
        grow = 1 - 0.030 * opening * part
        closed[upper, 1] = middle[1] + (y * np.cos(turn) + z * np.sin(turn)) * grow
        closed[upper, 2] = middle[2] + (z * np.cos(turn) - y * np.sin(turn)) * grow
    head.shape_key_add(name="open")
    blink = head.shape_key_add(name="blink")
    blink.data.foreach_set("co", closed.ravel())
    blink.value = 0.0


def eyes(rig):
    """Grey-blue, a little bloodshot. Turn the returned objects to aim them."""
    mat = material("eye", (0.6, 0.56, 0.5), 0.22, Coat_Weight=1.0, Coat_Roughness=0.015,
                   Subsurface_Weight=0.06, Subsurface_Scale=0.003)
    w = Wiring(mat)
    where = w.where()
    unit = w.nodes.new("ShaderNodeVectorMath")
    unit.operation = "NORMALIZE"
    w.links.new(where, unit.inputs[0])
    parts = w.nodes.new("ShaderNodeSeparateXYZ")
    w.links.new(unit.outputs[0], parts.inputs[0])
    away = w.calc("ARCCOSINE", w.calc("MULTIPLY", parts.outputs[1], -1.0))
    angle = w.calc("ARCTAN2", parts.outputs[0], parts.outputs[2])
    ray = w.nodes.new("ShaderNodeCombineXYZ")
    w.links.new(angle, ray.inputs[0])
    w.links.new(w.calc("MULTIPLY", away, 1.2), ray.inputs[1])
    fibres = w.ramp(w.noise(ray.outputs[0], 9, 6, 0.7, (1.6, 0.5, 1)), 0.32, 0.72)
    iris = w.blend(fibres, (0.045, 0.075, 0.090), (0.22, 0.29, 0.31))
    iris = w.blend(w.ramp(away, 0.36, 0.22), iris, (0.17, 0.135, 0.075))
    iris = w.blend(w.ramp(away, 0.42, 0.52), iris, (0.012, 0.016, 0.020))
    iris = w.blend(w.ramp(away, 0.215, 0.195), iris, (0.001, 0.001, 0.001))
    veins = w.calc("MULTIPLY", w.ramp(w.noise(where, 260, 8, 0.75), 0.54, 0.66), w.ramp(away, 0.65, 1.25, 0, 0.6))
    white = w.blend(veins, (0.52, 0.47, 0.41), (0.38, 0.09, 0.06))
    w.put(w.shader.inputs["Base Color"], w.blend(w.ramp(away, 0.505, 0.55), iris, white))
    pair = []
    for way in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=32, radius=0.01175)
        ball = bpy.context.object
        # The cornea stands out a little, that is where the light catches.
        points = points_of(ball.data)
        facing = np.arccos(np.clip(-points[:, 1] / 0.01175, -1, 1))
        points *= (1 + 0.085 * np.clip(1 - (facing / 0.56) ** 2, 0, 1))[:, None]
        write_points(ball.data, points)
        ball.data.polygons.foreach_set("use_smooth", [True] * len(ball.data.polygons))
        ball.data.materials.append(mat)
        ball.name = "eye." + ("R" if way < 0 else "L")
        ball.location = (way * EYE[0], EYE[1] + 0.0115, EYE[2])
        ball.rotation_mode = "QUATERNION"
        holder = link(bpy.data.objects.new(ball.name + ".socket", None))
        hang(holder, rig, "head")
        ball.parent = holder
        pair.append(ball)
    return pair


# ---------------------------------------------------------------- respirator

def disc(at, way, rings, mat, sides=40, name="disc"):
    """A turned part: rings of (distance along `way`, radius)."""
    way = Vector(way).normalized()
    side = way.orthogonal().normalized()
    up = way.cross(side)
    points, faces = [], []
    for along, radius in rings:
        for k in range(sides):
            a = math.tau * k / sides
            points.append(Vector(at) + way * along + (side * math.cos(a) + up * math.sin(a)) * radius)
    for i in range(len(rings) - 1):
        for k in range(sides):
            m = (k + 1) % sides
            faces.append((i * sides + k, i * sides + m, (i + 1) * sides + m, (i + 1) * sides + k))
    faces += [tuple(range(sides))[::-1], tuple(range((len(rings) - 1) * sides, len(rings) * sides))]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.validate()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.materials.append(mat)
    obj = link(bpy.data.objects.new(name, mesh))
    edge = obj.modifiers.new("edge", "BEVEL")
    edge.width, edge.segments, edge.angle_limit = 0.0007, 2, math.radians(35)
    normal = obj.modifiers.new("normal", "WEIGHTED_NORMAL")
    normal.keep_sharp = True
    apply_all(obj)
    return obj


def ribbon(points, outs, width, thick, mat, name="strap"):
    """A flat band along points, lying on a surface with the given normals."""
    points, outs = [Vector(p) for p in points], [Vector(o).normalized() for o in outs]
    verts, faces = [], []
    for i, p in enumerate(points):
        way = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        side = way.cross(outs[i]).normalized()
        for s, h in ((-1, 0), (1, 0), (1, 1), (-1, 1)):
            verts.append(p + side * s * width / 2 + outs[i] * h * thick)
    for i in range(len(points) - 1):
        for k in range(4):
            m = (k + 1) % 4
            faces.append((i * 4 + k, i * 4 + m, i * 4 + 4 + m, i * 4 + 4 + k))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    obj = link(bpy.data.objects.new(name, mesh))
    edge = obj.modifiers.new("edge", "BEVEL")
    edge.width, edge.segments = thick * 0.35, 2
    apply_all(obj)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    return obj


def rubber(name, color, scratch=0.5):
    mat = material(name, color, 0.55)
    w = Wiring(mat)
    where = w.where("Rest")
    dust = w.calc("MULTIPLY", w.ramp(w.noise(where, 34, 9, 0.7), 0.46, 0.74), scratch)
    w.put(w.shader.inputs["Base Color"], w.blend(dust, color, (0.20, 0.155, 0.105)))
    w.put(w.shader.inputs["Roughness"], w.ramp(w.noise(where, 80, 6), 0.3, 0.7, 0.38, 0.74))
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 700, 4), 0.25, 0.0004))
    return mat


def respirator(head):
    """A half mask, worn for years. It also hides that his lips do not move with the voice."""
    black = rubber("mask", (0.030, 0.032, 0.031))
    metal = material("filter", (0.23, 0.21, 0.18), 0.42, 0.9)
    w = Wiring(metal)
    where = w.where("Rest")
    worn = w.ramp(w.noise(where, 90, 8, 0.7), 0.42, 0.62)
    w.put(w.shader.inputs["Base Color"], w.blend(worn, (0.055, 0.050, 0.042), (0.30, 0.27, 0.22)))
    w.put(w.shader.inputs["Roughness"], w.ramp(w.noise(where, 60, 6), 0.3, 0.7, 0.30, 0.65))
    parts = []

    # The cup: rows of points from the bridge of the nose down under the chin, wrapped around the face.
    mesh = head.data
    tree = BVHTree.FromPolygons([tuple(p) for p in points_of(mesh)], [tuple(p.vertices) for p in mesh.polygons])
    rows, columns = 34, 56
    grid = np.zeros((rows, columns, 3))
    for i in range(rows):
        v = i / (rows - 1)
        z = 1.5625 - 0.1050 * v
        # Outline: narrow on the nose, wide on the cheeks, narrower again at the chin.
        half = 0.0130 + 0.0445 * math.sin(math.pi * min(1, v * 1.02) ** 0.62) ** 0.85 + 0.009 * v
        for k in range(columns):
            u = -1 + 2 * k / (columns - 1)
            x = half * math.sin(u * math.pi / 2)
            hit = tree.ray_cast(Vector((x, -0.4, z)), Vector((0, 1, 0)))[0]
            grid[i, k] = hit if hit else (x, np.nan, z)
    grid[..., 1] = np.where(np.isnan(grid[..., 1]), -0.055, grid[..., 1])
    # A skin stretched over the face: it spans the hollows and touches only nose, cheekbones and chin.
    face = grid[..., 1] - 0.0045
    sheet = face.copy()
    for _ in range(1500):
        sheet[1:-1, 1:-1] = np.minimum(face[1:-1, 1:-1], (sheet[:-2, 1:-1] + sheet[2:, 1:-1] + sheet[1:-1, :-2]
                                                          + sheet[1:-1, 2:]) / 4)
    # The bridge of the nose is still sharp under it.
    for _ in range(60):
        soft_sheet = sheet.copy()
        soft_sheet[1:-1, 1:-1] = (sheet[:-2, 1:-1] + sheet[2:, 1:-1] + sheet[1:-1, :-2] + sheet[1:-1, 2:]) / 4
        sheet = np.minimum(soft_sheet, face + 0.0015)
    grid[..., 1] = sheet
    v = np.linspace(0, 1, rows)[:, None]
    u = np.linspace(-1, 1, columns)[None, :]
    lift = np.sin(np.pi * v) ** 0.7 * np.cos(u * np.pi / 2) ** 0.75
    muzzle = np.exp(-((v - 0.52) / 0.30) ** 2 - (u / 0.48) ** 2)
    grid[..., 1] -= 0.0020 + 0.0045 * lift + 0.010 * muzzle
    # A ridge down the middle and a pressed step around the rim, as moulded rubber has it.
    grid[..., 1] -= 0.0030 * np.exp(-(u / 0.10) ** 2) * soft(v, 0.02, 0.3) * soft(1 - v, 0.25, 0.5)
    border = np.minimum(np.minimum(v, 1 - v) * 1.0, (1 - np.abs(u)) * 0.62)
    grid[..., 1] -= 0.0032 * np.exp(-((border - 0.035) / 0.026) ** 2)
    verts = [tuple(p) for p in grid.reshape(-1, 3)]
    faces = [(i * columns + k, (i + 1) * columns + k, (i + 1) * columns + k + 1, i * columns + k + 1)
             for i in range(rows - 1) for k in range(columns - 1)]
    cup = bpy.data.meshes.new("cup")
    cup.from_pydata(verts, [], faces)
    cup.materials.append(black)
    shell = link(bpy.data.objects.new("cup", cup))
    thick = shell.modifiers.new("thick", "SOLIDIFY")
    thick.thickness, thick.offset = 0.0055, -1
    round_off = shell.modifiers.new("round", "BEVEL")
    round_off.width, round_off.segments, round_off.angle_limit = 0.0016, 3, math.radians(40)
    shell.modifiers.new("fine", "SUBSURF").render_levels = 1
    shell.modifiers["fine"].levels = 1
    apply_all(shell)
    shell.data.polygons.foreach_set("use_smooth", [True] * len(shell.data.polygons))
    parts.append(shell)

    def surface(x, z):
        hit = BVHTree.FromPolygons(verts, faces).ray_cast(Vector((x, -0.4, z)), Vector((0, 1, 0)))
        return hit[0], hit[1] if hit[1].y < 0 else -hit[1]

    # Two filters low on the cheeks and the valve in the middle.
    for way in (-1, 1):
        at, _ = surface(way * 0.0335, 1.5035)
        aim = Vector((way * 0.80, -0.62, -0.20)).normalized()
        parts.append(disc(at - aim * 0.012, aim, [(0, 0.020), (0.018, 0.020), (0.0181, 0.0245), (0.024, 0.0255),
                                                  (0.0245, 0.0235)], black, name="mount"))
        rings = [(0.024, 0.0300)]
        for k in range(5):
            rings += [(0.0255 + 0.0034 * k, 0.0318), (0.0275 + 0.0034 * k, 0.0318), (0.0281 + 0.0034 * k, 0.0303)]
        rings += [(0.0432, 0.0318), (0.0462, 0.0312), (0.0463, 0.0270), (0.0445, 0.0262)]
        parts.append(disc(at - aim * 0.012, aim, rings, metal, sides=56, name="filter"))
        # Slots in the lid of the filter.
        side = aim.orthogonal().normalized()
        up = aim.cross(side)
        for k in range(-3, 4):
            half = math.sqrt(0.0235 ** 2 - (k * 0.0062) ** 2)
            middle = at + aim * 0.0330 + up * k * 0.0062
            parts.append(ribbon([middle - side * half, middle, middle + side * half], [aim] * 3, 0.0024, 0.0012,
                                metal, "slot"))
    at, _ = surface(0, 1.4985)
    aim = Vector((0, -0.92, -0.38)).normalized()
    parts.append(disc(at - aim * 0.006, aim, [(0, 0.0185), (0.010, 0.0185), (0.0118, 0.0170), (0.0119, 0.0135),
                                              (0.0100, 0.0130), (0.0100, 0.0060), (0.0128, 0.0052),
                                              (0.0132, 0.0010)], metal, name="valve"))

    # Straps: from the cup over the cheekbones around the head, found by shooting at the skin from outside.
    def around(heights, start, end, count=40, off=0.0010):
        spots, outs = [], []
        for a in np.linspace(start, end, count):
            z = np.interp(a, *zip(*heights))
            way = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0))
            hit, normal, *_ = tree.ray_cast(Vector((0, -0.02, z)) + way * 0.4, -way)
            if hit:
                spots.append(hit + normal * off)
                outs.append(normal)
        return spots, outs

    webbing = rubber("strap", (0.040, 0.036, 0.030), 0.7)
    for way in (-1, 1):
        for heights in ([(27, 1.531), (52, 1.549), (74, 1.590), (95, 1.604), (130, 1.622), (180, 1.632)],
                        [(27, 1.505), (60, 1.503), (84, 1.507), (110, 1.511), (180, 1.515)]):
            path = [(way * a, z) for a, z in heights]
            spots, outs = around(sorted(path), way * heights[0][0], way * 180)
            parts.append(ribbon(spots, outs, 0.0105, 0.0016, webbing))
    for part in parts[1:]:
        part.select_set(True)
    only(parts[0])
    for part in parts:
        part.select_set(True)
    bpy.ops.object.join()
    mask = bpy.context.object
    mask.name = "mask"
    return mask


# ---------------------------------------------------------------- clothes

def relax(obj, rounds, hold=None, force=0.5):
    """Smooths a mesh: under a jacket nobody has muscles."""
    mesh = obj.data
    edges = np.empty(len(mesh.edges) * 2, dtype=np.int64)
    mesh.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    count = np.bincount(np.concatenate([a, b]), minlength=len(mesh.vertices))[:, None]
    points = points_of(mesh)
    free = np.ones(len(points), dtype=bool) if hold is None else ~hold
    for _ in range(rounds):
        total = np.zeros_like(points)
        np.add.at(total, a, points[b])
        np.add.at(total, b, points[a])
        points[free] += force * (total / count - points)[free]
    write_points(mesh, points)


def rim(mesh):
    """Vertices on open edges."""
    used = np.zeros(len(mesh.edges), dtype=np.int64)
    loops = np.empty(len(mesh.loops), dtype=np.int64)
    mesh.loops.foreach_get("edge_index", loops)
    np.add.at(used, loops, 1)
    open_edges = np.zeros(len(mesh.vertices), dtype=bool)
    for edge in np.nonzero(used == 1)[0]:
        open_edges[list(mesh.edges[edge].vertices)] = True
    return open_edges


def trim(obj, drop):
    """Deletes the faces whose centre passes the test."""
    only(obj)
    mesh = obj.data
    mesh.polygons.foreach_set("select", np.fromiter((drop(p.center) for p in mesh.polygons), dtype=bool))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.mesh.delete(type="FACE")
    bpy.ops.object.mode_set(mode="OBJECT")


def canvas(name, color, stain=(0.045, 0.036, 0.026), weave=1900):
    """Work cloth: woven, washed out at the folds, oil and dust in it."""
    mat = material(name, color, 0.86, Specular_IOR_Level=0.25, Sheen_Weight=0.12)
    w = Wiring(mat)
    where = w.where("Rest")
    faded = w.blend(w.ramp(w.noise(where, 5.5, 7, 0.65), 0.35, 0.70), tuple(c * 0.62 for c in color),
                    tuple(min(1, c * 1.45) for c in color))
    spots = w.ramp(w.noise(where, 9, 9, 0.72), 0.52, 0.66, 0, 0.85)
    dust = w.calc("MULTIPLY", w.ramp(w.noise(where, 26, 8, 0.7), 0.50, 0.72), 0.22)
    tone = w.blend(dust, w.blend(spots, faded, stain), (0.17, 0.13, 0.085))
    w.put(w.shader.inputs["Base Color"], tone)
    threads = w.calc("ADD", w.noise(where, weave, 2, 0.5, (1, 1, 0.12)), w.noise(where, weave, 2, 0.5, (0.12, 0.12, 1)))
    creases = w.bump(w.noise(where, 46, 6, 0.6), 0.35, 0.004)
    w.put(w.shader.inputs["Normal"], w.bump(threads, 0.35, 0.0007, creases))
    return mat


def leather(name, color):
    mat = material(name, color, 0.58)
    w = Wiring(mat)
    where = w.where("Rest")
    worn = w.ramp(w.noise(where, 24, 9, 0.7), 0.44, 0.66)
    tone = w.blend(worn, tuple(c * 0.45 for c in color), tuple(min(1, c * 1.5) for c in color))
    oil = w.ramp(w.noise(where, 13, 7, 0.7), 0.52, 0.64, 0, 0.8)
    w.put(w.shader.inputs["Base Color"], w.blend(oil, tone, (0.022, 0.018, 0.014)))
    w.put(w.shader.inputs["Roughness"], w.ramp(w.noise(where, 40, 6), 0.3, 0.7, 0.40, 0.78))
    grain = w.bump(w.cells(where, 620), 0.45, 0.0006)
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 95, 6, 0.65), 0.55, 0.0022, grain))
    return mat


def garment(body, parts, level, drop, ease, name):
    """Cloth cut after the body, `ease` metres wider than it."""
    cloth = cut_out(body, parts, level, name)
    trim(cloth, drop)
    relax(cloth, 14 * 4 ** (level - 1), rim(cloth.data))
    points, normals = points_of(cloth.data), normals_of(cloth.data)
    give = ease(points) if callable(ease) else np.full(len(points), ease)
    write_points(cloth.data, points + normals * give[:, None])
    return cloth


def skin_matrices(obj, rig):
    """For every vertex the blended bone matrix of the current pose."""
    groups = {g.index: g.name for g in obj.vertex_groups}
    moved = {b.name: np.array(b.matrix @ b.bone.matrix_local.inverted()) for b in rig.pose.bones}
    out = np.zeros((len(obj.data.vertices), 4, 4))
    for v in obj.data.vertices:
        weights = [(moved[groups[g.group]], g.weight) for g in v.groups if groups.get(g.group) in moved]
        total = sum(k for _, k in weights)
        out[v.index] = sum(m * (k / total) for m, k in weights) if total > 1e-6 else np.eye(4)
    return out


def drape(cloths, body, rig, pose, frames=34, settle=16):
    """Lets the clothes fall over the body while it moves into `pose`, and keeps the folds.

    Afterwards the clothes follow the bones again, so small movements around the pose look right.
    """
    scene = bpy.context.scene
    was = scene.frame_start, scene.frame_end
    bust = link(body.copy())
    bust.data = body.data.copy()
    fine = next(m for m in bust.modifiers if m.type == "MULTIRES")
    fine.levels = fine.render_levels = fine.sculpt_levels = 1
    apply_all(bust)
    follow(bust, rig)
    hard = bust.modifiers.new("hard", "COLLISION")
    bust.collision.thickness_outer, bust.collision.cloth_friction = 0.006, 12
    for frame, amount in ((1, 0.0), (frames, 1.0)):
        for name, turn in pose.items():
            bone = rig.pose.bones[name]
            bone.rotation_mode = "QUATERNION"
            turn = turn if isinstance(turn, Quaternion) else turn_of(rig, name, turn)
            bone.rotation_quaternion = Quaternion().slerp(turn, amount)
            bone.keyframe_insert("rotation_quaternion", frame=frame)
    last = frames + settle
    scene.frame_start, scene.frame_end = 1, last
    for cloth, stiff in cloths:
        cloth.vertex_groups.new(name="pin").add([int(i) for i in np.nonzero(rim(cloth.data))[0]], 1.0, "REPLACE")
        follow(cloth, rig)
        sim = cloth.modifiers.new("cloth", "CLOTH")
        rules = sim.settings
        rules.quality, rules.mass, rules.air_damping = 7, 0.35, 2.0
        rules.tension_stiffness = rules.compression_stiffness = 22 * stiff
        rules.shear_stiffness, rules.bending_stiffness = 8 * stiff, 1.6 * stiff
        rules.tension_damping = rules.compression_damping = 12
        rules.vertex_group_mass, rules.shrink_min = "pin", -0.055
        sim.collision_settings.distance_min, sim.collision_settings.collision_quality = 0.004, 3
        sim.point_cache.frame_start, sim.point_cache.frame_end = 1, last
    for frame in range(1, last + 1):
        scene.frame_set(frame)
    shot = bpy.context.evaluated_depsgraph_get()
    for cloth, _ in cloths:
        mesh = cloth.evaluated_get(shot).to_mesh()
        fallen = np.concatenate([points_of(mesh), np.ones((len(mesh.vertices), 1))], axis=1)
        back = np.linalg.inv(skin_matrices(cloth, rig))
        cloth.modifiers.remove(cloth.modifiers["cloth"])
        write_points(cloth.data, np.einsum("nij,nj->ni", back, fallen)[:, :3])
    bpy.data.objects.remove(bust)
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.rotation_quaternion = Quaternion()
    scene.frame_start, scene.frame_end = was
    scene.frame_set(0)


def turn_of(rig, name, turn):
    """A joint's turn in the axes of the body: X nods forward, Y tilts, Z looks to his left. Degrees."""
    rest = rig.data.bones[name].matrix_local.to_3x3()
    x, y, z = (math.radians(a) for a in turn)
    world = Matrix.Rotation(z, 3, "Z") @ Matrix.Rotation(y, 3, "Y") @ Matrix.Rotation(x, 3, "X")
    return (rest.inverted() @ world @ rest).to_quaternion()


def bend(rig, frame, **turns):
    """Keys joints: bend(rig, 12, head=(10, 0, 5), upper_L=(...))."""
    for name, turn in turns.items():
        name = name.replace("_", ".")
        bone = rig.pose.bones[name]
        bone.rotation_mode = "QUATERNION"
        new = turn_of(rig, name, turn)
        new.make_compatible(bone.rotation_quaternion)
        bone.rotation_quaternion = new
        bone.keyframe_insert("rotation_quaternion", frame=frame)


def thicken(obj, thick, fine=1):
    wall = obj.modifiers.new("wall", "SOLIDIFY")
    wall.thickness, wall.offset = thick, 1
    more = obj.modifiers.new("fine", "SUBSURF")
    more.levels = more.render_levels = fine


def neckline(a):
    """Where jacket and collar are sewn together; `a` is the angle from his chin, in radians."""
    front = 0.5 + 0.5 * np.cos(a)
    return np.stack([0.081 * np.sin(a), 0.016 - 0.088 * np.cos(a) - 0.010 * front,
                     1.402 + 0.028 * (1 - front)], axis=-1)


def tailor(jacket):
    """Pulls the cut edges straight: the neck to the collar, the hem to one height."""
    mesh = jacket.data
    points, edge = points_of(mesh), rim(mesh)
    neck = edge & (points[:, 2] > 1.33) & (np.abs(points[:, 0]) < 0.14)
    hem = edge & (points[:, 2] < 0.90) & (np.abs(points[:, 0]) < 0.24)
    points[neck] = neckline(np.arctan2(points[neck, 0], 0.016 - points[neck, 1]))
    points[hem, 2] = 0.846
    write_points(mesh, points)
    relax(jacket, 16, edge)
    sewn = [int(i) for i in np.nonzero(neck)[0]]
    for group in jacket.vertex_groups:
        group.remove(sewn)
    jacket.vertex_groups["chest"].add(sewn, 0.8, "REPLACE")
    jacket.vertex_groups["neck"].add(sewn, 0.2, "REPLACE")


def collar(rig, cloth_mat, trim_mat):
    """The stand-up collar of the portrait, open at the front, with its ochre edge."""
    rows, columns = 9, 72
    verts, faces = [], []
    gap = 13
    edge = []
    for i in range(rows):
        v = i / (rows - 1)
        for k in range(columns):
            a = math.radians(gap + (360 - 2 * gap) * k / (columns - 1))
            front = 0.5 + 0.5 * math.cos(a)
            rx = 0.081 + 0.004 * v - 0.004 * math.sin(math.pi * v)
            ry = 0.088 + 0.006 * v
            z = 1.402 + 0.028 * (1 - front) + v * (0.062 - 0.010 * front) + 0.0025 * math.sin(3 * a + 1)
            y = 0.016 - ry * math.cos(a) - 0.010 * front * (1 - v) + 0.010 * v * (1 - front)
            verts.append((rx * math.sin(a), y, z))
            if i == rows - 1:
                edge.append(verts[-1])
    for i in range(rows - 1):
        for k in range(columns - 1):
            faces.append((i * columns + k, i * columns + k + 1, (i + 1) * columns + k + 1, (i + 1) * columns + k))
    mesh = bpy.data.meshes.new("collar")
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(cloth_mat)
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    band = link(bpy.data.objects.new("collar", mesh))
    thicken(band, 0.0045)
    front = [verts[i * columns] for i in range(rows)]
    back = [verts[i * columns + columns - 1] for i in range(rows)]
    line = front + edge[1:-1] + back[::-1]
    piping = cord(line, 0.0026, trim_mat, "piping")
    for part in (band, piping):
        part.vertex_groups.new(name="chest").add(range(len(part.data.vertices)), 0.8, "REPLACE")
        part.vertex_groups.new(name="neck").add(range(len(part.data.vertices)), 0.2, "REPLACE")
        follow(part, rig)
        part.modifiers.move(len(part.modifiers) - 1, 0)
    return band, piping


def cord(path, radius, mat, name="cord", sides=8):
    path = [Vector(p) for p in path]
    verts, faces = [], []
    for i, p in enumerate(path):
        way = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        side = way.cross(Vector((0.13, 0.21, 0.97))).normalized()
        up = side.cross(way)
        for k in range(sides):
            a = math.tau * k / sides
            verts.append(p + (side * math.cos(a) + up * math.sin(a)) * radius)
    for i in range(len(path) - 1):
        for k in range(sides):
            m = (k + 1) % sides
            faces.append((i * sides + k, i * sides + m, (i + 1) * sides + m, (i + 1) * sides + k))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.materials.append(mat)
    return link(bpy.data.objects.new(name, mesh))


def borrow(obj, jacket, rig):
    """Something that lies on the jacket takes over the bones of the cloth under it. Metal stays stiff."""
    stiff = sum((v.co for v in obj.data.vertices), Vector()) / len(obj.data.vertices) if obj.get("stiff") else None
    points, names = points_of(jacket.data), {g.index: g.name for g in jacket.vertex_groups}
    finder = KDTree(len(points))
    for i, p in enumerate(points):
        finder.insert(p, i)
    finder.balance()
    for v in obj.data.vertices:
        for g in jacket.data.vertices[finder.find(stiff or v.co)[1]].groups:
            name = names[g.group]
            if name != "pin":
                (obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)).add([v.index], g.weight, "REPLACE")
    return follow(obj, rig)


def evened(spots, rounds=4):
    spots = np.array(spots, dtype=float)
    for _ in range(rounds):
        spots[1:-1] = (spots[:-2] + 2 * spots[1:-1] + spots[2:]) / 4
    return spots


def fittings(jacket, rig, cloth_mat, trim_mat):
    """What makes a jacket a dock worker's: ochre edge, harness, pockets, a lamp on the strap."""
    mesh = jacket.data
    tree = BVHTree.FromPolygons([tuple(p) for p in points_of(mesh)], [tuple(p.vertices) for p in mesh.polygons])
    parts = []

    def shot(start, way, lift):
        hit, normal, *_ = tree.ray_cast(Vector(start), Vector(way).normalized())
        if not hit:
            return None, None
        out = normal if normal.dot(hit - Vector((0, 0.01, 1.2))) > 0 else -normal
        return hit + out * lift, out

    # The ochre line down the front.
    line = [spot for u in np.linspace(0, 1, 60)
            if (spot := shot((0.018 + 0.028 * soft(u, 0.0, 0.30), -0.6, 1.400 - 0.52 * u), (0, 1, 0), 0.0030)[0])]
    line = [neckline(0.23) + (0, -0.004, 0.002)] + line
    parts.append(cord(evened(line), 0.0026, trim_mat, "placket"))
    # Harness: over both shoulders and once around the chest.
    webbing = rubber("webbing", (0.062, 0.050, 0.036), 0.8)
    steel = material("buckle", (0.34, 0.31, 0.26), 0.36, 0.95)
    for way in (-1, 1):
        x = way * 0.098
        path = [shot((x, 0.015, 1.24), (0, -math.cos(math.radians(a)), math.sin(math.radians(a))), 0.0066)
                for a in np.linspace(-62, 236, 90)]
        path = [p for p in path if p[0]]
        parts.append(ribbon(evened([p[0] for p in path], 8), evened([p[1] for p in path], 8), 0.036, 0.0026, webbing))
    belt = [shot((0, 0.015, 1.205), (math.sin(math.radians(a)), -math.cos(math.radians(a)), 0), 0.0070)
            for a in np.linspace(-180, 180, 140)]
    # Under the arms there is no cloth to find, only the way into the sleeve.
    belt = [p for p in belt if p[0] and abs(p[0].x) < 0.178]
    parts.append(ribbon(evened([p[0] for p in belt], 8), evened([p[1] for p in belt], 8), 0.034, 0.0026, webbing))
    for x in (-0.098, 0.098, 0.016):
        at, out = shot((x, -0.6, 1.205), (0, 1, 0), 0.0095)
        for wide, high in ((0.050, 0.0042), (0.030, 0.0068)):
            parts.append(ribbon([at + Vector((s * wide / 2, 0, 0)) for s in (-1, 0, 1)], [out] * 3,
                                wide * 0.92, high, steel, "buckle"))
            parts[-1]["stiff"] = True
    # A lamp on his left strap, switched off. Its housing takes the light nicely.
    at, out = shot((0.098, -0.6, 1.305), (0, 1, 0), 0.004)
    parts.append(disc(at, out, [(0, 0.021), (0.020, 0.021), (0.022, 0.024), (0.034, 0.024), (0.036, 0.021), (0.031, 0.019)],
                      rubber("lamp", (0.035, 0.034, 0.032)), name="lamp"))
    parts[-1]["stiff"] = True

    # Two pockets with flaps.
    def patch(x0, x1, z0, z1, lift, name):
        n = 13
        grid = [shot((x0 + (x1 - x0) * k / (n - 1), -0.6, z0 + (z1 - z0) * i / (n - 1)), (0, 1, 0), lift)[0]
                for i in range(n) for k in range(n)]
        if None in grid:
            return
        data = bpy.data.meshes.new(name)
        data.from_pydata(grid, [], [(i * n + k, i * n + k + 1, (i + 1) * n + k + 1, (i + 1) * n + k)
                                    for i in range(n - 1) for k in range(n - 1)])
        data.materials.append(cloth_mat)
        data.polygons.foreach_set("use_smooth", [True] * len(data.polygons))
        piece = link(bpy.data.objects.new(name, data))
        relax(piece, 5)
        wall = piece.modifiers.new("wall", "SOLIDIFY")
        wall.thickness, wall.offset = 0.0048, 1
        edge = piece.modifiers.new("edge", "BEVEL")
        edge.width, edge.segments = 0.0016, 2
        apply_all(piece)
        parts.append(piece)

    for way in (-1, 1):
        patch(way * 0.098 - 0.050, way * 0.098 + 0.050, 1.035, 1.150, 0.0030, "pocket")
        patch(way * 0.098 - 0.053, way * 0.098 + 0.053, 1.122, 1.160, 0.0085, "flap")
    return [borrow(part, jacket, rig) for part in parts]


def scarf(body, rig):
    """A greasy cloth around the neck. It closes the gap between the collar and his throat."""
    mesh = body.data
    tree = BVHTree.FromPolygons([tuple(p) for p in points_of(mesh)], [tuple(p.vertices) for p in mesh.polygons])
    rows, columns = 16, 96
    verts = []
    for i in range(rows):
        v = i / (rows - 1)
        for k in range(columns):
            a = math.tau * k / columns
            z = 1.378 + 0.074 * v + 0.020 * v * (0.5 - 0.5 * math.cos(a)) + 0.004 * math.sin(2 * a + 5 * v)
            way = Vector((math.sin(a), -math.cos(a), 0))
            hit = tree.ray_cast(Vector((0, 0.010, z)), way)[0]
            reach = min(0.074, (hit - Vector((0, 0.010, z))).length if hit else 0.060)
            puff = 0.007 + 0.010 * math.sin(math.pi * v) + 0.0030 * math.sin(9 * v + 2.2 * math.sin(a + 0.6) + 3 * a)
            verts.append(Vector((0, 0.010, z)) + way * (reach + puff))
    faces = [(i * columns + k, i * columns + (k + 1) % columns, (i + 1) * columns + (k + 1) % columns, (i + 1) * columns + k)
             for i in range(rows - 1) for k in range(columns)]
    data = bpy.data.meshes.new("scarf")
    data.from_pydata(verts, [], faces)
    data.materials.append(canvas("scarf", (0.060, 0.046, 0.038)))
    data.polygons.foreach_set("use_smooth", [True] * len(data.polygons))
    band = link(bpy.data.objects.new("scarf", data))
    relax(band, 3)
    band.vertex_groups.new(name="chest").add(range(len(verts)), 0.4, "REPLACE")
    band.vertex_groups.new(name="neck").add(range(len(verts)), 0.6, "REPLACE")
    follow(band, rig)
    thicken(band, 0.003)
    return band


def hand_axes(rig, side):
    """Direction of the fingers, of the palm and across the hand, as the body was sculpted."""
    bone = rig.data.bones
    root, mid, tip = (bone[f"middle{k}.{side}"].head_local for k in (1, 2, 3))
    along = (root - bone[f"hand.{side}"].head_local).normalized()
    across = (bone[f"index1.{side}"].head_local - bone[f"little1.{side}"].head_local).normalized()
    across = (across - along * across.dot(along)).normalized()
    palm = along.cross(across)
    if palm.dot((tip - mid).normalized() - (mid - root).normalized()) < 0:
        palm = -palm
    return along, palm, across


def finger_part(k, finger, *joints):
    """Face sets of a finger on side k; joint 3 is the nail."""
    sets = FINGERS[finger][k]
    return {sets[2] + 1 if n == 3 else sets[n] for n in joints}


def old_skin():
    """The hands of a man who has repaired ships for forty years: knuckles, folds, oil that no soap reaches."""
    mat = material("hand", (0.36, 0.20, 0.135), 0.5, Subsurface_Weight=0.10, Subsurface_Scale=0.004)
    mat.node_tree.nodes["Principled BSDF"].inputs["Subsurface Radius"].default_value = (1.0, 0.32, 0.18)
    w = Wiring(mat)
    where, nail, fold = w.where("Rest"), w.attribute("nail"), w.attribute("fold")
    tone = w.blend(w.ramp(w.noise(where, 46, 6), 0.35, 0.70), (0.27, 0.145, 0.095), (0.42, 0.245, 0.170))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("red"), 0.60), tone, (0.40, 0.135, 0.090))
    tone = w.blend(w.calc("MULTIPLY", w.ramp(w.noise(where, 150, 3), 0.62, 0.70), 0.40), tone, (0.17, 0.085, 0.055))
    # Fine lines that hold the dirt, deeper over the joints.
    ripple = w.calc("SINE", w.calc("ADD", w.calc("MULTIPLY", w.attribute("along"), 3300.0),
                                   w.calc("MULTIPLY", w.noise(where, 210, 4), 15.0)))
    grooves = w.calc("MULTIPLY", w.ramp(ripple, 0.25, 1.0), w.calc("MULTIPLY", fold, w.ramp(w.noise(where, 170, 4), 0.34, 0.62)))
    grid = w.ramp(w.cells(where, 640, "DISTANCE_TO_EDGE"), 0.0, 0.10, 1.0, 0.0)
    grime = w.calc("MAXIMUM", w.calc("MULTIPLY", w.ramp(w.noise(where, 42, 9, 0.70), 0.44, 0.68), 0.62),
                   w.calc("MAXIMUM", w.calc("MULTIPLY", grooves, 0.60), w.calc("MULTIPLY", w.attribute("dark"), 0.80)))
    grime = w.calc("MAXIMUM", grime, w.calc("MULTIPLY", grid, w.ramp(w.noise(where, 27, 6), 0.42, 0.62, 0.03, 0.34)))
    tone = w.blend(grime, tone, (0.040, 0.027, 0.020))
    horn = w.blend(w.ramp(w.noise(where, 210, 5, 0.6, (1, 1, 0.15)), 0.35, 0.7), (0.33, 0.190, 0.125), (0.43, 0.275, 0.190))
    horn = w.blend(w.calc("MULTIPLY", w.attribute("dark"), 0.95), horn, (0.030, 0.021, 0.016))
    w.put(w.shader.inputs["Base Color"], w.blend(nail, tone, horn))
    w.put(w.shader.inputs["Roughness"], w.calc("SUBTRACT", w.ramp(w.noise(where, 70, 5), 0.3, 0.7, 0.40, 0.66), w.calc("MULTIPLY", nail, 0.22)))
    lines = w.bump(w.calc("MULTIPLY", grid, w.calc("SUBTRACT", 1.0, nail)), 0.30, -0.0004)
    w.put(w.shader.inputs["Normal"], w.bump(w.calc("MULTIPLY", grooves, w.calc("SUBTRACT", 1.0, nail)), 0.60, -0.0007, lines))
    return mat


def bare_hand(body, rig, k, side):
    """The sculpted hand with its nails. What the glove covers is left out."""
    fingers = {part for finger in FINGERS for part in finger_part(k, finger, 0, 1, 2, 3)}
    hand = cut_out(body, {HAND[k]} | fingers, 3, f"hand.{side}")
    mesh, bones = hand.data, rig.data.bones
    points, normals, ids = points_of(mesh), normals_of(mesh), part_ids(mesh)
    _, palm, _ = (np.array(axis) for axis in hand_axes(rig, side))
    # A nail is its own face set. Its edge is where the dirt sits.
    nails = {part for finger in FINGERS for part in finger_part(k, finger, 3)}
    faces, hits = np.zeros(len(points)), np.zeros(len(points))
    for polygon in mesh.polygons:
        for i in polygon.vertices:
            faces[i] += 1
            hits[i] += ids[polygon.index] in nails
    nail = hits / np.maximum(faces, 1)
    dirt = np.where((nail > 0) & (nail < 1), 0.30, 0.0)
    for finger in FINGERS:
        bone = bones[f"{finger}3.{side}"]
        way = np.array((bone.tail_local - bone.head_local).normalized())
        mine = (nail > 0) & (np.linalg.norm(points - np.array(bone.tail_local), axis=1) < 0.022)
        reach = points[mine] @ way
        dirt[mine] = np.maximum(dirt[mine], soft(reach, reach.max() - 0.0022, reach.max() - 0.0006))
    edges = np.empty(len(mesh.edges) * 2, dtype=np.int64)
    mesh.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    for _ in range(2):
        spread = dirt.copy()
        np.maximum.at(spread, a, dirt[b] * 0.45)
        np.maximum.at(spread, b, dirt[a] * 0.45)
        dirt = spread
    fold, along, red = np.zeros(len(points)), np.zeros(len(points)), np.zeros(len(points))
    back = soft(-(normals @ palm), -0.35, 0.35)
    for finger, sets in FINGERS.items():
        own = np.zeros(len(points), dtype=bool)
        for polygon in mesh.polygons:
            if ids[polygon.index] in {*sets[k], sets[k][2] + 1}:
                own[list(polygon.vertices)] = True
        for n, reach in ((2, 0.0058), (3, 0.0034)):
            bone = bones[f"{finger}{n}.{side}"]
            way = np.array((bone.tail_local - bone.head_local).normalized())
            s = (points - np.array(bone.head_local)) @ way
            near = np.exp(-(s / reach) ** 2) * own
            closer = near * (0.15 + 0.85 * back) > fold
            fold[closer], along[closer] = (near * (0.15 + 0.85 * back))[closer], s[closer]
            red = np.maximum(red, near * back)
        knuckle = np.array(bones[f"{finger}1.{side}"].head_local) - palm * 0.010
        red = np.maximum(red, 0.8 * back * np.exp(-(np.linalg.norm(points - knuckle, axis=1) / 0.011) ** 2))
    # Joints of an old hand are thicker than the bones between them.
    write_points(mesh, points + normals * (0.0009 * fold * (1 - np.minimum(1, 3 * nail)))[:, None])
    for name, values in (("nail", soft(nail, 0.2, 0.9)), ("dark", dirt), ("fold", fold), ("along", along), ("red", red)):
        mesh.attributes.new(name, "FLOAT", "POINT").data.foreach_set("value", values)
    covered = glove_reach(rig, k, side)
    trim(hand, lambda c: covered(np.array(c)) < -0.007)
    return hand


def glove_reach(rig, k, side):
    """How far a place is beyond the edge of the fingerless glove, in metres; inside it is negative."""
    bones, cuts = rig.data.bones, []
    for finger, share in (("thumb", 0.30), ("index", 0.70), ("middle", 0.66), ("ring", 0.68), ("little", 0.72)):
        bone = bones[f"{finger}{2 if finger == 'thumb' else 1}.{side}"]
        a, b = np.array(bone.head_local), np.array(bone.tail_local)
        way = (b - a) / np.linalg.norm(b - a)
        cuts.append((a + (b - a) * share, way, a))

    def beyond(p):
        # The nearest finger decides.
        best, far = 9.0, 0.0
        for at, way, root in cuts:
            s = (p - root) @ way
            d = np.linalg.norm(p - root - way * np.clip(s, -0.01, 0.12))
            if d < best:
                best, far = d, (p - at) @ way
        return far
    return beyond


def gloves(body, rig):
    """Fingerless gloves of thick leather, resewn more than once, and the leather cuff over the sleeve."""
    hide = leather("glove", (0.115, 0.062, 0.030))
    w = Wiring(hide)
    # Dark sweat at the edges, a row of stitches behind every hem.
    old = w.shader.inputs["Base Color"].links[0].from_socket
    hem, across = w.attribute("hem"), w.attribute("turn")
    row = w.calc("MULTIPLY", w.ramp(w.calc("ABSOLUTE", w.calc("SUBTRACT", hem, 0.0042)), 0.0003, 0.0007, 1.0, 0.0),
                 w.ramp(w.calc("SINE", w.calc("MULTIPLY", across, 2700.0)), -0.15, 0.25))
    tone = w.blend(w.ramp(hem, 0.0, 0.0030, 0.80, 0.0), old, (0.028, 0.017, 0.010))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("pad"), 0.55), tone, (0.040, 0.026, 0.017))
    w.put(w.shader.inputs["Base Color"], w.blend(w.calc("MULTIPLY", row, 0.85), tone, (0.33, 0.235, 0.120)))
    w.put(w.shader.inputs["Normal"], w.bump(row, 0.7, 0.0006, w.shader.inputs["Normal"].links[0].from_socket))
    steel = material("glove buckle", (0.34, 0.31, 0.26), 0.36, 0.95)
    band = leather("glove strap", (0.070, 0.040, 0.022))
    pair = []
    for k, side in enumerate(SIDES):
        parts = {HAND[k], LOWER_ARM[k]} | {part for finger in FINGERS for part in finger_part(k, finger, 0, 1 if finger == "thumb" else 0)}
        glove = cut_out(body, parts, 3, f"glove.{side}")
        beyond = glove_reach(rig, k, side)
        arm = rig.data.bones[f"lower.{side}"]
        up = (arm.head_local - arm.tail_local).normalized()
        start = arm.tail_local.copy()
        trim(glove, lambda c: (c - start).dot(up) > 0.075 or beyond(np.array(c)) > 0)
        mesh, bones = glove.data, rig.data.bones
        edge = rim(mesh)
        relax(glove, 10, edge)
        relax(glove, 3)
        points, normals = points_of(mesh), normals_of(mesh)
        along, palm, across = (np.array(axis) for axis in hand_axes(rig, side))
        wrist = np.array(start)
        rel = points - wrist
        height = rel @ np.array(up)
        finder, hems = KDTree(int(edge.sum())), np.nonzero(edge)[0]
        for i in hems:
            finder.insert(points[i], int(i))
        finder.balance()
        far = np.array([finder.find(p)[2] for p in points])
        back = soft(-(normals @ palm), 0.0, 0.5)
        pad = np.zeros(len(points))
        for finger in ("index", "middle", "ring", "little"):
            d = points - np.array(bones[f"{finger}1.{side}"].head_local)
            d = d - palm * (d @ palm)[:, None]
            pad = np.maximum(pad, back * soft(0.0098 - np.linalg.norm(d, axis=1), 0.0, 0.0022))
        # Thick leather: it does not follow every tendon, the hem is folded over, pads sit on the knuckles.
        lift = 0.0018 + 0.0010 * np.exp(-((far - 0.0016) / 0.0016) ** 2) + 0.0017 * pad + 0.0022 * soft(height, 0.0, 0.06) \
            - 0.0012 * np.exp(-((height - 0.012) / 0.011) ** 2)
        write_points(mesh, points + normals * lift[:, None])
        for name, values in (("hem", far), ("pad", pad), ("turn", rel @ across + 0.6 * (rel @ palm))):
            mesh.attributes.new(name, "FLOAT", "POINT").data.foreach_set("value", values)
        mesh.materials.append(hide)
        # A strap holds it together at the wrist.
        tree = BVHTree.FromPolygons([tuple(p) for p in points_of(mesh)], [tuple(p.vertices) for p in mesh.polygons])
        middle = Vector(wrist) + up * 0.012
        ring, outs = [], []
        for a in np.linspace(0, math.tau, 61):
            way = Vector(across * math.cos(a) - palm * math.sin(a))
            way = (way - up * way.dot(up)).normalized()
            hit = tree.ray_cast(middle, way)[0]
            ring.append(hit + way * 0.0006)
            outs.append(way)
        follow(glove, rig)
        wall = glove.modifiers.new("wall", "SOLIDIFY")
        wall.thickness, wall.offset = 0.0016, -1
        strap = ribbon(evened(ring), outs, 0.020, 0.0024, band, "strap")
        top = [i for i in range(61) if 11 <= i <= 19]
        clasp = ribbon([ring[i] + outs[i] * 0.0016 for i in top], [outs[i] for i in top], 0.027, 0.0026, steel, "clasp")
        for piece in (strap, clasp):
            follow(piece, rig, f"lower.{side}")
        pair += [glove, strap, clasp]
    return pair


def hands(body, rig):
    flesh = old_skin()
    for k, side in enumerate(SIDES):
        hand = bare_hand(body, rig, k, side)
        hand.data.materials.append(flesh)
        follow(hand, rig)
    gloves(body, rig)
    for obj in bpy.context.scene.collection.objects:
        if obj.name.startswith(("hand.", "glove.")):
            obj.modifiers["bones"].use_deform_preserve_volume = True


def dress(body, rig, pose, level=2, legs=False):
    """Jacket, collar, gloves and, for wide shots, trousers and boots, draped for one pose."""
    olive, ochre = canvas("jacket", (0.040, 0.041, 0.032)), canvas("trim", (0.34, 0.180, 0.040))
    ease = lambda p: 0.017 + 0.013 * soft(1.30 - p[:, 2], 0, 0.25)
    jacket = garment(body, {TORSO, BELLY, HIPS, *UPPER_ARM, *LOWER_ARM}, level,
                     lambda c: (c.z > 1.36 and (c.x / 0.088) ** 2 + ((c.y - 0.016) / 0.096) ** 2 < 1)
                     or (c.z < 0.845 and abs(c.x) < 0.24), ease, "jacket")
    tailor(jacket)
    jacket.data.materials.append(olive)
    cloths = [(jacket, 1.5)]
    if legs:
        trousers = garment(body, {BELLY, HIPS, *THIGH, *SHIN}, level, lambda c: c.z > 0.985 or c.z < 0.13,
                           lambda p: 0.022 + 0.010 * soft(0.80 - p[:, 2], 0, 0.3), "trousers")
        trousers.data.materials.append(canvas("trousers", (0.022, 0.022, 0.020)))
        cloths.append((trousers, 1.2))
    drape(cloths, body, rig, pose)
    for cloth, _ in cloths:
        thicken(cloth, 0.0028)
    collar(rig, olive, ochre)
    fittings(jacket, rig, olive, ochre)
    scarf(body, rig)
    hands(body, rig)
    if legs:
        boots(body, rig)
    return jacket


def boots(body, rig):
    mat = leather("boot", (0.060, 0.045, 0.032))
    for k, side in enumerate(SIDES):
        toes = {part for part in range(25, 64)}
        boot = cut_out(body, {FOOT[k], SHIN[k]} | toes, 1, f"boot.{side}")
        way = -1 if side == "R" else 1
        trim(boot, lambda c: c.x * way < 0 or c.z > 0.27)
        relax(boot, 60, rim(boot.data))
        write_points(boot.data, points_of(boot.data) + normals_of(boot.data) * 0.012)
        boot.data.materials.append(mat)
        follow(boot, rig)
        thicken(boot, 0.004)


def build_head(body, rig):
    head = cut_out(body, HEAD | {TORSO}, 3, "head")
    # Of the chest only the throat is needed, the rest is under the jacket.
    points = points_of(head.data)
    only(head)
    low = np.fromiter((points[p.vertices[0]][2] < 1.345 for p in head.data.polygons), dtype=bool)
    head.data.polygons.foreach_set("select", low)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.mesh.delete(type="FACE")
    bpy.ops.object.mode_set(mode="OBJECT")
    tree = age(head)
    head.data.materials.append(skin())
    for tuft in grow_hair(head, tree):
        hang(tuft, rig, "head")
    follow(respirator(head), rig, "head")
    lids(head)
    follow(head, rig)
    return head, eyes(rig)


# ---------------------------------------------------------------- acting

class Actor:
    """Voss on set. Positions in here are his own: he stands at the origin and looks along -Y."""

    def __init__(self, root, rig, parts):
        self.root, self.rig, self.parts = root, rig, parts
        self.head = next(p for p in parts if p.name.startswith("head"))
        self.eyes = sorted((p for p in parts if p.name in ("eye.R", "eye.L")), key=lambda p: p.name)
        self.lashes = next(p for p in parts if p.name.startswith("lashes"))
        self.mask = next(p for p in parts if p.name.startswith("mask"))
        self.turns, self.lid = {}, {}
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.hold = {side: hand_axes(rig, side) for side in SIDES}

    def inside(self, point):
        """A place on set (Blender coordinates) as he sees it."""
        return self.root.matrix_basis.inverted() @ Vector(point)

    def _frame(self, name, basis):
        parent = self.rig.data.bones[name].parent
        if not parent:
            return self.rest[name] @ basis.get(name, Quaternion()).to_matrix().to_4x4()
        return self._before(name, basis) @ basis.get(name, Quaternion()).to_matrix().to_4x4()

    def _before(self, name, basis):
        parent = self.rig.data.bones[name].parent.name
        return self._frame(parent, basis) @ self.rest[parent].inverted() @ self.rest[name]

    def pose(self, frame, hands=None, grip=None, gaze=None, **turns):
        """Keys a pose. `turns` as in bend(), they stay until changed. `hands` puts a wrist somewhere:
        side: (wrist, direction of the fingers, direction of the palm, elbow hint). `grip` closes the
        fingers, side: 0 to 1, (fingers, thumb) or (fingers, thumb, index). `gaze` is the point he looks at."""
        self.turns.update({name.replace("_", "."): turn for name, turn in turns.items()})
        basis = {name: turn_of(self.rig, name, turn) for name, turn in self.turns.items()}
        for side, wish in (hands or {}).items():
            self._reach(side, basis, *wish)
        for side, close in (grip or {}).items():
            self._grip(side, basis, *(close if isinstance(close, tuple) else (close, close)))
        for name, turn in basis.items():
            bone = self.rig.pose.bones[name]
            bone.rotation_mode = "QUATERNION"
            turn.make_compatible(bone.rotation_quaternion)
            bone.rotation_quaternion = turn
            bone.keyframe_insert("rotation_quaternion", frame=frame)
        if gaze is not None:
            to_head = self.rest["head"] @ self._frame("head", basis).inverted()
            target = to_head @ Vector(gaze)
            for way, ball in zip((-1, 1), self.eyes):
                aim = (target - Vector((way * EYE[0], EYE[1] + 0.0115, EYE[2]))).normalized()
                turn = Vector((0, -1, 0)).rotation_difference(aim)
                turn = Quaternion(turn.axis, min(turn.angle, math.radians(27))) if turn.angle > 1e-5 else turn
                turn.make_compatible(ball.rotation_quaternion)
                ball.rotation_quaternion = turn
                ball.keyframe_insert("rotation_quaternion", frame=frame)
            # The upper lid follows the eye down, or white would show above it.
            down = math.degrees(math.asin(max(-1.0, min(1.0, -(target - Vector((0, EYE[1], EYE[2]))).normalized().z))))
            self.lid[frame] = float(0.46 * soft(down, 3.0, 30.0))
            self._lids(frame, self.lid[frame])
        return basis

    def _lids(self, frame, shut):
        key = self.head.data.shape_keys.key_blocks["blink"]
        key.value = shut
        key.keyframe_insert("value", frame=frame)
        self.lashes.location = (0, 0.0015 * shut, -0.0085 * shut)
        self.lashes.keyframe_insert("location", frame=frame)

    def _reach(self, side, basis, wrist, fingers, palm, elbow=None):
        way = -1 if side == "R" else 1
        upper, lower, hand = f"upper.{side}", f"lower.{side}", f"hand.{side}"
        wrist = Vector(wrist)
        before = self._before(upper, basis)
        shoulder = before.translation
        a = (self.rest[lower].translation - self.rest[upper].translation).length
        b = (self.rest[hand].translation - self.rest[lower].translation).length
        line = wrist - shoulder
        far = min(line.length, (a + b) * 0.995)
        line.normalize()
        wrist = shoulder + line * far
        hint = Vector(elbow) if elbow else Vector((way * 0.45, 0.25, -0.75))
        out = (hint - line * hint.dot(line)).normalized()
        along = (a * a - b * b + far * far) / (2 * far)
        bend_at = shoulder + line * along + out * math.sqrt(max(0.0, a * a - along * along))
        basis[upper] = self._point(before, bend_at - shoulder)
        before = self._before(lower, basis)
        basis[lower] = self._point(before, wrist - before.translation)
        # The wanted hand, then half of its twist goes into the forearm.
        rest_along, rest_palm, _ = self.hold[side]
        want = self._axes(Vector(fingers), Vector(palm)) @ self._axes(rest_along, rest_palm).transposed()
        want = want @ self.rest[hand].to_3x3()
        for share in (0.62, 0.0):
            before = self._before(hand, basis).to_3x3()
            basis[hand] = (before.inverted() @ want).to_quaternion()
            if share:
                twist = 2 * math.atan2(basis[hand].y, basis[hand].w)
                twist = (twist + math.pi) % math.tau - math.pi
                basis[lower] = basis[lower] @ Quaternion((0, 1, 0), twist * share)

    def wield(self, side, beam, fingers):
        """Hand directions so that something held in the fist points along `beam`, thumb first."""
        along, palm, across = self.hold[side]
        beam, fingers = Vector(beam).normalized(), Vector(fingers)
        fingers = (fingers - beam * fingers.dot(beam)).normalized()
        out = beam.cross(fingers)
        return tuple(fingers), tuple(out if across.cross(along).dot(palm) > 0 else -out)

    def facing(self, side):
        """1 where the third axis of `carry` leaves the palm, -1 in the hand where it runs into it."""
        along, palm, across = self.hold[side]
        return 1 if across.cross(along).dot(palm) > 0 else -1

    def carry(self, obj, side, at=(0, 0, 0), aim=None):
        """Puts something into a hand. Its own axes there: X to the thumb side, Y to the fingertips, Z out of
        the palm; the origin is the middle of the fist. `aim` turns the -Z of a lamp into a direction."""
        along, palm, across = self.hold[side]
        # Not a mirror image in the other hand: the third axis follows from the first two.
        third = across.cross(along)
        space = Matrix((across, along, third)).transposed().to_4x4()
        flip = self.facing(side)
        middle = self.rest[f"hand.{side}"].translation + along * 0.088 + palm * 0.034
        space = Matrix.Translation(middle) @ space @ Matrix.Translation((at[0], at[1], at[2] * flip))
        if aim:
            space = space @ Vector((aim[0], aim[1], aim[2] * flip)).to_track_quat("-Z", "Y").to_matrix().to_4x4()
        obj.parent = self.root
        obj.rotation_mode = "QUATERNION"
        obj.matrix_basis = space
        return hang(obj, self.rig, f"hand.{side}")

    @staticmethod
    def _axes(along, palm):
        along = along.normalized()
        palm = (palm - along * palm.dot(along)).normalized()
        return Matrix((along, palm, along.cross(palm))).transposed()

    @staticmethod
    def _point(before, way):
        """The smallest turn that lets a bone point along `way`."""
        space = before.to_3x3()
        return Vector((0, 1, 0)).rotation_difference((space.inverted() @ way).normalized())

    def fingertip(self, side, grip, finger="pinch"):
        """Where a fingertip is with this grip, seen from the wrist: (along, palm, across). `pinch` is the
        middle between thumb and index finger."""
        if finger == "pinch":
            return (self.fingertip(side, grip, "index") + self.fingertip(side, grip, "thumb")) / 2
        basis = {}
        self._grip(side, basis, *grip)
        bone = self.rig.data.bones[f"{finger}3.{side}"]
        tip = self._frame(bone.name, basis) @ Vector((0, bone.length, 0)) - self.rest[f"hand.{side}"].translation
        return Vector([tip.dot(axis) for axis in self.hold[side]])

    def touch(self, side, point, fingers, palm, grip, finger="pinch"):
        """Wrist, fingers and palm (nine numbers) for a hand whose fingertip has to be at `point`."""
        fingers, palm = Vector(fingers).normalized(), Vector(palm)
        palm = (palm - fingers * palm.dot(fingers)).normalized()
        along, inner, across = self.hold[side]
        third = fingers.cross(palm) if along.cross(inner).dot(across) > 0 else palm.cross(fingers)
        a, b, c = self.fingertip(side, grip, finger)
        return (*(Vector(point) - fingers * a - palm * b - third * c), *fingers, *palm)

    def _grip(self, side, basis, close, thumb, index=None, over=0.0, spread=None):
        """`over` lays the thumb across the palm, `spread` is 1 for the open hand as it was sculpted, 0 for closed ranks."""
        along, palm, across = self.hold[side]
        axis = across if across.cross(along).dot(palm) > 0 else -across
        bone = self.rig.data.bones
        fan = 1 - 0.85 * min(1.0, 1.6 * close) if spread is None else spread
        flat = lambda way: (way - palm * way.dot(palm)).normalized()
        lead = flat(bone[f"middle1.{side}"].tail_local - bone[f"middle1.{side}"].head_local)
        for finger, more in (("index", 0.92), ("middle", 1.0), ("ring", 1.04), ("little", 1.08)):
            bent = index if finger == "index" and index is not None else close
            for k, reach in ((1, 66), (2, 84), (3, 46)):
                basis[f"{finger}{k}.{side}"] = self._about(f"{finger}{k}.{side}", axis, reach * bent * more)
            # Closing fingers move together: before it bends, the finger turns towards the middle one.
            way = flat(bone[f"{finger}1.{side}"].tail_local - bone[f"{finger}1.{side}"].head_local)
            aside = math.degrees(math.atan2(way.cross(lead).dot(palm), way.dot(lead))) * (1 - fan) * 0.8
            basis[f"{finger}1.{side}"] = basis[f"{finger}1.{side}"] @ self._about(f"{finger}1.{side}", palm, aside)
        way = (bone[f"thumb2.{side}"].head_local - bone[f"thumb1.{side}"].head_local).normalized()
        toward = bone[f"middle1.{side}"].head_local + palm * 0.035 - bone[f"thumb1.{side}"].head_local
        axis = way.cross(toward).normalized()
        for k, reach in ((1, 34), (2, 30), (3, 38)):
            basis[f"thumb{k}.{side}"] = self._about(f"thumb{k}.{side}", axis, reach * thumb)
        if over:
            turn = along if across.cross(along).dot(palm) > 0 else -along
            basis[f"thumb1.{side}"] = self._about(f"thumb1.{side}", turn, 42 * over) @ basis[f"thumb1.{side}"]

    def _about(self, name, axis, degrees):
        rest = self.rest[name].to_3x3()
        return (rest.inverted() @ Matrix.Rotation(math.radians(degrees), 3, axis) @ rest).to_quaternion()

    def blink(self, frame, shut=2, hold=1, wide=0.0):
        """One blink; `wide` is how far the lids stay down in between (0 open, 1 closed)."""
        wide = max(wide, self.lid.get(frame, 0.0))
        for f, u in ((frame - shut, wide), (frame - 1, max(wide, 0.55)), *((frame + k, 1.0) for k in range(hold + 1)), (frame + hold + 1, max(wide, 0.62)),
                     (frame + hold + 2, max(wide, 0.28)), (frame + hold + shut + 2, wide)):
            self._lids(f, float(u))

    def speak(self, frames):
        """The mask moves with the jaw under it: {frame: loudness 0 to 1}."""
        for f, u in frames.items():
            self.mask.location = (0, -0.0006 * u, -0.0030 * u)
            self.mask.keyframe_insert("location", frame=f)


def actor(name, pose, hands=None, grip=None, legs=False, level=2):
    """Voss, dressed for one pose. The clothes are simulated once and kept in .tmp."""
    recipe = repr((sorted(pose.items()), sorted((hands or {}).items()), sorted((grip or {}).items()), legs, level))
    # Only what shapes him counts, not how he acts.
    tailoring = Path(__file__).read_text(encoding="utf-8").split("# ---------------------------------------------------------------- acting")[0]
    stamp = hashlib.sha256((tailoring + recipe).encode()).hexdigest()[:12]
    store = STORE / f"voss-{name}-{stamp}.blend"
    if not store.is_file():
        present = {o.name for o in bpy.context.scene.collection.objects}
        body = load_body()
        rig = bones_for(body)
        build_head(body, rig)
        draft = Actor(None, rig, [o for o in bpy.context.scene.collection.objects if o.name not in present])
        draft.pose(0, hands, grip, **pose)
        turns = {b.name: b.rotation_quaternion.copy() for b in rig.pose.bones if b.rotation_mode == "QUATERNION"}
        rig.animation_data_clear()
        for bone in rig.pose.bones:
            bone.rotation_quaternion = Quaternion()
        dress(body, rig, turns, level, legs)
        bpy.data.objects.remove(body)
        for old in STORE.glob(f"voss-{name}-*.blend"):
            old.unlink()
        chosen = {o for o in bpy.context.scene.collection.objects if o.name not in present}
        partial = store.with_suffix(".part.blend")
        bpy.data.libraries.write(str(partial), chosen, compress=False)
        partial.replace(store)
        for obj in chosen:
            bpy.data.objects.remove(obj)
    with bpy.data.libraries.load(str(store), link=False) as (there, wanted):
        wanted.objects = list(there.objects)
    parts = [link(o) for o in wanted.objects]
    rig = next(o for o in parts if o.type == "ARMATURE")
    root = link(bpy.data.objects.new("voss", None))
    root.rotation_mode = "QUATERNION"
    for part in parts:
        if part.parent is None:
            part.parent = root
    he = Actor(root, rig, parts)
    he.pose(0, hands, grip, **pose)
    return he
