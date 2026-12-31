// Unofficial fan-made KSP plugin for the F-104. Makes flaps and air brakes always open the right way, whichever side they are mounted on.
using UnityEngine;
public class ModuleF104Opens : PartModule
{
    [KSPField] public string hinge = "ctrl";          // the piece that turns
    [KSPField] public Vector3 edge = Vector3.down;    // a point on its free edge, in the piece's own frame
    [KSPField] public Vector3 toward = Vector3.zero;  // way it must open, in the part's frame; zero = toward the plane's belly
    Transform t; ModuleControlSurface s; Quaternion shut; bool ready; int wait;
    public override void OnStart(StartState state)
    {
        t = part.FindModelTransform(hinge); s = part.FindModuleImplementing<ModuleControlSurface>();
        if (t != null) shut = t.localRotation;
        ready = t != null && s != null;
    }
    public void LateUpdate()
    {
        if (!ready || !s.deploy) { wait = 0; return; }
        if (wait > 0) { wait--; return; }
        Quaternion shutNow = t.parent.rotation * shut; Vector3 moved = t.rotation * edge - shutNow * edge;
        if (moved.magnitude < .05f * edge.magnitude) return;                                             // under about 3 degrees: not moving yet
        Vector3 want = toward == Vector3.zero ? Belly() : part.transform.rotation * toward;
        if (Vector3.Dot(moved, want) >= 0) return;
        ModuleAeroSurface a = s as ModuleAeroSurface;
        if (a != null) a.brakeDeployInvert = !a.brakeDeployInvert; else s.partDeployInvert = !s.partDeployInvert;
        wait = 300; Debug.Log("[F104] " + part.partInfo.name + " opened the wrong way and was turned round");
    }
    Vector3 Belly()
    {
        if (HighLogic.LoadedSceneIsEditor) return Vector3.down;
        return vessel.ReferenceTransform.forward;
    }
}
