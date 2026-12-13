using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Rules;
using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Analysis
{
    /// <summary>Groups buildings with problems, and adds one group per overloaded utility network.</summary>
    public static class ProblemGrouper
    {
        public static IReadOnlyList<ProblemGroup> Build(IReadOnlyList<BuildingReport> reports, CityState city)
        {
            List<ProblemGroup> groups = new();

            var buildingGroups = reports
                .Where(r => r.NeedsAttention)
                .GroupBy(r => (r.Category, r.Diagnosis.Problem));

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
                    networkLoad: 0f));
            }

            groups.AddRange(NetworkGroups(reports, city));
            return groups
                .OrderByDescending(g => g.Severity)
                .ThenByDescending(g => g.Buildings.Count)
                .ToList();
        }

        private static IEnumerable<ProblemGroup> NetworkGroups(IReadOnlyList<BuildingReport> reports, CityState city)
        {
            foreach (Category category in new[] { Category.Energy, Category.Water, Category.Waste })
            {
                float load = city.NetworkLoad(category);
                if (load < Thresholds.NearlyFull)
                {
                    continue;
                }

                bool overloaded = load > Thresholds.OverCapacity;
                ProblemId problem = overloaded ? ProblemId.NetworkOverloaded : ProblemId.NetworkNearLimit;
                Severity severity = overloaded ? Severity.Critical : Severity.Warning;
                IReadOnlyList<BuildingReport> members = reports
                    .Where(r => r.Category == category && r.IsOpen)
                    .ToList();

                yield return new ProblemGroup(category, problem, severity, members, 0f, 0f, load);
            }
        }
    }
}
