// Throws fuel overboard when Starship is too heavy to land, and stops by itself at the weight it can land with. Asked for
// by the owner, 2027-01-01. Plain sums: no KSP in here, so flight-standard tests it.
using System;
namespace StarshipAutopilot
{
    public class FuelDump
    {
        const double Sure = 6; // the second press has to come within so long, s
        const double Spare = 2; // it goes this far under the limit, t
        const double Flaps = 450; // with more the flaps couldn't hold it on the way down: simulated on the real Earth, 600 t tumbled, t
        double left = -1, // until this much is left, t. Below 0: it isn't dumping
            asked = -1; // when the button was pressed the first time, s

        public bool On
        {
            get { return left >= 0; }
        }

        /// The most fuel it can land with: all six engines must be able to brake it, and the flaps to hold it. Empty weight t, push kN, gravity m/s2.
        public static double Most(double empty, double push, double g)
        {
            return Math.Min(Flaps, push / (1.3 * g) - empty);
        }

        /// Fuel to stop at. Below 0: nothing to throw out, or it would take the fuel the landing needs.
        public static double Stop(double fuel, double most, double need)
        {
            return fuel > most && most - Spare >= need ? most - Spare : -1;
        }

        /// The first press only asks; a second one soon after starts it. Thrown out fuel doesn't come back.
        public void Press(double now, double stop)
        {
            if (On)
                Halt();
            else if (stop >= 0 && Asking(now))
                left = stop;
            else
                asked = now;
        }

        public bool Asking(double now)
        {
            return asked >= 0 && now >= asked && now < asked + Sure;
        }

        public void Halt()
        {
            left = asked = -1;
        }

        /// How much to throw out in this step, t.
        public double Step(double fuel, double rate, double dt)
        {
            if (!On)
                return 0;
            double over = fuel - left;
            if (over > 0)
                return Math.Min(over, rate * dt);
            Halt();
            return 0;
        }

        public double ToGo(double fuel)
        {
            return Math.Max(0, fuel - left);
        }
    }
}
