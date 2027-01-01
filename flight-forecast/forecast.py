"""Predicts the first real flight of Starship V4 from how V3 really flew.   python forecast.py [date]   -> v4.json

1. Learns from the webcast readings of Flights 12 to 16 how hard V3 pushed, how it climbed, when it separated, how it came home.
2. Test A: predicts each V3 flight from the other ones. Test B: predicts V3 from the last V2 flight, the same kind of step as V3 to V4.
3. Flies V4's stated figures 4,000 times with those habits and with every input drawn at random from its uncertainty.
v4.json is the dated prediction. Don't run this again after V4 has flown: compare.py puts the real flight next to it."""

import csv
import datetime
import json
import pathlib
import sys

import numpy as np

import model as m

HERE = pathlib.Path(__file__).resolve().parent
SEED, RUNS = 4, 4000
MARKS = (30, 60, 90, 120)  # s after liftoff
DOWN = (20000, 10000, 5000, 2000)  # km/h, on the ship's way home
# what is predicted: name, unit, how many decimals
ITEMS = dict(
    v30=("Speed at T+30 s", "km/h", 0), v60=("Speed at T+60 s", "km/h", 0), v90=("Speed at T+90 s", "km/h", 0), v120=("Speed at T+120 s", "km/h", 0),
    h60=("Height at T+60 s", "km", 1), h120=("Height at T+120 s", "km", 1),
    maxq_t=("Hardest air (max Q), time", "s", 0), maxq=("Hardest air (max Q)", "kPa", 0),
    meco_t=("Booster engines cut for separation, time", "s", 0), meco_v=("Speed when they cut", "km/h", 0), meco_h=("Height when they cut", "km", 0),
    back_t=("Booster's burn back ends, time", "s", 0), apo_h=("Booster's highest point", "km", 0), apo_t=("Booster's highest point, time", "s", 0),
    fast_v=("Booster's top speed coming down", "km/h", 0), light_t=("Booster's landing burn starts, time", "s", 0), catch_t=("Booster caught or down, time", "s", 0),
    seco_t=("Ship's engines cut, time", "s", 0), seco_h=("Ship's height when they cut", "km", 0), seco_v=("Ship's speed when they cut", "km/h", 0),
    down20000=("Ship's height when it has slowed to 20,000 km/h", "km", 0), down10000=("Ship's height when it has slowed to 10,000 km/h", "km", 0),
    down5000=("Ship's height when it has slowed to 5,000 km/h", "km", 0), down2000=("Ship's height when it has slowed to 2,000 km/h", "km", 0),
)  # fmt: skip


def measured(flight, version="V3"):
    """the same items, read from a real flight's webcast file (or the path of one); None where it doesn't show"""
    t, v, h = m.readings(flight, "booster", 0, 150)
    at = lambda x, y, s: float(np.interp(s, x, y)) if len(x) and abs(x - s).min() < 3 else None
    out = {f"v{s}": at(t, v * 3.6, s) for s in MARKS}
    out.update(h60=at(t, h / 1e3, 60), h120=at(t, h / 1e3, 120))
    vs, hs = m.smooth(t, v, 3)[0], m.smooth(t, h, 4)[0]
    q = 0.5 * m.air(hs)[0] * vs**2 / 1e3
    k = q > 0.99 * q.max()
    out.update(maxq=float(q.max()), maxq_t=float((t[k][0] + t[k][-1]) / 2))
    end = m.habits(flight, version)["end"]
    out.update(meco_t=end, meco_v=at(t, v * 3.6, end), meco_h=at(t, h / 1e3, end))
    t, v, h = m.readings(flight, "booster", 186)
    back = len(t) > 30 and h.max() > 0 and v[h.argmax()] < 3000 / 3.6  # a booster that burned back is slow at the top
    out.update(apo_h=float(h.max() / 1e3) if back else None, apo_t=float(t[h.argmax()]) if back else None, fast_v=float(v[h < 60e3].max() * 3.6) if back else None)
    path = m.path_up(flight)
    out.update(seco_t=path["seco"], seco_h=path["seco_h"] / 1e3, seco_v=path["seco_v"] * 3.6)
    return dict(out, **coming_down(flight))


def coming_down(flight):
    """height of the ship at four speeds on its way back through the air; empty when the webcast didn't show it"""
    t, v, h = m.readings(flight, "ship", 1500, 1e9)
    high = np.where(h > 100e3)[0]
    first = high[-1] if len(high) else 0
    v, h = v[first:] * 3.6, h[first:] / 1e3
    return {f"down{s}": float(h[np.argmax(v < s)]) for s in DOWN} if len(t) > 300 else {}


