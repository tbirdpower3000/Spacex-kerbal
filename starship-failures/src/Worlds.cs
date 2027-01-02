// The two planets the practice flights use, the same figures as the autopilot's own test flights (Sim.cs).
using System;
using StarshipAutopilot;

static class Worlds
{
    // The real Earth: height in km, pressure in kPa (US Standard Atmosphere), and the temperature of a warm day in K.
    static readonly double[] eh =
    {
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 14, 16, 18, 20, 24, 28, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100, 110,
        121.92, 140,
    };
    static readonly double[] ep =
    {
        101.325, 89.95, 79.7, 70.47, 62.16, 54.69, 47.97, 41.95, 36.56, 31.74, 27.46, 20.34, 14.87, 10.77, 7.761, 5.613, 2.989, 1.625,
        1.208, .5886, .2968, .1547, .0825, .04388, .0227, .01128, .005362, .002436, .001067, 4.569e-4, 1.927e-4, 8.121e-5, 3.53e-5,
        8.14e-6, 2.4e-6, 1e-7,
    };
    static readonly double[] th = { 0, 8, 15, 21, 30, 42, 49.75, 60, 75, 91, 100, 110, 120, 140 };
    static readonly double[] tk = { 293, 250, 213, 213, 230, 258, 268, 247, 206, 191, 206, 256, 375, 560 };
    static readonly double[] el = Array.ConvertAll(ep, Math.Log);

    static double Line(double[] x, double[] y, double v)
    {
        int i = 1;
        while (i < x.Length - 1 && x[i] < v)
            i++;
        return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]);
    }

    static Air Gas(double p, double T)
    {
        return new Air
        {
            p = p,
            rho = p * 1000 / (287.05 * T),
            sound = Math.Sqrt(1.4 * 287.05 * T),
        };
    }

    public static World Get(bool earth)
    {
        if (earth)
            return new World
            {
                mu = 3.98600435e14,
                radius = 6371000,
                top = 140000,
                spin = new V3(0, 0, 2 * Math.PI / 86164.0989),
                air = h => Gas(Math.Exp(Line(eh, el, h / 1000)), Line(th, tk, h / 1000)),
            };
        const double R = 600000;
        return new World
        {
            mu = 9.81 * R * R,
            radius = R,
            top = 70000,
            spin = new V3(0, 0, 2.9157e-4),
            air = h => Gas(101.325 * Math.Exp(-h / 5600), h < 11000 ? 288 - 6.5e-3 * h : 217),
        };
    }

    public static double Latitude(bool earth)
    {
        return (earth ? 25.9966 : -5.23) * Math.PI / 180;
    }

    /// Height of Starbase above sea level, m.
    public static double Ground(bool earth)
    {
        return earth ? 4 : 47;
    }

    public static Booster Booster(bool earth)
    {
        return earth
            ? new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 }
            : new Booster();
    }
}

/// What stands at Starbase, seen from the middle between a tower's arms: along them outward, across them, and up from
/// the arms, in m. The truss starts 21 m behind that middle and is 14 m wide; the open arms end 8 m in front of it.
static class Solid
{
    public const double Hull = 4.5; // half a ship's width, m

    public static bool Touches(double outward, double across, double up)
    {
        bool truss = Math.Abs(across) < 7 + Hull && outward < Hull - 21 && outward > -35 - Hull && up < 46;
        bool arms = Math.Abs(across) < 16 + Hull && outward < 8 + Hull && outward > -21 && up < 1 && up > -5;
        return truss || arms;
    }

    /// Any part of a ship's middle line, from "low" to "high" m along its nose from r, in the tower or its arms.
    public static bool Hit(V3 r, V3 nose, double low, double high, V3 pins, V3 away)
    {
        V3 up = pins.Unit,
            across = V3.Cross(up, away);
        for (double z = low; z <= high; z += 4)
        {
            V3 p = r + nose * z - pins;
            if (Touches(V3.Dot(p, away), V3.Dot(p, across), V3.Dot(p, up)))
                return true;
        }
        return false;
    }
}
