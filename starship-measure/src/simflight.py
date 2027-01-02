"""The simulator's telemetry for a whole flight, second by second: launch, Super Heavy's catch and Starship's way home.
It runs the autopilot's own test simulator (../starship-mod/src/autopilot/Sim.cs) with the same guidance as the game, and writes
../library/simulated/<name>.csv for the flight replay page. Needs Mono.   python simflight.py   (about a minute)

The way home is a separate run. It starts in a round orbit with the ship fuel the launch had left, and the page counts it back from touchdown."""

import concurrent.futures
import csv
import json
import pathlib
import sys
import tempfile

import simtrace

H = simtrace.H
OUT = H / "library/simulated"
V4 = H.parent / "starship-v4/src"
# name: V4 or not, planet, cargo t, height of the orbit it comes home from, km
FLIGHTS = {"v3-earth": (False, "earth", 0, 200), "v3-kerbin": (False, "kerbin", 0, 100), "v4-earth": (True, "earth", 0, 200)}
LAST = 2000  # seconds of the way home to keep
MORE = (
    # the moment the ships let go, and the ship's fuel at the end of the launch
    ("sep = t; back = new Case", "sep = t; SepT = t; back = new Case"),
    ("double low, high; c.Ends(r, v, out low, out high);", "Left = fuel; EndT = t; double low, high; c.Ends(r, v, out low, out high);"),
    ("static System.IO.StreamWriter TR;", "static double SepT, Left, EndT; static System.IO.StreamWriter TR;"),
    (
        'if (sg.ret.way == Way.None && sg.ret.why != "")',
        'Row(t, h, v.Mag, V3.Dot(v, r.Unit), m, o.step + ""); if (sg.ret.way == Way.None && sg.ret.why != "")',
    ),
    (
        "{ caughtIt = true; break; }",
        '{ caughtIt = true; trNext = 0; Row(t, h, v.Mag, V3.Dot(v, r.Unit), m, "Caught"); break; }',
    ),
    (
        'if (a[2] == "launch") {',
        """if (a[2] == "whole") { bool e = a[3] == "earth"; Case b = Launch(e, n(4)); TR.WriteLine("booster," + SepT); trNext = 0;
                bool kept = Fly(b, false); TR.WriteLine("home," + Left); trNext = 0;
                bool back = Return(e, n(5) * 1000, 1, Math.Floor(Left), n(4), 1, 1, 0, false, true);
                TR.WriteLine("end," + (kept ? 1 : 0) + "," + (back ? 1 : 0) + "," + EndT); }
            else if (a[2] == "launch") {""",
    ),
)


def source(v4):
    if not v4:
        return None
    sys.path[:0] = [str(V4)]
    import sim4

    return sim4.source()


def parts(text):
    """the trace file: three runs under each other, divided by lines that say what comes next"""
    P, now = {"climb": []}, "climb"
    said = {}
    for line in text.strip().splitlines()[1:]:
        r = line.split(",")
        if r[0] in ("booster", "home", "end"):
            now, said[r[0]] = r[0], [float(x) for x in r[1:]]
            P[now] = []
        else:
            P[now].append([float(x) for x in r[:5]] + [r[5]])
    return P, said


def rows(P, said):
    """one list on one clock: seconds since liftoff, and for the way home seconds before the end"""
    sep = said["booster"][0]
    out = [["stack" if r[5] == "stack" else "ship", *r] for r in P["climb"]]
    out += [["booster", r[0] + sep, *r[1:]] for r in P["booster"]]
    end = P["home"][-1][0]
    return out + [["home", r[0] - end, *r[1:]] for r in P["home"] if r[0] > end - LAST]


def cutoff(climb, end):
    """when the long burn stops. On the real Earth a short one makes the orbit round much later, since build hud-27"""
    ship = [r for r in climb if r[5] != "stack"]
    start = ship[0]
    for r in ship:
        if r[4] < start[4] - 0.05:
            start = r
        elif r[0] - start[0] > 1200:  # Kerbin's climb also coasts, for a few minutes
            return start[0]
    return end


def fly(name):
    v4, world, cargo, orbit = FLIGHTS[name]
    with tempfile.TemporaryDirectory() as T:
        exe = simtrace.build(T, source=source(v4), more=MORE)
        out = pathlib.Path(T) / "trace.csv"
        simtrace.start(exe, out, "whole", world, cargo, orbit).communicate()
        P, said = parts(out.read_text())
    R = rows(P, said)
    OUT.mkdir(parents=True, exist_ok=True)
    with open(OUT / f"{name}.csv", "w", newline="") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["part", "t_s", "altitude_m", "speed_ms", "climb_ms", "mass_t", "phase"])
        w.writerows([r[0], f"{r[1]:.1f}", f"{r[2]:.0f}", f"{r[3]:.1f}", f"{r[4]:.1f}", f"{r[5]:.1f}", r[6]] for r in R)
    booster, ship, off = said["end"]
    return dict(
        world=world,
        v4=v4,
        cargo_t=cargo,
        orbit_km=orbit,
        separation_s=round(said["booster"][0], 1),
        engines_off_s=round(cutoff(P["climb"], off), 1),
        fuel_left_t=round(said["home"][0], 1),
        booster_caught=bool(booster),
        ship_caught=bool(ship),
    )


if __name__ == "__main__":
    with concurrent.futures.ProcessPoolExecutor() as pool:
        done = dict(zip(FLIGHTS, pool.map(fly, FLIGHTS)))
    (OUT / "flights.json").write_text(json.dumps(done, indent=1) + "\n")
    for k, v in done.items():
        print(k, v)
