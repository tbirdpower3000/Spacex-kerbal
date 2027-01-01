"""Works out the same things as our Moon trip planner with NASA's GMAT, and compares.
    GMAT=/path/to/GMAT/R2026a python3 gmat_check.py cases.json [work folder]   ->  gmat.json
GMAT is only run, never copied: get it from https://sourceforge.net/projects/gmat/ (Apache 2.0). Needs Python 3.9 to 3.14."""
import json, math, os, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
ROOT = os.environ.get("GMAT", "/opt/GMAT/R2026a"); BIN = os.path.join(ROOT, "bin")
cases = json.load(open(sys.argv[1])); WORK = os.path.abspath(sys.argv[2] if len(sys.argv) > 2 else tempfile.mkdtemp()); os.makedirs(WORK, exist_ok=True)
MU, MUM, RM, LOW = 3.986004418e14, 4.9048695e12, 1.7374e6, 1e5
mjd = lambda t: t / 86400 + 2440587.5 - 2430000                      # GMAT's own day count, UTC
norm = lambda a: math.sqrt(sum(x * x for x in a))
sub = lambda a, b: [x - y for x, y in zip(a, b)]
dot = lambda a, b: sum(x * y for x, y in zip(a, b))
def angle(a, b): return math.degrees(math.atan2(norm([a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]]), dot(a, b)))
def run(name, text, part=False):
    """run one GMAT script; every Report line comes back as a list of numbers. part: take what was written before GMAT stopped"""
    out = os.path.join(WORK, name + ".txt"); src = os.path.join(WORK, name + ".script"); done = out + ".done"; text = text.replace("@OUT@", out).replace("; ", ";\n")      # GMAT wants one statement a line
    if os.path.exists(done) and open(src).read() == text: code, said = open(done).read().split("\n", 1); code = int(code)      # worked out before
    else:
        open(src, "w").write(text)
        for f in (out, done):
            if os.path.exists(f): os.remove(f)
        r = subprocess.run([os.path.join(BIN, "GmatConsole"), "--run", src, "--logfile", os.path.join(WORK, name + ".log")], cwd=BIN, capture_output=True, text=True, timeout=1500); code, said = r.returncode, r.stdout[-1500:]; open(done, "w").write(f"{code}\n{said}")
    if not os.path.exists(out) or code and not part:
        if part: return [], said
        raise RuntimeError(name + ": GMAT failed\n" + said)
    return [[float(x) for x in l.split()] for l in open(out) if l.strip()], said
def craft(t, r, v, axes="Mod"):
    x = [c / 1000 for c in list(r) + list(v)]
    return f"Create Spacecraft S; S.DateFormat = UTCModJulian; S.Epoch = '{mjd(t):.11f}'; S.CoordinateSystem = {axes}; S.DisplayStateType = Cartesian;\n" + "".join(f"S.{k} = {c:.12f};\n" for k, c in zip(("X", "Y", "Z", "VX", "VY", "VZ"), x)) + "S.DryMass = 200000; S.DragArea = 1; S.SRPArea = 400; S.Cr = 1.5;\n"
AXES = "Create CoordinateSystem Mod; Mod.Origin = Earth; Mod.Axes = MODEq;\nCreate CoordinateSystem MoonEq; MoonEq.Origin = Luna; MoonEq.Axes = MJ2000Eq;\nCreate CoordinateSystem MoonMod; MoonMod.Origin = Luna; MoonMod.Axes = MODEq;\nCreate ReportFile R; R.Filename = '@OUT@'; R.WriteHeaders = false; R.Precision = 16; R.ColumnWidth = 26;\n"
def forces(name, center, degree, points):
    g = f"{name}.PrimaryBodies = {{{center}}}; {name}.GravityField.{center}.Degree = {degree}; {name}.GravityField.{center}.Order = {0 if degree == 2 else degree};" if degree else ""
    if degree: g += f" {name}.GravityField.{center}.PotentialFile = '{'JGM2.cof' if center == 'Earth' else 'LP165P.cof'}';"
    pts = ([] if degree else [center]) + points
    return f"Create ForceModel {name}; {name}.CentralBody = {center}; {g}\n" + (f"{name}.PointMasses = {{{', '.join(pts)}}};\n" if pts else "") + (f"{name}.PrimaryBodies = {{}};\n" if not degree else "") + f"{name}.Drag = None; {name}.SRP = Off; {name}.ErrorControl = RSSStep;\nCreate Propagator P{name}; P{name}.FM = {name}; P{name}.Type = RungeKutta89; P{name}.InitialStepSize = 30; P{name}.Accuracy = 1e-11; P{name}.MinStep = 0; P{name}.MaxStep = 20000; P{name}.MaxStepAttempts = 100;\n"
