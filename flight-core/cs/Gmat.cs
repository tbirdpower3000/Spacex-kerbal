// Asks NASA's GMAT for a burn. GMAT runs as a program of its own beside the game: if it is slow, breaks or isn't there, only the
// question is lost. Plain maths and files, no KSP. GMAT is not part of this mod: everyone installs it for themselves.
// The question and the answer travel as small text files, because that is what GMAT reads and writes.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using StarshipRefuel;

namespace StarshipCore
{
    /// Which burn brings a coasting ship to a place at a given time? Axes that don't turn, the planet in the middle.
    public class BurnAsk
    {
        public double mu; // m3/s2
        public double radius; // m, the planet
        public V3 r, v; // m, m/s: the ship at the moment of the burn
        public double at; // s, game time of the burn
        public V3 goal; // m
        public double flight; // s from the burn to the goal
        public V3 guess; // m/s, where GMAT starts looking: our own plan
    }

    public class BurnPlan
    {
        public BurnAsk ask;
        public V3 burn; // m/s
        public double miss; // m from the goal when our own sums fly GMAT's burn
        public double took; // s of real time
        public string fault = ""; // empty when the plan can be used
    }

    public class Gmat
    {
        public const double Near = 100; // m a plan may miss by
        public const double Dearest = 20000; // m/s, more is no burn for a ship
        readonly string program, folder;
        readonly int patience; // ms

        /// program: GMAT's console program. folder: for the small files, made when missing. patience: s, after that GMAT is stopped.
        public Gmat(string program, string folder, double patience)
        {
            this.program = program;
            this.folder = folder;
            this.patience = (int)(patience * 1000);
        }

        public bool Installed
        {
            get { return File.Exists(program); }
        }

        /// Waits for GMAT, so never call this from the game's own thread: that is what Desk is for. Never throws.
        public BurnPlan Ask(BurnAsk ask)
        {
            var plan = new BurnPlan { ask = ask };
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                plan.fault = Sane(ask) ? Run(ask, plan) : "a question with impossible numbers";
            }
            catch (Exception e)
            {
                plan.fault = e.GetType().Name + ": " + e.Message;
            }
            plan.took = clock.Elapsed.TotalSeconds;
            return plan;
        }

        static bool Sane(BurnAsk a)
        {
            bool places = FlightCore.Number(a.r) && FlightCore.Number(a.v) && FlightCore.Number(a.goal) && FlightCore.Number(a.guess);
            return places && a.mu > 0 && a.radius > 0 && a.flight > 0 && a.r.Mag > 1 && a.mu + a.radius + a.flight < 1e30;
        }

        string Run(BurnAsk ask, BurnPlan plan)
        {
            string text, fault = Answer(file => Script(ask, file), out text);
            return fault == "" ? Read(text, ask, plan) : fault;
        }

