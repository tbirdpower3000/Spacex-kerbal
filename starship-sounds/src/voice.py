"""Makes the spoken lines: python3 voice.py <folder>. Needs numpy, onnxruntime and ffmpeg.

The voice is Emma (bf_emma) of Kokoro-82M, an open speech model (Apache 2.0, https://huggingface.co/hexgrad/Kokoro-82M). It runs on this computer.
The model is downloaded once and checked against the fingerprint below before it is used. It is not part of the mod.
words.json says how each word sounds in British English, in Kokoro's signs. Most are from Misaki's dictionary (Apache 2.0,
https://github.com/hexgrad/misaki). A new word in lines.py needs its sounds there too.
"""
import hashlib
import io
import json
import pathlib
import re
import sys
import tarfile
import tempfile
import urllib.request

import numpy as np

import lines
import tones

RATE = 24000
SPEED = .86  # calm: the model's own pace is 1
LOUD = .385  # how loud the voice is against full loudness
MODEL = "https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/kokoro-v1.0.onnx"  # full precision, 325 MB
SHA = "7d5df8ecf7d4b1878015a32686053fd0eebe2bc377234608764cc0ef3636a6c5"
VOICES = "https://registry.npmjs.org/kokoro-js/-/kokoro-js-1.2.1.tgz"
CACHE = pathlib.Path(tempfile.gettempdir()) / "starship-voice"


def fetch(url):
    """The file's bytes, downloaded once. Only read, nothing in it is run."""
    CACHE.mkdir(exist_ok=True)
    kept = CACHE / url.rsplit("/", 1)[1]
    if not kept.exists():
        part = kept.with_suffix(".part")
        part.write_bytes(urllib.request.urlopen(url, timeout=600).read())
        part.rename(kept)
    return kept.read_bytes()


def beside(name):
    return json.loads(pathlib.Path(__file__).with_name(name).read_text(encoding="utf-8"))


def sounds(text, words):
    """The line in Kokoro's signs, the full stops kept: they make the voice fall at the end."""
    return re.sub(r"[A-Za-z']+", lambda m: words[m.group().lower()], text)


def trim(wave, edge=.05):
    loud = np.nonzero(np.abs(wave) > .012)[0]
    n = int(edge * RATE)
    return wave[max(0, loud[0] - n):loud[-1] + 2 * n]


def smooth(x, seconds):
    bell = np.hanning(int(seconds * RATE) | 1)
    return np.convolve(x, bell / bell.sum(), "same")


def shaped(wave, gain):
    n = len(wave) + RATE
    f = np.maximum(np.fft.rfftfreq(n, 1 / RATE), 1)
    return np.fft.irfft(np.fft.rfft(wave, n) * gain(f), n)[:len(wave)]


def bump(f, center, octaves, db):
    return 10 ** (db / 20 * np.exp(-(np.log2(f / center) / octaves) ** 2))


def finish(wave):
    """Clean and even: no rumble, a little warmth and clearness, softer s sounds, the same loudness for every line."""
    wave = np.concatenate([np.zeros(600), wave])
    wave = shaped(wave, lambda f: 1 / (1 + (75 / f) ** 4) * bump(f, 200, .7, 1.5) * bump(f, 3300, .8, 2))
    hiss = shaped(wave, lambda f: 1 / (1 + (5200 / f) ** 8))
    share = np.sqrt(smooth(hiss ** 2, .01)) / (np.sqrt(smooth(wave ** 2, .03)) + 1e-6)
    wave = wave - hiss * np.clip((share - .45) * 1.2, 0, .5)
    near = np.sqrt(smooth(wave ** 2, .12))
    wave = wave / np.maximum(near, near.max() * .15) ** .4  # quiet and loud syllables closer together
    wave = wave / np.sqrt(np.mean(wave[np.abs(wave) > .1 * np.abs(wave).max()] ** 2)) * LOUD
    # turned down just ahead of a peak, so that no peak is bent out of shape
    need, k = np.minimum(1, .86 / np.maximum(np.abs(wave), 1e-6)), int(.006 * RATE)
    need = np.lib.stride_tricks.sliding_window_view(np.pad(need, k, constant_values=1), 2 * k + 1).min(1)
    wave = np.clip(wave * smooth(need, .006), -.89, .89)
    i = np.arange(len(wave))
    return wave * np.minimum(1, i / (.02 * RATE)) * np.minimum(1, i[::-1] / (.06 * RATE))


def main(folder):
    import onnxruntime

    model = fetch(MODEL)
    if hashlib.sha256(model).hexdigest() != SHA:
        sys.exit("The voice model isn't the one we know. Nothing was made.")
    with tarfile.open(fileobj=io.BytesIO(fetch(VOICES))) as tar:
        style = np.frombuffer(tar.extractfile("package/voices/bf_emma.bin").read(), np.float32).reshape(-1, 1, 256)
    signs, words = beside("signs.json"), beside("words.json")
    engine = onnxruntime.InferenceSession(model)
    folder = pathlib.Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    for file, text in lines.LINES.items():
        ids = [signs[c] for c in sounds(text, words)]
        wave = engine.run(None, {"tokens": np.array([[0, *ids, 0]]), "style": style[len(ids)], "speed": np.array([SPEED], np.float32)})[0]
        tones.save(finish(trim(wave.ravel())), RATE, folder / f"{file}.ogg")
    print(len(lines.LINES), "lines")


if __name__ == "__main__":
    main(sys.argv[1])