STATE = lambda cs: " ".join(f"S.{cs}.{k}" for k in ("X", "Y", "Z", "VX", "VY", "VZ"))

def level(r, v):
    """the speed a round orbit at this height really has. The planner's own is up to 26 m/s more, see README.md"""
    k = math.sqrt(MU / norm(r)) / norm(v); return [x * k for x in v]

def moon():
    """where the Moon is: ours is a short formula, GMAT reads the Jet Propulsion Laboratory's DE405 tables"""
    text = AXES + craft(cases["moon"][0]["t"], [7e6, 0, 0], [0, 7500, 0]) + "BeginMissionSequence;\n"
    for c in cases["moon"]: text += f"S.UTCModJulian = {mjd(c['t']):.11f}; S.MoonMod.X = 0; S.MoonMod.Y = 0; S.MoonMod.Z = 2000; S.MoonMod.VX = 0; S.MoonMod.VY = 0; S.MoonMod.VZ = 0; Report R {STATE('Mod')};\n"
    rows, _ = run("moon", text); d = []
    for c, g in zip(cases["moon"], rows): r = [g[0] * 1e3, g[1] * 1e3, (g[2]) * 1e3 - 2e6]; d.append(dict(deg=angle(c["r"], r), km=(norm(c["r"]) - norm(r)) / 1e3, off_km=norm(sub(c["r"], r)) / 1e3, ms=norm(sub(c["v"], [x * 1e3 for x in g[3:]]))))
    return dict(n=len(d), worst_deg=max(x["deg"] for x in d), worst_distance_km=max(abs(x["km"]) for x in d), worst_place_km=max(x["off_km"] for x in d), mean_place_km=sum(x["off_km"] for x in d) / len(d), worst_speed_ms=max(x["ms"] for x in d))
def pad():
    """where Starbase is among the stars. GMAT turns the real, slightly flat Earth; ours is a ball, so compare the direction east only"""
    text = AXES + craft(cases["pad"][0]["t"], [7e6, 0, 0], [0, 7500, 0]) + "BeginMissionSequence;\n"
    for c in cases["pad"]: text += f"S.UTCModJulian = {mjd(c['t']):.11f}; S.Mod.X = {c['r'][0] / 1e3 * 1.1:.9f}; S.Mod.Y = {c['r'][1] / 1e3 * 1.1:.9f}; S.Mod.Z = {c['r'][2] / 1e3 * 1.1:.9f}; Report R S.Earth.Longitude S.Earth.Latitude;\n"
    rows, _ = run("pad", text); return dict(worst_longitude_deg=max(abs((g[0] + 97.1542 + 180) % 360 - 180) for g in rows))
def drift():
    """a parked ship after days in orbit: ours turns the orbit's plane by a formula for the Earth's bulge"""
    c = cases["drift"]; out = []
    for name, deg, pts in (("J2", 2, []), ("Full", 20, ["Sun", "Luna"])):
        text = AXES + forces("F", "Earth", deg, pts) + craft(c[0]["t"], c[0]["r"], level(c[0]["r"], c[0]["v"])) + "BeginMissionSequence;\n"
        for a, b in zip(c, c[1:]): text += f"Propagate PF(S) {{S.ElapsedSecs = {b['t'] - a['t']:.6f}}}; Report R {STATE('Mod')};\n"
        rows, _ = run("drift" + name, text)
        cr = lambda a, b: [a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]]
        for b, g in zip(c[1:], rows): out.append(dict(gravity=name, days=b["days"], plane_deg=angle(cr(b["r"], b["v"]), cr(g[:3], g[3:])), place_deg=angle(b["r"], g[:3]), height_km=norm(g[:3]) - norm(b["r"]) / 1e3))
    return out
