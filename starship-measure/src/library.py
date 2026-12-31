"""The flight library: every flight we know of, real, in KSP or simulated, with its score. It only grows.
python library.py add <PluginData folder> [note]    takes in what the recorder saved in the game (GameData/StarshipMeasure/PluginData)
python library.py add-sim <name> <planet> <cargo t> [note]    keeps a run that simtrace.py left in ../out/sim
python library.py score                              works out every score again and prints the table
python library.py test                               tries it all in a temporary folder
flights.csv: one line per flight. tracks/: seconds, speed and height of each. scores.csv: error against real Flight 16, with its uncertainty. landings.csv: every landing.
Only numbers and our own craft names go in: the repository is public. Adding the same flight twice changes nothing."""
import bisect, csv, hashlib, json, math, pathlib, shutil, sys, numpy as np
H = pathlib.Path(__file__).resolve().parent.parent; S = H.parent; L = H/"library"
COLS = ("id", "when", "kind", "world", "part", "craft", "pilot", "cargo_t", "autopilot", "ship_build", "track", "note"); SCORE = ("id", "seconds", "speed_bias_kmh", "speed_rms_kmh", "speed_pct", "alt_bias_km", "alt_rms_km", "alt_pct", "speed_unsure_kmh", "alt_unsure_km")
MARK = (30, 60, 90, 120); OURS = ("Starship", "Super Heavy", "F-104")
def table(p): return list(csv.DictReader(open(p))) if p.exists() else []
def save(p, cols, rows):
    with open(p, "w", newline="") as f: w = csv.DictWriter(f, cols, extrasaction="ignore", lineterminator="\n"); w.writeheader(); w.writerows(rows)
def craft(n, role=""): return "Super Heavy" if role == "booster" else next((k for k in OURS if n.startswith(k)), "other")
def put(row, t, v, h):
    F = table(L/"flights.csv")
    if any(r["id"] == row["id"] for r in F): return False
    (L/"tracks").mkdir(parents=True, exist_ok=True); row["track"] = f"tracks/{row['id']}.csv"; (L/row["track"]).write_text("t_s,speed_ms,altitude_m\n"+"".join(f"{a:.2f},{b:.2f},{c:.0f}\n" for a, b, c in zip(t, v, h))); save(L/"flights.csv", COLS, F+[row]); return True
def builds():
    """our plugins' fingerprints -> the name of the build, where that build was kept"""
    return {hashlib.sha256(p.read_bytes()).hexdigest()[:12]: p.parts[-5] for p in sorted((S/"starship-mod/release").glob("*/GameData/StarshipV3/Plugins/*.dll"))}
def add(folder, note=""):
    folder = pathlib.Path(folder); B = table(folder/"builds.csv"); W = [b["when"] for b in B]; known = builds(); n = 0
    for p in sorted((folder/"flights").glob("*.csv")):
        R = [r for r in csv.DictReader(open(p)) if None not in r.values()]
        if len(R) < 20: continue
        d, c, name = p.stem.split("_", 2); when = f"{d} {c.replace('-', ':')}"; i = bisect.bisect_right(W, when)-1; b = B[i] if i >= 0 else {}; q = lambda k: known.get(b.get(k, ""), b.get(k, "")); role = R[0]["role"]; up = float(R[0]["t_s"]) < 15 and role in ("stack", "ship")
        n += put(dict(id="ksp-"+hashlib.sha256(p.name.encode()).hexdigest()[:8], when=when, kind="KSP", world=R[0]["world"], part="climb" if up else f"{role} flight", craft=craft(name, role), pilot="/".join(sorted({r["pilot"] for r in R if r["pilot"]})), autopilot=q("autopilot"), ship_build=q("ship"), note=note), *np.array([[float(r[k]) for k in ("t_s", "speed_ms", "altitude_m")] for r in R]).T)
    old = table(L/"landings.csv"); new = table(folder/"landings.csv"); seen = {(r["when"], r["role"]) for r in old}
    for r in new: r["craft"] = craft(r["craft"], r["role"])
    new = [r for r in new if (r["when"], r["role"]) not in seen]
    if new: save(L/"landings.csv", list(new[0]), old+new)
    return n, len(new)
def score():
    P = []; U = json.load(open(H/"out/results.json"))["real"]["reading_error"]; ref = np.array([[float(r[k]) for k in ("t_s", "speed_ms", "altitude_m")] for r in table(L/"tracks/real-16.csv")]).T
    for r in table(L/"flights.csv"):
        if r["part"] != "climb" or r["world"] != "Earth" or r["id"] == "real-16": continue
        t, v, h = np.array([[float(x[k]) for k in ("t_s", "speed_ms", "altitude_m")] for x in table(L/r["track"])]).T; g = np.array([x for x in range(10, 125) if t[0] <= x <= t[-1] and abs(t-x).min() < 3])
        if len(g) < 30: continue
        a, b = np.interp(g, ref[0], ref[1])*3.6, np.interp(g, ref[0], ref[2])/1e3; dv, dh = np.interp(g, t, v)*3.6-a, np.interp(g, t, h)/1e3-b; q = lambda x: math.sqrt(float((x**2).mean())); u = [q(np.interp(g, MARK, [U[str(m)][k] for m in MARK])) for k in ("speed_kmh", "alt_km")]
        P.append(dict(id=r["id"], seconds=len(g), speed_bias_kmh=round(dv.mean(), 1), speed_rms_kmh=round(q(dv), 1), speed_pct=round(100*q(dv)/a.mean(), 1), alt_bias_km=round(dh.mean(), 2), alt_rms_km=round(q(dh), 2), alt_pct=round(100*q(dh)/b.mean(), 1), speed_unsure_kmh=round(u[0], 1), alt_unsure_km=round(u[1], 2)))
    save(L/"scores.csv", SCORE, P); return P
