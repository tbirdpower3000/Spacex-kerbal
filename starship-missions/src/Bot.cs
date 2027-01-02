// The mission bot's decisions: which ship goes next, and what to do at this moment. Plain C#, no KSP, so BotTest.cs can run whole missions outside the game.
// It decides only what a player would press. The flying is done by the autopilot and the docking plugin, and every ship is really flown.
using System;
using System.Collections.Generic;
using System.Globalization;
namespace StarshipMissions
{
    public enum Kind { First, Fill, Visit }      // a ship into orbit for the steps after it; tankers until a ship is full; one ship that flies up and docks
    public enum Sites { Starbase, Johnson, Turns }
    public enum Stage { Ready, Pad, Climb, Orbit, Meet, Pump, Leave, Home, Done }
    public enum Act { None, ToCenter, WarpCenter, ClearPad, Launch, Arm, LiftOff, Skip, Focus, Dock, Send, Undock, FlyHome }

    public class Step
    {
        public Kind kind;
        public Sites sites;
        public string craft = "", targetName = "";
        public int after = -1;   // the step whose ship this one flies to, -1 when that ship is already up there
        public uint target;      // a part of the ship to fly to: unlike the ship's own number it stays the same through docking
        public int flown;
        public bool done;
    }

    public class Flight
    {
        public int step, tries;
        public string craft = "", site = "";
        public uint ship;
        public Stage stage;
        public bool sent;        // the fuel transfer was started
        public double lifted, given;      // the game's clock, s; t handed over
    }

    /// What the bot is told each time it looks. "Ship" is the ship of the flight it is busy with.
    public class Seen
    {
        public bool flightScene, center, steady, canLeave;
        public double now, real;                 // s: the game's clock and the player's
        public bool alive, active, packed;       // the ship exists, is the one being flown, is on rails or still slowing down from fast time warp
        public bool pad, orbit, down;            // waiting on the pad, in an orbit clear of the air, back on the ground or in the arms
        public bool pilot, homeward;             // the autopilot flies, it is on its way home
        public string dropped = "";              // why the autopilot gave the ship back
        public bool near;                        // another ship is too close to turn or burn
        public bool hands;                       // the player has touched a flight key
        public bool booster;                     // Super Heavy is still flying near by
        public double coming = -1;               // when a calculated booster lands on this flight's pad, s on the game's clock
        public bool docking, leaving, joined, sending;
        public double canSend, moved;            // t
        public double window = double.NaN;       // the launch window, s on the game's clock
        public bool target;                      // the ship to fly to still exists
        public double room = -1;                 // t of fuel it can still take, -1 unknown
        public bool padOurs, padOther;           // something stands on this flight's pad: one of our used ships, something else
        public bool yardOurs;                    // one of our used ships stands at Starbase's towers or on the ground beside them
        public int towers = -1;                  // free towers at Starbase, -1 unknown
        public bool due;                         // a calculated booster is on its way to Starbase
    }

    public class Bot
    {
        public const string Starbase = "Starbase", Johnson = "LaunchPad";      // KSP's names for the two pads
        public const double Enough = 5;          // t: a ship with less room than this counts as full
        const int MostTries = 3, MostFlights = 60;
        public const double Settle = 3, Look = 15;     // s of the player's time: from the end of time warp to undocking; to look at a ship that is home
        const double Patience = 90;              // s of the player's time before the bot says that something doesn't start

        public readonly List<Step> steps = new List<Step>();
        public readonly List<Flight> flights = new List<Flight>();      // the ones that are not finished
        public readonly List<uint> used = new List<uint>();            // the tankers it launched: these it may recover once they are home
        public readonly List<uint> launches = new List<uint>();        // KSP's numbers of its launches, which a booster keeps too
        public int busy = -1, total;             // which of them it is working on; ships launched so far
        public double expect = 100, delivered;   // t: what the next tanker should bring, and all so far
        public bool on;
        public string why = "", say = "";
        double since = -1, asked = -99, railed = -99, home = -1;
        Stage last;
        int lastBusy = -1;

