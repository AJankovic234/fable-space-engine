"""What the shots of prolog-schleier.mp4 share: palette, belt, sparks, tear in space, pilot."""
import math

CYAN, EMBER = (0.10, 0.80, 1.0), (1.0, 0.27, 0.05)
WRAITH = ("Ships/Models/StealthWingMeshes.js", "StealthWingMeshes_wraith")
CAPSULE = ("Story/Prologue/PrologueModels.js", "obsidianCapsuleMesh")
# The capsule carries the pilot's seat, it has to fit under the canopy it comes out of.
CAPSULE_SIZE = 0.80
WOUND = (2.6, 0.9, 3.4)


def smooth(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def mix(a, b, u):
    return tuple(p + (q - p) * u for p, q in zip(a, b))


def add(a, b, k=1.0):
    return tuple(p + q * k for p, q in zip(a, b))


def shake(f, hits, tilt=1.0):
    """Camera offset after blasts: ((frame, strength), ...)."""
    kick = sum(a * math.exp(-(f - at) / 5) for at, a in hits if f >= at)
    return kick * math.sin(f * 2.9) * tilt, kick * math.cos(f * 3.7), kick * 0.4 * math.sin(f * 4.3)


def gliding(points):
    """A smooth path through ((frame, (x, y, z)), ...), without stops at the points."""
    def at(f):
        if f <= points[0][0]:
            return points[0][1]
        if f >= points[-1][0]:
            return points[-1][1]
        i = next(i for i in range(len(points) - 1) if f < points[i + 1][0])
        (t0, p0), (t1, p1) = points[i], points[i + 1]
        slope = lambda j: tuple(0.0 for _ in p0) if j in (0, len(points) - 1) else tuple(
            (b - a) / (points[j + 1][0] - points[j - 1][0]) for a, b in zip(points[j - 1][1], points[j + 1][1]))
        m0, m1, d = slope(i), slope(i + 1), t1 - t0
        u = (f - t0) / d
        h = (2 * u**3 - 3 * u * u + 1, u**3 - 2 * u * u + u, 3 * u * u - 2 * u**3, u**3 - u * u)
        return tuple(h[0] * a + h[1] * d * s + h[2] * b + h[3] * d * e for a, s, b, e in zip(p0, m0, p1, m1))
    return at


# The Wraith's back around the canopy: z, then (x, y) from the spine over the valley to the engine hump.
# From wraithRibs in StealthWingMeshes.fs.
BACK = ((-5.6, (0, 0.42), (0.20, 0.41), (0.42, 0.31), (0.58, 0.22), (0.74, 0.12)),
        (-4.0, (0, 0.66), (0.30, 0.64), (0.62, 0.50), (0.84, 0.38), (1.06, 0.25)),
        (-2.4, (0, 0.86), (0.40, 0.83), (0.76, 0.65), (1.04, 0.57), (1.42, 0.46)),
        (-0.4, (0, 1.00), (0.46, 0.96), (0.78, 0.74), (1.08, 0.80), (1.58, 0.74)),
        (2.0, (0, 1.06), (0.46, 1.02), (0.74, 0.76), (1.06, 0.96), (1.64, 0.92)))


def between(points, at):
    """Straight lines through ((position, value), ...)."""
    for (a, p), (b, q) in zip(points, points[1:]):
        if at <= b:
            break
    return p + (q - p) * min(1, max(0, (at - a) / (b - a)))


def deck(z, x=0.0):
    """Height of the Wraith's back under and beside the canopy."""
    return between([(at, between(row, abs(x))) for at, *row in BACK], z)


def sill(z):
    """Half the width of the canopy where it meets the back."""
    return between(((-5.38, 0.15), (-4.85, 0.36), (-3.7, 0.58), (-2.3, 0.68), (-0.7, 0.60), (0.9, 0.38), (1.28, 0.21)), z)


def is_canopy(x, y, z, channel):
    # Glass and rubber exist nowhere else on this ship. The frame is metal and stands above the back.
    return abs(x) < 0.8 and -5.5 < z < 1.4 and (-4 < channel <= -2 or y > deck(z, x) + 0.03)


def is_hull(x, y, z, channel):
    return not is_canopy(x, y, z, channel)


def night(film, key=(-0.62, 0.42, -0.66), strength=3.4, haze=True):
    """The edge of Gütsel: one cold sun behind the rocks, no planet, dust in between."""
    film.sky(low=(0.0006, 0.0012, 0.0020), high=(0.0050, 0.0105, 0.0150), stars=0.8, ambient=0.018)
    film.sun(key, strength, (0.86, 0.94, 1.0), angle=0.8)
    film.sun((0.7, -0.35, 0.5), 0.10, (0.45, 0.70, 1.0), angle=20)
    if haze:
        film.haze((0.0085, 0.0165, 0.0215), 25, 560, 0.92)


def belt(film, clear, count=230, near=55, far=700, seed_shift=0, spin=6):
    """Rocks all around, except where `clear(at, size)` wants to see something else."""
    dice, stones = film.random, []
    for _ in range(seed_shift):
        dice.random()
    while len(stones) < count:
        reach = near + (far - near) * dice.random() ** 1.5
        a, b = dice.uniform(0, math.tau), dice.gauss(0, 0.32)
        at = (reach * math.sin(a), reach * b, reach * math.cos(a))
        size = (0.8 + 20 * dice.random() ** 5) * (reach / 220) ** 0.7
        if not clear(at, size):
            continue
        stones.append(rock(film, at, size, dice.uniform(-spin, spin)))
    return stones


def rock(film, at, size, spin=0.0, kind=None, turn=None, drift=(0, 0, 0)):
    dice = film.random
    stone = film.model("Engine/Rendering/AsteroidMeshes.js", "rock", 0,
                       dice.randrange(10) if kind is None else kind, rock=True)
    axis = tuple(dice.uniform(-1, 1) for _ in range(3))
    turn = dice.uniform(0, 360) if turn is None else turn
    stretch = (size * dice.uniform(0.8, 1.25), size * dice.uniform(0.65, 1.0), size * dice.uniform(0.8, 1.25))
    last = film.scene.frame_end
    film.place(stone, 0, at, (axis, turn), stretch)
    film.place(stone, last, add(at, drift), (axis, turn + spin * last / 100))
    return stone


def grit(film, centre, spread, count=260, size=(0.006, 0.03), drift=(0, 0, 0)):
    """Ice dust and splinters that catch the sun near the lens."""
    dice = film.random
    last = film.scene.frame_end
    faces = [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)]
    first = []
    for n in range(count):
        if n < 4:
            corners = [tuple(c * dice.uniform(0.5, 1.4) for c in p) for p in
                       ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 0.6, 0), (0, -0.6, 0))]
            chip = film.shape(corners, faces, (0.20, 0.23, 0.26), rough=0.35, smooth=False)
            first.append(chip)
        else:
            chip = first[n % 4].copy()
            chip.animation_data_clear()
            film.scene.collection.objects.link(chip)
        axis = tuple(dice.uniform(-1, 1) for _ in range(3))
        at = tuple(c + dice.uniform(-s, s) for c, s in zip(centre, spread))
        turn = dice.uniform(0, 360)
        film.place(chip, 0, at, (axis, turn), dice.uniform(*size))
        way = tuple(d + dice.uniform(-0.25, 0.25) for d in drift)
        film.place(chip, last, add(at, way, last / 24), (axis, turn + dice.uniform(-170, 170)))


