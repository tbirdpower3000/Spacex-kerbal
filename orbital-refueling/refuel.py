"""Starship orbital refueling: concept-study calculations.   python refuel.py   -> prints tables, writes results.json
Not flight-ready engineering. Needs: pip install numpy CoolProp
Every input is tagged  P = published, T = textbook value, E = estimate from this project, G = guess.  Change one and rerun."""
import json, sys, numpy as np
from math import pi, sqrt, exp, tanh, log
from CoolProp.CoolProp import PropsSI
g0, SB = 9.80665, 5.670e-8
IN = dict(
    R=4.5,             # P hull radius, m
    cap=1600.,         # P V3 ship propellant, t (project spec.py / stats.py)
    of=1170 / 330,     # P oxygen:methane by mass (Wikipedia, older ship; V3 split not published)
    dry=100.,          # E tanker empty mass, t
    depot_dry=120.,    # G depot empty mass, t
    land=40.,          # E tanker's own fuel for deorbit and landing, t
    load=100.,         # P V3 goal, t to orbit (Flight 16 in December 2026 reportedly carried about 41 t)
    p_store=1.2e5,     # G pressure the stored liquid is in balance with, Pa
    dp=1.0e5,          # G pressure difference tanker -> depot, Pa
    p_push=3.0e5,      # G tanker tank pressure while pushing, Pa
    T_gas=200.,        # G temperature of the pushing gas, K
    gas_factor=2.,     # G extra gas because some condenses on the cold liquid
    pipe=.15,          # G inside width of each transfer line, m
    pipe_len=15., K=6.,# G line length, m; losses in bends, valves, coupling
    isp_cold=55.,      # T cold vented gas, s (checked below)
    isp_hot=300.,      # G small burning thrusters, s
    a_floor=2e-5,      # P lowest settling shown to work, g (Saturn, in Kutter 2006)
    eps_mli=.016,      # P working insulation figure, MIT THERMOS paper
    mli_leaks=2.,      # G pipes and supports double the leak
    tank_len=25.6,     # P/E barrel length around the main tanks, m
    alt=300e3, beta=30.)  # G orbit height, m; sun angle to orbit plane, degrees
I = IN; R = I["R"]; out = {}
def fluid(n):
    T = PropsSI("T", "P", I["p_store"], "Q", 0, n); q = lambda k, x: PropsSI(k, "P", I["p_store"], "Q", x, n)
    return dict(T=T, rho=q("D", 0), sig=PropsSI("I", "T", T, "Q", 0, n), hfg=q("H", 1) - q("H", 0), mu={"Oxygen": 1.9e-4, "Methane": 1.15e-4}[n], M=PropsSI("M", n), gam=1.4 if n == "Oxygen" else 1.3)
F = {"LOX": fluid("Oxygen"), "CH4": fluid("Methane")}; NAME = {"LOX": "Oxygen", "CH4": "Methane"}
share = {"LOX": I["of"] / (1 + I["of"]), "CH4": 1 / (1 + I["of"])}
# ---------------------------------------------------------------- 1 settling and slosh
def bond_accel(f, Bo=10): return Bo * f["sig"] / (f["rho"] * R * R)           # Bo = rho a R^2 / sigma (Hoffman 2024)
def period(a, h=6): return 2 * pi / sqrt(1.841 * a * g0 / R * tanh(1.841 * h / R))    # T first sideways slosh mode in a cylinder; a in g
def settle_time(a, h=6): return 3 * period(a, h)                               # P settled = about 3 wave periods (Hoffman 2023)
def burn(mass_t, a_g, isp): return mass_t * 1e3 * a_g * g0 / (isp * g0)        # kg/s to push the docked pair
def vented_isp(f, T): return sqrt(2 * f["gam"] / (f["gam"] - 1) * 8.314 / f["M"] * T) / g0 * .9
# ---------------------------------------------------------------- 2 the transfer
A = pi * I["pipe"] ** 2 / 4
def line_flow(f, dp=None, d=None):
    d = d or I["pipe"]; dp = dp or I["dp"]; v = 3.
    for _ in range(40): v = sqrt(2 * dp / (f["rho"] * (1 + I["K"] + .25 / log(5.74 / (f["rho"] * v * d / f["mu"]) ** .9, 10) ** 2 * I["pipe_len"] / d)))
    return v * pi * d * d / 4, v                                               # m3/s, m/s
