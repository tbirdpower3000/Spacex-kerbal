"""Webcast readings for uncertainty.py, cut and smoothed the same way as measure.py does."""

import csv
import math
import pathlib
import numpy as np

S = pathlib.Path(__file__).resolve().parents[2]


def read(f, stage, strict=True):
    return np.array(
        [
            (float(r["t_s"]), float(r["speed_kmh"]), float(r["alt_km"]))
            for r in csv.DictReader(open(S / f"starship-sim/data/flight{f}.csv"))
            if r["stage"] == stage and r["speed_kmh"] and r["alt_km"] and (not strict or r["provenance"] == "speed:read;alt:read")
        ]
    ).T


def speed(f):
    t, v, h = read(f, "booster")
    return t, v


def height(f):
    t, v, h = read(f, "booster")
    return t, h


def entry(f):  # seconds from the first reading below 100 km
    t, v, h = read(f, "ship")
    t0 = t[(t > {12: 2400, 16: 79000}[f]) & (h < 100)][0]
    t, v, h = read(f, "ship", False)
    k = t >= t0
    return t[k] - t0, v[k], h[k]


def fall(f):
    t, v, h = entry(f)
    return (t, v), (t, h)


def at40(f, n):  # speed m/s, altitude m, angle in degrees 40 s in, from readings within n seconds
    t, v, h = entry(f)
    k = abs(t - 40) <= n
    c = np.polyfit(t[k] - 40, h[k] * 1e3, 2)
    s = np.polyfit(t[k] - 40, v[k] / 3.6, 2)[2]
    return s, c[2], math.degrees(math.asin(c[1] / s))


def start_angles(f):
    return [at40(f, n)[2] for n in range(20, 41, 4)]


def start(f):
    return (*at40(f, 40), float(np.std(start_angles(f), ddof=1)))
