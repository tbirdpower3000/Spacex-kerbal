# python page.py <folder>: turns out/results.json into the files behind the scoreboard page
import csv
import json
import sys
import pathlib
import drag
import error

H = pathlib.Path(__file__).resolve().parent.parent
O = pathlib.Path(sys.argv[1])
r = json.loads((H / "out/results.json").read_text())
s = r["series"]
L = r["launch"]
R = r["real"]
B = r["booster"]
G = r["game"]["booster_kerbin"]
E = r["entry"]
SOURCES = ("page.py", "drag.py", "error.py", "uncertainty.py", "improve.py")
code = [dict(label=n, value=(H / "src" / n).read_text(), type="code", lang="python") for n in SOURCES]


def put(name, rows):
    (O / f"{name}.json").write_text(json.dumps(dict(rows=rows, meta=code)))


n = range(len(s["t"]))
TODAY = "ksp-d856b54c"  # the refuelable Starship's climb of 31 December 2026, the first automatic one from the real Earth
track = [{k: float(v) for k, v in x.items()} for x in csv.DictReader(open(H / f"library/tracks/{TODAY}.csv"))]


def flown(t, key):
    a, b = next((p, q) for p, q in zip(track, track[1:]) if p["t_s"] <= t <= q["t_s"])
    return a[key] + (b[key] - a[key]) * (t - a["t_s"]) / (b["t_s"] - a["t_s"])


d = lambda k, z: [round(s[k][i] - s[z][i], 2) for i in n]
put(
    "climb",
    [
        dict(
            t=s["t"][i],
            real_kmh=s["real16_v"][i],
            speed_auto=round(flown(s["t"][i], "speed_ms") * 3.6 - s["real16_v"][i], 2),
            alt_auto=round(flown(s["t"][i], "altitude_m") / 1000 - s["real16_h"][i], 2),
            **{
                k: v[i]
                for k, v in dict(
                    speed_low=d("vmin", "real16_v"),
                    speed_high=d("vmax", "real16_v"),
                    speed_ksp=d("ksp_v", "real16_v"),
                    speed_sim=d("sim_v", "real16_v"),
                    alt_low=d("hmin", "real16_h"),
                    alt_high=d("hmax", "real16_h"),
                    alt_ksp=d("ksp_h", "real16_h"),
                    alt_sim=d("sim_h", "real16_h"),
                ).items()
            },
        )
        for i in n
    ],
)


sc = {x["id"]: x for x in csv.DictReader(open(H / "library/scores.csv"))}


def climbed(id, what, name):
    x = sc[name]
    speed, height = float(x["speed_rms_kmh"]), float(x["alt_rms_km"])
    score = dict(speed_pct=float(x["speed_pct"]), speed_kmh=round(speed), alt_km=round(height, 1))
    return dict(id=id, what=what, against="Real Flight 16", flights=1, kind="Flown in KSP", **score)


def row(id, what, against, x, flights, kind):
    return dict(
        id=id,
        what=what,
        against=against,
        speed_pct=x["speed_rms_pct"],
        speed_kmh=round(x["speed_kmh"]["rms"]),
        alt_km=round(x["alt_km"]["rms"], 1),
        flights=flights,
        kind=kind,
    )


