using CityAdvisor.src.Core.Rules;
using System;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>
    /// New capacity a utility network needs (SPEC v8.5, 5): consumption × 1.15 − capacity, only when the load is at the
    /// warning mark or above. Numbers from PowerWaterWaste (capacity and consumption). Pure logic.
    /// </summary>
    public static class NetworkNeed
    {
        /// <summary>The capacity to add. Null below the warning load, without consumption, or with bad numbers.</summary>
        public static float? Needed(float consumption, float capacity)
        {
            if (float.IsNaN(consumption) || float.IsNaN(capacity) || float.IsInfinity(consumption) || float.IsInfinity(capacity)
                || consumption <= 0f || capacity < 0f)
            {
                return null;
            }

            bool atWarning = capacity <= 0f || consumption / capacity >= Thresholds.NetworkWarning;
            if (!atWarning)
            {
                return null;
            }

            float needed = (consumption * Thresholds.NetworkBuildMargin) - capacity;
            return needed > 0f ? needed : (float?)null;
        }

        /// <summary>
        /// 1.3.2 F3: the same need in percent of the capacity, as the game's own numbers show it (the inspector shows the
        /// capacity as a share of the use, not in the mod's units). Rounded up. Null with no need or no capacity.
        /// </summary>
        public static int? NeededPercent(float consumption, float capacity)
        {
            float? needed = Needed(consumption, capacity);
            if (!needed.HasValue || capacity <= 0f)
            {
                return null;
            }

            // The small margin keeps an exact whole percent from rounding up one more point by float error.
            return (int)Math.Ceiling(needed.Value / capacity * 100d - 1e-6);
        }
    }
}
