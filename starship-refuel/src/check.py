"""Checks made outside the game.  python check.py   (run makeparts.py and make_plugin.sh first; needs Mono for the formula check)"""
import os, subprocess, tempfile, json, sys, numpy as np
from math import log, pi, sqrt, tanh, radians
import makeparts as b; from makeparts import *
HERE = os.path.dirname(os.path.abspath(__file__)); res = {}
CS = r"""using System; using StarshipRefuel; class T { static void Main() {
 var I = System.Globalization.CultureInfo.InvariantCulture;
 foreach (double g in new[]{2e-5,1e-4,1e-3}) Console.WriteLine("S "+g.ToString(I)+" "+Physics.SettleTime(g).ToString(I));
 foreach (double t in new[]{1.0,10,38,100}) Console.WriteLine("F "+t.ToString(I)+" "+Physics.SafeFlow(t*.45,t*.55,1e-4).ToString(I)+" "+Physics.Level(t*.55*1000/1133).ToString(I));
 // whole transfers: load, keep, rate t/s, push
 foreach (double[] c in new[]{new[]{100.0,0,.150,1e-4},new[]{100.0,0,.150,2e-5},new[]{538.0,0,.425,1e-4},new[]{1700.0,100,.425,1e-4}}) {
  double have=c[0]-c[1], s=0, t=0, gas=0, moved=0; while (have>0.05 && t<1e6) { t+=1; if (s<1) { s+=1/Physics.SettleTime(c[3]); continue; } double f=Math.Min(c[2],Math.Max(.002,Physics.SafeFlow((have+c[1])*.45,(have+c[1])*.55,c[3]))), d=Math.Min(f,have/1.0111); have-=d*1.0111; moved+=d; gas+=d*.0111; }
  Console.WriteLine("T "+c[0].ToString(I)+" "+c[3].ToString(I)+" "+(t/60).ToString(I)+" "+moved.ToString(I)+" "+gas.ToString(I)); }
 var rnd=new Random(1); for (int k=0;k<200;k++) { double m1=120+rnd.NextDouble()*500,m2=120+rnd.NextDouble()*500,xc=10*m2/(m1+m2); var x=new double[8]; var y=new double[8];
  for (int i=0;i<8;i++) { x[i]=(i<4?1.83:8.17)-xc; y[i]=(i%2==0?4.11:-4.11); } var f=Physics.Share(x,y,(m1+m2)*1e-4*9.80665); double a=0,p=0,q=0,lo=9; foreach (int i in new[]{0,1,2,3,4,5,6,7}) { a+=f[i]; p+=f[i]*x[i]; q+=f[i]*y[i]; lo=Math.Min(lo,f[i]); }
  if (Math.Abs(a-(m1+m2)*1e-4*9.80665)>1e-6 || lo<0) throw new Exception("share"); if (k<3 || Math.Abs(p)>.02) Console.WriteLine("P "+m1.ToString(I)+" "+m2.ToString(I)+" "+a.ToString(I)+" "+p.ToString(I)+" "+lo.ToString(I)); }
}}"""
def formulas():
    d = tempfile.mkdtemp(); open(d + "/t.cs", "w").write(CS); subprocess.run(["mcs", "-out:" + d + "/t.exe", d + "/t.cs", HERE + "/Physics.cs"], check=True); out = subprocess.run(["mono", d + "/t.exe"], check=True, capture_output=True, text=True).stdout; print(out)
    sys.path.insert(0, HERE + "/../../orbital-refueling"); src = open(HERE + "/../../orbital-refueling/refuel.py").read()
    P = lambda a, h=6: 2 * pi / sqrt(1.841 * a * 9.80665 / 4.5 * tanh(1.841 * h / 4.5)); res["transfers"] = []
    for l in out.splitlines():
        v = [float(x) for x in l.split()[1:]]
        if l[0] == "S": assert abs(v[1] / (3 * P(v[0])) - 1) < 1e-6
        if l[0] == "T": res["transfers"].append(dict(load=v[0], push_g=v[1], minutes=round(v[2], 1), moved=round(v[3], 2), gas=round(v[4], 2)))
        if l[0] == "P": assert abs(v[3]) < .05, "ships would turn"