        public Flight Now { get { return busy >= 0 && busy < flights.Count ? flights[busy] : null; } }
        public Step StepOf(Flight f) { return steps[f.step]; }
        public bool Finished { get { return flights.Count == 0 && !steps.Exists(s => !s.done); } }

        public void Start() { on = true; why = ""; since = -1; asked = -99; }
        public void Pause(string reason) { on = false; why = reason; }

        /// What to do now. Called about twice a second.
        public Act Next(Seen s)
        {
            if (!on || !s.steady) return Act.None;
            Flight f = Now;
            if (f == null) return Choose(s) == null ? End(s) : Act.None;      // what was seen didn't belong to this flight yet: look again first
            if (since < 0 || f.stage != last || busy != lastBusy) Mark(f, s);
            if (s.packed) railed = s.real;
            if (f.stage > Stage.Pad && f.stage < Stage.Done && !s.alive) return Lost(f);
            if (s.hands && s.active) return Stop("You took over. The ship is yours; press Carry on when the bot may go on.");
            return Stages(f, s);
        }
        Act Stages(Flight f, Seen s)
        {
            switch (f.stage)
            {
                case Stage.Ready: return Ready(f, s);
                case Stage.Pad: return Pad(f, s);
                case Stage.Climb: return Climb(f, s);
                case Stage.Orbit: return Orbit(f, s);
                case Stage.Meet: return Meet(f, s);
                case Stage.Pump: return Pump(f, s);
                case Stage.Leave: return Leave(f, s);
                case Stage.Home: return Home(f, s);
                default: return Close(f);
            }
        }

        void Mark(Flight f, Seen s)
        {
            last = f.stage;
            lastBusy = busy;
            since = s.real;
            asked = -99;
            home = -1;
        }
        double Waited(Seen s) { return s.real - since; }
        // presses a button once every few seconds at most, so a slow answer isn't taken for no answer
        Act Ask(Act a, Seen s, double gap = 6)
        {
            if (s.real - asked < gap) return Act.None;
            asked = s.real;
            return a;
        }
        Act Stop(string reason) { Pause(reason); return Act.None; }
        Act Lost(Flight f)
        {
            string ship = f.craft;
            flights.Remove(f);
            busy = -1;
            return Stop(ship + " is gone. The mission is paused; look at what happened before you carry on.");
        }

        // ---------------------------------------------------------------- which flight
        /// A ship that waits in orbit goes on first; otherwise the next one is launched.
        Flight Choose(Seen s)
        {
            if (flights.Count == 0 && NextStep() == null) return null;
            if (flights.Count == 0) Add(s);
            busy = flights.Count == 0 ? -1 : 0;
            return Now;
        }
        Step NextStep()
        {
            foreach (Step p in steps) if (!p.done) return p;
            return null;
        }
        void Add(Seen s)
        {
            Step p = NextStep();
            if (p == null) return;
            flights.Add(new Flight { step = steps.IndexOf(p), craft = p.craft, site = Site(p) });
        }
        static string Site(Step p)
        {
            if (p.sites == Sites.Turns) return p.flown % 2 == 0 ? Starbase : Johnson;
            return p.sites == Sites.Starbase ? Starbase : Johnson;
        }
        Act End(Seen s)
        {
            on = false;
            why = "";
            say = "The mission plan is done.";
            return Act.None;
        }
        /// Worth sending one more tanker while this one is still in orbit?
        bool Another(Flight f, Seen s)
        {
            Step p = StepOf(f);
            if (p.kind != Kind.Fill || p.sites != Sites.Turns || flights.Count > 1 || s.room < 0) return false;
            return s.room - expect > Enough && total < MostFlights;
        }

