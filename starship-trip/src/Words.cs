// What the panel says. Plain text from plain numbers, so it can be looked at without KSP (Preview.cs).
using System;
using System.Globalization;

namespace StarshipTrip
{
    public static class Words
    {
        public static string Num(double x, string form)
        {
            return x.ToString(form, CultureInfo.InvariantCulture);
        }

        /// A time span. Days are 24 hours, also at Kerbin, where the game's own days have 6.
        public static string Long(double s)
        {
            s = Math.Max(0, s);
            if (s < 90)
                return Num(s, "F0") + " s";
            if (s < 5400)
                return Num(s / 60, "F0") + " min";
            return s < 2 * 86400 ? Num(s / 3600, "F1") + " h" : Num(s / 86400, "F1") + " days";
        }

        public static string Title(Stage stage, bool home, bool steering, string place)
        {
            switch (stage)
            {
                case Stage.Wait:
                    return "Waiting for the burn to " + place;
                case Stage.Burn:
                    return "Burning for " + place;
                case Stage.Coast:
                    return "On the way to " + place;
                case Stage.Fix:
                    return "Correcting the course";
                case Stage.Brake:
                    return steering ? "Braking into orbit round " + place : "Turning round to brake";
                case Stage.There:
                    return "In orbit round " + place;
                default:
                    return "Stopped";
            }
        }

        public static string Detail(Guide g, double now)
        {
            const string Yours = " Any flight key gives you the ship.";
            switch (g.stage)
            {
                case Stage.Wait:
                    return "Burn in " + Long(g.next - now) + ", " + Num(g.left, "F0") + " m/s." + Yours;
                case Stage.Coast:
                    return "Arriving in " + Long(g.arrive - now) + ", lowest point " + Num(g.low / 1000, "F0") + " km. "
                        + Num(g.spent, "F0") + " m/s burnt so far." + Yours;
                case Stage.Brake:
                    return (g.Steering ? "" : "Braking in " + Long(g.next - now) + ". ") + Num(g.left, "F0") + " m/s to go." + Yours;
                case Stage.Fix:
                    return Num(g.left, g.left < 10 ? "F1" : "F0") + " m/s to go." + Yours;
                default:
                    return Num(g.left, "F0") + " m/s to go." + Yours;
            }
        }

        /// The offer: what the trip takes and what it leaves. t, t, m/s.
        public static string Offer(Plan p, double now, double mass, double fuel, double exhaust, string place, string from)
        {
            double arrives = mass * Math.Exp(-(p.burn + p.brake) / exhaust), left = arrives - (mass - fuel);
            string s = "Burn in " + Long(p.at - now) + ", there in " + Long(p.arrive - now) + ". Takes about " + Num(mass - arrives, "F0") + " t of your "
                + Num(fuel, "F0") + " t of fuel";
            if (!p.Enough(mass, fuel, exhaust))
                return s + ", and that isn't enough. Refuel first.";
            s += ", " + Num(left, "F0") + " t left at " + place + ".";
            if (p.home)
                return s;
            double back = arrives * (1 - Math.Exp(-1.03 * (p.burn + p.brake) / exhaust));
            return s + (left > back ? " Coming back to " + from + " takes about " + Num(back, "F0") + " t, without landing."
                : " That is NOT enough to come back to " + from + ".");
        }

        /// With a capital first: "the Mun" stands as "Mun" by itself.
        public static string Big(string s)
        {
            s = s.StartsWith("the ", StringComparison.Ordinal) ? s.Substring(4) : s;
            return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        public const string Help = "Flies from a low orbit to the moon and brakes into a low orbit there, or flies home the same way.";
    }
}
