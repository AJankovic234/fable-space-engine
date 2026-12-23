"""Film frames 186 to 377: along the cutter that could fly again one day. It has no engines and stands on trestles.

Line 6 starts on frame 1. The engine fades to black from frame 158 on, so the end is calm.
"""
import math

import dock_kit as dock
import schleier_kit as kit

FRAMES = 192
SAMPLES = 28
SOUND = [(1, "public/assets/sfx/kestrel_wake_06_voss.mp3", 0)]
SIZE, HERE, YAW = 2.4, (0.6, 1.72, -34.0), 128


def standing(x, y, z):
    """The gutted cutter: no engines, no port boom tip, open flank."""
    x = -x
    if z > 1.02 and abs(x) > 0.34:
        return False
    if x > 1.0 and z < -1.15 + 0.15 * math.sin(9 * y):
        return False
    # Two plates of the forward hull are gone, the frames show.
    if -1.02 + 0.05 * math.sin(11 * y) < z < -0.42 and x > 0.36 and -0.16 < y < 0.24:
        return False
    if 0.10 < z < 0.92 and 0.34 < x < 1.05 and y > 0.05 + 0.05 * math.sin(14 * z):
        return False
    return True


def sight(f):
    u = f / 191
    eye = kit.mix((-7.0, 1.20, -23.2), (-1.8, 1.60, -21.6), 0.5 * u + 0.5 * kit.smooth(u))
    aim = kit.mix((-1.8, 2.30, -34.0), (0.8, 2.75, -34.5), kit.smooth(u))
    return kit.add(eye, (0, 0.008 * math.sin(f * 0.05), 0)), aim, 0.4 * math.sin(f * 0.021)


