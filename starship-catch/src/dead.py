"""python dead.py <flights> <dead,dead,...> <plan,plan,...> [kerbin] [beside]: the 1,000-catches world (wind, sensor and weight errors) with landing engines that don't light, flown by the autopilot in starship-mod.
beside: with the safe approach, 40 m in front of the tower first. plan 13 is the normal landing burn, 9 the higher one. Every case flies the same dice, so they compare flight by flight. Needs what catch.py needs. Results: ../out/dead-<world>.csv, or dead-<world>-beside.csv"""
import subprocess, sys, numpy as np, catch as C
AP = C.H.parent/"starship-mod/src/autopilot"; n = int(sys.argv[1]); deads, plans = ([int(x) for x in a.split(",")] for a in sys.argv[2:4]); kerbin = "kerbin" in sys.argv; beside = 40 * ("beside" in sys.argv)
C.EXE = C.T/"now.exe"; subprocess.run(["mcs", "-define:NOW", "-optimize+", "-nowarn:219,414,162,168,169,649", f"-out:{C.EXE}", str(C.H/"src/Catch.cs"), *(str(AP/f"{f}.cs") for f in ("Core", "Climb", "Guard", "Ship", "Home"))], check=True)
base = C.draw(n, 2801, C.KERBIN if kerbin else C.EARTH, ("weight", "engines", "air", "launch") if kerbin else C.GROUPS, 0 if kerbin else 1)
if kerbin: [x.update(dryErr=0, fuelErr=0, heavy=1, guess=1, push=1, isp=1, crook=0, lag=0, climbDrag=1) for x in base]
order = [np.random.default_rng([2801, i]).permutation(13) for i in range(n)]; rows = []
for p in plans:
    start = C.spread("climb", [dict(c, plan=p, beside=beside) for c in base])
    for d in deads:
        cs = [dict(c, plan=p, beside=beside, dead=sum(1 << int(k) for k in order[i][:d])) for i, c in enumerate(base)]; _, r = C.fly(cs, start); ok = [x for x in r if x["end"] == "caught"]; q = lambda k: [round(float(v), 1) for v in np.percentile([x[k] for x in ok], (5, 50, 95))] if ok else None
        print("kerbin" if kerbin else "earth", "beside" if beside else "straight", "plan", p, "dead", d, C.rate(r), C.ends(r), "left", q("left"), "burn s", q("burn"), "from m", q("ign_h"), "start", round(float(np.mean([s["prop"] for s in start]))), flush=True); rows += [dict(plan=p, dead=d, **x) for x in r]
k = list(rows[0]); open(C.O/f"dead-{'kerbin' if kerbin else 'earth'}{'-beside' if beside else ''}.csv", "w").write("\n".join([",".join(k)]+[",".join(x if isinstance(x := y[z], str) else f"{x:.6g}" for z in k) for y in rows])+"\n")
