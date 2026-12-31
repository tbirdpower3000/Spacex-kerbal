"""Builds everything: python build.py  ->  out/meshes, out/textures, out/GameData (KSP .mu models), out/parts.csv, out/report.json"""
import sys, os, json, csv, struct, zlib, hashlib, numpy as np
sys.path.insert(0, os.path.dirname(__file__)); import spec, parts, textures, muwrite
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "out")
def png(p, a):
    h, w, c = a.shape; raw = b"".join(b"\0" + a[i].tobytes() for i in range(h)); k = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    open(p, "wb").write(b"\x89PNG\r\n\x1a\n" + k(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {3: 2, 4: 6}[c], 0, 0, 0)) + k(b"IDAT", zlib.compress(raw, 6)) + k(b"IEND", b""))
def main():
    gd = os.path.join(OUT, "GameData", "StarshipV3", "Parts")
    for d in ("meshes", "textures"): os.makedirs(os.path.join(OUT, d), exist_ok=True)
    rows, rep, tri = [], {}, {}
    for pid, name, veh, num, basis in spec.PARTS:
        m = getattr(parts, pid)(); A = m.arrays(); P, N, U, I = A; np.savez(os.path.join(OUT, "meshes", pid + ".npz"), P=P, N=N, U=U, I=I)
        if pid in parts.VAR: Q = parts.VAR[pid]().arrays(); np.savez(os.path.join(OUT, "meshes", pid + "_open.npz"), P=Q[0], N=Q[1], U=Q[2], I=Q[3])
        c, n = textures.make(pid); os.makedirs(os.path.join(gd, pid), exist_ok=True); tf = [pid + "_c"] + ([pid + "_NRM"] if n is not None else [])
        for t, a in zip(tf, (c, n)): png(os.path.join(OUT, "textures", t + ".png"), a); png(os.path.join(gd, pid, t + ".png"), a)
        muwrite.build(os.path.join(gd, pid, pid + ".mu"), pid, A, spec.SCALE, np.array(parts.ORIGIN[pid], float), tf)
        size = P.max(0) - P.min(0); tri[pid] = len(I); rows.append([pid, name, veh, num, basis, *np.round(size, 2), *np.round(size * spec.SCALE, 2), len(I), len(P)]); print(pid, np.round(size, 2), len(I), len(P))
    with open(os.path.join(OUT, "parts.csv"), "w", newline="") as f:
        w = csv.writer(f); w.writerow("id,name,vehicle,used on full stack,basis,real x m,real y m,real z m,game x m,game y m,game z m,triangles,vertices".split(",")); w.writerows(rows)
    # proportion check on the assembled stack
    lo, hi, S = np.full(3, 9e9), np.full(3, -9e9), {}; tot = 0
    for pid, rot, t in parts.assembly():
        P = np.load(os.path.join(OUT, "meshes", pid + ".npz"))["P"]; c, s = np.cos(np.radians(rot)), np.sin(np.radians(rot)); P = P @ np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]]) + t
        lo, hi = np.minimum(lo, P.min(0)), np.maximum(hi, P.max(0)); tot += tri[pid]
        if pid == "ship_flap_aft": S.setdefault("y", []).extend([P[:, 1].min(), P[:, 1].max()])
    hull = np.load(os.path.join(OUT, "meshes", "ship_tank.npz"))["P"]
    chk = [("stack height above outer nozzle exits", hi[2], spec.STACK_H), ("ship height", hi[2] - spec.BOOSTER_H, spec.SHIP_H), ("hull diameter", 2 * hull[:, 1].max(), spec.DIAMETER), ("aft flap span", max(S["y"]) - min(S["y"]), spec.AFT_SPAN)]
    rep = dict(scale=spec.SCALE, game_diameter=spec.GAME_DIAMETER, stack_triangles=tot, checks=[dict(what=a, model=round(float(b), 3), published=c, error_pct=round(100 * (b / c - 1), 2)) for a, b, c in chk])
    json.dump(rep, open(os.path.join(OUT, "report.json"), "w"), indent=1); print(json.dumps(rep, indent=1))
    assert all(abs(c["error_pct"]) < 2 for c in rep["checks"]), "a size is more than 2% off"
if __name__ == "__main__": main()
