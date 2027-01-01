"""Drag on Starship's way home: what the autopilot expected against what the flight recorder saw.
python drag.py add <recording.csv> <KSP.log> <from hh:mm:ss> <to hh:mm:ss> <flight id> [stop below, m] [size] [new]   writes ../library/drag/<flight id>.csv
python drag.py test                                                                                     checks the sums
expected: the autopilot's own drag table (Home.Drag in starship-mod/src/autopilot/Home.cs) at the recorded air pressure, Mach number and mass,
          with the nose angle from its "way home" log lines. This is what its path to the tower is planned with before it has felt any air.
          Builds up to hud-21 use that table alone. From hud-22 on they multiply it by Home.Fast and Home.Thin: say "new" for such a flight.
actual:   how fast the recording slows down, with gravity taken out. Both in g.
autopilot: the correction the autopilot had worked out for itself at that moment (its log's "drag x"); it starts at 0.15 kPa.
Size: 1, or 1.34 for a V4, by which the autopilot scales the table for the longer ship.
Stop below: from there the ship no longer flew belly first, so the expected figure means nothing."""

import csv
import math
import pathlib
import re
import sys
import numpy as np

H = pathlib.Path(__file__).resolve().parent.parent
G0 = 9.80665
EARTH = 6371e3
TOP = 110e3  # m, where we start: above it the air is too thin to measure
SIDE = 4  # readings on each side that the slope of the speed is fitted to
COLS = ("to_ground_s", "altitude_m", "speed_ms", "mach", "air_kpa", "expected_g", "actual_g", "autopilot_x")
NEW = ("1 + (M - 5) * .0833", "1.417 + (M - 10) * .0208", "1.5 + (M - 14) * .0076", "1 + .2 * l * l", "1.2 - (l + 1) * .8", "2 - (l + 2) * .5")
LINE = re.compile(
    r"\[LOG (\d+):(\d+):([\d.]+)\] \[StarshipAutopilot\] way home: (\d+) m, (\d+) m/s, "
    r"miss -?\d+ m, nose (-?[\d.]+) roll -?\d+ deg, drag x([\d.]+)"
)


def side_on(mach):
    """drag area lying flat across the air, m2: Home.Drag's figures"""
    steps = ((0.75, 225, 0, 0), (0.9, 225, 600, 0.75), (1.1, 315, 650, 0.9), (1.4, 445, -170, 1.1), (2, 394, -230, 1.4))
    return next((a + b * (mach - c) for top, a, b, c in steps if mach < top), 256)


def area(angle, mach):
    return side_on(mach) * (1 - 0.95 * math.cos(math.radians(angle)) ** 2)


def fast(mach):
    """how much harder the air brakes above Mach 5: Home.Fast, from build hud-22 on"""
    steps = ((5, 1, 0, 0), (10, 1, 0.0833, 5), (14, 1.417, 0.0208, 10), (25, 1.5, 0.0076, 14))
    return next((a + b * (mach - c) for top, a, b, c in steps if mach < top), 1.583)


def thin(x):
    """and in very thin air, x = density times speed: Home.Thin, from build hud-22 on"""
    k = math.log10(max(1e-4, x))
    return 1 if k > 0 else 1 + 0.2 * k * k if k > -1 else 1.2 - (k + 1) * 0.8 if k > -2 else 2 - (k + 2) * 0.5


def lean(speed, more):
    """nose angle off the airflow, degrees: Home.Lean"""
    return 90 - (25 - more) * min(1, max(0, (speed - 450) / 750))


def seconds(clock):
    h, m, s = clock.split(":")
    return int(h) * 3600 + int(m) * 60 + float(s)


def notes(log, start, end):
    """height, speed, steering and drag correction of each "way home" line"""
    R = []
    for line in open(log, errors="replace"):
        m = LINE.search(line)
        if m and start <= seconds(":".join(m.groups()[:3])) <= end:
            R.append([float(x) for x in m.groups()[3:]])
    return np.array(R)


