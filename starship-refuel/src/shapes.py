"""Shapes and textures of the tanker, depot and refueling ports, in real metres. Shared pieces come from starship-mod/src (not changed here)."""
import os, sys, zlib, numpy as np
sys.path.insert(0, os.environ.get("STARSHIP_SRC") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "starship-mod", "src"))
import spec, parts, textures; from spec import *; from meshkit import *; from parts import port, raceways, hull
AFT_PORT_Z = 3.0                                  # height of the fuel plate on the ship
OUT_F, OUT_P = .3, .7                             # how far the drogue and probe plates stand out; docked hulls end up 1 m apart
GAP = OUT_F + OUT_P; AXES = 2 * R + GAP           # distance between the two ships' centre lines
def side(az): return 0 if abs((az + 180) % 360 - 180) < 90 else 180
def housings(m, azs, z):                          # drogue cones; the shared one points to -x, so turn it for the other side
    for a in azs:
        if side(a) == 180: port(m, a, z)
        else: q = Mesh(); port(q, a + 180, z); m.join(q, 180)
def mouth(az, z): c = pol(R, az, z); return np.array([c[0] + (.4 if side(az) == 0 else -.4), c[1], z])
UP_Z, LOW_Z = 34.5, 2.55                          # the shared drogue heights
def upper_rods(azs):
    """moving probe rods in the bay section, drawn pulled in; returns mesh, travel, direction"""
    m = Mesh(); d = 1 if side(azs[0]) == 0 else -1; tr = 0
    for a in azs:
        p = mouth(a, UP_Z); other = AXES - abs(p[0]); tip = abs(p[0]) - .1; tr = other + .3 - tip
        rod(m, p[1], UP_Z, d, tip, tr + .15)
    return m, tr, d
def rod(m, y, z, d, tip, L): tube(m, [(d * (tip - L), y, z), (d * (tip - .32), y, z)], .09, 14, "steel"); tube(m, [(d * (tip - .34), y, z), (d * (tip - .26), y, z), (d * tip, y, z)], [.17, .17, .05], 18, "steel_lt")
def ship_tanker():
    m = hull(Mesh(), S_TANK_TOP, S_NOSE); raceways(m, S_TANK_TOP, 35.0); housings(m, (140, 220), UP_Z)
    for a in (171, 189): rbox(m, a, R - .1, R + .07, .5, 36.4, 36.9, "steel")       # fill and vent covers
    return m
def depot_nose():
    keep, parts.rbox = parts.rbox, lambda *a, **k: None                              # the depot never lands, so no catch pins
    try: return parts.ship_nose()
    finally: parts.rbox = keep
def depot_bay(): m = hull(Mesh(), S_TANK_TOP, S_NOSE); raceways(m, S_TANK_TOP, 35.0); housings(m, (140, 220, 40, 320), UP_Z); return m
def depot_tank(): return parts.ship_tank()
def depot_engine():
    m = parts.ship_engine(); housings(m, (24, 336), LOW_Z)
    for a in (-15, 15): rbox(m, a, R - .1, R + .22, .5, 2.4, S_ENG_TOP, "steel_lt", w1=.36)                 # lines up to the second plate
    return m
# refueling plates: origin on the hull, +x outward
def plate(out):
    m = Mesh(); hexa(m, [(-.25, -.62, -.62), (.12, -.62, -.62), (.12, .62, -.62), (-.25, .62, -.62), (-.25, -.62, .62), (.12, -.62, .62), (.12, .62, .62), (-.25, .62, .62)], "steel_lt")
    for y, z in ((-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5)): tube(m, [(.1, y, z), (.17, y, z)], .05, 8, "steel")
    return m
LINES = ((.3, "lox"), (-.3, "fuel"))              # the two propellant lines, one above the other
def port_drogue(k=1.):
    m = plate(OUT_F)
    for z, _ in LINES: tube(m, [(.1, 0, z), (OUT_F, 0, z)], .27, 24, "steel"); tube(m, [(OUT_F - .02, 0, z), (OUT_F + .004, 0, z)], .2, 24, "black")
    for y in (-.45, .45): tube(m, [(.1, y, 0), (OUT_F - .03, y, 0)], .08, 12, "dark")
    return m
