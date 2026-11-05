"""Author the bubble UI's two original, deterministic mono sound cues.

Run with Python 3 from the repository root. No recordings, libraries or downloads.
The quiet source level leaves headroom for the existing listener volume setting.
"""
from pathlib import Path
import math
import random
import struct
import wave

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/DrMole/Art/BubbleMenu/Audio"
RATE = 44100


def write(name, duration, synth):
    rng = random.Random(7105)
    samples = [synth(i / RATE, rng) for i in range(round(duration * RATE))]
    # Zero endpoints, preventing a discontinuity when the source stops.
    for i in range(min(220, len(samples))):
        samples[i] *= i / 220
        samples[-1 - i] *= i / 220
    peak = max(abs(s) for s in samples)
    gain = min(1.0, 0.48 / max(peak, 1e-9))
    data = b"".join(struct.pack("<h", round(s * gain * 32767)) for s in samples)
    with wave.open(str(OUT / name), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(data)
    print(f"{name}: {len(samples) / RATE:.3f}s, mono {RATE} Hz, peak {peak * gain:.3f}")


def pop(t, rng):
    # A tiny airy snap over a rounded downward water-drop chirp.
    phase = 2 * math.pi * (170 * t + 640 * 0.028 * (1 - math.exp(-t / 0.028)))
    tone = math.sin(phase) * math.exp(-t / 0.043)
    snap = rng.uniform(-1, 1) * math.exp(-t / 0.009)
    return 0.37 * tone + 0.12 * snap


_air = 0.0


def swoosh(t, rng):
    global _air
    noise = rng.uniform(-1, 1)
    _air = 0.88 * _air + 0.12 * noise
    envelope = math.sin(math.pi * min(t / 0.48, 1)) ** 1.7
    phase = 2 * math.pi * (420 * t - 290 * t * t)
    return envelope * (0.56 * _air + 0.065 * math.sin(phase))


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    write("BubblePop.wav", 0.20, pop)
    write("TrashSwoosh.wav", 0.48, swoosh)
