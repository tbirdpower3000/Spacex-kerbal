"""python improve.py: turns the flight data into suggestions. Nothing is changed; it only writes ../out/improve.json. Run measure.py first. Needs numpy, Mono.
1. How hard does the real Starship push? The engine push and the g limit are fitted on Flights 13 and 14 only, then tried on 15 and 16, which the fit never saw.
2. How much fuel should a mission plan keep back? The uncertainty of the inputs is carried through to the fuel left in orbit."""

import json
import pathlib
import sys
import numpy as np

H = pathlib.Path(__file__).resolve().parent.parent
S = H.parent
sys.path[:0] = [str(H / "src"), str(S / "starship-sim/src")]
import check
import uncertainty as U

FIT, TEST = (13, 14), (15, 16)
G = np.arange(10, 125)


def miss(f, push, glim):
    o, d, _, _ = check.booster(f, None, "real", push, glim)
    return (np.interp(G, o[:, 0], o[:, 1]) - np.interp(G, d[:, 0], d[:, 1])) * 3.6


rms = lambda *e: float(np.sqrt(np.mean(np.concatenate(e) ** 2)))


def fit(flights):
    best = (1e9, 1, 2.57)
    for step in (0.04, 0.01):  # a coarse net, then a fine one round the best point
        _, p0, g0 = best
        P = np.arange(-3, 4) * step + (p0 if step < 0.04 else 0.92)
        L = np.arange(-3, 4) * step * 4 + (g0 if step < 0.04 else 2.4)
        for p in P:
            for g in L:
                best = min(best, (rms(*(miss(f, p, g) for f in flights)), round(float(p), 3), round(float(g), 3)))
    return best


if __name__ == "__main__":
    out = {}
    e, push, glim = fit(FIT)
    print("fit", e, push, glim)
    out["push"] = dict(
        push=push,
        g_limit=glim,
        was=dict(push=1.0, g_limit=2.57),
        rows=[
            dict(
                id=f"flight{f}",
                flight=f"Flight {f}",
                use="Fitted" if f in FIT else "Checked" if f in TEST else "Checked, slower climb",
                before=round(rms(miss(f, 1, 2.57))),
                after=round(rms(miss(f, push, glim))),
            )
            for f in (12, 13, 14, 15, 16)
        ],
    )
    base = {k: v[1] for k, v in U.CLIMB.items()}
    r = U.climbs([base, {**base, "thrust": push}])
    T = U.MARK
    v = np.interp(T, *U.M.speed(16))
    h = np.interp(T, *U.M.height(16))
    out["climb"] = [
        dict(
            id=str(t),
            t=t,
            speed_before=round(r[0][i] - v[i]),
            speed_after=round(r[1][i] - v[i]),
            alt_before=round(r[0][4 + i] - h[i], 1),
            alt_after=round(r[1][4 + i] - h[i], 1),
        )
        for i, t in enumerate(T)
    ]
    M = []
    for load in (0, 50, 100):
        inp = {k: ((n, load, 0, why) if k == "cargo" else (n, b, s, why)) for k, (n, b, s, why) in U.CLIMB.items()}
        b, share, rss, mc = U.study(inp, lambda c: U.climbs(c, True), 0)
        lost = {k: abs(float(x[0])) for k, x in zip(inp, share)}
        M.append(
            dict(
                id=f"cargo{load}",
                cargo=load,
                left=round(float(b[0])),
                pm=round(float(rss[0])),
                plan=round(float(b[0] - 1.645 * rss[0])),
                most=U.CLIMB[max(lost, key=lost.get)][0],
            )
        )
    out["missions"] = M
    json.dump(out, open(H / "out/improve.json", "w"), indent=1)
    print(json.dumps(out, indent=1))
