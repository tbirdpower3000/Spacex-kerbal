"""Scores a KSP flight against the range our simulator gave before it was flown, as NASA did for Perseverance's landing on Mars.
python ranges.py predict <name> [flights]                    flies the plan in ../library/predictions/<name>/plan.json many times and keeps the ranges
python ranges.py score <name> <flight id> <recording.csv> [landings.csv]    how the flown one fits: ../library/range_scores.csv
python ranges.py test                                        checks the sums
A prediction is made once: predict refuses to run again for the same name, and score never changes it.
Only the way home from orbit can be predicted so far. Needs Mono, and the autopilot sources of the build that will fly.
Every simulated flight draws its own drag, lift, engine push, fuel and waiting time from the plan's spread. Error is predicted minus flown."""

import concurrent.futures as cf
import csv
import datetime
import hashlib
import json
import math
import os
import pathlib
import random
import re
import subprocess
import sys
import tempfile

H = pathlib.Path(__file__).resolve().parent.parent
P = H / "library/predictions"
AUTO = H.parent / "starship-mod/src/autopilot"
PARTS = ("Core.cs", "Climb.cs", "Home.cs", "Ship.cs")
DRAWN = ("drag", "lift", "push", "side", "fuel_t", "wait_s")
RANGE = ("what", "unit", "flights", "middle", "u", "low_95", "high_95", "least", "most", "reading_u")
SCORE = ("flight", "prediction", "before_flight", "what", "unit", "predicted", "u", "low_95", "high_95", "flown", "error", "times_u", "verdict")
SPEEDS = (100, 90, 80, 70, 60, 50, 40, 30, 20, 10)  # km, where the speed is compared
TO_GO = (80, 60, 40, 20)  # km, where the distance left is compared
RADIUS = 6371.0  # km, KSP's real Earth

# ---- the simulator: the autopilot's own, with a start from a saved game, KSP's air and a record of the flight

HOOKS = """
    static double Env(string n, double d) { string s = Environment.GetEnvironmentVariable(n); return s == null ? d : double.Parse(s); }
    static readonly double pushX = Env("PUSH", 1);
    static readonly double[] airM = List("AIR_M"), airD = List("AIR_D"), airL = List("AIR_L");
    static double[] List(string n) {
        return Array.ConvertAll((Environment.GetEnvironmentVariable(n) ?? "1").Split(' '), double.Parse);
    }
    static double Tab(double[] y, double x) {
        if (x <= airM[0]) return y[0];
        for (int i = 1; i < airM.Length; i++)
            if (x <= airM[i]) return y[i - 1] + (y[i] - y[i - 1]) * (x - airM[i - 1]) / (airM[i] - airM[i - 1]);
        return y[airM.Length - 1];
    }
    static double noted = -9;
    static System.IO.StreamWriter book;
    static void Note(double t, double h, V3 r, V3 v, double q, double M, double g, double m, double prop, double thr) {
        if (h > 130e3 || t - noted < .499) return;
        if (book == null) {
            book = new System.IO.StreamWriter(Environment.GetEnvironmentVariable("BOOK")) { AutoFlush = true };
            book.WriteLine("t_s,altitude_m,speed_ms,climb_ms,lat,lon,air_kpa,mach,g,mass_t,fuel_t,throttle");
        }
        noted = t;
        double lat = Math.Asin(r.z / r.Mag) * 180 / Math.PI, lon = Math.Atan2(r.y, r.x) * 180 / Math.PI + Env("LON", 0);
        book.WriteLine("{0:F2},{1:F1},{2:F2},{3:F2},{4:F6},{5:F6},{6:F3},{7:F2},{8:F3},{9:F1},{10:F1},{11:F2}",
            t, h, v.Mag, V3.Dot(v, r.Unit), lat, lon, q, M, g, m, prop, thr);
    }
"""


def swap(s, old, new, count=1):
    if s.count(old) != count:
        raise SystemExit(f"Sim.cs has changed: {s.count(old)} places, not {count}, like {old}")
    return s.replace(old, new)


