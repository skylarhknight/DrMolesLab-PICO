"""Author the lab's original, deterministic sound effects in a warm "village workshop" style.

Run with Python 3 (numpy) from the repository root:

    python3 tools/art/lab_sfx.py

No recordings, samples or downloads: every cue is synthesized from a small kit of wooden and
plucked voices (marimba, kalimba, glockenspiel, wood block, Karplus-Strong pluck, filtered
noise). Output is mono 16-bit PCM at 44.1 kHz in Assets/DrMole/Art/Audio/SFX, peak-normalized
to leave headroom under the lab's listener volume. Cue names match DrMole.Presentation.SoundCue.
"""
from pathlib import Path
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/DrMole/Art/Audio/SFX"
RATE = 44100
PEAK = 0.48


def note(name):
    """Equal-tempered frequency for names like 'C5', 'F#4', 'Bb3'."""
    steps = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    semis = steps[name[0]]
    rest = name[1:]
    if rest[0] == "#":
        semis += 1
        rest = rest[1:]
    elif rest[0] == "b":
        semis -= 1
        rest = rest[1:]
    midi = 12 * (int(rest) + 1) + semis
    return 440.0 * 2 ** ((midi - 69) / 12)


def t_axis(seconds):
    return np.arange(int(round(seconds * RATE))) / RATE


def attack(t, seconds=0.003):
    return np.clip(t / seconds, 0, 1)


# --- Voices -------------------------------------------------------------------------------

def marimba(freq, seconds=0.6, decay=7.0):
    t = t_axis(seconds)
    # Tuned bar: fundamental, the 4th partial (marimba bars are tuned so it sits two octaves up)
    # and a quick 10x "mallet" partial for the wooden knock.
    body = np.sin(2 * np.pi * freq * t) * np.exp(-t * decay)
    body += 0.22 * np.sin(2 * np.pi * freq * 3.99 * t) * np.exp(-t * decay * 3.2)
    body += 0.08 * np.sin(2 * np.pi * freq * 9.8 * t) * np.exp(-t * 60)
    return body * attack(t)


def kalimba(freq, seconds=0.9, decay=5.0):
    t = t_axis(seconds)
    # Metal tine: slightly inharmonic overtones, a soft thumb thump.
    tone = np.sin(2 * np.pi * freq * t) * np.exp(-t * decay)
    tone += 0.3 * np.sin(2 * np.pi * freq * 5.4 * t) * np.exp(-t * decay * 5)
    tone += 0.12 * np.sin(2 * np.pi * freq * 2.01 * t) * np.exp(-t * decay * 1.6)
    thump = np.sin(2 * np.pi * 90 * t) * np.exp(-t * 80) * 0.25
    return (tone + thump) * attack(t, 0.002)


def glock(freq, seconds=1.0, decay=4.0):
    t = t_axis(seconds)
    tone = np.sin(2 * np.pi * freq * t) * np.exp(-t * decay)
    tone += 0.25 * np.sin(2 * np.pi * freq * 2.76 * t) * np.exp(-t * decay * 2.5)
    tone += 0.1 * np.sin(2 * np.pi * freq * 5.4 * t) * np.exp(-t * decay * 4)
    return tone * attack(t, 0.0015)


def woodblock(freq=900, seconds=0.12, decay=45):
    t = t_axis(seconds)
    tone = np.sin(2 * np.pi * freq * t) + 0.5 * np.sin(2 * np.pi * freq * 1.48 * t)
    click = lowpass(noise(len(t), 3), 0.35) * np.exp(-t * 300)
    return (tone * np.exp(-t * decay) * 0.6 + click * 0.5) * attack(t, 0.001)


def pluck(freq, seconds=0.5, brightness=0.5, seed=1):
    """Karplus-Strong string: a soft nylon pluck."""
    n = int(round(seconds * RATE))
    period = max(2, int(round(RATE / freq)))
    rng = np.random.default_rng(seed)
    buf = lowpass(rng.uniform(-1, 1, period), brightness)
    out = np.zeros(n)
    for i in range(n):
        out[i] = buf[i % period]
        nxt = buf[(i + 1) % period]
        buf[i % period] = 0.996 * 0.5 * (out[i] + nxt)
    return out * attack(t_axis(seconds), 0.002)


def noise(n, seed):
    return np.random.default_rng(seed).uniform(-1, 1, n)


def lowpass(x, a):
    """One-pole lowpass; a in (0, 1], smaller is darker."""
    y = np.zeros_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += (v - acc) * a
        y[i] = acc
    return y


def bandpass(x, low_a, high_a):
    return lowpass(x, high_a) - lowpass(x, low_a)


def place(length, *parts):
    """Mix (start_seconds, signal, gain) parts into one buffer of length seconds."""
    out = np.zeros(int(round(length * RATE)))
    for start, signal, gain in parts:
        i = int(round(start * RATE))
        end = min(len(out), i + len(signal))
        out[i:end] += signal[: end - i] * gain
    return out


