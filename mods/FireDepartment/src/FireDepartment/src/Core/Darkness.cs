using System;

namespace FireDepartment.Core
{
    /// <summary>
    /// How dark it is at an hour of the day, for all that shines: flames, light of the fire, truck lights, water. It gets darker from 16:00,
    /// the game says when the night begins. The morning is the same the other way round: 7:00 is as 17:00.
    /// </summary>
    internal static class Darkness
    {
        private const double DuskBegins = 16.0;
        private const double AfterglowHours = 0.4; // from the start of the night until the last light of the sun is gone

        /// <summary>0 by day, 1 at night.</summary>
        internal static double Dusk(double hour, double nightBegins) => Share(FromNoon(hour), DuskBegins, nightBegins);

        /// <summary>0 by day and at dusk, 1 when the last light of the sun is gone.</summary>
        internal static double Night(double hour, double nightBegins) => Share(FromNoon(hour), nightBegins, nightBegins + AfterglowHours);

        // The same moment on the side of the evening, 12 to 24.
        private static double FromNoon(double hour) => 12.0 + Math.Abs(hour - 12.0);

        private static double Share(double hour, double from, double to)
        {
            if (to <= from) return hour >= to ? 1.0 : 0.0;
            return Math.Min(1.0, Math.Max(0.0, (hour - from) / (to - from)));
        }
    }
}
