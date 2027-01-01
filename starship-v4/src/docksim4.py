"""Flies the automatic docking with V4's lengths and weights in our simulator, not in the game.   python docksim4.py [flights per process]   (needs Mono; 60 take under a minute)
It is starship-refuel/src/DockSim.cs with V4's ship put in, fuel ports side to side: a lander or a tanker comes to a depot, a tanker to a lander. The guidance is the same. Writes ../docksim4.json."""
import json, os, re, subprocess, sys, tempfile
from moon4 import *
SRC = os.path.join(ROOT, "starship-refuel", "src"); N = int(sys.argv[1]) if len(sys.argv) > 1 else 60; PROCS = 3
LOW = 29; LONG = SHIP_4; TOP = 24 + UP - (LOW - 24)       # m: centre of mass above the skirt (checkmoon4.py's 33 less the legs), length, where the hull's round end sits above it
def one(t, a, b, n=1): assert t.count(a) == n, (a, t.count(a)); return t.replace(a, b)
def source():
    t = open(os.path.join(SRC, "DockSim.cs")).read()
    for a, b, n in (("size = 31", f"size = {LONG - LOW + 3:.0f}", 1), ("double low = 24", f"double low = {LOW}", 1), ("5.6, 37.0", f"5.6, {37 + UP:.1f}", 1), ("m * 230, m * 18, m * 230", f"m * {LONG ** 2 / 12:.0f}, m * 18, m * {LONG ** 2 / 12:.0f}", 1),
        ("(-20 + i * 44 / 26.0)", f"({4 - LOW} + i * {TOP + LOW - 4:.1f} / 26.0)", 1), ("Math.Max(-20, Math.Min(24,", f"Math.Max({4 - LOW}, Math.Min({TOP:.1f},", 1),
        ("var it = Ship(q, U(q, 180, 750)", "var it = Ship(q, Math.Exp(U(q, Math.Log(200), Math.Log(2900)))", 1), ("var me = Ship(q, U(q, 180, 750)", "var me = Ship(q, U(q, 230, 760)", 1)): t = one(t, a, b, n)      # t: the other ship from an empty depot to a full one; the one that flies, as it arrives in orbit
    return t
d = tempfile.mkdtemp(); open(d + "/d.cs", "w").write(source()); subprocess.run(["mcs", "-nowarn:219,414", "-out:" + d + "/d.exe", d + "/d.cs", os.path.join(SRC, "Dock.cs")], check=True)
ps = [subprocess.Popen(["mono", d + "/d.exe", str(N), str(1 + i * N)], stdout=subprocess.PIPE, text=True) for i in range(PROCS)]; good = 0; longest = most = touch = 0
for p in ps: s = p.communicate()[0]; print(s.strip()); good += int(re.search(r"(\d+) of \d+ docked", s).group(1)); longest = max(longest, float(re.search(r"longest (\d+\.\d+)", s).group(1))); most = max(most, float(re.search(r"most (\d+\.\d+)", s).group(1))); touch = max(touch, float(re.search(r"touch ([\d.]+) m/s\s*$", s).group(1)))
out = dict(note="Our simulator, not KSP. Guidance as in starship-refuel/src/Dock.cs.", docked=good, flown=N * PROCS, longest_min=longest, most_fuel_t=most, fastest_touch_ms=touch); json.dump(out, open(os.path.join(HERE, "..", "docksim4.json"), "w"), indent=1); print(out); sys.exit(0 if good == N * PROCS else 1)