def glide(f0, f1, seconds, decay):
    t = t_axis(seconds)
    freq = f0 * (f1 / f0) ** (t / seconds)
    phase = 2 * np.pi * np.cumsum(freq) / RATE
    return (np.sin(phase) + 0.15 * np.sin(2 * phase)) * np.exp(-t * decay) * attack(t)


# --- Cues ---------------------------------------------------------------------------------

def join():
    # Two rising marimba notes: a friendly "click-together".
    return place(0.42, (0, marimba(note("G5"), 0.4, 9), 0.8), (0.07, marimba(note("D6"), 0.35, 9), 0.7))


def break_():
    # Wooden tok, then a short falling pluck.
    return place(0.4, (0, woodblock(760, 0.12), 0.8), (0.03, pluck(note("A4"), 0.35, 0.6, 4), 0.55),
                 (0.03, glide(700, 380, 0.2, 18), 0.25))


def reject():
    # Two soft low knocks, a gentle "nuh-uh", never harsh.
    return place(0.34, (0, woodblock(330, 0.14, 30), 0.8), (0.14, woodblock(280, 0.16, 26), 0.75))


def sample():
    # Rising kalimba sparkle.
    notes = ["E5", "G#5", "B5", "E6"]
    return place(0.9, *[(i * 0.055, kalimba(note(n), 0.7, 6), 0.55) for i, n in enumerate(notes)])


def react():
    # Airy whoosh that blooms into a soft bell chord.
    t = t_axis(0.35)
    whoosh = bandpass(noise(len(t), 11), 0.02, 0.25) * np.sin(np.pi * t / 0.35) ** 1.5 * 1.6
    chord = [(0.24, glock(note(n), 0.8, 3.2), 0.38) for n in ("C6", "E6", "G6")]
    return place(1.1, (0, whoosh, 0.8), *chord)


def save():
    # Glockenspiel "ding-dong".
    return place(1.0, (0, glock(note("E6"), 0.9, 4), 0.7), (0.16, glock(note("C6"), 0.85, 3.6), 0.7))


def press():
    # Tiny hollow wood tick.
    return place(0.07, (0, woodblock(1500, 0.07, 80), 0.7))


def celebrate():
    # Four-note marimba fanfare with a shaker swish and a final kalimba twinkle.
    notes = [("C5", 0), ("E5", 0.09), ("G5", 0.18), ("C6", 0.3)]
    parts = [(start, marimba(note(n), 0.6, 6), 0.6) for n, start in notes]
    parts.append((0.3, marimba(note("G5"), 0.6, 5), 0.35))
    t = t_axis(0.5)
    shaker = bandpass(noise(len(t), 21), 0.3, 0.9) * (np.sin(np.pi * t / 0.5) ** 2) * 0.35
    parts.append((0.05, shaker, 1.0))
    parts.append((0.42, kalimba(note("G6"), 0.6, 6), 0.3))
    return place(1.1, *parts)


def pickup():
    # Soft upward "boop".
    return place(0.2, (0, glide(note("C5"), note("G5"), 0.18, 14), 0.6), (0, woodblock(1100, 0.04, 90), 0.25))


def putdown():
    # Soft downward wooden set-down.
    return place(0.22, (0, glide(note("G4"), note("C4"), 0.2, 16), 0.55), (0.01, woodblock(520, 0.1, 50), 0.5))


def rustle(seconds, seed, low=0.05, high=0.6):
    t = t_axis(seconds)
    grain = bandpass(noise(len(t), seed), low, high)
    flutter = 0.6 + 0.4 * np.abs(np.sin(2 * np.pi * 23 * t))
    return grain * flutter * np.sin(np.pi * t / seconds) ** 1.2


def menu_open():
    # Paper unfolding plus two light rising kalimba notes.
    return place(0.5, (0, rustle(0.22, 31), 0.5), (0.05, kalimba(note("A5"), 0.45, 8), 0.45),
                 (0.11, kalimba(note("E6"), 0.4, 8), 0.4))


def menu_close():
    return place(0.45, (0, rustle(0.18, 33), 0.45), (0.03, kalimba(note("E6"), 0.4, 9), 0.4),
                 (0.09, kalimba(note("A5"), 0.35, 9), 0.4))


def page_turn():
    # A quick paper flick.
    t = t_axis(0.16)
    flick = bandpass(noise(len(t), 41), 0.08, 0.8) * np.exp(-((t - 0.05) / 0.035) ** 2)
    return place(0.16, (0, flick, 0.9))


def hover():
    # A barely-there wooden tick.
    return place(0.05, (0, woodblock(2100, 0.05, 110), 0.35))


