"""Does it fit? Distances in metres, from the numbers in cabin.py."""
from cabin import *
bad = 0
def ok(t, v, least):
    global bad; bad += v < least; print("%-58s %5.2f  (at least %.2f) %s" % (t, v, least, "ok" if v >= least else "TOO SMALL"))
def pts(tilt, who=True):
    m = M(); seat(m, G, tilt); who and person(m, G, tilt); return [p for V, *_ in m.d.values() for p in V]
up, back = pts(0), pts(pi / 2); x = lambda P: (min(p[0] for p in P), max(p[0] for p in P)); z = lambda P: (min(p[2] for p in P), max(p[2] for p in P)); wy = max(abs(p[1]) for p in up)
ok("headroom, crew deck", C1 - .03, 2.0); ok("headroom, flight deck, under the wood", C2 - .035 - D2, 2.0); ok("room above someone lying back, crew deck", C1 - z(back)[1], .5); ok("seat stays above the floor when lying back", z(back)[0] + 1e-6, 0)
rows = sorted({a for a, _ in SEATS1}); reach = lambda P: (-x(P)[1], -x(P)[0])           # seats face -x
for n, P in (("upright", up), ("lying back", back)): a = reach(P); ok("gap between rows, " + n, rows[1] - rows[0] - (a[1] - a[0]), .05); ok("front row to the hatch, " + n, rows[0] + a[0] + RI, .8)
ys = sorted({abs(y) for _, y in SEATS1}); ok("middle aisle", 2 * (ys[0] - wy), .9); ok("side aisle, seats to bunks", 3.36 - hypot(ys[1] + wy, .1), .6); ok("seat to seat side by side", ys[1] - ys[0] - 2 * wy, 0)
far = max(hypot(rows[-1] - p[0], y + p[1]) for p in back for y in (ys[0], ys[1])); ok("last row lying back to the washroom", 3.35 - far, .08); ok("last row lying back to the ladder", HOLE[0] + HOLE[2] - .1 - rows[-1] - reach(back)[1], .4); y2 = [y for _, y in SEATS2]; ok("flight deck seats side by side", y2[1] - y2[0] - 2 * wy, .15)
ok("bed length along its middle", radians(BUNKS[0][1] - BUNKS[0][0]) * 3.9, 1.95); ok("height inside a bed", .69 - .09 - .05, .5); ok("ladder opening", 2 * HOLE[2], 1.0)
for a, h in W1 + W2: assert any(abs(h + Z0 - q) < 1e-6 for q in (34.6, 36.9))
ok("crew port above the floor", PORT[1] - .6, .2); ok("flight deck windows, middle above the floor", W2[0][1] - D2, .9)
m = M(); ladder(m); flightdeck(m); V = [p for V, *_ in m.d.values() for p in V]; print("flight deck: furthest point from the axis %.2f (wall %.2f)" % (max(hypot(p[0], p[1]) for p in V), RI)); print("ALL FITS" if not bad else "%d PROBLEMS" % bad)
