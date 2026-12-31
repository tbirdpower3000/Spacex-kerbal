"""KSP 1.12 stock drag, re-implemented from its drag-cube formula with the numbers in KSP's own Physics.cfg.
Not checked against the running game yet. Areas m2, q in kPa, forces in kN."""
import re
def curves(path):
    out, name = {}, None
    for l in open(path):
        w = l.split()
        if not w: continue
        if w[0].startswith("DRAG_"): name = w[0]; out[name] = []
        elif name and w[0] == "key": out[name].append([float(x) for x in w[2:6]])
        elif name and w[0] == "}": name = None
    return out
def ev(c, x):                                   # Unity cubic Hermite curve
    if x <= c[0][0]: return c[0][1]
    if x >= c[-1][0]: return c[-1][1]
    for a, b in zip(c, c[1:]):
        if x <= b[0]:
            d = b[0] - a[0]; t = (x - a[0]) / d; m0, m1 = (a[3] if len(a) > 3 else 0) * d, (b[2] if len(b) > 2 else 0) * d
            return (2*t**3 - 3*t*t + 1)*a[1] + (t**3 - 2*t*t + t)*m0 + (3*t*t - 2*t**3)*b[1] + (t**3 - t*t)*m1
class Drag:
    def __init__(s, physics): s.c = curves(physics)
    def cda(s, faces, mach, rho, v):
        """faces: list of (exposed area, cube drag number, kind) with kind tip | side | tail. Returns Cd x A in m2."""
        k = dict(tip="DRAG_TIP", side="DRAG_SURFACE", tail="DRAG_TAIL"); p = ev(s.c["DRAG_CD_POWER"], mach)
        a = sum(A * ev(s.c[k[t]], mach) * ev(s.c["DRAG_CD"], cd) ** p for A, cd, t in faces)
        return a * ev(s.c["DRAG_MULTIPLIER"], mach) * .8 * ev(s.c["DRAG_PSEUDOREYNOLDS"], rho * v)
# faces from PartDatabase.cfg (the project owner's game, 2026-12-31): x+ x- y+ y- z+ z-  (area, drag number)
CUBE = dict(
 nose=[(87.41,.7572),(87.41,.7569),(64.27,.3201),(64.27,1),(86.94,.7562),(86.94,.7539)],
 payload=[(49.36,.7843),(49.36,.7801),(64.46,.996),(64.46,.996),(49.53,.79),(49.53,.7881)],
 tank=[(230,.78),(230,.78),(64.5,1),(64.5,1),(230,.78),(230,.78)],      # full tank from balance.py: the database entry is the old test tank
 eng=[(65.81,.784),(65.81,.7766),(64.52,.9962),(64.52,.9571),(66.41,.7916),(66.41,.7907)],
 aft=[(52.34,.9776),(52.34,.9783),(2.56,.3332),(2.56,.7504),(12.12,.5473),(12.12,.989)],
 fwd=[(15.62,.8698),(15.62,.8797),(3.538,.4577),(3.538,.4782),(8.028,.5073),(8.028,.5247)],
 btop=[(87.67,.76),(87.67,.7541),(64.73,.9164),(64.73,.9977),(89.16,.7629),(89.16,.7632)],
 btank=[(537.7,.83),(537.7,.7461),(69.26,.9417),(69.26,.9803),(560.2,.7982),(560.2,.7984)],
 beng=[(21.04,.7301),(21.04,.7301),(67.66,.9851),(67.66,.9834),(21.04,.7301),(21.04,.7297)],
 bclu=[(26.57,.2401),(26.57,.2407),(42.77,.5545),(42.77,.385),(27.12,.2346),(27.12,.2322)],
 fin=[(2.046,.2214),(2.046,.1618),(4.308,.9806),(4.308,.5693),(2.114,.1711),(2.114,.227)])
SHIP = [("nose",1),("payload",1),("tank",1),("eng",1),("aft",2),("fwd",2)]
BOOST = [("btop",1),("btank",1),("beng",1),("bclu",1),("fin",3)]
def stack(parts, forward=True):
    """Nose-first (or tail-first) faces of a column of parts. Stacked faces cover each other by area."""
    out = []; col = [p for p, n in parts if p not in ("aft", "fwd", "fin")]
    for i, p in enumerate(col):
        c = CUBE[p]; up = c[2][0] - (CUBE[col[i-1]][3][0] if i else 0); dn = c[3][0] - (CUBE[col[i+1]][2][0] if i < len(col)-1 else 0)
        out += [(max(up, 0), c[2][1], "tip" if forward else "tail"), (max(dn, 0), c[3][1], "tail" if forward else "tip")] + [(c[j][0], c[j][1], "side") for j in (0, 1, 4, 5)]
    for p, n in parts:
        if p in ("aft", "fwd", "fin"):
            c = CUBE[p]; out += [(n*c[2][0], c[2][1], "tip" if forward else "tail"), (n*c[3][0], c[3][1], "tail" if forward else "tip")] + [(n*c[j][0], c[j][1], "side") for j in (0, 1, 4, 5)]
    return out
def belly():
    out = []
    for p, n in SHIP:
        c = CUBE[p]; out += [(n*c[0][0], c[0][1], "tip"), (n*c[1][0], c[1][1], "tail")] + [(n*c[j][0], c[j][1], "side") for j in (2, 3, 4, 5) if p in ("aft", "fwd") or j > 3]
    return out
