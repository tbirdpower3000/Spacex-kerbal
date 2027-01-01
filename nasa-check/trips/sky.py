"""The autopilot's trips to the real Moon, flown by GMAT in the real sky: the Earth and the Moon pull at once, then also the Sun, then also
the Earth's bulge. The autopilot lets one world pull at a time, as KSP does. This shows how far that is from the real thing.
    GMAT=<its folder> python3 sky.py <cases.exe> <folder>       writes sky.json. Needs Mono"""

import json
import math
import pathlib
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

from fly import AXES, places, run

DAY0 = 31408.0  # GMAT's own day count: 2 January 2027, noon
DAYS, APART = 40, 9  # starts, and days between them: a year, and every part of the Moon's month
PULLS = {"both worlds": (0, ["Luna"]), "and the Sun": (0, ["Luna", "Sun"]), "and the Earth's bulge": (20, ["Luna", "Sun"])}
NEAR = 60000  # s before the lowest point, where GMAT goes over to sums centred on the Moon


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def unit(a):
    n = math.sqrt(dot(a, a))
    return [x / n for x in a]


def head(out):
    text = ["Create CoordinateSystem Still", "Still.Origin = Earth", "Still.Axes = MJ2000Eq", "Create CoordinateSystem Lunar", "Lunar.Origin = Luna", "Lunar.Axes = MJ2000Eq"]
    text += ["Create Spacecraft S", "S.DateFormat = TAIModJulian", f"S.Epoch = '{DAY0}'", "S.CoordinateSystem = Still"]
    text += ["Create ReportFile O", f"O.Filename = '{out}'", "O.WriteHeaders = false", "O.Precision = 16", "O.ColumnWidth = 26"]
    text += ["Create ImpulsiveBurn B", "B.CoordinateSystem = Still", "Create DifferentialCorrector D", "D.ShowProgress = false", "D.MaximumIterations = 40"]
    return text


def force(name, center, degree, points):
    text = [f"Create ForceModel F{name}", f"F{name}.CentralBody = {center}"]
    if degree and center == "Earth":
        text += [f"F{name}.PrimaryBodies = {{Earth}}", f"F{name}.GravityField.Earth.Degree = {degree}", f"F{name}.GravityField.Earth.Order = {degree}"]
        text += [f"F{name}.GravityField.Earth.PotentialFile = 'JGM2.cof'", f"F{name}.PointMasses = {{{', '.join(points)}}}"]
    else:
        text += [f"F{name}.PrimaryBodies = {{}}", f"F{name}.PointMasses = {{{', '.join(['Earth'] + points)}}}"]
    text += [f"F{name}.Drag = None", f"F{name}.SRP = Off", f"F{name}.ErrorControl = RSSStep", f"Create Propagator P{name}", f"P{name}.FM = F{name}"]
    return text + [f"P{name}.Type = RungeKutta89", f"P{name}.InitialStepSize = 10", f"P{name}.Accuracy = 1e-12", f"P{name}.MinStep = 0", f"P{name}.MaxStep = 20000", f"P{name}.MaxStepAttempts = 100"]


def moons(work, when):
    """where GMAT's tables have the Moon at these times (s from the first day), as lines for cases.exe"""
    text = head(work / "moons.txt") + ["BeginMissionSequence"]
    for t in when:  # a ship 2,000 km above the Moon's middle, standing still beside it
        text += [f"S.TAIModJulian = {DAY0 + t / 86400!r}"] + [f"S.Lunar.{a} = {2000 if a == 'Z' else 0}" for a in AXES] + [f"Report O {places('S', 'Still')}"]
    rows, _ = run(work, "moons", text)
    lines = [" ".join(repr(x) for x in [i * APART * 86400.0, when[i], r[0], r[1], r[2] - 2e6, *r[3:]]) for i, r in enumerate(rows)]
    (work / "moons-at.txt").write_text("\n".join(lines) + "\n")


def plans(program, work):
    """The autopilot's plans. It lets the Moon run on a fixed oval, which the real one leaves by thousands of km in a week, so the oval is
    laid through the Moon's real place at the arrival. That time follows from the plan: three rounds"""
    when = [i * APART * 86400.0 for i in range(DAYS)]
    for _ in range(4):
        moons(work, when)
        subprocess.run(["mono", program, str(DAYS), work, work / "moons-at.txt"], check=True)
        flights = [json.loads(line) for line in open(work / "sky.jsonl")]
        before = list(when)
        for f in flights:
            when[f["trip"]] = f["t"] + f["coast"] + f["seconds"]
    good = [f for f in flights if abs(when[f["trip"]] - before[f["trip"]]) < 7200]
    print(len(flights), "plans,", len(good), "with the Moon right")
    return good


