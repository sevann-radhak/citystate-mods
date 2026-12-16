using CityAdvisor.src.Core.City;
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

        /// <summary>Nature near the homes. Empty when not read.</summary>
        public NatureSummary Nature { get; init; } = NatureSummary.Empty;

        /// <summary>Homes at risk of the game's health alert (SPEC v8.3). Empty when not read.</summary>
        public Outcomes.HealthOutlook Health { get; init; } = Outcomes.HealthOutlook.Empty;

        /// <summary>The game's alert counts, index = (int)GameAlert. Empty when not read.</summary>
        public IReadOnlyList<int> GameAlerts { get; init; } = System.Array.Empty<int>();

        /// <summary>Finances, goals of the next star and pulse of the city. Null when not read.</summary>
        public CityOverview Overview { get; init; }

        /// <summary>Residents of the city (for the City header). Null when unknown.</summary>
        public int? Population { get; init; }

        /// <summary>Level of the city's bus fleet (buses the lines need / buses of the depots). Ok without lines.</summary>
        public Severity FleetLevel { get; init; } = Severity.Ok;

        /// <summary>Service needs of every residential and business lot. Empty when not read.</summary>
        public IReadOnlyList<LotNeedSnapshot> LotNeeds { get; }

        public int CriticalCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Critical);

        public int WarningCount => Buildings.Count(b => b.Diagnosis.Severity == Severity.Warning);
    }
}
