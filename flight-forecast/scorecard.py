"""How good are our simulations against SpaceX's flights?   python scorecard.py   -> scorecard.json

Every flight is predicted only from the flights before it, as if it hadn't flown yet: Flight 12 from 11, 13 from 12, 14 from 12 and 13...
Three things are scored on the same numbers:
  sim      the forecast model (model.py), 1,000 simulated flights each
  anchored the last real flight's numbers, plus the change our simulation expects from that flight to the next
  last     no simulation at all: "it will be like the last flight". A simulation has to beat this to be worth anything.
A miss is counted in normal differences: how much that number usually changes from one V3 flight to the next."""

import json
import pathlib

import numpy as np

import forecast as f
import model as m

HERE = pathlib.Path(__file__).resolve().parent
FLIGHTS = (12, 13, 14, 15, 16)
SKIP = ("back_t", "light_t", "catch_t")  # read on one flight only


def walk(lessons, real, rng):
    """the prediction of each flight from the earlier ones"""
    out = {}
    for n in FLIGHTS:
        before = [(lessons[g], 1) for g in lessons if g < n and (g != 11 or n == 12)]
        new = n == 12
        out[n] = f.summary(f.results(*f.runs("V3", before, 1000, rng, new, m.CARGO[n])[1:]))
    return out


def once(lesson, version, cargo, **factor):
    """one flight with the middle value of everything, flown with one real flight's habits. factor: boost_push=1.01 is 1 % more push"""
    home = lesson["home"] or dict(tilt=0.0, push=1.1, drag=1.3, burn=m.LAND_BURN)
    zero = np.zeros(1, int)
    spec = m.one(dict(m.VERSIONS[version], cargo=float(cargo)), 1)
    for k, x in factor.items():
        spec[k] = spec[k] * x
    got = m.fly(spec, m.habit_rows([lesson["habit"]], zero), m.habit_rows([lesson["path"]], zero), m.habit_rows([home], zero))
    return {k: float(x[0]) for k, x in f.results(*got).items()}


def anchored(lessons, real, n, version, cargo):
    """the last real flight's own numbers, plus the change our simulation expects from it to the next one.
    The simulation's own errors are in both of its flights, so most of them cancel"""
    out = {}
    for last in sorted(g for g in lessons if g < n):  # a later flight replaces an earlier one where its webcast showed the number
        before, after = once(lessons[last], "V2" if last == 11 else "V3", m.CARGO[last]), once(lessons[last], version, cargo)
        out.update({k: real[last][k] + after[k] - before[k] for k in before if real[last].get(k) is not None})
    return out


def usual(real):
    """how far a number normally moves from one V3 flight to the next"""
    out = {}
    for k, (_, _, places) in f.ITEMS.items():
        x = [real[n][k] for n in FLIGHTS if real[n].get(k) is not None]
        if len(x) > 2:
            out[k] = max(float(np.mean(np.abs(np.diff(x)))), 0.5 * 10**-places)
    return out


def score(pred, real, near):
    step, rows = usual(real), []
    for n in FLIGHTS:
        for k, p in pred[n].items():
            if k in SKIP or k not in step or real[n].get(k) is None or k not in near[n]:
                continue
            x = real[n][k]
            last = next((real[g][k] for g in range(n - 1, 10, -1) if real[g].get(k) is not None), None)
            rows.append(dict(flight=n, item=k, real=round(x, 1), sim=p["middle"], low=p["low"], high=p["high"], anchored=round(near[n][k], 1), last=last, usual=round(step[k], 2)))
    return rows


def table(rows):
    """flight -> how many were inside the range, and the typical miss of each way, in normal differences"""
    out = {}
    for n in FLIGHTS:
        mine = [r for r in rows if r["flight"] == n and r["last"] is not None]
        miss = lambda w: round(float(np.median([abs(r["real"] - r[w]) / r["usual"] for r in mine])), 2)
        out[n] = dict(inside=sum(r["low"] <= r["real"] <= r["high"] for r in mine), of=len(mine), sim=miss("sim"), anchored=miss("anchored"), last=miss("last"))
    return out


def again(flown, k):
    """the next such launch in KSP: between the two flown so far, and as far again on both sides"""
    mid, half = (flown[0] + flown[1]) / 2, max(abs(flown[0] - flown[1]), 10 ** -f.ITEMS[k][2])
    return [round(x, 1) for x in (mid - half, mid, mid + half)]


def game(real):
    """KSP and the autopilot's simulator next to V3's later flights: the gaps to close, biggest first"""
    ksp = json.loads((HERE / "ksp.json").read_text())
    out = []
    for k in ksp["earth-3"]["items"]:
        seen = [real[n][k] for n in (13, 14, 15, 16)]
        flown = [ksp[i]["items"][k] for i in ("earth-3", "earth-2")]
        out.append(dict(item=k, name=f.ITEMS[k][0], unit=f.ITEMS[k][1], real_low=round(min(seen), 1), real_high=round(max(seen), 1), ksp=flown, autopilot=ksp["sim-v3-earth"]["items"][k], next=again(flown, k), gap=round(float(np.mean(flown) - np.mean(seen)), 1)))
    return out


def main():
    lessons = {n: m.learn(n, "V2" if n == 11 else "V3") for n in (11, *FLIGHTS)}
    real = {n: f.measured(n) for n in lessons}
    pred = walk(lessons, real, np.random.default_rng(7))
    near = {n: anchored(lessons, real, n, "V3", m.CARGO[n]) for n in FLIGHTS}
    rows = score(pred, real, near)
    out = dict(flights=table(rows), rows=rows, game=game(real))
    (HERE / "scorecard.json").write_text(json.dumps(out, indent=1))
    for n, t in out["flights"].items():
        print(n, t)
    for g in out["game"]:
        print(f"{g['name']:42s} real {g['real_low']} to {g['real_high']}  KSP {g['ksp']}  autopilot {g['autopilot']}  gap {g['gap']} {g['unit']}")
    return out


if __name__ == "__main__":
    main()