def aim(f):
    """the point beside the Moon the plan aims at, in the axes GMAT calls BdotT and BdotR, km"""
    mu, s = 4.9028e12, f["legs"][1]["cuts"][-1]["s"]
    r, v = s[:3], s[3:]
    h, far = cross(r, v), math.sqrt(dot(r, r))
    e = [a / mu - b / far for a, b in zip(cross(v, h), r)]
    k = math.sqrt(dot(e, e))
    side = unit(cross(h, e))
    go = unit([a / k + b * math.sqrt(1 - 1 / k**2) for a, b in zip(unit(e), side)])
    b = [x / math.sqrt(dot(v, v) - 2 * mu / far) for x in cross(go, h)]
    t = unit(cross(go, [0, 0, 1]))
    return dot(b, t) / 1000, dot(b, cross(go, t)) / 1000


def trip(f):
    """the plan's own burn in this sky, then the burn GMAT needs to pass the Moon where the plan wanted"""
    start = [f"S.TAIModJulian = {DAY0 + f['t'] / 86400!r}"] + [f"S.Still.{a} = {x / 1000!r}" for a, x in zip(AXES, f["start"])]
    start += [f"Propagate PE(S) {{S.ElapsedSecs = {f['coast']!r}}}"]
    go = [f"Propagate PE(S) {{S.ElapsedSecs = {f['seconds'] - NEAR!r}}}", "Propagate PM(S) {S.Luna.Periapsis, S.ElapsedSecs = 250000}"]
    say = "B.Element1 B.Element2 B.Element3 S.Luna.RMAG S.Lunar.BdotT S.Lunar.BdotR S.TAIModJulian S.Lunar.VMAG"
    t, r = aim(f)
    burn = [x / 1000 for x in f["burn"]]
    text = start + [f"B.Element{i + 1} = {x!r}" for i, x in enumerate(burn)] + ["Maneuver B(S)"] + go + [f"Report O {say}"]
    for step in (burn, ["B.Element1", "B.Element2", "B.Element3"]):  # first beside the Moon as planned, then from there at the right height
        text += start + ["Target D {SolveMode = Solve, ExitMode = SaveAndContinue}"]
        text += [f"Vary D(B.Element{i + 1} = {x}, {{Perturbation = 1e-6, MaxStep = 0.02}})" for i, x in enumerate(step)] + ["Maneuver B(S)"] + go
        first = f"S.Lunar.BdotT = {t!r}" if step is burn else f"S.Luna.RMAG = {1837.1}"
        text += [f"Achieve D({first}, {{Tolerance = 0.1}})", f"Achieve D(S.Lunar.BdotR = {r!r}, {{Tolerance = 0.1}})", "EndTarget"]
    return text + [f"Report O {say}"]


def one(job):
    """GMAT stops a whole script at the first search that fails, so each trip has its own"""
    work, name, (degree, points), f = job
    tag = f"sky-{name.replace(' ', '-').replace(chr(39), '')}-{f['trip']}"
    text = head(work / f"{tag}.txt") + force("E", "Earth", degree, points) + force("M", "Luna", 0, points) + ["BeginMissionSequence"]
    rows = run(work, tag, text + trip(f), 40)[0]
    a, (t, r) = [x / 1000 for x in rows[0]], aim(f)
    b = [x / 1000 for x in rows[1]] if len(rows) > 1 else a  # the search found nothing
    plan, got = f["burn"], [x * 1000 for x in b[:3]]
    o = dict(trip=f["trip"], sky=name, day=DAY0 + f["t"] / 86400, low=a[3] - 1737.1, aside=math.hypot(a[4] - t, a[5] - r), later=(a[6] - DAY0) * 86400 - f["t"] - f["coast"] - f["seconds"])
    o.update(found=abs(b[3] - 1837.1) < 1, found_low=b[3] - 1737.1, change=math.dist(plan, got), plan=math.hypot(*plan), gmat=math.hypot(*got))
    return o


def main(program, folder):
    work = pathlib.Path(folder).resolve()
    flights = plans(program, work)
    jobs = [(work, name, pulls, f) for name, pulls in PULLS.items() for f in flights]
    with ThreadPoolExecutor(4) as pool:
        out = list(pool.map(one, jobs))
    (work / "sky.json").write_text(json.dumps(out))
    for name in PULLS:
        g = [o for o in out if o["sky"] == name]
        print(name, len(g), "found", sum(o["found"] for o in g), *(f"{k} {sum(o[k] for o in g) / len(g):.1f}" for k in ("low", "aside", "later", "change", "plan", "gmat")))


if __name__ == "__main__":
    main(*sys.argv[1:])
