// The time lapse: how fast time may run at each moment, and where the camera stands. Plain C#, no KSP.
// Fast time warp through the coasts is done by the autopilot and the docking plugin. This adds the parts where a ship burns or flies through air,
// which KSP can only speed up 2 to 4 times, and the refueling, which it can speed up 100 times.
using System;
namespace StarshipMissions
{
    public struct Shot
    {
        public double turn, tilt, far;      // degrees from north, degrees up, m

        public Shot(double turn, double tilt, double far)
        {
            this.turn = turn;
            this.tilt = tilt;
            this.far = far;
        }
    }

    public static class Lapse
    {
        public const double Low = 5000;      // m above the ground: below this a landing runs at normal speed
        public const double Lift = 300;      // m: the lift-off itself also runs at normal speed
        public const double ShotTime = 14;   // s of the player's time for each view

        /// 1 to 4: how many times faster than normal a burn or a flight through air may run now.
        public static int Burns(Stage stage, bool air, bool burning, double height, bool docking, int most)
        {
            if (docking || !air && !burning) return 1;      // in a coast the fast time warp takes over, and it only starts from normal speed
            if (stage == Stage.Climb) return height > Lift ? most : 1;
            if (stage == Stage.Home) return height > Low ? most : 1;
            return 1;
        }

        static readonly Shot[] Pad = { new Shot(60, 4, 260), new Shot(120, 12, 180), new Shot(200, 2, 320) };
        static readonly Shot[] Climb = { new Shot(160, -6, 230), new Shot(70, 10, 300), new Shot(20, 25, 180), new Shot(110, 2, 420) };
        static readonly Shot[] Space = { new Shot(40, 15, 130), new Shot(150, 30, 190), new Shot(250, -10, 110), new Shot(320, 5, 240) };
        static readonly Shot[] Land = { new Shot(90, 8, 170), new Shot(140, 3, 260), new Shot(40, 18, 200) };

        /// The view at this moment: every few seconds the next one, each turning slowly.
        public static Shot View(Stage stage, double real)
        {
            Shot[] all = stage <= Stage.Pad ? Pad : stage == Stage.Climb ? Climb : stage == Stage.Home ? Land : Space;
            double n = Math.Floor(real / ShotTime);
            Shot s = all[(int)(n % all.Length)];
            s.turn += (real - n * ShotTime) * 1.5;
            return s;
        }
    }
}