def engines():
    exe = os.path.join(tempfile.mkdtemp(), "e.exe")
    subprocess.run(["mcs", "-define:CHECK", "-out:" + exe, HERE + "/EnginesSim.cs", HERE + "/Engines.cs"], check=True)
    subprocess.run(["mono", exe], check=True)
def quat(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def crafts():
    boxes = {}
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        T = b.table(w); t = stats.TUNE[w]
        for f in sorted(os.listdir(os.path.join(OUT, folder))):
            C = parse(open(os.path.join(OUT, folder, f)).read()); ps = {get(v, "part"): v for a, v in C if a == "PART"}; assert len(ps) == sum(a == "PART" for a, _ in C); kids = [e[1] for v in ps.values() for e in v if e[0] == "link"]
            assert len(kids) == len(set(kids)) == len(ps) - 1 and set(kids) <= set(ps), f
            back = {v: p for p, v in b.k.NAME.items()}; ids = [get(v, "persistentId") for v in ps.values()]; assert len(set(ids)) == len(ids)
            for u, v in ps.items():                                                 # parents and nodes point at each other, positions agree
                for e in v:
                    if e[0] == "link": c = ps[e[1]]; assert np.abs(vec(get(v, "pos")) + quat(vec(get(v, "rot"))) @ vec(get(c, "attPos0")) - vec(get(c, "pos"))).max() < 1e-3 or name_of(v) in (), (f, u, e[1])
                    if e[0] in ("attN", "srfN"): q = e[1].split(",")[1].split("_"); q = "_".join(q[:2]); assert q.startswith("Null") or q in ps, (f, u, q)
            m = lambda ship: sum(T[back[name_of(v)]]["mass"] + sum(float(get(e[1], "amount")) for e in v if e[0] == "RESOURCE" and get(e[1], "name") in ("LiquidFuel", "Oxidizer")) * .005 for v in ps.values() if (vec(get(v, "pos"))[1] - vec(get(next(iter(ps.values())), "pos"))[1] > -40) == ship)
            s, bo = m(True), m(False); kind = "Depot" if "Depot" in f else "Tanker" if "Tanker" in f else "ship"; burnable = t["ship_prop"] - (0 if kind == "Depot" else t["header"])
            sl, va = t["sl"], t["vac"]; slv = sl["sl"] * sl["isp"][0] / sl["isp"][1]; isps = 3 * (slv + va["vac"]) / (3 * slv / sl["isp"][0] + 3 * va["vac"] / va["isp"][0]); ispb = sl["isp"][1] * .3 + sl["isp"][0] * .7
            back_fuel = dict(kerbin=435, earth=530)[w]; dv1 = 9.80665 * ispb * log((s + bo) / (s + bo - t["boost_prop"] + back_fuel)); need2 = t["need"] - dv1; left = s / np.exp(need2 / 9.80665 / isps) - (s - burnable)
            cargo = 100 if kind != "ship" else 0; land = 0 if kind != "Tanker" else KEEP[w]
            row = dict(craft=f[:-6], parts=len(ps), liftoff_t=round(s + bo), twr=round(33 * sl["sl"] / (s + bo) / 9.80665, 2), main_tank_left_in_orbit_t=round(left, 1), can_hand_over_t=round((cargo + left - land), 1) if kind == "Tanker" else None, in_orbit_t=round(cargo + left, 1) if kind == "Depot" else None); print(row); res.setdefault("crafts", []).append(row); assert left > land and row["twr"] > 1.2
            for u, v in ps.items():
                if "StarshipRefuel.port" in u: boxes[(kind, name_of(v).split(".")[1], w)] = (vec(get(v, "pos")) - vec(get(next(iter(ps.values())), "pos")), quat(vec(get(v, "rot"))))
    # dock on paper: put the two port faces together and see where the ships end up
    for A, B in ((("Tanker", "portProbe", "kerbin"), ("Depot", "portDrogue", "kerbin")), (("Depot", "portProbeBig", "kerbin"), ("ship", "portDrogue", "kerbin")), (("Tanker", "portProbe", "kerbin"), ("ship", "portDrogue", "kerbin"))):
        (pa, ra), (pb, rb) = boxes[A], boxes[B]; oa, ob = [OUT_F if "Drogue" in x[1] else OUT_P for x in (A, B)]; ex = np.array((1, 0, 0)); fa, fb = pa + ra @ ex * oa, pb + rb @ ex * ob; up = np.array((0, 1, 0))
        cosr = (ra @ ex) @ -(rb @ ex); y = np.arccos(np.clip(cosr, -1, 1)); Ry = lambda a: np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]); Q = next(Ry(a) for a in (0, pi) if (Ry(a) @ rb @ ex) @ (ra @ ex) < -.999); off = fa - Q @ fb        # nose of ship B in ship A's frame
        assert abs(np.linalg.norm(off) - AXES) < 1e-3 and abs(off[1]) < 1e-3; print("docked", A[0], "to", B[0], "axes", round(float(np.linalg.norm(off)), 3), "m apart, noses level")