def lambert(i):
    """the planner's path, flown by GMAT with the Earth's pull alone: does it arrive where the planner says?"""
    c = cases["trips"][i]; text = AXES + forces("F", "Earth", 0, []) + craft(c["t"], c["r"], c["burned"]) + f"BeginMissionSequence;\nPropagate PF(S) {{S.ElapsedSecs = {c['T']:.6f}}}; Report R {STATE('Mod')};\n"
    rows, _ = run(f"lambert{i}", text); return norm(sub([x * 1e3 for x in rows[0][:3]], c["r2"]))
def guess(r1, r2, T, h):
    """a first guess for GMAT: the two-body path from r1 to r2 in T seconds (Lambert's problem, by halving), turning about h. km, km/s"""
    mu, a, b = MU / 1e9, norm(r1), norm(r2); cr = [r1[1]*r2[2]-r1[2]*r2[1], r1[2]*r2[0]-r1[0]*r2[2], r1[0]*r2[1]-r1[1]*r2[0]]; th = math.radians(angle(r1, r2)); th = th if dot(cr, h) >= 0 else 2 * math.pi - th; A = math.sin(th) * math.sqrt(a * b / (1 - math.cos(th))); lo, hi = -50., 4 * math.pi ** 2 - 1e-6
    for _ in range(200):
        z = (lo + hi) / 2; q = math.sqrt(abs(z)); C, S = ((1 - math.cos(q)) / z, (q - math.sin(q)) / q ** 3) if z > 1e-6 else ((math.cosh(q) - 1) / -z, (math.sinh(q) - q) / q ** 3) if z < -1e-6 else (.5, 1 / 6); y = a + b + A * (z * S - 1) / math.sqrt(C)
        if y < 0 or (y / C) ** 1.5 * S + A * math.sqrt(y) < T * math.sqrt(mu): lo = z
        else: hi = z
    return [(x - (1 - y / a) * w) / (A * math.sqrt(y / mu)) for x, w in zip(r2, r1)]
