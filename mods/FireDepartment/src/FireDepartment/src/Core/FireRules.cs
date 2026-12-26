using System;

namespace FireDepartment.Core
{
    /// <summary>How often fires start in the city (player option).</summary>
    public enum FireFrequency { Off = 0, Low = 1, Normal = 2, High = 3, Dynamic = 4 }

    /// <summary>Kind of building that can burn. Public: school, hospital, police station (damaged, never lost).</summary>
    public enum BuildingKind { Home, Shop, Office, Factory, Public = 4 }

    /// <summary>Forecast shown on the map.</summary>
    public enum Safety { Lost, Uncertain, Safe }

    /// <summary>Why a fire has no crew coming (None = a station covers it).</summary>
    public enum NoCover { None, NoStation, StationClosed, NoRoad }

    /// <summary>Result of <see cref="FireRules.Forecast"/>. Get-only.</summary>
    public readonly struct FireForecast
    {
        internal FireForecast(double arrival, double control, double limit, double margin, bool saved, double score, NoCover noCover)
        {
            Arrival = arrival;
            Control = control;
            Limit = limit;
            Margin = margin;
            Saved = saved;
            Score = score;
            NoCover = noCover;
        }

        /// <summary>Seconds of game time until the crew arrives.</summary>
        public double Arrival { get; }

        /// <summary>Seconds of game time the crew needs on site.</summary>
        public double Control { get; }

        /// <summary>Seconds of game time until the building is lost.</summary>
        public double Limit { get; }

        /// <summary>Limit minus (arrival + control). Zero or more means saved.</summary>
        public double Margin { get; }

        /// <summary>True when the building is saved.</summary>
        public bool Saved { get; }

        /// <summary>Score for the map, 0 to 100.</summary>
        public double Score { get; }

        /// <summary>Why there is no cover, None when covered.</summary>
        public NoCover NoCover { get; }
    }

    /// <summary>Pure rules of the fire department: frequency, reach, forecast.</summary>
    public static class FireRules
    {
        /// <summary>Fewer built private buildings than this: no fires.</summary>
        public const int MinBuildings = 100;

        // Fires per month at 1,000 buildings, by option.
        private const double RateLow = 0.08;
        private const double RateNormal = 0.20;
        private const double RateHigh = 0.50;
        private const double BuildingsPerRateUnit = 1000.0; // rate x sqrt(buildings / 1,000)

        // Simultaneous fires: 1 + buildings / 500, between 2 and 8.
        private const int BuildingsPerFireSlot = 500;
        private const int MinFireSlots = 2;
        private const int MaxFireSlots = 8;

        // Weights for the choice of a lot.
        private const double WeightFactory = 3.0;
        private const double WeightShop = 1.5;
        private const double WeightOffice = 1.0;
        private const double WeightHome = 1.0;

        // Drive time: free = 55 s + distance / 16 (about 16 m per second).
        private const double FreeBaseSeconds = 55.0;
        private const double MetresPerSecond = 16.0;
        private const double DriveMaxFactor = 2.0; // at most twice the free time

        // Siren: the crew needs 60 % of the drive time to arrive.
        private const double ArrivalShare = 0.6;

        /// <summary>Arrival of a station next door: 60 % of the free drive time at no distance (33 s).</summary>
        public const double MinArrival = ArrivalShare * FreeBaseSeconds;

        // Limit: 100 s + 3 s per floor, at most 160 s.
        private const double LimitBase = 100.0;
        private const double LimitPerFloor = 3.0;
        private const double LimitMax = 160.0;

        // Control time: 12 s + 1 s per floor, at most 30 s, divided by quality.
        private const double ControlBase = 12.0;
        private const double ControlMax = 30.0;
        /// <summary>Lowest station quality used as a fraction (25 %).</summary>
        public const double QualityMin = 0.25; // quality as a fraction, clamped 0.25 to 1.5
        /// <summary>Highest station quality used as a fraction (150 %).</summary>
        public const double QualityMax = 1.5;
        private const double QualityPercent = 100.0;

