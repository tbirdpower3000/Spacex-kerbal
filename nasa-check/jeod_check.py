"""Flies the same things as our own orbit and docking sums in NASA's JEOD, and compares.   SIM=<folder built by trick-CP> OURS=<ours.exe> python3 jeod_check.py <work folder>   ->  jeod.json
JEOD and Trick are only run, never copied: https://github.com/nasa/jeod and https://github.com/nasa/trick (NASA Open Source Agreement 1.3). See README.md."""
import csv, glob, json, math, os, subprocess, sys, numpy as np
from concurrent.futures import ThreadPoolExecutor
SIM, OURS, WORK = os.environ["SIM"], os.environ["OURS"], os.path.abspath(sys.argv[1]); os.makedirs(WORK, exist_ok=True); HERE = os.path.dirname(os.path.abspath(__file__))
KERBIN, EARTH = 3.5316e12, 3.986004418e14; EYE = np.eye(3).tolist(); N = np.linalg.norm
def fly(name, case):
    d = os.path.join(WORK, name); os.makedirs(d, exist_ok=True); p = os.path.join(d, "case.json"); json.dump(case, open(p, "w"))
    exe = glob.glob(os.path.join(SIM, "S_main_*.exe"))[0]; r = subprocess.run([exe, os.path.join(HERE, "jeod", "flight.py"), "-OO", d], cwd=SIM, env=dict(os.environ, NASA_CASE=p), capture_output=True, text=True, timeout=500)
    f = (glob.glob(os.path.join(d, "**", "log_path.csv"), recursive=True) + [""])[0]
    if r.returncode or not f: sys.exit(name + " failed\n" + (r.stdout + r.stderr)[-3000:])
    return np.array([[float(x) for x in l] for l in list(csv.reader(open(f)))[1:]])
def body(r, v, mass=3e5, inertia=None, axes=EYE, w=(0., 0., 0.), **k): return dict(mass=float(mass), inertia=np.asarray(np.diag([mass * 230., mass * 18., mass * 230.]) if inertia is None else inertia).tolist(), r=[float(x) for x in r], v=[float(x) for x in v], axes=axes, w=[float(x) for x in w], **k)
def ours(mu, r, v, times): return np.array([[float(x) for x in l.split()] for l in subprocess.run(["mono", OURS, "orbit", repr(mu)] + [repr(float(x)) for x in (*r, *v, *times)], capture_output=True, text=True, check=True).stdout.splitlines()])
def orbit(name, mu, r, v, stop):
    """one coasting ship and a second one in another orbit, pulled by a round planet: Meet.cs's formula against JEOD's small steps"""
    J = fly(name, dict(mu=mu, a=body(r, v), b=body(r, [x * .97 for x in v]), stop=stop, every=stop / 20)); o = {}
    for k, V in ((1, v), (25 - 7 + 1, [x * .97 for x in v])): O = ours(mu, r, V, J[:, 0]); o["round" if k == 1 else "oval"] = dict(worst_m=float(N(J[:, k:k + 3] - O[:, :3], axis=1).max()), worst_ms=float(N(J[:, k + 3:k + 6] - O[:, 3:], axis=1).max()))
    return o
def rows(f): return np.array([[float(x) for x in l] for l in csv.reader(open(f))])
AT = lambda k: (slice(1 + 18 * k, 4 + 18 * k), slice(4 + 18 * k, 7 + 18 * k), slice(7 + 18 * k, 16 + 18 * k), slice(16 + 18 * k, 19 + 18 * k))      # place, speed, axes, turning rate of ship k, in both our files and JEOD's
def turned(A, B): return math.degrees(2 * math.asin(min(1, N(A.reshape(3, 3) - B.reshape(3, 3)) / math.sqrt(8))))
def docking(seed, mass, raw=False):
    """one whole docking of DockSim.cs, flown again by JEOD from the same start with the same pushes. Both ships are free bodies in a round planet's pull"""
    O = rows(os.path.join(WORK, f"ours{seed}.csv")); c = []
    for k, m in enumerate(mass): r, v, X, w = (O[0][q] for q in AT(k)); c.append(body(r, v, m[0] * 1e3, np.diag(m[1:4]) * 1e3, X.reshape(3, 3).tolist(), w, list=os.path.join(WORK, "ab"[k] + f"{seed}.bin")))
    J = fly(f"dock{seed}", dict(mu=KERBIN, a=c[0], b=c[1], every=10.0, stop=float(O[-1][0]))); n = min(len(O), len(J)); O, J = O[:n], J[:n]; A, B = AT(0), AT(1)
    if raw: return J
    gap = (J[:, A[0]] - J[:, B[0]]) - (O[:, A[0]] - O[:, B[0]]); speed = (J[:, A[1]] - J[:, B[1]]) - (O[:, A[1]] - O[:, B[1]])
    return dict(seed=seed, s=float(O[-1][0]), start_m=float(N(O[0][A[0]] - O[0][B[0]])), apart_off_m=float(N(gap[-1])), apart_worst_m=float(N(gap, axis=1).max()), speed_off_ms=float(N(speed[-1])), turned_off_deg=turned(O[-1][A[2]], J[-1][A[2]]), other_off_deg=turned(O[-1][B[2]], J[-1][B[2]]), both_moved_m=float(N(J[-1][B[0]] - O[-1][B[0]])))
