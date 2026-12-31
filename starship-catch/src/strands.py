"""python strands.py: the last kilometre of the first 200 flights of ../out/fresh-autopilot.csv, for the picture on the page. Writes ../out/strands.json: for each flight whether it was caught, and [metres east of the middle, metres above the catch point] every half second."""
import sys; sys.argv = ["x", "none"]
import catch as K, json, csv
from concurrent.futures import ThreadPoolExecutor
rows = list(csv.DictReader(open(K.O/"fresh-autopilot.csv")))[:200]; st = json.load(open(K.H/"climbs.json")); cases = K.draw(1000, K.SEED)[:200]; K.EXE = K.build()
def one(i):
    c = {**cases[i], **{k: st[i][k] for k in ("alt", "vh", "vv", "range", "prop")}}; f = K.T/f"s{i}.csv"; r = K.spread("home", [c], str(f))[0]; assert r["end"] == rows[i]["end"], (i, r["end"], rows[i]["end"]); P = []
    for x in csv.DictReader(open(f)):
        h, e, n = float(x["height"]), float(x["east"]), float(x["north"])
        if float(x["phase"]) >= 4 and h < 1000 and abs(e) < 900: P.append((round(e, 1), round(h, 1), round(n, 1)))
    Q = [P[0]] if P else []
    for p in P[1:]:
        if abs(p[0]-Q[-1][0])+abs(p[1]-Q[-1][1]) > 1.5: Q.append(p)
    return dict(id=i, end=K.kind(r), p=Q)
with ThreadPoolExecutor(3) as p: json.dump(list(p.map(one, range(200))), open(K.O/"strands.json", "w"), separators=(",", ":"))
