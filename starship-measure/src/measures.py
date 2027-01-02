"""Accuracy, precision and propagated error: the formulas of ../MEASURES.md, once, for every script.
python measures.py          works all three out for every comparison we have: ../library/measures.csv
python measures.py test     tests the formulas on cases with a known answer
Every function takes plain numbers. Error is always ours minus the reference."""

import csv
import json
import math
import pathlib
import sys

H = pathlib.Path(__file__).resolve().parent.parent
NEED = 3  # similar flights before there is a precision
STUDENT = {2: 4.303, 3: 3.182, 4: 2.776, 5: 2.571, 6: 2.447, 7: 2.365, 8: 2.306, 9: 2.262, 10: 2.228, 15: 2.131, 20: 2.086, 30: 2.042}
COLS = ("id", "about", "compared_with", "unit", "ours", "reference", "accuracy", "accuracy_pct", "precision", "flights", "propagated", "reference_u")
COLS += ("error_u", "times", "verdict", "note")


def mean(x):
    return sum(x) / len(x)


def accuracy(x, r):
    """error, and percent of the reference"""
    return x - r, 100 * (x - r) / r if r else None


def along(ours, real):
    """a whole climb, second by second: the steady part, the changing part, the total and the total in percent"""
    e = [a - b for a, b in zip(ours, real)]
    bias, rms = mean(e), math.sqrt(mean([x * x for x in e]))
    return dict(bias=bias, changing=math.sqrt(max(0, rms**2 - bias**2)), rms=rms, pct=100 * rms / mean(real))


def student(n):
    """the factor for a 95 % range of a mean of n flights"""
    f = n - 1
    return STUDENT[max(k for k in STUDENT if k <= f)] if f <= 30 else 1.96


def precision(x):
    """how much repeats differ; None with fewer than 3, because two flights say almost nothing"""
    n = len(x)
    if n < NEED:
        return None
    s = math.sqrt(sum((v - mean(x)) ** 2 for v in x) / (n - 1))
    return dict(s=s, n=n, mean_u=s / math.sqrt(n), mean_95=student(n) * s / math.sqrt(n))


def precision2(points):
    """landings: pairs of (long, right). The middle's distance from the target, the mean miss, and the scatter round the middle"""
    a, b = (mean([p[i] for p in points]) for i in (0, 1))
    n = len(points)
    s = math.sqrt(sum((p[0] - a) ** 2 + (p[1] - b) ** 2 for p in points) / (n - 1)) if n >= NEED else None
    return dict(off=math.hypot(a, b), miss=mean([math.hypot(*p) for p in points]), s=s, n=n)


def propagate(f, inputs, together=None):
    """f takes a dict of inputs. inputs: name -> (best value, uncertainty). together: (name, name) -> correlation, for inputs that move together"""
    best = {k: v[0] for k, v in inputs.items()}
    share = {k: (f({**best, k: v + u}) - f({**best, k: v - u})) / 2 for k, (v, u) in inputs.items()}
    square = sum(s * s for s in share.values()) + sum(2 * r * share[a] * share[b] for (a, b), r in (together or {}).items())
    return dict(value=f(best), u=math.sqrt(max(0, square)), shares=share)


def error_of(e, u_ours=None, u_ref=0, s=None, n=1):
    """how sure the error e is. With neither a propagated error nor a precision the answer is only a lower limit."""
    u = math.sqrt((u_ours or 0) ** 2 + u_ref**2 + (s * s / n if s is not None else 0))
    z = abs(e) / u if u else None
    verdict = "no uncertainty known" if not u else "within the uncertainty" if z <= 2 else "a real difference"
    return dict(u=u, times=z, verdict=verdict, lower_limit=u_ours is None and s is None)


# ---- every comparison we have


def table(p):
    return list(csv.DictReader(open(p))) if p.exists() else []


def at(track, t):
    """speed in km/h and height in km at a moment of a flight; None where the recording has a gap"""
    for a, b in zip(track, track[1:]):
        if a[0] <= t <= b[0] and b[0] - a[0] <= 6:
            k = (t - a[0]) / (b[0] - a[0] or 1)
            return [a[i] + k * (b[i] - a[i]) for i in (1, 2)]
    return None


def track(name):
    return [(float(r["t_s"]), float(r["speed_ms"]) * 3.6, float(r["altitude_m"]) / 1e3) for r in table(H / f"library/tracks/{name}.csv")]


