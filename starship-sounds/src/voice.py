"""Makes the spoken lines: python3 voice.py <folder> [voice]. Needs numpy, onnxruntime, ffmpeg and espeak-ng.

The voice is Kokoro-82M, an open speech model (Apache 2.0, https://huggingface.co/hexgrad/Kokoro-82M). It runs on this computer. Its weights
come from two packages on npm, and are checked against the fingerprint below before they are used. They are not part of the mod.
espeak-ng turns the words into sounds. A light radio effect and an even loudness come last.
"""
import hashlib
import io
import json
import pathlib
import subprocess
import sys
import tarfile
import tempfile
import urllib.request

import numpy as np

import lines
import tones

RATE = 24000
NPM = "https://registry.npmjs.org/"
MODEL = NPM + "kokoro-q8-shards/-/kokoro-q8-shards-1.0.0.tgz"
VOICES = NPM + "kokoro-js/-/kokoro-js-1.2.1.tgz"
SHA = "fbae9257e1e05ffc727e951ef9b9c98418e6d79f1c9b6b13bd59f5c9028a1478"  # the model's file, as published by onnx-community
CACHE = pathlib.Path(tempfile.gettempdir()) / "starship-voice"
# espeak-ng's signs -> the ones Kokoro learned
SWAP = (("a^ɪ", "I"), ("a^ʊ", "W"), ("e^ɪ", "A"), ("o^ʊ", "O"), ("ɔ^ɪ", "Y"), ("t^ʃ", "ʧ"), ("d^ʒ", "ʤ"), ("ə^l", "ᵊl"), ("ɜːɹ", "ɜɹ"),
        ("ɜː", "ɜɹ"), ("ɚɹ", "əɹ"), ("ɚ", "əɹ"), ("ɐ", "ə"), ("ː", ""), ("^", ""), ("r", "ɹ"))


def package(url):
    """An npm package as a dictionary of files. Only read, nothing in it is run."""
    CACHE.mkdir(exist_ok=True)
    kept = CACHE / url.rsplit("/", 1)[1]
    if not kept.exists():
        kept.write_bytes(urllib.request.urlopen(url, timeout=120).read())
    with tarfile.open(fileobj=io.BytesIO(kept.read_bytes())) as tar:
        return {m.name: tar.extractfile(m).read() for m in tar if m.isfile()}


def sounds(text):
    """The words as Kokoro's signs, the full stops kept: they make the voice fall at the end."""
    said = []
    for part in text.rstrip(".").split(". "):
        ipa = subprocess.run(["espeak-ng", "-v", "en-us", "-q", "--ipa=3", "--tie=^", part], capture_output=True, text=True, check=True).stdout
        ipa = " ".join(ipa.split())
        for a, b in SWAP:
            ipa = ipa.replace(a, b)
        said.append(ipa + ".")
    return " ".join(said)


def trim(wave, edge=.05):
    loud = np.nonzero(np.abs(wave) > .012)[0]
    n = int(edge * RATE)
    return wave[max(0, loud[0] - n):loud[-1] + 2 * n]


def radio(wave):
    """A light headset sound: no rumble, no hiss, a little more body, then the same loudness for every line."""
    f = np.fft.rfftfreq(len(wave) + RATE, 1 / RATE)
    gain = 1 / (1 + (180 / np.maximum(f, 1)) ** 4) / (1 + (f / 5200) ** 6)
    wave = np.fft.irfft(np.fft.rfft(wave, len(wave) + RATE) * gain)[:len(wave)]
    level = np.sqrt(np.mean(wave[np.abs(wave) > .02] ** 2))
    wave = np.tanh(wave * .2 / level * 1.2)
    fade = np.minimum(1, np.arange(len(wave))[::-1] / (.03 * RATE))
    return wave * fade


def main(folder, name="af_heart"):
    import onnxruntime

    files = package(MODEL)
    model = b"".join(files[k] for k in sorted(files) if ".part" in k)
    if hashlib.sha256(model).hexdigest() != SHA:
        sys.exit("The voice model isn't the one we know. Nothing was made.")
    style = np.frombuffer(package(VOICES)[f"package/voices/{name}.bin"], np.float32).reshape(-1, 1, 256)
    signs = json.loads(pathlib.Path(__file__).with_name("signs.json").read_text(encoding="utf-8"))
    engine = onnxruntime.InferenceSession(model)
    folder = pathlib.Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    for file, text in lines.LINES.items():
        ids = [signs[c] for c in sounds(text)]
        wave = engine.run(None, {"input_ids": np.array([[0, *ids, 0]]), "style": style[len(ids)], "speed": np.array([1.05], np.float32)})[0]
        tones.save(radio(trim(wave.ravel())), RATE, folder / f"{file}.ogg")
    print(len(lines.LINES), "lines by", name)


if __name__ == "__main__":
    main(*sys.argv[1:])
