"""Two kinds of gravity for a ship between the Earth and the Moon, in Python. Kilometres, seconds, J2000 axes, seen from the Earth.
"ksp": one world pulls at a time, and the Moon keeps the ellipse it is on at the start (the best KSP could do: in the game its place is less exact).
"ksp, real Moon": one world at a time, but the Moon is where it really is.
"all worlds": Earth (flattened, J2), Moon, Sun, Venus and Jupiter pull at once, the kind of gravity Principia has. Our own sum, not Principia's code."""
from functools import lru_cache
import numpy as np
from jplephem.spk import SPK
from naif_de440 import de440
from scipy.integrate import solve_ivp
from scipy.interpolate import CubicHermiteSpline, CubicSpline

GE, GM, GS, GV, GJ = 398600.4418, 4902.800118, 1.32712440041e11, 324858.592, 1.26712764e8  # km3/s2, JPL DE440
J2, RE, RM = 1.08262668e-3, 6378.137, 1737.4
EDGE = 66100.0  # km, where KSP's Moon takes over (Real Solar System; a (m/M)^0.4)
TDB = 69.184  # s, ahead of UTC in 2026
T0 = 2461132.5  # JD of 2026-04-02 00:00 UTC
KINDS = ("ksp", "ksp, real Moon", "all worlds")


@lru_cache(None)
def sky():
    k = SPK.open(de440)
    t = np.arange(-3600, 11 * 86400, 900.0)
    f = (t + TDB) / 86400
    er, ev = k[3, 399].compute_and_differentiate(T0, f)
    mr, mv = k[3, 301].compute_and_differentiate(T0, f)
    base = k[0, 3].compute(T0, f) + er
    return (CubicHermiteSpline(t, (mr - er).T, (mv - ev).T / 86400),
            [(g, CubicSpline(t[::8], (k[0, n].compute(T0, f) - base).T[::8])) for g, n in ((GS, 10), (GV, 2), (GJ, 5))])


def moon(t):
    m = sky()[0]
    return m(t), m(t, 1)


def kepler(mu, r, v, t):
    """Where a two-body orbit leads, by universal variables."""
    r0, vr = np.linalg.norm(r), r @ v / np.linalg.norm(r)
    al, q = 2 / r0 - v @ v / mu, np.sqrt(mu)
    x = q * abs(al) * t if al > 0 else q * t / r0
    for _ in range(200):
        z = al * x * x
        if z > 1e-7:
            s = np.sqrt(z); c, d = (1 - np.cos(s)) / z, (s - np.sin(s)) / s**3
        elif z < -1e-7:
            s = np.sqrt(-z); c, d = (np.cosh(s) - 1) / -z, (np.sinh(s) - s) / s**3
        else:
            c, d = .5 - z / 24, 1 / 6 - z / 120
        f = r0 * vr / q * x * x * c + (1 - al * r0) * x**3 * d + r0 * x - q * t
        g = r0 * vr / q * x * (1 - z * d) + (1 - al * r0) * x * x * c + r0
        x -= f / g
        if abs(f / g) < 1e-10 * max(1, abs(x)):
            break
    f, g = 1 - x * x / r0 * c, t - x**3 * d / q
    p = f * r + g * v
    n = np.linalg.norm(p)
    return p, q / (n * r0) * (al * x**3 * d - x) * r + (1 - x * x / n * c) * v


def pull(t, y):
    r = y[:3]
    d = np.sqrt(r @ r)
    k, q = 1.5 * J2 * GE * RE**2 / d**5, 5 * r[2]**2 / d**2
    a = -GE * r / d**3 + k * r * np.array([q - 1, q - 1, q - 3])
    m, far = sky()
    for g, w in [(GM, m(t))] + [(g, w(t)) for g, w in far]:
        b = w - r
        a = a + g * (b / (b @ b)**1.5 - w / (w @ w)**1.5)
    return np.concatenate([y[3:], a])


def fly(kind, t0, y0, times):
    """The ship's place and speed at these moments (rising, s)."""
    times = np.asarray(times, float)
    if kind == "all worlds":
        return solve_ivp(pull, (t0, times[-1]), y0, t_eval=times, method="DOP853", rtol=1e-11, atol=1e-8).y.T
    m0, u0 = moon(t0)
    where = moon if kind == "ksp, real Moon" else lambda t: kepler(GE, m0, u0, t - t0)
    out, t, y = [], t0, np.array(y0, float)
    at = np.linalg.norm(y[:3] - m0) < EDGE
    while len(out) < len(times):
        # as far as the next change of worlds, in steps of 300 s, then halved down to a millisecond
        start = np.concatenate(where(t)) if at else np.zeros(6)
        x = y - start

        def go(s):
            r, v = kepler(GM if at else GE, x[:3], x[3:], s - t)
            w = np.concatenate(where(s))
            z = np.concatenate([r, v]) + (w if at else 0)
            return z, np.linalg.norm(z[:3] - w[:3]) < EDGE
        a, change = t, None
        while a < times[-1]:
            b = min(a + 300, times[-1])
            if go(b)[1] != at:
                lo, hi = a, b
                while hi - lo > 1e-3:
                    mid = (lo + hi) / 2
                    lo, hi = (lo, mid) if go(mid)[1] != at else (mid, hi)
                change = hi
                break
            a = b
        end = change if change is not None else times[-1] + 1
        while len(out) < len(times) and times[len(out)] < end:
            out.append(go(times[len(out)])[0])
        if change is not None:
            y, at = go(change)
            t = change
    return np.array(out)
