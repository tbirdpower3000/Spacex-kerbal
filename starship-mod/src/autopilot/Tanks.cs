// The game's side of Balance.cs: finds Starship's own tanks and flaps, and moves the fuel.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarshipAutopilot
{
    class Tanks
    {
        const double Rate = 1; // t/s
        const double Tonne = 200; // units of either liquid in a tonne
        static readonly string[] Liquids = { "LiquidFuel", "Oxidizer" };

        readonly Vessel v;
        readonly Transform hull;
        readonly List<Part> tanks = new List<Part>();
        double rear,
            front; // heights of the flaps along the hull, m
        int parts = -1;
        bool said;

        public Tanks(Vessel v, Transform hull)
        {
            this.v = v;
            this.hull = hull;
        }

        double Height(Vector3 place)
        {
            return Vector3.Dot(place - hull.position, hull.up);
        }

        void Find()
        {
            if (parts == v.parts.Count)
                return;
            parts = v.parts.Count;
            tanks.Clear();
            rear = 1e9;
            front = -1e9;
            foreach (Part p in v.parts)
            {
                string name = p.partInfo.name;
                double at = Height(p.transform.TransformPoint(p.CoMOffset));
                if (name.Contains(".shipFlap"))
                {
                    rear = Math.Min(rear, at);
                    front = Math.Max(front, at);
                }
                else if (name.Contains(".ship") && p.Resources.Contains(Liquids[0]) && p.Resources.Contains(Liquids[1]))
                    tanks.Add(p);
            }
        }

        /// How much of the flaps' travel it takes to hold the ship flat with all its fuel pumped down. 0: unknown.
        public double Effort()
        {
            Find();
            if (front - rear < 5)
                return 0;
            double lift = 0; // what pumping still changes, t m
            int from,
                to;
            double[] at, have, room;
            Read(out at, out have, out room);
            for (int i = 0; i < 9 && Balance.Pump(at, have, room, out from, out to); i++)
            {
                double t = Math.Min(have[from], room[to]);
                have[from] -= t;
                room[from] += t;
                have[to] += t;
                room[to] -= t;
                lift += t * (at[to] - at[from]);
            }
            double com = Height(v.CoM) + lift / v.totalMass;
            return Balance.Effort((com - rear) / (front - rear));
        }

        void Read(out double[] at, out double[] have, out double[] room)
        {
            int n = tanks.Count;
            at = new double[n];
            have = new double[n];
            room = new double[n];
            for (int i = 0; i < n; i++)
            {
                Part p = tanks[i];
                at[i] = Height(p.transform.TransformPoint(p.CoMOffset));
                foreach (string s in Liquids)
                {
                    PartResource r = p.Resources[s];
                    if (!r.flowState)
                        continue;
                    have[i] += r.amount / Tonne;
                    room[i] += (r.maxAmount - r.amount) / Tonne;
                }
            }
        }

        /// One step of pumping the fuel down to where the flaps can hold the ship.
        public void Pump(double seconds)
        {
            Find();
            double[] at, have, room;
            int from,
                to;
            Read(out at, out have, out room);
            if (!Balance.Pump(at, have, room, out from, out to))
                return;
            if (!said)
                U.Log("pumping " + have[from].ToString("F1") + " t from " + tanks[from].partInfo.name + " down to "
                    + tanks[to].partInfo.name + " for the fall");
            said = true;
            double share = Math.Min(1, Rate * seconds / have[from]);
            foreach (string s in Liquids)
            {
                PartResource a = tanks[from].Resources[s],
                    b = tanks[to].Resources[s];
                if (!a.flowState || !b.flowState)
                    continue;
                double units = Math.Min(a.amount * share, b.maxAmount - b.amount);
                a.amount -= units;
                b.amount += units;
            }
        }
    }
}
