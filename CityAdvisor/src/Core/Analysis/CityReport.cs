using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>Full result of one scan: every building, the category totals and the problem groups.</summary>
    public sealed class CityReport
    {
        public CityReport(IReadOnlyList<BuildingReport> buildings,
            IReadOnlyList<CategorySummary> categories,
            IReadOnlyList<ProblemGroup> problems,
            IReadOnlyList<LotNeedSnapshot> lotNeeds = null)
        {
            Buildings = buildings;
            Categories = categories;
            Problems = problems;
            LotNeeds = lotNeeds ?? Array.Empty<LotNeedSnapshot>();
        }

        public IReadOnlyList<BuildingReport> Buildings { get; }

        /// <summary>One summary per category, in enum order.</summary>
        public IReadOnlyList<CategorySummary> Categories { get; }

        /// <summary>Problem groups, most urgent first.</summary>
        public IReadOnlyList<ProblemGroup> Problems { get; }

        /// <summary>Service needs of every residential and business lot. Empty when not read.</summary>
        public IReadOnlyList<LotNeedSnapshot> LotNeeds { get; }

        public int CriticalCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Critical);

        public int WarningCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Warning);
    }
}
