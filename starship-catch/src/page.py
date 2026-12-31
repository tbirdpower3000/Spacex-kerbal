"""python page.py: puts the results into page.html and writes ../page/index.html."""
import csv, json, pathlib, numpy as np
H = pathlib.Path(__file__).resolve().parent.parent; R = json.load(open(H/"out/results.json")); S = json.load(open(H/"out/strands.json")); W = json.load(open(H/"data/weather.json"))["profiles"]
rows = list(csv.DictReader(open(H/"out/fresh-autopilot.csv"))); new = list(csv.DictReader(open(H/"out/fresh-autopilot-try.csv")))
top = np.array([max(np.hypot(u, v) for u, v in zip(W[int(float(r["weather"]))]["u"], W[int(float(r["weather"]))]["v"])) for r in rows]); ok = np.array([r["end"] == "caught" for r in rows]); ok2 = np.array([r["end"] == "caught" for r in new]); B = [0, 15, 25, 35, 45, 200]
R["wind"] = [dict(name="under 15" if i == 0 else "over 45" if i == 4 else f"{B[i]} to {B[i+1]}", n=int(m.sum()), now=round(100*ok[m].mean(), 1), fix=round(100*ok2[m].mean(), 1)) for i in range(5) for m in [(top >= B[i]) & (top < B[i+1])]]
for s in S: s["p"] = [q[:2] for q in s["p"]]
F, X = R["fresh"]["autopilot"], R["fresh"]["autopilot-try"]
T = dict(now_caught=F["caught"], now_pct=F["pct"], now_low=F["low"], now_high=F["high"], k_pct=R["kerbin"]["pct"], k_caught=f'{R["kerbin"]["caught"]:,}', fix_pct=X["pct"], fix_low=X["low"], fix_high=X["high"], left_mid=round(F["left"][1]), left_low=round(F["left"][0]), swung=F["swung"], fixed=R["fresh"]["fixed"], broken=R["fresh"]["broken"], ktry=R["kerbin_try"]["caught"], drag=R["size"]["drag_170"]["pct"], std=R["size"]["standard"]["pct"], gps=R["size"]["gps_wide_area"]["pct"])
d = dict(R=R, S=S); (H/"page").mkdir(exist_ok=True); page = (H/"src/page.html").read_text()
for k, v in T.items(): page = page.replace("{{"+k+"}}", str(v))
assert "{{" not in page; (H/"page/index.html").write_text(page.replace("/*DATA*/null", json.dumps(d, separators=(",", ":")))); print(json.dumps(R["wind"]), json.dumps(R["fresh"]))