def similar(a, b):
    """the conditions in MEASURES.md. An unknown condition does not count as the same, except the autopilot's build."""
    near = lambda k, d: is_number(a[k]) and is_number(b[k]) and abs(float(a[k]) - float(b[k])) <= d(float(a[k]))
    same = all(a[k] == b[k] and a[k] != "unknown" for k in ("kind", "world", "gravity", "version", "pilot", "throttle_limit_pct", "failures"))
    return same and near("cargo_t", lambda x: 5) and near("start_fuel_t", lambda x: 0.01 * x)


def is_number(x):
    try:
        return math.isfinite(float(x))
    except ValueError:
        return False


def show(x, digits=3):
    return "" if x is None else f"{x:.{digits}g}" if abs(x) < 100 else f"{x:.0f}"


def row(name, about, versus, unit, ours, ref=None, s=None, n=None, u_ours=None, u_ref=None, note="", repeats=True):
    """one line with all three. Numbers that can't be given say why instead."""
    o = dict(id=name, about=about, compared_with=versus, unit=unit, ours=show(ours, 4), reference=show(ref, 4) or "n/a", note=note)
    o["precision"] = show(s) or (f"not enough flights ({n} of {NEED})" if repeats else "n/a")
    o["flights"] = n if repeats else "n/a"
    o["propagated"] = show(u_ours) or "not worked out"
    o["reference_u"] = show(u_ref) or "n/a"
    missing = dict.fromkeys(("accuracy", "accuracy_pct", "error_u", "times", "verdict"), "n/a")
    return {**o, **(missing if ref is None else judge(ours, ref, u_ours, u_ref, s, n))}


def judge(ours, ref, u_ours, u_ref, s, n):
    """the error, how sure it is, and what that means"""
    e, pct = accuracy(ours, ref)
    w = error_of(e, u_ours, u_ref or 0, s, n or 1)
    o = dict(accuracy=f"{e:+.3g}" if abs(e) < 100 else f"{e:+.0f}", accuracy_pct="n/a" if pct is None else f"{pct:+.1f}")
    o.update(error_u=show(w["u"]) if w["u"] else "unknown", times=show(w["times"]) or "unknown", verdict=w["verdict"])
    if w["lower_limit"]:
        o.update(error_u="at least " + o["error_u"] if w["u"] else "unknown", verdict="not sure: only a lower limit of the uncertainty is known")
    return o


QUANTITY = (("Speed", "km/h", 0, "speed_kmh", "v"), ("Height", "km", 1, "alt_km", "h"))


def climbs(flights, conditions):
    """every climb in KSP on the real Earth, each group of similar flights, against Flight 16"""
    return [r for g in groups(flights, conditions) if g[0]["world"] == "Earth" and g[0]["version"] == "V3" for t in (60, 120) for r in climb(g, t)]


def game(c):
    return "KSP with Principia" if "Principia" in c["gravity"] else "KSP"


def climb(group, t):
    """one group of similar flights at one moment"""
    first = group[0]
    reading = json.load(open(H / "out/results.json"))["real"]["reading_error"][str(t)]
    X, ref = [x for x in (at(track(c["id"]), t) for c in group) if x], at(track("real-16"), t)
    if not X or not ref:
        return []
    out = []
    for what, unit, i, key, letter in QUANTITY:
        p = precision([x[i] for x in X])
        label = f"{first['variant']} Starship in {game(first)}, real Earth, climb by {first['pilot']}: {what.lower()} at T+{t} s"
        m = mean([x[i] for x in X])
        out.append(row(f"{first['id']}-{letter}{t}", label, "real Flight 16", unit, m, ref[i], p and p["s"], len(X), None, reading[key]))
    return out


def groups(flights, conditions):
    """climbs sorted into groups of similar flights"""
    C = {c["id"]: c for c in conditions}
    out = []
    for f in flights:
        c = C.get(f["id"])
        if f["part"] != "climb" or f["kind"] != "KSP" or c is None:
            continue
        home = next((g for g in out if similar(g[0], c)), None)
        if home is None:
            out.append([c])
        else:
            home.append(c)
    return out


