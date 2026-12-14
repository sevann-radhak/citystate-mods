using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>
    /// Turns the snapshots of one scan into a <see cref="CityReport"/>. Pure logic: no game types.
    /// </summary>
    public sealed class CityAnalyzer
    {
        private readonly DiagnosisEngine engine;

        public CityAnalyzer(DiagnosisEngine engine)
        {
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
        }

        /// <summary>Analyses the buildings. Lot needs are optional: without them the coverage is empty.</summary>
        public CityReport Analyze(IEnumerable<BuildingSnapshot> snapshots, CityState city, IReadOnlyList<LotNeedSnapshot> lotNeeds = null)
        {
            List<BuildingReport> buildings = new();
            Dictionary<string, int> ordinals = new(StringComparer.Ordinal);

            foreach (BuildingSnapshot snapshot in snapshots)
            {
                string type = snapshot.TypeName ?? string.Empty;
                _ = ordinals.TryGetValue(type, out int previous);
                ordinals[type] = previous + 1;

                Diagnosis diagnosis = engine.Diagnose(snapshot, city);
                float usage = UsageCalculator.For(snapshot, city);
                buildings.Add(new BuildingReport(snapshot, previous + 1, diagnosis, usage));
            }

            IReadOnlyList<ServiceCoverage> coverage = lotNeeds == null
                ? null
                : CoverageAnalyzer.Analyze(lotNeeds, city.HasFireBuildings);

            return new CityReport(buildings, Summarize(buildings, city), ProblemGrouper.Build(buildings, city),
                lotNeeds, coverage);
        }

        private static IReadOnlyList<CategorySummary> Summarize(IReadOnlyList<BuildingReport> buildings, CityState city)
        {
            List<CategorySummary> summaries = Enum.GetValues(typeof(Category))
                .Cast<Category>()
                .Select(c => new CategorySummary(c) { NetworkLoad = city.NetworkLoad(c) })
                .ToList();

            foreach (BuildingReport b in buildings)
            {
                CategorySummary s = summaries[(int)b.Category];
                s.Count++;
                if (b.IsOpen && !b.Category.IsUtility())
                {
                    s.Users += b.Snapshot.Users;
                    s.Capacity += b.Snapshot.Capacity;
                }
                s.Cost += b.Snapshot.MonthlyCost;
                int? months = b.Snapshot.Trend.MonthsToFull;
                if (months.HasValue && b.IsOpen && (!s.SoonestFullMonths.HasValue || months.Value < s.SoonestFullMonths.Value))
                {
                    s.SoonestFullMonths = months.Value;
                }
                if (b.Diagnosis.Severity == Severity.Critical)
                {
                    s.Critical++;
                }
                else if (b.Diagnosis.Severity == Severity.Warning)
                {
                    s.Warning++;
                }
            }
            return summaries;
        }
    }
}
