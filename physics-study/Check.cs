// Flies Artemis II's own coast past the Moon in NBody.cs and says how far it ends from where NASA found the ship, so the gravity of the test
// flights is checked against a real flight. Arguments: table (worlds.py <folder> artemis), then start and end: t x y z vx vy vz (s, km, km/s).
using System;
using StarshipRefuel;

namespace StarshipTrip
{
    static class Check
    {
        static State Read(string[] a, int i)
        {
            double[] x = new double[7];
            for (int k = 0; k < 7; k++)
                x[k] = double.Parse(a[i + k]);
            return new State { t = x[0], r = new V3(x[1], x[2], x[3]) * 1e3, v = new V3(x[4], x[5], x[6]) * 1e3 };
        }

        static int Main(string[] a)
        {
            NBody n = new NBody(a[0], true);
            State s = Read(a, 1), end = Read(a, 8);
            double miss = (n.After(s, end.t - s.t).r - end.r).Mag / 1e3;
            Console.WriteLine("{0:F1} km from the real ship after {1:F1} h", miss, (end.t - s.t) / 3600);
            return miss < 40 ? 0 : 1;
        }
    }
}
