"""Flies Starship V4 in the autopilot's own simulator, with the same guidance as the game. Needs Mono.   python sim4.py [folder to keep the simulator in]   (about 5 minutes on four processors)
Sim.cs is not changed: a copy gets V4's figures from v4.py. Nothing is tuned to reach SpaceX's numbers: what comes out is written to flights.json.
Taken from V3 and scaled by length or weight (E): drag, side lift, turning inertia. Not modelled: heating, wind, tower contact."""
import concurrent.futures as cf, json, math, os, pathlib, re, subprocess, sys, tempfile
import v4, stats
H = pathlib.Path(__file__).resolve().parent; A = H / "../../starship-mod/src/autopilot"
v4.setup(); T = {w: stats.TUNE[w] for w in ("earth", "kerbin")}; (SE, BE), (SK, BK) = (v4.dry(w) for w in ("earth", "kerbin"))
LONG, TALL = v4.SHIP_4 / v4.SHIP_H, v4.BOOST_4 / v4.BOOSTER_H      # how much longer: more side to the air, harder to turn
def engine(w):
    s, v = T[w]["sl"], T[w]["vac"]; return dict(sl=s["sl"], up=s["sl"] * s["isp"][0] / s["isp"][1], i0=s["isp"][0], i1=s["isp"][1], vac=v["vac"], v0=v["isp"][0], v1=v["isp"][1])
E, K = engine("earth"), engine("kerbin")
def booster(e, dry): return f"new Booster {{ dry = {dry:.1f}, f1Sl = {e['sl']:.1f}, f1Vac = {e['up']:.1f}, ispSl = {e['i1']}, ispVac = {e['i0']} }}"
def source():
    s = (A / "Sim.cs").read_text()
    def sub(old, new, n):
        nonlocal s; assert s.count(old) == n, f"Sim.cs has changed, {s.count(old)} places like: {old}"; s = s.replace(old, new)
    lo = lambda e: e["vac"] * e["v1"] / e["v0"]; arm = 17 * LONG; sin = round(math.sin(math.radians(v4.GIMBAL)), 4)
    sub("new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 }", booster(E, BE), 3); sub(": new Booster()", ": " + booster(K, BK), 3)
    sub("(earth ? 100 : 180)", f"(earth ? {SE:.1f} : {SK:.1f})", 3); sub("(ea ? 100 : 180)", f"(ea ? {SE:.1f} : {SK:.1f})", 1)
    sub("fuel = earth ? 1600 : 450, prop = earth ? 3650 : 1500", "fuel = earth ? %s : %s, prop = earth ? %s : %s" % (T["earth"]["ship_prop"] - 12, T["kerbin"]["ship_prop"] - 12, T["earth"]["boost_prop"], T["kerbin"]["boost_prop"]), 1)
    sub("low6 = earth ? 2451.7 * 3 + 852 * 3 : 5169", f"sets = 3, hang = 59.9, size = {LONG:.3f}, low6 = earth ? {3 * E['sl'] + 6 * lo(E):.0f} : {3 * K['sl'] + 6 * lo(K):.0f}", 2); sub("low6 = all,", f"low6 = all, sets = 3, size = {LONG:.3f},", 2)
    sub("(earth ? 852 * 3 : 1269)", f"(earth ? {6 * lo(E):.0f} : {6 * lo(K):.0f})", 1); sub("(ea ? 852 * 3 : 1269)", f"(ea ? {6 * lo(E):.0f} : {6 * lo(K):.0f})", 1)
    sub("2451.7 * 3 : 3900", f"{3 * E['sl']:.0f} : {3 * K['sl']:.0f}", 4)
    sub("one = earth ? 2576.8 + (2451.7 - 2576.8) * pp : 1430 - 130 * pp, vac = earth ? 2697 * (1 - .684 * pp) : 1500 * (1 - .718 * pp)",
        f"one = earth ? {E['up']:.1f} - {E['up'] - E['sl']:.1f} * pp : {K['up']:.1f} - {K['up'] - K['sl']:.1f} * pp, vac = earth ? {E['vac']:.1f} * (1 - .684 * pp) : {K['vac']} * (1 - .718 * pp)", 2)
    sub("f6 = f3 + 3 * vac", "f6 = f3 + 6 * vac", 2); sub("w6 = w3 + 3 * Flow(earth, true)", "w6 = w3 + 6 * Flow(earth, true)", 2); sub("f2 = 3 * vF", "f2 = 6 * vF", 1)
    sub("slF = earth ? 2451.7 : 1300", f"slF = earth ? {E['sl']:.1f} : {K['sl']}", 1); sub("if (!earth) slF = 1300;", "", 1); sub("vF = earth ? 2697 : 1500", f"vF = earth ? {E['vac']:.1f} : {K['vac']}", 1)
    sub("earth ? 2697 / 3727.0 : 1500 / 3481.0", f"earth ? {E['vac']:.1f} / 3727.0 : {K['vac']} / 3481.0", 1); sub("earth ? 2576.8 / 3432 : 1430 / 3236.0", f"earth ? {E['up']:.1f} / 3432 : {K['up']:.1f} / 3236.0", 1)
    sub("earth ? 3 * 2576.8 + 3 * 2697 : 3 * 1430 + 3 * 1500", f"earth ? {3 * E['up'] + 6 * E['vac']:.0f} : {3 * K['up'] + 6 * K['vac']:.0f}", 1)
    sub("I = m * 230", f"I = m * {230 * LONG ** 2:.0f}", 2); sub("(dry + 40) * 230", f"(dry + 40) * {230 * LONG ** 2:.0f}", 1); sub("(dr + 40) * 230", f"(dr + 40) * {230 * LONG ** 2:.0f}", 1); sub(".259 * 17", f"{sin} * {arm:.1f}", 6)
    sub("(195000 + 300 * prop) * b.dry / 300", f"{TALL ** 2:.3f} * (195000 + 300 * prop) * b.dry / 300", 1); sub("I = 195000 + 300 * prop", f"I = {TALL ** 2:.3f} * (195000 + 300 * prop)", 1); sub("comUp = 27", f"comUp = {27 * TALL:.1f}", 1)
    sub("cda = 60 + 330 * sn", f"cda = {LONG:.3f} * (60 + 330 * sn)", 1); sub("cda = 390,", f"cda = {390 * LONG:.0f},", 1); sub("cda = 390 * .6", f"cda = {234 * LONG:.0f}", 1); sub("cda = 235", f"cda = {235 * LONG:.0f}", 1)
    sub("da = kd *", f"da = {LONG:.3f} * kd *", 2); sub("li = -kn *", f"li = -{LONG:.3f} * kn *", 1); sub("li = kl *", f"li = {LONG:.3f} * kl *", 1)
    sub("push = Climb.Push(w) }", f"push = Climb.Push(w), lowest = Climb.Lowest(w, {LONG:.3f}) }}", 1)
    sub("new[] { 0.0, 20, 100 }", "new[] { 0.0, 100, 200 }", 1); sub("F0 = e ? 60 : 100;", "F0 = e ? 80 : 135;", 1)
    sub("return earth ? 42 : 110;", "return earth ? TE50 : TK50;", 1); sub("return earth ? 25 : 64;", "return earth ? TE0 : TK0;", 1); sub("static int calcBad;", "static double TE0 = 32, TE50 = 49, TK0 = 91, TK50 = 148; static int calcBad;", 1)
    return s
