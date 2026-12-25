"""What the three Kestrel films share: the hall of dock two, its light, the opened capsule, Voss's tools.

Game coordinates: the capsule lies at the origin in a service pit with its nose to -Z, the hall gate
stands behind it at GATE. Voss works in front of the nose and looks at +Z. The picture of the hall
in the game is public/assets/docks/kestrel.jpg, but without its teal lamps: cyan belongs to the Wraith.
"""
import math

import numpy as np

import schleier_kit as kit
from film import FPS, ROOT, axes

try:
    import bpy
    from mathutils import Matrix, Vector

    from voss import Wiring, material
except ImportError:
    # film.py also loads the shots outside Blender, for their lengths, sounds and finish().
    bpy = None

SODIUM, WARM, AMBER = (1.0, 0.47, 0.13), (1.0, 0.76, 0.48), (1.0, 0.42, 0.06)
WIDE, HIGH, BACK, GATE = 7.0, 7.4, 9.0, -14.0
CAPSULE_AT = (0, 0.5, 0)


# ---------------------------------------------------------------- building

class Pile:
    """Collects boxes, bars and pipes into one mesh: thousands of single objects would stall Blender."""

    def __init__(self):
        self.points, self.faces = [], []

    def add(self, points, faces):
        base = len(self.points)
        self.points += [tuple(p) for p in points]
        self.faces += [tuple(base + i for i in f) for f in faces]
        return self

    def box(self, at, half, turn=None):
        """`turn` is (yaw, pitch, roll) in degrees."""
        a, b, c = half
        corners = [Vector((i * a, j * b, k * c)) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
        if turn:
            yaw, pitch, roll = (math.radians(t) for t in turn)
            m = Matrix.Rotation(yaw, 3, "Y") @ Matrix.Rotation(pitch, 3, "X") @ Matrix.Rotation(roll, 3, "Z")
            corners = [m @ p for p in corners]
        return self.add([p + Vector(at) for p in corners],
                        [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])

    def bar(self, a, b, wide, high, up=(0, 1, 0)):
        """A beam from a to b."""
        a, b = Vector(a), Vector(b)
        way = (b - a).normalized()
        side = way.cross(Vector(up))
        side = (side if side.length > 1e-3 else way.cross(Vector((1, 0, 0.1)))).normalized()
        top = side.cross(way)
        ring = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
        points = [p + side * s * wide / 2 + top * t * high / 2 for p in (a, b) for s, t in ring]
        return self.add(points, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])

    def pipe(self, path, radius, sides=14):
        path = [Vector(p) for p in path]
        points, faces, side = [], [], None
        for i, p in enumerate(path):
            way = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            side = side - way * side.dot(way) if side else way.orthogonal()
            side.normalize()
            up = way.cross(side)
            points += [p + (side * math.cos(math.tau * k / sides) + up * math.sin(math.tau * k / sides)) * radius
                       for k in range(sides)]
        for i in range(len(path) - 1):
            faces += [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k)
                      for k in range(sides)]
        faces += [tuple(range(sides))[::-1], tuple(range((len(path) - 1) * sides, len(path) * sides))]
        return self.add(points, faces)

    def turned(self, at, way, rings, sides=28):
        """A turned part: rings of (distance along `way`, radius)."""
        way = Vector(way).normalized()
        side = way.orthogonal().normalized()
        up = way.cross(side)
        points = [Vector(at) + way * along + (side * math.cos(math.tau * k / sides) + up * math.sin(math.tau * k / sides)) * r
                  for along, r in rings for k in range(sides)]
        faces = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k)
                 for i in range(len(rings) - 1) for k in range(sides)]
        faces += [tuple(range(sides))[::-1], tuple(range((len(rings) - 1) * sides, len(rings) * sides))]
        return self.add(points, faces)

    def truss(self, a, b, high, wide=0.09, up=(0, 1, 0), step=1.0):
        """A lattice girder: two chords with diagonals between them."""
        a, b, up = Vector(a), Vector(b), Vector(up)
        length = (b - a).length
        way = (b - a) / length
        lift = (up - way * up.dot(way)).normalized() * high
        self.bar(a, b, wide * 1.5, wide, up).bar(a + lift, b + lift, wide * 1.5, wide, up)
        n = max(2, round(length / step))
        for i in range(n):
            p, q = a + way * length * i / n, a + way * length * (i + 1) / n
            self.bar(p, q + lift, wide * 0.6, wide * 0.6) if i % 2 == 0 else self.bar(p + lift, q, wide * 0.6, wide * 0.6)
            self.bar(q, q + lift, wide * 0.55, wide * 0.55, way)
        return self

    def build(self, film, mat, bevel=0.0, angle=35, name=None):
        obj = film.shape(self.points, self.faces, (0, 0, 0), material=mat)
        obj.data.set_sharp_from_angle(angle=math.radians(angle))
        if name:
            obj.name = name
        if bevel:
            edge = obj.modifiers.new("edge", "BEVEL")
            edge.width, edge.segments, edge.limit_method, edge.angle_limit = bevel, 2, "ANGLE", math.radians(40)
        return obj


def hanging(a, b, sag, count=22, sway=0.0):
    """Points of a cable that hangs between two places."""
    a, b = Vector(a), Vector(b)
    return [tuple(a.lerp(b, u) + Vector((sway * math.sin(math.pi * u), -sag * 4 * u * (1 - u), 0)))
            for u in (i / (count - 1) for i in range(count))]


# ---------------------------------------------------------------- materials

_made = {}


def once(make):
    """The same material for everything that looks the same."""
    def wrapped(*args, **more):
        key = (make.__name__, args, tuple(sorted(more.items())))
        if key not in _made:
            _made[key] = make(*args, **more)
        return _made[key]
    return wrapped


@once
def steel(color, rust=0.5, gloss=0.5, metal=0.25, size=1.0):
    """Painted steel after forty years of dock work: chipped edges, rust, oil that ran down."""
    mat = material("steel", color, 0.5, metal)
    w = Wiring(mat)
    where = w.where()
    broad = w.noise(where, 1.5 / size, 9, 0.68)
    fine = w.noise(where, 14 / size, 7, 0.65)
    runs = w.noise(where, 5.0 / size, 5, 0.6, (1, 1, 0.09))
    # Paint is gone at the edges first.
    bevel = w.nodes.new("ShaderNodeBevel")
    bevel.samples = 3
    bevel.inputs["Radius"].default_value = 0.018 * size
    geometry, bend = w.nodes.new("ShaderNodeNewGeometry"), w.nodes.new("ShaderNodeVectorMath")
    bend.operation = "DOT_PRODUCT"
    w.links.new(bevel.outputs[0], bend.inputs[0])
    w.links.new(geometry.outputs["Normal"], bend.inputs[1])
    edge = w.calc("MULTIPLY", w.ramp(bend.outputs["Value"], 0.995, 0.86), w.ramp(fine, 0.36, 0.58))
    spots = w.ramp(w.calc("ADD", w.calc("MULTIPLY", broad, 0.72), w.calc("MULTIPLY", fine, 0.28)), 0.66 - 0.26 * rust, 0.74 - 0.26 * rust)
    streaks = w.calc("MULTIPLY", w.ramp(runs, 0.52, 0.72), 0.25 + 0.5 * rust)
    eaten = w.calc("MAXIMUM", spots, w.calc("MULTIPLY", edge, 0.8))
    paint = w.blend(w.ramp(broad, 0.3, 0.7), tuple(c * 0.55 for c in color), tuple(min(1, c * 1.35) for c in color))
    paint = w.blend(w.calc("MULTIPLY", streaks, 0.75), paint, (0.060, 0.026, 0.012))
    brown = w.blend(w.ramp(fine, 0.35, 0.68), (0.040, 0.016, 0.008), (0.22, 0.080, 0.024))
    w.put(w.shader.inputs["Base Color"], w.blend(eaten, paint, brown))
    w.put(w.shader.inputs["Metallic"], w.calc("MULTIPLY", w.calc("SUBTRACT", 1.0, eaten), metal))
    smooth_paint = w.ramp(w.noise(where, 6 / size, 6), 0.3, 0.7, 0.62 - 0.45 * gloss, 0.86 - 0.40 * gloss)
    w.put(w.shader.inputs["Roughness"], w.calc("MAXIMUM", smooth_paint, w.calc("MULTIPLY", eaten, 0.88)))
    rough = w.bump(w.calc("MULTIPLY", fine, eaten), 0.55, 0.006 * size, bevel.outputs[0])
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 2.2 / size, 4), 0.22, 0.030 * size, rough))
    return mat


@once
def floor_steel(size=1.0):
    """Tear plate with seams. Oil and melt water stand in it and mirror the lamps."""
    mat = material("floor", (0.05, 0.045, 0.04), 0.5, 0.75)
    w = Wiring(mat)
    where = w.where()
    parts = w.nodes.new("ShaderNodeSeparateXYZ")
    w.links.new(where, parts.inputs[0])
    x, y = parts.outputs[0], parts.outputs[1]
    # Raised bars in two directions, checkered.
    f = 44.0
    u, v = w.calc("MULTIPLY", w.calc("ADD", x, y), f), w.calc("MULTIPLY", w.calc("SUBTRACT", x, y), f)
    one = w.calc("MULTIPLY", w.ramp(w.calc("SINE", u), 0.55, 0.95), w.ramp(w.calc("SINE", w.calc("MULTIPLY", v, 0.5)), 0.0, 0.5))
    two = w.calc("MULTIPLY", w.ramp(w.calc("SINE", v), 0.55, 0.95), w.ramp(w.calc("SINE", w.calc("MULTIPLY", u, 0.5)), 0.0, -0.5))
    tear = w.calc("MAXIMUM", one, two)
    bricks = w.nodes.new("ShaderNodeTexBrick")
    w.links.new(where, bricks.inputs["Vector"])
    for name, number in (("Scale", 1.0), ("Mortar Size", 0.008), ("Mortar Smooth", 0.2), ("Brick Width", 2.4), ("Row Height", 1.2)):
        bricks.inputs[name].default_value = number
    bricks.inputs["Color1"].default_value, bricks.inputs["Color2"].default_value = (0, 0, 0, 1), (1, 1, 1, 1)
    seams = bricks.outputs["Fac"]
    tint = w.nodes.new("ShaderNodeSeparateColor")
    w.links.new(bricks.outputs["Color"], tint.inputs[0])
    broad, fine = w.noise(where, 0.9 / size, 8, 0.66), w.noise(where, 11, 7, 0.68)
    wet = w.ramp(w.calc("ADD", w.calc("MULTIPLY", broad, 0.85), w.calc("MULTIPLY", fine, 0.15)), 0.515, 0.560)
    rust = w.ramp(w.noise(where, 2.3, 9, 0.7), 0.48, 0.66)
    dry = w.blend(w.ramp(fine, 0.3, 0.7), (0.026, 0.023, 0.020), (0.105, 0.090, 0.072))
    dry = w.blend(w.calc("MULTIPLY", rust, 0.75), dry, (0.105, 0.042, 0.016))
    dry = w.blend(w.calc("MULTIPLY", tint.outputs[0], 0.35), dry, (0.020, 0.018, 0.016))
    tone = w.blend(w.calc("MULTIPLY", wet, 0.80), dry, (0.010, 0.008, 0.006))
    w.put(w.shader.inputs["Base Color"], w.blend(seams, tone, (0.004, 0.003, 0.003)))
    w.put(w.shader.inputs["Metallic"], w.calc("MULTIPLY", w.calc("SUBTRACT", 1.0, wet), 0.6))
    w.put(w.shader.inputs["Roughness"], w.calc("ADD", w.calc("MULTIPLY", w.ramp(fine, 0.3, 0.7, 0.38, 0.70), w.calc("SUBTRACT", 1.0, wet)),
                                                w.calc("MULTIPLY", wet, 0.055)))
    drier = w.calc("MULTIPLY", w.calc("SUBTRACT", 1.0, wet), w.calc("SUBTRACT", 1.0, seams))
    relief = w.bump(w.calc("MULTIPLY", tear, drier), 0.8, 0.004)
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 1.1, 3), 0.10, 0.05, relief))
    return mat


