using ServiceFinder.src.Core.Rules;

namespace ServiceFinder.src.Core.Domain
{
    /// <summary>Usage band of a building. The UI maps each band to a colour.</summary>
    public enum UsageLevel
    {
        /// <summary>Closed, under construction or not built: no service.</summary>
        Closed = 0,

        /// <summary>Below half of capacity.</summary>
        Low,

        /// <summary>Between half and nearly full.</summary>
        Good,

        /// <summary>At or above the nearly-full threshold.</summary>
        Full,

        /// <summary>Above the over-capacity threshold.</summary>
        Over,
    }

    /// <summary>Maps usage values to <see cref="UsageLevel"/>.</summary>
    public static class UsageScale
    {
        public static UsageLevel LevelOf(float usage, bool isOpen)
        {
            if (!isOpen)
            {
                return UsageLevel.Closed;
            }

            if (usage > Thresholds.OverCapacity)
            {
                return UsageLevel.Over;
            }

            if (usage >= Thresholds.NearlyFull)
            {
                return UsageLevel.Full;
            }

            return usage >= Thresholds.GoodUsage ? UsageLevel.Good : UsageLevel.Low;
        }
    }
}
