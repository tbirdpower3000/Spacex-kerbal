"""Makes the tones from sine waves: python3 tones.py <folder>. Needs numpy and ffmpeg."""
import pathlib
import subprocess
import sys

import numpy as np

RATE = 44100
# (note in Hz, start in s, length in s, loudness)
TONES = {
    "info": [(880, 0, .16, .5)],
    "tick": [(1320, 0, .07, .45)],
    "on": [(587.33, 0, .16, .5), (880, .11, .28, .5)],
    "off": [(880, 0, .16, .5), (587.33, .11, .28, .5)],
    "split": [(659.26, 0, .12, .5), (659.26, .14, .2, .5)],
    "done": [(523.25, 0, .5, .32), (659.26, .1, .5, .32), (783.99, .2, .6, .32), (1046.5, .3, .8, .32)],
    "warn": [(932.33, 0, .13, .6), (698.46, .15, .13, .6), (932.33, .30, .13, .6), (698.46, .45, .2, .6)],
}


def bell(hz, length, loud):
    """A soft struck tone: quick start, fading end, two quiet overtones."""
    t = np.arange(int(length * RATE)) / RATE
    wave = np.sin(2 * np.pi * hz * t) + .25 * np.sin(4 * np.pi * hz * t) + .08 * np.sin(6 * np.pi * hz * t)
    edge = np.minimum(1, t / .006) * np.minimum(1, (length - t) / .03)
    return loud * wave * edge * np.exp(-2.2 * t / length)


def make(notes):
    out = np.zeros(int(RATE * (max(s + n for _, s, n, _ in notes) + .02)))
    for hz, start, length, loud in notes:
        part, i = bell(hz, length, loud), int(start * RATE)
        out[i:i + len(part)] += part
    return out * min(1, .8 / np.abs(out).max())


def save(wave, rate, path):
    """Writes an .ogg file, with the same bytes each time."""
    raw = (np.clip(wave, -1, 1) * 32767).astype("<i2").tobytes()
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(rate), "-ac", "1", "-i", "-", "-c:a", "libvorbis", "-q:a", "5",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", str(path)], input=raw, check=True)


if __name__ == "__main__":
    folder = pathlib.Path(sys.argv[1])
    folder.mkdir(parents=True, exist_ok=True)
    for name, notes in TONES.items():
        save(make(notes), RATE, folder / f"{name}.ogg")
    print(len(TONES), "tones")
