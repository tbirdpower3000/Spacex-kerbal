"""Writes KSP .mu model files directly, so Unity is not needed. Our own writer, version 5 of the format."""
import struct, numpy as np
def build(path, name, arrays, scale, origin, tex_files, shader="KSP/Bumped Specular", colliders=(), empties=(), shininess=.4, triggers=(), hinges=()):
    """arrays=(P,N,UV,I) in real metres, z up. colliders: (P,I) convex pieces. empties: (name, xyz[, points_down[, children]]) transforms; points_down turns local +Z to the ground, as KSP engines need; a direction (x,y,z) in its place turns local +Y that way, as KSP thrusters need.
    triggers: (tag, xyz, azimuth in degrees that +Z looks at, box size) invisible zones for hatches and ladders.
    hinges: (name, pivot, axis, arrays, colliders) pieces that turn about their own +Y."""
    b = bytearray(); I = lambda *x: b.extend(struct.pack("<%di" % len(x), *x)); F = lambda *x: b.extend(struct.pack("<%df" % len(x), *x))
    B = lambda *x: b.extend(bytes(x))
    def st(s):
        s = s.encode(); n = len(s)
        while n > 127: B(n & 127 | 128); n >>= 7
        B(n); b.extend(s)
    conv = lambda A: np.asarray(A, float)[:, [0, 2, 1]].astype("<f4")          # z up right-handed -> Unity
    loc = lambda P: conv((np.asarray(P, float) - origin) * scale)
    def head(n, pos=(0, 0, 0), rot=(0, 0, 0, 1), tag="Untagged", layer=0): st(n); F(*pos); F(*rot); F(1, 1, 1); I(24); st(tag); I(layer)
    def mesh(P, T, N=None, U=None):
        I(13, len(P), 1, 14); b.extend(P.tobytes())
        if U is not None: I(15); b.extend(np.asarray(U, "<f4").tobytes())
        if N is not None:
            I(17); b.extend(conv(N).tobytes())
            Pd, Ud = np.asarray(P, float), np.asarray(U, float); T3 = np.asarray(T)[:, [0, 2, 1]]; tan = np.zeros((len(P), 3)); bi = tan.copy()
            e1, e2 = Pd[T3[:, 1]] - Pd[T3[:, 0]], Pd[T3[:, 2]] - Pd[T3[:, 0]]; d1, d2 = Ud[T3[:, 1]] - Ud[T3[:, 0]], Ud[T3[:, 2]] - Ud[T3[:, 0]]
            det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; ok = abs(det) > 1e-12; det = np.where(ok, det, 1)[:, None]
            t = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det * ok[:, None]; q = (e2 * d1[:, :1] - e1 * d2[:, :1]) / det * ok[:, None]
            for c in range(3): np.add.at(tan, T3[:, c], t); np.add.at(bi, T3[:, c], q)
            NN = conv(N).astype(float); tan -= NN * (tan * NN).sum(1)[:, None]; L = np.linalg.norm(tan, axis=1); bad = L < 1e-9
            alt = np.cross(NN, np.where(abs(NN[:, :1]) < .9, [[1., 0, 0]], [[0, 1., 0]])); alt /= np.linalg.norm(alt, axis=1)[:, None]
            tan = np.where(bad[:, None], alt, tan / np.where(bad, 1, L)[:, None]); w = np.where((np.cross(NN, tan) * bi).sum(1) < 0, -1., 1.)
            I(18); b.extend(np.column_stack([tan, w]).astype("<f4").tobytes())
        T = np.asarray(T)[:, [0, 2, 1]].astype("<i4"); I(19, T.size); b.extend(T.tobytes()); I(22)
    I(76543, 5); st(name); head(name)
    P, N, U, T = arrays; assert len(P) < 65535, name
    I(0); head("model"); I(7); mesh(loc(P), T, N, U); I(8); B(1, 1); I(1, 0); I(1)
    for k, (cp, ct) in enumerate(colliders): I(0); head("col%d" % k); I(25); B(0, 1); mesh(loc(cp), ct); I(1)
    def aim(d):
        x, y, z = np.asarray(d, float)[[0, 2, 1]] / np.linalg.norm(d); q = np.array([z, 0, -x, 1 + y]) if y > -.999 else np.array([1., 0, 0, 0]); return tuple(q / np.linalg.norm(q))
    for n, p, *more in empties:
        I(0); head(n, tuple(((np.asarray(p, float) - origin) * scale)[[0, 2, 1]]), aim(more[0]) if more and isinstance(more[0], tuple) else (.5 ** .5, 0, 0, .5 ** .5) if more and more[0] else (0, 0, 0, 1))
        for kid in (more[1] if len(more) > 1 else ()): I(0); head(kid); I(1)
        I(1)
    for n, piv, ax, (hp, hn, hu, ht), cols in hinges:                           # a second, untwisted frame inside keeps the mesh data plain
        x, y, z = np.asarray(ax, float)[[0, 2, 1]] / np.linalg.norm(ax); q = np.array([z, 0, -x, 1 + y]); q /= np.linalg.norm(q)
        rel = lambda A: conv((np.asarray(A, float) - piv) * scale)
        I(0); head(n, tuple(((np.asarray(piv, float) - origin) * scale)[[0, 2, 1]]), tuple(q)); I(0); head(n + "Frame", rot=(-q[0], -q[1], -q[2], q[3])); I(0); head(n + "Panel"); I(7); mesh(rel(hp), ht, hn, hu); I(8); B(1, 1); I(1, 0); I(1)
        for k, (cp, ct) in enumerate(cols): I(0); head(n + "Col%d" % k); I(25); B(0, 1); mesh(rel(cp), ct); I(1)
        I(1); I(1)
    for tag, p, az, size in triggers:                                          # layer 21 is KSP's "Part Triggers"; +Z faces the hull
        h = np.radians(90 - az) / 2; I(0); head(tag.lower(), tuple(((np.asarray(p, float) - origin) * scale)[[0, 2, 1]]), (0, float(np.sin(h)), 0, float(np.cos(h))), tag, 21); I(28); B(1); F(*size); F(0, 0, 0); I(1)
    I(10, 1); st(name); st(shader); I(4 if len(tex_files) > 1 else 3)
    st("_MainTex"); I(4, 0); F(1, 1, 0, 0)
    if len(tex_files) > 1: st("_BumpMap"); I(4, 1); F(1, 1, 0, 0)
    st("_SpecColor"); I(0); F(.5, .5, .5, 1); st("_Shininess"); I(3); F(shininess)
    I(12, len(tex_files))
    for k, t in enumerate(tex_files): st(t); I(1 if k else 0)
    open(path, "wb").write(b); return len(b)
