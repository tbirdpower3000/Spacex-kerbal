"""python catch.py check | run | why | size: flies the booster's return and tower catch many times with everything a little different each time. Needs numpy, scipy, Mono (mcs, mono). Results go to ../out.
check: the same flight in our program and in the autopilot's own test simulator, and the one catch flown in KSP. fresh: 1,000 flights on the real Earth, with the autopilot as it is and with our suggested changes. run: 1,000 in KSP's own world.
try, tryquick: used while working on the changes, on other flights than fresh.
why: the same flights again with one group of errors at a time. size: how bad can one thing get before the catch fails?"""
import csv, json, os, pathlib, subprocess, sys, tempfile, numpy as np
from concurrent.futures import ThreadPoolExecutor
from scipy.stats import beta
H = pathlib.Path(__file__).resolve().parent.parent; O = H/"out"; O.mkdir(exist_ok=True); T = pathlib.Path(tempfile.mkdtemp()); CPU = os.cpu_count()
# name: (best, spread as one standard deviation, group, unit, where the spread comes from). "accuracy" = the project's own list in starship-measure/src/uncertainty.py
EARTH = dict(
    dry=(275, 25, "weight", "t, booster empty", "accuracy"), dryErr=(0, 2.75, "weight", "t, error in the empty weight the autopilot uses (1 %)", "assumed"), fuelErr=(0, 5, "weight", "t, fuel gauge error", "assumed"),
    heavy=(1, .1, "weight", "x turning inertia", "assumed"), guess=(1, .1, "weight", "x error in the inertia the autopilot uses", "assumed"),
    push=(1, .03, "engines", "x engine push; the autopilot isn't told", "accuracy"), isp=(1, .01, "engines", "x engine efficiency; the autopilot isn't told", "accuracy"), crook=(0, np.radians(.1), "engines", "rad, push out of line", "assumed"), lag=(.25, .08, "engines", "s for the engines to follow the throttle", "assumed"),
    cda=(79, 79*.25, "air", "m2 drag area; 79 measured on the KSP flight", "accuracy, 25 %"), liftK=(1, .25, "air", "x sideways push of the air", "assumed, same 25 %"), finK=(1, .2, "air", "x grid fin force", "assumed"),
    posErr=(0, .10, "sensors", "m, position east and north", "assumed: GPS with a base station at the tower"), upErr=(0, .15, "sensors", "m, height", "assumed: the same"), velErr=(0, .05, "sensors", "m/s", "assumed"), tiltErr=(0, np.radians(.2), "sensors", "rad", "assumed"),
    climbDrag=(1, .25, "launch", "x drag of the whole stack", "accuracy"), ship=(100, 15, "launch", "t, ship empty", "accuracy"), bfuel=(3650, 55, "launch", "t, booster fuel at liftoff", "accuracy"), sfuel=(1600, 24, "launch", "t, ship fuel", "accuracy"), cargo=(44, 10, "launch", "t", "accuracy"))
SIZE = ("crook", "posErr", "upErr", "velErr", "tiltErr"); GROUPS = ("wind", "weight", "engines", "air", "sensors", "launch")     # SIZE: the number is a size; the program draws the error itself from it
KERBIN = {**EARTH, "dry": (300, 0, "weight", "t", "game"), "ship": (180, 0, "launch", "t", "game"), "bfuel": (1500, 0, "launch", "t", "game"), "sfuel": (450, 0, "launch", "t", "game"), "cargo": (50, 29, "launch", "t, evenly 0 to 100", "ours")}
WX = json.load(open(H/"data/weather.json"))["profiles"]
def tall(p, z):      # wind speed at height z, metres
    i = max(1, min(len(p["h"])-1, int(np.searchsorted(p["h"], z)))); k = np.log(z/p["h"][i-1])/np.log(p["h"][i]/p["h"][i-1]); return float(np.hypot(*(p[c][i-1]+(p[c][i]-p[c][i-1])*k for c in "uv")))
SEED = 7077; LIMIT = 13.4; W49 = np.array([tall(p, 49) for p in WX]); GO = np.flatnonzero(W49 <= LIMIT)      # 30 mph at 162 ft: NASA's published limit for Falcon 9 with Crew Dragon
(T/"wx.txt").write_text("\n".join(";".join(",".join(map(str, p[k])) for k in ("h", "u", "v", "T", "p")) for p in WX))
def build(ap="autopilot"):
    exe = T/f"{ap}.exe"; subprocess.run(["mcs", "-optimize+", "-nowarn:219,414,162,168,169,649", f"-out:{exe}", str(H/"src/Catch.cs"), str(H/ap/"Core.cs"), str(H/"autopilot/Climb.cs"), *(str(H/"autopilot"/f) for f in ("Guard.cs", "Ship.cs", "Home.cs"))], check=True); return exe