def build(film):
    film.sky((0, 0, 0), (0, 0, 0), stars=0, ambient=0.022)
    film.haze((0.105, 0.072, 0.044), 9.0, 110, 0.62)
    dock.yard(film, without=("bomber", "hauler", "clamp", "beryllium"))
    cutter = dock.wreck(film, dock.SHIPS["cutter"], HERE, (YAW, -1.0, 2.0), SIZE, standing)
    dock.ribs(film, cutter, [(-1.30, 0.57, 0.0, 0.26), (-1.05, 0.58, 0.0, 0.27), (-0.80, 0.59, 0.0, 0.28), (-0.55, 0.60, 0.0, 0.28), (-0.30, 0.60, 0.0, 0.28), (0.10, 0.52, 0.03, 0.27), (0.38, 0.34, 0.02, 0.25), (0.66, 0.30, 0.02, 0.24), (0.94, 0.29, 0.01, 0.22), (1.25, 0.28, 0.02, 0.20)])
    # What is left where the engines were: a ring, struts, loose cables.
    mounts, loose = dock.Pile(), dock.Pile()
    for side in (-1, 1):
        for k in range(8):
            a = math.tau * k / 8
            mounts.bar((side * 1.30 + 0.20 * math.cos(a), 0.02 + 0.20 * math.sin(a), 0.92), (side * 1.30 + 0.27 * math.cos(a), 0.02 + 0.27 * math.sin(a), 1.18), 0.022, 0.022)
        ring = [(side * 1.30 + 0.27 * math.cos(math.tau * k / 28), 0.02 + 0.27 * math.sin(math.tau * k / 28), 1.18) for k in range(29)]
        mounts.pipe(ring, 0.022, 8)
        for k in range(5):
            x = side * (1.12 + 0.09 * k)
            loose.pipe(dock.hanging((x, 0.05, 1.0), (x + 0.05 * side, -0.42 - 0.08 * (k % 3), 1.22 + 0.05 * k), 0.10, 14), 0.010 + 0.003 * (k % 2), 6)
    for pile, mat in ((mounts, dock.steel((0.16, 0.10, 0.05), 0.7, 0.4, 0.6, 0.25)), (loose, dock.rubber())):
        film.attach(pile.build(film, mat), cutter)

    # Trestles, a ladder, tool chests, an engine that waits on the floor.
    turned = lambda x, z: (HERE[0] + SIZE * (x * math.cos(math.radians(YAW)) + z * math.sin(math.radians(YAW))),
                           HERE[2] + SIZE * (z * math.cos(math.radians(YAW)) - x * math.sin(math.radians(YAW))))
    legs = dock.Pile()
    for x, z in ((0.0, -1.35), (-1.30, 0.35), (1.30, 0.35)):
        px, pz = turned(x, z)
        dock.stand(legs, px, pz, 0.92 if x == 0 else 0.86, 1.0, YAW)
    legs.build(film, dock.steel((0.40, 0.20, 0.040), 0.5, 0.45), 0.008)
    clutter, drums = dock.Pile(), dock.Pile()
    for x, z, half, yaw in ((-5.2, -29.8, (0.55, 0.38, 0.40), 20), (-4.3, -30.6, (0.38, 0.28, 0.32), -14), (4.4, -28.4, (0.6, 0.42, 0.45), 40)):
        dock.chest(clutter, (x, 0, z), half, yaw)
    clutter.build(film, dock.steel((0.085, 0.080, 0.045), 0.5, 0.45), 0.01)
    for x, z in ((5.6, -30.2), (6.2, -30.7), (5.5, -30.9)):
        dock.barrel(drums, (x, 0, z))
    drums.build(film, dock.steel((0.20, 0.045, 0.022), 0.55, 0.5))
    bench = dock.Pile()
    for k in range(6):
        bench.bar((-2.9 + 0.05 * k, 0.28 + 0.34 * k, -28.9 - 0.16 * k), (-2.2 + 0.05 * k, 0.28 + 0.34 * k, -29.2 - 0.16 * k), 0.05, 0.03)
    for x0, z0 in ((-2.9, -28.9), (-2.2, -29.2)):
        bench.bar((x0, 0, z0 + 0.14), (x0 + 0.32, 2.2, z0 - 0.90), 0.05, 0.05)
    bench.build(film, dock.steel((0.16, 0.145, 0.11), 0.4, 0.5, 0.7))
    # Chain hoist over the empty engine bay.
    hoist = dock.Pile()
    hx, hz = turned(1.3, 1.25)
    for k in range(60):
        hoist.box((hx, 9.5 - 0.105 * k, hz), (0.030, 0.045, 0.012) if k % 2 else (0.012, 0.045, 0.030))
    hoist.pipe([(hx, 3.2, hz), (hx, 3.02, hz), (hx + 0.09, 2.92, hz), (hx + 0.10, 2.80, hz), (hx, 2.72, hz), (hx - 0.08, 2.80, hz)], 0.026, 8)
    hoist.build(film, dock.steel((0.07, 0.065, 0.055), 0.45, 0.6, 0.8, 0.5))

    # Light on the hull: a work lamp from the left, a lamp mast behind it, the arc under the belly.
    dock.lantern(film, (-6.2, 3.9, -27.0), (-0.6, 1.8, -32.8), 420, dock.WARM, size=0.22, angle=80, beam=0.10, reach=5.0, glare=40)
    pole = dock.Pile().bar((-6.3, 0, -26.9), (-6.3, 4.0, -26.9), 0.05, 0.05, (1, 0, 0))
    for a in (0, 120, 240):
        pole.bar((-6.3, 0.9, -26.9), (-6.3 + 0.6 * math.cos(math.radians(a)), 0, -26.9 + 0.6 * math.sin(math.radians(a))), 0.035, 0.035)
    pole.build(film, dock.steel((0.055, 0.050, 0.045), 0.35, 0.6, 0.6))
    dock.panel(film, (6.5, 7.5, -40.0), (0, 2.0, -33.0), 900, dock.SODIUM, (2.0, 2.0))
    wx, wz = turned(-0.62, 0.55)
    dock.welding(film, (wx, 1.95, wz), (0, 172), watts=420, towards=(-0.5, 0.3, 0.9), seed=1, rate=5.0)
    dock.welding(film, (12.2, 2.6, -44.0), (0, FRAMES - 1), watts=900, towards=(-0.6, 0.2, 0.7), seed=5, rate=1.5)
    dock.motes(film, (-5.5, 1.8, -26.5), (2.4, 1.0, 1.6), 100, FRAMES, size=(0.0014, 0.0040))

    eye = film.camera(sight, lens=29)
    dock.pull(film, eye, {0: 10.5, 191: 10.8}, {0: 2.0, 191: 2.0})