def slowing(t, v, h, climb, i):
    """g of slowing at reading i, without gravity's part"""
    s = slice(max(0, i - SIDE), i + SIDE + 1)
    pull = G0 * (EARTH / (EARTH + h[i])) ** 2 * climb[i] / v[i]
    return -(np.polyfit(t[s] - t[i], v[s], 1)[0] + pull) / G0


def work(rows, said, stop=0, size=1, new=False):
    t, h, v, c, q, M, m = (np.array([float(r[k]) for r in rows]) for k in ("t_s", "altitude_m", "speed_ms", "climb_ms", "air_kpa", "mach", "mass_t"))
    O = []
    high = np.flatnonzero(h >= TOP)  # a recording that starts at the pad passes through the air on the way up too
    for i in range(high[-1] + 1 if len(high) else 0, len(t) - SIDE):
        if h[i] < stop:
            break
        near = said[np.argmin(abs(said[:, 0] - h[i]) + 5 * abs(said[:, 1] - v[i]))]
        expect = size * q[i] * area(lean(v[i], near[2]), M[i]) / m[i] / G0
        if new:
            expect *= fast(M[i]) * thin(2000 * q[i] / v[i])  # air_kpa is half the density times the speed squared
        O.append([t[-1] - t[i], h[i], v[i], M[i], q[i], expect, slowing(t, v, h, c, i), near[3] / size])
    return O


def add(recording, log, start, end, name, stop=0, size=1, table=""):
    O = work(list(csv.DictReader(open(recording))), notes(log, seconds(start), seconds(end)), float(stop), float(size), table == "new")
    (H / "library/drag").mkdir(exist_ok=True)
    with open(H / f"library/drag/{name}.csv", "w", newline="") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(COLS)
        w.writerows([f"{a:.1f}", f"{b:.0f}", f"{c:.1f}", f"{d:.2f}", f"{e:.3f}", f"{x:.4f}", f"{y:.4f}", f"{z:.2f}"] for a, b, c, d, e, x, y, z in O)
    return O


def load(name):
    return [{k: float(x) for k, x in r.items()} for r in csv.DictReader(open(H / f"library/drag/{name}.csv"))]


def at_heights(name, heights):
    """the first time the ship comes down through each height"""
    R = load(name)
    return {h: r for h in heights if (r := next((r for r in R if r["altitude_m"] < h), None))}


def test():
    """a made-up fall whose real drag is twice the autopilot's figure must come out as twice"""
    rows, t, v, h, climb, q, mass = [], 0.0, 6000.0, 60e3, -50.0, 5.0, 150.0
    for _ in range(200):
        rows.append(dict(t_s=t, altitude_m=h, speed_ms=v, climb_ms=climb, air_kpa=q, mach=20, mass_t=mass))
        g = G0 * (EARTH / (EARTH + h)) ** 2
        v += 0.5 * (-2 * q * area(lean(v, -8), 20) / mass - g * climb / v)
        h += 0.5 * climb
        t += 0.5
    O = work(rows, np.array([[60e3, 6000, -8, 1.5]]))
    assert all(abs(o[6] / o[5] - 2) < 0.01 for o in O[SIDE:]), O[SIDE]
    N = work(rows, np.array([[60e3, 6000, -8, 1.5]]), new=True)
    o, n = O[50], N[50]
    assert abs(n[5] / o[5] - fast(20) * thin(2000 * n[4] / n[2])) < 1e-9 and abs(fast(20) - 1.5456) < 1e-4 and abs(thin(0.01) - 2) < 1e-9
    source = (H.parent / "starship-mod/src/autopilot/Home.cs").read_text()
    for part in ("M < .75 ? 225", "225 + (M - .75) * 600", "315 + (M - .9) * 650", "445 - (M - 1.1) * 170", "394 - (M - 1.4) * 230", "(1 - .95 * c * c)", *NEW):
        if part not in source:
            print("note: Home.Drag has changed since these flights, so new flights need new figures here:", part)
    print("ALL AS EXPECTED")


if __name__ == "__main__":
    c = sys.argv[1:]
    if c[:1] == ["test"]:
        test()
    elif c[:1] == ["add"]:
        print(len(add(*c[1:])), "readings")
    else:
        print(__doc__)