def table(f, rows):
    k = list(rows[0]); open(f, "w").write(",".join(k)+"\n"+"\n".join(",".join(repr(float(r[x])) for x in k) for r in rows)+"\n")
def spread(mode, rows, *more):
    """splits the rows over the processor's cores, small lumps so that they finish together"""
    lumps = [rows[i:i+10] for i in range(0, len(rows), 10)]; tag = f"{mode}{np.random.default_rng().integers(1 << 40)}"
    def one(i):
        a, b = T/f"{tag}-{i}.csv", T/f"{tag}-{i}.out"; table(a, lumps[i]); subprocess.run(["mono", str(EXE), mode, str(a), *([str(T/"wx.txt")] if mode == "home" else []), str(b), *more], check=True); return [{k: v if k in ("end", "phase") else float(v) for k, v in r.items()} for r in csv.DictReader(open(b))]
    with ThreadPoolExecutor(CPU) as p: return [x for y in p.map(one, range(len(lumps))) for x in y]
def draw(n, seed, tab=EARTH, on=GROUPS, earth=1):
    """n flights. The same seed gives the same dice whatever is switched on, so that runs can be compared flight by flight"""
    g = np.random.default_rng(seed); Z = {k: np.clip(g.standard_normal(n), -3, 3) for k in tab}; w = g.choice(GO, n); s = g.integers(1, 2**31-1, n); out = []
    for i in range(n):
        c = dict(id=i, earth=earth, strict=0, seed=s[i], weather=w[i] if "wind" in on and earth else -1, windK=1, gustK=1)
        for k, (b, sd, grp, _, _) in tab.items(): c[k] = (sd if grp in on else 0) if k in SIZE else b+sd*Z[k][i]*(grp in on)
        if k_ := (tab is KERBIN): c["cargo"] = 50+(float(np.clip(Z["cargo"][i], -1.7, 1.7))/1.7*50 if "launch" in on else 0)
        c["lag"] = max(.02, c["lag"]); out.append(c)
    return out
def fly(cases, start=None):
    """the launch (or the given start: alt, vh, vv, range, prop) and then the way home"""
    if start is None: start = spread("climb", cases)
    rows = [{**c, **{k: s[k] for k in ("alt", "vh", "vv", "range", "prop")}} for c, s in zip(cases, start)]; go = [i for i, s in enumerate(start) if s.get("tsep", 1) > 0]; res = spread("home", [rows[i] for i in go]); blank = {k: v if k in ("end", "phase") else 0. for k, v in res[0].items()}; out = [{**blank, "id": float(i), "end": "nosep", "phase": "Wait"} for i in range(len(rows))]      # a booster the autopilot never lets go counts as not caught
    for i, r in zip(go, res): out[i] = r
    return start, out
def rate(res):
    k, n = sum(r["end"] == "caught" for r in res), len(res); return dict(caught=k, flights=n, pct=round(100*k/n, 1), low=round(100*float(beta.ppf(.025, k, n-k+1)) if k else 0, 1), high=round(100*float(beta.ppf(.975, k+1, n-k)) if k < n else 100, 1))      # Clopper-Pearson, 95 %
KIND = {"caught": "Caught", "dry_wait": "Ran out of fuel waiting beside the tower to line up", "dry_arms": "Ran out of fuel hovering just above the closed arms", "dry_other": "Ran out of fuel earlier", "hit": "Touched an arm or the tower", "low": "Came down below the arms with fuel left", "time": "Still flying after 15 minutes", "beside": "Landed on the ground beside the tower, as the safe approach does when something is wrong", "crashed": "Hit the ground beside the tower", "nosep": "Never let go by the launch autopilot"}
def kind(r):
    if r["end"] in ("caught", "nosep"): return r["end"]
    if r["end"] in ("beside", "crashed"): return r["end"]
    if r["left"] < 1 or r["end"] == "fuel": return "dry_arms" if r["near_s"] > 12 and r["wait_s"] < r["near_s"] else "dry_wait" if r["wait_s"] > 5 else "dry_other"
    return {"tower": "hit", "arm": "hit", "below": "low"}.get(r["end"], r["end"])
