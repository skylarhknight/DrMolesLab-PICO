"""Turn the raw AI-generated music renders into seamless, level-matched game loops.

Run with Python 3 (numpy) and ffmpeg from the repository root:

    python3 tools/art/music_loop.py

Reads ArtSource/Audio/Music/manifest.json, and for every track with a "selected" render:
1. decodes the raw MP3 (44.1 kHz stereo),
2. drops the trailing fade-out (generated tracks tend to end with one),
3. estimates the beat from an onset envelope and snaps the loop to whole 4-beat bars,
4. crossfades the audio just past the loop end into the loop start (equal power), so playback
   wraps with no click or gap,
5. loudness-normalizes (EBU R128, about -20 LUFS, true peak -3 dBTP) and encodes Ogg Vorbis to
   Assets/DrMole/Art/Audio/Music/<Name>.ogg.
It prints the loop length, tempo estimate and the seam continuity check for each track.
"""
from pathlib import Path
import json
import subprocess
import tempfile
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ArtSource/Audio/Music"
OUT = ROOT / "Assets/DrMole/Art/Audio/Music"
RATE = 44100
CROSSFADE = 2.0
HOP = 441  # 10 ms


def decode(path):
    raw = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "2", "-ar", str(RATE), "-"],
        check=True, capture_output=True).stdout
    return np.frombuffer(raw, dtype="<f4").reshape(-1, 2).astype(np.float64)


def rms_frames(mono, hop=HOP):
    n = len(mono) // hop
    return np.sqrt(np.mean(mono[: n * hop].reshape(n, hop) ** 2, axis=1) + 1e-12)


def usable_end(mono):
    """Sample index where the trailing fade-out (or silence) begins."""
    env = rms_frames(mono, RATE // 2)
    body = np.median(env[: max(1, len(env) * 3 // 4)])
    end = len(env)
    while end > 1 and env[end - 1] < 0.6 * body:
        end -= 1
    return end * (RATE // 2)


def first_onset(mono):
    env = rms_frames(mono)
    body = np.median(env)
    for i, v in enumerate(env):
        if v > 0.3 * body:
            return i * HOP
    return 0


def onset_envelope(mono):
    env = rms_frames(mono)
    onset = np.maximum(np.diff(env), 0)
    return onset - onset.mean()


def beat_seconds(mono, hint_bpm=None):
    """Beat period from autocorrelation of the onset (positive RMS change) envelope.

    With a tempo hint (the prompt's bpm) the search stays within +-12% of it, avoiding half- and
    double-time picks; otherwise it searches 60-160 bpm.
    """
    onset = onset_envelope(mono)
    corr = np.correlate(onset, onset, mode="full")[len(onset) - 1:]
    fast, slow = (hint_bpm * 1.12, hint_bpm / 1.12) if hint_bpm else (160, 60)
    lo, hi = int(60 / fast / (HOP / RATE)), int(60 / slow / (HOP / RATE)) + 1
    lag = lo + int(np.argmax(corr[lo:hi]))
    return lag * HOP / RATE


def best_end(mono, start, guess, search):
    """Loop end within +-search samples of guess whose following onsets best match the loop start's."""
    onset = onset_envelope(mono)
    span = int(4.0 * RATE / HOP)
    head = onset[start // HOP: start // HOP + span]
    best, best_score = guess, -np.inf
    for frame in range((guess - search) // HOP, (guess + search) // HOP + 1):
        tail = onset[frame: frame + span]
        if len(tail) < len(head):
            continue
        score = float(np.dot(head, tail))
        if score > best_score:
            best, best_score = frame * HOP, score
    return best


def make_loop(audio, hint_bpm=None):
    mono = audio.mean(axis=1)
    start = first_onset(mono)
    end_limit = usable_end(mono)
    fade = int(CROSSFADE * RATE)
    beat = beat_seconds(mono[start:end_limit], hint_bpm)
    bar = 4 * beat
    search = int(0.25 * beat * RATE)
    bars = int(((end_limit - fade - search - start) / RATE) // bar)
    if bars < 4:
        raise ValueError("Render too short for a loop")
    # Snap the whole-bar estimate to where the music actually lines up with the start again.
    end = best_end(mono, start, start + int(round(bars * bar * RATE)), search)
    loop = audio[start:end].copy()
    ramp = np.linspace(0, 1, fade)[:, None]
    # Equal-power blend: the loop start fades in while the material that followed the loop end
    # fades out, so wrapping from loop[-1] to loop[0] continues exactly as the original did.
    loop[:fade] = audio[start:start + fade] * np.sqrt(ramp) + audio[end:end + fade] * np.sqrt(1 - ramp)
    return loop, 60 / beat, bars


def seam_report(loop):
    """Compare the jump across the loop seam with ordinary sample-to-sample steps."""
    steps = np.abs(np.diff(loop, axis=0)).max(axis=1)
    seam = np.abs(loop[0] - loop[-1]).max()
    window = 2048
    rms_tail = np.sqrt(np.mean(loop[-window:] ** 2))
    rms_head = np.sqrt(np.mean(loop[:window] ** 2))
    return seam, float(np.percentile(steps, 99.9)), rms_head / max(rms_tail, 1e-9)


def write_wav(path, audio):
    pcm = np.round(np.clip(audio, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as output:
        output.setnchannels(2)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())


def encode(wav_path, ogg_path, loudness):
    # Two-pass-free loudnorm in linear mode keeps dynamics; the encoder runs at Vorbis quality 5.
    subprocess.run([
        "ffmpeg", "-v", "error", "-y", "-i", str(wav_path),
        "-af", f"loudnorm=I={loudness}:TP=-3:LRA=11:linear=true",
        "-ar", str(RATE), "-c:a", "libvorbis", "-q:a", "5", str(ogg_path)], check=True)


def main():
    manifest = json.loads((SOURCE / "manifest.json").read_text())
    OUT.mkdir(parents=True, exist_ok=True)
    for track in manifest["tracks"]:
        selected = track.get("selected")
        if not selected:
            print(f"{track['name']}: no render selected, skipped")
            continue
        audio = decode(SOURCE / "raw" / selected)
        loop, bpm, bars = make_loop(audio, track.get("bpm"))
        seam, step, rms_ratio = seam_report(loop)
        with tempfile.TemporaryDirectory() as tmp:
            wav = Path(tmp) / "loop.wav"
            write_wav(wav, loop)
            encode(wav, OUT / (track["name"] + ".ogg"), track.get("loudness", -20))
        ok = seam <= max(step, 1e-3) and 0.5 < rms_ratio < 2.0
        print(f"{track['name']}.ogg from {selected}: {len(loop) / RATE:.2f}s, ~{bpm:.0f} bpm, {bars} bars, "
              f"seam step {seam:.4f} vs 99.9% step {step:.4f}, head/tail RMS {rms_ratio:.2f} "
              f"{'OK' if ok else 'CHECK'}")


if __name__ == "__main__":
    main()
