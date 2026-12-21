"""Procedural dust and star field for the flight chart. Same dependencies as render-chart.py."""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates, gaussian_filter

rng = np.random.default_rng(2601)
h, w = 1440, 2048
y, x = np.mgrid[:h, :w].astype("f") / h


def cloud(size, u, v, layers=6, persistence=.59):
    value = np.zeros_like(u)
    for i in range(layers):
        n = max(6, int(2.0 / size))
        grid = rng.standard_normal((n, n), dtype="f")
        value += persistence**i * map_coordinates(grid, (v / size, u / size), mode="grid-wrap")
        size *= .5
    return value


# A broken, spiralling band, with cold emission and warm dust on opposite faces.
u = x + .071 * cloud(.24, x, y)
v = y + .09 * cloud(.32, x, y)
dust = cloud(.26, u, v, 9, .74)
gas = cloud(.17, u, v, 8, .68)
band = v - .86 + .53 * u + .10 * np.sin(6 * u)
warm = np.exp(-((x - .4)**2 + (y - .65)**2) * 7)
density = np.exp(-band**2 * 13 + .32 * gas - np.maximum(0, dust) * 1.15)
filaments = np.exp(-np.abs(band - .052 * dust) * 16 + gas*.32) * np.maximum(.25 - dust, 0)
light = np.clip(density*.63 + filaments*.28, 0, 3.2)
rgb = np.array([3, 8, 18], dtype="f") + light[..., None] * (
    [12, 31, 51] + warm[..., None] * [35, -6, -34])
rgb += np.exp(-((x-1.11)**2+(y-.61)**2)*7)[..., None] * [10, 4, 17]

# Star magnitudes fall off steeply. Most stars contribute only a subpixel spark.
stars = np.zeros_like(x)
for count, sigma, intensity in [(72000, .45, 80), (9000, .64, 340), (1450, .78, 890), (180, 1.2, 2400)]:
    points = np.zeros_like(x)
    ys, xs = rng.integers(0, h, count), rng.integers(0, w, count)
    points[ys, xs] = intensity*rng.uniform(.12, 1, count)*(.6 + density[ys, xs] * .53)
    stars += gaussian_filter(points, sigma)
    if count < 2000:
        rgb += gaussian_filter(points, sigma*4)[..., None] * [.8, 1.65, 2.45]
        if count < 200:
            for kernel in [(.42, 4.8), (6.2, .4)]:
                stars += .37*gaussian_filter(points, kernel)
rgb += stars[..., None] * [.80, .91, 1.]
out = Path(__file__).resolve().parents[1] / "public/assets/chart/sky.webp"
out.parent.mkdir(parents=True, exist_ok=True)
Image.fromarray(np.clip(rgb, 0, 255).astype("uint8")).save(out, quality=91)
