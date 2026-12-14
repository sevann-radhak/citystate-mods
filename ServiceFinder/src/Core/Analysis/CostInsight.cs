using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>Cost per user and the "expensive for its use" hint. Pure logic.</summary>
    public static class CostInsight
    {
        /// <summary>Usage below this share is "little used": a candidate for the expensive hint.</summary>
        public const float LowUsage = 0.3f;

        /// <summary>Median monthly cost of the open, non-utility buildings of a category. 0 when there are none.</summary>
        public static float MedianCost(IEnumerable<BuildingReport> buildings, Category category)
        {
            List<float> costs = buildings
                .Where(b => b.Category == category && b.IsOpen && !category.IsUtility() && b.Snapshot.MonthlyCost > 0f)
                .Select(b => b.Snapshot.MonthlyCost)
                .OrderBy(c => c)
                .ToList();
            if (costs.Count == 0)
            {
                return 0f;
            }

            int middle = costs.Count / 2;
            return costs.Count % 2 == 1 ? costs[middle] : (costs[middle - 1] + costs[middle]) / 2f;
        }

        /// <summary>Cost per user of an open building with users. Zero when there is no user.</summary>
        public static float PerUser(BuildingSnapshot b)
        {
            return b.Category.IsUtility() || b.Users <= 0f ? 0f : b.MonthlyCost / b.Users;
        }

        /// <summary>Little used and costing more than the median of its category.</summary>
        public static bool IsExpensiveForUse(BuildingReport report, float median)
        {
            return report.IsOpen && !report.Category.IsUtility() && median > 0f
                && report.Usage < LowUsage && report.Snapshot.MonthlyCost > median;
        }
    }
}