# read off the webcast's engine display, starship-sim/data/flight16-events.json
SEEN = {16: dict(back_t=188.0, light_t=376.0, catch_t=392.0)}


def runs(version, lessons, n, rng, new, cargo=None):
    """n flights. new: a version that hasn't flown, so its stated figures are uncertain too"""
    s = m.VERSIONS[version]
    pick = rng.choice(len(lessons), n, p=np.array([x[1] for x in lessons]) / sum(x[1] for x in lessons))
    learned = [x[0] for x in lessons]
    habit, path = m.habit_rows([x["habit"] for x in learned], pick), m.habit_rows([x["path"] for x in learned], pick)
    homes = [x["home"] for x in learned if x["home"]] or [dict(tilt=0.0, push=1.1, drag=1.3, burn=m.LAND_BURN)]
    home = m.habit_rows(homes, rng.integers(0, len(homes), n))
    wide = lambda a, b=0.0: rng.normal(1, a + (b if new else 0), n)
    spec = m.one(dict(s, cargo=0.0), n)
    spec["cargo"] = np.full(n, float(cargo)) if cargo is not None else rng.uniform(0, 100, n)
    spec["boost_push"] *= wide(0.01, 0.04)
    spec["ship_push"] *= wide(0.01, 0.05)
    for k, sd in (("boost_prop", 0.02), ("ship_prop", 0.03), ("boost_dry", 0.08), ("ship_dry", 0.12)):
        spec[k] *= wide(0.0, sd)
    habit["left_share"] = habit["left_share"] * wide(0.03, 0.05)
    habit["limit"] = habit["limit"] * wide(0.005, 0.03)
    path["seco_h"] = path["seco_h"] * wide(0.02)
    home["drag"], home["push"] = home["drag"] * wide(0.05, 0.05), home["push"] * wide(0.05)
    home["burn"] = home["burn"] + rng.normal(0, 1.5, n)
    home["tilt"] = home["tilt"] + rng.normal(0, 1.5, n)
    up, back, ship = m.fly(spec, habit, path, home)
    return spec, up, back, ship


def results(up, back, ship):
    row = lambda s: up["track"][int(round(s / up["dt"]))]
    out = {f"v{s}": row(s)[0] * 3.6 for s in MARKS}
    end = up["meco"]
    out.update(h60=row(60)[1] / 1e3, h120=row(120)[1] / 1e3, maxq_t=up["qtime"], maxq=up["qmax"] / 1e3, meco_t=end, meco_v=up["v"] * 3.6, meco_h=up["h"] / 1e3)
    out.update(back_t=end + back["burn_end"], apo_h=back["high"] / 1e3, apo_t=end + back["t_high"], fast_v=back["best"] * 3.6, light_t=end + back["lit"], catch_t=end + back["caught"])
    out.update(seco_t=end + m.STAGE_GAP + ship["seco"], seco_h=ship["h"] / 1e3, seco_v=ship["v"] * 3.6)
    return out


def bands(up, ship):
    """speed and height over time as 10, 50 and 90 % lines, every 5 s, for the picture on the page"""
    n, out = len(up["meco"]), []
    grid = np.arange(0, 601, 5.0)
    v, h = np.full((n, len(grid)), np.nan), np.full((n, len(grid)), np.nan)
    for i in range(n):
        a = np.arange(len(up["track"])) * up["dt"]
        k = a <= up["meco"][i]
        start = up["meco"][i] + m.STAGE_GAP
        b = start + np.arange(len(ship["track"])) * ship["dt"]
        j = b <= start + ship["seco"][i]
        t, sv, sh = np.r_[a[k], b[j]], np.r_[up["track"][k, 0, i], ship["track"][j, 0, i]], np.r_[up["track"][k, 1, i], ship["track"][j, 1, i]]
        v[i], h[i] = np.interp(grid, t, sv), np.interp(grid, t, sh)
        h[i] += np.maximum(grid - t[-1], 0) * ship["climb"][i]  # it coasts on after the cutoff
    for x, scale in ((v, 3.6), (h, 1e-3)):
        out.append(np.round(np.nanpercentile(x * scale, (10, 50, 90), axis=0), 2).tolist())
    last = float(np.nanpercentile(up["meco"] + m.STAGE_GAP + ship["seco"], 90))
    k = grid <= last
    pick = lambda rows: [[y for y, ok in zip(r, k) if ok] for r in rows]
    return dict(t=grid[k].tolist(), speed_kmh=pick(out[0]), height_km=pick(out[1]))