def vol(h): return pi * h * h * (R - h / 3) if h < R else 2 / 3 * pi * R ** 3 + pi * R * R * (h - R)     # round-bottomed tank
def level(V):
    lo, hi = 0, 60
    for _ in range(60):
        m = (lo + hi) / 2; lo, hi = (m, hi) if vol(m) < V else (lo, m)
    return lo
def dip(Q, a): return .69 * (Q * Q / (a * g0)) ** .2                          # P Lubin & Springer: depth at which gas is sucked in
def dip_flow(h, a): return sqrt(a * g0 * (h / .69) ** 5)                       # same formula turned round: fastest safe flow
def transfer(load, mass, a1, a2, isp, vane=1., dt=2., d=None):
    """Drain both tanks. Push a1 (g) while deep, a2 once either tank has to slow down. Stops when pushing costs more than it moves.
    vane < 1 = outlet vanes cut the suck-in depth by that factor."""
    V = {k: load * 1e3 * share[k] / F[k]["rho"] for k in F}; Q = {k: line_flow(F[k], d=d)[0] for k in F}
    t = settle_time(a1); used = burn(mass, a1, isp) * t; got = 0; best = (-used, t, used, 0.); slow = False; bulk = None
    while t < 4e5:
        a = a2 if slow else a1; step = 0; lim = False
        for k in F:
            if V[k] <= 1e-6: continue
            q = min(Q[k], dip_flow(level(V[k]) / vane, a)); lim |= q < Q[k] * .999; dv = min(q * dt, V[k]); V[k] -= dv; step += dv * F[k]["rho"]
        if lim and not slow: slow = True; bulk = t
        b = burn(mass, a, isp) * dt; got += step; used += b; t += dt
        if got - used > best[0]: best = (got - used, t, used, got)
        if slow and step < b or got > load * 1e3 * .99999: break
        if t > 3e4: dt = 20.
    net, t, used, got = best
    return dict(minutes=t / 60, settle_t=used / 1e3, left_t=load - got / 1e3, moved_t=got / 1e3, net_t=net / 1e3)
def best_push(load, mass, isp, vane=1., d=None):
    grid = [x for x in np.geomspace(2e-5, 3e-3, 12)]; c = []
    for a1 in grid:
        for a2 in grid:
            if a2 >= a1: r = transfer(load, mass, a1, a2, isp, vane, dt=5. if load < 300 else 30., d=d); c.append((r["net_t"], a1, a2, r))
    return max(c, key=lambda x: x[0])
def push_gas(load): return {k: load * share[k] / F[k]["rho"] * PropsSI("D", "P", I["p_push"], "T", I["T_gas"], NAME[k]) * I["gas_factor"] for k in F}  # t
# ---------------------------------------------------------------- 3 heat and boil-off in low Earth orbit
def view(n, k=400):
    """share of a surface's view filled by the Earth; n = cos(angle between surface normal and straight down)"""
    s = 6371e3 / (6371e3 + I["alt"]); th = np.linspace(0, np.arcsin(s), k); ph = np.linspace(0, 2 * pi, 121)[:-1]; T, P = np.meshgrid(th, ph)
    c = np.cos(T) * n + np.sin(T) * np.cos(P) * sqrt(max(0, 1 - n * n)); return float((np.clip(c, 0, None) * np.sin(T)).sum() * (th[1] - th[0]) * (ph[1] - ph[0]) / pi)
