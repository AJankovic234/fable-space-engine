"""Study, not a film: the pilot's hand in several poses."""
try:
    import bpy
    from mathutils import Vector
except ImportError:
    pass
import tag_kit as tags
import dock_kit as dock
FRAMES = 120
SAMPLES = 40
SOUND = []

GRIPS = [(0.10, 0.10, 0.06, 0.0, 0.8), (0.25, 0.2, 0.2, 0.0, 0.3), (0.40, 0.75, 0.46, 0.5, 0.3), (0.95, 0.9, 0.95, 0.7, 0.0)]

def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.05)
    he = tags.pilot(film)
    c = Vector((-0.25, -0.45, 1.25))
    g = lambda v: (v[0], v[2], -v[1])
    for n, grip in enumerate(GRIPS):
        for k, (fingers, palm) in enumerate((((0.5, -0.5, 0.6), (0.3, 0.8, 0.3)), ((0.6, -0.1, 0.7), (-0.2, -1, 0.0)))):
            f = 10 * (2 * n + k)
            for ff in (f - 4, f + 4): he.pose(ff, {"R": (tuple(c - Vector(fingers).normalized() * 0.09), fingers, palm), "L": ((0.6, 0, 1), (0, 0, -1), (0, 1, 0))}, {"R": grip})
    dock.panel(film, g(c + Vector((-0.5, -0.6, 0.5))), g(c), 14, (1, .85, .7), (0.4, 0.4))
    dock.panel(film, g(c + Vector((0.6, 0.2, 0.3))), g(c), 14, (1, .6, .3), (0.3, 0.3))
    film.camera(lambda f: (g(c + Vector((0, -0.60, 0.0))), g(c + Vector((0, 0, -0.04))), 0), lens=50)
