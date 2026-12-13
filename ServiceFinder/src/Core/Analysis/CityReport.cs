using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>Full result of one scan: every building, the category totals and the problem groups.</summary>
    public sealed class CityReport
    {
        public CityReport(IReadOnlyList<BuildingReport> buildings,
            IReadOnlyList<CategorySummary> categories,
            IReadOnlyList<ProblemGroup> problems)
        {
            Buildings = buildings;
            Categories = categories;
            Problems = problems;
        }

        public IReadOnlyList<BuildingReport> Buildings { get; }

        /// <summary>One summary per category, in enum order.</summary>
        public IReadOnlyList<CategorySummary> Categories { get; }

        /// <summary>Problem groups, most urgent first.</summary>
        public IReadOnlyList<ProblemGroup> Problems { get; }

        public int CriticalCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Critical);

        public int WarningCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Warning);
    }
}
