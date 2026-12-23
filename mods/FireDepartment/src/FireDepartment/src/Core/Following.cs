using System;

namespace FireDepartment.Core
{
    /// <summary>Speed of a vehicle in the traffic: it starts and brakes softly and does not drive into what is before it.</summary>
    public static class Following
    {
        // Metres per second squared, seconds, metres.
        private const double Starting = 1.8;
        private const double Braking = 3.0;
        private const double Reaction = 0.4;
        private const double StandingSpace = 1.5;

        // Longest step of the calculation in seconds.
        private const double LongestStep = 0.1;

        /// <summary>
        /// Moves a vehicle for some seconds. <paramref name="topSpeed"/> gives the speed of the road at a place. <paramref name="ahead"/>: free
        /// metres at the start of the step, <paramref name="aheadSpeed"/>: speed of the vehicle or thing that is there (0: it stands).
        /// </summary>
        public static void Drive(ref double place, ref double speed, Func<double, double> topSpeed, double ahead, double aheadSpeed, double seconds)
        {
            double other = double.IsNaN(aheadSpeed) || aheadSpeed < 0.0 ? 0.0 : aheadSpeed;
            double free = double.IsNaN(ahead) ? double.PositiveInfinity : Math.Max(0.0, ahead);
            while (seconds > 0.0)
            {
                double step = Math.Min(LongestStep, seconds);
                seconds -= step;
                double next = Math.Min(speed + Starting * step, topSpeed(place));
                if (!double.IsPositiveInfinity(free)) next = Math.Min(next, SafeSpeed(free - StandingSpace, other));
                speed = Math.Max(0.0, next);
                double metres = Math.Min(speed * step, free);
                place += metres;
                free += other * step - metres;
            }
        }

        /// <summary>The highest speed from which a vehicle still stops behind another one, when that one brakes now. 0 without space.</summary>
        public static double SafeSpeed(double space, double other)
        {
            if (space <= 0.0) return 0.0;
            double lost = Braking * Reaction;
            return -lost + Math.Sqrt(lost * lost + other * other + 2.0 * Braking * space);
        }
    }
}
