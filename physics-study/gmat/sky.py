"""Runs NASA's GMAT with the real sky's pulls. GMAT is only run, never copied: https://sourceforge.net/projects/gmat/ (Apache 2.0).
GMAT=<its folder> says where it is."""
import itertools
import os
import pathlib
import subprocess

import numpy as np

BIN = pathlib.Path(os.environ.get("GMAT", "/opt/GMAT/R2026a")) / "bin"
AXES = ("X", "Y", "Z", "VX", "VY", "VZ")
COUNT = itertools.count()
FIELDS = {"Earth": "EGM96.cof", "Luna": "LP165P.cof"}


def force(name, center, fields, others):
    """A way to move a ship. fields: degree and order of a world's gravity, such as {"Earth": (10, 10)}. others: worlds that pull as points"""
    points = [w for w in ("Earth", "Luna") if w not in fields and (w == center or w in others)] + [w for w in others if w not in ("Earth", "Luna")]
    text = [f"Create ForceModel F{name}", f"F{name}.CentralBody = {center}", f"F{name}.PrimaryBodies = {{{', '.join(fields)}}}", f"F{name}.PointMasses = {{{', '.join(points)}}}"]
    for world, (degree, order) in fields.items():
        field = f"F{name}.GravityField.{world}"
        text += [f"{field}.Degree = {degree}", f"{field}.Order = {order}", f"{field}.PotentialFile = '{FIELDS[world]}'"]
    text += [f"F{name}.Drag = None", f"F{name}.SRP = Off", f"F{name}.ErrorControl = RSSStep", f"Create Propagator P{name}", f"P{name}.FM = F{name}"]
    text += [f"P{name}.Type = RungeKutta89", f"P{name}.InitialStepSize = 10", f"P{name}.Accuracy = 1e-12", f"P{name}.MinStep = 0"]
    return text + [f"P{name}.MaxStep = {600 if name == 'Low' else 20000}", f"P{name}.MaxStepAttempts = 100"]


def axes(**named):
    """axes(Still=("Earth", "MJ2000Eq")) and so on"""
    return [line for n, (world, kind) in named.items() for line in (f"Create CoordinateSystem {n}", f"{n}.Origin = {world}", f"{n}.Axes = {kind}")]


def ship(name, system):
    # the real start is set later: GMAT takes dates before 1957 only there
    return [f"Create Spacecraft {name}", f"{name}.DateFormat = TAIModJulian", f"{name}.Epoch = '21545'", f"{name}.CoordinateSystem = {system}"]


def run(work, setup, script):
    """every line that GMAT reports to O"""
    name = f"{os.getpid()}-{next(COUNT)}"
    out, file, log = (pathlib.Path(work).resolve() / f"{name}{end}" for end in (".txt", ".script", ".log"))
    report = ["Create ReportFile O", f"O.Filename = '{out}'", "O.WriteHeaders = false", "O.Precision = 16", "O.ColumnWidth = 26"]
    file.write_text(";\n".join(setup + report + ["BeginMissionSequence"] + script) + ";\n")
    subprocess.run([BIN / "GmatConsole", "--verbose", "off", "--logfile", log, "--run", file], cwd=BIN, capture_output=True)
    if not out.exists():
        raise RuntimeError(f"GMAT failed, see {log}")
    rows = np.loadtxt(out, ndmin=2)
    for f in (out, file, log):
        f.unlink(missing_ok=True)
    return rows
