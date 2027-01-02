// Plays the sounds and the voice in flight, and keeps the two switches. The flight display draws the buttons and reads and sets
// Sounds.Effects and Sounds.Voice by name.
using System;
using System.IO;
using UnityEngine;

namespace StarshipSounds
{
    public static class Sounds
    {
        static bool effects = true, voice = true, read;

        static string Notes
        {
            get { return KSPUtil.ApplicationRootPath + "GameData/StarshipSounds/PluginData/settings.txt"; }
        }

        public static bool Effects
        {
            get { Read(); return effects; }
            set { Read(); effects = value; Keep(); }
        }

        public static bool Voice
        {
            get { Read(); return voice; }
            set { Read(); voice = value; Keep(); }
        }

        static void Read()
        {
            if (read)
                return;
            read = true;
            if (!File.Exists(Notes))
                return;
            try
            {
                string[] a = File.ReadAllText(Notes).Trim().Split(' ');
                effects = a[0] != "0";
                voice = a.Length < 2 || a[1] != "0";
            }
            catch (IOException e)
            {
                Speaker.Log("the switches start on: " + e.Message);
            }
        }

        static void Keep()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Notes));
                File.WriteAllText(Notes, (effects ? "1" : "0") + " " + (voice ? "1" : "0"));
            }
            catch (IOException e)
            {
                Speaker.Log("the switches aren't kept: " + e.Message);
            }
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Speaker : MonoBehaviour
    {
        const string Folder = "StarshipSounds/";
        const float Often = .1f; // s between looks
        const int Together = 2;
        const float Quiet = .6f; // the tones, against the voice

        readonly Callouts callouts = new Callouts();
        readonly Line line = new Line();
        Watch watch;
        AudioSource tone;
        readonly AudioSource[] voice = new AudioSource[Together]; // the same words from each at once: one alone can't go over the engines
        float next, voiceAt;
        AudioClip waiting; // the words that follow the tone
        Rank rank;
        bool paused, broken, told;

        public static void Log(string s)
        {
            Debug.Log("[StarshipSounds] " + s);
        }

        void Awake()
        {
            tone = Source();
            for (int i = 0; i < Together; i++)
                voice[i] = Source();
            watch = new Watch();
            GameEvents.onGamePause.Add(Pause);
            GameEvents.onGameUnpause.Add(Resume);
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0; // as loud wherever the camera is
            return s;
        }

        void OnDestroy()
        {
            GameEvents.onGamePause.Remove(Pause);
            GameEvents.onGameUnpause.Remove(Resume);
        }

        void Pause()
        {
            paused = true;
            tone.Pause();
            foreach (AudioSource v in voice)
                v.Pause();
        }

        void Resume()
        {
            paused = false;
            tone.UnPause();
            foreach (AudioSource v in voice)
                v.UnPause();
        }

        void Update()
        {
            if (broken || paused || !FlightGlobals.ready || FlightGlobals.ActiveVessel == null)
                return;
            try
            {
                if (Time.realtimeSinceStartup >= next)
                {
                    next = Time.realtimeSinceStartup + Often;
                    Moment m = watch.Look(FlightGlobals.ActiveVessel);
                    Once();
                    foreach (Cue c in callouts.Hear(m))
                        line.Add(c, Time.realtimeSinceStartup);
                }
                Play();
            }
            catch (Exception e)
            {
                broken = true; // silent for the rest of this flight. The autopilot doesn't notice
                Log("stopped: " + e);
            }
        }

        /// In the log, so that a silent flight can be explained afterwards.
        void Once()
        {
            if (told)
                return;
            told = true;
            Log("listening. Sounds " + (Sounds.Effects ? "on" : "off") + ", voice " + (Sounds.Voice ? "on" : "off") + ", KSP's volumes: all "
                + GameSettings.MASTER_VOLUME + ", voice " + GameSettings.VOICE_VOLUME + ", buttons " + GameSettings.UI_VOLUME);
        }

        bool Busy
        {
            get { return waiting != null || tone.isPlaying || voice[0].isPlaying; }
        }

        void Play()
        {
            if (waiting != null && Time.realtimeSinceStartup >= voiceAt)
            {
                Speak(waiting);
                waiting = null;
            }
            if (!Sounds.Voice)
            {
                waiting = null;
                Hush();
            }
            if (!Sounds.Effects)
                tone.Stop();
            if (Busy && !(line.Urgent && rank != Rank.Warn))
                return;
            Cue c = line.Next(Time.realtimeSinceStartup);
            if (c != null)
                Begin(c);
        }

        /// As loud as KSP's voice volume says, times two, but never past full loudness.
        void Speak(AudioClip words)
        {
            double start = AudioSettings.dspTime + .05; // both at the same instant, or they would sound hollow
            float all = Mathf.Min(Together * GameSettings.VOICE_VOLUME, 1 / Mathf.Max(GameSettings.MASTER_VOLUME, 1f / Together));
            foreach (AudioSource v in voice)
            {
                v.clip = words;
                v.volume = all / Together;
                v.PlayScheduled(start);
            }
        }

        void Hush()
        {
            foreach (AudioSource v in voice)
                v.Stop();
        }

        void Begin(Cue c)
        {
            tone.Stop();
            Hush();
            waiting = null;
            rank = c.rank;
            if (c.voice != null)
                Log("says " + c.voice + (Sounds.Voice ? "" : ", but the voice is off"));
            voiceAt = Time.realtimeSinceStartup;
            AudioClip t = Sounds.Effects ? Clip("Tones/", c.tone) : null;
            if (t != null)
            {
                tone.clip = t;
                tone.volume = GameSettings.UI_VOLUME * Quiet;
                tone.Play();
                voiceAt += t.length * .8f;
            }
            if (Sounds.Voice)
                waiting = Clip("Voice/", c.voice);
        }

        static AudioClip Clip(string kind, string name)
        {
            if (name == null)
                return null;
            AudioClip c = GameDatabase.Instance.GetAudioClip(Folder + kind + name);
            if (c == null)
                Log("no sound file " + kind + name);
            return c;
        }
    }
}