def finer(seed, mass):
    """DockSim.cs moves the ships in plain 0.02 s steps. The same pushes again with a fourth-order step (Runge and Kutta): if that agrees with JEOD, the plain steps are the whole difference"""
    O = rows(os.path.join(WORK, f"ours{seed}.csv")); J = docking(seed, mass, True); n = len(J); m = mass[0][0] * 1e3; I = np.array(mass[0][1:4]) * 1e3; P = np.fromfile(os.path.join(WORK, f"a{seed}.bin")).reshape(-1, 6); A, B = AT(0), AT(1); h = .02
    def cross(a, b): return np.array([a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]])
    def rate(s, p):
        X = s[6:15].reshape(3, 3); w = s[15:]; return np.concatenate([s[3:6], s[:3] * (-KERBIN / (s[:3] @ s[:3]) ** 1.5) + X.T @ p[:3] / m, -np.array([cross(w, X[:, 0]), cross(w, X[:, 1]), cross(w, X[:, 2])]).T.ravel(), (p[3:] - cross(w, I * w)) / I])
    s = np.concatenate([O[0][q] for q in A]); steps = round(J[-1][0] / h)
    for p in P[:steps]: a = rate(s, p); b = rate(s + a * h / 2, p); c = rate(s + b * h / 2, p); s = s + (a + 2 * b + 2 * c + rate(s + c * h, p)) * h / 6
    return dict(seed=seed, off_m=float(N(s[:3] - J[-1][A[0]])), off_ms=float(N(s[3:6] - J[-1][A[1]])), turned_off_deg=turned(s[6:15], J[-1][A[2]]))
def real_gravity(h, hours):
    """the real Earth's lumpy pull with Moon and Sun against a round Earth: one ship's place, and two ships 2 km apart"""
    r = 6378137 + h; v = math.sqrt(EARTH / r); i = math.radians(26); R = np.array([r, 0., 0.]); V = np.array([0, v * math.cos(i), v * math.sin(i)]); a, b = body(R, V), body(R + [0, -2000 * math.cos(i), -2000 * math.sin(i)], V); o = {}
    K = dict(mu=EARTH, a=a, b=b, stop=hours * 3600, every=300); flat = fly(f"round{h}", K); real = fly(f"real{h}", dict(K, degree=36, moon=True)); A, B = AT(0), AT(1); d = real - flat; rel = (real[:, A[0]] - real[:, B[0]]) - (flat[:, A[0]] - flat[:, B[0]])
    return [dict(minutes=float(real[k][0] / 60), place_off_km=float(N(d[k][A[0]]) / 1e3), two_ships_off_m=float(N(rel[k]))) for k in range(len(real)) if k in (1, 3, 9, len(real) - 1)]