def step():
    # Tutorial step done: little two-note kalimba "you did it".
    return place(0.7, (0, kalimba(note("D6"), 0.6, 7), 0.5), (0.1, kalimba(note("A6"), 0.55, 7), 0.4))


def undo():
    # A backwards-sounding swirl: falling pluck pair.
    return place(0.4, (0, pluck(note("E5"), 0.3, 0.5, 7), 0.5), (0.08, pluck(note("B4"), 0.3, 0.5, 8), 0.5))


def critter():
    # A small two-chirp critter call (whistled glides, no recorded animals).
    def chirp(f0, f1, seconds):
        t = t_axis(seconds)
        freq = f0 + (f1 - f0) * np.sin(np.pi * t / seconds)
        phase = 2 * np.pi * np.cumsum(freq) / RATE
        return np.sin(phase) * np.sin(np.pi * t / seconds) ** 2
    return place(0.42, (0, chirp(2600, 3400, 0.09), 0.35), (0.14, chirp(2800, 3800, 0.11), 0.35),
                 (0.3, chirp(3000, 3300, 0.07), 0.2))


def loop_crossfade(x, fade):
    """Fold the last `fade` samples onto the start, returning a seamless loop."""
    head = x[:fade]
    tail = x[-fade:]
    ramp = np.linspace(0, 1, fade)
    out = x[:-fade].copy()
    out[:fade] = tail * np.sqrt(1 - ramp) + head * np.sqrt(ramp)
    return out


def room_tone():
    # Warm 8 s room bed: dark air plus a soft wooden-room resonance; loops seamlessly.
    seconds, fade = 8.0, int(0.5 * RATE)
    n = int(seconds * RATE) + fade
    t = np.arange(n) / RATE
    air = lowpass(noise(n, 51), 0.012) * 3.0
    hum = 0.05 * np.sin(2 * np.pi * 110 * t) + 0.03 * np.sin(2 * np.pi * 165 * t)
    swell = 0.8 + 0.2 * np.sin(2 * np.pi * t / seconds)
    return loop_crossfade((air + hum) * swell, fade)


def vr_room_tone():
    # 16 s: the room bed with distant soft birdsong through an open window (VR lab only).
    seconds, fade = 16.0, int(0.5 * RATE)
    n = int(seconds * RATE) + fade
    t = np.arange(n) / RATE
    air = lowpass(noise(n, 61), 0.015) * 3.0
    leaves = bandpass(noise(n, 62), 0.05, 0.3) * (0.5 + 0.5 * np.sin(2 * np.pi * t / 5.3)) * 0.25
    bed = air + leaves + 0.03 * np.sin(2 * np.pi * 110 * t)
    rng = np.random.default_rng(63)
    for start in np.sort(rng.uniform(0.5, seconds - 1, 9)):
        f = rng.uniform(2200, 3600)
        calls = rng.integers(2, 5)
        for k in range(calls):
            s = int((start + k * rng.uniform(0.09, 0.16)) * RATE)
            length = int(rng.uniform(0.05, 0.1) * RATE)
            tt = np.arange(length) / RATE
            freq = f * (1 + 0.15 * np.sin(np.pi * tt / tt[-1]))
            chirp = np.sin(2 * np.pi * np.cumsum(freq) / RATE) * np.sin(np.pi * tt / tt[-1]) ** 2
            bed[s:s + length] += chirp[: len(bed[s:s + length])] * 0.06
    return loop_crossfade(bed, fade)


CUES = {
    "Join": join, "Break": break_, "Reject": reject, "Sample": sample, "React": react, "Save": save,
    "Press": press, "Celebrate": celebrate, "Pickup": pickup, "PutDown": putdown, "MenuOpen": menu_open,
    "MenuClose": menu_close, "PageTurn": page_turn, "Hover": hover, "Step": step, "Undo": undo,
    "Critter": critter,
}
LOOPS = {"RoomTone": room_tone, "VRRoomTone": vr_room_tone}


def write(name, samples, fade_edges=True, peak=PEAK):
    samples = np.asarray(samples, dtype=np.float64)
    if fade_edges:
        # Zero endpoints so a source stopping mid-cue never clicks.
        edge = min(110, len(samples) // 4)
        ramp = np.linspace(0, 1, edge)
        samples[:edge] *= ramp
        samples[-edge:] *= ramp[::-1]
    gain = peak / max(np.max(np.abs(samples)), 1e-9)
    pcm = np.round(np.clip(samples * gain, -1, 1) * 32767).astype("<i2")
    with wave.open(str(OUT / (name + ".wav")), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())
    print(f"{name}.wav: {len(pcm) / RATE:.3f}s, peak {peak:.2f}")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for name, make in CUES.items():
        write(name, make())
    # Loops are quieter at the source and keep their edges (they are seamless by construction).
    for name, make in LOOPS.items():
        write(name, make(), fade_edges=False, peak=0.3)
