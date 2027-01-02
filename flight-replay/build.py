"""Writes flights.js, the recordings behind the replay page.   python build.py [<starship-measure folder>]
The real flights come from ../starship-sim/data (webcast readings by Flight Replay, MIT). The KSP flights come from the flight library in starship-measure,
and the simulator's from library/simulated there (starship-measure/src/simflight.py makes them).
To add a KSP flight for good: take it into the library first (starship-measure/src/library.py add), then add a line to KSP below."""
import csv, json, pathlib, sys
H = pathlib.Path(__file__).resolve().parent; M = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else H.parent/"starship-measure"
rows = lambda p: list(csv.DictReader(open(p)))
num = lambda x: float(x) if x not in ("", None) else None

def thin(T, step):
    """at most one reading per step seconds, always keeping the first, the last and both sides of a gap"""
    out = []
    for i, r in enumerate(T):
        if out and i == len(T)-1 and r[0] <= out[-1][0]: out.pop()  # two readings in the last tenth of a second
        gap = 0 < i < len(T)-1 and (T[i+1][0]-r[0] > 5 or r[0]-T[i-1][0] > 5)
        if not out or i == len(T)-1 or gap or r[0]-out[-1][0] >= step-1e-6: out.append(r)
    return out
# one reading: [seconds since liftoff, speed m/s, height m, 1 if the speed is unsure + 2 if the height is unsure]
def real(stage, a, b, step=1, flight=16):
    T = []
    for r in rows(H.parent/f"starship-sim/data/flight{flight}.csv"):
        t = float(r["t_s"])
        if r["stage"] != stage or not a <= t <= b: continue
        how = dict(x.split(":") for x in r["provenance"].split(";")); v, h = num(r["speed_kmh"]), num(r["alt_km"])
        if v is None and h is None: continue
        T.append([t, None if v is None else round(v/3.6, 1), None if h is None else round(h*1000), (how["speed"] not in ("read", "filled")) + 2*(how["alt"] not in ("read", "filled"))])
    return thin(T, step)
def ksp(name, shift=0): return [[round(float(r["t_s"])+shift, 2), round(float(r["speed_ms"]), 1), round(float(r["altitude_m"])), 0] for r in rows(M/f"library/tracks/{name}.csv")]
def drag(name, end):
    """expected and actual slowing of Starship's fall, g, every 4 seconds: [seconds before the end, height, expected, actual]. Made by starship-measure/src/drag.py"""
    R = [[-float(r["to_ground_s"])+end, float(r["altitude_m"]), float(r["expected_g"]), float(r["actual_g"])] for r in rows(M/f"library/drag/{name}.csv")]
    return [[round(a, 1), round(b), round(c, 3), round(d, 3)] for a, b, c, d in thin(R, 4)]
def split(climb, h):
    """when the climb passed height h: the booster's own recording starts there, on a clock of its own"""
    a, b = next(((p, q) for p, q in zip(climb, climb[1:]) if p[2] <= h <= q[2]), climb[-2:]); return a[0]+(h-a[2])*(b[0]-a[0])/(b[2]-a[2])

F = [dict(id="flight16", kind="real", when="21 to 22 December 2026", name="SpaceX Flight 16", world="Earth", split=145, stack=[], booster=real("booster", 0, 392), ship=real("ship", 0, 610)+real("ship", 79000, 81089, 6),
     marks=[[145, "Hot staging"], [376, "Booster landing burn"], [392, "Booster caught"], [487, "Ship engines off"]], ends=dict(booster=[392, "caught", "Caught by the tower"], ship=[81089, "caught", "Caught by the tower"]))]
