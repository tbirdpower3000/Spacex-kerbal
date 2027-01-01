// Starship's balance for the fall: which of its own tanks to pump from and to, and whether its flaps can hold it.
// Why: on 2026-12-31 a nearly empty Tanker with a full nose tank dropped its nose at 22 km and never recovered. Its flaps
// were at the end of their travel before that. Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    public static class Balance
    {
        // The center of mass as a share of the way from the rear flaps to the front ones, and how much of the flaps'
        // travel it takes to hold the nose up there. Measured on two falls: .39 took 95 %, .347 took 63 %.
        const double Seen = .39,
            Took = .95,
            Slope = 7.5;

        /// How much of the flaps' travel it takes to lie flat, 0 to 1. More than 1: they can't hold it.
        public static double Effort(double share)
        {
            return Took + (share - Seen) * Slope;
        }

        public const double Most = 1; // the effort beyond which Fly home warns
        const double Crumb = .01; // too little to pump, t

        /// Pumps down towards the lowest tank with room, from the highest one that has fuel. at: heights, m. have and
        /// room: t. False: nothing left to move.
        public static bool Pump(double[] at, double[] have, double[] room, out int from, out int to)
        {
            from = to = -1;
            for (int i = 0; i < at.Length; i++)
            {
                if (have[i] > Crumb && (from < 0 || at[i] > at[from]))
                    from = i;
                if (room[i] > Crumb && (to < 0 || at[i] < at[to]))
                    to = i;
            }
            return from >= 0 && to >= 0 && at[to] < at[from] - 1;
        }

        /// The thrusters only help when the flaps and wheels don't manage: they cost tonnes of fuel in a whole fall.
        /// off: how far the nose is from where it should be, radians.
        public static bool Thrusters(bool on, double off)
        {
            return on ? off > .07 : off > .17;
        }
    }
}
