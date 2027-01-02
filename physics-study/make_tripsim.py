"""Makes TripSim.cs fly in NBody.cs's gravity instead of KSP's. The autopilot's own files stay as they are.
python3 make_tripsim.py <TripSim.cs> <output.cs> [trial]   trial: with the guidance prototype.py makes
In the environment when it runs: TABLE=<table from worlds.py>, PHYSICS=ksp or nbody, FRESH=1 to tell the guidance at every step where the moon is."""
import sys

s = open(sys.argv[1]).read()


def swap(old, new):
    global s
    assert s.count(old) == 1, (s.count(old), old)
    s = s.replace(old, new)


swap("double mu = s.atMoon ? p.world.moon.mu : p.world.mu;\n                a = a + Air(o, dt);",
     "a = a + Air(o, dt);\n                if (Real != null)\n                {\n"
     "                    s = Real.ToNearest(Real.Step(Real.ToPlanet(s), a, dt), p.world.moon.edge);\n                    return;\n                }\n"
     "                double mu = s.atMoon ? p.world.moon.mu : p.world.mu;")
swap("                State at;\n                bool change = s.atMoon ? Path.Leave(p.world, s, out at)",
     "                State at;\n                if (Real != null)\n                {\n                    s = Real.Coast(s, until, p.world.moon.edge);\n"
     "                    fast = 0;\n                    return;\n                }\n                bool change = s.atMoon ? Path.Leave(p.world, s, out at)")
swap("            Leg l = new Leg();\n", "            Leg l = new Leg();\n            if (Real != null || !home)\n                Tell(p.world, ship.s.t);\n")
swap("                Order o = g.Step(ship.Read(), Dt);",
     "                if (Fresh && Real != null)\n                    Tell(p.world, ship.s.t);\n                Order o = g.Step(ship.Read(), Dt);")
swap("        static bool Loud;", """        static readonly NBody Table = Environment.GetEnvironmentVariable("TABLE") == null ? null
            : new NBody(Environment.GetEnvironmentVariable("TABLE"), Environment.GetEnvironmentVariable("TABLE").Contains("moon"));
        static readonly NBody Real = Environment.GetEnvironmentVariable("PHYSICS") == "nbody" ? Table : null;
        static readonly bool Fresh = Environment.GetEnvironmentVariable("FRESH") == "1";

        /// The moon as the game shows it at this moment: its real place and speed, taken for an orbit round the planet alone.
        static void Tell(World w, double t)
        {
            w.moon.t0 = t;
            Table.Moon(t, out w.moon.r0, out w.moon.v0);
            #TRIAL#
        }

        static bool Loud;""")
# one line for every leg, for stats.py
swap("            l.days = (ship.s.t - began) / 86400;\n", """            l.days = (ship.s.t - began) / 86400;
            string file = Environment.GetEnvironmentVariable("CSV");
            if (file != null)
                System.IO.File.AppendAllText(file, string.Join(",", p.name, home ? "home" : "out", Good(p, l, home) ? 1 : 0, l.low, l.high, l.planned,
                    l.spent, l.fixes, l.days, l.fuel, l.why) + "\\n");
""")
s = s.replace("            #TRIAL#\n", "            w.moon.real = Real;\n" if "trial" in sys.argv else "")
open(sys.argv[2], "w").write(s)
