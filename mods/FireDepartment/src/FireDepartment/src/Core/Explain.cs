using System;

namespace FireDepartment.Core
{
    /// <summary>Main reason for the colour of a building on the Fire safety map. First matching row wins.</summary>
    public enum ExplainReason
    {
        NoStation = 0,      // NoCover.NoStation
        StationClosed = 1,  // NoCover.StationClosed
        NoRoad = 2,         // NoCover.NoRoad
        Green = 3,          // level Safe: a crew arrives with time to spare
        SlowStation = 4,    // station quality below 75 %, and more time lost to quality than to distance
        FarStation = 5,     // arrival above 60 % of the limit
        Other = 6,          // safety net: little time to spare, no single cause (rare, see Explain.Of)
    }

    /// <summary>Colour, main reason and margin of one building. Get-only.</summary>
    public readonly struct Explanation
    {
        public Explanation(Safety level, ExplainReason reason, double margin, int floors)
        {
            Level = level;
            Reason = reason;
            Margin = margin;
            Floors = floors;
        }

        /// <summary>Green, yellow or red, from <see cref="FireRules.LevelOf"/>.</summary>
        public Safety Level { get; }

        /// <summary>The one main reason.</summary>
        public ExplainReason Reason { get; }

        /// <summary>Seconds the crew arrives before the limit runs out (negative: too late). The forecast's margin.</summary>
        public double Margin { get; }

        /// <summary>Floors of the building, as given to the explanation.</summary>
        public int Floors { get; }

        /// <summary>True for a tall building: floors at or above <see cref="Explain.TallFloors"/>.</summary>
        public bool Tall => Floors >= Explain.TallFloors;
    }

    /// <summary>Picks the main reason for a forecast. Pure: same numbers as the map and the fires.</summary>
    public static class Explain
    {
        /// <summary>Station quality below this (percent) is named as the reason.</summary>
        public const double SlowQualityPercent = 75.0;

        /// <summary>Arrival above this share of the limit is named as the reason.</summary>
        public const double FarArrivalShare = 0.6;

        /// <summary>Floors from which a building is tall. The same limit as the ladder truck (<see cref="FireLevels.Ladders"/>).</summary>
        public const int TallFloors = 7;

        /// <summary>
        /// Colour and main reason. The rows are checked in order: no station, station closed, no road,
        /// green, slow station, far station, other. Quality is the station quality in percent, floors the height.
        /// <para>
        /// Slow station (row 5) only when the quality is below 75 % AND the seconds that a 100 % station would
        /// save are at least the seconds that the distance costs (arrival above <see cref="FireRules.MinArrival"/>).
        /// Otherwise the distance is the cause (row 6), or it is row 7.
        /// </para>
        /// <para>
        /// Row 7 is a safety net. With the map's limit factor (1.0) it is almost never reached: see the tests.
        /// </para>
        /// </summary>
        public static Explanation Of(FireForecast forecast, double serviceQualityPercent, int floors)
        {
            Safety level = FireRules.LevelOf(forecast.Score);
            ExplainReason reason;

            if (forecast.NoCover == NoCover.NoStation) reason = ExplainReason.NoStation;
            else if (forecast.NoCover == NoCover.StationClosed) reason = ExplainReason.StationClosed;
            else if (forecast.NoCover == NoCover.NoRoad) reason = ExplainReason.NoRoad;
            else if (level == Safety.Safe) reason = ExplainReason.Green;
            else if (IsSlow(forecast, serviceQualityPercent)) reason = ExplainReason.SlowStation;
            else if (forecast.Arrival > FarArrivalShare * forecast.Limit) reason = ExplainReason.FarStation;
            else reason = ExplainReason.Other;

            return new Explanation(level, reason, forecast.Margin, floors);
        }

        /// <summary>
        /// True when the station quality is the bigger cause. qualityGain: seconds a 100 % station would save.
        /// distanceGain: seconds the distance costs, over the arrival of a station next door.
        /// </summary>
        private static bool IsSlow(FireForecast forecast, double serviceQualityPercent)
        {
            if (serviceQualityPercent >= SlowQualityPercent) return false;
            double quality = Math.Clamp(serviceQualityPercent / 100.0, FireRules.QualityMin, FireRules.QualityMax);
            double qualityGain = forecast.Control * (1.0 - quality);
            double distanceGain = forecast.Arrival - FireRules.MinArrival;
            return qualityGain >= distanceGain;
        }
    }
}
