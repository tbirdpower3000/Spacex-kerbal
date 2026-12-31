"""One shared 2048 texture for every building: 4 x 4 tiles, drawn with numpy. Fixed seed. Alpha is shininess."""
import numpy as np
N = 512
COL = dict(concrete=(150,147,140,20), concrete2=(128,125,118,15), steel=(142,145,149,150), dark=(58,61,66,70), tank=(176,180,184,170), white=(212,211,205,40), panel=(158,163,168,80), glass=(40,58,74,250),
    window=(205,204,198,40), grid=(96,98,100,60), yellow=(196,158,40,40), roof=(120,118,112,10), orange=(170,92,48,30), scorch=(92,86,80,20), door=(96,102,110,70), black=(20,20,22,30))
def noise(r, n):
    g = r.random((n + 1, n + 1)); t = np.linspace(0, n, N, endpoint=False); i = t.astype(int); f = t - i; f = f * f * (3 - 2 * f); a = g[i][:, i] * (1 - f) + g[i][:, i + 1] * f; b = g[i + 1][:, i] * (1 - f) + g[i + 1][:, i + 1] * f; return a * (1 - f[:, None]) + b * f[:, None]
def make(cells):
    img = np.zeros((4 * N, 4 * N, 4)); v, u = np.mgrid[0:N, 0:N] / N
    for name, k in cells.items():
        r = np.random.default_rng(100 + k); a = np.zeros((N, N, 4)) + COL[name]; amp = {"concrete": 26, "concrete2": 24, "scorch": 50, "roof": 18}.get(name, 10); m = 1 + (amp * (noise(r, 4) - .5) + amp * .6 * (noise(r, 24) - .5) + 5 * (r.random((N, N)) - .5)) / 130
        line = lambda c, n, w: np.abs((c * n + .5) % 1 - .5) / n < w
        if name in ("concrete", "concrete2"): m *= np.where(line(u, 2, .003) | line(v, 2, .003), .72, 1)
        if name == "panel": m *= np.where(line(u, 12, .006), .84, 1) * np.where(line(v, 1, .008), .75, 1)
        if name == "white": m *= np.where(line(u, 1, .006) | line(v, 1, .006), .78, 1)
        if name == "tank": m *= np.where(line(v, 4, .005), .82, 1)
        if name == "door": m *= np.where(line(v, 8, .008), .7, 1)
        if name == "window":
            w = (v > .3) & (v < .78) & (np.abs((u * 3) % 1 - .5) < .4); a[w] = (30, 44, 58, 250); m = np.where(w, 1 + .4 * (v - .5), m)
        if name == "grid": h = line(u, 24, .006) | line(v, 24, .006); m *= np.where(h, 1.35, .62)
        if name == "scorch": m *= .75 + .5 * noise(r, 7)
        a[..., :3] *= m[..., None]; i, j = k % 4, k // 4; img[j * N:(j + 1) * N, i * N:(i + 1) * N] = a
    return np.clip(np.round(img), 0, 255).astype(np.uint8)[::-1]