def source(ship, beside=False):
    if ship == "V4":
        sys.path.insert(0, str(H.parent / "starship-v4/src"))
        import sim4

        s, size = sim4.source(), f"{sim4.LONG:.3f} * "
    else:
        s, size = (AUTO / "Sim.cs").read_text(), ""
    s = swap(s, "    static bool kspAir =", HOOKS + "    static bool kspAir =")
    begin = "nose = v.Unit, om = new V3(0, 0, 0), belly = -r.Unit; var g = new Guide(w, new Booster())"
    place = lambda n: f'{n} = new V3(Env("{n.upper()}X", {n}.x), Env("{n.upper()}Y", {n}.y), Env("{n.upper()}Z", {n}.z)); '
    given = place("r") + place("v") + "nose = v.Unit; belly = -r.Unit;"
    s = swap(s, begin, begin.replace("; var g", "; " + given + " var g"))
    s = swap(s, f"da = {size}kd * Math.Max(60", f"da = {size}kd * Tab(airD, M) * Math.Max(60")
    s = swap(s, f"li = {size}kl * Home.Lift(al2, M)", f"li = {size}kl * Tab(airL, M) * Home.Lift(al2, M)")
    if beside:  # from hud-31: down beside the tower first, in only when all is well. The game switches it on, the simulator has to be told
        told = "sg.ret.away = away;"
        s = swap(s, told, told + " sg.safe = arms; if (sg.ret.way < Way.Land) sg.ret.check = arms;")
    full = "double F = (o.engines == 6 ? f6 : f3) * thr; if (prop <= 0) F = 0;\n            V3 cr"
    s = swap(s, full, full.replace("thr;", "thr * pushX;"))
    end = "+ nose * (F / m); v = v + ac * dt;"
    felt = "(nose * (F / m) - d * (qd * da / m) + sd * (qd * li / m)).Mag / 9.80665"
    return swap(s, end, end + f" Note(t, h, r, v, qd, M, {felt}, m, prop, thr);")


def build(ship, folder, beside=False):
    f = pathlib.Path(folder)
    (f / "Ranges.cs").write_text(source(ship, beside))
    r = subprocess.run(
        ["mcs", "-nowarn:219,414,162,168", f"-out:{f}/ranges.exe", str(f / "Ranges.cs"), *(str(AUTO / n) for n in PARTS)], capture_output=True, text=True
    )
    if r.returncode:
        raise SystemExit(r.stdout + r.stderr)
    return f / "ranges.exe"


def state(a, tower_lon, wait=0.0, mu=3.986004418e14, day=86164.0905):
    """place and speed in the simulator's axes (the tower's meridian is x, the pole is z, turning with the Earth) from a saved game's orbit"""
    i, e, spin = math.radians(a["inc_deg"]), a["ecc"], 2 * math.pi / day
    M = a["mna_rad"] + wait * math.sqrt(mu / a["sma_m"] ** 3)
    E = M
    for _ in range(20):
        E = M + e * math.sin(E)
    true = 2 * math.atan2(math.sqrt(1 + e) * math.sin(E / 2), math.sqrt(1 - e) * math.cos(E / 2))
    first = math.radians(a["lpe_deg"])
    over = lambda u: math.atan2(math.cos(i) * math.sin(u), math.cos(u))
    saved = first + a["mna_rad"] + 2 * e * math.sin(a["mna_rad"])
    node = math.radians(a["lon"] - tower_lon) - over(saved) - spin * wait
    u, R, k = first + true, a["sma_m"] * (1 - e * math.cos(E)), math.sqrt(mu / (a["sma_m"] * (1 - e * e)))

    def turn(x, y):
        return (x * math.cos(node) - y * math.cos(i) * math.sin(node), x * math.sin(node) + y * math.cos(i) * math.cos(node), y * math.sin(i))

    r = turn(R * math.cos(u), R * math.sin(u))
    v = turn(-k * (math.sin(u) + e * math.sin(first)), k * (math.cos(u) + e * math.cos(first)))
    return r, (v[0] + spin * r[1], v[1] - spin * r[0], v[2])


def draw(plan, seed):
    """one flight's own drag, lift and so on. Flight 0 is the plan as it stands"""
    s, pick = plan["spread"], random.Random(seed)
    if seed == 0:
        return dict(drag=1, lift=1, push=1, side=1, fuel_t=plan["start"]["fuel_t"], wait_s=0)
    d = {k: pick.gauss(1, s[k]) for k in ("drag", "lift", "push", "side")}
    return dict(d, fuel_t=pick.gauss(plan["start"]["fuel_t"], s["fuel_t"]), wait_s=pick.uniform(0, s["wait_s"]))


