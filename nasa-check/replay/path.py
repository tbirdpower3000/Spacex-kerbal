"""The docking replay's path, from a flight our simulator wrote down (ours.cs, EVERY=25).   python3 path.py ours1.csv flight.json [jeod.json]
Everything is measured from the other ship's middle. t; c: place; v: speed; a, b: how the two ships point (quaternions); up: away from the planet; j: the flown ship's 20 thruster nozzles."""
import csv, json, sys, numpy as np
def quat(X, Y, Z):
    m = np.column_stack([X, Y, Z]); w = np.sqrt(max(0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    x, y, z = (np.copysign(np.sqrt(max(0, 1 + s[0] * m[0, 0] + s[1] * m[1, 1] + s[2] * m[2, 2])) / 2, d) for s, d in (((1, -1, -1), m[2, 1] - m[1, 2]), ((-1, 1, -1), m[0, 2] - m[2, 0]), ((-1, -1, 1), m[1, 0] - m[0, 1])))
    q = np.array([x, y, z, w]); return q / np.linalg.norm(q)
PORT = np.array([-5, -21, 0]); out = []; last = [None, None]
for l in csv.reader(open(sys.argv[1])):
    v = np.array([float(x) for x in l]); A = v[1:19].reshape(6, 3); B = v[19:37].reshape(6, 3); q = []
    for k, S in enumerate((A, B)):
        s = quat(*S[2:5])
        if last[k] is not None and s @ last[k] < 0: s = -s
        last[k] = s; q.append([round(float(x), 5) for x in s])
    pa, pb = (S[2:5].T @ PORT for S in (A, B)); rel = A[0] + pa - B[0] - pb; face = -B[2]
    wa, wb = (S[2:5].T @ S[5] for S in (A, B)); dv = A[1] + np.cross(wa, pa) - B[1] - np.cross(wb, pb)
    out.append(dict(t=round(v[0], 2), c=(A[0] - B[0]).round(3).tolist(), a=q[0], b=q[1], up=(B[0] / np.linalg.norm(B[0])).round(4).tolist(), gap=round(float(np.linalg.norm(rel)), 3), dv=round(float(np.linalg.norm(dv)), 3), j=[round(float(x), 2) for x in v[37:57]]))
json.dump(out, open(sys.argv[2], "w"), separators=(",", ":")); print(len(out), out[0], out[-1])
