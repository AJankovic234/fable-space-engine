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

import arms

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
    mesh, ids, pads = body.data, part_ids(body.data), {}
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
        # An arm turns along its whole length: one half of each part follows the joint above it, one the joint below.
        joints[f"upper.{side}"] = (shoulder, shoulder.lerp(elbow, 0.48), f"collar.{side}")
        joints[f"bicep.{side}"] = (shoulder.lerp(elbow, 0.48), elbow, f"upper.{side}")
        joints[f"lower.{side}"] = (elbow, elbow.lerp(wrist, 0.50), f"bicep.{side}")
        joints[f"twist.{side}"] = (elbow.lerp(wrist, 0.50), wrist, f"lower.{side}")
        joints[f"hand.{side}"] = (wrist, wrist.lerp(palm, 0.8), f"twist.{side}")
        for finger, sets in FINGERS.items():
            a, b, c = sets[k]
            root, mid, tip = (seam(mesh, ids, HAND[k], a), seam(mesh, ids, a, b), seam(mesh, ids, b, c))
            if finger == "thumb":
                # The thumb swings from the wrist, with the ball of the hand on it.
                along = (palm - wrist).normalized()
                aside = mid - wrist - along * (mid - wrist).dot(along)
                root = wrist + along * 0.014 + aside * 0.46
            else:
                # A finger bends at its knuckle, not where it leaves the hand.
                root = root - (mid - root).normalized() * 0.017
            # The last link runs through the middle of the fingertip. Its nail tells which way the finger closes.
            flesh, nail = centre(mesh, ids, c), centre(mesh, ids, c + 1)
            last = {i for p in mesh.polygons if ids[p.index] in (c, c + 1) for i in p.vertices}
            ahead = (flesh.lerp(nail, 0.3) - tip).normalized()
            end = tip + ahead * max((mesh.vertices[i].co - tip).dot(ahead) for i in last)
            pads[k, finger] = flesh - nail
            joints[f"{finger}1.{side}"] = (root, mid, f"hand.{side}")
            joints[f"{finger}2.{side}"] = (mid, tip, f"{finger}1.{side}")
            joints[f"{finger}3.{side}"] = (tip, end, f"{finger}2.{side}")
        # The four fingers close towards the palm, the sculpted nails sit a little askew.
        along, across = (joints[f"{one}1.{side}"][0] - other for one, other in (("middle", wrist), ("index", joints[f"little1.{side}"][0])))
        inner = along.cross(across).normalized() * way
        for finger in FINGERS:
            if finger != "thumb":
                pads[k, finger] = inner * 0.75 + pads[k, finger].normalized() * 0.25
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
    # The Z axis of a finger bone comes out of its pad, so every joint closes about its own X axis.
    for (k, finger), pad in pads.items():
        for n in (1, 2, 3):
            frame.edit_bones[f"{finger}{n}.{SIDES[k]}"].align_roll(pad)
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
        fold(wave, (0.0011, 0.0014, 0.0012, 0.0007)[k], 0.0015, lip=0.55)
        # Between the long folds lie short ones, some only on one side.
        for x0, x1 in ((-0.041, -0.016), (0.008, 0.036)) if k % 2 else ((-0.020, 0.012),):
            fold([(x, z + 0.0046 + 0.05 * abs(x) + dice.normal(0, 0.0005)) for x in np.linspace(x0, x1, 4)], 0.0005, 0.0010, fade=0.4)
    for way in (-1, 1):
        s = lambda *marks: [(way * x, z) for x, z in marks]
        fold(s((0.0055, 1.581), (0.0088, 1.593), (0.0072, 1.608)), (0.0009, 0.0014)[way > 0], 0.0017, lip=0.3)
        # Crow's feet.
        for tilt, reach, depth in ((-0.62, 0.017, 0.0007), (-0.28, 0.021, 0.0009), (0.04, 0.020, 0.0009),
                                   (0.36, 0.016, 0.0007)):
            x, z = 0.0535, 1.5735 + tilt * 0.006
            fold(s((x, z), (x + 0.5 * reach, z + tilt * 0.5 * reach), (x + reach, z + 1.25 * tilt * reach)),
                 depth, 0.0011, fade=0.35)
        # Bags under the eyes and the crease below them.
        bag = s((0.0185, 1.5665), (0.0260, 1.5585), (0.0365, 1.5560), (0.0490, 1.5610))
        fold(bag, 0.0019, 0.0018)
        for x, z in ((0.026, 1.5625), (0.034, 1.5605), (0.042, 1.5622)):
            swell(on_face(tree, way * x, z), 0.0048, 0.0013)
        fold(s((0.0170, 1.5600), (0.0290, 1.5490), (0.0480, 1.5440)), 0.0010, 0.0022)
        # Heavy lids: the brow has come down over the outer corner.
        for x, z, h in ((0.030, 1.5895, 0.0016), (0.042, 1.5875, 0.0026), (0.050, 1.5835, 0.0022)):
            swell(on_face(tree, way * x, z), 0.0062, h)
        # The brow stands out over the eyes and pulls down to the nose.
        for x, z, h in ((0.014, 1.5905, 0.0022), (0.024, 1.5935, 0.0030), (0.036, 1.5945, 0.0026), (0.048, 1.5915, 0.0018)):
            swell(on_face(tree, way * x, z), 0.0085, h)
        # A net of fine lines under the eye and on the cheekbone.
        for n in range(7):
            x, z = 0.026 + 0.0052 * n, 1.5530 - 0.0004 * (n - 3) ** 2 + dice.normal(0, 0.0006)
            fold(s((x, z), (x + 0.0045, z - 0.0040), (x + 0.0070, z - 0.0095)), 0.0004, 0.0009, fade=0.45)
        # Folds from the nose to the mouth, creases in the cheeks.
        fold(s((0.0175, 1.5480), (0.0265, 1.5350), (0.0330, 1.5160), (0.0345, 1.4960)), 0.0028, 0.0030)
        fold(s((0.0500, 1.5450), (0.0500, 1.5250), (0.0460, 1.5000)), 0.0012, 0.0024)
        swell((way * 0.070, -0.062, 1.606), 0.020, -0.0052)
        swell((way * 0.058, -0.088, 1.527), 0.017, -0.0034)
        swell((way * 0.055, -0.085, 1.553), 0.011, 0.0014)
    fold([(-0.011, 1.5775), (0, 1.5790), (0.011, 1.5775)], 0.0009, 0.0012)
    swell((0, -0.145, 1.566), 0.008, 0.0012)
    swell((0, -0.160, 1.543), 0.011, 0.0018)
    write_points(mesh, points + normals * move[:, None])

    # What the skin shader needs to know: red places, dark sockets.
    red = np.zeros(len(points))
    for at, r, amount in (((0, -0.160, 1.541), 0.017, 0.55), ((0.052, -0.095, 1.545), 0.020, 0.55),
                          ((-0.052, -0.095, 1.545), 0.020, 0.55), ((0.082, -0.035, 1.553), 0.026, 0.8),
                          ((-0.082, -0.035, 1.553), 0.026, 0.8), ((0, -0.13, 1.60), 0.02, 0.25)):
        red += amount * np.exp(-(np.linalg.norm(points - np.asarray(at), axis=1) / r) ** 2)
    dark = sum(np.exp(-(np.linalg.norm((points - np.asarray((w * EYE[0], -0.120, 1.570))) * (0.8, 0.5, 1.25),
                                       axis=1) / 0.017) ** 2) for w in (-1, 1))
    for name, values in (("red", red), ("dark", dark + np.clip(-move / 0.0016, 0, 1) * 0.55)):
        mesh.attributes.new(name, "FLOAT", "POINT").data.foreach_set("value", np.clip(values, 0, 1))
    return tree