def fly(exe, plan, seed, folder):
    d, a = draw(plan, seed), plan["start"]
    r, v = state(a, plan["tower"]["lon"], d["wait_s"])
    book = pathlib.Path(folder) / f"{seed}.csv"
    row = lambda x: " ".join(str(y) for y in x)
    env = dict(zip(("RX", "RY", "RZ", "VX", "VY", "VZ"), map(repr, r + v)))
    env.update(PUSH=repr(d["push"]), LON=repr(plan["tower"]["lon"]), BOOK=str(book), AIR_M=row(x[0] for x in plan["drag"]))
    env["AIR_D"] = row(x[1] for x in plan["drag"])
    env["AIR_L"] = row(at([x[0] for x in plan["lift"]], [x[1] for x in plan["lift"]], m[0]) for m in plan["drag"])
    args = ["home", "earms", f"{a['altitude_m'] / 1e3}", repr(a.get("cargo_t", 0)), repr(d["drag"]), repr(d["lift"]), repr(d["fuel_t"]), repr(d["side"])]
    out = subprocess.run(["mono", str(exe), *args], capture_output=True, text=True, env={**os.environ, **env}).stdout
    said = next((x for x in reversed(out.splitlines()) if x.startswith("return")), "")
    got = dict(flight=seed, **{k: round(d[k], 5) for k in DRAWN}, end="caught" if "CAUGHT" in said else "not caught")
    m = re.search(r"waits ([\d.]+) h.* lands (-?[\d.]+) m off at (-?[\d.]+) m/s", said)
    if m and book.exists():
        got.update(measure(list(csv.DictReader(open(book))), plan["tower"]))
        got.update(miss_m=float(m[2]), down_ms=float(m[3]))
    return got, said


# ---- the same numbers out of a simulated flight and out of the recorder's file


def at(x, y, v):
    """straight lines between points, flat beyond the ends; x rises"""
    if v <= x[0]:
        return y[0]
    for i in range(1, len(x)):
        if v <= x[i]:
            return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1])
    return y[-1]


def away(lat, lon, tower):
    a, b, d = math.radians(lat), math.radians(tower["lat"]), math.radians(lon - tower["lon"])
    return RADIUS * 2 * math.asin(math.sqrt(math.sin((a - b) / 2) ** 2 + math.cos(a) * math.cos(b) * math.sin(d / 2) ** 2))


def falls(R, km):
    """everything the recording says at the moment the ship first comes down through this height"""
    for a, b in zip(R, R[1:]):
        if a["altitude_m"] >= km * 1e3 > b["altitude_m"]:
            k = (a["altitude_m"] - km * 1e3) / (a["altitude_m"] - b["altitude_m"])
            return {n: a[n] + k * (b[n] - a[n]) for n in a}
    return None


def descent(rows):
    """the way down only: a recording may hold the launch too"""
    keys = ("t_s", "altitude_m", "speed_ms", "lat", "lon", "air_kpa", "g", "fuel_t", "throttle")
    R = [{k: float(r[k]) for k in keys} for r in rows]
    high = [i for i, r in enumerate(R) if r["altitude_m"] >= 110e3]
    return R[high[-1] :] if high else R


def measure(rows, tower):
    R = descent(rows)
    o, when = {}, {h: falls(R, h) for h in {*SPEEDS, *TO_GO, 1}}
    for h in SPEEDS:
        o[f"speed_{h}km_ms"] = when[h] and when[h]["speed_ms"]
    for h in TO_GO:
        o[f"to_go_{h}km_km"] = when[h] and away(when[h]["lat"], when[h]["lon"], tower)
    for a, b in ((100, 60), (60, 20), (20, 1)):
        o[f"time_{a}_to_{b}km_s"] = when[a] and when[b] and when[b]["t_s"] - when[a]["t_s"]
    coast = [r for r in R if r["throttle"] == 0 and r["altitude_m"] > 3500]  # not the jolt of the arms
    o["hardest_air_kpa"], o["hardest_g"] = (max(r[k] for r in coast) for k in ("air_kpa", "g"))
    return dict(o, **landing(R))


