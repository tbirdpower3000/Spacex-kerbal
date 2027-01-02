"""The flight library: every flight we know of, real, in KSP or simulated, with its score. It only grows.
python library.py add <PluginData folder> [note]    takes in what the recorder saved in the game (GameData/StarshipMeasure/PluginData)
python library.py add-sim <name> <planet> <cargo t> [note]    keeps a run that simtrace.py left in ../out/sim
python library.py score                              works out every score again and prints the table
python library.py test                               tries it all in a temporary folder
flights.csv: one line per flight. tracks/: seconds, speed and height of each. scores.csv: error against real Flight 16, with its uncertainty.
conditions.csv: everything each flight was flown with (conditions.py). recordings/ and notes/: what the recorder saved, whole.
measures.csv: accuracy, precision and propagated error of every comparison (measures.py).
landings.csv: where every landing, catch, crash and big loose piece came down.
python library.py aim                                how the misses add up, for the autopilot (out/aim.json)
Only numbers and our own craft names go in: the repository is public. Adding the same flight twice changes nothing."""

import bisect
import csv
import hashlib
import json
import math
import pathlib
import re
import shutil
import sys
import conditions
import numpy as np

H = pathlib.Path(__file__).resolve().parent.parent
S = H.parent
L = H / "library"
COLS = ("id", "when", "kind", "world", "part", "craft", "pilot", "cargo_t", "autopilot", "ship_build", "track", "note")
SCORE = ("id", "seconds", "speed_bias_kmh", "speed_rms_kmh", "speed_pct", "alt_bias_km", "alt_rms_km", "alt_pct", "speed_unsure_kmh", "alt_unsure_km")
LAND = (
    "when",
    "craft",
    "role",
    "world",
    "gravity",
    "end",
    "target",
    "pilot",
    "autopilot",
    "miss_m",
    "past_m",
    "right_m",
    "east_m",
    "north_m",
    "lat",
    "lon",
    "height_m",
    "course_deg",
    "down_ms",
    "sideways_ms",
    "lean_deg",
    "fuel_t",
    "parts_lost",
    "t_s",
)
MARK = (30, 60, 90, 120)
OURS = ("Starship V4", "Starship", "Super Heavy", "F-104")


def table(p):
    return list(csv.DictReader(open(p))) if p.exists() else []


