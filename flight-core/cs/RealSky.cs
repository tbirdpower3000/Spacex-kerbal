// The question for GMAT in a game where every world pulls at once (the real Earth with the mod Principia): where does this plan end up if
// nobody corrects it? GMAT flies it with the finer gravity of the Earth and the Moon, the Sun and the planets. physics-study/gmat shows that
// GMAT then moves a ship as that game does. Places and speeds go in as seen from the turning Earth, so nobody has to know where the game's
// axes point. Plain maths and text, no KSP.
using System;
using System.Globalization;
using System.Text;
using StarshipRefuel;

namespace StarshipCore
{
    /// One planned burn on the way to the Moon or home. All axes: x to the Earth's zero of longitude at the time now, z to its north.
    public class SkyAsk
    {
        public string name = ""; // for the log
        public double now; // s, game time
        public V3 r, v; // m, m/s from the middle of the Earth. The speed is the one in axes that don't turn
        public double at; // s, game time of the burn
        public V3 change; // m/s
        public double arrive; // s, when the plan has the ship lowest at the other end
        public double low; // m from the middle of the world there, by the plan
        public bool home;
        public V3 moon; // m, where the game has the Moon now
    }

    public class SkyAnswer
    {
        public double low; // m from the middle of the world at the other end
        public double moonOff; // m between GMAT's Moon and the game's
        public double took; // s of real time
        public string fault = ""; // empty when the answer can be used
    }

    public static class RealSky
    {
        /// GMAT's day count at the game's time 0: 1 January 1951, as Principia has it for Real Solar System.
        public const double Day0 = 3647.5;
        public const double Radius = 1.7371e6, Ground = 6.371e6; // m, the game's Moon and Earth
        const double Near = 60000; // s from the Moon where GMAT counts from the Moon
        const double Beside = 2000; // km from the Moon's middle
        const int Figures = 4;
        static readonly string[] Axes = { "X", "Y", "Z" };

        public static bool Sane(SkyAsk a)
        {
            bool places = FlightCore.Number(a.r) && FlightCore.Number(a.v) && FlightCore.Number(a.change) && FlightCore.Number(a.moon);
            return places && a.r.Mag > 1 && a.at >= a.now && a.arrive - a.at > 2 * Near && a.now > -1e9 && a.arrive < 1e10 && a.low > 0 && a.low < 1e10;
        }

