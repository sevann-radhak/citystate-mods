using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>One month of a building: its users and its places at the start of that month.</summary>
    public readonly struct UsageSample
    {
        public UsageSample(float users, float capacity)
        {
            Users = users;
            Capacity = capacity;
        }

        public float Users { get; }
        public float Capacity { get; }
    }

    /// <summary>
    /// How fast a building fills up. Built from its monthly samples (oldest first). Pure logic.
    /// </summary>
    public readonly struct UsageTrend
    {
        /// <summary>Forecasts beyond this many months are capped: "24 or more".</summary>
        public const int MaxMonths = 24;

        /// <summary>Changes smaller than this share of capacity per month are "stable".</summary>
        public const float StableBand = 0.005f;

        /// <summary>A leading sample with less than this share of the latest users belongs to the opening of the building: it is not its pace.</summary>
        public const float OpeningShare = 0.5f;

        public UsageTrend(bool known, float changePerMonth, int? monthsToFull)
        {
            Known = known;
            ChangePerMonth = changePerMonth;
            MonthsToFull = monthsToFull;
        }

        /// <summary>False until there are at least two samples.</summary>
        public bool Known { get; }

        /// <summary>Average monthly change of users, as a share of capacity (0.08 = +8 % of capacity per month).</summary>
        public float ChangePerMonth { get; }

        /// <summary>Months until the building is full at this pace. 0 = already full. Null = not rising, or unknown.</summary>
        public int? MonthsToFull { get; }

        public bool IsStable => Known && Math.Abs(ChangePerMonth) < StableBand;

        public bool IsRising => Known && ChangePerMonth >= StableBand;

        public bool IsFalling => Known && ChangePerMonth <= -StableBand;

        public static UsageTrend Unknown => new(false, 0f, null);

        /// <summary>
        /// The trend of the samples. Needs two or more; the latest sample gives the pace. The forecast uses the building as it is now
        /// when <paramref name="usersNow"/> and <paramref name="capacityNow"/> are given: 1.3.2, a high school just expanded from 600
        /// to 872 places was still "full in about 2 months", from the last sample before EXPAND.
        /// </summary>
        public static UsageTrend From(IReadOnlyList<UsageSample> samples, float? usersNow = null, float? capacityNow = null)
        {
            if (samples == null || samples.Count < 2)
            {
                return Unknown;
            }

            // A new building takes its users in one or two months. That jump is not a pace: from it, a new hospital was "full in 1 month".
            UsageSample last = samples[samples.Count - 1];
            int start = 0;
            while (start < samples.Count - 1 && samples[start].Users < last.Users * OpeningShare)
            {
                start++;
            }

            float months = samples.Count - 1 - start;
            if (months < 1f)
            {
                return (usersNow ?? last.Users) >= Math.Max(capacityNow ?? last.Capacity, 1f) ? new UsageTrend(true, 0f, 0) : Unknown;
            }

            UsageSample first = samples[start];
            float usersPerMonth = (last.Users - first.Users) / months;
            float capacity = Math.Max(capacityNow ?? last.Capacity, 1f);
            float users = usersNow ?? last.Users;
            float changeShare = usersPerMonth / capacity;

            int? toFull = null;
            if (users >= capacity)
            {
                toFull = 0;
            }
            else if (usersPerMonth > 0f)
            {
                double estimate = Math.Ceiling((capacity - users) / usersPerMonth);
                toFull = (int)Math.Min(MaxMonths, Math.Max(1d, estimate));
            }

            return new UsageTrend(true, changeShare, toFull);
        }
    }
}
