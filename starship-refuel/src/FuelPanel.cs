// A small window that appears when two ships are docked by their refueling ports, so nobody has to find the port between the hulls.
using System.Collections.Generic;
using UnityEngine;
namespace StarshipRefuel
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class FuelPanel : MonoBehaviour
    {
        const int Id = 0x5F0E1; const float W = 330;
        readonly List<ModuleRefuelPort> ports = new List<ModuleRefuelPort>();
        Rect box = new Rect(70, 0, W, 0); float next; bool hidden, uiOff; Vessel seen; int count;

        public void Start() { GameEvents.onHideUI.Add(Off); GameEvents.onShowUI.Add(OnUi); box.y = Screen.height * 0.3f; }
        public void OnDestroy() { GameEvents.onHideUI.Remove(Off); GameEvents.onShowUI.Remove(OnUi); }
        void Off() { uiOff = true; }
        void OnUi() { uiOff = false; }

        public void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            ports.Clear(); Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || !v.loaded || !Ship.InSpace(v)) return;
            foreach (ModuleRefuelPort p in v.FindPartModulesImplementing<ModuleRefuelPort>()) if (p.Partner() != null) ports.Add(p);
            if (v != seen || ports.Count != count) { hidden = false; box.height = 0; }      // newly docked: show it again
            seen = v; count = ports.Count;
        }

        public void OnGUI()
        {
            if (uiOff || hidden || ports.Count == 0 || MapView.MapIsEnabled) return;
            foreach (ModuleRefuelPort p in ports) if (p == null || p.Partner() == null) return;
            GUI.skin = HighLogic.Skin;
            box = GUILayout.Window(Id, box, Draw, "Refueling", GUILayout.Width(W));
        }

        void Draw(int id)
        {
            ModuleRefuelPort busy = ports.Find(p => p.sending);
            if (busy != null) Running(busy); else foreach (ModuleRefuelPort p in ports) Offer(p);
            if (busy == null) foreach (ModuleRefuelPort p in ports) Undock(p);
            if (GUILayout.Button("Hide")) hidden = true;
            GUI.DragWindow();
        }

        void Running(ModuleRefuelPort p)
        {
            GUILayout.Label(p.ShipName + " to " + p.Partner().ShipName);
            GUILayout.Label(p.status);
            GUILayout.Label("Fast time warp works, up to 100x.");
            if (GUILayout.Button("Stop sending")) { p.Stop(); box.height = 0; }
        }

        void Undock(ModuleRefuelPort p)
        {
            ModuleDockingNode n = p.Undockable();
            if (n == null || n.part != p.part || p.vessel.packed) return;      // one button for each pair, not in fast warp
            if (GUILayout.Button("Undock " + p.ShipName + " from " + p.Partner().ShipName)) { n.Undock(); box.height = 0; }
        }

        void Offer(ModuleRefuelPort p)
        {
            double t = p.CanSend();
            GUI.enabled = t > 0.1;
            string words = t > 0.1 ? "Send " + t.ToString("0") + " t to " + p.Partner().ShipName : p.ShipName + " has none to send";
            if (GUILayout.Button(words)) { p.Send(); box.height = 0; }
            GUI.enabled = true;
        }
    }
}
