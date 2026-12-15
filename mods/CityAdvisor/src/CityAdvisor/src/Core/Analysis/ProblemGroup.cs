using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Buildings with the same problem in the same category, shown as one card.
    /// Network groups (utilities) cover the whole city network.
    /// </summary>
    public sealed class ProblemGroup
    {
        public ProblemGroup(Category category, ProblemId problem, Severity severity,
            IReadOnlyList<BuildingReport> buildings, float totalUsers, float totalCapacity, float networkLoad)
        {
            Category = category;
            Problem = problem;
            Severity = severity;
            Buildings = buildings;
            TotalUsers = totalUsers;
            TotalCapacity = totalCapacity;
            NetworkLoad = networkLoad;
        }

        public Category Category { get; }

        public ProblemId Problem { get; }

        public Severity Severity { get; }

        public IReadOnlyList<BuildingReport> Buildings { get; }

        /// <summary>Users of the open buildings in the group.</summary>
        public float TotalUsers { get; }

        /// <summary>Capacity of the open buildings in the group.</summary>
        public float TotalCapacity { get; }

        /// <summary>Network load, for network groups only.</summary>
        public float NetworkLoad { get; }

        public bool IsNetwork =>
            Problem is ProblemId.NetworkOverloaded or ProblemId.NetworkNearLimit or ProblemId.NetworkWatch;

        /// <summary>Stable identifier of the group, used to remember which cards are expanded.</summary>
        public string Key => Category + "|" + Problem;
    }
}