VF = np.array([view(x, 120) for x in np.linspace(-1, 1, 41)])
def heat(alpha, eps, attitude):
    """orbit-average (sunlight absorbed, Earth heat absorbed) by the tank barrel, W"""
    b = np.radians(I["beta"]); sun = np.array([np.cos(b), 0, np.sin(b)]); S, AL, IR = 1361., .3, 237.; area = 2 * pi * R * I["tank_len"]; q = np.zeros(2); N = 72
    for w in np.linspace(0, 2 * pi, N, endpoint=False):
        r = np.array([np.cos(w), np.sin(w), 0]); s = 6371e3 / (6371e3 + I["alt"]); lit = not (r @ sun < 0 and np.linalg.norm(r - (r @ sun) * sun) < s)
        ax = np.array([-np.sin(w), np.cos(w), 0]) if attitude == "side" else sun            # long axis along the orbit, or pointed at the sun
        u = np.cross(ax, r); u = u / np.linalg.norm(u) if np.linalg.norm(u) > 1e-6 else np.array([0, 0, 1.]); v = np.cross(ax, u)
        for p in np.linspace(0, 2 * pi, 36, endpoint=False):
            n = np.cos(p) * u + np.sin(p) * v; vf = np.interp(-(n @ r), np.linspace(-1, 1, 41), VF)
            q += np.array([alpha * (S * max(0, n @ sun) * lit + S * AL * max(0, r @ sun) * vf), eps * IR * vf]) * area / 36 / N
    return q, area
CASES = {"bare steel, side to the sun": (.35, .2, "side", False), "bare steel, nose to the sun": (.35, .2, "sun", False), "bare steel that soaks up Earth heat, nose to the sun": (.3, .8, "sun", False), "white paint, nose to the sun": (.2, .85, "sun", False),
         "insulation blanket, nose to the sun": (.14, .6, "sun", True)}           # T/P surface values; blanket's outer layer from Shaikh 2023; steel 0.3/0.8 is Handmer 2025, 0.35/0.2 is clean metal
def boiloff():
    r = {}; vl = {k: share[k] / F[k]["rho"] for k in F}; tot = sum(vl.values())
    for n, (al, ep, att, mli) in CASES.items():
        q, area = heat(al, ep, att); Q = q.sum()
        if mli: Th4 = Q / area / (ep * SB); Q = I["eps_mli"] * I["mli_leaks"] * (SB * Th4 - SB * 95 ** 4) * area
        else: Q -= ep * SB * 95 ** 4 * area
        m = {k: Q * vl[k] / tot / F[k]["hfg"] for k in F}
        r[n] = dict(kW=Q / 1e3, t_day=sum(m.values()) * 86.4, thrust_N=sum(m[k] * vented_isp(F[k], 150) * g0 for k in F))
    return r
# ---------------------------------------------------------------- 4 how many tankers
def campaign(net, boil, days, target, cap=1e9):
    lvl, n = 0., 0
    while lvl < target:
        n += 1; lvl = max(0, lvl - (boil * days if n > 1 else 0)) + net
        if n > 150: return None
    return n
