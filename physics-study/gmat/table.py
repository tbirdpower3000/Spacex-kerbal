"""Makes Lumps.cs from the gravity files that come with GMAT.   GMAT=<its folder> python3 table.py"""
import os
import pathlib
G = pathlib.Path(os.environ.get('GMAT', '/opt/GMAT/R2026a')) / 'data/gravity'
def get(f,n=10):
    o=[]
    for l in open(G / f):
        if l.startswith('RECOEF'):
            a,b=int(l[6:11]),int(l[11:14])
            if a<=n:
                c=float(l[17:38]);t=l[38:59].strip();o+=[c,float(t) if t and b else 0.]
    return o
def cs(name,f):
    o=get(f);assert len(o)==2*63,len(o)
    L=[', '.join('%.8g'%x for x in o[i:i+10]) for i in range(0,len(o),10)]
    return '        static readonly double[] '+name+' =\n        {\n            '+',\n            '.join(L)+',\n        };\n'
src='''// The finer gravity of the real Earth and Moon, to degree and order 10: where they are a little heavier or lighter than a smooth flattened ball.
// For the test sky (Truth.cs). Two flights in a game with Principia show that it pulls like this: physics-study/gmat.
// Figures: EGM96 (NASA and NIMA, 1998) and LP165P (JPL, 2000), fully normalized, a cosine and a sine figure for each degree and order, from 2, 0 on.
// Metres, seconds. Plain maths, no KSP. Made by physics-study/gmat/table.py.
using System;
using StarshipRefuel;

namespace StarshipTrip
{
    public class Lumps
    {
        const int Most = 10; // the highest degree
        const int Side = Most + 2; // degrees 0 to 11: the pull needs one more
        readonly double mu, radius; // m3/s2 and m, as the figures go with
        readonly double[] c = new double[Side * Side], s = new double[Side * Side];

        Lumps(double mu, double radius, double[] figures)
        {
            this.mu = mu;
            this.radius = radius;
            int i = 0;
            for (int n = 2; n <= Most; n++)
                for (int m = 0; m <= n; m++)
                {
                    double size = (m == 0 ? 1 : 2) * (2 * n + 1);
                    for (int k = n - m + 1; k <= n + m; k++)
                        size /= k;
                    size = Math.Sqrt(size);
                    c[n * Side + m] = figures[i++] * size;
                    s[n * Side + m] = figures[i++] * size;
                }
        }

        public static Lumps OfEarth()
        {
            return new Lumps(3.986004415e14, 6378136.3, Earth);
        }

        public static Lumps OfMoon()
        {
            return new Lumps(4.902801056e12, 1738000, Moon);
        }

        /// What the lumps and the flattening add to the pull of a smooth ball, m/s2. All of it along the world's own axes: x to its zero of
        /// longitude, z to its north (Cunningham's way, as in Montenbruck and Gill, Satellite Orbits, 3.2).
        public V3 Pull(V3 r)
        {
            double d2 = V3.Dot(r, r), q = radius / d2, x = r.x * q, y = r.y * q, z = r.z * q, w = radius * q;
            double[] a = new double[Side * Side], b = new double[Side * Side];
            a[0] = radius / Math.Sqrt(d2);
            for (int m = 0; m < Side; m++)
            {
                if (m > 0)
                {
                    int o = (m - 1) * Side + m - 1;
                    a[m * Side + m] = (2 * m - 1) * (x * a[o] - y * b[o]);
                    b[m * Side + m] = (2 * m - 1) * (x * b[o] + y * a[o]);
                }
                for (int n = m + 1; n < Side; n++)
                {
                    double e = (2 * n - 1) * z / (n - m), f = n - m > 1 ? (n + m - 1) * w / (n - m) : 0;
                    int one = (n - 1) * Side + m, two = Math.Max(0, n - 2) * Side + m;
                    a[n * Side + m] = e * a[one] - f * a[two];
                    b[n * Side + m] = e * b[one] - f * b[two];
                }
            }
            V3 g = new V3(0, 0, 0);
            for (int n = 2; n <= Most; n++)
                for (int m = 0; m <= n; m++)
                    g = g + One(a, b, n, m);
            return g * (mu / (radius * radius));
        }

        V3 One(double[] a, double[] b, int n, int m)
        {
            double p = c[n * Side + m], q = s[n * Side + m];
            int i = (n + 1) * Side + m;
            double z = (n - m + 1) * (-p * a[i] - q * b[i]);
            if (m == 0)
                return new V3(-p * a[i + 1], -p * b[i + 1], z);
            double f = (n - m + 2) * (n - m + 1);
            double x = -p * a[i + 1] - q * b[i + 1] + f * (p * a[i - 1] + q * b[i - 1]);
            double y = -p * b[i + 1] + q * a[i + 1] + f * (-p * b[i - 1] + q * a[i - 1]);
            return new V3(x / 2, y / 2, z);
        }

'''
(pathlib.Path(__file__).parent / 'Lumps.cs').open('w').write(src+cs('Earth','earth/EGM96.cof')+'\n'+cs('Moon','luna/LP165P.cof')+'    }\n}\n')
