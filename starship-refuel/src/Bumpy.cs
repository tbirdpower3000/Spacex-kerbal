// The real Earth's gravity for the test flights, as a game with Principia has it: flattened (J2) and with the next two bumps (J3, J4), which the
// guidance isn't told of. Plain maths, no KSP. Figures: EGM2008, as in starship-trip/src/Truth.cs.
using System;
using StarshipRefuel;

static class Bumpy
{
    const double J2 = 1.08262668e-3, J3 = -2.5324e-6, J4 = -1.6199e-6, Equator = 6378136.3;
    const double Step = 25; // s
    public static bool On; // the test flies round this Earth
    public static bool Blind; // and the guidance takes it for a ball, as the older builds do

    /// "flat" or "blind" among the arguments.
    public static void Read(string[] a)
    {
        Blind = Array.IndexOf(a, "blind") >= 0;
        On = Blind || Array.IndexOf(a, "flat") >= 0;
    }

    /// What the guidance is told.
    public static Oblate Told(double mu)
    {
        return On && !Blind ? new Oblate(J2, mu, Equator, new V3(0, 0, 1)) : new Oblate();
    }

    static V3 Pull(double mu, V3 r)
    {
        double d = r.Mag, k = mu / (d * d), e = Equator / d, s = r.z / d, s2 = s * s;
        double two = k * J2 * e * e, three = k * J3 * e * e * e, four = k * J4 * e * e * e * e;
        double up = two * 1.5 * (5 * s2 - 1) + three * (4 * (2.5 * s2 * s - 1.5 * s) + s * (7.5 * s2 - 1.5))
            + four * (5 * (35 * s2 * s2 - 30 * s2 + 3) / 8 + s * (17.5 * s2 * s - 7.5 * s));
        double north = two * 3 * s + three * (7.5 * s2 - 1.5) + four * (17.5 * s2 * s - 7.5 * s);
        return r * (up / d) - new V3(0, 0, 1) * north;
    }

    public static void Coast(double mu, ref V3 r, ref V3 v, double t)
    {
        int n = On ? (int)Math.Ceiling(Math.Abs(t) / Step) : 0;
        if (n == 0)
            Orbits.Coast(mu, ref r, ref v, t);
        for (int i = 0; i < n; i++)
        {
            v = v + Pull(mu, r) * (t / n / 2);
            Orbits.Coast(mu, ref r, ref v, t / n);
            v = v + Pull(mu, r) * (t / n / 2);
        }
    }
}
