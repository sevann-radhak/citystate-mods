using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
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

        /// <summary>Analyses the buildings. Lot needs are optional.</summary>
        public CityReport Analyze(IEnumerable<BuildingSnapshot> snapshots, CityState city, IReadOnlyList<LotNeedSnapshot> lotNeeds = null)
        {
            List<BuildingSnapshot> all = snapshots.ToList();
            List<BuildingReport> buildings = new();
            Dictionary<string, int> ordinals = new(StringComparer.Ordinal);

            foreach (BuildingSnapshot snapshot in all)
            {
                string type = snapshot.TypeName ?? string.Empty;
                _ = ordinals.TryGetValue(type, out int previous);
                ordinals[type] = previous + 1;

                Diagnosis diagnosis = WithFreeElsewhere(engine.Diagnose(snapshot, city), snapshot, all);
                float usage = UsageCalculator.For(snapshot, city);
                buildings.Add(new BuildingReport(snapshot, previous + 1, diagnosis, usage));
            }

            IReadOnlyList<ProblemGroup> groups = ProblemGrouper.Build(buildings, city);
            HealthOutlook health = HomeHealth.Evaluate(city.Homes, city.Population);
            CrimeOutlook crime = CrimeOutlook.Evaluate(city.Crime, city.CrimeClasses);
            return new CityReport(buildings, Summarize(buildings, city, groups, health, crime), groups, lotNeeds)
            {
                Nature = city.Nature ?? NatureSummary.Empty,
                Parks = city.Parks ?? System.Array.Empty<ParkSnapshot>(),
                Health = health,
                Crime = crime,
                GameAlerts = city.GameAlerts ?? System.Array.Empty<int>(),
                Overview = city.Overview,
                FleetLevel = ProblemGrouper.FleetSeverity(city),
                Population = city.Population,
            };
        }

        /// <summary>
        /// A full depot also tells the buses that the other open depots have free (third number of its cause text).
        /// Other diagnoses stay as they are.
        /// </summary>
        private static Diagnosis WithFreeElsewhere(Diagnosis diagnosis, BuildingSnapshot depot, IReadOnlyList<BuildingSnapshot> all)
        {
            if (diagnosis.Problem != ProblemId.DepotFull)
            {
                return diagnosis;
            }

            int free = all
                .Where(b => b.IsFleet && b.IsOpen && !ReferenceEquals(b, depot))
                .Sum(b => DepotDemand.Free(b.FleetSize, b.FleetInUse));
            return new Diagnosis(diagnosis.Severity, diagnosis.Problem, new object[] { depot.FleetInUse, depot.FleetSize, free },
                diagnosis.CanExpand, diagnosis.FundingPercent);
        }

        private static IReadOnlyList<CategorySummary> Summarize(IReadOnlyList<BuildingReport> buildings, CityState city,
            IReadOnlyList<ProblemGroup> groups, HealthOutlook health, CrimeOutlook crime)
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
                if (b.Snapshot.IsFleet && b.IsOpen)
                {
                    s.FleetInUse += b.Snapshot.FleetInUse;
                    s.FleetSize += b.Snapshot.FleetSize;
                }
                int? months = b.Snapshot.Trend.MonthsToFull;
                if (UsageHistory.IsEligible(b.Snapshot) && b.Snapshot.Users >= b.Snapshot.Capacity)
                {
                    s.FullNow++;
                }
                else if (b.IsOpen && months > 0 && months < UsageTrend.MaxMonths && (!s.SoonestFullMonths.HasValue || months.Value < s.SoonestFullMonths.Value))
                {
                    s.SoonestFullMonths = months.Value;
                }
                s.Add(b.Diagnosis.Severity);
            }

            // A utility network near or over its limit is city-wide: it has no building, but its card counts it once,
            // with the severity of its problem group. A building that already has the same problem is not counted twice.
            foreach (ProblemGroup g in groups.Where(g => g.IsNetwork || g.Problem == ProblemId.NetworkExpenses))
            {
                if (buildings.Any(b => b.Category == g.Category && b.Diagnosis.Problem == g.Problem))
                {
                    continue;
                }

                summaries[(int)g.Category].Add(g.Severity);
            }

            // The bus fleet is city-wide: it has no building, but the Transport card shows its level.
            CategorySummary transport = summaries[(int)Category.Transport];
            transport.FleetNeeded = city.LinesBusesNeeded;
            transport.Add(ProblemGrouper.FleetSeverity(city));

            // The homes at risk of the game's health alert: one item on the Health card, with the number of homes.
            CategorySummary healthCard = summaries[(int)Category.Health];
            healthCard.Add(health.Level);
            healthCard.HomesAtRisk = health.Worst.Count;

            // The areas with low security: one item per card shown, and the number of buildings at risk.
            CategorySummary securityCard = summaries[(int)Category.Security];
            securityCard.AtRisk = crime.AtRiskCount;
            foreach (CrimeZone zone in crime.Zones.Take(CrimeOutlook.MaxCards))
            {
                securityCard.Add(zone.Level);
            }

            // The game's alerts are the floor: a card with game alerts is at least a warning (SPEC v8.3).
            foreach (GameAlert alert in (GameAlert[])Enum.GetValues(typeof(GameAlert)))
            {
                Category? category = GameAlerts.CategoryOf(alert);
                int count = GameAlerts.Count(city.GameAlerts, alert);
                if (!category.HasValue || count <= 0)
                {
                    continue;
                }

                CategorySummary s = summaries[(int)category.Value];
                s.GameAlerts += count;
                if (s.Critical == 0 && s.Warning == 0)
                {
                    s.Warning++;
                }
            }
            return summaries;
        }
    }
}