def skin():
    mat = material("skin", (0.40, 0.23, 0.16), 0.48, Subsurface_Weight=0.11, Subsurface_Scale=0.004)
    mat.node_tree.nodes["Principled BSDF"].inputs["Subsurface Radius"].default_value = (1.0, 0.32, 0.18)
    w = Wiring(mat)
    where = w.where("Rest")
    blotch = w.ramp(w.noise(where, 38, 6), 0.35, 0.70)
    tone = w.blend(blotch, (0.215, 0.105, 0.066), (0.330, 0.178, 0.118))
    # Burst veins on nose and cheeks, a flush under the tan.
    veins = w.calc("MULTIPLY", w.ramp(w.noise(where, 210, 8, 0.75), 0.50, 0.66), w.attribute("red"))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("red"), 0.45), tone, (0.360, 0.110, 0.072))
    tone = w.blend(w.calc("MULTIPLY", veins, 0.55), tone, (0.300, 0.050, 0.040))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("dark"), 0.58), tone, (0.100, 0.042, 0.032))
    # Age spots and dock dirt in the pores.
    spots = w.calc("MULTIPLY", w.ramp(w.noise(where, 130, 3), 0.62, 0.70), 0.50)
    tone = w.blend(spots, tone, (0.125, 0.056, 0.034))
    grime = w.calc("MULTIPLY", w.ramp(w.noise(where, 17, 9, 0.68), 0.50, 0.74), 0.50)
    tone = w.blend(grime, tone, (0.060, 0.040, 0.030))
    # Under the stubble the skin is grey, under the brows dark.
    tone = w.blend(w.calc("MULTIPLY", w.attribute("beard"), 0.42), tone, (0.130, 0.110, 0.098))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("brow"), 0.70), tone, (0.075, 0.060, 0.050))
    tone = w.blend(w.calc("MULTIPLY", w.attribute("scalp"), 0.80), tone, (0.135, 0.126, 0.116))
    w.put(w.shader.inputs["Base Color"], tone)
    w.put(w.shader.inputs["Roughness"], w.ramp(w.noise(where, 60, 5), 0.3, 0.7, 0.34, 0.56))
    # Weathered: pores, fine lines that run across the face, and the uneven hide below them.
    pores = w.bump(w.cells(where, 1150), 0.55, 0.0004)
    hide = w.bump(w.noise(where, 150, 7, 0.62), 0.55, 0.0011, pores)
    lines = w.bump(w.noise(where, 330, 6, 0.66, (1, 1, 3.4)), 0.75, 0.0009, hide)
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
                     (42, 46, 57, 49, 28, 4, -13, -4, 5, 4, -22, -30))
    line = line + 2.6 * np.sin(0.21 * around + 1.0 + 0.6 * np.sign(out[:, 0])) + 1.7 * np.sin(0.63 * around + 2.0 * np.sign(out[:, 0]))
    scalp = soft(height - line, -2.0, 7.0) * (out[:, 1] > -0.09)
    ears = np.exp(-(np.linalg.norm((np.abs(points) - (0.083, 0.035, 1.553)) * (1, 0.8, 0.8), axis=1) / 0.019) ** 2)
    scalp = scalp * (1 - soft(ears, 0.10, 0.36))
    thin = 1 - 0.55 * np.exp(-((out[:, 1] - 0.045) / 0.035) ** 2) * soft(height, 55, 75)
    # At the front it has grown thin.
    thin = thin * (1 - 0.62 * soft(-out[:, 1], 0.030, 0.085) * (1 - soft(height - line, 4.0, 20.0)))
    # From some metres away the hair is finer than a pixel. The skin under it carries the grey.
    under = soft(height - line, -5.0, 8.0 + 14.0 * soft(around, 95, 140)) * (out[:, 1] > -0.09) * (1 - soft(ears, 0.25, 0.6))
    mesh.attributes.new("scalp", "FLOAT", "POINT").data.foreach_set("value", np.clip(under * thin, 0, 1))
    objects = []
    grey = hair_material((0.040, 0.034, 0.028), (0.33, 0.31, 0.285))
    at, up = scatter(mesh, scalp * thin, 30000, dice)
    rel = at - np.asarray(SKULL)
    top = soft(rel[:, 2], 0.045, 0.085)[:, None]
    comb = np.stack([0.35 * np.sign(rel[:, 0]) * (1 - top[:, 0]) + 0.35 * top[:, 0], 0.75 + 0 * rel[:, 0],
                     -0.75 * (1 - top[:, 0])], axis=1)
    comb = comb - up * np.sum(comb * up, axis=1, keepdims=True)
    way = up * 0.09 + comb + dice.normal(0, 0.06, at.shape)
    length = (0.009 + 0.021 * top[:, 0]) * dice.uniform(0.65, 1.25, len(at))
    # Hair that has not been washed for days hangs together: every strand leans to its nearest tuft and lies down at the tip.
    tufts = at[dice.choice(len(at), 900, replace=False)]
    near = KDTree(len(tufts))
    for n, place in enumerate(tufts):
        near.insert(place, n)
    near.balance()
    home = np.array([near.find(place)[1] for place in at])
    lean = dice.normal(0, 0.16, tufts.shape)
    pull = np.clip((tufts[home] - at) / length[:, None], -0.45, 0.45)
    objects.append(strands("hair", at, way, length, 0.000075, grey, comb * 0.30 - up * 0.10 + 0.75 * pull + lean[home] * (0.6, 1.0, 0.45), dice))
    # Brows: bushy, combed outwards.
    brow = np.zeros(len(points))
    for w in (-1, 1):
        marks = curve_through([(w * 0.0125, 1.5846), (w * 0.026, 1.5893), (w * 0.041, 1.5922), (w * 0.0545, 1.5893)])
        d, u = near_line(points, [on_face(tree, x, z) for x, z in marks])
        brow = np.maximum(brow, np.exp(-(d / (0.0036 - 0.0016 * u)) ** 2) * (points[:, 1] < -0.06))
    mesh.attributes.new("brow", "FLOAT", "POINT").data.foreach_set("value", np.clip(brow, 0, 1))
    at, up = scatter(mesh, brow ** 1.3, 1500, dice)
    side = np.sign(at[:, 0])
    way = up * 0.36 + np.stack([side * 0.9, 0.25 + 0 * side, 0.42 - 13 * (np.abs(at[:, 0]) - 0.014)], axis=1)
    objects.append(strands("brows", at, way + dice.normal(0, 0.30, at.shape), dice.uniform(0.0045, 0.0085, len(at)),
                           0.000062, hair_material((0.045, 0.036, 0.028), (0.27, 0.245, 0.215)),
                           np.stack([side * 0.5, 0.3 + 0 * side, -0.35 + 0 * side], axis=1), dice))
    # Stubble on jaw, chin and in front of the ears.
    edge = 1.528 + 0.034 * soft(points[:, 1], -0.085, -0.035) + 0.012 * np.exp(-(points[:, 0] / 0.030) ** 2)
    jaw = soft(edge - points[:, 2], 0, 0.016) * (1 - soft(ears, 0.12, 0.40))
    jaw = jaw * soft(points[:, 2], 1.432, 1.455) * soft(-points[:, 1], -0.012, 0.012)
    lips = np.exp(-(np.linalg.norm((points - (0, -0.148, 1.508)) * (0.62, 1, 2.1), axis=1) / 0.017) ** 4)
    nose = np.exp(-(np.linalg.norm((points - (0, -0.150, 1.543)) * (1, 0.6, 1), axis=1) / 0.021) ** 4)
    beard = np.clip(jaw * (1 - lips) * (1 - nose), 0, 1)
    mesh.attributes.new("beard", "FLOAT", "POINT").data.foreach_set("value", beard)
    at, up = scatter(mesh, beard, 15000, dice)
    way = up * 0.6 + np.array([0, 0.15, -0.8]) + dice.normal(0, 0.25, at.shape)
    objects.append(strands("stubble", at, way, dice.uniform(0.0020, 0.0052, len(at)), 0.000062,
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
    flesh = material("corner", (0.42, 0.24, 0.19), 0.20, Coat_Weight=1.0, Coat_Roughness=0.03, Subsurface_Weight=0.2, Subsurface_Scale=0.002)
    f = Wiring(flesh)
    sides = f.nodes.new("ShaderNodeSeparateXYZ")
    f.links.new(f.where(), sides.inputs[0])
    f.put(f.shader.inputs["Base Color"], f.blend(f.ramp(f.calc("ABSOLUTE", sides.outputs[0]), 0.0085, 0.0112), (0.50, 0.42, 0.36), (0.40, 0.135, 0.100)))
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
        # The corners: a wider, still shell just behind the ball, white in the middle and flesh to the sides.
        bpy.ops.mesh.primitive_uv_sphere_add(segments=40, ring_count=24, radius=0.01)
        shell = bpy.context.object
        write_points(shell.data, points_of(shell.data) * (1.62, 1.145, 1.24))
        shell.data.polygons.foreach_set("use_smooth", [True] * len(shell.data.polygons))
        shell.data.materials.append(flesh)
        shell.name = "corner." + ("R" if way < 0 else "L")
        shell.location, shell.parent = ball.location, holder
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
    give = ease(points, on_arm(cloth.data)) if callable(ease) else np.full(len(points), ease)
    write_points(cloth.data, points + normals * give[:, None])
    return cloth


def on_arm(mesh, rounds=10):
    """1 where cloth covers an arm, 0 on the body, soft in between."""
    ids, count, hits = part_ids(mesh), np.zeros(len(mesh.vertices)), np.zeros(len(mesh.vertices))
    for polygon in mesh.polygons:
        for i in polygon.vertices:
            count[i] += 1
            hits[i] += ids[polygon.index] in (*UPPER_ARM, *LOWER_ARM)
    share = hits / np.maximum(count, 1)
    edges = np.empty(len(mesh.edges) * 2, dtype=np.int64)
    mesh.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    near = np.maximum(np.bincount(np.concatenate([a, b]), minlength=len(share)), 1)
    for _ in range(rounds):
        total = np.zeros(len(share))
        np.add.at(total, a, share[b])
        np.add.at(total, b, share[a])
        share = 0.5 * share + 0.5 * total / near
    return share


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


# From where to where the cuff goes, in metres from the wrist up the arm. Below it the strap of the glove shows.
CUFF = (0.026, 0.066)


def cuffs(jacket, rig, cloth_mat, trim_mat):
    """Bands that gather the sleeves above the gloves, closed with a tab. The sleeve disappears into them."""
    mesh = jacket.data
    points = points_of(mesh)
    steel = material("cuff button", (0.34, 0.31, 0.26), 0.36, 0.95)
    for side in SIDES:
        wrist, elbow = (np.array(rig.data.bones[f"{name}.{side}"].head_local) for name in ("hand", "lower"))
        up = (elbow - wrist) / np.linalg.norm(elbow - wrist)
        _, palm, across = (np.array(axis) for axis in hand_axes(rig, side))
        across = across - up * (across @ up)
        across /= np.linalg.norm(across)
        front = np.cross(up, across) * math.copysign(1, np.cross(up, across) @ palm)
        # Room for the arm, the glove on it and the cloth. The bones run a little closer to the thumb.
        half = lambda h: (0.0358 + 0.08 * (h - CUFF[0]), 0.0336 + 0.10 * (h - CUFF[0]))
        wrist = wrist - across * 0.0042
        ring = lambda h, a, more=0.0: wrist + up * h + across * math.cos(a) * (half(h)[0] + more) + front * math.sin(a) * (half(h)[1] + more)
        rel = points - wrist
        height = rel @ up
        x, y = rel @ across, rel @ front
        wide, thick = half(np.clip(height, *CUFF))
        far = np.sqrt((x / wide) ** 2 + (y / thick) ** 2)
        near = (np.linalg.norm(rel, axis=1) < 0.13) & (height > -0.03)
        # Inside the band the cloth lies flat, above it it swells out in small folds.
        a = np.arctan2(y, x)
        gather = 1.0 + 0.05 * np.sin(9 * a + 1.3) * np.sin(5 * a)
        limit = 0.945 + 0.60 * soft(height, CUFF[1] - 0.004, CUFF[1] + 0.036) * gather
        squeeze = np.where(near & (far > limit), limit / np.maximum(far, 1e-6), 1.0)
        points += (across * (x * (squeeze - 1))[:, None] + front * (y * (squeeze - 1))[:, None])
        verts, faces, count = [], [], 72
        low, high = CUFF
        rows = ((low + 0.0016, -0.0022), (low, 0.0002), (low + 0.0014, 0.0020), (low + 0.0060, 0.0026), ((low + high) / 2, 0.0024), (high - 0.0060, 0.0026),
                (high - 0.0014, 0.0020), (high, 0.0002), (high - 0.0016, -0.0024))
        for h, more in rows:
            for k in range(count):
                turn = math.tau * k / count
                verts.append(ring(h, turn, more + 0.0005 * math.sin(3 * turn + 40 * h) + 0.0003 * math.sin(11 * turn)))
        for i in range(len(rows) - 1):
            for k in range(count):
                m = (k + 1) % count
                faces.append((i * count + k, i * count + m, (i + 1) * count + m, (i + 1) * count + k))
        band = bpy.data.meshes.new("cuff")
        band.from_pydata(verts, [], faces)
        band.polygons.foreach_set("use_smooth", [True] * len(faces))
        band.materials.append(cloth_mat)
        parts = [link(bpy.data.objects.new("cuff", band))]
        for h in (low + 0.0052, high - 0.0052):
            seam_line = [ring(h, math.tau * k / 48, 0.0027) for k in range(49)]
            parts.append(cord(seam_line, 0.0007, cloth_mat, "seam"))
        # The tab lies over the back of the wrist, in the colour of the collar's edge.
        middle = (low + high) / 2
        arc = np.linspace(math.radians(-128), math.radians(-62), 14)
        strip = [ring(middle, a, 0.0036) for a in arc]
        outs = [Vector(across * math.cos(a) + front * math.sin(a)).normalized() for a in arc]
        parts.append(ribbon([Vector(p) for p in strip], outs, 0.017, 0.0022, cloth_mat, "tab"))
        parts.append(cord([ring(middle + 0.0085 * math.copysign(1, k), a, 0.0052) for k in (1,) for a in arc], 0.0008, trim_mat, "tab edge"))
        spot = math.radians(-70)
        parts.append(disc(ring(middle, spot, 0.0060), Vector(across * math.cos(spot) + front * math.sin(spot)).normalized(),
                          [(0, 0.0058), (0.0012, 0.0058), (0.0018, 0.0046), (0.0012, 0.0030)], steel, name="button"))
        for part in parts:
            follow(part, rig, f"twist.{side}")
    write_points(mesh, points)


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
        start = rig.data.bones[f"hand.{side}"].head_local.copy()
        up = (rig.data.bones[f"lower.{side}"].head_local - start).normalized()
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
            follow(piece, rig, f"twist.{side}")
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
    ends = [(wrist, (elbow - wrist).normalized(), (elbow - wrist).length)
            for wrist, elbow in ((rig.data.bones[f"hand.{side}"].head_local, rig.data.bones[f"lower.{side}"].head_local) for side in SIDES)]

    def ease(points, arm):
        """Wide at the body, a hand's breadth at the elbow, close at the wrist."""
        up = np.min([np.where(np.linalg.norm(points - np.array(wrist), axis=1) < long + 0.05, (points - np.array(wrist)) @ np.array(way) / long, 9)
                     for wrist, way, long in ends], axis=0)
        sleeve = np.interp(up, (CUFF[0] / 0.23, 0.35, 0.8, 1.3), (0.0105, 0.0150, 0.0165, 0.0165))
        return (0.017 + 0.013 * soft(1.30 - points[:, 2], 0, 0.25)) * (1 - arm) + sleeve * arm

    jacket = garment(body, {TORSO, BELLY, HIPS, *UPPER_ARM, *LOWER_ARM}, level,
                     lambda c: (c.z > 1.36 and (c.x / 0.088) ** 2 + ((c.y - 0.016) / 0.096) ** 2 < 1)
                     or (c.z < 0.845 and abs(c.x) < 0.24)
                     or any((c - wrist).length < 0.09 and (c - wrist).dot(way) < CUFF[0] + 0.004 for wrist, way, _ in ends), ease, "jacket")
    tailor(jacket)
    jacket.data.materials.append(olive)
    cloths = [(jacket, 1.5)]
    if legs:
        trousers = garment(body, {BELLY, HIPS, *THIGH, *SHIN}, level, lambda c: c.z > 0.985 or c.z < 0.13,
                           lambda p, _: 0.022 + 0.010 * soft(0.80 - p[:, 2], 0, 0.3), "trousers")
        trousers.data.materials.append(canvas("trousers", (0.022, 0.022, 0.020)))
        cloths.append((trousers, 1.2))
    drape(cloths, body, rig, pose)
    cuffs(jacket, rig, olive, ochre)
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

# Hands as joint angles in degrees: index, middle, ring and little finger with (knuckle, middle joint, last joint,
# aside to the thumb), then the thumb with (across the palm, out of it, turned to the fingers, knuckle, last joint).
# Fitted on the body, so what should touch does: `pinch` has the pads of thumb and index finger 2.6 mm apart, `three`
# adds the middle finger, `key` lays the thumb on the side of the bent index finger, `lamp` closes around a 34 mm tube.
# `card` is `three` for the pilot: gloves of 3 mm and a plate of 4.6 mm between them. `knock` has the middle joints in front.
GRIPS = {
    "rest": (26, 32, 16, 5,  34, 40, 19, -1,  40, 44, 20, -8,  44, 42, 20, -20,  6, 6, 0, 14, 8),
    "flat": (8, 14, 6, 8,  8, 15, 7, -1,  10, 18, 8, -9,  12, 18, 8, -24,  -4, 2, 0, 10, 6),
    "pinch": (42.9, 57.9, 15.2, 5.2,  44, 50, 26, 0,  46, 50, 27, -7,  46, 46, 26, -17,  7.8, 44.1, 32.4, -7, -9.4),
    "three": (48.1, 50.3, 19, 0.8,  44.9, 60, 20.2, 1.3,  56, 56, 28, -7,  56, 54, 28, -16,  17, 45.3, 48.5, -7.4, -9.3),
    "card": (46.7, 43, 9.2, -1.6,  42.2, 56.7, 10.8, 2.3,  44, 62, 34, -7,  48, 62, 34, -16,  16.9, 46, 50.6, -8.7, -11.5),
    "key": (53.6, 80, 36.9, 3.1,  58, 76, 38, -1,  64, 78, 40, -7,  68, 76, 38, -15,  2.7, 20, -14, 6.5, 11.6),
    "fist": (80, 96, 52, 4,  84, 100, 54, 0,  86, 100, 54, -5,  86, 96, 52, -13,  0, 23.9, -46.4, 26.2, 72.9),
    "point": (10, 10, 5, 5,  78, 92, 48, 0,  82, 94, 50, -6,  82, 90, 48, -14,  26.9, 46.4, 48.4, -11.4, 57.6),
    "lamp": (58.5, 90.6, 45.6, 5.2,  57.1, 86.1, 46.1, 2.3,  55.5, 84.7, 45.6, -5.1,  48, 80.3, 45, -10.9,  30.1, 40.8, 23.1, 10.9, 24.1),
    "knock": (46, 98, 54, 4,  50, 102, 56, 0,  53, 102, 56, -6,  56, 98, 54, -13,  12, 30, -10, 22, 42),
    "rim": (38, 46, 22, 6,  42, 50, 24, 0,  44, 52, 26, -7,  46, 48, 24, -18,  0, 8, 0, 12, 10),
}
FOUR = ("index", "middle", "ring", "little")
# Where the pad of a fingertip touches: share of the last bone, and how far out of it.
PADS = {"thumb": (0.55, 0.0101), "index": (0.55, 0.0085), "middle": (0.55, 0.0084), "ring": (0.55, 0.0086), "little": (0.55, 0.0072)}


def grasp(close, thumb=None, index=None, *_):
    """A hand between open and fist, for gestures that need no exact grip."""
    share = lambda u, k: GRIPS["flat"][k] + (GRIPS["fist"][k] - GRIPS["flat"][k]) * u
    thumb, index = close if thumb is None else thumb, close if index is None else index
    return tuple(share(index if k < 4 else close if k < 16 else 0.55 * thumb, k) for k in range(21))


class Actor:
    """Voss on set. Positions in here are his own: he stands at the origin and looks along -Y."""

    def __init__(self, root, rig, parts):
        self.root, self.rig, self.parts = root, rig, parts
        self.head = next(p for p in parts if p.name.startswith("head"))
        self.eyes = sorted((p for p in parts if p.name in ("eye.R", "eye.L")), key=lambda p: p.name)
        self.lashes = next(p for p in parts if p.name.startswith("lashes"))
        self.mask = next(p for p in parts if p.name.startswith("mask"))
        self.turns, self.lid = {}, {}
        self._limbs()

    def _limbs(self):
        """What the arms and hands have to know about the sculpted body."""
        self.rest = {b.name: b.matrix_local.copy() for b in self.rig.data.bones}
        self.hold = {side: hand_axes(self.rig, side) for side in SIDES}
        self.arm = {side: arms.Arm(side, *(self.rest[f"{name}.{side}"].translation for name in ("upper", "lower", "hand")), *self.hold[side])
                    for side in SIDES}
        self.joints = {}
        for side in SIDES:
            along, palm, across = self.hold[side]
            for finger in FINGERS:
                a, b, c = (self.rest[f"{finger}{k}.{side}"].to_3x3() for k in (1, 2, 3))
                between = lambda one, two: math.degrees(math.atan2(one.col[1].cross(two.col[1]).dot(two.col[0]), one.col[1].dot(two.col[1])))
                way = a.col[1]
                self.joints[side, finger] = (math.degrees(math.atan2(way.dot(palm), way.dot(along))), between(a, b), between(b, c),
                                             math.degrees(math.atan2(way.dot(across), way.dot(along))))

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

    def pose(self, frame, hands=None, grip=None, gaze=None, ways=None, **turns):
        """Keys a pose. `turns` as in bend(), they stay until changed. `hands` puts hands somewhere, side: what touch()
        or still() returned; the arm finds its own way there unless `ways` from rehearse() names one. `grip` shapes
        the fingers, side: one of GRIPS or a mixture. `gaze` is the point he looks at."""
        self.turns.update({name.replace("_", "."): turn for name, turn in turns.items()})
        basis = {name: turn_of(self.rig, name, turn) for name, turn in self.turns.items()}
        for side, wish in (hands or {}).items():
            goal, arm = self._goal(side, basis, wish), self.arm[side]
            x = ways[side] if ways else arm.options(goal)[0][0]
            for part, world in zip(("upper", "bicep", "lower", "twist", "hand"), arm.turns(x, goal)):
                name = f"{part}.{side}"
                basis[name] = (self._before(name, basis).to_3x3().inverted() @ Matrix(world.tolist()) @ self.rest[name].to_3x3()).to_quaternion()
        for side, shape in (grip or {}).items():
            self._grip(side, basis, shape)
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
            self.lid[frame] = float(0.15 + 0.27 * soft(down, 4.0, 32.0))
            self._lids(frame, self.lid[frame])
        return basis

    def face(self, basis):
        """The place between his eyes in a pose, as pose() returned it."""
        return tuple(self._frame("head", basis) @ self.rest["head"].inverted() @ Vector((0, EYE[1], EYE[2])))

    def hand(self, basis, side):
        """Where a hand really is in a pose, as pose() returned it: the wrist, then the directions along the fingers,
        to the thumb and out of the palm. The arm may have turned it away from what was wished for."""
        moved = self._frame(f"hand.{side}", basis) @ self.rest[f"hand.{side}"].inverted()
        along, palm, across = (moved.to_3x3() @ axis for axis in self.hold[side])
        return moved @ self.rest[f"hand.{side}"].translation, along, across, palm

    def _lids(self, frame, shut):
        key = self.head.data.shape_keys.key_blocks["blink"]
        key.value = shut
        key.keyframe_insert("value", frame=frame)
        self.lashes.location = (0, 0.0015 * shut, -0.0085 * shut)
        self.lashes.keyframe_insert("location", frame=frame)

    def _goal(self, side, basis, wish):
        """What an arm has to do, seen from its shoulder. The shoulder itself comes along when a hand goes high or far."""
        flat = [float(c) for part in wish for c in (part if hasattr(part, "__len__") else (part,))]
        if len(flat) < 16:
            flat = [*flat[:3], 0, 0, 0, *flat[3:9], *(flat[9:12] or (0, 0, 0)), 1]
        point, tip, fingers, palm, elbow, firm = *(flat[k:k + 3] for k in range(0, 15, 3)), flat[15]
        chest = self.rest["chest"] @ self._frame("chest", basis).inverted()
        collar, way = f"collar.{side}", -1 if side == "R" else 1
        if collar not in self.turns:
            basis.pop(collar, None)
            line = chest.to_3x3() @ (Vector(point) - self._before(f"upper.{side}", basis).translation)
            lift = 13 * soft(line.z, -0.12, 0.40)
            ahead = 12 * soft(line.length, 0.38, 0.66) * soft(-line.y, 0.15, 0.50)
            basis[collar] = turn_of(self.rig, collar, (0, -way * float(lift), -way * float(ahead)))
        return arms.Goal(self._before(f"upper.{side}", basis).translation, np.array(chest), point, tip, fingers, palm, elbow, firm)

    def rehearse(self, steps):
        """Finds one smooth way for the arms through a scene: [(turns, {side: hand})] in, [{side: way}] out."""
        goals, known = {}, dict(self.turns)
        for turns, hands in steps:
            known.update({name.replace("_", "."): turn for name, turn in turns.items()})
            basis = {name: turn_of(self.rig, name, turn) for name, turn in known.items()}
            for side, wish in hands.items():
                goals.setdefault(side, []).append(self._goal(side, basis, wish))
        ways = {side: self.arm[side].rehearse(wanted) for side, wanted in goals.items()}
        for side, wanted in goals.items():
            told = [self.arm[side].report(x, goal) for x, goal in zip(ways[side], wanted)]
            span = lambda name: f"{min(t[name] for t in told):.0f}..{max(t[name] for t in told):.0f}"
            jump = float(np.degrees(np.abs(np.diff(ways[side], axis=0)).max())) if len(told) > 1 else 0.0
            print(f"film: Arm {side}: Handgelenk {span('flex')} seitlich {span('aside')}, Unterarm {span('roll')}, Schulter {span('out')}, Ellbogen {span('bent')}, "
                  f"Hand anders als gewollt {span('off')}, größter Schritt {jump:.0f} Grad, zu kurz {1000 * max(t['short'] for t in told):.0f} mm")
            # Where to look if one of these numbers is bad.
            worst = lambda values: int(np.argmax(np.abs(values)))
            print("film:   schlimmste Schritte: " + ", ".join(f"{word} {worst([t[name] for t in told])}" for word, name in
                  (("Beugung", "flex"), ("seitlich", "aside"), ("Drehung", "roll"), ("Schulter", "out"), ("anders", "off"), ("zu kurz", "short")))
                  + (f", Sprung {worst(np.abs(np.diff(ways[side], axis=0)).max(axis=1))}" if len(told) > 1 else ""))
        return [{side: ways[side][k] for side in ways} for k in range(len(steps))]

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

    def fingertip(self, side, grip, finger="pinch"):
        """Where a finger touches with this grip, seen from the wrist: (along the fingers, out of the palm, to the thumb).
        `pinch` is between the pads of thumb and index finger, `three` also uses the middle finger, `key` is on the
        side of the index finger under the thumb, `palm` the middle of the hand, `knuckle` knocks. A name with " tip" is its very end."""
        mean = lambda *names: sum((self.fingertip(side, grip, name) for name in names), Vector()) / len(names)
        if finger == "pinch":
            return mean("thumb", "index")
        if finger == "three":
            return (mean("index", "middle") + mean("thumb")) / 2
        if finger == "palm":
            return Vector((0.070, 0.012, 0.0))
        basis = {}
        self._grip(side, basis, grip)
        if finger == "knuckle":
            # What knocks at a door: the middle joints of the two middle fingers, on the outside.
            spots = [self._frame(f"{name}2.{side}", basis) @ Vector((0, 0, -0.0095)) - self.rest[f"hand.{side}"].translation for name in ("index", "middle")]
            return Vector([((spots[0] + spots[1]) / 2).dot(axis) for axis in self.hold[side]])
        name = "thumb" if finger == "key" else finger.split()[0]
        bone = self.rig.data.bones[f"{name}3.{side}"]
        share, out = (1.0, 0.0) if finger.endswith(" tip") else PADS[name]
        tip = self._frame(bone.name, basis) @ Vector((0, bone.length * share, out)) - self.rest[f"hand.{side}"].translation
        return Vector([tip.dot(axis) for axis in self.hold[side]])

    def touch(self, side, point, fingers, palm, grip, finger="pinch", elbow=(0, 0, 0), firm=1.0):
        """A hand (sixteen numbers) that has a finger or grip exactly at `point`. Fingers and palm are only wished for:
        the arm turns the hand as far as it has to; `firm` 0 leaves that to the arm, 3 insists. `elbow` is a direction."""
        unit = lambda v: tuple(Vector(v).normalized())
        return (*point, *self.fingertip(side, grip, finger), *unit(fingers), *unit(palm), *elbow, firm)

    def around(self, side, grip, through, back):
        """Directions (fingers, palm) for a hand that holds something flat between the thumb and the next two fingers.
        `through` leads from the thumb through it to the fingers, the back of the hand is turned to `back`."""
        along, palm, _ = self.hold[side]
        basis = {}
        self._grip(side, basis, grip)
        thumb, index, middle = ((self._frame(f"{finger}3.{side}", basis).to_3x3() @ Vector((0, 0, 1))).normalized() for finger in ("thumb", "index", "middle"))
        axis = (thumb - (index + middle).normalized()).normalized()

        def frame(first, second):
            first = Vector(first).normalized()
            second = (Vector(second) - first * first.dot(Vector(second))).normalized()
            return Matrix((first, second, first.cross(second))).transposed()

        turn = frame(through, back) @ frame(axis, -palm).transposed()
        return tuple(turn @ along), tuple(turn @ palm)

    def still(self, side, wrist, fingers, palm, elbow=(0, 0, 0), firm=1.0):
        """The same for a hand that touches nothing: its wrist is at a place."""
        unit = lambda v: tuple(Vector(v).normalized())
        return (*wrist, 0.0, 0.0, 0.0, *unit(fingers), *unit(palm), *elbow, firm)

    @staticmethod
    def between(one, other, u):
        """On the way from one of these to another, `u` from 0 to 1. Halfway the arm turns the hand as it likes, or it would
        pass through every twist that lies between two different grips."""
        both = [float(a) + (float(b) - float(a)) * u for a, b in zip(one, other)]
        both[15] *= 1 - 0.85 * 4 * u * (1 - u)
        return tuple(both)

    def loose(self, side, ahead=0.0):
        """An arm that just hangs."""
        way = -1 if side == "R" else 1
        return self.still(side, (way * 0.262, -0.045 - ahead, 0.862), (way * 0.02, -0.18 - ahead, -1), (-way, -0.25, 0))

    def _grip(self, side, basis, shape):
        """Bends the fingers to the joint angles of GRIPS."""
        shape = tuple(shape) if hasattr(shape, "__len__") else (shape,)
        if len(shape) < 21:
            shape = grasp(*shape)
        along, palm, across = self.hold[side]
        # Turning about this axis brings a finger to the thumb, about the other one the thumb out of the palm.
        to_thumb = palm if palm.cross(along).dot(across) > 0 else -palm
        outward = along if along.cross(across).dot(palm) > 0 else -along
        rest = lambda name: self.rest[f"{name}.{side}"].to_3x3()
        for n, finger in enumerate(FOUR):
            knuckle, middle, last, aside = shape[4 * n:4 * n + 4]
            knuckle0, middle0, last0, aside0 = self.joints[side, finger]
            basis[f"{finger}1.{side}"] = (self._about(f"{finger}1.{side}", to_thumb, aside - aside0)
                                          @ self._about(f"{finger}1.{side}", rest(f"{finger}1").col[0], knuckle - knuckle0))
            basis[f"{finger}2.{side}"] = self._about(f"{finger}2.{side}", rest(f"{finger}2").col[0], middle - middle0)
            basis[f"{finger}3.{side}"] = self._about(f"{finger}3.{side}", rest(f"{finger}3").col[0], last - last0)
        over, out, turned, knuckle, last = shape[16:21]
        name = f"thumb1.{side}"
        basis[name] = (self._about(name, to_thumb, -over) @ self._about(name, outward, out)
                       @ self._about(name, rest("thumb1").col[1], turned if side == "L" else -turned))
        basis[f"thumb2.{side}"] = self._about(f"thumb2.{side}", rest("thumb2").col[0], knuckle - self.joints[side, "thumb"][1])
        basis[f"thumb3.{side}"] = self._about(f"thumb3.{side}", rest("thumb3").col[0], last - self.joints[side, "thumb"][2])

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
