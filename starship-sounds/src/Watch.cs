// Reads what the autopilots are doing. It only looks: nothing in here steers, burns or warps.
using System;
using UnityEngine;
using StarshipHelm;

namespace StarshipSounds
{
    class Watch
    {
        const double Most = 5000; // t: a larger need means the autopilot has not worked it out
        const double Short = 45; // t too little for the way home: the same limit as the flight display

        readonly Wires w = new Wires(Find);
        UnityEngine.Object hud;

        public Watch()
        {
            Helm.Clock = () => Time.time;
            if (w.missing.Count > 0)
                Speaker.Log("the autopilot doesn't fit, missing: " + string.Join(", ", w.missing.ToArray()));
            if (w.without.Count > 0)
                Speaker.Log("left out: " + string.Join(", ", w.without.ToArray()));
        }

        static Type Find(string name)
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                Type t = a.assembly.GetType(name, false);
                if (t != null)
                    return t;
            }
            return null;
        }

        public Moment Look(Vessel v)
        {
            var m = new Moment
            {
                ship = v.id.ToString(),
                time = Planetarium.GetUniversalTime(),
                parts = v.parts.Count,
                push = v.dynamicPressurekPa,
            };
            if (w.missing.Count == 0)
            {
                if (hud == null)
                    hud = UnityEngine.Object.FindObjectOfType(w.Kind("Hud"));
                if (hud != null)
                {
                    Ship(m, w.Get("Hud.pilot", hud));
                    Booster(m, v, w.Get("Hud.b", null));
                    m.end = w.Text("Hud.home", null);
                }
            }
            Others(m);
            if (m.other == "trip" || m.other == "land")
                Burn(m, Helm.Who(v.id));
            return m;
        }

        /// When the engines start next, from the notice our autopilots share. Older builds give none: then there is no count.
        static void Burn(Moment m, Notice n)
        {
            m.wait = n != null && n.burn && n.next > m.time ? n.next - m.time : -1;
        }

        void Ship(Moment m, object pilot)
        {
            object order = w.Get("ShipPilot.order", pilot);
            if (order == null)
                return;
            object now = w.Get("ShipPilot.now", pilot);
            m.on = w.Is("ShipPilot.on", pilot);
            m.step = w.Text("ShipOrder.step", order);
            m.wait = w.Num("ShipOrder.wait", order, -1);
            m.tooHeavy = w.Is("ShipOrder.tooHeavy", order);
            m.height = w.Num("Flight.height", now, 1e9);
            m.fuel = w.Num("Flight.prop", now, 0);
            m.keep = w.Num("Hud.keep", hud, -1);
            m.home = w.Is("ShipPilot.GoingHome", pilot);
            m.way = w.Text("Home.way", w.Get("ShipGuide.ret", w.Get("ShipPilot.guide", pilot)));
            m.dumping = w.Is("dumping.On", w.Get("ShipPilot.dumping", pilot));
            m.caught = w.Is("ModuleShipCatch.caught", Alive(w.Get("ShipPilot.hold", pilot)));
            m.warning = w.Text("FlightComputer.warning", w.Get("ShipPilot.computer", pilot)) != "";
        }

        void Booster(Moment m, Vessel v, object b)
        {
            b = Alive(b);
            if (b == null)
                return;
            m.joined = !w.Is("ModuleBoosterReturn.Alone", b);
            m.lost = w.Is("ModuleBoosterReturn.lost", b);
            if (w.Is("ModuleBoosterReturn.flying", b))
                m.phase = w.Text("Guide.phase", w.Get("ModuleBoosterReturn.g", b));
            double need = w.Num("ModuleBoosterReturn.need", b, -1);
            if (!m.joined || need <= 0 || need > Most || v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH)
                return;
            m.split = w.Num("ModuleBoosterReturn.SepIn", b, -1);
            m.stranded = w.Num("ModuleBoosterReturn.fuel", b, need) - need < -Short;
        }

        void Others(Moment m)
        {
            if (w.Is("Docking.On", null))
                Other(m, Task(), "Docking.Title");
            else if (w.Is("Trip.On", null))
                Other(m, "trip", "Trip.Title");
            else if (w.Is("Landing.On", null))
            {
                Other(m, "land", "Landing.Title");
                object rig = w.Get("MoonPilot.rig", w.Get("Landing.me", null));
                if (rig != null && w.Has("Rig.Above") && w.Has("Rig.Feet"))
                    m.height = (double)w.Get("Rig.Above", rig, w.Get("Rig.Feet", rig));
            }
        }

        /// The docking plugin also backs away and parks.
        string Task()
        {
            return w.Is("Docking.Leaving", null) ? "leave" : w.Is("Docker.parkMode", w.Get("Docking.me", null)) ? "park" : "dock";
        }

        void Other(Moment m, string who, string title)
        {
            m.other = who;
            m.title = w.Text(title, null);
        }

        /// A part that was destroyed is not null to C#, only to Unity.
        static object Alive(object x)
        {
            var thing = x as UnityEngine.Object;
            return thing == null ? null : thing;
        }
    }
}
