// Which other ships are close to this one. The docking plugin decides, when it is there and new enough: it is also
// the one that backs away. The gap is measured here only when it isn't.
using System;
using UnityEngine;

namespace StarshipAutopilot
{
    static class Neighbors
    {
        const double Alone = 60; // gap it takes to turn a 50 m ship beside another, m
        const float Often = .3f; // s between looks
        public const double BurnRoom = 50; // gap to keep in the first ten minutes after a burn, m

        static float next,
            nextRoom;
        static double room;
        static string who;
        static Vessel me;

        /// The ship that is too close, in words. Null: clear.
        public static string Near(Vessel v)
        {
            if (v == me && Time.realtimeSinceStartup < next)
                return who;
            me = v;
            next = Time.realtimeSinceStartup + Often;
            who = Dock.CanLeave ? Dock.Near : Measured(v, Alone);
            return who;
        }

        /// The smallest gap in the ten minutes after a burn, m. Worked out once a second.
        public static double Room(Vector3d burn)
        {
            if (Time.realtimeSinceStartup < nextRoom)
                return room;
            nextRoom = Time.realtimeSinceStartup + 1;
            return room = Dock.Room(burn, 600);
        }

        static string Measured(Vessel v, double least)
        {
            string name = null;
            foreach (Vessel o in FlightGlobals.VesselsLoaded)
            {
                if (o == v || o.vesselType == VesselType.Flag || o.isEVA)
                    continue;
                double gap = Gap(v, o, least);
                if (gap >= least)
                    continue;
                least = gap;
                name = o.GetDisplayName() + " is " + gap.ToString("F0") + " m away";
            }
            return name;
        }

        /// The distance between two ships, from the boxes around their parts, m. Never more than it really is.
        static double Gap(Vessel a, Vessel b, double least)
        {
            double best = 1e9;
            if ((a.CoMD - b.CoMD).magnitude > least + 1000)
                return best;
            foreach (Part p in a.parts)
            {
                Bounds x = Box(p);
                foreach (Part q in b.parts)
                    best = Math.Min(best, Between(x, Box(q)));
            }
            return best;
        }

        static Bounds Box(Part p)
        {
            Collider[] all = p.GetPartColliders();
            var box = new Bounds(p.transform.position, Vector3.zero);
            foreach (Collider c in all)
                if (c != null && c.enabled && !c.isTrigger)
                    box.Encapsulate(c.bounds);
            return box;
        }

        static double Between(Bounds a, Bounds b)
        {
            Vector3 d = a.center - b.center,
                reach = a.extents + b.extents;
            var gap = new Vector3(
                Mathf.Max(0, Mathf.Abs(d.x) - reach.x),
                Mathf.Max(0, Mathf.Abs(d.y) - reach.y),
                Mathf.Max(0, Mathf.Abs(d.z) - reach.z)
            );
            return gap.magnitude;
        }
    }
}