        // ---------------------------------------------------------------- on the ground
        Act Ready(Flight f, Seen s)
        {
            Step p = StepOf(f);
            if (p.kind != Kind.First && !s.target) return Stop("The ship to fly to, " + p.targetName + ", isn't there any more.");
            if (p.kind == Kind.Fill && s.room >= 0 && s.room <= Enough && flights.Count == 1) return Full(f, p);
            if (total >= MostFlights) return Stop("That is " + MostFlights + " launches. Check the plan before you carry on.");
            if (s.flightScene) return Out(s);
            if (!s.center) return Act.None;
            say = "Next: " + f.craft + " from " + Pretty(f.site);
            if (s.padOther) return Stop("Something else stands on the pad at " + Pretty(f.site) + ". Recover it, then carry on.");
            if (s.coming > s.now - 2) return Ask(Act.WarpCenter, s, 10);
            if (s.padOurs || s.yardOurs) return Ask(Act.ClearPad, s);
            f.stage = Stage.Pad;
            f.ship = 0;
            total++;
            p.flown++;
            return Act.Launch;
        }
        Act Out(Seen s)
        {
            say = "Going to the space center for the next launch";
            if (s.canLeave && !s.booster) return Ask(Act.ToCenter, s, 20);
            return Waited(s) > Patience * 10 ? Stop("KSP doesn't let the bot leave this ship now.") : Act.None;
        }
        Act Full(Flight f, Step p)
        {
            p.done = true;
            flights.Remove(f);
            busy = -1;
            say = p.targetName + " is full";
            return Act.None;
        }
        public static string Pretty(string site) { return site == Johnson ? "Johnson" : site; }

        /// Does this one launch without a crew?
        public bool Empty(Flight f, Sort ship)
        {
            if (StepOf(f).kind == Kind.Fill) return true;
            return ship == Sort.Lander && steps.Exists(p => p.kind == Kind.Visit && p.after == f.step);
        }

        /// The rocket that KSP put on the pad for this flight.
        public void OnPad(uint ship, uint launch)
        {
            Flight f = Now;
            if (f == null || f.stage != Stage.Pad || f.ship != 0) return;
            f.ship = ship;
            Launched(launch);
            if (StepOf(f).kind == Kind.Fill) used.Add(ship);
        }

        public void Launched(uint launch) { if (launch != 0 && !launches.Contains(launch)) launches.Add(launch); }

        Act Pad(Flight f, Seen s)
        {
            if (!s.flightScene) return Waited(s) > Patience ? Stop("The launch didn't start. Is the rocket file still there?") : Act.None;
            if (!s.alive) return Waited(s) > Patience ? Stop("The rocket didn't appear on the pad.") : Act.None;
            if (!s.pad)
            {
                f.stage = Stage.Climb;
                f.lifted = s.now;
                return Act.None;
            }
            if (StepOf(f).kind == Kind.First) return Free(f, s);
            if (double.IsNaN(s.window))
            {
                say = "Working out the launch window";
                return Waited(s) > Patience ? Stop("No launch window from " + Pretty(f.site) + " to that ship.") : Ask(Act.Arm, s, 5);
            }
            double left = s.window - s.now;
            say = "Launch from " + Pretty(f.site) + " in " + Long(left);
            if (left > 60 && s.pilot && !s.packed) return Ask(Act.Skip, s, 8);
            return s.packed ? Act.None : Ask(Act.Arm, s, 2);
        }

        /// The first ship has nobody to meet, so it needs no window.
        Act Free(Flight f, Seen s)
        {
            say = f.craft + " lifts off from " + Pretty(f.site);
            if (!s.pilot) return Waited(s) > Patience ? Stop("The autopilot doesn't take this rocket.") : Ask(Act.Arm, s, 5);
            return Waited(s) < 10 ? Act.None : Ask(Act.LiftOff, s, 15);
        }

        // ---------------------------------------------------------------- up
        Act Climb(Flight f, Seen s)
        {
            say = "Climbing";
            if (s.orbit && !s.pilot)
            {
                f.stage = Stage.Orbit;
                return Act.None;
            }
            if (s.pilot || Waited(s) < 5) return Act.None;
            return s.pad ? Act.None : Took(s);
        }
        Act Took(Seen s) { return Stop(s.dropped != "" ? s.dropped : "The autopilot is off. The ship is yours."); }