def landing(R):
    burn = next((r for r in R if r["throttle"] > 0 and r["altitude_m"] < 20e3), None)
    if not burn:
        return dict(burn_starts_m=None, fuel_before_burn_t=None, fuel_left_t=None)
    left = R[-1]["fuel_t"] if R[-1]["altitude_m"] < 2e3 else None
    return dict(burn_starts_m=burn["altitude_m"], fuel_before_burn_t=burn["fuel_t"], fuel_left_t=left)


READING = dict(ms=2, km=1, s=1, kpa=0.1, g=0.05, m=20, t=0.5)  # how well the recorder (twice a second) can be read; our judgement


def unit(what):
    return what.rsplit("_", 1)[1]


def share(x, p):
    x = sorted(x)
    k = p * (len(x) - 1)
    i = min(int(k), len(x) - 2)
    return x[i] + (k - i) * (x[i + 1] - x[i])


def ranges(S):
    """a 95 % range for everything measured, from the flights that got that far"""
    out = []
    for w in [k for k in S[0] if k not in ("flight", "end", *DRAWN)]:
        x = [s[w] for s in S if s.get(w) is not None]
        if len(x) < 30:
            continue
        mid, real = sum(x) / len(x), 0.1 if w == "miss_m" else READING[unit(w)]
        u = math.sqrt(sum((v - mid) ** 2 for v in x) / (len(x) - 1))
        out.append(dict(zip(RANGE, (w, unit(w), len(x), mid, u, share(x, 0.025), share(x, 0.975), min(x), max(x), real))))
    return out


def write(path, cols, rows):
    tidy = lambda v: f"{v:.4g}" if isinstance(v, float) and abs(v) < 1000 else f"{v:.1f}" if isinstance(v, float) else v
    with open(path, "w", newline="") as f:
        w = csv.DictWriter(f, cols, lineterminator="\n")
        w.writeheader()
        w.writerows({k: tidy(r.get(k)) for k in cols} for r in rows)


def predict(name, count=300):
    D = P / name
    if (D / "ranges.csv").exists():
        raise SystemExit("already predicted. A prediction is never made again: give a new one a new name")
    plan = json.loads((D / "plan.json").read_text())
    with tempfile.TemporaryDirectory() as tmp:
        exe = build(plan["ship"], tmp, plan.get("beside", False))
        with cf.ThreadPoolExecutor(os.cpu_count()) as pool:
            got = list(pool.map(lambda i: fly(exe, plan, i, tmp), range(int(count) + 1)))
    S = [g for g, _ in got]
    print("as planned:", got[0][1])
    write(D / "flights.csv", list(S[0]), S)
    write(D / "ranges.csv", RANGE, ranges(S[1:]))
    caught = sum(s["end"] == "caught" for s in S[1:])
    code = {n: hashlib.sha256((AUTO / n).read_bytes()).hexdigest()[:12] for n in (*PARTS, "Sim.cs")}
    made = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC")
    lost = [s["flight"] for s in S[1:] if s["end"] != "caught"]
    note = dict(made=made, flights=len(S) - 1, caught=caught, autopilot=plan["autopilot"], sources=code, lost=lost)
    (D / "made.json").write_text(json.dumps(note, indent=1) + "\n")
    print(json.dumps(note))


# ---- scoring


def judge(r, flown):
    """r: one line of ranges.csv. Inside the 95 % range, outside it, or beyond every simulated flight; the recorder's own error is allowed for"""
    mid, u, low, high, least, most, real = (float(r[k]) for k in RANGE[3:])
    o = dict(what=r["what"], unit=r["unit"], predicted=mid, u=u, low_95=low, high_95=high, flown=flown)
    if flown is None:
        return dict(o, verdict="never got there")
    o.update(error=mid - flown, times_u=(mid - flown) / math.hypot(u, real))
    if low - real <= flown <= high + real:
        return dict(o, verdict="inside")
    return dict(o, verdict="outside" if least - real <= flown <= most + real else "beyond every simulated flight")


def touch(down):
    """miss and speed at the catch or landing, from a line of landings.csv. A lost ship has neither, even if the autopilot said "Landed" in the air"""
    if down.get("end") in (None, "", "lost"):
        return dict(miss_m=None, down_ms=None)
    return dict(miss_m=math.hypot(float(down["east_m"]), float(down["north_m"])), down_ms=float(down["down_ms"]))


