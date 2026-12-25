"""The plate Kestrel-04 and what it is good for: the locker it comes from, the post that counts the air, the pilot's own hand.

Used by the shots kestrel-luft-* and kestrel-plakete-*. Coordinates are the game's, the set is dock_kit.py.
"""
import math

import numpy as np

import dock_kit as dock
import schleier_kit as kit
import voss
from dock_kit import AMBER, SODIUM, WARM, Pile, glow, once, rubber, steel
from film import ROOT, axes

try:
    import bpy
    from mathutils import Matrix, Vector

    from voss import Wiring, link, material
except ImportError:
    # film.py also loads the shots outside Blender.
    bpy = None


# ---------------------------------------------------------------- things that hang and swing

def rope(count, length, frames, pins, wind=None, weight=None, solid=None, damp=0.995, steps=10, bend=0.0, settle=48):
    """A hanging line of `count` points, one position per frame. `pins(f)` is {index: place} and holds those points.
    `wind(f, points)` is an acceleration, `weight` makes single points heavier, `solid(f, points)` keeps them out of things."""
    heavy = np.ones(count)
    for i, w in (weight or {}).items():
        heavy[i] = w
    gap = length / (count - 1)
    held = pins(0)
    anchor = np.array(next(iter(held.values())), dtype=float)
    now = np.array([anchor + (0.0004 * math.sin(i), -gap * min(i, (count - 1 - i) if count - 1 in held else i), 0.0003 * math.cos(2 * i)) for i in range(count)])
    old, out, dt = now.copy(), [], 1 / 24 / steps
    light = 1 / heavy
    for f in range(-settle, frames + 1):
        a, b = pins(max(f, 0)), pins(max(f + 1, 0)) if f >= 0 else pins(0)
        if f >= 0:
            out.append(now.copy())
        for s in range(steps):
            push = np.zeros((count, 3))
            push[:, 1] = -9.81
            if wind:
                push += wind(f + s / steps, now)
            new = now + (now - old) * (damp ** (240 * dt)) + push * dt * dt
            old, now = now, new
            u = (s + 1) / steps
            fixed = {i: kit.mix(tuple(a[i]), tuple(b.get(i, a[i])), u) for i in a if i in b or s < steps // 2}
            free = light.copy()
            for i in fixed:
                free[i] = 0.0
            for _ in range(26):
                for i, p in fixed.items():
                    now[i] = p
                # Odd and even links in turn, so each pass can work on all of them at once.
                for start in (0, 1):
                    i = np.arange(start, count - 1, 2)
                    way = now[i + 1] - now[i]
                    far = np.maximum(np.linalg.norm(way, axis=1), 1e-9)
                    total = np.maximum(free[i] + free[i + 1], 1e-9)
                    pull = ((far - gap) / far / total)[:, None] * way
                    now[i] += pull * free[i][:, None]
                    now[i + 1] -= pull * free[i + 1][:, None]
                if bend:
                    way = now[2:] - now[:-2]
                    far = np.maximum(np.linalg.norm(way, axis=1), 1e-9)
                    fix = (np.minimum(far - 1.80 * gap, 0) / far * bend * 0.5)[:, None] * way
                    now[:-2] += fix * (free[:-2] > 0)[:, None]
                    now[2:] -= fix * (free[2:] > 0)[:, None]
            if solid:
                # Whatever it pushes out loses most of its speed there, or the chain would bounce like rubber.
                out_of = solid(f + u, now)
                touched = np.abs(out_of - now).max(axis=1) > 1e-9
                old = np.where(touched[:, None], out_of - 0.55 * (now - old), old)
                now = out_of
    return np.array(out)


def morph(film, shapes, faces, mat, name="moving"):
    """A mesh with other points in every frame."""
    obj = film.shape(shapes[0], faces, (0, 0, 0), material=mat)
    obj.name = name
    obj.shape_key_add(name="0", from_mix=False)
    keys = obj.data.shape_keys
    keys.use_relative = False
    turned = np.stack([shapes[..., 0], -shapes[..., 2], shapes[..., 1]], axis=-1)
    for f in range(1, len(shapes)):
        block = obj.shape_key_add(name=str(f), from_mix=False)
        block.interpolation = "KEY_LINEAR"
        block.data.foreach_set("co", turned[f].ravel())
    keys.key_blocks[0].interpolation = "KEY_LINEAR"
    blocks = keys.key_blocks
    for f in (0, len(shapes) - 1):
        keys.eval_time = blocks[f].frame
        keys.keyframe_insert("eval_time", frame=f)
    for layer in keys.animation_data.action.layers:
        for bag in layer.strips[0].channelbags:
            for curve in bag.fcurves:
                for point in curve.keyframe_points:
                    point.interpolation = "LINEAR"
    return obj


def beads(film, line, radius=0.0019, sides=10):
    """A ball chain along the points of rope()."""
    profile = [(-1.0, 0.25), (-0.8, 0.62), (-0.35, 0.95), (0.35, 0.95), (0.8, 0.62), (1.0, 0.25)]
    frames, count, _ = line.shape
    way = np.empty_like(line)
    way[:, 1:-1] = line[:, 2:] - line[:, :-2]
    way[:, 0], way[:, -1] = line[:, 1] - line[:, 0], line[:, -1] - line[:, -2]
    way /= np.maximum(np.linalg.norm(way, axis=2, keepdims=True), 1e-9)
    side = np.cross(way, np.array((0.31, 0.12, 0.94)))
    side /= np.maximum(np.linalg.norm(side, axis=2, keepdims=True), 1e-9)
    up = np.cross(way, side)
    rows = []
    for along, wide in profile:
        for k in range(sides):
            a = math.tau * k / sides
            rows.append(line + (way * along + (side * math.cos(a) + up * math.sin(a)) * wide) * radius)
    points = np.stack(rows, axis=2).reshape(frames, -1, 3)
    each, faces = len(profile) * sides, []
    for n in range(count):
        base = n * each
        for i in range(len(profile) - 1):
            faces += [(base + i * sides + k, base + i * sides + (k + 1) % sides, base + (i + 1) * sides + (k + 1) % sides, base + (i + 1) * sides + k)
                      for k in range(sides)]
        faces += [tuple(base + k for k in range(sides))[::-1], tuple(base + (len(profile) - 1) * sides + k for k in range(sides))]
    # The thin wire inside.
    return morph(film, points, faces, bare_steel(), "chain")


# ---------------------------------------------------------------- the plate

@once
def bare_steel(burn=None, seed=0.0, tone=(0.47, 0.445, 0.40)):
    """Stamped steel somebody wore for years. `burn` (a, b, c) is the corner that was in the fire."""
    mat = material("plate", tone, 0.35, 0.95)
    w = Wiring(mat)
    space = w.nodes.new("ShaderNodeMapping")
    space.inputs["Location"].default_value = (3.1 * seed, 1.7 * seed, 0.9 * seed)
    w.links.new(w.where(), space.inputs[0])
    where = space.outputs[0]
    # Handling polishes the edges, dirt stays in the corners.
    bevel, geometry, bend = w.nodes.new("ShaderNodeBevel"), w.nodes.new("ShaderNodeNewGeometry"), w.nodes.new("ShaderNodeVectorMath")
    bevel.samples = 4
    bevel.inputs["Radius"].default_value = 0.0011
    bend.operation = "DOT_PRODUCT"
    w.links.new(bevel.outputs[0], bend.inputs[0])
    w.links.new(geometry.outputs["Normal"], bend.inputs[1])
    edge = w.ramp(bend.outputs["Value"], 0.995, 0.88)
    grime = w.calc("MULTIPLY", w.ramp(w.noise(where, 260, 9, 0.74), 0.52, 0.82), w.calc("SUBTRACT", 1.0, w.calc("MULTIPLY", edge, 0.8)))
    mottled = w.blend(w.ramp(w.noise(where, 520, 7, 0.70), 0.33, 0.70), tuple(c * 0.84 for c in tone), tone)
    color = w.blend(w.calc("MULTIPLY", grime, 0.62), mottled, (0.085, 0.058, 0.036))
    color = w.blend(w.calc("MULTIPLY", edge, 0.6), color, tuple(min(1, c * 1.45) for c in tone))
    # Scratches: the thin borders of long cells.
    scratch = None
    for turn, size in ((0.35, 46), (-0.9, 34), (1.45, 60)):
        lean = w.nodes.new("ShaderNodeMapping")
        lean.inputs["Rotation"].default_value, lean.inputs["Scale"].default_value = (0, turn, 0), (0.12, 1, 1)
        w.links.new(where, lean.inputs[0])
        line = w.ramp(w.cells(lean.outputs[0], size, "DISTANCE_TO_EDGE"), 0.0, 0.016, 1.0, 0.0)
        line = w.calc("MULTIPLY", line, w.ramp(w.noise(where, 60 + size, 4), 0.50, 0.60))
        scratch = w.calc("MAXIMUM", scratch, line) if scratch else line
    color = w.blend(w.calc("MULTIPLY", scratch, 0.7), color, tuple(min(1, c * 1.6) for c in tone))
    rough = w.calc("ADD", w.ramp(w.noise(where, 420, 8, 0.7), 0.3, 0.7, 0.25, 0.44), w.calc("MULTIPLY", grime, 0.30))
    metal = w.calc("SUBTRACT", 0.96, w.calc("MULTIPLY", grime, 0.45))
    relief = w.bump(w.calc("ADD", w.noise(where, 900, 6, 0.65), w.calc("MULTIPLY", scratch, -0.8)), 0.30, 0.0004)
    if burn:
        parts = w.nodes.new("ShaderNodeSeparateXYZ")
        w.links.new(w.where(), parts.inputs[0])
        heat = w.calc("ADD", w.calc("ADD", w.calc("MULTIPLY", parts.outputs[0], burn[0]), w.calc("MULTIPLY", parts.outputs[2], burn[1])),
                      w.calc("ADD", w.calc("MULTIPLY", w.noise(where, 48, 8, 0.72), 1.0), burn[2]))
        straw, plum, soot = w.ramp(heat, 0.42, 0.66), w.ramp(heat, 0.60, 0.80), w.ramp(heat, 0.80, 1.02)
        color = w.blend(w.calc("MULTIPLY", straw, 0.65), color, (0.47, 0.250, 0.080))
        color = w.blend(w.calc("MULTIPLY", plum, 0.75), color, (0.130, 0.050, 0.055))
        color = w.blend(soot, color, (0.011, 0.009, 0.008))
        rough = w.calc("ADD", rough, w.calc("MULTIPLY", soot, 0.40))
        metal = w.calc("MULTIPLY", metal, w.calc("SUBTRACT", 1.0, w.calc("MULTIPLY", soot, 0.85)))
        crust = w.calc("MULTIPLY", w.noise(where, 190, 8, 0.75), soot)
        relief = w.bump(crust, 0.8, 0.0012, relief)
    w.put(w.shader.inputs["Base Color"], color)
    w.put(w.shader.inputs["Roughness"], rough)
    w.put(w.shader.inputs["Metallic"], metal)
    w.put(w.shader.inputs["Normal"], relief)
    return mat


def cut_sheet(film, outline, holes, thick, mat, bent=0.0):
    """A stamped plate in the XY plane with its face to +Z: outline and round holes (x, y, radius)."""
    curve = bpy.data.curves.new("sheet", "CURVE")
    curve.dimensions, curve.fill_mode, curve.extrude = "2D", "BOTH", thick
    curve.bevel_depth, curve.bevel_resolution = 0.0005, 2
    for ring in [outline] + [[(x + r * math.cos(math.tau * k / 28), y + r * math.sin(math.tau * k / 28)) for k in range(28)] for x, y, r in holes]:
        line = curve.splines.new("POLY")
        line.points.add(len(ring) - 1)
        for point, (x, y) in zip(line.points, ring):
            point.co = (x, y, 0, 1)
        line.use_cyclic_u = True
    raw = link(bpy.data.objects.new("raw", curve))
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(raw.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(raw)
    if bent:
        for v in mesh.vertices:
            v.co.z += bent * (max(0.0, v.co.x) / 0.05) ** 2
    # The curve lies in Blender's XY, the plate stands in XZ with its face to -Y, that is +Z of the game.
    mesh.transform(Matrix.Rotation(math.radians(90), 4, "X"))
    mesh.materials.clear()
    mesh.materials.append(mat)
    obj = link(bpy.data.objects.new("plate", mesh))
    obj.rotation_mode = "QUATERNION"
    return obj


# Half width, half height and half thickness of the plate Kestrel-04; where its chain goes through.
PLATE = (0.0530, 0.0345, 0.0019)
EYELET = (-0.0420, 0.0235)


def plate(film):
    """Kestrel-04. No letters: four punched holes for the four, contacts for the reader, and a name that was filed off."""
    wide, high, thick = PLATE
    mat = bare_steel((11.0, 8.5, -0.42))
    outline = [p for p in dock.loop(wide, high, 72, 7.0)]
    holes = [(-0.0255 + 0.0170 * k, -0.0035, 0.0052) for k in range(4)] + [(*EYELET, 0.0040)]
    obj = cut_sheet(film, outline, holes, thick, mat)
    dice = np.random.default_rng(4)
    trim, bright, brass = Pile(), Pile(), Pile()
    for face in (1, -1):
        edge = [(x * 0.925, y * 0.900, face * (thick + 0.0002)) for x, y in outline]
        trim.pipe(edge + edge[:2], 0.00075, 6)
        # Collars around the four holes.
        for x, y, r in holes[:4]:
            ring = [(x + (r + 0.0011) * math.cos(math.tau * k / 28), y + (r + 0.0011) * math.sin(math.tau * k / 28), face * (thick + 0.0002)) for k in range(30)]
            trim.pipe(ring, 0.00055, 6)
        # Contacts on the edge that goes into the reader.
        for k in range(7):
            brass.box((-0.0270 + 0.0090 * k, -0.0258, face * (thick + 0.0004)), (0.0029, 0.0048, 0.0004))
    # What is left of the name: stubs of the stamping, and the strokes of the file across it.
    x = -0.027
    while x < 0.040:
        tall = dice.uniform(0.0012, 0.0036) * (0.35 if dice.random() < 0.45 else 1)
        trim.box((x, 0.0165 + dice.uniform(-0.0008, 0.0008), thick + 0.0002), (dice.uniform(0.0005, 0.0012), tall, 0.00035))
        x += dice.uniform(0.0022, 0.0042)
    for k in range(15):
        y = 0.0165 + dice.uniform(-0.0052, 0.0052)
        x0 = dice.uniform(-0.031, 0.004)
        bright.bar((x0, y, thick + 0.0004), (x0 + dice.uniform(0.016, 0.040), y + dice.uniform(-0.004, 0.004), thick + 0.0004), 0.0004, 0.00035)
    film.attach(trim.build(film, mat), obj)
    film.attach(bright.build(film, bare_steel(None, 5.0, (0.62, 0.59, 0.53))), obj)
    film.attach(brass.build(film, bare_steel((11.0, 8.5, -0.42), 2.0, (0.56, 0.37, 0.12)), 0.0003), obj)
    return obj


def other_plate(film, k):
    """The plates of those who did not come back: no two are alike."""
    dice = np.random.default_rng(70 + k)
    kind = k % 4
    if kind == 0:
        wide, high = 0.026, 0.041
        outline, eye = dock.loop(wide, high, 48, 4.5), (0.0, 0.031)
    elif kind == 1:
        wide, high = 0.031, 0.031
        outline, eye = dock.loop(wide, high, 48, 2.0), (0.0, 0.0225)
    elif kind == 2:
        wide, high = 0.036, 0.029
        outline, eye = [(-wide, -high), (wide, -high), (wide, high * 0.3), (wide * 0.45, high), (-wide, high)], (-0.0265, 0.0195)
    else:
        wide, high = 0.022, 0.046
        outline, eye = dock.loop(wide, high, 48, 8.0), (0.0, 0.0365)
    holes = [(*eye, 0.0036)] + [((-0.5 + (i + 0.5) / n) * wide * 1.3, -high * 0.30, 0.0030) for n in (int(dice.integers(1, 5)),) for i in range(n)]
    burn = [None, (15.0, -9.0, -0.35), None, (-14.0, 6.0, -0.30), (0.0, -24.0, -0.45)][int(dice.integers(0, 5))]
    tone = [(0.47, 0.445, 0.40), (0.40, 0.29, 0.13), (0.30, 0.285, 0.26), (0.52, 0.49, 0.44)][int(dice.integers(0, 4))]
    obj = cut_sheet(film, outline, holes, 0.0012, bare_steel(burn, float(k), tone), dice.uniform(-0.006, 0.010))
    rows = Pile()
    for i in range(3):
        y = high * (0.42 - 0.20 * i)
        rows.box((dice.uniform(-0.1, 0.1) * wide, y, 0.0014), (wide * dice.uniform(0.35, 0.62), 0.0011, 0.0004))
    film.attach(rows.build(film, bare_steel(burn, float(k), tone)), obj)
    return obj, eye


def seen(film, obj, first, last=None):
    """film.show for a thing with parts: Blender hides an object, but not what hangs on it."""
    for piece in (obj, *obj.children_recursive):
        film.show(piece, first, last)


def lay(obj, f, at, right, up):
    """Keys a plate: `right` and `up` lie in it, in game directions; its face looks along right x up."""
    right, up = axes(*right).normalized(), axes(*up)
    up = (up - right * up.dot(right)).normalized()
    turn = Matrix((right, up.cross(right), up)).transposed().to_quaternion()
    turn.make_compatible(obj.rotation_quaternion)
    obj.location, obj.rotation_quaternion = axes(*at), turn
    obj.keyframe_insert("location", frame=f)
    obj.keyframe_insert("rotation_quaternion", frame=f)


def dangling(film, obj, frames, hand, spin, length=0.145, count=61, solid=None, drop=None, caught=None):
    """The plate on its chain, a loop through the eyelet. `hand(f)` is where the fingers hold it, `spin(f)` how far the plate
    has turned, in degrees. Until `caught` = (frame, place(f)) the plate lies in the fist and then falls into its chain; at `drop`
    the fingers let go of the ends. Returns where its middle, right and up are in every frame."""
    middle = count // 2

    def ends(f):
        held = {0: hand(f), count - 1: kit.add(hand(f), (0.0022, 0.0010, 0.0010))} if drop is None or f < drop else {}
        if caught and f < caught[0]:
            held[middle] = caught[1](f)
        return held

    line = rope(count, 2 * length, frames, ends, weight={middle: 26}, solid=solid)
    where = []
    for f in range(frames + 1):
        eye = line[f, middle]
        up = line[f, middle - 7] + line[f, middle + 7] - 2 * eye
        up = Vector(tuple(up / max(1e-6, np.linalg.norm(up))))
        if caught and f < caught[0] + 5:
            up = Vector((0.2, 0.1, 1.0)).normalized().lerp(up, kit.smooth((f - caught[0]) / 5)).normalized()
        # It hangs askew, because the eyelet is in the corner.
        a = math.radians(spin(f))
        right = Vector((math.cos(a), 0, -math.sin(a)))
        right = (right - up * right.dot(up)).normalized()
        lean = math.radians(-38)
        r, u = right * math.cos(lean) + up * math.sin(lean), up * math.cos(lean) - right * math.sin(lean)
        at = Vector(tuple(eye)) - r * EYELET[0] - u * EYELET[1]
        where.append((tuple(at), tuple(r), tuple(u)))
    return line, where


# ---------------------------------------------------------------- the post that counts the air

POST = (-0.98, 0.0, -2.78)
HEAD, HEAD_TURN = (-0.90, 2.56, -2.62), (31, 26, 0)
METER, METER_TURN = (-0.90, 1.93, -2.655), (27, 4, 0)


def set_down(film, at, turn):
    """Something to build on: everything attached to it uses its own coordinates, +Z to the front."""
    base = link(bpy.data.objects.new("base", None))
    base.rotation_mode = "QUATERNION"
    film.place(base, 0, at, turn)
    return base


def on(base, point):
    """A place on such a base in the coordinates of the set."""
    p = base.matrix_basis @ axes(*point)
    return p.x, p.z, -p.y


def cloth_strip(color):
    mat = material("ribbon", color, 0.9, Sheen_Weight=0.2)
    w = Wiring(mat)
    where = w.where("Generated")
    w.put(w.shader.inputs["Base Color"], w.blend(w.ramp(w.noise(where, 6, 8, 0.7), 0.42, 0.68), color, tuple(c * 0.35 for c in color)))
    return mat


def air(film, frames, flow, lit, ribbons=True):
    """An outlet over the pit and the meter under it. `flow(f)` opens the louvres (0 to 1), `lit(f)` is how many of the eight
    lamps still burn; a broken number lets one flicker. Returns the head and the needle's base."""
    ochre, dark = steel((0.42, 0.205, 0.040), 0.5, 0.45), steel((0.055, 0.050, 0.045), 0.35, 0.55, 0.6)
    grey = steel((0.150, 0.135, 0.100), 0.55, 0.45, 0.25, 0.4)
    x, _, z = POST
    post = Pile().box((x, 1.18, z), (0.055, 1.18, 0.055)).box((x, 0.02, z), (0.17, 0.02, 0.17))
    for y in (0.7, 1.45, 2.32):
        post.box((x, y, z), (0.066, 0.022, 0.066))
    post.build(film, ochre, 0.006)
    duct = Pile()
    duct.pipe([(x - 1.9, 3.55, z - 0.3), (x - 0.7, 3.55, z - 0.25), (x - 0.28, 3.49, z - 0.22), (x - 0.10, 3.32, z - 0.18), (x - 0.02, 3.05, z - 0.12), (x + 0.03, 2.75, z + 0.02)], 0.135, 22)
    for u in range(9):
        duct.turned((x - 1.85 + 0.16 * u, 3.55, z - 0.3 + 0.006 * u), (1, 0, 0.03), [(0, 0.136), (0.012, 0.146), (0.024, 0.136)], 22)
    duct.build(film, grey)
    hoses = Pile()
    for n in range(3):
        hoses.pipe([kit.add(p, (0.024 * n, 0, 0.008 * n)) for p in ((x + 0.02, 2.46, z + 0.07), (x + 0.03, 2.34, z + 0.10), (x + 0.02, 2.22, z + 0.09), (x + 0.03, 2.14, z + 0.09))], 0.008 + 0.002 * n, 8)
        hoses.pipe([kit.add(p, (0.03 * n, 0, 0)) for p in ((x - 0.01, 1.72, z + 0.09), (x - 0.02, 1.50, z + 0.10), (x + 0.02, 1.20, z + 0.08), (x + 0.01, 0.6, z + 0.08), (x + 0.03, 0.02, z + 0.12))], 0.007, 8)
    hoses.build(film, rubber(0.016))

    # The outlet: a flanged box, six louvres, warm light behind them.
    head = set_down(film, HEAD, HEAD_TURN)
    wide, high = 0.27, 0.165
    shell = Pile()
    for s in (-1, 1):
        shell.box((s * wide, 0, -0.10), (0.010, high, 0.12)).box((0, s * high, -0.10), (wide, 0.010, 0.12))
        shell.box((s * (wide + 0.018), 0, 0.022), (0.026, high + 0.044, 0.007)).box((0, s * (high + 0.018), 0.022), (wide + 0.044, 0.026, 0.007))
    shell.box((0, 0, -0.215), (wide, high, 0.008))
    film.attach(shell.build(film, ochre, 0.004), head)
    bolts = Pile()
    for s in (-1, 1):
        for k in range(5):
            bolts.turned(((-1 + 0.5 * k) * wide, s * (high + 0.018), 0.029), (0, 0, 1), [(0, 0.0085), (0.005, 0.0085), (0.0065, 0.006)], 6)
        for k in (-1, 1):
            bolts.turned((s * (wide + 0.018), k * 0.07, 0.029), (0, 0, 1), [(0, 0.0085), (0.005, 0.0085), (0.0065, 0.006)], 6)
    bolts.pipe([(-wide + 0.01, high + 0.047, 0.036), (wide - 0.01, high + 0.047, 0.036)], 0.006, 8)
    film.attach(bolts.build(film, dark), head)
    blades = []
    for k in range(6):
        blade = Pile().box((0, 0, 0), (wide - 0.012, 0.0295, 0.0022)).pipe([(-wide + 0.004, 0, 0), (wide - 0.004, 0, 0)], 0.0045, 8).build(film, grey, 0.001)
        film.attach(blade, head)
        blades.append((blade, high * (-0.86 + 0.344 * k)))
    behind = film.lamp(WARM, 0.05)
    film.attach(behind, head)
    film.place(behind, 0, (0, 0.02, -0.15))
    core = Pile().box((0, 0, -0.200), (wide * 0.92, high * 0.86, 0.003)).build(film, glow(WARM, 0.8))
    film.attach(core, head)
    for f in range(0, frames + 1):
        u = flow(f)
        for blade, y in blades:
            film.place(blade, f, (0, y, 0.004), ((1, 0, 0), 5 + 78 * u))
        film.key(f, 9.0 * u, light=behind)
        film.key(f, u, lamps=core)

    # Strips of cloth somebody tied to it, so that one can see the air.
    if ribbons:
        tones = [cloth_strip(c) for c in ((0.30, 0.075, 0.025), (0.42, 0.33, 0.20), (0.36, 0.150, 0.030))]
        away = Vector(on(head, (0, -0.10, 1))) - Vector(on(head, (0, 0, 0)))
        away.normalize()
        for n in range(6):
            at = on(head, (-0.215 + 0.086 * n, high + 0.047, 0.044))
            long = 0.30 + 0.05 * math.sin(2.7 * n)

            def blow(f, p, n=n):
                u = max(0.0, flow(max(0.0, f)))
                k = np.arange(len(p)) / (len(p) - 1)
                gust = 1 + 0.28 * math.sin(f * 0.21 + n) + 0.16 * math.sin(f * 0.57 + 2.3 * n)
                push = np.array(away) * (8.0 * u * gust) + np.array((0, 1, 0)) * (1.2 * u)
                wave = np.sin(f * 1.12 + 1.9 * n - 7.5 * k) * 34 * u * k
                still = 0.25 * math.sin(f * 0.05 + n)
                return push[None, :] + wave[:, None] * np.array((0.10, 0.90, 0.25)) + np.array((0.5, 0, 0.3)) * still

            line = rope(15, long, frames, lambda f, at=at: {0: at}, blow, damp=0.965, bend=0.5)
            k = np.arange(15) / 14
            f = np.arange(len(line))[:, None]
            twist = 0.35 * np.sin(1.3 * n) + 0.75 * k * np.sin(0.33 * f + 2.1 * n - 2 * k) * np.array([0.25 + 0.75 * flow(int(i)) for i in range(len(line))])[:, None]
            across = np.array(Vector(on(head, (1, 0, 0))) - Vector(on(head, (0, 0, 0))))
            side = across * np.cos(twist)[..., None] + np.array(away) * np.sin(twist)[..., None]
            half = 0.0125 * (1 - 0.15 * k)[None, :, None]
            points = np.concatenate([line - side * half, line, line + side * half], axis=1)
            faces = [(r * 15 + i, r * 15 + i + 1, (r + 1) * 15 + i + 1, (r + 1) * 15 + i) for r in range(2) for i in range(14)]
            strip = morph(film, points, faces, tones[n % 3], "ribbon")
            wall = strip.modifiers.new("wall", "SOLIDIFY")
            wall.thickness = 0.0010
            fine = strip.modifiers.new("fine", "SUBSURF")
            fine.levels = fine.render_levels = 2

    # The meter: a needle for the pressure, eight lamps for the time that is paid.
    meter = set_down(film, METER, METER_TURN)
    case = Pile().box((0, 0, 0), (0.150, 0.215, 0.050)).box((0, 0.222, 0.004), (0.160, 0.012, 0.060))
    case.box((-0.045, -0.140, 0.052), (0.080, 0.045, 0.004))
    for s in (-1, 1):
        for t in (-1, 1):
            case.turned((s * 0.134, t * 0.196, 0.050), (0, 0, 1), [(0, 0.009), (0.004, 0.009), (0.006, 0.006)], 6)
    film.attach(case.build(film, grey, 0.006), meter)
    rim = Pile().turned((-0.045, 0.070, 0.050), (0, 0, 1), [(-0.01, 0.086), (0.016, 0.086), (0.020, 0.082), (0.020, 0.075), (0.004, 0.073)], 48)
    for k in range(4):
        rim.turned((-0.099 + 0.036 * k, -0.140, 0.055), (0, 0, 1), [(0, 0.0105), (0.010, 0.0105), (0.013, 0.008)], 18)
    # A hood over every lamp.
    spots = [(0.105, -0.158 + 0.0455 * k, 0.050) for k in range(8)]
    for sx, sy, sz in spots:
        rim.turned((sx, sy, sz), (0, 0, 1), [(0, 0.0175), (0.007, 0.0175), (0.010, 0.0155), (0.008, 0.0125), (0.001, 0.0125)], 24)
    film.attach(rim.build(film, dark), meter)
    face = Pile().turned((-0.045, 0.070, 0.0545), (0, 0, 1), [(0, 0.074), (0.0012, 0.074)], 48).build(film, dial())
    film.attach(face, meter)
    marks = Pile()
    for k in range(25):
        a = math.radians(220 - 260 * k / 24)
        inner = 0.052 if k % 4 == 0 else 0.059
        marks.bar((-0.045 + inner * math.cos(a), 0.070 + inner * math.sin(a), 0.0560), (-0.045 + 0.067 * math.cos(a), 0.070 + 0.067 * math.sin(a), 0.0560),
                  0.0030 if k % 4 == 0 else 0.0014, 0.0004, (0, 0, 1))
    film.attach(marks.build(film, material("ink", (0.02, 0.016, 0.012), 0.7)), meter)
    needle = Pile().bar((0, -0.018, 0), (0, 0.060, 0), 0.0042, 0.0016, (0, 0, 1)).turned((0, 0, -0.001), (0, 0, 1), [(0, 0.008), (0.005, 0.008), (0.007, 0.005)], 20)
    hand = needle.build(film, material("needle", (0.35, 0.040, 0.018), 0.45))
    film.attach(hand, meter)
    behind_dial = film.lamp(WARM, 0.012)
    film.attach(behind_dial, meter)
    film.place(behind_dial, 0, (-0.045, 0.135, 0.100))
    film.key(0, 0.16, light=behind_dial)
    lamps = []
    for sx, sy, sz in spots:
        bulb = Pile().turned((sx, sy, sz), (0, 0, 1), [(0.001, 0.0122), (0.0075, 0.0115), (0.0125, 0.0085), (0.0145, 0.0045), (0.0150, 0.0005)], 24).build(film, glow(AMBER, 22))
        film.attach(bulb, meter)
        lamps.append(bulb)
    shine = film.lamp(AMBER, 0.05)
    film.attach(shine, meter)
    film.place(shine, 0, (0.105, 0.0, 0.11))
    # The needle has some inertia, the lamps have none.
    turn, speed = 220 - 260 * (0.16 + 0.62 * flow(0)), 0.0
    for f in range(0, frames + 1):
        left = lit(f)
        for k, bulb in enumerate(lamps):
            u = max(0.0, min(1.0, left - k))
            if 0 < u < 1:
                u = 1.0 if math.sin(f * 1.9 + k) + 0.7 * math.sin(f * 3.7) > 1.2 - 2.2 * u else 0.10
            film.key(f, 0.012 + 0.988 * u, lamps=bulb)
        film.key(f, 0.055 * left, light=shine)
        goal = 220 - 260 * (0.10 + 0.68 * flow(f)) + 2.0 * math.sin(f * 0.7) * flow(f)
        speed = 0.80 * speed + 0.10 * (goal - turn)
        turn += speed
        film.place(hand, f, (-0.045, 0.070, 0.0580), ((0, 0, 1), turn - 90))
    return head, meter


@once
def dial():
    mat = material("dial", (0.50, 0.42, 0.28), 0.6)
    w = Wiring(mat)
    where = w.where()
    w.put(w.shader.inputs["Base Color"], w.blend(w.ramp(w.noise(where, 40, 8, 0.7), 0.42, 0.70), (0.52, 0.44, 0.30), (0.22, 0.150, 0.080)))
    return mat


# ---------------------------------------------------------------- the locker

LOCKER, LOCKER_TURN = (-2.72, 0.0, -1.78), 49.0
WIDE, DEEP, TALL = 0.43, 0.46, 2.02
ROD = (1.700, -0.17)
HOOKS = 10
MINE = 4


def in_locker(point):
    """From the locker's own coordinates (its front looks along +Z) to those of the set."""
    a = math.radians(LOCKER_TURN)
    x, y, z = point
    return LOCKER[0] + x * math.cos(a) + z * math.sin(a), LOCKER[1] + y, LOCKER[2] - x * math.sin(a) + z * math.cos(a)


def door_edge(degrees, y=1.08, out=0.045, back=0.055):
    """The grip of the door when it stands open that far, in the locker's coordinates."""
    a = math.radians(degrees)
    reach = 2 * WIDE - back
    return -WIDE + reach * math.cos(a) - out * math.sin(a), y, 0.006 + reach * math.sin(a) + out * math.cos(a)


def hook_at(k):
    return -0.345 + 0.0765 * k, ROD[0] - 0.020, ROD[1] + 0.012


def picture(name, pixels):
    """An image from an array of rows (top first), values 0 to 1."""
    high, wide = pixels.shape[:2]
    image = bpy.data.images.new(name, wide, high)
    full = np.ones((high, wide, 4), dtype=np.float32)
    full[..., :3] = pixels[::-1]
    image.pixels.foreach_set(full.ravel())
    image.pack()
    return image


def sheet_of_paper(film, image, wide, curl=0.012, crop=None, fade=0.0):
    """A photo or drawing: a slightly curled sheet in the XY plane, face to +Z, middle at the origin."""
    high = wide * image.size[1] / image.size[0] if not crop else wide * crop
    n, points, faces, places = 14, [], [], []
    for i in range(n):
        for k in range(n):
            u, v = k / (n - 1), i / (n - 1)
            points.append(((u - 0.5) * wide, (v - 0.5) * high, curl * ((1 - v) ** 3 * (0.4 + 0.6 * u) + 0.3 * (2 * u - 1) ** 4)))
            places.append((u, v))
    for i in range(n - 1):
        for k in range(n - 1):
            faces.append((i * n + k, i * n + k + 1, (i + 1) * n + k + 1, (i + 1) * n + k))
    mat = material("paper", (0.6, 0.55, 0.45), 0.75)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    w = Wiring(mat)
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    where = w.where("UV")
    stain = w.ramp(w.noise(where, 3.2, 8, 0.7), 0.50, 0.75, 0.0, 0.55)
    tone = w.blend(fade, tex.outputs["Color"], (0.42, 0.30, 0.17))
    links.new(where, tex.inputs["Vector"])
    w.put(w.shader.inputs["Base Color"], w.blend(stain, tone, (0.20, 0.125, 0.060)))
    obj = film.shape(points, faces, (0, 0, 0), material=mat)
    layer = obj.data.uv_layers.new(name="UVMap")
    for loop in obj.data.loops:
        layer.data[loop.index].uv = places[loop.vertex_index]
    return obj


def crayon_drawing():
    """What a child drew for him a long time ago: a ship, a big one and a small one hand in hand."""
    wide, high = 460, 340
    dice = np.random.default_rng(12)
    y, x = np.mgrid[0:high, 0:wide].astype(np.float32)
    page = np.ones((high, wide, 3), dtype=np.float32) * (0.74, 0.68, 0.55)
    tooth = dice.random((high // 2, wide // 2)).repeat(2, 0).repeat(2, 1)

    def stroke(points, color, thick=3.2):
        nonlocal page
        best = np.full((high, wide), 99.0, dtype=np.float32)
        points = [(px + dice.normal(0, 0.8), py + dice.normal(0, 0.8)) for px, py in points]
        for (ax, ay), (bx, by) in zip(points, points[1:]):
            u = np.clip(((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / max(1e-6, (bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
            best = np.minimum(best, np.hypot(x - ax - u * (bx - ax), y - ay - u * (by - ay)))
        amount = np.clip((thick - best) / 1.6, 0, 1) * (0.35 + 0.65 * (tooth > 0.30))
        page = page * (1 - amount[..., None]) + np.array(color, dtype=np.float32) * amount[..., None]

    def ring(cx, cy, r, color, thick=3.2):
        stroke([(cx + r * math.cos(a), cy + r * 0.95 * math.sin(a)) for a in np.linspace(0, 6.5, 26)], color, thick)

    red, ochre, dark, green = (0.52, 0.06, 0.03), (0.78, 0.42, 0.05), (0.08, 0.06, 0.06), (0.16, 0.26, 0.07)
    # The ship: a fat triangle with fins and a fire behind it.
    stroke([(238, 128), (300, 62), (392, 52), (436, 86), (388, 128), (238, 128)], red, 4.0)
    for k in range(7):
        stroke([(262 + 20 * k, 122), (300 + 14 * k, 70 - (k > 1) * 8)], red, 2.6)
    ring(392, 86, 11, dark)
    stroke([(262, 104), (236, 72), (284, 84)], red, 3.6)
    for k in range(6):
        stroke([(234, 96 + 6 * k), (176 + 16 * (k % 2), 90 + 8 * k)], ochre, 3.4)
    # Two people. The big one has a beard and a yellow line down his jacket.
    for cx, size, coat in ((118, 1.0, green), (188, 0.62, red)):
        ground = 306
        head, body = ground - 158 * size, ground - 62 * size
        ring(cx, head, 21 * size, dark)
        stroke([(cx, head + 21 * size), (cx, body)], coat, 13 * size)
        for s in (-1, 1):
            stroke([(cx, body), (cx + s * 18 * size, ground)], dark, 4.4 * size + 1)
            stroke([(cx + s * 7 * size, head - 3 * size), (cx + s * 7 * size, head - 1 * size)], dark, 2.6)
        stroke([(cx - 9 * size, head + 8 * size), (cx, head + 12 * size), (cx + 9 * size, head + 8 * size)], red, 2.0)
    for k in range(7):
        stroke([(104 + 4.5 * k, 162), (105 + 4.4 * k, 176)], dark, 1.8)
    stroke([(118, 190), (118, 240)], ochre, 2.4)
    stroke([(118, 196), (152, 232), (188, 240)], dark, 3.6)
    stroke([(118, 196), (84, 236)], dark, 3.6)
    stroke([(188, 236), (212, 214)], dark, 3.0)
    for s in (-1, 1):
        stroke([(188 + s * 12, 203), (188 + s * 25, 214), (188 + s * 24, 226)], ochre, 3.0)
    ring(52, 52, 24, ochre, 4.4)
    for k in range(9):
        a = math.tau * k / 9
        stroke([(52 + 32 * math.cos(a), 52 + 32 * math.sin(a)), (52 + 46 * math.cos(a), 52 + 46 * math.sin(a))], ochre, 3.0)
    stroke([(10, 310), (120, 306), (260, 312), (450, 305)], green, 4.6)
    # Folded once, and often held at the same corner.
    for at in (230,):
        page *= (1 - 0.20 * np.exp(-((x - at) / 1.6) ** 2))[..., None]
    page *= (1 - 0.35 * np.exp(-(np.hypot(x - 440, y - 330) / 60) ** 2))[..., None]
    return np.clip(page, 0, 1) ** 1.0


def snapshot(path, box):
    """A faded photo with a pale border: a piece (left, top, right, bottom in shares) of a picture of the game."""
    image = bpy.data.images.load(str(ROOT / path))
    wide, high = image.size
    flat = np.empty(wide * high * 4, dtype=np.float32)
    image.pixels.foreach_get(flat)
    rows = flat.reshape(high, wide, 4)[::-1, :, :3]
    left, top, right, bottom = (int(a * b) for a, b in zip(box, (wide, high, wide, high)))
    rows = rows[top:bottom, left:right][::3, ::3]
    grey = rows.mean(axis=2, keepdims=True)
    # Old prints lose their blue first.
    rows = (0.35 * rows + 0.65 * grey) * (0.95, 0.76, 0.52) * 0.95 + (0.060, 0.045, 0.030)
    edge = max(4, rows.shape[1] // 18)
    framed = np.ones((rows.shape[0] + 4 * edge, rows.shape[1] + 2 * edge, 3), dtype=np.float32) * (0.66, 0.60, 0.48)
    framed[edge:edge + rows.shape[0], edge:edge + rows.shape[1]] = rows
    bpy.data.images.remove(image)
    return picture("photo", framed)


def locker(film, frames, open_to, taken, stir=None, wall_until=None, clear=False):
    """Voss's locker: a door full of paper, shelves full of tools, and the row of plates nobody came back for.

    `open_to(f)` is the door in degrees. The plate MINE hangs there until frame `taken`; one hook is empty, that was his own.
    `stir` is {frame: strength} for the plates when something touches them. `wall_until` takes the back wall away for a
    camera behind it, `clear` also what stands on the shelf between that camera and the plates."""
    base = set_down(film, LOCKER, (LOCKER_TURN, 0, 0))
    paint, inner = steel((0.165, 0.150, 0.095), 0.48, 0.45, 0.25, 0.7), steel((0.235, 0.205, 0.140), 0.42, 0.40, 0.2, 0.7)
    dark, ochre = steel((0.050, 0.046, 0.040), 0.45, 0.45, 0.6, 0.4), steel((0.42, 0.205, 0.040), 0.45, 0.5, 0.25, 0.5)
    put = lambda thing: (film.attach(thing, base), thing)[1]

    case, lining = Pile(), Pile()
    for s in (-1, 1):
        case.box((s * (WIDE + 0.012), TALL / 2, -DEEP / 2), (0.012, TALL / 2, DEEP / 2))
        lining.box((s * (WIDE - 0.003), TALL / 2, -DEEP / 2 - 0.004), (0.003, TALL / 2 - 0.02, DEEP / 2 - 0.012))
        for z in (-0.13, -0.33):
            case.box((s * (WIDE + 0.026), TALL / 2, z), (0.006, TALL / 2 - 0.12, 0.040))
        # The frame the door shuts against.
        case.box((s * (WIDE - 0.012), TALL / 2, -0.006), (0.024, TALL / 2, 0.006))
    case.box((0, TALL + 0.010, -DEEP / 2), (WIDE + 0.040, 0.016, DEEP / 2 + 0.020)).box((0, 0.045, -DEEP / 2), (WIDE + 0.02, 0.045, DEEP / 2 + 0.01))
    case.box((0, TALL - 0.030, -0.006), (WIDE, 0.030, 0.006))
    for k in range(4):
        case.turned((-0.30 + 0.20 * k, TALL + 0.026, -0.05), (0, 1, 0), [(0, 0.010), (0.004, 0.010), (0.006, 0.006)], 6)
    put(case.build(film, paint, 0.004))
    put(lining.build(film, inner))
    back = put(Pile().box((0, TALL / 2, -DEEP), (WIDE, TALL / 2, 0.006)).build(film, inner))
    if wall_until is not None:
        film.show(back, 0, wall_until)
    shelves = Pile()
    for y in (0.47, 0.93, 1.33, 1.80):
        shelves.box((0, y, -DEEP / 2 - 0.02), (WIDE - 0.006, 0.006, DEEP / 2 - 0.035)).box((0, y - 0.010, -0.048), (WIDE - 0.006, 0.014, 0.004))
    put(shelves.build(film, inner, 0.002))

    # The door, hinged on the left. Its inner side is where he keeps what is private.
    hinge = set_down(film, (0, 0, 0), (0, 0, 0))
    film.attach(hinge, base)
    for f in range(0, frames + 1):
        film.place(hinge, f, (-WIDE, 0, 0.006), ((0, 1, 0), -open_to(f)))
    leaf = Pile().box((WIDE, TALL / 2, 0.012), (WIDE - 0.004, TALL / 2 - 0.05, 0.005))
    for s in (-1, 1):
        leaf.box((WIDE + s * (WIDE - 0.018), TALL / 2, 0.000), (0.014, TALL / 2 - 0.05, 0.012)).box((WIDE, TALL / 2 + s * (TALL / 2 - 0.064), 0.000), (WIDE - 0.004, 0.014, 0.012))
    leaf.box((WIDE, 0.86, 0.004), (WIDE - 0.02, 0.022, 0.008))
    # Slots for the air, pressed out of the sheet.
    for k in range(5):
        leaf.box((WIDE, 1.76 - 0.030 * k, 0.020), (0.17, 0.007, 0.006), (0, 28, 0))
        leaf.box((WIDE, 0.34 - 0.030 * k, 0.020), (0.17, 0.007, 0.006), (0, 28, 0))
    film.attach(leaf.build(film, paint, 0.003), hinge)
    grip = Pile().pipe([(2 * WIDE - 0.055, 0.98, 0.016), (2 * WIDE - 0.055, 0.985, 0.052), (2 * WIDE - 0.055, 1.00, 0.060), (2 * WIDE - 0.055, 1.16, 0.060),
                        (2 * WIDE - 0.055, 1.175, 0.052), (2 * WIDE - 0.055, 1.18, 0.016)], 0.0095, 12)
    grip.box((2 * WIDE - 0.055, 1.08, 0.018), (0.024, 0.135, 0.003))
    film.attach(grip.build(film, dark), hinge)
    band = Pile().box((WIDE, 0.70, 0.0178), (WIDE - 0.006, 0.035, 0.0006))
    film.attach(band.build(film, ochre), hinge)

    def pin(sheet, x, y, tilt):
        """On the inner side of the door, which looks along -Z when it is shut."""
        film.attach(sheet, hinge)
        film.place(sheet, 0, (x, y, 0.0045), (180, 0, tilt))

    pin(sheet_of_paper(film, picture("drawing", crayon_drawing()), 0.300, 0.020), WIDE + 0.06, 1.545, 3.0)
    pin(sheet_of_paper(film, snapshot("public/assets/docks/kestrel.jpg", (0.10, 0.10, 0.90, 0.80)), 0.190, 0.012, fade=0.12), WIDE + 0.20, 1.270, -4.0)
    pin(sheet_of_paper(film, snapshot("public/assets/ships/kutter.webp", (0.08, 0.10, 0.92, 0.90)), 0.165, 0.014, fade=0.10), WIDE - 0.05, 1.255, 5.5)
    tape = Pile()
    for x, y, a in ((WIDE + 0.06, 1.655, 6), (WIDE + 0.19, 1.350, -12), (WIDE - 0.045, 1.330, 10), (WIDE - 0.12, 1.63, 38)):
        tape.box((x, y, 0.0035), (0.028, 0.0085, 0.0006), (0, 0, a))
    film.attach(tape.build(film, material("tape", (0.40, 0.33, 0.20), 0.55)), hinge)
    # Keys to rooms that no longer exist.
    keys = Pile()
    keys.turned((WIDE - 0.23, 1.26, -0.002), (0, 0, -1), [(0, 0.004), (0.030, 0.004), (0.031, 0.007), (0.034, 0.007)], 10)
    for k in range(5):
        a = 0.35 * k - 0.7
        keys.bar((WIDE - 0.23, 1.255, -0.022 - 0.003 * k), (WIDE - 0.23 + 0.075 * math.sin(a), 1.255 - 0.075 * math.cos(a), -0.022 - 0.003 * k), 0.012, 0.0022, (0, 0, 1))
    film.attach(keys.build(film, bare_steel(None, 9.0, (0.40, 0.30, 0.15))), hinge)

    # A bare bulb on a cable, over the row of plates.
    socket = Pile().pipe([(0.20, TALL - 0.04, -0.09), (0.20, 1.945, -0.09)], 0.004, 8).turned((0.20, 1.952, -0.09), (0, -1, 0), [(0, 0.009), (0.022, 0.013), (0.034, 0.013)], 18)
    put(socket.build(film, rubber(0.014)))
    bulb = put(Pile().turned((0.20, 1.918, -0.09), (0, -1, 0), [(0, 0.009), (0.012, 0.016), (0.026, 0.021), (0.040, 0.017), (0.049, 0.007), (0.051, 0.001)], 24).build(film, glow(WARM, 42)))
    light = film.lamp(WARM, 0.022)
    film.attach(light, base)
    film.place(light, 0, (0.20, 1.885, -0.075))

    # A strip lamp under the upper shelf: the plates are what he looks at first.
    put(Pile().box((0, 1.786, -0.052), (0.30, 0.005, 0.008)).build(film, glow(WARM, 6)))
    under = dock.panel(film, (0, 1.779, -0.055), (0, 1.55, -0.20), 1.5, WARM, (0.58, 0.02))
    under.parent = base
    under.rotation_mode = "QUATERNION"
    furnish(film, put, clear)

    # The row of plates on their rod.
    rod = Pile().pipe([(-WIDE + 0.004, ROD[0], ROD[1]), (WIDE - 0.004, ROD[0], ROD[1])], 0.0055, 12)
    for k in range(HOOKS):
        x, y, z = hook_at(k)
        rod.pipe([(x, y + 0.028, z - 0.012), (x, y + 0.026, z - 0.002), (x, y + 0.012, z + 0.002), (x, y - 0.004, z), (x, y - 0.010, z + 0.004), (x, y - 0.006, z + 0.010)], 0.0014, 7)
    put(rod.build(film, bare_steel(None, 3.0, (0.33, 0.30, 0.25))))
    stir = stir or {}
    threads = Pile()
    for k in range(HOOKS):
        if k == HOOKS - 3:
            # An empty hook: his own.
            continue
        mine = k == MINE
        tag, eye = (plate(film), EYELET) if mine else other_plate(film, k)
        film.attach(tag, base)
        hx, hy, hz = hook_at(k)
        long = 0.030 + 0.010 * math.sin(2.1 * k)
        # Its middle hangs under the eyelet, as far as the friction in the loop allows. The own one hangs as in dangling().
        lean = -38 if mine else math.degrees(math.atan2(eye[0], eye[1])) * 0.8
        for f in range(0, frames + 1, 1 if stir else 6):
            swing = sum(s * math.exp(-(f - at - 1.5 * abs(k - MINE)) / 30) * math.sin((f - at - 1.5 * abs(k - MINE)) * 0.40 + 0.6 * k)
                        for at, s in stir.items() if f > at + 1.5 * abs(k - MINE))
            idle = 0.6 * math.sin(f * 0.05 + 1.3 * k)
            yaw = 22 * math.sin(1.7 * k + 0.4) + 34 * swing + idle
            tilt, nod = lean + 9 * swing, 11 * swing
            m = Matrix.Rotation(math.radians(yaw), 3, "Y") @ Matrix.Rotation(math.radians(nod), 3, "X") @ Matrix.Rotation(math.radians(tilt), 3, "Z")
            m0 = Matrix.Rotation(math.radians(yaw), 3, "Y") @ Matrix.Rotation(math.radians(nod), 3, "X")
            ring = Vector((hx, hy - 0.008, hz + 0.004)) + m0 @ Vector((0, -long, 0))
            at_middle = ring - m @ Vector((eye[0], eye[1], 0))
            lay(tag, f, tuple(at_middle), tuple(m @ Vector((1, 0, 0))), tuple(m @ Vector((0, 1, 0))))
        if mine:
            # The same ball chain he holds afterwards.
            loop = np.array([(0.0018 * s, -long * (1 - abs(s)), 0.0009 * s) for s in np.linspace(-1, 1, 23)])
            string = put(beads(film, np.stack([loop, loop]), 0.0013))
        else:
            cord = Pile().pipe([(0, 0.002, 0), (0.004, -0.5 * long, 0.001), (0.0015, -long - 0.003, 0.0015), (-0.0015, -long - 0.003, -0.0015), (-0.004, -0.5 * long, -0.001), (0, 0.002, 0)], 0.0010, 6)
            string = put(cord.build(film, rubber(0.03) if k % 3 else bare_steel(None, 3.0, (0.33, 0.30, 0.25))))
        film.place(string, 0, (hx, hy - 0.008, hz + 0.004))
        if mine:
            seen(film, tag, 0, taken - 1)
            film.show(string, 0, taken - 1)
    return base, light, bulb


def furnish(film, put, clear=False):
    """Shelf by shelf: what a man keeps after forty years on the same dock."""
    dark, tin = steel((0.050, 0.046, 0.040), 0.45, 0.5, 0.6, 0.3), steel((0.30, 0.27, 0.21), 0.40, 0.55, 0.7, 0.3)
    red, olive, cream = steel((0.26, 0.045, 0.022), 0.45, 0.5, 0.2, 0.3), steel((0.085, 0.080, 0.045), 0.45, 0.45, 0.2, 0.3), steel((0.42, 0.36, 0.25), 0.35, 0.55, 0.1, 0.3)
    cloth, hide = voss_cloth(), rubber(0.020)
    # On top: an old helmet with a dead visor, a folded blanket.
    shell, _ = kit.helmet(film)
    shell.data.materials[0] = steel((0.40, 0.235, 0.070), 0.45, 0.5, 0.15, 0.25)
    # Without a suit the breathing hoses are gone.
    for piece in [o for o in shell.children if min(v.co.z for v in o.data.vertices) < -0.2]:
        bpy.data.objects.remove(piece)
    put(shell)
    film.place(shell, 0, (-0.185, 1.945, -0.22), (24, 6, 0), 0.72)
    fold = Pile()
    for k in range(4):
        fold.box((0.235, 1.822 + 0.026 * k, -0.24), (0.135 - 0.004 * k, 0.0115, 0.14), (2 * math.sin(3 * k), 0, 0))
    put(fold.build(film, cloth, 0.009))
    if not clear:
        shelf_of_plates(film, put, dark, tin, red, olive, cream)
    # Tools: spanners on the back wall, a roll of canvas, a drill, jars with screws.
    y = 0.938
    rack = Pile()
    for k in range(7):
        x, tall = -0.34 + 0.062 * k, 0.26 - 0.022 * k
        rack.bar((x, 1.305, -0.435), (x, 1.305 - tall, -0.435), 0.017 - 0.001 * k, 0.006, (0, 0, 1))
        for at in (1.305, 1.305 - tall):
            rack.turned((x, at, -0.440), (0, 0, 1), [(0, 0.018 - 0.001 * k), (0.008, 0.018 - 0.001 * k)], 6)
    put(rack.build(film, bare_steel(None, 6.0, (0.36, 0.34, 0.30)), 0.0015))
    jars = Pile()
    for k, x in enumerate((0.155, 0.235, 0.315)):
        jars.turned((x, y, -0.30 + 0.03 * (k % 2)), (0, 1, 0), [(0, 0.030), (0.003, 0.033), (0.072, 0.033), (0.080, 0.027), (0.082, 0.031), (0.098, 0.031), (0.100, 0.028)], 26)
    put(jars.build(film, tin))
    roll = Pile().turned((-0.335, y + 0.052, -0.20), (1, 0, 0.08), [(0, 0.030), (0.004, 0.046), (0.08, 0.050), (0.17, 0.049), (0.24, 0.046), (0.245, 0.028)], 26)
    put(roll.build(film, cloth))
    straps = Pile()
    for x in (-0.270, -0.165):
        straps.turned((x, y + 0.052, -0.195), (1, 0, 0.08), [(0, 0.049), (0.001, 0.0525), (0.018, 0.0525), (0.019, 0.049)], 26)
    put(straps.build(film, hide))
    drill = Pile().turned((0.02, y + 0.085, -0.17), (1, 0, 0.35), [(-0.075, 0.020), (-0.070, 0.029), (0.030, 0.030), (0.045, 0.020), (0.075, 0.016), (0.078, 0.008), (0.140, 0.004)], 24)
    drill.box((-0.018, y + 0.040, -0.182), (0.017, 0.040, 0.020), (-20, 0, 8))
    put(drill.build(film, olive, 0.002))
    # Below: books and binders, a breathing mask, boots, a crate.
    y = 0.478
    books = Pile()
    x = -0.395
    dice = np.random.default_rng(5)
    while x < -0.02:
        thick, tall = dice.uniform(0.010, 0.022), dice.uniform(0.20, 0.30)
        books.box((x + thick, y + tall / 2, -0.26), (thick * 0.92, tall / 2, 0.105), (0, 0, dice.uniform(-1.5, 1.5)))
        x += 2 * thick
    put(books.build(film, cloth, 0.002))
    bottles = Pile()
    for x in (0.115, 0.215):
        bottles.turned((x, y, -0.22), (0, 1, 0), [(0, 0.040), (0.006, 0.044), (0.22, 0.044), (0.255, 0.026), (0.262, 0.016), (0.290, 0.016), (0.292, 0.022), (0.305, 0.022)], 26)
    put(bottles.build(film, steel((0.22, 0.20, 0.155), 0.5, 0.5, 0.3, 0.3)))
    coil = Pile().pipe([(0.330 + 0.052 * math.cos(a), y + 0.085 + 0.052 * math.sin(a), -0.14 - 0.0022 * a) for a in np.linspace(0, 38, 190)], 0.0058, 8)
    put(coil.build(film, hide))
    crate = Pile()
    dock.chest(crate, (0.12, 0.095, -0.25), (0.24, 0.135, 0.15))
    put(crate.build(film, olive, 0.004))
    boots = Pile()
    for x in (-0.33, -0.22):
        boots.box((x, 0.125, -0.18), (0.044, 0.030, 0.125)).turned((x, 0.13, -0.245), (0, 1, 0), [(0, 0.050), (0.10, 0.047), (0.19, 0.055), (0.195, 0.050)], 20)
    put(boots.build(film, hide, 0.014))


def shelf_of_plates(film, put, dark, tin, red, olive, cream):
    """Behind the plates and under them: mug, tins with brushes, a radio that still glows, a toy."""
    y = 1.338
    mug = Pile().turned((-0.330, y, -0.17), (0, 1, 0), [(0, 0.034), (0.003, 0.037), (0.085, 0.039), (0.088, 0.037), (0.086, 0.034), (0.010, 0.032)], 32)
    mug.pipe([(-0.330 - 0.037 - 0.026 * math.sin(math.pi * u), y + 0.016 + 0.055 * u, -0.17) for u in np.linspace(0, 1, 12)], 0.0045, 8)
    put(mug.build(film, cream))
    cans = Pile()
    for x, z, r, h in ((-0.235, -0.25, 0.036, 0.105), (-0.150, -0.30, 0.030, 0.080)):
        cans.turned((x, y, z), (0, 1, 0), [(0, r), (0.004, r + 0.001), (0.006, r), (h * 0.5, r), (h * 0.52, r + 0.001), (h * 0.55, r), (h, r), (h + 0.002, r - 0.002), (h * 0.6, r - 0.003)], 28)
    put(cans.build(film, tin))
    sticks = Pile()
    for k in range(7):
        a = 0.9 * k
        sticks.bar((-0.235 + 0.012 * math.cos(a), y + 0.02, -0.25 + 0.012 * math.sin(a)), (-0.235 + 0.034 * math.cos(a), y + 0.165 + 0.016 * (k % 3), -0.25 + 0.034 * math.sin(a)), 0.0055, 0.0055)
    put(sticks.build(film, olive))
    radio = Pile().box((0.045, y + 0.062, -0.26), (0.092, 0.060, 0.055)).box((0.045, y + 0.126, -0.26), (0.080, 0.004, 0.040))
    radio.pipe([(-0.035, y + 0.12, -0.26), (-0.030, y + 0.150, -0.26), (0.120, y + 0.150, -0.26), (0.125, y + 0.12, -0.26)], 0.0045, 8)
    put(radio.build(film, red, 0.005))
    grille = Pile()
    for k in range(7):
        grille.box((0.010, y + 0.028 + 0.011 * k, -0.2035), (0.044, 0.0030, 0.002))
    for ky in (0.030, 0.062):
        grille.turned((0.108, y + ky, -0.205), (0, 0, 1), [(0, 0.013), (0.011, 0.012), (0.013, 0.009)], 20)
    put(grille.build(film, dark))
    put(Pile().box((0.100, y + 0.097, -0.2040), (0.028, 0.010, 0.0010)).build(film, glow(AMBER, 5)))
    flask = Pile().turned((0.235, y, -0.27), (0, 1, 0), [(0, 0.040), (0.004, 0.043), (0.165, 0.043), (0.180, 0.034), (0.186, 0.034), (0.188, 0.037), (0.228, 0.036), (0.234, 0.030)], 32)
    put(flask.build(film, olive))
    # The toy: a small ship made of a tin, for somebody who never came back for it.
    toy = Pile()
    way = Vector((0.92, 0.05, 0.38)).normalized()
    toy.turned(Vector((0.300, y + 0.034, -0.135)), way, [(-0.060, 0.012), (-0.058, 0.017), (-0.020, 0.021), (0.020, 0.019), (0.045, 0.012), (0.060, 0.003)], 20)
    side = way.cross(Vector((0, 1, 0))).normalized()
    for s in (-1, 1):
        toy.bar(Vector((0.300, y + 0.034, -0.135)) - way * 0.030 + side * s * 0.015, Vector((0.300, y + 0.022, -0.135)) - way * 0.055 + side * s * 0.050, 0.030, 0.0022)
    toy.bar(Vector((0.300, y + 0.050, -0.135)) - way * 0.035, Vector((0.300, y + 0.074, -0.135)) - way * 0.058, 0.0022, 0.026)
    put(toy.build(film, red))


@once
def voss_cloth():
    mat = material("felt", (0.130, 0.095, 0.055), 0.92, Sheen_Weight=0.2)
    w = Wiring(mat)
    where = w.where()
    w.put(w.shader.inputs["Base Color"], w.blend(w.ramp(w.noise(where, 9, 8, 0.7), 0.42, 0.66), (0.150, 0.110, 0.065), (0.055, 0.040, 0.026)))
    w.put(w.shader.inputs["Normal"], w.bump(w.noise(where, 60, 5), 0.5, 0.004, w.bump(w.noise(where, 900, 2), 0.4, 0.0008)))
    return mat


# ---------------------------------------------------------------- who stands there

def voss_at_the_hatch():
    """Voss bent over the open capsule, both hands on its rim. Two shots share him, so he is dressed only once."""
    g = voss.GRIPS
    return voss.actor("luft", dict(belly=(8, 0, 0), chest=(11, 0, 0), neck=(4, 0, 0), head=(0, 0, 0)),
                      hands={"R": ((-0.20, -0.42, 1.30), (0.10, -0.85, 0.35), (0.35, -0.35, -0.80)), "L": ((0.27, -0.38, 1.04), (-0.15, -0.80, -0.55), (0, 0.45, -0.85))},
                      grip={"R": g["rest"], "L": g["rim"]}, legs=True)


def voss_with_the_plate():
    """Voss leaning in with something on a chain in his left hand, the right one on the rim."""
    g = voss.GRIPS
    return voss.actor("kette", dict(belly=(10, 0, 0), chest=(14, 0, 0), neck=(4, 0, 0), head=(0, 0, 0)),
                      hands={"L": ((0.22, -0.52, 1.24), (-0.50, -0.80, 0.15), (-0.50, 0.25, -0.75)), "R": ((-0.24, -0.38, 1.02), (0.12, -0.80, -0.55), (0, 0.45, -0.85))},
                      grip={"L": g["pinch"], "R": g["rim"]})


def voss_at_the_locker():
    """Voss reaching into his locker with the left hand, the right arm hanging."""
    g = voss.GRIPS
    return voss.actor("spind", dict(belly=(6, 0, 0), chest=(9, 0, 0), neck=(4, 0, 0), head=(2, 0, 0)),
                      hands={"L": ((0.20, -0.40, 1.40), (-0.10, -0.90, 0.35), (-0.35, -0.25, -0.85)), "R": ((-0.262, -0.045, 0.862), (-0.02, -0.18, -1.0), (1.0, -0.25, 0.0))},
                      grip={"L": g["rest"], "R": g["rest"]}, legs=True)


def voss_standing():
    """Voss upright, both arms hanging."""
    g = voss.GRIPS
    hang = {side: ((way * 0.262, -0.045, 0.862), (way * 0.02, -0.18, -1.0), (-way, -0.25, 0.0)) for side, way in (("R", -1), ("L", 1))}
    return voss.actor("steht", dict(belly=(3, 0, 0), chest=(5, 0, 0), neck=(3, 0, 0), head=(0, 0, 0)), hands=hang, grip={"R": g["rest"], "L": g["rest"]}, legs=True)


def on_the_rim(he, side, at, yaw, x, firm=0.45):
    """A hand that leans on the lower edge of the hatch, `x` metres from its middle."""
    way = lambda d: dock.in_his_eyes((0, 0, 0), yaw, d)
    spot = dock.in_his_eyes(at, yaw, (x, 0.895, -1.500))
    return he.touch(side, spot, way((-0.25 * x, -0.45, 0.88)), way((0, -0.89, -0.45)), voss.GRIPS["rim"], "palm", firm=firm)


def lamp_beside(he, at, yaw, eye, f):
    """The right hand holds a lamp (dock.torch with `over`) beside his head and searches the pilot's eyes with it."""
    side, high = 0.030 * math.sin(0.085 * f), 0.008 * math.sin(0.13 * f)
    fist = dock.in_his_eyes(at, yaw, (at[0] - 0.300 + 0.35 * side, 1.415 + high, at[2] + 0.455))
    goal = dock.in_his_eyes(at, yaw, kit.add(eye, (side, 0, 0)))
    beam = Vector(goal) - Vector(fist)
    # The beam leaves the fist at the little finger, so the thumb points the other way.
    fingers, palm = he.wield("R", -beam, (0.20, -0.25, 0.95))
    return (*fist, 0.088, 0.034, 0.0, *fingers, *palm, -0.55, 0.10, -0.85, 1.4)


# ---------------------------------------------------------------- the pilot's own hands

class Pilot(voss.Actor):
    """Two arms in a flight suit, seen from between their shoulders. Moves like Voss, but has no face."""

    def __init__(self, root, rig):
        self.root, self.rig, self.parts, self.eyes, self.turns = root, rig, [], [], {}
        self._limbs()


CELL, EDGE = 0.002, (-0.040, -0.080)


def relief(he, side, grip):
    """The inside of the pilot's glove in this grip as a map: how far it comes out of the palm at (along the fingers, to the
    thumb), in cells of CELL from EDGE, measured from the wrist. -1 where there is no hand."""
    glove = next(p for p in he.parts if p.name.startswith(f"flight glove.{side}"))
    basis = {}
    he._grip(side, basis, grip)
    points = np.concatenate([voss.points_of(glove.data), np.ones((len(glove.data.vertices), 1))], axis=1)
    bones = {g.index: np.array(he._frame(g.name, basis) @ he.rest[g.name].inverted()) for g in glove.vertex_groups if g.name in he.rest}
    moved, total = np.zeros((len(points), 3)), np.zeros(len(points))
    pairs = [(v.index, g.group, g.weight) for v in glove.data.vertices for g in v.groups if g.group in bones]
    where, which, much = (np.array(part) for part in zip(*pairs))
    for group, matrix in bones.items():
        mine = which == group
        np.add.at(moved, where[mine], much[mine][:, None] * (points[where[mine]] @ matrix.T)[:, :3])
        np.add.at(total, where[mine], much[mine])
    along, palm, across = (np.array(axis) for axis in he.hold[side])
    rel = moved / np.maximum(total, 1e-6)[:, None] - np.array(he.rest[f"hand.{side}"].translation)
    floor = np.full((130, 90), -1.0)
    i, j = (((rel @ axis - low) / CELL).astype(int) for axis, low in zip((along, across), EDGE))
    good = (i >= 0) & (i < 130) & (j >= 0) & (j < 90) & (total > 0.5)
    np.maximum.at(floor, (i[good], j[good]), (rel @ palm)[good])
    # The skin has its points a little further apart than the cells in some places.
    for _ in range(2):
        near = np.stack([np.roll(floor, (a, b), (0, 1)) for a in (-1, 0, 1) for b in (-1, 0, 1)])
        there = near > -0.5
        fill = np.where(there, near, 0).sum(0) / np.maximum(there.sum(0), 1)
        floor = np.where((floor < -0.5) & (there.sum(0) >= 4), fill, floor)
    return floor


def spots():
    """(along, to the thumb) of every cell of a relief."""
    return np.meshgrid(EDGE[0] + CELL * (np.arange(130) + 0.5), EDGE[1] + CELL * (np.arange(90) + 0.5), indexing="ij")


def come_to_rest(floor, at, turn, face=1):
    """How the plate lies on a hand: its middle, right and up as (along, to the thumb, out of the palm), and the relief with the
    plate on it. `at` is where its middle is, `turn` how far its long side is turned from the thumb to the fingers.
    It sinks until it lies on three points, so it neither floats nor sticks in the ball of the thumb."""
    s, t = spots()
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    # Across the hand the long side points to the thumb, or away from it when the plate lies on its face.
    x, y = ((t - at[1]) * c + (s - at[0]) * d) * face, (s - at[0]) * c - (t - at[1]) * d
    under = (np.abs(x) < PLATE[0] + 0.001) & (np.abs(y) < PLATE[1] + 0.001)
    # Fingers that stand up around the plate do not carry it.
    has = under & (floor > -0.5) & (floor < 0.040)
    ds, dt, high = s[has] - at[0], t[has] - at[1], floor[has]
    tilt, step = np.zeros(2), 0.30
    height = lambda a, b: (high - a * ds - b * dt).max()
    for _ in range(9):
        tries = [(tilt[0] + step * i, tilt[1] + step * j) for i in range(-3, 4) for j in range(-3, 4)]
        tilt, step = np.array(min(tries, key=lambda ab: height(*ab) + 0.0015 * (ab[0] ** 2 + ab[1] ** 2))), step * 0.42
    thick = PLATE[2] + 0.0004
    middle = height(*tilt) + thick
    lift = lambda v: np.array((v[0], v[1], tilt[0] * v[0] + tilt[1] * v[1])) / math.sqrt(1 + (tilt[0] * v[0] + tilt[1] * v[1]) ** 2)
    right, up = lift((d * face, c * face)), lift((c, -d))
    top = middle + tilt[0] * (s - at[0]) + tilt[1] * (t - at[1]) + thick
    return (at[0], at[1], middle), right, up, np.where(under, np.maximum(floor, top), floor)


def touching(floor, right, up, at):
    """How far out of the palm the middle of the plate has to be, so that it just touches the hand with these directions."""
    right, up = (np.asarray(v, float) for v in (right, up))
    x, y = (a.ravel() for a in np.meshgrid(np.linspace(-PLATE[0], PLATE[0], 54), np.linspace(-PLATE[1], PLATE[1], 36)))
    thick = np.cross(right, up) * (PLATE[2] + 0.0004)
    over = -1.0
    for side in (-1, 1):
        p = x[:, None] * right + y[:, None] * up + side * thick
        i, j = (((p[:, k] + at[k] - EDGE[k]) / CELL).astype(int) for k in (0, 1))
        good = (i >= 0) & (i < floor.shape[0]) & (j >= 0) & (j < floor.shape[1])
        high = np.where(good, floor[np.clip(i, 0, floor.shape[0] - 1), np.clip(j, 0, floor.shape[1] - 1)], -1.0)
        over = max(over, float((high - p[:, 2]).max()))
    return over


def thumb_on(he, side, grip, lies, right, up):
    """The same grip with the thumb on the plate, at the place it reaches most easily. The plate as come_to_rest() left it."""
    lies, right, up = (np.array(part) for part in (lies, right, up))
    out = np.cross(right, up)
    out *= math.copysign(1, out[2])
    calm, chosen = np.array(grip[16:21], dtype=float), None
    # The glove is 3 mm thicker than the thumb in it.
    for x in np.linspace(-0.045, 0.045, 10):
        for y in (-0.024, -0.010, 0.006):
            spot = lies + x * right + y * up + (PLATE[2] + 0.0036) * out
            goal = Vector((spot[0], spot[2], spot[1]))
            if spot[1] < lies[1] + 0.012:
                continue
            cost = lambda v: (he.fingertip(side, (*grip[:16], *v), "thumb") - goal).length * 1000 + 0.0010 * float(((v - calm) ** 2).sum())
            best, step = calm.copy(), 16.0
            worth = cost(best)
            while step > 0.8:
                found = False
                for k in range(5):
                    for way in (step, -step):
                        new = best.copy()
                        new[k] += way
                        value = cost(new)
                        if value < worth:
                            best, worth, found = new, value, True
                step = step if found else step * 0.5
            if chosen is None or worth < chosen[0]:
                chosen = worth, best, (he.fingertip(side, (*grip[:16], *best), "thumb") - goal).length, (x, y)
    print(f"film: Daumen {side}: {1000 * chosen[2]:.1f} mm neben der Marke bei {1000 * chosen[3][0]:.0f}/{1000 * chosen[3][1]:.0f} mm, {np.round(chosen[1], 1).tolist()}")
    return (*grip[:16], *chosen[1])


@once
def suit_cloth(color=(0.032, 0.036, 0.043), weave=1500):
    """The black flight suit of the Wraith crew, with the soot of the last hours on it."""
    mat = material("suit", color, 0.70, Specular_IOR_Level=0.3, Sheen_Weight=0.06)
    w = Wiring(mat)
    where = w.where("Rest")
    dust = w.calc("MULTIPLY", w.ramp(w.noise(where, 55, 9, 0.75), 0.50, 0.78), 0.34)
    tone = w.blend(w.ramp(w.noise(where, 9, 6), 0.35, 0.7), tuple(c * 0.6 for c in color), tuple(c * 1.5 for c in color))
    w.put(w.shader.inputs["Base Color"], w.blend(dust, tone, (0.100, 0.083, 0.064)))
    threads = w.calc("ADD", w.noise(where, weave, 2, 0.5, (1, 1, 0.12)), w.noise(where, weave, 2, 0.5, (0.12, 0.12, 1)))
    woven = w.bump(threads, 0.30, 0.0006, w.bump(w.noise(where, 60, 6, 0.6), 0.45, 0.0035))
    # Pads of ribbed rubber on the inner side, worn grey where it grips. Cloth without pads has no such attribute.
    grip = w.attribute("pad")
    knobs = w.ramp(w.cells(where, 420), 0.25, 0.55, 1.0, 0.0)
    w.put(w.shader.inputs["Base Color"], w.blend(w.calc("MULTIPLY", grip, 0.85), w.shader.inputs["Base Color"].links[0].from_socket,
                                                 w.blend(w.ramp(w.noise(where, 70, 7, 0.7), 0.40, 0.66), (0.050, 0.050, 0.052), (0.150, 0.138, 0.120))))
    w.put(w.shader.inputs["Normal"], w.bump(w.calc("MULTIPLY", knobs, grip), 0.7, 0.0007, woven))
    return mat


@once
def suit_shell():
    """Hard plates over the knuckles: dark ceramic, chipped at the edges."""
    mat = material("suit shell", (0.050, 0.054, 0.062), 0.34, 0.35)
    w = Wiring(mat)
    where = w.where("Rest")
    worn = w.calc("MULTIPLY", w.attribute("edge"), w.ramp(w.noise(where, 260, 7, 0.7), 0.42, 0.58))
    scuffs = w.ramp(w.noise(where, 170, 7, 0.75, (1, 0.12, 0.3)), 0.60, 0.70, 0, 0.5)
    dust = w.calc("MULTIPLY", w.ramp(w.noise(where, 44, 9, 0.72), 0.46, 0.74), 0.42)
    tone = w.blend(w.calc("MAXIMUM", worn, scuffs), (0.050, 0.054, 0.062), (0.27, 0.26, 0.25))
    w.put(w.shader.inputs["Base Color"], w.blend(dust, tone, (0.110, 0.090, 0.068)))
    w.put(w.shader.inputs["Roughness"], w.calc("ADD", w.ramp(w.noise(where, 90, 6), 0.3, 0.7, 0.26, 0.42), w.calc("MULTIPLY", dust, 0.7)))
    return mat


def pilot(film):
    """The pilot's arms. Their root stands where the feet would be, the eyes are 1.57 metres above it."""
    from mathutils.bvhtree import BVHTree
    body = voss.load_body()
    rig = voss.bones_for(body)
    root = link(bpy.data.objects.new("pilot", None))
    root.rotation_mode = "QUATERNION"
    rig.parent = root
    ring_steel = material("suit ring", (0.16, 0.165, 0.175), 0.28, 0.95)
    parts = []
    for k, side in enumerate(voss.SIDES):
        bones = rig.data.bones
        along, palm, across = (np.array(axis) for axis in voss.hand_axes(rig, side))
        every = {part for finger in voss.FINGERS for part in voss.finger_part(k, finger, 0, 1, 2, 3)}
        elbow, wrist = bones[f"lower.{side}"].head_local.copy(), bones[f"hand.{side}"].head_local.copy()
        up = (elbow - wrist).normalized()
        glove = voss.cut_out(body, {voss.HAND[k], voss.LOWER_ARM[k]} | every, 3, f"flight glove.{side}")
        voss.trim(glove, lambda c: (c - wrist).dot(up) > 0.075)
        mesh = glove.data
        voss.relax(glove, 22)
        points, normals = voss.points_of(mesh), voss.normals_of(mesh)
        height = (points - np.array(wrist)) @ np.array(up)
        folds = np.zeros(len(points))
        for finger, sets in voss.FINGERS.items():
            for n in (2, 3):
                bone = bones[f"{finger}{n}.{side}"]
                way = np.array((bone.tail_local - bone.head_local).normalized())
                rel = points - np.array(bone.head_local)
                s, d = rel @ way, np.linalg.norm(rel - (rel @ way)[:, None] * way, axis=1)
                folds = np.maximum(folds, np.exp(-(s / 0.0030) ** 2) * (d < 0.013))
        # Grip pads: one on every link of every finger, three on the palm.
        front, pad = voss.soft(normals @ palm, 0.15, 0.45), np.zeros(len(points))
        for finger in voss.FINGERS:
            for n in ((2, 3) if finger == "thumb" else (1, 2, 3)):
                bone = bones[f"{finger}{n}.{side}"]
                way = np.array(bone.tail_local - bone.head_local)
                long = np.linalg.norm(way)
                rel = points - np.array(bone.head_local)
                s = rel @ way / long
                d = np.linalg.norm(rel - s[:, None] * way / long, axis=1)
                low = 0.62 if n == 1 else 0.16
                pad = np.maximum(pad, voss.soft(s, low * long, low * long + 0.002) * voss.soft(-s, -0.92 * long, -0.92 * long + 0.002) * (d < 0.0165))
        rel = points - np.array(bones[f"middle1.{side}"].head_local)
        s, t = rel @ along, rel @ across
        for s0, t0, a0, b0 in ((-0.006, 0.0, 0.012, 0.036), (-0.050, -0.020, 0.026, 0.015), (-0.052, 0.020, 0.024, 0.014)):
            pad = np.maximum(pad, voss.soft(1 - np.maximum(np.abs(s - s0) / a0, np.abs(t - t0) / b0), 0.0, 0.10))
        pad = pad * front
        voss.write_points(mesh, points + normals * (0.0029 - 0.0011 * folds + 0.0008 * pad + 0.0030 * voss.soft(height, 0.0, 0.05))[:, None])
        mesh.attributes.new("pad", "FLOAT", "POINT").data.foreach_set("value", pad)
        mesh.materials.append(suit_cloth())

        # Plates: pieces of the glove itself, lifted and thickened.
        points, normals = voss.points_of(mesh), voss.normals_of(mesh)
        back = -(normals @ palm)
        chosen = np.zeros(len(points), dtype=bool)
        for finger in voss.FINGERS:
            spans = {"thumb": ((1, 0.30, 0.92), (2, 0.16, 0.86))}.get(finger, ((1, 0.42, 0.90), (2, 0.16, 0.84), (3, 0.12, 0.80)))
            for n, low, high in spans:
                bone = bones[f"{finger}{n}.{side}"]
                way = np.array(bone.tail_local - bone.head_local)
                long = np.linalg.norm(way)
                way /= long
                rel = points - np.array(bone.head_local)
                s = rel @ way
                off = rel - s[:, None] * way
                d = np.linalg.norm(off, axis=1)
                lift = -palm - way * (-palm @ way)
                if finger == "thumb":
                    lift = np.cross(way, np.array((bones[f"index1.{side}"].head_local - bone.head_local).normalized()))
                    lift *= math.copysign(1, lift @ -palm)
                lift /= np.linalg.norm(lift)
                chosen |= (s > low * long) & (s < high * long) & (d < 0.0155) & ((off @ lift) > 0.62 * d)
        # One shield over the back of the hand.
        root_line = np.array(bones[f"middle1.{side}"].head_local)
        rel = points - root_line
        s, t = rel @ along, rel @ across
        chosen |= (back > 0.50) & (s < -0.010) & (s > -0.058) & (np.abs(t + 0.004) < 0.034 + 0.10 * (s + 0.010))
        shells = link(glove.copy())
        shells.data, shells.name = mesh.copy(), f"flight shells.{side}"
        keep = np.fromiter((all(chosen[i] for i in p.vertices) for p in shells.data.polygons), dtype=bool)
        voss.only(shells)
        shells.data.polygons.foreach_set("select", ~keep)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.mesh.delete(type="FACE")
        bpy.ops.object.mode_set(mode="OBJECT")
        border = voss.rim(shells.data)
        voss.relax(shells, 10, ~border)
        voss.relax(shells, 6)
        points, normals = voss.points_of(shells.data), voss.normals_of(shells.data)
        border = voss.rim(shells.data)
        voss.write_points(shells.data, points + normals * np.where(border, 0.0010, 0.0024)[:, None])
        worn = border.astype(float)
        edges = np.empty(len(shells.data.edges) * 2, dtype=np.int64)
        shells.data.edges.foreach_get("vertices", edges)
        a, b = edges.reshape(-1, 2).T
        np.maximum.at(worn, a, 0.6 * border[b])
        np.maximum.at(worn, b, 0.6 * border[a])
        shells.data.attributes.new("edge", "FLOAT", "POINT").data.foreach_set("value", worn)
        shells.data.materials.clear()
        shells.data.materials.append(suit_shell())
        # Below the ring nothing bends with the wrist any more.
        points = voss.points_of(mesh)
        firm = voss.soft((points - np.array(wrist)) @ np.array(up), 0.004, 0.030)
        groups = {g.index: g for g in glove.vertex_groups}
        fixed = glove.vertex_groups[f"twist.{side}"]
        for v in mesh.vertices:
            u = float(firm[v.index])
            if u > 0:
                for g in [(groups[g.group], g.weight) for g in v.groups]:
                    g[0].add([v.index], g[1] * (1 - u), "REPLACE")
                fixed.add([v.index], u + (1 - u) * sum(g.weight for g in v.groups if g.group == fixed.index), "REPLACE")
        for piece in (glove, shells):
            voss.follow(piece, rig).modifiers["bones"].use_deform_preserve_volume = True
        wall = shells.modifiers.new("wall", "SOLIDIFY")
        wall.thickness, wall.offset = 0.0022, -1

        # The ring that locks the glove to the sleeve.
        tree = BVHTree.FromPolygons([tuple(p) for p in voss.points_of(mesh)], [tuple(p.vertices) for p in mesh.polygons])
        side_way = Vector(across - np.array(up) * (across @ np.array(up))).normalized()
        front = Vector(up).cross(side_way)

        def around(h, grow, count=72):
            middle = wrist + up * h
            reach = []
            for a in range(count):
                way = side_way * math.cos(math.tau * a / count) + front * math.sin(math.tau * a / count)
                hit = tree.ray_cast(middle, way)[0]
                reach.append((hit - middle).length if hit else 0.03)
            reach = np.array(reach)
            smooth = sum(np.roll(reach, i) for i in range(-9, 10)) / 19
            return [middle + (side_way * math.cos(math.tau * a / count) + front * math.sin(math.tau * a / count)) * (smooth[a] + grow) for a in range(count)]

        def skin(rows):
            count = len(rows[0])
            verts = [tuple(p) for row in rows for p in row]
            faces = [(i * count + a, i * count + (a + 1) % count, (i + 1) * count + (a + 1) % count, (i + 1) * count + a) for i in range(len(rows) - 1) for a in range(count)]
            new = bpy.data.meshes.new("cuff")
            new.from_pydata(verts, [], faces)
            new.polygons.foreach_set("use_smooth", [True] * len(faces))
            return link(bpy.data.objects.new("cuff", new))

        ring = skin([around(0.055, g) if z is None else around(0.040 + z, g) for z, g in ((0.000, 0.002), (0.000, 0.0085), (0.0015, 0.0100), (0.0085, 0.0100), (0.0100, 0.0085),
                     (0.0100, 0.0070), (0.0125, 0.0070), (0.0125, 0.0095), (0.0140, 0.0110), (0.0230, 0.0110), (0.0245, 0.0095), (0.0245, 0.0030))])
        ring.data.set_sharp_from_angle(angle=math.radians(35))
        ring.data.materials.append(ring_steel)
        # The sleeve: bellows behind the ring, then plain cloth to the elbow and beyond.
        rows, reach = [], (elbow - wrist).length
        base = around(0.058, 0.0)
        centre = wrist + up * 0.058
        rough = np.random.default_rng(3 + k)
        phase = rough.uniform(0, math.tau, 6)
        for i in range(150):
            h = 0.058 + (reach - 0.03) * i / 149
            u = (h - 0.058) / (reach - 0.03)
            bellow = 0.0042 * math.sin(h * math.tau / 0.0125) * (1 - kit.smooth((h - 0.120) / 0.02))
            middle = wrist + up * h
            row = []
            for a, p in enumerate(base):
                turn = math.tau * a / len(base)
                crease = 0.0030 * math.sin(3 * turn + 60 * h + phase[0] + 1.5 * math.sin(2 * turn + phase[1])) + 0.0022 * math.sin(5 * turn - 95 * h + phase[2] + 2 * math.sin(turn + 40 * h))
                way = (p - centre)
                row.append(middle + way.normalized() * (way.length + 0.0085 + 0.020 * u + bellow + crease * kit.smooth((h - 0.115) / 0.04)))
            rows.append(row)
        sleeve = skin(rows)
        sleeve.data.materials.append(suit_cloth())
        voss.follow(ring, rig, f"twist.{side}")
        # The sleeve turns with the ring in front and with the elbow behind.
        for name in ("twist", "lower"):
            sleeve.vertex_groups.new(name=f"{name}.{side}")
        for v in sleeve.data.vertices:
            back = float(voss.soft((v.co - wrist).dot(up), 0.060, reach * 0.95))
            sleeve.vertex_groups[f"twist.{side}"].add([v.index], 1 - back, "REPLACE")
            sleeve.vertex_groups[f"lower.{side}"].add([v.index], back, "REPLACE")
        voss.follow(sleeve, rig)
        parts += [glove, shells, ring, sleeve]
    bpy.data.objects.remove(body)
    he = Pilot(root, rig)
    he.parts = parts
    for part in parts:
        if part.parent is None:
            part.parent = root
    return he