def ends(res): return {k: sum(kind(r) == k for r in res) for k in KIND if any(kind(r) == k for r in res)}
def save(name, cases, start, res):
    rows = [{**{k: v for k, v in c.items()}, **{"start_"+k: s[k] for k in ("alt", "vh", "vv", "range", "prop")}, **{k: v for k, v in r.items() if k != "id"}} for c, s, r in zip(cases, start, res)]; keys = list(rows[0])
    with open(O/name, "w") as f: f.write(",".join(keys)+"\n"); [f.write(",".join(x if isinstance(x := r[k], str) else f"{float(x):.6g}" for k in keys)+"\n") for r in rows]
def put(name, d): f = O/"results.json"; R = json.load(open(f)) if f.exists() else {}; R[name] = d; json.dump(R, open(f, "w"), indent=1); print(name, json.dumps(d))
def still(**k):      # nothing goes wrong
    c = draw(1, 0, on=())[0]; c.update(lag=0, **k); return c
if __name__ == "__main__":
    EXE = build(); do = sys.argv[1] if len(sys.argv) > 1 else "run"
    if do == "check":
        sim = T/"sim.exe"; subprocess.run(["mcs", "-nowarn:219,414,162,168", f"-out:{sim}", *(str(H/"autopilot"/f) for f in ("Core.cs", "Climb.cs", "Home.cs", "Ship.cs", "Guard.cs", "Sim.cs"))], check=True)
        said = subprocess.run(["mono", str(sim), "earth"], capture_output=True, text=True).stdout.splitlines(); a = next(l for l in said if "drag 48 lift x1 heading 90 wind 0" in l); b = next(l for l in said if "drag 90 lift x1" in l); out = []
        for l, cd in ((a, 48), (b, 90)):
            w = l.split("CAUGHT")[1].split(); s = dict(alt=57e3, vh=1350, vv=700, range=1350*42, prop=float(l.split("start")[1].split()[0])); r = fly([still(strict=1, cda=cd)], [s])[1][0]
            out.append(dict(drag=cd, theirs=dict(t=w[0], left=l.split("left   ")[1].split()[0], ignition=l.split("ignition")[1].split()[0]), ours=dict(end=r["end"], t=round(r["t"]), left=round(r["left"]), ignition=round(r["ign_h"]))))
        put("check_sim", out)
        # the catch flown in KSP, from where the game's log starts
        k = list(csv.DictReader(open(H/"data/ksp-kerbin-booster.csv"))); f = lambda r, n: float(r[n]); s0 = k[0]; first = next(r for r in k if r["phase"] == "Landing13"); s = dict(alt=f(s0, "altitude_m"), vh=(f(s0, "speed_ms")**2-f(s0, "vertical_ms")**2)**.5, vv=f(s0, "vertical_ms"), range=f(s0, "off_centre_m"), prop=f(s0, "fuel_t"))
        c = still(earth=0, dry=300, cda=79); r = fly([c], [s])[1][0]
        put("check_ksp", dict(ksp=dict(t=round(f(k[-1], "ut")-f(s0, "ut")), left=f(k[-1], "fuel_t"), ign_h=f(first, "above_target_m"), ign_v=f(first, "speed_ms"), off=f(k[-1], "off_centre_m"), speed=f(k[-1], "speed_ms"), burn=round(f(k[-1], "ut")-f(first, "ut"))), ours={x: round(r[x], 2) for x in ("t", "left", "ign_h", "ign_v", "off", "speed", "burn")}, end=r["end"]))
    if do == "pilot": c = draw(80, 5); s, r = fly(c); print(rate(r), ends(r)); [print({k: v if isinstance(v, str) else round(v, 1) for k, v in x.items()}) for x in r if x["end"] != "caught"]

    if do == "run":
        for name, tab, earth in (("kerbin", KERBIN, 0),):
            c = draw(1000, SEED, tab, GROUPS if earth else ("weight", "engines", "air", "launch"), earth)
            if not earth: [x.update(dryErr=0, fuelErr=0, heavy=1, guess=1, push=1, isp=1, crook=0, lag=0, climbDrag=1) for x in c]      # KSP knows its own weights and engines exactly and has no wind; only the cargo and the air's grip differ
            s, r = fly(c); save(f"{name}.csv", c, s, r); P = lambda k: [round(float(x), 1) for x in np.percentile([y[k] for y in r if y["end"] == "caught"], (5, 50, 95))]
            put(name, dict(rate(r), ends=ends(r), left=P("left"), off=[round(float(x), 2) for x in np.percentile([y["off"] for y in r if y["end"] == "caught"], (5, 50, 95))], swung=sum(y["swing"] > 20 for y in r), swung_missed=sum(y["swing"] > 20 and y["end"] != "caught" for y in r), weather_ok=len(GO), weather=len(WX)))
    if do == "why":
        n = 240; out = {}
        for g in GROUPS:
            for how, on in (("only", (g,)), ("without", tuple(x for x in GROUPS if x != g))):
                c = draw(n, SEED, on=on) if n == 1000 else draw(1000, SEED, on=on)[:n]
                if any(x in on for x in ("weight", "engines", "launch")): s, r = fly(c)
                else: s0 = spread("climb", c[:1])*n; s, r = fly(c, s0)
                out[f"{how} {g}"] = dict(rate(r), ends=ends(r), swung=sum(y["swing"] > 20 for y in r)); put("why", out)

    if do in ("try", "tryquick"):  # needs out/earth.csv      # the same flights with our suggested changes to the guidance (autopilot-try/Core.cs). The launch is not flown again, so both start alike
        rows = [{k: (v if k in ("end", "phase") else float(v)) for k, v in r.items()} for r in csv.DictReader(open(O/"earth.csv"))]; back = {"alt": "start_alt", "vh": "start_vh", "vv": "start_vv", "range": "start_range", "prop": "start_prop"}
        if do == "tryquick": rows = [r for r in rows if r["end"] != "caught"][:60]+[r for r in rows if r["end"] == "caught"][:20]
        c = draw(1000, SEED); c = [c[int(r["id"])] for r in rows]; st = [{k: r[b] for k, b in back.items()} for r in rows]; EXE = build("autopilot-try"); _, r = fly(c, st); print(rate(r), ends(r)); print("before", rate(rows), ends(rows))
        for x, y in zip(r, rows):
            if x["end"] != "caught" and do == "tryquick": print(int(x["id"]), kind(y), "->", kind(x), {k: round(x[k], 1) for k in ("left", "off", "height", "speed", "lean", "ign_h", "burn", "swing", "wait_s", "near_s", "off_100m")})
        if do == "try": save("earth-try.csv", c, st, r); put("try", dict(rate(r), ends=ends(r), fixed=sum(x["end"] == "caught" != y["end"] for x, y in zip(r, rows)), broken=sum(y["end"] == "caught" != x["end"] for x, y in zip(r, rows)), left=[round(float(v), 1) for v in np.percentile([x["left"] for x in r if x["end"] == "caught"], (5, 50, 95))]))
    if do == "fresh":      # 1,000 new flights that nobody looked at while the changes were made, flown by both
        c = draw(1000, SEED); st = json.load(open(H/"climbs.json")) if (H/"climbs.json").exists() else None; out = {}; R = {}
        for ap in ("autopilot", "autopilot-try"): EXE = build(ap); st, R[ap] = fly(c, st); save(f"fresh-{ap}.csv", c, st, R[ap]); out[ap] = dict(rate(R[ap]), ends=ends(R[ap]), swung=sum(y["swing"] > 20 for y in R[ap]), left=[round(float(v), 1) for v in np.percentile([x["left"] for x in R[ap] if x["end"] == "caught"], (5, 50, 95))])
        a, b = R.values(); out["fixed"] = sum(x["end"] != "caught" and y["end"] == "caught" for x, y in zip(a, b)); out["broken"] = sum(x["end"] == "caught" and y["end"] != "caught" for x, y in zip(a, b)); put("fresh", out)
        k = draw(300, 11, KERBIN, ("weight", "engines", "air", "launch"), 0); [x.update(dryErr=0, fuelErr=0, heavy=1, guess=1, push=1, isp=1, crook=0, lag=0, climbDrag=1) for x in k]; s, r = fly(k); put("kerbin_try", dict(rate(r), ends=ends(r)))
    if do == "size":
        out = {}
        for name, up in (("standard", {}), ("gps_wide_area", dict(posErr=.41, upErr=.65)), ("drag_170", None)):
            c = draw(1000, SEED)[:240]; [x.update(up if up is not None else dict(cda=x["cda"]/79*170)) for x in c]; s, r = fly(c); out[name] = dict(rate(r), ends=ends(r)); put("size", out)
