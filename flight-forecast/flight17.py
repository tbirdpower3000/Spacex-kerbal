"""Predicts SpaceX's Flight 17, the sixth V3, before it flies.   python flight17.py [date]   -> flight17.json

scorecard.py showed what works for a rocket that has flown before: start from the last real flight's own numbers and let the simulation add
only what changes. Flight 17 is a V3 like Flight 16, with Starlink satellites again, so little changes: the cargo isn't published and is drawn
between 34 and 46 t (Flights 13 to 16 carried 34 to 44 t). It is the first from Florida, and no flight plan has been published.
Likely range: how far this method missed Flights 14 to 16, each predicted from the flights before it, widened because those are only three.
Wide range: as far as it missed Flight 13, the one after V3's first flight, when much had changed."""

import datetime
import json
import pathlib
import sys

import numpy as np

import forecast as f
import model as m
import scorecard as s

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE / "flight17.json"
STUDENT = {1: 3.08, 2: 1.89, 3: 1.64}  # how many typical misses hold 8 of 10, when there are only this many misses to learn from
CARGO = (34, 40, 46)
ONCE = ("back_t", "light_t", "catch_t")  # read on Flight 16 only: they get the range of the booster's highest point, in s


def misses(lessons, real):
    out = {}
    for n in (13, 14, 15, 16):
        near = s.anchored(lessons, real, n, "V3", m.CARGO[n])
        for k in near:
            if real[n].get(k) is not None:
                out.setdefault(k, {})[n] = real[n][k] - near[k]
    return out


def likely(miss, before, floor):
    """half of the range that should hold 8 of 10, from the misses of the flights before this one"""
    x = [v for n, v in miss.items() if 13 < n < before]
    return max(STUDENT[len(x)] * float(np.sqrt(np.mean(np.square(x)))), floor)


def test(miss):
    """the same kind of range, checked on Flights 15 and 16 with only the misses known before each"""
    out = {}
    for n in (15, 16):
        mine = {k: x for k, x in miss.items() if n in x and 14 in x}
        out[n] = [sum(abs(x[n]) <= likely(x, n, 0.5 * 10 ** -f.ITEMS[k][2]) for k, x in mine.items()), len(mine)]
    return out


def predict(lessons, real, miss):
    near = {c: s.anchored(lessons, real, 17, "V3", c) for c in CARGO}
    out = {}
    for k, (name, unit, places) in f.ITEMS.items():
        mid = near[40].get(k, real[16].get(k))  # the ship's way home isn't simulated: as Flight 16
        spread = abs(near[46].get(k, mid) - near[34].get(k, mid)) / 2
        x = miss["apo_t"] if k in ONCE else miss.get(k)
        if x:
            half, wide = likely(x, 17, 10.0**-places), abs(x[13])
        else:
            half = abs(real[16][k] - real[12][k]) + 1
            wide = 2 * half
        half = float(np.hypot(half, spread))
        wide = max(wide, 1.5 * half)
        out[k] = dict(name=name, unit=unit, low=mid - half, middle=mid, high=mid + half, wide_low=max(0, mid - wide), wide_high=mid + wide)
        out[k].update({w: round(float(out[k][w]), places) for w in ("low", "middle", "high", "wide_low", "wide_high")})
    return out


def track(n, grid):
    """speed and height of a real launch on a grid of seconds, the booster's until it lets go and then the ship's"""
    rows = f.launch_rows(n, 1)
    t, v, h = np.array(rows, float).T
    return np.interp(grid, t, v), np.interp(grid, t, h)


def bands():
    grid = np.arange(0, 556, 5.0)
    flown = {n: track(n, grid) for n in (13, 14, 15, 16)}
    out = []
    for i in (0, 1):
        step = np.sqrt(np.mean([(flown[n][i] - flown[n - 1][i]) ** 2 for n in (14, 15, 16)], axis=0))
        half, mid = STUDENT[3] * step, flown[16][i]
        out.append([np.round(np.maximum(x, 0), 2).tolist() for x in (mid - half, mid, mid + half)])
    return dict(t=grid.tolist(), speed_kmh=out[0], height_km=out[1])


def main(day):
    if OUT.exists():
        sys.exit("flight17.json is already there. A forecast is made once: delete it yourself if Flight 17 hasn't flown and its plan has changed.")
    lessons = {n: m.learn(n, "V2" if n == 11 else "V3") for n in (11, *s.FLIGHTS)}
    real = {n: dict(f.measured(n), **f.SEEN.get(n, {})) for n in lessons}
    miss = misses(lessons, real)
    out = dict(made=day, flight="Flight 17", prediction=predict(lessons, real, miss), bands=bands(), test=test(miss))
    OUT.write_text(json.dumps(out, indent=1))
    for p in out["prediction"].values():
        print(f"{p['name']:50s} {p['middle']:>8} {p['unit']:5s} {p['low']:>8} to {p['high']:<8} wide {p['wide_low']:>8} to {p['wide_high']}")
    print("range tested on Flights 15 and 16:", out["test"])


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else datetime.date.today().isoformat())
