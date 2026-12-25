"""Study, not a film: Voss's head alone, in plain light and in the light of the hatch. Quick, because nothing is dressed."""
import dock_kit as dock
import voss

try:
    import bpy
except ImportError:
    pass

FRAMES = 30
SAMPLES = 40
SOUND = []

# Frame: camera, aim, lens.
VIEWS = {0: ((0.10, 1.60, 0.95), (0.0, 1.555, 0.0), 62), 5: ((-0.62, 1.60, 0.72), (0.0, 1.555, 0.02), 62), 10: ((0.02, 1.30, 1.02), (0.0, 1.57, 0.0), 46), 15: ((0.02, 1.30, 1.02), (0.0, 1.57, 0.0), 46)}


def build(film):
    film.sky((0.0, 0.0, 0.0), (0.0, 0.0, 0.0), stars=0, ambient=0.03)
    before = set(bpy.context.scene.collection.objects)
    body = voss.load_body()
    rig = voss.bones_for(body)
    voss.build_head(body, rig)
    bpy.data.objects.remove(body)
    he = voss.Actor(None, rig, [o for o in bpy.context.scene.collection.objects if o not in before])
    for f, (eye, _, _) in VIEWS.items():
        look = (eye[0], -eye[2], eye[1]) if f != 15 else (0.1, -0.5, 1.05)
        for g in (f, f + 4):
            he.pose(g, gaze=look, head=(4 if f >= 10 else 0, 0, 0))
    # The first two views show him without the mask, in daylight.
    for part in bpy.context.scene.collection.objects:
        if part.name.startswith(("mask", "filter", "strap", "valve", "respirator")):
            film.show(part, 10)
    day = [dock.panel(film, (-1.3, 2.3, 1.2), (0, 1.55, 0), 60, (1.0, 0.94, 0.86), (0.6, 0.6)), dock.panel(film, (1.4, 1.9, 0.2), (0, 1.55, 0), 40, (0.80, 0.88, 1.0), (0.4, 0.8)),
           dock.panel(film, (0.2, 1.2, 1.4), (0, 1.55, 0), 8, (1.0, 0.95, 0.9), (0.5, 0.3))]
    night = [dock.panel(film, (-1.55, 2.3, 1.36), (-0.05, 1.5, 0.16), 45, dock.WARM, (0.9, 0.6)), dock.panel(film, (1.10, 2.5, -1.04), (0.0, 1.5, 0.06), 60, dock.SODIUM, (0.5, 0.5)),
             dock.panel(film, (-1.30, 2.2, -0.94), (0.0, 1.5, 0.06), 34, dock.SODIUM, (0.4, 0.6)), dock.panel(film, (-0.47, 1.30, 0.94), (0.0, 1.50, 0.21), 1.3, dock.WARM, (0.35, 0.25))]
    for lamps, first, last in ((day, 0, 9), (night, 10, 29)):
        for lamp in lamps:
            film.show(lamp, first, last)
    where = lambda f: VIEWS[max((k for k in VIEWS if k <= f), default=0)]
    eye = film.camera(lambda f: (*where(f)[:2], 0), lens=62)
    data = getattr(eye, "data", eye)
    for f, (_, _, lens) in VIEWS.items():
        for g in (f, f + 4):
            data.lens = lens
            data.keyframe_insert("lens", frame=g)