def sparks(film, count, frames, origin, mean, spread, color=(1.0, 0.45, 0.12), power=60, life=(9, 24),
           radius=(0.008, 0.022), drag=0.55):
    """Glowing splinters. `origin` is a point or a function of the frame, speeds are metres per second."""
    dice = film.random
    for _ in range(count):
        start = dice.randint(*frames)
        begin = origin(start) if callable(origin) else origin
        way = tuple(dice.gauss(m, s) for m, s in zip(mean, spread))
        last = dice.randint(*life)
        spark = film.ball(dice.uniform(*radius), color, power)
        film.place(spark, start, begin, size=1)
        film.place(spark, start + last // 2, add(begin, way, last / 48))
        film.place(spark, start + last, add(begin, way, last / 24 * (0.5 + drag / 2)), size=0.15)
        film.show(spark, max(0, start), start + last)


def flicker(f, a=1.7, b=0.63):
    return abs(math.sin(f * a) * math.cos(f * b))


def smoulder(film, ship, frames, watts=260, puffs=6, away=(7.5, 0.8, 6.5), size=3.4, density=1.5):
    """The hit in the starboard engine, relative to the ship: fire light, sparks, smoke."""
    fire = film.lamp(EMBER, 0.25)
    film.attach(fire, ship)
    film.place(fire, 0, WOUND)
    for f in range(frames[0], frames[1], 2):
        film.key(f, watts * (0.25 + 0.75 * flicker(f)), light=fire)
    film.key(frames[1] + 3, 0, light=fire)
    step = 74 / max(1, puffs - 2)
    for n in range(puffs):
        puff = film.smoke((0.30, 0.30, 0.31), 0, seed=n * 3.1)
        film.attach(puff, ship)
        start = frames[0] - 44 + round(n * step)
        film.place(puff, start, WOUND, ((0, 1, 0), n * 40), 0.35)
        film.place(puff, start + 74, add(WOUND, away), ((0.3, 1, 0), n * 40 + 60), size)
        for f, d in ((start, 0), (start + 10, density), (start + 74, 0)):
            film.key(f, d, density=puff)
        if start + 73 >= 0:
            film.show(puff, max(0, start), start + 73)


# ---------------------------------------------------------------- the tear in space

def turbulence(x, y, z, octaves=4, seed=0):
    """Fractal value noise for arrays of coordinates, about -1 to 1."""
    import numpy as np

    def corner(i, j, k):
        n = (i * 374761393 + j * 668265263 + k * 2147483647 + seed * 1274126177) & 0xffffffff
        n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
        return ((n ^ (n >> 16)) & 0xffff) / 32767.5 - 1

    total, weight, size = 0.0, 0.0, 1.0
    for _ in range(octaves):
        cells = [np.floor(c).astype(np.int64) for c in (x, y, z)]
        parts = [c - i for c, i in zip((x, y, z), cells)]
        u, v, w = (t * t * (3 - 2 * t) for t in parts)
        i, j, k = cells
        lerp = lambda a, b, t: a + (b - a) * t
        layer = lerp(lerp(lerp(corner(i, j, k), corner(i + 1, j, k), u), lerp(corner(i, j + 1, k), corner(i + 1, j + 1, k), u), v),
                     lerp(lerp(corner(i, j, k + 1), corner(i + 1, j, k + 1), u),
                          lerp(corner(i, j + 1, k + 1), corner(i + 1, j + 1, k + 1), u), v), w)
        total, weight, size = total + layer * size, weight + size, size * 0.5
        x, y, z = x * 2.03 + 11.3, y * 2.03 + 5.1, z * 1.7 + 2.7
    return total / weight


def tear(film, at, height, width, state, first, last, seed=0, facing=0.0, pixels=(720, 900)):
    """Space splits along a line. `state(frame)` returns how far it gapes (0 to 1) and how bright it burns.

    Every frame is a picture of its own on a card in the scene: burning edges, threads of light that
    are dragged into them, behind the opening the dust of the other side. Returns a light to key.
    """
    import bpy
    import numpy as np
    columns, rows = pixels
    span = width * 3.2
    x, y = np.meshgrid((np.arange(columns) + 0.5) / columns - 0.5, (np.arange(rows) + 0.5) / rows - 0.5)
    x, y = x * span, y * 2
    one = np.ones_like(x)
    # Widest below the middle, with a long thin point above.
    skew = y + 0.30 * (1 - y * y)
    belly = np.clip(1 - skew * skew, 0, 1)
    bend = turbulence(y * 1.3 + seed, one * 0.5, one * seed, 2, seed) * 0.055 * height * belly
    turn = math.radians(facing)
    for f in range(first, last + 1):
        gape, burn = state(f)
        if burn <= 0:
            continue
        # The edges are torn, not cut: coarse bays, fine shreds, all of it crawling.
        ragged = turbulence(y * 4.5, np.sign(x - bend) * 3.0 + seed, one * f * 0.07, 5, seed)
        shreds = turbulence(x * 9 / width, y * 9, one * f * 0.16, 4, seed + 3)
        half = 0.5 * width * gape * belly ** 1.7 * (1 + 0.42 * ragged) + 0.030 * width * gape * shreds
        away = np.abs(x - bend) - half
        reach = belly ** 0.8
        # Threads lie across the edge and stream towards it.
        drag = np.abs(x - bend) * 2.2 / width + f * 0.11
        # Without a middle line: the threads of both sides are strangers.
        side = np.where(x > bend, 37.0, 0.0)
        threads = np.clip(1 - np.abs(turbulence(drag, y * height * 0.42 + side, one * f * 0.05, 4, seed + 7)) * 5.0, 0, 1) ** 2.2
        veil = 0.5 + 0.5 * turbulence(drag * 1.4, y * height * 0.10, one * f * 0.06, 4, seed + 9)
        outside = np.clip(away, 0, None)
        w = width * (0.10 + 0.16 * gape)
        light = np.exp(-outside / (0.006 * width + 0.007 * width * gape)) * 5.5 * (0.55 + 0.45 * shreds)
        light += np.exp(-outside / (0.30 * w)) * (0.25 + 1.6 * threads)
        light += np.exp(-outside / (0.7 * w + 1.6 * w * veil ** 2)) * (0.04 + 0.34 * threads * veil + 0.10 * veil) * belly
        inside = away < 0
        depth = np.clip(-away / width, 0, None)
        # Behind it lies the belt: faint dust with black boulders in front.
        dust = np.clip(turbulence(x * 2.4 / width, y * 3.2, one * 3.3, 5, seed + 21) + 0.35, 0, 1)
        boulders = np.clip(0.5 - 7 * (turbulence(x * 5.5 / width + 9, y * 6.0, one * 1.7, 4, seed + 33) - 0.10), 0, 1)
        other = 0.010 + 0.085 * dust * boulders
        inner = (np.exp(-depth * 55) * 2.4 * (0.6 + 0.4 * shreds) + np.exp(-depth * 11) * 0.12 * (0.3 + threads)) * burn + \
            other * min(burn, 1.6)
        light = np.where(inside, inner, light * burn) * reach
        # A card has an edge, the light must not show it.
        light *= np.clip((0.5 * span - np.abs(x)) / (0.18 * span), 0, 1) ** 1.5
        cold = np.clip(light / 5.0, 0, 1)
        picture = np.empty((rows, columns, 4), np.float32)
        for channel, (deep, hot) in enumerate(((0.05, 0.75), (0.52, 0.97), (0.72, 1.0))):
            picture[..., channel] = light * (deep + (hot - deep) * cold)
        picture[..., 3] = np.clip(-away / (0.006 * width) + 0.5, 0, 1) * (reach > 0.02)
        image = bpy.data.images.new("tear", columns, rows, alpha=True, float_buffer=True, is_data=True)
        image.alpha_mode = "CHANNEL_PACKED"
        image.pixels.foreach_set(picture.ravel())
        image.pack()

        mat = bpy.data.materials.new("tear")
        mat.cycles.emission_sampling = "NONE"
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        nodes.clear()
        out, both, block = (nodes.new(k) for k in ("ShaderNodeOutputMaterial", "ShaderNodeAddShader", "ShaderNodeMixShader"))
        clear, dark = nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeEmission")
        glow, tex, uv = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeTexCoord")
        tex.image, tex.extension, dark.inputs["Strength"].default_value = image, "CLIP", 0
        links.new(uv.outputs["UV"], tex.inputs[0])
        links.new(tex.outputs["Color"], glow.inputs["Color"])
        glow.inputs["Strength"].default_value = 3.0
        links.new(tex.outputs["Alpha"], block.inputs[0])
        links.new(clear.outputs[0], block.inputs[1])
        links.new(dark.outputs[0], block.inputs[2])
        links.new(block.outputs[0], both.inputs[0])
        links.new(glow.outputs[0], both.inputs[1])
        links.new(both.outputs[0], out.inputs["Surface"])
        a, b, c, s = span / 2, height / 2, math.cos(turn), math.sin(turn)
        card = film.shape([(at[0] + i * a * c, at[1] + j * b, at[2] + i * a * s) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
                          [(0, 1, 2, 3)], (0, 0, 0), material=mat)
        chart = card.data.uv_layers.new(name="UV")
        chart.data.foreach_set("uv", (0, 0, 1, 0, 1, 1, 0, 1))
        card.visible_shadow = card.visible_diffuse = False
        film.show(card, f, f)
    glow = film.lamp(CYAN, height * 0.10)
    film.place(glow, 0, at)
    return glow


def swallowed(start, tear_at, width, gape):
    """Where something that falls into a tear crosses its edge."""
    side = 1 if start[0] > tear_at[0] else -1
    return tear_at[0] + side * 0.42 * width * gape, tear_at[1] + (start[1] - tear_at[1]) * 0.5, tear_at[2]


def fire(film, at, size, first=None, life=17, heat=1.0, seed=None):
    """Burning gas: white inside, orange outside, frayed. Without `first` it burns all the time."""
    import bpy
    if "fire" not in film.meshes:
        ball = film.ball(1.0, (1, 0.5, 0.2), 1)
        data = ball.data.copy()
        bpy.data.objects.remove(ball)
        mat = bpy.data.materials.new("fire")
        mat.cycles.emission_sampling = "NONE"
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        nodes.clear()

        def calc(kind, a, b):
            node = nodes.new("ShaderNodeMath")
            node.operation = kind
            for socket, value in zip(node.inputs, (a, b)):
                if isinstance(value, (int, float)):
                    socket.default_value = value
                else:
                    links.new(value, socket)
            return node.outputs[0]

        out, both = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeAddShader")
        clear, glow = nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeEmission")
        face, where, info = nodes.new("ShaderNodeLayerWeight"), nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeObjectInfo")
        dim, noise = nodes.new("ShaderNodeAttribute"), nodes.new("ShaderNodeTexNoise")
        dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
        noise.noise_dimensions = "4D"
        noise.inputs["Scale"].default_value, noise.inputs["Detail"].default_value = 1.7, 7
        noise.inputs["Distortion"].default_value = 1.1
        links.new(where.outputs["Object"], noise.inputs["Vector"])
        links.new(calc("ADD", calc("MULTIPLY", info.outputs["Random"], 90.0), calc("MULTIPLY", dim.outputs["Fac"], 0.8)), noise.inputs["W"])
        face.inputs[0].default_value = 0.5
        body = calc("SUBTRACT", 1.0, face.outputs["Facing"])
        # Where the ball grows thin, only the dense strands of the noise still burn.
        burn = calc("MAXIMUM", calc("SUBTRACT", calc("ADD", calc("MULTIPLY", body, 0.95), calc("MULTIPLY", noise.outputs[0], 1.9)), 1.22), 0.0)
        ramp = nodes.new("ShaderNodeValToRGB")
        links.new(burn, ramp.inputs[0])
        stops = ramp.color_ramp.elements
        stops[0].position, stops[0].color = 0.0, (0.35, 0.020, 0.002, 1)
        stops[1].position, stops[1].color = 0.95, (1.0, 0.78, 0.46, 1)
        middle = stops.new(0.38)
        middle.color = (1.0, 0.24, 0.035, 1)
        links.new(ramp.outputs[0], glow.inputs["Color"])
        links.new(calc("MULTIPLY", calc("POWER", burn, 1.7), calc("MULTIPLY", dim.outputs["Fac"], 34.0)), glow.inputs["Strength"])
        links.new(clear.outputs[0], both.inputs[0])
        links.new(glow.outputs[0], both.inputs[1])
        links.new(both.outputs[0], out.inputs["Surface"])
        data.materials.clear()
        data.materials.append(mat)
        film.meshes["fire"] = data
    dice = film.random
    flame = bpy.data.objects.new("fire", film.meshes["fire"])
    flame["lamps"] = 1.0
    flame.rotation_mode = "QUATERNION"
    flame.visible_shadow = False
    film.scene.collection.objects.link(flame)
    axis, turn = tuple(dice.uniform(-1, 1) for _ in range(3)), dice.uniform(0, 360)
    shape = tuple(size * dice.uniform(0.75, 1.3) for _ in range(3))
    if first is None:
        film.place(flame, 0, at, (axis, turn), shape)
        for f in range(0, film.scene.frame_end + 2, 3):
            film.key(f, heat * dice.uniform(0.55, 1.15), lamps=flame)
            film.place(flame, f, size=tuple(s * dice.uniform(0.85, 1.15) for s in shape))
        return flame
    film.place(flame, first, at, (axis, turn), tuple(s * 0.12 for s in shape))
    film.place(flame, first + 3, size=tuple(s * 0.8 for s in shape))
    film.place(flame, first + life, at, (axis, turn + 40), tuple(s * 1.3 for s in shape))
    for f, h in ((first, 3.2 * heat), (first + 3, 1.8 * heat), (first + life // 2, 0.7 * heat), (first + life, 0.02)):
        film.key(f, h, lamps=flame)
    film.show(flame, max(0, first), first + life)
    return flame


# ---------------------------------------------------------------- the pilot without a name

def helmet(film):
    """A closed helmet looking towards +Z. Returns shell and visor, both hang on the shell."""
    around = 128
    wide, high = math.radians(68), math.radians(27)
    drop = math.radians(-5)

    def edge(theta):
        c, s = abs(math.cos(theta)), abs(math.sin(theta))
        # A rounded slot: flat brow, slightly lower towards the ears.
        return ((c / wide) ** 3.2 + (s / high) ** 3.2) ** (-1 / 3.2)

    def point(alpha, theta, lift=0.0, plain=False):
        x, y, z = math.sin(alpha) * math.cos(theta), math.sin(alpha) * math.sin(theta), math.cos(alpha)
        y, z = y * math.cos(drop) + z * math.sin(drop), z * math.cos(drop) - y * math.sin(drop)
        rx, ry, rz = 0.128, 0.155, 0.158
        r = 1 / math.sqrt((x / rx) ** 2 + (y / ry) ** 2 + (z / rz) ** 2)
        # Jaw guard and a crest over the skull.
        jaw = math.exp(-((y + 0.62) / 0.30) ** 2) * max(0.0, z) ** 0.7
        crest = smooth(1 - abs(x) / 0.16) * smooth((y - 0.25) / 0.35)
        r += lift if plain else 0.030 * jaw * smooth(1.35 - abs(x) * 1.6) + 0.007 * crest + lift
        return x * r, y * r * (0.94 if y < 0 else 1.0), z * r

    def skin(rows, color, **look):
        points, faces = [], []
        for row in rows:
            points += [row(math.tau * k / around) for k in range(around)]
        for i in range(len(rows) - 1):
            for k in range(around):
                m = (k + 1) % around
                faces.append((i * around + k, i * around + m, (i + 1) * around + m, (i + 1) * around + k))
        return film.shape(points, faces, color, **look)

    out = [lambda t, s=s: point(edge(t) + (math.pi - edge(t)) * s, t) for s in
           (0.004, 0.012, 0.03, 0.06, 0.10, 0.15, 0.2, 0.26, 0.33, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 0.96, 0.999)]
    lip = [lambda t: point(edge(t) + 0.02, t, -0.012, True)] + \
        [lambda t, a=a, l=l: point(edge(t) + a, t, l) for a, l in ((0.0, -0.006), (-0.002, -0.002), (0.006, 0.001))]
    shell = skin(lip + out, (0.020, 0.024, 0.030), metal=0.35, rough=0.34)
    # The visor is a plain ellipsoid: with the bulge of the jaw in it, reflections would fold.
    visor = skin([lambda t, s=s: point(edge(t) * s, t, -0.007, True) for s in
                  (0.0001, 0.04, 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 0.97, 1.05)],
                 (0.004, 0.005, 0.007), metal=0.0, rough=0.035)
    glass = visor.data.materials[0].node_tree.nodes["Principled BSDF"]
    glass.inputs["Coat Weight"].default_value = 1.0
    glass.inputs["Coat Roughness"].default_value = 0.02
    glass.inputs["Specular IOR Level"].default_value = 1.0
    worn_paint(shell)
    parts = [visor]
    # Seal around the visor, ear pods, a hose to the jaw: read at a glance as a pressure helmet.
    parts.append(film.tube([point(edge(t) + 0.018, t, 0.001) for t in (math.tau * k / 96 for k in range(96))],
                           0.0028, (0.010, 0.012, 0.015), sides=8, closed=True, rough=0.8))
    for side in (-1, 1):
        for r, reach, tone, gloss in ((0.046, 0.014, (0.030, 0.034, 0.042), 0.4), (0.033, 0.021, (0.05, 0.056, 0.066), 0.3),
                                      (0.012, 0.025, (0.09, 0.10, 0.12), 0.25)):
            parts.append(film.tube([(side * 0.112, -0.012, -0.018), (side * (0.122 + reach - 0.003), -0.012, -0.018),
                                    (side * (0.122 + reach), -0.012, -0.018)], [r, r, r * 0.9], tone,
                                   sides=40, metal=0.6, rough=gloss))
        parts.append(film.tube([(side * 0.052, -0.120, 0.112), (side * 0.085, -0.150, 0.112), (side * 0.118, -0.21, 0.07),
                                (side * 0.125, -0.28, 0.02), (side * 0.12, -0.36, 0.0)],
                               0.013, (0.012, 0.013, 0.016), sides=14, rough=0.7))
        parts.append(film.box((side * 0.040, -0.118, 0.150), (0.017, 0.010, 0.010), (0.05, 0.055, 0.065),
                              bevel=0.003, metal=0.7, rough=0.35))
    # Comms block over the brow, vents at the temples.
    for x in (-0.014, 0.0, 0.014):
        parts.append(film.box((x, 0.112, 0.112), (0.0045, 0.006, 0.009), (0.035, 0.04, 0.05), bevel=0.002, metal=0.7, rough=0.35))
    for side in (-1, 1):
        for k in range(4):
            parts.append(film.box((side * 0.108, 0.062 - 0.013 * k, 0.050 - 0.003 * k), (0.010, 0.0022, 0.017),
                                  (0.006, 0.007, 0.009), bevel=0.001, rough=0.7))
    for part in parts:
        film.attach(part, shell)
    return shell, visor


def worn_paint(obj):
    """Scratches and fingerprints for things that fill the frame."""
    tree = obj.data.materials[0].node_tree
    nodes, links = tree.nodes, tree.links
    shader = nodes["Principled BSDF"]
    where = nodes.new("ShaderNodeTexCoord")
    for scale, low, high, socket in ((34, 0.24, 0.52, "Roughness"),):
        tex, span = nodes.new("ShaderNodeTexNoise"), nodes.new("ShaderNodeMapRange")
        tex.inputs["Scale"].default_value, tex.inputs["Detail"].default_value = scale, 9
        links.new(where.outputs["Object"], tex.inputs["Vector"])
        span.inputs["From Min"].default_value, span.inputs["From Max"].default_value = 0.35, 0.65
        span.inputs["To Min"].default_value, span.inputs["To Max"].default_value = low, high
        links.new(tex.outputs[0], span.inputs["Value"])
        links.new(span.outputs[0], shader.inputs[socket])
    grain, bump = nodes.new("ShaderNodeTexNoise"), nodes.new("ShaderNodeBump")
    grain.inputs["Scale"].default_value, grain.inputs["Detail"].default_value = 420, 3
    bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = 0.12, 0.0006
    links.new(where.outputs["Object"], grain.inputs["Vector"])
    links.new(grain.outputs[0], bump.inputs["Height"])
    links.new(bump.outputs[0], shader.inputs["Normal"])


def cloth(obj, scale=700):
    """Woven fabric for the suit and the straps."""
    tree = obj.data.materials[0].node_tree
    nodes, links = tree.nodes, tree.links
    where, weave, folds = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeTexNoise"), nodes.new("ShaderNodeTexNoise")
    weave.inputs["Scale"].default_value = scale
    folds.inputs["Scale"].default_value, folds.inputs["Detail"].default_value = 13, 4
    folds.inputs["Distortion"].default_value = 1.2
    fine, coarse = nodes.new("ShaderNodeBump"), nodes.new("ShaderNodeBump")
    fine.inputs["Strength"].default_value, fine.inputs["Distance"].default_value = 0.4, 0.0008
    coarse.inputs["Strength"].default_value, coarse.inputs["Distance"].default_value = 0.8, 0.012
    for tex in (weave, folds):
        links.new(where.outputs["Object"], tex.inputs["Vector"])
    links.new(folds.outputs[0], coarse.inputs["Height"])
    links.new(weave.outputs[0], fine.inputs["Height"])
    links.new(coarse.outputs[0], fine.inputs["Normal"])
    links.new(fine.outputs[0], nodes["Principled BSDF"].inputs["Normal"])


def pilot(film):
    """Helmet, shoulders, harness and seat, eyes at the origin, looking towards +Z. Returns shell and visor."""
    shell, visor = helmet(film)

    def body(rings, color, **look):
        around, points, faces = 40, [], []
        for y, rx, rz, cz in rings:
            for k in range(around):
                a = math.tau * k / around
                c, s = math.cos(a), math.sin(a)
                points.append((rx * math.copysign(abs(c) ** 0.8, c), y, cz + rz * math.copysign(abs(s) ** 0.8, s)))
        for i in range(len(rings) - 1):
            for k in range(around):
                m = (k + 1) % around
                faces.append((i * around + k, i * around + m, (i + 1) * around + m, (i + 1) * around + k))
        return film.shape(points, faces, color, **look)

    suit = body(((-0.13, 0.070, 0.075, -0.02), (-0.18, 0.085, 0.090, -0.02), (-0.205, 0.15, 0.10, -0.025),
                 (-0.235, 0.205, 0.115, -0.03), (-0.28, 0.232, 0.128, -0.03), (-0.36, 0.235, 0.140, -0.02),
                 (-0.52, 0.205, 0.150, -0.01), (-0.75, 0.19, 0.15, 0.0)), (0.022, 0.025, 0.030), rough=0.85)
    cloth(suit)
    film.tube([(0.098 * math.cos(math.tau * k / 48), -0.165, -0.015 + 0.100 * math.sin(math.tau * k / 48))
               for k in range(48)], 0.016, (0.06, 0.066, 0.078), sides=14, closed=True, metal=0.8, rough=0.3)
    for side in (-1, 1):
        # Shoulder and arm, reaching forward to a stick that no longer answers.
        arm = film.tube([(side * 0.17, -0.245, -0.03), (side * 0.235, -0.27, -0.01), (side * 0.275, -0.36, 0.03),
                         (side * 0.285, -0.47, 0.10), (side * 0.25, -0.54, 0.26), (side * 0.20, -0.55, 0.40)],
                        [0.070, 0.078, 0.070, 0.060, 0.050, 0.044], (0.024, 0.027, 0.032), sides=22, rough=0.85)
        cloth(arm)
        strap = film.shape([(side * x, y, z) for x, y, z in (
            (0.075, -0.195, 0.045), (0.125, -0.200, 0.040), (0.070, -0.26, 0.092), (0.120, -0.265, 0.086),
            (0.060, -0.36, 0.124), (0.110, -0.365, 0.120), (0.045, -0.52, 0.146), (0.095, -0.52, 0.143))],
            [(0, 1, 3, 2), (2, 3, 5, 4), (4, 5, 7, 6)], (0.055, 0.060, 0.066), rough=0.75)
        solid = strap.modifiers.new("solid", "SOLIDIFY")
        solid.thickness, solid.offset = 0.006, 0
        cloth(strap, 1500)
        film.box((side * 0.090, -0.315, 0.114), (0.030, 0.020, 0.007), (0.16, 0.17, 0.19), bevel=0.004, metal=0.9, rough=0.3)
        # Seat wings and the canopy frame behind him.
        film.box((side * 0.215, 0.015, -0.165), (0.030, 0.155, 0.095), (0.020, 0.022, 0.027), bevel=0.018, rough=0.6)
    film.box((0, 0.02, -0.235), (0.20, 0.215, 0.045), (0.017, 0.019, 0.023), bevel=0.02, rough=0.65)
    film.box((0, 0.265, -0.235), (0.115, 0.035, 0.040), (0.045, 0.050, 0.060), bevel=0.012, metal=0.7, rough=0.4)
    return shell, visor


def plume(film, ship, at, radius, length, frames, power, color=(0.07, 0.66, 1.0)):
    """Exhaust of a drive: bright at the nozzle, gone at the tip. `power(frame)` is 0 to 1."""
    import bpy
    rings, around = 14, 24
    points, faces = [], []
    for i in range(rings):
        u = i / (rings - 1)
        r = radius * (0.92 + 0.25 * math.sin(min(1, u * 3) * math.pi) * (1 - u)) * (1 - u) ** 0.55
        points += [(r * math.cos(math.tau * k / around), r * math.sin(math.tau * k / around), u) for k in range(around)]
    for i in range(rings - 1):
        for k in range(around):
            m = (k + 1) % around
            faces.append((i * around + k, i * around + m, (i + 1) * around + m, (i + 1) * around + k))
    mat = bpy.data.materials.new("plume")
    mat.cycles.emission_sampling = "NONE"
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out, both = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeAddShader")
    clear, glow = nodes.new("ShaderNodeBsdfTransparent"), nodes.new("ShaderNodeEmission")
    glow.inputs["Color"].default_value = (*color, 1)
    where, part, face = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeLayerWeight")
    links.new(where.outputs["Object"], part.inputs[0])

    def calc(kind, a, b):
        node = nodes.new("ShaderNodeMath")
        node.operation = kind
        for socket, value in zip(node.inputs, (a, b)):
            if isinstance(value, (int, float)):
                socket.default_value = value
            else:
                links.new(value, socket)
        return node.outputs[0]

    dim = nodes.new("ShaderNodeAttribute")
    dim.attribute_type, dim.attribute_name = "OBJECT", "lamps"
    face.inputs[0].default_value = 0.5
    fade = calc("POWER", calc("MAXIMUM", calc("ADD", 1.0, part.outputs[1]), 0.0), 2.4)
    core = calc("POWER", calc("SUBTRACT", 1.0, face.outputs["Facing"]), 2.6)
    links.new(calc("MULTIPLY", calc("MULTIPLY", fade, core), calc("MULTIPLY", dim.outputs["Fac"], 4.2)), glow.inputs["Strength"])
    links.new(clear.outputs[0], both.inputs[0])
    links.new(glow.outputs[0], both.inputs[1])
    links.new(both.outputs[0], out.inputs["Surface"])
    jet = film.shape(points, faces, color, material=mat)
    jet.visible_shadow = False
    film.attach(jet, ship)
    light = film.lamp(color, radius)
    film.attach(light, ship)
    film.place(light, 0, add(at, (0, 0, radius * 1.6)))
    for f in range(*frames):
        p = max(0.0, power(f))
        film.place(jet, f, at, size=(1, 1, max(0.01, length * (0.35 + 0.65 * p) * (0.94 + 0.12 * flicker(f, 2.3, 1.1)))))
        film.key(f, p, lamps=jet)
        film.key(f, 900 * p * radius, light=light)
    return jet


def bolt(film, start, end, first, frames, color=(1.0, 0.22, 0.30), length=9.0, radius=0.16, power=34):
    """A shot on its way from one point to another."""
    from mathutils import Vector
    way = (Vector(end) - Vector(start)).normalized()
    half = way * length / 2
    shot = film.tube([tuple(-half), tuple(half * 0.6), tuple(half)], [radius * 0.25, radius, radius * 0.4], color, sides=8, glow=power)
    film.place(shot, first, start)
    film.place(shot, first + frames, end)
    for curve in shot.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
        for key in curve.keyframe_points:
            key.interpolation = "LINEAR"
    film.show(shot, max(0, first), first + frames)
    return shot


def blast(film, at, size, first, life=20, watts=2600, parent=None):
    """An explosion: a flash, then a few fireballs that roll into each other."""
    dice = film.random
    for n in range(4):
        aside = tuple(size * 0.45 * dice.uniform(-1, 1) for _ in range(3)) if n else (0, 0, 0)
        part = fire(film, add(at, aside), size * (1.0 if n == 0 else dice.uniform(0.4, 0.75)), first + (n + 1) // 2, life - n)
        if parent:
            film.attach(part, parent)
    lamp = film.lamp((1.0, 0.5, 0.2), size * 0.5)
    if parent:
        film.attach(lamp, parent)
    film.place(lamp, 0, at)
    for f, u in ((first - 1, 0), (first + 1, 1), (first + 8, 0.25), (first + life, 0)):
        film.key(f, watts * size * size * u, light=lamp)