        Act Orbit(Flight f, Seen s)
        {
            say = "In orbit";
            if (s.active && s.booster) { say = "In orbit, waiting for Super Heavy to get home"; return Act.None; }
            if (StepOf(f).kind == Kind.First) return Up(f);
            if (Another(f, s) && s.active)
            {
                Add(s);
                busy = flights.Count - 1;
                return Act.None;
            }
            f.stage = Stage.Meet;
            busy = 0;      // with two ships up, the one that came first docks first
            return Act.None;
        }

        Act Up(Flight f)
        {
            int i = f.step;
            foreach (Step p in steps) if (p.after == i) p.target = f.ship;
            steps[i].done = true;
            f.stage = Stage.Done;
            return Act.None;
        }

        Act Meet(Flight f, Seen s)
        {
            if (!s.active) return Ask(Act.Focus, s, 20);
            if (!s.target) return Stop("The ship to dock with isn't there any more.");
            if (s.joined) return Arrived(f);
            say = "Flying to " + StepOf(f).targetName;
            if (s.docking) return Act.None;
            if (s.packed || Waited(s) < 3 || s.real - asked < 6) return Act.None;
            if (f.tries >= MostTries) return Stop("Docking didn't work in " + MostTries + " tries. The ship is yours.");
            f.tries++;
            return Ask(Act.Dock, s);
        }
        Act Arrived(Flight f)
        {
            f.tries = 0;
            Step p = StepOf(f);
            if (p.kind == Kind.Fill)
            {
                f.stage = Stage.Pump;
                return Act.None;
            }
            p.done = true;
            f.stage = Stage.Done;
            return Act.None;
        }

        // ---------------------------------------------------------------- fuel
        Act Pump(Flight f, Seen s)
        {
            if (!s.active) return Ask(Act.Focus, s, 20);
            if (!s.joined) return Stop("The ships came apart during refueling.");
            f.given = s.moved;
            if (s.sending)
            {
                f.sent = true;
                say = "Refueling, " + s.moved.ToString("F0") + " t so far";
                return Act.None;
            }
            if (!f.sent && s.canSend > .1) return s.packed ? Act.None : Ask(Act.Send, s);
            if (!f.sent && Waited(s) < 8) return Act.None;      // KSP needs a moment to find the other port
            say = "Refueling done";
            f.stage = Stage.Leave;
            if (f.sent) Count(f);
            return Act.None;
        }
        void Count(Flight f)
        {
            delivered += f.given;
            if (f.given > 1) expect = f.given;
        }
        Act Leave(Flight f, Seen s)
        {
            if (s.joined) return s.real - railed < Settle ? Act.None : Tries(f, Act.Undock, s, "Undocking didn't work. Undock by hand, then carry on.");
            if (!s.active) return Ask(Act.Focus, s, 10);
            if (!s.target) return Vanished(f);
            say = "Backing away";
            if (s.docking || s.leaving || s.near || Waited(s) < 4) return Act.None;
            f.stage = Stage.Home;
            f.tries = 0;
            return Act.None;
        }
        Act Vanished(Flight f)
        {
            return Stop(StepOf(f).targetName + " disappeared after undocking. Load the autosave from before docking.");
        }
        Act Tries(Flight f, Act a, Seen s, string failed, double gap = 6)
        {
            if (s.real - asked < gap) return Act.None;
            if (f.tries >= MostTries) return Stop(failed);
            f.tries++;
            return Ask(a, s, gap);
        }

        // ---------------------------------------------------------------- back
        Act Home(Flight f, Seen s)
        {
            if (s.center && s.yardOurs) return Ask(Act.ClearPad, s);
            if (!s.active) return Ask(Act.Focus, s, 20);
            if (s.down) return Landed(f, s);
            say = "Flying home";
            if (s.pilot || s.docking || s.leaving) return Act.None;
            if (!s.orbit) return Took(s);
            if (!s.target) return Vanished(f);
            if (s.towers == 0) return MakeRoom(s);
            return s.packed ? Act.None : Tries(f, Act.FlyHome, s, "Fly home didn't start. The HUD says why.", 30);
        }
        /// A moment to look at the ship in the arms before the game goes on to the next one.
        Act Landed(Flight f, Seen s)
        {
            if (home < 0) home = s.real;
            say = "Home. The next ship goes on in " + Math.Max(0, Look - (s.real - home)).ToString("F0") + " s";
            if (s.real - home >= Look) f.stage = Stage.Done;
            return Act.None;
        }
        /// Both towers are taken: the tanker stays in orbit until the bot's own ships there are recovered.
        Act MakeRoom(Seen s)
        {
            say = "Making room at the towers first";
            if (s.yardOurs) return s.canLeave && !s.packed ? Ask(Act.ToCenter, s, 20) : Act.None;
            return s.due ? Act.None : Stop("Both towers at Starbase are taken by ships that aren't the bot's. Recover one, then carry on.");
        }
        Act Close(Flight f)
        {
            flights.Remove(f);
            busy = -1;
            return Act.None;
        }

