// The sums behind the accuracy panel. Plain C#, no KSP, so Check.cs can test it.
// Accuracy: how far the middle of the landings is from the target. Precision: how far the landings scatter round their own middle.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
namespace StarshipMeasure {
public class Landing {
    public string
        when = "",
        craft = "", role = "", world = "", end = "", target = "",
        pilot =
            ""; // end: caught, landed, splashed, lost, and for a loose piece fell or broke up.  target: tower, launch spot, landing spot, or empty
    public double lat = double.NaN, lon = double.NaN, height = double.NaN, past = double.NaN, right = double.NaN,
                  course = double.NaN; // where it came down; past the target (minus: short) and right of it, seen along its course from 30 km up
    public double t, east = double.NaN, north = double.NaN, down, side, lean, fuel;
    public int partsLost;
    public const string Head = "when,craft,role,world,end,target,pilot,t_s,east_m,north_m,down_ms,sideways_ms,lean_deg,fuel_t,parts_lost,lat,lon," +
                               "height_m,past_m,right_m,course_deg";
    public static string N(double v, string f) { return double.IsNaN(v) ? "" : v.ToString(f, CultureInfo.InvariantCulture); }
    static string Clean(string s) { return (s ?? "").Replace(',', ' ').Replace('\n', ' ').Replace('\r', ' '); }
    public override string ToString() {
        return string.Join(",", new[] { when,
                                        Clean(craft),
                                        role,
                                        Clean(world),
                                        end,
                                        target,
                                        pilot,
                                        N(t, "F1"),
                                        N(east, "F2"),
                                        N(north, "F2"),
                                        N(down, "F2"),
                                        N(side, "F2"),
                                        N(lean, "F1"),
                                        N(fuel, "F1"),
                                        partsLost.ToString(),
                                        N(lat, "F6"),
                                        N(lon, "F6"),
                                        N(height, "F1"),
                                        N(past, "F2"),
                                        N(right, "F2"),
                                        N(course, "F1") });
    }
    public static double D(string s) {
        double v;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
    }
    public static Landing Read(string line) {
        var c = line.Split(',');
        if (c.Length != 15 && c.Length != 21 || c[0] == "when")
            return null; // 15 is the list before places were kept
        var l = new Landing { when = c[0],     craft = c[1],    role = c[2],     world = c[3],    end = c[4],
                              target = c[5],   pilot = c[6],    t = D(c[7]),     east = D(c[8]),  north = D(c[9]),
                              down = D(c[10]), side = D(c[11]), lean = D(c[12]), fuel = D(c[13]), partsLost = (int)D(c[14]) };
        if (c.Length == 21) {
            l.lat = D(c[15]);
            l.lon = D(c[16]);
            l.height = D(c[17]);
            l.past = D(c[18]);
            l.right = D(c[19]);
            l.course = D(c[20]);
        }
        return l;
    }
    public bool Down {
        get { return end != "lost"; }
    }
    public bool Aimed {
        get { return target != "" && !double.IsNaN(east) && !double.IsNaN(north); }
    }
    public double Miss {
        get { return Math.Sqrt(east * east + north * north); }
    }
}
public class Group {
    public string role, world, target;
    public int tries, down;
    public double east, north, off = double.NaN, scatter = double.NaN, typical = double.NaN, speed = double.NaN, speedScatter = double.NaN;
    public int aimed;
    public static double Mean(ICollection<double> x) { return x.Count == 0 ? double.NaN : x.Sum() / x.Count; }
    public static double Sd(ICollection<double> x) {
        if (x.Count < 3)
            return double.NaN;
        double m = Mean(x);
        return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / (x.Count - 1));
    } // fewer than three say nothing about repeatability
    public static List<Group> All(IEnumerable<Landing> L) {
        var o = new List<Group>();
        foreach (var g in L.Where(l => l.role != "piece").GroupBy(l => l.role + "|" + l.world + "|" + l.target)) {
            var a = g.First();
            var d = g.Where(l => l.Down).ToList();
            var m = d.Where(l => l.Aimed).ToList();
            var r = new Group { role = a.role,
                                world = a.world,
                                target = a.target,
                                tries = g.Count(),
                                down = d.Count,
                                aimed = m.Count,
                                speed = Mean(d.Select(l => l.down).ToList()),
                                speedScatter = Sd(d.Select(l => l.down).ToList()) };
            if (m.Count > 0) {
                r.east = Mean(m.Select(l => l.east).ToList());
                r.north = Mean(m.Select(l => l.north).ToList());
                r.off = Math.Sqrt(r.east * r.east + r.north * r.north);
                r.typical = Mean(m.Select(l => l.Miss).ToList());
            }
            if (m.Count >= 3)
                r.scatter = Math.Sqrt(m.Sum(l => (l.east - r.east) * (l.east - r.east) + (l.north - r.north) * (l.north - r.north)) / (m.Count - 1));
            o.Add(r);
        }
        return o;
    }
}
/// A real flight to hold ours against: seconds, km/h, km. Gaps longer than 15 s give no answer.
public class Track {
    public readonly List<double> t = new List<double>(), v = new List<double>(), h = new List<double>();
    public static Dictionary<string, Track> Load(IEnumerable<string> lines) {
        var o = new Dictionary<string, Track>();
        foreach (var l in lines) {
            var c = l.Split(',');
            double a = Landing.D(c[0]);
            if (c.Length != 4 || double.IsNaN(a))
                continue;
            Track k;
            if (!o.TryGetValue(c[1], out k))
                o[c[1]] = k = new Track();
            k.t.Add(a);
            k.v.Add(Landing.D(c[2]));
            k.h.Add(Landing.D(c[3]));
        }
        return o;
    }
    public bool At(double x, out double speed, out double high) {
        speed = high = double.NaN;
        if (t.Count < 2 || x < t[0] || x > t[t.Count - 1])
            return false;
        int i = t.BinarySearch(x);
        if (i < 0)
            i = ~i;
        if (i == 0)
            i = 1;
        if (t[i] - t[i - 1] > 15)
            return false;
        double k = (x - t[i - 1]) / (t[i] - t[i - 1]);
        speed = v[i - 1] + k * (v[i] - v[i - 1]);
        high = h[i - 1] + k * (h[i] - h[i - 1]);
        return true;
    }
}
public static class Say {
    /// metres east and north of the target, on a round planet
    public static void Off(double lat, double lon, double lat0, double lon0, double radius, out double east, out double north) {
        double k = Math.PI / 180, d = (lon - lon0 + 540) % 360 - 180;
        if (d < -180)
            d += 360;
        north = (lat - lat0) * k * radius;
        east = d * k * radius * Math.Cos(lat0 * k);
    }
    /// the way it flew towards the target, in degrees from north, from where it was 30 km up
    public static double Course(double lat, double lon, double lat0, double lon0) {
        double k = Math.PI / 180, a = lat0 * k, b = lat * k, d = (lon - lon0) * k;
        return (Math.Atan2(Math.Sin(d) * Math.Cos(b), Math.Cos(a) * Math.Sin(b) - Math.Sin(a) * Math.Cos(b) * Math.Cos(d)) / k + 540) % 360;
    }
    public static void Along(double east, double north, double course, out double past, out double right) {
        double c = course * Math.PI / 180;
        past = east * Math.Sin(c) + north * Math.Cos(c);
        right = east * Math.Cos(c) - north * Math.Sin(c);
    }
    public static string Side(double past, double right) {
        return M(Math.Abs(past)) + (past < 0 ? " short, " : " long, ") + M(Math.Abs(right)) + (right < 0 ? " left" : " right");
    }
    public static string M(double m) {
        return double.IsNaN(m) ? "?"
               : m < 10        ? m.ToString("F1", CultureInfo.InvariantCulture) + " m"
               : m < 9950      ? m.ToString("F0", CultureInfo.InvariantCulture) + " m"
                               : (m / 1000).ToString("F1", CultureInfo.InvariantCulture) + " km";
    }
    public static string Way(double e, double n) {
        double a = (Math.Atan2(e, n) * 180 / Math.PI + 360) % 360;
        return new[] { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" }[(int)Math.Round(a / 45) % 8];
    }
    public static string Name(string role) {
        return role == "booster"  ? "Super Heavy"
               : role == "ship"   ? "Starship"
               : role == "lander" ? "Moon lander"
               : role == "jet"    ? "F-104"
               : role == "piece"  ? "Loose piece"
                                  : "Starship and Super Heavy";
    }
    /// Where the autopilot says Starship is going: a tower to be caught by, or a spot on the ground
    public static bool Spot(string l, out double lat, out double lon) {
        lat = lon = double.NaN;
        return (l.StartsWith("Starship's way home ends at ", StringComparison.Ordinal) ||
                l.StartsWith("Starship's landing spot: ", StringComparison.Ordinal)) &&
               Place(l, ',', out lat, out lon);
    }
    public static string SpotName(string l) {
        return l.StartsWith("Starship's way home ends at ", StringComparison.Ordinal) && !l.Contains("ends at the ground") ? "tower" : "landing spot";
    }
    /// The numbers in a line of the autopilot's own log, such as "...: -5.23;-79.54;148.2;..." or "...: 25.99, -97.15, 4.0 m"
    public static bool Place(string line, char split, out double lat, out double lon) {
        lat = lon = double.NaN;
        int i = line.LastIndexOf(": ", StringComparison.Ordinal);
        if (i < 0)
            return false;
        var c = line.Substring(i + 2).Split(split);
        if (c.Length < 3)
            return false;
        lat = Landing.D(c[0]);
        lon = Landing.D(c[1]);
        return !double.IsNaN(lat) && !double.IsNaN(lon) && Math.Abs(lat) <= 90;
    }
}
/// The text of the notes, apart from the game so that Check.cs can try it.
public static class NoteText {
    public static string Line(double t, double ut, string what, string value) {
        string clean = value.Replace('"', '\'').Replace('\r', ' ').Replace('\n', ' ');
        return Landing.N(t, "F2") + "," + Landing.N(ut, "F2") + "," + what + "," + (clean.Contains(",") ? "\"" + clean + "\"" : clean);
    }
    public static string Broke(string line) {
        const string saved = "broken in this save: ";
        if (line.StartsWith(saved, StringComparison.Ordinal))
            return line.Substring(saved.Length);
        int on = line.IndexOf(" on ", StringComparison.Ordinal);
        return line.StartsWith("broke ", StringComparison.Ordinal) && on > 6 ? line.Substring(6, on - 6) : null;
    }
}
/// When a recording starts, gets a row and ends, apart from the game so that Check.cs can try it. A craft that breaks up can give no row for a
/// moment, or for good: that costs rows, never a new file, and it is tried twice a second, not at every frame.
public class Takes {
    public const int Limit = 20; // rows in a row that fail before a craft is given up, about 10 s
    public const float Apart = 5; // s between two files of the same craft
    readonly Dictionary<Guid, float> began = new Dictionary<Guid, float>();
    readonly HashSet<Guid> spent = new HashSet<Guid>();
    Guid craft;
    double row;
    float clock = float.MinValue;
    int faults;
    public bool Open { get; private set; }
    /// The open file is another craft's, or the game went back in time.
    public bool Ends(Guid v, double now) { return Open && (v != craft || now < row); }
    public bool Due(Guid v, double now, float real, bool quiet) {
        if (v != craft) {
            craft = v;
            faults = 0;
            clock = float.MinValue;
        }
        if (spent.Contains(v))
            return false;
        float was;
        if (!Open)
            return (faults == 0 || real - clock >= .5f) && (!began.TryGetValue(v, out was) || real - was >= Apart);
        return now - row >= (quiet ? 10 : .5) && real - clock >= .2f;
    }
    public void Began(float real) {
        Open = true;
        began[craft] = real;
    }
    public void Wrote(double now, float real) {
        row = now;
        clock = real;
        faults = 0;
    }
    /// A row failed. True when this craft is given up.
    public bool Failed(double now, float real) {
        row = now;
        clock = real;
        if (++faults < Limit)
            return false;
        spent.Add(craft);
        return true;
    }
    public bool First { get { return faults == 1; } }
    public void Ended() { Open = false; }
    /// Another scene, or the same one again: every craft gets a new chance.
    public void Clear() {
        Open = false;
        faults = 0;
        clock = float.MinValue;
        began.Clear();
        spent.Clear();
    }
}
}
