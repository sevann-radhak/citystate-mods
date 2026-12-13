using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>Filters and orders for the panel lists. Pure logic, so the tests cover it.</summary>
    public static class PanelQueries
    {
        /// <summary>Buildings for the list: filtered by category (null = all), most urgent first, then fullest.</summary>
        public static IReadOnlyList<BuildingReport> BuildingsFor(CityReport report, Category? filter)
        {
            return report.Buildings
                .Where(b => !filter.HasValue || b.Category == filter.Value)
                .OrderByDescending(b => (int)b.Diagnosis.Severity)
                .ThenByDescending(b => b.Usage)
                .ToList();
        }

        /// <summary>Problem groups for the Problems tab, filtered by category (null = all).</summary>
        public static IReadOnlyList<ProblemGroup> ProblemsFor(CityReport report, Category? filter)
        {
            return report.Problems
                .Where(g => !filter.HasValue || g.Category == filter.Value)
                .ToList();
        }

        /// <summary>Coverage cards for the Problems tab, filtered by category (null = all).</summary>
        public static IReadOnlyList<ServiceCoverage> CoverageFor(CityReport report, Category? filter)
        {
            return report.Coverage
                .Where(c => !filter.HasValue || c.Category == filter.Value)
                .ToList();
        }
    }
}