def summary(res):
    out = {}
    for k, (name, unit, places) in ITEMS.items():
        if k not in res:
            continue
        x = res[k][~np.isnan(res[k])]
        lo, mid, hi = np.percentile(x, (10, 50, 90))
        out[k] = dict(name=name, unit=unit, low=round(float(lo), places), middle=round(float(mid), places), high=round(float(hi), places))
    return out


def score(pred, real):
    """how a real flight compares: item -> real value, whether it is inside the range, and the miss in half-widths of the range"""
    out = {}
    for k, p in pred.items():
        if real.get(k) is None:
            continue
        half = max((p["high"] - p["low"]) / 2, 10 ** -ITEMS[k][2])
        out[k] = dict(real=round(real[k], ITEMS[k][2]), inside=bool(p["low"] <= real[k] <= p["high"]), miss=round(real[k] - p["middle"], 1), ranges_off=round((real[k] - p["middle"]) / half, 2))
    return out


def homecoming(real):
    """The ship's fall through the air isn't simulated: V4's weight for its size is about V3's (131 t on 70 m, 100 t on 52 m), so it should
    slow down at the same heights as Flights 12 and 16. Range: both flights, plus the height that 15 % more or less weight for its size makes.
    Wide range: 40 % (the air gets e times thinner every 7 km)"""
    out = {}
    for s in DOWN:
        k = f"down{s}"
        seen = [r[k] for f, r in real.items() if f in (12, 16)]
        shift = 7 * np.log((52 / 70) * 1.31)
        lo, hi = min(seen) - shift, max(seen) - shift
        low, high, wide = lo - 7 * np.log(1.15), hi + 7 * np.log(1.15), 7 * np.log(1.4)
        name, unit, places = ITEMS[k]
        out[k] = dict(name=name, unit=unit, low=round(low), middle=round((lo + hi) / 2), high=round(high), wide_low=round(lo - wide), wide_high=round(hi + wide))
    return out


def surprises(pred, test):
    """The wide range: what V4 could do if it surprises as much as V3 surprised a prediction made from V2 (the typical miss of test B)"""
    for k, p in pred.items():
        off = float(np.median([abs(g[k]["miss"]) for g in test.values() if k in g]))
        places = ITEMS[k][2]
        p["wide_low"] = round(max(0, p["middle"] - float(np.hypot(p["middle"] - p["low"], off))), places)
        p["wide_high"] = round(p["middle"] + float(np.hypot(p["high"] - p["middle"], off)), places)
    return pred


def main(day):
    if (HERE / "v4.json").exists():
        sys.exit("v4.json is already there. A forecast is made once and then left alone.")
    rng = np.random.default_rng(SEED)
    lessons = {f: m.learn(f, "V2" if f == 11 else "V3") for f in (11, 12, 13, 14, 15, 16)}
    real = {f: dict(measured(f), **SEEN.get(f, {})) for f in lessons}
    tests = dict(from_other_v3={}, from_v2={})
    for f in (12, 13, 14, 15, 16):
        others = [(lessons[g], 1) for g in (12, 13, 14, 15, 16) if g != f]
        tests["from_other_v3"][f] = score(summary(results(*runs("V3", others, 600, rng, False, m.CARGO[f])[1:])), real[f])
        tests["from_v2"][f] = score(summary(results(*runs("V3", [(lessons[11], 1)], 600, rng, True, m.CARGO[f])[1:])), real[f])
    # V3's first flight climbed slower and lost engines; V4's first may do the same, so it counts double
    spec, up, back, ship = runs("V4", [(lessons[f], 2 if f == 12 else 1) for f in (12, 13, 14, 15, 16)], RUNS, rng, True)
    res = results(up, back, ship)
    room = (spec["cargo"] + ship["left"] - 52)[~np.isnan(ship["seco"])]  # 52 t and 40 t: fuel kept to come home, our estimate
    v3 = [runs("V3", [(lessons[f], 1)], 200, rng, False, m.CARGO[f]) for f in (13, 14, 15, 16)]
    v3_room = float(np.median(np.concatenate([a["cargo"] + d["left"] - 40 for a, _, _, d in v3])))
    lift = spec["boost_push"] / (spec["boost_prop"] + spec["boost_dry"] + spec["ship_prop"] + spec["ship_dry"] + spec["cargo"])
    out = dict(
        made=day, runs=RUNS, range="10 to 90 %: 8 of 10 simulated flights fall inside", figures=m.VERSIONS["V4"],
        wide_range="as wrong as a prediction of V3 made from V2 would have been",
        prediction=dict(surprises(summary(res), tests["from_v2"]), **homecoming(real)), bands=bands(up, ship),
        lift_push_tf=[round(float(x)) for x in np.percentile(spec["boost_push"], (10, 50, 90))], lift_ratio=[round(float(x), 2) for x in np.percentile(lift, (10, 50, 90))],
        ship_reaches_orbit=round(float(np.mean(~np.isnan(ship["seco"]))), 3), payload_t=[round(float(x)) for x in np.percentile(room, (10, 50, 90))], payload_v3_same_method_t=round(v3_room),
        tests=tests, real={str(f): {k: (None if v is None else round(v, 1)) for k, v in r.items()} for f, r in real.items()},
    )  # fmt: skip
    (HERE / "v4.json").write_text(json.dumps(out, indent=1))
    show(out)