@once
def rubber(shade=0.018):
    mat = material("rubber", (shade, shade * 0.95, shade * 0.9), 0.62)
    w = Wiring(mat)
    where = w.where()
    dust = w.calc("MULTIPLY", w.ramp(w.noise(where, 9, 9, 0.7), 0.46, 0.74), 0.55)
    w.put(w.shader.inputs["Base Color"], w.blend(dust, (shade, shade * 0.95, shade * 0.9), (0.13, 0.095, 0.062)))
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 90, 6), 0.35, 0.002))
    return mat


@once
def glow(color, strength):
    mat = material("lamp", (0.02, 0.02, 0.02), 0.4)
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Emission Color"].default_value = (*color, 1)
    w = Wiring(mat)
    dim = w.nodes.new("ShaderNodeAttribute")
    dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
    w.put(shader.inputs["Emission Strength"], w.calc("MULTIPLY", dim.outputs["Fac"], strength))
    # The light comes from real lamps next to it.
    mat.cycles.emission_sampling = "NONE"
    return mat


# ---------------------------------------------------------------- light

def spot(film, at, aim, watts, color=SODIUM, angle=95, size=0.10, blend=0.55):
    light = bpy.data.lights.new("spot", "SPOT")
    light.energy, light.color, light.spot_size, light.spot_blend = watts, color, math.radians(angle), blend
    light.shadow_soft_size = size
    obj = bpy.data.objects.new("spot", light)
    obj.rotation_mode = "QUATERNION"
    obj.location = axes(*at)
    obj.rotation_quaternion = (axes(*aim) - axes(*at)).to_track_quat("-Z", "Y")
    film.scene.collection.objects.link(obj)
    return obj


def panel(film, at, aim, watts, color=WARM, size=(1.0, 0.4)):
    """A soft light without a visible source."""
    light = bpy.data.lights.new("panel", "AREA")
    light.shape, light.size, light.size_y = "RECTANGLE", *size
    light.energy, light.color = watts, color
    obj = bpy.data.objects.new("panel", light)
    obj.rotation_mode = "QUATERNION"
    obj.location = axes(*at)
    obj.rotation_quaternion = (axes(*aim) - axes(*at)).to_track_quat("-Z", "Y")
    obj.visible_camera = obj.visible_glossy = False
    film.scene.collection.objects.link(obj)
    return obj


def shaft(film, at, aim, length, start, end, color=SODIUM, power=0.5):
    """The beam a lamp draws into dusty air. A glowing cone instead of a volume, which would cost ten times as much."""
    at, way = Vector(at), (Vector(aim) - Vector(at)).normalized()
    side = way.orthogonal().normalized()
    up = way.cross(side)
    rows, sides = 14, 48
    points = [at + way * length * i / (rows - 1) + (side * math.cos(math.tau * k / sides) + up * math.sin(math.tau * k / sides))
              * (start + (end - start) * i / (rows - 1)) for i in range(rows) for k in range(sides)]
    faces = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k)
             for i in range(rows - 1) for k in range(sides)]
    mat = bpy.data.materials.new("shaft")
    mat.cycles.emission_sampling = "NONE"
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    out = nodes["Material Output"]
    w = Wiring.__new__(Wiring)
    w.nodes, w.links = nodes, links
    fade = nodes.new("ShaderNodeAttribute")
    fade.attribute_name = "fade"
    facing = nodes.new("ShaderNodeLayerWeight")
    facing.inputs["Blend"].default_value = 0.5
    middle = w.calc("POWER", w.calc("SUBTRACT", 1.0, facing.outputs["Facing"]), 3.0)
    dust = w.ramp(w.noise(w.where(), 0.9, 5, 0.6), 0.30, 0.72, 0.45, 1.25)
    dim = nodes.new("ShaderNodeAttribute")
    dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
    amount = w.calc("MULTIPLY", w.calc("MULTIPLY", w.calc("MULTIPLY", middle, fade.outputs["Fac"]), dust),
                    w.calc("MULTIPLY", dim.outputs["Fac"], power))
    light, clear, both = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeAddShader")
    light.inputs[0].default_value = (*color, 1)
    links.new(amount, light.inputs[1])
    links.new(light.outputs[0], both.inputs[0])
    links.new(clear.outputs[0], both.inputs[1])
    links.new(both.outputs[0], out.inputs["Surface"])
    obj = film.shape(points, faces, color, material=mat)
    fades = [(1 - i / (rows - 1)) ** 1.6 * min(1.0, 0.25 + i / 2) for i in range(rows) for _ in range(sides)]
    obj.data.attributes.new("fade", "FLOAT", "POINT").data.foreach_set("value", fades)
    obj.visible_diffuse = obj.visible_glossy = obj.visible_shadow = obj.visible_transmission = False
    return obj


def lantern(film, at, aim, watts, color=SODIUM, size=0.24, angle=105, beam=0.0, reach=5.5, glare=30):
    """A dish lamp with its bulb. Returns what has to be keyed to switch it: (light, bulb, beam)."""
    way = (Vector(aim) - Vector(at)).normalized()
    Pile().turned(at, way, [(-size * 1.25, size * 0.22), (-size * 1.2, size * 0.34), (-size * 0.75, size * 0.36), (-size * 0.7, size * 0.52),
                            (-size * 0.1, size * 0.98), (0, size), (size * 0.05, size), (size * 0.05, size * 0.93), (-size * 0.08, size * 0.88),
                            (-size * 0.5, size * 0.4)]).build(film, steel((0.085, 0.075, 0.060), 0.55, 0.4), name="lantern")
    bulb = Pile().turned(Vector(at) - way * size * 0.16, way, [(-0.01, size * 0.78), (0, size * 0.80), (0.012, size * 0.74), (0.03, size * 0.45)]
                         ).build(film, glow(color, glare), name="bulb")
    light = spot(film, Vector(at) + way * size * 0.1, aim, watts, color, angle, size * 0.7)
    cone = shaft(film, Vector(at) + way * size * 0.02, aim, reach, size * 0.85, size * 0.85 + reach * 0.42, color, beam) if beam else None
    return light, bulb, cone


def switch(film, lamp, frames):
    """{frame: brightness 0 to 1} for a lantern."""
    light, bulb, cone = lamp
    full = light.data.energy
    for f, u in frames.items():
        film.key(f, full * u, light=light)
        film.key(f, u, lamps=bulb)
        if cone:
            film.key(f, u, lamps=cone)
    light.data.energy = full


def motes(film, centre, spread, count, frames, color=(1.0, 0.72, 0.42), size=(0.0004, 0.0013), power=0.7, drift=(0.05, 0.03, 0.02)):
    """Dust floating in the light, close to the lens."""
    dice = film.random
    for _ in range(count):
        at = tuple(c + dice.uniform(-s, s) for c, s in zip(centre, spread))
        way = tuple(d * dice.uniform(-1.2, 1.2) for d in drift)
        dot = film.ball(dice.uniform(*size), color, power * dice.choice((0.35, 0.6, 1.0)))
        film.place(dot, 0, at)
        film.place(dot, frames, kit.add(at, way, frames / 24))
        dot.visible_shadow = dot.visible_diffuse = False


# ---------------------------------------------------------------- the hall

def octagon(wide, low, high, cut):
    """Corners of a gate, counterclockwise from the lower left."""
    return [(-wide + cut * 0.55, low), (wide - cut * 0.55, low), (wide, low + cut * 0.55), (wide, high - cut), (wide - cut, high),
            (-wide + cut, high), (-wide, high - cut), (-wide, low + cut * 0.55)]


def portal(pile, z, deep=0.34, thick=0.42):
    """One frame of the hall: box girders along an octagon, stiffened at the corners."""
    ring = octagon(WIDE - 0.15, -0.05, HIGH - 0.15, 2.3)
    for i in range(1, 8):
        (x0, y0), (x1, y1) = ring[i], ring[(i + 1) % 8]
        pile.bar((x0, y0, z), (x1, y1, z), deep, thick, (0, 0, 1))
        pile.bar((x0, y0, z), (x1, y1, z), deep + 0.10, thick * 0.35, (0, 0, 1))
    for x, y in ring[2:]:
        pile.box((x * 0.985, y * 0.985, z), (0.30, 0.30, deep * 0.5 + 0.075), (0, 0, 22.5))
        for a in range(0, 360, 60):
            pile.box((x * 0.985 + 0.2 * math.cos(math.radians(a)), y * 0.985 + 0.2 * math.sin(math.radians(a)), z + deep * 0.5 + 0.08),
                     (0.022, 0.022, 0.022))


