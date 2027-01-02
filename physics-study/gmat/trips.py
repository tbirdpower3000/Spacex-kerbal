"""The Moon trip autopilot's plans for a game where every world pulls, flown by GMAT in a fuller sky: each plan as it was made, with no correction.
    GMAT=<its folder> python3 trips.py <plans.exe> <work folder> [starts]       writes trips.json there. Needs Mono"""
import json
import os
import pathlib
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

import numpy as np

import sky

DAY0, APART = 21545.0, 29  # GMAT's day count: 1 January 2000, where the Earth's axis is the one the sums use. Days between two starts
AXES = sky.axes(Still=("Earth", "MJ2000Eq"), Lunar=("Luna", "MJ2000Eq"), Solar=("Sun", "MJ2000Eq"))
NEAR = 60000  # s from the Moon where GMAT counts from the Moon
PLANETS = ["Sun", "Luna", "Venus", "Mars", "Jupiter", "Saturn"]
SKIES = {  # near the Earth, near the Moon, and the others
    "the plan's own pulls": ({"Earth": (2, 0)}, {}, ["Sun", "Luna"]),
    "and the Earth's lumps": ({"Earth": (10, 10)}, {}, ["Sun", "Luna"]),
    "and the Moon's, and planets": ({"Earth": (10, 10)}, {"Luna": (10, 10)}, PLANETS),
}


def worlds(work, n):
    """where GMAT has the Moon and the Sun at each start, for plans.exe"""
    script = []
    for i in range(n):
        script += [f"S.TAIModJulian = {DAY0 + i * APART!r}"]
        for system, beside in (("Lunar", 2000), ("Solar", 2000000)):  # a ship that stands still, this many km north of the middle
            script += [f"S.{system}.{a} = {beside if a == 'Z' else 0}" for a in sky.AXES] + ["Report O " + " ".join(f"S.Still.{a}" for a in sky.AXES)]
    rows = (sky.run(work, AXES + sky.ship("S", "Still"), script) * 1000).reshape(n, 2, 6)
    rows[:, :, 2] -= [2e6, 2e9]
    (work / "worlds.txt").write_text("".join(" ".join(repr(float(x)) for x in [i * APART * 86400, *rows[i].ravel()]) + "\n" for i in range(n)))


def trip(job):
    f, name = job
    earth, moon, others = SKIES[name]
    setup = AXES + sky.ship("S", "Still") + sky.force("Earth", "Earth", earth, others) + sky.force("Luna", "Luna", moon, ["Earth"] + others)
    setup += ["Create ImpulsiveBurn B", "B.CoordinateSystem = Still"] + [f"B.Element{i + 1} = {c / 1000!r}" for i, c in enumerate(f["change"])]
    script = [f"S.TAIModJulian = {DAY0 + f['t'] / 86400!r}"] + [f"S.Still.{a} = {x / 1000!r}" for a, x in zip(sky.AXES, f["from"])]
    flying, (here, there, seen) = f["arrive"] - f["at"], ("Luna", "Earth", "Still") if f["home"] else ("Earth", "Luna", "Lunar")
    first = NEAR if f["home"] else flying - NEAR
    script += [f"Propagate P{here}(S) {{S.ElapsedSecs = {f['at'] - f['t']!r}}}", "Maneuver B(S)", f"Propagate P{here}(S) {{S.ElapsedSecs = {first!r}}}"]
    script += [f"Propagate P{there}(S) {{S.ElapsedSecs = {flying - first!r}}}", "Report O " + " ".join(f"S.{seen}.{a}" for a in sky.AXES) + f" S.{there}.RadPer"]
    o = dict(start=f["start"], home=f["home"], sky=name, wait=f["at"] - f["t"])
    try:
        r = sky.run(f["work"], setup, script)[0] * 1000
    except RuntimeError:
        return {**o, "failed": True}
    return {**o, "low": float(r[6] - np.linalg.norm(f["low"][:3])), "place": float(np.linalg.norm(r[:3] - f["low"][:3]))}


def main(program, work, starts="20"):
    work = pathlib.Path(work).resolve()
    work.mkdir(exist_ok=True)
    worlds(work, int(starts))
    cores = os.cpu_count()
    with ThreadPoolExecutor(cores) as pool:
        said = pool.map(lambda k: subprocess.run(["mono", program, work / "worlds.txt", str(k), str(cores)], capture_output=True, text=True, check=True).stdout, range(cores))
        plans = [{**json.loads(line), "work": str(work)} for s in said for line in s.splitlines()]
        out = list(pool.map(trip, [(f, name) for name in SKIES for f in plans]))
    (work / "trips.json").write_text(json.dumps(out, indent=1))
    for home in (False, True):
        for name in SKIES:
            for text, least, most in (("waits under 6 h", 0, 21600), ("longer waits", 21600, 1e99)):
                g = [o for o in out if o["home"] == home and o["sky"] == name and least <= o["wait"] < most]
                low = np.array([o["low"] for o in g if "low" in o]) / 1000
                print(f"{'home' if home else 'out':5}{name:28}{text:16}{len(g):3} plans, {sum('failed' in o for o in g)} without an answer. Low point off by {low.mean():.1f} +- {low.std(ddof=1):.1f} km, at most {abs(low).max():.1f}")


if __name__ == "__main__":
    main(*sys.argv[1:])
