"""Baked light -> game pictures, noise taken out: python finish.py deck1 deck2  ->  ../out/walk/<deck>.jpg"""
import os, sys
import numpy as np
from PIL import Image
from gamebake import load, HERE
F = load("finish"); OUT = os.path.join(HERE, "..", "out", "walk")
for k in sys.argv[1:]: a = np.nan_to_num(np.load(os.path.join(OUT, k + "_raw.npy")).astype("f")); b = F.denoise(F.look(a, .75)); Image.fromarray((np.clip(b[::-1], 0, 1) * 255 + .5).astype("uint8")).save(os.path.join(OUT, k + ".jpg"), quality=93, subsampling=0); print(k, a.shape)