def track(p, k=("t_s", "speed_ms", "altitude_m")): return np.array([[float(r[x]) for x in k] for r in table(p)]).T
def add_sim(name, world, cargo, note=""): d = (H/f"out/sim/{name}.csv").read_bytes(); return put(dict(id=f"sim-{hashlib.sha256(d).hexdigest()[:8]}", kind="simulator", world=world, part="climb", craft="Starship", pilot="autopilot", cargo_t=cargo, note=note), *track(H/f"out/sim/{name}.csv"))
def seed():          # what we had before the recorder existed
    for f, d in ((12, ""), (13, ""), (14, ""), (15, ""), (16, "")):
        R = [r for r in table(S/f"starship-sim/data/flight{f}.csv") if r["stage"] == "booster" and r["provenance"] == "speed:read;alt:read" and r["speed_kmh"] and r["alt_km"]]; put(dict(id=f"real-{f}", kind="real", world="Earth", part="climb", craft="Starship", note=f"Flight {f}, booster's climb and return, webcast readings by Flight Replay (MIT, Erik Hill)"), *np.array([(float(r["t_s"]), float(r["speed_kmh"])/3.6, float(r["alt_km"])*1e3) for r in R]).T)
    for n, w, note in (("earth", "Earth", "first real-Earth launch, about 30 s straight up by hand first"), ("kerbin", "Kerbin", "")): put(dict(id=f"ksp-{n}-1", when="2026-12-31", kind="KSP", world=w, part="climb", craft="Starship", pilot="autopilot/hand" if n == "earth" else "autopilot", cargo_t=0, note=(note+"; " if note else "")+"from the game's log"), *track(H/f"data/ksp-{n}-1.csv"))
    t, v, h = track(H/"data/ksp-kerbin-booster.csv", ("ut", "speed_ms", "altitude_m")); put(dict(id="ksp-kerbin-booster-1", when="2026-12-31", kind="KSP", world="Kerbin", part="booster flight", craft="Super Heavy", autopilot="hud-3", note="caught by the tower, 0.44 m off centre; seconds from separation, time warp left a gap"), t-t[0], v, h)
    for n, w, note in (("launch-earth", "earth", "automatic"), ("launch-earth-hand", "earth", "first 30.5 s straight up, as the KSP flight"), ("launch-kerbin", "kerbin", "automatic")):
        if (H/f"out/sim/{n}.csv").exists(): add_sim(n, w.title(), 0, note)      # made by measure.py
def test():
    global L
    import tempfile; T = pathlib.Path(tempfile.mkdtemp()); L = T/"library"; seed(); n = len(table(L/"flights.csv")); seed(); assert len(table(L/"flights.csv")) == n, "the same flight went in twice"
    P = T/"game"; (P/"flights").mkdir(parents=True); (P/"builds.csv").write_text("when,ship,autopilot,recorder\n2027-01-01 00:00:00,aaa,bbb,ccc\n2027-01-03 00:00:00,ddd,eee,fff\n"); (P/"landings.csv").write_text("when,craft,role,world,end\n2027-01-02 10:09:00,Somebody's ship,booster,Earth,caught\n")
    (P/"flights/2027-01-02_10-00-00_Somebody_s ship.csv").write_text("t_s,world,role,pilot,speed_ms,altitude_m\n"+"".join(f"{t},Earth,stack,autopilot,{v},{h}\n" for t, v, h in track(H/"data/ksp-earth-1.csv").T))
    assert add(P) == (1, 1) and add(P) == (0, 0), "adding"; r = table(L/"flights.csv")[-1]; assert r["craft"] == "other" and r["autopilot"] == "bbb" and "Somebody" not in "".join(p.read_text() for p in L.rglob("*.csv")), r
    s = {x["id"]: x for x in score()}; assert abs(s[r["id"]]["speed_rms_kmh"]-104) < 3 and s[r["id"]] == {**s["ksp-earth-1"], "id": r["id"]}, s; shutil.rmtree(T); print("ALL AS EXPECTED")
if __name__ == "__main__":
    c = sys.argv[1:]
    if c[:1] == ["test"]: test()
    elif c[:1] == ["add"]: print("%d new flights, %d new landings" % add(*c[1:])); score()
    elif c[:1] == ["add-sim"]: print("kept" if add_sim(*c[1:]) else "already there"); score()
    elif c[:1] == ["seed"]: seed(); score()
    elif c[:1] == ["score"]:
        for p in score(): print(p)
    else: print(__doc__)
