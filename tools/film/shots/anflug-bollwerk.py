"""Frames 101–167. Brenner calls out the incoming fighters from the port bow of Bollwerk."""
import anflug_kit as flight
import schleier_kit as kit

FRAMES = 67
SAMPLES = 16
SOUND = [(23, "artifacts/prolog/funk/fta_bollwerk_kontakt.mp3", 0)]


def camera(f):
    u = kit.smooth((f + 32) / 130)
    eye = kit.mix((53, 14, -360), (123, 32, -533), u)
    aim = kit.mix((199, -7, -327), (189, -4, -401), u)
    return eye, aim, -7 + 9 * u


def build(film):
    flight.sector(film)
    flight.convoy(film)
    # The picket rolls towards the threat, past the armoured ram and out over the port bow.
    for i, at in enumerate(((156, 0, -235), (151, 12, -170))):
        ship = film.model("Ships/Models/FtaMeshes.js", "beryllium")
        for f in range(-1, FRAMES + 2):
            u = kit.smooth((f - 18 - 8 * i) / 54)
            pos = kit.add(at, (-25 * u, 22 * u, -5.3 * f))
            film.place(ship, f, pos, (6 * u, 6 * u, 34 * u - 8))
        for side in (-1, 1):
            kit.plume(film, ship, (side * 1.71, 0.31, 5.68), 0.71, 10.5, (-1, FRAMES + 2),
                      lambda f: 0.95 + 0.13 * kit.flicker(f), color=(1.0, 0.62, 0.23))
    film.camera(camera, lens=37)