        /// Where a plan ends up when every world pulls (RealSky.cs). It waits for GMAT too, and never throws.
        public SkyAnswer Ask(SkyAsk ask)
        {
            var to = new SkyAnswer();
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                string text = "";
                to.fault = RealSky.Sane(ask) ? Answer(file => RealSky.Script(ask, file), out text) : "a question with impossible numbers";
                if (to.fault == "")
                    to.fault = RealSky.Read(text, ask, to);
            }
            catch (Exception e)
            {
                to.fault = e.GetType().Name + ": " + e.Message;
            }
            to.took = clock.Elapsed.TotalSeconds;
            return to;
        }

        /// Runs GMAT once. question: makes the script when told where the answer has to go.
        string Answer(Func<string, string> question, out string text)
        {
            text = "";
            if (!Installed)
                return "GMAT is not installed";
            Directory.CreateDirectory(folder);
            string answer = Path.GetFullPath(Path.Combine(folder, "answer.txt")), script = Path.GetFullPath(Path.Combine(folder, "ask.script"));
            File.Delete(answer); // an old answer must never pass for a new one
            File.WriteAllText(script, question(answer));
            string fault = Start(script);
            if (fault != "")
                return fault;
            if (!File.Exists(answer))
                return "GMAT gave no answer";
            text = File.ReadAllText(answer);
            return "";
        }

        string Start(string script)
        {
            string log = Path.GetFullPath(Path.Combine(folder, "gmat.log"));
            var start = new ProcessStartInfo(program, "--verbose off --logfile \"" + log + "\" --run \"" + script + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(program))
            };
            using (Process p = Process.Start(start))
            {
                p.BeginOutputReadLine(); // what it says goes nowhere, but must be taken away or GMAT would wait
                if (!p.WaitForExit(patience))
                {
                    p.Kill();
                    p.WaitForExit(1000);
                    return "GMAT took too long and was stopped";
                }
                return p.ExitCode == 0 ? "" : "GMAT ended with error " + p.ExitCode;
            }
        }

        /// GMAT's answer counts only when our own sums, flying its burn, arrive too.
        static string Read(string text, BurnAsk ask, BurnPlan plan)
        {
            string[] words = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var n = new double[3];
            if (words.Length != n.Length)
                return "GMAT's answer can't be read";
            for (int i = 0; i < n.Length; i++)
                if (!double.TryParse(words[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]))
                    return "GMAT's answer can't be read";
            V3 burn = new V3(n[0], n[1], n[2]) * 1000, r = ask.r, v = ask.v + burn;
            if (!FlightCore.Number(burn) || burn.Mag > Dearest)
                return "GMAT's burn is impossible";
            if (!FlightCore.Coast(ask.mu, ref r, ref v, ask.flight))
                return "GMAT's burn can't be flown";
            plan.burn = burn;
            plan.miss = (r - ask.goal).Mag;
            return plan.miss <= Near ? "" : "GMAT's burn misses the goal";
        }

        static string N(double x)
        {
            return x.ToString("R", CultureInfo.InvariantCulture);
        }

        static string Three(string format, V3 a)
        {
            return string.Format(CultureInfo.InvariantCulture, format, N(a.x / 1000), N(a.y / 1000), N(a.z / 1000));
        }

        /// The question in GMAT's language: kilometres, one statement to a line. GMAT's Earth gets our planet's pull and size,
        /// so it works for Kerbin too. Its date doesn't matter, because nothing else pulls: that is how KSP moves a ship.
        public static string Script(BurnAsk a, string answer)
        {
            var s = new StringBuilder();
            s.Append("Earth.Mu = " + N(a.mu / 1e9) + ";\nEarth.EquatorialRadius = " + N(a.radius / 1000) + ";\n");
            s.Append("Create CoordinateSystem Still;\nStill.Origin = Earth;\nStill.Axes = MJ2000Eq;\n");
            s.Append("Create Spacecraft S;\nS.DateFormat = UTCModJulian;\nS.Epoch = '30000';\nS.CoordinateSystem = Still;\n");
            s.Append("S.DisplayStateType = Cartesian;\n");
            s.Append(Three("S.X = {0};\nS.Y = {1};\nS.Z = {2};\n", a.r) + Three("S.VX = {0};\nS.VY = {1};\nS.VZ = {2};\n", a.v));
            s.Append("Create ForceModel F;\nF.CentralBody = Earth;\nF.PrimaryBodies = {};\nF.PointMasses = {Earth};\n");
            s.Append("F.Drag = None;\nF.SRP = Off;\nF.ErrorControl = RSSStep;\n");
            s.Append("Create Propagator P;\nP.FM = F;\nP.Type = RungeKutta89;\nP.InitialStepSize = 10;\nP.Accuracy = 1e-12;\n");
            s.Append("P.MinStep = 0;\nP.MaxStep = 20000;\nP.MaxStepAttempts = 100;\n");
            s.Append("Create ImpulsiveBurn B;\nB.CoordinateSystem = Still;\n");
            s.Append("Create DifferentialCorrector D;\nD.ShowProgress = false;\nD.MaximumIterations = 50;\n");
            s.Append("Create ReportFile O;\nO.Filename = '" + answer + "';\nO.WriteHeaders = false;\nO.Precision = 16;\nO.ColumnWidth = 26;\n");
            s.Append("BeginMissionSequence;\nTarget D {SolveMode = Solve, ExitMode = SaveAndContinue};\n");
            s.Append(Three("Vary D(B.Element1 = {0}, {{Perturbation = 1e-6, MaxStep = 0.5}});\n"
                + "Vary D(B.Element2 = {1}, {{Perturbation = 1e-6, MaxStep = 0.5}});\n"
                + "Vary D(B.Element3 = {2}, {{Perturbation = 1e-6, MaxStep = 0.5}});\n", a.guess));
            s.Append("Maneuver B(S);\nPropagate P(S) {S.ElapsedSecs = " + N(a.flight) + "};\n");
            s.Append(Three("Achieve D(S.Still.X = {0}, {{Tolerance = 1e-5}});\n"
                + "Achieve D(S.Still.Y = {1}, {{Tolerance = 1e-5}});\n"
                + "Achieve D(S.Still.Z = {2}, {{Tolerance = 1e-5}});\n", a.goal));
            s.Append("EndTarget;\nReport O B.Element1 B.Element2 B.Element3;\n");
            return s.ToString();
        }
    }
}
