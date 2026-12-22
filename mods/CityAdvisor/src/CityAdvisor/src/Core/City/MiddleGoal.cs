using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.City
{
    /// <summary>
    /// 1.5.0 P1: the middle-class goal ("half of the residents with middle or high income") in points of the goal. Pure.
    /// The share of the residents of a home in the middle or high class is the game's (<see cref="HomeWealth.Shares"/>):
    /// middle + high = clamp01((wealth − 40) / 30). A step's effect is its wealth added to each low-income home, then the
    /// shares again: the difference of the city share is the points of the goal.
    /// </summary>
    public static class MiddleGoal
    {
        /// <summary>
        /// Where the city is heading: the game's potential of the middle and high classes over the residents, in percent
        /// (Economy.potentialMC and potentialUC). Null without potentials.
        /// </summary>
        public static float? Heading(ClassPotentials p)
        {
            return p == null || p.Population <= 0 ? null : (float?)((p.Middle + p.High) * 100.0 / p.Population);
        }

        /// <summary>
        /// Share (0 to 1) of the residents in the middle or high class, with <paramref name="lowDelta"/> wealth added to each
        /// low-income home. Null without homes that have residents.
        /// </summary>
        public static double? Share(IReadOnlyList<HomeWealthInput> homes, float lowDelta = 0f)
        {
            if (homes == null)
            {
                return null;
            }

            double residents = 0.0, upper = 0.0;
            foreach (HomeWealthInput h in homes)
            {
                if (h.Residents <= 0)
                {
                    continue;
                }

                float wealth = h.GameWealth + (h.Class == HomeClass.Low ? lowDelta : 0f);
                var shares = HomeWealth.Shares(wealth, 0);
                residents += h.Residents;
                upper += h.Residents * (shares.Middle + shares.High);


            }
            return residents > 0.0 ? upper / residents : (double?)null;
        }

        /// <summary>Points of the goal (percentage points of the residents) that a wealth change of the low-income homes gives. Null without homes.</summary>
        public static float? PointsOf(IReadOnlyList<HomeWealthInput> homes, float lowDelta)
        {
            double? before = Share(homes, 0f);
            double? after = Share(homes, lowDelta);
            return before.HasValue && after.HasValue ? (float?)((after.Value - before.Value) * 100.0) : null;
        }

        /// <summary>The share in percent with all the steps: the sum of their wealth changes. Null without homes.</summary>
        public static float? AllStepsPercent(IReadOnlyList<HomeWealthInput> homes, float totalDelta)
        {
            double? after = Share(homes, totalDelta);
            return after.HasValue ? (float?)(after.Value * 100.0) : null;
        }
    }
}