def build(folder):
    f = pathlib.Path(folder); f.mkdir(exist_ok=True); (f / "Sim4.cs").write_text(source())
    r = subprocess.run(["mcs", "-nowarn:219,414,162,168", f"-out:{f}/sim4.exe", str(f / "Sim4.cs"), *(str(A / n) for n in ("Core.cs", "Climb.cs", "Home.cs", "Ship.cs"))], capture_output=True, text=True); assert r.returncode == 0, r.stdout + r.stderr; return f / "sim4.exe"
JOBS = ["launch", "plane", "apart", "earth", "0 4", "4 8", "8 12", "12 16", "16 20", "down", "home k", "home e", "home karms", "home earms", "home fuel", "hand"]
def fly(exe, jobs=JOBS):
    def one(j): return j, subprocess.run(["mono", str(exe), *j.split()], capture_output=True, text=True).stdout
    with cf.ThreadPoolExecutor(os.cpu_count()) as p: return dict(p.map(one, jobs))
def told(out):
    """what the flights say, in a file small enough to read"""
    num = lambda t, p: float(re.search(p, t).group(1)); L = []; text = out["launch"].splitlines(); home = [l for l in text if l.startswith("[calculated")]
    for l, b in zip([l for l in text if "lets go" in l], home):
        L.append(dict(world="earth" if l.startswith("Earth") else "kerbin", cargo_t=round(num(l, r"with (\d+) t")), separation_km=num(l, r"T\+\d+ s, (\d+) km"), orbit="Orbit" in l and "NOT" not in l, ship_fuel_left_t=num(l, r"(\d+) t of ship fuel left"),
            booster="caught" if " CAUGHT " in b else "lost", booster_fuel_kept_t=num(b, r"start +(\d+)"), booster_fuel_left_t=num(b, r"start +\d+ +left +(\d+)")))
    arms = out["home earms"] + out["home karms"]; every = [l for l in arms.splitlines() if l.startswith("return")]; good = sum("CAUGHT" in l for l in every); down = sum("landed on the ground" in l and "<--" not in l for l in every)
    odd = [l[:l.index("  <--")] for t in out.values() for l in t.splitlines() if "<--" in l]
    return dict(launches=L, ship_home=f"caught in {good} of {len(every)} flights" + (f", {down} landed beside the tower" if down else ""), missed=odd)
if __name__ == "__main__":
    folder = sys.argv[1] if len(sys.argv) > 1 else tempfile.mkdtemp(); out = fly(build(folder)); r = told(out); (H / "../flights.json").write_text(json.dumps(r, indent=1) + "\n")
    for j, t in out.items(): (pathlib.Path(folder) / (j.replace(" ", "_") + ".log")).write_text(t); print("==", j, "|", t.strip().splitlines()[-1][:300] if t.strip() else "nothing")
    print(*(f"missed: {l}" for l in r["missed"]), sep="\n")
