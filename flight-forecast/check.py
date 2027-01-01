"""Quick checks without flying anything: the ranges are in order, the page shows the saved forecasts, and compare.py reads a real flight."""

import json
import pathlib

import compare
import forecast

HERE = pathlib.Path(__file__).resolve().parent


def main():
    for name in ("v4.json", "flight17.json"):
        one(json.loads((HERE / name).read_text()))
    before = (HERE / "data.js").read_text()
    assert forecast.page_data() == before, "data.js was out of date: it is new now, commit it"


def one(data):
    pred = data["prediction"]
    assert set(pred) == set(forecast.ITEMS)
    for k, p in pred.items():
        assert p["wide_low"] <= p["low"] <= p["middle"] <= p["high"] <= p["wide_high"], k
    got = compare.compare(forecast.measured(16), pred)
    assert len(got) == 21
    assert got["down10000"]["verdict"] == "as predicted"  # Flight 16 stands in for V4
    middle = {k: p["middle"] for k, p in pred.items()}
    assert all(x["verdict"] == "as predicted" and x["miss"] == 0 for x in compare.compare(middle, pred).values())
    print(f"forecast of {data['made']}: {len(pred)} figures, ranges and comparison in order")


if __name__ == "__main__":
    main()
