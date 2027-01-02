// The two switches of the sounds plugin (StarshipSounds), found by name so that the HUD also works without it.
using System;
using System.Reflection;
namespace StarshipAutopilot
{
    static class Ears
    {
        static bool looked;
        static PropertyInfo sounds, voice;
        public static bool Found
        {
            get {
                if (!looked)
                    Look();
                return sounds != null && voice != null;
            }
        }
        static void Look()
        {
            looked = true;
            foreach (var a in AssemblyLoader.loadedAssemblies)
            {
                Type t = a.assembly.GetType("StarshipSounds.Sounds", false);
                if (t == null)
                    continue;
                sounds = t.GetProperty("Effects", typeof(bool));
                voice = t.GetProperty("Voice", typeof(bool));
                U.Log("sounds " + (sounds != null && voice != null ? "found" : "found, but they don't fit this HUD"));
                return;
            }
        }
        /// Puts both switches on the panel.
        public static void Wire(Panel p)
        {
            p.ears = Found;
            if (!Found)
                return;
            p.sounds = (bool)sounds.GetValue(null, null);
            p.voice = (bool)voice.GetValue(null, null);
            p.setSounds = on => sounds.SetValue(null, p.sounds = on, null);
            p.setVoice = on => voice.SetValue(null, p.voice = on, null);
        }
    }
}