def grating(film, x0, x1, z0, z1, y=0.0):
    """Walk-on grid. One square metre is built once and laid out as often as needed."""
    key = "grating"
    if key not in film.meshes:
        tile = Pile()
        for i in range(26):
            tile.box((-0.5 + (i + 0.5) / 26, -0.016, 0), (0.0022, 0.016, 0.5))
        for i in range(9):
            tile.box((0, -0.005, -0.5 + (i + 0.5) / 9), (0.5, 0.004, 0.004))
        for side in (-1, 1):
            tile.box((side * 0.497, -0.018, 0), (0.004, 0.018, 0.5)).box((0, -0.018, side * 0.497), (0.5, 0.018, 0.004))
        obj = tile.build(film, steel((0.12, 0.10, 0.08), 0.45, 0.6, 0.8, 0.5))
        film.meshes[key] = obj.data
        bpy.data.objects.remove(obj)
    for i in range(round(x1 - x0)):
        for k in range(round(z1 - z0)):
            obj = bpy.data.objects.new("grating", film.meshes[key])
            obj.location = axes(x0 + i + 0.5, y, z0 + k + 0.5)
            film.scene.collection.objects.link(obj)


def barrel(pile, at, size=1.0):
    pile.turned(at, (0, 1, 0), [(0, 0.27), (0.02, 0.29), (0.28, 0.29), (0.29, 0.305), (0.32, 0.305), (0.33, 0.29), (0.58, 0.29), (0.59, 0.305),
                                (0.62, 0.305), (0.63, 0.29), (0.88, 0.29), (0.90, 0.30), (0.92, 0.28), (0.90, 0.26)] if size == 1.0 else
                [(a * size, r * size) for a, r in ((0, 0.27), (0.02, 0.29), (0.58, 0.29), (0.60, 0.30), (0.62, 0.28))])


def bottle(pile, at):
    pile.turned(at, (0, 1, 0), [(0, 0.10), (0.02, 0.115), (1.15, 0.115), (1.24, 0.095), (1.30, 0.045), (1.33, 0.04), (1.34, 0.055),
                                (1.42, 0.055), (1.43, 0.03)])


def chest(pile, at, half, yaw=0.0):
    """A transport box with corner posts, ribs and latches."""
    x, y, z = at
    a, b, c = half
    m = Matrix.Rotation(math.radians(yaw), 3, "Y")
    put = lambda p, h: pile.box(Vector((x, y + b, z)) + m @ Vector(p), h, (yaw, 0, 0))
    put((0, 0, 0), (a, b, c))
    for i in (-1, 1):
        for k in (-1, 1):
            put((i * a, 0, k * c), (0.045, b + 0.015, 0.045))
        put((0, i * (b - 0.05), 0), (a + 0.015, 0.03, c + 0.015))
    for i in range(-1, 2):
        put((i * a * 0.5, 0, 0), (0.025, b * 0.8, c + 0.02))
    put((a * 0.25, b * 0.45, c + 0.025), (0.07, 0.05, 0.02))
    put((-a * 0.25, b * 0.45, c + 0.025), (0.07, 0.05, 0.02))


def hall(film, frames, gate_open=None, props=True, floor_until=GATE):
    """Dock two. `gate_open` is {frame: height in metres} for the gate. Returns the lamps by name."""
    dice = film.random
    film.scene.view_settings.exposure = 0.45
    frame_paint, wall_paint = steel((0.175, 0.080, 0.034), 0.62, 0.45), steel((0.105, 0.088, 0.066), 0.60, 0.35)
    dark, ochre = steel((0.050, 0.047, 0.043), 0.40, 0.5), steel((0.42, 0.205, 0.040), 0.45, 0.5)

    # Portals, longitudinal girders, ceiling.
    frames_pile = Pile()
    for z in (7.5, 4.0, 0.5, -3.0, -6.5, -10.0):
        portal(frames_pile, z)
    frames_pile.build(film, frame_paint, 0.012)
    lattice = Pile()
    for x in (-4.6, 4.6):
        lattice.truss((x, HIGH - 1.45, BACK), (x, HIGH - 1.45, GATE), 0.85, 0.10, step=0.9)
    for z in (5.8, 2.2, -1.2, -4.8, -8.2, -12.0):
        lattice.truss((-4.6, HIGH - 1.0, z), (4.6, HIGH - 1.0, z), 0.62, 0.07, step=0.75)
    for side in (-1, 1):
        lattice.truss((side * (WIDE - 0.25), 3.1, BACK), (side * (WIDE - 0.25), 3.1, GATE), 0.8, 0.08, step=0.9)
    lattice.build(film, frame_paint, 0.006)
    ceiling = Pile()
    for i in range(12):
        ceiling.box((-6.4 + i * 1.165, HIGH + 0.25 + 0.03 * (i % 2), (BACK + GATE) / 2), (0.55, 0.05, (BACK - GATE) / 2))
    ceiling.build(film, dark, 0.01)

    # Walls: heavy plates with ribs, some dented out.
    walls = Pile()
    for side in (-1, 1):
        for k in range(15):
            z = BACK - 0.8 - k * 1.6
            for y, h in ((1.0, 0.98), (3.0, 0.96), (5.0, 0.98), (6.9, 0.85)):
                walls.box((side * (WIDE + 0.20 + dice.uniform(0, 0.05)), y, z), (0.08, h, 0.775), (dice.uniform(-0.5, 0.5), 0, dice.uniform(-0.4, 0.4)))
            walls.box((side * (WIDE + 0.08), 3.5, z + 0.8), (0.05, 3.6, 0.05))
    for k in range(9):
        walls.box((-6.4 + 1.6 * k, HIGH / 2, BACK + 0.2), (0.77, HIGH / 2, 0.08))
    walls.build(film, wall_paint, 0.014)

    # Pipes and cable looms.
    pipes, looms = Pile(), Pile()
    for side in (-1, 1):
        for y, r, off in ((5.55, 0.16, 0.35), (5.15, 0.10, 0.28), (2.70, 0.07, 0.20), (2.52, 0.05, 0.18), (0.45, 0.09, 0.25)):
            x = side * (WIDE - off)
            pipes.pipe([(x, y, BACK), (x, y, -4.0), (x, y, GATE)], r)
            for z in np.arange(BACK - 1, GATE, -2.3):
                pipes.turned((x, y, z), (0, 0, 1), [(0, r * 1.05), (0.001, r * 1.35), (0.07, r * 1.35), (0.071, r * 1.05)])
        for n in range(7):
            z = 6 - 2.6 * n + dice.uniform(-0.6, 0.6)
            for i in range(3):
                looms.pipe(hanging((side * 4.6, HIGH - 1.4, z + 0.1 * i), (side * dice.uniform(1.4, 3.6), HIGH - 1.0, z + dice.uniform(-1.4, 1.4)),
                                   dice.uniform(0.35, 1.0)), dice.uniform(0.014, 0.032), 8)
    pipes.build(film, steel((0.12, 0.085, 0.055), 0.65, 0.5))
    looms.build(film, rubber())

    # Floor: plates around the pit, grating where one walks.
    ground = floor_steel()
    plates = Pile()
    for x0, x1, z0, z1 in ((-WIDE - 0.2, -3, floor_until, BACK), (3, WIDE + 0.2, floor_until, BACK), (-3, 3, floor_until, -7), (-3, 3, 4, BACK)):
        plates.box(((x0 + x1) / 2, -0.05, (z0 + z1) / 2), ((x1 - x0) / 2, 0.05, (z1 - z0) / 2))
    plates.build(film, ground)
    grating(film, -3, -1.5 + 0.5, -7, 4)
    grating(film, 1, 3, -7, 4)
    grating(film, -1, 1, -7, -2)
    grating(film, -1, 1, 3, 4)
    under = Pile()
    under.box((0, -1.6, -1.5), (3.2, 0.05, 5.7))
    for x in (-3, -1, 1, 3):
        under.box((x, -0.10, -1.5), (0.05, 0.085, 5.5))
    for z in range(-7, 5):
        for side in (-1, 1):
            under.box((side * 2, -0.12, z), (1.0, 0.06, 0.04))
        if z <= -2 or z >= 3:
            under.box((0, -0.12, z), (1.0, 0.06, 0.04))
    for k in range(4):
        under.pipe([(-2.6 + 0.35 * k, -0.9 - 0.12 * k, 4), (-2.6 + 0.35 * k, -0.9 - 0.12 * k, -7)], 0.07 + 0.02 * k)
    under.build(film, dark)
    # Something works down there and shines up through the grid.
    for x, z, watts in ((-2.1, -4.6, 60), (1.9, -2.2, 45), (2.2, -6.2, 60), (-2.0, 1.6, 35)):
        spot(film, (x, -1.45, z), (x, 2, z), watts, SODIUM, 130, 0.12)

    # Gate wall: an octagonal hole, a heavy frame, the shutter behind it.
    hole, rim = octagon(3.9, 0.02, 5.5, 1.5), octagon(4.35, -0.35, 5.95, 1.65)
    border = [(-WIDE - 0.3, -0.4), (WIDE + 0.3, -0.4), (WIDE + 0.3, 1.0), (WIDE + 0.3, HIGH - 1), (WIDE + 0.3, HIGH + 0.4), (-WIDE - 0.3, HIGH + 0.4),
              (-WIDE - 0.3, HIGH - 1), (-WIDE - 0.3, 1.0)]

    def ring_wall(inner, outer, front, back):
        points = [(x, y, z) for z in (front, back) for loop in (inner, outer) for x, y in loop]
        faces = []
        for i in range(8):
            j = (i + 1) % 8
            faces += [(i, j, 8 + j, 8 + i), (16 + i, 24 + i, 24 + j, 16 + j), (i, 16 + i, 16 + j, j), (8 + i, 8 + j, 24 + j, 24 + i)]
        return Pile().add(points, faces)

    ring_wall(rim, border, GATE, GATE - 0.4).build(film, wall_paint, 0.02)
    ring_wall(hole, rim, GATE + 0.28, GATE - 0.55).build(film, frame_paint, 0.045)
    studs = Pile()
    for i in range(1, 8):
        (x0, y0), (x1, y1) = [(h[0] * 0.5 + r[0] * 0.5, h[1] * 0.5 + r[1] * 0.5) for h, r in ((hole[i], rim[i]), (hole[(i + 1) % 8], rim[(i + 1) % 8]))]
        for u in np.linspace(0.1, 0.9, max(2, int(math.dist((x0, y0), (x1, y1)) / 0.45))):
            studs.turned((x0 + (x1 - x0) * u, y0 + (y1 - y0) * u, GATE + 0.28), (0, 0, 1), [(0, 0.05), (0.03, 0.05), (0.04, 0.035)], 8)
    studs.build(film, dark)
    shutter = Pile()
    for k in range(9):
        shutter.box((0, 0.36 + 0.70 * k, 0), (4.6, 0.335, 0.07 + 0.02 * (k % 2)))
        for x in (-3, -1, 1, 3):
            shutter.box((x, 0.36 + 0.70 * k, 0.12), (0.09, 0.30, 0.05))
    door = shutter.build(film, wall_paint, 0.02, name="gate")
    for f, height in (gate_open or {0: 0.0}).items():
        film.place(door, f, (0, height, GATE - 0.75))

    # Travelling crane with its claw, parked over the pit.
    crane = Pile()
    for z in (-5.45, -6.15):
        crane.bar((-6.2, HIGH - 1.75, z), (6.2, HIGH - 1.75, z), 0.16, 0.42)
    for x in (-5.0, 5.0):
        crane.box((x, HIGH - 1.62, -5.8), (0.42, 0.26, 0.62))
    crane.build(film, ochre, 0.012)

    lamps = {}
    if props:
        clutter(film)
    for name, at, aim, watts, beam in (
            ("over", (-1.55, 5.75, -4.6), (-0.9, 0, -2.2), 900, 0.20),
            ("right", (3.1, 5.85, -1.2), (2.2, 0, -1.6), 700, 0.14),
            ("far left", (-3.0, 5.85, -8.2), (-2.4, 0, -8.6), 800, 0.16),
            ("far right", (3.0, 5.85, -10.6), (2.6, 0, -10.2), 800, 0.16),
            ("back", (-2.8, 5.85, 3.6), (-2.2, 0, 2.6), 420, 0.0)):
        lamps[name] = lantern(film, at, aim, watts, beam=beam)
        rod = Pile().bar((at[0], at[1] + 0.28, at[2]), (at[0], HIGH - 0.7, at[2]), 0.035, 0.035, (1, 0, 0))
        rod.build(film, dark)
    # What the floor throws back up: without it the trusses are black against black.
    for z in (-2.5, -8.5):
        panel(film, (0, 0.6, z), (0, 7, z - 1.5), 210, (1.0, 0.70, 0.42), (5.0, 4.0))
    # Grey light from a skylight nobody has cleaned, so that not everything is orange.
    panel(film, (4.5, 7.0, -7.0), (-3.5, 1.5, -9.0), 620, (0.74, 0.82, 0.93), (3.0, 6.0))
    # Small amber lamps on the frames: they give the depth its rhythm.
    dots = Pile()
    for z in (-3.0, -6.5, -10.0):
        for side in (-1, 1):
            dots.box((side * (WIDE - 0.42), 2.25, z), (0.05, 0.09, 0.14))
            glowing = film.lamp(SODIUM, 0.10)
            film.place(glowing, 0, (side * (WIDE - 0.62), 2.25, z + 0.05))
            film.key(0, 26, light=glowing)
    for x in (-0.36, 0, 0.36):
        dots.box((x, 6.22, GATE + 0.30), (0.09, 0.05, 0.05))
    dots.build(film, glow(SODIUM, 9))
    return lamps


