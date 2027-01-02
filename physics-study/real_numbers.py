"""KSP's physics and Principia's kind of physics against the flown path of Artemis II: accuracy, precision and propagated error.
python3 real_numbers.py <EM2_FODNAVBET_revF_PUBLIC.oem> > real_numbers.json
Every test starts from NASA's own place and speed for the ship, then coasts without engines and is compared with where the ship really was.
Only stretches without a large burn are used (found with quiet(), listed in QUIET). Definitions: starship-measure/MEASURES.md."""
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
import flown
import gravity as g

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "starship-measure", "src"))
from measures import error_of, precision  # noqa: E402

H = 3600.0
# the first starts half a day after the big burn: before that NASA's own uncertainty is still kilometres
QUIET = [(36.5, 72.9), (76.0, 98.9), (99.2, 143.9), (145.0, 186.9), (195.0, 209.9)]  # h from 2026-04-02 00:00 UTC
ARC = 12.0  # h
DRAWS = 400
T, Y, CT, C = flown.read(sys.argv[1])


def quiet():
    """m/s that something else than gravity changed the speed by, hour by hour: burns and vents."""
    out = []
    for a in np.arange(T[0], T[-1] - H, H):
        i = np.searchsorted(T, a); j = min(np.searchsorted(T, T[i] + H), len(T) - 1)
        z = g.fly("all worlds", T[i], Y[i], [T[j]])[0]
        out.append((round(T[i] / H, 2), float(np.linalg.norm(Y[j, 3:] - z[3:]) * 1e3)))
    return out


def unsure(i, ends):
    """km, one standard deviation of the miss at each end: NASA's uncertainty at the start carried along, and NASA's own at the end."""
    c = C[np.abs(CT - T[i]).argmin()]
    step = np.array([1, 1, 1, 1e-4, 1e-4, 1e-4])
    at = T[ends]
    j = np.array([(g.fly("all worlds", T[i], Y[i] + step * e, at) - g.fly("all worlds", T[i], Y[i] - step * e, at)) / (2 * step[k])
                  for k, e in enumerate(np.eye(6))])[:, :, :3]
    ours = [float(np.sqrt(np.trace(j[:, k].T @ c @ j[:, k]))) for k in range(len(ends))]
    ref = [float(np.sqrt(np.trace(C[np.abs(CT - x).argmin()][:3, :3]))) for x in at]
    return ours, ref


def arc(a):
    i, k = np.searchsorted(T, a * H), np.searchsorted(T, (a + ARC) * H)
    row = {"start_h": a, "km": {}}
    for kind in g.KINDS:
        row["km"][kind] = float(np.linalg.norm(g.fly(kind, T[i], Y[i], [T[k]])[0, :3] - Y[k, :3]))
    ours, ref = unsure(i, [k])
    row["u_ours"], row["u_ref"] = ours[0], ref[0]
    return row


def growth(span):
    """How the miss grows over one long coast."""
    a, b = span
    i = np.searchsorted(T, a * H)
    ends = [np.searchsorted(T, (a + h) * H) for h in np.arange(1, b - a, 1.0)]
    out = {"start_h": a, "hours": [float((T[k] - T[i]) / H) for k in ends], "km": {}}
    for kind in g.KINDS:
        out["km"][kind] = [float(x) for x in np.linalg.norm(g.fly(kind, T[i], Y[i], T[ends])[:, :3] - Y[ends, :3], axis=1)]
    out["u_ours"], out["u_ref"] = unsure(i, ends)
    return out


def lowest(t, y):
    d = np.linalg.norm(y[:, :3] - g.moon(t)[0], axis=1)
    i = d.argmin()
    p = np.polyfit(t[i - 2:i + 3] - t[i], d[i - 2:i + 3], 2)
    s = -p[1] / (2 * p[0])
    return float(np.polyval(p, s) - g.RM), float((t[i] + s) / H)


def flyby(a):
    """The flyby foretold from this hour, against the real one: km above the Moon and the hour. Through the last burn there is no fair test, so it starts after it."""
    i = np.searchsorted(T, a * H)
    t = np.arange(117.5 * H, 121 * H, 60.0)
    out = {"start_h": a, "real": lowest(T, Y), "told": {}}
    for kind in g.KINDS:
        z = g.fly(kind, T[i], Y[i], t)
        if kind == "ksp":  # KSP draws the Moon on its own ellipse, and the ship's height is counted from that
            m0, u0 = g.moon(T[i])
            z[:, :3] += g.moon(t)[0] - np.array([g.kepler(g.GE, m0, u0, x - T[i])[0] for x in t])
        out["told"][kind] = lowest(t, z)
    return out


def draw(seed):
    """Random starts within NASA's uncertainty, through the flyby: a check of unsure()."""
    i, k = np.searchsorted(T, 99.2 * H), np.searchsorted(T, 143.9 * H)
    d = np.random.default_rng(seed).multivariate_normal(np.zeros(6), C[np.abs(CT - T[i]).argmin()], DRAWS // 4)
    base = g.fly("all worlds", T[i], Y[i], [T[k]])[0, :3]
    return [float(np.sum((g.fly("all worlds", T[i], Y[i] + x, [T[k]])[0, :3] - base)**2)) for x in d]


if __name__ == "__main__":
    starts = [a for lo, hi in QUIET for a in np.arange(lo, hi - ARC + .01, ARC)]
    with ProcessPoolExecutor(4) as pool:
        arcs = list(pool.map(arc, starts))
        grow = list(pool.map(growth, [QUIET[0], QUIET[2], QUIET[3]]))
        runs = sum(pool.map(draw, range(4)), [])
        by = flyby(99.2)
    table = {}
    for kind in g.KINDS:
        x = [a["km"][kind] for a in arcs]
        u = float(np.sqrt(np.mean([a["u_ours"]**2 for a in arcs]))), float(np.sqrt(np.mean([a["u_ref"]**2 for a in arcs])))
        p = precision(x)
        table[kind] = {"mean_miss_km": float(np.mean(x)), "least": min(x), "most": max(x), "precision": p, "u_ours": u[0], "u_ref": u[1],
                       "error_of": error_of(float(np.mean(x)), u[0], u[1], p["s"] if isinstance(p, dict) else p[0], len(x))}
    json.dump({"arcs": arcs, "table": table, "growth": grow, "flyby": by, "draws": {"n": len(runs), "u": float(np.sqrt(np.mean(runs))),
               "formula": unsure(np.searchsorted(T, 99.2 * H), [np.searchsorted(T, 143.9 * H)])[0][0]}, "pushes": quiet()}, sys.stdout, indent=1)