def save(p, cols, rows):
    with open(p, "w", newline="") as f:
        w = csv.DictWriter(f, cols, extrasaction="ignore", lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


def craft(n, role=""):
    return (
        (n if re.fullmatch(r"(StarshipV3|StarshipRefuel|StarshipMoon|F104)\.\w+", n) else "piece")
        if role == "piece"
        else "Super Heavy" if role == "booster" else next((k for k in OURS if n.startswith(k)), "other")
    )


def put(row, t, v, h):
    F = table(L / "flights.csv")
    if any(r["id"] == row["id"] for r in F):
        return False
    (L / "tracks").mkdir(parents=True, exist_ok=True)
    row["track"] = f"tracks/{row['id']}.csv"
    (L / row["track"]).write_text("t_s,speed_ms,altitude_m\n" + "".join(f"{a:.2f},{b:.2f},{c:.0f}\n" for a, b, c in zip(t, v, h)))
    save(L / "flights.csv", COLS, F + [row])
    return True


def course(lat, lon, lat0, lon0):
    """the way it flew towards the target, in degrees from north, from where it was 30 km up; the same sums as Stats.cs"""
    a, b, d = map(math.radians, (lat0, lat, lon - lon0))
    return (math.degrees(math.atan2(math.sin(d) * math.cos(b), math.cos(a) * math.sin(b) - math.sin(a) * math.cos(b) * math.cos(d))) + 540) % 360


def along(e, n, c):
    c = math.radians(c)
    return e * math.sin(c) + n * math.cos(c), e * math.cos(c) - n * math.sin(c)


def place(r):
    if r.get("east_m") and r.get("north_m"):
        r["miss_m"] = f"{math.hypot(float(r['east_m']), float(r['north_m'])):.2f}"
    return r


def aim():
    """misses grouped by craft, planet and autopilot build. Crashes stay in: they show where the aim went wrong.
    A ship that was lost after a false landing in the air is left out: nobody saw where it would have come down."""
    G = {}
    m = lambda x: round(sum(x) / len(x), 2)
    for r in table(L / "landings.csv"):
        if r["role"] != "piece" and r["target"] and not conditions.still_up(r):
            G.setdefault((r["craft"], r["world"], r["gravity"], r["autopilot"]), []).append(r)
    O = [
        dict(
            craft=c,
            world=w,
            gravity=g,
            autopilot=a,
            tries=len(R),
            down=sum(r["end"] != "lost" for r in R),
            placed=len(P := [r for r in R if r["past_m"]]),
            miss_m=m([float(r["miss_m"]) for r in R]),
            past_m=m([float(r["past_m"]) for r in P]) if P else None,
            right_m=m([float(r["right_m"]) for r in P]) if P else None,
        )
        for (c, w, g, a), R in G.items()
    ]
    if L == H / "library":
        (H / "out/aim.json").write_text(json.dumps(O, indent=1) + "\n")
    return O


def builds():
    """our plugins' fingerprints -> the name of the build, where that build was kept"""
    of = lambda p: "starship-measure" if p.name == "StarshipMeasure.dll" else "starship-mod"  # where each plugin is made
    kept = sorted(S.glob("*/release/**/*.dll"), key=lambda p: (of(p) in p.parts, p))
    return {hashlib.sha256(p.read_bytes()).hexdigest()[:12]: p.parts[p.parts.index("release") + 1] for p in kept}


def flew(B, when, known):
    """which build of a plugin was in the game at that moment; B: the lines of builds.csv"""
    i = bisect.bisect_right([b["when"] for b in B], when) - 1
    b = B[i] if i >= 0 else {}
    return lambda k: known.get(b.get(k, ""), b.get(k, ""))


def add(folder, note=""):
    folder = pathlib.Path(folder)
    B = table(folder / "builds.csv")
    known = builds()
    conditions.L = L
    names = {}
    n = add_flights(folder, B, known, note, names), add_landings(folder, B, known)
    conditions.fill(names, known)
    return n


def add_flights(folder, B, known, note, names):
    n = 0
    for p in sorted((folder / "flights").glob("*.csv")):
        R = [r for r in csv.DictReader(open(p)) if None not in r.values()]
        if len(R) < 20:
            continue
        d, c, name = p.stem.split("_", 2)
        when = f"{d} {c.replace('-', ':')}"
        q = flew(B, when, known)
        role = R[0]["role"]
        up = float(R[0]["t_s"]) < 15 and role in ("stack", "ship")
        key = "ksp-" + hashlib.sha256(p.name.encode()).hexdigest()[:8]
        names[key] = name
        conditions.keep(p, key)
        n += put(
            dict(
                id=key,
                when=when,
                kind="KSP",
                world=R[0]["world"],
                part="climb" if up else f"{role} flight",
                craft=craft(name, role),
                pilot="/".join(sorted({r["pilot"] for r in R if r["pilot"]})),
                autopilot=q("autopilot"),
                ship_build=q("ship"),
                note=note,
            ),
            *np.array([[float(r[k]) for k in ("t_s", "speed_ms", "altitude_m")] for r in R]).T,
        )
    return n


def add_landings(folder, B, known):
    old = table(L / "landings.csv")
    new = table(folder / "landings.csv")
    pull = game_gravity(folder)
    seen = {(r["when"], r["role"]) for r in old}
    for r in new:
        r["craft"] = craft(r["craft"], r["role"])
        r["autopilot"] = flew(B, r["when"], known)("autopilot")
        r["gravity"] = pull
        place(r)
    new = [r for r in new if (r["when"], r["role"]) not in seen]
    if new:
        save(L / "landings.csv", LAND, [{"gravity": conditions.PLAIN, **r} for r in old] + new)
    return len(new)


def game_gravity(folder):
    """one folder is one game, and the recorder's notes name that game's other mods"""
    said = [r for p in (folder / "notes").glob("*.csv") for r in table(p) if r["what"] == "other_mods"]
    return conditions.gravity({"other_mods": " ".join(r["value"] for r in said)})


def score():
    P = []
    U = json.load(open(H / "out/results.json"))["real"]["reading_error"]
    ref = np.array([[float(r[k]) for k in ("t_s", "speed_ms", "altitude_m")] for r in table(L / "tracks/real-16.csv")]).T
    for r in table(L / "flights.csv"):
        if r["part"] != "climb" or r["world"] != "Earth" or r["id"] == "real-16" or r["craft"] == "Starship V4":  # V4 is another rocket than Flight 16
            continue
        t, v, h = np.array([[float(x[k]) for k in ("t_s", "speed_ms", "altitude_m")] for x in table(L / r["track"])]).T
        g = np.array([x for x in range(10, 125) if t[0] <= x <= t[-1] and abs(t - x).min() < 3])
        if len(g) < 30:
            continue
        a, b = np.interp(g, ref[0], ref[1]) * 3.6, np.interp(g, ref[0], ref[2]) / 1e3
        dv, dh = np.interp(g, t, v) * 3.6 - a, np.interp(g, t, h) / 1e3 - b
        q = lambda x: math.sqrt(float((x**2).mean()))
        u = [q(np.interp(g, MARK, [U[str(m)][k] for m in MARK])) for k in ("speed_kmh", "alt_km")]
        P.append(
            dict(
                id=r["id"],
                seconds=len(g),
                speed_bias_kmh=round(dv.mean(), 1),
                speed_rms_kmh=round(q(dv), 1),
                speed_pct=round(100 * q(dv) / a.mean(), 1),
                alt_bias_km=round(dh.mean(), 2),
                alt_rms_km=round(q(dh), 2),
                alt_pct=round(100 * q(dh) / b.mean(), 1),
                speed_unsure_kmh=round(u[0], 1),
                alt_unsure_km=round(u[1], 2),
            )
        )
    save(L / "scores.csv", SCORE, P)
    return P


def track(p, k=("t_s", "speed_ms", "altitude_m")):
    return np.array([[float(r[x]) for x in k] for r in table(p)]).T


def add_sim(name, world, cargo, note=""):
    d = (H / f"out/sim/{name}.csv").read_bytes()
    return put(
        dict(
            id=f"sim-{hashlib.sha256(d).hexdigest()[:8]}",
            kind="simulator",
            world=world,
            part="climb",
            craft="Starship",
            pilot="autopilot",
            cargo_t=cargo,
            note=note,
        ),
        *track(H / f"out/sim/{name}.csv"),
    )


def seed():  # what we had before the recorder existed
    seed_real()
    seed_game()
    seed_sim()


def seed_real():
    for f, d in ((12, ""), (13, ""), (14, ""), (15, ""), (16, "")):
        R = [
            r
            for r in table(S / f"starship-sim/data/flight{f}.csv")
            if r["stage"] == "booster" and r["provenance"] == "speed:read;alt:read" and r["speed_kmh"] and r["alt_km"]
        ]
        put(
            dict(
                id=f"real-{f}",
                kind="real",
                world="Earth",
                part="climb",
                craft="Starship",
                note=f"Flight {f}, booster's climb and return, webcast readings by Flight Replay (MIT, Erik Hill)",
            ),
            *np.array([(float(r["t_s"]), float(r["speed_kmh"]) / 3.6, float(r["alt_km"]) * 1e3) for r in R]).T,
        )


def seed_game():
    for n, w, note in (("earth", "Earth", "first real-Earth launch, about 30 s straight up by hand first"), ("kerbin", "Kerbin", "")):
        put(
            dict(
                id=f"ksp-{n}-1",
                when="2026-12-31",
                kind="KSP",
                world=w,
                part="climb",
                craft="Starship",
                pilot="autopilot/hand" if n == "earth" else "autopilot",
                cargo_t=0,
                note=(note + "; " if note else "") + "from the game's log",
            ),
            *track(H / f"data/ksp-{n}-1.csv"),
        )
    t, v, h = track(H / "data/ksp-kerbin-booster.csv", ("ut", "speed_ms", "altitude_m"))
    put(
        dict(
            id="ksp-kerbin-booster-1",
            when="2026-12-31",
            kind="KSP",
            world="Kerbin",
            part="booster flight",
            craft="Super Heavy",
            autopilot="hud-3",
            note="caught by the tower, 0.44 m off centre; seconds from separation, time warp left a gap",
        ),
        t - t[0],
        v,
        h,
    )
    if not any(r["when"] == "2026-12-31" for r in table(L / "landings.csv")):
        save(
            L / "landings.csv",
            LAND,
            [
                dict(
                    when="2026-12-31",
                    craft="Super Heavy",
                    role="booster",
                    world="Kerbin",
                    gravity=conditions.PLAIN,
                    end="caught",
                    target="tower",
                    autopilot="hud-3",
                    miss_m="0.44",
                    down_ms="0.7",
                    sideways_ms="0.07",
                    lean_deg="0.2",
                    fuel_t="40.2",
                    parts_lost="0",
                )
            ]
            + table(L / "landings.csv"),
        )  # the way it missed wasn't kept


def seed_sim():
    for n, w, note in (
        ("launch-earth", "earth", "automatic"),
        ("launch-earth-hand", "earth", "first 30.5 s straight up, as the KSP flight"),
        ("launch-kerbin", "kerbin", "automatic"),
    ):
        if (H / f"out/sim/{n}.csv").exists():
            add_sim(n, w.title(), 0, note)  # made by measure.py


def test():
    global L
    import tempfile

    T = pathlib.Path(tempfile.mkdtemp())
    L = T / "library"
    seed()
    n = len(table(L / "flights.csv"))
    seed()
    assert len(table(L / "flights.csv")) == n, "the same flight went in twice"
    P = T / "game"
    (P / "flights").mkdir(parents=True)
    (P / "builds.csv").write_text("when,ship,autopilot,recorder\n2027-01-01 00:00:00,aaa,bbb,ccc\n2027-01-03 00:00:00,ddd,eee,fff\n")
    (P / "landings.csv").write_text(
        "when,craft,role,world,end,target,east_m,north_m,past_m,right_m\n"
        "2027-01-02 10:09:00,Somebody's ship,booster,Earth,caught,tower,3,4,-5,0\n"
        "2027-01-02 10:08:00,Somebody's wing,piece,Earth,fell,,,,,\n"
        "2027-01-02 10:07:00,StarshipV3.raptorVac,piece,Earth,fell,,,,,\n"
    )
    (P / "flights/2027-01-02_10-00-00_Somebody_s ship.csv").write_text(
        "t_s,ut,world,role,pilot,speed_ms,altitude_m,lat,lon,mass_t,fuel_t,throttle,g,air_kpa,hottest_pct\n"
        + "".join(f"{t},{t},Earth,stack,autopilot,{v},{h},26,-97,5600,5200,1,1,1,1\n" for t, v, h in track(H / "data/ksp-earth-1.csv").T)
    )
    assert add(P) == (1, 3) and add(P) == (0, 0), "adding"
    r = table(L / "flights.csv")[-1]
    assert r["craft"] == "other" and r["autopilot"] == "bbb" and "Somebody" not in "".join(p.read_text() for p in L.rglob("*.csv")), r
    G = [g for g in aim() if g["world"] == "Earth"]
    want = dict(craft="Super Heavy", world="Earth", gravity=conditions.PLAIN, autopilot="bbb", tries=1, down=1, placed=1)
    assert G == [{**want, "miss_m": 5.0, "past_m": -5.0, "right_m": 0.0}], G
    assert [r["craft"] for r in table(L / "landings.csv")][-2:] == ["piece", "StarshipV3.raptorVac"]
    c = course(-5.251486, -101.994799, -5.22653, -79.57525)
    assert abs(c - 88.9) < 0.1
    p, q = along(-308.77, -107.6, 90)
    assert abs(p + 308.77) < 1e-6 and abs(q - 107.6) < 1e-6
    s = {x["id"]: x for x in score()}
    assert abs(s[r["id"]]["speed_rms_kmh"] - 104) < 3 and s[r["id"]] == {**s["ksp-earth-1"], "id": r["id"]}, s
    shutil.rmtree(T)
    print("ALL AS EXPECTED")


if __name__ == "__main__":
    c = sys.argv[1:]
    if c[:1] == ["test"]:
        test()
    elif c[:1] == ["add"]:
        print("%d new flights, %d new landings" % add(*c[1:]))
        score()
        aim()
    elif c[:1] == ["add-sim"]:
        print("kept" if add_sim(*c[1:]) else "already there")
        score()
    elif c[:1] == ["aim"]:
        for g in aim():
            print(g)
    elif c[:1] == ["seed"]:
        seed()
        score()
    elif c[:1] == ["score"]:
        for p in score():
            print(p)
    else:
        print(__doc__)
