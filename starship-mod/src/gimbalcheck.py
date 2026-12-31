"""Does each steering engine's thrust hang from the piece that swivels? Reads the built .mu files.   python gimbalcheck.py"""
import struct, sys, os, kspparts as k
def tree(path):
    b = open(path, "rb").read(); p = [8]; out = []
    def u(f): v = struct.unpack_from("<" + f, b, p[0]); p[0] += struct.calcsize("<" + f); return v
    def s():
        n = sh = 0
        while True:
            c = b[p[0]]; p[0] += 1; n |= (c & 127) << sh; sh += 7
            if c < 128: break
        v = b[p[0]:p[0] + n].decode(); p[0] += n; return v
    def mesh():
        i = u("i")[0]; assert i == 13; n, _ = u("ii")
        while True:
            i = u("i")[0]
            if i == 22: return
            if i in (14, 17): p[0] += 12 * n
            elif i == 15: p[0] += 8 * n
            elif i == 18: p[0] += 16 * n
            elif i == 19: c = u("i")[0]; p[0] += 4 * c
            else: raise SystemExit(i)
    def node(par):
        nm = s(); p[0] += 40; out.append((nm, par))
        while p[0] < len(b):
            i = u("i")[0]
            if i == 0: node(nm)
            elif i == 1: return
            elif i == 24: s(); u("i")
            elif i == 7: mesh()
            elif i == 8: p[0] += 2; c = u("i")[0]; p[0] += 4 * c
            elif i == 25: p[0] += 2; mesh()
            elif i == 28: p[0] += 25
            else: return
    s(); node(None); return out
if __name__ == "__main__":
    for q in ("raptor_sl", "boost_cluster"):
        t = tree(os.path.join(k.OUT, "Parts", q, q + ".mu")); th = [a for a in t if a[0].startswith("thrust")]; print(q, len([a for a in t if a[0] == "gimbal"]), "swivels; thrust points on a swivel:", sum(a[1] == "gimbal" for a in th), "of", len(th))
    t = tree(os.path.join(k.OUT, "Parts", "raptor_sl", "raptor_sl.mu")); assert ("thrustTransform", "gimbal") in t, "Starship's engines don't steer"
