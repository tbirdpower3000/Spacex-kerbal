"""python landings.py <flights> <folder>: the prediction for 18 booster landings in KSP with the real Earth, made before they are flown: 0, 3 or 5 of the 13 landing engines don't light, with the normal and the higher landing burn.
KSP has no wind and knows its own weights and engines exactly, so only the cargo, how hard the air pushes and which engines fail differ from flight to flight. Refuses to write over an earlier prediction."""
import csv, datetime, hashlib, json, pathlib, subprocess, sys, numpy as np, catch as C
n = int(sys.argv[1]); out = pathlib.Path(sys.argv[2]); out.mkdir(exist_ok=True, parents=True); AP = C.H.parent/"starship-mod/src/autopilot"; FILES = [AP/f"{f}.cs" for f in ("Core", "Climb", "Guard", "Ship", "Home")]
if (out/"prediction.json").exists(): raise SystemExit("made already: a prediction is never changed")
C.EXE = C.T/"now.exe"; subprocess.run(["mcs", "-define:NOW", "-optimize+", "-nowarn:219,414,162,168,169,649", f"-out:{C.EXE}", str(C.H/"src/Catch.cs"), *map(str, FILES)], check=True)
GIVEN = ("cda", "liftK", "finK", "cargo"); base = C.draw(n, 1801, on=("air",)); g = np.random.default_rng(1802)
for c in base: c.update(cargo=float(g.uniform(0, 100)), lag=0)
order = [g.permutation(13) for _ in range(n)]; WHAT = dict(left="fuel left at the catch, t", ign_h="height above the arms when the landing burn lights, m", ign_v="speed then, m/s", burn="landing burn, s", off="off center at the catch, m", speed="speed at the catch, m/s"); cases = []; rows = []
for plan in (13, 9):
    start = C.spread("climb", [dict(c, plan=plan) for c in base]); kept = np.array([s["prop"] for s in start])
    for dead in (0, 3, 5):
        cs = [dict(c, plan=plan, dead=sum(1 << int(k) for k in order[i][:dead])) for i, c in enumerate(base)]; _, r = C.fly(cs, start); ok = [i for i, x in enumerate(r) if x["end"] == "caught"]; p = C.rate(r); case = dict(burn="higher" if plan == 9 else "normal", dead=dead, **p, of_3_landings=round(3*len(ok)/n, 2), ends=C.ends(r), fuel_kept_at_separation_t=dict(zip(("low_95", "middle", "high_95"), (round(float(v), 1) for v in np.percentile(kept, (2.5, 50, 97.5))))))
        if len(ok) >= 30:
            X = np.array([[cs[i][k] for k in GIVEN] for i in ok]); Z = np.c_[np.ones(len(ok)), (X-X.mean(0))/X.std(0)]; case["when_caught"] = {}
            for k, words in WHAT.items():
                y = np.array([r[i][k] for i in ok]); share = np.linalg.lstsq(Z, y, rcond=None)[0][1:]; lo, mid, hi = np.percentile(y, (2.5, 50, 97.5)); case["when_caught"][words] = dict(middle=round(float(mid), 2), low_95=round(float(lo), 2), high_95=round(float(hi), 2), u=round(float(y.std(ddof=1)), 2), from_each={a: round(float(s), 2) for a, s in zip(("air drag", "air sideways", "grid fins", "cargo"), share)}, rest_mostly_which_engines=round(float((y-Z@np.r_[y.mean(), share]).std(ddof=1)), 2))
        cases.append(case); print(json.dumps(case), flush=True); rows += [dict(plan=plan, dead=dead, mask=cs[i]["dead"], **{k: cs[i][k] for k in GIVEN}, **{k: v for k, v in x.items() if k != "id"}) for i, x in enumerate(r)]
json.dump(dict(made=datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds"), flights_each=n, world="KSP with the real Earth, no wind", ship="Starship V3 and Super Heavy, cargo 0 to 100 t", spread="one standard deviation: drag 25 %, sideways push 25 %, grid fins 20 % (our judgement); cargo evenly 0 to 100 t; which engines fail by chance", code={f.name: hashlib.md5(f.read_bytes()).hexdigest() for f in FILES+[C.H/"src/Catch.cs"]}, left_out="the steering's own swing in KSP, heating, physics at more than normal speed, touching the tower other than by our simple shapes", cases=cases), open(out/"prediction.json", "w"), indent=1)
k = list(rows[0]); (out/"flights.csv").write_text("\n".join([",".join(k)]+[",".join(x if isinstance(x := y[z], str) else f"{x:.6g}" for z in k) for y in rows])+"\n")