def claw(film):
    """The gripper that set the capsule down. Its origin is the trolley, it hangs 1.9 metres below."""
    ochre, dark = steel((0.42, 0.205, 0.040), 0.5, 0.5), steel((0.055, 0.050, 0.045), 0.35, 0.6, 0.6)
    body, arms = Pile(), Pile()
    body.box((0, -0.05, 0), (0.42, 0.22, 0.34)).box((0, -0.98, 0), (0.26, 0.20, 0.26)).box((0, -1.24, 0), (0.17, 0.10, 0.17))
    for x in (-0.16, 0.16):
        arms.pipe([(x, -0.2, 0.05), (x, -0.85, 0.05)], 0.035)
    for k in range(3):
        a = math.tau * k / 3 + 0.5
        out = lambda r, y: (r * math.cos(a), y, r * math.sin(a))
        body.bar(out(0.14, -1.24), out(0.44, -1.46), 0.11, 0.13, (0, 1, 0)).bar(out(0.44, -1.44), out(0.36, -1.88), 0.10, 0.12, (1, 0, 1))
        arms.pipe([out(0.24, -1.02), out(0.40, -1.40)], 0.026)
        arms.turned(out(0.44, -1.45), (-math.sin(a), 0, math.cos(a)), [(-0.08, 0.05), (-0.075, 0.06), (0.075, 0.06), (0.08, 0.05)])
    hoses = Pile()
    for n in range(4):
        a = 0.4 + 1.5 * n
        hoses.pipe([(0.30 * math.cos(a) + 0.18 * math.sin(math.pi * u) * math.cos(a), -0.15 - 0.80 * u - 0.35 * math.sin(math.pi * u),
                     0.30 * math.sin(a) + 0.22 * math.sin(math.pi * u) * math.sin(a)) for u in np.linspace(0, 1, 20)], 0.018, 8)
    main = body.build(film, ochre, 0.012)
    ropes = Pile()
    for x in (-0.24, 0.24):
        ropes.pipe([(x, 0.1, 0), (x * 0.8, 4.0, 0)], 0.011, 6)
    for piece in (arms.build(film, dark), hoses.build(film, rubber()), ropes.build(film, dark)):
        film.attach(piece, main)
    return main


