"""Baked decks -> the game's files: python gamepack.py [nopicture]  ->  ../out/StarshipCabin/PluginData/deck1|deck2 .room + .bc7. Same formats as station-interior/walk-inside/src/pack.py (description there); heights stay those of cabin.py."""
import os, sys, struct, glob, shutil
import numpy as np
from gamebake import load, CUT, D2, C2, HERE, hypot
K = load("pack"); K.W = os.path.join(HERE, "..", "out", "walk"); K.OUT = OUT = os.path.join(HERE, "..", "out", "StarshipCabin", "PluginData"); os.makedirs(OUT, exist_ok=True); K.HALFX = K.YM = 4.325
SEED = dict(deck1=(-2.9, 0.), deck2=(1.35, 0.)); R = .20
class Lowered(dict):
    """the same shapes with this deck's floor at 0, for the walking map"""
    files = property(lambda s: list(s))
def walkmap(d, kind):
    from scipy import ndimage as N
    z = D2 if kind == "deck2" else 0; q = Lowered({k: d[k] - (np.array([0, 0, z], "f") if k.endswith("_P") else 0) for k in d.files}); g = K.solidmap(q); c = K.CELL; k = int(R / c) + 1; y, x = np.mgrid[-k:k + 1, -k:k + 1]; n = g.shape[0]; X, Y = np.meshgrid((np.arange(n) + .5) * c - K.HALFX, (np.arange(n) + .5) * c - K.YM, indexing="ij")
    free = ~N.binary_dilation(g, x * x + y * y <= (R / c) ** 2) & (np.hypot(X, Y) < 4.05); lab, _ = N.label(free); s = SEED[kind]; a = lab[int((s[0] + K.HALFX) / c), int((s[1] + K.YM) / c)]; assert a, "the starting point is not free"; return lab == a, g
def pack(kind, picture=True):
    d = np.load(os.path.join(K.W, kind + ".npz")); parts = []; top = C2 - .12
    for k in sorted({x[:-2] for x in d.files}):
        P, U, I = d[k + "_P"], d[k + "_U"], d[k + "_I"]
        if not len(I): continue
        T = P[I]; r = np.hypot(T[..., 0], T[..., 1]).max(1); flat = np.ptp(T[..., 2], axis=1) < .03; skin = (r > 4.05) & ~flat | flat & (T[..., 2].min(1) > top) | flat & (T[..., 2].max(1) < .01); J = np.concatenate([I, I[~skin][:, ::-1]])          # both sides, so thin sheets show from behind, but not the outermost skin: KSP's see-through view of the crew looks in from outside
        parts.append((0 if k == "solid" else 2, kind if k == "solid" else k[4:], P[:, [0, 2, 1]].astype("<f4"), U.astype("<f4"), J.astype("<i4")))
    walk, solid = walkmap(d, kind); b = bytearray(b"ROOM1" + struct.pack("<i", len(parts)))
    for t, n, P, U, I in parts: b += bytes([t, len(n)]) + n.encode() + struct.pack("<2i", len(P), I.size) + P.tobytes() + U.tobytes() + I.tobytes()
    b += struct.pack("<3f2i", K.CELL, -K.HALFX, -K.YM, *walk.shape) + walk.astype("u1").tobytes(); [os.remove(q) for q in glob.glob(os.path.join(OUT, kind + ".*"))  if picture or ".room" in q]
    def write(name, data, lim=20 << 20): [open(os.path.join(OUT, name + (str(i + 1) if i else "")), "wb").write(data[i * lim:(i + 1) * lim]) for i in range((len(data) + lim - 1) // lim)]          # in pieces of 20 MB at most
    write(kind + ".room", b)
    for t, n, *_ in parts:
        if t == 2: shutil.copy(next(p for p in (os.path.join(HERE, "..", "out", "screens", n + ".png"), os.path.join(HERE, "..", "..", "..", "station-interior", "out", "screens", n + ".png")) if os.path.exists(p)), os.path.join(OUT, n + ".png"))
    if picture:
        import etcpak; from PIL import Image
        im = Image.open(os.path.join(K.W, kind + ".jpg")).convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM); w = im.width; o = bytearray(b"BC7 " + struct.pack("<2i", w, w)); q = etcpak.BC7CompressBlockParams(); q.init_perceptual_weights()
        while True:
            a = np.array(im); a = np.pad(a, ((0, -a.shape[0] % 4), (0, -a.shape[1] % 4), (0, 0)), "edge"); o += etcpak.compress_bc7(a.tobytes(), a.shape[1], a.shape[0], q)
            if w == 1: break
            w = max(1, w // 2); im = im.resize((w, w), Image.BOX)
        write(kind + ".bc7", bytes(o))
    print(f"{kind}: {sum(p[4].size for p in parts) // 3} triangles drawn, {walk.sum() * K.CELL ** 2:.1f} m2 to walk on", flush=True); return walk, solid
if __name__ == "__main__":
    for k in ("deck1", "deck2"): np.save("/tmp/walk_%s.npy" % k, np.stack(pack(k, "nopicture" not in sys.argv)))
