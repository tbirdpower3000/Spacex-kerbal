"""The mod's own real-Earth launches, measured like the real flights: what KSP did, and what the autopilot's simulator says it should do.
python ksp.py [flights.js]   -> ksp.json. flights.js is the flight replay page's data, made by ../flight-replay/build.py"""

import json
import pathlib
import sys

import numpy as np

import model as m

HERE = pathlib.Path(__file__).resolve().parent
V3 = {"earth-3": "Refuelable Starship, autopilot", "earth-2": "Tanker, autopilot", "sim-v3-earth": "Autopilot's simulator"}


def items(flight):
    """the launch's items, as in forecast.measured()"""
    end = flight["split"]
    up = np.array([r[:3] for r in flight["booster"] if r[0] <= end and r[1] is not None and r[2] is not None], float)
    t, v, h = up.T
    q = 0.5 * m.air(h)[0] * v**2 / 1e3
    at = lambda s, y: float(np.interp(s, t, y))
    out = {f"v{s}": at(s, v) * 3.6 for s in (30, 60, 90, 120)}
    out.update(h60=at(60, h) / 1e3, h120=at(120, h) / 1e3, maxq=float(q.max()), maxq_t=float(t[q.argmax()]), meco_t=end, meco_v=float(v[-1] * 3.6), meco_h=float(h[-1] / 1e3))
    off = [x[0] for x in flight["marks"] if x[1] == "Ship engines off"][0]
    s = min((r for r in flight["ship"] if r[1] is not None and r[2] is not None), key=lambda r: abs(r[0] - off))
    out.update(seco_t=off, seco_v=s[1] * 3.6, seco_h=s[2] / 1e3)
    return {k: round(x, 1) for k, x in out.items()}


def main(path):
    text = pathlib.Path(path).read_text()
    flights = {f["id"]: f for f in json.loads(text[text.index("= [") + 2 : text.rindex("]") + 1])}
    done = {k: dict(name=n, items=items(flights[k])) for k, n in V3.items()}
    (HERE / "ksp.json").write_text(json.dumps(done, indent=1))
    for k in done["earth-3"]["items"]:
        print(f"{k:8s}", *(f"{d['items'][k]:10.1f}" for d in done.values()))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else HERE.parent / "flight-replay/flights.js")
