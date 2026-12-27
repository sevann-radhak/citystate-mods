using System;

namespace FireDepartment.Core
{
    /// <summary>Look of one smoke outlet of a fire.</summary>
    public enum SmokeLook { Thin, Thick, Steam }

    /// <summary>
    /// What the smoke of a fire knows at one moment. Times are game seconds since the fire started.
    /// </summary>
    public readonly struct SmokeFacts
    {
        public SmokeFacts(double elapsed, double limit, bool small, double arrival, bool saved, bool lost)
        {
            Elapsed = elapsed;
            Limit = limit;
            Small = small;
            Arrival = arrival;
            Saved = saved;
            Lost = lost;
        }

        /// <summary>Seconds since the fire started.</summary>
        public double Elapsed { get; }

        /// <summary>Time limit of the fire in seconds: the smoke is thin until 35 % of it has passed.</summary>
        public double Limit { get; }

        /// <summary>True for a small fire: its smoke is always thin.</summary>
        public bool Small { get; }

        /// <summary>
        /// Seconds since the fire started when the crew arrives. NaN when no crew covers the fire (nobody comes, or the fire is
        /// not covered): then no water reaches it. The water comes 3 s after the arrival.
        /// </summary>
        public double Arrival { get; }

        /// <summary>True when the fire is out and the building is saved.</summary>
        public bool Saved { get; }

        /// <summary>True when the building is lost, or nobody comes: the smoke ends thick.</summary>
        public bool Lost { get; }
    }

    /// <summary>
    /// The look of each smoke outlet of a fire. Only the look changes: the number of outlets and puffs is the game's.
    /// Nothing here knows the game and nothing is allocated.
    /// </summary>
    public static class SmokeStage
    {
        /// <summary>Seconds after the arrival of a crew until its water is on the fire.</summary>
        public const double WaterDelaySeconds = 3.0;

        /// <summary>Seconds in which the outlets turn to steam, one after the other, from the water on the fire.</summary>
        public const double SteamSeconds = 20.0;

        /// <summary>Share of the limit of the fire in which the burning smoke is thin.</summary>
        public const double ThinShare = 0.35;

        /// <summary>
        /// Look of outlet <paramref name="outlet"/> (0 .. <paramref name="outlets"/> - 1). Order: small fire, lost building, saved fire,
        /// water on the fire (outlets turn to steam one by one, from the lowest number), burning.
        /// </summary>
        public static SmokeLook Look(int outlet, int outlets, SmokeFacts facts)
        {
            if (facts.Small) return SmokeLook.Thin;
            if (facts.Lost) return SmokeLook.Thick;
            if (facts.Saved) return SmokeLook.Steam;

            double water = WaterTime(facts.Arrival);
            if (double.IsNaN(water) || facts.Elapsed < water) return Burning(facts.Elapsed, facts.Limit);

            // The look the outlet had when the water came, then steam for an outlet once its turn has come.
            SmokeLook before = Burning(water, facts.Limit);
            if (outlets <= 0 || outlet < 0) return before;

            int number = Math.Min(outlet, outlets - 1);
            double turn = water + SteamSeconds * (number + 1) / outlets;
            return facts.Elapsed >= turn ? SmokeLook.Steam : before;
        }

        /// <summary>Burning, no water: thin until 35 % of the limit has passed, then thick.</summary>
        public static SmokeLook Burning(double elapsed, double limit)
        {
            return elapsed < ThinShare * limit ? SmokeLook.Thin : SmokeLook.Thick;
        }

        /// <summary>Elapsed seconds when the water comes on the fire, NaN without a crew.</summary>
        public static double WaterTime(double arrival)
        {
            return double.IsNaN(arrival) || double.IsInfinity(arrival) ? double.NaN : arrival + WaterDelaySeconds;
        }
    }
}
