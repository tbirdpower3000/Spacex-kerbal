"""Flies the autopilot's trips again with NASA's GMAT. GMAT is only run, never copied: https://sourceforge.net/projects/gmat/ (Apache 2.0).
    GMAT=<its folder> python3 fly.py <folder with cases.exe's .jsonl files> [accuracy]
For each file of flights it writes <name>.gmat.json: GMAT's place at every cut, its lowest point and, for plans, the burn GMAT finds itself.

GMAT plays by the game's rules here: one world pulls at a time. Its Earth and Moon get the pull of the game's worlds. Three massless
craft do it: S goes round the planet, M is the moon on its own path, and L is the ship as seen from the moon. Where our sums change
worlds, GMAT's own places of S and M (or L and M) are put together, so nothing of ours gets in after the start of a flight."""

import json
import math
import os
import pathlib
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

BIN = pathlib.Path(os.environ.get("GMAT", "/opt/GMAT/R2026a")) / "bin"
WORLDS = {  # pull in km3/s2 and radius in km: of the planet and of its moon, as in Cases.cs
    "Mun": (3531.6, 600, 65.138398, 200),
    "Minmus": (3531.6, 600, 1.7658, 60),
    "Moon": (398600.4418, 6371, 4902.8, 1737.1),
}
AXES = ("X", "Y", "Z", "VX", "VY", "VZ")
LOT = 2500  # lines that GMAT reads in one go: it gets slow with more
DAY = 30000  # GMAT's own day count. Any day does: nothing but the one world pulls


def head(world, out, accuracy):
    mu, radius, moon_mu, moon_radius = WORLDS[world]
    text = [f"Earth.Mu = {mu!r}", f"Earth.EquatorialRadius = {radius!r}", f"Luna.Mu = {moon_mu!r}", f"Luna.EquatorialRadius = {moon_radius!r}"]
    for name, body in (("Still", "Earth"), ("Lunar", "Luna")):
        text += [f"Create CoordinateSystem {name}", f"{name}.Origin = {body}", f"{name}.Axes = MJ2000Eq"]
        text += [f"Create ForceModel F{name}", f"F{name}.CentralBody = {body}", f"F{name}.PrimaryBodies = {{}}", f"F{name}.PointMasses = {{{body}}}"]
        text += [f"F{name}.Drag = None", f"F{name}.SRP = Off", f"F{name}.ErrorControl = RSSStep"]
        text += [f"Create Propagator P{name}", f"P{name}.FM = F{name}", f"P{name}.Type = RungeKutta89", f"P{name}.InitialStepSize = 10"]
        text += [f"P{name}.Accuracy = {accuracy}", f"P{name}.MinStep = 0", f"P{name}.MaxStep = 20000", f"P{name}.MaxStepAttempts = 100"]
    for ship, axes in (("S", "Still"), ("M", "Still"), ("L", "Lunar")):
        text += [f"Create Spacecraft {ship}", f"{ship}.DateFormat = TAIModJulian", f"{ship}.Epoch = '{DAY}'", f"{ship}.CoordinateSystem = {axes}"]
    text += ["Create ReportFile O", f"O.Filename = '{out}'", "O.WriteHeaders = false", "O.Precision = 16", "O.ColumnWidth = 26"]
    text += ["Create ImpulsiveBurn B", "B.CoordinateSystem = Still", "Create ImpulsiveBurn C", "C.CoordinateSystem = Lunar"]
    text += ["Create DifferentialCorrector D", "D.ShowProgress = false", "D.MaximumIterations = 50"]
    return text


def put(ship, axes, state):
    """a ship at a state in metres"""
    return [f"{ship}.TAIModJulian = {DAY}"] + [f"{ship}.{axes}.{a} = {x / 1000!r}" for a, x in zip(AXES, state)]


def places(ship, axes):
    return " ".join(f"{ship}.{axes}.{a}" for a in AXES)


def flight(f):
    """one flight. Every line of the answer: the ship as seen from the world that pulls, then the moon"""
    text = put("M", "Still", f["moon"]) + put("L" if f["atMoon"] else "S", "Lunar" if f["atMoon"] else "Still", f["start"])
    for i, leg in enumerate(f["legs"]):
        ship, axes = ("L", "Lunar") if leg["atMoon"] else ("S", "Still")
        if i == 0:
            text += [f"Propagate P{axes}({ship}) {{{ship}.ElapsedSecs = {f['coast']!r}}}", f"Propagate PStill(M) {{M.ElapsedSecs = {f['coast']!r}}}"]
            text += [f"{ship}.{axes}.{a} = {ship}.{axes}.{a} + {x / 1000!r}" for a, x in zip(AXES[3:], f["burn"])]
        else:  # into the other world: what GMAT itself has for the ship and the moon is put together
            sign = "-" if leg["atMoon"] else "+"
            other, old = ("S", "Still") if leg["atMoon"] else ("L", "Lunar")
            text += [f"{ship}.TAIModJulian = {DAY}"] + [f"{ship}.{axes}.{a} = {other}.{old}.{a} {sign} M.Still.{a}" for a in AXES]
        last = i == len(f["legs"]) - 1
        for c in leg["cuts"][: -1 if last else None]:
            text += [f"Propagate P{axes}({ship}) {{{ship}.ElapsedSecs = {c['dt']!r}}}", f"Propagate PStill(M) {{M.ElapsedSecs = {c['dt']!r}}}"]
            text += [f"Report O {places(ship, axes)} {places('M', 'Still')}"]
        if last:  # GMAT finds the lowest point by itself. Zeros fill the line
            body = "Luna" if leg["atMoon"] else "Earth"
            text += [f"Propagate P{axes}({ship}) {{{ship}.{body}.Periapsis}}", f"Report O {places(ship, axes)} {places('M', 'Still')}"]
    return text


