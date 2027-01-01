"""Where the moon, the sun and a second moon really are, as tables for NBody.cs. Writes moon.txt (real Earth) and mun.txt (Kerbin).
Real Earth: NASA/JPL's DE440, seconds from 2027-01-01 00:00 TDB, axes J2000. Kerbin: KSP's start figures, then every world pulls every other.
Columns: t, moon x y z vx vy vz, sun x y z, second moon x y z. Metres, seconds, seen from the planet."""
import sys
import numpy as np
from jplephem.spk import SPK
from naif_de440 import de440

DAYS = 140
JD0 = 2461406.5  # 2027-01-01


def real(out, JD0=JD0, DAYS=DAYS):
    k = SPK.open(de440)
    t = np.arange(0, DAYS * 86400 + 1, 3600.0)
    jd, f = JD0, t / 86400
    er, ev = k[3, 399].compute_and_differentiate(jd, f)
    mr, mv = k[3, 301].compute_and_differentiate(jd, f)
    sun = k[0, 10].compute(jd, f) - k[0, 3].compute(jd, f) - er
    np.savetxt(out, np.column_stack([t, ((mr - er) * 1e3).T, ((mv - ev) / 86.4).T, (sun * 1e3).T, np.full((len(t), 3), 1e20)]), fmt="%.12g")


# KSP's own figures: pull (m3/s2), then the orbit round the parent
KERBOL, KERBIN, MUN, MINMUS = 1.1723328e18, 3.5316e12, 6.5138398e10, 1.7658e9


def kerbin(out):
    gm = np.array([KERBOL, KERBIN, MUN, MINMUS])
    r, v = np.zeros((4, 3)), np.zeros((4, 3))
    r[1, 0], v[1, 1] = 13599840256.0, np.sqrt(KERBOL / 13599840256.0)
    for i, a, tilt, at in ((2, 1.2e7, 0, 1.7), (3, 4.7e7, 6, .9)):
        x, y = np.array([np.cos(at), np.sin(at), 0]), np.array([-np.sin(at), np.cos(at), 0])
        y = y * np.cos(np.radians(tilt)) + np.array([0, 0, np.sin(np.radians(tilt))])
        r[i], v[i] = r[1] + a * x, v[1] + y * np.sqrt(KERBIN / a)

    def g(r):
        d = r[None] - r[:, None]
        q = np.sum(d * d, 2) + np.eye(4)
        return np.sum(d * (gm[None, :, None] / q[..., None] ** 1.5), 1)
    h, rows = 100.0, []
    for i in range(int(DAYS * 86400 / h) + 1):
        if i % 3 == 0:
            rows.append(np.concatenate([[i * h], r[2] - r[1], v[2] - v[1], r[0] - r[1], r[3] - r[1]]))
        a = g(r); r2 = r + v * h / 2; v2 = v + a * h / 2; b = g(r2)
        r3 = r + v2 * h / 2; v3 = v + b * h / 2; c = g(r3); r4 = r + v3 * h; v4 = v + c * h; d = g(r4)
        r, v = r + (v + 2 * v2 + 2 * v3 + v4) * h / 6, v + (a + 2 * b + 2 * c + d) * h / 6
    np.savetxt(out, np.array(rows), fmt="%.12g")


if __name__ == "__main__":
    if "artemis" in sys.argv:  # seconds from 2026-04-02 00:00 UTC, for Check.cs
        real(sys.argv[1] + "/moon-artemis.txt", 2461132.5 + 69.184 / 86400, 12)
        sys.exit()
    real(sys.argv[1] + "/moon.txt")
    kerbin(sys.argv[1] + "/mun.txt")
