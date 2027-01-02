"""What the real Earth's flattening (J2), the moon and the sun do to a low orbit that KSP keeps fixed: the pass over Starbase that Fly home waits for,
and two ships about to meet. Writes JSON. Our own sums: Earth flattened by J2, moon and sun held at one place for the short time."""
import json
import numpy as np

MU, J2, RE, DAY = 3.986004418e14, 1.08262668e-3, 6378137.0, 86164.0905


def pull(r):
    d = np.linalg.norm(r); k = 1.5 * J2 * MU * RE**2 / d**5; q = 5 * r[2]**2 / d**2
    return -MU * r / d**3 + k * r * np.array([q - 1, q - 1, q - 3])


def plain(r):
    return -MU * r / np.linalg.norm(r)**3


def run(f, r, v, t, h=10.0):
    n = int(round(t / h))
    for _ in range(n):
        a = f(r); b = f(r + v * h / 2); c = f(r + v * h / 2 + a * h * h / 4); d = f(r + v * h + b * h * h / 2)
        r, v = r + v * h + (a + b + c) * h * h / 6, v + (a + 2 * b + 2 * c + d) * h / 6
    return r, v


def orbit(height, tilt, at):
    r = 6.371e6 + height; i = np.radians(tilt); x = np.array([1., 0, 0]); y = np.array([0, np.cos(i), np.sin(i)])
    return r * (x * np.cos(at) + y * np.sin(at)), np.sqrt(MU / r) * (y * np.cos(at) - x * np.sin(at))


out = {"pass": [], "meet": []}
r0, v0 = orbit(2.03e5, 26.5, 0.)
r, v, p, u = r0, v0, r0, v0
for h in range(1, 25):
    r, v = run(pull, r, v, 3600); p, u = run(plain, p, u, 3600)
    if h in (1, 3, 6, 12, 24):
        n, m = np.cross(r, v), np.cross(p, u); n /= np.linalg.norm(n); m /= np.linalg.norm(m)
        gap = r - p; along = np.dot(gap, u / np.linalg.norm(u))
        out["pass"].append(dict(hours=h, apart_km=np.linalg.norm(gap) / 1e3, along_km=along / 1e3, plane_deg=float(np.degrees(np.arccos(n @ m))),
                                node_deg=float(np.degrees(np.arctan2(n[0], -n[1]) - np.arctan2(m[0], -m[1])))))
# the ship at 200 km, the other at 300 km and a little ahead: how wrong is the gap KSP's orbits foretell?
a, b = orbit(2.0e5, 26.5, 0.), orbit(3.0e5, 26.5, .3)
for t in (1800, 2700, 5400, 10800, 21600, 43200):
    real = run(pull, *b, t)[0] - run(pull, *a, t)[0]; told = run(plain, *b, t)[0] - run(plain, *a, t)[0]
    out["meet"].append(dict(minutes=t / 60, wrong_km=float(np.linalg.norm(real - told)) / 1e3))
# the last stretch, 2 km apart in the same orbit
a, b = orbit(3e5, 26.5, 0.), orbit(3e5, 26.5, 2e3 / 6.671e6)
for t in (600, 1800):
    real = run(pull, *b, t)[0] - run(pull, *a, t)[0]; told = run(plain, *b, t)[0] - run(plain, *a, t)[0]
    out.setdefault("near", []).append(dict(minutes=t / 60, wrong_m=float(np.linalg.norm(real - told))))
print(json.dumps(out, indent=1, default=float))
