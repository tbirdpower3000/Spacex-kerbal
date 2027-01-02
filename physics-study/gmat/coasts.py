"""Real coasts in a game with Principia, flown again by GMAT from the recorded start, with more and more of the Earth's gravity.
    GMAT=<its folder> python3 coasts.py <folder with the flight recordings> <work folder>       writes coasts.json there
The start is fitted to the first rows; nothing later is used. Only rows outside time warp count: in warp the recorder's place and clock don't
belong together. Places are seen from the turning Earth, so the game's zero of longitude does the lining up."""
import csv
import json
import os
import pathlib
import sys
from concurrent.futures import ThreadPoolExecutor

import numpy as np

import sky

EPOCH = 3647.5  # GMAT's day count for the game's time 0: 1 January 1951, as Principia has it for Real Solar System
RADIUS = 6371000.0  # m, the game's Earth: heights are counted from it
STEP = np.array([10, 10, 10, 0.01, 0.01, 0.01])
ROUNDED = 0.032  # m: what rounding to 0.1 m and 0.000001 degrees leaves, one standard deviation
# which recording, the start's rows, and the rows it is compared with (game time, s)
COASTS = {
    "46 h": ("19-11", 3300, 3340, 167910, 167945),
    "47.5 days": ("19-44", 7020, 7100, 4108100, 4108210),
    "19.3 days, after a warp": ("19-44", 4108100, 4108210, 5776730, 5776910),
    "11.8 h, after a warp": ("19-44", 5776730, 5776910, 5819150, 5819200),
}
LATER = ["Sun", "Luna"]
PULLS = {
    "one world": ({}, []),
    "our sums' pulls": ({"Earth": (2, 0)}, LATER),
    "to 10, zonal only": ({"Earth": (10, 0)}, LATER),
    "degree 2": ({"Earth": (2, 2)}, LATER),
    "degree 4": ({"Earth": (4, 4)}, LATER),
    "degree 8": ({"Earth": (8, 8)}, LATER),
    "degree 10": ({"Earth": (10, 10)}, LATER),
    "degree 10, no Moon or Sun": ({"Earth": (10, 10)}, []),
    "degree 20": ({"Earth": (20, 20)}, LATER),
}


def rows(folder, tag, a, b):
    """times and places, m, of the rows outside warp"""
    file = next(pathlib.Path(folder).glob(f"*_{tag}-*.csv"))
    r = [[float(x[k]) for k in ("ut", "t_s", "altitude_m", "lat", "lon")] for x in csv.DictReader(line for line in open(file) if line[0] != "#")]

    def plain(p, q):
        return q[0] - p[0] < 30 and abs((q[0] - p[0]) - (q[1] - p[1])) < 0.06

    good = np.array([q for p, q, n in zip(r, r[1:], r[2:]) if a <= q[0] <= b and plain(p, q) and plain(q, n)])
    d, lat, lon = RADIUS + good[:, 2], np.radians(good[:, 3]), np.radians(good[:, 4])
    return good[:, 0], np.stack([d * np.cos(lat) * np.cos(lon), d * np.cos(lat) * np.sin(lon), d * np.sin(lat)], 1)


def fly(work, t0, states, times, pulls):
    """where ships at these states (turning axes, m and m/s) are at these times"""
    names = [f"S{i}" for i in range(len(states))]
    setup, script, now = sky.axes(Fix=("Earth", "BodyFixed")) + sky.force("Low", "Earth", *pulls), [], float(t0)
    for n, s in zip(names, states):
        setup += sky.ship(n, "Fix")
        script += [f"{n}.TAIModJulian = {EPOCH + now / 86400!r}"] + [f"{n}.Fix.{a} = {float(x) / 1000!r}" for a, x in zip(sky.AXES, s)]
    for t in map(float, times):
        if t > now:
            script += [f"Propagate PLow({', '.join(names)}) {{S0.ElapsedSecs = {t - now!r}}}"]
        now = t
        script += ["Report O " + " ".join(f"{n}.Fix.{a}" for n in names for a in "XYZ")]
    return sky.run(work, setup, script).reshape(len(times), len(states), 3).transpose(1, 0, 2) * 1000


def slopes(work, t, s, pulls):
    p = fly(work, t[0], [s] + [s + np.eye(6)[i] * STEP[i] for i in range(6)], t, pulls)
    return p[0], np.array([p[i + 1] - p[0] for i in range(6)]).reshape(6, -1).T


def start(work, t, x, pulls):
    """the start that fits these rows best, in the turning axes, and its uncertainty in steps"""
    c = [np.polyfit(t - t[0], x[:, k], min(3, len(t) - 1)) for k in range(3)]
    s = np.array([p[-1] for p in c] + [p[-2] for p in c])
    for _ in range(4):
        p, j = slopes(work, t, s, pulls)
        s = s + np.linalg.lstsq(j, (x - p).ravel(), rcond=None)[0] * STEP
    return s, np.linalg.inv(j.T @ j) * ROUNDED**2


def coast(job):
    folder, work, name, pull = job
    tag, a, b, c, d = COASTS[name]
    (t, x), (u, y) = rows(folder, tag, a, b), rows(folder, tag, c, d)
    s, sure = start(work, t, x, PULLS[pull])
    there = fly(work, t[0], [s], u, PULLS[pull])[0]
    o = dict(coast=name, pulls=pull, rows=len(t), against=len(u), seconds=float(u.mean() - t[0]), miss=float(np.linalg.norm((y - there).mean(0))))
    if pull == "our sums' pulls":  # the same for every pull, and this one is quick
        far = slopes(work, np.r_[t[0], u[:1]], s, PULLS[pull])[1][3:]
        o["rounding"] = float(np.sqrt(np.trace(far @ sure @ far.T)))
    return o


def main(folder, work):
    pathlib.Path(work).mkdir(exist_ok=True)
    jobs = [(folder, work, name, pull) for name in COASTS for pull in PULLS]
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        out = list(pool.map(coast, jobs))
    (pathlib.Path(work) / "coasts.json").write_text(json.dumps(out, indent=1))
    for o in out:
        print(f"{o['coast']:24} {o['pulls']:26} {o['miss'] / 1000:10.2f} km off" + (f", {o['rounding'] / 1000:.2f} km from rounding" if "rounding" in o else ""))


if __name__ == "__main__":
    main(*sys.argv[1:])