def repeats(flights, conditions):
    """how alike similar climbs are: ours on Kerbin, and the real Flights 13 to 16"""
    out = []
    alike = [g for g in groups(flights, conditions) if len(g) >= NEED]
    sets = [(f"{len(g)} similar climbs from {g[0]['world']} in {game(g[0])}", [c["id"] for c in g], (60, 80)) for g in alike]
    sets.append(("Real Flights 13 to 16, climb", ["real-13", "real-14", "real-15", "real-16"], (60, 120)))
    for name, ids, marks in sets:
        T = [track(i) for i in ids]
        for t in marks:
            X = [x for x in (at(a, t) for a in T) if x]
            for what, unit, i, _, letter in QUANTITY:
                p = precision([x[i] for x in X])
                if p:
                    label = f"{name}: {what.lower()} at T+{t} s"
                    note = "flights: " + " ".join(ids)
                    out.append(row(f"repeat-{ids[0]}-{letter}{t}", label, "each other", unit, mean([x[i] for x in X]), s=p["s"], n=p["n"], note=note))
    return out


def simulator():
    """our simulator with full throttle and Flight 16's cargo, with the propagated error from uncertainty.py"""
    path = H / "out/uncertainty.json"
    out = []
    for p in json.load(open(path))["climb"] if path.exists() else []:
        if p["t"] in (60, 120):
            what = "height" if p["what"] == "Altitude" else "speed"
            label = f"Our simulator, full throttle, 44 t of cargo: {what} at T+{p['t']} s"
            note = "before the autopilot's 95 % throttle"
            more = dict(u_ours=p["ours_pm"], u_ref=p["real_pm"], note=note, repeats=False)
            out.append(row(f"sim-{p['id']}", label, "real Flight 16", p["unit"], p["ours"], p["real"], **more))
    return out


def simulator_and_game(flights, conditions):
    """our simulator against KSP: the climb from Kerbin, where KSP's own scatter is known, and the fuel left in orbit of the real Earth"""
    out = []
    for g in (g for g in groups(flights, conditions) if g[0]["world"] == "Kerbin" and game(g[0]) == "KSP" and len(g) >= NEED):
        sim = track("sim-6ea42174")
        for t in (60, 70):
            a, X = at(sim, t), [x for x in (at(track(c["id"]), t) for c in g) if x]
            for what, unit, i, _, letter in QUANTITY if a and len(X) >= NEED else ():
                p = precision([x[i] for x in X])
                label = f"Our simulator, climb from Kerbin: {what.lower()} at T+{t} s"
                note = f"KSP's {p['n']} flights scatter by {show(p['s'])} {unit}"
                more = dict(u_ref=p["mean_u"], note=note, repeats=False)
                out.append(row(f"kerbin-{letter}{t}", label, "the mean of similar KSP flights", unit, a[i], mean([x[i] for x in X]), **more))
    return out + fuel_in_orbit(conditions)


def fuel_in_orbit(conditions):
    """16 t is the simulator's own uncertainty, worked out by simtrace.py"""
    C = {c["id"]: c for c in conditions}
    path, k = H / "library/simulated/flights.json", C.get("ksp-d856b54c")
    if not (path.exists() and k and is_number(k["end_fuel_t"])):
        return []
    left = json.loads(path.read_text())["v3-earth"]["fuel_left_t"]
    label = "Our simulator, 95 % throttle, no cargo: fuel left in a 200 km orbit of the real Earth"
    note = "the KSP flight was a refuelable Starship; its own scatter is not known"
    return [row("fuel-in-orbit", label, "one KSP flight", "t", left, float(k["end_fuel_t"]), u_ours=16, note=note, repeats=False)]


def landings():
    """catches and landings near their target. Lost ships are counted in the note, not averaged in."""
    G = {}
    for r in table(H / "library/landings.csv"):
        if r["role"] != "piece" and r["target"]:
            G.setdefault((r["craft"], r["world"], "Principia" in r["gravity"], r["target"]), []).append(r)
    out = []
    for (craft, world, principia, target), R in G.items():
        where = world + (" with Principia" if principia else "")
        good = [r for r in R if r["end"] != "lost"]
        lost = f"{len(R) - len(good)} of {len(R)} lost"
        name = f"{craft} at the {target} on {where}"
        if not good:
            continue
        P = [(float(r["past_m"]), float(r["right_m"])) for r in good if r["past_m"]]
        d = precision2(P) if len(P) == len(good) else dict(off=mean([float(r["miss_m"]) for r in good]), s=None, n=len(good))
        kind = "middle of the landings" if len(P) == len(good) and len(P) > 1 else "mean miss"
        out.append(row(f"land-{craft}-{where}".replace(" ", "-").lower(), f"{name}: {kind}", "the target", "m", d["off"], 0, d["s"], d["n"], None, 0, lost))
    return out


