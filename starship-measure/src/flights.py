"""Scores the flights the game recorded.   python flights.py <KSP folder>/GameData/StarshipMeasure/PluginData
Accuracy: each real-Earth climb against Flight 16. Precision: how much climbs of the same craft on the same planet differ (needs 3)."""

import collections
import csv
import math
import pathlib
import sys
import numpy as np

H = pathlib.Path(__file__).resolve().parent.parent
MARK = (30, 60, 90, 120, 300, 450)


def climb(p):
    """seconds, km/h, km of a recording that starts near the pad; None for anything else"""
    R = list(csv.DictReader(open(p)))
    if len(R) < 20 or float(R[0]["t_s"]) > 15 or R[0]["role"] not in ("stack", "ship"):
        return None
    a = np.array([(float(r["t_s"]), float(r["speed_ms"]) * 3.6, float(r["altitude_m"]) / 1e3) for r in R])
    return p.stem.split("_", 2)[2], R[0]["world"], a.T


def at(a, m):
    return (np.interp(m, a[0], a[1]), np.interp(m, a[0], a[2])) if a[0][0] <= m <= a[0][-1] and abs(a[0] - m).min() < 3 else None


def against(a, ref):
    row = []
    for m in MARK:
        x, r = at(a, m), at(ref, m)
        if x and r:
            row.append(f"T+{m} {x[0]-r[0]:+.0f} km/h {x[1]-r[1]:+.1f} km")
    return row


def main(folder):
    folder = pathlib.Path(folder)
    ref = np.array([[float(x) for x in l.split(",")[::1] if x not in ("ship",)] for l in open(folder / "flight16.csv") if ",ship," in l]).T
    sets = collections.defaultdict(list)
    lines = []
    for p in sorted((folder / "flights").glob("*.csv")):
        c = climb(p)
        if not c:
            continue
        craft, world, a = c
        sets[craft, world].append(a)
        row = against(a, ref) if world == "Earth" else []
        lines.append(f"{p.stem}: " + ("against Flight 16: " + ", ".join(row) if row else f"{world}, no real flight to compare"))
    for (craft, world), L in sets.items():
        for m in MARK:
            x = [y for y in (at(a, m) for a in L) if y]
            if len(x) >= 3:
                s = np.std(x, axis=0, ddof=1)
                lines.append(f"precision of {craft} on {world} at T+{m}: {s[0]:.0f} km/h and {s[1]:.2f} km between {len(x)} flights")
        if len(L) < 3:
            lines.append(f"precision of {craft} on {world}: needs 3 climbs, has {len(L)}")
    return lines


if __name__ == "__main__":
    if sys.argv[1] == "test":  # three made-up flights around a known answer
        import tempfile
        import shutil

        T = pathlib.Path(tempfile.mkdtemp())
        (T / "flights").mkdir()
        shutil.copy(H / "GameData/StarshipMeasure/PluginData/flight16.csv", T)
        K = list(csv.DictReader(open(H / "data/ksp-earth-1.csv")))
        for i, d in enumerate((-10, 0, 10)):
            (T / f"flights/2026-01-0{i+1}_00-00-00_Test.csv").write_text(
                "t_s,world,role,speed_ms,altitude_m\n" + "".join(f"{r['t_s']},Earth,stack,{float(r['speed_ms'])+d},{r['altitude_m']}\n" for r in K)
            )
        o = main(T)
        print("\n".join(o))
        assert "T+60 +114 km/h +3.1 km" in o[1] and any("T+60: 36 km/h and 0.00 km between 3" in l for l in o), "WRONG"
        print("ALL AS EXPECTED")
        shutil.rmtree(T)
    else:
        print("\n".join(main(sys.argv[1])) or "no climbs recorded yet")
