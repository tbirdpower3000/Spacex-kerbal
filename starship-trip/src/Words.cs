// What the panel says. Plain text from plain numbers, so it can be looked at without KSP (Preview.cs).
using System;
using System.Globalization;

namespace StarshipTrip
{
    /// The ship whose trip home ended in orbit, and when. If it falls into the air after that it is landing, not between two dips. A game
    /// loaded from before that moment doesn't count.
    public struct Done
    {
        readonly Guid ship;
        readonly double at; // s, game time

        public Done(Guid ship, double at)
        {
            this.ship = ship;
            this.at = at;
        }

        public bool Is(Guid which, double now)
        {
            return ship != Guid.Empty && ship == which && now >= at;
        }
    }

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

        /// A dip by its number: what the ship does now.
        static string Dip(Down d)
        {
            string n = "Dip " + (d.Count + 1);
            switch (d.Phase)
            {
                case StarshipAutopilot.Dip.Arrive:
                    return "Turning round to brake";
                case StarshipAutopilot.Dip.Brake:
                    return "First braking, on the engines";
                case StarshipAutopilot.Dip.Out:
                    return "Going round for dip " + (d.Count + 1);
                case StarshipAutopilot.Dip.Trim:
                    return "Setting the depth of dip " + (d.Count + 1);
                case StarshipAutopilot.Dip.Raise:
                    return "Lifting the orbit out of the air";
                default:
                    return d.Climbing ? n + ": climbing out on the engines" : d.inAir ? n + ": braking in the air" : n + ": falling to the air";
            }
        }

        /// One line for the player when a part of a dip begins: what, why and the numbers.
        public static string Dipping(Down d)
        {
            string n = "Dip " + (d.Count + 1), far = Num(d.high / 1000, "N0") + " km";
            switch (d.Phase)
            {
                case StarshipAutopilot.Dip.Arrive:
                    return "Turning round: the engines first slow it enough to stay, then the air does the rest.";
                case StarshipAutopilot.Dip.Brake:
                    return "Engines on to stay in orbit: " + Num(d.Left, "F0") + " m/s.";
                case StarshipAutopilot.Dip.Out:
                    return "The air has taken " + Num(d.Taken, "N0") + " m/s so far. The far end of the orbit is at " + far + ".";
                case StarshipAutopilot.Dip.Trim:
                    return n + ": a small burn at the far end sets how deep it goes, for at most " + Num(d.Heat, "F0") + " W/cm2 of heat.";
                case StarshipAutopilot.Dip.Raise:
                    return "Slow enough. Lifting the low end of the orbit out of the air.";
                default:
                    return n + ": tiles to the wind. The low point is " + Num(d.low / 1000, "F0") + " km up.";
            }
        }

        public static string Title(Guide g, string place)
        {
            switch (g.stage)
            {
                case Stage.Wait:
                    return "Waiting for the burn to " + place;
                case Stage.Burn:
                    return "Burning for " + place;
                case Stage.Coast:
                    return (g.swing ? "On the way past " : "On the way to ") + place;
                case Stage.Fix:
                    return "Correcting the course";
                case Stage.Brake:
                    return g.Steering ? "Braking into orbit round " + place : "Turning round to brake";
                case Stage.Dips:
                    return g.down != null ? Dip(g.down) : "Turning round to brake";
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
                    if (g.swing)
                        return "Past it in " + Long(g.pass - now) + ", " + Num(g.passHeight / 1000, "F0") + " km over the ground, back in "
                            + Long(g.arrive - now) + "." + Yours;
                    return "Arriving in " + Long(g.arrive - now) + ", lowest point " + Num(g.low / 1000, "F0") + " km. "
                        + Num(g.spent, "F0") + " m/s burnt so far." + Yours;
                case Stage.Brake:
                    return (g.Steering ? "" : "Braking in " + Long(g.next - now) + ". ") + Num(g.left, "F0") + " m/s to go." + Yours;
                case Stage.Dips:
                    return g.down == null ? "" : Num(g.down.Count, "F0") + " dips done, far end " + Num(g.down.high / 1000, "N0") + " km." + Yours;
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
            if (p.home || p.swing)
                return s;
            double back = arrives * (1 - Math.Exp(-1.03 * p.back / exhaust));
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

        /// Whether the Starship autopilot, at this step of its own, is bringing a ship down.
        public static bool Landing(string step)
        {
            return step == "Entry" || step == "Flop" || step == "Flip" || step == "Burn";
        }

        /// t of fuel too much to land with, for six engines that push this many kN at the ground: Fly home wants 1.3 times the weight.
        public static double TooHeavy(double push, double gravity, double dry, double left)
        {
            double most = Math.Max(0, push / (1.3 * gravity) - dry);
            return push > 0 && left > most ? left - most : 0;
        }

        /// What to do about that, in orbit at home. Empty: nothing.
        public static string Burn(double tooHeavy)
        {
            return tooHeavy <= 0 ? ""
                : "It is " + Num(Math.Ceiling(tooHeavy), "F0") + " t too heavy for Fly home. Burn that much first and keep the low point above the air.";
        }

        /// The same before the trip. Empty: nothing.
        public static string Ahead(double tooHeavy)
        {
            return tooHeavy <= 0 ? ""
                : "It will come home about " + Num(Math.Ceiling(tooHeavy), "F0") + " t too heavy for Fly home. That can be burnt off in orbit.";
        }
    }
}
