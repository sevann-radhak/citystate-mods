using System;

namespace FireDepartment.Core
{
    /// <summary>Why a fire drill did not start, or that it did.</summary>
    internal enum DrillStart { Started, Running, RealFire, NoStation, NoBuilding, NoResidents }

    /// <summary>The forecast of a fire drill: the crew comes and works as in a real fire, but the building is always saved.</summary>
    public static class Drills
    {
        /// <summary>True when people live or work in the building: a drill is started only there.</summary>
        /// <param name="residents">Residents of the building.</param>
        /// <param name="workers">Workers of the building.</param>
        public static bool HasPeople(int residents, int workers) => residents + workers > 0;

        /// <summary>A drill building is at least this far (metres, flat distance) from its station.</summary>
        public const double MinDrive = 100.0;

        /// <summary>Same arrival, control and score. The limit is at least twice the time of the crew, so the building is saved.</summary>
        public static FireForecast Forecast(FireForecast real)
        {
            double work = real.Arrival + real.Control;
            double limit = Math.Max(real.Limit, 2.0 * work);
            return new FireForecast(real.Arrival, real.Control, limit, limit - work, true, real.Score, NoCover.None);
        }
    }
}
