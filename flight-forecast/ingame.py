"""What OUR Starship V4 does on the real Earth, flown by the mod's autopilot in its own simulator: the prediction for KSP, not for SpaceX.
python ingame.py   -> ingame.json (needs Mono, under a minute). Uses ../starship-v4/src/sim4.py and starship-measure/src/simtrace.py unchanged.
The ship's flight home is left out: on 2026-12-31 the game's drag at orbital speed was up to 1.9 times our simulator's."""

import csv
import json
import pathlib
import shutil
import sys
import tempfile

import numpy as np

H = pathlib.Path(__file__).resolve().parent
sys.path[:0] = [str(H.parent / "starship-v4/src"), str(H.parent / "starship-measure/src")]
import sim4  # noqa: E402
import simtrace  # noqa: E402

import model as m  # noqa: E402

CARGO = (0, 50, 100)


def trace(folder):
    """runs the launches, each followed by the booster's flight home; returns cargo -> rows"""
    home = pathlib.Path(folder)
    src = home / "autopilot"
    src.mkdir()
    for n in ("Core.cs", "Climb.cs", "Home.cs", "Ship.cs"):
        shutil.copy(sim4.A / n, src / n)
    text = simtrace.once(sim4.source(), "return back ?? new Case", "if (TR != null && back != null) { trNext = 0; Fly(back, false); } return back ?? new Case")
    (src / "Sim.cs").write_text(text)
    exe = simtrace.build(home, src)
    jobs = {c: simtrace.start(exe, home / f"{c}.csv", "launch", "earth", c) for c in CARGO}
    out = {}
    for c, p in jobs.items():
        p.communicate()
        assert p.returncode == 0
        rows = list(csv.DictReader(open(home / f"{c}.csv")))
        out[c] = [(float(r["t_s"]), float(r["speed_ms"]) * 3.6, float(r["altitude_m"]) / 1e3, r["phase"]) for r in rows]
    return out


def events(rows):
    """the items of v4.json, as far as the simulator shows them"""
    stack, ship = ([r for r in rows if r[3] == n] for n in ("stack", "ship"))
    booster = [r for r in rows if r[3] not in ("stack", "ship")]
    t, v, h = (np.array([r[i] for r in stack]) for i in range(3))
    sep = stack[-1][0]
    q = 0.5 * m.air(h * 1e3)[0] * (v / 3.6) ** 2 / 1e3
    at = lambda s, y: float(np.interp(s, t, y))
    out = {f"v{s}": at(s, v) for s in (30, 60, 90, 120) if s <= sep}
    out.update({f"h{s}": at(s, h) for s in (60, 120) if s <= sep}, maxq=q.max(), maxq_t=t[q.argmax()], meco_t=sep, meco_v=v[-1], meco_h=h[-1])
    fast = max(ship, key=lambda r: r[1])
    out.update(seco_t=fast[0], seco_v=fast[1], seco_h=fast[2])
    top = max(booster, key=lambda r: r[2])
    down = [r for r in booster if r[0] > top[0]]
    out.update(apo_h=top[2], apo_t=sep + top[0], fast_v=max(r[1] for r in down), catch_t=sep + booster[-1][0])
    lit = [r[0] for r in down if r[3].startswith("Landing")]
    out["light_t"] = sep + lit[0]
    return {k: round(float(x), 1) for k, x in out.items()}, sorted({r[3] for r in booster})


def main():
    folder = tempfile.mkdtemp()
    got = trace(folder)
    shutil.rmtree(folder)
    out = {}
    for c, rows in got.items():
        out[str(c)], phases = events(rows)
        print(c, "t of cargo", out[str(c)], phases)
    line = [(t, round(v), round(h, 1)) for t, v, h, p in got[50] if p in ("stack", "ship") and round(t) % 5 == 0]
    data = dict(made_with="autopilot build hud-21", note="our V4 in the autopilot's simulator, real Earth", cargo_t=out, track=line)
    (H / "ingame.json").write_text(json.dumps(data, indent=1))


if __name__ == "__main__":
    main()
