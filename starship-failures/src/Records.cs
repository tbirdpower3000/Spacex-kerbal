// What is broken now, kept in the saved game: load an older save and it is as whole as it was then.
using System.Collections.Generic;
using UnityEngine;

namespace StarshipFailures
{
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT)]
    public class FailureRecords : ScenarioModule
    {
        public static readonly List<Break> list = new List<Break>();
        public static int noLight; // landing engines of Super Heavy that won't light, 0 to 8

        public static void Log(string s)
        {
            Debug.Log("[StarshipFailures] " + s);
        }

        public override void OnAwake()
        {
            list.Clear();
            noLight = 0;
        }

        public override void OnLoad(ConfigNode node)
        {
            list.Clear();
            foreach (string s in node.GetValues("broken"))
            {
                Break b = Break.Read(s);
                if (b != null)
                    list.Add(b);
            }
            noLight = NoLight.Read(node.GetValue("noLight"));
            if (noLight > 0)
                Log("in this save " + noLight + " of Super Heavy's landing engines won't light");
            if (list.Count > 0)
                Log("broken in this save: " + Words.List(list));
        }

        public override void OnSave(ConfigNode node)
        {
            foreach (Break b in list)
                node.AddValue("broken", b.Write());
            if (noLight > 0)
                node.AddValue("noLight", noLight);
        }
    }
}