EARTH = "in KSP with Real Solar System, on autopilot, without cargo. Super Heavy flew home by calculation, not live, so its return isn't shown. "
KSP = [dict(id="earth-4", sim="sim-v4-earth", name="Real Earth, crewed Starship V4, launch to crash", world="Earth", climb="ksp-5a2e9e7d", booster=None, ship="ksp-5a2e9e7d", sep=128.5, off=440.0, drag="ksp-5a2e9e7d", ends=dict(ship=["crashed", "Hit the ground 794 km short of the tower"]),
            say="The air slowed your Starship V4 1.7 times as hard high up as its autopilot expected, so it came down 794 km short.",
            note="V4's first flight, 31 December 2026 " + EARTH + "V4 is a longer rocket than the V3 of Flight 16, so its climb differs. Like the refueled ship it never lit its landing engines: the ground there is about 1,800 m higher than the autopilot counted."),
       dict(id="earth-3", name="Real Earth, refueled Starship, launch to crash", world="Earth", climb="ksp-d856b54c", booster=None, ship="ksp-daa8d7f9", sep=132.4, off=457.6, drag="ksp-daa8d7f9", ends=dict(ship=["crashed", "Hit the ground 972 km short of the tower"]),
            say="The air slowed your Starship almost twice as hard high up as its autopilot expected, so it came down 972 km short.",
            note="Flown 31 December 2026 " + EARTH + "In between Starship took on 112 t of fuel in orbit. It never lit its landing engines, because the autopilot counted height from the tower and the ground there is 2,290 m higher."),
       dict(id="earth-2", name="Real Earth, tanker, launch to crash", world="Earth", climb="ksp-a459d6cc", booster=None, ship="ksp-5c915ab5", shift=61128.24, down=114185.9, sep=133.4, off=479.4, drag="ksp-5c915ab5", ends=dict(ship=["crashed", "Came down about 1,170 km short, too fast, and tipped over"]),
            say="The air slowed your tanker almost twice as hard high up as its autopilot expected, so it came down about 1,170 km short.",
            note="Flown 31 December 2026 " + EARTH + "In between it docked and gave 112 t of fuel to the other Starship. From about 25 km down it no longer flew belly first, because its flaps couldn't hold the nose of a nearly empty ship, so the drag chart stops there. Its engines did slow it to 13 m/s."),
       dict(id="kerbin-2", name="Kerbin, launch to landing", world="Kerbin", climb="ksp-bc1b1b7c", booster="ksp-7756afa5", ship="ksp-536c1a0f", off=259.3, ends=dict(booster=["caught", "Caught, 0.46 m off centre", 426.2], ship=["crashed", "Out of fuel, hit the ground"]), note="Flown 31 December 2026, by hand at first and then on autopilot."),
       dict(id="kerbin-1", name="Kerbin, first booster catch", world="Kerbin", climb="ksp-kerbin-1", booster="ksp-kerbin-booster-1", ends=dict(booster=["caught", "Caught, 0.44 m off centre"]), note="Flown 31 December 2026 on autopilot. Time warp left a gap of 160 seconds in the booster's recording, and Starship wasn't recorded after separation."),
       dict(id="earth-1", name="Real Earth, first launch", world="Earth", climb="ksp-earth-1", booster=None, ends={}, note="Flown 31 December 2026 in KSP with Real Solar System, the first 30 seconds or so by hand, without cargo. The recording stops 2 minutes 27 seconds in. The booster's return isn't shown: only 29 seconds of it were kept.")]
for k in KSP:
    c = [r for r in ksp(k["climb"]) if r[0] <= 620]; f = dict(id=k["id"], kind="ksp", sim=k.get("sim", "sim-v3-earth" if k["world"] == "Earth" else "sim-v3-kerbin"), name=k["name"], world=k["world"], note=k["note"]); s = k.get("sep", 128.0); b = []
    if k["booster"]: b = ksp(k["booster"]); at = split(c, b[0][2]); shift = at-b[0][0]; b = ksp(k["booster"], shift); s = max((x for x in c), key=lambda x: x[1] if x[0] < at+1 else 0)[0]
    home = [r for r in ksp(k["ship"], k.get("shift", 0)) if r[0] <= k.get("down", 1e9)+k.get("shift", 0)] if k.get("ship") else []
    if k.get("drag"): home = [r for r in home if r[0] > home[-1][0]-2000]
    up = [x for x in c if x[0] <= s]; f.update(split=round(s, 1), stack=[], booster=thin(up+[x for x in c if s < x[0] < b[0][0]]+b if b else up, 1), ship=thin(c+home, 1))
    f["ends"] = {w: [e[2] if len(e) > 2 else round(f[w][-1][0], 1)]+e[:2] for w, e in k["ends"].items()}; f["marks"] = [[f["split"], "Separation"]]+([[round(f["ends"]["booster"][0]), "Booster caught"]] if b else [])+([[k["off"], "Ship engines off"]] if k.get("off") else [])
    if k.get("drag"): f.update(say=k["say"], drag=drag(k["drag"], ksp(k["ship"], k.get("shift", 0))[-1][0]-home[-1][0]))
    F.append(f)
