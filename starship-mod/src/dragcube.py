"""Works out KSP drag cubes from a mesh: for each side the area, the drag number (how squarely it faces the wind) and the depth.
KSP keeps old cubes for a part after its shape changes, so changed and folding parts carry these in their config."""
import numpy as np
def spin(P, piv, ax, deg):
    a = np.radians(deg); k = np.asarray(ax, float) / np.linalg.norm(ax); Q = P - piv; return Q * np.cos(a) + np.cross(k, Q) * np.sin(a) + np.outer(Q @ k, k) * (1 - np.cos(a)) + piv
def cube(name, tris, origin, scale=1, cell=.05):
    """tris: (n,3,3) corners in our frame (z up). Rays through a grid find the front surface on each side."""
    T = (np.asarray(tris, float)[:, :, [0, 2, 1]] - np.asarray(origin, float)[[0, 2, 1]]) * scale; lo, hi = T.min((0, 1)), T.max((0, 1)); n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); L = np.linalg.norm(n, axis=1); T, n = T[L > 1e-9], (n / np.maximum(L, 1e-12)[:, None])[L > 1e-9]; out = []
    for ax in range(3):
        u, v = [i for i in range(3) if i != ax]; nu, nv = [int(np.ceil((hi[i] - lo[i]) / cell)) + 1 for i in (u, v)]; hit = {1: np.full((nu, nv), -np.inf), -1: np.full((nu, nv), -np.inf)}; dr = {1: np.zeros((nu, nv)), -1: np.zeros((nu, nv))}
        for t, m in zip(T, n):
            A = t[:, [u, v]]; d = (A[1, 0] - A[0, 0]) * (A[2, 1] - A[0, 1]) - (A[2, 0] - A[0, 0]) * (A[1, 1] - A[0, 1])
            if abs(d) < 1e-12: continue
            a, b = np.maximum(((A.min(0) - lo[[u, v]]) / cell).astype(int), 0), ((A.max(0) - lo[[u, v]]) / cell).astype(int) + 1; X, Y = np.meshgrid(np.arange(a[0], b[0] + 1), np.arange(a[1], b[1] + 1), indexing="ij"); k = (X < nu) & (Y < nv); X, Y = X[k], Y[k]
            x, y = lo[u] + (X + .5) * cell - A[0, 0], lo[v] + (Y + .5) * cell - A[0, 1]; e, f = A[1] - A[0], A[2] - A[0]; s, w = (x * f[1] - y * f[0]) / d, (y * e[0] - x * e[1]) / d; k = (s >= 0) & (w >= 0) & (s + w <= 1); X, Y, s, w = X[k], Y[k], s[k], w[k]; h = t[0, ax] + s * (t[1, ax] - t[0, ax]) + w * (t[2, ax] - t[0, ax])
            for sg in (1, -1):
                better = sg * h > hit[sg][X, Y]; hit[sg][X[better], Y[better]] = sg * h[better]; dr[sg][X[better], Y[better]] = abs(m[ax])
        for sg in (1, -1):
            k = np.isfinite(hit[sg]); top = hi[ax] if sg > 0 else -lo[ax]; out += [k.sum() * cell ** 2, dr[sg][k].mean(), max(.05, (top - hit[sg][k]).max())]
    f = lambda q: ",".join(f"{x:.4g}" for x in q); return f"{name}, " + ", ".join(f(out[i:i + 3]) for i in range(0, 18, 3)) + f", {f((lo + hi) / 2)}, {f(hi - lo)}", out
if __name__ == "__main__":
    import parts
    for p in ("ship_flap_aft", "ship_flap_fl", "raptor_vac", "ship_tank"): P, _, _, I = getattr(parts, p)().arrays(); print(p, cube("Default", P[I], parts.ORIGIN[p])[0])
