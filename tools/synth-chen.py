"""Drei trockene Einzelschüsse der Chen-Chen Gun. Lokal mit py tools/synth-chen.py."""
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt


OUT = Path(__file__).resolve().parents[1] / "public" / "assets" / "sfx"
SR = 48000
T = np.arange(int(SR * 0.057)) / SR


def shot(take):
    rng = np.random.default_rng(2601 + take)

    def noise(low, high):
        sos = butter(2, (low, high), btype="bandpass", fs=SR, output="sos")
        x = sosfilt(sos, rng.standard_normal(len(T)))
        return x / x.std()

    # Druckfront, kurze Expansion und gedämpfte Reflexion im Gehäuse.
    u = T / rng.uniform(0.00055, 0.00073)
    blast = 2.8 * (1.0 - u) * np.exp(-u)
    blast += 0.84 * noise(2200, 11500) * np.exp(-T / 0.0026)
    blast += 0.77 * noise(450, 3400) * np.exp(-T / 0.0075)
    blast += 0.52 * noise(105, 520) * np.exp(-T / 0.012)
    blast += 0.55 * np.sin(2 * np.pi * T * rng.uniform(124, 151)) * np.exp(-T / 0.011)
    lag = int(SR * rng.uniform(0.0032, 0.0048))
    blast[lag:] -= 0.24 * blast[:-lag]

    # Zwei Anschläge des Verschlusses. Die Eigenfrequenzen bleiben zwischen
    # den Schüssen gleich, Zeitpunkt und Anregung wechseln leicht.
    x = np.tanh(1.35 * blast)
    for onset, strength in [(0.019, 0.31), (0.034, 0.49), (0.036, 0.19)]:
        t = T - onset - rng.uniform(-0.0008, 0.0008)
        metal = noise(1350, 9300) * np.exp(-np.maximum(t, 0) / 0.0009)
        for hz, level in [(672, 0.60), (1874, 0.42), (3136, 0.33), (5910, 0.17)]:
            metal += level * np.sin(t * (2 * np.pi * hz) + rng.uniform(-0.3, 0.3))
        x += strength * np.tanh(metal * np.exp(-np.maximum(t, 0) / 0.0038)) * (t >= 0)

    x = sosfilt(butter(2, 48, btype="highpass", fs=SR, output="sos"), x)
    x *= np.minimum(T / 0.00014, 1) * np.clip((T[-1] - T) / 0.012, 0, 1)
    # Einheitlicher Effektivwert je Variante, mindestens 1 dB Reserve.
    return x * min(0.245 / x.std(), 0.88 / np.abs(x).max())


if __name__ == "__main__":
    for i in range(3):
        wavfile.write(OUT / f"weapon_chen_{i}.wav", SR, np.rint(shot(i) * 32767).astype("<i2"))
