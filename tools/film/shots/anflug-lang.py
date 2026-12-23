"""Opening reel with both FTA calls. The game waits in real time before COMMAND.

The preview includes a fixed 50-frame pause. The player can cut to COMMAND early.
"""
from film import load_shot

order = load_shot("anflug")
MAYDAY = load_shot("anflug-kranich").FRAMES
HOLD, WAIT = 298 + MAYDAY, 50
COMMAND = HOLD + WAIT
FRAMES = COMMAND + order.FRAMES
PARTS = ("anflug-ferne", "anflug-bollwerk", "anflug-hinterhalt", "anflug-kranich", "anflug-wache") + order.PARTS
LOOK = order.LOOK
# Leave room for the review mix under 15 MB over the full 23.875 seconds.
MAXRATE = "4300k"
SOUND = [
    (0, "public/assets/sfx/nebula_drone.ogg", -3),
    (0, "public/assets/sfx/prolog_sfx_flyby.mp3", -12),
    (16, "public/assets/sfx/prolog_shadow_two.mp3", 0),
    (124, "public/assets/sfx/prolog_fta_bollwerk_kontakt.mp3", 0),
    (143, "public/assets/sfx/prolog_sfx_flyby.mp3", -13),
    (166, "public/assets/sfx/prolog_sfx_flyby.mp3", -2),
    (174, "public/assets/sfx/laser_enemy.mp3", -3),
    (182, "public/assets/sfx/laser_heavy_1.ogg", -10),
    (201, "public/assets/sfx/laser_enemy.mp3", -6),
    (197, "public/assets/sfx/prolog_fta_kranich_mayday.mp3", 0),
    (234, "public/assets/sfx/laser_enemy.mp3", -10),
    (260, "public/assets/sfx/lowFrequency_explosion_000.ogg", -14),
    (286, "public/assets/sfx/explosionCrunch_001.ogg", -16),
    (299, "public/assets/sfx/prolog_shadow_three.mp3", 0),
    (261 + MAYDAY, "public/assets/sfx/lowFrequency_explosion_000.ogg", -10),
    (285 + MAYDAY, "public/assets/sfx/explosionCrunch_001.ogg", -13),
    (304 + MAYDAY, "public/assets/sfx/lowFrequency_explosion_000.ogg", -18),
] + [(COMMAND + frame, path, gain) for frame, path, gain in order.SOUND]
