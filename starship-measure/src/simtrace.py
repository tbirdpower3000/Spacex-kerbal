"""Runs the autopilot's own test simulator (../starship-mod/src/autopilot/Sim.cs) and writes what it flew, second by second.
Sim.cs is not changed: a copy gets three extra lines. Needs Mono (mcs, mono).   python simtrace.py [folder with the autopilot sources]"""

import csv
import json
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile

H = pathlib.Path(__file__).resolve().parent.parent
A = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else H.parent / "starship-mod/src/autopilot"


def once(s, old, new):
    assert s.count(old) == 1, f"Sim.cs has changed, {s.count(old)} places like: {old[:60]}"
    return s.replace(old, new)


def build(folder, A=A, source=None, more=()):
    """source: another Sim.cs text, such as starship-v4's. more: further (old, new) lines to change in the copy."""
    s = source or (A / "Sim.cs").read_text()
    s = once(
        s,
        "static int calcBad;",
        "static System.IO.StreamWriter TR; static double trNext, Hold; "
        "static void Row(double t, double h, double v, double vy, double m, string on) { "
        "if (TR == null || t < trNext) return; trNext = Math.Floor(t) + 1; TR.WriteLine("
        "string.Format(System.Globalization.CultureInfo.InvariantCulture, "
        '"{0:F2},{1:F1},{2:F2},{3:F2},{4:F1},{5}", t, h, v, vy, m, on)); }\n    static int calcBad;',
    )
    s = once(
        s,
        "Order o = c.Step(r, v, m, F, ve, on);",
        'Row(t, h, v.Mag, V3.Dot(v, r.Unit), m, on ? "stack" : "ship"); '
        "Order o = c.Step(r, v, m, F, ve, on); if (t < Hold) o = new Order { nose = up0, throttle = 1 };",
    )
    s = once(
        s,
        "if (g.phase == Phase.Lost) break; arms",
        'Row(t, r.Mag - w.radius, v.Mag, V3.Dot(v, r.Unit), mass, g.phase + ""); if (g.phase == Phase.Lost) break; arms',
    )
    s = once(
        s,
        "static int Main(string[] a) {",
        """static int Main(string[] a) {
        if (a.Length > 2 && a[0] == "trace") { TR = new System.IO.StreamWriter(a[1]); TR.WriteLine("t_s,altitude_m,speed_ms,climb_ms,mass_t,phase");
            Func<int, double> n = i => double.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
            if (a[2] == "launch") { Hold = a.Length > 5 ? n(5) : 0; Launch(a[3] == "earth", n(4)); }
            else Fly(new Case { name = "measured start", earth = a[3] == "earth", alt = n(4), vh = n(5), vv = n(6), cross = n(7), prop = n(8),
                auto = n(8) <= 0, cdaTrue = n(9) }, false); TR.Close(); return 0; }""",
    )
    for old, new in more:
        s = once(s, old, new)
    f = pathlib.Path(folder)
    (f / "Sim.cs").write_text(s)
    src = [f / "Sim.cs"] + [A / n for n in ("Core.cs", "Climb.cs", "Home.cs", "Ship.cs") if (A / n).exists()]
    r = subprocess.run(["mcs", "-nowarn:219,414,162,168", f"-out:{f}/sim.exe", *map(str, src)], capture_output=True, text=True)
    assert r.returncode == 0, r.stdout + r.stderr
    return f / "sim.exe"


def start(exe, out, *a):
    return subprocess.Popen(["mono", str(exe), "trace", str(out), *map(str, a)], stdout=subprocess.PIPE, text=True)


def runs(jobs, sources=A):
    """jobs: name -> arguments (launch: planet, cargo t, seconds flown straight up by hand first). All run at once.
    Returns name -> the simulator's own summary line."""
    T = tempfile.mkdtemp()
    exe = build(T, sources)
    (H / "out/sim").mkdir(parents=True, exist_ok=True)
    P = {k: start(exe, H / f"out/sim/{k}.csv", *a) for k, a in jobs.items()}
    out = {k: p.communicate()[0].strip().splitlines()[-1] for k, p in P.items()}
    shutil.rmtree(T)
    return out


if __name__ == "__main__":
    for k, v in runs({"launch-earth": ("launch", "earth", 0), "launch-kerbin": ("launch", "kerbin", 0)}).items():
        print(k, "|", v)
