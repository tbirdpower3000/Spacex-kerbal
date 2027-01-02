// The finer gravity of the real Earth and Moon, to degree and order 10: where they are a little heavier or lighter than a smooth flattened ball.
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

        static readonly double[] Earth =
        {
            -0.00048416537, 0, -1.8698764e-10, 1.1952801e-09, 2.4391435e-06, -1.4001668e-06, 9.5725417e-07, 0, 2.0299888e-06, 2.4851316e-07,
            9.0462777e-07, -6.1902594e-07, 7.2107266e-07, 1.4143563e-06, 5.3987386e-07, 0, -5.3632162e-07, -4.7344027e-07, 3.5069411e-07, 6.6267157e-07,
            9.907718e-07, -2.0092837e-07, -1.885608e-07, 3.0885317e-07, 6.8532348e-08, 0, -6.2101213e-08, -9.4422613e-08, 6.524383e-07, -3.2334961e-07,
            -4.5195541e-07, -2.1484719e-07, -2.9530165e-07, 4.9665888e-08, 1.7497198e-07, -6.6938428e-07, -1.4995799e-07, 0, -7.6087938e-08, 2.6289055e-08,
            4.8173244e-08, -3.737282e-07, 5.7173099e-08, 9.0269452e-09, -8.6214266e-08, -4.7140815e-07, -2.6713333e-07, -5.3648843e-07, 9.6761612e-09, -2.3719201e-07,
            9.0978937e-08, 0, 2.7987291e-07, 9.5433691e-08, 3.2974382e-07, 9.306676e-08, 2.5039866e-07, -2.1719861e-07, -2.7511436e-07, -1.2380039e-07,
            1.9376551e-09, 1.7737772e-08, -3.5885686e-07, 1.5178982e-07, 1.0918515e-09, 2.4441571e-08, 4.9671167e-08, 0, 2.3342205e-08, 5.9006049e-08,
            8.0297872e-08, 6.5417543e-08, -1.9187776e-08, -8.6345445e-08, -2.4460011e-07, 7.0023302e-08, -2.553524e-08, 8.9146216e-08, -6.5736161e-08, 3.0923846e-07,
            6.7281158e-08, 7.4744047e-08, -1.2409249e-07, 1.2053317e-07, 2.767143e-08, 0, 1.433875e-07, 2.1683495e-08, 2.2228832e-08, -3.2219665e-08,
            -1.608115e-07, -7.4228741e-08, -9.0017923e-09, 1.9466678e-08, -1.6616509e-08, -5.4111319e-08, 6.2694194e-08, 2.2290353e-07, -1.1836632e-07, -9.6515267e-08,
            1.8843602e-07, -3.0856622e-09, -4.7747539e-08, 9.6641285e-08, 5.2622249e-08, 0, 8.3511578e-08, -1.3131433e-07, -9.4241388e-08, -5.1579166e-08,
            -6.8989505e-09, -1.5376883e-07, -8.4076455e-08, -7.9280626e-08, -4.9339594e-08, -5.0537022e-08, -3.7588524e-08, -7.9566705e-08, 8.1146054e-09, -3.3662964e-09,
            4.0492798e-08, -9.1870598e-08, 1.2549133e-07, -3.7651622e-08, 1.0053863e-07, -2.4014845e-08,
        };

        static readonly double[] Moon =
        {
            -9.0890181e-05, 0, -2.7220324e-09, -7.5751829e-10, 3.4635499e-05, 1.6729491e-08, -3.2035914e-06, 0, 2.632744e-05, 5.4643631e-06,
            1.4188179e-05, 4.8920365e-06, 1.2286059e-05, -1.7854481e-06, 3.1973096e-06, 0, -5.9966018e-06, 1.6619345e-06, -7.0818069e-06, -6.7836272e-06,
            -1.3622983e-06, -1.3443472e-05, -6.0257787e-06, 3.9396372e-06, -2.1570382e-07, 0, -1.0191957e-06, -4.1092542e-06, 4.3766081e-06, 1.0840998e-06,
            4.4977679e-07, 8.7008412e-06, 2.7834241e-06, 5.9388024e-08, 3.1196259e-06, -2.7609663e-06, 3.7657806e-06, 0, 1.5319844e-06, -2.5766006e-06,
            -4.3522181e-06, -2.187448e-06, -3.2700516e-06, -3.469143e-06, 3.6978219e-07, -4.0688107e-06, 1.4044746e-06, -1.0331702e-05, -4.7043011e-06, 7.2360088e-06,
            5.6222118e-06, 0, 7.5522592e-06, -1.2965222e-07, -6.6319484e-07, 2.3847891e-06, 5.826788e-07, 2.3557723e-06, -9.2662653e-07, 7.9157365e-07,
            -2.719478e-07, 1.1268779e-06, -9.9288572e-07, 1.1079549e-06, -1.7884661e-06, -1.6165071e-06, 2.3464997e-06, 0, -6.0889812e-08, 1.1125449e-06,
            2.9947779e-06, 1.9258325e-06, -1.8800122e-06, 9.5358255e-07, 3.3735197e-06, -4.5605654e-07, -1.1252727e-06, 2.925715e-06, -1.5433014e-06, -2.2481843e-06,
            -1.5914652e-06, 3.222091e-06, -2.5306973e-06, 2.14062e-06, -3.5550338e-06, 0, 1.9804257e-06, 7.896372e-08, 1.9910283e-06, -1.4492211e-06,
            -2.0186212e-06, 2.2340574e-06, -1.8959344e-06, -1.3850645e-06, -1.4845691e-06, -3.6993243e-06, -2.2781999e-06, -3.0715273e-06, -4.066701e-06, 1.112438e-07,
            -1.2417922e-06, -2.1289754e-06, -8.9729267e-07, 2.4579733e-06, -9.3114073e-07, 0, 8.160653e-07, -9.8725427e-07, 2.4116168e-07, -2.6937311e-07,
            3.965614e-07, 7.6448205e-07, -3.5712896e-06, 1.5451329e-06, 7.2589515e-07, -3.686516e-07, -1.9594964e-07, -1.8190404e-06, -3.8384661e-06, -8.0529024e-07,
            -3.411018e-06, 2.5825342e-06, -4.7857831e-06, -1.2252439e-07, 9.238929e-07, -1.7021286e-06,
        };
    }
}
