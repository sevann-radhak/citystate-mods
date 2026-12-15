using CityAdvisor.src.Core.Rules;

namespace CityAdvisor.src.Core.Domain
{
    /// <summary>Usage band of a building. The UI maps each band to a colour.</summary>
    public enum UsageLevel
    {
        /// <summary>Closed, under construction or not built: no service.</summary>
        Closed = 0,

        /// <summary>Below half of capacity.</summary>
        Low,

        /// <summary>Between half and the watch mark.</summary>
        Good,

        /// <summary>From the watch mark to nearly full (SPEC v8.3).</summary>
        Watch,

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

            if (usage >= Thresholds.OverCapacity)
            {
                return UsageLevel.Over;
            }

            if (usage >= Thresholds.NearlyFull)
            {
                return UsageLevel.Full;
            }

            if (usage >= Thresholds.Watch)
            {
                return UsageLevel.Watch;
            }

            return usage >= Thresholds.GoodUsage ? UsageLevel.Good : UsageLevel.Low;
        }

        /// <summary>The band of a utility network load: watch from 80 %, warning from 90 %, critical from 96 %.</summary>
        public static UsageLevel LevelOfNetwork(float load, bool isOpen)
        {
            if (!isOpen)
            {
                return UsageLevel.Closed;
            }

            return load >= Thresholds.NetworkCritical ? UsageLevel.Over
                : load >= Thresholds.NetworkWarning ? UsageLevel.Full
                : load >= Thresholds.NetworkWatch ? UsageLevel.Watch
                : load >= Thresholds.GoodUsage ? UsageLevel.Good
                : UsageLevel.Low;
        }

        /// <summary>The band of a category or building: networks use their own marks.</summary>
        public static UsageLevel LevelOf(float usage, bool isOpen, Category category)
        {
            return category.IsUtility() ? LevelOfNetwork(usage, isOpen) : LevelOf(usage, isOpen);
        }
    }
}
