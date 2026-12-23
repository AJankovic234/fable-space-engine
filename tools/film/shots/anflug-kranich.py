"""Kranich under fire. The first burst grazes the tug, the second crosses the lens."""
import anflug_kit as flight
import schleier_kit as kit

FRAMES = 72
SAMPLES = 20
SOUND = [(6, "public/assets/sfx/lowFrequency_explosion_000.ogg", -8),
         (32, "public/assets/sfx/explosionCrunch_001.ogg", -13)]


def camera(f):
    u = kit.smooth((f + 36) / 144)
    eye = kit.mix((404, 58, 81), (392, 55, -129), u)
    aim = kit.mix((307, 30, -43), (298, 26, -76), u)
    return kit.add(eye, kit.shake(f, ((6, 0.76), (32, 1.15)))), aim, 8 - 13 * u


def build(film):
    flight.sector(film)
    flight.convoy(film)
    # The tank breach belongs to the later battle. These hits only light the hull.
    for hit, at in ((6, (317, 31, -83)), (32, (311, 35, -40))):
        for dx in (0, 5):
            kit.bolt(film, (-50 + dx, 320, -1680), kit.add(at, (dx, 0, 0)), hit - 65, 65,
                     color=(1, 0.065, 0.05), length=54, radius=0.56, power=40)
        kit.blast(film, at, 6.5, hit, life=18, watts=680)
        kit.sparks(film, 90, (hit, hit + 3), at, (30, 18, 45), (34, 30, 47),
                   power=46, life=(11, 26), radius=(0.045, 0.13))
    for n in range(5):
        kit.bolt(film, (115 + n * 79, 205, -1200), (180 + n * 60, 16, 230),
                 -24 + n * 12, 57, color=(1, 0.08, 0.045), length=44, radius=0.49, power=38)
    for first in (26, 34, 44, 58, 64):
        kit.bolt(film, (213, 7, -348), (-245, 220, -1620), first, 52,
                 color=(1, 0.58, 0.21), length=52, radius=0.6, power=23)
    film.camera(camera, lens=29)