        // Score: 50 at margin 0, 60 s of margin moves it by 50 points.
        private const double ScoreCentre = 50.0;
        private const double ScoreSpan = 50.0;
        private const double ScoreMarginSeconds = 60.0;

        // Map colours: below 30 lost, above 70 safe.
        private const double LostBelow = 30.0;
        private const double SafeAbove = 70.0;

        // Used when the limit factor is NaN.
        private const double DefaultLimitFactor = 1.0;

        /// <summary>Expected fires per month: rate x sqrt(buildings / 1,000). 0 below 100 buildings.</summary>
        public static double ExpectedPerMonth(FireFrequency f, int buildings)
        {
            if (buildings < MinBuildings) return 0.0;
            double rate;
            switch (f)
            {
                case FireFrequency.Low: rate = RateLow; break;
                case FireFrequency.Normal:
                case FireFrequency.Dynamic: rate = RateNormal; break; // Dynamic: times the pressure of the month
                case FireFrequency.High: rate = RateHigh; break;
                default: return 0.0; // Off, or an unknown value
            }
            return rate * Math.Sqrt(buildings / BuildingsPerRateUnit);
        }

        /// <summary>Simultaneous fires allowed: clamp(1 + buildings / 500, 2, 8).</summary>
        public static int MaxActive(int buildings)
        {
            int slots = 1 + buildings / BuildingsPerFireSlot;
            return Math.Max(MinFireSlots, Math.Min(MaxFireSlots, slots));
        }

        /// <summary>Weight of a lot when a fire is placed.</summary>
        public static double Weight(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.Factory: return WeightFactory;
                case BuildingKind.Shop: return WeightShop;
                case BuildingKind.Office: return WeightOffice;
                case BuildingKind.Public: return WeightHome; // like a home
                default: return WeightHome;
            }
        }

        /// <summary>
        /// Drive time in game seconds. Free road = 55 + distance / 16. The result is the game estimate,
        /// kept between the free time and twice the free time.
        /// </summary>
        public static double DriveSeconds(double distance, double gameEstimate)
        {
            double d = (double.IsNaN(distance) || distance < 0) ? 0.0 : distance;
            double free = FreeBaseSeconds + d / MetresPerSecond;
            if (double.IsNaN(gameEstimate) || double.IsInfinity(gameEstimate) || gameEstimate <= 0.0)
            {
                return DriveMaxFactor * free;
            }
            return Math.Clamp(gameEstimate, free, DriveMaxFactor * free);
        }

        /// <summary>Forecast for one building: will the crew arrive in time?</summary>
        public static FireForecast Forecast(double distance, double gameEstimate, int floors, double serviceQuality, NoCover noCover, double limitFactor = 1.0)
        {
            int f = Math.Max(1, floors);
            if (double.IsNaN(limitFactor)) limitFactor = DefaultLimitFactor;
            double limit = Math.Min(LimitBase + LimitPerFloor * f, LimitMax) * limitFactor;

            bool qualityBad = double.IsNaN(serviceQuality) || serviceQuality <= 0.0;
            if (noCover != NoCover.None || qualityBad)
            {
                // A station without quality has no staff, no budget or is switched off.
                NoCover reason = noCover == NoCover.None ? NoCover.StationClosed : noCover;
                return new FireForecast(0.0, 0.0, limit, -limit, false, 0.0, reason);
            }

            double arrival = ArrivalShare * DriveSeconds(distance, gameEstimate);
            double quality = Math.Clamp(serviceQuality / QualityPercent, QualityMin, QualityMax);
            double control = Math.Min(ControlBase + f, ControlMax) / quality;
            double margin = limit - (arrival + control);
            bool saved = margin >= 0.0;
            double score = Math.Clamp(ScoreCentre + ScoreSpan * margin / ScoreMarginSeconds, 0.0, 100.0);
            return new FireForecast(arrival, control, limit, margin, saved, score, NoCover.None);
        }

        /// <summary>Map colour for a score: below 30 lost, above 70 safe, else uncertain.</summary>
        public static Safety LevelOf(double score)
        {
            if (score < LostBelow) return Safety.Lost;
            if (score > SafeAbove) return Safety.Safe;
            return Safety.Uncertain;
        }
    }
}
