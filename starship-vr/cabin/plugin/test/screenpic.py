"""Paints what ScreenTest.cs wrote: python screenpic.py folder  ->  folder/<page>.png, 1600 x 1000. Words in Liberation Sans, as wide as the game's Arial."""
import sys, glob, os
from PIL import Image, ImageDraw, ImageFont
D = sys.argv[1]; K = 2
for f in sorted(glob.glob(os.path.join(D, "*.txt"))):
    im = Image.new("RGB", (1600 * K, 1000 * K), (7, 10, 15)); dr = ImageDraw.Draw(im); T = lambda x, y: ((x * 1000 + 800) * K, (500 - y * 1000) * K); L = [l.rstrip("\n").split(" ") for l in open(f)]; words = []
    for l in sorted((l for l in L if l[0] == "S"), key=lambda l: -float(l[1])):
        c = tuple(round(float(q) * 255) for q in l[2:5]); q = [float(v) for v in l[5:]]
        for i in range(0, len(q), 6):
            a = [T(q[i + j], q[i + j + 1]) for j in (0, 2, 4)]; s = (a[1][0] - a[0][0]) * (a[2][1] - a[0][1]) - (a[1][1] - a[0][1]) * (a[2][0] - a[0][0])
            if s > 0: dr.polygon(a, c)                    # clockwise as seen: the game draws only that side
    for l in (l for l in L if l[0] == "T"):
        x, y = T(float(l[2]), float(l[3])); ft = ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf", max(1, round(float(l[4]) * 1000 * K))); an = {"Left": "l", "Center": "m", "Right": "r"}[l[5].replace("Upper", "").replace("Middle", "")] + ("a" if l[5][0] == "U" else "m"); t = " ".join(l[9:]); dr.text((x, y), t, tuple(round(float(q) * 255) for q in l[6:9]), ft, anchor=an); b = dr.textbbox((x, y), t, ft, anchor=an); words.append((b, t))
        if b[0] < 0 or b[2] > 1600 * K: print(os.path.basename(f), "runs off the screen:", t)
    for i, (a, s) in enumerate(words):
        for b, t in words[i + 1:]:
            if s and t and min(a[2], b[2]) - max(a[0], b[0]) > 2 and min(a[3], b[3]) - max(a[1], b[1]) > 2: print(os.path.basename(f), "overlap:", s, "|", t)
    im.resize((1600, 1000), Image.LANCZOS).save(f[:-4] + ".png")
