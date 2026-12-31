"""Writes flights.js, the recordings behind the replay page.   python build.py [<starship-measure folder>]
Flight 16 comes from ../starship-sim/data (webcast readings by Flight Replay, MIT). The KSP flights come from the flight library in starship-measure.
To add a KSP flight for good: take it into the library first (starship-measure/src/library.py add), then add a line to KSP below."""
import csv, json, pathlib, sys
H = pathlib.Path(__file__).resolve().parent; M = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else H.parent/"starship-measure"
rows = lambda p: list(csv.DictReader(open(p)))
num = lambda x: float(x) if x not in ("", None) else None

def thin(T, step):
    """at most one reading per step seconds, always keeping the first, the last and both sides of a gap"""
    out = []
    for i, r in enumerate(T):
        gap = 0 < i < len(T)-1 and (T[i+1][0]-r[0] > 5 or r[0]-T[i-1][0] > 5)
        if not out or i == len(T)-1 or gap or r[0]-out[-1][0] >= step-1e-6: out.append(r)
    return out
# one reading: [seconds since liftoff, speed m/s, height m, 1 if the speed is unsure + 2 if the height is unsure]
def real(stage, a, b, step=1):
    T = []
    for r in rows(H.parent/"starship-sim/data/flight16.csv"):
        t = float(r["t_s"])
        if r["stage"] != stage or not a <= t <= b: continue
        how = dict(x.split(":") for x in r["provenance"].split(";")); v, h = num(r["speed_kmh"]), num(r["alt_km"])
        if v is None and h is None: continue
        T.append([t, None if v is None else round(v/3.6, 1), None if h is None else round(h*1000), (how["speed"] not in ("read", "filled")) + 2*(how["alt"] not in ("read", "filled"))])
    return thin(T, step)
def ksp(name, shift=0): return [[round(float(r["t_s"])+shift, 2), round(float(r["speed_ms"]), 1), round(float(r["altitude_m"])), 0] for r in rows(M/f"library/tracks/{name}.csv")]
def split(climb, h):
    """when the climb passed height h: the booster's own recording starts there, on a clock of its own"""
    a, b = next(((p, q) for p, q in zip(climb, climb[1:]) if p[2] <= h <= q[2]), climb[-2:]); return a[0]+(h-a[2])*(b[0]-a[0])/(b[2]-a[2])

F = [dict(id="flight16", name="SpaceX Flight 16", world="Earth", split=145, stack=[], booster=real("booster", 0, 392), ship=real("ship", 0, 610)+real("ship", 79000, 81089, 6),
     marks=[[145, "Hot staging"], [376, "Booster landing burn"], [392, "Booster caught"], [487, "Ship engines off"]], ends=dict(booster=[392, "caught", "Caught by the tower"], ship=[81089, "caught", "Caught by the tower"]))]
KSP = [dict(id="kerbin-2", name="Kerbin, launch to landing", world="Kerbin", climb="ksp-bc1b1b7c", booster="ksp-7756afa5", ship="ksp-536c1a0f", off=259.3, ends=dict(booster=["caught", "Caught, 0.46 m off centre", 426.2], ship=["crashed", "Out of fuel, hit the ground"]), note="Flown 31 December 2026, by hand at first and then on autopilot."),
       dict(id="kerbin-1", name="Kerbin, first booster catch", world="Kerbin", climb="ksp-kerbin-1", booster="ksp-kerbin-booster-1", ends=dict(booster=["caught", "Caught, 0.44 m off centre"]), note="Flown 31 December 2026 on autopilot. Time warp left a gap of 160 seconds in the booster's recording, and Starship wasn't recorded after separation."),
       dict(id="earth-1", name="Real Earth, first launch", world="Earth", climb="ksp-earth-1", booster=None, ends={}, note="Flown 31 December 2026 in KSP with Real Solar System, the first 30 seconds or so by hand, without cargo. The recording stops 2 minutes 27 seconds in. The booster's return isn't shown: only 29 seconds of it were kept.")]
for k in KSP:
    c = ksp(k["climb"]); f = dict(id=k["id"], name=k["name"], world=k["world"], note=k["note"]); s = 128.0; b = []
    if k["booster"]: b = ksp(k["booster"]); at = split(c, b[0][2]); shift = at-b[0][0]; b = ksp(k["booster"], shift); s = max((x for x in c), key=lambda x: x[1] if x[0] < at+1 else 0)[0]
    up = [x for x in c if x[0] <= s]; f.update(split=round(s, 1), stack=[], booster=thin(up+[x for x in c if s < x[0] < b[0][0]]+b if b else up, 1), ship=thin(c+(ksp(k["ship"]) if k.get("ship") else []), 1))
    f["ends"] = {w: [e[2] if len(e) > 2 else round(f[w][-1][0], 1)]+e[:2] for w, e in k["ends"].items()}; f["marks"] = [[f["split"], "Separation"]]+([[round(f["ends"]["booster"][0]), "Booster caught"]] if b else [])+([[k["off"], "Ship engines off"]] if k.get("off") else [])
    F.append(f)
for f in F: del f["stack"]
out = "// Made by build.py. Flight 16: webcast readings by Flight Replay, https://github.com/egnaro9/flight-replay (MIT, copyright Erik Hill). Not SpaceX data.\nconst FLIGHTS = [\n" + ",\n".join(json.dumps(f, separators=(",", ":")) for f in F) + "\n];\nif (typeof module !== 'undefined') module.exports = FLIGHTS;\n"
(H/"flights.js").write_text(out)
for f in F: print(f["id"], "split", f["split"], "booster", len(f["booster"]), f["booster"][-1][0], "ship", len(f["ship"]), f["ship"][-1][0], f["marks"])
