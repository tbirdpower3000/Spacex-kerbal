"""Draws every texture with numpy: steel, weld rings, rivets, hexagonal heat tiles. Fixed seeds, so results never change."""
import numpy as np, zlib
from spec import *; from meshkit import STRIP, SW, S; from parts import ogive
COL = dict(steel=(150,152,155,190), dark=(44,45,48,60), tile=(27,27,30,25), nozzle=(92,88,86,150), nozzle_in=(58,50,46,90), copper=(150,98,66,170), glass=(12,18,30,255), white=(214,214,210,70),
    pipe=(168,170,172,200), black=(10,10,11,10), vac_low=(128,126,124,160), steel_lt=(172,174,177,200), rust=(120,80,60,40), plate=(74,74,77,80), foil=(196,190,176,220), red=(150,30,26,60))
def noise(rng, h, w, cy, cx):
    """Smooth noise that wraps in x."""
    g = rng.random((cy + 2, cx)); y = np.linspace(0, cy, h); x = np.arange(w) / w * cx; yi, xi = y.astype(int), x.astype(int); fy, fx = (y - yi)[:, None], (x - xi)[None]
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx); a = g[yi][:, xi]; b = g[yi][:, (xi + 1) % cx]; c = g[yi + 1][:, xi]; d = g[yi + 1][:, (xi + 1) % cx]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy
def hexes(s, z):
    """Hexagon grid: returns column id, row id and distance to the tile's edge in metres (pointy top)."""
    w = HEX; h = w * 3 ** .5 / 2; best = None
    for o in (0, 1):
        j = np.round((z / h - o) / 2) * 2 + o; i = np.round(s / w - .5 * o); cx, cz = (i + .5 * o) * w, j * h
        dx, dz = abs(s - cx), abs(z - cz); e = w / 2 - np.maximum(dx, dx / 2 + dz * 3 ** .5 / 2)
        best = (i + .5 * o, j, e, cx, cz) if best is None else tuple(np.where(e > best[2], n, b) for n, b in zip((i + .5 * o, j, e, cx, cz), best))
    return best
def tile_paint(img, hgt, mask, s, z, px):
    i, j, e, _, _ = hexes(s, z); t = np.abs(np.sin(i * 12.9898 + j * 78.233) * 43758.5453) % 1; gap = np.clip(e / max(.012, .7 * px), 0, 1)
    c = (24 + 13 * t) * (.45 + .55 * gap); 
    for k, f in enumerate((1, 1, 1.07)): img[..., k] = np.where(mask, c * f, img[..., k])
    img[..., 3] = np.where(mask, 22 + 14 * t, img[..., 3]); hgt[...] = np.where(mask, .35 + .4 * gap, hgt)
def steel(rng, H, W, z, m_per_px):
    img = np.zeros((H, W, 4)); base = 158 + 16 * (noise(rng, H, W, 5, 9) - .5) + 12 * (noise(rng, H, W, 40, 60) - .5) + 5 * (rng.random((H, W)) - .5)
    ring = np.floor(z / RING); base += 11 * ((np.sin(ring * 91.7) * 4375.5) % 1 - .5); f = np.abs((z / RING + .5) % 1 - .5) * RING
    base *= 1 - .26 * np.exp(-(f / max(.02, m_per_px)) ** 2)
    for k, o in enumerate((0, 1.5, 4)): img[..., k] = base + o
    img[..., 3] = 195 + 40 * (noise(rng, H, W, 30, 50) - .5); hgt = .5 - .3 * np.exp(-(f / max(.02, m_per_px)) ** 2); return img, hgt
HULLS = dict(ship_nose=(S_NOSE, SHIP_H), ship_payload=(S_TANK_TOP, S_NOSE), ship_cabin=(S_TANK_TOP, S_NOSE), ship_tank=(S_ENG_TOP, S_TANK_TOP), ship_engine=(0, S_ENG_TOP),
    boost_top=(B_TANK_TOP, B_WALL_TOP), boost_tank=(B_BAND_TOP, B_TANK_TOP), boost_engine=(B_SKIRT, B_BAND_TOP))
