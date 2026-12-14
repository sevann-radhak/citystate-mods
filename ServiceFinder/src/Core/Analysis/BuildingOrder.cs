using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Rules;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>How the Buildings tab is ordered.</summary>
    public enum BuildingSort
    {
        Usage = 0,   // Fullest first (default)
        Cost = 1,    // Most expensive first
        Trend = 2,   // Fastest filling first; unknown trends last
        Name = 3,    // By type, then number
    }

    /// <summary>Which buildings the Buildings tab shows.</summary>
    public enum BuildingFilter
    {
        All = 0,
        Problems = 1,   // Warnings and critical problems
        Full = 2,       // Usage at or above the nearly-full mark
        Closed = 3,     // Not open
    }

    /// <summary>Sort and filter of the Buildings tab. Pure logic, so the tests cover it.</summary>
    public static class BuildingOrder
    {
        public static IEnumerable<BuildingReport> Apply(IEnumerable<BuildingReport> buildings, Category? category,
            BuildingSort sort, BuildingFilter filter)
        {
            IEnumerable<BuildingReport> shown = buildings
                .Where(b => !category.HasValue || b.Category == category.Value)
                .Where(b => Keep(b, filter));

            return sort switch
            {
                BuildingSort.Cost => shown.OrderByDescending(b => b.Snapshot.MonthlyCost).ThenBy(b => b.Ordinal),
                BuildingSort.Trend => shown
                    .OrderByDescending(b => b.Snapshot.Trend.Known)
                    .ThenByDescending(b => b.Snapshot.Trend.ChangePerMonth)
                    .ThenByDescending(b => b.Usage),
                BuildingSort.Name => shown.OrderBy(b => b.Snapshot.TypeName ?? string.Empty).ThenBy(b => b.Ordinal),
                _ => shown.OrderByDescending(b => b.Usage).ThenByDescending(b => (int)b.Diagnosis.Severity),
            };
        }

        public static bool Keep(BuildingReport b, BuildingFilter filter)
        {
            return filter switch
            {
                BuildingFilter.Problems => b.NeedsAttention,
                BuildingFilter.Full => b.IsOpen && b.Usage >= Thresholds.NearlyFull,
                BuildingFilter.Closed => !b.IsOpen,
                _ => true,
            };
        }
    }
}