        // ---------------------------------------------------------------- kept in the save
        static string N(double d) { return d.ToString("R", CultureInfo.InvariantCulture); }
        static string Q(string t) { return Uri.EscapeDataString(t ?? ""); }
        static double D(string t) { return double.Parse(t, CultureInfo.InvariantCulture); }

        /// The whole mission as lines of text, for KSP's save file.
        public List<string> Write()
        {
            var o = new List<string> { string.Join("|", new[] { "bot", N(busy), N(total), N(expect), N(delivered), on ? "1" : "0", Q(why), Q(say) }) };
            foreach (uint k in used) o.Add("used|" + N(k));
            foreach (uint k in launches) o.Add("launch|" + N(k));
            foreach (Step p in steps)
            {
                string[] q = { "step", p.kind.ToString(), p.sites.ToString(), Q(p.craft), Q(p.targetName),
                    N(p.after), N(p.target), N(p.flown), p.done ? "1" : "0" };
                o.Add(string.Join("|", q));
            }
            foreach (Flight f in flights)
            {
                string[] q = { "flight", N(f.step), N(f.tries), Q(f.craft), Q(f.site), N(f.ship),
                    f.stage.ToString(), f.sent ? "1" : "0", N(f.lifted), N(f.given) };
                o.Add(string.Join("|", q));
            }
            return o;
        }
        public static Bot Read(IEnumerable<string> lines)
        {
            var b = new Bot();
            foreach (string line in lines)
            {
                string[] q = line.Split('|');
                if (q[0] == "bot") b.Head(q);
                if (q[0] == "used") b.used.Add((uint)D(q[1]));
                if (q[0] == "launch") b.launches.Add((uint)D(q[1]));
                if (q[0] == "step") b.steps.Add(ReadStep(q));
                if (q[0] == "flight") b.flights.Add(ReadFlight(q));
            }
            return b;
        }
        void Head(string[] q)
        {
            busy = (int)D(q[1]);
            total = (int)D(q[2]);
            expect = D(q[3]);
            delivered = D(q[4]);
            on = q[5] == "1";
            why = Uri.UnescapeDataString(q[6]);
            say = Uri.UnescapeDataString(q[7]);
        }
        static Step ReadStep(string[] q)
        {
            return new Step
            {
                kind = (Kind)Enum.Parse(typeof(Kind), q[1]), sites = (Sites)Enum.Parse(typeof(Sites), q[2]),
                craft = Uri.UnescapeDataString(q[3]), targetName = Uri.UnescapeDataString(q[4]),
                after = (int)D(q[5]), target = (uint)D(q[6]), flown = (int)D(q[7]), done = q[8] == "1"
            };
        }
        static Flight ReadFlight(string[] q)
        {
            return new Flight
            {
                step = (int)D(q[1]), tries = (int)D(q[2]), craft = Uri.UnescapeDataString(q[3]), site = Uri.UnescapeDataString(q[4]),
                ship = (uint)D(q[5]), stage = (Stage)Enum.Parse(typeof(Stage), q[6]), sent = q[7] == "1", lifted = D(q[8]), given = D(q[9])
            };
        }

        public static string Long(double s)
        {
            if (s < 90) return Math.Max(0, s).ToString("F0") + " s";
            return s < 5400 ? (s / 60).ToString("F0") + " min" : (s / 3600).ToString("F1") + " h";
        }
    }
}
