"""Assemble Unity's sampled station cameras into a playable review and a labeled pose sheet."""
from pathlib import Path
import argparse
import json
import math
import subprocess

from PIL import Image, ImageDraw, ImageFont


REPERTOIRE = [
    ["RaccoonWeigh", "RaccoonRecord", "RaccoonGoggles", "RaccoonThink", "RaccoonCatch"],
    ["RabbitPipette", "RabbitShake", "RabbitListen", "RabbitStretch", "WorkingRest"],
    ["HedgehogStir", "HedgehogInspect", "HedgehogDrowse", "HedgehogScratch", "HedgehogFoam"],
]
CAPTIONS = [
    ["Weigh a sample", "Record a reading", "Adjust goggles", "Think it over", "Catch the flask"],
    ["Pipette a sample", "Shake a tube", "Listen", "Stretch", "Working rest"],
    ["Stir the flask", "Inspect a sample", "Drowse", "Scratch", "Foam surprise"],
]
ACTORS = ["Raccoon", "Rabbit", "Hedgehog"]
POSTER_PHASES = [[.53, .49, .53, .60, .59], [.57, .47, .55, .54, 0], [.49, .55, .62, .54, .56]]
BACKGROUND = "#162629"
INK = "#f6f0df"
ACCENT = "#aed2bd"


def font(size):
    for path in ("/System/Library/Fonts/Supplemental/Arial.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"):
        if Path(path).is_file():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def assemble(directory):
    report = json.loads((directory / "capture.json").read_text())
    takes = {(r["actor"], r["clip"]): r for r in report["takes"]}
    fps = report["samplesPerSecond"]
    actor_ids = ["C01", "C02", "C03"]
    if len(takes) != 17:
        raise ValueError("Expected the 14 authored actions and three working rests in the real room.")
    for take in takes.values():
        if take["clip"] != "WorkingRest" and (take.get("midpointPixelsChanged", 0) < 128 or take.get("midpointVertexTravel", 0) < .008):
            raise ValueError(f"{take['clip']} needs a fresh capture with verified visible skeletal motion.")
        for n in range(take["frames"]):
            if not (directory / take["frameDirectory"] / f"{n:04d}.png").is_file():
                raise FileNotFoundError(f"{take['clip']} frame {n}")
    for actor, clip in (("C01", "RaccoonCatch"), ("C03", "HedgehogFoam")):
        take = takes[actor, clip]
        if not 0 < take["firstEventFrame"] <= take["lastEventFrame"] < take["frames"] - 1:
            raise ValueError(f"{clip} lacks a visible event between reset endpoints.")

    def image_at(actor, role, frame_number, size):
        take = takes[actor_ids[actor], REPERTOIRE[actor][role]]
        path = directory / take["frameDirectory"] / f"{frame_number:04d}.png"
        with Image.open(path) as source:
            return source.convert("RGB").resize(size, Image.Resampling.LANCZOS)

    sheet = Image.new("RGB", (1600, 931), BACKGROUND)
    draw = ImageDraw.Draw(sheet)
    draw.text((16, 8), "Researcher performances", fill=INK, font=font(30))
    draw.text((16, 46), "Poses from the running Unity laboratory", fill=ACCENT, font=font(17))
    for actor, actor_id in enumerate(actor_ids):
        top = 76 + actor * 285
        for role, clip in enumerate(REPERTOIRE[actor]):
            take = takes[actor_id, clip]
            n = round(POSTER_PHASES[actor][role] * (take["frames"] - 1))
            x = role * 320
            sheet.paste(image_at(actor, role, n, (318, 247)), (x, top))
            draw.text((x + 8, top + 252), f"{ACTORS[actor]}  ·  {CAPTIONS[actor][role]}", fill=INK, font=font(16))
    sheet.save(directory / "researcher-poses.jpg", quality=93, subsampling=0)

    # Four short excerpts, then each complete rare event at its original timing.
    # Independent review camera samples are shown side by side for readability.
    shots = [([n, n, n], 3, True) for n in range(4)]
    for focus, roles in ((0, [4, 0, 0]), (2, [1, 2, 4])):
        rare = takes[actor_ids[focus], REPERTOIRE[focus][4]]
        shots.append((roles, (rare["frames"] - 1) / fps, False))
    output = directory / "researcher-performances.mp4"
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24",
           "-s:v", "1536x464", "-r", str(fps), "-i", "-", "-an", "-c:v", "libx264",
           "-preset", "fast", "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(output)]
    heading, caption = font(21), font(18)
    frame_count = 0
    with subprocess.Popen(cmd, stdin=subprocess.PIPE) as encoder:
        for roles, seconds, excerpt in shots:
            length = math.ceil(seconds * fps) + 1
            for k in range(length):
                frame = Image.new("RGB", (1536, 464), BACKGROUND)
                draw = ImageDraw.Draw(frame)
                for actor, role in enumerate(roles):
                    take = takes[actor_ids[actor], REPERTOIRE[actor][role]]
                    start = max(0, (take["frames"] - length) // 2) if excerpt else 0
                    n = min(take["frames"] - 1, start + k)
                    x = actor * 512
                    draw.text((x + 10, 2), ACTORS[actor], fill=ACCENT, font=heading)
                    frame.paste(image_at(actor, role, n, (510, 397)), (x, 32))
                    draw.text((x + 10, 433), CAPTIONS[actor][role], fill=INK, font=caption)
                encoder.stdin.write(frame.tobytes())
                frame_count += 1
        encoder.stdin.close()
        exit_code = encoder.wait()
        if exit_code:
            raise RuntimeError(f"ffmpeg exited with {exit_code}")
    print(f"{output}: {frame_count} review frames, {frame_count / fps:.2f} seconds. "
          f"Pose sheet: {directory / 'researcher-poses.jpg'}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path, nargs="?", default=Path("artifacts/researcher-animations/review"))
    assemble(parser.parse_args().directory)
