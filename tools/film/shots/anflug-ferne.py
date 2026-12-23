"""Approach from 1.94 km astern. The only hint of the flight is starlight bending in the dust."""
import anflug_kit as flight
import schleier_kit as kit

FRAMES = 101
SAMPLES = 16
SOUND = [(16, "public/assets/sfx/prolog_shadow_two.mp3", 0)]


def remaining(f):
    u = min(1.0, f / (4.2 * 24))
    return 1 - 1.5 * u + 0.5 * u**3


def lead(f):
    return (0, 78, 360 + 1320 * remaining(f))


def camera(f):
    u = kit.smooth((f + 9) / 116)
    eye = kit.add(lead(f), kit.mix((-14, 6, 43), (5, 20, 87), u))
    aim = kit.add(lead(f), kit.mix((-11, 0, 2), (0, 4, -10), u))
    return eye, aim, -6.0 + u * 7.5


def build(film):
    flight.sector(film)
    flight.convoy(film)
    for slot in (0, -1, 1):
        ship = flight.shadow(film, slot)
        for f in range(-1, FRAMES + 2):
            film.place(ship, f, kit.add(lead(f), flight.station(slot)))
        film.show(ship, 0, 94)

    # Pass a few outcrops on the way in. No obstruction between the flight and the convoy.
    for at, size in (((-74, 91, 1590), 43), ((85, 65, 1530), 48), ((-91, 32, 1320), 51),
                     ((-136, 88, 1230), 28), ((147, 32, 978), 67), ((53, 134, 815), 16),
                     ((-125, 35, 632), 37), ((-210, 105, 584), 56), ((232, 48, 532), 74)):
        kit.rock(film, at, size, spin=2)
    for i in range(510):
        x = film.random.uniform(-90, 90)
        y = film.random.choice((-1, 1)) * film.random.uniform(4.0, 46)
        z = film.random.uniform(360, 1730)
        mote = film.ball(film.random.uniform(0.018, 0.08), (0.62, 0.81, 1), 1.3)
        film.place(mote, 0, (x, 78 + y, z))
        for f, length in ((0, 48), (44, 37), (78, 18), (100, 1)):
            film.place(mote, f, size=(1, 1, length))
    film.camera(camera, lens=29)
