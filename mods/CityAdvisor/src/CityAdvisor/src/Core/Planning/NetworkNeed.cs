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
    }
}