def clearance():
    """closest distance between the docked hulls other than at the ports, from the meshes"""
    from scipy.spatial import cKDTree
    M = lambda p, src: np.load(os.path.join(src, "meshes", p + ".npz")); own = OUT; sm = os.path.join(HERE, "..", "..", "starship-mod", "out")
    def pts(P, I, n=12):
        rng = np.random.default_rng(1); T = P[I]; ar = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) / 2; k_ = rng.choice(len(T), 25000, p=ar / ar.sum()); r = rng.random((25000, 2)); r = np.where(r.sum(1, keepdims=True) > 1, 1 - r, r); return T[k_, 0] + r[:, :1] * (T[k_, 1] - T[k_, 0]) + r[:, 1:] * (T[k_, 2] - T[k_, 0])
    rot = lambda P, a: P @ np.array([[np.cos(radians(a)), np.sin(radians(a)), 0], [-np.sin(radians(a)), np.cos(radians(a)), 0], [0, 0, 1]])
    def ship(kind):
        o = []
        for pid, r, t in parts.assembly():
            if t[2] < BOOSTER_H - 1 or (kind == "depot" and ("flap" in pid or "leg" in pid)): continue
            p = dict(depot={v: q for q, v in b.TWIN.items() if q.startswith("depot")}, tanker=dict(ship_payload="ship_tanker")).get(kind, {}).get(pid, pid)
            A = getattr(sh if p in b.PARTS else parts, p)().arrays(); o.append(rot(pts(A[0], A[3]), r) + np.array(t) - (0, 0, BOOSTER_H))
        return np.concatenate(o)
    S = {k_: ship(k_) for k_ in ("ship", "tanker", "depot")}
    for a, bb, turn in (("depot", "tanker", 0), ("depot", "ship", 180), ("ship", "tanker", 0)):
        A = rot(S[a], turn); B = rot(S[bb], 180) + np.array((-AXES, 0, 0)); d, _ = cKDTree(A).query(B); print("closest gap", a, bb, round(float(d.min()), 2), "m"); res.setdefault("gap_m", {})[f"{a}-{bb}"] = round(float(d.min()), 2); assert d.min() > .3
def files():
    for r, _, fs in os.walk(GD):
        for f in fs:
            if f.endswith(".cfg"): t = open(os.path.join(r, f)).read(); assert t.count("{") == t.count("}"); parse("\n".join(l for l in t.splitlines() if not l.startswith("//")))
            if f.endswith(".mu") and "port" in f:
                raw = open(os.path.join(r, f), "rb").read(); i = raw.index(b"\x0bdockingNode") + 12; v = struct.unpack_from("<7f", raw, i); Q = quat(v[3:]); assert np.allclose(Q @ (0, 0, 1), (1, 0, 0), atol=1e-6) and np.allclose(Q @ (0, 1, 0), (0, 1, 0), atol=1e-6), "port must face out, up to the nose"
                i = raw.index(b"\x0bcontrolNode") + 12; Q = quat(struct.unpack_from("<7f", raw, i)[3:]); assert np.allclose(Q @ (0, 1, 0), (1, 0, 0), atol=1e-6)
if __name__ == "__main__":
    formulas(); engines(); crafts(); files(); clearance(); json.dump(res, open(os.path.join(OUT, "check.json"), "w"), indent=1); print("all checks passed")