def clutter(film):
    """What stands around in a dock that nobody tidies up."""
    dice = film.random
    grey, olive, red = steel((0.13, 0.115, 0.09), 0.5, 0.4), steel((0.085, 0.080, 0.045), 0.5, 0.45), steel((0.20, 0.045, 0.022), 0.55, 0.5)
    boxes, drums, bottles, hoses = Pile(), Pile(), Pile(), Pile()
    for side in (-1, 1):
        z = 6.5
        while z > GATE + 1.6:
            kind = dice.random()
            if kind < 0.45:
                half = (dice.uniform(0.35, 0.6), dice.uniform(0.28, 0.5), dice.uniform(0.4, 0.65))
                x = side * (WIDE - 0.75 - half[0])
                chest(boxes, (x, 0, z), half, 90 * side + dice.uniform(-9, 9))
                if dice.random() < 0.6:
                    chest(boxes, (x + side * 0.1, half[1] * 2 + 0.02, z), (half[0] * 0.75, half[1] * 0.7, half[2] * 0.7), 90 * side + dice.uniform(-20, 20))
                z -= half[2] * 2 + dice.uniform(0.2, 0.7)
            elif kind < 0.75:
                for k in range(dice.randint(2, 4)):
                    barrel(drums, (side * (WIDE - 0.75 - 0.62 * (k // 2)), 0, z - 0.62 * (k % 2)))
                z -= 1.5
            else:
                for k in range(4):
                    bottle(bottles, (side * (WIDE - 0.55), 0, z - 0.27 * k))
                z -= 1.4
    for _ in range(7):
        x, z = dice.choice((-1, 1)) * dice.uniform(3.4, 5.2), dice.uniform(-11, 3)
        turns = [(x + (0.32 + 0.02 * math.sin(3 * a)) * math.cos(a), 0.03 + 0.012 * a, z + 0.32 * math.sin(a)) for a in np.linspace(0, dice.uniform(12, 20), 90)]
        hoses.pipe(turns, 0.024, 8)
    boxes.build(film, olive, 0.010)
    drums.build(film, red)
    bottles.build(film, grey)
    hoses.build(film, rubber(0.024))


# ---------------------------------------------------------------- the capsule, opened

# The hatch lies in a plane: centre, the way out of it, and up along it.
LEAN = math.radians(25)
if bpy:
    HATCH = Vector((0, 1.13, -1.27))
    OUT, UP = Vector((0, math.sin(LEAN), -math.cos(LEAN))), Vector((0, math.cos(LEAN), math.sin(LEAN)))


def hatch_point(x, up, out=0.0):
    return tuple(HATCH + Vector((x, 0, 0)) + UP * up + OUT * out)


def loop(half_wide, half_high, count=72, power=3.2):
    """A rounded rectangle, as hatches are."""
    spots = []
    for k in range(count):
        a = math.tau * k / count
        c, s = math.cos(a), math.sin(a)
        spots.append((half_wide * math.copysign(abs(c) ** (2 / power), c), half_high * math.copysign(abs(s) ** (2 / power), s)))
    return spots


def rings(rows, power=3.2, count=72):
    """Points and faces through loops (half width, half height, out)."""
    points = [hatch_point(x, y, out) for a, b, out in rows for x, y in loop(a, b, count, power)]
    faces = [(i * count + k, i * count + (k + 1) % count, (i + 1) * count + (k + 1) % count, (i + 1) * count + k)
             for i in range(len(rows) - 1) for k in range(count)]
    return points, faces


def nest(film):
    """The capsule from within: padded walls, the frame of the hatch, its seal and the dead panels."""
    dark = steel((0.030, 0.031, 0.034), 0.12, 0.55, 0.6, 0.3)
    bare = steel((0.16, 0.155, 0.15), 0.22, 0.6, 0.9, 0.3)
    Pile().add(*rings([(0.50, 0.285, 0.055), (0.55, 0.335, 0.055), (0.56, 0.345, 0.03), (0.56, 0.345, -0.02)])).build(film, bare)
    Pile().add(*rings([(0.505, 0.29, 0.050), (0.488, 0.273, 0.040), (0.482, 0.267, 0.020), (0.488, 0.273, 0.000), (0.505, 0.29, -0.010)])
               ).build(film, rubber(0.012))
    Pile().add(*rings([(0.50, 0.285, -0.008), (0.535, 0.315, -0.030), (0.545, 0.325, -0.070), (0.60, 0.365, -0.085), (0.64, 0.40, -0.16)])
               ).build(film, dark)
    # Quilted padding, ribs every hand's breadth.
    rows = []
    for i in range(64):
        d = 0.16 + 0.016 * i
        rows.append((0.64 + 0.16 * (d - 0.16) + 0.016 * abs(math.sin(math.pi * i / 7.5)), 0.40 + 0.24 * (d - 0.16) + 0.016 * abs(math.sin(math.pi * i / 7.5)), -d))
    pad = material("padding", (0.030, 0.028, 0.027), 0.72, Sheen_Weight=0.2)
    w = Wiring(pad)
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(w.where(), 260, 5), 0.4, 0.0012, w.bump(w.noise(w.where(), 14, 5), 0.5, 0.012)))
    Pile().add(*rings(rows)).build(film, pad)
    bolts = Pile()
    for k, (x, y) in enumerate(loop(0.575, 0.350, 30, 3.2)):
        bolts.turned(hatch_point(x, y, -0.078), tuple(-OUT), [(0, 0.011), (0.006, 0.011), (0.008, 0.008), (0.0081, 0.004), (0.005, 0.0035)], 6)
    bolts.build(film, bare)
    # Cable looms and two panels that no longer say anything.
    cables = Pile()
    for side in (-1, 1):
        for n in range(3):
            cables.pipe([hatch_point(side * (0.655 + 0.012 * n), -0.36 + 0.72 * u, -0.18 - 0.02 * n - 0.10 * math.sin(math.pi * u) - 0.006 * math.sin(17 * u + n))
                         for u in np.linspace(0, 1, 30)], 0.0055 + 0.0015 * n, 8)
    cables.build(film, rubber(0.02))
    boxes = Pile()
    for side in (-1, 1):
        middle = HATCH + Vector((side * 0.635, 0, 0)) - OUT * 0.27
        boxes.box(tuple(middle), (0.022, 0.115, 0.080), (0, 25, side * -4))
        for k in range(4):
            boxes.box(tuple(middle + UP * (-0.075 + 0.05 * k) - Vector((side * 0.026, 0, 0)) - OUT * 0.05), (0.008, 0.010, 0.010), (0, 25, 0))
    boxes.build(film, dark, 0.003)
    # The last cyan of the Wraith: a seam around the frame.
    seam = Pile().add(*rings([(0.5475, 0.3275, -0.072), (0.5525, 0.3315, -0.0735), (0.5575, 0.3355, -0.0760)])).build(film, glow((0.10, 0.80, 1.0), 9), name="seam")
    return seam


def lid(film):
    """The smoked glass of the hatch in its frame. The origin is the hinge at the upper edge."""
    hinge = HATCH + UP * 0.31 + OUT * 0.06
    shift = lambda piled: Pile().add([Vector(p) - hinge for p in piled[0]], piled[1])
    bare = steel((0.10, 0.10, 0.105), 0.25, 0.6, 0.85, 0.3)
    frame = shift(rings([(0.455, 0.245, 0.062), (0.545, 0.33, 0.062), (0.55, 0.335, 0.068), (0.55, 0.335, 0.095), (0.54, 0.325, 0.105), (0.46, 0.25, 0.105),
                         (0.455, 0.245, 0.10), (0.455, 0.245, 0.062)])).build(film, bare)
    # Glass: a flat dome. Soot and frost on it, mostly transparent.
    rows, count = 14, 72
    points, faces = [], []
    for i in range(rows):
        r = i / (rows - 1)
        for x, y in loop(0.46 * r, 0.25 * r, count, 2.0 + 1.2 * r):
            points.append(Vector(hatch_point(x, y, 0.085 + 0.075 * (1 - r * r))) - hinge)
    faces = [(i * count + k, i * count + (k + 1) % count, (i + 1) * count + (k + 1) % count, (i + 1) * count + k)
             for i in range(rows - 1) for k in range(count)]
    mat = bpy.data.materials.new("smoked glass")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    w = Wiring(mat)
    where = w.where()
    clear, gloss, soot = nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeBsdfGlossy"), nodes.new("ShaderNodeBsdfDiffuse")
    clear.inputs[0].default_value = (0.36, 0.30, 0.25, 1)
    gloss.inputs["Roughness"].default_value = 0.10
    soot.inputs[0].default_value = (0.045, 0.034, 0.026, 1)
    first, second = nodes.new("ShaderNodeMixShader"), nodes.new("ShaderNodeMixShader")
    edge = nodes.new("ShaderNodeLayerWeight")
    edge.inputs["Blend"].default_value = 0.25
    links.new(edge.outputs["Fresnel"], first.inputs[0])
    links.new(clear.outputs[0], first.inputs[1])
    links.new(gloss.outputs[0], first.inputs[2])
    smears = w.ramp(w.calc("ADD", w.calc("MULTIPLY", w.noise(where, 5, 9, 0.72), 0.7), w.calc("MULTIPLY", w.noise(where, 60, 6, 0.7, (1, 0.25, 0.25)), 0.3)),
                    0.40, 0.66, 0.10, 0.88)
    links.new(smears, second.inputs[0])
    links.new(first.outputs[0], second.inputs[1])
    links.new(soot.outputs[0], second.inputs[2])
    links.new(second.outputs[0], nodes["Material Output"].inputs["Surface"])
    pane = film.shape(points, faces, (0, 0, 0), material=mat)
    film.attach(pane, frame)
    grips = Pile()
    for side in (-1, 1):
        at = Vector((side * 0.22, 0, 0)) - UP * 0.56 + OUT * 0.05
        grips.pipe([tuple(at + Vector((side * -0.07, 0, 0))), tuple(at + Vector((side * -0.06, 0, 0)) + OUT * 0.05),
                    tuple(at + Vector((side * 0.06, 0, 0)) + OUT * 0.05), tuple(at + Vector((side * 0.07, 0, 0)))], 0.011, 10)
    film.attach(grips.build(film, bare), frame)
    film.place(frame, 0, tuple(hinge))
    return frame


def raise_lid(film, frame, f, degrees):
    film.place(frame, f, turn=((1, 0, 0), degrees))


def on_lid(degrees, x, down, out=0.0):
    """A place on the lid when it stands open by so many degrees; `down` is measured from the hinge."""
    a = math.radians(degrees)
    p = Vector((x, 0, 0)) - UP * down + OUT * out
    y, z = p.y * math.cos(a) - p.z * math.sin(a), p.y * math.sin(a) + p.z * math.cos(a)
    return tuple(HATCH + UP * 0.31 + OUT * 0.06 + Vector((p.x, y, z)))


def in_hatch(x, y, z):
    return y > 0.55 and z < -1.05 and abs(x) < 0.70


def shell(film):
    """The capsule from outside, its glass gone, a dark hole and the frame in its place, clamped into the pit."""
    hull = film.model(*kit.CAPSULE, part=lambda x, y, z, _: not in_hatch(x, y, z))
    film.place(hull, 0, CAPSULE_AT, size=kit.CAPSULE_SIZE)
    film.key(0, 0.0, lamps=hull)
    return hull


# ---------------------------------------------------------------- Voss at work

def line(name):
    """Where the recording of a line lies: with the game once it is approved, until then beside the films."""
    done = f"public/assets/sfx/kestrel_wake_{name}.mp3"
    return done if (ROOT / done).is_file() else f".tmp/film/stimmen/kestrel_wake_{name}.mp3"


def talk(he, lines, step=2):
    """His mask moves with his voice: {name of the line: frame on which it starts}. A line may have begun before the shot."""
    import aud
    loud = {}
    for name, start in lines.items():
        sound = aud.Sound.file(str(ROOT / line(name)))
        samples, each = np.asarray(sound.data(), dtype=float).reshape(-1, sound.specs[1])[:, 0], sound.specs[0] / FPS
        level = np.array([np.sqrt(np.mean(samples[int(k * each):int((k + 1) * each) + 1] ** 2)) for k in range(int(len(samples) / each))])
        level = np.clip(level / max(1e-6, np.percentile(level, 95)), 0, 1) ** 0.8
        for k in range(0, len(level), step):
            if start + k >= 0:
                loud[start + k] = float(level[k:k + 3].mean())
        loud[start + len(level) + 2] = 0.0
    he.speak(loud)


def steady(points):
    """Like kit.gliding, but it comes to rest at every point: a hand that arrives somewhere."""
    def at(f):
        if f <= points[0][0]:
            return points[0][1]
        for (t0, p0), (t1, p1) in zip(points, points[1:]):
            if f < t1:
                return kit.mix(p0, p1, kit.smooth((f - t0) / (t1 - t0)))
        return points[-1][1]
    return at


def alive(f, seed=0.0):
    """Nobody stands still: breath and small corrections, in degrees."""
    wander = lambda a, b: math.sin(f * a + seed) * 0.6 + math.sin(f * b + 1.7 * seed + 1) * 0.4
    return 0.55 * math.sin(f / 24 * math.tau / 4.1 + seed), wander(0.061, 0.143), wander(0.047, 0.117)


def play(he, film, first, last, turns, hands=None, grip=None, gaze=None, at=None, yaw=None, step=2, seed=0.0):
    """Lets him act. Every value is a function of the frame, in his own coordinates except `at` (game) and `yaw`."""
    scene = []
    for f in sorted({*range(first, last + 1, step), last}):
        breath, sway, nod = alive(f, seed)
        now = {name: tuple(path(f)) for name, path in turns.items()}
        for name, (x, y, z) in (("chest", (breath, 0.25 * sway, 0.3 * nod)), ("neck", (-0.4 * breath, 0.3 * sway, 0.4 * nod)),
                                ("head", (0.7 * nod, 0.5 * sway, 0.7 * sway))):
            if name in now:
                now[name] = kit.add(now[name], (x, y, z))
        scene.append((f, now, {side: tuple(path(f)) for side, path in (hands or {}).items()}))
    # The arms look at the whole scene first, so they never have to change their mind in the middle of a movement.
    ways = he.rehearse([(now, reach) for _, now, reach in scene]) if hands else [None] * len(scene)
    he.faces = {}
    for (f, now, reach), way in zip(scene, ways):
        basis = he.pose(f, reach, {side: tuple(path(f)) for side, path in (grip or {}).items()}, gaze(f) if gaze else None, way, **now)
        he.faces[f] = from_his_eyes(at(f) if at else (0, 0, 0), yaw(f)[0] if yaw else 0.0, he.face(basis))
        if at or yaw:
            film.place(he.root, f, at(f) if at else None, (yaw(f)[0], 0, 0) if yaw else None)


def in_his_eyes(at, yaw, point):
    """A place in the game's coordinates as Voss sees it when he stands at `at`."""
    turn = Matrix.Rotation(math.radians(-yaw), 3, "Z")
    return tuple(turn @ (axes(*point) - axes(*at)))


def from_his_eyes(at, yaw, point):
    """The way back: from his coordinates to the game's. With at = (0, 0, 0) it turns directions."""
    x, y, z = Matrix.Rotation(math.radians(yaw), 3, "Z") @ Vector(point)
    return at[0] + x, at[1] + z, at[2] - y


def torch(film, he, side, over=False):
    """His hand lamp. Returns (light, lens) to switch it. With `over` the beam leaves the fist at the little finger, as one
    holds a lamp beside the head to look into something; otherwise at the thumb."""
    body, s = Pile(), -1 if over else 1
    way = (s, 0, 0)
    body.turned((-0.085 * s, 0, 0), way, [(0, 0.015), (0.004, 0.0185), (0.030, 0.0185), (0.031, 0.0170), (0.120, 0.0170), (0.121, 0.0190), (0.132, 0.0190),
                                      (0.150, 0.0290), (0.176, 0.0300), (0.178, 0.0290), (0.178, 0.0260), (0.168, 0.0240)])
    for k in range(7):
        body.turned(((-0.045 + 0.011 * k) * s, 0, 0), way, [(0, 0.0170), (0.001, 0.0184), (0.005, 0.0184), (0.006, 0.0170)])
    he.carry(body.build(film, steel((0.10, 0.09, 0.075), 0.3, 0.6, 0.8, 0.12)), side)
    lens = Pile().turned((0.084 * s, 0, 0), way, [(0, 0.0245), (0.002, 0.0245), (0.0035, 0.018), (0.004, 0.008)]).build(film, glow(WARM, 13))
    he.carry(lens, side)
    light = bpy.data.lights.new("torch", "SPOT")
    light.color, light.spot_size, light.spot_blend, light.shadow_soft_size, light.energy = WARM, math.radians(46), 0.7, 0.02, 0
    beam = bpy.data.objects.new("torch", light)
    film.scene.collection.objects.link(beam)
    he.carry(beam, side, (0.10 * s, 0, 0), aim=way)
    return beam, lens


def scanner(film, he, side, turn=0.0):
    """The old amber reader of the station: it lies on his fingers like a slate, long side to the thumb. `turn` is how far it
    is turned on the hand, in degrees. Its screen lights whoever looks at it, the pilot sees the hand and the back of it."""
    # In one of the two hands the third axis runs into the palm, so everything is built the other way round.
    way = he.facing(side)
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    # x to the thumb, y to the fingertips, z out of the palm. The back lies on the pads of glove and fingers.
    middle, lift = (0.012, -0.004), -0.010

    def put(pile, x, y, z, a, b, high):
        """A box with its middle at (x, y), `z` above the back of the thing; half sizes along x, y and z."""
        pile.box((middle[0] + x * c - y * s, (lift + z) * way, -(middle[1] + x * s + y * c)), (a, high, b), (turn, 0, 0))

    body, dark = Pile(), Pile()
    put(body, 0, 0, 0.0095, 0.104, 0.060, 0.0075)
    for k in (-1, 1):
        put(dark, 0, k * 0.0625, 0.0095, 0.110, 0.0050, 0.0105)
        put(dark, k * 0.1065, 0, 0.0095, 0.0050, 0.060, 0.0105)
    # The pilot sees its back: ribs, the lid of the battery, a rating plate.
    for k in range(6):
        put(body, 0.090 - 0.011 * k, 0, 0.0012, 0.0028, 0.040, 0.0022)
    put(body, -0.045, 0, 0.0010, 0.036, 0.040, 0.0020)
    put(dark, -0.084, 0, 0.0008, 0.004, 0.012, 0.0022)
    for k in range(4):
        put(dark, -0.093, -0.030 + 0.020 * k, 0.0180, 0.005, 0.0075, 0.0025)
    he.carry(body.build(film, steel((0.105, 0.092, 0.060), 0.40, 0.5, 0.3, 0.12), 0.0022), side)
    he.carry(dark.build(film, rubber(0.020), 0.0022), side)
    glass = Pile()
    put(glass, 0.008, 0, 0.0174, 0.082, 0.049, 0.0008)
    screen = glass.build(film, glow(AMBER, 2.2))
    he.carry(screen, side)
    light = bpy.data.lights.new("screen", "AREA")
    light.shape, light.size, light.size_y, light.color, light.energy = "RECTANGLE", 0.16, 0.10, AMBER, 0
    shine = bpy.data.objects.new("screen", light)
    film.scene.collection.objects.link(shine)
    shine.visible_camera = False
    he.carry(shine, side, (middle[0], middle[1], lift + 0.022), aim=(0, 0, 1))
    return shine, screen


# ---------------------------------------------------------------- the picture as the pilot sees it

def through_lids(source, target, shut):
    """Darkens a frame from above and below as eyelids do; `shut` from 0 (open) to 1."""
    import shutil

    from PIL import Image
    if shut <= 0.001:
        shutil.copyfile(source, target)
        return
    picture = np.asarray(Image.open(source).convert("RGB")).astype(np.float32)
    high, wide = picture.shape[:2]
    y = np.linspace(-1, 1, high)[:, None]
    x = np.linspace(-1, 1, wide)[None, :]
    gap = (1 - shut) * (1.35 - 0.45 * x * x) - 0.12 * shut
    veil = 0.30
    # The upper lid does most of the way.
    light = np.clip((gap + y) / veil + 0.5, 0, 1) * np.clip((gap - y * 0.86 + 0.18 * shut) / veil + 0.5, 0, 1)
    picture *= (light * light * (3 - 2 * light))[..., None]
    # The dark edge would band without a trace of noise.
    picture += np.random.default_rng(7).random(picture.shape) - 0.5
    Image.fromarray(picture.clip(0, 255).astype(np.uint8)).save(target)


def to_face(he, sight):
    """How far his eyes are from the camera, for pull(): a function of the frame."""
    return lambda f: math.dist(sight(f)[0], he.faces[min(he.faces, key=lambda k: abs(k - f))])


def pull(film, camera, distances, stops):
    """Focus by hand: {frame: metres from the lens} on the line of sight, {frame: f-stop}."""
    point = bpy.data.objects.new("focus", None)
    film.scene.collection.objects.link(point)
    point.parent = camera
    for f, metres in distances.items():
        point.location = (0, 0, -metres)
        point.keyframe_insert("location", frame=f)
    lens = camera.data.dof
    lens.use_dof, lens.focus_object = True, point
    for f, stop in stops.items():
        lens.aperture_fstop = stop
        lens.keyframe_insert("aperture_fstop", frame=f)


# ---------------------------------------------------------------- the dead courier's plate

def pose_plate(obj, f, at, right, up):
    """`right` and `up` lie in the plate, in game directions."""
    right, up = axes(*right).normalized(), axes(*up)
    up = (up - right * up.dot(right)).normalized()
    turn = Matrix((right, up.cross(right), up)).transposed().to_quaternion()
    turn.make_compatible(obj.rotation_quaternion)
    obj.location, obj.rotation_quaternion = axes(*at), turn
    obj.keyframe_insert("location", frame=f)
    obj.keyframe_insert("rotation_quaternion", frame=f)


@once
def scorched():
    """Stamped steel, carried for years, one corner burnt black."""
    mat = material("plate", (0.4, 0.37, 0.32), 0.35, 0.95)
    w = Wiring(mat)
    where = w.where()
    parts = w.nodes.new("ShaderNodeSeparateXYZ")
    w.links.new(where, parts.inputs[0])
    burn = w.calc("ADD", w.calc("ADD", w.calc("MULTIPLY", parts.outputs[0], 13.0), w.calc("MULTIPLY", parts.outputs[2], 9.0)),
                  w.calc("MULTIPLY", w.noise(where, 55, 7, 0.7), 1.1))
    burnt = w.ramp(burn, 0.72, 1.05)
    scratch = w.ramp(w.noise(where, 90, 6, 0.7, (1, 1, 9)), 0.50, 0.62)
    dirt = w.ramp(w.noise(where, 70, 8, 0.7), 0.46, 0.68)
    tone = w.blend(scratch, (0.30, 0.27, 0.225), (0.56, 0.52, 0.45))
    tone = w.blend(w.calc("MULTIPLY", dirt, 0.75), tone, (0.075, 0.048, 0.028))
    w.put(w.shader.inputs["Base Color"], w.blend(burnt, tone, (0.012, 0.009, 0.008)))
    w.put(w.shader.inputs["Metallic"], w.calc("SUBTRACT", 0.95, w.calc("MULTIPLY", burnt, 0.7)))
    w.put(w.shader.inputs["Roughness"], w.calc("ADD", w.ramp(scratch, 0, 1, 0.44, 0.24), w.calc("MULTIPLY", burnt, 0.45)))
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 260, 6, 0.65, (1, 1, 4)), 0.35, 0.0006))
    return mat


