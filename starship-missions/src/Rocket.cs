// What a rocket file holds, read from its text: which of our ships it is and what the bot may use it for. Plain C#, no KSP.
namespace StarshipMissions
{
    public enum Sort { Other, Tanker, Starship, Lander, Depot }

    public static class Rocket
    {
        // V3's and V4's parts differ only in the name before the dot. A part's name in the file ends with "_" and a number.
        public static Sort Of(string craft)
        {
            bool socket = craft.Contains("StarshipRefuel.portDrogue_");
            if (craft.Contains(".depotEngine_")) return socket ? Sort.Depot : Sort.Other;
            if (craft.Contains(".landerEngine_")) return socket ? Sort.Lander : Sort.Other;
            if (!craft.Contains(".shipEngine_")) return Sort.Other;
            if (craft.Contains("StarshipRefuel.portProbe_")) return Sort.Tanker;
            return socket ? Sort.Starship : Sort.Other;
        }
        /// Can the bot launch it as the ship to fill? Landers and depots need an autopilot that flies them to orbit (hud-29 or newer).
        public static bool First(Sort s, bool riders)
        {
            return s == Sort.Starship || riders && (s == Sort.Lander || s == Sort.Depot);
        }
        /// Our crew port, which fits the Moon lander's nose.
        public static bool Crewed(string craft) { return Of(craft) == Sort.Starship && craft.Contains("StarshipCrew.portCrew"); }
    }
}
