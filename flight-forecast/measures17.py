"""Flight 17's forecast with the project's three measures: accuracy, precision and propagated error.   python measures17.py -> flight17-measures.json
It adds to flight17.json and doesn't change it. Definitions: starship-measure/MEASURES.md. u is one standard deviation, the 95 % range is value +- 2 u.

Inputs, one standard deviation each, all independent. Cargo, push and fuel are moved up and down one at a time in the simulation:
  cargo     40 +- 4 t      our judgement: Flights 13 to 16 carried 34 to 44 t
  push      +- 0.25 %      booster and ship, from one flight to the next. With more, the speeds of Flights 13 to 16 at T+120 s would differ more than they did
  fuel      +- 0.25 %      the same
  reading   1.2 % speed, 1.6 % height, 1 s     measured: the webcast readings of Flight 16 we start from
  flying    scatter of Flights 13 to 16        measured: how it is steered and throttled. It holds some of the others too, so u is a little wide
Left out: weather, the new launch site, a different path, a failed engine."""

import json
import math
import pathlib

import numpy as np

import flight17
import forecast as f
import model as m
import scorecard as s

HERE = pathlib.Path(__file__).resolve().parent
NEED = 3
READING = {"km/h": 0.012, "km": 0.016, "kPa": 0.029}  # part of the value; pressure: twice the speed's, and the height's through the air's density


def shares(lessons):
    """what each input does to every figure: half the difference between up and down"""
    fly = lambda cargo=40, **x: s.once(lessons[16], "V3", cargo, **x)
    pairs = dict(cargo=(fly(44), fly(36)))
    for name, keys in (("push", ("boost_push", "ship_push")), ("fuel", ("boost_prop", "ship_prop"))):
        pairs[name] = tuple(fly(**dict.fromkeys(keys, x)) for x in (1.0025, 0.9975))
    return {n: {k: (up[k] - down[k]) / 2 for k in up} for n, (up, down) in pairs.items()}


def figure(k, value, part, real):
    unit = f.ITEMS[k][1]
    seen = [real[n][k] for n in (13, 14, 15, 16) if real[n].get(k) is not None]
    if k.startswith("down"):  # Flights 12 and 16 only, and not simulated: 15 % more or less weight for its size moves it by 1 km
        seen, part = [real[n][k] for n in (12, 16)], dict(weight={k: 1.0})
    scatter = float(np.std(seen, ddof=1)) if len(seen) >= NEED else None
    flying = scatter
    if k in flight17.ONCE:  # seen on one flight: it moves with the highest point's time, which was seen on four
        flying = float(np.std([real[n]["apo_t"] for n in (13, 14, 15, 16)], ddof=1))
    # the ship's cutoff speed hardly varies and the readings agree within 11 km/h: 1.2 % of it would be far too much
    reading = 1.0 if unit == "s" else 5.0 if k == "seco_v" else READING[unit] * value
    each = {n: round(x[k], 3) for n, x in part.items()}
    each.update(reading=round(reading, 3), **({} if flying is None else {"flying": round(flying, 3)}))
    u = math.sqrt(sum(x * x for x in each.values()))
    return dict(value=value, u=round(u, 2), reading=round(reading, 2), shares=each, precision=None if scatter is None else round(scatter, 2), n=len(seen), least=flying is None)


def main():
    lessons = {n: m.learn(n, "V2" if n == 11 else "V3") for n in (11, *s.FLIGHTS)}
    real = {n: dict(f.measured(n), **f.SEEN.get(n, {})) for n in lessons}
    saved = json.loads(flight17.OUT.read_text())["prediction"]
    part = shares(lessons)
    out = {k: figure(k, p["middle"], part, real) for k, p in saved.items()}
    (HERE / "flight17-measures.json").write_text(json.dumps(dict(accuracy="open until Flight 17 has flown: ours minus real", figures=out), indent=1))
    for k, x in out.items():
        print(f"{f.ITEMS[k][0]:48s} {x['value']:>8} +- {x['u']:<8} precision {x['precision']} (n={x['n']})  {x['shares']}")


if __name__ == "__main__":
    main()