# Flights 12 to 15. How they ended: https://en.wikipedia.org/wiki/List_of_Starship_launches, read 1 January 2027. Separation and cutoff: Flight Replay's readings. Flights 13 to 15 have none of the way home.
LOST, SEA = ["crashed", "Hit the sea too fast"], ["down", "Splashed down in the sea"]
for no, when, split, off, hit, booster, ship in [(15, "13 November 2026", 145, 491, 411, ["down", "Landed offshore, short of fuel"], None), (14, "28 September 2026", 149, 506, 432, SEA, None), (13, "24 July 2026", 146, 488, 423, LOST, None), (12, "22 May 2026", 149, None, 384, LOST, [3972] + SEA)]:
    f = dict(id=f"flight{no}", kind="real", when=when, name=f"SpaceX Flight {no}", world="Earth", split=split, booster=real("booster", 0, hit, 1, no), ship=real("ship", 0, 610, 1, no), marks=[[split, "Hot staging"]]+([[off, "Ship engines off"]] if off else []), ends=dict(booster=[hit]+booster))
    if ship: f["ship"] += real("ship", 2100, 3972, 2, no); f["ends"]["ship"] = ship
    F.append(f)
# the saved forecast of SpaceX's next flight: its middle as a track, its likely range as band rows [time, slow, fast, low, high]. Read only, it is never changed
P = json.load(open(H.parent/"flight-forecast/flight17.json")); B, ms = P["bands"], lambda k: [round(x/3.6, 1) for x in k]; lo, mid, hi = B["speed_kmh"]; low, middle, high = B["height_km"]; Q = P["prediction"]
up = [[t, v, round(h*1000), 0] for t, v, h in zip(B["t"], ms(mid), middle)]; split = Q["meco_t"]["middle"]
F.append(dict(id="forecast17", kind="forecast", when="Made 1 January 2027, before the flight", name="SpaceX Flight 17, our forecast", world="Earth", split=split, booster=[r for r in up if r[0] <= split], ship=up, marks=[[split, "Separation"], [Q["seco_t"]["middle"], "Ship engines off"]], ends={},
    band=[[t, a, b, round(c*1000), round(d*1000)] for t, a, b, c, d in zip(B["t"], ms(lo), ms(hi), low, high)]))
# our simulator. Its way home is a run of its own, counted back from touchdown, so it gets a clock far from the launch's
HOME = 100000
for name, s in json.load(open(M/"library/simulated/flights.json")).items():
    R = rows(M/f"library/simulated/{name}.csv"); get = lambda *who: [[round(float(r["t_s"])+(HOME if r["part"] == "home" else 0), 1), round(float(r["speed_ms"]), 1), round(float(r["altitude_m"])), 0] for r in R if r["part"] in who]
    b, home = thin(get("stack", "booster"), 1), thin(get("home"), 2); caught = lambda ok: ["caught", "Caught by the tower"] if ok else ["crashed", "Not caught"]
    F.append(dict(id="sim-"+name, kind="sim", when=("Starship V4" if s["v4"] else "Starship V3")+", no cargo", name="Our simulator", world=s["world"].capitalize(), split=s["separation_s"], booster=b, ship=thin(get("stack", "ship"), 1)+home, ownclock=True,
        marks=[[s["separation_s"], "Separation"], [s["engines_off_s"], "Ship engines off"]], ends=dict(booster=[b[-1][0]]+caught(s["booster_caught"]), ship=[home[-1][0]]+caught(s["ship_caught"]))))
for f in F: f.pop("stack", None)
out = "// Made by build.py. Flights 12 to 16: webcast readings by Flight Replay, https://github.com/egnaro9/flight-replay (MIT, copyright Erik Hill). Not SpaceX data.\nconst FLIGHTS = [\n" + ",\n".join(json.dumps(f, separators=(",", ":")) for f in F) + "\n];\nif (typeof module !== 'undefined') module.exports = FLIGHTS;\n"
(H/"flights.js").write_text(out)
for f in F: print(f["id"], "split", f["split"], "booster", len(f["booster"]), f["booster"][-1][0], "ship", len(f["ship"]), f["ship"][-1][0], f["marks"])
