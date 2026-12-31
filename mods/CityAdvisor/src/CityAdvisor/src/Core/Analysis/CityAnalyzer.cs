using CityAdvisor.src.Core.City;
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
            IReadOnlyList<BuildingSnapshot> all = snapshots as IReadOnlyList<BuildingSnapshot> ?? snapshots.ToList();
            List<BuildingReport> buildings = new(all.Count);
            int spareDepotPlaces = SpareDepotPlaces(all);
            Dictionary<string, int> ordinals = new(StringComparer.Ordinal);

            for (int i = 0; i < all.Count; i++)
            {
                BuildingSnapshot snapshot = all[i];
                string type = snapshot.TypeName ?? string.Empty;
                _ = ordinals.TryGetValue(type, out int previous);
                ordinals[type] = previous + 1;

                Diagnosis diagnosis = WithFreeElsewhere(engine.Diagnose(snapshot, city), snapshot, spareDepotPlaces);
                float usage = UsageCalculator.For(snapshot, city);
                buildings.Add(new BuildingReport(snapshot, previous + 1, diagnosis, usage));
            }

            IReadOnlyList<ProblemGroup> groups = ProblemGrouper.Build(buildings, city);
            HealthOutlook health = HomeHealth.Evaluate(city.Homes, city.Population);
            DemandSnapshot demand = city.Overview?.Demand;
            IReadOnlyList<ClassLine> classes = ClassLinesOf(city.Overview?.Classes, demand, city.WealthHomes, city);
            IReadOnlyList<HomeRiskLine> risks = city.WealthHomes == null || demand == null
                ? Array.Empty<HomeRiskLine>()
                : HomeRisk.Evaluate(city.WealthHomes, demand, city.Overview?.WarmingUp ?? true)
                    .Where(r => r.Cause != RiskCause.LowLandValue || !city.Overview.Settling).ToList();
            // 1.3.0: a new police station has the places of one block (the size of the Plan), not unlimited places.
            float policeBlock = buildings.Where(b => b.Snapshot.Service == CoverageService.Police && b.Snapshot.BlockCapacity > 0f)
                .Select(b => b.Snapshot.BlockCapacity).DefaultIfEmpty(0f).Max();
            List<OffStation> offStations = buildings
                .Where(b => b.Snapshot.Service == CoverageService.Police && b.Snapshot.IsBuilt && !b.Snapshot.IsOpen && !b.Snapshot.IsConstructing)
                .Select(b => new OffStation(b.Snapshot.LotIndex, b.Snapshot.X, b.Snapshot.Z,
                    Math.Max(b.Snapshot.Capacity, Math.Max(b.Snapshot.ExpectedCapacity, b.Snapshot.BlockCapacity)), b.Snapshot.Jobs))
                .ToList();
            CrimeOutlook crime = CrimeOutlook.Evaluate(city.Crime, city.CrimeClasses, policeBlock, offStations);
            return new CityReport(buildings, Summarize(buildings, city, groups, health, crime), groups, lotNeeds)
            {
                // 2.6.0 D: the park list and its numbers (never a problem).
                ParkScores = CityAdvisor.src.Core.Nature.ParkSummary.Of(city.GameParks, city.Homes ?? Array.Empty<CityAdvisor.src.Core.Outcomes.HomeHealthInput>(), city.Parks),
                Nature = city.Nature ?? NatureSummary.Empty,
                Parks = city.Parks ?? System.Array.Empty<ParkSnapshot>(),
                Health = health,
                Crime = crime,
                GameAlerts = city.GameAlerts ?? System.Array.Empty<int>(),
                Overview = city.Overview,
                Classes = classes,
                HomeRisks = risks,
                FleetLevel = ProblemGrouper.FleetSeverity(city),
                Population = city.Population,
            };
        }

        /// <summary>Pulse indicator of the quality of life (the game's variable 14), for the migration of the class outlook (1.3.2 F6).</summary>
        private const int QualityOfLifeVariable = 14;

        /// <summary>The outlook of the three home classes (P2). Null when a part was not read. The contract is applied in the view.</summary>
        private static IReadOnlyList<ClassLine> ClassLinesOf(ClassPotentials potentials, DemandSnapshot demand, IReadOnlyList<HomeWealthInput> homes, CityState city)
        {
            if (potentials == null || demand == null || homes == null)
            {
                return null;
            }

            // 1.3.2 F6: the migration of each class with the unemployment shown and the quality of life of today. Without them, 0 (as before).
            // B10: while the pulse is not ready (a loading city) the quality of life is the default 50, not a zero.
            float qol = city.Overview?.Pulse is { ValuesReady: true } pulse ? pulse.Indicators.FirstOrDefault(i => i.Variable == QualityOfLifeVariable)?.Value ?? 50f : 50f;
            int population = city.Population ?? 0;
            float unemployment = city.Jobs?.ShownRate ?? 0f;
            float migration(HomeClass c) => city.Population == null || city.Jobs == null || !city.Jobs.ShownRateKnown || city.Overview?.Pulse == null
                ? 0f
                : ClassMath.Migration(c, population, unemployment, qol);

            return ClassMath.Evaluate(potentials, NowOf(HomeClass.Low, demand.Of(TaxClass.LowIncome)),
                NowOf(HomeClass.Middle, demand.Of(TaxClass.MiddleIncome)), NowOf(HomeClass.High, demand.Of(TaxClass.HighIncome)), homes,
                migration(HomeClass.Low), migration(HomeClass.Middle), migration(HomeClass.High));
        }

        private static ClassNow NowOf(HomeClass homeClass, DemandLine line)
        {
            return line == null ? null : new ClassNow(homeClass, line.Demand, line.Occupants);
        }

        /// <summary>Free places of every open depot together, summed once (a full depot subtracts its own: see <see cref="WithFreeElsewhere"/>).</summary>
        private static int SpareDepotPlaces(IReadOnlyList<BuildingSnapshot> all)
        {
            int free = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsFleet && all[i].IsOpen)
                {
                    free += DepotDemand.Free(all[i].FleetSize, all[i].FleetInUse);
                }
            }
            return free;
        }

        /// <summary>
        /// A full depot also tells the buses that the other open depots have free (third number of its cause text).
        /// Other diagnoses stay as they are.
        /// </summary>
        private static Diagnosis WithFreeElsewhere(Diagnosis diagnosis, BuildingSnapshot depot, int spareDepotPlaces)
        {
            if (diagnosis.Problem != ProblemId.DepotFull)
            {
                return diagnosis;
            }

            int free = spareDepotPlaces - (depot.IsFleet && depot.IsOpen ? DepotDemand.Free(depot.FleetSize, depot.FleetInUse) : 0);
            return new Diagnosis(diagnosis.Severity, diagnosis.Problem, new object[] { depot.FleetInUse, depot.FleetSize, free },
                diagnosis.CanExpand, diagnosis.FundingPercent);
        }

        private static bool HasBuildingWith(IReadOnlyList<BuildingReport> buildings, ProblemGroup g)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i].Category == g.Category && buildings[i].Diagnosis.Problem == g.Problem)
                {
                    return true;
                }
            }
            return false;
        }

        private static IReadOnlyList<CategorySummary> Summarize(IReadOnlyList<BuildingReport> buildings, CityState city,
            IReadOnlyList<ProblemGroup> groups, HealthOutlook health, CrimeOutlook crime)
        {
            Array categories = Enum.GetValues(typeof(Category));
            List<CategorySummary> summaries = new(categories.Length);
            foreach (Category c in categories)
            {
                summaries.Add(new CategorySummary(c) { NetworkLoad = city.NetworkLoad(c) });
            }

            foreach (BuildingReport b in buildings)
            {
                CategorySummary s = summaries[(int)b.Category];
                s.Count++;
                bool fire = ServiceKinds.IsFire(b.Snapshot);
                if (fire)
                {
                    // 1.7.1: fire stations serve buildings and the police serves people: one sum of both means nothing.
                    s.FireCount++;
                    if (b.IsOpen)
                    {
                        s.FireUsers += b.Snapshot.Users;
                        s.FireCapacity += b.Snapshot.Capacity;
                    }
                }
                else if (b.IsOpen && !b.Category.IsUtility())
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
            foreach (ProblemGroup g in groups)
            {
                if (!(g.IsNetwork || g.Problem == ProblemId.NetworkExpenses) || HasBuildingWith(buildings, g))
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
