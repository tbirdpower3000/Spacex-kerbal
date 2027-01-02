"""flights.js for the page, from what duel.exe, race.exe and stats.py wrote. python3 make_data.py <folder of the results> <out folder>"""
import json, sys
W, O = sys.argv[1], sys.argv[2]; S = json.load(open(W + "/stats.json")); P = {}
for n in ("eagle-apollo", "eagle-ours", "starship-apollo", "starship-apollo-tuned", "starship-ours"):
    d = json.load(open(f"{W}/out/{n}.json")); names = list(dict.fromkeys(r[8] for r in d)); P[n] = dict(names=names, rows=[[r[0], round(r[1]), round(r[2], 1 if r[2] < 300 else 0), round(r[3], 1), round(r[4], 1), r[5], round(r[6], 1), round(r[7], 2), names.index(r[8])] for r in d])
for n in ("climb-ours", "climb-shuttle", "climb-shuttle-direct"):
    d = json.load(open(f"{W}/many/{n}.json")); P[n] = dict(names=["booster", "ship", "coast", "round"], rows=[[r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[8], int(r[9]) - 1] for r in d])
open(O + "/flights.js", "w").write("window.FLIGHTS=" + json.dumps(dict(paths=P, stats=S), separators=(",", ":")) + ";\n")