def pair():
    """two full ships joined back to back: NASA's sums for the joined mass against Steiner's rule, and the planet's own twist on the pair"""
    m1, m2 = 720e3, 230e3; I1, I2 = np.diag([m1 * 230, m1 * 18, m1 * 230]), np.diag([m2 * 230, m2 * 18, m2 * 230]); t = math.radians(45); axes = [[math.cos(t), math.sin(t), 0], [-math.sin(t), math.cos(t), 0], [0, 0, 1]]; o = {}
    for name, mu, r in (("kerbin", KERBIN, 7e5), ("earth", EARTH, 6378137 + 203e3)):
        v = math.sqrt(mu / r); J = fly("pair_" + name, dict(mu=mu, gravity_torque=True, a=body((r, 0, 0), (0, v, 0), m1, I1.tolist(), axes), b=body((r, 30, 0), (0, v, 0), m2, I2.tolist(), axes), join=[-10.0, 0.0, 0.0, True], every=1.0, stop=3.0))[-1]
        k = 38; twist, mass, mid, I = J[k:k + 3], J[k + 3], J[k + 4:k + 7], J[k + 7:k + 16].reshape(3, 3)
        d = np.array([-10., 0, 0]); c = d * m2 / (m1 + m2); S = lambda m, x: m * (x @ x * np.eye(3) - np.outer(x, x)); ours_I = I1 + S(m1, -c) + I2 + S(m2, d - c); u = np.array(J[AT(0)[2]]).reshape(3, 3) @ J[AT(0)[0]]; R = N(u); u = u / R; ours_t = 3 * mu / R ** 3 * np.cross(u, ours_I @ u)
        o[name] = dict(mass_t=mass / 1e3, middle_m=mid.tolist(), middle_off_m=float(N(mid - c)), inertia_off=float(N(I - ours_I) / N(ours_I)), ours_inertia=ours_I.tolist(), twist_kNm=float(N(twist) / 1e3), twist_off_kNm=float(N(twist - ours_t) / 1e3))
    return o
def decay():
    """how much height the thin air takes from a parked ship on the real Earth in a day; Cd times area for nose first (2.2 x 64 m2) and broadside (2.2 x 450 m2), our estimates"""
    o = []
    for h in (203e3, 300e3, 400e3):
        r = 6378137 + h; v = math.sqrt(EARTH / r)
        for name, area in (("nose first", 2.2 * 64), ("broadside", 2.2 * 450)):
            J = fly(f"air{h:.0f}{area:.0f}", dict(mu=EARTH, drag=area, sun=[15.7, 150., 150.], a=body((r, 0, 0), (0, v * .9, v * .43589), 2e5), b=body((r, 0, 0), (0, v, 0), 2e5), stop=5400., every=300.)); A = AT(0); a = lambda l: 1 / (2 / N(l[A[0]]) - N(l[A[1]]) ** 2 / EARTH)
            o.append(dict(height_km=h / 1e3, how=name, lost_km_a_day=float((a(J[0]) - a(J[-1])) / 1e3 * 16), density=float(J[:, 37].mean())))
    return o
if __name__ == "__main__":
    what = sys.argv[2].split(",") if len(sys.argv) > 2 else ["orbits", "dock", "gravity", "pair", "air"]; f = os.path.join(WORK, "jeod.json"); o = json.load(open(f)) if os.path.exists(f) else {}; ex = ThreadPoolExecutor(int(os.environ.get("JOBS", "4")))
    if "orbits" in what:
        k = [ex.submit(orbit, n, mu, (r, 0, 0), (0, math.sqrt(mu / r) * .995, math.sqrt(mu / r) * .0998), s) for n, mu, r, s in (("kerbin", KERBIN, 7e5, 1960.), ("earth", EARTH, 6378137 + 203e3, 5310.))]; o["orbits"] = dict(kerbin=k[0].result(), earth=k[1].result())
    if "dock" in what:
        n = int(os.environ.get("DOCKINGS", "60")); out = subprocess.run(["mono", OURS, "dock", WORK] + [str(i) for i in range(1, n + 1)], capture_output=True, text=True, check=True).stdout.split("\n"); M = [[float(x) for x in np.array(l.split())[[1, 2, 3, 4]]] for l in out if l.startswith("mass")]; ok = [l for l in out if l.startswith("seed")]
        o["docked"] = sum("docked" in l for l in ok); o["dock"] = list(ex.map(lambda i: docking(i + 1, M[2 * i:2 * i + 2]), range(n))); o["finer"] = [finer(i + 1, M[2 * i:2 * i + 2]) for i in (0, 7) if i < n]
    if "gravity" in what: o["gravity"] = real_gravity(203e3, 3)
    if "pair" in what: o["pair"] = pair()
    if "air" in what: o["air"] = decay()
    json.dump(o, open(f, "w"), indent=1)
    for k in what:
        if k != "dock": print(k, json.dumps(o.get(k), indent=1))
        else:
            D = o["dock"]; print("docked", o["docked"], "of", len(D)); print({q: [round(max(x[q] for x in D), 5), round(float(np.median([x[q] for x in D])), 5)] for q in D[0] if q != "seed"}, "worst, middle"); print(o["finer"])
