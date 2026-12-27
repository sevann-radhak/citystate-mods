namespace FireDepartment.Core
{
    /// <summary>The red lamp that flashes above a garage door when a crew leaves its station: how long, how fast and where.</summary>
    public static class AlarmLamp
    {
        /// <summary>Game seconds that the lamp shows.</summary>
        public const double Seconds = 10.0;

        /// <summary>Real seconds of one flash: half on, half off.</summary>
        public const double FlashSeconds = 0.6;

        /// <summary>Height of the lamp above the floor of the garage, in metres: the lampHeight of our station building.</summary>
        public const double Height = 5.08;

        /// <summary>Metres that the middle of the lamp stands before the wall.</summary>
        public const double BeforeWall = 0.16;

        /// <summary>A truck that starts farther from its place in the garage than this (metres) is on its way already: no lamp.</summary>
        public const double DoorMetres = 15.0;

        /// <summary>True when the lamp is gone.</summary>
        public static bool Over(double gameSeconds) => gameSeconds >= Seconds;

        /// <summary>True in the lit half of a flash.</summary>
        public static bool Lit(double realSeconds) => realSeconds % FlashSeconds < FlashSeconds / 2.0;

        /// <summary>
        /// The place of the lamp above the door of the garage of a parked truck. <paramref name="middle"/>: the middle of the parked
        /// truck, on the floor; <paramref name="outward"/>: the way out of the garage, one metre long; <paramref name="length"/> of the truck.
        /// </summary>
        public static RoadPoint PlaceOf(RoadPoint middle, RoadPoint outward, double length)
        {
            // The nose of a parked truck stands NoseOutside before the wall.
            double toWall = length / 2.0 - BayPlan.NoseOutside;
            return middle + outward * (toWall + BeforeWall) + new RoadPoint(0.0, Height, 0.0);
        }
    }
}
