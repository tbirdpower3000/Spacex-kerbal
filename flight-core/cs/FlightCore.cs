// Calls the flight sums written in Rust (../src). Plain maths, no KSP.
// The library is a file of its own, loaded by hand, so a missing or wrong one is noticed here and not in the middle of a flight.
// Until the library has answered a question with a known answer, and whenever it can't be used, the C# sums we have always used do the work.
// Any number of threads may call at the same time: the library keeps nothing between calls, and nothing here changes after Open.
using System;
using System.IO;
using System.Runtime.InteropServices;
using StarshipRefuel;
using Conic = StarshipTrip.Conic;

namespace StarshipCore
{
    public static class FlightCore
    {
        const int Shape = 1; // the same number as SHAPE in door.rs

        /// A ship's place and speed, laid out as State in coast.rs.
        [StructLayout(LayoutKind.Sequential)]
        public struct Place
        {
            public V3 r, v; // m, m/s
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Corners
        {
            public V3 start, end, about;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Speeds
        {
            public V3 start, end;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int ShapeCall();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int CoastCall(double mu, ref Place from, double t, ref Place to);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int LambertCall(double mu, ref Corners places, double t, uint turns, int big, ref Speeds v);

        static CoastCall coast;
        static LambertCall lambert;

        /// Whether the Rust sums are in use. If not, Why says what was wrong and the C# sums work instead.
        public static bool On { get; private set; }
        public static string Why { get; private set; }

        /// Loads the library once, before any flight. Never throws.
        public static bool Open(string file)
        {
            On = false;
            Why = "not loaded";
            try
            {
                Why = Load(file);
            }
            catch (Exception e)
            {
                Why = e.GetType().Name + ": " + e.Message;
            }
            On = Why == "";
            return On;
        }

        public static void Close()
        {
            On = false;
            Why = "switched off";
        }

        static string Load(string file)
        {
            if (!File.Exists(file))
                return "no such file: " + Path.GetFileName(file);
            IntPtr library = Native.Load(Path.GetFullPath(file));
            if (library == IntPtr.Zero)
                return "the computer could not load " + Path.GetFileName(file);
            var shape = Native.Find<ShapeCall>(library, "flight_core_shape");
            if (shape == null || shape() != Shape)
                return "another version of the library";
            coast = Native.Find<CoastCall>(library, "flight_core_coast");
            lambert = Native.Find<LambertCall>(library, "flight_core_lambert");
            if (coast == null || lambert == null)
                return "the library lacks a sum";
            return Known() ? "" : "the library gave a wrong answer to a known question";
        }

        /// A round orbit 7,000 km from the Earth's middle: a quarter turn on, the ship is a quarter turn on.
        static bool Known()
        {
            const double mu = 3.986004418e14, r = 7e6;
            double v = Math.Sqrt(mu / r), quarter = Math.PI / 2 * r / v;
            var from = new Place { r = new V3(r, 0, 0), v = new V3(0, v, 0) };
            var to = new Place();
            if (coast(mu, ref from, quarter, ref to) != 0 || (to.r - new V3(0, r, 0)).Mag > .01)
                return false;
            var at = new Corners { start = from.r, end = to.r, about = new V3(0, 0, 1) };
            var speeds = new Speeds();
            return lambert(mu, ref at, quarter, 0, 0, ref speeds) == 0 && (speeds.start - from.v).Mag < 1e-5;
        }

        /// Where a coasting ship is t seconds on. False: no answer that can be trusted, and r and v stay as they were.
        public static bool Coast(double mu, ref V3 r, ref V3 v, double t)
        {
            if (!On)
                return OldCoast(mu, ref r, ref v, t);
            var from = new Place { r = r, v = v };
            var to = new Place();
            if (coast(mu, ref from, t, ref to) != 0)
                return false;
            r = to.r;
            v = to.v;
            return true;
        }

        static bool OldCoast(double mu, ref V3 r, ref V3 v, double t)
        {
            V3 p = r, q = v;
            Conic.Coast(mu, ref p, ref q, t);
            if (!Number(p) || !Number(q))
                return false;
            r = p;
            v = q;
            return true;
        }

        /// The speeds needed to go from r1 to r2 in t seconds, turning about h, with so many full turns (see Orbits.Lambert).
        public static bool Lambert(double mu, V3 r1, V3 r2, double t, V3 h, int turns, bool big, out V3 v1, out V3 v2)
        {
            v1 = v2 = new V3(0, 0, 0);
            if (turns < 0)
                return false;
            if (!On)
                return Orbits.Lambert(mu, r1, r2, t, h, turns, big, out v1, out v2) && Number(v1) && Number(v2);
            var at = new Corners { start = r1, end = r2, about = h };
            var speeds = new Speeds();
            if (lambert(mu, ref at, t, (uint)turns, big ? 1 : 0, ref speeds) != 0)
                return false;
            v1 = speeds.start;
            v2 = speeds.end;
            return true;
        }

        public static bool Number(V3 a)
        {
            double sum = a.x + a.y + a.z;
            return !double.IsNaN(sum) && !double.IsInfinity(sum);
        }
    }

    /// Asks Windows, or Linux for our tests, to load a library and find a function in it.
    static class Native
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string file);

        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
        static extern IntPtr GetProcAddress(IntPtr library, string name);

        [DllImport("libdl.so.2")]
        static extern IntPtr dlopen(string file, int how);

        [DllImport("libdl.so.2")]
        static extern IntPtr dlsym(IntPtr library, string name);

        static bool Windows
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        public static IntPtr Load(string file)
        {
            return Windows ? LoadLibraryW(file) : dlopen(file, 2);
        }

        /// Null when the library has no such function.
        public static T Find<T>(IntPtr library, string name)
            where T : class
        {
            IntPtr at = Windows ? GetProcAddress(library, name) : dlsym(library, name);
            return at == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(at, typeof(T)) as T;
        }
    }
}
