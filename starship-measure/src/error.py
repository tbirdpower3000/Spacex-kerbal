"""python error.py: the error of KSP and of the simulator against real Flight 16, from out/results.json. Writes out/error.json.
error = ours - real, in its own unit and in percent of the real value. "sure" is false where the error is no bigger than twice what the webcast can be read to.
"""

import json
import math
import pathlib

H = pathlib.Path(__file__).resolve().parent.parent


def work():
    r = json.loads((H / "out/results.json").read_text())
    s = r["series"]
    T = s["t"]
    U = r["real"]["reading_error"]
    K = sorted(map(int, U))
    points, whole = [], []

    def unsure(t, q):  # straight line between the four moments where the reading error was worked out
        if t <= K[0]:
            return U[str(K[0])][q]
        for a, b in zip(K, K[1:]):
            if t <= b:
                return U[str(a)][q] + (U[str(b)][q] - U[str(a)][q]) * (t - a) / (b - a)
        return U[str(K[-1])][q]

    for who, k in (("KSP", "ksp"), ("Simulator", "sim")):
        for what, unit, c, q in (("Speed", "km/h", "v", "speed_kmh"), ("Altitude", "km", "h", "alt_km")):
            real, ours = s["real16_" + c], s[f"{k}_{c}"]
            e = [b - a for a, b in zip(real, ours)]
            u = [unsure(t, q) for t in T]
            n = len(e)
            rms = lambda x: math.sqrt(sum(i * i for i in x) / len(x))
            mean = sum(e) / n
            mid = sum(real) / n
            for t in K:
                i = T.index(t)
                points.append(
                    dict(
                        id=f"{k}-{c}-{t}",
                        who=who,
                        what=what,
                        unit=unit,
                        t=t,
                        real=real[i],
                        unsure=u[i],
                        ours=ours[i],
                        error=round(e[i], 2),
                        error_pct=round(100 * e[i] / real[i], 1),
                        sure=abs(e[i]) > 2 * u[i],
                    )
                )
            whole.append(
                dict(
                    id=f"{k}-{c}",
                    who=who,
                    what=what,
                    unit=unit,
                    bias=round(mean, 2),
                    scatter=round(math.sqrt(max(0, rms(e) ** 2 - mean**2)), 2),
                    total=round(rms(e), 2),
                    unsure=round(rms(u), 2),
                    total_pct=round(100 * rms(e) / mid, 1),
                    unsure_pct=round(100 * rms(u) / mid, 1),
                    times=round(rms(e) / rms(u), 1),
                    seconds=n,
                )
            )
    return dict(points=points, whole=whole)


if __name__ == "__main__":
    o = work()
    (H / "out/error.json").write_text(json.dumps(o, indent=1))
    for w in o["whole"]:
        assert abs(w["bias"] ** 2 + w["scatter"] ** 2 - w["total"] ** 2) < 0.02 * max(1, w["total"] ** 2)
        print(w)
    for p in o["points"]:
        print(p["id"], p["real"], "+-", p["unsure"], p["ours"], p["error"], p["error_pct"], p["sure"])