def plate(film, chain=True, size=1.15):
    """The ID plate Kestrel-04: no letters, but four punched notches for the four."""
    wide, high, thick = 0.0475, 0.030, 0.0016
    outline = [(x, y) for x, y in loop(wide, high, 56, 6.0)]
    holes = [(-0.0225 + 0.015 * k, -0.004, 0.0046) for k in range(4)] + [(-0.0385, 0.0205, 0.0036)]
    curve = bpy.data.curves.new("plate", "CURVE")
    curve.dimensions, curve.fill_mode, curve.extrude = "2D", "BOTH", thick
    curve.bevel_depth, curve.bevel_resolution = 0.0005, 2
    for ring in [outline] + [[(x + r * math.cos(math.tau * k / 24), y + r * math.sin(math.tau * k / 24)) for k in range(24)] for x, y, r in holes]:
        line = curve.splines.new("POLY")
        line.points.add(len(ring) - 1)
        for point, (x, y) in zip(line.points, ring):
            point.co = (x * size, y * size, 0, 1)
        line.use_cyclic_u = True
    raw = bpy.data.objects.new("raw", curve)
    film.scene.collection.objects.link(raw)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(raw.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(raw)
    # The curve lies in XY, the plate stands in XZ with its face to -Y.
    mesh.transform(Matrix.Rotation(math.radians(90), 4, "X"))
    mesh.materials.clear()
    mesh.materials.append(scorched())
    obj = bpy.data.objects.new("plate", mesh)
    obj.rotation_mode = "QUATERNION"
    film.scene.collection.objects.link(obj)
    trim = Pile()
    # A raised rim and two worn lines where the name was filed off.
    edge = [(x * 0.90 * size, y * 0.86 * size, thick * size) for x, y in outline]
    trim.pipe(edge + edge[:2], 0.0007 * size, 6)
    for y, x0, x1 in ((0.0125, -0.026, 0.034), (-0.0170, -0.036, 0.018)):
        trim.box(((x0 + x1) / 2 * size, y * size, thick * size), ((x1 - x0) / 2 * size, 0.0016 * size, 0.0004 * size))
    film.attach(trim.build(film, scorched()), obj)
    if chain:
        beads = Pile()
        for k in range(26):
            u = k / 25
            beads.turned(((-0.0385 - 0.006 * math.sin(2.8 * u) - 0.010 * u) * size, (0.0205 - 0.115 * u) * size, (0.004 + 0.004 * math.sin(6 * u)) * size),
                         (0, 1, 0), [(-0.0019, 0.0006), (-0.0012, 0.0017), (0, 0.0021), (0.0012, 0.0017), (0.0019, 0.0006)], 8)
        film.attach(beads.build(film, scorched()), obj)
    return obj


# Where the reader sits on the lower edge of the hatch, and how it is turned to the pilot.
def reader_frame():
    out = Vector((0.0, 0.50, 0.866))
    up = Vector((0, 0.866, -0.50))
    return HATCH - UP * 0.285 + OUT * 0.085 + Vector((0.05, 0, 0)), Vector((1, 0, 0)), up, out


def reader(film):
    """A dock reader clamped to the hatch. Returns (lamp, its glass) and where the slot is."""
    at, right, up, out = reader_frame()
    place = lambda x, y, z: at + right * x + up * y + out * z
    pitch = -math.degrees(math.atan2(out.y, out.z))
    body, face, rubberised = Pile(), Pile(), Pile()
    put = lambda pile, x, y, z, a, b, c: pile.box(place(x, y, z), (a, b, c), (0, pitch, 0))
    # The housing leaves a slot at the top between its front and its back shell.
    put(body, 0, -0.012, -0.016, 0.105, 0.062, 0.012)
    put(body, 0, -0.022, 0.008, 0.105, 0.052, 0.011)
    for side in (-1, 1):
        put(body, side * 0.082, 0.010, 0.002, 0.023, 0.040, 0.016)
        put(rubberised, side * 0.107, -0.012, -0.004, 0.006, 0.066, 0.022)
    put(face, 0.0, -0.012, 0.0195, 0.052, 0.020, 0.0015)
    for k in range(5):
        put(face, -0.040 + 0.020 * k, -0.052, 0.0195, 0.0065, 0.0065, 0.0025)
    for x in (-0.092, 0.092):
        for y in (-0.064, 0.040):
            face.turned(place(x, y, 0.018), tuple(out), [(0, 0.0052), (0.0022, 0.0052), (0.0030, 0.0040), (0.0031, 0.002), (0.0018, 0.0018)], 6)
    body.build(film, steel((0.20, 0.155, 0.070), 0.42, 0.5, 0.3, 0.12), 0.0025)
    face.build(film, steel((0.045, 0.043, 0.040), 0.25, 0.6, 0.7, 0.08), 0.0008)
    # Lamp in a ring, left of the slot.
    spot_at = place(-0.080, 0.022, 0.018)
    rubberised.turned(spot_at, tuple(out), [(0, 0.0165), (0.006, 0.0165), (0.0075, 0.0150), (0.0072, 0.0125), (0.003, 0.0120)], 28)
    cable = [place(0.11, -0.03, -0.004), place(0.15, -0.035, 0.0), place(0.20, -0.02, -0.02), place(0.28, 0.02, -0.03), place(0.40, 0.09, -0.03), place(0.52, 0.2, -0.03)]
    path = kit.gliding(tuple((10 * i, tuple(p)) for i, p in enumerate(cable)))
    rubberised.pipe([path(0.5 * k) for k in range(101)], 0.0065, 10)
    rubberised.build(film, rubber(0.016), 0.0008)
    glass = Pile().turned(spot_at, tuple(out), [(0.002, 0.0122), (0.0065, 0.0115), (0.0095, 0.0085), (0.0108, 0.0040), (0.0110, 0.0005)], 28).build(
        film, glow(AMBER, 34), name="reader lamp")
    lamp = film.lamp(AMBER, 0.012)
    film.place(lamp, 0, tuple(place(-0.080, 0.022, 0.045)))
    return lamp, glass, place


def locker(film, at, open_path):
    """A steel cabinet with a sliding door. It looks to +X from `at`; hooks and plates inside. `open_path(f)` is 0 to 1."""
    x, y, z = at
    grey, dark = steel((0.115, 0.105, 0.075), 0.55, 0.45), steel((0.050, 0.046, 0.040), 0.45, 0.4)
    case = Pile()
    case.box((x - 0.46, 1.02, z), (0.02, 1.0, 0.62))
    for side in (-1, 1):
        case.box((x - 0.24, 1.02, z + side * 0.62), (0.24, 1.0, 0.022))
    for level in (0.03, 2.02):
        case.box((x - 0.24, level, z), (0.25, 0.03, 0.645))
    for level in (0.62, 1.02):
        case.box((x - 0.26, level, z), (0.19, 0.012, 0.60))
    case.box((x - 0.02, 1.02, z - 0.34), (0.018, 0.98, 0.26))
    for level in (0.08, 1.97):
        case.box((x + 0.03, level, z - 0.28), (0.014, 0.022, 0.92))
    case.bar((x - 0.30, 1.72, z - 0.05), (x - 0.30, 1.72, z + 0.58), 0.016, 0.016)
    case.build(film, grey, 0.006)
    door = Pile()
    door.box((0, 0, 0), (0.016, 0.93, 0.33))
    for level in (-0.6, 0, 0.6):
        door.box((0.018, level, 0), (0.008, 0.045, 0.30))
    door.bar((0.055, -0.02, 0.255), (0.055, 0.24, 0.255), 0.022, 0.022).box((0.035, -0.02, 0.255), (0.025, 0.012, 0.012)).box((0.035, 0.24, 0.255), (0.025, 0.012, 0.012))
    slab = door.build(film, grey, 0.005)
    for f in range(0, film.scene.frame_end + 1, 1):
        u = open_path(f)
        film.place(slab, f, (x + 0.045, 1.02, z + 0.27 - 0.62 * u))
    # Tins, tools, a coil of wire; and the row of plates nobody came back for.
    dice, mess = film.random, Pile()
    for level in (0.05, 0.635, 1.035):
        k = z - 0.02
        while k < z + 0.55:
            wide = dice.uniform(0.05, 0.10)
            tall = dice.uniform(0.10, 0.30)
            if dice.random() < 0.5:
                mess.box((x - 0.24, level + tall / 2, k), (0.09, tall / 2, wide * 0.8), (dice.uniform(-12, 12), 0, 0))
            else:
                mess.turned((x - 0.22, level, k), (0, 1, 0), [(0, wide * 0.8), (tall, wide * 0.8), (tall + 0.01, wide * 0.6)], 18)
            k += wide * 2 + 0.02
    mess.build(film, dark, 0.004)
    tags = []
    for k in range(6):
        tag = plate(film, chain=False)
        pose_plate(tag, 0, (x - 0.255, 1.60 - 0.012 * (k % 3), z + 0.02 + 0.10 * k), (math.sin(0.4 * k), 0, -math.cos(0.4 * k)), (0.02 * (k - 2), 1, 0))
        thread = Pile()
        for off in (-0.012, 0.012):
            thread.pipe([(x - 0.30, 1.715, z + 0.02 + 0.10 * k + off), (x - 0.256, 1.625, z + 0.02 + 0.10 * k)], 0.0015, 5)
        thread.build(film, dark)
        tags.append(tag)
    tube_at = (x - 0.10, 1.96, z + 0.28)
    Pile().box(tube_at, (0.02, 0.012, 0.26)).build(film, glow(WARM, 16))
    light = panel(film, (x - 0.10, 1.93, z + 0.28), (x - 0.22, 1.0, z + 0.28), 0, WARM, (0.10, 0.5))
    return slab, tags, light


def handle(at, u):
    """Where the grip of the sliding door is when it stands open by `u`."""
    return at[0] + 0.045 + 0.060, 1.02 + 0.11, at[2] + 0.27 - 0.62 * u + 0.255


def coaming(film):
    """The hatch frame needs a skirt where it stands on the round hull."""
    Pile().add(*rings([(0.56, 0.345, 0.03), (0.575, 0.36, 0.0), (0.60, 0.40, -0.16), (0.70, 0.52, -0.42)])).build(film, steel((0.040, 0.042, 0.047), 0.2, 0.55, 0.6, 0.4))


# ---------------------------------------------------------------- the wreck yard behind the gate

def torn(cut, wave=0.35, seed=0.0):
    """A test for film.model(part=...): keeps what lies on one side of a ragged break. `cut` is (a, b, c, d) of a plane."""
    a, b, c, d = cut
    return lambda x, y, z, _: a * x + b * y + c * z + d + wave * math.sin(5.1 * x + seed) * math.sin(4.3 * y + 2 * seed) + 0.5 * wave * math.sin(9.7 * z + seed) > 0


def neglect(ship, much=1.0):
    """Years in a yard: faded paint, rust that runs down, dust on everything that looks up. The colours of the ship stay
    readable, so that the pilot knows it again in the hangar."""
    ship.data = ship.data.copy()
    for k, mat in enumerate(ship.data.materials):
        mat = ship.data.materials[k] = mat.copy()
        w = Wiring(mat)
        paint, rough = w.shader.inputs["Base Color"], w.shader.inputs["Roughness"]
        old = paint.links[0].from_socket if paint.is_linked else tuple(paint.default_value)[:3]
        was = rough.links[0].from_socket if rough.is_linked else rough.default_value
        where = w.where()
        up = w.nodes.new("ShaderNodeSeparateXYZ")
        w.links.new(w.nodes.new("ShaderNodeNewGeometry").outputs["Normal"], up.inputs[0])
        broad, fine = w.noise(where, 1.7, 9, 0.70), w.noise(where, 13, 8, 0.70)
        spots = w.ramp(w.calc("ADD", w.calc("MULTIPLY", broad, 0.62), w.calc("MULTIPLY", fine, 0.38)), 0.535 - 0.02 * much, 0.585)
        runs = w.calc("MULTIPLY", w.ramp(w.noise(where, 7.5, 6, 0.6, (1, 1, 0.10)), 0.52, 0.74), 0.55 * much)
        dust = w.calc("MULTIPLY", w.ramp(up.outputs[2], 0.10, 0.85), w.ramp(w.noise(where, 3.4, 9, 0.72), 0.28, 0.62, 0.30, 0.86 * much))
        tone = w.blend(0.34 * much, old, (0.105, 0.088, 0.066))
        tone = w.blend(runs, tone, (0.060, 0.030, 0.014))
        tone = w.blend(w.calc("MULTIPLY", spots, 0.90), tone, w.blend(w.ramp(fine, 0.35, 0.68), (0.050, 0.020, 0.009), (0.20, 0.075, 0.024)))
        w.put(paint, w.blend(dust, tone, (0.170, 0.132, 0.090)))
        w.put(rough, w.calc("MAXIMUM", was, w.calc("ADD", 0.50, w.calc("MULTIPLY", w.calc("MAXIMUM", dust, spots), 0.40))))
        w.shader.inputs["Coat Weight"].default_value = 0.0


def wreck(film, model, at, turn, size, part=None, neglected=0.0):
    ship = film.model(*model, part=part)
    if neglected:
        neglect(ship, neglected)
    film.place(ship, 0, at, turn, size)
    film.key(0, 0.0, lamps=ship)
    return ship


def ribs(film, ship, stations, color=(0.10, 0.055, 0.030)):
    """Frames and stringers that show where the plating is gone: (z, half width, middle height, half height)."""
    pile = Pile()
    loops = [[(w * math.cos(math.tau * k / 16), y + h * math.sin(math.tau * k / 16), z) for k in range(17)] for z, w, y, h in stations]
    for ring in loops:
        pile.pipe(ring, 0.022, 6)
    for k in range(0, 16, 2):
        pile.pipe([ring[k] for ring in loops], 0.014, 5)
    skeleton = pile.build(film, steel(color, 0.8, 0.3, 0.5, 0.25))
    film.attach(skeleton, ship)
    return skeleton


def stand(pile, x, z, high, wide=1.1, yaw=0.0):
    """A trestle under a hull."""
    m = Matrix.Rotation(math.radians(yaw), 3, "Y")
    p = lambda a, b, c: tuple(Vector((x, 0, z)) + m @ Vector((a, b, c)))
    for side in (-1, 1):
        for depth in (-0.35, 0.35):
            pile.bar(p(side * wide, 0, depth * 1.5), p(side * wide * 0.72, high, depth * 0.4), 0.09, 0.09)
        pile.bar(p(side * wide * 0.9, high * 0.4, -0.45), p(side * wide * 0.9, high * 0.4, 0.45), 0.06, 0.06)
    pile.bar(p(-wide * 0.9, high, 0), p(wide * 0.9, high, 0), 0.20, 0.16)
    pile.bar(p(-wide * 0.92, high * 0.2, 0), p(wide * 0.76, high * 0.9, 0), 0.05, 0.05)


SHIPS = {"cutter": ("Ships/Models/PlayerMeshes.js", "PlayerMeshes_cutterBare"), "hauler": ("Ships/Models/PlayerMeshes.js", "PlayerMeshes_haulerBare"),
         "bomber": ("Ships/Models/PlayerMeshes.js", "PlayerMeshes_bomber"), "sparrow": ("Ships/Models/PlayerMeshes.js", "PlayerMeshes_sparrowBare"),
         "kingfisher": ("Ships/Models/PlayerMeshes.js", "PlayerMeshes_kingfisherBare"), "tug": ("Ships/Models/CivilTrafficMeshes.js", "tug"),
         "mule": ("Ships/Models/MarauderMeshes.js", "mule"), "clamp": ("Ships/Models/MarauderMeshes.js", "clamp"),
         "beryllium": ("Ships/Models/FtaMeshes.js", "beryllium"), "niob": ("Ships/Models/FtaMeshes.js", "niob"),
         "rhodium": ("Ships/Models/FtaMeshes.js", "rhodium")}


def yard(film, without=()):
    """A cavern full of what the war left. Nothing in here flies. `without` names hulls that would stand in the way."""
    dice = film.random
    film.scene.view_settings.exposure = 0.45
    ground, dark, rust = floor_steel(3.0), steel((0.050, 0.046, 0.040), 0.5, 0.35), steel((0.13, 0.070, 0.036), 0.8, 0.3)
    Pile().box((0, -0.05, -90), (60, 0.05, 90 + GATE + 0.4)).build(film, ground)
    walls = Pile()
    for side in (-1, 1):
        for k in range(16):
            z = GATE - 5 - 9.5 * k
            walls.bar((side * 34, 0, z), (side * 34, 20, z), 0.9, 1.2, (0, 0, 1)).bar((side * 34, 20, z), (side * 16, 27, z), 0.8, 1.1, (0, 0, 1))
            walls.box((side * 35, 10, z - 4.7), (0.3, 10, 4.2))
        walls.truss((side * 16, 24, GATE), (side * 16, 24, -165), 2.4, 0.35, step=3.0)
    for k in range(8):
        walls.truss((-34, 24, GATE - 14 - 19 * k), (34, 24, GATE - 14 - 19 * k), 2.4, 0.30, step=3.0)
    walls.box((0, 12, -168), (40, 14, 0.5))
    walls.build(film, rust, 0.03)
    hulls = [
        ("bomber", (-9.6, 1.75, -25.5), (62, -3, 4), 2.4, torn((0.9, 0, -0.4, 1.1), 0.4, 1)),
        ("beryllium", (10.4, 1.3, -27.0), (-38, 5, -13), 1.0, torn((-0.6, 0, 0.9, 3.4), 0.7, 2)),
        ("tug", (-20.5, 3.3, -54.0), (22, 0, 3), 0.85, torn((0.2, 0, 0.8, 7.5), 1.2, 3)),
        ("niob", (12.5, 1.6, -46.0), (-65, -4, 9), 1.0, torn((0.3, 0, -0.9, 4.6), 0.9, 4)),
        ("clamp", (5.8, 1.9, -38.5), (28, 0, -6), 1.15, torn((0.7, 0, 0.6, 2.2), 0.5, 5)),
        ("hauler", (-6.0, 1.4, -36.5), (-24, 3, -5), 2.3, torn((-0.2, 0, -0.95, 1.15), 0.25, 6)),
        ("kingfisher", (4.6, 1.5, -56.0), (120, 0, 12), 2.4, torn((0.8, 0, 0.2, 1.0), 0.3, 7)),
        ("rhodium", (-3.0, 8.0, -98.0), (24, -4, 7), 1.25, torn((0.1, 0, 1, 14), 2.0, 8))]
    for name, at, turn, size, part in hulls:
        if name not in without:
            wreck(film, SHIPS[name], at, turn, size, part)
    trestles = Pile()
    for name, x, z, high, wide, yaw in (
            ("bomber", -10.4, -25.0, 0.95, 1.3, 62), ("bomber", -8.6, -26.2, 0.95, 1.3, 62), ("hauler", -7.0, -35.0, 0.6, 1.2, -24),
            ("hauler", -5.2, -38.2, 0.6, 1.2, -24), ("niob", 12.0, -45.0, 0.6, 2.2, 25), ("clamp", 4.8, -37.0, 0.75, 1.6, 28),
            ("clamp", 6.8, -40.0, 0.75, 1.6, 28), ("tug", -19.0, -51.0, 1.3, 2.4, 22), ("tug", -22.0, -58.0, 1.3, 2.4, 22)):
        if name not in without:
            stand(trestles, x, z, high, wide, yaw)
    trestles.build(film, steel((0.36, 0.185, 0.040), 0.55, 0.4), 0.008)
    # Heaps of plating and girders between them.
    scrap, bones = Pile(), Pile()
    for cx, cz, spread, count in ((-14, -31, 3.5, 60), (14.5, -34, 3.0, 55), (-3.5, -48, 3.0, 45), (17, -55, 5, 60), (-22, -62, 6, 60), (8, -72, 6, 60), (-10, -74, 6, 60)):
        for _ in range(count):
            r = spread * dice.random() ** 0.7
            a = dice.uniform(0, math.tau)
            top = 0.42 * (spread - r)
            at = (cx + r * math.cos(a), dice.uniform(0.02, 0.25) + top * dice.random(), cz + r * math.sin(a))
            if dice.random() < 0.62:
                scrap.box(at, (dice.uniform(0.2, 1.1), dice.uniform(0.012, 0.04), dice.uniform(0.2, 0.8)), (dice.uniform(0, 360), dice.uniform(-38, 38), dice.uniform(-38, 38)))
            else:
                way = Vector((dice.uniform(-1, 1), dice.uniform(-0.15, 0.5), dice.uniform(-1, 1))).normalized() * dice.uniform(0.6, 1.8)
                bones.bar(at, tuple(Vector(at) + way), dice.uniform(0.05, 0.14), dice.uniform(0.05, 0.14))
    scrap.build(film, steel((0.12, 0.105, 0.085), 0.65, 0.35), 0.004)
    bones.build(film, rust, 0.004)
    # Grey daylight tubes high up at the far end: every hull gets an edge.
    panel(film, (-6, 25, -92), (2, 0, -36), 26000, (0.78, 0.86, 0.96), (26, 8))
    panel(film, (16, 23, -58), (-2, 1, -34), 9000, (0.80, 0.87, 0.96), (8, 12))
    # Lamp masts along the lane.
    lamps, poles = [], Pile()
    for x, z, watts in ((-6.6, -20.5, 2600), (7.4, -31.0, 3000), (-9.8, -42.5, 3200), (9.6, -53.0, 3400), (-7.0, -68.0, 5200), (12.0, -84.0, 6500)):
        side = math.copysign(1, x)
        poles.bar((x, 0, z), (x, 9.2, z), 0.16, 0.16, (1, 0, 0)).bar((x, 9.1, z), (x - side * 1.6, 9.5, z), 0.10, 0.10)
        poles.box((x, 0.2, z), (0.35, 0.2, 0.35))
        lamps.append(lantern(film, (x - side * 1.6, 9.3, z), (x - side * 2.6, 0, z - 0.8), watts, size=0.42, angle=112, beam=0.55, reach=9.0, glare=42))
    poles.build(film, dark, 0.01)
    return lamps


def welding(film, at, frames, watts=260, towards=(0.4, -0.2, 0.6), floor=0.0, seed=0, rate=4.0):
    """An arc behind a hull edge: it flickers in bursts and rains sparks that bounce on the floor."""
    dice = film.random
    first, last = frames
    arc, core = film.lamp((1.0, 0.86, 0.66), 0.04), film.ball(0.018, (1.0, 0.90, 0.74), 420)
    film.place(arc, first, at)
    film.place(core, first, at)
    burning = lambda f: (math.sin(f * 0.083 + seed) + 0.55 * math.sin(f * 0.219 + 2.1 * seed)) > -0.35
    for f in range(first, last + 1):
        u = (0.45 + 0.55 * kit.flicker(f + 7 * seed, 2.3, 1.1)) if burning(f) else 0.0
        film.key(f, watts * u, light=arc)
        film.place(core, f, size=0.4 + u if u else 0.001)
    for f in range(first, last):
        if not burning(f):
            continue
        for _ in range(int(rate) + (dice.random() < rate % 1)):
            speed = tuple(t * dice.uniform(0.5, 2.6) + dice.gauss(0, 0.9) for t in towards)
            spark = film.ball(dice.uniform(0.004, 0.010), (1.0, 0.56, 0.20), 85)
            x, y, z = at
            vx, vy, vz = speed
            life = dice.randint(12, 34)
            for step in range(0, life + 1, 2):
                film.place(spark, f + step, (x, y, z), size=1 - 0.8 * (step / life) ** 2)
                x, y, z, vy = x + vx / 12, y + vy / 12 - 0.034, z + vz / 12, vy - 0.80
                if y < floor + 0.012:
                    y, vy, vx, vz = floor + 0.012, abs(vy) * dice.uniform(0.15, 0.45), vx * 0.7, vz * 0.7
            film.show(spark, max(0, f), f + life)
    return arc