def launch_rows(flight, every):
    """[s, km/h, km] of a real launch: the booster until it lets go, then the ship"""
    end, out = int(m.habits(flight, "V3")["end"]), []
    for stage, lo, hi in (("booster", 0, end), ("ship", end + 7, 560)):
        for x in csv.DictReader(open(m.place(flight))):
            t = float(x["t_s"])
            if x["stage"] == stage and x["speed_kmh"] and x["alt_km"] and lo <= t <= hi and t % every == 0:
                out.append([int(t), round(float(x["speed_kmh"])), float(x["alt_km"])])
    return out


def page_data():
    """data.js for index.html: both forecasts, the scorecard, our V4 in the game's simulator, and Flight 16 as flown"""
    pred, game, next_one, card = (json.loads((HERE / n).read_text()) for n in ("v4.json", "ingame.json", "flight17.json", "scorecard.json"))
    v3 = {k: [r[k] for f, r in pred["real"].items() if f != "11" and r.get(k) is not None] for k in ITEMS}
    down = {n: coming_down(n) for n in (12, 16)}
    v3.update({f"down{s}": [d[f"down{s}"] for d in down.values()] for s in DOWN})
    keep = ("made", "prediction", "bands", "lift_push_tf", "lift_ratio", "payload_t", "payload_v3_same_method_t")
    data = dict(measures=json.loads((HERE / "flight17-measures.json").read_text())["figures"], v4={k: pred[k] for k in keep}, f17=next_one, card=dict(flights=card["flights"], game=card["game"]), v3=v3, flight16=launch_rows(16, 4), game=game)
    text = "// Made by forecast.py. Real flights: webcast readings by Flight Replay (Erik Hill, MIT licence)\nconst DATA = " + json.dumps(data) + ";\n"
    (HERE / "data.js").write_text(text)
    return text


def show(out):
    print(f"Prediction made {out['made']}: V4's first flight, {out['runs']} simulated flights")
    for k, p in out["prediction"].items():
        seen = [r[k] for f, r in out["real"].items() if r.get(k) is not None and f != "11"]
        print(f"  {p['name']:44s} {p['middle']:>8} {p['unit']:5s} {p['low']:>8} to {p['high']:<8} wide {p['wide_low']:>8} to {p['wide_high']:<8} real V3: {min(seen):.0f} to {max(seen):.0f}" if seen else f"  {p['name']}")
    print("push at liftoff, tf", out["lift_push_tf"], "over weight", out["lift_ratio"], "reaches orbit", out["ship_reaches_orbit"], "payload", out["payload_t"], "V3 same way", out["payload_v3_same_method_t"])
    for name, group in out["tests"].items():
        rows = [x for f in group.values() for x in f.values()]
        print(f"test {name}: {sum(x['inside'] for x in rows)} of {len(rows)} inside the range, typical miss {np.median([abs(x['ranges_off']) for x in rows]):.2f} half-ranges")
        for k in ITEMS:
            x = [(f, g[k]["miss"], g[k]["inside"]) for f, g in group.items() if k in g]
            print(f"    {k:8s}", "  ".join(f"F{f} {a:+.0f}{'' if i else '*'}" for f, a, i in x))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else datetime.date.today().isoformat())
