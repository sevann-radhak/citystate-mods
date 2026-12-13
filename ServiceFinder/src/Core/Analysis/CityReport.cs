using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>Full result of one scan: every building, the category totals and the problem groups.</summary>
    public sealed class CityReport
    {
        public CityReport(IReadOnlyList<BuildingReport> buildings,
            IReadOnlyList<CategorySummary> categories,
            IReadOnlyList<ProblemGroup> problems,
            IReadOnlyList<LotNeedSnapshot> lotNeeds = null,
            IReadOnlyList<ServiceCoverage> coverage = null)
        {
            Buildings = buildings;
            Categories = categories;
            Problems = problems;
            LotNeeds = lotNeeds ?? Array.Empty<LotNeedSnapshot>();
            Coverage = coverage ?? Array.Empty<ServiceCoverage>();
        }

        public IReadOnlyList<BuildingReport> Buildings { get; }

        /// <summary>One summary per category, in enum order.</summary>
        public IReadOnlyList<CategorySummary> Categories { get; }

        /// <summary>Problem groups, most urgent first.</summary>
        public IReadOnlyList<ProblemGroup> Problems { get; }

        /// <summary>Service needs of every residential and business lot. Empty when not read.</summary>
        public IReadOnlyList<LotNeedSnapshot> LotNeeds { get; }

        /// <summary>Lots without service or with it too far away, grouped for the Problems tab.</summary>
        public IReadOnlyList<ServiceCoverage> Coverage { get; }

        public int CriticalCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Critical);

        public int WarningCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Warning);
    }
}
