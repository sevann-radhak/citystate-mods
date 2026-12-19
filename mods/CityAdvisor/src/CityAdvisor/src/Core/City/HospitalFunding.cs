using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.City
{
    /// <summary>
    /// What it costs each month to give the hospitals 100 % of the city funding and of their own budget, and about how many health
    /// points it gives to the homes at risk.
    /// </summary>
    public sealed record HospitalFunding(double Monthly, int HealthPoints)
    {
        /// <summary>Null when every hospital has its full money, the costs are unknown or the gain is under 1 point.</summary>
        public static HospitalFunding Of(CityReport report)
        {
            if (report == null)
            {
                return null;
            }

            // Cost and quality are both in proportion to budget × funding (GAME-MECHANICS-services.md §3 and §4).
            List<BuildingSnapshot> hospitals = report.Buildings.Select(b => b.Snapshot)
                .Where(b => b.Category == Category.Health && b.IsOpen && !b.IsFleet && b.MonthlyCost > 0f && ShareOf(b) > 0f)
                .ToList();
            double now = hospitals.Sum(b => (double)b.MonthlyCost);
            double monthly = hospitals.Sum(b => (double)b.MonthlyCost * (1.0 - ShareOf(b)) / ShareOf(b));
            List<HomeAtRisk> homes = report.Health?.Worst.Where(h => h.Home.HasHospital).ToList();
            if (monthly < 1.0 || homes == null || homes.Count == 0)
            {
                return null;
            }

            // The health of a home takes 0.8 of the quality of its hospital; the mean growth of the hospitals is used, up to 100.
            double quality = homes.Average(h => h.Home.HospitalQuality);
            double better = Math.Min(100.0, quality * (1.0 + (monthly / now)));
            int points = Rounding.Whole((float)((better - quality) * 0.8));
            return points < 1 ? null : new HospitalFunding(monthly, points);
        }

        private static float ShareOf(BuildingSnapshot b) => Math.Min(100f, b.BuildingBudget) * Math.Min(100f, b.FundingPercent) / 10000f;
    }
}
