// The ship's tiled side in KSP, for coming home by dips into the air: whether this ship has one, where it faces, how hot the ship is,
// and the planet's air. The fuel pump is the autopilot's own (starship-mod/src/autopilot/Tanks.cs), used unchanged.
using System;
using System.Collections.Generic;
using StarshipAutopilot;
using UnityEngine;
using V3 = StarshipRefuel.V3;

namespace StarshipAutopilot
{
    /// What Tanks.cs needs from the autopilot's own files.
    static class U
    {
        public static void Log(string s)
        {
            Debug.Log("[StarshipTrip] " + s);
        }
    }
}

namespace StarshipTrip
{
    class Shield
    {
        const double Longer = 1.34; // Starship V4 is 70 m, V3 52 m: more side to the air. The same as in the autopilot's ShipPilot.cs
        const int Flaps = 3; // one on each side in front and two behind make 4. With one gone it can still be steered
        const double Worth = .07, Needed = .17; // rad from the wanted direction: thrusters off again, thrusters on

        readonly Vessel v;
        readonly Transform hull;
        readonly Tanks tanks;
        readonly double size;

        Shield(Vessel v, Part hull)
        {
            this.v = v;
            this.hull = hull.partTransform;
            size = hull.partInfo.name.StartsWith("StarshipV4.", StringComparison.Ordinal) ? Longer : 1;
            tanks = new Tanks(v, this.hull);
        }

        /// Null for a ship without tiles and flaps, such as the Moon lander.
        public static Shield Of(Vessel v)
        {
            Part hull = null;
            int flaps = 0;
            foreach (Part p in v.parts)
            {
                string name = p.partInfo.name;
                flaps += name.Contains(".shipFlap") ? 1 : 0;
                if (name.EndsWith(".shipEngine", StringComparison.Ordinal))
                    hull = p;
            }
            return hull != null && flaps >= Flaps ? new Shield(v, hull) : null;
        }

        public Vector3d Belly
        {
            get { return hull.right; }
        }

        public Vector3d Nose
        {
            get { return hull.up; }
        }

        public bool At(CelestialBody b)
        {
            return v.mainBody == b;
        }

        /// Whether the flaps can hold this ship flat with its fuel pumped down.
        public bool Balanced
        {
            get { return tanks.Effort() <= Balance.Most; }
        }

        /// True while there is still fuel to move.
        public bool Pump(double seconds)
        {
            double was = Spread();
            tanks.Pump(seconds);
            return Math.Abs(Spread() - was) > 1e-6;
        }

        /// Changes when fuel goes from one tank to another.
        double Spread()
        {
            double sum = 0;
            for (int i = 0; i < v.parts.Count; i++)
                foreach (PartResource r in v.parts[i].Resources)
                    sum += (i + 1) * r.amount;
            return sum;
        }

        /// The hottest part, as a share of what it can take, and its skin in K.
        public double Hot(out double skin)
        {
            double most = 0;
            skin = 0;
            foreach (Part p in v.parts)
            {
                double share = Math.Max(p.skinTemperature / Math.Max(1, p.skinMaxTemp), p.temperature / Math.Max(1, p.maxTemp));
                if (share <= most)
                    continue;
                most = share;
                skin = p.skinTemperature;
            }
            return most;
        }

        /// The thrusters help only when flaps and wheels don't manage: they cost fuel.
        public void Thrusters(double off)
        {
            bool lit = v.ActionGroups[KSPActionGroup.RCS], want = lit ? off > Worth : off > Needed;
            if (want != lit)
                v.ActionGroups.SetGroup(KSPActionGroup.RCS, want);
        }

        // ---- the planet's air, worked out once
        const int Rows = 2000;
        static readonly Dictionary<string, Air[]> known = new Dictionary<string, Air[]>();

        static Air[] Table(CelestialBody b)
        {
            Air[] t;
            if (known.TryGetValue(b.name, out t))
                return t;
            t = new Air[Rows + 2];
            for (int i = 0; i < t.Length; i++)
            {
                double h = b.atmosphereDepth * i / Rows, p = b.GetPressure(h), d = b.GetDensity(p, b.GetTemperature(h));
                t[i] = new Air { p = p, rho = d, sound = Math.Max(150, d > 0 ? b.GetSpeedOfSound(p, d) : 300) };
            }
            return known[b.name] = t;
        }

        /// What braking in this planet's air takes, or null where there is none. Axes: the trip's.
        public Belly On(CelestialBody b, Axes a)
        {
            if (!b.atmosphere || b.atmosphereDepth < 2e4)
                return null;
            Air[] t = Table(b);
            double top = b.atmosphereDepth;
            V3 spin = a.In(b.angularVelocity);
            return new Belly(new StarshipAutopilot.World
            {
                mu = b.gravParameter,
                radius = b.Radius,
                top = top,
                spin = new StarshipAutopilot.V3(spin.x, spin.y, spin.z),
                air = h =>
                {
                    double x = Math.Max(0, Math.Min(Rows, h / top * Rows));
                    int i = (int)x;
                    double k = x - i;
                    Air p = t[i], q = t[i + 1];
                    return new Air { p = p.p + (q.p - p.p) * k, rho = p.rho + (q.rho - p.rho) * k, sound = p.sound + (q.sound - p.sound) * k };
                },
            }, size);
        }
    }
}
