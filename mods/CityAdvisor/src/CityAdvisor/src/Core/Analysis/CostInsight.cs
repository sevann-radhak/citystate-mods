using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>Cost per user and the "expensive for its use" hint. Pure logic.</summary>
    public static class CostInsight
    {
        /// <summary>Usage below this share is "little used": a candidate for the expensive hint.</summary>
        public const float LowUsage = 0.3f;

        /// <summary>Median monthly cost of the open, non-utility buildings of a category. 0 when there are none.</summary>
        public static float MedianCost(IEnumerable<BuildingReport> buildings, Category category)
        {
            return MedianCost(buildings.Where(b => b.Category == category));
        }

        /// <summary>
        /// 1.7.1: the median for one building: its category, but a fire station is compared only with fire stations, and a police
        /// station never with a fire station (the game gives them different costs).
        /// </summary>
        public static float MedianCostFor(IEnumerable<BuildingReport> buildings, BuildingReport building)
        {
            bool fire = ServiceKinds.IsFire(building.Snapshot);
            return MedianCost(buildings.Where(b => b.Category == building.Category && ServiceKinds.IsFire(b.Snapshot) == fire));
        }

        private static float MedianCost(IEnumerable<BuildingReport> same)
        {
            List<float> costs = same
                .Where(b => b.IsOpen && !b.Category.IsUtility() && b.Snapshot.MonthlyCost > 0f)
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

        /// <summary>
        /// What 10 points less of the building's own budget saves each month: the cost is in proportion to the budget
        /// (LotData.GetServiceCost). 0 for utilities and depots (no budget of their own) and for a budget of 10 % or less.
        /// </summary>
        public static float TenPointSaving(BuildingSnapshot b)
        {
            return b.Category.IsUtility() || b.IsFleet || b.BuildingBudget <= 10f ? 0f : b.MonthlyCost * 10f / b.BuildingBudget;
        }

        /// <summary>
        /// Little used and costing more than the median of its category. 1.8.0: never a fire station: it is placed near the buildings
        /// it serves, and the hint says to lower its budget or to close it.
        /// </summary>
        public static bool IsExpensiveForUse(BuildingReport report, float median)
        {
            return report.IsOpen && !report.Category.IsUtility() && !ServiceKinds.IsFire(report.Snapshot) && median > 0f
                && report.Usage < LowUsage && report.Snapshot.MonthlyCost > median;
        }
    }
}