def search(f):
    """GMAT looks for the burn itself, starting 1 % off: to the place where the autopilot's path changes worlds, at the same time"""
    leg = f["legs"][0]
    ship, axes, burn = ("L", "Lunar", "C") if f["atMoon"] else ("S", "Still", "B")
    goal, flying = leg["cuts"][-1]["s"], sum(c["dt"] for c in leg["cuts"])
    text = put(ship, axes, f["start"]) + [f"Propagate P{axes}({ship}) {{{ship}.ElapsedSecs = {f['coast']!r}}}", "Target D {SolveMode = Solve, ExitMode = SaveAndContinue}"]
    text += [f"Vary D({burn}.Element{i + 1} = {x / 1000 * 1.01!r}, {{Perturbation = 1e-6, MaxStep = 0.5}})" for i, x in enumerate(f["burn"])]
    text += [f"Maneuver {burn}({ship})", f"Propagate P{axes}({ship}) {{{ship}.ElapsedSecs = {flying!r}}}"]
    text += [f"Achieve D({ship}.{axes}.{a} = {x / 1000!r}, {{Tolerance = 1e-5}})" for a, x in zip(AXES, goal[:3])]
    return text + ["EndTarget", f"Report O {burn}.Element1 {burn}.Element2 {burn}.Element3 {places(ship, axes)} M.Still.X M.Still.Y M.Still.Z"]


def run(work, name, text, patience=0):
    """every line GMAT reports, in metres. patience: s after which it is stopped, and what it has written by then counts"""
    out, script = work / f"{name}.txt", work / f"{name}.script"
    out.unlink(missing_ok=True)
    start = text.index("BeginMissionSequence")
    script.write_text("".join(t + ("\n" if i == start else ";\n") for i, t in enumerate(text)))
    clock = time.time()
    try:
        ask = [BIN / "GmatConsole", "--verbose", "off", "--run", script, "--logfile", work / f"{name}.log"]
        said = subprocess.run(ask, cwd=BIN, capture_output=True, text=True, timeout=patience or 900)
        failed = said.returncode and not patience
    except subprocess.TimeoutExpired:
        failed = not patience
    if failed or not out.exists():
        raise RuntimeError(f"{name}: GMAT failed, see its .log")
    return [[float(x) * 1000 for x in line.split()] for line in out.read_text().splitlines() if line.strip()], time.time() - clock


def lot(work, name, world, accuracy, flights):
    out = work / f"{name}.txt"
    text = head(world, out, accuracy) + ["BeginMissionSequence"]
    for f in flights:
        text += flight(f) + (search(f) if f["kind"] == "plan" else [])
    rows, took = run(work, name, text)
    answers, k = [], 0
    for f in flights:
        n = sum(len(leg["cuts"]) for leg in f["legs"])
        a = dict(rows=rows[k : k + n])
        k += n
        a["low"] = math.hypot(*a["rows"][-1][:3]) - 1000 * WORLDS[world][3 if f["legs"][-1]["atMoon"] else 1]
        if f["kind"] == "plan":
            a["found"] = rows[k][:3]
            a["there"] = rows[k][3:6]
            k += 1
        answers.append(a)
    if k != len(rows):
        raise RuntimeError(f"{name}: {len(rows)} lines, {k} expected")
    return answers, took


def main(folder, accuracy="1e-12", only=None):
    """only: one kind of flight, such as plan. Used to see how far GMAT with another accuracy is from itself"""
    folder = pathlib.Path(folder).resolve()
    work = folder / f"gmat-{accuracy}"
    work.mkdir(exist_ok=True)
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        for path in sorted(folder.glob("M*-*.jsonl")):
            flights = [json.loads(line) for line in open(path)]
            flights = [f for f in flights if not only or f["kind"] == only]
            lots = [[]]
            for f in flights:
                if sum(len(leg["cuts"]) for g in lots[-1] for leg in g["legs"]) * 4 + len(lots[-1]) * 30 > LOT:
                    lots.append([])
                lots[-1].append(f)
            jobs = [pool.submit(lot, work, f"{path.stem}-{i}", path.stem.split("-")[0], accuracy, part) for i, part in enumerate(lots)]
            done = [j.result() for j in jobs]
            (folder / f"{path.stem}.gmat{'' if not only else '-' + accuracy}.json").write_text(json.dumps([a for d in done for a in d[0]]))
            print(f"{path.stem}: {len(flights)} flights, {sum(d[1] for d in done):.0f} s of GMAT", flush=True)


if __name__ == "__main__":
    main(*sys.argv[1:])