def port_probe(r=.17):
    m = plate(OUT_P)
    for z, _ in LINES:
        tube(m, [(.1, 0, z), (.18, 0, z)], r + .1, 24, "steel")
        for i in range(4): x = .2 + .1 * i; tube(m, [(x, 0, z), (x + .05, 0, z), (x + .1, 0, z)], [r + .01, r + .06, r + .01], 24, "steel_lt")      # bellows take up small misalignment
        tube(m, [(.58, 0, z), (OUT_P, 0, z)], [r + .03, r], 24, "copper")
    for y in (-.45, .45): tube(m, [(.1, y, 0), (OUT_P - .1, y, 0), (OUT_P - .02, y, 0)], [.05, .05, .02], 12, "steel")
    return m
def port_probe_big(): return port_probe(.23)
def low_rods():
    """rods beside the probe plate, in the plate's own frame"""
    m = Mesh(); p = mouth(156, LOW_Z); tip = abs(p[0]) - R - .1; tr = GAP + .1 - .01 + .3
    for s in (-1, 1): rod(m, s * abs(p[1]), LOW_Z - AFT_PORT_Z, 1, tip, tr + .1)
    return m, tr
# ---------------------------------------------------------------- textures
textures.HULLS["ship_tanker"] = textures.HULLS["ship_payload"]; textures.SIZE["ship_tanker"] = textures.SIZE["ship_payload"]
for d, s in (("depot_nose", "ship_nose"), ("depot_bay", "ship_payload"), ("depot_tank", "ship_tank"), ("depot_engine", "ship_engine")): textures.HULLS[d] = textures.HULLS[s]; textures.SIZE[d] = textures.SIZE[s]
def quilt(pid):
    """Insulation blanket: white quilted sheets with taped seams over the steel. Row 0 at the top, gloss in alpha."""
    rng = np.random.default_rng(zlib.crc32(pid.encode())); W, H = textures.SIZE[pid]; z0, z1 = textures.HULLS[pid]; v = (np.arange(H) + .5)[:, None] / H; q = np.clip((v - STRIP) / (1 - STRIP), 0, 1)
    z = np.broadcast_to(z0 + (z1 - z0) * q, (H, W)); a = np.broadcast_to(((np.arange(W) + .5)[None] / W - .5) * 360, (H, W)); s = np.radians(a) * R; px = max(2 * np.pi * R / W, (z1 - z0) / H)
    cw, ch = 2 * np.pi * R / 24, 1.6; ds = np.abs((s / cw + .5) % 1 - .5) * cw; dz = np.abs((z / ch + .5) % 1 - .5) * ch; e = np.minimum(ds, dz)                      # distance to the nearest seam
    puff = np.clip(e / .35, 0, 1) ** .5; crinkle = textures.noise(rng, H, W, max(8, int((z1 - z0) / .25)), 110); sheet = (np.sin(np.floor(s / cw + .5) * 12.99 + np.floor(z / ch + .5) * 78.2) * 43758.5) % 1
    t = 206 + 9 * (sheet - .5) + 14 * (crinkle - .5) - 34 * np.exp(-(e / max(.03, px)) ** 2); img = np.zeros((H, W, 4))
    for k, f in enumerate((1.0, .985, .945)): img[..., k] = t * f
    img[..., 3] = 78 + 30 * (crinkle - .5); hgt = .3 + .5 * puff + .25 * (crinkle - .5)
    if pid == "depot_engine":                                                      # bare steel rim round the engines
        st, sh = textures.steel(rng, H, W, z, px); m = z < 1.6; img = np.where(m[..., None], st, img); hgt = np.where(m, sh, hgt)
    for zz in ((S_TANK_TOP + .25,) if pid == "depot_bay" else ()):                 # one dark band marks the depot from far away
        m = np.abs(z - zz) < .18; img[m] = (52, 60, 74, 70)
    body = np.broadcast_to(v > STRIP, (H, W)); gx = np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1); gy = np.gradient(hgt, axis=0) * 2; gx = np.where(body, gx, 0); gy = np.where(body, gy, 0); k = 1.6; l = np.sqrt((k * gx) ** 2 + (k * gy) ** 2 + 1)
    n = np.dstack([-k * gx / l, -k * gy / l, 1 / l]) * 127.5 + 127.5; y = np.arange(H) < H * STRIP
    for name, i in S.items(): img[y, i * W // SW:(i + 1) * W // SW] = textures.COL[name]
    f = lambda t: np.clip(np.round(t), 0, 255).astype(np.uint8)[::-1]; return f(img), f(n)
def paint(pid): return quilt(pid) if pid.startswith("depot") else textures.make(pid)
