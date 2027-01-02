"""The trial rewrite of the Moon trip autopilot for all worlds pulling at once: trip-5's guidance with its path sums swapped, for test flights only.
python3 prototype.py <folder with Sky.cs, Route.cs, Guide.cs> <output folder>
Steering, burns, checks and the search for a start stay as they are. Nothing in the game uses this."""
import os
import sys

src, out = sys.argv[1:3]


def change(name, pairs):
    s = open(os.path.join(src, name)).read()
    for old, new in pairs:
        assert s.count(old) == 1, (name, s.count(old), old)
        s = s.replace(old, new)
    open(os.path.join(out, name), "w").write(s)


change("Sky.cs", [
    ("        public V3 r0, v0; // m and m/s from the planet, at the time t0\n",
     "        public V3 r0, v0; // m and m/s from the planet, at the time t0\n        public NBody real; // null: KSP's own gravity\n"),
    ("            r = r0;\n            v = v0;\n            Conic.Coast(planet,",
     "            if (real != null)\n            {\n                real.Moon(t, out r, out v);\n                return;\n            }\n"
     "            r = r0;\n            v = v0;\n            Conic.Coast(planet,"),
    ("            State s = this;\n            Conic.Coast(atMoon",
     "            State s = this;\n            if (w.moon.real != null)\n                return w.moon.real.After(s, seconds);\n            Conic.Coast(atMoon"),
    ("            at = s;\n            double t = 0;\n",
     "            at = s;\n            if (w.moon.real != null)\n                return w.moon.real.Cross(s, within, w.moon.edge, out at);\n            double t = 0;\n"),
    ("            at = s;\n            double wait = Conic.ToRise",
     "            at = s;\n            if (w.moon.real != null)\n                return w.moon.real.Cross(s, 40 * 86400, w.moon.edge, out at);\n"
     "            double wait = Conic.ToRise"),
    ("                return null;\n            double left2 = V3.Dot(m.v, m.v) - 2 * w.moon.mu / m.r.Mag;",
     "                return null;\n            m = Lowest(w, m);\n            double left2 = V3.Dot(m.v, m.v) - 2 * w.moon.mu / m.r.Mag;"),
    ("                return null;\n            double low = w.radius + w.park;\n",
     "                return null;\n            p = Lowest(w, p);\n            double low = w.radius + w.park;\n"),
    ("    public static class Path\n    {\n",
     "    public static class Path\n    {\n        /// The ship just before its lowest point round this world. In KSP's gravity any point of the path tells the same, so there it stays.\n"
     "        public static State Lowest(World w, State s)\n        {\n            return w.moon.real != null ? w.moon.real.Lowest(s) : s;\n        }\n\n"),
])
change("Route.cs", [
    ("            double mu = home ? w.mu : w.moon.mu;\n            q.arrive",
     "            p = Path.Lowest(w, p);\n            double mu = home ? w.mu : w.moon.mu;\n            q.arrive"),
])
change("Guide.cs", [
    # in a burn: Lambert's problem only knows one world, so it is asked twice, from the ship and from the path's own place now. What it gets
    # wrong is the same both times and drops out
    ("            return ok ? x - s.v : was;\n",
     "            if (!ok || w.moon.real == null)\n                return ok ? x - s.v : was;\n"
     "            State due = path.After(w, s.t - path.t);\n            V3 z;\n"
     "            ok = Orbits.Lambert(mu, due.r, mark.Off(plane), markAt - s.t, plane, 0, false, out z, out y);\n"
     "            return ok ? was + (x - z).Off(plane) : was;\n"),

    ("            double mu = home ? w.mu : w.moon.mu;\n            arrive = p.t",
     "            p = Path.Lowest(w, p);\n            double mu = home ? w.mu : w.moon.mu;\n            arrive = p.t"),
])
