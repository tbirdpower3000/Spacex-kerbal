"""Writes KSP .mu files from a tree of nodes (moving pieces, engine points, hatches). Same format notes as starship-mod/src/muwrite.py, version 5.
Everything here is already in the part's own frame: x along the span, y toward the nose, z toward the belly, left-handed as in Unity."""
import struct, numpy as np
def quat(M):
    """rotation matrix (columns = where local x, y, z point) -> x, y, z, w"""
    M = np.asarray(M, float); assert abs(np.linalg.det(M) - 1) < 1e-6; w = np.sqrt(max(0, 1 + M[0, 0] + M[1, 1] + M[2, 2])) / 2
    if w > .1: q = [(M[2, 1] - M[1, 2]) / 4 / w, (M[0, 2] - M[2, 0]) / 4 / w, (M[1, 0] - M[0, 1]) / 4 / w, w]
    else:
        i = int(np.argmax(np.diag(M))); j, k = (i + 1) % 3, (i + 2) % 3; r = np.sqrt(max(0, 1 + M[i, i] - M[j, j] - M[k, k])); q = [0, 0, 0, 0]; q[i] = r / 2; q[j] = (M[j, i] + M[i, j]) / 2 / r; q[k] = (M[k, i] + M[i, k]) / 2 / r; q[3] = (M[k, j] - M[j, k]) / 2 / r
    q = np.array(q); q /= np.linalg.norm(q); return q
def node(name, pos=(0, 0, 0), M=None, mesh=None, col=None, kids=(), tag="Untagged", layer=0, box=None): return dict(name=name, pos=pos, M=np.eye(3) if M is None else M, mesh=mesh, col=col, kids=list(kids), tag=tag, layer=layer, box=box)
def write(path, root, tex, shine=.5, spec=.6):
    """mesh = (P, N, UV, T), col = (P, T) convex; triangles are clockwise seen from outside, as Unity wants."""
    b = bytearray(); I = lambda *x: b.extend(struct.pack("<%di" % len(x), *x)); F = lambda *x: b.extend(struct.pack("<%df" % len(x), *map(float, x))); B = lambda *x: b.extend(bytes(x))
    def st(s): s = s.encode(); assert len(s) < 128; B(len(s)); b.extend(s)
    def mesh(P, T, N=None, U=None):
        assert len(P) < 65000; I(13, len(P), 1, 14); b.extend(np.asarray(P, "<f4").tobytes())
        if U is not None: I(15); b.extend(np.asarray(U, "<f4").tobytes()); I(17); b.extend(np.asarray(N, "<f4").tobytes())
        T = np.asarray(T, "<i4"); I(19, T.size); b.extend(T.tobytes()); I(22)
    def put(n):
        st(n["name"]); F(*n["pos"]); F(*quat(n["M"])); F(1, 1, 1); I(24); st(n["tag"]); I(n["layer"])
        if n["mesh"]: P, N, U, T = n["mesh"]; I(7); mesh(P, T, N, U); I(8); B(1, 1); I(1, 0)
        if n["col"]: I(25); B(0, 1); mesh(*n["col"])
        if n["box"]: I(28); B(1); F(*n["box"]); F(0, 0, 0)
        for k in n["kids"]: I(0); put(k); I(1)
    I(76543, 5); st(root["name"]); put(root)
    I(10, 1); st(root["name"]); st("KSP/Specular"); I(3); st("_MainTex"); I(4, 0); F(1, 1, 0, 0); st("_SpecColor"); I(0); F(spec, spec, spec, 1); st("_Shininess"); I(3); F(shine); I(12, 1); st(tex); I(0)
    open(path, "wb").write(b); return len(b)