EARLY = 600                                                          # s before the planner's burn at which GMAT starts
def trip(i, moves=(-180, -90, -45, 0, 45, 90, 180), hours=(.97, .985, 1, 1.015, 1.03)):
    """The real trip. For burns a little before and after the planner's, and trips a little shorter and longer, GMAT works out the burn that passes 100 km above the Moon,
    with the Earth's bulge, the Moon and the Sun pulling all the way, as the real ones do. The cheapest of them counts."""
    c = cases["trips"][i]; vinf = c["vinf"] / 1e3; rp = (RM + LOW) / 1e3; b = rp * math.sqrt(1 + 2 * MUM / 1e9 / rp / vinf ** 2); start = level(c["r"], c["v"]); d = [x / 1e3 for x in sub(c["burned"], start)]; R = [x / 1e3 for x in c["r"]]; V = [x / 1e3 for x in start]; om = norm(V) / norm(R); vc = math.sqrt(MUM / 1e9 / rp)
    def aimed(m, h, side):      # where the ship is at the burn, and the Moon on arrival (a parabola through three of the planner's places)
        k = (h - 1) / .05; M = [(y + k * (z - x) / 2 + k * k * (x + z - 2 * y) / 2) / 1e3 for x, y, z in zip(*c["moon"])]; r = [x * math.cos(om * m) + y / om * math.sin(om * m) for x, y in zip(R, V)]; v = [y * math.cos(om * m) - x * om * math.sin(om * m) for x, y in zip(R, V)]
        return sub(guess(r, [x * (1 + side * b / norm(M)) for x in M], c["T"] * h - m, [R[1]*V[2]-R[2]*V[1], R[2]*V[0]-R[0]*V[2], R[0]*V[1]-R[1]*V[0]]), v)
    vary = "".join(f"  Vary D(V{k} = V{k}, {{Perturbation = 1e-6, MaxStep = 0.1, Lower = -5, Upper = 5}});\n" for k in (1, 2, 3)) + "  B.Element1 = V1;\n  B.Element2 = V2;\n  B.Element3 = V3;\n  Maneuver B(S);\n"
    text = AXES + forces("E", "Earth", 20, ["Sun", "Luna"]) + forces("N", "Earth", 20, ["Sun"]) + forces("M", "Luna", 20, ["Sun", "Earth"]) + craft(c["t"], c["r"], start)
    text += "Create Spacecraft S0;\nCreate Spacecraft S1;\nCreate ImpulsiveBurn B; B.CoordinateSystem = Mod;\nCreate DifferentialCorrector D; D.MaximumIterations = 15;\nCreate Variable V1 V2 V3 UX UY UZ C A Q;\nBeginMissionSequence;\n"
    text += f"Propagate BackProp PE(S) {{S.ElapsedSecs = -{EARLY}}};\nS0 = S;\n"; rows = []
    def scan(hours, moves):
        for side in (1, -1): past(hours, moves, side)      # passing behind the Moon and in front of it
    def past(hours, moves, side):
        for h in hours:
            aim = f"S.UTCModJulian = {mjd(c['t'] + c['T'] * h):.11f};\nS.MoonMod.X = 0; S.MoonMod.Y = 0; S.MoonMod.Z = 2000;\nQ = sqrt(S.Mod.X ^ 2 + S.Mod.Y ^ 2 + S.Mod.Z ^ 2) / {side * b:.4f};\nUX = S.Mod.X / Q; UY = S.Mod.Y / Q; UZ = S.Mod.Z / Q;\n"; todo = [m for m in moves if norm(aimed(m, h, side)) < norm(d) + .3]; got = []      # some times need a big turn of the path: never the cheapest
            while todo:      # GMAT gives up altogether when a path goes through the Moon's middle: leave that one out and go on
                t = text + aim
                for m in todo:
                    t += "S = S0;\n" + f"Propagate PE(S) {{S.ElapsedSecs = {EARLY + m}}};\nS1 = S;\n" + "".join(f"V{k + 1} = {x:.12f};\n" for k, x in enumerate(aimed(m, h, side)))
                    # first as if the Moon had no pull (the planner aims at its middle, where the real pull has no answer), then the real pass
                    t += "Target D {ExitMode = SaveAndContinue};\n" + vary + f"  Propagate PN(S) {{S.ElapsedSecs = {c['T'] * h - m:.3f}}};\n" + "".join(f"  Achieve D(S.MoonMod.{k} = U{k}, {{Tolerance = 20}});\n" for k in "XYZ") + "EndTarget;\nS = S1;\n"
                    t += "Target D {ExitMode = SaveAndContinue};\n" + vary + f"  Propagate PE(S) {{S.ElapsedSecs = {c['T'] * h - m - 60000:.3f}}};\n  Propagate PM(S) {{S.Luna.Periapsis, S.ElapsedSecs = 250000}};\n  Achieve D(S.Luna.RMAG = {rp}, {{Tolerance = 1}});\nEndTarget;\nA = {m};\nC = {h};\nReport R V1 V2 V3 S.Luna.RMAG S.MoonEq.VMAG A C;\n"
                got, _ = run(f"trip{i}_{h:.3f}_{todo[0]}_{side}", t, True); rows.extend(got); todo = todo[len(got) + 1:]
    def best():
        good = [g for g in rows if abs(g[3] - rp) < 2]; return min(good, key=lambda g: norm(g[:3]) + g[4]) if good else None
    scan(hours, moves); g = best()
    for near, wide in ((20, .005), (7, .002)):      # then closer and closer around the best one
        if g: scan([g[6]], [g[5] - 2 * near, g[5] - near, g[5] + near, g[5] + 2 * near]); g = best(); scan([g[6] - wide, g[6] + wide], [g[5] - near, g[5], g[5] + near]); g = best()
    good = [g for g in rows if abs(g[3] - rp) < 2]
    if not g: return dict(i=i, met=False)
    return dict(i=i, days=c["T"] / 86400, ours_out=c["out"], ours_out_level=norm(d) * 1e3, gmat_out=norm(g[:3]) * 1e3, ours_into=c["into"], gmat_into=(g[4] - vc) * 1e3, height_km=g[3] - RM / 1e3, burn_later_s=g[5], trip_length=g[6], tried=len(rows), good=len(good), met=True)
