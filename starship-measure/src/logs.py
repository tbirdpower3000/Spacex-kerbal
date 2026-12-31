"""Pulls the flights out of a KSP.log (lines written by our StarshipV3 plugin every 2 s in the air), so they can be measured.
python logs.py <KSP.log> <name>   ->  ../data/ksp-<name>-1.csv, -2.csv ... one file per climb from the pad
Only numbers are kept: no names, saves or paths. The log's clock is real time, so each climb is checked against the fuel burnt."""

import csv
import pathlib
import re
import sys
import numpy as np

H = pathlib.Path(__file__).resolve().parent.parent
LINE = re.compile(
    r"\[LOG (\d+):(\d+):([\d.]+)\] \[StarshipV3\] ([\w ]+): alt (-?\d+) m, speed (\d+) m/s, falling (-?\d+) m/s, "
    r"nose to motion (\d+) deg.*?air ([\d.]+) kPa, mass (\d+) t, throttle ([\d.]+)"
)


def climbs(path):
    """lists of (clock s, altitude m, speed m/s, climb m/s, nose deg, air kPa, mass t, throttle), pad to the last line in a row"""
    out, cur = [], None
    for l in open(path, encoding="utf-8", errors="replace"):
        m = LINE.search(l)
        if not m:
            continue
        h, mi, s = m.groups()[:3]
        r = (int(h) * 3600 + int(mi) * 60 + float(s), *(float(x) for x in m.groups()[4:]))
        r = r[:3] + (-r[3],) + r[4:]
        if m.group(4) == "Waiting for air" and r[2] < 1:
            cur = []
            out.append(cur)
            continue  # standing on the pad
        if cur is None:
            continue
        if m.group(4) != "Climbing" or cur and r[0] - cur[-1][0] > 5:
            cur = None
            continue
        cur.append(r)
    return [np.array(c) for c in out if len(c) > 10]


if __name__ == "__main__":
    for i, c in enumerate(climbs(sys.argv[1]), 1):
        k = c[:4]
        a, b = np.polyfit(k[:, 0], k[:, 2], 1)
        t0 = -b / a  # liftoff: where the first speeds run back to zero
        full = (c[:, 7] > 0.99) & (np.r_[0, np.diff(c[:, 6])] > -80)
        q = c[full][:20]
        rate = -np.polyfit(q[:, 0], q[:, 6], 1)[0]
        f = H / f"data/ksp-{sys.argv[2]}-{i}.csv"
        w = csv.writer(open(f, "w", newline=""))
        w.writerow("t_s,altitude_m,speed_ms,climb_ms,nose_deg,air_kpa,mass_t,throttle".split(","))
        for r in c:
            w.writerow([round(r[0] - t0, 2), *(f"{x:g}" for x in r[1:])])
        print(f"{f.name}: {len(c)} lines, T+{c[0,0]-t0:.1f} to T+{c[-1,0]-t0:.1f} s, up to {c[:,1].max()/1e3:.0f} km, burns {rate:.2f} t/s at full power")