def score(name, flight, recording, landings=None, before="yes"):
    D = P / name
    plan, made = (json.loads((D / n).read_text()) for n in ("plan.json", "made.json"))
    got = measure(list(csv.DictReader(open(recording))), plan["tower"])
    down = list(csv.DictReader(open(landings)))[-1] if landings else {}
    got.update(touch(down))
    got["fuel_left_t"] = float(down["fuel_t"]) if down.get("fuel_t") else got["fuel_left_t"]
    rows = [judge(r, got.get(r["what"])) for r in csv.DictReader(open(D / "ranges.csv"))]
    if not landings:
        rows = [r for r in rows if r["what"] not in ("miss_m", "down_ms")]
    rows = [dict(r, flight=flight, prediction=name, before_flight=before) for r in rows]
    path = H / "library/range_scores.csv"
    old = [r for r in csv.DictReader(open(path)) if (r["flight"], r["prediction"]) != (flight, name)] if path.exists() else []
    write(path, SCORE, old + rows)
    inside = sum(r["verdict"] == "inside" for r in rows)
    print(f"{flight} against {name} (made {made['made']}): {inside} of {len(rows)} inside the 95 % range")
    print(f"caught in {made['caught']} of {made['flights']} simulated flights; this one: {down.get('end', 'no landing given')}")
    for r in rows:
        if r["verdict"] != "inside":
            print(f"  {r['what']}: predicted {r['predicted']:.4g} ({r['low_95']:.4g} to {r['high_95']:.4g}), flown {r['flown']}: {r['verdict']}")
    return rows


def test():
    a = dict(sma_m=7e6, ecc=0.01, inc_deg=30, lpe_deg=40, mna_rad=0.3, lon=-50)
    r, v = state(a, -97)
    spin = 2 * math.pi / 86164.0905
    true = (v[0] - spin * r[1], v[1] + spin * r[0], v[2])
    R, V2 = math.hypot(*r), sum(x * x for x in true)
    assert abs(1 / (2 / R - V2 / 3.986004418e14) - 7e6) < 1, "the speed must belong to the orbit"
    n = (r[1] * true[2] - r[2] * true[1], r[2] * true[0] - r[0] * true[2], r[0] * true[1] - r[1] * true[0])
    assert abs(math.degrees(math.acos(n[2] / math.hypot(*n))) - 30) < 1e-6, "and its tilt"
    assert abs(math.degrees(math.atan2(r[1], r[0])) - 47) < 0.01, "47 degrees east of the tower"
    assert abs(away(0, 1, dict(lat=0, lon=0)) - 111.19) < 0.01
    fake = [dict(t_s=i, altitude_m=120e3 - 1e3 * i, speed_ms=7000 - 50 * i, lat=0, lon=0, air_kpa=i / 10, g=1, fuel_t=50, throttle=i > 115) for i in range(120)]
    m = measure(fake, dict(lat=0, lon=1))
    assert m["speed_60km_ms"] == 4000 and m["time_100_to_60km_s"] == 40 and m["burn_starts_m"] == 4000 and abs(m["hardest_air_kpa"] - 11.5) < 1e-9
    S = [dict(flight=i, end="caught", speed_60km_ms=4000 + i - 200) for i in range(401)]
    w = ranges(S)[0]
    assert (w["low_95"], w["high_95"], w["middle"]) == (3810, 4190, 4000)
    assert [judge(w, x)["verdict"] for x in (4100, 4195, 4300, None)] == ["inside", "outside", "beyond every simulated flight", "never got there"]
    assert judge(w, 3990)["error"] == 10, "error is predicted minus flown"
    assert touch(dict(end="caught", east_m="3", north_m="-4", down_ms="0.8")) == dict(miss_m=5, down_ms=0.8)
    assert touch(dict(end="lost", east_m="3", north_m="4", down_ms="0.8"))["miss_m"] is None, "a lost ship never landed"
    source("V4")
    source("V3")
    print("ALL AS EXPECTED")


if __name__ == "__main__":
    c = sys.argv[1:]
    jobs = dict(predict=predict, score=score, test=test)
    if c and c[0] in jobs:
        jobs[c[0]](*c[1:])
    else:
        print(__doc__)
