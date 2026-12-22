"""Rebuild the nine sector portraits with py tools/render-chart.py (numpy, scipy, Pillow).

Orthographic views of the motifs in SkyBackdrop.fs. Each side spans four radii,
so a planet fills exactly the middle half, leaving room for its rings and moons.
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates


OUT = Path(__file__).resolve().parents[1] / "public" / "assets" / "chart"
SIZE = 320
SAMPLES = 2 * SIZE
axis = (np.arange(SAMPLES, dtype=np.float32) + .5) * 4 / SAMPLES - 2
x, y = np.meshgrid(axis, axis)
r = np.hypot(x, y)
z = np.sqrt(np.maximum(0, 1 - r*r))
sun = np.array([-.745, -.55, .377], dtype=np.float32)
light = x*sun[0] + y*sun[1] + z*sun[2]
noise_field = np.random.default_rng(2601).standard_normal((64, 64, 64), dtype=np.float32)


def sat(f):
    return np.clip(f, 0, 1)


def ramp(a, b, t):
    u = sat((t-a)/(b-a))
    return u*u*(3-2*u)


def tone(rgb, f):
    return np.asarray(rgb, np.float32)*np.asarray(f)[..., None]


def mix(a, b, f):
    return tone(a, 1-f) + tone(b, f)


def noise(freq, seed, count=5, u=x, v=y, w=z):
    """Fractal noise sampled on the sphere, with a reproducible domain offset."""
    data = np.stack(np.broadcast_arrays(u, v, w))*freq
    data += np.random.default_rng(seed).uniform(0, 64, (3, 1, 1))
    total = 0
    for i in range(count):
        total += map_coordinates(noise_field, data, order=1, mode="grid-wrap") * .54**i
        data *= 2.03
    return total


def bloom(f, radius):
    return gaussian_filter(f, SAMPLES/4*radius)


class Plate:
    """Premultiplied layers, including additive light on the dark chart background."""

    def __init__(self):
        self.rgb = np.zeros((*x.shape, 3), np.float32)
        self.alpha = np.zeros(x.shape, np.float32)

    def over(self, color, a):
        self.rgb = mix(self.rgb, color, a)
        self.alpha += a*(1-self.alpha)

    def save(self, name):
        opacity = np.maximum(self.alpha, sat(self.rgb.max(axis=2)))
        rgb = self.rgb / np.maximum(opacity[..., None], .0001)
        opacity *= ramp(2, 1.83, np.maximum(abs(x), abs(y)))
        rgba = np.dstack((rgb, opacity))
        image = Image.fromarray(np.rint(sat(rgba)*255).astype("uint8"))
        image.resize((SIZE, SIZE), Image.Resampling.LANCZOS).save(
            OUT / f"{name}.webp", quality=96, method=6)


def planet(pic, surface, air, *, rough=1, emit=0, mask=r <= 1):
    edge = sat(1-z)
    daylight = sat(light)
    glow = .18 + .86*ramp(-.4, .8, light)
    haze = np.exp(-abs(r-1)*11)
    pic.rgb += tone(air, glow*(.35*haze + .09*np.exp(-abs(r-1)*4)))
    shading = tone((.037, .047, .094), 1-.85*daylight)
    shading += tone(mix((.73, .54, .58), (1.2, 1.14, 1.07), ramp(0, .6, daylight)),
                    daylight**.68 * rough)
    body = surface*shading + emit + tone(air, .07*edge + .17*sat(light+.2)**2)
    body += tone(air, glow*(1.55*edge**2.5 + .16*haze))
    pic.over(body, mask)


def moon(pic, cx, cy, radius):
    u, v = (x-cx)/radius, (y-cy)/radius
    w = np.sqrt(sat(1-u*u-v*v))
    day = sat(u*sun[0] + v*sun[1] + w*sun[2])
    rock = noise(6, 120, 3, u, v, w)
    pic.over(tone((.85, .91, 1), (.05+day)*(.79 + .33*rock) + (1-w)**4*.26), w > 0)


def giant(pic, ice):
    # Project an inclined equatorial plane. The front arc crosses the visible disc.
    tilt, slope = (.22, .45) if ice else (.345, -.38)
    u = x*np.cos(slope) + y*np.sin(slope)
    v = y*np.cos(slope) - x*np.sin(slope)
    t = np.sqrt(1-tilt**2)
    lat = tilt*z - t*v
    eddy = noise(5, 270)
    band = lat + .015*eddy + .007*noise(17, 114, 3)
    stripes = (.49 + .19*np.sin(23*band) + .09*np.sin(57*band)
               + .065*np.cos(99*band) + .06*noise(5, 80, 5, band*3, 0, 0))
    if ice:
        gas = mix((.015, .18, .45), (.76, 1.1, 1.22), sat(stripes))
        gas = mix(gas, (.035, .21, .53), .86*ramp(.68, .99, abs(band)))
        air = (.16, .79, 1)
        ring = (.6, .9, 1)
    else:
        gas = mix((.47, .12, .035), (1.36, 1.08, .68), sat(stripes))
        gas = mix(gas, (.72, .36, .12), .56*ramp(.68, 1.02, abs(band)))
        air = (1, .61, .22)
        ring = (1, .78, .51)

    def lanes(d):
        if ice:
            return (ramp(1.38, 1.56, d)*ramp(1.74, 1.69, d)
                    + .79*ramp(.026, .004, abs(d-1.83)))
        return (ramp(1.16, 1.36, d)*ramp(1.64, 1.6, d)
                + .79*ramp(1.68, 1.7, d)*ramp(1.98, 1.87, d)
                + .48*ramp(.024, .012, abs(d-2.02)))

    # The rings cast a shadow on the gas, and the planet casts one on the rings.
    reach = -lat / (tilt*sun[2] - t*(sun[1]*np.cos(slope) - sun[0]*np.sin(slope)))
    d = np.sqrt(np.maximum(0, 1+2*reach*light+reach**2))
    planet(pic, gas, air, rough=1-.6*lanes(d)*(reach > 0))
    radius = np.hypot(u, v/tilt)
    front = t*v/tilt
    proj = sun[0]*x + sun[1]*y + sun[2]*front
    shade = .24+.76*ramp(.72, 1.11, radius**2 - np.minimum(0, proj)**2)
    dust = .85 + .15*np.sin(52*radius) + .11*np.sin(132*radius)
    opacity = sat(lanes(radius)*dust)*(front >= z)
    opacity += sat(lanes(radius)*dust)*((r > 1) & (front < 0))
    pic.over(tone(ring, shade*(1.14-.14*u)*dust), opacity)
    pic.rgb += tone(ring, .24*bloom(opacity*shade, .04))
    if not ice:
        moon(pic, -.99, -.79, .135)


def relief(height):
    dy, dx = np.gradient(height)
    return np.clip(1 + (.79*dx+.62*dy)*SAMPLES/640, .36, 1.76)


def ocean(pic):
    land = noise(3.1, 35, 7)
    terrain = noise(12, 72)
    shelf = mix((.004, .06, .23), (.045, .83, .67), ramp(-1, .27, land))
    surface = mix(shelf, mix((.02, .38, .14), (.89, .93, .54), sat(.41+.27*terrain)),
                  ramp(.23, .31, land))
    storm = np.exp(-((x+.38)**2+(y+.2)**2)*7)*3.7
    u = (x+.38)*np.cos(storm) + (y+.2)*np.sin(storm)
    v = (y+.2)*np.cos(storm) - (x+.38)*np.sin(storm)
    weather = noise(6, 2601, 6, u, v*2.7+.35*np.sin(3*u), z)
    cloud = .9*ramp(.18, 1.21, weather)
    surface = mix(surface, (.88, 1, .99), cloud)
    glint = sat(2*light*z-sun[2])**24*(land < .26)*(1-cloud)
    planet(pic, surface, (.04, .94, 1), rough=relief(terrain), emit=tone((.55, .88, 1), glint))
    moon(pic, .97, -.8, .203)


def glacier(pic):
    snow = noise(6, 71)
    ridge = abs(noise(3.2, 90, 6, x+.08*snow, y))
    crust = sat(.65+.2*snow+.18*np.sin(18*y+1.6*snow))
    ice = mix((.06, .31, .75), (1.06, 1.15, 1.36), crust)
    ice = mix((.006, .081, .23), ice, ramp(.022, .14, ridge))
    crack = np.exp(-ridge*18)
    emit = tone((.05, .51, 1), crack*.79*sat(.45+noise(4, 516)))
    planet(pic, ice, (.39, .66, 1), rough=relief(snow - 2*crack), emit=emit)
    moon(pic, -1.14, .44, .15)


def lava(pic):
    rock = noise(14, 29)
    crust = mix((.065, .012, .04), (.62, .2, .095), sat(.41+.28*rock))
    fracture = abs(noise(3, 287, 6, x+.035*rock, y))
    heat = sat(.53+.37*noise(3, 583))
    hot = np.exp(-fracture*13)*(.56+1.4*heat)
    glow = tone((1.45, .34, .028), hot) + tone((1, .65, .25), hot**3)
    glow += tone((1.25, .079, .02), np.exp(-3.3*fracture)*(.56+heat))
    planet(pic, crust, (1, .13, .02), rough=relief(rock), emit=glow)
    pic.rgb += tone((1, .16, .012), 1.14*bloom(hot*(r <= 1), .07))


def pulsar(pic):
    u, v = .89*x + .456*y, .89*y - .456*x
    axis = abs(v)
    turbulent = noise(10, 87, 4)
    # A spiral density wave in the thin accretion disc.
    d = np.hypot(u, v*4.6)
    angle = np.arctan2(v*4.6, u)
    streaks = (1 + .21*np.sin(29*d-2*angle+turbulent)
               + .23*np.sin(78*d-4*angle+2*turbulent))
    disc = np.exp(-((d-.99)/.56)**2)*streaks
    pic.rgb += tone((.47, .12, 1), 1.25*disc + np.exp(-d*1.1))
    pic.rgb += tone((1, .29, .72), disc**2*.65)
    pic.rgb += tone((.59, .25, 1), 1.14*np.exp(-1.85*r))
    beam = np.exp(-(u/(.04+.069*axis))**2)
    jet = beam*ramp(2.07, .35, axis)*(1+.29*turbulent)
    pic.rgb += tone((.17, .79, 1.74), jet*2.7 + .84*bloom(jet, .119))
    pic.rgb += tone((.49, .85, 1), 3*np.exp(-14*abs(u)-.95*axis))
    pic.rgb += tone((1.28, 1.34, 1.9), 2.7*np.exp(-(r/.286)**2))
    pic.rgb *= ramp(1.99, 1.32, r)[..., None]


def eclipse(pic):
    u, v = x+.15, y+.113
    distance = np.hypot(u, v)
    stream = noise(8, 41, 5, u/distance, v/distance, distance)
    fringe = noise(21, 51, 3, x, y, 0)
    corona = np.exp(-np.maximum(0, distance-.9)*(4.7+1.26*stream))
    pic.rgb += tone((1.7, .38, .06), corona*(1+.18*fringe))
    pic.rgb += tone((3, 1.96, .87), ramp(1, .83, distance))
    rim = np.exp(-abs(1-r)*23)*(.8+.24*stream)
    pic.over(tone((.032, .021, .071), 1+.17*fringe) + tone((.74, .19, .035), rim), r <= 1)
    pic.rgb += tone((1, .61, .15), rim**2)
    # Bright point at the exposed limb of the star.
    dx, dy = x+.87, y+.59
    pic.rgb += tone((1.21, .53, .16), 1.9*np.exp(-np.hypot(dx, dy)*4.7))
    pic.rgb += tone((1.3, .92, .4), np.exp(-abs(dy)*54-abs(dx)*2.1)*1.8)
    pic.rgb *= ramp(1.99, 1.4, r)[..., None]


def debris(pic):
    rng = np.random.default_rng(42)
    for angle, radius, size in zip(rng.uniform(0, 2*np.pi, 460),
                                   rng.uniform(1.34, 1.87, 460),
                                   rng.power(.42, 460)**3*.105+.008):
        u, v = np.cos(angle)*radius, np.sin(angle)*radius*.49
        dx, dy = .91*u+.415*v, .91*v-.415*u
        if v < 0 and np.hypot(dx, dy) < 1:
            continue
        # Local patches keep the handful of large fragments as cheap as the grit.
        l, h = np.searchsorted(axis, [dx-size, dx+size])
        a, b = np.searchsorted(axis, [dy-size, dy+size])
        patch = np.s_[a:b, l:h]
        px, py = (x[patch]-dx)/size, (y[patch]-dy)/size
        phi = np.arctan2(py, px)
        edge = .75+.13*np.sin(3*phi+angle)+.1*np.cos(5*phi+radius)
        shape = np.hypot(px, py) <= edge
        brightness = sat(.4-.56*px-.59*py+rng.normal(0, .13, shape.shape))
        hue = (1.2, .45, .095) if rng.random() < .18 else (.96, .83, .67)
        pic.rgb[patch][shape] = tone(hue, .12+brightness)[shape]
        pic.alpha[patch][shape] = 1


def broken(pic):
    terrain = noise(11, 258)
    rock = mix((.13, .14, .21), (.85, .72, .62), sat(.53+.33*terrain))
    # A crooked fault splits the uplifted crust, with a large bite at the limb.
    scar = abs(.83*x - .56*y + .11*noise(4, 121) + .075)
    width = (.072 + .16*(y-.13)**2)
    fissure = np.exp(-scar/width)
    ash = sat(.77+.3*terrain)
    vein = np.exp(-18*abs(noise(3.2, 88)))*np.exp(-2*scar)
    heat = ash*(fissure+.69*vein)
    glow = tone((2.15, .55, .086), heat) + tone((1, 1.06, .36), 1.61*heat**3)
    shape = r < 1.006-.22*fissure+.037*terrain
    planet(pic, rock, (.34, .25, .22), rough=relief(terrain), emit=glow, mask=shape)
    pic.rgb += tone((1.28, .23, .017), 1.34*bloom(heat*shape, .092))
    debris(pic)


def veil(pic):
    # Dust lanes across the glowing curtain and a red dwarf behind it.
    warp = noise(2, 863, 6, x, y, 0)
    u, v = .75*x+.66*y, .75*y-.66*x
    sheet = np.exp(-(.54*u)**2 - (v+.19*warp)**2)
    folds = noise(2.7, 31, 7, u+.08*warp, v*2+.45*warp, 0)
    dust = noise(2, 169, 6, u, v*2, warp*.21)
    density = sheet*(.49+.41*folds+.34*warp)**2
    glint = bloom(density, .125)
    color = mix((.16, 1, .9), (.75, .24, 1), ramp(-1.35, 1.36, u+.81*warp))
    pic.rgb += tone(color, (.57*density+.78*glint)*(.18+.82*ramp(.57, -.52, dust)))
    pic.rgb += tone((.44, .12, .85), .28*sheet)
    pic.rgb *= ramp(1.99, 1.11, r)[..., None]
    pic.rgb += tone((1.89, .14, .11), np.exp(-r*3.1))
    pic.rgb += tone((1.81, .94, .46), 1.6*np.exp(-(r/.19)**2))
    pic.rgb += tone((1, .37, .16), np.exp(-abs(y)*59-abs(x)*2.56))


def nordermuend(pic):
    """Shrouded slate-petrol storm ocean world with twin platinum-gold mooring rings."""
    tilt, slope = .24, -.28
    u = x*np.cos(slope) + y*np.sin(slope)
    v = y*np.cos(slope) - x*np.sin(slope)
    t = np.sqrt(1 - tilt**2)
    lat = tilt*z - t*v
    warp = noise(3.4, 901, 6)
    cloud = noise(7.8, 902, 5, x + .14*warp, y, z + .10*warp)
    band = .5 + .5*np.sin(18*lat + 3.2*warp)
    storm = ramp(.12, .72, cloud + .3*band)
    sea = mix((.04, .11, .16), (.11, .23, .27), ramp(-.2, .5, warp))
    surface = mix(sea, mix((.36, .42, .46), (.80, .82, .85), sat(.45 + .5*cloud)), .86*storm)
    night = ramp(.22, -.22, light)
    grid = ramp(.45, .82, noise(18, 903, 3))*(1 - .6*storm)
    emit = tone((1.0, .74, .38), grid*night*.65)
    reach = -lat / (tilt*sun[2] - t*(sun[1]*np.cos(slope) - sun[0]*np.sin(slope)))
    d = np.sqrt(np.maximum(0, 1 + 2*reach*light + reach**2))
    ring_band = (ramp(1.18, 1.24, d)*ramp(1.42, 1.37, d) + ramp(1.48, 1.54, d)*ramp(1.74, 1.68, d))
    planet(pic, surface, (.46, .62, .72), rough=1 - .5*ring_band*(reach > 0), emit=emit)
    radius = np.hypot(u, v/tilt)
    front = t*v/tilt
    proj = sun[0]*x + sun[1]*y + sun[2]*front
    shade = .28 + .72*ramp(.74, 1.12, radius**2 - np.minimum(0, proj)**2)
    inner = ramp(1.18, 1.24, radius)*ramp(1.42, 1.37, radius)
    outer = ramp(1.48, 1.54, radius)*ramp(1.74, 1.68, radius)
    opacity = sat(inner*.62 + outer*.82)*((front >= z) | ((r > 1) & (front < 0)))
    ring_col = mix((.60, .58, .54), (.94, .76, .42), sat(outer*.75 + .25*inner))
    pic.over(tone(ring_col, shade), opacity)
    pic.rgb += tone((.94, .78, .48), .18*bloom(opacity*shade, .035))


def muensterwall(pic):
    """Calm olive-ochre moorland and limestone continental world with drifting rain fronts."""
    warp = noise(3.2, 951, 5)
    land = noise(4.8, 952, 5, x + .12*warp, y, z + .10*warp)
    fine = noise(14.0, 953, 4)
    river = np.exp(-36*np.abs(noise(5.4, 954, 4, x + .18*warp, y, z)))
    moor = (.17, .23, .15)
    heath = (.34, .36, .21)
    lime = (.62, .57, .42)
    terrain = mix(moor, heath, ramp(-.35, .35, land))
    terrain = mix(terrain, lime, ramp(.28, .72, land + .18*fine))
    surface = mix(terrain, (.11, .22, .22), .65*ramp(.42, .92, river))
    clouds = ramp(.18, .68, noise(7.4, 955, 5, x + .22*warp, y + .06*warp, z))
    surface = mix(surface, (.78, .80, .75), .62*clouds)
    night = ramp(.20, -.20, light)
    towns = ramp(.48, .84, noise(19, 956, 3))*(1 - .65*clouds)
    emit = tone((.96, .78, .44), towns*night*.48)
    planet(pic, surface, (.56, .62, .44), rough=1 - .15*clouds, emit=emit)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for sector, draw in {
        "outer-belt": lambda pic: giant(pic, False),
        "slag-refinery": lava,
        "frontier-drift": ocean,
        "kepler-yard": glacier,
        "aether-relay": pulsar,
        "morgenlicht-bastion": eclipse,
        "kaltstrom": lambda pic: giant(pic, True),
        "wracksaum": broken,
        "schleierpass": veil,
        "nordermuend": nordermuend,
        "muensterwall": muensterwall,
    }.items():
        plate = Plate()
        draw(plate)
        plate.save(sector)
