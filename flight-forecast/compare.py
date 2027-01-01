"""Puts a real flight next to its forecast. It never changes the forecast.
python compare.py 17 readings.csv     (or v4) webcast readings made like starship-sim/data/flight16.csv (t_s, stage, speed_kmh, alt_km)
python compare.py 17 numbers.json     or a few numbers typed by hand, {"meco_t": 131, "meco_v": 4700}: the names are those in flight17.json
Writes comparison.json beside the readings. For V4, with --against ingame, the numbers are set against our own V4 in the game's simulator."""

import json
import pathlib
import sys

import forecast

HERE = pathlib.Path(__file__).resolve().parent


def verdict(real, p):
    if p["low"] <= real <= p["high"]:
        return "as predicted"
    return "in the wide range" if p["wide_low"] <= real <= p["wide_high"] else "outside"


def compare(real, pred):
    out = {}
    for k, p in pred.items():
        if real.get(k) is not None:
            out[k] = dict(name=p["name"], unit=p["unit"], real=round(real[k], 1), predicted=p["middle"], miss=round(real[k] - p["middle"], 1), verdict=verdict(real[k], p))
    return out


def read(path, version):
    return json.loads(path.read_text()) if path.suffix == ".json" else forecast.measured(path, version)


def main(args):
    which, path = args[0], pathlib.Path(args[1])
    saved, version = dict(v4=("v4.json", "V4")).get(which) or (f"flight{which}.json", "V3")
    real = read(path, version)
    if "--against" in args:
        for k, v in json.loads((HERE / "ingame.json").read_text())["cargo_t"]["50"].items():
            if real.get(k) is not None:
                print(f"{forecast.ITEMS[k][0]:46s} real {real[k]:9.1f}  our V4 {v:9.1f}  difference {real[k] - v:+9.1f} {forecast.ITEMS[k][1]}")
        return
    data = json.loads((HERE / saved).read_text())
    out = compare(real, data["prediction"])
    for x in out.values():
        print(f"{x['name']:46s} real {x['real']:9.1f}  predicted {x['predicted']:9.1f}  {x['miss']:+9.1f} {x['unit']:5s} {x['verdict']}")
    counts = {w: sum(x["verdict"] == w for x in out.values()) for w in ("as predicted", "in the wide range", "outside")}
    print(f"prediction made {data['made']}:", counts)
    path.with_name("comparison.json").write_text(json.dumps(dict(prediction_made=data["made"], counts=counts, items=out), indent=1))


if __name__ == "__main__":
    main(sys.argv[1:])