def coasts():
    """where our sums put a coasting ship, against where KSP with Principia had it.
    All lines of one flight are the same coast, so never repeats of each other"""
    out = []
    for r in table(H / "library/coasts.csv"):
        t = float(r["coast_s"])
        after = f"{t / 86400:.1f} days" if t > 86400 else f"{t / 3600:.0f} hours" if t > 7200 else f"{t / 60:.0f} minutes"
        note = f"{abs(float(r['along_m'])) / 1e3:.3g} km of it along the path; one coast, flight {r['flight']}"
        for key, pull, more in (("all_worlds_m", "all worlds pulling", note), ("one_world_m", "only the Earth's pull", f"one coast, flight {r['flight']}")):
            label = f"Our sums with {pull}, coasting in low orbit: place after {after}"
            name = f"coast-{key[:3]}-{r['flight'][4:]}-{r['coast_s']}"
            out.append(row(name, label, "KSP with Principia", "km", float(r[key]) / 1e3, 0, n=1, u_ref=0, note=more))
    return out


def everything():
    flights, conditions = table(H / "library/flights.csv"), table(H / "library/conditions.csv")
    return simulator() + climbs(flights, conditions) + repeats(flights, conditions) + simulator_and_game(flights, conditions) + landings() + coasts()


def test():
    near = lambda a, b: abs(a - b) < 1e-6
    assert accuracy(105, 100) == (5, 5.0) and accuracy(3, 0) == (3, None)
    a = along([12, 14], [10, 10])
    assert near(a["bias"], 3) and near(a["changing"], 1) and near(a["rms"], math.sqrt(10)) and near(a["pct"], 10 * math.sqrt(10))
    assert precision([1, 2]) is None
    p = precision([1, 2, 3])
    assert near(p["s"], 1) and near(p["mean_u"], 1 / math.sqrt(3)) and near(p["mean_95"], 4.303 / math.sqrt(3))
    q = precision2([(1, 0), (-1, 0), (0, 3)])
    assert near(q["off"], 1) and near(q["s"], 2) and precision2([(3, 4), (3, 4)]) == dict(off=5, miss=5, s=None, n=2)
    print("numbers as expected")
    test_propagation(near)


def test_propagation(near):
    # a product: the shares in percent add as squares; 3 % and 4 % make 5 %
    w = propagate(lambda x: x["a"] * x["b"], dict(a=(10, 0.3), b=(20, 0.8)))
    assert near(w["value"], 200) and near(w["u"], 10) and near(w["shares"]["a"], 6)
    w = propagate(lambda x: x["a"] - x["b"], dict(a=(1, 2), b=(1, 2)), {("a", "b"): 1})
    assert near(w["u"], 0), "two inputs that move together cancel in a difference"
    e = error_of(10, 3, 4)
    assert near(e["u"], 5) and near(e["times"], 2) and e["verdict"] == "within the uncertainty" and not e["lower_limit"]
    assert error_of(11, 3, 4)["verdict"] == "a real difference" and error_of(1, None, 1)["lower_limit"]
    assert near(error_of(1, 0, 0, s=2, n=4)["u"], 1) and error_of(1)["verdict"] == "no uncertainty known"
    assert student(3) == 4.303 and student(13) == 2.228 and student(100) == 1.96
    print("ALL AS EXPECTED")


if __name__ == "__main__":
    if sys.argv[1:] == ["test"]:
        test()
    else:
        R = everything()
        with open(H / "library/measures.csv", "w", newline="") as f:
            out = csv.DictWriter(f, COLS, lineterminator="\n")
            out.writeheader()
            out.writerows(R)
        for r in R:
            said = f"accuracy {r['accuracy']} ({r['accuracy_pct']} %), precision {r['precision']}, propagated {r['propagated']}"
            print(f"{r['about']} [{r['unit']}]: {r['ours']} against {r['reference']}; {said}; error ± {r['error_u']}: {r['verdict']}")
