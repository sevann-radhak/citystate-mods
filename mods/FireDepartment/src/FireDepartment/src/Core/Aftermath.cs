using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>
    /// What a fire leaves after it: the last truck of the crew stays on site a while, the others leave further apart, and the building steams.
    /// Stay of the last truck: the usual 5 s plus the extra of its fire level. Only one crew of a fire stays (<see cref="StayerCrew"/>).
    /// Nothing here knows the game.
    /// </summary>
    public static class Aftermath
    {
        /// <summary>Usual time on site after the fire is out (the same as <see cref="Trip"/>).</summary>
        public const double StaySeconds = 5.0;

        /// <summary>Seconds more that the steam lasts after the stay of the last truck.</summary>
        public const double SteamAfterStaySeconds = 10.0;

        /// <summary>Seconds between two departures while an aftermath applies (3 s without it).</summary>
        public const double AftermathGapSeconds = 5.0;

        /// <summary>Seconds between two departures without an aftermath: today's value.</summary>
        public const double NormalGapSeconds = 3.0;

        /// <summary>
        /// True when an aftermath applies: a real fire, not a small one (a small fire sends no truck), the building is not lost,
        /// it is not a drill, and trucks are on.
        /// </summary>
        public static bool Applies(FireLevel level, bool buildingLost, bool drill, bool trucksOff)
        {
            return level != FireLevel.Small && !buildingLost && !drill && !trucksOff;
        }

        /// <summary>Extra seconds of the last truck on site, on top of the usual stay. 0 when no aftermath applies.</summary>
        public static double ExtraStaySeconds(FireLevel level, bool buildingLost, bool drill, bool trucksOff)
        {
            if (!Applies(level, buildingLost, drill, trucksOff)) return 0.0;
            switch (level)
            {
                case FireLevel.Moderate: return 10.0;
                case FireLevel.Large: return 25.0;
                case FireLevel.Extreme: return 40.0;
                default: return 0.0;
            }
        }

        /// <summary>Seconds between two departures: 5 s with an aftermath, 3 s without.</summary>
        public static double DepartureGapSeconds(bool applies) => applies ? AftermathGapSeconds : NormalGapSeconds;

        /// <summary>Seconds the steam stays on the building: the stay of the last truck plus 10 s. 0 without an aftermath.</summary>
        public static double SteamSeconds(FireLevel level, bool buildingLost, bool drill, bool trucksOff)
        {
            if (!Applies(level, buildingLost, drill, trucksOff)) return 0.0;
            return StaySeconds + ExtraStaySeconds(level, buildingLost, drill, trucksOff) + SteamAfterStaySeconds;
        }

        /// <summary>
        /// Index of the crew whose last truck stays: the rearmost crew, the one with the largest row start (the crew placed furthest back).
        /// Ties: the later index. -1 for no crew. Only this crew's <see cref="Trip"/> gets the extra stay (its
        /// <see cref="Trip.ExtraStaySeconds"/>); the Trip keeps its last vehicle, so the crew must have its ladder truck last
        /// (<see cref="Vehicles.For"/> puts the ladder trucks after the engines).
        /// </summary>
        /// <param name="rowStarts">Row start of each crew (the metres at the end that the earlier crews use), in the order of the fires' crews.</param>
        public static int StayerCrew(IReadOnlyList<double> rowStarts)
        {
            if (rowStarts == null) throw new ArgumentNullException(nameof(rowStarts));
            int best = -1;
            for (int k = 0; k < rowStarts.Count; k++)
            {
                if (best < 0 || rowStarts[k] >= rowStarts[best]) best = k;
            }
            return best;
        }

        /// <summary>
        /// Way (a): the staying truck does not count as busy. It leaves at once when its station gets a new alert, or when its
        /// station or the building is gone.
        /// </summary>
        public static bool EndsStayNow(bool newAlertAtStation, bool stationGone, bool buildingGone)
        {
            return newAlertAtStation || stationGone || buildingGone;
        }
    }
}