if __name__ == "__main__":
    P = lambda *a: print(*a); P("== fluids at storage pressure =="); [P(k, {a: float(f"{b:.4g}") for a, b in f.items()}) for k, f in F.items()]; out["fluids"] = F
    P("\n== 1 settling =="); out["bond10_g"] = {k: bond_accel(f) / g0 for k, f in F.items()}; P("push needed to beat surface tension (Bond number 10), g:", out["bond10_g"])
    out["settle"] = []
    for a in (1e-5, 2e-5, 1e-4, 1e-3, 1e-2):
        T = period(a); r = dict(g=a, wave_min=T / 60, settle_min=settle_time(a) / 60, cold_kg_h=burn(1000, a, I["isp_cold"]) * 3600, hot_kg_h=burn(1000, a, I["isp_hot"]) * 3600, bump_m=.05 * T / 2 / pi); out["settle"].append(r); P({k: float(f"{v:.3g}") for k, v in r.items()})
    chk = burn(100, 1e-4, 420) * 3600; out["check_kutter_kg_h"] = chk; P(f"check: 100 t at 1e-4 g with 420 s thrusters = {chk:.0f} kg/h; Kutter 2006 says 100 lb/h = 45 kg/h"); P("vented gas efficiency at 150 K, s:", {k: round(vented_isp(f, 150)) for k, f in F.items()})
    P("\n== 2 transfer =="); out["line"] = {k: dict(zip(("m3_s", "m_s"), line_flow(f))) for k, f in F.items()}; fl = sum(out["line"][k]["m3_s"] * F[k]["rho"] for k in F); out["flow_kg_s"] = fl; P("line flow", out["line"], f"total {fl:.0f} kg/s")
    P("pushing gas, t:", push_gas(I["load"])); out["gas_t"] = push_gas(I["load"]); out["gas_big_t"] = push_gas(I["cap"])
    out["pump_kW"] = sum(out["line"][k]["m3_s"] * I["dp"] / .6 / 1e3 for k in F); P(f"pump power for the same flow: {out['pump_kW']:.0f} kW")
    v = out["line"]["LOX"]; out["fountain"] = dict(diffuser_m2=v["m3_s"] / sqrt(2 * 1e-4 * g0 * 1)); P("inlet area that keeps the fountain under 1 m at 1e-4 g, m2:", out["fountain"])
    mean = I["dry"] + I["land"] + I["load"] + I["depot_dry"] + I["cap"] / 2; big = I["dry"] + 100 + I["depot_dry"] + I["cap"]; out["transfers"] = []
    for name, load, m, d in (("tanker to depot, 100 t", I["load"], mean, None), ("depot to ship, 1,600 t, 0.25 m lines", I["cap"], big, .25)):
        for th, isp in (("cold gas", I["isp_cold"]), ("hot gas", I["isp_hot"])):
            for vn, vane in (("plain outlet", 1.), ("outlet vanes", .5)):
                n, a1, a2, best = best_push(load, m, isp, vane, d)
                for plan, g1, g2 in (("least loss", a1, a2), ("chosen", 1e-4, 1e-4), ("milli-g", 1e-3, 1e-3)):
                    x = best if plan == "least loss" else transfer(load, m, g1, g2, isp, vane, dt=5. if load < 300 else 30., d=d); x = dict(case=name, thrusters=th, outlet=vn, plan=plan, push_g=g1, end_g=g2, lost_pct=100 * (1 - x["net_t"] / load), **x); out["transfers"].append(x); P({k: (float(f"{y:.3g}") if not isinstance(y, str) else y) for k, y in x.items()})
    out["sweep"] = []; P("same push throughout, 100 t, outlet vanes:")
    for th, isp in (("cold gas", I["isp_cold"]), ("hot gas", I["isp_hot"])):
        for a in (2e-5, 5e-5, 1e-4, 2e-4, 5e-4, 1e-3): x = transfer(I["load"], mean, a, a, isp, .5, dt=5.); out["sweep"].append(dict(thrusters=th, g=a, **x)); P(th, {k: float(f"{y:.3g}") for k, y in x.items()}, a)
    P("\n== 3 boil-off =="); B = out["boiloff"] = boiloff(); [P(k, {a: float(f"{b:.3g}") for a, b in r.items()}) for k, r in B.items()]
    for k in B: B[k]["pct_day"] = 100 * B[k]["t_day"] / I["cap"]
    steel = (2 * pi * R * I["tank_len"] + 4 * pi * R * R) * .00397 * 7900; out["chill_t"] = steel * 380 * (250 - 91) / F["LOX"]["hfg"] / 1e3; P(f"cooling a warm (250 K) empty tank boils up to {out['chill_t']:.1f} t of oxygen; tank steel {steel/1e3:.0f} t")
    P("\n== 4 tanker flights =="); gas = sum(push_gas(I["load"]).values()); pick = next(r for r in out["transfers"] if r["case"].startswith("tanker") and r["thrusters"] == "hot gas" and r["outlet"] == "outlet vanes" and r["plan"] == "chosen"); loss = pick["settle_t"] + pick["left_t"] + gas; out["loss_per_tanker_t"] = loss
    bigr = next(r for r in out["transfers"] if r["case"].endswith("0.25 m lines") and r["thrusters"] == "hot gas" and r["outlet"] == "outlet vanes" and r["plan"] == "chosen"); extra = bigr["settle_t"] + bigr["left_t"] + sum(out["gas_big_t"].values()); out["final_transfer_loss_t"] = extra; P(f"lost per tanker {loss:.2f} t; lost in the final depot-to-ship transfer {extra:.1f} t"); out["tankers"] = []
    for tgt in (1600, 1200, 800):
        for load in (41, 100, 150, 200):
            for days in (1, 6):
                row = dict(target=tgt, load=load, days=days, **{k: campaign(load - loss, B[k]["t_day"], days, tgt + extra * tgt / 1600) for k in B}); out["tankers"].append(row); P(row)
    P("\n== 5 what fuel buys (ship 100 t empty + cargo, 370 s average) =="); out["missions"] = []
    for n, dv, pay in (("moon transfer, 3.15 km/s", 3150, 100), ("Mars transfer, 3.8 km/s + 0.7 landing", 4500, 100), ("moon landing and back to lunar orbit, 9.1 km/s", 9100, 20)):
        m0 = I["dry"] + pay; need = m0 * (exp(dv / 370 / g0) - 1); out["missions"].append(dict(mission=n, cargo=pay, fuel_t=need)); P(n, f"cargo {pay} t: {need:.0f} t of propellant")
    P("\n== 6 side-by-side pair =="); out["push_share"] = []
    for fill in (0, 800, 1500):
        for tl in (100, 0): a, b = I["dry"] + I["land"] + tl, I["depot_dry"] + fill + 100 - tl; out["push_share"].append(dict(depot=b, tanker=a, tanker_share=a / (a + b), com_from_tanker_m=10 * b / (a + b))); P({k: round(x, 2) for k, x in out["push_share"][-1].items()})
    w = sqrt(1e-4 * g0 / 15); L = 52.1; Ispin = mean * 1e3 * (L * L / 12 + 25); out["tumble"] = dict(rpm=w * 60 / 2 / pi, start_stop_t=2 * Ispin * w / (22 * I["isp_cold"] * g0) / 1e3); P("end-over-end turning, 1e-4 g at 15 m:", out["tumble"])
    out["screen_kPa"] = {k: 4 * f["sig"] / 14e-6 / 1e3 for k, f in F.items()}; P("zero-g screen can hold back, kPa:", out["screen_kPa"])
    P("\n== 7 vented boil-off as the settling push, g on the average pair ==", {k: float(f"{r['thrust_N'] / mean / 1e3 / g0:.2g}") for k, r in B.items()})
    P("push needed at 1e-4 g, N: average pair", round(mean * 1e3 * 1e-4 * g0), " full depot and ship", round(big * 1e3 * 1e-4 * g0))
    # self-checks
    assert abs(vol(level(20.)) - 20) < 1e-6 and abs(view(1) - (6371 / 6671) ** 2) < .01 and view(-1) < 1e-6
    x = transfer(100, mean, 1e-4, 1e-4, 300); assert abs(x["moved_t"] + x["left_t"] - 100) < 1e-9; assert abs(dip(dip_flow(1., 1e-4), 1e-4) - 1) < 1e-9
    json.dump(out, open(sys.path[0] + "/results.json", "w"), indent=1, default=float)