SIZE = dict(ship_tank=(2048, 2048), ship_nose=(2048, 2048), boost_tank=(2048, 4096), ship_payload=(2048, 512), ship_cabin=(2048, 512), ship_engine=(2048, 512), boost_top=(2048, 512), boost_engine=(1024, 256))
def make(pid):
    """Returns (RGBA colour with gloss in alpha, normal map or None), row 0 at the top."""
    rng = np.random.default_rng(zlib.crc32(pid.encode())); W, H = SIZE.get(pid, (1024, 1024) if "flap" in pid else (256, 256)); img = np.zeros((H, W, 4)); hgt = np.full((H, W), .5)
    v = (np.arange(H) + .5)[:, None] / H; u = (np.arange(W) + .5)[None] / W; body = np.broadcast_to(v > STRIP, (H, W)); q = np.clip((v - STRIP) / (1 - STRIP), 0, 1)
    if pid in HULLS:
        z0, z1 = HULLS[pid]; z = np.broadcast_to(z0 + (z1 - z0) * q, (H, W)); a = np.broadcast_to((u - .5) * 360, (H, W)); px = max(2 * np.pi * R / W, (z1 - z0) / H)
        img, hgt = steel(rng, H, W, z, px); s = np.radians(a) * R; near = lambda az, zz, w, h: (np.abs((a - az + 180) % 360 - 180) * np.pi / 180 * R < w / 2) & (np.abs(z - zz) < h / 2)
        def paint(mask, c, g):
            for k in range(3): img[..., k] = np.where(mask, c[k], img[..., k])
            img[..., 3] = np.where(mask, g, img[..., 3])
        if pid.startswith("ship"):
            r = np.vectorize(ogive)(z[:, 0])[:, None] if pid == "ship_nose" else R; s = np.radians(a) * r; _, _, _, cx, cz = hexes(s, z)
            ca = np.degrees(np.abs(cx) / np.maximum(r, .05)); lim = np.where(cz > TILE_STEP, TILE_NOSE, TILE_BARREL); mask = (ca < lim) | (cz > 50.6)
            if pid in ("ship_engine", "ship_tank"): mask |= (np.abs(np.abs(a) - 90) < 26) & (z < 15.5) & (np.abs(a) < 113)
            if pid == "ship_payload":
                sl = near(180, 35.75, 8.8, .85); ed = near(180, 35.75, 8.92, .97) & ~sl; paint(ed, (60, 61, 64), 60); hgt[ed] = .15
                for k in range(-9, 10): paint(near(180 + 3.4 * k, 33.35, .12, .7) & (abs(k) not in (4, 5)), (40, 41, 44), 40)
            if pid == "ship_cabin":
                for zz, az in [(36.9, 115 + 13 * k) for k in range(11)] + [(34.6, x) for x in (128, 143, 217, 232)]:
                    for w, h, c, g in ((.95, .95, (96, 98, 102), 170), (.75, .75, (14, 20, 32), 255)):
                        d = np.hypot(np.abs((a - az + 180) % 360 - 180) * np.pi / 180 * R, z - zz) < w / 2; paint(d, c, g)
            tile_paint(img, hgt, mask & body, s, z, px)
        else:
            riv = (np.abs((a / 5 + .5) % 1 - .5) * 5 * np.pi / 180 * R < px * .8) & (np.abs((z / .3 + .5) % 1 - .5) * .3 < max(.035, px))
            if pid != "boost_engine": img[..., :3] *= np.where(riv, .8, 1)[..., None]
            else: paint(np.ones_like(body), (38, 39, 42), 50)
            if pid == "boost_top": soot = np.clip((z - 66.5) / 3, 0, 1)[..., None] * (.5 + .5 * noise(rng, H, W, 6, 40))[..., None]; img[..., :3] *= 1 - .3 * soot * np.array([.7, .9, 1.1])
    elif "flap" in pid:
        o0, o1, z0, z1 = (4.65, 8.6, .3, 15.2) if pid.endswith("aft") else (0, 4.1, 42.3, 48.7); z = np.broadcast_to(z0 + (z1 - z0) * q, (H, W)); o = np.broadcast_to(o0 + (o1 - o0) * ((u % .5) * 2), (H, W)); px = (z1 - z0) / H
        img, hgt = steel(rng, H, W, z, px); tile_paint(img, hgt, body if pid.endswith("aft") else body & np.broadcast_to(u < .5, (H, W)), o, z, px)
    n = None
    if pid in SIZE or "flap" in pid:
        gx = np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1); gy = np.gradient(hgt, axis=0) * 2; gx[~body] = gy[~body] = 0; k = 1.1; l = np.sqrt((k * gx) ** 2 + (k * gy) ** 2 + 1)
        n = np.dstack([-k * gx / l, -k * gy / l, 1 / l]) * 127.5 + 127.5
    y = np.arange(H) < H * STRIP
    for name, i in S.items(): img[y, i * W // SW:(i + 1) * W // SW] = COL[name]
    f = lambda t: np.clip(np.round(t), 0, 255).astype(np.uint8)[::-1]
    return f(img), None if n is None else f(n)