        /// GMAT's four numbers: the Moon's place and the lowest point, km.
        public static string Read(string text, SkyAsk ask, SkyAnswer to)
        {
            string[] words = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var n = new double[Figures];
            if (words.Length != n.Length)
                return "GMAT's answer can't be read";
            for (int i = 0; i < n.Length; i++)
                if (!double.TryParse(words[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || double.IsNaN(n[i]) || double.IsInfinity(n[i]))
                    return "GMAT's answer can't be read";
            to.moonOff = (new V3(n[0], n[1], n[2]) * 1000 - ask.moon).Mag;
            to.low = n[3] * 1000;
            return to.low > 0 ? "" : "GMAT's lowest point is impossible";
        }

        static string N(double x)
        {
            return x.ToString("R", CultureInfo.InvariantCulture);
        }

        static void Force(StringBuilder s, string world, string other, string field)
        {
            s.Append("Create ForceModel F" + world + ";\nF" + world + ".CentralBody = " + world + ";\nF" + world + ".PrimaryBodies = {" + world + "};\n");
            s.Append("F" + world + ".GravityField." + world + ".Degree = 10;\nF" + world + ".GravityField." + world + ".Order = 10;\n");
            s.Append("F" + world + ".GravityField." + world + ".PotentialFile = '" + field + "';\n");
            s.Append("F" + world + ".PointMasses = {" + other + ", Sun, Venus, Mars, Jupiter, Saturn};\n");
            s.Append("F" + world + ".Drag = None;\nF" + world + ".SRP = Off;\nF" + world + ".ErrorControl = RSSStep;\n");
            s.Append("Create Propagator P" + world + ";\nP" + world + ".FM = F" + world + ";\nP" + world + ".Type = RungeKutta89;\n");
            s.Append("P" + world + ".InitialStepSize = 10;\nP" + world + ".Accuracy = 1e-12;\nP" + world + ".MinStep = 0;\n");
            s.Append("P" + world + ".MaxStep = 20000;\nP" + world + ".MaxStepAttempts = 100;\n");
        }

        static void Put(StringBuilder s, string system, double x, double y, double z)
        {
            s.Append("S." + system + ".X = " + N(x) + ";\nS." + system + ".Y = " + N(y) + ";\nS." + system + ".Z = " + N(z) + ";\n");
        }

        /// A speed or a push in GMAT's own axes, km/s, by letting GMAT turn a place in the same direction. 1 m/s is 10 km.
        static void Turned(StringBuilder s, V3 c, params string[] to)
        {
            Put(s, "Fix", c.x * 10, c.y * 10, c.z * 10);
            for (int i = 0; i < Axes.Length; i++)
                s.Append(to[i] + " = S.Still." + Axes[i] + " / 10000;\n");
        }

        /// The question in GMAT's language: kilometres, one statement to a line.
        public static string Script(SkyAsk a, string answer)
        {
            var s = new StringBuilder();
            s.Append("Create CoordinateSystem Still;\nStill.Origin = Earth;\nStill.Axes = MJ2000Eq;\n");
            s.Append("Create CoordinateSystem Fix;\nFix.Origin = Earth;\nFix.Axes = BodyFixed;\n");
            s.Append("Create CoordinateSystem Lunar;\nLunar.Origin = Luna;\nLunar.Axes = MJ2000Eq;\n");
            // the real start comes below: GMAT takes dates before 1957 only there
            s.Append("Create Spacecraft S;\nS.DateFormat = TAIModJulian;\nS.Epoch = '21545';\nS.CoordinateSystem = Still;\n");
            Force(s, "Earth", "Luna", "EGM96.cof");
            Force(s, "Luna", "Earth", "LP165P.cof");
            s.Append("Create ImpulsiveBurn B;\nB.CoordinateSystem = Still;\n");
            s.Append("Create Variable MX MY MZ VX VY VZ;\n");
            s.Append("Create ReportFile O;\nO.Filename = '" + answer + "';\nO.WriteHeaders = false;\nO.Precision = 16;\nO.ColumnWidth = 26;\n");
            s.Append("BeginMissionSequence;\nS.TAIModJulian = " + N(Day0 + a.now / 86400) + ";\n");
            // the Moon as seen from the turning Earth: the middle between two places on either side of it
            Put(s, "Lunar", 0, 0, Beside);
            foreach (string x in Axes)
                s.Append("M" + x + " = S.Fix." + x + " / 2;\n");
            Put(s, "Lunar", 0, 0, -Beside);
            foreach (string x in Axes)
                s.Append("M" + x + " = M" + x + " + S.Fix." + x + " / 2;\n");
            Turned(s, a.change, "B.Element1", "B.Element2", "B.Element3");
            Turned(s, a.v, "VX", "VY", "VZ");
            Put(s, "Fix", a.r.x / 1000, a.r.y / 1000, a.r.z / 1000);
            foreach (string x in Axes)
                s.Append("S.Still.V" + x + " = V" + x + ";\n");
            string here = a.home ? "Luna" : "Earth", there = a.home ? "Earth" : "Luna";
            double flight = a.arrive - a.at, first = a.home ? Near : flight - Near;
            if (a.at > a.now)
                s.Append("Propagate P" + here + "(S) {S.ElapsedSecs = " + N(a.at - a.now) + "};\n");
            s.Append("Maneuver B(S);\nPropagate P" + here + "(S) {S.ElapsedSecs = " + N(first) + "};\n");
            s.Append("Propagate P" + there + "(S) {S.ElapsedSecs = " + N(flight - first) + "};\nReport O MX MY MZ S." + there + ".RadPer;\n");
            return s.ToString();
        }
    }
}
