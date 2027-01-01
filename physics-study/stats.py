"""Adds up the test flights of the Moon trip autopilot. python3 stats.py <folder with the CSV files> > trips.json"""
import csv
import glob
import json
import os
import statistics as st
import sys

out = {}
for world in ("Moon", "Mun"):
    for name, kind in (("KSP's gravity, autopilot as it is", "ksp-nbody"), ("all worlds, autopilot as it is", "nbody-nbody"), ("all worlds, trial rewrite", "nbody-trial")):
        rows = [r for f in sorted(glob.glob(os.path.join(sys.argv[1], f"{world}-{kind}-*.csv"))) for r in csv.reader(open(f))]
        outs, homes = ([r for r in rows if r[1] == w] for w in ("out", "home"))
        done = [r for r in homes if r[2] == "1"]
        d = out[f"{world}: {name}"] = {"flights": len(outs), "there": sum(r[2] == "1" for r in outs), "there_and_back": len(done),
                                       "stopped": dict()}
        for r in rows:
            if r[2] != "1":
                why = r[10] or ("ended in another orbit, %s" % r[1])
                d["stopped"][why] = d["stopped"].get(why, 0) + 1
        for way, l in (("out", outs), ("home", homes)):
            x = [100 * (float(r[6]) / float(r[5]) - 1) for r in l if r[2] == "1"]
            if len(x) > 2:
                d[way] = {"over_plan_pct": st.mean(x), "s": st.stdev(x), "n": len(x), "most": max(x), "burnt_ms": st.mean(float(r[6]) for r in l if r[2] == "1"),
                          "corrections": st.mean(float(r[7]) for r in l if r[2] == "1")}
json.dump(out, sys.stdout, indent=1)