put(
    "scores",
    [
        row("ksp", "KSP launch, real Earth, first 30 s by hand", "Real Flight 16", L["ksp_vs_real"], 1, "Flown in KSP"),
        climbed("auto", "KSP launch on autopilot, refuelable Starship", TODAY),
        climbed("tanker", "KSP launch on autopilot, tanker", "ksp-a459d6cc"),
        row("sim", "Simulator launch, real Earth", "Real Flight 16", L["sim_vs_real"], 1, "Prediction"),
        row("simksp", "Simulator launch, real Earth", "KSP", L["sim_vs_ksp"], 1, "Same hand-flown start given"),
        row("simkerbin", "Simulator launch, Kerbin", "KSP", L["sim_vs_ksp_kerbin"], 1, "Prediction"),
        row("simboost", "Simulator booster return, Kerbin", "KSP", G["score"], 1, "Same separation given"),
        row("entry12", "Re-entry model", "Real Flight 12", E["12"]["score"], 1, "Prediction"),
        row("entry16", "Re-entry model", "Real Flight 16", E["16"]["score"], 1, "Fitted to this flight"),
    ],
)
put(
    "repeat",
    [
        dict(
            t=int(t),
            real_kmh=R["spread"][t]["speed_kmh"],
            read_kmh=R["reading_error"][t]["speed_kmh"],
            with12_kmh=R["spread_with_12"][t]["speed_kmh"],
            real_km=R["spread"][t]["alt_km"],
            read_km=R["reading_error"][t]["alt_km"],
        )
        for t in R["spread"]
    ],
)
p = r["push"]
put("push", [dict(t=t, extra_kmh=p["mean"][i], extra_pct=p["percent"][i], sd_kmh=p["sd"][i]) for i, t in enumerate(p["marks"])])
put(
    "booster",
    [
        dict(flight=f"Flight {f}", top_real=b["real_top_km"], top_sim=b["top_km"], diff=round(b["top_km"] - b["real_top_km"], 1))
        for f, b in B.items()
        if b["real_top_seen"]
    ],
)
b = B["16"]
put(
    "landing",
    [
        dict(
            real_burn_s=b["real_end_t"] - b["real_burn_t"],
            sim_burn_s=b["end_t"] - b["burn_t"],
            real_catch=b["real_end_t"],
            sim_catch=b["end_t"],
            off_m=G["off_centre_m"],
            off2_m=0.46,
            touch_ms=G["touch_ms"],
        )
    ],
)
e = error.work()
put("error", e["points"])
put("whole", e["whole"])
u = json.loads((H / "out/uncertainty.json").read_text())
i = json.loads((H / "out/improve.json").read_text())
put("uncertain", u["climb"])
put("shares", u["climb_shares"])
put("entry", u["entry"])
put("improve", i["push"]["rows"])
put("after", i["climb"])
put("missions", i["missions"])
put(
    "library",
    [
        dict(
            id=f["id"],
            kind=f["kind"],
            world=f["world"],
            part=f["part"],
            note=f["note"].split(", booster's")[0] if f["kind"] == "real" else f["note"],
            speed_pct=sc.get(f["id"], {}).get("speed_pct"),
            alt_pct=sc.get(f["id"], {}).get("alt_pct"),
        )
        for f in csv.DictReader(open(H / "library/flights.csv"))
    ],
)
E = dict(caught="Caught", landed="Landed", splashed="Splashed down", lost="Crashed", fell="Fell off", **{"broke up": "Broke up"})
num = lambda r, k: float(r[k]) if r[k] else None
put(
    "landings",
    [
        dict(
            id=f"{f['when']} {f['role']} {i}",
            when=f["when"],
            craft=f["craft"],
            world=f["world"],
            build=f["autopilot"],
            end=E.get(f["end"], f["end"]),
            target=dict(tower="Tower").get(f["target"], "Chosen landing spot"),
            **{k: num(f, k) for k in ("miss_m", "past_m", "right_m", "lat", "lon", "height_m", "down_ms", "fuel_t")},
        )
        for i, f in enumerate(csv.DictReader(open(H / "library/landings.csv")))
    ],
)
# Starship's drag on the way home: the autopilot's own figure against the recording
HOME = dict(refueled="ksp-daa8d7f9", tanker="ksp-5c915ab5", v4="ksp-5a2e9e7d")
heights = [90e3, 80e3, 70e3, 60e3, 50e3, 40e3, 30e3, 20e3, 10e3]
at = {k: drag.at_heights(f, heights) for k, f in HOME.items()}


def compared(h):
    o = dict(height_km=round(h / 1000))
    for k in HOME:
        x = at[k].get(h) if h > 25e3 or k != "tanker" else None
        o.update({f"{k}_{w}": round(x[w], 4) if x else None for w in ("expected_g", "actual_g")})
        o[f"{k}_times"] = round(x["actual_g"] / x["expected_g"], 2) if x else None
    return o


def between(name):
    R = [x for x in drag.load(name) if 50e3 < x["altitude_m"] < 70e3]
    return round(sum(x["actual_g"] for x in R) / sum(x["expected_g"] for x in R), 2)


put("drag", [compared(h) for h in heights])
put(
    "dragline",
    [
        dict(
            ship=k,
            minutes=round(x["to_ground_s"] / 60, 3),
            height_km=round(x["altitude_m"] / 1000, 1),
            **{w: round(x[w], 3) for w in ("expected_g", "actual_g")},
        )
        for k, f in HOME.items()
        for x in drag.load(f)[::16]
    ],
)
SHORT = dict(refueled=972, tanker=1170, v4=794)  # km short of the tower: starship-sim, crash report of 31 December 2026
put("homes", [dict(id=k, short_km=SHORT[k], times=between(f)) for k, f in HOME.items()])
