// What breaks in a practice flight, and when.
using System;
using StarshipAutopilot;

public class Fault
{
    public string name = "nothing broken";
    public int sl; // dead sea-level engines, one bit each
    public int vac; // dead vacuum engines, one bit each
    public int flaps; // jammed flaps, one bit each: 0 forward left, 1 forward right, 2 rear left, 3 rear right
    public double jam = double.NaN; // stuck at this fold, degrees; NaN: wherever it is at that moment
    public Step at = Step.Entry; // breaks when this part of the flight starts
    public double below = 1e9; // and the ship is under this height above the landing place, m
    public bool on;

    public bool Dead(bool vacuum, int i)
    {
        return on && ((vacuum ? vac : sl) >> i & 1) == 1;
    }

    public bool Jammed(int i)
    {
        return on && (flaps >> i & 1) == 1;
    }

    public void Watch(Step now, double height)
    {
        if (!on && now >= at && now <= Step.Burn && height < below)
            on = true;
    }

    public Fault Copy()
    {
        return (Fault)MemberwiseClone();
    }
}
