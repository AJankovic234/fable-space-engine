"""Study, not a film: Voss dressed, holding a plate on its chain, a lamp, pointing and resting."""
import math

import dock_kit as dock
import tag_kit as tags
import voss

FRAMES = 60
SAMPLES = 24
SOUND = []

# Every pose stands for ten frames.
POSES = ("chain", "lamp", "rest", "point", "rim", "back")


def build(film):
    film.sky((0.02, 0.02, 0.024), (0.05, 0.045, 0.04), stars=0, ambient=0.25)
    he = voss.actor("studie", dict(belly=(8, 0, 0), chest=(10, 0, 0), neck=(2, 0, 0), head=(0, 0, 0)),
                    hands={"L": ((0.22, -0.40, 1.16), (-0.35, -0.85, 0.25), (-0.75, 0.2, -0.4)), "R": ((-0.262, -0.06, 0.862), (0, -0.2, -1), (1, -0.2, 0))},
                    grip={"L": voss.GRIPS["pinch"], "R": voss.GRIPS["rest"]}, legs=True)
    g = voss.GRIPS
    plate = tags.plate(film)
    hold = (0.10, -0.52, 1.28)
    fingers, palm = he.wield("R", (0.15, -1, -0.05), (0.25, -0.1, 0.9))
    left = {"chain": he.touch("L", hold, (-0.55, -0.75, 0.10), (-0.55, 0.25, -0.75), g["pinch"], "pinch"),
            "lamp": he.loose("L"), "rest": he.loose("L"),
            "point": he.touch("L", (0.26, -0.70, 1.36), (0.0, -1, 0.03), (-0.75, 0, -0.65), g["point"], "index tip"),
            "rim": he.touch("L", (0.26, -0.42, 1.00), (-0.15, -0.75, -0.55), (0.0, 0.55, -0.8), g["rim"], "palm"),
            "back": he.touch("L", (0.16, -0.40, 1.22), (-0.6, -0.5, 0.5), (-0.5, 0.75, 0.3), g["three"], "three")}
    right = {"lamp": he.still("R", (-0.27, -0.42, 1.30), fingers, palm, firm=2)}
    grip = {"chain": g["pinch"], "lamp": g["rest"], "rest": g["rest"], "point": g["point"], "rim": g["rim"], "back": g["three"]}
    torch, bulb = dock.torch(film, he, "R")
    for n, name in enumerate(POSES):
        for f in (10 * n, 10 * n + 9):
            he.pose(f, {"L": left[name], "R": right.get(name, he.loose("R"))}, {"L": grip[name], "R": g["lamp"]}, (0.0, -2.0, 1.45))
    x, y, z = hold
    tags.lay(plate, 0, (x, z - 0.07, -y), (1, 0, 0), (0, 1, 0))
    dock.panel(film, (-1.6, 2.4, 1.8), (0, 1.2, 0), 60, (1, 0.9, 0.78), (0.9, 0.9))
    dock.panel(film, (1.8, 1.9, 0.4), (0, 1.2, 0), 40, (1, 0.62, 0.3), (0.5, 0.9))
    dock.panel(film, (0.2, 2.6, -1.8), (0, 1.3, 0), 50, (0.7, 0.8, 1.0), (0.9, 0.5))

    def sight(f):
        side = f % 10
        a = math.radians((8, -58, 62, 150)[0 if side < 3 else 1 if side < 6 else 2 if side < 8 else 3])
        return (1.75 * math.sin(a), 1.35, 1.75 * math.cos(a)), (0.03, 1.18, 0.12), 0

    film.camera(sight, lens=40)
