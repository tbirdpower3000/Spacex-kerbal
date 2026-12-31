"""python flight16.py <folder>: writes the small Flight 16 table the plugin compares with, and its licence, from ../../starship-sim/data."""

import csv
import shutil
import sys
import pathlib

D = pathlib.Path(__file__).resolve().parents[2] / "starship-sim/data"


def write(folder):
    O = pathlib.Path(folder)
    O.mkdir(parents=True, exist_ok=True)
    o = [
        "# Flight 16: seconds, craft, km/h, km. Read off the webcast by Flight Replay (github.com/egnaro9/flight-replay), "
        "MIT licence, copyright Erik Hill. Not SpaceX data."
    ]
    for r in csv.DictReader(open(D / "flight16.csv")):
        if r["speed_kmh"] and r["alt_km"] and float(r["t_s"]) <= 606 and r["provenance"] == "speed:read;alt:read":
            o.append(f"{float(r['t_s']):g},{r['stage']},{float(r['speed_kmh']):g},{float(r['alt_km']):g}")
    (O / "flight16.csv").write_text("\n".join(o) + "\n")
    shutil.copyfile(D / "LICENSE-flight-replay.txt", O / "LICENSE-flight-replay.txt")


if __name__ == "__main__":
    write(sys.argv[1])
