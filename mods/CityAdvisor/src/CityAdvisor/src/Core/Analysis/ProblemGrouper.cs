using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Groups buildings with problems or to watch, and adds one group per utility network from the watch mark (SPEC v8.3:
    /// 80 % or critical within 6 months watch, 90 % warning, 96 % critical) and one for the bus fleet (85 %, 95 %, above 105 %).
    /// </summary>
    public static class ProblemGrouper
    {
        public static IReadOnlyList<ProblemGroup> Build(IReadOnlyList<BuildingReport> reports, CityState city)
        {
            List<ProblemGroup> groups = new();

            var buildingGroups = reports
                .Where(r => r.NeedsAttention || r.IsWatch)
                .GroupBy(r => (r.Category, r.Diagnosis.Problem, Kind: KindOf(r)));

            foreach (var group in buildingGroups)
            {
                IReadOnlyList<BuildingReport> members = group.ToList();
                IEnumerable<BuildingReport> open = members.Where(r => r.IsOpen);
                groups.Add(new ProblemGroup(
                    group.Key.Category,
                    group.Key.Problem,
                    (Severity)members.Max(r => (int)r.Diagnosis.Severity),
                    members,
                    open.Sum(r => r.Snapshot.Users),
                    open.Sum(r => r.Snapshot.Capacity),
                    networkLoad: 0f,
                    group.Key.Kind));
            }

            groups.AddRange(NetworkGroups(reports, city));
            groups.AddRange(NetworkExpensesGroups(reports, city));
            ProblemGroup fleet = FleetGroup(reports, city);
            if (fleet != null)
            {
                groups.Add(fleet);
            }
            return groups
                .OrderByDescending(g => g.Severity)
                .ThenByDescending(g => g.Buildings.Count)
                .ToList();
        }

        /// <summary>
        /// 1.3.2: one card per school type. A full high school and a full elementary school were one card "2 of Education: full",
        /// whose solution spoke only of the elementary school. 1.7.1: the fire stations have their own card too; the police and the
        /// prisons keep the card (and the id) they had.
        /// </summary>
        private static string KindOf(BuildingReport r)
        {
            if (ServiceKinds.IsFire(r.Snapshot))
            {
                return ProblemGroup.FireKind;
            }
            return r.Category != Category.Education ? string.Empty : r.Snapshot.Service?.ToString() ?? r.Snapshot.TypeName ?? string.Empty;
        }

        /// <summary>
        /// The bus lines need more buses than the depots have: the only transport alert of the game (MainInterface:
        /// the depot icon colour). Totals: buses needed and buses of the depots. Null when the fleet is large enough.
        /// </summary>
        public static ProblemGroup FleetGroup(IReadOnlyList<BuildingReport> reports, CityState city)
        {
            Severity severity = FleetSeverity(city);
            if (severity == Severity.Ok)
            {
                return null;
            }

            IReadOnlyList<BuildingReport> depots = reports.Where(r => r.Snapshot.IsFleet).ToList();
            ProblemId problem = severity == Severity.Critical ? ProblemId.BusFleetShort : ProblemId.BusFleetTight;
            return new ProblemGroup(Category.Transport, problem, severity, depots,
                city.LinesBusesNeeded, city.DepotBuses, city.BusFleetLoad);
        }

        /// <summary>Level of the bus fleet: buses the lines need / buses of the depots. Ok when there are no lines.</summary>
        public static Severity FleetSeverity(CityState city)
        {
            if (city.LinesBusesNeeded <= 0)
            {
                return Severity.Ok;
            }

            float load = city.BusFleetLoad;
            return load > Thresholds.BusFleetShort ? Severity.Critical
                : load >= Thresholds.BusFleetWarning ? Severity.Warning
                : load >= Thresholds.BusFleetWatch ? Severity.Watch
                : Severity.Ok;
        }

        /// <summary>
        /// Level of a utility network load, and its problem. Ok below the watch mark, unless the network reaches the
        /// critical mark within <see cref="Thresholds.WatchMonths"/> at its pace (months: null when unknown).
        /// </summary>
        public static (Severity Severity, ProblemId Problem) NetworkLevel(float load, int? monthsToCritical = null)
        {
            bool soon = monthsToCritical.HasValue && monthsToCritical.Value > 0 && monthsToCritical.Value <= Thresholds.WatchMonths;
            return load >= Thresholds.NetworkCritical ? (Severity.Critical, ProblemId.NetworkOverloaded)
                : load >= Thresholds.NetworkWarning ? (Severity.Warning, ProblemId.NetworkNearLimit)
                : load >= Thresholds.NetworkWatch || soon ? (Severity.Watch, ProblemId.NetworkWatch)
                : (Severity.Ok, ProblemId.None);
        }

        /// <summary>The game's Expenses alert on utilities (MainInterface.FindLotAlert): load + one block / capacity below 0.25.</summary>
        private static IEnumerable<ProblemGroup> NetworkExpensesGroups(IReadOnlyList<BuildingReport> reports, CityState city)
        {
            foreach (Category category in new[] { Category.Energy, Category.Water, Category.Waste })
            {
                if (city.NetworkUse == null || !city.NetworkUse.TryGetValue(category, out (float Consumption, float Capacity) use) || use.Capacity <= 0f)
                {
                    continue;
                }
                if (use.Consumption <= 0f && city.Population > 0)
                {
                    continue;   // 1.3.0: just after a load the game gives no network use yet (0 %): not "too large"
                }

                float load = city.NetworkLoad(category);
                List<BuildingReport> members = reports
                    .Where(r => r.Category == category && r.IsOpen
                        && load + (r.Snapshot.BlockCapacity / use.Capacity) < GameRules.ExpensesShare)
                    .ToList();
                if (members.Count > 0)
                {
                    // 1.3.2: the only building of the network: there is nothing to do but grow, so it is not a warning.
                    Severity level = reports.Count(r => r.Category == category && r.IsOpen) == 1 ? Severity.Watch : Severity.Warning;
                    yield return new ProblemGroup(category, ProblemId.NetworkExpenses, level, members, 0f, use.Capacity, load);
                }
            }
        }

        private static IEnumerable<ProblemGroup> NetworkGroups(IReadOnlyList<BuildingReport> reports, CityState city)
        {
            foreach (Category category in new[] { Category.Energy, Category.Water, Category.Waste })
            {
                float load = city.NetworkLoad(category);
                int? months = city.NetworkMonths != null && city.NetworkMonths.TryGetValue(category, out int m) ? m : (int?)null;
                (Severity severity, ProblemId problem) = NetworkLevel(load, months);
                if (severity == Severity.Ok)
                {
                    continue;
                }

                IReadOnlyList<BuildingReport> members = reports
                    .Where(r => r.Category == category && r.IsOpen)
                    .ToList();

                yield return new ProblemGroup(category, problem, severity, members, 0f, 0f, load);
            }
        }
    }
}
