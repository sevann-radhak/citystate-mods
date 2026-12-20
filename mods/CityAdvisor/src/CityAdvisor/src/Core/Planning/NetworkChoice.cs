using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;

namespace CityAdvisor.src.Core.Planning
{
    /// <summary>
    /// 1.3.2 F2: for a full utility network, "expand a building" or "build a new one". Both are compared in one model: the cost
    /// over 12 months per unit of capacity (the current capacity of a building is 1 unit). The cheaper one wins, as the
    /// project rule says (docs/DESIGN-v1.3.0.md section 9). Pure logic.
    /// </summary>
    public static class NetworkChoice
    {
        /// <summary>Months of the cost in the comparison (the same as the other plans of the mod).</summary>
        public const int Months = 12;

        /// <summary>
        /// The open building to expand, or null when no expansion is cheaper than a new building (or none can expand). The
        /// cheapest candidate per unit of capacity wins.
        /// </summary>
        public static BuildingReport Best(IEnumerable<BuildingReport> open, float load)
        {
            if (open == null)
            {
                return null;
            }

            BuildingReport best = null;
            double bestCost = double.MaxValue;
            foreach (BuildingReport building in open)
            {
                if (building == null || !building.IsOpen)
                {
                    continue;
                }

                BuildingSnapshot s = building.Snapshot;
                if (!s.CanExpand || s.ExpandFactor <= 1f || s.ExpandPrice <= 0f || s.ExpandMonthlyCost <= 0f)
                {
                    continue;
                }
                if (load / s.ExpandFactor < GameRules.ExpensesShare)
                {
                    continue;
                }

                double expand = ExpandCostPerUnit(s);
                if (s.CopyPrice > 0f && expand > CopyCostPerUnit(s))
                {
                    continue;   // building a new one is cheaper
                }
                if (expand < bestCost)
                {
                    bestCost = expand;
                    best = building;
                }
            }
            return best;
        }

        /// <summary>
        /// The monthly cost that EXPAND adds: the game's own number when it is known (the fixed cost of the lot does not grow), else in
        /// proportion to the places. 0 without places to gain.
        /// </summary>
        public static float AddedMonthly(BuildingSnapshot s)
        {
            if (s.ExpectedCapacity <= 0f || s.ExpandCapacity <= s.ExpectedCapacity)
            {
                return 0f;
            }
            return s.ExpandMonthlyCost > s.MonthlyCost
                ? s.ExpandMonthlyCost - s.MonthlyCost
                : s.MonthlyCost * (s.ExpandCapacity - s.ExpectedCapacity) / s.ExpectedCapacity;
        }

        /// <summary>The monthly cost of a utility after EXPAND: its cost now plus the wages of the added jobs. 0 when the building is off.</summary>
        public static float MonthlyAfterExpand(float now, int jobs, int newJobs, float costPerWorker, float wageIndex)
        {
            return now <= 0f ? 0f : now + (newJobs - jobs) * costPerWorker * wageIndex;
        }

        /// <summary>The cost over 12 months of one more unit of capacity by expanding: the price plus the added monthly cost.</summary>
        public static double ExpandCostPerUnit(BuildingSnapshot s)
        {
            return (s.ExpandPrice + Months * (double)(s.ExpandMonthlyCost - s.MonthlyCost)) / (s.ExpandFactor - 1.0);
        }

        /// <summary>The cost over 12 months of one unit of capacity by a new building: its price plus its monthly cost.</summary>
        public static double CopyCostPerUnit(BuildingSnapshot s)
        {
            return s.CopyPrice + Months * (double)s.MonthlyCost;
        }
    }
}