def home(i, offs=(-20, -10, 0, 10, 20)):
    """the burn for the Earth out of a round orbit 100 km above the Moon, to pass the Earth at the planner's parking height. Ours adds up two separate two-body paths"""
    c = cases["homeward"][i]; rp = (RM + LOW) / 1e3; mum = MUM / 1e9; vc = math.sqrt(mum / rp); low = 6378137 / 1e3 + 203; unit = lambda a: [x / norm(a) for x in a]; cr = lambda a, b: [a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]]
    p, vm, hh = unit(c["moon"]), [x / 1e3 for x in c["moonV"]], c["h"]; d = norm(c["moon"]) / 1e3; slow = math.sqrt(2 * MU / 1e9 * (1 / d - 1 / (d + low))); out = [a * slow - b for a, b in zip(cr(hh, p), vm)]; vi = norm(out); u = unit(out); n = unit(cr(c["moon"], c["moonV"])); n = unit([a - dot(n, u) * b for a, b in zip(n, u)]); side = cr(n, u)
    e = 1 + rp * vi ** 2 / mum; rows = []; vp = math.sqrt(vi ** 2 + 2 * mum / rp)
    for w in (1, -1):
        for off in offs:
            a = math.acos(-1 / e) + math.radians(off); q = [math.cos(a) * x - w * math.sin(a) * y for x, y in zip(u, side)]; f = [w * x for x in cr(n, q)]
            text = AXES + forces("E", "Earth", 20, ["Sun", "Luna"]) + forces("M", "Luna", 20, ["Sun", "Earth"]) + craft(c["t"], [x * rp * 1e3 for x in q], [x * vc * 1e3 for x in f], "MoonMod") + "Create Spacecraft S1;\nCreate ImpulsiveBurn B; B.CoordinateSystem = Mod;\nCreate DifferentialCorrector D; D.MaximumIterations = 40;\nCreate Variable V1 V2 V3;\nBeginMissionSequence;\nS1 = S;\n"
            text += "".join(f"V{k + 1} = {f[k] * (vp - vc):.12f};\n" for k in range(3)) + "Target D {ExitMode = SaveAndContinue};\n" + "".join(f"  Vary D(V{k} = V{k}, {{Perturbation = 1e-6, MaxStep = 0.05, Lower = -5, Upper = 5}});\n" for k in (1, 2, 3)) + "  B.Element1 = V1;\n  B.Element2 = V2;\n  B.Element3 = V3;\n  Maneuver B(S);\n  Propagate PM(S) {S.ElapsedSecs = 80000};\n  Propagate PE(S) {S.Earth.Periapsis, S.ElapsedSecs = 800000};\n" + f"  Achieve D(S.Earth.RMAG = {low}, {{Tolerance = 5}});\nEndTarget;\nReport R V1 V2 V3 S.Earth.RMAG S.Mod.VMAG S.UTCModJulian;\n"
            rows += run(f"home{i}_{w}_{off}", text, True)[0]
    good = [g for g in rows if abs(g[3] - low) < 10]
    if not good: return dict(i=i, met=False)
    g = min(good, key=lambda g: norm(g[:3])); return dict(i=i, ours=c["dv"], gmat=norm(g[:3]) * 1e3, ours_days=c["T"] / 86400, gmat_days=g[5] - mjd(c["t"]), met=True, good=len(good))
if __name__ == "__main__":
    n = [i for i, c in enumerate(cases["trips"]) if not c.get("none")]
    with ThreadPoolExecutor(4) as ex:
        L = [ex.submit(lambert, i) for i in n]; T = [ex.submit(trip, i) for i in n]; H = [ex.submit(home, i) for i in range(len(cases["homeward"]))]; o = dict(moon=moon(), pad=pad(), drift=drift(), lambert_miss_m=[round(x.result(), 1) for x in L], trips=[x.result() for x in T], home=[x.result() for x in H])
    json.dump(o, open(os.path.join(WORK, "gmat.json"), "w"), indent=1); print(json.dumps({k: v for k, v in o.items() if k not in ("trips", "home")}, indent=1))
    for t in o["trips"] + o["home"]: print({k: round(v, 2) if isinstance(v, float) else v for k, v in t.items()})
